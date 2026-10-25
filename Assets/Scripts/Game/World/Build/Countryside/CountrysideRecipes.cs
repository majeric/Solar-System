using System.Collections.Generic;
using System.Linq;
using Heliopause.GeometryNodes;
using HumbleAbode;
using UnityEngine;

namespace World
{
	/// What each countryside cell grows, from its use in the plan, its province and its climate band: crop rows along
	/// the cell's long axis, the kit's farm and industry structures in a yard on the side towards the settlement that
	/// works it, the province's boundary round it (stone walls, hedges, banks with hedges, or open country with lines
	/// of cypress), and for woods and wild ground the kit's trees and shrubs for the biome and band, evenly spaced, with
	/// a ride and a row of standards where a wood meets fields or a town. Rough by design: one pass that reads right
	/// from the air and at eye level, to be refined use by use.
	public static class CountrysideRecipes
	{
		/// Grow woods and the wild's trees by Kerr's seeding (off: the even lattice of the first pass, for comparisons)
		public static bool KerrWoods = true;

		/// A cell holds its use rather than being filled by it (Majeric, 2026-10-25: "a cell should contain a farm or
		/// two, not that the cell should be a farm"): a farm cell one or two compact holdings, a works its own ground,
		/// the rest open tended ground (off: every cell filled edge to edge, for comparisons)
		public static bool Contain = true;

		/// Everything a filler needs besides the cell
		public sealed class Context
		{
			public CountrysideLibrary Library;
			public WorldPlan Plan;
			public float Sea;

			/// The forest cells grown as true woods (ChooseWoods); the rest are open ground with copses
			public HashSet<int> Woods = new();
		}

		/// The share of forest cells that are true woods, the rest open tended ground with copses (Majeric, 2026-10-25:
		/// "copses of trees and not entire Voronoi cells filled with trees")
		public const float WoodShare = 1 / 8f;

		/// The forest cells to grow as true woods: an eighth of them, those deepest in the plan's big forests (the most
		/// forest neighbours), a little shuffled, and never two side by side, so a big forest reads as woods standing
		/// in open country rather than one solid block
		public static HashSet<int> ChooseWoods(WorldPlan plan)
		{
			List<(float score, int id)> forests = new List<(float score, int id)>();
			foreach (PlanCell c in plan.cells)
			{
				if (!c.Dry || !IsForest((Use)c.use) || c.neighbours == null || c.neighbours.Length == 0)
				{
					continue;
				}

				int forest = 0;
				foreach (int n in c.neighbours)
				{
					if (IsForest((Use)plan.cells[n].use))
					{
						forest++;
					}
				}

				forests.Add((forest / (float)c.neighbours.Length + 0.35f * Unit(c.id, 60), c.id));
			}

			forests.Sort((a, b) => b.score.CompareTo(a.score));
			HashSet<int> woods = new HashSet<int>();
			int count = Mathf.CeilToInt(forests.Count * WoodShare);
			foreach ((float _, int id) in forests)
			{
				if (woods.Count >= count)
				{
					break;
				}

				bool beside = false;
				foreach (int n in plan.cells[id].neighbours)
				{
					beside |= woods.Contains(n);
				}

				if (!beside)
				{
					woods.Add(id);
				}
			}

			return woods;
		}

		/// Is this use one the countryside builds (farms, industry, woods, the wild)
		public static bool Builds(Use use) => use is >= Use.Gardens and <= Use.Fell and not Use.RailDepot;

		public static bool IsForest(Use use) => use is >= Use.Rainforest and <= Use.BirchWood;

		public static bool IsWild(Use use) => use is >= Use.WildHeath and <= Use.Fell;

		public static bool IsFarm(Use use) => Builds(use) && !IsForest(use) && !IsWild(use);

		private enum Enclosure
		{
			Wall,
			Hedge,
			Bank,
			Open,
		}

		/// The province's enclosure (the world builder's brief: walls in the hills and the cold, hedges in Appleforth,
		/// banks on Saltmere's coast, open country in Dryfield)
		private static Enclosure EnclosureOf(string province) => province switch
		{
			"Appleforth" => Enclosure.Hedge,
			"Saltmere" => Enclosure.Bank,
			"Dryfield" => Enclosure.Open,
			_ => Enclosure.Wall,
		};

		private static float Unit(int cell, int salt) => (float)PlanRandom.Unit(cell, salt, 7177);

		public static KitBands BandOf(PlanCell c) => KitCatalogue.Band((ClimateBand)Mathf.Clamp(c.band, 0, 4));

		/// The kit's flag for a province's name
		public static KitProvinces ProvinceOf(WorldPlan plan, PlanCell c) =>
			c.province >= 0 && c.province < plan.provinces.Length ? KitCatalogue.Province(plan.provinces[c.province].name) : KitProvinces.HumbleAbode;

		/// The cell's contents (everything but the near details)
		public static void Fill(CountrysideCell cell, Context ctx)
		{
			Use use = (Use)cell.Plan.use;
			if (IsForest(use))
			{
				Forest(cell, ctx, use);
			}
			else if (IsWild(use))
			{
				Wild(cell, ctx, use);
			}
			else
			{
				Farm(cell, ctx, use);
			}
		}

		// ---------------------------------------------------------------------------------------------------------
		// Farms and industry

		private sealed class Crop
		{
			public string Ridge;
			public Color Colour;
			public float Spacing, Width, Height;
			public string[] Detail;
			public float DetailHeight;
		}

		private static readonly Crop Wheat = new() { Ridge = "Wheat ridge", Colour = new Color(0.80f, 0.68f, 0.34f, 1), Spacing = 3.2f, Width = 2.4f, Height = 0.8f, Detail = new[] { "Wheat" }, DetailHeight = 0.9f };
		private static readonly Crop Barley = new() { Ridge = "Barley ridge", Colour = new Color(0.72f, 0.70f, 0.40f, 1), Spacing = 3.2f, Width = 2.4f, Height = 0.7f, Detail = new[] { "Wheat" }, DetailHeight = 0.75f };
		private static readonly Crop Greens = new() { Ridge = "Greens ridge", Colour = new Color(0.30f, 0.50f, 0.20f, 1), Spacing = 2.2f, Width = 1.1f, Height = 0.4f, Detail = new[] { "Greens", "Kale" }, DetailHeight = 0.45f };
		private static readonly Crop Lavender = new() { Ridge = "Lavender ridge", Colour = new Color(0.52f, 0.44f, 0.70f, 1), Spacing = 2.4f, Width = 1.0f, Height = 0.6f, Detail = new[] { "Lavender Rows" }, DetailHeight = 0.6f };
		private static readonly Crop Sunflowers = new() { Ridge = "Sunflower ridge", Colour = new Color(0.62f, 0.62f, 0.18f, 1), Spacing = 2.6f, Width = 1.0f, Height = 1.5f, Detail = new[] { "Sunflower" }, DetailHeight = 1.9f };
		private static readonly Crop Garden = new() { Ridge = "Garden ridge", Colour = new Color(0.34f, 0.52f, 0.24f, 1), Spacing = 2.0f, Width = 1.1f, Height = 0.45f, Detail = new[] { "Kale", "Tomato", "Pumpkin", "Greens", "Lavender Rows" }, DetailHeight = 0.6f };

		/// A held pasture's grazed sward: low, wide, a richer green than the open ground (no plants made near)
		private static readonly Crop Sward = new() { Ridge = "Pasture sward", Colour = new Color(0.40f, 0.56f, 0.24f, 1), Spacing = 5f, Width = 5.3f, Height = 0.28f, Detail = new[] { "Tussock" }, DetailHeight = 0.4f };

		private static CountrysidePiece Ridge(Context ctx, Crop crop)
		{
			Color colour = crop.Colour;
			return ctx.Library.Code(crop.Ridge, CountrysideTier.Field, () =>
			{
				// A unit ridge along x (length 1, width 1, height 1), a rounded top: the field's rows seen from afar
				MeshBuf m = new MeshBuf();
				Vector3 a0 = new(-0.5f, 0, -0.5f), a1 = new(-0.5f, 0.75f, -0.3f), a2 = new(-0.5f, 1, 0), a3 = new(-0.5f, 0.75f, 0.3f), a4 = new(-0.5f, 0, 0.5f);
				Vector3 dx = new(1, 0, 0);
				Vector3[] s = { a0, a1, a2, a3, a4 };
				for (int k = 0; k < 4; k++)
				{
					Vector3 mid = (s[k] + s[k + 1]) * 0.5f;
					m.Quad(s[k], s[k] + dx, s[k + 1] + dx, s[k + 1], Color.Lerp(colour, colour * 0.85f, k % 2), new Vector3(0, mid.y, mid.z));
				}

				return m;
			}, true);
		}

		private static CountrysidePiece Pond(Context ctx) => ctx.Library.Code("Fish pond", CountrysideTier.Field, () =>
		{
			MeshBuf m = new MeshBuf();
			Color stone = new Color(0.62f, 0.58f, 0.50f, 0), water = new Color(0.18f, 0.36f, 0.42f, 0);
			m.Box(new Vector3(0, 0.05f, 0), Vector3.right, Vector3.up, Vector3.forward, new Vector3(0.5f, 0.15f, 0.5f), stone);
			m.Quad(new Vector3(-0.46f, 0.21f, -0.44f), new Vector3(0.46f, 0.21f, -0.44f), new Vector3(0.46f, 0.21f, 0.44f), new Vector3(-0.46f, 0.21f, 0.44f), water, Vector3.up);
			return m;
		});

		private static CountrysidePiece Bank(Context ctx) => ctx.Library.Code("Earth bank", CountrysideTier.Boundary, () =>
		{
			// A unit bank along x: 1 long, 1 wide at the foot, 1 high, flat-topped
			MeshBuf m = new MeshBuf();
			Color turf = new Color(0.36f, 0.50f, 0.24f, 1), side = new Color(0.40f, 0.48f, 0.26f, 1);
			Vector3 dx = new(1, 0, 0);
			Vector3 f0 = new(-0.5f, -0.2f, -0.5f), t0 = new(-0.5f, 1, -0.2f), t1 = new(-0.5f, 1, 0.2f), f1 = new(-0.5f, -0.2f, 0.5f);
			m.Quad(f0, f0 + dx, t0 + dx, t0, side, new Vector3(0, 0.4f, -1));
			m.Quad(t0, t0 + dx, t1 + dx, t1, turf, Vector3.up);
			m.Quad(t1, t1 + dx, f1 + dx, f1, side, new Vector3(0, 0.4f, 1));
			return m;
		}, true);

		/// What a farm use calls itself in the kit
		private static KitUses KitUseOf(Use use) => use switch
		{
			Use.Gardens => KitUses.Allotments,
			Use.Arable => KitUses.Arable,
			Use.Paddies => KitUses.Paddy,
			Use.TeaTerraces => KitUses.Tea,
			Use.Orchard => KitUses.Orchard,
			Use.Vineyard => KitUses.Vineyard,
			Use.OliveGrove => KitUses.OliveGrove,
			Use.DatePalms => KitUses.DatePalms,
			Use.Coppice => KitUses.Coppice,
			Use.Bamboo => KitUses.Bamboo,
			Use.Sheepfold => KitUses.Sheepfold,
			Use.Dairy => KitUses.Dairy,
			Use.FishPonds => KitUses.Aquaculture,
			Use.Kelp => KitUses.Kelp,
			Use.Glasshouses => KitUses.Glasshouse,
			Use.SolarFlowers => KitUses.SolarField,
			Use.WindFarm => KitUses.WindFarm,
			Use.SmallHydro => KitUses.Hydro,
			Use.Quarry => KitUses.Quarry,
			Use.SaltPans => KitUses.SaltPans,
			Use.TimberYard => KitUses.TimberYard,
			Use.BrickWorks => KitUses.Brickworks,
			Use.ResearchCampus => KitUses.Research,
			Use.Observatory => KitUses.Observatory,
			Use.Monastery => KitUses.Monastery,
			Use.SeedBank => KitUses.SeedBank,
			Use.FestivalGround => KitUses.FestivalGround,
			_ => KitUses.None,
		};

		/// The kit's structures for a use that suit the cell's band (kit graphs only, real size, not unit kits)
		private static List<KitItem> Structures(KitUses use, KitBands band, KitProvinces province)
		{
			List<KitItem> list = new List<KitItem>();
			if (use == KitUses.None)
			{
				return list;
			}

			foreach (KitItem k in KitCatalogue.ForUse(use))
			{
				bool structure = k.Category is KitCategory.FarmBuilding or KitCategory.Industry or KitCategory.Energy or KitCategory.Civic
					or KitCategory.WaterFeature or KitCategory.Dwelling or KitCategory.Ruin or KitCategory.StreetProp;
				if (!structure || k.Source != KitSource.GraphAsset || k.Footprint.x < 2.5f || k.Inputs.Contains("unit"))
				{
					continue;
				}

				if ((k.Bands & band) == 0)
				{
					continue;
				}

				list.Add(k);
			}

			// The province's own first, then the rest
			return list.OrderByDescending(k => (k.Provinces & province) != 0).ThenByDescending(k => k.Hero).ToList();
		}

		/// The direction on the cell's plane towards the settlement that works it
		private static Vector2 Toward(CountrysideCell cell, Context ctx)
		{
			PlanCell c = cell.Plan;
			Vector2 toward = -cell.Centroid;
			if (c.owner >= 0 && c.owner < ctx.Plan.settlements.Length)
			{
				PlanSettlement s = ctx.Plan.settlements[c.owner];
				Vector3 d = new Vector3(s.x, s.y, s.z).normalized;
				toward = new Vector2(Vector3.Dot(cell.E, d), Vector3.Dot(cell.N, d));
			}

			if (toward.sqrMagnitude < 1e-6f)
			{
				toward = cell.Axis;
			}

			return toward.normalized;
		}

		private static void Farm(CountrysideCell cell, Context ctx, Use use)
		{
			cell.Plots.Clear();
			string provinceName = cell.Plan.province >= 0 ? ctx.Plan.provinces[cell.Plan.province].name : "";
			if (!Contain)
			{
				Work(cell, ctx, use, 0, null);
				Enclose(cell, ctx, provinceName, Toward(cell, ctx));
				return;
			}

			Vector2 toward = Toward(cell, ctx);
			cell.Plots.AddRange(PlotsFor(cell, ctx, use, toward));
			for (int j = 0; j < cell.Plots.Count; j++)
			{
				CountrysideCell.Plot plot = cell.Plots[j];
				Vector2? yard = plot.Holding ? YardBeside(cell, ctx, plot, toward, j) : null;
				cell.Narrow(plot);
				try
				{
					Work(cell, ctx, use, j, yard);
					if (plot.Holding)
					{
						EncloseHolding(cell, ctx, provinceName, use, plot, toward);
					}
				}
				finally
				{
					cell.Widen();
				}
			}

			OpenGround(cell, ctx, provinceName);
		}

		/// A plot's size (m along and across the cell's axis), whether it is a farm's holding (fields in a boundary,
		/// a yard beside) or a feature's ground, and how many a cell may hold
		private static (float along, float across, bool holding, int most) PlotSize(Use use) => use switch
		{
			Use.Gardens => (50, 40, true, 2),
			Use.Arable => (110, 80, true, 2),
			Use.Paddies or Use.TeaTerraces or Use.DatePalms => (70, 50, true, 2),
			Use.Orchard or Use.Coppice => (80, 60, true, 2),
			Use.Vineyard => (90, 60, true, 2),
			Use.OliveGrove => (90, 70, true, 2),
			Use.Bamboo => (50, 40, true, 2),
			Use.Sheepfold or Use.Dairy => (110, 80, true, 2),
			Use.RoughPasture => (130, 100, true, 1),
			Use.FishPonds => (70, 50, true, 2),
			Use.Glasshouses => (70, 45, true, 2),
			Use.TimberYard => (100, 70, false, 1),
			Use.WindFarm => (300, 60, false, 1),
			Use.SolarFlowers => (140, 90, false, 1),
			Use.ResearchCampus or Use.FestivalGround => (130, 100, false, 1),
			_ => (70, 70, false, 1),
		};

		/// The plots a cell holds: one, or two in a roomy cell, each placed on the best ground found (dry, clear of
		/// the railway and fairly level), the first tried towards the settlement, apart from each other
		private static List<CountrysideCell.Plot> PlotsFor(CountrysideCell cell, Context ctx, Use use, Vector2 toward)
		{
			PlanCell c = cell.Plan;
			(float along, float across, bool holding, int most) = PlotSize(use);
			float grow = 0.8f + 0.4f * Unit(c.id, 70);
			Vector2 half = new Vector2(along, across) * (0.5f * grow);
			int count = most > 1 && Unit(c.id, 71) < 0.6f && cell.Area() > 8 * along * across * grow * grow ? 2 : 1;
			List<CountrysideCell.Plot> plots = new List<CountrysideCell.Plot>();
			for (int j = 0; j < count; j++)
			{
				float best = float.MaxValue;
				CountrysideCell.Plot chosen = default;
				for (int t = 0; t < 16; t++)
				{
					Vector2 centre;
					if (t == 0 && j == 0)
					{
						centre = cell.Centroid + toward * (cell.Reach * 0.25f);
					}
					else
					{
						float angle = Unit(c.id, 200 + j * 50 + t) * Mathf.PI * 2, far = Mathf.Sqrt(Unit(c.id, 300 + j * 50 + t)) * cell.Reach * 0.65f;
						centre = cell.Centroid + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * far;
					}

					for (int size = 0; size < 2; size++)
					{
						CountrysideCell.Plot plot = new CountrysideCell.Plot { Centre = centre, Axis = cell.Axis, Half = half * (size == 0 ? 1 : 0.75f), Holding = holding };
						float score = PlotScore(cell, ctx, plot, plots) + size * 0.1f;
						if (score < best)
						{
							best = score;
							chosen = plot;
						}
					}
				}

				if (best < float.MaxValue)
				{
					plots.Add(chosen);
				}
			}

			return plots;
		}

		/// How poor a plot's ground is (lower is better), or MaxValue where it won't do: outside the cell, near
		/// another plot, or more than a tenth of it wet, on the railway or without ground
		private static float PlotScore(CountrysideCell cell, Context ctx, CountrysideCell.Plot plot, List<CountrysideCell.Plot> others)
		{
			foreach (Vector2 corner in plot.Corners())
			{
				if (!cell.Inside(corner, 6))
				{
					return float.MaxValue;
				}
			}

			foreach (CountrysideCell.Plot o in others)
			{
				Vector2 d = plot.Centre - o.Centre;
				if (Mathf.Abs(Vector2.Dot(d, o.Axis)) < o.Half.x + plot.Half.x + 25 && Mathf.Abs(Vector2.Dot(d, o.Across)) < o.Half.y + plot.Half.y + 25)
				{
					return float.MaxValue;
				}
			}

			int blocked = 0;
			float low = float.MaxValue, high = float.MinValue;
			for (int i = 0; i < 5; i++)
			{
				for (int k = 0; k < 5; k++)
				{
					Vector2 p = plot.Centre + plot.Axis * (plot.Half.x * (i / 2f - 1)) + plot.Across * (plot.Half.y * (k / 2f - 1));
					if (cell.Blocked(p, ctx.Sea))
					{
						blocked++;
						continue;
					}

					float r = cell.Ground(p);
					low = Mathf.Min(low, r);
					high = Mathf.Max(high, r);
				}
			}

			if (blocked > 2 || high < low)
			{
				return float.MaxValue;
			}

			return blocked / 25f + (high - low) / (plot.Half.magnitude * 2);
		}

		/// The farm's yard beside its holding: on the side towards the settlement, else either flank, else the far
		/// side; null where there's no room on any (the yard then goes inside the holding)
		private static Vector2? YardBeside(CountrysideCell cell, Context ctx, CountrysideCell.Plot plot, Vector2 toward, int index)
		{
			Vector2[] sides = { toward, new(-toward.y, toward.x), new(toward.y, -toward.x), -toward };
			foreach (Vector2 side in sides)
			{
				float along = Mathf.Abs(Vector2.Dot(side, plot.Axis)), across = Mathf.Abs(Vector2.Dot(side, plot.Across));
				float t = Mathf.Min(along > 1e-3f ? plot.Half.x / along : 1e6f, across > 1e-3f ? plot.Half.y / across : 1e6f) + 14;
				Vector2 yard = plot.Centre + side * t;
				if (!cell.Inside(yard, 10) || cell.Blocked(yard, ctx.Sea))
				{
					continue;
				}

				bool clear = true;
				for (int j = 0; j < cell.Plots.Count; j++)
				{
					clear &= j == index || !cell.Plots[j].Near(yard, 10);
				}

				if (clear)
				{
					return yard;
				}
			}

			return null;
		}

		/// Inside any of the cell's plots, or within margin of one
		private static bool InPlots(CountrysideCell cell, Vector2 p, float margin)
		{
			foreach (CountrysideCell.Plot plot in cell.Plots)
			{
				if (plot.Near(p, margin))
				{
					return true;
				}
			}

			return false;
		}

		/// The cell's work on its ground (the whole cell, or the plot it is narrowed to): structures, a farm's in its
		/// yard (beside the holding where given), and what the ground grows
		private static void Work(CountrysideCell cell, Context ctx, Use use, int index, Vector2? yardBeside)
		{
			PlanCell c = cell.Plan;
			KitBands band = BandOf(c);
			KitProvinces province = ProvinceOf(ctx.Plan, c);
			float sea = ctx.Sea;
			Vector2 axis = cell.Axis;
			Vector2 across = new Vector2(-axis.y, axis.x);
			Vector2 toward = Toward(cell, ctx);
			List<(Vector2 at, float radius)> yards = new List<(Vector2 at, float radius)>();
			bool industry = c.claim == (int)ClaimKind.Industry;
			List<KitItem> structures = Structures(KitUseOf(use), band, province);
			int pick = Pick(c, index);

			// The structures: industry's hero in the middle, a farm's one or two in its yard
			void Structure(KitItem k, Vector2 at, Vector2 facing)
			{
				CountrysidePiece piece = ctx.Library.Kit(k.Name, pick, CountrysideTier.Building);
				Vector2 x = new Vector2(facing.y, -facing.x);
				if (cell.Add(piece, at, x, k.Height, sea, false, 0.3f))
				{
					yards.Add((at, Mathf.Max(k.Footprint.x, k.Footprint.y) * 0.6f + 5));
				}
			}

			Vector2 yard = yardBeside ?? cell.Centroid + toward * 30;
			for (int tries = 0; tries < 6 && yardBeside == null && !cell.Inside(yard, 18); tries++)
			{
				yard = Vector2.Lerp(yard, cell.Centroid, 0.4f);
			}

			switch (use)
			{
				case Use.WindFarm:
					Grid(cell, 70, 0.1f, 25, (p, _) => Structure(KitCatalogue.Find("Wind Turbine"), p, axis));
					break;
				case Use.SolarFlowers:
					Grid(cell, 60, 0.1f, 28, (p, _) => Structure(KitCatalogue.Find("Solar Flower Array"), p, toward));
					Rows(cell, 14, 6, 10, (a, b) => cell.Run(ctx.Library.Kit("Roof Solar Array", 0, CountrysideTier.Field), a, b, sea, 10), yards);
					break;
				case Use.Glasshouses:
				{
					string glass = (province & KitProvinces.Wintermarch) != 0 || band == KitBands.Polar ? "Greenhouse Dome" : "Greenhouse";
					KitItem k = KitCatalogue.Find(glass);
					Grid(cell, glass == "Greenhouse" ? 30 : 20, 0, 12, (p, _) => Structure(k, p, across));
					break;
				}
				case Use.ResearchCampus:
					Grid(cell, 45, 0.1f, 25, (p, i) => Structure(KitCatalogue.Find(i % 3 == 2 ? "Weather Mast" : "Lab"), p, toward));
					break;
				default:
					if (structures.Count > 0)
					{
						KitItem main = structures[pick % structures.Count];
						Vector2 at = industry ? cell.Centroid : yard;
						Structure(main, at, toward);
						if (!industry && structures.Count > 1)
						{
							KitItem second = structures[(pick + 1) % structures.Count];
							// Beside the first: along the holding's side when the yard is outside it
							Vector2 outward = (yard - cell.Centroid).normalized;
							Vector2 by = yardBeside != null ? new Vector2(-outward.y, outward.x) : across;
							Vector2 beside = at + by * (Mathf.Max(main.Footprint.x, second.Footprint.x) * 0.5f + 8);
							if (yardBeside != null || cell.Inside(beside, 10))
							{
								Structure(second, beside, toward);
							}
						}
					}

					break;
			}

			// The ground's work
			switch (use)
			{
				case Use.Arable:
					CropRows(cell, ctx, CropOf(province, pick), yards);
					break;
				case Use.Gardens:
					CropRows(cell, ctx, Garden, yards);
					for (int e = 0; e < cell.Poly.Count; e++)
					{
						EdgeTrees(cell, cell.Poly[e], cell.Poly[(e + 1) % cell.Poly.Count], 4, 9, 0.45f, 70 + e, p => !cell.Blocked(p, sea) && !Avoided(p, yards),
							(p, i, age) => cell.Add(ctx.Library.Kit("Fruit Tree", i, CountrysideTier.Tree), p, Vector2.right, 4.2f * (0.85f + 0.2f * age), sea));
					}

					break;
				case Use.Paddies:
					Grid(cell, 15, 0, 6, (p, _) => cell.Add(ctx.Library.Kit("Paddy Terrace", 0, CountrysideTier.Field), p, axis, 1, sea, false, 0.4f), yards, axis, 9);
					break;
				case Use.TeaTerraces:
					Rows(cell, 3.2f, 5, CountrysideLibrary.RunLength(KitCatalogue.Find("Tea Row")),
						(a, b) => cell.Run(ctx.Library.Kit("Tea Row", 0, CountrysideTier.Field), a, b, sea, 8), yards);
					break;
				case Use.Vineyard:
					Rows(cell, 2.8f, 5, CountrysideLibrary.RunLength(KitCatalogue.Find("Vineyard Row")),
						(a, b) => cell.Run(ctx.Library.Kit("Vineyard Row", 0, CountrysideTier.Field), a, b, sea, 12), yards);
					break;
				case Use.Orchard:
				{
					List<KitItem> fruit = KitCatalogue.ForUse(KitUses.Orchard).Where(k => k.Category == KitCategory.Tree && (k.Bands & band) != 0).ToList();
					if (fruit.Count == 0)
					{
						fruit.Add(KitCatalogue.Find("Fruit Tree"));
					}

					KitItem tree = fruit[pick % fruit.Count];
					Grid(cell, 6.5f, 0.05f, 5, (p, i) => cell.Add(ctx.Library.Kit(tree.Name, i, CountrysideTier.Tree), p, axis, tree.Height * (0.9f + 0.2f * Unit(i, 3)), sea), yards, axis);
					break;
				}
				case Use.OliveGrove:
					Grid(cell, 8, 0.1f, 5, (p, i) => cell.Add(ctx.Library.Kit("Olive", i, CountrysideTier.Tree), p, axis, 5 + Unit(i, 4) * 2, sea), yards, axis);
					break;
				case Use.DatePalms:
					Grid(cell, 9, 0.1f, 5, (p, i) => cell.Add(ctx.Library.Kit("Date Palm", i, CountrysideTier.Tree), p, axis, 10 + Unit(i, 5) * 4, sea), yards, axis);
					break;
				case Use.Bamboo:
					Grid(cell, 6, 0.15f, 5, (p, i) => cell.Add(ctx.Library.Kit("Bamboo Clump", i, CountrysideTier.Tree), p, axis, 7 + Unit(i, 6) * 3, sea), yards, axis);
					break;
				case Use.Coppice:
					// Hazel stools in panels, a birch or poplar standard every so often
					Grid(cell, 3.5f, 0.1f, 5, (p, i) =>
					{
						if (i % 23 == 0)
						{
							cell.Add(ctx.Library.Kit(band == KitBands.Boreal ? "Birch" : "Poplar", i, CountrysideTier.Tree), p, axis, 12 + Unit(i, 7) * 4, sea);
						}
						else if (Mathf.Repeat(Vector2.Dot(p, axis), 40) > 5)
						{
							cell.Add(ctx.Library.Kit("Hazel", i, CountrysideTier.Shrub), p, axis, 2 + Unit(i, 8) * 1.2f, sea);
						}
					}, yards, axis);
					break;
				case Use.FishPonds:
					Grid(cell, 26, 0, 10, (p, _) => cell.Add(Pond(ctx), p, axis, 1, sea, false, 0.1f, false, new Vector3(20, 1, 12)), yards, axis);
					break;
				case Use.TimberYard:
					Grid(cell, 9, 0.15f, 6, (p, i) => cell.Add(ctx.Library.Kit(band == KitBands.Temperate ? "Larch" : "Pine", i, CountrysideTier.Tree), p, axis, 14 + Unit(i, 9) * 4, sea), yards, axis);
					break;
				case Use.SaltPans:
				case Use.Quarry:
				case Use.BrickWorks:
				case Use.SmallHydro:
				case Use.Observatory:
				case Use.Monastery:
				case Use.SeedBank:
				case Use.Kelp:
					// The structure is the place; the rest is kept grass with a few trees
					Specimens(cell, ctx, 30, 0.12f, p => !Avoided(p, yards), band);
					break;
				case Use.Sheepfold:
				case Use.Dairy:
				case Use.RoughPasture:
					// Parkland pasture: a few big trees standing in the grass
					Specimens(cell, ctx, 40, 0.2f, p => !Avoided(p, yards), band);
					if (Contain)
					{
						// A held pasture reads as grazed: a greener sward than the open ground round it, and a field
						// shelter in a corner of each of its fields
						CropRows(cell, ctx, Sward, yards);
						for (int f = -1; f <= 1; f += 2)
						{
							Vector2 corner = cell.Centroid + axis * (f * (Vector2.Distance(cell.Poly[0], cell.Poly[1]) * 0.5f - 9)) + across * (Vector2.Distance(cell.Poly[1], cell.Poly[2]) * 0.5f - 7) * f;
							cell.Add(ctx.Library.Kit("Envelope Shelter", pick + f, CountrysideTier.Building), corner, -axis * f, 3.5f, sea, false, 0.2f);
						}
					}

					break;
				case Use.FestivalGround:
					Grid(cell, 40, 0.2f, 15, (p, i) => cell.Add(ctx.Library.Kit(i % 2 == 0 ? "Pavilion" : "Sports Stand", 0, CountrysideTier.Building), p, toward, 7, sea), yards);
					break;
			}

		}

		private static int Pick(PlanCell c, int index) => (int)(Unit(c.id, 1) * 1000) + index * 3;

		/// An arable field's crop: lavender or sunflowers in Dryfield, otherwise greens, barley or wheat
		private static Crop CropOf(KitProvinces province, int pick) =>
			(province & KitProvinces.Dryfield) != 0 ? (pick % 2 == 0 ? Lavender : Sunflowers) : pick % 4 == 0 ? Greens : pick % 4 == 1 ? Barley : Wheat;

		/// The open ground round a cell's plots: the planet's own grass, with a few hedgerow trees seeded along some
		/// of its edges (each shared edge by one cell) and a few specimen trees standing in it, all by Kerr's seeding
		private static void OpenGround(CountrysideCell cell, Context ctx, string provinceName)
		{
			PlanCell c = cell.Plan;
			KitBands band = BandOf(c);
			float sea = ctx.Sea;
			Enclosure kind = EnclosureOf(provinceName);
			List<KitItem> trees = KitCatalogue.Trees(KitBiomes.Meadow | KitBiomes.Grassland | KitBiomes.Broadleaf).Where(k => (k.Bands & band) != 0).ToList();
			for (int e = 0; e < cell.Poly.Count; e++)
			{
				int other = cell.EdgeOwner[e];
				if (other < 0 || Unit(c.id, 120 + e) > 0.4f)
				{
					continue;
				}

				Use beyond = (Use)ctx.Plan.cells[other].use;
				if (!ctx.Plan.cells[other].Dry || IsFarm(beyond) && other < c.id)
				{
					continue;
				}

				Vector2 a = cell.Poly[e], b = cell.Poly[(e + 1) % cell.Poly.Count];
				Vector2 u = (b - a).normalized;
				EdgeTrees(cell, a, b, 4, 12, 0.25f, 120 + e, p => !cell.Blocked(p, sea) && !InPlots(cell, p, 8), (p, i, age) =>
				{
					switch (kind)
					{
						case Enclosure.Open:
						{
							bool pine = Unit(i, 22) < 0.3f;
							cell.Add(ctx.Library.Kit(pine ? "Umbrella Pine" : "Italian Cypress", i, CountrysideTier.Tree), p, u, pine ? 9 : (12 + 3 * age) * (0.95f + 0.1f * Unit(i, 21)), sea);
							break;
						}
						case Enclosure.Wall when trees.Count > 0:
						{
							KitItem t = trees[(c.id + i) % trees.Count];
							cell.Add(ctx.Library.Kit(t.Name, i, CountrysideTier.Tree), p, u, t.Height * (0.75f + 0.35f * age), sea);
							break;
						}
						default:
						{
							bool oak = Unit(i, 23) < 0.7f;
							cell.Add(ctx.Library.Kit(oak ? "Oak" : "Hawthorn", i, oak ? CountrysideTier.Tree : CountrysideTier.Shrub), p, u, oak ? 9 + 3 * age : 3, sea);
							break;
						}
					}
				});
			}

			Specimens(cell, ctx, 50, 0.05f, p => !InPlots(cell, p, 10), band);
		}

		/// A holding's boundary of the province's kind round all four sides, a gate in the side facing the settlement,
		/// and across the middle of a long holding of crops or stock a second boundary with its own gate (two fields)
		private static void EncloseHolding(CountrysideCell cell, Context ctx, string provinceName, Use use, CountrysideCell.Plot plot, Vector2 toward)
		{
			Enclosure kind = EnclosureOf(provinceName);
			List<Vector2> corners = plot.Corners();
			int gateEdge = 0;
			float best = -2;
			for (int e = 0; e < 4; e++)
			{
				Vector2 a = corners[e], b = corners[(e + 1) % 4];
				float facing = Vector2.Dot(((a + b) * 0.5f - plot.Centre).normalized, toward);
				if (facing > best)
				{
					best = facing;
					gateEdge = e;
				}
			}

			for (int e = 0; e < 4; e++)
			{
				Vector2 a = corners[e], b = corners[(e + 1) % 4];
				Vector2 gateAt = (a + b) * 0.5f;
				bool gate = e == gateEdge;
				Boundary(cell, ctx, kind, a, b, gate ? gateAt : new Vector2(float.NaN, 0), e);
				if (gate)
				{
					cell.Add(ctx.Library.Kit("Field Gate", 0, CountrysideTier.Boundary), gateAt, (b - a).normalized, 1.5f, ctx.Sea, true, 0.05f);
				}
			}

			if (use is Use.Arable or Use.Sheepfold or Use.Dairy or Use.RoughPasture && plot.Half.x > 45 && kind != Enclosure.Open)
			{
				Vector2 a = plot.Centre - plot.Across * plot.Half.y, b = plot.Centre + plot.Across * plot.Half.y;
				Vector2 gateAt = Vector2.Lerp(a, b, 0.3f + 0.4f * Unit(cell.Plan.id, 130));
				Boundary(cell, ctx, kind, a, b, gateAt, 4);
				cell.Add(ctx.Library.Kit("Field Gate", 0, CountrysideTier.Boundary), gateAt, (b - a).normalized, 1.5f, ctx.Sea, true, 0.05f);
			}
		}

		/// Single trees that suit the band standing in the grass (parkland, the margins of a works), seeded by Kerr's
		/// model over a coarse lattice to a low cover, so they come out few, apart and now and then in twos and threes
		private static void Specimens(CountrysideCell cell, Context ctx, float spacing, float cover, System.Func<Vector2, bool> canGrow, KitBands band)
		{
			List<KitItem> trees = KitCatalogue.Trees(KitBiomes.Meadow | KitBiomes.Grassland | KitBiomes.Broadleaf).Where(k => (k.Bands & band) != 0).ToList();
			if (trees.Count == 0)
			{
				trees = KitCatalogue.Of(KitCategory.Tree).Where(k => (k.Bands & band) != 0).ToList();
			}

			if (trees.Count == 0)
			{
				return;
			}

			Kerr(cell, spacing, 0.4f, cover, 1, 1.6f, 0.2f, 0.3f, p => canGrow(p) && cell.Inside(p, 8) && !cell.Blocked(p, ctx.Sea), (p, i, age) =>
			{
				KitItem t = trees[(cell.Plan.id + i) % trees.Count];
				cell.Add(ctx.Library.Kit(t.Name, i, CountrysideTier.Tree), p, Vector2.right, t.Height * (0.75f + 0.35f * age + 0.1f * Unit(i, 11)), ctx.Sea);
			}, 15);
		}

		private static void CropRows(CountrysideCell cell, Context ctx, Crop crop, List<(Vector2 at, float radius)> yards)
		{
			CountrysidePiece ridge = Ridge(ctx, crop);
			Rows(cell, crop.Spacing, 4, 16, (a, b) => cell.Run(ridge, a, b, ctx.Sea, 1, 0.15f, true, crop.Width, crop.Height), yards);
		}

		/// How many parts a cell's crop plants are made in, a frame each
		public const int DetailParts = 8;

		/// The crop plants along a farm cell's rows, made only near the camera, one part (every parts-th row) at a time
		public static void Details(CountrysideCell cell, Context ctx, int part)
		{
			Use use = (Use)cell.Plan.use;
			if (Contain && IsFarm(use))
			{
				// On each holding only; the open ground round them has none
				for (int j = 0; j < cell.Plots.Count; j++)
				{
					if (!cell.Plots[j].Holding)
					{
						continue;
					}

					cell.Narrow(cell.Plots[j]);
					try
					{
						PlotDetails(cell, ctx, part, j);
					}
					finally
					{
						cell.Widen();
					}
				}

				return;
			}

			PlotDetails(cell, ctx, part, 0);
		}

		private static void PlotDetails(CountrysideCell cell, Context ctx, int part, int index)
		{
			Use use = (Use)cell.Plan.use;
			Crop crop = null;
			KitProvinces province = ProvinceOf(ctx.Plan, cell.Plan);
			if (use == Use.Arable)
			{
				crop = CropOf(province, Pick(cell.Plan, index));
			}
			else if (use == Use.Gardens)
			{
				crop = Garden;
			}

			if (crop != null)
			{
				int n = 0;
				Rows(cell, crop.Spacing, 4, 1.4f, (a, b) =>
				{
					Vector2 p = (a + b) * 0.5f;
					string name = crop.Detail[(n / 40 + (int)Mathf.Abs(Vector2.Dot(p, new Vector2(-cell.Axis.y, cell.Axis.x)) / crop.Spacing)) % crop.Detail.Length];
					cell.Add(ctx.Library.Kit(name, n, CountrysideTier.Detail), p, cell.Axis, crop.DetailHeight * (0.85f + 0.3f * Unit(n, 12)), ctx.Sea, false, 0.05f, true);
					n++;
					return true;
				}, null, part, DetailParts);
				return;
			}

			if (use is Use.Sheepfold or Use.Dairy or Use.RoughPasture or Use.WildHeath or Use.WildTundra or Use.WildMeadow or Use.Fell ||
			    IsForest(use) && !ctx.Woods.Contains(cell.Plan.id))
			{
				string tuft = use == Use.WildMeadow ? "Flower" : "Tussock";
				Grid(cell, 2.6f, 0.9f, 3, (p, i) =>
				{
					if (Unit(i, 13) < 0.35f)
					{
						cell.Add(ctx.Library.Kit(tuft, i, CountrysideTier.Detail), p, Vector2.right, 0.4f + Unit(i, 14) * 0.3f, ctx.Sea, false, 0.05f, true);
					}
				}, null, default, 0, part, DetailParts);
			}
		}

		// ---------------------------------------------------------------------------------------------------------
		// Boundaries

		/// The province's boundary on every edge this cell owns (shared farm edges by the lower id, so once), a gate in
		/// the edge facing the settlement
		private static void Enclose(CountrysideCell cell, Context ctx, string provinceName, Vector2 toward)
		{
			Enclosure kind = EnclosureOf(provinceName);
			PlanCell[] cells = ctx.Plan.cells;
			float sea = ctx.Sea;
			int gateEdge = -1;
			float best = -2;
			for (int e = 0; e < cell.Poly.Count; e++)
			{
				Vector2 a = cell.Poly[e], b = cell.Poly[(e + 1) % cell.Poly.Count];
				float facing = Vector2.Dot(((a + b) * 0.5f - cell.Centroid).normalized, toward);
				if (facing > best && (b - a).magnitude > 12)
				{
					best = facing;
					gateEdge = e;
				}
			}

			for (int e = 0; e < cell.Poly.Count; e++)
			{
				int other = cell.EdgeOwner[e];
				if (other < 0)
				{
					continue;
				}

				PlanCell n = cells[other];
				if (!n.Dry)
				{
					continue;
				}

				bool farmBeyond = Builds((Use)n.use) && IsFarm((Use)n.use);
				if (farmBeyond && other < cell.Plan.id)
				{
					continue;
				}

				Vector2 a = cell.Poly[e], b = cell.Poly[(e + 1) % cell.Poly.Count];
				// Pulled in a little from the true edge, so neighbours' boundaries don't meet head on
				Vector2 inward = (cell.Centroid - (a + b) * 0.5f).normalized * (farmBeyond ? 0.5f : 2.5f);
				a += inward;
				b += inward;
				Vector2 gateAt = (a + b) * 0.5f;
				bool gate = e == gateEdge;
				Boundary(cell, ctx, kind, a, b, gate ? gateAt : new Vector2(float.NaN, 0), e);
				if (gate)
				{
					cell.Add(ctx.Library.Kit("Field Gate", 0, CountrysideTier.Boundary), gateAt, (b - a).normalized, 1.5f, sea, true, 0.05f);
				}
			}
		}

		private static void Boundary(CountrysideCell cell, Context ctx, Enclosure kind, Vector2 a, Vector2 b, Vector2 gap, int edge)
		{
			float sea = ctx.Sea;
			float length = (b - a).magnitude;
			Vector2 u = (b - a) / Mathf.Max(0.01f, length);
			const float GapHalf = 2.4f;
			bool InGap(Vector2 p0, Vector2 p1) => !float.IsNaN(gap.x) && Mathf.Abs(Vector2.Dot((p0 + p1) * 0.5f - gap, u)) < GapHalf + Vector2.Distance(p0, p1) * 0.5f;

			switch (kind)
			{
				case Enclosure.Open:
				{
					// Open country: a line of cypress along some edges, nothing on the rest
					if (Unit(cell.Plan.id, 20 + edge) > 0.45f)
					{
						return;
					}

					// A line of cypress seeded along the edge: mostly full, with gaps, an umbrella pine now and then
					EdgeTrees(cell, a, b, 0, 11, 0.75f, 20 + edge, p => !cell.Blocked(p, sea), (p, i, age) =>
					{
						bool pine = Unit(i, 22) < 0.2f;
						cell.Add(ctx.Library.Kit(pine ? "Umbrella Pine" : "Italian Cypress", i, CountrysideTier.Tree), p, u, pine ? 9 : (12 + 3 * age) * (0.95f + 0.1f * Unit(i, 21)), sea);
					});

					return;
				}
				case Enclosure.Wall:
				case Enclosure.Hedge:
				case Enclosure.Bank:
				{
					string piece = kind == Enclosure.Wall ? "Field Wall" : "Hedge Run";
					CountrysidePiece run = ctx.Library.Kit(piece, 0, CountrysideTier.Boundary);
					float seg = CountrysideLibrary.RunLength(KitCatalogue.Find(piece));
					int count = Mathf.Max(1, Mathf.RoundToInt(length / seg));
					float step = length / count;
					bool railBefore = false;
					for (int k = 0; k < count; k++)
					{
						Vector2 p0 = a + u * (k * step), p1 = a + u * ((k + 1) * step);
						// A railway through the boundary: a gap, with a field gate either side (a level crossing)
						bool rail = cell.OnRail(p0) || cell.OnRail(p1) || cell.OnRail((p0 + p1) * 0.5f);
						if (rail != railBefore && k > 0)
						{
							Vector2 at = rail ? p0 - u * 2.2f : p0 + u * 2.2f;
							if (!cell.OnRail(at))
							{
								cell.Add(ctx.Library.Kit("Field Gate", 0, CountrysideTier.Boundary), at, u, 1.5f, sea, true, 0.05f);
							}
						}

						railBefore = rail;
						if (InGap(p0, p1) || rail)
						{
							continue;
						}

						if (kind == Enclosure.Bank)
						{
							cell.Run(Bank(ctx), p0, p1, sea, 1, 0.1f, true, 2.6f, 0.9f);
							cell.Run(run, p0, p1, sea, seg, -0.7f);
						}
						else
						{
							cell.Run(run, p0, p1, sea, seg);
						}
					}

					// Hedgerow standards in the hedged country, seeded along the hedge: oaks in loose runs, a hawthorn here and there
					if (kind != Enclosure.Wall)
					{
						EdgeTrees(cell, a, b, 0, 12, 0.22f, 30 + edge, p => !cell.Blocked(p, sea) && !InGap(p, p), (p, i, age) =>
						{
							bool oak = Unit(i, 23) < 0.7f;
							cell.Add(ctx.Library.Kit(oak ? "Oak" : "Hawthorn", i, oak ? CountrysideTier.Tree : CountrysideTier.Shrub), p, u,
								oak ? 9 + 3 * age : 3, sea);
						});
					}

					return;
				}
			}
		}

		// ---------------------------------------------------------------------------------------------------------
		// Woods and the wild

		/// The kit's trees for a wood: those of its biome that grow in the band, the wood's own species first
		private static List<KitItem> WoodTrees(Use use, KitBands band)
		{
			(KitBiomes biome, string[] prefer) = use switch
			{
				Use.Rainforest => (KitBiomes.Rainforest, new[] { "Kapok", "Common Tree", "Palm" }),
				Use.Mangrove => (KitBiomes.Mangrove | KitBiomes.Wetland, new[] { "Palm", "Willow" }),
				Use.BeechHanger => (KitBiomes.Broadleaf, new[] { "Beech" }),
				Use.OakWood => (KitBiomes.Broadleaf, new[] { "Oak", "Maple", "Common Tree" }),
				Use.PineWood => (KitBiomes.Conifer, new[] { "Pine", "Larch" }),
				Use.EvergreenWood => (KitBiomes.Conifer, new[] { "Spruce", "Pine", "Larch" }),
				Use.BirchWood => (KitBiomes.Broadleaf | KitBiomes.Conifer, new[] { "Birch" }),
				_ => (KitBiomes.Broadleaf, new string[0]),
			};
			List<KitItem> all = KitCatalogue.Trees(biome).Where(k => (k.Bands & band) != 0 && k.Category == KitCategory.Tree).ToList();
			if (all.Count == 0)
			{
				all = KitCatalogue.Trees(biome).ToList();
			}

			List<KitItem> preferred = all.Where(k => prefer.Any(p => k.Name.Contains(p))).ToList();
			return preferred.Count > 0 ? preferred : all;
		}

		private static void Forest(CountrysideCell cell, Context ctx, Use use)
		{
			PlanCell c = cell.Plan;
			float sea = ctx.Sea;
			KitBands band = BandOf(c);
			if (!ctx.Woods.Contains(c.id))
			{
				OpenForest(cell, ctx, use, band);
				return;
			}

			if (use == Use.BambooGrove)
			{
				Grid(cell, 7, 0.2f, 4, (p, i) => cell.Add(ctx.Library.Kit(i % 9 == 0 ? "Bamboo Grove" : "Bamboo Clump", i, CountrysideTier.Tree), p, cell.Axis,
					i % 9 == 0 ? 9 : 7 + Unit(i, 30) * 3, sea));
				return;
			}

			List<KitItem> trees = WoodTrees(use, band);
			if (trees.Count == 0)
			{
				return;
			}

			// Two species a wood, in blocks (compartments) across its long axis: over the planet every tree is used
			int pick = (int)(Unit(c.id, 31) * 997);
			KitItem first = trees[pick % trees.Count], second = trees[(pick + 1 + (int)(Unit(c.id, 32) * 5)) % trees.Count];
			float spacing = Mathf.Clamp(Mathf.Max(first.Footprint.x, second.Footprint.x) * 0.85f, 4.5f, 14);

			// Rides and edges: a ride along the long axis through the middle; clear bands where it meets open ground,
			// and a row of standards just inside them
			List<(Vector2 a, Vector2 b)> openEdges = new List<(Vector2 a, Vector2 b)>();
			for (int e = 0; e < cell.Poly.Count; e++)
			{
				int other = cell.EdgeOwner[e];
				if (other < 0)
				{
					continue;
				}

				PlanCell n = ctx.Plan.cells[other];
				Use nu = (Use)n.use;
				if (!IsForest(nu))
				{
					openEdges.Add((cell.Poly[e], cell.Poly[(e + 1) % cell.Poly.Count]));
				}
			}

			const float Ride = 4, EdgeClear = 7;
			bool NearOpenEdge(Vector2 p, float within)
			{
				foreach ((Vector2 a, Vector2 b) in openEdges)
				{
					Vector2 ab = b - a;
					float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-4f, ab.sqrMagnitude));
					if (Vector2.Distance(a + ab * t, p) < within)
					{
						return true;
					}
				}

				return false;
			}

			Vector2 across = new Vector2(-cell.Axis.y, cell.Axis.x);
			Vector2 hero = cell.Centroid + cell.Axis * 25;
			List<KitItem> heroes = KitCatalogue.Trees(BiomeOf(use)).Where(k => k.Hero && (k.Bands & band) != 0).ToList();
			KitItem heroTree = heroes.Count > 0 ? heroes[c.id % heroes.Count] : null;
			if (heroTree != null && cell.Inside(hero, 15))
			{
				// The wood's hero: one great tree in a glade on the ride
				cell.Add(ctx.Library.Kit(heroTree.Name, c.id, CountrysideTier.Tree), hero, cell.Axis, heroTree.Height * 1.4f, sea);
			}
			else
			{
				hero = new Vector2(1e6f, 1e6f);
			}

			bool CanGrow(Vector2 p) => Mathf.Abs(Vector2.Dot(p - cell.Centroid, across)) >= Ride && !NearOpenEdge(p, EdgeClear) && Vector2.Distance(p, hero) >= 14 &&
			                            !cell.Blocked(p, sea);
			void Plant(Vector2 p, int i, float age)
			{
				bool block = Mathf.Repeat(Vector2.Dot(p, cell.Axis) + c.id * 13, 90) < 60;
				KitItem k = block ? first : second;
				// The older trees of a stand (its first) are the tallest
				cell.Add(ctx.Library.Kit(k.Name, i, CountrysideTier.Tree), p, cell.Axis, k.Height * (0.75f + 0.3f * age + 0.1f * Unit(i, 33)), sea);
			}

			if (KerrWoods)
			{
				// Kerr's seeding over the wood's ground: a few seed trees, then rounds of seed and sprouting, to a managed
				// cover (thinned: three quarters of the ground that may grow), on a lattice at the wood's spacing so the
				// stands come out evenly spaced
				Kerr(cell, spacing, 0.18f, 0.6f, cell.Area() / 2500f, 2.6f, 0.35f, 0.2f, CanGrow, Plant);
			}
			else
			{
				Grid(cell, spacing, 0.22f, 2, (p, i) =>
				{
					if (CanGrow(p))
					{
						Plant(p, i, 0.5f);
					}
				}, null, cell.Axis);
			}

			// Standards along the tended edges, evenly spaced
			foreach ((Vector2 a, Vector2 b) in openEdges)
			{
				Vector2 ab = b - a;
				float length = ab.magnitude;
				Vector2 u = ab / Mathf.Max(0.01f, length);
				Vector2 inward = new Vector2(-u.y, u.x) * (EdgeClear + 1.5f);
				int n = 0;
				for (float t = spacing; t < length - spacing; t += spacing * 1.6f)
				{
					Vector2 p = a + u * t + inward;
					if (cell.Inside(p, 2))
					{
						cell.Add(ctx.Library.Kit(first.Name, n + 101, CountrysideTier.Tree), p, u, first.Height, sea);
					}

					n++;
				}
			}
		}

		/// A forest cell that isn't one of the true woods: open tended ground (the planet's own grass and heath) with a
		/// few copses, a scatter of specimen trees, one of them the cell's great tree, and trees along its edges where it
		/// meets fields. Every tree by Kerr's seeding: copses constrained to a small patch, specimens over a coarse
		/// lattice at a low cover, edge trees along a line
		private static void OpenForest(CountrysideCell cell, Context ctx, Use use, KitBands band)
		{
			PlanCell c = cell.Plan;
			float sea = ctx.Sea;
			List<KitItem> trees = use == Use.BambooGrove ? new List<KitItem> { KitCatalogue.Find("Bamboo Clump") } : WoodTrees(use, band);
			trees.RemoveAll(k => k == null);
			if (trees.Count == 0)
			{
				return;
			}

			int pick = (int)(Unit(c.id, 31) * 997);
			KitItem first = trees[pick % trees.Count], second = trees[(pick + 1 + (int)(Unit(c.id, 32) * 5)) % trees.Count];
			bool CanGrow(Vector2 p) => !cell.Blocked(p, sea);
			void Plant(KitItem k, Vector2 p, int i, float age) =>
				cell.Add(ctx.Library.Kit(k.Name, i, CountrysideTier.Tree), p, cell.Axis, k.Height * (0.7f + 0.35f * age + 0.1f * Unit(i, 33)), sea);

			// Copses: one to three, each a small patch seeded from one or two trees to 5-25 trees
			int copses = Mathf.Clamp(Mathf.RoundToInt(cell.Area() / 50000f * (0.6f + 0.8f * Unit(c.id, 34))), 1, Contain ? 2 : 3);
			for (int j = 0; j < copses; j++)
			{
				KitItem k = j % 2 == 0 ? first : second;
				float radius = 11 + 9 * Unit(c.id, 35 + j);
				float spacing = Mathf.Clamp(k.Footprint.x * 0.75f, 4, 7);
				Copse(cell, radius, spacing, 0.4f + 0.45f * Unit(c.id, 40 + j), 50 + j, CanGrow, (p, i, age) => Plant(k, p, i, age));
			}

			// Specimens: a few lone trees over the cell; the oldest is the cell's great tree where the biome has one
			List<KitItem> heroes = KitCatalogue.Trees(BiomeOf(use)).Where(k => k.Hero && (k.Bands & band) != 0).ToList();
			KitItem hero = heroes.Count > 0 ? heroes[c.id % heroes.Count] : null;
			bool heroPlanted = false;
			Kerr(cell, 36, 0.4f, 0.05f, 1, 1.6f, 0.2f, 0.3f, p => CanGrow(p) && cell.Inside(p, 10), (p, i, age) =>
			{
				if (hero != null && !heroPlanted && age >= 1)
				{
					heroPlanted = true;
					cell.Add(ctx.Library.Kit(hero.Name, c.id, CountrysideTier.Tree), p, cell.Axis, hero.Height * 1.4f, sea);
					return;
				}

				Plant(i % 3 == 0 ? second : first, p, i, age);
			}, 16);

			// Trees along the edges where the cell meets fields or a town (the wood's old margin, kept)
			for (int e = 0; e < cell.Poly.Count; e++)
			{
				int other = cell.EdgeOwner[e];
				if (other < 0 || IsForest((Use)ctx.Plan.cells[other].use) || Unit(c.id, 80 + e) > 0.5f)
				{
					continue;
				}

				EdgeTrees(cell, cell.Poly[e], cell.Poly[(e + 1) % cell.Poly.Count], 5, 9, 0.3f, 90 + e, CanGrow, (p, i, age) => Plant(first, p, i, age));
			}
		}

		private static KitBiomes BiomeOf(Use use) => use switch
		{
			Use.Rainforest => KitBiomes.Rainforest,
			Use.Mangrove => KitBiomes.Mangrove,
			Use.PineWood or Use.EvergreenWood => KitBiomes.Conifer,
			Use.WildHeath => KitBiomes.Heath,
			Use.WildMeadow => KitBiomes.Meadow,
			Use.WildScrub => KitBiomes.DryScrub,
			Use.WildSavanna => KitBiomes.Savanna,
			Use.WildTundra => KitBiomes.Tundra,
			Use.WildBog => KitBiomes.Bog,
			Use.Fell => KitBiomes.Mountain | KitBiomes.Heath,
			Use.Ice => KitBiomes.Ice,
			_ => KitBiomes.Broadleaf,
		};

		/// Wild ground, kept: shrubs in clumps on an even spacing, a tree here and there, rocks on fell and ice
		private static void Wild(CountrysideCell cell, Context ctx, Use use)
		{
			KitBands band = BandOf(cell.Plan);
			KitBiomes biome = BiomeOf(use);
			float sea = ctx.Sea;
			List<KitItem> shrubs = KitCatalogue.Shrubs(biome).Where(k => (k.Bands & band) != 0).ToList();
			List<KitItem> trees = KitCatalogue.Trees(biome).Where(k => (k.Bands & band) != 0).ToList();
			bool rocky = use is Use.Fell or Use.Ice or Use.WildTundra;
			if (use != Use.Ice && trees.Count > 0)
			{
				// Trees by Kerr's seeding only: a copse or two where the ground is kindest, and a few lone trees
				bool open = use is Use.WildSavanna or Use.WildMeadow;
				bool bare = use is Use.Fell or Use.WildTundra;
				int copses = open ? 1 + (Unit(cell.Plan.id, 44) < 0.5f ? 1 : 0) : Unit(cell.Plan.id, 44) < (bare ? 0.3f : 0.6f) ? 1 : 0;
				void Plant(Vector2 p, int i, float age)
				{
					KitItem t = trees[(i + cell.Plan.id) % trees.Count];
					cell.Add(ctx.Library.Kit(t.Name, i, CountrysideTier.Tree), p, Vector2.right, t.Height * (0.7f + 0.35f * age + 0.1f * Unit(i, 42)), sea);
				}

				for (int j = 0; j < copses; j++)
				{
					Copse(cell, 9 + 7 * Unit(cell.Plan.id, 45 + j), 5.5f, 0.35f + 0.35f * Unit(cell.Plan.id, 47 + j), 60 + j, p => !cell.Blocked(p, sea), Plant);
				}

				Kerr(cell, 34, 0.4f, open ? 0.07f : bare ? 0.015f : 0.03f, 1, 1.6f, 0.2f, 0.3f, p => !cell.Blocked(p, sea) && cell.Inside(p, 8), Plant, 17);
			}

			// Mostly open: shrubs and rocks further apart when the cell holds rather than fills
			float spacing = (use == Use.Ice ? 30 : use == Use.Fell ? 16 : 11) * (Contain ? 1.6f : 1);
			Grid(cell, spacing, 0.6f, 3, (p, i) =>
			{
				float r = Unit(i, 40);
				if (rocky && r < 0.35f)
				{
					cell.Add(ctx.Library.Kit("CC0 Rocks", i, CountrysideTier.Shrub), p, Vector2.right, 0.8f + Unit(i, 41) * 1.6f, sea, true, 0.3f);
				}
				else if (use != Use.Ice && shrubs.Count > 0 && r > 0.8f)
				{
					KitItem s = shrubs[(i * 7 + cell.Plan.id) % shrubs.Count];
					cell.Add(ctx.Library.Kit(s.Name, i, CountrysideTier.Shrub), p, Vector2.right, s.Height * (0.8f + 0.4f * Unit(i, 43)), sea);
				}
			});
		}

		// ---------------------------------------------------------------------------------------------------------
		// Layout helpers

		/// Kerr's seeding (KerrSeedingNode.Grow) over a lattice on the cell, axis-aligned at a spacing: the lattice
		/// points that can grow are its cells; a few seed trees start, then rounds of seed and sprouting until the
		/// cover is reached. Each planted point is jittered a little within its lattice square and handed its age
		/// (1 for the seed trees, towards 0 for the last round's)
		private static void Kerr(CountrysideCell cell, float spacing, float jitter, float cover, float initial, float seedRadiusInSpacings,
			float seedStrength, float decay, System.Func<Vector2, bool> canGrow, System.Action<Vector2, int, float> plant, int salt = 0)
		{
			Vector2 axis = cell.Axis, across = new Vector2(-axis.y, axis.x);
			List<Vector2> points = new List<Vector2>();
			List<int> ids = new List<int>();
			float reach = cell.Reach + spacing;
			for (float v = -reach; v <= reach; v += spacing)
			{
				for (float u = -reach; u <= reach; u += spacing)
				{
					Vector2 p = cell.Centroid + axis * u + across * v;
					if (!cell.Inside(p, 2))
					{
						continue;
					}

					points.Add(p);
					ids.Add((Mathf.RoundToInt(u / spacing) * 1000 + Mathf.RoundToInt(v / spacing) + cell.Plan.id * 7919 + salt * 104729) & 0x7FFFFFFF);
				}
			}

			Seed(points, ids, spacing, jitter, cover, initial, seedRadiusInSpacings, seedStrength, decay, cell.Plan.id * 31 + 7 + salt, canGrow, plant);
		}

		/// Kerr's seeding on given points: grow, then hand each planted point (jittered within its spacing) to plant
		/// with its age
		private static void Seed(List<Vector2> points, List<int> ids, float spacing, float jitter, float cover, float initial, float seedRadiusInSpacings,
			float seedStrength, float decay, int seed, System.Func<Vector2, bool> canGrow, System.Action<Vector2, int, float> plant)
		{
			if (points.Count == 0)
			{
				return;
			}

			Vector3[] cells = new Vector3[points.Count];
			bool[] fertile = new bool[points.Count];
			for (int k = 0; k < points.Count; k++)
			{
				cells[k] = new Vector3(points[k].x, 0, points[k].y);
				fertile[k] = canGrow(points[k]);
			}

			int[] planted = KerrSeedingNode.Grow(cells, fertile, Mathf.Max(1, Mathf.RoundToInt(initial)), spacing * seedRadiusInSpacings, seedStrength, decay, cover,
				200, seed, out int rounds, out float _);
			for (int k = 0; k < points.Count; k++)
			{
				if (planted[k] < 0)
				{
					continue;
				}

				Vector2 p = points[k] + new Vector2(Unit(ids[k], 50) - 0.5f, Unit(ids[k], 51) - 0.5f) * (jitter * spacing);
				float age = rounds > 0 ? 1 - planted[k] / (float)rounds : 1;
				plant(p, ids[k], age);
			}
		}

		/// A copse: Kerr's seeding constrained to a small round patch of the cell (radius m) somewhere it can grow,
		/// from one tree (two in a big one) to a cover of the patch's lattice: about 5 to 25 trees
		private static void Copse(CountrysideCell cell, float radius, float spacing, float cover, int salt, System.Func<Vector2, bool> canGrow,
			System.Action<Vector2, int, float> plant)
		{
			// Where: a few tries for a spot well inside the cell on growing ground
			Vector2 centre = cell.Centroid;
			bool found = false;
			for (int t = 0; t < 8 && !found; t++)
			{
				float angle = Unit(cell.Plan.id, salt * 17 + t) * Mathf.PI * 2, far = Mathf.Sqrt(Unit(cell.Plan.id, salt * 19 + t)) * cell.Reach * 0.7f;
				Vector2 p = cell.Centroid + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * far;
				if (cell.Inside(p, radius * 0.6f) && canGrow(p))
				{
					centre = p;
					found = true;
				}
			}

			if (!found)
			{
				return;
			}

			List<Vector2> points = new List<Vector2>();
			List<int> ids = new List<int>();
			int steps = Mathf.CeilToInt(radius / spacing);
			for (int j = -steps; j <= steps; j++)
			{
				for (int i = -steps; i <= steps; i++)
				{
					// A hexagonal lattice reads less planted than a square one
					Vector2 offset = new Vector2((i + 0.5f * (j & 1)) * spacing, j * spacing * 0.866f);
					if (offset.magnitude > radius)
					{
						continue;
					}

					Vector2 p = centre + offset;
					if (!cell.Inside(p, 2))
					{
						continue;
					}

					points.Add(p);
					ids.Add(((i + 64) * 131 + (j + 64) + cell.Plan.id * 7919 + salt * 104729) & 0x7FFFFFFF);
				}
			}

			Seed(points, ids, spacing, 0.35f, cover, radius > 16 ? 2 : 1, 2.2f, 0.45f, 0.2f, cell.Plan.id * 31 + salt, canGrow, plant);
		}

		/// Trees along a line (a hedge, a field's edge, inset into the cell): Kerr's seeding on points every spacing
		/// along it, so they come in loose runs with gaps
		private static void EdgeTrees(CountrysideCell cell, Vector2 a, Vector2 b, float inset, float spacing, float cover, int salt, System.Func<Vector2, bool> canGrow,
			System.Action<Vector2, int, float> plant)
		{
			float length = (b - a).magnitude;
			if (length < spacing * 2)
			{
				return;
			}

			Vector2 u = (b - a) / length;
			Vector2 inward = new Vector2(-u.y, u.x) * inset;
			List<Vector2> points = new List<Vector2>();
			List<int> ids = new List<int>();
			int n = 0;
			for (float t = spacing * 0.5f; t < length - spacing * 0.5f; t += spacing)
			{
				Vector2 p = a + u * t + inward;
				if (cell.Inside(p, Mathf.Min(1, inset * 0.5f)))
				{
					points.Add(p);
					ids.Add((n * 37 + cell.Plan.id * 7919 + salt * 104729) & 0x7FFFFFFF);
				}

				n++;
			}

			Seed(points, ids, spacing, 0.15f, cover, Mathf.Max(1, points.Count / 10f), 2.5f, 0.4f, 0.25f, cell.Plan.id * 31 + salt, canGrow, plant);
		}

		/// An even lattice over the cell (aligned to an axis), each point jittered by a share of the spacing, kept in
		/// from the edge and out of the yards
		private static void Grid(CountrysideCell cell, float spacing, float jitter, float margin, System.Action<Vector2, int> place,
			List<(Vector2 at, float radius)> avoid = null, Vector2 axis = default, float spacingAcross = 0, int part = 0, int parts = 1)
		{
			if (axis == default)
			{
				axis = Vector2.right;
			}

			Vector2 across = new Vector2(-axis.y, axis.x);
			float sx = spacing, sy = spacingAcross > 0 ? spacingAcross : spacing;
			float reach = cell.Reach + spacing;
			int id = cell.Plan.id;
			int row = 0;
			for (float v = -reach; v <= reach; v += sy)
			{
				if (row++ % parts != part)
				{
					continue;
				}

				for (float u = -reach; u <= reach; u += sx)
				{
					int i = Mathf.RoundToInt(u / sx) * 1000 + Mathf.RoundToInt(v / sy) + id * 7919;
					Vector2 p = cell.Centroid + axis * u + across * v;
					p += new Vector2(Unit(i, 50) - 0.5f, Unit(i, 51) - 0.5f) * (jitter * spacing);
					if (!cell.Inside(p, margin) || Avoided(p, avoid))
					{
						continue;
					}

					place(p, i & 0x7FFFFFFF);
				}
			}
		}

		private static bool Avoided(Vector2 p, List<(Vector2 at, float radius)> avoid)
		{
			if (avoid == null)
			{
				return false;
			}

			foreach ((Vector2 at, float radius) in avoid)
			{
				if ((p - at).sqrMagnitude < radius * radius)
				{
					return true;
				}
			}

			return false;
		}

		/// Rows along the cell's long axis, spacing apart, kept margin in from the edge, cut into pieces of a length
		/// (the last ones shortened to fit), each handed to run; rows broken round the yards
		private static void Rows(CountrysideCell cell, float spacing, float margin, float pieceLength, System.Func<Vector2, Vector2, bool> run,
			List<(Vector2 at, float radius)> avoid, int part = 0, int parts = 1)
		{
			Vector2 axis = cell.Axis, across = new Vector2(-axis.y, axis.x);
			int row = 0;
			for (float v = -cell.Reach; v <= cell.Reach; v += spacing)
			{
				if (row++ % parts != part)
				{
					continue;
				}

				Vector2 q = cell.Centroid + across * v;
				if (!cell.Clip(q, axis, margin, out float t0, out float t1))
				{
					continue;
				}

				int count = Mathf.Max(1, Mathf.RoundToInt((t1 - t0) / pieceLength));
				float step = (t1 - t0) / count;
				for (int k = 0; k < count; k++)
				{
					Vector2 a = q + axis * (t0 + k * step), b = q + axis * (t0 + (k + 1) * step);
					if (Avoided((a + b) * 0.5f, avoid) || Avoided(a, avoid) || Avoided(b, avoid))
					{
						continue;
					}

					run(a, b);
				}
			}
		}
	}
}
