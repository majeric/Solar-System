using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	/// Another graph used as a node: its inputs become ports, its outputs too. The graph is the "Graph" default.
	[GeoNode(Path)]
	public class NodeGroupNode : GeoNode
	{
		public const string Path = "Group/Node Group";

		public override void Define()
		{
			InObject("Graph");
		}

		public override void Configure()
		{
			var graph = Data?.GetDefault("Graph")?.obj as GeometryGraph;
			if (graph == null) return;
			foreach (var p in graph.inputs) In(p.name, p.kind, p.kind == ValueKind.Geometry ? null : p.defaultValue.Value);
			OutGeometry();
			foreach (var p in graph.outputs) Out(p.name, p.kind);
		}

		public override void Run(NodeContext ctx)
		{
			var graph = ctx.Object("Graph") as GeometryGraph;
			if (graph == null)
			{
				ctx.Set("Geometry", Geometry.Empty);
				return;
			}

			var parameters = new Dictionary<string, object>();
			foreach (var p in graph.inputs) parameters[p.name] = ctx.Raw(p.name);
			var result = RunNested(ctx, graph, parameters);
			foreach (var e in result.Errors) throw new System.Exception($"In group '{graph.name}', {e}");
			ctx.Set("Geometry", result.Geometry);
			foreach (var p in graph.outputs)
			{
				if (result.Outputs.TryGetValue(p.name, out var v)) ctx.Set(p.name, v is Geometry ? v : Field.Const(p.kind, v));
			}
		}

		public const int MaxDepth = 16;

		/// Runs graph one level deeper than the node's own evaluator, refusing past MaxDepth so a graph that
		/// contains itself (directly, or through For Each Region or Repeat) stops instead of overflowing the stack
		public static GraphResult RunNested(NodeContext ctx, GeometryGraph graph, IDictionary<string, object> parameters)
		{
			if (ctx.Evaluator.Depth > MaxDepth) throw new System.Exception("Node groups nested too deep (a graph inside itself?)");
			var inner = new GraphEvaluator { Depth = ctx.Evaluator.Depth + 1, LocalToWorld = ctx.Evaluator.LocalToWorld };
			return inner.Run(graph, parameters);
		}
	}
}
