using NUnit.Framework;
using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes.Editor
{
	/// The pieces of the wild's baked tree map: the cube-sphere grid it's stored on and Kerr's seeding on grids
	public partial class HeliopauseNodesTests
	{
		[Test]
		public void CubeSphereGridFindsTheCellADirectionFallsIn()
		{
			const int n = 64;
			for (int k = 0; k < 2000; k++)
			{
				Vector3 direction = new Vector3(GeoRandom.Value(k, 3, 1) - 0.5f, GeoRandom.Value(k, 3, 2) - 0.5f, GeoRandom.Value(k, 3, 3) - 0.5f).normalized;
				int cell = CubeSphereGrid.Cell(direction, n, out int face, out int i, out int j);
				Assert.AreEqual((face * n + j) * n + i, cell);
				// The cell's middle is within a cell's width of the direction (the widest cell spans about 2.2 degrees)
				Assert.Less(Vector3.Angle(direction, CubeSphereGrid.CellDirection(face, i, j, n)), 2.2f, $"direction {direction} in cell {face}/{i}/{j}");
			}
			for (int face = 0; face < CubeSphereGrid.FaceCount; face++)
			{
				foreach ((int i, int j) in new[] { (0, 0), (n - 1, 0), (0, n - 1), (n - 1, n - 1), (n / 2, n / 3) })
				{
					CubeSphereGrid.Cell(CubeSphereGrid.CellDirection(face, i, j, n), n, out int f, out int ci, out int cj);
					Assert.AreEqual((face, i, j), (f, ci, cj), "a cell's middle falls in that cell");
				}
			}
		}

		[Test]
		public void KerrGridGrowsStandsOnlyWhereTreesCanGrowToTheCover()
		{
			// One face of 120 by 120 cells 7 m across: trees can grow on its left half only
			const int n = 120;
			bool[] fertile = new bool[n * n];
			for (int j = 0; j < n; j++)
			{
				for (int i = 0; i < n / 2; i++)
				{
					fertile[j * n + i] = true;
				}
			}
			byte[] once = KerrSeedingNode.GrowGrid(1, n, 7, fertile, 470, 18, 0.15f, 0.2f, 0.45f, 200, 5, out int rounds, out float cover);
			Assert.GreaterOrEqual(cover, 0.45f, "it grows to the cover");
			Assert.Less(rounds, 200);
			int trees = 0;
			for (int c = 0; c < once.Length; c++)
			{
				if (once[c] != 255)
				{
					Assert.IsTrue(fertile[c], "a tree where none can grow");
					trees++;
				}
			}
			Assert.Greater(trees, 0.45f * n * n / 2 - 1);
			byte[] again = KerrSeedingNode.GrowGrid(1, n, 7, fertile, 470, 18, 0.15f, 0.2f, 0.45f, 200, 5, out _, out _);
			CollectionAssert.AreEqual(once, again, "the same every time");
			// In stands: most trees have another tree beside them
			int beside = 0;
			for (int j = 1; j < n - 1; j++)
			{
				for (int i = 1; i < n / 2 - 1; i++)
				{
					if (once[j * n + i] != 255 && (once[j * n + i + 1] != 255 || once[j * n + i - 1] != 255 || once[(j + 1) * n + i] != 255 || once[(j - 1) * n + i] != 255))
					{
						beside++;
					}
				}
			}
			Assert.Greater(beside, trees * 0.6f, "trees in stands, not scattered");
		}

		[Test]
		public void DistanceToStandsCountsCellsFromTheNearestTree()
		{
			// One face of 21 by 21, one tree in the middle
			const int n = 21;
			byte[] planted = new byte[n * n];
			for (int c = 0; c < planted.Length; c++)
			{
				planted[c] = 255;
			}
			planted[10 * n + 10] = 4;
			byte[] d = KerrSeedingNode.DistanceToStands(1, n, planted, 8);
			Assert.AreEqual(0, d[10 * n + 10], "the tree's own cell");
			Assert.AreEqual(1, d[10 * n + 11], "beside it");
			Assert.AreEqual(1, d[11 * n + 11], "a corner away rounds to 1");
			Assert.AreEqual(3, d[10 * n + 13], "three along the row");
			Assert.AreEqual(4, d[13 * n + 13], "three across the diagonal is about 4.2");
			Assert.AreEqual(8, d[0], "far away: the cap");
		}

		[Test]
		public void KerrGridStartsItsStandsWhereTheFirstChanceIs()
		{
			// Everywhere fertile, but the first trees may only start on the top half
			const int n = 100;
			bool[] fertile = new bool[n * n];
			float[] first = new float[n * n];
			for (int c = 0; c < n * n; c++)
			{
				fertile[c] = true;
				first[c] = c / n >= n / 2 ? 1 : 0;
			}
			byte[] planted = KerrSeedingNode.GrowGrid(1, n, 7, fertile, 2000, 18, 0.15f, 0.2f, 0.3f, 200, 9, out _, out _, first);
			int firsts = 0;
			for (int c = 0; c < planted.Length; c++)
			{
				if (planted[c] == 0)
				{
					firsts++;
					Assert.GreaterOrEqual(c / n, n / 2, "a first tree where its chance is 0");
				}
			}
			Assert.Greater(firsts, 0);
		}

		[Test]
		public void WoodlandEdgeDepthsCountFromTheStandsEdge()
		{
			// One window of 21 by 21 cells with a square stand of trees in the middle, from 6 to 14 either way
			const int n = 21;
			bool[] treed = new bool[n * n];
			for (int j = 6; j <= 14; j++)
			{
				for (int i = 6; i <= 14; i++)
				{
					treed[j * n + i] = true;
				}
			}
			sbyte[] depth = WoodlandEdge.Depths(treed, n, n);
			Assert.AreEqual(5, depth[10 * n + 10], "the middle of the stand: five cells in");
			Assert.AreEqual(1, depth[10 * n + 6], "the last trees: one cell in");
			Assert.AreEqual(-1, depth[10 * n + 5], "the first open cell");
			Assert.AreEqual(-3, depth[10 * n + 3], "three cells out in the open");
			Assert.AreEqual(-WoodlandEdge.Reach, depth[0], "far from the wood: the band's reach");
			// Coming out along a row the depth falls by one a cell, through the edge and out into the open
			for (int i = 10; i > 0; i--)
			{
				Assert.LessOrEqual(depth[10 * n + i - 1], depth[10 * n + i], $"cell {i - 1} is no deeper in the wood than {i}");
			}
		}

		[Test]
		public void WoodlandEdgeDepthsInAWindowMatchTheWholeFace()
		{
			// A face of 60 by 60 with woods in patches; the band read over a window widened by its reach must give the
			// depths the whole face gives inside it (the bake works over the face, the game over a window round the player)
			const int n = 60, from = 20, to = 39;
			bool[] treed = new bool[n * n];
			for (int j = 0; j < n; j++)
			{
				for (int i = 0; i < n; i++)
				{
					treed[j * n + i] = Mathf.Sin(i * 0.4f) + Mathf.Cos(j * 0.37f) > 0.2f;
				}
			}
			sbyte[] whole = WoodlandEdge.Depths(treed, n, n);
			int lo = from - WoodlandEdge.Reach, side = to + WoodlandEdge.Reach - lo + 1;
			bool[] window = new bool[side * side];
			for (int j = 0; j < side; j++)
			{
				for (int i = 0; i < side; i++)
				{
					window[j * side + i] = treed[(lo + j) * n + lo + i];
				}
			}
			sbyte[] inWindow = WoodlandEdge.Depths(window, side, side);
			for (int j = from; j <= to; j++)
			{
				for (int i = from; i <= to; i++)
				{
					Assert.AreEqual(whole[j * n + i], inWindow[(j - lo) * side + i - lo], $"cell {i}/{j}");
				}
			}
		}

		[Test]
		public void WoodlandEdgeFadesTheWildOutAcrossTheBand()
		{
			// Trees: full-grown in the wood's body, lower at every step towards its edge
			Assert.AreEqual(1, WoodlandEdge.TreeHeight(WoodlandEdge.Body), 0.001f, "full-grown in the body");
			Assert.AreEqual(1, WoodlandEdge.TreeHeight(WoodlandEdge.Reach), 0.001f, "and deeper in");
			Assert.AreEqual(WoodlandEdge.EdgeTree, WoodlandEdge.TreeHeight(1), 0.001f, "the last ring of trees");
			for (int d = 1; d < WoodlandEdge.Body; d++)
			{
				Assert.Less(WoodlandEdge.TreeHeight(d), WoodlandEdge.TreeHeight(d + 1), $"lower at {d} than at {d + 1}");
			}

			// The shrub belt: none under the trees, full where their shelter ends, gone by the belt's reach
			Assert.AreEqual(0, WoodlandEdge.ShrubBelt(1), 0.001f, "no thicket under the trees");
			Assert.AreEqual(1, WoodlandEdge.ShrubBelt(-1), 0.001f, "the first open cells");
			Assert.AreEqual(1, WoodlandEdge.ShrubBelt(-WoodlandEdge.BeltInner), 0.001f, "the belt itself");
			Assert.AreEqual(0, WoodlandEdge.ShrubBelt(-WoodlandEdge.Belt), 0.001f, "gone by the belt's reach");
			Assert.AreEqual(0, WoodlandEdge.ShrubBelt(-WoodlandEdge.Reach), 0.001f, "and further out");
			for (int d = WoodlandEdge.BeltInner; d < WoodlandEdge.Belt; d++)
			{
				Assert.Greater(WoodlandEdge.ShrubBelt(-d), WoodlandEdge.ShrubBelt(-d - 1), $"thinner at {d + 1} cells out than at {d}");
			}

			// The herb fringe: thickest just outside the trees, the meadow's own further out, the shade plants' within
			Assert.AreEqual(WoodlandEdge.FringeMost, WoodlandEdge.HerbFringe(-1), 0.001f, "just outside the trees");
			Assert.AreEqual(1, WoodlandEdge.HerbFringe(-WoodlandEdge.Fringe), 0.001f, "open meadow");
			Assert.AreEqual(1, WoodlandEdge.HerbFringe(-WoodlandEdge.Reach), 0.001f, "and further out");
			Assert.AreEqual(WoodlandEdge.UnderTrees, WoodlandEdge.HerbFringe(2), 0.001f, "under the trees");
			for (int d = 1; d < WoodlandEdge.Fringe; d++)
			{
				Assert.Greater(WoodlandEdge.HerbFringe(-d), WoodlandEdge.HerbFringe(-d - 1), $"thinner at {d + 1} cells out than at {d}");
			}
		}
	}
}
