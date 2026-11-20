using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// The Model Review (Majeric, 2026-11-18: "an in-editor tool for reviewing models and making comments about it ... you
/// can directly modify the model in the tool with live updates ... a sample terrain that we can see how the model sits
/// on"): one Ada3D model (a document in Assets/Ada3D/Models) stood on the model bench's scene, built straight from its
/// file as a bake would build it, and built again whenever the file changes, so an agent's edit shows as it is saved.
/// Majeric clicks a spot on the model and writes a comment; each is kept in ModelReview/comments.json with its spot, the
/// view and a picture, for the agent to read, act on and answer (tools/model-review.py). Majeric verifies an answer
/// from the comments' list: picking one shows its model on the terrain and from the view it was made on, with its pin
/// marked, and ticking it closes it. A patch of sample ground can
/// take the bench's flat one's place, shaped by a few numbers, which live with the model's name in ModelReview/state.json
/// so the agent can set them too. Everything it stands in the scene is unsaved and goes when the window closes.
/// Tools > Ada3D > Model Review.
public class ModelReview : EditorWindow
{
	public const string Folder = "ModelReview";
	private const string StatePath = Folder + "/state.json", CommentsPath = Folder + "/comments.json", PicturesFolder = Folder + "/pictures";
	private const string SnapshotsFolder = Folder + "/snapshots";
	private const string HolderName = "Model Review";
	private const double PollEvery = 0.4;

	private ModelReviewState _state = new ModelReviewState();
	private ModelReviewComments _notes = new ModelReviewComments();
	private DateTime _stateStamp, _notesStamp, _modelStamp;
	private double _nextPoll;

	private GameObject _holder, _model, _ground;
	private Mesh _groundMesh;
	private readonly List<Mesh> _meshes = new List<Mesh>();
	/// The model's and the ground's triangles as they stand, for finding the spot under a click
	private readonly List<(Vector3[] Points, int[] Triangles)> _modelHit = new List<(Vector3[], int[])>();
	private (Vector3[] Points, int[] Triangles) _groundHit;
	/// Each mesh's vertices as built and their ground marks (null with none), which Place fits to the terrain
	private readonly List<(Vector3[] Points, Vector4[] Ground)> _modelBase = new List<(Vector3[], Vector4[])>();
	private int _groundVertices;
	private bool _onPlot;
	/// A composed building's pieces (ModelReviewBuild.Compose), each with its object under the model; null for a model of its own
	[NonSerialized] private List<ModelReviewBuild.Piece> _pieces;
	private readonly List<Transform> _pieceObjects = new List<Transform>();
	private Bounds _bounds;
	private string _report = "", _problem;
	/// The two checks' lines and whether each passed (ModelReviewChecks)
	private string _manifold = "", _grounded = "", _partsLine = "";
	/// The shown model's properties, and the geometry the game hands it that can't be given here (ModelReviewBuild)
	private List<ModelReviewBuild.Input> _inputs = new List<ModelReviewBuild.Input>();
	private List<string> _geometry = new List<string>();
	private bool _followsCurve;

	/// The graph library's record of every graph and why it is in use: a model it says is only "used inside" another
	/// is a part, not a model the game places, and is left out of the list unless asked for
	private const string LibraryPath = "docs/journal/graph-library.json";
	private readonly HashSet<string> _parts = new HashSet<string>();
	private DateTime _libraryStamp;
	private bool _showParts;
	private int _hidden;
	private bool _manifoldOk, _groundedOk, _partsOk;

	private string[] _models = new string[0];
	private string _filter = "";
	private Vector2 _scroll, _listScroll;

	private bool _pinning, _drafting;
	/// Which comments the list holds (ShowNames), whether from every model or the shown one, and the one picked
	private int _show;
	private bool _everyModel = true;
	private int _selected;
	private static readonly string[] ShowNames = { "To verify", "Open", "Closed", "All" };
	private ModelReviewComment _draft;

	[MenuItem("Tools/Ada3D/Model Review")]
	public static void Open()
	{
		if (EditorApplication.isPlayingOrWillChangePlaymode)
		{
			Debug.LogWarning("Model Review: stop playing first");
			return;
		}

		if (!BenchOpen())
		{
			if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
			{
				return;
			}

			if (!File.Exists(ModelBench.ScenePath))
			{
				ModelBench.Create();
			}

			EditorSceneManager.OpenScene(ModelBench.ScenePath);
		}

		GetWindow<ModelReview>("Model Review");
	}

	private static bool BenchOpen() => SceneManager.GetActiveScene().path == ModelBench.ScenePath;

	private static DateTime Stamp(string path) => File.Exists(path) ? File.GetLastWriteTimeUtc(path) : default;

	/// A comment's copy of the model as it was, shown in place of the model as it is now; null to show the model itself
	/// (not kept across a reload of the editor's code: Unity keeps a window's private text, and gives back "" for none,
	/// which once read as a file's path, so that after every compile the window showed no model at all)
	[NonSerialized] private string _asItWas;
	[NonSerialized] private int _asItWasFor;

	private string ModelPath => !string.IsNullOrEmpty(_asItWas) ? _asItWas : string.IsNullOrEmpty(_state.model) ? null : $"{Ada3DBake.ModelsFolder}/{_state.model}.ada3d";

	private void OnEnable()
	{
		SceneView.duringSceneGui += OnScene;
		EditorApplication.update += Poll;
		ListModels();
		LoadState();
		LoadNotes();
		if (BenchOpen() && !EditorApplication.isPlayingOrWillChangePlaymode)
		{
			BuildAll();
		}
	}

	private void OnDisable()
	{
		SceneView.duringSceneGui -= OnScene;
		EditorApplication.update -= Poll;
		TearDown();
	}

	private void OnFocus() => ListModels();

	// ---- Files -----------------------------------------------------------------------------------------------------

	private void ListModels()
	{
		List<string> found = new List<string>();
		if (Directory.Exists(Ada3DBake.ModelsFolder))
		{
			foreach (string file in Directory.GetFiles(Ada3DBake.ModelsFolder, "*.ada3d", SearchOption.AllDirectories))
			{
				string path = file.Replace('\\', '/');
				found.Add(path.Substring(Ada3DBake.ModelsFolder.Length + 1, path.Length - Ada3DBake.ModelsFolder.Length - 1 - ".ada3d".Length));
			}
		}

		found.AddRange(ModelReviewBuild.ComposedModels());
		ReadParts();
		_hidden = found.RemoveAll(model => !_showParts && model != _state.model && IsPart(model));
		found.Sort(StringComparer.OrdinalIgnoreCase);
		_models = found.ToArray();
	}

	private bool IsPart(string model) => _parts.Contains(model) || model.Contains("/Parts/");

	private void ReadParts()
	{
		if (Stamp(LibraryPath) == _libraryStamp)
		{
			return;
		}

		_libraryStamp = Stamp(LibraryPath);
		_parts.Clear();
		try
		{
			if (JsonNode.Parse(File.ReadAllText(LibraryPath))?["entries"] is not JsonArray entries)
			{
				return;
			}

			foreach (JsonNode entry in entries)
			{
				string why = (string)entry?["why"], model = (string)entry?["rel"];
				if (why != null && model != null && why.StartsWith("used inside", StringComparison.Ordinal))
				{
					_parts.Add(model);
				}
			}
		}
		catch (Exception e) when (e is IOException || e is JsonException)
		{
			_libraryStamp = default;
		}
	}

	/// A file's text, or null while it is missing or another program is part-way through writing it
	private static string ReadOrNull(string path)
	{
		try
		{
			return File.Exists(path) ? File.ReadAllText(path) : null;
		}
		catch (IOException)
		{
			return null;
		}
	}

	private void LoadState()
	{
		_stateStamp = Stamp(StatePath);
		string json = ReadOrNull(StatePath);
		if (string.IsNullOrWhiteSpace(json))
		{
			return;
		}

		try
		{
			ModelReviewState read = JsonUtility.FromJson<ModelReviewState>(json);
			if (read != null)
			{
				_state = read;
			}
		}
		catch (ArgumentException e)
		{
			_problem = $"{StatePath} could not be read: {e.Message}";
		}
	}

	private void SaveState()
	{
		Directory.CreateDirectory(Folder);
		File.WriteAllText(StatePath, JsonUtility.ToJson(_state, true));
		_stateStamp = Stamp(StatePath);
	}

	private void LoadNotes()
	{
		_notesStamp = Stamp(CommentsPath);
		string json = ReadOrNull(CommentsPath);
		if (string.IsNullOrWhiteSpace(json))
		{
			return;
		}

		try
		{
			ModelReviewComments read = JsonUtility.FromJson<ModelReviewComments>(json);
			if (read?.comments != null)
			{
				_notes = read;
			}
		}
		catch (ArgumentException e)
		{
			_problem = $"{CommentsPath} could not be read: {e.Message}";
		}
	}

	/// Written over the file as it now is: an agent's answers saved since the last look are read in first, so they aren't lost
	private void ChangeNotes(Action<ModelReviewComments> change)
	{
		if (Stamp(CommentsPath) != _notesStamp)
		{
			LoadNotes();
		}

		change(_notes);
		Directory.CreateDirectory(Folder);
		File.WriteAllText(CommentsPath, JsonUtility.ToJson(_notes, true));
		_notesStamp = Stamp(CommentsPath);
		SceneView.RepaintAll();
		Repaint();
	}

	/// A few times a second: what an agent changed from outside (the model's file, the state, the comments) is taken up
	private void Poll()
	{
		if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.timeSinceStartup < _nextPoll)
		{
			return;
		}

		_nextPoll = EditorApplication.timeSinceStartup + PollEvery;
		if (!BenchOpen())
		{
			if (_holder != null)
			{
				TearDown();
				Repaint();
			}

			return;
		}

		if (_holder == null)
		{
			BuildAll();
			Repaint();
		}

		if (Stamp(StatePath) != _stateStamp)
		{
			string before = _state.model;
			LoadState();
			if (_state.model != before)
			{
				_asItWas = null;
			}

			BuildAll();
			Repaint();
		}

		if (Stamp(CommentsPath) != _notesStamp)
		{
			LoadNotes();
			SceneView.RepaintAll();
			Repaint();
		}

		string path = ModelPath;
		if (path != null && Stamp(path) != _modelStamp)
		{
			BuildModel();
			Place();
			Repaint();
		}
	}

	// ---- What stands in the scene ----------------------------------------------------------------------------------

	private void BuildAll()
	{
		EnsureHolder();
		BuildModel();
		BuildGround();
		Place();
	}

	/// The sample terrain from the state, with a collider, so a model that conforms by itself (GroundConform) finds it
	private void BuildGround()
	{
		ModelReviewTerrain.Build(_state, _groundMesh);
		_groundHit = (_groundMesh.vertices, _groundMesh.triangles);
		MeshCollider solid = _ground.GetComponent<MeshCollider>();
		if (solid == null)
		{
			solid = _ground.AddComponent<MeshCollider>();
		}

		solid.sharedMesh = null;
		solid.sharedMesh = _groundMesh;
		foreach (GroundConform copy in _holder.GetComponentsInChildren<GroundConform>())
		{
			copy.Refit();
		}
	}

	private void EnsureHolder()
	{
		if (_holder != null)
		{
			return;
		}

		// (what an earlier window left behind when the editor's code was reloaded under it)
		foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
		{
			if (root.name == HolderName)
			{
				DestroyImmediate(root);
			}
		}

		_holder = new GameObject(HolderName) { hideFlags = HideFlags.DontSave };
		_model = new GameObject("Model") { hideFlags = HideFlags.DontSave };
		_model.transform.SetParent(_holder.transform, false);
		_ground = new GameObject("Sample Terrain") { hideFlags = HideFlags.DontSave };
		_ground.transform.SetParent(_holder.transform, false);
		_groundMesh = new Mesh { name = "Sample Terrain", hideFlags = HideFlags.DontSave };
		_ground.AddComponent<MeshFilter>().sharedMesh = _groundMesh;
		Material[] materials = ModelBench.Materials();
		_ground.AddComponent<MeshRenderer>().sharedMaterial = materials[2];
	}

	private void TearDown()
	{
		ClearModel();
		if (_holder != null)
		{
			DestroyImmediate(_holder);
		}

		if (_groundMesh != null)
		{
			DestroyImmediate(_groundMesh);
		}

		_holder = _model = _ground = null;
		_groundMesh = null;
		Renderer flat = BenchGround();
		if (flat != null)
		{
			flat.enabled = true;
		}
	}

	private void ClearModel()
	{
		if (_model != null)
		{
			for (int i = _model.transform.childCount - 1; i >= 0; i--)
			{
				DestroyImmediate(_model.transform.GetChild(i).gameObject);
			}
		}

		foreach (Mesh mesh in _meshes)
		{
			if (mesh != null)
			{
				DestroyImmediate(mesh);
			}
		}

		_meshes.Clear();
		_modelHit.Clear();
		_modelBase.Clear();
		_pieces = null;
		_pieceObjects.Clear();
		_groundVertices = 0;
		_manifold = _grounded = _partsLine = "";
	}

	/// The bench's own flat ground, hidden while the sample terrain stands in its place
	private static Renderer BenchGround()
	{
		foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
		{
			if (root.name == "Ground")
			{
				return root.GetComponent<Renderer>();
			}
		}

		return null;
	}

	/// The model built from its file as it now is. A file that won't build leaves the last good model standing, with the
	/// reason shown: an agent's half-made change must not empty the bench
	private void BuildModel()
	{
		if (ModelReviewBuild.IsComposed(_state.model) && string.IsNullOrEmpty(_asItWas))
		{
			BuildComposed();
			return;
		}

		string path = ModelPath;
		_modelStamp = path == null ? default : Stamp(path);
		_problem = null;
		if (path == null || !File.Exists(path))
		{
			ClearModel();
			_report = "";
			_problem = path == null ? null : $"no document at {path}";
			return;
		}

		ModelReviewBuild.Result result;
		try
		{
			result = ModelReviewBuild.Build(path, _state);
		}
		catch (IOException)
		{
			// Part-way through being written: look again at the next poll
			_modelStamp = default;
			return;
		}
		catch (Exception e)
		{
			_problem = $"The file as saved does not build ({e.GetType().Name}: {e.Message}). Showing the last model that did.";
			return;
		}

		_inputs = result.Inputs;
		_geometry = result.Geometry;
		_followsCurve = result.FollowsCurve;
		_onPlot = result.OnPlot;
		List<(string Name, Ada3DBake.Baked Baked)> built = result.Built;
		if (built.Count == 0)
		{
			_problem = (result.Problems.Length > 0 ? result.Problems : "no object in the document carries exactly one Geometry Nodes modifier") + "\nShowing the last model that built.";
			return;
		}

		ClearModel();
		Material[] materials = ModelBench.Materials();
		bool any = false;
		foreach ((string name, Ada3DBake.Baked baked) in built)
		{
			Mesh mesh = baked.ToMesh(name);
			mesh.hideFlags = HideFlags.DontSave;
			_meshes.Add(mesh);
			_modelHit.Add((mesh.vertices, mesh.triangles));
			_modelBase.Add((mesh.vertices, baked.GroundVertices > 0 ? baked.Ground.ToArray() : null));
			_groundVertices += baked.GroundVertices;
			GameObject part = new GameObject(name) { hideFlags = HideFlags.DontSave };
			part.transform.SetParent(_model.transform, false);
			part.AddComponent<MeshFilter>().sharedMesh = mesh;
			Material[] slots = new Material[mesh.subMeshCount];
			for (int s = 0; s < slots.Length; s++)
			{
				slots[s] = materials[Mathf.Clamp(s, 0, materials.Length - 1)];
			}

			part.AddComponent<MeshRenderer>().sharedMaterials = slots;
			if (any)
			{
				_bounds.Encapsulate(baked.Bounds);
			}
			else
			{
				_bounds = baked.Bounds;
				any = true;
			}
		}

		_report = result.Report;
		_problem = result.Problems.Length > 0 ? result.Problems : null;
		_manifold = ModelReviewChecks.Manifold(_meshes, out _manifoldOk);
	}

	/// A building the game composes from the village kit (ModelReviewBuild.Compose): each piece an object under the model
	/// drawing its kit part's baked mesh, which is an asset and is not this window's to destroy
	private void BuildComposed()
	{
		ClearModel();
		_modelStamp = default;
		_pieces = ModelReviewBuild.Compose(_state, out string problems);
		_inputs = ModelReviewBuild.ComposedInputs();
		_geometry = new List<string>();
		_followsCurve = _onPlot = false;
		Material[] materials = ModelBench.Materials();
		int standing = 0;
		foreach (ModelReviewBuild.Piece piece in _pieces)
		{
			GameObject part = new GameObject(piece.Name) { hideFlags = HideFlags.DontSave };
			part.transform.SetParent(_model.transform, false);
			part.AddComponent<MeshFilter>().sharedMesh = piece.Mesh;
			Material[] slots = new Material[piece.Mesh.subMeshCount];
			for (int slot = 0; slot < slots.Length; slot++)
			{
				slots[slot] = materials[Mathf.Clamp(piece.Slot >= 0 ? piece.Slot : slot, 0, materials.Length - 1)];
			}

			part.AddComponent<MeshRenderer>().sharedMaterials = slots;
			_pieceObjects.Add(part.transform);
			standing += piece.Stands ? 1 : 0;
		}

		_groundVertices = 0;
		_report = $"{_pieces.Count} kit pieces as the game's composer places them, {standing} of them standing on the ground by themselves";
		_problem = problems.Length > 0 ? problems : null;
		_manifold = "Manifold: not checked for a composed building; each kit part is checked as its own model";
		_manifoldOk = true;
	}

	/// A composed building stood on the terrain: its height from its footprint, then each piece that stands on the ground by
	/// itself moved to its own ground (GroundFit, as the world does), and the checks read from the pieces as placed
	private void PlaceComposed()
	{
		List<(ModelReviewBuild.Piece, Vector3[])> placed = new List<(ModelReviewBuild.Piece, Vector3[])>();
		_modelHit.Clear();
		ModelReviewBuild.Stand(_pieces, _state, 0);
		foreach (ModelReviewBuild.Piece piece in _pieces)
		{
			piece.Drop = 0;
		}

		ModelReviewChecks.Read(_pieces, placed, _modelHit, out _bounds);
		float height = ModelReviewTerrain.SitHeight(_state, _bounds, false);
		_model.transform.localPosition = new Vector3(_state.atX, height, _state.atZ);
		ModelReviewBuild.Stand(_pieces, _state, height - _state.lift);
		placed.Clear();
		_modelHit.Clear();
		ModelReviewChecks.Read(_pieces, placed, _modelHit, out _bounds);
		for (int i = 0; i < _pieces.Count && i < _pieceObjects.Count; i++)
		{
			Matrix4x4 at = _pieces[i].Placed;
			_pieceObjects[i].localPosition = at.GetColumn(3);
			_pieceObjects[i].localRotation = at.rotation;
			_pieceObjects[i].localScale = at.lossyScale;
		}

		_grounded = ModelReviewChecks.Ground(_state, _bounds, _modelHit, false, out _groundedOk);
		_partsLine = ModelReviewChecks.Pieces(_state, height, placed, out _partsOk);
		SceneView.RepaintAll();
	}

	/// The model stood where the state says: on the sample terrain by the chosen rule, or on the bench's flat ground
	private void Place()
	{
		if (_holder == null)
		{
			return;
		}

		_ground.SetActive(_state.terrain);
		Renderer flat = BenchGround();
		if (flat != null)
		{
			flat.enabled = !_state.terrain;
		}

		if (_pieces != null)
		{
			PlaceComposed();
			return;
		}

		float height = ModelReviewTerrain.SitHeight(_state, _bounds, _followsCurve);
		_model.transform.localPosition = new Vector3(_state.atX, height, _state.atZ);
		// Its ground parts moved to the ground as it now is; the checks and a click then read the model as it is shown
		for (int i = 0; i < _modelBase.Count && i < _meshes.Count; i++)
		{
			if (_modelBase[i].Ground == null)
			{
				continue;
			}

			Vector3[] fitted = ModelReviewTerrain.Fit(_state, height - _state.lift, _modelBase[i].Points, _modelBase[i].Ground);
			_meshes[i].vertices = fitted;
			_meshes[i].RecalculateNormals();
			_meshes[i].RecalculateBounds();
			_modelHit[i] = (fitted, _modelHit[i].Triangles);
		}

		if (_modelHit.Count > 0)
		{
			_grounded = ModelReviewChecks.Ground(_state, _bounds, _modelHit, _followsCurve, out _groundedOk);
			List<(Vector3[] Points, Vector4[] Marks)> marked = new List<(Vector3[], Vector4[])>();
			for (int i = 0; i < _modelBase.Count && i < _modelHit.Count; i++)
			{
				marked.Add((_modelHit[i].Points, _modelBase[i].Ground));
			}

			_partsLine = ModelReviewChecks.Parts(_state, height, marked, out _partsOk);
		}

		SceneView.RepaintAll();
	}

	private Bounds WorldBounds()
	{
		Bounds bounds = _bounds;
		bounds.center += _model != null ? _model.transform.position : Vector3.zero;
		if (bounds.size.sqrMagnitude < 0.01f)
		{
			bounds.size = Vector3.one * 4;
		}

		return bounds;
	}

	private void Frame()
	{
		SceneView view = SceneView.lastActiveSceneView;
		if (view != null)
		{
			view.Frame(WorldBounds(), false);
		}
	}

	private void Show(string model)
	{
		_asItWas = null;
		_state.model = model;
		// (a raise by hand is for one look at one model: carried to the next it leaves every model hanging in the air)
		_state.lift = 0;
		_state.atX = _state.atZ = 0;
		_state.inputs.Clear();
		_inputs = new List<ModelReviewBuild.Input>();
		_geometry = new List<string>();
		_followsCurve = false;
		SaveState();
		BuildModel();
		Place();
		Frame();
	}

	// ---- The window ------------------------------------------------------------------------------------------------

	private void OnGUI()
	{
		if (EditorApplication.isPlayingOrWillChangePlaymode)
		{
			EditorGUILayout.HelpBox("The Model Review rests while the game plays.", MessageType.Info);
			return;
		}

		if (!BenchOpen())
		{
			EditorGUILayout.HelpBox("The model bench's scene isn't open.", MessageType.Info);
			if (GUILayout.Button("Open the model bench"))
			{
				Open();
			}

			return;
		}

		_scroll = EditorGUILayout.BeginScrollView(_scroll);
		ModelGui();
		EditorGUILayout.Space();
		PropertiesGui();
		EditorGUILayout.Space();
		TerrainGui();
		EditorGUILayout.Space();
		ChecksGui();
		EditorGUILayout.Space();
		CommentsGui();
		EditorGUILayout.EndScrollView();
	}

	private void ModelGui()
	{
		EditorGUILayout.LabelField("The model", EditorStyles.boldLabel);
		EditorGUILayout.LabelField(string.IsNullOrEmpty(_state.model) ? "None chosen: pick one below" : _state.model, EditorStyles.wordWrappedLabel);
		if (!string.IsNullOrEmpty(_asItWas))
		{
			EditorGUILayout.HelpBox($"Showing the model as it was when comment #{_asItWasFor} was made, not as it is now.", MessageType.Warning);
			if (GUILayout.Button("Back to the model as it is now"))
			{
				_asItWas = null;
				BuildModel();
				Place();
			}
		}

		using (new EditorGUILayout.HorizontalScope())
		{
			int at = Array.IndexOf(_models, _state.model);
			using (new EditorGUI.DisabledScope(_models.Length == 0))
			{
				if (GUILayout.Button("Previous"))
				{
					Show(_models[(Mathf.Max(at, 0) - 1 + _models.Length) % _models.Length]);
				}

				if (GUILayout.Button("Next"))
				{
					Show(_models[(at + 1) % _models.Length]);
				}
			}

			using (new EditorGUI.DisabledScope(string.IsNullOrEmpty(_state.model)))
			{
				if (GUILayout.Button("Frame"))
				{
					Frame();
				}

				if (GUILayout.Button("Build again"))
				{
					BuildModel();
					Place();
				}
			}
		}

		_filter = EditorGUILayout.TextField("Find", _filter);
		_listScroll = EditorGUILayout.BeginScrollView(_listScroll, GUILayout.Height(150));
		foreach (string model in _models)
		{
			if (_filter.Length > 0 && model.IndexOf(_filter, StringComparison.OrdinalIgnoreCase) < 0)
			{
				continue;
			}

			int open = 0;
			foreach (ModelReviewComment note in _notes.comments)
			{
				if (note.model == model && note.status == "open")
				{
					open++;
				}
			}

			string label = open > 0 ? $"{model}   ({open} open)" : model;
			if (GUILayout.Button(label, model == _state.model ? EditorStyles.boldLabel : EditorStyles.label))
			{
				Show(model);
			}
		}

		EditorGUILayout.EndScrollView();
		bool parts = EditorGUILayout.ToggleLeft(_showParts ? "Showing parts of other models too" : $"Show parts of other models too ({_hidden} hidden)", _showParts);
		if (parts != _showParts)
		{
			_showParts = parts;
			ListModels();
		}

		if (!string.IsNullOrEmpty(_report))
		{
			EditorGUILayout.HelpBox(_report, MessageType.None);
		}

		if (!string.IsNullOrEmpty(_problem))
		{
			EditorGUILayout.HelpBox(_problem, MessageType.Warning);
		}
	}

	private void TerrainGui()
	{
		EditorGUILayout.LabelField("Sample terrain", EditorStyles.boldLabel);
		EditorGUI.BeginChangeCheck();
		_state.terrain = EditorGUILayout.Toggle("Stand it on terrain", _state.terrain);
		using (new EditorGUI.DisabledScope(!_state.terrain))
		{
			_state.shape = Choice("Shape", _state.shape, ModelReviewTerrain.Shapes);
			_state.steepness = EditorGUILayout.Slider("Steepness (degrees)", _state.steepness, 0, 45);
			_state.turn = EditorGUILayout.Slider("Climbs towards (degrees)", _state.turn, -180, 180);
			_state.bumps = EditorGUILayout.Slider("Bumps (m)", _state.bumps, 0, 3);
			_state.bumpSize = EditorGUILayout.Slider("Bumps apart (m)", _state.bumpSize, 1, 40);
			_state.size = EditorGUILayout.Slider("Patch (m)", _state.size, 10, 300);
			_state.seed = EditorGUILayout.IntSlider("Seed", _state.seed, 1, 50);
			_state.sit = Choice("The model sits on", _state.sit, ModelReviewTerrain.Sits);
		}

		using (new EditorGUI.DisabledScope(!_state.terrain))
		{
			Vector2 at = EditorGUILayout.Vector2Field(new GUIContent("Stands at (m)", "Where on the patch the model stands. Drag the blue ring under it in the Scene view to move it: its ground parts follow the ground as it goes"), new Vector2(_state.atX, _state.atZ));
			_state.atX = at.x;
			_state.atZ = at.y;
			using (new EditorGUILayout.HorizontalScope())
			{
				if (GUILayout.Button("Back to the middle"))
				{
					_state.atX = _state.atZ = 0;
					GUI.changed = true;
				}

				using (new EditorGUI.DisabledScope(_meshes.Count == 0))
				{
					if (GUILayout.Button(new GUIContent("Drop a copy that conforms by itself", "A copy of the model with the Ground Conform component: move it with the Move tool and it fits itself to the terrain's collider, as it would to any ground in any scene")))
					{
						DropCopy();
					}
				}
			}
		}

		_state.lift = EditorGUILayout.Slider(new GUIContent("Raised by hand (m)", "Lifts the model off where it stands, to look under it. 0 is on the ground; it goes back to 0 with each new model"), _state.lift, -5, 5);
		if (Mathf.Abs(_state.lift) > 0.001f)
		{
			EditorGUILayout.HelpBox($"The model is held {Mathf.Abs(_state.lift):0.##} m {(_state.lift > 0 ? "above" : "below")} where it stands, by hand. It is not on the ground, and the ground check will fail.", MessageType.Warning);
			if (GUILayout.Button("Put it back on the ground"))
			{
				_state.lift = 0;
				GUI.changed = true;
			}
		}

		if (EditorGUI.EndChangeCheck())
		{
			SaveState();
			if (_holder != null)
			{
				Moved();
			}
		}
	}

	/// The model's own properties, each with the control its kind and range call for; a change builds the model again
	private void PropertiesGui()
	{
		EditorGUILayout.LabelField("Properties", EditorStyles.boldLabel);
		if (_inputs.Count == 0 && _geometry.Count == 0 && !TakesCurve() && !TakesPlot())
		{
			EditorGUILayout.HelpBox("This model has no properties to change.", MessageType.None);
			return;
		}

		if (TakesPlot())
		{
			EditorGUI.BeginChangeCheck();
			_state.plot = EditorGUILayout.Toggle(new GUIContent("Stands on a plot", "Give the model the plot the world would: a rectangle round it, facing +z; off, it is built with none"), _state.plot);
			using (new EditorGUI.DisabledScope(!_state.plot))
			{
				_state.plotWidth = EditorGUILayout.Slider("Plot width (m)", _state.plotWidth, 6, 80);
				_state.plotDepth = EditorGUILayout.Slider("Plot depth (m)", _state.plotDepth, 6, 80);
				_state.pad = EditorGUILayout.Toggle(new GUIContent("Levelled pad under it", "Level the sample terrain under the plot, as the world levels a pad under a hero"), _state.pad);
			}

			if (EditorGUI.EndChangeCheck())
			{
				SaveState();
				BuildAll();
			}
		}

		if (TakesCurve())
		{
			EditorGUI.BeginChangeCheck();
			_state.curve = EditorGUILayout.Toggle(new GUIContent("Follows a curve", "Give the model a curve laid on the ground to follow; off, it is built with none"), _state.curve);
			using (new EditorGUI.DisabledScope(!_state.curve))
			{
				_state.curveLength = EditorGUILayout.Slider("Curve length (m)", _state.curveLength, 4, 120);
				_state.curveBend = EditorGUILayout.Slider("Curve turns (degrees)", _state.curveBend, -180, 180);
				_state.curveWiggle = EditorGUILayout.Slider("Curve wanders (m)", _state.curveWiggle, 0, 6);
			}

			if (EditorGUI.EndChangeCheck())
			{
				SaveState();
				BuildModel();
				Place();
			}
		}

		string changed = null, to = null;
		foreach (ModelReviewBuild.Input input in _inputs)
		{
			ModelReviewInput set = _state.inputs.Find(g => g.name == input.Name);
			object value = (set == null ? null : ModelReviewBuild.Parse(input.Type, set.value)) ?? input.Default;
			GUIContent label = new GUIContent(input.Name, input.Description);
			bool ranged = input.Min.HasValue && input.Max.HasValue && input.Max > input.Min;
			using (new EditorGUILayout.HorizontalScope())
			{
				EditorGUI.BeginChangeCheck();
				object now = value;
				switch (value)
				{
					case float f:
						now = ranged ? EditorGUILayout.Slider(label, f, input.Min.Value, input.Max.Value) : EditorGUILayout.DelayedFloatField(label, f);
						break;
					case int i:
						now = ranged ? EditorGUILayout.IntSlider(label, i, Mathf.RoundToInt(input.Min.Value), Mathf.RoundToInt(input.Max.Value)) : EditorGUILayout.DelayedIntField(label, i);
						break;
					case bool b:
						now = EditorGUILayout.Toggle(label, b);
						break;
					case Color c:
						now = EditorGUILayout.ColorField(label, c);
						break;
					case Vector3 v:
						now = EditorGUILayout.Vector3Field(label, v);
						break;
					default:
						EditorGUILayout.LabelField(label, new GUIContent($"({input.Type}: not changed here)"));
						break;
				}

				if (EditorGUI.EndChangeCheck())
				{
					changed = input.Name;
					to = ModelReviewBuild.Text(now);
				}

				using (new EditorGUI.DisabledScope(set == null))
				{
					if (GUILayout.Button(new GUIContent("Reset", "Back to the value the model's author left"), GUILayout.Width(50)))
					{
						changed = input.Name;
						to = null;
					}
				}
			}
		}

		if (_geometry.Count > 0)
		{
			EditorGUILayout.HelpBox($"The game hands this model {string.Join(", ", _geometry)} as it builds a place. Nothing here can give it one yet, so it is built without.", MessageType.Info);
		}

		if (changed == null)
		{
			return;
		}

		_state.inputs.RemoveAll(g => g.name == changed);
		if (to != null)
		{
			_state.inputs.Add(new ModelReviewInput { name = changed, value = to });
		}

		SaveState();
		BuildModel();
		Place();
	}

	/// Whether the shown model has a curve input: given one (it follows it) or not (named among what it lacks)
	private bool TakesCurve() => _followsCurve || _geometry.Contains("Curve");

	private bool TakesPlot() => _onPlot || _geometry.Contains("Region");

	private void ChecksGui()
	{
		EditorGUILayout.LabelField("Checks", EditorStyles.boldLabel);
		if (string.IsNullOrEmpty(_manifold))
		{
			EditorGUILayout.HelpBox("No model built to check.", MessageType.None);
			return;
		}

		if (_groundVertices > 0 || _pieces != null)
		{
			bool fit = EditorGUILayout.ToggleLeft(_pieces != null ? "Set the pieces standing by it on the terrain" : $"Fit its ground parts to the terrain ({_groundVertices} vertices marked)", _state.fit);
			if (fit != _state.fit)
			{
				_state.fit = fit;
				SaveState();
				Place();
			}
		}
		else
		{
			EditorGUILayout.LabelField("This model marks no ground parts (Rooted: or Draped: labels in its graph).", EditorStyles.wordWrappedMiniLabel);
		}

		EditorGUILayout.HelpBox(_manifold, _manifoldOk ? MessageType.Info : MessageType.Error);
		if (!string.IsNullOrEmpty(_grounded))
		{
			EditorGUILayout.HelpBox(_grounded, _groundedOk ? MessageType.Info : MessageType.Error);
		}

		if (!string.IsNullOrEmpty(_partsLine))
		{
			EditorGUILayout.HelpBox(_partsLine, _partsOk ? MessageType.Info : MessageType.Error);
		}
	}

	/// The terrain or the model's place on it has changed: the ground built again (a pad goes where the model goes), a
	/// model that follows a curve built again along the ground it now lies on, and everything stood and fitted afresh
	private void Moved()
	{
		BuildGround();
		if (_followsCurve)
		{
			BuildModel();
		}

		Place();
	}

	/// A copy of the model as built, free of this window's own placing: an object with the Ground Conform component,
	/// which stands and fits itself on the terrain's collider wherever it is moved. It goes when the window closes
	private void DropCopy()
	{
		GameObject copy = new GameObject($"{Path.GetFileName(_state.model)} (conforms by itself)") { hideFlags = HideFlags.DontSave };
		copy.transform.SetParent(_holder.transform, false);
		copy.transform.position = _model.transform.position + new Vector3(Mathf.Max(4, _bounds.size.x + 2), 0, 0);
		Material[] materials = ModelBench.Materials();
		for (int i = 0; i < _meshes.Count && i < _modelBase.Count; i++)
		{
			// (the model as built, before this window fitted it: the component does its own fitting)
			Mesh asBuilt = Instantiate(_meshes[i]);
			asBuilt.vertices = _modelBase[i].Points;
			asBuilt.RecalculateBounds();
			asBuilt.hideFlags = HideFlags.DontSave;
			asBuilt.name = _meshes[i].name;
			GameObject part = i == 0 ? copy : new GameObject(asBuilt.name) { hideFlags = HideFlags.DontSave };
			if (i > 0)
			{
				part.transform.SetParent(copy.transform, false);
			}

			part.AddComponent<MeshFilter>().sharedMesh = asBuilt;
			Material[] slots = new Material[asBuilt.subMeshCount];
			for (int slot = 0; slot < slots.Length; slot++)
			{
				slots[slot] = materials[Mathf.Clamp(slot, 0, materials.Length - 1)];
			}

			part.AddComponent<MeshRenderer>().sharedMaterials = slots;
			GroundConform conform = part.AddComponent<GroundConform>();
			conform.source = asBuilt;
			conform.standOnGround = i == 0;
			conform.Refit();
		}

		Selection.activeGameObject = copy;
		Tools.current = Tool.Move;
		SceneView.RepaintAll();
	}

	private static string Choice(string label, string value, string[] choices)
	{
		int at = Mathf.Max(0, Array.FindIndex(choices, c => string.Equals(c, value, StringComparison.OrdinalIgnoreCase)));
		return choices[EditorGUILayout.Popup(label, at, choices)];
	}

	private void CommentsGui()
	{
		EditorGUILayout.LabelField("Comments", EditorStyles.boldLabel);
		if (string.IsNullOrEmpty(_state.model))
		{
			EditorGUILayout.HelpBox("Choose a model to comment on.", MessageType.None);
			return;
		}

		if (_drafting)
		{
			EditorGUILayout.LabelField(_draft.pinned ? $"On the spot you clicked ({_draft.on}):" : "On the whole model:");
			_draft.text = EditorGUILayout.TextArea(_draft.text, EditorStyles.textArea, GUILayout.MinHeight(60));
			using (new EditorGUILayout.HorizontalScope())
			{
				using (new EditorGUI.DisabledScope(string.IsNullOrWhiteSpace(_draft.text)))
				{
					if (GUILayout.Button("Save the comment"))
					{
						SaveDraft();
					}
				}

				if (GUILayout.Button("Cancel"))
				{
					_drafting = false;
					_draft = null;
					SceneView.RepaintAll();
				}
			}
		}
		else
		{
			using (new EditorGUILayout.HorizontalScope())
			{
				bool pinning = GUILayout.Toggle(_pinning, _pinning ? "Click a spot in the Scene view..." : "Comment on a spot", "Button");
				if (pinning != _pinning)
				{
					_pinning = pinning;
					SceneView.RepaintAll();
				}

				if (GUILayout.Button("Comment on the whole model"))
				{
					StartDraft(false, "", Vector3.zero);
				}
			}
		}

		// The list: answered comments wait to be verified. Picking one shows what it was made on; its tick closes it
		EditorGUILayout.Space();
		_show = GUILayout.Toolbar(_show, ShowNames);
		_everyModel = EditorGUILayout.ToggleLeft("From every model", _everyModel);
		int shown = 0;
		ModelReviewComment pick = null, remove = null;
		bool asItWas = false;
		int setId = 0;
		string setTo = null;
		foreach (ModelReviewComment note in _notes.comments)
		{
			if ((!_everyModel && note.model != _state.model) || !Shows(note.status))
			{
				continue;
			}

			shown++;
			bool selected = note.id == _selected, closed = note.status == "closed";
			using (new EditorGUILayout.VerticalScope(selected ? EditorStyles.helpBox : GUIStyle.none))
			{
				using (new EditorGUILayout.HorizontalScope())
				{
					bool tick = EditorGUILayout.Toggle(closed, GUILayout.Width(18));
					if (tick != closed)
					{
						setId = note.id;
						setTo = tick ? "closed" : "open";
					}

					string line = $"#{note.id}  {Path.GetFileName(note.model)}: {note.text.Replace('\n', ' ')}";
					GUIContent row = new GUIContent(line, "Show this comment's model, with the terrain and the view it was made on");
					if (GUILayout.Button(row, selected ? EditorStyles.boldLabel : EditorStyles.label, GUILayout.MinWidth(40)))
					{
						pick = note;
					}
				}

				if (!selected)
				{
					continue;
				}

				EditorGUILayout.LabelField($"{note.status}  -  {note.model}{(note.pinned ? "  -  on the " + note.on : "")}  -  {note.created}", EditorStyles.miniLabel);
				EditorGUILayout.LabelField(note.text, EditorStyles.wordWrappedLabel);
				if (!string.IsNullOrEmpty(note.reply))
				{
					EditorGUILayout.LabelField("Claude: " + note.reply, EditorStyles.wordWrappedMiniLabel);
				}

				using (new EditorGUILayout.HorizontalScope())
				{
					using (new EditorGUI.DisabledScope(string.IsNullOrEmpty(note.snapshot) || !File.Exists(note.snapshot)))
					{
						if (GUILayout.Button(new GUIContent("As it was", "The model as it was when the comment was made, to compare")))
						{
							pick = note;
							asItWas = true;
						}
					}

					using (new EditorGUI.DisabledScope(note.status == "open"))
					{
						if (GUILayout.Button(new GUIContent("Not fixed", "Open it again for Claude to take up")))
						{
							setId = note.id;
							setTo = "open";
						}
					}

					if (GUILayout.Button("Delete") && EditorUtility.DisplayDialog("Delete the comment?", note.text, "Delete", "Keep"))
					{
						remove = note;
					}
				}
			}
		}

		if (shown == 0)
		{
			EditorGUILayout.HelpBox(_show == 0 ? "Nothing waits to be verified." : "No comments here.", MessageType.None);
		}

		if (pick != null)
		{
			Select(pick, asItWas);
			GUIUtility.ExitGUI();
		}

		if (setTo != null)
		{
			string status = setTo;
			int id = setId;
			ChangeNotes(notes => Set(notes, id, status));
			GUIUtility.ExitGUI();
		}

		if (remove != null)
		{
			int id = remove.id;
			ChangeNotes(notes => notes.comments.RemoveAll(n => n.id == id));
			GUIUtility.ExitGUI();
		}
	}

	private bool Shows(string status)
	{
		switch (_show)
		{
			case 0:
				return status == "answered";
			case 1:
				return status == "open";
			case 2:
				return status == "closed";
			default:
				return true;
		}
	}

	/// A comment picked from the list: its model on the bench (as it is now, or the comment's copy of it as it was),
	/// with the terrain, the properties and the curve the comment was made on, the Scene view where it was, and its
	/// pin marked. This is how Majeric verifies an answer before ticking it closed
	private void Select(ModelReviewComment note, bool asItWas)
	{
		_selected = note.id;
		if (note.kept && note.state != null)
		{
			_state = JsonUtility.FromJson<ModelReviewState>(JsonUtility.ToJson(note.state));
		}
		else if (note.model != _state.model)
		{
			_state.inputs.Clear();
		}

		_state.model = note.model;
		_state.lift = 0;
		_asItWas = asItWas && !string.IsNullOrEmpty(note.snapshot) && File.Exists(note.snapshot) ? note.snapshot : null;
		_asItWasFor = note.id;
		SaveState();
		ListModels();
		BuildAll();
		SceneView view = SceneView.lastActiveSceneView;
		if (view != null)
		{
			view.LookAt(note.pivot, note.rotation, note.viewSize);
		}

		Repaint();
	}

	private static void Set(ModelReviewComments notes, int id, string status)
	{
		foreach (ModelReviewComment note in notes.comments)
		{
			if (note.id == id)
			{
				note.status = status;
			}
		}
	}

	// ---- Comments on the model -------------------------------------------------------------------------------------

	private void StartDraft(bool pinned, string on, Vector3 point)
	{
		SceneView view = SceneView.lastActiveSceneView;
		_draft = new ModelReviewComment
		{
			model = _state.model,
			pinned = pinned,
			on = on,
			point = point,
			pivot = view != null ? view.pivot : Vector3.zero,
			rotation = view != null ? view.rotation : Quaternion.identity,
			viewSize = view != null ? view.size : 10
		};
		_drafting = true;
		_pinning = false;
		Repaint();
		SceneView.RepaintAll();
	}

	private void SaveDraft()
	{
		ModelReviewComment note = _draft;
		note.text = note.text.Trim();
		note.created = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
		_drafting = false;
		_draft = null;
		ChangeNotes(notes =>
		{
			int highest = 0;
			foreach (ModelReviewComment other in notes.comments)
			{
				highest = Mathf.Max(highest, other.id);
			}

			note.id = highest + 1;
			note.picture = Picture(note);
			note.kept = true;
			note.state = JsonUtility.FromJson<ModelReviewState>(JsonUtility.ToJson(_state));
			string source = ModelPath;
			if (source != null && File.Exists(source))
			{
				Directory.CreateDirectory(SnapshotsFolder);
				note.snapshot = $"{SnapshotsFolder}/{note.id}.ada3d";
				File.Copy(source, note.snapshot, true);
			}

			notes.comments.Add(note);
		});
		GUIUtility.ExitGUI();
	}

	/// A picture of the Scene view's own view through the bench's camera, the comment's spot ringed; its path, or "" when
	/// there is no view or camera to take it with
	private string Picture(ModelReviewComment note)
	{
		const int Width = 1280, Height = 720;
		SceneView view = SceneView.lastActiveSceneView;
		Camera camera = FindFirstObjectByType<Camera>(FindObjectsInactive.Include);
		if (view == null || view.camera == null || camera == null)
		{
			return "";
		}

		camera.transform.SetPositionAndRotation(view.camera.transform.position, view.camera.transform.rotation);
		camera.orthographic = view.camera.orthographic;
		camera.orthographicSize = view.camera.orthographicSize;
		camera.fieldOfView = view.camera.fieldOfView;
		camera.nearClipPlane = view.camera.nearClipPlane;
		camera.farClipPlane = view.camera.farClipPlane;
		camera.scene = SceneManager.GetActiveScene();
		RenderTexture target = new RenderTexture(Width, Height, 24);
		camera.targetTexture = target;
		Vector3 spot = camera.WorldToScreenPoint(_model.transform.TransformPoint(note.point));
		camera.Render();
		RenderTexture.active = target;
		Texture2D picture = new Texture2D(Width, Height, TextureFormat.RGB24, false);
		picture.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
		RenderTexture.active = null;
		camera.targetTexture = null;
		if (note.pinned && spot.z > 0)
		{
			Ring(picture, Mathf.RoundToInt(spot.x), Mathf.RoundToInt(spot.y));
		}

		picture.Apply();
		Directory.CreateDirectory(PicturesFolder);
		string file = $"{PicturesFolder}/{note.id}.jpg";
		File.WriteAllBytes(file, picture.EncodeToJPG(88));
		DestroyImmediate(picture);
		DestroyImmediate(target);
		return file;
	}

	/// A red ring edged in white, to be seen on any colour
	private static void Ring(Texture2D picture, int x, int y)
	{
		const int Reach = 16;
		for (int dx = -Reach; dx <= Reach; dx++)
		{
			for (int dy = -Reach; dy <= Reach; dy++)
			{
				int px = x + dx, py = y + dy;
				float from = Mathf.Sqrt(dx * dx + dy * dy);
				if (px < 0 || py < 0 || px >= picture.width || py >= picture.height || from < 9 || from > 15)
				{
					continue;
				}

				picture.SetPixel(px, py, from >= 10.5f && from <= 13.5f ? Color.red : Color.white);
			}
		}
	}

	private void OnScene(SceneView view)
	{
		if (_model == null || !BenchOpen())
		{
			return;
		}

		// The pins: open in orange, answered in green, the one being written in white; the one picked from the list
		// larger and yellow, and shown even when closed
		foreach (ModelReviewComment note in _notes.comments)
		{
			if (note.model != _state.model || !note.pinned)
			{
				continue;
			}

			if (note.id == _selected)
			{
				Pin(note.point, $"#{note.id}", Color.yellow, 2.2f);
			}
			else if (note.status != "closed")
			{
				Pin(note.point, $"#{note.id}", note.status == "answered" ? new Color(0.3f, 0.85f, 0.4f) : new Color(1f, 0.55f, 0.1f), 1);
			}
		}

		if (_drafting && _draft != null && _draft.pinned)
		{
			Pin(_draft.point, "new", Color.white, 1);
		}

		if (!_pinning)
		{
			if (_state.terrain && !_drafting)
			{
				// A ring under the model to drag it across the terrain by: it stands, and its ground parts fit, as it goes
				Vector3 foot = _model.transform.position;
				Handles.color = new Color(0.25f, 0.75f, 1f);
				EditorGUI.BeginChangeCheck();
				Vector3 dragged = Handles.Slider2D(foot, Vector3.up, Vector3.right, Vector3.forward, Mathf.Max(1.2f, HandleUtility.GetHandleSize(foot) * 0.2f), Handles.CircleHandleCap, 0f);
				if (EditorGUI.EndChangeCheck())
				{
					float edge = Mathf.Max(2, _state.size / 2 - 1);
					_state.atX = Mathf.Clamp(dragged.x, -edge, edge);
					_state.atZ = Mathf.Clamp(dragged.z, -edge, edge);
					SaveState();
					Moved();
					Repaint();
				}
			}

			return;
		}

		Event e = Event.current;
		HandleUtility.AddDefaultControl(GUIUtility.GetControlID(FocusType.Passive));
		if (e.type != EventType.MouseDown || e.button != 0 || e.alt)
		{
			return;
		}

		// In the model's own frame, which is the scene's moved up or down: the same ray serves the model and the ground
		Ray ray = HandleUtility.GUIPointToWorldRay(e.mousePosition);
		Vector3 lifted = _model.transform.position;
		Ray inModel = new Ray(ray.origin - lifted, ray.direction);
		float nearest = float.MaxValue;
		string on = "";
		foreach ((Vector3[] points, int[] triangles) in _modelHit)
		{
			if (Hit(inModel, points, triangles, ref nearest))
			{
				on = "model";
			}
		}

		if (_state.terrain && _groundHit.Points != null)
		{
			float ground = float.MaxValue;
			if (Hit(ray, _groundHit.Points, _groundHit.Triangles, ref ground) && ground < nearest)
			{
				nearest = ground;
				on = "ground";
			}
		}

		if (on.Length > 0)
		{
			StartDraft(true, on, inModel.GetPoint(nearest));
			Focus();
		}

		e.Use();
	}

	private void Pin(Vector3 point, string label, Color colour, float scale)
	{
		Vector3 world = _model.transform.TransformPoint(point);
		float size = HandleUtility.GetHandleSize(world) * 0.08f * scale;
		Handles.color = colour;
		Handles.SphereHandleCap(0, world, Quaternion.identity, size, EventType.Repaint);
		Handles.Label(world + Vector3.up * size, " " + label, EditorStyles.whiteBoldLabel);
	}

	/// Whether the ray meets any of the triangles nearer than nearest, which then becomes how far along it does
	private static bool Hit(Ray ray, Vector3[] points, int[] triangles, ref float nearest)
	{
		bool hit = false;
		for (int t = 0; t + 2 < triangles.Length; t += 3)
		{
			Vector3 a = points[triangles[t]];
			Vector3 ab = points[triangles[t + 1]] - a, ac = points[triangles[t + 2]] - a;
			Vector3 p = Vector3.Cross(ray.direction, ac);
			float det = Vector3.Dot(ab, p);
			if (Mathf.Abs(det) < 1e-9f)
			{
				continue;
			}

			Vector3 from = ray.origin - a;
			float u = Vector3.Dot(from, p) / det;
			if (u < 0 || u > 1)
			{
				continue;
			}

			Vector3 q = Vector3.Cross(from, ab);
			float v = Vector3.Dot(ray.direction, q) / det;
			if (v < 0 || u + v > 1)
			{
				continue;
			}

			float along = Vector3.Dot(ac, q) / det;
			if (along > 0 && along < nearest)
			{
				nearest = along;
				hit = true;
			}
		}

		return hit;
	}
}
