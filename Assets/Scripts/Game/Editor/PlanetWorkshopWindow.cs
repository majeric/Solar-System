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
		PlanetWorkshopEditor.DrawRenderLayers(workshop);
		WorkshopBakeOverlay.Inspector(workshop.planet, entry.name);
		EditorGUILayout.EndScrollView();
	}
}
