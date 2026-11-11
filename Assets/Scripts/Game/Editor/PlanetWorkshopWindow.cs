using UnityEditor;
using UnityEngine;

/// The Planet Workshop's window (Majeric, 2026-11-11: "With an editor window, I want to be able to turn on and off the
/// atmosphere and cloud layers"): what's wanted while looking at the planet on the stand, without selecting the workshop's
/// object and finding it among its settings. The switches for each part of the planet's rendering (the workshop's own:
/// PlanetRenderLayers, as its inspector shows them), and the layout bake where the body has one (WorkshopBakeOverlay)
public class PlanetWorkshopWindow : EditorWindow
{
	private Vector2 scroll;

	[MenuItem("Heliopause/Planet Workshop")]
	public static void Open()
	{
		PlanetWorkshopWindow window = GetWindow<PlanetWorkshopWindow>("Planet Workshop");
		window.minSize = new Vector2(280, 320);
		window.Show();
	}

	private void OnInspectorUpdate()
	{
		// (the same switches can be set in the workshop's inspector, and the body on the stand changed there)
		Repaint();
	}

	private void OnGUI()
	{
		PlanetWorkshop workshop = FindFirstObjectByType<PlanetWorkshop>();
		if (!workshop)
		{
			EditorGUILayout.HelpBox("Open the Planet Workshop's scene (Assets/Scenes/PlanetWorkshop.unity).", MessageType.Info);
			return;
		}
		PlanetWorkshop.BodyEntry entry = workshop.Current;
		using (new EditorGUILayout.HorizontalScope())
		{
			EditorGUILayout.LabelField(entry != null ? entry.name : "No body on the stand", EditorStyles.boldLabel);
			if (GUILayout.Button(new GUIContent("Settings", "Select the Planet Workshop, for the body on the stand and the rest of its settings"), GUILayout.Width(70)))
			{
				Selection.activeGameObject = workshop.gameObject;
			}
		}
		if (entry == null)
		{
			return;
		}
		scroll = EditorGUILayout.BeginScrollView(scroll);
		DrawView(workshop);
		EditorGUILayout.Space();
		PlanetWorkshopEditor.DrawRenderLayers(workshop);
		WorkshopBakeOverlay.Inspector(workshop, entry.name);
		EditorGUILayout.EndScrollView();
	}

	/// The workshop's own view (the Game view): how high it looks down from, by a slider that gives the last metres as much
	/// room as the first thousand kilometres, and in play the explorer on foot (Majeric, 2026-11-11: "zoom in and zoom out to
	/// the planet's surface", and "toggle between the top down view and a simple FPS explorer view")
	private static void DrawView(PlanetWorkshop workshop)
	{
		EditorGUILayout.LabelField("View", EditorStyles.boldLabel);
		float radius = workshop.planet ? Mathf.Max(1, workshop.planet.radius) : 1;
		using (new EditorGUI.DisabledScope(workshop.Exploring))
		{
			float altitude = workshop.ViewAltitude;
			EditorGUILayout.LabelField("Height over the ground", altitude < 10000 ? $"{altitude:N0} m" : $"{altitude / 1000:N0} km");
			float low = Mathf.Log10(1.7f), high = Mathf.Log10(radius * 50);
			float chosen = GUILayout.HorizontalSlider(Mathf.Log10(Mathf.Max(1.7f, altitude)), low, high);
			GUILayout.Space(14);
			if (!Mathf.Approximately(chosen, Mathf.Log10(Mathf.Max(1.7f, altitude))))
			{
				SetAltitude(workshop, Mathf.Pow(10, chosen));
			}
			using (new EditorGUILayout.HorizontalScope())
			{
				if (GUILayout.Button("On the ground"))
				{
					SetAltitude(workshop, 1.7f);
				}
				if (GUILayout.Button("500 m"))
				{
					SetAltitude(workshop, 500);
				}
				if (GUILayout.Button("Whole planet"))
				{
					SetAltitude(workshop, radius * 2);
				}
			}
		}
		DrawSun(workshop);
		using (new EditorGUI.DisabledScope(!Application.isPlaying))
		{
			bool exploring = GUILayout.Toggle(workshop.Exploring, new GUIContent("Explorer: walk on the surface", "In play: drops to the ground under the middle of the view. " +
			                                                                                                    "The mouse looks, W A S D walk, Q and E sink and rise, Shift is faster; F in the game does the same"), "Button");
			if (exploring != workshop.Exploring)
			{
				workshop.Explore(exploring);
			}
		}
		if (!Application.isPlaying)
		{
			EditorGUILayout.LabelField("The explorer needs play mode (F there, or the button here).", EditorStyles.miniLabel);
		}
	}

	/// The sun over whatever the view is over, so the ground looked at is in daylight; how far it leans from overhead and
	/// which way. With it off the sun stays where the workshop's own Sun Angle and Sun Elevation put it
	private static void DrawSun(PlanetWorkshop workshop)
	{
		using (EditorGUI.ChangeCheckScope check = new EditorGUI.ChangeCheckScope())
		{
			bool follows = EditorGUILayout.Toggle(new GUIContent("Sun follows the view", "Always daylight on the ground looked at (K in play). Not while the sun is set going round (L)"), workshop.sunFollowsView);
			float tilt = workshop.sunFollowTilt, bearing = workshop.sunFollowBearing;
			using (new EditorGUI.DisabledScope(!follows))
			using (new EditorGUI.IndentLevelScope())
			{
				tilt = EditorGUILayout.Slider(new GUIContent("From overhead", "Degrees from straight overhead: 0 is noon, more is a lower sun and longer shadows"), tilt, 0, 85);
				bearing = EditorGUILayout.Slider(new GUIContent("Bearing", "Where the sun stands, clockwise from north: 90 is east"), bearing, -180, 180);
			}
			if (check.changed)
			{
				if (!Application.isPlaying)
				{
					Undo.RecordObject(workshop, "Sun Follows the View");
				}
				workshop.sunFollowsView = follows;
				workshop.sunFollowTilt = tilt;
				workshop.sunFollowBearing = bearing;
				EditorUtility.SetDirty(workshop);
				EditorApplication.QueuePlayerLoopUpdate();
				SceneView.RepaintAll();
			}
		}
	}

	private static void SetAltitude(PlanetWorkshop workshop, float metres)
	{
		if (!Application.isPlaying)
		{
			Undo.RecordObject(workshop, "View Height");
		}
		workshop.ViewAltitude = metres;
		EditorUtility.SetDirty(workshop);
		EditorApplication.QueuePlayerLoopUpdate();
		SceneView.RepaintAll();
	}
}
