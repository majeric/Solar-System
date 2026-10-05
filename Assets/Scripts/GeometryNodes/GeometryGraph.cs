using System;
using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	/// A value stored on a node's unconnected input, or a parameter's default: every kind fits in four floats, a
	/// string or an object reference
	[Serializable]
	public class PortValue
	{
		public string port;
		public ValueKind kind;
		public float x, y, z, w = 1;
		public string s = "";
		public UnityEngine.Object obj;

		public object Value
		{
			get
			{
				switch (kind)
				{
					case ValueKind.Int: return Mathf.RoundToInt(x);
					case ValueKind.Bool: return x > 0.5f;
					case ValueKind.Vector: return new Vector3(x, y, z);
					case ValueKind.Color: return new Color(x, y, z, w);
					case ValueKind.String: return s ?? "";
					case ValueKind.Object: return obj;
					default: return x;
				}
			}
			set
			{
				switch (kind)
				{
					case ValueKind.Vector:
					{
						var v = Conv.ToVector(value);
						x = v.x; y = v.y; z = v.z;
						break;
					}
					case ValueKind.Color:
					{
						var c = Conv.ToColor(value);
						x = c.r; y = c.g; z = c.b; w = c.a;
						break;
					}
					case ValueKind.String: s = value?.ToString() ?? ""; break;
					case ValueKind.Object: obj = value as UnityEngine.Object; break;
					case ValueKind.Bool: x = Conv.ToBool(value) ? 1 : 0; break;
					default: x = Conv.ToFloat(value); break;
				}
			}
		}

		public Field ToField() => kind == ValueKind.Object ? Field.Const(obj) : Field.Const(kind, Value);

		public PortValue Clone() => (PortValue)MemberwiseClone();
	}

	/// A node in the asset: its type (the registry key, e.g. "Mesh/Cube"), its settings and its inputs' defaults
	[Serializable]
	public class NodeData
	{
		public int id;
		public string type;
		public Vector2 position;
		public string label;
		public List<Setting> settings = new();
		public List<PortValue> defaults = new();
		/// Draw what the node makes in the scene view (its debug view: regions, points, curves, values), for the
		/// renderers showing this graph. Editor only, off by default; the evaluator keeps this node's outputs only when on.
		public bool debugView;
		/// The graph this node is in (not saved; set when the graph loads, adds the node or is evaluated), so a node
		/// whose ports depend on its links can find them (a body linked from a graph input with an interface)
		[NonSerialized] public GeometryGraph owner;

		public string GetSetting(string name, string fallback = "")
		{
			foreach (var s in settings)
			{
				if (s.name == name)
				{
					return s.value;
				}
			}

			return fallback;
		}

		public void SetSetting(string name, string value)
		{
			foreach (var s in settings)
			{
				if (s.name != name)
				{
					continue;
				}

				s.value = value;
				return;
			}

			settings.Add(new Setting { name = name, value = value });
		}

		public PortValue GetDefault(string port)
		{
			foreach (var d in defaults)
			{
				if (d.port == port)
				{
					return d;
				}
			}

			return null;
		}

		public PortValue EnsureDefault(string port, ValueKind kind, object value)
		{
			var d = GetDefault(port);
			if (d != null)
			{
				if (d.kind != kind) { d.kind = kind; d.Value = value; }
				return d;
			}

			d = new PortValue { port = port, kind = kind };
			d.Value = value;
			defaults.Add(d);
			return d;
		}
	}

	[Serializable]
	public class Setting
	{
		public string name;
		public string value;
	}

	[Serializable]
	public class LinkData
	{
		public int fromNode;
		public string fromPort;
		public int toNode;
		public string toPort;
	}

	/// A group input (exposed parameter) or group output of the graph
	[Serializable]
	public class GraphParameter
	{
		public string name;
		public ValueKind kind = ValueKind.Float;
		public PortValue defaultValue = new();
		public float min, max = 1;
		public bool hasRange;
		/// Changes while the game runs (an iris opening, a ladder coming down): the bake keeps what it moves as
		/// separate pieces and freezes everything else. Other inputs are fixed when the graph is baked.
		public bool live;
		/// What it does, in a sentence: shown when hovering over it in the renderer's inspector
		[TextArea] public string tooltip = "";
		/// For a graph input of kind Object that takes a body graph (For Each Region's, Repeat's, a Node Group's): a graph
		/// whose inputs and outputs the graphs passed in share, so a node whose Graph is linked from this input gets
		/// those ports (the graph passed in may lack some: they read its defaults)
		[Tooltip("For a graph input: a graph whose inputs and outputs the graphs passed here share, so the nodes it's linked into get those ports")]
		public GeometryGraph bodyInterface;
	}

	/// A geometry node graph, saved as an asset. Evaluate it from code with Evaluate(parameters); the editor
	/// window edits nodes and links; a GeometryGraphRenderer shows it in a scene.
	[CreateAssetMenu(menuName = "Geometry Nodes/Graph", fileName = "New Geometry Graph")]
	public class GeometryGraph : ScriptableObject
	{
		public List<NodeData> nodes = new();
		public List<LinkData> links = new();
		public List<GraphParameter> inputs = new();
		public List<GraphParameter> outputs = new();
		public int nextId = 1;
		[TextArea] public string notes;

		/// The release of Geometry Nodes this code is (Majeric, 2026-10-04: "a 1.0 version state")
		public const string Release = "1.0";

		/// The graph asset format: 1 is the format of Geometry Nodes 1.0. Assets saved before versioning read 0 and need
		/// nothing changed; a later format adds its conversion to Upgrade, so older assets keep loading
		public const int FormatVersion = 1;

		[SerializeField, HideInInspector] public int formatVersion;

		/// Raised (in the editor) when the asset changes, so previews rebuild
		public event Action Changed;
		public void NotifyChanged() => Changed?.Invoke();

		public NodeData Node(int id)
		{
			foreach (var n in nodes)
			{
				if (n.id == id)
				{
					return n;
				}
			}

			return null;
		}

		public NodeData FindNode(string type)
		{
			foreach (var n in nodes)
			{
				if (n.type == type)
				{
					return n;
				}
			}

			return null;
		}

		private void OnEnable()
		{
			Own();
			Upgrade();
		}

		/// Brings an asset saved in an older format up to FormatVersion (true if it changed). A newer one than this code
		/// knows is left alone and warned about, rather than half-read
		public bool Upgrade()
		{
			if (formatVersion > FormatVersion)
			{
				Debug.LogWarning($"Geometry graph {name} is format {formatVersion}, newer than this Geometry Nodes ({FormatVersion}): update the code");
				return false;
			}

			if (formatVersion == FormatVersion)
			{
				return false;
			}

			// 0 to 1: nothing to convert (1 is the first versioned format)
			formatVersion = FormatVersion;
			return true;
		}

		/// Points every node at this graph (NodeData.owner)
		public void Own()
		{
			foreach (var n in nodes)
			{
				n.owner = this;
			}
		}

		[NonSerialized] private string _name;

		/// The graph's name, readable off the main thread (Object.name isn't): the last one read on the main thread, which
		/// Prepare reads for every graph a job will run
		public string Name
		{
			get
			{
				if (MainThread.IsMain)
				{
					_name = name;
				}

				return _name ?? "";
			}
		}

		/// Reads on the main thread what a worker can't: the names of graph, the graphs inside it and the graphs among
		/// the parameters, and sets the nodes' owners
		public static void Prepare(GeometryGraph graph, IDictionary<string, object> parameters = null)
		{
			var seen = new HashSet<GeometryGraph>();
			void Visit(GeometryGraph g)
			{
				if (g == null || !seen.Add(g))
				{
					return;
				}

				_ = g.Name;
				g.Own();
				foreach (var n in g.nodes)
				{
					foreach (var d in n.defaults)
				{
					Visit(d.obj as GeometryGraph);
				}
				}

				foreach (var p in g.inputs)
				{
					Visit(p.defaultValue?.obj as GeometryGraph);
					Visit(p.bodyInterface);
				}
			}

			Visit(graph);
			if (parameters == null)
			{
				return;
			}

			foreach (var v in parameters.Values)
			{
				Visit(v as GeometryGraph);
			}
		}

		/// The graph and every graph it uses (groups' and bodies' graphs, graphs among its inputs' defaults and among
		/// values, the parameters passed in), each once. Safe off the main thread.
		public static HashSet<GeometryGraph> Nested(GeometryGraph graph, IEnumerable<object> values = null)
		{
			var seen = new HashSet<GeometryGraph>();
			void Visit(GeometryGraph g)
			{
				if (ReferenceEquals(g, null) || !seen.Add(g))
				{
					return;
				}

				foreach (var n in g.nodes)
				{
					foreach (var d in n.defaults)
				{
					if (d.obj is GeometryGraph child)
					{
						Visit(child);
					}
				}
				}

				foreach (var p in g.inputs)
				{
					if (p.defaultValue?.obj is GeometryGraph child)
					{
						Visit(child);
					}
				}
			}

			Visit(graph);
			if (values != null)
			{
				foreach (var v in values)
				{
					if (v is GeometryGraph g)
					{
						Visit(g);
					}
				}
			}

			return seen;
		}

		/// Whether the graph, or a graph it uses, has a Scene Time node (so a renderer keeps the clock Live)
		public static bool UsesSceneTime(GeometryGraph graph, IEnumerable<object> values = null)
		{
			foreach (var g in Nested(graph, values))
			{
				foreach (var n in g.nodes)
			{
				if (n.type == SceneTimeNode.Path)
				{
					return true;
				}
			}
			}

			return false;
		}

		public NodeData AddNode(string type, Vector2 position)
		{
			var n = new NodeData { id = nextId++, type = type, position = position, owner = this };
			nodes.Add(n);
			return n;
		}

		public void RemoveNode(int id)
		{
			nodes.RemoveAll(n => n.id == id);
			links.RemoveAll(l => l.fromNode == id || l.toNode == id);
		}

		public LinkData Link(int fromNode, string fromPort, int toNode, string toPort)
		{
			links.RemoveAll(l => l.toNode == toNode && l.toPort == toPort);
			var link = new LinkData { fromNode = fromNode, fromPort = fromPort, toNode = toNode, toPort = toPort };
			links.Add(link);
			return link;
		}

		public LinkData LinkTo(int toNode, string toPort)
		{
			foreach (var l in links)
			{
				if (l.toNode == toNode && l.toPort == toPort)
				{
					return l;
				}
			}

			return null;
		}

		public GraphParameter Input(string name)
		{
			foreach (var p in inputs)
			{
				if (p.name == name)
				{
					return p;
				}
			}

			return null;
		}

		public GraphParameter AddInput(string name, ValueKind kind, object defaultValue)
		{
			var p = new GraphParameter { name = name, kind = kind, defaultValue = new PortValue { port = name, kind = kind } };
			p.defaultValue.Value = defaultValue;
			inputs.Add(p);
			return p;
		}

		public GraphParameter AddOutput(string name, ValueKind kind)
		{
			var p = new GraphParameter { name = name, kind = kind, defaultValue = new PortValue { port = name, kind = kind } };
			outputs.Add(p);
			return p;
		}

		/// Evaluates the graph. Parameters are the group inputs by name (missing ones use their defaults).
		/// Destroys a graph made in code and the in-memory groups inside it (the DontSave ones code-built groups are
		/// made as; anything shared or saved is left alone). Throwing a code-built graph away without this leaves its
		/// groups behind: thousands piled up in the editor and slowed every evaluation (2026-10-01).
		public static void Free(GeometryGraph graph)
		{
			if (graph == null)
			{
				return;
			}

			var inner = new HashSet<GeometryGraph>();
			void Collect(GeometryGraph g)
			{
				foreach (var n in g.nodes)
				{
					foreach (var d in n.defaults)
				{
					if (d.obj is GeometryGraph child && child != graph && (child.hideFlags & HideFlags.DontSave) != 0 && inner.Add(child))
					{
						Collect(child);
					}
				}
				}
			}

			Collect(graph);
			foreach (var g in inner)
			{
				Release(g);
			}

			Release(graph);

			static void Release(UnityEngine.Object o)
			{
				if (Application.isPlaying)
				{
					UnityEngine.Object.Destroy(o);
				}
				else
				{
					DestroyImmediate(o);
				}
			}
		}

		public GraphResult Evaluate(IDictionary<string, object> parameters = null)
		{
			return new GraphEvaluator().Run(this, parameters);
		}

		/// Evaluates the graph as placed in the world by localToWorld (a renderer's transform), for graphs that
		/// raycast the scene (terrain, planets)
		public GraphResult Evaluate(IDictionary<string, object> parameters, Matrix4x4 localToWorld)
		{
			return new GraphEvaluator { LocalToWorld = localToWorld }.Run(this, parameters);
		}

		/// Evaluates the graph, reusing what cache kept from the last evaluation that a parameter change doesn't reach
		public GraphResult Evaluate(IDictionary<string, object> parameters, Matrix4x4 localToWorld, GraphCache cache)
		{
			return new GraphEvaluator { LocalToWorld = localToWorld, Cache = cache }.Run(this, parameters);
		}

		/// Evaluates and converts to Unity meshes and instances, ready to build
		public GeometryOutput Build(IDictionary<string, object> parameters = null)
		{
			return GeometryOutput.From(Evaluate(parameters));
		}
	}
}
