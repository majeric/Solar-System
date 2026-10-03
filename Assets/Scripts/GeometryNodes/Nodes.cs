using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace GeometryNodes
{
	/// Marks a node class and gives its menu path ("Mesh/Cube"), which is also the key saved in the asset
	[AttributeUsage(AttributeTargets.Class)]
	public sealed class GeoNodeAttribute : System.Attribute
	{
		public readonly string Path;
		public GeoNodeAttribute(string path) => Path = path;
	}

	public sealed class PortDef
	{
		public string Name;
		public ValueKind Kind;
		public object Default;
		/// Whether an unconnected input shows an inline editor (geometry never does)
		public bool Editable => Kind != ValueKind.Geometry;
	}

	public sealed class SettingDef
	{
		public string Name;
		public string[] Options;
		public string Default;
		public bool IsToggle;
		public bool IsText;
	}

	/// A node type: declares its ports and settings in Define, then Run reads inputs and sets outputs through the
	/// context. One instance is made per evaluation of each node (so it may keep state during Run).
	public abstract class GeoNode
	{
		public readonly List<PortDef> Inputs = new();
		public readonly List<PortDef> Outputs = new();
		public readonly List<SettingDef> Settings = new();

		/// The node's saved data (null when defining a prototype for the registry)
		public NodeData Data;

		public abstract void Define();
		public abstract void Run(NodeContext ctx);

		/// Nodes whose ports depend on their data (a group node's graph) override this instead of Define
		public virtual void Configure() { }

		protected PortDef In(string name, ValueKind kind, object def = null)
		{
			var p = new PortDef { Name = name, Kind = kind, Default = def ?? Field.Default(kind).Constant };
			Inputs.Add(p);
			return p;
		}

		protected PortDef InGeometry(string name = "Geometry") => In(name, ValueKind.Geometry);
		protected PortDef InFloat(string name, float def = 0) => In(name, ValueKind.Float, def);
		protected PortDef InInt(string name, int def = 0) => In(name, ValueKind.Int, def);
		protected PortDef InBool(string name, bool def = false) => In(name, ValueKind.Bool, def);
		protected PortDef InVector(string name, Vector3 def) => In(name, ValueKind.Vector, def);
		protected PortDef InVector(string name) => In(name, ValueKind.Vector, Vector3.zero);
		protected PortDef InColor(string name, Color def) => In(name, ValueKind.Color, def);
		protected PortDef InString(string name, string def = "") => In(name, ValueKind.String, def);
		protected PortDef InObject(string name) => In(name, ValueKind.Object, null);
		protected PortDef InSelection(string name = "Selection") => In(name, ValueKind.Bool, true);

		protected PortDef Out(string name, ValueKind kind)
		{
			var p = new PortDef { Name = name, Kind = kind };
			Outputs.Add(p);
			return p;
		}

		protected PortDef OutGeometry(string name = "Geometry") => Out(name, ValueKind.Geometry);

		protected SettingDef Setting(string name, string def, params string[] options)
		{
			var s = new SettingDef { Name = name, Options = options, Default = def };
			Settings.Add(s);
			return s;
		}

		protected SettingDef SettingToggle(string name, bool def)
		{
			var s = new SettingDef { Name = name, IsToggle = true, Default = def ? "true" : "false" };
			Settings.Add(s);
			return s;
		}

		protected SettingDef SettingText(string name, string def)
		{
			var s = new SettingDef { Name = name, IsText = true, Default = def };
			Settings.Add(s);
			return s;
		}

		protected SettingDef SettingDomain(string def = "Point") => Setting("Domain", def, "Point", "Face", "Corner", "Curve", "Instance");

		public PortDef Input(string name)
		{
			foreach (var p in Inputs) if (p.Name == name) return p;
			return null;
		}

		public PortDef Output(string name)
		{
			foreach (var p in Outputs) if (p.Name == name) return p;
			return null;
		}

		public static Domain ParseDomain(string s)
		{
			return Enum.TryParse<Domain>(s, out var d) ? d : Domain.Point;
		}
	}

	/// What a node sees while it runs: its inputs (geometry or fields), its settings, and where to put outputs
	public sealed class NodeContext
	{
		public readonly GeoNode Node;
		public readonly GraphEvaluator Evaluator;
		public readonly Dictionary<string, object> InputValues = new();
		public readonly Dictionary<string, object> OutputValues = new();
		public readonly Dictionary<string, bool> Connected = new();
		/// While baking: the inputs whose value depends on a Live graph input
		public readonly Dictionary<string, bool> Live = new();

		/// Throws once the evaluation's time budget has run out (or it was cancelled); long loops call it now and then
		public void CheckBudget() => Evaluator?.CheckBudget();

		/// A long node's progress through its own work (0 to 1), for the progress bar
		public void ReportProgress(float fraction) => Evaluator?.ReportProgress(fraction);

		/// The node running on this thread (MainThread.Require marks it)
		[ThreadStatic] public static NodeContext Current;

		/// Whether the node read the world (the scene, physics) while it ran: a cache doesn't keep what it made
		public bool TouchedWorld { get; private set; }

		/// Marks the node, and the group nodes it runs inside, as reading the world
		public void TouchWorld()
		{
			for (var c = this; c != null && !c.TouchedWorld; c = c.Evaluator?.ParentContext) c.TouchedWorld = true;
		}

		/// The context names this node's value depends on (its own Get Context reads, its inputs' and those of the
		/// graphs it ran), each with where it was set when read (null: not set); null when none
		public Dictionary<string, GraphContext> Reads;

		public void NoteRead(string name, GraphContext binding)
		{
			Reads ??= new Dictionary<string, GraphContext>();
			Reads[name] = binding;
		}

		public void NoteReads(Dictionary<string, GraphContext> reads)
		{
			if (reads == null) return;
			foreach (var kv in reads) NoteRead(kv.Key, kv.Value);
		}

		/// A context value set above this node (Set Context), noting that the node depends on it
		public object ReadContext(string name, out bool set)
		{
			var binding = GraphContext.Find(Evaluator?.Context, name);
			NoteRead(name, binding);
			set = binding != null;
			return binding?.Value;
		}

		public NodeContext(GeoNode node, GraphEvaluator evaluator)
		{
			Node = node;
			Evaluator = evaluator;
		}

		public bool IsConnected(string port) => Connected.TryGetValue(port, out var c) && c;
		public bool IsLive(string port) => Live.TryGetValue(port, out var l) && l;

		public object Raw(string port) => InputValues.TryGetValue(port, out var v) ? v : null;

		/// A geometry input, never null (an empty geometry when unconnected). Nodes get their own copy to change.
		public Geometry Geometry(string port = "Geometry")
		{
			return Raw(port) is Geometry g ? g.Clone() : GeometryNodes.Geometry.Empty;
		}

		/// A geometry input to read only: no copy
		public Geometry GeometryRead(string port = "Geometry")
		{
			return Raw(port) is Geometry g ? g : GeometryNodes.Geometry.Empty;
		}

		public Field Field(string port)
		{
			var v = Raw(port);
			if (v is Field f) return f;
			var def = Node.Input(port);
			if (v is Geometry) return GeometryNodes.Field.Default(def?.Kind ?? ValueKind.Float);
			var kind = def?.Kind ?? ValueKind.Float;
			return v != null ? GeometryNodes.Field.Const(kind, v) : GeometryNodes.Field.Const(kind, def?.Default);
		}

		public float Float(string port) => Field(port).Float();
		public int Int(string port) => Field(port).Int();
		public bool Bool(string port) => Field(port).Bool();
		public Vector3 Vector(string port) => Field(port).Vector();
		public Color Color(string port) => Field(port).Color();
		public string String(string port) => Field(port).String();
		public UnityEngine.Object Object(string port) => Field(port).Object();

		public string Setting(string name)
		{
			var def = Node.Settings.Find(s => s.Name == name);
			return Node.Data?.GetSetting(name, def?.Default ?? "") ?? def?.Default ?? "";
		}

		public bool SettingBool(string name) => Setting(name) == "true";
		public Domain SettingDomain(string name = "Domain") => GeoNode.ParseDomain(Setting(name));

		public void Set(string port, object value) => OutputValues[port] = value;
		public void Set(string port, float value) => OutputValues[port] = GeometryNodes.Field.Const(value);
		public void Set(string port, int value) => OutputValues[port] = GeometryNodes.Field.Const(value);
		public void Set(string port, bool value) => OutputValues[port] = GeometryNodes.Field.Const(value);
		public void Set(string port, Vector3 value) => OutputValues[port] = GeometryNodes.Field.Const(value);
		public void Set(string port, Color value) => OutputValues[port] = GeometryNodes.Field.Const(value);
		public void Set(string port, string value) => OutputValues[port] = GeometryNodes.Field.Const(value);
	}

	/// Every node type in the assembly, found once by reflection through the GeoNode attribute
	public static class NodeRegistry
	{
		private static Dictionary<string, Type> _types;

		public static IReadOnlyDictionary<string, Type> Types
		{
			get
			{
				if (_types == null) Scan();
				return _types;
			}
		}

		private static void Scan()
		{
			// Filled before it's shared: a worker evaluating at the same time mustn't see it half made
			var types = new Dictionary<string, Type>();
			foreach (var t in typeof(GeoNode).Assembly.GetTypes())
			{
				if (t.IsAbstract || !typeof(GeoNode).IsAssignableFrom(t)) continue;
				var a = t.GetCustomAttribute<GeoNodeAttribute>();
				if (a != null) types[a.Path] = t;
			}

			_types = types;
		}

		/// A node instance configured for its data (or a bare prototype when data is null)
		public static GeoNode Create(string type, NodeData data = null)
		{
			if (!Types.TryGetValue(type, out var t)) return null;
			var node = (GeoNode)Activator.CreateInstance(t);
			node.Data = data;
			node.Define();
			node.Configure();
			return node;
		}

		public static GeoNode Create(NodeData data) => Create(data.type, data);
	}
}
