using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// Makes the model cost bench's scene (Assets/Scenes/ModelCostBench.unity): a camera, a sun with shadows and the bench
/// itself, nothing else, so it plays in a few seconds. Heliopause > Model Cost Bench > Make Scene, or from an eval
public static class ModelCostBenchScene
{
	public const string Path = "Assets/Scenes/ModelCostBench.unity";

	[MenuItem("Heliopause/Model Cost Bench/Make Scene")]
	public static string Create()
	{
		Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
		GameObject eye = new GameObject("Bench Camera") { tag = "MainCamera" };
		Camera camera = eye.AddComponent<Camera>();
		camera.clearFlags = CameraClearFlags.SolidColor;
		camera.backgroundColor = new Color(0.55f, 0.7f, 0.85f);
		GameObject sun = new GameObject("Sun");
		Light light = sun.AddComponent<Light>();
		light.type = LightType.Directional;
		light.shadows = LightShadows.Soft;
		light.intensity = 1.2f;
		sun.transform.rotation = Quaternion.Euler(50, -30, 0);
		new GameObject("Model Cost Bench").AddComponent<ModelCostBench>();
		EditorSceneManager.SaveScene(scene, Path);
		return Path;
	}
}
