using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// Makes the Building Workshop scene (Assets/Scenes/BuildingWorkshop.unity): a floor, a sun, a camera looking at the
/// origin and the workshop, which builds one building from the grammar and rebuilds it as its settings change
public static class BuildingWorkshopSetup
{
	private const string ScenePath = "Assets/Scenes/BuildingWorkshop.unity";

	[MenuItem("Tools/Fair Weather/Building Workshop")]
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
		sun.shadows = LightShadows.Soft;
		sun.intensity = 1.1f;
		sun.transform.rotation = Quaternion.Euler(48, -35, 0);

		var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
		floor.name = "Floor";
		floor.transform.localScale = Vector3.one * 30;
		floor.transform.position = Vector3.down * 0.05f;
		var grass = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.42f, 0.62f, 0.3f) };
		AssetDatabase.CreateAsset(grass, "Assets/Scenes/BuildingWorkshopFloor.mat");
		floor.GetComponent<MeshRenderer>().sharedMaterial = grass;

		var cam = new GameObject("Camera").AddComponent<Camera>();
		cam.tag = "MainCamera";
		cam.transform.position = new Vector3(55, 35, -60);
		cam.transform.LookAt(new Vector3(0, 18, 0));
		cam.farClipPlane = 5000;
		cam.clearFlags = CameraClearFlags.SolidColor;
		cam.backgroundColor = new Color(0.55f, 0.7f, 0.85f);

		var workshop = new GameObject("Building Workshop").AddComponent<BuildingWorkshop>();
		workshop.material = AssetDatabase.LoadAssetAtPath<Material>("Assets/FairWeather/Structure.mat");
		Selection.activeGameObject = workshop.gameObject;
		EditorSceneManager.SaveScene(scene, ScenePath);
		if (mode == NewSceneMode.Additive && previous.IsValid())
		{
			UnityEngine.SceneManagement.SceneManager.SetActiveScene(previous);
		}
		return scene;
	}
}
