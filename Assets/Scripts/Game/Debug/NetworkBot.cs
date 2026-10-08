#if UNITY_EDITOR
using System.Collections.Generic;
using FishNet.Managing;
using FishNet.Transporting;
using FishNet.Transporting.Multipass;
using FishNet.Transporting.Tugboat;
using UnityEngine;

/// A scripted player for the networking tests (NetworkTests): another FishNet client in the same editor, joining
/// this game's host by address, over a network made as bad as asked (FishNet's latency simulator: latency, loss,
/// reordering). It says what a player says (its name, role, readiness, lines, poses, the ship's state as pilot, door
/// presses) and remembers what it hears, for the tests to check. Not a game: no world of its own.
public class NetworkBot
{
	public readonly string Name;
	public NetworkManager Network { get; private set; }
	public int Id => Network && Network.ClientManager.Started ? Network.ClientManager.Connection.ClientId : -1;
	public bool Connected => Network && Network.ClientManager.Started && Network.ClientManager.Connection.IsAuthenticated;

	public List<LobbyPlayer> Roster = new();
	public readonly List<LobbyLine> Lines = new();
	public readonly List<CrewPose> Poses = new();
	public readonly List<WorldEvent> Events = new();
	public bool Launched, Go;
	public ShipDoorState? Door;
	public FlightPlanState? Plan;
	public int Clocks;
	public long LastStep;
	public int LastBodies;

	private NetworkBot(string name) => Name = name;

	// Every bot made this play session. A bot left connected when play stopped kept its transport running (the editor's
	// domain reload is off) and reconnected to the next run's host, filling its room before the test began
	// (2026-10-04: "hosting didn't start (InLobby, 3 player(s): Majeric, Bot (2), Bot)")
	private static readonly List<NetworkBot> All = new();
	private static bool _hooked;

	/// Disconnects and removes every bot (the tests' end, and play mode's)
	public static void LeaveAll()
	{
		foreach (var bot in All.ToArray())
		{
			bot.Leave();
		}
		All.Clear();
	}

	/// Makes and connects a bot. Latency in ms; loss and reordering as fractions of messages
	public static NetworkBot Join(string name, long latency = 0, double loss = 0, double reorder = 0)
	{
		var bot = new NetworkBot(name);
		All.Add(bot);
		if (!_hooked)
		{
			_hooked = true;
			Application.quitting += LeaveAll;   // raised when play mode ends in the editor too
		}
		// Made under an inactive holder so its Awake waits until it may live beside the game's own network manager
		var holder = new GameObject("Network Bot holder");
		holder.SetActive(false);
		var go = Object.Instantiate(Resources.Load<GameObject>("Network Manager"), holder.transform);
		go.name = "Network Bot " + name;
		var network = go.GetComponent<NetworkManager>();
		var persistence = typeof(NetworkManager).GetField("_persistence", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
		var allowMultiple = System.Enum.Parse(persistence.FieldType, "AllowMultiple");
		persistence.SetValue(network, allowMultiple);
		go.transform.SetParent(null);
		Object.Destroy(holder);
		Object.DontDestroyOnLoad(go);
		bot.Network = network;

		var simulator = network.TransportManager.LatencySimulator;
		if (latency > 0 || loss > 0 || reorder > 0)
		{
			simulator.SetEnabled(true);
			simulator.SetLatency(latency);
			simulator.SetPacketLoss(loss);
			simulator.SetOutOfOrder(reorder);
		}

		var client = network.ClientManager;
		client.RegisterBroadcast<LobbyRoster>((m, _) => bot.Roster = m.Players ?? new List<LobbyPlayer>());
		client.RegisterBroadcast<LobbyLine>((m, _) => bot.Lines.Add(m));
		client.RegisterBroadcast<LobbyLaunch>((_, _) => bot.Launched = true);
		client.RegisterBroadcast<LobbyGo>((_, _) => bot.Go = true);
		client.RegisterBroadcast<ClockState>((m, _) =>
		{
			bot.Clocks++;
			bot.LastStep = m.Step;
			bot.LastBodies = m.Bodies != null ? m.Bodies.Length / 3 : 0;
		});
		client.RegisterBroadcast<CrewPose>((m, _) => bot.Poses.Add(m));
		client.RegisterBroadcast<ShipDoorState>((m, _) => bot.Door = m);
		client.RegisterBroadcast<FlightPlanState>((m, _) => bot.Plan = m);
		client.RegisterBroadcast<WorldEvent>((m, _) => bot.Events.Add(m));
		client.OnAuthenticated += () => client.Broadcast(new LobbyHello { Name = name });

		var multipass = (Multipass)network.TransportManager.Transport;
		multipass.SetClientTransport<Tugboat>();
		multipass.ClientTransport.SetClientAddress("localhost");
		client.StartConnection();
		return bot;
	}

	public LobbyPlayer Me()
	{
		foreach (var p in Roster)
		{
			if (p.Id == Id)
			{
				return p;
			}
		}
		return new LobbyPlayer { Id = -1, Role = -1 };
	}

	public void Role(int role) => Send(new LobbyRole { Role = role });
	public void Ready(bool ready) => Send(new LobbyReady { Ready = ready });
	public void Say(string text) => Send(new LobbySay { Text = text });
	public void Loaded() => Send(new LobbyLoaded());
	public void Pose(CrewPose pose) => Send(pose, Channel.Unreliable);
	public void ShipState(ShipState state) => Send(state, Channel.Unreliable);
	public void PressDoor(bool open, bool ladder) => Send(new ShipDoorState { Open = open, LadderWanted = ladder });
	public void SendPlan(FlightPlanState plan) => Send(plan);
	public void ClaimSeat(int seat) => Send(new SeatClaim { Seat = seat });
	public void Event(byte kind, string key) => Send(new WorldEvent { Kind = kind, Key = key });

	private void Send<T>(T message, Channel channel = Channel.Reliable) where T : struct, FishNet.Broadcast.IBroadcast
	{
		if (Connected)
		{
			Network.ClientManager.Broadcast(message, channel);
		}
	}

	/// Speaks into the voice chat: an already encoded frame, sent as UniVoice's own client sends one (its FishNet
	/// message: the AUDIO_FRAME tag, this bot's id, the frame), so the host hears it as a crewmate's voice (CrewVoice)
	public void SendVoice(Adrenak.UniVoice.AudioFrame frame)
	{
		if (!Connected)
		{
			return;
		}
		var writer = new Adrenak.BRW.BytesWriter();
		writer.WriteString(Adrenak.UniVoice.Networks.FishNetBroadcastTags.AUDIO_FRAME);
		writer.WriteInt(Id);
		writer.WriteLong(frame.timestamp);
		writer.WriteInt(frame.frequency);
		writer.WriteInt(frame.channelCount);
		writer.WriteByteArray(frame.samples);
		Network.ClientManager.Broadcast(new Adrenak.UniVoice.Networks.FishNetBroadcast { data = writer.Bytes }, Channel.Unreliable);
	}

	public void Leave()
	{
		if (!Network)
		{
			return;
		}
		if (Network.ClientManager.Started)
		{
			Network.ClientManager.StopConnection();
		}
		Object.Destroy(Network.gameObject);
		Network = null;
	}
}
#endif
