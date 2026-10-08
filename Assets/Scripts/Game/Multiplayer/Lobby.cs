using System;
using System.Collections.Generic;
using FishNet.Managing;
using FishNet.Transporting;
using FishNet.Transporting.Multipass;
using FishNet.Transporting.Tugboat;
using Steamworks;
using UnityEngine;

/// The multiplayer lobby: hosting a friends-only Steam lobby (up to MaxPlayers), joining a friend's, accepting Steam
/// invites (from the friends list, or the game launched by one with +connect_lobby), and the FishNet session under it.
/// The host runs the server over Steam and Tugboat at once: friends connect over Steam to the host's Steam ID, and a
/// second copy on the same PC (which can't have a second Steam account) joins by IP address over Tugboat. Lives for
/// the whole run; the menus read it and listen to Changed. The room itself (players, ready, the message board) is in
/// Lobby.Room.cs.
public partial class Lobby : MonoBehaviour
{
	public const int MaxPlayers = 4;
	private const string GameKey = "game", GameValue = "Heliopause", HostKey = "host";

	public enum State { None, Creating, Joining, InLobby }

	public static Lobby Instance { get; private set; }

	/// Anything a lobby screen shows changed: who's in it, its state, a name arriving from Steam
	public static event Action Changed;

	/// This client lost the host without leaving itself (the host quit, or the connection dropped), with why: the
	/// menus warn and go back to the main menu
	public static event Action<string> Disconnected;

	/// A note about the session for the screen: someone joined or left
	public static event Action<string> Note;

	/// A Steam invite was accepted: the menus open the lobby (and call JoinPendingInvite) once on the main menu
	public static event Action InviteAccepted;

	public State Now { get; private set; }
	public bool IsHost { get; private set; }
	public string Status { get; private set; } = "";
	public bool HasPendingInvite => _pendingInvite.IsValid();
	public bool OverSteam => _lobby.IsValid();

	private CSteamID _lobby, _pendingInvite;
	private bool _leaving;   // a Leave of our own in progress: the connection stopping isn't a loss
	private NetworkManager _network;
	private Callback<LobbyCreated_t> _created;
	private Callback<LobbyEnter_t> _entered;
	private Callback<GameLobbyJoinRequested_t> _joinRequested;
	private Callback<LobbyChatUpdate_t> _membersChanged;
	private Callback<LobbyDataUpdate_t> _dataChanged;
	private Callback<PersonaStateChange_t> _namesChanged;

	// Statics outlive play mode with domain reload off
	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		Instance = null;
		Changed = null;
		InviteAccepted = null;
		Launched = null;
		Disconnected = null;
		Note = null;
		Admit = null;
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
	private static void Install()
	{
		if (Instance)
		{
			return;
		}
		GameObject go = new GameObject("Lobby");
		DontDestroyOnLoad(go);
		go.AddComponent<Lobby>();
	}

	/// Games on this network, heard without an address
	public LobbyBeacon Beacon { get; private set; }

	private void Awake()
	{
		Instance = this;
		Beacon = LobbyBeacon.Install(this);
		bool steam = SteamSession.Start();
		Debug.Log(steam ? $"Lobby: Steam is running, signed in as {SteamFriends.GetPersonaName()} (app {SteamUtils.GetAppID()})" : $"Lobby: Steam isn't available ({SteamSession.Problem}); multiplayer by IP address only");
		if (!steam)
		{
			return;
		}
		_created = Callback<LobbyCreated_t>.Create(OnCreated);
		_entered = Callback<LobbyEnter_t>.Create(OnEntered);
		_joinRequested = Callback<GameLobbyJoinRequested_t>.Create(r => AcceptInvite(r.m_steamIDLobby));
		_membersChanged = Callback<LobbyChatUpdate_t>.Create(_ => Changed?.Invoke());
		_dataChanged = Callback<LobbyDataUpdate_t>.Create(_ => Changed?.Invoke());
		_namesChanged = Callback<PersonaStateChange_t>.Create(_ => Changed?.Invoke());

		// Launched by accepting an invite while the game wasn't running: Steam passes +connect_lobby <id>
		string[] args = Environment.GetCommandLineArgs();
		for (int i = 0; i < args.Length - 1; i++)
		{
			if (args[i] == "+connect_lobby" && ulong.TryParse(args[i + 1], out ulong id))
			{
				AcceptInvite(new CSteamID(id));
			}
		}
	}

	private void Update()
	{
		SteamSession.Tick();
		CheckGo();
	}

	private void OnApplicationQuit()
	{
		Leave();
		SteamSession.Stop();
	}

	// ---- what the menus call

	/// Hosts: a friends-only Steam lobby when Steam is running, else a session others reach by this PC's IP address
	public void Host()
	{
		if (Now != State.None)
		{
			return;
		}
		IsHost = true;
		if (SteamSession.Ready)
		{
			Set(State.Creating, "Creating a lobby");
			SteamMatchmaking.CreateLobby(ELobbyType.k_ELobbyTypeFriendsOnly, MaxPlayers);
		}
		else if (StartHosting())
		{
			Set(State.InLobby, $"Steam isn't available ({SteamSession.Problem}): friends can join by this PC's IP address");
		}
	}

	/// Joins a friend's Steam lobby (from the Join list, or an accepted invite)
	public void Join(CSteamID lobby)
	{
		if (!SteamSession.Ready || !lobby.IsValid())
		{
			return;
		}
		if (Now != State.None)
		{
			Leave();
		}
		IsHost = false;
		Set(State.Joining, "Joining");
		SteamMatchmaking.JoinLobby(lobby);
	}

	/// Joins a host by IP address over Tugboat (another copy on this PC: "localhost")
	public void JoinByAddress(string address)
	{
		if (Now != State.None)
		{
			Leave();
		}
		address = string.IsNullOrWhiteSpace(address) ? "localhost" : address.Trim();
		NetworkManager network = Network();
		if (!(network.TransportManager.Transport is Multipass multipass))
		{
			return;
		}
		IsHost = false;
		multipass.SetClientTransport<Tugboat>();
		multipass.ClientTransport.SetClientAddress(address);
		Set(State.Joining, $"Connecting to {address}");
		if (!network.ClientManager.StartConnection())
		{
			Fail($"Couldn't connect to {address}");
		}
	}

	/// The invite accepted last, joined now (the menus call this once the main menu is showing)
	public void JoinPendingInvite()
	{
		CSteamID lobby = _pendingInvite;
		_pendingInvite = CSteamID.Nil;
		if (lobby.IsValid() && lobby != _lobby)
		{
			Join(lobby);
		}
	}

	/// Opens Steam's invite dialog for this lobby (the overlay works in builds; in the editor, invite from the Steam
	/// friends list instead: right-click a friend, Invite to Game)
	public void Invite()
	{
		if (_lobby.IsValid())
		{
			SteamFriends.ActivateGameOverlayInviteDialog(_lobby);
		}
	}

	/// Leaves the lobby or the game: as the host, closes the session for everyone (they're warned and sent home)
	public void Leave()
	{
		_leaving = true;
		if (_lobby.IsValid())
		{
			SteamMatchmaking.LeaveLobby(_lobby);
		}
		_lobby = CSteamID.Nil;
		if (_network)
		{
			if (_network.ClientManager.Started)
			{
				_network.ClientManager.StopConnection();
			}
			if (_network.ServerManager.Started)
			{
				_network.ServerManager.StopConnection(true);
			}
		}

		IsHost = false;
		ClearRoom();
		EndSession();
		ForgetLaunchedRole();
		_leaving = false;
		Set(State.None, "");
	}

	/// Friends playing Heliopause in a lobby right now, to join from the Join screen
	public List<(string name, CSteamID lobby)> FriendLobbies()
	{
		List<(string, CSteamID)> list = new List<(string, CSteamID)>();
		if (!SteamSession.Ready)
		{
			return list;
		}
		AppId_t app = SteamUtils.GetAppID();
		int count = SteamFriends.GetFriendCount(EFriendFlags.k_EFriendFlagImmediate);
		for (int i = 0; i < count; i++)
		{
			CSteamID friend = SteamFriends.GetFriendByIndex(i, EFriendFlags.k_EFriendFlagImmediate);
			if (SteamFriends.GetFriendGamePlayed(friend, out FriendGameInfo_t game) && game.m_steamIDLobby.IsValid() && game.m_gameID.AppID() == app)
			{
				list.Add((SteamFriends.GetFriendPersonaName(friend), game.m_steamIDLobby));
			}
		}

		return list;
	}

	// ---- Steam's side

	private void AcceptInvite(CSteamID lobby)
	{
		if (!lobby.IsValid() || lobby == _lobby)
		{
			return;
		}
		_pendingInvite = lobby;
		InviteAccepted?.Invoke();
	}

	private void OnCreated(LobbyCreated_t result)
	{
		if (Now != State.Creating)
		{
			return;
		}
		if (result.m_eResult != EResult.k_EResultOK)
		{
			Fail($"Steam couldn't create a lobby ({result.m_eResult})");
			return;
		}

		_lobby = new CSteamID(result.m_ulSteamIDLobby);
		// Tagged, since Spacewar's (App ID 480) lobbies are shared with every game testing on it
		SteamMatchmaking.SetLobbyData(_lobby, GameKey, GameValue);
		SteamMatchmaking.SetLobbyData(_lobby, HostKey, SteamUser.GetSteamID().m_SteamID.ToString());
		if (StartHosting())
		{
			Set(State.InLobby, "Hosting: invite friends through Steam");
		}
	}

	private void OnEntered(LobbyEnter_t entered)
	{
		CSteamID lobby = new CSteamID(entered.m_ulSteamIDLobby);
		if (IsHost || Now != State.Joining)
		{
			return;
		}
		if (entered.m_EChatRoomEnterResponse != (uint)EChatRoomEnterResponse.k_EChatRoomEnterResponseSuccess)
		{
			Fail("That lobby can't be joined (full, closed or gone)");
			return;
		}

		if (SteamMatchmaking.GetLobbyData(lobby, GameKey) != GameValue)
		{
			SteamMatchmaking.LeaveLobby(lobby);
			Fail("That lobby isn't a Heliopause game");
			return;
		}

		_lobby = lobby;
		NetworkManager network = Network();
		if (!(network.TransportManager.Transport is Multipass multipass))
		{
			return;
		}
		multipass.SetClientTransport<FishySteamworks.FishySteamworks>();
		multipass.ClientTransport.SetClientAddress(SteamMatchmaking.GetLobbyData(lobby, HostKey));
		Set(State.Joining, "Connecting to the host");
		if (!network.ClientManager.StartConnection())
		{
			Fail("Couldn't connect to the host");
		}
	}

	// ---- FishNet's side

	/// The server on every transport, and the host's own client by Tugboat to itself
	private bool StartHosting()
	{
		NetworkManager network = Network();
		if (!(network.TransportManager.Transport is Multipass multipass) || !network.ServerManager.StartConnection())
		{
			Fail("Couldn't start hosting");
			return false;
		}

		multipass.SetClientTransport<Tugboat>();
		multipass.ClientTransport.SetClientAddress("localhost");
		network.ClientManager.StartConnection();
		return true;
	}

	/// The scene's network manager, or one from Resources/Network Manager (Multipass over FishySteamworks and Tugboat)
	private NetworkManager Network()
	{
		if (_network)
		{
			return _network;
		}
		_network = FindFirstObjectByType<NetworkManager>();
		if (!_network)
		{
			_network = Instantiate(Resources.Load<GameObject>("Network Manager")).GetComponent<NetworkManager>();
		}
		_network.ClientManager.OnClientConnectionState += OnClientState;
		RegisterRoom(_network);
		CrewSync.Install(this, _network);
		CrewShip.Install(this, _network);
		CrewDoor.Install(this, _network);
		CrewSeats.Install(this, _network);
		CrewClock.Install(this, _network);
		CrewWorld.Install(this, _network);
		CrewPlan.Install(this, _network);
		RegisterSession(_network);
		_network.ServerManager.OnRemoteConnectionState += (_, _) => Changed?.Invoke();
		return _network;
	}

	private void OnClientState(ClientConnectionStateArgs args)
	{
		if (args.ConnectionState == LocalConnectionState.Started && Now == State.Joining)
		{
			Set(State.InLobby, "In the lobby: waiting for the host");
		}
		else if (args.ConnectionState == LocalConnectionState.Stopped && !IsHost && Now != State.None && !_leaving)
		{
			string why = Now == State.Joining ? "Couldn't reach the host" : "The host has left the game";
			Fail(why);
			Disconnected?.Invoke(why);
		}
	}

	private void Fail(string why)
	{
		Leave();
		Status = why;
		Changed?.Invoke();
	}

	private void Set(State state, string status)
	{
		Now = state;
		Status = status;
		Changed?.Invoke();
	}
}
