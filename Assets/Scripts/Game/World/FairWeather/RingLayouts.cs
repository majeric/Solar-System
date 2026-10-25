using System;
using System.Collections.Generic;

namespace World
{
	/// Layer 8 on the ring: the paths inside each settlement and the blocks they leave. A promenade runs from the
	/// tram stop's footbridge straight out across the floor; walkways parallel to the canal and walkways across it cut
	/// the place into blocks; a raised sky tram leaves each city's station. No roads: Fair Weather is paths only.
	/// Local metres: x along the ring from the settlement's s, y = a (0 on the canal).
	public static class RingLayouts
	{
		private sealed class Line
		{
			public V2 P, D;
			public PathKind Kind;
			public double Width;
			public bool Cuts = true;
			public int Flags;

			public V2 At(double t) => P + D * t;
		}

		public static void Build(RingWorldBuilder.Context ctx)
		{
			List<PlanLayout> layouts = new List<PlanLayout>();
			int blocks = 0, plots = 0, paths = 0;
			foreach (RingSettlement st in ctx.Settlements)
			{
				PlanLayout layout = Lay(ctx, st);
				layouts.Add(layout);
				blocks += layout.blocks.Length;
				plots += layout.plots.Length;
				paths += layout.paths.Length;
			}

			ctx.Plan.layouts = layouts.ToArray();
			ctx.Log.Add($"layouts: {paths} paths, {blocks} blocks, {plots} plots in {layouts.Count} settlements");
		}

		private static double Unit(RingSettlement st, int a, int b = 0) => PlanRandom.Unit(st.id * 104729 + 31, a, b);

		private static PlanLayout Lay(RingWorldBuilder.Context ctx, RingSettlement st)
		{
			SettlementKind kind = (SettlementKind)st.kind;
			int side = st.side;
			List<Piece> pieces = new List<Piece>();
			foreach (int id in st.cells)
			{
				RingCell c = ctx.Cells[id];
				double shift = RingWorldBuilder.Ds(st.s, c.s) - c.s;
				List<V2> pts = new List<V2>();
				for (int v = 0; v < c.pts.Length; v += 2)
				{
					pts.Add(new V2(c.pts[v] + shift, c.pts[v + 1]));
				}

				Piece p = Poly.Polygon(pts, Poly.Soft);
				p.Cell = id;
				pieces.Add(p);
			}

			List<Piece> cellShapes = new List<Piece>(pieces);
			RingStation stop = st.station >= 0 ? ctx.Stations[st.station] : null;
			double xs = stop != null ? RingWorldBuilder.Ds(st.s, stop.s) : 0;
			double quay = side * RingWorldBuilder.QuayHalf;
			V2 across = new V2(0, side);

			// The extent of the place, along and across
			double x0 = double.MaxValue, x1 = double.MinValue, far = 0;
			foreach (Piece p in pieces)
			{
				foreach (V2 v in p.Pts)
				{
					x0 = Math.Min(x0, v.X);
					x1 = Math.Max(x1, v.X);
					far = Math.Max(far, Math.Abs(v.Y));
				}
			}

			List<Line> lines = new List<Line>();
			double promenade = kind == SettlementKind.City ? 10 : kind == SettlementKind.Town ? 8 : 5;
			lines.Add(new Line { P = new V2(xs, quay), D = across, Kind = PathKind.Walkway, Width = promenade });

			// Walkways parallel to the canal, one of them a cycle way, each turned a few degrees so no two are alike
			double gapY = kind == SettlementKind.City ? 34 : kind == SettlementKind.Town ? 38 : 46;
			int row = 0;
			for (double y = RingWorldBuilder.QuayHalf + gapY; y < far - 12; y += gapY + (Unit(st, 1, row) - 0.5) * 8)
			{
				double tilt = (Unit(st, 2, row) - 0.5) * 0.14;
				bool cycle = row == 1 && kind != SettlementKind.Village;
				lines.Add(new Line
				{
					P = new V2(xs, side * y), D = V2.Angle(tilt), Kind = cycle ? PathKind.Cycle : PathKind.Walkway,
					Width = cycle ? 5 : 4,
				});
				row++;
			}

			// Walkways across, out from the promenade both ways
			if (kind != SettlementKind.Village)
			{
				double gapX = kind == SettlementKind.City ? 42 : 48;
				for (int dir = -1; dir <= 1; dir += 2)
				{
					int k = 0;
					for (double x = xs + dir * gapX; x > x0 + 12 && x < x1 - 12; x += dir * (gapX + (Unit(st, 3, k) - 0.5) * 10))
					{
						double tilt = (Unit(st, 4, k * 2 + (dir > 0 ? 1 : 0)) - 0.5) * 0.3;
						lines.Add(new Line
						{
							P = new V2(x, quay), D = new V2(Math.Sin(tilt), side * Math.Cos(tilt)), Kind = PathKind.Walkway, Width = 4,
						});
						k++;
					}
				}
			}

			// A city's sky tram, raised over the blocks, out from the station at a slant
			if (kind == SettlementKind.City)
			{
				double turn = (Unit(st, 5) > 0.5 ? 1 : -1) * 0.7;
				lines.Add(new Line
				{
					P = new V2(xs, quay), D = new V2(Math.Sin(turn), side * Math.Cos(turn)), Kind = PathKind.SkyTram, Width = 3,
					Cuts = false, Flags = 4,
				});
			}

			for (int li = 0; li < lines.Count; li++)
			{
				Line line = lines[li];
				if (!line.Cuts)
				{
					continue;
				}

				List<Piece> next = new List<Piece>();
				foreach (Piece p in pieces)
				{
					if (!Poly.Crosses(p.Pts, line.P, line.D, 1))
					{
						next.Add(p);
						continue;
					}

					Poly.Split(p, line.P, line.D, li, out Piece l, out Piece r);
					if (l != null)
					{
						next.Add(l);
					}

					if (r != null)
					{
						next.Add(r);
					}
				}

				pieces = next;
			}

			PlanLayout layout = new PlanLayout { settlement = st.id, style = Style(kind), cx = (float)xs, cy = (float)quay };
			layout.paths = Paths(lines, cellShapes, stop, xs, quay, side);
			Blocks(st, kind, pieces, lines, xs, quay, layout);
			return layout;
		}

		private static string Style(SettlementKind kind) => kind switch
		{
			SettlementKind.City => "ring city: promenade from the station, terraces in rows, sky tram",
			SettlementKind.Town => "ring town: promenade and a cross walk grid",
			_ => "ring village: a lane to the halt and a few houses",
		};

		/// Each line's span over the settlement's cells, as one path per stretch; plus the footbridge over the canal and
		/// a village's lane to its halt
		private static PlanPath[] Paths(List<Line> lines, List<Piece> cells, RingStation stop, double xs, double quay, int side)
		{
			List<PlanPath> paths = new List<PlanPath>();
			for (int li = 0; li < lines.Count; li++)
			{
				Line line = lines[li];
				List<(double Lo, double Hi)> spans = new List<(double, double)>();
				foreach (Piece c in cells)
				{
					if (Poly.Chord(c.Pts, line.P, line.D, out double lo, out double hi))
					{
						spans.Add((lo, hi));
					}
				}

				spans.Sort((a, b) => a.Lo.CompareTo(b.Lo));
				List<(double Lo, double Hi)> merged = new List<(double, double)>();
				foreach ((double lo, double hi) in spans)
				{
					if (merged.Count > 0 && lo <= merged[merged.Count - 1].Hi + 0.5)
					{
						merged[merged.Count - 1] = (merged[merged.Count - 1].Lo, Math.Max(hi, merged[merged.Count - 1].Hi));
					}
					else
					{
						merged.Add((lo, hi));
					}
				}

				for (int m = 0; m < merged.Count; m++)
				{
					V2 a = line.At(merged[m].Lo), b = line.At(merged[m].Hi);
					// The promenade always reaches the quay, even from a village set back from it
					if (li == 0 && m == 0 && Math.Abs(a.Y) > Math.Abs(quay) + 0.5)
					{
						paths.Add(Path(line.Kind, line.Width, 0, new V2(xs, quay), a));
					}

					paths.Add(Path(line.Kind, line.Width, line.Flags, a, b));
				}
			}

			if (stop != null && stop.bridge)
			{
				paths.Add(Path(PathKind.Walkway, 6, 1, new V2(xs, -RingWorldBuilder.QuayHalf), new V2(xs, RingWorldBuilder.QuayHalf)));
			}

			return paths.ToArray();
		}

		private static PlanPath Path(PathKind kind, double width, int flags, V2 a, V2 b) => new PlanPath
		{
			kind = (int)kind, width = (float)width, flags = flags,
			pts = new[] { R1(a.X), R1(a.Y), R1(b.X), R1(b.Y) },
		};

		private static float R1(double v) => (float)Math.Round(v, 1);

		private static float[] Flat(List<V2> pts)
		{
			float[] f = new float[pts.Count * 2];
			for (int i = 0; i < pts.Count; i++)
			{
				f[i * 2] = R1(pts[i].X);
				f[i * 2 + 1] = R1(pts[i].Y);
			}

			return f;
		}

		/// Insets the pieces off their paths and decides what each block is for; cuts plots along the fronts
		private static void Blocks(RingSettlement st, SettlementKind kind, List<Piece> pieces, List<Line> lines, double xs, double quay,
			PlanLayout layout)
		{
			List<Piece> shapes = new List<Piece>();
			foreach (Piece p in pieces)
			{
				Piece inset = Poly.Inset(p, e => e >= 0 ? lines[e].Width / 2 + 1 : 0);
				if (inset != null)
				{
					shapes.Add(inset);
				}
			}

			BlockClass[] cls = new BlockClass[shapes.Count];
			V2 stopAt = new V2(xs, quay);
			int plaza = -1, hero = -1;
			double plazaD = double.MaxValue, heroA = 0;
			V2 middle = new V2(xs, quay + st.side * 60);
			for (int i = 0; i < shapes.Count; i++)
			{
				Piece p = shapes[i];
				if (p.Area < 80 || Poly.MinWidth(p.Pts) < 7)
				{
					cls[i] = BlockClass.Verge;
					continue;
				}

				double d = (p.Centroid - stopAt).Length;
				if (d < plazaD)
				{
					plazaD = d;
					plaza = i;
				}
			}

			for (int i = 0; i < shapes.Count; i++)
			{
				Piece p = shapes[i];
				if (cls[i] == BlockClass.Verge || i == plaza || kind == SettlementKind.Village)
				{
					continue;
				}

				double a = p.Area / (1 + (p.Centroid - middle).Length / 60);
				if (a > heroA)
				{
					heroA = a;
					hero = i;
				}
			}

			bool civic = false;
			for (int i = 0; i < shapes.Count; i++)
			{
				if (cls[i] == BlockClass.Verge)
				{
					continue;
				}

				double u = Unit(st, 20, i);
				if (i == plaza)
				{
					cls[i] = kind == SettlementKind.Village ? BlockClass.Green : BlockClass.Plaza;
				}
				else if (i == hero)
				{
					cls[i] = BlockClass.Hero;
				}
				else if (!civic && kind != SettlementKind.Village && shapes[i].Area > 400)
				{
					cls[i] = BlockClass.Civic;
					civic = true;
				}
				else if (u < (kind == SettlementKind.City ? 0.14 : 0.1))
				{
					cls[i] = BlockClass.Green;
				}
				else if (u < 0.24)
				{
					cls[i] = BlockClass.Garden;
				}
				else if (u > 0.92 && kind != SettlementKind.City)
				{
					cls[i] = BlockClass.Workshop;
				}
				else
				{
					cls[i] = BlockClass.Dwelling;
				}
			}

			List<PlanBlock> blocks = new List<PlanBlock>();
			List<PlanPlot> plots = new List<PlanPlot>();
			for (int i = 0; i < shapes.Count; i++)
			{
				blocks.Add(new PlanBlock { cls = (int)cls[i], area = (float)shapes[i].Area, pts = Flat(shapes[i].Pts) });
				Plots(st, kind, shapes[i], cls[i], i, plots);
			}

			layout.blocks = blocks.ToArray();
			layout.plots = plots.ToArray();
		}

		/// Cuts a block into plots along its longest path front: strips 14 to 22 m wide, a building at each front
		private static void Plots(RingSettlement st, SettlementKind kind, Piece block, BlockClass cls, int index, List<PlanPlot> plots)
		{
			if (cls != BlockClass.Dwelling && cls != BlockClass.Workshop && cls != BlockClass.Civic && cls != BlockClass.Hero)
			{
				return;
			}

			int n = block.Pts.Count;
			int front = 0;
			double best = -1;
			for (int e = 0; e < n; e++)
			{
				double len = (block.Pts[(e + 1) % n] - block.Pts[e]).Length * (block.Edges[e] >= 0 ? 2 : 1);
				if (len > best)
				{
					best = len;
					front = e;
				}
			}

			V2 a = block.Pts[front], b = block.Pts[(front + 1) % n];
			V2 along = (b - a).Normalised;
			V2 inward = along.Left;
			Poly.Extent(block.Pts, along, out double lo, out double hi);
			Poly.Extent(block.Pts, inward, out double dLo, out double dHi);
			double depth = dHi - dLo;
			int storeysLo = kind == SettlementKind.City ? 3 : kind == SettlementKind.Town ? 2 : 1;
			int storeysHi = kind == SettlementKind.City ? 5 : kind == SettlementKind.Town ? 3 : 2;
			bool whole = cls == BlockClass.Hero || cls == BlockClass.Civic;
			double t = lo;
			int k = 0;
			while (t < hi - 8)
			{
				double w = whole ? hi - lo : 14 + Unit(st, 30 + index, k) * 8;
				double t1 = Math.Min(hi, t + w);
				if (hi - t1 < 8)
				{
					t1 = hi;
				}

				Piece strip = Poly.Clip(block, along * t, along.Left * -1, Poly.Soft);
				strip = strip == null ? null : Poly.Clip(strip, along * t1, along.Left, Poly.Soft);
				if (strip != null && strip.Area > 60)
				{
					V2 c = strip.Centroid;
					V2 outward = inward * -1;
					plots.Add(new PlanPlot
					{
						block = index, piece = -1, x = R1(c.X), y = R1(c.Y),
						yaw = (float)Math.Round(outward.Heading * 180 / Math.PI, 1),
						w = R1(t1 - t), d = R1(Math.Min(depth, whole ? depth : 16)),
						storeys = whole ? storeysHi + 1 : storeysLo + (int)(Unit(st, 50 + index, k) * (storeysHi - storeysLo + 1)),
						seed = (int)(PlanRandom.Hash(st.id, index, k) & 0x7FFFFFFF),
						pts = Flat(strip.Pts),
					});
				}

				t = t1;
				k++;
			}
		}
	}
}
