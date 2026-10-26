using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Layout
{
	/// The settlements over Humble Abode: the counts asked for in every province, the capital round the elevator,
	/// each place in one piece of its own province with nothing shared, the research stations on the ice, and places
	/// on gentler ground than the land at large. Needs every layer up to the regions made
	public class WorldSettlementsTests
	{
		private static WorldCells cells;
		private static WorldShore shore;
		private static WorldRegions regions;
		private static WorldSettlements settlements;
		private static Vector3 capital;

		private static void Load()
		{
			if (settlements != null)
			{
				return;
			}
			cells = WorldCellsBaker.Load("Humble Abode");
			shore = WorldShoreBaker.Load("Humble Abode");
			regions = WorldRegionsBaker.Load("Humble Abode");
			capital = WorldSettlementsBaker.CapitalDirection("Humble Abode", SettlementSettings.Default);
			settlements = WorldSettlements.Place(cells, shore, WorldClimateBaker.Load("Humble Abode"), WorldRiversBaker.Load("Humble Abode"), regions,
				SettlementSettings.Default, capital);
		}

		/// One capital; each province its cities, towns and villages; the research stations
		[Test]
		public void EveryProvinceHasItsPlaces()
		{
			Load();
			SettlementSettings s = SettlementSettings.Default;
			int provinces = regions.Seats.Length;
			int[] counts = settlements.Counts();
			Assert.AreEqual(1, counts[(int)SettlementKind.Capital], "the capital");
			Assert.AreEqual(provinces * s.CitiesPerProvince - 1, counts[(int)SettlementKind.City], "cities (the capital is one province's first)");
			Assert.AreEqual(provinces * s.TownsPerProvince, counts[(int)SettlementKind.Town], "towns");
			Assert.AreEqual(provinces * s.VillagesPerProvince, counts[(int)SettlementKind.Village], "villages");
			Assert.AreEqual(s.ResearchStations, counts[(int)SettlementKind.ResearchStation], "research stations");
		}

		/// The capital stands round the space elevator's site
		[Test]
		public void TheCapitalIsAtTheElevator()
		{
			Load();
			Assert.AreNotEqual(Vector3.zero, capital, "the elevator's site is found");
			Settlement place = System.Array.Find(settlements.Places, p => p.kind == SettlementKind.Capital);
			int site = cells.CellAt(capital.normalized * cells.Seeds[0].magnitude);
			Assert.Contains(site, place.cells, "the capital holds the site's cell");
			Assert.AreEqual(SettlementSettings.Default.CapitalCells, place.cells.Length, "the capital's size");
		}

		/// No cell is in two places; each place's cells are in its own province (or the international ice), on land, joined up
		[Test]
		public void PlacesAreWholeAndApart()
		{
			Load();
			HashSet<int> used = new HashSet<int>();
			foreach (Settlement place in settlements.Places)
			{
				HashSet<int> mine = new HashSet<int>(place.cells);
				foreach (int c in place.cells)
				{
					Assert.IsTrue(used.Add(c), "cell " + c + " is in two places");
					Assert.AreEqual(place.province, regions.Region[c], $"{place.kind} at {place.centre}: cell {c} in its province");
					Assert.AreEqual(CellKind.Land, shore.Kinds[c], $"{place.kind} at {place.centre}: cell {c} on land");
				}
				Queue<int> queue = new Queue<int>();
				HashSet<int> reached = new HashSet<int> { place.centre };
				queue.Enqueue(place.centre);
				while (queue.Count > 0)
				{
					int c = queue.Dequeue();
					for (int k = 0; k < cells.CornerCount(c); k++)
					{
						int next = cells.Neighbour(c, k);
						if (mine.Contains(next) && reached.Add(next))
						{
							queue.Enqueue(next);
						}
					}
				}
				Assert.AreEqual(place.cells.Length, reached.Count, $"{place.kind} at {place.centre} is one piece");
			}
		}

		/// Every place fills all the cells its kind asks for: none is founded where it has no room
		[Test]
		public void EveryPlaceIsFullSize()
		{
			Load();
			SettlementSettings s = SettlementSettings.Default;
			foreach (Settlement place in settlements.Places)
			{
				int wanted = place.kind switch
				{
					SettlementKind.Capital => s.CapitalCells,
					SettlementKind.City => s.CityCells,
					SettlementKind.Town => s.TownCells,
					SettlementKind.Village => s.VillageCells,
					_ => s.StationCells,
				};
				Assert.AreEqual(wanted, place.cells.Length, $"{place.kind} at {place.centre}");
			}
		}

		/// Research stations are on the international ice, and nothing else is
		[Test]
		public void StationsAreOnTheIce()
		{
			Load();
			foreach (Settlement place in settlements.Places)
			{
				bool international = place.province == WorldRegions.International;
				Assert.AreEqual(place.kind == SettlementKind.ResearchStation, international, $"{place.kind} at {place.centre}");
			}
		}

		/// Places are founded on gentler ground than the land at large
		[Test]
		public void PlacesChooseGentleGround()
		{
			Load();
			double settled = 0;
			double all = 0;
			int settledCount = 0;
			int allCount = 0;
			for (int c = 0; c < cells.Count; c++)
			{
				if (shore.Kinds[c] != CellKind.Land || regions.Region[c] < 0)
				{
					continue;
				}
				float relief = cells.High[c] - cells.Low[c];
				all += relief;
				allCount++;
				if (settlements.SettlementOf[c] >= 0)
				{
					settled += relief;
					settledCount++;
				}
			}
			Assert.Less(settled / settledCount, all / allCount * 0.8, "settled cells' relief against the land's");
		}

		[Test]
		public void SettlementsRoundTripThroughBytes()
		{
			Load();
			WorldSettlements copy = WorldSettlements.FromBytes(settlements.ToBytes());
			Assert.AreEqual(settlements.Places.Length, copy.Places.Length);
			Assert.AreEqual(settlements.SettlementOf, copy.SettlementOf);
			Assert.AreEqual(settlements.Ring, copy.Ring);
			Assert.AreEqual(settlements.Places[0].cells, copy.Places[0].cells);
		}
	}
}
