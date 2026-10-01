using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace GeometryNodes.Editor
{
	public partial class GeometryNodesTests
	{
		[Test]
		public void EdgeInsertionConnectsBothSidesAndUndoesTogether()
		{
			var b = GraphBuilder.New();
			try
			{
				var cube = b.Node("Mesh/Cube");
				b.Output(cube, "Mesh");
				var edge = b.Graph.links[0];
				Assert.IsTrue(GeometryGraphInsertion.Ports(b.Graph, edge, "Geometry/Transform", out var input, out var output));
				Assert.AreEqual("Geometry", input);
				Assert.AreEqual("Geometry", output);
				var count = b.Graph.nodes.Count;
				Undo.IncrementCurrentGroup();
				var node = GeometryGraphInsertion.Insert(b.Graph, edge, "Geometry/Transform", new Vector2(100, 200));
				Assert.AreEqual(cube.Data.id, b.Graph.LinkTo(node.id, "Geometry").fromNode);
				Assert.AreEqual(node.id, b.Graph.LinkTo(b.OutputNode.Data.id, "Geometry").fromNode);
				Assert.AreEqual(2, b.Graph.links.Count);
				Assert.AreEqual(6, b.Graph.Evaluate().Geometry.Mesh.FaceCount);
				Undo.FlushUndoRecordObjects();
				Undo.PerformUndo();
				Assert.AreEqual(count, b.Graph.nodes.Count);
				Assert.AreEqual(1, b.Graph.links.Count);
				Assert.AreEqual(cube.Data.id, b.Graph.links[0].fromNode);
				Undo.PerformRedo();
				Assert.AreEqual(count + 1, b.Graph.nodes.Count);
				Assert.AreEqual(2, b.Graph.links.Count);
			}
			finally { Undo.ClearUndo(b.Graph); Object.DestroyImmediate(b.Graph); }
		}

		[Test]
		public void EdgeInsertionRejectsIncompatibleAndStaleEdges()
		{
			var b = GraphBuilder.New();
			try
			{
				b.Output(b.Node("Mesh/Cube"), "Mesh");
				var edge = b.Graph.links[0];
				var count = b.Graph.nodes.Count;
				Assert.IsFalse(GeometryGraphInsertion.Ports(b.Graph, edge, "Input/Value", out _, out _));
				Assert.IsNull(GeometryGraphInsertion.Insert(b.Graph, edge, "Utility/Math", Vector2.zero));
				Assert.IsNull(GeometryGraphInsertion.Insert(b.Graph, edge, "Mesh/Cube", Vector2.zero));
				Assert.AreEqual(count, b.Graph.nodes.Count);
				Assert.AreSame(edge, b.Graph.links[0]);
				b.Graph.links.Clear();
				Assert.IsNull(GeometryGraphInsertion.Insert(b.Graph, edge, "Geometry/Transform", Vector2.zero));
			}
			finally { Undo.ClearUndo(b.Graph); Object.DestroyImmediate(b.Graph); }
		}

		[Test]
		public void EdgeInsertionSupportsValueFields()
		{
			var b = GraphBuilder.New();
			try
			{
				var value = b.Node("Input/Value").Set("Value", 2f);
				var cube = b.Node("Mesh/Cube").From(value, "Value", "Size");
				var edge = b.Graph.LinkTo(cube.Data.id, "Size");
				Assert.IsTrue(GeometryGraphInsertion.Ports(b.Graph, edge, "Utility/Math", out _, out _));
				Assert.IsFalse(GeometryGraphInsertion.Ports(b.Graph, edge, "Geometry/Transform", out _, out _));
				Assert.IsNotNull(GeometryGraphInsertion.Insert(b.Graph, edge, "Utility/Math", Vector2.zero));
				Assert.AreEqual(2, b.Graph.links.Count);
			}
			finally { Undo.ClearUndo(b.Graph); Object.DestroyImmediate(b.Graph); }
		}
	}
}
