using System.Collections.Generic;
using FishNet.Broadcast;
using FishNet.Managing;
using FishNet.Transporting;
using UnityEngine;

/// The host's step count, and where the bodies were at that step (relative to the sun, double precision, in
/// NBodySimulation's order), for the others to keep in step with and check against
public struct ClockState : IBroadcast
{
	public long Step;
	public double[] Bodies;
}

/// Multiplayer, the step clock (docs/multiplayer-physics-strategy.md, principle 3): from the host's go, every machine
/// counts its physics steps; the host sends its count twice a second, and the others slew their time scale (up to
/// MaxSlew either way) to keep their count with it, so the deterministic solar system stays the same everywhere.
/// The bodies' positions come with the count, so each machine can measure how far its solar system is from the
/// host's (Divergence, for the tests and the debug overlay). Lives on the Lobby's object.
public class CrewClock : MonoBehaviour
{
	private const int SendEvery = 25, Keep = 600;
	private const float MaxSlew = 0.1f, SlewPerStep = 0.02f;

	/// Physics steps since the host said go (0 out of a game)
	public static long Step { get; private set; }

	/// The host's step count, as last heard and estimated forward (by half the round trip)
	public static double HostStep { get; private set; }

	/// How far this machine's bodies are from the host's at the same step, the worst of them (m; -1 not yet known)
	public static double Divergence { get; private set; } = -1;

	/// The time that timetables run by (the monorail, the elevator car, the street lamps, Geometry Nodes' Scene Time):
	/// in a multiplayer game the shared step clock, else the game's
	public static float WorldFixedTime => Step > 0 ? Step * Time.fixedDeltaTime : Time.fixedTime;

	/// Geometry Nodes' Scene Time (animated graphs: the tram) on the world clock in play, so every player sees them in
	/// the same place (Majeric, 2026-10-03: everything on the shared world clock)
	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
	private static void ClockTheGraphs()
	{
		GeometryNodes.GeometryGraphRenderer.SceneClock = () => WorldFixedTime;
	}

	/// The time scale the clock is running at (1 on the host)
	public static float Slew { get; private set; } = 1;

	private Lobby _lobby;
	private NetworkManager _network;
	private readonly Dictionary<long, double[]> _history = new();
	private readonly Queue<long> _order = new();

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		Step = 0;
		HostStep = 0;
		Divergence = -1;
		Slew = 1;
	}

	public static void Install(Lobby lobby, NetworkManager network)
	{
		CrewClock clock = lobby.GetComponent<CrewClock>();
		if (!clock)
		{
			clock = lobby.gameObject.AddComponent<CrewClock>();
		}
		clock._lobby = lobby;
		clock._network = network;
		network.ClientManager.RegisterBroadcast<ClockState>(clock.Receive);
	}

	private bool Running => _lobby && _lobby.InGame && _lobby.WorldReleased && _network && _network.ClientManager.Started;

	private void FixedUpdate()
	{
		if (!Running)
		{
			if (Step != 0 || _history.Count > 0)
			{
				Step = 0;
				_history.Clear();
				_order.Clear();
				Divergence = -1;
				Slew = 1;
			}

			return;
		}

		Step++;
		double[] bodies = Snapshot();
		_history[Step] = bodies;
		_order.Enqueue(Step);
		while (_order.Count > Keep)
		{
			_history.Remove(_order.Dequeue());
		}
		if (_lobby.IsHost && Step % SendEvery == 0 && _network.ServerManager.Started)
		{
			_network.ServerManager.Broadcast(new ClockState { Step = Step, Bodies = bodies }, true, Channel.Unreliable);
		}
	}

	private void Update()
	{
		// Paused by its menu, a player's world keeps running in a game (it can't stop for the others); Frontend
		// leaves the time scale to this
		if (Running && !_lobby.IsHost && Time.timeScale > 0)
		{
			Time.timeScale = Slew;
		}
	}

	private void Receive(ClockState state, Channel channel)
	{
		if (!Running || _lobby.IsHost)
		{
			return;
		}
		double rtt = _network.TimeManager.RoundTripTime / 1000.0;
		HostStep = state.Step + rtt / 2 / Time.fixedDeltaTime;
		double behind = HostStep - Step;
		Slew = Mathf.Abs((float)behind) < 1 ? 1 : Mathf.Clamp(1 + (float)behind * SlewPerStep, 1 - MaxSlew, 1 + MaxSlew);
		if (_history.TryGetValue(state.Step, out double[] mine) && state.Bodies != null && mine.Length == state.Bodies.Length)
		{
			double worst = 0.0;
			for (int i = 0; i + 2 < mine.Length; i += 3)
			{
				double dx = mine[i] - state.Bodies[i];
				double dy = mine[i + 1] - state.Bodies[i + 1];
				double dz = mine[i + 2] - state.Bodies[i + 2];
				worst = System.Math.Max(worst, System.Math.Sqrt(dx * dx + dy * dy + dz * dz));
			}

			Divergence = worst;
		}
	}

	/// Every body's position relative to the sun, x, y, z in turn
	private static double[] Snapshot()
	{
		CelestialBody[] bodies = GameWorld.Current.Bodies;
		CelestialBody sun = null;
		foreach (CelestialBody b in bodies)
		{
			if (b.bodyType == CelestialBody.BodyType.Sun)
			{
				sun = b;
			}
		}
		Vector3d origin = sun ? sun.SimPosition : new Vector3d(0, 0, 0);
		double[] values = new double[bodies.Length * 3];
		for (int i = 0; i < bodies.Length; i++)
		{
			Vector3d p = bodies[i].SimPosition - origin;
			values[i * 3] = p.x;
			values[i * 3 + 1] = p.y;
			values[i * 3 + 2] = p.z;
		}

		return values;
	}
}
