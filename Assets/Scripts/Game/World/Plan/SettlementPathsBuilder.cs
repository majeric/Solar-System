using System;
using System.Collections.Generic;

namespace World
{
	/// How a province lays out its paths (the design's layer 7)
	public enum FillMode
	{
		/// Tight lanes at wandering angles (Dryfield's courtyard quarters, every city's old core)
		Organic,
		/// Straight streets both ways (a city's later ring in Dryfield)
		Grid,
		/// Lanes along the contours, short stepped cross lanes staggered between them (Carrowmoor, Thwaite)
		Contour,
		/// Quays and canals parallel to the shore, streets down to the water (Saltmere)
		Canal,
		/// Spokes from a green and rings across them (Appleforth's garden city)
		Radial,
		/// A covered spine with short ribs, packed inside a sheltered edge, glasshouses outside (Wintermarch)
		Fishbone,
	}

	/// One province's way with paths
	public sealed class LayoutStyle
	{
		public string Name;
		public FillMode Fill;
		/// Walkway width, the target block area, the two spacings the fill uses (m, m², m, m) and the narrowest block
		public double Lane, Block, A, B, MinWidth;
		public bool Canals;
	}

	/// Each settlement's working state while its paths are cut and its blocks made
	public sealed class LayoutWork
	{
		public PlanSettlement S;
		public LocalFrame F;
		public string Province;
		public LayoutStyle Style;
		public LayoutGround Ground;
		public HashSet<int> Own = new HashSet<int>();
		public Dictionary<int, List<V2>> CellPolys = new Dictionary<int, List<V2>>();
		public List<Piece> Pieces = new List<Piece>();
		public List<CutLine> Lines = new List<CutLine>();
		public V2 Centre, Axis, Contour, Seaward;
		public bool HasSeaward;
		/// The radius of a disc of the settlement's area (m)
		public double Radius;
		public double[] WedgeAngles;
		public V2 StationAt, PadAt, ElevatorAt;
		/// The station's centre on its line (the plot stands beside it)
		public V2 StationLine;
		public bool HasStation, HasPad, HasElevator;
		public List<PlanPath> Paths = new List<PlanPath>();
		/// The railway and river corridors' centrelines and half widths, for keeping sites off them
		public List<(V2 A, V2 B, double Half)> Corridors = new List<(V2, V2, double)>();
		public int DeadEnds;
		/// The paths a front may face once the paths are final (on the ground and walkable), with half widths
		public List<(V2 A, V2 B, double Half)> Live;
		/// Terraces: accept narrow strips (they become terrace gardens) so the contour lines run unbroken
		public bool Loose;
		public PlanLayout Layout;
		/// Plots dropped because the open line's corridor reached them
		public int OnLine;
	}

	/// The ground under a settlement in its own frame: heights, sea, lakes and rivers
	public sealed class LayoutGround
	{
		private readonly PlanContext _ctx;
		private readonly LocalFrame _f;
		public readonly List<(V2 A, V2 B, double Half)> River = new List<(V2, V2, double)>();

		public LayoutGround(PlanContext ctx, LocalFrame f)
		{
			_ctx = ctx;
			_f = f;
		}

		public double Height(V2 p)
		{
			GroundField g = _ctx.Ground;
			Vec3 d = _f.ToDirection(p);
			double lat = Math.Asin(Math.Max(-1, Math.Min(1, d.Y)));
			double lon = Math.Atan2(d.Z, d.X);
			double fx = (lon + Math.PI) / (2 * Math.PI) * g.Width - 0.5;
			double fy = Math.Max(0, Math.Min(g.Height - 1.001, (Math.PI / 2 - lat) / Math.PI * g.Height - 0.5));
			int i0 = (int)Math.Floor(fx), j0 = (int)fy;
			double tx = fx - i0, ty = fy - j0;
			int ia = ((i0 % g.Width) + g.Width) % g.Width, ib = (ia + 1) % g.Width;
			double a = g.Heights[j0 * g.Width + ia] * (1 - tx) + g.Heights[j0 * g.Width + ib] * tx;
			double b = g.Heights[(j0 + 1) * g.Width + ia] * (1 - tx) + g.Heights[(j0 + 1) * g.Width + ib] * tx;
			return a * (1 - ty) + b * ty;
		}

		public bool Lake(V2 p) => _ctx.Water[_ctx.Ground.IndexOf(_f.ToDirection(p))] == 2;

		/// Metres from a river's bank (negative: in the river)
		public double RiverGap(V2 p)
		{
			double best = double.MaxValue;
			foreach ((V2 a, V2 b, double half) in River)
			{
				best = Math.Min(best, Poly.PointSegment(p, a, b) - half);
			}

			return best;
		}

		public bool Wet(V2 p) => Height(p) <= 0.3 || Lake(p) || RiverGap(p) < 0;
	}

	/// Layer 7: the paths inside each settlement. Its cells are cut, one straight line at a time, into convex pieces:
	/// first the railway and river corridors and the reserved sites (station, pad, the elevator's foot, the plaza),
	/// then the province's plan (Appleforth's spokes and rings, Carrowmoor's and Thwaite's contour lanes, Saltmere's
	/// quays and canals, Dryfield's tight lanes, Wintermarch's sheltered spine; a city's organic old core inside a
	/// regular ring), then finer walkways until every piece is block-sized. Every cut is a path; the pieces are the
	/// blocks the block builder fills. Dead ends are pruned, short wet runs become bridges, steep runs steps.
	public static class SettlementPathsBuilder
	{
		public static readonly Dictionary<string, LayoutStyle> Styles = new Dictionary<string, LayoutStyle>
		{
			["Dryfield"] = new LayoutStyle { Name = "courtyard lanes", Fill = FillMode.Organic, Lane = 2.5, Block = 700, A = 46, B = 34, MinWidth = 11 },
			["Saltmere"] = new LayoutStyle { Name = "quays and canals", Fill = FillMode.Canal, Lane = 3, Block = 1100, A = 58, B = 40, MinWidth = 12, Canals = true },
			["Thwaite"] = new LayoutStyle { Name = "terraces on the contours", Fill = FillMode.Contour, Lane = 3, Block = 1000, A = 24, B = 72, MinWidth = 12 },
			["Carrowmoor"] = new LayoutStyle { Name = "contour lanes and switchbacks", Fill = FillMode.Contour, Lane = 3, Block = 1000, A = 32, B = 48, MinWidth = 12 },
			["Appleforth"] = new LayoutStyle { Name = "radial greens", Fill = FillMode.Radial, Lane = 3, Block = 1400, A = 44, B = 0, MinWidth = 13 },
			["Wintermarch"] = new LayoutStyle { Name = "sheltered spine", Fill = FillMode.Fishbone, Lane = 4, Block = 750, A = 26, B = 0, MinWidth = 11 },
		};

		public const int DistrictMain = 0, DistrictCore = 1, DistrictRing = 2, DistrictGlass = 3;

		public static double WidthOf(PathKind kind, LayoutStyle style) => kind switch
		{
			PathKind.Walkway => style.Lane,
			PathKind.EdgeLane => style.Lane,
			PathKind.Cycle => 5,
			PathKind.Road => 7,
			PathKind.Track => 4,
			PathKind.Canal => 12,
			PathKind.Rail => 14,
			_ => 0,
		};

		public static void Build(PlanContext ctx)
		{
			ctx.Layouts.Clear();
			List<PlanLayout> layouts = new List<PlanLayout>();
			foreach (PlanSettlement s in ctx.Plan.settlements)
			{
				LayoutWork w = Lay(ctx, s);
				ctx.Layouts.Add(w);
				layouts.Add(w.Layout);
			}

			ctx.Plan.layouts = layouts.ToArray();
			ctx.Plan.pathKindNames = WorldPlan.Names<PathKind>();
			ctx.Plan.blockClassNames = WorldPlan.Names<BlockClass>();

			double[] km = new double[Enum.GetValues(typeof(PathKind)).Length];
			int bridges = 0, steps = 0, dead = 0;
			foreach (LayoutWork w in ctx.Layouts)
			{
				dead += w.DeadEnds;
				foreach (PlanPath p in w.Paths)
				{
					km[p.kind] += Length(p) / 1000;
					bridges += (p.flags & 1) != 0 ? 1 : 0;
					steps += (p.flags & 2) != 0 ? 1 : 0;
				}
			}

			List<string> parts = new List<string>();
			for (int k = 0; k < km.Length; k++)
			{
				parts.Add($"{(PathKind)k} {km[k]:0.0}");
			}

			ctx.Log.Add($"Settlement paths (km): {string.Join(", ", parts)}; {bridges} bridges, {steps} stepped, {dead} dead ends left");
		}

		public static double Length(PlanPath p)
		{
			double l = 0;
			for (int i = 2; i + 1 < p.pts.Length; i += 2)
			{
				l += new V2(p.pts[i] - p.pts[i - 2], p.pts[i + 1] - p.pts[i - 1]).Length;
			}

			return l;
		}

		private static LayoutWork Lay(PlanContext ctx, PlanSettlement s)
		{
			LayoutWork w = new LayoutWork
			{
				S = s,
				F = new LocalFrame(new Vec3(s.x, s.y, s.z), ctx.Ground.Radius),
				Province = ctx.Plan.provinces[s.province].name,
			};
			w.Style = Styles.TryGetValue(w.Province, out LayoutStyle style) ? style : Styles["Appleforth"];
			w.Ground = new LayoutGround(ctx, w.F);
			foreach (int c in s.cells)
			{
				w.Own.Add(c);
			}

			Cells(ctx, w);
			Rivers(ctx, w);
			double area = 0;
			foreach (Piece p in w.Pieces)
			{
				area += p.Area;
			}

			w.Radius = Math.Sqrt(area / Math.PI);

			Reserve(ctx, w);
			Rails(ctx, w);
			RiverCuts(ctx, w);
			Pad(w);
			Orient(w);

			bool polar = w.Style.Fill == FillMode.Fishbone;
			if (s.Kind == SettlementKind.City && !polar)
			{
				City(w);
			}
			else if (polar)
			{
				Sheltered(w);
			}
			else
			{
				TownOrVillage(w);
			}

			Refine(w);
			Paths(w);
			Tracks(ctx, w);
			WetAndSteep(w);
			w.Layout = new PlanLayout
			{
				settlement = s.id,
				style = w.Style.Name + (s.Kind == SettlementKind.City && !polar ? ", organic core in a regular ring" : ""),
				cx = R1(w.Centre.X),
				cy = R1(w.Centre.Y),
				paths = w.Paths.ToArray(),
			};
			return w;
		}

		public static float R1(double v) => (float)Math.Round(v, 1);

		private static uint Hash(LayoutWork w, int a, int b = 0) => PlanRandom.Hash(w.S.id * 7919 + 13, a, b);

		private static double Unit(LayoutWork w, int a, int b = 0) => (Hash(w, a, b) & 0xFFFFFF) / 16777216.0;

		private static CutLine NewLine(LayoutWork w, V2 p, V2 d, PathKind kind, double width = -1)
		{
			CutLine l = new CutLine
			{
				Id = w.Lines.Count,
				P = p,
				D = d.Normalised,
				Kind = kind,
				Width = width >= 0 ? width : WidthOf(kind, w.Style),
			};
			w.Lines.Add(l);
			return l;
		}

		/// The settlement's cells as convex pieces: each cell's Voronoi polygon, its borders with the settlement's
		/// other cells soft, its outer borders the edge lane
		private static void Cells(PlanContext ctx, LayoutWork w)
		{
			PlanCell[] cells = ctx.Cells;
			Dictionary<long, CutLine> railBorders = new Dictionary<long, CutLine>();
			foreach (int c in w.S.cells)
			{
				V2 site = w.F.ToLocal(cells[c].Direction);
				Piece p = Poly.Polygon(new[] { site + new V2(-500, -500), site + new V2(500, -500), site + new V2(500, 500), site + new V2(-500, 500) }, Poly.Soft);
				HashSet<int> near = new HashSet<int>();
				foreach (int n in cells[c].neighbours)
				{
					near.Add(n);
					foreach (int m in cells[n].neighbours)
					{
						near.Add(m);
					}
				}

				near.Remove(c);
				List<int> sorted = new List<int>(near);
				sorted.Sort();
				foreach (int n in sorted)
				{
					w.F.Bisector(cells[c].Direction, cells[n].Direction, out V2 point, out V2 dir);
					if (!Poly.Crosses(p.Pts, point, dir, 1e-6))
					{
						continue;
					}

					int label = Poly.Soft;
					long key = (long)Math.Min(c, n) * 65536 + Math.Max(c, n);
					if (!w.Own.Contains(n))
					{
						CutLine edge = NewLine(w, point, dir, PathKind.EdgeLane);
						edge.Outside = n;
						label = edge.Id;
					}
					else if (ctx.RailPairs.TryGetValue(key, out (int Rail, double Dev) pair))
					{
						// Two halves of a cell a railway split: their border is the line's corridor, as wide as the
						// corridor plus how far the line strays from the border
						if (!railBorders.TryGetValue(key, out CutLine rail))
						{
							rail = NewLine(w, point, dir, PathKind.Rail, 2 * (RailCorridorBuilder.Corridor + pair.Dev));
							railBorders[key] = rail;
						}

						label = rail.Id;
					}

					p = Poly.Clip(p, point, dir, label);
				}

				p.Cell = c;
				w.Pieces.Add(p);
				w.CellPolys[c] = new List<V2>(p.Pts);
			}

			// The rail borders as corridors, so the reserved sites keep off them
			foreach (CutLine rail in railBorders.Values)
			{
				foreach (Piece p in w.Pieces)
				{
					for (int i = 0; i < p.Pts.Count; i++)
					{
						if (p.Edges[i] == rail.Id)
						{
							w.Corridors.Add((p.Pts[i], p.Pts[(i + 1) % p.Pts.Count], rail.Width / 2));
						}
					}
				}
			}
		}

		/// Whether a railway split a cell (its border with its other half is the line's corridor)
		private static bool SplitBy(PlanContext ctx, int cell, int rail)
		{
			foreach (KeyValuePair<long, (int Rail, double Dev)> kv in ctx.RailPairs)
			{
				if (kv.Value.Rail == rail && (kv.Key / 65536 == cell || kv.Key % 65536 == cell))
				{
					return true;
				}
			}

			return false;
		}

		/// Rivers within reach, as local segments with their half widths
		private static void Rivers(PlanContext ctx, LayoutWork w)
		{
			double reach = 700;
			foreach (PlanRiver r in ctx.Plan.rivers)
			{
				double half = 2 + Math.Min(10, r.flow * 3);
				V2 last = default;
				bool has = false;
				for (int i = 0; i + 2 < r.points.Length; i += 3)
				{
					Vec3 d = new Vec3(r.points[i], r.points[i + 1], r.points[i + 2]);
					bool close = d.Dot(w.F.O) > Math.Cos(reach / w.F.R);
					V2 p = w.F.ToLocal(d);
					if (has && close)
					{
						w.Ground.River.Add((last, p, half));
					}

					last = p;
					has = close;
				}
			}
		}

		/// Cuts every unlocked piece a line crosses (optionally only those a filter accepts), refusing a cut that
		/// would leave a sliver when asked to check
		private static void Apply(LayoutWork w, CutLine line, Func<Piece, bool> filter, bool check, double minArea = 0)
		{
			List<Piece> next = new List<Piece>(w.Pieces.Count + 4);
			foreach (Piece p in w.Pieces)
			{
				if (p.Locked || filter != null && !filter(p) || !Poly.Crosses(p.Pts, line.P, line.D, 0.5))
				{
					next.Add(p);
					continue;
				}

				Poly.Split(p, line.P, line.D, line.Id, out Piece a, out Piece b);
				if (a == null || b == null || check && (Sliver(w, a, minArea) || Sliver(w, b, minArea)))
				{
					next.Add(p);
					continue;
				}

				next.Add(a);
				next.Add(b);
			}

			w.Pieces = next;
		}

		private static bool Sliver(LayoutWork w, Piece p, double minArea) => w.Loose
			? p.Area < 60 || Poly.MinWidth(p.Pts) < 6
			: p.Area < Math.Max(minArea, w.Style.Block * 0.22) || Poly.MinWidth(p.Pts) < w.Style.MinWidth;

		/// Cuts one piece, and carries the cut on across soft edges into the pieces beyond, so a lane doesn't stop at a
		/// cell border. False (nothing changed) if the cut would leave a sliver in the first piece
		private static bool SplitCarry(LayoutWork w, Piece p, CutLine line, double minArea)
		{
			int at = w.Pieces.IndexOf(p);
			if (at < 0)
			{
				return false;
			}

			Poly.Split(p, line.P, line.D, line.Id, out Piece a, out Piece b);
			if (a == null || b == null || Sliver(w, a, minArea) || Sliver(w, b, minArea))
			{
				return false;
			}

			w.Pieces[at] = a;
			w.Pieces.Add(b);
			Carry(w, p, line, 0);
			return true;
		}

		private static void Carry(LayoutWork w, Piece from, CutLine line, int depth)
		{
			if (depth > 4)
			{
				return;
			}

			int n = from.Pts.Count;
			for (int i = 0; i < n; i++)
			{
				if (from.Edges[i] != Poly.Soft)
				{
					continue;
				}

				V2 a = from.Pts[i], b = from.Pts[(i + 1) % n];
				double sa = line.Side(a), sb = line.Side(b);
				if (sa * sb >= 0)
				{
					continue;
				}

				V2 x = V2.Lerp(a, b, sa / (sa - sb));
				for (int k = 0; k < w.Pieces.Count; k++)
				{
					Piece q = w.Pieces[k];
					if (q.Locked || !Poly.Crosses(q.Pts, line.P, line.D, 0.5) || !OnSoftEdge(q, x))
					{
						continue;
					}

					Poly.Split(q, line.P, line.D, line.Id, out Piece qa, out Piece qb);
					if (qa == null || qb == null)
					{
						continue;
					}

					w.Pieces[k] = qa;
					w.Pieces.Add(qb);
					Carry(w, q, line, depth + 1);
					break;
				}
			}
		}

		private static bool OnSoftEdge(Piece q, V2 x)
		{
			for (int i = 0; i < q.Pts.Count; i++)
			{
				if (q.Edges[i] == Poly.Soft && Poly.PointSegment(x, q.Pts[i], q.Pts[(i + 1) % q.Pts.Count]) < 0.05)
				{
					return true;
				}
			}

			return false;
		}

		/// Carves a convex site out of the pieces it overlaps: inside it a locked piece, its edges paths of a kind,
		/// the leftovers outside split along its edges' extensions (soft)
		private static void Carve(LayoutWork w, IList<V2> shape, PathKind kind, BlockClass cls, int district)
		{
			Piece k = Poly.Polygon(shape, 0);
			int n = k.Pts.Count;
			CutLine[] edges = new CutLine[n];
			for (int i = 0; i < n; i++)
			{
				edges[i] = NewLine(w, k.Pts[i], k.Pts[(i + 1) % n] - k.Pts[i], kind);
			}

			List<Piece> next = new List<Piece>();
			foreach (Piece p in w.Pieces)
			{
				if (p.Locked || !Overlaps(p.Pts, k.Pts))
				{
					next.Add(p);
					continue;
				}

				Piece inside = p;
				for (int i = 0; i < n && inside != null; i++)
				{
					Piece outside = Poly.Clip(inside, edges[i].P, -edges[i].D, edges[i].Id);
					if (outside != null)
					{
						for (int e = 0; e < outside.Edges.Count; e++)
						{
							for (int j = 0; j < i; j++)
							{
								if (outside.Edges[e] == edges[j].Id)
								{
									outside.Edges[e] = Poly.Soft;
								}
							}
						}

						next.Add(outside);
					}

					inside = Poly.Clip(inside, edges[i].P, edges[i].D, edges[i].Id);
				}

				if (inside != null)
				{
					inside.Locked = true;
					inside.Reserved = cls;
					inside.District = district;
					next.Add(inside);
				}
			}

			// Only the site's own edges are paths: where a piece's edge runs on along an edge's line beyond the site,
			// that part is soft
			foreach (Piece p in next)
			{
				for (int i = 0; i < n; i++)
				{
					Trim(p, edges[i], (k.Pts[(i + 1) % n] - k.Pts[i]).Length);
				}
			}

			w.Pieces = next;
		}

		/// Keeps a line's label on a piece's edges only between 0 and a length along the line, splitting edges there
		private static void Trim(Piece p, CutLine line, double length)
		{
			for (int i = 0; i < p.Pts.Count; i++)
			{
				if (p.Edges[i] != line.Id)
				{
					continue;
				}

				V2 a = p.Pts[i], b = p.Pts[(i + 1) % p.Pts.Count];
				double ta = line.T(a), tb = line.T(b);
				foreach (double cut in new[] { 0.0, length })
				{
					if ((ta - cut) * (tb - cut) < 0 && Math.Abs(ta - cut) > 0.01 && Math.Abs(tb - cut) > 0.01)
					{
						p.Pts.Insert(i + 1, line.At(cut));
						p.Edges.Insert(i + 1, line.Id);
						b = p.Pts[i + 1];
						tb = cut;
					}
				}
			}

			for (int i = 0; i < p.Pts.Count; i++)
			{
				if (p.Edges[i] != line.Id)
				{
					continue;
				}

				double mid = line.T(V2.Lerp(p.Pts[i], p.Pts[(i + 1) % p.Pts.Count], 0.5));
				if (mid < -0.01 || mid > length + 0.01)
				{
					p.Edges[i] = Poly.Soft;
				}
			}
		}

		private static bool Overlaps(List<V2> a, List<V2> b)
		{
			Poly.Extent(a, new V2(1, 0), out double ax0, out double ax1);
			Poly.Extent(a, new V2(0, 1), out double ay0, out double ay1);
			Poly.Extent(b, new V2(1, 0), out double bx0, out double bx1);
			Poly.Extent(b, new V2(0, 1), out double by0, out double by1);
			return ax0 < bx1 && bx0 < ax1 && ay0 < by1 && by0 < ay1;
		}

		private static List<V2> Rect(V2 centre, V2 along, double length, double depth)
		{
			V2 a = along.Normalised * (length / 2), n = along.Normalised.Left * (depth / 2);
			return new List<V2> { centre - a - n, centre + a - n, centre + a + n, centre - a + n };
		}

		private static List<V2> Octagon(V2 centre, double radius, double turn)
		{
			List<V2> pts = new List<V2>();
			for (int k = 0; k < 8; k++)
			{
				pts.Add(centre + V2.Angle(turn + k * Math.PI / 4) * radius);
			}

			return pts;
		}

		private static bool Inside(LayoutWork w, V2 p)
		{
			foreach (List<V2> poly in w.CellPolys.Values)
			{
				if (Poly.Contains(poly, p))
				{
					return true;
				}
			}

			return false;
		}

		/// The elevator's foot and the station: carved before anything else, so the railway runs into the station
		private static void Reserve(PlanContext ctx, LayoutWork w)
		{
			if (w.S.elevator)
			{
				w.ElevatorAt = w.F.ToLocal(ctx.Ground.Elevator);
				w.HasElevator = true;
				// The real base: a drum 84 m in radius with the landing pad across its west rim (95 m out), and the ramp
				// running east from it to the ground (130 to 220 m out)
				Carve(w, Octagon(w.ElevatorAt, 100, Math.PI / 8), PathKind.Cycle, BlockClass.Hero, DistrictMain);
				Carve(w, Rect(w.ElevatorAt + new V2(160, 0), new V2(1, 0), 120, 24), PathKind.Walkway, BlockClass.Hero, DistrictMain);
			}

			if (w.S.station < 0 || !w.Own.Contains(w.S.station))
			{
				return;
			}

			bool halt = w.S.Kind == SettlementKind.Village || w.S.Kind == SettlementKind.ResearchStation;
			double depth = halt ? 15 : 24;
			// Beside the station's straight on its line, along it (Majeric, 2026-10-24: a platform plot stood across the
			// track, others 20 m off it): the straight's centre is where the lines through the station's cell come nearest
			// the cell's site as the railway planned it (the split since may have moved the site), or for Central Station
			// nearest the elevator, its straight running square to it. The plot stands on the town's side, Central
			// Station's between the line and the elevator.
			Vec3 key = w.S.elevator ? ctx.Ground.Elevator
				: ctx.RouteSites != null && ctx.RouteSites.TryGetValue(w.S.station, out Vec3 planned) ? planned : ctx.Cells[w.S.station].Direction;
			V2 site = w.F.ToLocal(key);
			bool onRoute = Array.Exists(ctx.Plan.rails, r => Array.IndexOf(r.cells, w.S.station) >= 0);
			double nearest = double.MaxValue;
			V2 at = site, through = new V2(1, 0), foot = site;
			foreach (PlanRail r in ctx.Plan.rails)
			{
				if (onRoute && Array.IndexOf(r.cells, w.S.station) < 0)
				{
					continue;
				}

				Vec3[] p = RailCorridorBuilder.PointsOf(r);
				for (int i = 0; i + 1 < p.Length; i++)
				{
					if (ctx.Metres(p[i], key) > 400)
					{
						continue;
					}

					V2 a = w.F.ToLocal(p[i]), b = w.F.ToLocal(p[i + 1]);
					V2 ab = b - a;
					double t = Math.Max(0, Math.Min(1, (site - a).Dot(ab) / Math.Max(1e-9, ab.Dot(ab))));
					V2 q = a + ab * t;
					double d = (q - site).Length;
					if (d < nearest)
					{
						nearest = d;
						foot = q;
						through = ab.Normalised;
					}
				}
			}

			if (nearest < 200)
			{
				V2 home = w.HasElevator ? w.ElevatorAt : new V2(0, 0);
				V2 side = through.Left;
				if (side.Dot(home - foot) < 0)
				{
					side = -side;
				}

				at = foot + side * (depth / 2 + RailCorridorBuilder.Corridor + 1);
			}

			w.StationLine = foot;
			w.StationAt = at;
			w.HasStation = true;
			Carve(w, halt ? Rect(at, through, 34, 15) : Rect(at, through, 62, 24), halt ? PathKind.Walkway : PathKind.Road, BlockClass.Station,
				DistrictMain);
		}

		/// The railway through the settlement's cells where it hasn't split them (a cell it ends in, or crosses at a
		/// corner): in each, a straight corridor from where the curve comes in to where it goes out, as wide as the
		/// corridor plus how far the curve strays from it; in the station's cell, from the station out along each way
		/// the line leaves
		private static void Rails(PlanContext ctx, LayoutWork w)
		{
			List<(int Cell, V2 A, V2 B)> done = new List<(int, V2, V2)>();
			Vec3 centre = new Vec3(w.S.x, w.S.y, w.S.z);
			foreach (PlanRail r in ctx.Plan.rails)
			{
				Vec3[] p = RailCorridorBuilder.PointsOf(r);
				V2[] q = new V2[p.Length];
				bool close = false;
				for (int i = 0; i < p.Length; i++)
				{
					q[i] = w.F.ToLocal(p[i]);
					close |= ctx.Metres(p[i], centre) < 1200;
				}

				if (!close)
				{
					continue;
				}

				foreach (int c in w.S.cells)
				{
					if (SplitBy(ctx, c, r.id))
					{
						continue;
					}

					List<V2> poly = w.CellPolys[c];
					int first = -1, last = -1;
					for (int i = 0; i < q.Length; i++)
					{
						if (ctx.Metres(p[i], centre) < 1200 && Poly.Contains(poly, q[i]))
						{
							first = first < 0 ? i : first;
							last = i;
						}
					}

					if (first < 0 || last - first < 1)
					{
						continue;
					}

					bool startsIn = first == 0, endsIn = last == q.Length - 1;
					V2 entry = startsIn ? q[first] : Cross(poly, q[first - 1], q[first]);
					V2 exit = endsIn ? q[last] : Cross(poly, q[last + 1], q[last]);
					double half = RailCorridorBuilder.Corridor + Stray(q, first, last, entry, exit);
					bool station = w.HasStation && c == w.S.station;
					if (station || startsIn || endsIn)
					{
						V2 from = station ? w.StationLine : startsIn ? q[first] : q[last];
						if (!startsIn)
						{
							Ray(w, c, from, entry, half, done);
						}

						if (!endsIn)
						{
							Ray(w, c, from, exit, half, done);
						}

						continue;
					}

					if (Seen(done, c, entry, exit))
					{
						continue;
					}

					done.Add((c, entry, exit));
					w.Corridors.Add((entry, exit, half));
					CutLine line = NewLine(w, entry, exit - entry, PathKind.Rail, half * 2);
					Apply(w, line, piece => piece.Cell == c, false);
				}
			}
		}

		/// How far a run of the curve strays from the straight line between two points (m)
		private static double Stray(V2[] q, int first, int last, V2 a, V2 b)
		{
			double most = 0;
			for (int i = first; i <= last; i++)
			{
				most = Math.Max(most, Poly.PointSegment(q[i], a, b));
			}

			return most;
		}

		private static bool Seen(List<(int Cell, V2 A, V2 B)> done, int c, V2 a, V2 b)
		{
			foreach ((int cell, V2 x, V2 y) in done)
			{
				if (cell == c && ((x - a).Length < 12 && (y - b).Length < 12 || (x - b).Length < 12 && (y - a).Length < 12))
				{
					return true;
				}
			}

			return false;
		}

		private static void Ray(LayoutWork w, int c, V2 from, V2 to, double half, List<(int Cell, V2 A, V2 B)> done)
		{
			if ((to - from).Length < 5 || Seen(done, c, from, to))
			{
				return;
			}

			done.Add((c, from, to));
			w.Corridors.Add((from, to, half));
			V2 d = (to - from).Normalised;
			CutLine line = NewLine(w, from, d, PathKind.Rail, half * 2);
			Apply(w, line, p =>
			{
				if (p.Cell != c || !Poly.Chord(p.Pts, from, d, out double lo, out double hi))
				{
					return false;
				}

				return (lo + hi) / 2 > 0;
			}, false);
		}

		/// Where the segment from a point inside a convex polygon towards another leaves it
		private static bool Exit(List<V2> poly, V2 inside, V2 towards, out V2 at)
		{
			at = inside;
			V2 d = towards - inside;
			if (d.Length < 1e-6 || !Poly.Chord(poly, inside, d.Normalised, out double _, out double hi))
			{
				return false;
			}

			at = inside + d.Normalised * hi;
			return hi <= d.Length + 1e-6;
		}

		/// Each river crossing a cell becomes a corridor from where it comes in to where it leaves
		private static void RiverCuts(PlanContext ctx, LayoutWork w)
		{
			if (w.Ground.River.Count == 0)
			{
				return;
			}

			foreach (int c in w.S.cells)
			{
				List<V2> poly = w.CellPolys[c];
				// Group consecutive river segments into runs (one per river), and find each run's way in and out
				V2? entry = null;
				double half = 0;
				for (int k = 0; k < w.Ground.River.Count; k++)
				{
					(V2 a, V2 b, double h) = w.Ground.River[k];
					bool ina = Poly.Contains(poly, a), inb = Poly.Contains(poly, b);
					if (!ina && inb)
					{
						entry = Cross(poly, a, b);
						half = h;
					}
					else if (ina && !inb && entry.HasValue)
					{
						V2 exit = Cross(poly, b, a);
						if ((exit - entry.Value).Length > 20)
						{
							CutLine line = NewLine(w, entry.Value, exit - entry.Value, PathKind.River, half * 2 + 5);
							w.Corridors.Add((entry.Value, exit, half + 2.5));
							Apply(w, line, p => p.Cell == c, false);
						}

						entry = null;
					}
				}
			}
		}

		/// Where a segment from outside a convex polygon to inside it crosses its edge
		private static V2 Cross(List<V2> poly, V2 outside, V2 inside)
		{
			Exit(poly, inside, outside, out V2 at);
			return at;
		}

		private static void Pad(LayoutWork w)
		{
			V2 pad = w.F.ToLocal(new Vec3(w.S.padX, w.S.padY, w.S.padZ));
			// Off the railway and river corridors: pushed square away from the nearest until clear
			for (int attempt = 0; attempt < 4; attempt++)
			{
				double gap = double.MaxValue;
				(V2 A, V2 B, double Half) near = default;
				foreach ((V2 a, V2 b, double half) in w.Corridors)
				{
					double g = Poly.PointSegment(pad, a, b) - half;
					if (g < gap)
					{
						gap = g;
						near = (a, b, half);
					}
				}

				if (gap > 24)
				{
					break;
				}

				V2 side = (near.B - near.A).Normalised.Left;
				if (side.Dot(pad - near.A) < 0)
				{
					side = -side;
				}

				pad = pad + side * (25 - gap);
			}

			w.PadAt = pad;
			if (!Inside(w, pad) || w.Ground.Wet(pad))
			{
				return;
			}

			foreach (Piece p in w.Pieces)
			{
				if (p.Locked && Poly.Contains(p.Pts, pad))
				{
					return;
				}
			}

			w.HasPad = true;
			Carve(w, Rect(pad, new V2(1, 0), 30, 30), PathKind.Walkway, BlockClass.Pad, DistrictMain);
		}

		/// The plaza's centre, the high street's axis (towards the station, else the pad), the contour direction and
		/// the way to the water
		private static void Orient(LayoutWork w)
		{
			List<V2> grid = new List<V2>();
			for (double x = -w.Radius * 1.6; x <= w.Radius * 1.6; x += 10)
			{
				for (double y = -w.Radius * 1.6; y <= w.Radius * 1.6; y += 10)
				{
					V2 p = new V2(x, y);
					if (Inside(w, p))
					{
						grid.Add(p);
					}
				}
			}

			// Slope: a plane fitted to the heights
			double sx = 0, sy = 0, sxx = 0, syy = 0, sxy = 0, sh = 0, shx = 0, shy = 0;
			double top = double.MinValue;
			V2 high = new V2(0, 0);
			foreach (V2 p in grid)
			{
				double h = w.Ground.Height(p);
				sx += p.X;
				sy += p.Y;
				sxx += p.X * p.X;
				syy += p.Y * p.Y;
				sxy += p.X * p.Y;
				sh += h;
				shx += h * p.X;
				shy += h * p.Y;
				if (h > top && p.Length < w.Radius * 0.75)
				{
					top = h;
					high = p;
				}
			}

			double n = Math.Max(1, grid.Count);
			double cxx = sxx / n - sx * sx / (n * n), cyy = syy / n - sy * sy / (n * n), cxy = sxy / n - sx * sy / (n * n);
			double chx = shx / n - sh * sx / (n * n), chy = shy / n - sh * sy / (n * n);
			double det = cxx * cyy - cxy * cxy;
			V2 grad = det > 1e-9 ? new V2((chx * cyy - chy * cxy) / det, (chy * cxx - chx * cxy) / det) : new V2(0, 0);

			// The water: the nearest wet ground within reach
			double best = double.MaxValue;
			for (int k = 0; k < 48; k++)
			{
				V2 d = V2.Angle(k * Math.PI / 24);
				for (double r = 20; r < 420; r += 15)
				{
					if (w.Ground.Wet(d * r))
					{
						if (r < best)
						{
							best = r;
							w.Seaward = d;
							w.HasSeaward = true;
						}

						break;
					}
				}
			}

			V2 c = new V2(0, 0);
			if (w.Province == "Carrowmoor" || w.Province == "Thwaite" && w.S.Kind != SettlementKind.Village)
			{
				c = high * 0.7;
			}
			else if (w.Province == "Saltmere" && w.HasSeaward)
			{
				c = w.Seaward * Math.Min(best * 0.4, w.Radius * 0.4);
			}

			c = Clear(w, c);
			w.Centre = c;

			V2 target = w.HasStation ? w.StationAt : w.PadAt;
			w.Axis = (target - c).Length > 15 ? (target - c).Normalised : V2.Angle(Unit(w, 3) * Math.PI);
			w.Contour = grad.Length > 0.03 ? grad.Normalised.Left : w.Axis.Left;
		}

		/// Moves a point off reserved sites and out of the water, to the middle of the largest free piece if need be
		private static V2 Clear(LayoutWork w, V2 c)
		{
			bool blocked = !Inside(w, c) || w.Ground.Wet(c) || w.Ground.RiverGap(c) < 25;
			foreach (Piece p in w.Pieces)
			{
				if (p.Locked && (Poly.Contains(p.Pts, c) || Distance(p.Pts, c) < 30))
				{
					blocked = true;
				}
			}

			if (!blocked)
			{
				return c;
			}

			Piece best = null;
			double score = double.MinValue;
			foreach (Piece p in w.Pieces)
			{
				if (p.Locked)
				{
					continue;
				}

				V2 m = p.Centroid;
				double s = p.Area - (m - c).Length * 40 - (w.Ground.Wet(m) ? 1e9 : 0);
				if (s > score)
				{
					score = s;
					best = p;
				}
			}

			return best != null ? best.Centroid : c;
		}

		private static double Distance(List<V2> poly, V2 p)
		{
			double d = double.MaxValue;
			for (int i = 0; i < poly.Count; i++)
			{
				d = Math.Min(d, Poly.PointSegment(p, poly[i], poly[(i + 1) % poly.Count]));
			}

			return d;
		}

		/// A city: an old core inside a ring road, spokes out from the ring, the province's plan in the wedges
		private static void City(LayoutWork w)
		{
			double rc = w.Radius * 0.45;
			double a0 = w.Axis.Heading;
			int spokes = 8;
			double[] angles = new double[spokes];
			for (int k = 0; k < spokes; k++)
			{
				angles[k] = a0 + k * 2 * Math.PI / spokes + (k == 0 ? 0 : (Unit(w, 10, k) - 0.5) * 0.25);
			}

			int padSpoke = Nearest(angles, (w.PadAt - w.Centre).Heading);
			Radial(w, angles, rc, 0.12, PathKind.Road, k => k == 0 || k == padSpoke ? PathKind.Road : PathKind.Cycle, DistrictCore, DistrictRing, true);
			Plaza(w, 20, DistrictCore);

			Fill(w, DistrictRing, w.Style.Fill == FillMode.Organic ? FillMode.Grid : w.Style.Fill, rc);
		}

		private static int Nearest(double[] angles, double a)
		{
			int best = 0;
			double gap = double.MaxValue;
			for (int k = 0; k < angles.Length; k++)
			{
				double d = Math.Abs(Math.IEEERemainder(angles[k] - a, 2 * Math.PI));
				if (d < gap)
				{
					gap = d;
					best = k;
				}
			}

			return best;
		}

		/// Spokes out from a core polygon: pieces inside the core go to one district (or become a locked plaza),
		/// pieces in the wedges between spokes to another, each remembering its wedge
		private static void Radial(LayoutWork w, double[] angles, double radius, double wobble, PathKind ring, Func<int, PathKind> spoke,
			int coreDistrict, int ringDistrict, bool tram)
		{
			int n = angles.Length;
			w.WedgeAngles = angles;
			V2 c = w.Centre;
			V2[] core = new V2[n];
			for (int k = 0; k < n; k++)
			{
				core[k] = c + V2.Angle(angles[k]) * (radius * (1 + (Unit(w, 20, k) - 0.5) * 2 * wobble));
			}

			CutLine[] rings = new CutLine[n];
			CutLine[] rays = new CutLine[n];
			for (int k = 0; k < n; k++)
			{
				rings[k] = NewLine(w, core[k], core[(k + 1) % n] - core[k], ring);
				rings[k].Tram = tram;
				rays[k] = NewLine(w, c, V2.Angle(angles[k]), spoke(k));
				rays[k].Tram = tram && spoke(k) == PathKind.Road;
			}

			List<Piece> next = new List<Piece>();
			foreach (Piece p in w.Pieces)
			{
				if (p.Locked)
				{
					next.Add(p);
					continue;
				}

				Piece inner = p;
				for (int k = 0; k < n && inner != null; k++)
				{
					inner = Poly.Clip(inner, rings[k].P, rings[k].D, rings[k].Id);
				}

				if (inner != null)
				{
					inner.District = coreDistrict;
					next.Add(inner);
				}

				for (int k = 0; k < n; k++)
				{
					Piece wedge = Poly.Clip(p, rings[k].P, -rings[k].D, rings[k].Id);
					if (wedge != null)
					{
						wedge = Poly.Clip(wedge, c, rays[k].D, rays[k].Id);
					}

					if (wedge != null)
					{
						wedge = Poly.Clip(wedge, c, -rays[(k + 1) % n].D, rays[(k + 1) % n].Id);
					}

					if (wedge != null)
					{
						wedge.District = ringDistrict;
						wedge.Wedge = k;
						next.Add(wedge);
					}
				}
			}

			w.Pieces = next;
		}

		private static void Plaza(LayoutWork w, double radius, int district)
		{
			Carve(w, Octagon(w.Centre, radius, Unit(w, 30) * Math.PI / 4), PathKind.Walkway, BlockClass.Plaza, district);
		}

		/// A town or village: a plaza (a green) and a high street through it to the station or pad, then the
		/// province's plan
		private static void TownOrVillage(LayoutWork w)
		{
			bool town = w.S.Kind == SettlementKind.Town;
			if (w.Style.Fill == FillMode.Radial)
			{
				int spokes = town ? 6 : 4;
				double[] angles = new double[spokes];
				for (int k = 0; k < spokes; k++)
				{
					angles[k] = w.Axis.Heading + k * 2 * Math.PI / spokes + (k == 0 ? 0 : (Unit(w, 11, k) - 0.5) * 0.3);
				}

				Radial(w, angles, town ? 24 : 18, 0, PathKind.Walkway, k => k == 0 ? PathKind.Road : PathKind.Walkway, DistrictMain, DistrictMain, false);
				foreach (Piece p in w.Pieces)
				{
					if (p.Wedge < 0 && !p.Locked && Poly.Contains(p.Pts, w.Centre, 1))
					{
						p.Locked = true;
						p.Reserved = BlockClass.Plaza;
					}
				}

				foreach (Piece p in w.Pieces)
				{
					if (p.Wedge < 0 && !p.Locked && (p.Centroid - w.Centre).Length < 30)
					{
						p.Locked = true;
						p.Reserved = BlockClass.Plaza;
					}
				}

				Fill(w, DistrictMain, FillMode.Radial, town ? 24 : 18);
				return;
			}

			Plaza(w, town ? 18 : 13, DistrictMain);
			CutLine high = NewLine(w, w.Centre, w.Axis, PathKind.Road, town ? 7 : 5.5);
			high.Tram = town;
			if (town)
			{
				Apply(w, high, null, true);
			}
			else
			{
				V2 c = w.Centre, d = w.Axis;
				Apply(w, high, p => Poly.Chord(p.Pts, c, d, out double lo, out double hi) && (lo + hi) / 2 > 0, true);
			}

			Fill(w, DistrictMain, w.Style.Fill, 0);
		}

		/// Wintermarch: a compact cluster inside a sheltered edge, a covered spine with ribs, glasshouses outside
		private static void Sheltered(LayoutWork w)
		{
			double r = w.Radius * (w.S.Kind == SettlementKind.City ? 0.62 : 0.68);
			List<V2> edge = Octagon(w.Centre, r, w.Axis.Heading + Math.PI / 8);
			Carve(w, edge, PathKind.Walkway, BlockClass.Dwelling, DistrictMain);
			Piece shape = Poly.Polygon(edge, 0);
			foreach (Piece p in w.Pieces)
			{
				if (p.Locked && p.Reserved == BlockClass.Dwelling)
				{
					p.Locked = false;
				}
				else if (!p.Locked && !Poly.Contains(shape.Pts, p.Centroid))
				{
					p.District = DistrictGlass;
				}
			}

			Plaza(w, 12, DistrictMain);
			CutLine spine = NewLine(w, w.Centre, w.Axis, PathKind.Walkway, 5);
			spine.Tram = w.S.Kind == SettlementKind.City;
			Apply(w, spine, p => p.District == DistrictMain, true);
			Fill(w, DistrictMain, FillMode.Fishbone, 0);
		}

		/// The province's plan over one district's pieces
		private static void Fill(LayoutWork w, int district, FillMode mode, double inner)
		{
			LayoutStyle st = w.Style;
			V2 c = w.Centre;
			double reach = w.Radius * 1.9;
			Func<Piece, bool> mine = p => p.District == district;
			switch (mode)
			{
				case FillMode.Grid:
				{
					V2 a = w.Axis, n = w.Axis.Left;
					for (int j = -12; j <= 12; j++)
					{
						if (j != 0 && Math.Abs(j * st.B) < reach)
						{
							Apply(w, NewLine(w, c + n * (j * st.B), a, Math.Abs(j) % 3 == 0 ? PathKind.Cycle : PathKind.Walkway), mine, true);
						}
					}

					for (int i = -12; i <= 12; i++)
					{
						double off = (i + 0.5) * st.A;
						if (Math.Abs(off) < reach)
						{
							Apply(w, NewLine(w, c + a * off, n, PathKind.Walkway), mine, true);
						}
					}

					break;
				}
				case FillMode.Contour:
				{
					V2 t = w.Contour, n = w.Contour.Left;
					double phase = (Unit(w, 40) - 0.5) * st.A * 0.5;
					for (int k = -14; k <= 14; k++)
					{
						double off = (k + 0.5) * st.A + phase;
						if (Math.Abs(off) < reach)
						{
							w.Loose = true;
							Apply(w, NewLine(w, c + n * off, t, PathKind.Walkway), mine, true);
							w.Loose = false;
						}
					}

					// Staggered cross lanes: each terrace cut at its own places, so the lanes zig-zag up the hill
					for (int pass = 0; pass < 6; pass++)
					{
						List<Piece> snapshot = new List<Piece>(w.Pieces);
						foreach (Piece p in snapshot)
						{
							if (p.Locked || !mine(p))
							{
								continue;
							}

							Poly.Extent(p.Pts, t, out double lo, out double hi);
							if (hi - lo < st.B * 1.3)
							{
								continue;
							}

							double at = lo + st.B * (0.55 + 0.45 * Unit(w, 41 + pass, (int)(p.Centroid.X * 7 + p.Centroid.Y * 13)));
							SplitCarry(w, p, NewLine(w, t * at, n, PathKind.Walkway), 0);
						}
					}

					break;
				}
				case FillMode.Canal:
				{
					V2 down = w.HasSeaward ? w.Seaward : w.Axis.Left;
					V2 along = down.Left;
					bool canals = st.Canals && w.S.Kind != SettlementKind.Village;
					for (int k = -10; k <= 10; k++)
					{
						double off = (k + 0.5) * st.A;
						if (Math.Abs(off) >= reach)
						{
							continue;
						}

						PathKind kind = canals && Math.Abs(k) % 2 == 1 ? PathKind.Canal : PathKind.Walkway;
						Apply(w, NewLine(w, c + down * off, along, kind), mine, true);
					}

					for (int j = -12; j <= 12; j++)
					{
						double off = (j + 0.5) * st.B;
						if (Math.Abs(off) < reach)
						{
							Apply(w, NewLine(w, c + along * off, down, PathKind.Walkway), mine, true);
						}
					}

					break;
				}
				case FillMode.Radial:
				{
					if (w.WedgeAngles == null)
					{
						break;
					}

					int n = w.WedgeAngles.Length;
					for (double r = inner + st.A; r < reach; r += st.A)
					{
						for (int k = 0; k < n; k++)
						{
							V2 p0 = c + V2.Angle(w.WedgeAngles[k]) * r;
							V2 p1 = c + V2.Angle(w.WedgeAngles[(k + 1) % n]) * r;
							int wedge = k;
							Apply(w, NewLine(w, p0, p1 - p0, PathKind.Walkway), p => mine(p) && p.Wedge == wedge, true);
						}
					}

					break;
				}
				case FillMode.Fishbone:
				{
					V2 a = w.Axis, n = w.Axis.Left;
					for (int i = -10; i <= 10; i++)
					{
						double off = (i + 0.5) * st.A;
						if (Math.Abs(off) < reach)
						{
							Apply(w, NewLine(w, c + a * off, n, PathKind.Walkway), mine, true);
						}
					}

					break;
				}
			}
		}

		/// Splits every piece still bigger than a block until none is: across its longest way, near the middle,
		/// the angle wandering more in an organic quarter. Wintermarch's glasshouse ground keeps big pieces
		private static void Refine(LayoutWork w)
		{
			for (int round = 0; round < 12; round++)
			{
				bool changed = false;
				List<Piece> snapshot = new List<Piece>(w.Pieces);
				foreach (Piece p in snapshot)
				{
					if (p.Locked || !w.Pieces.Contains(p))
					{
						continue;
					}

					bool organic = p.District == DistrictCore || w.Style.Fill == FillMode.Organic && p.District == DistrictMain;
					double target = w.Style.Block * (p.District == DistrictCore ? 0.7 : p.District == DistrictGlass ? 3.2 : 1);
					double area = p.Area;
					Longest(p.Pts, out V2 dir, out double length);
					if (area < target * 1.7 && length < Math.Sqrt(target) * 2.6)
					{
						continue;
					}

					V2 mid = p.Centroid;
					for (int attempt = 0; attempt < 4; attempt++)
					{
						double jitter = (Unit(w, 50 + attempt, (int)(mid.X * 31 + mid.Y * 17)) - 0.5) * (organic ? 0.7 : 0.12);
						double shift = (Unit(w, 60 + attempt, (int)(mid.X * 29 + mid.Y * 19)) - 0.5) * 0.25;
						Poly.Extent(p.Pts, dir, out double lo, out double hi);
						V2 at = dir * (lo + (hi - lo) * (0.5 + shift)) + dir.Left * dir.Left.Dot(mid);
						V2 cut = V2.Angle(dir.Left.Heading + jitter);
						if (SplitCarry(w, p, NewLine(w, at, cut, PathKind.Walkway), target * 0.25))
						{
							changed = true;
							break;
						}
					}
				}

				if (!changed)
				{
					break;
				}
			}
		}

		private static void Longest(List<V2> pts, out V2 dir, out double length)
		{
			dir = new V2(1, 0);
			length = 0;
			for (int k = 0; k < 12; k++)
			{
				V2 d = V2.Angle(k * Math.PI / 12);
				Poly.Extent(pts, d, out double lo, out double hi);
				if (hi - lo > length)
				{
					length = hi - lo;
					dir = d;
				}
			}
		}

		private static bool Walkable(PathKind k) => k != PathKind.Rail && k != PathKind.SkyTram;

		/// The paths: each line's pieces of edge merged into runs; runs that stop short of anything (dead ends) are
		/// trimmed back to their last junction, their edges made soft, until none is left
		private static void Paths(LayoutWork w)
		{
			for (int round = 0; round < 8; round++)
			{
				List<(CutLine Line, double T0, double T1)> runs = Runs(w);
				bool changed = false;
				foreach ((CutLine line, double t0, double t1) in runs)
				{
					if (line.Kind == PathKind.Rail || line.Kind == PathKind.River || line.Kind == PathKind.EdgeLane)
					{
						continue;
					}

					List<double> joins = Junctions(runs, line, t0, t1);
					bool deadStart = !Joined(runs, line, line.At(t0)), deadEnd = !Joined(runs, line, line.At(t1));
					if (!deadStart && !deadEnd)
					{
						continue;
					}

					double keep0 = t0, keep1 = t1;
					if (deadStart)
					{
						keep0 = double.MaxValue;
						foreach (double j in joins)
						{
							keep0 = Math.Min(keep0, j);
						}
					}

					if (deadEnd)
					{
						keep1 = double.MinValue;
						foreach (double j in joins)
						{
							keep1 = Math.Max(keep1, j);
						}
					}

					if (keep1 - keep0 < 1)
					{
						Soften(w, line, t0 - 0.5, t1 + 0.5);
					}
					else
					{
						if (deadStart)
						{
							Soften(w, line, t0 - 0.5, keep0 + 0.01);
						}

						if (deadEnd)
						{
							Soften(w, line, keep1 - 0.01, t1 + 0.5);
						}
					}

					changed = true;
				}

				if (!changed)
				{
					break;
				}
			}

			List<(CutLine Line, double T0, double T1)> final = Runs(w);
			foreach ((CutLine line, double t0, double t1) in final)
			{
				if (line.Kind != PathKind.Rail && line.Kind != PathKind.River && line.Kind != PathKind.EdgeLane &&
				    (!Joined(final, line, line.At(t0)) || !Joined(final, line, line.At(t1))))
				{
					w.DeadEnds++;
				}

				V2 a = line.At(t0), b = line.At(t1);
				w.Paths.Add(new PlanPath { kind = (int)line.Kind, width = (float)line.Width, pts = new[] { R1(a.X), R1(a.Y), R1(b.X), R1(b.Y) } });
				if (line.Tram)
				{
					w.Paths.Add(new PlanPath { kind = (int)PathKind.SkyTram, width = 3, flags = 4, pts = new[] { R1(a.X), R1(a.Y), R1(b.X), R1(b.Y) } });
				}
			}
		}

		private static List<(CutLine Line, double T0, double T1)> Runs(LayoutWork w)
		{
			Dictionary<int, List<(double, double)>> spans = new Dictionary<int, List<(double, double)>>();
			foreach (Piece p in w.Pieces)
			{
				for (int i = 0; i < p.Pts.Count; i++)
				{
					int id = p.Edges[i];
					if (id < 0)
					{
						continue;
					}

					CutLine l = w.Lines[id];
					double a = l.T(p.Pts[i]), b = l.T(p.Pts[(i + 1) % p.Pts.Count]);
					if (!spans.TryGetValue(id, out List<(double, double)> list))
					{
						list = new List<(double, double)>();
						spans[id] = list;
					}

					list.Add((Math.Min(a, b), Math.Max(a, b)));
				}
			}

			List<int> ids = new List<int>(spans.Keys);
			ids.Sort();
			List<(CutLine, double, double)> runs = new List<(CutLine, double, double)>();
			foreach (int id in ids)
			{
				List<(double A, double B)> list = spans[id];
				list.Sort((x, y) => x.A.CompareTo(y.A));
				double s = list[0].A, e = list[0].B;
				for (int k = 1; k < list.Count; k++)
				{
					if (list[k].A <= e + 0.3)
					{
						e = Math.Max(e, list[k].B);
					}
					else
					{
						runs.Add((w.Lines[id], s, e));
						s = list[k].A;
						e = list[k].B;
					}
				}

				runs.Add((w.Lines[id], s, e));
			}

			return runs;
		}

		/// Whether a run's end meets another walkable run (on it, or at its end)
		private static bool Joined(List<(CutLine Line, double T0, double T1)> runs, CutLine self, V2 x)
		{
			foreach ((CutLine line, double t0, double t1) in runs)
			{
				if (line == self || !Walkable(line.Kind))
				{
					continue;
				}

				if (Poly.PointSegment(x, line.At(t0), line.At(t1)) < 0.3)
				{
					return true;
				}
			}

			return false;
		}

		/// Where other walkable runs meet or cross a run, as distances along its line
		private static List<double> Junctions(List<(CutLine Line, double T0, double T1)> runs, CutLine self, double s0, double s1)
		{
			List<double> joins = new List<double>();
			V2 a = self.At(s0), b = self.At(s1);
			foreach ((CutLine line, double t0, double t1) in runs)
			{
				if (line == self || !Walkable(line.Kind))
				{
					continue;
				}

				V2 c = line.At(t0), d = line.At(t1);
				foreach (V2 end in new[] { c, d })
				{
					if (Poly.PointSegment(end, a, b) < 0.3)
					{
						joins.Add(self.T(end));
					}
				}

				double den = (b - a).Cross(d - c);
				if (Math.Abs(den) > 1e-9)
				{
					double u = (c - a).Cross(d - c) / den, v = (c - a).Cross(b - a) / den;
					if (u > 0 && u < 1 && v > 0 && v < 1)
					{
						joins.Add(self.T(a + (b - a) * u));
					}
				}
			}

			return joins;
		}

		/// Makes a line's edges soft between two distances along it, on both sides alike: edges are split there first,
		/// so a long edge on one side can't keep the path while the other side's short edges lose it
		private static void Soften(LayoutWork w, CutLine line, double t0, double t1)
		{
			foreach (Piece p in w.Pieces)
			{
				SplitAt(p, line, t0);
				SplitAt(p, line, t1);
				for (int i = 0; i < p.Pts.Count; i++)
				{
					if (p.Edges[i] != line.Id)
					{
						continue;
					}

					double a = line.T(p.Pts[i]), b = line.T(p.Pts[(i + 1) % p.Pts.Count]);
					if (Math.Min(a, b) >= t0 - 1e-6 && Math.Max(a, b) <= t1 + 1e-6)
					{
						p.Edges[i] = Poly.Soft;
					}
				}
			}
		}

		private static void SplitAt(Piece p, CutLine line, double t)
		{
			for (int i = 0; i < p.Pts.Count; i++)
			{
				if (p.Edges[i] != line.Id)
				{
					continue;
				}

				double ta = line.T(p.Pts[i]), tb = line.T(p.Pts[(i + 1) % p.Pts.Count]);
				if ((ta - t) * (tb - t) < 0 && Math.Abs(ta - t) > 0.01 && Math.Abs(tb - t) > 0.01)
				{
					p.Pts.Insert(i + 1, line.At(t));
					p.Edges.Insert(i + 1, line.Id);
					return;
				}
			}
		}

		/// Farm tracks out from the edge lane to the settlement's own fields, and a track towards the railway for a
		/// place without a station
		private static void Tracks(PlanContext ctx, LayoutWork w)
		{
			PlanCell[] cells = ctx.Cells;
			List<double> headings = new List<double>();
			List<(int Cell, CutLine Edge)> options = new List<(int, CutLine)>();
			foreach (CutLine l in w.Lines)
			{
				if (l.Kind != PathKind.EdgeLane || l.Outside < 0)
				{
					continue;
				}

				PlanCell n = cells[l.Outside];
				if (n.owner == w.S.id && (n.claim == (int)ClaimKind.Farm || n.claim == (int)ClaimKind.Industry))
				{
					options.Add((l.Outside, l));
				}
			}

			options.Sort((x, y) => cells[x.Cell].ring != cells[y.Cell].ring ? cells[x.Cell].ring.CompareTo(cells[y.Cell].ring) : x.Cell.CompareTo(y.Cell));
			int wanted = w.S.Kind == SettlementKind.City ? 5 : w.S.Kind == SettlementKind.Town ? 4 : 3;
			foreach ((int cell, CutLine edge) in options)
			{
				if (headings.Count >= wanted)
				{
					break;
				}

				V2 site = w.F.ToLocal(cells[cell].Direction);
				if (!Midpoint(w, edge, out V2 from))
				{
					continue;
				}

				double h = (site - w.Centre).Heading;
				bool apart = true;
				foreach (double o in headings)
				{
					apart &= Math.Abs(Math.IEEERemainder(o - h, 2 * Math.PI)) > 0.9;
				}

				if (!apart)
				{
					continue;
				}

				headings.Add(h);
				from = from - edge.D.Left * 2.5;
				w.Paths.Add(new PlanPath { kind = (int)PathKind.Track, width = 4, pts = new[] { R1(from.X), R1(from.Y), R1(site.X), R1(site.Y) } });
			}

			if (w.S.station >= 0)
			{
				return;
			}

			// The nearest railway cell, if near enough: a track towards it, out to 600 m
			double best = 1500;
			V2 target = default;
			foreach (PlanRail r in ctx.Plan.rails)
			{
				foreach (int c in r.cells)
				{
					double m = ctx.Metres(new Vec3(w.S.x, w.S.y, w.S.z), cells[c].Direction);
					if (m < best && !w.Own.Contains(c))
					{
						best = m;
						target = w.F.ToLocal(cells[c].Direction);
					}
				}
			}

			if (best >= 1500)
			{
				return;
			}

			V2 d = (target - w.Centre).Normalised;
			double far = 0;
			foreach (List<V2> poly in w.CellPolys.Values)
			{
				if (Poly.Chord(poly, w.Centre, d, out double _, out double hi))
				{
					far = Math.Max(far, hi);
				}
			}

			V2 start = w.Centre + d * far;
			V2 end = start + (target - start).Normalised * Math.Min(600, (target - start).Length);
			w.Paths.Add(new PlanPath { kind = (int)PathKind.Track, width = 4, pts = new[] { R1(start.X), R1(start.Y), R1(end.X), R1(end.Y) } });
		}

		private static bool Midpoint(LayoutWork w, CutLine edge, out V2 at)
		{
			double lo = double.MaxValue, hi = double.MinValue;
			foreach (Piece p in w.Pieces)
			{
				for (int i = 0; i < p.Pts.Count; i++)
				{
					if (p.Edges[i] == edge.Id)
					{
						double a = edge.T(p.Pts[i]), b = edge.T(p.Pts[(i + 1) % p.Pts.Count]);
						lo = Math.Min(lo, Math.Min(a, b));
						hi = Math.Max(hi, Math.Max(a, b));
					}
				}
			}

			at = edge.At((lo + hi) / 2);
			return hi > lo;
		}

		/// Paths over water: a short wet run is a bridge, a long one is dropped (a river or the sea's edge); steep runs
		/// are steps, and a road too steep for wheels becomes a stepped walkway
		private static void WetAndSteep(LayoutWork w)
		{
			List<PlanPath> result = new List<PlanPath>();
			foreach (PlanPath p in w.Paths)
			{
				PathKind kind = (PathKind)p.kind;
				if (kind == PathKind.River || kind == PathKind.Rail || kind == PathKind.SkyTram)
				{
					result.Add(p);
					continue;
				}

				V2 a = new V2(p.pts[0], p.pts[1]), b = new V2(p.pts[2], p.pts[3]);
				double length = (b - a).Length;
				int steps = Math.Max(1, (int)Math.Ceiling(length / 3));
				bool[] wet = new bool[steps + 1];
				for (int i = 0; i <= steps; i++)
				{
					wet[i] = w.Ground.Wet(V2.Lerp(a, b, (double)i / steps));
				}

				// Bridges only for a clean crossing: one or two short wet runs; a path wandering along a bank loses its
				// wet runs instead
				int wetRuns = 0, wetCount = 0;
				for (int i = 0; i <= steps; i++)
				{
					wetCount += wet[i] ? 1 : 0;
					wetRuns += wet[i] && (i == 0 || !wet[i - 1]) ? 1 : 0;
				}

				bool crossing = wetRuns <= 2 && wetCount <= (steps + 1) * 0.35;
				int s = 0;
				while (s <= steps)
				{
					int e = s;
					while (e + 1 <= steps && wet[e + 1] == wet[s])
					{
						e++;
					}

					double t0 = (double)s / steps, t1 = (double)Math.Min(steps, e + (e < steps ? 1 : 0)) / steps;
					double runLength = (t1 - t0) * length;
					bool quay = wet[s] && Bank(w, V2.Lerp(a, b, (t0 + t1) / 2), (b - a).Normalised);
					bool keep = !wet[s] || quay || crossing && runLength <= 40 && s > 0 && e < steps;
					if (keep && runLength > 0.5)
					{
						V2 x = V2.Lerp(a, b, t0), y = V2.Lerp(a, b, t1);
						PlanPath part = new PlanPath { kind = p.kind, width = p.width, flags = p.flags | (wet[s] && !quay ? 1 : 0), pts = new[] { R1(x.X), R1(x.Y), R1(y.X), R1(y.Y) } };
						double grade = Math.Abs(w.Ground.Height(y) - w.Ground.Height(x)) / Math.Max(1, runLength);
						if (!wet[s] && kind == PathKind.Road && grade > 0.1)
						{
							part.kind = (int)PathKind.Walkway;
							part.width = (float)w.Style.Lane;
						}

						if (!wet[s] && grade > 0.12 && part.kind != (int)PathKind.Canal)
						{
							part.flags |= 2;
						}

						result.Add(part);
					}

					s = e + 1;
				}
			}

			w.Paths = result;
		}

		/// A path running along a river (its bank, where the river's bed meanders under it), not across it: a quay
		private static bool Bank(LayoutWork w, V2 at, V2 dir)
		{
			if (w.Ground.Height(at) <= 0.3 || w.Ground.Lake(at))
			{
				return false;
			}

			double best = double.MaxValue;
			V2 along = new V2(1, 0);
			foreach ((V2 a, V2 b, double half) in w.Ground.River)
			{
				double d = Poly.PointSegment(at, a, b) - half;
				if (d < best)
				{
					best = d;
					along = (b - a).Normalised;
				}
			}

			return best < 0 && Math.Abs(along.Dot(dir)) > 0.7;
		}
	}
}
