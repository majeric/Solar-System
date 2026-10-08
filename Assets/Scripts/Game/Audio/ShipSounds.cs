using UnityEngine;
using UnityEngine.SceneManagement;

/// The ship's sounds, all carried by its hull (solid: the ship's rigidbody), so in vacuum the pilot and anyone standing
/// in the cabin hear them as a dull rumble through the frame, and from outside they're heard only through air:
/// - the main thrusters, a loop whose loudness and pitch follow the thrust (and the cruise drive's boost)
/// - a puff of the attitude jets as the pilot starts to turn, roll or strafe
/// - the cruise drive engaging and disengaging
/// - the hatch opening and shutting
/// - a thump on touching down (or hitting anything) at more than 2 m/s
/// - the cockpit's ambience, a loop waiting for its sound (none chosen yet: Sounds/Ship/cockpit_ambience)
/// It watches the ship's public state, so the ship's own code is untouched. Added to the ship when a scene loads.
[RequireComponent(typeof(Ship))]
public class ShipSounds : MonoBehaviour
{
	private const string Folder = GameSounds.ShipFolder;
	/// Seconds for the thrusters to spool up, and down
	private const float SpoolUp = 0.25f, SpoolDown = 0.5f;
	/// Attitude-jet puffs at most this often
	private const float PuffInterval = 0.2f;
	/// A turn starting after this long without one puffs
	private const float SteerRest = 0.4f;
	private const float MouseDeadZone = 0.05f;
	private const float ThumpSpeed = 2, ThumpFull = 12;

	private Ship _ship;
	private Rigidbody _body;
	private AudioEmitter _thrusters;
	private float _thrust;
	private bool _cruise;
	private bool _hatchOpen;
	private Vector3 _lastInput;
	private float _steeredAt = -100;
	private float _puffedAt = -100;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	private static void Install()
	{
		SceneManager.sceneLoaded -= OnSceneLoaded;
		SceneManager.sceneLoaded += OnSceneLoaded;
		AddToShip();
	}

	private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => AddToShip();

	private static void AddToShip()
	{
		// On every ship: the crew's and any other craft (the shuttle), each for its own pilot
		foreach (Ship ship in FindObjectsByType<Ship>(FindObjectsSortMode.InstanceID))
		{
			if (!ship.GetComponent<ShipSounds>())
			{
				ship.gameObject.AddComponent<ShipSounds>();
			}
		}
	}

	private void Start()
	{
		_ship = GetComponent<Ship>();
		_body = _ship.Rigidbody;
		_cruise = _ship.CruiseEngaged;
		_hatchOpen = _ship.HatchOpen;

		_thrusters = AudioEmitter.Create(gameObject, GameAudio.Clip(Folder + "thruster_loop"), SoundChannel.Ship, 0, 250, _body);

		// The cockpit's hum, round the pilot's head; silent until a sound is chosen
		var cockpit = new GameObject("Cockpit Ambience");
		cockpit.transform.SetParent(transform, false);
		if (_ship.camViewPoint)
		{
			cockpit.transform.position = _ship.camViewPoint.position;
		}
		AudioEmitter.Create(cockpit, GameAudio.Clip(Folder + "cockpit_ambience", false), SoundChannel.Ambience, 0.5f, 8, _body);
	}

	private void Update()
	{
		if (!_ship || Time.timeScale == 0)
		{
			return;
		}
		var dt = Time.deltaTime;

		// ---- the cruise drive (also off when the pilot leaves the seat or the autopilot takes over)
		var cruise = _ship.CruiseEngaged;
		if (cruise != _cruise)
		{
			_cruise = cruise;
			Play(cruise ? "cruise_engage" : "cruise_disengage", transform, 0.8f, 150);
		}

		// ---- the hatch
		var hatchOpen = _ship.HatchOpen;
		if (hatchOpen != _hatchOpen)
		{
			_hatchOpen = hatchOpen;
			Play(hatchOpen ? "door_open" : "door_close", _ship.DoorTransform ? _ship.DoorTransform : transform, 0.8f, 60);
		}

		// ---- the main thrusters: firing with thrust input, or braking under the cruise drive
		var input = _ship.ThrusterInput;
		var target = Mathf.Clamp01(input.magnitude);
		if (cruise && _ship.CruiseBraking)
		{
			target = Mathf.Max(target, 0.8f);
		}
		_thrust = Mathf.MoveTowards(_thrust, target, dt / (target > _thrust ? SpoolUp : SpoolDown));
		// The cruise boost (1x to its maximum) deepens the roar and raises its pitch a little
		var boost = cruise ? Mathf.InverseLerp(0, Mathf.Log10(Mathf.Max(1.01f, _ship.cruiseMaxMultiplier)), Mathf.Log10(Mathf.Max(1, _ship.CruiseMultiplier))) : 0;
		if (_thrusters)
		{
			_thrusters.volume = Mathf.Clamp01(0.6f * _thrust * (1 + 0.4f * boost));
			_thrusters.pitch = 0.85f + 0.2f * _thrust + 0.25f * boost;
		}

		// ---- the attitude jets
		if (_ship.IsPiloted)
		{
			var steering = Mathf.Abs(Input.GetAxisRaw("Mouse X")) + Mathf.Abs(Input.GetAxisRaw("Mouse Y")) > MouseDeadZone ||
			               Input.GetKey(KeyCode.Q) || Input.GetKey(KeyCode.E);
			if (steering)
			{
				if (Time.time - _steeredAt > SteerRest)
				{
					Puff();
				}
				_steeredAt = Time.time;
			}

			// Strafing (sideways, up or down) starts in a direction it wasn't going
			if (input.x != 0 && input.x != _lastInput.x || input.y != 0 && input.y != _lastInput.y)
			{
				Puff();
			}
		}

		_lastInput = input;
	}

	private void Puff()
	{
		if (Time.time - _puffedAt < PuffInterval)
		{
			return;
		}
		_puffedAt = Time.time;
		GameAudio.PlayAt(GameAudio.Clip(Folder + "rcs_puff"), transform, SoundChannel.Ship, Random.Range(0.4f, 0.6f), _body, 80,
			Random.Range(0.9f, 1.1f));
	}

	private void Play(string clip, Transform at, float volume, float range)
	{
		GameAudio.PlayAt(GameAudio.Clip(Folder + clip), at, SoundChannel.Ship, volume, _body, range);
	}

	/// Touching down, or hitting anything, hard enough to feel (not the astronaut walking about inside)
	private void OnCollisionEnter(Collision collision)
	{
		if (collision.rigidbody && collision.rigidbody.GetComponent<PlayerController>())
		{
			return;
		}
		var speed = collision.relativeVelocity.magnitude;
		if (speed < ThumpSpeed || collision.contactCount == 0)
		{
			return;
		}
		var volume = Mathf.Lerp(0.3f, 1, Mathf.InverseLerp(ThumpSpeed, ThumpFull, speed));
		GameAudio.Play(GameAudio.Clip(Folder + "landing_thump"), collision.GetContact(0).point, SoundChannel.Ship, volume, _body,
			null, 150, Random.Range(0.9f, 1.05f));
	}
}
