using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// Builds RealSolarSystem.unity: our own solar system's planets and best-known moons (16 bodies), made from the
/// bodies of LargeSolarSystem.unity used as templates. Sizes and distances are not to scale; the layout is chosen
/// so every orbit is stable (moons well inside their planet's Hill sphere, planets several mutual Hill radii
/// apart), and initial velocities come from SolarSystemScalerWindow.CircularizeOrbits.
public static class RealSolarSystemBuilder
{
	private const string SourceScene = "Assets/Scenes/LargeSolarSystem.unity";
	private const string ScenePath = "Assets/Scenes/RealSolarSystem.unity";
	private const string AssetRoot = "Assets/Celestial Body/Real Solar System";

	private enum Kind
	{
		Rocky,
		Earth,
		GasGiant
	}

	private class Body
	{
		public string name;
		public string parent; // null = orbits the sun
		public Kind kind;
		public string template; // rocky bodies: which existing moon to copy the shape style from
		public float radius;
		public float gravity;
		public float orbit; // distance from the parent
		public float angle; // position around the parent in the orbital plane, degrees
		public int seed;
		public int craters;
		public Color[] colours; // rocky: primary A, secondary A, primary B, secondary B, steep; gas: gradient
		public Color liquid; // gas giants: colour of the liquid surface
		public float bandCount, bandContrast, swirl;
		public Vector3 atmosphereWavelengths; // zero = no atmosphere
		public float atmosphereStrength, atmosphereScale;
		public bool rings;
	}

	private static Color C(float r, float g, float b) => new(r, g, b);

	private static readonly Body[] Bodies =
	{
		new() { name = "Mercury", kind = Kind.Rocky, template = "Constant Companion", radius = 3000, gravity = 4, orbit = 250000, angle = 20, seed = 101, craters = 700,
			colours = new[] { C(0.55f, 0.52f, 0.5f), C(0.45f, 0.42f, 0.4f), C(0.35f, 0.33f, 0.32f), C(0.28f, 0.26f, 0.25f), C(0.2f, 0.19f, 0.18f) } },
		new() { name = "Venus", kind = Kind.Rocky, template = "Constant Companion", radius = 6000, gravity = 9, orbit = 400000, angle = 140, seed = 202, craters = 40,
			colours = new[] { C(0.93f, 0.85f, 0.62f), C(0.85f, 0.75f, 0.5f), C(0.75f, 0.62f, 0.4f), C(0.65f, 0.52f, 0.32f), C(0.55f, 0.42f, 0.28f) },
			atmosphereWavelengths = new Vector3(560, 590, 820), atmosphereStrength = 30, atmosphereScale = 0.3f },
		new() { name = "Earth", kind = Kind.Earth, radius = 6400, gravity = 10, orbit = 600000, angle = 260 },
		new() { name = "Moon", parent = "Earth", kind = Kind.Rocky, template = "Constant Companion", radius = 1800, gravity = 2, orbit = 12000, angle = 0, seed = 303, craters = 500,
			colours = new[] { C(0.72f, 0.72f, 0.7f), C(0.6f, 0.6f, 0.58f), C(0.35f, 0.35f, 0.35f), C(0.28f, 0.28f, 0.28f), C(0.22f, 0.22f, 0.22f) } },
		new() { name = "Mars", kind = Kind.Rocky, template = "Watchful Eye", radius = 3600, gravity = 4, orbit = 850000, angle = 60, seed = 404, craters = 150,
			colours = new[] { C(0.78f, 0.42f, 0.22f), C(0.68f, 0.32f, 0.16f), C(0.55f, 0.26f, 0.14f), C(0.45f, 0.2f, 0.1f), C(0.32f, 0.16f, 0.1f) },
			atmosphereWavelengths = new Vector3(520, 620, 720), atmosphereStrength = 6, atmosphereScale = 0.12f },
		new() { name = "Jupiter", kind = Kind.GasGiant, radius = 28000, gravity = 12, orbit = 2000000, angle = 190, bandCount = 12, bandContrast = 0.8f, swirl = 0.35f,
			colours = new[] { C(0.45f, 0.3f, 0.2f), C(0.8f, 0.65f, 0.5f), C(0.95f, 0.9f, 0.82f), C(0.7f, 0.45f, 0.3f), C(1f, 0.97f, 0.92f) }, liquid = C(0.35f, 0.22f, 0.12f) },
		new() { name = "Io", parent = "Jupiter", kind = Kind.Rocky, template = "Constant Companion", radius = 1900, gravity = 0.8f, orbit = 42000, angle = 0, seed = 505, craters = 20,
			colours = new[] { C(0.95f, 0.88f, 0.35f), C(0.9f, 0.72f, 0.25f), C(0.85f, 0.5f, 0.15f), C(0.6f, 0.3f, 0.1f), C(0.15f, 0.12f, 0.1f) } },
		new() { name = "Europa", parent = "Jupiter", kind = Kind.Rocky, template = "Constant Companion", radius = 1600, gravity = 0.6f, orbit = 58000, angle = 90, seed = 606, craters = 15,
			colours = new[] { C(0.95f, 0.94f, 0.9f), C(0.88f, 0.85f, 0.8f), C(0.9f, 0.86f, 0.78f), C(0.8f, 0.74f, 0.66f), C(0.55f, 0.35f, 0.25f) } },
		new() { name = "Ganymede", parent = "Jupiter", kind = Kind.Rocky, template = "Watchful Eye", radius = 2600, gravity = 0.6f, orbit = 78000, angle = 180, seed = 707, craters = 250,
			colours = new[] { C(0.62f, 0.58f, 0.52f), C(0.52f, 0.48f, 0.42f), C(0.42f, 0.38f, 0.33f), C(0.35f, 0.31f, 0.27f), C(0.3f, 0.27f, 0.24f) } },
		new() { name = "Callisto", parent = "Jupiter", kind = Kind.Rocky, template = "Constant Companion", radius = 2400, gravity = 0.6f, orbit = 102000, angle = 270, seed = 808, craters = 800,
			colours = new[] { C(0.42f, 0.38f, 0.33f), C(0.35f, 0.31f, 0.27f), C(0.26f, 0.23f, 0.2f), C(0.2f, 0.18f, 0.16f), C(0.5f, 0.48f, 0.45f) } },
		new() { name = "Saturn", kind = Kind.GasGiant, radius = 24000, gravity = 3.5f, orbit = 4600000, angle = 300, bandCount = 10, bandContrast = 0.5f, swirl = 0.25f, rings = true,
			colours = new[] { C(0.6f, 0.5f, 0.3f), C(0.85f, 0.75f, 0.5f), C(0.95f, 0.88f, 0.65f), C(0.8f, 0.7f, 0.45f), C(0.98f, 0.94f, 0.8f) }, liquid = C(0.4f, 0.32f, 0.18f) },
		new() { name = "Titan", parent = "Saturn", kind = Kind.Rocky, template = "Constant Companion", radius = 2600, gravity = 1.5f, orbit = 110000, angle = 45, seed = 909, craters = 20,
			colours = new[] { C(0.8f, 0.6f, 0.3f), C(0.7f, 0.5f, 0.25f), C(0.55f, 0.4f, 0.2f), C(0.45f, 0.32f, 0.16f), C(0.35f, 0.25f, 0.14f) },
			atmosphereWavelengths = new Vector3(520, 620, 820), atmosphereStrength = 35, atmosphereScale = 0.35f },
		new() { name = "Uranus", kind = Kind.GasGiant, radius = 15000, gravity = 4, orbit = 7800000, angle = 100, bandCount = 6, bandContrast = 0.15f, swirl = 0.12f,
			colours = new[] { C(0.45f, 0.75f, 0.8f), C(0.55f, 0.84f, 0.88f), C(0.62f, 0.9f, 0.93f), C(0.7f, 0.93f, 0.95f) }, liquid = C(0.2f, 0.45f, 0.55f) },
		new() { name = "Neptune", kind = Kind.GasGiant, radius = 14500, gravity = 4.5f, orbit = 12500000, angle = 230, bandCount = 8, bandContrast = 0.4f, swirl = 0.3f,
			colours = new[] { C(0.1f, 0.2f, 0.6f), C(0.2f, 0.35f, 0.85f), C(0.4f, 0.55f, 0.95f), C(0.85f, 0.9f, 1f) }, liquid = C(0.05f, 0.12f, 0.4f) },
		new() { name = "Triton", parent = "Neptune", kind = Kind.Rocky, template = "Constant Companion", radius = 1400, gravity = 1, orbit = 60000, angle = 0, seed = 1010, craters = 60,
			colours = new[] { C(0.9f, 0.8f, 0.78f), C(0.85f, 0.7f, 0.68f), C(0.75f, 0.62f, 0.6f), C(0.68f, 0.55f, 0.52f), C(0.55f, 0.45f, 0.42f) } }
	};

	[MenuItem("Tools/Build Real Solar System Scene")]
	public static void BuildFromMenu()
	{
		if (EditorApplication.isPlaying)
		{
			Debug.LogWarning("Stop play mode before building the scene");
			return;
		}

		if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
		{
			return;
		}

		Debug.Log(Build());
	}

	public static string lastReport;

	/// Builds on the next editor update (so a remote call returns immediately); the result lands in lastReport
	public static void BuildDeferred()
	{
		lastReport = null;
		EditorApplication.delayCall += () =>
		{
			try
			{
				lastReport = Build();
			}
			catch (System.Exception e)
			{
				lastReport = "FAILED: " + e;
			}

			Debug.Log(lastReport);
		};
	}

	public static string Build()
	{
		// Rebuilding replaces the previous scene and generated assets
		AssetDatabase.DeleteAsset(ScenePath);
		AssetDatabase.DeleteAsset(AssetRoot);
		AssetDatabase.CopyAsset(SourceScene, ScenePath);
		Scene scene = EditorSceneManager.OpenScene(ScenePath);
		EnsureFolder(AssetRoot);

		Dictionary<string, CelestialBody> existing = new Dictionary<string, CelestialBody>();
		foreach (CelestialBody b in Object.FindObjectsByType<CelestialBody>(FindObjectsSortMode.InstanceID))
		{
			existing[b.name] = b;
		}

		CelestialBody sun = existing["Sun"];
		sun.surfaceGravity = 300;
		sun.RecalculateMass();
		EditorUtility.SetDirty(sun);

		Dictionary<string, CelestialBody> created = new Dictionary<string, CelestialBody>();
		foreach (Body spec in Bodies)
		{
			CelestialBody template = spec.kind switch
			{
				Kind.Earth => existing["Humble Abode"],
				Kind.GasGiant => existing["Sleeping Giant"],
				_ => existing[spec.template]
			};

			CelestialBodySettings settings = spec.kind switch
			{
				Kind.Earth => template.GetComponentInChildren<BodyPlaceholder>(true).bodySettings,
				Kind.GasGiant => MakeGasGiantSettings(spec, template),
				_ => MakeRockySettings(spec, template)
			};

			GameObject go = Object.Instantiate(template.gameObject, template.transform.parent);
			CelestialBody body = go.GetComponent<CelestialBody>();
			body.bodyName = spec.name;
			go.name = spec.name;
			body.bodyType = spec.parent == null ? CelestialBody.BodyType.Planet : CelestialBody.BodyType.Moon;
			body.radius = spec.radius;
			body.surfaceGravity = spec.gravity;
			body.initialVelocity = Vector3.zero;

			Vector3 centre = spec.parent == null ? sun.transform.position : created[spec.parent].transform.position;
			go.transform.position = centre + Quaternion.Euler(0, 0, spec.angle) * Vector3.right * spec.orbit;
			body.RecalculateMass();

			BodyPlaceholder placeholder = go.GetComponentInChildren<BodyPlaceholder>(true);
			placeholder.bodySettings = settings;
			placeholder.material = PreviewMaterial(spec);
			placeholder.transform.localScale = Vector3.one * spec.radius;
			typeof(BodyPlaceholder).GetMethod("OnValidate", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.Invoke(placeholder, null);

			if (spec.rings)
			{
				PlanetRings rings = go.AddComponent<PlanetRings>();
				rings.ringMaterial = RingMaterial();
			}

			created[spec.name] = body;
		}

		// The template bodies are no longer needed
		foreach (KeyValuePair<string, CelestialBody> pair in existing)
		{
			if (pair.Key != "Sun")
			{
				Object.DestroyImmediate(pair.Value.gameObject);
			}
		}

		// Neptune is ~12.5M units from the sun, so the camera must see further than in the source scene
		foreach (Camera cam in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID))
		{
			cam.farClipPlane = 2.5e7f;
		}

		// Start in the pilot seat, in orbit around Earth
		GameSetUp setUp = Object.FindFirstObjectByType<GameSetUp>();
		if (setUp)
		{
			setUp.startCondition = GameSetUp.StartCondition.InOrbit;
			setUp.startBody = created["Earth"];
			EditorUtility.SetDirty(setUp);
		}

		string report = SolarSystemScalerWindow.CircularizeOrbits();
		EditorSceneManager.MarkSceneDirty(scene);
		EditorSceneManager.SaveScene(scene);
		AssetDatabase.SaveAssets();
		return $"Built {ScenePath} with {created.Count + 1} bodies.\n{report}";
	}

	private static CelestialBodySettings MakeRockySettings(Body spec, CelestialBody template)
	{
		string dir = EnsureFolder($"{AssetRoot}/{spec.name}");
		CelestialBodySettings source = template.GetComponentInChildren<BodyPlaceholder>(true).bodySettings;
		AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(source.shape), $"{dir}/Shape.asset");
		AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(source.shading), $"{dir}/Shading.asset");
		MoonShape shape = AssetDatabase.LoadAssetAtPath<MoonShape>($"{dir}/Shape.asset");
		MoonShading shading = AssetDatabase.LoadAssetAtPath<MoonShading>($"{dir}/Shading.asset");

		// Unique terrain from the seed (it offsets the noise and places the craters), with a chosen crater count
		shape.randomize = false;
		shape.seed = spec.seed;
		shape.craterSettings.numCraters = spec.craters;
		EditorUtility.SetDirty(shape);

		shading.randomize = false;
		shading.seed = spec.seed;
		shading.primaryColA = spec.colours[0];
		shading.secondaryColA = spec.colours[1];
		shading.primaryColB = spec.colours[2];
		shading.secondaryColB = spec.colours[3];
		shading.steepCol = spec.colours[4];
		shading.hasOcean = false;
		shading.hasAtmosphere = spec.atmosphereWavelengths != Vector3.zero;
		if (shading.hasAtmosphere)
		{
			AtmosphereSettings atmosphere = Object.Instantiate(AssetDatabase.LoadAssetAtPath<AtmosphereSettings>("Assets/Celestial Body/Solar System/Humble Abode/Atmosphere.asset"));
			atmosphere.wavelengths = spec.atmosphereWavelengths;
			atmosphere.scatteringStrength = spec.atmosphereStrength;
			atmosphere.atmosphereScale = spec.atmosphereScale;
			AssetDatabase.CreateAsset(atmosphere, $"{dir}/Atmosphere.asset");
			shading.atmosphereSettings = atmosphere;
		}

		shading.cloudSettings = Clouds(spec);
		EditorUtility.SetDirty(shading);
		return SettingsHolder(dir, spec.name, shape, shading);
	}

	private static CelestialBodySettings MakeGasGiantSettings(Body spec, CelestialBody template)
	{
		string dir = EnsureFolder($"{AssetRoot}/{spec.name}");
		CelestialBodySettings source = template.GetComponentInChildren<BodyPlaceholder>(true).bodySettings;
		GasGiantShading sourceShading = (GasGiantShading)source.shading;

		GasGiantSettings gas = Object.Instantiate(sourceShading.gasSettings);
		GradientColorKey[] keys = new GradientColorKey[spec.colours.Length];
		for (int i = 0; i < keys.Length; i++)
		{
			keys[i] = new GradientColorKey(spec.colours[i], i / (keys.Length - 1f));
		}

		gas.colours = new Gradient();
		gas.colours.SetKeys(keys, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, 1) });
		gas.hazeColour = spec.colours[spec.colours.Length / 2];
		gas.bandCount = spec.bandCount;
		gas.bandContrast = spec.bandContrast;
		gas.swirlStrength = spec.swirl;
		// Thicker than the Sleeping Giant's, so the liquid below only shows in the darkest gaps
		gas.density = 120;
		if (spec.name == "Jupiter")
		{
			// Jupiter's belts, filaments and storms come from the baked flow simulation (GasFlowBake.compute)
			gas.useFlowBake = true;
			gas.flowCompute = AssetDatabase.LoadAssetAtPath<ComputeShader>("Assets/Scripts/Celestial/Shaders/Compute/Other/GasFlowBake.compute");
			gas.flowResolution = 1024;
			gas.flowSupersample = 2;
			gas.flowJetStrength = 1.6f;
			gas.turbulenceStrength = 0.55f;
			gas.turbulenceEvolution = 1.2f;
			gas.colourNoise = 0.1f;
			gas.fineFlowStrength = 0;
		}

		AssetDatabase.CreateAsset(gas, $"{dir}/Gas.asset");

		OceanSettings liquid = Object.Instantiate(sourceShading.oceanSettings);
		liquid.colA = spec.liquid;
		liquid.colB = Color.Lerp(spec.liquid, Color.white, 0.25f);
		AssetDatabase.CreateAsset(liquid, $"{dir}/Liquid.asset");

		GasGiantShading shading = Object.Instantiate(sourceShading);
		shading.gasSettings = gas;
		shading.oceanSettings = liquid;
		shading.cloudSettings = Clouds(spec);
		AssetDatabase.CreateAsset(shading, $"{dir}/Shading.asset");

		// The core shape is the same for every gas giant
		CelestialBodySettings holder = SettingsHolder(dir, spec.name, source.shape, shading);
		// Cloud layers over a liquid core, in the planet's own colours (see LayeredGasGiantDesign)
		LayeredGasGiantDesign.Apply(holder, dir, spec.name);
		return holder;
	}

	// Cloud presets (Assets/Celestial Body/Clouds) for the bodies that have them; Earth's come with its shading
	private static CloudSettings Clouds(Body spec)
	{
		string preset = spec.kind == Kind.GasGiant ? spec.name == "Jupiter" ? "Jupiter Clouds" : "Gas Giant Clouds" : spec.name switch
		{
			"Venus" => "Venus Clouds",
			"Mars" => "Mars Clouds",
			"Titan" => "Titan Clouds",
			_ => null
		};

		return preset == null ? null : AssetDatabase.LoadAssetAtPath<CloudSettings>($"Assets/Celestial Body/Clouds/{preset}.asset");
	}

	private static CelestialBodySettings SettingsHolder(string dir, string name, CelestialBodyShape shape, CelestialBodyShading shading)
	{
		CelestialBodySettings settings = ScriptableObject.CreateInstance<CelestialBodySettings>();
		settings.shape = shape;
		settings.shading = shading;
		AssetDatabase.CreateAsset(settings, $"{dir}/{name}.asset");
		return settings;
	}

	// Plain material for the editor preview sphere; its colour also tints the body's orbit line
	private static Material PreviewMaterial(Body spec)
	{
		string dir = EnsureFolder($"{AssetRoot}/{spec.name}");
		Color colour = spec.kind == Kind.Earth ? C(0.3f, 0.55f, 0.9f) : spec.colours[spec.colours.Length / 2];
		Material material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = colour };
		AssetDatabase.CreateAsset(material, $"{dir}/Preview.mat");
		return material;
	}

	private static Material RingMaterial()
	{
		string path = $"{AssetRoot}/Saturn/Rings.mat";
		Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
		if (material == null)
		{
			material = new Material(Shader.Find("Celestial/Planet Rings"));
			AssetDatabase.CreateAsset(material, path);
		}

		return material;
	}

	private static string EnsureFolder(string path)
	{
		if (!AssetDatabase.IsValidFolder(path))
		{
			string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
			EnsureFolder(parent);
			AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
		}

		return path;
	}
}
