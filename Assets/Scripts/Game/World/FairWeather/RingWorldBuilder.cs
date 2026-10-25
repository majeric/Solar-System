using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace World
{
	/// A lake from the generator's land use: centre (ring metres), radius across, stretched along the ring
	public struct RingLake
	{
		public string Name;
		public double S, A, Radius, Stretch;
	}

	/// What the ring planner starts from: the generator's regions, lakes and tram stations (the old land use), so the
	/// river, the tram and the regions stay exactly where they are
	public class RingInput
	{
		public RingRegion[] Regions;
		public RingLake[] Lakes;
		public (string Name, double S)[] Stations;
	}

	/// Plans Fair Weather with the world builder's layers on a strip closed round the ring: the spine (the central
	/// river and tram, claimed first), regions as designed exhibits, biome cells (a Voronoi inside each region on each
	/// side of the canal), settlements (city 3 cells, town 2, village 1) at tram stops, their farms and industry, the
	/// wild, and the paths and blocks inside each settlement (RingLayouts). Pure C#, like the planet's planner.
	public static class RingWorldBuilder
	{
		public const int FairWeatherSeed = 231026;
		public const string PlanFile = "Assets/Resources/World/FairWeatherPlan.json";

		/// Fair Weather's ring (GroundSpace.RingStrip.FairWeather): 1,500 m radius, a 400 m floor, a 44 m canal
		public const double Radius = 1500, HalfWidth = 200, CanalHalf = 22, QuayHalf = 40, TramHeight = 14;
		public static readonly double Length = 2 * Math.PI * Radius;

		/// Biome cells about 70 m along by 80 m across: smaller than the planet's 150 m, so places come out smaller
		public const double SpacingS = 70, Rows = 2;

		public sealed class Context
		{
			public RingInput Input;
			public int Seed;
			public RingPlan Plan;
			public List<RingCell> Cells = new List<RingCell>();
			public List<string> Log = new List<string>();
			public List<RingSettlement> Settlements = new List<RingSettlement>();
			public List<RingStation> Stations = new List<RingStation>();
			public HashSet<string> Names = new HashSet<string>();
		}

		public static RingPlan Plan(RingInput input, int seed, out List<string> log)
		{
			Context ctx = new Context { Input = input, Seed = seed };
			ctx.Plan = new RingPlan
			{
				world = "Fair Weather",
				seed = seed,
				length = (float)Length,
				halfWidth = (float)HalfWidth,
				radius = (float)Radius,
				cellSpacing = (float)SpacingS,
				spine = new RingSpine
				{
					canalHalfWidth = (float)CanalHalf, quayHalfWidth = (float)QuayHalf, tramA = 0,
					tramHeight = (float)TramHeight, waterLevel = -1,
				},
				exhibitNames = Enum.GetNames(typeof(RingExhibit)),
				useNames = Enum.GetNames(typeof(Use)),
				kindNames = Enum.GetNames(typeof(SettlementKind)),
				pathKindNames = Enum.GetNames(typeof(PathKind)),
				blockClassNames = Enum.GetNames(typeof(BlockClass)),
				claimNames = Enum.GetNames(typeof(ClaimKind)),
				regions = input.Regions,
			};

			(string, Action<Context>)[] layers =
			{
				("spine and stations", Spine),
				("exhibits", Exhibits),
				("biome cells", BiomeCells),
				("lakes", Lakes),
				("settlements", Settle),
				("farms and industry", Farms),
				("forests and wild", Wild),
				("paths and blocks", RingLayouts.Build),
			};

			List<string> timings = new List<string>();
			Stopwatch all = Stopwatch.StartNew();
			foreach ((string name, Action<Context> build) in layers)
			{
				Stopwatch watch = Stopwatch.StartNew();
				build(ctx);
				timings.Add($"{name}: {watch.ElapsedMilliseconds} ms");
			}

			timings.Add($"all: {all.ElapsedMilliseconds} ms");
			ctx.Plan.cells = ctx.Cells.ToArray();
			ctx.Plan.settlements = ctx.Settlements.ToArray();
			ctx.Plan.stations = ctx.Stations.ToArray();
			ctx.Plan.timings = timings.ToArray();
			Checks(ctx);
			log = ctx.Log;
			return ctx.Plan;
		}

		public static double Wrap(double s) => ((s % Length) + Length) % Length;

		/// The shortest signed distance along the ring from a to b
		public static double Ds(double a, double b)
		{
			double d = Wrap(b - a);
			return d > Length / 2 ? d - Length : d;
		}

		private static double Unit(Context ctx, int a, int b, int c = 0) => PlanRandom.Unit(ctx.Seed + a * 7919, b, c);

		/// Layer 1: the river and the tram are already there; the old stations become the tram's stops, each with a
		/// footbridge over the canal (the only crossings)
		private static void Spine(Context ctx)
		{
			foreach ((string name, double s) in ctx.Input.Stations)
			{
				bool central = name.EndsWith("Central");
				ctx.Stations.Add(new RingStation
				{
					id = ctx.Stations.Count, name = name, grade = central ? "central" : "halt", s = (float)Wrap(s),
					bridge = true,
				});
				ctx.Names.Add(name.Replace(" Central", "").Replace(" Halt", ""));
			}

			foreach (RingRegion r in ctx.Input.Regions)
			{
				ctx.Names.Add(r.name);
			}
		}

		/// Layer 2: each region becomes an exhibit its old land use allows, never the same as a neighbour's if it can help it
		private static void Exhibits(Context ctx)
		{
			RingRegion[] regions = ctx.Input.Regions;
			foreach (RingRegion r in regions)
			{
				// Only the old city regions by a central station stay garden terraces; the rest of the old suburbs
				// become country exhibits, so the new places have country round them
				bool core = false;
				foreach ((string name, double s) in ctx.Input.Stations)
				{
					core |= name.EndsWith("Central") && Math.Abs(Ds(s, r.s)) < 220 && Math.Abs(r.a) < 120;
				}

				RingExhibit[] choices = core ? new[] { RingExhibit.GardenTerraces }
					: RingExhibits.Choices(r.landUse == "City" || r.landUse == "Suburb" ? "Suburb" : r.landUse);
				int start = (int)(PlanRandom.Hash(ctx.Seed, r.id, 11) % (uint)choices.Length);
				int pick = (int)choices[start];
				for (int k = 0; k < choices.Length; k++)
				{
					int e = (int)choices[(start + k) % choices.Length];
					bool clash = false;
					foreach (int n in r.neighbours)
					{
						if (n < r.id && regions[n].exhibit == e && choices.Length > 1)
						{
							clash = true;
						}
					}

					if (!clash)
					{
						pick = e;
						break;
					}
				}

				r.exhibit = pick;
				r.hero = RingExhibits.Of(pick).Hero;
			}
		}

		/// The region a point lies in (the nearest region site round the ring)
		private static int RegionAt(RingRegion[] regions, double s, double a)
		{
			int best = -1;
			double bestD = double.MaxValue;
			foreach (RingRegion r in regions)
			{
				double ds = Ds(s, r.siteS);
				double d = ds * ds + (r.siteA - a) * (r.siteA - a);
				if (d < bestD)
				{
					bestD = d;
					best = r.id;
				}
			}

			return best;
		}

		/// Layer 3: a jittered grid of sites on each side of the canal, grouped by region and side; each group's own
		/// Voronoi cut out of the region's, so every cell is a convex piece of one region on one side
		private static void BiomeCells(Context ctx)
		{
			RingRegion[] regions = ctx.Input.Regions;
			Dictionary<(int Region, int Side), List<(double S, double A)>> groups = new Dictionary<(int, int), List<(double, double)>>();
			int columns = (int)Math.Round(Length / SpacingS);
			double step = Length / columns;
			double band = HalfWidth - QuayHalf;
			for (int side = -1; side <= 1; side += 2)
			{
				for (int i = 0; i < columns; i++)
				{
					for (int j = 0; j < Rows; j++)
					{
						double s = Wrap((i + 0.5 + (j % 2) * 0.5 + (Unit(ctx, 1, i * 4 + j, side) - 0.5) * 0.5) * step);
						double across = QuayHalf + band * (j + 0.5 + (Unit(ctx, 2, i * 4 + j, side) - 0.5) * 0.4) / Rows;
						Add(groups, regions, s, side * across, side);
					}
				}
			}

			// A region side no grid site fell in still gets a cell, at a site inside it
			for (int side = -1; side <= 1; side += 2)
			{
				Dictionary<int, (double S, double A, int N)> found = new Dictionary<int, (double, double, int)>();
				for (double s = 0; s < Length; s += 5)
				{
					for (double a = QuayHalf + 2.5; a < HalfWidth; a += 5)
					{
						int r = RegionAt(regions, s, side * a);
						if (groups.ContainsKey((r, side)))
						{
							continue;
						}

						found.TryGetValue(r, out (double S, double A, int N) f);
						double rel = f.N == 0 ? 0 : Ds(regions[r].siteS, s);
						found[r] = (f.S + rel, f.A + side * a, f.N + 1);
					}
				}

				foreach (KeyValuePair<int, (double S, double A, int N)> f in found)
				{
					if (f.Value.N < 4)
					{
						ctx.Log.Add($"region {regions[f.Key].name} side {side}: a sliver of {f.Value.N * 25} m² left uncelled");
						continue;
					}

					double rs = Wrap(regions[f.Key].siteS + f.Value.S / f.Value.N);
					groups[(f.Key, side)] = new List<(double, double)> { (rs, f.Value.A / f.Value.N) };
				}
			}

			List<(int Region, int Side)> keys = new List<(int, int)>(groups.Keys);
			keys.Sort((x, y) => x.Region != y.Region ? x.Region.CompareTo(y.Region) : x.Side.CompareTo(y.Side));
			foreach ((int region, int side) in keys)
			{
				List<(double S, double A)> sites = groups[(region, side)];
				for (int k = 0; k < sites.Count; k++)
				{
					Piece p = CellPolygon(regions, region, side, sites, k);
					if (p == null)
					{
						continue;
					}

					V2 c = p.Centroid;
					float[] pts = new float[p.Pts.Count * 2];
					for (int v = 0; v < p.Pts.Count; v++)
					{
						pts[v * 2] = (float)p.Pts[v].X;
						pts[v * 2 + 1] = (float)p.Pts[v].Y;
					}

					ctx.Cells.Add(new RingCell
					{
						id = ctx.Cells.Count, s = (float)sites[k].S, a = (float)sites[k].A, cs = (float)Wrap(c.X), ca = (float)c.Y,
						area = (float)p.Area, region = region, side = side, exhibit = regions[region].exhibit, pts = pts,
					});
					regions[region].cells++;
				}
			}

			Neighbours(ctx);
			ctx.Log.Add($"biome cells: {ctx.Cells.Count} in {regions.Length} regions");
		}

		private static void Add(Dictionary<(int, int), List<(double, double)>> groups, RingRegion[] regions, double s, double a, int side)
		{
			int r = RegionAt(regions, s, a);
			if (!groups.TryGetValue((r, side), out List<(double, double)> list))
			{
				list = new List<(double, double)>();
				groups[(r, side)] = list;
			}

			list.Add((s, a));
		}

		/// A cell's convex polygon, unwrapped near its site: the side's band, clipped to its region, then to its own
		/// share of the region's sites
		private static Piece CellPolygon(RingRegion[] regions, int region, int side, List<(double S, double A)> sites, int k)
		{
			double s0 = sites[k].S;
			double lo = side > 0 ? QuayHalf : -HalfWidth, hi = side > 0 ? HalfWidth : -QuayHalf;
			Piece p = Poly.Polygon(new List<V2>
			{
				new V2(s0 - 600, lo), new V2(s0 + 600, lo), new V2(s0 + 600, hi), new V2(s0 - 600, hi),
			}, Poly.Soft);
			V2 own = new V2(s0 + Ds(s0, regions[region].siteS), regions[region].siteA);
			foreach (RingRegion r in regions)
			{
				if (r.id == region)
				{
					continue;
				}

				double ds = Ds(own.X, r.siteS);
				if (Math.Abs(ds) > 1300)
				{
					continue;
				}

				p = HalfPlane(p, own, new V2(own.X + ds, r.siteA));
				if (p == null)
				{
					return null;
				}
			}

			V2 me = new V2(s0, sites[k].A);
			for (int j = 0; j < sites.Count && p != null; j++)
			{
				if (j != k)
				{
					p = HalfPlane(p, me, new V2(s0 + Ds(s0, sites[j].S), sites[j].A));
				}
			}

			return p;
		}

		/// Keeps the part of a piece nearer p than q
		private static Piece HalfPlane(Piece piece, V2 p, V2 q)
		{
			V2 n = q - p;
			if (n.Length < 1e-6)
			{
				return piece;
			}

			return Poly.Clip(piece, (p + q) * 0.5, n.Left, Poly.Soft);
		}

		private static List<V2> Points(RingCell c, double shift)
		{
			List<V2> list = new List<V2>();
			for (int v = 0; v < c.pts.Length; v += 2)
			{
				list.Add(new V2(c.pts[v] + shift, c.pts[v + 1]));
			}

			return list;
		}

		/// Cells are neighbours if they share a stretch of edge (two or more of one's corners on the other's border)
		private static void Neighbours(Context ctx)
		{
			List<RingCell> cells = ctx.Cells;
			List<int>[] near = new List<int>[cells.Count];
			for (int i = 0; i < cells.Count; i++)
			{
				near[i] = new List<int>();
			}

			for (int i = 0; i < cells.Count; i++)
			{
				for (int j = i + 1; j < cells.Count; j++)
				{
					if (cells[i].side != cells[j].side)
					{
						continue;
					}

					double ds = Ds(cells[i].s, cells[j].s);
					if (Math.Abs(ds) > 400)
					{
						continue;
					}

					List<V2> a = Points(cells[i], 0);
					List<V2> b = Points(cells[j], cells[i].s + ds - cells[j].s);
					if (Shared(a, b))
					{
						near[i].Add(j);
						near[j].Add(i);
					}
				}
			}

			for (int i = 0; i < cells.Count; i++)
			{
				cells[i].neighbours = near[i].ToArray();
			}
		}

		private static bool Shared(List<V2> a, List<V2> b)
		{
			List<V2> on = new List<V2>();
			Collect(a, b, on);
			Collect(b, a, on);
			for (int i = 0; i < on.Count; i++)
			{
				for (int j = i + 1; j < on.Count; j++)
				{
					if ((on[i] - on[j]).Length > 1)
					{
						return true;
					}
				}
			}

			return false;
		}

		private static void Collect(List<V2> corners, List<V2> poly, List<V2> on)
		{
			foreach (V2 v in corners)
			{
				for (int e = 0; e < poly.Count; e++)
				{
					if (Poly.PointSegment(v, poly[e], poly[(e + 1) % poly.Count]) < 0.05)
					{
						on.Add(v);
						break;
					}
				}
			}
		}

		/// Layer 4: the lakes the generator made stay lakes; a cell whose middle is in one is water
		private static void Lakes(Context ctx)
		{
			int n = 0;
			foreach (RingCell c in ctx.Cells)
			{
				foreach (RingLake lake in ctx.Input.Lakes)
				{
					double ds = Ds(lake.S, c.cs) / (lake.Radius * Math.Max(1, lake.Stretch));
					double da = (c.ca - lake.A) / lake.Radius;
					if (ds * ds + da * da < 1.1)
					{
						Claim(c, ClaimKind.Water, Use.Lake, -1, 0);
						n++;
						break;
					}
				}
			}

			ctx.Log.Add($"lakes: {n} cells under {ctx.Input.Lakes.Length} lakes");
		}

		private static bool Free(RingCell c) => c.claim == (int)ClaimKind.None;

		private static void Claim(RingCell c, ClaimKind kind, Use use, int owner, int ring)
		{
			c.claim = (int)kind;
			c.use = (int)use;
			c.owner = owner;
			c.ring = ring;
		}

		/// Layer 5: a city of 3 cells at each central station, a town of 2 at each halt, on the side with more garden
		/// city round it; then villages of one cell out among the exhibits, each with its own tram halt
		private static void Settle(Context ctx)
		{
			foreach (RingStation st in new List<RingStation>(ctx.Stations))
			{
				SettlementKind kind = st.grade == "central" ? SettlementKind.City : SettlementKind.Town;
				int size = kind == SettlementKind.City ? 3 : 2;
				int best = 0;
				double bestScore = double.MinValue;
				for (int side = -1; side <= 1; side += 2)
				{
					double score = 0;
					foreach (RingCell c in ctx.Cells)
					{
						if (c.side == side && Free(c) && Math.Abs(Ds(st.s, c.cs)) < 160)
						{
							score += c.exhibit == (int)RingExhibit.GardenTerraces ? 2 : 1;
						}
					}

					score += Unit(ctx, 3, st.id, side) * 0.5;
					if (score > bestScore)
					{
						bestScore = score;
						best = side;
					}
				}

				string name = st.name.Replace(" Central", "").Replace(" Halt", "");
				RingSettlement s = Grow(ctx, kind, size, st.s, best, name);
				if (s != null)
				{
					s.station = st.id;
					st.settlement = s.id;
				}
			}

			// Villages: one cell, well away from every other place and off the quay, in the country exhibits
			List<RingCell> order = new List<RingCell>(ctx.Cells);
			order.Sort((x, y) => Unit(ctx, 4, x.id).CompareTo(Unit(ctx, 4, y.id)));
			foreach (RingCell c in order)
			{
				if (!Free(c) || c.area < 2500 || Math.Abs(c.ca) < 70 || Math.Abs(c.ca) > 170)
				{
					continue;
				}

				RingExhibit e = (RingExhibit)c.exhibit;
				if (e == RingExhibit.LakeShore || e == RingExhibit.AlpineGarden || e == RingExhibit.GardenTerraces)
				{
					continue;
				}

				bool clear = true;
				foreach (RingSettlement other in ctx.Settlements)
				{
					double gap = other.kind == (int)SettlementKind.Village ? 330 : 260;
					if (Math.Abs(Ds(other.s, c.cs)) < gap)
					{
						clear = false;
					}
				}

				if (!clear)
				{
					continue;
				}

				string name = Name(ctx, c.exhibit, c.id);
				RingSettlement v = Grow(ctx, SettlementKind.Village, 1, c.cs, c.side, name, c.id);
				if (v == null)
				{
					continue;
				}

				RingStation halt = new RingStation
				{
					id = ctx.Stations.Count, name = name + " Halt", grade = "village halt", s = v.s, settlement = v.id,
				};
				ctx.Stations.Add(halt);
				v.station = halt.id;
			}

			int cities = 0, towns = 0, villages = 0;
			foreach (RingSettlement s in ctx.Settlements)
			{
				switch ((SettlementKind)s.kind)
				{
					case SettlementKind.City:
						cities++;
						break;
					case SettlementKind.Town:
						towns++;
						break;
					default:
						villages++;
						break;
				}
			}

			ctx.Log.Add($"settlements: {cities} cities, {towns} towns, {villages} villages");
		}

		private static string Name(Context ctx, int exhibit, int salt)
		{
			string[] first = RingExhibits.WordsOf(exhibit);
			string[] last = { "ford", "bury", "wick", "combe", "stead", "ley", "hithe", "worth", "den", "hurst", "field", "cote" };
			for (int attempt = 0; attempt < 100; attempt++)
			{
				string a = first[PlanRandom.Hash(ctx.Seed, salt, attempt * 2) % (uint)first.Length];
				string b = last[PlanRandom.Hash(ctx.Seed, salt, attempt * 2 + 1) % (uint)last.Length];
				string name = a + b;
				if (ctx.Names.Add(name))
				{
					return name;
				}
			}

			return "Village " + salt;
		}

		/// Takes a seed cell near a point and grows a settlement from it, nearest neighbours first
		private static RingSettlement Grow(Context ctx, SettlementKind kind, int size, double s, int side, string name, int seedCell = -1)
		{
			double targetA = side * (QuayHalf + 45);
			RingCell seed = seedCell >= 0 ? ctx.Cells[seedCell] : null;
			if (seed == null)
			{
				double best = double.MaxValue;
				foreach (RingCell c in ctx.Cells)
				{
					if (c.side != side || !Free(c))
					{
						continue;
					}

					double ds = Ds(s, c.cs), da = c.ca - targetA;
					double d = ds * ds + da * da;
					if (d < best)
					{
						best = d;
						seed = c;
					}
				}
			}

			if (seed == null)
			{
				return null;
			}

			RingSettlement st = new RingSettlement { id = ctx.Settlements.Count, name = name, kind = (int)kind, side = side };
			List<int> cells = new List<int> { seed.id };
			Claim(seed, ClaimKind.Settlement, UseOf(kind), st.id, 0);
			while (cells.Count < size)
			{
				RingCell next = null;
				double best = double.MaxValue;
				foreach (int id in cells)
				{
					foreach (int n in ctx.Cells[id].neighbours)
					{
						RingCell c = ctx.Cells[n];
						if (!Free(c))
						{
							continue;
						}

						double ds = Ds(s, c.cs), da = c.ca - targetA;
						double d = ds * ds + da * da;
						if (d < best)
						{
							best = d;
							next = c;
						}
					}
				}

				if (next == null)
				{
					ctx.Log.Add($"{name}: only {cells.Count} of {size} cells free");
					break;
				}

				Claim(next, ClaimKind.Settlement, UseOf(kind), st.id, 0);
				cells.Add(next.id);
			}

			st.cells = cells.ToArray();
			double sum = 0, area = 0, sa = 0;
			foreach (int id in cells)
			{
				RingCell c = ctx.Cells[id];
				sum += Ds(seed.cs, c.cs) * c.area;
				sa += c.ca * c.area;
				area += c.area;
			}

			st.s = kind == SettlementKind.Village ? (float)Wrap(seed.cs + sum / area) : (float)Wrap(s);
			st.a = (float)(sa / area);
			ExhibitKind home = RingExhibits.Of(Country(ctx, seed));
			st.farm = (int)home.Farm;
			st.industry = (int)home.Industry;
			// No two big places make the same thing
			Use[] makers = { World.Use.Glasshouses, World.Use.ResearchCampus, World.Use.SolarFlowers, World.Use.SeedBank, World.Use.SmallHydro, World.Use.TimberYard, World.Use.FishPonds };
			for (int k = 0; k < makers.Length && kind != SettlementKind.Village && ctx.Settlements.Exists(o => o.kind != (int)SettlementKind.Village && o.industry == st.industry); k++)
			{
				st.industry = (int)makers[(k + st.id) % makers.Length];
			}

			st.hero = Hero(kind, st.id);
			ctx.Settlements.Add(st);
			return st;
		}

		/// The farming country round a cell: its own exhibit if it is farmed, else the commonest farmed exhibit within
		/// 400 m on its side (a city on garden terraces farms what its neighbours grow)
		private static int Country(Context ctx, RingCell seed)
		{
			if (Farmed(seed.exhibit))
			{
				return seed.exhibit;
			}

			Dictionary<int, double> count = new Dictionary<int, double>();
			foreach (RingCell c in ctx.Cells)
			{
				if (c.side == seed.side && Farmed(c.exhibit) && Math.Abs(Ds(seed.cs, c.cs)) < 400)
				{
					count.TryGetValue(c.exhibit, out double n);
					count[c.exhibit] = n + c.area;
				}
			}

			int best = seed.exhibit;
			double most = 0;
			foreach (KeyValuePair<int, double> kv in count)
			{
				if (kv.Value > most)
				{
					most = kv.Value;
					best = kv.Key;
				}
			}

			return best;
		}

		private static bool Farmed(int exhibit) => !RingExhibits.Of(exhibit).Wooded && exhibit != (int)RingExhibit.GardenTerraces
			&& exhibit != (int)RingExhibit.LakeShore;

		private static Use UseOf(SettlementKind kind) => kind switch
		{
			SettlementKind.City => World.Use.City,
			SettlementKind.Town => World.Use.Town,
			_ => World.Use.Village,
		};

		private static string Hero(SettlementKind kind, int id)
		{
			string[] city =
			{
				"a white terraced arcology crowned with a roof forest", "a spiral library climbing round a glass atrium",
				"a concert shell of curved white ribs over the canal", "a vertical farm tower of blue glass and vines",
			};
			string[] town =
			{
				"a covered market under a living roof", "a clock tower wrapped in a hanging garden",
				"a bath house of tiled terraces stepping to the water", "a seed exchange under a glass dome",
			};
			string[] village =
			{
				"a round meeting house with a planted roof", "a bell tower over the halt", "a white dovecote tower",
				"a village press-house with a pergola", "a glasshouse café", "a stepped well garden",
			};
			string[] list = kind == SettlementKind.City ? city : kind == SettlementKind.Town ? town : village;
			return list[id % list.Length];
		}

		/// Layer 6: rings of fields round each place (city 3 rings, town 2, village 1), of the farm the exhibit grows
		/// or the place designates; its industry nearest the tram; woods are only farmed at their edge
		private static void Farms(Context ctx)
		{
			int farms = 0, industry = 0;
			foreach (RingSettlement st in ctx.Settlements)
			{
				int rings = st.kind == (int)SettlementKind.City ? 3 : st.kind == (int)SettlementKind.Town ? 2 : 1;
				List<int> frontier = new List<int>(st.cells);
				List<RingCell> mine = new List<RingCell>();
				for (int ring = 1; ring <= rings; ring++)
				{
					List<int> next = new List<int>();
					foreach (int id in frontier)
					{
						foreach (int n in ctx.Cells[id].neighbours)
						{
							RingCell c = ctx.Cells[n];
							if (!Free(c) || next.Contains(n))
							{
								continue;
							}

							ExhibitKind ex = RingExhibits.Of(c.exhibit);
							if (ex.Wooded && ring > 1)
							{
								continue;
							}

							Use use = ring == rings && rings > 1 ? (ex.Wooded ? World.Use.Coppice : World.Use.RoughPasture)
								: c.exhibit == (int)RingExhibit.GardenTerraces || ex.Wooded ? (Use)st.farm : ex.Farm;
							if (ring == 1 && st.kind == (int)SettlementKind.City)
							{
								use = World.Use.Gardens;
							}

							Claim(c, ClaimKind.Farm, use, st.id, ring);
							next.Add(n);
							mine.Add(c);
							farms++;
						}
					}

					frontier = next;
				}

				// Industry, of the place's designated kind, on the claimed cells nearest the canal (the tram brings it in)
				int want = st.kind == (int)SettlementKind.City ? 2 : st.kind == (int)SettlementKind.Town ? 1 : 0;
				mine.Sort((x, y) => Math.Abs(x.ca).CompareTo(Math.Abs(y.ca)));
				for (int k = 0; k < mine.Count && want > 0; k++)
				{
					if (mine[k].ring >= 2 || st.kind == (int)SettlementKind.Town)
					{
						mine[k].claim = (int)ClaimKind.Industry;
						mine[k].use = st.industry;
						want--;
						industry++;
						farms--;
					}
				}
			}

			ctx.Log.Add($"farms: {farms} cells, industry: {industry} cells");
		}

		/// Layer 7: the rest is the exhibit itself, wood or open country, with a tended edge where it meets the fields
		private static void Wild(Context ctx)
		{
			int forest = 0, wild = 0;
			foreach (RingCell c in ctx.Cells)
			{
				if (!Free(c))
				{
					continue;
				}

				ExhibitKind ex = RingExhibits.Of(c.exhibit);
				RingExhibit e = (RingExhibit)c.exhibit;
				if (e == RingExhibit.OrchardValley || e == RingExhibit.RiceTerraces || e == RingExhibit.TeaHills || e == RingExhibit.VineyardSlopes)
				{
					// A farmed exhibit is farmed all through: the ring keeps it, no settlement owns it
					Claim(c, ClaimKind.Farm, ex.Farm, -1, 0);
					continue;
				}

				ClaimKind kind = ex.Wooded ? ClaimKind.Forest : ClaimKind.Wild;
				Use use = e == RingExhibit.GardenTerraces ? World.Use.Gardens : ex.Wild;
				Claim(c, kind, use, -1, 0);
				if (kind == ClaimKind.Forest)
				{
					forest++;
				}
				else
				{
					wild++;
				}
			}

			foreach (RingCell c in ctx.Cells)
			{
				if (c.claim != (int)ClaimKind.Forest && c.claim != (int)ClaimKind.Wild)
				{
					continue;
				}

				foreach (int n in c.neighbours)
				{
					int k = ctx.Cells[n].claim;
					if (k == (int)ClaimKind.Farm || k == (int)ClaimKind.Settlement || k == (int)ClaimKind.Industry)
					{
						c.edge = true;
					}
				}
			}

			ctx.Log.Add($"forest: {forest} cells, wild: {wild} cells");
		}

		/// The plan's own checks: the spine untouched, every cell claimed, every place on the tram
		private static void Checks(Context ctx)
		{
			int crossing = 0, free = 0;
			foreach (RingCell c in ctx.Cells)
			{
				for (int v = 1; v < c.pts.Length; v += 2)
				{
					if (Math.Abs(c.pts[v]) < QuayHalf - 0.01)
					{
						crossing++;
						break;
					}
				}

				if (Free(c))
				{
					free++;
				}
			}

			int off = 0;
			foreach (RingSettlement s in ctx.Settlements)
			{
				if (s.station < 0)
				{
					off++;
				}
			}

			ctx.Log.Add(crossing == 0 ? "check: no cell reaches into the canal or the tram's quays" : $"CHECK FAILED: {crossing} cells reach into the spine");
			ctx.Log.Add(free == 0 ? "check: every cell claimed" : $"CHECK FAILED: {free} cells unclaimed");
			ctx.Log.Add(off == 0 ? "check: every settlement has a tram stop" : $"CHECK FAILED: {off} settlements off the tram");
		}
	}
}
