using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace GeometryNodes.Editor
{
	public partial class GeometryNodesTests
	{
		private static Rect Box(GeometryGraph g, NodeData n) => new(n.position, GeometryGraphLayout.Estimate(g, n));

		/// Links crossing each other, drawn as straight lines from an output's right edge to an input's left edge
		private static int Crossings(GeometryGraph g)
		{
			var segments = g.links.Select(l =>
			{
				var a = Box(g, g.Node(l.fromNode));
				var b = Box(g, g.Node(l.toNode));
				return (new Vector2(a.xMax, a.center.y), new Vector2(b.xMin, b.center.y));
			}).ToList();
			float Cross(Vector2 o, Vector2 a, Vector2 b) => (a.x - o.x) * (b.y - o.y) - (a.y - o.y) * (b.x - o.x);
			var count = 0;
			for (var i = 0; i < segments.Count; i++)
			for (var j = i + 1; j < segments.Count; j++)
			{
				var (p1, p2) = segments[i];
				var (q1, q2) = segments[j];
				if (p1 == q1 || p2 == q2 || p1 == q2 || p2 == q1) continue;
				if (Cross(p1, p2, q1) * Cross(p1, p2, q2) < 0 && Cross(q1, q2, p1) * Cross(q1, q2, p2) < 0) count++;
			}

			return count;
		}

		[Test]
		public void LayoutRunsLeftToRightWithoutOverlapsAndCutsCrossings()
		{
			foreach (var (name, build) in new (string, System.Action<GraphBuilder>)[] { ("Kerr Forest", ExampleGraphs.KerrForest), ("Hill Town", ExampleGraphs.HillTown), ("Scatter on Hills", ExampleGraphs.ScatterOnHills) })
			{
				var b = GraphBuilder.New(name);
				try
				{
					build(b);
					var g = b.Graph;
					GeometryNodesExamples.LayoutByDepth(g);
					var before = Crossings(g);
					GeometryGraphLayout.Layout(g);
					var after = Crossings(g);
					Assert.LessOrEqual(after, before, name + ": fewer crossing links than the old layout");
					foreach (var l in g.links)
						Assert.Less(g.Node(l.fromNode).position.x, g.Node(l.toNode).position.x, $"{name}: every link runs left to right");
					var boxes = g.nodes.Select(n => Box(g, n)).ToList();
					for (var i = 0; i < boxes.Count; i++)
					for (var j = i + 1; j < boxes.Count; j++)
						Assert.IsFalse(boxes[i].Overlaps(boxes[j]), $"{name}: {g.nodes[i].type} and {g.nodes[j].type} overlap");
					var output = g.FindNode(GroupOutputNode.Path);
					Assert.AreEqual(g.nodes.Max(n => n.position.x), output.position.x, name + ": the output on the right");
					var input = g.FindNode(GroupInputNode.Path);
					if (input != null && g.links.Any(l => l.fromNode == input.id)) Assert.AreEqual(g.nodes.Min(n => n.position.x), input.position.x, name + ": the inputs on the left");
					Debug.Log($"{name}: {before} crossings before, {after} after");
				}
				finally { Object.DestroyImmediate(b.Graph); }
			}
		}

		[Test]
		public void LayingOutASelectionMovesOnlyItWhereItStood()
		{
			var b = GraphBuilder.New("Selection");
			try
			{
				ExampleGraphs.KerrForest(b);
				var g = b.Graph;
				GeometryNodesExamples.LayoutByDepth(g);
				var chosen = g.nodes.Take(5).Select(n => n.id).ToList();
				var others = g.nodes.Where(n => !chosen.Contains(n.id)).ToDictionary(n => n.id, n => n.position);
				var corner = new Vector2(chosen.Min(id => g.Node(id).position.x), chosen.Min(id => g.Node(id).position.y));
				GeometryGraphLayout.Layout(g, chosen);
				foreach (var kv in others) Assert.AreEqual(kv.Value, g.Node(kv.Key).position, "an unselected node stayed put");
				Assert.AreEqual(corner, new Vector2(chosen.Min(id => g.Node(id).position.x), chosen.Min(id => g.Node(id).position.y)), "laid out where it stood");
			}
			finally { Object.DestroyImmediate(b.Graph); }
		}
	}
}
