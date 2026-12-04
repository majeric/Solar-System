using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

/// Debug readouts in UI Toolkit, only while the debug tools are on (DebugTools.Enabled). F3 steps the frame rate's
/// readout: a summary (the default: one line, and a second only while cells are loading or builds are being
/// abandoned), the detail (each builder's counts, each loader, the debug keys), then off. The rate is coloured green
/// at 60 fps or more, yellow from 30 to 60 and red below 30, its worst the lowest since it started (kept until a lower
/// one; loading excluded). F4 shows the bodies pulling at the camera, strongest first. A snapshot (F8) takes the full
/// text whatever is shown (Readout). Hidden under the menus.
/// Installed whenever a game scene loads; nothing in the scene.
public class DebugOverlay : MonoBehaviour
{
	// (F4, not Tab: Tab is the HUD's target list)
	/// The clock's rates F6 steps through: the day goes by faster (Majeric, 2026-10-30: "night time comes too soon and
	/// so I can't test"). Time.timeScale steps the same physics more often a frame, so a walker and a parked ship stay
	/// as they are, on foot or near the ground, where the time warp refuses; the frame rate falls as the rate rises
	private static readonly float[] ClockRates = { 1, 5, 20 };
	private const float RefreshSeconds = 0.25f;
	private int _clockRate;
	/// Whether F6 has the clock: from a press until x1 has been written, so nothing but F6 is overruled at x1
	private bool _clockHeld;
	private const int FrameWindow = 30;
	private static readonly Color GoodColour = new(0.36f, 0.95f, 0.45f);
	private static readonly Color FairColour = new(1f, 0.85f, 0.25f);
	private static readonly Color PoorColour = new(1f, 0.35f, 0.3f);

	private static DebugOverlay _instance;

	private VisualElement _panel;
	private Label _fps;
	private Label _streaming;
	private Label _gravity;
	private bool _showGravity;
	/// How much F3 shows: 0 nothing, 1 the summary, 2 the detail
	private int _detail = 1;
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
		if (enabledTools && GameInput.Clock.WasPressedThisFrame() && Frontend.Instance && Frontend.Instance.CurrentPage == Frontend.Page.Playing)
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
		if (enabledTools && GameInput.GravityList.WasPressedThisFrame())
		{
			_showGravity = !_showGravity;
		}
		if (enabledTools && GameInput.FrameRate.WasPressedThisFrame())
		{
			_detail = (_detail + 1) % 3;
			if (_detail == 1)
			{
				ResetWorst();
			}
			_refreshAt = 0;
		}

		var showFps = enabledTools && _detail > 0;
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
			_fps.text = RateLine(_detail > 1);
			_fps.style.color = FrameRateColour();
			Count(true);
		}

		// Quiet when normal: the summary has no second line while nothing is loading
		string loading = showFps ? LoadingLines(_detail > 1) : "";
		_streaming.style.display = loading.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
		if (loading.Length > 0)
		{
			_streaming.text = loading;
		}

		_gravity.style.display = showGravity ? DisplayStyle.Flex : DisplayStyle.None;
		if (showGravity)
		{
			_gravity.text = GravityText();
		}
	}

	/// The frame rate and the cells loading in full, for a snapshot's text (FeedbackSnapshot); empty when there is no
	/// overlay. Worked out afresh and always in the same words, whatever the overlay shows, so snapshots can be searched
	/// and set side by side
	public static string Readout
	{
		get
		{
			if (!_instance || _instance._fps == null)
			{
				return "";
			}

			string rate = _instance.FrameRateText();
			_instance.Count(false);
			return rate + "\n" + _instance.StreamingText();
		}
	}

	/// The average and the shortest frame over the window (s); false before the first frame
	private bool Frames(out float average, out float best)
	{
		int count = Mathf.Min(_frame, FrameWindow);
		average = 0;
		best = float.MaxValue;
		if (count == 0)
		{
			return false;
		}
		float sum = 0;
		for (int i = 0; i < count; i++)
		{
			sum += _frameTimes[i];
			best = Mathf.Min(best, _frameTimes[i]);
		}
		average = sum / count;
		return true;
	}

	/// The overlay's first line: "62 fps   16.1 ms   worst 41", with the best as well in the detail
	private string RateLine(bool detail)
	{
		if (!Frames(out float average, out float best))
		{
			return "";
		}
		float worst = _worst > 0 ? _worst : average;
		_text.Clear();
		_text.Append((1 / average).ToString("F0")).Append(" fps   ").Append((average * 1000).ToString("F1")).Append(" ms");
		if (detail)
		{
			_text.Append("   best ").Append((1 / Mathf.Max(best, 1e-5f)).ToString("F0"));
		}
		_text.Append("   worst ").Append((1 / Mathf.Max(worst, 1e-5f)).ToString("F0"));
		return _text.ToString();
	}

	private string FrameRateText()
	{
		if (!Frames(out float average, out float best))
		{
			return "";
		}
		float worst = _worst > 0 ? _worst : average;
		_text.Clear();
		_text.Append("FPS  ").Append((1 / average).ToString("F0"));
		_text.Append("   best ").Append((1 / Mathf.Max(best, 1e-5f)).ToString("F0"));
		_text.Append("   worst ").Append((1 / Mathf.Max(worst, 1e-5f)).ToString("F0"));
		_text.Append("\nFrame  ").Append((average * 1000).ToString("F1")).Append(" ms");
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

	/// The builders, in the order the readouts list them
	private static readonly string[] Lanes = { "ground", "edges", "rivers", "woods", "rail", "stand-ins" };
	private readonly int[] _building = new int[6], _waiting = new int[6];
	private int _edgesTotal, _riversTotal, _edgesRecent, _riversRecent;

	/// Counts each builder's cells being built and waiting, and the builds abandoned (taken down before they finished,
	/// their cell gone out of reach): since the scene loaded and in the last ten seconds. The fine ground's rounds and
	/// the woods' plans always finish, so only the edges and the rivers can abandon one. A sample moves the ten
	/// seconds on: once a refresh, not for a snapshot
	private void Count(bool sample)
	{
		if (Time.unscaledTime >= _findAt)
		{
			_findAt = Time.unscaledTime + FindSeconds;
			_grounds = FindObjectsByType<Layout.LayoutCellGround>(FindObjectsSortMode.None);
			_edges = FindObjectsByType<Layout.LayoutEdges>(FindObjectsSortMode.None);
			_rivers = FindObjectsByType<Layout.LayoutRivers>(FindObjectsSortMode.None);
			_woods = FindObjectsByType<Layout.LayoutWoods>(FindObjectsSortMode.None);
		}

		System.Array.Clear(_building, 0, _building.Length);
		System.Array.Clear(_waiting, 0, _waiting.Length);
		foreach (Layout.LayoutCellGround g in _grounds)
		{
			if (g)
			{
				_building[0] += g.Building;
				_waiting[0] += g.Waiting;
			}
		}
		foreach (Layout.LayoutEdges e in _edges)
		{
			if (e)
			{
				_building[1] += e.Building;
				_waiting[1] += e.Waiting;
			}
		}
		foreach (Layout.LayoutRivers r in _rivers)
		{
			if (r)
			{
				_building[2] += r.Building;
				_waiting[2] += r.Waiting;
			}
		}
		foreach (Layout.LayoutWoods w in _woods)
		{
			if (w)
			{
				_building[3] += w.Building;
				_waiting[3] += w.Waiting;
			}
		}

		// The railway's and the stand-ins' own lanes, from the loaders (the edges' counts above are their lane alone)
		foreach (Layout.CellLoader loader in Layout.CellLoader.All)
		{
			if (loader)
			{
				_building[4] += loader.UnderWay(Layout.FrameBudget.Builder.Rail);
				_waiting[4] += loader.Waiting(Layout.FrameBudget.Builder.Rail);
				_building[5] += loader.UnderWay(Layout.FrameBudget.Builder.StandIns);
				_waiting[5] += loader.Waiting(Layout.FrameBudget.Builder.StandIns);
			}
		}

		int edgesNow = Layout.LayoutEdges.Abandoned, riversNow = Layout.LayoutRivers.Abandoned;
		int oldest = (_sample + 1) % RateSamples;
		_edgesTotal = edgesNow - _edgesAtLoad;
		_riversTotal = riversNow - _riversAtLoad;
		_edgesRecent = edgesNow - _edgesAbandoned[oldest];
		_riversRecent = riversNow - _riversAbandoned[oldest];
		if (sample)
		{
			_sample = oldest;
			_edgesAbandoned[_sample] = edgesNow;
			_riversAbandoned[_sample] = riversNow;
		}
	}

	/// The counts in full, in the words a snapshot has always had (they are searched for)
	private string StreamingText()
	{
		_text.Clear();
		_text.Append("Cells loading: building + waiting");
		for (int i = 0; i < Lanes.Length; i++)
		{
			_text.Append(i % 2 == 0 ? "\n  " : "   ").Append(Lanes[i]).Append(' ').Append(_building[i]).Append(" + ").Append(_waiting[i]);
		}
		_text.Append("\nAbandoned since load (last 10 s)");
		_text.Append("\n  edges ").Append(_edgesTotal).Append(" (").Append(_edgesRecent).Append(')');
		_text.Append("   rivers ").Append(_riversTotal).Append(" (").Append(_riversRecent).Append(')');
		foreach (Layout.CellLoader loader in Layout.CellLoader.All)
		{
			if (loader)
			{
				_text.Append("\nLoader, ").Append(loader.host.Body.bodyName).Append(": ").Append(loader.Report);
			}
		}
		return _text.ToString();
	}

	/// What the overlay shows under the frame rate. The summary: one line while cells are loading ("Loading 3 building,
	/// 12 waiting") and one while builds are being abandoned, else nothing. The detail: every builder's counts, the
	/// abandoned, a line for each loader and the debug keys
	private string LoadingLines(bool detail)
	{
		_text.Clear();
		if (!detail)
		{
			int building = 0, waiting = 0;
			for (int i = 0; i < Lanes.Length; i++)
			{
				building += _building[i];
				waiting += _waiting[i];
			}
			if (building + waiting > 0)
			{
				_text.Append("Loading ").Append(building).Append(" building, ").Append(waiting).Append(" waiting");
			}
			if (_edgesRecent + _riversRecent > 0)
			{
				_text.Append(_text.Length > 0 ? "\n" : "").Append("Abandoned ").Append(_edgesRecent + _riversRecent).Append(" in 10 s");
			}
			return _text.ToString();
		}

		_text.Append("Loading: building + waiting");
		for (int i = 0; i < Lanes.Length; i++)
		{
			_text.Append(i % 3 == 0 ? "\n" : "   ").Append(Lanes[i]).Append(' ').Append(_building[i]).Append(" + ").Append(_waiting[i]);
		}
		_text.Append("\nAbandoned: edges ").Append(_edgesTotal).Append(" (").Append(_edgesRecent).Append(" in 10 s)");
		_text.Append("   rivers ").Append(_riversTotal).Append(" (").Append(_riversRecent).Append(" in 10 s)");
		foreach (Layout.CellLoader loader in Layout.CellLoader.All)
		{
			if (loader)
			{
				_text.Append('\n').Append(loader.host.Body.bodyName).Append(": ").Append(loader.Brief);
			}
		}
		_text.Append("\nF7 cell   F8 snapshot   F9 from above");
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

	private const int MostPulls = 6;
	private const float LeastPull = 0.005f;

	/// The bodies pulling at the camera, strongest first: the few that matter, not the whole system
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
		_text.Append("Pull (m/s²)");
		for (int i = 0; i < _pulls.Count && i < MostPulls; i++)
		{
			(float acceleration, string name) = _pulls[i];
			if (i > 0 && acceleration < LeastPull)
			{
				break;
			}
			_text.Append('\n').Append(name).Append(":  ").Append(acceleration.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture));
		}

		return _text.ToString();
	}
}
