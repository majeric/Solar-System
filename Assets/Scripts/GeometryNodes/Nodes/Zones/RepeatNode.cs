using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	/// Runs the Graph Iterations times, each run's Geometry output fed into the next run's "Geometry" input, with
	/// "Iteration" (0, 1, ...) when the body declares it. For terraces and floors; 0 iterations passes through.
	[GeoNode("Group/Repeat")]
	public class RepeatNode : GraphBodyNode
	{
		private static readonly string[] ReservedNames = { "Geometry", "Iteration" };
		protected override string[] Reserved => ReservedNames;

		public override void Define()
		{
			InGeometry();
			InInt("Iterations", 1);
			InObject("Graph");
			OutGeometry();
		}

		public override void Run(NodeContext ctx)
		{
			var geometry = ctx.GeometryRead();
			var graph = ctx.Object("Graph") as GeometryGraph;
			var iterations = Mathf.Clamp(ctx.Int("Iterations"), 0, 256);
			if (graph != null)
			{
				var shared = PassThrough(ctx, graph);
				for (var i = 0; i < iterations; i++)
				{
					ctx.CheckBudget();
					var parameters = new Dictionary<string, object>(shared) { ["Geometry"] = geometry, ["Iteration"] = i };
					geometry = RunBody(ctx, graph, parameters, $"Iteration {i}");
					ctx.ReportProgress((i + 1f) / iterations);
				}
			}

			ctx.Set("Geometry", geometry);
		}
	}
}
