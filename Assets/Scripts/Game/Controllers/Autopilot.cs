using UnityEngine;

/// Press G while piloting to fly to the body locked in the HUD and park in orbit around it (or at its Lagrange
/// point, for bodies with no stable orbit), using the same arrival as the number-key teleports.
///
/// Every physics step it re-plans the arrival point (the target keeps moving) and steers with a velocity law:
/// head for the arrival point at the fastest speed that can still brake in time, on top of the arrival velocity,
/// with gravity cancelled out. Thrust is boosted like the cruise drive: full in deep space, normal near surfaces.
/// Bodies in the way are skirted via a waypoint beside them. Any thrust input or pressing G again hands back control.
[RequireComponent(typeof(Ship), typeof(OrbitTeleport))]
public class Autopilot : MonoBehaviour
{
	public KeyCode toggleKey = KeyCode.G;
	[Tooltip("How quickly the ship corrects towards the desired velocity (per second)")]
	public float responsiveness = 1.5f;
	[Tooltip("Fraction of the available thrust planned for braking, leaving headroom for corrections")]
	[Range(0.2f, 1)] public float brakingMargin = 0.6f;
	[Tooltip("Bodies closer to the path than this many radii are flown around")]
	public float clearance = 2.5f;

	private Ship ship;
	private OrbitTeleport orbitTeleport;
	private ShipHUD hud;
	private CelestialBody target;
	private float distance;
	private float speed;
	private float engagedTime;
	private float manualInputTime;

	public bool Engaged => target != null;

	private void Awake()
	{
		ship = GetComponent<Ship>();
		orbitTeleport = GetComponent<OrbitTeleport>();
	}

	private void Update()
	{
		if (!ship.IsPiloted)
		{
			target = null;
			return;
		}

		if (Input.GetKeyDown(toggleKey) && Time.timeScale > 0)
		{
			if (Engaged)
			{
				Disengage("Autopilot off");
			}
			else
			{
				hud ??= FindObjectOfType<ShipHUD>();
				var locked = hud ? hud.LockedBody : null;
				if (locked == null)
				{
					orbitTeleport.ShowMessage("Autopilot: lock a target first (click a planet)");
				}
				else
				{
					target = locked;
					engagedTime = Time.time;
					manualInputTime = 0;
					ship.DisengageCruise();
				}
			}
		}
	}

	private void FixedUpdate()
	{
		if (!Engaged)
		{
			return;
		}

		// Hand back control when the pilot deliberately thrusts: input held for a moment, and not just the
		// instant after engaging, so a stray tap doesn't end a long flight
		manualInputTime = ship.HasThrustInput ? manualInputTime + Time.fixedDeltaTime : 0;
		if (manualInputTime > 0.15f && Time.time - engagedTime > 0.5f)
		{
			Disengage("Autopilot off - manual control");
			return;
		}

		var rb = ship.Rigidbody;
		var position = rb.position;
		var velocity = rb.linearVelocity;
		var orbiting = orbitTeleport.PlanArrival(target, out var arrivalPoint, out var arrivalVelocity);

		// For an orbit, the parking spot stays put relative to the planet (on its sunlit side), so come to rest
		// there relative to the planet and then fire an insertion burn up to orbital speed. A Lagrange point
		// really does move with the arrival velocity, so match that directly.
		var restVelocity = orbiting ? target.Velocity : arrivalVelocity;

		var toArrival = arrivalPoint - position;
		distance = toArrival.magnitude;
		var relativeVelocity = velocity - restVelocity;
		speed = relativeVelocity.magnitude;

		if (distance < Mathf.Max(30, target.radius * 0.01f) && speed < 3)
		{
			// Insertion burn
			rb.linearVelocity = arrivalVelocity;
			if (!orbiting)
			{
				orbitTeleport.HoldStation(target);
			}

			Disengage(orbiting ? $"Autopilot: arrived, orbiting {target.bodyName}" : $"Autopilot: arrived, holding station near {target.bodyName}");
			return;
		}

		// Aim for a waypoint beside any body blocking the straight path
		var aimPoint = Detour(position, arrivalPoint) ?? arrivalPoint;
		var aimDirection = (aimPoint - position).normalized;

		// Fastest approach speed that can still stop in the remaining distance. The boost shrinks near surfaces,
		// so assume only part of the current boost is available for braking
		var boost = ship.CruiseMultiplierAt(position);
		var brakingAcceleration = ship.thrustStrength * Mathf.Max(1, boost * 0.5f) * brakingMargin;
		var approachSpeed = Mathf.Sqrt(2 * brakingAcceleration * distance);
		var desiredVelocity = restVelocity + aimDirection * approachSpeed;

		// Thrust towards the desired velocity, with gravity cancelled so it doesn't drag the ship off course
		var gravity = NBodySimulation.CalculateAcceleration(position);
		var thrust = (desiredVelocity - velocity) * responsiveness - gravity;
		thrust = Vector3.ClampMagnitude(thrust, ship.thrustStrength * boost);
		rb.AddForce(thrust, ForceMode.Acceleration);

		// Face the direction of travel relative to the target, and the target itself on the final approach
		var facing = distance > target.radius * 3 ? aimDirection : (target.Position - position).normalized;
		ship.SetTargetRotation(Quaternion.LookRotation(facing, transform.up));
	}

	// A waypoint beside the first body that the straight path from a to b passes too close to. The target counts too
	// (the arrival point is on its sunlit side, so coming from the far side the path would cut through it), but
	// only needs to be cleared by a little, since the arrival orbit itself is close to the surface.
	private Vector3? Detour(Vector3 a, Vector3 b)
	{
		var segment = b - a;
		var length = segment.magnitude;
		if (length < 1)
		{
			return null;
		}

		var direction = segment / length;
		foreach (var body in NBodySimulation.Bodies)
		{
			var along = Vector3.Dot(body.Position - a, direction);
			if (along <= 0 || along >= length)
			{
				continue;
			}

			var closest = a + direction * along;
			var offset = closest - body.Position;
			var safeDistance = body.radius * (body == target ? 1.1f : clearance);
			if (offset.magnitude < safeDistance)
			{
				// Pass on the side the path already leans towards (any perpendicular if it goes straight through)
				var side = offset.sqrMagnitude > 1 ? offset.normalized : Vector3.Cross(direction, Vector3.forward).normalized;
				return body.Position + side * safeDistance * 1.2f;
			}
		}

		return null;
	}

	private void Disengage(string message)
	{
		target = null;
		orbitTeleport.ShowMessage(message);
	}

	private void OnGUI()
	{
		if (!Engaged)
		{
			return;
		}

		var eta = speed > 1 ? distance / Mathf.Max(speed, 1) : 0;
		var text = $"AUTOPILOT → {target.bodyName}    {FormatDistance(distance)}    {speed:N0} u/s    ETA ~{eta:N0} s    (G or thrust to cancel)";
		var style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperCenter, fontSize = 16, fontStyle = FontStyle.Bold };
		style.normal.textColor = new Color(0.6f, 1f, 0.75f);
		GUI.Label(new Rect(0, 110, Screen.width, 30), text, style);
	}

	private static string FormatDistance(float d)
	{
		return d > 1e6f ? $"{d / 1e6f:F2}M" : d > 1e3f ? $"{d / 1e3f:F1}k" : $"{d:F0}";
	}
}
