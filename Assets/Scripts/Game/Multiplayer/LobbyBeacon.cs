using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using UnityEngine;

/// Games on this network, found without typing an address (zero configuration, Majeric 2026-10-02): a hosting game
/// announces itself once a second to a multicast group, and every game listens there and lists what it hears, so a
/// host on this PC (Multiplayer Play Mode's players, a second copy) or another PC on the network shows up in the
/// Join screen by itself. A listing is dropped when it's quiet for a few seconds. Lives on the Lobby's object.
public class LobbyBeacon : MonoBehaviour
{
	private const int Port = 47777;
	private static readonly IPAddress Group = IPAddress.Parse("239.255.42.99");
	private const string Tag = "HELIOPAUSE1";
	private const float Interval = 1, ForgetAfter = 4;

	/// A game heard on the network
	public struct Heard
	{
		public string Name, Address;
		public int Players, MaxPlayers;
		public bool InGame;
		public float LastHeard;
	}

	private Lobby _lobby;
	private UdpClient _listener, _sender;
	private readonly string _session = Guid.NewGuid().ToString("N").Substring(0, 8);
	private readonly Dictionary<string, Heard> _heard = new();
	private float _nextSend;

	/// The games heard lately, by name (this one left out)
	public List<Heard> Games()
	{
		var list = new List<Heard>();
		foreach (var game in _heard.Values)
		{
			if (Time.unscaledTime - game.LastHeard < ForgetAfter)
			{
				list.Add(game);
			}
		}
		list.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
		return list;
	}

	public static LobbyBeacon Install(Lobby lobby)
	{
		var beacon = lobby.GetComponent<LobbyBeacon>();
		if (!beacon)
		{
			beacon = lobby.gameObject.AddComponent<LobbyBeacon>();
		}
		beacon._lobby = lobby;
		return beacon;
	}

	private void OnEnable()
	{
		try
		{
			// Shared, so every game on this PC can listen on the same port
			_listener = new UdpClient { ExclusiveAddressUse = false };
			_listener.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
			_listener.Client.Bind(new IPEndPoint(IPAddress.Any, Port));
			_listener.JoinMulticastGroup(Group);
			_listener.Client.Blocking = false;
			_sender = new UdpClient { MulticastLoopback = true, Ttl = 1 };
		}
		catch (Exception e)
		{
			Debug.LogWarning($"LobbyBeacon: can't listen for games on the network ({e.Message}); join by address instead");
			Close();
		}
	}

	private void OnDisable() => Close();

	private void Close()
	{
		_listener?.Close();
		_sender?.Close();
		_listener = null;
		_sender = null;
	}

	private void Update()
	{
		Listen();
		if (_sender == null || !_lobby || !_lobby.IsHost || _lobby.Now != Lobby.State.InLobby || Time.unscaledTime < _nextSend)
		{
			return;
		}
		_nextSend = Time.unscaledTime + Interval;
		var name = _lobby.Players.Count > 0 ? _lobby.Players[0].Name : "Heliopause";
		var inGame = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != Frontend.MenuScene;
		var message = string.Join("|", Tag, _session, Clean(name), _lobby.Players.Count, Lobby.MaxPlayers, inGame ? 1 : 0);
		var bytes = Encoding.UTF8.GetBytes(message);
		try
		{
			_sender.Send(bytes, bytes.Length, new IPEndPoint(Group, Port));
		}
		catch (Exception)
		{
			// No network (or multicast blocked): nothing to announce on
		}
	}

	private void Listen()
	{
		if (_listener == null)
		{
			return;
		}
		try
		{
			while (_listener.Available > 0)
			{
				var from = new IPEndPoint(IPAddress.Any, 0);
				var parts = Encoding.UTF8.GetString(_listener.Receive(ref from)).Split('|');
				if (parts.Length < 6 || parts[0] != Tag || parts[1] == _session)
				{
					continue;
				}
				_heard[parts[1]] = new Heard
				{
					Name = parts[2],
					// A game on this PC is reached by localhost (its own address may not route to itself)
					Address = IsThisMachine(from.Address) ? "localhost" : from.Address.ToString(),
					Players = int.TryParse(parts[3], out var players) ? players : 0,
					MaxPlayers = int.TryParse(parts[4], out var max) ? max : Lobby.MaxPlayers,
					InGame = parts[5] == "1",
					LastHeard = Time.unscaledTime,
				};
			}
		}
		catch (Exception)
		{
			// A bad packet or a closed socket: skip it
		}
	}

	private static string Clean(string text) => (text ?? "").Replace("|", "/");

	private static bool IsThisMachine(IPAddress address)
	{
		if (IPAddress.IsLoopback(address))
		{
			return true;
		}
		try
		{
			foreach (var mine in Dns.GetHostAddresses(Dns.GetHostName()))
			{
				if (mine.Equals(address))
				{
					return true;
				}
			}
		}
		catch (Exception)
		{
			// No name lookup: treat it as another machine
		}

		return false;
	}
}
