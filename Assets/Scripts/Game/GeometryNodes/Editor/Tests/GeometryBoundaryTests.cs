using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes.Editor
{
	/// Walls and gates. Enclosure is wanted at landscape scale, so what these check is that a wall follows its curve,
	/// stands at the height asked, reaches below the ground so a slope shows no daylight under it, and costs little
	/// enough per metre to run round a field.
	public partial class HeliopauseNodesTests
	{
		private static Dictionary<string, GeometryGraph> _boundaries;

		private static GeometryGraph Boundary(string name)
		{
			_boundaries ??= BoundaryGraphs.CreateAll(save: false);
			return _boundaries[name];
		}

		/// A straight run of curve from one point to another, as a planner would hand a wall its field boundary
		private static Geometry Line(Vector3 from, Vector3 to)
		{
			CurveData curves = new CurveData();
			curves.AddSpline(new List<Vector3> { from, to }, false);
			return new Geometry { Curves = curves };
		}

		private static GraphResult Wall(string name, Geometry curve, Dictionary<string, object> set = null)
		{
			Dictionary<string, object> parameters = new Dictionary<string, object> { ["Curve"] = curve, ["Seed"] = 3 };
			if (set != null)
			{
				foreach (KeyValuePair<string, object> p in set)
				{
					parameters[p.Key] = p.Value;
				}
			}

			GraphResult r = Boundary(name).Evaluate(parameters);
			Assert.IsTrue(r.Ok, name + ": " + string.Join("; ", r.Errors));
			return r;
		}

		[Test]
		public void AWallFollowsItsCurveAtTheHeightAsked()
		{
			GraphResult r = Wall("Field Wall", Line(new Vector3(-20, 0, 0), new Vector3(20, 0, 0)),
				new Dictionary<string, object> { ["Height"] = 1.2f, ["Thickness"] = 0.5f, ["Pier Spacing"] = 0f });
			Bounds box = r.Geometry.Bounds();
			// A metre of play: the swept section caps the run at each end, so it is its own thickness longer
			Assert.AreEqual(40f, box.size.x, 1f, "it runs the length of its curve");
			Assert.AreEqual(1.2f, box.max.y, 0.02f, "and stands as high as asked");
			Assert.Less(box.min.y, -0.3f, "with its foot below the ground, so a slope shows no daylight under it");
			Assert.Less(box.size.z, 1.2f, "and is a wall, not a strip of ground");

			// The height and thickness are the wall's, not the section's: ask for twice and get twice
			GraphResult taller = Wall("Field Wall", Line(new Vector3(-20, 0, 0), new Vector3(20, 0, 0)),
				new Dictionary<string, object> { ["Height"] = 2f, ["Thickness"] = 0.5f, ["Pier Spacing"] = 0f });
			Assert.AreEqual(2f, taller.Geometry.Bounds().max.y, 0.02f, "twice as high when asked");
			GraphResult thicker = Wall("Field Wall", Line(new Vector3(-20, 0, 0), new Vector3(20, 0, 0)),
				new Dictionary<string, object> { ["Height"] = 1.2f, ["Thickness"] = 0.9f, ["Pier Spacing"] = 0f });
			Assert.Greater(thicker.Geometry.Bounds().size.z, r.Geometry.Bounds().size.z + 0.2f, "and thicker when asked");
		}

		/// A hedge along a line follows it as one run, up a slope too: its top keeps the clipped height over the curve the
		/// whole way, rather than stepping
		[Test]
		public void AHedgeLineFollowsItsCurveUpASlope()
		{
			GraphResult r = Wall("Hedge Line", Line(new Vector3(-20, 0, 0), new Vector3(20, 8, 0)), new Dictionary<string, object> { ["Height"] = 1.25f, ["Width"] = 0.9f });
			Bounds box = r.Geometry.Bounds();
			Assert.AreEqual(40f, box.size.x, 1.2f, "it runs the length of its curve");
			Assert.AreEqual(8 + 1.25f, box.max.y, 0.1f, "its top at the clipped height over the high end");
			Assert.Less(box.min.y, -0.05f, "its foot a little below the ground");
			MeshData m = r.Geometry.Mesh;
			// Every vertex within a hedge's height of the slope under it: one sloping run, not level blocks
			for (int v = 0; v < m.Positions.Count; v++)
			{
				Vector3 p = m.Positions[v];
				float slope = (p.x + 20) / 40 * 8;
				Assert.That(p.y - slope, Is.InRange(-0.3f, 1.4f), $"vertex {v} rides the slope");
			}
		}

		/// A wall round a field is the cheapest thing in the landscape, and it has to stay that way: one section swept
		/// along the run, so the cost is per metre and not per bush
		[Test]
		public void AWallCostsLittleEnoughToRunRoundAField()
		{
			foreach (float length in new[] { 20f, 60f, 200f })
			{
				GraphResult r = Wall("Field Wall", Line(new Vector3(-length / 2, 0, 0), new Vector3(length / 2, 0, 0)));
				int triangles = 0;
				MeshData m = r.Geometry.Mesh;
				for (int f = 0; f < (m?.FaceCount ?? 0); f++)
				{
					triangles += Mathf.Max(0, m.FaceSize[f] - 2);
				}

				Assert.Greater(triangles, 10, length + " m of wall is something");
				Assert.LessOrEqual(triangles / length, BoundaryGraphs.BudgetTrianglesPerMetre,
					length + " m of wall is inside its budget (" + triangles + " triangles, " + (triangles / length) + " a metre)");
			}
		}

		/// Piers are what make a long run read as built rather than extruded, and they come from the spacing asked for
		[Test]
		public void PiersStandAlongTheRunAtTheSpacingAsked()
		{
			Geometry line = Line(new Vector3(-30, 0, 0), new Vector3(30, 0, 0));
			GraphResult none = Wall("Field Wall", line, new Dictionary<string, object> { ["Pier Spacing"] = 0f });
			GraphResult some = Wall("Field Wall", line, new Dictionary<string, object> { ["Pier Spacing"] = 12f });
			GraphResult many = Wall("Field Wall", line, new Dictionary<string, object> { ["Pier Spacing"] = 4f });
			Assert.Greater(some.Geometry.Mesh.FaceCount, none.Geometry.Mesh.FaceCount, "piers add to the run");
			Assert.Greater(many.Geometry.Mesh.FaceCount, some.Geometry.Mesh.FaceCount, "and a closer spacing adds more");
			// A pier stands above the wall it punctuates
			Assert.Greater(some.Geometry.Bounds().max.y, none.Geometry.Bounds().max.y + 0.1f, "and stands above the coping");
			// A garden wall has none: it is a low thing between gardens, not a field boundary
			GraphResult garden = Wall("Garden Wall", line);
			Assert.Less(garden.Geometry.Bounds().max.y, 1f, "a garden wall is low");
		}

		[Test]
		public void AGateFillsItsOpeningBetweenTwoPiers()
		{
			foreach ((string Name, float Width) gate in new[] { ("Gate", 1.4f), ("Field Gate", 3.6f) })
			{
				GraphResult r = Boundary(gate.Name).Evaluate(new Dictionary<string, object> { ["Seed"] = 2 });
				Assert.IsTrue(r.Ok, gate.Name + ": " + string.Join("; ", r.Errors));
				Bounds box = r.Geometry.Bounds();
				// The piers stand outside the opening, so the whole thing is the opening plus two posts
				Assert.AreEqual(gate.Width + 0.68f, box.size.x, 0.1f, gate.Name + " is its opening plus its posts");
				Assert.Greater(box.max.y, 1.4f, gate.Name + " stands above the gate itself");
				Assert.Less(box.size.z, 0.5f, gate.Name + " is a gate, not a building");
				int triangles = 0;
				MeshData m = r.Geometry.Mesh;
				for (int f = 0; f < (m?.FaceCount ?? 0); f++)
				{
					triangles += Mathf.Max(0, m.FaceSize[f] - 2);
				}

				Assert.LessOrEqual(triangles, BoundaryGraphs.BudgetTrianglesGate, gate.Name + " is inside its budget (" + triangles + ")");
			}
		}

		/// Enclosure is wanted everywhere, so the graphs must be as readable as the buildings: named parts, each one
		/// screenful
		[Test]
		public void EveryBoundaryIsNamedPartsInsideTheNodeBudget()
		{
			foreach (string name in BoundaryGraphs.Names)
			{
				GeometryGraph graph = Boundary(name);
				Assert.LessOrEqual(graph.nodes.Count, 25, name + " itself is one screenful (" + graph.nodes.Count + " nodes)");
				List<string> parts = new List<string>();
				foreach (NodeData n in graph.nodes.Where(n => n.type == "Group/Node Group"))
				{
					GeometryGraph inner = n.GetDefault("Graph")?.obj as GeometryGraph;
					Assert.IsNotNull(inner, name + "'s group " + n.label + " has a graph");
					Assert.LessOrEqual(inner.nodes.Count, 25, name + " > " + inner.name + " is one screenful (" + inner.nodes.Count + " nodes)");
					parts.Add(inner.name);
				}

				// A graph small enough to read whole needs no groups; the rule is that nothing is bigger than a screenful
				Assert.IsTrue(parts.Count > 0 || graph.nodes.Count <= 14, name + " is either small or split into named parts");
			}
		}
	}
}
