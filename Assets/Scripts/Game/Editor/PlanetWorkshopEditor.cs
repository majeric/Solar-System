using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

[CustomEditor(typeof(PlanetWorkshop))]
public class PlanetWorkshopEditor : Editor
{
	private const string ScenePath = "Assets/Scenes/PlanetWorkshop.unity";
	private const string SourceScenePath = "Assets/Scenes/RealSolarSystem.unity";

	private readonly Dictionary<Object, Editor> editors = new();
	private readonly Dictionary<string, bool> foldouts = new();

	private void OnDisable()
	{
		foreach (Editor editor in editors.Values)
		{
			DestroyImmediate(editor);
		}

		editors.Clear();
	}

	public override void OnInspectorGUI()
	{
		PlanetWorkshop workshop = (PlanetWorkshop)target;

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

		using (EditorGUI.ChangeCheckScope check = new EditorGUI.ChangeCheckScope())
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
		DrawRenderLayers(workshop);
		EditorGUILayout.Space();
		DrawCore(workshop);
		EditorGUILayout.Space();
		DrawCloudColours(workshop);
		EditorGUILayout.Space();
		DrawAtmosphere(workshop);
		EditorGUILayout.Space();
		DrawSettings(workshop);
	}

	// The atmosphere's scattering: its colours (wavelengths), strength and extent
	private void DrawAtmosphere(PlanetWorkshop workshop)
	{
		CelestialBodyShading shading = workshop.Current?.settings ? workshop.Current.settings.shading : null;
		if (!shading || !shading.hasAtmosphere || !shading.atmosphereSettings)
		{
			return;
		}

		AtmosphereSettings atmosphere = shading.atmosphereSettings;
		EditorGUILayout.LabelField("Atmosphere", EditorStyles.boldLabel);
		using (new EditorGUI.IndentLevelScope())
		using (EditorGUI.ChangeCheckScope check = new EditorGUI.ChangeCheckScope())
		{
			EditorGUILayout.LabelField("Scattering wavelengths (nm): shorter scatters more, so it tints the glow", EditorStyles.miniLabel);
			float red = EditorGUILayout.Slider("Red", atmosphere.wavelengths.x, 380, 900);
			float green = EditorGUILayout.Slider("Green", atmosphere.wavelengths.y, 380, 900);
			float blue = EditorGUILayout.Slider("Blue", atmosphere.wavelengths.z, 380, 900);
			float strength = EditorGUILayout.Slider("Scattering Strength", atmosphere.scatteringStrength, 0, 100);
			float intensity = EditorGUILayout.Slider("Intensity", atmosphere.intensity, 0, 5);
			float falloff = EditorGUILayout.Slider("Density Falloff", atmosphere.densityFalloff, 0, 20);
			float top = EditorGUILayout.Slider("Radius (R)", atmosphere.AtmosphereRadius01, atmosphere.baseRadius + 0.01f, 3);
			float baseRadius = EditorGUILayout.Slider("Base (R)", atmosphere.baseRadius, 0.1f, 1);
			float floor = EditorGUILayout.Slider("Floor (R)", atmosphere.floorRadius, 0, 1.5f);
			if (check.changed)
			{
				Undo.RecordObject(atmosphere, "Atmosphere");
				atmosphere.wavelengths = new Vector3(red, green, blue);
				atmosphere.scatteringStrength = strength;
				atmosphere.intensity = intensity;
				atmosphere.densityFalloff = falloff;
				atmosphere.baseRadius = baseRadius;
				atmosphere.atmosphereScale = Mathf.Max(0.01f, top / baseRadius - 1);
				atmosphere.floorRadius = floor;
				atmosphere.MarkChanged();
				EditorUtility.SetDirty(atmosphere);
				Repaint(workshop);
			}

			// How much each cloud layer's sunlight is coloured by the atmosphere
			CloudSettings[] layers = shading.CloudLayers;
			foreach (CloudSettings layer in layers)
			{
				using (EditorGUI.ChangeCheckScope layerCheck = new EditorGUI.ChangeCheckScope())
				{
					float influence = EditorGUILayout.Slider($"Tints {layer.name}", layer.atmosphereInfluence, 0, 1);
					if (layerCheck.changed)
					{
						Undo.RecordObject(layer, "Atmosphere influence");
						layer.atmosphereInfluence = influence;
						EditorUtility.SetDirty(layer);
						Repaint(workshop);
					}
				}
			}
		}
	}

	// A gas giant's liquid core: its size, colours and how murky and dark it gets with depth
	private void DrawCore(PlanetWorkshop workshop)
	{
		CelestialBodySettings settings = workshop.Current?.settings;
		CelestialBodyShading shading = settings ? settings.shading : null;
		if (!(shading is GasGiantShading) || !shading.hasOcean || !shading.oceanSettings || !(settings.shape is GasGiantShape shape))
		{
			return;
		}

		OceanSettings ocean = shading.oceanSettings;
		EditorGUILayout.LabelField("Core", EditorStyles.boldLabel);
		using (new EditorGUI.IndentLevelScope())
		using (EditorGUI.ChangeCheckScope check = new EditorGUI.ChangeCheckScope())
		{
			// The liquid's radius is set by the ocean level, between the core mesh and the body radius
			float minRadius = shape.coreHeight;
			float radius = Mathf.Lerp(minRadius, 1, shading.oceanLevel);
			radius = EditorGUILayout.Slider("Radius (R)", radius, minRadius, 1);
			Color surface = EditorGUILayout.ColorField("Surface Colour", ocean.colA);
			Color deep = EditorGUILayout.ColorField("Deep Colour", ocean.colB);
			float murk = EditorGUILayout.Slider("Murk", ocean.depthMultiplier, 0, 100);
			float opacity = EditorGUILayout.Slider("Opacity", ocean.alphaMultiplier, 0, 200);
			float darkening = EditorGUILayout.Slider("Depth Darkening", ocean.depthDarkening, 0, 50);
			if (check.changed)
			{
				Undo.RecordObjects(new Object[] { shading, ocean }, "Core");
				shading.oceanLevel = Mathf.InverseLerp(minRadius, 1, radius);
				ocean.colA = surface;
				ocean.colB = deep;
				ocean.depthMultiplier = murk;
				ocean.alphaMultiplier = opacity;
				ocean.depthDarkening = darkening;
				EditorUtility.SetDirty(shading);
				EditorUtility.SetDirty(ocean);
				Repaint(workshop);
			}
		}
	}

	// Each cloud layer's height, thickness, and the colour and opacity of its clouds and haze, together in one place
	private void DrawCloudColours(PlanetWorkshop workshop)
	{
		CelestialBodyShading shading = workshop.Current?.settings ? workshop.Current.settings.shading : null;
		CloudSettings[] layers = shading ? shading.CloudLayers : null;
		if (layers == null || layers.Length == 0)
		{
			return;
		}

		EditorGUILayout.LabelField("Cloud Layers", EditorStyles.boldLabel);
		foreach (CloudSettings layer in layers)
		{
			EditorGUILayout.LabelField($"{layer.name}  ({layer.shellRadius.x:0.00}–{layer.shellRadius.y:0.00} R)", EditorStyles.miniBoldLabel);
			using (new EditorGUI.IndentLevelScope())
			using (EditorGUI.ChangeCheckScope check = new EditorGUI.ChangeCheckScope())
			{
				float layerBase = EditorGUILayout.Slider("Base (R)", layer.shellRadius.x, 0.3f, 1.5f);
				float thickness = EditorGUILayout.Slider("Thickness (R)", layer.shellRadius.y - layer.shellRadius.x, 0.005f, 0.5f);
				Color cloudColour = EditorGUILayout.ColorField("Cloud Colour", layer.colour);
				float cloudDensity = EditorGUILayout.Slider("Cloud Density", layer.densityMultiplier, 0, 30);
				Color hazeColour = EditorGUILayout.ColorField("Haze Colour", layer.hazeColour);
				float hazeDensity = EditorGUILayout.Slider("Haze Density", layer.hazeOpticalDepth, 0, 10);
				if (check.changed)
				{
					Undo.RecordObject(layer, "Cloud Layers");
					layer.shellRadius = new Vector2(layerBase, layerBase + thickness);
					layer.colour = cloudColour;
					layer.densityMultiplier = cloudDensity;
					layer.hazeColour = hazeColour;
					layer.hazeOpticalDepth = hazeDensity;
					EditorUtility.SetDirty(layer);
					Repaint(workshop);
				}
			}
		}
	}

	// Switch the parts of the planet's rendering on and off, to look at each on its own
	private void DrawRenderLayers(PlanetWorkshop workshop)
	{
		PlanetRenderLayers layers = workshop.RenderLayers;
		CelestialBodyShading shading = workshop.Current?.settings ? workshop.Current.settings.shading : null;
		if (!layers || !shading)
		{
			return;
		}

		EditorGUILayout.LabelField("Render Layers", EditorStyles.boldLabel);
		using (EditorGUI.ChangeCheckScope check = new EditorGUI.ChangeCheckScope())
		{
			Undo.RecordObject(layers, "Render Layers");
			bool gasGiant = shading is GasGiantShading;
			layers.surface = EditorGUILayout.Toggle(gasGiant ? "Core" : "Surface", layers.surface);
			if (shading.hasOcean)
			{
				layers.liquid = EditorGUILayout.Toggle(gasGiant ? "Liquid" : "Ocean", layers.liquid);
			}

			if (gasGiant)
			{
				layers.gas = EditorGUILayout.Toggle("Gas Envelope", layers.gas);
			}

			CloudSettings[] clouds = shading.CloudLayers;
			if (clouds.Length > 0)
			{
				layers.clouds = EditorGUILayout.Toggle("Clouds", layers.clouds);
				if (layers.cloudLayers == null || layers.cloudLayers.Length < 4)
				{
					layers.cloudLayers = new[] { true, true, true, true };
				}

				using (new EditorGUI.DisabledScope(!layers.clouds))
				using (new EditorGUI.IndentLevelScope())
				{
					for (int i = 0; i < clouds.Length; i++)
					{
						layers.cloudLayers[i] = EditorGUILayout.Toggle(clouds[i].name, layers.cloudLayers[i]);
					}
				}
			}

			if (shading.hasAtmosphere && shading.atmosphereSettings)
			{
				layers.atmosphere = EditorGUILayout.Toggle("Atmosphere", layers.atmosphere);
			}

			if (workshop.Current.hasRings)
			{
				layers.rings = EditorGUILayout.Toggle("Rings", layers.rings);
			}

			if (GUILayout.Button("Show All", EditorStyles.miniButton, GUILayout.Width(80)))
			{
				layers.surface = layers.liquid = layers.gas = layers.clouds = layers.atmosphere = layers.rings = true;
				layers.cloudLayers = new[] { true, true, true, true };
			}

			if (check.changed)
			{
				EditorUtility.SetDirty(layers);
				Repaint(workshop);
			}
		}
	}

	private void DrawSelection(PlanetWorkshop workshop)
	{
		string[] systemNames = workshop.systems.Select(s => s.name).ToArray();
		string[] bodyNames = workshop.CurrentSystem?.bodies.Select(b => b.name).ToArray() ?? new string[0];

		EditorGUILayout.LabelField("Selection", EditorStyles.boldLabel);
		int system = Chooser("Solar System", workshop.systemIndex, systemNames, out int systemStep);
		int body = Chooser("Body", workshop.bodyIndex, bodyNames, out int bodyStep);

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

		PlanetWorkshop.BodyEntry entry = workshop.Current;
		if (entry != null)
		{
			using (new EditorGUI.DisabledScope(true))
			{
				EditorGUILayout.ObjectField("Body Settings", entry.settings, typeof(CelestialBodySettings), false);
			}

			EditorGUILayout.LabelField(" ", $"{entry.type}, radius {entry.radius:0.#}{(entry.hasRings ? ", rings" : "")}");
			List<string> shared = WorkshopCatalog.SharedWith(workshop.systems, entry);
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
				float radius = workshop.planet.radius;
				SceneView.lastActiveSceneView.LookAt(workshop.planet.transform.position, workshop.viewCamera ? workshop.viewCamera.transform.rotation : Quaternion.identity, radius * 2.2f);
			}

			if (GUILayout.Button("Rescan Scenes"))
			{
				Rescan(workshop);
			}
		}

		// The layout bake of the body on the stand, where it has one (Humble Abode): a map on the globe, cells to pick
		if (entry != null)
		{
			WorkshopBakeOverlay.Inspector(workshop.planet, entry.name);
		}
		else
		{
			WorkshopBakeOverlay.Hide();
		}
	}

	// Lighting gimbal in the Scene view: rotation rings at the planet's centre turn the sun around the planet, and
	// the sun marker can be dragged directly
	private void OnSceneGUI()
	{
		PlanetWorkshop workshop = (PlanetWorkshop)target;
		if (!workshop.planet)
		{
			return;
		}

		// (picking the bake's cells takes the clicks the sun's gimbal would)
		if (workshop.Current != null && WorkshopBakeOverlay.OnScene(workshop.planet, workshop.Current.name))
		{
			return;
		}

		Vector3 centre = workshop.planet.transform.position;
		float radius = Mathf.Max(1, workshop.planet.radius);
		Quaternion rotation = Quaternion.Euler(-workshop.sunElevation, workshop.sunAngle, 0);
		Vector3 toSun = rotation * Vector3.forward;
		Vector3 markerPosition = centre + toSun * radius * 1.6f;

		// Direction indicator
		Handles.color = new Color(1, 0.85f, 0.3f);
		Handles.DrawDottedLine(centre + toSun * radius, markerPosition, 4);
		Handles.Label(markerPosition, "  Sun");

		using (EditorGUI.ChangeCheckScope check = new EditorGUI.ChangeCheckScope())
		{
			// Gimbal rings sized to the planet, so they sit around it rather than hidden at its centre
			float gimbalScale = radius * 1.25f / HandleUtility.GetHandleSize(centre);
			Matrix4x4 matrix = Handles.matrix;
			Handles.matrix = Matrix4x4.TRS(centre, Quaternion.identity, Vector3.one * gimbalScale);
			Quaternion newRotation = Handles.RotationHandle(rotation, Vector3.zero);
			Handles.matrix = matrix;

			float markerSize = HandleUtility.GetHandleSize(markerPosition) * 0.25f;
			Vector3 dragged = Handles.FreeMoveHandle(markerPosition, markerSize, Vector3.zero, Handles.SphereHandleCap);

			if (check.changed)
			{
				Vector3 direction = newRotation * Vector3.forward;
				if ((dragged - markerPosition).sqrMagnitude > 1e-6f)
				{
					direction = (dragged - centre).normalized;
				}

				Undo.RecordObject(workshop, "Move Sun");
				workshop.sunAngle = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
				workshop.sunElevation = Mathf.Clamp(Mathf.Asin(Mathf.Clamp(direction.y, -1, 1)) * Mathf.Rad2Deg, -85, 85);
				Repaint(workshop);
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
		CelestialBodySettings settings = workshop.Current?.settings;
		if (!settings)
		{
			return;
		}

		EditorGUILayout.LabelField("Body Settings", EditorStyles.boldLabel);
		CelestialBodyShading shading = settings.shading;
		GasGiantSettings gas = shading is GasGiantShading gasShading ? gasShading.gasSettings : null;
		List<(string name, Object asset)> sections = new List<(string name, Object asset)>
		{
			("Terrain Shape", settings.shape),
			("Shading", shading),
			("Ocean", shading ? shading.oceanSettings : null),
			("Atmosphere", shading ? shading.atmosphereSettings : null),
			("Clouds", shading ? shading.cloudSettings : null)
		};
		if (shading && shading.extraCloudLayers != null)
		{
			for (int layer = 0; layer < shading.extraCloudLayers.Length; layer++)
			{
				sections.Add(($"Cloud Layer {layer + 2}", shading.extraCloudLayers[layer]));
			}
		}

		sections.Add(("Gas Envelope", gas));

		for (int i = 0; i < sections.Count; i++)
		{
			(string name, Object asset) = sections[i];
			if (!asset)
			{
				continue;
			}

			if (!foldouts.TryGetValue(name, out bool wasOpen))
			{
				wasOpen = EditorPrefs.GetBool("PlanetWorkshop.Section." + name, i == 0);
			}

			bool open = EditorGUILayout.Foldout(wasOpen, $"{name}  ({asset.name})", true, EditorStyles.foldoutHeader);
			if (open != wasOpen)
			{
				EditorPrefs.SetBool("PlanetWorkshop.Section." + name, open);
			}

			foldouts[name] = open;

			if (!open)
			{
				continue;
			}

			using (new EditorGUI.IndentLevelScope())
			using (EditorGUI.ChangeCheckScope check = new EditorGUI.ChangeCheckScope())
			{
				if (GUILayout.Button("Select Asset", EditorStyles.miniButton, GUILayout.Width(90)))
				{
					EditorGUIUtility.PingObject(asset);
				}

				if (!editors.TryGetValue(asset, out Editor editor) || !editor)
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
		PlanetWorkshop.BodyEntry current = workshop.Current;
		string systemName = workshop.CurrentSystem?.name;
		Undo.RecordObject(workshop, "Rescan Scenes");

		// Systems with no scene behind them were put together by hand in the inspector, so a rescan keeps them
		List<PlanetWorkshop.SystemEntry> handMade = workshop.systems.Where(s => string.IsNullOrEmpty(s.scenePath)).ToList();
		workshop.systems = WorkshopCatalog.Scan();
		workshop.systems.AddRange(handMade);

		// Keep the same body selected if it still exists
		int system = Mathf.Max(0, workshop.systems.FindIndex(s => s.name == systemName));
		int body = current == null || workshop.systems.Count == 0 ? 0 : Mathf.Max(0, workshop.systems[system].bodies.FindIndex(b => b.name == current.name));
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
		Scene previousActive = SceneManager.GetActiveScene();
		Scene source = SceneManager.GetSceneByPath(SourceScenePath);
		bool openedSource = !source.isLoaded;
		if (openedSource)
		{
			source = EditorSceneManager.OpenScene(SourceScenePath, OpenSceneMode.Additive);
		}

		GameObject[] roots = source.GetRootGameObjects();
		GameObject Root(string name) => roots.First(r => r.name == name);
		GameObject sourceCamera = Root("Player").transform.Find("Camera").gameObject;
		Transform sourceSun = roots.SelectMany(r => r.GetComponentsInChildren<CelestialBody>(true)).First(b => b.bodyType == CelestialBody.BodyType.Sun).transform;
		GameObject sourceStars = Root("Stars");
		SolarSystemSpawner spawner = roots.SelectMany(r => r.GetComponentsInChildren<SolarSystemSpawner>(true)).First();

		// Lighting settings belong to the active scene, so read them from the source first
		SceneManager.SetActiveScene(source);
		Material skybox = RenderSettings.skybox;
		AmbientMode ambientMode = RenderSettings.ambientMode;
		Color ambientSky = RenderSettings.ambientSkyColor;
		Color ambientEquator = RenderSettings.ambientEquatorColor;
		Color ambientGround = RenderSettings.ambientGroundColor;
		float ambientIntensity = RenderSettings.ambientIntensity;

		if (System.IO.File.Exists(ScenePath))
		{
			AssetDatabase.DeleteAsset(ScenePath);
		}

		Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
		SceneManager.SetActiveScene(scene);
		RenderSettings.skybox = skybox;
		RenderSettings.ambientMode = ambientMode;
		RenderSettings.ambientSkyColor = ambientSky;
		RenderSettings.ambientEquatorColor = ambientEquator;
		RenderSettings.ambientGroundColor = ambientGround;
		RenderSettings.ambientIntensity = ambientIntensity;

		try
		{
			GameObject camera = Instantiate(sourceCamera);
			camera.name = "Workshop Camera";
			camera.tag = "MainCamera";

			GameObject sun = new GameObject("Sun");
			foreach (Light light in sourceSun.GetComponentsInChildren<Light>(true))
			{
				GameObject copy = Instantiate(light.gameObject, sun.transform);
				copy.name = light.name;
			}

			GameObject stars = Instantiate(sourceStars);
			stars.name = sourceStars.name;

			GameObject planetObject = new GameObject("Planet");
			// A planet's layer, not the sun's: the sun's two lights leave their own layer out, so a planet standing on it
			// is unlit and draws black
			CelestialBody sourcePlanet = roots.SelectMany(r => r.GetComponentsInChildren<CelestialBody>(true)).First(b => b.bodyType != CelestialBody.BodyType.Sun);
			planetObject.layer = sourcePlanet.gameObject.layer;
			Rigidbody rb = planetObject.AddComponent<Rigidbody>();
			rb.isKinematic = true;
			rb.useGravity = false;
			CelestialBody planet = planetObject.AddComponent<CelestialBody>();

			PlanetWorkshop workshop = new GameObject("Planet Workshop").AddComponent<PlanetWorkshop>();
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

			int real = Mathf.Max(0, workshop.systems.FindIndex(s => s.name == "RealSolarSystem"));
			int earth = Mathf.Max(0, workshop.systems[real].bodies.FindIndex(b => b.name == "Earth"));
			workshop.Select(real, earth);

			EditorSceneManager.SaveScene(scene, ScenePath);
			string summary = string.Join("; ", workshop.systems.Select(s => $"{s.name}: {string.Join(", ", s.bodies.Select(b => b.name))}"));
			return $"Built {ScenePath}. {summary}";
		}
		finally
		{
			SceneManager.SetActiveScene(previousActive.IsValid() && previousActive.isLoaded ? previousActive : source);
			EditorSceneManager.CloseScene(scene, true);
			if (openedSource)
			{
				EditorSceneManager.CloseScene(source, true);
			}
		}
	}
}
