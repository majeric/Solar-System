using NUnit.Framework;
using UnityEngine;

namespace Layout
{
	/// Rivers and lakes over Humble Abode's cells: every land cell drains to the sea without going round in circles,
	/// the water only ever goes down, nothing is lost on the way, rivers grow downstream, and lakes sit in hollows.
	/// Needs the cells, shoreline and climate made
	public class WorldRiversTests
	{
		private static WorldCells cells;
		private static WorldShore shore;
		private static WorldRivers rivers;

		private static void Load()
		{
			if (rivers != null)
			{
				return;
			}
			cells = WorldCellsBaker.Load("Humble Abode");
			shore = WorldShoreBaker.Load("Humble Abode");
			rivers = WorldRivers.Work(cells, shore, WorldClimateBaker.Load("Humble Abode"), RiverSettings.Default);
		}

		/// Following the water from any land cell reaches the sea, in fewer steps than there are cells
		[Test]
		public void EveryLandCellDrainsToTheSea()
		{
			Load();
			for (int c = 0; c < cells.Count; c++)
			{
				if (shore.Kinds[c] != CellKind.Land)
				{
					Assert.AreEqual(-1, rivers.Downstream[c], "the sea and shore drain nowhere: cell " + c);
					continue;
				}
				int here = c;
				int steps = 0;
				while (rivers.Downstream[here] >= 0)
				{
					here = rivers.Downstream[here];
					Assert.Less(++steps, cells.Count, "cell " + c + " goes round in circles");
				}
				Assert.AreNotEqual(CellKind.Land, shore.Kinds[here], "cell " + c + " ends on land");
			}
		}

		/// Each step downstream is to a neighbour, at a lower water level
		[Test]
		public void WaterOnlyGoesDown()
		{
			Load();
			for (int c = 0; c < cells.Count; c++)
			{
				int next = rivers.Downstream[c];
				if (next < 0)
				{
					continue;
				}
				bool neighbour = false;
				for (int k = 0; k < cells.CornerCount(c); k++)
				{
					neighbour |= cells.Neighbour(c, k) == next;
				}
				Assert.IsTrue(neighbour, "cell " + c + " drains to a neighbour");
				Assert.Less(rivers.Level[next], rivers.Level[c], "cell " + c);
				Assert.GreaterOrEqual(rivers.Level[c], cells.Low[c], "cell " + c + ": water is never under the ground");
			}
		}

		/// All the rain that falls on the land reaches the sea
		[Test]
		public void NoWaterIsLost()
		{
			Load();
			double fallen = 0;
			double reaching = 0;
			WorldClimate climate = WorldClimateBaker.Load("Humble Abode");
			for (int c = 0; c < cells.Count; c++)
			{
				if (shore.Kinds[c] == CellKind.Land)
				{
					fallen += cells.Area[c] / 10000 * climate.Wetness[c];
				}
				else
				{
					reaching += rivers.Flow[c];
				}
			}
			Assert.AreEqual(1, reaching / fallen, 1e-4);
		}

		/// A river carries at least as much downstream as up, and is at least as wide
		[Test]
		public void RiversGrowDownstream()
		{
			Load();
			int checkedCells = 0;
			for (int c = 0; c < cells.Count; c++)
			{
				int next = rivers.Downstream[c];
				if (rivers.IsRiver(c) && next >= 0 && rivers.IsRiver(next))
				{
					Assert.GreaterOrEqual(rivers.Flow[next], rivers.Flow[c], "cell " + c);
					Assert.GreaterOrEqual(rivers.Width(next), rivers.Width(c), "cell " + c);
					checkedCells++;
				}
			}
			Assert.Greater(checkedCells, 50, "there are rivers to check");
		}

		/// A lake's cells lie under its surface, at least the lake depth down at their lowest
		[Test]
		public void LakesSitInHollows()
		{
			Load();
			for (int c = 0; c < cells.Count; c++)
			{
				int lake = rivers.Lake[c];
				if (lake < 0)
				{
					continue;
				}
				Assert.AreEqual(CellKind.Land, shore.Kinds[c], "lakes are on land: cell " + c);
				Assert.GreaterOrEqual(rivers.LakeSurface[lake] - cells.Low[c], RiverSettings.Default.LakeDepth - 0.01f, "cell " + c);
			}
		}

		[Test]
		public void RiversRoundTripThroughBytes()
		{
			Load();
			WorldRivers copy = WorldRivers.FromBytes(rivers.ToBytes());
			Assert.AreEqual(rivers.Downstream, copy.Downstream);
			Assert.AreEqual(rivers.Level, copy.Level);
			Assert.AreEqual(rivers.Flow, copy.Flow);
			Assert.AreEqual(rivers.Lake, copy.Lake);
			Assert.AreEqual(rivers.LakeSurface, copy.LakeSurface);
			Assert.AreEqual(rivers.Settings.RiverFrom, copy.Settings.RiverFrom);
		}
	}
}
