#if FISHNET
using System.Collections.Generic;
using Adrenak.UniMic;
using Adrenak.UniVoice;
using Adrenak.UniVoice.Filters;
using Adrenak.UniVoice.Inputs;
using Adrenak.UniVoice.Networks;
using Adrenak.UniVoice.Outputs;
using FishNet.Managing;
using UnityEngine;

/// Voice chat between the crew (Majeric, 2026-10-04: "Let's add voice", with UniVoice, which they installed): UniVoice's
/// FishNet server and client carry the voices over the game's own connection, Opus-compressed (Concentus), from the
/// first microphone (UniMic). Push to talk: hold B. A voice plays from the crewmate's head while the listener and the
/// speaker are both in the ship's cabin (there's air between them), and otherwise over the suit radio: flat, any
/// distance, narrowed to a radio's band. The Voice volume in Settings sets its level. The microphone only records
/// while connected to a game.
public class CrewVoice : MonoBehaviour
{
	public static CrewVoice Instance { get; private set; }

	/// Holding the talk key now, in a game
	public static bool Talking { get; private set; }

	/// Connected to a game with voice
	public static bool Live => Instance && Instance._session != null && Manager && Manager.IsClientStarted;

	/// The network manager, or null: FishNet's InstanceFinder logs "NetworkManager not found" every time it finds none,
	/// which in a solo game was every frame (an editor log line a frame costs time and garbage)
	private static NetworkManager Manager => NetworkManager.Instances.Count > 0 ? NetworkManager.Instances[0] : null;

	/// The voice chat's session on this machine (null when there's no network), for the tests
	public static ClientSession<int> Session => Instance ? Instance._session : null;

	/// This machine's id in the voice chat (-1 until it has joined) and how many others it hears, for the tests
	public static int Id => Instance && Instance._session != null ? Instance._session.Client.ID : -1;
	public static int Peers => Instance && Instance._session != null ? Instance._session.Client.PeerIDs.Count : 0;

	[Tooltip("Hold to talk")]
	public KeyCode talkKey = KeyCode.B;
	[Tooltip("In the cabin, a voice is full up to this far (m) and fades out by maxDistance")]
	public float minDistance = 1.5f;
	public float maxDistance = 18;

	private NetworkManager _manager;
	private FishNetServer _server;
	private ClientSession<int> _session;
	private Mic.Device _mic;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	private static void Install()
	{
		if (Instance)
		{
			return;
		}
		GameObject go = new GameObject("Crew Voice");
		DontDestroyOnLoad(go);
		Instance = go.AddComponent<CrewVoice>();
	}

	private void OnDestroy()
	{
		TearDown();
		if (Instance == this)
		{
			Instance = null;
		}
	}

	private void Update()
	{
		// Made with the network manager (UniVoice's server and client hook its connection events as they're made, so
		// they must exist before anyone connects) and remade if it's replaced
		NetworkManager manager = Manager;
		if (manager != _manager)
		{
			TearDown();
			_manager = manager;
			if (manager)
			{
				SetUp();
			}
		}

		if (_session == null)
		{
			return;
		}
		bool connected = manager && manager.IsClientStarted;
		if (_mic != null)
		{
			if (connected && !_mic.IsRecording)
			{
				_mic.StartRecording(60);
			}
			else if (!connected && _mic.IsRecording)
			{
				_mic.StopRecording();
			}
		}

		// In menus, paused and on the loading screen too (Majeric, 2026-10-04: "you can't continue to talk when the game
		// level is loading" is what they've always hated in other games): this object outlives the scenes
		Talking = connected && Application.isFocused && Input.GetKey(talkKey);
		_session.InputEnabled = Talking;
		foreach (KeyValuePair<int, IAudioOutput> pair in _session.PeerOutputs)
		{
			Place(pair.Key, pair.Value);
		}
	}

	private void SetUp()
	{
		_server = new FishNetServer();
		FishNetClient client = new FishNetClient();
		client.OnPeerJoined += id => GameConsole.Log("Voice", $"crewmate {id} joined the voice chat");
		client.OnPeerLeft += id => GameConsole.Log("Voice", $"crewmate {id} left the voice chat");
		IAudioInput input;
		Mic.Init();
		if (Mic.AvailableDevices.Count > 0)
		{
			_mic = Mic.AvailableDevices[0];
			input = new UniMicInput(_mic);
			GameConsole.Log("Voice", "microphone: " + _mic.Name);
		}
		else
		{
			input = new EmptyAudioInput();
			GameConsole.Log("Voice", "no microphone: you can hear the crew, not talk");
		}

		_session = new ClientSession<int>(client, input, new StreamedAudioSourceOutput.Factory());
		_session.InputFilters.Add(new ConcentusEncodeFilter());
		_session.AddOutputFilter<ConcentusDecodeFilter>(() => new ConcentusDecodeFilter());
		_session.InputEnabled = false;
	}

	private void TearDown()
	{
		Talking = false;
		if (_mic != null && _mic.IsRecording)
		{
			_mic.StopRecording();
		}
		_mic = null;
		_session?.Dispose();
		_session = null;
		_server?.Dispose();
		_server = null;
	}

	/// Where a crewmate's voice comes from: their head when the two of you share the cabin, else the radio
	private void Place(int id, IAudioOutput output)
	{
		if (output is not StreamedAudioSourceOutput streamed || !streamed)
		{
			return;
		}
		AudioSource source = streamed.Stream.UnityAudioSource;
		Camera cam = Camera.main;
		ShipCabin cabin = ShipCabin.Instance;
		bool inCabin = cam && cabin && cabin.ContainsRendered(cam.transform.position) && CrewSync.HeadOf(id, out Vector3 head) && cabin.ContainsRendered(head);
		if (inCabin && CrewSync.HeadOf(id, out Vector3 at))
		{
			streamed.transform.position = at;
			source.spatialBlend = 1;
			source.rolloffMode = AudioRolloffMode.Linear;
			source.minDistance = minDistance;
			source.maxDistance = maxDistance;
		}
		else
		{
			source.spatialBlend = 0;
		}

		source.volume = GameAudio.Level(SoundChannel.Voice);
		Radio(streamed.gameObject, !inCabin);
	}

	/// A radio's band: no deep lows or bright highs (real filters on the voice's own source)
	private static void Radio(GameObject go, bool on)
	{
		if (!go.TryGetComponent(out AudioHighPassFilter high))
		{
			high = go.AddComponent<AudioHighPassFilter>();
			high.cutoffFrequency = 300;
		}

		if (!go.TryGetComponent(out AudioLowPassFilter low))
		{
			low = go.AddComponent<AudioLowPassFilter>();
			low.cutoffFrequency = 3400;
		}

		high.enabled = on;
		low.enabled = on;
	}
}
#endif
