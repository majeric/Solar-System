using System.Collections.Generic;
using UnityEngine;

/// Keeps a body's colliders out of the physics engine while nothing that can touch them is near. Every planet, moon and
/// station is a kinematic body moved each physics step, so the engine refits and re-pairs all of their thousands of
/// colliders every step, however far away they are; with the Ark, Humble Abode and Fair Weather that came to about 6 ms
/// a step and tipped the game into a spiral of catch-up steps (to-do physics-death-spiral). A body is in physics while
/// the camera, or any body the engine moves (dynamic, asleep or not), is within its radius and a margin, or will be
/// within the next few seconds at its speed; it leaves only well past that. Rigidbody.detectCollisions takes the
/// colliders out of the simulation, and out of ray and shape casts too (measured 2026-12-04: a ray at the elevator's pad
/// missed with it off and hit the deck with it on), so anything that looks for ground on a far body asks for it first
/// (Hold). That alone was not enough: the engine still moved every collider of a body left out each step, and the Ark's
/// four rings, 2,000 km from the astronaut, were a millisecond of a 1.7 ms step (measured 2026-12-10). So a body left
/// out has its colliders switched off as well, and the ones switched off are switched on again as it comes back in.
/// The small bodies moved by hand (a habitat's lifts and monorail cars, far trains and elevator cars) are looked after
/// the same way, by their colliders alone: their detectCollisions is others' to set (a shuttle's berth).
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
		/// A small body moved by hand, not a celestial body or an Ark ring: only its colliders are switched
		public bool Small;
	}

	private readonly List<Managed> _bodies = new();
	/// Bodies brought into physics by Hold, and until when (s, real time)
	private static readonly Dictionary<Rigidbody, float> Held = new();
	/// The colliders switched off on each body left out, to switch on again as it comes back in
	private static readonly Dictionary<Rigidbody, List<Collider>> Off = new();

	/// Brings a body's colliders into physics at once, for casts at it, and keeps them in for a few seconds (real time),
	/// long enough for whatever is put there to come near it; the start's search for ground on a pad a million
	/// kilometres from the astronaut found none without this (Majeric, 2026-12-04: "I start in the middle of space")
	public static void Hold(Rigidbody body, float seconds = 5)
	{
		if (!body)
		{
			return;
		}
		Held[body] = Time.realtimeSinceStartup + seconds;
		Switch(body, true);
		if (!body.detectCollisions)
		{
			body.detectCollisions = true;
		}
	}

	/// Switches off every collider of a body that is on, remembering which, or switches those back on. Colliders
	/// something else had switched off stay off
	private static void Switch(Rigidbody body, bool on)
	{
		if (on)
		{
			if (Off.TryGetValue(body, out List<Collider> back))
			{
				foreach (Collider collider in back)
				{
					if (collider)
					{
						collider.enabled = true;
					}
				}
				Off.Remove(body);
			}
			return;
		}
		if (!Off.TryGetValue(body, out List<Collider> off))
		{
			off = new List<Collider>();
			Off[body] = off;
		}
		foreach (Collider collider in body.GetComponentsInChildren<Collider>(true))
		{
			if (collider.enabled && collider.attachedRigidbody == body)
			{
				collider.enabled = false;
				off.Add(collider);
			}
		}
	}

	/// Brings a body into physics or leaves it out: its colliders, and for a celestial body or a ring its collisions
	private static void Bring(Managed m, bool near)
	{
		if (near)
		{
			Switch(m.Body, true);
		}
		if (!m.Small)
		{
			m.Body.detectCollisions = near;
		}
		if (!near)
		{
			Switch(m.Body, false);
		}
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		Held.Clear();
		Off.Clear();
	}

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
		GameObject go = new("Far Colliders");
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
					Bring(m, true);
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
				Bring(m, near);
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
		if (Held.TryGetValue(m.Body, out float until))
		{
			if (Time.realtimeSinceStartup < until)
			{
				return true;
			}
			Held.Remove(m.Body);
		}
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

	/// The movers (every body the engine moves) and the bodies looked after: each celestial body, each Ark ring and
	/// each small body moved by hand, with a radius to measure from. A body already looked after keeps its state.
	private void Gather()
	{
		_movers.Clear();
		Rigidbody[] all = FindObjectsByType<Rigidbody>(FindObjectsSortMode.None);
		HashSet<Rigidbody> known = new();
		for (int i = _bodies.Count - 1; i >= 0; i--)
		{
			if (!_bodies[i].Body)
			{
				Off.Remove(_bodies[i].Body);
				_bodies.RemoveAt(i);
				continue;
			}
			known.Add(_bodies[i].Body);
		}
		// Colliders come and go under a body (streamed cells), so one body a gather is measured again. A body left out
		// keeps its measure (colliders switched off have no bounds); any collider it has gained since is switched off
		if (_bodies.Count > 0)
		{
			_remeasure = (_remeasure + 1) % _bodies.Count;
			Managed again = _bodies[_remeasure];
			if (again.In)
			{
				float measured = RadiusOf(again.Body, out _);
				again.Radius = measured > 0 ? measured : again.Radius;
				_bodies[_remeasure] = again;
			}
			else if (again.Body.isKinematic)
			{
				Switch(again.Body, false);
			}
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
			float radius = RadiusOf(body, out bool small);
			if (radius > 0)
			{
				_bodies.Add(new Managed
				{
					Body = body,
					Celestial = body.GetComponent<CelestialBody>(),
					Radius = radius,
					In = small || body.detectCollisions,
					Small = small
				});
			}
		}
	}

	/// A body's reach from its centre: its radius (a celestial body's, an Ark ring's ark's) or its furthest collider's
	/// bounds, whichever is further, as some carry colliders well past their surface (the Sun's reach is 1,400 km); a
	/// small body moved by hand reaches as far as its furthest collider. 0 for anything not looked after: the
	/// astronaut and the craft (their colliders are their own and their berths' to switch), bodies the engine moves,
	/// and bodies with no collider on
	private static float RadiusOf(Rigidbody body, out bool small)
	{
		float radius;
		small = false;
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
		else if (body.isKinematic && !ring && !body.GetComponent<GravityObject>())
		{
			radius = 0;
			small = true;
		}
		else
		{
			return 0;
		}
		Vector3 centre = body.position;
		foreach (Collider collider in body.GetComponentsInChildren<Collider>(true))
		{
			if (collider.attachedRigidbody != body || (small && !collider.enabled))
			{
				continue;
			}
			Bounds bounds = collider.bounds;
			radius = Mathf.Max(radius, (bounds.center - centre).magnitude + bounds.extents.magnitude);
		}
		return radius;
	}
}
