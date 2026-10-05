using System;
using System.Collections.Generic;
using FishNet.Broadcast;
using FishNet.Connection;
using FishNet.Managing;
using FishNet.Transporting;
using UnityEngine;

/// A player's world has loaded and is waiting to start
public struct LobbyLoaded : IBroadcast
{
}

/// The host starts everyone's world at once
public struct LobbyGo : IBroadcast
{
}

/// The game after Launch (docs/multiplayer-physics-strategy.md, principle 3): every world starts at the same moment,
/// so the solar system, which is deterministic given the same start and step count, agrees on every machine. Each
/// player's loading stops just before its world starts moving (Frontend's Settling stage) and reports in; the host
/// says go once everyone has (or after GoAfter seconds, so one stuck player can't hold the others forever)
public partial class Lobby
{
	private const float GoAfter = 20;

	/// Launched and not left: the multiplayer game is on (its world loading or running)
	public bool InGame { get; private set; }

	/// The host said go: this world may start moving
	public bool WorldReleased { get; private set; }

	/// The host said go (CrewClock starts counting, CrewWorld shares what the host has)
	public static event Action WorldGo;

	private readonly HashSet<int> _loaded = new();
	private float _firstLoaded = -1;
	private bool _goSent;

	/// This world has loaded: tell the host (alone, with no connection, it goes at once)
	public void ReportLoaded()
	{
		if (!_network || !_network.ClientManager.Started)
		{
			WorldReleased = true;
			return;
		}

		_network.ClientManager.Broadcast(new LobbyLoaded());
	}

	private void RegisterSession(NetworkManager network)
	{
		network.ServerManager.RegisterBroadcast<LobbyLoaded>(OnLoaded);
		network.ClientManager.RegisterBroadcast<LobbyGo>((_, _) =>
		{
			WorldReleased = true;
			WorldGo?.Invoke();
		});
	}

	private void StartSession()
	{
		InGame = true;
		WorldReleased = false;
		_loaded.Clear();
		_firstLoaded = -1;
		_goSent = false;
	}

	private void EndSession()
	{
		InGame = false;
		WorldReleased = false;
		_loaded.Clear();
	}

	private void OnLoaded(NetworkConnection connection, LobbyLoaded loaded, Channel channel)
	{
		_loaded.Add(connection.ClientId);
		if (_firstLoaded < 0)
		{
			_firstLoaded = Time.unscaledTime;
		}
		CheckGo();
	}

	/// The host: go once every player in the room has loaded, or GoAfter seconds after the first did
	private void CheckGo()
	{
		if (_goSent || !IsHost || !InGame || !_network || !_network.ServerManager.Started || _firstLoaded < 0)
		{
			return;
		}
		var all = true;
		foreach (var id in _room.Keys)
		{
			if (!_loaded.Contains(id))
			{
				all = false;
			}
		}
		if (!all && Time.unscaledTime - _firstLoaded < GoAfter)
		{
			return;
		}
		_goSent = true;
		_network.ServerManager.Broadcast(new LobbyGo());
	}
}
