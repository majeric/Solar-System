using System.Collections.Generic;
using UnityEngine;

public class NBodySimulation : MonoBehaviour
{
	private CelestialBody[] bodies;
	private static NBodySimulation instance;

	private void Awake()
	{
		instance = this;
		bodies = FindObjectsByType<CelestialBody>(FindObjectsSortMode.InstanceID);
		GameWorld.Begin(this, bodies);
		Time.fixedDeltaTime = Universe.physicsTimeStep;
		Debug.Log("Setting fixedDeltaTime to: " + Universe.physicsTimeStep);
	}

	private void OnDestroy()
	{
		GameWorld.End(this);
	}

	private void FixedUpdate()
	{
		// On rails the time warp steps the bodies itself, many times a physics step (TimeWarp)
		if (TimeWarp.OnRails)
		{
			return;
		}
		for (int i = 0; i < bodies.Length; i++)
		{
			bodies[i].UpdateVelocity(CalculateBodyAcceleration(i), Universe.physicsTimeStep);
		}

		for (int i = 0; i < bodies.Length; i++)
		{
			bodies[i].UpdatePosition(Universe.physicsTimeStep);
		}
	}

	/// One step of the simulation on rails (TimeWarp): the same semi-implicit Euler as FixedUpdate, on the double
	/// state only, with no physics engine to move the rigidbodies (PlaceOnRails does that once at the end)
	public static void StepOnRails(double dt)
	{
		CelestialBody[] all = Instance.bodies;
		for (int i = 0; i < all.Length; i++)
		{
			all[i].UpdateVelocity(Instance.CalculateBodyAcceleration(i), dt);
		}
		for (int i = 0; i < all.Length; i++)
		{
			all[i].AdvanceOnRails(dt);
		}
	}

	/// Puts every body's rigidbody where its simulation state is, after stepping on rails
	public static void PlaceOnRails()
	{
		foreach (CelestialBody body in Instance.bodies)
		{
			body.PlaceOnRails();
		}
	}

	// Body-to-body gravity in double precision, from the simulation state rather than the float rigidbody positions
	private Vector3d CalculateBodyAcceleration(int index)
	{
		Vector3d acceleration = new Vector3d();
		Vector3d position = bodies[index].SimPosition;
		for (int j = 0; j < bodies.Length; j++)
		{
			if (j == index)
			{
				continue;
			}

			acceleration += Gravity.Pull(bodies[j].SimPosition - position, Gravity.Mu((double)bodies[j].Mass));
		}

		return acceleration;
	}

	public static void ShiftOrigin(Vector3 offset)
	{
		foreach (CelestialBody body in Instance.bodies)
		{
			body.ShiftOrigin(offset);
		}
	}

	/// The bodies' pull on a craft at a point (the astronaut, the ship): the field below, a quarter stronger
	/// (Gravity.CraftScale). A body's own acceleration, and anything moving with a body, takes CalculateAcceleration
	public static Vector3 CraftAcceleration(Vector3 point)
	{
		return CalculateAcceleration(point) * Gravity.CraftScale;
	}

	/// The bodies' pull at a point as they pull each other: for a body's own acceleration (pass it as ignoreBody) and
	/// whatever is carried with one. What a craft feels is CraftAcceleration
	public static Vector3 CalculateAcceleration(Vector3 point, CelestialBody ignoreBody = null)
	{
		Vector3 acceleration = Vector3.zero;
		foreach (CelestialBody body in Instance.bodies)
		{
			if (body != ignoreBody)
			{
				float sqrDst = (body.Position - point).sqrMagnitude;
				Vector3 forceDir = (body.Position - point).normalized;
				// Inside the body (e.g. deep in a gas giant) gravity weakens linearly towards the centre
				acceleration += Gravity.Pull(forceDir, body.Mass, sqrDst, body.radius);
			}
		}

		return acceleration;
	}

	/// Forwards to the world (GameWorld.Current.Bodies); null before the simulation wakes
	public static CelestialBody[] Bodies => GameWorld.Current?.Bodies;

	/// True once a simulation has woken and listed its bodies (not in the menus, the workshop or edit mode)
	public static bool Running => GameWorld.Current != null;

	/// Forwards to the world (GameWorld.CurrentOrScene.Bodies): the running list, else a scene search
	public static CelestialBody[] BodiesOrScene()
	{
		return GameWorld.CurrentOrScene.Bodies;
	}

	/// Adds a body made while running (a companion star)
	public static void Add(CelestialBody body)
	{
		List<CelestialBody> list = new List<CelestialBody>(Instance.bodies);
		if (list.Contains(body))
		{
			return;
		}
		list.Add(body);
		Instance.bodies = list.ToArray();
		if (GameWorld.Current != null)
		{
			GameWorld.Current.Bodies = Instance.bodies;
		}
	}

	private static NBodySimulation Instance
	{
		get
		{
			if (instance == null)
			{
				instance = FindFirstObjectByType<NBodySimulation>();
			}

			return instance;
		}
	}
}