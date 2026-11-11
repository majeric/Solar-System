using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// The layout bake on the Planet Workshop's globe (Majeric, 2026-11-11: "I want the planet workshop window to allow me to
/// inspect Humble Abode's bake"). One of the bake's own whole-planet maps (Assets/Generated/Layout, "Humble Abode Claims
/// Map.png" and the rest: cells, claims, rivers, routes, settlements) is laid over the planet in edit mode, and with
/// picking on, the cell under the pointer is outlined and named, and a click opens it in the Cell Inspector. The maps and
/// cells are read from the files as the bake wrote them and kept until Reload, so nothing here holds a baked file open
public static class WorkshopBakeOverlay
{
	public const string None = "None";

	private const string Folder = "Assets/Generated/Layout";
	private const string LayerKey = "Workshop.BakeLayer", OpacityKey = "Workshop.BakeOpacity", PickKey = "Workshop.BakePick";

	/// How far out the map's sphere stands (of the planet's base radius), so its facets clear the base sphere
	private const float Stand = 1.01f;

	private static GameObject overlay;
	private static Material material;
	private static Texture2D map;
	private static string mapPath;
	private static Transform followed;
	private static float followedRadius;

	private static Layout.WorldCells cells;
	private static string cellsBody;
	private static Layout.CellPlan hovered;

	/// While a click on the globe is opening its cell: the view is already there, so it isn't turned to it
	private static bool picking;

	/// How much ground the Scene view shows round a cell it has turned to (m)
	private const float CellView = 400;

	[InitializeOnLoadMethod]
	private static void FollowInspector()
	{
		Layout.CellInspectorWindow.Selected -= TurnTo;
		Layout.CellInspectorWindow.Selected += TurnTo;
		SceneView.duringSceneGui -= Scene;
		SceneView.duringSceneGui += Scene;
		PlanetWorkshop.SceneLook = SceneLook;
		// An overlay left from before the scripts were loaded again, which this no longer knows of
		foreach (GameObject left in Resources.FindObjectsOfTypeAll<GameObject>())
		{
			if (left.name == OverlayName && left.hideFlags == HideFlags.HideAndDontSave)
			{
				Object.DestroyImmediate(left);
			}
		}
	}

	/// Whether the Scene view, and not the Game view, was the one last looked through: kept while other windows have the focus
	private static bool sceneViewLast = true;

	/// For the workshop's sun (PlanetWorkshop.SceneLook): where the middle of the Scene view meets the planet, or the Scene
	/// camera's own place when it looks past the planet, so the side seen is the side lit; null while the Game view is the
	/// one in use
	private static Vector3? SceneLook(Vector3 centre, float radius)
	{
		EditorWindow focused = EditorWindow.focusedWindow;
		if (focused is SceneView)
		{
			sceneViewLast = true;
		}
		else if (focused && focused.GetType().Name == "GameView")
		{
			sceneViewLast = false;
		}
		SceneView view = SceneView.lastActiveSceneView;
		if (!sceneViewLast || !view || !view.camera)
		{
			return null;
		}
		Vector3 eye = view.camera.transform.position;
		Vector3 origin = eye - centre;
		Vector3 direction = view.camera.transform.forward;
		double along = Vector3.Dot(origin, direction);
		double inside = along * along - ((double)origin.sqrMagnitude - (double)radius * radius);
		if (inside < 0 || -along - System.Math.Sqrt(inside) < 0)
		{
			return eye;
		}
		return eye + direction * (float)(-along - System.Math.Sqrt(inside));
	}

	private const string OverlayName = "Workshop Bake Overlay";

	/// Whether cells are being picked on this workshop's globe, when it leaves its own Scene view handles out
	public static bool Picking(PlanetWorkshop workshop)
	{
		return Pick && workshop && workshop.planet && workshop.Current != null && !Application.isPlaying && Layers(workshop.Current.name).Count > 1;
	}

	/// In any Scene view, whatever is selected (the Planet Workshop window needs nothing selected)
	private static void Scene(SceneView view)
	{
		if (!Pick || Application.isPlaying)
		{
			return;
		}
		PlanetWorkshop workshop = Object.FindFirstObjectByType<PlanetWorkshop>();
		if (Picking(workshop))
		{
			OnScene(workshop.planet, workshop.Current.name);
		}
	}

	/// A cell chosen in the Cell Inspector (Majeric, 2026-11-11: "select a cell in the cell inspector and have the planet move
	/// to that cell"): with that body on the workshop's stand, the Scene view looks straight down on the cell, north up
	private static void TurnTo(string body, Layout.CellPlan plan)
	{
		PlanetWorkshop workshop = Object.FindFirstObjectByType<PlanetWorkshop>();
		if (picking || plan == null || !workshop || !workshop.planet || workshop.Current == null || workshop.Current.name != body)
		{
			return;
		}
		Transform planet = workshop.planet.transform;
		Vector3 at = planet.TransformPoint(plan.seed);
		Vector3 up = (at - planet.position).normalized;
		// The workshop's own view (the Game view), in play too: from above it looks down on the cell, on foot it stands there
		workshop.GoTo(up);
		SceneView view = SceneView.lastActiveSceneView;
		if (Application.isPlaying || !view)
		{
			return;
		}
		EditorApplication.QueuePlayerLoopUpdate();
		Vector3 north = Vector3.ProjectOnPlane(planet.up, up);
		view.LookAt(at, Quaternion.LookRotation(-up, north.sqrMagnitude > 1e-6f ? north.normalized : planet.forward), CellView * planet.lossyScale.x);
	}

	public static string Layer
	{
		get => SessionState.GetString(LayerKey, None);
		set => SessionState.SetString(LayerKey, value);
	}

	public static float Opacity
	{
		get => SessionState.GetFloat(OpacityKey, 0.7f);
		set => SessionState.SetFloat(OpacityKey, value);
	}

	public static bool Pick
	{
		get => SessionState.GetBool(PickKey, false);
		set => SessionState.SetBool(PickKey, value);
	}

	/// The maps the bake wrote for a body, by layer name ("Claims" for "Humble Abode Claims Map.png")
	public static List<string> Layers(string body)
	{
		List<string> layers = new List<string> { None };
		if (Directory.Exists(Folder))
		{
			foreach (string path in Directory.GetFiles(Folder, $"{body} * Map.png"))
			{
				string name = Path.GetFileNameWithoutExtension(path);
				layers.Add(name.Substring(body.Length + 1, name.Length - body.Length - 5));
			}
		}
		return layers;
	}

	/// The workshop's controls for a body with a bake; false where it has none
	public static bool Inspector(PlanetWorkshop workshop, string body)
	{
		CelestialBody planet = workshop.planet;
		List<string> layers = Layers(body);
		if (layers.Count < 2)
		{
			Hide();
			return false;
		}
		EditorGUILayout.Space();
		EditorGUILayout.LabelField($"{body}'s bake", EditorStyles.boldLabel);
		int chosen = Mathf.Max(0, layers.IndexOf(Layer));
		Layer = layers[EditorGUILayout.Popup(new GUIContent("Layer on the globe", "One of the bake's whole-planet maps, laid over the planet in edit mode"), chosen, layers.ToArray())];
		Opacity = EditorGUILayout.Slider("Opacity", Opacity, 0.1f, 1);
		Pick = EditorGUILayout.Toggle(new GUIContent("Pick cells in the Scene view", "The cell under the pointer is outlined and named; a click opens it in the Cell Inspector. " +
		                                                                              "The sun's gimbal is put away meanwhile, as it would take the click"), Pick);
		UnderTheView(workshop, body);
		using (new EditorGUILayout.HorizontalScope())
		{
			if (GUILayout.Button("Cell Inspector"))
			{
				Layout.CellInspectorWindow.Open();
			}
			if (GUILayout.Button(new GUIContent("Reload", "Read the maps and cells again, after a new bake")))
			{
				Forget();
			}
		}
		Show(planet, body);
		return true;
	}

	/// The cell the workshop's own view is over (under the view from above, or where the explorer stands), to open in the Cell
	/// Inspector or, in play, to build again from its plan with the code as it is now (Layout.LiveTuning): the loop for a
	/// fault in how a cell is built, without a bake (Majeric, 2026-11-11: "tune and fix things in workshop")
	private static void UnderTheView(PlanetWorkshop workshop, string body)
	{
		int cell = CellUnder(workshop.planet, body, workshop.ViewDirection);
		if (cell < 0)
		{
			return;
		}
		using (new EditorGUILayout.HorizontalScope())
		{
			EditorGUILayout.LabelField("Under the view", $"cell {cell}");
			if (GUILayout.Button("Inspect", GUILayout.Width(64)))
			{
				// (the view is there already: it isn't turned to the cell's middle)
				picking = true;
				try
				{
					Layout.CellInspectorWindow.Inspect(body, cell);
				}
				finally
				{
					picking = false;
				}
			}
			using (new EditorGUI.DisabledScope(!Application.isPlaying || body != "Humble Abode"))
			{
				if (GUILayout.Button(new GUIContent("Rebuild", "In play: takes this cell's lanes, edges, woods and structures down and builds them again from its plan, " +
				                                               "with the code as it is now. The plan itself is the bake's, and needs a bake to change"), GUILayout.Width(64)))
				{
					Layout.LiveTuning.Rebuild(cell);
				}
			}
		}
	}

	/// The cell under a direction from the planet's centre, or -1 where the body has no bake
	public static int CellUnder(CelestialBody planet, string body, Vector3 worldDirection)
	{
		if (!planet || !LoadCells(body))
		{
			return -1;
		}
		return cells.CellAt(planet.transform.InverseTransformDirection(worldDirection).normalized * cells.Seeds[0].magnitude);
	}

	/// Drops what was read, so the next look reads the files again
	public static void Forget()
	{
		if (map)
		{
			Object.DestroyImmediate(map);
		}
		map = null;
		mapPath = null;
		cells = null;
		cellsBody = null;
		hovered = null;
	}

	public static void Hide()
	{
		EditorApplication.update -= Follow;
		if (overlay)
		{
			Object.DestroyImmediate(overlay);
		}
		overlay = null;
		followed = null;
	}

	/// Lays the chosen layer over the planet, or takes the overlay away for None
	private static void Show(CelestialBody planet, string body)
	{
		string path = $"{Folder}/{body} {Layer} Map.png";
		if (!planet || Layer == None || Application.isPlaying || !File.Exists(path) || !LoadCells(body))
		{
			Hide();
			return;
		}
		if (path != mapPath || !map)
		{
			if (map)
			{
				Object.DestroyImmediate(map);
			}
			map = new Texture2D(2, 2, TextureFormat.RGB24, false) { hideFlags = HideFlags.HideAndDontSave, wrapModeU = TextureWrapMode.Repeat, wrapModeV = TextureWrapMode.Clamp };
			map.LoadImage(File.ReadAllBytes(path));
			mapPath = path;
		}
		if (!material)
		{
			Shader shader = Shader.Find("Hidden/Heliopause/Workshop Bake Overlay");
			if (!shader)
			{
				return;
			}
			material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
		}
		if (!overlay)
		{
			overlay = new GameObject(OverlayName) { hideFlags = HideFlags.HideAndDontSave };
			overlay.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
			MeshRenderer renderer = overlay.AddComponent<MeshRenderer>();
			renderer.sharedMaterial = material;
			renderer.shadowCastingMode = ShadowCastingMode.Off;
			renderer.receiveShadows = false;
		}
		overlay.layer = planet.gameObject.layer;
		material.mainTexture = map;
		material.SetFloat("_Opacity", Opacity);
		followed = planet.transform;
		followedRadius = cells.Seeds[0].magnitude;
		EditorApplication.update -= Follow;
		EditorApplication.update += Follow;
		Follow();
		SceneView.RepaintAll();
	}

	/// Keeps the overlay on the planet as it is moved or turned (the built-in sphere is 1 m across)
	private static void Follow()
	{
		if (!overlay || !followed || Application.isPlaying)
		{
			Hide();
			return;
		}
		overlay.transform.SetPositionAndRotation(followed.position, followed.rotation);
		overlay.transform.localScale = followed.lossyScale * (2 * followedRadius * Stand);
	}

	private static bool LoadCells(string body)
	{
		if (cells == null || cellsBody != body)
		{
			cells = Layout.WorldCellsBaker.Load(body);
			cellsBody = body;
			hovered = null;
		}
		return cells != null && cells.Count > 0;
	}

	/// A cell's plan, read from the pack and the pack shut again
	private static Layout.CellPlan Plan(string body, int cell)
	{
		if (hovered != null && hovered.cell == cell)
		{
			return hovered;
		}
		string path = Layout.CellPackBaker.PathFor(body);
		if (!File.Exists(path))
		{
			return null;
		}
		try
		{
			using Layout.CellPack.Reader reader = new Layout.CellPack.Reader(path, Layout.LayoutSurfaces.For(body));
			hovered = cell < reader.Count ? reader.Read(cell) : null;
		}
		catch (System.Exception)
		{
			hovered = null;
		}
		return hovered;
	}

	/// In the Scene view with picking on: the cell under the pointer outlined and named, and opened by a click
	private static void OnScene(CelestialBody planet, string body)
	{
		if (!LoadCells(body))
		{
			return;
		}
		Event e = Event.current;
		if (SceneView.currentDrawingSceneView)
		{
			SceneView.currentDrawingSceneView.wantsMouseMove = true;
		}
		if (e.type == EventType.Layout)
		{
			HandleUtility.AddDefaultControl(GUIUtility.GetControlID(FocusType.Passive));
		}
		if (e.type == EventType.MouseMove)
		{
			HandleUtility.Repaint();
		}
		// Where the pointer's ray meets the planet's base sphere (in doubles: the terms are near 1e8)
		float radius = cells.Seeds[0].magnitude;
		Ray ray = HandleUtility.GUIPointToWorldRay(e.mousePosition);
		Vector3 origin = planet.transform.InverseTransformPoint(ray.origin);
		Vector3 direction = planet.transform.InverseTransformDirection(ray.direction).normalized;
		double along = Vector3.Dot(origin, direction);
		double inside = along * along - ((double)origin.sqrMagnitude - (double)radius * radius);
		if (inside < 0 || -along - System.Math.Sqrt(inside) < 0)
		{
			return;
		}
		Vector3 hit = origin + direction * (float)(-along - System.Math.Sqrt(inside));
		int cell = cells.CellAt(hit.normalized * radius);
		Layout.CellPlan plan = cell >= 0 ? Plan(body, cell) : null;
		if (plan == null)
		{
			return;
		}
		if (e.type == EventType.Repaint)
		{
			Vector3[] ring = new Vector3[plan.corners.Length + 1];
			for (int k = 0; k < ring.Length; k++)
			{
				ring[k] = planet.transform.TransformPoint(plan.ToWorld(plan.corners[k % plan.corners.Length]).normalized * (radius * Stand));
			}
			CompareFunction before = Handles.zTest;
			Handles.zTest = CompareFunction.Always;
			Handles.color = new Color(1f, 0.25f, 0.85f);
			Handles.DrawAAPolyLine(4, ring);
			Handles.zTest = before;
			string town = plan.settlement >= 0 ? $", settlement {plan.settlement}" : "";
			Handles.Label(planet.transform.TransformPoint(hit * Stand), $"   Cell {cell}: {plan.use}{town}", EditorStyles.whiteBoldLabel);
		}
		if (e.type == EventType.MouseDown && e.button == 0 && !e.alt)
		{
			picking = true;
			try
			{
				Layout.CellInspectorWindow.Inspect(body, cell);
			}
			finally
			{
				picking = false;
			}
			e.Use();
		}
	}
}
