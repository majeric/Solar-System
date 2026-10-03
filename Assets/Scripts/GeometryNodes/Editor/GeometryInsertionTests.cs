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
				var group = UndoTests.Begin();
				var node = GeometryGraphInsertion.Insert(b.Graph, edge, "Geometry/Transform", new Vector2(100, 200));
				Assert.AreEqual(cube.Data.id, b.Graph.LinkTo(node.id, "Geometry").fromNode);
				Assert.AreEqual(node.id, b.Graph.LinkTo(b.OutputNode.Data.id, "Geometry").fromNode);
				Assert.AreEqual(2, b.Graph.links.Count);
				Assert.AreEqual(6, b.Graph.Evaluate().Geometry.Mesh.FaceCount);
				UndoTests.End(group);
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
		public void RerouteOnAWirePassesItsValueThroughAsTheWiresKind()
		{
			var b = GraphBuilder.New();
			try
			{
				// A geometry wire (Cube to Transform) and a value wire (Math to the Transform's scale)
				var cube = b.Node("Mesh/Cube");
				var size = b.Node("Utility/Math").Setting("Operation", "Add").Set("A", 1f).Set("B", 2f);
				var scale = b.Node("Utility/Combine XYZ").From(size, "Value", "X").From(size, "Value", "Y").From(size, "Value", "Z");
				var moved = b.Node("Geometry/Transform").From(cube, "Mesh", "Geometry").From(scale, "Vector", "Scale");
				b.Output(moved);
				var before = b.Graph.Evaluate().Geometry.Bounds();
				var geometryWire = b.Graph.LinkTo(moved.Data.id, "Geometry");
				var valueWire = b.Graph.LinkTo(scale.Data.id, "X");
				var a = GeometryGraphInsertion.InsertReroute(b.Graph, geometryWire, new Vector2(10, 20));
				var c = GeometryGraphInsertion.InsertReroute(b.Graph, valueWire, Vector2.zero);
				Assert.AreEqual("Geometry", a.GetSetting("Type", ""));
				Assert.AreEqual("Float", c.GetSetting("Type", ""));
				Assert.AreEqual(new Vector2(10, 20), a.position);
				Assert.AreEqual(cube.Data.id, b.Graph.LinkTo(a.id, "Input").fromNode);
				Assert.AreEqual(a.id, b.Graph.LinkTo(moved.Data.id, "Geometry").fromNode);
				Assert.AreEqual(c.id, b.Graph.LinkTo(scale.Data.id, "X").fromNode);
				var result = b.Graph.Evaluate();
				Assert.AreEqual(0, result.Errors.Count);
				Assert.AreEqual(before, result.Geometry.Bounds(), "the same cube, scaled 3 times, either way");
				// A second reroute on the rerouted wire chains
				var d = GeometryGraphInsertion.InsertReroute(b.Graph, b.Graph.LinkTo(moved.Data.id, "Geometry"), Vector2.zero);
				Assert.AreEqual("Geometry", d.GetSetting("Type", ""));
				Assert.AreEqual(before, b.Graph.Evaluate().Geometry.Bounds());
				Assert.IsNull(GeometryGraphInsertion.InsertReroute(b.Graph, new LinkData(), Vector2.zero), "not a wire of this graph");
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
