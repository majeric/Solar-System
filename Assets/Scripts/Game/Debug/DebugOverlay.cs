using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

/// Debug readouts in UI Toolkit, only while the debug tools are on (DebugTools.Enabled): F4 shows the pull of every
/// body at the camera, strongest first (was GravityDebugUI), F3 the frame rate (was FPSTest). Hidden under the menus.
/// Installed whenever a game scene loads; nothing in the scene.
public class DebugOverlay : MonoBehaviour
{
	// (F4, not Tab: Tab is the HUD's target list)
	private const KeyCode GravityKey = KeyCode.F4;
	private const KeyCode FpsKey = KeyCode.F3;
	private const float RefreshSeconds = 0.25f;
	private const int FrameWindow = 30;

	private static DebugOverlay _instance;

	private VisualElement _panel;
	private Label _fps;
	private Label _gravity;
	private bool _showGravity;
	private bool _showFps;
	private float _refreshAt;
	private readonly float[] _frameTimes = new float[FrameWindow];
	private int _frame;
	private readonly StringBuilder _text = new();
	private readonly List<(float acceleration, string name)> _pulls = new();

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	private static void Install()
	{
		SceneManager.sceneLoaded -= OnSceneLoaded;
		SceneManager.sceneLoaded += OnSceneLoaded;
		InstallInScene();
	}

	private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => InstallInScene();

	private static void InstallInScene()
	{
		if (_instance || !FindFirstObjectByType<NBodySimulation>())
		{
			return;
		}
		var go = new GameObject("Debug Overlay");
		go.SetActive(false);
		var overlay = go.AddComponent<DebugOverlay>();
		var document = GamePanels.AddDocument(go, GamePanels.Create("Debug Overlay Panel Settings", 20), "Game/DebugOverlay");
		go.SetActive(true);

		var root = document.rootVisualElement;
		root.pickingMode = PickingMode.Ignore;
		overlay._panel = root.Q("debug");
		overlay._fps = root.Q<Label>("debug-fps");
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
		var enabledTools = DebugTools.Enabled;
		if (enabledTools && Input.GetKeyDown(GravityKey))
		{
			_showGravity = !_showGravity;
		}
		if (enabledTools && Input.GetKeyDown(FpsKey))
		{
			_showFps = !_showFps;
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
		}

		_gravity.style.display = showGravity ? DisplayStyle.Flex : DisplayStyle.None;
		if (showGravity)
		{
			_gravity.text = GravityText();
		}
	}

	private string FrameRateText()
	{
		var count = Mathf.Min(_frame, FrameWindow);
		if (count == 0)
		{
			return "";
		}
		float sum = 0, best = float.MaxValue, worst = 0;
		for (var i = 0; i < count; i++)
		{
			var dt = _frameTimes[i];
			sum += dt;
			best = Mathf.Min(best, dt);
			worst = Mathf.Max(worst, dt);
		}

		var average = sum / count;
		_text.Clear();
		_text.Append("FPS  ").Append((1 / average).ToString("F0"));
		_text.Append("   best ").Append((1 / Mathf.Max(best, 1e-5f)).ToString("F0"));
		_text.Append("   worst ").Append((1 / Mathf.Max(worst, 1e-5f)).ToString("F0"));
		_text.Append("\nFrame  ").Append((average * 1000).ToString("F1")).Append(" ms");
		return _text.ToString();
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
		foreach (var body in NBodySimulation.Bodies)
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
			_pulls.Add((Universe.gravitationalConstant * body.Mass / sqrDistance, body.gameObject.name));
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
