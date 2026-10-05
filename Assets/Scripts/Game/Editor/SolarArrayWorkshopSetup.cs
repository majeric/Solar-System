using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// Makes the Solar Array Workshop scene (Assets/Scenes/SolarArrayWorkshop.unity): a sun, a camera off to one side of
/// the flower head, the dark of space behind, and the workshop, which builds the array's head and rebuilds it as its
/// settings change. The shape and materials start as Fair Weather's own
public static class SolarArrayWorkshopSetup
{
	private const string ScenePath = "Assets/Scenes/SolarArrayWorkshop.unity";

	[MenuItem("Tools/Fair Weather/Solar Array Workshop")]
	public static void Open()
	{
		if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
		{
			return;
		}
		if (System.IO.File.Exists(ScenePath))
		{
			EditorSceneManager.OpenScene(ScenePath);
			return;
		}

		Create(NewSceneMode.Single);
	}

	/// Builds and saves the scene; Additive leaves the open scenes as they are (and the new one open beside them)
	public static UnityEngine.SceneManagement.Scene Create(NewSceneMode mode)
	{
		var previous = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
		var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, mode);
		UnityEngine.SceneManagement.SceneManager.SetActiveScene(scene);
		var sun = new GameObject("Sun").AddComponent<Light>();
		sun.type = LightType.Directional;
		sun.intensity = 1.1f;
		sun.transform.rotation = Quaternion.Euler(10, 200, 0);

		var cam = new GameObject("Camera").AddComponent<Camera>();
		cam.tag = "MainCamera";
		cam.transform.position = new Vector3(1600, 500, 900);
		cam.transform.LookAt(-sun.transform.forward * 360);
		cam.farClipPlane = 20000;
		cam.nearClipPlane = 1;
		cam.clearFlags = CameraClearFlags.SolidColor;
		cam.backgroundColor = new Color(0.02f, 0.02f, 0.04f);

		var workshop = new GameObject("Solar Array Workshop").AddComponent<SolarArrayWorkshop>();
		workshop.sun = sun;
		// Start from Fair Weather's array: its shape numbers and materials
		var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Fair Weather.prefab");
		var array = prefab ? prefab.GetComponentInChildren<FairWeather.SolarArray>(true) : null;
		if (array)
		{
			workshop.mastRadius = array.mastRadius;
			workshop.boomLength = array.boomLength;
			workshop.petals = array.petals;
			workshop.innerRadius = array.innerRadius;
			workshop.outerRadius = array.outerRadius;
			workshop.cup = array.cup;
			workshop.panel = array.panel;
			workshop.frame = array.frame;
		}

		Selection.activeGameObject = workshop.gameObject;
		EditorSceneManager.SaveScene(scene, ScenePath);
		if (mode == NewSceneMode.Additive && previous.IsValid())
		{
			UnityEngine.SceneManagement.SceneManager.SetActiveScene(previous);
		}
		return scene;
	}
}
