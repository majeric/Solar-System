using System.Collections.Generic;
using UnityEngine;

/// A stage for tuning one planet at a time. Pick a solar system and one of its bodies, and the workshop loads that
/// body's settings assets (shape, shading, ocean, atmosphere, clouds, gas) onto a single planet in the middle of the
/// scene. The assets are the same ones the solar system scenes use, so every edit made here shows up there too.
///
/// Works in edit mode (terrain regenerates live as settings change; orbit with the Scene view or the view sliders)
/// and in play mode (drag with the right mouse button to orbit, scroll to zoom, [ ] for the previous/next body,
/// PageUp/PageDown for the previous/next system, R to spin the planet, L to toggle sun orbiting, Shift + right-drag
/// or middle-drag to swing the sun around the planet). In the Scene view, the gimbal drawn at the planet while this
/// object is selected turns the sun, and the sun marker can be dragged.
[ExecuteAlways]
public class PlanetWorkshop : MonoBehaviour
{
	[System.Serializable]
	public class BodyEntry
	{
		public string name;
		public CelestialBodySettings settings;
		public float radius;
		public CelestialBody.BodyType type;
		public bool hasRings;
		public Material ringMaterial;
		public Vector2 ringRadius;
		public float ringTilt;
	}

	[System.Serializable]
	public class SystemEntry
	{
		public string name;
		public string scenePath;
		public List<BodyEntry> bodies = new();
	}

	[HideInInspector] public List<SystemEntry> systems = new();
	[HideInInspector] public int systemIndex;
	[HideInInspector] public int bodyIndex;

	[Header("Scene References")]
	public CelestialBody planet;
	public Transform sun;
	public Camera viewCamera;

	[Tooltip("Keep the scene updating in edit mode so clouds, gas and water keep moving")]
	public bool animateInEditMode = true;

	[Header("Terrain Detail")]
	public CelestialBodyGenerator.PreviewMode editModeDetail = CelestialBodyGenerator.PreviewMode.LOD1;
	public CelestialBodyGenerator.ResolutionSettings resolutionSettings = new();
	[Tooltip("Larger bodies get proportionally more terrain resolution, as in the solar system scenes")]
	public float referenceRadius = 200;
	public int maxResolution = 600;
	public int maxColliderResolution = 290;

	[Header("Sun")]
	[Range(-180, 180)] public float sunAngle = 40;
	[Range(-85, 85)] public float sunElevation = 10;
	[Tooltip("Distance of the sun, in planet radii")]
	public float sunDistance = 400;
	[Tooltip("Degrees per second the sun orbits the planet (play mode), to check day, dusk and night")]
	public float sunOrbitSpeed;

	[Header("View")]
	[Range(-180, 180)] public float viewYaw = -20;
	[Range(-89, 89)] public float viewPitch = 12;
	[Tooltip("Distance of the camera from the planet's centre, in planet radii")]
	[Min(1.001f)] public float viewDistance = 3;
	[Tooltip("Degrees per second the planet spins (play mode)")]
	public float spinSpeed;

	private CelestialBodyGenerator generator;
	private int loadedSystem = -1;
	private int loadedBody = -1;
	private float rebuildTime = -1;

	public SystemEntry CurrentSystem => systemIndex >= 0 && systemIndex < systems.Count ? systems[systemIndex] : null;

	public BodyEntry Current
	{
		get
		{
			SystemEntry system = CurrentSystem;
			return system != null && bodyIndex >= 0 && bodyIndex < system.bodies.Count ? system.bodies[bodyIndex] : null;
		}
	}

	/// Switches for the planet's individual render layers (added to the planet if missing)
	public PlanetRenderLayers RenderLayers
	{
		get
		{
			if (!planet)
			{
				return null;
			}

			if (!planet.TryGetComponent(out PlanetRenderLayers layers))
			{
				layers = planet.gameObject.AddComponent<PlanetRenderLayers>();
			}

			return layers;
		}
	}

	public CelestialBodyGenerator Generator
	{
		get
		{
			if (!generator && planet)
			{
				generator = planet.GetComponentInChildren<CelestialBodyGenerator>();
			}

			return generator;
		}
	}

	private void OnEnable()
	{
		loadedSystem = loadedBody = -1;
#if UNITY_EDITOR
		UnityEditor.EditorApplication.update -= EditorTick;
		UnityEditor.EditorApplication.update += EditorTick;
#endif
	}

	private void OnDisable()
	{
#if UNITY_EDITOR
		UnityEditor.EditorApplication.update -= EditorTick;
#endif
	}

#if UNITY_EDITOR
	// Edit mode only runs Update when something changes; keep it ticking so the planet builds after the scene
	// opens, and (optionally) so the effects animate
	private void EditorTick()
	{
		if (Application.isPlaying || !this)
		{
			return;
		}

		bool needsUpdate = systemIndex != loadedSystem || bodyIndex != loadedBody || !Generator || !Generator.GetComponentInChildren<MeshFilter>()?.sharedMesh;
		if (animateInEditMode || needsUpdate)
		{
			UnityEditor.EditorApplication.QueuePlayerLoopUpdate();
			UnityEditor.SceneView.RepaintAll();
		}
	}
#endif

	public void Select(int system, int body)
	{
		if (systems.Count == 0)
		{
			return;
		}

		systemIndex = (system % systems.Count + systems.Count) % systems.Count;
		int count = systems[systemIndex].bodies.Count;
		bodyIndex = count == 0 ? 0 : (body % count + count) % count;
		Load();
	}

	public void Step(int systemDelta, int bodyDelta)
	{
		Select(systemIndex + systemDelta, systemDelta != 0 ? 0 : bodyIndex + bodyDelta);
	}

	/// Puts the selected body's settings onto the planet and regenerates it
	public void Load()
	{
		BodyEntry entry = Current;
		if (entry == null || !planet || !entry.settings)
		{
			return;
		}

		loadedSystem = systemIndex;
		loadedBody = bodyIndex;

		planet.bodyName = entry.name;
		planet.radius = entry.radius;
		planet.bodyType = entry.type;
		planet.gameObject.name = entry.name;

		// Rings travel with the body entry
		PlanetRings rings = planet.GetComponent<PlanetRings>();
		if (entry.hasRings && entry.ringMaterial)
		{
			if (!rings)
			{
				rings = planet.gameObject.AddComponent<PlanetRings>();
			}

			rings.ringMaterial = entry.ringMaterial;
			rings.radiusMinMax = entry.ringRadius;
			rings.tilt = entry.ringTilt;
			rings.enabled = false;
			rings.enabled = true;
		}
		else if (rings)
		{
			DestroyImmediate(rings);
		}

		if (Application.isPlaying)
		{
			// The generator only builds its meshes in Start when playing, so swap in a fresh one
			RebuildGenerator();
		}
		else
		{
			CelestialBodyGenerator gen = EnsureGenerator();
			gen.body = entry.settings;
			gen.previewMode = editModeDetail;
			gen.resolutionSettings = ScaledResolution(entry.radius);
			gen.transform.localScale = Vector3.one * entry.radius;
			gen.Regenerate();
		}

		RefreshEffects();
	}

	/// Play mode: terrain settings only apply when the generator builds, so rebuild shortly after the last change
	public void RequestRebuild()
	{
		if (Application.isPlaying)
		{
			rebuildTime = Time.unscaledTime + 0.3f;
		}
		else if (Generator)
		{
			Generator.Regenerate();
		}
	}

	private void Update()
	{
		if (systems.Count > 0 && (systemIndex != loadedSystem || bodyIndex != loadedBody || !Generator))
		{
			Select(systemIndex, bodyIndex);
		}

		if (Application.isPlaying)
		{
			HandleInput();
			if (rebuildTime > 0 && Time.unscaledTime > rebuildTime)
			{
				rebuildTime = -1;
				RebuildGenerator();
			}

			if (Generator)
			{
				Generator.SetLOD(0);
			}

			sunAngle = Mathf.Repeat(sunAngle + sunOrbitSpeed * Time.deltaTime + 180, 360) - 180;
			if (planet && spinSpeed != 0)
			{
				planet.transform.Rotate(Vector3.up, spinSpeed * Time.deltaTime, Space.Self);
			}
		}

		PlaceSunAndCamera();
	}

	private void HandleInput()
	{
		if (Input.GetKeyDown(KeyCode.RightBracket))
		{
			Step(0, 1);
		}
		if (Input.GetKeyDown(KeyCode.LeftBracket))
		{
			Step(0, -1);
		}
		if (Input.GetKeyDown(KeyCode.PageDown))
		{
			Step(1, 0);
		}
		if (Input.GetKeyDown(KeyCode.PageUp))
		{
			Step(-1, 0);
		}
		if (Input.GetKeyDown(KeyCode.R))
		{
			spinSpeed = spinSpeed == 0 ? 4 : 0;
		}
		if (Input.GetKeyDown(KeyCode.L))
		{
			sunOrbitSpeed = sunOrbitSpeed == 0 ? 20 : 0;
		}

		// Swing the sun around the planet (the lighting angle)
		bool turnSun = Input.GetMouseButton(2) || (Input.GetMouseButton(1) && (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)));
		if (turnSun)
		{
			sunAngle = Mathf.Repeat(sunAngle + Input.GetAxis("Mouse X") * 3 + 180, 360) - 180;
			sunElevation = Mathf.Clamp(sunElevation + Input.GetAxis("Mouse Y") * 3, -85, 85);
		}
		else if (Input.GetMouseButton(1))
		{
			viewYaw = Mathf.Repeat(viewYaw + Input.GetAxis("Mouse X") * 3 + 180, 360) - 180;
			viewPitch = Mathf.Clamp(viewPitch - Input.GetAxis("Mouse Y") * 3, -89, 89);
		}

		// Zoom in proportion to the altitude, so it is as easy to skim the surface as to back away
		float scroll = Input.mouseScrollDelta.y;
		if (scroll != 0)
		{
			float altitude = viewDistance - 1;
			viewDistance = 1 + Mathf.Clamp(altitude * Mathf.Pow(0.9f, scroll), 0.002f, 50);
		}
	}

	private void PlaceSunAndCamera()
	{
		if (!planet)
		{
			return;
		}

		Vector3 centre = planet.transform.position;
		float radius = Mathf.Max(1, planet.radius);

		if (sun)
		{
			Vector3 toSun = Quaternion.Euler(-sunElevation, sunAngle, 0) * Vector3.forward;
			sun.position = centre + toSun * radius * sunDistance;
			sun.rotation = Quaternion.LookRotation(-toSun);
			foreach (Light light in sun.GetComponentsInChildren<Light>())
			{
				if (light.type == LightType.Point)
				{
					light.range = radius * sunDistance * 4;
				}
				else
				{
					light.transform.rotation = Quaternion.LookRotation(-toSun);
				}
			}
		}

		if (viewCamera)
		{
			Vector3 offset = Quaternion.Euler(viewPitch, viewYaw, 0) * Vector3.back * radius * viewDistance;
			viewCamera.transform.position = centre + offset;
			viewCamera.transform.rotation = Quaternion.LookRotation(-offset);
			// Near plane follows the altitude so close-ups aren't clipped and distant views keep depth precision
			float altitude = Mathf.Max(0, (viewDistance - 1) * radius);
			viewCamera.nearClipPlane = Mathf.Clamp(altitude * 0.02f, 0.05f, radius * 0.05f);
			viewCamera.farClipPlane = Mathf.Max(radius * sunDistance * 2, 1e5f);
		}
	}

	private CelestialBodyGenerator EnsureGenerator()
	{
		if (Generator)
		{
			return generator;
		}

		GameObject holder = new GameObject("Body Generator");
		holder.transform.SetParent(planet.transform, false);
		holder.layer = planet.gameObject.layer;
		generator = holder.AddComponent<CelestialBodyGenerator>();
		return generator;
	}

	private void RebuildGenerator()
	{
		BodyEntry entry = Current;
		if (entry == null)
		{
			return;
		}

		if (Generator)
		{
			// Detach first so the replacement isn't mistaken for it before it is destroyed at the end of the frame
			generator.transform.SetParent(null);
			Destroy(generator.gameObject);
			generator = null;
		}

		CelestialBodyGenerator gen = EnsureGenerator();
		gen.resolutionSettings = ScaledResolution(entry.radius);
		gen.transform.localScale = Vector3.one * entry.radius;
		gen.body = entry.settings;
		RefreshEffects();
	}

	private void RefreshEffects()
	{
		CustomPostProcessing postProcessing = viewCamera ? viewCamera.GetComponent<CustomPostProcessing>() : null;
		if (postProcessing && postProcessing.effects != null)
		{
			foreach (PostProcessingEffect effect in postProcessing.effects)
			{
				if (effect is PlanetEffects planetEffects)
				{
					planetEffects.Refresh();
				}
			}
		}
	}

	// Same scaling as SolarSystemSpawner: bigger bodies get proportionally more vertices
	private CelestialBodyGenerator.ResolutionSettings ScaledResolution(float radius)
	{
		float multiplier = referenceRadius > 0 ? Mathf.Clamp(radius / referenceRadius, 1, maxResolution / (float)resolutionSettings.lod0) : 1;
		return new CelestialBodyGenerator.ResolutionSettings
		{
			lod0 = Mathf.RoundToInt(resolutionSettings.lod0 * multiplier),
			lod1 = Mathf.RoundToInt(resolutionSettings.lod1 * multiplier),
			lod2 = Mathf.RoundToInt(resolutionSettings.lod2 * multiplier),
			collider = Mathf.Min(maxColliderResolution, Mathf.RoundToInt(resolutionSettings.collider * multiplier))
		};
	}
}
