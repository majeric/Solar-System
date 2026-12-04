using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UIElements;

/// The frontend's UI, in UI Toolkit: layout in UXML, look in USS (Resources/Frontend/), behaviour here.
/// One UIDocument holds a fixed root (Root.uxml): the curtain (the backdrop of screenshots, see Frontend.Backdrop.cs,
/// that hides the world while it loads), a shade (dims the paused world under the pause menu), the screen layer, the dialog layer and a notice line.
/// Screens are UXML templates instantiated into the screen layer: one base screen (splash, loading, home or pause),
/// with settings pushed over home or pause. The confirmation dialog is a template instantiated over whatever is open;
/// its backdrop takes the pointer, and the screen under it is disabled so focus can't wander there.
public partial class Frontend
{
	private const string UiFolder = "Frontend/";
	private const int LoadLogLines = 16;
	private const int LoadLineLength = 110;

	// Made when a tip is shown, so each names the key as the player has it set
	private static readonly Func<string>[] Tips =
	{
		() => $"In the cockpit, {GameInput.KeyName(GameInput.Targets)} or a click locks onto a charted body",
		() => $"Hold an unknown body in the telescope ({GameInput.KeyName(GameInput.Seat2)}) to chart it",
		() => $"{GameInput.KeyName(GameInput.Interact)} works the ship's controls and its hatch",
		() => $"{GameInput.KeyName(GameInput.Grapple)} fires the grappling hook",
		() => $"{GameInput.KeyName(GameInput.HideHud)} hides the HUD",
		() => "Every key can be changed in Settings, under Keys",
		() => "Lost cats are hiding round the solar system. Walk up to one to take it home"
	};

	private UIDocument _document;
	private VisualElement _root;
	private VisualElement _curtain;
	private VisualElement _shade;
	private VisualElement _screens;
	private VisualElement _dialogs;
	private Label _notice;
	private IVisualElementScheduledItem _noticeTimer;
	private readonly Dictionary<string, VisualTreeAsset> _templates = new();

	private VisualElement _base;          // splash, loading, home or pause
	private VisualElement _settings;      // pushed over home or pause
	private VisualElement _dialog;
	private Action _dialogOnEscape;   // an alert's: Esc does what its button does
	private VisualElement _focusBeforeDialog;
	private VisualElement _focusBeforeSettings;

	// Loading screen parts
	private VisualElement _spinner;
	private ProgressBar _progress;
	private Label _loadingStatus;
	private Label _loadingDebug;
	private readonly List<string> _loadLog = new();
	private readonly StringBuilder _loadLogText = new();
	private string _loadStep;
	private float _loadStepStart;

	private bool DialogOpen => _dialog != null;
	private bool SettingsOpen => _settings != null;
	private VisualElement TopScreen => _settings ?? _multiplayer ?? _base;

	// =================================================================== setup
	private void BuildUI()
	{
		// Panel settings are normally an asset; made here so the frontend needs nothing in the scene
		PanelSettings panelSettings = ScriptableObject.CreateInstance<PanelSettings>();
		panelSettings.name = "Frontend Panel Settings";
		panelSettings.themeStyleSheet = Resources.Load<ThemeStyleSheet>(UiFolder + "FrontendTheme");
		if (!panelSettings.themeStyleSheet)
		{
			Debug.LogWarning("Frontend: no runtime theme at Resources/" + UiFolder + "FrontendTheme; built-in controls will be unstyled");
		}

		panelSettings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
		panelSettings.referenceResolution = new Vector2Int(1920, 1080);
		panelSettings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
		panelSettings.match = 0.5f;       // keep menus usable in both wide and tall windows
		panelSettings.sortingOrder = 100; // over the HUD and the game's own canvases

		GameObject go = new("Frontend UI");
		go.transform.SetParent(transform, false);
		go.SetActive(false);
		_document = go.AddComponent<UIDocument>();
		_document.panelSettings = panelSettings;
		_document.visualTreeAsset = Template("Root");
		go.SetActive(true);

		_root = _document.rootVisualElement.Q("frontend");
		if (_root == null)
		{
			Debug.LogError("Frontend: Resources/" + UiFolder + "Root.uxml is missing; no menus or loading screen");
			return;
		}

		_curtain = _root.Q("curtain");
		_shade = _root.Q("shade");
		_screens = _root.Q("screens");
		_dialogs = _root.Q("dialogs");
		_notice = _root.Q<Label>("notice");
		BuildBackdrop();
		_root.RegisterCallback<GeometryChangedEvent>(evt =>
			_root.EnableInClassList("fe-narrow", evt.newRect.width < 1450));

		// Escape (or a gamepad's cancel) backs out of whatever is open; Escape is also polled in Update for when
		// nothing has focus, and Escape() takes one press only once
		// (not while a key is being chosen in the settings: there Escape only calls that off)
		_root.RegisterCallback<NavigationCancelEvent>(evt =>
		{
			if (!GameInput.RebindBusy)
			{
				Escape();
			}
			evt.StopPropagation();
		});
		_root.RegisterCallback<KeyDownEvent>(evt =>
		{
			if (evt.keyCode == KeyCode.Escape)
			{
				if (!GameInput.RebindBusy)
				{
					Escape();
				}
				evt.StopPropagation();
			}
		});
	}

	private VisualTreeAsset Template(string name)
	{
		if (!_templates.TryGetValue(name, out VisualTreeAsset template))
		{
			template = Resources.Load<VisualTreeAsset>(UiFolder + name);
			if (!template)
			{
				Debug.LogError("Frontend: missing Resources/" + UiFolder + name + ".uxml");
			}

			_templates[name] = template;
		}

		return template;
	}

	/// The title in widely spaced capitals, one label per letter. UI Toolkit's text engine drops letter-spacing between
	/// letters that have a kerning pair, so "HELIOPAUSE" set as one label came out as "H E L I O PAU S E"; single-letter
	/// labels spaced by margins (see .fe-letter in Frontend.uss) have no pairs to kern
	private static void SpaceLetters(VisualElement screen)
	{
		foreach (Label title in screen.Query<Label>(className: "fe-title").ToList())
		{
			string text = title.text;
			if (string.IsNullOrEmpty(text) || title.childCount > 0)
			{
				continue;
			}
			title.text = "";
			title.AddToClassList("fe-title--spaced");
			for (int i = 0; i < text.Length; i++)
			{
				Label letter = new(text[i].ToString()) { pickingMode = PickingMode.Ignore };
				letter.AddToClassList("fe-letter");
				letter.style.transitionDelay = new List<TimeValue> { new(i * 65, TimeUnit.Millisecond) };
				if (i == text.Length - 1)
				{
					letter.AddToClassList("fe-letter--last");
				}
				title.Add(letter);
			}
		}
	}

	/// A screen from its template, added to a layer; it fades and slides in (see .fe-enter in Frontend.uss)
	private VisualElement Open(string template, VisualElement layer)
	{
		VisualTreeAsset tree = Template(template);
		if (!tree || layer == null)
		{
			return null;
		}

		TemplateContainer screen = tree.Instantiate();
		SpaceLetters(screen);
		screen.name = template;
		screen.pickingMode = PickingMode.Ignore;
		screen.AddToClassList("fe-fill");
		screen.AddToClassList("fe-screen");
		screen.AddToClassList("fe-enter");
		foreach (VisualElement panel in screen.Query(className: "fe-panel").ToList())
		{
			VisualElement scan = new() { pickingMode = PickingMode.Ignore };
			scan.AddToClassList("fe-scan");
			panel.Add(scan);
		}
		// Keep a keyboard-selected control visible inside long settings and crew lists.
		screen.RegisterCallback<FocusInEvent>(evt =>
		{
			if (evt.target is VisualElement target)
			{
				target.GetFirstAncestorOfType<ScrollView>()?.ScrollTo(target);
			}
		});
		layer.Add(screen);
		UiSounds.Hook(screen);
		// A class change only animates once the element has been styled, so it comes off a moment later
		screen.schedule.Execute(() => screen.RemoveFromClassList("fe-enter")).StartingIn(30);
		return screen;
	}

	private void ClearScreens()
	{
		GameInput.CancelRebind();
		CloseDialog();
		_screens?.Clear();
		_base = null;
		_settings = null;
		_multiplayer = null;
		_spinner = null;
		_progress = null;
		_loadingStatus = null;
		_loadingDebug = null;
	}

	/// The shade dims the paused world under the menus
	private void SetShade(bool shown)
	{
		_shade?.EnableInClassList("fe-hidden", !shown);
	}

	// =================================================================== splash
	private void ShowSplash()
	{
		ClearScreens();
		_base = Open("Splash", _screens);
		if (_base == null)
		{
			return;
		}

		VisualElement splash = _base.Q("splash");
		splash?.schedule.Execute(() => splash.AddToClassList("fe-splash--shown")).StartingIn(80);
		Label hint = _base.Q<Label>("hint");
		hint?.schedule.Execute(() => hint.ToggleInClassList("fe-faded")).StartingIn(1400).Every(900);
	}

	// =================================================================== loading
	private void ShowLoading()
	{
		ClearScreens();
		_base = Open("Loading", _screens);
		if (_base == null)
		{
			return;
		}

		_spinner = _base.Q("spinner");
		_progress = _base.Q<ProgressBar>("progress");
		_loadingStatus = _base.Q<Label>("status");
		_loadingDebug = _base.Q<Label>("debug");
		_loadLog.Clear();
		_loadStep = null;
		if (_loadingDebug != null)
		{
			_loadingDebug.enableRichText = false;
			_loadingDebug.style.display = Debug.isDebugBuild ? DisplayStyle.Flex : DisplayStyle.None;
		}

		Label tip = _base.Q<Label>("tip");
		if (tip != null)
		{
			tip.text = Tips[UnityEngine.Random.Range(0, Tips.Length)]();
		}
	}

	private void UpdateLoadingScreen(float progress, string status)
	{
		if (_progress != null)
		{
			_progress.value = progress * 100;
			_progress.title = $"{progress * 100:0}%";
		}

		if (_loadingStatus != null && _loadingStatus.text != status)
		{
			_loadingStatus.text = status;
		}

		if (_spinner != null)
		{
			_spinner.style.rotate = new Rotate(new Angle(Time.unscaledTime * 320 % 360, AngleUnit.Degree));
		}

		if (_loadingDebug != null && Debug.isDebugBuild)
		{
			ShowLoadLog(status);
		}
	}

	/// The editor and development builds list what loading is doing: each finished step with its seconds, whatever
	/// the game logged along the way, and the step in hand.
	private void ShowLoadLog(string status)
	{
		float now = Time.realtimeSinceStartup;
		if (status != _loadStep)
		{
			if (_loadStep != null)
			{
				AddLoadLine($"{now - _loadStepStart:F1} s  {_loadStep}");
			}
			_loadStep = status;
			_loadStepStart = now;
		}

		_loadLogText.Clear();
		foreach (string line in _loadLog)
		{
			_loadLogText.Append(line).Append('\n');
		}
		_loadLogText.Append($"{now - _loadStepStart:F1} s  {status}...");
		if (_sceneLoad != null)
		{
			_loadLogText.Append($" scene {_sceneLoad.progress / 0.9f:P0}");
		}
		_loadingDebug.text = _loadLogText.ToString();
	}

	private void NoteLoadMessage(string message, string stackTrace, LogType type)
	{
		if (_page != Page.Loading || !Debug.isDebugBuild || string.IsNullOrEmpty(message))
		{
			return;
		}
		int lineEnd = message.IndexOf('\n');
		string line = lineEnd < 0 ? message : message.Substring(0, lineEnd);
		line = line.Length > LoadLineLength ? line.Substring(0, LoadLineLength) : line;
		AddLoadLine(type == LogType.Log ? "      " + line : $"      {type}: {line}");
	}

	private void AddLoadLine(string line)
	{
		_loadLog.Add(line);
		if (_loadLog.Count > LoadLogLines)
		{
			_loadLog.RemoveAt(0);
		}
	}

	// =================================================================== home
	private void ShowHome()
	{
		ClearScreens();
		_base = Open("Home", _screens);
		if (_base == null)
		{
			return;
		}

		SaveData save = GameSave.Exists ? GameSave.Read(out _) : null;
		Button continueButton = _base.Q<Button>("continue");
		continueButton.SetEnabled(save != null);
		continueButton.clicked += Continue;
		SetText(_base, "continue-note", save != null ? GameSave.Describe(save) : "No saved game");

		Button newGame = _base.Q<Button>("new-game");
		newGame.clicked += NewGame;
		_base.Q<Button>("multiplayer").clicked += () => OpenMultiplayer(MultiplayerView.Choice);
		_base.Q<Button>("settings").clicked += OpenSettings;
		_base.Q<Button>("quit").clicked += ConfirmQuitGame;

		// Read from the saved progress: in the menu scene there's no world to ask
		int cats = PlayerPrefs.GetString(GameSave.CatsKey, "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Length;
		int charted = PlayerPrefs.GetString(GameSave.ChartsKey, "").Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries).Length;
		SetText(_base, "cats", $"{cats} / {CatRescue.Total}");
		SetText(_base, "charted", charted.ToString());
		VisualElement pips = _base.Q("cat-pips");
		for (int i = 0; pips != null && i < CatRescue.Total; i++)
		{
			VisualElement pip = new() { pickingMode = PickingMode.Ignore };
			pip.AddToClassList("fe-pip");
			pip.EnableInClassList("fe-pip--lit", i < cats);
			pips.Add(pip);
		}
		(save != null ? continueButton : newGame).AddToClassList("fe-button--primary");
		_base.Q("orbit-display")?.Add(new ExpeditionOrbit());

		FocusSoon(save != null ? continueButton : newGame);
	}

	/// An illustrative orbital display; only the visible home screen requests animation frames.
	private sealed class ExpeditionOrbit : VisualElement
	{
		public ExpeditionOrbit()
		{
			pickingMode = PickingMode.Ignore;
			style.flexGrow = 1;
			generateVisualContent += Draw;
			schedule.Execute(() =>
			{
				if (worldBound.width > 0 && visible && Instance && Instance.CurrentPage == Page.Home)
				{
					MarkDirtyRepaint();
				}
			}).Every(100);
		}

		private void Draw(MeshGenerationContext context)
		{
			Painter2D painter = context.painter2D;
			Vector2 centre = contentRect.center;
			float radius = Mathf.Min(contentRect.width, contentRect.height) * 0.45f;
			if (radius <= 0)
			{
				return;
			}
			painter.lineWidth = 1;
			for (int ring = 1; ring <= 4; ring++)
			{
				float r = radius * ring / 4;
				painter.strokeColor = new Color(0.36f, 0.85f, 0.7f, 0.32f);
				painter.BeginPath();
				painter.Arc(centre, r, 0, 360);
				painter.Stroke();
				float angle = ring * 1.8f + Time.unscaledTime * 0.025f / ring;
				Vector2 point = centre + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * r;
				painter.fillColor = ring == 3 ? new Color(1, 0.7f, 0.32f) : new Color(0.62f, 0.95f, 0.82f);
				painter.BeginPath();
				painter.Arc(point, ring == 3 ? 5 : 3, 0, 360);
				painter.Fill();
			}
			painter.fillColor = new Color(1, 0.78f, 0.43f);
			painter.BeginPath();
			painter.Arc(centre, 8, 0, 360);
			painter.Fill();
			painter.strokeColor = new Color(0.36f, 0.85f, 0.7f, 0.18f);
			painter.BeginPath();
			painter.MoveTo(new Vector2(centre.x - radius - 12, centre.y));
			painter.LineTo(new Vector2(centre.x + radius + 12, centre.y));
			painter.MoveTo(new Vector2(centre.x, centre.y - radius - 12));
			painter.LineTo(new Vector2(centre.x, centre.y + radius + 12));
			painter.Stroke();
		}
	}

	// =================================================================== pause
	private void ShowPause()
	{
		ClearScreens();
		_base = Open("Pause", _screens);
		if (_base == null)
		{
			return;
		}

		Button resume = _base.Q<Button>("resume");
		resume.clicked += EnterPlaying;
		_base.Q<Button>("save").clicked += SaveGame;
		_base.Q<Button>("load").clicked += LoadSave;
		_base.Q<Button>("settings").clicked += OpenSettings;
		_base.Q<Button>("quit-home").clicked += QuitToHome;
		_base.Q<Button>("quit-game").clicked += ConfirmQuitGame;
		SetText(_base, "debug-note", DebugTools.Enabled ? "Debug tools on" : "");
		RefreshPause();
		FocusSoon(resume);
	}

	/// The save line and the load button follow whether there's a save
	private void RefreshPause()
	{
		if (_base == null || _page != Page.Paused)
		{
			return;
		}

		SaveData save = GameSave.Exists ? GameSave.Read(out _) : null;
		_base.Q<Button>("load")?.SetEnabled(save != null);
		SetText(_base, "save-note", save != null ? "Last saved  " + GameSave.Describe(save) : "Not saved yet");
	}

	// =================================================================== settings
	private void OpenSettings()
	{
		if (_settings != null || _screens == null)
		{
			return;
		}

		_focusBeforeSettings = FocusedElement();
		_settings = Open("Settings", _screens);
		if (_settings == null)
		{
			return;
		}

		if (_base != null)
		{
			_base.style.display = DisplayStyle.None;
		}

		VisualElement s = _settings;
		BindSlider(s, "volume", GameSettings.Volume * 100, v => GameSettings.Volume = v / 100, v => $"{v:0}%");
		// Each channel's level, heard at once (GameAudio reads them every frame)
		foreach ((string sliderName, SoundChannel channel) in VolumeSliders)
		{
			BindSlider(s, sliderName, GameSettings.ChannelVolume(channel) * 100, v => GameSettings.SetChannelVolume(channel, v / 100), v => $"{v:0}%");
		}

		// Voice chat's microphone: the system's default, or one by name (a saved one that's been unplugged reads as the default)
		List<string> microphones = new() { "System default" };
		microphones.AddRange(Microphone.devices);
		BindDropdown(s, "microphone", microphones, Mathf.Max(0, microphones.IndexOf(GameSettings.MicrophoneDevice)),
			i => GameSettings.MicrophoneDevice = i == 0 ? "" : microphones[i]);

		BindSlider(s, "sensitivity", GameSettings.MouseSensitivity(_inputs), v => GameSettings.SetMouseSensitivity(_inputs, v), v => $"{v:0}");
		BindSlider(s, "smoothing", GameSettings.MouseSmoothing(_inputs) * 100, v => GameSettings.SetMouseSmoothing(_inputs, v / 100), v => $"{v:0}%");

		BindToggle(s, "fullscreen", GameSettings.Fullscreen, on => GameSettings.Fullscreen = on);

		List<Vector2Int> resolutions = GameSettings.Resolutions(out int currentResolution);
		List<string> resolutionNames = resolutions.ConvertAll(r => $"{r.x} x {r.y}");
		BindDropdown(s, "resolution", resolutionNames, currentResolution, i => GameSettings.SetResolution(resolutions[i]));
		BindDropdown(s, "quality", new List<string>(QualitySettings.names), GameSettings.Quality, i => GameSettings.Quality = i);

		BindToggle(s, "debug-tools", DebugTools.Enabled, on => DebugTools.Enabled = on);

		foreach (string tab in SettingsTabs)
		{
			string shown = tab;
			s.Q<Button>("tab-" + tab).clicked += () => ShowSettingsTab(shown);
		}
		BuildKeyRows();
		s.Q<Button>("keys-reset").clicked += () =>
		{
			GameInput.ResetAll();
			RefreshKeyRows();
		};
		ShowSettingsTab(_settingsTab);

		s.Q<Button>("back").clicked += CloseSettings;

		// A row lights up while its control has focus (USS can't select a parent by its child's focus)
		s.Query(className: "fe-row").ForEach(row =>
		{
			row.RegisterCallback<FocusInEvent>(_ => row.AddToClassList("fe-row--focused"));
			row.RegisterCallback<FocusOutEvent>(_ => row.RemoveFromClassList("fe-row--focused"));
		});

		FocusSoon(s.Q("tab-" + _settingsTab));
	}

	/// The settings' pages, by the names their tabs (tab-audio) and pages (page-audio) have in Settings.uxml
	private static readonly string[] SettingsTabs = { "audio", "graphics", "controls", "keys" };
	private const string SettingsTag = "CHANGES APPLY INSTANTLY";

	/// The page last looked at, so the settings open where they were left
	private string _settingsTab = "audio";
	private readonly List<(UnityEngine.InputSystem.InputAction action, Button button)> _keyButtons = new();

	private void ShowSettingsTab(string tab)
	{
		if (_settings == null)
		{
			return;
		}

		_settingsTab = tab;
		foreach (string name in SettingsTabs)
		{
			_settings.Q("page-" + name).style.display = name == tab ? DisplayStyle.Flex : DisplayStyle.None;
			_settings.Q("tab-" + name).EnableInClassList("fe-tab--active", name == tab);
		}
		_settings.Q<ScrollView>("pages").scrollOffset = Vector2.zero;
	}

	/// The Keys page: a heading for each group and a row for each action, its key on a button that changes it. The
	/// debug keys go in their own list, under the debug tools' switch
	private void BuildKeyRows()
	{
		_keyButtons.Clear();
		VisualElement list = _settings.Q("keys-list");
		VisualElement debug = _settings.Q("keys-debug");
		string group = null;
		foreach (UnityEngine.InputSystem.InputAction action in GameInput.Rebindable)
		{
			bool isDebug = GameInput.Group(action) == GameInput.DebugGroup;
			VisualElement parent = isDebug ? debug : list;
			if (!isDebug && GameInput.Group(action) != group)
			{
				group = GameInput.Group(action);
				Label heading = new(group) { pickingMode = PickingMode.Ignore };
				heading.AddToClassList("fe-section");
				parent.Add(heading);
			}

			VisualElement row = new();
			row.AddToClassList("fe-row");
			row.AddToClassList("fe-key-row");
			Label name = new(action.name) { pickingMode = PickingMode.Ignore };
			name.AddToClassList("fe-key-row__name");
			Button key = new();
			key.AddToClassList("fe-keybind");
			UnityEngine.InputSystem.InputAction chosen = action;
			key.clicked += () => ChangeKey(chosen, key);
			row.Add(name);
			row.Add(key);
			parent.Add(row);
			_keyButtons.Add((action, key));
		}

		RefreshKeyRows();
	}

	/// Every row's key as it is now (changing one can swap another's)
	private void RefreshKeyRows()
	{
		foreach ((UnityEngine.InputSystem.InputAction action, Button button) in _keyButtons)
		{
			button.text = GameInput.KeyName(action);
			button.EnableInClassList("fe-keybind--changed", GameInput.Changed(action));
		}
	}

	/// Waits for the action's new key. The screen's controls are switched off meanwhile, so the key pressed (Space,
	/// Enter, an arrow, a click) goes to the action and doesn't also work the menu; Escape calls it off
	private void ChangeKey(UnityEngine.InputSystem.InputAction action, Button button)
	{
		if (_settings == null || GameInput.Rebinding)
		{
			return;
		}

		VisualElement screen = _settings;
		Label tag = screen.Q<Label>("settings-tag");
		tag.text = $"PRESS A KEY FOR: {action.name.ToUpperInvariant()}  (ESC CANCELS)";
		tag.AddToClassList("fe-panel__tag--waiting");
		button.text = "...";
		SetSettingsEnabled(screen, false);
		GameInput.StartRebind(action, () =>
		{
			if (_settings != screen)
			{
				return;
			}

			tag.text = SettingsTag;
			tag.RemoveFromClassList("fe-panel__tag--waiting");
			RefreshKeyRows();
			// A moment later, once the key that was pressed has been and gone
			screen.schedule.Execute(() =>
			{
				if (_settings == screen)
				{
					SetSettingsEnabled(screen, true);
					button.Focus();
				}
			}).StartingIn(200);
		});
	}

	private static void SetSettingsEnabled(VisualElement screen, bool on)
	{
		screen.Q("tabs").SetEnabled(on);
		screen.Q("pages").SetEnabled(on);
		screen.Q("back").SetEnabled(on);
	}

	private void CloseSettings()
	{
		if (_settings == null)
		{
			return;
		}

		GameInput.CancelRebind();
		GameInput.Save();
		GameSettings.Save(_inputs);
		_settings.RemoveFromHierarchy();
		_settings = null;
		if (_base != null)
		{
			_base.style.display = DisplayStyle.Flex;
			FocusSoon(_focusBeforeSettings != null && _base.Contains(_focusBeforeSettings) ? _focusBeforeSettings : FirstFocusable(_base));
		}
	}

	/// The sound channels with a slider of their own in Settings.uxml (Ship, Suit and Animals follow Effects)
	private static readonly (string name, SoundChannel channel)[] VolumeSliders =
	{
		("music-volume", SoundChannel.Music),
		("effects-volume", SoundChannel.Effects),
		("ambience-volume", SoundChannel.Ambience),
		("ui-volume", SoundChannel.Ui),
		("voice-volume", SoundChannel.Voice),
	};

	private static void BindSlider(VisualElement screen, string name, float value, Action<float> apply, Func<float, string> format)
	{
		Slider slider = screen.Q<Slider>(name);
		if (slider == null)
		{
			return;
		}

		Label readout = screen.Q<Label>(name + "-value");
		slider.SetValueWithoutNotify(value);
		if (readout != null)
		{
			readout.text = format(value);
		}

		slider.RegisterValueChangedCallback(evt =>
		{
			apply(evt.newValue);
			if (readout != null)
			{
				readout.text = format(evt.newValue);
			}
		});
	}

	private static void BindToggle(VisualElement screen, string name, bool value, Action<bool> apply)
	{
		Toggle toggle = screen.Q<Toggle>(name);
		if (toggle == null)
		{
			return;
		}

		toggle.SetValueWithoutNotify(value);
		toggle.RegisterValueChangedCallback(evt => apply(evt.newValue));
	}

	private static void BindDropdown(VisualElement screen, string name, List<string> choices, int index, Action<int> apply)
	{
		DropdownField dropdown = screen.Q<DropdownField>(name);
		if (dropdown == null || choices.Count == 0)
		{
			return;
		}

		dropdown.choices = choices;
		dropdown.SetValueWithoutNotify(choices[Mathf.Clamp(index, 0, choices.Count - 1)]);
		dropdown.RegisterValueChangedCallback(_ =>
		{
			if (dropdown.index >= 0)
			{
				apply(dropdown.index);
			}
		});
	}

	// =================================================================== confirmation dialog
	/// Asks before doing something that can't be undone. Opens over whatever is showing; Cancel has the focus
	private void Confirm(string title, string message, string confirmText, Action onConfirm)
	{
		CloseDialog();
		_focusBeforeDialog = FocusedElement();
		_dialog = Open("ConfirmDialog", _dialogs);
		if (_dialog == null)
		{
			return;   // never confirm by default
		}

		SetText(_dialog, "title", title);
		SetText(_dialog, "message", message);
		Button confirm = _dialog.Q<Button>("confirm");
		confirm.text = confirmText;
		confirm.clicked += () =>
		{
			CloseDialog();
			onConfirm();
		};
		Button cancel = _dialog.Q<Button>("cancel");
		cancel.clicked += CloseDialog;

		TopScreen?.SetEnabled(false);
		FocusSoon(cancel);
	}

	/// A message with one button (no Cancel); Esc presses it too
	private void Alert(string title, string message, string buttonText, Action onClose)
	{
		Confirm(title, message, buttonText, onClose);
		if (_dialog == null)
		{
			onClose();
			return;
		}

		_dialog.Q<Button>("cancel").style.display = DisplayStyle.None;
		_dialogOnEscape = onClose;
		FocusSoon(_dialog.Q<Button>("confirm"));
	}

	private void CloseDialog()
	{
		_dialogOnEscape = null;
		if (_dialog == null)
		{
			return;
		}

		_dialog.RemoveFromHierarchy();
		_dialog = null;
		VisualElement top = TopScreen;
		if (top != null)
		{
			top.SetEnabled(true);
			FocusSoon(_focusBeforeDialog != null && top.Contains(_focusBeforeDialog) ? _focusBeforeDialog : FirstFocusable(top));
		}
	}

	// =================================================================== notice
	/// A short message at the foot of the screen ("Game saved")
	private void Notice(string text, bool warning = false)
	{
		if (_notice == null)
		{
			Debug.Log(text);
			return;
		}

		_notice.text = text;
		_notice.EnableInClassList("fe-notice--warning", warning);
		_notice.RemoveFromClassList("fe-hidden");
		_noticeTimer?.Pause();
		_noticeTimer = _notice.schedule.Execute(() => _notice.AddToClassList("fe-hidden")).StartingIn(2800);
	}

	// =================================================================== focus
	private VisualElement FocusedElement()
	{
		return _root?.panel?.focusController?.focusedElement as VisualElement;
	}

	/// Focus once the element is on the panel and styled (focusing in the same frame it's added can be lost)
	private static void FocusSoon(VisualElement element)
	{
		element?.schedule.Execute(() =>
		{
			if (element.panel != null && element.enabledInHierarchy)
			{
				element.Focus();
			}
		}).StartingIn(40);
	}

	private static VisualElement FirstFocusable(VisualElement container)
	{
		return container?.Query<VisualElement>().Where(e => e.focusable && e.canGrabFocus && e.enabledInHierarchy).First();
	}

	/// A click on empty space drops the focus, and the keyboard would then do nothing: a navigation key brings it back
	private void KeepFocus()
	{
		if (_root == null || FocusedElement() != null)
		{
			return;
		}

		if (GameInput.MenuKey.WasPressedThisFrame() && !GameInput.RebindBusy)
		{
			VisualElement container = _dialog ?? TopScreen;
			VisualElement target = _dialog != null ? _dialog.Q("cancel") : FirstFocusable(container);
			target?.Focus();
		}
	}

	/// A dropdown's list is open (it lives outside the frontend's tree, and takes Escape itself)
	private bool PopupOpen()
	{
		VisualElement focused = FocusedElement();
		return focused != null && _root != null && !_root.Contains(focused) && focused != _root;
	}

	private static void SetText(VisualElement screen, string name, string text)
	{
		Label label = screen.Q<Label>(name);
		if (label != null)
		{
			label.text = text;
		}
	}
}
