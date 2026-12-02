using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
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
		/// With a cache: how many of the graph's own nodes kept last time's outputs instead of running
		public int NodesReused;
		/// The context names the result depends on that were set outside the graph (GraphContext), with where they were
		/// set (null: not set); null when none
		public Dictionary<string, GraphContext> ContextReads;
		/// What the nodes with their debug view on (NodeData.debugView) made, by node id, for the scene view to draw;
		/// null when none is on (nothing is kept then)
		public Dictionary<int, NodeCapture> Captures;
		/// The same for ticked nodes inside node groups and For Each Region or Repeat bodies: one per use or run, in
		/// the order they ran (null when none)
		public List<NodeCapture> NestedCaptures;
		public bool Ok => Errors.Count == 0;
	}

	/// A node's values kept for its debug view: what came in, what went out, and, for a node whose outputs are fields,
	/// the geometry the first node using them worked on (where the field means something)
	public sealed class NodeCapture
	{
		public int NodeId;
		public string Type;
		public string Name;
		public Dictionary<string, object> Inputs = new();
		public Dictionary<string, object> Outputs = new();
		/// The inputs that were linked (an unlinked one holds its default)
		public HashSet<string> Linked = new();
		public Geometry UsedOn;
		/// The graph the node is in (a group's body, for a node inside one)
		public GeometryGraph Graph;
		/// Where it ran, for a node inside groups or bodies: the groups' labels and runs ("Lots/Region 3"); "" outside
		public string Run = "";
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
	/// An evaluation ran past its time budget (GraphEvaluator.BudgetSeconds)
	public sealed class BudgetException : Exception
	{
		public BudgetException(double seconds)
			: base($"Stopped: over the {seconds:0.#} s evaluation budget (bake it, split it, or raise GraphEvaluator.BudgetSeconds)")
		{
		}
	}

	public sealed class GraphEvaluator
	{
		private GeometryGraph _graph;
		private IDictionary<string, object> _parameters;
		/// A node's outputs, with the context they were made in: a node evaluated under different Set Context scopes
		/// has one for each that reads differently
		private sealed class Done
		{
			public Dictionary<string, object> Outputs;
			public Dictionary<string, GraphContext> Reads;
			public Done Next;
			/// Not built (posing: frozen geometry), so a node that needs the real thing builds it after all
			public bool Skipped;
		}

		private readonly Dictionary<int, Done> _done = new();
		private readonly HashSet<int> _running = new();
		private GraphResult _result;
		private int _depth;
		/// This graph's nodes with their debug view on (null when none: then nothing is captured)
		private HashSet<int> _debugIds;
		/// This run's captures by node id (for the outermost graph, the result's Captures)
		private Dictionary<int, NodeCapture> _captured;

		/// Whether a ticked node sits in a group or body below (set by the outermost run, handed on): the nested runs
		/// then keep captures too, and group nodes skip the caches that would spare running their insides
		public bool DebugInside;
		/// Where a nested run's captures go: the outermost run's result
		public GraphResult CaptureInto;
		/// Where a nested run sits, for its captures: the groups' labels and runs ("Lots/Region 3")
		public string DebugPath = "";

		/// The scene's clock (seconds) that Scene Time nodes read: the SceneTimeNode.Key parameter, handed on to nested runs
		public double SceneTime;
		/// How many outermost evaluations have run (every thread): for tests proving something didn't evaluate
		public static int Evaluations;
		/// While posing, above 0 while frozen geometry is built after all, because a node making values from it (Sample
		/// Curve reading the track) needs the real thing; nested runs started meanwhile inherit it
		public int BuildingFrozen;

		/// Where the graph's space sits in the world (the renderer's transform), so nodes that look at the scene
		/// (Physics Raycast, Foundation) cast in the right place and "down" means the renderer's down, which on a
		/// planet is towards its centre. Identity when evaluated from code with no renderer.
		public Matrix4x4 LocalToWorld = Matrix4x4.identity;

		/// While baking (null otherwise): which values depend on a Live input, the pieces they move, and whether this
		/// run only poses the pieces (skipping every node no Live input reaches)
		public PieceTracking Tracking;
		/// While baking: this graph's inputs that carry Live values
		public HashSet<string> LiveInputs;
		/// Where this run sits in the nesting of groups and repeats (group node ids and runs), naming the pieces
		/// the same way in every bake and pose; Label is the readable version
		public string Path = "";
		public string Label = "";

		/// Where this run sits, readably, always (Label is kept for baking): the labels (or graph names) of the groups
		/// it's nested in, "City/Core", without the runs' numbers, for naming what the graph makes by place
		public string Place = "";

		/// The graph being run (for tracing what it makes back to it)
		public GeometryGraph Graph => _graph;
		private readonly Dictionary<int, bool> _live = new();
		private Dictionary<int, List<LinkData>> _linksTo;

		/// How long one evaluation may take, nested groups and regions included (seconds; 0 or less for no limit). Past it
		/// the evaluation stops with an error instead of running on: a graph too big for the editor's main thread (a
		/// whole city in For Each Region) froze the editor for half an hour twice before this.
		public static double DefaultBudgetSeconds = 20;

		public double BudgetSeconds = DefaultBudgetSeconds;

		/// When this evaluation's budget runs out (a Stopwatch timestamp; nested evaluators share their outer one's)
		public long Deadline;

		private bool _overBudget;

		public bool OverBudget => Deadline > 0 && Stopwatch.GetTimestamp() > Deadline;

		/// Stops the evaluation (a newer one replaces it): nodes left give empty values, long loops stop at their next
		/// CheckBudget. Nested evaluators share their outer one's.
		public CancellationToken Cancel;

		public bool Cancelled => Cancel.IsCancellationRequested;

		/// How far it has got (the outermost evaluator's nodes; null when nobody's watching)
		public GraphProgress Progress;

		/// Outputs kept from the last evaluation, reused where nothing they depend on changed (outermost graph only)
		public GraphCache Cache;

		/// The group node running this evaluator (null for the outermost), so a node inside that reads the world marks
		/// the group node too
		public NodeContext ParentContext;

		/// The context in force (Set Context scopes, innermost first): set before Run to what the graph is run in (a group
		/// node passes its own), and changed while a Set Context's Geometry is evaluated
		public GraphContext Context;
		private GraphContext _rootContext;

		private int _generation;
		private Dictionary<GeometryGraph, ulong> _hashes;

		/// Throws once the budget has run out or the evaluation is cancelled: for nodes with long loops of their own to
		/// call now and then
		public void CheckBudget()
		{
			if (Cancelled)
			{
				throw new OperationCanceledException("Cancelled");
			}

			if (OverBudget)
			{
				throw new BudgetException(BudgetSeconds);
			}
		}

		/// A long node's own progress (0 to 1), shown with the outermost graph's
		public void ReportProgress(float fraction)
		{
			if (Progress != null && _depth == 0)
			{
				Progress.Current = fraction;
			}
		}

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
			_live.Clear();
			_linksTo = null;
			_overBudget = false;
			_hashes = null;
			_rootContext = Context;
			if (_depth == 0)
			{
				Deadline = BudgetSeconds > 0 ? Stopwatch.GetTimestamp() + (long)(BudgetSeconds * Stopwatch.Frequency) : 0;
			}

			graph.Own();
			if (_depth == 0)
			{
				Interlocked.Increment(ref Evaluations);
				if (_parameters.TryGetValue(SceneTimeNode.Key, out var time) && time != null)
				{
					SceneTime = SceneTimeNode.Seconds(time);
				}
			}

			_debugIds = null;
			_captured = null;
#if UNITY_EDITOR
			// Debug views are the editor's: a build never keeps a node's values, even with a view left on. Nested runs
			// look for ticked nodes only when the outermost found some inside.
			if (_depth == 0)
			{
				CaptureInto = _result;
				DebugPath = "";
				DebugInside = TickedInside(graph, _parameters);
			}

			if (_depth == 0 || DebugInside)
			{
				foreach (var n in graph.nodes)
				{
					if (n.debugView)
					{
						(_debugIds ??= new HashSet<int>()).Add(n.id);
					}
				}
			}
#endif
			// Kept outputs are only for the outermost graph, and never while baking (which tracks what each node makes)
			var caching = Cache != null && _depth == 0 && Tracking == null;
			if (caching)
			{
				_generation = Cache.Begin(graph, LocalToWorld);
			}

			var output = graph.FindNode(GroupOutputNode.Path);
			if (Progress != null && _depth == 0 && output != null)
			{
				Progress.Total = Reachable(output.id);
			}

			if (output == null)
			{
				_result.Errors.Add(new NodeError { NodeId = 0, Message = "The graph has no Group Output node" });
			}
			else
			{
				var done = Evaluate(output);
				var values = done?.Outputs;
				if (done?.Reads != null)
				{
					// What the result read from outside: context set inside the graph is the graph's own business
					foreach (var kv in done.Reads)
					{
						if (GraphContext.Encloses(_rootContext, kv.Value))
						{
							(_result.ContextReads ??= new Dictionary<string, GraphContext>())[kv.Key] = kv.Value;
						}
					}
				}

				if (values != null)
				{
					if (values.TryGetValue("Geometry", out var g) && g is Geometry geo)
					{
						_result.Geometry = geo;
					}

					if (_depth == 0)
					{
						Tracking?.Recorder?.Finished(_result.Geometry);
					}

					foreach (var p in graph.outputs)
					{
						if (values.TryGetValue(p.name, out var v))
						{
							_result.Outputs[p.name] = v is Field f ? f.Single() : v;
						}
					}
				}

				// A node with its debug view on is shown even when nothing reaches the output from it yet
				if (_debugIds != null)
				{
					foreach (var id in _debugIds)
					{
						var n = graph.Node(id);
						if (n != null && !_done.ContainsKey(id) && !Cancelled)
						{
							Evaluate(n);
						}
					}
				}
			}

			if (caching)
			{
				_result.NodesReused = Cache.Reused;
				if (!Cancelled)
				{
					Cache.End(_generation);
				}
			}

			_result.Milliseconds = watch.Elapsed.TotalMilliseconds;
			return _result;
		}

		/// How many nodes the output depends on (what a full evaluation runs), for the progress bar
		private int Reachable(int from)
		{
			var linksTo = new Dictionary<int, List<int>>();
			foreach (var l in _graph.links)
			{
				if (!linksTo.TryGetValue(l.toNode, out var list))
				{
					linksTo[l.toNode] = list = new List<int>();
				}

				list.Add(l.fromNode);
			}

			var seen = new HashSet<int> { from };
			var stack = new Stack<int>();
			stack.Push(from);
			while (stack.Count > 0)
			{
				if (!linksTo.TryGetValue(stack.Pop(), out var list))
				{
					continue;
				}

				foreach (var n in list)
				{
					if (seen.Add(n))
					{
						stack.Push(n);
					}
				}
			}

			return seen.Count;
		}

		/// The value on one output port of a node, evaluating what it needs
		public object Pull(int nodeId, string port)
		{
			var node = _graph.Node(nodeId);
			if (node == null)
			{
				return null;
			}

			var outputs = Evaluate(node)?.Outputs;
			return outputs != null && outputs.TryGetValue(port, out var v) ? v : null;
		}

		/// A node's outputs in the context in force, evaluating it (and what it needs) the first time
		private Done Evaluate(NodeData data)
		{
			_done.TryGetValue(data.id, out var first);
			for (var d = first; d != null; d = d.Next)
			{
				if (GraphContext.Matches(d.Reads, Context) && !(d.Skipped && BuildingFrozen > 0))
				{
					return d;
				}
			}

			if (!_running.Add(data.id))
			{
				Error(data.id, "The graph loops back on itself here");
				return null;
			}

			var node = Create(data);
			var caching = Cache != null && _depth == 0 && Tracking == null;
			Dictionary<string, object> outputs;
			Dictionary<string, GraphContext> reads = null;
			Dictionary<string, object> inputs = null;
			Dictionary<string, bool> linked = null;
			var skipped = false;
			if (Progress != null && _depth == 0)
			{
				Progress.Node = NodeName(data);
			}

			if (node == null)
			{
				Error(data.id, $"Unknown node type '{data.type}'");
				outputs = new Dictionary<string, object>();
			}
			else if (_overBudget || OverBudget || Cancelled)
			{
				// Out of time (or cancelled): one error, then every node left gives empty values without running
				if (!_overBudget)
				{
					Error(data.id, Cancelled ? "Cancelled" : new BudgetException(BudgetSeconds).Message);
				}

				_overBudget = true;
				outputs = new Dictionary<string, object>();
				foreach (var o in node.Outputs)
				{
					outputs[o.Name] = o.Kind == ValueKind.Geometry ? Geometry.Empty : Field.Default(o.Kind);
				}
			}
			else if (Tracking != null && Tracking.Pose && BuildingFrozen == 0 && !(node is GroupInputNode) && !(node is GroupOutputNode) && !IsLiveNode(data.id)
				&& node.Outputs.TrueForAll(o => o.Kind == ValueKind.Geometry))
			{
				// Posing: geometry no Live input reaches is frozen already, so it isn't built
				outputs = new Dictionary<string, object>();
				foreach (var o in node.Outputs)
				{
					outputs[o.Name] = Geometry.Empty;
				}

				skipped = true;
			}
			else
			{
				var ctx = new NodeContext(node, this);
				var tokens = caching ? new object[node.Inputs.Count] : null;
				// Set Context: its Value outside its scope, then its Geometry inside it
				var setContext = node as SetContextNode;
				// Posing: a node making only values (Sample Curve, Curve Length) reads its geometry for real, frozen or not
				var readsReal = Tracking != null && Tracking.Pose && !(node is GroupOutputNode) && node.Outputs.TrueForAll(o => o.Kind != ValueKind.Geometry);
				GraphContext scope = null;
				var outer = Context;
				var order = new List<int>(node.Inputs.Count);
				List<int> fieldsFrom = null;
				for (var i = 0; i < node.Inputs.Count; i++)
				{
					if (setContext == null || node.Inputs[i].Name != "Geometry")
					{
						order.Add(i);
					}
				}

				if (setContext != null)
				{
					order.Add(node.Inputs.FindIndex(p => p.Name == "Geometry"));
				}

				foreach (var i in order)
				{
					var input = node.Inputs[i];
					if (setContext != null && input.Name == "Geometry")
					{
						Context = scope = GraphContext.With(outer, data.GetSetting("Name"), ctx.Raw("Value"), data.GetSetting("Dependency", GroupResultCache.Full));
					}

					var link = _graph.LinkTo(data.id, input.Name);
					object value = null;
					if (link != null && node.Skips(input.Name, ctx))
					{
						ctx.Connected[input.Name] = true;
					}
					else if (link != null)
					{
						var from = _graph.Node(link.fromNode);
						var real = readsReal && input.Kind == ValueKind.Geometry;
						if (real)
						{
							BuildingFrozen++;
						}

						Done done;
						try
						{
							done = from != null ? Evaluate(from) : null;
						}
						finally
						{
							if (real)
							{
								BuildingFrozen--;
							}
						}

						if (done?.Outputs != null && done.Outputs.TryGetValue(link.fromPort, out var v))
						{
							value = v;
						}

						ctx.NoteReads(done?.Reads);
						if (_debugIds != null && value is Field && _debugIds.Contains(link.fromNode))
						{
							(fieldsFrom ??= new List<int>()).Add(link.fromNode);
						}

						if (tokens != null)
						{
							tokens[i] = value;
						}

						ctx.Connected[input.Name] = true;
						// A link from a graph input the graph doesn't have (a typo, or one removed) would read the default, silently
						if (value == null && _graph.Node(link.fromNode)?.type == GroupInputNode.Path && _graph.Input(link.fromPort) == null)
						{
							Error(data.id, $"\"{input.Name}\" is linked from a graph input \"{link.fromPort}\" that the graph doesn't have");
						}

						if (Tracking != null)
						{
							ctx.Live[input.Name] = IsLive(link);
							// A pose needs this node's value but can't build the frozen geometry it reads
							if (Tracking.Pose && input.Kind == ValueKind.Geometry && !(node is GroupOutputNode) && !IsLiveNode(data.id) && !real && BuildingFrozen == 0)
							{
								Tracking.Problems.Add($"{Label}/{NodeName(data)} reads frozen geometry for a Live value");
							}
						}
					}

					if (value == null)
					{
						var def = data.GetDefault(input.Name);
						value = def != null ? def.ToField() : Field.Const(input.Kind, input.Default);
						if (input.Kind == ValueKind.Geometry)
						{
							value = Geometry.Empty;
						}
					}
					else if (input.Kind != ValueKind.Geometry && value is Geometry)
					{
						value = Field.Default(input.Kind);
					}

					ctx.InputValues[input.Name] = value;
				}

				if (fieldsFrom != null)
				{
					UsedOn(fieldsFrom, ctx.InputValues);
				}

				if (scope != null)
				{
					Context = outer;
					// Beyond the Set Context, what was read from its own scope depends on its Value input instead
					if (ctx.Reads != null)
					{
						foreach (var name in new List<string>(ctx.Reads.Keys))
						{
							if (ReferenceEquals(ctx.Reads[name], scope))
							{
								ctx.Reads.Remove(name);
							}
						}
					}
				}

				// What a cache keeps of this node: its data, the identity of everything linked into it, and the context
				// values it read
				string key = null;
				object[] refs = null;
				// A group with ticked nodes inside runs them, so their captures are made
				var cacheable = caching && !(node is GroupInputNode) && !(node is GroupOutputNode) && !GraphCache.NeverCached.Contains(data.type)
					&& !(DebugInside && (node is NodeGroupNode || node is GraphBodyNode));
				if (cacheable)
				{
					key = GraphCache.NodeKey(data, g => GraphCache.ContentHash(g, _hashes ??= new Dictionary<GeometryGraph, ulong>()), out refs);
				}

				if (cacheable && Cache.TryGet(data.id, key, refs, tokens, Context, _generation, out var kept, out var keptReads))
				{
					outputs = kept;
					ctx.NoteReads(keptReads);
				}
				else
				{
					var errors = _result.Errors.Count;
					var ran = Stopwatch.StartNew();
					try
					{
						RunNode(data, ref node, ref ctx);
					}
					catch (Exception e)
					{
						Error(data.id, e is OperationCanceledException ? "Cancelled" : e.Message);
					}

					_result.NodeMilliseconds[data.id] = ran.Elapsed.TotalMilliseconds;
					Tracking?.Recorder?.Ran(this, data, node, ctx);
					outputs = ctx.OutputValues;
					foreach (var o in node.Outputs)
					{
						if (!outputs.ContainsKey(o.Name))
						{
							outputs[o.Name] = o.Kind == ValueKind.Geometry ? Geometry.Empty : Field.Default(o.Kind);
						}
					}

					if (caching)
					{
						Cache.CountRan();
						if (node is GroupInputNode)
						{
							StableInputs(outputs);
						}
						else if (cacheable && !ctx.TouchedWorld && !Cancelled && _result.Errors.Count == errors)
						{
							Cache.Store(data.id, key, refs, tokens, ctx.Reads, _generation, outputs);
						}
					}
				}

				reads = ctx.Reads;
				inputs = ctx.InputValues;
				linked = ctx.Connected;
			}

			if (_debugIds != null && _debugIds.Contains(data.id))
			{
				Capture(data, inputs, linked, outputs);
			}

			if (Progress != null && _depth == 0)
			{
				Progress.Done++;
				Progress.Current = 0;
			}

			_running.Remove(data.id);
			var made = new Done { Outputs = outputs, Reads = reads, Next = first, Skipped = skipped };
			_done[data.id] = made;
			return made;
		}

		/// Keeps a debug-viewed node's values (the first context it's made in, if several): the outermost graph's in the
		/// result's Captures, a nested run's in the outermost result's NestedCaptures (once per run). A group's body
		/// makes its geometry in the outer graph's space, so they draw where the renderer stands like the rest.
		private void Capture(NodeData data, Dictionary<string, object> inputs, Dictionary<string, bool> linked, Dictionary<string, object> outputs)
		{
			_captured ??= new Dictionary<int, NodeCapture>();
			if (_captured.ContainsKey(data.id))
			{
				return;
			}

			var nested = _depth > 0;
			var capture = new NodeCapture
			{
				NodeId = data.id, Type = data.type, Name = nested ? $"{NodeName(data)} ({DebugPath})" : NodeName(data), Graph = _graph, Run = nested ? DebugPath : "",
			};
			if (inputs != null)
			{
				foreach (var kv in inputs)
				{
					capture.Inputs[kv.Key] = kv.Value;
				}
			}

			foreach (var kv in outputs)
			{
				capture.Outputs[kv.Key] = kv.Value;
			}

			if (linked != null)
			{
				foreach (var kv in linked)
				{
					if (kv.Value)
					{
						capture.Linked.Add(kv.Key);
					}
				}
			}

			_captured[data.id] = capture;
			if (!nested)
			{
				_result.Captures = _captured;
			}
			else if (CaptureInto != null)
			{
				lock (CaptureInto)
				{
					(CaptureInto.NestedCaptures ??= new List<NodeCapture>()).Add(capture);
				}
			}
		}

		/// Whether a graph used inside graph (a group's, a body's, one passed in) has a node with its debug view on
		private static bool TickedInside(GeometryGraph graph, IDictionary<string, object> parameters)
		{
			foreach (var g in GeometryGraph.Nested(graph, parameters?.Values))
			{
				if (ReferenceEquals(g, graph))
				{
					continue;
				}

				foreach (var n in g.nodes)
				{
					if (n.debugView)
					{
						return true;
					}
				}
			}

			return false;
		}

		/// A debug-viewed node's fields are read on the geometry of the first node using them
		private void UsedOn(List<int> from, Dictionary<string, object> inputs)
		{
			Geometry used = null;
			foreach (var v in inputs.Values)
			{
				if (v is not Geometry g || g.IsEmpty)
				{
					continue;
				}

				used = g;
				break;
			}

			if (used == null || _captured == null)
			{
				return;
			}

			foreach (var id in from)
			{
				if (_captured.TryGetValue(id, out var c) && c.UsedOn == null)
				{
					c.UsedOn = used;
				}
			}
		}

		/// A node for data, configured for this graph (the group nodes' ports are the graph's own parameters)
		private GeoNode Create(NodeData data)
		{
			var node = NodeRegistry.Create(data);
			if (node is GroupInputNode gi) { gi.Graph = _graph; gi.Configure(); }
			if (node is GroupOutputNode go) { go.Graph = _graph; go.Configure(); }
			return node;
		}

		/// Runs a node. Off the main thread, a node that calls Unity (MainThread.Require, or Unity's own main-thread
		/// check) runs again, afresh, on the main thread; types known to need it go there at once.
		private void RunNode(NodeData data, ref GeoNode node, ref NodeContext ctx)
		{
			if (MainThread.IsMain)
			{
				Invoke(node, ctx);
				return;
			}

			if (!MainThread.NeedsMain(data.type))
			{
				try
				{
					Invoke(node, ctx);
					return;
				}
				catch (Exception e) when (MainThread.IsMainThreadOnly(e))
				{
					// Unity refused it here: remember the type, so its next run goes straight to the main thread
					if (!(e is MainThreadRequiredException) && !MainThread.IsStaleObject(e))
					{
						MainThread.Learn(data.type);
					}
				}

				var again = new NodeContext(Create(data), this);
				foreach (var kv in ctx.InputValues)
				{
					again.InputValues[kv.Key] = kv.Value;
				}

				foreach (var kv in ctx.Connected)
				{
					again.Connected[kv.Key] = kv.Value;
				}

				foreach (var kv in ctx.Live)
				{
					again.Live[kv.Key] = kv.Value;
				}

				if (ctx.TouchedWorld)
				{
					again.TouchWorld();
				}

				ctx = again;
				node = again.Node;
			}

			var n = node;
			var c = ctx;
			MainThread.Run(() => Invoke(n, c), Cancel);
		}

		private static void Invoke(GeoNode node, NodeContext ctx)
		{
			var outer = NodeContext.Current;
			NodeContext.Current = ctx;
			try
			{
				node.Run(ctx);
			}
			finally
			{
				NodeContext.Current = outer;
			}
		}

		/// With a cache: the group input hands out last time's value objects for parameters that haven't changed
		private void StableInputs(Dictionary<string, object> outputs)
		{
			foreach (var p in _graph.inputs)
			{
				if (!outputs.TryGetValue(p.name, out var fresh))
				{
					continue;
				}

				var value = _parameters.TryGetValue(p.name, out var v) && v != null ? v : p.kind == ValueKind.Geometry ? null : p.defaultValue.Value;
				var hash = value is GeometryGraph g ? GraphCache.ContentHash(g, _hashes ??= new Dictionary<GeometryGraph, ulong>()) : 0;
				outputs[p.name] = Cache.StableInput(p.name, value, hash, fresh);
			}
		}

		/// Whether the link carries a value that depends on a Live input
		public bool IsLive(LinkData link)
		{
			if (Tracking == null || link == null)
			{
				return false;
			}

			var from = _graph.Node(link.fromNode);
			if (from == null)
			{
				return false;
			}

			if (from.type == GroupInputNode.Path)
			{
				return LiveInputs != null && LiveInputs.Contains(link.fromPort);
			}

			return IsLiveNode(link.fromNode);
		}

		/// Whether any of the node's inputs depends on a Live input (worked out from the links, without running)
		public bool IsLiveNode(int nodeId)
		{
			if (Tracking == null)
			{
				return false;
			}

			if (_live.TryGetValue(nodeId, out var live))
			{
				return live;
			}

			if (_linksTo == null)
			{
				_linksTo = new Dictionary<int, List<LinkData>>();
				foreach (var l in _graph.links)
				{
					if (!_linksTo.TryGetValue(l.toNode, out var list))
					{
						_linksTo[l.toNode] = list = new List<LinkData>();
					}

					list.Add(l);
				}
			}

			_live[nodeId] = false;
			// A Live clock: Scene Time is Live itself, and so is a group or body with Scene Time somewhere inside
			if (LiveInputs != null && LiveInputs.Contains(SceneTimeNode.Key))
			{
				var data = _graph.Node(nodeId);
				if (data != null && (data.type == SceneTimeNode.Path || data.GetDefault("Graph")?.obj is GeometryGraph body && GeometryGraph.UsesSceneTime(body)))
				{
					return _live[nodeId] = true;
				}
			}

			if (_linksTo.TryGetValue(nodeId, out var links))
			{
				foreach (var l in links)
				{
					if (!IsLive(l))
					{
						continue;
					}

					live = true;
					break;
				}
			}

			return _live[nodeId] = live;
		}

		/// The id of the piece a node makes here: the same in every bake and pose, worked out once per evaluator
		public int PieceId(int nodeId)
		{
			_pieceIds ??= new Dictionary<int, int>();
			if (!_pieceIds.TryGetValue(nodeId, out var id))
			{
				_pieceIds[nodeId] = id = PieceTracking.StableId(Path + "/" + nodeId);
			}

			return id;
		}

		private Dictionary<int, int> _pieceIds;

		/// A node's name for messages and pieces: its label, else its type
		public static string NodeName(NodeData data) => string.IsNullOrEmpty(data.label) ? data.type + " " + data.id : data.label;

		private void Error(int nodeId, string message)
		{
			_result.Errors.Add(new NodeError { NodeId = nodeId, Message = message });
		}

		/// A group input's value: the parameter passed in, else the graph's default
		public object Parameter(GraphParameter p)
		{
			if (_parameters.TryGetValue(p.name, out var v) && v != null)
			{
				if (v is Geometry || v is Field)
				{
					return v;
				}

				if (v is UnityEngine.Object o)
				{
					return Field.Const(o);
				}

				return Field.Const(p.kind, v);
			}

			return p.kind == ValueKind.Geometry ? Geometry.Empty : p.defaultValue.ToField();
		}
	}
}
