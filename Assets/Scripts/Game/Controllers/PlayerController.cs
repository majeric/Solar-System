using UnityEngine;

public class PlayerController : GravityObject
{
	// Exposed variables
	[Header("Movement settings")] public float walkSpeed = 8;
	public float runSpeed = 14;
	public float jumpForce = 20;
	public float vSmoothTime = 0.1f;
	public float airSmoothTime = 0.5f;
	public float stickToGroundForce = 8;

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
	private bool _anchored;
	private Vector3 _anchorLocal;
	private bool _floatingFree;
	private bool _swimming;

	// Jetpack
	private bool _usingJetpack;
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
	}

	private void Update()
	{
		if (Time.timeScale == 0)
		{
			return;
		}

		HandleInput();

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

		if (_swimming)
		{
			// No jumping, jetpack or sticking to the ground while swimming (Space swims up instead)
			_usingJetpack = false;
			return;
		}

		if (_isGrounded)
		{
			if (Input.GetKeyDown(KeyCode.Space))
			{
				_rb.AddForce(transform.up * jumpForce, ForceMode.VelocityChange);
				_isGrounded = false;
			}
			else
			{
				// Apply small downward force to prevent player from bouncing when going down slopes
				_rb.AddForce(-transform.up * stickToGroundForce, ForceMode.VelocityChange);
			}
		}
		else
		{
			// Press (and hold) spacebar while above ground to engage jetpack
			if (Input.GetKeyDown(KeyCode.Space))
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
			var relativeVelocity = _rb.linearVelocity - _referenceBody.VelocityAt(_rb.position);
			// Don't cast ray down if player is jumping up from surface
			if (Vector3.Dot(relativeVelocity, transform.up) <= jumpForce * .5f)
			{
				RaycastHit hit;
				var offsetToFeet = feet.position - transform.position;
				var rayOrigin = _rb.position + offsetToFeet + transform.up * rayRadius;
				var rayDir = -transform.up;

				grounded = Physics.SphereCast(rayOrigin, rayRadius, rayDir, out hit, groundedRayDst, walkableMask);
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
		// Standing still on a spinning habitat's floor, stay put on it. Friction against a floor moving this fast lets the
		// astronaut creep a few metres a minute, so the spot on the floor is remembered in the habitat's own frame and
		// any drift from it is folded into this step's move (a millimetre or so)
		var anchorCorrection = Vector3.zero;
		if (habitat)
		{
			gravityOfNearestBody = -spinUp;
			nearestSurfaceDst = spinHeight;
			_referenceBody = habitat.Body;

			var idle = _isGrounded && _targetVelocity.sqrMagnitude < 1e-4f && _smoothVelocity.sqrMagnitude < 0.01f;
			if (idle)
			{
				if (!_anchored)
				{
					_anchorLocal = habitat.ToLocal(_rb.position);
					_anchored = true;
				}

				anchorCorrection = habitat.ToWorld(_anchorLocal) - _rb.position;
				anchorCorrection -= spinUp * Vector3.Dot(anchorCorrection, spinUp);   // height is the floor's business
			}
			else
			{
				_anchored = false;
			}
		}
		else
		{
			_anchored = false;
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

		// Move
		_rb.MovePosition(_rb.position + _smoothVelocity * Time.fixedDeltaTime + anchorCorrection);
	}

	private void HandleEditorInput()
	{
		if (Application.isEditor)
		{
			if (Input.GetKeyDown(KeyCode.O))
			{
				Debug.Log("Debug mode: Toggle freeze player");
				_debugPlayerFrozen = !_debugPlayerFrozen;
			}
		}
	}

	public void SetVelocity(Vector3 velocity)
	{
		_rb.linearVelocity = velocity;
	}

	public void ExitFromSpaceship()
	{
		_cam.transform.parent = transform;
		_cam.transform.localPosition = _cameraLocalPos;
		_smoothYaw = 0;
		_yaw = 0;
		_smoothPitch = _cam.transform.localEulerAngles.x;
		_pitch = _smoothPitch;
	}

	public Camera Camera => _cam;

	/// Jetpack fuel, 0..1
	public float JetpackFuel => _jetpackFuelPercent;


	public Rigidbody Rigidbody => _rb;
}