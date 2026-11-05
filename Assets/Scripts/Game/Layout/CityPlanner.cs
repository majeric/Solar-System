using System.Collections.Generic;
using Heliopause.GeometryNodes;
using UnityEngine;

namespace Layout
{
	/// A city laid out by role (CityRoles), built as the game reads a cell: the towers standing in their park at the centre, each
	/// quarter's building tallest and densest round its square and thinning away from it, the gardens' houses and allotments at the
	/// edge, and the green cells planted with trees in clumps and benches by the paths (docs/settlement-plan.html). A cell is worked
	/// out once and kept, however many times its neighbours read it
	public static class CityPlanner
	{
		/// The towers in the centre's park: how many, their heights (m, the tallest nearest the middle), and how far apart they stand (m)
		private static readonly float[] TowerHeights = { 200, 170, 150, 135, 120 };
		private const float TowersApart = 48;

		/// How far trees keep from a path's edge, and from a building (m); the trees' grid (m)
		private const float PathClear = 2.5f, BuildingClear = 6, TreeStep = 12;

		/// A grove's size, the meadow's spacing, how far from the water a bank's trees stand, and an avenue's spacing (m)
		private const float GroveSize = 26, MeadowStep = 3.5f, RiverBank = 10, AvenueStep = 11;

		private const int Salt = 900;

		private static readonly Dictionary<(ISurface, int), (int stamp, List<CellFeature> features)> Known = new Dictionary<(ISurface, int), (int, List<CellFeature>)>();

		/// The cell's buildings and planting among its features, if it's a cell of a city laid out by role; false otherwise
		public static bool Gather(CellPlan plan)
		{
			CellRole role = CityRoles.Of(plan.surface, plan.cell);
			if (role == CellRole.None)
			{
				return false;
			}
			int stamp = plan.plots.Count * 1009 + plan.paths.Count;
			lock (Known)
			{
				if (Known.TryGetValue((plan.surface, plan.cell), out (int stamp, List<CellFeature> features) known) && known.stamp == stamp)
				{
					plan.features.AddRange(known.features);
					return true;
				}
			}
			int before = plan.features.Count;
			Work(plan, role);
			lock (Known)
			{
				Known[(plan.surface, plan.cell)] = (stamp, plan.features.GetRange(before, plan.features.Count - before));
			}
			return true;
		}

		private static void Work(CellPlan plan, CellRole role)
		{
			string province = Provinces.Of(plan.region, plan.seed.normalized);
			int index = System.Array.IndexOf(Provinces.Names, province);
			if (index < 0)
			{
				return;
			}
			float warmth = plan.band switch
			{
				HumbleAbode.ClimateBand.Polar or HumbleAbode.ClimateBand.Boreal => 0.2f,
				HumbleAbode.ClimateBand.Temperate => 0.5f,
				_ => 0.8f,
			};
			float wetness = plan.wetness < 0.34f ? 0.2f : plan.wetness < 0.67f ? 0.5f : 0.8f;
			ClaimRules rules = FarmPlanner.RulesFor(plan.surface);
			List<(Vector2 at, float radius)> taken = new List<(Vector2, float)>();
			switch (role)
			{
				case CellRole.Towers:
					Towers(plan, rules, index, warmth, wetness, taken);
					Planting(plan, rules, taken, 0.55f);
					break;
				case CellRole.Park:
				case CellRole.Water:
					Planting(plan, rules, taken, role == CellRole.Park ? 0.5f : 0.55f);
					Reeds(plan, rules);
					break;
				case CellRole.Square:
				case CellRole.Civic:
				case CellRole.Quarter:
				case CellRole.Gardens:
					Buildings(plan, index, warmth, wetness, taken);
					if (role is CellRole.Square or CellRole.Civic)
					{
						Square(plan, rules);
					}
					Avenues(plan, rules, taken);
					if (role == CellRole.Gardens)
					{
						Orchards(plan, rules, taken);
					}
					break;
			}
		}

		/// The towers: the tallest nearest the cell's middle, each clear of the paths, the river and the others, facing the nearest path
		private static void Towers(CellPlan plan, ClaimRules rules, int province, float warmth, float wetness, List<(Vector2 at, float radius)> taken)
		{
			Vector2 size = CityComposer.Least(CityComposer.Form.SkyTower);
			float radius = size.magnitude / 2 + 2;
			Vector2 middle = Vector2.zero;
			foreach (Vector2 corner in plan.corners)
			{
				middle += corner / plan.corners.Length;
			}
			List<Vector2> spots = new List<Vector2>();
			Vector2 low = plan.corners[0], high = plan.corners[0];
			foreach (Vector2 corner in plan.corners)
			{
				low = Vector2.Min(low, corner);
				high = Vector2.Max(high, corner);
			}
			for (float x = low.x; x <= high.x; x += 4)
			{
				for (float y = low.y; y <= high.y; y += 4)
				{
					Vector2 at = new Vector2(x, y);
					if (Room(plan, rules, at, radius) && OffPaths(plan, at, radius + 2))
					{
						spots.Add(at);
					}
				}
			}
			spots.Sort((a, b) => (a - middle).sqrMagnitude.CompareTo((b - middle).sqrMagnitude));
			int number = 0;
			foreach (Vector2 at in spots)
			{
				if (number >= TowerHeights.Length)
				{
					break;
				}
				if (taken.Exists(t => (t.at - at).magnitude < TowersApart))
				{
					continue;
				}
				taken.Add((at, radius));
				Vector2 front = Toward(plan, at);
				plan.features.Add(new CellFeature
				{
					kind = CellFeatureKind.VillageBuilding, at = at, facing = Mathf.Atan2(front.y, front.x), species = (byte)province,
					size = new Vector3(size.x, (int)CityComposer.Form.SkyTower + 2, size.y), seed = (byte)((plan.cell * 37 + number) % 251), warmth = warmth,
					wetness = wetness, scale = TowerHeights[number],
				});
				number++;
			}
		}

		/// A quarter's, the civic square's or the gardens' buildings, a plot each, by its ring: by the square market rows, terraces, courts
		/// and now and then a pebble tower; then terraces, courts and town houses; then town houses and earth houses; earth houses at the
		/// quarter's edge with every other plot left as garden; in the gardens an earth house or an allotment
		private static void Buildings(CellPlan plan, int province, float warmth, float wetness, List<(Vector2 at, float radius)> taken)
		{
			for (int p = 0; p < plan.plots.Count; p++)
			{
				CellPlot plot = plan.plots[p];
				float chance = WoodStands.Hash(plan.cell, Salt, p);
				if (plot.ring == 3 && chance < 0.45f)
				{
					continue;
				}
				foreach (CityComposer.Form? form in Choices(plot.ring, chance))
				{
					Vector2 least = form.HasValue ? CityComposer.Least(form.Value) : new Vector2(11, 9.5f);
					if (!TownPlanner.Fits(plan, plot, least, out Vector2 centre, out Vector2 front, out Vector2 size))
					{
						continue;
					}
					// (no bigger than its form's way with its parts allows: the rest of the plot is its garden)
					size = Vector2.Min(size, least * (form == CityComposer.Form.Allotment ? 2.2f : 1.7f));
					taken.Add((centre, size.magnitude / 2));
					plan.features.Add(new CellFeature
					{
						kind = CellFeatureKind.VillageBuilding, at = centre, facing = Mathf.Atan2(front.y, front.x), species = (byte)province,
						size = new Vector3(size.x, form.HasValue ? (int)form.Value + 2 : 1, size.y), seed = (byte)((plan.cell * 31 + p) % 251), warmth = warmth,
						wetness = wetness,
					});
					break;
				}
			}
		}

		/// The forms a plot of a ring tries, best first; none is the village's earth house
		private static CityComposer.Form?[] Choices(int ring, float chance)
		{
			CityComposer.Form? house = null;
			return ring switch
			{
				0 => chance < 0.15f ? new CityComposer.Form?[] { CityComposer.Form.PebbleTower, CityComposer.Form.MarketRow, house }
					: chance < 0.6f ? new CityComposer.Form?[] { CityComposer.Form.MarketRow, CityComposer.Form.TerraceSteps, CityComposer.Form.TownHouse, house }
					: chance < 0.8f ? new CityComposer.Form?[] { CityComposer.Form.TerraceSteps, CityComposer.Form.TownHouse, house }
					: new CityComposer.Form?[] { CityComposer.Form.CourtHouse, CityComposer.Form.TerraceSteps, CityComposer.Form.TownHouse, house },
				1 => chance < 0.4f ? new CityComposer.Form?[] { CityComposer.Form.TerraceSteps, CityComposer.Form.TownHouse, house }
					: chance < 0.65f ? new CityComposer.Form?[] { CityComposer.Form.CourtHouse, CityComposer.Form.TownHouse, house }
					: new CityComposer.Form?[] { CityComposer.Form.TownHouse, house },
				2 => chance < 0.6f ? new CityComposer.Form?[] { CityComposer.Form.TownHouse, house } : new CityComposer.Form?[] { house },
				WorldStreets.Allotment => new CityComposer.Form?[] { CityComposer.Form.Allotment },
				_ => new CityComposer.Form?[] { house },
			};
		}

		/// A square's trees at its corners and benches facing in, the square found as its widest path
		private static void Square(CellPlan plan, ClaimRules rules)
		{
			CellPath square = null;
			foreach (CellPath path in plan.paths)
			{
				if (path.width >= WorldStreets.SquareWidth - 0.5f && (square == null || path.width > square.width))
				{
					square = path;
				}
			}
			if (square == null)
			{
				return;
			}
			Vector2 middle = (square.a + square.b) / 2;
			Vector2 along = (square.b - square.a).normalized, across = new Vector2(-along.y, along.x);
			byte species = PlantPalette.Tree(PlantPalette.Setting.Specimen, plan.band, plan.wetness, WoodStands.Hash(plan.cell, Salt + 4, 0));
			float half = square.width / 2;
			foreach (float x in new[] { -1f, 1f })
			{
				foreach (float y in new[] { -1f, 1f })
				{
					Vector2 corner = middle + along * x * (half + 3) + across * y * (half - 3);
					Add(plan, rules, CellFeatureKind.Tree, Occupant.Tree, corner, along, species);
					Vector2 bench = middle + along * x * (half - 4) + across * y * (half - 2);
					Add(plan, rules, CellFeatureKind.Bench, Occupant.Prop, bench, middle - bench, 0);
				}
			}
		}

		/// A green cell's planting: groves where a slow noise is over the threshold, each grove a kind of its own from the climate's
		/// (PlantPalette), so a park is mixed rather than one tree copied; along a river's banks its own trees, willows where it isn't
		/// dry; and between the groves, meadow, grass with drifts of the climate's flowers; all clear of the paths and buildings.
		/// Benches by the paths, one every forty metres or so
		private static void Planting(CellPlan plan, ClaimRules rules, List<(Vector2 at, float radius)> taken, float threshold)
		{
			Vector2 low = plan.corners[0], high = plan.corners[0];
			foreach (Vector2 corner in plan.corners)
			{
				low = Vector2.Min(low, corner);
				high = Vector2.Max(high, corner);
			}
			Vector3 world = plan.seed.normalized * 97;
			float Clump(Vector2 at) => Mathf.PerlinNoise(world.x + at.x * 0.025f, world.z + at.y * 0.025f);
			int i = 0;
			for (float x = low.x; x <= high.x; x += TreeStep)
			{
				for (float y = low.y; y <= high.y; y += TreeStep)
				{
					i++;
					Vector2 at = new Vector2(x, y) + new Vector2(WoodStands.Hash(plan.cell, Salt + 1, i) - 0.5f, WoodStands.Hash(plan.cell, Salt + 2, i) - 0.5f) * TreeStep * 0.8f;
					if (!WorldStreets.Inside(plan.corners, at) || !OffPaths(plan, at, PathClear) || taken.Exists(t => (t.at - at).magnitude < t.radius + BuildingClear))
					{
						continue;
					}
					byte species;
					if (FromWater(plan, at) < RiverBank)
					{
						species = PlantPalette.Tree(PlantPalette.Setting.Riverside, plan.band, plan.wetness, WoodStands.Hash(plan.cell, Salt + 3, i));
					}
					else if (Clump(at) >= threshold)
					{
						// (a grove's trees one kind: the grove is the square of the grid it falls in)
						int grove = Mathf.FloorToInt((at.x - low.x) / GroveSize) * 31 + Mathf.FloorToInt((at.y - low.y) / GroveSize);
						species = PlantPalette.Tree(PlantPalette.Setting.Grove, plan.band, plan.wetness, WoodStands.Hash(plan.cell, Salt + 5, grove));
					}
					else
					{
						continue;
					}
					Add(plan, rules, CellFeatureKind.Tree, Occupant.Tree, at, Vector2.right, species);
				}
			}

			// The meadow between the groves: grass, and drifts of flowers where a second noise is high
			int m = 0;
			for (float x = low.x; x <= high.x; x += MeadowStep)
			{
				for (float y = low.y; y <= high.y; y += MeadowStep)
				{
					m++;
					Vector2 at = new Vector2(x, y) + new Vector2(WoodStands.Hash(plan.cell, Salt + 6, m) - 0.5f, WoodStands.Hash(plan.cell, Salt + 7, m) - 0.5f) * MeadowStep;
					if (Clump(at) > threshold - 0.06f || !WorldStreets.Inside(plan.corners, at) || !OffPaths(plan, at, 0.6f) || FromWater(plan, at) < 3 ||
					    taken.Exists(t => (t.at - at).magnitude < t.radius + 2))
					{
						continue;
					}
					float drift = Mathf.PerlinNoise(world.x + at.x * 0.06f + 41, world.z + at.y * 0.06f + 17);
					float keep = WoodStands.Hash(plan.cell, Salt + 8, m);
					if (drift > 0.6f && keep < 0.7f)
					{
						Plant(plan, rules, PlantPalette.Flower(plan.band, Mathf.PerlinNoise(world.x + at.x * 0.02f + 7, world.z + at.y * 0.02f)), at, m);
					}
					else if (keep < 0.3f)
					{
						Plant(plan, rules, PlantPalette.Tuft, at, m);
					}
				}
			}

			int benches = 0;
			foreach (CellPath path in plan.paths)
			{
				float length = (path.b - path.a).magnitude;
				Vector2 along = (path.b - path.a) / Mathf.Max(length, 0.01f), side = new Vector2(-along.y, along.x);
				for (float d = 20; d < length - 10 && benches < 8; d += 40)
				{
					Vector2 at = path.a + along * d + side * (path.width / 2 + 1.2f);
					if (WorldStreets.Inside(plan.corners, at) && OffPaths(plan, at, 0.8f))
					{
						benches++;
						Add(plan, rules, CellFeatureKind.Bench, Occupant.Prop, at, -side, 0);
					}
				}
			}
		}

		/// Reeds along a river's banks, in clumps, at the water's edge
		private static void Reeds(CellPlan plan, ClaimRules rules)
		{
			int n = 0;
			foreach (CellPiece piece in plan.pieces)
			{
				if (piece.kind != ClaimKind.River)
				{
					continue;
				}
				for (int k = 0; k < piece.points.Length - 1; k++)
				{
					Vector2 a = piece.points[k], b = piece.points[k + 1];
					float length = (b - a).magnitude;
					Vector2 along = (b - a) / Mathf.Max(length, 0.01f), side = new Vector2(-along.y, along.x);
					for (float d = 0; d < length; d += 2.2f)
					{
						n++;
						if (Mathf.PerlinNoise(a.x * 0.08f + d * 0.08f, a.y * 0.08f) < 0.45f)
						{
							continue;
						}
						float half = Mathf.Lerp(piece.widths[k], piece.widths[k + 1], d / Mathf.Max(length, 0.01f)) / 2;
						foreach (float s in new[] { -1f, 1f })
						{
							Vector2 at = a + along * d + side * s * (half + 0.8f + WoodStands.Hash(plan.cell, Salt + 9, n) * 1.6f);
							if (OffPaths(plan, at, 0.5f))
							{
								Plant(plan, rules, PlantPalette.Reeds, at, n, Occupant.BankPlant);
							}
						}
					}
				}
			}
		}

		/// Avenues along a built cell's streets: a tree every eleven metres either side, one kind a street (the street's ends choose it,
		/// so every cell along it plants the same), clear of the buildings, the paths and the square
		private static void Avenues(CellPlan plan, ClaimRules rules, List<(Vector2 at, float radius)> taken)
		{
			foreach (CellPath path in plan.paths)
			{
				if (path.kind != PathKind.Street || path.width >= WorldStreets.SquareWidth - 1)
				{
					continue;
				}
				Vector3 wa = plan.ToWorld(path.a).normalized * 6000, wb = plan.ToWorld(path.b).normalized * 6000;
				int key = Mathf.RoundToInt(wa.x + wb.x) * 73856093 ^ Mathf.RoundToInt(wa.y + wb.y) * 19349663 ^ Mathf.RoundToInt(wa.z + wb.z) * 83492791;
				byte species = PlantPalette.Tree(PlantPalette.Setting.Street, plan.band, plan.wetness, WoodStands.Hash(key, Salt + 10, 0));
				float length = (path.b - path.a).magnitude;
				Vector2 along = (path.b - path.a) / Mathf.Max(length, 0.01f), side = new Vector2(-along.y, along.x);
				for (float d = 6; d < length - 4; d += AvenueStep)
				{
					foreach (float s in new[] { -1f, 1f })
					{
						Vector2 at = path.a + along * d + side * s * (path.width / 2 + 1.3f);
						if (WorldStreets.Inside(plan.corners, at) && OffPaths(plan, at, 0.9f) && !taken.Exists(t => (t.at - at).magnitude < t.radius + 1.5f))
						{
							InGarden(plan, rules, at, along, species);
						}
					}
				}
			}
		}

		/// Fruit trees in the frayed edge: two beside each allotment, one behind each garden house
		private static void Orchards(CellPlan plan, ClaimRules rules, List<(Vector2 at, float radius)> taken)
		{
			int count = plan.features.Count;
			for (int f = 0; f < count; f++)
			{
				CellFeature feature = plan.features[f];
				if (feature.kind != CellFeatureKind.VillageBuilding)
				{
					continue;
				}
				Vector2 front = new Vector2(Mathf.Cos(feature.facing), Mathf.Sin(feature.facing)), side = new Vector2(-front.y, front.x);
				bool allotment = (int)feature.size.y - 2 == (int)CityComposer.Form.Allotment;
				List<Vector2> spots = allotment
					? new List<Vector2> { feature.at + side * (feature.size.x / 2 + 1.8f), feature.at - side * (feature.size.x / 2 + 1.8f) }
					: new List<Vector2> { feature.at - front * (feature.size.z / 2 + 3) };
				foreach (Vector2 at in spots)
				{
					if (OffPaths(plan, at, 1) && !taken.Exists(t => (t.at - at).magnitude < t.radius * 0.8f))
					{
						InGarden(plan, rules, at, front, PlantPalette.Fruit);
					}
				}
			}
		}

		/// How far a point lies from the edge of a river or lake through the cell (m; very far when there's none)
		private static float FromWater(CellPlan plan, Vector2 at)
		{
			float nearest = float.PositiveInfinity;
			foreach (CellPiece piece in plan.pieces)
			{
				if (piece.kind is not (ClaimKind.River or ClaimKind.Lake))
				{
					continue;
				}
				for (int k = 0; k < piece.points.Length - 1; k++)
				{
					float d = ClaimRules.Distance(at, piece.points[k], piece.points[k + 1], out float along);
					nearest = Mathf.Min(nearest, d - Mathf.Lerp(piece.widths[k], piece.widths[k + 1], along) / 2);
				}
			}
			return nearest;
		}

		/// One of WildPlanting's plants at a point, its size its own, if the ground may hold it
		private static void Plant(CellPlan plan, ClaimRules rules, byte species, Vector2 at, int number, Occupant who = Occupant.Plant)
		{
			if (!WorldStreets.Inside(plan.corners, at) || !rules.Allows(plan, at, who))
			{
				return;
			}
			Vector2 size = WildPlanting.SizeOf(species);
			plan.features.Add(new CellFeature
			{
				kind = CellFeatureKind.WildPlant, at = at, facing = WoodStands.Hash(plan.cell, Salt + 11, number) * Mathf.PI * 2, species = species,
				scale = Mathf.Lerp(size.x, size.y, WoodStands.Hash(plan.cell, Salt + 12, number)),
			});
		}

		/// Whether a point keeps clear of every path's edge by so much
		private static bool OffPaths(CellPlan plan, Vector2 at, float clear)
		{
			foreach (CellPath path in plan.paths)
			{
				if (ClaimRules.Distance(at, path.a, path.b, out float _) < path.width / 2 + clear)
				{
					return false;
				}
			}
			return true;
		}

		/// Whether a disc of a cell is free for a building: inside the cell and clear of every claim that keeps buildings off
		private static bool Room(CellPlan plan, ClaimRules rules, Vector2 at, float radius)
		{
			for (int k = 0; k <= 8; k++)
			{
				Vector2 p = k == 0 ? at : at + new Vector2(Mathf.Cos(k * Mathf.PI / 4), Mathf.Sin(k * Mathf.PI / 4)) * radius;
				if (!WorldStreets.Inside(plan.corners, p) || !rules.Allows(plan, p, Occupant.Building))
				{
					return false;
				}
			}
			return true;
		}

		/// The way to the nearest path from a point
		private static Vector2 Toward(CellPlan plan, Vector2 at)
		{
			float nearest = float.PositiveInfinity;
			Vector2 toward = Vector2.up;
			foreach (CellPath path in plan.paths)
			{
				float d = ClaimRules.Distance(at, path.a, path.b, out float along);
				if (d < nearest && d > 0.01f)
				{
					nearest = d;
					toward = (Vector2.Lerp(path.a, path.b, along) - at).normalized;
				}
			}
			return toward;
		}

		/// A tree in a building's plot (its garden, or the strip along the street): the plots are kept for buildings, so they are set
		/// aside for the check, the buildings themselves kept clear by the caller
		private static void InGarden(CellPlan plan, ClaimRules rules, Vector2 at, Vector2 facing, byte species)
		{
			List<CellPlot> plots = plan.plots;
			plan.plots = new List<CellPlot>();
			try
			{
				Add(plan, rules, CellFeatureKind.Tree, Occupant.Tree, at, facing, species);
			}
			finally
			{
				plan.plots = plots;
			}
		}

		/// One small thing at a point facing a way, if it's in the cell and the ground may hold it
		private static void Add(CellPlan plan, ClaimRules rules, CellFeatureKind kind, Occupant who, Vector2 at, Vector2 facing, byte species)
		{
			if (WorldStreets.Inside(plan.corners, at) && rules.Allows(plan, at, who))
			{
				plan.features.Add(new CellFeature { kind = kind, at = at, facing = Mathf.Atan2(facing.y, facing.x), species = species });
			}
		}
	}
}
