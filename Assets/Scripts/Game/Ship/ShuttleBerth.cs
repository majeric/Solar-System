using System.Collections;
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
	[Tooltip("How far from the jalopy's centre the spots tried are (m)")]
	public float distance = 24;
	[Tooltip("The steepest ground taken (degrees from the jalopy's up)")]
	public float steepest = 10;

	/// The start's berth has happened (or been given up for TakeOver)
	public bool Done { get; private set; }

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

	/// Puts the shuttle beside the crew's ship (see the class's note); true when it found ground
	public bool Berth()
	{
		Wake();
		Ship main = Ship.Main;
		Ship shuttle = GetComponent<Ship>();
		if (!main || main == shuttle)
		{
			return false;
		}
		Transform jalopy = main.transform;
		Vector3 up = main.Rigidbody.rotation * Vector3.up;
		Vector3 centre = main.Rigidbody.position;
		Quaternion facing = main.Rigidbody.rotation;
		foreach (Vector3 side in new[] { jalopy.right, -jalopy.right, jalopy.forward, -jalopy.forward })
		{
			Vector3 above = centre + side * distance + up * 20;
			if (!Physics.Raycast(above, -up, out RaycastHit hit, 60, ~0, QueryTriggerInteraction.Ignore) || hit.rigidbody == shuttle.Rigidbody || hit.rigidbody == main.Rigidbody)
			{
				continue;
			}
			if (Vector3.Angle(hit.normal, up) > steepest || Mathf.Abs(Vector3.Dot(hit.point - centre, up)) > 8)
			{
				continue;
			}
			shuttle.TeleportTo(hit.point + up * 0.1f, main.VelocityAt(hit.point), facing);
			return true;
		}

		shuttle.TeleportTo(centre + jalopy.right * (distance + 6), main.VelocityAt(centre), facing);
		return false;
	}
}
