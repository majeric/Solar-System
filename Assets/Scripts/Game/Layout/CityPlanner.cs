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

		/// The ring's towers' share of the planet's heights: its cells are half the size across, and its far side is overhead
		private const float RingTowers = 0.5f;

		/// How far trees keep from a path's edge, and from a building (m); the trees' grid (m)
		private const float PathClear = 2.5f, BuildingClear = 6, TreeStep = 12;

		/// A grove's size, the meadow's spacing, how far from the water a bank's trees stand, and an avenue's spacing (m)
		private const float GroveSize = 26, MeadowStep = 3.5f, RiverBank = 10, AvenueStep = 11;

		private const int Salt = 900;

		/// The provinces whose cities have their own family of buildings so far (Majeric, 2026-11-06: "we're still doing each regions
		/// design, yeah?"): the others' cities are laid out, planted and their squares furnished, their buildings held until theirs exists
		private static readonly HashSet<string> Families = new HashSet<string> { "Saltmere", "Carrowmoor", "Appleforth" };

		private static readonly Dictionary<(ISurface, int), (int stamp, List<CellFeature> features)> Known = new Dictionary<(ISurface, int), (int, List<CellFeature>)>();

		/// The cell's buildings and planting among its features, if it's a cell of a city laid out by role; false otherwise
		public static bool Gather(CellPlan plan)
		{
			// (the same rules, read from the recipe book: RecipePlanners)
			if (RecipePlanners.On)
			{
				return RecipeCities.Gather(plan);
			}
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
			// (the capital's arcology fills its cell: nothing else of the city's is built there)
			if (Heroes.Arcology(plan))
			{
				return;
			}
			string province = LayoutEdges.ProvinceOf(plan);
			int index = System.Array.IndexOf(Provinces.Names, province);
			if (index < 0)
			{
				return;
			}
			bool family = Families.Contains(province);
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
					if (family)
					{
						Towers(plan, rules, index, warmth, wetness, taken);
					}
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
					if (family)
					{
						Buildings(plan, index, warmth, wetness, taken);
					}
					if (role is CellRole.Square or CellRole.Civic)
					{
						Square(plan, rules, index);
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
			// (the capital's arcology in place of its towers: Heroes.Arcology)
			if (Heroes.TowersGiveWay(plan))
			{
				return;
			}
			// (the ring's cells are half the planet's across, and its park's paths leave less room between them: where a tower of the
			// full footprint finds no place, a slimmer one is tried)
			foreach (float share in plan.surface == SphereSurface.Instance ? new[] { 1f } : new[] { 1f, 0.85f, 0.7f })
			{
				if (Towers(plan, rules, province, warmth, wetness, taken, CityComposer.Least(CityComposer.Form.SkyTower) * share) > 0)
				{
					break;
				}
			}
		}

		/// The towers of one footprint; how many found room
		private static int Towers(CellPlan plan, ClaimRules rules, int province, float warmth, float wetness, List<(Vector2 at, float radius)> taken, Vector2 size)
		{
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
					wetness = wetness, scale = TowerHeights[number] * (plan.surface == SphereSurface.Instance ? 1 : RingTowers),
				});
				number++;
			}
			return number;
		}

		/// A quarter's, the civic square's or the gardens' buildings, a plot each, by its ring: by the square market rows, terraces, courts
		/// and now and then a pebble tower; then terraces, courts and town houses; then town houses and earth houses; earth houses at the
		/// quarter's edge with every other plot left as garden; in the gardens an earth house or an allotment
		private static void Buildings(CellPlan plan, int province, float warmth, float wetness, List<(Vector2 at, float radius)> taken)
		{
			CellRole role = CityRoles.Of(plan.surface, plan.cell);
			bool built = role is CellRole.Square or CellRole.Civic or CellRole.Quarter;
			Character character = CharacterOf(plan, role);
			List<Vector2[]> placed = new List<Vector2[]>();
			int first = plan.features.Count;
			Vector2 hall = role == CellRole.Civic ? Hall(plan, province, warmth, wetness, taken, placed) : new Vector2(float.NaN, float.NaN);
			for (int p = 0; p < plan.plots.Count; p++)
			{
				CellPlot plot = plan.plots[p];
				float chance = WoodStands.Hash(plan.cell, Salt, p);
				if (plot.ring == 3 && chance < 0.45f)
				{
					continue;
				}
				// (the hall's ground)
				if (!float.IsNaN(hall.x) && plot.corners.Length > 0 && (Middle(plot.corners) - hall).magnitude < HallSize / 2 + 4)
				{
					continue;
				}
				// (a quarter's plots build to the street, Majeric's "blocks and frontages", 2026-11-05: rows along their building
				// lines, the corners turned; a plot with no street to face keeps its building in its middle)
				bool outer = plot.ring is 3 or WorldStreets.GardenHouse;
				if ((built && plot.ring <= 2 || outer) && Frontage(plan, p, province, warmth, wetness, taken, placed, built && plot.ring <= character.TerraceRings ? character : null))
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
				if (built && plot.ring <= 2)
				{
					if (chance < 0.55f && TownPlanner.Fits(plan, plot, CityComposer.Least(CityComposer.Form.Allotment), out Vector2 middle, out Vector2 toward, out Vector2 room))
					{
						room = Vector2.Min(room, CityComposer.Least(CityComposer.Form.Allotment) * 2.2f);
						plan.features.Add(new CellFeature
						{
							kind = CellFeatureKind.VillageBuilding, at = middle, facing = Mathf.Atan2(toward.y, toward.x), species = (byte)province,
							size = new Vector3(room.x, (int)CityComposer.Form.Allotment + 2, room.y), seed = (byte)((plan.cell * 31 + p) % 251), warmth = warmth,
							wetness = wetness,
						});
					}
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
			FreeEnds(plan, first);
		}

		/// A quarter's character (Majeric, 2026-11-06: "each quarter its own character": density, setbacks, proportions, planting), so you
		/// know where you are without a map: how many storeys its terraces stand by its square, how far out from the square they run (by
		/// ring), where its building line stands, its bays' widest, its shares of shops and workshops by the square, how often a home has
		/// balconies, and whether its shops' awnings are sage
		private sealed class Character
		{
			public string Name;
			public int Storeys, TerraceRings;
			public float Line, Bay, Shops, Workshops, Balconies;
			public bool Sage;
		}

		/// The four quarters' characters, a quarter taking one by its square's place among the city's squares; the civic square the
		/// market's, a storey higher
		private static readonly Character[] Characters =
		{
			new Character { Name = "Market", Storeys = 4, TerraceRings = 1, Line = 0.3f, Bay = 11, Shops = 0.6f, Workshops = 0.1f, Balconies = 0.4f },
			new Character { Name = "Makers", Storeys = 3, TerraceRings = 1, Line = 1.5f, Bay = 14, Shops = 0.15f, Workshops = 0.6f, Balconies = 0.2f, Sage = true },
			new Character { Name = "Learning", Storeys = 5, TerraceRings = 2, Line = 2.5f, Bay = 12, Shops = 0.15f, Workshops = 0.05f, Balconies = 0.9f },
			new Character { Name = "Harbour", Storeys = 3, TerraceRings = 2, Line = 0.6f, Bay = 9, Shops = 0.35f, Workshops = 0.25f, Balconies = 0.6f },
		};

		private static readonly Character Civic = new Character { Name = "Civic", Storeys = 5, TerraceRings = 1, Line = 0.3f, Bay = 11, Shops = 0.55f, Workshops = 0.05f, Balconies = 0.5f };

		/// A cell's quarter's character: a square's own, a quarter cell's square's (the square among its neighbours), the civic square's
		private static Character CharacterOf(CellPlan plan, CellRole role)
		{
			if (role == CellRole.Civic)
			{
				return Civic;
			}
			List<int> squares = CityRoles.CellsOf(plan.surface, CellRole.Square);
			int square = role == CellRole.Square ? plan.cell : -1;
			foreach (int n in plan.neighbours ?? new int[0])
			{
				if (square < 0 && n >= 0 && CityRoles.Of(plan.surface, n) == CellRole.Square)
				{
					square = n;
				}
			}
			int index = squares.IndexOf(square);
			return Characters[(index >= 0 ? index : plan.cell) % Characters.Length];
		}

		/// The civic hall's footprint (m across)
		private const float HallSize = 24;

		/// The civic hall beside the civic square, across it from its main street, on whichever side has room, facing the square; where
		/// it stands, or NaN
		private static Vector2 Hall(CellPlan plan, int province, float warmth, float wetness, List<(Vector2 at, float radius)> taken, List<Vector2[]> placed)
		{
			CellPath square = SquareOf(plan);
			if (square == null)
			{
				return new Vector2(float.NaN, float.NaN);
			}
			ClaimRules rules = FarmPlanner.RulesFor(plan.surface);
			Vector2 middle = (square.a + square.b) / 2, along = (square.b - square.a).normalized, across = new Vector2(-along.y, along.x);
			foreach (float side in new[] { 1f, -1f })
			{
				Vector2 at = middle + across * side * (square.width / 2 + 1.6f + HallSize / 2);
				if (!Room(plan, rules, at, HallSize / 2 - 2))
				{
					continue;
				}
				Vector2 front = -across * side;
				taken.Add((at, HallSize / 2));
				placed.Add(Box(at, new Vector2(front.y, -front.x), -front, HallSize, HallSize));
				plan.features.Add(new CellFeature
				{
					kind = CellFeatureKind.VillageBuilding, at = at, facing = Mathf.Atan2(front.y, front.x), species = (byte)province,
					size = new Vector3(HallSize, (int)CityComposer.Form.CivicHall + 2, HallSize), seed = (byte)(plan.cell % 251), warmth = warmth, wetness = wetness,
				});
				return at;
			}
			return new Vector2(float.NaN, float.NaN);
		}

		/// The widest square of a cell's ways, or null
		internal static CellPath SquareOf(CellPlan plan)
		{
			CellPath square = null;
			foreach (CellPath path in plan.paths)
			{
				if (IsSquare(path) && (square == null || path.width > square.width))
				{
					square = path;
				}
			}
			return square;
		}

		internal static Vector2 Middle(Vector2[] corners)
		{
			Vector2 middle = Vector2.zero;
			foreach (Vector2 corner in corners)
			{
				middle += corner / corners.Length;
			}
			return middle;
		}

		/// Which of the terraces' ends stand free (no neighbour's end within a metre): those are rounded off, the rest meet flat
		internal static void FreeEnds(CellPlan plan, int first)
		{
			List<(int index, Vector2 left, Vector2 right)> bays = new List<(int, Vector2, Vector2)>();
			for (int i = first; i < plan.features.Count; i++)
			{
				CellFeature feature = plan.features[i];
				int form = (int)feature.size.y - 2;
				if (feature.kind != CellFeatureKind.VillageBuilding || form < (int)CityComposer.Form.TerraceShop || form > (int)CityComposer.Form.TerraceHome)
				{
					continue;
				}
				Vector2 front = new Vector2(Mathf.Cos(feature.facing), Mathf.Sin(feature.facing)), right = new Vector2(front.y, -front.x);
				bays.Add((i, feature.at - right * feature.size.x / 2, feature.at + right * feature.size.x / 2));
			}
			foreach ((int index, Vector2 left, Vector2 right) in bays)
			{
				int flags = Mathf.RoundToInt(plan.features[index].scale) / 10;
				int storeys = Mathf.RoundToInt(plan.features[index].scale) % 10;
				bool leftMet = false, rightMet = false;
				foreach ((int other, Vector2 otherLeft, Vector2 otherRight) in bays)
				{
					if (other == index)
					{
						continue;
					}
					leftMet |= Mathf.Min((otherLeft - left).magnitude, (otherRight - left).magnitude) < 1.2f;
					rightMet |= Mathf.Min((otherLeft - right).magnitude, (otherRight - right).magnitude) < 1.2f;
				}
				flags |= (leftMet ? 0 : CityComposer.FreeLeft) | (rightMet ? 0 : CityComposer.FreeRight);
				plan.features[index].scale = CityComposer.TerraceCode(storeys, flags);
			}
		}

		/// How far a ring's building line stands back from its plot's street edge (m): on it by the square, a little back further out
		private static readonly float[] BuildingLine = { 0.3f, 1.2f, 3 };

		/// How far a ring's buildings keep from their plot's sides (m): the rows by the square meet their neighbours, the outer ones stand apart
		private static readonly float[] SideGap = { 0.2f, 0.4f, 2.2f };

		/// A frontage's least length, how near the street its edge lies (m), and how square to the street it runs (the cosine)
		private const float FrontageLeast = 7, FrontageReach = 4, FrontageSquare = 0.85f;

		/// A passage left between two buildings of a row, now and then, so a long frontage has a way through to the gardens behind (m)
		private const float Passage = 3.5f;

		/// A plot's buildings along its frontages, best first: a row on its building line, each building as wide as its form allows,
		/// the row filling the frontage from side to side; a corner plot builds along both streets, the second row stopping short of
		/// the first. False when the plot faces no street or nothing fits
		private static bool Frontage(CellPlan plan, int p, int province, float warmth, float wetness, List<(Vector2 at, float radius)> taken, List<Vector2[]> placed,
			Character terrace)
		{
			CellPlot plot = plan.plots[p];
			List<(Vector2 a, Vector2 b, Vector2 outward)> fronts = Frontages(plan, plot);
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
					made += TerraceRow(plan, p, f, a, along, outward, run, ring, terrace, province, warmth, wetness, taken, placed);
					continue;
				}
				float start = SideGap[ring], end = run - SideGap[ring];
				float chance = WoodStands.Hash(plan.cell, Salt + 20 + f, p);
				foreach (CityComposer.Form? form in Choices(plot.ring, chance))
				{
					Vector2 least = form.HasValue ? CityComposer.Least(form.Value) : new Vector2(11, 9.5f);
					float widest = least.x * 1.7f;
					int count = Mathf.CeilToInt((end - start) / widest);
					bool passage = count >= 2 && WoodStands.Hash(plan.cell, Salt + 22, p) < 0.3f;
					float each = (end - start - (passage ? Passage : 0)) / Mathf.Max(count, 1);
					if (each < least.x)
					{
						continue;
					}
					int here = 0;
					for (int k = 0; k < count; k++)
					{
						float x = start + k * each + (passage && k >= count / 2 ? Passage : 0);
						// (a plot narrowing behind its frontage: the building narrows and slides towards the row's middle, then goes shallower)
						bool done = false;
						for (float width = each; width >= least.x * 0.85f - 0.01f && !done; width -= 1)
						{
							float slide = (each - width) / 2 * Mathf.Sign(run / 2 - (x + each / 2));
							Vector2 foot = a + along * (x + each / 2 + slide) + inward * BuildingLine[ring];
							for (float depth = least.y * 1.4f; depth >= least.y * 0.85f - 0.01f; depth -= 1)
							{
								Vector2 centre = foot + inward * depth / 2;
								Vector2[] box = Box(centre, along, inward, width, depth);
								if (!InsideAll(plot.corners, box) || placed.Exists(o => Overlap(o, box)))
								{
									continue;
								}
								placed.Add(box);
								taken.Add((centre, Mathf.Max(width, depth) / 2));
								CityComposer.Form? which = form;
								// (the row's others by the square take turns with the form after the first, so a row isn't one building copied)
								if (k % 2 == 1 && ring < 2)
								{
									CityComposer.Form?[] choices = Choices(ring, WoodStands.Hash(plan.cell, Salt + 23 + k, p));
									which = choices[0].HasValue && CityComposer.Least(choices[0].Value).x <= width && CityComposer.Least(choices[0].Value).y <= depth ? choices[0] : form;
								}
								plan.features.Add(new CellFeature
								{
									kind = CellFeatureKind.VillageBuilding, at = centre, facing = Mathf.Atan2(outward.y, outward.x), species = (byte)province,
									size = new Vector3(width, which.HasValue ? (int)which.Value + 2 : 1, depth), seed = (byte)((plan.cell * 31 + p * 7 + f * 3 + k) % 251),
									warmth = warmth, wetness = wetness,
								});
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

		/// The smooth terrace along a frontage (concept A): bays on the quarter's building line from side to side of the frontage, no gap at
		/// the plot's sides so a row runs on into the next plot's, each bay a shop, a workshop or a home by the quarter's shares (fewer shops
		/// further from the square), its storeys the quarter's less one a ring out; how many it laid
		private static int TerraceRow(CellPlan plan, int p, int f, Vector2 a, Vector2 along, Vector2 outward, float run, int ring, Character character, int province,
			float warmth, float wetness, List<(Vector2 at, float radius)> taken, List<Vector2[]> placed)
		{
			const float Narrowest = 7, Deepest = 13, Shallowest = 9.5f, Edge = 0.05f;
			CellPlot plot = plan.plots[p];
			Vector2 inward = -outward;
			float span = run - 2 * Edge;
			int count = Mathf.Max(1, Mathf.CeilToInt(span / character.Bay));
			float each = span / count;
			if (each < Narrowest)
			{
				return 0;
			}
			int laid = 0;
			for (int k = 0; k < count; k++)
			{
				float x = Edge + k * each;
				bool done = false;
				for (float width = each; width >= Narrowest - 0.01f && !done; width -= 1)
				{
					float slide = (each - width) / 2 * Mathf.Sign(run / 2 - (x + each / 2));
					Vector2 foot = a + along * (x + each / 2 + slide) + inward * (character.Line + ring * 0.6f);
					for (float depth = Deepest; depth >= Shallowest - 0.01f && !done; depth -= 1)
					{
						Vector2 centre = foot + inward * depth / 2;
						Vector2[] box = Box(centre, along, inward, width, depth);
						if (!InsideAll(plot.corners, box) || placed.Exists(o => Overlap(o, box)))
						{
							continue;
						}
						placed.Add(box);
						taken.Add((centre, Mathf.Max(width, depth) / 2));
						float use = WoodStands.Hash(plan.cell, Salt + 30 + k + f * 7, p);
						float shops = character.Shops * (ring == 0 ? 1 : 0.5f), workshops = character.Workshops * (ring == 0 ? 1 : 0.8f);
						CityComposer.Form form = use < shops ? CityComposer.Form.TerraceShop : use < shops + workshops ? CityComposer.Form.TerraceWorkshop : CityComposer.Form.TerraceHome;
						int flags = (WoodStands.Hash(plan.cell, Salt + 31 + k, p) < character.Balconies ? CityComposer.Balconies : 0) | (character.Sage ? CityComposer.Sage : 0);
						plan.features.Add(new CellFeature
						{
							kind = CellFeatureKind.VillageBuilding, at = centre, facing = Mathf.Atan2(outward.y, outward.x), species = (byte)province,
							size = new Vector3(width, (int)form + 2, depth), seed = (byte)((plan.cell * 31 + p * 7 + f * 3 + k) % 251), warmth = warmth, wetness = wetness,
							scale = CityComposer.TerraceCode(Mathf.Max(2, character.Storeys - ring), flags),
						});
						laid++;
						done = true;
					}
				}
			}
			return laid;
		}

		/// A plot's edges lying along a street (or a square, a park's or an edge path) within reach and square to it, longest first, each
		/// with the way out to the street
		internal static List<(Vector2 a, Vector2 b, Vector2 outward)> Frontages(CellPlan plan, CellPlot plot)
		{
			List<(Vector2 a, Vector2 b, Vector2 outward)> found = new List<(Vector2, Vector2, Vector2)>();
			Vector2 middle = Vector2.zero;
			foreach (Vector2 corner in plot.corners)
			{
				middle += corner / plot.corners.Length;
			}
			int n = plot.corners.Length;
			for (int i = 0; i < n; i++)
			{
				Vector2 a = plot.corners[i], b = plot.corners[(i + 1) % n];
				float length = (b - a).magnitude;
				if (length < FrontageLeast)
				{
					continue;
				}
				Vector2 along = (b - a) / length, outward = new Vector2(along.y, -along.x);
				if (Vector2.Dot(outward, (a + b) / 2 - middle) < 0)
				{
					outward = -outward;
				}
				foreach (CellPath path in plan.paths)
				{
					if (path.kind == PathKind.RiverWalk)
					{
						continue;
					}
					Vector2 way = path.b - path.a;
					// (a square's sides face it whichever way they run; a street's must run along it)
					float to = ClaimRules.Distance((a + b) / 2, path.a, path.b, out float on);
					bool facing = IsSquare(path) ? Vector2.Dot(outward, (Vector2.Lerp(path.a, path.b, on) - (a + b) / 2).normalized) > 0.5f
						: way.sqrMagnitude >= 1 && Mathf.Abs(Vector2.Dot(along, way.normalized)) >= FrontageSquare;
					if (!facing || to < 0.01f)
					{
						continue;
					}
					if (ClaimRules.Distance((a + b) / 2, path.a, path.b, out float _) - path.width / 2 < FrontageReach)
					{
						found.Add((a, b, outward));
						break;
					}
				}
			}
			found.Sort((x, y) => (y.b - y.a).sqrMagnitude.CompareTo((x.b - x.a).sqrMagnitude));
			return found;
		}

		/// Whether a way is a square: short and wide, paved at its quarter's heart (WorldStreets.SquareSpot)
		internal static bool IsSquare(CellPath path) => path.width >= WorldStreets.SquareLeast - 0.5f && (path.b - path.a).magnitude < path.width;

		/// A rectangle's four corners: centred, its width along, its depth inward
		internal static Vector2[] Box(Vector2 centre, Vector2 along, Vector2 inward, float width, float depth) => new[]
		{
			centre - along * width / 2 - inward * depth / 2, centre + along * width / 2 - inward * depth / 2,
			centre + along * width / 2 + inward * depth / 2, centre - along * width / 2 + inward * depth / 2,
		};

		internal static bool InsideAll(Vector2[] polygon, Vector2[] points)
		{
			foreach (Vector2 point in points)
			{
				if (!WorldStreets.Inside(polygon, point))
				{
					return false;
				}
			}
			return true;
		}

		/// Whether two rectangles overlap, by the separating axes of their sides (a sliver under 0.2 m is let pass: rows meet)
		internal static bool Overlap(Vector2[] x, Vector2[] y)
		{
			foreach (Vector2[] shape in new[] { x, y })
			{
				for (int i = 0; i < 2; i++)
				{
					Vector2 axis = (shape[i + 1] - shape[i]).normalized;
					float xLow = float.MaxValue, xHigh = float.MinValue, yLow = float.MaxValue, yHigh = float.MinValue;
					foreach (Vector2 p in x)
					{
						xLow = Mathf.Min(xLow, Vector2.Dot(p, axis));
						xHigh = Mathf.Max(xHigh, Vector2.Dot(p, axis));
					}
					foreach (Vector2 p in y)
					{
						yLow = Mathf.Min(yLow, Vector2.Dot(p, axis));
						yHigh = Mathf.Max(yHigh, Vector2.Dot(p, axis));
					}
					if (xHigh <= yLow + 0.2f || yHigh <= xLow + 0.2f)
					{
						return false;
					}
				}
			}
			return true;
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
		internal static void Square(CellPlan plan, ClaimRules rules, int province)
		{
			CellPath square = null;
			foreach (CellPath path in plan.paths)
			{
				if (IsSquare(path) && (square == null || path.width > square.width))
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
			// (its furnishing: lamp posts round it, planters at its corners, a fountain in a large one; Majeric's concept A, 2026-11-06)
			plan.features.Add(new CellFeature
			{
				kind = CellFeatureKind.VillageBuilding, at = middle, facing = Mathf.Atan2(along.y, along.x), species = (byte)province,
				size = new Vector3(square.width - 2, (int)CityComposer.Form.Plaza + 2, (square.b - square.a).magnitude + square.width - 4),
				seed = (byte)(plan.cell % 251), scale = square.width >= 18 ? CityComposer.WithFountain : 0,
			});
			byte species = PlantPalette.Tree(PlantPalette.Setting.Specimen, plan.band, plan.wetness, WoodStands.Hash(plan.cell, Salt + 4, 0));
			float half = square.width / 2;
			foreach (float x in new[] { -1f, 1f })
			{
				foreach (float y in new[] { -1f, 1f })
				{
					// (a small square's corners are kept open: its trees crowded it)
					Vector2 corner = middle + along * x * (half + 3) + across * y * (half - 3);
					if (square.width >= 20)
					{
						Add(plan, rules, CellFeatureKind.Tree, Occupant.Tree, corner, along, species);
					}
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
		internal static void Avenues(CellPlan plan, ClaimRules rules, List<(Vector2 at, float radius)> taken)
		{
			foreach (CellPath path in plan.paths)
			{
				if (path.kind != PathKind.Street || IsSquare(path))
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
		internal static void Orchards(CellPlan plan, ClaimRules rules, List<(Vector2 at, float radius)> taken)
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
		internal static float FromWater(CellPlan plan, Vector2 at)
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
		internal static void Plant(CellPlan plan, ClaimRules rules, byte species, Vector2 at, int number, Occupant who = Occupant.Plant)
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
		internal static bool OffPaths(CellPlan plan, Vector2 at, float clear)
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
		internal static bool Room(CellPlan plan, ClaimRules rules, Vector2 at, float radius)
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
		internal static Vector2 Toward(CellPlan plan, Vector2 at)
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
		internal static void InGarden(CellPlan plan, ClaimRules rules, Vector2 at, Vector2 facing, byte species)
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
		internal static void Add(CellPlan plan, ClaimRules rules, CellFeatureKind kind, Occupant who, Vector2 at, Vector2 facing, byte species)
		{
			if (WorldStreets.Inside(plan.corners, at) && rules.Allows(plan, at, who))
			{
				plan.features.Add(new CellFeature { kind = kind, at = at, facing = Mathf.Atan2(facing.y, facing.x), species = species });
			}
		}
	}
}
