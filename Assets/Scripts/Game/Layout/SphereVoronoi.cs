using System.Collections.Generic;
using UnityEngine;

namespace Layout
{
	/// A planet's cells: seeds spread evenly over the sphere (a Fibonacci lattice, as many as the cell size asks for),
	/// each nudged at random by the irregularity, then relaxed toward their cells' centres (Lloyd's), and the exact
	/// spherical Voronoi cells round them. Each cell is cut out on its own tangent plane (the gnomonic view, where the
	/// sphere's great circles are straight lines) by the planes halfway to its nearby seeds; each corner is then worked
	/// out once from the three seeds it is equally far from, so neighbours share their corners exactly.
	public static class SphereVoronoi
	{
		private static readonly double GoldenAngle = System.Math.PI * (3 - System.Math.Sqrt(5));

		public static WorldCells Make(float radius, CellSettings settings)
		{
			double area = 4 * System.Math.PI * radius * radius;
			int count = Mathf.Max(8, (int)System.Math.Round(area / ((double)settings.Size * settings.Size)));
			double spacing = settings.Size / (double)radius;
			Vector3[] seeds = Lattice(count, spacing, settings);
			for (int pass = 0; pass < settings.Relaxation; pass++)
			{
				seeds = Centres(Build(seeds, spacing, 1, settings));
			}
			return Build(seeds, spacing, radius, settings);
		}

		/// The Fibonacci lattice, each point moved at random up to the irregularity times the spacing
		private static Vector3[] Lattice(int count, double spacing, CellSettings settings)
		{
			System.Random random = new System.Random(settings.Seed);
			Vector3[] seeds = new Vector3[count];
			for (int i = 0; i < count; i++)
			{
				double y = 1 - 2 * (i + 0.5) / count;
				double across = System.Math.Sqrt(1 - y * y);
				double turn = i * GoldenAngle;
				Vector3 d = new Vector3((float)(System.Math.Cos(turn) * across), (float)y, (float)(System.Math.Sin(turn) * across));
				Tangents(d, out Vector3 e1, out Vector3 e2);
				double angle = random.NextDouble() * 2 * System.Math.PI;
				double reach = settings.Irregularity * spacing * System.Math.Sqrt(random.NextDouble());
				seeds[i] = (d + (float)(System.Math.Cos(angle) * reach) * e1 + (float)(System.Math.Sin(angle) * reach) * e2).normalized;
			}
			return seeds;
		}

		/// Each cell's centre of area on the sphere
		private static Vector3[] Centres(WorldCells cells)
		{
			Vector3[] centres = new Vector3[cells.Count];
			for (int c = 0; c < cells.Count; c++)
			{
				Vector3 seed = cells.Seeds[c];
				int corners = cells.CornerCount(c);
				Vector3 sum = Vector3.zero;
				for (int k = 0; k < corners; k++)
				{
					Vector3 a = cells.Corner(c, k);
					Vector3 b = cells.Corner(c, (k + 1) % corners);
					float area = Vector3.Cross(a - seed, b - seed).magnitude;
					sum += area * (seed + a + b);
				}
				centres[c] = sum.sqrMagnitude > 0 ? sum.normalized : seed;
			}
			return centres;
		}

		/// The Voronoi cells round unit seeds, on a sphere of the radius
		public static WorldCells Build(Vector3[] seeds, double spacing, float radius, CellSettings settings)
		{
			SeedIndex index = new SeedIndex(seeds, (float)(spacing * 2));
			List<long>[] cellTriples = new List<long>[seeds.Length];
			List<int>[] cellNeighbours = new List<int>[seeds.Length];
			System.Threading.Tasks.Parallel.For(0, seeds.Length, () => new List<int>(), (i, _, near) =>
			{
				double reach = spacing * 4;
				for (int attempt = 0; attempt < 4; attempt++, reach *= 2)
				{
					if (Cut(seeds, index, i, reach, near, out cellTriples[i], out cellNeighbours[i]))
					{
						return near;
					}
				}
				throw new System.InvalidOperationException($"cell {i} would not close");
			}, _ => { });

			// Number the corners: one per set of three seeds, placed equally far from all three
			Dictionary<long, int> cornerOf = new Dictionary<long, int>();
			List<Vector3> corners = new List<Vector3>();
			int[] start = new int[seeds.Length + 1];
			for (int c = 0; c < seeds.Length; c++)
			{
				start[c + 1] = start[c] + cellTriples[c].Count;
			}
			int[] cellCorners = new int[start[seeds.Length]];
			int[] neighbours = new int[start[seeds.Length]];
			for (int c = 0; c < seeds.Length; c++)
			{
				for (int k = 0; k < cellTriples[c].Count; k++)
				{
					long key = cellTriples[c][k];
					if (!cornerOf.TryGetValue(key, out int corner))
					{
						corner = corners.Count;
						cornerOf[key] = corner;
						Unpack(key, out int a, out int b, out int d);
						corners.Add(Circumcentre(seeds[a], seeds[b], seeds[d]) * radius);
					}
					cellCorners[start[c] + k] = corner;
					neighbours[start[c] + k] = cellNeighbours[c][k];
				}
			}

			Vector3[] placed = new Vector3[seeds.Length];
			for (int c = 0; c < seeds.Length; c++)
			{
				placed[c] = seeds[c] * radius;
			}
			return new WorldCells(settings, placed, corners.ToArray(), start, cellCorners, neighbours);
		}

		/// Cuts one cell out of its tangent plane by the half-planes nearer it than each nearby seed. Its corners come
		/// back as the three seeds each is equally far from, and its edges as the neighbour across each; false when
		/// the seeds looked at did not close it (look further)
		private static bool Cut(Vector3[] seeds, SeedIndex index, int cell, double reach, List<int> near, out List<long> triples, out List<int> across)
		{
			triples = null;
			across = null;
			Vector3 s = seeds[cell];
			Tangents(s, out Vector3 e1, out Vector3 e2);
			index.Within(s, (float)reach, near);
			near.Sort((a, b) => (seeds[a] - s).sqrMagnitude.CompareTo((seeds[b] - s).sqrMagnitude));

			// The polygon on the tangent plane, each vertex with the line its outgoing edge lies on (-1 to -4: the
			// starting square's sides, which must all be cut away)
			double half = System.Math.Tan(System.Math.Min(reach, 1.2));
			List<(double u, double v, int line)> polygon = new List<(double, double, int)>
			{
				(-half, -half, -1), (half, -half, -2), (half, half, -3), (-half, half, -4),
			};
			List<(double u, double v, int line)> next = new List<(double, double, int)>();
			foreach (int other in near)
			{
				if (other == cell)
				{
					continue;
				}
				// Nearer this seed than the other: m · p < 0, with m the other less this one; p = u e1 + v e2 + s
				double mx = (double)seeds[other].x - s.x, my = (double)seeds[other].y - s.y, mz = (double)seeds[other].z - s.z;
				double a = mx * e1.x + my * e1.y + mz * e1.z;
				double b = mx * e2.x + my * e2.y + mz * e2.z;
				double c = mx * s.x + my * s.y + mz * s.z;
				next.Clear();
				for (int k = 0; k < polygon.Count; k++)
				{
					(double u, double v, int line) p = polygon[k];
					(double u, double v, int line) q = polygon[(k + 1) % polygon.Count];
					double fp = a * p.u + b * p.v + c;
					double fq = a * q.u + b * q.v + c;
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
				if (polygon.Count < 3)
				{
					return false;
				}
			}

			triples = new List<long>(polygon.Count);
			across = new List<int>(polygon.Count);
			for (int k = 0; k < polygon.Count; k++)
			{
				int before = polygon[(k + polygon.Count - 1) % polygon.Count].line;
				int after = polygon[k].line;
				if (before < 0 || after < 0)
				{
					return false;
				}
				triples.Add(Pack(cell, before, after));
				across.Add(after);
			}
			return true;
		}

		/// Two directions across the tangent plane at a unit point, the same way round everywhere
		private static void Tangents(Vector3 s, out Vector3 e1, out Vector3 e2)
		{
			Vector3 helper = Mathf.Abs(s.y) < 0.9f ? Vector3.up : Vector3.right;
			e1 = Vector3.Cross(helper, s).normalized;
			e2 = Vector3.Cross(s, e1);
		}

		/// The point on the unit sphere equally far from three unit points, on their side. The points are made unit
		/// length again in double first: a float's one part in ten million off, over seeds 100 m apart on a 6 km planet,
		/// tilts the corner by centimetres
		private static Vector3 Circumcentre(Vector3 a, Vector3 b, Vector3 c)
		{
			Unit(a, out double ax, out double ay, out double az);
			Unit(b, out double bx, out double by, out double bz);
			Unit(c, out double cx, out double cy, out double cz);
			double ux = bx - ax, uy = by - ay, uz = bz - az;
			double vx = cx - ax, vy = cy - ay, vz = cz - az;
			double nx = uy * vz - uz * vy;
			double ny = uz * vx - ux * vz;
			double nz = ux * vy - uy * vx;
			double length = System.Math.Sqrt(nx * nx + ny * ny + nz * nz);
			if (nx * ax + ny * ay + nz * az < 0)
			{
				length = -length;
			}
			return new Vector3((float)(nx / length), (float)(ny / length), (float)(nz / length));
		}

		private static void Unit(Vector3 v, out double x, out double y, out double z)
		{
			double length = System.Math.Sqrt((double)v.x * v.x + (double)v.y * v.y + (double)v.z * v.z);
			x = v.x / length;
			y = v.y / length;
			z = v.z / length;
		}

		private static long Pack(int a, int b, int c)
		{
			// Sorted, so the three cells round a corner name it the same way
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

		private static void Unpack(long key, out int a, out int b, out int c)
		{
			a = (int)(key >> 42);
			b = (int)((key >> 21) & 0x1FFFFF);
			c = (int)(key & 0x1FFFFF);
		}
	}
}
