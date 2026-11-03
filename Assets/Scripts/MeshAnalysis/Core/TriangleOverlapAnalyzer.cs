using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

namespace Heliopause.MeshAnalysis
{
	/// Finds triangle pairs that may Z-fight. Each triangle's box, grown by the distance tolerance, is looked up in a BVH of all
	/// the boxes, so only neighbours are compared, never every pair. A pair whose planes are within the angle tolerance is
	/// projected into the first one's plane, the second clipped by the first, and the overlap's area and the gap across it
	/// measured; a pair at a steeper angle is tested for crossing, and kept if the crossing is shallow. Touching along an edge
	/// or at a corner gives no area and no crossing, so neighbours in a mesh never count. Plain C# with no Unity types, run on
	/// worker threads, so it can be tested and the editor stays free while it works
	public static class TriangleOverlapAnalyzer
	{
		/// Below this share of its longest edge squared, a triangle has no area worth a plane
		private const double DegenerateShare = 1e-9;

		private const int ProgressStep = 256;

		private sealed class Prepared
		{
			public Double3[] Normal, Min, Max;
			public double[] Plane, Area, Facing;
			public bool[] Degenerate;
		}

		/// One worker thread's lists and buffers, so the comparisons allocate nothing
		private sealed class Worker
		{
			public readonly List<ZFightingConflict> Conflicts = new List<ZFightingConflict>();
			public readonly List<int> Candidates = new List<int>();
			public readonly Stack<int> Stack = new Stack<int>();
			public readonly double[] X1 = new double[16], Y1 = new double[16], X2 = new double[16], Y2 = new double[16];
			public int Pairs;
		}

		public static ZFightingReport Analyze(TriangleSet set, ZFightingSettings settings, ZFightingProgress progress = null, CancellationToken token = default)
		{
			Stopwatch watch = Stopwatch.StartNew();
			progress ??= new ZFightingProgress();
			int count = set.Count;
			ZFightingReport report = new ZFightingReport { Settings = settings.Copy(), Triangles = count };

			progress.Phase = "Preparing triangles";
			progress.Total = count;
			Prepared prepared = Prepare(set);
			foreach (bool degenerate in prepared.Degenerate)
			{
				if (degenerate)
				{
					report.Degenerate++;
				}
			}

			token.ThrowIfCancellationRequested();
			progress.Phase = "Building the spatial index";
			TriangleSpatialIndex index = new TriangleSpatialIndex(prepared.Min, prepared.Max, prepared.Degenerate);

			progress.Phase = "Comparing neighbouring triangles";
			progress.Done = 0;
			double grow = settings.DistanceTolerance + settings.DuplicateTolerance;
			Double3 margin = new Double3(grow, grow, grow);
			object merge = new object();
			ParallelOptions options = new ParallelOptions { CancellationToken = token };
			Parallel.For(0, count, options, () => new Worker(), (i, _, worker) =>
			{
				if ((i % ProgressStep) == 0)
				{
					Interlocked.Add(ref progress.Done, ProgressStep);
				}

				if (prepared.Degenerate[i])
				{
					return worker;
				}

				worker.Candidates.Clear();
				index.Query(prepared.Min[i] - margin, prepared.Max[i] + margin, worker.Candidates, worker.Stack);
				foreach (int j in worker.Candidates)
				{
					if (j <= i || (!settings.CrossMesh && set.Source(i) != set.Source(j)))
					{
						continue;
					}

					worker.Pairs++;
					if (Compare(set, prepared, i, j, settings, worker, out ZFightingConflict conflict))
					{
						worker.Conflicts.Add(conflict);
					}
				}

				return worker;
			}, worker =>
			{
				lock (merge)
				{
					report.Conflicts.AddRange(worker.Conflicts);
					report.CandidatePairs += worker.Pairs;
				}
			});

			// Threads finish in any order: sorted, the same input always gives the same report
			report.Conflicts.Sort((x, y) => x.TriangleA != y.TriangleA ? x.TriangleA.CompareTo(y.TriangleA) : x.TriangleB.CompareTo(y.TriangleB));
			if (report.Conflicts.Count > settings.MaxConflicts)
			{
				report.Dropped = report.Conflicts.Count - settings.MaxConflicts;
				report.Conflicts.RemoveRange(settings.MaxConflicts, report.Dropped);
			}

			progress.Phase = "Grouping";
			report.Group(set);
			progress.Done = count;
			report.Seconds = watch.Elapsed.TotalSeconds;
			return report;
		}

		private static Prepared Prepare(TriangleSet set)
		{
			int count = set.Count;
			Prepared p = new Prepared
			{
				Normal = new Double3[count], Min = new Double3[count], Max = new Double3[count], Plane = new double[count], Area = new double[count],
				Facing = new double[count], Degenerate = new bool[count]
			};
			for (int t = 0; t < count; t++)
			{
				Double3 a = set.Corner(t, 0), b = set.Corner(t, 1), c = set.Corner(t, 2);
				Double3 cross = Double3.Cross(b - a, c - a);
				double length = cross.Length;
				double longest = Math.Max((b - a).SqrLength, Math.Max((c - b).SqrLength, (a - c).SqrLength));
				p.Min[t] = Double3.Min(a, Double3.Min(b, c));
				p.Max[t] = Double3.Max(a, Double3.Max(b, c));
				p.Degenerate[t] = !(length > DegenerateShare * longest) || double.IsNaN(length) || double.IsInfinity(length);
				if (p.Degenerate[t])
				{
					continue;
				}

				p.Normal[t] = cross / length;
				p.Plane[t] = Double3.Dot(p.Normal[t], a);
				p.Area[t] = length * 0.5;
				p.Facing[t] = set.Sources[set.Source(t)].Mirrored ? -1 : 1;
			}

			return p;
		}

		private static bool Compare(TriangleSet set, Prepared p, int a, int b, ZFightingSettings s, Worker w, out ZFightingConflict conflict)
		{
			conflict = default;
			double dot = Double3.Dot(p.Normal[a], p.Normal[b]);
			double angle = Math.Acos(Math.Min(1, Math.Abs(dot))) * 180 / Math.PI;
			bool opposite = dot * p.Facing[a] * p.Facing[b] < 0;
			if (angle <= s.AngleTolerance)
			{
				return Coplanar(set, p, a, b, s, w, angle, opposite, out conflict);
			}

			return s.Intersections && Crossing(set, p, a, b, s, angle, opposite, out conflict);
		}

		/// Two almost parallel triangles: the overlap of their outlines in the first one's plane, and the gap across it
		private static bool Coplanar(TriangleSet set, Prepared p, int a, int b, ZFightingSettings s, Worker w, double angle, bool opposite, out ZFightingConflict conflict)
		{
			conflict = default;
			Double3 n = p.Normal[a];
			double low = double.MaxValue, high = double.MinValue;
			for (int k = 0; k < 3; k++)
			{
				double d = Double3.Dot(n, set.Corner(b, k)) - p.Plane[a];
				low = Math.Min(low, d);
				high = Math.Max(high, d);
			}

			if (low > s.DistanceTolerance || high < -s.DistanceTolerance)
			{
				return false;
			}

			bool duplicate = Matches(set, a, b, s.DuplicateTolerance) && Matches(set, b, a, s.DuplicateTolerance);

			// Into 2D in a's plane, from a's first corner so far-off positions keep their precision; a counter-clockwise
			Double3 origin = set.Corner(a, 0);
			Double3 u = (Math.Abs(n.X) < 0.9 ? Double3.Cross(n, new Double3(1, 0, 0)) : Double3.Cross(n, new Double3(0, 1, 0))).Normalized;
			Double3 v = Double3.Cross(n, u);
			double ax0 = 0, ay0 = 0;
			Double3 a1 = set.Corner(a, 1) - origin, a2 = set.Corner(a, 2) - origin;
			double ax1 = Double3.Dot(a1, u), ay1 = Double3.Dot(a1, v), ax2 = Double3.Dot(a2, u), ay2 = Double3.Dot(a2, v);
			if ((ax1 - ax0) * (ay2 - ay0) - (ay1 - ay0) * (ax2 - ax0) < 0)
			{
				(ax1, ax2) = (ax2, ax1);
				(ay1, ay2) = (ay2, ay1);
			}

			for (int k = 0; k < 3; k++)
			{
				Double3 corner = set.Corner(b, k) - origin;
				w.X1[k] = Double3.Dot(corner, u);
				w.Y1[k] = Double3.Dot(corner, v);
			}

			int points = Clip(w.X1, w.Y1, 3, w.X2, w.Y2, ax0, ay0, ax1, ay1);
			points = Clip(w.X2, w.Y2, points, w.X1, w.Y1, ax1, ay1, ax2, ay2);
			points = Clip(w.X1, w.Y1, points, w.X2, w.Y2, ax2, ay2, ax0, ay0);
			if (points < 3)
			{
				return false;
			}

			// Area and centre of the overlap (in X2, Y2)
			double area2 = 0, cx = 0, cy = 0;
			for (int k = 0; k < points; k++)
			{
				int next = (k + 1) % points;
				double cross = w.X2[k] * w.Y2[next] - w.X2[next] * w.Y2[k];
				area2 += cross;
				cx += (w.X2[k] + w.X2[next]) * cross;
				cy += (w.Y2[k] + w.Y2[next]) * cross;
			}

			double area = Math.Abs(area2) * 0.5;
			if (area < s.MinimumArea || area2 == 0)
			{
				return false;
			}

			cx /= 3 * area2;
			cy /= 3 * area2;

			// The gap from a to b along a's normal, at each corner of the overlap
			Double3 nb = p.Normal[b];
			double along = Double3.Dot(nb, n);
			double gap = 0;
			for (int k = 0; k < points; k++)
			{
				Double3 point = origin + u * w.X2[k] + v * w.Y2[k];
				gap += Math.Abs((p.Plane[b] - Double3.Dot(nb, point)) / along);
			}

			gap /= points;
			if (gap > s.DistanceTolerance)
			{
				return false;
			}

			ConflictKind kind = duplicate ? ConflictKind.Duplicate
				: opposite ? ConflictKind.BackToBack
				: gap <= s.CoplanarTolerance ? ConflictKind.CoplanarOverlap
				: ConflictKind.NearlyCoplanar;
			conflict = new ZFightingConflict
			{
				TriangleA = a, TriangleB = b, Kind = kind, Position = origin + u * cx + v * cy, Area = area, Separation = gap, AngleDegrees = angle,
				OppositeFacing = opposite
			};
			return true;
		}

		/// Every corner of a within tolerance of some corner of b
		private static bool Matches(TriangleSet set, int a, int b, double tolerance)
		{
			double squared = tolerance * tolerance;
			for (int i = 0; i < 3; i++)
			{
				bool found = false;
				for (int j = 0; j < 3 && !found; j++)
				{
					found = (set.Corner(a, i) - set.Corner(b, j)).SqrLength <= squared;
				}

				if (!found)
				{
					return false;
				}
			}

			return true;
		}

		/// Sutherland-Hodgman: the polygon in (inX, inY) kept to the left of the edge from p to q, into (outX, outY)
		private static int Clip(double[] inX, double[] inY, int count, double[] outX, double[] outY, double px, double py, double qx, double qy)
		{
			int kept = 0;
			if (count == 0)
			{
				return 0;
			}

			double ex = qx - px, ey = qy - py;
			double sx = inX[count - 1], sy = inY[count - 1];
			double sSide = ex * (sy - py) - ey * (sx - px);
			for (int k = 0; k < count; k++)
			{
				double x = inX[k], y = inY[k];
				double side = ex * (y - py) - ey * (x - px);
				if (side >= 0)
				{
					if (sSide < 0)
					{
						double t = sSide / (sSide - side);
						outX[kept] = sx + (x - sx) * t;
						outY[kept++] = sy + (y - sy) * t;
					}

					outX[kept] = x;
					outY[kept++] = y;
				}
				else if (sSide >= 0)
				{
					double t = sSide / (sSide - side);
					outX[kept] = sx + (x - sx) * t;
					outY[kept++] = sy + (y - sy) * t;
				}

				sx = x;
				sy = y;
				sSide = side;
			}

			return kept;
		}

		/// Two triangles at an angle: where they cross, if they do and share no corner
		private static bool Crossing(TriangleSet set, Prepared p, int a, int b, ZFightingSettings s, double angle, bool opposite, out ZFightingConflict conflict)
		{
			conflict = default;
			double squared = s.DuplicateTolerance * s.DuplicateTolerance;
			for (int i = 0; i < 3; i++)
			{
				for (int j = 0; j < 3; j++)
				{
					if ((set.Corner(a, i) - set.Corner(b, j)).SqrLength <= squared)
					{
						return false;
					}
				}
			}

			ConflictKind kind = angle <= s.ShallowAngle ? ConflictKind.ShallowIntersection : ConflictKind.Intersection;
			if (kind == ConflictKind.Intersection && !s.OrdinaryIntersections)
			{
				return false;
			}

			Double3 direction = Double3.Cross(p.Normal[a], p.Normal[b]).Normalized;
			if (!Span(set, b, a, p, direction, s.DuplicateTolerance, out double aLow, out double aHigh, out Double3 aLowPoint, out Double3 aHighPoint)
				|| !Span(set, a, b, p, direction, s.DuplicateTolerance, out double bLow, out double bHigh, out Double3 bLowPoint, out Double3 bHighPoint))
			{
				return false;
			}

			double low = Math.Max(aLow, bLow), high = Math.Min(aHigh, bHigh);
			if (high - low <= s.DuplicateTolerance)
			{
				return false;
			}

			Double3 start = aLow >= bLow ? aLowPoint : bLowPoint;
			Double3 end = aHigh <= bHigh ? aHighPoint : bHighPoint;
			conflict = new ZFightingConflict
			{
				TriangleA = a, TriangleB = b, Kind = kind, Position = (start + end) * 0.5, AngleDegrees = angle, Length = high - low, OppositeFacing = opposite
			};
			return true;
		}

		/// Where triangle t meets the plane of triangle other: its extent along the crossing line's direction
		private static bool Span(TriangleSet set, int other, int t, Prepared p, Double3 direction, double tolerance, out double low, out double high, out Double3 lowPoint, out Double3 highPoint)
		{
			double min = double.MaxValue, max = double.MinValue;
			Double3 minPoint = Double3.Zero, maxPoint = Double3.Zero;
			bool any = false;
			Double3 n = p.Normal[other];
			double plane = p.Plane[other];
			double[] d = { Double3.Dot(n, set.Corner(t, 0)) - plane, Double3.Dot(n, set.Corner(t, 1)) - plane, Double3.Dot(n, set.Corner(t, 2)) - plane };
			bool above = d[0] > tolerance && d[1] > tolerance && d[2] > tolerance;
			bool below = d[0] < -tolerance && d[1] < -tolerance && d[2] < -tolerance;
			if (!above && !below)
			{
				for (int k = 0; k < 3; k++)
				{
					int next = (k + 1) % 3;
					Double3 from = set.Corner(t, k), to = set.Corner(t, next);
					if (Math.Abs(d[k]) <= tolerance)
					{
						Take(from);
					}

					if ((d[k] < -tolerance && d[next] > tolerance) || (d[k] > tolerance && d[next] < -tolerance))
					{
						Take(from + (to - from) * (d[k] / (d[k] - d[next])));
					}
				}
			}

			low = min;
			high = max;
			lowPoint = minPoint;
			highPoint = maxPoint;
			return any;

			void Take(Double3 point)
			{
				double along = Double3.Dot(point, direction);
				if (along < min)
				{
					min = along;
					minPoint = point;
				}

				if (along > max)
				{
					max = along;
					maxPoint = point;
				}

				any = true;
			}
		}
	}
}
