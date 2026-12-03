using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// Every key and button the game reads, as Input System actions, in one place. The game asks an action
/// (GameInput.Jump.WasPressedThisFrame()) and never a fixed key, so the Keys tab of the settings can change which
/// key that is; the changes are kept in PlayerPrefs. The actions are plain buttons, one key each: an axis (walking,
/// thrust) is two of them read together, so each direction is a row of its own in the list.
///
/// Three kinds: the rebindable ones (On foot, Ship, General, Debug: the groups of the Keys tab), the fixed ones (menus,
/// modifiers, mouse buttons) and the Planet Workshop's own. On foot and Ship may share a key, since the astronaut is
/// either walking or flying; everything else is live in both, so a key taken there is swapped with whoever had it.
public static class GameInput
{
	public const string OnFootGroup = "On foot";
	public const string ShipGroup = "Ship";
	public const string GeneralGroup = "General";
	public const string DebugGroup = "Debug";
	private const string FixedGroup = "Fixed";
	private const string WorkshopGroup = "Workshop";

	/// A changed key is kept under this, the group and the action's name ("Settings.Key.Ship.Roll left")
	private const string PrefsKey = "Settings.Key.";

	/// The old Input class scaled the mouse's movement by this (the Mouse X and Mouse Y axes' sensitivity), and every
	/// look speed in the game was tuned against it
	private const float MouseScale = 0.1f;

	private static readonly List<InputActionMap> Maps = new List<InputActionMap>();
	private static readonly List<InputAction> RebindableActions = new List<InputAction>();

	// ------------------------------------------------------------------ on foot
	public static readonly InputAction Forward = Key(OnFootGroup, "Walk forward", "<Keyboard>/w");
	public static readonly InputAction Back = Key(OnFootGroup, "Walk back", "<Keyboard>/s");
	public static readonly InputAction Left = Key(OnFootGroup, "Walk left", "<Keyboard>/a");
	public static readonly InputAction Right = Key(OnFootGroup, "Walk right", "<Keyboard>/d");
	public static readonly InputAction Jump = Key(OnFootGroup, "Jump and jetpack", "<Keyboard>/space");
	public static readonly InputAction Run = Key(OnFootGroup, "Run", "<Keyboard>/leftShift");
	public static readonly InputAction Sink = Key(OnFootGroup, "Swim down", "<Keyboard>/leftCtrl");
	public static readonly InputAction FloatRollLeft = Key(OnFootGroup, "Roll left (floating)", "<Keyboard>/q");
	public static readonly InputAction FloatRollRight = Key(OnFootGroup, "Roll right (floating)", "<Keyboard>/e");
	public static readonly InputAction Grapple = Key(OnFootGroup, "Grappling hook", "<Mouse>/rightButton");
	public static readonly InputAction Ladder = Key(OnFootGroup, "Ship's ladder", "<Keyboard>/p");
	public static readonly InputAction MagBoots = Key(OnFootGroup, "Magnetic boots", "<Keyboard>/m");

	// ------------------------------------------------------------------ ship
	public static readonly InputAction ThrustForward = Key(ShipGroup, "Thrust forward", "<Keyboard>/w");
	public static readonly InputAction ThrustBack = Key(ShipGroup, "Thrust back", "<Keyboard>/s");
	public static readonly InputAction ThrustLeft = Key(ShipGroup, "Thrust left", "<Keyboard>/a");
	public static readonly InputAction ThrustRight = Key(ShipGroup, "Thrust right", "<Keyboard>/d");
	public static readonly InputAction ThrustUp = Key(ShipGroup, "Thrust up", "<Keyboard>/space");
	public static readonly InputAction ThrustDown = Key(ShipGroup, "Thrust down", "<Keyboard>/leftShift");
	/// A craft with an afterburner (the shuttle) lights it with this, and goes down with ShuttleDown instead
	public static readonly InputAction Afterburner = Key(ShipGroup, "Afterburner (shuttle)", "<Keyboard>/leftShift");
	public static readonly InputAction ShuttleDown = Key(ShipGroup, "Thrust down (shuttle)", "<Keyboard>/leftCtrl");
	public static readonly InputAction RollLeft = Key(ShipGroup, "Roll left", "<Keyboard>/q");
	public static readonly InputAction RollRight = Key(ShipGroup, "Roll right", "<Keyboard>/e");
	public static readonly InputAction Seat1 = Key(ShipGroup, "Pilot's seat", "<Keyboard>/1");
	public static readonly InputAction Seat2 = Key(ShipGroup, "Telescope", "<Keyboard>/2");
	public static readonly InputAction Seat3 = Key(ShipGroup, "Navigation", "<Keyboard>/3");
	public static readonly InputAction Seat4 = Key(ShipGroup, "Engineering", "<Keyboard>/4");
	public static readonly InputAction Autopilot = Key(ShipGroup, "Take the controls from the autopilot", "<Keyboard>/g");
	public static readonly InputAction DockingView = Key(ShipGroup, "Docking view", "<Keyboard>/v");
	public static readonly InputAction Undock = Key(ShipGroup, "Release from an airlock", "<Keyboard>/k");
	public static readonly InputAction NightDisplay = Key(ShipGroup, "Night display", "<Keyboard>/n");

	// ------------------------------------------------------------------ general (on foot and in the ship)
	public static readonly InputAction Interact = Key(GeneralGroup, "Interact", "<Keyboard>/f");
	public static readonly InputAction Flashlight = Key(GeneralGroup, "Flashlight", "<Keyboard>/t");
	public static readonly InputAction Talk = Key(GeneralGroup, "Talk to the crew (hold)", "<Keyboard>/b");
	public static readonly InputAction Targets = Key(GeneralGroup, "Next target and the list", "<Keyboard>/tab");
	public static readonly InputAction HideHud = Key(GeneralGroup, "Hide the helmet display", "<Keyboard>/h");
	public static readonly InputAction WarpFaster = Key(GeneralGroup, "Time warp faster", "<Keyboard>/period");
	public static readonly InputAction WarpSlower = Key(GeneralGroup, "Time warp slower", "<Keyboard>/comma");

	// ------------------------------------------------------------------ debug
	public static readonly InputAction Cruise = Key(DebugGroup, "Cruise drive", "<Keyboard>/c");
	public static readonly InputAction JumpToTarget = Key(DebugGroup, "Jump to the locked target", "<Keyboard>/j");
	public static readonly InputAction TeleportToBody = Key(DebugGroup, "Teleport to the locked body", "<Keyboard>/enter");
	public static readonly InputAction FreezeAstronaut = Key(DebugGroup, "Freeze the astronaut (editor)", "<Keyboard>/o");
	public static readonly InputAction Console = Key(DebugGroup, "Console", "<Keyboard>/backquote");
	public static readonly InputAction FrameRate = Key(DebugGroup, "Frame rate", "<Keyboard>/f3");
	public static readonly InputAction GravityList = Key(DebugGroup, "Gravity readout", "<Keyboard>/f4");
	public static readonly InputAction Selfie = Key(DebugGroup, "Selfie camera", "<Keyboard>/f5");
	public static readonly InputAction Clock = Key(DebugGroup, "Clock", "<Keyboard>/f6");
	public static readonly InputAction CellJump = Key(DebugGroup, "Jump to a place", "<Keyboard>/f7");
	public static readonly InputAction Snapshot = Key(DebugGroup, "Feedback snapshot", "<Keyboard>/f8");
	public static readonly InputAction CellSnapshot = Key(DebugGroup, "Feedback on this cell", "<Keyboard>/f9");
	public static readonly InputAction Flatbed = Key(DebugGroup, "Debug flatbed", "<Keyboard>/f10");

	// ------------------------------------------------------------------ fixed: menus, modifiers, the mouse
	public static readonly InputAction Escape = Fixed(FixedGroup, "Escape", "<Keyboard>/escape");
	public static readonly InputAction Enter = Fixed(FixedGroup, "Enter", "<Keyboard>/enter", "<Keyboard>/numpadEnter");
	public static readonly InputAction Delete = Fixed(FixedGroup, "Delete", "<Keyboard>/delete", "<Keyboard>/backspace");
	public static readonly InputAction Shift = Fixed(FixedGroup, "Shift", "<Keyboard>/leftShift", "<Keyboard>/rightShift");
	public static readonly InputAction Ctrl = Fixed(FixedGroup, "Ctrl", "<Keyboard>/leftCtrl");
	public static readonly InputAction Alt = Fixed(FixedGroup, "Alt", "<Keyboard>/leftAlt");
	public static readonly InputAction Space = Fixed(FixedGroup, "Space", "<Keyboard>/space");
	public static readonly InputAction Up = Fixed(FixedGroup, "Up", "<Keyboard>/upArrow");
	public static readonly InputAction Down = Fixed(FixedGroup, "Down", "<Keyboard>/downArrow");
	public static readonly InputAction LeftArrow = Fixed(FixedGroup, "Left arrow", "<Keyboard>/leftArrow");
	public static readonly InputAction RightArrow = Fixed(FixedGroup, "Right arrow", "<Keyboard>/rightArrow");
	public static readonly InputAction Tab = Fixed(FixedGroup, "Tab", "<Keyboard>/tab");
	/// Any key that moves through a menu, for the frontend to bring the keyboard's focus back
	public static readonly InputAction MenuKey = Fixed(FixedGroup, "Menu key", "<Keyboard>/upArrow", "<Keyboard>/downArrow",
		"<Keyboard>/leftArrow", "<Keyboard>/rightArrow", "<Keyboard>/tab", "<Keyboard>/enter", "<Keyboard>/w", "<Keyboard>/s");
	public static readonly InputAction Click = Fixed(FixedGroup, "Click", "<Mouse>/leftButton");
	public static readonly InputAction RightClick = Fixed(FixedGroup, "Right click", "<Mouse>/rightButton");
	public static readonly InputAction MiddleClick = Fixed(FixedGroup, "Middle click", "<Mouse>/middleButton");

	// ------------------------------------------------------------------ the Planet Workshop's own keys
	public static readonly InputAction WorkshopForward = Fixed(WorkshopGroup, "Forward", "<Keyboard>/w");
	public static readonly InputAction WorkshopBack = Fixed(WorkshopGroup, "Back", "<Keyboard>/s");
	public static readonly InputAction WorkshopLeft = Fixed(WorkshopGroup, "Left", "<Keyboard>/a");
	public static readonly InputAction WorkshopRight = Fixed(WorkshopGroup, "Right", "<Keyboard>/d");
	public static readonly InputAction WorkshopDown = Fixed(WorkshopGroup, "Down", "<Keyboard>/q");
	public static readonly InputAction WorkshopUp = Fixed(WorkshopGroup, "Up", "<Keyboard>/e");
	public static readonly InputAction WorkshopNext = Fixed(WorkshopGroup, "Next", "<Keyboard>/rightBracket");
	public static readonly InputAction WorkshopPrevious = Fixed(WorkshopGroup, "Previous", "<Keyboard>/leftBracket");
	public static readonly InputAction WorkshopPageDown = Fixed(WorkshopGroup, "Page down", "<Keyboard>/pageDown");
	public static readonly InputAction WorkshopPageUp = Fixed(WorkshopGroup, "Page up", "<Keyboard>/pageUp");
	public static readonly InputAction WorkshopR = Fixed(WorkshopGroup, "R", "<Keyboard>/r");
	public static readonly InputAction WorkshopL = Fixed(WorkshopGroup, "L", "<Keyboard>/l");
	public static readonly InputAction WorkshopH = Fixed(WorkshopGroup, "H", "<Keyboard>/h");
	public static readonly InputAction WorkshopF = Fixed(WorkshopGroup, "F", "<Keyboard>/f");
	public static readonly InputAction WorkshopK = Fixed(WorkshopGroup, "K", "<Keyboard>/k");

	private static bool _begun;
	private static readonly Dictionary<InputAction, string> Names = new Dictionary<InputAction, string>();
	private static string _thrustKeys;
	private static InputActionRebindingExtensions.RebindingOperation _rebind;
	private static int _rebindEndedFrame = -10;
	private static string _typed = "";
	private static int _typedFrame = -1;
	private static Keyboard _typingOn;

	/// The actions the Keys tab lists, in its order; an action's group is its map's name
	public static IReadOnlyList<InputAction> Rebindable => RebindableActions;

	public static string Group(InputAction action)
	{
		return action.actionMap.name;
	}

	private static InputAction Key(string group, string name, string path)
	{
		InputAction action = Fixed(group, name, path);
		RebindableActions.Add(action);
		return action;
	}

	private static InputAction Fixed(string group, string name, params string[] paths)
	{
		InputActionMap map = Maps.Find(m => m.name == group);
		if (map == null)
		{
			map = new InputActionMap(group);
			Maps.Add(map);
		}

		InputAction action = map.AddAction(name, InputActionType.Button);
		foreach (string path in paths)
		{
			action.AddBinding(path);
		}
		return action;
	}

	/// Reads the saved keys and switches the actions on, before the first scene's Awake. Safe to call again
	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
	public static void Begin()
	{
		if (!_begun)
		{
			_begun = true;
			foreach (InputAction action in RebindableActions)
			{
				string saved = PlayerPrefs.GetString(PrefsName(action), "");
				if (saved != "")
				{
					action.ApplyBindingOverride(0, saved);
				}
			}
			KeysChanged();
		}

		foreach (InputActionMap map in Maps)
		{
			map.Enable();
		}
	}

	// ------------------------------------------------------------------ reading
	/// 1, 0 or -1 from two actions held: the positive one less the negative one
	public static int Axis(InputAction negative, InputAction positive)
	{
		return (positive.IsPressed() ? 1 : 0) - (negative.IsPressed() ? 1 : 0);
	}

	/// The seat keys by number, 0 (the pilot's) to 3
	public static InputAction Seat(int seat)
	{
		switch (seat)
		{
			case 0: return Seat1;
			case 1: return Seat2;
			case 2: return Seat3;
			default: return Seat4;
		}
	}

	/// How far the mouse moved this frame, scaled as the old Input class's Mouse X and Mouse Y axes were
	public static Vector2 Look
	{
		get
		{
			Mouse mouse = Mouse.current;
			return mouse != null ? mouse.delta.ReadValue() * MouseScale : Vector2.zero;
		}
	}

	/// The mouse wheel this frame: 1 a notch away from you, -1 a notch towards you
	public static float Wheel
	{
		get
		{
			Mouse mouse = Mouse.current;
			return mouse != null ? mouse.scroll.ReadValue().y : 0;
		}
	}

	/// Where the pointer is on the screen, in pixels from its bottom left
	public static Vector2 MousePosition
	{
		get
		{
			Mouse mouse = Mouse.current;
			return mouse != null ? mouse.position.ReadValue() : Vector2.zero;
		}
	}

	/// Any key or mouse button held now
	public static bool AnyKey
	{
		get
		{
			Keyboard keyboard = Keyboard.current;
			Mouse mouse = Mouse.current;
			return keyboard != null && keyboard.anyKey.isPressed ||
			       mouse != null && (mouse.leftButton.isPressed || mouse.rightButton.isPressed || mouse.middleButton.isPressed);
		}
	}

	/// Any key or mouse button pressed this frame
	public static bool AnyKeyDown
	{
		get
		{
			Keyboard keyboard = Keyboard.current;
			Mouse mouse = Mouse.current;
			return keyboard != null && keyboard.anyKey.wasPressedThisFrame ||
			       mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame || mouse.middleButton.wasPressedThisFrame);
		}
	}

	/// The characters typed this frame (backspace and return among them), as the old Input.inputString gave them
	public static string Typed
	{
		get
		{
			ListenForTyping();
			return _typedFrame == Time.frameCount ? _typed : "";
		}
	}

	// The keyboard reports text as it arrives, at the start of a frame; it's kept for that frame only. Nothing is heard
	// until somebody first asks (a typing box asks every frame it's open)
	private static void ListenForTyping()
	{
		Keyboard keyboard = Keyboard.current;
		if (keyboard == null || keyboard == _typingOn)
		{
			return;
		}

		if (_typingOn != null)
		{
			_typingOn.onTextInput -= NoteTyped;
		}
		_typingOn = keyboard;
		keyboard.onTextInput += NoteTyped;
	}

	private static void NoteTyped(char c)
	{
		if (_typedFrame != Time.frameCount)
		{
			_typedFrame = Time.frameCount;
			_typed = "";
		}
		_typed += c;
	}

	// ------------------------------------------------------------------ names
	/// The key an action is on, as a key cap shows it ("W", "Space", "Left Shift", "RMB"); a dash when it has none
	public static string KeyName(InputAction action)
	{
		// Kept, since the helmet display asks every frame
		if (!Names.TryGetValue(action, out string name))
		{
			name = action.GetBindingDisplayString(0, InputBinding.DisplayStringOptions.DontIncludeInteractions);
			name = string.IsNullOrEmpty(name) ? "-" : name;
			Names[action] = name;
		}
		return name;
	}

	/// The ship's four thrust keys as one key cap: "WASD" while each is a letter, else the four names with spaces
	public static string ThrustKeys
	{
		get
		{
			if (_thrustKeys == null)
			{
				string[] names = { KeyName(ThrustForward), KeyName(ThrustLeft), KeyName(ThrustBack), KeyName(ThrustRight) };
				bool letters = Array.TrueForAll(names, n => n.Length == 1);
				_thrustKeys = string.Join(letters ? "" : " ", names);
			}
			return _thrustKeys;
		}
	}

	/// Goes up whenever a key changes, for whoever keeps text with a key's name in it
	public static int Version { get; private set; }

	private static void KeysChanged()
	{
		Names.Clear();
		_thrustKeys = null;
		Version++;
	}

	// ------------------------------------------------------------------ changing keys
	/// Waiting for the player to press an action's new key
	public static bool Rebinding => _rebind != null;

	/// Rebinding, or only just done: the key that ended it (Escape among them) is still down this frame and the next,
	/// and the menus must not take it as theirs
	public static bool RebindBusy => _rebind != null || Time.frameCount <= _rebindEndedFrame + 1;

	/// Waits for the next key or mouse button and gives it to the action; Escape leaves it as it was. If another
	/// action live at the same time had that key, it takes this action's old one. done is called either way
	public static void StartRebind(InputAction action, Action done)
	{
		CancelRebind();
		string oldPath = action.bindings[0].effectivePath;
		action.Disable();
		_rebind = action.PerformInteractiveRebinding(0)
			.WithControlsHavingToMatchPath("<Keyboard>")
			.WithControlsHavingToMatchPath("<Mouse>")
			.WithControlsExcluding("<Keyboard>/anyKey")
			.WithControlsExcluding("<Mouse>/position")
			.WithControlsExcluding("<Mouse>/delta")
			.WithControlsExcluding("<Mouse>/scroll")
			.WithCancelingThrough("<Keyboard>/escape")
			.OnMatchWaitForAnother(0.1f)
			.OnComplete(_ =>
			{
				EndRebind(action);
				SwapWithHolder(action, oldPath);
				KeysChanged();
				done?.Invoke();
			})
			.OnCancel(_ =>
			{
				EndRebind(action);
				done?.Invoke();
			});
		_rebind.Start();
	}

	public static void CancelRebind()
	{
		if (_rebind != null)
		{
			_rebind.Cancel();
		}
	}

	private static void EndRebind(InputAction action)
	{
		_rebind.Dispose();
		_rebind = null;
		_rebindEndedFrame = Time.frameCount;
		if (_begun)
		{
			action.Enable();
		}
	}

	// Whoever else had the key the action has just taken gets the action's old key, so nothing is left without one
	private static void SwapWithHolder(InputAction action, string oldPath)
	{
		string newPath = action.bindings[0].effectivePath;
		if (newPath == oldPath)
		{
			return;
		}

		foreach (InputAction other in RebindableActions)
		{
			if (other != action && other.bindings[0].effectivePath == newPath && Clash(action, other))
			{
				SetPath(other, oldPath);
			}
		}
	}

	// On foot and Ship are never live together, and the shuttle's afterburner and the ship's thrust down are the same
	// key on different craft; any other two actions on one key would both fire
	private static bool Clash(InputAction a, InputAction b)
	{
		string groupA = Group(a), groupB = Group(b);
		if (groupA != groupB && (groupA == OnFootGroup || groupA == ShipGroup) && (groupB == OnFootGroup || groupB == ShipGroup))
		{
			return false;
		}

		bool shuttlePair = a == Afterburner && b == ThrustDown || a == ThrustDown && b == Afterburner ||
		                   a == ShuttleDown && b == ThrustDown || a == ThrustDown && b == ShuttleDown;
		return !shuttlePair;
	}

	private static void SetPath(InputAction action, string path)
	{
		if (path == action.bindings[0].path)
		{
			action.RemoveBindingOverride(0);
		}
		else
		{
			action.ApplyBindingOverride(0, path);
		}
	}

	/// Whether an action's key differs from the game's own
	public static bool Changed(InputAction action)
	{
		return action.bindings[0].effectivePath != action.bindings[0].path;
	}

	/// Whether any key differs from the game's own
	public static bool AnyChanged
	{
		get
		{
			foreach (InputAction action in RebindableActions)
			{
				if (action.bindings[0].effectivePath != action.bindings[0].path)
				{
					return true;
				}
			}
			return false;
		}
	}

	/// Puts every key back to the game's own
	public static void ResetAll()
	{
		CancelRebind();
		foreach (InputAction action in RebindableActions)
		{
			action.RemoveBindingOverride(0);
		}
		KeysChanged();
	}

	/// Writes the changed keys to PlayerPrefs (the caller saves PlayerPrefs to disk with the other settings)
	public static void Save()
	{
		foreach (InputAction action in RebindableActions)
		{
			InputBinding binding = action.bindings[0];
			if (binding.effectivePath != binding.path)
			{
				PlayerPrefs.SetString(PrefsName(action), binding.effectivePath);
			}
			else
			{
				PlayerPrefs.DeleteKey(PrefsName(action));
			}
		}
	}

	private static string PrefsName(InputAction action)
	{
		return PrefsKey + Group(action) + "." + action.name;
	}
}
