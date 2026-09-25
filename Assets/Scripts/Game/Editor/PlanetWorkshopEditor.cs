using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[CustomEditor(typeof(PlanetWorkshop))]
public class PlanetWorkshopEditor : Editor
{
	private const string ScenePath = "Assets/Scenes/PlanetWorkshop.unity";
	private const string SourceScenePath = "Assets/Scenes/RealSolarSystem.unity";

	private static readonly string[] SectionNames = { "Terrain Shape", "Shading", "Ocean", "Atmosphere", "Clouds", "Gas Envelope" };
	private readonly Dictionary<Object, Editor> editors = new();
	private readonly bool[] foldouts = new bool[SectionNames.Length];

	private void OnEnable()
	{
		for (var i = 0; i < foldouts.Length; i++)
		{
			foldouts[i] = EditorPrefs.GetBool("PlanetWorkshop.Section." + i, i == 0);
		}
	}

	private void OnDisable()
	{
		foreach (var editor in editors.Values)
		{
			DestroyImmediate(editor);
		}

		editors.Clear();
	}

	public override void OnInspectorGUI()
	{
		var workshop = (PlanetWorkshop)target;

		if (workshop.systems.Count == 0)
		{
			EditorGUILayout.HelpBox("No solar systems found yet.", MessageType.Info);
			if (GUILayout.Button("Scan Scenes"))
			{
				Rescan(workshop);
			}

			return;
		}

		DrawSelection(workshop);
		EditorGUILayout.Space();

		using (var check = new EditorGUI.ChangeCheckScope())
		{
			DrawDefaultInspector();
			if (check.changed)
			{
				if (!Application.isPlaying && workshop.Generator && workshop.Generator.previewMode != workshop.editModeDetail)
				{
					workshop.Load();
				}

				Repaint(workshop);
			}
		}

		EditorGUILayout.Space();
		DrawSettings(workshop);
	}

	private void DrawSelection(PlanetWorkshop workshop)
	{
		var systemNames = workshop.systems.Select(s => s.name).ToArray();
		var bodyNames = workshop.CurrentSystem?.bodies.Select(b => b.name).ToArray() ?? new string[0];

		EditorGUILayout.LabelField("Selection", EditorStyles.boldLabel);
		var system = Chooser("Solar System", workshop.systemIndex, systemNames, out var systemStep);
		var body = Chooser("Body", workshop.bodyIndex, bodyNames, out var bodyStep);

		if (system != workshop.systemIndex || systemStep != 0)
		{
			Undo.RecordObject(workshop, "Select Solar System");
			workshop.Select(system + systemStep, 0);
			Repaint(workshop);
		}
		else if (body != workshop.bodyIndex || bodyStep != 0)
		{
			Undo.RecordObject(workshop, "Select Body");
			workshop.Select(system, body + bodyStep);
			Repaint(workshop);
		}

		var entry = workshop.Current;
		if (entry != null)
		{
			using (new EditorGUI.DisabledScope(true))
			{
				EditorGUILayout.ObjectField("Body Settings", entry.settings, typeof(CelestialBodySettings), false);
			}

			EditorGUILayout.LabelField(" ", $"{entry.type}, radius {entry.radius:0.#}{(entry.hasRings ? ", rings" : "")}");
			var shared = WorkshopCatalog.SharedWith(workshop.systems, entry);
			if (shared.Count > 0)
			{
				EditorGUILayout.HelpBox("Edits here also change: " + string.Join(", ", shared), MessageType.None);
			}
		}

		using (new EditorGUILayout.HorizontalScope())
		{
			if (GUILayout.Button("Regenerate"))
			{
				workshop.Load();
				Repaint(workshop);
			}

			if (GUILayout.Button("Frame in Scene View") && SceneView.lastActiveSceneView && workshop.planet)
			{
				var radius = workshop.planet.radius;
				SceneView.lastActiveSceneView.LookAt(workshop.planet.transform.position, workshop.viewCamera ? workshop.viewCamera.transform.rotation : Quaternion.identity, radius * 2.2f);
			}

			if (GUILayout.Button("Rescan Scenes"))
			{
				Rescan(workshop);
			}
		}
	}

	private static int Chooser(string label, int index, string[] options, out int step)
	{
		step = 0;
		using (new EditorGUILayout.HorizontalScope())
		{
			index = EditorGUILayout.Popup(label, index, options);
			if (GUILayout.Button("◀", GUILayout.Width(26)))
			{
				step = -1;
			}

			if (GUILayout.Button("▶", GUILayout.Width(26)))
			{
				step = 1;
			}
		}

		return index;
	}

	// The body's settings assets, drawn inline so everything can be tuned from here
	private void DrawSettings(PlanetWorkshop workshop)
	{
		var settings = workshop.Current?.settings;
		if (!settings)
		{
			return;
		}

		EditorGUILayout.LabelField("Body Settings", EditorStyles.boldLabel);
		var shading = settings.shading;
		var gas = shading is GasGiantShading gasShading ? gasShading.gasSettings : null;
		Object[] assets = { settings.shape, shading, shading ? shading.oceanSettings : null, shading ? shading.atmosphereSettings : null, shading ? shading.cloudSettings : null, gas };

		for (var i = 0; i < assets.Length; i++)
		{
			var asset = assets[i];
			if (!asset)
			{
				continue;
			}

			var open = EditorGUILayout.Foldout(foldouts[i], $"{SectionNames[i]}  ({asset.name})", true, EditorStyles.foldoutHeader);
			if (open != foldouts[i])
			{
				foldouts[i] = open;
				EditorPrefs.SetBool("PlanetWorkshop.Section." + i, open);
			}

			if (!open)
			{
				continue;
			}

			using (new EditorGUI.IndentLevelScope())
			using (var check = new EditorGUI.ChangeCheckScope())
			{
				if (GUILayout.Button("Select Asset", EditorStyles.miniButton, GUILayout.Width(90)))
				{
					EditorGUIUtility.PingObject(asset);
				}

				if (!editors.TryGetValue(asset, out var editor) || !editor)
				{
					editor = CreateEditor(asset);
					editors[asset] = editor;
				}

				editor.OnInspectorGUI();
				if (check.changed)
				{
					// Terrain shape and shading need the mesh rebuilt; the other settings are read every frame
					if (i <= 1)
					{
						workshop.RequestRebuild();
					}

					Repaint(workshop);
				}
			}

			EditorGUILayout.Space();
		}
	}

	private static void Rescan(PlanetWorkshop workshop)
	{
		var current = workshop.Current;
		var systemName = workshop.CurrentSystem?.name;
		Undo.RecordObject(workshop, "Rescan Scenes");
		workshop.systems = WorkshopCatalog.Scan();

		// Keep the same body selected if it still exists
		var system = Mathf.Max(0, workshop.systems.FindIndex(s => s.name == systemName));
		var body = current == null || workshop.systems.Count == 0 ? 0 : Mathf.Max(0, workshop.systems[system].bodies.FindIndex(b => b.name == current.name));
		workshop.Select(system, body);
		Repaint(workshop);
	}

	private static void Repaint(PlanetWorkshop workshop)
	{
		EditorUtility.SetDirty(workshop);
		EditorApplication.QueuePlayerLoopUpdate();
		SceneView.RepaintAll();
	}

	// ---------------------------------------------------------------------------------------------------------------
	// Scene builder

	[MenuItem("Tools/Build Planet Workshop Scene")]
	public static void BuildFromMenu()
	{
		Debug.Log(Build());
	}

	/// Builds the workshop scene alongside whatever is open (without touching it), copying the camera, lights and
	/// sky from the Real Solar System scene, then saves and closes it.
	public static string Build()
	{
		var previousActive = EditorSceneManager.GetActiveScene();
		var source = EditorSceneManager.GetSceneByPath(SourceScenePath);
		var openedSource = !source.isLoaded;
		if (openedSource)
		{
			source = EditorSceneManager.OpenScene(SourceScenePath, OpenSceneMode.Additive);
		}

		var roots = source.GetRootGameObjects();
		GameObject Root(string name) => roots.First(r => r.name == name);
		var sourceCamera = Root("Player").transform.Find("Camera").gameObject;
		var sourceSun = roots.SelectMany(r => r.GetComponentsInChildren<CelestialBody>(true)).First(b => b.bodyType == CelestialBody.BodyType.Sun).transform;
		var sourceStars = Root("Stars");
		var spawner = roots.SelectMany(r => r.GetComponentsInChildren<SolarSystemSpawner>(true)).First();

		// Lighting settings belong to the active scene, so read them from the source first
		EditorSceneManager.SetActiveScene(source);
		var skybox = RenderSettings.skybox;
		var ambientMode = RenderSettings.ambientMode;
		var ambientSky = RenderSettings.ambientSkyColor;
		var ambientEquator = RenderSettings.ambientEquatorColor;
		var ambientGround = RenderSettings.ambientGroundColor;
		var ambientIntensity = RenderSettings.ambientIntensity;

		if (System.IO.File.Exists(ScenePath))
		{
			AssetDatabase.DeleteAsset(ScenePath);
		}

		var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
		EditorSceneManager.SetActiveScene(scene);
		RenderSettings.skybox = skybox;
		RenderSettings.ambientMode = ambientMode;
		RenderSettings.ambientSkyColor = ambientSky;
		RenderSettings.ambientEquatorColor = ambientEquator;
		RenderSettings.ambientGroundColor = ambientGround;
		RenderSettings.ambientIntensity = ambientIntensity;

		try
		{
			var camera = Object.Instantiate(sourceCamera);
			camera.name = "Workshop Camera";
			camera.tag = "MainCamera";

			var sun = new GameObject("Sun");
			foreach (var light in sourceSun.GetComponentsInChildren<Light>(true))
			{
				var copy = Object.Instantiate(light.gameObject, sun.transform);
				copy.name = light.name;
			}

			var stars = Object.Instantiate(sourceStars);
			stars.name = sourceStars.name;

			var planetObject = new GameObject("Planet");
			planetObject.layer = sourceSun.gameObject.layer;
			var rb = planetObject.AddComponent<Rigidbody>();
			rb.isKinematic = true;
			rb.useGravity = false;
			var planet = planetObject.AddComponent<CelestialBody>();

			var workshop = new GameObject("Planet Workshop").AddComponent<PlanetWorkshop>();
			workshop.planet = planet;
			workshop.sun = sun.transform;
			workshop.viewCamera = camera.GetComponent<Camera>();
			workshop.resolutionSettings = new CelestialBodyGenerator.ResolutionSettings
			{
				lod0 = spawner.resolutionSettings.lod0,
				lod1 = spawner.resolutionSettings.lod1,
				lod2 = spawner.resolutionSettings.lod2,
				collider = spawner.resolutionSettings.collider
			};
			workshop.referenceRadius = spawner.referenceRadius;
			workshop.maxResolution = spawner.maxResolution;
			workshop.maxColliderResolution = spawner.maxColliderResolution;
			workshop.systems = WorkshopCatalog.Scan();

			var real = Mathf.Max(0, workshop.systems.FindIndex(s => s.name == "RealSolarSystem"));
			var earth = Mathf.Max(0, workshop.systems[real].bodies.FindIndex(b => b.name == "Earth"));
			workshop.Select(real, earth);

			EditorSceneManager.SaveScene(scene, ScenePath);
			var summary = string.Join("; ", workshop.systems.Select(s => $"{s.name}: {string.Join(", ", s.bodies.Select(b => b.name))}"));
			return $"Built {ScenePath}. {summary}";
		}
		finally
		{
			EditorSceneManager.SetActiveScene(previousActive.IsValid() && previousActive.isLoaded ? previousActive : source);
			EditorSceneManager.CloseScene(scene, true);
			if (openedSource)
			{
				EditorSceneManager.CloseScene(source, true);
			}
		}
	}
}
