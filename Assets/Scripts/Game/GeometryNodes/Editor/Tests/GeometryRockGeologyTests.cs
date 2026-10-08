using NUnit.Framework;
using UnityEngine;

namespace Heliopause.GeometryNodes.Editor
{
	/// Rocks from geology (RockGeology) on made-up ground: a hill's tor, a cliff's scree, a valley's stream bed
	public partial class HeliopauseNodesTests
	{
		private const int RockGrid = 60;
		private const float RockCell = 7;

		/// Slopes (degrees) from heights, by central differences
		private static float[] Slopes(float[] height)
		{
			float[] slope = new float[height.Length];
			for (int j = 0; j < RockGrid; j++)
			{
				for (int i = 0; i < RockGrid; i++)
				{
					float H(int a, int b) => height[Mathf.Clamp(b, 0, RockGrid - 1) * RockGrid + Mathf.Clamp(a, 0, RockGrid - 1)];
					float gx = (H(i + 1, j) - H(i - 1, j)) / (2 * RockCell), gy = (H(i, j + 1) - H(i, j - 1)) / (2 * RockCell);
					slope[j * RockGrid + i] = Mathf.Atan(Mathf.Sqrt(gx * gx + gy * gy)) * Mathf.Rad2Deg;
				}
			}
			return slope;
		}

		private static float[] Everywhere(float value)
		{
			float[] d = new float[RockGrid * RockGrid];
			for (int k = 0; k < d.Length; k++)
			{
				d[k] = value;
			}
			return d;
		}

		/// Only the one kind of source switched on
		private static RockGeology.Settings Only(System.Func<RockGeology.Settings, RockGeology.Settings> on)
		{
			RockGeology.Settings s = RockGeology.Settings.Default;
			s.TorChance = s.OutcropChance = s.ErraticChance = s.ScreeChance = s.StreamChance = 0;
			return on(s);
		}

		[Test]
		public void RockGeologyPutsATorOnAHilltopWithBouldersTrailingDownhill()
		{
			// A cone 40 m high in the middle of flat ground
			float[] height = new float[RockGrid * RockGrid];
			for (int k = 0; k < height.Length; k++)
			{
				float r = Vector2.Distance(new Vector2(k % RockGrid, k / RockGrid), new Vector2(30, 30));
				height[k] = Mathf.Max(0, 40 - r * 2.5f);
			}
			byte[] roles = RockGeology.Place(RockGrid, height, Slopes(height), Everywhere(1), 3, 0, Only(s => { s.TorChance = 1; return s; }));
			Assert.AreEqual(RockGeology.Parent, roles[30 * RockGrid + 30], "a boulder on the top");
			foreach (int beside in new[] { 30 * RockGrid + 31, 30 * RockGrid + 29, 31 * RockGrid + 30, 29 * RockGrid + 30 })
			{
				Assert.AreEqual(RockGeology.Parent, roles[beside], "the tor's stack: the cells round the top are boulders too");
			}
			int below = 0, flat = 0;
			for (int k = 0; k < roles.Length; k++)
			{
				if (roles[k] == RockGeology.None || k == 30 * RockGrid + 30)
				{
					continue;
				}
				Assert.Less(height[k], 40, "the group trails down from the top");
				below++;
				flat += height[k] <= 0 ? 1 : 0;
			}
			Assert.Greater(below, 4, "a group, not a lone stone");
			Assert.AreEqual(0, flat, "nothing out on the flat ground");
		}

		[Test]
		public void RockGeologyLaysScreeBelowACliffWithTheBigStonesAtItsFoot()
		{
			// A plateau 60 m up for i < 20, a cliff down over two cells, a talus slope of about 27 degrees below it
			// (3.5 m a cell) for five cells, then gentle ground away
			float[] height = new float[RockGrid * RockGrid];
			for (int k = 0; k < height.Length; k++)
			{
				int i = k % RockGrid;
				height[k] = i < 20 ? 60 : i < 22 ? 60 - (i - 19) * 15 : i < 27 ? 30 - (i - 21) * 3.5f : Mathf.Max(0, 9 - (i - 27) * 0.6f);
			}
			byte[] roles = RockGeology.Place(RockGrid, height, Slopes(height), Everywhere(1), 5, 0, Only(s => { s.ScreeChance = 1; return s; }));
			int scree = 0, upper = 0, upperSize = 0, foot = 0, footSize = 0;
			for (int k = 0; k < roles.Length; k++)
			{
				if (roles[k] == RockGeology.None)
				{
					continue;
				}
				int i = k % RockGrid;
				Assert.GreaterOrEqual(i, 22, "no scree on the plateau or the cliff's face");
				Assert.Less(i, 30, "scree stays near the cliff's foot");
				scree++;
				// The fan's upper talus (i 22 and 23) and its lower part and foot
				if (i <= 23)
				{
					upper++;
					upperSize += roles[k];
				}
				else
				{
					foot++;
					footSize += roles[k];
				}
			}
			Assert.Greater(scree, RockGrid, "a fan all along the cliff");
			Assert.Greater(foot, 0);
			Assert.Greater(footSize / (float)foot, upperSize / (float)Mathf.Max(1, upper), "the bigger stones rolled to the foot");
		}

		[Test]
		public void RockGeologyLinesTheStreamBedsAndLeavesTheSeaBare()
		{
			// A valley running down the grid: its floor along i = 30, the ground falling 0.6 m a cell along j
			float[] height = new float[RockGrid * RockGrid];
			float[] density = Everywhere(1);
			for (int k = 0; k < height.Length; k++)
			{
				int i = k % RockGrid, j = k / RockGrid;
				height[k] = Mathf.Abs(i - 30) * 1.5f + (RockGrid - j) * 0.6f;
				// The bottom rows are the sea
				density[k] = j < 5 ? 0 : 1;
			}
			RockGeology.Settings settings = Only(s =>
			{
				s.StreamChance = 1;
				s.StreamCells = 60;
				return s;
			});
			byte[] roles = RockGeology.Place(RockGrid, height, Slopes(height), density, 7, 0, settings);
			int bed = 0;
			for (int k = 0; k < roles.Length; k++)
			{
				if (roles[k] == RockGeology.None)
				{
					continue;
				}
				Assert.LessOrEqual(Mathf.Abs(k % RockGrid - 30), 1, "stones only in the channel");
				Assert.GreaterOrEqual(k / RockGrid, 5, "none in the sea");
				bed++;
			}
			Assert.Greater(bed, 10, "a stony bed down the valley");
		}
	}
}
