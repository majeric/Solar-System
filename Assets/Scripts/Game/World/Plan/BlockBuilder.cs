using System;
using System.Collections.Generic;

namespace World
{
	/// Layer 8: the pieces the paths leave become blocks, set back from each path by half its width. Each block is
	/// classed (the hero's site on purpose, civic blocks by the plaza, greens spread out, workshops by the railway
	/// and the industry, gardens on steep ground, allotments at a village's edge, homes everywhere else); built
	/// blocks are cut into plots along their frontage, back to back where deep, and each plot gets a kit piece
	/// from its province (by use, wet ground, slope and size) with Width, Depth, Storeys and Seed fitted to it,
	/// its front to the best path it faces. Interior plots with no frontage stay open, as shared courts and gardens.
	public static class BlockBuilder
	{
		private enum Role
		{
			Dwelling,
			Dense,
			Wet,
			Steep,
			Village,
			Workshop,
			WetWorkshop,
			Civic,
			Glass,
		}

		/// A kit piece the block builder fits: its province(s), what it's for, its graph's Width, Depth and Storeys
		/// ranges, the plot it wants (front width and depth) and its setback from the front
		private sealed class Form
		{
			public string Name, Provinces;
			public Role Role;
			public double MinW, MaxW, MinD, MaxD, PlotW, PlotD, Setback;
			public int MinS, MaxS;

			public Form(string name, string provinces, Role role, double minW, double maxW, double minD, double maxD, int minS, int maxS,
				double plotW, double plotD, double setback)
			{
				Name = name;
				Provinces = provinces;
				Role = role;
				MinW = minW;
				MaxW = maxW;
				MinD = minD;
				MaxD = maxD;
				MinS = minS;
				MaxS = maxS;
				PlotW = plotW;
				PlotD = plotD;
				Setback = setback;
			}
		}

		/// The province forms (World/ProvinceFormsA and B) and the kit pieces that fill blocks, by the graphs' own
		/// ranges. Names match KitCatalogue and the graph assets
		private static readonly Form[] Forms =
		{
			new Form("Courtyard House", "Dryfield", Role.Dwelling, 10, 26, 10, 22, 1, 2, 17, 19, 0.5),
			new Form("Courtyard House", "Dryfield", Role.Dense, 12, 26, 12, 22, 2, 2, 20, 21, 0.5),
			new Form("Earth House", "Dryfield", Role.Village, 9, 16, 8, 12, 1, 1, 16, 17, 2),
			new Form("Canal Row", "Saltmere", Role.Dwelling, 10, 28, 12, 16, 3, 4, 22, 19, 1),
			new Form("Canal Row", "Saltmere", Role.Dense, 14, 28, 13, 16, 4, 5, 26, 19, 1),
			new Form("Stilt House", "Saltmere", Role.Wet, 12, 26, 11, 18, 1, 3, 18, 21, 2),
			new Form("Stilt House", "Saltmere", Role.Village, 12, 20, 11, 15, 1, 2, 17, 19, 2),
			new Form("Stilted Saddle House", "Thwaite", Role.Dwelling, 9, 18, 7, 12, 1, 2, 14, 16, 2),
			new Form("Stilted Saddle House", "Thwaite", Role.Dense, 12, 18, 9, 12, 2, 2, 17, 16, 1.5),
			new Form("Turf House", "Carrowmoor", Role.Dwelling, 9, 20, 8, 14, 2, 3, 15, 17, 2),
			new Form("Turf House", "Carrowmoor", Role.Village, 9, 16, 8, 12, 2, 2, 14, 16, 2),
			new Form("Hill House", "Carrowmoor", Role.Steep, 4.5, 8, 8, 14, 3, 5, 7.5, 16, 1),
			new Form("Hill House", "Carrowmoor", Role.Dense, 4.5, 8, 9, 14, 4, 5, 7, 16, 0.5),
			new Form("Engawa House", "Appleforth", Role.Dwelling, 11, 24, 10, 18, 1, 2, 19, 23, 3),
			new Form("Cottage Pair", "Appleforth", Role.Dwelling, 10, 20, 12, 18, 2, 3, 16, 21, 2.5),
			new Form("Crescent", "Appleforth", Role.Dense, 26, 40, 12, 14, 3, 3, 38, 20, 2),
			new Form("Engawa House", "Appleforth", Role.Village, 11, 20, 10, 15, 1, 1, 18, 21, 3),
			new Form("Long Hall", "Wintermarch", Role.Dwelling, 10, 22, 8, 11, 1, 2, 17, 14, 1.5),
			new Form("Long Hall", "Wintermarch", Role.Dense, 14, 22, 9, 11, 2, 2, 20, 14, 1),
			new Form("Glasshouse", "Wintermarch", Role.Glass, 10, 30, 10, 14, 1, 2, 26, 19, 2),
			new Form("Town Terrace", "Carrowmoor Dryfield", Role.Dense, 20, 34, 12, 16, 3, 4, 30, 19, 1),
			new Form("Shop House", "Dryfield Saltmere Carrowmoor", Role.Workshop, 10, 18, 10, 14, 2, 3, 15, 17, 1),
			new Form("Boathouse", "Saltmere Carrowmoor Appleforth", Role.WetWorkshop, 8, 12, 15, 24, 1, 1, 12, 26, 1),
			new Form("Envelope Hall", "Thwaite Appleforth", Role.Workshop, 18, 36, 12, 22, 1, 2, 30, 26, 2),
			new Form("Polar Station", "Wintermarch", Role.Workshop, 20, 34, 10, 16, 1, 1, 30, 20, 2),
			new Form("Town Hall", "Dryfield Carrowmoor Saltmere", Role.Civic, 24, 40, 16, 28, 2, 3, 0, 0, 3),
			new Form("Civic Hall", "Appleforth Saltmere", Role.Civic, 28, 46, 18, 28, 2, 2, 0, 0, 3),
			new Form("School", "Appleforth", Role.Civic, 30, 46, 20, 32, 2, 2, 0, 0, 3),
			new Form("Pavilion", "Thwaite Appleforth", Role.Civic, 10, 16, 10, 16, 1, 1, 0, 0, 3),
			new Form("Envelope Hall", "Thwaite", Role.Civic, 18, 36, 12, 22, 1, 2, 0, 0, 3),
			new Form("Lab", "Wintermarch", Role.Civic, 14, 24, 10, 16, 1, 2, 0, 0, 2),
			new Form("Shop House", "Dryfield Saltmere Carrowmoor Thwaite Appleforth Wintermarch", Role.Civic, 10, 18, 10, 14, 2, 2, 0, 0, 2),
		};

		/// The hero's piece, from the words of its label (SettlementBuilder.Hero), most particular first
		private static readonly (string Words, string Piece, double MinW, double MaxW, double MinD, double MaxD)[] Heroes =
		{
			("lighthouse", "Working Lighthouse", 14, 22, 12, 20),
			("wind-catcher tower", "Wind Catcher", 2.4, 3, 8, 10),
			("lone wind-catcher", "Wind Catcher", 2, 3, 6, 10),
			("water garden", "Fountain Plaza", 20, 40, 20, 40),
			("oasis", "Fountain", 8, 10, 8, 10),
			("cistern", "Dome", 16, 25, 16, 25),
			("market hall", "Town Hall", 24, 40, 16, 28),
			("canal basin", "Civic Hall", 28, 46, 18, 28),
			("boathouses", "Boathouse", 8, 12, 15, 24),
			("tide mill", "Boathouse", 8, 12, 15, 24),
			("windmill", "Wind Turbine", 20, 34, 20, 34),
			("stilt houses", "Stilt House", 12, 26, 11, 18),
			("water temple", "Pavilion", 10, 16, 10, 16),
			("saddle-roofed", "Stilted Saddle House", 12, 18, 9, 12),
			("bamboo great hall", "Envelope Hall", 20, 36, 12, 22),
			("shrine", "Pavilion", 10, 16, 10, 16),
			("clock tower", "Bell Tower", 4, 6, 4, 6),
			("bell tower", "Bell Tower", 4, 6, 4, 6),
			("cathedral", "Civic Hall", 28, 46, 18, 28),
			("covered bridge", "Envelope Hall", 18, 30, 10, 16),
			("chapel", "Turf House", 9, 20, 8, 14),
			("assembly hall", "Civic Hall", 28, 46, 18, 28),
			("pagoda", "Pavilion", 10, 16, 10, 16),
			("tea house", "Engawa House", 11, 24, 10, 18),
			("glasshouse dome", "Dome", 18, 25, 18, 25),
			("observatory", "Observatory", 12, 16, 12, 18),
			("long hall", "Long Hall", 14, 22, 9, 11),
			("radar dome", "Dome", 14, 25, 14, 25),
		};

		private static readonly string[] WaterWords = { "river", "falls", "bridge", "lake", "harbour", "quay", "stilt", "oasis", "canal", "water", "tide", "bank" };
		private static readonly string[] HighWords = { "hill", "crag", "crowning", "observatory" };

		private sealed class Block
		{
			public Piece Shape;
			public Piece Source;
			public BlockClass Cls;
			public bool Decided;
			public double Area, MinWidth, Wet, Relief, Height;
			public V2 Centre;
			public int Front;
			public bool Rail, Industry, Farm;
		}

		public static void Build(PlanContext ctx)
		{
			List<string> names = new List<string>();
			Dictionary<string, int> index = new Dictionary<string, int>();
			int[] classes = new int[Enum.GetValues(typeof(BlockClass)).Length];
			int plots = 0, built = 0, blocks = 0;
			foreach (LayoutWork w in ctx.Layouts)
			{
				Lay(ctx, w, names, index);
				blocks += w.Layout.blocks.Length;
				foreach (PlanBlock b in w.Layout.blocks)
				{
					classes[b.cls]++;
				}

				plots += w.Layout.plots.Length;
				foreach (PlanPlot p in w.Layout.plots)
				{
					built += p.piece >= 0 ? 1 : 0;
				}
			}

			ctx.Plan.pieceNames = names.ToArray();
			List<string> parts = new List<string>();
			for (int k = 0; k < classes.Length; k++)
			{
				parts.Add($"{(BlockClass)k} {classes[k]}");
			}

			int dropped = 0;
			foreach (LayoutWork w in ctx.Layouts)
			{
				dropped += w.OnLine;
			}

			ctx.Log.Add($"Blocks: {blocks} ({string.Join(", ", parts)}); plots {plots}, {built} with a building, {names.Count} kit pieces used; " +
			            $"{dropped} plots on the open line's corridor left empty");
		}

		private static uint Hash(LayoutWork w, int a, int b = 0) => PlanRandom.Hash(w.S.id * 104729 + 7, a, b);

		private static double Unit(LayoutWork w, int a, int b = 0) => (Hash(w, a, b) & 0xFFFFFF) / 16777216.0;

		private static int Rank(PathKind k) => k switch
		{
			PathKind.Road => 4,
			PathKind.Cycle => 3,
			PathKind.Canal => 2,
			PathKind.River => 2,
			PathKind.Walkway => 2,
			PathKind.EdgeLane => 1,
			_ => 0,
		};

		private static void Lay(PlanContext ctx, LayoutWork w, List<string> names, Dictionary<string, int> index)
		{
			w.Live = new List<(V2 A, V2 B, double Half)>();
			List<(V2 A, V2 B, double Half)> ground = new List<(V2 A, V2 B, double Half)>();
			foreach (PlanPath path in w.Paths)
			{
				PathKind kind = (PathKind)path.kind;
				if ((path.flags & 4) != 0 || kind == PathKind.SkyTram)
				{
					continue;
				}

				(V2, V2, double) seg = (new V2(path.pts[0], path.pts[1]), new V2(path.pts[2], path.pts[3]), path.width / 2.0);
				ground.Add(seg);
				if (kind != PathKind.Rail)
				{
					w.Live.Add(seg);
				}
			}

			List<Block> list = new List<Block>();
			foreach (Piece p in w.Pieces)
			{
				Piece shape = Poly.Inset(p, id => id < 0 ? 0 : w.Lines[id].Width / 2);
				shape = ClearOfPaths(shape, ground);
				if (shape == null || shape.Area < 30)
				{
					continue;
				}

				list.Add(Measure(ctx, w, p, shape));
			}

			Classify(w, list);

			List<PlanBlock> outBlocks = new List<PlanBlock>();
			List<PlanPlot> outPlots = new List<PlanPlot>();
			list.RemoveAll(k => k.Cls == BlockClass.Water);
			for (int b = 0; b < list.Count; b++)
			{
				Block k = list[b];
				outBlocks.Add(new PlanBlock { cls = (int)k.Cls, area = (float)Math.Round(k.Area), pts = Flat(k.Shape.Pts) });
				Plots(w, k, b, outPlots, names, index);
			}

			w.Layout.blocks = outBlocks.ToArray();
			w.Layout.plots = OffTheLine(ctx, w, outBlocks, outPlots).ToArray();
		}

		/// The plots clear of the open line's corridor: one the corridor reaches is left empty, its ground a verge
		/// (the station's own block excepted, which stands at the line on purpose)
		private static List<PlanPlot> OffTheLine(PlanContext ctx, LayoutWork w, List<PlanBlock> blocks, List<PlanPlot> plots)
		{
			List<(V2 A, V2 B)> line = new List<(V2, V2)>();
			Vec3 o = new Vec3(w.S.x, w.S.y, w.S.z);
			foreach (PlanRail r in ctx.Plan.rails)
			{
				Vec3[] p = RailCorridorBuilder.PointsOf(r);
				for (int i = 0; i + 1 < p.Length; i++)
				{
					if (RailCorridorBuilder.Open(r.segs[i]) && ctx.Metres(p[i], o) < 1500)
					{
						line.Add((w.F.ToLocal(p[i]), w.F.ToLocal(p[i + 1])));
					}
				}
			}

			List<PlanPlot> kept = new List<PlanPlot>(plots.Count);
			foreach (PlanPlot plot in plots)
			{
				bool clear = true;
				if (blocks[plot.block].cls != (int)BlockClass.Station)
				{
					List<V2> poly = new List<V2>();
					for (int i = 0; i + 1 < plot.pts.Length; i += 2)
					{
						poly.Add(new V2(plot.pts[i], plot.pts[i + 1]));
					}

					foreach ((V2 a, V2 b) in line)
					{
						if (Poly.SegmentPolygon(a, b, poly) < RailCorridorBuilder.Corridor)
						{
							clear = false;
							w.OnLine++;
							break;
						}
					}
				}

				if (clear)
				{
					kept.Add(plot);
				}
			}

			return kept;
		}

		/// Cuts a block back from any path whose body (short of its junction ends) still overlaps it: where strips meet
		/// at bends and T-junctions unmitred, or a line ran on past a softened edge
		private static Piece ClearOfPaths(Piece shape, List<(V2 A, V2 B, double Half)> paths)
		{
			foreach ((V2 a, V2 b, double half) in paths)
			{
				if (shape == null)
				{
					return null;
				}

				V2 d = (b - a).Normalised;
				V2 along = d * Math.Min(half, (b - a).Length * 0.45);
				if (!Poly.Overlap(Poly.Strip(a + along, b - along, half - 0.1), shape.Pts))
				{
					continue;
				}

				V2 side = d.Left;
				if (side.Dot(shape.Centroid - a) < 0)
				{
					side = -side;
				}

				V2 from = a + side * (half + 0.05);
				shape = Poly.Clip(shape, from, side.Dot(d.Left) > 0 ? d : -d, Poly.Soft);
			}

			return shape;
		}

		/// A polygon's points rounded to 0.1 m and flattened, points that round together kept once
		private static float[] Flat(List<V2> pts)
		{
			List<float> f = new List<float>(pts.Count * 2);
			for (int i = 0; i < pts.Count; i++)
			{
				float x = SettlementPathsBuilder.R1(pts[i].X), y = SettlementPathsBuilder.R1(pts[i].Y);
				int n = f.Count;
				if (n >= 2 && f[n - 2] == x && f[n - 1] == y || i == pts.Count - 1 && n >= 2 && f[0] == x && f[1] == y)
				{
					continue;
				}

				f.Add(x);
				f.Add(y);
			}

			return f.ToArray();
		}

		private static Block Measure(PlanContext ctx, LayoutWork w, Piece source, Piece shape)
		{
			Block b = new Block { Shape = shape, Source = source, Area = shape.Area, Centre = shape.Centroid, MinWidth = Poly.MinWidth(shape.Pts) };
			Poly.Extent(shape.Pts, new V2(1, 0), out double x0, out double x1);
			Poly.Extent(shape.Pts, new V2(0, 1), out double y0, out double y1);
			int n = 0, wet = 0;
			double lo = double.MaxValue, hi = double.MinValue;
			double step = Math.Max(4, Math.Sqrt(b.Area) / 8);
			for (double x = x0 + step / 2; x < x1; x += step)
			{
				for (double y = y0 + step / 2; y < y1; y += step)
				{
					V2 p = new V2(x, y);
					if (!Poly.Contains(shape.Pts, p))
					{
						continue;
					}

					n++;
					wet += w.Ground.Wet(p) ? 1 : 0;
				}
			}

			foreach (V2 p in shape.Pts)
			{
				double h = w.Ground.Height(p);
				lo = Math.Min(lo, h);
				hi = Math.Max(hi, h);
			}

			b.Height = w.Ground.Height(b.Centre);
			b.Wet = n > 0 ? (double)wet / n : w.Ground.Wet(b.Centre) ? 1 : 0;
			b.Relief = hi - lo;
			b.Front = BestFront(w, shape);
			for (int i = 0; i < source.Edges.Count; i++)
			{
				int id = source.Edges[i];
				if (id < 0)
				{
					continue;
				}

				CutLine l = w.Lines[id];
				b.Rail |= l.Kind == PathKind.Rail;
				if (l.Kind == PathKind.EdgeLane && l.Outside >= 0)
				{
					PlanCell c = ctx.Cells[l.Outside];
					b.Industry |= c.claim == (int)ClaimKind.Industry;
					b.Farm |= c.claim == (int)ClaimKind.Farm;
				}
			}

			return b;
		}

		/// The edge a block or plot faces: the best path along it (a road over a walkway), then the longest
		private static int BestFront(LayoutWork w, Piece p)
		{
			int best = -1;
			double score = 0;
			for (int i = 0; i < p.Pts.Count; i++)
			{
				int id = p.Edges[i];
				if (id < 0)
				{
					continue;
				}

				int rank = Rank(w.Lines[id].Kind);
				double length = (p.Pts[(i + 1) % p.Pts.Count] - p.Pts[i]).Length;
				if (rank == 0 || length < 4 || !Live(w, V2.Lerp(p.Pts[i], p.Pts[(i + 1) % p.Pts.Count], 0.5)))
				{
					continue;
				}

				double s = rank * 1000 + length;
				if (s > score)
				{
					score = s;
					best = i;
				}
			}

			return best;
		}

		/// Whether a point at a block's edge faces a path that's still there (not dropped over water)
		private static bool Live(LayoutWork w, V2 at)
		{
			if (w.Live == null)
			{
				return true;
			}

			foreach ((V2 a, V2 b, double half) in w.Live)
			{
				if (Poly.PointSegment(at, a, b) <= half + 0.4)
				{
					return true;
				}
			}

			return false;
		}

		/// The edges a plot can front, best first
		private static List<int> Fronts(LayoutWork w, Piece p)
		{
			List<(double Score, int Edge)> found = new List<(double, int)>();
			for (int i = 0; i < p.Pts.Count; i++)
			{
				int id = p.Edges[i];
				if (id < 0)
				{
					continue;
				}

				int rank = Rank(w.Lines[id].Kind);
				double length = (p.Pts[(i + 1) % p.Pts.Count] - p.Pts[i]).Length;
				if (rank > 0 && length >= 4 && Live(w, V2.Lerp(p.Pts[i], p.Pts[(i + 1) % p.Pts.Count], 0.5)))
				{
					found.Add((rank * 1000 + length, i));
				}
			}

			found.Sort((x, y) => y.Score.CompareTo(x.Score));
			List<int> edges = new List<int>();
			foreach ((double _, int e) in found)
			{
				edges.Add(e);
			}

			return edges;
		}

		private static void Decide(Block b, BlockClass c)
		{
			b.Cls = c;
			b.Decided = true;
		}

		private static void Classify(LayoutWork w, List<Block> blocks)
		{
			SettlementKind kind = w.S.Kind;
			foreach (Block b in blocks)
			{
				if (b.Source.Locked)
				{
					Decide(b, b.Source.Reserved);
				}
				else if (b.Wet > 0.4)
				{
					Decide(b, BlockClass.Water);
				}
				else if (b.Area < 120 || b.MinWidth < 6.5 || b.Front < 0)
				{
					Decide(b, b.Area > 400 && b.MinWidth > 10 ? BlockClass.Garden : BlockClass.Verge);
				}
				else if (b.Relief / Math.Sqrt(b.Area) > 0.55)
				{
					Decide(b, BlockClass.Garden);
				}
				else if (b.Source.District == SettlementPathsBuilder.DistrictGlass)
				{
					Decide(b, BlockClass.Garden);
				}
			}

			// The hero, on purpose: by the water, on the height or by the plaza, as its label asks
			string label = (w.S.hero ?? "").ToLowerInvariant();
			if (!w.S.elevator)
			{
				bool water = Any(label, WaterWords), high = Any(label, HighWords);
				Block hero = null;
				double best = double.MinValue;
				foreach (Block b in blocks)
				{
					if (b.Decided || b.Area < (kind == SettlementKind.Village ? 300 : 550) || b.Wet > 0.25)
					{
						continue;
					}

					double s = water ? -WaterDistance(w, b.Centre) * 4 - (b.Centre - w.Centre).Length * 0.5 :
						high ? b.Height * 3 - (b.Centre - w.Centre).Length * 0.2 :
						-(b.Centre - w.Centre).Length + Math.Min(b.Area, 2500) / 120;
					if (s > best)
					{
						best = s;
						hero = b;
					}
				}

				if (hero != null)
				{
					Decide(hero, BlockClass.Hero);
				}
			}

			// Civic blocks round the plaza
			int civic = kind == SettlementKind.City ? 4 : kind == SettlementKind.Town ? 2 : 1;
			List<Block> near = new List<Block>();
			foreach (Block b in blocks)
			{
				if (!b.Decided && b.Area >= (kind == SettlementKind.Village ? 250 : 450))
				{
					near.Add(b);
				}
			}

			near.Sort((a, b) => (a.Centre - w.Centre).Length.CompareTo((b.Centre - w.Centre).Length));
			for (int i = 0; i < Math.Min(civic, near.Count); i++)
			{
				Decide(near[i], BlockClass.Civic);
			}

			// Greens, spread out: each as far as can be from the plaza and the greens before it
			if (kind != SettlementKind.Village && kind != SettlementKind.ResearchStation)
			{
				int greens = Math.Max(kind == SettlementKind.City ? 2 : 1, blocks.Count / 14);
				List<V2> taken = new List<V2> { w.Centre };
				for (int g = 0; g < greens; g++)
				{
					Block pick = null;
					double far = 0;
					foreach (Block b in blocks)
					{
						if (b.Decided || b.Area < 700 || b.Area > 5000)
						{
							continue;
						}

						double d = double.MaxValue;
						foreach (V2 t in taken)
						{
							d = Math.Min(d, (b.Centre - t).Length);
						}

						if (d > far)
						{
							far = d;
							pick = b;
						}
					}

					if (pick == null)
					{
						break;
					}

					Decide(pick, BlockClass.Green);
					taken.Add(pick.Centre);
				}
			}

			// Workshops by the railway and the industry; terraces and allotments; homes everywhere else
			V2 across = w.Contour.Left;
			for (int i = 0; i < blocks.Count; i++)
			{
				Block b = blocks[i];
				if (b.Decided)
				{
					continue;
				}

				double u = Unit(w, 70, i);
				if (b.Rail || b.Industry || kind == SettlementKind.City && b.Source.District == SettlementPathsBuilder.DistrictRing && u < 0.08)
				{
					Decide(b, BlockClass.Workshop);
				}
				else if (w.Province == "Thwaite" && ((int)Math.Floor((b.Centre - w.Centre).Dot(across) / w.Style.A) & 1) == 1 && u < 0.6)
				{
					Decide(b, BlockClass.Garden);
				}
				else if (kind == SettlementKind.Village && b.Farm && u < 0.3)
				{
					Decide(b, BlockClass.Garden);
				}
				else
				{
					Decide(b, BlockClass.Dwelling);
				}
			}
		}

		private static bool Any(string text, string[] words)
		{
			foreach (string s in words)
			{
				if (text.Contains(s))
				{
					return true;
				}
			}

			return false;
		}

		private static double WaterDistance(LayoutWork w, V2 p)
		{
			double best = 400;
			for (int k = 0; k < 16; k++)
			{
				V2 d = V2.Angle(k * Math.PI / 8);
				for (double r = 0; r < best; r += 6)
				{
					if (w.Ground.Wet(p + d * r))
					{
						best = r;
						break;
					}
				}
			}

			return best;
		}

		private static bool Has(string provinces, string province) => (" " + provinces + " ").Contains(" " + province + " ");

		private static Form Pick(LayoutWork w, Role role, int salt)
		{
			List<Form> options = new List<Form>();
			foreach (Form f in Forms)
			{
				if (f.Role == role && Has(f.Provinces, w.Province))
				{
					options.Add(f);
				}
			}

			return options.Count == 0 ? null : options[(int)(Hash(w, 80, salt) % (uint)options.Count)];
		}

		/// The dwelling form for a block: on wet or steep ground the province's form for it, dense forms in a city's
		/// core and a town's middle, light ones in a village
		private static Form Dwelling(LayoutWork w, Block b, int salt)
		{
			Form f = null;
			if (b.Wet > 0.02 || WaterDistance(w, b.Centre) < 25)
			{
				f = Pick(w, Role.Wet, salt);
			}

			if (f == null && b.Relief / Math.Sqrt(b.Area) > 0.25)
			{
				f = Pick(w, Role.Steep, salt);
			}

			bool dense = w.S.Kind == SettlementKind.City && (b.Source.District == SettlementPathsBuilder.DistrictCore || Unit(w, 90, salt) < 0.35) ||
			             w.S.Kind == SettlementKind.Town && (b.Centre - w.Centre).Length < w.Radius * 0.45;
			if (f == null && dense)
			{
				f = Pick(w, Role.Dense, salt);
			}

			if (f == null && (w.S.Kind == SettlementKind.Village || w.S.Kind == SettlementKind.ResearchStation))
			{
				f = Pick(w, Role.Village, salt);
			}

			return f ?? Pick(w, Role.Dwelling, salt);
		}

		private static void Plots(LayoutWork w, Block b, int blockIndex, List<PlanPlot> plots, List<string> names, Dictionary<string, int> index)
		{
			int salt = blockIndex * 131 + 7;
			switch (b.Cls)
			{
				case BlockClass.Dwelling:
				case BlockClass.Workshop:
				case BlockClass.Garden:
				{
					Form f;
					if (b.Cls == BlockClass.Dwelling)
					{
						f = Dwelling(w, b, salt);
					}
					else if (b.Cls == BlockClass.Workshop)
					{
						f = (b.Wet > 0.02 || WaterDistance(w, b.Centre) < 25 ? Pick(w, Role.WetWorkshop, salt) : null) ?? Pick(w, Role.Workshop, salt);
					}
					else
					{
						f = b.Source.District == SettlementPathsBuilder.DistrictGlass ? Pick(w, Role.Glass, salt) : null;
					}

					if (f == null)
					{
						return;
					}

					Form small = Smallest(w, f.Role == Role.Glass ? Role.Glass : f.Role == Role.Workshop || f.Role == Role.WetWorkshop ? Role.Civic : Role.Dwelling);
					foreach (Piece q in Cut(w, b.Shape, f))
					{
						PlanPlot o = Fit(w, q, blockIndex, f.Name, f.MinW, f.MaxW, f.MinD, f.MaxD, Storeys(w, b, f, plots.Count), f.Setback, plots, names, index, false);
						Form village = Pick(w, Role.Village, salt) ?? small;
						foreach (Form g in new[] { small, village })
						{
							if (o.piece < 0 && g != null && g != f)
							{
								Place(w, q, o, g.Name, g.MinW, g.MaxW, g.MinD, g.MaxD, Storeys(w, b, g, plots.Count), Math.Min(g.Setback, 1), false, names, index);
							}
						}
					}

					return;
				}
				case BlockClass.Civic:
				{
					Form f = null;
					for (int k = 0; k < 4 && f == null; k++)
					{
						Form c = Pick(w, Role.Civic, salt + k);
						if (c != null && b.MinWidth > c.MinD + 4 && b.Area > c.MinW * c.MinD * 1.6)
						{
							f = c;
						}
					}

					f ??= Smallest(w, Role.Civic);
					if (f != null)
					{
						Fit(w, b.Shape, blockIndex, f.Name, f.MinW, f.MaxW, f.MinD, f.MaxD, Storeys(w, b, f, plots.Count), f.Setback, plots, names, index, true);
					}

					return;
				}
				case BlockClass.Hero:
				{
					if (w.S.elevator && b.Source.Locked)
					{
						// Only the base's own block; the ramp's strip beside it stays empty
						if ((b.Shape.Centroid - w.ElevatorAt).Length < 20)
						{
							Feature(w, b, blockIndex, "Space Elevator", 30, plots, names, index);
						}

						return;
					}

					string label = (w.S.hero ?? "").ToLowerInvariant();
					foreach ((string words, string piece, double minW, double maxW, double minD, double maxD) in Heroes)
					{
						if (label.Contains(words))
						{
							Fit(w, b.Shape, blockIndex, piece, minW, maxW, minD, maxD, 2, 3, plots, names, index, true);
							return;
						}
					}

					Fit(w, b.Shape, blockIndex, "Civic Hall", 20, 46, 14, 28, 2, 3, plots, names, index, true);
					return;
				}
				case BlockClass.Station:
					Fit(w, b.Shape, blockIndex, "Rail Station", 20, 60, 8, 18, 1, 0.5, plots, names, index, true);
					return;
				case BlockClass.Pad:
					Feature(w, b, blockIndex, "Landing Pad", 22, plots, names, index);
					return;
				case BlockClass.Plaza:
				{
					string piece = w.Province switch
					{
						"Dryfield" => "Fountain",
						"Appleforth" => "Fountain",
						"Saltmere" => "Fountain",
						"Wintermarch" => "Kiosk",
						_ => "Market Stall",
					};
					Feature(w, b, blockIndex, piece, 9, plots, names, index);
					return;
				}
			}
		}

		private static Form Smallest(LayoutWork w, Role role)
		{
			Form best = null;
			foreach (Form f in Forms)
			{
				if (f.Role == role && Has(f.Provinces, w.Province) && (best == null || f.MinW * f.MinD < best.MinW * best.MinD))
				{
					best = f;
				}
			}

			return best;
		}

		private static int Storeys(LayoutWork w, Block b, Form f, int salt)
		{
			double u = Unit(w, 95, salt);
			double t = w.S.Kind switch
			{
				SettlementKind.City => b.Source.District == SettlementPathsBuilder.DistrictCore ? 1 : 0.45 + 0.4 * u,
				SettlementKind.Town => 0.25 + 0.5 * u,
				_ => 0.3 * u,
			};
			return f.MinS + (int)Math.Round((f.MaxS - f.MinS) * t);
		}

		/// Cuts a block into plots along its frontage: deep blocks back to back first, then across the front at the
		/// form's plot width
		private static List<Piece> Cut(LayoutWork w, Piece block, Form f)
		{
			List<Piece> done = new List<Piece>();
			Stack<Piece> todo = new Stack<Piece>();
			todo.Push(block);
			int guard = 0;
			while (todo.Count > 0 && guard++ < 600)
			{
				Piece q = todo.Pop();
				int front = BestFront(w, q);
				if (front < 0)
				{
					done.Add(q);
					continue;
				}

				V2 a = q.Pts[front];
				V2 t = (q.Pts[(front + 1) % q.Pts.Count] - a).Normalised, n = t.Left;
				double depth = 0;
				foreach (V2 p in q.Pts)
				{
					depth = Math.Max(depth, (p - a).Dot(n));
				}

				Poly.Extent(q.Pts, t, out double lo, out double hi);
				double along = hi - lo;
				if (depth > f.PlotD * 1.9)
				{
					V2 at = a + n * f.PlotD;
					Piece back = Poly.Clip(q, at, t, Poly.Soft), fore = Poly.Clip(q, at, -t, Poly.Soft);
					// Back to back only where the back faces a path of its own, or the block is deep enough for a
					// shared court behind; otherwise one deep plot with a long garden
					bool backFaces = back != null && BestFront(w, back) >= 0;
					if (back != null && fore != null && back.Area > 20 && fore.Area > 20 && (backFaces || depth > f.PlotD * 3.2))
					{
						todo.Push(back);
						todo.Push(fore);
						continue;
					}
				}

				if (along > f.PlotW * 1.6)
				{
					int count = (int)Math.Round(along / f.PlotW);
					double at = lo + along * Math.Max(1, count / 2) / Math.Max(2, count);
					V2 p0 = t * at;
					Piece left = Poly.Clip(q, p0, n, Poly.Soft), right = Poly.Clip(q, p0, -n, Poly.Soft);
					if (left != null && right != null && left.Area > 20 && right.Area > 20)
					{
						todo.Push(left);
						todo.Push(right);
						continue;
					}
				}

				done.Add(q);
			}

			Merge(w, done, f.PlotW * f.PlotD * 0.6);
			return done;
		}

		/// Folds small plots, and plots with no front, into a neighbour they share a whole edge with, where the two
		/// make one convex plot: no triangles and leftovers too small for a house
		private static void Merge(LayoutWork w, List<Piece> plots, double small)
		{
			for (int round = 0; round < 3; round++)
			{
				bool changed = false;
				for (int a = 0; a < plots.Count; a++)
				{
					Piece q = plots[a];
					if (q.Area >= small && Fronts(w, q).Count > 0)
					{
						continue;
					}

					int bestB = -1;
					Piece best = null;
					for (int b = 0; b < plots.Count; b++)
					{
						Piece u = b == a ? null : Union(q, plots[b]);
						if (u != null && (best == null || plots[b].Area < plots[bestB].Area))
						{
							best = u;
							bestB = b;
						}
					}

					if (best == null)
					{
						continue;
					}

					plots[a] = best;
					plots.RemoveAt(bestB);
					changed = true;
					break;
				}

				if (!changed)
				{
					round = 3;
				}
				else
				{
					round = -1;
					if (plots.Count < 2)
					{
						return;
					}
				}
			}
		}

		/// Two convex polygons sharing a whole edge, as one, if that is convex; else null
		private static Piece Union(Piece q, Piece r)
		{
			int n = q.Pts.Count, m = r.Pts.Count;
			for (int i = 0; i < n; i++)
			{
				for (int j = 0; j < m; j++)
				{
					if ((q.Pts[i] - r.Pts[(j + 1) % m]).Length > 0.05 || (q.Pts[(i + 1) % n] - r.Pts[j]).Length > 0.05)
					{
						continue;
					}

					Piece u = q.CopyMeta(new Piece());
					for (int k = 1; k <= n; k++)
					{
						int at = (i + k) % n;
						u.Pts.Add(q.Pts[at]);
						u.Edges.Add(at == i ? r.Edges[(j + 1) % m] : q.Edges[at]);
					}

					for (int k = 2; k < m; k++)
					{
						int at = (j + k) % m;
						u.Pts.Add(r.Pts[at]);
						u.Edges.Add(r.Edges[at]);
					}

					for (int k = 0; k < u.Pts.Count; k++)
					{
						V2 a = u.Pts[k], b = u.Pts[(k + 1) % u.Pts.Count], c = u.Pts[(k + 2) % u.Pts.Count];
						if ((b - a).Cross(c - b) < -1e-6)
						{
							return null;
						}
					}

					return Poly.Clean(u);
				}
			}

			return null;
		}

		/// Fits a piece into a plot: set back from its front, as wide and deep as the plot allows within the piece's
		/// ranges, centred on the frontage; an open plot if it won't go
		private static PlanPlot Fit(LayoutWork w, Piece plot, int block, string piece, double minW, double maxW, double minD, double maxD, int storeys,
			double setback, List<PlanPlot> plots, List<string> names, Dictionary<string, int> index, bool whole)
		{
			PlanPlot o = new PlanPlot { block = block, pts = Flat(plot.Pts), seed = (int)(Hash(w, 100, plots.Count) & 0x7FFFFFFF) };
			plots.Add(o);
			Place(w, plot, o, piece, minW, maxW, minD, maxD, storeys, setback, whole, names, index);
			return o;
		}

		/// Tries each front the plot has, best first; false if the piece goes nowhere
		private static bool Place(LayoutWork w, Piece plot, PlanPlot o, string piece, double minW, double maxW, double minD, double maxD, int storeys,
			double setback, bool whole, List<string> names, Dictionary<string, int> index)
		{
			foreach (int front in Fronts(w, plot))
			{
				if (PlaceAt(w, plot, o, front, piece, minW, maxW, minD, maxD, storeys, setback, whole, names, index))
				{
					return true;
				}
			}

			return false;
		}

		private static bool PlaceAt(LayoutWork w, Piece plot, PlanPlot o, int front, string piece, double minW, double maxW, double minD, double maxD,
			int storeys, double setback, bool whole, List<string> names, Dictionary<string, int> index)
		{
			V2 a = plot.Pts[front];
			V2 t = (plot.Pts[(front + 1) % plot.Pts.Count] - a).Normalised, n = t.Left;
			double depth = 0;
			foreach (V2 p in plot.Pts)
			{
				depth = Math.Max(depth, (p - a).Dot(n));
			}

			double rear = whole ? 1.5 : 2.5;
			for (double d = Math.Min(maxD, depth - setback - rear); d >= minD - 1e-6; d -= 1)
			{
				if (!Poly.Chord(plot.Pts, a + n * setback, t, out double lo0, out double hi0) ||
				    !Poly.Chord(plot.Pts, a + n * (setback + d), t, out double lo1, out double hi1))
				{
					continue;
				}

				double lo = Math.Max(lo0, lo1) + 0.8, hi = Math.Min(hi0, hi1) - 0.8;
				double width = Math.Min(maxW, hi - lo);
				if (width < minW)
				{
					continue;
				}

				double mid = (lo + hi) / 2;
				V2 c = a + t * mid + n * (setback + d / 2);
				if (Wet(w, c, t * (width / 2), n * (d / 2)) || !Within(plot.Pts, c, t * (width / 2), n * (d / 2)))
				{
					continue;
				}

				float rx = SettlementPathsBuilder.R1(c.X), ry = SettlementPathsBuilder.R1(c.Y), rw = SettlementPathsBuilder.R1(width);
				float rd = SettlementPathsBuilder.R1(d), yaw = (float)Math.Round((-n).Heading * 180 / Math.PI, 1);
				if (!Stored(o.pts, rx, ry, yaw, rw, rd))
				{
					continue;
				}

				o.x = rx;
				o.y = ry;
				o.yaw = yaw;
				o.w = rw;
				o.d = rd;
				o.storeys = storeys;
				o.piece = Name(piece, names, index);
				return true;
			}

			return false;
		}

		/// The building as stored (rounded) inside the plot as stored, as PlanChecks will see them
		private static bool Stored(float[] plot, float x, float y, float yaw, float w, float d)
		{
			List<V2> poly = new List<V2>();
			for (int i = 0; i + 1 < plot.Length; i += 2)
			{
				poly.Add(new V2(plot[i], plot[i + 1]));
			}

			V2 front = V2.Angle(yaw * Math.PI / 180);
			return Within(poly, new V2(x, y), front.Left * (w / 2.0), front * (d / 2.0));
		}

		private static bool Within(List<V2> poly, V2 c, V2 half, V2 deep) =>
			Poly.Contains(poly, c + half + deep, -0.1) && Poly.Contains(poly, c - half + deep, -0.1) && Poly.Contains(poly, c + half - deep, -0.1) &&
			Poly.Contains(poly, c - half - deep, -0.1);

		/// Whether a building's middle or any corner (exactly, and half a metre out: the lake raster is nearest-sample) is on wet ground
		private static bool Wet(LayoutWork w, V2 c, V2 half, V2 deep)
		{
			V2 h2 = half + half.Normalised * 0.5, d2 = deep + deep.Normalised * 0.5;
			return Corners(w, c, half, deep) || Corners(w, c, h2, d2);
		}

		private static bool Corners(LayoutWork w, V2 c, V2 half, V2 deep)
		{
			return w.Ground.Wet(c) || w.Ground.Wet(c + half + deep) || w.Ground.Wet(c - half + deep) || w.Ground.Wet(c + half - deep) ||
			       w.Ground.Wet(c - half - deep);
		}

		/// A feature that stands in the middle of its block (a pad, a fountain, the elevator)
		private static void Feature(LayoutWork w, Block b, int block, string piece, double size, List<PlanPlot> plots, List<string> names, Dictionary<string, int> index)
		{
			int front = BestFront(w, b.Shape);
			V2 facing = front >= 0 ? -(b.Shape.Pts[(front + 1) % b.Shape.Pts.Count] - b.Shape.Pts[front]).Normalised.Left : new V2(0, -1);
			double s = Math.Min(size, b.MinWidth * 0.55);
			PlanPlot o = new PlanPlot
			{
				block = block,
				pts = Flat(b.Shape.Pts),
				seed = (int)(Hash(w, 100, plots.Count) & 0x7FFFFFFF),
			};
			plots.Add(o);
			V2 c = b.Shape.Centroid;
			V2 fx = facing.Left, fy = facing;
			while (s >= 3 && (!Within(b.Shape.Pts, c, fx * (s / 2), fy * (s / 2)) || piece != "Space Elevator" && Wet(w, c, fx * (s / 2), fy * (s / 2))))
			{
				s *= 0.85;
			}

			if (s < 3)
			{
				return;
			}

			o.x = SettlementPathsBuilder.R1(c.X);
			o.y = SettlementPathsBuilder.R1(c.Y);
			o.yaw = (float)Math.Round(facing.Heading * 180 / Math.PI, 1);
			o.w = SettlementPathsBuilder.R1(s);
			o.d = SettlementPathsBuilder.R1(s);
			o.storeys = 1;
			o.piece = Name(piece, names, index);
		}

		private static int Name(string piece, List<string> names, Dictionary<string, int> index)
		{
			if (!index.TryGetValue(piece, out int i))
			{
				i = names.Count;
				names.Add(piece);
				index[piece] = i;
			}

			return i;
		}
	}
}
