using UnityEngine;
using UnityEngine.SceneManagement;

/// The suit's sounds, carried by the suit itself (solid: the astronaut's rigidbody), so they're heard even in vacuum:
/// - the jetpack, a loop while it fires
/// - footsteps, by the distance walked on the ground: a soft step on natural ground (a planet's terrain, Fair
///   Weather's land), a ringing one on anything built (the ship, the habitat's decks and walkways, pads, stations).
///   The boots touch the ground, so a step is heard through the suit even where there's no air to carry it
/// - a heavier step on landing from a jump or a fall
/// Added to the astronaut when a scene loads.
[RequireComponent(typeof(PlayerController))]
public class PlayerSounds : MonoBehaviour
{
	private const string Folder = GameSounds.SuitFolder;
	/// Metres between steps walking, and running (a stride grows with speed)
	private const float WalkStride = 1.8f, RunStride = 2.8f;
	/// Slower than this isn't walking
	private const float StepSpeed = 0.5f;
	/// In the air at least this long, touching down is a landing
	private const float LandingAir = 0.3f;
	/// The two steps' levels, matched to each other. The ground step was recorded very quietly (peaks of -25 dBFS);
	/// its file is raised 13 dB (to -12 dBFS peak, a little over the metal step's -17), and it's played a little lower
	private const float GroundStep = 0.8f, MetalStep = 1;

	private PlayerController _player;
	private Rigidbody _body;
	private AudioEmitter _jetpack;
	private float _jet;
	private float _stride;
	private bool _wasGrounded = true;
	private float _airborneSince;
	private readonly RaycastHit[] _hits = new RaycastHit[8];

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	private static void Install()
	{
		SceneManager.sceneLoaded -= OnSceneLoaded;
		SceneManager.sceneLoaded += OnSceneLoaded;
		AddToPlayers();
	}

	private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => AddToPlayers();

	private static void AddToPlayers()
	{
		foreach (var player in FindObjectsByType<PlayerController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
		{
			if (!player.GetComponent<PlayerSounds>())
			{
				player.gameObject.AddComponent<PlayerSounds>();
			}
		}
	}

	private void Start()
	{
		_player = GetComponent<PlayerController>();
		_body = _player.Rigidbody;
		_jetpack = AudioEmitter.Create(gameObject, GameAudio.Clip(Folder + "jetpack_loop"), SoundChannel.Suit, 0, 60, _body);
	}

	private void Update()
	{
		if (!_player || Time.timeScale == 0)
		{
			return;
		}
		var dt = Time.deltaTime;

		// ---- the jetpack: a quick start, a slightly slower tail
		var firing = _player.UsingJetpack ? 1 : 0;
		_jet = Mathf.MoveTowards(_jet, firing, dt * (firing > _jet ? 10 : 5));
		if (_jetpack)
		{
			_jetpack.volume = 0.6f * _jet;
			_jetpack.pitch = 0.95f + 0.1f * _jet;
		}

		// ---- footsteps
		var grounded = _player.Grounded && !_player.Swimming;
		if (grounded && !_wasGrounded && Time.time - _airborneSince > LandingAir)
		{
			Step(1.2f);
			_stride = 0;
		}

		if (!grounded && _wasGrounded)
		{
			_airborneSince = Time.time;
		}
		_wasGrounded = grounded;
		if (!grounded)
		{
			return;
		}

		// The walk's own speed (relative to the ground, whatever the ground is doing in space)
		var speed = _player.WalkVelocity.magnitude;
		if (speed < StepSpeed)
		{
			// Standing: the first step of the next walk comes soon after setting off
			_stride = WalkStride * 0.6f;
			return;
		}

		var run = Mathf.InverseLerp(_player.walkSpeed, _player.runSpeed, speed);
		var stride = Mathf.Lerp(WalkStride, RunStride, run);
		_stride += speed * dt;
		if (_stride >= stride)
		{
			_stride -= stride;
			Step(Mathf.Lerp(0.7f, 1, Mathf.Clamp01(speed / Mathf.Max(0.01f, _player.runSpeed))));
		}
	}

	private void Step(float loudness)
	{
		var feet = _player.feet ? _player.feet : transform;
		var natural = NaturalGround(feet);
		var clip = GameAudio.Clip(Folder + (natural ? "footstep_ground" : "footstep_metal"));
		var volume = loudness * (natural ? GroundStep : MetalStep) * Random.Range(0.85f, 1f);
		GameAudio.Play(clip, GameAudio.PhysicsPoint(feet, _body), SoundChannel.Suit, Mathf.Clamp01(volume), _body, null, 25,
			Random.Range(0.9f, 1.1f));
	}

	/// Whether what's under the boots is natural ground: a planet's terrain (its collider or tiles, CelestialBodyGenerator) or
	/// Fair Weather's land (FairWeatherTerrain's chunks). Anything else underfoot is built
	private bool NaturalGround(Transform feet)
	{
		var up = transform.up;
		var count = Physics.RaycastNonAlloc(feet.position + up * 0.5f, -up, _hits, 1.5f, ~0, QueryTriggerInteraction.Ignore);
		Collider nearest = null;
		var best = float.MaxValue;
		for (var i = 0; i < count; i++)
		{
			var hit = _hits[i];
			if (hit.collider.transform.IsChildOf(transform) || hit.distance >= best)
			{
				continue;
			}
			best = hit.distance;
			nearest = hit.collider;
		}

		if (!nearest)
		{
			return false;
		}
		return CelestialBodyGenerator.IsTerrain(nearest) || nearest.GetComponentInParent<FairWeather.FairWeatherTerrain>() != null;
	}
}
