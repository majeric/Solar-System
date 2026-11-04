using System.Collections.Generic;
using UnityEngine;

namespace Layout
{
	/// Energy gardens: a solar array or a couple of wind turbines among planting, tended and pristine (Majeric, 2026-11-02).
	/// A cell holds them, it isn't filled with them, and they're a find: rare, far apart, and always near a place big enough to
	/// want the power, as a real site weighs its distance to the grid. Solar takes gentle fields, wind the pasture on a rise,
	/// never right beside a town. Planned with the land use, on the planet only: the ring's land use is its own (StripPlaces)
	public static class EnergyGardens
	{
		/// Sites stand at least this far apart (m): how rare they are
		private const float Spacing = 1800;

		/// How many sites are built: one until Majeric has looked at it, then all of them
		private const int MostSites = 1;

		/// How far from its place a site may be (multiples of the place's reach), and how steep solar and wind ground may be (degrees)
		private const float MostReach = 1.6f, SolarSlope = 6, WindSlope = 12;

		/// How far over its neighbours a cell must stand to catch the wind (m)
		private const float WindRise = 6;

		/// How many solar sites are solar gardens, the nearest their places
		private const int HeroSites = 4;

		/// How much ground a part keeps clear of planting and needs clear of the cell's edge (m)
		private const float ArrayRoom = 14, TurbineRoom = 8;

		/// A sunflower panel at full size: its head's radius and the room it needs (m)
		public const float HeadRadius = 7.92f, PanelRoom = 9;

		/// A garden's benches (m): the room one keeps, past a head's edge, and from the other bench
		private const float BenchRoom = 4, BenchFromHead = 3, BenchesApart = 25;

		/// The width and depth of a site's ground array (m), and how far apart its arrays and its turbines stand
		public const float ArrayWidth = 24, ArrayDepth = 14;
		private const float ArraysApart = 18, TurbinesApart = 70;

		/// Whether a cell stands on a rise, so its site is turbines
		public static bool Windy(WorldCells cells, int cell)
		{
			int corners = cells.CornerCount(cell);
			float around = 0;
			for (int k = 0; k < corners; k++)
			{
				around += cells.Mean[cells.Neighbour(cell, k)] / corners;
			}
			return cells.Mean[cell] - around >= WindRise;
		}

		/// Turns the best cells near towns and cities over to energy gardens
		public static void Place(LandUse[] uses, float[] reach, int[] from, WorldCells cells, WorldClimate climate, WorldRivers rivers, WorldSettlements settlements, WorldRoutes routes)
		{
			HashSet<int> railway = new HashSet<int>();
			foreach (Route route in routes.Routes)
			{
				railway.UnionWith(route.cells);
			}
			List<(float score, int cell, bool wind)> found = new List<(float, int, bool)>();
			for (int c = 0; c < uses.Length; c++)
			{
				LandUse use = uses[c];
				if (use != LandUse.Pasture && use != LandUse.RoughPasture && use != LandUse.Fields || reach[c] > MostReach || from[c] < 0 ||
				    settlements.Places[from[c]].kind == SettlementKind.Village || rivers.WaterShare(c) > 0 || railway.Contains(c))
				{
					continue;
				}
				float slope = WorldLandUse.Slope(cells, c);
				bool beside = false;
				for (int k = 0; k < cells.CornerCount(c); k++)
				{
					beside |= settlements.SettlementOf[cells.Neighbour(c, k)] >= 0;
				}
				bool wind = use != LandUse.Fields && !beside && slope <= WindSlope && Windy(cells, c);
				bool cold = climate.Bands[c] == HumbleAbode.ClimateBand.Polar || climate.Bands[c] == HumbleAbode.ClimateBand.Boreal;
				if (!wind && (slope > SolarSlope || cold || Windy(cells, c)))
				{
					continue;
				}
				found.Add(((wind ? 0.5f : 1 - slope / SolarSlope) + 1 - reach[c] / MostReach, c, wind));
			}
			found.Sort((a, b) => a.score != b.score ? b.score.CompareTo(a.score) : a.cell.CompareTo(b.cell));
			List<int> chosen = new List<int>();
			foreach ((float _, int cell, bool wind) in found)
			{
				bool clear = chosen.Count < MostSites && !wind;
				foreach (int other in chosen)
				{
					clear &= Vector3.Distance(cells.Seeds[cell], cells.Seeds[other]) >= Spacing;
				}
				if (clear)
				{
					chosen.Add(cell);
					uses[cell] = LandUse.EnergyGardens;
				}
			}
		}

		/// Meadows that carry clean power (Majeric, 2026-11-04: "We could add solar flowers and turbines to some meadows. I do want to
		/// communicate that this is a world that has gotten past fossil fuels"): a share of the kept meadows, spaced out across the
		/// country and kept off the places' doorsteps. A meadow on a rise takes a pair of turbines, one on gentle open ground a few
		/// solar flowers (a solar garden's panels on their masts, laid as the game reads the cell, so a gentle slope will do); the
		/// meadow's planting grows round them. One recipe
		/// for both worlds: the cell plans' bake calls it with the gardens
		private const float MeadowShare = 0.5f, MeadowSpacing = 650, MeadowLeast = 0.6f, MeadowRise = 5, MeadowSlope = 10;

		/// Turns some meadows over to turbines and solar flowers; how many of each
		public static (int wind, int solar) Meadows(List<CellPlan> plans, WorldCells cells, WorldLandUse landUse, ClaimRules rules)
		{
			List<int> chosen = new List<int>();
			for (int c = 0; c < plans.Count; c++)
			{
				if (plans[c].use == LandUse.EnergyGardens)
				{
					chosen.Add(c);
				}
			}
			List<(float order, int cell)> meadows = new List<(float, int)>();
			for (int c = 0; c < plans.Count; c++)
			{
				if (plans[c].use == LandUse.Meadow && landUse.Reach[c] >= MeadowLeast && WoodStands.Hash(c, MeadowSalt) < MeadowShare)
				{
					meadows.Add((WoodStands.Hash(c, MeadowSalt + 1), c));
				}
			}
			meadows.Sort((a, b) => a.order != b.order ? a.order.CompareTo(b.order) : a.cell.CompareTo(b.cell));
			int wind = 0, solar = 0;
			foreach ((float _, int c) in meadows)
			{
				bool apart = true;
				foreach (int other in chosen)
				{
					apart &= Vector3.Distance(cells.Seeds[c], cells.Seeds[other]) >= MeadowSpacing;
				}
				if (!apart)
				{
					continue;
				}
				CellPlan plan = plans[c];
				float slope = WorldLandUse.Slope(cells, c);
				bool rise = Rise(cells, c) >= MeadowRise && slope <= WindSlope;
				bool cold = plan.band is HumbleAbode.ClimateBand.Polar or HumbleAbode.ClimateBand.Boreal;
				if (!rise && (slope > MeadowSlope || cold))
				{
					continue;
				}
				float angle = Facing(plan, out Vector2 across);
				if (rise)
				{
					int before = plan.features.Count;
					Add(plan, CellFeatureKind.WindTurbine, across * (-TurbinesApart / 2), TurbineRoom, angle, rules);
					Add(plan, CellFeatureKind.WindTurbine, across * (TurbinesApart / 2), TurbineRoom, angle, rules);
					if (plan.features.Count == before)
					{
						continue;
					}
					wind++;
				}
				else
				{
					plan.features.Add(new CellFeature { kind = CellFeatureKind.SolarGarden, facing = angle });
					solar++;
				}
				chosen.Add(c);
			}
			return (wind, solar);
		}

		private const int MeadowSalt = 3100;

		/// How far a cell stands over its neighbours (m)
		private static float Rise(WorldCells cells, int cell)
		{
			int corners = cells.CornerCount(cell);
			float around = 0;
			for (int k = 0; k < corners; k++)
			{
				around += cells.Mean[cells.Neighbour(cell, k)] / corners;
			}
			return cells.Mean[cell] - around;
		}

		/// The way a site's parts face (towards the equator, where the sun is), as an angle in the cell's frame, and the way across it
		private static float Facing(CellPlan plan, out Vector2 across)
		{
			plan.surface.Frame(plan.seed, out Vector3 east, out Vector3 north);
			Vector3 toEquator = Vector3.ProjectOnPlane(new Vector3(0, -Mathf.Sign(plan.seed.y), 0), plan.surface.Up(plan.seed));
			Vector2 facing = new Vector2(Vector3.Dot(toEquator, east), Vector3.Dot(toEquator, north)).normalized;
			across = new Vector2(-facing.y, facing.x);
			return Mathf.Atan2(facing.y, facing.x);
		}

		/// Each site's parts, in the middle of its cell where the claims and the cell's edges leave room; then the meadows' sites
		public static void Furnish(List<CellPlan> plans, WorldCells cells, WorldLandUse landUse, ClaimRules rules)
		{
			List<int> solar = new List<int>();
			for (int c = 0; c < plans.Count; c++)
			{
				if (plans[c].use == LandUse.EnergyGardens && !Windy(cells, c))
				{
					solar.Add(c);
				}
			}
			solar.Sort((a, b) => landUse.Reach[a] != landUse.Reach[b] ? landUse.Reach[a].CompareTo(landUse.Reach[b]) : a.CompareTo(b));
			for (int c = 0; c < plans.Count; c++)
			{
				CellPlan plan = plans[c];
				if (plan.use != LandUse.EnergyGardens)
				{
					continue;
				}
				plan.surface.Frame(plan.seed, out Vector3 east, out Vector3 north);
				Vector3 toEquator = Vector3.ProjectOnPlane(new Vector3(0, -Mathf.Sign(plan.seed.y), 0), plan.surface.Up(plan.seed));
				Vector2 facing = new Vector2(Vector3.Dot(toEquator, east), Vector3.Dot(toEquator, north)).normalized;
				float angle = Mathf.Atan2(facing.y, facing.x);
				Vector2 across = new Vector2(-facing.y, facing.x);
				if (Windy(cells, c))
				{
					Add(plan, CellFeatureKind.WindTurbine, across * (-TurbinesApart / 2), TurbineRoom, angle, rules);
					Add(plan, CellFeatureKind.WindTurbine, across * (TurbinesApart / 2), TurbineRoom, angle, rules);
				}
				else if (solar.IndexOf(c) < HeroSites)
				{
					plan.features.Add(new CellFeature { kind = CellFeatureKind.SolarGarden, facing = angle });
				}
				else
				{
					Add(plan, CellFeatureKind.SolarArray, across * (-ArraysApart), ArrayRoom, angle, rules);
					Add(plan, CellFeatureKind.SolarArray, across * ArraysApart, ArrayRoom, angle, rules);
				}
			}

			(int pairs, int gardens) = Meadows(plans, cells, landUse, rules);
			Debug.Log($"Meadows' clean power: {pairs} pairs of turbines, {gardens} gardens of solar flowers");
		}

		/// The ground a cell's energy parts keep clear of planting, as (where, how far)
		public static List<(Vector2 at, float room)> PartsRoom(CellPlan plan)
		{
			List<(Vector2, float)> parts = new List<(Vector2, float)>();
			foreach (CellFeature feature in plan.features)
			{
				float room = feature.kind == CellFeatureKind.SolarStem ? feature.scale * HeadRadius + LiveTuning.Panels.plantingRoom :
					feature.kind == CellFeatureKind.SolarArray ? ArrayRoom : feature.kind == CellFeatureKind.WindTurbine ? TurbineRoom : feature.kind == CellFeatureKind.Bench ? BenchRoom : 0;
				if (room > 0)
				{
					parts.Add((feature.at, room));
				}
			}
			return parts;
		}

		/// A part as near a spot as there's room for it, or none
		private static void Add(CellPlan plan, CellFeatureKind kind, Vector2 at, float room, float facing, ClaimRules rules)
		{
			for (float reach = 0; reach < 60; reach += 10)
			{
				for (int k = 0; k < (reach > 0 ? 8 : 1); k++)
				{
					Vector2 spot = at + new Vector2(Mathf.Cos(k * Mathf.PI / 4), Mathf.Sin(k * Mathf.PI / 4)) * reach;
					if (Fits(plan, spot, room, rules))
					{
						plan.features.Add(new CellFeature { kind = kind, at = spot, facing = facing });
						return;
					}
				}
			}
		}

		/// Puts a solar garden's panels in place of its marker, however many readers read the cell. Planned here and not in the
		/// bake so that LiveTuning can move them. On workers, and always the same panels for the same values
		public static void Gather(CellPlan plan)
		{
			int marker = plan.features.FindIndex(feature => feature.kind == CellFeatureKind.SolarGarden);
			if (marker >= 0)
			{
				float facing = plan.features[marker].facing;
				plan.features.RemoveAt(marker);
				EnergyPlanter.Panels(plan.features, plan, Rules, facing);
				EnergyPlanter.Benches(plan.features, plan, Rules);
			}
		}

		/// Whether a bench has room at a spot, clear of the claims, the panels' heads and the other bench
		public static bool BenchFits(List<CellFeature> features, CellPlan plan, Vector2 at, ClaimRules rules)
		{
			if (!Fits(plan, at, BenchRoom, rules))
			{
				return false;
			}
			foreach (CellFeature feature in features)
			{
				float apart = feature.kind == CellFeatureKind.SolarStem ? feature.scale * HeadRadius + BenchFromHead : feature.kind == CellFeatureKind.Bench ? BenchesApart : 0;
				if ((feature.at - at).sqrMagnitude < apart * apart)
				{
					return false;
				}
			}
			return true;
		}

		/// The planet's claim rules, for the panels (gardens are on the planet only)
		private static ClaimRules Rules
		{
			get
			{
				lock (RulesLock)
				{
					if (rules == null)
					{
						rules = ClaimRules.Load("Humble Abode");
						rules.Excludes(ClaimKind.Lane, false, Occupant.Tree);
					}
					return rules;
				}
			}
		}

		private static readonly object RulesLock = new object();
		private static ClaimRules rules;

		public static bool Fits(CellPlan plan, Vector2 at, float room, ClaimRules rules)
		{
			if (!WorldStreets.Inside(plan.corners, at) || WorldStreets.FromEdge(plan.corners, at) < room || !rules.Allows(plan, at, Occupant.Building))
			{
				return false;
			}
			for (int k = 0; k < 8; k++)
			{
				Vector2 round = new Vector2(Mathf.Cos(k * Mathf.PI / 4), Mathf.Sin(k * Mathf.PI / 4)) * room;
				if (!rules.Allows(plan, at + round, Occupant.Building))
				{
					return false;
				}
			}
			return true;
		}

		/// Whether a point is clear of a site's parts, for the planting
		public static bool ClearOfParts(CellPlan plan, Vector2 point)
		{
			foreach (CellFeature feature in plan.features)
			{
				float room = feature.kind == CellFeatureKind.SolarStem ? feature.scale * HeadRadius + LiveTuning.Panels.plantingRoom :
					feature.kind == CellFeatureKind.SolarArray ? ArrayRoom : feature.kind == CellFeatureKind.WindTurbine ? TurbineRoom : feature.kind == CellFeatureKind.Bench ? BenchRoom : 0;
				if (room > 0 && (feature.at - point).sqrMagnitude < room * room)
				{
					return false;
				}
			}
			return true;
		}
	}
}
