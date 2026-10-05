using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// The game's sound: one object kept across scene loads, installed by whichever scene comes first (the menus or the
/// game). It holds the music (MusicDirector, on the same object), plays the world's one-shot sounds from a pool, and
/// plays the interface's clicks. Nothing in any scene: sounds are loaded from Resources by path (see Clip).
///
/// Sound in the world follows the rules of the world (Surroundings.Hear): nothing crosses vacuum. In vacuum you hear
/// only what reaches you through something solid you share with the source, the ship's hull or your own suit; in air,
/// everything, a little muffled by the helmet; through a shut hatch, very muffled. Every world sound is re-heard while
/// it plays, so a hatch opening onto vacuum silences the world outside as it happens. Music and the interface aren't
/// in the world and are never muffled.
///
/// Volumes are per channel (SoundChannel) from Settings, applied live, with the master volume on AudioListener.volume.
/// There's no AudioMixer: every source's volume is set here from its channel each frame, which needs no asset.
[DefaultExecutionOrder(-100)]
public class GameAudio : MonoBehaviour
{
	/// What the listener hears with: where the ear is (a physics position, like Surroundings' queries), where the
	/// AudioListener is drawn (for distances to rendered sources), and the solids it's touching: the suit always, and
	/// the ship while piloting or standing in its cabin
	public struct Ear
	{
		public bool valid;
		public Vector3 point;
		public Vector3 rendered;
		public Rigidbody suit;
		public Rigidbody vehicle;
	}

	public static GameAudio Instance { get; private set; }

	/// The suit's helmet is on: everything heard through air is a little muffled. Always, for now (it never comes off)
	public static bool Helmet = true;

	/// How fast (per second) a sound's loudness follows a change in how it's heard: a hatch opening swells rather than clicks
	public const float GainRate = 4;
	public const float OpenCutoff = 22000;
	/// A sound is full at a tenth of its range and falls off as 1/distance beyond (Unity's logarithmic rolloff), to a
	/// tenth at its range, where it's cut off (smoothly, at GainRate)
	public const float RolloffStart = 10;

	private const int MaxVoices = 32;
	/// One-shots shorter than this aren't started out of earshot (they'd end before anyone could come near)
	private const float ShortSound = 5;
	private const float CutoffFloor = 10;

	private static readonly Dictionary<string, AudioClip> Clips = new();
	private static readonly HashSet<string> Missing = new();

	private class Voice
	{
		public AudioSource source;
		public AudioLowPassFilter filter;
		public bool busy;
		public SoundChannel channel;
		public float volume;
		public float maxDistance;
		public float gain;
		public Rigidbody solid;
		public Transform follow;
		public Rigidbody followBody;
		public Vector3 point;
		public float started;
	}

	private readonly List<Voice> _voices = new();
	private AudioSource _ui;
	private AudioSource _flat;
	private MusicDirector _music;

	private Ear _ear;
	private AudioListener _listener;
	private int _listenerLookFrame = -1000;
	// The game world: the vacuum rules apply only where there's a solar system to be in (not in the menus or workshops)
	private bool _world;
	private Ship _ship;
	private PlayerController _player;
	private int _worldLookFrame = -1000;

	public static Ear Listener => Instance ? Instance._ear : default;
	public static MusicDirector Music => Instance ? Instance._music : null;
	/// The game's ship and astronaut, if this scene has them (for the music's choice of mood)
	public static Ship WorldShip => Instance ? Instance._ship : null;
	public static PlayerController WorldPlayer => Instance ? Instance._player : null;
	public static bool InWorld => Instance && Instance._world;

	// =================================================================== install
	/// The clip caches are static; with the editor's domain reload off they'd outlive a play session, and a sound added
	/// since would stay "missing"
	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void ResetStatics()
	{
		Clips.Clear();
		Missing.Clear();
	}

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	private static void Install()
	{
		// Also called by the frontend each time the game scene loads; one is kept for the whole run
		if (Instance)
		{
			return;
		}
		GameObject go = new GameObject("Game Audio");
		DontDestroyOnLoad(go);
		go.AddComponent<GameAudio>();
	}

	private void Awake()
	{
		Instance = this;
		GameSettings.ApplySavedVolume();
		SceneManager.sceneLoaded += OnSceneLoaded;

		_ui = AddFlatSource("Interface", true);
		_flat = AddFlatSource("Flat", false);
		_music = gameObject.AddComponent<MusicDirector>();
		FindWorld();
	}

	private void OnDestroy()
	{
		SceneManager.sceneLoaded -= OnSceneLoaded;
		if (Instance == this)
		{
			Instance = null;
			AudioListener.pause = false;
		}
	}

	private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
	{
		// The old scene's sounds were at its places; its objects are gone
		foreach (Voice voice in _voices)
		{
			Release(voice);
		}
		_listener = null;
		_listenerLookFrame = -1000;
		FindWorld();
	}

	private void FindWorld()
	{
		_worldLookFrame = Time.frameCount;
		_world = FindFirstObjectByType<NBodySimulation>();
		_ship = _world ? FindFirstObjectByType<Ship>() : null;
		_player = _world ? FindFirstObjectByType<PlayerController>(FindObjectsInactive.Include) : null;
	}

	private AudioSource AddFlatSource(string name, bool ignorePause)
	{
		GameObject go = new GameObject(name);
		go.transform.SetParent(transform, false);
		AudioSource source = go.AddComponent<AudioSource>();
		source.playOnAwake = false;
		source.spatialBlend = 0;
		// The interface keeps working under the pause menu, where the world's sounds are paused
		source.ignoreListenerPause = ignorePause;
		return source;
	}

	// =================================================================== frame
	private void Update()
	{
		// The world's pieces can arrive a little after the scene (the frontend builds the planets over several frames)
		if ((!_world || !_ship || !_player) && Time.frameCount - _worldLookFrame > 60)
		{
			FindWorld();
		}

		bool paused = WorldPaused();
		if (AudioListener.pause != paused)
		{
			AudioListener.pause = paused;
		}

		UpdateEar();
		UpdateVoices();
	}

	/// The world's sounds stop under the pause menu and behind the loading screen (the world is still being built, or
	/// is running for a moment to settle); the music and the interface carry on
	private static bool WorldPaused()
	{
		Frontend frontend = Frontend.Instance;
		if (frontend)
		{
			return frontend.CurrentPage == Frontend.Page.Paused || frontend.CurrentPage == Frontend.Page.Loading;
		}

		return Time.timeScale == 0;
	}

	private void UpdateEar()
	{
		AudioListener listener = FindListener();
		_ear.valid = listener;
		_ear.suit = null;
		_ear.vehicle = null;
		if (!listener)
		{
			return;
		}

		_ear.rendered = listener.transform.position;
		_ear.point = _ear.rendered;
		if (!_world)
		{
			return;
		}

		if (_player)
		{
			_ear.suit = _player.Rigidbody;
		}
		if (_ship && _ship.IsPiloted)
		{
			// In the pilot's seat: the ear is in the cabin, carried from the drawn ship to its physics pose (the drawn
			// ship trails it by up to a step, more than the cabin's length at orbital speeds)
			_ear.vehicle = _ship.Rigidbody;
			_ear.point = PhysicsPoint(_ship.camViewPoint ? _ship.camViewPoint : listener.transform, _ship.Rigidbody);
		}
		else if (_player && _player.gameObject.activeInHierarchy && _player.Rigidbody)
		{
			_ear.point = _player.Rigidbody.position;
			// Standing (or floating) in the cabin, the hull carries the ship's own sounds
			ShipCabin cabin = ShipCabin.Instance;
			if (_ship && cabin && cabin.Contains(_ear.point))
			{
				_ear.vehicle = _ship.Rigidbody;
			}
		}
	}

	private AudioListener FindListener()
	{
		if (_listener && _listener.isActiveAndEnabled)
		{
			return _listener;
		}
		if (Time.frameCount - _listenerLookFrame < 30)
		{
			return null;
		}
		_listenerLookFrame = Time.frameCount;
		_listener = null;
		foreach (AudioListener listener in FindObjectsByType<AudioListener>(FindObjectsSortMode.None))
		{
			if (listener.isActiveAndEnabled)
			{
				_listener = listener;
				break;
			}
		}

		return _listener;
	}

	// =================================================================== hearing
	/// How a sound made at a physics position is heard now, by the rules of Surroundings.Hear. solid: what the sound
	/// travels through besides the medium (the ship's rigidbody for its engines, the astronaut's for the suit's own
	/// sounds); it carries the sound through vacuum when the listener is touching the same solid. Outside the game
	/// world (menus, workshops) everything is heard openly.
	public static Surroundings.Hearing Hear(Vector3 point, Rigidbody solid = null)
	{
		Surroundings.Hearing open = new Surroundings.Hearing { gain = 1, cutoff = OpenCutoff };
		if (!Instance || !Instance._world || !Instance._ear.valid)
		{
			return open;
		}

		Ear ear = Instance._ear;
		Rigidbody shared = solid && (solid == ear.suit || solid == ear.vehicle) ? solid : null;
		return Surroundings.Hear(point, ear.point, Helmet, solid, shared);
	}

	/// Hear, for a sound drawn at rendered and simulated at point: nothing past maxDistance (the source's own rolloff
	/// has faded it out by then), which also spares the question for the many sounds far away
	public static Surroundings.Hearing Hear(Vector3 rendered, Vector3 point, Rigidbody solid, float maxDistance)
	{
		Ear ear = Listener;
		if (ear.valid && (rendered - ear.rendered).sqrMagnitude > maxDistance * maxDistance)
		{
			return new Surroundings.Hearing { gain = 0, cutoff = OpenCutoff };
		}

		return Hear(point, solid);
	}

	/// Where a transform's point is in physics space. A moving rigidbody is drawn where it was up to a physics step
	/// ago; the rules of hearing (is it in the cabin?) need where it is now
	public static Vector3 PhysicsPoint(Transform t, Rigidbody body)
	{
		if (!body)
		{
			return t ? t.position : Vector3.zero;
		}
		Transform root = body.transform;
		Vector3 local = Quaternion.Inverse(root.rotation) * ((t ? t.position : root.position) - root.position);
		return body.position + body.rotation * local;
	}

	public static Vector3 PhysicsPoint(Transform t)
	{
		return t ? PhysicsPoint(t, t.GetComponentInParent<Rigidbody>()) : Vector3.zero;
	}

	/// The level of a channel from Settings (the finer groups follow their parent's slider)
	public static float Level(SoundChannel channel)
	{
		return GameSettings.ChannelVolume(Group(channel));
	}

	public static SoundChannel Group(SoundChannel channel)
	{
		return channel == SoundChannel.Ship || channel == SoundChannel.Suit || channel == SoundChannel.Animals ? SoundChannel.Effects : channel;
	}

	// =================================================================== clips
	/// A sound from Resources by path ("Sounds/Cats/cat_softmew"), loaded once. A missing one is null, with one warning,
	/// and everything that plays sounds takes null as silence: sounds can be chosen later than the code that plays them.
	/// warn: false for a sound known not to be chosen yet (a hook waiting for a clip), so it doesn't warn every run
	public static AudioClip Clip(string path, bool warn = true)
	{
		if (string.IsNullOrEmpty(path) || Missing.Contains(path))
		{
			return null;
		}
		if (Clips.TryGetValue(path, out AudioClip clip) && clip)
		{
			return clip;
		}

		clip = Resources.Load<AudioClip>(path);
		if (!clip)
		{
			Missing.Add(path);
			if (warn)
			{
				Debug.LogWarning($"GameAudio: no sound at Resources/{path}; it stays silent until one is added");
			}
			GameConsole.Log("Sound", $"missing: Resources/{path}");
			return null;
		}

		Clips[path] = clip;
		return clip;
	}

	// =================================================================== playing
	/// A sound in the world, once: at a physics position (or following a transform, and its rigidbody's physics pose),
	/// heard by the rules of the medium while it plays. solid: see Hear. maxDistance: its range (see RolloffStart)
	public static void Play(AudioClip clip, Vector3 position, SoundChannel channel = SoundChannel.Effects, float volume = 1,
		Rigidbody solid = null, Transform follow = null, float maxDistance = 100, float pitch = 1)
	{
		if (!clip || !Instance)
		{
			return;
		}
		Instance.StartVoice(clip, position, channel, volume, solid, follow, maxDistance, pitch);
	}

	/// A sound following a transform (its physics pose is found from its rigidbody)
	public static void PlayAt(AudioClip clip, Transform follow, SoundChannel channel = SoundChannel.Effects, float volume = 1,
		Rigidbody solid = null, float maxDistance = 100, float pitch = 1)
	{
		if (!clip || !follow)
		{
			return;
		}
		Play(clip, PhysicsPoint(follow), channel, volume, solid, follow, maxDistance, pitch);
	}

	/// An interface sound: flat (not in the world), on the Ui channel, heard under the pause menu too
	public static void PlayUI(AudioClip clip, float volume = 1)
	{
		if (!clip || !Instance || !Instance._ui)
		{
			return;
		}
		if (GameConsole.Listening)
		{
			GameConsole.Log("Sound", $"{clip.name}  (interface, volume {volume:F2})");
		}
		Instance._ui.PlayOneShot(clip, volume * Level(SoundChannel.Ui));
	}

	/// A flat sound that isn't in the world but belongs to the game (the ship computer's voice, the radio): not
	/// muffled by anything, paused with the game. Its channel's level is taken when it starts
	public static void Play2D(AudioClip clip, SoundChannel channel = SoundChannel.Voice, float volume = 1)
	{
		if (!clip || !Instance || !Instance._flat)
		{
			return;
		}
		if (GameConsole.Listening)
		{
			GameConsole.Log("Sound", $"{clip.name}  ({channel}, flat, volume {volume:F2})");
		}
		Instance._flat.PlayOneShot(clip, volume * Level(channel));
	}

	private void StartVoice(AudioClip clip, Vector3 position, SoundChannel channel, float volume, Rigidbody solid,
		Transform follow, float maxDistance, float pitch)
	{
		maxDistance = Mathf.Max(0.5f, maxDistance);
		Vector3 rendered = follow ? follow.position : position;
		float away = _ear.valid ? (rendered - _ear.rendered).magnitude : -1;
		if (_ear.valid && clip.length < ShortSound && away > maxDistance)
		{
			if (GameConsole.Listening)
			{
				GameConsole.Log("Sound", $"{clip.name}  ({channel}, {away:F0} m away, past its {maxDistance:F0} m: not played)");
			}
			return;
		}

		if (GameConsole.Listening)
		{
			GameConsole.Log("Sound", $"{clip.name}  ({channel}{(follow ? ", at " + follow.name : "")}{(away >= 0 ? $", {away:F1} m away" : "")}, volume {volume:F2})");
		}

		Voice voice = FreeVoice();
		voice.busy = true;
		voice.channel = channel;
		voice.volume = volume;
		voice.maxDistance = maxDistance;
		voice.solid = solid;
		voice.follow = follow;
		voice.followBody = follow ? follow.GetComponentInParent<Rigidbody>() : null;
		voice.point = follow ? PhysicsPoint(follow, voice.followBody) : position;
		voice.started = Time.unscaledTime;

		AudioSource source = voice.source;
		source.transform.position = rendered;
		source.clip = clip;
		source.pitch = pitch;
		source.loop = false;
		source.maxDistance = maxDistance;
		source.minDistance = maxDistance / RolloffStart;

		// Heard from the start as it will be, not faded up to it
		Surroundings.Hearing hearing = Hear(rendered, voice.point, solid, maxDistance);
		voice.gain = hearing.gain;
		voice.filter.cutoffFrequency = Mathf.Clamp(hearing.cutoff, CutoffFloor, OpenCutoff);
		source.volume = volume * Level(channel) * voice.gain;
		source.Play();
	}

	/// A free voice, a new one while there are fewer than MaxVoices, or else the oldest (cut short)
	private Voice FreeVoice()
	{
		Voice oldest = null;
		foreach (Voice voice in _voices)
		{
			if (!voice.busy)
			{
				return voice;
			}
			if (oldest == null || voice.started < oldest.started)
			{
				oldest = voice;
			}
		}

		if (_voices.Count < MaxVoices || oldest == null)
		{
			GameObject go = new GameObject("Voice " + _voices.Count);
			go.transform.SetParent(transform, false);
			AudioSource source = go.AddComponent<AudioSource>();
			source.playOnAwake = false;
			source.spatialBlend = 1;
			source.rolloffMode = AudioRolloffMode.Logarithmic;
			// The ship moves at hundreds of metres a second past everything; a Doppler shift would make a siren of it
			source.dopplerLevel = 0;
			AudioLowPassFilter filter = go.AddComponent<AudioLowPassFilter>();
			filter.cutoffFrequency = OpenCutoff;
			Voice fresh = new Voice { source = source, filter = filter };
			_voices.Add(fresh);
			return fresh;
		}

		oldest.source.Stop();
		return oldest;
	}

	private void UpdateVoices()
	{
		float dt = Time.unscaledDeltaTime;
		bool paused = AudioListener.pause;
		foreach (Voice voice in _voices)
		{
			if (!voice.busy)
			{
				continue;
			}
			// A paused source may not count as playing; only reclaim voices while the world runs
			if (!voice.source.isPlaying)
			{
				if (!paused)
				{
					Release(voice);
				}
				continue;
			}

			if (voice.follow)
			{
				voice.source.transform.position = voice.follow.position;
				voice.point = PhysicsPoint(voice.follow, voice.followBody);
			}

			Surroundings.Hearing hearing = Hear(voice.source.transform.position, voice.point, voice.solid, voice.maxDistance);
			voice.gain = Mathf.MoveTowards(voice.gain, hearing.gain, dt * GainRate);
			voice.filter.cutoffFrequency = Mathf.Clamp(hearing.cutoff, CutoffFloor, OpenCutoff);
			voice.source.volume = voice.volume * Level(voice.channel) * voice.gain;
		}
	}

	private static void Release(Voice voice)
	{
		if (voice.source)
		{
			voice.source.Stop();
		}
		voice.busy = false;
		voice.follow = null;
		voice.followBody = null;
		voice.solid = null;
		if (voice.source)
		{
			voice.source.clip = null;
		}
	}
}
