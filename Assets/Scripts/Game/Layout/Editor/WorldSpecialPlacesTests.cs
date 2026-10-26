using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Layout
{
	/// Special places over Humble Abode: every settlement has one hero at its centre, landmarks and ancient sites stand
	/// outside the settlements and keep their distance, each landmark is what its cell says (a summit a local top, a
	/// waterfall on a river that drops, a lighthouse on the shore, a folly in a lake), and ancient sites are never on
	/// farmland. Needs every layer up to the woods and wild made
	public class WorldSpecialPlacesTests
	{
		private static WorldCells cells;
		private static WorldShore shore;
		private static WorldRivers rivers;
		private static WorldSettlements settlements;
		private static WorldLandUse landUse;
		private static WorldSpecialPlaces special;

		private static void Load()
		{
			if (special != null)
			{
				return;
			}
			cells = WorldCellsBaker.Load("Humble Abode");
			shore = WorldShoreBaker.Load("Humble Abode");
			rivers = WorldRiversBaker.Load("Humble Abode");
			settlements = WorldSettlementsBaker.Load("Humble Abode");
			landUse = WorldLandUseBaker.Load("Humble Abode");
			special = WorldSpecialPlaces.Find(cells, shore, rivers, WorldRegionsBaker.Load("Humble Abode"), settlements, WorldRoutesBaker.Load("Humble Abode"), landUse,
				WorldCoverBaker.Load("Humble Abode"), SpecialPlaceSettings.Default);
		}

		/// Every settlement but the research stations has exactly one hero, at its centre
		[Test]
		public void EverySettlementHasItsHero()
		{
			Load();
			Dictionary<int, int> heroes = new Dictionary<int, int>();
			foreach (SpecialPlace place in special.Places)
			{
				if (WorldSpecialPlaces.IsHero(place.kind))
				{
					heroes[place.settlement] = heroes.TryGetValue(place.settlement, out int n) ? n + 1 : 1;
					Assert.AreEqual(settlements.Places[place.settlement].centre, place.cell, $"{place.kind} at its settlement's centre");
				}
			}
			for (int s = 0; s < settlements.Places.Length; s++)
			{
				int expected = settlements.Places[s].kind == SettlementKind.ResearchStation ? 0 : 1;
				Assert.AreEqual(expected, heroes.TryGetValue(s, out int n) ? n : 0, $"{settlements.Places[s].kind} {s}'s heroes");
			}
		}

		/// Landmarks and ancient sites stand outside the settlements and keep their distance from each other
		[Test]
		public void LandmarksKeepApart()
		{
			Load();
			List<SpecialPlace> others = special.Places.Where(p => !WorldSpecialPlaces.IsHero(p.kind)).ToList();
			Assert.Greater(others.Count, 10);
			for (int i = 0; i < others.Count; i++)
			{
				Assert.AreEqual(-1, settlements.SettlementOf[others[i].cell], $"{others[i].kind} at {others[i].cell} outside the settlements");
				for (int j = i + 1; j < others.Count; j++)
				{
					float apart = Vector3.Distance(cells.Seeds[others[i].cell], cells.Seeds[others[j].cell]);
					Assert.GreaterOrEqual(apart, SpecialPlaceSettings.Default.Spacing - 0.01f, $"{others[i].kind} and {others[j].kind}");
				}
			}
		}

		/// Each landmark is what its cell says it is
		[Test]
		public void LandmarksFitTheirGround()
		{
			Load();
			foreach (SpecialPlace place in special.Places)
			{
				int c = place.cell;
				switch (place.kind)
				{
					case SpecialKind.Summit:
						for (int k = 0; k < cells.CornerCount(c); k++)
						{
							Assert.LessOrEqual(cells.High[cells.Neighbour(c, k)], cells.High[c], $"summit {c} is a local top");
						}
						break;
					case SpecialKind.Waterfall:
						Assert.IsTrue(rivers.IsRiver(c), $"waterfall {c} on a river");
						Assert.GreaterOrEqual(cells.Low[c] - cells.Low[rivers.Downstream[c]], SpecialPlaceSettings.Default.WaterfallDrop, $"waterfall {c} drops");
						break;
					case SpecialKind.Lighthouse:
						Assert.AreEqual(CellKind.Shore, shore.Kinds[c], $"lighthouse {c} on the shore");
						break;
					case SpecialKind.LakeFolly:
						Assert.GreaterOrEqual(rivers.Lake[c], 0, $"folly {c} in a lake");
						break;
				}
			}
		}

		/// Ancient sites lie in the woods, the wild or the rock, never on farmland
		[Test]
		public void AncientSitesAreInTheWild()
		{
			Load();
			int ancient = 0;
			foreach (SpecialPlace place in special.Places)
			{
				if (WorldSpecialPlaces.IsAncient(place.kind))
				{
					Assert.IsTrue(WorldSpecialPlaces.Untended(landUse.Uses[place.cell]), $"{place.kind} at {place.cell} on {landUse.Uses[place.cell]}");
					ancient++;
				}
			}
			Assert.Greater(ancient, 0);
		}

		[Test]
		public void SpecialPlacesRoundTripThroughBytes()
		{
			Load();
			WorldSpecialPlaces copy = WorldSpecialPlaces.FromBytes(special.ToBytes());
			Assert.AreEqual(special.Places.Length, copy.Places.Length);
			for (int i = 0; i < special.Places.Length; i++)
			{
				Assert.AreEqual(special.Places[i].kind, copy.Places[i].kind);
				Assert.AreEqual(special.Places[i].cell, copy.Places[i].cell);
				Assert.AreEqual(special.Places[i].settlement, copy.Places[i].settlement);
			}
		}
	}
}
