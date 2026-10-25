using NUnit.Framework;
using UnityEngine;

namespace Layout
{
	/// The whole-world height map: the planet's map is longitude by latitude the right way round, and every pixel is
	/// the height query at the point it shows. Needs LargeSolarSystem open and Humble Abode's heights baked
	public class WorldHeightMapTests
	{
		private static WorldHeights heights;

		private static WorldHeights Heights => heights ??= WorldHeightsBaker.Load("Humble Abode");

		private static void AssertNear(Vector3 expected, Vector3 actual, string what)
		{
			Assert.Less(Vector3.Distance(expected, actual), 0.01f, $"{what}: {actual} against {expected}");
		}

		/// Longitude 0 is +z and 90 east is +x; latitude runs from the south pole (bottom) to the north (top); every
		/// map point is on the base surface
		[Test]
		public void PlanetMapIsLongitudeByLatitude()
		{
			SphereGrid grid = new SphereGrid(1, 6000, new SphereMesh(1).Vertices);
			Assert.AreEqual(2f, grid.MapAspect);
			AssertNear(new Vector3(0, 0, 6000), grid.MapPoint(0.5f, 0.5f), "the middle");
			AssertNear(new Vector3(6000, 0, 0), grid.MapPoint(0.75f, 0.5f), "90 east");
			AssertNear(new Vector3(-6000, 0, 0), grid.MapPoint(0.25f, 0.5f), "90 west");
			AssertNear(new Vector3(0, 0, -6000), grid.MapPoint(0, 0.5f), "the left edge, 180");
			AssertNear(new Vector3(0, 6000, 0), grid.MapPoint(0.3f, 1), "the top, the north pole");
			AssertNear(new Vector3(0, -6000, 0), grid.MapPoint(0.8f, 0), "the bottom, the south pole");
			Assert.AreEqual(6000f, grid.MapPoint(0.123f, 0.789f).magnitude, 0.01f, "on the base surface");
		}

		/// Every pixel is the query at its centre's point, and the map is twice as wide as it is high
		[Test]
		public void MapPixelsAreTheQuery()
		{
			WorldHeightMap map = WorldHeightMap.Build(Heights, 512);
			Assert.AreEqual(256, map.Height);
			System.Random random = new System.Random(6);
			for (int i = 0; i < 2000; i++)
			{
				int x = random.Next(map.Width);
				int y = random.Next(map.Height);
				float expected = Heights.HeightAt(WorldHeightMap.PixelPoint(Heights.Grid, map.Width, map.Height, x, y));
				Assert.AreEqual(expected, map.At(x, y), $"pixel {x}, {y}");
			}
		}

		/// The map's range lies within the corners' (the ground between corners is never higher or lower than them,
		/// but for the facets' few millimetres of sag)
		[Test]
		public void MapStaysWithinTheCornersRange()
		{
			WorldHeightMap map = WorldHeightMap.Build(Heights, 512);
			float low = float.PositiveInfinity;
			float high = float.NegativeInfinity;
			foreach (float m in Heights.Metres)
			{
				low = Mathf.Min(low, m);
				high = Mathf.Max(high, m);
			}
			Assert.GreaterOrEqual(map.Low, low - 0.02f);
			Assert.LessOrEqual(map.High, high + 0.002f);
			Assert.Greater(map.High - map.Low, (high - low) * 0.5f, "the map sees most of the range");
		}
	}
}
