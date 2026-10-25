using NUnit.Framework;
using UnityEngine;

namespace Layout
{
	/// The world triangles' lookup: the arithmetic guess, the exact walk, and the weights, on the plain grid and on one
	/// jittered as the drawn ground is. Humble Abode's near mesh is 600 divisions (16 m triangles); 7 is small enough
	/// to try every triangle
	public class WorldTrianglesTests
	{
		private const int Small = 7;
		private const int Planet = 600;

		private static WorldTriangles small;
		private static WorldTriangles planet;
		private static WorldTriangles jittered;

		private static WorldTriangles SmallGrid => small ??= WorldTriangles.Grid(Small);
		private static WorldTriangles PlanetGrid => planet ??= WorldTriangles.Grid(Planet);

		/// The planet's grid with every corner nudged sideways by up to a third of an edge on each axis, smoothly over
		/// several triangles, like PerturbPoints.compute's noise (its scale 50: neighbours move nearly together)
		private static WorldTriangles Jittered
		{
			get
			{
				if (jittered != null)
				{
					return jittered;
				}
				WorldTriangles grid = PlanetGrid;
				float edge = Mathf.PI / 2 / (Planet + 1);
				Vector3[] corners = new Vector3[grid.Corners.Length];
				for (int i = 0; i < corners.Length; i++)
				{
					Vector3 p = grid.Corners[i] * 50;
					Vector3 nudge = new Vector3(Mathf.Sin(p.x * 1.3f + p.y * 0.7f + 1), Mathf.Sin(p.y * 1.1f - p.z * 0.9f + 2), Mathf.Sin(p.z * 1.2f + p.x * 0.8f + 3));
					corners[i] = (grid.Corners[i] + nudge * (edge * 0.34f)).normalized;
				}
				jittered = new WorldTriangles(Planet, corners, grid.Triangles);
				return jittered;
			}
		}

		private static Vector3 Centre(WorldTriangles world, int triangle)
		{
			int i = triangle * 3;
			return (world.Corners[world.Triangles[i]] + world.Corners[world.Triangles[i + 1]] + world.Corners[world.Triangles[i + 2]]).normalized;
		}

		private static Vector3[] RandomDirections(int count, int seed)
		{
			System.Random random = new System.Random(seed);
			Vector3[] directions = new Vector3[count];
			for (int i = 0; i < count; i++)
			{
				Vector3 d;
				do
				{
					d = new Vector3((float)random.NextDouble() * 2 - 1, (float)random.NextDouble() * 2 - 1, (float)random.NextDouble() * 2 - 1);
				}
				while (d.sqrMagnitude > 1 || d.sqrMagnitude < 1e-4f);
				directions[i] = d.normalized;
			}
			return directions;
		}

		private static void AssertInside(Vector3 weights, string what)
		{
			Assert.AreEqual(1f, weights.x + weights.y + weights.z, 1e-5f, what + ": the weights sum to 1");
			Assert.GreaterOrEqual(Mathf.Min(weights.x, Mathf.Min(weights.y, weights.z)), -1e-5f, what + ": inside the triangle");
		}

		/// SphereMesh's counts: 8 faces of (n + 1)^2 triangles
		[Test]
		public void GridHasSphereMeshsTriangles()
		{
			Assert.AreEqual(8 * (Small + 1) * (Small + 1), SmallGrid.TriangleCount);
			Assert.AreEqual(8 * (Planet + 1) * (Planet + 1), PlanetGrid.TriangleCount);
		}

		/// The arithmetic alone names every small-grid triangle from its own centre
		[Test]
		public void GuessFindsEveryTrianglesCentre()
		{
			WorldTriangles world = SmallGrid;
			for (int t = 0; t < world.TriangleCount; t++)
			{
				Assert.AreEqual(t, world.GuessTriangle(Centre(world, t)), "triangle " + t);
			}
		}

		/// On the planet's grid the guess is the right triangle, or next to it (the slanting edges are only nearly
		/// where the arithmetic puts them)
		[Test]
		public void GuessIsRightOrANeighbourOnThePlanet()
		{
			WorldTriangles world = PlanetGrid;
			int exact = 0;
			foreach (Vector3 d in RandomDirections(20000, 1))
			{
				int guess = world.GuessTriangle(d);
				int found = world.Locate(d, out Vector3 _, out int steps);
				Assert.LessOrEqual(steps, 1, "the walk from the guess");
				if (guess == found)
				{
					exact++;
				}
			}
			Assert.Greater(exact, 19000, "most guesses are exact");
		}

		/// Every centre is found exactly, its weights a third each
		[Test]
		public void LocateFindsEveryCentre()
		{
			WorldTriangles world = SmallGrid;
			for (int t = 0; t < world.TriangleCount; t++)
			{
				int found = world.Locate(Centre(world, t), out Vector3 weights);
				Assert.AreEqual(t, found, "triangle " + t);
				Assert.AreEqual(1f / 3, weights.x, 1e-3f);
				Assert.AreEqual(1f / 3, weights.y, 1e-3f);
				Assert.AreEqual(1f / 3, weights.z, 1e-3f);
			}
		}

		/// At a corner, that corner takes all the weight, whichever of its triangles is found
		[Test]
		public void CornersTakeAllTheWeight()
		{
			WorldTriangles world = PlanetGrid;
			for (int c = 0; c < world.Corners.Length; c += 997)
			{
				int found = world.Locate(world.Corners[c], out Vector3 weights);
				int i = found * 3;
				int slot = world.Triangles[i] == c ? 0 : world.Triangles[i + 1] == c ? 1 : world.Triangles[i + 2] == c ? 2 : -1;
				Assert.GreaterOrEqual(slot, 0, "corner " + c + " is one of the found triangle's");
				Assert.AreEqual(1f, weights[slot], 1e-4f, "corner " + c);
			}
		}

		/// The weights blend the corners back into the direction itself
		[Test]
		public void WeightsRebuildTheDirection()
		{
			WorldTriangles world = PlanetGrid;
			foreach (Vector3 d in RandomDirections(5000, 2))
			{
				int t = world.Locate(d, out Vector3 weights);
				AssertInside(weights, d.ToString("F5"));
				int i = t * 3;
				Vector3 blend = weights.x * world.Corners[world.Triangles[i]] + weights.y * world.Corners[world.Triangles[i + 1]] + weights.z * world.Corners[world.Triangles[i + 2]];
				Assert.Less(Vector3.Cross(blend.normalized, d).magnitude, 1e-5f, d.ToString("F5"));
			}
		}

		/// The faces' meeting lines and the six points of the octahedron, where the guess changes face
		[Test]
		public void FaceBoundariesAreFound()
		{
			WorldTriangles world = PlanetGrid;
			Vector3[] awkward =
			{
				Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back,
				new Vector3(1, 0, 1).normalized, new Vector3(-1, 0, -1).normalized, new Vector3(0, 1, 1).normalized,
				new Vector3(1, -1, 0).normalized, new Vector3(1, 1e-6f, 0.3f).normalized, new Vector3(-1e-6f, 0.5f, 1).normalized,
				new Vector3(0.3f, 0.2f, -1e-6f).normalized,
			};
			foreach (Vector3 d in awkward)
			{
				world.Locate(d, out Vector3 weights);
				AssertInside(weights, d.ToString("F6"));
			}
		}

		/// With the corners jittered like the drawn ground's, the walk still settles inside, in a step or two
		[Test]
		public void JitteredGridIsFoundInAFewSteps()
		{
			WorldTriangles world = Jittered;
			int most = 0;
			foreach (Vector3 d in RandomDirections(20000, 3))
			{
				world.Locate(d, out Vector3 weights, out int steps);
				AssertInside(weights, d.ToString("F5"));
				most = Mathf.Max(most, steps);
			}
			Assert.LessOrEqual(most, 4, "the longest walk");
		}

		/// A point on an edge has the same blend seen from either triangle: no cracks
		[Test]
		public void EdgesBlendTheSameFromBothSides()
		{
			WorldTriangles world = Jittered;
			for (int t = 0; t < world.TriangleCount; t += 12345)
			{
				int i = t * 3;
				int c1 = world.Triangles[i + 1];
				int c2 = world.Triangles[i + 2];
				int other = world.Across(t, 0);
				Assert.GreaterOrEqual(other, 0);
				Vector3 onEdge = (world.Corners[c1] * 0.3f + world.Corners[c2] * 0.7f).normalized;
				Vector3 here = world.Weights(t, onEdge);
				Vector3 there = world.Weights(other, onEdge);
				int j = other * 3;
				float hereC1 = here.y;
				float thereC1 = world.Triangles[j] == c1 ? there.x : world.Triangles[j + 1] == c1 ? there.y : there.z;
				Assert.AreEqual(0f, here.x, 1e-4f, "nothing from the far corner");
				Assert.AreEqual(hereC1, thereC1, 1e-4f, "the same share for the edge's corner (float rounding: 1e-4 of 16 m)");
			}
		}
	}
}
