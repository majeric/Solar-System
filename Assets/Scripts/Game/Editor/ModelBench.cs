using System.Collections.Generic;
using System.IO;
using System.Text;
using GeometryNodes;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// The model bench (Majeric, 2026-11-17: "You can use the Editor if you create a lightweight scene that is used for only
/// rendering models. You are not allowed to use the LargeSolarSystem Scene"): Assets/Scenes/ModelBench.unity holds a sun,
/// a ground and a camera and nothing of the game, and this sets models on it and renders them, in edit mode, in a second
/// or so. Its use is the conversion to Ada3D: a model baked from Ada3D (Ada3DBake) beside the graph it came from, to see
/// that they are the same. It works only while the bench is the open scene, and opens no other: agents open the bench
/// with `python tools/unity.py open-scene Assets/Scenes/ModelBench.unity`. What it sets down is taken away again after
/// each picture, so the scene is never changed. Tools > Ada3D > Model Bench.
public static class ModelBench
{
	public const string ScenePath = "Assets/Scenes/ModelBench.unity";
	private const string MaterialsFolder = "Assets/GeometryNodes/Landscape/Terrain";
	private const string GraphsRoot = "Assets/GeometryNodes/", BakedRoot = "Assets/Ada3D/Baked/";

	[MenuItem("Tools/Ada3D/Model Bench/Create the scene")]
	private static void CreateFromMenu() => Debug.Log(Create());

	/// Makes the bench's scene, if it isn't there: a sun, a ground and a camera. Leaves whatever scene is open as it is
	public static string Create()
	{
		if (File.Exists(ScenePath))
		{
			return $"{ScenePath} is there already";
		}

		Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
		GameObject sun = new GameObject("Sun");
		Light light = sun.AddComponent<Light>();
		light.type = LightType.Directional;
		light.intensity = 1.25f;
		light.color = new Color(1f, 0.96f, 0.9f);
		light.shadows = LightShadows.Soft;
		sun.transform.rotation = Quaternion.Euler(50, 70, 0);
		GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
		ground.name = "Ground";
		ground.transform.localScale = Vector3.one * 400;
		Object.DestroyImmediate(ground.GetComponent<Collider>());
		GameObject eye = new GameObject("Camera");
		Camera camera = eye.AddComponent<Camera>();
		camera.clearFlags = CameraClearFlags.SolidColor;
		camera.backgroundColor = new Color(0.63f, 0.69f, 0.76f);
		camera.fieldOfView = 30;
		camera.enabled = false;
		foreach (GameObject made in new[] { sun, ground, eye })
		{
			SceneManager.MoveGameObjectToScene(made, scene);
		}

		EditorSceneManager.SaveScene(scene, ScenePath);
		EditorSceneManager.CloseScene(scene, true);
		return $"made {ScenePath}";
	}

	/// The baked model of each graph beside the graph's own, a picture a graph: the original on the left, the baked one on
	/// the right, both built with the graph's defaults. graphs are paths under Assets/GeometryNodes without ".asset"
	/// ("Props/Village/Water Barrel"). Written as JPEG into folder, named as the graph is with its slashes as dashes; returns
	/// a line a graph. Only while the bench is the open scene
	public static string Pairs(string folder, params string[] graphs)
	{
		Scene scene = SceneManager.GetActiveScene();
		if (scene.path != ScenePath)
		{
			return $"not done: the open scene is {scene.path}, not the bench. Open {ScenePath} first";
		}

		Directory.CreateDirectory(folder);
		Material[] materials = Materials();
		Camera camera = Object.FindFirstObjectByType<Camera>(FindObjectsInactive.Include);
		StringBuilder report = new StringBuilder();
		foreach (string graph in graphs)
		{
			GameObject holder = new GameObject("Models") { hideFlags = HideFlags.DontSave };
			List<Mesh> made = new List<Mesh>();
			try
			{
				Bounds? left = Original(graph, holder.transform, materials, made, out string problem);
				Mesh baked = AssetDatabase.LoadAssetAtPath<Mesh>($"{BakedRoot}{graph}.asset");
				if (left == null || baked == null)
				{
					report.AppendLine($"{graph}: no picture, {problem ?? "no baked model"}");
					continue;
				}

				// Side by side along x with a gap, each standing on the ground where its own origin puts it
				float gap = Mathf.Max(left.Value.size.x, baked.bounds.size.x) * 0.15f + 0.2f;
				float shift = left.Value.max.x - baked.bounds.min.x + gap;
				GameObject right = new GameObject("Baked") { hideFlags = HideFlags.DontSave };
				right.transform.SetParent(holder.transform, false);
				right.transform.localPosition = new Vector3(shift, 0, 0);
				right.AddComponent<MeshFilter>().sharedMesh = baked;
				Material[] slots = new Material[baked.subMeshCount];
				for (int s = 0; s < slots.Length; s++)
				{
					slots[s] = materials[Mathf.Clamp(s, 0, materials.Length - 1)];
				}

				right.AddComponent<MeshRenderer>().sharedMaterials = slots;
				Bounds all = left.Value;
				Bounds moved = baked.bounds;
				moved.center += new Vector3(shift, 0, 0);
				all.Encapsulate(moved);
				string file = $"{folder}/{graph.Replace('/', '-')}.jpg";
				Shoot(camera, all, file);
				report.AppendLine($"{graph}: {file}");
			}
			finally
			{
				Object.DestroyImmediate(holder);
				foreach (Mesh mesh in made)
				{
					Object.DestroyImmediate(mesh);
				}
			}
		}

		return report.ToString().TrimEnd();
	}

	/// The graph built with its defaults under the holder, as the game's renderer builds it; its bounds, or null with why
	private static Bounds? Original(string graph, Transform holder, Material[] materials, List<Mesh> made, out string problem)
	{
		problem = null;
		GeometryGraph asset = AssetDatabase.LoadAssetAtPath<GeometryGraph>($"{GraphsRoot}{graph}.asset");
		if (asset == null)
		{
			problem = "no graph of that name";
			return null;
		}

		GraphResult result = asset.Evaluate();
		if (!result.Ok)
		{
			problem = "the graph failed: " + string.Join("; ", result.Errors);
			return null;
		}

		GameObject left = new GameObject("Original") { hideFlags = HideFlags.DontSave };
		left.transform.SetParent(holder, false);
		GeometryOutput output = GeometryOutput.From(result);
		output.Build(left.transform, materials, false);
		Bounds? bounds = null;
		foreach (MeshFilter filter in left.GetComponentsInChildren<MeshFilter>())
		{
			if (filter.sharedMesh == null)
			{
				continue;
			}

			made.Add(filter.sharedMesh);
			Renderer renderer = filter.GetComponent<Renderer>();
			if (renderer == null)
			{
				continue;
			}

			if (bounds == null)
			{
				bounds = renderer.bounds;
			}
			else
			{
				Bounds grown = bounds.Value;
				grown.Encapsulate(renderer.bounds);
				bounds = grown;
			}
		}

		if (bounds == null)
		{
			problem = "the graph made nothing to draw";
		}

		return bounds;
	}

	/// One picture of what stands in the bounds, from the front left and above, 1600 by 800
	/// A prefab (a ship, a shuttle) set on the bench at the origin, facing +z, and pictured from the direction from (its
	/// frame: +z ahead, +x right), framed to everything it draws. Written as JPEG to file. Only while the bench is the
	/// open scene; the copy is taken away again. setUp, if given, poses the copy first (a door open: ModelFrames.Show)
	public static string Prefab(string file, string prefabPath, Vector3 from, System.Action<GameObject> setUp = null) => OnBench(file, prefabPath, setUp, (camera, bounds) => Shoot(camera, bounds, file, from.normalized));

	/// The prefab pictured from eye looking at lookAt (both in its frame, metres): inside a cabin, through a door
	public static string PrefabView(string file, string prefabPath, Vector3 eye, Vector3 lookAt, float fieldOfView = 70, System.Action<GameObject> setUp = null) => OnBench(file, prefabPath, setUp, (camera, bounds) =>
	{
		float saved = camera.fieldOfView;
		camera.fieldOfView = fieldOfView;
		Render(camera, eye, Quaternion.LookRotation(lookAt - eye), 0.05f, bounds.extents.magnitude * 8 + 50, file);
		camera.fieldOfView = saved;
	});

	/// Something built in code (not a prefab: a station built by its own builder, Dreamcatcher.Preview) pictured from
	/// eye looking at lookAt, in its own frame, on the bench. The caller keeps and takes away the model
	public static string View(string file, GameObject model, Vector3 eye, Vector3 lookAt, float fieldOfView = 70) => OnBench(file, model, (camera, bounds) =>
	{
		float saved = camera.fieldOfView;
		camera.fieldOfView = fieldOfView;
		Render(camera, model.transform.TransformPoint(eye), model.transform.rotation * Quaternion.LookRotation(lookAt - eye), 0.05f, bounds.extents.magnitude * 8 + 50, file);
		camera.fieldOfView = saved;
	});

	/// Something built in code pictured whole from the direction from (in its frame), framed to all it draws
	public static string Overview(string file, GameObject model, Vector3 from) => OnBench(file, model, (camera, bounds) => Shoot(camera, bounds, file, model.transform.rotation * from.normalized));

	private static string OnBench(string file, GameObject model, System.Action<Camera, Bounds> shoot)
	{
		if (SceneManager.GetActiveScene().path != ScenePath)
		{
			return $"not done: the open scene is {SceneManager.GetActiveScene().path}, not the bench. Open {ScenePath} first";
		}
		List<GameObject> hidden = HideOthers(model);
		try
		{
			return ShootModel(file, model, model.name, shoot);
		}
		finally
		{
			foreach (GameObject other in hidden)
			{
				other.SetActive(true);
			}
		}
	}

	/// Whatever else stands on the bench (the Model Review window's model) is hidden for a picture, and shown again after
	private static List<GameObject> HideOthers(GameObject keep)
	{
		List<GameObject> hidden = new List<GameObject>();
		foreach (GameObject other in SceneManager.GetActiveScene().GetRootGameObjects())
		{
			if (other != keep && other.activeSelf && other.GetComponentInChildren<Renderer>() && other.name != "Ground")
			{
				other.SetActive(false);
				hidden.Add(other);
			}
		}
		return hidden;
	}

	private static string OnBench(string file, string prefabPath, System.Action<GameObject> setUp, System.Action<Camera, Bounds> shoot)
	{
		if (SceneManager.GetActiveScene().path != ScenePath)
		{
			return $"not done: the open scene is {SceneManager.GetActiveScene().path}, not the bench. Open {ScenePath} first";
		}
		GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
		if (prefab == null)
		{
			return $"no prefab at {prefabPath}";
		}
		List<GameObject> hidden = HideOthers(null);
		GameObject copy = Object.Instantiate(prefab);
		copy.hideFlags = HideFlags.DontSave;
		try
		{
			copy.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
			setUp?.Invoke(copy);
			return ShootModel(file, copy, prefabPath, shoot);
		}
		finally
		{
			Object.DestroyImmediate(copy);
			foreach (GameObject other in hidden)
			{
				other.SetActive(true);
			}
		}
	}

	/// Frames everything a model draws and takes its picture
	private static string ShootModel(string file, GameObject copy, string what, System.Action<Camera, Bounds> shoot)
	{
		Directory.CreateDirectory(Path.GetDirectoryName(file) ?? ".");
		Bounds? all = null;
		foreach (Renderer drawn in copy.GetComponentsInChildren<Renderer>())
		{
			if (all is Bounds b)
			{
				b.Encapsulate(drawn.bounds);
				all = b;
			}
			else
			{
				all = drawn.bounds;
			}
		}
		if (all == null)
		{
			return $"{what} draws nothing";
		}
		shoot(Object.FindFirstObjectByType<Camera>(FindObjectsInactive.Include), all.Value);
		return file;
	}

	private static void Shoot(Camera camera, Bounds bounds, string file) => Shoot(camera, bounds, file, new Vector3(-0.45f, 0.5f, 1f).normalized);

	private static void Shoot(Camera camera, Bounds bounds, string file, Vector3 from)
	{
		float radius = Mathf.Max(0.1f, bounds.extents.magnitude);
		float distance = radius / Mathf.Sin(camera.fieldOfView * 0.5f * Mathf.Deg2Rad) * 0.8f;
		Render(camera, bounds.center + from * distance, Quaternion.LookRotation(-from), distance * 0.02f, distance + radius * 6, file);
	}

	private static void Render(Camera camera, Vector3 position, Quaternion rotation, float near, float far, string file)
	{
		const int Width = 1600, Height = 800;
		camera.transform.position = position;
		camera.transform.rotation = rotation;
		camera.nearClipPlane = near;
		camera.farClipPlane = far;
		camera.scene = SceneManager.GetActiveScene();
		RenderTexture target = new RenderTexture(Width, Height, 24);
		camera.targetTexture = target;
		camera.Render();
		RenderTexture.active = target;
		Texture2D picture = new Texture2D(Width, Height, TextureFormat.RGB24, false);
		picture.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
		picture.Apply();
		RenderTexture.active = null;
		camera.targetTexture = null;
		File.WriteAllBytes(file, picture.EncodeToJPG(85));
		Object.DestroyImmediate(picture);
		Object.DestroyImmediate(target);
	}

	/// The Landscape scene's materials by slot (structure, plants, earth), as the graph library draws its pictures in
	internal static Material[] Materials()
	{
		Material Load(string name) => AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsFolder}/{name}.mat");
		Material[] set = { Load("Landscape Structure"), Load("Landscape Plants"), Load("Landscape Earth") };
		for (int i = 0; i < set.Length; i++)
		{
			if (set[i] == null)
			{
				set[i] = GeometryOutput.DefaultMaterial;
			}
		}

		return set;
	}
}
