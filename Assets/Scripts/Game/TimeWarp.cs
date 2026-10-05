using System.Diagnostics;
using UnityEngine;
using UnityEngine.SceneManagement;

/// Time warp on rails (Majeric, 2026-10-04: "Let's implement the acceleration on rails solution"). While the
/// navigation autopilot waits for its next burn, with the crew seated, . and , speed the game up (10x to 1000x) and
/// back. On rails the physics engine stops (Physics.simulationMode Script): each physics step this steps the
/// n-body simulation and the coasting ship many times itself, with the same 0.01 s step and the same semi-implicit
/// Euler, so the orbits and the planned burns come out as they would at normal speed; the planets' and habitats'
/// spins and the asteroid belt's clock move on with it; GameClock counts the time Unity's clock doesn't see. Nothing
/// else runs: the seated crew ride in the ship. It drops back to normal speed 40 s before the autopilot turns for a
/// burn (the burns are flown at normal speed), and when anything it needs stops being true: nobody seated, a menu, a
/// multiplayer game, near a surface or in air, the plan disengaged.
[DefaultExecutionOrder(-500)]
public class TimeWarp : MonoBehaviour
{
	public static TimeWarp Instance { get; private set; }

	/// Whether the world is on rails this step (the physics engine off; NBodySimulation, PlanetRotation, SpinHabitat
	/// and the ship leave their own stepping to this)
	public static bool OnRails { get; private set; }

	/// The warp asked for (1 is normal speed)
	public static int Factor => Instance ? Levels[Instance._level] : 1;

	/// The warp actually reached, averaged (lower than Factor when a step's work runs over its budget)
	public static float Achieved { get; private set; } = 1;

	/// Why warp isn't possible now ("" when it is)
	public static string Blocked { get; private set; } = "";

	/// The warp levels . and , step through
	public static readonly int[] Levels = { 1, 10, 50, 100, 500, 1000 };

	[Tooltip("Back to normal speed this long (game seconds) before the autopilot turns for a burn")]
	public float dropBeforeTurn = 40;
	[Tooltip("Nearer than this to any surface (m) there's no warp (air is checked as well: none in air)")]
	public float minimumHeight = 1000;
	[Tooltip("The most time a physics step may spend stepping on rails (ms), so the frame rate holds")]
	public float budgetMs = 6;

	private Ship _ship;
	private NavAutopilot _autopilot;
	private OrbitTeleport _messages;
	private int _level;
	// The level the warp dropped from for a burn, to go back to once the burn is flown (Majeric, 2026-10-04: "drop
	// the time warp back down to 1x right before a burn. do the burn and then increase it again after ward")
	private int _resume;
	private Vector3d _shipVelocity;
	private PlanetRotation[] _spins;
	private SpinHabitat[] _habitats;
	private readonly Stopwatch _watch = new();

	// ================================================================ installing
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
		Ship ship = FindFirstObjectByType<Ship>();
		if (ship && !ship.GetComponent<TimeWarp>())
		{
			ship.gameObject.AddComponent<TimeWarp>();
		}
	}

	private void Awake()
	{
		Instance = this;
		_ship = GetComponent<Ship>();
		_autopilot = GetComponent<NavAutopilot>();
		_messages = GetComponent<OrbitTeleport>();
	}

	private void OnDestroy()
	{
		if (OnRails)
		{
			LeaveRails();
		}
		if (Instance == this)
		{
			Instance = null;
		}
	}

	// ================================================================ the controls
	private void Update()
	{
		if (!_autopilot)
		{
			_autopilot = GetComponent<NavAutopilot>();
		}
		Blocked = WhyNot();
		bool seated = _ship && (_ship.IsPiloted || _ship.SeatedAt);
		if (!seated || Ship.InputBlocked || Time.timeScale == 0)
		{
			return;
		}
		if (Input.GetKeyDown(KeyCode.Period))
		{
			_resume = 0;
			if (Blocked.Length > 0)
			{
				Say("No time warp: " + Blocked);
			}
			else if (_level < Levels.Length - 1)
			{
				_level++;
			}
		}

		if (Input.GetKeyDown(KeyCode.Comma))
		{
			_resume = 0;
			if (_level > 0)
			{
				_level--;
			}
		}
	}

	/// For the tests: warp at this factor (one of Levels, or the nearest below) without a seat or a plan; it still stops
	/// before the autopilot's next turn, and anywhere warp can't go (0 or 1: back to normal)
	public static void Force(int factor)
	{
		if (!Instance)
		{
			return;
		}
		Instance._forced = factor > 1;
		Instance._level = 0;
		Instance._resume = 0;
		for (int i = 0; i < Levels.Length; i++)
		{
			if (Levels[i] <= factor)
			{
				Instance._level = i;
			}
		}
	}

	private bool _forced;

	/// What stops a warp now, or "" if nothing does
	private string WhyNot()
	{
		if (!_ship)
		{
			return "no ship";
		}
		if (Lobby.Instance && Lobby.Instance.InGame)
		{
			return "not in a multiplayer game yet";
		}
		if (_ship.IsParked || _ship.IsAnchored)
		{
			return "the ship is landed or docked";
		}
		CelestialBody nearest = Ship.NearestSurface(_ship.Rigidbody.position, out float height);
		if (nearest && height < minimumHeight)
		{
			return $"too near {nearest.bodyName}";
		}
		if (Surroundings.AirPressure(_ship.Rigidbody.position, out _) > 0)
		{
			return "in air";
		}
		if (SpinHabitat.Containing(_ship.Rigidbody.position, out _, out _))
		{
			return "inside a habitat";
		}
		if (_forced)
		{
			return "";
		}
		if (!(_ship.IsPiloted || _ship.SeatedAt))
		{
			return "nobody seated";
		}
		if (!NavPlan.Engaged || NavPlan.Burns.Count == 0)
		{
			return "only while the autopilot flies a plan";
		}
		if (!_autopilot || _autopilot.Now != NavAutopilot.Phase.Waiting)
		{
			return "the autopilot is busy with a burn";
		}
		return "";
	}

	/// The game time warp must stop by: dropBeforeTurn before the autopilot turns for its next burn (infinity: none)
	private double StopBy()
	{
		if (!_autopilot || !NavPlan.Engaged || !_autopilot.NextBurn(out double turnAt, out _, out _))
		{
			return double.PositiveInfinity;
		}
		return turnAt - dropBeforeTurn;
	}

	// ================================================================ on rails
	private void FixedUpdate()
	{
		int wanted = Blocked.Length == 0 ? Factor : 1;
		double stopBy = StopBy();
		double dt = Time.fixedDeltaTime;
		double room = (stopBy - GameClock.Now) / dt;
		if (wanted > 1 && room < 2)
		{
			wanted = 1;
			if (_level > 0)
			{
				Say("Time warp off for the burn: back up after it");
			}
			_resume = _level;
			_level = 0;
		}

		// The burn flown and the autopilot waiting for the next with room to warp: back to the level it dropped from
		// (none left: the plan is done and the warp stays off)
		if (_resume > 0 && _level == 0)
		{
			if (NavPlan.Burns.Count == 0 || !NavPlan.Engaged)
			{
				_resume = 0;
			}
			else if (Blocked.Length == 0 && room >= 2 * Levels[_resume])
			{
				_level = _resume;
				_resume = 0;
				wanted = Factor;
				Say($"Time warp back to x{Factor} until the next burn");
			}
		}

		if (wanted <= 1)
		{
			if (OnRails)
			{
				LeaveRails();
			}
			if (!_forced && Blocked.Length > 0 && _level > 0)
			{
				Say("Time warp off: " + Blocked);
				_level = 0;
			}

			Achieved = Mathf.Lerp(Achieved, 1, 0.2f);
			return;
		}

		if (!OnRails)
		{
			EnterRails();
		}

		// This step's share: the warp's steps, no further than the stop, no longer than the budget
		int steps = (int)System.Math.Min(wanted, System.Math.Floor(room));
		_watch.Restart();
		int done = 0;
		CelestialBody[] bodies = NBodySimulation.Bodies;
		Vector3d x = new Vector3d(_ship.Rigidbody.position);
		Vector3d v = _shipVelocity;
		while (done < steps)
		{
			// The ship's pull from where the bodies are at the start of the step, as Ship.FixedUpdate takes it
			v += Pull(x, bodies) * dt;
			NBodySimulation.StepOnRails(dt);
			x += v * dt;
			done++;
			if ((done & 15) == 0 && _watch.Elapsed.TotalMilliseconds > budgetMs)
			{
				break;
			}
		}

		_shipVelocity = v;
		double seconds = done * dt;
		NBodySimulation.PlaceOnRails();
		foreach (PlanetRotation spin in _spins)
		{
			if (spin)
			{
				spin.AdvanceOnRails(seconds);
			}
		}
		foreach (SpinHabitat habitat in _habitats)
		{
			if (habitat)
			{
				habitat.AdvanceOnRails(seconds);
			}
		}
		_ship.Rigidbody.position = x.ToVector3();
		_ship.transform.position = _ship.Rigidbody.position;
		// Unity's clock moves on one step by itself; the rest is the game clock's (and the belt's, which keeps its own)
		GameClock.Skip(seconds - dt);
		Asteroids.AsteroidBelt.Skip(seconds - dt);
		Achieved = Mathf.Lerp(Achieved, done, 0.1f);
	}

	private static Vector3d Pull(Vector3d at, CelestialBody[] bodies)
	{
		Vector3d a = new Vector3d();
		foreach (CelestialBody body in bodies)
		{
			Vector3d offset = body.SimPosition - at;
			double sqr = offset.SqrMagnitude;
			a += offset * (Universe.gravitationalConstant * (double)body.Mass / (sqr * System.Math.Sqrt(sqr)));
		}

		return a;
	}

	private void EnterRails()
	{
		_spins = FindObjectsByType<PlanetRotation>(FindObjectsSortMode.None);
		_habitats = FindObjectsByType<SpinHabitat>(FindObjectsSortMode.None);
		Rigidbody rb = _ship.Rigidbody;
		_shipVelocity = new Vector3d(rb.linearVelocity);
		rb.isKinematic = true;
		Physics.simulationMode = SimulationMode.Script;
		OnRails = true;
	}

	private void LeaveRails()
	{
		OnRails = false;
		Physics.simulationMode = SimulationMode.FixedUpdate;
		if (_ship)
		{
			Rigidbody rb = _ship.Rigidbody;
			rb.isKinematic = false;
			rb.linearVelocity = _shipVelocity.ToVector3();
		}

		Physics.SyncTransforms();
	}

	private void Say(string text)
	{
		if (_messages)
		{
			_messages.ShowMessage(text);
		}
	}
}
