using System.Collections.Generic;
using Heliopause.GeometryNodes;
using UnityEngine;

namespace Layout
{
	/// A city laid out by role (CityRoles), as CityPlanner lays it, with what each role holds read from the recipe book
	/// (RecipeBook.cities) and not written here: a role's steps in order, the towers' heights, the blocks' tables by ring, the
	/// quarters' characters, the hall, the square and the planting. The fitting to the ground is CityPlanner's own (Frontages, Room,
	/// the boxes' overlap, the planting's checks). A cell is worked out once and kept. In use when RecipePlanners.On
	public static class RecipeCities
	{
		private const int Salt = 900;

		private static readonly Dictionary<(ISurface, int), (int stamp, RecipeBook book, List<CellFeature> features)> Known =
			new Dictionary<(ISurface, int), (int, RecipeBook, List<CellFeature>)>();

		/// What one cell is being worked out with
		private sealed class Work
		{
			public CellPlan plan;
			public RecipeBook book;
			public CityRecipe city;
			public RoleRecipe role;
			public ClaimRules rules;
			public int province;
			public float warmth, wetness;
			public readonly List<(Vector2 at, float radius)> taken = new List<(Vector2, float)>();
		}

		/// The cell's buildings and planting among its features, if it's a cell of a city laid out by role; false otherwise
		public static bool Gather(CellPlan plan)
		{
			CellRole role = CityRoles.Of(plan.surface, plan.cell);
			if (role == CellRole.None)
			{
				return false;
			}
			RecipeBook book = RecipeBook.Current;
			int stamp = plan.plots.Count * 1009 + plan.paths.Count;
			lock (Known)
			{
				if (Known.TryGetValue((plan.surface, plan.cell), out (int stamp, RecipeBook book, List<CellFeature> features) known) && known.stamp == stamp && known.book == book)
				{
					plan.features.AddRange(known.features);
					return true;
				}
			}
			int before = plan.features.Count;
			Lay(plan, book, role);
			lock (Known)
			{
				Known[(plan.surface, plan.cell)] = (stamp, book, plan.features.GetRange(before, plan.features.Count - before));
			}
			return true;
		}

		private static void Lay(CellPlan plan, RecipeBook book, CellRole role)
		{
			// (the capital's arcology fills its cell: nothing else of the city's is built there)
			if (Heroes.Arcology(plan))
			{
				return;
			}
			int index = RecipeTowns.Province(plan, out string province);
			if (index < 0)
			{
				return;
			}
			CityRecipe city = book.City(province);
			RoleRecipe recipe = city?.Role(role);
			if (recipe == null)
			{
				return;
			}
			bool family = city.HasFamily(province);
			Work work = new Work
			{
				plan = plan, book = book, city = city, role = recipe, rules = FarmPlanner.RulesFor(plan.surface), province = index, warmth = RecipeTowns.Warmth(plan),
				wetness = RecipeTowns.Wetness(plan),
			};
			foreach (RoleStep step in recipe.steps)
			{
				if (step.familyOnly && !family)
				{
					continue;
				}
				switch (step.step)
				{
					case CityStep.Towers:
						Towers(work);
						break;
					case CityStep.Buildings:
						Buildings(work);
						break;
					case CityStep.Square:
						Square(work);
						break;
					case CityStep.Avenues:
						Avenues(work);
						break;
					case CityStep.GardenFruit:
						GardenFruit(work);
						break;
					case CityStep.Planting:
						Planting(work, step.threshold);
						break;
					case CityStep.Reeds:
						Reeds(work);
						break;
				}
			}
		}

		private static CellFeature Building(Work work, Vector2 at, Vector2 front, Vector3 size, int seed, float scale = 1)
		{
			CellFeature feature = new CellFeature
			{
				kind = CellFeatureKind.VillageBuilding, at = at, facing = Mathf.Atan2(front.y, front.x), species = (byte)work.province, size = size, seed = (byte)(seed % 251),
				warmth = work.warmth, wetness = work.wetness, scale = scale,
			};
			work.plan.features.Add(feature);
			return feature;
		}

		/// The towers: the tallest nearest the cell's middle, each clear of the paths, the river and the others, facing the nearest path
		private static void Towers(Work work)
		{
			// (the capital's arcology in place of its towers: Heroes.Arcology)
			if (Heroes.TowersGiveWay(work.plan))
			{
				return;
			}
			CellPlan plan = work.plan;
			TowerRecipe towers = work.city.towers;
			Vector2 size = CityComposer.Least(CityComposer.Form.SkyTower);
			float radius = size.magnitude / 2 + towers.margin;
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
			for (float x = low.x; x <= high.x; x += towers.step)
			{
				for (float y = low.y; y <= high.y; y += towers.step)
				{
					Vector2 at = new Vector2(x, y);
					if (CityPlanner.Room(plan, work.rules, at, radius) && CityPlanner.OffPaths(plan, at, radius + towers.pathClear))
					{
						spots.Add(at);
					}
				}
			}
			spots.Sort((a, b) => (a - middle).sqrMagnitude.CompareTo((b - middle).sqrMagnitude));
			int number = 0;
			foreach (Vector2 at in spots)
			{
				if (number >= towers.heights.Length)
				{
					break;
				}
				if (work.taken.Exists(t => (t.at - at).magnitude < towers.apart))
				{
					continue;
				}
				work.taken.Add((at, radius));
				Building(work, at, CityPlanner.Toward(plan, at), new Vector3(size.x, (int)CityComposer.Form.SkyTower + 2, size.y), plan.cell * 37 + number, towers.heights[number]);
				number++;
			}
		}

		/// A built cell's or the gardens' buildings, a plot each: rows to the street where the recipe's rings build them, the block's
		/// shared garden behind, and beyond the rows the first of its ring's line that fits
		private static void Buildings(Work work)
		{
			CellPlan plan = work.plan;
			BlockRecipe block = work.city.block;
			HallRecipe hallRecipe = work.city.hall;
			bool built = work.role.built;
			QuarterCharacter character = CharacterOf(work);
			List<Vector2[]> placed = new List<Vector2[]>();
			int first = plan.features.Count;
			Vector2 hall = work.role.hall ? Hall(work, placed) : new Vector2(float.NaN, float.NaN);
			Vector2 allotment = CityComposer.Least(CityComposer.Form.Allotment);
			for (int p = 0; p < plan.plots.Count; p++)
			{
				CellPlot plot = plan.plots[p];
				float chance = WoodStands.Hash(plan.cell, Salt, p);
				if (plot.ring == block.thinnedRing && chance < block.thinned)
				{
					continue;
				}
				// (the hall's ground)
				if (!float.IsNaN(hall.x) && plot.corners.Length > 0 && (CityPlanner.Middle(plot.corners) - hall).magnitude < hallRecipe.size / 2 + hallRecipe.clear)
				{
					continue;
				}
				// (rows along their building lines, the corners turned; a plot with no street to face keeps its building in its middle)
				bool outer = block.Outer(plot.ring), rows = built && plot.ring <= block.rowRings;
				if ((rows || outer) && Frontage(work, p, placed, built && plot.ring <= character.terraceRings ? character : null))
				{
					continue;
				}
				// (an outer house with no street to face would have its door in a field: its plot stays garden)
				if (outer)
				{
					continue;
				}
				// (a plot inside a block, with no street to face, is the block's shared garden behind the rows: allotments now and then, or
				// lawn, never a building alone in its middle)
				if (rows)
				{
					if (chance < block.sharedAllotment && TownPlanner.Fits(plan, plot, allotment, out Vector2 middle, out Vector2 toward, out Vector2 room))
					{
						room = Vector2.Min(room, allotment * block.allotmentMost);
						Building(work, middle, toward, new Vector3(room.x, (int)CityComposer.Form.Allotment + 2, room.y), plan.cell * 31 + p);
					}
					continue;
				}
				foreach (BuildingChoice choice in RingRule.Tries(block.rings, plot.ring, chance))
				{
					Vector2 least = choice.Least(work.book.houseLeast);
					if (!TownPlanner.Fits(plan, plot, least, out Vector2 centre, out Vector2 front, out Vector2 size))
					{
						continue;
					}
					// (no bigger than its form's way with its parts allows: the rest of the plot is its garden)
					size = Vector2.Min(size, least * (choice.Is(CityComposer.Form.Allotment) ? block.allotmentMost : block.formMost));
					work.taken.Add((centre, size.magnitude / 2));
					Building(work, centre, front, new Vector3(size.x, choice.Code, size.y), plan.cell * 31 + p);
					break;
				}
			}
			CityPlanner.FreeEnds(plan, first);
		}

		/// A cell's character: its role's own, or its quarter's, a quarter taking one by its square's place among the city's squares
		private static QuarterCharacter CharacterOf(Work work)
		{
			if (work.role.character != null && !string.IsNullOrEmpty(work.role.character.name))
			{
				return work.role.character;
			}
			CellPlan plan = work.plan;
			List<int> squares = CityRoles.CellsOf(plan.surface, CellRole.Square);
			int square = work.role.role == CellRole.Square ? plan.cell : -1;
			foreach (int n in plan.neighbours ?? new int[0])
			{
				if (square < 0 && n >= 0 && CityRoles.Of(plan.surface, n) == CellRole.Square)
				{
					square = n;
				}
			}
			int index = squares.IndexOf(square);
			return work.city.quarters[(index >= 0 ? index : plan.cell) % work.city.quarters.Length];
		}

		/// The civic hall beside the civic square, across it from its main street, on whichever side has room, facing the square; where
		/// it stands, or NaN
		private static Vector2 Hall(Work work, List<Vector2[]> placed)
		{
			CellPlan plan = work.plan;
			HallRecipe recipe = work.city.hall;
			CellPath square = CityPlanner.SquareOf(plan);
			if (square == null)
			{
				return new Vector2(float.NaN, float.NaN);
			}
			Vector2 middle = (square.a + square.b) / 2, along = (square.b - square.a).normalized, across = new Vector2(-along.y, along.x);
			foreach (float side in new[] { 1f, -1f })
			{
				Vector2 at = middle + across * side * (square.width / 2 + recipe.gap + recipe.size / 2);
				if (!CityPlanner.Room(plan, work.rules, at, recipe.size / 2 - 2))
				{
					continue;
				}
				Vector2 front = -across * side;
				work.taken.Add((at, recipe.size / 2));
				placed.Add(CityPlanner.Box(at, new Vector2(front.y, -front.x), -front, recipe.size, recipe.size));
				Building(work, at, front, new Vector3(recipe.size, (int)CityComposer.Form.CivicHall + 2, recipe.size), plan.cell);
				return at;
			}
			return new Vector2(float.NaN, float.NaN);
		}

		/// A plot's buildings along its frontages, best first: a row on its building line, each building as wide as its form allows,
		/// the row filling the frontage from side to side; a corner plot builds along both streets, the second row stopping short of
		/// the first. False when the plot faces no street or nothing fits
		private static bool Frontage(Work work, int p, List<Vector2[]> placed, QuarterCharacter terrace)
		{
			CellPlan plan = work.plan;
			BlockRecipe block = work.city.block;
			CellPlot plot = plan.plots[p];
			List<(Vector2 a, Vector2 b, Vector2 outward)> fronts = CityPlanner.Frontages(plan, plot);
			if (fronts.Count == 0)
			{
				return false;
			}
			int ring = Mathf.Clamp(plot.ring, 0, 2), made = 0;
			for (int f = 0; f < fronts.Count && f < 2; f++)
			{
				// (a second frontage only round a corner, not the far side of the same street)
				if (f == 1 && Mathf.Abs(Vector2.Dot(fronts[0].outward, fronts[1].outward)) > 0.7f)
				{
					break;
				}
				(Vector2 a, Vector2 b, Vector2 outward) = fronts[f];
				float run = (b - a).magnitude;
				Vector2 along = (b - a) / run, inward = -outward;
				if (terrace != null)
				{
					made += TerraceRow(work, p, f, a, along, outward, run, ring, terrace, placed);
					continue;
				}
				float start = block.sideGap[ring], end = run - block.sideGap[ring];
				float chance = WoodStands.Hash(plan.cell, Salt + 20 + f, p);
				foreach (BuildingChoice choice in RingRule.Tries(block.rings, plot.ring, chance))
				{
					Vector2 least = choice.Least(work.book.houseLeast);
					float widest = least.x * block.formMost;
					int count = Mathf.CeilToInt((end - start) / widest);
					bool passage = count >= 2 && WoodStands.Hash(plan.cell, Salt + 22, p) < block.passageChance;
					float each = (end - start - (passage ? block.passage : 0)) / Mathf.Max(count, 1);
					if (each < least.x)
					{
						continue;
					}
					int here = 0;
					for (int k = 0; k < count; k++)
					{
						float x = start + k * each + (passage && k >= count / 2 ? block.passage : 0);
						// (a plot narrowing behind its frontage: the building narrows and slides towards the row's middle, then goes shallower)
						bool done = false;
						for (float width = each; width >= least.x * block.slimmest - 0.01f && !done; width -= 1)
						{
							float slide = (each - width) / 2 * Mathf.Sign(run / 2 - (x + each / 2));
							Vector2 foot = a + along * (x + each / 2 + slide) + inward * block.buildingLine[ring];
							for (float depth = least.y * block.deepest; depth >= least.y * block.slimmest - 0.01f; depth -= 1)
							{
								Vector2 centre = foot + inward * depth / 2;
								Vector2[] box = CityPlanner.Box(centre, along, inward, width, depth);
								if (!CityPlanner.InsideAll(plot.corners, box) || placed.Exists(o => CityPlanner.Overlap(o, box)))
								{
									continue;
								}
								placed.Add(box);
								work.taken.Add((centre, Mathf.Max(width, depth) / 2));
								BuildingChoice which = choice;
								// (the row's others by the square take turns with the form after the first, so a row isn't one building copied)
								if (k % 2 == 1 && ring < block.alternateUnder)
								{
									BuildingChoice[] others = RingRule.Tries(block.rings, ring, WoodStands.Hash(plan.cell, Salt + 23 + k, p));
									if (others.Length > 0 && !others[0].house && CityComposer.Least(others[0].form).x <= width && CityComposer.Least(others[0].form).y <= depth)
									{
										which = others[0];
									}
								}
								Building(work, centre, outward, new Vector3(width, which.Code, depth), plan.cell * 31 + p * 7 + f * 3 + k);
								here++;
								done = true;
								break;
							}
						}
					}
					made += here;
					if (here > 0)
					{
						break;
					}
				}
			}
			return made > 0;
		}

		/// The smooth terrace along a frontage: bays on the quarter's building line from side to side of the frontage, no gap at the
		/// plot's sides so a row runs on into the next plot's, each bay a shop, a workshop or a home by the quarter's shares (fewer
		/// shops further from the square), its storeys the quarter's less one a ring out; how many it laid
		private static int TerraceRow(Work work, int p, int f, Vector2 a, Vector2 along, Vector2 outward, float run, int ring, QuarterCharacter character, List<Vector2[]> placed)
		{
			CellPlan plan = work.plan;
			TerraceRecipe terrace = work.city.terrace;
			CellPlot plot = plan.plots[p];
			Vector2 inward = -outward;
			float span = run - 2 * terrace.edge;
			int count = Mathf.Max(1, Mathf.CeilToInt(span / character.bay));
			float each = span / count;
			if (each < terrace.narrowest)
			{
				return 0;
			}
			int laid = 0;
			for (int k = 0; k < count; k++)
			{
				float x = terrace.edge + k * each;
				bool done = false;
				for (float width = each; width >= terrace.narrowest - 0.01f && !done; width -= 1)
				{
					float slide = (each - width) / 2 * Mathf.Sign(run / 2 - (x + each / 2));
					Vector2 foot = a + along * (x + each / 2 + slide) + inward * (character.line + ring * terrace.ringSetback);
					for (float depth = terrace.deepest; depth >= terrace.shallowest - 0.01f && !done; depth -= 1)
					{
						Vector2 centre = foot + inward * depth / 2;
						Vector2[] box = CityPlanner.Box(centre, along, inward, width, depth);
						if (!CityPlanner.InsideAll(plot.corners, box) || placed.Exists(o => CityPlanner.Overlap(o, box)))
						{
							continue;
						}
						placed.Add(box);
						work.taken.Add((centre, Mathf.Max(width, depth) / 2));
						float use = WoodStands.Hash(plan.cell, Salt + 30 + k + f * 7, p);
						float shops = character.shops * (ring == 0 ? 1 : terrace.outerShops), workshops = character.workshops * (ring == 0 ? 1 : terrace.outerWorkshops);
						CityComposer.Form form = use < shops ? CityComposer.Form.TerraceShop : use < shops + workshops ? CityComposer.Form.TerraceWorkshop : CityComposer.Form.TerraceHome;
						int flags = (WoodStands.Hash(plan.cell, Salt + 31 + k, p) < character.balconies ? CityComposer.Balconies : 0) | (character.sage ? CityComposer.Sage : 0);
						Building(work, centre, outward, new Vector3(width, (int)form + 2, depth), plan.cell * 31 + p * 7 + f * 3 + k,
							CityComposer.TerraceCode(Mathf.Max(terrace.fewestStoreys, character.storeys - ring), flags));
						laid++;
						done = true;
					}
				}
			}
			return laid;
		}

		/// A square's furnishing, trees at its corners and benches facing in, the square found as its widest path
		private static void Square(Work work)
		{
			CellPlan plan = work.plan;
			SquareRecipe recipe = work.city.square;
			CellPath square = CityPlanner.SquareOf(plan);
			if (square == null)
			{
				return;
			}
			Vector2 middle = (square.a + square.b) / 2;
			Vector2 along = (square.b - square.a).normalized, across = new Vector2(-along.y, along.x);
			// (its furnishing: lamp posts round it, planters at its corners, a fountain in a large one. Not a building of the province's
			// climate: it carries neither warmth nor wetness)
			plan.features.Add(new CellFeature
			{
				kind = CellFeatureKind.VillageBuilding, at = middle, facing = Mathf.Atan2(along.y, along.x), species = (byte)work.province,
				size = new Vector3(square.width - 2, (int)CityComposer.Form.Plaza + 2, (square.b - square.a).magnitude + square.width - 4),
				seed = (byte)(plan.cell % 251), scale = square.width >= recipe.fountainFrom ? CityComposer.WithFountain : 0,
			});
			byte species = PlantPalette.Tree(PlantPalette.Setting.Specimen, plan.band, plan.wetness, WoodStands.Hash(plan.cell, Salt + 4, 0));
			float half = square.width / 2;
			foreach (float x in new[] { -1f, 1f })
			{
				foreach (float y in new[] { -1f, 1f })
				{
					// (a small square's corners are kept open: its trees crowded it)
					Vector2 corner = middle + along * x * (half + 3) + across * y * (half - 3);
					if (square.width >= recipe.treesFrom)
					{
						CityPlanner.Add(plan, work.rules, CellFeatureKind.Tree, Occupant.Tree, corner, along, species);
					}
					Vector2 bench = middle + along * x * (half - 4) + across * y * (half - 2);
					CityPlanner.Add(plan, work.rules, CellFeatureKind.Bench, Occupant.Prop, bench, middle - bench, 0);
				}
			}
		}

		/// A green cell's planting: groves where a slow noise is over the threshold, each grove a kind of its own from the climate's
		/// (PlantPalette); along a river's banks its own trees; between the groves, meadow, grass with drifts of the climate's
		/// flowers; all clear of the paths and buildings. Benches by the paths
		private static void Planting(Work work, float threshold)
		{
			CellPlan plan = work.plan;
			PlantingRecipe recipe = work.city.planting;
			List<(Vector2 at, float radius)> taken = work.taken;
			Vector2 low = plan.corners[0], high = plan.corners[0];
			foreach (Vector2 corner in plan.corners)
			{
				low = Vector2.Min(low, corner);
				high = Vector2.Max(high, corner);
			}
			Vector3 world = plan.seed.normalized * 97;
			float Clump(Vector2 at) => Mathf.PerlinNoise(world.x + at.x * 0.025f, world.z + at.y * 0.025f);
			int i = 0;
			for (float x = low.x; x <= high.x; x += recipe.treeStep)
			{
				for (float y = low.y; y <= high.y; y += recipe.treeStep)
				{
					i++;
					Vector2 at = new Vector2(x, y) + new Vector2(WoodStands.Hash(plan.cell, Salt + 1, i) - 0.5f, WoodStands.Hash(plan.cell, Salt + 2, i) - 0.5f) * recipe.treeStep * 0.8f;
					if (!WorldStreets.Inside(plan.corners, at) || !CityPlanner.OffPaths(plan, at, recipe.pathClear) || taken.Exists(t => (t.at - at).magnitude < t.radius + recipe.buildingClear))
					{
						continue;
					}
					byte species;
					if (CityPlanner.FromWater(plan, at) < recipe.riverBank)
					{
						species = PlantPalette.Tree(PlantPalette.Setting.Riverside, plan.band, plan.wetness, WoodStands.Hash(plan.cell, Salt + 3, i));
					}
					else if (Clump(at) >= threshold)
					{
						// (a grove's trees one kind: the grove is the square of the grid it falls in)
						int grove = Mathf.FloorToInt((at.x - low.x) / recipe.groveSize) * 31 + Mathf.FloorToInt((at.y - low.y) / recipe.groveSize);
						species = PlantPalette.Tree(PlantPalette.Setting.Grove, plan.band, plan.wetness, WoodStands.Hash(plan.cell, Salt + 5, grove));
					}
					else
					{
						continue;
					}
					CityPlanner.Add(plan, work.rules, CellFeatureKind.Tree, Occupant.Tree, at, Vector2.right, species);
				}
			}

			// The meadow between the groves: grass, and drifts of flowers where a second noise is high
			int m = 0;
			for (float x = low.x; x <= high.x; x += recipe.meadowStep)
			{
				for (float y = low.y; y <= high.y; y += recipe.meadowStep)
				{
					m++;
					Vector2 at = new Vector2(x, y) + new Vector2(WoodStands.Hash(plan.cell, Salt + 6, m) - 0.5f, WoodStands.Hash(plan.cell, Salt + 7, m) - 0.5f) * recipe.meadowStep;
					if (Clump(at) > threshold - 0.06f || !WorldStreets.Inside(plan.corners, at) || !CityPlanner.OffPaths(plan, at, 0.6f) || CityPlanner.FromWater(plan, at) < 3 ||
					    taken.Exists(t => (t.at - at).magnitude < t.radius + 2))
					{
						continue;
					}
					float drift = Mathf.PerlinNoise(world.x + at.x * 0.06f + 41, world.z + at.y * 0.06f + 17);
					float keep = WoodStands.Hash(plan.cell, Salt + 8, m);
					if (drift > recipe.drift && keep < recipe.flowers)
					{
						CityPlanner.Plant(plan, work.rules, PlantPalette.Flower(plan.band, Mathf.PerlinNoise(world.x + at.x * 0.02f + 7, world.z + at.y * 0.02f)), at, m);
					}
					else if (keep < recipe.tufts)
					{
						CityPlanner.Plant(plan, work.rules, PlantPalette.Tuft, at, m);
					}
				}
			}

			int benches = 0;
			foreach (CellPath path in plan.paths)
			{
				float length = (path.b - path.a).magnitude;
				Vector2 along = (path.b - path.a) / Mathf.Max(length, 0.01f), side = new Vector2(-along.y, along.x);
				for (float d = recipe.benchFirst; d < length - 10 && benches < recipe.mostBenches; d += recipe.benchEvery)
				{
					Vector2 at = path.a + along * d + side * (path.width / 2 + 1.2f);
					if (WorldStreets.Inside(plan.corners, at) && CityPlanner.OffPaths(plan, at, 0.8f))
					{
						benches++;
						CityPlanner.Add(plan, work.rules, CellFeatureKind.Bench, Occupant.Prop, at, -side, 0);
					}
				}
			}
		}

		/// Reeds along a river's banks, in clumps, at the water's edge
		private static void Reeds(Work work)
		{
			CellPlan plan = work.plan;
			PlantingRecipe recipe = work.city.planting;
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
					for (float d = 0; d < length; d += recipe.reedStep)
					{
						n++;
						if (Mathf.PerlinNoise(a.x * 0.08f + d * 0.08f, a.y * 0.08f) < recipe.reedNoise)
						{
							continue;
						}
						float half = Mathf.Lerp(piece.widths[k], piece.widths[k + 1], d / Mathf.Max(length, 0.01f)) / 2;
						foreach (float s in new[] { -1f, 1f })
						{
							Vector2 at = a + along * d + side * s * (half + 0.8f + WoodStands.Hash(plan.cell, Salt + 9, n) * 1.6f);
							if (CityPlanner.OffPaths(plan, at, 0.5f))
							{
								CityPlanner.Plant(plan, work.rules, PlantPalette.Reeds, at, n, Occupant.BankPlant);
							}
						}
					}
				}
			}
		}

		/// Avenues along a built cell's streets: a tree every so far either side, one kind a street (the street's ends choose it, so
		/// every cell along it plants the same), clear of the buildings, the paths and the square
		private static void Avenues(Work work)
		{
			CellPlan plan = work.plan;
			PlantingRecipe recipe = work.city.planting;
			foreach (CellPath path in plan.paths)
			{
				if (path.kind != PathKind.Street || CityPlanner.IsSquare(path))
				{
					continue;
				}
				Vector3 wa = plan.ToWorld(path.a).normalized * 6000, wb = plan.ToWorld(path.b).normalized * 6000;
				int key = Mathf.RoundToInt(wa.x + wb.x) * 73856093 ^ Mathf.RoundToInt(wa.y + wb.y) * 19349663 ^ Mathf.RoundToInt(wa.z + wb.z) * 83492791;
				byte species = PlantPalette.Tree(PlantPalette.Setting.Street, plan.band, plan.wetness, WoodStands.Hash(key, Salt + 10, 0));
				float length = (path.b - path.a).magnitude;
				Vector2 along = (path.b - path.a) / Mathf.Max(length, 0.01f), side = new Vector2(-along.y, along.x);
				for (float d = recipe.avenueFirst; d < length - recipe.avenueLast; d += recipe.avenueStep)
				{
					foreach (float s in new[] { -1f, 1f })
					{
						Vector2 at = path.a + along * d + side * s * (path.width / 2 + recipe.avenueOut);
						if (WorldStreets.Inside(plan.corners, at) && CityPlanner.OffPaths(plan, at, 0.9f) && !work.taken.Exists(t => (t.at - at).magnitude < t.radius + 1.5f))
						{
							CityPlanner.InGarden(plan, work.rules, at, along, species);
						}
					}
				}
			}
		}

		/// Fruit trees in the frayed edge: two beside each allotment, one behind each garden house
		private static void GardenFruit(Work work)
		{
			CellPlan plan = work.plan;
			PlantingRecipe recipe = work.city.planting;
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
					? new List<Vector2> { feature.at + side * (feature.size.x / 2 + recipe.besideAllotment), feature.at - side * (feature.size.x / 2 + recipe.besideAllotment) }
					: new List<Vector2> { feature.at - front * (feature.size.z / 2 + recipe.behindHouse) };
				foreach (Vector2 at in spots)
				{
					if (CityPlanner.OffPaths(plan, at, 1) && !work.taken.Exists(t => (t.at - at).magnitude < t.radius * 0.8f))
					{
						CityPlanner.InGarden(plan, work.rules, at, front, PlantPalette.Fruit);
					}
				}
			}
		}
	}
}
