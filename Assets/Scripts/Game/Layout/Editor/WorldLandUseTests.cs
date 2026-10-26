using NUnit.Framework;
using UnityEngine;

namespace Layout
{
	/// Land use over Humble Abode: every cell has a use, the settlements, ice, lakes and sea keep theirs, fields lie
	/// only on gentle ground, the worked land grades outward from the places (gardens nearest, the wild furthest), and
	/// the farmland takes more room than the settlements. Needs every layer up to the settlements made
	public class WorldLandUseTests
	{
		private static WorldCells cells;
		private static WorldShore shore;
		private static WorldRegions regions;
		private static WorldSettlements settlements;
		private static WorldLandUse landUse;

		private static void Load()
		{
			if (landUse != null)
			{
				return;
			}
			cells = WorldCellsBaker.Load("Humble Abode");
			shore = WorldShoreBaker.Load("Humble Abode");
			regions = WorldRegionsBaker.Load("Humble Abode");
			settlements = WorldSettlementsBaker.Load("Humble Abode");
			landUse = WorldLandUse.Work(cells, shore, WorldClimateBaker.Load("Humble Abode"), WorldRiversBaker.Load("Humble Abode"), regions, settlements, LandUseSettings.Default);
		}

		/// Settled cells are settlements, the ice is ice, the sea is sea
		[Test]
		public void FixedUsesAreKept()
		{
			Load();
			for (int c = 0; c < cells.Count; c++)
			{
				if (settlements.SettlementOf[c] >= 0)
				{
					Assert.AreEqual(LandUse.Settlement, landUse.Uses[c], "cell " + c);
				}
				else if (shore.Kinds[c] == CellKind.Sea || shore.Kinds[c] == CellKind.DeepSea)
				{
					Assert.AreEqual(LandUse.Sea, landUse.Uses[c], "cell " + c);
				}
				else if (regions.Region[c] == WorldRegions.International && landUse.Uses[c] != LandUse.Lake)
				{
					Assert.AreEqual(LandUse.Ice, landUse.Uses[c], "cell " + c);
				}
			}
		}

		/// Fields only on ground gentler than the field slope; terraces never on ground steeper than theirs
		[Test]
		public void UsesFollowTheSlope()
		{
			Load();
			LandUseSettings s = LandUseSettings.Default;
			for (int c = 0; c < cells.Count; c++)
			{
				float slope = WorldLandUse.Slope(cells, c);
				if (landUse.Uses[c] == LandUse.Fields)
				{
					Assert.Less(slope, s.FieldSlope, "field cell " + c);
				}
				if (landUse.Uses[c] == LandUse.Terraces)
				{
					Assert.Less(slope, s.TerraceSlope, "terrace cell " + c);
				}
			}
		}

		/// On average gardens are nearest the places, then fields, then rough pasture, then the wild
		[Test]
		public void LandGradesOutward()
		{
			Load();
			LandUse[] order = { LandUse.Gardens, LandUse.Fields, LandUse.RoughPasture, LandUse.Wild };
			float before = -1;
			foreach (LandUse use in order)
			{
				double sum = 0;
				int count = 0;
				for (int c = 0; c < cells.Count; c++)
				{
					if (landUse.Uses[c] == use && !float.IsPositiveInfinity(landUse.Reach[c]))
					{
						sum += landUse.Reach[c];
						count++;
					}
				}
				Assert.Greater(count, 0, use + " exists");
				float mean = (float)(sum / count);
				Assert.Greater(mean, before, use + "'s mean distance in reaches");
				before = mean;
			}
		}

		/// The farmland round the places takes more room than the places themselves
		[Test]
		public void FarmsOutgrowTheTowns()
		{
			Load();
			int[] counts = landUse.Counts();
			int worked = counts[(int)LandUse.Gardens] + counts[(int)LandUse.Fields] + counts[(int)LandUse.Orchards] + counts[(int)LandUse.Terraces] + counts[(int)LandUse.Pasture];
			Assert.Greater(worked, counts[(int)LandUse.Settlement]);
		}

		[Test]
		public void LandUseRoundTripsThroughBytes()
		{
			Load();
			WorldLandUse copy = WorldLandUse.FromBytes(landUse.ToBytes());
			Assert.AreEqual(landUse.Uses, copy.Uses);
			Assert.AreEqual(landUse.WorkedFrom, copy.WorkedFrom);
			Assert.AreEqual(landUse.Reach, copy.Reach);
		}
	}
}
