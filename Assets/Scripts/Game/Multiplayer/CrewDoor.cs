using FishNet.Broadcast;
using FishNet.Connection;
using FishNet.Managing;
using FishNet.Transporting;
using UnityEngine;

/// The ship's iris door and ladder as one player left them: open or shut, and whether the ladder is wanted out
public struct ShipDoorState : IBroadcast
{
	public bool Open;
	public bool LadderWanted;
}

/// Multiplayer, the ship's door and ladder kept the same for everyone (Majeric, 2026-10-03): each game watches its
/// own copy, and when it changes (a door button, P for the ladder, the pilot taking the seat, anything) it tells
/// the host, which passes it to everyone, the sender too, so all apply the changes in the host's order (two presses at
/// once end the same everywhere). The flyer also sends the state when the game starts, so everyone begins alike.
/// Lives on the Lobby's object beside CrewShip.
public class CrewDoor : MonoBehaviour
{
	private Lobby _lobby;
	private NetworkManager _network;
	private Ship _ship;
	private Ladder _ladder;
	private bool _knownOpen, _knownLadder, _sentFirst;
	private float _nextLook;

	public static void Install(Lobby lobby, NetworkManager network)
	{
		var door = lobby.GetComponent<CrewDoor>();
		if (!door)
		{
			door = lobby.gameObject.AddComponent<CrewDoor>();
		}
		door._lobby = lobby;
		door._network = network;
		network.ServerManager.RegisterBroadcast<ShipDoorState>(door.Relay);
		network.ClientManager.RegisterBroadcast<ShipDoorState>(door.Receive);
	}

	private void Relay(NetworkConnection from, ShipDoorState state, Channel channel) => _network.ServerManager.Broadcast(state);

	private void Receive(ShipDoorState state, Channel channel)
	{
		if (!FindShip())
		{
			return;
		}
		if (_ship.HatchOpen != state.Open)
		{
			_ship.ToggleHatch();
		}
		if (_ladder && _ladder.Wanted != state.LadderWanted)
		{
			_ladder.Toggle();
		}
		_knownOpen = state.Open;
		_knownLadder = state.LadderWanted;
	}

	private void Update()
	{
		var live = _lobby && _lobby.Now == Lobby.State.InLobby && _network && _network.ClientManager.Started;
		if (!live)
		{
			_ship = null;
			_sentFirst = false;
			return;
		}

		if (!FindShip())
		{
			return;
		}
		var open = _ship.HatchOpen;
		var ladder = _ladder && _ladder.Wanted;
		var flyer = _lobby.Players.Count > 0 && FlyerId() == _lobby.MyConnection;
		if (open == _knownOpen && ladder == _knownLadder && (_sentFirst || !flyer))
		{
			return;
		}
		_sentFirst = true;
		_knownOpen = open;
		_knownLadder = ladder;
		_network.ClientManager.Broadcast(new ShipDoorState { Open = open, LadderWanted = ladder });
	}

	/// The Pilot role's connection, else the host's (as CrewShip)
	private int FlyerId()
	{
		var host = -1;
		foreach (var p in _lobby.Players)
		{
			if (p.Role == 0)
			{
				return p.Id;
			}
			if (p.Host)
			{
				host = p.Id;
			}
		}

		return host;
	}

	private bool FindShip()
	{
		if (_ship)
		{
			return true;
		}
		if (Time.unscaledTime < _nextLook)
		{
			return false;
		}
		_nextLook = Time.unscaledTime + 1;
		_ship = FindFirstObjectByType<Ship>();
		if (!_ship)
		{
			return false;
		}
		_ladder = _ship.GetComponentInChildren<Ladder>(true);
		_knownOpen = _ship.HatchOpen;
		_knownLadder = _ladder && _ladder.Wanted;
		return true;
	}
}
