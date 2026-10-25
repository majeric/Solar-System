using System;
using System.Collections.Generic;

namespace World
{
	/// The plan's invariants, checked after every run (the master builder adds the result to its log): the counts
	/// per province, a city's 3 cells joined, a town's 2, no cell claimed twice, rivers running downhill, railway
	/// steps between neighbouring cells, the elevator inside a city; and inside each settlement (layers 7 and 8) no
	/// plot over a path, every building reached from a path, blocks inside the settlement, buildings inside their
	/// plots and on dry ground. Each failure is a line starting "FAIL".
	public static class PlanChecks
	{
		public static List<string> Run(PlanContext ctx)
		{
			List<string> fails = new List<string>();
			PlanCell[] cells = ctx.Cells;
			WorldPlan plan = ctx.Plan;

			foreach (PlanProvince p in plan.provinces)
			{
				bool polar = p.name == SettlementBuilder.Polar;
				int minCities = polar ? 1 : 2, minTowns = polar ? 2 : 4, minSmall = polar ? 3 : 5;
				if (p.cities < minCities || p.cities > 2 || p.towns < minTowns || p.towns > 6 || p.villages + p.stations < minSmall ||
				    p.villages + p.stations > 10 || polar && p.villages > 0)
				{
					fails.Add($"FAIL {p.name}: {p.cities} cities, {p.towns} towns, {p.villages} villages, {p.stations} stations");
				}
			}

			int[] owner = new int[cells.Length];
			for (int c = 0; c < owner.Length; c++)
			{
				owner[c] = -1;
			}

			bool elevatorCity = false;
			foreach (PlanSettlement s in plan.settlements)
			{
				int size = s.Kind == SettlementKind.City ? 3 : s.Kind == SettlementKind.Town ? 2 : 1;
				if (s.cells.Length - s.railCells.Length != size)
				{
					fails.Add($"FAIL {s.name}: {s.cells.Length} cells for a {s.Kind}");
				}

				foreach (int c in s.cells)
				{
					if (owner[c] >= 0)
					{
						fails.Add($"FAIL cell {c} claimed by {plan.settlements[owner[c]].name} and {s.name}");
					}

					owner[c] = s.id;
					if (cells[c].claim != (int)ClaimKind.Settlement || cells[c].owner != s.id || !cells[c].Dry)
					{
						fails.Add($"FAIL {s.name}: cell {c} not its own dry settlement cell in the claims map");
					}
				}

				if (!Connected(cells, s.cells))
				{
					fails.Add($"FAIL {s.name}: its cells are not adjacent");
				}

				elevatorCity |= s.elevator && s.Kind == SettlementKind.City &&
				                Array.IndexOf(s.cells, ctx.CellOf[ctx.Ground.IndexOf(ctx.Ground.Elevator)]) >= 0;
			}

			if (!elevatorCity)
			{
				fails.Add("FAIL the elevator's foot is not inside a city");
			}

			foreach (PlanCell c in cells)
			{
				if (c.claim == (int)ClaimKind.Settlement && owner[c.id] < 0)
				{
					fails.Add($"FAIL cell {c.id} is a settlement cell no settlement lists");
				}

				if (c.Dry && c.claim == (int)ClaimKind.None)
				{
					fails.Add($"FAIL dry cell {c.id} left unclaimed");
					break;
				}
			}

			foreach (PlanRiver r in plan.rivers)
			{
				for (int i = 1; i < r.heights.Length; i++)
				{
					if (r.heights[i] > r.heights[i - 1] + 0.01f)
					{
						fails.Add($"FAIL river {r.id} climbs at point {i}");
						break;
					}
				}
			}

			// Each line's curve unbroken, and running through its route: every route cell's site (where it was
			// planned) within the corridor the curve was kept to
			foreach (PlanRail r in plan.rails)
			{
				Vec3[] p = RailCorridorBuilder.PointsOf(r);
				for (int i = 1; i < p.Length; i++)
				{
					if (ctx.Metres(p[i - 1], p[i]) > RailCorridorBuilder.Step * 1.5)
					{
						fails.Add($"FAIL rail {r.id} jumps between points {i - 1} and {i}");
						break;
					}
				}

				foreach (int c in r.cells)
				{
					double nearest = double.MaxValue;
					Vec3 site = ctx.RouteSites != null && ctx.RouteSites.TryGetValue(c, out Vec3 was) ? was : cells[c].Direction;
					foreach (Vec3 q in p)
					{
						nearest = Math.Min(nearest, ctx.Metres(q, site));
					}

					if (nearest > RailCorridorBuilder.Tube + 150)
					{
						fails.Add($"FAIL rail {r.id} strays {nearest:F0} m from its route's cell {c}");
						break;
					}
				}
			}

			Rails(ctx, fails);
			Crossings(ctx, fails);
			Joints(ctx, fails);
			Stations(ctx, fails);
			Layouts(ctx, fails);
			if (fails.Count == 0)
			{
				fails.Add("Checks: all passed (counts per province, settlement cells adjacent and unshared, every dry cell claimed, " +
				          "rivers downhill, railways continuous, the elevator in a city; rail curves and grades within limits, junctions level and on open line, lines crossing clear of each other, every line ending at a station or a junction, " +
				          "every station beside a straight of open line, no farm, " +
				          "industry, forest or wild cell across an open-line corridor; no plot over a path or an open-line corridor, " +
				          "every building reached from a path, blocks inside their settlement, buildings inside their plots and on dry ground)");
			}

			return fails;
		}

		private static List<V2> Points(float[] f)
		{
			List<V2> pts = new List<V2>(f.Length / 2);
			for (int i = 0; i + 1 < f.Length; i += 2)
			{
				pts.Add(new V2(f[i], f[i + 1]));
			}

			return pts;
		}

		/// Layers 7 and 8, per settlement: plots clear of every path's body on the ground (a strip its width, short of the
		/// junction squares at its ends, where a bend or a wider road's end meets the next path unmitred), each building's
		/// plot within reach of a walkable path, every block corner nearer the settlement's own cells than any other,
		/// each building's corners inside its plot and on dry ground
		private static void Layouts(PlanContext ctx, List<string> fails)
		{
			if (ctx.Plan.layouts == null)
			{
				return;
			}

			int failed = 0;
			int[] totals = new int[6];
			foreach (PlanLayout lay in ctx.Plan.layouts)
			{
				PlanSettlement s = ctx.Plan.settlements[lay.settlement];
				LocalFrame f = new LocalFrame(new Vec3(s.x, s.y, s.z), ctx.Ground.Radius);
				LayoutGround ground = null;
				foreach (LayoutWork w in ctx.Layouts)
				{
					if (w.S == s)
					{
						ground = w.Ground;
					}
				}

				HashSet<int> own = new HashSet<int>(s.cells);
				HashSet<int> near = new HashSet<int>();
				foreach (int c in s.cells)
				{
					foreach (int n in ctx.Cells[c].neighbours)
					{
						near.Add(n);
						foreach (int m in ctx.Cells[n].neighbours)
						{
							near.Add(m);
						}
					}
				}

				int outside = 0;
				foreach (PlanBlock b in lay.blocks)
				{
					foreach (V2 v in Points(b.pts))
					{
						Vec3 d = f.ToDirection(v);
						double bestOwn = double.MaxValue, bestOther = double.MaxValue;
						foreach (int c in near)
						{
							double a = d.Angle(ctx.Cells[c].Direction) * ctx.Ground.Radius;
							if (own.Contains(c))
							{
								bestOwn = Math.Min(bestOwn, a);
							}
							else
							{
								bestOther = Math.Min(bestOther, a);
							}
						}

						outside += bestOwn > bestOther + 0.5 ? 1 : 0;
					}
				}

				List<(V2 A, V2 B, double Half, bool Walk)> paths = new List<(V2, V2, double, bool)>();
				foreach (PlanPath p in lay.paths)
				{
					PathKind k = (PathKind)p.kind;
					if ((p.flags & 4) != 0 || k == PathKind.SkyTram)
					{
						continue;
					}

					paths.Add((new V2(p.pts[0], p.pts[1]), new V2(p.pts[2], p.pts[3]), p.width / 2.0, k != PathKind.Rail));
				}

				// The open line nearby, in the settlement's frame
				List<(V2 A, V2 B)> line = new List<(V2, V2)>();
				Vec3 o = new Vec3(s.x, s.y, s.z);
				foreach (PlanRail r in ctx.Plan.rails)
				{
					Vec3[] rp = RailCorridorBuilder.PointsOf(r);
					for (int i = 0; i + 1 < rp.Length; i++)
					{
						if (RailCorridorBuilder.Open(r.segs[i]) && ctx.Metres(rp[i], o) < 1500)
						{
							line.Add((f.ToLocal(rp[i]), f.ToLocal(rp[i + 1])));
						}
					}
				}

				int over = 0, unreached = 0, spill = 0, wet = 0, onLine = 0;
				string lineExample = "";
				string example = "";
				foreach (PlanPlot p in lay.plots)
				{
					List<V2> poly = Points(p.pts);
					foreach ((V2 a, V2 b) in line)
					{
						if (Poly.SegmentPolygon(a, b, poly) < RailCorridorBuilder.Corridor - 0.15)
						{
							onLine++;
							lineExample = p.piece >= 0 ? ctx.Plan.pieceNames[p.piece] : "an open plot";
							break;
						}
					}

					bool reached = false;
					foreach ((V2 a, V2 b, double half, bool walk) in paths)
					{
						double gap = Poly.SegmentPolygon(a, b, poly);
						V2 along = (b - a).Normalised * Math.Min(half, (b - a).Length * 0.45);
						over += gap < half - 0.15 && Poly.Overlap(Poly.Strip(a + along, b - along, half - 0.15), poly) ? 1 : 0;
						reached |= walk && gap <= half + 0.6;
					}

					if (p.piece < 0)
					{
						continue;
					}

					unreached += reached ? 0 : 1;
					double yaw = p.yaw * Math.PI / 180;
					V2 front = V2.Angle(yaw), side = front.Left, c = new V2(p.x, p.y);
					foreach (V2 k in new[] { c + side * (p.w / 2) + front * (p.d / 2), c - side * (p.w / 2) + front * (p.d / 2),
						         c - side * (p.w / 2) - front * (p.d / 2), c + side * (p.w / 2) - front * (p.d / 2) })
					{
						spill += Poly.Contains(poly, k, 0.15) ? 0 : 1;
						if (ground != null && ground.Wet(k))
						{
							wet++;
							example = ctx.Plan.pieceNames[p.piece];
						}
					}
				}

				totals[0] += over;
				totals[1] += unreached;
				totals[2] += outside;
				totals[3] += spill;
				totals[4] += wet;
				totals[5] += onLine;
				if (outside + over + unreached + spill + wet + onLine > 0)
				{
					failed++;
					if (failed <= 6)
					{
						fails.Add($"FAIL {s.name}: {over} plot-path overlaps, {onLine} plots on the open line's corridor {lineExample}, {unreached} buildings with no path, " +
						          $"{outside} block corners outside, {spill} building corners outside their plots, {wet} on wet ground {example}");
					}
				}
			}

			if (failed > 0)
			{
				fails.Add($"FAIL layouts in {failed} settlements, in all: {totals[0]} plot-path overlaps, {totals[5]} plots on the open line, {totals[1]} buildings with no path, " +
				          $"{totals[2]} block corners outside, {totals[3]} building corners outside their plots, {totals[4]} on wet ground");
			}
		}

		/// The railway's lines: each curve no tighter than its grade allows and no steeper than the steepest grade, and
		/// no farm, industry, forest or wild cell lying across the open line's corridor (the cells either side of it,
		/// a corridor's width out, are not the same cell)
		private static void Rails(PlanContext ctx, List<string> fails)
		{
			PlanCell[] cells = ctx.Cells;
			Vec3[] sites = new Vec3[cells.Length];
			for (int c = 0; c < cells.Length; c++)
			{
				sites[c] = cells[c].Direction;
			}

			SphereBuckets buckets = new SphereBuckets(sites, BiomeCellBuilder.Spacing / ctx.Ground.Radius * 1.5);
			double offset = RailCorridorBuilder.Corridor / ctx.Ground.Radius;
			int tightLines = 0, tightPoints = 0, steepLines = 0, across = 0;
			string tightExample = "", acrossExample = "";
			foreach (PlanRail r in ctx.Plan.rails)
			{
				if (r.points == null || r.segs == null)
				{
					fails.Add($"FAIL rail {r.id} has no curve");
					continue;
				}

				double least = RailCorridorBuilder.LeastRadius(ctx, r, out int tight);
				if (tight > 0)
				{
					tightLines++;
					tightPoints += tight;
					tightExample = $"rail {r.id} {least:F0} m";
				}

				if (RailCorridorBuilder.SteepestGrade(ctx, r) > RailwayBuilder.MaxGrade + 1e-3)
				{
					steepLines++;
				}

				Vec3[] p = RailCorridorBuilder.PointsOf(r);
				for (int i = 1; i + 1 < p.Length; i++)
				{
					if (!RailCorridorBuilder.Open(r.segs[i - 1]) || !RailCorridorBuilder.Open(r.segs[i]))
					{
						continue;
					}

					Vec3 t = p[i + 1] - p[i - 1];
					Vec3 side = new Vec3(p[i].Y * t.Z - p[i].Z * t.Y, p[i].Z * t.X - p[i].X * t.Z, p[i].X * t.Y - p[i].Y * t.X).Normalised;
					int left = buckets.Nearest((p[i] + side * offset).Normalised);
					int right = buckets.Nearest((p[i] - side * offset).Normalised);
					ClaimKind k = (ClaimKind)cells[left].claim;
					if (left == right && (k == ClaimKind.Farm || k == ClaimKind.Industry || k == ClaimKind.Forest || k == ClaimKind.Wild))
					{
						across++;
						acrossExample = $"rail {r.id} point {i} in {k} cell {left}";
					}
				}
			}

			if (tightLines > 0)
			{
				fails.Add($"FAIL rail curves tighter than their grade allows: {tightPoints} points on {tightLines} lines (e.g. {tightExample})");
			}

			if (steepLines > 0)
			{
				fails.Add($"FAIL {steepLines} rail lines steeper than {RailwayBuilder.MaxGrade * 100:F0}%");
			}

			if (across > 0)
			{
				fails.Add($"FAIL {across} open-line points with a farm, forest or wild cell across the corridor (e.g. {acrossExample})");
			}
		}

		/// Where lines cross (2026-10-25: Line 21's track ran through Line 1's bore, Line 11's viaduct through Line 6's):
		/// where two lines' corridors overlap, one passes over the other by the upper one's clearance, or at a junction
		/// they run side by side at the same level
		private static void Crossings(PlanContext ctx, List<string> fails)
		{
			int clashes = 0;
			string example = "";
			PlanRail[] rails = ctx.Plan.rails;
			for (int a = 0; a < rails.Length; a++)
			{
				Vec3[] p = RailCorridorBuilder.PointsOf(rails[a]);
				for (int b = a + 1; b < rails.Length; b++)
				{
					foreach (RailCorridorBuilder.Overlap c in RailCorridorBuilder.Overlaps(ctx, p, rails[b], out double[] level, out int[] at, out double[] apart))
					{
						int n = RailCorridorBuilder.Clashing(rails[a], c, level, at, apart, out double shortfall);
						if (n == 0)
						{
							continue;
						}

						clashes++;
						example = $"{(c.Junction ? "junction" : "crossing")} rail {rails[a].id} at {c.From * RailCorridorBuilder.Step:F0}-{c.To * RailCorridorBuilder.Step:F0} m and rail {c.Other.id} at " +
						          $"{c.OtherFrom * RailCorridorBuilder.Step:F0}-{c.OtherTo * RailCorridorBuilder.Step:F0} m, {shortfall:F1} m too close in level";
					}
				}
			}

			if (clashes > 0)
			{
				fails.Add($"FAIL {clashes} places where lines overlap neither level at a junction nor clear of each other (e.g. {example})");
			}
		}

		/// Where lines meet (Majeric, 2026-10-24: Line 9 met Line 1 at Central Station 30 m lower; Line 24 ended inside
		/// its tunnel): a line's end on another line is at that line's level and on open line, both of them; an end on
		/// no line is a station's, on open line
		private static void Joints(PlanContext ctx, List<string> fails)
		{
			int stepped = 0, buried = 0, loose = 0;
			string steppedExample = "", buriedExample = "", looseExample = "";
			PlanRail[] rails = ctx.Plan.rails;
			foreach (PlanRail r in rails)
			{
				Vec3[] p = RailCorridorBuilder.PointsOf(r);
				if (p.Length < 2 || string.IsNullOrEmpty(r.segs))
				{
					continue;
				}

				foreach (int e in new[] { 0, p.Length - 1 })
				{
					char own = r.segs[Math.Min(e, r.segs.Length - 1)];
					double best = 6;
					PlanRail other = null;
					int at = -1;
					foreach (PlanRail o in rails)
					{
						if (o == r || o.points == null)
						{
							continue;
						}

						Vec3[] q = RailCorridorBuilder.PointsOf(o);
						for (int k = 0; k < q.Length; k++)
						{
							double m = ctx.Metres(q[k], p[e]);
							if (m < best)
							{
								best = m;
								other = o;
								at = k;
							}
						}
					}

					if (other != null)
					{
						char theirs = other.segs[Math.Min(at, other.segs.Length - 1)];
						if (Math.Abs(other.grades[at] - r.grades[e]) > 0.5)
						{
							stepped++;
							steppedExample = $"rail {r.id} meets rail {other.id} {r.grades[e] - other.grades[at]:F1} m off";
						}

						if (!RailCorridorBuilder.Open(own) || !RailCorridorBuilder.Open(theirs))
						{
							buried++;
							buriedExample = $"rail {r.id} meets rail {other.id} in a {(own == 'U' || theirs == 'U' ? "tube" : "tunnel")}";
						}

						continue;
					}

					if (!RailCorridorBuilder.Open(own) || RailCorridorBuilder.StationNear(ctx, p[e]) < 0)
					{
						loose++;
						looseExample = $"rail {r.id} ends {(RailCorridorBuilder.Open(own) ? "away from a station" : "underground")}";
					}
				}
			}

			if (stepped > 0)
			{
				fails.Add($"FAIL {stepped} line ends off the level of the line they meet (e.g. {steppedExample})");
			}

			if (buried > 0)
			{
				fails.Add($"FAIL {buried} junctions in a tunnel or tube (e.g. {buriedExample})");
			}

			if (loose > 0)
			{
				fails.Add($"FAIL {loose} line ends at no station or junction, or underground (e.g. {looseExample})");
			}
		}

		/// Every station (Majeric, 2026-10-24: a platform plot stood across the track, others 20 m off it): its plot
		/// beside its line and along it, clear of the corridor, and the line under the platform straight and open
		private static void Stations(PlanContext ctx, List<string> fails)
		{
			const double Platform = 40, Bow = 0.25;
			int bad = 0;
			string example = "";
			foreach (LayoutWork w in ctx.Layouts)
			{
				if (!w.HasStation)
				{
					continue;
				}

				string why = null;
				V2 foot = w.StationLine, beside = w.StationAt - w.StationLine;
				V2 axis = beside.Left.Normalised;
				Vec3 o = new Vec3(w.S.x, w.S.y, w.S.z);
				double[] worst = new double[3];
				int[] near = { 0, 0, 0 };
				int[] open = { 0, 0, 0 };
				foreach (PlanRail r in ctx.Plan.rails)
				{
					Vec3[] p = RailCorridorBuilder.PointsOf(r);
					for (int i = 0; i + 1 < p.Length; i++)
					{
						if (ctx.Metres(p[i], o) > 2500)
						{
							continue;
						}

						V2 a = w.F.ToLocal(p[i]), b = w.F.ToLocal(p[i + 1]);
						// The line under the platform: at its middle and both ends, the line within Bow of the axis
						for (int k = 0; k < 3; k++)
						{
							V2 spot = foot + axis * ((k - 1) * Platform);
							double d = Poly.PointSegment(spot, a, b);
							if (d < 1.5)
							{
								near[k]++;
								open[k] += RailCorridorBuilder.Open(r.segs[i]) ? 1 : 0;
							}
						}
					}
				}

				for (int k = 0; k < 3; k++)
				{
					if (near[k] == 0)
					{
						why = $"the line isn't under its platform's {(k == 1 ? "middle" : "end")}";
					}
				}

				// Straightness: the line within Bow of the platform's axis all along it
				if (why == null)
				{
					foreach (PlanRail r in ctx.Plan.rails)
					{
						Vec3[] p = RailCorridorBuilder.PointsOf(r);
						for (int i = 0; i < p.Length; i++)
						{
							V2 q = w.F.ToLocal(p[i]) - foot;
							double u = q.Dot(axis), v = Math.Abs(q.Dot(axis.Left));
							if (Math.Abs(u) <= Platform && v < 4 && v > Bow)
							{
								why = $"its line bows {v:F2} m from the platform";
							}
						}
					}
				}

				if (why == null && (open[0] == 0 || open[1] == 0 || open[2] == 0))
				{
					why = "its platform is in a tunnel or tube";
				}

				// The forecourt clear of the corridor
				foreach (PlanLayout lay in ctx.Plan.layouts)
				{
					if (lay.settlement != w.S.id || why != null)
					{
						continue;
					}

					foreach (PlanBlock b in lay.blocks)
					{
						if (b.cls != (int)BlockClass.Station)
						{
							continue;
						}

						List<V2> poly = Points(b.pts);
						foreach (PlanRail r in ctx.Plan.rails)
						{
							Vec3[] p = RailCorridorBuilder.PointsOf(r);
							for (int i = 0; i + 1 < p.Length && why == null; i++)
							{
								if (RailCorridorBuilder.Open(r.segs[i]) && ctx.Metres(p[i], o) < 2500 &&
								    Poly.SegmentPolygon(w.F.ToLocal(p[i]), w.F.ToLocal(p[i + 1]), poly) < RailCorridorBuilder.Corridor - 0.15)
								{
									why = "its forecourt is on the line's corridor";
								}
							}
						}
					}
				}

				if (why != null)
				{
					bad++;
					example = $"{w.S.name}: {why}";
				}
			}

			if (bad > 0)
			{
				fails.Add($"FAIL {bad} stations not beside a straight of open line (e.g. {example})");
			}
		}

		private static bool Connected(PlanCell[] cells, int[] group)
		{
			if (group.Length <= 1)
			{
				return true;
			}

			HashSet<int> seen = new HashSet<int> { group[0] };
			Stack<int> stack = new Stack<int>();
			stack.Push(group[0]);
			while (stack.Count > 0)
			{
				int c = stack.Pop();
				foreach (int m in cells[c].neighbours)
				{
					if (Array.IndexOf(group, m) >= 0 && seen.Add(m))
					{
						stack.Push(m);
					}
				}
			}

			return seen.Count == group.Length;
		}
	}
}
