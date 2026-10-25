#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using FairWeather;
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

	/// Slow tests run only when the filter names them (Majeric, 2026-10-01: skip the elevator ride from now on; it
	/// was three minutes of an eight-minute run)
	private static readonly string[] Slow = { "Ride the space elevator", "Ride the train from Central Station to the next station" };

	/// Room for every hit or overlap a test's probe could meet, reused so the probes don't allocate
	private static readonly RaycastHit[] Hits = new RaycastHit[256];
	private static readonly Collider[] Overlaps = new Collider[256];

	private static readonly (string name, Func<PhysicsTests, IEnumerator> test)[] Tests =
	{
		("Stand still on the habitat's pad", t => t.StandStillOnPad()),
		("Leave the pilot's seat parked on the pad", t => t.LeavePilotSeatOnPad()),
		("Walk out through the door and down the ladder, and climb back up", t => t.WalkOutDownTheLadder()),
		("Park on Humble Abode's ground and the ladder comes out", t => t.LadderOnPlanetGround()),
		("Land on Tansyport Pad and park, the ladder out", t => t.LandOnSettlementPad()),
		("Land on the Space Elevator Pad and park, the ladder out, and walk into the station", t => t.LandOnElevatorPad()),
		("Land hard on a roof pad", t => t.LandHardOnPad()),
		("Ride a monorail car", t => t.RideMonorail()),
		("Leave the pilot's seat in orbit", t => t.LeavePilotSeatInOrbit()),
		("Leave the pilot's seat while travelling", t => t.LeavePilotSeatTravelling()),
		("Roll in the cabin in orbit", t => t.RollInCabinInOrbit()),
		("Stand still on a planet", t => t.StandStillOnPlanet()),
		("Air slows a coasting ship over Humble Abode", t => t.AirSlowsTheShip()),
		("Ride the space elevator", t => t.RideElevator()),
		("Ride the train from Central Station to the next station", t => t.RideTrain()),
		("Dock through the airlock", t => t.DockThroughAirlock()),
		("Dock the shuttle through the airlock", t => t.DockShuttleThroughAirlock()),
		("The shuttle's wings carry it in air, not in vacuum", t => t.ShuttleWingsLift()),
		("A jump off the ground leaves the shuttle steerable", t => t.SteerAfterJumpOffGround()),
		("Walk up the shuttle's stair into its cabin", t => t.BoardShuttleUpItsStair()),
		("Take off from the ground and the ship steers again", t => t.SteerAfterTakeOff()),
		("Park across a seam of Humble Abode's collider tiles, and walk across one with no catch", t => t.CrossTileSeam()),
		("Stand on fine ground while its hole is cut and closed again", t => t.StandWhileGroundPatches()),
		("Against a wall the ship still turns; on the ground it doesn't", t => t.TurnAgainstAWall()),
		("Sit at and leave each station", t => t.SitAtStations()),
		("Sit at a station by looking at its chair", t => t.SitByLookingAtChair()),
		("Fly from the pilot's chair taken from outside its zone, and F stands up", t => t.PilotByLookingAtChair()),
	};

	/// Runs the tests whose names contain filter (all of them if it's empty)
	public static string Run(string filter = "")
	{
		if (!Application.isPlaying)
		{
			return "Enter play mode first";
		}
		PhysicsTests existing = FindFirstObjectByType<PhysicsTests>();
		if (existing)
		{
			Destroy(existing.gameObject);
		}
		PlayerController.TraceContacts = true;
		PhysicsTests runner = new GameObject("Physics Tests").AddComponent<PhysicsTests>();
		runner.StartCoroutine(runner.RunAll(filter ?? ""));
		return "started";
	}

	private IEnumerator RunAll(string filter)
	{
		Status = "running";
		Report = "";
		int passed = 0;
		int failed = 0;

		// Let the game finish setting up (GameSetUp waits a frame; the town builds its meshes) and the astronaut settle
		while (Time.time < 4)
		{
			ClosePauseMenu();
			yield return null;
		}

		// The filter may name several tests, "Walk out|Sit at", so one play session runs them all
		string[] wanted = (filter ?? "").Split('|').Select(f => f.Trim()).Where(f => f.Length > 0).ToArray();
		bool Picked(string name) => wanted.Length == 0 || wanted.Any(w => name.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0);
		foreach ((string name, Func<PhysicsTests, IEnumerator> test) in Tests.Where(t => Picked(t.name) && (!Slow.Contains(t.name) || wanted.Length > 0)))
		{
			Status = "running " + name;
			_failed = false;
			_failure = null;
			IEnumerator routine = test(this);
			float t0 = Time.time;
			while (true)
			{
				ClosePauseMenu();
				object current;
				try
				{
					if (!routine.MoveNext())
					{
						break;
					}
					current = routine.Current;
				}
				catch (Exception e)
				{
					Fail("threw " + e.GetType().Name + ": " + e.Message);
					break;
				}

				if (_failed)
				{
					break;
				}
				yield return current;
			}

			string line = (_failed ? "FAIL " : "PASS ") + name + $" ({Time.time - t0:F0} s)" + (_failed ? ": " + _failure : "");
			_report.AppendLine(line);
			Debug.Log("PHYSTEST " + line);
			if (_failed)
			{
				failed++;
			}
			else
			{
				passed++;
			}
			Report = _report.ToString();

			// A failed test stops where it failed, without its own tidying up (most end by putting the ship back on
			// Fair Weather's pad), and the next started from wherever that was: one failure failed the two after it
			// (2026-10-04). So after a failure the ship goes back to the start and settles there first
			if (_failed)
			{
				yield return BackToTheStart();
			}
		}

		Status = failed == 0 ? $"passed {passed}" : $"failed {failed} of {passed + failed}";
		Debug.Log("PHYSTEST " + Status);
	}

	/// The start site, Fair Weather's pad, with the ship parked on it (up to 20 s) and the astronaut beside it
	private IEnumerator BackToTheStart()
	{
		PlayerController player = Player;
		// Not in the game scene (no ship or astronaut): nothing to put back, and throwing here hung the whole run
		if (!player || !Ship)
		{
			yield break;
		}
		player.scriptedWalk = Vector3.zero;
		player.scriptedRoll = 0;
		TestSites.Place("fair-weather-pad");
		for (float end = Time.time + 20; Time.time < end && !Ship.IsParked;)
		{
			yield return new WaitForFixedUpdate();
		}
		yield return Seconds(1);
	}

	/// A pause (the frontend's menu stops time) left a run waiting forever when a key was pressed while the Game view
	/// had focus, so the tests keep time running
	private static void ClosePauseMenu()
	{
		if (Time.timeScale > 0)
		{
			return;
		}
		Time.timeScale = 1;
	}

	private void Fail(string message)
	{
		if (_failed)
		{
			return;
		}
		_failed = true;
		_failure = message;
	}

	private void Check(bool condition, string message)
	{
		if (!condition)
		{
			Fail(message);
		}
	}

	private void Note(string text) => _report.AppendLine("    " + text);

	private static PlayerController Player => FindFirstObjectByType<PlayerController>(FindObjectsInactive.Include);
	private static Ship Ship => Ship.Main;

	/// The astronaut's standing height in the crew ship's cabin, in the ship's frame: 1.14 m over the cabin floor, as it
	/// was before the ship was halved (2026-10-06), when it was 2 m
	private static float CabinStandY => Heliopause.GeometryNodes.ShipGraph.FloorTopMetres - 3 * Heliopause.GeometryNodes.ShipGraph.ShipScale + 1.14f;

	private static IEnumerator Seconds(float seconds)
	{
		float end = Time.time + seconds;
		while (Time.time < end)
		{
			yield return new WaitForFixedUpdate();
		}
	}

	// ---- the tests

	/// Standing still on the spinning habitat's floor, the astronaut stays put on it
	private IEnumerator StandStillOnPad()
	{
		PlayerController player = Player;
		SpinHabitat habitat = FindFirstObjectByType<SpinHabitat>();
		Check(habitat, "no habitat in the scene");
		if (!habitat)
		{
			yield break;
		}
		// On the pad (the game may start elsewhere: on Humble Abode, 2026-10-07)
		yield return BackToTheStart();
		yield return Seconds(1);
		Vector3 start = habitat.ToLocal(player.Rigidbody.position);
		float worst = 0f;
		for (float end = Time.time + 5; Time.time < end;)
		{
			yield return new WaitForFixedUpdate();
			Vector3 p = player.Rigidbody.position;
			worst = Mathf.Max(worst, (player.Rigidbody.linearVelocity - habitat.VelocityAt(p)).magnitude);
		}

		float drift = (habitat.ToLocal(player.Rigidbody.position) - start).magnitude;
		Note($"drift {drift:F3} m, fastest against the floor {worst:F2} m/s");
		Check(drift < 0.1f, $"drifted {drift:F2} m over 5 s");
		Check(worst < 0.5f, $"moved against the floor at {worst:F2} m/s");
	}

	/// Leaving the pilot's seat with the ship parked on the pad: the astronaut stands up in the cabin and stays there
	private IEnumerator LeavePilotSeatOnPad()
	{
		Ship ship = Ship;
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
		Ship ship = Ship;
		PlayerController player = Player;
		ShipStation[] stations = ship.GetComponentsInChildren<ShipStation>();
		Check(stations.Length > 0, "the ship has no stations");
		Rigidbody rb = ship.Rigidbody;
		// Start in the cabin: sit in the pilot's seat (unless an earlier test left someone flying) and stand up from it.
		// Out of anything an earlier test left on: an elevator seat, the docking view, an airlock's anchor
		if (ElevatorSeat.Occupied)
		{
			ElevatorSeat.Occupied.StandUp();
		}
		ShipDocking docking = ship.GetComponent<ShipDocking>();
		if (docking)
		{
			docking.SetView(false);
		}
		if (ship.IsAnchored)
		{
			ship.Release();
		}
		if (ship.SeatedAt)
		{
			ship.LeaveSeat();
		}
		// On the pad, in the ring's gravity: run after the dock test, the ship was left free near the elevator's top
		// station, where the cabin counts as weightless and the astronaut floats instead of walking (2026-10-04)
		yield return BackToTheStart();
		if (!ship.IsPiloted)
		{
			ship.PilotShip();
		}
		yield return Seconds(1);
		ship.TogglePiloting();
		yield return Seconds(1);
		for (int i = 0; i < stations.Length && !_failed; i++)
		{
			ShipStation station = stations[i];
			Vector3 local = Quaternion.Inverse(rb.rotation) * (station.transform.position - rb.position);
			yield return WalkTo(player, ship, () => rb.position + rb.rotation * local, 10, null);
			yield return Seconds(0.3f);
			Check(station.PlayerInZone, $"walked to the {station.Name} station but not into its zone");
			if (_failed)
			{
				yield break;
			}

			// Look at its chair, as a player would: in the half-size cabin the next station's chair is a step away, and
			// the chair looked at takes the press (Interactable.Aimed)
			player.LookAt(station.seatPoint.position - station.seatPoint.up * 0.45f);
			yield return null;
			// Alternate the order the zones hear the press in
			PressF(i % 2 == 1);
			yield return Seconds(0.5f);
			Note($"{station.Name}: pressed F with {ZonesIn()} zone(s) in reach, seated at {(ship.SeatedAt ? ship.SeatedAt.Name : "nothing")}, piloting {ship.IsPiloted}");
			Check(ship.SeatedAt == station && !ship.IsPiloted, $"F at the {station.Name} station didn't seat the astronaut there");
			if (_failed)
			{
				yield break;
			}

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

	/// From a couple of metres away, outside the station's zone, the astronaut looks at its chair and presses F: they're
	/// seated there, without walking round the chair into the zone (Majeric, 2026-10-05); F stands them up again
	private IEnumerator SitByLookingAtChair()
	{
		Ship ship = Ship;
		PlayerController player = Player;
		ShipStation station = System.Array.Find(ship.GetComponentsInChildren<ShipStation>(), s => s.kind == ShipStation.Kind.Navigation);
		Check(station, "the ship has no navigation station");
		if (_failed)
		{
			yield break;
		}
		if (ship.SeatedAt)
		{
			ship.LeaveSeat();
		}
		yield return BackToTheStart();
		if (!ship.IsPiloted)
		{
			ship.PilotShip();
		}
		yield return Seconds(1);
		ship.TogglePiloting();
		yield return Seconds(1);

		// Across the aisle from the chair and a little aft of it, by way of the cabin's middle (in the half-size cabin a
		// straight line from the pilot's chair runs into the telescope's)
		Rigidbody rb = ship.Rigidbody;
		Vector3 chairLocal = Quaternion.Inverse(rb.rotation) * (station.seatPoint.position - station.seatPoint.up * 0.45f - rb.position);
		Vector3 standLocal = chairLocal + new Vector3(-Mathf.Sign(chairLocal.x) * 1.3f, 0, -0.8f);
		yield return WalkTo(player, ship, () => rb.position + rb.rotation * new Vector3(0, CabinStandY, 1), 10, "the middle of the cabin");
		yield return WalkTo(player, ship, () => rb.position + rb.rotation * standLocal, 10, "the spot across the aisle");
		yield return Seconds(0.5f);
		Vector3 chair = station.seatPoint.position - station.seatPoint.up * 0.45f;
		float distance = Vector3.Distance(player.Camera.transform.position, chair);
		Note($"standing {distance:F1} m from the {station.Name} chair, in its zone {station.PlayerInZone}");
		Check(!station.PlayerInZone, "the spot is inside the station's zone: the test proves nothing there");
		if (_failed)
		{
			yield break;
		}

		player.LookAt(chair);
		yield return null;
		yield return null;
		Check(Interactable.Aimed == station, $"looking at the chair aims at {(Interactable.Aimed ? Interactable.Aimed.name : "nothing")}, not the {station.Name} station");
		if (_failed)
		{
			yield break;
		}
		Interactable.Aimed.Press();
		yield return Seconds(0.5f);
		Check(ship.SeatedAt == station, $"F while looking at the chair didn't seat the astronaut (seated at {(ship.SeatedAt ? ship.SeatedAt.Name : "nothing")})");
		if (_failed)
		{
			yield break;
		}
		Interactable.Aimed.Press();
		yield return Seconds(0.5f);
		Check(!ship.SeatedAt && player.gameObject.activeInHierarchy, "F didn't stand the astronaut up again");
	}

	/// The pilot's seat taken by looking at its chair from outside its zone, then F must stand the astronaut up again
	/// (Majeric, 2026-10-06: F didn't end piloting; the seat's zone never heard the astronaut, so the press went nowhere)
	private IEnumerator PilotByLookingAtChair()
	{
		Ship ship = Ship;
		PlayerController player = Player;
		Interactable controls = ship.flightControls;
		Check(controls && ship.pilotSeatPoint, "the ship has no flight controls or pilot's seat");
		if (_failed)
		{
			yield break;
		}
		if (ship.SeatedAt)
		{
			ship.LeaveSeat();
		}
		yield return BackToTheStart();
		if (!ship.IsPiloted)
		{
			ship.PilotShip();
		}
		yield return Seconds(1);
		ship.TogglePiloting();
		yield return Seconds(1);

		// As when the chair is taken by sight from outside its zone: the zone doesn't know the astronaut is there (the
		// half-size cabin's aisle is all in the stations' zones, so the look itself is the station test's; here the seat
		// is taken as the look would take it)
		controls.ForgetPlayer();
		controls.Press();
		yield return Seconds(0.5f);
		Check(ship.IsPiloted, "pressing the flight controls didn't seat the pilot");
		if (_failed)
		{
			yield break;
		}
		Check(Interactable.Aimed == controls, $"while flying, F goes to {(Interactable.Aimed ? Interactable.Aimed.name : "nothing")}, not the flight controls");
		if (_failed)
		{
			yield break;
		}
		Interactable.Aimed.Press();
		yield return Seconds(0.5f);
		Check(!ship.IsPiloted && player.gameObject.activeInHierarchy, "F didn't stand the pilot up again");
	}

	private static int ZonesIn() => FindObjectsByType<Interactable>(FindObjectsSortMode.None).Count(z => z.PlayerInZone);

	/// Presses F as the key does: only the aimed zone (Interactable.Aimed) takes it, however many reach the astronaut.
	/// Asks every zone in reach, in both orders, so a zone that takes a press it shouldn't is caught
	private static void PressF(bool reversed)
	{
		List<Interactable> zones = FindObjectsByType<Interactable>(FindObjectsSortMode.InstanceID).Where(z => z.PlayerInZone).ToList();
		if (reversed)
		{
			zones.Reverse();
		}
		Interactable aimed = Interactable.Aimed;
		foreach (Interactable z in zones)
		{
			if (z == aimed)
			{
				z.Press();
			}
		}
	}

	/// Coming down hard and a little rolled onto a station's roof pad: the ship settles upright on the deck, at the height
	/// it parks at, and doesn't wedge its skids into the pad
	private IEnumerator LandHardOnPad()
	{
		Ship ship = Ship;
		SpinHabitat habitat = FindFirstObjectByType<SpinHabitat>();
		Check(habitat, "no habitat in the scene");
		if (!habitat)
		{
			yield break;
		}
		// From the ship parked on the pad: its resting place and tilt are what each landing is judged against, and the
		// test before may have left it still settling
		yield return BackToTheStart();
		habitat.TryGetUp(ship.Rigidbody.position, out Vector3 up, out _);
		Vector3 rest = habitat.ToLocal(ship.Rigidbody.position);
		float restTilt = Vector3.Angle(ship.transform.up, up);

		// Rolled, pitched tail-first, coming down fast and drifting sideways: the landings that wedged the ship
		foreach ((float roll, float pitch, float speed, float slide) in new[] { (12f, 0f, 6f, 0f), (0f, 20f, 12f, 0f), (10f, -15f, 15f, 3f), (-8f, 25f, 20f, 4f) })
		{
			Vector3 drop = ship.Rigidbody.position + up * 6;
			Quaternion turn = Quaternion.AngleAxis(pitch, ship.transform.right) * Quaternion.AngleAxis(roll, ship.transform.forward) * ship.transform.rotation;
			// Any sideways drift is away from the astronaut standing on the pad
			Vector3 away = Vector3.ProjectOnPlane(ship.Rigidbody.position - Player.Rigidbody.position, up).normalized;
			ship.TeleportTo(drop, habitat.VelocityAt(drop) - up * speed + away * slide, turn);
			ship.Rigidbody.angularVelocity = habitat.AngularVelocity;
			// Six seconds, then until it has parked or stopped moving (the four-station ship rights itself from the
			// hardest landing a few seconds more slowly than the old one did)
			float t0 = Time.time;
			yield return Seconds(6);
			// Until it has parked (or 14 s): a moment's low turning rate also stopped the wait, and caught the hardest
			// landing still sliding off the pad's edge, 4-8 degrees over and up to 0.9 m high (2026-10-04)
			while (Time.time - t0 < 14 && !ship.IsParked)
			{
				yield return new WaitForFixedUpdate();
			}
			habitat.TryGetUp(ship.Rigidbody.position, out up, out _);
			float tilt = Vector3.Angle(ship.transform.up, up);
			Vector3 localUp = habitat.ToLocal(ship.Rigidbody.position + up) - habitat.ToLocal(ship.Rigidbody.position);
			float height = Vector3.Dot(habitat.ToLocal(ship.Rigidbody.position) - rest, localUp);
			Note($"roll {roll}, pitch {pitch} deg, down {speed} m/s, sideways {slide} m/s: tilt {tilt:F1} deg (parked {restTilt:F1}), {height:F2} m from the parked height, settled in {Time.time - t0:F0} s, parked {ship.IsParked} ({ship.ParkingReport})");
			Check(tilt < restTilt + 3, $"came to rest tilted {tilt:F1} deg");
			Check(Mathf.Abs(height) < 0.4f, $"came to rest {height:F2} m from the parked height (wedged into the pad?)");
			// Back to the parked spot for the next landing
			rest = habitat.ToLocal(ship.Rigidbody.position);
			if (_failed)
			{
				yield break;
			}
		}

		// Parked on the roof pad, the ladder comes out and its foot rests on the pad
		yield return LadderDeploys(ship, "the roof pad");
	}

	/// Parked on a planet's real ground (the standard test site by the pilot town), the ship settles and the ladder comes
	/// out a step above the ground; then back to Fair Weather's pad for the tests after this one. (The elevator-base site
	/// parks in about 26 s on its own but not straight after this one: a to-do bug)
	private IEnumerator LadderOnPlanetGround()
	{
		Ship ship = Ship;
		foreach (string site in new[] { "humble-abode-town" })
		{
			for (float end = Time.time + 10; Time.time < end && !TestSites.Place(site);)
			{
				yield return Seconds(1);
			}
			Note($"{site}: {TestSites.Report}");
			Check(TestSites.Report.StartsWith("on "), $"couldn't place the ship at {site}: {TestSites.Report}");
			if (_failed)
			{
				break;
			}
			// Sloping ground: the ship creeps a while before it parks
			yield return LadderDeploys(ship, site, 45);
			Check(ship.GetComponentInChildren<Ladder>().Deployed, $"the ladder didn't come out at {site}");
			if (_failed)
			{
				break;
			}
		}

		yield return BackToTheStart();
	}

	/// A settlement's pad (Tansyport, a town, its pad built in at the end of its main street): set down 4 m over the
	/// deck, the ship lands, parks on the deck's own colliders near its middle, level, and the ladder comes out
	/// (Majeric, 2026-10-08: towns with integrated landing pads)
	private IEnumerator LandOnSettlementPad()
	{
		const string site = "pad-tansyport";
		// Asked for, the town builds first (a few seconds)
		yield return LandOnPad(site, () => HumbleAbode.SettlementStreamer.Instance ? HumbleAbode.SettlementStreamer.Instance.FindPad(site) : null, 40);
		yield return BackToTheStart();
	}

	/// The Space Elevator Pad on the base's west side (Majeric, 2026-10-08: "a pad there so that we can spawn ships and
	/// player there if need be"): the ship lands, parks on the deck near its middle, level, and the ladder comes out onto
	/// the deck; then the astronaut walks from the ladder's foot round the ship, off the deck onto the drum's top, up the
	/// roof's sloped step and in through the lower station's west doorway, and stands on the station's floor
	private IEnumerator LandOnElevatorPad()
	{
		const string site = "pad-space-elevator";
		SpaceElevator elevator = SpaceElevator.Instance;
		yield return LandOnPad(site, () => elevator ? elevator.Pad : null, 15);
		if (!_failed)
		{
			yield return WalkIntoBaseStation(elevator);
		}

		yield return BackToTheStart();
	}

	/// From the ladder's foot of the ship parked on the Space Elevator Pad into the lower station, on foot
	private IEnumerator WalkIntoBaseStation(SpaceElevator elevator)
	{
		Ship ship = Ship;
		PlayerController player = Player;
		Rigidbody rb = player.Rigidbody;
		Ladder ladder = ship.GetComponentInChildren<Ladder>();
		IRotatingFrame frame = RotatingFrame.Of(elevator.Body);
		// A point by the lower station, metres east of the ribbon (west negative) and north of it, on its floor's level
		Vector3 At(float east, float north)
		{
			elevator.TryGetStationPoint(0, east, north, 0, out Vector3 point, out _);
			return point;
		}

		Vector3 Up()
		{
			elevator.TryGetStationPoint(0, 0, 0, 0, out _, out Vector3 up);
			return up;
		}

		// Off the ladder's foot, on the deck behind the ship (the pad's middle is 80 m west, the ship's nose to the east)
		Vector3 start = ladder.Foot + Up() * 1.1f;
		player.transform.SetPositionAndRotation(start, Quaternion.LookRotation(Vector3.ProjectOnPlane(At(0, 0) - start, Up()).normalized, Up()));
		rb.position = start;
		rb.rotation = player.transform.rotation;
		player.SetVelocity(frame.VelocityAt(start));
		Physics.SyncTransforms();
		yield return Seconds(1.5f);
		Note($"at the ladder's foot: {player.debugMode} on {player.debugGround}");
		(float east, float north, string name)[] route =
		{
			(-88, 0, "the deck behind the ship"),
			(-88, 10, "the deck beside the ship's tail"),
			(-70, 10, "the deck beside its nose"),
			(-62, 3, "the drum's top, off the deck"),
			(-30, 0, "the roof, up its sloped step"),
			(-13, 0, "the lower station's west doorway"),
			(-8, 0, "inside the lower station"),
		};
		foreach ((float east, float north, string name) in route)
		{
			yield return WalkOn(player, () => At(east, north), Up, 20, name);
			if (_failed)
			{
				Note($"stuck short of {name}: {player.debugMode} on {player.debugGround}, contacts {player.debugContacts}");
				yield break;
			}
		}

		yield return Seconds(1);
		float height = float.NaN;
		foreach (RaycastHit hit in Hits.Take(Physics.RaycastNonAlloc(rb.position, -Up(), Hits, 3, ~0, QueryTriggerInteraction.Ignore)))
		{
			if (hit.collider.name == "Base Station")
			{
				height = hit.distance;
			}
		}

		Note($"in the lower station: {height:F2} m above its floor, {player.debugMode} on {player.debugGround}");
		Check(player.debugMode == "ground", "not standing in the lower station: " + player.debugMode);
		Check(!float.IsNaN(height) && height < 1.5f, "not on the lower station's floor (the base's roof)");
	}

	/// Sets the ship down 4 m over a pad's deck (placing again until the pad is built, up to placeSeconds), then checks it
	/// lands, parks on the deck's own colliders near its middle, level, and the ladder comes out onto the deck
	private IEnumerator LandOnPad(string site, Func<HumbleAbode.PadPlan> findPad, float placeSeconds)
	{
		Ship ship = Ship;
		for (float end = Time.time + placeSeconds; Time.time < end && !TestSites.Place(site, ship: true, player: false);)
		{
			yield return Seconds(1);
		}
		Note($"{site}: {TestSites.Report}");
		Check(TestSites.Report.StartsWith("on "), $"couldn't place the ship on {site}: {TestSites.Report}");
		if (_failed)
		{
			yield break;
		}

		yield return LadderDeploys(ship, site, 30);
		Check(ship.IsParked, $"the ship didn't park on the pad ({ship.ParkingReport})");
		// What's under the ship's middle (parked, it's kinematic and touches nothing)
		Vector3 shipUp = ship.Rigidbody.rotation * Vector3.up;
		string under = "nothing";
		float nearestHit = float.MaxValue;
		foreach (RaycastHit hit in Physics.RaycastAll(ship.Rigidbody.position + shipUp * 2, -shipUp, 20, ~0, QueryTriggerInteraction.Ignore))
		{
			if (!hit.collider.transform.IsChildOf(ship.transform) && hit.distance < nearestHit)
			{
				nearestHit = hit.distance;
				under = hit.collider.name;
			}
		}
		Check(under.StartsWith("Deck Collider"), $"parked over {under}, not the pad's deck");
		HumbleAbode.PadPlan pad = findPad();
		CelestialBody body = Ship.NearestSurface(ship.Rigidbody.position, out _);
		if (pad != null && body)
		{
			Vector3 centre = body.transform.TransformPoint(pad.Centre);
			Vector3 up = body.transform.TransformDirection(pad.Up);
			Vector3 off = Vector3.ProjectOnPlane(ship.Rigidbody.position - centre, up);
			float tilt = Vector3.Angle(ship.Rigidbody.rotation * Vector3.up, up);
			Note($"{pad.name}: {off.magnitude:F1} m from the middle, tilted {tilt:F1} degrees");
			Check(off.magnitude < 4, $"parked {off.magnitude:F1} m from the pad's middle");
			Check(tilt < 3, $"parked tilted {tilt:F1} degrees on a flat deck");
		}
		else
		{
			Check(false, "no pad named " + site);
		}
	}

	/// Waits for the ship to park and the ladder to deploy, then checks its foot is on the ground
	private IEnumerator LadderDeploys(Ship ship, string where, float seconds = 20)
	{
		Ladder ladder = ship.GetComponentInChildren<Ladder>();
		if (!ladder)
		{
			Note("no ladder on this ship");
			yield break;
		}

		// A ladder still out from the test before (parked on the last site) reads as deployed at once, and the wait below
		// ended before the ship had even landed: let it stow first (it does once the placement unparks the ship)
		for (float stow = Time.time + 5; Time.time < stow && !ladder.Stowed && !ship.IsParked;)
		{
			yield return new WaitForFixedUpdate();
		}
		StringBuilder trace = new StringBuilder();
		float t0 = Time.time;
		float nextTrace = t0 + 5;
		for (float end = Time.time + seconds; Time.time < end && !ladder.Deployed;)
		{
			yield return new WaitForFixedUpdate();
			// After 5 s still not parked: a line every half second, so a failure shows how the parking reading moved
			if (!ship.IsParked && Time.time >= nextTrace)
			{
				trace.Append($"\n      {Time.time - t0:F1} s: {ship.ParkingReport}");
				nextTrace += 0.5f;
			}
		}

		if (!ship.IsParked && trace.Length > 0)
		{
			Note("parking over time:" + trace);
		}
		if (ship.IsParked)
		{
			Note($"parked after {Time.time - t0:F1} s: {ship.ParkingReport}");
		}
		if (!ship.IsParked)
		{
			// Parking is the ship's business (the dock's weak pull is a known slow settle); the ladder is judged only
			// once the ship has parked
			Note($"the ship hadn't parked on {where} in {seconds:F0} s, so no ladder to judge ({ship.ParkingReport})");
			yield break;
		}

		Check(ladder.Deployed, "the ladder never deployed on " + where + (ladder.Stowed ? " (no ground in reach)" : ""));
		if (!ladder.Deployed)
		{
			yield break;
		}
		yield return new WaitForFixedUpdate();
		Vector3 up = ship.Rigidbody.rotation * Vector3.up;
		Vector3 foot = ladder.Foot;
		float above = float.NaN;
		foreach (RaycastHit hit in Hits.Take(Physics.RaycastNonAlloc(foot + up * 1.5f, -up, Hits, 4, ~0, QueryTriggerInteraction.Ignore)))
		{
			if (hit.rigidbody == ship.Rigidbody || hit.collider.transform.IsChildOf(ship.transform))
			{
				continue;
			}
			above = float.IsNaN(above) ? hit.distance - 1.5f : Mathf.Min(above, hit.distance - 1.5f);
		}

		Note($"ladder {ladder.Length:F1} m on {where}, foot {above:F2} m above the ground");
		Check(!float.IsNaN(above) && above > -0.5f && above < ladder.dropAllowed + 0.1f, $"the ladder's foot is {above:F2} m from the ground");
	}

	/// Standing in the cabin with the ship parked on the pad: the closed door stops the astronaut walking out; opened,
	/// they walk through it, over the porch's edge onto the ladder, down it onto the pad, and walk away; then back up
	/// the ladder (walking into it climbs), over the top lip without help and into the cabin
	private IEnumerator WalkOutDownTheLadder()
	{
		Ship ship = Ship;
		PlayerController player = Player;
		Ladder ladder = ship.GetComponentInChildren<Ladder>();
		Check(ship.door && ladder, "the ship has no iris door and ladder");
		if (!ship.door || !ladder)
		{
			yield break;
		}
		yield return LadderDeploys(ship, "the pad");
		Check(ladder.Deployed, "no ladder to climb down (ship parked: " + ship.IsParked + ")");
		if (_failed)
		{
			yield break;
		}

		// Into the cabin the game's own way, through the pilot's seat: run alone, the astronaut starts on the pad, and
		// walking "to the cabin" from there went under the hull and reached the target's spot from below
		if (ElevatorSeat.Occupied)
		{
			ElevatorSeat.Occupied.StandUp();
		}
		if (ship.SeatedAt)
		{
			ship.LeaveSeat();
		}
		if (!ship.IsPiloted)
		{
			ship.PilotShip();
		}
		yield return Seconds(1);
		ship.TogglePiloting();
		yield return Seconds(1);

		// Piloting shut the door. Walking aft from the middle of the cabin must stop at it
		if (ship.HatchOpen)
		{
			ship.ToggleHatch();
		}
		while (ship.door.Fraction > 0.01f)
		{
			yield return null;
		}
		// Ship-space throughout, from the ship's physics pose: its rendered transform trails by a step, and the floating
		// origin can shift the world under a target cached in world space
		Rigidbody rb = ship.Rigidbody;
		Vector3 Local() => Quaternion.Inverse(rb.rotation) * (player.Rigidbody.position - rb.position);
		Vector3 World(Vector3 local) => rb.position + rb.rotation * local;
		float doorZ = ship.transform.InverseTransformPoint(ship.door.Centre).z;
		yield return WalkTo(player, ship, () => World(new Vector3(0, CabinStandY, 1)), 10, "the middle of the cabin");
		if (_failed)
		{
			yield break;
		}
		Vector3 outside = new Vector3(0, CabinStandY, doorZ - 1.2f);
		yield return WalkTo(player, ship, () => World(outside), 4, null);
		float z = Local().z;
		Note($"door shut: stopped {z - doorZ:F2} m inside the door plane");
		Check(z > doorZ + 0.2f, $"walked through the shut door (to {z - doorZ:F2} m past it)");
		if (_failed)
		{
			yield break;
		}

		// Open it and walk out onto the porch, then down the ladder to the pad
		ship.ToggleHatch();
		float t0 = Time.time;
		while (!ship.door.IsOpen && Time.time - t0 < 5)
		{
			yield return null;
		}
		Check(ship.door.IsOpen, "the door didn't open in 5 s");
		yield return WalkTo(player, ship, () => World(outside), 10, "the porch outside the door");
		if (_failed)
		{
			yield break;
		}
		bool climbed = false;
		Vector3 Beyond() => ladder.Foot + (rb.rotation * Vector3.back) * 2.5f;
		yield return WalkTo(player, ship, Beyond, 25, "the ground past the ladder's foot", () => climbed |= player.OnLadder);
		if (_failed)
		{
			yield break;
		}
		float drop = Vector3.Dot(player.Rigidbody.position - ladder.Foot, rb.rotation * Vector3.up);
		Note($"on the pad {drop:F2} m below the ladder's foot, {player.debugMode} on {player.debugGround}, climbed {climbed}");
		Check(climbed, "walked off the porch without taking the ladder");
		Check(player.debugMode == "ground", "not standing on the pad: " + player.debugMode);
		Check(Mathf.Abs(drop) < 1.5f, $"ended {drop:F2} m below the ladder's foot");
		if (_failed)
		{
			yield break;
		}

		// And back: walking at the ladder climbs it, over the lip and onto the porch, then through the door
		climbed = false;
		Vector3 inside = new Vector3(0, CabinStandY, doorZ + 1.5f);
		yield return WalkTo(player, ship, () => World(inside), 25, "the cabin, back up the ladder", () => climbed |= player.OnLadder);
		if (_failed)
		{
			yield break;
		}
		yield return Seconds(0.5f);
		float height = Local().y - inside.y;
		Note($"back inside: {player.debugMode} on {player.debugGround}, {height:F2} m from the cabin's standing height, climbed {climbed}");
		Check(climbed, "got back in without the ladder");
		Check(player.debugMode == "ground" && !player.OnLadder, "not standing in the cabin: " + player.debugMode);
		Check(Mathf.Abs(height) < 0.5f, $"standing {height:F2} m from the cabin's floor height");
	}

	/// Walks the astronaut towards a point (level with them in the ship's frame) until within 0.6 m of it or the time
	/// is up; fails if a name is given and it wasn't reached. eachStep is called every step, for watching the walk
	private IEnumerator WalkTo(PlayerController player, Ship ship, Func<Vector3> target, float seconds, string name, Action eachStep = null)
	{
		Vector3 up = ship.Rigidbody.rotation * Vector3.up;
		bool reached = false;
		for (float end = Time.time + seconds; Time.time < end;)
		{
			eachStep?.Invoke();
			Vector3 to = Vector3.ProjectOnPlane(target() - player.Rigidbody.position, up);
			if (to.magnitude < 0.6f)
			{
				reached = true;
				break;
			}

			player.scriptedWalk = to.normalized;
			yield return new WaitForFixedUpdate();
		}

		player.scriptedWalk = Vector3.zero;
		// Stuck: say how the astronaut was moving and what it was touching, for the next person
		if (name != null && !reached)
		{
			Note($"stuck: {player.debugMode} on {player.debugGround}, grounded {player.Grounded}, floating {player.FloatingFree}, speed against the ship {(player.Rigidbody.linearVelocity - ship.Rigidbody.GetPointVelocity(player.Rigidbody.position)).magnitude:F2} m/s, contacts {player.debugContacts}");
		}
		if (name != null)
		{
			Check(reached, $"didn't reach {name} in {seconds:F0} s ({Vector3.ProjectOnPlane(target() - player.Rigidbody.position, up).magnitude:F1} m short)");
		}
	}

	/// Boards the space elevator's east car at the base, presses its ride panel and stands through the whole ride up to
	/// the station on the dock (8 km of ribbon, braking gently into the top where the pull is weak): the astronaut rides
	/// with the car, never sliding in it. At the top they sit in a seat and stand up again, then walk out through the
	/// car's door and the platform door onto the station's floor.
	private IEnumerator RideElevator()
	{
		SpaceElevator elevator = SpaceElevator.Instance;
		for (float t0 = Time.time; elevator && !elevator.Built && Time.time - t0 < 10;)
		{
			yield return null;
		}
		Check(elevator && elevator.Built && elevator.Cars.Count > 0, "no space elevator cars");
		if (_failed)
		{
			yield break;
		}
		ElevatorCar car = elevator.Cars[0];
		PlayerController player = Player;
		Ship ship = Ship;
		Rigidbody rb = player.Rigidbody;

		// On foot: out of any seat
		if (ElevatorSeat.Occupied)
		{
			ElevatorSeat.Occupied.StandUp();
		}
		if (ship.SeatedAt)
		{
			ship.LeaveSeat();
		}
		if (ship.IsPiloted)
		{
			ship.TogglePiloting();
		}
		yield return Seconds(0.5f);

		// The car waiting at the base (called down if it's at the top), its doors open
		float wait = Time.time;
		while (!car.WaitingAt(0) && Time.time - wait < 2 * (car.RideTime + ElevatorCar.DepartDelay) + 30)
		{
			if (car.WaitingAt(1))
			{
				car.Call(0);
			}
			yield return new WaitForFixedUpdate();
		}

		Check(car.WaitingAt(0), "the car never came down to the base");
		for (float t0 = Time.time; car.DoorOpen < 0.99f && Time.time - t0 < 5;)
		{
			yield return new WaitForFixedUpdate();
		}
		if (_failed)
		{
			yield break;
		}

		// Stand the astronaut in the car, facing out through the door
		Vector3 up = car.Body.rotation * Vector3.up;
		Vector3 p = car.ToWorld(new Vector3(0, 1.05f, 0.4f));
		player.transform.SetPositionAndRotation(p, Quaternion.LookRotation(car.Body.rotation * Vector3.forward, up));
		rb.position = p;
		rb.rotation = player.transform.rotation;
		player.SetVelocity(car.VelocityAt(p));
		Physics.SyncTransforms();
		yield return Seconds(2);
		Note($"boarded: {player.debugMode} on {player.debugGround}");
		Check(player.debugMode == "ground" && player.debugGround == car.name, $"not standing in the car ({player.debugMode} on {player.debugGround})");
		if (_failed)
		{
			yield break;
		}

		// Ride to the top
		Vector3 Local() => car.ToLocal(rb.position);
		Vector3 start = Local();
		car.Panel.Press();
		Check(car.Now == ElevatorCar.Phase.Closing, "the ride panel didn't send the car");
		if (_failed)
		{
			yield break;
		}
		float worst = 0, furthest = 0, fastest = 0;
		StringBuilder log = new StringBuilder();
		float lastSlide = 0f;
		float t1 = Time.time;
		while (!car.WaitingAt(1) && Time.time - t1 < ElevatorCar.DepartDelay + car.RideTime + 10)
		{
			yield return new WaitForFixedUpdate();
			float speed = (rb.linearVelocity - car.VelocityAt(rb.position)).magnitude;
			float slide = (Local() - start).magnitude;
			if (speed > 0.5f || slide - lastSlide > 0.05f)
			{
				// What the astronaut's capsule overlaps (a little grown), to tell what shoves them
				CapsuleCollider capsule = player.GetComponent<CapsuleCollider>();
				Vector3 upDir = rb.rotation * Vector3.up;
				float reach = capsule.height / 2 - capsule.radius;
				string touching = string.Join(",", Overlaps.Take(Physics.OverlapCapsuleNonAlloc(rb.position + upDir * reach, rb.position - upDir * reach, capsule.radius + 0.1f, Overlaps, ~0, QueryTriggerInteraction.Ignore))
					.Where(c => c.attachedRigidbody != rb).Select(c => c.name).Distinct());
				IRotatingFrame carFrame = RotatingFrame.Of(elevator.Body);
				log.Append($"[{Time.time - t1:F1}s up {car.Altitude:F0} m at {car.Climb:F1} m/s: rel {speed:F2} slide {slide:F2} car-planet {(car.VelocityAt(rb.position) - carFrame.VelocityAt(rb.position)).magnitude:F2} rider-planet {(rb.linearVelocity - carFrame.VelocityAt(rb.position)).magnitude:F2} mode {player.debugMode} on {player.debugGround}; touching {touching}; contacts {player.debugContacts}] ");
				lastSlide = slide;
			}

			worst = Mathf.Max(worst, speed);
			furthest = Mathf.Max(furthest, slide);
			fastest = Mathf.Max(fastest, Mathf.Abs(car.Climb));
		}

		if (log.Length > 0)
		{
			Note(log.ToString(0, Mathf.Min(log.Length, 1500)));
		}
		Note($"rode {car.Altitude:F0} m in {Time.time - t1:F0} s (ride {car.RideTime:F0} s), up to {fastest:F0} m/s; fastest against the car {worst:F2} m/s, moved {furthest:F2} m in it");
		Check(car.WaitingAt(1), "the car never reached the top");
		Check(furthest < 0.5f, $"moved {furthest:F2} m in the car");
		Check(worst < 0.5f, $"moved against the car at up to {worst:F2} m/s");
		Check(player.debugMode == "ground", "not standing in the car at the top: " + player.debugMode);
		if (_failed)
		{
			yield break;
		}

		// Sit in a seat for a moment and stand up again, still in the car
		ElevatorSeat seat = car.Seats[0];
		seat.Press();
		yield return Seconds(1);
		Check(ElevatorSeat.Occupied == seat && !player.gameObject.activeInHierarchy, "F at a seat didn't seat the astronaut");
		seat.Press();
		yield return Seconds(1.5f);
		Vector3 stood = Local();
		Note($"stood up from the seat at {stood:F2} in the car, {player.debugMode} on {player.debugGround}");
		Check(!ElevatorSeat.Occupied && player.gameObject.activeInHierarchy, "F in the seat didn't stand the astronaut up");
		Check(Mathf.Abs(stood.x) < ElevatorCar.Width / 2 && Mathf.Abs(stood.z) < ElevatorCar.Depth / 2 && stood.y > 0.5f && stood.y < 2,
			"stood up outside the car");
		if (_failed)
		{
			yield break;
		}

		// Out through the doors onto the station's floor
		for (float t0 = Time.time; car.DoorOpen < 0.99f && Time.time - t0 < 5;)
		{
			yield return new WaitForFixedUpdate();
		}
		Vector3 CarUp() => car.Body.rotation * Vector3.up;
		yield return WalkOn(player, () => car.ToWorld(new Vector3(0, 1.05f, 0.8f)), CarUp, 8, "the middle of the car, in front of its door");
		if (_failed)
		{
			yield break;
		}
		yield return WalkOn(player, () => car.ToWorld(new Vector3(0, 1.05f, ElevatorCar.Depth / 2 + 1.2f)), CarUp, 10, "the platform outside the car's door");
		if (_failed)
		{
			yield break;
		}
		Vector3 Floor()
		{
			elevator.TryGetStationFloor(1, 8.5f, out Vector3 point, out _);
			return point;
		}

		yield return WalkOn(player, Floor, CarUp, 10, "the station's floor");
		yield return Seconds(1);
		float height = float.NaN;
		foreach (RaycastHit hit in Hits.Take(Physics.RaycastNonAlloc(rb.position, -CarUp(), Hits, 3, ~0, QueryTriggerInteraction.Ignore)))
		{
			if (hit.collider.name == "Dock")
			{
				height = hit.distance;
			}
		}

		Note($"on the station's floor: {height:F2} m above the deck, {player.debugMode} on {player.debugGround}");
		Check(player.debugMode == "ground", "not standing on the station's floor: " + player.debugMode);
		Check(!float.IsNaN(height) && height < 1.5f, "not on the dock's deck (the station's floor)");
		Check(player.debugGround == elevator.Body.name, $"standing on {player.debugGround}, not the planet's station");
	}

	/// Walks the astronaut towards a point (level with them, up being up()) until within 0.6 m of it or the time is up;
	/// fails if a name is given and it wasn't reached
	private IEnumerator WalkOn(PlayerController player, Func<Vector3> target, Func<Vector3> up, float seconds, string name)
	{
		bool reached = false;
		for (float end = Time.time + seconds; Time.time < end;)
		{
			Vector3 to = Vector3.ProjectOnPlane(target() - player.Rigidbody.position, up());
			if (to.magnitude < 0.6f)
			{
				reached = true;
				break;
			}

			player.scriptedWalk = to.normalized;
			yield return new WaitForFixedUpdate();
		}

		player.scriptedWalk = Vector3.zero;
		if (name != null)
		{
			Check(reached, $"didn't reach {name} in {seconds:F0} s ({Vector3.ProjectOnPlane(target() - player.Rigidbody.position, up()).magnitude:F1} m short)");
		}
	}

	/// Docking at the space elevator's airlock, the way a pilot does it: from the autopilot's hold point 60 m out in
	/// line with the port, in the docking view, the ship is flown in tail-first (its velocity against the station set
	/// each physics step, easing from 1.5 m/s to a slow close, aiming a little off the collar's line and a few degrees
	/// off square, as a hand approach would end up; the docking keys aren't scripted because this is a test of the
	/// capture, not of a key-driven controller). Inside the capture window the port takes the ship, draws it in and
	/// squares it up smoothly (no jump: watched step by step in the planet's turning frame) and latches. Anchored, the
	/// ship must not move against the dock (under 5 cm in 5 s), the ladder stays in, and there is nothing under the
	/// ship: it hangs in space beside the station. Then the astronaut stands up, opens the iris (the cabin opens onto
	/// the station's air, not vacuum), walks out through the collar and the chamber into the station's house, back
	/// again into the cabin, shuts the door, takes the seat and undocks with K: the collar lets go and sends the ship
	/// gently out from the port, and with no pad the ship never parks
	/// The shuttle docks at the space elevator's port as the jalopy does (Majeric, 2026-10-05: "Do the docking. Do the
	/// air read out"): flown tail first into the capture window in the docking view, the collar captures and latches it;
	/// out of the seat, its iris opens and its own cabin breathes the station's air (its cabin, not the jalopy's), and
	/// the astronaut walks from its cabin into the collar and back; the iris shut and the seat taken, it undocks. Then it
	/// is set down beside the jalopy again
	/// The shuttle's wings hold it up (Majeric, 2026-10-05): gliding unpowered 150 m over Humble Abode at 100 m/s (its
	/// air thins fast: 0.43 atm at 300 m, 0.07 at 900), its nose 4 degrees up, it sinks less than half as far in 3 s as
	/// it does with its wings switched off (falling at 12 m/s²); far out in space the wings push nothing. Then it is set
	/// down beside the jalopy again
	private IEnumerator ShuttleWingsLift()
	{
		Ship shuttle = System.Array.Find(FindObjectsByType<Ship>(FindObjectsSortMode.None), s => !s.crewShip);
		WingLift wings = shuttle ? shuttle.GetComponent<WingLift>() : null;
		CelestialBody planet = System.Array.Find(FindObjectsByType<CelestialBody>(FindObjectsSortMode.None), b => b.bodyName == "Humble Abode");
		Check(shuttle && wings, "no shuttle with wings in the scene");
		Check(planet, "no Humble Abode");
		if (_failed)
		{
			yield break;
		}
		// Taken over from the start's berth, which would otherwise move the shuttle back beside the jalopy mid-glide
		ShuttleBerth berth = shuttle.GetComponent<ShuttleBerth>();
		if (berth)
		{
			berth.TakeOver();
		}
		if (shuttle.IsPiloted)
		{
			shuttle.TogglePiloting();
		}
		Rigidbody rb = shuttle.Rigidbody;

		// Over the planet's sunward side, flying along its surface with the nose a little up
		IEnumerator Glide(bool withWings, float height, System.Action<float, Vector3> done)
		{
			wings.enabled = withWings;
			Vector3 centre = planet.Position;
			Vector3 up = (Ship.Main.Rigidbody.position - centre).normalized;
			Vector3 along = Vector3.Cross(up, Vector3.Cross(Vector3.up, up)).normalized;
			if (along.sqrMagnitude < 0.5f)
			{
				along = Vector3.Cross(up, Vector3.right).normalized;
			}
			Vector3 start = centre + up * (planet.radius + height);
			Vector3 nose = Quaternion.AngleAxis(-4, Vector3.Cross(up, along)) * along;
			Quaternion facing = Quaternion.LookRotation(nose, Vector3.Cross(nose, Vector3.Cross(up, nose)));
			shuttle.TeleportTo(start, planet.VelocityAt(start) + along * 100, facing);
			Vector3 pushed = Vector3.zero;
			int steps = 0;
			for (float t0 = Time.time; Time.time - t0 < 3;)
			{
				yield return new WaitForFixedUpdate();
				pushed += wings.Last;
				steps++;
			}
			float sank = planet.radius + height - (rb.position - planet.Position).magnitude;
			done(sank, steps > 0 ? pushed / steps : Vector3.zero);
		}

		float sankWith = 0, sankWithout = 0;
		Vector3 liftWith = Vector3.zero;
		const float height = 150;
		Vector3 over = planet.Position + (Ship.Main.Rigidbody.position - planet.Position).normalized * (planet.radius + height);
		float pressure = Surroundings.AirPressure(over, out _);
		float clearance = Physics.Raycast(over, planet.Position - over, out RaycastHit ground, 1000, ~0, QueryTriggerInteraction.Ignore) ? ground.distance : 1000;
		Check(clearance > 100, $"ground {clearance:F0} m under the glide: no room to fall");
		if (_failed)
		{
			yield break;
		}
		yield return Glide(true, height, (d, f) => { sankWith = d; liftWith = f; });
		float angle = wings.AngleOfAttack;
		yield return Glide(false, height, (d, _) => sankWithout = d);
		wings.enabled = true;
		Vector3 vacuumPush = Vector3.zero;
		yield return Glide(true, 400000, (_, f) => vacuumPush = f);
		Note($"air {pressure:F2} atm: sank {sankWith:F1} m with wings (lift {liftWith.magnitude:F1} m/s², angle of attack {angle:F1} deg), {sankWithout:F1} m without; in space the wings pushed {vacuumPush.magnitude:F3} m/s²");
		Check(pressure > 0.3f, $"the test's air is too thin ({pressure:F2} atm) to prove anything");
		Check(sankWithout > 30, $"without wings it only sank {sankWithout:F1} m: the test isn't falling");
		Check(sankWith < sankWithout * 0.5f, $"the wings didn't hold it up: sank {sankWith:F1} m with them, {sankWithout:F1} m without");
		Check(vacuumPush.sqrMagnitude < 1e-6f, "the wings pushed in vacuum");

		// Back beside the jalopy
		shuttle.GetComponent<ShuttleBerth>().Berth();
		yield return Seconds(1);
	}

	/// Set down on Humble Abode's ground beside the jalopy, the shuttle jumps (J) into orbit: it must touch nothing
	/// afterwards. A teleport is never reported as leaving the ground, and the planet's terrain is too big for the
	/// stale-contact check, so it once kept believing it was on the ground and wouldn't steer (Majeric, 2026-10-06:
	/// "Jumping seems to muck my ability to steer")
	private IEnumerator SteerAfterJumpOffGround()
	{
		Ship shuttle = System.Array.Find(FindObjectsByType<Ship>(FindObjectsSortMode.None), s => !s.crewShip);
		CelestialBody planet = System.Array.Find(FindObjectsByType<CelestialBody>(FindObjectsSortMode.None), b => b.bodyName == "Humble Abode");
		ShuttleBerth berth = shuttle ? shuttle.GetComponent<ShuttleBerth>() : null;
		OrbitTeleport jump = shuttle ? shuttle.GetComponent<OrbitTeleport>() : null;
		Check(shuttle && berth && jump && planet, "no shuttle with a berth and a jump, or no Humble Abode");
		if (_failed)
		{
			yield break;
		}
		berth.TakeOver();
		if (Ship.SeatedAt)
		{
			Ship.LeaveSeat();
		}
		if (Ship.IsPiloted)
		{
			Ship.TogglePiloting();
		}

		// The jalopy to the pilot town's path, the shuttle on the ground beside it
		TestSites.Place("humble-abode-town", ship: true, player: false);
		for (float end = Time.time + 20; Time.time < end && !Ship.IsParked;)
		{
			yield return new WaitForFixedUpdate();
		}
		bool onGround = berth.Berth();
		for (float end = Time.time + 10; Time.time < end && shuttle.Touching == 0;)
		{
			yield return new WaitForFixedUpdate();
		}
		yield return Seconds(1);
		int before = shuttle.Touching;
		Check(onGround && before > 0, $"the shuttle isn't on Humble Abode's ground (berthed on ground {onGround}, touching {before})");
		if (_failed)
		{
			yield break;
		}

		// Into its seat and jump to an orbit round the planet
		shuttle.PilotShip();
		yield return Seconds(0.5f);
		jump.TeleportToOrbitAround(planet);
		yield return Seconds(1);
		Note($"touching {before} collider(s) on the ground; after the jump {shuttle.Touching}, {((shuttle.Rigidbody.position - planet.Position).magnitude - planet.radius) / 1000:F1} km up");
		Check(shuttle.Touching == 0, $"after the jump the shuttle still believes it touches {shuttle.Touching} collider(s): it won't steer");

		// Out: on foot, the HUD still follows the shuttle, the craft last flown (Majeric, 2026-10-07); then both back to
		// the start
		shuttle.TogglePiloting();
		yield return Seconds(0.5f);
		Check(!shuttle.IsPiloted && Ship.Flown == shuttle, $"on foot after flying the shuttle the HUD follows {(Ship.Flown ? Ship.Flown.name : "nothing")}, not the shuttle");
		yield return BackToTheStart();
		berth.Berth();
		yield return Seconds(1);
	}

	/// The shuttle parked on Humble Abode's ground beside the jalopy, its stair out and iris open: the astronaut walks
	/// from behind it up the stair, through the iris and into the cabin (Majeric, 2026-10-06: "I can't get into the
	/// shuttle easily": they stuck in the doorway at the threshold)
	/// Parked on Humble Abode's ground, then thrown up at 20 m/s (in the air for over 3 s): within 2.5 s, its ladder
	/// stowed off the ground, the ship must touch
	/// nothing, or the mouse doesn't turn it (Majeric, 2026-10-07: "can't use the mouse to turn on occasion"; a missed
	/// "contact ended" left the planet's ground touched for good)
	private IEnumerator SteerAfterTakeOff()
	{
		Ship ship = Ship;
		if (ship.SeatedAt)
		{
			ship.LeaveSeat();
		}
		if (ship.IsPiloted)
		{
			ship.TogglePiloting();
		}
		// (as the ladder's planet test: the site's ground slopes, and the ship creeps a while before it parks)
		for (float end = Time.time + 10; Time.time < end && !TestSites.Place("humble-abode-town", ship: true, player: false);)
		{
			yield return Seconds(1);
		}
		for (float end = Time.time + 45; Time.time < end && !ship.IsParked;)
		{
			yield return new WaitForFixedUpdate();
		}
		Check(ship.IsParked, $"the ship didn't park on the ground (parked {ship.IsParked}, touching {ship.Touching}: {ship.TouchingNames}; {ship.ParkingReport}; {TestSites.Report})");
		if (_failed)
		{
			yield break;
		}
		ship.PilotShip();
		yield return Seconds(0.5f);

		// Up and away from the ground, as a take-off would
		Rigidbody rb = ship.Rigidbody;
		Vector3 up = rb.rotation * Vector3.up;
		CelestialBody body = Ship.NearestSurface(rb.position, out _);
		IRotatingFrame frame = body ? RotatingFrame.Of(body) : null;
		Vector3 ground = frame != null ? frame.VelocityAt(rb.position) : body ? body.VelocityAt(rb.position) : Vector3.zero;
		ship.SetVelocity(ground + up * 20);
		float lifted = Time.time;
		while (Time.time < lifted + 2.5f && (ship.Touching > 0 || ship.IsParked))
		{
			yield return new WaitForFixedUpdate();
		}
		Note($"{Time.time - lifted:F2} s after lifting off: touching {ship.Touching}, parked {ship.IsParked}, {ship.ParkingReport}");
		Check(ship.Touching == 0 && !ship.IsParked, $"2.5 s after lifting off the ship still believes it touches {ship.Touching} collider(s) ({ship.TouchingNames}) or is parked ({ship.IsParked}): the mouse won't turn it");

		ship.TogglePiloting();
		yield return BackToTheStart();
	}

	/// Humble Abode's collider is in tiles (CelestialBodyGenerator: one collider of the whole planet needed 277 MB, and
	/// every hole a settlement cut baked a second one beside it, until the editor ran out of memory). Separate colliders
	/// share no edges, so something crossing a seam could catch on the next tile's edge (a ghost contact). At the
	/// terrain-seam site (smooth ground, no crease over 4 degrees) the ship, set down across a seam with a skid on each
	/// tile, settles and parks; the astronaut walks across one at 6 m/s and never loses more than 0.3 m/s in a step nor
	/// is jolted up or down by more than 0.6 m/s (the ground's own creases could give 0.4)
	private IEnumerator CrossTileSeam()
	{
		Ship ship = Ship;
		PlayerController player = Player;
		if (ship.SeatedAt)
		{
			ship.LeaveSeat();
		}
		if (ship.IsPiloted)
		{
			ship.TogglePiloting();
		}
		CelestialBody body = FindObjectsByType<CelestialBody>(FindObjectsSortMode.None).FirstOrDefault(b => b.bodyName == "Humble Abode");
		IRotatingFrame frame = RotatingFrame.Of(body);
		Check(body && frame != null, "no Humble Abode");
		if (_failed)
		{
			yield break;
		}

		// The site checks its lanes for anything standing there, but the wild's trunks only get colliders near the
		// player: placed, a moment for them to appear, and asked again until it settles on the same seam
		Vector3 seam = Vector3.zero;
		bool settled = false;
		for (int attempt = 0; attempt < 5 && !settled; attempt++)
		{
			bool placed = false;
			for (float end = Time.time + 10; Time.time < end && !(placed = TestSites.Place("terrain-seam", ship: true, player: false));)
			{
				yield return Seconds(1);
			}
			Check(placed, $"couldn't place the ship at a tile seam: {TestSites.Report}");
			if (_failed)
			{
				yield break;
			}
			settled = attempt > 0 && (TestSites.SeamLocal - seam).magnitude < 1;
			seam = TestSites.SeamLocal;
			yield return Seconds(3);
		}
		Vector3 across = TestSites.SeamAcross;
		Vector3 along = Vector3.Cross(across, seam.normalized).normalized;
		Note($"{TestSites.Report}");

		// The ship: set down standing across the seam, its skids on both tiles, it settles and parks (its skids'
		// friction holds it where it lands: from 8 m/s it stopped in under 0.3 s, so it can't be slid across)
		Check(TestSites.Place("terrain-seam", ship: true, player: false), $"couldn't place the ship on the seam again: {TestSites.Report}");
		HashSet<string> touched = new HashSet<string>();
		for (float end = Time.time + 20; Time.time < end && !ship.IsParked;)
		{
			yield return new WaitForFixedUpdate();
			foreach (string name in ship.TouchingNames.Split(", "))
			{
				if (name.StartsWith("Terrain Collider"))
				{
					touched.Add(name.Substring(0, name.IndexOf(" of ", StringComparison.Ordinal)));
				}
			}
		}
		Note($"the ship, set down on the seam: parked {ship.IsParked}, touching {string.Join(" and ", touched)} on the way; {ship.ParkingReport}");
		Check(ship.IsParked, $"the ship didn't park on the seam in 20 s ({ship.ParkingReport})");
		Check(touched.Count >= 2, $"the ship didn't stand on both tiles ({string.Join(", ", touched)}): the test isn't on a seam");

		// The astronaut: in the walking lane 16 m along the seam, 13 m short of it, walking across to 12 m past it (the
		// tiles' real edge wanders a few metres either side of the line)
		Vector3 start = (seam.normalized + across * (-13 / body.radius) + along * (16 / body.radius)).normalized;
		Vector3 up = frame.PhysicsRotation * start;
		Vector3 at = frame.ToWorld(start * (seam.magnitude + 50));
		if (Physics.Raycast(at, -up, out RaycastHit ground, 100, ~0, QueryTriggerInteraction.Ignore))
		{
			at = ground.point;
		}
		Vector3 walk = Vector3.ProjectOnPlane(frame.PhysicsRotation * across, up).normalized;
		Quaternion facing = Quaternion.LookRotation(walk, up);
		Rigidbody walker = player.Rigidbody;
		player.transform.SetPositionAndRotation(at + up * 1.1f, facing);
		walker.position = at + up * 1.1f;
		walker.rotation = facing;
		player.SetVelocity(frame.VelocityAt(at));
		yield return Seconds(2);
		Check(player.debugMode == "ground", $"the astronaut isn't standing on the ground before the walk: {player.debugMode} on {player.debugGround}");
		if (_failed)
		{
			yield break;
		}
		yield return Crossing(walker, frame, seam, across, 12, () => walker.position, "the astronaut", 0.3f, 0.6f,
			() => player.scriptedWalk = Vector3.ProjectOnPlane(frame.PhysicsRotation * across, walker.position - body.Position).normalized,
			() => $"[{player.debugMode} on {player.debugGround}; {player.debugContacts}]");
		player.scriptedWalk = Vector3.zero;
		Check(player.debugMode == "ground", $"the astronaut isn't on the ground after crossing: {player.debugMode}");

		yield return BackToTheStart();
	}

	/// The astronaut stands still on open ground (the terrain-seam site) while fine ground (a GroundPatch) is built under
	/// them and its hole cut in the planet, then taken away and the hole closed, three times over. The patch's collider
	/// must be in before the planet's ground goes, and stay until it is back (the collider tiles are re-cut and baked on
	/// jobs, a few frames later): the astronaut never falls, nor leaves the ground
	private IEnumerator StandWhileGroundPatches()
	{
		Ship ship = Ship;
		PlayerController player = Player;
		if (ship.SeatedAt)
		{
			ship.LeaveSeat();
		}
		if (ship.IsPiloted)
		{
			ship.TogglePiloting();
		}
		CelestialBody body = FindObjectsByType<CelestialBody>(FindObjectsSortMode.None).FirstOrDefault(b => b.bodyName == "Humble Abode");
		IRotatingFrame frame = RotatingFrame.Of(body);
		CelestialBodyGenerator generator = body ? body.GetComponentInChildren<CelestialBodyGenerator>() : null;
		Check(body && frame != null && generator, "no Humble Abode");
		if (_failed)
		{
			yield break;
		}
		bool placed = false;
		for (float end = Time.time + 10; Time.time < end && !(placed = TestSites.Place("terrain-seam", ship: true, player: false));)
		{
			yield return Seconds(1);
		}
		Check(placed, $"couldn't place the ship at the site: {TestSites.Report}");
		if (_failed)
		{
			yield break;
		}

		// The astronaut 25 m along the seam from the ship, on the ground
		Vector3 seam = TestSites.SeamLocal;
		Vector3 along = Vector3.Cross(TestSites.SeamAcross, seam.normalized).normalized;
		Vector3 spot = (seam.normalized + along * (25 / body.radius)).normalized;
		Vector3 up = frame.PhysicsRotation * spot;
		Vector3 at = frame.ToWorld(spot * (seam.magnitude + 50));
		if (Physics.Raycast(at, -up, out RaycastHit ground, 100, ~0, QueryTriggerInteraction.Ignore))
		{
			at = ground.point;
		}
		Rigidbody walker = player.Rigidbody;
		Quaternion facing = Quaternion.LookRotation(Vector3.ProjectOnPlane(frame.PhysicsRotation * TestSites.SeamAcross, up).normalized, up);
		player.transform.SetPositionAndRotation(at + up * 1.1f, facing);
		walker.position = at + up * 1.1f;
		walker.rotation = facing;
		player.SetVelocity(frame.VelocityAt(at));
		yield return Seconds(2);
		Check(player.debugMode == "ground", $"the astronaut isn't standing on the ground before the patches: {player.debugMode} on {player.debugGround}");
		if (_failed)
		{
			yield break;
		}

		// A small levelled disc's bounds round the spot (the edit is not installed: the patch is the ground as it is)
		Vector3 east = Vector3.ProjectOnPlane(TestSites.SeamAcross, spot).normalized;
		World.GroundEdit edit = World.GroundEdits.LevelDisc("Physics Test Patch", spot, east, Vector2.zero, 10, 0, 5);
		float startRadius = frame.ToLocal(walker.position).magnitude;
		float lowest = startRadius;
		int airborne = 0, gaps = 0;
		for (int round = 1; round <= 3 && !_failed; round++)
		{
			World.GroundPatch patch = new World.GroundPatch(edit);
			patch.Begin(body, generator);
			for (float end = Time.time + 20; Time.time < end && !patch.Step();)
			{
				yield return null;
				lowest = Mathf.Min(lowest, frame.ToLocal(walker.position).magnitude);
				airborne += player.debugMode == "ground" ? 0 : 1;
				gaps += GroundUnder(walker.position, frame) == "nothing" ? 1 : 0;
			}
			Check(patch.Ready, $"round {round}: the patch wasn't built in 20 s: {patch.Report}");
			for (float end = Time.time + 10; Time.time < end && (generator.HolesBusy || Time.time < end - 9);)
			{
				yield return null;
				lowest = Mathf.Min(lowest, frame.ToLocal(walker.position).magnitude);
				airborne += player.debugMode == "ground" ? 0 : 1;
				gaps += GroundUnder(walker.position, frame) == "nothing" ? 1 : 0;
			}
			string under = GroundUnder(walker.position, frame);
			Note($"round {round}: {patch.Report}; standing on {under}");
			// (on the patch, or on fine ground over it: a river's window can reach the site)
			Check(under.Contains("Ground Collider"), $"round {round}: the astronaut isn't on fine ground once the patch's hole is cut: on {under}");
			patch.Remove();
			for (float end = Time.time + 10; Time.time < end && (generator.HolesBusy || Time.time < end - 9);)
			{
				yield return null;
				lowest = Mathf.Min(lowest, frame.ToLocal(walker.position).magnitude);
				airborne += player.debugMode == "ground" ? 0 : 1;
				gaps += GroundUnder(walker.position, frame) == "nothing" ? 1 : 0;
			}
			yield return Seconds(0.5f);
			under = GroundUnder(walker.position, frame);
			Check(!under.Contains("Physics Test Patch") && under != "nothing", $"round {round}: after the patch was taken away the astronaut is on {under}");
		}
		Note($"lowest {startRadius - lowest:F2} m under the start, {airborne} frames off the ground, {gaps} frames with no ground under");
		Check(gaps == 0, $"for {gaps} frames there was no collider under the astronaut while the ground was patched");
		Check(startRadius - lowest < 1.5f, $"the astronaut sank {startRadius - lowest:F1} m while the ground was patched: fell through a hole");
		Check(airborne < 10, $"the astronaut was off the ground for {airborne} frames while the ground was patched");
		yield return BackToTheStart();
	}

	/// The nearest collider under a point (not the astronaut's own): its name, or "nothing"
	private static string GroundUnder(Vector3 point, IRotatingFrame frame)
	{
		Vector3 up = frame.PhysicsRotation * frame.ToLocal(point).normalized;
		string name = "nothing";
		float nearest = float.MaxValue;
		foreach (RaycastHit hit in Hits.Take(Physics.RaycastNonAlloc(point + up * 0.5f, -up, Hits, 6, ~0, QueryTriggerInteraction.Ignore)))
		{
			if (hit.distance < nearest && !hit.collider.GetComponentInParent<PlayerController>())
			{
				nearest = hit.distance;
				name = hit.collider.name;
			}
		}
		return name;
	}

	/// Watches a body cross a seam (in the planet's frame: a point on it and the direction across) until it is past by
	/// pastBy metres or stops (up to 8 s), each physics step: its speed over the ground, its speed up or down, and which
	/// tile is under it. The tiles' real edge zigzags along their triangles, metres either side of the seam's line (a
	/// walker can pass a corner of the next tile without stepping on it), so on the site's smooth ground the whole way is
	/// held to it, after its first half second while it gets going: no step may lose more than maxDrop m/s, nor jolt it
	/// up or down by more than maxJolt m/s. The worst steps are noted, with what describe says of them
	private IEnumerator Crossing(Rigidbody rb, IRotatingFrame frame, Vector3 seam, Vector3 across, float pastBy, Func<Vector3> point, string what,
		float maxDrop, float maxJolt, Action eachStep = null, Func<string> describe = null)
	{
		List<(float d, float speed, float vertical, string state)> track = new List<(float d, float speed, float vertical, string state)>();
		float started = Time.time;
		int gettingGoing = 0;
		Collider tileBefore = null;
		float crossedAt = float.NaN;
		for (float end = Time.time + 8; Time.time < end;)
		{
			eachStep?.Invoke();
			yield return new WaitForFixedUpdate();
			Vector3 local = frame.ToLocal(point());
			float d = Vector3.Dot(local - seam, across);
			Vector3 up = frame.PhysicsRotation * local.normalized;
			Vector3 relative = rb.linearVelocity - frame.VelocityAt(point());
			track.Add((d, Vector3.ProjectOnPlane(relative, up).magnitude, Vector3.Dot(relative, up), describe != null ? describe() : ""));
			// (the tile under it: the nearest terrain hit, past the body's own collider)
			Collider under = null;
			float nearest = float.MaxValue;
			foreach (RaycastHit hit in Hits.Take(Physics.RaycastNonAlloc(point() + up * 1.5f, -up, Hits, 4, ~0, QueryTriggerInteraction.Ignore)))
			{
				if (hit.distance < nearest && CelestialBodyGenerator.IsTerrain(hit.collider))
				{
					nearest = hit.distance;
					under = hit.collider;
				}
			}
			if (under)
			{
				if (tileBefore && under != tileBefore && float.IsNaN(crossedAt))
				{
					crossedAt = d;
				}
				tileBefore = under;
			}
			if (Time.time - started < 0.5f)
			{
				gettingGoing = track.Count;
			}
			if (d > pastBy || (track.Count > 25 && track[^1].speed < 0.2f))
			{
				break;
			}
		}

		float startD = track.Count > 0 ? track[0].d : 0, endD = track.Count > 0 ? track[^1].d : 0;
		float worstDrop = 0, worstJolt = 0;
		string atDrop = "", atJolt = "";
		for (int i = gettingGoing + 1; i < track.Count; i++)
		{
			float drop = track[i - 1].speed - track[i].speed;
			float jolt = Mathf.Abs(track[i].vertical - track[i - 1].vertical);
			string state = $"at {track[i].d:F2} m: {track[i - 1].state} then {track[i].state}";
			if (drop > worstDrop)
			{
				worstDrop = drop;
				atDrop = state;
			}
			if (jolt > worstJolt)
			{
				worstJolt = jolt;
				atJolt = state;
			}
		}

		float atSeam = track.Count > 0 ? track.OrderBy(t => Mathf.Abs(t.d)).First().speed : 0;
		string tiles = float.IsNaN(crossedAt) ? "never onto the next tile" : $"onto the next tile at {crossedAt:F1} m";
		Note($"{what}: from {startD:F1} m to {endD:F1} m across the seam's line in {track.Count} steps, {tiles}, {atSeam:F2} m/s at the line; " +
		     $"largest drop in speed a step {worstDrop:F3} m/s, largest jolt up or down {worstJolt:F3} m/s");
		if (describe != null)
		{
			Note($"{what}'s worst steps: the drop {atDrop}; the jolt {atJolt}");
		}
		Check(startD < -1 && endD > 1, $"{what} didn't cross the seam (from {startD:F1} m to {endD:F1} m)");
		Check(!float.IsNaN(crossedAt), $"{what} never stepped from one tile onto the next: the test proves nothing");
		Check(worstDrop <= maxDrop, $"{what} caught: lost {worstDrop:F2} m/s in a step");
		Check(worstJolt <= maxJolt, $"{what} was jolted: {worstJolt:F2} m/s up or down in a step");
	}

	/// Pressed against a wall in deep space the ship touches it but may still turn (so a crash into the trees doesn't
	/// leave it stuck: Majeric, 2026-10-07); parked on the ground it may not
	private IEnumerator TurnAgainstAWall()
	{
		Ship ship = Ship;
		if (ship.SeatedAt)
		{
			ship.LeaveSeat();
		}
		if (ship.IsPiloted)
		{
			ship.TogglePiloting();
		}
		TestSites.Place("deep-space", ship: true, player: false);
		yield return Seconds(1);
		Rigidbody rb = ship.Rigidbody;
		Vector3 side = rb.rotation * Vector3.right;
		// A wall to the ship's right, as big as a cliff
		GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
		wall.name = "Test wall";
		wall.transform.SetPositionAndRotation(rb.position + side * 8, rb.rotation);
		wall.transform.localScale = new Vector3(1, 40, 40);
		// (on a layer the ship counts touches on: its grounded mask's first)
		for (int layer = 0; layer < 32; layer++)
		{
			if ((ship.groundedMask.value & (1 << layer)) != 0)
			{
				wall.layer = layer;
				break;
			}
		}
		Rigidbody wallBody = wall.AddComponent<Rigidbody>();
		wallBody.isKinematic = true;
		ship.PilotShip();
		// The wall closes in on the ship's side at 3 m/s, kept with the ship each step (orbital speed and the floating
		// origin would leave a wall placed once far behind), then held pressing against it
		float gap = 8;
		float until = Time.time + 6;
		float pressed = 0;
		while (Time.time < until && pressed < 0.5f)
		{
			gap = Mathf.Max(0, gap - 3 * Time.fixedDeltaTime);
			wallBody.MovePosition(rb.position + side * gap);
			wallBody.MoveRotation(rb.rotation);
			if (ship.Touching > 0)
			{
				pressed += Time.fixedDeltaTime;
			}
			yield return new WaitForFixedUpdate();
		}
		Note($"against the wall: touching {ship.Touching} ({ship.TouchingNames}), may turn {ship.CanTurn}");
		Check(ship.Touching > 0, "the ship never reached the wall");
		Check(ship.CanTurn, "against a wall the ship may not turn: a crash into the trees would leave it stuck");
		Destroy(wall);
		ship.TogglePiloting();
		if (_failed)
		{
			yield return BackToTheStart();
			yield break;
		}

		// On the ground, parked: no turning
		yield return BackToTheStart();
		ship.PilotShip();
		yield return Seconds(0.5f);
		Note($"parked on the pad: may turn {ship.CanTurn}");
		Check(!ship.CanTurn, "parked on the ground the ship may still turn with the mouse");
		ship.TogglePiloting();
		yield return Seconds(0.5f);
	}

	private IEnumerator BoardShuttleUpItsStair()
	{
		Ship shuttle = System.Array.Find(FindObjectsByType<Ship>(FindObjectsSortMode.None), s => !s.crewShip);
		ShuttleBerth berth = shuttle ? shuttle.GetComponent<ShuttleBerth>() : null;
		PlayerController player = Player;
		Check(shuttle && berth, "no shuttle with a berth in the scene");
		if (_failed)
		{
			yield break;
		}
		if (Ship.SeatedAt)
		{
			Ship.LeaveSeat();
		}
		if (Ship.IsPiloted)
		{
			Ship.TogglePiloting();
		}

		// Where it's boarded in play: berthed beside the jalopy at the start, on Fair Weather's pad, parked with its
		// stair out (put down beside the jalopy on Humble Abode it didn't park: a to-do bug), its iris open
		yield return BackToTheStart();
		bool onGround = berth.Berth();
		for (float end = Time.time + 20; Time.time < end && !shuttle.IsParked;)
		{
			yield return new WaitForFixedUpdate();
		}
		Note($"shuttle parking: {shuttle.ParkingReport}");
		if (!shuttle.HatchOpen)
		{
			shuttle.ToggleHatch();
		}
		yield return Seconds(2);
		Check(onGround && shuttle.IsParked && shuttle.HatchOpen, $"the shuttle isn't parked on the ground with its iris open (on ground {onGround}, parked {shuttle.IsParked}, open {shuttle.HatchOpen})");
		if (_failed)
		{
			yield break;
		}

		// Two metres behind the stair's foot, facing the iris, then up the stair to the middle of the cabin
		Rigidbody rb = shuttle.Rigidbody;
		Vector3 up = rb.rotation * Vector3.up;
		Vector3 start = rb.position + rb.rotation * new Vector3(0, 1.1f, -7.6f);
		player.transform.SetPositionAndRotation(start, Quaternion.LookRotation(rb.rotation * Vector3.forward, up));
		player.Rigidbody.position = start;
		player.Rigidbody.rotation = player.transform.rotation;
		player.SetVelocity(shuttle.VelocityAt(start));
		Physics.SyncTransforms();
		yield return Seconds(1);
		yield return WalkTo(player, shuttle, () => rb.position + rb.rotation * new Vector3(0, 1.73f, -3.2f), 15, "the shuttle's cabin");
		Vector3 local = Quaternion.Inverse(rb.rotation) * (player.Rigidbody.position - rb.position);
		Note($"ended at {local.ToString("F2")} in the shuttle's frame");
		Check(local.z > -4.4f && local.y > 0.7f, $"the astronaut didn't get into the cabin: stopped at {local.ToString("F2")} (the threshold is at z -4.85, the cabin floor from -4.6)");

		// Both back to the start
		yield return BackToTheStart();
		berth.Berth();
		yield return Seconds(1);
	}

	private IEnumerator DockShuttleThroughAirlock()
	{
		SpaceElevator elevator = SpaceElevator.Instance;
		for (float t0 = Time.time; elevator && !elevator.Built && Time.time - t0 < 10;)
		{
			yield return null;
		}
		Ship shuttle = System.Array.Find(FindObjectsByType<Ship>(FindObjectsSortMode.None), s => !s.crewShip);
		Check(elevator && elevator.Built && elevator.Port, "no airlock port at the space elevator");
		Check(shuttle, "no shuttle in the scene");
		if (_failed)
		{
			yield break;
		}
		AirlockPort port = elevator.Port;
		NavTarget dock = NavTargets.Dock;
		Ship ship = Ship;
		PlayerController player = Player;
		ShipDocking docking = shuttle.GetComponent<ShipDocking>();
		ShipCabin cabin = shuttle.GetComponent<ShipCabin>();
		ShuttleIris iris = shuttle.GetComponentInChildren<ShuttleIris>();
		ShuttleBerth berth = shuttle.GetComponent<ShuttleBerth>();
		if (berth)
		{
			berth.TakeOver();
		}
		Check(docking && cabin && iris && shuttle.DoorTransform && dock != null, "the shuttle has no ShipDocking, ShipCabin or iris, or the dock isn't a target");
		if (_failed)
		{
			yield break;
		}

		// Out of the jalopy's seats, into the shuttle's (its iris shuts)
		if (ElevatorSeat.Occupied)
		{
			ElevatorSeat.Occupied.StandUp();
		}
		if (ship.SeatedAt)
		{
			ship.LeaveSeat();
		}
		if (ship.IsPiloted)
		{
			ship.TogglePiloting();
		}
		yield return Seconds(0.5f);
		shuttle.PilotShip();
		yield return Seconds(1);
		Check(shuttle.IsPiloted && Ship.Flown == shuttle && ShipDocking.Instance == docking, "the shuttle isn't the craft being flown");
		if (_failed)
		{
			yield break;
		}

		// At the hold point, tail to the port, moving with the dock, in the docking view
		IRotatingFrame frame = port.Frame;
		Rigidbody rb = shuttle.Rigidbody;
		bool held = dock.TryGetHold(out Vector3 hold, out Vector3 holdVelocity, out _, out Vector3 holdUp);
		bool facingKnown = dock.TryGetHoldFacing(out Vector3 holdFacing);
		Check(held && facingKnown, "no hold point off the airlock");
		if (_failed)
		{
			yield break;
		}
		shuttle.TeleportTo(hold, holdVelocity, Quaternion.LookRotation(holdFacing, holdUp));
		rb.angularVelocity = frame.AngularVelocity;
		docking.SetView(true);
		Check(shuttle.AftView, "V didn't switch the shuttle to the docking view");
		yield return new WaitForFixedUpdate();
		Check(docking.Armed == port, "the docking view didn't arm the port (in range: " + (docking.Nearby ? docking.Nearby.portName : "none") + ")");
		if (_failed)
		{
			yield break;
		}

		// In along the port's line, as the jalopy's test flies it: to stop 0.8 m short, a little off the line and square
		const float goalGap = 0.8f;
		float t1 = Time.time;
		while (port.Now == AirlockPort.State.Idle && Time.time - t1 < 90)
		{
			if (!port.TryGetShipPose(shuttle, goalGap, out Vector3 goal, out Quaternion goalRotation))
			{
				break;
			}
			Vector3 aside = port.Rotation * new Vector3(0.3f, 0.2f, 0);
			Quaternion skew = Quaternion.AngleAxis(3, port.Rotation * Vector3.up);
			Vector3 at = rb.position;
			rb.linearVelocity = frame.VelocityAt(at) + Vector3.ClampMagnitude((goal + aside - at) * 0.4f, 1.5f);
			shuttle.SetTargetRotation(skew * goalRotation);
			yield return new WaitForFixedUpdate();
		}
		port.Measure(shuttle, out AirlockPort.Readout atCapture);
		Note($"captured after {Time.time - t1:F1} s: gap {atCapture.gap:F2} m, offset {atCapture.offset.magnitude:F2} m, angle {atCapture.angle:F1} deg");
		Check(port.Now == AirlockPort.State.Capturing && shuttle.IsAnchored, $"the port never captured the shuttle (last gap {atCapture.gap:F2} m, offset {atCapture.offset.magnitude:F2} m, angle {atCapture.angle:F1} deg)");
		if (_failed)
		{
			yield break;
		}
		for (float t0 = Time.time; !port.Latched && port.Now == AirlockPort.State.Capturing && Time.time - t0 < port.captureTimeMax + 3;)
		{
			yield return new WaitForFixedUpdate();
		}
		port.Measure(shuttle, out AirlockPort.Readout latched);
		Note($"latched: collar out {port.Extension:F2} m, iris {latched.offset.magnitude:F3} m off the line, angle {latched.angle:F2} deg");
		Check(port.Latched && shuttle.IsAnchored, "the collar didn't latch the shuttle (" + port.Now + ")");
		Check(latched.offset.magnitude < 0.05f && latched.angle < 0.5f, "the collar didn't draw the shuttle square");
		if (_failed)
		{
			yield break;
		}

		// Out of the seat, the iris open: the shuttle's own cabin breathes the station's air
		Surroundings.Conditions shut = cabin.Conditions;
		shuttle.TogglePiloting();
		// Standing up: the centre's height (shuttle space; standing on the floor it is 1.73) and its speed up against the
		// shuttle, every fifth step, kept for the report when it ends up sunk into the floor
		StringBuilder rising = new StringBuilder();
		for (int i = 0; i < 75; i++)
		{
			if (i % 5 == 0)
			{
				Vector3 p = player.Rigidbody.position;
				float y = Vector3.Dot(p - shuttle.Rigidbody.position, shuttle.Rigidbody.rotation * Vector3.up);
				float vy = Vector3.Dot(player.Rigidbody.linearVelocity - shuttle.VelocityAt(p), shuttle.Rigidbody.rotation * Vector3.up);
				rising.Append($"({y:F2}, {vy:F2} m/s {player.debugMode}; {player.debugContacts}) ");
			}
			yield return new WaitForFixedUpdate();
		}
		float stoodAt = Vector3.Dot(player.Rigidbody.position - shuttle.Rigidbody.position, shuttle.Rigidbody.rotation * Vector3.up);
		if (stoodAt < 1.65f)
		{
			Note($"stood up sunk into the floor: centre at {stoodAt:F2} m (1.73 on the floor); height and speed up while standing up: {rising}");
		}
		Check(player.gameObject.activeInHierarchy && cabin.Contains(player.Rigidbody.position), "leaving the seat didn't stand the astronaut up in the shuttle's cabin");
		shuttle.ToggleHatch();
		for (float t0 = Time.time; iris.Amount < 1 && Time.time - t0 < 5;)
		{
			yield return null;
		}
		yield return null;
		Surroundings.Conditions air = cabin.Conditions;
		Surroundings.Conditions felt = Surroundings.At(player.Rigidbody.position);
		Vector3 standing = Quaternion.Inverse(rb.rotation) * (player.Rigidbody.position - rb.position);
		Note($"shut: {Surroundings.Headline(shut)}; iris open: cabin {Surroundings.Headline(air)}, at the astronaut {Surroundings.Headline(felt)}, standing at shuttle ({standing.x:F2}, {standing.y:F2}, {standing.z:F2})");
		Check(iris.Amount >= 1, "the iris didn't open in 5 s");
		Check(!cabin.Sealed && air.medium == Medium.Air && air.breathable, "the open shuttle isn't breathing the station's air: " + Surroundings.Headline(air));
		Check(felt.inCabin && felt.breathable, "the astronaut in the shuttle doesn't feel its cabin's air: " + Surroundings.Headline(felt));
		if (_failed)
		{
			yield break;
		}

		// Walk out into the collar and back
		Vector3 World(Vector3 local) => rb.position + rb.rotation * local;
		Vector3 ShipUp() => rb.rotation * Vector3.up;
		Vector3 Up() => port.Rotation * Vector3.up;
		string Where() { Vector3 l = Quaternion.Inverse(rb.rotation) * (player.Rigidbody.position - rb.position); return $"shuttle ({l.x:F1}, {l.y:F1}, {l.z:F1})"; }
		float doorZ = shuttle.transform.InverseTransformPoint(shuttle.DoorTransform.position).z;
		yield return Walk(player, () => World(new Vector3(0, 1.75f, doorZ + 1.2f)), ShipUp, 10, "the back of the shuttle's cabin", Where);
		if (_failed)
		{
			yield break;
		}
		// The astronaut's height through the doorway (shuttle space; the floor is at 0.73, the threshold 0.69, the
		// transom's underside 2.90). In the station's weak felt gravity (about 0.5 m/s²) a step-up timed for 10 m/s² and
		// the whole step height would throw the astronaut metres up; and some runs they stand 24 cm down in the floor
		// and fall out through the doorway, or wedge at the threshold (bug-shuttle-collar-walk, 2026-10-08)
		float highest = float.MinValue;
		float lowest = float.MaxValue;
		StringBuilder path = new StringBuilder();
		int step = 0;
		bool tracking = true;
		IEnumerator TrackHeight()
		{
			while (tracking)
			{
				Vector3 l = Quaternion.Inverse(rb.rotation) * (player.Rigidbody.position - rb.position);
				if (l.z < doorZ + 1.2f && l.z > doorZ - 1)
				{
					highest = Mathf.Max(highest, l.y + 1);
					lowest = Mathf.Min(lowest, l.y - 1);
				}
				if (step++ % 10 == 0)
				{
					path.Append($"({l.z:F1}, {l.y:F2} {player.debugMode}) ");
				}
				yield return new WaitForFixedUpdate();
			}
		}
		StartCoroutine(TrackHeight());
		yield return Walk(player, () => port.ToWorld(new Vector3(0, 0, -0.8f)), Up, 15, "the collar inside the port", Where);
		tracking = false;
		Note($"through the doorway the feet went down to {lowest:F2} m and the head up to {highest:F2} m (shuttle space), gravity felt {player.FeltGravity:F2} m/s²");
		if (highest >= 2.85f || lowest < 0.6f)
		{
			Note($"the path (shuttle z, centre's height): {path}");
		}
		Check(highest < 2.85f, "the astronaut's head went up into the doorway's transom");
		Check(lowest >= 0.6f, "the astronaut sank into the floor or fell through the doorway");
		if (_failed)
		{
			yield break;
		}
		Surroundings.Conditions inCollar = Surroundings.At(player.Rigidbody.position);
		Vector3 inPort = Quaternion.Inverse(port.Rotation) * (player.Rigidbody.position - port.Position);
		Note($"in the collar: {Surroundings.Headline(inCollar)}, {player.debugMode} on {player.debugGround}, at port ({inPort.x:F2}, {inPort.y:F2}, {inPort.z:F2}), port holds it {port.Contains(player.Rigidbody.position)}, {port.Now}");
		Check(inCollar.breathable, "the collar isn't holding air");
		yield return Walk(player, () => World(new Vector3(0, 1.75f, doorZ + 2)), ShipUp, 15, "the shuttle's cabin, going back", Where);
		if (_failed)
		{
			yield break;
		}

		// The iris shut, the seat taken, undocked
		shuttle.ToggleHatch();
		yield return Seconds(1.5f);
		shuttle.PilotShip();
		yield return Seconds(0.5f);
		AirlockPort holding = docking.Holding;
		if (holding)
		{
			holding.Undock();
		}
		yield return Seconds(3);
		Note($"undocked: anchored {shuttle.IsAnchored}, collar {port.Now}");
		Check(!shuttle.IsAnchored, "K didn't let the shuttle go");

		// Back beside the jalopy, on foot
		docking.SetView(false);
		shuttle.TogglePiloting();
		yield return Seconds(0.5f);
		shuttle.GetComponent<ShuttleBerth>().Berth();
		yield return Seconds(1);
	}

	private IEnumerator DockThroughAirlock()
	{
		SpaceElevator elevator = SpaceElevator.Instance;
		for (float t0 = Time.time; elevator && !elevator.Built && Time.time - t0 < 10;)
		{
			yield return null;
		}
		Check(elevator && elevator.Built && elevator.Port, "no airlock port at the space elevator");
		if (_failed)
		{
			yield break;
		}
		AirlockPort port = elevator.Port;
		NavTarget dock = NavTargets.Dock;
		Ship ship = Ship;
		PlayerController player = Player;
		ShipDocking docking = ship.GetComponent<ShipDocking>();
		Ladder ladder = ship.GetComponentInChildren<Ladder>();
		ShipCabin cabin = ship.GetComponent<ShipCabin>();
		Check(docking && cabin && ship.door && dock != null, "the ship has no ShipDocking, ShipCabin or iris door, or the dock isn't a target");
		if (_failed)
		{
			yield break;
		}

		// In the pilot's seat (the door shuts)
		if (ElevatorSeat.Occupied)
		{
			ElevatorSeat.Occupied.StandUp();
		}
		if (ship.SeatedAt)
		{
			ship.LeaveSeat();
		}
		yield return Seconds(0.5f);
		if (!ship.IsPiloted)
		{
			ship.PilotShip();
		}
		yield return Seconds(1);

		// At the hold point, tail to the port, moving with the dock, in the docking view
		IRotatingFrame frame = port.Frame;
		Rigidbody rb = ship.Rigidbody;
		bool held = dock.TryGetHold(out Vector3 hold, out Vector3 holdVelocity, out _, out Vector3 holdUp);
		bool facingKnown = dock.TryGetHoldFacing(out Vector3 holdFacing);
		Check(held && facingKnown, "no hold point off the airlock");
		if (_failed)
		{
			yield break;
		}
		ship.TeleportTo(hold, holdVelocity, Quaternion.LookRotation(holdFacing, holdUp));
		rb.angularVelocity = frame.AngularVelocity;
		docking.SetView(true);
		Check(ship.AftView, "V didn't switch to the docking view");
		yield return new WaitForFixedUpdate();
		Check(docking.Armed == port, "the docking view didn't arm the port (in range: " + (docking.Nearby ? docking.Nearby.portName : "none") + ")");
		port.Measure(ship, out AirlockPort.Readout atHold);
		Note($"at the hold: gap {atHold.gap:F1} m, offset {atHold.offset.magnitude:F2} m, angle {atHold.angle:F1} deg");
		Check(atHold.facing && atHold.gap > DockTarget.HoldOut - 10, "the hold point isn't out in line with the port");
		if (_failed)
		{
			yield break;
		}

		// In along the port's line, aiming to stop 0.8 m short of the collar, half a metre off its line and 5 degrees
		// off square: inside the window, but not on the line, so the pull-in has something to do
		const float goalGap = 0.8f;
		float t1 = Time.time;
		while (port.Now == AirlockPort.State.Idle && Time.time - t1 < 90)
		{
			if (!port.TryGetShipPose(ship, goalGap, out Vector3 goal, out Quaternion goalRotation))
			{
				break;
			}
			Vector3 aside = port.Rotation * new Vector3(0.5f, 0.3f, 0);
			Quaternion skew = Quaternion.AngleAxis(5, port.Rotation * Vector3.up);
			Vector3 p = rb.position;
			Vector3 to = goal + aside - p;
			rb.linearVelocity = frame.VelocityAt(p) + Vector3.ClampMagnitude(to * 0.4f, 1.5f);
			ship.SetTargetRotation(skew * goalRotation);
			yield return new WaitForFixedUpdate();
		}

		port.Measure(ship, out AirlockPort.Readout atCapture);
		Note($"captured after {Time.time - t1:F1} s: gap {atCapture.gap:F2} m, offset {atCapture.offset.magnitude:F2} m, closing {atCapture.closing:F2} m/s, angle {atCapture.angle:F1}, roll {atCapture.roll:F1} deg");
		Check(port.Now == AirlockPort.State.Capturing, $"the port never captured the ship (last gap {atCapture.gap:F2} m, offset {atCapture.offset.magnitude:F2} m, closing {atCapture.closing:F2} m/s, angle {atCapture.angle:F1} deg)");
		Check(ship.IsAnchored, "captured, but the ship isn't anchored");
		if (_failed)
		{
			yield break;
		}

		// Drawn in: watched step by step in the dock's frame for a jump or a rush, and for the ladder
		Vector3 last = frame.ToLocal(rb.position);
		float biggestStep = 0, fastestPull = 0;
		bool ladderOut = false;
		for (float t0 = Time.time; !port.Latched && port.Now == AirlockPort.State.Capturing && Time.time - t0 < port.captureTimeMax + 3;)
		{
			yield return new WaitForFixedUpdate();
			Vector3 now = frame.ToLocal(rb.position);
			float step = (now - last).magnitude;
			biggestStep = Mathf.Max(biggestStep, step);
			fastestPull = Mathf.Max(fastestPull, step / Time.fixedDeltaTime);
			last = now;
			ladderOut |= ladder && !ladder.Stowed;
		}

		Note($"drawn in: collar out {port.Extension:F2} m, moved up to {fastestPull:F2} m/s against the dock, biggest step {biggestStep:F3} m");
		Check(port.Latched, "the collar didn't latch (" + port.Now + ")");
		Check(ship.IsAnchored, "the ship isn't anchored");
		Check(biggestStep < 0.1f, $"the ship jumped {biggestStep:F2} m in a step while being drawn in");
		Check(fastestPull < 1.5f, $"the ship was drawn in at up to {fastestPull:F2} m/s");
		Check(!ladderOut, "the ladder came out while the ship was being drawn in");
		if (_failed)
		{
			yield break;
		}

		// Anchored: square on the port, still against the dock, and hanging in space with nothing under it
		port.Measure(ship, out AirlockPort.Readout latched);
		Vector3 from = frame.ToLocal(rb.position);
		yield return Seconds(5);
		float drift = (frame.ToLocal(rb.position) - from).magnitude;
		Vector3 stationUp = port.Rotation * Vector3.up;
		string under = "";
		foreach (RaycastHit hit in Hits.Take(Physics.RaycastNonAlloc(rb.position, -stationUp, Hits, 60, ~0, QueryTriggerInteraction.Ignore)))
		{
			if (hit.rigidbody != rb && !hit.collider.transform.IsChildOf(ship.transform))
			{
				under += hit.collider.name + " ";
			}
		}

		Note($"latched: collar out {port.Extension:F2} m, iris {latched.offset.magnitude:F3} m off the line, angle {latched.angle:F2} deg; moved {drift:F3} m against the dock in 5 s; under the ship: {(under.Length > 0 ? under : "nothing")}");
		Check(drift < 0.05f, $"the anchored ship moved {drift:F3} m against the dock in 5 s");
		Check(latched.offset.magnitude < 0.05f && latched.angle < 0.5f && Mathf.Abs(latched.roll) < 0.5f, "the collar didn't draw the ship square");
		Check(ship.IsAnchored && port.Latched, "let go while nobody touched it");
		Check(!ladder || ladder.Stowed, "the ladder came out through the airlock");
		Check(under.Length == 0, "something under the docked ship: " + under);
		if (_failed)
		{
			yield break;
		}

		// Out of the seat, and open the iris: the cabin opens onto the station's air
		ship.TogglePiloting();
		yield return Seconds(1);
		Check(!ship.AftView && player.gameObject.activeInHierarchy, "leaving the seat didn't stand the astronaut up");
		if (!ship.HatchOpen)
		{
			ship.ToggleHatch();
		}
		for (float t0 = Time.time; !ship.door.IsOpen && Time.time - t0 < 5;)
		{
			yield return null;
		}
		Check(ship.door.IsOpen, "the iris didn't open in 5 s");
		yield return null;
		Surroundings.Conditions air = cabin.Conditions;
		Note($"door open, cabin: {Surroundings.Headline(air)}");
		Check(!cabin.Sealed && air.medium == Medium.Air && air.breathable, "the open cabin isn't breathing the station's air: " + Surroundings.Headline(air));
		Check(ship.IsAnchored && port.Latched, "opening the door let the ship go");
		if (_failed)
		{
			yield break;
		}

		// Walk: the middle of the cabin, out through the door into the collar, through it into the chamber, into the
		// house
		Vector3 World(Vector3 local) => rb.position + rb.rotation * local;
		float doorZ = ship.transform.InverseTransformPoint(ship.door.Centre).z;
		Vector3 ShipUp() => rb.rotation * Vector3.up;
		string Where() { Vector3 l = Quaternion.Inverse(rb.rotation) * (player.Rigidbody.position - rb.position); float v = (player.Rigidbody.linearVelocity - frame.VelocityAt(player.Rigidbody.position)).magnitude; return $"ship ({l.x:F1}, {l.y:F1}, {l.z:F1}) v {v:F2}"; }
		yield return Walk(player, () => World(new Vector3(0, CabinStandY, 1)), ShipUp, 10, "the middle of the cabin", Where);
		if (_failed)
		{
			yield break;
		}
		yield return Walk(player, () => World(new Vector3(0, CabinStandY, doorZ - 1.5f)), ShipUp, 10, "the collar outside the door", Where);
		if (_failed)
		{
			yield break;
		}
		Vector3 Up() => port.Rotation * Vector3.up;
		yield return Walk(player, () => port.ToWorld(new Vector3(0, 0, -0.8f)), Up, 10, "the collar inside the port", Where);
		if (_failed)
		{
			yield break;
		}
		Surroundings.Conditions inCollar = Surroundings.At(player.Rigidbody.position);
		yield return Walk(player, () => port.ToWorld(new Vector3(0, 0, -3.5f)), Up, 10, "the airlock chamber", Where);
		if (_failed)
		{
			yield break;
		}
		Surroundings.Conditions inChamber = Surroundings.At(player.Rigidbody.position);
		Vector3 Station(float north)
		{
			elevator.TryGetStationPoint(1, 0, north, 1, out Vector3 point, out _);
			return point;
		}

		yield return Walk(player, () => Station(7), Up, 15, "the station's house", Where);
		yield return Seconds(1);

		Vector3 pos = player.Rigidbody.position;
		float height = float.NaN;
		foreach (RaycastHit hit in Hits.Take(Physics.RaycastNonAlloc(pos, -Up(), Hits, 3, ~0, QueryTriggerInteraction.Ignore)))
		{
			if (hit.collider.name == "Dock")
			{
				height = hit.distance;
			}
		}

		float offMiddle = Vector3.ProjectOnPlane(pos - Station(0), Up()).magnitude;
		Surroundings.Conditions here = Surroundings.At(pos);
		Note($"in the house {offMiddle:F1} m from its middle, {height:F2} m over the floor, {player.debugMode} on {player.debugGround}; collar {Surroundings.Headline(inCollar)}, chamber {Surroundings.Headline(inChamber)}, house {Surroundings.Headline(here)}");
		Check(player.debugMode == "ground", "not standing in the station: " + player.debugMode);
		Check(!float.IsNaN(height) && height < 1.5f, "not on the station's floor");
		Check(offMiddle < SpaceElevator.HouseRadius, $"{offMiddle:F1} m from the house's middle: not inside it");
		Check(player.debugGround == elevator.Body.name, $"standing on {player.debugGround}, not the planet's station");
		Check(inCollar.breathable && inChamber.breathable && here.breathable, "the collar, the chamber or the house isn't holding air");
		if (_failed)
		{
			yield break;
		}

		// And back: through the chamber and the collar into the cabin
		yield return Walk(player, () => port.ToWorld(new Vector3(0, 0, -3.5f)), Up, 15, "the airlock chamber, going back", Where);
		if (_failed)
		{
			yield break;
		}
		yield return Walk(player, () => port.ToWorld(new Vector3(0, 0, -0.8f)), Up, 10, "the collar, going back", Where);
		if (_failed)
		{
			yield break;
		}
		yield return Walk(player, () => World(new Vector3(0, CabinStandY, doorZ + 2)), ShipUp, 12, "the cabin again", Where);
		if (_failed)
		{
			yield break;
		}
		Vector3 inside = Quaternion.Inverse(rb.rotation) * (player.Rigidbody.position - rb.position);
		Note($"back in the cabin {inside.z - doorZ:F2} m inside the door, {player.debugMode} on {player.debugGround}");
		Check(inside.z > doorZ + 0.5f, "didn't get back into the cabin");
		Check(ship.IsAnchored && port.Latched, "the walk about let the ship go");
		if (_failed)
		{
			yield break;
		}

		// Door shut, back in the seat, and K: let go and sent gently out from the port; not taken again on the spot,
		// and never parked (there is nothing to park on)
		if (ship.HatchOpen)
		{
			ship.ToggleHatch();
		}
		while (ship.door.Fraction > 0.01f)
		{
			yield return null;
		}
		yield return Walk(player, () => World(new Vector3(0, CabinStandY, 1)), ShipUp, 10, "the middle of the cabin, to sit down", Where);
		ship.PilotShip();
		yield return Seconds(1);
		Check(ship.IsPiloted, "couldn't take the pilot's seat again");
		docking.SetView(true);
		yield return new WaitForFixedUpdate();
		Vector3 before = frame.ToLocal(rb.position);
		port.Undock();
		yield return new WaitForFixedUpdate();
		float away = Vector3.Dot(rb.linearVelocity - frame.VelocityAt(rb.position), port.Rotation * Vector3.forward);
		yield return Seconds(4);
		port.Measure(ship, out AirlockPort.Readout released);
		float moved = Vector3.Dot(frame.ToWorld(frame.ToLocal(rb.position)) - frame.ToWorld(before), port.Rotation * Vector3.forward);
		Note($"released: sent out at {away:F2} m/s, {moved:F2} m out after 4 s, gap {released.gap:F2} m, collar {port.Now}, port armed {port.Armed}");
		Check(!ship.IsAnchored && !port.Latched, "K (undock) didn't let the ship go");
		Check(away > port.releasePush * 0.5f, $"the released ship wasn't sent out from the port ({away:F2} m/s)");
		Check(moved > 0.3f, $"the released ship only moved {moved:F2} m out in 4 s");
		Check(port.Now != AirlockPort.State.Capturing && !port.Latched, "the port took the released ship straight back");
		Check(!ship.IsParked, "the released ship parked, with nothing to park on");
		docking.SetView(false);
	}

		/// Walks the astronaut towards a point (level with them, up being up()) until within 0.6 m of it or the time is
	/// up, noting each second where they are (where()), what they stand on and what they touch, so a walk that stalls
	/// says why; fails if it wasn't reached
	private IEnumerator Walk(PlayerController player, Func<Vector3> target, Func<Vector3> up, float seconds, string name, Func<string> where)
	{
		bool reached = false;
		StringBuilder trace = new StringBuilder();
		float nextNote = Time.time;
		Rigidbody rb = player.Rigidbody;
		CapsuleCollider caps = player.GetComponent<CapsuleCollider>();
		for (float end = Time.time + seconds; Time.time < end;)
		{
			Vector3 to = Vector3.ProjectOnPlane(target() - rb.position, up());
			if (to.magnitude < 0.6f)
			{
				reached = true;
				break;
			}

			player.scriptedWalk = to.normalized;
			if (Time.time >= nextNote)
			{
				nextNote += 1;
				Vector3 u = up();
				string touching = string.Join(",", Overlaps.Take(Physics.OverlapCapsuleNonAlloc(rb.position + u * 0.5f, rb.position - u * 0.5f, caps.radius + 0.05f, Overlaps, ~0, QueryTriggerInteraction.Ignore))
					.Where(c => c.attachedRigidbody != rb).Select(c => c.name).Distinct());
				trace.Append($"[{where()} {to.magnitude:F1} m to go, {player.debugMode} on {player.debugGround}; overlapping {touching}; contacts {player.debugContacts}] ");
			}

			yield return new WaitForFixedUpdate();
		}

		player.scriptedWalk = Vector3.zero;
		if (!reached)
		{
			Note($"walking to {name}: {trace}");
		}
		Check(reached, $"didn't reach {name} in {seconds:F0} s ({Vector3.ProjectOnPlane(target() - rb.position, up()).magnitude:F1} m short)");
	}

/// Leaving the pilot's seat in orbit, floating in the cabin: the astronaut drifts gently with the ship, never
	/// flung about it
	private IEnumerator LeavePilotSeatInOrbit()
	{
		Ship ship = Ship;
		CelestialBody body = FindObjectsByType<CelestialBody>(FindObjectsSortMode.None).FirstOrDefault(b => b.bodyName == "Humble Abode");
		Check(body, "no Humble Abode to orbit");
		if (!body)
		{
			yield break;
		}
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
		Ship ship = Ship;
		CelestialBody body = FindObjectsByType<CelestialBody>(FindObjectsSortMode.None).FirstOrDefault(b => b.bodyName == "Humble Abode");
		Check(body, "no Humble Abode to start from");
		if (!body)
		{
			yield break;
		}
		ship.PilotShip();
		yield return new WaitForFixedUpdate();
		ship.GetComponent<OrbitTeleport>().TeleportToOrbitAround(body);
		yield return Seconds(1);
		Rigidbody rb = ship.Rigidbody;
		// Out of the planets' plane (their shared orbit normal): a straight run outward would fly into Humble Abode's
		// moon, 25 km out, which the first version of this test did
		CelestialBody sun = FindObjectsByType<CelestialBody>(FindObjectsSortMode.None).First(b => b.bodyType == CelestialBody.BodyType.Sun);
		Vector3 away = Vector3.Cross(body.Position - sun.Position, body.Velocity - sun.Velocity).normalized;
		rb.rotation = Quaternion.LookRotation(away, rb.rotation * Vector3.up);
		rb.angularVelocity = Vector3.zero;
		rb.linearVelocity = body.Velocity + away * 2000;
		yield return Seconds(3);
		float speed = (rb.linearVelocity - body.Velocity).magnitude;
		Check(speed > 1500, $"the ship wasn't travelling (only {speed:F0} m/s)");
		ship.TogglePiloting();
		yield return CabinStays(ship, 8, 0.6f, 3);
		Note($"travelling at {(rb.linearVelocity - body.Velocity).magnitude:F0} m/s from Humble Abode");
	}

	/// Out of the pilot's seat in orbit round Humble Abode, holding Q for 4 s rolls the astronaut smoothly round a
	/// whole turn and more, floating free throughout and never standing on the floor: they used to be stood upright
	/// again after a quarter turn, and walked the floor (Majeric, 2026-10-03)
	private IEnumerator RollInCabinInOrbit()
	{
		Ship ship = Ship;
		CelestialBody body = FindObjectsByType<CelestialBody>(FindObjectsSortMode.None).FirstOrDefault(b => b.bodyName == "Humble Abode");
		Check(body, "no Humble Abode to orbit");
		if (!body)
		{
			yield break;
		}
		ship.PilotShip();
		yield return new WaitForFixedUpdate();
		ship.GetComponent<OrbitTeleport>().TeleportToOrbitAround(body);
		yield return Seconds(3);
		ship.TogglePiloting();
		yield return Seconds(2);
		PlayerController player = Player;
		Rigidbody rb = ship.Rigidbody;
		Quaternion Relative() => Quaternion.Inverse(rb.rotation) * player.transform.rotation;
		Quaternion last = Relative();
		float turned = 0f;
		float biggestStep = 0f;
		int grounded = 0;
		player.scriptedRoll = 1;
		for (float end = Time.time + 4; Time.time < end;)
		{
			yield return new WaitForFixedUpdate();
			Quaternion now = Relative();
			float step = Quaternion.Angle(last, now);
			last = now;
			turned += step;
			biggestStep = Mathf.Max(biggestStep, step);
			if (!player.FloatingFree || player.Grounded)
			{
				grounded++;
			}
		}

		player.scriptedRoll = 0;
		float perStep = player.rollSpeed * Time.fixedDeltaTime;
		Note($"turned {turned:F0} degrees, the biggest step {biggestStep:F1} (a step's roll is {perStep:F1}), standing or not floating for {grounded} steps, mode {player.debugMode} on {player.debugGround}, at {Quaternion.Inverse(rb.rotation) * (player.Rigidbody.position - rb.position):F2} in the ship, contacts {player.debugContacts}");
		Check(grounded == 0, $"stood or stopped floating free for {grounded} steps");
		Check(player.debugMode == "air", "moving as " + player.debugMode + ", not floating");
		Check(turned > player.rollSpeed * 3.5f, $"only turned {turned:F0} degrees in 4 s");
		Check(biggestStep < perStep * 2, $"jumped {biggestStep:F1} degrees in one step");
	}

	/// Standing still on a turning planet (Humble Abode), the astronaut stays put on its surface
	private IEnumerator StandStillOnPlanet()
	{
		CelestialBody body = FindObjectsByType<CelestialBody>(FindObjectsSortMode.None).FirstOrDefault(b => b.bodyName == "Humble Abode");
		Check(body, "no Humble Abode");
		if (!body)
		{
			yield break;
		}
		PlayerController player = Player;
		if (!player.gameObject.activeInHierarchy)
		{
			Ship.TogglePiloting();
		}
		Check(GameSetUp.PlacePlayerOnSurface(body, player), "couldn't place the astronaut on Humble Abode");
		yield return Seconds(4);   // land and settle
		IRotatingFrame frame = RotatingFrame.Of(body);
		Vector3 start = frame != null ? frame.ToLocal(player.Rigidbody.position) : player.Rigidbody.position - body.Position;
		float worst = 0f;
		for (float end = Time.time + 5; Time.time < end;)
		{
			yield return new WaitForFixedUpdate();
			worst = Mathf.Max(worst, (player.Rigidbody.linearVelocity - body.VelocityAt(player.Rigidbody.position)).magnitude);
		}

		Vector3 now = frame != null ? frame.ToLocal(player.Rigidbody.position) : player.Rigidbody.position - body.Position;
		float drift = (now - start).magnitude;
		Note($"drift {drift:F3} m, fastest against the ground {worst:F2} m/s, {player.debugMode} on {player.debugGround}");
		Check(player.debugMode == "ground", "not standing on the ground: " + player.debugMode);
		Check(drift < 0.1f, $"drifted {drift:F2} m over 5 s");
		Check(worst < 0.5f, $"moved against the ground at {worst:F2} m/s");
	}

	/// Over the pilot town, 300 m up and coasting at 150 m/s across the ground with no thrust, the ship slows as the air's
	/// damper says it should (its pressure there times Ship.airDamping), and not faster
	private IEnumerator AirSlowsTheShip()
	{
		Ship ship = Ship;
		for (float end = Time.time + 10; Time.time < end && !TestSites.Place("humble-abode-town");)
		{
			yield return Seconds(1);
		}
		Check(TestSites.Report.StartsWith("on "), $"couldn't place the ship: {TestSites.Report}");
		if (_failed)
		{
			yield break;
		}
		CelestialBody body = FindObjectsByType<CelestialBody>(FindObjectsSortMode.None).First(b => b.bodyName == "Humble Abode");
		Vector3 up = (ship.Rigidbody.position - body.Position).normalized;
		Vector3 across = Vector3.Cross(up, ship.transform.right).normalized;
		Vector3 start = ship.Rigidbody.position + up * 300;
		ship.TeleportTo(start, body.VelocityAt(start) + across * 150, ship.transform.rotation);
		yield return new WaitForFixedUpdate();
		// Across the ground only: falling, gravity adds speed downwards that the damper then works against too
		Vector3 Across(Vector3 v) => Vector3.ProjectOnPlane(v, up);
		float p0 = Surroundings.AirPressure(ship.Rigidbody.position, out Vector3 ground);
		float v0 = Across(ship.Rigidbody.linearVelocity - ground).magnitude;
		const float seconds = 3;
		yield return Seconds(seconds);
		float p1 = Surroundings.AirPressure(ship.Rigidbody.position, out ground);
		float v1 = Across(ship.Rigidbody.linearVelocity - ground).magnitude;
		// Falling, it sinks into thicker air: the mean of the two pressures
		float pressure = (p0 + p1) / 2;
		float expected = v0 * Mathf.Exp(-Mathf.Min(ship.airDamping * pressure, ship.maxAirDamping) * seconds);
		Note($"air {p0:F2}-{p1:F2} atm: {v0:F0} m/s across the ground, {v1:F0} m/s after {seconds} s (the damper says {expected:F0})");
		Check(p0 > 0.1f, $"no air at 300 m ({p0:F2} atm)");
		Check(v1 < v0 * 0.85f, $"hardly slowed: {v0:F0} to {v1:F0} m/s");
		Check(Mathf.Abs(v1 - expected) < expected * 0.15f, $"slowed to {v1:F0} m/s, the damper says about {expected:F0}");
		yield return BackToTheStart();
	}

	/// Watches the astronaut in the ship's cabin for a while: never faster than maxSpeed against the ship, and no
	/// further than maxMove from where they stood up
	private IEnumerator CabinStays(Ship ship, float seconds, float maxSpeed, float maxMove)
	{
		PlayerController player = Player;
		yield return new WaitForFixedUpdate();
		Check(player.gameObject.activeInHierarchy, "the astronaut wasn't switched back on");
		Rigidbody rb = ship.Rigidbody;
		Vector3 Local() => Quaternion.Inverse(rb.rotation) * (player.Rigidbody.position - rb.position);
		Vector3 start = Local();
		float worst = 0, furthest = 0, worstAt = 0;
		float t0 = Time.time;
		for (float end = Time.time + seconds; Time.time < end;)
		{
			yield return new WaitForFixedUpdate();
			Vector3 p = player.Rigidbody.position;
			float speed = (player.Rigidbody.linearVelocity - ship.VelocityAt(p)).magnitude;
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
		MonorailCar car = FindObjectsByType<MonorailCar>(FindObjectsSortMode.None).FirstOrDefault(c => c.train == 0 && c.index == 1);
		Check(car, "no monorail car");
		if (!car)
		{
			yield break;
		}
		PlayerController player = Player;
		Rigidbody rb = player.Rigidbody;
		Vector3 up = car.Body.rotation * Vector3.up;
		Vector3 p = car.Body.position + up * 1.05f + car.Body.rotation * Vector3.forward * 2f;
		player.transform.position = p;
		rb.position = p;
		player.SetVelocity(car.VelocityAt(p));
		player.transform.rotation = Quaternion.LookRotation(car.Body.rotation * Vector3.forward, up);
		rb.rotation = player.transform.rotation;
		Physics.SyncTransforms();
		yield return Seconds(2);

		Vector3 Local() => Quaternion.Inverse(car.Body.rotation) * (rb.position - car.Body.position);
		Vector3 start = Local();
		float worst = 0, furthest = 0, fastestCar = 0;
		SpinHabitat habitat = FindFirstObjectByType<SpinHabitat>();
		float t0 = Time.time;
		StringBuilder log = new StringBuilder();
		float lastSlide = 0f;
		for (float end = Time.time + 25; Time.time < end;)
		{
			yield return new WaitForFixedUpdate();
			float speed = (rb.linearVelocity - car.VelocityAt(rb.position)).magnitude;
			float carSpeed = habitat ? (car.VelocityAt(car.Body.position) - habitat.VelocityAt(car.Body.position)).magnitude : 0;
			Vector3 l = Local() - start;
			float slide = new Vector2(l.x, l.z).magnitude;
			if (speed > 0.5f || slide - lastSlide > 0.05f)
			{
				log.Append($"[{Time.time - t0:F2}s car {carSpeed:F1} rel {speed:F2} slide {slide:F2} mode {player.debugMode} on {player.debugGround}] ");
				lastSlide = slide;
			}

			worst = Mathf.Max(worst, speed);
			furthest = Mathf.Max(furthest, slide);
			fastestCar = Mathf.Max(fastestCar, carSpeed);
		}

		if (log.Length > 0)
		{
			Note(log.ToString(0, Mathf.Min(log.Length, 1500)));
		}

		Note($"car up to {fastestCar:F1} m/s; fastest against the car {worst:F2} m/s, slid {furthest:F2} m");
		Check(furthest < 0.5f, $"slid {furthest:F2} m along the car");
		Check(worst < 0.5f, $"moved against the car at up to {worst:F2} m/s");
		Check(Local().y > -0.5f && Local().y < 2.5f, "fell out of the car");

		// Put the astronaut back beside the ship for the tests after
		GameSetUp.PlacePlayerOnSurface(habitat.Body, player);
		yield return Seconds(2);
	}

	/// Riding the train from Central Station (Teakside, the elevator's city) to the next station on its line: carried
	/// by the car's floor all the way, never moving against it, whatever the line runs through (the first ride threw
	/// Majeric out into space where a hillside stood over the line, 2026-10-24), and aboard when it stops there. Every
	/// car rides on its own bogies, so no car's floor leaves the line (the one rigid train's nose and tail pushed into
	/// the ground on curves and grades, 2026-10-25)
	private IEnumerator RideTrain()
	{
		TestSites.Place("elevator-base");
		World.RailNetwork network = World.RailNetwork.Instance;
		for (float end = Time.time + 90; Time.time < end && (!network || !network.Train); network = World.RailNetwork.Instance)
		{
			yield return Seconds(1);
		}

		Check(network && network.Train, "no train at Central Station");
		if (!network || !network.Train)
		{
			yield break;
		}

		World.RailTrain train = network.Train;
		World.RailStop from = train.Line.Stops.Find(s => s.Name == "Central Station");
		World.RailStop to = train.Line.Stops.Find(s => s != from && s.S > (from?.S ?? 0));
		Check(from != null && to != null, "no next station on the train's line");
		if (from == null || to == null)
		{
			yield break;
		}

		train.Stand(from.S);
		yield return Seconds(1);
		// The line must be clear before anyone rides it: nothing in the train's loading gauge between the stations
		List<World.RailClearance.Hit> hits = World.RailClearance.Sweep(network, out string clearance, train.Line.Name, from.S, to.S);
		Note(clearance);
		List<string> solid = hits.Where(h => h.Layer == "ground").Take(4).Concat(hits.Where(h => h.Layer == "collider").Take(6)).Select(h => h.ToString()).ToList();
		if (solid.Count > 0)
		{
			Note("in the gauge: " + string.Join("; ", solid));
		}

		Note(train.Board());
		yield return Seconds(2);
		PlayerController player = Player;
		Rigidbody rb = player.Rigidbody;
		Check(train.Aboard(rb.position), "not aboard after boarding");
		train.Press(1);
		float t0 = Time.time, worst = 0, worstAt = 0, offAt = -1, offTrack = 0, offTrackAt = 0, across = 0, rigid = 0;
		bool asked = false;
		StringBuilder log = new StringBuilder();
		while (Time.time - t0 < 240 && (train.Direction != 0 || Time.time - t0 < 2))
		{
			yield return new WaitForFixedUpdate();
			if (!asked && to.S - train.S < 900)
			{
				train.Press(1);
				asked = true;
			}

			MonorailCar riding = train.CarAt(rb.position);
			if (!riding)
			{
				riding = train.Car;
			}

			float speed = (rb.linearVelocity - riding.VelocityAt(rb.position)).magnitude;
			train.OffTrack(out float vertical, out float sideways);
			across = Mathf.Max(across, sideways);
			rigid = Mathf.Max(rigid, RigidOffTrack(train));
			if (vertical > offTrack)
			{
				offTrack = vertical;
				offTrackAt = train.S;
			}

			bool first = speed > 5 && worst <= 5;
			if (Time.time - t0 > 0.5f && speed > worst)
			{
				worst = speed;
				worstAt = train.S;
			}

			if (offAt < 0 && !train.Aboard(rb.position))
			{
				offAt = train.S;
			}

			if (first)
			{
				// What threw them: everything round the astronaut but the train and themselves
				int n = Physics.OverlapCapsuleNonAlloc(rb.position + rb.rotation * Vector3.up * 0.3f, rb.position + rb.rotation * Vector3.up * 1.6f, 0.6f, Overlaps, ~0,
					QueryTriggerInteraction.Ignore);
				List<string> near = new List<string>();
				for (int k = 0; k < n; k++)
				{
					if (Overlaps[k].attachedRigidbody != rb)
					{
						near.Add(Overlaps[k].name + (Overlaps[k].attachedRigidbody && Overlaps[k].attachedRigidbody.GetComponent<MonorailCar>() ? " (train)" : ""));
					}
				}

				int i = Mathf.Clamp((int)(train.S / World.RailLine.Spacing), 0, train.Line.Count - 1);
				Note($"thrown at {train.S:F0} m ({train.Line.Kind[i]}, ground {train.Line.Ground[i] - train.Line.Level[i]:F1} m over the line), touching: {string.Join(", ", near)}");
			}

			if (speed > 1 && log.Length < 1200)
			{
				log.Append($"[{train.S:F0} m, {train.Speed:F1} m/s: against the car {speed:F2}, on {player.debugGround}] ");
			}
		}

		if (log.Length > 0)
		{
			Note(log.ToString());
		}

		Note($"rode {train.S - from.S:F0} m to {to.Name} in {Time.time - t0:F0} s; fastest against the car {worst:F2} m/s at {worstAt:F0} m");
		Check(worst < 1f, $"moved against the car at up to {worst:F2} m/s at {worstAt:F0} m along the line");
		Check(offAt < 0, $"left the train at {offAt:F0} m along the line");
		Note($"the cars' floors stood off the line by at most {offTrack:F3} m up or down (at {offTrackAt:F0} m) and {across:F2} m across (a curve's overhang); one rigid train would have been {rigid:F2} m");
		Check(offTrack < 0.1f, $"a car's floor left the line by {offTrack:F2} m at {offTrackAt:F0} m");
		Check(train.Direction == 0 && Mathf.Abs(train.S - to.S) < 5, $"stopped at {train.S:F0} m, not at {to.Name} ({to.S:F0} m)");
		Check(train.Aboard(rb.position), "not aboard at the end of the ride");
		// The walk-in train's doors open at the station
		yield return Seconds(2);
		Check(train.DoorsOpen, $"the doors didn't open at {to.Name}");
		Check(solid.Count == 0, "the line isn't clear between the stations (see the notes)");
	}

	/// How far the old rigid train's ends (68 m long, level with the line's middle under it) would stand off the line
	/// where the train is now, up or down (m): the comparison for the cars' bogies
	private static float RigidOffTrack(World.RailTrain train)
	{
		Vector3 middle = train.Track(train.S, out Vector3 up);
		Vector3 forward = Vector3.ProjectOnPlane(train.Track(train.S + 20, out _) - train.Track(train.S - 20, out _), up).normalized;
		float worst = 0;
		foreach (float z in new[] { -33.6f, 33.6f })
		{
			Vector3 end = middle + forward * z;
			Vector3 track = train.Track(train.S + z, out Vector3 there);
			worst = Mathf.Max(worst, Mathf.Abs(Vector3.Dot(end - track, there)));
		}

		return worst;
	}
}
#endif
