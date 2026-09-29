using System.Collections.Generic;
using UnityEngine;

/// Number keys teleport the piloted ship into a circular orbit, one key per planetary system in solar-system
/// order (1 = the sun, then each planet by distance; see OrbitHierarchy.Systems). Pressing the same key again
/// cycles through that system's moons (or a binary partner).
/// Where no stable orbit exists (e.g. around one of two close twins) the ship is parked at one of the group's
/// Lagrange points - L1 (sunward) for the main body, L2 (beyond it) for its binary partner - and an autopilot
/// holds it there with small corrections, since both points are unstable.
/// Any thrust input hands control back to the pilot.
/// On foot, Shift and a number key stand the astronaut on the surface of the same body instead (debug).
[RequireComponent(typeof(Ship))]
public class OrbitTeleport : MonoBehaviour
{
	[Tooltip("Orbit radius as a multiple of the body's radius, before the stability cap")]
	public float orbitRadiusMultiplier = 1.6f;

	[Tooltip("Cap on the orbit radius as a fraction of the Hill radius, so neighbouring bodies can't pull the ship away")]
	[Range(0.1f, 0.5f)] public float maxHillFraction = 0.35f;

	[Tooltip("Minimum clearance above the surface, as a multiple of the body's radius")]
	public float minRadiusMultiplier = 1.15f;

	[Header("Station-keeping")]
	[Tooltip("Position gain of the station-keeping autopilot (per second squared)")]
	public float stationStiffness = 0.01f;

	private Ship ship;
	private List<List<int>> systems;
	private int lastSystem = -1;
	private int lastMember;
	private List<int> stationGroup;
	private float stationDistance;
	private int stationPoint;
	private string stationName;
	private string message;
	private float messageUntil;

	private static readonly KeyCode[] keys =
	{
		KeyCode.Alpha1, KeyCode.Alpha2, KeyCode.Alpha3, KeyCode.Alpha4, KeyCode.Alpha5,
		KeyCode.Alpha6, KeyCode.Alpha7, KeyCode.Alpha8, KeyCode.Alpha9
	};

	private void Awake()
	{
		ship = GetComponent<Ship>();
	}

	private void FixedUpdate()
	{
		if (stationGroup == null)
		{
			return;
		}

		if (!ship.IsPiloted || ship.HasThrustInput)
		{
			stationGroup = null;
			return;
		}

		GetState(NBodySimulation.Bodies, out var masses, out var positions, out var velocities, out _);
		var root = System.Array.IndexOf(OrbitHierarchy.FindPrimaries(masses, positions), -1);
		var target = StationTarget(stationGroup, root, masses, positions, velocities, stationDistance, stationPoint, out var targetVelocity);
		var rb = ship.Rigidbody;
		var acceleration = StationAcceleration(target, targetVelocity, rb.position, rb.linearVelocity, stationStiffness);
		rb.AddForce(Vector3.ClampMagnitude(acceleration, ship.thrustStrength), ForceMode.Acceleration);
	}

	private void Update()
	{
		if (Time.timeScale == 0 || !DebugTools.Enabled)   // the number keys are a debug tool (Settings)
		{
			return;
		}

		var shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
		for (var i = 0; i < keys.Length; i++)
		{
			if (Input.GetKeyDown(keys[i]) || Input.GetKeyDown(KeyCode.Keypad1 + i))
			{
				var member = i == lastSystem ? lastMember + 1 : 0;
				if (ship.IsPiloted && !shift)
				{
					TeleportToOrbit(i, member);
				}
				else if (!ship.IsPiloted && shift)
				{
					PlacePlayerOnSurface(i, member);
				}
			}
		}
	}

	/// Debug: stand the astronaut on the surface of a system's body (cycling through its moons like the orbit keys)
	private void PlacePlayerOnSurface(int systemIndex, int memberIndex)
	{
		var player = FindAnyObjectByType<PlayerController>();
		if (!player || !TryGetSystemMember(systemIndex, ref memberIndex, out var target))
		{
			return;
		}

		var body = NBodySimulation.Bodies[target];
		Debug.Log(GameSetUp.PlacePlayerOnSurface(body, player)
			? $"{systemIndex + 1}: standing on {body.bodyName}"
			: $"{systemIndex + 1}: {body.bodyName} has no surface to stand on");
	}

	/// The body for a number key: the system's main body, or one of its moons on repeated presses
	private bool TryGetSystemMember(int systemIndex, ref int memberIndex, out int target)
	{
		GetState(NBodySimulation.Bodies, out var masses, out var positions, out _, out _);
		// The hierarchy doesn't change during play, so the systems are worked out once
		systems ??= OrbitHierarchy.Systems(masses, positions);
		target = -1;
		if (systemIndex >= systems.Count)
		{
			return false;
		}

		var system = systems[systemIndex];
		memberIndex %= system.Count;
		lastSystem = systemIndex;
		lastMember = memberIndex;
		target = system[memberIndex];
		return true;
	}

	public void TeleportToOrbit(int systemIndex, int memberIndex = 0)
	{
		var bodies = NBodySimulation.Bodies;
		GetState(bodies, out var masses, out var positions, out var velocities, out var radii);
		if (!TryGetSystemMember(systemIndex, ref memberIndex, out var target))
		{
			return;
		}

		var system = systems[systemIndex];
		var orbiting = CalculateOrbit(target, masses, positions, velocities, radii, orbitRadiusMultiplier, maxHillFraction, minRadiusMultiplier,
			out var orbitPosition, out var orbitVelocity, out var up, out var group, out var stationPointDistance, out var lagrangePoint);

		// In orbit: face along the orbit, pitched down past the horizon (which dips further the lower the orbit)
		// so the body fills the lower part of the view. At a Lagrange point: face the body.
		var forward = orbiting ? Vector3.Normalize(orbitVelocity - velocities[target]) : Vector3.Normalize(positions[target] - orbitPosition);
		var orbitRadius = (orbitPosition - positions[target]).magnitude;
		var horizonDip = Mathf.Acos(Mathf.Clamp01(radii[target] / orbitRadius)) * Mathf.Rad2Deg;
		var rotation = orbiting
			? Quaternion.LookRotation(Quaternion.AngleAxis(horizonDip + 12, Vector3.Cross(up, forward)) * forward, up)
			: Quaternion.LookRotation(forward, up);
		ship.TeleportTo(orbitPosition, orbitVelocity, rotation);
		stationGroup = orbiting ? null : group;
		stationDistance = stationPointDistance;
		stationPoint = lagrangePoint;
		stationName = bodies[target].bodyName;

		var altitude = (orbitPosition - positions[target]).magnitude - radii[target];
		message = orbiting
			? $"{systemIndex + 1}: orbiting {bodies[target].bodyName}  (altitude {altitude:N0})"
			: $"{systemIndex + 1}: {bodies[target].bodyName} has no stable orbit - parked at L{lagrangePoint} (distance {altitude:N0})";
		if (system.Count > 1)
		{
			message += $"   [{memberIndex + 1}/{system.Count} - press {systemIndex + 1} again for {bodies[system[(memberIndex + 1) % system.Count]].bodyName}]";
		}
		messageUntil = Time.unscaledTime + 3;
	}

	/// Where the ship would park around a body right now (orbit, or Lagrange point if there's no stable orbit):
	/// the position and velocity to arrive with. Returns true for an orbit, false for a Lagrange point.
	public bool PlanArrival(CelestialBody body, out Vector3 position, out Vector3 velocity)
	{
		var bodies = NBodySimulation.Bodies;
		GetState(bodies, out var masses, out var positions, out var velocities, out var radii);
		return CalculateOrbit(System.Array.IndexOf(bodies, body), masses, positions, velocities, radii, orbitRadiusMultiplier, maxHillFraction, minRadiusMultiplier,
			out position, out velocity, out _, out _, out _, out _);
	}

	/// Start holding station at a body's Lagrange point (for bodies with no stable orbit), without teleporting
	public void HoldStation(CelestialBody body)
	{
		var bodies = NBodySimulation.Bodies;
		GetState(bodies, out var masses, out var positions, out var velocities, out var radii);
		var orbiting = CalculateOrbit(System.Array.IndexOf(bodies, body), masses, positions, velocities, radii, orbitRadiusMultiplier, maxHillFraction, minRadiusMultiplier,
			out _, out _, out _, out var group, out var pointDistance, out var lagrangePoint);
		if (!orbiting)
		{
			stationGroup = group;
			stationDistance = pointDistance;
			stationPoint = lagrangePoint;
			stationName = body.bodyName;
		}
	}

	/// Teleport into orbit around (or to the Lagrange point of) a specific body, e.g. at the start of the game
	public void TeleportToOrbitAround(CelestialBody body)
	{
		GetState(NBodySimulation.Bodies, out var masses, out var positions, out _, out _);
		systems ??= OrbitHierarchy.Systems(masses, positions);
		var index = System.Array.IndexOf(NBodySimulation.Bodies, body);
		for (var s = 0; s < systems.Count; s++)
		{
			var member = systems[s].IndexOf(index);
			if (member >= 0)
			{
				TeleportToOrbit(s, member);
				return;
			}
		}
	}

	public void ShowMessage(string text)
	{
		message = text;
		messageUntil = Time.unscaledTime + 3;
		GameSounds.Notice();
	}

	/// Circular, prograde orbit around a body on its sunlit side. Pure maths on the given state, so it can be
	/// tested outside play mode. Returns false when no stable orbit fits between the surface and the reach of
	/// neighbouring bodies: the ship is then placed at the L1 or L2 point of the body's local group (returned in
	/// group / pointDistance / lagrangePoint for station-keeping). Outputs position, velocity and local "up".
	public static bool CalculateOrbit(int target, float[] masses, Vector3[] positions, Vector3[] velocities, float[] radii,
		float radiusMultiplier, float maxHillFraction, float minRadiusMultiplier,
		out Vector3 orbitPosition, out Vector3 orbitVelocity, out Vector3 up, out List<int> group, out float pointDistance, out int lagrangePoint)
	{
		group = null;
		pointDistance = 0;
		lagrangePoint = 0;
		var primary = OrbitHierarchy.FindPrimaries(masses, positions);
		var root = System.Array.IndexOf(primary, -1);

		// Orbital plane of the whole system (total angular momentum), so the ship orbits prograde
		var normal = Vector3.zero;
		for (var i = 0; i < masses.Length; i++)
		{
			normal += masses[i] * Vector3.Cross(positions[i] - positions[root], velocities[i] - velocities[root]);
		}

		normal = normal.sqrMagnitude > 0 ? normal.normalized : Vector3.up;

		// Orbit radius: a comfortable height, but well inside the Hill radius with respect to every body at least
		// as heavy as this one (not just its primary: a twin's partner limits it far more than the sun does)
		var radius = radii[target] * radiusMultiplier;
		var cap = float.MaxValue;
		for (var j = 0; j < masses.Length; j++)
		{
			if (j != target && masses[j] >= masses[target])
			{
				var hillRadius = (positions[target] - positions[j]).magnitude * Mathf.Pow(masses[target] / (3 * masses[j]), 1 / 3f);
				cap = Mathf.Min(cap, hillRadius * maxHillFraction);
			}
		}

		var minRadius = radii[target] * minRadiusMultiplier;
		if (cap >= minRadius)
		{
			radius = Mathf.Clamp(radius, minRadius, cap);

			// Start on the sunlit side of the body (for the sun itself, any direction in the plane)
			var toSun = target == root ? Vector3.Cross(normal, Vector3.right) : positions[root] - positions[target];
			var radial = Vector3.ProjectOnPlane(toSun, normal).normalized;
			var speed = Mathf.Sqrt(Universe.gravitationalConstant * masses[target] / radius);
			orbitPosition = positions[target] + radial * radius;
			orbitVelocity = velocities[target] + Vector3.Cross(normal, radial) * speed;
			up = radial;
			return true;
		}

		// No stable orbit: park at a Lagrange point of the body's local group (the body, its binary partner and their
		// satellites), about one Hill radius from the group's centre of mass: L1 towards the sun for the group's main
		// body, L2 on the far side for a binary partner, so the two keys give two different views
		group = new List<int>();
		for (var i = 0; i < masses.Length; i++)
		{
			var inGroup = i == target || primary[i] == target || (primary[target] != root && (i == primary[target] || primary[i] == primary[target]));
			if (inGroup)
			{
				group.Add(i);
			}
		}

		GroupCentre(group, masses, positions, velocities, out var groupMass, out var groupCentre, out _);
		var orbitDistance = (groupCentre - positions[root]).magnitude;
		pointDistance = orbitDistance * Mathf.Pow(groupMass / (3 * masses[root]), 1 / 3f);
		lagrangePoint = primary[target] == root ? 1 : 2;
		orbitPosition = StationTarget(group, root, masses, positions, velocities, pointDistance, lagrangePoint, out orbitVelocity);
		up = normal;
		return false;
	}

	/// The L1 (towards the sun) or L2 (away from it) point of a group, co-rotating with the group's orbit
	public static Vector3 StationTarget(List<int> group, int root, float[] masses, Vector3[] positions, Vector3[] velocities,
		float distance, int lagrangePoint, out Vector3 targetVelocity)
	{
		GroupCentre(group, masses, positions, velocities, out _, out var centre, out var velocity);
		var fromSun = centre - positions[root];
		var angularVelocity = Vector3.Cross(fromSun, velocity - velocities[root]) / fromSun.sqrMagnitude;
		var offset = fromSun.normalized * (lagrangePoint == 1 ? -distance : distance);
		targetVelocity = velocity + Vector3.Cross(angularVelocity, offset);
		return centre + offset;
	}

	/// Critically damped correction towards the station. At L1/L2 gravity already supplies the co-rotating
	/// motion, so the autopilot only has to counter the slow drift away from the point.
	public static Vector3 StationAcceleration(Vector3 target, Vector3 targetVelocity, Vector3 position, Vector3 velocity, float stiffness)
	{
		var damping = 2 * Mathf.Sqrt(stiffness);
		return (target - position) * stiffness + (targetVelocity - velocity) * damping;
	}

	private static void GetState(CelestialBody[] bodies, out float[] masses, out Vector3[] positions, out Vector3[] velocities, out float[] radii)
	{
		masses = new float[bodies.Length];
		positions = new Vector3[bodies.Length];
		velocities = new Vector3[bodies.Length];
		radii = new float[bodies.Length];
		for (var i = 0; i < bodies.Length; i++)
		{
			masses[i] = bodies[i].Mass;
			positions[i] = bodies[i].Position;
			velocities[i] = bodies[i].Velocity;
			radii[i] = bodies[i].radius;
		}
	}

	private static void GroupCentre(List<int> group, float[] masses, Vector3[] positions, Vector3[] velocities,
		out float mass, out Vector3 centre, out Vector3 velocity)
	{
		mass = 0;
		centre = Vector3.zero;
		velocity = Vector3.zero;
		foreach (var i in group)
		{
			mass += masses[i];
			centre += positions[i] * masses[i];
			velocity += velocities[i] * masses[i];
		}

		centre /= mass;
		velocity /= mass;
	}

	// For the HUD
	public bool StationKeeping => stationGroup != null;
	public string StationKeepingText => stationGroup != null ? $"Station-keeping at {stationName} L{stationPoint}  (thrust to take control)" : null;
	public string Message => Time.unscaledTime <= messageUntil && !string.IsNullOrEmpty(message) ? message : null;
}
