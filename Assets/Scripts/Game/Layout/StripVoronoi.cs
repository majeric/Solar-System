using System.Collections.Generic;
using FairWeather;
using UnityEngine;

namespace Layout
{
	/// A ring's cells: an exact Voronoi over the strip, closed round the ring. The spine's own row of seeds, even and
	/// pinned to the middle, makes a row of cells holding the river, and the land's seeds are kept far enough off it
	/// that no land cell reaches the water; so the river needs no cutting and cells stay whole. Each cell
	/// is cut from the unrolled chart by the half-planes nearer it than every other seed, the nearest way round.
	/// Everything else in the layout expects a closed surface, with three cells at every corner and a neighbour across
	/// every edge. So each wall is one more cell, a cap whose corners run all the way round the ring, which makes the
	/// strip the same shape as a sphere. The two caps are the last two cells: nothing stands in them, and CellAt never
	/// finds them on the floor, as their seeds lie out past the walls.
	public static class StripVoronoi
	{
		/// The start polygon's two sides that aren't walls: every cell must lose them
		private const int LeftSide = -1;
		private const int RightSide = -2;

		/// How near the land's seeds come to the spine, in cells; small cells keep further off (see OffSpine)
		private const double LandOffSpine = 0.93;

		/// How near the walls the land's seeds come, in cells
		private const double LandOffWall = 0.12;

		/// The least a seed is nudged, in cells: with none, the spine's seeds and the first land rows can stand four on a
		/// circle, and a corner must have three cells
		private const double LeastNudge = 0.01;

		public static int SouthCap(WorldCells cells) => cells.Count - 2;

		public static int NorthCap(WorldCells cells) => cells.Count - 1;

		public static WorldCells Make(RingStrip space, CellSettings settings)
		{
			List<double> s = new List<double>();
			List<double> a = new List<double>();
			int spine = Seeds(space, settings, s, a);
			for (int pass = 0; pass < settings.Relaxation; pass++)
			{
				Relax(space, settings, s, a, spine);
			}
			return Build(space, settings, s, a);
		}

		/// The spine's even row, then rows of land each side, staggered and nudged at random. Returns how many are the
		/// spine's
		private static int Seeds(RingStrip space, CellSettings settings, List<double> s, List<double> a)
		{
			double size = settings.Size;
			int columns = Mathf.Max(8, Mathf.RoundToInt((float)(space.Length / size)));
			double step = (double)space.Length / columns;
			for (int i = 0; i < columns; i++)
			{
				s.Add(i * step);
				a.Add(0);
			}

			System.Random random = new System.Random(settings.Seed);
			double rowStep = size * 0.87;
			double least = OffSpine(space, size, step);
			double last = space.HalfWidth - size * LandOffWall;
			foreach (int side in new[] { -1, 1 })
			{
				int row = 0;
				for (double across = size; across <= last; across += rowStep, row++)
				{
					for (int i = 0; i < columns; i++)
					{
						double angle = random.NextDouble() * 2 * System.Math.PI;
						double reach = size * System.Math.Max(settings.Irregularity * System.Math.Sqrt(random.NextDouble()), LeastNudge);
						s.Add((i + 0.5 * (row % 2)) * step + System.Math.Cos(angle) * reach);
						a.Add(side * Clamp(across + System.Math.Sin(angle) * reach, space, size, least));
					}
				}
			}
			return columns;
		}

		/// How far across land seeds keep from the spine: a cell's width, or for small cells far enough that the edge between
		/// a land seed and the spine seed furthest along from it still clears the water
		private static double OffSpine(RingStrip space, double size, double step)
		{
			double canal = space.CanalHalfWidth;
			double half = step / 2;
			return System.Math.Max(size * LandOffSpine, canal + System.Math.Sqrt(half * half + canal * canal));
		}

		/// A land seed's distance across from the spine, kept off it and off the wall
		private static double Clamp(double across, RingStrip space, double size, double least)
		{
			return System.Math.Min(System.Math.Max(across, least), space.HalfWidth - size * LandOffWall);
		}

		/// Moves each land seed to its cell's centre (Lloyd's); the spine's stay put
		private static void Relax(RingStrip space, CellSettings settings, List<double> s, List<double> a, int spine)
		{
			double least = OffSpine(space, settings.Size, (double)space.Length / spine);
			double[] newS = s.ToArray();
			double[] newA = a.ToArray();
			for (int c = spine; c < s.Count; c++)
			{
				List<(double u, double v, int line)> polygon = Cut(space, s, a, c, s.Count, s.Count + 1);
				double area = 0, u = 0, v = 0;
				for (int k = 0; k < polygon.Count; k++)
				{
					(double u, double v, int line) p = polygon[k];
					(double u, double v, int line) q = polygon[(k + 1) % polygon.Count];
					double cross = p.u * q.v - q.u * p.v;
					area += cross;
					u += (p.u + q.u) * cross;
					v += (p.v + q.v) * cross;
				}
				newS[c] = s[c] + u / (3 * area);
				double across = v / (3 * area);
				newA[c] = System.Math.Sign(a[c]) * Clamp(System.Math.Abs(across), space, settings.Size, least);
			}
			for (int c = spine; c < s.Count; c++)
			{
				s[c] = newS[c];
				a[c] = newA[c];
			}
		}

		/// One cell, cut from the whole floor by each other seed's half-plane. Vertices run counter-clockwise seen from
		/// above the floor, each with the cell across its outgoing edge; u is along the ring from the cell's seed, v across
		private static List<(double u, double v, int line)> Cut(RingStrip space, List<double> s, List<double> a, int cell, int southCap, int northCap)
		{
			double length = space.Length;
			double half = length / 4;
			double low = -space.HalfWidth;
			double high = space.HalfWidth;
			List<(double u, double v, int line)> polygon = new List<(double, double, int)>
			{
				(-half, low, southCap), (half, low, RightSide), (half, high, northCap), (-half, high, LeftSide),
			};
			List<(double u, double v, int line)> next = new List<(double, double, int)>();
			for (int other = 0; other < s.Count; other++)
			{
				if (other == cell)
				{
					continue;
				}
				// Nearer this seed than the other: m · p <= m · halfway, with m the other less this one
				double mu = s[other] - s[cell];
				mu -= length * System.Math.Round(mu / length);
				double mv = a[other] - a[cell];
				double limit = mu * mu / 2 + mv * (a[other] + a[cell]) / 2;
				next.Clear();
				for (int k = 0; k < polygon.Count; k++)
				{
					(double u, double v, int line) p = polygon[k];
					(double u, double v, int line) q = polygon[(k + 1) % polygon.Count];
					double fp = mu * p.u + mv * p.v - limit;
					double fq = mu * q.u + mv * q.v - limit;
					bool inP = fp <= 0;
					bool inQ = fq <= 0;
					if (inP)
					{
						next.Add(p);
					}
					if (inP != inQ)
					{
						double t = fp / (fp - fq);
						(double u, double v) hit = (p.u + (q.u - p.u) * t, p.v + (q.v - p.v) * t);
						// Leaving: the new vertex's edge runs along the cut; entering: along the edge it came in on
						next.Add(inP ? (hit.u, hit.v, other) : (hit.u, hit.v, p.line));
					}
				}
				(polygon, next) = (next, polygon);
			}
			return polygon;
		}

		private static WorldCells Build(RingStrip space, CellSettings settings, List<double> s, List<double> a)
		{
			int floor = s.Count;
			int southCap = floor;
			int northCap = floor + 1;
			int count = floor + 2;
			List<int>[] cellCorners = new List<int>[count];
			List<int>[] neighbours = new List<int>[count];
			Dictionary<long, int> cornerOf = new Dictionary<long, int>();
			List<Vector3> corners = new List<Vector3>();
			List<(double along, int cell, int corner)> south = new List<(double, int, int)>();
			List<(double along, int cell, int corner)> north = new List<(double, int, int)>();
			for (int c = 0; c < floor; c++)
			{
				List<(double u, double v, int line)> polygon = Cut(space, s, a, c, southCap, northCap);
				cellCorners[c] = new List<int>(polygon.Count);
				neighbours[c] = new List<int>(polygon.Count);
				for (int k = 0; k < polygon.Count; k++)
				{
					(double u, double v, int line) p = polygon[k];
					int before = polygon[(k + polygon.Count - 1) % polygon.Count].line;
					if (before < 0 || p.line < 0)
					{
						throw new System.InvalidOperationException($"cell {c} did not close");
					}
					long key = Key(c, before, p.line);
					if (!cornerOf.TryGetValue(key, out int corner))
					{
						corner = corners.Count;
						cornerOf[key] = corner;
						corners.Add(space.ToLocal(space.Wrap((float)(s[c] + p.u)), (float)p.v, 0));
					}
					cellCorners[c].Add(corner);
					neighbours[c].Add(p.line);
				}

				// A wall edge's far end is the corner its cap goes from, as the cap runs the wall the other way
				for (int k = 0; k < polygon.Count; k++)
				{
					int line = polygon[k].line;
					if (line == southCap || line == northCap)
					{
						int end = (k + 1) % polygon.Count;
						double along = System.Math.IEEERemainder(s[c] + polygon[end].u, space.Length);
						(line == southCap ? south : north).Add((along, c, cellCorners[c][end]));
					}
				}
			}

			south.Sort((x, y) => y.along.CompareTo(x.along));
			north.Sort((x, y) => x.along.CompareTo(y.along));
			Cap(south, southCap, cellCorners, neighbours);
			Cap(north, northCap, cellCorners, neighbours);

			Vector3[] seeds = new Vector3[count];
			for (int c = 0; c < floor; c++)
			{
				seeds[c] = space.ToLocal(space.Wrap((float)s[c]), (float)a[c], 0);
			}
			float beyond = space.HalfWidth + 2 * settings.Size;
			seeds[southCap] = space.ToLocal(0, -beyond, 0);
			seeds[northCap] = space.ToLocal(0, beyond, 0);

			int[] start = new int[count + 1];
			for (int c = 0; c < count; c++)
			{
				start[c + 1] = start[c] + cellCorners[c].Count;
			}
			int[] flatCorners = new int[start[count]];
			int[] flatNeighbours = new int[start[count]];
			for (int c = 0; c < count; c++)
			{
				cellCorners[c].CopyTo(flatCorners, start[c]);
				neighbours[c].CopyTo(flatNeighbours, start[c]);
			}
			return new WorldCells(settings, seeds, corners.ToArray(), start, flatCorners, flatNeighbours) { Surface = new StripSurface(space) };
		}

		private static void Cap(List<(double along, int cell, int corner)> wall, int cap, List<int>[] cellCorners, List<int>[] neighbours)
		{
			cellCorners[cap] = new List<int>(wall.Count);
			neighbours[cap] = new List<int>(wall.Count);
			foreach ((double _, int cell, int corner) in wall)
			{
				cellCorners[cap].Add(corner);
				neighbours[cap].Add(cell);
			}
		}

		/// A corner's name: its three cells, in any order
		private static long Key(int a, int b, int c)
		{
			if (a > b)
			{
				(a, b) = (b, a);
			}
			if (b > c)
			{
				(b, c) = (c, b);
			}
			if (a > b)
			{
				(a, b) = (b, a);
			}
			return ((long)a << 42) | ((long)b << 21) | (long)c;
		}
	}
}
