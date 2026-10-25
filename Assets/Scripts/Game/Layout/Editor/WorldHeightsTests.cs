using NUnit.Framework;
using UnityEngine;

namespace Layout
{
	/// Humble Abode's baked world heights and the height query: the file is current, every corner has a real height,
	/// the jitter is the generator's and folds no triangle, the elevator's terrace is in, and the query gives the
	/// corners back exactly, meets itself at every edge and stays on the flat facets. Needs LargeSolarSystem open
	public class WorldHeightsTests
	{
		private const string Planet = "Humble Abode";

		private static WorldHeights baked;

		private static WorldHeights Baked => baked ??= WorldHeightsBaker.Load(Planet);
		private static SphereGrid Sphere => (SphereGrid)Baked.Grid;
		private static WorldTriangles World => Sphere.World;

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

		[Test]
		public void HeightsRoundTripThroughBytes()
		{
			Vector3[] corners = new SphereMesh(1).Vertices;
			float[] metres = new float[corners.Length];
			for (int i = 0; i < metres.Length; i++)
			{
				metres[i] = i * 1.25f - 3;
			}
			WorldHeights copy = WorldHeights.FromBytes(new WorldHeights("Test", new SphereGrid(1, 6000, corners), metres).ToBytes());
			Assert.AreEqual("Test", copy.Body);
			Assert.AreEqual(1, ((SphereGrid)copy.Grid).World.Divisions);
			Assert.AreEqual(6000f, ((SphereGrid)copy.Grid).Radius);
			Assert.AreEqual(corners, ((SphereGrid)copy.Grid).World.Corners);
			Assert.AreEqual(metres, copy.Metres);
		}

		/// Baking again gives the file: the bake is repeatable and the file isn't stale (to a millimetre: the GPU rounds
		/// about one height in a hundred differently from run to run, by under 0.7 mm)
		[Test]
		public void BakedFileMatchesAFreshBake()
		{
			WorldHeights fresh = WorldHeightsBaker.Bake(Planet);
			SphereGrid freshSphere = (SphereGrid)fresh.Grid;
			Assert.AreEqual(freshSphere.World.Divisions, World.Divisions, "divisions (the near mesh's)");
			Assert.AreEqual(freshSphere.Radius, Sphere.Radius, "radius");
			Assert.AreEqual(fresh.Metres.Length, Baked.Metres.Length);
			for (int i = 0; i < fresh.Metres.Length; i++)
			{
				if (freshSphere.World.Corners[i] != World.Corners[i] || Mathf.Abs(fresh.Metres[i] - Baked.Metres[i]) > 0.001f)
				{
					Assert.Fail($"corner {i} differs: bake again (Layout.WorldHeightsBaker.BakeAndSave)");
				}
			}
		}

		/// The near mesh's grid: 600 divisions on Humble Abode, as SphereMesh counts its vertices
		[Test]
		public void BakeIsTheNearMeshsGrid()
		{
			Assert.AreEqual(600, World.Divisions);
			Assert.AreEqual(new SphereMesh(World.Divisions).Vertices.Length, Baked.Metres.Length);
		}

		/// No corner came back zero (the generator's first-pass bug) or wild: all within 20% of the radius (the sea
		/// floor reaches about 8% down)
		[Test]
		public void EveryCornerHasARealHeight()
		{
			float most = Sphere.Radius * 0.2f;
			for (int i = 0; i < Baked.Metres.Length; i++)
			{
				if (Mathf.Abs(Baked.Metres[i]) > most)
				{
					Assert.Fail($"corner {i}: height {Baked.Metres[i]} m");
				}
			}
		}

		/// Each corner is a unit direction, moved off its grid place by no more than the perturb pass can
		[Test]
		public void CornersAreJitteredWithinThePerturbStrength()
		{
			CelestialBodyShape shape = WorldHeightsBaker.ShapeOf(WorldHeightsBaker.Find(Planet));
			SphereMesh grid = new SphereMesh(World.Divisions);
			float edge = (grid.Vertices[grid.Triangles[0]] - grid.Vertices[grid.Triangles[1]]).magnitude;
			float most = shape.perturbVertices ? shape.perturbStrength * edge / 2 * Mathf.Sqrt(3) * 1.01f : 1e-6f;
			float largest = 0;
			for (int i = 0; i < World.Corners.Length; i++)
			{
				Assert.AreEqual(1f, World.Corners[i].magnitude, 1e-4f, "corner " + i);
				largest = Mathf.Max(largest, (World.Corners[i] - grid.Vertices[i]).magnitude);
			}
			Assert.LessOrEqual(largest, most, "the furthest jitter");
			if (shape.perturbVertices)
			{
				Assert.Greater(largest, most * 0.2f, "the jitter is there");
			}
		}

		/// The jitter turns no triangle over, so every point of the planet lies in exactly one triangle
		[Test]
		public void JitterFoldsNoTriangle()
		{
			SphereMesh grid = new SphereMesh(World.Divisions);
			int folded = 0;
			for (int t = 0; t < World.TriangleCount; t++)
			{
				int i = t * 3;
				int a = World.Triangles[i];
				int b = World.Triangles[i + 1];
				int c = World.Triangles[i + 2];
				float before = Vector3.Dot(grid.Vertices[a], Vector3.Cross(grid.Vertices[b], grid.Vertices[c]));
				float after = Vector3.Dot(World.Corners[a], Vector3.Cross(World.Corners[b], World.Corners[c]));
				if (before * after <= 0)
				{
					folded++;
				}
			}
			Assert.AreEqual(0, folded, "triangles turned over");
		}

		/// Inside each site's terrace the ground is the terrace's height: the sites were baked in
		[Test]
		public void SiteTerracesAreIn()
		{
			CelestialBodyShape shape = WorldHeightsBaker.ShapeOf(WorldHeightsBaker.Find(Planet));
			Assert.IsNotNull(shape.sites, "Humble Abode has sites");
			SphereMesh grid = new SphereMesh(World.Divisions);
			int checkedSites = 0;
			foreach (PlanetSite site in shape.sites.sites)
			{
				if (!site.found)
				{
					continue;
				}
				// Corners well inside the flat part (heights are taken at the unjittered grid directions)
				float inside = site.needs.radius * 0.8f / Sphere.Radius;
				float terrace = (site.height - 1) * Sphere.Radius;
				int inTerrace = 0;
				for (int i = 0; i < grid.Vertices.Length; i++)
				{
					if ((grid.Vertices[i] - site.direction).magnitude < inside)
					{
						inTerrace++;
						Assert.AreEqual(terrace, Baked.Metres[i], 0.01f, $"{site.name}, corner {i} (m)");
					}
				}
				Assert.Greater(inTerrace, 10, site.name + ": corners in the terrace");
				checkedSites++;
			}
			Assert.Greater(checkedSites, 0, "found sites");
		}

		/// The query at a corner gives that corner's own height, where it stands: |corner| (R + h) out, since the corners
		/// are unit length only to float precision (0.6 mm at 6 km, as drawn). Within half a millimetre: float noise
		[Test]
		public void QueryGivesTheCornersBack()
		{
			for (int c = 0; c < Baked.Metres.Length; c += 101)
			{
				double standing = World.Corners[c].magnitude * ((double)Sphere.Radius + Baked.Metres[c]) - Sphere.Radius;
				Assert.AreEqual(standing, Baked.HeightAt(World.Corners[c]), 0.0005, "corner " + c + " (m)");
			}
		}

		/// A point on an edge has one height, whichever of the edge's two triangles it is read from: no steps
		[Test]
		public void QueryMeetsItselfAtEveryEdge()
		{
			for (int t = 0; t < World.TriangleCount; t += 1013)
			{
				int other = World.Across(t, 0);
				Assert.GreaterOrEqual(other, 0);
				Vector3 onEdge = Vector3.Lerp(Baked.Position(World.Triangles[t * 3 + 1]), Baked.Position(World.Triangles[t * 3 + 2]), 0.37f);
				Assert.AreEqual(Baked.HeightIn(t, onEdge), Baked.HeightIn(other, onEdge), 0.002f, "triangle " + t + " (m)");
			}
		}

		/// In between, the ground is the flat facet through the three corners: the point found lies on it, on the
		/// point's own up line, and no higher or lower than its corners
		[Test]
		public void QueryStaysOnTheFlatFacets()
		{
			foreach (Vector3 d in RandomDirections(5000, 4))
			{
				Vector3 ground = Baked.GroundAt(d * 6000);
				int t = Sphere.Locate(d, out Vector3 _);
				Sphere.Corners(t, out int a, out int b, out int c);
				Vector3 p0 = Baked.Position(a);
				Vector3 normal = Vector3.Cross(Baked.Position(b) - p0, Baked.Position(c) - p0).normalized;
				Assert.Less(Mathf.Abs(Vector3.Dot(ground - p0, normal)), 0.003f, d.ToString("F5") + ": on the facet (m)");
				Assert.Less(Vector3.Cross(ground.normalized, d).magnitude, 1e-6f, d.ToString("F5") + ": on the up line");
				float height = Baked.HeightAt(d);
				float low = Mathf.Min(Baked.Metres[a], Mathf.Min(Baked.Metres[b], Baked.Metres[c]));
				float high = Mathf.Max(Baked.Metres[a], Mathf.Max(Baked.Metres[b], Baked.Metres[c]));
				// The facet is a chord: it sags below the sphere by a few millimetres mid-triangle
				Assert.GreaterOrEqual(height, low - 0.02f, d.ToString("F5"));
				Assert.LessOrEqual(height, high + 0.002f, d.ToString("F5"));
			}
		}

		/// A hundred thousand queries well inside a second, so later layers can read the ground freely
		[Test]
		public void QueryIsQuick()
		{
			Vector3[] directions = RandomDirections(100000, 5);
			Baked.HeightAt(directions[0]);
			System.Diagnostics.Stopwatch timer = System.Diagnostics.Stopwatch.StartNew();
			float sum = 0;
			foreach (Vector3 d in directions)
			{
				sum += Baked.HeightAt(d);
			}
			Assert.Less(timer.ElapsedMilliseconds, 1000, $"100,000 queries (sum {sum:F0})");
		}
	}
}
