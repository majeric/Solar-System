using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Unity.Profiling;
using UnityEngine;

/// The URP spike's measured route, the same in the built-in and URP versions, in the editor and in a standalone build:
/// tools/perf-flight/flight.py's fly-over (a pad, 150 m up, 60 m/s, heading 0, 15 degrees down) with the frame's times
/// and render counters written a row a frame. Standalone: run the player with
///   -spikeFlight label [-spikeNight] [-spikeBare] [-spikeSeconds 90] [-spikeSite pad-space-elevator] [-spikeCell n] [-spikeOut folder]
///   [-spikeHeight 150] [-spikePitch 15] (where the camera holds before the fly-over: 20 and 15 for a farm yard)
///   [-spikeSecondHeight 150] [-spikeSecondPitch 15] (a second hold after the first) [-spikeSunWant 0.25] (start once the sun
///   stands this high or higher) [-spikeHoldSeconds 15] [-spikeSettle 60] [-spikeNoPads] (no pictures from 150 and 25 m first)
///   [-spikeCompare] (each hold again with the tiles' walk as it was, LayoutTiles.Legacy, as phases hold-old and hold2-old)
///   [-spikeHeading 0] (which way the holds face, degrees from north) [-spikeLook] (pictures facing north, east, south and west
///   from 150 m first) [-spikeProfile] (a development build records the Profiler over the flight into label-fly.raw, for
///   SlowFrames in the editor to say what the slow frames were made of)
///   [-spikeSunWait 120] [-spikeFill 200] (the most it waits for the sun, which never rises at some cells in some seasons,
///   and for the world to settle round the camera, which the loading screen now mostly does: seconds)
/// and it starts a new game, flies, writes label.tsv, label.txt and label-*.png, and quits.
/// In the editor: SpikeFlight.Run("label", night, bare) in play mode.
/// -spikeBare switches off what the URP spike doesn't port (clouds, aurora, gas giants, bloom and the other effects),
/// so the built-in can be measured with the same things off.
public class SpikeFlight : MonoBehaviour
{
	public static string Status = "";
	public static bool Done;

	private string _label = "run", _site = "pad-space-elevator", _folder = "Temp/spike";
	private float _seconds = 90;
	private int _lamps;
	/// A layout cell to hold the camera over instead of a site (-1: the site)
	private int _cell = -1;
	/// Where the hold is: metres up, degrees down
	private float _holdHeight = 150, _holdPitch = 15;
	/// The most it waits for the sun and for the world to fill in (s)
	private float _sunWait = 120, _fillWait = 200;
	/// A second hold after the first (-1: none): metres up, degrees down
	private float _secondHeight = -1, _secondPitch = 15;
	/// The sun's height to start at or above (not a number: on its way down through 0.75 by day, -0.7 by night)
	private float _sunWant = float.NaN;
	/// How long each hold records and the most the end waits for the builders (s)
	private float _holdSeconds = 15, _settle = 60;
	private bool _pads = true, _compare, _look, _profile;
	private float _holdHeading;
	private bool _night, _bare, _standalone;

	private PlanetEffects _planets;
	private string _phase = "-";
	private readonly StringBuilder _rows = new StringBuilder(1 << 20);
	private ProfilerRecorder _loop, _draws, _setPass, _batches, _triangles, _shadowCasters;
	private readonly FrameTiming[] _timing = new FrameTiming[1];

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	private static void FromCommandLine()
	{
		string[] args = System.Environment.GetCommandLineArgs();
		int at = System.Array.IndexOf(args, "-spikeFlight");
		// (once: the menu and the game scene each load it)
		if (at < 0 || at + 1 >= args.Length || FindFirstObjectByType<SpikeFlight>())
		{
			return;
		}
		SpikeFlight run = Make(args[at + 1], System.Array.IndexOf(args, "-spikeNight") >= 0, System.Array.IndexOf(args, "-spikeBare") >= 0);
		run._standalone = true;
		int i = System.Array.IndexOf(args, "-spikeSeconds");
		if (i >= 0)
		{
			run._seconds = float.Parse(args[i + 1]);
		}
		i = System.Array.IndexOf(args, "-spikeSite");
		if (i >= 0)
		{
			run._site = args[i + 1];
		}
		i = System.Array.IndexOf(args, "-spikeCell");
		if (i >= 0)
		{
			run._cell = int.Parse(args[i + 1]);
		}
		i = System.Array.IndexOf(args, "-spikeLamps");
		if (i >= 0)
		{
			run._lamps = int.Parse(args[i + 1]);
		}
		i = System.Array.IndexOf(args, "-spikeHeight");
		if (i >= 0)
		{
			run._holdHeight = float.Parse(args[i + 1]);
		}
		i = System.Array.IndexOf(args, "-spikePitch");
		if (i >= 0)
		{
			run._holdPitch = float.Parse(args[i + 1]);
		}
		i = System.Array.IndexOf(args, "-spikeSunWait");
		if (i >= 0)
		{
			run._sunWait = float.Parse(args[i + 1]);
		}
		i = System.Array.IndexOf(args, "-spikeFill");
		if (i >= 0)
		{
			run._fillWait = float.Parse(args[i + 1]);
		}
		i = System.Array.IndexOf(args, "-spikeSecondHeight");
		if (i >= 0)
		{
			run._secondHeight = float.Parse(args[i + 1]);
		}
		i = System.Array.IndexOf(args, "-spikeSecondPitch");
		if (i >= 0)
		{
			run._secondPitch = float.Parse(args[i + 1]);
		}
		i = System.Array.IndexOf(args, "-spikeSunWant");
		if (i >= 0)
		{
			run._sunWant = float.Parse(args[i + 1]);
		}
		i = System.Array.IndexOf(args, "-spikeHoldSeconds");
		if (i >= 0)
		{
			run._holdSeconds = float.Parse(args[i + 1]);
		}
		i = System.Array.IndexOf(args, "-spikeSettle");
		if (i >= 0)
		{
			run._settle = float.Parse(args[i + 1]);
		}
		run._pads = System.Array.IndexOf(args, "-spikeNoPads") < 0;
		run._compare = System.Array.IndexOf(args, "-spikeCompare") >= 0;
		run._look = System.Array.IndexOf(args, "-spikeLook") >= 0;
		run._profile = System.Array.IndexOf(args, "-spikeProfile") >= 0;
		i = System.Array.IndexOf(args, "-spikeHeading");
		if (i >= 0)
		{
			run._holdHeading = float.Parse(args[i + 1]);
		}
		i = System.Array.IndexOf(args, "-spikeOut");
		if (i >= 0)
		{
			run._folder = args[i + 1];
		}
	}

	public static SpikeFlight Make(string label, bool night, bool bare)
	{
		GameObject go = new GameObject("Spike Flight");
		DontDestroyOnLoad(go);
		SpikeFlight run = go.AddComponent<SpikeFlight>();
		run._label = label;
		run._night = night;
		run._bare = bare;
		return run;
	}

	/// From the editor, in play mode
	public static string Run(string label, bool night, bool bare, float seconds = 90, string site = "pad-space-elevator")
	{
		Done = false;
		SpikeFlight run = Make(label, night, bare);
		run._seconds = seconds;
		run._site = site;
		return "started " + label;
	}

	private void Say(string what)
	{
		Status = _label + ": " + what;
		Debug.Log("[Spike] " + Status);
	}

	private IEnumerator Start()
	{
		Application.runInBackground = true;
		QualitySettings.vSyncCount = 0;
		Application.targetFrameRate = -1;
		PerfCapture.Enabled = false;
		RefreshLog.Enabled = Application.isEditor;
		Directory.CreateDirectory(_folder);

		_loop = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "PlayerLoop", 1);
		_draws = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count", 1);
		_setPass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count", 1);
		_batches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count", 1);
		_triangles = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count", 1);
		_shadowCasters = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Shadow Casters Count", 1);

		// A new game from the menu, unless we are in the world already (play pressed in the game scene)
		if (_standalone)
		{
			Say("menu");
			while (!Frontend.Instance || Frontend.Instance.CurrentPage == Frontend.Page.Splash)
			{
				if (Frontend.Instance)
				{
					Frontend.Instance.SendMessage("OnSpikeSkipSplash", SendMessageOptions.DontRequireReceiver);
				}
				yield return null;
			}
			yield return new WaitForSecondsRealtime(1);
			typeof(Frontend).GetMethod("StartNewGame", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.Invoke(Frontend.Instance, null);
		}

		Say("waiting for the world");
		float limit = Time.realtimeSinceStartup + 400;
		while (Time.realtimeSinceStartup < limit && !(Frontend.Instance && Frontend.Instance.CurrentPage == Frontend.Page.Playing && SpaceElevator.Instance && SpaceElevator.Instance.Built))
		{
			yield return new WaitForSecondsRealtime(0.5f);
		}
		yield return new WaitForSecondsRealtime(5);

		Say("placing");
		// (a place that refuses is given half a minute, then the run ends there: at the elevator's base two minutes of asking
		// left a five minute run nothing to record)
		bool placed = false;
		for (int i = 0; i < 10 && !placed; i++)
		{
			placed = _cell >= 0 ? TestCamera.AboveCell(_cell, 150, 0, 15) : TestSites.Place(_site);
			if (!placed)
			{
				yield return new WaitForSecondsRealtime(3);
			}
		}
		Say(_cell >= 0 ? TestCamera.Report : TestSites.Report);
		if (!placed)
		{
			Say("not placed, so nothing to record");
			File.WriteAllText(Path.Combine(_folder, _label + ".txt"), "label " + _label + System.Environment.NewLine + "not placed: " + (_cell >= 0 ? TestCamera.Report : TestSites.Report) + System.Environment.NewLine);
			Done = true;
			if (_standalone)
			{
				Application.Quit();
			}
			Destroy(gameObject);
			yield break;
		}

		if (_bare)
		{
			Bare();
		}

		// The same sun at the same moment of the turn: on its way down through 0.75 by day, 0.55 of the way to midnight by night.
		// Or, with a height asked for, as soon as the sun stands that high: the clock runs well short of 20 times here (a frame
		// may only run a third of a second of physics, Maximum Allowed Timestep), so a wait for one moment of the day can pass
		// its limit at night, as it did at cells 3849 and 6776
		Say("waiting for the sun");
		Time.timeScale = 20;
		float want = !float.IsNaN(_sunWant) ? _sunWant : _night ? -0.7f : 0.75f;
		float last = SunHere();
		float deadline = Time.realtimeSinceStartup + _sunWait;
		while (Time.realtimeSinceStartup < deadline)
		{
			yield return null;
			float now = SunHere();
			if (!float.IsNaN(_sunWant) ? now >= want : last >= want && now < want)
			{
				break;
			}
			last = now;
		}
		Time.timeScale = 1;
		Say("sun " + SunHere().ToString("F2"));

		Above(150, 0, 15);
		yield return new WaitForSecondsRealtime(2);
		Say("filling");
		float t0 = Time.realtimeSinceStartup;
		yield return new WaitForSecondsRealtime(2);
		while (Time.realtimeSinceStartup - t0 < _fillWait && !Settled())
		{
			yield return new WaitForSecondsRealtime(0.5f);
		}
		float fill = Time.realtimeSinceStartup - t0;
		yield return new WaitForSecondsRealtime(5);

		if (_lamps > 0)
		{
			Lamps(_lamps);
			yield return new WaitForSecondsRealtime(1);
		}
		if (_pads)
		{
			Shot("pad-150m");
			yield return new WaitForSecondsRealtime(1);
			Above(25, 0, 8);
			yield return new WaitForSecondsRealtime(2);
			Shot("pad-25m");
			yield return new WaitForSecondsRealtime(1);
		}
		if (_look)
		{
			string[] ways = { "north", "east", "south", "west" };
			for (int k = 0; k < ways.Length; k++)
			{
				Above(150, k * 90, 15);
				yield return new WaitForSecondsRealtime(1.5f);
				Shot("look-" + ways[k]);
				yield return new WaitForSecondsRealtime(0.5f);
			}
		}
		Above(_holdHeight, _holdHeading, _holdPitch);
		yield return new WaitForSecondsRealtime(3);

		_phase = "hold";
		Say("holding");
		yield return new WaitForSecondsRealtime(_holdSeconds);
		_phase = "-";
		// Written after each stretch, so a run cut short at its time limit still leaves what it had
		Say("hold: " + Counts());
		File.WriteAllText(Path.Combine(_folder, _label + ".tsv"), _rows.ToString());
		Shot("hold");
		yield return new WaitForSecondsRealtime(1);
		if (_compare)
		{
			Layout.LayoutTiles.Legacy = true;
			yield return new WaitForSecondsRealtime(2);
			_phase = "hold-old";
			yield return new WaitForSecondsRealtime(_holdSeconds);
			_phase = "-";
			Say("hold-old: " + Counts());
			Layout.LayoutTiles.Legacy = false;
			File.WriteAllText(Path.Combine(_folder, _label + ".tsv"), _rows.ToString());
		}
		if (_secondHeight >= 0)
		{
			Above(_secondHeight, _holdHeading, _secondPitch);
			yield return new WaitForSecondsRealtime(4);
			_phase = "hold2";
			Say("holding again");
			yield return new WaitForSecondsRealtime(_holdSeconds);
			_phase = "-";
			Say("hold2: " + Counts());
			File.WriteAllText(Path.Combine(_folder, _label + ".tsv"), _rows.ToString());
			Shot("hold2");
			yield return new WaitForSecondsRealtime(1);
			if (_compare)
			{
				Layout.LayoutTiles.Legacy = true;
				yield return new WaitForSecondsRealtime(2);
				_phase = "hold2-old";
				yield return new WaitForSecondsRealtime(_holdSeconds);
				_phase = "-";
				Say("hold2-old: " + Counts());
				Layout.LayoutTiles.Legacy = false;
				File.WriteAllText(Path.Combine(_folder, _label + ".tsv"), _rows.ToString());
			}
		}

		if (_profile)
		{
			if (Debug.isDebugBuild)
			{
				UnityEngine.Profiling.Profiler.maxUsedMemory = 512 * 1024 * 1024;
				UnityEngine.Profiling.Profiler.logFile = Path.GetFullPath(Path.Combine(_folder, _label + "-fly"));
				UnityEngine.Profiling.Profiler.enableBinaryLog = true;
				UnityEngine.Profiling.Profiler.enabled = true;
			}
			else
			{
				Say("no profile: this isn't a development build");
			}
		}
		_phase = "fly";
		Say("flying");
		TestCamera.Fly(_holdHeading, _seconds * 60, 60, 150, 15);
		while (TestCamera.Flying)
		{
			yield return null;
		}
		_phase = "-";
		if (_profile && Debug.isDebugBuild)
		{
			UnityEngine.Profiling.Profiler.enabled = false;
			UnityEngine.Profiling.Profiler.logFile = "";
		}
		// Written now as well, so a run cut short at its time limit still leaves the flight
		File.WriteAllText(Path.Combine(_folder, _label + ".tsv"), _rows.ToString());

		Say("settling");
		float t1 = Time.realtimeSinceStartup;
		while (Time.realtimeSinceStartup - t1 < _settle && !Settled())
		{
			yield return new WaitForSecondsRealtime(0.5f);
		}
		yield return new WaitForSecondsRealtime(3);
		Shot("end-of-route");
		yield return new WaitForSecondsRealtime(1);

		DumpShaders();
		string head = "frame\tphase\tdt_ms\tcpu_main_ms\tcpu_present_wait_ms\tcpu_render_ms\tgpu_ms\tloop_ms\tdraws\tsetpass\tbatches\ttris\tshadow_casters\ttiles_walk_ms\tground_ms\tedges_ms\trivers_ms\twoods_ms\tfixed_steps\tcollections\theap_mb\n";
		File.WriteAllText(Path.Combine(_folder, _label + ".tsv"), head + _rows);
		int lights = 0, near = 0;
		foreach (Light l in FindObjectsByType<Light>(FindObjectsSortMode.None))
		{
			if (l.isActiveAndEnabled)
			{
				lights++;
				if (Vector3.Distance(l.transform.position, Camera.main.transform.position) < 2000)
				{
					near++;
				}
			}
		}
		File.WriteAllText(Path.Combine(_folder, _label + ".txt"),
			$"label {_label}\nsite {_site}\nnight {_night}\nbare {_bare}\nscreen {Screen.width}x{Screen.height}\napi {SystemInfo.graphicsDeviceType}\nfill {fill:F1} s\nsun at end {Sun():F2}\nlights on {lights}, within 2 km {near}\nframe timing {FrameTimingManager.IsFeatureEnabled()}\npipeline {(UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline ? UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline.name : "built-in")}\nquality {QualitySettings.names[QualitySettings.GetQualityLevel()]}\n");
		Say("done");
		Done = true;
		if (_standalone)
		{
			Application.Quit();
		}
		Destroy(gameObject);
	}

	private void OnDestroy()
	{
		if (_planets)
		{
			_planets.displayClouds = true;
			_planets.displayGasGiants = true;
		}
		_loop.Dispose();
		_draws.Dispose();
		_setPass.Dispose();
		_batches.Dispose();
		_triangles.Dispose();
		_shadowCasters.Dispose();
	}

	private void Update()
	{
		if (_phase == "-")
		{
			_fixedSteps = 0;
			_collections = System.GC.CollectionCount(0);
			return;
		}
		FrameTimingManager.CaptureFrameTimings();
		uint got = FrameTimingManager.GetLatestTimings(1, _timing);
		FrameTiming t = got > 0 ? _timing[0] : default;
		_rows.Append(Time.frameCount).Append('\t').Append(_phase).Append('\t')
			.Append((Time.unscaledDeltaTime * 1000).ToString("F2")).Append('\t')
			.Append(t.cpuMainThreadFrameTime.ToString("F2")).Append('\t')
			.Append(t.cpuMainThreadPresentWaitTime.ToString("F2")).Append('\t')
			.Append(t.cpuRenderThreadFrameTime.ToString("F2")).Append('\t')
			.Append(t.gpuFrameTime.ToString("F2")).Append('\t')
			.Append((_loop.Valid ? _loop.LastValue / 1e6 : 0).ToString("F2")).Append('\t')
			.Append(_draws.Valid ? _draws.LastValue : 0).Append('\t')
			.Append(_setPass.Valid ? _setPass.LastValue : 0).Append('\t')
			.Append(_batches.Valid ? _batches.LastValue : 0).Append('\t')
			.Append(_triangles.Valid ? _triangles.LastValue : 0).Append('\t')
			.Append(_shadowCasters.Valid ? _shadowCasters.LastValue : 0).Append('\t')
			.Append(Layout.LayoutTiles.WalkMs.ToString("F3")).Append('\t')
			.Append(Layout.FrameBudget.SpentBy(Layout.FrameBudget.Builder.Ground).ToString("F2")).Append('\t')
			.Append(Layout.FrameBudget.SpentBy(Layout.FrameBudget.Builder.Edges).ToString("F2")).Append('\t')
			.Append(Layout.FrameBudget.SpentBy(Layout.FrameBudget.Builder.Rivers).ToString("F2")).Append('\t')
			.Append(Layout.FrameBudget.SpentBy(Layout.FrameBudget.Builder.Woods).ToString("F2")).Append('\t')
			.Append(_fixedSteps).Append('\t')
			.Append(System.GC.CollectionCount(0) - _collections).Append('\t')
			.Append((System.GC.GetTotalMemory(false) / 1048576.0).ToString("F1")).Append('\n');
		_fixedSteps = 0;
		_collections = System.GC.CollectionCount(0);
	}

	/// Physics steps since the last row, and the garbage collections counted at it: a collection started by a worker thread
	/// stops the main thread wherever it is, so it shows as a stall in whatever was running, not as a collection
	private int _fixedSteps, _collections;

	private void FixedUpdate()
	{
		_fixedSteps++;
	}

	/// What the cells' builders say they hold and drew last frame, each body's
	private static string Counts()
	{
		StringBuilder sb = new StringBuilder();
		foreach (Layout.LayoutEdges edges in FindObjectsByType<Layout.LayoutEdges>(FindObjectsSortMode.None))
		{
			sb.Append(edges.name).Append(": ").Append(edges.Report).Append("; ").Append(edges.TileReport).Append(" | ");
		}
		foreach (Layout.LayoutWoods woods in FindObjectsByType<Layout.LayoutWoods>(FindObjectsSortMode.None))
		{
			sb.Append(woods.name).Append(": ").Append(woods.Report).Append(" | ");
		}
		foreach (Layout.CellLoader loader in Layout.CellLoader.All)
		{
			sb.Append("Cell Loader, ").Append(loader.host.Body.bodyName).Append(": ").Append(loader.Report).Append(" | ");
		}
		return sb.ToString();
	}

	private void Shot(string name)
	{
		ScreenCapture.CaptureScreenshot(Path.GetFullPath(Path.Combine(_folder, _label + "-" + name + ".png")));
	}

	private static bool Settled()
	{
		Layout.LayoutEdges e = FindFirstObjectByType<Layout.LayoutEdges>();
		Layout.LayoutRivers r = FindFirstObjectByType<Layout.LayoutRivers>();
		Layout.LayoutCellGround g = FindFirstObjectByType<Layout.LayoutCellGround>();
		foreach (Layout.CellLoader loader in Layout.CellLoader.All)
		{
			if (!loader.SettledForPlay)
			{
				return false;
			}
		}
		return (!g || g.Settled) && (!e || e.Settled) && (!r || r.Settled);
	}

	/// Over the cell when one was given, else over the astronaut
	private void Above(float height, float heading, float pitch)
	{
		if (_cell >= 0)
		{
			TestCamera.AboveCell(_cell, height, heading, pitch);
		}
		else
		{
			TestCamera.AboveAstronaut(height, heading, pitch);
		}
	}

	/// The sun's height where the run is: over the cell, or at the ship
	private float SunHere()
	{
		return _cell >= 0 ? TestCamera.SunHeight() : Sun();
	}

	/// The sun's height at the ship, -1 midnight .. 1 noon (unity.py sun)
	private static float Sun()
	{
		Vector3 p = Ship.Main.transform.position;
		CelestialBody near = null, sun = null;
		float best = float.MaxValue;
		foreach (CelestialBody b in FindObjectsByType<CelestialBody>(FindObjectsSortMode.None))
		{
			if (b.bodyType == CelestialBody.BodyType.Sun)
			{
				sun = b;
				continue;
			}
			float d = (b.Position - p).magnitude - b.radius;
			if (d < best)
			{
				best = d;
				near = b;
			}
		}
		return near && sun ? Vector3.Dot((p - near.Position).normalized, (sun.Position - p).normalized) : 0;
	}

	/// A square of test lamps on the ground in view, 25 m apart, for the Forward+ test: not part of the game
	private static void Lamps(int count)
	{
		Camera cam = Camera.main;
		Vector3 up = cam.transform.parent ? (cam.transform.position - cam.transform.parent.position).normalized : Vector3.up;
		Vector3 ahead = Vector3.ProjectOnPlane(cam.transform.forward, up).normalized;
		Vector3 right = Vector3.Cross(up, ahead);
		int side = Mathf.CeilToInt(Mathf.Sqrt(count));
		Vector3 centre = cam.transform.position + ahead * 300;
		for (int i = 0; i < count; i++)
		{
			Vector3 at = centre + right * ((i % side - side * 0.5f) * 25) + ahead * ((i / side - side * 0.5f) * 25) + up * 200;
			if (!Physics.Raycast(at, -up, out RaycastHit hit, 1000))
			{
				continue;
			}
			GameObject go = new GameObject("Test Lamp " + i);
			go.transform.SetParent(cam.transform.parent, true);
			go.transform.position = hit.point + up * 6;
			Light light = go.AddComponent<Light>();
			light.type = LightType.Point;
			light.range = 40;
			light.intensity = 30;
			light.color = new Color(1, 0.8f, 0.55f);
		}
	}

	/// Which shaders the world is drawing with: renderers (visible now) and every live material (the instanced wild's too)
	private void DumpShaders()
	{
		Dictionary<string, int> renderers = new Dictionary<string, int>();
		foreach (Renderer r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
		{
			if (!r.isVisible)
			{
				continue;
			}
			foreach (Material m in r.sharedMaterials)
			{
				string name = m && m.shader ? m.shader.name : "(none)";
				renderers.TryGetValue(name, out int n);
				renderers[name] = n + 1;
			}
		}
		Dictionary<string, int> materials = new Dictionary<string, int>();
		foreach (Material m in Resources.FindObjectsOfTypeAll<Material>())
		{
			string name = m.shader ? m.shader.name : "(none)";
			materials.TryGetValue(name, out int n);
			materials[name] = n + 1;
		}
		StringBuilder sb = new StringBuilder("visible renderers by shader\n");
		foreach (KeyValuePair<string, int> e in renderers)
		{
			sb.Append(e.Value).Append('\t').Append(e.Key).Append('\n');
		}
		sb.Append("all materials by shader\n");
		foreach (KeyValuePair<string, int> e in materials)
		{
			sb.Append(e.Value).Append('\t').Append(e.Key).Append('\n');
		}
		File.WriteAllText(Path.Combine(_folder, _label + "-shaders.txt"), sb.ToString());
	}

	/// What the URP spike doesn't port, off
	private void Bare()
	{
		foreach (Camera c in FindObjectsByType<Camera>(FindObjectsSortMode.None))
		{
			CustomPostProcessing post = c.GetComponent<CustomPostProcessing>();
			if (!post || post.effects == null)
			{
				continue;
			}
			List<PostProcessingEffect> kept = new List<PostProcessingEffect>();
			foreach (PostProcessingEffect effect in post.effects)
			{
				if (effect is PlanetEffects planets)
				{
					_planets = planets;
					planets.displayClouds = false;
					planets.displayGasGiants = false;
					planets.displayOceans = true;
					kept.Add(planets);
				}
			}
			post.effects = kept.ToArray();
			Say("bare: effects " + kept.Count + " on " + c.name);
		}
	}
}
