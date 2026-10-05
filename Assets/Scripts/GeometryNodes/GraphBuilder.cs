using UnityEngine;

namespace GeometryNodes
{
	/// Builds graphs from code, for examples, tests and game code that wants a graph without the editor:
	///   var b = new GraphBuilder(graph);
	///   var cube = b.Node("Mesh/Cube").Set("Size", new Vector3(2, 1, 2));
	///   var move = b.Node("Geometry/Transform").Set("Translation", Vector3.up).From(cube, "Mesh", "Geometry");
	///   b.Output(move, "Geometry");
	public sealed class GraphBuilder
	{
		public readonly GeometryGraph Graph;
		private float _x;

		public GraphBuilder(GeometryGraph graph)
		{
			Graph = graph;
			if (graph.FindNode(GroupInputNode.Path) == null)
			{
				graph.AddNode(GroupInputNode.Path, new Vector2(-400, 0));
			}
			if (graph.FindNode(GroupOutputNode.Path) == null)
			{
				graph.AddNode(GroupOutputNode.Path, new Vector2(1200, 0));
			}
		}

		/// A fresh in-memory graph (not an asset)
		public static GraphBuilder New(string name = "Graph")
		{
			var g = ScriptableObject.CreateInstance<GeometryGraph>();
			g.name = name;
			return new GraphBuilder(g);
		}

		public NodeRef Input => new(this, Graph.FindNode(GroupInputNode.Path));
		public NodeRef OutputNode => new(this, Graph.FindNode(GroupOutputNode.Path));

		public NodeRef Node(string type, float? x = null, float y = 0)
		{
			if (NodeRegistry.Create(type) == null)
			{
				throw new System.ArgumentException($"No node type '{type}'");
			}
			_x += 240;
			var n = Graph.AddNode(type, new Vector2(x ?? _x, y));
			return new NodeRef(this, n);
		}

		public GraphBuilder Parameter(string name, ValueKind kind, object defaultValue, float min = 0, float max = 1, bool hasRange = false, string tooltip = "")
		{
			var p = Graph.AddInput(name, kind, defaultValue);
			p.min = min;
			p.max = max;
			p.hasRange = hasRange;
			p.tooltip = tooltip;
			return this;
		}

		/// Declares the interface a graph-typed input expects (GraphParameter.bodyInterface): a For Each Region, Repeat or
		/// Node Group whose Graph is linked from it gets body's inputs and outputs as ports. Declare it before linking.
		public GraphBuilder Interface(string parameter, GeometryGraph body)
		{
			var p = Graph.Input(parameter) ?? throw new System.ArgumentException($"The graph has no input \"{parameter}\" to give an interface");
			p.bodyInterface = body;
			return this;
		}

		public GraphBuilder Output(NodeRef from, string port = "Geometry", string outputPort = "Geometry")
		{
			CheckPort(from.Data, port, true);
			Graph.Link(from.Data.id, port, OutputNode.Data.id, outputPort);
			return this;
		}

		public GraphBuilder Link(NodeRef from, string fromPort, NodeRef to, string toPort)
		{
			CheckPort(from.Data, fromPort, true);
			CheckPort(to.Data, toPort, false);
			Graph.Link(from.Data.id, fromPort, to.Data.id, toPort);
			return this;
		}

		/// A link to a port a node doesn't have connects nothing, silently, and loses a part (Boolean's output is
		/// "Mesh"; Join Geometry has eight inputs): refuse it, naming the ports the node does have. The group's own
		/// Input and Output are left alone (code-built groups declare their inputs after linking to them).
		public static void CheckPort(NodeData data, string port, bool output)
		{
			if (data.type == GroupInputNode.Path || data.type == GroupOutputNode.Path)
			{
				return;
			}
			// Join Geometry grows an input for each one linked: any "Geometry n" is one it will have
			if (!output && data.type == JoinGeometryNode.Path && port.StartsWith("Geometry "))
			{
				return;
			}
			var node = NodeRegistry.Create(data);
			if (node == null)
			{
				return;
			}
			var ports = output ? node.Outputs : node.Inputs;
			if (ports.Exists(p => p.Name == port))
			{
				return;
			}
			var names = new System.Collections.Generic.List<string>();
			foreach (var p in ports)
			{
				names.Add(p.Name);
			}
			throw new System.ArgumentException($"{data.type} (node {data.id}{(string.IsNullOrEmpty(data.label) ? "" : " \"" + data.label + "\"")}) has no {(output ? "output" : "input")} \"{port}\"; it has: {string.Join(", ", names)}");
		}

		public readonly struct NodeRef
		{
			public readonly GraphBuilder Builder;
			public readonly NodeData Data;

			public NodeRef(GraphBuilder b, NodeData d)
			{
				Builder = b;
				Data = d;
			}

			public NodeRef Set(string port, float v) => Store(port, ValueKind.Float, v);
			public NodeRef Set(string port, int v) => Store(port, ValueKind.Int, v);
			public NodeRef Set(string port, bool v) => Store(port, ValueKind.Bool, v);
			public NodeRef Set(string port, Vector3 v) => Store(port, ValueKind.Vector, v);
			public NodeRef Set(string port, Color v) => Store(port, ValueKind.Color, v);
			public NodeRef Set(string port, string v) => Store(port, ValueKind.String, v);
			public NodeRef Set(string port, Object v) => Store(port, ValueKind.Object, v);

			public NodeRef Setting(string name, string value)
			{
				Data.SetSetting(name, value);
				return this;
			}

			public NodeRef Setting(string name, bool value) => Setting(name, value ? "true" : "false");

			public NodeRef Label(string label)
			{
				Data.label = label;
				return this;
			}

			public NodeRef At(float x, float y)
			{
				Data.position = new Vector2(x, y);
				return this;
			}

			/// Connects from's output port to this node's input port
			public NodeRef From(NodeRef from, string fromPort, string toPort)
			{
				CheckPort(from.Data, fromPort, true);
				CheckPort(Data, toPort, false);
				Builder.Graph.Link(from.Data.id, fromPort, Data.id, toPort);
				return this;
			}

			/// Connects a graph parameter to this node's input port
			public NodeRef FromInput(string parameter, string toPort)
			{
				CheckPort(Data, toPort, false);
				Builder.Graph.Link(Builder.Input.Data.id, parameter, Data.id, toPort);
				return this;
			}

			/// Sets the value, replacing one set before (EnsureDefault keeps an existing value of the same kind)
			private NodeRef Store(string port, ValueKind kind, object v)
			{
				Data.EnsureDefault(port, kind, v).Value = v;
				return this;
			}
		}
	}
}
