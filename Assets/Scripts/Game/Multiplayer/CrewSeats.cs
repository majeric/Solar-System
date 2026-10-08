using System.Collections.Generic;
using FishNet.Broadcast;
using FishNet.Connection;
using FishNet.Managing;
using FishNet.Transporting;
using UnityEngine;

/// A seat taken (0 the pilot's, 1 to 3 the stations, as CrewPose.Seat) or left (-1), told to the host
public struct SeatClaim : IBroadcast
{
	public int Seat;
}

/// The host's answer to a claim it refused: the seat and who holds it
public struct SeatRefused : IBroadcast
{
	public int Seat;
	public int Holder;
}

/// Multiplayer, one player per seat, decided by the host (Majeric, 2026-10-03: a seat holds one player at a time).
/// Each game checks a seat looks free before sitting (CrewSync.SeatHolder, from the crewmates' poses), but two
/// players pressing F at the same free seat in the same instant both saw it free and both sat. So each game tells the
/// host whenever its astronaut sits down or gets up; the host keeps who sits where, takes the claims in the order they
/// arrive and refuses a seat already held, and the refused player stands up again ("Bot took that seat first"), as
/// the door's presses are put in the host's order (CrewDoor). Lives on the Lobby's object beside CrewSync.
public class CrewSeats : MonoBehaviour
{
	private NetworkManager _network;
	private Lobby _lobby;

	// The host's: who sits in each seat (by connection), and my own seat as last told
	private readonly Dictionary<int, int> _holders = new();
	private int _told = -1;

	public static void Install(Lobby lobby, NetworkManager network)
	{
		CrewSeats seats = lobby.GetComponent<CrewSeats>();
		if (!seats)
		{
			seats = lobby.gameObject.AddComponent<CrewSeats>();
		}
		seats._lobby = lobby;
		seats._network = network;
		network.ServerManager.RegisterBroadcast<SeatClaim>(seats.Decide);
		network.ClientManager.RegisterBroadcast<SeatRefused>(seats.Refused);
	}

	/// The host's: who holds a seat (a connection's client id), for the tests; -1 if nobody
	public int HolderOf(int seat) => _holders.TryGetValue(seat, out int holder) ? holder : -1;

	// ---- the host: claims in the order they arrive

	private void Decide(NetworkConnection from, SeatClaim claim, Channel channel)
	{
		// Its old seat is free now, and so is any whose holder has left the game
		List<int> free = new List<int>();
		foreach ((int seat, int holder) in _holders)
		{
			if (holder == from.ClientId || !_network.ServerManager.Clients.ContainsKey(holder))
			{
				free.Add(seat);
			}
		}
		foreach (int seat in free)
		{
			_holders.Remove(seat);
		}
		if (claim.Seat < 0)
		{
			return;
		}
		if (_holders.TryGetValue(claim.Seat, out int other))
		{
			_network.ServerManager.Broadcast(from, new SeatRefused { Seat = claim.Seat, Holder = other });
			return;
		}
		_holders[claim.Seat] = from.ClientId;
	}

	// ---- everyone: say when my astronaut sits down or gets up, and stand up if refused

	private void Update()
	{
		bool live = _lobby && _lobby.Now == Lobby.State.InLobby && _network && _network.ClientManager.Started;
		Ship ship = live ? Ship.Main : null;
		if (!ship)
		{
			_told = -1;
			return;
		}
		int seat = MySeat(ship);
		if (seat == _told)
		{
			return;
		}
		_told = seat;
		_network.ClientManager.Broadcast(new SeatClaim { Seat = seat });
	}

	private void Refused(SeatRefused refused, Channel channel)
	{
		Ship ship = Ship.Main;
		if (!ship || MySeat(ship) != refused.Seat)
		{
			return;
		}
		if (refused.Seat == 0)
		{
			ship.TogglePiloting();
		}
		else
		{
			ship.LeaveSeat();
		}
		_told = -1;
		OrbitTeleport messages = ship.GetComponent<OrbitTeleport>();
		if (messages)
		{
			messages.ShowMessage($"{_lobby.Player(refused.Holder).Name} took that seat first");
		}
	}

	private static int MySeat(Ship ship) => ship.IsPiloted ? 0 : ship.SeatedAt ? CrewSync.SeatOf(ship.SeatedAt) : -1;
}
