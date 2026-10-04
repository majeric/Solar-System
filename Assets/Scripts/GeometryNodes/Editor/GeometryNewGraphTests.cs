using NUnit.Framework;
using UnityEngine;

namespace GeometryNodes.Editor
{
	public partial class GeometryNodesTests
	{
		/// A graph made from the Create menu starts with no nodes; opening it in the window gives it its Group Input and
		/// Group Output (the node menu leaves those two out), so it can be wired to output something
		[Test]
		public void NewGraphOpensWithItsGroupInputAndOutput()
		{
			var graph = ScriptableObject.CreateInstance<GeometryGraph>();
			try
			{
				Assert.IsNull(graph.FindNode(GroupOutputNode.Path), "a new graph already had a Group Output");
				Assert.IsTrue(GeometryGraphView.EnsureGroupNodes(graph), "nothing was added to an empty graph");
				Assert.IsNotNull(graph.FindNode(GroupInputNode.Path), "no Group Input");
				Assert.IsNotNull(graph.FindNode(GroupOutputNode.Path), "no Group Output");
				Assert.IsFalse(GeometryGraphView.EnsureGroupNodes(graph), "a second call added more");
				Assert.AreEqual(2, graph.nodes.Count, "the graph should hold exactly the two group nodes");
			}
			finally
			{
				Object.DestroyImmediate(graph);
			}
		}

		/// Graph assets carry their format: one saved before versioning (0) is brought up to the current one on load, and
		/// an example asset made by earlier code still loads and evaluates
		[Test]
		public void GraphFormatUpgradesOldAssetsAndExamplesStillLoad()
		{
			var graph = ScriptableObject.CreateInstance<GeometryGraph>();
			try
			{
				Assert.AreEqual(GeometryGraph.FormatVersion, graph.formatVersion, "a new graph isn't at the current format");
				graph.formatVersion = 0;
				Assert.IsTrue(graph.Upgrade(), "a format 0 graph wasn't upgraded");
				Assert.AreEqual(GeometryGraph.FormatVersion, graph.formatVersion);
				Assert.IsFalse(graph.Upgrade(), "upgrading twice changed it again");
			}
			finally
			{
				Object.DestroyImmediate(graph);
			}

			var fence = UnityEditor.AssetDatabase.LoadAssetAtPath<GeometryGraph>("Assets/GeometryNodes/Examples/Fence.asset");
			Assert.IsNotNull(fence, "the Fence example asset didn't load");
			var result = fence.Evaluate(null);
			Assert.AreEqual(0, result.Errors.Count, "the Fence example has errors: " + string.Join("; ", result.Errors));
			Assert.Greater(result.Geometry.Mesh.FaceCount, 0, "the Fence example made no faces");
		}
	}
}
