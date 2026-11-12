using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// Sets the shuttle down beside the crew's ship when a game starts, so it waits there to be tried (Majeric, 2026-10-05:
/// "I want to test it"). After GameSetUp has put the jalopy where the game begins, the ground is felt for at a few spots
/// round it (to its right and left, then ahead and behind) and the first that is near level and about the jalopy's
/// height takes the shuttle, facing the jalopy's way and moving with that ground. Until then the shuttle rests out of
/// the world (kinematic, touching nothing), and it waits for the jalopy to be parked on the ground however long that
/// takes: a game started in orbit once had it set beside the jalopy in orbit after a few seconds, where it drifted into
/// it and pulled it off its predicted orbit (2026-10-06). Tests that fly it take it over (TakeOver).
[RequireComponent(typeof(Ship))]
public class ShuttleBerth : MonoBehaviour
{
	[Tooltip("How far from the jalopy's centre the widest ring of spots reaches, over four (m)")]
	public float distance = 24;
	[Tooltip("The steepest ground taken (degrees from the jalopy's up)")]
	public float steepest = 10;
	[Tooltip("The shuttle Heliopause > Start Places puts on its pad. Off: it always berths beside the crew's ship (the Solarpunk Shuttle, a third craft)")]
	public bool followsStartPlaces = true;
	[Tooltip("Opens its door once berthed (GameSetUp opens the Start Places shuttle's)")]
	public bool openOnBerth;

	/// The start's berth has happened (or been given up for TakeOver)
	public bool Done { get; private set; }

	/// The shuttle has been set down beside the crew's ship (a berth can find no spot, and the tests stow it)
	public bool Berthed { get; private set; }

	private bool _takenOver;

	private IEnumerator Start()
	{
		// GameSetUp waits a frame for the planets' colliders, then places the jalopy, which falls onto its pad and parks
		// a second or two later: wait for that, counted in frames (a loading frame holds several physics steps, and four
		// steps once came and went before the jalopy had moved), for as long as it takes. At rest meanwhile (here, after
		// every Awake: the Ship's own makes its body dynamic)
		if (!_takenOver)
		{
			Rest();
		}
		for (int i = 0; i < 3; i++)
		{
			yield return null;
		}
		while (!_takenOver && !(Ship.Main && Ship.Main.IsParked))
		{
			yield return null;
		}
		if (!_takenOver)
		{
			Berth();
		}
		Done = true;
	}

	/// Out of the world: kinematic and touching nothing, until berthed
	private void Rest()
	{
		Rigidbody body = GetComponent<Rigidbody>();
		body.isKinematic = true;
		body.detectCollisions = false;
	}

	/// Into the world: a body that falls and collides
	private void Wake()
	{
		Rigidbody body = GetComponent<Rigidbody>();
		body.isKinematic = false;
		body.detectCollisions = true;
	}

	/// For the tests: no berth at the start (it would move the shuttle under them), and the shuttle in the world now
	public void TakeOver()
	{
		_takenOver = true;
		Done = true;
		Wake();
	}

	/// For the tests' start: no berth at the start either, and the shuttle out of the world (as before the start's
	/// berth) until a test berths it or takes it over, so a test of the crew ship never meets it
	public void Stow()
	{
		_takenOver = true;
		Done = true;
		Rest();
	}

	/// Puts the shuttle beside the crew's ship (see the class's note): the first spot, on rings round it widening from
	/// wingtip to wingtip, that is near level, about the jalopy's height and clear of anything else for the shuttle's
	/// size; true when one was found. The rings once began at 24 m, past the elevator's pad, so the shuttle went down on
	/// the grass below it and away from the ship (Majeric, 2026-10-31: "fix the shuttle spawning"). Four spots and a blind guess weren't enough: at the elevator's base all four fell on the
	/// station or its slopes and the guess dropped the shuttle on the station's curved roof, on its side (2026-10-26,
	/// Majeric: "work on your parking skills"). With no spot it stays out of the world rather than go somewhere unlooked at
	public bool Berth()
	{
		Ship main = Ship.Main;
		Ship shuttle = GetComponent<Ship>();
		if (!main || main == shuttle)
		{
			Wake();
			return false;
		}
		Transform jalopy = main.transform;
		Vector3 up = main.Rigidbody.rotation * Vector3.up;
		Vector3 centre = main.Rigidbody.position;
		Quaternion facing = main.Rigidbody.rotation;
		float radius = Radius(shuttle);
		float nearest = radius + Radius(main) + WingGap;
		for (float reach = nearest; reach <= distance * 4; reach += 8)
		{
			for (int k = 0; k < Spots; k++)
			{
				// Right and left first, then round the ring
				float angle = (k % 2 == 0 ? 1 : -1) * (90 + (k / 2) * (360f / Spots));
				Vector3 side = Quaternion.AngleAxis(angle, up) * jalopy.forward;
				Vector3 above = centre + side * reach + up * 20;
				if (!Physics.Raycast(above, -up, out RaycastHit hit, 60, ~0, QueryTriggerInteraction.Ignore) || hit.rigidbody == shuttle.Rigidbody || hit.rigidbody == main.Rigidbody)
				{
					continue;
				}
				if (Vector3.Angle(hit.normal, up) > steepest || Mathf.Abs(Vector3.Dot(hit.point - centre, up)) > HeightRange || !Footing(hit, up, radius, jalopy.forward, out List<Collider> ground) ||
				    !Clear(hit, up, radius, ground, shuttle, main))
				{
					continue;
				}
				Wake();
				shuttle.TeleportTo(hit.point + up * 0.1f, main.VelocityAt(hit.point), facing);
				Berthed = true;
				if (openOnBerth && !shuttle.HatchOpen)
				{
					shuttle.ToggleHatch();
				}
				return true;
			}
		}
		Debug.LogWarning($"Shuttle berth: no level, clear ground within {distance * 4:F0} m of the ship; the shuttle stays out of the world");
		return false;
	}

	/// The room between the two crafts' reaches on the nearest ring (m)
	private const float WingGap = 1;

	/// How many spots each ring tries
	private const int Spots = 16;

	/// How far above or below the jalopy a spot may be (m): the elevator's pad stands on the base station, the ground
	/// beside it 12 m lower
	private const float HeightRange = 20;

	/// A craft's reach from its middle across the ground (m), from its colliders in its own frame: their world bounds
	/// swell on a tilted craft, and this measures the jalopy parked on the far side of a planet
	private static float Radius(Ship craft)
	{
		float radius = 4;
		Quaternion toCraft = Quaternion.Inverse(craft.transform.rotation);
		foreach (Collider part in craft.GetComponentsInChildren<Collider>())
		{
			if (part.isTrigger || !LocalBounds(part, out Bounds bounds))
			{
				continue;
			}
			for (int corner = 0; corner < 8; corner++)
			{
				Vector3 sign = new Vector3((corner & 1) == 0 ? -1 : 1, (corner & 2) == 0 ? -1 : 1, (corner & 4) == 0 ? -1 : 1);
				Vector3 point = toCraft * (part.transform.TransformPoint(bounds.center + Vector3.Scale(bounds.extents, sign)) - craft.transform.position);
				radius = Mathf.Max(radius, new Vector2(point.x, point.z).magnitude);
			}
		}
		return Mathf.Min(radius, 12);
	}

	/// A box's or a mesh's bounds in its collider's own space; false for any other shape
	private static bool LocalBounds(Collider part, out Bounds bounds)
	{
		bounds = default;
		if (part is BoxCollider box)
		{
			bounds = new Bounds(box.center, box.size);
			return true;
		}
		if (part is MeshCollider mesh && mesh.sharedMesh)
		{
			bounds = mesh.sharedMesh.bounds;
			return true;
		}
		return false;
	}

	/// Ground under the whole of the shuttle: at eight points round its reach the ground is within a metre of the spot's
	/// (not the edge of a roof or a terrace); the colliders found are the ground
	private static bool Footing(RaycastHit hit, Vector3 up, float radius, Vector3 forward, out List<Collider> ground)
	{
		ground = new List<Collider> { hit.collider };
		for (int k = 0; k < 8; k++)
		{
			Vector3 offset = Quaternion.AngleAxis(k * 45, up) * forward * radius;
			if (!Physics.Raycast(hit.point + offset + up * 10, -up, out RaycastHit edge, 20, ~0, QueryTriggerInteraction.Ignore) ||
			    Mathf.Abs(Vector3.Dot(edge.point - hit.point, up)) > 1 + radius * Mathf.Tan(10 * Mathf.Deg2Rad))
			{
				return false;
			}
			if (!ground.Contains(edge.collider))
			{
				ground.Add(edge.collider);
			}
		}
		return true;
	}

	/// Nothing but the ground within the shuttle's reach of a spot, from a little above it up to its height
	private static bool Clear(RaycastHit hit, Vector3 up, float radius, List<Collider> ground, Ship shuttle, Ship main)
	{
		Vector3 bottom = hit.point + up * (radius * Mathf.Tan(10 * Mathf.Deg2Rad) + 0.5f + radius);
		Collider[] found = Physics.OverlapCapsule(bottom, bottom + up * 4, radius, ~0, QueryTriggerInteraction.Ignore);
		foreach (Collider other in found)
		{
			if (!ground.Contains(other) && other.attachedRigidbody != shuttle.Rigidbody && other.attachedRigidbody != main.Rigidbody)
			{
				return false;
			}
		}
		return true;
	}
}
