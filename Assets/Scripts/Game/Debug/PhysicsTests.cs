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
		("Walk out through the door and down the gangplank", t => t.WalkOutDownThePlank()),
		("Land hard on a roof pad", t => t.LandHardOnPad()),
		("Ride a monorail car", t => t.RideMonorail()),
		("Leave the pilot's seat in orbit", t => t.LeavePilotSeatInOrbit()),
		("Leave the pilot's seat while travelling", t => t.LeavePilotSeatTravelling()),
		("Stand still on a planet", t => t.StandStillOnPlanet()),
		("Dock at the space elevator", t => t.DockAtElevator()),
		("Autopilot to the elevator dock holds off the pad", t => t.AutopilotToDock()),
		("Sit at and leave each station", t => t.SitAtStations()),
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
		while (Time.time < 4)
		{
			ClosePauseMenu();
			yield return null;
		}

		foreach (var (name, test) in Tests.Where(t => t.name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0))
		{
			Status = "running " + name;
			_failed = false;
			_failure = null;
			var routine = test(this);
			var t0 = Time.time;
			while (true)
			{
				ClosePauseMenu();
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

	/// A pause (the frontend's menu stops time) left a run waiting forever when a key was pressed while the Game view
	/// had focus, so the tests keep time running
	private static void ClosePauseMenu()
	{
		if (Time.timeScale > 0) return;
		Time.timeScale = 1;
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

	/// Walks to each of the cabin's stations and presses F to sit, then F to stand, the way the keyboard does it: every
	/// zone that thinks the astronaut is in it gets the press, in either order. Each press must change exactly one seat:
	/// the stations' zones overlap, and one press used to stand the astronaut up and sit them at the next station
	private IEnumerator SitAtStations()
	{
		var ship = Ship;
		var player = Player;
		var stations = ship.GetComponentsInChildren<ShipStation>();
		Check(stations.Length > 0, "the ship has no stations");
		var rb = ship.Rigidbody;
		// Start in the cabin: sit in the pilot's seat (unless an earlier test left someone flying) and stand up from it
		if (ship.SeatedAt) ship.LeaveSeat();
		yield return Seconds(0.5f);
		if (!ship.IsPiloted) ship.PilotShip();
		yield return Seconds(1);
		ship.TogglePiloting();
		yield return Seconds(1);
		for (var i = 0; i < stations.Length && !_failed; i++)
		{
			var station = stations[i];
			var local = Quaternion.Inverse(rb.rotation) * (station.transform.position - rb.position);
			yield return WalkTo(player, ship, () => rb.position + rb.rotation * local, 10, null);
			yield return Seconds(0.3f);
			Check(station.PlayerInZone, $"walked to the {station.Name} station but not into its zone");
			if (_failed) yield break;

			// Alternate the order the zones hear the press in
			PressF(i % 2 == 1);
			yield return Seconds(0.5f);
			Note($"{station.Name}: pressed F with {ZonesIn()} zone(s) in reach, seated at {(ship.SeatedAt ? ship.SeatedAt.Name : "nothing")}, piloting {ship.IsPiloted}");
			Check(ship.SeatedAt == station && !ship.IsPiloted, $"F at the {station.Name} station didn't seat the astronaut there");
			if (_failed) yield break;

			// A zone isn't told the astronaut left it when they're switched off to sit, so one walked through on the way
			// here could still think they're in it: make the next station's zone think so. F must still only stand
			// them up (it used to sit them at that station, and back again on the next press)
			stations[(i + 1) % stations.Length].ForcePlayerInInteractionZone();
			PressF(i % 2 == 0);
			yield return Seconds(0.5f);
			Check(!ship.SeatedAt && !ship.IsPiloted && player.gameObject.activeInHierarchy, $"F at the {station.Name} station didn't stand the astronaut up (seated at {(ship.SeatedAt ? ship.SeatedAt.Name : "nothing")}, piloting {ship.IsPiloted})");
			yield return Seconds(1);
		}
	}

	private static int ZonesIn() => FindObjectsByType<Interactable>(FindObjectsSortMode.None).Count(z => z.PlayerInZone);

	/// Presses F in every zone the astronaut is in, as Interactable.Update does on the key
	private static void PressF(bool reversed)
	{
		var zones = FindObjectsByType<Interactable>(FindObjectsSortMode.InstanceID).Where(z => z.PlayerInZone).ToList();
		if (reversed) zones.Reverse();
		foreach (var z in zones) z.Press();
	}

	/// Coming down hard and a little rolled onto a station's roof pad: the ship settles upright on the deck, at the height
	/// it parks at, and doesn't wedge its skids into the pad
	private IEnumerator LandHardOnPad()
	{
		var ship = Ship;
		var habitat = FindFirstObjectByType<SpinHabitat>();
		Check(habitat, "no habitat in the scene");
		if (!habitat) yield break;
		yield return Seconds(1);
		habitat.TryGetUp(ship.Rigidbody.position, out var up, out _);
		var rest = habitat.ToLocal(ship.Rigidbody.position);
		var restTilt = Vector3.Angle(ship.transform.up, up);

		// Rolled, pitched tail-first, coming down fast and drifting sideways: the landings that wedged the ship
		foreach (var (roll, pitch, speed, slide) in new[] { (12f, 0f, 6f, 0f), (0f, 20f, 12f, 0f), (10f, -15f, 15f, 3f), (-8f, 25f, 20f, 4f) })
		{
			var drop = ship.Rigidbody.position + up * 6;
			var turn = Quaternion.AngleAxis(pitch, ship.transform.right) * Quaternion.AngleAxis(roll, ship.transform.forward) * ship.transform.rotation;
			// Any sideways drift is away from the astronaut standing on the pad
			var away = Vector3.ProjectOnPlane(ship.Rigidbody.position - Player.Rigidbody.position, up).normalized;
			ship.TeleportTo(drop, habitat.VelocityAt(drop) - up * speed + away * slide, turn);
			ship.Rigidbody.angularVelocity = habitat.AngularVelocity;
			// Six seconds, then until it has parked or stopped moving (the four-station ship rights itself from the
			// hardest landing a few seconds more slowly than the old one did)
			var t0 = Time.time;
			yield return Seconds(6);
			while (Time.time - t0 < 14 && !ship.IsParked && (ship.Rigidbody.angularVelocity - habitat.AngularVelocity).magnitude > 0.02f) yield return new WaitForFixedUpdate();
			habitat.TryGetUp(ship.Rigidbody.position, out up, out _);
			var tilt = Vector3.Angle(ship.transform.up, up);
			var localUp = habitat.ToLocal(ship.Rigidbody.position + up) - habitat.ToLocal(ship.Rigidbody.position);
			var height = Vector3.Dot(habitat.ToLocal(ship.Rigidbody.position) - rest, localUp);
			Note($"roll {roll}, pitch {pitch} deg, down {speed} m/s, sideways {slide} m/s: tilt {tilt:F1} deg (parked {restTilt:F1}), {height:F2} m from the parked height, settled in {Time.time - t0:F0} s");
			Check(tilt < restTilt + 3, $"came to rest tilted {tilt:F1} deg");
			Check(Mathf.Abs(height) < 0.4f, $"came to rest {height:F2} m from the parked height (wedged into the pad?)");
			// Back to the parked spot for the next landing
			rest = habitat.ToLocal(ship.Rigidbody.position);
			if (_failed) yield break;
		}

		// Parked on the roof pad, the gangplank comes out and its foot rests on the pad
		yield return PlankDeploys(ship, "the roof pad");
	}

	/// Waits for the ship to park and the gangplank to deploy, then checks its foot is on the ground
	private IEnumerator PlankDeploys(Ship ship, string where)
	{
		var plank = ship.GetComponentInChildren<Gangplank>();
		if (!plank)
		{
			Note("no gangplank on this ship");
			yield break;
		}

		for (var end = Time.time + 20; Time.time < end && !plank.Deployed;) yield return new WaitForFixedUpdate();
		if (!ship.IsParked)
		{
			// Parking is the ship's business (the dock's weak pull is a known slow settle); the plank is judged only
			// once the ship has parked
			Note("the ship hadn't parked on " + where + " in 20 s, so no gangplank to judge");
			yield break;
		}

		Check(plank.Deployed, "the gangplank never deployed on " + where + (plank.Stowed ? " (no fit found)" : ""));
		if (!plank.Deployed) yield break;
		yield return new WaitForFixedUpdate();
		var up = ship.Rigidbody.rotation * Vector3.up;
		var foot = plank.Foot;
		var above = float.NaN;
		foreach (var hit in Physics.RaycastAll(foot + up * 1.5f, -up, 4, ~0, QueryTriggerInteraction.Ignore))
		{
			if (hit.rigidbody == ship.Rigidbody) continue;
			above = float.IsNaN(above) ? hit.distance - 1.5f : Mathf.Min(above, hit.distance - 1.5f);
		}

		Note($"gangplank {plank.Length:F1} m at {plank.Angle:F0} deg on {where}, foot {above:F2} m above the ground");
		Check(!float.IsNaN(above) && above > -0.5f && above < 0.5f, $"the gangplank's foot is {above:F2} m from the ground");
	}

	/// Standing in the cabin with the ship parked on the pad: the closed door stops the astronaut walking out; opened,
	/// they walk through it, down the gangplank and onto the pad
	private IEnumerator WalkOutDownThePlank()
	{
		var ship = Ship;
		var player = Player;
		var plank = ship.GetComponentInChildren<Gangplank>();
		Check(ship.door && plank, "the ship has no iris door and gangplank");
		if (!ship.door || !plank) yield break;
		yield return PlankDeploys(ship, "the pad");
		Check(plank.Deployed, "no gangplank to walk down (ship parked: " + ship.IsParked + ")");
		if (_failed) yield break;

		// Piloting shut the door. Walking aft from the middle of the cabin must stop at it
		if (ship.HatchOpen) ship.ToggleHatch();
		while (ship.door.Fraction > 0.01f) yield return null;
		// Ship-space throughout, from the ship's physics pose: its rendered transform trails by a step, and the floating
		// origin can shift the world under a target cached in world space
		var rb = ship.Rigidbody;
		Vector3 Local() => Quaternion.Inverse(rb.rotation) * (player.Rigidbody.position - rb.position);
		Vector3 World(Vector3 local) => rb.position + rb.rotation * local;
		var doorZ = ship.transform.InverseTransformPoint(ship.door.Centre).z;
		yield return WalkTo(player, ship, () => World(new Vector3(0, 2, 1)), 10, "the middle of the cabin");
		if (_failed) yield break;
		var outside = new Vector3(0, 2, doorZ - 1.2f);
		yield return WalkTo(player, ship, () => World(outside), 4, null);
		var z = Local().z;
		Note($"door shut: stopped {z - doorZ:F2} m inside the door plane");
		Check(z > doorZ + 0.2f, $"walked through the shut door (to {z - doorZ:F2} m past it)");
		if (_failed) yield break;

		// Open it and walk out onto the porch, then down the plank to the pad
		ship.ToggleHatch();
		var t0 = Time.time;
		while (!ship.door.IsOpen && Time.time - t0 < 5) yield return null;
		Check(ship.door.IsOpen, "the door didn't open in 5 s");
		yield return WalkTo(player, ship, () => World(outside), 10, "the porch outside the door");
		if (_failed) yield break;
		var up = rb.rotation * Vector3.up;
		Vector3 Beyond() => plank.Foot + (rb.rotation * Vector3.back) * 2;
		yield return WalkTo(player, ship, Beyond, 25, "the ground past the gangplank's foot");
		if (_failed) yield break;
		var drop = Vector3.Dot(player.Rigidbody.position - plank.Foot, up);
		Note($"on the pad {drop:F2} m below the plank's foot, {player.debugMode} on {player.debugGround}");
		Check(player.debugMode == "ground", "not standing on the pad: " + player.debugMode);
		Check(Mathf.Abs(drop) < 1.5f, $"ended {drop:F2} m below the plank's foot");
	}

	/// Walks the astronaut towards a point (level with them in the ship's frame) until within 0.6 m of it or the time
	/// is up; fails if a name is given and it wasn't reached
	private IEnumerator WalkTo(PlayerController player, Ship ship, Func<Vector3> target, float seconds, string name)
	{
		var up = ship.Rigidbody.rotation * Vector3.up;
		var reached = false;
		for (var end = Time.time + seconds; Time.time < end;)
		{
			var to = Vector3.ProjectOnPlane(target() - player.Rigidbody.position, up);
			if (to.magnitude < 0.6f)
			{
				reached = true;
				break;
			}

			player.scriptedWalk = to.normalized;
			yield return new WaitForFixedUpdate();
		}

		player.scriptedWalk = Vector3.zero;
		if (name != null) Check(reached, $"didn't reach {name} in {seconds:F0} s ({Vector3.ProjectOnPlane(target() - player.Rigidbody.position, up).magnitude:F1} m short)");
	}

	/// Setting the ship down on the space elevator's dock, 1.5 km below geostationary height: the weak pull there takes
	/// it gently onto the pad, where it settles upright and parks, turning with the planet
	private IEnumerator DockAtElevator()
	{
		var elevator = SpaceElevator.Instance;
		Check(elevator && elevator.Body, "no space elevator");
		if (!elevator || !elevator.Body) yield break;
		var ship = Ship;
		if (!ship.IsPiloted) ship.PilotShip();
		yield return Seconds(1);
		var planet = elevator.Body.transform;
		var up = (elevator.DockWorld - planet.position).normalized;
		var side = Vector3.Cross(planet.up, up).normalized;
		var over = elevator.DockWorld + side * 30 + up * 8;
		var frame = RotatingFrame.Of(elevator.Body);
		ship.TeleportTo(over, frame.VelocityAt(over), Quaternion.LookRotation(Vector3.Cross(side, up), up));
		ship.Rigidbody.angularVelocity = frame.AngularVelocity;
		yield return Seconds(14);
		// Up again now: the planet has turned about 8 degrees while the ship came down
		up = (elevator.DockWorld - planet.position).normalized;
		// The skids' lowest point against the deck straight below the ship
		var deck = float.NaN;
		foreach (var hit in Physics.RaycastAll(ship.Rigidbody.position + up * 30, -up, 80))
		{
			if (hit.collider.name == "Dock") deck = Vector3.Dot(hit.point - elevator.DockWorld, up);
		}

		// (the gangplank's sections are on the deck by design; the skids are what is measured)
		var lowest = float.MaxValue;
		foreach (var c in ship.GetComponentsInChildren<Collider>())
		{
			if (!c.isTrigger && !c.name.StartsWith("COL_Plank")) lowest = Mathf.Min(lowest, Vector3.Dot(c.ClosestPoint(ship.Rigidbody.position - up * 100) - elevator.DockWorld, up));
		}

		var above = lowest - deck;
		var tilt = Vector3.Angle(ship.transform.up, up);
		// Movement against the dock, measured in the planet's turning frame over a second. (Not the rigidbody's
		// velocity: a parked ship is kinematic, and a kinematic body's reported velocity is left over from before it
		// parked; the planet's pull towards the sun changes the dock's own velocity by 0.16 m/s every second, so that
		// stale value read 0.26-0.38 m/s against a ship that wasn't moving at all)
		var from = frame.ToLocal(ship.Rigidbody.position);
		yield return Seconds(1);
		var drift = (frame.ToLocal(ship.Rigidbody.position) - from).magnitude;
		Note($"pull on the pad {elevator.DockPull:F2} m/s2; skids {above:F2} m above the deck, tilt {tilt:F1} deg, moving {drift:F2} m/s against the dock");
		Check(!float.IsNaN(deck), "no dock deck under the ship");
		Check(above > -0.3f && above < 1.2f, $"not resting on the pad (skids {above:F1} m above the deck)");
		Check(tilt < 5, $"came to rest tilted {tilt:F1} deg");
		Check(drift < 0.3f, $"still moving {drift:F2} m/s against the dock");
		if (!_failed) yield return PlankDeploys(ship, "the dock");
		ship.TogglePiloting();
	}

	/// Sent to the space elevator's dock from a few kilometres off, the autopilot comes to a hold 200 m out from the pad
	/// (to one side of the ribbon), keeps station there as the dock turns with the planet, and stays until the pilot
	/// takes over: it never lands by itself
	private IEnumerator AutopilotToDock()
	{
		var elevator = SpaceElevator.Instance;
		Check(elevator && elevator.Built, "no space elevator");
		if (!elevator || !elevator.Built) yield break;
		var dock = NavTargets.Dock;
		Check(dock != null, "the dock isn't a target");
		if (dock == null) yield break;
		var ship = Ship;
		var autopilot = ship.GetComponent<Autopilot>();
		if (!ship.IsPiloted) ship.PilotShip();
		yield return Seconds(1);

		// Start 2 km further out than the pad and 2.5 km along the equator, moving with the turning ground (well clear of
		// the counterweight, which is out along the ribbon at about 21 km from the planet's centre)
		var frame = RotatingFrame.Of(elevator.Body);
		elevator.TryGetPad(out var pad, out var up, out var east);
		var start = pad + up * 2000 + east * 2500;
		ship.TeleportTo(start, frame.VelocityAt(start), Quaternion.LookRotation(-up, east));
		ship.Rigidbody.angularVelocity = frame.AngularVelocity;
		yield return new WaitForFixedUpdate();
		autopilot.Engage(dock);

		var t0 = Time.time;
		while (autopilot.Engaged && !autopilot.Holding && Time.time - t0 < 120) yield return new WaitForFixedUpdate();
		Note($"reached the hold in {Time.time - t0:F0} s");
		Check(autopilot.Holding, autopilot.Engaged ? "never reached the hold point in 120 s" : "the autopilot gave up");
		if (_failed)
		{
			if (autopilot.Engaged) autopilot.Disengage("Autopilot off");
			yield break;
		}

		// Settle, then watch it hold for 10 s: where it sits against the pad and how fast it moves against the dock, both
		// in the planet's turning frame
		yield return Seconds(5);
		float furthest = 0, fastest = 0, height = 0, aside = 0, tilt = 0;
		for (var end = Time.time + 10; Time.time < end;)
		{
			yield return new WaitForFixedUpdate();
			var p = ship.Rigidbody.position;
			dock.TryGetHold(out var hold, out _, out _, out _);
			elevator.TryGetPad(out pad, out up, out _);
			furthest = Mathf.Max(furthest, (p - hold).magnitude);
			fastest = Mathf.Max(fastest, (ship.Velocity - frame.VelocityAt(p)).magnitude);
			height = Vector3.Dot(p - pad, up);
			aside = Vector3.ProjectOnPlane(p - pad, up).magnitude;
			tilt = Vector3.Angle(ship.transform.up, up);
		}

		Note($"{height:F1} m over the pad, {aside:F1} m off its centre, up to {furthest:F2} m from the hold point, up to {fastest:F2} m/s against the dock, tilt {tilt:F1} deg");
		Check(autopilot.Holding, "stopped holding");
		Check(furthest < 5, $"wandered {furthest:F1} m from the hold point");
		Check(fastest < 0.3f, $"moved against the dock at up to {fastest:F2} m/s");
		Check(Mathf.Abs(height - DockTarget.HoldHeight) < 5, $"held {height:F0} m over the pad, not {DockTarget.HoldHeight:F0}");
		Check(tilt < 10, $"held tilted {tilt:F1} deg from the pad's up");
		// Hand back: the pilot stays in the seat, 200 m over the pad (let go, the pull there would take the ship down onto it)
		autopilot.Disengage("Autopilot off");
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

	/// Flying away from Humble Abode at 2 km/s along the ship's nose (not an orbit: a straight run, fast enough that
	/// the floating origin shifts while the astronaut floats in the cabin), the astronaut who leaves the seat stays
	/// with the ship
	private IEnumerator LeavePilotSeatTravelling()
	{
		var ship = Ship;
		var body = FindObjectsByType<CelestialBody>(FindObjectsSortMode.None).FirstOrDefault(b => b.bodyName == "Humble Abode");
		Check(body, "no Humble Abode to start from");
		if (!body) yield break;
		ship.PilotShip();
		yield return new WaitForFixedUpdate();
		ship.GetComponent<OrbitTeleport>().TeleportToOrbitAround(body);
		yield return Seconds(1);
		var rb = ship.Rigidbody;
		// Out of the planets' plane (their shared orbit normal): a straight run outward would fly into Humble Abode's
		// moon, 25 km out, which the first version of this test did
		var sun = FindObjectsByType<CelestialBody>(FindObjectsSortMode.None).First(b => b.bodyType == CelestialBody.BodyType.Sun);
		var away = Vector3.Cross(body.Position - sun.Position, body.Velocity - sun.Velocity).normalized;
		rb.rotation = Quaternion.LookRotation(away, rb.rotation * Vector3.up);
		rb.angularVelocity = Vector3.zero;
		rb.linearVelocity = body.Velocity + away * 2000;
		yield return Seconds(3);
		var speed = (rb.linearVelocity - body.Velocity).magnitude;
		Check(speed > 1500, $"the ship wasn't travelling (only {speed:F0} m/s)");
		ship.TogglePiloting();
		yield return CabinStays(ship, 8, 0.6f, 3);
		Note($"travelling at {(rb.linearVelocity - body.Velocity).magnitude:F0} m/s from Humble Abode");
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
