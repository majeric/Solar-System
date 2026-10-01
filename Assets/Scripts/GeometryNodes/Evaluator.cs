using System;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;

namespace GeometryNodes
{
	public sealed class GraphResult
	{
		public Geometry Geometry = Geometry.Empty;
		public readonly Dictionary<string, object> Outputs = new();
		public readonly List<NodeError> Errors = new();
		public double Milliseconds;
		/// Each node's own run time (its inputs' time not included), by node id: where a slow graph spends it
		public readonly Dictionary<int, double> NodeMilliseconds = new();
		public bool Ok => Errors.Count == 0;
	}

	public struct NodeError
	{
		public int NodeId;
		public string Message;
		public override string ToString() => $"node {NodeId}: {Message}";
	}

	/// Pulls values through the graph from the group output: each node runs once, when something first asks for
	/// one of its outputs, and its outputs are kept for the other askers. Cycles and node exceptions become errors
	/// on the result rather than crashes, so the editor can show them on the node.
	public sealed class GraphEvaluator
	{
		private GeometryGraph _graph;
		private IDictionary<string, object> _parameters;
		private readonly Dictionary<int, Dictionary<string, object>> _done = new();
		private readonly HashSet<int> _running = new();
		private GraphResult _result;
		private int _depth;

		/// Where the graph's space sits in the world (the renderer's transform), so nodes that look at the scene
		/// (Physics Raycast, Foundation) cast in the right place and "down" means the renderer's down, which on a
		/// planet is towards its centre. Identity when evaluated from code with no renderer.
		public Matrix4x4 LocalToWorld = Matrix4x4.identity;

		/// The nesting of group nodes, to stop a graph that contains itself
		public int Depth
		{
			get => _depth;
			set => _depth = value;
		}

		public GraphResult Run(GeometryGraph graph, IDictionary<string, object> parameters)
		{
			var watch = Stopwatch.StartNew();
			_graph = graph;
			_parameters = parameters ?? new Dictionary<string, object>();
			_result = new GraphResult();
			_done.Clear();
			_running.Clear();

			var output = graph.FindNode(GroupOutputNode.Path);
			if (output == null)
			{
				_result.Errors.Add(new NodeError { NodeId = 0, Message = "The graph has no Group Output node" });
			}
			else
			{
				var values = Outputs(output);
				if (values != null)
				{
					if (values.TryGetValue("Geometry", out var g) && g is Geometry geo) _result.Geometry = geo;
					foreach (var p in graph.outputs)
					{
						if (values.TryGetValue(p.name, out var v)) _result.Outputs[p.name] = v is Field f ? f.Single() : v;
					}
				}
			}

			_result.Milliseconds = watch.Elapsed.TotalMilliseconds;
			return _result;
		}

		/// The value on one output port of a node, evaluating what it needs
		public object Pull(int nodeId, string port)
		{
			var node = _graph.Node(nodeId);
			if (node == null) return null;
			var outputs = Outputs(node);
			return outputs != null && outputs.TryGetValue(port, out var v) ? v : null;
		}

		private Dictionary<string, object> Outputs(NodeData data)
		{
			if (_done.TryGetValue(data.id, out var cached)) return cached;
			if (!_running.Add(data.id))
			{
				Error(data.id, "The graph loops back on itself here");
				return null;
			}

			var node = NodeRegistry.Create(data);
			// The group nodes' ports are the graph's own parameters
			if (node is GroupInputNode gi) { gi.Graph = _graph; gi.Configure(); }
			if (node is GroupOutputNode go) { go.Graph = _graph; go.Configure(); }
			Dictionary<string, object> outputs;
			if (node == null)
			{
				Error(data.id, $"Unknown node type '{data.type}'");
				outputs = new Dictionary<string, object>();
			}
			else
			{
				var ctx = new NodeContext(node, this);
				foreach (var input in node.Inputs)
				{
					var link = _graph.LinkTo(data.id, input.Name);
					object value = null;
					if (link != null)
					{
						value = Pull(link.fromNode, link.fromPort);
						ctx.Connected[input.Name] = true;
					}

					if (value == null)
					{
						var def = data.GetDefault(input.Name);
						value = def != null ? def.ToField() : Field.Const(input.Kind, input.Default);
						if (input.Kind == ValueKind.Geometry) value = Geometry.Empty;
					}
					else if (input.Kind != ValueKind.Geometry && value is Geometry)
					{
						value = Field.Default(input.Kind);
					}

					ctx.InputValues[input.Name] = value;
				}

				var ran = Stopwatch.StartNew();
				try
				{
					node.Run(ctx);
				}
				catch (Exception e)
				{
					Error(data.id, e.Message);
				}

				_result.NodeMilliseconds[data.id] = ran.Elapsed.TotalMilliseconds;
				outputs = ctx.OutputValues;
				foreach (var o in node.Outputs)
				{
					if (!outputs.ContainsKey(o.Name)) outputs[o.Name] = o.Kind == ValueKind.Geometry ? Geometry.Empty : Field.Default(o.Kind);
				}
			}

			_running.Remove(data.id);
			_done[data.id] = outputs;
			return outputs;
		}

		private void Error(int nodeId, string message)
		{
			_result.Errors.Add(new NodeError { NodeId = nodeId, Message = message });
		}

		/// A group input's value: the parameter passed in, else the graph's default
		public object Parameter(GraphParameter p)
		{
			if (_parameters.TryGetValue(p.name, out var v) && v != null)
			{
				if (v is Geometry || v is Field) return v;
				if (v is UnityEngine.Object o) return Field.Const(o);
				return Field.Const(p.kind, v);
			}

			return p.kind == ValueKind.Geometry ? Geometry.Empty : p.defaultValue.ToField();
		}
	}
}
