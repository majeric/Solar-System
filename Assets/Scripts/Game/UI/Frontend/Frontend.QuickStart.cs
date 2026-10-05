using System;
using UnityEngine;

/// Multiplayer quick start, for testing in the editor with Multiplayer Play Mode (Majeric, 2026-10-02): press Play
/// in the Frontend scene and everyone goes straight into the game. The main editor hosts and takes the pilot's seat;
/// each virtual player (started with -name Player2 to Player4) joins by address and takes a station; everyone is
/// made ready, and the host launches once all are in and a couple of seconds have passed with no one new joining.
/// Tools &gt; Multiplayer &gt; Quick start switches it off, to test the menus themselves. Editor only.
public partial class Frontend
{
	public const string QuickStartKey = "Heliopause.MultiplayerQuickStart";
	private const float QuickSettle = 2.5f, QuickRetry = 2f;

	private bool _quickDone, _quickLaunched;

	/// The networking tests run the lobby themselves (NetworkTests)
	public static bool QuickStartSuppressed;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetQuickStart() => QuickStartSuppressed = false;
	private float _quickNext, _quickLastChange;
	private int _quickPlayers = -1;

	/// On unless switched off in the Tools menu (EditorPrefs, so the virtual players read the same setting)
	public static bool QuickStartOn
	{
		get
		{
#if UNITY_EDITOR
			return UnityEditor.EditorPrefs.GetBool(QuickStartKey, true);
#else
			return false;
#endif
		}
	}

	/// 1 for the main editor, 2 to 4 for Multiplayer Play Mode's virtual players
	private static int PlayerNumber()
	{
		var args = Environment.GetCommandLineArgs();
		for (var i = 0; i < args.Length - 1; i++)
		{
			if (args[i] == "-name" && args[i + 1].StartsWith("Player") && int.TryParse(args[i + 1].Substring(6), out var n))
			{
				return n;
			}
		}
		return 1;
	}

	/// Each frame on the main menu, until the game is launched
	private void QuickStartTick()
	{
		if (!Application.isEditor || !QuickStartOn || QuickStartSuppressed || _quickLaunched || !InMenuScene || _page != Page.Home)
		{
			return;
		}
		var lobby = Lobby.Instance;
		if (!lobby)
		{
			return;
		}
		var me = PlayerNumber();

		if (!_quickDone)
		{
			_quickDone = true;
			if (me == 1)
			{
				lobby.Host();
			}
			OpenMultiplayer(MultiplayerView.Lobby);
			Notice("Quick start (Tools > Multiplayer > Quick start to switch off): " + (me == 1 ? "hosting" : "joining the main editor"));
		}

		if (Time.unscaledTime < _quickNext)
		{
			return;
		}
		_quickNext = Time.unscaledTime + 0.5f;

		// A virtual player keeps trying the host until it's up
		if (me > 1 && lobby.Now == Lobby.State.None)
		{
			_quickNext = Time.unscaledTime + QuickRetry;
			lobby.JoinByAddress("localhost");
			OpenMultiplayer(MultiplayerView.Lobby);
			return;
		}

		if (lobby.Now != Lobby.State.InLobby || lobby.Players.Count == 0)
		{
			return;
		}

		// A role: the host the pilot's seat, the others a station (Player 2 the telescope, and so on, or any free one)
		if (lobby.MyRole < 0)
		{
			var role = me == 1 ? 0 : FreeRole(lobby, Mathf.Clamp(me - 1, 1, Lobby.Roles.Length - 1));
			if (role >= 0)
			{
				lobby.ChooseRole(role);
			}
			return;
		}

		if (!lobby.MeReady)
		{
			lobby.SetReady(true);
		}

		// The host launches once everyone's ready and no one has joined for a moment
		if (lobby.Players.Count != _quickPlayers)
		{
			_quickPlayers = lobby.Players.Count;
			_quickLastChange = Time.unscaledTime;
		}

		if (me == 1 && lobby.IsHost && lobby.AllReady && Time.unscaledTime - _quickLastChange >= QuickSettle)
		{
			_quickLaunched = true;
			lobby.Launch();
		}
	}

	/// The first role no one holds, from "from" round (stations before the pilot's seat), or -1
	private static int FreeRole(Lobby lobby, int from)
	{
		for (var i = 0; i < Lobby.Roles.Length; i++)
		{
			var role = (from - 1 + i) % (Lobby.Roles.Length - 1) + 1;
			if (i == Lobby.Roles.Length - 1)
			{
				role = 0;
			}
			if (lobby.RoleHolder(role) == "")
			{
				return role;
			}
		}

		return -1;
	}
}
