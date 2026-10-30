using System;
using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	/// Shows a graph in a scene: builds its meshes, instances and colliders as children, and rebuilds when the
	/// graph or the parameters change. The parameters mirror the graph's group inputs (the inspector edits them).
	/// A graph with Live inputs is baked: what they don't reach is frozen, what they move becomes pieces, and
	/// changing a Live input only sets the pieces' transforms (Refresh, SetLive). A bake saved with the object (into
	/// its prefab or scene by GeometryBaking, meshes in a .Baked folder beside it) is shown as it is, with no
	/// evaluation at all; in the editor, a saved bake the graph or parameters have moved on from is hidden and the
	/// live result shown until it's baked again (or the build bakes it).
	/// A graph with a Scene Time node keeps the clock Live: in play (and in the editor with Animate In Editor) each
	/// frame sets only the pieces' transforms for the time (SceneClock), so a graph animates itself without game code.
	[ExecuteAlways]
	public class GeometryGraphRenderer : MonoBehaviour
	{
		[Tooltip("The Geometry Nodes graph this object shows. Its inputs appear below as parameters.")]
		public GeometryGraph graph;
		[Tooltip("This object's values for the graph's inputs (edited below)")]
		public List<PortValue> parameters = new();
		[Tooltip("Materials by slot: a face's Set Material index picks one (the last repeats). An empty slot uses the plain vertex-colour material.")]
		public List<Material> materials = new();
		[Tooltip("Build the graph's colliders (Box Collider, Mesh Collider... nodes) as collider components")]
		public bool colliders = true;
		[Tooltip("Live inputs baked in as constants on this renderer: what they'd move is merged with the rest")]
		public List<string> constants = new();
		[Tooltip("Merge every instance into the main meshes: one object, one draw per material, but slower to rebuild and no culling per copy. Off: copies stay separate (an object each, or GPU instancing).")]
		public bool realiseInstances = true;
		[Tooltip("With Realise Instances off: draw copies of a mesh by GPU instancing (the mesh once, a transform per copy, drawn in batches) instead of a GameObject each. Prefab instances stay objects.")]
		public bool gpuInstancing;
		[Tooltip("With GPU Instancing: a placement of this many copies or fewer (three barns, a hero tree) is built as objects instead, named and selectable (\"Barn 1\"); more stay instanced under one holder (\"Pine (1,240 copies)\")")]
		public int copiesAsObjects = GeometryOutput.DefaultObjectCopies;
		[Tooltip("A mesh collider on every named object built (buildings, landmarks, each place's surfaces, copies built as objects), so the result can be walked")]
		public bool objectColliders;
		[Tooltip("Draw the point cloud and curves of the result as gizmos")] public bool drawGizmos = true;
		[Tooltip("For graphs too big to rebuild live (a whole landscape): when the graph changes, keep showing the saved bake, marked out of date, until it's baked again, rather than evaluating it on the spot")]
		public bool keepBakeWhenStale;
		[Tooltip("For graphs with a Scene Time node: run the clock in the editor too, so the Scene view shows it moving (play mode always runs it)")]
		public bool animateInEditor;

		/// The clock Scene Time reads in play: the game's shared world time where it sets one (so every player sees the
		/// tram in the same place), else Unity's time
		public static Func<double> SceneClock;
		/// The time this renderer last posed its graph for (seconds)
		[NonSerialized] public double SceneTime;
		/// Whether the graph (or a graph inside it) reads Scene Time
		public bool UsesSceneTime => _usesTime;
		/// Whether the clock is running here: a graph with Scene Time, in play or with Animate In Editor
		public bool Animating => _usesTime && graph != null && (Application.isPlaying || animateInEditor);
		private bool _usesTime;

		[NonSerialized] public GeometryOutput Output;
		[NonSerialized] public string Status = "";
		/// The bake behind what's shown, for a graph with Live inputs (null otherwise)
		[NonSerialized] public BakedGraph Baked;
		private readonly Dictionary<int, Transform> _pieces = new();
		private string _bakedWith;
		private string _bakeStatus = "";
		private readonly List<GameObject> _built = new();
		/// The graph and the graphs inside it, whose changes rebuild this (a group's body edited in the window)
		private readonly HashSet<GeometryGraph> _subscribed = new();
		/// Evaluate here and now, never on a worker: for graphs that read the moving world where they stand (a planet's
		/// ground, Terrain/Planet Cells). A worker's job keeps the transform it started with while the world moves on (a
		/// planet flies along its orbit), and its trees grew 200 m from where it stood (2026-10-06)
		[Tooltip("Evaluate at once, never on a worker: for graphs that read the moving world where they stand (a planet's ground)")]
		public bool evaluateAtOnce;

		/// The evaluation running on a worker (RebuildInBackground), null when none is
		[NonSerialized] private GraphJob _job;
		/// Node outputs kept between evaluations in the editor, so a slider re-runs only what it reaches
		[NonSerialized] public readonly GraphCache Cache = new();
		/// The evaluation in flight on a worker, for the progress bar (null when none)
		public GraphJob Job => _job;
		/// What the graph's nodes with their debug view on made in the evaluation shown, by node id (null when none):
		/// the editor's scene view draws it (DebugViewDrawer); nothing is built or saved from it
		[NonSerialized] public Dictionary<int, NodeCapture> DebugCaptures;
		/// The same for ticked nodes inside groups and bodies, one per use or run (null when none)
		[NonSerialized] public List<NodeCapture> NestedDebugCaptures;
		/// That evaluation's geometry, for debug views of fields nothing used on a geometry
		[NonSerialized] public Geometry DebugGeometry;
		/// The renderers with debug views to draw
		public static readonly HashSet<GeometryGraphRenderer> Debugged = new();

		[Serializable]
		public class SavedPiece
		{
			public int id;
			public Transform transform;
		}

		/// The saved bake: its root, its moving pieces, the inputs it keeps Live, and what it was baked from
		[HideInInspector] public Transform savedBake;
		[HideInInspector] public List<SavedPiece> savedPieces = new();
		[HideInInspector] public List<string> savedLive = new();
		[HideInInspector] public string savedFrom = "";
		/// The saved bake's GPU-instanced copies (their meshes saved beside the bake's)
		[HideInInspector] public List<InstancedBatch> savedInstances = new();
		/// Set by the editor: whether a saved bake no longer matches the graph and parameters
		public static Func<GeometryGraphRenderer, bool> IsStale;
		[NonSerialized] private PosePlan _savedPlan;
		/// What DrawInstances draws: the live build's batches or the saved bake's
		[NonSerialized] private List<InstancedBatch> _drawBatches;
		/// The live build's batches (GeometryBaking saves them)
		[NonSerialized] public List<InstancedBatch> LiveBatches;
		/// The batches being drawn (the live build's or the saved bake's), for InstancedCopies to find its own
		public List<InstancedBatch> DrawnBatches => _drawBatches;
		private readonly Dictionary<Material, Material> _instancedMaterials = new();
		/// Each batch's matrices in world space, kept until the renderer moves or the batches change: one shared list
		/// refilled per batch drew every batch at the last one's places, since the draws read it later
		private readonly Dictionary<InstancedBatch, Matrix4x4[]> _world = new();
		/// For batches with levels of detail: per batch, its copies grouped by cell and a list per level they're sorted
		/// into each frame (made once, sized for every copy, so drawing allocates nothing)
		private readonly Dictionary<InstancedBatch, LevelState> _levels = new();
		private readonly int[] _levelCounts = new int[3];
		private Matrix4x4 _worldFrom;
		private List<InstancedBatch> _worldOf;
		private const int Batch = 1023;
		public bool HasSavedBake => savedBake != null;

		/// A saved bake to show as it is (in play and builds, always; in the editor, while it's up to date)
		public bool SavedIsCurrent() => HasSavedBake && (Application.isPlaying || keepBakeWhenStale || IsStale == null || !IsStale(this));

		private void OnEnable()
		{
			UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering -= BeginCamera;
			UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering += BeginCamera;
			Subscribe();
			if (SavedIsCurrent())
			{
				ShowSaved();
				return;
			}

			if (Output == null)
			{
				Rebuild();
			}
		}

		/// Shows the saved bake (no evaluation) and poses its moving pieces for the current Live values
		private void ShowSaved()
		{
			Clear();
			SetSavedVisible(true);
			_drawBatches = savedInstances;
			_savedPlan = null;
			Status = (IsStale != null && IsStale(this) ? "The saved bake is out of date: Bake to update it (kept on show: Keep Bake When Stale)\n" : "")
				+ $"Saved bake: {savedPieces.Count} moving pieces" + (savedLive.Count > 0 ? " for " + string.Join(", ", savedLive) : "");
			if (savedPieces.Count > 0)
			{
				PoseSaved();
			}
		}

		/// Hides or shows the saved bake's meshes (not saved with the object: a stale bake hides while the live
		/// result shows)
		private void SetSavedVisible(bool visible)
		{
			if (!savedBake)
			{
				return;
			}

			foreach (var r in savedBake.GetComponentsInChildren<Renderer>(true))
			{
				r.forceRenderingOff = !visible;
			}
		}

		private void PoseSaved()
		{
			var values = ParameterValues();
			_savedPlan ??= GraphBaker.Flatten(graph, values, transform.localToWorldMatrix, savedLive);
			var poses = _savedPlan.Invalid == null ? _savedPlan.Run(values) : GraphBaker.Pose(graph, values, transform.localToWorldMatrix, null, savedLive);
			foreach (var piece in savedPieces)
			{
				if (piece.transform && poses.TryGetValue(piece.id, out var m))
				{
					Place(piece.transform, m);
				}
			}
		}

		private void OnDisable()
		{
			UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering -= BeginCamera;
			CancelJob();
			SetDebugCaptures(null, null, null);
			foreach (var g in _subscribed)
			{
				if (g)
				{
					g.Changed -= RebuildInBackground;
				}
			}

			_subscribed.Clear();
		}

		/// Listens to the graph and every graph inside it (and notes whether any reads Scene Time)
		private void Subscribe()
		{
			var now = graph != null ? GeometryGraph.Nested(graph, ParameterObjects()) : new HashSet<GeometryGraph>();
			_usesTime = graph != null && GeometryGraph.UsesSceneTime(graph, ParameterObjects());
			foreach (var g in _subscribed)
			{
				if (!now.Contains(g) && g)
				{
					g.Changed -= RebuildInBackground;
				}
			}

			foreach (var g in now)
			{
				if (!_subscribed.Contains(g) && g)
				{
					g.Changed += RebuildInBackground;
				}
			}

			_subscribed.Clear();
			_subscribed.UnionWith(now);
		}

		private IEnumerable<object> ParameterObjects()
		{
			foreach (var p in parameters)
			{
				if (p.obj)
				{
					yield return p.obj;
				}
			}
		}

		private void Update()
		{
			if (!Animating)
			{
				return;
			}

			SetSceneTime(Clock());
#if UNITY_EDITOR
			// The editor updates only when something changes: keep it going while the clock runs
			if (!Application.isPlaying)
			{
				UnityEditor.EditorApplication.QueuePlayerLoopUpdate();
			}
#endif
		}

		/// The time now: in play SceneClock (else Unity's), in the editor the editor's own clock
		public static double Clock()
		{
#if UNITY_EDITOR
			if (!Application.isPlaying)
			{
				return UnityEditor.EditorApplication.timeSinceStartup;
			}
#endif
			return SceneClock != null ? SceneClock() : Time.timeAsDouble;
		}

		/// Poses the pieces Scene Time moves for a time: their transforms only, never an evaluation (a bake that isn't
		/// ready yet, or is out of date, waits for its rebuild)
		public void SetSceneTime(double seconds)
		{
			SceneTime = seconds;
			if (!_usesTime || graph == null)
			{
				return;
			}

			if (SavedIsCurrent())
			{
				if (savedPieces.Count > 0)
				{
					PoseSaved();
				}
			}
			else if (Baked != null && _bakedWith == BakeKey())
			{
				Pose(false);
			}
		}

		private void OnValidate()
		{
			if (!isActiveAndEnabled)
			{
				return;
			}

			Subscribe();
#if UNITY_EDITOR
			UnityEditor.EditorApplication.delayCall += () => { if (this)
				{
					Refresh(true);
				}
			};
#else
			Refresh();
#endif
		}

		/// The parameters as the evaluator wants them: name to value
		public Dictionary<string, object> ParameterValues()
		{
			var d = new Dictionary<string, object>();
			if (graph == null)
			{
				return d;
			}

			foreach (var p in graph.inputs)
			{
				var mine = parameters.Find(v => v.port == p.name);
				d[p.name] = mine != null && mine.kind == p.kind ? mine.Value : p.defaultValue.Value;
			}

			if (_usesTime)
			{
				d[SceneTimeNode.Key] = SceneTime;
			}

			return d;
		}

		/// Adds an entry for every graph input that has none, and drops entries for inputs that went away
		public void SyncParameters()
		{
			if (graph == null)
			{
				return;
			}

			parameters.RemoveAll(v => graph.Input(v.port) == null);
			foreach (var p in graph.inputs)
			{
				var mine = parameters.Find(v => v.port == p.name);
				if (mine == null || mine.kind != p.kind)
				{
					parameters.RemoveAll(v => v.port == p.name);
					var copy = p.defaultValue.Clone();
					copy.port = p.name;
					copy.kind = p.kind;
					parameters.Add(copy);
				}
			}
		}

		public void SetParameter(string name, object value)
		{
			var p = parameters.Find(v => v.port == name);
			if (p == null)
			{
				var input = graph != null ? graph.Input(name) : null;
				if (input == null)
				{
					return;
				}

				p = new PortValue { port = name, kind = input.kind };
				parameters.Add(p);
			}

			p.Value = value;
		}

		/// Sets an input and shows it: a Live input only moves the baked pieces
		public void SetLive(string name, object value)
		{
			SetParameter(name, value);
			Refresh();
		}

		/// Shows the current parameters: only poses the pieces when nothing but Live inputs changed since the bake.
		/// background evaluates a rebuild on a worker (RebuildInBackground) instead of here and now.
		public void Refresh(bool background = false)
		{
			if (SavedIsCurrent())
			{
				if (graph != null && savedPieces.Count > 0)
				{
					PoseSaved();
				}

				return;
			}

			if (Baked != null && _bakedWith == BakeKey())
			{
				Pose();
			}
			else if (background)
			{
				RebuildInBackground();
			}
			else
			{
				Rebuild();
			}
		}

		/// The cache an evaluation uses: in the editor, not in play (where it would only hold memory)
		private GraphCache UsedCache => Application.isPlaying ? null : Cache;

		/// Stops the evaluation in flight, if any (its result is never shown)
		public void CancelJob()
		{
			_job?.Cancel();
			_job = null;
		}

		/// Rebuilds with the graph evaluated on a worker thread, so a big graph doesn't stop the editor or the game: what's
		/// shown stays until the new result is ready, a newer request cancels this one, and the meshes are made on the
		/// main thread when it finishes. Graphs this can't do (with Live inputs, which bake; a saved bake on show) are
		/// rebuilt at once as Rebuild does.
		public void RebuildInBackground()
		{
			if (!this)
			{
				return;
			}

			Subscribe();
			if (graph == null || evaluateAtOnce || keepBakeWhenStale && HasSavedBake && !Application.isPlaying || SavedIsCurrent() || LiveInputs().Length > 0)
			{
				Rebuild();
				return;
			}

			CancelJob();
			// Placed where it stands, so graphs that raycast the scene find the ground under it
			Physics.SyncTransforms();
			try
			{
				_job = GraphJob.Start(graph, ParameterValues(), transform.localToWorldMatrix, UsedCache, realiseInstances, Finished);
			}
			catch (Exception e)
			{
				Status = "Failed: " + e.Message;
				Debug.LogException(e, this);
			}
		}

		private void Finished(GraphJob job)
		{
			if (!this || _job != job)
			{
				return;
			}

			_job = null;
			if (job.Failure != null || job.Result == null)
			{
				// Something outside any node went wrong on the worker: do it here instead
				if (job.Failure != null)
				{
					Debug.LogWarning($"Geometry Nodes: evaluating {graph.name} on a worker failed ({job.Failure.Message}); evaluating it here", this);
				}

				Rebuild();
				return;
			}

			Clear();
			Output = null;
			SetSavedVisible(false);
			try
			{
				Show(job.Result);
			}
			catch (Exception e)
			{
				Status = "Failed: " + e.Message;
				Debug.LogException(e, this);
			}
		}

		/// The graph's Live inputs this renderer keeps Live (the rest of them it bakes as constants)
		/// (The clock, SceneTimeNode.Key, among them when the graph reads Scene Time)
		public string[] LiveInputs()
		{
			if (graph == null)
			{
				return new string[0];
			}

			var live = new List<string>(GraphBaker.LiveInputs(graph));
			if (_usesTime && !live.Contains(SceneTimeNode.Key))
			{
				live.Add(SceneTimeNode.Key);
			}

			live.RemoveAll(n => constants.Contains(n));
			return live.ToArray();
		}

		/// The values a bake depends on: every input but the Live ones
		public string BakeKey()
		{
			var key = new System.Text.StringBuilder();
			if (graph == null)
			{
				return "";
			}

			foreach (var kv in ParameterValues())
			{
				var p = graph.Input(kv.Key);
				if (p == null || p.live && !constants.Contains(p.name))
				{
					continue;
				}

				key.Append(kv.Key).Append('=').Append(kv.Value is UnityEngine.Object o ? o.GetInstanceID().ToString() : kv.Value?.ToString()).Append(';');
			}

			return key.ToString();
		}

		/// Sets each piece's transform for the current Live values (status: say so in Status, not every frame)
		private void Pose(bool status = true)
		{
			var problems = new List<string>();
			var watch = System.Diagnostics.Stopwatch.StartNew();
			var poses = Baked.Plan != null ? Baked.Plan.Run(ParameterValues()) : GraphBaker.Pose(graph, ParameterValues(), transform.localToWorldMatrix, problems, Baked.LiveInputs);
			foreach (var kv in _pieces)
			{
				if (kv.Value && poses.TryGetValue(kv.Key, out var m))
				{
					Place(kv.Value, m);
				}
			}

			if (status || problems.Count > 0)
			{
				Status = _bakeStatus + $"\nPosed in {watch.Elapsed.TotalMilliseconds:0.0} ms" + (problems.Count > 0 ? "\n" + string.Join("\n", problems) : "");
			}
		}

		/// A piece's transform from its matrix (false when the matrix has a shear a Transform can't hold)
		public static bool Place(Transform t, Matrix4x4 m)
		{
			t.localPosition = m.GetColumn(3);
			t.localRotation = m.rotation;
			var scale = m.lossyScale;
			if (m.determinant < 0)
			{
				scale.x = -scale.x;
			}

			t.localScale = scale;
			var back = Matrix4x4.TRS(t.localPosition, t.localRotation, t.localScale);
			for (var i = 0; i < 16; i++)
			{
				if (Mathf.Abs(back[i] - m[i]) > 1e-3f)
				{
					return false;
				}
			}

			return true;
		}

		public void Clear()
		{
			foreach (var go in _built)
			{
				if (!go)
				{
					continue;
				}

				if (Application.isPlaying)
				{
					Destroy(go);
				}
				else
				{
					DestroyImmediate(go);
				}
			}

			_built.Clear();
			_pieces.Clear();
			SetDebugCaptures(null, null, null);
			Baked = null;
			LiveBatches = null;
			_drawBatches = null;
			// Children left by an earlier session (the list isn't serialised)
			for (var i = transform.childCount - 1; i >= 0; i--)
			{
				var child = transform.GetChild(i).gameObject;
				if (!child.name.StartsWith("GN "))
				{
					continue;
				}

				if (Application.isPlaying)
				{
					Destroy(child);
				}
				else
				{
					DestroyImmediate(child);
				}
			}
		}

		public void Rebuild()
		{
			if (!this)
			{
				return;
			}

			CancelJob();
			Subscribe();
			if (keepBakeWhenStale && HasSavedBake && !Application.isPlaying)
			{
				ShowSaved();
				return;
			}

			Clear();
			Output = null;
			if (graph == null)
			{
				Status = "No graph";
				return;
			}

			if (SavedIsCurrent())
			{
				ShowSaved();
				return;
			}

			SetSavedVisible(false);
			try
			{
				// Placed where it stands, so graphs that raycast the scene find the ground under it
				Physics.SyncTransforms();
				if (LiveInputs().Length > 0)
				{
					RebuildBaked();
					return;
				}

				Show(graph.Evaluate(ParameterValues(), transform.localToWorldMatrix, UsedCache));
			}
			catch (Exception e)
			{
				Status = "Failed: " + e.Message;
				Debug.LogException(e, this);
			}
		}

		/// Builds an evaluation's result as children: meshes, instances, colliders (on the main thread)
		private void Show(GraphResult result)
		{
			// Turning the result into Unity meshes (realising instances too) can cost more than evaluating: timed apart
			var building = System.Diagnostics.Stopwatch.StartNew();
			SetDebugCaptures(result.Captures, result.NestedCaptures, result.Geometry);
			Output = GeometryOutput.From(result, realiseInstances);
			Output.ObjectCopies = copiesAsObjects;
			var holder = new GameObject("GN " + graph.name);
			holder.transform.SetParent(transform, false);
			holder.layer = gameObject.layer;
			holder.hideFlags = HideFlags.DontSave;
			_built.Add(holder);
			Output.ObjectColliders = objectColliders;
			Output.Build(holder.transform, materials, colliders, gameObject.layer, !gpuInstancing);
			_drawBatches = LiveBatches = gpuInstancing ? Output.InstancedBatches() : null;
			Status = (HasSavedBake ? "The saved bake is out of date: Bake to update it (showing the live result)\n" : "") + $"{Output.Vertices} vertices, {Output.Triangles} triangles, {Output.Instances.Count} instances; evaluated in {Output.Milliseconds:0} ms"
				+ (result.NodesReused > 0 ? $" ({result.NodesReused} nodes kept from the last)" : "") + $", built in {building.Elapsed.TotalMilliseconds:0} ms"
				+ (Output.Errors.Count > 0 ? "\n" + string.Join("\n", Output.Errors) : "");
		}

		/// Bakes the graph and builds the frozen part and the moving pieces (each its own child, placed by its
		/// transform). In the editor the bake proves itself (GraphBaker's check); in play it trusts the editor's.
		private void RebuildBaked()
		{
			var values = ParameterValues();
			var building = System.Diagnostics.Stopwatch.StartNew();
			Baked = GraphBaker.Bake(graph, values, transform.localToWorldMatrix, check: !Application.isPlaying, live: LiveInputs());
			_bakedWith = BakeKey();
			Output = GeometryOutput.From(new GraphResult { Geometry = Baked.Static }, realiseInstances);
			foreach (var e in Baked.Errors)
			{
				Output.Errors.Add(e.ToString());
			}

			var holder = new GameObject("GN " + graph.name);
			holder.transform.SetParent(transform, false);
			holder.layer = gameObject.layer;
			holder.hideFlags = HideFlags.DontSave;
			_built.Add(holder);
			var bakeMs = Baked.Milliseconds;
			var moving = BuildBake(holder.transform, Baked, Output, _pieces);
			var builtMs = building.Elapsed.TotalMilliseconds - bakeMs;
			_bakeStatus = (HasSavedBake ? "The saved bake is out of date: Bake to update it (showing the live result)\n" : "")
				+ $"Baked in {bakeMs:0} ms, built in {builtMs:0} ms: {Output.Triangles} frozen triangles; {Baked.Pieces.Count} moving pieces ({moving} triangles) "
				+ $"for {string.Join(", ", Baked.LiveInputs)}"
				+ (Baked.Problems.Count > 0 ? "\nNot a clean bake: " + string.Join("\n", Baked.Problems) : "")
				+ (Output.Errors.Count > 0 ? "\n" + string.Join("\n", Output.Errors) : "");
			Status = _bakeStatus;
		}

		/// Builds a bake under holder: the frozen part (output, from Baked.Static), then each moving piece as its own
		/// child placed by its transform. Returns the pieces' triangles; pieces maps their ids to their objects.
		public int BuildBake(Transform holder, BakedGraph baked, GeometryOutput output, Dictionary<int, Transform> pieces)
		{
			output.ObjectCopies = copiesAsObjects;
			output.ObjectColliders = objectColliders;
			output.Build(holder, materials, colliders, gameObject.layer, !gpuInstancing);
			_drawBatches = LiveBatches = gpuInstancing ? output.InstancedBatches() : null;
			var moving = 0;
			var sheared = new List<string>();
			foreach (var piece in baked.Pieces)
			{
				// Named by its last two steps (the group and the node), e.g. "Iris blades Iteration 3/Blade swing"
				// (a piece in the outermost graph is just its node: "Tram car")
				var steps = piece.Name.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
				var go = new GameObject(steps.Length > 1 ? steps[steps.Length - 2] + "/" + steps[steps.Length - 1] : steps.Length == 1 ? steps[0] : piece.Name);
				go.transform.SetParent(holder, false);
				go.layer = gameObject.layer;
				var pieceOutput = GeometryOutput.From(new GraphResult { Geometry = piece.Geometry }, realiseInstances);
				pieceOutput.Build(go.transform, materials, colliders, gameObject.layer);
				if (!Place(go.transform, piece.Matrix))
				{
					sheared.Add(piece.Name);
				}

				pieces[piece.Id] = go.transform;
				moving += pieceOutput.Triangles;
			}

			if (sheared.Count > 0)
			{
				baked.Problems.Add("Sheared (a Transform can't hold it): " + string.Join(", ", sheared));
			}

			return moving;
		}

		/// Draws the GPU-instanced copies for a camera about to render (every camera, the editor's views too): each batch
		/// moved into the world, in runs of up to 1,023 copies
		private void BeginCamera(UnityEngine.Rendering.ScriptableRenderContext context, Camera cam)
		{
			DrawInstances(cam);
		}

		private void DrawInstances(Camera cam)
		{
			var batches = _drawBatches;
			if (batches == null || batches.Count == 0 || !this || !isActiveAndEnabled)
			{
				return;
			}

			if ((cam.cullingMask & (1 << gameObject.layer)) == 0)
			{
				return;
			}

			// Cameras of other scenes (prefab previews, a render's own scene) see only their own
			if (cam.scene.IsValid() && cam.scene != gameObject.scene)
			{
				return;
			}

			var toWorld = transform.localToWorldMatrix;
			if (_worldOf != batches || _worldFrom != toWorld)
			{
				_world.Clear();
				_levels.Clear();
				_worldOf = batches;
				_worldFrom = toWorld;
			}

			foreach (var batch in batches)
			{
				if (batch.matrices.Count == 0)
				{
					continue;
				}

				if (batch.lod.Has)
				{
					DrawLevels(cam, batch, toWorld);
					continue;
				}

				if (!batch.mesh)
				{
					continue;
				}

				var rp = new RenderParams(InstancedMaterial(batch.material))
				{
					worldBounds = GeometryOutput.TransformBounds(toWorld, batch.bounds),
					camera = cam,
					layer = gameObject.layer,
					shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On,
					receiveShadows = true,
				};
				if (!_world.TryGetValue(batch, out var world) || world.Length != batch.matrices.Count)
				{
					world = new Matrix4x4[batch.matrices.Count];
					for (var i = 0; i < world.Length; i++)
					{
						world[i] = toWorld * batch.matrices[i];
					}

					_world[batch] = world;
				}

				for (var start = 0; start < world.Length; start += Batch)
				{
					Graphics.RenderMeshInstanced(rp, batch.mesh, 0, world, Mathf.Min(Batch, world.Length - start), start);
				}
			}
		}

		/// Draws a batch with levels of detail: each copy at the level for its distance from the camera (none past the
		/// cull distance), Near alone casting shadows
		private void DrawLevels(Camera cam, InstancedBatch batch, Matrix4x4 toWorld)
		{
			var world = World(batch, toWorld);
			if (!_levels.TryGetValue(batch, out var state) || state.Source != world)
			{
				// Grouped into cells once (the world list reordered in place: only this draws from it); each frame only sorts them
				state = new LevelState { Source = world, Cells = LevelCells(world, LevelCellSize), Lists = new Matrix4x4[3][] };
				for (var level = 0; level < 3; level++)
				{
					state.Lists[level] = batch.Level(level) ? new Matrix4x4[world.Length] : Array.Empty<Matrix4x4>();
				}

				_levels[batch] = state;
			}

			SortLevels(world, state.Cells, cam.transform.position, batch.lod, QualitySettings.lodBias, state.Lists, _levelCounts);
			for (var level = 0; level < 3; level++)
			{
				var mesh = batch.Level(level);
				var count = _levelCounts[level];
				if (!mesh || count == 0)
				{
					continue;
				}

				var rp = new RenderParams(InstancedMaterial(batch.material))
				{
					worldBounds = GeometryOutput.TransformBounds(toWorld, batch.bounds),
					camera = cam,
					layer = gameObject.layer,
					shadowCastingMode = level == 0 ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off,
					receiveShadows = true,
				};
				for (var start = 0; start < count; start += Batch)
				{
					Graphics.RenderMeshInstanced(rp, mesh, 0, state.Lists[level], Mathf.Min(Batch, count - start), start);
				}
			}
		}

		/// A batch's matrices in world space (kept until the renderer moves or the batches change)
		private Matrix4x4[] World(InstancedBatch batch, Matrix4x4 toWorld)
		{
			if (_world.TryGetValue(batch, out var world) && world.Length == batch.matrices.Count)
			{
				return world;
			}

			world = new Matrix4x4[batch.matrices.Count];
			for (var i = 0; i < world.Length; i++)
			{
				world[i] = toWorld * batch.matrices[i];
			}

			_world[batch] = world;
			return world;
		}

		/// A batch with levels: its copies grouped by cell, the cells, and the per-level lists drawn from
		private sealed class LevelState
		{
			public Matrix4x4[] Source;
			public LevelCell[] Cells;
			public Matrix4x4[][] Lists;
		}

		/// A run of copies standing in one cell: the sphere round them and where they are in the grouped list
		public struct LevelCell
		{
			public Vector3 Centre;
			public float Radius;
			public int Start;
			public int Count;
		}

		/// How big a cell of copies is (m): small against the levels' distances, so most cells sit wholly in one level
		public const float LevelCellSize = 24;

		/// Groups copies (world matrices, reordered in place) by the cell of a grid size across they stand in
		public static LevelCell[] LevelCells(Matrix4x4[] world, float size)
		{
			var byCell = new Dictionary<(int, int, int), List<int>>();
			var order = new List<List<int>>();
			for (var i = 0; i < world.Length; i++)
			{
				var key = (Mathf.FloorToInt(world[i].m03 / size), Mathf.FloorToInt(world[i].m13 / size), Mathf.FloorToInt(world[i].m23 / size));
				if (!byCell.TryGetValue(key, out var list))
				{
					byCell[key] = list = new List<int>();
					order.Add(list);
				}

				list.Add(i);
			}

			var source = (Matrix4x4[])world.Clone();
			var cells = new LevelCell[order.Count];
			var at = 0;
			for (var c = 0; c < cells.Length; c++)
			{
				var list = order[c];
				var min = Vector3.positiveInfinity;
				var max = Vector3.negativeInfinity;
				foreach (var i in list)
				{
					Vector3 p = source[i].GetColumn(3);
					min = Vector3.Min(min, p);
					max = Vector3.Max(max, p);
				}

				var centre = (min + max) * 0.5f;
				var radius = 0f;
				cells[c] = new LevelCell { Centre = centre, Start = at, Count = list.Count };
				foreach (var i in list)
				{
					radius = Mathf.Max(radius, Vector3.Distance(centre, source[i].GetColumn(3)));
					world[at++] = source[i];
				}

				cells[c].Radius = radius;
			}

			return cells;
		}

		/// Sorts copies (world matrices) into the level each is drawn at from a camera at eye: counts[level] of them go
		/// to the front of into[level] (a level whose list is empty takes none: that level has no mesh here); copies past
		/// the cull distance go nowhere. Distances scale with bias as LODGroups' do (QualitySettings.lodBias).
		/// With cells (LevelCells), a cell wholly within one level is copied in one go; only cells a boundary crosses
		/// are sorted copy by copy. No allocation.
		public static void SortLevels(Matrix4x4[] world, LevelCell[] cells, Vector3 eye, LodDistances lod, float bias, Matrix4x4[][] into, int[] counts)
		{
			static float Squared(float d, float bias) => d > 0 ? d * d * bias * bias : float.PositiveInfinity;
			var middle = Squared(lod.middle, bias);
			var far = Squared(lod.far, bias);
			var cull = Squared(lod.cull, bias);
			int LevelOf(float d) => d >= cull ? -1 : d >= far ? 2 : d >= middle ? 1 : 0;
			counts[0] = counts[1] = counts[2] = 0;
			if (cells == null)
			{
				SortRange(world, 0, world.Length, eye, middle, far, cull, into, counts);
				return;
			}

			foreach (var cell in cells)
			{
				var d = Vector3.Distance(eye, cell.Centre);
				var nearest = Mathf.Max(0, d - cell.Radius);
				var furthest = d + cell.Radius;
				var level = LevelOf(nearest * nearest);
				if (level != LevelOf(furthest * furthest))
				{
					SortRange(world, cell.Start, cell.Count, eye, middle, far, cull, into, counts);
					continue;
				}

				if (level < 0 || into[level].Length == 0)
				{
					continue;
				}

				Array.Copy(world, cell.Start, into[level], counts[level], cell.Count);
				counts[level] += cell.Count;
			}
		}

		/// SortLevels without cells: every copy one by one
		public static void SortLevels(Matrix4x4[] world, Vector3 eye, LodDistances lod, float bias, Matrix4x4[][] into, int[] counts) =>
			SortLevels(world, null, eye, lod, bias, into, counts);

		private static void SortRange(Matrix4x4[] world, int start, int count, Vector3 eye, float middle, float far, float cull, Matrix4x4[][] into, int[] counts)
		{
			var nearList = into[0];
			var middleList = into[1];
			var farList = into[2];
			bool hasNear = nearList.Length > 0, hasMiddle = middleList.Length > 0, hasFar = farList.Length > 0;
			int n0 = counts[0], n1 = counts[1], n2 = counts[2];
			for (var i = start; i < start + count; i++)
			{
				var dx = world[i].m03 - eye.x;
				var dy = world[i].m13 - eye.y;
				var dz = world[i].m23 - eye.z;
				var d = dx * dx + dy * dy + dz * dz;
				if (d >= cull)
				{
					continue;
				}

				if (d >= far)
				{
					if (hasFar)
					{
						farList[n2++] = world[i];
					}
				}
				else if (d >= middle)
				{
					if (hasMiddle)
					{
						middleList[n1++] = world[i];
					}
				}
				else if (hasNear)
				{
					nearList[n0++] = world[i];
				}
			}

			counts[0] = n0;
			counts[1] = n1;
			counts[2] = n2;
		}

		/// The material for a slot, with instancing switched on (a copy, if the material itself has it off)
		private Material InstancedMaterial(int slot)
		{
			var m = materials.Count == 0 ? null : materials[Mathf.Clamp(slot, 0, materials.Count - 1)];
			if (m == null)
			{
				m = GeometryOutput.DefaultMaterial;
			}

			if (m.enableInstancing)
			{
				return m;
			}

			if (!_instancedMaterials.TryGetValue(m, out var copy) || !copy)
			{
				_instancedMaterials[m] = copy = new Material(m) { name = m.name + " (instanced)", enableInstancing = true, hideFlags = HideFlags.DontSave };
			}

			return copy;
		}

		private void SetDebugCaptures(Dictionary<int, NodeCapture> captures, List<NodeCapture> nested, Geometry geometry)
		{
			if (DebugCaptures == null && NestedDebugCaptures == null && captures == null && nested == null)
			{
				return;
			}

			DebugCaptures = captures;
			NestedDebugCaptures = nested;
			var any = captures != null || nested != null;
			DebugGeometry = any ? geometry : null;
			if (any)
			{
				Debugged.Add(this);
			}
			else
			{
				Debugged.Remove(this);
			}
#if UNITY_EDITOR
			UnityEditor.SceneView.RepaintAll();
#endif
		}

		private void OnDrawGizmosSelected()
		{
			if (!drawGizmos || Output == null)
			{
				return;
			}

			Gizmos.matrix = transform.localToWorldMatrix;
			Gizmos.color = new Color(1, 0.6f, 0.1f);
			foreach (var p in Output.Points)
			{
				Gizmos.DrawSphere(p, 0.05f);
			}

			Gizmos.color = new Color(0.2f, 0.9f, 1f);
			foreach (var c in Output.Curves)
			{
				for (var i = 0; i + 1 < c.Length; i++)
				{
					Gizmos.DrawLine(c[i], c[i + 1]);
				}
			}

			Gizmos.color = new Color(0.4f, 1f, 0.4f, 0.6f);
			foreach (var collider in Output.Colliders)
			{
				collider.DrawGizmos(transform.localToWorldMatrix);
			}
		}
	}
}
