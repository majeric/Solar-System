using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UIElements;

/// An in-game console along the bottom of the screen (Majeric, 2026-10-03): the key under Escape (`) shows and hides
/// it. Anything can write a line to it (GameConsole.Log); the first to do so is the audio, every sound as it starts
/// (GameAudio, AudioEmitter, MusicDirector). It listens in the editor and with the debug tools on, across scenes.
public class GameConsole : MonoBehaviour
{
	private const KeyCode ToggleKey = KeyCode.BackQuote;
	private const int Keep = 300, Shown = 16;

	private static readonly List<string> Lines = new();
	private static GameConsole _instance;

	private VisualElement _panel;
	private Label _text;
	private bool _shown, _dirty;
	private readonly StringBuilder _builder = new();

	/// Whether lines are kept (in the editor, or with the debug tools on): callers can skip building a line otherwise
	public static bool Listening => Application.isEditor || DebugTools.Enabled;

	/// A line in the console: the time (real minutes and seconds since the game started), what it's about, and the text
	public static void Log(string about, string text)
	{
		if (!Listening)
		{
			return;
		}
		float t = Time.unscaledTime;
		Lines.Add($"{(int)(t / 60):00}:{t % 60:00.0}  {about,-6} {text}");
		if (Lines.Count > Keep)
		{
			Lines.RemoveRange(0, Lines.Count - Keep);
		}
		if (_instance)
		{
			_instance._dirty = true;
		}
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
	private static void Install()
	{
		Lines.Clear();
		if (_instance)
		{
			return;
		}
		GameObject go = new GameObject("Game Console");
		DontDestroyOnLoad(go);
		go.SetActive(false);
		GameConsole console = go.AddComponent<GameConsole>();
		UIDocument document = go.AddComponent<UIDocument>();
		// Under the frontend's menus (100), over the HUD and the prompts
		document.panelSettings = GamePanels.Create("Game Console Panel Settings", 90);
		go.SetActive(true);
		console.Build(document.rootVisualElement);
		_instance = console;
	}

	private void Build(VisualElement root)
	{
		root.pickingMode = PickingMode.Ignore;
		_panel = new VisualElement { name = "game-console", pickingMode = PickingMode.Ignore };
		IStyle s = _panel.style;
		s.position = Position.Absolute;
		s.left = 0;
		s.right = 0;
		s.bottom = 0;
		s.height = 330;
		s.paddingLeft = 14;
		s.paddingRight = 14;
		s.paddingTop = 8;
		s.paddingBottom = 8;
		s.backgroundColor = new Color(0.02f, 0.05f, 0.06f, 0.78f);
		s.borderTopWidth = 1;
		s.borderTopColor = new Color(0.3f, 0.75f, 0.7f, 0.6f);
		s.justifyContent = Justify.FlexEnd;
		s.display = DisplayStyle.None;
		_text = new Label { pickingMode = PickingMode.Ignore };
		_text.style.fontSize = 15;
		_text.style.color = new Color(0.78f, 0.95f, 0.92f);
		_text.style.whiteSpace = WhiteSpace.Normal;
		_text.style.unityTextAlign = TextAnchor.LowerLeft;
		_panel.Add(_text);
		root.Add(_panel);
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
		if (Listening && Input.GetKeyDown(ToggleKey))
		{
			_shown = !_shown;
			_panel.style.display = _shown ? DisplayStyle.Flex : DisplayStyle.None;
			_dirty = true;
		}

		if (!_shown || !_dirty)
		{
			return;
		}
		_dirty = false;
		_builder.Clear();
		if (Lines.Count == 0)
		{
			_builder.Append("(nothing yet)");
		}
		for (int i = Mathf.Max(0, Lines.Count - Shown); i < Lines.Count; i++)
		{
			if (_builder.Length > 0)
			{
				_builder.Append('\n');
			}
			_builder.Append(Lines[i]);
		}

		_text.text = _builder.ToString();
	}
}
