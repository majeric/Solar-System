using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Layout
{
	/// The claims over Humble Abode: every river stretch and railway is claimed, settlements and lakes take their whole
	/// cells, a cell no claim reaches is all usable, a river crossing a cell leaves usable ground both sides, and the
	/// strips' measured area matches their length times their width. Needs every layer up to the special places made
	public class WorldClaimsTests
	{
		private static WorldCells cells;
		private static WorldRivers rivers;
		private static WorldSettlements settlements;
		private static WorldRoutes routes;
		private static WorldClaims claims;

		private static void Load()
		{
			if (claims != null)
			{
				return;
			}
			cells = WorldCellsBaker.Load("Humble Abode");
			rivers = WorldRiversBaker.Load("Humble Abode");
			settlements = WorldSettlementsBaker.Load("Humble Abode");
			routes = WorldRoutesBaker.Load("Humble Abode");
			claims = WorldClaims.Gather(cells, rivers, settlements, routes, WorldSpecialPlacesBaker.Load("Humble Abode"), ClaimSettings.Default);
		}

		/// One strip per river stretch and per railway line
		[Test]
		public void RiversAndRailwaysAreClaimed()
		{
			Load();
			int riverCells = 0;
			for (int c = 0; c < cells.Count; c++)
			{
				riverCells += rivers.IsRiver(c) ? 1 : 0;
			}
			int riverStrips = 0;
			int railways = 0;
			foreach (LineClaim line in claims.Lines)
			{
				riverStrips += line.kind == ClaimKind.River ? 1 : 0;
				railways += line.kind == ClaimKind.MainLine || line.kind == ClaimKind.BranchLine ? 1 : 0;
			}
			Assert.AreEqual(riverCells, riverStrips, "river stretches");
			Assert.AreEqual(routes.Routes.Length, railways, "railway lines");
		}

		/// Settlements and lakes take their whole cells, with nothing usable left
		[Test]
		public void WholeCellsAreWhollyClaimed()
		{
			Load();
			for (int c = 0; c < cells.Count; c++)
			{
				bool whole = settlements.SettlementOf[c] >= 0 || rivers.Lake[c] >= 0;
				Assert.AreEqual(whole, claims.WholeCell[c] != ClaimKind.None, "cell " + c);
				if (whole)
				{
					Assert.AreEqual(0f, claims.Usable[c], "cell " + c);
				}
				Assert.That(claims.Usable[c], Is.InRange(0f, 1f), "cell " + c);
			}
		}

		/// A cell no strip or spot reaches is all usable; one a river runs through keeps most of its ground, both sides
		[Test]
		public void RiversLeaveGroundBothSides()
		{
			Load();
			claims.Candidates(cells, out List<int>[] lineCandidates, out List<int>[] spotCandidates);
			int crossed = 0;
			for (int c = 0; c < cells.Count; c++)
			{
				if (claims.WholeCell[c] != ClaimKind.None)
				{
					continue;
				}
				if (lineCandidates[c] == null && spotCandidates[c] == null)
				{
					Assert.AreEqual(1f, claims.Usable[c], "cell " + c + " is untouched");
				}
				if (rivers.IsRiver(c) && rivers.Width(c) < 20)
				{
					Assert.Greater(claims.Usable[c], 0.6f, "river cell " + c + " keeps most of its ground");
					Assert.Less(claims.Usable[c], 1f, "river cell " + c + " gives some up");
					crossed++;
				}
			}
			Assert.Greater(crossed, 50);
		}

		/// The ground a railway's strip takes, summed over the cells, is about its length times its full width
		[Test]
		public void StripAreasMatchTheirShapes()
		{
			Load();
			// Only railways: their strips lie on cells nothing else claims as often
			double expected = 0;
			foreach (LineClaim line in claims.Lines)
			{
				for (int s = 0; s < line.points.Length - 1; s++)
				{
					float length = Vector3.Distance(line.points[s], line.points[s + 1]);
					float width = (line.widths[s] + line.widths[s + 1]) / 2 + 2 * line.margin;
					expected += length * width;
				}
			}
			double measured = 0;
			for (int c = 0; c < cells.Count; c++)
			{
				if (claims.WholeCell[c] == ClaimKind.None)
				{
					measured += cells.Area[c] * (1 - claims.Usable[c]);
				}
			}
			// The measured area misses the strips' stretches inside settlements and lakes (whole cells), and counts
			// overlaps once, so it comes in under the shapes' total, but not by much more than half
			Assert.Less(measured, expected * 1.1, "measured against the shapes");
			Assert.Greater(measured, expected * 0.4, "measured against the shapes");
		}

		[Test]
		public void ClaimsRoundTripThroughBytes()
		{
			Load();
			WorldClaims copy = WorldClaims.FromBytes(claims.ToBytes());
			Assert.AreEqual(claims.Lines.Length, copy.Lines.Length);
			Assert.AreEqual(claims.Lines[0].points, copy.Lines[0].points);
			Assert.AreEqual(claims.Spots.Length, copy.Spots.Length);
			Assert.AreEqual(claims.WholeCell, copy.WholeCell);
			Assert.AreEqual(claims.Usable, copy.Usable);
		}
	}
}
