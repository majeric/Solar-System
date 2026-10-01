using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace GeometryNodes.Editor
{
	public partial class GeometryNodesTests
	{
		[Test]
		public void ClipboardPreservesValuesInternalLinksAndFreshIds()
		{
			var b = GraphBuilder.New();
			var destination = GraphBuilder.New();
			var asset = new TerrainData();
			try
			{
				var source = b.Node("Mesh/Cube").Set("Size", new Vector3(2, 3, 4)).Label("My cube");
				var collider = b.Node("Geometry/Mesh Collider").Set("Convex", true).From(source, "Mesh", "Geometry");
				var terrain = b.Node("Geometry/Terrain Collider").Set("Terrain Data", asset);
				var capsule = b.Node("Geometry/Capsule Collider").Setting("Direction", "Z");
				b.Output(collider);
				var text = GeometryGraphClipboard.Copy(b.Graph, b.Graph.nodes.Select(n => n.id));
				Assert.IsTrue(GeometryGraphClipboard.CanPaste(text));
				var offset = new Vector2(30, 60);
				var pasted = GeometryGraphClipboard.Paste(destination.Graph, text, offset);
				Assert.AreEqual(4, pasted.Count);
				Assert.AreEqual(1, destination.Graph.links.Count);
				Assert.AreEqual(1, destination.Graph.nodes.Count(n => n.type == GroupInputNode.Path));
				Assert.AreEqual(1, destination.Graph.nodes.Count(n => n.type == GroupOutputNode.Path));
				var cubeCopy = destination.Graph.Node(pasted[0]);
				Assert.AreEqual("My cube", cubeCopy.label);
				Assert.AreEqual(source.Data.position + offset, cubeCopy.position);
				Assert.AreEqual(new Vector3(2, 3, 4), cubeCopy.GetDefault("Size").Value);
				Assert.AreEqual(true, destination.Graph.Node(pasted[1]).GetDefault("Convex").Value);
				Assert.AreSame(asset, destination.Graph.Node(pasted[2]).GetDefault("Terrain Data").obj);
				Assert.AreEqual("Z", destination.Graph.Node(pasted[3]).GetSetting("Direction"));
				Assert.AreEqual(pasted[0], destination.Graph.links[0].fromNode);
				Assert.AreEqual(pasted[1], destination.Graph.links[0].toNode);
				cubeCopy.GetDefault("Size").Value = Vector3.one;
				Assert.AreEqual(new Vector3(2, 3, 4), source.Data.GetDefault("Size").Value);
				var again = GeometryGraphClipboard.Paste(destination.Graph, text, offset * 2);
				Assert.IsFalse(again.Any(pasted.Contains));
				Assert.AreEqual(destination.Graph.nodes.Count, destination.Graph.nodes.Select(n => n.id).Distinct().Count());
			}
			finally
			{
				Undo.ClearUndo(b.Graph);
				Undo.ClearUndo(destination.Graph);
				Object.DestroyImmediate(b.Graph);
				Object.DestroyImmediate(destination.Graph);
				Object.DestroyImmediate(asset);
			}
		}

		[Test]
		public void ClipboardPasteSupportsUndoAndRedo()
		{
			var b = GraphBuilder.New();
			try
			{
				var cube = b.Node("Mesh/Cube");
				var collider = b.Node("Geometry/Mesh Collider").From(cube, "Mesh", "Geometry");
				var text = GeometryGraphClipboard.Copy(b.Graph, new[] { cube.Data.id, collider.Data.id });
				var nodes = b.Graph.nodes.Count;
				var links = b.Graph.links.Count;
				Undo.IncrementCurrentGroup();
				GeometryGraphClipboard.Paste(b.Graph, text, Vector2.one * 30);
				Undo.FlushUndoRecordObjects();
				Undo.PerformUndo();
				Assert.AreEqual(nodes, b.Graph.nodes.Count);
				Assert.AreEqual(links, b.Graph.links.Count);
				Undo.PerformRedo();
				Assert.AreEqual(nodes + 2, b.Graph.nodes.Count);
				Assert.AreEqual(links + 1, b.Graph.links.Count);
			}
			finally { Undo.ClearUndo(b.Graph); Object.DestroyImmediate(b.Graph); }
		}

		[Test]
		public void ClipboardRejectsOtherTextAndDoesNotCopyExternalLinks()
		{
			Assert.IsFalse(GeometryGraphClipboard.CanPaste("plain text"));
			Assert.IsFalse(GeometryGraphClipboard.CanPaste("Heliopause.GeometryNodes/1\n{broken"));
			var b = GraphBuilder.New();
			try
			{
				var cube = b.Node("Mesh/Cube");
				var collider = b.Node("Geometry/Mesh Collider").From(cube, "Mesh", "Geometry");
				var text = GeometryGraphClipboard.Copy(b.Graph, new[] { collider.Data.id });
				var copy = GeometryGraphClipboard.Paste(b.Graph, text, Vector2.one);
				Assert.AreEqual(1, copy.Count);
				Assert.IsNull(b.Graph.LinkTo(copy[0], "Geometry"));
				Assert.AreEqual("", GeometryGraphClipboard.Copy(b.Graph, new[] { b.Input.Data.id, b.OutputNode.Data.id }));
			}
			finally { Undo.ClearUndo(b.Graph); Object.DestroyImmediate(b.Graph); }
		}
	}
}
