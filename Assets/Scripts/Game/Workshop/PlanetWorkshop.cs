using System.Collections.Generic;
using UnityEngine;

/// A stage for tuning one planet at a time. Pick a solar system and one of its bodies, and the workshop loads that
/// body's settings assets (shape, shading, ocean, atmosphere, clouds, gas) onto a single planet in the middle of the
/// scene. The assets are the same ones the solar system scenes use, so every edit made here shows up there too.
///
/// Works in edit mode (terrain regenerates live as settings change; orbit with the Scene view or the view sliders)
/// and in play mode: drag with either mouse button to turn the planet, W A S D to turn it from the keyboard, Q and E
/// to pull out and push in, the wheel to zoom, Shift to do all of that faster, [ ] for the previous/next body (or a
/// click in the list on the right), PageUp/PageDown for the previous/next system, R to spin the planet, L to toggle
/// sun orbiting, middle-drag or Shift + right-drag to swing the sun around the planet, and H to hide the key list.
/// In the Scene view, the gimbal drawn at the planet while this object is selected turns the sun, and the sun
/// marker can be dragged.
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

		/// How this system's scene builds its bodies' terrain (its SolarSystemSpawner's settings), as the catalogue last read it
		public SolarSystemSpawner.Detail detail = new();
	}

	/// A system's terrain settings read afresh from its scene's file, by its path: set by the editor (WorkshopCatalog), so
	/// the workshop builds a body as its scene would today, not as it stood when the catalogue was last scanned
	public static System.Func<string, SolarSystemSpawner.Detail> DetailOf;

	[HideInInspector] public List<SystemEntry> systems = new();
	[HideInInspector] public int systemIndex;
	[HideInInspector] public int bodyIndex;

	[Header("Scene References")]
	[Tooltip("The planet on the stand. It must stand on the celestial bodies' layer (10), the one the sun's " +
		"lights reach: on the sun's own layer (11) nothing on it is lit at all, and the land draws black under the haze")]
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
	[Tooltip("The sun stands over whatever the view is over, so the ground looked at is always in daylight. Off, and while the sun goes round (L), the sun stays where Sun Angle and Sun Elevation put it")]
	public bool sunFollowsView = true;
	[Tooltip("How far from straight overhead the following sun stands (degrees): some slant, so the land's shape and the buildings show")]
	[Range(0, 85)] public float sunFollowTilt = 35;
	[Tooltip("Which way from the ground looked at the following sun stands, clockwise from north (degrees): 90 is east")]
	[Range(-180, 180)] public float sunFollowBearing = 90;

	[Header("View")]
	[Range(-180, 180)] public float viewYaw = -20;
	[Range(-89, 89)] public float viewPitch = 12;
	[Tooltip("Height of the camera above the ground under it, in planet radii (1 is standing on it)")]
	[Min(1f)] public float viewDistance = 3;
	[Tooltip("Degrees per second the planet spins (play mode)")]
	public float spinSpeed;

	[Header("Controls (play mode)")]
	[Tooltip("Degrees per second W A S D turn the planet")]
	public float keyTurnSpeed = 50;
	[Tooltip("Zoom steps per second Q and E take, a step being one notch of the wheel")]
	public float keyZoomSpeed = 6;
	[Tooltip("How much faster Shift makes turning and zooming")]
	public float shiftMultiplier = 5;
	[Tooltip("Metres per second on foot in the explorer view (F in play mode). Shift makes it faster, and so does height off the ground")]
	public float walkSpeed = 8;
	[Tooltip("Show the keys and the list of bodies over the view")]
	public bool showOverlay = true;
	[Tooltip("Stream the wild, the settlements and the ruins round the view while Humble Abode is on the stand")]
	public bool decorations = true;
	[Tooltip("Fair Weather's prototype library: the plants the wild and the settlements draw. Without it the wild switches itself off and no settlement is built")]
	public FairWeather.InstancePrototypes wildPrototypes;

	private CelestialBodyGenerator generator;
	private int loadedSystem = -1;
	private int loadedBody = -1;
	private float rebuildTime = -1;
	private Vector2 keyTurn;
	private Vector2 keyTurnEase;
	private float keyZoom;
	private float keyZoomEase;
	private GUIStyle panelStyle;
	private GUIStyle textStyle;
	private GUIStyle bodyStyle;
	private GUIStyle chosenBodyStyle;
	private bool decorationsShown;
	private static Texture2D panelBackground;

	/// The one body with decorations to stream
	private const string HumbleAbodeName = "Humble Abode";

	private const string Keys =
		"Drag either button   turn the planet\n" +
		"W A S D   turn            Q E   out / in\n" +
		"Wheel   zoom             Shift   faster\n" +
		"[  ]   body                 PgUp PgDn   system\n" +
		"Middle-drag, or Shift + right-drag   sun\n" +
		"K   sun follows the view, or stays put\n" +
		"R   spin the planet    L   sun goes round\n" +
		"F   walk on the surface\n" +
		"H   hide this";

	private const string ExplorerKeys =
		"Mouse   look round\n" +
		"W A S D   walk          Q E   down / up\n" +
		"Shift   faster\n" +
		"F   back to the view from above\n" +
		"H   hide this";

	/// The explorer's eye over the ground it stands on (m)
	private const float EyeHeight = 1.7f;

	// The explorer (Majeric, 2026-11-11: "a simple FPS explorer view that drops me to the surface of the planet where I can
	// inspect it from different angles"): where it stands, as a direction in the planet's own frame so a spinning planet
	// carries it; which way it looks, from north and from level; and its eye's height over the ground
	private bool exploring;
	private Vector3 exploreAt = Vector3.back;
	private float exploreYaw;
	private float explorePitch;
	private float exploreLift = EyeHeight;

	/// Set while something else reads the keyboard (F7's typing): the workshop's own keys and mouse stand still
	public static bool KeysHeld;

	private static PlanetWorkshop current;
	private static string said;
	private static float saidUntil;

	/// Shows a line over the view for a moment, as the game's overlay shows a prompt: for the debug keys (F7, F8, F9), which
	/// have no overlay here (Majeric, 2026-11-12: "F8 and F7 should also work in the PlanetWorkshop"). Call it each frame
	/// the line should stay. Whether a workshop is playing to show it
	public static bool Say(string text)
	{
		if (!current || !Application.isPlaying)
		{
			return false;
		}
		said = text;
		saidUntil = Time.unscaledTime + 0.3f;
		return true;
	}

	/// Whether the view is the explorer's, on foot on the surface, and not the one looking straight down (play mode)
	public bool Exploring => exploring;

	/// The view's height over the ground under it (m), from standing height to fifty radii
	public float ViewAltitude
	{
		get => (viewDistance - 1) * Mathf.Max(1, planet ? planet.radius : 1);
		set
		{
			float radius = Mathf.Max(1, planet ? planet.radius : 1);
			viewDistance = 1 + Mathf.Clamp(value, EyeHeight, radius * 50) / radius;
		}
	}

	/// Where the Scene view looks on a planet (its centre and radius given), when it was the view last looked through and
	/// not the Game view; null otherwise. Set by the editor (WorkshopBakeOverlay), as this can't ask the Scene view itself
	public static System.Func<Vector3, float, Vector3?> SceneLook;

	/// Whether the sun is following the view now (Majeric, 2026-11-11: "so that it's always daylight on the cell that I'm
	/// looking at"): not while it is set going round, which is for watching dusk and night come
	public bool SunFollowing => sunFollowsView && sunOrbitSpeed == 0 && planet;

	/// The direction from the planet's centre to the ground the view is over: under the view from above, or where the
	/// explorer stands
	public Vector3 ViewDirection => exploring && planet ? planet.transform.TransformDirection(exploreAt).normalized : Quaternion.Euler(viewPitch, viewYaw, 0) * Vector3.back;

	/// Turns the view from above to look straight down on the ground in a direction from the planet's centre
	public void LookDownOn(Vector3 worldDirection)
	{
		Vector3 d = worldDirection.normalized;
		viewPitch = Mathf.Clamp(Mathf.Asin(Mathf.Clamp(d.y, -1, 1)) * Mathf.Rad2Deg, -89, 89);
		viewYaw = Mathf.Atan2(-d.x, -d.z) * Mathf.Rad2Deg;
	}

	/// Takes the view to the ground in a direction from the planet's centre: the view from above looks down on it, and the
	/// explorer, when out, stands there
	public void GoTo(Vector3 worldDirection)
	{
		LookDownOn(worldDirection);
		if (exploring && planet)
		{
			exploreAt = planet.transform.InverseTransformDirection(worldDirection.normalized);
		}
	}

	/// Into the explorer's view, down on the ground under the middle of the view from above and facing north, or back out
	/// of it to look down on where the explorer stood
	public void Explore(bool on)
	{
		if (!planet || on == exploring)
		{
			return;
		}
		if (on)
		{
			exploreAt = planet.transform.InverseTransformDirection(Quaternion.Euler(viewPitch, viewYaw, 0) * Vector3.back);
			exploreYaw = 0;
			explorePitch = 0;
			exploreLift = EyeHeight;
		}
		else
		{
			LookDownOn(planet.transform.TransformDirection(exploreAt));
		}
		exploring = on;
		if (Application.isPlaying)
		{
			Cursor.lockState = on ? CursorLockMode.Locked : CursorLockMode.None;
			Cursor.visible = !on;
		}
	}

	/// The explorer's up, and the way it faces along the ground: its bearing turned from north about that up
	private void ExplorerFrame(out Vector3 up, out Vector3 heading)
	{
		up = planet.transform.TransformDirection(exploreAt).normalized;
		Vector3 north = Vector3.ProjectOnPlane(planet.transform.up, up);
		north = north.sqrMagnitude > 1e-6f ? north.normalized : Vector3.ProjectOnPlane(planet.transform.forward, up).normalized;
		heading = Quaternion.AngleAxis(exploreYaw, up) * north;
	}

	/// The explorer's controls: the mouse looks, W A S D walk over the ground, Q and E sink and rise (never below standing
	/// height). The higher it is, the faster it goes, so a rise gives a quick way across country
	private void Walk(float fast, float step)
	{
		exploreYaw = Mathf.Repeat(exploreYaw + Input.GetAxis("Mouse X") * 2, 360);
		explorePitch = Mathf.Clamp(explorePitch + Input.GetAxis("Mouse Y") * 2, -85, 85);
		float forward = (Input.GetKey(KeyCode.W) ? 1 : 0) - (Input.GetKey(KeyCode.S) ? 1 : 0);
		float across = (Input.GetKey(KeyCode.D) ? 1 : 0) - (Input.GetKey(KeyCode.A) ? 1 : 0);
		float rise = (Input.GetKey(KeyCode.E) ? 1 : 0) - (Input.GetKey(KeyCode.Q) ? 1 : 0);
		float pace = walkSpeed * fast * step * Mathf.Max(1, exploreLift / 10);
		exploreLift = Mathf.Max(EyeHeight, exploreLift + rise * pace);
		if (forward != 0 || across != 0)
		{
			ExplorerFrame(out Vector3 up, out Vector3 heading);
			Vector3 move = (heading * forward + Vector3.Cross(up, heading) * across).normalized * pace;
			exploreAt = planet.transform.InverseTransformDirection((up * Mathf.Max(1, planet.radius) + move).normalized);
		}
	}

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
		if (Application.isPlaying)
		{
			GiveTheSunABody();
		}
#if UNITY_EDITOR
		UnityEditor.EditorApplication.update -= EditorTick;
		UnityEditor.EditorApplication.update += EditorTick;
#endif
	}

	/// In play the workshop's sun is a celestial body, as the solar system's is, so whatever finds the sun among the bodies
	/// finds this one. The sky's light does (SkyLight: a wall turned from the sun is lit by the sky above it and the sunlit
	/// ground before it, and without it buildings draw black at noon); it installs itself only beside a solar system's
	/// simulation, so the workshop brings it in. Made in play only, before the scene's systems look, and never saved
	private void GiveTheSunABody()
	{
		if (!sun || sun.GetComponent<CelestialBody>())
		{
			return;
		}
		if (!sun.TryGetComponent(out Rigidbody body))
		{
			body = sun.gameObject.AddComponent<Rigidbody>();
		}
		body.isKinematic = true;
		body.useGravity = false;
		CelestialBody star = sun.gameObject.AddComponent<CelestialBody>();
		star.bodyType = CelestialBody.BodyType.Sun;
		star.bodyName = "Sun";
		if (!FindFirstObjectByType<SkyLight>())
		{
			new GameObject("Sky Light").AddComponent<SkyLight>();
		}
	}

	private void OnDisable()
	{
#if UNITY_EDITOR
		UnityEditor.EditorApplication.update -= EditorTick;
#endif
		// (the explorer holds the pointer: let it go, whatever has become of the planet)
		if (exploring)
		{
			exploring = false;
			Cursor.lockState = CursorLockMode.None;
			Cursor.visible = true;
		}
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
			gen.resolutionSettings = Resolution(entry);
			gen.transform.localScale = Vector3.one * entry.radius;
			gen.Regenerate();
		}

		RefreshEffects();
		SetUpDecorations();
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

		current = this;
		if (Application.isPlaying)
		{
			if (!KeysHeld)
			{
				HandleInput();
			}
			if (rebuildTime > 0 && Time.unscaledTime > rebuildTime)
			{
				rebuildTime = -1;
				RebuildGenerator();
			}

			if (Generator)
			{
				Generator.SetLOD(0);
			}

			SetUpDecorations();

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
		if (Input.GetKeyDown(KeyCode.H))
		{
			showOverlay = !showOverlay;
		}
		if (Input.GetKeyDown(KeyCode.F))
		{
			Explore(!exploring);
		}
		if (Input.GetKeyDown(KeyCode.K))
		{
			sunFollowsView = !sunFollowsView;
		}

		bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
		// Shift only ever makes things faster. The sun stays on the middle button and on Shift + right-drag, so
		// holding Shift to zoom quickly never moves the sun by itself.
		float fast = shift ? Mathf.Max(1, shiftMultiplier) : 1;
		float step = Time.unscaledDeltaTime;

		// On foot the mouse and the keys are the explorer's, and none of them turn the planet, zoom or move the sun
		if (exploring)
		{
			Walk(fast, step);
			return;
		}

		// Swing the sun around the planet (the lighting angle)
		bool turnSun = Input.GetMouseButton(2) || (Input.GetMouseButton(1) && shift);
		if (turnSun)
		{
			if (SunFollowing)
			{
				// (following, the drag swings it round the ground looked at and raises or lowers it)
				sunFollowBearing = Mathf.Repeat(sunFollowBearing + Input.GetAxis("Mouse X") * 3 + 180, 360) - 180;
				sunFollowTilt = Mathf.Clamp(sunFollowTilt - Input.GetAxis("Mouse Y") * 3, 0, 85);
			}
			else
			{
				sunAngle = Mathf.Repeat(sunAngle + Input.GetAxis("Mouse X") * 3 + 180, 360) - 180;
				sunElevation = Mathf.Clamp(sunElevation + Input.GetAxis("Mouse Y") * 3, -85, 85);
			}
		}
		else if ((Input.GetMouseButton(0) || Input.GetMouseButton(1)) && GUIUtility.hotControl == 0)
		{
			// Either button grabs the planet, so the obvious drag works. A press the overlay has taken (a body in
			// the list) holds a control, and must not nudge the view as well.
			Turn(Input.GetAxis("Mouse X") * 3, -Input.GetAxis("Mouse Y") * 3);
		}

		// The keys do what a drag does, eased in and out so the view glides rather than jumping
		Vector2 wantedTurn = new Vector2(
			(Input.GetKey(KeyCode.D) ? 1 : 0) - (Input.GetKey(KeyCode.A) ? 1 : 0),
			(Input.GetKey(KeyCode.S) ? 1 : 0) - (Input.GetKey(KeyCode.W) ? 1 : 0));
		keyTurn = Vector2.SmoothDamp(keyTurn, wantedTurn, ref keyTurnEase, 0.1f, Mathf.Infinity, step);
		if (keyTurn.sqrMagnitude > 1e-5f)
		{
			Turn(keyTurn.x * keyTurnSpeed * fast * step, keyTurn.y * keyTurnSpeed * fast * step);
		}

		float wantedZoom = (Input.GetKey(KeyCode.Q) ? -1 : 0) + (Input.GetKey(KeyCode.E) ? 1 : 0);
		keyZoom = Mathf.SmoothDamp(keyZoom, wantedZoom, ref keyZoomEase, 0.1f, Mathf.Infinity, step);
		if (Mathf.Abs(keyZoom) > 1e-3f)
		{
			Zoom(keyZoom * keyZoomSpeed * fast * step);
		}

		float scroll = Input.mouseScrollDelta.y;
		if (scroll != 0)
		{
			Zoom(scroll * fast);
		}
	}

	/// How much of a turn the view's height leaves: in step with the ground in view, so the surface passes under the pointer
	/// at much the same pace from standing height as from orbit (Majeric, 2026-11-11: "panning across the surface should be
	/// proportional to how zoomed in you are. slower when very zoomed in... faster when zoomed out"). The whole turn from
	/// two radii up, as it always was; the same number of degrees close to used to fling the ground past
	private float PanScale => Mathf.Clamp((viewDistance - 1) / 2, 1e-5f, 1);

	/// Turns the planet under the camera, in degrees at a distance (less close to: PanScale): round its axis, and up or down
	/// towards the poles
	private void Turn(float round, float upDown)
	{
		float scale = PanScale;
		viewYaw = Mathf.Repeat(viewYaw + round * scale + 180, 360) - 180;
		viewPitch = Mathf.Clamp(viewPitch + upDown * scale, -89, 89);
	}

	/// Zooms in proportion to the altitude, so skimming the surface is as easy as backing away. One step is one
	/// notch of the wheel. The floor is a person's height above the land, so the decorations can be looked at from
	/// where someone would stand among them.
	private void Zoom(float steps)
	{
		float radius = planet ? Mathf.Max(1, planet.radius) : 1;
		float altitude = (viewDistance - 1) * radius;
		viewDistance = 1 + Mathf.Clamp(altitude * Mathf.Pow(0.9f, steps), 1.7f, radius * 50) / radius;
	}

	/// The keys and the body list, drawn over the view in play mode so nothing has to be remembered
	private void OnGUI()
	{
		if (!Application.isPlaying)
		{
			return;
		}

		EnsureStyles();
		if (said != null && Time.unscaledTime < saidUntil)
		{
			Vector2 saidSize = panelStyle.CalcSize(new GUIContent(said));
			GUI.Box(new Rect((Screen.width - saidSize.x) / 2, Screen.height - saidSize.y - 60, saidSize.x, saidSize.y), said, panelStyle);
		}
		if (!showOverlay)
		{
			GUI.Label(new Rect(12, Screen.height - 26, 200, 20), "H  keys", textStyle);
			return;
		}

		string keys = exploring ? ExplorerKeys : Keys;
		Vector2 size = panelStyle.CalcSize(new GUIContent(keys));
		GUI.Box(new Rect(12, Screen.height - size.y - 12, size.x, size.y), keys, panelStyle);
		// (the explorer holds the pointer, so there is nothing to click the list with)
		if (!exploring)
		{
			DrawBodyList();
		}
	}

	/// Every body of the current system, so one can be picked without stepping through the lot
	private void DrawBodyList()
	{
		SystemEntry system = CurrentSystem;
		if (system == null)
		{
			return;
		}

		GUILayout.BeginArea(new Rect(Screen.width - 192, 12, 180, Screen.height - 24));
		GUILayout.BeginVertical(panelStyle);
		GUILayout.Label(system.name, textStyle);
		for (int i = 0; i < system.bodies.Count; i++)
		{
			if (GUILayout.Button(system.bodies[i].name, i == bodyIndex ? chosenBodyStyle : bodyStyle))
			{
				Select(systemIndex, i);
			}
		}

		GUILayout.EndVertical();
		GUILayout.EndArea();
	}

	private void EnsureStyles()
	{
		if (panelStyle != null)
		{
			return;
		}

		if (!panelBackground)
		{
			// A plain dark wash, so the text stays readable over a sunlit planet
			panelBackground = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
			panelBackground.SetPixel(0, 0, new Color(0, 0, 0, 0.62f));
			panelBackground.Apply();
		}

		panelStyle = new GUIStyle(GUI.skin.box)
		{
			alignment = TextAnchor.UpperLeft,
			padding = new RectOffset(10, 10, 8, 8),
			border = new RectOffset(0, 0, 0, 0),
			richText = false
		};
		panelStyle.normal.background = panelBackground;
		panelStyle.normal.textColor = new Color(0.92f, 0.94f, 0.96f);

		textStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperLeft };
		textStyle.normal.textColor = new Color(0.65f, 0.72f, 0.78f);

		bodyStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, padding = new RectOffset(6, 2, 1, 1) };
		bodyStyle.normal.textColor = new Color(0.86f, 0.89f, 0.92f);
		bodyStyle.hover.textColor = Color.white;

		chosenBodyStyle = new GUIStyle(bodyStyle) { fontStyle = FontStyle.Bold };
		chosenBodyStyle.normal.textColor = new Color(0.45f, 0.86f, 1);
		chosenBodyStyle.hover.textColor = new Color(0.45f, 0.86f, 1);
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
			if (SunFollowing)
			{
				// Over the ground looked at, leant towards its bearing; the angle and elevation are kept in step, so the
				// Scene view's marker stands where the sun does and nothing jumps when following is switched off
				Vector3 over = ViewDirection.normalized;
				// (not playing, the planet is looked at through the Scene view as often as through the workshop's own: the
				// sun follows whichever was looked through last)
				Vector3? looked = Application.isPlaying ? null : SceneLook?.Invoke(centre, radius);
				if (looked.HasValue && (looked.Value - centre).sqrMagnitude > 1e-6f)
				{
					over = (looked.Value - centre).normalized;
				}
				Vector3 north = Vector3.ProjectOnPlane(planet.transform.up, over);
				north = north.sqrMagnitude > 1e-6f ? north.normalized : Vector3.ProjectOnPlane(planet.transform.forward, over).normalized;
				Vector3 towards = Quaternion.AngleAxis(sunFollowBearing, over) * north;
				Vector3 leant = Quaternion.AngleAxis(sunFollowTilt, Vector3.Cross(over, towards)) * over;
				sunElevation = Mathf.Clamp(Mathf.Asin(Mathf.Clamp(leant.y, -1, 1)) * Mathf.Rad2Deg, -85, 85);
				sunAngle = Mathf.Atan2(leant.x, leant.z) * Mathf.Rad2Deg;
			}
			Vector3 toSun = Quaternion.Euler(-sunElevation, sunAngle, 0) * Vector3.forward;
			sun.position = centre + toSun * radius * sunDistance;
			sun.rotation = Quaternion.LookRotation(-toSun);
			// (as a body in play, its place is its rigidbody's: kept in step now, not at the next physics step)
			if (Application.isPlaying && sun.TryGetComponent(out Rigidbody sunBody))
			{
				sunBody.position = sun.position;
			}
			foreach (Light light in sun.GetComponentsInChildren<Light>())
			{
				if (light.type == LightType.Point)
				{
					// The sun's point light is there for the falloff across a whole solar system, where a planet lies far
					// outside its 1,600 km range and only the directional light reaches its surface. On the stand the sun
					// stands a few hundred radii off, so a range that reached would add about 40 per cent on top of the
					// directional and wash the ground flat and acid. The directional alone is what the game's surface sees.
					light.enabled = false;
				}
				else
				{
					light.transform.rotation = Quaternion.LookRotation(-toSun);
				}
			}
		}

		if (viewCamera && exploring && Application.isPlaying)
		{
			// The explorer: its eye over the ground where it stands, looking along its bearing, raised or lowered
			ExplorerFrame(out Vector3 up, out Vector3 heading);
			viewCamera.transform.position = centre + up * (GroundRadius(up, centre, radius) + exploreLift);
			viewCamera.transform.rotation = Quaternion.LookRotation(Quaternion.AngleAxis(-explorePitch, Vector3.Cross(up, heading)) * heading, up);
			viewCamera.nearClipPlane = 0.05f;
			viewCamera.farClipPlane = Mathf.Max(radius * sunDistance * 2, 1e5f);
		}
		else if (viewCamera)
		{
			// Height is measured from the land, not from the sea: Humble Abode's ground stands hundreds of metres
			// proud of its sea level, so a camera placed by sea level alone ends up inside the hills
			Vector3 direction = Quaternion.Euler(viewPitch, viewYaw, 0) * Vector3.back;
			float altitude = Mathf.Max(0, (viewDistance - 1) * radius);
			viewCamera.transform.position = centre + direction * (GroundRadius(direction, centre, radius) + altitude);
			viewCamera.transform.rotation = Quaternion.LookRotation(-direction);
			// Near plane follows the altitude so close-ups aren't clipped and distant views keep depth precision
			viewCamera.nearClipPlane = Mathf.Clamp(altitude * 0.02f, 0.03f, radius * 0.05f);
			viewCamera.farClipPlane = Mathf.Max(radius * sunDistance * 2, 1e5f);
		}
	}

	/// How far the ground is from the centre along a direction, read from the planet's own collider (the surface the
	/// player walks on). Falls back to the sea where there is no collider yet, or where the land lies below it.
	private float GroundRadius(Vector3 direction, Vector3 centre, float radius)
	{
		int mask = planet ? 1 << planet.gameObject.layer : Physics.DefaultRaycastLayers;
		if (Physics.Raycast(centre + direction * radius * 2, -direction, out RaycastHit hit, radius, mask, QueryTriggerInteraction.Ignore))
		{
			return Mathf.Max(radius, (hit.point - centre).magnitude);
		}

		return radius;
	}

	/// The wild, the settlements and the ruins install themselves when a scene loads, on a celestial body called
	/// Humble Abode that carries a PlanetRotation, and from then on they stream round Camera.main. The workshop's
	/// planet is that body whenever Humble Abode is on the stand, so all it needs is to carry the PlanetRotation; it
	/// is kept switched off, since the workshop turns the planet itself (R). While another body is loaded the
	/// streamers are put away, or they would decorate it with Humble Abode's towns.
	private void SetUpDecorations()
	{
		if (!planet)
		{
			return;
		}

		if (!planet.TryGetComponent(out PlanetRotation rotation))
		{
			rotation = planet.gameObject.AddComponent<PlanetRotation>();
		}

		rotation.enabled = false;

		bool wanted = Application.isPlaying && decorations && Current != null && Current.name == HumbleAbodeName;

		if (wanted == decorationsShown)
		{
			return;
		}

		decorationsShown = wanted;
		Show<HumbleAbode.LandmarkBuilder>(wanted);
	}

	/// Puts a streamer's own object away, or brings it back; it keeps its place in the scene either way
	private static void Show<T>(bool on) where T : MonoBehaviour
	{
		T streamer = FindFirstObjectByType<T>(FindObjectsInactive.Include);
		if (streamer && streamer.gameObject.activeSelf != on)
		{
			streamer.gameObject.SetActive(on);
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
		gen.resolutionSettings = Resolution(entry);
		gen.transform.localScale = Vector3.one * entry.radius;
		gen.body = entry.settings;
		RefreshEffects();
	}

	private void RefreshEffects()
	{
		// A fresh atmosphere material only gets its settings while the settings asset is marked as changed. Playing,
		// it stays marked up to date once applied, so after a switch away and back the rebuilt material had no
		// atmosphere in it: the sky went black and the land washed out.
		BodyEntry entry = Current;
		if (entry != null && entry.settings && entry.settings.shading && entry.settings.shading.atmosphereSettings)
		{
			entry.settings.shading.atmosphereSettings.MarkChanged();
		}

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

	/// A body's terrain resolutions as its own solar system makes them (SolarSystemSpawner.Detail: the same code, with that
	/// scene's settings), so the ground drawn and the ground walked on are the solar system's. A body from no scene (the
	/// workshop's own system) takes the workshop's settings below
	private CelestialBodyGenerator.ResolutionSettings Resolution(BodyEntry entry)
	{
		SystemEntry system = CurrentSystem;
		SolarSystemSpawner.Detail detail = null;
		if (system != null && !string.IsNullOrEmpty(system.scenePath))
		{
			detail = DetailOf?.Invoke(system.scenePath) ?? system.detail;
		}
		return detail != null && detail.known ? detail.For(entry.name, entry.radius) : ScaledResolution(entry.radius);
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
