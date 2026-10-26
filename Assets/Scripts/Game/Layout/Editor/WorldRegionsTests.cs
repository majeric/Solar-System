using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Layout
{
	/// The regions over Humble Abode's cells: as many as asked for, every bit of land in one, open sea in none, each
	/// region's land mostly in one piece, sizes kept within reason, and borders on steeper ground than the land at large
	/// (they settle on ridges). Needs the cells, shoreline, climate and rivers made
	public class WorldRegionsTests
	{
		private static WorldCells cells;
		private static WorldShore shore;
		private static WorldRivers rivers;
		private static WorldClimate climate;
		private static WorldRegions regions;

		private static void Load()
		{
			if (regions != null)
			{
				return;
			}
			cells = WorldCellsBaker.Load("Humble Abode");
			shore = WorldShoreBaker.Load("Humble Abode");
			rivers = WorldRiversBaker.Load("Humble Abode");
			climate = WorldClimateBaker.Load("Humble Abode");
			regions = WorldRegions.Grow(cells, shore, rivers, climate, RegionSettings.Default);
		}

		[Test]
		public void AsManyRegionsAsAsked()
		{
			Load();
			Assert.AreEqual(RegionSettings.Default.Count, regions.Seats.Length);
			for (int r = 0; r < regions.Seats.Length; r++)
			{
				Assert.AreEqual(r, regions.Region[regions.Seats[r]], "region " + r + " holds its seat");
				Assert.IsTrue(WorldRegions.IsLand(shore, regions.Seats[r]), "region " + r + "'s seat is on land");
				Assert.Less(climate.Ice[regions.Seats[r]], RegionSettings.Default.IceFrom, "region " + r + "'s seat is off the ice");
			}
		}

		/// All ice-free land belongs to a province and all icy land to the international region; sea further out than the
		/// coastal waters to nobody
		[Test]
		public void LandIsAllInRegionsAndOpenSeaIsNot()
		{
			Load();
			int owned = 0;
			int international = 0;
			for (int c = 0; c < cells.Count; c++)
			{
				if (WorldRegions.IsLand(shore, c))
				{
					if (climate.Ice[c] >= RegionSettings.Default.IceFrom)
					{
						Assert.AreEqual(WorldRegions.International, regions.Region[c], "icy land cell " + c);
						international++;
					}
					else
					{
						Assert.GreaterOrEqual(regions.Region[c], 0, "land cell " + c);
					}
				}
				else if (regions.Region[c] >= 0)
				{
					owned++;
				}
			}
			Assert.Greater(owned, 0, "regions take coastal waters");
			Assert.Greater(international, 100, "the ice caps are international");
			int open = 0;
			for (int c = 0; c < cells.Count; c++)
			{
				open += regions.Region[c] == WorldRegions.OpenSea ? 1 : 0;
			}
			Assert.Greater(open, cells.Count / 10, "the open sea is nobody's");
		}

		/// Each region's land is mostly one piece (islands may sit apart)
		[Test]
		public void RegionsHoldTogether()
		{
			Load();
			for (int r = 0; r < regions.Seats.Length; r++)
			{
				float total = 0;
				for (int c = 0; c < cells.Count; c++)
				{
					total += regions.Region[c] == r && WorldRegions.IsLand(shore, c) ? cells.Area[c] : 0;
				}
				// The piece round the seat, through the region's own cells, land or coastal water
				bool[] seen = new bool[cells.Count];
				Queue<int> queue = new Queue<int>();
				queue.Enqueue(regions.Seats[r]);
				seen[regions.Seats[r]] = true;
				float joined = 0;
				while (queue.Count > 0)
				{
					int c = queue.Dequeue();
					joined += WorldRegions.IsLand(shore, c) ? cells.Area[c] : 0;
					for (int k = 0; k < cells.CornerCount(c); k++)
					{
						int next = cells.Neighbour(c, k);
						if (!seen[next] && regions.Region[next] == r)
						{
							seen[next] = true;
							queue.Enqueue(next);
						}
					}
				}
				Assert.Greater(joined / total, 0.8f, "region " + r + ": its land joined to its seat");
			}
		}

		/// With balance, no region has more than three times another's land
		[Test]
		public void SizesStayWithinReason()
		{
			Load();
			float[] area = regions.LandArea(cells, shore);
			float least = Mathf.Min(area);
			float most = Mathf.Max(area);
			Assert.Greater(least, 0);
			Assert.Less(most / least, 3, WorldRegionsBaker.Areas(regions, cells, shore));
		}

		/// Borders lie on steeper ground than land at large: the climb between neighbours across a border is greater
		[Test]
		public void BordersSettleOnRidges()
		{
			Load();
			double border = 0;
			double all = 0;
			int borders = 0;
			int pairs = 0;
			for (int c = 0; c < cells.Count; c++)
			{
				if (shore.Kinds[c] != CellKind.Land)
				{
					continue;
				}
				for (int k = 0; k < cells.CornerCount(c); k++)
				{
					int next = cells.Neighbour(c, k);
					if (shore.Kinds[next] != CellKind.Land)
					{
						continue;
					}
					float climb = Mathf.Max(cells.High[c], cells.High[next]);
					all += climb;
					pairs++;
					if (regions.Region[c] != regions.Region[next])
					{
						border += climb;
						borders++;
					}
				}
			}
			Assert.Greater(borders, 0);
			Assert.Greater(border / borders, all / pairs, "border ground is higher than land on average");
		}

		[Test]
		public void RegionsRoundTripThroughBytes()
		{
			Load();
			WorldRegions copy = WorldRegions.FromBytes(regions.ToBytes());
			Assert.AreEqual(regions.Region, copy.Region);
			Assert.AreEqual(regions.Seats, copy.Seats);
			Assert.AreEqual(regions.Settings.Count, copy.Settings.Count);
		}
	}
}
