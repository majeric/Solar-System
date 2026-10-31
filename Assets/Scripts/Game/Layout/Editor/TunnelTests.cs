using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Layout
{
	/// The railway's tunnels as planned (to-do 80): every bore ends at a portal or runs on underground, every portal sits
	/// on its line at its height and looking along it, the ground meets its wall and stands over the bore, and nothing
	/// else stands on one. Needs the plans made
	public class TunnelTests
	{
		private const string Body = "Humble Abode";

		/// How far a face may stand off its plan point (m), and be turned from the line (degrees)
		private const float OnLine = 0.5f, Turned = 6;

		private static WorldCorridors corridors;
		private static WorldGroundEdits edits;
		private static WorldHeights heights;
		private static WorldCells cells;
		private static List<PadEdit> portals;

		private static void Load()
		{
			if (portals != null)
			{
				return;
			}
			corridors = WorldCorridorsBaker.Load(Body);
			edits = WorldGroundEditsBaker.Load(Body);
			heights = WorldHeightsBaker.Load(Body);
			cells = WorldCellsBaker.Load(Body);
			if (corridors == null || edits == null || heights == null || cells == null)
			{
				Assert.Ignore("the plans aren't made");
			}
			portals = new List<PadEdit>(System.Array.FindAll(edits.Pads, p => p.portal));
		}

		/// The ground at a point with every edit near it
		private static float Edited(Vector3 p)
		{
			float ground = heights.HeightAt(p);
			List<LineEdit> near = new List<LineEdit>();
			foreach ((LineEdit piece, int _, int _) in Pieces()[cells.CellAt(p)] ?? new List<(LineEdit, int, int)>())
			{
				near.Add(piece);
			}
			return WorldGroundEdits.Edited(p, ground, float.NaN, 0, near, edits.PadsByCell(cells)[cells.CellAt(p)] ?? new List<PadEdit>(), edits.Settings.PadFlat, edits.Settings.SideSlope);
		}

		private static List<(LineEdit piece, int line, int first)>[] pieces;

		private static List<(LineEdit piece, int line, int first)>[] Pieces() => pieces ??= edits.ByCell(cells);

		[Test]
		public void EveryBoreEndsAtAPortal()
		{
			Load();
			int ends = 0;
			for (int k = 0; k < edits.Lines.Length; k++)
			{
				LineEdit line = edits.Lines[k];
				if (!line.railway || line.bore == null)
				{
					continue;
				}
				for (int i = 0; i + 1 < line.bore.Length; i++)
				{
					if (line.bore[i] == line.bore[i + 1])
					{
						continue;
					}
					ends++;
					Vector3 face = line.points[line.bore[i] ? i : i + 1];
					Assert.IsTrue(portals.Exists(p => (p.centre - face).sqrMagnitude < OnLine * OnLine), $"line {k}: the bore's end at its point {i} has no portal");
				}
			}
			Assert.Greater(ends, 20, "the planet has tunnels");
			Assert.AreEqual(ends, portals.Count, "a portal for each end and no more");
		}

		[Test]
		public void APortalStandsOnItsLineAtItsHeightLookingAlongIt()
		{
			Load();
			foreach (PadEdit portal in portals)
			{
				bool found = false;
				for (int k = 0; k < edits.Lines.Length && !found; k++)
				{
					LineEdit line = edits.Lines[k];
					Corridor corridor = corridors.Corridors[k];
					if (!line.railway || line.bore == null)
					{
						continue;
					}
					for (int i = 0; i < line.points.Length && !found; i++)
					{
						if ((line.points[i] - portal.centre).sqrMagnitude > OnLine * OnLine)
						{
							continue;
						}
						found = true;
						Assert.IsTrue(line.bore[i], "a portal's point is the bore's own");
						Assert.AreEqual(corridor.track[i], portal.height, 0.01f, "at the track's height");
						Vector3 next = i + 1 < line.points.Length ? line.points[i + 1] - line.points[i] : line.points[i] - line.points[i - 1];
						float angle = Vector3.Angle(portal.forward, next);
						Assert.Less(Mathf.Min(angle, 180 - angle), Turned, "square to the line");
						// Into the hill: the next point along the way it looks is in the bore too
						int inward = Vector3.Dot(next, portal.forward) > 0 ? i + 1 : i - 1;
						if (inward >= 0 && inward < line.bore.Length)
						{
							Assert.IsTrue(line.bore[inward], "it looks along the bore");
						}
					}
				}
				Assert.IsTrue(found, $"portal at {portal.centre} is on no line");
			}
		}

		[Test]
		public void TheGroundMeetsAPortalAndStandsOverItsBore()
		{
			Load();
			float crown = 5.2f;
			List<string> bad = new List<string>();
			foreach (PadEdit portal in portals)
			{
				Vector3 side = Vector3.Cross(portal.centre.normalized, portal.forward);
				float radius = portal.centre.magnitude;
				// The bed in front of the wall, at the track's height across the track
				foreach (float x in new[] { -2f, 0f, 2f })
				{
					Vector3 front = (portal.centre - portal.forward * 2 + side * x).normalized * radius;
					float bed = Edited(front);
					if (Mathf.Abs(bed - portal.height) > 1.2f)
					{
						bad.Add($"bed {bed - portal.height:F2} off at {portal.centre}");
					}
					// The hill behind it, over the crown
					Vector3 back = (portal.centre + portal.forward * (WorldTunnels.WallDepth + 0.5f) + side * x).normalized * radius;
					float hill = Edited(back);
					if (hill < portal.height + crown + 1 && bad.Count < 40)
					{
						bad.Add($"hill only {hill - portal.height:F2} over the bed behind the wall at {portal.centre}");
					}
				}
			}
			Assert.IsEmpty(bad, $"{bad.Count}: " + string.Join("; ", bad.GetRange(0, Mathf.Min(6, bad.Count))));
		}

		[Test]
		public void NoGroundComesDownIntoABore()
		{
			Load();
			int points = 0;
			List<string> bad = new List<string>();
			for (int k = 0; k < edits.Lines.Length; k++)
			{
				LineEdit line = edits.Lines[k];
				if (!line.railway || line.bore == null)
				{
					continue;
				}
				Corridor corridor = corridors.Corridors[k];
				for (int i = 2; i < line.bore.Length - 2; i++)
				{
					if (!line.bore[i] || !line.bore[i - 2] || !line.bore[i + 2])
					{
						continue;
					}
					points++;
					float over = Edited(line.points[i]) - corridor.track[i];
					if (over < 5.3f)
					{
						bad.Add($"line {k} point {i}: {over:F1} m over the track");
					}
				}
			}
			Assert.Greater(points, 1000);
			Assert.IsEmpty(bad, $"{bad.Count} of {points}: " + string.Join("; ", bad.GetRange(0, Mathf.Min(6, bad.Count))));
		}

		[Test]
		public void NothingStandsOnAPortal()
		{
			Load();
			ClaimRules rules = LayoutSettingsAssets.For(Body).claimRules ?? ClaimRules.Default;
			Assert.IsTrue(rules.Excludes(ClaimKind.RailPortal, false, Occupant.Building) && rules.Excludes(ClaimKind.RailPortal, false, Occupant.Tree) && rules.Excludes(ClaimKind.RailPortal, false, Occupant.Way));
			float reach = WorldTunnels.ClaimRadius;
			int spots = 0;
			List<string> bad = new List<string>();
			using CellPack.Reader reader = new CellPack.Reader(CellPackBaker.PathFor(Body));
			for (int c = 0; c < reader.Count; c++)
			{
				CellPlan plan = reader.Read(c);
				foreach (CellPortal portal in plan.portals)
				{
					if (!portal.own)
					{
						continue;
					}
					Assert.IsTrue(plan.spots.Exists(s => s.kind == ClaimKind.RailPortal && (s.centre - portal.centre).sqrMagnitude < 1), $"cell {c}'s portal has no claim");
					spots++;
				}
				foreach (CellSpot spot in plan.spots)
				{
					if (spot.kind != ClaimKind.RailPortal)
					{
						continue;
					}
					foreach (CellPlot plot in plan.plots)
					{
						foreach (Vector2 corner in plot.corners)
						{
							if ((corner - spot.centre).sqrMagnitude < reach * reach)
							{
								bad.Add($"cell {c}: a plot's corner");
							}
						}
					}
					foreach (CellFeature feature in plan.features)
					{
						if ((feature.at - spot.centre).sqrMagnitude < reach * reach)
						{
							bad.Add($"cell {c}: a {feature.kind}");
						}
					}
					foreach (CellPath path in plan.paths)
					{
						if (ClaimRules.Distance(spot.centre, path.a, path.b, out float _) < reach - 2)
						{
							bad.Add($"cell {c}: a path");
						}
					}
					foreach (CellCrossing crossing in plan.crossings)
					{
						if ((crossing.centre - spot.centre).sqrMagnitude < reach * reach)
						{
							bad.Add($"cell {c}: a crossing");
						}
					}
				}
			}
			Assert.Greater(spots, 20);
			Assert.IsEmpty(bad, $"{bad.Count}: " + string.Join("; ", bad.GetRange(0, Mathf.Min(8, bad.Count))));
		}

		[Test]
		public void AHoleTakesTheStepAndNoMore()
		{
			PadEdit portal = new PadEdit { portal = true, centre = Vector3.up * 6000, forward = Vector3.forward, height = 100, sides = 20 };
			Vector3 At(float x, float z) => new Vector3(x, 6000, z).normalized * 6000;
			Assert.IsTrue(WorldTunnels.Hole(At(0, WorldTunnels.WallDepth), portal), "the step");
			Assert.IsTrue(WorldTunnels.Hole(At(WorldTunnels.HoleHalf - 0.1f, WorldTunnels.WallDepth + 1), portal), "as wide as the bore and a triangle");
			Assert.IsFalse(WorldTunnels.Hole(At(0, -1), portal), "the bed in front of the wall");
			Assert.IsFalse(WorldTunnels.Hole(At(WorldTunnels.HoleHalf + 0.5f, WorldTunnels.WallDepth), portal), "the hill beside the bore");
			Assert.IsFalse(WorldTunnels.Hole(At(0, 10), portal), "the hill over the bore");
		}

		[Test]
		public void TheStepStandsOnlyBehindTheWall()
		{
			PadEdit portal = new PadEdit { portal = true, centre = Vector3.up * 6000, forward = Vector3.forward, height = 100, sides = 30 };
			Vector3 At(float x, float z) => new Vector3(x, 6000, z).normalized * 6000;
			// A hill high above: the cutting's own slope in front of the wall's back, the portal's behind it
			float Cutting(float x) => 100 + Mathf.Max(0, Mathf.Abs(x) - WorldTunnels.WallHalf) / 2;
			float behind = WorldTunnels.Ground(At(0, WorldTunnels.WallDepth + 0.01f), 200, 100, portal);
			Assert.AreEqual(100 + WorldTunnels.WallTop, behind, 0.1f, "the wall's top behind its middle");
			float end = WorldTunnels.WallHalf + WorldTunnels.WallTop;
			float atEnd = WorldTunnels.Ground(At(end, WorldTunnels.WallDepth + 0.01f), 200, Cutting(end), portal);
			Assert.AreEqual(Cutting(end), atEnd, 0.15f, "no step past the wall's end");
			Assert.AreEqual(55f, WorldTunnels.Ground(At(0, -2), 200, 55, portal), 1e-3f, "nothing changes in front of the wall");
		}
	}
}
