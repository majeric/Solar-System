using NUnit.Framework;
using UnityEngine;

namespace Layout
{
	/// The cell plans: one for every cell, each standing alone in its own frame and agreeing with the world layers it
	/// was cut from (its corners where the cells have them, its edges what the lanes say, every railway point inside a
	/// piece of the cell it falls in), small, and quick to read at random. Needs every layer up to the claims made and
	/// the pack written
	public class CellPackTests
	{
		private static WorldCells cells;
		private static CellPack.Reader reader;

		private static void Load()
		{
			cells ??= WorldCellsBaker.Load("Humble Abode");
			reader ??= new CellPack.Reader(CellPackBaker.PathFor("Humble Abode"));
		}

		[Test]
		public void EveryCellHasItsPlan()
		{
			Load();
			Assert.AreEqual(cells.Count, reader.Count);
			for (int c = 0; c < cells.Count; c += 997)
			{
				Assert.AreEqual(c, reader.Read(c).cell);
			}
		}

		/// A plan's corners, taken back from its own frame, are where the cells have them (to a centimetre)
		[Test]
		public void CornersComeBackFromTheFrame()
		{
			Load();
			for (int c = 0; c < cells.Count; c += 131)
			{
				CellPlan plan = reader.Read(c);
				for (int k = 0; k < plan.corners.Length; k++)
				{
					Assert.Less(Vector3.Distance(plan.ToWorld(plan.corners[k]), cells.Corner(c, k)), 0.01f, $"cell {c}, corner {k}");
				}
			}
		}

		/// Each plan's edges say what the lanes layer says runs along them
		[Test]
		public void EdgesMatchTheLanes()
		{
			Load();
			WorldLanes lanes = WorldLanesBaker.Load("Humble Abode");
			foreach (CellEdge edge in lanes.Edges)
			{
				if (edge.left % 53 != 0)
				{
					continue;
				}
				CellPlan plan = reader.Read(edge.left);
				int k = System.Array.IndexOf(plan.neighbours, edge.right);
				Assert.GreaterOrEqual(k, 0, $"cell {edge.left} knows its neighbour {edge.right}");
				Assert.AreEqual(edge.kind, plan.edges[k], $"edge {edge.left}-{edge.right}");
			}
		}

		/// Where lanes meet (Junctions): every lane keeps some path of its own between its ends, stops short of a corner
		/// where it meets another and goes past one where it ends; every patch starts at a corner of a cell round it and
		/// stays within a few lane widths of it; and there are patches at all
		[Test]
		public void LanesMeetAtJunctions()
		{
			Load();
			int patches = 0;
			for (int c = 0; c < cells.Count; c += 7)
			{
				CellPlan plan = reader.Read(c);
				Assert.IsNotNull(plan.laneEnds, $"cell {c} has its lane ends (cell plans version 8)");
				for (int k = 0; k < plan.corners.Length; k++)
				{
					if (plan.edges[k] != EdgeKind.Lane)
					{
						continue;
					}
					float length = (plan.corners[(k + 1) % plan.corners.Length] - plan.corners[k]).magnitude;
					Vector2 ends = plan.laneEnds[k];
					Assert.Less(ends.x + ends.y, length, $"cell {c}, edge {k}: some path between its ends");
					Assert.GreaterOrEqual(ends.x, -plan.laneWidth / 2 - 1e-3f, $"cell {c}, edge {k}");
					Assert.GreaterOrEqual(ends.y, -plan.laneWidth / 2 - 1e-3f, $"cell {c}, edge {k}");
				}
				foreach (CellJunction junction in plan.junctions)
				{
					patches++;
					Assert.GreaterOrEqual(junction.points.Length, 4, $"cell {c}: a patch has the node and three points round it at least");
					foreach (Vector2 p in junction.points)
					{
						Assert.Less((p - junction.points[0]).magnitude, 30, $"cell {c}: a patch stays near its node");
					}
				}
				foreach (CellPath way in plan.paths)
				{
					Assert.Less(way.trimA + way.trimB, (way.b - way.a).magnitude + 1e-3f, $"cell {c}: a town way keeps some paving between its ends");
				}
			}
			Assert.Greater(patches, 0);
		}

		/// Every railway point lies on a piece of railway in the plan of the cell it falls in, so the strips carry on
		/// unbroken from cell to cell
		[Test]
		public void StripsCarryOnFromCellToCell()
		{
			Load();
			WorldCorridors corridors = WorldCorridorsBaker.Load("Humble Abode");
			int checkedPoints = 0;
			foreach (Corridor corridor in corridors.Corridors)
			{
				if (!WorldCorridors.IsRailway(corridor.kind))
				{
					continue;
				}
				for (int i = 0; i < corridor.points.Length; i += 7)
				{
					int cell = cells.CellAt(corridor.points[i]);
					CellPlan plan = reader.Read(cell);
					Vector2 local = CellPlan.ToLocal(plan.seed, corridor.points[i]);
					bool found = false;
					foreach (CellPiece piece in plan.pieces)
					{
						if (piece.kind != corridor.kind)
						{
							continue;
						}
						foreach (Vector2 p in piece.points)
						{
							found |= (p - local).sqrMagnitude < 1e-4f;
						}
					}
					Assert.IsTrue(found, $"railway point {i} in cell {cell}'s plan");
					checkedPoints++;
				}
			}
			Assert.Greater(checkedPoints, 100);
		}

		/// The whole pack is small, no record is large, and reading cells at random is quick
		[Test]
		public void PackIsSmallAndQuick()
		{
			Load();
			long total = new System.IO.FileInfo(CellPackBaker.PathFor("Humble Abode")).Length;
			Assert.Less(total, 60L * 1024 * 1024, "the whole pack");
			long largest = 0;
			for (int c = 0; c < reader.Count; c++)
			{
				largest = System.Math.Max(largest, reader.Size(c));
			}
			Assert.Less(largest, 128 * 1024, "the largest record");
			System.Random random = new System.Random(9);
			System.Diagnostics.Stopwatch timer = System.Diagnostics.Stopwatch.StartNew();
			for (int i = 0; i < 200; i++)
			{
				reader.Read(random.Next(reader.Count));
			}
			Assert.Less(timer.ElapsedMilliseconds, 200, "200 cells read at random");
		}
	}
}
