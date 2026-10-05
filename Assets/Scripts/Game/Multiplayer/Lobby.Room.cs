using System;
using System.Collections.Generic;
using FishNet.Broadcast;
using FishNet.Connection;
using FishNet.Managing;
using FishNet.Transporting;
using Steamworks;
using UnityEngine;

// ---- the lobby's messages (FishNet generates their serializers)

/// A client's name, sent once it's connected
public struct LobbyHello : IBroadcast
{
	public string Name;
}

/// A client ready, or not
public struct LobbyReady : IBroadcast
{
	public bool Ready;
}

/// A client asks for a role (one of Lobby.Roles; the host gives it if no one else has it), or gives up the one it has
/// by asking for it again
public struct LobbyRole : IBroadcast
{
	public int Role;
}

/// A client picks a suit colour (SuitPalette's index)
public struct LobbyColour : IBroadcast
{
	public int Colour;
}

/// A client's line for the message board
public struct LobbySay : IBroadcast
{
	public string Text;
}

/// One player as the host sees them
public struct LobbyPlayer
{
	public int Id;
	public string Name;
	public bool Ready;
	public bool Host;
	/// One of Lobby.Roles, by index; -1 for none yet
	public int Role;
	/// The suit's colour, SuitPalette's index
	public int Colour;
}

/// Who's in the lobby, from the host to everyone, whenever it changes
public struct LobbyRoster : IBroadcast
{
	public List<LobbyPlayer> Players;
}

/// The host launches the game: everyone loads the multiplayer scene
public struct LobbyLaunch : IBroadcast
{
}

/// A line on the message board, from the host to everyone (Name empty for the lobby's own notes: joined, left)
public struct LobbyLine : IBroadcast
{
	public string Name;
	public string Text;
}

/// The lobby room, the same whichever way a player came in (Steam or address): the host keeps who's in it, who's
/// ready and the message board, and sends them to everyone; clients send their name, their readiness and their lines
public partial class Lobby
{
	public const int MaxLine = 200, BoardLines = 60;

	/// The crew's roles, one console each: the pilot's seat and the three stations (ShipStation.Kind, in order).
	/// Each is held by one player; with four players, four roles
	public static readonly string[] Roles = { "Pilot", "Telescope", "Navigation", "Engineering" };

	/// The role this player had when the host launched (0, the pilot, out of a session): GameSetUp seats them there
	public static int LaunchedRole { get; private set; }

	private readonly Dictionary<int, LobbyPlayer> _room = new();   // the host's: by connection
	private List<LobbyPlayer> _players = new();                    // everyone's: as the host last sent it
	private readonly List<LobbyLine> _board = new();

	/// Who's in the lobby, the host first
	public IReadOnlyList<LobbyPlayer> Players => _players;

	/// The message board, oldest first
	public IReadOnlyList<LobbyLine> Board => _board;

	public bool MeReady { get; private set; }

	/// The host pressed Launch: the menus load the multiplayer scene (everyone, the host included)
	public static event Action Launched;

	/// Everyone in the lobby has a role and is ready (and there's someone to play with)
	public bool AllReady => _players.Count > 1 && _players.TrueForAll(p => p.Ready && p.Role >= 0);

	public void SetReady(bool ready)
	{
		if (!_network || !_network.ClientManager.Started)
		{
			return;
		}
		MeReady = ready;
		_network.ClientManager.Broadcast(new LobbyReady { Ready = ready });
		Changed?.Invoke();
	}

	/// The host takes everyone into the game, once they're all ready
	public void Launch()
	{
		if (!IsHost || !AllReady || !_network || !_network.ServerManager.Started)
		{
			return;
		}
		_network.ServerManager.Broadcast(new LobbyLaunch());
	}

	/// Asks the host for a role (refused if someone else has it); asking for the one already held gives it up, so two
	/// players can trade
	public void ChooseRole(int role)
	{
		if (!_network || !_network.ClientManager.Started || role < 0 || role >= Roles.Length)
		{
			return;
		}
		_network.ClientManager.Broadcast(new LobbyRole { Role = role });
	}

	/// Picks this player's suit colour (any of SuitPalette's; two players may share one)
	public void ChooseColour(int colour)
	{
		if (!_network || !_network.ClientManager.Started || colour < 0 || colour >= SuitPalette.Count)
		{
			return;
		}
		_network.ClientManager.Broadcast(new LobbyColour { Colour = colour });
	}

	/// This player's suit colour as the host last sent it, -1 before it arrives
	public int MyColour => Player(MyId).Colour;

	/// A player by connection, as the host last sent them (a blank one, Colour -1, if not known)
	public LobbyPlayer Player(int id)
	{
		foreach (var p in _players)
		{
			if (p.Id == id)
			{
				return p;
			}
		}
		return new LobbyPlayer { Id = id, Name = "Crewmate", Role = -1, Colour = -1 };
	}

	private int MyId => _network && _network.ClientManager.Started ? _network.ClientManager.Connection.ClientId : -2;

	/// This player's connection id (-2 when not connected)
	public int MyConnection => MyId;

	/// This player's role as the host last sent it, -1 before it arrives
	public int MyRole
	{
		get
		{
			var me = MyId;
			foreach (var p in _players)
			{
				if (p.Id == me)
				{
					return p.Role;
				}
			}
			return -1;
		}
	}

	/// Who holds a role ("" when it's free)
	public string RoleHolder(int role)
	{
		foreach (var p in _players)
		{
			if (p.Role == role)
			{
				return p.Name;
			}
		}
		return "";
	}

	public void Say(string text)
	{
		text = Clean(text);
		if (text.Length == 0 || !_network || !_network.ClientManager.Started)
		{
			return;
		}
		_network.ClientManager.Broadcast(new LobbySay { Text = text });
	}

	private void RegisterRoom(NetworkManager network)
	{
		network.ServerManager.RegisterBroadcast<LobbyHello>(OnHello);
		network.ServerManager.RegisterBroadcast<LobbyReady>(OnReady);
		network.ServerManager.RegisterBroadcast<LobbyRole>(OnRole);
		network.ServerManager.RegisterBroadcast<LobbyColour>(OnColour);
		network.ServerManager.RegisterBroadcast<LobbySay>(OnSay);
		network.ServerManager.OnRemoteConnectionState += OnRemoteState;
		network.ClientManager.RegisterBroadcast<LobbyRoster>(OnRoster);
		network.ClientManager.RegisterBroadcast<LobbyLine>(OnLine);
		network.ClientManager.RegisterBroadcast<LobbyLaunch>((_, _) =>
		{
			LaunchedRole = Mathf.Max(0, MyRole);
			StartSession();
			Launched?.Invoke();
		});
		network.ClientManager.OnAuthenticated += () => network.ClientManager.Broadcast(new LobbyHello { Name = MyName() });
	}

	/// Out of a session: the next game starts in the pilot's seat as before
	public static void ForgetLaunchedRole() => LaunchedRole = 0;

	private void ClearRoom()
	{
		_room.Clear();
		_players = new List<LobbyPlayer>();
		_board.Clear();
		MeReady = false;
	}

	/// Steam's name when Steam is running, else the computer's user
	private static string MyName() => SteamSession.Ready ? SteamFriends.GetPersonaName() : Environment.UserName;

	private static string Clean(string text)
	{
		text = (text ?? "").Replace("\n", " ").Replace("\r", " ").Trim();
		return text.Length > MaxLine ? text.Substring(0, MaxLine) : text;
	}

	// ---- the host's side

	/// For the networking tests: only players whose names pass come in (the host always does); others are let go at
	/// once. Null, as in the game, lets everyone in
	public static Func<string, bool> Admit;

	private void OnHello(NetworkConnection connection, LobbyHello hello, Channel channel)
	{
		if (Admit != null && !connection.IsLocalClient && !Admit(hello.Name ?? ""))
		{
			connection.Disconnect(true);
			return;
		}

		var name = Clean(hello.Name);
		if (name.Length == 0)
		{
			name = "Player";
		}
		// Two copies on one PC (Multiplayer Play Mode) share a Steam name: number the second
		var unique = name;
		for (var n = 2; Taken(unique, connection.ClientId); n++)
		{
			unique = $"{name} ({n})";
		}
		var joined = !_room.TryGetValue(connection.ClientId, out var before);
		// Everyone starts with no role and picks one
		// and a random colour, one no one else has while there are any left
		_room[connection.ClientId] = new LobbyPlayer
		{
			Id = connection.ClientId, Name = unique, Ready = false, Host = connection.IsLocalClient, Role = joined ? -1 : before.Role,
			Colour = joined ? RandomColour() : before.Colour,
		};
		SendRoster();
		if (joined)
		{
			_network.ServerManager.Broadcast(new LobbyLine { Name = "", Text = $"{unique} joined" });
		}
	}

	private bool Taken(string name, int except)
	{
		foreach (var p in _room.Values)
		{
			if (p.Id != except && p.Name == name)
			{
				return true;
			}
		}
		return false;
	}

	private void OnReady(NetworkConnection connection, LobbyReady ready, Channel channel)
	{
		if (!_room.TryGetValue(connection.ClientId, out var player))
		{
			return;
		}
		// Ready only with a role
		player.Ready = ready.Ready && player.Role >= 0;
		_room[connection.ClientId] = player;
		SendRoster();
	}

	private void OnRole(NetworkConnection connection, LobbyRole wanted, Channel channel)
	{
		if (!_room.TryGetValue(connection.ClientId, out var player) || wanted.Role < 0 || wanted.Role >= Roles.Length)
		{
			return;
		}
		if (wanted.Role == player.Role)
		{
			// Given up: no role, and so not ready
			player.Role = -1;
			player.Ready = false;
		}
		else
		{
			foreach (var other in _room.Values)
			{
				if (other.Id != player.Id && other.Role == wanted.Role)
				{
					return;
				}
			}
			player.Role = wanted.Role;
		}

		_room[connection.ClientId] = player;
		SendRoster();
	}

	private void OnColour(NetworkConnection connection, LobbyColour wanted, Channel channel)
	{
		if (!_room.TryGetValue(connection.ClientId, out var player) || wanted.Colour < 0 || wanted.Colour >= SuitPalette.Count)
		{
			return;
		}
		player.Colour = wanted.Colour;
		_room[connection.ClientId] = player;
		SendRoster();
	}

	private int RandomColour()
	{
		var free = new List<int>();
		for (var i = 0; i < SuitPalette.Count; i++)
		{
			var taken = false;
			foreach (var p in _room.Values)
			{
				if (p.Colour == i)
				{
					taken = true;
				}
			}
			if (!taken)
			{
				free.Add(i);
			}
		}

		return free.Count > 0 ? free[UnityEngine.Random.Range(0, free.Count)] : UnityEngine.Random.Range(0, SuitPalette.Count);
	}

	private void OnSay(NetworkConnection connection, LobbySay say, Channel channel)
	{
		var text = Clean(say.Text);
		if (text.Length == 0 || !_room.TryGetValue(connection.ClientId, out var player))
		{
			return;
		}
		_network.ServerManager.Broadcast(new LobbyLine { Name = player.Name, Text = text });
	}

	private void OnRemoteState(NetworkConnection connection, RemoteConnectionStateArgs args)
	{
		if (args.ConnectionState != RemoteConnectionState.Stopped || !_room.TryGetValue(connection.ClientId, out var player))
		{
			return;
		}
		_room.Remove(connection.ClientId);
		SendRoster();
		CheckGo();
		_network.ServerManager.Broadcast(new LobbyLine { Name = "", Text = $"{player.Name} left" });
	}

	private void SendRoster()
	{
		var players = new List<LobbyPlayer>(_room.Values);
		players.Sort((a, b) => a.Host != b.Host ? (a.Host ? -1 : 1) : a.Id.CompareTo(b.Id));
		_network.ServerManager.Broadcast(new LobbyRoster { Players = players });
	}

	// ---- everyone's side

	private void OnRoster(LobbyRoster roster, Channel channel)
	{
		_players = roster.Players ?? new List<LobbyPlayer>();
		Changed?.Invoke();
	}

	private void OnLine(LobbyLine line, Channel channel)
	{
		if (line.Name == "")
		{
			Note?.Invoke(line.Text);
		}
		_board.Add(line);
		if (_board.Count > BoardLines)
		{
			_board.RemoveAt(0);
		}
		Changed?.Invoke();
	}
}
