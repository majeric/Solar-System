using UnityEngine;

/// Press G while piloting to fly to the target locked in the HUD. A body: park in orbit around it (or at its Lagrange
/// point, for bodies with no stable orbit), using the same arrival as the number-key teleports. A place that isn't a
/// body (the space elevator's dock, a belt hill): fly to a hold point just off it, keep station there moving with it,
/// and leave the last bit (the landing) to the pilot.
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
	[Tooltip("Off a place (the elevator dock): the closing speed per metre from the hold point on the final approach (per second). Lower is gentler; it's also how firmly the ship keeps station there")]
	public float holdGain = 0.5f;

	private Ship ship;
	private OrbitTeleport orbitTeleport;
	// (GameSave clears this field by name, through reflection, to stop a flight when a game is loaded)
	private NavTarget target;
	private float distance;
	private float speed;
	private float engagedTime;
	private float manualInputTime;
	private bool _holding;

	public bool Engaged => target != null;

	// For the HUD
	public NavTarget Target => target;
	public float Distance => distance;
	public float Speed => speed;
	public float Eta => speed > 1 ? distance / speed : 0;

	/// Keeping station off a place, waiting for the pilot to take over
	public bool Holding => target != null && _holding;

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
				var locked = Hud.Instance ? Hud.Instance.LockedTarget : null;
				if (locked == null)
				{
					GameSounds.Error();
					orbitTeleport.ShowMessage("Autopilot: lock a target first (click a planet)");
				}
				else
				{
					Engage(locked);
				}
			}
		}
	}

	/// Fly to a target (the G key does this with the HUD's lock; the physics tests call it directly)
	public void Engage(NavTarget destination)
	{
		if (destination == null || !destination.Exists)
		{
			return;
		}

		target = destination;
		_holding = false;
		engagedTime = Time.time;
		manualInputTime = 0;
		ship.DisengageCruise();
	}

	private void FixedUpdate()
	{
		if (!Engaged)
		{
			return;
		}

		if (!target.Exists)
		{
			Disengage("Autopilot off - target lost");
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

		ship.Unpark();   // the autopilot flies a free ship
		if (target.Kind == NavTargetKind.Body)
		{
			FlyToOrbit(target.Body);
		}
		else
		{
			FlyToHold();
		}
	}

	private void FlyToOrbit(CelestialBody body)
	{
		var rb = ship.Rigidbody;
		var position = rb.position;
		var velocity = rb.linearVelocity;
		var orbiting = orbitTeleport.PlanArrival(body, out var arrivalPoint, out var arrivalVelocity);

		// For an orbit, the parking spot stays put relative to the planet (on its sunlit side), so come to rest
		// there relative to the planet and then fire an insertion burn up to orbital speed. A Lagrange point
		// really does move with the arrival velocity, so match that directly.
		var restVelocity = orbiting ? body.Velocity : arrivalVelocity;

		var toArrival = arrivalPoint - position;
		distance = toArrival.magnitude;
		var relativeVelocity = velocity - restVelocity;
		speed = relativeVelocity.magnitude;

		if (distance < Mathf.Max(30, body.radius * 0.01f) && speed < 3)
		{
			// Insertion burn
			rb.linearVelocity = arrivalVelocity;
			if (!orbiting)
			{
				orbitTeleport.HoldStation(body);
			}

			Disengage(orbiting ? $"Autopilot: arrived, orbiting {body.bodyName}" : $"Autopilot: arrived, holding station near {body.bodyName}");
			return;
		}

		// Aim for a waypoint beside any body blocking the straight path
		var aimPoint = Detour(position, arrivalPoint, body, null) ?? arrivalPoint;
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
		var facing = distance > body.radius * 3 ? aimDirection : (body.Position - position).normalized;
		ship.SetTargetRotation(Quaternion.LookRotation(facing, transform.up));
	}

	/// To a place's hold point, and then keeping station there until the pilot takes over. The same velocity law as the
	/// flight to an orbit, but the point moves (it turns with a planet, or follows a rock's orbit), so its velocity is
	/// the one to match and its acceleration is fed forward; and near the end the approach speed is capped to
	/// holdGain per metre, so it eases in instead of arriving at braking speed, and simply stays there
	private void FlyToHold()
	{
		if (!target.TryGetHold(out var holdPoint, out var holdVelocity, out var holdAcceleration, out var holdUp))
		{
			Disengage("Autopilot off - target lost");
			return;
		}

		var rb = ship.Rigidbody;
		var position = rb.position;
		var velocity = rb.linearVelocity;
		var toHold = holdPoint - position;
		distance = toHold.magnitude;
		speed = (velocity - holdVelocity).magnitude;

		if (!_holding && distance < 30 && speed < 3)
		{
			_holding = true;
			orbitTeleport.ShowMessage(target.HoldMessage);
		}

		// Aim for a waypoint beside any body (or the place itself) in the way
		var aimPoint = _holding ? holdPoint : Detour(position, holdPoint, target.Body, target) ?? holdPoint;
		var toAim = aimPoint - position;
		var aimDirection = toAim.sqrMagnitude > 1e-6f ? toAim.normalized : holdUp;

		var boost = ship.CruiseMultiplierAt(position);
		var brakingAcceleration = ship.thrustStrength * Mathf.Max(1, boost * 0.5f) * brakingMargin;
		var approachSpeed = Mathf.Min(Mathf.Sqrt(2 * brakingAcceleration * distance), holdGain * distance);
		var desiredVelocity = holdVelocity + aimDirection * approachSpeed;

		// Gravity cancelled, and the hold point's own acceleration added, so the ship keeps pace with it
		var gravity = NBodySimulation.CalculateAcceleration(position);
		var thrust = (desiredVelocity - velocity) * responsiveness - gravity + holdAcceleration;
		thrust = Vector3.ClampMagnitude(thrust, ship.thrustStrength * boost);
		rb.AddForce(thrust, ForceMode.Acceleration);

		// Far off, face the way we're going; close in, sit level over the place, belly to it, keeping the heading
		// we came in on (or the heading the place asks for: tail to an airlock), so the pilot only has to finish
		if (distance > 2000)
		{
			ship.SetTargetRotation(Quaternion.LookRotation(aimDirection, transform.up));
		}
		else if (target.TryGetHoldFacing(out var facing))
		{
			ship.SetTargetRotation(Quaternion.LookRotation(facing, holdUp));
		}
		else
		{
			var forward = Vector3.ProjectOnPlane(transform.forward, holdUp);
			if (forward.sqrMagnitude < 1e-4f) forward = Vector3.ProjectOnPlane(transform.up, holdUp);
			ship.SetTargetRotation(Quaternion.LookRotation(forward.normalized, holdUp));
		}
	}

	// A waypoint beside the first body that the straight path from a to b passes too close to. The target body counts
	// too (the arrival point is on its sunlit side, so coming from the far side the path would cut through it), but
	// only needs to be cleared by a little, since the arrival orbit itself is close to the surface. A place (the dock)
	// is an obstacle of its own: its hold point is just off it, and the way in may pass through it.
	private Vector3? Detour(Vector3 a, Vector3 b, CelestialBody targetBody, NavTarget place)
	{
		var segment = b - a;
		var length = segment.magnitude;
		if (length < 1)
		{
			return null;
		}

		var direction = segment / length;
		if (place != null)
		{
			var beside = Beside(a, direction, length, place.Position, place.ClearanceRadius);
			if (beside.HasValue)
			{
				return beside;
			}
		}

		foreach (var body in NBodySimulation.Bodies)
		{
			var beside = Beside(a, direction, length, body.Position, body.radius * (body == targetBody ? 1.1f : clearance));
			if (beside.HasValue)
			{
				return beside;
			}
		}

		return null;
	}

	/// A waypoint beside a sphere the straight path from a (along direction, for length) passes inside of
	private static Vector3? Beside(Vector3 a, Vector3 direction, float length, Vector3 centre, float safeDistance)
	{
		var along = Vector3.Dot(centre - a, direction);
		if (along <= 0 || along >= length)
		{
			return null;
		}

		var closest = a + direction * along;
		var offset = closest - centre;
		if (offset.magnitude >= safeDistance)
		{
			return null;
		}

		// Pass on the side the path already leans towards (any perpendicular if it goes straight through)
		var side = offset.sqrMagnitude > 1 ? offset.normalized : Vector3.Cross(direction, Vector3.forward).normalized;
		return centre + side * safeDistance * 1.2f;
	}

	public void Disengage(string message)
	{
		target = null;
		_holding = false;
		orbitTeleport.ShowMessage(message);
	}

	private static string FormatDistance(float d)
	{
		return d > 1e6f ? $"{d / 1e6f:F2}M" : d > 1e3f ? $"{d / 1e3f:F1}k" : $"{d:F0}";
	}
}
