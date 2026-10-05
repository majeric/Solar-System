using FishNet.Broadcast;
using FishNet.Connection;
using FishNet.Managing;
using FishNet.Transporting;
using UnityEngine;

/// Something in the shared game state changed: a cat rescued (Kind Cat, Key its id) or a body or place charted
/// (Kind Chart, Key as Charts keeps it) or a space elevator car sent from a panel (Kind Elevator, Key its path)
public struct WorldEvent : IBroadcast
{
	public const byte Cat = 0, Chart = 1, Elevator = 2;
	public byte Kind;
	public string Key;
}

/// Multiplayer, the crew's shared progress (docs/multiplayer-physics-strategy.md, principle 6): a cat rescued or a
/// body charted by any player is rescued or charted for everyone. Each change goes to the host, which passes it to
/// all; applying one doesn't send it again. When the game starts, the host sends everything it has, so the crew
/// begins with the host's progress (added to each player's own). Lives on the Lobby's object.
public class CrewWorld : MonoBehaviour
{
	private Lobby _lobby;
	private NetworkManager _network;

	public static void Install(Lobby lobby, NetworkManager network)
	{
		CrewWorld world = lobby.GetComponent<CrewWorld>();
		if (!world)
		{
			world = lobby.gameObject.AddComponent<CrewWorld>();
		}
		world._lobby = lobby;
		world._network = network;
		network.ServerManager.RegisterBroadcast<WorldEvent>(world.Relay);
		network.ClientManager.RegisterBroadcast<WorldEvent>(world.Receive);
		CatRescue.CatRescued -= world.OnRescued;
		CatRescue.CatRescued += world.OnRescued;
		Charts.Added -= world.OnCharted;
		Charts.Added += world.OnCharted;
		Lobby.WorldGo -= world.ShareAll;
		Lobby.WorldGo += world.ShareAll;
		ElevatorCar.Sent -= world.OnSent;
		ElevatorCar.Sent += world.OnSent;
	}

	private void OnDestroy()
	{
		CatRescue.CatRescued -= OnRescued;
		Charts.Added -= OnCharted;
		Lobby.WorldGo -= ShareAll;
		ElevatorCar.Sent -= OnSent;
	}

	private void OnSent(ElevatorCar car) => Send(WorldEvent.Elevator, car.Key);

	private bool Live => _lobby && _lobby.InGame && _network && _network.ClientManager.Started;

	private void OnRescued(string id) => Send(WorldEvent.Cat, id);

	private void OnCharted(string key) => Send(WorldEvent.Chart, key);

	private void Send(byte kind, string key)
	{
		if (Live)
		{
			_network.ClientManager.Broadcast(new WorldEvent { Kind = kind, Key = key });
		}
	}

	/// The host, at the go: everything it has, to everyone
	private void ShareAll()
	{
		if (!_lobby || !_lobby.IsHost || !_network || !_network.ServerManager.Started)
		{
			return;
		}
		foreach (string id in CatRescue.RescuedIds)
		{
			_network.ServerManager.Broadcast(new WorldEvent { Kind = WorldEvent.Cat, Key = id });
		}
		foreach (string key in Charts.Keys)
		{
			_network.ServerManager.Broadcast(new WorldEvent { Kind = WorldEvent.Chart, Key = key });
		}
	}

	private void Relay(NetworkConnection from, WorldEvent e, Channel channel) => _network.ServerManager.Broadcast(e);

	private void Receive(WorldEvent e, Channel channel)
	{
		if (string.IsNullOrEmpty(e.Key))
		{
			return;
		}
		if (e.Kind == WorldEvent.Cat)
		{
			CatRescue.RescueFromNetwork(e.Key);
		}
		else if (e.Kind == WorldEvent.Chart)
		{
			Charts.ChartFromNetwork(e.Key);
		}
		else if (e.Kind == WorldEvent.Elevator)
		{
			foreach (ElevatorCar car in FindObjectsByType<ElevatorCar>(FindObjectsSortMode.None))
			{
				if (car.Key == e.Key)
				{
					car.SendFromNetwork();
				}
			}
		}
	}
}
