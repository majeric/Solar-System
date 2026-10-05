using System;
using Steamworks;

/// Steam for the game: started once, by the first thing that needs it, and shut down when the game quits. Without
/// the Steam client running (or without steam_appid.txt beside the project or the game's .exe) it stays off and the
/// game plays on its own: multiplayer then works only by IP address
public static class SteamSession
{
	public static bool Ready { get; private set; }

	/// Why Steam didn't start (Steam's own message), for the menus
	public static string Problem { get; private set; } = "";
	private static bool _tried;

	// With domain reload off these outlive play mode: each play session tries Steam afresh (Lobby shuts it down on quit)
	[UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void Reset()
	{
		Ready = false;
		_tried = false;
		Problem = "";
	}

	/// Starts Steam if it hasn't been tried yet; true when it's running
	public static bool Start()
	{
		if (Ready || _tried)
		{
			return Ready;
		}
		_tried = true;
		try
		{
			if (!Packsize.Test() || !DllCheck.Test())
			{
				Problem = "the Steam libraries don't match this build";
				return false;
			}

			Ready = SteamAPI.InitEx(out var message) == ESteamAPIInitResult.k_ESteamAPIInitResult_OK;
			Problem = Ready ? "" : message;
		}
		catch (DllNotFoundException)
		{
			Ready = false;
			Problem = "the Steam library is missing";
		}

		return Ready;
	}

	/// Each frame, so Steam's callbacks (lobbies, invites, names) arrive
	public static void Tick()
	{
		if (Ready)
		{
			SteamAPI.RunCallbacks();
		}
	}

	public static void Stop()
	{
		if (Ready)
		{
			SteamAPI.Shutdown();
		}
		Ready = false;
		_tried = false;
	}
}
