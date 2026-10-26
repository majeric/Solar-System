using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Layout
{
	/// Inside the settlements: plots stay in their cells and off the paths, each has a path in front, none lies on a
	/// railway or river, the old core's plots are smaller than the later rings', and every cell's plan carries its own
	/// paths and plots. Needs every layer up to the cell plans made
	public class WorldStreetsTests
	{
		private static WorldCells cells;
		private static WorldSettlements settlements;
		private static WorldStreets streets;

		private static void Load()
		{
			cells ??= WorldCellsBaker.Load("Humble Abode");
			settlements ??= WorldSettlementsBaker.Load("Humble Abode");
			streets ??= WorldStreetsBaker.Load("Humble Abode");
		}

		private static float Distance(Vector3 p, Vector3 a, Vector3 b)
		{
			Vector3 ab = b - a;
			float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
			return Vector3.Distance(a + ab * t, p);
		}

		/// Every plot lies inside its own cell, in a settled cell
		[Test]
		public void PlotsStayInTheirCells()
		{
			Load();
			Assert.Greater(streets.Plots.Length, 1000);
			for (int i = 0; i < streets.Plots.Length; i += 7)
			{
				Plot plot = streets.Plots[i];
				Vector3 centre = Vector3.zero;
				foreach (Vector3 p in plot.corners)
				{
					centre += p;
				}
				centre /= plot.corners.Length;
				Assert.AreEqual(plot.cell, cells.CellAt(centre), $"plot {i}");
				Assert.AreEqual(plot.settlement, settlements.SettlementOf[plot.cell], $"plot {i}");
			}
		}

		/// No plot reaches onto a path: every corner is at least half the path's width from it (to a centimetre)
		[Test]
		public void PlotsKeepOffThePaths()
		{
			Load();
			streets.ByCell(cells, out List<StreetPath>[] paths, out List<Plot>[] _);
			for (int i = 0; i < streets.Plots.Length; i += 5)
			{
				Plot plot = streets.Plots[i];
				foreach (StreetPath path in paths[plot.cell] ?? new List<StreetPath>())
				{
					foreach (Vector3 p in plot.corners)
					{
						Assert.GreaterOrEqual(Distance(p, path.a, path.b), path.width / 2 - 0.01f, $"plot {i} on a {path.kind}");
					}
				}
			}
		}

		/// Nearly every plot has a side on a path (its middle half a path's width from one); the few that don't are cut
		/// short by a railway or river beside them
		[Test]
		public void PlotsHaveAPathInFront()
		{
			Load();
			streets.ByCell(cells, out List<StreetPath>[] paths, out List<Plot>[] _);
			int plots = 0;
			int fronted = 0;
			for (int i = 0; i < streets.Plots.Length; i += 3)
			{
				Plot plot = streets.Plots[i];
				bool front = false;
				for (int k = 0; k < plot.corners.Length && !front; k++)
				{
					Vector3 middle = (plot.corners[k] + plot.corners[(k + 1) % plot.corners.Length]) / 2;
					foreach (StreetPath path in paths[plot.cell] ?? new List<StreetPath>())
					{
						front |= Distance(middle, path.a, path.b) <= path.width / 2 + 0.5f;
					}
				}
				plots++;
				fronted += front ? 1 : 0;
			}
			Debug.Log($"streets: {fronted} of {plots} plots with a path in front");
			Assert.GreaterOrEqual(fronted, plots * 0.97f);
		}

		/// No plot's centre lies on a railway, river, crossing, landmark or ancient site
		[Test]
		public void PlotsKeepOffRailwaysAndRivers()
		{
			Load();
			WorldClaims claims = WorldClaimsBaker.Load("Humble Abode");
			claims.Candidates(cells, out List<int>[] lineCandidates, out List<int>[] spotCandidates);
			List<int> none = new List<int>();
			for (int i = 0; i < streets.Plots.Length; i += 3)
			{
				Plot plot = streets.Plots[i];
				Vector3 centre = Vector3.zero;
				foreach (Vector3 p in plot.corners)
				{
					centre += p;
				}
				centre /= plot.corners.Length;
				Assert.AreEqual(ClaimKind.None, claims.StripAt(centre, lineCandidates[plot.cell] ?? none, spotCandidates[plot.cell] ?? none, false), $"plot {i}");
			}
		}

		/// The old core's plots are smaller than the outer rings', and none is smaller than the least kept
		[Test]
		public void CorePlotsAreSmaller()
		{
			Load();
			float core = 0;
			int coreCount = 0;
			float outer = 0;
			int outerCount = 0;
			foreach (Plot plot in streets.Plots)
			{
				Vector2[] local = new Vector2[plot.corners.Length];
				for (int k = 0; k < local.Length; k++)
				{
					local[k] = CellPlan.ToLocal(plot.corners[0], plot.corners[k]);
				}
				float area = WorldStreets.Area(local);
				Assert.GreaterOrEqual(area, streets.Settings.SmallestPlot - 0.5f);
				if (plot.ring == 0)
				{
					core += area;
					coreCount++;
				}
				else if (plot.ring >= streets.Settings.OuterRing)
				{
					outer += area;
					outerCount++;
				}
			}
			Assert.Greater(coreCount, 0);
			Assert.Greater(outerCount, 0);
			Assert.Less(core / coreCount * 2, outer / outerCount);
		}

		/// Each settled cell's plan carries its plots (the same corners, to a centimetre) and its paths
		[Test]
		public void CellPlansCarryThePlots()
		{
			Load();
			streets.ByCell(cells, out List<StreetPath>[] paths, out List<Plot>[] plots);
			using CellPack.Reader reader = new CellPack.Reader(CellPackBaker.PathFor("Humble Abode"));
			int checkedCells = 0;
			for (int c = 0; c < cells.Count; c++)
			{
				if (settlements.SettlementOf[c] < 0 || c % 5 != 0)
				{
					continue;
				}
				CellPlan plan = reader.Read(c);
				Assert.AreEqual(plots[c]?.Count ?? 0, plan.plots.Count, $"cell {c}'s plots");
				Assert.AreEqual(paths[c]?.Count ?? 0, plan.paths.Count, $"cell {c}'s paths");
				for (int i = 0; i < plan.plots.Count; i++)
				{
					for (int k = 0; k < plan.plots[i].corners.Length; k++)
					{
						Assert.Less(Vector3.Distance(plan.ToWorld(plan.plots[i].corners[k]), plots[c][i].corners[k]), 0.01f, $"cell {c}, plot {i}");
					}
				}
				checkedCells++;
			}
			Assert.Greater(checkedCells, 50);
		}

		[Test]
		public void StreetsRoundTripThroughBytes()
		{
			Load();
			WorldStreets back = WorldStreets.FromBytes(streets.ToBytes());
			Assert.AreEqual(streets.Paths.Length, back.Paths.Length);
			Assert.AreEqual(streets.Plots.Length, back.Plots.Length);
			Plot a = streets.Plots[streets.Plots.Length / 2];
			Plot b = back.Plots[streets.Plots.Length / 2];
			Assert.AreEqual(a.corners[1], b.corners[1]);
			Assert.AreEqual(a.ring, b.ring);
		}
	}
}
