using UnityEngine;

/// A looping sound on an object (an engine, a machine's hum, a purring cat), heard by the rules of the world: every
/// few frames it asks GameAudio how it's heard from where it is (Surroundings.Hear), and its loudness and muffling
/// follow smoothly. In vacuum it's silent unless the listener touches the same solid (see solid).
/// Put it on an object in the editor, or add it from code with Create. Without a clip it's silent.
public class AudioEmitter : MonoBehaviour
{
	public AudioClip clip;
	public SoundChannel channel = SoundChannel.Effects;
	[Range(0, 1)] public float volume = 1;
	[Range(0.1f, 3)] public float pitch = 1;
	[Tooltip("Its range in metres: full within a tenth of this, falling off as 1/distance beyond, silent past it")]
	public float maxDistance = 50;
	[Tooltip("What the sound travels through besides the air: the ship's rigidbody for its engines. In vacuum it's " +
	         "heard only by a listener touching the same solid (the pilot, or the astronaut in the cabin)")]
	public Rigidbody solid;
	public bool playOnEnable = true;
	[Tooltip("Start somewhere in the loop, so several of the same sound aren't in step")]
	public bool randomStart = true;
	[Tooltip("Frames between asking again how it's heard (the medium, the hatch, the distance)")]
	[Range(1, 30)] public int evaluateEvery = 4;

	private AudioSource _source;
	private AudioLowPassFilter _filter;
	private Rigidbody _body;
	private bool _started;
	private bool _playing;
	private float _gain;
	private float _targetGain;
	private float _cutoff = GameAudio.OpenCutoff;
	private int _offset;

	public AudioSource Source => _source;
	public bool IsPlaying => _playing;

	/// Adds a looping emitter to host, playing once it starts (the next frame)
	public static AudioEmitter Create(GameObject host, AudioClip clip, SoundChannel channel = SoundChannel.Effects,
		float volume = 1, float maxDistance = 50, Rigidbody solid = null)
	{
		AudioEmitter emitter = host.AddComponent<AudioEmitter>();
		emitter.clip = clip;
		emitter.channel = channel;
		emitter.volume = volume;
		emitter.maxDistance = maxDistance;
		emitter.solid = solid;
		return emitter;
	}

	private void Awake()
	{
		// On a child of its own, so an object can carry several, each with its own filter
		GameObject go = new GameObject("Sound");
		go.transform.SetParent(transform, false);
		_source = go.AddComponent<AudioSource>();
		_source.playOnAwake = false;
		_source.loop = true;
		_source.spatialBlend = 1;
		_source.rolloffMode = AudioRolloffMode.Logarithmic;
		_source.dopplerLevel = 0;
		_source.volume = 0;
		_filter = go.AddComponent<AudioLowPassFilter>();
		_filter.cutoffFrequency = GameAudio.OpenCutoff;
		_offset = Random.Range(0, 30);
	}

	private void Start()
	{
		_body = GetComponentInParent<Rigidbody>();
		_started = true;
		if (playOnEnable)
		{
			Play();
		}
	}

	private void OnEnable()
	{
		// The first time waits for Start, so Create can set the clip first
		if (_started && playOnEnable)
		{
			Play();
		}
	}

	private void OnDisable()
	{
		_playing = false;
	}

	public void Play()
	{
		if (!clip || !_source || !isActiveAndEnabled)
		{
			return;
		}
		_source.clip = clip;
		_source.pitch = pitch;
		_source.maxDistance = Mathf.Max(0.5f, maxDistance);
		_source.minDistance = _source.maxDistance / GameAudio.RolloffStart;
		_source.Play();
		if (GameConsole.Listening)
		{
			GameConsole.Log("Loop", $"{clip.name}  (on {name}{(_source.loop ? ", looping" : "")})");
		}
		if (randomStart && clip.samples > 0)
		{
			_source.timeSamples = Random.Range(0, clip.samples);
		}
		_playing = true;

		// Heard from the start as it should be, not faded up to it
		Evaluate();
		_gain = _targetGain;
		Apply();
	}

	public void Stop()
	{
		_playing = false;
		if (_source)
		{
			_source.Stop();
		}
	}

	private void Update()
	{
		if (!_playing || !_source)
		{
			return;
		}
		if ((Time.frameCount + _offset) % evaluateEvery == 0)
		{
			Evaluate();
		}
		_gain = Mathf.MoveTowards(_gain, _targetGain, Time.unscaledDeltaTime * GameAudio.GainRate);
		Apply();
	}

	private void Evaluate()
	{
		Transform t = _source.transform;
		Surroundings.Hearing hearing = GameAudio.Hear(t.position, GameAudio.PhysicsPoint(t, _body), solid, _source.maxDistance);
		_targetGain = hearing.gain;
		_cutoff = Mathf.Clamp(hearing.cutoff, 10, GameAudio.OpenCutoff);
	}

	private void Apply()
	{
		_source.volume = volume * GameAudio.Level(channel) * _gain;
		_source.pitch = pitch;
		_filter.cutoffFrequency = _cutoff;
	}
}
