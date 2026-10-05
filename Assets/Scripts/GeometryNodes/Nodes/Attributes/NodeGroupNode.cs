using System.Collections.Generic;

namespace GeometryNodes
{
	/// Another graph used as a node: its inputs become ports, its outputs too. The graph is the "Graph" default.
	[GeoNode(Path)]
	public class NodeGroupNode : GeoNode
	{
		public const string Path = "Group/Node Group";

		public override void Define()
		{
			// What the graph builds (not already in a named object) as one object, named for where it sits ("City/Surfaces")
			SettingToggle("Own Object", false);
			InObject("Graph");
		}

		public override void Configure()
		{
			var graph = Interface(Data);
			if (graph == null)
			{
				return;
			}
			foreach (var p in graph.inputs)
			{
				In(p.name, p.kind, p.kind == ValueKind.Geometry ? null : p.defaultValue.Value);
			}
			OutGeometry();
			foreach (var p in graph.outputs)
			{
				Out(p.name, p.kind);
			}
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
			foreach (var p in graph.inputs)
			{
				parameters[p.name] = ctx.Raw(p.name);
			}
			var own = ctx.SettingBool("Own Object");
			// An own object (a place, a biome) is kept between builds when the build allows (GroupResultCache): read
			// back when nothing it depends on has changed, else evaluated and kept
			string key = null, at = null;
			if (own && GroupResultCache.On && !Live(ctx, graph) && !ctx.Evaluator.DebugInside)
			{
				var outerPlace = ctx.Evaluator.Place;
				var label = string.IsNullOrEmpty(Data?.label) ? graph.Name : Data.label;
				at = string.IsNullOrEmpty(outerPlace) ? label : outerPlace + "/" + label;
				key = GroupResultCache.BaseKey(graph, parameters, at, ctx.Evaluator.LocalToWorld);
			}

			Geometry geometry;
			IDictionary<string, object> outputs;
			var kept = key != null ? GroupResultCache.Load(key, at, ctx.Evaluator.Context) : null;
			if (kept != null)
			{
				ctx.NoteReads(kept.Reads);
				geometry = kept.Geometry;
				outputs = kept.Outputs;
			}
			else
			{
				var result = RunNested(ctx, graph, parameters);
				foreach (var e in result.Errors)
				{
					throw new System.Exception($"In group '{graph.Name}', {e}");
				}
				geometry = result.Geometry;
				outputs = result.Outputs;
				if (key != null && !geometry.HasPieces)
				{
					GroupResultCache.Store(key, at, geometry, outputs, result.ContextReads, ctx.Evaluator.Context);
				}
			}

			if (own)
			{
				// A group that hands back what it was given would otherwise name the caller's (perhaps kept) geometry
				foreach (var v in parameters.Values)
				{
					if (ReferenceEquals(v, geometry))
					{
						geometry = geometry.Clone();
					}
				}
				var named = string.IsNullOrEmpty(Data?.label) ? graph.Name : Data.label;
				var place = ctx.Evaluator?.Place;
				geometry.NameUnnamedFaces((string.IsNullOrEmpty(place) ? named : place + "/" + named) + "/Surfaces", graph);
			}

			// The faces the group hands out are its part, named by its path ("Iris door/Iris blades"): faces a group
			// inside it made keep their longer path (the innermost group wins, nested under the outer ones), and the
			// output builds each part as its own child. Faces it was given and hands back unclaimed become its too.
			var partName = string.IsNullOrEmpty(Data?.label) ? graph.Name : Data.label;
			var partOf = ctx.Evaluator?.Place;
			geometry = geometry.WithPart(string.IsNullOrEmpty(partOf) ? partName : partOf + "/" + partName);

			ctx.Set("Geometry", geometry);
			foreach (var p in graph.outputs)
			{
				if (outputs.TryGetValue(p.name, out var v))
				{
					ctx.Set(p.name, v is Geometry ? v : Field.Const(p.kind, v));
				}
			}
		}

		/// Whether baking moves any of the group's inputs (a Live input): its result then can't be kept
		private static bool Live(NodeContext ctx, GeometryGraph graph)
		{
			if (ctx.Evaluator.Tracking == null)
			{
				return false;
			}
			if (ctx.Evaluator.LiveInputs != null && ctx.Evaluator.LiveInputs.Contains(SceneTimeNode.Key) && GeometryGraph.UsesSceneTime(graph))
			{
				return true;
			}
			foreach (var p in graph.inputs)
			{
				if (ctx.IsLive(p.name) || ctx.Raw(p.name) is Geometry g && g.HasPieces)
				{
					return true;
				}
			}
			return false;
		}

		public const int MaxDepth = 16;

		/// The graph whose inputs and outputs a group node's ports follow: its Graph value, else, with Graph linked from
		/// a graph input, that input's declared interface (GraphParameter.bodyInterface)
		public static GeometryGraph Interface(NodeData data)
		{
			if (data == null)
			{
				return null;
			}
			var own = data.GetDefault("Graph")?.obj as GeometryGraph;
			if (own != null)
			{
				return own;
			}
			var owner = data.owner;
			var link = owner != null ? owner.LinkTo(data.id, "Graph") : null;
			if (link == null || owner.Node(link.fromNode)?.type != GroupInputNode.Path)
			{
				return null;
			}
			var declared = owner.Input(link.fromPort)?.bodyInterface;
			return declared != null ? declared : null;
		}

		/// Runs graph one level deeper than the node's own evaluator, refusing past MaxDepth so a graph that
		/// contains itself (directly, or through For Each Region or Repeat) stops instead of overflowing the stack.
		/// run names which run it is when the node runs the graph several times (a Repeat's iteration).
		public static GraphResult RunNested(NodeContext ctx, GeometryGraph graph, IDictionary<string, object> parameters, string run = null)
		{
			if (ctx.Evaluator.Depth > MaxDepth)
			{
				throw new System.Exception("Node groups nested too deep (a graph inside itself?)");
			}
			var outer = ctx.Evaluator;
			var named = string.IsNullOrEmpty(ctx.Node.Data.label) ? graph.Name : ctx.Node.Data.label;
			var inner = new GraphEvaluator
			{
				Place = string.IsNullOrEmpty(outer.Place) ? named : outer.Place + "/" + named,
				Depth = outer.Depth + 1, LocalToWorld = outer.LocalToWorld, Tracking = outer.Tracking, Deadline = outer.Deadline, BudgetSeconds = outer.BudgetSeconds,
				Cancel = outer.Cancel, ParentContext = ctx, Context = outer.Context,
				SceneTime = outer.SceneTime, BuildingFrozen = outer.BuildingFrozen > 0 ? 1 : 0,
				DebugInside = outer.DebugInside, CaptureInto = outer.CaptureInto,
			};
			if (outer.DebugInside)
			{
				inner.DebugPath = (string.IsNullOrEmpty(outer.DebugPath) ? "" : outer.DebugPath + "/") + named + (run == null ? "" : " " + run);
			}
			if (outer.Tracking != null)
			{
				// Baking: the inner graph's inputs are Live where this node's are, or where they bring moving pieces
				var data = ctx.Node.Data;
				inner.Path = outer.Path + "/" + data.id + (run == null ? "" : "#" + run);
				inner.Label = outer.Label + "/" + (string.IsNullOrEmpty(data.label) ? graph.Name : data.label) + (run == null ? "" : " " + run);
				inner.LiveInputs = new HashSet<string>();
				foreach (var kv in parameters)
				{
					if (ctx.IsLive(kv.Key) || kv.Value is Geometry g && g.HasPieces)
					{
						inner.LiveInputs.Add(kv.Key);
					}
				}
				// The clock is Live all the way down
				if (outer.LiveInputs != null && outer.LiveInputs.Contains(SceneTimeNode.Key))
				{
					inner.LiveInputs.Add(SceneTimeNode.Key);
				}
			}

			var result = inner.Run(graph, parameters);
			// The group node's value depends on the context its graph read
			ctx.NoteReads(result.ContextReads);
			return result;
		}
	}
}
