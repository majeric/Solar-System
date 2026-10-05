using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;

/// The game's frontend: splash, home, settings, loading screen and pause menu, with a confirmation dialog over any of
/// them, and saving and loading the game. One object, kept across scene loads.
///
/// Launched from the Frontend scene (build index 0): Splash -&gt; Home (Continue | New game | Settings | Quit). New game or
/// Continue brings the loading screen up and loads the game scene; the planets are built behind it, the world runs
/// for a moment to settle, a save is applied, and the curtain lifts: Playing &lt;-&gt; Paused. Pause's "Quit to home" goes
/// back to the Frontend scene.
/// Started in the game scene itself (Play in LargeSolarSystem in the editor, the physics tests): straight to the loading
/// screen, then Playing.
///
/// The planets used to generate all at once in the scene's first frame, before anything could be drawn. The frontend
/// holds their generators back before their Start and lets one through each frame, so the loading screen is up from
/// the first frame and shows progress (see PrepareWorld).
///
/// This file is the flow (states, loading, saving); Frontend.Screens.cs is the UI Toolkit side.
public partial class Frontend : MonoBehaviour
{
	public const string MenuScene = "Frontend";
	public const string MenuScenePath = "Assets/Scenes/Frontend.unity";
	public const string GameScene = "LargeSolarSystem";
	public const string GameScenePath = "Assets/Scenes/LargeSolarSystem.unity";
	/// The multiplayer game, loaded for everyone when the lobby's host launches
	public const string NetworkScene = "NetworkTest";
	public const string NetworkScenePath = "Assets/Scenes/NetworkTest.unity";

	public static Frontend Instance { get; private set; }

	/// Build the planets one per frame behind the loading screen. Off: they build in the scene's first frame as before
	public static bool StagedGeneration = true;

	/// Game seconds the world runs behind the loading screen once built: the astronaut settles, and the cats and the
	/// space elevator appear (they wait a second or two of game time before placing themselves)
	private const float WarmUpSeconds = 2.5f;
	private const float SettleAfterRestoreSeconds = 0.5f;
	private const float SplashSeconds = 3.2f;
	/// How long the curtain takes to close (matches .fe-curtain's transition in Frontend.uss)
	private const float CurtainSeconds = 0.8f;

	/// Public for the music and sound (GameAudio, MusicDirector), which follow the page showing
	public enum Page { Splash, Home, Loading, Playing, Paused }

	private enum LoadStage { None, LoadingScene, Generating, Settling, WarmingUp, Applying, Ready }

	private Page _page = Page.Splash;
	private float _pageStart;

	/// The page showing: the music picks its mood from it, and the world's sounds pause under the pause menu
	public Page CurrentPage => _page;

	// ---- loading
	private LoadStage _stage = LoadStage.None;
	private AsyncOperation _sceneLoad;
	private readonly List<CelestialBodyGenerator> _toGenerate = new();
	private readonly List<Behaviour> _heldBack = new();
	private int _generatorCount;
	private int _prepareFrame;
	private int _settleFrames;
	private float _warmFrom, _warmUntil, _warmSeconds;
	private string _status = "";
	private SaveData _pendingSave;

	// ---- the world (only in the game scene)
	private Ship _ship;
	private PlayerController _player;
	private readonly List<InputSettings> _inputs = new();
	private readonly List<Behaviour> _frozen = new();
	private int _escapeFrame = -1;
	private bool _reportedLoaded;

	private static bool InMultiplayerGame => Lobby.Instance && Lobby.Instance.InGame;
	private int _handledScene;   // the scene already set up (sceneLoaded can also arrive for the one we started in)

	private static bool InMenuScene => SceneManager.GetActiveScene().name == MenuScene;

	// =================================================================== install
	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	private static void Install()
	{
		if (Instance || !InMenuScene && !IsGameScene())
		{
			return;
		}

		GameObject go = new GameObject("Frontend");
		DontDestroyOnLoad(go);
		go.AddComponent<Frontend>();
	}

	private static bool IsGameScene()
	{
		return FindFirstObjectByType<NBodySimulation>() && FindFirstObjectByType<Ship>() &&
		       FindFirstObjectByType<PlayerController>(FindObjectsInactive.Include) &&
		       !FindFirstObjectByType<PlanetWorkshop>() && !FindFirstObjectByType<BuildingWorkshop>();
	}

	/// For automation: out of the pause menu and into play
	public static void SkipToPlay()
	{
		if (Instance && Instance._page == Page.Paused)
		{
			Instance.EnterPlaying();
		}
	}

	private void Awake()
	{
		Instance = this;
		_handledScene = SceneManager.GetActiveScene().handle;
		SceneManager.sceneLoaded += OnSceneLoaded;
		ListenToLobby(true);
		bool menu = InMenuScene;
		if (!menu)
		{
			// From the installer: after the scene's Awake calls, before any Start, in time to hold the planets back
			PrepareWorld();
		}

		BuildUI();
		if (menu)
		{
			EnterSplash();
		}
		else
		{
			EnterLoading("Charting the solar system");
		}
	}

	private void Start()
	{
		if (_stage == LoadStage.Generating && StagedGeneration)
		{
			// Installers that ran after this one (the camera split's far camera) may have added post-processing
			HoldBackPostProcessing();
		}

		if (InMenuScene)
		{
			TidyMenuScene();
		}
	}

	private void OnDestroy()
	{
		SceneManager.sceneLoaded -= OnSceneLoaded;
		ListenToLobby(false);
		if (Instance == this)
		{
			Instance = null;
			Time.timeScale = 1;
		}
	}

	// =================================================================== frame
	private void Update()
	{
		if (_stage != LoadStage.None && _stage != LoadStage.Ready)
		{
			StepLoading();
		}

		QuickStartTick();

		switch (_page)
		{
			case Page.Splash:
				float elapsed = Time.unscaledTime - _pageStart;
				if (elapsed > SplashSeconds || elapsed > 0.3f && Input.anyKeyDown)
				{
					EnterHome();
				}

				break;
			case Page.Loading:
				UpdateLoadingScreen(LoadProgress(), _status);
				break;
			case Page.Playing:
				if (Input.GetKeyDown(KeyCode.Escape))
				{
					Escape();
				}

				break;
			default:
				// Menus: Escape arrives as a UI event while something's focused; this catches it when nothing is
				if (Input.GetKeyDown(KeyCode.Escape) && !PopupOpen())
				{
					Escape();
				}

				KeepFocus();
				break;
		}

		// The physics tests drive the game themselves and need it running
		if (TestsRunning() && _page == Page.Paused)
		{
			EnterPlaying();
		}
	}

	/// Escape: back out of whatever is open (once per press: it can arrive both as a UI event and from Input)
	private void Escape()
	{
		if (_escapeFrame == Time.frameCount)
		{
			return;
		}

		_escapeFrame = Time.frameCount;
		if (DialogOpen)
		{
			UiSounds.Back();
			Action onEscape = _dialogOnEscape;
			CloseDialog();
			onEscape?.Invoke();
		}
		else if (SettingsOpen)
		{
			UiSounds.Back();
			CloseSettings();
		}
		else if (MultiplayerOpen)
		{
			UiSounds.Back();
			MultiplayerBack();
		}
		else if (_page == Page.Home)
		{
			UiSounds.Click();
			ConfirmQuitGame();
		}
		else if (_page == Page.Paused)
		{
			UiSounds.Back();
			EnterPlaying();
		}
		else if (_page == Page.Playing)
		{
			UiSounds.Click();
			EnterPaused();
		}
	}

	// =================================================================== pages
	private void SetPage(Page page)
	{
		_page = page;
		_pageStart = Time.unscaledTime;
		_escapeFrame = Time.frameCount;   // the press that opened a page doesn't also close it
	}

	private void EnterSplash()
	{
		SetPage(Page.Splash);
		Time.timeScale = 1;
		ShowSplash();
		SetCurtain(true, CurtainMode.Menu);
		SetShade(false);
		ShowCursor(true);
	}

	private void EnterHome()
	{
		SetPage(Page.Home);
		Time.timeScale = 1;
		ShowHome();
		SetCurtain(true, CurtainMode.Menu);
		SetShade(false);
		ShowCursor(true);
		// An invite accepted while starting up or playing: straight to its lobby
		JoinPendingInvite();
	}

	private void EnterLoading(string status)
	{
		SetPage(Page.Loading);
		_status = status;
		ShowLoading();
		SetCurtain(true, CurtainMode.Loading);
		SetShade(false);
		SetHudHidden(true);
		ShowCursor(false);
	}

	private void EnterPaused()
	{
		SetPage(Page.Paused);
		// In a multiplayer game the world can't stop for one player's menu: only their controls do
		if (!InMultiplayerGame)
		{
			Time.timeScale = 0;
		}
		Freeze(true);
		ShowPause();
		SetShade(true);
		ShowCursor(true);
	}

	private void EnterPlaying()
	{
		SetPage(Page.Playing);
		ClearScreens();
		SetCurtain(false, CurtainMode.Loading);
		SetShade(false);
		SetHudHidden(false);
		Time.timeScale = 1;
		Freeze(false);
		ShowCursor(false);
		// The host went while the world was loading: warn now it's showing
		if (_disconnectedWhy != null)
		{
			OnDisconnected(_disconnectedWhy);
		}
	}

	/// Paused: the ship reads the mouse even while paused (and would swing round on resuming), and F would still work
	/// the ship's controls, so both are switched off until play resumes
	private void Freeze(bool frozen)
	{
		if (frozen)
		{
			if (_frozen.Count > 0)
			{
				return;
			}

			if (InMultiplayerGame)
			{
				Ship.InputBlocked = true;
			}
			else if (_ship && _ship.enabled)
			{
				_ship.enabled = false;
				_frozen.Add(_ship);
			}

			foreach (Interactable interactable in FindObjectsByType<Interactable>(FindObjectsSortMode.None))
			{
				if (interactable.enabled)
				{
					interactable.enabled = false;
					_frozen.Add(interactable);
				}
			}
		}
		else
		{
			Ship.InputBlocked = false;
			foreach (Behaviour behaviour in _frozen)
			{
				if (behaviour)
				{
					behaviour.enabled = true;
				}
			}

			_frozen.Clear();
		}
	}

	private void ShowCursor(bool menu)
	{
		if (menu)
		{
			Cursor.lockState = CursorLockMode.None;
			Cursor.visible = true;
			return;
		}

		bool lockCursor = _inputs.Count == 0 || _inputs[0].lockCursor;
		Cursor.lockState = lockCursor ? CursorLockMode.Locked : CursorLockMode.None;
		Cursor.visible = !lockCursor;
	}

	/// The HUD draws on its own canvas whenever the game runs, which it does behind the loading screen; hide it there
	private static void SetHudHidden(bool hidden)
	{
		Hud hud = Hud.Instance;
		if (!hud)
		{
			return;
		}

		Transform canvas = hud.transform.Find("HUD Canvas");
		if (canvas)
		{
			canvas.gameObject.SetActive(!hidden);
		}
	}

	// =================================================================== menu actions
	private void Continue()
	{
		SaveData save = GameSave.Read(out string error);
		if (save == null)
		{
			Notice(error, true);
			return;
		}

		// The progress kept in PlayerPrefs goes back to how it was when saved; the world is loaded afresh and the save
		// applied once it has settled
		Charts.Forget();
		if (!string.IsNullOrEmpty(save.chartedBodies))
		{
			PlayerPrefs.SetString(GameSave.ChartsKey, save.chartedBodies);
		}

		PlayerPrefs.SetString(GameSave.CatsKey, save.catsRescued ?? "");
		PlayerPrefs.Save();
		_pendingSave = save;
		LoadGame();
	}

	private void NewGame()
	{
		bool hasProgress = GameSave.Exists || PlayerPrefs.GetString(GameSave.CatsKey, "").Length > 0 ||
		                   PlayerPrefs.GetString(GameSave.ChartsKey, "").Length > 0;
		if (!hasProgress)
		{
			StartNewGame();
			return;
		}

		Confirm("New expedition",
			GameSave.Exists
				? "Start a new expedition?\nYour saved game, rescued cats and charted bodies will be erased."
				: "Start a new expedition?\nRescued cats and charted bodies will be erased.",
			"Start new expedition", StartNewGame);
	}

	private void StartNewGame()
	{
		GameSave.Delete();
		PlayerPrefs.DeleteKey(GameSave.CatsKey);
		Charts.Forget();
		PlayerPrefs.Save();
		_pendingSave = null;
		LoadGame();
	}

	private void SaveGame()
	{
		if (GameSave.Exists)
		{
			Confirm("Save game", "Overwrite your save?", "Overwrite", WriteSave);
		}
		else
		{
			WriteSave();
		}
	}

	private void WriteSave()
	{
		if (!_ship || !_player)
		{
			Notice("Nothing to save", true);
			return;
		}

		if (GameSave.Write(GameSave.Capture(_ship, _player), out string error))
		{
			Notice("Game saved");
		}
		else
		{
			Notice(error, true);
		}

		RefreshPause();
	}

	private void LoadSave()
	{
		Confirm("Load save", "Load your save?\nUnsaved progress will be lost.", "Load", Continue);
	}

	private void QuitToHome()
	{
		bool session = Lobby.Instance && Lobby.Instance.Now != Lobby.State.None;
		string message = !session ? "Return to the main menu?\nUnsaved progress will be lost."
			: Lobby.Instance.IsHost ? "Return to the main menu?\nThis ends the multiplayer game: everyone else goes back to the main menu."
			: "Return to the main menu?\nYou'll leave the multiplayer game.";
		Confirm("Return to main menu", message, "Return to menu", LoadMenu);
	}

	private void ConfirmQuitGame()
	{
		Confirm("Quit", _page == Page.Paused ? "Quit the game?\nUnsaved progress will be lost." : "Quit the game?", "Quit", QuitApplication);
	}

	private static void QuitApplication()
	{
#if UNITY_EDITOR
		UnityEditor.EditorApplication.isPlaying = false;
#else
		Application.Quit();
#endif
	}

	// =================================================================== scene changes
	/// Loading screen up, then the game scene loads behind it (a save, if any, is applied once the world has settled)
	private void LoadGame(string scene = GameScene, string scenePath = GameScenePath)
	{
		// From the menu the curtain is already closed; from the pause menu it closes over the world first
		bool covered = _page is Page.Home or Page.Splash;
		EnterLoading("Loading the solar system");
		_stage = LoadStage.LoadingScene;
		StartCoroutine(LoadGameWhenCovered(covered ? 0 : CurtainSeconds, scene, scenePath));
	}

	private System.Collections.IEnumerator LoadGameWhenCovered(float wait, string scene, string scenePath)
	{
		float until = Time.unscaledTime + wait;
		while (Time.unscaledTime < until)
		{
			yield return null;
		}

		LeaveWorld();
		_sceneLoad = LoadScene(scene, scenePath);
		if (_sceneLoad == null)
		{
			Debug.LogError($"Frontend: the {scene} scene is missing ({scenePath})");
			_stage = LoadStage.None;
			_pendingSave = null;
			if (InMenuScene)
			{
				EnterHome();
				Notice("The game scene isn't in the build settings", true);
			}
			else
			{
				EnterPlaying();
			}
		}
	}

	/// Back to the Frontend scene, once the curtain has closed over the world
	private void LoadMenu()
	{
		// Out of a multiplayer game too (as the host, this sends the others home)
		if (Lobby.Instance && Lobby.Instance.Now != Lobby.State.None)
		{
			Lobby.Instance.Leave();
		}
		EnterLoading("Returning home");
		_stage = LoadStage.None;
		_pendingSave = null;
		StartCoroutine(LoadMenuWhenCovered());
	}

	private System.Collections.IEnumerator LoadMenuWhenCovered()
	{
		float until = Time.unscaledTime + CurtainSeconds;
		while (Time.unscaledTime < until)
		{
			yield return null;
		}

		LeaveWorld();
		if (LoadScene(MenuScene, MenuScenePath) == null)
		{
			Debug.LogError($"Frontend: the {MenuScene} scene is missing ({MenuScenePath}); staying in the game");
			EnterPlaying();
		}
	}

	/// Nothing of the old world is left paused or switched off: its objects are about to go, and the next scene starts
	/// with time running
	private void LeaveWorld()
	{
		Freeze(false);
		_frozen.Clear();
		_heldBack.Clear();
		_toGenerate.Clear();
		_ship = null;
		_player = null;
		Time.timeScale = 1;
	}

	private static AsyncOperation LoadScene(string sceneName, string scenePath)
	{
		if (Application.CanStreamedLevelBeLoaded(sceneName))
		{
			return SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
		}

#if UNITY_EDITOR
		// Not in the build settings: in the editor, load it by path
		if (UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEditor.SceneAsset>(scenePath))
		{
			return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(scenePath, new LoadSceneParameters(LoadSceneMode.Single));
		}
#endif
		return null;
	}

	/// After the new scene's Awake calls, before its Start calls: the moment the installers run for the first scene
	private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
	{
		if (mode != LoadSceneMode.Single || scene.handle == _handledScene)
		{
			return;
		}

		_handledScene = scene.handle;
		_sceneLoad = null;
		if (scene.name == MenuScene)
		{
			_stage = LoadStage.None;
			Time.timeScale = 1;
			TidyMenuScene();
			EnterHome();
		}
		else if (IsGameScene())
		{
			// Unity runs the [RuntimeInitializeOnLoadMethod] installers only for the first scene
			RunInstallers();
			PrepareWorld();
			HoldBackPostProcessing();
			if (_page != Page.Loading)
			{
				EnterLoading("Charting the solar system");
			}
		}
	}

	/// The installers that look for Camera.main (the camera split, the sun's interior) take the menu scene's camera for
	/// the game's when it's tagged MainCamera; they're only wanted in the game
	private static void TidyMenuScene()
	{
		foreach (CameraSplit split in FindObjectsByType<CameraSplit>(FindObjectsSortMode.None))
		{
			Destroy(split);
		}

		foreach (SunInterior interior in FindObjectsByType<SunInterior>(FindObjectsSortMode.None))
		{
			Destroy(interior);
		}
	}

	private static List<MethodInfo> _installers;

	/// Every parameterless [RuntimeInitializeOnLoadMethod(AfterSceneLoad)] method in the game's code except this one
	/// (the cats, the binary star, the space elevator, the camera split...). Each checks whether it's installed already.
	private static void RunInstallers()
	{
		if (_installers == null)
		{
			_installers = new List<MethodInfo>();
			Type[] types;
			try
			{
				types = typeof(Frontend).Assembly.GetTypes();
			}
			catch (ReflectionTypeLoadException e)
			{
				types = Array.FindAll(e.Types, t => t != null);
			}

			foreach (Type type in types)
			{
				if (type == typeof(Frontend))
				{
					continue;
				}

				foreach (MethodInfo method in type.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
				{
					RuntimeInitializeOnLoadMethodAttribute attribute = method.GetCustomAttribute<RuntimeInitializeOnLoadMethodAttribute>();
					if (attribute != null && attribute.loadType == RuntimeInitializeLoadType.AfterSceneLoad && method.GetParameters().Length == 0)
					{
						_installers.Add(method);
					}
				}
			}
		}

		foreach (MethodInfo installer in _installers)
		{
			try
			{
				installer.Invoke(null, null);
			}
			catch (Exception e)
			{
				Debug.LogException(e);
			}
		}
	}

	// =================================================================== loading the world
	/// Finds the world's pieces and holds the planets' generators back (before their Start, so it must run from the
	/// installer or the sceneLoaded callback), along with what needs them built: the game's start (it looks for
	/// ground to stand on) and the planet post-processing (it reads each planet's generated shape the first time it
	/// draws). They're released once every planet is built.
	private void PrepareWorld()
	{
		FindWorld();
		GameSettings.ApplySaved(_inputs);

		_frozen.Clear();
		_heldBack.Clear();
		_toGenerate.Clear();
		Time.timeScale = 0;

		if (StagedGeneration)
		{
			foreach (CelestialBodyGenerator generator in FindObjectsByType<CelestialBodyGenerator>(FindObjectsSortMode.None))
			{
				if (generator.enabled && generator.gameObject.activeInHierarchy)
				{
					generator.enabled = false;
					_toGenerate.Add(generator);
				}
			}

			foreach (GameSetUp setUp in FindObjectsByType<GameSetUp>(FindObjectsSortMode.None))
			{
				HoldBack(setUp);
			}

			HoldBackPostProcessing();
		}

		// Nearest first: they're the ones that will be in view
		Vector3 eye = Camera.main ? Camera.main.transform.position : Vector3.zero;
		_toGenerate.Sort((a, b) => (a.transform.position - eye).sqrMagnitude.CompareTo((b.transform.position - eye).sqrMagnitude));
		_generatorCount = _toGenerate.Count;
		_prepareFrame = Time.frameCount;
		_stage = LoadStage.Generating;
		SetHudHidden(true);
	}

	private void FindWorld()
	{
		_ship = FindFirstObjectByType<Ship>();
		_player = FindFirstObjectByType<PlayerController>(FindObjectsInactive.Include);
		_inputs.Clear();
		if (_ship && _ship.inputSettings)
		{
			_inputs.Add(_ship.inputSettings);
		}

		if (_player && _player.inputSettings && !_inputs.Contains(_player.inputSettings))
		{
			_inputs.Add(_player.inputSettings);
		}
	}

	private void HoldBack(Behaviour behaviour)
	{
		if (behaviour && behaviour.enabled && !_heldBack.Contains(behaviour))
		{
			behaviour.enabled = false;
			_heldBack.Add(behaviour);
		}
	}

	private void HoldBackPostProcessing()
	{
		foreach (CustomPostProcessing effects in FindObjectsByType<CustomPostProcessing>(FindObjectsSortMode.None))
		{
			HoldBack(effects);
		}
	}

	private void StepLoading()
	{
		switch (_stage)
		{
			case LoadStage.LoadingScene:
				break;   // OnSceneLoaded takes it on

			case LoadStage.Generating:
				// Let the loading screen draw before the first planet (a planet takes a moment or two)
				if (Time.frameCount < _prepareFrame + 2)
				{
					return;
				}

				_toGenerate.RemoveAll(g => !g);
				if (_toGenerate.Count > 0)
				{
					// One planet a frame: it builds in its Start at the next frame, under the label drawn in this one
					CelestialBodyGenerator generator = _toGenerate[0];
					_toGenerate.RemoveAt(0);
					generator.enabled = true;
					CelestialBody body = generator.GetComponentInParent<CelestialBody>();
					_status = "Building " + (body ? body.bodyName : generator.name);
				}
				else
				{
					_stage = LoadStage.Settling;
					_settleFrames = 3;
					_status = "Setting the planets in motion";
				}

				break;

			case LoadStage.Settling:
				if (--_settleFrames > 0)
				{
					return;
				}

				// A multiplayer game: every world starts together, when the host says go (Lobby.Session)
				if (Lobby.Instance && Lobby.Instance.InGame && !Lobby.Instance.WorldReleased)
				{
					if (!_reportedLoaded)
					{
						_reportedLoaded = true;
						Lobby.Instance.ReportLoaded();
					}

					_status = "Waiting for the crew";
					_settleFrames = 1;
					return;
				}

				_reportedLoaded = false;

				foreach (Behaviour behaviour in _heldBack)
				{
					if (behaviour)
					{
						behaviour.enabled = true;
					}
				}

				_heldBack.Clear();
				WarmUp(WarmUpSeconds);
				break;

			case LoadStage.WarmingUp:
				if (Time.time < _warmUntil)
				{
					return;
				}

				if (_pendingSave != null)
				{
					_stage = LoadStage.Applying;
				}
				else
				{
					_stage = LoadStage.Ready;
					EnterPlaying();
				}

				break;

			case LoadStage.Applying:
				_status = "Restoring your save";
				FindWorld();
				string warning = _ship && _player ? GameSave.Apply(_pendingSave, _ship, _player) : "The ship or the astronaut is missing";
				_pendingSave = null;
				if (warning != null)
				{
					Debug.LogWarning("Loading the save: " + warning);
					Notice(warning, true);
				}

				WarmUp(SettleAfterRestoreSeconds);
				break;
		}
	}

	private void WarmUp(float seconds)
	{
		Time.timeScale = 1;
		_warmFrom = LoadProgress();
		_warmSeconds = seconds;
		_warmUntil = Time.time + seconds;
		_stage = LoadStage.WarmingUp;
	}

	private float LoadProgress()
	{
		switch (_stage)
		{
			case LoadStage.LoadingScene:
				return _sceneLoad != null ? 0.25f * Mathf.Clamp01(_sceneLoad.progress / 0.9f) : 0;
			case LoadStage.Generating:
				return _generatorCount == 0 ? 0.75f : 0.25f + 0.5f * (_generatorCount - _toGenerate.Count) / _generatorCount;
			case LoadStage.Settling:
				return 0.76f;
			case LoadStage.WarmingUp:
				return Mathf.Lerp(_warmFrom, 1, 1 - Mathf.Clamp01((_warmUntil - Time.time) / Mathf.Max(_warmSeconds, 0.01f)));
			case LoadStage.Applying:
				return 0.9f;
			case LoadStage.Ready:
				return 1;
			default:
				return 0;
		}
	}

	private static bool TestsRunning()
	{
#if UNITY_EDITOR
		return PhysicsTests.Status != null && PhysicsTests.Status.StartsWith("running");
#else
		return false;
#endif
	}
}
