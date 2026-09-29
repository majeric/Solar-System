using UnityEngine;

public class PlayerController : GravityObject
{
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

	public float jetpackForce = 10;
	public float jetpackDuration = 2;
	public float jetpackRefuelTime = 2;
	public float jetpackRefuelDelay = 2;

	[Header("Floating in space")]
	[Tooltip("Degrees per second of roll with Q and E while floating free")]
	public float rollSpeed = 60;
	[Tooltip("Height above the nearest surface beyond which the astronaut floats free: no auto-righting, and Q/E roll")]
	public float freeFloatHeight = 50;
	[Tooltip("How quickly the astronaut turns upright again when coming back near a surface")]
	public float uprightSpeed = 2;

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
	private Vector3 _groundNormal = Vector3.up;
	private float _lastFootContactTime = -1;
	private Vector3 _footContactNormal;
	private Rigidbody _footContactBody;
	private CapsuleCollider _capsule;
	private bool _wasGrounded;
	private float _lastJumpTime = -1;

	// Steep surfaces touched in the last physics step (walls, and ledges low enough to step onto), from the collision
	// callbacks; used and cleared by the next FixedUpdate
	private const int MaxWallContacts = 16;
	private readonly Vector3[] _wallNormals = new Vector3[MaxWallContacts];
	private readonly Vector3[] _wallVelocities = new Vector3[MaxWallContacts];   // each wall's own velocity where touched
	// The vehicle last touched (the ship, a monorail car): floating in its cabin, speeds are measured against it, not
	// against the planet below, which moves at hundreds of metres a second relative to a ship in orbit
	private Rigidbody _vehicle;
	private float _footVehicleTime = -1;   // when a vehicle's floor was last among the feet's contacts
	private int _wallCount;
	// For the physics tests' reports: whether the last step was on the ground, in the air or swimming, and what it
	// measured its speed against
	[System.NonSerialized] public string debugMode;
	/// For the physics tests: a world-space direction to walk in, used instead of the keys while it is set
	[System.NonSerialized] public Vector3 scriptedWalk;
	private UnityEngine.Object _debugGround;
	private string _debugGroundKind;
	public string debugGround => _debugGround ? _debugGroundKind + _debugGround.name : _debugGroundKind + "none";
	private bool _anchored;
	private Vector3 _anchorLocal;
	private bool _floatingFree;
	private bool _swimming;

	// Jetpack
	private bool _usingJetpack;
	private bool _spacePressed;   // latched in Update: GetKeyDown in FixedUpdate misses presses when frames outpace physics
	private float _jetpackFuelPercent = 1;
	private float _lastJetpackUseTime;

	private CelestialBody _referenceBody;

	private Camera _cam;
	private bool _readyToFlyShip;
	private bool _debugPlayerFrozen;
	private Animator _animator;

	private void Awake()
	{
		_cam = GetComponentInChildren<Camera>();
		_cameraLocalPos = _cam.transform.localPosition;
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
		_spacePressed |= Input.GetKeyDown(KeyCode.Space);

		// Refuel jetpack
		if (Time.time - _lastJetpackUseTime > jetpackRefuelDelay)
		{
			_jetpackFuelPercent = Mathf.Clamp01(_jetpackFuelPercent + Time.deltaTime / jetpackRefuelTime);
		}

		// Handle animations
		var currentSpeed = _smoothVelocity.magnitude;
		var animationSpeedPercent = currentSpeed <= walkSpeed ? currentSpeed / walkSpeed / 2 : currentSpeed / runSpeed;
		_animator.SetBool("Grounded", _isGrounded);
		_animator.SetFloat("Speed", animationSpeedPercent);
	}

	private void HandleInput()
	{
		HandleEditorInput();

		// Look input
		_yaw += Input.GetAxisRaw("Mouse X") * inputSettings.mouseSensitivity / 10 * mouseSensitivityMultiplier;
		_pitch -= Input.GetAxisRaw("Mouse Y") * inputSettings.mouseSensitivity / 10 * mouseSensitivityMultiplier;
		_pitch = Mathf.Clamp(_pitch, pitchMinMax.x, pitchMinMax.y);
		var mouseSmoothTime = Mathf.Lerp(0.01f, maxMouseSmoothTime, inputSettings.mouseSmoothing);
		_smoothPitch = Mathf.SmoothDampAngle(_smoothPitch, _pitch, ref _pitchSmoothV, mouseSmoothTime);
		_smoothYawOld = _smoothYaw;
		_smoothYaw = Mathf.SmoothDampAngle(_smoothYaw, _yaw, ref _yawSmoothV, mouseSmoothTime);

		// Movement input
		_isGrounded = IsGrounded();
		var input = new Vector3(Input.GetAxisRaw("Horizontal"), 0, Input.GetAxisRaw("Vertical"));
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
			var vertical = (Input.GetKey(KeyCode.Space) ? 1 : 0) - (Input.GetKey(KeyCode.LeftControl) ? 1 : 0);
			_targetVelocity = (_cam.transform.TransformDirection(input.normalized) + transform.up * vertical * 0.8f) * swimSpeed;
			_smoothVelocity = Vector3.SmoothDamp(_smoothVelocity, _targetVelocity, ref _smoothVRef, vSmoothTime);
			return;
		}

		var running = Input.GetKey(KeyCode.LeftShift);
		_targetVelocity = transform.TransformDirection(input.normalized) * (running ? runSpeed : walkSpeed);
		_smoothVelocity = Vector3.SmoothDamp(_smoothVelocity, _targetVelocity, ref _smoothVRef, _isGrounded ? vSmoothTime : airSmoothTime);
	}

	private void HandleMovement()
	{
		if (!_debugPlayerFrozen && Time.timeScale > 0)
		{
			_cam.transform.localEulerAngles = Vector3.right * _smoothPitch;
			transform.Rotate(Vector3.up * Mathf.DeltaAngle(_smoothYawOld, _smoothYaw), Space.Self);

			// Roll (Q/E) around the view direction while floating free
			if (_floatingFree)
			{
				var roll = (Input.GetKey(KeyCode.Q) ? 1 : 0) - (Input.GetKey(KeyCode.E) ? 1 : 0);
				if (roll != 0)
				{
					var rotation = Quaternion.AngleAxis(roll * rollSpeed * Time.fixedDeltaTime, _cam.transform.forward);
					transform.rotation = rotation * transform.rotation;
				}
			}
		}

		var spacePressed = _spacePressed;
		_spacePressed = false;

		if (_swimming)
		{
			// No jumping, jetpack or sticking to the ground while swimming (Space swims up instead)
			_usingJetpack = false;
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

		if (_usingJetpack && Input.GetKey(KeyCode.Space) && _jetpackFuelPercent > 0)
		{
			_lastJetpackUseTime = Time.time;
			_jetpackFuelPercent -= Time.deltaTime / jetpackDuration;
			_rb.AddForce(transform.up * jetpackForce, ForceMode.Acceleration);
		}
		else
		{
			_usingJetpack = false;
		}
	}

	private bool IsGrounded()
	{
		// Sphere must not overlay terrain at origin otherwise no collision will be detected
		// so rayRadius should not be larger than controller's capsule collider radius
		const float rayRadius = .3f;
		const float groundedRayDst = .2f;
		var grounded = false;

		if (_referenceBody)
		{
			// Standing in a space elevator car, measured against the car: it climbs the ribbon at over a hundred metres a
			// second, which against the planet reads as a jump and would never let a rider stand
			var ground = _referenceBody.VelocityAt(_rb.position);
			if (_footContactBody && Time.time - _lastFootContactTime < 0.1f && _footContactBody.TryGetComponent(out ElevatorCar lift))
			{
				ground = lift.VelocityAt(_rb.position);
			}

			var relativeVelocity = _rb.linearVelocity - ground;
			// Don't cast ray down if player is jumping up from surface
			if (Vector3.Dot(relativeVelocity, transform.up) <= jumpForce * .5f)
			{
				RaycastHit hit;
				var rayOrigin = Bottom + transform.up * rayRadius;
				var rayDir = -transform.up;

				var minUp = Mathf.Cos(maxSlopeAngle * Mathf.Deg2Rad);
				if (Physics.SphereCast(rayOrigin, rayRadius, rayDir, out hit, groundedRayDst, walkableMask, QueryTriggerInteraction.Ignore) &&
				    Vector3.Dot(hit.normal, transform.up) >= minUp)
				{
					grounded = true;
					_groundNormal = hit.normal;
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

		var bodies = NBodySimulation.Bodies;
		var gravityOfNearestBody = Vector3.zero;
		var nearestSurfaceDst = float.MaxValue;

		// Gravity
		foreach (var body in bodies)
		{
			var sqrDst = (body.Position - _rb.position).sqrMagnitude;
			var forceDir = (body.Position - _rb.position).normalized;
			var acceleration = forceDir * Universe.gravitationalConstant * body.Mass / sqrDst;
			_rb.AddForce(acceleration, ForceMode.Acceleration);

			var dstToSurface = Mathf.Sqrt(sqrDst) - body.radius;

			// Find body with strongest gravitational pull 
			if (dstToSurface < nearestSurfaceDst)
			{
				nearestSurfaceDst = dstToSurface;
				gravityOfNearestBody = acceleration;
				_referenceBody = body;
			}
		}

		_rb.AddForce(LiquidBody.CalculateAcceleration(_rb.position, _rb.linearVelocity), ForceMode.Acceleration);

		// Inside a spinning habitat's ring, "down" is outwards from the spin axis, towards the floor. There is no extra
		// force for it: the floor carries the astronaut round and pushes back on them (see SpinHabitat)
		var habitat = SpinHabitat.Containing(_rb.position, out var spinUp, out var spinHeight);
		if (habitat)
		{
			gravityOfNearestBody = -spinUp;
			nearestSurfaceDst = spinHeight;
			_referenceBody = habitat.Body;
		}

		// Rotate to align with gravity up, unless floating free well above any surface (then the astronaut keeps whatever
		// orientation it has, and can roll). Coming back near a surface, it turns upright smoothly rather than snapping.
		_floatingFree = !_isGrounded && !_swimming && nearestSurfaceDst > freeFloatHeight;
		if (!_floatingFree)
		{
			var gravityUp = -gravityOfNearestBody.normalized;
			var upright = Quaternion.FromToRotation(transform.up, gravityUp) * transform.rotation;
			var nearSurface = _isGrounded || nearestSurfaceDst < freeFloatHeight * 0.5f;
			transform.rotation = nearSurface ? upright : Quaternion.Slerp(transform.rotation, upright, Time.fixedDeltaTime * uprightSpeed);
		}

		Move(habitat ? habitat : RotatingFrame.Of(_referenceBody) as IRotatingFrame);
		_wallCount = 0;
	}

	/// Walking is done with velocity, never by moving the body's position: the physics engine then stops the capsule at
	/// walls, rather than it being teleported into them and pushed back out (sometimes through the far side, or up and
	/// over a steep face). Speeds are relative to the ground underfoot: a turning planet or habitat, or the ship.
	private void Move(IRotatingFrame turningGround)
	{
		var up = transform.up;
		var dt = Time.fixedDeltaTime;

		// The ground's velocity under us: a planet or habitat knows its own (its kinematic rigidbody may report none);
		// anything else, like the ship, from its rigidbody
		var touching = _footContactBody && Time.time - _lastFootContactTime < 0.1f ? _footContactBody : null;

		// Standing in a monorail car or a space elevator car: it is the ground, and the frame to hold our place in, not
		// the ring or the planet outside it
		if (touching && touching.TryGetComponent(out FairWeather.MonorailCar ridden)) turningGround = ridden;
		else if (touching && touching.TryGetComponent(out ElevatorCar lift)) turningGround = lift;
		var inVehicle = !touching && _vehicle && (_vehicle.position - _rb.position).sqrMagnitude < VehicleReach * VehicleReach;
		var under = touching ? VelocityOf(touching, _rb.position)
			: inVehicle ? VelocityOf(_vehicle, _rb.position)
			: _referenceBody ? _referenceBody.VelocityAt(_rb.position) : Vector3.zero;
		var relative = _rb.linearVelocity - under;
		_debugGround = touching ? touching : inVehicle ? (UnityEngine.Object)_vehicle : _referenceBody;
		_debugGroundKind = touching ? "" : inVehicle ? "vehicle " : "reference ";

		// Where the player wants to go, with any push into a wall taken out: pushed into a steep face, the engine
		// deflects the capsule along it, and that is how it climbed. A low ledge ahead with room above is stepped onto.
		var wish = _smoothVelocity;
		var stepping = false;
		var minUp = Mathf.Cos(maxSlopeAngle * Mathf.Deg2Rad);
		wish = ClipAgainstWalls(wish, up, _isGrounded && !_swimming, ref stepping);

		if (_swimming || !_isGrounded)
		{
			// Swimming or in the air: steer by accelerating towards the wished-for velocity, without killing momentum
			// (a jump keeps its run-up, the water's drag slows a swimmer)
			var wishSpeed = wish.magnitude;
			if (wishSpeed > 1e-3f)
			{
				var direction = wish / wishSpeed;
				var along = Vector3.Dot(relative, direction);
				if (along < wishSpeed)
				{
					_rb.linearVelocity += direction * Mathf.Min(airAcceleration * dt, wishSpeed - along);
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
			    Physics.SphereCast(Bottom + up * 0.3f, 0.3f, -up, out var below, 0.3f + 0.6f, walkableMask, QueryTriggerInteraction.Ignore) &&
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
		var normal = Vector3.Dot(_groundNormal, up) >= minUp ? _groundNormal : up;
		var alongGround = Vector3.zero;
		if (wish.sqrMagnitude > 1e-6f)
		{
			alongGround = Vector3.ProjectOnPlane(wish, normal).normalized * wish.magnitude;
		}

		var velocity = under + alongGround - normal * groundPush;
		if (stepping)
		{
			// Lift over the ledge: enough upward speed to clear it
			var rise = Vector3.Dot(velocity - under, up);
			velocity += up * Mathf.Max(0, Mathf.Sqrt(2 * 10 * stepHeight) - rise);
		}

		// Standing still on turning ground (a habitat's floor, a rotating planet), hold the spot in the ground's own
		// frame, so rounding errors don't let the astronaut creep
		var idle = _targetVelocity.sqrMagnitude < 1e-4f && _smoothVelocity.sqrMagnitude < 0.01f;
		if (turningGround != null && idle)
		{
			if (!_anchored)
			{
				_anchorLocal = turningGround.ToLocal(_rb.position);
				_anchored = true;
			}

			var drift = turningGround.ToWorld(_anchorLocal) - _rb.position;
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
	/// wall, if allowed). Repeated for the worst wall each time: in a corner, sliding off one wall can push into another.
	private Vector3 ClipAgainstWalls(Vector3 v, Vector3 up, bool allowSteps, ref bool stepping)
	{
		for (var pass = 0; pass < 4; pass++)
		{
			var worst = 0f;
			var worstAcross = Vector3.zero;
			for (var i = 0; i < _wallCount; i++)
			{
				var across = Vector3.ProjectOnPlane(_wallNormals[i], up);
				if (across.sqrMagnitude < 1e-4f)
				{
					continue;
				}

				across.Normalize();
				var into = Vector3.Dot(v, across);
				if (into >= 0)
				{
					continue;
				}

				if (allowSteps && IsStep(across, up))
				{
					stepping = true;
					continue;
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
		for (var i = 0; i < _wallCount; i++)
		{
			var across = Vector3.ProjectOnPlane(_wallNormals[i], up);
			if (across.sqrMagnitude < 1e-4f)
			{
				continue;
			}

			across.Normalize();
			var into = Vector3.Dot(v - _wallVelocities[i], across);
			if (into < 0)
			{
				v -= across * into;
			}
		}

		return v;
	}

	private const float VehicleReach = 30;

	/// The velocity of something at a point on it: a planet or habitat, the ship, the monorail's cars and the asteroid
	/// belt's rocks know their own (their kinematic or parked rigidbodies may report none); anything else from its rigidbody
	public static Vector3 VelocityOf(Rigidbody body, Vector3 point)
	{
		if (body.TryGetComponent(out CelestialBody celestial)) return celestial.VelocityAt(point);
		if (body.TryGetComponent(out Ship ship)) return ship.VelocityAt(point);
		if (body.TryGetComponent(out FairWeather.MonorailCar car)) return car.VelocityAt(point);
		if (body.TryGetComponent(out ElevatorCar lift)) return lift.VelocityAt(point);
		if (body.TryGetComponent(out Asteroids.AsteroidProxy rock)) return rock.VelocityAt(point);
		return body.GetPointVelocity(point);
	}

	/// The bottom of the capsule, at the physics position (the feet marker isn't reliably placed on every prefab)
	private Vector3 Bottom => _rb.position + transform.rotation * (_capsule.center - Vector3.up * (_capsule.height * 0.5f));

	/// Whether the wall facing across is a ledge low enough to step onto: something there just above the feet, and room
	/// above the step height for the capsule to go forward. Tested with rays rather than the contact point, which on
	/// fast-moving ground (a spinning habitat's floor moves ~100 m/s) is reported where the ground was a step ago.
	private bool IsStep(Vector3 across, Vector3 up)
	{
		var reach = _capsule.radius + 0.3f;
		var low = Physics.Raycast(Bottom + up * 0.05f, -across, reach, ~0, QueryTriggerInteraction.Ignore);
		var high = Physics.Raycast(Bottom + up * (stepHeight + 0.05f), -across, reach, ~0, QueryTriggerInteraction.Ignore);
		return low && !high;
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
		var up = transform.up;
		var minUp = Mathf.Cos(maxSlopeAngle * Mathf.Deg2Rad);
		var walkable = (walkableMask.value & (1 << collision.gameObject.layer)) != 0;
		for (var i = 0; i < collision.contactCount; i++)
		{
			var contact = collision.GetContact(i);
			// Only real touches: speculative contacts are reported ahead of time, some far from the capsule (a big
			// moving mesh like the ring reports its side walls, 200 m away), and they'd stop the astronaut dead
			if (contact.separation > 0.05f)
			{
				continue;
			}

			var vehicle = collision.rigidbody && (collision.rigidbody.GetComponent<Ship>() || collision.rigidbody.GetComponent<FairWeather.MonorailCar>() ||
			                                         collision.rigidbody.GetComponent<ElevatorCar>());
			if (vehicle)
			{
				_vehicle = collision.rigidbody;
			}

			if (Vector3.Dot(contact.normal, up) >= minUp)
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
					_footContactNormal = contact.normal;
					_footContactBody = collision.rigidbody;
				}
			}
			else if (_wallCount < MaxWallContacts)
			{
				_wallNormals[_wallCount] = contact.normal;
				_wallVelocities[_wallCount] = collision.rigidbody ? VelocityOf(collision.rigidbody, contact.point)
					: _referenceBody ? _referenceBody.VelocityAt(contact.point) : Vector3.zero;
				_wallCount++;
			}
		}
	}

	private void HandleEditorInput()
	{
		if (Application.isEditor && DebugTools.Enabled)
		{
			if (Input.GetKeyDown(KeyCode.O))
			{
				Debug.Log("Debug mode: Toggle freeze player");
				_debugPlayerFrozen = !_debugPlayerFrozen;
			}
		}
	}

	/// Used when teleporting the astronaut: also forgets what it was standing on, whose velocity far from here (on
	/// a spinning habitat, its spin times the distance) would otherwise be applied for a step
	public void SetVelocity(Vector3 velocity)
	{
		ForgetGround();
		_rb.linearVelocity = velocity;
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
	}

	private void ForgetGround()
	{
		_anchored = false;
		_footContactBody = null;
		_vehicle = null;
		_lastFootContactTime = -1;
		_wallCount = 0;
		_wasGrounded = false;
	}

	public Camera Camera => _cam;

	/// Jetpack fuel, 0..1
	public float JetpackFuel => _jetpackFuelPercent;

	// For the suit's sounds (PlayerSounds): the jetpack firing, and footsteps by the walk's own speed over the ground
	public bool UsingJetpack => _usingJetpack;
	public bool Grounded => _isGrounded;
	public bool Swimming => _swimming;
	public Vector3 WalkVelocity => _smoothVelocity;


	public Rigidbody Rigidbody => _rb;
}