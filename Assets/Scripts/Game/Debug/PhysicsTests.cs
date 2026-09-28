#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

/// Regression tests for how the astronaut, the ship and the physics behave, run in play mode in the real scene (they
/// need the n-body simulation, the habitat's spin and the generated town). Run them all after any change to the
/// player, the ship or the physics: PhysicsTests.Run() from the editor (or tools/physics-tests.sh), then read Status
/// and Report. The tests run in order and each leaves the scene as the next expects: they start from the game's own
/// start, the astronaut beside the ship on Fair Weather's pad.
public class PhysicsTests : MonoBehaviour
{
	public static string Status = "idle";   // idle, running <test>, passed, failed
	public static string Report = "";

	private readonly StringBuilder _report = new();
	private bool _failed;
	private string _failure;

	private static readonly (string name, Func<PhysicsTests, IEnumerator> test)[] Tests =
	{
		("Stand still on the habitat's pad", t => t.StandStillOnPad()),
		("Leave the pilot's seat parked on the pad", t => t.LeavePilotSeatOnPad()),
		("Ride a monorail car", t => t.RideMonorail()),
		("Leave the pilot's seat in orbit", t => t.LeavePilotSeatInOrbit()),
		("Stand still on a planet", t => t.StandStillOnPlanet()),
	};

	/// Runs the tests whose names contain filter (all of them if it's empty)
	public static string Run(string filter = "")
	{
		if (!Application.isPlaying) return "Enter play mode first";
		var existing = FindFirstObjectByType<PhysicsTests>();
		if (existing) Destroy(existing.gameObject);
		var runner = new GameObject("Physics Tests").AddComponent<PhysicsTests>();
		runner.StartCoroutine(runner.RunAll(filter ?? ""));
		return "started";
	}

	private IEnumerator RunAll(string filter)
	{
		Status = "running";
		Report = "";
		var passed = 0;
		var failed = 0;

		// Let the game finish setting up (GameSetUp waits a frame; the town builds its meshes) and the astronaut settle
		while (Time.time < 4) yield return null;

		foreach (var (name, test) in Tests.Where(t => t.name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0))
		{
			Status = "running " + name;
			_failed = false;
			_failure = null;
			var routine = test(this);
			var t0 = Time.time;
			while (true)
			{
				object current;
				try
				{
					if (!routine.MoveNext()) break;
					current = routine.Current;
				}
				catch (Exception e)
				{
					Fail("threw " + e.GetType().Name + ": " + e.Message);
					break;
				}

				if (_failed) break;
				yield return current;
			}

			var line = (_failed ? "FAIL " : "PASS ") + name + $" ({Time.time - t0:F0} s)" + (_failed ? ": " + _failure : "");
			_report.AppendLine(line);
			Debug.Log("PHYSTEST " + line);
			if (_failed) failed++;
			else passed++;
			Report = _report.ToString();
		}

		Status = failed == 0 ? $"passed {passed}" : $"failed {failed} of {passed + failed}";
		Debug.Log("PHYSTEST " + Status);
	}

	private void Fail(string message)
	{
		if (_failed) return;
		_failed = true;
		_failure = message;
	}

	private void Check(bool condition, string message)
	{
		if (!condition) Fail(message);
	}

	private void Note(string text) => _report.AppendLine("    " + text);

	private static PlayerController Player => FindFirstObjectByType<PlayerController>(FindObjectsInactive.Include);
	private static Ship Ship => FindFirstObjectByType<Ship>();

	private static IEnumerator Seconds(float seconds)
	{
		var end = Time.time + seconds;
		while (Time.time < end) yield return new WaitForFixedUpdate();
	}

	// ---- the tests

	/// Standing still on the spinning habitat's floor, the astronaut stays put on it
	private IEnumerator StandStillOnPad()
	{
		var player = Player;
		var habitat = FindFirstObjectByType<SpinHabitat>();
		Check(habitat, "no habitat in the scene");
		if (!habitat) yield break;
		yield return Seconds(1);
		var start = habitat.ToLocal(player.Rigidbody.position);
		var worst = 0f;
		for (var end = Time.time + 5; Time.time < end;)
		{
			yield return new WaitForFixedUpdate();
			var p = player.Rigidbody.position;
			worst = Mathf.Max(worst, (player.Rigidbody.linearVelocity - habitat.VelocityAt(p)).magnitude);
		}

		var drift = (habitat.ToLocal(player.Rigidbody.position) - start).magnitude;
		Note($"drift {drift:F3} m, fastest against the floor {worst:F2} m/s");
		Check(drift < 0.1f, $"drifted {drift:F2} m over 5 s");
		Check(worst < 0.5f, $"moved against the floor at {worst:F2} m/s");
	}

	/// Leaving the pilot's seat with the ship parked on the pad: the astronaut stands up in the cabin and stays there
	private IEnumerator LeavePilotSeatOnPad()
	{
		var ship = Ship;
		ship.PilotShip();
		yield return Seconds(1);
		ship.TogglePiloting();
		yield return CabinStays(ship, 6, 0.6f, 1.5f);
	}

	/// Leaving the pilot's seat in orbit, floating in the cabin: the astronaut drifts gently with the ship, never
	/// flung about it
	private IEnumerator LeavePilotSeatInOrbit()
	{
		var ship = Ship;
		var body = FindObjectsByType<CelestialBody>(FindObjectsSortMode.None).FirstOrDefault(b => b.bodyName == "Humble Abode");
		Check(body, "no Humble Abode to orbit");
		if (!body) yield break;
		ship.PilotShip();
		yield return new WaitForFixedUpdate();
		ship.GetComponent<OrbitTeleport>().TeleportToOrbitAround(body);
		yield return Seconds(3);
		ship.TogglePiloting();
		yield return CabinStays(ship, 8, 0.6f, 3);
	}

	/// Standing still on a turning planet (Humble Abode), the astronaut stays put on its surface
	private IEnumerator StandStillOnPlanet()
	{
		var body = FindObjectsByType<CelestialBody>(FindObjectsSortMode.None).FirstOrDefault(b => b.bodyName == "Humble Abode");
		Check(body, "no Humble Abode");
		if (!body) yield break;
		var player = Player;
		if (!player.gameObject.activeInHierarchy) Ship.TogglePiloting();
		Check(GameSetUp.PlacePlayerOnSurface(body, player), "couldn't place the astronaut on Humble Abode");
		yield return Seconds(4);   // land and settle
		var frame = RotatingFrame.Of(body);
		var start = frame != null ? frame.ToLocal(player.Rigidbody.position) : player.Rigidbody.position - body.Position;
		var worst = 0f;
		for (var end = Time.time + 5; Time.time < end;)
		{
			yield return new WaitForFixedUpdate();
			worst = Mathf.Max(worst, (player.Rigidbody.linearVelocity - body.VelocityAt(player.Rigidbody.position)).magnitude);
		}

		var now = frame != null ? frame.ToLocal(player.Rigidbody.position) : player.Rigidbody.position - body.Position;
		var drift = (now - start).magnitude;
		Note($"drift {drift:F3} m, fastest against the ground {worst:F2} m/s, {player.debugMode} on {player.debugGround}");
		Check(player.debugMode == "ground", "not standing on the ground: " + player.debugMode);
		Check(drift < 0.1f, $"drifted {drift:F2} m over 5 s");
		Check(worst < 0.5f, $"moved against the ground at {worst:F2} m/s");
	}

	/// Watches the astronaut in the ship's cabin for a while: never faster than maxSpeed against the ship, and no
	/// further than maxMove from where they stood up
	private IEnumerator CabinStays(Ship ship, float seconds, float maxSpeed, float maxMove)
	{
		var player = Player;
		yield return new WaitForFixedUpdate();
		Check(player.gameObject.activeInHierarchy, "the astronaut wasn't switched back on");
		var rb = ship.Rigidbody;
		Vector3 Local() => Quaternion.Inverse(rb.rotation) * (player.Rigidbody.position - rb.position);
		var start = Local();
		float worst = 0, furthest = 0, worstAt = 0;
		var t0 = Time.time;
		for (var end = Time.time + seconds; Time.time < end;)
		{
			yield return new WaitForFixedUpdate();
			var p = player.Rigidbody.position;
			var speed = (player.Rigidbody.linearVelocity - ship.VelocityAt(p)).magnitude;
			if (Time.time - t0 > 0.5f && speed > worst)   // (the first half second is settling onto the floor)
			{
				worst = speed;
				worstAt = Time.time - t0;
			}

			furthest = Mathf.Max(furthest, (Local() - start).magnitude);
		}

		Note($"fastest against the ship {worst:F2} m/s at {worstAt:F2} s, furthest from the seat {furthest:F2} m");
		Check(worst < maxSpeed, $"moved against the ship at up to {worst:F2} m/s");
		Check(furthest < maxMove, $"ended up {furthest:F2} m from where they stood up");
	}

	/// Standing in a monorail car through its stops and runs: the astronaut rides with it, never sliding along it
	private IEnumerator RideMonorail()
	{
		var car = FindObjectsByType<FairWeather.MonorailCar>(FindObjectsSortMode.None).FirstOrDefault(c => c.train == 0 && c.index == 1);
		Check(car, "no monorail car");
		if (!car) yield break;
		var player = Player;
		var rb = player.Rigidbody;
		var up = car.Body.rotation * Vector3.up;
		var p = car.Body.position + up * 1.05f + car.Body.rotation * Vector3.forward * 2f;
		player.transform.position = p;
		rb.position = p;
		player.SetVelocity(car.VelocityAt(p));
		player.transform.rotation = Quaternion.LookRotation(car.Body.rotation * Vector3.forward, up);
		rb.rotation = player.transform.rotation;
		Physics.SyncTransforms();
		yield return Seconds(2);

		Vector3 Local() => Quaternion.Inverse(car.Body.rotation) * (rb.position - car.Body.position);
		var start = Local();
		float worst = 0, furthest = 0, fastestCar = 0;
		var habitat = FindFirstObjectByType<SpinHabitat>();
		var t0 = Time.time;
		var log = new StringBuilder();
		var lastSlide = 0f;
		for (var end = Time.time + 25; Time.time < end;)
		{
			yield return new WaitForFixedUpdate();
			var speed = (rb.linearVelocity - car.VelocityAt(rb.position)).magnitude;
			var carSpeed = habitat ? (car.VelocityAt(car.Body.position) - habitat.VelocityAt(car.Body.position)).magnitude : 0;
			var l = Local() - start;
			var slide = new Vector2(l.x, l.z).magnitude;
			if (speed > 0.5f || slide - lastSlide > 0.05f)
			{
				log.Append($"[{Time.time - t0:F2}s car {carSpeed:F1} rel {speed:F2} slide {slide:F2} mode {player.debugMode} on {player.debugGround}] ");
				lastSlide = slide;
			}

			worst = Mathf.Max(worst, speed);
			furthest = Mathf.Max(furthest, slide);
			fastestCar = Mathf.Max(fastestCar, carSpeed);
		}

		if (log.Length > 0) Note(log.ToString(0, Mathf.Min(log.Length, 1500)));

		Note($"car up to {fastestCar:F1} m/s; fastest against the car {worst:F2} m/s, slid {furthest:F2} m");
		Check(furthest < 0.5f, $"slid {furthest:F2} m along the car");
		Check(worst < 0.5f, $"moved against the car at up to {worst:F2} m/s");
		Check(Local().y > -0.5f && Local().y < 2.5f, "fell out of the car");

		// Put the astronaut back beside the ship for the tests after
		GameSetUp.PlacePlayerOnSurface(habitat.Body, player);
		yield return Seconds(2);
	}
}
#endif
