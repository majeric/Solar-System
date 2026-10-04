using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace GeometryNodes.Editor
{
	/// Debug views of nodes inside node groups and For Each Region bodies: kept once per use or run, where each made
	/// its geometry, and nothing kept when no node is ticked anywhere
	public partial class GeometryNodesTests
	{
		/// A body moving a cube to its input (Offset or Centre), with the Transform as the node to tick
		private static (GeometryGraph Body, NodeData Move) CubeBody(string input)
		{
			var body = GraphBuilder.New("Cube body");
			body.Graph.hideFlags = HideFlags.DontSave;
			body.Parameter(input, ValueKind.Vector, Vector3.zero);
			var move = body.Node("Geometry/Transform").From(body.Node("Mesh/Cube"), "Mesh", "Geometry").FromInput(input, "Translation").Label("Place the cube");
			body.Output(move);
			return (body.Graph, move.Data);
		}

		private static GeometryGraph TwoGroups(GeometryGraph body)
		{
			var b = GraphBuilder.New("Two groups");
			var left = b.Node(NodeGroupNode.Path).Set("Graph", body).Set("Offset", new Vector3(-5, 0, 0)).Label("Left");
			var right = b.Node(NodeGroupNode.Path).Set("Graph", body).Set("Offset", new Vector3(5, 0, 2)).Label("Right");
			b.Output(b.Node("Geometry/Join Geometry").From(left, "Geometry", "Geometry 1").From(right, "Geometry", "Geometry 2"));
			return b.Graph;
		}

		private static GeometryGraph FourLots(GeometryGraph body, out GraphBuilder.NodeRef lots)
		{
			var b = GraphBuilder.New("Four lots");
			lots = b.Node("Region/Grid Regions").Set("Lots X", 2).Set("Lots Z", 2);
			b.Output(b.Node("Group/For Each Region").Set("Graph", body).From(lots, "Regions", "Regions").Label("Lots"));
			return b.Graph;
		}

		private static Vector3 CentreOf(NodeCapture c) => ((Geometry)c.Outputs["Geometry"]).Bounds().center;

		[Test]
		public void DebugViewInsideAGroupIsCapturedOncePerUseWhereItMadeIt()
		{
			var (body, move) = CubeBody("Offset");
			var graph = TwoGroups(body);
			try
			{
				move.debugView = true;
				var r = graph.Evaluate();
				Assert.IsTrue(r.Ok, string.Join("; ", r.Errors));
				Assert.IsNull(r.Captures, "nothing ticked in the outer graph");
				Assert.IsNotNull(r.NestedCaptures);
				Assert.AreEqual(2, r.NestedCaptures.Count, "once per use of the group");
				Assert.IsTrue(r.NestedCaptures.All(c => c.Graph == body && c.NodeId == move.id));
				var left = r.NestedCaptures.Single(c => c.Run == "Left");
				var right = r.NestedCaptures.Single(c => c.Run == "Right");
				Assert.Less(Vector3.Distance(new Vector3(-5, 0, 0), CentreOf(left)), 1e-4f);
				Assert.Less(Vector3.Distance(new Vector3(5, 0, 2), CentreOf(right)), 1e-4f);
				StringAssert.Contains("Left", left.Name, "the label says which use it is");
				Assert.Greater(DebugViews.For(left, r.Geometry).Lines.Count, 0, "it draws");

				// Still there when the outer graph is evaluated again with a cache (the group isn't kept, so it runs)
				var cache = new GraphCache();
				graph.Evaluate(null, Matrix4x4.identity, cache);
				Assert.AreEqual(2, graph.Evaluate(null, Matrix4x4.identity, cache).NestedCaptures?.Count ?? 0);
			}
			finally { GeometryGraph.Free(graph); }
		}

		[Test]
		public void DebugViewInsideForEachRegionIsCapturedOncePerRegionInPlace()
		{
			var (body, move) = CubeBody("Centre");
			var graph = FourLots(body, out var lots);
			try
			{
				move.debugView = true;
				lots.Data.debugView = true;
				var r = graph.Evaluate();
				Assert.IsTrue(r.Ok, string.Join("; ", r.Errors));
				Assert.AreEqual(4, r.NestedCaptures?.Count ?? 0, "once per region");
				// Each run's cube stands on its own lot's centre (the lots from the outer graph's own capture)
				var regions = ((Geometry)r.Captures[lots.Data.id].Outputs["Regions"]).Mesh;
				for (var f = 0; f < 4; f++)
				{
					var c = r.NestedCaptures.Single(x => x.Run == $"Lots Region {f}");
					Assert.Less(Vector3.Distance(regions.FaceCentre(f), CentreOf(c)), 1e-4f, $"region {f}");
				}
			}
			finally { GeometryGraph.Free(graph); }
		}

		[Test]
		public void DebugViewsCaptureNothingInUntouchedGraphs()
		{
			var (body, _) = CubeBody("Offset");
			var groups = TwoGroups(body);
			var (lotBody, _) = CubeBody("Centre");
			var lots = FourLots(lotBody, out _);
			try
			{
				foreach (var g in new[] { groups, lots })
				{
					var r = g.Evaluate();
					Assert.IsTrue(r.Ok, string.Join("; ", r.Errors));
					Assert.IsNull(r.Captures);
					Assert.IsNull(r.NestedCaptures);
				}
			}
			finally
			{
				GeometryGraph.Free(groups);
				GeometryGraph.Free(lots);
			}
		}
	}
}
