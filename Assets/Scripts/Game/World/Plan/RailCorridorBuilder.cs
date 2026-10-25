using System;
using System.Collections.Generic;
using System.Linq;

namespace World
{
	/// Layer 7b: the railway's established routes made into smooth lines, and their corridors claimed. Each route
	/// (the cells RailwayBuilder chose) becomes a curve within half a cell of its cells, with a least radius and a
	/// steepest grade; its kinds (surface, viaduct, mountain tunnel, undersea glass tunnel) are found again along the
	/// curve from the ground, a cutting deeper than MaxCut becoming a tunnel and a bank higher than MaxBank a
	/// viaduct. Every land cell the open line (track and viaducts) runs through is split along it into two cells
	/// (Majeric, 2026-10-24: "the tracks can split cells in half"), and only what depends on those cells is made
	/// again: their ground and biome, the settlement's claim (a settlement keeps both halves), the farm, forest or
	/// wild. Cells away from the lines come out unchanged. The split is a Voronoi one, so every builder that reads a
	/// cell as its site's Voronoi region sees it: each split cell's site is replaced by a pair mirrored across the
	/// great circle that best fits the line through the cell, whose bisector is that great circle.
	public static class RailCorridorBuilder
	{
		/// The track's half width and the margin kept clear past it (m): the open-line corridor is their sum
		public const double HalfWidth = 4.5, Margin = 2.5, Corridor = HalfWidth + Margin;
		/// The curve's point spacing (m)
		public const double Step = 10;
		/// Deeper than this (m) a cutting becomes a tunnel; higher than this a bank becomes a viaduct
		public const double MaxCut = 8, MaxBank = 10;
		/// How far the curve may stray from its route's cell sites (m): within the route's cells and their neighbours
		public const double Tube = 110;
		/// A split cell's two sites stand this far either side of the line at least and at most (m)
		private const double PairNear = 25, PairFar = 55;
		/// How many points of a joined line nearest a junction the branch may run along before it leaves (~700 m)
		private const int Slide = 70;
		/// A cell is split if the line runs this many curve points through it
		private const int MinPoints = 3;
		/// A split cell's new sites keep this far from every other site (m)
		private const double MinApart = 25;
		/// The same when mending a cell still across a corridor, where the room is tighter (m)
		private const double MendApart = 6;
		/// The undersea glass tube's track (m above the sea): the tube's crown, 5.3 m over the track, just under the
		/// waves, so the tube shows from a boat and the sea from inside it (Majeric, 2026-10-24: the tubes stood
		/// 120-250 m up in the air, held to the land's grade)
		public const double SeaTrack = -6;
		/// A sea crossing shorter than this (m) is bridged by a viaduct rather than diving under it
		public const double ShortestTube = 500;
		/// Land under this level (m above the sea) is never open: the line is in a tunnel there, on its way to a tube
		private const double DryLevel = 2;
		/// A viaduct over the sea keeps its rails at least this high (m above the sea)
		private const double BridgeDeck = 8;
		/// The elevator city's station (Central Station) stands this far from the elevator (m), beside the base's
		/// 100 m octagon and on the town's side of it, as SettlementPathsBuilder.Reserve puts its plot; the line runs
		/// past it on the far side, Beside metres out from the plot's centre as for any station beside a line (half the
		/// plot's 24 m depth, the corridor and a metre); no line comes nearer the elevator than Keep Off (m)
		public const double CentralOut = 128, Beside = 12 + Corridor + 1, KeepOff = 112;
		/// The platform's straight either side of a station's centre (m), and behind it where a line ends there (room
		/// for the whole train past the stop)
		private const double StationHalf = 45, StationTail = 40;

		/// The stretch of Central Station's straight the lines planned so far run over (m along its axis)
		private static double _centralFrom, _centralTo;
		private static Vec3 _centralCentre, _centralAxis, _centralPlot;
		private static bool _centralUsed;

		/// The least curve radius a line of a grade may have (m)
		public static double MinRadius(string grade) => grade == "main" ? 400 : 300;

		public static bool Open(char kind) => kind == 'S' || kind == 'B';

		public static void Build(PlanContext ctx)
		{
			PlanRail[] rails = ctx.Plan.rails;
			List<Vec3[]> curves = new List<Vec3[]>();
			ctx.RouteSites = new Dictionary<int, Vec3>();
			foreach (PlanRail r in rails)
			{
				foreach (int c in r.cells)
				{
					ctx.RouteSites[c] = ctx.Cells[c].Direction;
				}
			}

			int[] before = Runs(ctx, rails, false, out double[] beforeKm);
			_centralUsed = false;
			List<PlanRail> done = new List<PlanRail>();
			foreach (PlanRail r in rails)
			{
				Vec3[] curve = Curve(ctx, r, curves);
				curves.Add(curve);
				Profile(ctx, r, curve, done);
				done.Add(r);
			}

			int[] after = Runs(ctx, rails, true, out double[] afterKm);
			Split(ctx, curves, out int split, out int changed, out int made);
			int joined = JoinCentral(ctx);

			double worstRadius = double.MaxValue, worstGrade = 0;
			foreach (PlanRail r in rails)
			{
				worstRadius = Math.Min(worstRadius, LeastRadius(ctx, r, out int _));
				worstGrade = Math.Max(worstGrade, SteepestGrade(ctx, r));
			}

			ctx.Log.Add($"Rail corridors: viaducts {before[1]} / {beforeKm[1]:F1} km -> {after[1]} / {afterKm[1]:F1} km, mountain tunnels " +
			            $"{before[2]} / {beforeKm[2]:F1} km -> {after[2]} / {afterKm[2]:F1} km, undersea {before[3]} / {beforeKm[3]:F1} km -> " +
			            $"{after[3]} / {afterKm[3]:F1} km, surface {beforeKm[0]:F1} -> {afterKm[0]:F1} km; least radius {worstRadius:F0} m, " +
			            $"steepest grade {worstGrade * 100:F1}%; {split} cells split ({made} new), {changed} cells changed in all; " +
			            $"{joined} cells joined to the elevator city under Central Station");
		}

		// ------------------------------------------------------------------------------------------------------------
		// The curve

		/// The smooth line along a route: the cell sites pulled taut and rounded, kept within the tube round them. An
		/// end on an earlier line (a junction) is smoothed with a stretch of that line held fixed beyond it, so the
		/// branch leaves the line along its direction, and is cut at the junction
		private static Vec3[] Curve(PlanContext ctx, PlanRail r, List<Vec3[]> earlier)
		{
			double radius = ctx.Ground.Radius;
			// Central Station's cell is replaced by the platform's straight beside the elevator's base, held fixed
			bool central = Central(ctx, r, out int centralCell, out Vec3 elevator, out Vec3 centre, out Vec3 axis);
			List<Vec3> route = new List<Vec3>();
			List<bool> straight = new List<bool>();
			bool startsCentral = false, endsCentral = false;
			int at = central ? Array.IndexOf(r.cells, centralCell) : -1;
			List<Vec3> platform = at >= 0 ? CentralStraight(ctx, r, at, centre, axis) : null;
			for (int i = 0; i < r.cells.Length; i++)
			{
				Vec3 d = ctx.Cells[r.cells[i]].Direction;
				if (i == at)
				{
					startsCentral = i == 0;
					endsCentral = i == r.cells.Length - 1;
					foreach (Vec3 q in platform)
					{
						route.Add(q);
						straight.Add(true);
					}

					continue;
				}

				// Cells that would turn the line back over the platform go (the route's cells are coarser than it)
				if (platform != null && (i < at ? Behind(d, platform[0], platform[0] - platform[1], radius) : Behind(d, platform[^1], platform[^1] - platform[^2], radius)))
				{
					continue;
				}

				route.Add(d);
				straight.Add(false);
			}

			int last = route.Count - 1;
			List<Vec3> before = startsCentral ? null : Junction(ctx, route[0], route[Math.Min(5, last)], earlier);
			List<Vec3> after = endsCentral ? null : Junction(ctx, route[last], route[Math.Max(0, last - 5)], earlier);
			List<Vec3> ctrl = new List<Vec3>();
			List<bool> ctrlFixed = new List<bool>();
			if (before != null)
			{
				before.Reverse();
				ctrl.Add(before[before.Count - 1]);
				ctrlFixed.Add(false);
			}
			else
			{
				ctrl.Add(route[0]);
				ctrlFixed.Add(straight[0]);
			}

			for (int i = 1; i < last; i++)
			{
				ctrl.Add(route[i]);
				ctrlFixed.Add(straight[i]);
			}

			ctrl.Add(after != null ? after[0] : route[last]);
			ctrlFixed.Add(after == null && straight[last]);

			// Dense points: the fixed stretch behind a junction, the route, the fixed stretch past one
			List<Vec3> pts = new List<Vec3>();
			List<bool> fixedAt = new List<bool>();
			List<Vec3> tube = new List<Vec3>();
			if (before != null)
			{
				for (int i = 0; i < before.Count - 1; i++)
				{
					pts.Add(before[i]);
					fixedAt.Add(i < before.Count - Slide);
					tube.Add(before[i]);
				}
			}

			int cutStart = pts.Count;
			for (int i = 0; i + 1 < ctrl.Count; i++)
			{
				double metres = ctx.Metres(ctrl[i], ctrl[i + 1]);
				int steps = Math.Max(1, (int)Math.Ceiling(metres / Step));
				for (int s = 0; s < steps; s++)
				{
					pts.Add(Slerp(ctrl[i], ctrl[i + 1], s / (double)steps));
					fixedAt.Add(s == 0 && i == 0 && before == null || s == 0 && ctrlFixed[i] || ctrlFixed[i] && ctrlFixed[i + 1]);
				}

				tube.Add(ctrl[i]);
			}

			pts.Add(ctrl[ctrl.Count - 1]);
			fixedAt.Add(after == null);
			tube.Add(ctrl[ctrl.Count - 1]);
			int cutEnd = pts.Count - 1;
			if (after != null)
			{
				for (int i = 1; i < after.Count; i++)
				{
					pts.Add(after[i]);
					fixedAt.Add(i >= Slide);
					tube.Add(after[i]);
				}
			}

			int n = pts.Count;
			Vec3[] p = pts.ToArray();
			// The tube widens towards a junction, so a branch has room to swing round into the line it joins, and away
			// from Central Station's platform, so the line has room to turn from the platform's way to its route's
			List<int> platformAt = new List<int>();
			for (int i = 0; i < n; i++)
			{
				if (fixedAt[i] && (i == 0 || !fixedAt[i - 1] || i == n - 1 || !fixedAt[i + 1]) && i > 0 && i < n - 1)
				{
					platformAt.Add(i);
				}
			}

			double[] limit = new double[n];
			for (int i = 0; i < n; i++)
			{
				double near = 0;
				foreach (int k in platformAt)
				{
					near = Math.Max(near, 1 - Math.Abs(i - k) / 60.0);
				}

				if (before != null)
				{
					near = Math.Max(near, 1 - Math.Abs(i - cutStart) / 100.0);
				}

				if (after != null)
				{
					near = Math.Max(near, 1 - Math.Abs(i - cutEnd) / 100.0);
				}

				limit[i] = Tube + 250 * near;
			}

			double keepOff = central ? KeepOff / radius : 0;
			for (int it = 0; it < 80; it++)
			{
				p = Average(p, fixedAt, 6);
				for (int i = 0; i < n; i++)
				{
					if (!fixedAt[i])
					{
						p[i] = KeepAway(Clamp(p[i], tube, radius, limit[i]), elevator, keepOff);
					}
				}
			}

			// Then faired: a fourth difference over 30 m steps takes out the kinks the averaging leaves at the tube's
			// edge and where the route meets a fixed stretch, so the line keeps its direction through them
			// Where the curve is still too tight for its grade (a sharp bend in the route), the tube is let out a
			// little there and the line faired again, a few times
			double least = MinRadius(r.grade);
			for (int pass = 0; pass < 14; pass++)
			{
				for (int it = 0; it < (pass == 0 ? 900 : 500); it++)
				{
					int stride = pass == 0 && it < 600 ? 8 : it % 3 == 2 ? 1 : 3;
					p = Fair(p, fixedAt, stride, 0.08);
					for (int i = 0; i < n; i++)
					{
						if (!fixedAt[i])
						{
							p[i] = KeepAway(Clamp(p[i], tube, radius, limit[i]), elevator, keepOff);
						}
					}
				}

				bool tight = false;
				for (int i = 3; i + 3 < n; i++)
				{
					if (fixedAt[i] || Radius(p[i - 3], p[i], p[i + 3], radius) >= least * 1.05)
					{
						continue;
					}

					tight = true;
					for (int j = Math.Max(0, i - 25); j <= Math.Min(n - 1, i + 25); j++)
					{
						limit[j] = Math.Min(limit[j] + 40, Tube + 500);
					}
				}

				if (!tight)
				{
					break;
				}
			}

			// A junction slides back to where the branch actually leaves the line it joins
			if (before != null)
			{
				cutStart -= Slide;
				while (cutStart + 1 < cutEnd && Distance(p[cutStart + 1], before, radius) < 1)
				{
					cutStart++;
				}

				p[cutStart] = Nearest(p[cutStart], before);
			}

			if (after != null)
			{
				cutEnd += Slide;
				while (cutEnd - 1 > cutStart && Distance(p[cutEnd - 1], after, radius) < 1)
				{
					cutEnd--;
				}

				p[cutEnd] = Nearest(p[cutEnd], after);
			}

			Vec3[] cut = new Vec3[cutEnd - cutStart + 1];
			Array.Copy(p, cutStart, cut, 0, cut.Length);
			return Resample(ctx, cut, Step);
		}

		/// Whether a route's end cell lies on an earlier line (not near its ends): if so, that line's points from the
		/// nearest onwards, the way a train runs on from the route (the approach from the route's next cell)
		private static List<Vec3> Junction(PlanContext ctx, Vec3 end, Vec3 next, List<Vec3[]> earlier)
		{
			const int Run = Slide + 15;
			double best = 60;
			Vec3[] line = null;
			int at = -1;
			foreach (Vec3[] curve in earlier)
			{
				for (int i = 3; i < curve.Length - 3; i++)
				{
					double m = ctx.Metres(curve[i], end);
					if (m < best)
					{
						best = m;
						line = curve;
						at = i;
					}
				}
			}

			if (line == null)
			{
				return null;
			}

			Vec3 t = line[at + 1] - line[at - 1];
			int sign = (line[at] - next).Dot(t) >= 0 ? 1 : -1;
			List<Vec3> run = new List<Vec3>();
			for (int k = 0; k <= Run; k++)
			{
				int i = at + sign * k;
				if (i < 0 || i >= line.Length)
				{
					break;
				}

				run.Add(line[i]);
			}

			return run.Count > Slide + 1 ? run : null;
		}

		/// Central Station (Majeric, 2026-10-24: it stood inside the elevator's base): the elevator city's station cell,
		/// the elevator, the station's centre and the axis its platforms run along. The first line to reach it sets
		/// them: the axis along that line's way through, the centre CentralOut metres from the elevator square to it
		/// on the city's side, which is where SettlementPathsBuilder.Reserve puts the station's plot for a line running
		/// that way. False if the plan has no elevator city on the railway.
		private static bool Central(PlanContext ctx, PlanRail r, out int cell, out Vec3 elevator, out Vec3 centre, out Vec3 axis)
		{
			cell = -1;
			elevator = centre = axis = default;
			foreach (PlanSettlement s in ctx.Plan.settlements)
			{
				if (!s.elevator || s.station < 0)
				{
					continue;
				}

				cell = s.station;
				elevator = ctx.Ground.Elevator;
				if (_centralUsed)
				{
					centre = _centralCentre;
					axis = _centralAxis;
					return true;
				}

				int i = Array.IndexOf(r.cells, cell);
				if (i < 0)
				{
					return true;
				}

				Vec3 a = ctx.Cells[r.cells[Math.Max(0, i - 4)]].Direction, b = ctx.Cells[r.cells[Math.Min(r.cells.Length - 1, i + 4)]].Direction;
				Vec3 through = b - a;
				through = (through - elevator * through.Dot(elevator)).Normalised;
				Vec3 side = Cross(elevator, through).Normalised;
				if (side.Dot(new Vec3(s.x, s.y, s.z).Normalised - elevator) < 0)
				{
					side = side * -1;
				}

				centre = _centralCentre = Along(elevator, side, (CentralOut + Beside) / ctx.Ground.Radius);
				axis = _centralAxis = Cross(centre, centre - elevator).Normalised;
				_centralPlot = Along(elevator, side, CentralOut / ctx.Ground.Radius);
				return true;
			}

			return false;
		}

		/// The cells under Central Station's plot (its centre and both ends of its 62 m) join the elevator city, so its
		/// layout has the station's plot to carve: it stands beside the elevator's base, which may be past the city's
		/// own cells. Returns how many joined.
		private static int JoinCentral(PlanContext ctx)
		{
			PlanSettlement city = Array.Find(ctx.Plan.settlements, s => s.elevator && s.station >= 0);
			if (city == null || !_centralUsed)
			{
				return 0;
			}

			PlanCell[] cells = ctx.Cells;
			int joined = 0;
			for (int k = -1; k <= 1; k++)
			{
				Vec3 at = Along(_centralPlot, k >= 0 ? _centralAxis : _centralAxis * -1, Math.Abs(k) * 31 / ctx.Ground.Radius);
				// The cell whose site is nearest among the city's and their neighbours (the cells are Voronoi regions)
				int best = -1;
				double bestDot = double.MinValue;
				foreach (int c in city.cells)
				{
					foreach (int m in cells[c].neighbours.Append(c))
					{
						double d = cells[m].Direction.Dot(at);
						if (d > bestDot)
						{
							bestDot = d;
							best = m;
						}
					}
				}

				if (best < 0 || Array.IndexOf(city.cells, best) >= 0 || !cells[best].Dry)
				{
					continue;
				}

				Set(cells[best], ClaimKind.Settlement, (Use)cells[city.cells[0]].use, city.id, 0);
				city.cells = city.cells.Append(best).ToArray();
				city.railCells = city.railCells.Append(best).ToArray();
				joined++;
			}

			return joined;
		}

		/// The fixed points of Central Station's straight on a line that reaches it at route step i: the platform's
		/// length either side of its centre (only a train's room behind it where the line ends there), in the line's
		/// direction of travel. A line ending where an earlier one already runs starts or stops at the end of the
		/// earlier one's straight instead, so the two meet end to end there rather than lying one over the other.
		private static List<Vec3> CentralStraight(PlanContext ctx, PlanRail r, int i, Vec3 centre, Vec3 axis)
		{
			int last = r.cells.Length - 1;
			Vec3 a = ctx.Cells[r.cells[Math.Max(0, i - 4)]].Direction, b = ctx.Cells[r.cells[Math.Min(last, i + 4)]].Direction;
			double sign = (b - a).Dot(axis) >= 0 ? 1 : -1;
			// From and to along the axis (m), in the order the line runs
			double from = -sign * (i == 0 ? StationTail : StationHalf), to = sign * (i == last ? StationTail : StationHalf);
			if (_centralUsed && (i == 0 || i == last))
			{
				double free = i == 0 ? to : from;
				double joint = free < _centralFrom ? _centralFrom : free > _centralTo ? _centralTo : double.NaN;
				if (!double.IsNaN(joint))
				{
					if (i == 0)
					{
						from = joint;
						to = joint + sign * 10;
					}
					else
					{
						to = joint;
						from = joint - sign * 10;
					}
				}
			}

			_centralFrom = _centralUsed ? Math.Min(_centralFrom, Math.Min(from, to)) : Math.Min(from, to);
			_centralTo = _centralUsed ? Math.Max(_centralTo, Math.Max(from, to)) : Math.Max(from, to);
			_centralUsed = true;
			List<Vec3> points = new List<Vec3>();
			int steps = Math.Max(1, (int)Math.Round(Math.Abs(to - from) / 35));
			for (int k = 0; k <= steps; k++)
			{
				double u = from + (to - from) * k / steps;
				points.Add(Along(centre, u >= 0 ? axis : axis * -1, Math.Abs(u) / ctx.Ground.Radius));
			}

			return points;
		}

		/// Whether a point lies behind an end of a straight (its way out being out) or within a platform's length of it
		private static bool Behind(Vec3 p, Vec3 end, Vec3 way, double radius) => (p - end).Dot(way) < 0 || (p - end).Length * radius < StationHalf;

		/// A point pushed out to at least an angle from another (none when the angle is 0)
		private static Vec3 KeepAway(Vec3 p, Vec3 from, double angle)
		{
			if (angle <= 0 || p.Angle(from) >= angle)
			{
				return p;
			}

			return Along(from, p, angle);
		}

		private static Vec3 Along(Vec3 from, Vec3 dir, double angle)
		{
			Vec3 t = (dir - from * dir.Dot(from)).Normalised;
			return (from * Math.Cos(angle) + t * Math.Sin(angle)).Normalised;
		}

		private static Vec3 Slerp(Vec3 a, Vec3 b, double t) => (a * (1 - t) + b * t).Normalised;

		/// A moving average over a window each side, narrowed near the ends so they stay put; pinned points stay
		private static Vec3[] Average(Vec3[] p, List<bool> fixedAt, int window)
		{
			int n = p.Length;
			double[] sx = new double[n + 1], sy = new double[n + 1], sz = new double[n + 1];
			for (int i = 0; i < n; i++)
			{
				sx[i + 1] = sx[i] + p[i].X;
				sy[i + 1] = sy[i] + p[i].Y;
				sz[i + 1] = sz[i] + p[i].Z;
			}

			Vec3[] o = new Vec3[n];
			for (int i = 0; i < n; i++)
			{
				int k = Math.Min(window, Math.Min(i, n - 1 - i));
				if (fixedAt[i] || k == 0)
				{
					o[i] = p[i];
					continue;
				}

				int a = i - k, b = i + k + 1;
				o[i] = new Vec3(sx[b] - sx[a], sy[b] - sy[a], sz[b] - sz[a]).Normalised;
			}

			return o;
		}

		/// One step of fairing: each free point moved against the fourth difference of its neighbours a stride apart
		/// (a second difference where the line's end is too near)
		private static Vec3[] Fair(Vec3[] p, List<bool> fixedAt, int stride, double rate)
		{
			int n = p.Length;
			Vec3[] o = new Vec3[n];
			for (int i = 0; i < n; i++)
			{
				if (fixedAt[i])
				{
					o[i] = p[i];
					continue;
				}

				int s = stride;
				while (s > 1 && (i - 2 * s < 0 || i + 2 * s >= n))
				{
					s--;
				}

				Vec3 move;
				if (i - 2 * s >= 0 && i + 2 * s < n)
				{
					move = (p[i - 2 * s] + p[i + 2 * s] - (p[i - s] + p[i + s]) * 4 + p[i] * 6) * -rate;
				}
				else
				{
					int a = Math.Max(0, i - 1), b = Math.Min(n - 1, i + 1);
					move = ((p[a] + p[b]) * 0.5 - p[i]) * 0.5;
				}

				o[i] = (p[i] + move).Normalised;
			}

			return o;
		}

		/// How far a point is from a polyline of directions (m), and the nearest point on it
		private static double Distance(Vec3 p, List<Vec3> line, double radius) => (p - Nearest(p, line)).Length * radius;

		private static Vec3 Nearest(Vec3 p, List<Vec3> line)
		{
			double best = double.MaxValue;
			Vec3 nearest = line[0];
			for (int i = 0; i + 1 < line.Count; i++)
			{
				Vec3 q = NearestOnSegment(p, line[i], line[i + 1]);
				double d = (p - q).Length;
				if (d < best)
				{
					best = d;
					nearest = q;
				}
			}

			return nearest.Normalised;
		}

		/// A point pulled back to within a distance (m) of a polyline of directions
		private static Vec3 Clamp(Vec3 p, List<Vec3> line, double radius, double limit)
		{
			double best = double.MaxValue;
			Vec3 nearest = p;
			for (int i = 0; i + 1 < line.Count; i++)
			{
				Vec3 q = NearestOnSegment(p, line[i], line[i + 1]);
				double d = (p - q).Length * radius;
				if (d < best)
				{
					best = d;
					nearest = q;
				}
			}

			if (line.Count == 1)
			{
				nearest = line[0];
				best = (p - nearest).Length * radius;
			}

			return best <= limit ? p : (nearest + (p - nearest) * (limit / best)).Normalised;
		}

		private static Vec3 NearestOnSegment(Vec3 p, Vec3 a, Vec3 b)
		{
			Vec3 ab = b - a;
			double l = ab.Dot(ab);
			double t = l > 1e-18 ? Math.Max(0, Math.Min(1, (p - a).Dot(ab) / l)) : 0;
			return a + ab * t;
		}

		/// Points again at an even spacing along the line, its ends kept
		private static Vec3[] Resample(PlanContext ctx, Vec3[] p, double step)
		{
			double total = 0;
			double[] at = new double[p.Length];
			for (int i = 1; i < p.Length; i++)
			{
				total += ctx.Metres(p[i - 1], p[i]);
				at[i] = total;
			}

			int count = Math.Max(1, (int)Math.Round(total / step));
			Vec3[] o = new Vec3[count + 1];
			int k = 0;
			for (int s = 0; s <= count; s++)
			{
				double want = total * s / count;
				while (k < p.Length - 2 && at[k + 1] < want)
				{
					k++;
				}

				double span = at[k + 1] - at[k];
				double t = span > 1e-9 ? (want - at[k]) / span : 0;
				o[s] = Slerp(p[k], p[k + 1], Math.Max(0, Math.Min(1, t)));
			}

			o[0] = p[0];
			o[count] = p[p.Length - 1];
			return o;
		}

		// ------------------------------------------------------------------------------------------------------------
		// The profile and the kinds

		/// The rail's grade along the curve (the ground, eased and held to the steepest grade), and each step's kind
		private static void Profile(PlanContext ctx, PlanRail r, Vec3[] curve, List<PlanRail> earlier)
		{
			int n = curve.Length;
			double[] ground = new double[n];
			byte[] water = new byte[n];
			for (int i = 0; i < n; i++)
			{
				ground[i] = GroundHeight(ctx, curve[i]);
				water[i] = ctx.Water[ctx.Ground.IndexOf(curve[i])];
			}

			double[] grade = new double[n];
			for (int i = 0; i < n; i++)
			{
				double sum = 0;
				int count = 0;
				for (int k = Math.Max(0, i - 5); k <= Math.Min(n - 1, i + 5); k++)
				{
					sum += ground[k];
					count++;
				}

				grade[i] = sum / count;
			}

			grade[0] = ground[0];
			grade[n - 1] = ground[n - 1];
			// An end on an earlier line (a junction, or a joint at Central Station) takes that line's level there
			bool[] held = new bool[n];
			foreach (int e in new[] { 0, n - 1 })
			{
				foreach (PlanRail o in earlier)
				{
					Vec3[] q = PointsOf(o);
					for (int k = 0; k < q.Length && !held[e]; k++)
					{
						if (ctx.Metres(q[k], curve[e]) < 6)
						{
							grade[e] = o.grades[k];
							held[e] = true;
						}
					}
				}
			}

			// A long sea crossing is a glass tube just under the waves, its level held; a short one is bridged
			bool[] tube = new bool[n];
			for (int i = 0; i < n; i++)
			{
				if (water[i] != 1)
				{
					continue;
				}

				int j = i;
				while (j + 1 < n && water[j + 1] == 1)
				{
					j++;
				}

				bool deep = ctx.Metres(curve[Math.Max(0, i - 1)], curve[Math.Min(n - 1, j + 1)]) >= ShortestTube;
				for (int k = i; k <= j; k++)
				{
					tube[k] = deep;
					if (deep)
					{
						grade[k] = SeaTrack;
						held[k] = true;
					}
				}

				i = j;
			}

			double[] rise = new double[n];
			for (int i = 1; i < n; i++)
			{
				rise[i] = RailwayBuilder.MaxGrade * ctx.Metres(curve[i - 1], curve[i]) * 0.995;
			}

			// Held to the steepest grade; if an end held to an earlier line's level can't be reached at that grade, it
			// is let go (the junction then steps, as before ends were held)
			double[] eased = (double[])grade.Clone();
			if (!Limit(grade, held, rise))
			{
				held[0] = tube[0];
				held[n - 1] = tube[n - 1];
				grade = eased;
				Limit(grade, held, rise);
			}

			// A bridged sea crossing keeps its deck clear of the waves
			bool lifted = false;
			for (int i = 0; i < n; i++)
			{
				if (water[i] == 1 && !tube[i] && grade[i] < BridgeDeck)
				{
					grade[i] = BridgeDeck;
					held[i] = lifted = true;
				}
			}

			if (lifted)
			{
				Limit(grade, held, rise);
			}

			char[] kinds = new char[Math.Max(0, n - 1)];
			for (int i = 0; i < n - 1; i++)
			{
				double above = (ground[i] + ground[i + 1]) / 2 - (grade[i] + grade[i + 1]) / 2;
				bool sea = water[i] == 1 || water[i + 1] == 1;
				if (tube[i] || tube[i + 1] || sea && (grade[i] + grade[i + 1]) / 2 < DryLevel)
				{
					kinds[i] = 'U';
				}
				else if ((grade[i] + grade[i + 1]) / 2 < DryLevel)
				{
					// Under the sea's level on land: in a tunnel down to the tube
					kinds[i] = 'T';
				}
				else if (water[i] >= 1 || water[i + 1] >= 1 || above < -MaxBank)
				{
					kinds[i] = 'B';
				}
				else if (above > MaxCut)
				{
					kinds[i] = 'T';
				}
				else
				{
					kinds[i] = 'S';
				}
			}

			// A short stretch of surface between two tunnels or two viaducts is closed up (4 steps or fewer)
			for (int i = 0; i < kinds.Length; i++)
			{
				if (kinds[i] != 'S' || i == 0)
				{
					continue;
				}

				int j = i;
				while (j < kinds.Length && kinds[j] == 'S')
				{
					j++;
				}

				if (j < kinds.Length && j - i <= 4 && kinds[i - 1] == kinds[j] && (kinds[j] == 'T' || kinds[j] == 'B'))
				{
					for (int k = i; k < j; k++)
					{
						kinds[k] = kinds[j];
					}
				}

				i = j - 1;
			}

			float[] points = new float[n * 3];
			float[] grades = new float[n];
			for (int i = 0; i < n; i++)
			{
				points[i * 3] = (float)curve[i].X;
				points[i * 3 + 1] = (float)curve[i].Y;
				points[i * 3 + 2] = (float)curve[i].Z;
				grades[i] = (float)Math.Round(grade[i], 3);
			}

			r.points = points;
			r.grades = grades;
			r.segs = new string(kinds);
		}

		/// Holds a profile to the steepest rise per step, the held points kept; false if that left a step steeper
		private static bool Limit(double[] grade, bool[] held, double[] rise)
		{
			int n = grade.Length;
			for (int pass = 0; pass < 200; pass++)
			{
				bool changed = false;
				for (int i = 1; i < n; i++)
				{
					double v = held[i] ? grade[i] : Math.Max(grade[i - 1] - rise[i], Math.Min(grade[i - 1] + rise[i], grade[i]));
					changed |= v != grade[i];
					grade[i] = v;
				}

				for (int i = n - 2; i >= 0; i--)
				{
					double v = held[i] ? grade[i] : Math.Max(grade[i + 1] - rise[i + 1], Math.Min(grade[i + 1] + rise[i + 1], grade[i]));
					changed |= v != grade[i];
					grade[i] = v;
				}

				if (!changed)
				{
					break;
				}
			}

			for (int i = 1; i < n; i++)
			{
				if (Math.Abs(grade[i] - grade[i - 1]) > rise[i] / 0.995 + 1e-6)
				{
					return false;
				}
			}

			return true;
		}

		/// The ground's height above the sea (m) under a direction, read between the field's samples
		public static double GroundHeight(PlanContext ctx, Vec3 d)
		{
			GroundField g = ctx.Ground;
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

		/// A line's curve back from the plan's flattened points
		public static Vec3[] PointsOf(PlanRail r)
		{
			if (r.points == null)
			{
				return new Vec3[0];
			}

			Vec3[] p = new Vec3[r.points.Length / 3];
			for (int i = 0; i < p.Length; i++)
			{
				p[i] = new Vec3(r.points[i * 3], r.points[i * 3 + 1], r.points[i * 3 + 2]).Normalised;
			}

			return p;
		}

		/// The radius over the ground (m) of the circle through three points
		private static double Radius(Vec3 a, Vec3 b, Vec3 c, double radius)
		{
			Vec3 ab = (b - a) * radius, ac = (c - a) * radius, bc = (c - b) * radius;
			double area2 = Cross(ab, ac).Length;
			double k3 = area2 < 1e-9 ? 0 : 2 * area2 / (ab.Length * bc.Length * ac.Length);
			double kg = Math.Sqrt(Math.Max(0, k3 * k3 - 1 / (radius * radius)));
			return kg < 1e-9 ? double.MaxValue : 1 / kg;
		}

		/// The tightest radius along a line's curve over the ground (m), measured over 30 m either side of each point;
		/// and how many points are tighter than its grade allows
		public static double LeastRadius(PlanContext ctx, PlanRail r, out int tight)
		{
			Vec3[] p = PointsOf(r);
			double radius = ctx.Ground.Radius;
			double least = double.MaxValue;
			tight = 0;
			const int Span = 3;
			for (int i = Span; i + Span < p.Length; i++)
			{
				Vec3 a = p[i - Span] * radius, b = p[i] * radius, c = p[i + Span] * radius;
				Vec3 ab = b - a, ac = c - a, bc = c - b;
				double area2 = Cross(ab, ac).Length;
				double k3 = area2 < 1e-9 ? 0 : 2 * area2 / (ab.Length * bc.Length * ac.Length);
				// The curve's own turning over the ground: the planet's curvature taken out
				double kg = Math.Sqrt(Math.Max(0, k3 * k3 - 1 / (radius * radius)));
				double rr = kg < 1e-9 ? double.MaxValue : 1 / kg;
				least = Math.Min(least, rr);
				if (rr < MinRadius(r.grade) - 0.5)
				{
					tight++;
				}
			}

			return least;
		}

		/// The steepest grade between neighbouring points of a line's profile
		public static double SteepestGrade(PlanContext ctx, PlanRail r)
		{
			Vec3[] p = PointsOf(r);
			double steepest = 0;
			for (int i = 1; i < p.Length; i++)
			{
				double run = ctx.Metres(p[i - 1], p[i]);
				if (run > 1e-6)
				{
					steepest = Math.Max(steepest, Math.Abs(r.grades[i] - r.grades[i - 1]) / run);
				}
			}

			return steepest;
		}

		private static Vec3 Cross(Vec3 a, Vec3 b) => new Vec3(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);

		/// Runs and kilometres of each kind (S, B, T, U), over the routes' cell steps or over the curves
		private static int[] Runs(PlanContext ctx, PlanRail[] rails, bool curves, out double[] km)
		{
			const string Kinds = "SBTU";
			int[] runs = new int[4];
			km = new double[4];
			foreach (PlanRail r in rails)
			{
				string kinds = curves ? r.segs : r.kinds;
				Vec3[] p = curves ? PointsOf(r) : null;
				for (int i = 0; i < kinds.Length; i++)
				{
					int k = Kinds.IndexOf(kinds[i]);
					km[k] += (curves ? ctx.Metres(p[i], p[i + 1]) : ctx.Metres(r.cells[i], r.cells[i + 1])) / 1000;
					if (i == 0 || kinds[i - 1] != kinds[i])
					{
						runs[k]++;
					}
				}
			}

			return runs;
		}

		// ------------------------------------------------------------------------------------------------------------
		// Splitting the cells

		/// Splits every land cell the open line runs through, one line at a time, then makes again what depends on the
		/// cells whose ground changed
		private static void Split(PlanContext ctx, List<Vec3[]> curves, out int split, out int changed, out int made)
		{
			GroundField g = ctx.Ground;
			double radius = g.Radius;
			PlanCell[] old = ctx.Cells;
			int oldCount = old.Length;
			List<Vec3> sites = new List<Vec3>(oldCount + 1024);
			sites.AddRange(ctx.Sites);

			List<int> parent = new List<int>(oldCount + 1024);
			for (int c = 0; c < oldCount; c++)
			{
				parent.Add(c);
			}

			HashSet<int> splitCells = new HashSet<int>();
			PlanRail[] rails = ctx.Plan.rails;
			List<int>[] lists = new List<int>[rails.Length];
			for (int ri = 0; ri < rails.Length; ri++)
			{
				PlanRail r = rails[ri];
				Vec3[] curve = curves[ri];
				List<int> pairs = new List<int>();
				bool joinStart = r.cells.Length > 0 && Joins(ctx, curve[0], curves, ri);
				bool joinEnd = r.cells.Length > 0 && Joins(ctx, curve[curve.Length - 1], curves, ri);
				HashSet<int> done = new HashSet<int>();
				for (int guard = 0; guard < 400; guard++)
				{
					SphereBuckets buckets = new SphereBuckets(sites.ToArray(), BiomeCellBuilder.Spacing / radius * 1.5);
					int startCell = buckets.Nearest(curve[0]), endCell = buckets.Nearest(curve[curve.Length - 1]);
					Dictionary<int, List<int>> through = new Dictionary<int, List<int>>();
					for (int i = 0; i < curve.Length; i++)
					{
						bool open = i > 0 && Open(r.segs[i - 1]) || i < r.segs.Length && Open(r.segs[i]);
						if (!open)
						{
							continue;
						}

						int c = buckets.Nearest(curve[i]);
						if (!through.TryGetValue(c, out List<int> list))
						{
							list = new List<int>();
							through[c] = list;
						}

						list.Add(i);
					}

					int pick = -1;
					foreach (KeyValuePair<int, List<int>> kv in through)
					{
						int c = kv.Key;
						PlanCell pc = old[parent[c]];
						if (kv.Value.Count < MinPoints || done.Contains(c) || !pc.Dry || pc.claim == (int)ClaimKind.Water ||
						    c == startCell && !joinStart || c == endCell && !joinEnd)
						{
							continue;
						}

						if (pick < 0 || kv.Value.Count > through[pick].Count || kv.Value.Count == through[pick].Count && c < pick)
						{
							pick = c;
						}
					}

					if (pick < 0)
					{
						break;
					}

					// The longest unbroken run of the line's points in the cell, and the great circle that best fits it
					List<int> idx = through[pick];
					int runStart = idx[0], runEnd = idx[0], bestStart = idx[0], bestEnd = idx[0];
					for (int k = 1; k < idx.Count; k++)
					{
						if (idx[k] == runEnd + 1)
						{
							runEnd = idx[k];
						}
						else
						{
							runStart = runEnd = idx[k];
						}

						if (runEnd - runStart > bestEnd - bestStart)
						{
							bestStart = runStart;
							bestEnd = runEnd;
						}
					}

					done.Add(pick);
					if (bestEnd - bestStart + 1 < MinPoints || Alongside(ctx, curve, bestStart, bestEnd, curves, ri))
					{
						continue;
					}

					Pair(ctx, sites, parent, splitCells, pairs, done, pick, curve, bestStart, bestEnd, r.id, MinApart);
				}

				lists[ri] = pairs;
			}

			// Then mended: wherever a cell still lies across a line's corridor (where two lines cross, or between the
			// tracks at a junction), it is split along that line again, a few rounds until none is left
			for (int round = 0; round < 16; round++)
			{
				SphereBuckets buckets = new SphereBuckets(sites.ToArray(), BiomeCellBuilder.Spacing / radius * 1.5);
				HashSet<int> cut = new HashSet<int>();
				for (int ri = 0; ri < rails.Length; ri++)
				{
					foreach ((int cell, int from, int to) in Across(ctx, rails[ri], curves[ri], buckets, old, parent))
					{
						if (cut.Contains(cell))
						{
							continue;
						}

						if (Pair(ctx, sites, parent, splitCells, lists[ri], cut, cell, curves[ri], from, to, rails[ri].id, MendApart))
						{
							cut.Add(cell);
						}
					}
				}

				if (cut.Count == 0)
				{
					break;
				}
			}

			for (int ri = 0; ri < rails.Length; ri++)
			{
				rails[ri].splits = lists[ri].ToArray();
			}

			made = sites.Count - oldCount;
			Remake(ctx, sites, parent, splitCells, out changed);
			split = 0;
			foreach (int c in splitCells)
			{
				split += c < oldCount ? 1 : 0;
			}
		}

		/// Splits a cell along the great circle that best fits a run of a line's points through it: its site replaced by a
		/// pair mirrored across that circle (the one keeping the cell's id on the side its site was). False if a new
		/// site would crowd another
		private static bool Pair(PlanContext ctx, List<Vec3> sites, List<int> parent, HashSet<int> splitCells, List<int> pairs,
			HashSet<int> done, int pick, Vec3[] curve, int bestStart, int bestEnd, int rail, double apart)
		{
			double radius = ctx.Ground.Radius;
			if (bestEnd - bestStart < 2)
			{
				int mid0 = (bestStart + bestEnd) / 2;
				bestStart = Math.Max(0, mid0 - 1);
				bestEnd = Math.Min(curve.Length - 1, mid0 + 1);
			}

			Vec3 mid = curve[(bestStart + bestEnd) / 2];
			LocalFrame f = new LocalFrame(mid, radius);
			V2 a = f.ToLocal(curve[bestStart]), b = f.ToLocal(curve[bestEnd]);
			V2 u = (b - a).Normalised, nrm = u.Left;
			double lo = double.MaxValue, hi = double.MinValue;
			for (int k = bestStart; k <= bestEnd; k++)
			{
				double o = (f.ToLocal(curve[k]) - a).Dot(nrm);
				lo = Math.Min(lo, o);
				hi = Math.Max(hi, o);
			}

			double off = (lo + hi) / 2, dev = (hi - lo) / 2;
			V2 la = a + nrm * off, lb = b + nrm * off;
			Vec3 m = Cross(f.ToDirection(la), f.ToDirection(lb)).Normalised;
			Vec3 s = sites[pick];
			double side = s.Dot(m);
			double sign = side >= 0 ? 1 : -1;
			Vec3 foot = (s - m * side).Normalised;
			// The foot kept within the run, so the pair stands where the line actually crosses
			V2 fl = f.ToLocal(foot);
			double t = (fl - la).Dot(u), length = (lb - la).Length;
			if (t < length * 0.15 || t > length * 0.85)
			{
				foot = f.ToDirection(la + u * (length * 0.5));
			}

			double h = Math.Max(Math.Min(PairNear, apart), Math.Min(PairFar, Math.Abs(side) * radius));
			Vec3 keep = (foot + m * (sign * Math.Tan(h / radius))).Normalised;
			Vec3 mirror = (keep - m * (2 * keep.Dot(m))).Normalised;
			// Not beside another site: the line already runs along a border there, and a sliver would be left
			if (Crowded(sites, pick, keep, mirror, radius, apart))
			{
				return false;
			}

			sites[pick] = keep;
			sites.Add(mirror);
			int fresh = sites.Count - 1;
			parent.Add(parent[pick]);
			done.Add(fresh);
			splitCells.Add(pick);
			splitCells.Add(fresh);
			pairs.Add(pick);
			pairs.Add(fresh);
			long key = (long)Math.Min(pick, fresh) * 65536 + Math.Max(pick, fresh);
			ctx.RailPairs[key] = (rail, dev);
			return true;
		}

		/// The runs of a line's open points where one farm, industry, forest or wild cell lies on both sides of the
		/// corridor (the check PlanChecks makes), longest first per cell
		private static List<(int Cell, int From, int To)> Across(PlanContext ctx, PlanRail r, Vec3[] p, SphereBuckets buckets, PlanCell[] old,
			List<int> parent)
		{
			double offset = Corridor / ctx.Ground.Radius;
			Dictionary<int, (int From, int To)> best = new Dictionary<int, (int, int)>();
			int runCell = -1, runFrom = -1;
			for (int i = 1; i + 1 <= p.Length; i++)
			{
				int cell = -1;
				if (i + 1 < p.Length && Open(r.segs[i - 1]) && Open(r.segs[i]))
				{
					Vec3 t = p[i + 1] - p[i - 1];
					Vec3 side = Cross(p[i], t).Normalised;
					int left = buckets.Nearest((p[i] + side * offset).Normalised);
					int right = buckets.Nearest((p[i] - side * offset).Normalised);
					ClaimKind k = (ClaimKind)old[parent[left]].claim;
					if (left == right && (k == ClaimKind.Farm || k == ClaimKind.Industry || k == ClaimKind.Forest || k == ClaimKind.Wild))
					{
						cell = left;
					}
				}

				if (cell != runCell)
				{
					if (runCell >= 0)
					{
						int to = i - 1;
						if (!best.TryGetValue(runCell, out (int From, int To) had) || to - runFrom > had.To - had.From)
						{
							best[runCell] = (runFrom, to);
						}
					}

					runCell = cell;
					runFrom = i;
				}
			}

			List<(int, int, int)> list = new List<(int, int, int)>();
			List<int> keys = new List<int>(best.Keys);
			keys.Sort();
			foreach (int c in keys)
			{
				list.Add((c, best[c].From, best[c].To));
			}

			return list;
		}

		/// Whether most of a run lies beside an earlier line (a branch running in beside the line it joins): that line
		/// has split the cells there already
		private static bool Alongside(PlanContext ctx, Vec3[] curve, int from, int to, List<Vec3[]> curves, int self)
		{
			double near = Math.Cos(25 / ctx.Ground.Radius);
			int beside = 0;
			for (int i = from; i <= to; i++)
			{
				bool found = false;
				for (int k = 0; k < self && !found; k++)
				{
					foreach (Vec3 q in curves[k])
					{
						if (q.Dot(curve[i]) > near)
						{
							found = true;
							break;
						}
					}
				}

				beside += found ? 1 : 0;
			}

			return beside * 2 > to - from + 1;
		}

		/// Whether either new site would stand within a distance (m) of another cell's site
		private static bool Crowded(List<Vec3> sites, int self, Vec3 a, Vec3 b, double radius, double apart)
		{
			double near = Math.Cos(apart / radius);
			for (int i = 0; i < sites.Count; i++)
			{
				if (i != self && (sites[i].Dot(a) > near || sites[i].Dot(b) > near))
				{
					return true;
				}
			}

			return false;
		}

		/// Whether a point lies on another line's curve (a junction), not at its ends
		private static bool Joins(PlanContext ctx, Vec3 p, List<Vec3[]> curves, int self)
		{
			for (int k = 0; k < curves.Count; k++)
			{
				if (k == self)
				{
					continue;
				}

				Vec3[] c = curves[k];
				for (int i = 3; i < c.Length - 3; i++)
				{
					if (ctx.Metres(c[i], p) < 6)
					{
						return true;
					}
				}
			}

			return false;
		}

		/// The cells again from the new sites: the raster, each changed cell's ground and biome, the neighbours, then
		/// the claims of the changed cells (a settlement keeps both halves, a farm is designated again, the rest grown
		/// again), and the tended edges round them
		private static void Remake(PlanContext ctx, List<Vec3> sites, List<int> parent, HashSet<int> splitCells, out int changed)
		{
			GroundField g = ctx.Ground;
			int w = g.Width, h = g.Height, n = g.Count;
			int count = sites.Count;
			PlanCell[] old = ctx.Cells;
			int oldCount = old.Length;
			SphereBuckets buckets = new SphereBuckets(sites.ToArray(), BiomeCellBuilder.Spacing / g.Radius * 1.5);
			int[] cellOf = new int[n];
			bool[] touched = new bool[count];
			for (int k = 0; k < n; k++)
			{
				cellOf[k] = buckets.Nearest(g.Direction(k));
				if (cellOf[k] != ctx.CellOf[k])
				{
					touched[cellOf[k]] = true;
					touched[ctx.CellOf[k]] = true;
				}
			}

			for (int c = oldCount; c < count; c++)
			{
				touched[c] = true;
			}

			foreach (int c in splitCells)
			{
				touched[c] = true;
			}

			// The new cells, each a copy of the cell it was split from until measured
			PlanCell[] cells = new PlanCell[count];
			Array.Copy(old, cells, oldCount);
			for (int c = oldCount; c < count; c++)
			{
				PlanCell src = old[parent[c]];
				cells[c] = new PlanCell
				{
					id = c,
					province = src.province,
					biome = src.biome,
					band = src.band,
					claim = src.claim,
					owner = src.owner,
					use = src.use,
					ring = src.ring,
				};
			}

			// Each touched cell's ground measured again over its samples
			double[] total = new double[count], landArea = new double[count], lakeArea = new double[count];
			double[] sumH = new double[count], sumS = new double[count], sumW = new double[count], sumIce = new double[count];
			double[,] bands = new double[count, 5];
			int provinceCount = Math.Max(1, g.Provinces.Length);
			double[,] provinces = new double[count, provinceCount];
			float[] peak = new float[count];
			int[] riverSamples = new int[count];
			float[] flow = new float[count];
			for (int c = 0; c < count; c++)
			{
				peak[c] = float.MinValue;
			}

			for (int k = 0; k < n; k++)
			{
				int c = cellOf[k];
				if (!touched[c])
				{
					continue;
				}

				double a = g.AreaOf(k / w);
				total[c] += a;
				if (ctx.Water[k] == 1)
				{
					continue;
				}

				if (ctx.Water[k] == 2)
				{
					lakeArea[c] += a;
				}

				landArea[c] += a;
				sumH[c] += g.Heights[k] * a;
				sumS[c] += ctx.Slope[k] * a;
				sumW[c] += g.Wet[k] / 255.0 * a;
				sumIce[c] += g.Ice[k] / 255.0 * a;
				bands[c, Math.Min(4, (int)g.Band[k])] += a;
				if (ctx.ProvinceOf[k] >= 0)
				{
					provinces[c, ctx.ProvinceOf[k]] += a;
				}

				peak[c] = Math.Max(peak[c], g.Heights[k]);
				if (ctx.Water[k] == 3)
				{
					riverSamples[c]++;
					flow[c] = Math.Max(flow[c], ctx.Flow[k] / 1e6f);
				}
			}

			float[] ice = new float[count];
			for (int c = 0; c < count; c++)
			{
				if (!touched[c])
				{
					continue;
				}

				PlanCell cell = cells[c];
				if (total[c] <= 0)
				{
					// Smaller than a ground sample: the ground of the cell it was split from
					PlanCell from = old[parent[c]];
					cell.x = (float)sites[c].X;
					cell.y = (float)sites[c].Y;
					cell.z = (float)sites[c].Z;
					cell.land = from.land;
					cell.height = from.height;
					cell.peak = from.peak;
					cell.slope = from.slope;
					cell.wetness = from.wetness;
					cell.river = 0;
					cell.flow = 0;
					cell.sea = from.sea;
					cell.lake = from.lake;
					cell.band = from.band;
					cell.province = from.province;
					cell.biome = from.biome;
					continue;
				}

				double land = total[c] > 0 ? landArea[c] / total[c] : 0;
				double la = Math.Max(1e-9, landArea[c]);
				cell.x = (float)sites[c].X;
				cell.y = (float)sites[c].Y;
				cell.z = (float)sites[c].Z;
				cell.land = (float)land;
				cell.height = (float)(sumH[c] / la);
				cell.peak = landArea[c] > 0 ? peak[c] : 0;
				cell.slope = (float)(sumS[c] / la);
				cell.wetness = (float)(sumW[c] / la);
				cell.river = riverSamples[c];
				cell.flow = flow[c];
				cell.sea = land < 0.5 || total[c] <= 0;
				cell.lake = !cell.sea && lakeArea[c] > 0.5 * landArea[c];
				int bestBand = 4;
				double bestBandArea = -1;
				for (int b = 0; b < 5; b++)
				{
					if (bands[c, b] > bestBandArea)
					{
						bestBandArea = bands[c, b];
						bestBand = b;
					}
				}

				cell.band = bestBand;
				double bestProvince = 0;
				int province = -1;
				for (int p = 0; p < g.Provinces.Length; p++)
				{
					if (provinces[c, p] > bestProvince)
					{
						bestProvince = provinces[c, p];
						province = p;
					}
				}

				cell.province = cell.sea ? -1 : province;
				ice[c] = (float)(sumIce[c] / la);
				cell.biome = (int)(cell.sea ? Biome.Sea : cell.lake ? Biome.Lake : Biome.Ice);
				if (cell.Dry)
				{
					cell.biome = (int)BiomeCellBuilder.Pick(cell, ice[c], PlanRandom.Smooth(sites[c], g.Radius, 700, ctx.Seed));
				}
			}

			// Neighbours from the samples, as the cell builder finds them
			HashSet<long> pairs = new HashSet<long>();
			for (int k = 0; k < n; k++)
			{
				for (int d = 0; d < 2; d++)
				{
					int m = WaterBuilder.Neighbour(k, d == 0 ? 0 : 2, w, h);
					if (m >= 0 && cellOf[m] != cellOf[k])
					{
						int a = Math.Min(cellOf[k], cellOf[m]), b = Math.Max(cellOf[k], cellOf[m]);
						pairs.Add((long)a * count + b);
					}
				}
			}

			List<int>[] near = new List<int>[count];
			for (int c = 0; c < count; c++)
			{
				near[c] = new List<int>(7);
			}

			long[] sorted = new long[pairs.Count];
			pairs.CopyTo(sorted);
			Array.Sort(sorted);
			foreach (long p in sorted)
			{
				int a = (int)(p / count), b = (int)(p % count);
				near[a].Add(b);
				near[b].Add(a);
			}

			// A cell smaller than a sample has none from the samples: every site near it counts
			for (int c = 0; c < count; c++)
			{
				if (total[c] > 0 || !touched[c])
				{
					continue;
				}

				double reach = Math.Cos(120 / g.Radius);
				for (int m = 0; m < count; m++)
				{
					if (m != c && sites[m].Dot(sites[c]) > reach && !near[c].Contains(m))
					{
						near[c].Add(m);
						near[m].Add(c);
					}
				}
			}

			for (int c = 0; c < count; c++)
			{
				near[c].Sort();
				cells[c].neighbours = near[c].ToArray();
			}

			// The coast, and the mangroves that stand on it, for the touched cells
			for (int c = 0; c < count; c++)
			{
				if (!touched[c] || !cells[c].Dry)
				{
					continue;
				}

				PlanCell cell = cells[c];
				cell.coast = false;
				foreach (int m in cell.neighbours)
				{
					cell.coast |= cells[m].sea;
				}

				if (cell.coast && cell.band == 0 && cell.height < 12 && cell.wetness > 0.55 && cell.slope < 10)
				{
					cell.biome = (int)Biome.Mangrove;
				}
				else if (cell.biome == (int)Biome.Mangrove && !cell.coast)
				{
					cell.biome = (int)Biome.Rainforest;
				}
			}

			ctx.Plan.cells = cells;
			ctx.CellOf = cellOf;
			ctx.Sites = sites.ToArray();
			ctx.Claims = new ClaimsMap(cells);
			Reclaim(ctx, touched, parent, oldCount);
			Edges(ctx, touched, splitCells);

			foreach (PlanProvince p in ctx.Plan.provinces)
			{
				p.cells = 0;
			}

			foreach (PlanCell cell in cells)
			{
				if (cell.Dry && cell.province >= 0)
				{
					ctx.Plan.provinces[cell.province].cells++;
				}
			}

			changed = 0;
			foreach (bool t in touched)
			{
				changed += t ? 1 : 0;
			}
		}

		/// The claims of the touched cells made again from what their parent cell was
		private static void Reclaim(PlanContext ctx, bool[] touched, List<int> parent, int oldCount)
		{
			PlanCell[] cells = ctx.Cells;
			PlanSettlement[] settlements = ctx.Plan.settlements;
			// What each old cell was, before any is claimed again
			(int Claim, int Use, int Owner, int Ring)[] was = new (int, int, int, int)[oldCount];
			for (int c = 0; c < oldCount; c++)
			{
				was[c] = (cells[c].claim, cells[c].use, cells[c].owner, cells[c].ring);
			}

			Dictionary<int, List<int>> extra = new Dictionary<int, List<int>>();
			for (int c = 0; c < cells.Length; c++)
			{
				if (!touched[c])
				{
					continue;
				}

				PlanCell cell = cells[c];
				bool fresh = c >= oldCount;
				(int Claim, int Use, int Owner, int Ring) src = was[parent[c]];
				ClaimKind kind = (ClaimKind)src.Claim;
				if (kind == ClaimKind.Settlement && (cell.Dry || !fresh))
				{
					Set(cell, ClaimKind.Settlement, (Use)src.Use, src.Owner, 0);
					if (fresh)
					{
						if (!extra.TryGetValue(src.Owner, out List<int> list))
						{
							list = new List<int>();
							extra[src.Owner] = list;
						}

						list.Add(c);
					}

					continue;
				}

				if (!cell.Dry)
				{
					Set(cell, ClaimKind.Water, cell.sea ? Use.Sea : Use.Lake, -1, 0);
					continue;
				}

				Biome biome = (Biome)cell.biome;
				bool farmable = biome != Biome.Ice && biome != Biome.Mountain;
				if ((kind == ClaimKind.Industry || kind == ClaimKind.Ancient) && !fresh)
				{
					continue;
				}

				if ((kind == ClaimKind.Farm || kind == ClaimKind.Industry) && src.Owner >= 0 && src.Ring > 0 && farmable)
				{
					PlanSettlement owner = settlements[src.Owner];
					Set(cell, ClaimKind.Farm, FarmBuilder.Designate(ctx, cell, owner, src.Ring), owner.id, src.Ring);
					continue;
				}

				string province = cell.province >= 0 ? ctx.Plan.provinces[cell.province].name : "";
				double noise = PlanRandom.Smooth(cell.Direction, ctx.Ground.Radius, 400, ctx.Seed + 3);
				Use use = ForestBuilder.Cover(biome, province, noise, cell.band);
				bool wood = use >= Use.Rainforest && use <= Use.BirchWood;
				Set(cell, wood ? ClaimKind.Forest : ClaimKind.Wild, use, -1, 0);
			}

			foreach (PlanSettlement s in settlements)
			{
				if (!extra.TryGetValue(s.id, out List<int> list))
				{
					continue;
				}

				List<int> all = new List<int>(s.cells);
				all.AddRange(list);
				s.cells = all.ToArray();
				s.railCells = list.ToArray();
			}

			// A settlement the line's split cells have come between takes the cells that join it up again
			foreach (PlanSettlement s in settlements)
			{
				for (int round = 0; round < 4 && !Joined(cells, s.cells); round++)
				{
					int best = -1, bestTouch = 1;
					for (int c = 0; c < cells.Length; c++)
					{
						if (!touched[c] || !cells[c].Dry || cells[c].claim == (int)ClaimKind.Settlement)
						{
							continue;
						}

						int touch = 0;
						foreach (int m in cells[c].neighbours)
						{
							touch += Array.IndexOf(s.cells, m) >= 0 ? 1 : 0;
						}

						if (touch > bestTouch)
						{
							best = c;
							bestTouch = touch;
						}
					}

					if (best < 0)
					{
						break;
					}

					Set(cells[best], ClaimKind.Settlement, (Use)cells[s.cells[0]].use, s.id, 0);
					List<int> all = new List<int>(s.cells) { best };
					s.cells = all.ToArray();
					List<int> gained = new List<int>(s.railCells) { best };
					s.railCells = gained.ToArray();
				}
			}
		}

		/// Whether a group of cells is joined up through its neighbours
		public static bool Joined(PlanCell[] cells, int[] group)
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

		private static void Set(PlanCell cell, ClaimKind kind, Use use, int owner, int ring)
		{
			cell.claim = (int)kind;
			cell.use = (int)use;
			cell.owner = owner;
			cell.ring = ring;
		}

		/// Tended edges again round the touched cells: a wood or wild cell beside fields, a settlement or a site, or
		/// along the line (a lineside kept like a ride)
		private static void Edges(PlanContext ctx, bool[] touched, HashSet<int> splitCells)
		{
			PlanCell[] cells = ctx.Cells;
			HashSet<int> near = new HashSet<int>();
			for (int c = 0; c < cells.Length; c++)
			{
				if (!touched[c])
				{
					continue;
				}

				near.Add(c);
				foreach (int m in cells[c].neighbours)
				{
					near.Add(m);
				}
			}

			foreach (int c in near)
			{
				PlanCell cell = cells[c];
				if (cell.claim != (int)ClaimKind.Forest && cell.claim != (int)ClaimKind.Wild)
				{
					cell.edge = false;
					continue;
				}

				bool edge = splitCells.Contains(c);
				foreach (int m in cell.neighbours)
				{
					ClaimKind k = (ClaimKind)cells[m].claim;
					if (k == ClaimKind.Settlement || k == ClaimKind.Farm || k == ClaimKind.Ancient || (k == ClaimKind.Industry && cells[m].Dry))
					{
						edge = true;
					}
				}

				cell.edge = edge;
			}
		}
	}
}
