using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

/// Debug readouts in UI Toolkit, only while the debug tools are on (DebugTools.Enabled): F4 shows the pull of every
/// body at the camera, strongest first (was GravityDebugUI), F3 hides or shows the frame rate (was FPSTest), which is
/// on by default and coloured green at 60 fps or more, yellow from 30 to 60 and red below 30, its worst the lowest since
/// it started (kept until a lower one; loading excluded), with a reminder that F8
/// saves a feedback snapshot. Hidden under the menus.
/// Installed whenever a game scene loads; nothing in the scene.
public class DebugOverlay : MonoBehaviour
{
	// (F4, not Tab: Tab is the HUD's target list)
	private const KeyCode GravityKey = KeyCode.F4;
	private const KeyCode FpsKey = KeyCode.F3;
	private const KeyCode ClockKey = KeyCode.F6;
	/// The clock's rates F6 steps through: the day goes by faster (Majeric, 2026-10-30: "night time comes too soon and
	/// so I can't test"). Time.timeScale steps the same physics more often a frame, so a walker and a parked ship stay
	/// as they are, on foot or near the ground, where the time warp refuses; the frame rate falls as the rate rises
	private static readonly float[] ClockRates = { 1, 5, 20 };
	private const float RefreshSeconds = 0.25f;
	private int _clockRate;
	/// Whether F6 has the clock: from a press until x1 has been written, so nothing but F6 is overruled at x1
	private bool _clockHeld;
	private const int FrameWindow = 30;
	private static readonly Color GoodColour = new Color(0.36f, 0.95f, 0.45f);
	private static readonly Color FairColour = new Color(1f, 0.85f, 0.25f);
	private static readonly Color PoorColour = new Color(1f, 0.35f, 0.3f);

	private static DebugOverlay _instance;

	private VisualElement _panel;
	private Label _fps;
	private Label _streaming;
	private Label _gravity;
	private bool _showGravity;
	private bool _showFps = true;
	private float _refreshAt;
	private readonly float[] _frameTimes = new float[FrameWindow];
	private int _frame;

	/// The worst frame since the readout started, kept until a worse one comes (Majeric, 2026-10-26: "'Worst' shouldn't
	/// change.. unless it gets lower"); the first seconds of a scene, while it loads, don't count
	private float _worst;
	private float _countFrom;
	private const float SettleSeconds = 5;
	private readonly StringBuilder _text = new();
	private readonly List<(float acceleration, string name)> _pulls = new();

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	private static void Install()
	{
		SceneManager.sceneLoaded -= OnSceneLoaded;
		SceneManager.sceneLoaded += OnSceneLoaded;
		InstallInScene();
	}

	private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
	{
		InstallInScene();
		if (_instance)
		{
			_instance.ResetWorst();
			_instance.ResetStreaming();
		}
	}

	private void ResetWorst()
	{
		_worst = 0;
		_countFrom = Time.unscaledTime + SettleSeconds;
	}

	private static void InstallInScene()
	{
		if (_instance || !FindFirstObjectByType<NBodySimulation>())
		{
			return;
		}
		var go = new GameObject("Debug Overlay");
		go.SetActive(false);
		var overlay = go.AddComponent<DebugOverlay>();
		overlay.ResetWorst();
		var document = GamePanels.AddDocument(go, GamePanels.Create("Debug Overlay Panel Settings", 20), "Game/DebugOverlay");
		go.SetActive(true);

		var root = document.rootVisualElement;
		root.pickingMode = PickingMode.Ignore;
		overlay._panel = root.Q("debug");
		overlay._fps = root.Q<Label>("debug-fps");
		overlay._streaming = root.Q<Label>("debug-streaming");
		overlay.ResetStreaming();
		overlay._gravity = root.Q<Label>("debug-gravity");
		_instance = overlay;
	}

	private void OnDestroy()
	{
		if (_instance == this)
		{
			_instance = null;
		}
	}

	private void Update()
	{
		if (_panel == null)
		{
			return;
		}

		_frameTimes[_frame++ % FrameWindow] = Time.unscaledDeltaTime;
		if (Time.unscaledTime >= _countFrom && Time.timeScale > 0)
		{
			_worst = Mathf.Max(_worst, Time.unscaledDeltaTime);
		}
		var enabledTools = DebugTools.Enabled;
		if (enabledTools && Input.GetKeyDown(ClockKey) && Frontend.Instance && Frontend.Instance.CurrentPage == Frontend.Page.Playing)
		{
			_clockRate = (_clockRate + 1) % ClockRates.Length;
			_clockHeld = true;
			OrbitTeleport messages = Ship.Flown ? Ship.Flown.GetComponent<OrbitTeleport>() : null;
			if (messages)
			{
				messages.ShowMessage($"Clock x{ClockRates[_clockRate]:0}");
			}
		}
		// Each frame, as the menus put the clock back to 1 (or stop it) when they close and open
		if (_clockHeld && Time.timeScale > 0 && Frontend.Instance && Frontend.Instance.CurrentPage == Frontend.Page.Playing)
		{
			Time.timeScale = ClockRates[_clockRate];
			_clockHeld = _clockRate > 0;
		}
		if (enabledTools && Input.GetKeyDown(GravityKey))
		{
			_showGravity = !_showGravity;
		}
		if (enabledTools && Input.GetKeyDown(FpsKey))
		{
			_showFps = !_showFps;
			ResetWorst();
		}

		var showFps = enabledTools && _showFps;
		var showGravity = enabledTools && _showGravity;
		var shown = (showFps || showGravity) && Time.timeScale > 0;
		_panel.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;
		if (!shown || Time.unscaledTime < _refreshAt)
		{
			return;
		}
		_refreshAt = Time.unscaledTime + RefreshSeconds;

		_fps.style.display = showFps ? DisplayStyle.Flex : DisplayStyle.None;
		if (showFps)
		{
			_fps.text = FrameRateText();
			_fps.style.color = FrameRateColour();
		}

		_streaming.style.display = showFps ? DisplayStyle.Flex : DisplayStyle.None;
		if (showFps)
		{
			_streaming.text = StreamingText();
		}

		_gravity.style.display = showGravity ? DisplayStyle.Flex : DisplayStyle.None;
		if (showGravity)
		{
			_gravity.text = GravityText();
		}
	}

	/// What the frame rate and cells-loading readouts show now, for a snapshot's text (FeedbackSnapshot); empty when
	/// there is no overlay. The frame rate is worked out afresh, so it is there with the readout switched off
	public static string Readout
	{
		get
		{
			if (!_instance || _instance._fps == null)
			{
				return "";
			}

			string rate = _instance.FrameRateText();
			int keys = rate.IndexOf("\nF7", System.StringComparison.Ordinal);
			string loading = _instance._streaming != null ? _instance._streaming.text : "";
			return (keys >= 0 ? rate.Substring(0, keys) : rate) + (string.IsNullOrEmpty(loading) ? "" : "\n" + loading);
		}
	}

	private string FrameRateText()
	{
		var count = Mathf.Min(_frame, FrameWindow);
		if (count == 0)
		{
			return "";
		}
		float sum = 0, best = float.MaxValue;
		for (var i = 0; i < count; i++)
		{
			var dt = _frameTimes[i];
			sum += dt;
			best = Mathf.Min(best, dt);
		}
		float worst = _worst > 0 ? _worst : sum / count;

		var average = sum / count;
		_text.Clear();
		_text.Append("FPS  ").Append((1 / average).ToString("F0"));
		_text.Append("   best ").Append((1 / Mathf.Max(best, 1e-5f)).ToString("F0"));
		_text.Append("   worst ").Append((1 / Mathf.Max(worst, 1e-5f)).ToString("F0"));
		_text.Append("\nFrame  ").Append((average * 1000).ToString("F1")).Append(" ms");
		_text.Append("\nF7 jumps to a cell, F8 saves a snapshot, F9 the cell from above");
		return _text.ToString();
	}

	// ---- The cells loading (Majeric, 2026-11-04: "indicate a count of cells currently loading and I also think there
	// needs to be a metric of something that's been abandoned")

	/// The streamers, found again every few seconds rather than searched for on each refresh
	private Layout.LayoutCellGround[] _grounds = System.Array.Empty<Layout.LayoutCellGround>();
	private Layout.LayoutEdges[] _edges = System.Array.Empty<Layout.LayoutEdges>();
	private Layout.LayoutRivers[] _rivers = System.Array.Empty<Layout.LayoutRivers>();
	private Layout.LayoutWoods[] _woods = System.Array.Empty<Layout.LayoutWoods>();
	private float _findAt;
	private const float FindSeconds = 2;

	/// The abandoned totals at each refresh, round a ring, for how many in the last RateSeconds
	private const float RateSeconds = 10;
	private const int RateSamples = (int)(RateSeconds / RefreshSeconds);
	private readonly int[] _edgesAbandoned = new int[RateSamples];
	private readonly int[] _riversAbandoned = new int[RateSamples];
	private int _sample;
	private int _edgesAtLoad, _riversAtLoad;

	/// The totals count from here: a scene load
	private void ResetStreaming()
	{
		_edgesAtLoad = Layout.LayoutEdges.Abandoned;
		_riversAtLoad = Layout.LayoutRivers.Abandoned;
		for (int i = 0; i < RateSamples; i++)
		{
			_edgesAbandoned[i] = _edgesAtLoad;
			_riversAbandoned[i] = _riversAtLoad;
		}
		_findAt = 0;
	}

	/// Each streamer's cells being built and waiting, and the builds abandoned (taken down before they finished, their
	/// cell gone out of reach): since the scene loaded and in the last ten seconds. The fine ground's rounds and the
	/// woods' plans always finish, so only the edges and the rivers can abandon one
	private string StreamingText()
	{
		if (Time.unscaledTime >= _findAt)
		{
			_findAt = Time.unscaledTime + FindSeconds;
			_grounds = FindObjectsByType<Layout.LayoutCellGround>(FindObjectsSortMode.None);
			_edges = FindObjectsByType<Layout.LayoutEdges>(FindObjectsSortMode.None);
			_rivers = FindObjectsByType<Layout.LayoutRivers>(FindObjectsSortMode.None);
			_woods = FindObjectsByType<Layout.LayoutWoods>(FindObjectsSortMode.None);
		}

		int groundBuilding = 0, groundWaiting = 0, edgesBuilding = 0, edgesWaiting = 0;
		int riversBuilding = 0, riversWaiting = 0, woodsBuilding = 0, woodsWaiting = 0;
		foreach (Layout.LayoutCellGround g in _grounds)
		{
			if (g)
			{
				groundBuilding += g.Building;
				groundWaiting += g.Waiting;
			}
		}
		foreach (Layout.LayoutEdges e in _edges)
		{
			if (e)
			{
				edgesBuilding += e.Building;
				edgesWaiting += e.Waiting;
			}
		}
		foreach (Layout.LayoutRivers r in _rivers)
		{
			if (r)
			{
				riversBuilding += r.Building;
				riversWaiting += r.Waiting;
			}
		}
		foreach (Layout.LayoutWoods w in _woods)
		{
			if (w)
			{
				woodsBuilding += w.Building;
				woodsWaiting += w.Waiting;
			}
		}

		int edgesNow = Layout.LayoutEdges.Abandoned, riversNow = Layout.LayoutRivers.Abandoned;
		_sample = (_sample + 1) % RateSamples;
		int edgesRecent = edgesNow - _edgesAbandoned[_sample], riversRecent = riversNow - _riversAbandoned[_sample];
		_edgesAbandoned[_sample] = edgesNow;
		_riversAbandoned[_sample] = riversNow;

		_text.Clear();
		_text.Append("Cells loading: building + waiting");
		_text.Append("\n  ground ").Append(groundBuilding).Append(" + ").Append(groundWaiting);
		_text.Append("   edges ").Append(edgesBuilding).Append(" + ").Append(edgesWaiting);
		_text.Append("\n  rivers ").Append(riversBuilding).Append(" + ").Append(riversWaiting);
		_text.Append("   woods ").Append(woodsBuilding).Append(" + ").Append(woodsWaiting);
		// The railway's and the stand-ins' own lanes, from the loaders (the edges' counts above are their lane alone)
		int railBuilding = 0, railWaiting = 0, standInsBuilding = 0, standInsWaiting = 0;
		foreach (Layout.CellLoader loader in Layout.CellLoader.All)
		{
			if (loader)
			{
				railBuilding += loader.UnderWay(Layout.FrameBudget.Builder.Rail);
				railWaiting += loader.Waiting(Layout.FrameBudget.Builder.Rail);
				standInsBuilding += loader.UnderWay(Layout.FrameBudget.Builder.StandIns);
				standInsWaiting += loader.Waiting(Layout.FrameBudget.Builder.StandIns);
			}
		}
		_text.Append("\n  rail ").Append(railBuilding).Append(" + ").Append(railWaiting);
		_text.Append("   stand-ins ").Append(standInsBuilding).Append(" + ").Append(standInsWaiting);
		_text.Append("\nAbandoned since load (last 10 s)");
		_text.Append("\n  edges ").Append(edgesNow - _edgesAtLoad).Append(" (").Append(edgesRecent).Append(')');
		_text.Append("   rivers ").Append(riversNow - _riversAtLoad).Append(" (").Append(riversRecent).Append(')');
		foreach (Layout.CellLoader loader in Layout.CellLoader.All)
		{
			if (loader)
			{
				_text.Append("\nLoader, ").Append(loader.host.Body.bodyName).Append(": ").Append(loader.Report);
			}
		}
		return _text.ToString();
	}

	/// Green at 60 fps or more, yellow from 30 to 60, red below 30 (by the average over the window)
	private Color FrameRateColour()
	{
		int count = Mathf.Min(_frame, FrameWindow);
		if (count == 0)
		{
			return GoodColour;
		}

		float sum = 0;
		for (int i = 0; i < count; i++)
		{
			sum += _frameTimes[i];
		}

		float fps = count / Mathf.Max(sum, 1e-5f);
		if (fps >= 60)
		{
			return GoodColour;
		}

		return fps >= 30 ? FairColour : PoorColour;
	}

	/// The pull of every body at the camera, strongest first
	private string GravityText()
	{
		var cam = Camera.main;
		if (!cam)
		{
			return "No camera";
		}
		var point = cam.transform.position;
		_pulls.Clear();
		foreach (var body in GameWorld.Current.Bodies)
		{
			if (!body)
			{
				continue;
			}
			var sqrDistance = (body.Position - point).sqrMagnitude;
			if (sqrDistance < 1e-6f)
			{
				continue;
			}
			_pulls.Add((Gravity.Acceleration(body.Mass, sqrDistance) * Gravity.CraftScale, body.gameObject.name));
		}

		_pulls.Sort((a, b) => b.acceleration.CompareTo(a.acceleration));
		_text.Clear();
		_text.Append("Acceleration due to bodies (m/s²)");
		foreach (var (acceleration, name) in _pulls)
		{
			_text.Append('\n').Append(name).Append(":  ").Append(acceleration.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture));
		}

		return _text.ToString();
	}
}
