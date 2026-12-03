using System.Collections.Generic;
using GeometryNodes;
using UnityEngine;

namespace Layout
{
	/// What a settlement's hero is built as: one of the town builder's solarpunk civic buildings (CivicGraphs), the energy gardens'
	/// wind turbine, a harbour light, or a great tree
	public enum HeroForm : byte
	{
		CivicHall,
		Pavilion,
		Lookout,
		Boathouse,
		Fountain,
		Sculpture,
		HarbourLight,
		WindTurbine,
		GreatTree,
		Observatory,
		Shelter,

		/// A small plain building beside a landmark or a relic: a lighthouse keeper's hut, a gantry's shed
		Hut,

		/// The capital's arcology, standing in its towers' cell in place of the sky towers (Arcology below)
		Arcology,
	}

	/// Each settlement's hero (WorldSpecialPlaces: "one thing that answers 'why am I here?'"), built in the cell at the settlement's
	/// middle as the game reads it: a city's downtown its civic hall, a town's market hall a smaller hall, its clock tower the
	/// lookout, its bridge house the boathouse at the river, a harbour light by the sea, a village's mill a fountain (no longer the wind turbine), its chapel
	/// the domed pavilion, its great tree an oak grown large, its well the fountain. Each stands where the cell has room for it clear
	/// of the streets, as near the place's middle as it fits, facing the nearest street; it takes over the plots under it, so no house
	/// is built there (TownPlanner reads the plots after), and stands on a pad levelled at the mean of the ground under it
	public static class Heroes
	{
		/// Each form's graph (under Assets/GeometryNodes), the footprint it's designed for (m, width along the front and depth), and
		/// the least share of it that still reads (a civic building shrinks to fit, to three quarters)
		private static readonly (string graph, Vector2 size, float least)[] Forms =
		{
			("Buildings/Civic/Civic Hall", new Vector2(43, 26), 0.75f),
			("Buildings/Civic/Pavilion", new Vector2(13, 14.5f), 1),
			("Buildings/Civic/Lookout", new Vector2(11, 11), 1),
			("Buildings/Civic/Boathouse", new Vector2(9.5f, 21), 1),
			("Buildings/Civic/Fountain", new Vector2(9.5f, 9.5f), 1),
			("Buildings/Civic/Sculpture", new Vector2(7, 7), 1),
			("Landmarks/Harbour Light", new Vector2(8, 8), 1),
			("City/Wind Turbine", new Vector2(10, 10), 1),
			("Trees/Oak", new Vector2(14, 14), 1),
			("Buildings/Civic/Observatory", new Vector2(14, 16), 1),
			("Buildings/Civic/Shelter", new Vector2(10, 8), 1),
			("World/Crops/Keeper Hut", new Vector2(7, 5), 1),
			("Landmarks/Arcology", new Vector2(236, 236), 1),
		};

		/// The great tree's height and the ancient tree's (m): an oak by a lane is 13
		private const float GreatTreeHeight = 18, AncientTreeHeight = 24;

		/// A lighthouse is taller than a harbour light (m)
		private const float HarbourLightHeight = 12, LighthouseHeight = 22;

		/// How far a landmark may stand from its place (m): within its claim (WorldClaims' 20 m), which keeps the woods off it; a
		/// lighthouse as far as a hero, to find dry ground on its cape
		private const float LandmarkReach = 20;

		/// The layout's sea level (m, as the heights read it), and how far over it a coastal building stands at the least
		private const float Sea = 0, OverSea = 1.5f;

		/// How far from the place's middle a hero may stand (m), and the grid its spots are tried on
		private const float Reach = 36, Step = 4;

		/// A settlement's hero stands among its own houses (Majeric, 2026-11-05: "Hero objects aren't supposed to be stand-alone in a
		/// cell"): the cell's plots this far round it take its village's houses (TownPlanner), and with fewer than this many fitting it
		/// is held back, not left alone
		public const float CoreReach = 45;
		private const int FewestHouses = 3;

		/// How far the pad reaches past the hero's footprint (m), banked back to the ground
		private const float Bank = 6;

		/// A market hall is a smaller hall than a city's downtown
		private const float MarketShare = 0.8f;

		public static string GraphPath(HeroForm form) => $"Assets/GeometryNodes/{Forms[(int)form].graph}.asset";

		/// A placed hero's graph: its form's, but a hut by a launch gantry is the shed (OutbuildingGraphs), the lighthouse's the keeper's hut
		public static string GraphPath(CellFeature feature) =>
			(HeroForm)feature.species == HeroForm.Hut && (SpecialKind)(int)feature.warmth != SpecialKind.Lighthouse
				? "Assets/GeometryNodes/World/Crops/Gantry Shed.asset"
				: GraphPath((HeroForm)feature.species);

		/// What a hero is called in the hierarchy, by the place it is
		public static string Name(CellFeature feature) => (HeroForm)feature.species == HeroForm.Arcology ? "Arcology" : (HeroForm)feature.species == HeroForm.Hut
			? (SpecialKind)(int)feature.warmth == SpecialKind.Lighthouse ? "Keeper's Hut" : "Shed"
			: Name((SpecialKind)(int)feature.warmth);

		private static string Name(SpecialKind kind) => kind switch
		{
			SpecialKind.Downtown => "Civic Hall",
			SpecialKind.ClockTower => "Clock Tower",
			SpecialKind.MarketHall => "Market Hall",
			SpecialKind.BridgeHouse => "Bridge House",
			SpecialKind.HarbourLight => "Harbour Light",
			SpecialKind.Mill => "Mill",
			SpecialKind.Chapel => "Chapel",
			SpecialKind.GreatTree => "Great Tree",
			SpecialKind.Summit => "Summit Observatory",
			SpecialKind.Lighthouse => "Lighthouse",
			SpecialKind.Waterfall => "Falls Shelter",
			SpecialKind.AncientTree => "Ancient Tree",
			SpecialKind.Gantry => "Gantry Shed",
			_ => "Well",
		};

		/// Whether a special place is built here: every settlement's hero, and the landmarks that stand as a building or a tree (a lake's
		/// folly waits for its island, which wants ground edits; a great viaduct is the railway's own, there already)
		public static bool Built(SpecialKind kind) => WorldSpecialPlaces.IsHero(kind) || kind is SpecialKind.Summit or SpecialKind.Lighthouse or SpecialKind.Waterfall or SpecialKind.AncientTree;

		/// The forms a hero may take, the first that fits taken
		private static HeroForm[] Choices(SpecialKind kind, bool river, bool ring) => ring && kind is SpecialKind.ClockTower or SpecialKind.MarketHall
			// (the ring's squares are a quarter the planet's ground: where the tower or hall finds no room, the fountain or a sculpture)
			? kind == SpecialKind.ClockTower ? new[] { HeroForm.Lookout, HeroForm.Fountain, HeroForm.Sculpture } : new[] { HeroForm.CivicHall, HeroForm.Pavilion, HeroForm.Fountain, HeroForm.Sculpture }
			: kind switch
		{
			SpecialKind.Downtown => new[] { HeroForm.CivicHall, HeroForm.Sculpture },
			SpecialKind.MarketHall => new[] { HeroForm.CivicHall, HeroForm.Pavilion },
			SpecialKind.ClockTower => new[] { HeroForm.Lookout },
			SpecialKind.BridgeHouse => river ? new[] { HeroForm.Boathouse, HeroForm.Pavilion } : new[] { HeroForm.Pavilion },
			SpecialKind.HarbourLight => new[] { HeroForm.HarbourLight },
			// (not the country's wind turbine, 50 m over a village's houses: Majeric, 2026-11-22, "remove the large turbine from the
			// villiage recipe"; its fountain on the green instead, the houses' own small turbines in their yards: HouseYards)
			SpecialKind.Mill => new[] { HeroForm.Fountain },
			SpecialKind.Chapel => new[] { HeroForm.Pavilion },
			SpecialKind.GreatTree or SpecialKind.AncientTree => new[] { HeroForm.GreatTree },
			SpecialKind.Summit => new[] { ring ? HeroForm.Lookout : HeroForm.Observatory },
			SpecialKind.Lighthouse => new[] { HeroForm.HarbourLight },
			SpecialKind.Waterfall => river ? new[] { HeroForm.Shelter } : new HeroForm[0],
			SpecialKind.LakeFolly or SpecialKind.GreatViaduct => new HeroForm[0],
			_ => new[] { HeroForm.Fountain },
		};

		/// A hero as placed: its form, where it stands, which way it faces (radians), its footprint (m) and its pad's level
		public struct Placed
		{
			public SpecialKind kind;
			public HeroForm form;
			public Vector2 at;
			public float facing;
			public Vector2 size;
		}

		/// Where the cell's hero stands, if it has one and there's room; the same every time for the same plan, so worked out once a
		/// cell (the ground's pads ask as the game loads, the cell's builder as it streams)
		public static bool Place(CellPlan plan, out Placed placed)
		{
			(ISurface, int) key = (plan.surface, plan.cell);
			lock (Known)
			{
				if (Known.TryGetValue(key, out (bool found, Placed placed) known))
				{
					placed = known.placed;
					return known.found;
				}
			}
			bool found = Work(plan, out placed);
			lock (Known)
			{
				Known[key] = (found, placed);
			}
			return found;
		}

		private static readonly Dictionary<(ISurface, int), (bool, Placed)> Known = new Dictionary<(ISurface, int), (bool, Placed)>();

		private static bool Work(CellPlan plan, out Placed placed)
		{
			placed = default;
			CellSpecial special = plan.specials.Find(s => Built(s.kind));
			if (special == null)
			{
				return false;
			}
			ClaimRules rules = FarmPlanner.RulesFor(plan.surface);
			CellPiece river = plan.pieces.Find(piece => piece.kind == ClaimKind.River);
			float[,] room = Room(plan, rules, special.at);
			WorldHeights heights = plan.shore != CellKind.Land ? FarmPlanner.HeightsFor(plan.surface) : null;
			float reach = WorldSpecialPlaces.IsHero(special.kind) || special.kind == SpecialKind.Lighthouse ? Reach : LandmarkReach;
			// (a town laid out by role has its hero on its square, the town built round it: CityRoles.Town; docs/settlement-plan.html)
			bool market = CityRoles.Of(plan.surface, plan.cell) == CellRole.Market;
			CellPath square = market ? CityPlanner.SquareOf(plan) : null;
			Vector2 heart = square != null ? (square.a + square.b) / 2 : special.at;
			// (and a village's stands on its green, by the lane: the green's plot, its front first)
			bool village = CityRoles.Of(plan.surface, plan.cell) == CellRole.Village;
			CellPlot green = village ? plan.plots.Find(plot => plot.ring == WorldStreets.Green) : null;
			if (green != null)
			{
				Vector2 front = (green.corners[0] + green.corners[1]) / 2;
				heart = front + (Centre(green.corners) - front).normalized * 12;
			}
			foreach (HeroForm form in Choices(special.kind, river != null, plan.surface != SphereSurface.Instance))
			{
				(string _, Vector2 design, float least) = Forms[(int)form];
				float share = special.kind == SpecialKind.MarketHall && form == HeroForm.CivicHall ? MarketShare : 1;
				for (float fit = share; fit >= least * share - 0.001f; fit -= 0.05f)
				{
					Vector2 size = design * fit;
					// (a fountain and a sculpture are round: on the ring's small squares they need their own half width clear, not a
					// rectangle's corners)
					bool round = plan.surface != SphereSurface.Instance && form is HeroForm.Fountain or HeroForm.Sculpture && WorldSpecialPlaces.IsHero(special.kind);
					float radius = round ? size.x / 2 + 0.5f : size.magnitude / 2 + 1;
					// (the spots with room, best first: the boathouse and the falls' shelter at the river's edge, any other as near the
					// place's middle as it fits; the first on dry ground taken, so the ground is read only as far as it must be)
					List<(float cost, Vector2 at)> spots = new List<(float, Vector2)>();
					for (float x = -reach; x <= reach; x += Step)
					{
						for (float y = -reach; y <= reach; y += Step)
						{
							Vector2 at = special.at + new Vector2(x, y);
							if (room[Mathf.RoundToInt((x + Span) / Grid), Mathf.RoundToInt((y + Span) / Grid)] >= radius)
							{
								spots.Add((form is HeroForm.Boathouse or HeroForm.Shelter ? RiverDistance(river, at) : (at - heart).magnitude, at));
							}
						}
					}
					spots.Sort((a, b) => a.cost.CompareTo(b.cost));
					foreach ((float _, Vector2 at) in spots)
					{
						if (Dry(plan, heights, at, radius))
						{
							placed = new Placed { kind = special.kind, form = form, at = at, size = size };
							placed.facing = Facing(plan, river, placed);
							// (a settlement's hero only where a few of its houses can stand round it)
							// (a town's market cell is built round its hero whether or not a square found room there: one of the ring's has none)
							return market || village || !WorldSpecialPlaces.IsHero(special.kind) || TownPlanner.HousesNear(plan, at, CoreReach, radius) >= FewestHouses;
						}
					}
				}
			}
			return false;
		}

		/// Puts the cell's hero in its plan as a feature, and takes the plots under it out of the plan so no house is built there
		public static void Gather(CellPlan plan)
		{
			if (!Place(plan, out Placed hero))
			{
				return;
			}
			float radius = hero.size.magnitude / 2 + 1;
			plan.plots.RemoveAll(plot => (Centre(plot.corners) - hero.at).magnitude < radius);
			plan.features.Add(new CellFeature
			{
				kind = CellFeatureKind.Hero, at = hero.at, facing = hero.facing, species = (byte)hero.form, size = new Vector3(hero.size.x, 0, hero.size.y),
				seed = (byte)(plan.cell % 7), warmth = (float)hero.kind,
				scale = hero.form != HeroForm.GreatTree ? 1 : hero.kind == SpecialKind.AncientTree ? AncientTreeHeight : GreatTreeHeight,
			});
			Setting(plan, hero);
		}

		/// The small things round a hero that set it in its place, each only where the ground may hold it: trees flanking a settlement
		/// hero's front and benches before it; a summit's shelter and benches; a lighthouse keeper's hut; a bench by the falls; benches
		/// facing an ancient tree. The place's own claim is set aside for them, as it is for the hero
		private static void Setting(CellPlan plan, Placed hero)
		{
			ClaimRules rules = FarmPlanner.RulesFor(plan.surface);
			Vector2 front = new Vector2(Mathf.Cos(hero.facing), Mathf.Sin(hero.facing)), side = new Vector2(-front.y, front.x);
			float w = hero.size.x / 2, d = hero.size.y / 2;
			List<CellSpot> own = plan.spots.FindAll(spot => spot.kind is ClaimKind.Landmark or ClaimKind.AncientSite && (spot.centre - hero.at).sqrMagnitude < 4 * 4 * 64);
			plan.spots.RemoveAll(own.Contains);
			try
			{
				if (WorldSpecialPlaces.IsHero(hero.kind))
				{
					byte species = Shade(plan.band);
					foreach (float s in new[] { -1f, 1f })
					{
						Add(plan, rules, CellFeatureKind.Tree, Occupant.Tree, hero.at + front * (d + 4) + side * s * (w + 2.5f), front, species);
						Add(plan, rules, CellFeatureKind.Bench, Occupant.Prop, hero.at + front * (d + 3) + side * s * Mathf.Max(2, w * 0.4f), -front, 0);
					}
					return;
				}
				switch (hero.kind)
				{
					case SpecialKind.Summit:
						Building(plan, rules, hero, HeroForm.Shelter, hero.at - front * (d + 9) + side * (w + 7), front);
						Add(plan, rules, CellFeatureKind.Bench, Occupant.Prop, hero.at + front * (d + 3), -front, 0);
						break;
					case SpecialKind.Lighthouse:
						Building(plan, rules, hero, HeroForm.Hut, hero.at + side * (w + 7), front);
						break;
					case SpecialKind.Waterfall:
						Add(plan, rules, CellFeatureKind.Bench, Occupant.Prop, hero.at + side * (w + 3), front, 0);
						break;
					case SpecialKind.AncientTree:
						foreach (float s in new[] { -1f, 1f })
						{
							Vector2 at = hero.at + front * 7 + side * s * 4;
							Add(plan, rules, CellFeatureKind.Bench, Occupant.Prop, at, hero.at - at, 0);
						}
						break;
				}
			}
			finally
			{
				plan.spots.AddRange(own);
			}
		}

		/// A shed by a relic (AncientSites: a gantry's), its own claim set aside for it
		public static void Shed(CellPlan plan, Vector2 relic, float reach, float facing)
		{
			ClaimRules rules = FarmPlanner.RulesFor(plan.surface);
			List<CellSpot> own = plan.spots.FindAll(spot => spot.kind == ClaimKind.AncientSite && (spot.centre - relic).sqrMagnitude < 4);
			plan.spots.RemoveAll(own.Contains);
			try
			{
				// (round the pad until one side has room)
				Placed site = new Placed { kind = SpecialKind.Gantry, at = relic, facing = facing };
				for (int k = 0; k < 8; k++)
				{
					float angle = facing + Mathf.PI / 2 + k * Mathf.PI / 4;
					Vector2 outward = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
					if (Building(plan, rules, site, HeroForm.Hut, relic + outward * reach, outward))
					{
						break;
					}
				}
			}
			finally
			{
				plan.spots.AddRange(own);
			}
		}

		/// A tree's species for a settlement's square, by the climate (LaneSides.Species): birch in the cold, maple in the temperate,
		/// jacaranda in the warm, palm in the tropics
		internal static byte Shade(HumbleAbode.ClimateBand band) => band switch
		{
			HumbleAbode.ClimateBand.Polar or HumbleAbode.ClimateBand.Boreal => 10,
			HumbleAbode.ClimateBand.Temperate => 7,
			HumbleAbode.ClimateBand.Warm => 2,
			_ => 1,
		};

		/// One small thing of a setting at a point facing a way, if it's in the cell and the ground may hold it
		private static void Add(CellPlan plan, ClaimRules rules, CellFeatureKind kind, Occupant who, Vector2 at, Vector2 facing, byte species)
		{
			if (WorldStreets.Inside(plan.corners, at) && rules.Allows(plan, at, who))
			{
				plan.features.Add(new CellFeature { kind = kind, at = at, facing = Mathf.Atan2(facing.y, facing.x), species = species });
			}
		}

		/// A small building of a setting, if its footprint is in the cell and may hold a building
		private static bool Building(CellPlan plan, ClaimRules rules, Placed beside, HeroForm form, Vector2 at, Vector2 facing)
		{
			Vector2 size = Forms[(int)form].size;
			float radius = size.magnitude / 2;
			for (int k = 0; k <= 8; k++)
			{
				Vector2 p = k == 0 ? at : at + new Vector2(Mathf.Cos(k * Mathf.PI / 4), Mathf.Sin(k * Mathf.PI / 4)) * radius;
				if (!WorldStreets.Inside(plan.corners, p) || !rules.Allows(plan, p, Occupant.Building))
				{
					return false;
				}
			}
			plan.features.Add(new CellFeature
			{
				kind = CellFeatureKind.Hero, at = at, facing = Mathf.Atan2(facing.y, facing.x), species = (byte)form, size = new Vector3(size.x, 0, size.y),
				seed = (byte)(plan.cell % 5), warmth = (float)beside.kind,
			});
			return true;
		}

		/// A hero's graph's inputs: a civic building's plot (its footprint as a rectangle round the origin, facing +z) and seed
		public static Dictionary<string, object> Inputs(CellFeature feature)
		{
			Dictionary<string, object> inputs = new Dictionary<string, object> { ["Seed"] = feature.seed + 1 };
			HeroForm form = (HeroForm)feature.species;
			if (form <= HeroForm.Sculpture)
			{
				float w = feature.size.x / 2, d = feature.size.z / 2;
				CurveData plot = new CurveData();
				plot.AddSpline(new[] { new Vector3(-w, 0, -d), new Vector3(w, 0, -d), new Vector3(w, 0, d), new Vector3(-w, 0, d) }, true);
				inputs["Region"] = new Geometry { Curves = plot };
			}
			if (form == HeroForm.Hut)
			{
				inputs["Width"] = feature.size.x;
				inputs["Depth"] = feature.size.z;
				inputs["Height"] = 3.2f;
			}
			if (form == HeroForm.Arcology)
			{
				lock (ArcologyInputs)
				{
					return ArcologyInputs.TryGetValue(feature.at, out Dictionary<string, object> laid) ? laid : inputs;
				}
			}
			if (form == HeroForm.HarbourLight)
			{
				inputs["Height"] = (SpecialKind)(int)feature.warmth == SpecialKind.Lighthouse ? LighthouseHeight : HarbourLightHeight;
			}
			return inputs;
		}

		/// The capital's arcology (Majeric, 2026-11-25: "Try replacing capital's city center", then "I like the idea of it fitting the
		/// cell size and shape, and so the generated building is unique to the cell"): one cell of the capital wholly the arcology, its
		/// plinth on the cell's outline (ArcologyShape lays the rest on it), in place of the capital's sky towers. The cell is the
		/// capital's nearest its towers' cell that no river, railway, bridge, portal or the elevator's site crosses, of the roles a
		/// building or a park takes (the towers' own where it is clear)
		private static readonly CellRole[] ArcologyRoles = { CellRole.Towers, CellRole.Park, CellRole.Square, CellRole.Quarter, CellRole.Civic, CellRole.Gardens };

		private static int arcologyCell = -2;

		private static readonly object ArcologyLock = new object();

		/// The capital's arcology's cell on the planet, -1 for none: worked out once from the cells' plans
		public static int ArcologyCell
		{
			get
			{
				lock (ArcologyLock)
				{
					if (arcologyCell == -2)
					{
						arcologyCell = FindArcologyCell();
					}
					return arcologyCell;
				}
			}
		}

		private static int FindArcologyCell()
		{
			string path = GameAssets.Data("Assets/Generated/Layout/Humble Abode Cells Plan.pack");
			if (!System.IO.File.Exists(path))
			{
				return -1;
			}
			using CellPack.Reader reader = new CellPack.Reader(path, SphereSurface.Instance);
			List<(int cell, Vector3 seed)> candidates = new List<(int, Vector3)>();
			Vector3 towers = Vector3.zero;
			bool found = false;
			for (int cell = 0; cell < reader.Count; cell++)
			{
				CellRole role = CityRoles.Of(SphereSurface.Instance, cell);
				if (System.Array.IndexOf(ArcologyRoles, role) < 0)
				{
					continue;
				}
				CellPlan plan = reader.Read(cell);
				if (TownPlanner.KindOf(plan.surface, plan.settlement) != SettlementKind.Capital)
				{
					continue;
				}
				if (role == CellRole.Towers)
				{
					towers = plan.seed;
					found = true;
				}
				bool clear = !plan.pieces.Exists(piece => piece.kind is ClaimKind.River or ClaimKind.MainLine or ClaimKind.BranchLine or ClaimKind.Bridge)
				             && !plan.spots.Exists(spot => spot.kind is ClaimKind.ElevatorSite or ClaimKind.RailPortal or ClaimKind.Bridge);
				if (clear)
				{
					candidates.Add((cell, plan.seed));
				}
			}
			if (!found || candidates.Count == 0)
			{
				return -1;
			}
			candidates.Sort((a, b) => (a.seed - towers).sqrMagnitude.CompareTo((b.seed - towers).sqrMagnitude));
			return candidates[0].cell;
		}

		/// Whether this cell is the capital's arcology's
		public static bool IsArcologyCell(CellPlan plan) => plan.surface == SphereSurface.Instance && plan.cell == ArcologyCell;

		/// Whether this is a cell of the capital and the capital has its arcology (its towers are then not built)
		public static bool TowersGiveWay(CellPlan plan) =>
			plan.surface == SphereSurface.Instance && TownPlanner.KindOf(plan.surface, plan.settlement) == SettlementKind.Capital && ArcologyCell >= 0;

		/// The arcology's graph inputs by where it stands in its cell (Inputs reads them)
		private static readonly Dictionary<Vector2, Dictionary<string, object>> ArcologyInputs = new Dictionary<Vector2, Dictionary<string, object>>();

		/// Puts the arcology in its cell's plan, filling the cell: true if this is its cell (nothing else of the city's is built there)
		public static bool Arcology(CellPlan plan)
		{
			if (!IsArcologyCell(plan))
			{
				return false;
			}
			Vector2 at = Widest(plan.corners, out float _);
			float facing = ArcologyFacing(plan.corners);
			float reach = 0;
			foreach (Vector2 corner in plan.corners)
			{
				reach = Mathf.Max(reach, (corner - at).magnitude);
			}
			CellFeature feature = new CellFeature
			{
				kind = CellFeatureKind.Hero, at = at, facing = facing, species = (byte)HeroForm.Arcology, size = new Vector3(2 * reach, 0, 2 * reach),
				seed = (byte)(plan.cell % 7), warmth = (float)SpecialKind.Downtown, scale = 1,
			};
			Dictionary<string, object> inputs = ArcologyInputsFor(plan, at, facing, feature.seed + 1);
			lock (ArcologyInputs)
			{
				ArcologyInputs[at] = inputs;
			}
			plan.features.Add(feature);
			return true;
		}

		/// The arcology's graph inputs on a cell: its corners turned into the arcology's own frame (as the edges place it: forward along
		/// its facing, up the surface's), laid out by ArcologyShape, as the graph takes them
		public static Dictionary<string, object> ArcologyInputsFor(CellPlan plan, Vector2 at, float facing, int seed)
		{
			Vector3 middle = plan.ToWorld(at), up = plan.surface.Up(middle);
			Vector3 forward = Vector3.ProjectOnPlane(plan.ToWorld(at + new Vector2(Mathf.Cos(facing), Mathf.Sin(facing))) - middle, up);
			Quaternion back = Quaternion.Inverse(Quaternion.LookRotation(forward, up));
			List<Vector2> corners = new List<Vector2>();
			foreach (Vector2 corner in plan.corners)
			{
				Vector3 local = back * (plan.ToWorld(corner) - middle);
				corners.Add(new Vector2(local.x, local.z));
			}
			Heliopause.GeometryNodes.ArcologyShape.Plan laid = Heliopause.GeometryNodes.ArcologyShape.Lay(corners, plan.cell);
			CurveData outline = new CurveData(), podium = new CurveData();
			outline.AddSpline(laid.outline, true);
			podium.AddSpline(laid.podium, true);
			PointCloud towers = new PointCloud();
			float[] radii = new float[laid.towers.Count];
			for (int i = 0; i < laid.towers.Count; i++)
			{
				towers.Add(laid.towers[i].at);
				radii[i] = laid.towers[i].radius;
			}
			towers.Attrs.Set("radius", radii);
			return new Dictionary<string, object>
			{
				["Seed"] = seed, ["Region"] = new Geometry { Curves = outline }, ["Podium"] = new Geometry { Curves = podium }, ["Towers"] = new Geometry { Points = towers },
				["Ribbons"] = Splines(laid.ribbons), ["Bridges"] = Splines(laid.bridges), ["Gardens"] = Splines(laid.gardens), ["Ribs"] = Splines(laid.ribs), ["Entrances"] = Cloud(laid.entrances),
				["Trees"] = Cloud(laid.trees),
			};
		}

		/// Open curves through each list of points, as a graph's geometry input
		private static Geometry Splines(List<Vector3[]> curves)
		{
			CurveData data = new CurveData();
			foreach (Vector3[] curve in curves)
			{
				data.AddSpline(curve, false);
			}
			return new Geometry { Curves = data };
		}

		/// Points, as a graph's geometry input
		private static Geometry Cloud(List<Vector3> places)
		{
			PointCloud cloud = new PointCloud();
			foreach (Vector3 place in places)
			{
				cloud.Add(place);
			}
			return new Geometry { Points = cloud };
		}

		/// The arcology's graph inputs laid on any cell, as it would stand there (for a look at it on other cells' shapes)
		public static Dictionary<string, object> ArcologyLayoutOf(CellPlan plan) =>
			ArcologyInputsFor(plan, Widest(plan.corners, out float _), ArcologyFacing(plan.corners), plan.cell % 7 + 1);

		/// Which way the arcology faces on its cell (radians in the plan): across the cell's long axis, so its towers spread along it
		/// (the central one with a flanking tower to each side has the room)
		private static float ArcologyFacing(Vector2[] corners)
		{
			Vector2 centre = Vector2.zero;
			foreach (Vector2 corner in corners)
			{
				centre += corner / corners.Length;
			}
			float xx = 0, xy = 0, yy = 0;
			foreach (Vector2 corner in corners)
			{
				Vector2 d = corner - centre;
				xx += d.x * d.x;
				xy += d.x * d.y;
				yy += d.y * d.y;
			}
			float along = 0.5f * Mathf.Atan2(2 * xy, xx - yy);
			return along + Mathf.PI / 2;
		}

		/// The point of an outline farthest from its edges, and how far that is
		private static Vector2 Widest(Vector2[] corners, out float room)
		{
			Vector2 low = corners[0], high = corners[0];
			foreach (Vector2 corner in corners)
			{
				low = Vector2.Min(low, corner);
				high = Vector2.Max(high, corner);
			}
			Vector2 best = Centre(corners);
			room = 0;
			for (float x = low.x; x <= high.x; x += 4)
			{
				for (float y = low.y; y <= high.y; y += 4)
				{
					Vector2 p = new Vector2(x, y);
					if (!WorldStreets.Inside(corners, p))
					{
						continue;
					}
					float d = float.PositiveInfinity;
					for (int i = 0; i < corners.Length; i++)
					{
						d = Mathf.Min(d, ClaimRules.Distance(p, corners[i], corners[(i + 1) % corners.Length], out float _));
					}
					if (d > room)
					{
						room = d;
						best = p;
					}
				}
			}
			return best;
		}

		/// The arcology's pad, levelled as a hero's is over its whole cell
		private static void ArcologyPad(CellPack.Reader reader, ISurface surface, WorldHeights heights, List<PadEdit> pads)
		{
			int cell = surface == SphereSurface.Instance ? ArcologyCell : -1;
			if (cell < 0 || cell >= reader.Count)
			{
				return;
			}
			CellPlan plan = reader.Read(cell);
			Vector2 at = Widest(plan.corners, out float _);
			float flat = 0;
			foreach (Vector2 corner in plan.corners)
			{
				flat = Mathf.Max(flat, (corner - at).magnitude);
			}
			float level = heights.HeightAt(plan.ToWorld(at));
			foreach (Vector2 corner in plan.corners)
			{
				level += heights.HeightAt(plan.ToWorld(corner));
			}
			pads.Add(new PadEdit { centre = plan.ToWorld(at), radius = flat + Bank, flat = flat, height = level / (plan.corners.Length + 1) });
		}

		/// The flat ground a hero's graph stands its building on (the Foundation's ground): the pad is levelled under it in the world
		public static GraphContext Ground
		{
			get
			{
				if (ground == null)
				{
					MeshData flat = new MeshData();
					int a = flat.AddPoint(new Vector3(-60, 0, -60)), b = flat.AddPoint(new Vector3(60, 0, -60)), c = flat.AddPoint(new Vector3(60, 0, 60)), d = flat.AddPoint(new Vector3(-60, 0, 60));
					flat.AddFace(a, d, c, b);
					ground = GraphContext.With(null, Heliopause.GeometryNodes.FoundationNode.GroundContext, new Geometry { Mesh = flat });
				}
				return ground;
			}
		}

		private static GraphContext ground;

		/// The heroes' pads as ground edits, for LayoutGround: each level at the mean of the natural ground under it, flat over its
		/// footprint and banked back to the ground past it
		public static List<PadEdit> Pads(CellPack.Reader reader, ISurface surface, string bodyName)
		{
			List<PadEdit> pads = new List<PadEdit>();
			string path = GameAssets.Data($"Assets/Generated/Layout/{bodyName} Special Places.bytes");
			if (!System.IO.File.Exists(path))
			{
				return pads;
			}
			WorldSpecialPlaces places = WorldSpecialPlaces.FromBytes(System.IO.File.ReadAllBytes(path));
			WorldHeights heights = FarmPlanner.HeightsFor(surface);
			foreach (SpecialPlace place in places.Places)
			{
				if (!Built(place.kind) || place.kind is SpecialKind.GreatTree or SpecialKind.AncientTree)
				{
					continue;
				}
				CellPlan plan = reader.Read(place.cell);
				if (!Place(plan, out Placed hero))
				{
					continue;
				}
				float flat = hero.size.magnitude / 2 + 1;
				float level = heights.HeightAt(plan.ToWorld(hero.at));
				for (int k = 0; k < 8; k++)
				{
					level += heights.HeightAt(plan.ToWorld(hero.at + new Vector2(Mathf.Cos(k * Mathf.PI / 4), Mathf.Sin(k * Mathf.PI / 4)) * flat));
				}
				pads.Add(new PadEdit { centre = plan.ToWorld(hero.at), radius = flat + Bank, flat = flat, height = level / 9 });
			}
			ArcologyPad(reader, surface, heights, pads);
			return pads;
		}

		/// The room map's reach about the place's middle and its spacing (m): the spots tried and the widest footprint's half round them
		private const float Span = Reach + 28, Grid = Step;

		/// How much room a building has at each point of a grid about the place's middle (m): its distance from the nearest ground a
		/// building can't stand on (outside the cell, the streets, a river, a railway), by a two-pass chamfer, worked out once for
		/// every form and size tried
		private static float[,] Room(CellPlan plan, ClaimRules rules, Vector2 middle)
		{
			int n = Mathf.RoundToInt(2 * Span / Grid) + 1;
			float[,] room = new float[n, n];
			// (the streets drawn straight onto the grid, and the rules asked of everything else with them set aside: a town has hundreds)
			// (and the place's own claim, which keeps the woods off it and not its own building)
			List<CellPath> paths = new List<CellPath>(plan.paths);
			plan.paths.Clear();
			List<CellSpot> own = plan.spots.FindAll(spot => spot.kind == ClaimKind.Landmark && (spot.centre - middle).sqrMagnitude < 4);
			plan.spots.RemoveAll(own.Contains);
			try
			{
				for (int i = 0; i < n; i++)
				{
					for (int j = 0; j < n; j++)
					{
						Vector2 p = middle + new Vector2(i * Grid - Span, j * Grid - Span);
						room[i, j] = WorldStreets.Inside(plan.corners, p) && rules.Allows(plan, p, Occupant.Building) ? Span : 0;
					}
				}
			}
			finally
			{
				plan.paths.AddRange(paths);
				plan.spots.AddRange(own);
			}
			foreach (CellPath path in paths)
			{
				float reach = path.width / 2 + ClaimRules.TownVerge;
				Vector2 low = Vector2.Min(path.a, path.b) - Vector2.one * reach - middle, high = Vector2.Max(path.a, path.b) + Vector2.one * reach - middle;
				int i0 = Mathf.Max(0, Mathf.FloorToInt((low.x + Span) / Grid)), i1 = Mathf.Min(n - 1, Mathf.CeilToInt((high.x + Span) / Grid));
				int j0 = Mathf.Max(0, Mathf.FloorToInt((low.y + Span) / Grid)), j1 = Mathf.Min(n - 1, Mathf.CeilToInt((high.y + Span) / Grid));
				for (int i = i0; i <= i1; i++)
				{
					for (int j = j0; j <= j1; j++)
					{
						if (room[i, j] > 0 && ClaimRules.Distance(middle + new Vector2(i * Grid - Span, j * Grid - Span), path.a, path.b, out float _) <= reach)
						{
							room[i, j] = 0;
						}
					}
				}
			}
			float diagonal = Grid * Mathf.Sqrt(2);
			for (int i = 0; i < n; i++)
			{
				for (int j = 0; j < n; j++)
				{
					float d = room[i, j];
					d = i > 0 ? Mathf.Min(d, room[i - 1, j] + Grid) : 0;
					d = j > 0 ? Mathf.Min(d, room[i, j - 1] + Grid) : 0;
					d = i > 0 && j > 0 ? Mathf.Min(d, room[i - 1, j - 1] + diagonal) : d;
					d = i < n - 1 && j > 0 ? Mathf.Min(d, room[i + 1, j - 1] + diagonal) : d;
					room[i, j] = d;
				}
			}
			for (int i = n - 1; i >= 0; i--)
			{
				for (int j = n - 1; j >= 0; j--)
				{
					float d = room[i, j];
					d = i < n - 1 ? Mathf.Min(d, room[i + 1, j] + Grid) : 0;
					d = j < n - 1 ? Mathf.Min(d, room[i, j + 1] + Grid) : 0;
					d = i < n - 1 && j < n - 1 ? Mathf.Min(d, room[i + 1, j + 1] + diagonal) : d;
					d = i > 0 && j < n - 1 ? Mathf.Min(d, room[i - 1, j + 1] + diagonal) : d;
					room[i, j] = d;
				}
			}
			return room;
		}

		/// Whether a coastal building's footprint stands on dry land: its middle and eight points round it over the sea; always, inland
		private static bool Dry(CellPlan plan, WorldHeights heights, Vector2 at, float radius)
		{
			if (heights == null)
			{
				return true;
			}
			// (the middle first: most spots out at sea fail there, on one reading)
			for (int k = 0; k <= 8; k++)
			{
				Vector2 p = k == 0 ? at : at + new Vector2(Mathf.Cos(k * Mathf.PI / 4), Mathf.Sin(k * Mathf.PI / 4)) * radius;
				if (heights.HeightAt(plan.ToWorld(p)) <= Sea + OverSea)
				{
					return false;
				}
			}
			return true;
		}

		/// How far a point is from a river's line (m)
		private static float RiverDistance(CellPiece river, Vector2 p)
		{
			float nearest = float.PositiveInfinity;
			for (int i = 0; river != null && i < river.points.Length - 1; i++)
			{
				nearest = Mathf.Min(nearest, ClaimRules.Distance(p, river.points[i], river.points[i + 1], out float _));
			}
			return nearest;
		}

		/// The way a hero faces: a boathouse its river, any other the nearest street (or the place's middle, with none)
		private static float Facing(CellPlan plan, CellPiece river, Placed hero)
		{
			Vector2 towards = Vector2.zero;
			float nearest = float.PositiveInfinity;
			if (hero.form is HeroForm.Boathouse or HeroForm.Shelter && river != null)
			{
				for (int i = 0; i < river.points.Length - 1; i++)
				{
					float d = ClaimRules.Distance(hero.at, river.points[i], river.points[i + 1], out float along);
					if (d < nearest)
					{
						nearest = d;
						towards = Vector2.Lerp(river.points[i], river.points[i + 1], along) - hero.at;
					}
				}
			}
			else
			{
				foreach (CellPath path in plan.paths)
				{
					float d = ClaimRules.Distance(hero.at, path.a, path.b, out float along);
					if (d < nearest)
					{
						nearest = d;
						towards = Vector2.Lerp(path.a, path.b, along) - hero.at;
					}
				}
			}
			if (towards.sqrMagnitude < 0.01f)
			{
				towards = -hero.at;
			}
			return Mathf.Atan2(towards.y, towards.x);
		}

		private static Vector2 Centre(Vector2[] corners)
		{
			Vector2 sum = Vector2.zero;
			foreach (Vector2 corner in corners)
			{
				sum += corner;
			}
			return sum / Mathf.Max(1, corners.Length);
		}
	}
}
