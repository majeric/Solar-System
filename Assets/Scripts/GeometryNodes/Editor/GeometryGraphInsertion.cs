using System.Linq;
using UnityEditor;
using UnityEngine;

namespace GeometryNodes.Editor
{
	public static class GeometryGraphInsertion
	{
		public static bool Compatible(ValueKind from, ValueKind to)
		{
			if (from == ValueKind.Geometry || to == ValueKind.Geometry || from == ValueKind.Object || to == ValueKind.Object)
			{
				return from == to;
			}
			return true;
		}

		private static GeoNode Configured(GeometryGraph graph, NodeData data)
		{
			if (data == null)
			{
				return null;
			}
			var node = NodeRegistry.Create(data);
			if (node is GroupInputNode input) { input.Graph = graph; input.Configure(); }
			if (node is GroupOutputNode output) { output.Graph = graph; output.Configure(); }
			return node;
		}

		public static bool Ports(GeometryGraph graph, LinkData edge, string type, out string input, out string output)
		{
			input = output = null;
			if (graph == null || edge == null || !graph.links.Contains(edge)
				|| type == GroupInputNode.Path || type == GroupOutputNode.Path)
			{
				return false;
			}
			var from = Configured(graph, graph.Node(edge.fromNode))?.Output(edge.fromPort);
			var to = Configured(graph, graph.Node(edge.toNode))?.Input(edge.toPort);
			var candidate = NodeRegistry.Create(type);
			if (from == null || to == null || candidate == null)
			{
				return false;
			}
			// Prefer exact types, then matching names; declaration order breaks remaining ties.
			var a = candidate.Inputs.Where(p => Compatible(from.Kind, p.Kind))
				.OrderByDescending(p => p.Kind == from.Kind).ThenByDescending(p => p.Name == edge.toPort).FirstOrDefault();
			var b = candidate.Outputs.Where(p => Compatible(p.Kind, to.Kind))
				.OrderByDescending(p => p.Kind == to.Kind).ThenByDescending(p => p.Name == edge.fromPort).FirstOrDefault();
			if (a == null || b == null)
			{
				return false;
			}
			input = a.Name;
			output = b.Name;
			return true;
		}

		/// Puts a Reroute on the edge at position, typed like the wire's value (double-clicking a wire does this)
		public static NodeData InsertReroute(GeometryGraph graph, LinkData edge, Vector2 position)
		{
			if (graph == null || edge == null || !graph.links.Contains(edge))
			{
				return null;
			}
			var from = Configured(graph, graph.Node(edge.fromNode))?.Output(edge.fromPort);
			if (from == null)
			{
				return null;
			}
			Undo.RegisterCompleteObjectUndo(graph, "Insert reroute");
			var node = graph.AddNode(RerouteNode.Path, position);
			node.SetSetting("Type", from.Kind.ToString());
			graph.links.Remove(edge);
			graph.Link(edge.fromNode, edge.fromPort, node.id, "Input");
			graph.Link(node.id, "Output", edge.toNode, edge.toPort);
			EditorUtility.SetDirty(graph);
			return node;
		}

		public static NodeData Insert(GeometryGraph graph, LinkData edge, string type, Vector2 position)
		{
			if (!Ports(graph, edge, type, out var input, out var output))
			{
				return null;
			}
			Undo.RegisterCompleteObjectUndo(graph, "Insert node");
			var node = graph.AddNode(type, position);
			graph.links.Remove(edge);
			graph.Link(edge.fromNode, edge.fromPort, node.id, input);
			graph.Link(node.id, output, edge.toNode, edge.toPort);
			EditorUtility.SetDirty(graph);
			return node;
		}
	}
}
