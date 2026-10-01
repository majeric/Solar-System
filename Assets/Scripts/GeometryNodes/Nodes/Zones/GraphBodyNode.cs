using System;
using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	/// A node that runs another graph (the "Graph" default) as its body, several times. Like Node Group, the body's
	/// inputs become ports passed through to every run, except the ones the node fills in itself (Reserved).
	public abstract class GraphBodyNode : GeoNode
	{
		/// The body inputs this node sets on each run, so they get no port
		protected abstract string[] Reserved { get; }

		public override void Configure()
		{
			var graph = Data?.GetDefault("Graph")?.obj as GeometryGraph;
			if (graph == null) return;
			foreach (var p in graph.inputs)
			{
				if (Array.IndexOf(Reserved, p.name) >= 0 || Input(p.name) != null) continue;
				In(p.name, p.kind, p.kind == ValueKind.Geometry ? null : p.defaultValue.Value);
			}
		}

		/// The pass-through ports' values, keyed by the body's input names
		protected Dictionary<string, object> PassThrough(NodeContext ctx, GeometryGraph graph)
		{
			var parameters = new Dictionary<string, object>();
			foreach (var p in graph.inputs)
			{
				if (Array.IndexOf(Reserved, p.name) >= 0) continue;
				var v = ctx.Raw(p.name);
				if (v != null) parameters[p.name] = v;
			}

			return parameters;
		}

		/// Runs the body once; its errors become this node's, prefixed with which run it was
		protected static Geometry RunBody(NodeContext ctx, GeometryGraph graph, Dictionary<string, object> parameters, string run)
		{
			var result = NodeGroupNode.RunNested(ctx, graph, parameters);
			if (!result.Ok) throw new Exception($"{run} in \"{graph.name}\": {string.Join("; ", result.Errors)}");
			return result.Geometry;
		}
	}
}
