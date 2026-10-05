using NUnit.Framework;
using UnityEngine;

namespace GeometryNodes.Editor
{
	public partial class GeometryNodesTests
	{
		/// Join Geometry has one input more than it has linked, joins all of them (past the old eight), and closes a gap
		/// when one is taken out
		[Test]
		public void JoinGeometryGrowsAnInputForEachLinked()
		{
			var b = GraphBuilder.New();
			var join = b.Node("Geometry/Join Geometry");
			Assert.AreEqual(1, NodeRegistry.Create(join.Data).Inputs.Count, "an empty join should have one input");
			for (var i = 0; i < 10; i++) join.From(b.Node("Mesh/Cube").Set("Size", Vector3.one * 0.5f), "Mesh", "Geometry " + (i + 1));
			b.Output(join, "Geometry");
			Assert.AreEqual(11, NodeRegistry.Create(join.Data).Inputs.Count, "ten linked: eleven inputs");
			var result = b.Graph.Evaluate(null);
			Assert.AreEqual(0, result.Errors.Count, string.Join("; ", result.Errors));
			Assert.AreEqual(10 * 6, result.Geometry.Mesh.FaceCount, "all ten cubes joined");

			// Taking out Geometry 4 moves 5..10 up to 4..9, and the join loses an input
			b.Graph.links.RemoveAll(l => l.toNode == join.Data.id && l.toPort == "Geometry 4");
			Assert.IsTrue(JoinGeometryNode.CloseGaps(b.Graph, join.Data), "nothing moved");
			Assert.AreEqual(10, NodeRegistry.Create(join.Data).Inputs.Count, "nine linked: ten inputs");
			Assert.IsTrue(b.Graph.links.Exists(l => l.toNode == join.Data.id && l.toPort == "Geometry 9"));
			Assert.IsFalse(b.Graph.links.Exists(l => l.toNode == join.Data.id && l.toPort == "Geometry 10"));
			Assert.AreEqual(9 * 6, b.Graph.Evaluate(null).Geometry.Mesh.FaceCount, "nine cubes after the gap closed");
		}
	}
}
