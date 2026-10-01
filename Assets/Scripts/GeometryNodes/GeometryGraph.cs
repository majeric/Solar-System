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

		public string GetSetting(string name, string fallback = "")
		{
			foreach (var s in settings) if (s.name == name) return s.value;
			return fallback;
		}

		public void SetSetting(string name, string value)
		{
			foreach (var s in settings)
			{
				if (s.name != name) continue;
				s.value = value;
				return;
			}

			settings.Add(new Setting { name = name, value = value });
		}

		public PortValue GetDefault(string port)
		{
			foreach (var d in defaults) if (d.port == port) return d;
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

		/// Raised (in the editor) when the asset changes, so previews rebuild
		public event Action Changed;
		public void NotifyChanged() => Changed?.Invoke();

		public NodeData Node(int id)
		{
			foreach (var n in nodes) if (n.id == id) return n;
			return null;
		}

		public NodeData FindNode(string type)
		{
			foreach (var n in nodes) if (n.type == type) return n;
			return null;
		}

		public NodeData AddNode(string type, Vector2 position)
		{
			var n = new NodeData { id = nextId++, type = type, position = position };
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
			foreach (var l in links) if (l.toNode == toNode && l.toPort == toPort) return l;
			return null;
		}

		public GraphParameter Input(string name)
		{
			foreach (var p in inputs) if (p.name == name) return p;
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

		/// Evaluates and converts to Unity meshes and instances, ready to build
		public GeometryOutput Build(IDictionary<string, object> parameters = null)
		{
			return GeometryOutput.From(Evaluate(parameters));
		}
	}
}
