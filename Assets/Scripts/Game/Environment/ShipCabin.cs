using System.Collections.Generic;
using UnityEngine;

/// The ship's cabin as a space of its own. Shut, it holds the life support's air, whatever is outside. Open, it takes
/// whatever is outside the hatch: vacuum in space or on an airless body, the planet's air, and a liquid or a star's
/// plasma pours in and fills it (a few seconds to fill; once shut again, the pumps clear it). Surroundings.At asks
/// here for any point inside the cabin; CabinFlood draws the liquid filling it.
/// Added to every ship when a scene loads (the crew's and the shuttle: each has its own air).
[RequireComponent(typeof(Ship))]
public class ShipCabin : MonoBehaviour
{
	/// The crew's ship's cabin (the jalopy's)
	public static ShipCabin Instance { get; private set; }

	private static readonly List<ShipCabin> Cabins = new();

	/// A ship's cabin
	public static ShipCabin Of(Ship ship) => ship ? ship.GetComponent<ShipCabin>() : null;

	/// The cabin a physics position is in, if any: any ship's
	public static ShipCabin Containing(Vector3 point)
	{
		foreach (ShipCabin cabin in Cabins)
		{
			if (cabin.Contains(point))
			{
				return cabin;
			}
		}
		return null;
	}

	[Tooltip("Seconds for a liquid (or plasma) to fill the cabin through the open hatch")]
	public float fillTime = 3;
	[Tooltip("Seconds for the pumps to clear it once the hatch is shut")]
	public float drainTime = 8;

	private Ship _ship;
	private readonly List<Collider> _hull = new();
	private Bounds _localBounds;
	private float _reach;
	private float _flood;
	private Surroundings.Conditions _floodedWith;
	private Surroundings.Conditions _conditions;

	/// How often the outside is asked about (s). What waits past an open door, or the sunlight on a shut hull, changes
	/// slowly, and the door shuts itself on take-off, so an open door means parked or docked; the cabins take turns, no
	/// more than one asking in a frame (Majeric, 2026-10-26: "we don't have to do an update every frame... like one per
	/// second"). Opening or shutting the door, or docking, asks at once
	public const float RefreshEvery = 1;

	private Surroundings.Conditions _outside;
	private float _nextRefresh;
	private bool _refreshedSealed;
	private AirlockPort _refreshedPort;
	private static int _lastRefreshFrame = -1;

	// The last containment test, as the HUD, the flood effect and sound may ask about the same point in a frame
	private int _testFrame = -1;
	private Vector3 _testPoint;
	private bool _testInside;

	private static readonly Vector3[] Axes = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	private static void Install()
	{
		UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
		UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
		AddToShip();
	}

	private static void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
	{
		AddToShip();
	}

	private static void AddToShip()
	{
		// On every ship: the crew's and any other craft (the shuttle)
		foreach (Ship ship in FindObjectsByType<Ship>(FindObjectsSortMode.InstanceID))
		{
			if (!ship.GetComponent<ShipCabin>())
			{
				ship.gameObject.AddComponent<ShipCabin>();
			}
		}
	}

	/// Whether the cabin is closed to the outside: the door is shut. Docked through an airlock with the door open, the
	/// cabin is open, but onto the station's air (see Update), not the vacuum round the ship
	public bool Sealed => !_ship.HatchOpen;

	public Ship Ship => _ship;

	/// What the cabin is full of now
	public Surroundings.Conditions Conditions => _conditions;

	/// How full of liquid (or plasma) the cabin is, 0..1, and with what
	public float Flood => _flood;
	public Surroundings.Conditions FloodedWith => _floodedWith;

	/// Where the outside gets in: the door, in the ship's physics pose (the rendered door trails it by up to a step,
	/// which docked at a turning station is metres, and an airlock's collar is only a metre or two long)
	public Vector3 HatchPoint
	{
		get
		{
			Rigidbody rb = _ship.Rigidbody;
			Vector3 door = _ship.DoorTransform ? _ship.DoorTransform.position : transform.position;
			if (!rb)
			{
				return door;
			}
			return rb.position + rb.rotation * Vector3.Scale(transform.InverseTransformPoint(door), transform.lossyScale);
		}
	}

	private void OnEnable()
	{
		Cabins.Add(this);
		if (_ship && _ship.crewShip)
		{
			Instance = this;
		}
	}

	private void OnDisable()
	{
		Cabins.Remove(this);
		if (Instance == this)
		{
			Instance = null;
		}
	}

	private void Awake()
	{
		_ship = GetComponent<Ship>();
	}

	private void Start()
	{

		// The hull: the ship's own solid colliders (its triggers are the interactables)
		Rigidbody body = _ship.Rigidbody;
		Vector3 min = Vector3.one * float.MaxValue;
		Vector3 max = Vector3.one * float.MinValue;
		foreach (Collider collider in GetComponentsInChildren<Collider>(true))
		{
			if (collider.isTrigger || (body && collider.attachedRigidbody && collider.attachedRigidbody != body))
			{
				continue;
			}
			_hull.Add(collider);

			// Its extent in the ship's own frame, from the corners of its own shape's box carried through the transforms (a
			// loose fit, only a first check). Not from its world bounds: those are the physics scene's, which can lag the
			// transforms, and with the network's passenger the cabin's box came out 19 m above the cabin, so nothing was
			// ever inside (2026-10-06)
			if (!ShapeBounds(collider, out Bounds shape))
			{
				continue;
			}
			for (int i = 0; i < 8; i++)
			{
				Vector3 corner = shape.center + Vector3.Scale(shape.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
				Vector3 local = transform.InverseTransformPoint(collider.transform.TransformPoint(corner));
				min = Vector3.Min(min, local);
				max = Vector3.Max(max, local);
			}
		}

		if (min.x <= max.x)
		{
			_localBounds.SetMinMax(min, max);
			_reach = _localBounds.size.magnitude;
		}

		_conditions = Surroundings.SealedCabin(transform.position);
	}

	private void Update()
	{
		if (!_ship)
		{
			return;
		}

		// What's outside, asked again once a second (one cabin a frame), or at once when the door or the docking changes
		AirlockPort port = AirlockPort.DockedAt(_ship);
		bool changed = Sealed != _refreshedSealed || port != _refreshedPort;
		if (changed || (Time.time >= _nextRefresh && _lastRefreshFrame != Time.frameCount))
		{
			_outside = port ? port.AirAt(HatchPoint) : Surroundings.Outside(HatchPoint);
			_refreshedSealed = Sealed;
			_refreshedPort = port;
			_nextRefresh = Time.time + RefreshEvery;
			_lastRefreshFrame = Time.frameCount;
		}

		// A liquid, a gas giant's gas or a star's plasma at the open hatch pours in; shut, the pumps clear it
		Surroundings.Conditions outside = _outside;
		bool pouring = !Sealed && outside.Fills;
		if (pouring)
		{
			_floodedWith = outside;
		}
		_flood = Mathf.MoveTowards(_flood, pouring ? 1 : 0, Time.deltaTime / Mathf.Max(0.01f, pouring ? fillTime : drainTime));

		if (!Sealed)
		{
			// Open: the outside's conditions, though in vacuum the cabin's walls keep the life support's warmth for a while
			_conditions = outside;
			if (outside.medium == Medium.Vacuum)
			{
				_conditions.surfaceTemperature = Surroundings.CabinTemperature;
			}
		}
		else if (_flood > 0.5f)
		{
			_conditions = _floodedWith;
		}
		else
		{
			_conditions = Surroundings.SealedCabin(outside);
		}

		_conditions.inCabin = true;
		_conditions.cabinSealed = Sealed;
	}

	/// Whether a physics position (a rigidbody's) is inside the cabin: within the hull on at least five of the six
	/// sides, measured along the ship's own axes. The sixth side allows for the open hatch (or the windscreen, which is
	/// switched off while piloting). Only the ship's colliders count, so the ground under a parked ship doesn't.
	public bool Contains(Vector3 point)
	{
		if (!_ship || _hull.Count == 0)
		{
			return false;
		}
		if (_testFrame == Time.frameCount && _testPoint == point)
		{
			return _testInside;
		}

		Rigidbody rb = _ship.Rigidbody;
		Vector3 position = rb ? rb.position : transform.position;
		Quaternion rotation = rb ? rb.rotation : transform.rotation;
		bool inside = false;
		Vector3 local = Quaternion.Inverse(rotation) * (point - position);
		Vector3 scale = transform.lossyScale;
		local = new Vector3(local.x / scale.x, local.y / scale.y, local.z / scale.z);
		if (_localBounds.Contains(local))
		{
			int enclosed = 0;
			foreach (Vector3 axis in Axes)
			{
				Ray ray = new Ray(point, rotation * axis);
				foreach (Collider collider in _hull)
				{
					if (collider && collider.enabled && collider.gameObject.activeInHierarchy && collider.Raycast(ray, out _, _reach))
					{
						enclosed++;
						break;
					}
				}
			}

			inside = enclosed >= 5;
		}

		_testFrame = Time.frameCount;
		_testPoint = point;
		_testInside = inside;
		return inside;
	}

	/// A collider's shape's box in its own transform's frame
	private static bool ShapeBounds(Collider collider, out Bounds shape)
	{
		switch (collider)
		{
			case BoxCollider box:
				shape = new Bounds(box.center, box.size);
				return true;
			case SphereCollider sphere:
				shape = new Bounds(sphere.center, Vector3.one * sphere.radius * 2);
				return true;
			case CapsuleCollider capsule:
				Vector3 size = Vector3.one * capsule.radius * 2;
				size[capsule.direction] = Mathf.Max(capsule.height, capsule.radius * 2);
				shape = new Bounds(capsule.center, size);
				return true;
			case MeshCollider mesh when mesh.sharedMesh:
				shape = mesh.sharedMesh.bounds;
				return true;
			default:
				shape = default;
				return false;
		}
	}

	/// Why Contains says what it does about a point, for the tests: inside the hull's box or not, and on each of the six
	/// sides the collider its ray meets first (or "-")
	public string Explain(Vector3 point)
	{
		Rigidbody rb = _ship ? _ship.Rigidbody : null;
		Vector3 position = rb ? rb.position : transform.position;
		Quaternion rotation = rb ? rb.rotation : transform.rotation;
		Vector3 local = Quaternion.Inverse(rotation) * (point - position);
		Vector3 scale = transform.lossyScale;
		local = new Vector3(local.x / scale.x, local.y / scale.y, local.z / scale.z);
		System.Text.StringBuilder why = new System.Text.StringBuilder($"in the hull's box {_localBounds.Contains(local)} ({_localBounds.min:F2} to {_localBounds.max:F2}), {_hull.Count} colliders:");
		foreach (Vector3 axis in Axes)
		{
			Ray ray = new Ray(point, rotation * axis);
			string first = "-";
			float nearest = float.MaxValue;
			foreach (Collider collider in _hull)
			{
				if (collider && collider.enabled && collider.gameObject.activeInHierarchy && collider.Raycast(ray, out RaycastHit hit, _reach) && hit.distance < nearest)
				{
					nearest = hit.distance;
					first = collider.name;
				}
			}
			why.Append($" {axis:F0} {first}");
		}
		return why.ToString();
	}

	/// Contains, for a rendered position (the camera's): the rendered ship trails its physics pose by up to a step,
	/// which at orbital speeds is more than the cabin's length, so the point is carried from the one to the other
	public bool ContainsRendered(Vector3 point)
	{
		if (!_ship)
		{
			return false;
		}
		Rigidbody rb = _ship.Rigidbody;
		if (!rb)
		{
			return Contains(point);
		}
		Vector3 local = Quaternion.Inverse(transform.rotation) * (point - transform.position);
		return Contains(rb.position + rb.rotation * local);
	}
}
