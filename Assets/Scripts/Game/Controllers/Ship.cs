using UnityEngine;

public class Ship : GravityObject
{
	public InputSettings inputSettings;
	public Transform hatch;
	public float hatchAngle;
	public Transform camViewPoint;
	public Transform pilotSeatPoint;
	public LayerMask groundedMask;
	public GameObject window;

	[Header("Handling")] public float thrustStrength = 20;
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

	private Rigidbody _rb;
	private Quaternion _targetRot;
	private Quaternion _smoothedRot;

	private Vector3 _thrusterInput;
	private PlayerController _pilot;
	private bool _shipIsPiloted;
	private int _numCollisionTouches;
	private bool _hatchOpen;
	private bool _cruiseEngaged;
	private bool _parked;
	// Set by OnCollisionStay during a physics step, read (and cleared) in the next FixedUpdate. Unlike the touch
	// counter it can't be left over from a contact whose exit never arrived (e.g. after a teleport)
	private bool _touchingGround;
	private CelestialBody _groundBody;
	private float _settledFor;
	private IRotatingFrame _parkedOn;
	private Vector3 _parkedLocalPos;
	private Quaternion _parkedLocalRot;
	private float _cruiseMultiplier = 1;
	private bool _cruiseBraking;
	private float _brakeLabelHoldUntil;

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
		InitRigidbody();
		_targetRot = transform.rotation;
		_smoothedRot = transform.rotation;
		inputSettings.Begin();
	}

	private void Update()
	{
		if (_shipIsPiloted)
		{
			HandleMovement();
			if (Input.GetKeyDown(cruiseKey) && Time.timeScale > 0)
			{
				_cruiseEngaged = !_cruiseEngaged;
			}
		}
		else
		{
			_cruiseEngaged = false;
		}

		// Animate hatch
		var hatchTargetAngle = _hatchOpen ? hatchAngle : 0;
		hatch.localEulerAngles = Vector3.right * Mathf.LerpAngle(hatch.localEulerAngles.x, hatchTargetAngle, Time.deltaTime);

		HandleCheats();
	}

	private void HandleMovement()
	{
		// Thruster input
		var thrustInputX = GetInputAxis(_leftKey, _rightKey);
		var thrustInputY = GetInputAxis(_descendKey, _ascendKey);
		var thrustInputZ = GetInputAxis(_backwardKey, _forwardKey);
		_thrusterInput = new Vector3(thrustInputX, thrustInputY, thrustInputZ);

		// Rotation input
		var yawInput = Input.GetAxisRaw("Mouse X") * rotSpeed * inputSettings.mouseSensitivity / 100f;
		var pitchInput = Input.GetAxisRaw("Mouse Y") * rotSpeed * inputSettings.mouseSensitivity / 100f;
		var rollInput = GetInputAxis(_rollCounterKey, _rollClockwiseKey) * rollSpeed * Time.deltaTime;

		// Calculate rotation
		if (_numCollisionTouches == 0)
		{
			var yaw = Quaternion.AngleAxis(yawInput, transform.up);
			var pitch = Quaternion.AngleAxis(-pitchInput, transform.right);
			var roll = Quaternion.AngleAxis(-rollInput, transform.forward);

			_targetRot = yaw * pitch * roll * _targetRot;

			_smoothedRot = Quaternion.Slerp(transform.rotation, _targetRot, Time.deltaTime * rotSmoothSpeed);
		}
		else
		{
			_targetRot = transform.rotation;
			_smoothedRot = transform.rotation;
		}
	}

	private void FixedUpdate()
	{
		// Gravity
		var gravity = NBodySimulation.CalculateAcceleration(_rb.position);
		_rb.AddForce(gravity, ForceMode.Acceleration);
		_rb.AddForce(LiquidBody.CalculateAcceleration(_rb.position, _rb.linearVelocity), ForceMode.Acceleration);

		// Thrusters
		var thrustDir = transform.TransformVector(_thrusterInput);
		var thrust = thrustDir * thrustStrength;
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

		// Inside a spinning habitat the ship's steering is relative to the turning floor, so its target orientation
		// turns with the habitat (otherwise a parked or hovering ship would hold still while the floor turns under it)
		var habitat = SpinHabitat.Containing(_rb.position, out _, out _);
		if (habitat)
		{
			var w = habitat.AngularVelocity;
			var turn = Quaternion.AngleAxis(w.magnitude * Mathf.Rad2Deg * Time.fixedDeltaTime, w);
			_targetRot = turn * _targetRot;
			_smoothedRot = turn * _smoothedRot;

		}

		// Parked on turning ground (a habitat's floor, a rotating planet) with no thrust, stay put on it. Friction
		// against ground moving this fast lets the ship slide a few metres a minute, so its spot and heading are
		// remembered in the ground's own frame and it is held there (the corrections are a millimetre or so a step)
		var ground = _touchingGround ? RotatingFrame.Of(_groundBody) : null;

		// Only park once the ship has settled on its skis: resting on the ground, neither sliding nor rocking relative
		// to it, for a moment. Locking at the first touch froze it mid-tip, balanced on one ski
		if (ground != null && _thrusterInput == Vector3.zero && !_parked)
		{
			var slide = (_rb.linearVelocity - ground.VelocityAt(_rb.worldCenterOfMass)).magnitude;
			var rock = (_rb.angularVelocity - ground.AngularVelocity).magnitude;
			_settledFor = slide < 0.3f && rock < 0.05f ? _settledFor + Time.fixedDeltaTime : 0;
		}
		else if (ground == null || _thrusterInput != Vector3.zero)
		{
			_settledFor = 0;
		}

		// Parked, the ship becomes kinematic and is carried round with the ground. Kept dynamic and put back in place
		// each step, its hull jumped a little every step as far as the physics engine could tell, and shoved anyone
		// walking inside it (up the sloped hull and out). Moved kinematically, like the habitat itself, the engine knows
		// how its surfaces move. Thrust (or a teleport) makes it dynamic again.
		if (!_parked && ground != null && _thrusterInput == Vector3.zero && _settledFor > 0.5f && !WalkProbe.DisableShipParking)
		{
			_parkedOn = ground;
			_parkedLocalPos = ground.ToLocal(_rb.position);
			_parkedLocalRot = Quaternion.Inverse(ground.PhysicsRotation) * _rb.rotation;
			_parked = true;
			_rb.isKinematic = true;
		}

		if (_parked && _thrusterInput != Vector3.zero)
		{
			Unpark();
		}

		if (_parked)
		{
			// A kinematic target is where the body will be at the end of this step, so aim for where the ground will be
			// then (the ground's pose here is its pose at the start of the step; at orbital speed, metres behind)
			var dt = Time.fixedDeltaTime;
			var now = _parkedOn.ToWorld(_parkedLocalPos);
			var w = _parkedOn.AngularVelocity;
			var turn = Quaternion.AngleAxis(w.magnitude * Mathf.Rad2Deg * dt, w);
			_rb.MovePosition(now + _parkedOn.VelocityAt(now) * dt);
			_rb.MoveRotation(turn * _parkedOn.PhysicsRotation * _parkedLocalRot);
			_targetRot = _rb.rotation;
			_smoothedRot = _rb.rotation;
			_touchingGround = false;
			return;
		}

		_touchingGround = false;

		if (_numCollisionTouches == 0)
		{
			_rb.MoveRotation(_smoothedRot);
		}
	}

	// Boosts thrust with distance from the nearest surface, and brakes automatically when the ship is closing on
	// that body faster than it could stop with the (shrinking) thrust available on the way in
	/// Body whose surface is closest to a point, and the distance to that surface
	public static CelestialBody NearestSurface(Vector3 position, out float surfaceDistance)
	{
		CelestialBody nearest = null;
		surfaceDistance = float.MaxValue;
		foreach (var body in NBodySimulation.Bodies)
		{
			var dst = (body.Position - position).magnitude - body.radius;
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
		NearestSurface(position, out var surfaceDistance);
		return Mathf.Clamp(surfaceDistance / cruiseRampDistance, 1, cruiseMaxMultiplier);
	}

	private Vector3 ApplyCruise(Vector3 thrust)
	{
		var nearest = NearestSurface(_rb.position, out var nearestSurfaceDst);
		if (nearest == null)
		{
			return thrust;
		}

		_cruiseMultiplier = Mathf.Clamp(nearestSurfaceDst / cruiseRampDistance, 1, cruiseMaxMultiplier);

		var relativeVelocity = _rb.linearVelocity - nearest.Velocity;
		var dirToBody = (nearest.Position - _rb.position).normalized;
		var closingSpeed = Vector3.Dot(relativeVelocity, dirToBody);
		var available = thrustStrength * _cruiseMultiplier;

		// Deceleration needed to stop within the safe fraction of the remaining distance
		var stoppingDistance = Mathf.Max(1, nearestSurfaceDst * cruiseBrakeMargin);
		var required = closingSpeed > 0 ? closingSpeed * closingSpeed / (2 * stoppingDistance) : 0;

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
			var braking = Mathf.Min(required * 1.2f, available);
			return -relativeVelocity.normalized * braking;
		}

		return thrust * _cruiseMultiplier;
	}

	// For the HUD
	public bool CruiseEngaged => _cruiseEngaged && _shipIsPiloted;
	public float CruiseMultiplier => _cruiseMultiplier;
	public bool CruiseBraking => _cruiseBraking || Time.unscaledTime < _brakeLabelHoldUntil;
	public Vector3 ThrusterInput => _thrusterInput;

	/// Back to a free (dynamic) body, moving with the ground it was parked on
	public void Unpark()
	{
		if (!_parked)
		{
			return;
		}

		_parked = false;
		_settledFor = 0;
		_rb.isKinematic = false;
		_rb.linearVelocity = _parkedOn.VelocityAt(_rb.worldCenterOfMass);
		_rb.angularVelocity = _parkedOn.AngularVelocity;
	}

	/// Velocity of the ship's hull at a point: carried round by the ground while parked (a kinematic rigidbody doesn't
	/// report the velocity it is moved with), else the rigidbody's own
	public Vector3 VelocityAt(Vector3 point)
	{
		return _parked ? _parkedOn.VelocityAt(point) : _rb.GetPointVelocity(point);
	}

	/// Velocity of the ship as a whole (its centre of mass)
	public Vector3 Velocity => VelocityAt(_rb.worldCenterOfMass);

	/// Moves the ship instantly: rigidbody and transform together (so the physics step doesn't restore the old
	/// transform), with the given velocity and orientation. Cruise is switched off.
	public void TeleportTo(Vector3 position, Vector3 velocity, Quaternion rotation)
	{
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
	}

	private void TeleportToBody(CelestialBody body)
	{
		Unpark();
		_rb.linearVelocity = body.Velocity;
		var normalized = (transform.position - body.transform.position).normalized;
		_rb.MovePosition(body.transform.position + normalized * (body.radius * 2));
	}

	private int GetInputAxis(KeyCode negativeAxis, KeyCode positiveAxis)
	{
		var axis = 0;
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
		if (Universe.cheatsEnabled)
		{
			if (Input.GetKeyDown(KeyCode.Return) && IsPiloted && Time.timeScale != 0)
			{
				var locked = Hud.Instance ? Hud.Instance.LockedBody : null;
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
		_pilot = FindObjectOfType<PlayerController>();
		_shipIsPiloted = true;
		_pilot.Camera.transform.parent = camViewPoint;
		_pilot.Camera.transform.localPosition = Vector3.zero;
		_pilot.Camera.transform.localRotation = Quaternion.identity;
		_pilot.gameObject.SetActive(false);
		_hatchOpen = false;
		window.SetActive(false);
	}

	private void StopPilotingShip()
	{
		_shipIsPiloted = false;
		// Place the astronaut from the ship's physics pose, not its transform. The transform is interpolated and trails
		// the physics pose by up to one physics step, which at the ship's speed through the solar system is further
		// than the length of the cabin, so the astronaut appeared outside the ship.
		var seatLocalPos = transform.InverseTransformPoint(pilotSeatPoint.position);
		var seatLocalRot = Quaternion.Inverse(transform.rotation) * pilotSeatPoint.rotation;
		var seatPos = _rb.position + _rb.rotation * Vector3.Scale(seatLocalPos, transform.lossyScale);
		var seatRot = _rb.rotation * seatLocalRot;

		// The seat is tucked into the console, so standing up there would put the astronaut inside it (and the physics
		// engine would shove them into a corner). Step back from the seat to the first spot the capsule fits, facing
		// forward. Checked before the astronaut is switched on, so their own collider isn't in the way.
		var up = _rb.rotation * Vector3.up;
		var back = _rb.rotation * Vector3.back;
		var capsule = _pilot.GetComponent<CapsuleCollider>();
		var halfLine = Mathf.Max(0, capsule.height * 0.5f - capsule.radius);
		for (var step = 0f; step <= 4f; step += 0.1f)
		{
			var centre = seatPos + back * step;
			if (!Physics.CheckCapsule(centre + up * halfLine, centre - up * halfLine, capsule.radius, ~0, QueryTriggerInteraction.Ignore))
			{
				seatPos = centre;
				break;
			}
		}

		seatRot = Quaternion.LookRotation(_rb.rotation * Vector3.forward, up);
		_pilot.transform.SetPositionAndRotation(seatPos, seatRot);
		_pilot.gameObject.SetActive(true);
		_pilot.Rigidbody.position = seatPos;
		_pilot.Rigidbody.rotation = seatRot;
		_pilot.Rigidbody.linearVelocity = VelocityAt(seatPos);
		window.SetActive(true);
		_pilot.ExitFromSpaceship(_rb);
	}

	private void OnCollisionEnter(Collision other)
	{
		if (groundedMask == (groundedMask | (1 << other.gameObject.layer)))
		{
			_numCollisionTouches++;
		}
	}

	private void OnCollisionStay(Collision other)
	{
		if (groundedMask != (groundedMask | (1 << other.gameObject.layer)))
		{
			return;
		}

		// Only real contact counts. With speculative collision detection the physics engine also reports contacts
		// that the ship could reach within one step at its current speed, which near a fast-moving station is metres
		for (var i = 0; i < other.contactCount; i++)
		{
			if (other.GetContact(i).separation < 0.05f)
			{
				_touchingGround = true;
				_groundBody = other.collider.GetComponentInParent<CelestialBody>();
				return;
			}
		}
	}

	private void OnCollisionExit(Collision other)
	{
		if (groundedMask == (groundedMask | (1 << other.gameObject.layer)))
		{
			_numCollisionTouches--;
		}
	}

	public void SetVelocity(Vector3 velocity)
	{
		Unpark();
		_rb.linearVelocity = velocity;
	}

	public bool ShowHUD => _shipIsPiloted;

	public bool HatchOpen => _hatchOpen;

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
