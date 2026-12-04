using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

/// In-game prompts in UI Toolkit, in the frontend's look: "Press F to fly" becomes a key cap and an action at the
/// bottom of the view, fading in and out. Replaces Lague's TextMeshPro prompt (GameUI routes its messages here).
/// Installed whenever a game scene loads (the frontend reloads the scene for a new game); nothing in the scene.
public class GameOverlay : MonoBehaviour
{
	private const string UiFolder = "Game/";
	private const float PromptTime = 3;

	public static GameOverlay Instance { get; private set; }

	private UIDocument _document;
	private VisualElement _prompt;
	private Label _key;
	private Label _action;
	private float _promptUntil;
	private string _lastPrompt;
	private int _lastPromptKeys = -1;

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
		if (Instance || !FindFirstObjectByType<GameUI>())
		{
			return;
		}
		new GameObject("Game Overlay").AddComponent<GameOverlay>();
	}

	private void Awake()
	{
		Instance = this;
		// Over the HUD (10), under the frontend's menus (100)
		gameObject.SetActive(false);
		_document = GamePanels.AddDocument(gameObject, GamePanels.Create("Game Overlay Panel Settings", 50), UiFolder + "GameOverlay");
		gameObject.SetActive(true);

		var root = _document.rootVisualElement;
		root.pickingMode = PickingMode.Ignore;
		_prompt = root.Q("prompt");
		_key = root.Q<Label>("prompt-key");
		_action = root.Q<Label>("prompt-action");
	}

	private void OnDestroy()
	{
		if (Instance == this)
		{
			Instance = null;
		}
	}

	/// Shows a prompt for a few seconds. "Press F to fly" is split into its key and action; anything else is shown whole
	public void ShowPrompt(string text)
	{
		if (_prompt == null)
		{
			return;
		}
		// Prompts are often repeated every frame while the player stands at something: only the time is renewed
		if (text == _lastPrompt && _lastPromptKeys == GameInput.Version)
		{
			_promptUntil = Time.unscaledTime + PromptTime;
			return;
		}
		_lastPrompt = text;
		_lastPromptKeys = GameInput.Version;
		var match = Regex.Match(text ?? "", @"^Press\s+(\S+)\s+to\s+(.+)$", RegexOptions.IgnoreCase);
		if (match.Success)
		{
			// Every prompt is written "Press F to ...": F stands for the interact key, whichever key the player has it on
			string key = match.Groups[1].Value.ToUpperInvariant();
			_key.text = key == "F" ? GameInput.KeyName(GameInput.Interact).ToUpperInvariant() : key;
			var action = match.Groups[2].Value;
			_action.text = char.ToUpperInvariant(action[0]) + action.Substring(1);
			_key.style.display = DisplayStyle.Flex;
		}
		else
		{
			_action.text = text;
			_key.style.display = DisplayStyle.None;
		}

		_promptUntil = Time.unscaledTime + PromptTime;
	}

	public void HidePrompt()
	{
		_promptUntil = 0;
	}

	private void Update()
	{
		if (_prompt == null)
		{
			return;
		}
		// Hidden under the menus (the world is paused behind them)
		var shown = Time.unscaledTime < _promptUntil && Time.timeScale > 0 && !Hud.ScreenClear;
		_prompt.EnableInClassList("go-prompt--shown", shown);
	}
}
