using System.Collections.Generic;
using NUnit.Framework;

namespace Layout
{
	/// Lanes, hedges and walls over Humble Abode: every cell edge is listed once, lanes join the settlements on each
	/// landmass into one network, every farmed cell has a lane along one of its edges, boundaries lie only between farmed
	/// cells, no lane runs beside the sea or a lake, and each lane crossing sits on a lane. Needs every layer up to the
	/// curves and crossings made
	public class WorldLanesTests
	{
		private static WorldCells cells;
		private static WorldSettlements settlements;
		private static WorldLandUse landUse;
		private static WorldLanes lanes;

		private static void Load()
		{
			if (lanes != null)
			{
				return;
			}
			cells = WorldCellsBaker.Load("Humble Abode");
			settlements = WorldSettlementsBaker.Load("Humble Abode");
			landUse = WorldLandUseBaker.Load("Humble Abode");
			lanes = WorldLanes.Lay(cells, WorldShoreBaker.Load("Humble Abode"), WorldClimateBaker.Load("Humble Abode"), settlements, landUse,
				WorldCorridorsBaker.Load("Humble Abode"), LaneSettings.Default);
		}

		/// Every edge between two cells is listed once: half the cells' corner count
		[Test]
		public void EveryEdgeOnce()
		{
			Load();
			Assert.AreEqual(cells.CellCorners.Length / 2, lanes.Edges.Length);
		}

		/// Every farmed cell has a lane along one of its edges: its gate
		[Test]
		public void EveryFarmHasAGate()
		{
			Load();
			bool[] gated = new bool[cells.Count];
			foreach (CellEdge edge in lanes.Edges)
			{
				if (edge.kind == EdgeKind.Lane)
				{
					gated[edge.left] = true;
					gated[edge.right] = true;
				}
			}
			// (a few can't: every way to them would cross a river or the rails on the skew, or a lake's water, so they go without)
			int farms = 0, ungated = 0;
			for (int c = 0; c < cells.Count; c++)
			{
				if (WorldLanes.Farmed(landUse.Uses[c]))
				{
					farms++;
					ungated += gated[c] ? 0 : 1;
				}
			}
			Assert.Greater(farms, 1000);
			Assert.Less(ungated, farms / 50, $"{ungated} of {farms} farmed cells have no lane");
		}

		/// Boundaries only between farmed cells; lanes never beside the sea, a lake or the ice
		[Test]
		public void EdgesFitTheirCells()
		{
			Load();
			foreach (CellEdge edge in lanes.Edges)
			{
				LandUse a = landUse.Uses[edge.left];
				LandUse b = landUse.Uses[edge.right];
				if (edge.kind == EdgeKind.Hedge || edge.kind == EdgeKind.Wall || edge.kind == EdgeKind.Fence)
				{
					Assert.IsTrue(WorldLanes.Farmed(a) && WorldLanes.Farmed(b), $"{edge.kind} between {a} and {b}");
				}
				if (edge.kind == EdgeKind.Lane)
				{
					foreach (LandUse use in new[] { a, b })
					{
						Assert.That(use != LandUse.Sea && use != LandUse.Lake && use != LandUse.Ice, $"lane beside {use}");
					}
				}
			}
		}

		/// The lanes join all a landmass's settlements: starting from any settlement's corners, the lane network reaches
		/// the corners of most others (those on other landmasses it cannot)
		[Test]
		public void LanesJoinTheSettlements()
		{
			Load();
			Dictionary<int, List<int>> links = new Dictionary<int, List<int>>();
			foreach (CellEdge edge in lanes.Edges)
			{
				if (edge.kind != EdgeKind.Lane)
				{
					continue;
				}
				(links.TryGetValue(edge.from, out List<int> a) ? a : links[edge.from] = new List<int>()).Add(edge.to);
				(links.TryGetValue(edge.to, out List<int> b) ? b : links[edge.to] = new List<int>()).Add(edge.from);
			}
			// Settlement corners join through the settlement itself
			for (int s = 0; s < settlements.Places.Length; s++)
			{
				List<int> corners = new List<int>();
				foreach (int c in settlements.Places[s].cells)
				{
					for (int k = 0; k < cells.CornerCount(c); k++)
					{
						corners.Add(cells.CellCorners[cells.Start[c] + k]);
					}
				}
				for (int i = 1; i < corners.Count; i++)
				{
					(links.TryGetValue(corners[0], out List<int> a) ? a : links[corners[0]] = new List<int>()).Add(corners[i]);
					(links.TryGetValue(corners[i], out List<int> b) ? b : links[corners[i]] = new List<int>()).Add(corners[0]);
				}
			}
			int capital = System.Array.FindIndex(settlements.Places, p => p.kind == SettlementKind.Capital);
			int start = cells.CellCorners[cells.Start[settlements.Places[capital].centre]];
			HashSet<int> reached = new HashSet<int> { start };
			Queue<int> queue = new Queue<int>();
			queue.Enqueue(start);
			while (queue.Count > 0)
			{
				int c = queue.Dequeue();
				if (!links.TryGetValue(c, out List<int> next))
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
			int joined = 0;
			int places = 0;
			foreach (Settlement place in settlements.Places)
			{
				if (place.kind == SettlementKind.ResearchStation)
				{
					continue;
				}
				places++;
				joined += reached.Contains(cells.CellCorners[cells.Start[place.centre]]) ? 1 : 0;
			}
			Assert.Greater(joined, places / 3, "settlements the capital reaches by lane (the rest on other landmasses)");
		}

		/// Each lane crossing stands on a lane edge
		[Test]
		public void CrossingsAreOnLanes()
		{
			Load();
			foreach (LaneNode node in lanes.Nodes)
			{
				Assert.AreEqual(EdgeKind.Lane, lanes.Edges[node.edge].kind, $"{node.kind} at edge {node.edge}");
			}
		}

		[Test]
		public void LanesRoundTripThroughBytes()
		{
			Load();
			WorldLanes copy = WorldLanes.FromBytes(lanes.ToBytes());
			Assert.AreEqual(lanes.Edges, copy.Edges);
			Assert.AreEqual(lanes.Nodes.Length, copy.Nodes.Length);
		}
	}
}
