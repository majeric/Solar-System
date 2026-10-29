using NUnit.Framework;
using UnityEngine;

namespace Layout
{
	/// Lakes, ponds and rivers on Humble Abode's height grid (WorldLakes): every lake's corners lie under its water, the
	/// basin Majeric found by cell 8431 holds a pond, and no river's course climbs (it runs into a lake and out at its
	/// lowest rim instead). Needs the heights, cells, shoreline, climate and lakes made
	public class WorldLakesTests
	{
		private static WorldHeights heights;
		private static WorldLakes lakes;

		private static void Load()
		{
			if (lakes != null)
			{
				return;
			}
			heights = WorldHeightsBaker.Load("Humble Abode");
			lakes = WorldLakesBaker.Load("Humble Abode");
		}

		[Test]
		public void LakesLieUnderTheirWater()
		{
			Load();
			Assert.Greater(lakes.Lakes.Length, 0, "no lakes found");
			foreach (Lake lake in lakes.Lakes)
			{
				foreach (int c in lake.corners)
				{
					Assert.Less(heights.Metres[c], lake.surface, "a lake corner stands over its water");
				}
			}
		}

		/// Majeric, 2026-10-26: "See how the river goes down the basin and then back up?" (by cell 8431)
		[Test]
		public void TheBasinByCell8431HoldsAPond()
		{
			Load();
			Vector3 basin = new Vector3(-3645, 869, 4851).normalized;
			float nearest = float.MaxValue;
			foreach (Lake lake in lakes.Lakes)
			{
				foreach (int c in lake.corners)
				{
					nearest = Mathf.Min(nearest, Vector3.Angle(heights.Grid.Place(c, 0), basin) * Mathf.Deg2Rad * 6000);
				}
			}
			Assert.Less(nearest, 250, "no pond in the basin");
		}

		/// Along every course the ground never rises more than a grid step's worth of noise over the lowest so far
		[Test]
		public void RiversNeverClimb()
		{
			Load();
			int climbs = 0;
			foreach (RiverCourse course in lakes.Rivers)
			{
				float lowest = float.MaxValue;
				foreach (Vector3 p in course.points)
				{
					float ground = heights.HeightAt(p);
					climbs += ground > lowest + 1 ? 1 : 0;
					lowest = Mathf.Min(lowest, ground);
				}
			}
			Assert.AreEqual(0, climbs, "points on a river course a metre or more over the lowest ground above them");
		}
	}
}
