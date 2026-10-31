using System.Collections.Generic;
using System.Text;
using NUnit.Framework;
using UnityEngine;

namespace Layout
{
	/// The railways as trains could run them, on the baked plan: no curve tighter than the line's radius, every line
	/// leaving a node along the node's direction, every turnout on both its lines and level, no grade over the line's
	/// limit. Majeric, 2026-10-30: "it splits at right angles and obviously trains can't make those kinds of turns"
	public class RailAlignmentTests
	{
		/// How far apart lines may be at a node, measured over their first 10 m (degrees). A leg turning from its toe has
		/// already turned 1.5 degrees by then on a branch's radius, so two legs either way are 3 apart
		private const float TangentLimit = 3;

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
	}
}
