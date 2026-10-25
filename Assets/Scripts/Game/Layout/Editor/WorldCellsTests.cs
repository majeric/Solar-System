using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Layout
{
	/// The cells over a planet of Humble Abode's size: as many as the size asks for, covering the sphere once, every
	/// corner shared by three cells and equally far from their seeds, neighbours agreeing, and the lookup finding the
	/// nearest seed. Plain maths: needs no scene
	public class WorldCellsTests
	{
		private const float Radius = 6000;

		private static WorldCells made;

		private static WorldCells Made => made ??= SphereVoronoi.Make(Radius, CellSettings.Default);

		private static Vector3[] RandomPoints(int count, int seed)
		{
			System.Random random = new System.Random(seed);
			Vector3[] points = new Vector3[count];
			for (int i = 0; i < count; i++)
			{
				Vector3 d;
				do
				{
					d = new Vector3((float)random.NextDouble() * 2 - 1, (float)random.NextDouble() * 2 - 1, (float)random.NextDouble() * 2 - 1);
				}
				while (d.sqrMagnitude > 1 || d.sqrMagnitude < 1e-4f);
				points[i] = d.normalized * Radius;
			}
			return points;
		}

		private static float CellArea(WorldCells cells, int c)
		{
			float area = 0;
			int corners = cells.CornerCount(c);
			for (int k = 0; k < corners; k++)
			{
				area += Vector3.Cross(cells.Corner(c, k) - cells.Seeds[c], cells.Corner(c, (k + 1) % corners) - cells.Seeds[c]).magnitude / 2;
			}
			return area;
		}

		/// 150 m cells: about 20,000 of them, 2.25 ha each on average
		[Test]
		public void CountFollowsTheSize()
		{
			double sphere = 4 * System.Math.PI * Radius * Radius;
			Assert.AreEqual((int)System.Math.Round(sphere / (150.0 * 150)), Made.Count);
			Assert.That(Made.Count, Is.InRange(19000, 21000));
		}

		/// The cells cover the sphere once: their areas add up to its whole surface (less the flat facets' sag)
		[Test]
		public void CellsCoverTheSphereOnce()
		{
			double total = 0;
			for (int c = 0; c < Made.Count; c++)
			{
				total += CellArea(Made, c);
			}
			double sphere = 4 * System.Math.PI * Radius * Radius;
			Assert.AreEqual(1, total / sphere, 0.001, "the cells' area over the sphere's");
		}

		/// Sizes vary, but none is a sliver or a giant
		[Test]
		public void SizesStayReasonable()
		{
			float mean = 150 * 150;
			for (int c = 0; c < Made.Count; c++)
			{
				float area = CellArea(Made, c);
				Assert.That(area, Is.InRange(mean * 0.25f, mean * 2.5f), "cell " + c);
			}
		}

		/// Every corner belongs to exactly three cells
		[Test]
		public void CornersAreSharedByThree()
		{
			int[] uses = new int[Made.Corners.Length];
			foreach (int corner in Made.CellCorners)
			{
				uses[corner]++;
			}
			for (int i = 0; i < uses.Length; i++)
			{
				Assert.AreEqual(3, uses[i], "corner " + i);
			}
		}

		/// Faces, edges and corners make a sphere: F - E + V = 2
		[Test]
		public void CellsMakeASphere()
		{
			int edges = Made.CellCorners.Length / 2;
			Assert.AreEqual(2, Made.Count - edges + Made.Corners.Length);
		}

		/// If a lists b as a neighbour, b lists a, across the same edge the other way round
		[Test]
		public void NeighboursAgree()
		{
			for (int c = 0; c < Made.Count; c++)
			{
				int corners = Made.CornerCount(c);
				for (int k = 0; k < corners; k++)
				{
					int other = Made.Neighbour(c, k);
					int from = Made.CellCorners[Made.Start[c] + k];
					int to = Made.CellCorners[Made.Start[c] + (k + 1) % corners];
					bool found = false;
					int theirs = Made.CornerCount(other);
					for (int j = 0; j < theirs; j++)
					{
						if (Made.Neighbour(other, j) == c)
						{
							Assert.AreEqual(to, Made.CellCorners[Made.Start[other] + j], $"cells {c} and {other}: the edge's start");
							Assert.AreEqual(from, Made.CellCorners[Made.Start[other] + (j + 1) % theirs], $"cells {c} and {other}: the edge's end");
							found = true;
						}
					}
					Assert.IsTrue(found, $"cell {other} lists cell {c} as a neighbour");
				}
			}
		}

		/// A corner is equally far from the seeds of its three cells, and no seed is nearer to it
		[Test]
		public void CornersAreEquallyFarFromTheirSeeds()
		{
			List<int>[] cellsOf = new List<int>[Made.Corners.Length];
			for (int c = 0; c < Made.Count; c++)
			{
				for (int k = 0; k < Made.CornerCount(c); k++)
				{
					int corner = Made.CellCorners[Made.Start[c] + k];
					(cellsOf[corner] ??= new List<int>()).Add(c);
				}
			}
			for (int i = 0; i < Made.Corners.Length; i += 7)
			{
				Vector3 corner = Made.Corners[i];
				float first = Vector3.Distance(corner, Made.Seeds[cellsOf[i][0]]);
				foreach (int c in cellsOf[i])
				{
					Assert.AreEqual(first, Vector3.Distance(corner, Made.Seeds[c]), 0.005f, $"corner {i}, cell {c} (m)");
				}
				int nearest = Made.CellAt(corner);
				Assert.LessOrEqual(Vector3.Distance(corner, Made.Seeds[nearest]), first + 0.005f, "corner " + i + ": a nearer seed");
			}
		}

		/// The lookup finds the nearest seed, checked against every seed
		[Test]
		public void CellAtIsTheNearestSeed()
		{
			foreach (Vector3 p in RandomPoints(500, 8))
			{
				int best = 0;
				for (int c = 1; c < Made.Count; c++)
				{
					if ((Made.Seeds[c] - p).sqrMagnitude < (Made.Seeds[best] - p).sqrMagnitude)
					{
						best = c;
					}
				}
				Assert.AreEqual(best, Made.CellAt(p), p.ToString("F1"));
			}
		}

		/// The same settings make the same cells; another random seed makes others
		[Test]
		public void CellsAreRepeatable()
		{
			WorldCells again = SphereVoronoi.Make(Radius, CellSettings.Default);
			Assert.AreEqual(Made.Seeds, again.Seeds);
			Assert.AreEqual(Made.CellCorners, again.CellCorners);
			CellSettings other = CellSettings.Default;
			other.Seed = 2;
			Assert.AreNotEqual(Made.Seeds, SphereVoronoi.Make(Radius, other).Seeds);
		}

		[Test]
		public void CellsRoundTripThroughBytes()
		{
			WorldCells copy = WorldCells.FromBytes(Made.ToBytes());
			Assert.AreEqual(Made.Settings.Size, copy.Settings.Size);
			Assert.AreEqual(Made.Seeds, copy.Seeds);
			Assert.AreEqual(Made.Corners, copy.Corners);
			Assert.AreEqual(Made.Start, copy.Start);
			Assert.AreEqual(Made.CellCorners, copy.CellCorners);
			Assert.AreEqual(Made.Neighbours, copy.Neighbours);
		}
	}
}
