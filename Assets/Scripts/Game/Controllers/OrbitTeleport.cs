using System.Collections.Generic;
using UnityEngine;

/// Debug jump: J teleports the piloted ship into a circular orbit round the body locked on the HUD (it replaced one
/// number key per planetary system, which meant remembering which number was which).
/// Where no stable orbit exists (e.g. around one of two close twins) the ship is parked at one of the group's
/// Lagrange points - L1 (sunward) for the main body, L2 (beyond it) for its binary partner - and an autopilot
/// holds it there with small corrections, since both points are unstable.
/// Any thrust input hands control back to the pilot.
/// On foot, Shift and J stand the astronaut on the surface of the locked body instead.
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
	private List<int> stationGroup;
	private float stationDistance;
	private int stationPoint;
	private string stationName;
	private string message;
	private float messageUntil;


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

		GetState(GameWorld.Current.Bodies, out float[] masses, out Vector3[] positions, out Vector3[] velocities, out _);
		int root = System.Array.IndexOf(OrbitHierarchy.FindPrimaries(masses, positions), -1);
		Vector3 target = StationTarget(stationGroup, root, masses, positions, velocities, stationDistance, stationPoint, out Vector3 targetVelocity);
		Rigidbody rb = ship.Rigidbody;
		Vector3 acceleration = StationAcceleration(target, targetVelocity, rb.position, rb.linearVelocity, stationStiffness);
		rb.AddForce(Vector3.ClampMagnitude(acceleration, ship.thrustStrength), ForceMode.Acceleration);
	}

	private void Update()
	{
		// A debug tool (Settings). Every ship has one: only the craft being flown (else the crew's ship) answers J
		if (Time.timeScale == 0 || !DebugTools.Enabled || !GameInput.JumpToTarget.WasPressedThisFrame() || Ship.Flown != ship)
		{
			return;
		}

		bool shift = GameInput.Shift.IsPressed();
		NavTarget target = Hud.Instance ? Hud.Instance.LockedTarget : null;
		CelestialBody body = target != null && target.Kind == NavTargetKind.Body ? target.Body : null;
		if (target == null || !target.Exists)
		{
			ShowMessage($"Lock a target first ({GameInput.KeyName(GameInput.Targets)} or click), then {GameInput.KeyName(GameInput.JumpToTarget)} to jump to it");
			return;
		}

		// A place that isn't a body (a belt hill, the dock): to the hold point the autopilot would wait at
		if (!body)
		{
			if (!ship.IsPiloted || shift)
			{
				return;
			}
			if (!target.TryGetHold(out Vector3 hold, out Vector3 holdVelocity, out _, out Vector3 holdUp))
			{
				ShowMessage($"No place to jump to off {target.Name}");
				return;
			}

			if (!target.TryGetHoldFacing(out Vector3 facing))
			{
				facing = target.Position - hold;
			}
			ship.TeleportTo(hold, holdVelocity, Quaternion.LookRotation(facing, holdUp));
			ShowMessage($"Off {target.Name}  ({target.SurfaceDistance(hold):N0} m)");
			return;
		}

		if (ship.IsPiloted && !shift)
		{
			TeleportToOrbitAround(body);
		}
		else if (!ship.IsPiloted && shift)
		{
			PlayerController player = GameWorld.CurrentOrScene.ActivePlayer;
			if (player)
			{
				ShowMessage(GameSetUp.PlacePlayerOnSurface(body, player) ? $"Standing on {body.bodyName}" : $"{body.bodyName} has no surface to stand on");
			}
		}
	}

	/// A system's member: its main body, or one of its moons
	private bool TryGetSystemMember(int systemIndex, ref int memberIndex, out int target)
	{
		GetState(GameWorld.Current.Bodies, out float[] masses, out Vector3[] positions, out _, out _);
		// The hierarchy doesn't change during play, so the systems are worked out once
		systems ??= OrbitHierarchy.Systems(masses, positions);
		target = -1;
		if (systemIndex >= systems.Count)
		{
			return false;
		}

		List<int> system = systems[systemIndex];
		memberIndex %= system.Count;
		target = system[memberIndex];
		return true;
	}

	public void TeleportToOrbit(int systemIndex, int memberIndex = 0)
	{
		CelestialBody[] bodies = GameWorld.Current.Bodies;
		GetState(bodies, out float[] masses, out Vector3[] positions, out Vector3[] velocities, out float[] radii);
		if (!TryGetSystemMember(systemIndex, ref memberIndex, out int target))
		{
			return;
		}

		bool orbiting = CalculateOrbit(target, masses, positions, velocities, radii, orbitRadiusMultiplier, maxHillFraction, minRadiusMultiplier,
			out Vector3 orbitPosition, out Vector3 orbitVelocity, out Vector3 up, out List<int> group, out float stationPointDistance, out int lagrangePoint);

		// In orbit: face along the orbit, pitched down past the horizon (which dips further the lower the orbit)
		// so the body fills the lower part of the view. At a Lagrange point: face the body.
		Vector3 forward = orbiting ? Vector3.Normalize(orbitVelocity - velocities[target]) : Vector3.Normalize(positions[target] - orbitPosition);
		float orbitRadius = (orbitPosition - positions[target]).magnitude;
		float horizonDip = Mathf.Acos(Mathf.Clamp01(radii[target] / orbitRadius)) * Mathf.Rad2Deg;
		Quaternion rotation = orbiting
			? Quaternion.LookRotation(Quaternion.AngleAxis(horizonDip + 12, Vector3.Cross(up, forward)) * forward, up)
			: Quaternion.LookRotation(forward, up);
		ship.TeleportTo(orbitPosition, orbitVelocity, rotation);
		stationGroup = orbiting ? null : group;
		stationDistance = stationPointDistance;
		stationPoint = lagrangePoint;
		stationName = bodies[target].bodyName;

		float altitude = (orbitPosition - positions[target]).magnitude - radii[target];
		message = orbiting
			? $"Orbiting {bodies[target].bodyName}  (altitude {altitude:N0})"
			: $"{bodies[target].bodyName} has no stable orbit - parked at L{lagrangePoint} (distance {altitude:N0})";
		messageUntil = Time.unscaledTime + 3;
	}

	/// Where the ship would park around a body right now (orbit, or Lagrange point if there's no stable orbit):
	/// the position and velocity to arrive with. Returns true for an orbit, false for a Lagrange point.
	public bool PlanArrival(CelestialBody body, out Vector3 position, out Vector3 velocity)
	{
		CelestialBody[] bodies = GameWorld.Current.Bodies;
		GetState(bodies, out float[] masses, out Vector3[] positions, out Vector3[] velocities, out float[] radii);
		return CalculateOrbit(System.Array.IndexOf(bodies, body), masses, positions, velocities, radii, orbitRadiusMultiplier, maxHillFraction, minRadiusMultiplier,
			out position, out velocity, out _, out _, out _, out _);
	}

	/// Start holding station at a body's Lagrange point (for bodies with no stable orbit), without teleporting
	public void HoldStation(CelestialBody body)
	{
		CelestialBody[] bodies = GameWorld.Current.Bodies;
		GetState(bodies, out float[] masses, out Vector3[] positions, out Vector3[] velocities, out float[] radii);
		bool orbiting = CalculateOrbit(System.Array.IndexOf(bodies, body), masses, positions, velocities, radii, orbitRadiusMultiplier, maxHillFraction, minRadiusMultiplier,
			out _, out _, out _, out List<int> group, out float pointDistance, out int lagrangePoint);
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
		GetState(GameWorld.Current.Bodies, out float[] masses, out Vector3[] positions, out _, out _);
		systems ??= OrbitHierarchy.Systems(masses, positions);
		int index = System.Array.IndexOf(GameWorld.Current.Bodies, body);
		for (int s = 0; s < systems.Count; s++)
		{
			int member = systems[s].IndexOf(index);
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
		int[] primary = OrbitHierarchy.FindPrimaries(masses, positions);
		int root = System.Array.IndexOf(primary, -1);

		// Orbital plane of the whole system (total angular momentum), so the ship orbits prograde
		Vector3 normal = Vector3.zero;
		for (int i = 0; i < masses.Length; i++)
		{
			normal += masses[i] * Vector3.Cross(positions[i] - positions[root], velocities[i] - velocities[root]);
		}

		normal = normal.sqrMagnitude > 0 ? normal.normalized : Vector3.up;

		// Orbit radius: a comfortable height, but well inside the Hill radius with respect to every body at least
		// as heavy as this one (not just its primary: a twin's partner limits it far more than the sun does)
		float radius = radii[target] * radiusMultiplier;
		float cap = float.MaxValue;
		for (int j = 0; j < masses.Length; j++)
		{
			if (j != target && masses[j] >= masses[target])
			{
				float hillRadius = (positions[target] - positions[j]).magnitude * Mathf.Pow(masses[target] / (3 * masses[j]), 1 / 3f);
				cap = Mathf.Min(cap, hillRadius * maxHillFraction);
			}
		}

		float minRadius = radii[target] * minRadiusMultiplier;
		if (cap >= minRadius)
		{
			radius = Mathf.Clamp(radius, minRadius, cap);

			// Start on the sunlit side of the body (for the sun itself, any direction in the plane)
			Vector3 toSun = target == root ? Vector3.Cross(normal, Vector3.right) : positions[root] - positions[target];
			Vector3 radial = Vector3.ProjectOnPlane(toSun, normal).normalized;
			float speed = Gravity.CircularSpeed(Gravity.CraftMu(masses[target]), radius);
			orbitPosition = positions[target] + radial * radius;
			orbitVelocity = velocities[target] + Vector3.Cross(normal, radial) * speed;
			up = radial;
			return true;
		}

		// No stable orbit: park at a Lagrange point of the body's local group (the body, its binary partner and their
		// satellites), about one Hill radius from the group's centre of mass: L1 towards the sun for the group's main
		// body, L2 on the far side for a binary partner, so the two keys give two different views
		group = new List<int>();
		for (int i = 0; i < masses.Length; i++)
		{
			bool inGroup = i == target || primary[i] == target || (primary[target] != root && (i == primary[target] || primary[i] == primary[target]));
			if (inGroup)
			{
				group.Add(i);
			}
		}

		GroupCentre(group, masses, positions, velocities, out float groupMass, out Vector3 groupCentre, out _);
		float orbitDistance = (groupCentre - positions[root]).magnitude;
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
		GroupCentre(group, masses, positions, velocities, out _, out Vector3 centre, out Vector3 velocity);
		Vector3 fromSun = centre - positions[root];
		Vector3 angularVelocity = Vector3.Cross(fromSun, velocity - velocities[root]) / fromSun.sqrMagnitude;
		Vector3 offset = fromSun.normalized * (lagrangePoint == 1 ? -distance : distance);
		targetVelocity = velocity + Vector3.Cross(angularVelocity, offset);
		return centre + offset;
	}

	/// Critically damped correction towards the station. At L1/L2 gravity already supplies the co-rotating
	/// motion, so the autopilot only has to counter the slow drift away from the point.
	public static Vector3 StationAcceleration(Vector3 target, Vector3 targetVelocity, Vector3 position, Vector3 velocity, float stiffness)
	{
		float damping = 2 * Mathf.Sqrt(stiffness);
		return (target - position) * stiffness + (targetVelocity - velocity) * damping;
	}

	private static void GetState(CelestialBody[] bodies, out float[] masses, out Vector3[] positions, out Vector3[] velocities, out float[] radii)
	{
		masses = new float[bodies.Length];
		positions = new Vector3[bodies.Length];
		velocities = new Vector3[bodies.Length];
		radii = new float[bodies.Length];
		for (int i = 0; i < bodies.Length; i++)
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
		foreach (int i in group)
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
