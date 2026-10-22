#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Adrenak.UniVoice;
using Adrenak.UniVoice.Filters;
using FishNet.Connection;
using FishNet.Managing;
using UnityEngine;

/// The networking tests (docs/multiplayer-physics-strategy.md, "How it's tested"): this editor hosts, and bots
/// (NetworkBot: more FishNet clients in the same editor, over FishNet's latency simulator) are the other players.
/// One session, in order: the lobby in the Frontend scene, then the launch into the multiplayer scene and the tests
/// in the game, ending with a bot leaving. Run in play mode in the Frontend scene, with Multiplayer Play Mode's
/// virtual players switched off: NetworkTests.Run() (or tools/network-tests.sh), then read Status and Report.
public class NetworkTests : MonoBehaviour
{
	// Animator parameters: hashed with Animator.StringToHash (a Shader.PropertyToID id, which the code cleanup
	// (6c9c16b) put here, is another number: the animators silently ignored it)
	private static readonly int SeatId = Animator.StringToHash("Seat");

	public static string Status = "idle";
	public static string Report = "";

	private readonly StringBuilder _report = new();
	private bool _failed;
	private string _failure;
	private NetworkBot _pilot, _crew;

	// The pilot flies over a bad network: 100 ms each way, 5% of messages lost, 5% out of order
	private const long BadLatency = 100;
	private const double BadLoss = 0.05, BadReorder = 0.05;

	private static readonly (string name, Func<NetworkTests, IEnumerator> test)[] Tests =
	{
		("Lobby: bots join with names of their own", t => t.Join()),
		("Lobby: one player to a role", t => t.Roles()),
		("Lobby: launch waits for everyone to be ready", t => t.ReadyGate()),
		("Lobby: a line reaches the board", t => t.Board()),
		("Launch: the worlds start together", t => t.Launch()),
		("Clock: the host's step count reaches everyone", t => t.Clock()),
		("Voice: the voice chat joins with the game", t => t.VoiceJoins()),
		("Voice: a bot's meow reaches the host as it was said", t => t.VoiceMeow()),
		("Crewmate: a bot at a station shows there", t => t.SeatedCrewmate()),
		("Crewmate: a bot's flashlight shines where it looks, and not from a seat", t => t.CrewFlashlight()),
		("Door: two presses at once end the same everywhere", t => t.DoorRace()),
		("Seats: two players at one free seat at once, only one sits", t => t.SeatRace()),
		("Plan: the navigator's flight plan reaches everyone, on their own clocks", t => t.PlanShared()),
		("Warp: the time warp stays off in a multiplayer game", t => t.NoWarp()),
		("Follow: a passenger stays aboard while the pilot flies hard over a bad network", t => t.Follow()),
		("Follow: the pilot goes quiet for 3 s and the passenger stays aboard", t => t.Stall()),
		("Leave: a bot that goes leaves the room and the cabin", t => t.LeaveRoom()),
	};

	public static string Run(string filter = "")
	{
		if (!Application.isPlaying)
		{
			return "Enter play mode first";
		}
		NetworkTests existing = FindFirstObjectByType<NetworkTests>();
		if (existing)
		{
			Destroy(existing.gameObject);
		}
		PlayerController.TraceContacts = true;
		NetworkTests runner = new GameObject("Network Tests").AddComponent<NetworkTests>();
		DontDestroyOnLoad(runner.gameObject);
		runner.StartCoroutine(runner.RunAll(filter ?? ""));
		return "started";
	}

	private IEnumerator RunAll(string filter)
	{
		Status = "running";
		Report = "";
		Frontend.QuickStartSuppressed = true;
		// Only the bots come in: a Multiplayer Play Mode player still on (its quick start joining) is turned away
		Lobby.Admit = name => name.StartsWith("Bot");
		// Multiplayer Play Mode's virtual players read the same switch: off, so their quick start doesn't join
		bool quickStart = UnityEditor.EditorPrefs.GetBool(Frontend.QuickStartKey, true);
		UnityEditor.EditorPrefs.SetBool(Frontend.QuickStartKey, false);
		int passed = 0;
		int failed = 0;

		// The main menu first
		float until = Time.unscaledTime + 30;
		while ((!Frontend.Instance || Frontend.Instance.CurrentPage != Frontend.Page.Home || !Lobby.Instance) && Time.unscaledTime < until)
		{
			yield return null;
		}
		if (!Lobby.Instance || !Frontend.Instance || Frontend.Instance.CurrentPage != Frontend.Page.Home)
		{
			UnityEditor.EditorPrefs.SetBool(Frontend.QuickStartKey, quickStart);
			Status = "failed: not on the main menu (run in the Frontend scene)";
			yield break;
		}

		string[] wanted = (filter ?? "").Split('|').Select(f => f.Trim()).Where(f => f.Length > 0).ToArray();
		bool Picked(string name) => wanted.Length == 0 || wanted.Any(w => name.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0);
		// The session runs through: a test not picked still runs (the later ones stand on it), but isn't reported
		foreach ((string name, Func<NetworkTests, IEnumerator> test) in Tests)
		{
			bool picked = Picked(name);
			Status = "running " + name;
			_failed = false;
			_failure = null;
			float t0 = Time.unscaledTime;
			IEnumerator routine = test(this);
			while (true)
			{
				object current;
				try
				{
					if (!routine.MoveNext())
					{
						break;
					}
					current = routine.Current;
				}
				catch (Exception e)
				{
					Fail("threw " + e.GetType().Name + ": " + e.Message);
					break;
				}

				if (_failed)
				{
					break;
				}
				yield return current;
			}

			if (picked)
			{
				string line = (_failed ? "FAIL " : "PASS ") + name + $" ({Time.unscaledTime - t0:F0} s)" + (_failed ? ": " + _failure : "");
				_report.AppendLine(line);
				Debug.Log("NETTEST " + line);
				if (_failed)
				{
					failed++;
				}
				else
				{
					passed++;
				}
				Report = _report.ToString();
			}

			// A failed step the rest stands on ends the run
			if (_failed && Array.IndexOf(Tests.Select(t => t.name).ToArray(), name) < 5)
			{
				// Named even when it wasn't picked, so a filtered run says what stopped it
				_report.AppendLine($"    (stopped at \"{name}\": {_failure}; the session can't go on without it, so the rest weren't run)");
				break;
			}
		}

		_pilot?.Leave();
		_crew?.Leave();
		if (Lobby.Instance)
		{
			Lobby.Instance.Leave();
		}
		Frontend.QuickStartSuppressed = false;
		Lobby.Admit = null;
		UnityEditor.EditorPrefs.SetBool(Frontend.QuickStartKey, quickStart);
		Report = _report.ToString();
		NetworkBot.LeaveAll();
		Status = failed == 0 ? $"passed {passed}" : $"failed {failed} of {passed + failed}";
		Debug.Log("NETTEST " + Status);
	}

	private void Fail(string message)
	{
		if (_failed)
		{
			return;
		}
		_failed = true;
		_failure = message;
	}

	private void Check(bool condition, string message)
	{
		if (!condition)
		{
			Fail(message);
		}
	}

	private void Note(string text) => _report.AppendLine("    " + text);

	private static Lobby Host => Lobby.Instance;

	/// Waits until condition holds or seconds pass (real time: the game's may be slewed)
	private static IEnumerator Until(Func<bool> condition, float seconds)
	{
		float end = Time.unscaledTime + seconds;
		while (!condition() && Time.unscaledTime < end)
		{
			yield return null;
		}
	}

	private static IEnumerator Seconds(float seconds)
	{
		float end = Time.unscaledTime + seconds;
		while (Time.unscaledTime < end)
		{
			yield return null;
		}
	}

	// ---------------------------------------------------------------- the lobby

	private IEnumerator Join()
	{
		NetworkBot.LeaveAll();
		Host.Host();
		yield return Until(() => Host.Now == Lobby.State.InLobby, 10);
		// Anything already connected is a stray from an earlier run (a bot whose transport outlived its play session):
		// sent away before the test's own bots join
		NetworkManager network = FishNet.InstanceFinder.NetworkManager;
		if (network && network.ServerManager.Started)
		{
			List<NetworkConnection> strays = network.ServerManager.Clients.Values.Where(c => !c.IsLocalClient).ToList();
			foreach (NetworkConnection stray in strays)
			{
				stray.Disconnect(true);
			}
			if (strays.Count > 0)
			{
				Note($"sent away {strays.Count} stray connection(s) from an earlier run");
			}
		}

		yield return Until(() => Host.Now == Lobby.State.InLobby && Host.Players.Count == 1, 10);
		Check(Host.Now == Lobby.State.InLobby && Host.Players.Count == 1, $"hosting didn't start ({Host.Now}, {Host.Players.Count} player(s): {string.Join(", ", Host.Players.Select(p => p.Name))}, {Host.Status})");
		if (_failed)
		{
			yield break;
		}
		// Two bots with the same name; the pilot over the bad network
		_pilot = NetworkBot.Join("Bot", BadLatency, BadLoss, BadReorder);
		_crew = NetworkBot.Join("Bot");
		bool In(NetworkBot bot) => bot.Connected && Host.Players.Any(p => p.Id == bot.Id);
		yield return Until(() => In(_pilot) && In(_crew) && _pilot.Roster.Count == Host.Players.Count && _crew.Roster.Count == Host.Players.Count, 15);
		Check(In(_pilot), "the pilot bot (over the bad network) isn't in the room");
		Check(In(_crew), "the crew bot isn't in the room");
		Check(Host.Players.Count == 3, $"the host's room has {Host.Players.Count} players, not 3");
		Check(_pilot.Roster.Count == 3 && _crew.Roster.Count == 3, $"the bots see {_pilot.Roster.Count} and {_crew.Roster.Count} players");
		List<string> names = Host.Players.Select(p => p.Name).ToList();
		Note("players: " + string.Join(", ", names));
		Check(names.Distinct().Count() == names.Count, "two players share a name: " + string.Join(", ", names));
	}

	private IEnumerator Roles()
	{
		Host.ChooseRole(1);   // the telescope: this editor follows the bot pilot later
		_pilot.Role(0);
		// The pilot's request crosses the bad network: once the host has given it the seat, the other bot asks too
		yield return Until(() => Host.Players.Any(p => p.Id == _pilot.Id && p.Role == 0), 5);
		_crew.Role(0);        // asked for second: refused
		yield return Until(() => _pilot.Me().Role == 0 && Host.MyRole == 1, 5);
		yield return Seconds(1);
		Check(Host.Players.Count(p => p.Role == 0) == 1, "the pilot's seat went to " + Host.Players.Count(p => p.Role == 0) + " players");
		Check(_pilot.Me().Role == 0, $"the bot that asked first isn't the pilot (role {_pilot.Me().Role})");
		Check(_crew.Me().Role == -1, $"the bot that asked second got a role anyway ({_crew.Me().Role})");
		_crew.Role(3);
		yield return Until(() => _crew.Me().Role == 3, 5);
		Check(_crew.Me().Role == 3, "the second bot couldn't take the free engineering station");
		Check(Host.MyRole == 1, $"the host isn't at the telescope (role {Host.MyRole})");
	}

	private IEnumerator ReadyGate()
	{
		Host.SetReady(true);
		_pilot.Ready(true);
		yield return Until(() => _pilot.Me().Ready && Host.MeReady, 5);
		yield return Seconds(0.5f);
		Check(!Host.AllReady, "everyone reads as ready with one bot not");
		Host.Launch();
		yield return Seconds(1);
		Check(!_pilot.Launched && !_crew.Launched, "launched with a player not ready");
		_crew.Ready(true);
		yield return Until(() => Host.AllReady, 5);
		Check(Host.AllReady, "not everyone reads as ready after all were");
	}

	private IEnumerator Board()
	{
		_crew.Say("hello crew");
		yield return Until(() => Host.Board.Any(l => l.Text == "hello crew") && _pilot.Lines.Any(l => l.Text == "hello crew"), 5);
		Check(Host.Board.Any(l => l.Text == "hello crew" && l.Name.StartsWith("Bot")), "the line didn't reach the host's board");
		Check(_pilot.Lines.Any(l => l.Text == "hello crew"), "the line didn't reach the other bot");
	}

	// ---------------------------------------------------------------- into the game

	private IEnumerator Launch()
	{
		Host.Launch();
		yield return Until(() => _pilot.Launched && _crew.Launched, 5);
		Check(_pilot.Launched && _crew.Launched, "the launch didn't reach both bots");
		if (_failed)
		{
			yield break;
		}
		// The host's world loads and waits for the crew; the bots hold off reporting in until it's waiting
		yield return Until(() => LoadedCount() >= 1 || Host.WorldReleased, 120);
		Check(LoadedCount() >= 1, "the host's own world never reported in");
		yield return Seconds(2);
		Check(!Host.WorldReleased, "the host's world started before the bots had loaded");
		_pilot.Loaded();
		yield return Seconds(1);
		Check(!Host.WorldReleased, "the host's world started with one bot still loading");
		_crew.Loaded();
		yield return Until(() => Host.WorldReleased && _pilot.Go && _crew.Go, 5);
		Check(Host.WorldReleased && _pilot.Go && _crew.Go, $"go didn't reach everyone (host {Host.WorldReleased}, bots {_pilot.Go} {_crew.Go})");
		yield return Until(() => Frontend.Instance.CurrentPage == Frontend.Page.Playing, 30);
		Check(Frontend.Instance.CurrentPage == Frontend.Page.Playing, "the game didn't start playing");
	}

	private int LoadedCount()
	{
		FieldInfo field = typeof(Lobby).GetField("_loaded", BindingFlags.NonPublic | BindingFlags.Instance);
		return field?.GetValue(Host) is HashSet<int> set ? set.Count : -1;
	}

	private IEnumerator Clock()
	{
		int before = _pilot.Clocks;
		yield return Until(() => _pilot.Clocks >= before + 3 && _crew.Clocks >= 3, 5);
		Check(_pilot.Clocks >= before + 3, "the pilot (over the bad network) heard the clock only " + (_pilot.Clocks - before) + " times");
		Check(_crew.LastBodies == NBodySimulation.Bodies.Length, $"the clock carries {_crew.LastBodies} bodies, not {NBodySimulation.Bodies.Length}");
		Check(Math.Abs(_crew.LastStep - CrewClock.Step) < 60, $"the bot's last step {_crew.LastStep} is far from the host's {CrewClock.Step}");
		Note($"host step {CrewClock.Step}, bots heard {_pilot.LastStep} and {_crew.LastStep}");
	}

	// ---------------------------------------------------------------- in the game

	private static Ship Ship => Ship.Main;
	private static PlayerController Player => FindFirstObjectByType<PlayerController>(FindObjectsInactive.Include);

	private IEnumerator SeatedCrewmate()
	{
		// The crew bot sits at the engineering station (seat 3)
		Transform crewmate = null;
		float end = Time.unscaledTime + 4;
		while (Time.unscaledTime < end)
		{
			_crew.Pose(new CrewPose { Seat = 3, Rotation = Quaternion.identity, Grounded = true });
			// By the crew bot's own lobby name (both bots are called Bot)
			GameObject figure = GameObject.Find($"Crewmate {Host.Player(_crew.Id).Name}");
			crewmate = figure ? figure.transform : null;
			if (crewmate && Time.unscaledTime > end - 2)
			{
				break;
			}
			yield return Seconds(1f / 15);
		}

		Check(crewmate, "no crewmate appeared for the bot");
		if (_failed)
		{
			yield break;
		}
		// Measured once the frame's placing is done: crewmates are set in their seats in LateUpdate, and measured before
		// it the moving ship had already gone a frame on under the figure (2 m at the test's speed: the 2.07 m failure)
		yield return new WaitForEndOfFrame();
		ShipStation station = Ship.GetComponentsInChildren<ShipStation>(true).First(s => s.kind == ShipStation.Kind.Engineering);
		float distance = (crewmate.position - station.seatPoint.position).magnitude;
		Transform shipFrame = Ship.transform;
		Note($"the crewmate is {distance:F2} m from the engineering seat's view point: crewmate {shipFrame.InverseTransformPoint(crewmate.position):F2}, view point {shipFrame.InverseTransformPoint(station.seatPoint.position):F2} in the ship's space; baked graph {(Ship.transform.Find("Ship Model/Baked Ship Graph") ? "found" : "missing")}");
		Check(distance < 1.2f, $"the seated crewmate is {distance:F2} m from its seat");
		Animator animator = crewmate.GetComponentInChildren<Animator>();
		Check(animator && animator.GetInteger(SeatId) == 1, "the seated crewmate isn't sitting");
	}

	/// The time warp isn't built for several players yet (the host would have to jump everyone's world together): in a
	/// multiplayer game it refuses, even asked for directly, and the game clock skips nothing (Majeric, 2026-10-04:
	/// "Does TimeWarp work with multiplayer? have you tested it?")
	/// The voice chat (CrewVoice, UniVoice over FishNet) comes up with the game on its own: the host's voice client has
	/// an id and hears the bots, who joined through the lobby
	private IEnumerator VoiceJoins()
	{
		for (float end = Time.unscaledTime + 5; Time.unscaledTime < end && (CrewVoice.Id < 0 || CrewVoice.Peers < 2);)
		{
			yield return null;
		}
		Note($"voice: live {CrewVoice.Live}, id {CrewVoice.Id}, peers {CrewVoice.Peers}");
		Check(CrewVoice.Live, "the voice chat isn't live in the game");
		Check(CrewVoice.Id >= 0, "the host never joined the voice chat");
		Check(CrewVoice.Peers >= 2, $"the voice chat has {CrewVoice.Peers} peers, not the two bots");
	}

	/// The crew bot says a cat's meow into the voice chat (Majeric, 2026-10-04: "Can you send the cat mew instead of a
	/// tone?"): cut into 60 ms frames, Opus-encoded as a player's microphone is, sent over its connection. The host hears
	/// it: nearly every frame arrives, quickly, decoded its loudness rises and falls as the meow's did, and the host's
	/// player for that crewmate plays. Muted, nothing gets through. What arrived is saved as Temp/voice-received.wav
	/// (and what was said as Temp/voice-sent.wav) to listen to
	private IEnumerator VoiceMeow()
	{
		ClientSession<int> session = CrewVoice.Session;
		Check(session != null && CrewVoice.Id >= 0, "no voice chat on the host");
		AudioClip clip = Resources.Load<AudioClip>("Sounds/Cats/cat_softmew");
		Check(clip, "no meow at Resources/Sounds/Cats/cat_softmew");
		if (_failed)
		{
			yield break;
		}
		clip.LoadAudioData();
		for (float end = Time.unscaledTime + 3; clip.loadState == AudioDataLoadState.Loading && Time.unscaledTime < end;)
		{
			yield return null;
		}
		float[] all = new float[clip.samples * clip.channels];
		clip.GetData(all, 0);
		float[] said = new float[clip.samples];
		for (int i = 0; i < said.Length; i++)
		{
			float sum = 0f;
			for (int c = 0; c < clip.channels; c++)
			{
				sum += all[i * clip.channels + c];
			}
			said[i] = sum / clip.channels;
		}

		// The host's ear: the frames its voice client receives from the bot, decoded as its own player decodes them
		List<float> heard = new List<float>();
		int heardRate = 0;
		List<float> arrivals = new List<float>();
		ConcentusDecodeFilter decoder = new ConcentusDecodeFilter();
		NetworkBot bot = _crew;
		void Hear(int id, AudioFrame frame)
		{
			if (id != bot.Id)
			{
				return;
			}
			arrivals.Add(Time.unscaledTime);
			AudioFrame pcm = decoder.Run(frame);
			if (pcm.samples.Length == 0)
			{
				return;
			}
			heardRate = pcm.frequency;
			heard.AddRange(Utils.Bytes.BytesToFloats(pcm.samples));
		}

		session.Client.OnReceivedPeerAudioFrame += Hear;
		ConcentusEncodeFilter encoder = new ConcentusEncodeFilter();
		// What the host should hear: the same frames decoded here, with no network between (the codec's own changes, a
		// voice codec's softening of sharp clicks, are then the same on both sides and only the trip is tested)
		ConcentusDecodeFilter expectedDecoder = new ConcentusDecodeFilter();
		List<float> expected = new List<float>();
		int step = clip.frequency * 60 / 1000;
		List<float> sentAt = new List<float>();
		bool played = false;
		for (int at = 0; at + step <= said.Length; at += step)
		{
			float[] chunk = new float[step];
			Array.Copy(said, at, chunk, 0, step);
			AudioFrame frame = encoder.Run(new AudioFrame
			{
				timestamp = (long)(Time.unscaledTimeAsDouble * 1000), frequency = clip.frequency, channelCount = 1,
				samples = Utils.Bytes.FloatsToBytes(chunk)
			});
			bot.SendVoice(frame);
			sentAt.Add(Time.unscaledTime);
			AudioFrame local = expectedDecoder.Run(frame);
			if (local.samples.Length > 0)
			{
				expected.AddRange(Utils.Bytes.BytesToFloats(local.samples));
			}
			for (float next = Time.unscaledTime + 0.06f; Time.unscaledTime < next;)
			{
				yield return null;
				if (session.PeerOutputs.TryGetValue(bot.Id, out IAudioOutput output) && output is Adrenak.UniVoice.Outputs.StreamedAudioSourceOutput streamed && streamed &&
				    streamed.Stream.UnityAudioSource.isPlaying)
				{
					played = true;
				}
			}
		}

		yield return Seconds(0.5f);
		int received = arrivals.Count;
		float delay = received > 0 ? arrivals[0] - sentAt[0] : float.NaN;

		// Muted: the server stops passing the bot's voice to the host
		session.Client.UpdateVoiceSettings(s => s.SetMute(bot.Id, true));
		yield return Seconds(0.3f);
		int beforeMuted = arrivals.Count;
		ConcentusEncodeFilter mutedEncoder = new ConcentusEncodeFilter();
		for (int i = 0; i < 10; i++)
		{
			float[] chunk = new float[step];
			Array.Copy(said, (i * step) % Math.Max(1, said.Length - step), chunk, 0, step);
			bot.SendVoice(mutedEncoder.Run(new AudioFrame { frequency = clip.frequency, channelCount = 1, samples = Utils.Bytes.FloatsToBytes(chunk) }));
			yield return Seconds(0.06f);
		}

		yield return Seconds(0.3f);
		int throughMute = arrivals.Count - beforeMuted;
		session.Client.UpdateVoiceSettings(s => s.SetMute(bot.Id, false));
		session.Client.OnReceivedPeerAudioFrame -= Hear;

		// The trip: heard against the same frames decoded here, sample for sample
		double match = Correlation(expected.ToArray(), heard.ToArray(), 0);
		// The codec (for the record, and for Majeric's ears): loudness 20 ms at a time, said against heard
		double codec = Correlation(Envelope(said, clip.frequency), Envelope(heard.ToArray(), heardRate > 0 ? heardRate : 16000), 1);

		WriteWav("Temp/voice-sent.wav", said, clip.frequency);
		if (heard.Count > 0)
		{
			WriteWav("Temp/voice-received.wav", heard.ToArray(), heardRate);
		}
		Note($"meow: {sentAt.Count} frames said, {received} heard, first after {delay * 1000:F0} ms; heard matches the frames decoded here {match:F3}; the codec keeps the meow's loudness {codec:F2}; host's player playing {played}; {throughMute} frames through the mute; saved Temp/voice-received.wav");
		Check(received >= sentAt.Count * 0.9f, $"only {received} of {sentAt.Count} frames arrived");
		Check(delay < 0.3f, $"the first frame took {delay * 1000:F0} ms");
		Check(match > 0.99, $"what arrived isn't what was sent (correlation {match:F3} with the same frames decoded here)");
		Check(played, "the host's player for the bot never played");
		Check(throughMute == 0, $"{throughMute} frames got through the mute");
	}

	private static float[] Envelope(float[] samples, int rate)
	{
		int step = rate * 20 / 1000;
		float[] e = new float[samples.Length / step];
		for (int i = 0; i < e.Length; i++)
		{
			double sum = 0.0;
			for (int j = 0; j < step; j++)
			{
				sum += samples[i * step + j] * samples[i * step + j];
			}
			e[i] = (float)Math.Sqrt(sum / step);
		}

		return e;
	}

	private static double Correlation(float[] a, float[] b, int shift)
	{
		int n = Math.Min(a.Length, b.Length - shift);
		if (n < 3)
		{
			return -1;
		}
		double ma = 0, mb = 0;
		for (int i = 0; i < n; i++)
		{
			ma += a[i];
			mb += b[i + shift];
		}

		ma /= n;
		mb /= n;
		double sab = 0, saa = 0, sbb = 0;
		for (int i = 0; i < n; i++)
		{
			double da = a[i] - ma;
			double db = b[i + shift] - mb;
			sab += da * db;
			saa += da * da;
			sbb += db * db;
		}

		return saa > 0 && sbb > 0 ? sab / Math.Sqrt(saa * sbb) : -1;
	}

	/// A mono 16-bit WAV, to listen to what a test sent or received
	private static void WriteWav(string path, float[] samples, int rate)
	{
		using BinaryWriter w = new BinaryWriter(File.Create(path));
		w.Write(Encoding.ASCII.GetBytes("RIFF"));
		w.Write(36 + samples.Length * 2);
		w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
		w.Write(16);
		w.Write((short)1);
		w.Write((short)1);
		w.Write(rate);
		w.Write(rate * 2);
		w.Write((short)2);
		w.Write((short)16);
		w.Write(Encoding.ASCII.GetBytes("data"));
		w.Write(samples.Length * 2);
		foreach (float s in samples)
		{
			w.Write((short)(Mathf.Clamp(s, -1, 1) * 32767));
		}
	}

	private IEnumerator NoWarp()
	{
		double skipped = GameClock.Skipped;
		TimeWarp.Force(100);
		bool railed = false;
		for (int i = 0; i < 50; i++)
		{
			yield return new WaitForFixedUpdate();
			railed |= TimeWarp.OnRails;
		}

		TimeWarp.Force(0);
		Note($"warp says: {TimeWarp.Blocked}; skipped {GameClock.Skipped - skipped:F2} s");
		Check(TimeWarp.Instance, "no TimeWarp on the ship");
		Check(!railed, "the time warp went on rails in a multiplayer game");
		Check(GameClock.Skipped == skipped, "the game clock skipped time in a multiplayer game");
		Check(TimeWarp.Blocked.Contains("multiplayer"), "the warp doesn't say why it's off: " + TimeWarp.Blocked);
	}

	private IEnumerator CrewFlashlight()
	{
		// Standing in the cabin, light on, looking 30 degrees down; then off; then on again but seated
		IEnumerator Send(CrewPose pose, float seconds)
		{
			for (float end = Time.unscaledTime + seconds; Time.unscaledTime < end;)
			{
				_crew.Pose(pose);
				yield return Seconds(1f / 15);
			}
		}

		CrewPose standing = new CrewPose { Seat = -1, Local = new Vector3(0, 2, 3), Rotation = Quaternion.identity, Grounded = true, Light = true, Pitch = 30 };
		yield return Send(standing, 1.5f);
		GameObject crewmate = GameObject.Find("Crewmate Bot (2)") ?? GameObject.Find("Crewmate Bot");
		Light lamp = crewmate ? crewmate.GetComponentInChildren<Light>(true) : null;
		Check(lamp, "the crewmate has no flashlight");
		if (_failed)
		{
			yield break;
		}
		float down = Vector3.SignedAngle(crewmate.transform.forward, lamp.transform.forward, crewmate.transform.right);
		Note($"light on: {lamp.enabled}, aimed {down:F0} deg down");
		Check(lamp.enabled, "the bot's flashlight is on but its crewmate's is off");
		Check(Mathf.Abs(down - 30) < 3, $"the crewmate's flashlight aims {down:F0} deg down, not 30");
		standing.Light = false;
		yield return Send(standing, 1);
		Check(!lamp.enabled, "the bot's flashlight is off but its crewmate's still shines");
		yield return Send(new CrewPose { Seat = 3, Rotation = Quaternion.identity, Grounded = true, Light = true }, 1);
		Check(!lamp.enabled, "a seated crewmate's flashlight shines");
	}

	/// The crew bot takes the navigation seat a moment before the host's astronaut sits there, its pose not yet heard
	/// (both saw the seat free): the host, deciding in the order the claims arrive, refuses the second, and the host's
	/// astronaut stands up again. Once the bot gets up the host can sit (mp-seat-race, 2026-10-06)
	private IEnumerator SeatRace()
	{
		Ship ship = Ship;
		if (ship.IsPiloted)
		{
			ship.TogglePiloting();
		}
		if (ship.SeatedAt)
		{
			ship.LeaveSeat();
		}
		yield return Seconds(1);
		ShipStation navigation = System.Array.Find(ship.GetComponentsInChildren<ShipStation>(), s => s.kind == ShipStation.Kind.Navigation);
		CrewSeats seats = FindFirstObjectByType<CrewSeats>();
		Check(navigation && seats, "no navigation station or no seat keeper");
		if (_failed)
		{
			yield break;
		}
		int seat = CrewSync.SeatOf(navigation);
		_crew.ClaimSeat(seat);
		yield return Seconds(0.5f);
		ship.SitAt(navigation);
		yield return Seconds(1.5f);
		Note($"the bot claimed seat {seat} first; the host keeper says {seats.HolderOf(seat)} (the bot is {_crew.Id}); the host's astronaut seated at {(ship.SeatedAt ? ship.SeatedAt.Name : "nothing")}");
		Check(seats.HolderOf(seat) == _crew.Id, "the seat isn't the bot's, who claimed it first");
		Check(!ship.SeatedAt, "the host's astronaut stayed in the seat the bot had taken");
		if (_failed)
		{
			yield break;
		}

		_crew.ClaimSeat(-1);
		yield return Seconds(0.5f);
		ship.SitAt(navigation);
		yield return Seconds(1);
		Check(ship.SeatedAt == navigation, "with the bot up, the host's astronaut still couldn't sit");
		ship.LeaveSeat();
		yield return Seconds(0.5f);
	}

	private IEnumerator DoorRace()
	{
		// Both bots press within the same frame: one opens, one shuts
		_pilot.PressDoor(true, true);
		_crew.PressDoor(false, true);
		yield return Seconds(2);
		Ship ship = Ship;
		Check(_pilot.Door.HasValue && _crew.Door.HasValue, "a bot heard no door state");
		if (_failed)
		{
			yield break;
		}
		Note($"host {(ship.HatchOpen ? "open" : "shut")}, bots heard {(_pilot.Door.Value.Open ? "open" : "shut")} and {(_crew.Door.Value.Open ? "open" : "shut")}");
		Check(_pilot.Door.Value.Open == ship.HatchOpen && _crew.Door.Value.Open == ship.HatchOpen, "the door ended differently on different machines");
	}

	/// The crew bot, at the navigation station, sends a plan (one burn a minute ahead on the shared step clock): the
	/// host gets it at the same moment by its own clock, with the burn's kind. Then the host changes it (as its
	/// planner, or its autopilot finishing a burn, would): the bots hear the change. Only the plan's times are checked
	/// against the clock; the bad network's delay may move the burn by what it takes to arrive
	private IEnumerator PlanShared()
	{
		NavPlan.Clear();
		yield return Seconds(0.5f);
		double shared = CrewClock.Step * (double)Time.fixedDeltaTime;
		_crew.SendPlan(new FlightPlanState
		{
			From = _crew.Id, At = new[] { shared + 60 }, DeltaV = new[] { new Vector3(0, 0, 12) },
			Kind = new[] { PlannedBurn.CirculariseAtPeriapsis }, Engaged = true, Until = shared + 4000,
		});
		yield return Until(() => NavPlan.Burns.Count == 1, 5);
		Check(NavPlan.Burns.Count == 1, "the navigator's plan didn't reach the host");
		if (_failed)
		{
			yield break;
		}
		PlannedBurn burn = NavPlan.Burns[0];
		double ahead = burn.At - Time.fixedTimeAsDouble;
		double sharedNow = CrewClock.Step * (double)Time.fixedDeltaTime;
		double expected = shared + 60 - sharedNow;
		Note($"host: burn {ahead:F2} s ahead by its own clock ({expected:F2} s by the shared one), {burn.DeltaV.z:F1} m/s, kind {burn.Kind}, engaged {NavPlan.Engaged}, reaching {NavPlan.Until - Time.fixedTimeAsDouble:F0} s ahead");
		Check(Math.Abs(ahead - expected) < 0.05, $"the burn landed {ahead - expected:F2} s off the shared clock's moment");
		Check(burn.DeltaV.z == 12 && burn.Kind == PlannedBurn.CirculariseAtPeriapsis && NavPlan.Engaged, "the plan arrived changed");

		// Changed on the host: the bots hear it
		_pilot.Plan = null;
		_crew.Plan = null;
		NavPlan.Set(0, burn.At, new Vector3(0, 0, 20));
		yield return Until(() => _pilot.Plan.HasValue && _crew.Plan.HasValue, 5);
		Check(_pilot.Plan.HasValue && _crew.Plan.HasValue, "a bot didn't hear the host's change");
		if (_failed)
		{
			yield break;
		}
		FlightPlanState heard = _pilot.Plan.Value;
		double sharedAt = heard.At != null && heard.At.Length == 1 ? heard.At[0] : double.NaN;
		Note($"pilot bot heard {heard.DeltaV?.Length ?? 0} burn(s), {(heard.DeltaV != null && heard.DeltaV.Length > 0 ? heard.DeltaV[0].z : 0):F1} m/s, at {sharedAt - (shared + 60):+0.000;-0.000} s from the first plan's moment on the shared clock");
		Check(heard.DeltaV != null && heard.DeltaV.Length == 1 && heard.DeltaV[0].z == 20, "the bots heard a different plan");
		Check(Math.Abs(sharedAt - (shared + 60)) < 0.05, "the burn moved on the shared clock");
		NavPlan.Clear();
	}

	// The bot pilot's flight. Flown relative to the planet's centre in a frame that doesn't turn (so origin shifts
	// don't touch it), under the planet's real gravity, as a pilot's ship in orbit falls (a flight without it went
	// straight while the passenger, in orbit, fell several metres a second towards the planet); sent in the frame
	// the follower uses, the planet's turning one
	private IRotatingFrame _frame;
	private CelestialBody _planet;
	private string _body;
	private Vector3 _flightRel, _flightVel;          // from the planet's centre, and relative to the planet (m, m/s)
	private Quaternion _flightRot;                   // in the world's axes
	private readonly List<(double time, Vector3 local)> _truth = new();
	private double _lastFlightTime;
	private Vector3 _lastFlightVelocity;
	// The hull: the box round the ship's solid colliders, in its own space (beyond it, the passenger has left the ship)
	private Bounds _hullBox;
	private int _leftShip;
	// What's watched during a flight
	private float _maxSlip, _maxError, _farthest, _flightTime;
	private int _outside;
	private string _firstOutside = "";
	private readonly List<(float slip, float error)> _perSecond = new();
	// The first steps of a flight, step by step (where the passenger is in the ship's space, how fast against it, their
	// controller's mode and ground): for finding what throws them
	private readonly List<string> _trace = new();
	private Vector3 _traceHull, _tracePlayer;

	/// The bot pilot's ship takes over from this ship's current state (it's been coasting since launch)
	private void StartFlight()
	{
		Ship ship = Ship;
		_planet = Ship.NearestSurface(ship.Rigidbody.position, out _);
		_frame = CrewFrames.Of(_planet);
		_body = _planet.bodyName;
		_flightRel = ship.Rigidbody.position - _planet.Position;
		_flightVel = ship.Velocity - _planet.Velocity;
		_flightRot = ship.Rigidbody.rotation;
		_truth.Clear();
		_lastFlightTime = 0;
		bool first = true;
		foreach (Collider c in ship.GetComponentsInChildren<Collider>(true))
		{
			if (c.isTrigger || !c.enabled)
			{
				continue;
			}
			Bounds b = c.bounds;
			for (int i = 0; i < 8; i++)
			{
				Vector3 corner = new Vector3(i % 2 == 0 ? b.min.x : b.max.x, (i / 2) % 2 == 0 ? b.min.y : b.max.y, i / 4 == 0 ? b.min.z : b.max.z);
				Vector3 local = Quaternion.Inverse(ship.Rigidbody.rotation) * (corner - ship.Rigidbody.position);
				if (first) { _hullBox = new Bounds(local, Vector3.zero); first = false; }
				else
				{
					_hullBox.Encapsulate(local);
				}
			}
		}
	}

	/// One physics step of the bot pilot's flight: a push along the ship's axes (m/s²), a turn (deg/s), and the pull
	/// of everything less the planet's own fall (the planet's frame falls too)
	private void Fly(Vector3 thrust, Vector3 turn)
	{
		float dt = Time.fixedDeltaTime;
		Vector3 world = _planet.Position + _flightRel;
		Vector3 gravity = NBodySimulation.CalculateAcceleration(world) - NBodySimulation.CalculateAcceleration(_planet.Position, _planet);
		_flightVel += (gravity + _flightRot * thrust) * dt;
		_flightRel += _flightVel * dt;
		_flightRot = _flightRot * Quaternion.Euler(turn * dt);
		_truth.Add((Time.timeAsDouble, _frame.ToLocal(_planet.Position + _flightRel)));
		if (_truth.Count > 3000)
		{
			_truth.RemoveAt(0);
		}
	}

	private ShipState FlightState()
	{
		Vector3 world = _planet.Position + _flightRel;
		Vector3 local = _frame.ToLocal(world);
		Vector3 velocity = Quaternion.Inverse(_frame.PhysicsRotation) * (_planet.Velocity + _flightVel - _frame.VelocityAt(world));
		Vector3 acceleration = _lastFlightTime > 0 && Time.timeAsDouble > _lastFlightTime ? (velocity - _lastFlightVelocity) / (float)(Time.timeAsDouble - _lastFlightTime) : Vector3.zero;
		_lastFlightTime = Time.timeAsDouble;
		_lastFlightVelocity = velocity;
		return new ShipState { Body = _body, Local = local, Rotation = Quaternion.Inverse(_frame.PhysicsRotation) * _flightRot, Velocity = velocity, Acceleration = acceleration, Time = Time.timeAsDouble };
	}

	/// Where the bot's ship was at a moment (its recorded flight, in the planet's turning frame)
	private Vector3 TruthAt(double time)
	{
		for (int i = _truth.Count - 1; i > 0; i--)
		{
			if (_truth[i - 1].time <= time)
			{
				return _truth[i - 1].local;
			}
		}
		return _truth.Count > 0 ? _truth[0].local : Vector3.zero;
	}

	/// One step of watching the passenger: in the cabin, how fast against the floor, and how far the ship is from
	/// where the pilot's ship was (a playout delay ago)
	private void Watch()
	{
		Ship ship = Ship;
		PlayerController player = Player;
		ShipCabin cabin = ship.GetComponentInChildren<ShipCabin>();
		Vector3 at = player.Rigidbody.position;
		Vector3 local = Quaternion.Inverse(ship.Rigidbody.rotation) * (at - ship.Rigidbody.position);
		if (cabin && !cabin.Contains(at))
		{
			if (_outside == 0)
			{
				_firstOutside = $"first outside at {_flightTime:F2} s, at {local.ToString("F2")} in the ship's space, {(player.Rigidbody.linearVelocity - ship.VelocityAt(at)).magnitude:F1} m/s against the hull; {cabin.Explain(at)}";
			}
			_outside++;
		}

		_farthest = Mathf.Max(_farthest, local.magnitude);
		if (!_hullBox.Contains(local))
		{
			_leftShip++;
		}
		// Second by second: the worst slip and path error in each
		int second = Mathf.FloorToInt(_flightTime);
		while (_perSecond.Count <= second)
		{
			_perSecond.Add((0, 0));
		}
		float slip = (player.Rigidbody.linearVelocity - ship.VelocityAt(at)).magnitude;
		float err = (_frame.ToLocal(ship.Rigidbody.position) - TruthAt(CrewShip.PlayedAt)).magnitude;
		// The first second is the ship's snap onto the pilot's path (it was coasting on its own): not counted
		if (_flightTime > 1)
		{
			_maxError = Mathf.Max(_maxError, err);
		}
		Vector3 hullVelocity = ship.VelocityAt(at);
		Vector3 g = NBodySimulation.CalculateAcceleration(at);
		if (_trace.Count < 60 && (_flightTime > 0.2f || _trace.Count < 3))
		{
			_trace.Add($"{_flightTime:F2}: {local.ToString("F2")} {slip:F2} m/s {player.debugMode} {player.debugGround}, hull's acceleration {((hullVelocity - _traceHull) / Time.fixedDeltaTime).ToString("F1")}, passenger's {((player.Rigidbody.linearVelocity - _tracePlayer) / Time.fixedDeltaTime).ToString("F1")}, g {g.ToString("F1")}; up {(Quaternion.Inverse(ship.Rigidbody.rotation) * player.transform.up).ToString("F2")}; touching {player.debugContacts}");
		}
		_traceHull = hullVelocity;
		_tracePlayer = player.Rigidbody.linearVelocity;
		_perSecond[second] = (Mathf.Max(_perSecond[second].slip, slip), Mathf.Max(_perSecond[second].error, err));
		_maxSlip = Mathf.Max(_maxSlip, (player.Rigidbody.linearVelocity - ship.VelocityAt(at)).magnitude);
	}

	private IEnumerator Flight(float seconds, Func<float, (Vector3 thrust, Vector3 turn)> plan, Func<float, bool> quiet = null)
	{
		float t = 0f;
		float nextSend = 0f;
		while (t < seconds)
		{
			yield return new WaitForFixedUpdate();
			t += Time.fixedDeltaTime;
			_flightTime = t;
			(Vector3 thrust, Vector3 turn) = plan(t);
			Fly(thrust, turn);
			if (t >= nextSend && (quiet == null || !quiet(t)))
			{
				nextSend = t + 1f / 20;
				_pilot.ShipState(FlightState());
			}

			_crew.Pose(new CrewPose { Seat = 3, Rotation = Quaternion.identity, Grounded = true });
			Watch();
		}
	}

	private IEnumerator Follow()
	{
		Ship ship = Ship;
		PlayerController player = Player;
		// Stand up from the telescope station, into the cabin
		if (ship.SeatedAt)
		{
			ship.LeaveSeat();
		}
		yield return Seconds(1);
		Check(player.gameObject.activeInHierarchy, "the astronaut didn't stand up");
		if (_failed)
		{
			yield break;
		}
		StartFlight();
		_maxSlip = _maxError = _farthest = 0;
		_outside = _leftShip = 0;
		_firstOutside = "";
		_trace.Clear();
		_perSecond.Clear();
		// Coasting, then a hard push forward, a fast yaw, a pitch with a sideways push, then braking
		yield return Flight(13, t =>
			t < 1 ? (Vector3.zero, Vector3.zero)
			: t < 4 ? (Vector3.forward * 15, Vector3.zero)
			: t < 7 ? (Vector3.zero, Vector3.up * 60)
			: t < 10 ? (Vector3.right * 10, Vector3.right * 45)
			: (Vector3.back * 15, Vector3.zero));
		Note($"passenger outside the hull {_leftShip} steps, outside the cabin's air {_outside}, fastest against the floor {_maxSlip:F2} m/s, ship off the pilot's path up to {_maxError:F2} m, farthest {_farthest:F1} m from the ship's centre");
		if (_outside > 0)
		{
			Note(_firstOutside);
		}
		if (_outside > 0 || _maxSlip > 1)
		{
			Note("first steps: " + string.Join(" | ", _trace));
		}
		Note("by second (slip m/s, path error m): " + string.Join("  ", _perSecond.Select((v, i) => $"{i}: {v.slip:F1}, {v.error:F1}")));
		Check(_outside == 0 && _leftShip == 0, $"the passenger left the cabin ({_outside} steps outside its air, {_leftShip} outside the hull)");
		Check(_maxSlip < 3, $"the passenger slid {_maxSlip:F1} m/s against the hull");
		Check(_maxError < 5, $"the ship strayed {_maxError:F1} m from the pilot's path");
		Check(ship.IsFollowing, "the ship isn't following the pilot");
	}

	private IEnumerator Stall()
	{
		_maxSlip = _maxError = _farthest = 0;
		_outside = _leftShip = 0;
		_firstOutside = "";
		_trace.Clear();
		// The passenger brought to rest in the cabin first: coasting, nothing should move them
		PlayerController player = Player;
		player.SetVelocity(Ship.VelocityAt(player.Rigidbody.position));
		// Coasting at the speed the last test left it, quiet from 2 s to 5 s, then on
		yield return Flight(8, _ => (Vector3.zero, Vector3.zero), t => t > 2 && t < 5);
		Note($"passenger outside the hull {_leftShip} steps, outside the cabin's air {_outside}, fastest against the floor {_maxSlip:F2} m/s, ship off the pilot's path up to {_maxError:F2} m, farthest {_farthest:F1} m from the ship's centre");
		if (_outside > 0)
		{
			Note(_firstOutside);
		}
		if (_outside > 0 || _maxSlip > 1)
		{
			Note("first steps: " + string.Join(" | ", _trace));
		}
		Check(_outside == 0 && _leftShip == 0, $"the passenger left the cabin ({_outside} steps outside its air, {_leftShip} outside the hull)");
		Check(_maxSlip < 1, $"the passenger, still in a coasting ship, moved at {_maxSlip:F1} m/s against the hull");
		Check(_maxError < 5, $"the ship strayed {_maxError:F1} m from the pilot's path");
	}

	private IEnumerator LeaveRoom()
	{
		string name = _crew.Me().Name;
		_crew.Leave();
		_crew = null;
		yield return Until(() => Host.Players.Count == 2, 5);
		Check(Host.Players.Count == 2, $"the room still has {Host.Players.Count} players");
		Check(Host.Board.Any(l => l.Name == "" && l.Text == name + " left"), "the board doesn't say the bot left");
		yield return Seconds(4);
		Check(!GameObject.Find("Crewmate " + name), "the bot's crewmate is still in the cabin");
	}
}
#endif
