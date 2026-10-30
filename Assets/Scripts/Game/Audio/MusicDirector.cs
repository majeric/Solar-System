using System.Collections.Generic;
using UnityEngine;

/// The music: a playlist for each mood, chosen from what the player is doing, with two decks crossfading between
/// tracks. Added to GameAudio's object.
///
/// - Menu (the splash and home screens): the title theme first, then the exploration theme, one after the other.
/// - Exploring (on foot on a body or the habitat): the exploration theme, Airy, Sector, Magic Space.
/// - Ship (in the cabin, or flying near a body): Safe Space.
/// - Travelling (the cruise drive on, or deep space): Claimed by the Void, Airy.
/// Under the pause menu the music carries on, quieter. Behind the loading screen, whatever is playing carries on.
///
/// Outside the menu a track is followed by a silence of 20 to 60 seconds, so the music comes and goes rather than
/// playing wall to wall. Within a playlist the order is random without playing the same track twice running, and a
/// change of mood keeps the track playing if the new mood's playlist has it too. Moods settle for a few seconds
/// before the music follows them, so stepping in and out of the hatch doesn't swap the music back and forth.
///
/// Music isn't in the world: vacuum doesn't touch it. Everything runs on unscaled time, so it works while paused.
public class MusicDirector : MonoBehaviour
{
	public enum Mood { Silent, Menu, Exploring, Ship, Travelling }

	// Paths under Resources (see the README for where the files go)
	private const string Folder = "Music/";
	private const string Title = Folder + "DarkSciFi/title";
	private const string Airy = Folder + "DarkSciFi/airy";
	private const string Sector = Folder + "DarkSciFi/sector";
	private const string Exploration = Folder + "exploration_theme";
	private const string MagicSpace = Folder + "magic_space";
	private const string SafeSpace = Folder + "safe_space";
	private const string Void = Folder + "claimed_by_the_void_loop";

	private static readonly Dictionary<Mood, string[]> Playlists = new()
	{
		{ Mood.Menu, new[] { Title, Exploration } },
		{ Mood.Exploring, new[] { Exploration, Airy, Sector, MagicSpace } },
		{ Mood.Ship, new[] { SafeSpace } },
		{ Mood.Travelling, new[] { Void, Airy } },
	};

	/// The short pieces that loop cleanly play through twice (a minute each is over before it's settled in)
	private static readonly Dictionary<string, int> Plays = new()
	{
		{ Airy, 2 },
		{ Sector, 2 },
	};

	/// The level the music is written at, under the effects
	private const float TrackVolume = 0.8f;
	private const float FadeSeconds = 3;
	/// Under the pause menu
	private const float PauseDuck = 0.35f;
	private const float DuckSeconds = 0.6f;
	/// How long a new mood must hold before the music follows it (the menus are followed at once)
	private const float SettleSeconds = 5;
	private const float MenuGap = 2;
	private const float MinGap = 20, MaxGap = 60;
	/// After a change of mood during a silence, the new mood's music starts within this
	private const float MoodGap = 6;
	/// Deep space: this many times the ship's cruise ramp from the nearest surface (left again at the lower one)
	private const float DeepSpaceEnter = 3, DeepSpaceLeave = 2;

	private readonly AudioSource[] _decks = new AudioSource[2];
	private readonly float[] _levels = new float[2];
	private readonly float[] _targets = new float[2];
	private int _current;
	private string _currentPath;
	private string _lastPath;
	private int _plays;
	private float _elapsed;
	private float _nextStart = float.PositiveInfinity;

	private Mood _mood = Mood.Silent;
	private Mood _candidate = Mood.Silent;
	private float _candidateSince;
	private float _duck = 1;
	private bool _deepSpace;

	/// The mood the music is following now
	public Mood Current => _mood;

	/// The track playing (its Resources path), or null in a silence
	public string Playing => _currentPath;

	private void Awake()
	{
		Decks();
	}

	/// The two decks, made the first time. Found again when a script recompile in play mode has emptied the array (it
	/// isn't serialised, and Awake doesn't run again): every frame threw a NullReferenceException after one, thousands
	/// a session (to-do bug-music-director-null-deck)
	private void Decks()
	{
		for (int i = 0; i < _decks.Length; i++)
		{
			if (_decks[i])
			{
				continue;
			}
			Transform existing = transform.Find("Music " + (i + 1));
			if (existing && existing.TryGetComponent(out AudioSource found))
			{
				_decks[i] = found;
				continue;
			}

			GameObject go = new GameObject("Music " + (i + 1));
			go.transform.SetParent(transform, false);
			AudioSource deck = go.AddComponent<AudioSource>();
			deck.playOnAwake = false;
			deck.spatialBlend = 0;
			deck.ignoreListenerPause = true;
			deck.priority = 0;   // never dropped for the world's sounds
			deck.volume = 0;
			_decks[i] = deck;
		}
	}

	private void Update()
	{
		if (!_decks[0] || !_decks[1])
		{
			Decks();
		}
		float now = Time.unscaledTime;
		float dt = Time.unscaledDeltaTime;

		// ---- the mood
		Mood wanted = WantedMood(out bool immediate, out bool paused);
		if (wanted != _candidate)
		{
			_candidate = wanted;
			_candidateSince = now;
		}

		if (_candidate != _mood && (immediate || now - _candidateSince >= SettleSeconds))
		{
			ChangeMood(_candidate, now);
		}

		// ---- the track playing: its plays, and its end
		AudioSource deck = _decks[_current];
		if (_currentPath != null)
		{
			if (deck.isPlaying)
			{
				_elapsed += dt;
				// On its last time through it's allowed to end
				if (deck.loop && deck.clip && _elapsed > deck.clip.length * (_plays - 1))
				{
					deck.loop = false;
				}
			}
			else
			{
				_currentPath = null;
				_levels[_current] = 0;
				_targets[_current] = 0;
				_nextStart = now + (_mood == Mood.Menu ? MenuGap : Random.Range(MinGap, MaxGap));
			}
		}

		if (_currentPath == null && _mood != Mood.Silent && now >= _nextStart)
		{
			StartTrack(Pick(_mood), now);
		}

		// ---- fades and levels
		_duck = Mathf.MoveTowards(_duck, paused ? PauseDuck : 1, dt * (1 - PauseDuck) / DuckSeconds);
		float level = TrackVolume * _duck * GameSettings.ChannelVolume(SoundChannel.Music);
		for (int i = 0; i < _decks.Length; i++)
		{
			_levels[i] = Mathf.MoveTowards(_levels[i], _targets[i], dt / FadeSeconds);
			_decks[i].volume = _levels[i] * level;
			if (_levels[i] <= 0 && _targets[i] <= 0 && _decks[i].isPlaying)
			{
				_decks[i].Stop();
			}
		}
	}

	// =================================================================== moods
	/// The mood from the frontend's page and the player's doings. immediate: follow it now (the menus); paused: duck
	private Mood WantedMood(out bool immediate, out bool paused)
	{
		immediate = false;
		paused = false;
		Frontend frontend = Frontend.Instance;
		if (frontend)
		{
			switch (frontend.CurrentPage)
			{
				case Frontend.Page.Splash:
				case Frontend.Page.Home:
					immediate = true;
					return Mood.Menu;
				case Frontend.Page.Loading:
					// Whatever is playing carries the player through the loading screen
					return _mood;
				case Frontend.Page.Paused:
					paused = true;
					return _mood;
			}
		}

		return WorldMood();
	}

	private Mood WorldMood()
	{
		if (!GameAudio.InWorld)
		{
			return Mood.Silent;
		}
		Ship ship = GameAudio.WorldShip;
		PlayerController player = GameWorld.Current?.Player;
		if (!ship && !player)
		{
			return Mood.Silent;
		}

		if (ship && ship.IsPiloted)
		{
			return ship.CruiseEngaged || InDeepSpace(ship) ? Mood.Travelling : Mood.Ship;
		}

		_deepSpace = false;
		// On foot in the cabin
		if (GameAudio.Listener.vehicle)
		{
			return Mood.Ship;
		}
		return Mood.Exploring;
	}

	private bool InDeepSpace(Ship ship)
	{
		Rigidbody body = ship.Rigidbody;
		if (!body)
		{
			return false;
		}
		Ship.NearestSurface(body.position, out float distance);
		float ramp = Mathf.Max(1, ship.cruiseRampDistance);
		_deepSpace = distance > ramp * (_deepSpace ? DeepSpaceLeave : DeepSpaceEnter);
		return _deepSpace;
	}

	private void ChangeMood(Mood mood, float now)
	{
		_mood = mood;
		if (mood == Mood.Silent)
		{
			FadeOut();
			_nextStart = float.PositiveInfinity;
			return;
		}

		// The track playing suits the new mood too: let it play on
		if (_currentPath != null && System.Array.IndexOf(Playlists[mood], _currentPath) >= 0)
		{
			return;
		}

		if (_currentPath != null)
		{
			FadeOut();
			StartTrack(Pick(mood), now);
		}
		else
		{
			_nextStart = Mathf.Min(_nextStart, now + (mood == Mood.Menu ? 0.5f : MoodGap));
		}
	}

	// =================================================================== tracks
	/// A random track of the mood's playlist that has a clip, not the one just played (unless it's the only one). The
	/// menu begins with the title theme
	private string Pick(Mood mood)
	{
		if (!Playlists.TryGetValue(mood, out string[] list))
		{
			return null;
		}
		if (mood == Mood.Menu && _lastPath == null && GameAudio.Clip(Title))
		{
			return Title;
		}

		List<string> choices = new List<string>();
		foreach (string path in list)
		{
			if (GameAudio.Clip(path) && (path != _lastPath || list.Length == 1))
			{
				choices.Add(path);
			}
		}

		if (choices.Count == 0 && _lastPath != null && System.Array.IndexOf(list, _lastPath) >= 0 && GameAudio.Clip(_lastPath))
		{
			choices.Add(_lastPath);
		}

		return choices.Count > 0 ? choices[Random.Range(0, choices.Count)] : null;
	}

	/// The next track on the other deck, fading in over whatever is fading out
	private void StartTrack(string path, float now)
	{
		AudioClip clip = GameAudio.Clip(path);
		if (!clip)
		{
			// Nothing to play (the files aren't in Resources yet): look again in a while
			_nextStart = now + 30;
			return;
		}

		_current = 1 - _current;
		AudioSource deck = _decks[_current];
		deck.Stop();
		deck.clip = clip;
		_plays = Plays.TryGetValue(path, out int plays) ? Mathf.Max(1, plays) : 1;
		deck.loop = _plays > 1;
		deck.volume = 0;
		deck.Play();
		_levels[_current] = 0;
		_targets[_current] = 1;
		_currentPath = path;
		GameConsole.Log("Music", $"{clip.name}  ({path})");
		_lastPath = path;
		_elapsed = 0;
		_nextStart = float.PositiveInfinity;
	}

	private void FadeOut()
	{
		_targets[_current] = 0;
		_currentPath = null;
	}
}
