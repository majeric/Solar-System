using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Layout
{
	/// The railways over Humble Abode: every city and town on one network, each line a chain of neighbouring cells from
	/// its settlement to the other, the track never steeper than its grade allows, and each step's structure what the
	/// track's height over the ground says it is. Needs every layer up to the settlements made
	public class WorldRoutesTests
	{
		private static WorldCells cells;
		private static WorldShore shore;
		private static WorldRivers rivers;
		private static WorldSettlements settlements;
		private static WorldRoutes routes;

		private static void Load()
		{
			if (routes != null)
			{
				return;
			}
			cells = WorldCellsBaker.Load("Humble Abode");
			shore = WorldShoreBaker.Load("Humble Abode");
			rivers = WorldRiversBaker.Load("Humble Abode");
			settlements = WorldSettlementsBaker.Load("Humble Abode");
			routes = WorldRoutes.Plan(cells, shore, rivers, settlements, RouteSettings.Default);
		}

		/// The capital, every city and every town are joined into one network
		[Test]
		public void EveryCityAndTownIsOnOneNetwork()
		{
			Load();
			Dictionary<int, List<int>> links = new Dictionary<int, List<int>>();
			foreach (Route route in routes.Routes)
			{
				(links.TryGetValue(route.from, out List<int> a) ? a : links[route.from] = new List<int>()).Add(route.to);
				(links.TryGetValue(route.to, out List<int> b) ? b : links[route.to] = new List<int>()).Add(route.from);
			}
			int capital = System.Array.FindIndex(settlements.Places, p => p.kind == SettlementKind.Capital);
			HashSet<int> reached = new HashSet<int> { capital };
			Queue<int> queue = new Queue<int>();
			queue.Enqueue(capital);
			while (queue.Count > 0)
			{
				int s = queue.Dequeue();
				if (!links.TryGetValue(s, out List<int> next))
				{
					continue;
				}
				foreach (int n in next)
				{
					if (reached.Add(n))
					{
						queue.Enqueue(n);
					}
				}
			}
			for (int s = 0; s < settlements.Places.Length; s++)
			{
				SettlementKind kind = settlements.Places[s].kind;
				if (kind == SettlementKind.Capital || kind == SettlementKind.City || kind == SettlementKind.Town)
				{
					Assert.IsTrue(reached.Contains(s), $"{kind} at cell {settlements.Places[s].centre} is on the network");
				}
			}
		}

		/// Each line runs from its settlement's centre to the other's, one neighbour at a time
		[Test]
		public void LinesRunCellToCell()
		{
			Load();
			foreach (Route route in routes.Routes)
			{
				Assert.AreEqual(routes.Stations[route.from], route.cells[0], $"line {route.from}-{route.to} leaves from its station");
				Assert.AreEqual(routes.Stations[route.to], route.cells[route.cells.Length - 1], $"line {route.from}-{route.to} arrives at its station");
				for (int i = 1; i < route.cells.Length; i++)
				{
					bool neighbour = false;
					for (int k = 0; k < cells.CornerCount(route.cells[i - 1]); k++)
					{
						neighbour |= cells.Neighbour(route.cells[i - 1], k) == route.cells[i];
					}
					Assert.IsTrue(neighbour, $"line {route.from}-{route.to}, step {i}");
				}
			}
		}

		/// Every place on the network has one station, a cell of its own; the capital's at its centre (the elevator base's
		/// Central Station), every other's where its first line enters it (the line's next cell outside the place)
		[Test]
		public void EachPlaceHasItsStation()
		{
			Load();
			int stations = 0;
			for (int s = 0; s < settlements.Places.Length; s++)
			{
				int station = routes.Stations[s];
				if (station < 0)
				{
					continue;
				}
				stations++;
				Assert.AreEqual(s, settlements.SettlementOf[station], $"place {s}'s station is its own cell");
				if (settlements.Places[s].kind == SettlementKind.Capital)
				{
					Assert.AreEqual(settlements.Places[s].centre, station);
				}
			}
			Assert.Greater(stations, 10);
			System.Collections.Generic.HashSet<int> firstEntered = new System.Collections.Generic.HashSet<int>();
			foreach (Route route in routes.Routes)
			{
				if (route.cells.Length > 1 && settlements.SettlementOf[route.cells[1]] != route.from)
				{
					firstEntered.Add(route.cells[0]);
				}
				if (route.cells.Length > 1 && settlements.SettlementOf[route.cells[route.cells.Length - 2]] != route.to)
				{
					firstEntered.Add(route.cells[route.cells.Length - 1]);
				}
			}
			for (int s = 0; s < settlements.Places.Length; s++)
			{
				if (routes.Stations[s] >= 0 && settlements.Places[s].kind != SettlementKind.Capital)
				{
					Assert.IsTrue(firstEntered.Contains(routes.Stations[s]), $"place {s}'s station is where a line enters it");
				}
			}
		}

		/// The track climbs no steeper than its line's grade: its kind's, or the steeper one its ends need
		[Test]
		public void TrackKeepsItsGrade()
		{
			Load();
			foreach (Route route in routes.Routes)
			{
				float kind = route.main ? RouteSettings.Default.MainGrade : RouteSettings.Default.BranchGrade;
				Assert.GreaterOrEqual(route.grade, kind - 1e-5f, $"line {route.from}-{route.to}: never gentler than its kind");
				float grade = route.grade;
				for (int i = 1; i < route.cells.Length; i++)
				{
					float run = Vector3.Distance(cells.Seeds[route.cells[i - 1]], cells.Seeds[route.cells[i]]);
					float rise = Mathf.Abs(route.track[i] - route.track[i - 1]);
					Assert.LessOrEqual(rise, grade * run + 0.05f, $"line {route.from}-{route.to}, step {i}");
				}
			}
		}

		/// Each step's structure is what the track's height over the ground says: viaducts high, tunnels deep, the sea
		/// crossed under glass; and the network has some of each on this steep planet
		[Test]
		public void StructuresFollowTheTrack()
		{
			Load();
			foreach (Route route in routes.Routes)
			{
				for (int i = 0; i < route.cells.Length; i++)
				{
					int c = route.cells[i];
					RouteStructure s = route.structures[i];
					if (shore.Kinds[c] == CellKind.Sea || shore.Kinds[c] == CellKind.DeepSea)
					{
						Assert.AreEqual(RouteStructure.SeaCrossing, s, $"line {route.from}-{route.to}, cell {c}");
						continue;
					}
					if (rivers.Lake[c] >= 0 || s == RouteStructure.Bridge)
					{
						continue;
					}
					float offset = route.track[i] - Mathf.Max(cells.Mean[c], shore.Settings.SeaLevel);
					if (s == RouteStructure.Viaduct)
					{
						Assert.GreaterOrEqual(offset, RouteSettings.Default.ViaductFrom - 0.01f);
					}
					if (s == RouteStructure.Tunnel)
					{
						Assert.LessOrEqual(offset, -RouteSettings.Default.TunnelFrom + 0.01f);
					}
					if (s == RouteStructure.Plain)
					{
						Assert.Less(Mathf.Abs(offset), 1.3f);
					}
				}
			}
			float[] lengths = routes.Lengths(cells);
			Assert.Greater(lengths[(int)RouteStructure.Plain], 0, "plain track");
			Assert.Greater(lengths[(int)RouteStructure.Tunnel] + lengths[(int)RouteStructure.Viaduct], 0, "tunnels or viaducts on a steep planet");
		}

		/// No line comes back to a cell it has left: no spirals in place
		[Test]
		public void LinesNeverDoubleBack()
		{
			Load();
			foreach (Route route in routes.Routes)
			{
				HashSet<int> seen = new HashSet<int>();
				foreach (int c in route.cells)
				{
					Assert.IsTrue(seen.Add(c), $"line {route.from}-{route.to} comes back to cell {c}");
				}
			}
		}

		[Test]
		public void RoutesRoundTripThroughBytes()
		{
			Load();
			WorldRoutes copy = WorldRoutes.FromBytes(routes.ToBytes());
			Assert.AreEqual(routes.Routes.Length, copy.Routes.Length);
			Assert.AreEqual(routes.Routes[0].cells, copy.Routes[0].cells);
			Assert.AreEqual(routes.Routes[0].track, copy.Routes[0].track);
			Assert.AreEqual(routes.Routes[0].structures, copy.Routes[0].structures);
		}
	}
}
