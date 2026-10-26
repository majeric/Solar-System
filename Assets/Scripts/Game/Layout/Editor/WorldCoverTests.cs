using HumbleAbode;
using NUnit.Framework;

namespace Layout
{
	/// Woods and wild over Humble Abode: every wood, wild and rock cell has a cover and nothing else does, each wood
	/// or wild kind grows only in its own climate, and managed coppice lies nearer the places than the natural woods.
	/// Needs every layer up to the land use made
	public class WorldCoverTests
	{
		private static WorldCells cells;
		private static WorldClimate climate;
		private static WorldLandUse landUse;
		private static WorldCover cover;

		private static void Load()
		{
			if (cover != null)
			{
				return;
			}
			cells = WorldCellsBaker.Load("Humble Abode");
			climate = WorldClimateBaker.Load("Humble Abode");
			landUse = WorldLandUseBaker.Load("Humble Abode");
			cover = WorldCover.Work(cells, WorldShoreBaker.Load("Humble Abode"), climate, landUse, CoverSettings.Default);
		}

		/// Woods, wild and rock have a cover; worked land, settlements, water and ice have none
		[Test]
		public void CoverOnlyOnWoodsWildAndRock()
		{
			Load();
			for (int c = 0; c < cells.Count; c++)
			{
				bool covered = landUse.Uses[c] == LandUse.Woodland || landUse.Uses[c] == LandUse.Wild || landUse.Uses[c] == LandUse.Rock;
				Assert.AreEqual(covered, cover.Covers[c] != Cover.None, $"cell {c}, {landUse.Uses[c]}");
			}
		}

		/// Each kind grows in its own climate: rainforest, mangrove, bamboo and savanna in the tropics or warm band,
		/// beech and oak in the temperate, pine, birch and bog in the cold
		[Test]
		public void KindsGrowInTheirClimates()
		{
			Load();
			for (int c = 0; c < cells.Count; c++)
			{
				ClimateBand band = climate.Bands[c];
				switch (cover.Covers[c])
				{
					case Cover.Rainforest:
					case Cover.Mangrove:
					case Cover.Bamboo:
						Assert.AreEqual(ClimateBand.Tropical, band, $"{cover.Covers[c]} at {c}");
						break;
					case Cover.Beech:
					case Cover.Oak:
						Assert.AreEqual(ClimateBand.Temperate, band, $"{cover.Covers[c]} at {c}");
						break;
					case Cover.Pine:
					case Cover.Bog:
						Assert.AreEqual(ClimateBand.Boreal, band, $"{cover.Covers[c]} at {c}");
						break;
					case Cover.Savanna:
						Assert.That(band == ClimateBand.Tropical || band == ClimateBand.Warm, $"savanna at {c}");
						break;
				}
			}
		}

		/// Managed coppice lies nearer the places than the natural woods
		[Test]
		public void CoppiceIsNearerThanTheNaturalWoods()
		{
			Load();
			double coppice = 0;
			double natural = 0;
			int coppiceCount = 0;
			int naturalCount = 0;
			for (int c = 0; c < cells.Count; c++)
			{
				if (landUse.Uses[c] != LandUse.Woodland || float.IsPositiveInfinity(landUse.Reach[c]))
				{
					continue;
				}
				if (cover.Covers[c] == Cover.Coppice)
				{
					coppice += landUse.Reach[c];
					coppiceCount++;
				}
				else
				{
					natural += landUse.Reach[c];
					naturalCount++;
				}
			}
			Assert.Greater(coppiceCount, 0);
			Assert.Greater(naturalCount, 0);
			Assert.Less(coppice / coppiceCount, natural / naturalCount);
		}

		[Test]
		public void CoverRoundTripsThroughBytes()
		{
			Load();
			WorldCover copy = WorldCover.FromBytes(cover.ToBytes());
			Assert.AreEqual(cover.Covers, copy.Covers);
		}
	}
}
