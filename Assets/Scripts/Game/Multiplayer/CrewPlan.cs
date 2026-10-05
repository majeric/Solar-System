using System.Collections.Generic;
using FishNet.Broadcast;
using FishNet.Connection;
using FishNet.Managing;
using FishNet.Transporting;
using UnityEngine;

/// The navigation station's flight plan as one player left it: the burns (their moments on the crew's shared step
/// clock, so each machine reads them by its own), and whether the autopilot is to fly it
public struct FlightPlanState : IBroadcast
{
	/// The sender's connection (it doesn't apply its own plan back)
	public int From;
	/// Seconds on the shared clock (CrewClock's step count times the physics step)
	public double[] At;
	public Vector3[] DeltaV;
	public byte[] Kind;
	public bool Engaged;
	/// How far ahead the plan's predictions reach, on the shared clock (0: the predictor's own horizon)
	public double Until;
}

/// Multiplayer, the flight plan kept the same for everyone: the navigator may not be the one flying the ship, so a
/// plan made at the navigation station (NavPlan) is sent to the host, which passes it to the others; the flyer's
/// autopilot (NavAutopilot) flies it, and its burns done come back the same way. Everyone's hologram shows it.
/// Sends at most ten times a second while a burn is being dragged, and once more at the end. Lives on the Lobby's
/// object beside CrewShip.
public class CrewPlan : MonoBehaviour
{
	private const float SendInterval = 0.1f;

	/// In a multiplayer game, another machine flies the ship (so this one's autopilot doesn't)
	public static bool NotFlyer { get; private set; }

	private Lobby _lobby;
	private NetworkManager _network;
	private bool _dirty;
	private float _nextSend;
	private readonly List<PlannedBurn> _received = new();

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics() => NotFlyer = false;

	public static void Install(Lobby lobby, NetworkManager network)
	{
		CrewPlan plan = lobby.GetComponent<CrewPlan>();
		if (!plan)
		{
			plan = lobby.gameObject.AddComponent<CrewPlan>();
		}
		plan._lobby = lobby;
		plan._network = network;
		network.ServerManager.RegisterBroadcast<FlightPlanState>(plan.Relay);
		network.ClientManager.RegisterBroadcast<FlightPlanState>(plan.Receive);
		NavPlan.Changed -= plan.OnChanged;
		NavPlan.Changed += plan.OnChanged;
	}

	private void OnDestroy()
	{
		NavPlan.Changed -= OnChanged;
		NotFlyer = false;
	}

	private bool Live => _lobby && _lobby.InGame && _network && _network.ClientManager.Started;

	private void OnChanged()
	{
		if (Live)
		{
			_dirty = true;
		}
	}

	private void Update()
	{
		bool live = Live;
		NotFlyer = live && _lobby.Players.Count > 0 && FlyerId() != _lobby.MyConnection;
		if (!live)
		{
			_dirty = false;
			return;
		}

		if (!_dirty || Time.unscaledTime < _nextSend)
		{
			return;
		}
		_dirty = false;
		_nextSend = Time.unscaledTime + SendInterval;
		IReadOnlyList<PlannedBurn> burns = NavPlan.Burns;
		FlightPlanState state = new FlightPlanState { From = _lobby.MyConnection, At = new double[burns.Count], DeltaV = new Vector3[burns.Count], Kind = new byte[burns.Count], Engaged = NavPlan.Engaged };
		double offset = SharedNow() - GameClock.Now;
		state.Until = NavPlan.Until > 0 ? NavPlan.Until + offset : 0;
		for (int i = 0; i < burns.Count; i++)
		{
			state.At[i] = burns[i].At + offset;
			state.DeltaV[i] = burns[i].DeltaV;
			state.Kind[i] = burns[i].Kind;
		}

		_network.ClientManager.Broadcast(state);
	}

	/// The shared clock now: the step count everyone keeps with the host's (CrewClock), else this machine's own
	private static double SharedNow() => CrewClock.Step > 0 ? CrewClock.Step * (double)Time.fixedDeltaTime : GameClock.Now;

	// ---- the host passes it on to everyone but the sender

	private void Relay(NetworkConnection from, FlightPlanState state, Channel channel)
	{
		foreach (NetworkConnection to in _network.ServerManager.Clients.Values)
		{
			if (to != from)
			{
				_network.ServerManager.Broadcast(to, state);
			}
		}
	}

	private void Receive(FlightPlanState state, Channel channel)
	{
		if (state.From == _lobby.MyConnection)
		{
			return;
		}
		_received.Clear();
		double offset = GameClock.Now - SharedNow();
		int n = Mathf.Min(state.At?.Length ?? 0, state.DeltaV?.Length ?? 0);
		for (int i = 0; i < n; i++)
		{
			byte kind = state.Kind != null && i < state.Kind.Length ? state.Kind[i] : PlannedBurn.Fixed;
			_received.Add(new PlannedBurn { At = state.At[i] + offset, DeltaV = state.DeltaV[i], Kind = kind });
		}
		NavPlan.Replace(_received, state.Engaged, state.Until > 0 ? state.Until + offset : 0);
	}

	/// The Pilot role's connection, else the host's (as CrewShip)
	private int FlyerId()
	{
		int host = -1;
		foreach (LobbyPlayer p in _lobby.Players)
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
}
