using System.Collections.Generic;
using System.Text;
using NUnit.Framework;
using UnityEngine;

namespace Layout
{
	/// The railways as trains could run them, on the baked plan: no curve tighter than the line's radius, every line
	/// leaving a node along the node's direction, every turnout on both its lines and level, no grade over the line's
	/// limit, no grade changing faster than its vertical curve, every station in the open by its town's ground, and
	/// no trestle over its height. Majeric, 2026-10-30: "it splits at right angles and obviously trains can't make those kinds of turns"
	public class RailAlignmentTests
	{
		/// How far apart lines may be at a node, measured over their first 10 m (degrees). A leg turning from its toe has
		/// already turned 1.5 degrees by then on a branch's radius, so two legs either way are 3 apart
		private const float TangentLimit = 3;

		private const string Body = "Humble Abode";

		/// A station stands this near its meeting (m), as LayoutRailway reads it
		private const float StationReach = 60;

		/// How far a station may stand off the ground of its town (m), up or down
		private const float StationOffGround = 30;

		private static WorldCorridors Plan() => WorldCorridorsBaker.Load("Humble Abode");

		private static List<Corridor> Railways(WorldCorridors plan) => new List<Corridor>(plan.Corridors).FindAll(c => WorldCorridors.IsRailway(c.kind));

		private static float Allowed(WorldCorridors plan, Corridor line) => line.kind == ClaimKind.MainLine ? plan.Settings.MainRadius : plan.Settings.BranchRadius;

		/// A line's direction at one end, heading into it, flat on the surface
		private static Vector3 Heading(Corridor line, bool last)
		{
			Vector3[] p = line.points;
			Vector3 at = last ? p[p.Length - 1] : p[0];
			Vector3 next = last ? p[p.Length - 2] : p[1];
			return Vector3.ProjectOnPlane(next - at, at.normalized).normalized;
		}

		/// The biggest angle between lines meeting at any node, each taken as a line (either way along it), and the sharpest
		/// corner of a node: how far from straight or tangent it is
		public static List<(Vector3 at, float angle, int lines)> NodeAngles(WorldCorridors plan)
		{
			List<(Vector3 at, List<Vector3> heads)> nodes = new List<(Vector3, List<Vector3>)>();
			foreach (Corridor line in Railways(plan))
			{
				foreach (bool last in new[] { false, true })
				{
					Vector3 at = last ? line.points[line.points.Length - 1] : line.points[0];
					int k = nodes.FindIndex(n => (n.at - at).sqrMagnitude < 1);
					if (k < 0)
					{
						nodes.Add((at, new List<Vector3>()));
						k = nodes.Count - 1;
					}
					nodes[k].heads.Add(Heading(line, last));
				}
			}
			List<(Vector3, float, int)> angles = new List<(Vector3, float, int)>();
			foreach ((Vector3 at, List<Vector3> heads) in nodes)
			{
				float worst = 0;
				foreach (Vector3 a in heads)
				{
					foreach (Vector3 b in heads)
					{
						float angle = Vector3.Angle(a, b);
						worst = Mathf.Max(worst, Mathf.Min(angle, 180 - angle));
					}
				}
				angles.Add((at, worst, heads.Count));
			}
			return angles;
		}

		/// The numbers these tests look at, for reading while tuning
		public static string Report()
		{
			WorldCorridors plan = Plan();
			StringBuilder report = new StringBuilder();
			report.AppendLine(WorldCorridorsBaker.Summary(plan));
			int tight = 0;
			float tightest = float.PositiveInfinity;
			float steepest = 0;
			foreach (Corridor line in Railways(plan))
			{
				float ratio = WorldCorridors.TightestCurve(line.points) / Allowed(plan, line);
				tight += ratio < 0.99f ? 1 : 0;
				tightest = Mathf.Min(tightest, ratio);
				steepest = Mathf.Max(steepest, SteepestOver(line) / line.grade);
			}
			float worst = 0;
			int bad = 0;
			foreach ((Vector3 _, float angle, int lines) in NodeAngles(plan))
			{
				worst = Mathf.Max(worst, lines > 1 ? angle : 0);
				bad += lines > 1 && angle > TangentLimit ? 1 : 0;
			}
			report.AppendLine($"{tight} stretches tight, tightest {tightest:F3} of allowed; nodes off tangent {bad}, worst {worst:F1} degrees; steepest {steepest:F2} of the line's grade; looped {plan.Looped}, merged {plan.MergedLinks}{plan.LoopNotes}");
			return report.ToString();
		}

		/// One station for the survey: its name, the track and ground there, and whether any of its track is in a bore
		public readonly struct StationSurvey
		{
			public readonly string Name;
			public readonly float Level, Ground;
			public readonly int Bored;

			public StationSurvey(string name, float level, float ground, int bored)
			{
				Name = name;
				Level = level;
				Ground = ground;
				Bored = bored;
			}
		}

		/// Every settlement's station: how far its track stands from the ground, and how many of the points of its platform
		/// straight, on any line there, are in a bore
		public static List<StationSurvey> Stations(WorldCorridors plan, WorldHeights heights, RouteSettings settings)
		{
			WorldRoutes routes = WorldRoutesBaker.Load(Body);
			WorldCells cells = WorldCellsBaker.Load(Body);
			WorldSettlements settlements = WorldSettlementsBaker.Load(Body);
			List<StationSurvey> stations = new List<StationSurvey>();
			for (int s = 0; s < settlements.Places.Length; s++)
			{
				if (routes.Stations[s] < 0)
				{
					continue;
				}
				Vector3 seed = cells.Seeds[routes.Stations[s]];
				float best = StationReach;
				Vector3 node = default;
				for (int k = 0; k < plan.Corridors.Length; k++)
				{
					Corridor line = plan.Corridors[k];
					if (!WorldCorridors.IsRailway(line.kind))
					{
						continue;
					}
					foreach (Vector3 end in new[] { line.points[0], line.points[line.points.Length - 1] })
					{
						if (Vector3.Distance(end, seed) < best)
						{
							best = Vector3.Distance(end, seed);
							node = end;
						}
					}
				}
				if (best >= StationReach)
				{
					continue;
				}
				int bored = 0;
				float level = 0;
				bool flagged = false;
				for (int k = 0; k < plan.Corridors.Length; k++)
				{
					Corridor line = plan.Corridors[k];
					if (!WorldCorridors.IsRailway(line.kind))
					{
						continue;
					}
					bool[] bore = WorldTunnels.BorePoints(k, plan, heights, settings);
					for (int i = 0; i < line.points.Length; i++)
					{
						if ((line.points[i] - node).sqrMagnitude < 1)
						{
							level = line.track[i];
							flagged |= i == 0 ? line.startStation : line.endStation;
						}
						if (bore[i] && (line.points[i] - node).sqrMagnitude < plan.Settings.StationStraight * plan.Settings.StationStraight)
						{
							bored++;
						}
					}
				}
				stations.Add(new StationSurvey($"{settlements.Places[s].kind} {s + 1}{(flagged ? "" : " (not flagged)")}", level, heights.HeightAt(node), bored));
			}
			return stations;
		}

		/// The track over the open ground, from the bakes: the tallest stand off land, the deepest cutting, how long the
		/// tall runs are
		public static (float tallest, Vector3 tallestAt, float deepest, Vector3 deepestAt, float overLimit, int runs) Structures(WorldCorridors plan, WorldHeights heights, RouteSettings settings, float limit)
		{
			float tallest = 0, deepest = 0, over = 0;
			Vector3 tallestAt = default, deepestAt = default;
			int runs = 0;
			for (int k = 0; k < plan.Corridors.Length; k++)
			{
				Corridor line = plan.Corridors[k];
				if (!WorldCorridors.IsRailway(line.kind))
				{
					continue;
				}
				bool[] bore = WorldTunnels.BorePoints(k, plan, heights, settings);
				bool inRun = false;
				for (int i = 0; i < line.points.Length; i++)
				{
					float ground = heights.HeightAt(line.points[i]);
					float offset = line.track[i] - ground;
					if (bore[i] || ground < 0)
					{
						inRun = false;
						continue;
					}
					if (offset > tallest)
					{
						tallest = offset;
						tallestAt = line.points[i];
					}
					if (-offset > deepest)
					{
						deepest = -offset;
						deepestAt = line.points[i];
					}
					bool high = offset > limit;
					over += high ? plan.Settings.Spacing : 0;
					runs += high && !inRun ? 1 : 0;
					inRun = high;
				}
			}
			return (tallest, tallestAt, deepest, deepestAt, over, runs);
		}

		/// Sharpest change of grade anywhere, as a radius, and how many points change grade more than a limit
		public static float GradeBreak(Corridor line, int i)
		{
			float before = (line.track[i] - line.track[i - 1]) / Vector3.Distance(line.points[i - 1], line.points[i]);
			float after = (line.track[i + 1] - line.track[i]) / Vector3.Distance(line.points[i], line.points[i + 1]);
			return Mathf.Abs(after - before);
		}

		/// The rails, for reading while tuning: grade breaks, stations and structures
		public static string RailSurvey()
		{
			WorldCorridors plan = Plan();
			WorldHeights heights = WorldHeightsBaker.Load(Body);
			RouteSettings settings = WorldRoutesBaker.Load(Body).Settings;
			StringBuilder report = new StringBuilder();
			int over3 = 0, over6 = 0;
			float worst = 0;
			foreach (Corridor line in Railways(plan))
			{
				for (int i = 1; i + 1 < line.points.Length; i++)
				{
					float change = GradeBreak(line, i);
					worst = Mathf.Max(worst, change);
					over3 += change > 0.03f ? 1 : 0;
					over6 += change > 0.06f ? 1 : 0;
				}
			}
			report.AppendLine($"grade changes at a point: {over3} over 3%, {over6} over 6%, worst {worst:F3}");
			List<StationSurvey> stations = Stations(plan, heights, settings);
			int bored = 0;
			foreach (StationSurvey station in stations)
			{
				bored += station.Bored > 0 ? 1 : 0;
				report.AppendLine($"{station.Name}: level {station.Level:F1}, ground {station.Ground:F1}, {station.Level - station.Ground:F1} off it, {station.Bored} bored");
			}
			report.AppendLine($"{bored} of {stations.Count} stations with track in a bore");
			(float tallest, Vector3 tallestAt, float deepest, Vector3 deepestAt, float over, int runs) = Structures(plan, heights, settings, 30);
			report.AppendLine($"tallest {tallest:F1} m at {tallestAt}; deepest cutting {deepest:F1} m at {deepestAt}; {over:F0} m in {runs} runs over 30 m");
			return report.ToString();
		}

		private static float SteepestOver(Corridor line)
		{
			float steepest = 0;
			for (int i = 1; i < line.points.Length; i++)
			{
				float run = Vector3.Distance(line.points[i - 1], line.points[i]);
				steepest = Mathf.Max(steepest, Mathf.Abs(line.track[i] - line.track[i - 1]) / Mathf.Max(0.01f, run));
			}
			return steepest;
		}

		[Test]
		public void EveryLineKeepsItsRadius()
		{
			WorldCorridors plan = Plan();
			foreach (Corridor line in Railways(plan))
			{
				Assert.GreaterOrEqual(WorldCorridors.TightestCurve(line.points), Allowed(plan, line) * 0.99f, $"{line.kind} of {line.points.Length} points from {line.points[0]}");
			}
		}

		[Test]
		public void EveryLineLeavesItsNodeTangent()
		{
			foreach ((Vector3 at, float angle, int lines) in NodeAngles(Plan()))
			{
				if (lines > 1)
				{
					Assert.LessOrEqual(angle, TangentLimit, $"the {lines} lines meeting at {at}");
				}
			}
		}

		[Test]
		public void NoJoinIsLeftLoopingBack()
		{
			Assert.AreEqual(0, Plan().Looped, "stretches that could only be joined by a loop");
		}

		[Test]
		public void NoGradeIsOverTheLinesLimit()
		{
			foreach (Corridor line in Railways(Plan()))
			{
				Assert.Greater(line.grade, 0, "a railway has a grade");
				Assert.LessOrEqual(SteepestOver(line), line.grade * 1.02f, $"{line.kind} from {line.points[0]}");
			}
		}

		[Test]
		public void NoGradeChangesFasterThanItsVerticalCurve()
		{
			foreach (Corridor line in Railways(Plan()))
			{
				float length = (line.points.Length - 1) * Vector3.Distance(line.points[0], line.points[1]);
				float tightest = RailAlignment.CurveRadius(line.grade, length);
				for (int i = 1; i + 1 < line.points.Length; i++)
				{
					float run = Vector3.Distance(line.points[i - 1], line.points[i]);
					Assert.LessOrEqual(GradeBreak(line, i), run / tightest * 1.1f, $"{line.kind} of {length:F0} m at grade {line.grade:F3}, point {i} at {line.points[i]}: a curve of {tightest:F0} m");
				}
			}
		}

		[Test]
		public void NoStationIsInABore()
		{
			WorldCorridors plan = Plan();
			List<StationSurvey> stations = Stations(plan, WorldHeightsBaker.Load(Body), WorldRoutesBaker.Load(Body).Settings);
			Assert.Greater(stations.Count, 30, "stations found on the lines");
			foreach (StationSurvey station in stations)
			{
				Assert.AreEqual(0, station.Bored, $"{station.Name}'s points in a bore");
			}
		}

		[Test]
		public void EveryStationStandsByItsGround()
		{
			WorldCorridors plan = Plan();
			foreach (StationSurvey station in Stations(plan, WorldHeightsBaker.Load(Body), WorldRoutesBaker.Load(Body).Settings))
			{
				Assert.LessOrEqual(Mathf.Abs(station.Level - station.Ground), StationOffGround, $"{station.Name}: track {station.Level:F1}, ground {station.Ground:F1}");
			}
		}

		/// Slender columns stop at the trestle's limit; over it, towers, never further apart than their girders reach
		[Test]
		public void NoTrestleIsOverItsLimit()
		{
			WorldCorridors plan = Plan();
			WorldHeights heights = WorldHeightsBaker.Load(Body);
			RouteSettings settings = WorldRoutesBaker.Load(Body).Settings;
			int towers = 0;
			for (int k = 0; k < plan.Corridors.Length; k++)
			{
				Corridor line = plan.Corridors[k];
				if (!WorldCorridors.IsRailway(line.kind))
				{
					continue;
				}
				bool[] bore = WorldTunnels.BorePoints(k, plan, heights, settings);
				int last = -1;
				for (int i = 0; i < line.points.Length; i++)
				{
					float height = line.track[i] - heights.HeightAt(line.points[i]);
					if (bore[i] || height < settings.ViaductFrom)
					{
						last = -1;
						continue;
					}
					RailPier pier = RailPiers.At(i, height);
					if (pier == RailPier.None)
					{
						continue;
					}
					Assert.IsTrue(pier == RailPier.Tower || height <= RailPiers.TrestleLimit, $"a column {height:F1} m tall at {line.points[i]}");
					Assert.IsTrue(last < 0 || i - last <= RailPiers.TowerEvery, $"a span of {i - last} points at {line.points[i]}");
					towers += pier == RailPier.Tower ? 1 : 0;
					last = i;
				}
			}
			Assert.Greater(towers, 0, "a tall viaduct somewhere");
			foreach (string name in new[] { "Rail Tall Pier", "Rail Pier Head" })
			{
				string path = $"Assets/GeometryNodes/World/Rail/{name}.asset";
				Assert.IsNotNull(UnityEditor.AssetDatabase.LoadMainAssetAtPath(path), path);
			}
		}

		/// The plan's turnouts all have their graphs (RailGraphs.CreateTurnouts)
		[Test]
		public void EveryTurnoutHasItsGraph()
		{
			foreach (string size in new[] { "190", "300" })
			{
				foreach (string side in new[] { "Left", "Right" })
				{
					string path = $"Assets/GeometryNodes/World/Rail/Rail Turnout {size} {side}.asset";
					Assert.IsNotNull(UnityEditor.AssetDatabase.LoadMainAssetAtPath(path), path);
				}
			}
		}

		/// A turnout lies in one plane: each one is on a line, and every line near its toe is level with it
		[Test]
		public void TurnoutsLieOnTheirLinesAndLevel()
		{
			WorldCorridors plan = Plan();
			int turnouts = 0;
			foreach (Node node in plan.Nodes)
			{
				if (node.kind != NodeKind.Turnout)
				{
					continue;
				}
				turnouts++;
				int lines = 0;
				foreach (Corridor line in Railways(plan))
				{
					for (int i = 0; i < line.points.Length; i++)
					{
						if ((line.points[i] - node.centre).sqrMagnitude < 25)
						{
							lines++;
							Assert.AreEqual(node.level, line.track[i], 0.3f, $"a line's height at the turnout at {node.centre}");
							break;
						}
					}
				}
				Assert.GreaterOrEqual(lines, 2, $"the lines at the turnout at {node.centre}");
			}
			Assert.Greater(turnouts, 0);
		}

		/// A viaduct's deck is drawn only where the line is DeckClear or more above the ground: its ends are at the exact
		/// crossing, the ordinary track runs on over the stretch between, and a run with no such point is left whole.
		/// Majeric, 2026-10-31: "a weird box that is sometimes on the track", a deck's parapets standing out of the grass
		[Test]
		public void ADeckStartsOnlyWhereTheGroundHasDroppedClearOfIt()
		{
			// A line 10 m between points, on the radius of a body, its ground below by the given clearances
			Vector3[] Line(float[] clearance, out Vector3[] ground)
			{
				Vector3[] line = new Vector3[clearance.Length];
				ground = new Vector3[clearance.Length];
				for (int i = 0; i < line.Length; i++)
				{
					Vector3 up = Quaternion.Euler(0, i * 0.1f, 0) * Vector3.up;
					line[i] = up * 5000;
					ground[i] = up * (5000 - clearance[i]);
				}
				return line;
			}

			// Starting on the ground and ending on it: the deck's ends at 1.5 m clear, an approach at each end
			float[] clear = { 0.8f, 2.2f, 8f, 3f, 0.4f, 0.1f };
			Vector3[] line = Line(clear, out Vector3[] ground);
			List<Vector3[]> approaches = new List<Vector3[]>();
			LayoutEdges.DeckEnds(line, ground, 0, out Vector3[] deck, out int first, out int last, approaches);
			Assert.AreEqual(1, first);
			Assert.AreEqual(3, last);
			Assert.AreEqual(2, approaches.Count);
			Assert.AreEqual(5, deck.Length, "the crossings and the three points between");
			foreach (Vector3[] approach in approaches)
			{
				Assert.GreaterOrEqual(approach.Length, 2);
			}
			Assert.AreEqual(approaches[0][approaches[0].Length - 1], deck[0], "the track meets the deck");
			Assert.AreEqual(approaches[1][0], deck[deck.Length - 1], "the deck meets the track");
			Assert.AreEqual(5000, deck[0].magnitude, 0.01f, "level with the line");
			Assert.AreEqual(Vector3.Angle(line[0], line[1]) * 0.5f, Vector3.Angle(line[0], deck[0]), 0.001f, "the crossing, halfway where the clearance is 1.5 m");

			// A deck that starts high (a valley's edge) keeps its first point
			clear = new[] { 3f, 9f, 3f, 2f };
			line = Line(clear, out ground);
			approaches.Clear();
			LayoutEdges.DeckEnds(line, ground, 0, out deck, out first, out last, approaches);
			Assert.AreEqual(0, first);
			Assert.AreEqual(3, last);
			Assert.AreEqual(0, approaches.Count);

			// A short bridge, nowhere clear by the surface (the stream is carved), stays whole
			clear = new[] { 0.7f, 0.1f };
			line = Line(clear, out ground);
			approaches.Clear();
			LayoutEdges.DeckEnds(line, ground, 0, out deck, out first, out last, approaches);
			Assert.AreEqual(2, deck.Length);
			Assert.AreEqual(0, approaches.Count);
		}
	}
}
