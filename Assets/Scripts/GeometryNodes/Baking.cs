using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using UnityEngine;

namespace GeometryNodes
{
	/// What a bake keeps track of while the graph evaluates (GraphEvaluator.Tracking): the moving pieces' names, and
	/// what stops a graph baking cleanly. Pose runs only the nodes a Live input reaches, to place the pieces.
	public sealed class PieceTracking
	{
		public bool Pose;
		public readonly Dictionary<int, string> Names = new();
		public readonly List<string> Problems = new();
		/// While a pose is being flattened into a PosePlan: notes every Live node as it runs
		public PosePlan.Recorder Recorder;

		/// Makes what a Transform node is about to move by a Live value a piece of its own: its faces not yet in a
		/// piece are tagged with the piece's id, which is the same in every bake and pose (it comes from where the
		/// node sits in the nesting of groups and repeats)
		public void MakePiece(NodeContext ctx, Geometry g)
		{
			NodeData data = ctx.Node.Data;
			int id = ctx.Evaluator.PieceId(data.id);
			// Names are for the bake; a pose only needs the transform
			if (!Pose)
			{
				Names[id] = ctx.Evaluator.Label + "/" + GraphEvaluator.NodeName(data);
			}
			g.Pieces ??= new Dictionary<int, Matrix4x4>();
			g.Pieces[id] = Matrix4x4.identity;
			MeshData m = g.Mesh;
			if (m != null && m.FaceCount > 0)
			{
				int[] tags = m.FaceAttrs.Get(Geometry.PieceAttribute)?.Ints() ?? new int[m.FaceCount];
				for (int f = 0; f < tags.Length; f++)
				{
					if (tags[f] == 0)
					{
						tags[f] = id;
					}
				}
				m.FaceAttrs.Set(Geometry.PieceAttribute, tags);
			}

			// Colliders and anchors ride on the piece (the iris's blocker, a seat's anchor on a moving part)
			// (copies: collider data is shared between geometries, and only this one moves)
			for (int i = 0; i < g.Colliders.Count; i++)
			{
				if (g.Colliders[i].Piece != 0)
				{
					continue;
				}
				IColliderData copy = g.Colliders[i].Transformed(Matrix4x4.identity);
				copy.Piece = id;
				g.Colliders[i] = copy;
			}
			for (int i = 0; i < g.Anchors.Count; i++)
			{
				if (g.Anchors[i].Piece == 0)
				{
					g.Anchors[i] = g.Anchors[i].OnPiece(id);
				}
			}
			if (!Pose && ((g.Points?.Count ?? 0) > 0 || (g.Curves?.PointCount ?? 0) > 0 || (g.Instances?.Count ?? 0) > 0 || g.Lights.Count > 0))
			{
				Problems.Add($"{Names[id]}: a Live value moves points, curves, instances or lights (only meshes, colliders and anchors can move so far)");
			}
		}

		/// FNV-1a: the same number for the same text on every machine and run (string.GetHashCode isn't), never 0
		public static int StableId(string text)
		{
			unchecked
			{
				uint h = 2166136261;
				foreach (char c in text)
				{
					h = (h ^ c) * 16777619;
				}
				return h == 0 ? 1 : (int)h;
			}
		}
	}

	/// One moving piece of a baked graph: its geometry in its own space and the transform that places it
	public sealed class BakedPiece
	{
		public int Id;
		public string Name;
		public Geometry Geometry;
		public Matrix4x4 Matrix;
	}

	/// A graph split for the game: everything no Live input changes, frozen as it stands, and the pieces Live inputs
	/// move, which only need their transforms set (GraphBaker.Pose) when those inputs change
	public sealed class BakedGraph
	{
		public Geometry Static = Geometry.Empty;
		public readonly List<BakedPiece> Pieces = new();
		/// Why the split isn't sound (a Live input reshapes or recolours geometry, a moving part is mirrored...)
		public readonly List<string> Problems = new();
		public readonly List<NodeError> Errors = new();
		public string[] LiveInputs = new string[0];
		public double Milliseconds;
		/// The pose flattened: replays only the Live arithmetic (null if it couldn't be flattened: Pose instead)
		public PosePlan Plan;
		public bool Ok => Problems.Count == 0 && Errors.Count == 0;
	}

	/// A pose flattened at bake time (Majeric: "try the flattening"): the Live nodes in the order they ran, each
	/// input either a frozen value or an earlier step's output. Replaying it runs just those nodes, with no graph
	/// to walk, no groups to open and no frozen nodes to skip: microseconds, so Live inputs can animate.
	public sealed class PosePlan
	{
		private sealed class Step
		{
			public int Slot;
			public GeoNode Node;
			public GraphEvaluator Evaluator;
			public string[] Ports;
			public object[] Constants;
			public int[] FromStep;
			public string[] FromPort;
			public bool[] Connected;
			public bool[] Live;
		}

		private readonly List<Step> _steps = new();
		private readonly Dictionary<string, GraphParameter> _parameters = new();
		private readonly List<(int Slot, string Name)> _parameterSlots = new();
		/// The Scene Time nodes' slots: each run sets them to the SceneTimeNode.Key parameter
		private readonly List<int> _timeSlots = new();
		/// Every value the plan holds, parameters, clocks and steps alike, in the order they were recorded
		private int _slots;
		private int _resultStep = -1;
		private string _resultPort;
		/// Why it couldn't be flattened (null when it could)
		public string Invalid;
		public int StepCount => _steps.Count;

		/// Where each piece stands for these values (the Live ones; the rest were frozen when it was recorded)
		public Dictionary<int, Matrix4x4> Run(IDictionary<string, object> parameters)
		{
			Dictionary<string, object>[] outputs = new Dictionary<string, object>[_slots];
			PieceTracking tracking = new PieceTracking { Pose = true };
			double time = parameters != null && parameters.TryGetValue(SceneTimeNode.Key, out object t) ? SceneTimeNode.Seconds(t) : 0;
			foreach (int slot in _timeSlots)
			{
				outputs[slot] = new Dictionary<string, object> { ["Seconds"] = Field.Const((float)time) };
			}
			foreach ((int slot, string name) in _parameterSlots)
			{
				GraphParameter p = _parameters[name];
				Field value = parameters != null && parameters.TryGetValue(name, out object v) && v != null ? Field.Const(p.kind, v) : p.defaultValue.ToField();
				outputs[slot] = new Dictionary<string, object> { [name] = value };
			}

			for (int i = 0; i < _steps.Count; i++)
			{
				Step step = _steps[i];
				step.Evaluator.Tracking = tracking;
				NodeContext ctx = new NodeContext(step.Node, step.Evaluator);
				for (int k = 0; k < step.Ports.Length; k++)
				{
					string port = step.Ports[k];
					ctx.InputValues[port] = step.FromStep[k] >= 0 ? outputs[step.FromStep[k]][step.FromPort[k]] : step.Constants[k];
					ctx.Connected[port] = step.Connected[k];
					ctx.Live[port] = step.Live[k];
				}

				step.Node.Run(ctx);
				outputs[step.Slot] = ctx.OutputValues;
			}

			Geometry result = _resultStep >= 0 && outputs[_resultStep].TryGetValue(_resultPort, out object r) ? r as Geometry : null;
			return result?.Pieces ?? new Dictionary<int, Matrix4x4>();
		}

		/// Notes the Live nodes of a pose as they run. Values are followed by identity: a group's inputs and outputs
		/// hand on the very objects they're given, so a step inside a group links straight to one outside it.
		public sealed class Recorder
		{
			public readonly PosePlan Plan = new();
			private readonly Dictionary<object, (int Slot, string Port)> _made = new(ReferenceComparer.Instance);
			private readonly Dictionary<GraphEvaluator, GraphEvaluator> _evaluators = new();

			public void Ran(GraphEvaluator evaluator, NodeData data, GeoNode node, NodeContext ctx)
			{
				if (Plan.Invalid != null)
				{
					return;
				}
				if (node is GroupInputNode)
				{
					// The graph's own Live inputs become the plan's parameters
					if (evaluator.Depth != 0)
					{
						return;
					}
					foreach (GraphParameter p in ((GroupInputNode)node).Graph.inputs)
					{
						if (evaluator.LiveInputs == null || !evaluator.LiveInputs.Contains(p.name) || !ctx.OutputValues.TryGetValue(p.name, out object v) || v == null)
						{
							continue;
						}
						int slot = Plan._slots++;
						Plan._parameterSlots.Add((slot, p.name));
						Plan._parameters[p.name] = p;
						_made[v] = (slot, p.name);
					}

					return;
				}

				// The clock is a value the plan is given, like a Live input
				if (node is SceneTimeNode)
				{
					if (!evaluator.IsLiveNode(data.id) || !ctx.OutputValues.TryGetValue("Seconds", out object seconds) || seconds == null)
					{
						return;
					}
					int slot = Plan._slots++;
					Plan._timeSlots.Add(slot);
					_made[seconds] = (slot, "Seconds");
					return;
				}

				// Group outputs and the nodes that run groups hand values on unchanged; frozen nodes' values are constants
				if (node is GroupOutputNode || node is NodeGroupNode || node is GraphBodyNode || !evaluator.IsLiveNode(data.id))
				{
					return;
				}
				string[] ports = node.Inputs.Select(p => p.Name).ToArray();
				Step step = new Step
				{
					Node = node, Evaluator = Copy(evaluator), Ports = ports, Constants = new object[ports.Length], FromStep = new int[ports.Length],
					FromPort = new string[ports.Length], Connected = new bool[ports.Length], Live = new bool[ports.Length],
				};
				for (int k = 0; k < ports.Length; k++)
				{
					object value = ctx.Raw(ports[k]);
					step.Connected[k] = ctx.IsConnected(ports[k]);
					step.Live[k] = ctx.IsLive(ports[k]);
					if (value != null && _made.TryGetValue(value, out (int Slot, string Port) from))
					{
						step.FromStep[k] = from.Slot;
						step.FromPort[k] = from.Port;
					}
					else
					{
						if (step.Live[k])
						{
							Plan.Invalid = $"{evaluator.Label}/{GraphEvaluator.NodeName(data)}: a Live value reaches {ports[k]} through something that isn't flattened";
							return;
						}

						step.FromStep[k] = -1;
						step.Constants[k] = value;
					}
				}

				int index = step.Slot = Plan._slots++;
				Plan._steps.Add(step);
				foreach (KeyValuePair<string, object> kv in ctx.OutputValues)
				{
					if (kv.Value != null)
					{
						_made[kv.Value] = (index, kv.Key);
					}
				}
			}

			public void Finished(Geometry result)
			{
				if (Plan.Invalid != null)
				{
					return;
				}
				if (!_made.TryGetValue(result, out (int Slot, string Port) at))
				{
					Plan.Invalid = "The graph's output isn't reached by a Live input";
					return;
				}

				Plan._resultStep = at.Slot;
				Plan._resultPort = at.Port;
			}

			/// A stand-in for a step's evaluator: what nodes read from it (where it sits, the world, the nesting)
			private GraphEvaluator Copy(GraphEvaluator e)
			{
				if (_evaluators.TryGetValue(e, out GraphEvaluator copy))
				{
					return copy;
				}
				return _evaluators[e] = new GraphEvaluator { Depth = e.Depth, LocalToWorld = e.LocalToWorld, Path = e.Path, Label = e.Label, LiveInputs = e.LiveInputs };
			}
		}

		private sealed class ReferenceComparer : IEqualityComparer<object>
		{
			public static readonly ReferenceComparer Instance = new();
			bool IEqualityComparer<object>.Equals(object a, object b) => ReferenceEquals(a, b);
			public int GetHashCode(object o) => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(o);
		}
	}

	/// Bakes a graph with Live inputs: evaluates it once, keeping track of what the Live inputs reach, and splits the
	/// result into frozen geometry and moving pieces. Freezing stops at the Transform nodes a Live value drives:
	/// everything upstream of them is frozen into the piece's mesh, and only the transform is worked out live.
	public static class GraphBaker
	{
		/// The graph's Live inputs, and the clock (SceneTimeNode.Key) when it or a graph inside it reads Scene Time
		public static string[] LiveInputs(GeometryGraph graph)
		{
			IEnumerable<string> live = graph.inputs.Where(p => p.live).Select(p => p.name);
			return (GeometryGraph.UsesSceneTime(graph) ? live.Append(SceneTimeNode.Key) : live).ToArray();
		}

		/// live: the inputs treated as Live (default: the graph's; a renderer may bake some of them as constants)
		public static GraphResult Run(GeometryGraph graph, IDictionary<string, object> parameters, Matrix4x4 localToWorld, PieceTracking tracking, IEnumerable<string> live = null)
		{
			GraphEvaluator evaluator = new GraphEvaluator { LocalToWorld = localToWorld, Tracking = tracking, LiveInputs = new HashSet<string>(live ?? LiveInputs(graph)) };
			return evaluator.Run(graph, parameters);
		}

		/// check evaluates again with the Live inputs changed and poses both ways, to prove the split is sound
		public static BakedGraph Bake(GeometryGraph graph, IDictionary<string, object> parameters, Matrix4x4 localToWorld, bool check = true, IEnumerable<string> live = null)
		{
			Stopwatch watch = Stopwatch.StartNew();
			parameters ??= new Dictionary<string, object>();
			BakedGraph baked = new BakedGraph { LiveInputs = (live ?? LiveInputs(graph)).ToArray() };
			PieceTracking tracking = new PieceTracking();
			GraphResult result = Run(graph, parameters, localToWorld, tracking, baked.LiveInputs);
			baked.Errors.AddRange(result.Errors);
			baked.Problems.AddRange(tracking.Problems);
			Split(result.Geometry, tracking, baked);
			if (baked.LiveInputs.Length > 0 && result.Ok)
			{
				baked.Plan = Flatten(graph, parameters, localToWorld, baked.LiveInputs);
				if (baked.Plan.Invalid != null)
				{
					baked.Plan = null;
				}
			}

			if (check && baked.LiveInputs.Length > 0 && result.Ok)
			{
				Check(graph, parameters, localToWorld, baked);
			}
			baked.Milliseconds = watch.Elapsed.TotalMilliseconds;
			return baked;
		}

		/// Records a pose as a PosePlan to replay (its Invalid says why when it can't be flattened)
		public static PosePlan Flatten(GeometryGraph graph, IDictionary<string, object> parameters, Matrix4x4 localToWorld, IEnumerable<string> live = null)
		{
			PieceTracking tracking = new PieceTracking { Pose = true, Recorder = new PosePlan.Recorder() };
			GraphResult result = Run(graph, parameters, localToWorld, tracking, live);
			PosePlan plan = tracking.Recorder.Plan;
			if (!result.Ok)
			{
				plan.Invalid ??= string.Join("; ", result.Errors);
			}
			return plan;
		}

		/// Where the pieces stand for these values: only the nodes a Live input reaches run, so it costs the Live
		/// part's arithmetic, not the graph's geometry
		public static Dictionary<int, Matrix4x4> Pose(GeometryGraph graph, IDictionary<string, object> parameters, Matrix4x4 localToWorld, List<string> problems = null, IEnumerable<string> live = null)
		{
			PieceTracking tracking = new PieceTracking { Pose = true };
			GraphResult result = Run(graph, parameters, localToWorld, tracking, live);
			if (problems != null)
			{
				problems.AddRange(tracking.Problems);
				problems.AddRange(result.Errors.Select(e => e.ToString()));
			}

			return result.Geometry.Pieces ?? new Dictionary<int, Matrix4x4>();
		}

		/// Splits an evaluated geometry into the frozen part and its pieces, each piece brought back to its own space
		private static void Split(Geometry g, PieceTracking tracking, BakedGraph into)
		{
			if (g.PieceConflict)
			{
				into.Problems.Add("A moving piece is used twice with different transforms (mirrored or copied after it moves)");
			}
			Geometry frozen = new Geometry { Points = g.Points, Curves = g.Curves, Instances = g.Instances, ObjectNames = g.ObjectNames, ObjectSources = g.ObjectSources, LodSets = g.LodSets, PartNames = g.PartNames };
			frozen.Colliders.AddRange(g.Colliders.Where(c => c.Piece == 0));
			frozen.Lights.AddRange(g.Lights);
			frozen.Anchors.AddRange(g.Anchors.Where(a => a.Piece == 0));
			MeshData m = g.Mesh;
			int[] tags = m?.FaceAttrs.Get(Geometry.PieceAttribute)?.Ints() ?? new int[m?.FaceCount ?? 0];
			frozen.Mesh = m?.KeepFaces(tags.Select(t => t == 0).ToArray());
			frozen.Mesh?.FaceAttrs.Remove(Geometry.PieceAttribute);
			into.Static = frozen;
			HashSet<int> known = new HashSet<int>();
			foreach (KeyValuePair<int, Matrix4x4> kv in g.Pieces ?? new Dictionary<int, Matrix4x4>())
			{
				known.Add(kv.Key);
				bool[] keep = tags.Select(t => t == kv.Key).ToArray();
				Matrix4x4 back = kv.Value.inverse;
				Geometry piece = new Geometry { ObjectNames = g.ObjectNames, ObjectSources = g.ObjectSources, LodSets = g.LodSets, PartNames = g.PartNames };
				foreach (IColliderData c in g.Colliders)
				{
					if (c.Piece == kv.Key)
					{
						piece.Colliders.Add(c.Transformed(back));
					}
				}
				foreach (AnchorData a in g.Anchors)
				{
					if (a.Piece == kv.Key)
					{
						piece.Anchors.Add(a.Transformed(back));
					}
				}
				if (keep.Contains(true))
				{
					piece.Mesh = m.KeepFaces(keep);
					piece.Mesh.FaceAttrs.Remove(Geometry.PieceAttribute);
					piece.Mesh.Transform(back);
				}

				if (piece.Mesh == null && piece.Colliders.Count == 0 && piece.Anchors.Count == 0)
				{
					continue;
				}
				into.Pieces.Add(new BakedPiece
				{
					Id = kv.Key, Name = tracking.Names.TryGetValue(kv.Key, out string name) ? name : kv.Key.ToString(), Geometry = piece, Matrix = kv.Value,
				});
			}

			if (tags.Any(t => t != 0 && !known.Contains(t)))
			{
				into.Problems.Add("Some faces belong to a moving piece whose transform was lost on the way out");
			}
			into.Pieces.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
		}

		/// Proves the split: evaluated again with every Live input changed, the frozen part must come out the same and
		/// each piece the same in its own space (only its transform moved); and posing must place the pieces exactly
		/// where a full evaluation does, for both sets of values
		private static void Check(GeometryGraph graph, IDictionary<string, object> parameters, Matrix4x4 localToWorld, BakedGraph baked)
		{
			Dictionary<string, object> moved = new Dictionary<string, object>(parameters);
			foreach (string name in baked.LiveInputs)
			{
				GraphParameter p = graph.Input(name);
				if (p == null)
				{
					// The clock: a different time
					if (name == SceneTimeNode.Key)
					{
						moved[name] = (parameters.TryGetValue(name, out object t) ? SceneTimeNode.Seconds(t) : 0) + 1.37;
					}
					continue;
				}

				moved[name] = Nudged(p, parameters.TryGetValue(name, out object v) && v != null ? v : p.defaultValue.Value);
			}

			PieceTracking tracking = new PieceTracking();
			BakedGraph other = new BakedGraph();
			GraphResult result = Run(graph, moved, localToWorld, tracking, baked.LiveInputs);
			Split(result.Geometry, tracking, other);
			if (!Same(baked.Static, other.Static))
			{
				baked.Problems.Add("A Live input changes the frozen geometry, not just transforms (it reshapes or recolours something)");
			}
			foreach (BakedPiece piece in baked.Pieces)
			{
				BakedPiece twin = other.Pieces.Find(q => q.Id == piece.Id);
				if (twin == null || !Same(piece.Geometry, twin.Geometry))
				{
					baked.Problems.Add($"{piece.Name} changes shape when a Live input changes");
				}
			}

			foreach ((IDictionary<string, object> values, BakedGraph expected) in new[] { (parameters, baked), ((IDictionary<string, object>)moved, other) })
			{
				Dictionary<int, Matrix4x4> pose = Pose(graph, values, localToWorld, baked.Problems, baked.LiveInputs);
				Dictionary<int, Matrix4x4> replayed = baked.Plan?.Run(values);
				foreach (BakedPiece piece in expected.Pieces)
				{
					if (!pose.TryGetValue(piece.Id, out Matrix4x4 at) || !Near(at, piece.Matrix))
					{
						baked.Problems.Add($"Posing misplaces {piece.Name}");
					}
					if (replayed != null && (!replayed.TryGetValue(piece.Id, out Matrix4x4 flat) || !Near(flat, piece.Matrix)))
					{
						baked.Problems.Add($"The flattened pose misplaces {piece.Name}");
					}
				}
			}
		}

		/// A different value for a Live input, within its range
		private static object Nudged(GraphParameter p, object v)
		{
			switch (v)
			{
				case float f:
					if (!p.hasRange)
					{
						return f + 0.37f;
					}
					float span = p.max - p.min;
					return f - p.min < span / 2 ? f + 0.37f * span : f - 0.37f * span;
				case int i: return i + 1;
				case bool b: return !b;
				case Vector3 x: return x + new Vector3(0.37f, 0.21f, 0.13f);
				case Color c: return new Color(1 - c.r, 1 - c.g, 1 - c.b, c.a);
				default: return v;
			}
		}

		private static bool Same(Geometry a, Geometry b)
		{
			if (a.Colliders.Count != b.Colliders.Count || a.Lights.Count != b.Lights.Count)
			{
				return false;
			}
			if ((a.Points?.Count ?? 0) != (b.Points?.Count ?? 0) || (a.Instances?.Count ?? 0) != (b.Instances?.Count ?? 0))
			{
				return false;
			}
			MeshData ma = a.Mesh;
			MeshData mb = b.Mesh;
			if ((ma?.FaceCount ?? 0) != (mb?.FaceCount ?? 0))
			{
				return false;
			}
			if (ma == null || mb == null)
			{
				return true;
			}
			if (ma.PointCount != mb.PointCount)
			{
				return false;
			}
			for (int i = 0; i < ma.PointCount; i++)
			{
				if ((ma.Positions[i] - mb.Positions[i]).sqrMagnitude > 1e-6f)
				{
					return false;
				}
			}
			Color[] ca = ma.FaceAttrs.Get("color")?.Colors();
			Color[] cb = mb.FaceAttrs.Get("color")?.Colors();
			if ((ca == null) != (cb == null))
			{
				return false;
			}
			if (ca != null && !ca.SequenceEqual(cb))
			{
				return false;
			}
			int[] ia = ma.FaceAttrs.Get("material")?.Ints();
			int[] ib = mb.FaceAttrs.Get("material")?.Ints();
			return (ia == null) == (ib == null) && (ia == null || ia.SequenceEqual(ib));
		}

		private static bool Near(Matrix4x4 a, Matrix4x4 b)
		{
			for (int i = 0; i < 16; i++)
			{
				if (Mathf.Abs(a[i] - b[i]) > 1e-4f)
				{
					return false;
				}
			}
			return true;
		}
	}
}
