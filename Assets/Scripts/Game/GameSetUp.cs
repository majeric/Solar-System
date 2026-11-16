using System.Collections;
using UnityEngine;

public class GameSetUp : MonoBehaviour
{
	public enum StartCondition
	{
		InShip,
		OnBody,
		InOrbit
	}

	public StartCondition startCondition;
	public CelestialBody startBody;

	/// The start has finished placing everything (the start stands the astronaut by the shuttle seconds in, once it
	/// has berthed): the physics tests wait for it, as one begun earlier had the astronaut taken from under it
	public bool Done { get; private set; }

	private IEnumerator Start()
	{
		yield return Begin();
		Done = true;
	}

	private IEnumerator Begin()
	{
		// Planets generate their meshes and colliders in their own Start, so wait a frame before looking for ground
		yield return null;

		Ship ship = Ship.Main;
		PlayerController player = GameWorld.CurrentOrScene.ActivePlayer;

		if (startCondition == StartCondition.InShip)
		{
			ship.PilotShip();
			ship.flightControls.ForcePlayerInInteractionZone();
		}
		else if (startCondition == StartCondition.InOrbit)
		{
			// In the pilot seat, already in a stable orbit around the start body
			ship.PilotShip();
			ship.flightControls.ForcePlayerInInteractionZone();
			OrbitTeleport orbitTeleport = ship.GetComponent<OrbitTeleport>();
			if (startBody && orbitTeleport)
			{
				orbitTeleport.TeleportToOrbitAround(startBody);
			}

			// In a multiplayer game, at this player's role's console instead (Lobby.Roles: the pilot, then the stations)
			if (Lobby.LaunchedRole > 0)
			{
				yield return SitAtRole(ship, Lobby.LaunchedRole);
			}
		}
		else if (startCondition == StartCondition.OnBody && StartPlaces.Current && StartPlaces.Current.on)
		{
			yield return StartAt(StartPlaces.Current);
		}
		else if (startCondition == StartCondition.OnBody)
		{
			if (startBody && startBody.TryGetComponent(out SpinHabitat habitat))
			{
				StartInHabitat(habitat, player, ship);
			}
			else if (startBody && SpaceElevator.Instance && SpaceElevator.Instance.Body == startBody)
			{
				// In the morning there (Majeric, 2026-10-27: "Can you start the elevator base in day time?"), once the
				// elevator has found its site: turned before, it aimed at no place and started at night
				for (float wait = 0; wait < 20 && SpaceElevator.Instance.Radial == Vector3.zero; wait += 0.1f)
				{
					yield return new WaitForSeconds(0.1f);
				}
				MorningAt(startBody, SpaceElevator.Instance.Radial);

				// The planet with the space elevator: at its base's clearing, past the ramp (Majeric, 2026-10-07: "a clear
				// and obvious spot"), the ship parked there with its door open and the astronaut beside it, once the
				// elevator stands (its clearing is found among its own colliders)
				for (float wait = 0; wait < 20 && !TestSites.Place("elevator-base"); wait += 0.5f)
				{
					yield return new WaitForSeconds(0.5f);
				}
				if (!ship.HatchOpen)
				{
					ship.ToggleHatch();
				}

				// The shuttle, once it has berthed beside the ship, parked with its iris open, as the jalopy's door is (taking
				// off shuts it: ShipFlight). The astronaut stays where the site put them: moved to its stair here, they were
				// seen to jump there during the start (Majeric, 2026-11-01)
				Ship shuttle = StartShuttle();
				ShuttleBerth berth = shuttle ? shuttle.GetComponent<ShuttleBerth>() : null;
				for (float wait = 0; berth && !berth.Done && wait < 30; wait += 0.5f)
				{
					yield return new WaitForSeconds(0.5f);
				}
				if (shuttle && berth && berth.Berthed && !shuttle.HatchOpen)
				{
					shuttle.ToggleHatch();
				}
			}
			else if (startBody)
			{
				Vector3 centre = startBody.transform.position;
				Vector3 ground = FindLandingSpot(startBody, out Vector3 up);

				// Move the rigidbodies as well as the transforms: both are interpolated, and interpolation would
				// otherwise write their old physics positions back over the transforms before the next physics step
				Place(player.transform, player.Rigidbody, ground + up * 2);
				player.transform.rotation = Quaternion.FromToRotation(player.transform.up, up) * player.transform.rotation;
				player.SetVelocity(startBody.VelocityAt(player.Rigidbody.position));

				// The ship on ground of its own beside the astronaut: placed at the astronaut's height it hung over a hollow,
				// or dropped into the sea off a coast (2026-10-06)
				Vector3 shipGround = GroundBeside(startBody, ground, up, 25, out Vector3 shipUp);
				Place(ship.transform, ship.Rigidbody, shipGround + shipUp * 6);
				ship.transform.rotation = Quaternion.FromToRotation(ship.transform.up, shipUp) * ship.transform.rotation;
				ship.Rigidbody.rotation = ship.transform.rotation;
				ship.SetVelocity(startBody.VelocityAt(ship.Rigidbody.position));
				ship.ToggleHatch();
				Physics.SyncTransforms();
			}
		}
	}

	/// The shuttle the start places (Start Places' shuttle): not the crew's ship, nor a craft that berths by itself
	/// beside it (the Solarpunk Shuttle, ShuttleBerth.followsStartPlaces off)
	private static Ship StartShuttle()
	{
		return System.Array.Find(FindObjectsByType<Ship>(FindObjectsSortMode.None), s => !s.crewShip && (!s.TryGetComponent(out ShuttleBerth berth) || berth.followsStartPlaces));
	}

	/// How long a pad or site is waited for after load (s), and how often it's asked
	private const float PadWait = 20, PadAsk = 0.5f;

	/// The places chosen in Heliopause > Start Places: each craft on its pad and the astronaut where they were asked for, the
	/// astronaut before anything else is waited for, so they aren't seen to jump during the start
	private static IEnumerator StartAt(StartPlaces places)
	{
		Ship ship = Ship.Main;
		Ship shuttle = StartShuttle();
		ShuttleBerth berth = shuttle ? shuttle.GetComponent<ShuttleBerth>() : null;
		bool sharing = places.ship == places.shuttle;
		if (berth && !sharing)
		{
			berth.Stow();
		}

		bool atSite = places.astronaut == StartPlaces.AtSite;
		if (!atSite && places.AstronautPad == StartPlaces.ElevatorPad && SpaceElevator.Instance)
		{
			for (float wait = 0; wait < PadWait && SpaceElevator.Instance.Radial == Vector3.zero; wait += 0.1f)
			{
				yield return new WaitForSeconds(0.1f);
			}
			MorningAt(SpaceElevator.Instance.Body, SpaceElevator.Instance.Radial);
		}

		// The astronaut first: a pad's ground is looked for clear of anything standing on it, so with a craft already down
		// on the astronaut's pad there was none, and the astronaut was left wherever the scene had them (Majeric, 2026-11-03)
		bool placed = false;
		for (float wait = 0; wait < PadWait && !(placed = atSite ? TestSites.Place(places.astronautSite, false) : TestSites.PutAstronautOnPad(places.AstronautPad)); wait += PadAsk)
		{
			yield return new WaitForSeconds(PadAsk);
		}
		if (!placed)
		{
			Debug.LogWarning($"Start Places: the astronaut couldn't be placed ({TestSites.Report})");
		}

		for (float wait = 0; wait < PadWait && !TestSites.PutOnPad(ship, places.ship); wait += PadAsk)
		{
			yield return new WaitForSeconds(PadAsk);
		}
		if (!ship.HatchOpen)
		{
			ship.ToggleHatch();
		}
		// With the astronaut somewhere else, held over its pad until they come: far from the origin it never parked (PadHold)
		PadHold.IfFar(ship, TestSites.PadFrame(places.ship));

		if (shuttle && !sharing)
		{
			for (float wait = 0; wait < PadWait && !TestSites.PadReady(places.shuttle); wait += PadAsk)
			{
				yield return new WaitForSeconds(PadAsk);
			}
			if (TestSites.PadReady(places.shuttle))
			{
				if (berth)
				{
					berth.TakeOver();
				}
				TestSites.PutOnPad(shuttle, places.shuttle);
				PadHold.IfFar(shuttle, TestSites.PadFrame(places.shuttle));
			}
			else
			{
				Debug.LogWarning($"Start Places: {TestSites.Report}; the shuttle stays out of the world");
			}
		}

		// The shuttle's iris opens once it's down, as the jalopy's door is open (taking off shuts it: ShipFlight)
		for (float wait = 0; shuttle && wait < PadWait && !shuttle.IsParked && !(sharing && berth && berth.Done); wait += PadAsk)
		{
			yield return new WaitForSeconds(PadAsk);
		}
		if (shuttle && (shuttle.IsParked || sharing && berth && berth.Berthed) && !shuttle.HatchOpen)
		{
			shuttle.ToggleHatch();
		}
	}

	/// How far before noon a start in the morning is (degrees of the planet's turn): the sun well up and still rising
	private const float BeforeNoon = 40;

	/// Turns a planet on its axis at once, before anything stands on it, so a place on it (a direction in its own space)
	/// is in the morning
	private static void MorningAt(CelestialBody body, Vector3 local)
	{
		PlanetRotation spin = body.GetComponent<PlanetRotation>();
		CelestialBody sun = null;
		foreach (CelestialBody b in GameWorld.CurrentOrScene.Bodies)
		{
			if (b.bodyType == CelestialBody.BodyType.Sun)
			{
				sun = b;
			}
		}
		if (!spin || !sun || spin.AngularSpeed == 0)
		{
			return;
		}
		Vector3 axis = spin.Axis;
		Vector3 up = Vector3.ProjectOnPlane(body.transform.TransformDirection(local), axis);
		Vector3 toSun = Vector3.ProjectOnPlane(sun.transform.position - body.transform.position, axis);
		// The turn that brings the place to noon, less a morning's worth in the way the planet turns
		float noon = Vector3.SignedAngle(up, toSun, axis);
		float turn = noon - BeforeNoon * Mathf.Sign(spin.AngularSpeed);
		spin.AdvanceOnRails(turn * Mathf.Deg2Rad / spin.AngularSpeed);
		Physics.SyncTransforms();
	}

	/// From the pilot's seat to a station's (role 1 to 3: ShipStation.Kind's order), whole frames apart (the ship won't
	/// change seats twice in one frame, and a slow loading frame can hold several physics steps), tried again until
	/// it takes (two seconds at most): left standing, the astronaut was left behind when the ship began to follow
	private static IEnumerator SitAtRole(Ship ship, int role)
	{
		ShipStation.Kind kind = (ShipStation.Kind)(role - 1);
		ShipStation station = null;
		foreach (ShipStation s in ship.GetComponentsInChildren<ShipStation>(true))
		{
			if (s.kind == kind)
			{
				station = s;
			}
		}
		if (!station)
		{
			yield break;
		}
		float until = Time.unscaledTime + 2;
		while (ship.SeatedAt != station && Time.unscaledTime < until)
		{
			for (int i = 0; i < 3; i++)
			{
				yield return null;
			}
			if (ship.IsPiloted)
			{
				ship.TogglePiloting();
			}
			for (int i = 0; i < 3; i++)
			{
				yield return null;
			}
			if (!ship.IsPiloted && !ship.SeatedAt)
			{
				ship.SitAt(station);
			}
		}

		if (ship.SeatedAt != station)
		{
			Debug.LogWarning($"GameSetUp: couldn't seat the astronaut at the {station.Name} station");
		}
	}

	/// Debug: stand the astronaut on a body's surface, on dry land on its sunlit side (or on a habitat's floor beside
	/// its landing pad), moving with the ground. Returns false if it has no surface to stand on (the sun).
	public static bool PlacePlayerOnSurface(CelestialBody body, PlayerController player)
	{
		if (body.bodyType == CelestialBody.BodyType.Sun)
		{
			return false;
		}

		Vector3 position;
		Quaternion rotation;
		if (body.TryGetComponent(out SpinHabitat habitat))
		{
			Transform marker = FindChild(habitat.transform, "LandingPadMarker");
			Vector3 pad = habitat.PhysicsPosition(marker ? marker : habitat.transform);
			habitat.TryGetUp(pad, out Vector3 floorUp, out _);
			position = pad + habitat.Axis * 18 + floorUp * 2;   // on the pad's deck (a station roof), beside the ship
			rotation = Quaternion.LookRotation(-habitat.Axis, floorUp);
		}
		else
		{
			Vector3 ground = FindLandingSpot(body, out Vector3 up);
			position = ground + up * 2;
			rotation = Quaternion.FromToRotation(player.transform.up, up) * player.transform.rotation;
		}

		Place(player.transform, player.Rigidbody, position);
		player.transform.rotation = rotation;
		player.Rigidbody.rotation = rotation;
		player.SetVelocity(body.VelocityAt(position));
		Physics.SyncTransforms();
		return true;
	}

	// A point on dry land on the sunlit side of a body: rays are cast down onto the terrain from above, sweeping out
	// from just off the subsolar point, and the first hit above sea level wins. Outputs local "up".
	/// Dry, fairly level ground about distance from a spot on a body (tried round it in a ring, then further out),
	/// with its up; with none found, the spot's own height that far off, as before
	private static Vector3 GroundBeside(CelestialBody body, Vector3 spot, Vector3 spotUp, float distance, out Vector3 up)
	{
		Vector3 centre = body.transform.position;
		CelestialBodyGenerator generator = body.GetComponentInChildren<CelestialBodyGenerator>();
		float seaLevel = generator ? generator.GetOceanRadius() : 0;
		float rayStart = body.radius * 2;
		Vector3 sideA = Vector3.Cross(spotUp, Vector3.forward).sqrMagnitude > 1e-4f ? Vector3.Cross(spotUp, Vector3.forward).normalized : Vector3.Cross(spotUp, Vector3.right).normalized;
		Vector3 sideB = Vector3.Cross(spotUp, sideA);
		foreach (float reach in new[] { distance, distance * 1.6f, distance * 2.4f })
		{
			for (int i = 0; i < 12; i++)
			{
				float around = i / 12f * Mathf.PI * 2;
				Vector3 at = spot + (sideA * Mathf.Cos(around) + sideB * Mathf.Sin(around)) * reach;
				Vector3 dir = (at - centre).normalized;
				if (Physics.Raycast(centre + dir * rayStart, -dir, out RaycastHit hit, rayStart, ~0, QueryTriggerInteraction.Ignore) && (hit.point - centre).magnitude > seaLevel + 2 && Vector3.Angle(hit.normal, dir) < 15)
				{
					up = dir;
					return hit.point;
				}
			}
		}
		up = spotUp;
		return centre + (spot + sideA * distance - centre).normalized * (spot - centre).magnitude;
	}

	private static Vector3 FindLandingSpot(CelestialBody startBody, out Vector3 up)
	{
		Vector3 centre = startBody.transform.position;
		Vector3 toSun = Vector3.right;
		foreach (CelestialBody body in GameWorld.CurrentOrScene.Bodies)
		{
			if (body.bodyType == CelestialBody.BodyType.Sun && body != startBody)
			{
				toSun = (body.transform.position - centre).normalized;
			}
		}

		CelestialBodyGenerator generator = startBody.GetComponentInChildren<CelestialBodyGenerator>();
		float seaLevel = generator ? generator.GetOceanRadius() : 0;
		Vector3 tangentA = Vector3.Cross(toSun, Vector3.forward).normalized;
		Vector3 tangentB = Vector3.Cross(toSun, tangentA);
		float rayStart = startBody.radius * 2;

		// Rings of candidates around the subsolar point, starting a little off it so the sun is above the horizon
		for (int ring = 1; ring <= 8; ring++)
		{
			float tilt = ring * 8 * Mathf.Deg2Rad;
			for (int i = 0; i < 12; i++)
			{
				float around = i / 12f * Mathf.PI * 2;
				Vector3 dir = (toSun * Mathf.Cos(tilt) + (tangentA * Mathf.Cos(around) + tangentB * Mathf.Sin(around)) * Mathf.Sin(tilt)).normalized;
				if (Physics.Raycast(centre + dir * rayStart, -dir, out RaycastHit hit, rayStart, ~0, QueryTriggerInteraction.Ignore) && (hit.point - centre).magnitude > seaLevel + 2)
				{
					up = dir;
					return hit.point;
				}
			}
		}

		// No land found (or no collider yet): fall back to just above the surface
		up = (toSun + tangentA * 0.8f).normalized;
		return centre + up * startBody.radius * 1.05f;
	}

	// On the floor of a spinning habitat, beside its landing pad, with the ship parked on the pad. Both start moving with
	// the floor (orbital velocity plus spin), and the ship turning with it, so they are at rest on the floor.
	private static void StartInHabitat(SpinHabitat habitat, PlayerController player, Ship ship)
	{
		Transform marker = FindChild(habitat.transform, "LandingPadMarker");
		Vector3 pad = habitat.PhysicsPosition(marker ? marker : habitat.transform);
		habitat.TryGetUp(pad, out Vector3 up, out _);
		Vector3 along = habitat.Axis;
		Vector3 spinward = Vector3.Cross(habitat.Axis, -up).normalized;

		Vector3 shipPos = pad + up * 7;
		ship.TeleportTo(shipPos, habitat.Body.VelocityAt(shipPos), Quaternion.LookRotation(spinward, up));
		ship.Rigidbody.angularVelocity = habitat.AngularVelocity;
		ship.ToggleHatch();

		// Beside the ship on the pad's deck (the pads are the monorail stations' roofs, so there is no ground there)
		Vector3 playerPos = pad + along * 18 + up * 2;
		Place(player.transform, player.Rigidbody, playerPos);
		player.transform.rotation = Quaternion.LookRotation(-along, up);
		player.SetVelocity(habitat.Body.VelocityAt(playerPos));
		Physics.SyncTransforms();
	}

	private static Transform FindChild(Transform root, string name)
	{
		foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
		{
			if (t.name == name)
			{
				return t;
			}
		}

		return null;
	}

	private static void Place(Transform t, Rigidbody rb, Vector3 position)
	{
		t.position = position;
		rb.position = position;
	}
}
