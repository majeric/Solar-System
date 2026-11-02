using System.Collections.Generic;
using System.Linq;
using HumbleAbode;
using UnityEngine;

/// Standard places round the solar system for tests, renders and checks, so nobody improvises (an agent once kept
/// testing the ship's ladder by dropping the ship onto trees). Each site finds safe ground itself (by ray, flat and
/// clear), and places the ship and/or the astronaut there moving with it. Play mode only.
/// On Humble Abode's ground sites the ship parks on the elevator's pad and only the astronaut goes to the site (but
/// for pad-&lt;name&gt;, terrain-seam and ground-edits-plot, which are about the ship itself).
///
///     TestSites.Place("humble-abode-town", ship: true, player: true)   // from a test or a CLI eval
///
/// Sites (TestSites.Names):
///     fair-weather-pad     the physics tests' start (PhysicsTests.Reset): the ship on Fair Weather's pad, the astronaut
///                          on the deck beside it
///     ring-cell-&lt;n&gt;       the astronaut only, on Fair Weather's ground as near as is dry and clear to the middle of
///                          one of its cells (the Cell Inspector gives numbers); the ring's always built, so it answers at once
///     humble-abode-town    the pilot town's graded path on Humble Abode (flat, cleared, the wild plants nothing there);
///                          the elevator's clearing while the pilot town is switched off
///     elevator-base        the clearing beside the space elevator's base, past its ramp
///     pad-space-elevator   the ship parked on the Space Elevator Pad, on the base's west side, the astronaut beside it
///                          on the drum's top
///     humble-abode-forest  a clearing in the land-use map's forest nearest the elevator (for the wild's trees)
///     elevator-dock        the ship holding off the elevator's top station, in line with its airlock
///     humble-abode-orbit   a low circular orbit round Humble Abode
///     deep-space           200 km above Humble Abode's orbital plane, moving with it, far from any surface
///     village-ploverley, village-quillcombe, village-thistlecombe
///                          a lane in one of Humble Abode's abandoned villages (asked for, it builds in a few seconds:
///                          call again until it answers true)
///     city-ambersound, city-orielholm, city-sorrelcombe
///                          the main way of a city's core (asked for, the whole city builds patch by patch: call again
///                          until it answers true)
///     settlement-&lt;name&gt;    the same for any village, town or city on the land-use map (settlement-osierport)
///     pad-&lt;settlement&gt;     the ship parked on a settlement's landing pad, "&lt;Settlement&gt; Pad", built into it
///                          (pad-junipersound, pad-ploverley, pad-ambersound...; asked for, the settlement builds in a few
///                          seconds: call again until it answers true)
///     ruin-&lt;name&gt;          on the ground in view of one of Humble Abode's older ruins, facing it (ruin-harrowmere-viaduct;
///                          asked for, it builds in a second or two: call again until it answers true)
///     tile-yard            the join tiles' test yard, on its own table in the sea nearest the elevator (World.TileYard;
///                          Tools &gt; Geometry Nodes &gt; Create Tile Graphs first), the astronaut on a lane looking along it
///     terrain-seam         the ship standing across a seam between two of Humble Abode's collider tiles, its nose
///                          across it, on clear, gentle, dry ground (SeamLocal and SeamAcross say where the seam is)
///     world-station, world-farm-rail, world-river-mouth, world-tunnel-mouth, world-settlement-edge, world-ancient,
///     world-lake-shore     the world check's places (World.WorldCheck), where the world plan's layers meet: each the
///                          nearest of its kind to Teakside's station, the astronaut looking at it (WorldPlace)
public static class TestSites
{
	/// Room for everything a pad's clearance check could touch, reused so the check doesn't allocate
	private static readonly Collider[] Overlaps = new Collider[256];

	public static readonly string[] Names =
		{
			"fair-weather-pad", "humble-abode-town", "elevator-base", "humble-abode-forest", "elevator-dock", "humble-abode-orbit", "deep-space",
			"village-ploverley", "village-quillcombe", "village-thistlecombe",
			"city-ambersound", "city-orielholm", "city-sorrelcombe",
			"settlement-tansyport", "pad-tansyport", "pad-space-elevator",
			"ruin-harrowmere-viaduct", "ruin-cape-stillwater-light", "ruin-larkmoor-gantry", "ruin-fernhallow-dome",
			"ruin-wrenscar-castle", "ruin-greenmantle-pyramid", "ruin-snowcairn-temple", "terrain-seam", "ground-edits-plot", "tile-yard",
			"world-station", "world-farm-rail", "world-river-mouth", "world-tunnel-mouth", "world-settlement-edge", "world-ancient", "world-lake-shore",
			"wood-coppice", "wood-oak", "wood-beech", "wood-pine", "wood-birch", "wood-evergreen", "wood-rainforest", "wood-mangrove", "wood-bamboo",
		};

	/// The world check's places (World.WorldCheck), in the order it visits them
	public static readonly string[] WorldPlaces =
		{ "world-station", "world-farm-rail", "world-tunnel-mouth", "world-ancient", "world-river-mouth", "world-settlement-edge", "world-lake-shore" };

	/// What the last placement did, or why it couldn't
	public static string Report { get; private set; } = "";

	/// Places the ship and/or the astronaut at a site. False (and Report says why) if the site isn't ready: a town not
	/// yet built, the elevator not yet standing
	public static bool Place(string site, bool ship = true, bool player = true)
	{
		Ship s = Ship.Main;
		PlayerController p = GameWorld.CurrentOrScene.Player;
		if (!s || !p)
		{
			Report = "no ship or astronaut in the scene";
			return false;
		}

		// Out of every seat and view first, so the placement isn't undone by something still holding on
		StandUp();

		// The ship waits on the elevator's pad for every ground site but those about the ship itself (Majeric, 2026-10-26:
		// "For testing purposes put the ships on the landing pad"): set down anywhere else it landed on whatever was there
		_parkOnPad = site != null && !site.StartsWith("pad-") && site != "terrain-seam" && site != "ground-edits-plot";

		switch (site)
		{
			case "fair-weather-pad":
				return FairWeatherPad(s, p, ship, player);
			case "humble-abode-town":
				// (with the pilot town switched off, its stand-in: the elevator's clearing)
				return PilotTown.Enabled ? OnGround(s, p, ship, player, TownPath, "the pilot town's path") : OnGround(s, p, ship, player, ElevatorClearing, "the elevator's base clearing (the pilot town is off)");
			case "elevator-base":
				return OnGround(s, p, ship, player, ElevatorClearing, "the elevator's base clearing");
			case "ground-edits-plot":
				// (World.GroundEditDemo.Build() first)
				return OnGround(s, p, ship, player, World.GroundEditDemo.PlotSpot, "the ground edits' levelled plot");
			case "tile-yard":
				return OnGround(s, p, ship, player, World.TileYard.Spot, "the tile yard (World.TileYard.Report says why)");
			case "humble-abode-forest":
				return OnGround(s, p, ship, player, Forest, "the forest nearest the elevator");
			case "elevator-dock":
				return ElevatorDock(s, ship);
			case "terrain-seam":
				return OnGround(s, p, ship, player, SeamSpot, "a seam between Humble Abode's collider tiles");
			case "humble-abode-orbit":
				return Orbit(s, player);
			case "deep-space":
				return DeepSpace(s, player);
			case "village-ploverley":
				return OnGround(s, p, ship, player, (CelestialBody b, out Vector3 pt, out Vector3 u, out Vector3 f) => SettlementLane(b, "Ploverley", out pt, out u, out f), "Ploverley's lane");
			case "village-quillcombe":
				return OnGround(s, p, ship, player, (CelestialBody b, out Vector3 pt, out Vector3 u, out Vector3 f) => SettlementLane(b, "Quillcombe", out pt, out u, out f), "Quillcombe's lane");
			case "village-thistlecombe":
				return OnGround(s, p, ship, player, (CelestialBody b, out Vector3 pt, out Vector3 u, out Vector3 f) => SettlementLane(b, "Thistlecombe", out pt, out u, out f), "Thistlecombe's lane");
			case ElevatorPadSite:
				return OnGround(s, p, ship, player, ElevatorPad, SpaceElevator.PadName);
			case not null when site.StartsWith("pad-"):
				return OnGround(s, p, ship, player, (CelestialBody b, out Vector3 pt, out Vector3 u, out Vector3 f) => PadSpot(b, site, out pt, out u, out f), site);
			case not null when site.StartsWith("world-"):
				return OnGround(s, p, ship, player, (CelestialBody b, out Vector3 pt, out Vector3 u, out Vector3 f) => WorldSpot(b, site, out pt, out u, out f), site);
			case not null when site.StartsWith("ring-cell-"):
				return RingCell(p, site);
			case not null when site.StartsWith("layout-cell-"):
				// (any cell of the world layout by its number: "layout-cell-8672"; the Cell Inspector gives numbers)
				return OnGround(s, p, ship, player, (CelestialBody b, out Vector3 pt, out Vector3 u, out Vector3 f) => LayoutCell(b, site, out pt, out u, out f), site);
			case not null when site.StartsWith("wood-"):
				// (the best cell of a kind of wood, on foot in it: "wood-coppice", wood-oak, wood-beech, wood-pine, wood-birch,
				// wood-evergreen, wood-rainforest, wood-mangrove, wood-bamboo)
				return OnGround(s, p, ship, player, (CelestialBody b, out Vector3 pt, out Vector3 u, out Vector3 f) => WoodSpot(b, site, out pt, out u, out f), site);
			case not null when site.StartsWith("wood-"):
				// (the best cell of a kind of wood, on foot in it: "wood-coppice", wood-oak, wood-beech, wood-pine, wood-birch,
				// wood-evergreen, wood-rainforest, wood-mangrove, wood-bamboo)
				return OnGround(s, p, ship, player, (CelestialBody b, out Vector3 pt, out Vector3 u, out Vector3 f) => LayoutCell(b, $"layout-cell-{Layout.LayoutWoods.SiteCell(site.Substring(5))}", out pt, out u, out f), site);
			case not null when site.StartsWith("tunnel-portal-"):
				// (a railway tunnel's end by its number, on the track 30 m out from the portal, facing it: "tunnel-portal-12")
				return OnGround(s, p, ship, player, (CelestialBody b, out Vector3 pt, out Vector3 u, out Vector3 f) => TunnelPortal(b, site, out pt, out u, out f), site);
			case not null when site.StartsWith("ruin-"):
				return OnGround(s, p, ship, player, (CelestialBody b, out Vector3 pt, out Vector3 u, out Vector3 f) => RuinSpot(b, site, out pt, out u, out f), site);
			case not null when site.StartsWith("settlement-") || site.StartsWith("city-"):
			{
				string name = site.Substring(site.IndexOf('-') + 1);
				string place = char.ToUpperInvariant(name[0]) + name.Substring(1);
				return OnGround(s, p, ship, player, (CelestialBody b, out Vector3 pt, out Vector3 u, out Vector3 f) => SettlementLane(b, place, out pt, out u, out f), place + "'s main way");
			}
			default:
				Report = $"no site '{site}': " + string.Join(", ", Names);
				return false;
		}
	}

	/// Stands the astronaut up from whatever seat holds them: an elevator car's, a train's, or any craft's pilot's seat or
	/// station (the shuttle's too: the game starts seated in it, and a placement that only knew the crew ship's seats
	/// moved an astronaut still switched off in the shuttle)
	public static void StandUp()
	{
		if (ElevatorSeat.Occupied)
		{
			ElevatorSeat.Occupied.StandUp();
		}
		if (World.RailSeat.Occupied)
		{
			World.RailSeat.Occupied.StandUp();
		}
		foreach (Ship craft in GameWorld.CurrentOrScene.Ships.All)
		{
			if (!craft)
			{
				continue;
			}
			if (craft.SeatedAt)
			{
				craft.LeaveSeat();
			}
			if (craft.IsPiloted)
			{
				craft.TogglePiloting();
			}
		}
	}

	private static CelestialBody Body(string name) =>
		Object.FindObjectsByType<CelestialBody>(FindObjectsSortMode.None).FirstOrDefault(b => b.bodyName == name);

	// ---- Pads, for either craft (StartPlaces)

	/// How high over a pad a craft is let go (m)
	private const float PadDrop = 7;

	/// A pad by its name in StartPlaces.Pads: its middle, up, and the way a craft faces on it. False if it isn't there yet (the
	/// elevator's takes a moment after load), and Report says
	private static bool FindPad(string pad, out IRotatingFrame frame, out Vector3 point, out Vector3 up, out Vector3 forward)
	{
		frame = null;
		point = up = forward = Vector3.zero;
		if (pad == StartPlaces.ElevatorPad)
		{
			CelestialBody body = Body("Humble Abode");
			frame = RotatingFrame.Of(body);
			return frame != null && ElevatorPad(body, out point, out up, out forward);
		}

		SpinHabitat habitat = Object.FindFirstObjectByType<SpinHabitat>();
		FairWeather.FairWeatherStructures structures = habitat ? habitat.GetComponentInChildren<FairWeather.FairWeatherStructures>(true) : null;
		FairWeather.Networks networks = structures && structures.networks ? FairWeather.Networks.FromJson(structures.networks.text) : null;
		FairWeather.Networks.Route route = networks?.routes.Find(r => r.kind == FairWeather.Networks.Kind.PadDeck && r.name == pad);
		if (route == null)
		{
			Report = $"no pad '{pad}'";
			return false;
		}

		Vector3 middle = route.points[0];
		FairWeather.RingStrip ring = FairWeather.GroundSpace.Ring;
		frame = habitat;
		point = habitat.ToWorld(ring.ToLocal(middle.x, middle.y, middle.z));
		up = habitat.PhysicsRotation * ring.Up(middle.x);
		forward = habitat.PhysicsRotation * ring.Along(middle.x);
		return true;
	}

	/// Whether a pad can be used yet
	public static bool PadReady(string pad) => FindPad(pad, out IRotatingFrame _, out Vector3 _, out Vector3 _, out Vector3 _);

	/// Sets a craft down on a pad, moving with it. False if the pad isn't ready, with the craft left where it was
	public static bool PutOnPad(Ship craft, string pad)
	{
		if (!FindPad(pad, out IRotatingFrame frame, out Vector3 point, out Vector3 up, out Vector3 forward))
		{
			return false;
		}
		Vector3 at = point + up * PadDrop;
		craft.TeleportTo(at, frame.VelocityAt(at), Quaternion.LookRotation(forward, up));
		craft.Rigidbody.angularVelocity = frame.AngularVelocity;
		Physics.SyncTransforms();
		Report = $"on {pad}";
		return true;
	}

	/// Stands the astronaut on a pad, a few paces off the nose of a craft on it, facing it
	public static bool PutAstronautOnPad(string pad)
	{
		PlayerController player = GameWorld.CurrentOrScene.Player;
		if (!player || !FindPad(pad, out IRotatingFrame frame, out Vector3 point, out Vector3 up, out Vector3 forward))
		{
			return false;
		}
		Vector3 at = point + forward * 14 + Vector3.Cross(up, forward) * 3;
		if (Physics.Raycast(at + up * 50, -up, out RaycastHit hit, 100, ~0, QueryTriggerInteraction.Ignore))
		{
			at = hit.point;
		}
		PutPlayer(player, at + up * 1.1f, Quaternion.LookRotation(-forward, up), frame.VelocityAt);
		Physics.SyncTransforms();
		Report = $"on {pad}";
		return true;
	}

	// ---- Fair Weather

	private static bool FairWeatherPad(Ship ship, PlayerController player, bool placeShip, bool placePlayer)
	{
		SpinHabitat habitat = Object.FindFirstObjectByType<SpinHabitat>();
		Transform marker = habitat ? habitat.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "LandingPadMarker") : null;
		if (!habitat)
		{
			Report = "no habitat in the scene";
			return false;
		}

		Vector3 pad = habitat.PhysicsPosition(marker ? marker : habitat.transform);
		habitat.TryGetUp(pad, out Vector3 up, out _);
		Vector3 along = habitat.Axis;
		Vector3 spinward = Vector3.Cross(habitat.Axis, -up).normalized;
		if (placeShip)
		{
			Vector3 shipPos = pad + up * 7;
			ship.TeleportTo(shipPos, habitat.VelocityAt(shipPos), Quaternion.LookRotation(spinward, up));
			ship.Rigidbody.angularVelocity = habitat.AngularVelocity;
		}

		if (placePlayer)
		{
			PutPlayer(player, pad + along * 18 + up * 2, Quaternion.LookRotation(-along, up), habitat.VelocityAt);
		}
		Physics.SyncTransforms();
		Report = "on Fair Weather's pad";
		return true;
	}

	/// How far round a cell's middle to look for ground, how far apart the rings are, and how high the rays start (m)
	private const float RingSearch = 120, RingStep = 3, RingRayFrom = 400;

	/// The steepest ground to stand on (degrees), how far over the water it must be (m), and the astronaut's capsule (m)
	private const float RingSteepest = 30, RingAboveWater = 0.5f, CapsuleLow = 0.7f, CapsuleHigh = 1.7f, CapsuleRadius = 0.4f, RingStand = 1.1f;

	/// Fair Weather's cells, read once
	private static Layout.WorldCells _ringCells;

	/// Sets the astronaut down at the nearest place to the middle of a ring cell ("ring-cell-N"), ring by ring: dry by the plan,
	/// which keeps off the canal, the ways and the walls, and on ground with nothing standing on it
	private static bool RingCell(PlayerController player, string site)
	{
		SpinHabitat habitat = Object.FindFirstObjectByType<SpinHabitat>();
		CelestialBody body = habitat ? habitat.GetComponent<CelestialBody>() : null;
		string path = GameAssets.Data("Assets/Generated/Layout/Fair Weather Cells.bytes");
		if (!body || !System.IO.File.Exists(path) || !int.TryParse(site.Substring("ring-cell-".Length), out int cell))
		{
			Report = $"no cell number in '{site}', or Fair Weather's cells aren't made";
			return false;
		}
		_ringCells ??= Layout.WorldCells.FromBytes(System.IO.File.ReadAllBytes(path));
		if (cell < 0 || cell >= _ringCells.Count)
		{
			Report = $"no ring cell {cell}: 0 to {_ringCells.Count - 1}";
			return false;
		}

		Layout.ISurface surface = Layout.LayoutSurfaces.For(body.bodyName);
		Layout.ClaimRules rules = Layout.ClaimRules.Load(body.bodyName);
		Dictionary<int, Layout.CellPlan> plans = new Dictionary<int, Layout.CellPlan>();
		using Layout.CellPack.Reader reader = new Layout.CellPack.Reader(GameAssets.Data("Assets/Generated/Layout/Fair Weather Cells Plan.pack"), surface);
		Vector3 seed = _ringCells.Seeds[cell];
		for (float r = 0; r <= RingSearch; r += RingStep)
		{
			int steps = r <= 0 ? 1 : Mathf.CeilToInt(2 * Mathf.PI * r / RingStep);
			for (int k = 0; k < steps; k++)
			{
				float a = k * 2 * Mathf.PI / steps;
				Vector3 point = surface.ToWorld(seed, new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r);
				int here = _ringCells.CellAt(point);
				if (!plans.TryGetValue(here, out Layout.CellPlan plan))
				{
					plans[here] = plan = reader.Read(here);
				}
				if (rules.Allows(plan, point, Layout.Occupant.Building) && RingGround(habitat, surface, point, out Vector3 ground, out Vector3 up))
				{
					surface.Frame(seed, out Vector3 east, out Vector3 _);
					Vector3 forward = Vector3.ProjectOnPlane(habitat.PhysicsRotation * east, up);
					PutPlayer(player, ground + up * RingStand, Quaternion.LookRotation(forward, up), habitat.VelocityAt);
					Physics.SyncTransforms();
					Report = $"on Fair Weather, ring cell {cell}";
					return true;
				}
			}
		}
		Report = $"no safe ground near ring cell {cell}";
		return false;
	}

	/// Whether the first thing a ray down meets is the ground itself, over the water and not too steep, with room to stand
	private static bool RingGround(SpinHabitat habitat, Layout.ISurface surface, Vector3 point, out Vector3 ground, out Vector3 up)
	{
		ground = Vector3.zero;
		up = habitat.PhysicsRotation * surface.Up(point);
		Vector3 top = habitat.ToWorld(surface.At(surface.Foot(point), RingRayFrom));
		if (!Physics.Raycast(top, -up, out RaycastHit hit, RingRayFrom + 100, ~0, QueryTriggerInteraction.Ignore) || !IsRingGround(hit.collider)
			|| Vector3.Angle(hit.normal, up) > RingSteepest || surface.Level(habitat.ToLocal(hit.point)) < FairWeather.GroundSpace.Ring.WaterLevel + RingAboveWater)
		{
			return false;
		}
		int count = Physics.OverlapCapsuleNonAlloc(hit.point + up * CapsuleLow, hit.point + up * CapsuleHigh, CapsuleRadius, Overlaps, ~0, QueryTriggerInteraction.Ignore);
		for (int i = 0; i < count; i++)
		{
			if (!IsRingGround(Overlaps[i]))
			{
				return false;
			}
		}
		ground = hit.point;
		return count < Overlaps.Length;
	}

	/// The ring's ground is FairWeatherTerrain's chunks
	private static bool IsRingGround(Collider collider) => collider.name.StartsWith("Terrain_");

	// ---- Humble Abode's ground

	/// The steepest ground a site takes (degrees): Humble Abode's hills near the elevator are 10-12 degrees at their
	/// gentlest, and the ship parks and the ladder fits on that
	private const float MaxSlope = 12;

	private delegate bool GroundFinder(CelestialBody body, out Vector3 point, out Vector3 up, out Vector3 forward);

	/// Whether this placement parks the ship on the elevator's pad and sets only the astronaut at the site
	private static bool _parkOnPad;

	/// The ship parked on flat, clear ground found by the finder, the astronaut a few paces off its nose
	private static bool OnGround(Ship ship, PlayerController player, bool placeShip, bool placePlayer, GroundFinder find, string where)
	{
		CelestialBody body = Body("Humble Abode");
		if (!body || !find(body, out Vector3 ground, out Vector3 up, out Vector3 forward))
		{
			if (Report == "")
			{
				Report = $"couldn't find {where}";
			}
			return false;
		}

		IRotatingFrame frame = RotatingFrame.Of(body);
		Vector3 Velocity(Vector3 point) => frame != null ? frame.VelocityAt(point) : body.VelocityAt(point);
		if (placeShip && _parkOnPad)
		{
			_parkOnPad = false;
			if (!OnGround(ship, player, true, false, ElevatorPad, SpaceElevator.PadName))
			{
				return false;
			}
			placeShip = false;
		}
		if (placeShip)
		{
			Vector3 shipPos = ground + up * 4;
			ship.TeleportTo(shipPos, Velocity(shipPos), Quaternion.LookRotation(forward, up));
			ship.Rigidbody.angularVelocity = frame != null ? frame.AngularVelocity : Vector3.zero;
		}

		if (placePlayer)
		{
			Vector3 side = Vector3.Cross(up, forward);
			Vector3 at = placeShip ? ground + forward * 14 + side * 3 : ground;
			if (Physics.Raycast(at + up * 50, -up, out RaycastHit hit, 100, ~0, QueryTriggerInteraction.Ignore))
			{
				at = hit.point;
			}
			PutPlayer(player, at + up * 1.1f, Quaternion.LookRotation(-forward, up), Velocity);
		}

		Physics.SyncTransforms();
		Report = $"on {where}, {(ground - body.Position).magnitude - body.radius:F0} m above sea level";
		return true;
	}

	/// The pilot town's graded path, east of its buildings
	private static bool TownPath(CelestialBody body, out Vector3 point, out Vector3 up, out Vector3 forward)
	{
		point = up = forward = Vector3.zero;
		PilotTown town = PilotTown.Instance;
		if (!town || !town.Built)
		{
			Report = "the pilot town isn't built yet (a second or two after load)";
			return false;
		}

		// The town's buildings hang from the planet, not the town's own object: find them by their shader
		Renderer buildings = null;
		foreach (MeshRenderer r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
		{
			if (!r.sharedMaterial || r.sharedMaterial.shader.name != "HumbleAbode/Structure")
			{
				continue;
			}
			if (!buildings || r.bounds.size.sqrMagnitude > buildings.bounds.size.sqrMagnitude)
			{
				buildings = r;
			}
		}

		Vector3 centre = buildings ? buildings.bounds.center : town.transform.position;
		Vector3 radial = (centre - body.Position).normalized;
		Vector3 east = Vector3.Cross(body.transform.up, radial).normalized;
		return FlatClear(body, centre + east * 70, east, 0, 60, out point, out up, out forward);
	}

	/// The middle of a landing pad, the ship's nose towards the place it serves (built on request: a second or two)
	private static bool PadSpot(CelestialBody body, string site, out Vector3 point, out Vector3 up, out Vector3 forward)
	{
		point = up = forward = Vector3.zero;
		SettlementStreamer streamer = SettlementStreamer.Instance;
		if (!streamer || streamer.Pads == null)
		{
			Report = "the landing pads aren't planned yet (a few seconds after load)";
			return false;
		}

		PadPlan pad = streamer.FindPad(site);
		if (pad == null)
		{
			Report = $"no pad '{site}': " + string.Join(", ", streamer.Pads.ConvertAll(x => x.site));
			return false;
		}

		Settlement built = streamer.RequestPad(site);
		if (!built || !built.Built)
		{
			Report = built && built.Failed ? built.Report : $"{pad.name} is building; place again in a few seconds";
			return false;
		}

		Vector3 world = body.transform.TransformPoint(pad.Centre);
		Vector3 heading = body.transform.TransformDirection(pad.North);
		return FlatClear(body, world, heading, 0, 4, out point, out up, out forward);
	}

	/// The space elevator's own pad (its site name, as LandingPads.SiteOf names it)
	private const string ElevatorPadSite = "pad-space-elevator";

	/// The middle of the Space Elevator Pad, the ship's nose towards the station
	private static bool ElevatorPad(CelestialBody body, out Vector3 point, out Vector3 up, out Vector3 forward)
	{
		point = up = forward = Vector3.zero;
		SpaceElevator elevator = SpaceElevator.Instance;
		if (!elevator || !elevator.Built || elevator.Pad == null)
		{
			Report = !elevator || !elevator.Built ? "the elevator isn't built yet" : "the elevator has no pad (no Landing Pad kit baked)";
			return false;
		}

		Vector3 world = body.transform.TransformPoint(elevator.Pad.Centre);
		Vector3 heading = body.transform.TransformDirection(elevator.Pad.North);
		return FlatClear(body, world, heading, 0, 4, out point, out up, out forward);
	}

	/// Beside the middle of a settlement's main lane (built on request if it isn't yet: a few seconds)
	private static bool SettlementLane(CelestialBody body, string place, out Vector3 point, out Vector3 up, out Vector3 forward)
	{
		point = up = forward = Vector3.zero;
		SettlementStreamer streamer = SettlementStreamer.Instance;
		if (!streamer || !streamer.Ready)
		{
			Report = "the settlements aren't ready yet";
			return false;
		}

		Settlement settlement = streamer.Request(place);
		if (!settlement || !settlement.Built)
		{
			Report = settlement && settlement.Failed ? settlement.Report : $"{place} is building; place again in a few seconds";
			return false;
		}

		foreach (SettlementPatchData data in settlement.Patches)
		{
			foreach (SettlementWay way in data.patch.ways)
			{
				if (!way.main || way.bed == null || way.bed.Count < 4)
				{
					continue;
				}
				Vector3 mid = way.bed[way.bed.Count / 2];
				Vector3 next = way.bed[way.bed.Count / 2 + 1];
				PatchFrame frame = data.patch.frame;
				Vector3 local = frame.Point(mid.x, mid.y, mid.z);
				Vector3 along = frame.Point(next.x, next.y, next.z) - local;
				Vector3 world = body.transform.TransformPoint(local);
				Vector3 heading = body.transform.TransformDirection(along).normalized;
				return FlatClear(body, world, heading, 0, 60, out point, out up, out forward);
			}
		}

		Report = $"{place} has no lane";
		return false;
	}

	/// In view of a ruin (RuinPlans): the plan's spot to stand, facing the ruin, once it's built
	private static bool RuinSpot(CelestialBody body, string site, out Vector3 point, out Vector3 up, out Vector3 forward)
	{
		point = up = forward = Vector3.zero;
		RuinStreamer streamer = RuinStreamer.Instance;
		if (!streamer || !streamer.Ready)
		{
			Report = "the ruins aren't ready yet";
			return false;
		}

		PlannedRuin plan = streamer.Plans.Find(site);
		if (plan == null)
		{
			Report = $"no ruin '{site}': " + string.Join(", ", streamer.Plans.ruins.ConvertAll(r => r.Site));
			return false;
		}
		RuinStreamer.Ruin ruin = streamer.Request(site);
		if (ruin == null || !ruin.Built)
		{
			Report = ruin != null && ruin.Failed ? ruin.Report : $"{plan.name} is building; place again in a second or two";
			return false;
		}

		Vector3 at = body.transform.TransformPoint(plan.ToPlanet(plan.visit));
		Vector3 mark = body.transform.TransformPoint(plan.ToPlanet(plan.mark));
		Vector3 radial = (at - body.Position).normalized;
		// Forward away from the ruin, as the astronaut is set facing back along it (towards the ship, or the ruin)
		Vector3 heading = Vector3.ProjectOnPlane(at - mark, radial).normalized;
		return FlatClear(body, at, heading, 0, 40, out point, out up, out forward);
	}

	/// The seams between Humble Abode's collider tiles lie on these great circles (in the planet's frame): the cube
	/// faces' middles (the three axis planes) and their edges (the six diagonal planes)
	private static readonly Vector3[] SeamPlanes =
		{
			Vector3.right, Vector3.up, Vector3.forward,
			new Vector3(1, 1, 0).normalized, new Vector3(1, -1, 0).normalized, new Vector3(0, 1, 1).normalized,
			new Vector3(0, 1, -1).normalized, new Vector3(1, 0, 1).normalized, new Vector3(1, 0, -1).normalized,
		};

	/// The seam the terrain-seam site found, in the planet's frame (PlanetRotation's ToLocal, metres): a point on the
	/// ground on it, and the direction across it, towards the far tile
	public static Vector3 SeamLocal { get; private set; }
	public static Vector3 SeamAcross { get; private set; }

	/// Beside a seam between two of Humble Abode's collider tiles, the one nearest the elevator's base with dry ground
	/// no steeper than MaxSlope and nothing standing on it for 14 m either side, in the ship's lane and in a walking lane
	/// 16 m beside it: the ship on the seam, its nose across it. Trees' colliders are only made near the
	/// player, so a test that finds its lane blocked once there asks again (the search then skips that spot)
	/// The world layout's cells (Layout.WorldCells), read once
	private static Layout.WorldCells _layoutCells;

	/// The world layout's cells, or null if they aren't made
	public static Layout.WorldCells LayoutCells()
	{
		string path = GameAssets.Data("Assets/Generated/Layout/Humble Abode Cells.bytes");
		if (_layoutCells == null && System.IO.File.Exists(path))
		{
			_layoutCells = Layout.WorldCells.FromBytes(System.IO.File.ReadAllBytes(path));
		}
		return _layoutCells;
	}

	/// The ground at the middle of a world layout cell ("layout-cell-N"), facing north
	private static bool LayoutCell(CelestialBody body, string site, out Vector3 point, out Vector3 up, out Vector3 forward)
	{
		point = up = forward = Vector3.zero;
		IRotatingFrame frame = RotatingFrame.Of(body);
		if (frame == null || !int.TryParse(site.Substring("layout-cell-".Length), out int cell))
		{
			Report = $"no cell number in '{site}', or Humble Abode isn't turning";
			return false;
		}
		LayoutCells();
		if (_layoutCells == null || cell < 0 || cell >= _layoutCells.Count)
		{
			Report = _layoutCells == null ? "the world layout's cells aren't made (the World Layout window)" : $"no cell {cell}";
			return false;
		}
		Vector3 local = _layoutCells.Seeds[cell].normalized;
		Vector3 radial = frame.PhysicsRotation * local;
		Vector3 top = frame.ToWorld(local * (body.radius + 1000));
		if (!Physics.Raycast(top, -radial, out RaycastHit hit, 2000, ~0, QueryTriggerInteraction.Ignore))
		{
			Report = $"no ground under cell {cell}";
			return false;
		}
		point = hit.point;
		up = radial;
		forward = Vector3.ProjectOnPlane(frame.PhysicsRotation * Vector3.up, up).normalized;
		return true;
	}

	/// Among the trees of the best cell of a kind of wood ("wood-oak"); on the cell's middle until the wood has been built
	/// round the camera, so call again once it has
	private static bool WoodSpot(CelestialBody body, string site, out Vector3 point, out Vector3 up, out Vector3 forward)
	{
		int cell = Layout.LayoutWoods.SiteCell(site.Substring("wood-".Length));
		if (!LayoutCell(body, $"layout-cell-{cell}", out point, out up, out forward))
		{
			return false;
		}
		IRotatingFrame frame = RotatingFrame.Of(body);
		if (Layout.LayoutWoods.For(body) && Layout.LayoutWoods.For(body).StandIn(cell, out Vector3 spot))
		{
			Vector3 radial = frame.PhysicsRotation * spot.normalized;
			if (Physics.Raycast(frame.ToWorld(spot.normalized * (body.radius + 1000)), -radial, out RaycastHit hit, 2000, ~0, QueryTriggerInteraction.Ignore))
			{
				point = hit.point;
				up = radial;
			}
		}
		return true;
	}

	/// The bed in front of a railway portal ("tunnel-portal-N"), facing it
	private static bool TunnelPortal(CelestialBody body, string site, out Vector3 point, out Vector3 up, out Vector3 forward)
	{
		point = up = forward = Vector3.zero;
		IRotatingFrame frame = RotatingFrame.Of(body);
		System.Collections.Generic.List<Layout.PadEdit> portals = new System.Collections.Generic.List<Layout.PadEdit>(Layout.LayoutGround.PortalsOf(body));
		if (frame == null || !int.TryParse(site.Substring("tunnel-portal-".Length), out int number) || number < 0 || number >= portals.Count)
		{
			Report = $"no portal '{site}': there are {portals.Count}";
			return false;
		}
		Layout.PadEdit portal = portals[number];
		Vector3 local = (portal.centre - portal.forward * 30).normalized;
		up = frame.PhysicsRotation * local;
		point = frame.ToWorld(local * (body.radius + portal.height + 0.3f));
		forward = frame.PhysicsRotation * portal.forward;
		return true;
	}

	private static bool SeamSpot(CelestialBody body, out Vector3 point, out Vector3 up, out Vector3 forward)
	{
		point = up = forward = Vector3.zero;
		CelestialBodyGenerator generator = body.GetComponentInChildren<CelestialBodyGenerator>();
		IRotatingFrame frame = RotatingFrame.Of(body);
		if (!generator || !generator.TerrainReady || frame == null)
		{
			Report = "Humble Abode's collider isn't made yet";
			return false;
		}

		PlanetSites sites = generator.body && generator.body.shape ? generator.body.shape.sites : null;
		Vector3 start = sites && sites.TryGet(SpaceElevator.SiteName, out PlanetSite site) ? site.direction.normalized : Vector3.up;
		float radius = body.radius;
		float sea = generator.GetOceanRadius();
		foreach (Vector3 n in SeamPlanes.OrderBy(p => Mathf.Abs(Vector3.Dot(p, start))))
		{
			Vector3 nearest = Vector3.ProjectOnPlane(start, n).normalized;
			Vector3 along = Vector3.Cross(n, nearest);
			for (float s = 0; s <= 4000; s += 20)
			{
				foreach (float side in new[] { s, -s })
				{
					float angle = side / radius;
					Vector3 q = nearest * Mathf.Cos(angle) + along * Mathf.Sin(angle);
					// Off the elevator's terrace, whose shoulder's crease would jolt a walker as much as a seam could
					if (Vector3.Angle(q, start) * Mathf.Deg2Rad * radius < 400)
					{
						continue;
					}
					float step = 30 / radius;
					int before = CelestialBodyGenerator.TileOf(q - n * step), after = CelestialBodyGenerator.TileOf(q + n * step);
					if (before == after)
					{
						continue;
					}
					// Across from the tile it starts in to the other
					if (SeamLane(body, frame, q, n, along, 0, sea, out Vector3 ground, out Vector3 normal) && SeamLane(body, frame, q, n, along, 16, sea, out _, out _))
					{
						SeamLocal = frame.ToLocal(ground);
						SeamAcross = n;
						up = frame.PhysicsRotation * q;
						forward = Vector3.ProjectOnPlane(frame.PhysicsRotation * n, up).normalized;
						point = ground;
						return true;
					}
					if (s == 0)
					{
						break;
					}
				}
			}
		}

		Report = "no flat, clear, dry seam between the collider's tiles within 4 km of the elevator";
		return false;
	}

	/// A lane across a seam (lateral metres along it from q), checked every 2 m from 14 m before to 14 m after: the
	/// planet's own collider under it (no settlement, no hole), above the sea, gentle and smooth (no crease of over 4
	/// degrees, which would jolt a walker as a catch on the seam would), nothing standing on it. The world point where
	/// the lane's middle meets the ground
	private static bool SeamLane(CelestialBody body, IRotatingFrame frame, Vector3 q, Vector3 across, Vector3 along, float lateral, float sea,
		out Vector3 ground, out Vector3 normal)
	{
		ground = normal = Vector3.zero;
		Ship ship = Ship.Main;
		float radius = body.radius;
		Vector3 first = Vector3.zero;
		for (float a = -14; a <= 14; a += 2)
		{
			Vector3 local = (q + across * (a / radius) + along * (lateral / radius)).normalized;
			Vector3 radial = frame.PhysicsRotation * local;
			Vector3 top = frame.ToWorld(local * (radius + 1000));
			if (!Physics.Raycast(top, -radial, out RaycastHit hit, 2000, ~0, QueryTriggerInteraction.Ignore) || !CelestialBodyGenerator.IsTerrain(hit.collider))
			{
				return false;
			}
			if ((hit.point - body.Position).magnitude < sea + 2 || Vector3.Angle(hit.normal, radial) > MaxSlope)
			{
				return false;
			}
			// The ground's own normal in the planet's frame, so the lanes' samples compare across the turning planet
			Vector3 surface = Quaternion.Inverse(frame.PhysicsRotation) * hit.normal;
			if (first == Vector3.zero)
			{
				first = surface;
			}
			else if (Vector3.Angle(first, surface) > 4)
			{
				return false;
			}
			foreach (Collider c in Overlaps.Take(Physics.OverlapSphereNonAlloc(hit.point + radial * 4.5f, 3.5f, Overlaps, ~0, QueryTriggerInteraction.Ignore)))
			{
				if (CelestialBodyGenerator.IsTerrain(c) || (ship && c.transform.IsChildOf(ship.transform)) || c.GetComponentInParent<PlayerController>())
				{
					continue;
				}
				return false;
			}
			if (a == 0)
			{
				ground = hit.point;
				normal = hit.normal;
			}
		}

		return true;
	}

	/// Beside the space elevator's base, just past the end of its ramp, where the wild leaves a clearing
	private static bool ElevatorClearing(CelestialBody body, out Vector3 point, out Vector3 up, out Vector3 forward)
	{
		point = up = forward = Vector3.zero;
		SpaceElevator elevator = SpaceElevator.Instance;
		if (!elevator || !elevator.Built)
		{
			Report = "the elevator isn't built yet";
			return false;
		}

		Vector3 radial = (elevator.DockWorld - body.Position).normalized;
		// The ramp reaches about 109 m from the axis; the clearing goes 20 m past its reach
		float fromAxis = 118;
		// On the elevator's baked site, its flat terrace: north of the base, just inside the terrace's edge
		CelestialBodyGenerator generator = body.GetComponentInChildren<CelestialBodyGenerator>();
		PlanetSites sites = generator && generator.body && generator.body.shape ? generator.body.shape.sites : null;
		if (sites && sites.TryGet(SpaceElevator.SiteName, out PlanetSite site))
		{
			radial = body.transform.TransformDirection(site.direction).normalized;
			fromAxis = site.needs.radius - 7;
		}
		Vector3 east = Vector3.Cross(body.transform.up, radial).normalized;
		Vector3 north = Vector3.Cross(radial, east);
		return FlatClear(body, body.Position + radial * body.radius + north * fromAxis, north, 0, 60, out point, out up, out forward);
	}

	/// A clearing near the middle of the land-use map's forest region nearest the elevator
	private static bool Forest(CelestialBody body, out Vector3 point, out Vector3 up, out Vector3 forward)
	{
		point = up = forward = Vector3.zero;
		SpaceElevator elevator = SpaceElevator.Instance;
		LandUseMap map = LandUseMap.Load();
		if (!elevator || !elevator.Built || map == null)
		{
			Report = !elevator || !elevator.Built ? "the elevator isn't built yet" : "no land-use map";
			return false;
		}

		Vector3 toElevator = Quaternion.Inverse(body.transform.rotation) * (elevator.DockWorld - body.Position).normalized;
		LandUseRegion nearest = null;
		foreach (LandUseRegion region in map.regions)
		{
			if (region.Use == LandUse.Forest && (nearest == null || Vector3.Dot(region.site, toElevator) > Vector3.Dot(nearest.site, toElevator)))
			{
				nearest = region;
			}
		}
		if (nearest == null)
		{
			Report = "no forest on the land-use map";
			return false;
		}
		Vector3 radial = body.transform.rotation * nearest.site;
		Vector3 east = Vector3.Cross(body.transform.up, radial).normalized;
		return FlatClear(body, body.Position + radial * body.radius, east, 0, 120, out point, out up, out forward);
	}

	/// The nearest clear ground to a spot: a widening spiral of rays down from above, taking the first hit on the
	/// planet's own ground (not a tree, the town's buildings, the elevator or the ship) no steeper than MaxSlope and
	/// with nothing standing in the ship's space above it. (Not the flattest: the flattest spot by the town is on the
	/// town's own graded ground, where the ship rocks and never parks; a to-do bug.) On an 11 degree slope the ship
	/// creeps for up to half a minute before it parks
	private static bool FlatClear(CelestialBody body, Vector3 near, Vector3 heading, float fromRadius, float toRadius,
		out Vector3 point, out Vector3 up, out Vector3 forward)
	{
		point = up = forward = Vector3.zero;
		Ship ship = Ship.Main;
		for (float r = fromRadius; r <= toRadius; r += 2)
		{
			int steps = r <= 0 ? 1 : Mathf.CeilToInt(2 * Mathf.PI * r / 3);
			for (int k = 0; k < steps; k++)
			{
				float a = k * 2 * Mathf.PI / steps;
				Vector3 radial = (near - body.Position).normalized;
				Vector3 side = Vector3.Cross(radial, heading).normalized;
				Vector3 spot = near + (heading * Mathf.Cos(a) + side * Mathf.Sin(a)) * r;
				Vector3 localUp = (spot - body.Position).normalized;
				if (!Physics.Raycast(spot + localUp * 400, -localUp, out RaycastHit hit, 800, ~0, QueryTriggerInteraction.Ignore))
				{
					continue;
				}
				if (hit.rigidbody && hit.rigidbody != body.GetComponent<Rigidbody>())
				{
					continue;
				}
				if (Vector3.Angle(hit.normal, localUp) > MaxSlope)
				{
					continue;
				}
				// Nothing standing in the space the ship takes: a ball from 1.5 m above the ground to 13.5 m (ground no
				// steeper than MaxSlope rises about 1.3 m across its 6 m radius, so the ground itself isn't counted)
				bool clear = true;
				foreach (Collider c in Overlaps.Take(Physics.OverlapSphereNonAlloc(hit.point + localUp * 7.5f, 6, Overlaps, ~0, QueryTriggerInteraction.Ignore)))
				{
					if (ship && c.transform.IsChildOf(ship.transform))
					{
						continue;
					}
					if (c.GetComponentInParent<PlayerController>())
					{
						continue;
					}
					clear = false;
					break;
				}

				if (!clear)
				{
					continue;
				}
				point = hit.point;
				up = localUp;
				forward = Vector3.ProjectOnPlane(heading, localUp).normalized;
				return true;
			}
		}

		Report = "no flat, clear ground found near the site";
		return false;
	}

	// ---- in space

	private static bool ElevatorDock(Ship ship, bool placeShip)
	{
		NavTarget dock = NavTargets.Dock;
		if (dock == null || !dock.TryGetHold(out Vector3 hold, out Vector3 velocity, out _, out Vector3 up))
		{
			Report = "the elevator's dock isn't there yet";
			return false;
		}

		if (placeShip)
		{
			Vector3 facing = dock.TryGetHoldFacing(out Vector3 f) ? f : Vector3.ProjectOnPlane(dock.Position - hold, up).normalized;
			ship.TeleportTo(hold, velocity, Quaternion.LookRotation(facing, up));
			IRotatingFrame frame = RotatingFrame.Of(dock.Body);
			ship.Rigidbody.angularVelocity = frame != null ? frame.AngularVelocity : Vector3.zero;
		}

		Physics.SyncTransforms();
		Report = $"holding {DockTarget.HoldOut:F0} m off the elevator's airlock";
		return true;
	}

	private static bool Orbit(Ship ship, bool player)
	{
		CelestialBody body = Body("Humble Abode");
		OrbitTeleport teleport = ship.GetComponent<OrbitTeleport>();
		if (!body || !teleport)
		{
			Report = "no Humble Abode or no orbit teleport on the ship";
			return false;
		}

		teleport.TeleportToOrbitAround(body);
		Report = "in low orbit round Humble Abode" + (player ? " (the astronaut stays aboard)" : "");
		return true;
	}

	// ---- The world plan's seams (World.WorldCheck)

	/// The home city: Teakside, else the space elevator's city, else the first with a station
	private static World.PlanSettlement Home(World.WorldPlan plan)
	{
		return plan.settlements.FirstOrDefault(x => x.name == "Teakside") ?? plan.settlements.FirstOrDefault(x => x.elevator) ??
		       plan.settlements.FirstOrDefault(x => x.station >= 0);
	}

	private static Vector3 Dir(float x, float y, float z) => new Vector3(x, y, z).normalized;

	private static Vector3 CellDir(World.PlanCell c) => Dir(c.x, c.y, c.z);

	private static float Metres(Vector3 a, Vector3 b, float radius) => Mathf.Acos(Mathf.Clamp(Vector3.Dot(a, b), -1f, 1f)) * radius;

	/// A direction metres from another towards a third, along the great circle
	private static Vector3 Toward(Vector3 from, Vector3 to, float metres, float radius)
	{
		Vector3 t = to - from * Vector3.Dot(from, to);
		if (t.sqrMagnitude < 1e-12f)
		{
			t = Vector3.Cross(from, Vector3.up);
		}

		float angle = metres / radius;
		return (from * Mathf.Cos(angle) + t.normalized * Mathf.Sin(angle)).normalized;
	}

	/// A direction metres to the side of another, square to the way towards a third
	private static Vector3 Aside(Vector3 from, Vector3 along, float metres, float radius)
	{
		return Toward(from, from + Vector3.Cross(from, along - from).normalized, metres, radius);
	}

	private static Vector3 RailPoint(World.PlanRail rail, int i) => Dir(rail.points[3 * i], rail.points[3 * i + 1], rail.points[3 * i + 2]);

	/// The rail point nearest a direction (on open track only, if asked): the rail, its index and distance (m)
	private static (World.PlanRail Rail, int Index, float Metres) NearestRail(World.WorldPlan plan, Vector3 to, bool open)
	{
		(World.PlanRail, int, float) best = (null, -1, float.MaxValue);
		foreach (World.PlanRail rail in plan.rails)
		{
			if (rail.points == null)
			{
				continue;
			}

			for (int i = 0; i < rail.points.Length / 3; i++)
			{
				if (open && (rail.segs == null || i >= rail.segs.Length || rail.segs[i] != 'S'))
				{
					continue;
				}

				float m = Metres(RailPoint(rail, i), to, plan.radius);
				if (m < best.Item3)
				{
					best = (rail, i, m);
				}
			}
		}

		return best;
	}

	/// A point metres along a rail from an index (either way, kept on the line), and the step that got there
	private static Vector3 AlongRail(World.PlanRail rail, int i, int steps)
	{
		int n = rail.points.Length / 3;
		return RailPoint(rail, Mathf.Clamp(i + steps, 0, n - 1));
	}

	private static readonly System.Collections.Generic.Dictionary<string, (Vector3 Spot, Vector3 Target, string Label)> WorldPlaceCache = new();

	/// One of the world check's places in the plan: where to stand and what to look at (unit directions in the planet's
	/// frame), and what it is. Each is the nearest of its kind to the home city's station, so the set shares one sky
	/// and one trip. False if the plan isn't loaded or has none of that kind
	public static bool WorldPlace(string site, out Vector3 spot, out Vector3 target, out string label)
	{
		spot = target = Vector3.zero;
		label = "";
		World.WorldPlan plan = World.WorldStreamer.Instance ? World.WorldStreamer.Instance.Plan : null;
		if (plan == null)
		{
			return false;
		}

		if (WorldPlaceCache.TryGetValue(site, out (Vector3 Spot, Vector3 Target, string Label) cached))
		{
			(spot, target, label) = cached;
			return true;
		}

		float r = plan.radius;
		World.PlanSettlement home = Home(plan);
		if (home == null)
		{
			return false;
		}

		Vector3 homeDir = home.station >= 0 ? CellDir(plan.cells[home.station]) : Dir(home.x, home.y, home.z);
		const float Near = 6000;
		switch (site)
		{
			case "world-station":
			{
				// From beside the line 100 m out, looking along it into the station
				(World.PlanRail rail, int i, float _) = NearestRail(plan, homeDir, false);
				if (rail == null)
				{
					return false;
				}

				target = RailPoint(rail, i);
				Vector3 back = AlongRail(rail, i, i >= rail.points.Length / 6 ? -10 : 10);
				spot = Aside(back, target, 8, r);
				label = $"{home.name}'s {home.stationName ?? "station"}";
				break;
			}
			case "world-farm-rail":
			{
				// The worked field nearest home with open track within 110 m, looking at the track
				World.Use[] farms =
				{
					World.Use.Arable, World.Use.Paddies, World.Use.TeaTerraces, World.Use.Orchard, World.Use.Vineyard, World.Use.OliveGrove,
					World.Use.DatePalms, World.Use.Sheepfold, World.Use.Dairy, World.Use.RoughPasture,
				};
				float best = float.MaxValue;
				foreach (World.PlanCell c in plan.cells)
				{
					Vector3 d = CellDir(c);
					float m = Metres(d, homeDir, r);
					if (m > Near || m > best || !farms.Contains((World.Use)c.use))
					{
						continue;
					}

					(World.PlanRail rail, int i, float metres) = NearestRail(plan, d, true);
					if (rail != null && metres < 110)
					{
						best = m;
						spot = d;
						target = RailPoint(rail, i);
						label = $"{plan.useNames[c.use]} cell {c.id} beside the railway";
					}
				}

				break;
			}
			case "world-tunnel-mouth":
			{
				// A portal (open track meeting a bore), from 100 m out on the open side, beside the line
				float best = float.MaxValue;
				foreach (World.PlanRail rail in plan.rails)
				{
					if (rail.segs == null)
					{
						continue;
					}

					for (int i = 1; i < rail.segs.Length; i++)
					{
						char a = rail.segs[i - 1], b = rail.segs[i];
						if (a == b || !(a == 'S' && b == 'T' || a == 'T' && b == 'S'))
						{
							continue;
						}

						Vector3 portal = RailPoint(rail, i);
						float m = Metres(portal, homeDir, r);
						if (m < best)
						{
							best = m;
							target = portal;
							spot = Aside(AlongRail(rail, i, a == 'S' ? -10 : 10), portal, 8, r);
							label = $"rail {rail.id}'s tunnel mouth";
						}
					}
				}

				break;
			}
			case "world-ancient":
			{
				World.PlanAncient a = plan.ancients.OrderBy(x => Metres(Dir(x.x, x.y, x.z), homeDir, r)).FirstOrDefault();
				if (a == null)
				{
					return false;
				}

				target = Dir(a.x, a.y, a.z);
				spot = Toward(target, homeDir, 100, r);
				label = a.name;
				break;
			}
			case "world-river-mouth":
			{
				// Where a river meets the sea, from 120 m upstream and 40 m to the side
				float best = float.MaxValue;
				foreach (World.PlanRiver river in plan.rivers)
				{
					int n = river.points == null ? 0 : river.points.Length / 3;
					if (river.end != "sea" || n < 2)
					{
						continue;
					}

					Vector3 mouth = Dir(river.points[3 * n - 3], river.points[3 * n - 2], river.points[3 * n - 1]);
					float m = Metres(mouth, homeDir, r);
					if (m >= best)
					{
						continue;
					}

					int k = n - 1;
					while (k > 0 && Metres(Dir(river.points[3 * k], river.points[3 * k + 1], river.points[3 * k + 2]), mouth, r) < 120)
					{
						k--;
					}

					best = m;
					target = mouth;
					spot = Aside(Dir(river.points[3 * k], river.points[3 * k + 1], river.points[3 * k + 2]), mouth, 40, r);
					label = $"river {river.id}'s mouth";
				}

				break;
			}
			case "world-settlement-edge":
			{
				// The nearest other settlement's edge, from its fields
				float best = float.MaxValue;
				foreach (World.PlanCell c in plan.cells)
				{
					if (c.owner < 0 || c.ring != 0 || c.owner == home.id || c.neighbours == null)
					{
						continue;
					}

					Vector3 d = CellDir(c);
					float m = Metres(d, homeDir, r);
					if (m >= best)
					{
						continue;
					}

					foreach (int nb in c.neighbours)
					{
						World.PlanCell field = plan.cells[nb];
						if (field.owner == c.owner && field.ring > 0)
						{
							best = m;
							target = d;
							spot = CellDir(field);
							label = $"{plan.settlements.First(x => x.id == c.owner).name}'s edge";
							break;
						}
					}
				}

				break;
			}
			case "world-lake-shore":
			{
				float best = float.MaxValue;
				foreach (World.PlanCell c in plan.cells)
				{
					if (!c.Dry || c.neighbours == null)
					{
						continue;
					}

					Vector3 d = CellDir(c);
					float m = Metres(d, homeDir, r);
					if (m >= best)
					{
						continue;
					}

					foreach (int nb in c.neighbours)
					{
						if (plan.cells[nb].lake)
						{
							best = m;
							spot = d;
							target = CellDir(plan.cells[nb]);
							label = $"a lake's shore ({plan.useNames[c.use]} cell {c.id})";
							break;
						}
					}
				}

				break;
			}
			default:
				return false;
		}

		if (spot == Vector3.zero)
		{
			return false;
		}

		WorldPlaceCache[site] = (spot, target, label);
		return true;
	}

	/// The astronaut at a world place's spot, facing what it looks at
	private static bool WorldSpot(CelestialBody body, string site, out Vector3 point, out Vector3 up, out Vector3 forward)
	{
		point = up = forward = Vector3.zero;
		if (!WorldPlace(site, out Vector3 spot, out Vector3 target, out string label))
		{
			Report = $"no {site} in the world plan (or it isn't loaded yet)";
			return false;
		}

		up = World.PlanetPose.DirectionToPhysics(body, spot).normalized;
		Vector3 top = World.PlanetPose.ToPhysics(body, spot * (body.radius + 2000));
		if (!Physics.Raycast(top, -up, out RaycastHit hit, 4000, ~0, QueryTriggerInteraction.Ignore))
		{
			Report = $"no ground at {site}";
			return false;
		}

		point = hit.point;
		Vector3 at = World.PlanetPose.ToPhysics(body, target * body.radius);
		forward = Vector3.ProjectOnPlane(at - point, up).normalized;
		if (forward.sqrMagnitude < 0.5f)
		{
			forward = Vector3.ProjectOnPlane(body.transform.up, up).normalized;
		}

		Report = label;
		return true;
	}

	private static bool DeepSpace(Ship ship, bool player)
	{
		CelestialBody body = Body("Humble Abode");
		CelestialBody sun = Object.FindObjectsByType<CelestialBody>(FindObjectsSortMode.None).FirstOrDefault(b => b.bodyType == CelestialBody.BodyType.Sun);
		if (!body || !sun)
		{
			Report = "no Humble Abode or sun";
			return false;
		}

		// Straight up out of the planet's orbital plane, moving with the planet: nothing to hit for a long while
		Vector3 normal = Vector3.Cross(body.Position - sun.Position, body.Velocity).normalized;
		Vector3 at = body.Position + normal * 200_000;
		ship.TeleportTo(at, body.Velocity, Quaternion.LookRotation(Vector3.Cross(normal, body.Velocity).normalized, normal));
		ship.Rigidbody.angularVelocity = Vector3.zero;
		Physics.SyncTransforms();
		Report = "200 km above Humble Abode's orbital plane" + (player ? " (the astronaut stays aboard)" : "");
		return true;
	}

	/// Stands the astronaut on the ground behind a parked craft, facing it: for the shuttle, at the foot of its stair
	public static void StandBehind(Ship craft)
	{
		PlayerController player = GameWorld.CurrentOrScene.Player;
		Vector3 up = craft.Rigidbody.rotation * Vector3.up;
		Vector3 forward = craft.Rigidbody.rotation * Vector3.forward;
		Vector3 at = craft.Rigidbody.position - forward * BehindCraft;
		if (Physics.Raycast(at + up * 10, -up, out RaycastHit hit, 30, ~0, QueryTriggerInteraction.Ignore))
		{
			at = hit.point;
		}
		PutPlayer(player, at + up * 1.1f, Quaternion.LookRotation(forward, up), craft.VelocityAt);
		Physics.SyncTransforms();
	}

	/// How far behind a craft's middle StandBehind puts the astronaut (m): past the shuttle's stair
	private const float BehindCraft = 7.6f;

	private static void PutPlayer(PlayerController player, Vector3 position, Quaternion rotation, System.Func<Vector3, Vector3> velocityAt)
	{
		player.transform.SetPositionAndRotation(position, rotation);
		player.Rigidbody.position = position;
		player.Rigidbody.rotation = rotation;
		player.SetVelocity(velocityAt(position));
	}
}
