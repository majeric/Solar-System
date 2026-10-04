using UnityEngine;

public class NBodySimulation : MonoBehaviour
{
	private CelestialBody[] bodies;
	private static NBodySimulation instance;

	private void Awake()
	{
		bodies = FindObjectsOfType<CelestialBody>();
		Time.fixedDeltaTime = Universe.physicsTimeStep;
		Debug.Log("Setting fixedDeltaTime to: " + Universe.physicsTimeStep);
	}

	private void FixedUpdate()
	{
		// On rails the time warp steps the bodies itself, many times a physics step (TimeWarp)
		if (TimeWarp.OnRails) return;
		for (var i = 0; i < bodies.Length; i++)
		{
			bodies[i].UpdateVelocity(CalculateBodyAcceleration(i), Universe.physicsTimeStep);
		}

		for (var i = 0; i < bodies.Length; i++)
		{
			bodies[i].UpdatePosition(Universe.physicsTimeStep);
		}
	}

	/// One step of the simulation on rails (TimeWarp): the same semi-implicit Euler as FixedUpdate, on the double
	/// state only, with no physics engine to move the rigidbodies (PlaceOnRails does that once at the end)
	public static void StepOnRails(double dt)
	{
		var all = Instance.bodies;
		for (var i = 0; i < all.Length; i++) all[i].UpdateVelocity(Instance.CalculateBodyAcceleration(i), dt);
		for (var i = 0; i < all.Length; i++) all[i].AdvanceOnRails(dt);
	}

	/// Puts every body's rigidbody where its simulation state is, after stepping on rails
	public static void PlaceOnRails()
	{
		foreach (var body in Instance.bodies) body.PlaceOnRails();
	}

	// Body-to-body gravity in double precision, from the simulation state rather than the float rigidbody positions
	private Vector3d CalculateBodyAcceleration(int index)
	{
		var acceleration = new Vector3d();
		var position = bodies[index].SimPosition;
		for (var j = 0; j < bodies.Length; j++)
		{
			if (j == index)
			{
				continue;
			}

			var offset = bodies[j].SimPosition - position;
			var sqrDst = offset.SqrMagnitude;
			acceleration += offset * (Universe.gravitationalConstant * (double)bodies[j].Mass / (sqrDst * System.Math.Sqrt(sqrDst)));
		}

		return acceleration;
	}

	public static void ShiftOrigin(Vector3 offset)
	{
		foreach (var body in Instance.bodies)
		{
			body.ShiftOrigin(offset);
		}
	}

	public static Vector3 CalculateAcceleration(Vector3 point, CelestialBody ignoreBody = null)
	{
		var acceleration = Vector3.zero;
		foreach (var body in Instance.bodies)
		{
			if (body != ignoreBody)
			{
				var sqrDst = (body.Position - point).sqrMagnitude;
				var forceDir = (body.Position - point).normalized;
				var radius = body.radius;
				if (sqrDst < radius * radius)
				{
					// Inside the body (e.g. deep in a gas giant): only the mass below pulls, so for a uniform sphere
					// gravity weakens linearly towards the centre instead of growing without bound
					acceleration += forceDir * Universe.gravitationalConstant * body.Mass * Mathf.Sqrt(sqrDst) / (radius * radius * radius);
				}
				else
				{
					acceleration += forceDir * Universe.gravitationalConstant * body.Mass / sqrDst;
				}
			}
		}

		return acceleration;
	}

	public static CelestialBody[] Bodies => Instance.bodies;

	/// Adds a body made while running (a companion star)
	public static void Add(CelestialBody body)
	{
		var list = new System.Collections.Generic.List<CelestialBody>(Instance.bodies);
		if (list.Contains(body)) return;
		list.Add(body);
		Instance.bodies = list.ToArray();
	}

	private static NBodySimulation Instance
	{
		get
		{
			if (instance == null)
			{
				instance = FindObjectOfType<NBodySimulation>();
			}

			return instance;
		}
	}
}