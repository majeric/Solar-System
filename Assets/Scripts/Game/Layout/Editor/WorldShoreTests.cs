using NUnit.Framework;
using UnityEngine;

namespace Layout
{
	/// The shoreline over Humble Abode's cells: every cell labelled by its ground against the sea, a land cell never
	/// next to a sea cell, a higher sea leaving less land, and the sea level and the planet's ocean level converting
	/// both ways as the generator has it. Needs the heights baked and the cells made
	public class WorldShoreTests
	{
		private static WorldCells cells;

		private static WorldCells Cells => cells ??= WorldCellsBaker.Load("Humble Abode");

		private static ShoreSettings At(float sea) => new ShoreSettings { SeaLevel = sea, DeepBelow = 100 };

		[Test]
		public void CellsAreLabelledByTheirGround()
		{
			WorldShore shore = WorldShore.Label(Cells, At(0));
			for (int c = 0; c < Cells.Count; c++)
			{
				CellKind expected = Cells.Low[c] > 0 ? CellKind.Land : Cells.High[c] > 0 ? CellKind.Shore : -Cells.Mean[c] > 100 ? CellKind.DeepSea : CellKind.Sea;
				Assert.AreEqual(expected, shore.Kinds[c], "cell " + c);
			}
		}

		/// Neighbours share their corners, so the coast always runs through a shore cell between land and sea
		[Test]
		public void LandNeverBordersTheSea()
		{
			foreach (float sea in new[] { -150f, -50f, 0f })
			{
				WorldShore shore = WorldShore.Label(Cells, At(sea));
				for (int c = 0; c < Cells.Count; c++)
				{
					if (shore.Kinds[c] != CellKind.Land)
					{
						continue;
					}
					for (int k = 0; k < Cells.CornerCount(c); k++)
					{
						CellKind next = shore.Kinds[Cells.Neighbour(c, k)];
						Assert.That(next == CellKind.Land || next == CellKind.Shore, $"sea at {sea} m: land cell {c} borders {next}");
					}
				}
			}
		}

		/// There are shore cells all along the coasts, and every kind is present
		[Test]
		public void EveryKindIsPresent()
		{
			int[] counts = WorldShore.Label(Cells, At(0)).Counts();
			for (int kind = 0; kind < 4; kind++)
			{
				Assert.Greater(counts[kind], 100, ((CellKind)kind).ToString());
			}
		}

		/// Raising the sea never adds land
		[Test]
		public void AHigherSeaLeavesLessLand()
		{
			int before = int.MaxValue;
			foreach (float sea in new[] { -300f, -150f, -50f, 0f })
			{
				int land = WorldShore.Label(Cells, At(sea)).Counts()[(int)CellKind.Land];
				Assert.LessOrEqual(land, before, $"land with the sea at {sea} m");
				before = land;
			}
		}

		/// The sea level and the planet's ocean level are one setting seen two ways: ocean level 0 is the lowest
		/// ground, 1 the radius
		[Test]
		public void SeaLevelAndOceanLevelConvert()
		{
			const float lowest = -489.6f;
			Assert.AreEqual(lowest, WorldShoreBaker.SeaLevelFor(lowest, 0), 1e-3f);
			Assert.AreEqual(0, WorldShoreBaker.SeaLevelFor(lowest, 1), 1e-3f);
			foreach (float sea in new[] { -400f, -123.4f, -5f, 0f })
			{
				Assert.AreEqual(sea, WorldShoreBaker.SeaLevelFor(lowest, WorldShoreBaker.OceanLevelFor(lowest, sea)), 1e-3f);
			}
		}

		[Test]
		public void ShoreRoundTripsThroughBytes()
		{
			WorldShore shore = WorldShore.Label(Cells, new ShoreSettings { SeaLevel = -42.5f, DeepBelow = 77 });
			WorldShore copy = WorldShore.FromBytes(shore.ToBytes());
			Assert.AreEqual(-42.5f, copy.Settings.SeaLevel);
			Assert.AreEqual(77f, copy.Settings.DeepBelow);
			Assert.AreEqual(shore.Kinds, copy.Kinds);
		}
	}
}
