using System.Collections.Generic;
using HFSMOpus.Core;
using HFSMOpus.Machine;
﻿using UnityEngine;

public class Ship : GravityObject
{
	[Tooltip("The crew's ship (the jalopy): the one the HUD, the stations, the navigation, the sounds and the crew follow. Off for other craft (the shuttle), which fly the same way")]
	public bool crewShip = true;

	/// The crew's ship (see crewShip). Everything that used to find "the" ship asks for this, so a second craft in the
	/// scene (the shuttle) can't be taken for it. Forwards to the world (GameWorld.CrewShip); outside play, the scene's
	public static Ship Main => GameWorld.CurrentOrScene.CrewShip;

	/// The craft the astronaut is flying or sitting in (the shuttle, while they fly it), else the last one they flew
	/// (Majeric, 2026-10-07: on foot the suit's ship marker points at the ship you last flew), else the crew's ship: the
	/// one the HUD, the nav ball and the path predictor follow
	public static Ship Flown
	{
		get
		{
			GameWorld world = GameWorld.Current;
			if (world == null)
			{
				return Main;
			}
			// Indexed, not foreach: the read-only list's enumerator would allocate every frame
			IReadOnlyList<Ship> ships = world.Ships.All;
			for (int i = 0; i < ships.Count; i++)
			{
				Ship ship = ships[i];
				if (ship && ship.isActiveAndEnabled && (ship.IsPiloted || ship.SeatedAt))
				{
					return ship;
				}
			}
			return world.LastFlown ? world.LastFlown : Main;
		}
	}

	/// The craft this player last took the pilot's seat of (none yet: null). Forwards to the world
	public static Ship LastFlown => GameWorld.Current?.LastFlown;

	private void OnDestroy()
	{
		GameWorld.Current?.Ships.Remove(this);
		// Stopping exits the states; nothing to let go of now, and the frame held in may already be gone
		_destroying = true;
		_flight?.Stop();
	}

	public InputSettings inputSettings;
	[Tooltip("The old ship's ramp hatch (rotated open); unused when the ship has an iris door")]
	public Transform hatch;
	public float hatchAngle;
	[Tooltip("The iris door at the tail; ToggleHatch/HatchOpen drive it")]
	public IrisDoor door;
	public Transform camViewPoint;
	public Transform pilotSeatPoint;
	public LayerMask groundedMask;
	public GameObject window;

	[Header("Handling")] public float thrustStrength = 20;
	[Tooltip("The main engines' thrust with the afterburner lit, times their own; 1 for none. With one (the shuttle) Shift lights it and drives forward, and Left Ctrl takes over going down")]
	public float afterburner = 1;
	[Tooltip("Air drag: how fast the ship's speed over the ground fades in air of one atmosphere (per second; it scales " +
	         "with the air's pressure, so thin air barely slows it and space not at all). A damper rather than real drag, " +
	         "so the ship can't carry the speed of a long climb out of the air and into space (Majeric, 2026-10-03)")]
	public float airDamping = 0.5f;
	[Tooltip("The most the air drag damps the ship, per second, however thick the air")]
	public float maxAirDamping = 2;
	[Tooltip("How firmly the ship levels itself on the ground (rad/s² per radian of tilt)")]
	public float levelStiffness = 4;
	[Tooltip("The most angular acceleration the levelling uses (rad/s²)")]
	public float levelMaxAcceleration = 3;
	public float rotSpeed = 5;
	public float rollSpeed = 30;
	public float rotSmoothSpeed = 10;

	[Header("Cruise drive")] public KeyCode cruiseKey = KeyCode.C;
	[Tooltip("Thrust multiplier in deep space")] public float cruiseMaxMultiplier = 100;
	[Tooltip("Distance from the nearest surface over which the boost ramps up (1x at the surface)")]
	public float cruiseRampDistance = 5000;
	[Tooltip("Fraction of the remaining distance at which auto-braking kicks in")]
	[Range(0.1f, 1)] public float cruiseBrakeMargin = 0.6f;

	[Header("Interact")] public Interactable flightControls;

	[Header("Docking")]
	[Tooltip("Thrust in the docking view, as a fraction of the normal thrust: gentle, for lining up with an airlock")]
	public float dockingThrust = 0.05f;
	[Tooltip("In the docking view by a station, the thrusters hold the ship against the station's pull, and with the keys up bring it to rest against the station at this rate (per second)")]
	public float dockingDamping = 0.5f;
	[Tooltip("Where the docking camera sits, aft of the iris door's centre (m)")]
	public float aftViewBehindDoor = 0.6f;
	[Tooltip("How far aft of its door an airlock port's collar meets this ship (m): past the crew ship's iris ring, porch and plank rails; just past a shuttle's threshold")]
	public float dockLatchOffset = 1.05f;
	[Tooltip("How far below its door's centre the floor is at the door (m): an airlock port holds the ship so this floor meets its collar's")]
	public float doorFloorBelow = AirlockPort.FloorBelowAxis;

	private Rigidbody _rb;
	private Quaternion _targetRot;
	private Quaternion _smoothedRot;

	private Vector3 _thrusterInput;
	private PlayerController _pilot;
	private bool _shipIsPiloted;
	// The station the astronaut sits at when not piloting (the telescope, navigation or engineering seat)
	private ShipStation _station;
	// The frame the astronaut last sat down or stood up. One F press reaches every seat whose zone thinks the astronaut
	// is in it (a zone isn't told when the astronaut is switched off to sit, and the stations' zones overlap), so
	// without this one press stood the astronaut up and sat them straight down at the next station or the controls
	private int _seatChangedFrame = -1;
	private bool SeatChangedThisFrame => _seatChangedFrame == Time.frameCount;
	// What the ship is touching (ground-mask colliders, each with how many of the ship's colliders touch it). A plain
	// enter/exit count leaked: a collider switched off, destroyed or moved away without an exit event left it above
	// zero for good, and steering (which waits for no touches) stopped working in open space. Entries whose collider
	// is gone, off or out of reach are dropped each physics step
	private readonly Dictionary<Collider, int> _touching = new();

	/// When each touched collider last reported a contact (Time.fixedTime), and how long a touch may go quiet before it's
	/// forgotten: a missed "contact ended" left the planet's ground touched for good (its bounds always hold the ship),
	/// so in the seat the mouse never turned the ship (Majeric, 2026-10-07: "can't use the mouse to turn on occasion")
	private readonly Dictionary<Collider, float> _lastContact = new();

	/// When the ship last rested on something from below (a contact pushing up along the ship's own up, as the parking
	/// reads ground): only that holds its turning, so a tree trunk or a wall against its side doesn't (Majeric,
	/// 2026-10-07: "If i crash into the trees, I can get stuck")
	private float _restedAt = float.NegativeInfinity;

	/// Off the ground this long (s) after resting on it is a take-off
	private const float TakeOffAfter = 0.5f;

	/// The mouse turned the ship against something this frame (applied at the next physics step)
	private bool _turnAgainst;

	/// Touching nothing and not parked: the mouse turns the ship freely
	private bool InFlight => _touching.Count == 0 && !Parked;

	/// Whether the mouse may turn the ship now: in flight, and against something at its side, but not resting on the
	/// ground or parked
	public bool CanTurn => !Parked && Time.fixedTime - _restedAt > QuietTouch;
	private const float QuietTouch = 0.1f;
	private readonly List<Collider> _untouched = new();
	private float _reach;
	private bool _hatchOpen;
	private bool _cruiseEngaged;

	// The ship's state machine (ShipFlight, chart Resources/StateCharts/Ship.json): its Flight region owns whether the
	// ship is free, landed, anchored or following, in place of the flags that used to say so
	private StateMachine _flight;
	private IState _held, _anchoredState, _followingState, _flyingState;
	private ulong _flightTick;
	private bool _settledFlag, _thrustingFlag, _restingFlag, _destroying;
	// The ground the ship settled on this step, for the Landed state to hold it in
	private IRotatingFrame _settleGround;

	/// Held in a frame (landed, anchored or following): kinematic and carried round with it
	private bool Parked => _held.Status == StateStatus.Active;

	private bool Following => _followingState.Status == StateStatus.Active;
	// Set by OnCollisionStay during a physics step, read (and cleared) in the next FixedUpdate. Unlike the touch
	// counter it can't be left over from a contact whose exit never arrived (e.g. after a teleport)
	private bool _touchingGround;
	private CelestialBody _groundBody;
	// The contact normals of the ground under the ship this step, summed (for levelling it on its skis)
	private Vector3 _groundNormalSum;
	// How far off level with the ground under it the ship is (radians), for parking only once level
	private float _offLevel;
	private float _settledFor;
	// Quiet but reading off level, and the reading not improving (standing across a pad's facets)
	private float _stuckFor;
	private float _quietOffLevel;
	private float _offLevelSmooth;
	private IRotatingFrame _parkedOn;
	private Vector3 _parkedLocalPos;
	private Quaternion _parkedLocalRot;
	private float _cruiseMultiplier = 1;
	private bool _cruiseBraking;
	private float _brakeLabelHoldUntil;
	// Following another player's ship (multiplayer): the hold's own velocity in its frame, added to the hull's
	/// No flying while a menu is open in a multiplayer game: the world's ship-input gate, which the menus close
	public static bool InputBlocked => !GameWorld.ShipInputOpen;

	private Vector3 _followVelocity, _followSpin;
	// The docking view: the pilot's camera at the tail, looking aft through the iris at an airlock port
	private bool _aftView;
	private Transform _aftViewPoint;

	private readonly KeyCode _ascendKey = KeyCode.Space;
	private readonly KeyCode _descendKey = KeyCode.LeftShift;
	private readonly KeyCode _rollCounterKey = KeyCode.Q;
	private readonly KeyCode _rollClockwiseKey = KeyCode.E;
	private readonly KeyCode _forwardKey = KeyCode.W;
	private readonly KeyCode _backwardKey = KeyCode.S;
	private readonly KeyCode _leftKey = KeyCode.A;
	private readonly KeyCode _rightKey = KeyCode.D;

	private void Awake()
	{
		GameWorld.Current?.Ships.Add(this);
		InitRigidbody();
		_targetRot = transform.rotation;
		_smoothedRot = transform.rotation;
		_flight = ShipFlight.Build(this);
		_held = _flight.FindState("Held");
		_anchoredState = _flight.FindState("Anchored");
		_followingState = _flight.FindState("Following");
		_flyingState = _flight.FindState("Flying");
		inputSettings.Begin();
		// How far a touched collider's bounds can be from the ship's centre and still touch it
		foreach (Collider c in GetComponentsInChildren<Collider>(true))
		{
			if (!c.isTrigger)
			{
				_reach = Mathf.Max(_reach, (c.bounds.center - transform.position).magnitude + c.bounds.extents.magnitude);
			}
		}

		_reach += 2;
		GiveSeatItsFunctions();
	}

	/// A craft with one seat (the shuttle) still has every station's work: the same seat gets a station of each kind, with
	/// no zone of its own, so 2-4 switch what the seat does, the view staying where the pilot sits
	private void GiveSeatItsFunctions()
	{
		if (!camViewPoint || GetComponentInChildren<ShipStation>(true))
		{
			return;
		}
		Transform functions = new GameObject("Seat Functions").transform;
		functions.SetParent(camViewPoint.parent, false);
		foreach (ShipStation.Kind kind in System.Enum.GetValues(typeof(ShipStation.Kind)))
		{
			GameObject function = new GameObject($"{kind} Function");
			function.transform.SetParent(functions, false);
			function.SetActive(false);
			ShipStation station = function.AddComponent<ShipStation>();
			station.kind = kind;
			station.seatPoint = camViewPoint;
			station.ship = this;
			station.keysOnly = true;
			function.SetActive(true);
		}
	}

	private void Update()
	{
		// A followed ship is flown on the pilot's machine: here its seat is only a seat. A menu open in a multiplayer
		// game (where the world runs on) blocks the controls instead of switching the ship off
		bool inputOpen = GameWorld.ShipInputOpen;
		if (!inputOpen)
		{
			_thrusterInput = Vector3.zero;
		}
		if ((_shipIsPiloted || _station) && inputOpen && Time.timeScale > 0)
		{
			for (int seat = 0; seat < 4; seat++)
			{
				if (Input.GetKeyDown(KeyCode.Alpha1 + seat))
				{
					MoveToSeat(seat);
				}
			}
		}
		if (_shipIsPiloted && !Following && inputOpen)
		{
			// While the navigation autopilot flies the plan the pilot's controls are locked; G hands them back, keeping the
			// plan (Majeric, 2026-10-03; G once engaged the old autopilot to a locked target, now gone)
			if (NavPlan.Engaged)
			{
				LockedOut();
			}
			else
			{
				HandleMovement();
			}
			if (!NavPlan.Engaged && Input.GetKeyDown(cruiseKey) && Time.timeScale > 0)
			{
				_cruiseEngaged = !_cruiseEngaged;
			}
		}
		else
		{
			_cruiseEngaged = false;
			_afterburning = false;
		}

		// Animate the door: the iris (which animates itself), or the old ship's ramp hatch
		if (door)
		{
			door.Open = _hatchOpen;
		}
		else if (hatch)
		{
			float hatchTargetAngle = _hatchOpen ? hatchAngle : 0;
			hatch.localEulerAngles = Vector3.right * Mathf.LerpAngle(hatch.localEulerAngles.x, hatchTargetAngle, Time.deltaTime);
		}

		HandleCheats();
	}

	private float _lockedOutSaid = -10;

	/// No thrust or steering of the pilot's own; trying either says how to take them back (every few seconds at most)
	private void LockedOut()
	{
		_thrusterInput = Vector3.zero;
		_afterburning = false;
		bool trying = GetInputAxis(_leftKey, _rightKey) != 0 || GetInputAxis(_descendKey, _ascendKey) != 0 || GetInputAxis(_backwardKey, _forwardKey) != 0 ||
		              GetInputAxis(_rollCounterKey, _rollClockwiseKey) != 0;
		OrbitTeleport messages = GetComponent<OrbitTeleport>();
		if (Input.GetKeyDown(KeyCode.G) && Time.timeScale > 0)
		{
			NavPlan.Engage(false);
			if (messages)
			{
				messages.ShowMessage("Autopilot off: the controls are yours (the plan is kept)");
			}
			return;
		}

		if (!trying || Time.unscaledTime - _lockedOutSaid < 4)
		{
			return;
		}
		_lockedOutSaid = Time.unscaledTime;
		if (messages)
		{
			messages.ShowMessage("The autopilot is flying the plan: G to take the controls");
		}
	}

	private void HandleMovement()
	{
		// Thruster input. A craft with an afterburner (the shuttle; Majeric, 2026-10-06: "shift needs to be
		// afterburners"): Shift lights it and drives forward, and Left Ctrl takes over going down; never while docking
		bool burner = afterburner > 1;
		_afterburning = burner && !_aftView && Input.GetKey(KeyCode.LeftShift);
		int thrustInputX = GetInputAxis(_leftKey, _rightKey);
		int thrustInputY = GetInputAxis(burner ? KeyCode.LeftControl : _descendKey, _ascendKey);
		int thrustInputZ = _afterburning ? 1 : GetInputAxis(_backwardKey, _forwardKey);
		_thrusterInput = new Vector3(thrustInputX, thrustInputY, thrustInputZ);

		// Rotation input
		float yawInput = Input.GetAxisRaw("Mouse X") * rotSpeed * inputSettings.mouseSensitivity / 100f;
		float pitchInput = Input.GetAxisRaw("Mouse Y") * rotSpeed * inputSettings.mouseSensitivity / 100f;
		float rollInput = GetInputAxis(_rollCounterKey, _rollClockwiseKey) * rollSpeed * Time.deltaTime;

		// The docking view looks aft, so the controls follow the view: W moves the way the camera looks (the ship's
		// tail first), D to the view's right (the ship's left). The camera is the ship turned half round about its up,
		// so across and along swap sign, and so do pitch and roll (about those axes); yaw, about up, doesn't
		if (_aftView)
		{
			_thrusterInput = new Vector3(-thrustInputX, thrustInputY, -thrustInputZ);
			pitchInput = -pitchInput;
			rollInput = -rollInput;
		}

		// Calculate rotation: free in flight. Touching something, the physics turns the ship (so it settles level on
		// landing), except that the mouse still turns it against a wall or a tree (Majeric, 2026-10-07: "If i crash
		// into the trees, I can get stuck"), though not resting on the ground or parked
		Quaternion yaw = Quaternion.AngleAxis(yawInput, transform.up);
		Quaternion pitch = Quaternion.AngleAxis(-pitchInput, transform.right);
		Quaternion roll = Quaternion.AngleAxis(-rollInput, transform.forward);
		bool turning = yawInput != 0 || pitchInput != 0 || rollInput != 0;
		if (InFlight)
		{
			_targetRot = yaw * pitch * roll * _targetRot;
			_smoothedRot = Quaternion.Slerp(transform.rotation, _targetRot, Time.deltaTime * rotSmoothSpeed);
		}
		else if (turning && CanTurn)
		{
			_targetRot = yaw * pitch * roll * transform.rotation;
			_smoothedRot = Quaternion.Slerp(transform.rotation, _targetRot, Time.deltaTime * rotSmoothSpeed);
			_turnAgainst = true;
		}
		else
		{
			_targetRot = transform.rotation;
			_smoothedRot = transform.rotation;
		}
	}

	private void FixedUpdate()
	{
		// On rails the time warp moves the ship with the bodies (TimeWarp)
		if (TimeWarp.OnRails)
		{
			return;
		}
		ForgetStaleTouches();
		// Gravity
		// (with the quarter more weight a craft has on a spinning ring: SpinHabitat.CraftPush)
		Vector3 gravity = NBodySimulation.CraftAcceleration(_rb.position) + SpinHabitat.CraftPushAt(_rb.position, _rb.linearVelocity);
		_rb.AddForce(gravity, ForceMode.Acceleration);
		_rb.AddForce(LiquidBody.CalculateAcceleration(_rb.position, _rb.linearVelocity), ForceMode.Acceleration);
		_rb.AddForce(AirDrag(), ForceMode.Acceleration);

		// Thrusters (the main engines' forward thrust times the afterburner while it burns)
		Vector3 input = _thrusterInput;
		if (_afterburning && input.z > 0)
		{
			input.z *= afterburner;
		}
		Vector3 thrustDir = transform.TransformVector(input);
		Vector3 thrust = thrustDir * thrustStrength * (_aftView ? dockingThrust : 1);
		_cruiseMultiplier = 1;
		if (_cruiseEngaged)
		{
			thrust = ApplyCruise(thrust);
		}
		else
		{
			_cruiseBraking = false;
		}

		_rb.AddForce(thrust, ForceMode.Acceleration);

		// Lining up with a station's airlock in the docking view, the thrusters also keep station: they hold the ship
		// against whatever pull there is where the station is (at the space elevator's dock, a twentieth of a g
		// towards the planet, which would take a coasting ship away from the port in seconds), and with the keys up
		// bring it gently to rest against the station, so the pilot works one axis at a time. A docking computer's
		// job; without it, hand docking in the dock's pull meant juggling the lift key against every other move
		if (_aftView && SteerFrame != null && !Parked && SteerFrame.Body)
		{
			Vector3 centre = SteerFrame.Body.Position;
			Vector3 w = SteerFrame.AngularVelocity;
			Vector3 carried = NBodySimulation.CalculateAcceleration(centre, SteerFrame.Body) + Vector3.Cross(w, Vector3.Cross(w, _rb.position - centre));
			// Holding against the pull may take the thrusters' full strength, wherever the station is: deep in a planet's
			// pull (Dreamcatcher, in Sleeping Giant's clouds, about 6 m/s²) a hold capped at the docking thrust let the ship
			// sink off the port (Majeric, 2026-11-30: "hold the pull if you apply it as a general solution"). Only the
			// settling, which the pilot feels as the ship's handling, stays as gentle as the docking thrust
			Vector3 hold = Vector3.ClampMagnitude(carried - gravity, thrustStrength);
			Vector3 settle = Vector3.zero;
			if (_thrusterInput == Vector3.zero)
			{
				settle = -(_rb.linearVelocity - SteerFrame.VelocityAt(_rb.position)) * dockingDamping;
			}
			_rb.AddForce(hold + Vector3.ClampMagnitude(settle, thrustStrength * dockingThrust), ForceMode.Acceleration);
		}

		// Inside a spinning habitat the ship's steering is relative to the turning floor, so its target orientation
		// turns with the habitat (otherwise a parked or hovering ship would hold still while the floor turns under it)
		SpinHabitat habitat = SpinHabitat.Containing(_rb.position, out _, out _);
		if (habitat)
		{
			Vector3 w = habitat.AngularVelocity;
			Quaternion turn = Quaternion.AngleAxis(w.magnitude * Mathf.Rad2Deg * Time.fixedDeltaTime, w);
			_targetRot = turn * _targetRot;
			_smoothedRot = turn * _smoothedRot;

		}
		else if (SteerFrame != null)
		{
			// Lining up with a station's airlock: its frame turns (a planet's dock half a degree a second), and a
			// heading held still against the stars would drift off the port's line while the pilot works the thrusters
			Vector3 w = SteerFrame.AngularVelocity;
			Quaternion turn = Quaternion.AngleAxis(w.magnitude * Mathf.Rad2Deg * Time.fixedDeltaTime, w);
			_targetRot = turn * _targetRot;
			_smoothedRot = turn * _smoothedRot;
		}

		// Parked on turning ground (a habitat's floor, a rotating planet) with no thrust, stay put on it. Friction
		// against ground moving this fast lets the ship slide a few metres a minute, so its spot and heading are
		// remembered in the ground's own frame and it is held there (the corrections are a millimetre or so a step)
		IRotatingFrame ground = _touchingGround ? RotatingFrame.Of(_groundBody) : null;

		// On the ground with no thrust, the ship levels itself on its skis, like a lander trimming with its thrusters:
		// a critically damped turn towards the ground under it (the mean of its contact normals, so on a slope it sits
		// square to the slope). Without it, a ship set down tail-first rested on its engine bell and front skis, a
		// stable tripod, and parked there at 15 degrees
		if (ground != null && _thrusterInput == Vector3.zero && !Parked && _groundNormalSum.sqrMagnitude > 1e-6f)
		{
			Vector3 level = _groundNormalSum.normalized;
			Vector3 axis = Vector3.Cross(transform.up, level);
			float angle = Mathf.Asin(Mathf.Clamp(axis.magnitude, 0, 1));
			_offLevel = angle;
			if (angle > 1 * Mathf.Deg2Rad)
			{
				Vector3 relative = _rb.angularVelocity - ground.AngularVelocity;
				Vector3 righting = axis.normalized * (angle * levelStiffness) - relative * (2 * Mathf.Sqrt(levelStiffness));
				_rb.AddTorque(Vector3.ClampMagnitude(righting, levelMaxAcceleration), ForceMode.Acceleration);
			}
		}

		else if (ground == null)
		{
			_offLevel = 0;
		}

		_groundNormalSum = Vector3.zero;

		// Only park once the ship has settled on its skis: resting on the ground, neither sliding nor rocking relative
		// to it, for a full second. Locking at the first touch froze it mid-tip, balanced on one ski; and in a habitat's
		// low spin gravity a ship leaning on one end starts to tip so slowly that half a second under 0.05 rad/s still
		// caught it just as it began to fall, and parked it at 15 degrees with a ski in the air
		if (ground != null && _thrusterInput == Vector3.zero && !Parked)
		{
			float slide = (_rb.linearVelocity - ground.VelocityAt(_rb.worldCenterOfMass)).magnitude;
			float rock = (_rb.angularVelocity - ground.AngularVelocity).magnitude;
			// ... and level: in weak pulls (the space elevator's dock) it rights itself so slowly it looks settled
			// while still leaning
			// Smoothed over about 0.3 s: on Fair Weather's spinning pad single steps spike past the limits now and then (the
			// contacts jitter), and each spike restarted the wait, so the ship sometimes never parked and the ladder never
			// came out (2026-10-04: traced in the walk-out test, quiet for seconds between one-step spikes)
			float k = Mathf.Clamp01(Time.fixedDeltaTime / 0.3f);
			_lastSlide = Mathf.Lerp(_lastSlide, slide, k);
			_lastRock = Mathf.Lerp(_lastRock, rock, k);
			bool quiet = _lastSlide < 0.15f && _lastRock < 0.02f;
			_settledFor = quiet && _offLevel < 2 * Mathf.Deg2Rad ? _settledFor + Time.fixedDeltaTime : 0;
			// A pad that isn't one plane (Fair Weather's roof pads follow the ring in two facets meeting under the
			// ship) reports one facet's normal as "level" while the ship stands square on all four skids across
			// both, so it never reads as level and never parks. Quiet for three seconds with the reading not
			// improving, it is standing on geometry, not righting itself: parked.
			// (the reading itself flickers a few tenths of a degree with the contacts, so a smoothed one is compared)
			_offLevelSmooth = Mathf.Lerp(_offLevelSmooth, _offLevel, Time.fixedDeltaTime / 0.5f);
			_stuckFor = quiet && _offLevel < 6 * Mathf.Deg2Rad && _offLevelSmooth > _quietOffLevel - 0.5f * Mathf.Deg2Rad ? _stuckFor + Time.fixedDeltaTime : 0;
			if (_stuckFor == 0)
			{
				_quietOffLevel = _offLevelSmooth;
			}
		}
		else if (ground == null || _thrusterInput != Vector3.zero)
		{
			_settledFor = 0;
			_stuckFor = 0;
			// Off the ground or under thrust: not quiet, so the smoothing starts from moving when it lands
			_lastSlide = 1;
			_lastRock = 1;
		}

		// Parked, the ship becomes kinematic and is carried round with the ground. Kept dynamic and put back in place
		// each step, its hull jumped a little every step as far as the physics engine could tell, and shoved anyone
		// walking inside it (up the sloped hull and out). Moved kinematically, like the habitat itself, the engine knows
		// how its surfaces move. Thrust (or a teleport) makes it dynamic again. The flight machine decides both: settled
		// parks a free ship (Free to Landed), thrust lets a held one go (Held to Free)
		_settleGround = ground;
		SetFlag(ShipFlight.Settled, ref _settledFlag, ground != null && _thrusterInput == Vector3.zero && (_settledFor > 1f || _stuckFor > 3f));
		SetFlag(ShipFlight.Thrusting, ref _thrustingFlag, _thrusterInput != Vector3.zero);
		// On the ground from below lately (Flying to Resting; half a second off it, back to Flying: a take-off)
		SetFlag(ShipFlight.Resting, ref _restingFlag, Time.fixedTime - _restedAt < TakeOffAfter);
		_flight.Update(new UpdateTick(++_flightTick, Time.fixedDeltaTime, Time.fixedUnscaledDeltaTime, Time.fixedTimeAsDouble, true));

		if (Parked)
		{
			// Following, CrewShip moves the hold each step (Follow); this step re-issuing the last one could undo it
			if (!Following)
			{
				HoldPose();
			}
			_touchingGround = false;
			return;
		}

		_touchingGround = false;

		if (InFlight || _turnAgainst)
		{
			_rb.MoveRotation(Quaternion.Normalize(_smoothedRot));
		}
		_turnAgainst = false;
	}

	// Boosts thrust with distance from the nearest surface, and brakes automatically when the ship is closing on
	// that body faster than it could stop with the (shrinking) thrust available on the way in
	/// Body whose surface is closest to a point, and the distance to that surface
	public static CelestialBody NearestSurface(Vector3 position, out float surfaceDistance)
	{
		CelestialBody nearest = null;
		surfaceDistance = float.MaxValue;
		foreach (CelestialBody body in GameWorld.Current.Bodies)
		{
			float dst = (body.Position - position).magnitude - body.radius;
			if (dst < surfaceDistance)
			{
				surfaceDistance = dst;
				nearest = body;
			}
		}

		return nearest;
	}

	/// Cruise thrust multiplier at a point: 1 near a surface, ramping up to the maximum in deep space
	public float CruiseMultiplierAt(Vector3 position)
	{
		NearestSurface(position, out float surfaceDistance);
		return Mathf.Clamp(surfaceDistance / cruiseRampDistance, 1, cruiseMaxMultiplier);
	}

	private Vector3 ApplyCruise(Vector3 thrust)
	{
		CelestialBody nearest = NearestSurface(_rb.position, out float nearestSurfaceDst);
		if (nearest == null)
		{
			return thrust;
		}

		_cruiseMultiplier = Mathf.Clamp(nearestSurfaceDst / cruiseRampDistance, 1, cruiseMaxMultiplier);

		Vector3 relativeVelocity = _rb.linearVelocity - nearest.Velocity;
		Vector3 dirToBody = (nearest.Position - _rb.position).normalized;
		float closingSpeed = Vector3.Dot(relativeVelocity, dirToBody);
		float available = thrustStrength * _cruiseMultiplier;

		// Deceleration needed to stop within the safe fraction of the remaining distance
		float stoppingDistance = Mathf.Max(1, nearestSurfaceDst * cruiseBrakeMargin);
		float required = closingSpeed > 0 ? closingSpeed * closingSpeed / (2 * stoppingDistance) : 0;

		// Hysteresis: start braking at half the available thrust (the boost shrinks on the way in),
		// only release once the approach is nearly neutralised, so braking does not chatter on and off
		if (!_cruiseBraking && required > available * 0.5f)
		{
			_cruiseBraking = true;
		}
		else if (_cruiseBraking && required < available * 0.05f)
		{
			_cruiseBraking = false;
		}

		if (_cruiseBraking)
		{
			_brakeLabelHoldUntil = Time.unscaledTime + 0.75f;
			// Brake proportionally, with a little headroom, rather than slamming on full thrust
			float braking = Mathf.Min(required * 1.2f, available);
			return -relativeVelocity.normalized * braking;
		}

		return thrust * _cruiseMultiplier;
	}

	// For the HUD
	public bool CruiseEngaged => _cruiseEngaged && _shipIsPiloted;
	public float CruiseMultiplier => _cruiseMultiplier;
	public bool CruiseBraking => _cruiseBraking || Time.unscaledTime < _brakeLabelHoldUntil;
	/// The pilot's thrust keys, or forward while the burn autopilot fires (AutoFiring), for the engine's sound and the HUD
	public Vector3 ThrusterInput => _thrusterInput == Vector3.zero && AutoFiring ? Vector3.forward : _thrusterInput;

	/// The burn autopilot (NavAutopilot) is firing the main thrusters: it applies the thrust itself, this only tells
	/// the sounds and the HUD. Not thrust input (HasThrustInput), which is the pilot's own
	public bool AutoFiring { get; set; }

	/// For the burn autopilot: holds the ship at this orientation from now on, as if the pilot had steered it there
	/// (the ship's turning isn't Newtonian, so it simply turns, and stays turned until steered again)
	public void HoldRotation(Quaternion rotation)
	{
		_targetRot = rotation;
		_smoothedRot = rotation;
	}

	/// Moves the parked (kinematic) ship to its held place for this physics step. A kinematic target is where the body
	/// will be at the end of the step, so it aims for where the ground will be then (the ground's pose here is its
	/// pose at the start of the step; at orbital speed, metres behind)
	private void HoldPose()
	{
		float dt = Time.fixedDeltaTime;
		Vector3 now = _parkedOn.ToWorld(_parkedLocalPos);
		Vector3 w = _parkedOn.AngularVelocity;
		Quaternion turn = Quaternion.AngleAxis(w.magnitude * Mathf.Rad2Deg * dt, w);
		// Following, the hold moves on in its frame too (the pilot's velocity); parked or anchored, it doesn't
		Vector3 own = Following ? _parkedOn.PhysicsRotation * _followVelocity : Vector3.zero;
		HoldTarget = now + (_parkedOn.VelocityAt(now) + own) * dt;
		_rb.MovePosition(HoldTarget);
		HoldTargetRotation = turn * _parkedOn.PhysicsRotation * _parkedLocalRot;
		_rb.MoveRotation(HoldTargetRotation);
		_targetRot = _rb.rotation;
		_smoothedRot = _rb.rotation;
	}

	/// Back to a free (dynamic) body, moving with the ground it was parked on
	public void Unpark()
	{
		_flight.DispatchEvent(ShipFlight.Release);
	}

	/// The flight machine's Held state entered (ShipFlight): kinematic, so the physics engine knows how its surfaces move
	internal void OnHeld()
	{
		_rb.isKinematic = true;
	}

	/// The flight machine's take-off (Resting to Flying): the door shuts itself, so an open door means the ship is
	/// parked or docked (ShipCabin asks what's outside only once a second)
	internal void ShutDoorOnTakeOff()
	{
		_hatchOpen = false;
	}

	/// The flight machine's Landed state entered: held where it settled, in the ground's own frame
	internal void OnLanded()
	{
		_parkedOn = _settleGround;
		_parkedLocalPos = _parkedOn.ToLocal(_rb.position);
		_parkedLocalRot = Quaternion.Inverse(_parkedOn.PhysicsRotation) * _rb.rotation;
	}

	/// The flight machine's Held state left: a free body again, moving with the frame it was held in
	internal void OnReleased()
	{
		if (_destroying)
		{
			return;
		}
		_settledFor = 0;
		_stuckFor = 0;
		_rb.isKinematic = false;
		_rb.linearVelocity = _parkedOn.VelocityAt(_rb.worldCenterOfMass);
		_rb.angularVelocity = _parkedOn.AngularVelocity;
	}

	/// Tells the flight machine a fact it reads, only when it changes (a context write boxes the value)
	private void SetFlag(HFSMOpus.Context.ContextKey<bool> key, ref bool current, bool value)
	{
		if (value == current)
		{
			return;
		}
		current = value;
		_flight.Context.Set(key, value);
	}

	/// Held by an airlock's collar: parked where it is in a turning frame (a station's), kinematic and carried round
	/// with it, exactly as parking on turning ground does, until Release, thrust or a teleport lets go. The ship's
	/// skids needn't touch anything
	public void Anchor(IRotatingFrame frame)
	{
		if (frame == null)
		{
			return;
		}
		_cruiseEngaged = false;
		_parkedOn = frame;
		_parkedLocalPos = frame.ToLocal(_rb.position);
		_parkedLocalRot = Quaternion.Inverse(frame.PhysicsRotation) * _rb.rotation;
		// Free or landed to Anchored (kinematic on entering Held); already anchored, only the hold moves
		_flight.DispatchEvent(ShipFlight.Anchor);
		// Anchored from another script's physics step, after this one's own: without moving it now, the ship would
		// sit still for one step while the station went on (metres, at orbital speed) and snap back the next
		HoldPose();
	}

	/// Moves the anchored ship's hold, in the frame's own space (the collar drawing the ship in onto the port). The
	/// move for this step is issued at once, so the hold never trails the collar by a step
	public void SetAnchorPose(Vector3 localPosition, Quaternion localRotation)
	{
		if (!IsAnchored)
		{
			return;
		}
		_parkedLocalPos = localPosition;
		_parkedLocalRot = localRotation;
		HoldPose();
	}

	/// Let go by the collar: a free ship again, moving with the station
	public void Release()
	{
		if (IsAnchored)
		{
			Unpark();
		}
	}

	/// Held by an airlock's collar (see Anchor)
	public bool IsAnchored => _anchoredState.Status == StateStatus.Active;

	/// Multiplayer: this copy of the ship follows the pilot's, sent from their machine (CrewShip). It's held in a
	/// frame (the body it's near), kinematic, exactly as parking holds it, at the pilot's pose each step and moving
	/// with the pilot's velocity in that frame, so astronauts stand and walk on it as on a parked ship. The flight
	/// controls do nothing here
	public bool IsFollowing => Following;

	/// Where the hold moves the hull by the end of this physics step (for carrying a crewmate aboard rigidly: CrewShip)
	public Vector3 HoldTarget { get; private set; }

	public Quaternion HoldTargetRotation { get; private set; }

	/// Puts the hold at the pilot's pose for this step: position, rotation and velocity in the frame's own space.
	/// True when that was too far from where the ship was to glide there (the first follow, from this machine's own
	/// orbit, or a correction of more than 3 m): it jumped, and anyone standing in it must be carried (CrewShip does)
	public bool Follow(IRotatingFrame frame, Vector3 localPosition, Quaternion localRotation, Vector3 localVelocity, Vector3 localSpin = default)
	{
		if (frame == null)
		{
			return false;
		}
		Vector3 target = frame.ToWorld(localPosition);
		bool jumped = !Following || _parkedOn != frame || (target - _rb.position).magnitude > 3;
		if (!Following || _parkedOn != frame)
		{
			_cruiseEngaged = false;
			_thrusterInput = Vector3.zero;
			_parkedOn = frame;
			// To Following (kinematic on entering Held); already following, only the frame changed
			_flight.DispatchEvent(ShipFlight.Follow);
		}

		_parkedLocalPos = localPosition;
		_parkedLocalRot = localRotation;
		_followVelocity = localVelocity;
		_followSpin = jumped ? Vector3.zero : localSpin;
		if (jumped)
		{
			Quaternion rotation = frame.PhysicsRotation * localRotation;
			_rb.position = target;
			_rb.rotation = rotation;
			transform.SetPositionAndRotation(target, rotation);
			Physics.SyncTransforms();
		}

		HoldPose();
		return jumped;
	}

	/// Flying free again (the pilot left): coasting on with the velocity it was following at
	public void StopFollowing()
	{
		if (!Following)
		{
			return;
		}
		Vector3 velocity = Velocity;
		Unpark();
		_rb.linearVelocity = velocity;
	}

	/// The frame the anchored (or parked) ship is held in
	public IRotatingFrame ParkedOn => Parked ? _parkedOn : null;

	/// A turning frame to steer in (an airlock's station while lining up with it): the ship's held heading turns with
	/// it. Set by ShipDocking; a spinning habitat the ship is inside takes precedence
	public IRotatingFrame SteerFrame { get; set; }

	/// The iris door's centre in the ship's own space (unscaled, for the physics pose: rb.position + rb.rotation * it)
	public bool TryGetDoorLocal(out Vector3 local)
	{
		Transform door = DoorTransform;
		local = door ? Vector3.Scale(transform.InverseTransformPoint(door.position), transform.lossyScale) : Vector3.zero;
		return door;
	}

	/// The docking view: the pilot's camera moves to the tail, just aft of the iris door, looking aft, and the controls
	/// turn round to match (see HandleMovement) and go gentle. Only while piloting
	public bool AftView => _aftView;

	public void SetAftView(bool on)
	{
		if (!_shipIsPiloted || !_pilot || !camViewPoint)
		{
			on = false;
		}
		if (on == _aftView)
		{
			return;
		}
		if (on && !AftViewPoint())
		{
			return;
		}
		_aftView = on;
		if (!_pilot)
		{
			return;
		}
		Transform cam = _pilot.Camera.transform;
		cam.parent = on ? _aftViewPoint : camViewPoint;
		cam.localPosition = Vector3.zero;
		cam.localRotation = Quaternion.identity;
	}

	private Transform AftViewPoint()
	{
		if (_aftViewPoint)
		{
			return _aftViewPoint;
		}
		Transform door = DoorTransform;
		if (!door)
		{
			return null;
		}
		_aftViewPoint = new GameObject("Docking View Point").transform;
		_aftViewPoint.SetParent(transform, false);
		_aftViewPoint.localPosition = transform.InverseTransformPoint(door.position) + Vector3.back * aftViewBehindDoor;
		_aftViewPoint.localRotation = Quaternion.LookRotation(Vector3.back, Vector3.up);
		return _aftViewPoint;
	}

	/// Velocity of the ship's hull at a point: carried round by the ground while parked (a kinematic rigidbody doesn't
	/// report the velocity it is moved with), else the rigidbody's own
	public Vector3 VelocityAt(Vector3 point)
	{
		if (!Parked)
		{
			return _rb.GetPointVelocity(point);
		}
		Vector3 carried = _parkedOn.VelocityAt(point);
		if (!Following)
		{
			return carried;
		}
		// The pilot turning the ship sweeps the cabin's walls round its centre: that's motion too
		return carried + _parkedOn.PhysicsRotation * (_followVelocity + Vector3.Cross(_followSpin, Quaternion.Inverse(_parkedOn.PhysicsRotation) * (point - _rb.position)));
	}

	/// Velocity of the ship as a whole (its centre of mass)
	public Vector3 Velocity => VelocityAt(_rb.worldCenterOfMass);

	/// Moves the ship instantly: rigidbody and transform together (so the physics step doesn't restore the old
	/// transform), with the given velocity and orientation. Cruise is switched off.
	public void TeleportTo(Vector3 position, Vector3 velocity, Quaternion rotation)
	{
		// A jump for the cells' loaders, whoever is aboard: their speed starts again (docs/cell-loading-plan.md)
		Layout.CellLoader.JumpedEverywhere();
		Unpark();
		_rb.position = position;
		_rb.rotation = rotation;
		transform.SetPositionAndRotation(position, rotation);
		Physics.SyncTransforms();
		_rb.linearVelocity = velocity;
		_rb.angularVelocity = Vector3.zero;
		_targetRot = rotation;
		_smoothedRot = rotation;
		_cruiseEngaged = false;
		// Moved away, it touches nothing it touched. The physics engine never reports leaving the ground for a teleport,
		// and a planet's terrain is too big for the stale-contact check (its bounds always hold the ship), so a jump off
		// the ground left the ship thinking it was still on it, holding its heading: no steering (Majeric, 2026-10-06)
		_touching.Clear();
		_lastContact.Clear();
		_touchingGround = false;
	}

	private void TeleportToBody(CelestialBody body)
	{
		Unpark();
		_rb.linearVelocity = body.Velocity;
		Vector3 normalized = (transform.position - body.transform.position).normalized;
		_rb.MovePosition(body.transform.position + normalized * (body.radius * 2));
	}

	private int GetInputAxis(KeyCode negativeAxis, KeyCode positiveAxis)
	{
		int axis = 0;
		if (Input.GetKey(positiveAxis))
		{
			axis++;
		}

		if (Input.GetKey(negativeAxis))
		{
			axis--;
		}

		return axis;
	}

	private void HandleCheats()
	{
		if (Universe.cheatsEnabled && DebugTools.Enabled)
		{
			if (Input.GetKeyDown(KeyCode.Return) && IsPiloted && Time.timeScale != 0)
			{
				CelestialBody locked = Hud.Instance ? Hud.Instance.LockedBody : null;
				if (locked)
				{
					TeleportToBody(locked);
				}
			}
		}
	}

	private void InitRigidbody()
	{
		_rb = GetComponent<Rigidbody>();
		_rb.interpolation = RigidbodyInterpolation.Interpolate;
		_rb.useGravity = false;
		_rb.isKinematic = false;
		_rb.centerOfMass = Vector3.zero;
		_rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
	}

	public void ToggleHatch()
	{
		_hatchOpen = !_hatchOpen;
	}

	public void TogglePiloting()
	{
		if (SeatChangedThisFrame)
		{
			return;
		}
		if (_shipIsPiloted)
		{
			StopPilotingShip();
		}
		else
		{
			PilotShip();
		}
	}

	public void PilotShip()
	{
		// One player at a time in the pilot's seat (multiplayer)
		if (_station || CrewSync.SeatHolder(0) != null)
		{
			return;
		}
		if (!_pilot)
		{
			_pilot = GameWorld.CurrentOrScene.ActivePlayer;
		}
		// Nobody on foot to sit down: the astronaut is seated in another craft (the game starts in the shuttle's seat), and
		// this ship has never had them (it threw here)
		if (!_pilot)
		{
			return;
		}
		_seatChangedFrame = Time.frameCount;
		_shipIsPiloted = true;
		if (GameWorld.Current != null)
		{
			GameWorld.Current.LastFlown = this;
		}
		_pilot.Camera.transform.parent = camViewPoint;
		_pilot.Camera.transform.localPosition = Vector3.zero;
		_pilot.Camera.transform.localRotation = Quaternion.identity;
		_pilot.gameObject.SetActive(false);
		// Only the flight controls' zone (which stands the pilot up) still hears F, even when the seat was taken by
		// looking at its chair from outside the zone (as SitAt does for a station's: without it F went nowhere and the
		// pilot couldn't leave, Majeric 2026-10-06)
		ForgetZones(z => z is ShipStation or DoorButton);
		if (flightControls)
		{
			flightControls.ForcePlayerInInteractionZone();
		}
		_hatchOpen = false;
		if (window)
		{
			window.SetActive(false);
		}
	}

	private void StopPilotingShip()
	{
		_seatChangedFrame = Time.frameCount;
		// Back from the docking view first: the camera goes to the astronaut from wherever it is
		SetAftView(false);
		SteerFrame = null;
		_shipIsPiloted = false;
		StandUp(pilotSeatPoint, false);
		if (window)
		{
			window.SetActive(true);
		}
	}

	/// Sits the astronaut at one of the other stations: the camera goes to the seat point (facing the console) and the
	/// astronaut is switched off, as when piloting; the ship is not flown from there
	public void SitAt(ShipStation station)
	{
		if (_shipIsPiloted || _station || !station || !station.seatPoint || SeatChangedThisFrame)
		{
			return;
		}
		if (!_pilot)
		{
			_pilot = GameWorld.CurrentOrScene.ActivePlayer;
		}
		// (as PilotShip: nobody on foot to sit down)
		if (!_pilot)
		{
			return;
		}
		_seatChangedFrame = Time.frameCount;
		_station = station;
		_pilot.Camera.transform.parent = station.seatPoint;
		_pilot.Camera.transform.localPosition = Vector3.zero;
		_pilot.Camera.transform.localRotation = Quaternion.identity;
		_pilot.gameObject.SetActive(false);
		// Only this seat's zone (which stands the astronaut up) still hears F
		ForgetZones(z => z != station);
		station.ForcePlayerInInteractionZone();
	}

	/// The air's pull towards the ground's speed (airDamping): none while held kinematic (parked, anchored, following)
	private Vector3 AirDrag()
	{
		if (_rb.isKinematic || airDamping <= 0)
		{
			return Vector3.zero;
		}
		float pressure = Surroundings.AirPressure(_rb.position, out Vector3 ground);
		if (pressure <= 0)
		{
			return Vector3.zero;
		}
		return -(_rb.linearVelocity - ground) * Mathf.Min(airDamping * pressure, maxAirDamping);
	}

	/// Seated or flying, keys 1-4 move the astronaut straight to another seat, without standing up: the pilot's (1), the
	/// telescope (2), navigation (3) or engineering (4), so one player can work every station (Majeric, 2026-10-03).
	/// A seat another player holds isn't taken
	public void MoveToSeat(int seat)
	{
		if (SeatChangedThisFrame || !(_shipIsPiloted || _station))
		{
			return;
		}
		ShipStation station = seat > 0 ? System.Array.Find(GetComponentsInChildren<ShipStation>(true), s => CrewSync.SeatOf(s) == seat) : null;
		if (seat > 0 && !station)
		{
			return;
		}
		if (seat == 0 ? _shipIsPiloted : _station == station)
		{
			return;
		}
		string holder = CrewSync.SeatHolder(seat);
		if (holder != null)
		{
			GameUI.DisplayInteractionInfo($"{holder} is in that seat");
			return;
		}

		// Out of the old seat without standing up (the astronaut stays switched off), then into the new one
		if (_shipIsPiloted)
		{
			SetAftView(false);
			SteerFrame = null;
			_shipIsPiloted = false;
			if (window)
			{
				window.SetActive(true);
			}
		}

		_station = null;
		_seatChangedFrame = -1;
		if (seat == 0)
		{
			PilotShip();
			// Its zone stands the pilot up with F: the astronaut never walked into it
			if (flightControls)
			{
				flightControls.ForcePlayerInInteractionZone();
			}
		}
		else
		{
			SitAt(station);
		}
	}

	/// Stands the astronaut up from a station's seat, behind it
	public void LeaveSeat()
	{
		if (!_station)
		{
			return;
		}
		_seatChangedFrame = Time.frameCount;
		ShipStation station = _station;
		_station = null;
		StandUp(station.seatPoint, true);
	}

	/// Clears the cabin's zones' belief that the astronaut is in them (see Interactable.ForgetPlayer)
	private void ForgetZones(System.Func<Interactable, bool> which)
	{
		foreach (Interactable zone in GetComponentsInChildren<Interactable>(true))
		{
			if (which(zone))
			{
				zone.ForgetPlayer();
			}
		}
	}

	/// The station the astronaut is seated at, if any (not the pilot's seat)
	public ShipStation SeatedAt => _station;

	/// Puts the astronaut back on their feet behind a seat. Facing the seat's way if alongSeat (a side station's seat
	/// faces its console, so behind it is the aisle), else the ship's (the pilot's seat).
	/// How far clear of everything standing up puts the astronaut's capsule (m)
	private const float StandUpMargin = 0.05f;

	private void StandUp(Transform seat, bool alongSeat)
	{
		// Place the astronaut from the ship's physics pose, not its transform. The transform is interpolated and trails
		// the physics pose by up to one physics step, which at the ship's speed through the solar system is further
		// than the length of the cabin, so the astronaut appeared outside the ship.
		Vector3 seatLocalPos = transform.InverseTransformPoint(seat.position);
		Quaternion seatLocalRot = Quaternion.Inverse(transform.rotation) * seat.rotation;
		Vector3 seatPos = _rb.position + _rb.rotation * Vector3.Scale(seatLocalPos, transform.lossyScale);
		Quaternion seatRot = _rb.rotation * seatLocalRot;

		// The seat is tucked into the console, so standing up there would put the astronaut inside it (and the physics
		// engine would shove them into a corner). Step back from the seat to the first spot the capsule fits, facing
		// forward. Checked before the astronaut is switched on, so their own collider isn't in the way.
		Vector3 up = _rb.rotation * Vector3.up;
		Vector3 forward = alongSeat ? Vector3.ProjectOnPlane(seatRot * Vector3.forward, up).normalized : _rb.rotation * Vector3.forward;
		Vector3 back = -forward;
		CapsuleCollider capsule = _pilot.GetComponent<CapsuleCollider>();
		float halfLine = Mathf.Max(0, capsule.height * 0.5f - capsule.radius);
		// The seat's point is the seated eye, not where a standing body's middle is: in the Small Shuttle it put the head
		// into the roof and the astronaut stuck there (Majeric, 2026-12-03: "a collision with geometry near the seat").
		// Stand on the floor under the seat instead.
		if (Physics.SphereCast(seatPos, capsule.radius, -up, out RaycastHit floorHit, 3f, ~0, QueryTriggerInteraction.Ignore) && floorHit.distance > halfLine + StandUpMargin)
		{
			seatPos -= up * (floorHit.distance - halfLine - StandUpMargin);
		}
		for (float step = 0f; step <= 4f; step += 0.1f)
		{
			Vector3 centre = seatPos + back * step;
			// (with a few centimetres to spare: in the half-size cabin the first free spot could be a centimetre from the
			// chairs, and the contact shoved the astronaut off at over a metre a second, 2026-10-06)
			if (!Physics.CheckCapsule(centre + up * halfLine, centre - up * halfLine, capsule.radius + StandUpMargin, ~0, QueryTriggerInteraction.Ignore))
			{
				seatPos = centre;
				break;
			}
		}

		seatRot = Quaternion.LookRotation(forward, up);
		_pilot.transform.SetPositionAndRotation(seatPos, seatRot);
		ForgetZones(_ => true);
		_pilot.gameObject.SetActive(true);
		_pilot.Rigidbody.position = seatPos;
		_pilot.Rigidbody.rotation = seatRot;
		_pilot.Rigidbody.linearVelocity = VelocityAt(seatPos);
		_pilot.ExitFromSpaceship(_rb);
	}

	private void OnCollisionEnter(Collision other)
	{
		if (groundedMask == (groundedMask | (1 << other.gameObject.layer)))
		{
			if (!other.collider)
			{
				return;
			}
			_touching.TryGetValue(other.collider, out int n);
			_touching[other.collider] = n + 1;
			_lastContact[other.collider] = Time.fixedTime;
		}
	}

	private void OnCollisionStay(Collision other)
	{
		if (groundedMask != (groundedMask | (1 << other.gameObject.layer)))
		{
			return;
		}
		if (other.collider)
		{
			_lastContact[other.collider] = Time.fixedTime;
		}

		// Only real contact counts. With speculative collision detection the physics engine also reports contacts
		// that the ship could reach within one step at its current speed, which near a fast-moving station is metres
		for (int i = 0; i < other.contactCount; i++)
		{
			if (other.GetContact(i).separation < 0.05f)
			{
				// (resting: any real contact pushing up along the ship's up)
				for (int k = 0; k < other.contactCount; k++)
				{
					ContactPoint c = other.GetContact(k);
					if (c.separation < 0.05f && Vector3.Dot(c.normal, transform.up) > 0.6f)
					{
						_restedAt = Time.fixedTime;
						break;
					}
				}
				_touchingGround = true;
				_groundBody = other.collider.GetComponentInParent<CelestialBody>();
				// Only contacts roughly facing up count as ground to level on, not a pad's rim, a wall or a person
				for (int k = 0; k < other.contactCount; k++)
				{
					Vector3 normal = other.GetContact(k).normal;
					if (Vector3.Dot(normal, transform.up) > 0.6f)
					{
						_groundNormalSum += normal;
					}
				}
				return;
			}
		}
	}

	private void OnCollisionExit(Collision other)
	{
		if (groundedMask == (groundedMask | (1 << other.gameObject.layer)))
		{
			if (other.collider && _touching.TryGetValue(other.collider, out int n))
			{
				if (n <= 1)
				{
					_touching.Remove(other.collider);
				}
				else
				{
					_touching[other.collider] = n - 1;
				}
			}
		}
	}

	private void ForgetStaleTouches()
	{
		if (_touching.Count == 0)
		{
			return;
		}
		_untouched.Clear();
		foreach (Collider c in _touching.Keys)
		{
			// (a touch that has gone quiet too, unless the ship is held still or resting: parked (kinematic) or asleep,
			// the physics engine reports no contacts at all)
			bool quiet = !_rb.isKinematic && !_rb.IsSleeping() && (!_lastContact.TryGetValue(c, out float last) || Time.fixedTime - last > QuietTouch);
			if (!c || !c.enabled || !c.gameObject.activeInHierarchy || c.bounds.SqrDistance(_rb.position) > _reach * _reach || quiet)
			{
				_untouched.Add(c);
			}
		}

		foreach (Collider c in _untouched)
		{
			_touching.Remove(c);
			_lastContact.Remove(c);
		}
	}

	public void SetVelocity(Vector3 velocity)
	{
		Unpark();
		_rb.linearVelocity = velocity;
	}

	public bool ShowHUD => _shipIsPiloted;

	public bool HatchOpen => _hatchOpen;

	/// Where the outside gets in: the iris door, or the old ship's hatch
	public Transform DoorTransform => door ? door.transform : hatch;

	/// Settled on its skids and carried by the ground (kinematic); the ladder only comes out then
	public bool IsParked => Parked;

	/// Free and off the ground: not resting on it, landed, docked or following (the nav ball's flight markers mean
	/// something only then)
	public bool IsFlying => _flyingState.Status == StateStatus.Active;

	/// The afterburner is lit (see afterburner)
	public bool Afterburning => _afterburning;
	private bool _afterburning;

	/// How many colliders the ship believes it's touching (it doesn't steer while it touches any), for the tests
	public int Touching => _touching.Count;

	/// What it believes it touches, for the tests' reports
	public string TouchingNames => string.Join(", ", System.Linq.Enumerable.Select(_touching.Keys, c => c ? c.name + " of " + c.transform.root.name : "(gone)"));

	private float _lastSlide, _lastRock;

	/// For the physics tests: why the ship hasn't parked (on ground or not, sliding and rocking against it, how far
	/// off level, and how long it has been quiet)
	public string ParkingReport => $"on ground {_touchingGround}, slide {_lastSlide:F2} m/s, rock {_lastRock:F3} rad/s, off level {_offLevel * Mathf.Rad2Deg:F1} deg (smoothed {_offLevelSmooth * Mathf.Rad2Deg:F2}, quiet since {_quietOffLevel * Mathf.Rad2Deg:F2}), settled {_settledFor:F1} s, stuck {_stuckFor:F1} s, thrust {_thrusterInput != Vector3.zero}, kinematic {_rb.isKinematic}";

	/// For the engineering station: the air's drag on the ship now (m/s²)
	public float AirDragNow => AirDrag().magnitude;

	public bool IsPiloted => _shipIsPiloted;

	public bool HasThrustInput => _thrusterInput != Vector3.zero;

	// For the autopilot: steer the ship's orientation, and hand the drive over from the cruise controls
	public void SetTargetRotation(Quaternion rotation)
	{
		_targetRot = rotation;
	}

	public void DisengageCruise()
	{
		_cruiseEngaged = false;
	}

	public Rigidbody Rigidbody => _rb;
}
