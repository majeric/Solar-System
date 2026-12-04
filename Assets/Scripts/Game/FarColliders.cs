using System.Collections.Generic;
using UnityEngine;

/// Keeps a body's colliders out of the physics engine while nothing that can touch them is near. Every planet, moon and
/// station is a kinematic body moved each physics step, so the engine refits and re-pairs all of their thousands of
/// colliders every step, however far away they are; with the Ark, Humble Abode and Fair Weather that came to about 6 ms
/// a step and tipped the game into a spiral of catch-up steps (to-do physics-death-spiral). A body is in physics while
/// the camera, or any body the engine moves (dynamic, asleep or not), is within its radius and a margin, or will be
/// within the next few seconds at its speed; it leaves only well past that. Rigidbody.detectCollisions is the switch:
/// it takes the colliders out of the simulation, while ray and shape casts still hit them.
[DefaultExecutionOrder(-700)]
public class FarColliders : MonoBehaviour
{
	/// Beyond a body's radius, how near a mover keeps its colliders in (m)
	private const float Margin = 5000;
	/// How far ahead along a mover's speed relative to the body is looked (s of game time)
	private const float Lookahead = 4;
	/// A body leaves physics only when every mover is this many times further than the distance that brings it in
	private const float LeaveFactor = 1.5f;
	/// How often the scene's movers and bodies are gathered again (s, real time)
	private const float GatherEvery = 1;

	private struct Managed
	{
		public Rigidbody Body;
		public CelestialBody Celestial;
		public float Radius;
		public bool In;
	}

	private readonly List<Managed> _bodies = new();
	private readonly List<Rigidbody> _movers = new();
	private float _nextGather;
	private int _remeasure;

	/// How many bodies are in physics, of how many looked after (for the debug readouts)
	public static int BodiesIn { get; private set; }
	public static int BodiesManaged { get; private set; }

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	private static void Install()
	{
		if (FindAnyObjectByType<FarColliders>())
		{
			return;
		}
		GameObject go = new GameObject("Far Colliders");
		DontDestroyOnLoad(go);
		go.AddComponent<FarColliders>();
	}

	private void FixedUpdate()
	{
		if (Time.realtimeSinceStartup >= _nextGather)
		{
			_nextGather = Time.realtimeSinceStartup + GatherEvery;
			Gather();
		}
		Camera camera = Camera.main;
		Vector3 eye = camera ? camera.transform.position : Vector3.zero;
		float ahead = Lookahead * Mathf.Max(1, Time.timeScale);
		int inCount = 0;
		for (int i = 0; i < _bodies.Count; i++)
		{
			Managed m = _bodies[i];
			if (!m.Body)
			{
				continue;
			}
			if (!m.Body.isKinematic)
			{
				// Something else has made it a moving body: hand it back whole
				if (!m.In)
				{
					m.Body.detectCollisions = true;
					m.In = true;
					_bodies[i] = m;
				}
				inCount++;
				continue;
			}
			bool near = Near(m, eye, ahead, m.In ? LeaveFactor : 1);
			if (near != m.In)
			{
				m.In = near;
				m.Body.detectCollisions = near;
				_bodies[i] = m;
			}
			if (m.In)
			{
				inCount++;
			}
		}
		BodiesIn = inCount;
		BodiesManaged = _bodies.Count;
	}

	/// Whether the camera or any mover is within the body's reach (scaled by factor), now or within the lookahead
	private bool Near(Managed m, Vector3 eye, float ahead, float factor)
	{
		Vector3 centre = m.Body.position;
		float reach = (m.Radius + Margin) * factor;
		if ((eye - centre).sqrMagnitude < reach * reach)
		{
			return true;
		}
		Vector3 bodyVelocity = m.Celestial ? m.Celestial.Velocity : Vector3.zero;
		foreach (Rigidbody mover in _movers)
		{
			if (!mover || mover.isKinematic)
			{
				continue;
			}
			Vector3 offset = mover.position - centre;
			float reachAhead = reach + (mover.linearVelocity - bodyVelocity).magnitude * ahead;
			if (offset.sqrMagnitude < reachAhead * reachAhead)
			{
				return true;
			}
		}
		return false;
	}

	/// The movers (every body the engine moves) and the bodies looked after: each celestial body and each Ark ring,
	/// with a radius to measure from. A body already looked after keeps its state.
	private void Gather()
	{
		_movers.Clear();
		Rigidbody[] all = FindObjectsByType<Rigidbody>(FindObjectsSortMode.None);
		HashSet<Rigidbody> known = new HashSet<Rigidbody>();
		for (int i = _bodies.Count - 1; i >= 0; i--)
		{
			if (!_bodies[i].Body)
			{
				_bodies.RemoveAt(i);
				continue;
			}
			known.Add(_bodies[i].Body);
		}
		// Colliders come and go under a body (streamed cells), so one body a gather is measured again
		if (_bodies.Count > 0)
		{
			_remeasure = (_remeasure + 1) % _bodies.Count;
			Managed again = _bodies[_remeasure];
			again.Radius = RadiusOf(again.Body);
			_bodies[_remeasure] = again;
		}
		foreach (Rigidbody body in all)
		{
			if (!body.isKinematic)
			{
				_movers.Add(body);
			}
			if (known.Contains(body))
			{
				continue;
			}
			float radius = RadiusOf(body);
			if (radius > 0)
			{
				_bodies.Add(new Managed
				{
					Body = body,
					Celestial = body.GetComponent<CelestialBody>(),
					Radius = radius,
					In = body.detectCollisions
				});
			}
		}
	}

	/// A body's reach from its centre: its radius (a celestial body's, an Ark ring's ark's) or its furthest collider's
	/// bounds, whichever is further, as some carry colliders well past their surface (the Sun's reach is 1,400 km);
	/// 0 for anything not looked after
	private static float RadiusOf(Rigidbody body)
	{
		float radius;
		CelestialBody celestial = body.GetComponent<CelestialBody>();
		ArkRing ring = body.GetComponent<ArkRing>();
		if (celestial)
		{
			radius = celestial.radius;
		}
		else if (ring && ring.Body)
		{
			radius = ring.Body.radius;
		}
		else
		{
			return 0;
		}
		Vector3 centre = body.position;
		foreach (Collider collider in body.GetComponentsInChildren<Collider>(true))
		{
			if (collider.attachedRigidbody != body)
			{
				continue;
			}
			Bounds bounds = collider.bounds;
			radius = Mathf.Max(radius, (bounds.center - centre).magnitude + bounds.extents.magnitude);
		}
		return radius;
	}
}
