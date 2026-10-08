using System.Collections.Generic;
using UnityEngine;

/// A rotating ring habitat (Elysium-style): a CelestialBody that spins about its local up axis so the inside of the
/// ring has spin gravity. The spin is real rather than a fake gravity force: the kinematic rigidbody turns with
/// MoveRotation, so the floor has a genuine surface velocity, and anything standing on it is carried round and held
/// against it by the contact itself. A jump or a dropped object follows a straight line while the floor turns
/// beneath it, so Coriolis drift comes for free.
/// The air held between the ring's walls co-rotates with the floor and drags loose objects towards the floor's
/// velocity; that is what lets a ship slow into the ring's frame and land.
/// Day and night: the spin axis leans a little off the orbit's normal, towards the sun, and follows the sun round the
/// orbit (as a real habitat would steer itself). Sunlight comes in over one rim at a low angle, so each patch of floor
/// turns into and out of it once per spin, and the hub is never between the floor and the sun at noon.
[RequireComponent(typeof(CelestialBody))]
[DefaultExecutionOrder(-900)]
public class SpinHabitat : MonoBehaviour, IRotatingFrame
{
	[Tooltip("Radius of the ring's floor in metres; spin gravity is measured here")]
	public float floorRadius = 1500;
	[Tooltip("Half the floor's width, along the spin axis")]
	public float halfWidth = 200;
	[Tooltip("Height of the side walls above the floor. Air is held below the wall tops")]
	public float wallHeight = 160;
	[Tooltip("Spin gravity felt on the floor, in m/s²")]
	public float spinGravity = 10;
	[Tooltip("How strongly the co-rotating air pulls loose objects towards the floor's velocity, per second")]
	public float airDrag = 0.5f;
	[Tooltip("Down to this far above the wall tops, an astronaut is still turned to stand towards the floor")]
	public float uprightMargin = 150;
	[Tooltip("How far the spin axis leans off the orbit's normal, towards the sun, in degrees. 0 keeps the sun in the " +
	         "plane of the ring, where the far side of the ring eclipses it")]
	public float sunTilt = 25;

	private static readonly List<SpinHabitat> habitats = new();

	private CelestialBody _body;
	private Rigidbody _rb;
	private CelestialBody _sun;
	private Vector3 _orbitNormal;
	private Vector3 _axis;
	private Vector3 _angularVelocity;
	private double _angle;
	private Rigidbody[] _passengers;

	/// Spin rate in radians per second that gives spinGravity on the floor
	public float AngularSpeed => Mathf.Sqrt(spinGravity / floorRadius);

	/// Spin axis in world space
	public Vector3 Axis => _axis;

	/// Angular velocity vector: the spin, plus the slow turn that keeps the axis leaning towards the sun
	public Vector3 AngularVelocity => _angularVelocity;

	public CelestialBody Body => _body;

	private void Awake()
	{
		_body = GetComponent<CelestialBody>();
		_rb = GetComponent<Rigidbody>();
		foreach (CelestialBody body in FindObjectsByType<CelestialBody>(FindObjectsSortMode.None))
		{
			if (body.bodyType == CelestialBody.BodyType.Sun)
			{
				_sun = body;
			}
		}

		// The orbit's normal, from the starting position and velocity relative to the sun
		_orbitNormal = transform.up;
		if (_sun)
		{
			Vector3 normal = Vector3.Cross(transform.position - _sun.transform.position, _body.initialVelocity - _sun.initialVelocity);
			if (normal.sqrMagnitude > 0)
			{
				_orbitNormal = normal.normalized;
			}
		}

		// Start in the steered orientation, so nothing jumps on the first step
		Quaternion start = Orientation(transform.position, _sun ? _sun.transform.position : transform.position, out _axis);
		transform.rotation = start;
		_rb.rotation = start;
		TargetRotation = start;
		_angularVelocity = _axis * AngularSpeed;
	}

	/// The station's orientation for the current spin angle: local up is the spin axis, leaning towards the sun
	private Quaternion Orientation(Vector3 centre, Vector3 sunPosition, out Vector3 axis)
	{
		Vector3 toSun = Vector3.ProjectOnPlane(sunPosition - centre, _orbitNormal);
		toSun = toSun.sqrMagnitude > 1e-6f ? toSun.normalized : Vector3.Cross(_orbitNormal, Vector3.right).normalized;
		float tilt = sunTilt * Mathf.Deg2Rad;
		axis = (_orbitNormal * Mathf.Cos(tilt) + toSun * Mathf.Sin(tilt)).normalized;
		Vector3 side = Vector3.Cross(_orbitNormal, toSun).normalized;
		Quaternion steer = Quaternion.LookRotation(side, axis);
		return Quaternion.AngleAxis((float)(_angle * Mathf.Rad2Deg % 360.0), axis) * steer;
	}

	private void OnEnable()
	{
		habitats.Add(this);
	}

	private void OnDisable()
	{
		habitats.Remove(this);
	}

	private void Start()
	{
		List<Rigidbody> list = new List<Rigidbody>();
		PlayerController player = FindAnyObjectByType<PlayerController>(FindObjectsInactive.Include);
		// Every ship, the crew's and any other craft (the shuttle)
		foreach (Ship craft in FindObjectsByType<Ship>(FindObjectsSortMode.InstanceID))
		{
			list.Add(craft.GetComponent<Rigidbody>());
		}

		if (player)
		{
			list.Add(player.GetComponent<Rigidbody>());
		}

		_passengers = list.ToArray();
	}

	/// On rails (TimeWarp): spins on by this much time at once, placed straight (no physics engine to move it)
	public void AdvanceOnRails(double seconds)
	{
		_angle += AngularSpeed * seconds;
		Quaternion next = Orientation(_rb.position, _sun ? _sun.Position : _rb.position, out _axis);
		_rb.rotation = next;
		transform.rotation = next;
		TargetRotation = next;
	}

	private void FixedUpdate()
	{
		if (TimeWarp.OnRails)
		{
			return;
		}
		// Spin, about an axis steered towards the sun. The angle is accumulated in double precision and the
		// orientation rebuilt from it each step, so nothing drifts
		_angle += AngularSpeed * Time.fixedDeltaTime;
		Quaternion next = Orientation(_rb.position, _sun ? _sun.Position : _rb.position, out _axis);
		_rb.MoveRotation(next);
		TargetRotation = next;

		// Angular velocity: the spin about the axis, plus the steering, which turns with the orbit round the sun
		Vector3 steering = Vector3.zero;
		if (_sun)
		{
			Vector3 r = _rb.position - _sun.Position;
			steering = Vector3.Cross(r, _body.Velocity - _sun.Velocity) / r.sqrMagnitude;
		}

		_angularVelocity = _axis * AngularSpeed + steering;

		// Co-rotating air
		foreach (Rigidbody rb in _passengers)
		{
			if (rb && rb.gameObject.activeInHierarchy && !rb.isKinematic && InAir(rb.position))
			{
				Vector3 relative = rb.linearVelocity - VelocityAt(rb.position);
				rb.AddForce(-relative * airDrag, ForceMode.Acceleration);
			}
		}
	}

	private Vector3 Centre => _rb ? _rb.position : transform.position;

	/// Splits a point into its distance along the axis and its distance from the axis
	private void Cylindrical(Vector3 point, out float axial, out Vector3 radial)
	{
		Vector3 local = point - Centre;
		axial = Vector3.Dot(local, _axis);
		radial = local - _axis * axial;
	}

	/// Where a child object (e.g. the landing-pad marker) is in the physics pose. Transforms are interpolated for
	/// rendering and trail the physics pose by up to a step, which at orbital speed is metres
	public Vector3 PhysicsPosition(Transform child)
	{
		Vector3 local = Quaternion.Inverse(transform.rotation) * (child.position - transform.position);
		return _rb.position + _rb.rotation * local;
	}

	/// A world point expressed in the habitat's own (turning) frame, and back, using the physics pose
	public Vector3 ToLocal(Vector3 point)
	{
		return Quaternion.Inverse(_rb.rotation) * (point - _rb.position);
	}

	public Vector3 ToWorld(Vector3 local)
	{
		return _rb.position + _rb.rotation * local;
	}

	/// The habitat's current physics orientation
	public Quaternion PhysicsRotation => _rb.rotation;

	/// Where the habitat will be at the end of this physics step (its kinematic targets): for things carried with it,
	/// like the monorail's cars, which must aim there too or trail by a step
	public Quaternion TargetRotation { get; private set; }
	/// (the position is predicted from this step's start and the body's velocity, so it holds whichever side of the
	/// n-body step it is asked from; gravity's change to the velocity over one step moves it about a millimetre)
	public Vector3 TargetPosition => _body ? _rb.position + _body.Velocity * Time.fixedDeltaTime : _rb.position;

	/// Velocity of the station's material (floor, walls, air) at a point: its orbital velocity plus the spin
	public Vector3 VelocityAt(Vector3 point)
	{
		return _body.Velocity + Vector3.Cross(AngularVelocity, point - Centre);
	}

	/// Whether a point is in the air held between the ring's walls
	public bool InAir(Vector3 point)
	{
		Cylindrical(point, out float axial, out Vector3 radial);
		float r = radial.magnitude;
		return Mathf.Abs(axial) < halfWidth && r > floorRadius - wallHeight && r < floorRadius + 5;
	}

	/// Local "up" inside the ring (towards the spin axis) and the height above the floor, for points inside the ring
	/// or a little above its walls
	public bool TryGetUp(Vector3 point, out Vector3 up, out float height)
	{
		Cylindrical(point, out float axial, out Vector3 radial);
		float r = radial.magnitude;
		up = r > 1e-3f ? -radial / r : Vector3.zero;
		height = floorRadius - r;
		return Mathf.Abs(axial) < halfWidth && r > floorRadius - wallHeight - uprightMargin && r < floorRadius + 5;
	}

	/// The habitat whose ring a point is in (or just above), if any
	public static SpinHabitat Containing(Vector3 point, out Vector3 up, out float height)
	{
		foreach (SpinHabitat habitat in habitats)
		{
			if (habitat.TryGetUp(point, out up, out height))
			{
				return habitat;
			}
		}

		up = Vector3.zero;
		height = 0;
		return null;
	}
}
