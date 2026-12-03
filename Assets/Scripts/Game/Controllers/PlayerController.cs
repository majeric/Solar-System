using UnityEngine;

public class PlayerController : GravityObject
{
	// Animator parameters: hashed with Animator.StringToHash (a Shader.PropertyToID id, which the code cleanup
	// (6c9c16b) put here, is another number: the animators silently ignored it)
	private static readonly int GroundedId = Animator.StringToHash("Grounded");
	private static readonly int SpeedId = Animator.StringToHash("Speed");

	// Exposed variables
	[Header("Movement settings")] public float walkSpeed = 8;
	public float runSpeed = 14;
	public float jumpForce = 20;
	public float vSmoothTime = 0.1f;
	public float airSmoothTime = 0.5f;
	[Tooltip("Speed, in m/s, at which a walking astronaut is pressed onto the ground, so walking down slopes and over crests doesn't launch them")]
	public float groundPush = 0.5f;
	[Tooltip("Steepest slope, in degrees, that counts as ground. Anything steeper is a wall: walking into it stops, it can't be climbed")]
	public float maxSlopeAngle = 50;
	[Tooltip("Highest ledge, in metres above the feet, that walking steps up onto (a kerb, the landing pad's lip)")]
	public float stepHeight = 0.6f;
	[Tooltip("How quickly the astronaut can change speed while in the air or swimming, in m/s²")]
	public float airAcceleration = 10;

	[Tooltip("How fast the astronaut climbs the ship's ladder, in m/s")]
	public float climbSpeed = 2.5f;

	public float jetpackForce = 10;
	public float jetpackDuration = 2;
	public float jetpackRefuelTime = 2;
	public float jetpackRefuelDelay = 2;
	[Tooltip("Floating free (in space, far from any ground), the jetpack steers up to this speed (m/s)")]
	public float jetpackSpeed = 5;
	[Tooltip("... and this fast with Shift")]
	public float jetpackShiftSpeed = 10;
	[Tooltip("In the ship's cabin, the jetpack steers up to this speed: the speeds outside threw the astronaut across a " +
	         "7 m cabin at 10-20 m/s (Majeric, 2026-10-03)")]
	public float cabinJetpackSpeed = 2;
	[Tooltip("... and this fast with Shift")]
	public float cabinJetpackShiftSpeed = 4;
	[Tooltip("In the cabin, the jetpack's push (and its steering acceleration) is this share of its strength outside")]
	[Range(0.05f, 1)] public float cabinThrustShare = 0.25f;

	[Header("Floating in space")]
	[Tooltip("Degrees per second of roll with Q and E while floating free")]
	public float rollSpeed = 60;
	[Tooltip("Height above the nearest surface beyond which the astronaut floats free: no auto-righting, and Q/E roll")]
	public float freeFloatHeight = 50;
	[Tooltip("How quickly the astronaut turns upright again when coming back near a surface")]
	public float uprightSpeed = 2;

	[Header("Magnetic boots")]
	[Tooltip("Walking pace on the boots, in m/s: a slow clomp, and Shift is no faster")]
	public float bootSpeed = 3;
	[Tooltip("How near the soles must come to a built surface, feet towards it, for the boots to take hold (m)")]
	public float bootReach = 0.5f;
	[Tooltip("Degrees per second the astronaut turns onto a new surface: a wall walked into, an edge walked over")]
	public float bootTurnSpeed = 180;
	[Tooltip("Speed of the push off the surface with Space, in m/s")]
	public float bootPushOff = 2;

	[Header("Swimming")]
	[Tooltip("Swimming speed, in metres per second")]
	public float swimSpeed = 4;
	[Tooltip("Depth below the water's surface (measured at the player's origin) beyond which the astronaut swims rather than walks")]
	public float swimDepth = 1.2f;

	[Header("Mouse settings")] public float mouseSensitivityMultiplier = 1;
	public float maxMouseSmoothTime = 0.3f;
	public Vector2 pitchMinMax = new(-40, 85);
	public InputSettings inputSettings;

	[Header("Other")] public float mass = 70;
	public LayerMask walkableMask;
	public Transform feet;

	// Private
	private Rigidbody _rb;
	//private Ship spaceship;

	private float _yaw;
	private float _pitch;
	private float _smoothYaw;
	private float _smoothPitch;

	private float _smoothYawOld;

	private float _yawSmoothV;
	private float _pitchSmoothV;

	private Vector3 _targetVelocity;
	private Vector3 _cameraLocalPos;
	private Vector3 _smoothVelocity;
	private Vector3 _smoothVRef;

	private bool _isGrounded;
	/// In a ship's cabin in space (InFreeFallingCabin): no standing, whatever the feet touch (Majeric, 2026-10-03: "When
	/// in space, I shouldn't be in grounded mode")
	private bool _weightless;
	private Vector3 _groundNormal = Vector3.up;
	private float _lastFootContactTime = -1;
	private Vector3 _footContactNormal;
	private Rigidbody _footContactBody;
	private CapsuleCollider _capsule;
	private bool _wasGrounded;
	private float _lastJumpTime = -1;
	// The bodies' pull this step, and the gravity felt along down on the ground stood on (that pull less the ground's
	// own acceleration, smoothed): high on the space elevator a turning planet's spin cancels most of its pull, so a
	// step-up timed for 10 m/s² flew the astronaut up into the doorway's roof (2026-10-08)
	private Vector3 _pull;
	private float _feltGravity = 10;
	private Object _groundBefore;
	private Vector3 _underBefore;

	// Steep surfaces touched in the last physics step (walls, and ledges low enough to step onto), from the collision
	// callbacks; used and cleared by the next FixedUpdate
	private const int MaxWallContacts = 16;
	private readonly Vector3[] _wallNormals = new Vector3[MaxWallContacts];
	private readonly Vector3[] _wallVelocities = new Vector3[MaxWallContacts];   // each wall's own velocity where touched
	// ... and what each wall belongs to, and where on it (in its own space): its velocity is read again when used, since
	// the one at the contact is a step old (a followed ship's hull changes speed by metres a second between steps)
	private readonly Rigidbody[] _wallBodies = new Rigidbody[MaxWallContacts];
	private readonly Vector3[] _wallPoints = new Vector3[MaxWallContacts];
	// ... and, for logStepFailures, the collider touched and how high over the feet
	private readonly Collider[] _wallColliders = new Collider[MaxWallContacts];
	private readonly float[] _wallHeights = new float[MaxWallContacts];
	// The vehicle last touched (the ship, a monorail car): floating in its cabin, speeds are measured against it, not
	// against the planet below, which moves at hundreds of metres a second relative to a ship in orbit
	private Rigidbody _vehicle;
	private float _footVehicleTime = -1;   // when a vehicle's floor was last among the feet's contacts
	private int _wallCount;
	// For the physics tests' reports: whether the last step was on the ground, in the air or swimming, and what it
	// measured its speed against
	[System.NonSerialized] public string debugMode;
	/// For the physics tests: the contacts recorded in the last step (collider, its normal against up, separation).
	/// Only written while TraceContacts is on: a string for every contact every step was garbage the editor's managed
	/// heap kept growing on (2026-10-09)
	[System.NonSerialized] public string debugContacts = "";

	/// Whether debugContacts is kept: the test suites turn it on (PhysicsTests.Run, NetworkTests.Run); a domain reload
	/// turns it off again
	public static bool TraceContacts;
	/// Logs each wall the astronaut walks into and isn't stepped over, and why, at most once a second per collider
	/// (Majeric, 2026-12-01: "add logging for the player for those types of step over collisions so we can check why
	/// they are failing")
	[Header("Debug")] public bool logStepFailures = true;
	private readonly System.Collections.Generic.Dictionary<Collider, float> _stepLogged = new System.Collections.Generic.Dictionary<Collider, float>();
	/// For the physics tests: a world-space direction to walk in, used instead of the keys while it is set
	[System.NonSerialized] public Vector3 scriptedWalk;
	/// For the physics tests: a roll to hold (1 as Q, -1 as E), used instead of the keys while it is set
	[System.NonSerialized] public float scriptedRoll;
	public bool FloatingFree => _floatingFree;
	/// The gravity felt along down on the ground stood on (m/s²), which step-ups are timed by
	public float FeltGravity => _feltGravity;
	private Object _debugGround;
	private string _debugGroundKind;
	public string debugGround => _debugGround ? _debugGroundKind + _debugGround.name : _debugGroundKind + "none";
	private bool _anchored;
	private Vector3 _anchorLocal;
	private bool _floatingFree;
	private bool _running;
	// The cabin of the vehicle last touched, found once per vehicle
	private Rigidbody _cabinOf;
	private ShipCabin _cabin;
	// Floating free, the mouse turns the whole body about the view's own axes (Majeric, 2026-10-03: walking's yaw and
	// clamped camera pitch made turning in zero g "nearly impossible", a gimbal lock). Gathered each frame, applied
	// each physics step
	private Vector2 _floatLook;
	private bool _wasFloating;
	private bool _swimming;

	// On the ship's ladder: held in front of its rails and moved along them by W and S (see ClimbLadder)
	private Climbable _ladder;
	private float _climbInput;
	private bool _mantling;
	private float _letGoTime = -1;

	// Magnetic boots (M): switched on, they take hold of any built surface the soles come near while there is no weight
	// (aboard the Ark's spine, Fair Weather's hub and dock, a ship falling freely, out on a hull), and the astronaut
	// walks it with its normal as up, onto walls and over edges (see UpdateBoots, BootWalk)
	private bool _bootsOn;
	private bool _bootsHeld;
	private bool _bootsPressed;   // M, latched in Update as Space is
	private Vector3 _bootNormal;
	private Rigidbody _bootBody;
	private bool _bootBodyMoves;
	private float _bootGap;
	private float _bootSeenTime;
	private float _bootReleaseTime = -1;
	private static readonly RaycastHit[] BootHits = new RaycastHit[8];
	// Everything but TransparentFX, Ignore Raycast, Water and UI: the ship and the stations aren't on the walkable layers
	private const int BootMask = ~((1 << 1) | (1 << 2) | (1 << 4) | (1 << 5));

	// Jetpack
	private bool _usingJetpack;
	private bool _spacePressed;   // latched in Update: GetKeyDown in FixedUpdate misses presses when frames outpace physics
	private bool _grabPressed;    // F, latched the same way: takes hold of and lets go of a ladder climbed by key
	private float _grabTime = -1;
	private string _ladderPrompt;
	private float _jetpackFuelPercent = 1;
	private float _lastJetpackUseTime;

	private CelestialBody _referenceBody;
	// The Ark's frame the astronaut is in (its ring, or its spine), if aboard, or Fair Weather's hub's (the habitat, or its
	// dock); and how strongly the ring's turning air draws a floating astronaut to its own speed (per second): settling
	// down a spoke at about 4 m/s at most
	private IRotatingFrame _arkFrame;
	private const float ArkAirDrag = 2.5f;

	private Camera _cam;
	private bool _readyToFlyShip;
	private bool _debugPlayerFrozen;
	private Animator _animator;

	private void OnDestroy()
	{
		if (GameWorld.Current != null && GameWorld.Current.Player == this)
		{
			GameWorld.Current.Player = null;
		}
	}

	private void Awake()
	{
		if (GameWorld.Current != null)
		{
			GameWorld.Current.Player = this;
		}
		_cam = GetComponentInChildren<Camera>();
		_cameraLocalPos = _cam.transform.localPosition;
		if (!_cam.GetComponent<SelfieCamera>())
		{
			_cam.gameObject.AddComponent<SelfieCamera>();
		}
		//spaceship = FindObjectOfType<Ship> ();
		InitRigidbody();

		_animator = GetComponentInChildren<Animator>();
		inputSettings.Begin();
	}

	private void InitRigidbody()
	{
		_rb = GetComponent<Rigidbody>();
		_rb.interpolation = RigidbodyInterpolation.Interpolate;
		_rb.useGravity = false;
		_rb.isKinematic = false;
		_rb.mass = mass;

		// Frictionless: the controller sets the walking velocity itself, and friction would only make the capsule cling
		// to walls it brushes against
		_capsule = GetComponent<CapsuleCollider>();
		// Its contacts where a planet's collider tiles meet are put right (no catching on the next tile's edge)
		CelestialBodyGenerator.SmoothSeamsFor(_capsule);
		_capsule.material = new PhysicsMaterial("Astronaut")
		{
			dynamicFriction = 0,
			staticFriction = 0,
			frictionCombine = PhysicsMaterialCombine.Minimum,
			bounceCombine = PhysicsMaterialCombine.Minimum
		};
	}

	private void Update()
	{
		if (Time.timeScale == 0)
		{
			return;
		}

		HandleInput();
		_spacePressed |= GameInput.Jump.WasPressedThisFrame();
		_grabPressed |= GameInput.Interact.WasPressedThisFrame();
		_bootsPressed |= GameInput.MagBoots.WasPressedThisFrame();

		// Refuel jetpack
		if (Time.time - _lastJetpackUseTime > jetpackRefuelDelay)
		{
			_jetpackFuelPercent = Mathf.Clamp01(_jetpackFuelPercent + Time.deltaTime / jetpackRefuelTime);
		}

		// Handle animations
		float currentSpeed = WalkVelocity.magnitude;
		float animationSpeedPercent = currentSpeed <= walkSpeed ? currentSpeed / walkSpeed / 2 : currentSpeed / runSpeed;
		_animator.SetBool(GroundedId, _isGrounded || _ladder || _bootsHeld);
		_animator.SetFloat(SpeedId, animationSpeedPercent);
	}

	private void HandleInput()
	{
		HandleEditorInput();

		// Look input: on the ground the body yaws and the camera pitches (limited); floating free the body turns freely
		float lookX = GameInput.Look.x * inputSettings.mouseSensitivity / 10 * mouseSensitivityMultiplier;
		float lookY = GameInput.Look.y * inputSettings.mouseSensitivity / 10 * mouseSensitivityMultiplier;
		if (_floatingFree)
		{
			_floatLook += new Vector2(lookX, lookY);
		}
		else
		{
			_yaw += lookX;
			_pitch -= lookY;
		}

		_pitch = Mathf.Clamp(_pitch, pitchMinMax.x, pitchMinMax.y);
		float mouseSmoothTime = Mathf.Lerp(0.01f, maxMouseSmoothTime, inputSettings.mouseSmoothing);
		_smoothPitch = Mathf.SmoothDampAngle(_smoothPitch, _pitch, ref _pitchSmoothV, mouseSmoothTime);
		_smoothYawOld = _smoothYaw;
		_smoothYaw = Mathf.SmoothDampAngle(_smoothYaw, _yaw, ref _yawSmoothV, mouseSmoothTime);

		// Movement input
		_isGrounded = IsGrounded();
		Vector3 input = new Vector3(GameInput.Axis(GameInput.Left, GameInput.Right), 0, GameInput.Axis(GameInput.Back, GameInput.Forward));
		_climbInput = input.z;
		if (scriptedWalk != Vector3.zero)
		{
			input = transform.InverseTransformDirection(scriptedWalk);
			input.y = 0;
		}

		_swimming = LiquidBody.DepthAt(_rb.position, out _) > swimDepth;
		if (_swimming)
		{
			// Swim where you're looking (so you can dive by looking down), Space to rise and left Ctrl to sink.
			// Floating and slowing down come from the water itself (LiquidBody).
			int vertical = GameInput.Axis(GameInput.Sink, GameInput.Jump);
			_targetVelocity = (_cam.transform.TransformDirection(input.normalized) + transform.up * vertical * 0.8f) * swimSpeed;
			_smoothVelocity = Vector3.SmoothDamp(_smoothVelocity, _targetVelocity, ref _smoothVRef, vSmoothTime);
			return;
		}

		bool running = GameInput.Run.IsPressed();
		_running = running;
		_targetVelocity = transform.TransformDirection(input.normalized) * (running ? runSpeed : walkSpeed);
		_smoothVelocity = Vector3.SmoothDamp(_smoothVelocity, _targetVelocity, ref _smoothVRef, _isGrounded || _bootsHeld ? vSmoothTime : airSmoothTime);
	}

	private void HandleMovement()
	{
		if (!_debugPlayerFrozen && Time.timeScale > 0)
		{
			if (_floatingFree)
			{
				// The camera's pitch goes into the body when floating starts; then the body turns about its own up and
				// right (the view's, since the camera is level in it), with no limit either way
				if (!_wasFloating)
				{
					StartFloating();
				}
				Quaternion turn = Quaternion.AngleAxis(_floatLook.x, Vector3.up) * Quaternion.AngleAxis(-_floatLook.y, Vector3.right);
				transform.rotation *= turn;
				_cam.transform.localRotation = Quaternion.identity;
			}
			else
			{
				_cam.transform.localEulerAngles = Vector3.right * _smoothPitch;
				transform.Rotate(Vector3.up * Mathf.DeltaAngle(_smoothYawOld, _smoothYaw), Space.Self);
			}

			_floatLook = Vector2.zero;

			// Roll (Q/E) around the view direction while floating free
			if (_floatingFree)
			{
				float roll = scriptedRoll != 0 ? scriptedRoll : GameInput.Axis(GameInput.FloatRollRight, GameInput.FloatRollLeft);
				if (roll != 0)
				{
					Quaternion rotation = Quaternion.AngleAxis(roll * rollSpeed * Time.fixedDeltaTime, _cam.transform.forward);
					transform.rotation = rotation * transform.rotation;
				}
			}
		}

		bool spacePressed = _spacePressed;
		_spacePressed = false;

		if (_swimming)
		{
			// No jumping, jetpack or sticking to the ground while swimming (Space swims up instead)
			_usingJetpack = false;
			return;
		}

		if (_ladder)
		{
			// Space lets go of the ladder with a hop away from it
			_usingJetpack = false;
			if (spacePressed)
			{
				LetGo(_ladder.VelocityAt(_rb.position) + _ladder.Outward * 2.5f + transform.up * 2);
			}
			return;
		}

		if (_bootsHeld)
		{
			// Space lets the boots go with a push off the surface; the jetpack is the next press
			_usingJetpack = false;
			if (spacePressed)
			{
				ReleaseBoots();
				_rb.AddForce(transform.up * bootPushOff, ForceMode.VelocityChange);
			}
			return;
		}

		if (_isGrounded)
		{
			if (spacePressed)
			{
				_rb.AddForce(transform.up * jumpForce, ForceMode.VelocityChange);
				_isGrounded = false;
				_lastJumpTime = Time.time;
			}
		}
		else
		{
			// Press (and hold) spacebar while above ground to engage jetpack
			if (spacePressed)
			{
				_usingJetpack = true;
			}
		}

		if (_usingJetpack && GameInput.Jump.IsPressed() && _jetpackFuelPercent > 0)
		{
			_lastJetpackUseTime = Time.time;
			_jetpackFuelPercent -= Time.deltaTime / jetpackDuration;
			_rb.AddForce(transform.up * jetpackForce * CabinShare, ForceMode.Acceleration);
		}
		else
		{
			_usingJetpack = false;
		}
	}

	/// The ground's normal where the feet's sphere cast met it. Meeting the edge of one of a planet's collider tiles
	/// (separate meshes, sharing no edges: CelestialBodyGenerator), a cast reports the edge's normal, tilted up to 20
	/// degrees off the ground, and walking along that tilted plane jolted the astronaut 2 m/s up at a seam; a ray down
	/// there gives the face's own
	private Vector3 FaceNormal(RaycastHit hit)
	{
		if (!CelestialBodyGenerator.IsTerrainTile(hit.collider))
		{
			return hit.normal;
		}
		Vector3 up = transform.up;
		return Physics.Raycast(hit.point + up * 0.2f, -up, out RaycastHit face, 0.5f, walkableMask, QueryTriggerInteraction.Ignore) &&
		       CelestialBodyGenerator.IsTerrainTile(face.collider) ? face.normal : hit.normal;
	}

	private bool IsGrounded()
	{
		// Sphere must not overlay terrain at origin otherwise no collision will be detected
		// so rayRadius should not be larger than controller's capsule collider radius
		const float rayRadius = .3f;
		const float groundedRayDst = .2f;
		bool grounded = false;

		if (_referenceBody && !_weightless && !_bootsHeld)
		{
			// Standing in a space elevator car, measured against the car: it climbs the ribbon at over a hundred metres a
			// second, which against the planet reads as a jump and would never let a rider stand
			Vector3 ground = _referenceBody.VelocityAt(_rb.position);
			if (_footContactBody && Time.time - _lastFootContactTime < 0.1f && _footContactBody.TryGetComponent(out ElevatorCar lift))
			{
				ground = lift.VelocityAt(_rb.position);
			}

			Vector3 relativeVelocity = _rb.linearVelocity - ground;
			// Don't cast ray down if player is jumping up from surface
			if (Vector3.Dot(relativeVelocity, transform.up) <= jumpForce * .5f)
			{
				RaycastHit hit;
				Vector3 rayOrigin = Bottom + transform.up * rayRadius;
				Vector3 rayDir = -transform.up;

				float minUp = Mathf.Cos(maxSlopeAngle * Mathf.Deg2Rad);
				bool cast = Physics.SphereCast(rayOrigin, rayRadius, rayDir, out hit, groundedRayDst, walkableMask, QueryTriggerInteraction.Ignore);
				Vector3 castNormal = cast ? FaceNormal(hit) : Vector3.zero;
				if (cast && Vector3.Dot(castNormal, transform.up) >= minUp)
				{
					grounded = true;
					_groundNormal = castNormal;
				}
				// Also standing if touching a flat enough surface underneath: perched on an edge (the ship's console), the
				// probe under the centre misses while the edge holds the side of the capsule up
				else if (Time.time - _lastFootContactTime < 0.1f)
				{
					grounded = true;
					_groundNormal = _footContactNormal;
				}
			}
		}

		return grounded;
	}

	private void FixedUpdate()
	{
		if (Time.timeScale == 0)
		{
			return;
		}

		HandleMovement();

		CelestialBody[] bodies = GameWorld.Current.Bodies;
		Vector3 gravityOfNearestBody = Vector3.zero;
		float nearestSurfaceDst = float.MaxValue;
		Vector3 applied = Vector3.zero;   // the accelerations added this step, for the ladder to hold against
		Vector3 pull = Vector3.zero;

		// Gravity
		foreach (CelestialBody body in bodies)
		{
			float sqrDst = (body.Position - _rb.position).sqrMagnitude;
			Vector3 forceDir = (body.Position - _rb.position).normalized;
			Vector3 acceleration = forceDir * (Universe.gravitationalConstant * Gravity.CraftScale) * body.Mass / sqrDst;
			_rb.AddForce(acceleration, ForceMode.Acceleration);
			applied += acceleration;
			pull += acceleration;

			float dstToSurface = Mathf.Sqrt(sqrDst) - body.radius;

			// Down is the body with the strongest pull, not the nearest surface: at the space elevator's dock the moon
			// passes within 16 km while Humble Abode's ground is 18 km down, and the astronaut leaving the docked shuttle's
			// seat was turned to stand towards the moon, with the planet's pull 23 times its (Majeric, 2026-12-01: "my
			// player's orientation is not correct. I should have gravity here docked"). On the moon's own ground its
			// pull is 14 times the planet's, so it still wins there
			if (acceleration.sqrMagnitude > gravityOfNearestBody.sqrMagnitude)
			{
				nearestSurfaceDst = dstToSurface;
				gravityOfNearestBody = acceleration;
				_referenceBody = body;
			}
		}

		_pull = pull;
		Vector3 liquid = LiquidBody.CalculateAcceleration(_rb.position, _rb.linearVelocity);
		_rb.AddForce(liquid, ForceMode.Acceleration);
		applied += liquid;

		// Inside a spinning habitat's ring, "down" is outwards from the spin axis, towards the floor. The spin's weight
		// has no force of its own: the floor carries the astronaut round and pushes back on them (see SpinHabitat). The
		// quarter more that a craft weighs everywhere does (SpinHabitat.CraftPush)
		SpinHabitat habitat = SpinHabitat.Containing(_rb.position, out Vector3 spinUp, out float spinHeight);
		if (habitat)
		{
			Vector3 push = habitat.CraftPush(_rb.position, _rb.linearVelocity);
			_rb.AddForce(push, ForceMode.Acceleration);
			applied += push;
			_pull += push;
			gravityOfNearestBody = -spinUp;
			nearestSurfaceDst = spinHeight;
			_referenceBody = habitat.Body;
		}

		// Aboard the Ark: falling with it (it falls at the bodies' own rate, a craft a quarter faster), so only its own
		// frame acts. In its turning ring the floor carries the astronaut round, down is away from the spine, and the air
		// turning with the ring draws a floating astronaut along with it (so they settle gently down a spoke); in its
		// spine they float (Ark)
		Ark ark = Ark.Containing(_rb.position, out IRotatingFrame arkFrame, out Vector3 arkUp, out bool arkSpinning, out float arkHeight);
		_arkFrame = ark ? arkFrame : null;
		bool arkWeightless = ark && !arkSpinning;
		if (ark)
		{
			Vector3 fall = ark.Acceleration - pull;
			_rb.AddForce(fall, ForceMode.Acceleration);
			applied += fall;
			_pull = ark.Acceleration;
			_referenceBody = ark.Body;
			gravityOfNearestBody = -arkUp;
			nearestSurfaceDst = arkSpinning ? arkHeight : float.MaxValue;
			if (arkSpinning && !_isGrounded)
			{
				Vector3 drag = (arkFrame.VelocityAt(_rb.position) - _rb.linearVelocity) * ArkAirDrag;
				_rb.AddForce(drag, ForceMode.Acceleration);
				applied += drag;
			}
		}

		// In Fair Weather's hub station, its despun dock or a spoke's lift, terminal or passage (FairWeather.FairWeatherHub):
		// falling with the station as aboard the Ark, its frame the one to move in. Near the axis (the lobby, the tube) and
		// in the dock they float, the hub's air turning with it drawing a floater along; down the spokes and at the ring's
		// foot down is away from the axis, with the quarter more weight a craft has on the ring
		FairWeather.FairWeatherHub hub = FairWeather.FairWeatherHub.Containing(_rb.position, out IRotatingFrame hubFrame, out Vector3 hubUp, out bool hubWeightless, out float hubHeight);
		if (hub && !ark)
		{
			Vector3 fall = hub.Acceleration - pull;
			_rb.AddForce(fall, ForceMode.Acceleration);
			applied += fall;
			_pull = hub.Acceleration;
			_referenceBody = hub.Body;
			_arkFrame = hubFrame;
			arkWeightless = hubWeightless;
			gravityOfNearestBody = -hubUp;
			nearestSurfaceDst = hubWeightless ? float.MaxValue : hubHeight;
			if (!hubWeightless)
			{
				Vector3 push = hub.Habitat.CraftPushAnywhere(_rb.position, _rb.linearVelocity);
				_rb.AddForce(push, ForceMode.Acceleration);
				applied += push;
				_pull += push;
			}
			if (!_isGrounded && hubFrame is SpinHabitat)
			{
				Vector3 drag = (hubFrame.VelocityAt(_rb.position) - _rb.linearVelocity) * ArkAirDrag;
				_rb.AddForce(drag, ForceMode.Acceleration);
				applied += drag;
			}
		}

		// In a ship held at the airlock of a station that falls freely (Fair Weather's hub, the Ark: no pull at the port),
		// or in the collar between them: the ship falls with the station, so there is no weight aboard and the astronaut
		// floats, falling with it too, as in the dock beyond the airlock. Without this, down was the strongest pull, the
		// sun's, which at Fair Weather's dock is out along the axis: the astronaut leaving the seat was stood feet to the
		// shuttle's nose and pressed against it, falling a quarter faster than the station (Majeric, 2026-12-02: "after
		// docking at fairweather, you can be flung out of the small shuttle through it's nose")
		IDockStation dockedAt = !ark && !hub ? WeightlessDock() : null;
		if (dockedAt != null)
		{
			Vector3 stationFall = NBodySimulation.CalculateAcceleration(dockedAt.Body.Position, dockedAt.Body);
			Vector3 fall = stationFall - pull;
			_rb.AddForce(fall, ForceMode.Acceleration);
			applied += fall;
			_pull = stationFall;
			_referenceBody = dockedAt.Body;
			_arkFrame = dockedAt as IRotatingFrame;
			arkWeightless = true;
			gravityOfNearestBody = -(_vehicle.rotation * Vector3.up);
			nearestSurfaceDst = float.MaxValue;
		}

		// The height over the real ground, not the body's base radius: a moon's hills and crater rims stand well above it,
		// and standing among them read as floating free, never turned upright (Majeric, 2026-10-03: "I think I'm upside
		// down", on Constant Companion)
		if (nearestSurfaceDst > freeFloatHeight && gravityOfNearestBody.sqrMagnitude > 1e-8f &&
		    Physics.Raycast(_rb.position, gravityOfNearestBody.normalized, out RaycastHit groundBelow, freeFloatHeight * 2, walkableMask, QueryTriggerInteraction.Ignore))
		{
			nearestSurfaceDst = Mathf.Min(nearestSurfaceDst, groundBelow.distance);
		}

		// Rotate to align with gravity up, unless floating free well above any surface (then the astronaut keeps whatever
		// orientation it has, and can roll). Coming back near a surface, it turns upright smoothly rather than snapping.
		// In a ship's cabin high above any ground (in orbit, in flight) there is no down: the astronaut floats free whatever
		// it touches. Rolled a quarter turn, a foot found the floor or a wall, it counted as standing and the astronaut was
		// turned upright towards the planet, undoing the roll (Majeric, 2026-10-03: Q and E "reset after a quarter turn",
		// in the cabin in orbit)
		bool weightless = !_swimming && (arkWeightless || gravityOfNearestBody.sqrMagnitude > 1e-8f && InFreeFallingCabin(gravityOfNearestBody.normalized));
		_weightless = weightless;
		if (weightless)
		{
			_isGrounded = false;
		}
		// The boots hold only where there is no weight: floating in a frame without any, or far from any ground (out on
		// a hull). Held, the astronaut is neither standing on ground nor floating: the surface is up, the look is the walk's
		bool held = UpdateBoots(!_swimming && !_ladder && (weightless || nearestSurfaceDst > freeFloatHeight));
		if (held)
		{
			_isGrounded = false;
		}
		_floatingFree = !held && (weightless || !_isGrounded && !_swimming && nearestSurfaceDst > freeFloatHeight);
		if (!_floatingFree && _wasFloating)
		{
			StopFloating(held ? transform.up : -gravityOfNearestBody.normalized);
		}
		if (!_floatingFree && !held)
		{
			Vector3 gravityUp = -gravityOfNearestBody.normalized;
			Quaternion upright = Quaternion.FromToRotation(transform.up, gravityUp) * transform.rotation;
			bool nearSurface = _isGrounded || nearestSurfaceDst < freeFloatHeight * 0.5f;
			transform.rotation = nearSurface ? upright : Quaternion.Slerp(transform.rotation, upright, Time.fixedDeltaTime * uprightSpeed);
		}

		if (!ClimbLadder(applied) && !BootWalk())
		{
			Move(_arkFrame ?? (habitat ? habitat : RotatingFrame.Of(_referenceBody)));
		}
		_wallCount = 0;
		debugContacts = "";
	}

	/// Climbing the ship's ladder. Walking into it (from the ground, or off the porch above it) or being in the air
	/// beside it takes hold: the astronaut is held a little in front of the rails, moving with the ship, and W and S
	/// carry them up and down at climbing pace, gravity held off. At the top they go on over the porch's edge at
	/// walking pace and are let go standing on it; at the bottom they are let go onto the ground (or dropped the
	/// last bit, if the ladder didn't reach). Space lets go with a hop (HandleMovement). Works in any gravity and
	/// on turning ground, since every step is measured in the ladder's own frame.
	private bool ClimbLadder(Vector3 applied)
	{
		bool grab = _grabPressed;
		_grabPressed = false;
		if (!_ladder)
		{
			if (_swimming || Time.time - _letGoTime < 0.3f)
			{
				LadderPrompt(null);
				return false;
			}
			// A ladder taken with F (the Ark's): float or walk up to it, F takes hold, unless F is meant for something
			// aimed at here
			Climbable reach = Interactable.Aimed ? null : Climbable.InReach(_rb.position);
			LadderPrompt(reach ? "Press F to climb" : null);
			if (reach && grab)
			{
				_ladder = reach;
				_mantling = false;
				_anchored = false;
				_grabTime = Time.time;
				_floatingFree = false;
				_wasFloating = false;
			}
		}
		if (!_ladder)
		{
			Climbable ladder = Climbable.Near(Bottom);
			if (!ladder)
			{
				return false;
			}
			ladder.Local(_rb.position, out _, out _, out float side);
			Vector3 toward = ladder.Outward * (side < 0 ? 1 : -1);
			if (_isGrounded && Vector3.Dot(_targetVelocity, toward) < 1)
			{
				return false;
			}
			_ladder = ladder;
			_mantling = false;
			_anchored = false;
		}

		if (!_ladder.Deployed)
		{
			// Pulled in under them (the ship unparked): they fall
			LetGo(_rb.linearVelocity);
			return false;
		}

		float dt = Time.fixedDeltaTime;
		Climbable l = _ladder;
		if (l.GrabWithKey)
		{
			LadderPrompt("Press F to let go");
			if (grab)
			{
				LetGo(l.VelocityAt(_rb.position));
				LadderPrompt(null);
				return false;
			}
			// Turned to it, feet to its foot: facing it at first, then only kept upright along it so the view is free
			Quaternion upright = Quaternion.FromToRotation(transform.up, l.Up) * transform.rotation;
			Quaternion facing = Quaternion.LookRotation(l.Inward, l.Up);
			transform.rotation = Quaternion.Slerp(transform.rotation, Time.time - _grabTime < 0.6f ? facing : upright, dt * 8);
		}
		else
		{
			LadderPrompt(null);
		}
		l.Local(_rb.position, out float across, out float along, out float outward);
		float feetBelow = _capsule.height * 0.5f - _capsule.center.y;
		float feet = along - feetBelow;
		// W and S, or a scripted walk: towards the ship is up
		float climb = _climbInput;
		if (scriptedWalk != Vector3.zero)
		{
			float d = Vector3.Dot(scriptedWalk, -l.Outward);
			climb = d > 0.2f ? 1 : d < -0.2f ? -1 : 0;
		}

		float holdOut = _capsule.radius + 0.15f;
		Vector3 target;
		if (_mantling)
		{
			// Over the top: forward over the porch's edge, feet just clear of it, and let go once standing over it
			target = new Vector3(0, feetBelow + 0.1f, outward - walkSpeed * 0.5f * dt);
			if (outward <= -0.3f)
			{
				LetGo(l.VelocityAt(_rb.position) - l.Outward * walkSpeed * 0.5f);
				return true;
			}
		}
		else
		{
			float next = feet + climb * climbSpeed * dt;
			if (climb > 0 && next >= 0.05f)
			{
				if (l.MantleAtTop)
				{
					_mantling = true;
					next = 0.1f;
				}
				else
				{
					// The top of a spoke's ladder: held there, head and shoulders up in the hub, until let go
					next = Mathf.Min(next, 0);
				}
			}
			else if (climb < 0 && (next <= -l.Length - 0.05f || _isGrounded && feet < -l.Length + 0.6f))
			{
				// Off the bottom: onto the ground (which stops the feet a little short of the foot), or the drop that's left
				LetGo(l.VelocityAt(_rb.position));
				return true;
			}

			if (!l.MantleAtTop)
			{
				next = Mathf.Clamp(next, -l.Length, 0);
			}
			target = new Vector3(0, next + feetBelow, holdOut);
		}

		// Hold the line: along the rails at the climb, across and out to it briskly but not in one snap
		Vector3 move = l.Offset(target.x - across, target.y - along, target.z - outward);
		Vector3 up = l.Up;
		Vector3 rise = up * Vector3.Dot(move, up);
		Vector3 hold = Vector3.ClampMagnitude((move - rise) / dt, 4);
		// (one taken with F may be taken from a little above its top: drawn in to it, not snapped)
		Vector3 riseRate = l.GrabWithKey ? Vector3.ClampMagnitude(rise / dt, Mathf.Max(4, climbSpeed * 1.5f)) : rise / dt;
		_rb.linearVelocity = l.VelocityAt(_rb.position) + riseRate + hold;
		_rb.AddForce(-applied, ForceMode.Acceleration);
		_wasGrounded = false;
		_anchored = false;
		_debugGround = l;
		_debugGroundKind = "ladder ";
		debugMode = "ladder";
		return true;
	}

	/// The ladder's own prompt (Press F to climb, to let go), or none; only changed when it changes, so it doesn't
	/// fight the other prompts
	private void LadderPrompt(string text)
	{
		if (text == _ladderPrompt)
		{
			return;
		}
		_ladderPrompt = text;
		if (text == null)
		{
			GameUI.CancelInteractionDisplay();
		}
		else
		{
			GameUI.DisplayInteractionInfo(text);
		}
	}

	private void LetGo(Vector3 velocity)
	{
		_ladder = null;
		_mantling = false;
		_letGoTime = Time.time;
		_rb.linearVelocity = velocity;
	}

	/// Climbing the ship's ladder (for the tests and the suit's sounds)
	public bool OnLadder => _ladder;

	/// The magnetic boots switched on (M), and holding a surface
	public bool BootsOn => _bootsOn;
	public bool BootsHeld => _bootsHeld;

	/// The nearest built surface a cast (a ray, with no radius) meets: anything but the astronaut, a planet's ground and
	/// the belt's rocks. A sphere that starts touching one reports it at no distance, its normal back along the cast
	private bool BootProbe(Vector3 origin, float radius, Vector3 direction, float distance, out RaycastHit nearest)
	{
		int count = radius > 0
			? Physics.SphereCastNonAlloc(origin, radius, direction, BootHits, distance, BootMask, QueryTriggerInteraction.Ignore)
			: Physics.RaycastNonAlloc(origin, direction, BootHits, distance, BootMask, QueryTriggerInteraction.Ignore);
		nearest = default;
		bool found = false;
		for (int i = 0; i < count; i++)
		{
			RaycastHit hit = BootHits[i];
			Rigidbody body = hit.rigidbody;
			if (body == _rb || found && hit.distance >= nearest.distance || CelestialBodyGenerator.IsTerrainTile(hit.collider) ||
			    body && (body.TryGetComponent(out Asteroids.AsteroidProxy _) || body.TryGetComponent(out PlayerController _)))
			{
				continue;
			}
			nearest = hit;
			found = true;
		}
		return found;
	}

	private void HoldWithBoots(Vector3 normal, Rigidbody body, float gap)
	{
		_bootNormal = normal;
		_bootGap = gap;
		_bootSeenTime = Time.time;
		if (body != _bootBody || !_bootsHeld)
		{
			// What carries its own motion (a ship, a turning ring, a car) is followed by its own; a station's fixed
			// structure by the frame the astronaut is in
			_bootBody = body;
			_bootBodyMoves = body && (!body.isKinematic || body.TryGetComponent(out Ship _) || body.TryGetComponent(out ArkRing _) ||
			                          body.TryGetComponent(out FairWeather.MonorailCar _) || body.TryGetComponent(out ElevatorCar _));
		}
		_bootsHeld = true;
	}

	private void ReleaseBoots()
	{
		_bootsHeld = false;
		_bootBody = null;
		_bootReleaseTime = Time.time;
	}

	/// The magnetic boots, each physics step: M switches them, and switched on where there is no weight they take hold
	/// of a built surface within reach of the soles, feet towards it (within 60 degrees). Held, the surface under the
	/// soles is found again each step, its face's normal the astronaut's up; walking into a wall takes its face, and
	/// walking off an edge takes the face round the corner, so a walk carries on round a room or over a hull. With
	/// nothing under the soles for 0.4 s (walked off into space, the surface gone) they let go. True while they hold.
	private bool UpdateBoots(bool noWeight)
	{
		if (_bootsPressed)
		{
			_bootsOn = !_bootsOn;
		}
		_bootsPressed = false;
		if (!_bootsOn || !noWeight)
		{
			if (_bootsHeld)
			{
				ReleaseBoots();
			}
			return false;
		}
		if (!_bootsHeld && Time.time - _bootReleaseTime < 0.5f)
		{
			return false;
		}

		const float lift = 0.35f, radius = 0.25f;
		Vector3 n = _bootsHeld ? _bootNormal : transform.up;
		bool found = BootProbe(Bottom + n * lift, radius, -n, lift - radius + (_bootsHeld ? 0.6f : bootReach), out RaycastHit hit);
		if (found)
		{
			// The face's own normal: the sphere's is an edge's where it catches one
			Vector3 normal = n;
			if (hit.distance > 0 && BootProbe(hit.point + n * 0.2f, 0, -n, 0.5f, out RaycastHit face))
			{
				normal = face.normal;
			}
			if (!_bootsHeld && Vector3.Dot(normal, transform.up) < 0.5f)
			{
				return false;
			}
			HoldWithBoots(normal, hit.rigidbody, hit.distance - (lift - radius));
		}
		if (!_bootsHeld)
		{
			return false;
		}

		// Walking, and stood square on the surface (not part way through a turn onto one): a wall ahead, or the face
		// round the edge just walked off
		Vector3 wish = Vector3.ProjectOnPlane(_smoothVelocity, _bootNormal);
		if (_targetVelocity.sqrMagnitude > 1 && wish.sqrMagnitude > 1e-4f && Vector3.Dot(transform.up, _bootNormal) > 0.94f)
		{
			Vector3 ahead = wish.normalized;
			n = _bootNormal;
			if (BootProbe(Bottom + n * 0.5f, 0, ahead, _capsule.radius + 0.3f, out RaycastHit wall) && Vector3.Dot(wall.normal, n) < 0.7f)
			{
				HoldWithBoots(wall.normal, wall.rigidbody, 0);
			}
			else if (!found && BootProbe(Bottom + ahead * 0.35f - n * 0.3f, 0, -ahead, 0.9f, out RaycastHit side) && Vector3.Dot(side.normal, n) < 0.7f)
			{
				HoldWithBoots(side.normal, side.rigidbody, 0);
			}
		}

		if (Time.time - _bootSeenTime > 0.4f)
		{
			ReleaseBoots();
		}
		return _bootsHeld;
	}

	/// Walking on the boots, in place of Move: turned about the soles to stand on the held surface, carried with it,
	/// walked along it at the boots' pace and drawn onto it. False when the boots don't hold.
	private bool BootWalk()
	{
		if (!_bootsHeld)
		{
			return false;
		}

		float dt = Time.fixedDeltaTime;
		Vector3 n = _bootNormal;
		Quaternion stood = Quaternion.FromToRotation(transform.up, n) * transform.rotation;
		Vector3 soles = Bottom;
		transform.rotation = Quaternion.RotateTowards(transform.rotation, stood, bootTurnSpeed * dt);
		_rb.position += soles - Bottom;

		Vector3 under = _bootBody && _bootBodyMoves ? VelocityOf(_bootBody, _rb.position)
			: _arkFrame != null ? _arkFrame.VelocityAt(_rb.position)
			: _bootBody ? VelocityOf(_bootBody, _rb.position)
			: _referenceBody ? _referenceBody.VelocityAt(_rb.position) : Vector3.zero;
		Vector3 wish = Vector3.ClampMagnitude(Vector3.ProjectOnPlane(_smoothVelocity, n) * (bootSpeed / walkSpeed), bootSpeed);
		_rb.linearVelocity = under + wish - n * Mathf.Clamp(_bootGap / dt, groundPush, 2);

		_wasGrounded = false;
		_anchored = false;
		debugMode = "boots";
		return true;
	}

	/// Walking is done with velocity, never by moving the body's position: the physics engine then stops the capsule at
	/// walls, rather than it being teleported into them and pushed back out (sometimes through the far side, or up and
	/// over a steep face). Speeds are relative to the ground underfoot: a turning planet or habitat, or the ship.
	private void Move(IRotatingFrame turningGround)
	{
		Vector3 up = transform.up;
		float dt = Time.fixedDeltaTime;

		// The ground's velocity under us: a planet or habitat knows its own (its kinematic rigidbody may report none);
		// anything else, like the ship, from its rigidbody
		Rigidbody touching = _footContactBody && Time.time - _lastFootContactTime < 0.1f ? _footContactBody : null;

		// Standing in a monorail car or a space elevator car: it is the ground, and the frame to hold our place in, not
		// the ring or the planet outside it
		if (touching && touching.TryGetComponent(out FairWeather.MonorailCar ridden))
		{
			turningGround = ridden;
		}
		else if (touching && touching.TryGetComponent(out ElevatorCar lift))
		{
			turningGround = lift;
		}
		bool inVehicle = !touching && _vehicle && (_vehicle.position - _rb.position).sqrMagnitude < VehicleReach * VehicleReach;
		Vector3 under = touching ? VelocityOf(touching, _rb.position)
			: inVehicle ? VelocityOf(_vehicle, _rb.position)
			: _referenceBody ? _referenceBody.VelocityAt(_rb.position) : Vector3.zero;
		Vector3 relative = _rb.linearVelocity - under;
		_debugGround = touching ? touching : inVehicle ? _vehicle : _referenceBody;
		_debugGroundKind = touching ? "" : inVehicle ? "vehicle " : "reference ";
		if (_debugGround && _debugGround == _groundBefore)
		{
			// One step's sample, kept within sane bounds (a ground that jumps speed for a step mustn't fling a step-up)
			float felt = Mathf.Clamp(Vector3.Dot(_pull - (under - _underBefore) / dt, -up), 0, 30);
			_feltGravity = Mathf.Lerp(_feltGravity, felt, Mathf.Clamp01(dt / 0.2f));
		}
		_groundBefore = _debugGround;
		_underBefore = under;

		// Where the player wants to go, with any push into a wall taken out: pushed into a steep face, the engine
		// deflects the capsule along it, and that is how it climbed. A low ledge ahead with room above is stepped onto.
		Vector3 wish = _smoothVelocity;
		float stepLift = 0;
		float minUp = Mathf.Cos(maxSlopeAngle * Mathf.Deg2Rad);
		wish = ClipAgainstWalls(wish, up, _isGrounded && !_swimming, ref stepLift);

		if (_swimming || !_isGrounded)
		{
			// Swimming or in the air: steer by accelerating towards the wished-for velocity, without killing momentum
			// (a jump keeps its run-up, the water's drag slows a swimmer)
			float wishSpeed = wish.magnitude;
			if (wishSpeed > 1e-3f)
			{
				Vector3 direction = wish / wishSpeed;
				// Jumping near the ground, the walk's speeds; floating free or in the cabin, the jetpack's (the wish is the
				// walk's, smoothed: its share of the walk's speed carries over)
				float share = CabinShare;
				float jetpack = _swimming ? 0 : share < 1 ? (_running ? cabinJetpackShiftSpeed : cabinJetpackSpeed)
					: _floatingFree ? (_running ? jetpackShiftSpeed : jetpackSpeed) : 0;
				if (jetpack > 0)
				{
					wishSpeed *= jetpack / (_running ? runSpeed : walkSpeed);
				}
				float along = Vector3.Dot(relative, direction);
				if (along < wishSpeed)
				{
					_rb.linearVelocity += direction * Mathf.Min(airAcceleration * share * dt, wishSpeed - along);
				}
			}

			// Nor keep moving into a wall: the engine would turn that into sliding up a sloped face. Only the part into
			// the wall is taken out, measured against the wall's own velocity (a ship's cabin wall moves with the ship,
			// not with the planet below); the velocity isn't rebuilt from the ground's, which on a spinning habitat
			// would quietly cancel the spin gravity and leave the astronaut floating
			_rb.linearVelocity = ClipAgainstMovingWalls(_rb.linearVelocity, up);
			relative = _rb.linearVelocity - under;

			// Just walked off the top of a slope (not jumped): stay on the ground if it's right below, rather than
			// being launched by the speed that was carrying us up it
			if (_wasGrounded && !_swimming && Time.time - _lastJumpTime > 0.3f && Vector3.Dot(relative, up) > 0 &&
			    Physics.SphereCast(Bottom + up * 0.3f, 0.3f, -up, out RaycastHit below, 0.3f + 0.6f, walkableMask, QueryTriggerInteraction.Ignore) &&
			    Vector3.Dot(below.normal, up) >= minUp)
			{
				_rb.linearVelocity -= up * (Vector3.Dot(relative, up) + groundPush);
			}

			_wasGrounded = false;

			_anchored = false;
			debugMode = _swimming ? "swim" : "air";
			return;
		}

		debugMode = "ground";
		_wasGrounded = true;

		// On the ground: move along it at the wished-for speed (up and down walkable slopes too), and never away from
		// it except by jumping (added separately, as a force)
		Vector3 normal = Vector3.Dot(_groundNormal, up) >= minUp ? _groundNormal : up;
		Vector3 alongGround = Vector3.zero;
		if (wish.sqrMagnitude > 1e-6f)
		{
			alongGround = Vector3.ProjectOnPlane(wish, normal).normalized * wish.magnitude;
		}

		Vector3 velocity = under + alongGround - normal * groundPush;
		if (stepLift > 0)
		{
			// Lift over the ledge: enough upward speed to clear it under the gravity felt here, and no more
			float rise = Vector3.Dot(velocity - under, up);
			float g = Mathf.Max(_feltGravity, 0.5f);
			velocity += up * Mathf.Max(0, Mathf.Sqrt(2 * g * stepLift) - rise);
		}

		// Standing still on turning ground (a habitat's floor, a rotating planet), hold the spot in the ground's own
		// frame, so rounding errors don't let the astronaut creep
		bool idle = _targetVelocity.sqrMagnitude < 1e-4f && _smoothVelocity.sqrMagnitude < 0.01f;
		if (turningGround != null && idle)
		{
			if (!_anchored)
			{
				_anchorLocal = turningGround.ToLocal(_rb.position);
				_anchored = true;
			}

			Vector3 drift = turningGround.ToWorld(_anchorLocal) - _rb.position;
			drift -= up * Vector3.Dot(drift, up);   // height is the ground's business
			// Creep is millimetres; anything bigger means the anchor is stale (e.g. a teleport), so re-anchor here
			if (drift.sqrMagnitude > 0.1f * 0.1f)
			{
				_anchorLocal = turningGround.ToLocal(_rb.position);
			}
			else
			{
				velocity += drift / dt;
			}
		}
		else
		{
			_anchored = false;
		}

		_rb.linearVelocity = velocity;
	}

	/// A horizontal velocity with any part into the walls touched taken out (a ledge low enough to step onto isn't a
	/// wall, if allowed: lift, the most any of them needs, is how high to rise). Repeated for the worst wall each time: in
	/// a corner, sliding off one wall can push into another.
	private Vector3 ClipAgainstWalls(Vector3 v, Vector3 up, bool allowSteps, ref float lift)
	{
		// Each wall asked once a step, whichever pass meets it first
		for (int i = 0; i < _wallCount; i++)
		{
			_stepLifts[i] = Untested;
		}
		for (int pass = 0; pass < 4; pass++)
		{
			float worst = 0f;
			Vector3 worstAcross = Vector3.zero;
			for (int i = 0; i < _wallCount; i++)
			{
				Vector3 across = Vector3.ProjectOnPlane(_wallNormals[i], up);
				if (across.sqrMagnitude < 1e-4f)
				{
					continue;
				}

				across.Normalize();
				float into = Vector3.Dot(v, across);
				if (into >= 0)
				{
					continue;
				}

				if (allowSteps && StepOver(i, across, up, out float needed))
				{
					lift = Mathf.Max(lift, needed);
					continue;
				}
				if (!allowSteps)
				{
					LogStepFailure(i, up, _swimming ? "swimming: steps aren't tried" : "not grounded: steps aren't tried");
				}

				if (into < worst)
				{
					worst = into;
					worstAcross = across;
				}
			}

			if (worst >= -1e-4f)
			{
				return v;
			}

			v -= worstAcross * worst;
		}

		return Vector3.zero;   // boxed in by walls that can't all be slid along
	}

	/// A velocity with any part into the walls touched taken out, each measured against that wall's own velocity
	private Vector3 ClipAgainstMovingWalls(Vector3 v, Vector3 up)
	{
		// A moment off the ground (walked off a lip, a step's hop), an edge it could step over doesn't stop it either
		bool justLeft = !_swimming && Time.time - _lastFootContactTime < 0.25f;
		for (int i = 0; i < _wallCount; i++)
		{
			_stepLifts[i] = Untested;
		}
		for (int i = 0; i < _wallCount; i++)
		{
			Vector3 across = Vector3.ProjectOnPlane(_wallNormals[i], up);
			if (across.sqrMagnitude < 1e-4f)
			{
				continue;
			}

			across.Normalize();
			Rigidbody body = _wallBodies[i];
			Vector3 wall = body ? VelocityOf(body, body.position + body.rotation * _wallPoints[i]) : _wallVelocities[i];
			float into = Vector3.Dot(v - wall, across);
			if (into < 0 && !(justLeft && StepOver(i, across, up, out _)))
			{
				if (!justLeft)
				{
					LogStepFailure(i, up, $"in the air {Time.time - _lastFootContactTime:F2} s: past the 0.25 s grace");
				}
				v -= across * into;
			}
		}

		return v;
	}

	/// IsStep for the wall contact i, asked once a step (ClipAgainstWalls goes round its walls several times)
	private bool StepOver(int i, Vector3 across, Vector3 up, out float lift)
	{
		if (_stepLifts[i] == Untested)
		{
			_stepLifts[i] = IsStep(across, up, out float found, out string why) ? found : NotStep;
			if (_stepLifts[i] == NotStep)
			{
				LogStepFailure(i, up, why);
			}
		}
		lift = Mathf.Max(0, _stepLifts[i]);
		return _stepLifts[i] != NotStep;
	}

	private const float Untested = -2, NotStep = -1;

	/// One line for a wall that stopped the astronaut: what it is, where it was touched, and why it wasn't stepped over
	private void LogStepFailure(int i, Vector3 up, string why)
	{
		Collider c = _wallColliders[i];
		if (!logStepFailures || !c)
		{
			return;
		}
		if (_stepLogged.TryGetValue(c, out float last) && Time.time - last < 1f)
		{
			return;
		}
		_stepLogged[c] = Time.time;
		string path = c.transform.parent ? $"{c.transform.parent.name}/{c.name}" : c.name;
		float tilt = Mathf.Acos(Mathf.Clamp(Vector3.Dot(_wallNormals[i], up), -1, 1)) * Mathf.Rad2Deg;
		Debug.Log($"[Step] stopped by {path} ({c.GetType().Name}), touched {_wallHeights[i]:F3} m over the feet, its face {tilt:F0} deg from up: {why}", c);
	}
	private readonly float[] _stepLifts = new float[MaxWallContacts];

	private const float VehicleReach = 30;

	/// The velocity of something at a point on it: a planet or habitat, the ship, the monorail's cars and the asteroid
	/// belt's rocks know their own (their kinematic or parked rigidbodies may report none); anything else from its rigidbody
	public static Vector3 VelocityOf(Rigidbody body, Vector3 point)
	{
		if (body.TryGetComponent(out CelestialBody celestial))
		{
			return celestial.VelocityAt(point);
		}
		if (body.TryGetComponent(out Ship ship))
		{
			return ship.VelocityAt(point);
		}
		if (body.TryGetComponent(out FairWeather.MonorailCar car))
		{
			return car.VelocityAt(point);
		}
		if (body.TryGetComponent(out ElevatorCar lift))
		{
			return lift.VelocityAt(point);
		}
		if (body.TryGetComponent(out ArkRing ring))
		{
			return ring.VelocityAt(point);
		}
		if (body.TryGetComponent(out Asteroids.AsteroidProxy rock))
		{
			return rock.VelocityAt(point);
		}
		return body.GetPointVelocity(point);
	}

	/// The bottom of the capsule, at the physics position (the feet marker isn't reliably placed on every prefab)
	private Vector3 Bottom => _rb.position + transform.rotation * (_capsule.center - Vector3.up * (_capsule.height * 0.5f));

	/// How far forward IsStep moves the lifted capsule to look for ground (m): enough for its lower sphere to stand over
	/// a ledge's edge it touches
	private const float StepAhead = 0.15f;
	/// The least lift IsStep gives (m): enough to clear an edge too low for anything else to see
	private const float StepClearance = 0.03f;
	/// How much more lift IsStep tries each time (m)
	private const float StepTry = 0.05f;

	/// Whether the wall facing across can be walked over, and how far to rise to do it (lift). Asked of the capsule
	/// itself, as character controllers do (Unity's CharacterController, Kinematic Character Controller), not of rays:
	/// lifted as far as the room overhead lets it, up to the step height, can it go a little forward, and is there
	/// walkable ground under it there no higher than the step height? Then it is a ledge, a threshold, or an edge the
	/// feet only brush that the engine reports as a side (a lip of millimetres between two floors, a box's corner), and
	/// the astronaut is lifted over it by its height and a little more, never more than the room overhead (lifted by the
	/// whole step height, the head went up into a doorway's transom over a 19 cm threshold, 2026-10-08). Thin rays at 2
	/// and 5 cm missed lower lips and corners met off the middle, and each of those stopped the astronaut dead
	/// (Majeric, 2026-12-01: "The player still gets caught on a lot. You need to fix the player"; "Make the player more
	/// forgiving"). The engine's contact point isn't used: on fast-moving ground it is reported where the ground was a
	/// step ago
	private bool IsStep(Vector3 across, Vector3 up, out float lift, out string why)
	{
		float half = Mathf.Max(0, _capsule.height * 0.5f - _capsule.radius);
		Vector3 centre = _rb.position + transform.rotation * _capsule.center;
		return IsStep(centre, half, _capsule.radius, across, up, stepHeight, maxSlopeAngle, out lift, out why);
	}

	/// IsStep for any capsule (its centre, half the distance between its spheres' centres, its radius): the astronaut's
	/// own, and the Door Check's, which walks one through the ships' doors in edit mode with this same test
	public static bool IsStep(Vector3 centre, float half, float capsuleRadius, Vector3 across, Vector3 up, float stepHeight, float maxSlopeAngle, out float lift, out string why)
	{
		lift = 0;
		why = "";
		float radius = capsuleRadius * 0.95f;
		Vector3 low = centre - up * half;
		Vector3 high = centre + up * half;
		Vector3 bottom = low - up * capsuleRadius;
		const float skin = 0.01f;

		// Room overhead (a cabin's roof, a doorway's transom)
		float room = stepHeight;
		if (Physics.CapsuleCast(low, high, radius, up, out RaycastHit roof, stepHeight + skin, ~0, QueryTriggerInteraction.Ignore))
		{
			room = Mathf.Max(0, roof.distance - skin);
		}
		if (room < StepClearance)
		{
			why = $"no headroom: {roof.collider.name} {room:F3} m overhead";
			return false;
		}

		// Lifted, a little forward: tried from the least lift up, and the first that goes forward is the one. A wall
		// taller than the room is still there at every lift. (Lifted by all the room at once, the head of a 2 m astronaut
		// met the transom of the shuttles' doors, 2.26 and 2.37 m clear, a little ahead of where the room overhead was
		// measured, so every lip in those doorways counted as a wall: Majeric, 2026-12-03, "I can't enter the shuttle")
		Vector3 forward = -across;
		float clear = -1;
		RaycastHit ahead = default;
		string first = null;
		for (float tried = Mathf.Min(StepClearance, room); clear < 0; tried = Mathf.Min(tried + StepTry, room))
		{
			Vector3 lifted = up * tried;
			if (!Physics.CapsuleCast(low + lifted, high + lifted, radius, forward, out ahead, StepAhead, ~0, QueryTriggerInteraction.Ignore))
			{
				clear = tried;
			}
			else
			{
				first ??= $"{ahead.collider.name} {Vector3.Dot(ahead.point - bottom, up):F2} m over the feet";
				if (tried >= room)
				{
					break;
				}
			}
		}
		if (clear < 0)
		{
			why = $"a wall ahead at every lift up to {room:F2} m: lowest {first}, highest {ahead.collider.name} at {ahead.distance:F3} m, {Vector3.Dot(ahead.point - bottom, up):F2} m over the feet";
			return false;
		}
		Vector3 raised = up * clear;

		// And down onto the ground there: walkable, no higher than the step height (a steep face found here is a slope
		// to climb only by walking, not by steps)
		Vector3 moved = raised + forward * StepAhead;
		if (!Physics.CapsuleCast(low + moved, high + moved, radius, -up, out RaycastHit ground, clear + 0.3f, ~0, QueryTriggerInteraction.Ignore))
		{
			why = $"no ground within {clear + 0.3f:F2} m below, {StepAhead} m ahead";
			return false;
		}
		float minUp = Mathf.Cos(maxSlopeAngle * Mathf.Deg2Rad);
		if (Vector3.Dot(ground.normal, up) < minUp &&
		    !(Physics.Raycast(ground.point + up * 0.1f, -up, out RaycastHit face, 0.2f, ~0, QueryTriggerInteraction.Ignore) && Vector3.Dot(face.normal, up) >= minUp))
		{
			why = $"ground ahead too steep: {ground.collider.name} {Mathf.Acos(Mathf.Clamp(Vector3.Dot(ground.normal, up), -1, 1)) * Mathf.Rad2Deg:F0} deg";
			return false;
		}

		float rise = clear - ground.distance;
		lift = Mathf.Min(Mathf.Max(rise, 0) + StepClearance, room);
		return true;
	}

	private void OnCollisionEnter(Collision collision)
	{
		RecordContacts(collision);
	}

	private void OnCollisionStay(Collision collision)
	{
		RecordContacts(collision);
	}

	private void RecordContacts(Collision collision)
	{
		Vector3 up = transform.up;
		float minUp = Mathf.Cos(maxSlopeAngle * Mathf.Deg2Rad);
		bool walkable = (walkableMask.value & (1 << collision.gameObject.layer)) != 0;
		// The capsule's centre and reach, for checking which way a contact's normal points
		Vector3 centre = _rb.position + transform.rotation * _capsule.center;
		float reach = _capsule.height * 0.5f + 0.2f;
		for (int i = 0; i < collision.contactCount; i++)
		{
			ContactPoint contact = collision.GetContact(i);
			// Only real touches: speculative contacts are reported ahead of time, some far from the capsule (a big
			// moving mesh like the ring reports its side walls, 200 m away), and they'd stop the astronaut dead
			if (contact.separation > 0.05f)
			{
				continue;
			}

			// A contact's normal should point from the other collider into the capsule. Unity sometimes hands a body's
			// contacts back the other way round (seen when the astronaut walked out of a ship docked at the space
			// elevator, through the airlock's collar, onto the station's floor: from then on every normal of the
			// planet's pair came back negated, the floor's pointing down, and the astronaut couldn't stand on it). So
			// the sign is settled here: the collider must lie the way the normal points away from, within the
			// capsule's reach. (Not from the contact point: on fast-moving ground that is reported a step behind,
			// metres away at orbital speed.)
			Vector3 normal = contact.normal;
			Collider other = collision.collider;
			if (other && ComesFromAhead(other, centre, normal, reach))
			{
				normal = -normal;
			}
			if (TraceContacts)
			{
				debugContacts += $"{collision.collider.name} {Vector3.Dot(normal, up):F2} {contact.separation:F3}; ";
			}
			// A ceiling's edge met by the head (its normal turned down) is not a wall to stop the walk: the slab's own
			// collider still keeps the head out. The Small Shuttle's aft ceiling steps down 0.46 m, and brushing its edge
			// stopped the astronaut dead (Majeric, 2026-12-01: "I'm caught on something"; logged as COL_Roof_5, 94 deg)
			if (Vector3.Dot(normal, up) < -0.03f)
			{
				continue;
			}

			bool vehicle = collision.rigidbody && (collision.rigidbody.GetComponent<Ship>() || collision.rigidbody.GetComponent<FairWeather.MonorailCar>() ||
			                                       collision.rigidbody.GetComponent<ElevatorCar>());
			if (vehicle)
			{
				_vehicle = collision.rigidbody;
			}

			if (Vector3.Dot(normal, up) >= minUp)
			{
				// Standing in a vehicle, its floor is the ground, even when a foot also brushes something outside it (a
				// station's platform edge through a monorail car's doorway, moving past at the car's speed)
				if (!vehicle && _footVehicleTime == Time.time)
				{
					continue;
				}

				if (vehicle)
				{
					_footVehicleTime = Time.time;
				}

				if (walkable || vehicle)
				{
					_lastFootContactTime = Time.time;
					_footContactNormal = normal;
					_footContactBody = collision.rigidbody;
				}
			}
			else if (_wallCount < MaxWallContacts)
			{
				_wallNormals[_wallCount] = normal;
				_wallVelocities[_wallCount] = collision.rigidbody ? VelocityOf(collision.rigidbody, contact.point)
					: _referenceBody ? _referenceBody.VelocityAt(contact.point) : Vector3.zero;
				_wallBodies[_wallCount] = collision.rigidbody;
				_wallColliders[_wallCount] = collision.collider;
				_wallHeights[_wallCount] = Vector3.Dot(contact.point - Bottom, up);
				_wallPoints[_wallCount] = collision.rigidbody ? Quaternion.Inverse(collision.rigidbody.rotation) * (contact.point - collision.rigidbody.position) : Vector3.zero;
				_wallCount++;
			}
		}
	}

	/// Whether a contact's normal points the wrong way, towards the collider rather than from it: the collider isn't
	/// behind the normal but ahead of it, from the capsule's centre or, failing that, from its lower sphere. From
	/// the centre alone a ramp under the feet at a stair's top edge was missed both ways (the ray along its normal ran
	/// off past the ramp's top), its contact kept pointing down, and the ramp was a wall that stopped the astronaut on
	/// the landing (Majeric, 2026-12-01: "walk down the stairs, I am stopped"; Dreamcatcher's stair, found walking a test
	/// character down it)
	private bool ComesFromAhead(Collider other, Vector3 centre, Vector3 normal, float reach)
	{
		if (other.Raycast(new Ray(centre, -normal), out _, reach))
		{
			return false;
		}
		if (other.Raycast(new Ray(centre, normal), out _, reach))
		{
			return true;
		}
		// Missed both ways from the centre: which side of the collider the lower sphere is on (a convex collider's
		// nearest point to it; a ray from there can run off past the edge it stands by)
		if (other is MeshCollider { convex: false })
		{
			return false;
		}
		Vector3 feet = Bottom + transform.up * _capsule.radius;
		Vector3 away = feet - other.ClosestPoint(feet);
		float near = _capsule.radius + 0.3f;
		return away.sqrMagnitude > 1e-8f && away.sqrMagnitude < near * near && Vector3.Dot(away, normal) < 0;
	}

	private void HandleEditorInput()
	{
		if (Application.isEditor && DebugTools.Enabled)
		{
			if (GameInput.FreezeAstronaut.WasPressedThisFrame())
			{
				Debug.Log("Debug mode: Toggle freeze player");
				_debugPlayerFrozen = !_debugPlayerFrozen;
			}
		}
	}

	/// A change of velocity from outside (a followed ship's cabin passing on the hull's: CrewShip), keeping what the
	/// astronaut stands on and holds, unlike SetVelocity
	public void AddVelocity(Vector3 change)
	{
		_rb.linearVelocity += change;
	}

	/// Used when teleporting the astronaut: also forgets what it was standing on, whose velocity far from here (on
	/// a spinning habitat, its spin times the distance) would otherwise be applied for a step
	public void SetVelocity(Vector3 velocity)
	{
		ForgetGround();
		_rb.linearVelocity = velocity;
	}

	/// Floating free begins: the camera's pitch is folded into the body, so the view doesn't move
	private void StartFloating()
	{
		transform.rotation *= Quaternion.Euler(_smoothPitch, 0, 0);
		_pitch = _smoothPitch = 0;
		_pitchSmoothV = 0;
		_cam.transform.localRotation = Quaternion.identity;
		_wasFloating = true;
	}

	/// Back near a surface: still looking the same way, the body stands upright round the view (its roll is lost) and
	/// the look's height above the horizon goes back to the camera's pitch
	private void StopFloating(Vector3 up)
	{
		_wasFloating = false;
		if (up.sqrMagnitude < 0.5f)
		{
			return;
		}
		Vector3 look = _cam.transform.forward;
		Vector3 flat = Vector3.ProjectOnPlane(look, up);
		// Looking straight up or down: face the way the top of the head was
		if (flat.sqrMagnitude < 1e-4f)
		{
			flat = Vector3.ProjectOnPlane(transform.up * -Mathf.Sign(Vector3.Dot(look, up)), up);
		}
		if (flat.sqrMagnitude < 1e-8f)
		{
			return;
		}
		transform.rotation = Quaternion.LookRotation(flat.normalized, up);
		_pitch = _smoothPitch = Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(Vector3.Dot(look, up), -1, 1)) * Mathf.Rad2Deg, pitchMinMax.x, pitchMinMax.y);
		_pitchSmoothV = 0;
		_cam.transform.localEulerAngles = Vector3.right * _smoothPitch;
	}

	/// Turns to look at a point, as the mouse would: the body yaws round its up and the camera pitches (for the tests)
	public void LookAt(Vector3 point)
	{
		Vector3 up = transform.up;
		Vector3 to = point - _cam.transform.position;
		Vector3 flat = Vector3.ProjectOnPlane(to, up);
		if (flat.sqrMagnitude < 1e-6f)
		{
			return;
		}
		Quaternion facing = Quaternion.LookRotation(flat.normalized, up);
		transform.rotation = facing;
		_rb.rotation = facing;
		_pitch = _smoothPitch = Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(Vector3.Dot(to.normalized, up), -1, 1)) * Mathf.Rad2Deg, pitchMinMax.x, pitchMinMax.y);
		_pitchSmoothV = 0;
		_cam.transform.localEulerAngles = Vector3.right * _smoothPitch;
	}

	public void ExitFromSpaceship(Rigidbody ship = null)
	{
		// Forget where we were standing before boarding; we're in the ship's cabin now
		ForgetGround();
		_vehicle = ship;
		_cam.transform.parent = transform;
		_cam.transform.localPosition = _cameraLocalPos;
		_smoothYaw = 0;
		_yaw = 0;
		_smoothPitch = _cam.transform.localEulerAngles.x;
		_pitch = _smoothPitch;
		_floatLook = Vector2.zero;
		_wasFloating = false;
	}

	private void ForgetGround()
	{
		_anchored = false;
		_ladder = null;
		_mantling = false;
		_footContactBody = null;
		_vehicle = null;
		_lastFootContactTime = -1;
		_wallCount = 0;
		_wasGrounded = false;
		_bootsHeld = false;
		_bootBody = null;
	}

	public Camera Camera => _cam;

	private static readonly RaycastHit[] ShipGroundHits = new RaycastHit[8];

	/// In a ship's cabin with no ground but the ship's own within freeFloatHeight below it (measured from the ship along
	/// gravity, so a ship landed on a moon's hill is still on the ground)
	// The ship's felt acceleration (its own minus gravity's), smoothed, and its velocity last step
	private Vector3 _shipFelt, _shipVelocityBefore;
	private bool _shipFeltValid, _shipFreeFall;

	/// A pull at a station's port below this is none at all: the station falls freely (m/s^2)
	private const float NoDockPull = 0.2f;

	/// The station whose airlock holds the ship the astronaut is in (its cabin, or the collar to the port), if that
	/// station falls freely: no pull at its port, so nothing aboard the held ship has weight
	private IDockStation WeightlessDock()
	{
		if (!_vehicle || !_vehicle.TryGetComponent(out Ship ship) || !ship.IsAnchored)
		{
			return null;
		}
		if (ship.ParkedOn is not IDockStation station || !station.Body || Mathf.Abs(station.DockPull) > NoDockPull)
		{
			return null;
		}
		bool aboard = CabinShare < 1 || station.Port && station.Port.Contains(_rb.position);
		return aboard ? station : null;
	}

	private bool InFreeFallingCabin(Vector3 down)
	{
		if (CabinShare >= 1 || !_vehicle)
		{
			_shipFeltValid = false;
			return false;
		}

		// Docked at a station's airlock or parked, the ship is held, not falling: its floor carries the astronaut
		if (_vehicle.TryGetComponent(out Ship ship) && (ship.IsAnchored || ship.IsParked))
		{
			return false;
		}
		// A crewmate's copy of a ship flown on another machine: not yet. The carry that keeps passengers aboard a followed
		// ship (CrewShip) was made for them standing; floating in its free fall they drifted out of the cabin's air when
		// the pilot went quiet (the network Stall test, 2026-10-04). See design-felt-gravity-in-the-ship
		if (ship && ship.IsFollowing)
		{
			return false;
		}
		// Under thrust the floor presses up into the crew as hard as the engines push: only a ship falling freely (its
		// acceleration gravity's alone) is weightless inside. Without this a passenger in a hard-flown ship floated and
		// slid about the cabin at 2.65 m/s, once out of its air (2026-10-04, the network Follow test). Smoothed over
		// about 0.2 s, with a margin either way, so a followed ship's playback doesn't flicker it
		if (ship)
		{
			Vector3 velocity = ship.Velocity;
			if (_shipFeltValid)
			{
				Vector3 felt = (velocity - _shipVelocityBefore) / Time.fixedDeltaTime - NBodySimulation.CraftAcceleration(ship.Rigidbody.position) - SpinHabitat.CraftPushAt(ship.Rigidbody.position, velocity);
				_shipFelt = Vector3.Lerp(_shipFelt, felt, Mathf.Clamp01(Time.fixedDeltaTime / 0.2f));
			}
			else
			{
				_shipFelt = Vector3.zero;
				_shipFeltValid = true;
			}

			_shipVelocityBefore = velocity;
			float feltNow = _shipFelt.magnitude;
			_shipFreeFall = _shipFreeFall ? feltNow < 1.5f : feltNow < 0.5f;
			if (!_shipFreeFall)
			{
				return false;
			}
		}

		// From the cabin, not the ship's origin: that sits at its base, at or under the ground it lands on, and a ray
		// misses a collider it starts inside
		int hits = Physics.RaycastNonAlloc(_rb.position, down, ShipGroundHits, freeFloatHeight, walkableMask, QueryTriggerInteraction.Ignore);
		for (int i = 0; i < hits; i++)
		{
			if (ShipGroundHits[i].rigidbody != _vehicle)
			{
				return false;
			}
		}

		return true;
	}

	/// Inside a ship's cabin (cabinThrustShare), else 1
	private float CabinShare
	{
		get
		{
			if (!_vehicle)
			{
				return 1;
			}
			if (_cabinOf != _vehicle)
			{
				_cabinOf = _vehicle;
				_cabin = _vehicle.GetComponentInChildren<ShipCabin>();
			}

			return _cabin && _cabin.Contains(_rb.position) ? cabinThrustShare : 1;
		}
	}

	/// Jetpack fuel, 0..1
	public float JetpackFuel => _jetpackFuelPercent;

	// For the suit's sounds (PlayerSounds): the jetpack firing, and footsteps by the walk's own speed over the ground
	public bool UsingJetpack => _usingJetpack;
	public bool Grounded => _isGrounded || _bootsHeld;
	public bool Swimming => _swimming;
	public Vector3 WalkVelocity => _bootsHeld ? Vector3.ClampMagnitude(_smoothVelocity * (bootSpeed / walkSpeed), bootSpeed) : _smoothVelocity;


	public Rigidbody Rigidbody => _rb;
}
