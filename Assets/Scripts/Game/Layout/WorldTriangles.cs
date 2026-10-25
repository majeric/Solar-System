using UnityEngine;

namespace Layout
{
	/// The world triangles: the planet's own octahedron sphere grid (SphereMesh), the one layout every layer reads.
	/// A direction from the planet's centre finds its triangle by arithmetic (which of the 8 faces, then which cell of
	/// that face's grid), then a short walk across neighbours settles it exactly, since the drawn ground's corners are
	/// jittered off the grid (PerturbPoints.compute) by up to about a third of an edge.
	/// Weights are by central projection: a point's blend is the same seen from either triangle of an edge, so
	/// nothing read from it cracks at a seam.
	public class WorldTriangles
	{
		/// The grid's resolution as SphereMesh has it: each face edge is cut into Divisions + 1 steps
		public readonly int Divisions;

		/// The corners' directions from the centre (unit length), indexed as SphereMesh indexes its vertices
		public readonly Vector3[] Corners;

		/// Three corner indices per triangle, in SphereMesh's order: face by face, row by row, along each row
		public readonly int[] Triangles;

		/// The triangles round each corner: fan[fanStart[c]] to fan[fanStart[c + 1] - 1]
		private readonly int[] fanStart;
		private readonly int[] fan;

		private const int MaxSteps = 64;

		/// Each face's top, and the ends of its two sides, as SphereMesh builds them (its edgeTriplets)
		private static readonly Vector3[] faceTop = { Vector3.up, Vector3.up, Vector3.up, Vector3.up, Vector3.down, Vector3.down, Vector3.down, Vector3.down };
		private static readonly Vector3[] faceA = { Vector3.left, Vector3.back, Vector3.right, Vector3.forward, Vector3.left, Vector3.back, Vector3.right, Vector3.forward };
		private static readonly Vector3[] faceB = { Vector3.back, Vector3.right, Vector3.forward, Vector3.left, Vector3.back, Vector3.right, Vector3.forward, Vector3.left };

		public WorldTriangles(int divisions, Vector3[] corners, int[] triangles)
		{
			Divisions = divisions;
			Corners = corners;
			Triangles = triangles;

			fanStart = new int[corners.Length + 1];
			foreach (int corner in triangles)
			{
				fanStart[corner + 1]++;
			}
			for (int i = 0; i < corners.Length; i++)
			{
				fanStart[i + 1] += fanStart[i];
			}
			fan = new int[triangles.Length];
			int[] filled = new int[corners.Length];
			for (int i = 0; i < triangles.Length; i++)
			{
				int corner = triangles[i];
				fan[fanStart[corner] + filled[corner]++] = i / 3;
			}
		}

		/// The planet's grid without the jitter, straight from SphereMesh
		public static WorldTriangles Grid(int divisions)
		{
			SphereMesh sphere = new SphereMesh(divisions);
			return new WorldTriangles(divisions, sphere.Vertices, sphere.Triangles);
		}

		public int TriangleCount => Triangles.Length / 3;

		/// The triangle a direction falls in on the unjittered grid, by arithmetic alone. Exact to within a neighbour:
		/// the rows' edges are great circles and come out exact, the slanting edges only nearly
		public int GuessTriangle(Vector3 direction)
		{
			int face = (direction.y >= 0 ? 0 : 4) + Quadrant(direction.x, direction.z);
			int steps = Divisions + 1;

			// How far down the face (u, in rows) and along its row (v): row i's corners lie on the great circle
			// through the points i steps down each side, so tan(angle down) = (a + b) / top
			double top = System.Math.Max(0, Vector3.Dot(direction, faceTop[face]));
			double a = System.Math.Max(0, Vector3.Dot(direction, faceA[face]));
			double b = System.Math.Max(0, Vector3.Dot(direction, faceB[face]));
			double down = System.Math.Atan2(a + b, top);
			double u = down / (System.Math.PI / 2) * steps;
			double v = 0;
			if (a + b > 0)
			{
				// Along the row: the angle from its side-A end over the row's whole angle
				double cos = System.Math.Cos(down);
				double sin = System.Math.Sin(down);
				Vector3 start = (float)cos * faceTop[face] + (float)sin * faceA[face];
				Vector3 end = (float)cos * faceTop[face] + (float)sin * faceB[face];
				double whole = Angle(start, end);
				if (whole > 1e-12)
				{
					v = Angle(start, direction.normalized) / whole * u;
				}
			}

			int row = Mathf.Clamp((int)System.Math.Floor(u), 0, Divisions);
			int k = Mathf.Clamp((int)System.Math.Floor(v), 0, row);
			double x = u - row;
			double y = v - k;
			int column = y <= x || k == row ? 2 * k : 2 * k + 1;
			return face * steps * steps + row * row + column;
		}

		/// The triangle a direction falls in, exactly, and its three corners' weights (summing to 1, each 0 to 1),
		/// in the order of Triangles
		public int Locate(Vector3 direction, out Vector3 weights)
		{
			return Locate(direction, out weights, out int _);
		}

		/// As Locate, also saying how many steps the walk from the guess took
		public int Locate(Vector3 direction, out Vector3 weights, out int steps)
		{
			int triangle = GuessTriangle(direction);
			int previous = -1;
			for (steps = 0; steps < MaxSteps; steps++)
			{
				weights = Weights(triangle, direction);
				int outside = MostOutside(weights);
				if (outside < 0)
				{
					return triangle;
				}

				// Step across the edge facing the corner the point is furthest beyond
				int next = Across(triangle, outside);
				if (next < 0 || next == previous)
				{
					break;
				}
				previous = triangle;
				triangle = next;
			}
			return Nearby(triangle, direction, out weights);
		}

		/// Where the walk gets stuck (a corner the jitter has folded over): the best of the triangles round this one's
		/// corners, the one the direction is least outside
		private int Nearby(int triangle, Vector3 direction, out Vector3 weights)
		{
			int best = triangle;
			weights = Weights(triangle, direction);
			float bestLeast = Mathf.Min(weights.x, Mathf.Min(weights.y, weights.z));
			for (int c = 0; c < 3; c++)
			{
				int corner = Triangles[triangle * 3 + c];
				for (int f = fanStart[corner]; f < fanStart[corner + 1]; f++)
				{
					Vector3 w = Weights(fan[f], direction);
					float least = Mathf.Min(w.x, Mathf.Min(w.y, w.z));
					if (least > bestLeast)
					{
						best = fan[f];
						bestLeast = least;
						weights = w;
					}
				}
			}
			return best;
		}

		/// A direction's weights in one triangle; negative where it falls outside that corner's opposite edge
		public Vector3 Weights(int triangle, Vector3 direction)
		{
			int i = triangle * 3;
			return Weights(direction, Corners[Triangles[i]], Corners[Triangles[i + 1]], Corners[Triangles[i + 2]]);
		}

		/// Central projection: the volumes the direction makes with each edge, normalised. Either winding gives the same
		public static Vector3 Weights(Vector3 direction, Vector3 p0, Vector3 p1, Vector3 p2)
		{
			double w0 = Triple(direction, p1, p2);
			double w1 = Triple(direction, p2, p0);
			double w2 = Triple(direction, p0, p1);
			double sum = w0 + w1 + w2;
			return new Vector3((float)(w0 / sum), (float)(w1 / sum), (float)(w2 / sum));
		}

		/// The triangle sharing the edge opposite one corner (0, 1 or 2), or -1 at none
		public int Across(int triangle, int corner)
		{
			int i = triangle * 3;
			int c1 = Triangles[i + (corner + 1) % 3];
			int c2 = Triangles[i + (corner + 2) % 3];
			for (int f = fanStart[c1]; f < fanStart[c1 + 1]; f++)
			{
				int other = fan[f];
				if (other != triangle && Has(other, c2))
				{
					return other;
				}
			}
			return -1;
		}

		private bool Has(int triangle, int corner)
		{
			int i = triangle * 3;
			return Triangles[i] == corner || Triangles[i + 1] == corner || Triangles[i + 2] == corner;
		}

		/// The corner whose weight is most below zero, or -1 when the point is inside (a hair of slack for rounding)
		private static int MostOutside(Vector3 weights)
		{
			const float slack = -1e-6f;
			int corner = -1;
			float least = slack;
			for (int c = 0; c < 3; c++)
			{
				if (weights[c] < least)
				{
					least = weights[c];
					corner = c;
				}
			}
			return corner;
		}

		/// Which quarter round the vertical axis, in face order: left-back, back-right, right-forward, forward-left
		private static int Quadrant(float x, float z)
		{
			if (z <= 0)
			{
				return x <= 0 ? 0 : 1;
			}
			return x >= 0 ? 2 : 3;
		}

		private static double Triple(Vector3 a, Vector3 b, Vector3 c)
		{
			double cx = (double)b.y * c.z - (double)b.z * c.y;
			double cy = (double)b.z * c.x - (double)b.x * c.z;
			double cz = (double)b.x * c.y - (double)b.y * c.x;
			return a.x * cx + a.y * cy + a.z * cz;
		}

		private static double Angle(Vector3 a, Vector3 b)
		{
			return System.Math.Atan2(Vector3.Cross(a, b).magnitude, Vector3.Dot(a, b));
		}
	}
}
