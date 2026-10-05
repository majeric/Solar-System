using System.Collections.Generic;

namespace GeometryNodes
{
	/// A value Set Context gives everything evaluated beneath it: the nodes its Geometry input is made from, and the
	/// graphs they run (Node Groups, For Each Region runs, Repeats), however deep. Scopes chain: an inner Set Context
	/// of the same name hides an outer one. For ambient facts of a place (its paths, centre, keep-clear zones, how
	/// steep it may build, the time of day), so they needn't be wired through every graph's inputs; per-use choices
	/// (sizes, mixes, seeds, colours) stay inputs.
	public sealed class GraphContext
	{
		public readonly GraphContext Parent;
		public readonly string Name;
		public readonly object Value;

		/// What about Value its readers depend on (GroupResultCache: Full, Footprint or Bounds), so a group kept between
		/// builds is reused when only what its readers don't use has changed
		public readonly string Dependency;

		private GraphContext(GraphContext parent, string name, object value, string dependency)
		{
			Parent = parent;
			Name = name;
			Value = value;
			Dependency = string.IsNullOrEmpty(dependency) ? GroupResultCache.Full : dependency;
		}

		/// scope with name set to value (scope may be null: no context)
		public static GraphContext With(GraphContext scope, string name, object value, string dependency = null) => new(scope, name, value, dependency);

		/// Where name is set in scope (null when it isn't)
		public static GraphContext Find(GraphContext scope, string name)
		{
			for (var s = scope; s != null; s = s.Parent)
			{
				if (s.Name == name)
				{
					return s;
				}
			}
			return null;
		}

		/// Whether binding is scope itself or one of the scopes it sits in (null, "not set", always is)
		public static bool Encloses(GraphContext scope, GraphContext binding)
		{
			if (binding == null)
			{
				return true;
			}
			for (var s = scope; s != null; s = s.Parent)
			{
				if (ReferenceEquals(s, binding))
				{
					return true;
				}
			}
			return false;
		}

		/// Whether reads (name to where it was set when read) would read the same in scope
		public static bool Matches(Dictionary<string, GraphContext> reads, GraphContext scope)
		{
			if (reads == null)
			{
				return true;
			}
			foreach (var kv in reads)
			{
				if (!ReferenceEquals(Find(scope, kv.Key), kv.Value))
				{
					return false;
				}
			}
			return true;
		}

		/// The context names a graph reads that it doesn't set itself (Get Context nodes, in it and the graphs it
		/// runs), for the graph window
		public static SortedSet<string> ReadsOf(GeometryGraph graph)
		{
			var reads = new SortedSet<string>();
			var seen = new HashSet<GeometryGraph>();
			void Visit(GeometryGraph g)
			{
				if (g == null || !seen.Add(g))
				{
					return;
				}
				foreach (var n in g.nodes)
				{
					if (n.type == GetContextNode.Path)
					{
						reads.Add(n.GetSetting("Name"));
					}
					foreach (var d in n.defaults)
					{
						Visit(d.obj as GeometryGraph);
					}
				}
			}

			Visit(graph);
			// What the graph sets itself, it doesn't need from above (roughly: which of its parts a Set Context covers isn't checked)
			if (graph != null)
			{
				foreach (var n in graph.nodes)
				{
					if (n.type == SetContextNode.Path)
					{
						reads.Remove(n.GetSetting("Name"));
					}
				}
			}
			return reads;
		}
	}

	/// Sets a named value for everything evaluated beneath it (see GraphContext): what makes its Geometry input, and
	/// the graphs that runs. The geometry passes through unchanged.
	[GeoNode(Path)]
	public class SetContextNode : GeoNode
	{
		public const string Path = "Group/Set Context";

		public override void Define()
		{
			SettingText("Name", "");
			Setting("Type", "Float", "Float", "Int", "Bool", "Vector", "Color", "String", "Geometry", "Object");
			// What its readers use of the value: all of it, or (a geometry) only its footprint in plan or its bounds. A
			// group kept between builds (GroupResultCache) is reused while that is unchanged.
			Setting("Dependency", GroupResultCache.Full, GroupResultCache.Full, GroupResultCache.Footprint, GroupResultCache.Bounds);
			// Pulled first, outside the scope; then Geometry is evaluated inside it (the evaluator sees to the order)
			In("Value", ValueKind.Float);
			InGeometry();
			OutGeometry();
		}

		public override void Configure()
		{
			var kind = NamedAttributeNode.Kind(Data?.GetSetting("Type", "Float") ?? "Float");
			Input("Value").Kind = kind;
			Input("Value").Default = kind == ValueKind.Geometry ? null : Field.Default(kind).Constant;
		}

		public override void Run(NodeContext ctx)
		{
			ctx.Set("Geometry", ctx.GeometryRead());
		}
	}

	/// Reads a value Set Context gave the nodes beneath it, by name; Default when nothing above sets it
	[GeoNode(Path)]
	public class GetContextNode : GeoNode
	{
		public const string Path = "Group/Get Context";

		public override void Define()
		{
			SettingText("Name", "");
			Setting("Type", "Float", "Float", "Int", "Bool", "Vector", "Color", "String", "Geometry", "Object");
			In("Default", ValueKind.Float);
			Out("Value", ValueKind.Float);
			Out("Is Set", ValueKind.Bool);
		}

		public override void Configure()
		{
			var kind = NamedAttributeNode.Kind(Data?.GetSetting("Type", "Float") ?? "Float");
			Input("Default").Kind = kind;
			Input("Default").Default = kind == ValueKind.Geometry ? null : Field.Default(kind).Constant;
			Output("Value").Kind = kind;
		}

		public override void Run(NodeContext ctx)
		{
			var kind = NamedAttributeNode.Kind(ctx.Setting("Type"));
			var value = ctx.ReadContext(ctx.Setting("Name"), out var set);
			// A value of the wrong sort (geometry where a number was wanted, or the reverse) reads as not set
			if (set && kind == ValueKind.Geometry != value is Geometry)
			{
				set = false;
			}
			ctx.Set("Is Set", set);
			if (set)
			{
				ctx.Set("Value", value);
			}
			else
			{
				ctx.Set("Value", kind == ValueKind.Geometry ? ctx.GeometryRead("Default") : ctx.Field("Default"));
			}
		}
	}
}
