using HumbleAbode;
using NUnit.Framework;
using UnityEngine;

namespace Layout
{
	/// The climate over Humble Abode's cells: each cell is the game's own climate table at its seed, the distance to the
	/// sea grows inland step by step, the bands run from the equator to the poles, and the coasts are wetter. Needs
	/// the heights, cells and shoreline made, and LargeSolarSystem open
	public class WorldClimateTests
	{
		private static WorldCells cells;
		private static WorldShore shore;
		private static ClimateSettings settings;
		private static WorldClimate climate;

		private static void Load()
		{
			if (climate != null)
			{
				return;
			}
			cells = WorldCellsBaker.Load("Humble Abode");
			shore = WorldShoreBaker.Load("Humble Abode");
			settings = WorldClimateBaker.SettingsFor("Humble Abode", shore.Settings.SeaLevel);
			climate = WorldClimate.Work(cells, shore, settings);
		}

		/// Every cell is what the shared climate table says for its seed, height above the sea and distance to the sea
		[Test]
		public void CellsAreTheGamesClimate()
		{
			Load();
			for (int c = 0; c < cells.Count; c += 37)
			{
				ClimateSample sample = Climate.Sample(cells.Seeds[c], Mathf.Max(0, cells.Mean[c] - shore.Settings.SeaLevel), climate.SeaDistance[c], settings);
				Assert.AreEqual(sample.Dominant, climate.Bands[c], "cell " + c);
				Assert.AreEqual(sample.wetness, climate.Wetness[c], 1e-6f, "cell " + c);
				Assert.AreEqual(sample.ice, climate.Ice[c], 1e-6f, "cell " + c);
			}
		}

		/// Shore and sea cells are at the sea; inland, the distance never jumps by more than the step between seeds
		[Test]
		public void SeaDistanceGrowsInlandStepByStep()
		{
			Load();
			for (int c = 0; c < cells.Count; c++)
			{
				if (shore.Kinds[c] != CellKind.Land)
				{
					Assert.AreEqual(0f, climate.SeaDistance[c], "cell " + c);
					continue;
				}
				Assert.Greater(climate.SeaDistance[c], 0f, "land cell " + c);
				Assert.IsFalse(float.IsPositiveInfinity(climate.SeaDistance[c]), "land cell " + c + " reaches the sea");
				for (int k = 0; k < cells.CornerCount(c); k++)
				{
					int next = cells.Neighbour(c, k);
					float step = Vector3.Distance(cells.Seeds[c], cells.Seeds[next]);
					Assert.LessOrEqual(Mathf.Abs(climate.SeaDistance[c] - climate.SeaDistance[next]), step + 0.01f, $"cells {c} and {next}");
				}
			}
		}

		/// On average the bands lie in order from the equator to the poles
		[Test]
		public void BandsRunFromTheEquatorToThePoles()
		{
			Load();
			float[] sum = new float[5];
			int[] count = new int[5];
			for (int c = 0; c < cells.Count; c++)
			{
				if (shore.Kinds[c] == CellKind.Land)
				{
					sum[(int)climate.Bands[c]] += Climate.Latitude(cells.Seeds[c]);
					count[(int)climate.Bands[c]]++;
				}
			}
			float before = -1;
			for (int b = 0; b < 5; b++)
			{
				if (count[b] == 0)
				{
					continue;
				}
				float mean = sum[b] / count[b];
				Assert.Greater(mean, before, $"{(ClimateBand)b}'s mean latitude");
				before = mean;
			}
		}

		/// Land near the sea is wetter than land far inland
		[Test]
		public void CoastsAreWetter()
		{
			Load();
			float near = 0;
			float far = 0;
			int nearCount = 0;
			int farCount = 0;
			for (int c = 0; c < cells.Count; c++)
			{
				if (shore.Kinds[c] != CellKind.Land)
				{
					continue;
				}
				if (climate.SeaDistance[c] < 250)
				{
					near += climate.Wetness[c];
					nearCount++;
				}
				else if (climate.SeaDistance[c] > 1000)
				{
					far += climate.Wetness[c];
					farCount++;
				}
			}
			Assert.Greater(nearCount, 100);
			Assert.Greater(farCount, 100);
			Assert.Greater(near / nearCount, far / farCount);
		}

		[Test]
		public void ClimateRoundTripsThroughBytes()
		{
			Load();
			WorldClimate copy = WorldClimate.FromBytes(climate.ToBytes());
			Assert.AreEqual(climate.Bands, copy.Bands);
			Assert.AreEqual(climate.Wetness, copy.Wetness);
			Assert.AreEqual(climate.Ice, copy.Ice);
			Assert.AreEqual(climate.SeaDistance, copy.SeaDistance);
		}
	}
}
