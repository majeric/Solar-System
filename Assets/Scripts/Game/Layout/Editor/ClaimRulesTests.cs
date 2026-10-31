using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Layout
{
	/// The claims' rule table (ClaimRules): what each kind of claim keeps off, asked of every claim covering a point
	/// whatever order they came in, and the river and lake plants planted only where the rules let them. The last test
	/// needs the cell plans made
	public class ClaimRulesTests
	{
		/// Every kind of claim has a row, and the rows say what the brief says: paved ways and crossings keep everything
		/// off, water keeps land plants and buildings off but welcomes bank plants and stones, banks keep buildings off
		/// but not trees, hedges keep trees off but not grass, plots keep plants off but not buildings
		[Test]
		public void TheDefaultRowsKeepTheRightThingsOff()
		{
			ClaimRules rules = ClaimRules.Default;
			foreach (ClaimKind kind in System.Enum.GetValues(typeof(ClaimKind)))
			{
				if (kind != ClaimKind.None)
				{
					Assert.IsTrue(System.Array.Exists(ClaimRules.DefaultRows(), r => r.kind == kind), $"no row for {kind}");
				}
			}
			foreach (ClaimKind paved in new[] { ClaimKind.Lane, ClaimKind.LaneCrossing, ClaimKind.TownPath, ClaimKind.Bridge, ClaimKind.MainLine })
			{
				foreach (Occupant who in new[] { Occupant.Plant, Occupant.BankPlant, Occupant.Tree, Occupant.Rock, Occupant.Building })
				{
					Assert.IsTrue(rules.Excludes(paved, false, who), $"{paved} lets {who} on");
				}
			}
			Assert.IsFalse(rules.Excludes(ClaimKind.River, false, Occupant.BankPlant));
			Assert.IsFalse(rules.Excludes(ClaimKind.River, false, Occupant.Rock));
			Assert.IsTrue(rules.Excludes(ClaimKind.River, false, Occupant.Plant));
			Assert.IsTrue(rules.Excludes(ClaimKind.River, true, Occupant.Building));
			Assert.IsFalse(rules.Excludes(ClaimKind.River, true, Occupant.Tree));
			Assert.IsTrue(rules.Excludes(ClaimKind.Hedge, false, Occupant.Tree));
			Assert.IsFalse(rules.Excludes(ClaimKind.Hedge, false, Occupant.Plant));
			Assert.IsFalse(rules.Excludes(ClaimKind.Hedge, false, Occupant.Border));
			Assert.IsTrue(rules.Excludes(ClaimKind.Plot, false, Occupant.Plant));
			Assert.IsFalse(rules.Excludes(ClaimKind.Plot, false, Occupant.Building));
			Assert.IsFalse(rules.Excludes(ClaimKind.Settlement, false, Occupant.Building));
		}

		/// A table missing a kind's row takes the default for it; a row given overrides the default; the table survives
		/// being written and read as the game reads it
		[Test]
		public void AMissingRowFallsBackAndRowsRoundTrip()
		{
			ClaimRules partial = new ClaimRules { rows = new[] { new ClaimRule { kind = ClaimKind.Lane, core = Occupant.Tree } } };
			Assert.IsFalse(partial.Excludes(ClaimKind.Lane, false, Occupant.Plant), "the given row");
			Assert.IsTrue(partial.Excludes(ClaimKind.Lane, false, Occupant.Tree), "the given row");
			Assert.IsTrue(partial.Excludes(ClaimKind.TownPath, false, Occupant.Plant), "a default row");
			ClaimRules copy = JsonUtility.FromJson<ClaimRules>(JsonUtility.ToJson(new ClaimRules { rows = partial.Complete() }));
			foreach (ClaimKind kind in System.Enum.GetValues(typeof(ClaimKind)))
			{
				Assert.AreEqual(partial.Excluded(kind, false), copy.Excluded(kind, false), $"{kind} core");
				Assert.AreEqual(partial.Excluded(kind, true), copy.Excluded(kind, true), $"{kind} margin");
			}
		}

		/// Not first come, first served: where a lane crosses a river, the river (which welcomes reeds) coming first
		/// doesn't let reeds onto the lane; either order gives the same answer, and off the lane the river's answer stands
		[Test]
		public void EveryClaimCoveringAPointIsAsked()
		{
			Vector3 up = Vector3.up * 6000;
			LineClaim river = new LineClaim
			{
				kind = ClaimKind.River, points = new[] { up + Vector3.left * 50, up + Vector3.right * 50 }, widths = new[] { 6f, 6f }, margin = 4,
			};
			LineClaim lane = new LineClaim { kind = ClaimKind.Lane, points = new[] { up + Vector3.back * 50, up + Vector3.forward * 50 }, widths = new[] { 4f, 4f } };
			List<int> both = new List<int> { 0, 1 };
			List<int> none = new List<int>();
			ClaimRules rules = ClaimRules.Default;
			foreach (LineClaim[] order in new[] { new[] { river, lane }, new[] { lane, river } })
			{
				WorldClaims claims = new WorldClaims(ClaimSettings.Default, order, new SpotClaim[0], new ClaimKind[1], new float[1]);
				Assert.AreEqual(order[0].kind, claims.StripAt(up, both, none, true), "StripAt still answers the first");
				Assert.IsFalse(claims.Allows(up, -1, Occupant.BankPlant, rules, both, none), "reeds on the lane over the river");
				Assert.IsTrue(claims.Allows(up + Vector3.right * 10, -1, Occupant.BankPlant, rules, both, none), "reeds in the river off the lane");
				Assert.IsFalse(claims.Allows(up + Vector3.right * 10, -1, Occupant.Plant, rules, both, none), "grass in the river");
				Assert.IsTrue(claims.Allows(up + Vector3.right * 10 + Vector3.forward * 5, -1, Occupant.Tree, rules, both, none), "a tree on the bank");
				Assert.IsFalse(claims.Allows(up + Vector3.right * 10 + Vector3.forward * 5, -1, Occupant.Building, rules, both, none), "a house on the bank");
				Assert.IsTrue(claims.Allows(up + Vector3.right * 10 + Vector3.forward * 5, -1, Occupant.Building, rules, both, none, false) == false,
					"lanes left out still leave the river's banks");
			}
		}

		/// A cell plan's own claims: its lanes, their crossings, the town's paths and verges, and its plots
		[Test]
		public void APlanAnswersForItsLanesPathsCrossingsAndPlots()
		{
			CellPlan plan = new CellPlan
			{
				cell = 0, seed = Vector3.up * 6000, settlement = -1, laneWidth = 4,
				corners = new[] { new Vector2(-50, -50), new Vector2(50, -50), new Vector2(50, 50), new Vector2(-50, 50) },
				edges = new[] { EdgeKind.Lane, EdgeKind.None, EdgeKind.Hedge, EdgeKind.None },
				neighbours = new[] { 1, 2, 3, 4 },
			};
			plan.paths.Add(new CellPath { kind = PathKind.Street, a = new Vector2(0, -40), b = new Vector2(0, 40), width = 3 });
			plan.crossings.Add(new CellCrossing { kind = LaneCrossing.LaneBridge, edge = 0, centre = new Vector2(20, -50), along = Vector2.right, span = 10 });
			plan.plots.Add(new CellPlot { ring = 0, corners = new[] { new Vector2(10, 10), new Vector2(20, 10), new Vector2(20, 20), new Vector2(10, 20) } });
			ClaimRules rules = ClaimRules.Default;
			Assert.IsFalse(rules.Allows(plan, new Vector2(-20, -49), Occupant.BankPlant), "on the lane");
			Assert.IsFalse(rules.Allows(plan, new Vector2(20, -47.5f), Occupant.BankPlant), "on the bridge's parapet");
			Assert.IsTrue(rules.Allows(plan, new Vector2(20, -44), Occupant.BankPlant), "past the bridge");
			Assert.IsFalse(rules.Allows(plan, new Vector2(1, 0), Occupant.Plant), "on the street");
			Assert.IsTrue(rules.Allows(plan, new Vector2(2, 0), Occupant.Plant), "on its verge");
			Assert.IsFalse(rules.Allows(plan, new Vector2(2, 0), Occupant.Tree), "a tree on its verge");
			Assert.IsFalse(rules.Allows(plan, new Vector2(15, 15), Occupant.Tree), "on the plot");
			Assert.IsTrue(rules.Allows(plan, new Vector2(15, 15), Occupant.Building), "a house on the plot");
			Assert.IsTrue(rules.Allows(plan, new Vector2(-30, 30), Occupant.Plant), "open ground");
		}

		/// The river grass, reeds and stones every river cell would stand (its neighbours' joined, as the game builds
		/// them) lie only where the rules let them, by its own plan and by the world's claims (lanes and their
		/// crossings, rivers, railways): none on a lane, bridge, ford, crossing or town path
		[Test]
		public void NoRiverPlantStandsWhereTheRulesKeepItOff()
		{
			WorldCells cells = WorldCellsBaker.Load("Humble Abode");
			WorldClaims claims = WorldClaimsBaker.Load("Humble Abode");
			string pack = CellPackBaker.PathFor("Humble Abode");
			if (cells == null || claims == null || !System.IO.File.Exists(pack))
			{
				Assert.Ignore("the cells, claims or cell plans aren't made");
			}
			ClaimRules rules = ClaimRules.Default;
			claims.Candidates(cells, out List<int>[] lineCandidates, out List<int>[] spotCandidates);
			List<int> none = new List<int>();
			using CellPack.Reader reader = new CellPack.Reader(pack);
			int riverCells = 0, checkedThings = 0, onLanes = 0;
			List<string> failures = new List<string>();
			for (int c = 0; c < reader.Count; c++)
			{
				CellPlan plan = reader.Read(c);
				if (!plan.pieces.Exists(p => p.kind == ClaimKind.River))
				{
					continue;
				}
				riverCells++;
				foreach ((Vector3 at, Occupant what) in LayoutRivers.RiverThings(reader, c, plan.neighbours, rules))
				{
					// What the game stands over this cell's ground (with the fine ground, the rest is its neighbours')
					if (cells.CellAt(at) != c)
					{
						continue;
					}
					checkedThings++;
					if (!rules.Allows(plan, at, what))
					{
						failures.Add($"cell {c}: a {what} the plan keeps off");
					}
					// (a big spot is a disc in the plan's flat frame and on the sphere in the world's: they part by a little at its edge)
					bool onEdge = System.Array.Exists(claims.Spots, s => s.radius > 60 && Mathf.Abs((s.centre - at).magnitude - s.radius) < 1);
					if (!onEdge && !claims.Allows(at, -1, what, rules, lineCandidates[c] ?? none, spotCandidates[c] ?? none))
					{
						onLanes++;
						if (failures.Count < 10)
						{
							failures.Add($"cell {c}: a {what} at {at} the world's claims keep off");
						}
					}
				}
			}
			Debug.Log($"Claim rules: {checkedThings:N0} river things over {riverCells:N0} river cells checked, {onLanes} on ground the world's claims keep them off");
			Assert.Greater(checkedThings, 1000, "too few river things to tell");
			Assert.IsEmpty(failures, string.Join("; ", failures.GetRange(0, Mathf.Min(10, failures.Count))));
		}
	}
}
