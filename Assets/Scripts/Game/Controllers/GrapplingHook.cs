using UnityEngine;

/// Grappling hook for the astronaut. Press the button to fire a line along the view; the hook flies out, catches on the
/// first thing it hits (a planet, a moon, the ship) and reels the astronaut in towards that point. Press again to let
/// go. The anchor is stored relative to whatever it hit, so it moves (and spins) with it, and the pull works relative
/// to that body's velocity, so reeling in to a moving ship or an orbiting moon behaves the same as to still ground.
/// Added to the player automatically, so every scene with a player has it.
[RequireComponent(typeof(PlayerController))]
public class GrapplingHook : MonoBehaviour
{
	public KeyCode button = KeyCode.Mouse1;
	[Tooltip("Furthest the hook can reach, in metres")]
	public float range = 400;
	[Tooltip("How fast the hook flies out, in metres per second")]
	public float hookSpeed = 500;
	[Tooltip("Top speed of the reel-in, relative to what the hook is attached to")]
	public float reelSpeed = 40;
	[Tooltip("Strongest pull the line can apply, in m/s²; also sets how early the reel slows down on arrival")]
	public float maxPull = 60;
	[Tooltip("The reel stops pulling this far from the anchor and holds the astronaut there")]
	public float stopDistance = 2;

	/// Room for every hit along the aim, reused so firing doesn't allocate
	private static readonly RaycastHit[] Hits = new RaycastHit[256];

	[Header("Line")] public Color lineColour = new(0.95f, 0.85f, 0.55f);
	public float lineWidth = 0.04f;

	private enum State
	{
		Idle,
		Flying,
		Attached,
		Retracting
	}

	private State _state;
	private PlayerController _player;
	private Rigidbody _rb;
	private LineRenderer _line;

	// The anchor, in the local space of what the hook hit
	private Transform _anchorTransform;
	private Vector3 _anchorLocal;
	private CelestialBody _anchorBody;
	private Rigidbody _anchorRigidbody;

	// Flight: how far along the line the hook has travelled, and where it's heading when it misses
	private float _hookTravel;
	private float _targetDistance;
	private Vector3 _missDirection;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	private static void AddToPlayers()
	{
		UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
		UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
		AddToPlayersInScene();
	}

	private static void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
	{
		AddToPlayersInScene();
	}

	private static void AddToPlayersInScene()
	{
		foreach (PlayerController player in FindObjectsByType<PlayerController>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID))
		{
			if (!player.GetComponent<GrapplingHook>())
			{
				player.gameObject.AddComponent<GrapplingHook>();
			}
		}
	}

	private void Awake()
	{
		_player = GetComponent<PlayerController>();
		_rb = GetComponent<Rigidbody>();

		GameObject lineObject = new GameObject("Grapple Line");
		lineObject.transform.SetParent(transform, false);
		_line = lineObject.AddComponent<LineRenderer>();
		_line.positionCount = 2;
		_line.useWorldSpace = true;
		_line.startWidth = _line.endWidth = lineWidth;
		_line.material = new Material(Shader.Find("Sprites/Default")) { hideFlags = HideFlags.DontSave };
		_line.startColor = _line.endColor = lineColour;
		_line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
		_line.receiveShadows = false;
		_line.enabled = false;
	}

	private void Update()
	{
		if (Time.timeScale > 0 && Input.GetKeyDown(button))
		{
			if (_state == State.Idle)
			{
				Fire();
			}
			else
			{
				Release();
			}
		}

		// Hook in flight (visual only; the target was found when it was fired)
		if (_state == State.Flying || _state == State.Retracting)
		{
			float step = hookSpeed * Time.deltaTime;
			_hookTravel += _state == State.Flying ? step : -step * 1.5f;
			if (_state == State.Flying && _hookTravel >= _targetDistance)
			{
				_hookTravel = _targetDistance;
				_state = _anchorTransform ? State.Attached : State.Retracting;
				if (_state == State.Attached)
				{
					GameSounds.GrappleAttached(_player);
				}
			}
			else if (_state == State.Retracting && _hookTravel <= 0)
			{
				_state = State.Idle;
			}
		}

		// The anchor went away (e.g. the ship was destroyed or the object disabled)
		if ((_state == State.Attached || _state == State.Flying) && _anchorTransform == null && _targetDistance < range)
		{
			Release();
		}
	}

	private void FixedUpdate()
	{
		if (_state != State.Attached)
		{
			return;
		}

		Vector3 anchor = AnchorPosition();
		Vector3 toAnchor = anchor - _rb.position;
		float distance = toAnchor.magnitude;
		Vector3 anchorVelocity = AnchorVelocity(anchor);

		// Reel in at up to reelSpeed relative to the anchor, slowing on arrival so the astronaut stops rather than
		// slamming in, then hold position at the anchor. The pull is capped, so the line can't yank instantly.
		Vector3 desiredVelocity = anchorVelocity;
		if (distance > stopDistance)
		{
			float arriveSpeed = Mathf.Sqrt(2 * maxPull * 0.5f * (distance - stopDistance));
			desiredVelocity += toAnchor / distance * Mathf.Min(reelSpeed, arriveSpeed);
		}

		Vector3 pull = Vector3.ClampMagnitude((desiredVelocity - _rb.linearVelocity) / Time.fixedDeltaTime, maxPull);
		_rb.AddForce(pull, ForceMode.Acceleration);
	}

	private void LateUpdate()
	{
		if (_state == State.Idle)
		{
			_line.enabled = false;
			return;
		}

		// From just below and to the side of the eyes to the hook
		Transform cam = _player.Camera.transform;
		Vector3 start = cam.position + cam.right * 0.2f - cam.up * 0.25f;
		Vector3 hookEnd = _anchorTransform ? AnchorPosition() : cam.position + _missDirection * _targetDistance;
		Vector3 end = start + (hookEnd - start).normalized * Mathf.Min(_hookTravel, (hookEnd - start).magnitude);
		if (_state == State.Attached)
		{
			end = hookEnd;
		}

		_line.enabled = true;
		_line.SetPosition(0, start);
		_line.SetPosition(1, end);
	}

	private void OnDisable()
	{
		// Getting into the ship (the player object is disabled) lets go
		Release();
		_state = State.Idle;
		if (_line)
		{
			_line.enabled = false;
		}
	}

	private void Fire()
	{
		Transform cam = _player.Camera.transform;
		_missDirection = cam.forward;
		_hookTravel = 0;
		_anchorTransform = null;

		// The first thing along the view that isn't the astronaut
		int count = Physics.RaycastNonAlloc(cam.position, cam.forward, Hits, range, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
		float best = float.MaxValue;
		RaycastHit found = default;
		for (int i = 0; i < count; i++)
		{
			RaycastHit hit = Hits[i];
			if (hit.distance < best && !hit.collider.transform.IsChildOf(transform))
			{
				best = hit.distance;
				found = hit;
			}
		}

		if (found.collider)
		{
			_anchorTransform = found.collider.transform;
			_anchorLocal = _anchorTransform.InverseTransformPoint(found.point);
			_anchorBody = found.collider.GetComponentInParent<CelestialBody>();
			_anchorRigidbody = found.rigidbody;
			_targetDistance = found.distance;
		}
		else
		{
			_targetDistance = range;
		}

		_state = State.Flying;
		GameSounds.GrappleFired(_player);
	}

	private void Release()
	{
		if (_state == State.Idle)
		{
			return;
		}

		// Reel the line back in from wherever the hook is now
		if (_anchorTransform && _player && _player.Camera)
		{
			Vector3 cam = _player.Camera.transform.position;
			Vector3 toHook = AnchorPosition() - cam;
			_missDirection = toHook.normalized;
			_targetDistance = toHook.magnitude;
			_hookTravel = Mathf.Min(_hookTravel, _targetDistance);
		}

		_anchorTransform = null;
		_anchorBody = null;
		_anchorRigidbody = null;
		_state = State.Retracting;
	}

	private Vector3 AnchorPosition()
	{
		return _anchorTransform.TransformPoint(_anchorLocal);
	}

	/// The velocity of the anchor point itself, spin included. (It used to be a body's orbital velocity alone: hooked
	/// onto the space elevator's dock, 8 km up and swinging round with Humble Abode's spin, the reel held the astronaut
	/// still against the planet's centre while the dock moved away from them)
	private Vector3 AnchorVelocity(Vector3 anchor)
	{
		if (_anchorRigidbody)
		{
			return PlayerController.VelocityOf(_anchorRigidbody, anchor);
		}
		return _anchorBody ? _anchorBody.VelocityAt(anchor) : Vector3.zero;
	}
}
