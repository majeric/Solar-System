using NUnit.Framework;
using UnityEngine;

namespace Heliopause.GeometryNodes.Editor
{
	/// The distance field over a whole cube-sphere, which Humble Abode's coast map is baked from: that a shore reads
	/// about nothing, that the open country behind it reads the distance it should, and that a sea on the far side of a
	/// face seam is as near as one on this side
	public partial class HeliopauseNodesTests
	{
		private const float Radius = 6000;

		[Test]
		public void SphereDistanceMeasuresHowFarInlandAPlaceIs()
		{
			// The southern hemisphere is sea, so the shore is the equator and the distance inland is the latitude
			const int n = 48;
			int count = CubeSphereGrid.FaceCount * n * n;
			bool[] sea = new bool[count];
			for (int f = 0; f < CubeSphereGrid.FaceCount; f++)
			{
				for (int j = 0; j < n; j++)
				{
					for (int i = 0; i < n; i++)
					{
						sea[(f * n + j) * n + i] = CubeSphereGrid.CellDirection(f, i, j, n).y < 0;
					}
				}
			}

			float cell = Radius * Mathf.PI / 2 / n;
			float[] metres = SphereDistance.Metres(n, Radius, sea, 20000);
			float shore = 0, inland = 0, pole = 0;
			for (int c = 0; c < count; c++)
			{
				if (sea[c])
				{
					Assert.AreEqual(0, metres[c], "the sea itself is at the sea");
					continue;
				}
				int f = c / (n * n), rest = c % (n * n), j = rest / n, i = rest % n;
				Vector3 direction = CubeSphereGrid.CellDirection(f, i, j, n);
				float latitude = Mathf.Asin(Mathf.Clamp(direction.y, 0, 1)) * Radius;
				// Stepping cell to cell cuts no corners, so it can only overstate the great circle, and a cell's own
				// width is the floor on how near a cell centre can read
				Assert.GreaterOrEqual(metres[c], latitude - cell, $"face {f} cell {i},{j} at {latitude:F0} m inland");
				Assert.LessOrEqual(metres[c], latitude * 1.12f + cell, $"face {f} cell {i},{j} at {latitude:F0} m inland");
				if (latitude < cell)
				{
					shore = Mathf.Max(shore, metres[c]);
				}
				if (direction.y > 0.999f)
				{
					pole = Mathf.Max(pole, metres[c]);
				}
				inland = Mathf.Max(inland, metres[c]);
			}

			Assert.Less(shore, 2 * cell, "a cell on the shore reads about nothing");
			// The far pole is a quarter of the way round the planet from the equator
			Assert.AreEqual(Radius * Mathf.PI / 2, pole, Radius * Mathf.PI / 2 * 0.12f, "the pole is a quarter circumference inland");
			Assert.Less(inland, 20000, "nowhere runs out to the cap, since every place is within a quarter circumference");
		}

		[Test]
		public void SphereDistanceCrossesTheFaceSeams()
		{
			// One cell of sea, on the edge of the +z face where it meets the -x face
			const int n = 32;
			int count = CubeSphereGrid.FaceCount * n * n;
			int shore = (4 * n + n / 2) * n + 0;
			bool[] sea = new bool[count];
			sea[shore] = true;

			int across = SphereDistance.Neighbour(4, 0, n / 2, -1, 0, n);
			Assert.AreEqual(1, across / (n * n), "a step off the +z face's own edge lands on the -x face");

			float cell = Radius * Mathf.PI / 2 / n;
			float[] metres = SphereDistance.Metres(n, Radius, sea, 20000);
			Assert.Less(metres[across], cell * 1.5f, "the cell over the seam is one cell from the sea, not a world away");
			int further = SphereDistance.Neighbour(1, across % n, across % (n * n) / n, 1, 0, n);
			Assert.Less(metres[further], cell * 3f, "and the one past it is two cells");
			// Without the seams the whole of the -x face would read the cap
			Assert.Less(metres[(1 * n + n / 2) * n + n / 2], 20000, "the middle of the face over the seam is measured too");
		}
	}
}
