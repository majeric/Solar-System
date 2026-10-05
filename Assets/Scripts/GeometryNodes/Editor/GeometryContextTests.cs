using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace GeometryNodes.Editor
{
	/// Tests of scoped context: Set Context gives a named value to what's evaluated beneath it (nested graphs
	/// included), Get Context reads it, and kept outputs notice when it changes
	public partial class GeometryNodesTests
	{
		/// A body graph: a unit cube lifted by the context value "Lift" (0 when not set)
		private static GraphBuilder LiftedCube(string name = "Lifted cube")
		{
			var body = GraphBuilder.New(name);
			body.Graph.hideFlags = HideFlags.DontSave;
			var lift = body.Node("Group/Get Context").Setting("Name", "Lift").Setting("Type", "Float").Label("Lift from the place");
			var at = body.Node("Utility/Combine XYZ").From(lift, "Value", "Y");
			body.Output(body.Node("Geometry/Transform").From(body.Node("Mesh/Cube"), "Mesh", "Geometry").From(at, "Vector", "Translation"));
			return body;
		}

		/// The top of each cube in a mesh of cubes (six faces each), in order
		private static List<float> CubeTops(MeshData m)
		{
			var tops = new List<float>();
			for (var c = 0; c < m.FaceCount / 6; c++)
			{
				var top = float.MinValue;
				for (var f = c * 6; f < c * 6 + 6; f++)
				{
					for (var k = 0; k < m.FaceSize[f]; k++)
				{
					top = Mathf.Max(top, m.Positions[m.Corners[m.FaceStart[f] + k]].y);
				}
				}
				tops.Add(top);
			}

			tops.Sort();
			return tops;
		}

		[Test]
		public void SetContextReachesTheGraphsBeneathItAndNothingElse()
		{
			var body = LiftedCube();
			var middle = GraphBuilder.New("Middle");
			middle.Graph.hideFlags = HideFlags.DontSave;
			var b = GraphBuilder.New();
			try
			{
				// Two levels down: the middle graph only runs the body
				middle.Output(middle.Node("Group/Node Group").Set("Graph", body.Graph));
				var group = b.Node("Group/Node Group").Set("Graph", middle.Graph).Label("The building");
				var scoped = b.Node("Group/Set Context").Setting("Name", "Lift").Setting("Type", "Float").Set("Value", 5f).From(group, "Geometry", "Geometry");
				// The same group node read inside the scope and outside it, and an inner scope hiding the outer
				var hidden = b.Node("Group/Set Context").Setting("Name", "Lift").Setting("Type", "Float").Set("Value", 2f)
					.From(b.Node("Group/Node Group").Set("Graph", body.Graph), "Geometry", "Geometry");
				var outerAgain = b.Node("Group/Set Context").Setting("Name", "Lift").Setting("Type", "Float").Set("Value", 9f).From(hidden, "Geometry", "Geometry");
				b.Output(b.Node("Geometry/Join Geometry").From(scoped, "Geometry", "Geometry 1").From(group, "Geometry", "Geometry 2").From(outerAgain, "Geometry", "Geometry 3"));

				var r = b.Graph.Evaluate();
				Assert.IsTrue(r.Ok, string.Join("; ", r.Errors));
				var tops = CubeTops(r.Geometry.Mesh);
				CollectionAssert.AreEqual(new[] { 0.5f, 2.5f, 5.5f }, tops, "unset (0), the inner scope's 2 over the outer 9, and 5");
				Assert.IsTrue(r.ContextReads != null && r.ContextReads.ContainsKey("Lift"), "the bare group reads Lift from wherever this graph runs");

				Assert.IsTrue(GraphContext.ReadsOf(body.Graph).Contains("Lift"), "the body reads Lift");
				Assert.IsTrue(GraphContext.ReadsOf(middle.Graph).Contains("Lift"), "and so does the graph running it");
				Assert.IsFalse(GraphContext.ReadsOf(b.Graph).Contains("Lift"), "the graph that sets it doesn't need it from above");
			}
			finally
			{
				GeometryGraph.Free(b.Graph);
				GeometryGraph.Free(middle.Graph);
				GeometryGraph.Free(body.Graph);
			}
		}

		[Test]
		public void ForEachRegionRunsReadTheContextAndKeptOutputsFollowIt()
		{
			var body = LiftedCube("Region body");
			var b = GraphBuilder.New();
			try
			{
				body.Parameter("Centre", ValueKind.Vector, Vector3.zero);
				b.Parameter("Lift", ValueKind.Float, 1f);
				var each = b.Node("Group/For Each Region").Set("Graph", body.Graph).From(ThreeRegions(b), "Geometry", "Regions");
				var scoped = b.Node("Group/Set Context").Setting("Name", "Lift").Setting("Type", "Float").FromInput("Lift", "Value").From(each, "Geometry", "Geometry");
				var other = b.Node("Mesh/Grid").Set("Vertices X", 30).Set("Vertices Y", 30).Label("Unrelated");
				b.Output(b.Node("Geometry/Join Geometry").From(scoped, "Geometry", "Geometry 1").From(other, "Mesh", "Geometry 2"));

				var cache = new GraphCache();
				foreach (var lift in new[] { 1f, 4f, 4f })
				{
					var parameters = new Dictionary<string, object> { ["Lift"] = lift };
					var kept = b.Graph.Evaluate(parameters, Matrix4x4.identity, cache);
					Assert.IsTrue(kept.Ok, string.Join("; ", kept.Errors));
					var fresh = b.Graph.Evaluate(parameters);
					AssertSameMesh(fresh, kept, $"lift {lift}");
					var m = kept.Geometry.Mesh;
					var cubes = 0;
					for (var f = 0; f < m.FaceCount; f++)
					{
						if (Mathf.Abs(m.FaceCentre(f).y - (lift + 0.5f)) < 1e-4f)
						{
							cubes++;
						}
					}
					Assert.AreEqual(3, cubes, $"three cubes' tops at {lift + 0.5f}");
				}
			}
			finally
			{
				GeometryGraph.Free(b.Graph);
				GeometryGraph.Free(body.Graph);
			}
		}
	}
}
