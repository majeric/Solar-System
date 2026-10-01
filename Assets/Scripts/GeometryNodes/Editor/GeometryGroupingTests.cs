using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace GeometryNodes.Editor
{
	public partial class GeometryNodesTests
	{
		[Test]
		public void MakeGroupKeepsTheResultAndNamesTheBoundaryPorts()
		{
			var b = GraphBuilder.New();
			var inner = GraphBuilder.New("Inner").Graph;
			try
			{
				b.Parameter("Height", ValueKind.Float, 2f, 0, 5, hasRange: true);
				var cube = b.Node("Mesh/Cube");
				var offset = b.Node("Utility/Combine XYZ").FromInput("Height", "Z");
				var move = b.Node("Geometry/Transform").From(cube, "Mesh", "Geometry").From(offset, "Vector", "Translation");
				b.Output(move);
				var before = b.Graph.Evaluate(new System.Collections.Generic.Dictionary<string, object> { ["Height"] = 3f });
				Assert.IsTrue(before.Ok);

				var node = GeometryGraphGrouping.MakeGroup(b.Graph, new[] { offset.Data.id, move.Data.id }, inner);
				Assert.IsNotNull(node);
				Assert.AreEqual(NodeGroupNode.Path, node.type);
				Assert.AreSame(inner, node.GetDefault("Graph").obj);
				CollectionAssert.AreEquivalent(new[] { "Geometry", "Height" }, inner.inputs.Select(p => p.name));
				Assert.AreEqual(ValueKind.Geometry, inner.Input("Geometry").kind);
				Assert.IsTrue(inner.Input("Height").hasRange);
				Assert.AreEqual(2f, inner.Input("Height").defaultValue.Value, "the default comes from the parent's parameter");
				Assert.AreEqual(5f, inner.Input("Height").max);
				Assert.AreEqual(0, inner.outputs.Count, "the geometry goes out through the main Geometry port");
				Assert.AreEqual(4, inner.nodes.Count);
				Assert.AreEqual(4, b.Graph.nodes.Count);
				Assert.IsNull(b.Graph.Node(move.Data.id));
				Assert.AreEqual(node.id, b.Graph.LinkTo(b.OutputNode.Data.id, "Geometry").fromNode);
				Assert.AreEqual(cube.Data.id, b.Graph.LinkTo(node.id, "Geometry").fromNode);
				Assert.AreEqual("Height", b.Graph.LinkTo(node.id, "Height").fromPort);

				var after = b.Graph.Evaluate(new System.Collections.Generic.Dictionary<string, object> { ["Height"] = 3f });
				Assert.IsTrue(after.Ok, string.Join("; ", after.Errors));
				Assert.AreEqual(before.Geometry.Bounds().center, after.Geometry.Bounds().center);
				Assert.AreEqual(3f, after.Geometry.Bounds().center.z, 1e-4f);
			}
			finally
			{
				Object.DestroyImmediate(b.Graph);
				Object.DestroyImmediate(inner);
			}
		}

		[Test]
		public void MakeGroupSharesPortsFedFromOneSourceAndSkipsTheGraphNodes()
		{
			var b = GraphBuilder.New();
			var inner = GraphBuilder.New("Inner").Graph;
			try
			{
				b.Parameter("A", ValueKind.Float, 1f);
				var v = b.Node("Utility/Combine XYZ").FromInput("A", "X").FromInput("A", "Y");
				var t1 = b.Node("Geometry/Transform").From(v, "Vector", "Translation");
				var t2 = b.Node("Geometry/Transform").From(v, "Vector", "Scale");
				var cube = b.Node("Mesh/Cube");
				b.Link(cube, "Mesh", t1, "Geometry");
				b.Link(cube, "Mesh", t2, "Geometry");
				b.Output(t1);
				Assert.IsNull(GeometryGraphGrouping.MakeGroup(b.Graph, new[] { b.Input.Data.id, b.OutputNode.Data.id }, inner));

				var node = GeometryGraphGrouping.MakeGroup(b.Graph, new[] { v.Data.id, b.Input.Data.id }, inner);
				CollectionAssert.AreEqual(new[] { "A" }, inner.inputs.Select(p => p.name));
				CollectionAssert.AreEqual(new[] { "Vector" }, inner.outputs.Select(p => p.name));
				Assert.AreEqual(ValueKind.Vector, inner.outputs[0].kind);
				Assert.AreEqual(2, inner.links.Count(l => l.fromNode == inner.FindNode(GroupInputNode.Path).id));
				Assert.AreEqual(node.id, b.Graph.LinkTo(t1.Data.id, "Translation").fromNode);
				Assert.AreEqual("Vector", b.Graph.LinkTo(t2.Data.id, "Scale").fromPort);
				var r = b.Graph.Evaluate(new System.Collections.Generic.Dictionary<string, object> { ["A"] = 2f });
				Assert.IsTrue(r.Ok, string.Join("; ", r.Errors));
				Assert.AreEqual(new Vector3(2, 2, 0), r.Geometry.Bounds().center);
			}
			finally
			{
				Object.DestroyImmediate(b.Graph);
				Object.DestroyImmediate(inner);
			}
		}
	}
}
