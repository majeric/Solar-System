using UnityEngine;

/// Turns a planet or moon about its own axis, so it has days and nights. The rotation is real: the kinematic
/// rigidbody turns with MoveRotation, the ground has a genuine surface velocity, and anything on it is carried round
/// by friction (see IRotatingFrame for how resting things hold their place).
/// The axis is tilted from the orbit's normal, and stays fixed in space as the body orbits, so the tilt gives
/// seasons. A tidally locked moon instead turns once per orbit, keeping one face towards its planet.
[RequireComponent(typeof(CelestialBody))]
[DefaultExecutionOrder(-900)]
public class PlanetRotation : MonoBehaviour, IRotatingFrame
{
	[Tooltip("Length of one rotation (a sidereal day), in seconds. Negative turns the other way")]
	public float rotationPeriod = 600;
	[Tooltip("Tilt of the rotation axis from the orbit's normal, in degrees")]
	[Range(0, 90)] public float axialTilt = 15;
	[Tooltip("Which way the axis leans, in degrees around the orbit's normal")]
	[Range(0, 360)] public float tiltDirection;
	[Tooltip("Keep one face towards the body it orbits: the period becomes the orbital period")]
	public bool tidallyLocked;

	private CelestialBody _body;
	private Rigidbody _rb;
	private Quaternion _baseRotation;
	private Vector3 _axis;
	private float _angularSpeed;
	private double _angle;

	public CelestialBody Body => _body;
	public Vector3 Axis => _axis;
	public float AngularSpeed => _angularSpeed;
	public Vector3 AngularVelocity => _axis * _angularSpeed;
	public Quaternion PhysicsRotation => _rb.rotation;

	/// Seconds per rotation, as used (worked out from the orbit for a tidally locked moon)
	public float Period => _angularSpeed != 0 ? 2 * Mathf.PI / _angularSpeed : Mathf.Infinity;

	private void Awake()
	{
		_body = GetComponent<CelestialBody>();
		_rb = GetComponent<Rigidbody>();

		// The orbit's normal, from the body it orbits (the one pulling hardest on it)
		CelestialBody primary = Primary();
		Vector3 normal = Vector3.up;
		if (primary)
		{
			Vector3 r = transform.position - primary.transform.position;
			Vector3 v = _body.initialVelocity - primary.initialVelocity;
			Vector3 h = Vector3.Cross(r, v);
			if (h.sqrMagnitude > 0)
			{
				normal = h.normalized;
			}

			if (tidallyLocked && v.sqrMagnitude > 0)
			{
				// Turn once per orbit, the way it goes round (h points along the orbit's direction of travel)
				_angularSpeed = v.magnitude / r.magnitude;
			}
		}

		if (!tidallyLocked)
		{
			_angularSpeed = Mathf.Abs(rotationPeriod) > 1e-3f ? 2 * Mathf.PI / rotationPeriod : 0;
		}

		// Tilt the axis away from the orbit's normal
		Vector3 lean = Vector3.Cross(normal, Mathf.Abs(normal.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
		lean = Quaternion.AngleAxis(tiltDirection, normal) * lean;
		_axis = Quaternion.AngleAxis(tidallyLocked ? 0 : axialTilt, lean) * normal;

		// Local up becomes the axis, so the body's own north (and the HUD compass) points along it
		_baseRotation = Quaternion.FromToRotation(transform.up, _axis) * transform.rotation;
		transform.rotation = _baseRotation;
		_rb.rotation = _baseRotation;
	}

	private void FixedUpdate()
	{
		if (_angularSpeed == 0 || TimeWarp.OnRails)
		{
			return;
		}

		// The angle is accumulated in double precision and the orientation rebuilt from it each step, so it never
		// drifts off the axis
		_angle += _angularSpeed * Time.fixedDeltaTime;
		Quaternion turn = Quaternion.AngleAxis((float)(_angle * Mathf.Rad2Deg % 360.0), _axis);
		_rb.MoveRotation(turn * _baseRotation);
	}

	/// On rails (TimeWarp): turns on by this much time at once, placed straight (no physics engine to move it)
	public void AdvanceOnRails(double seconds)
	{
		if (_angularSpeed == 0)
		{
			return;
		}
		_angle += _angularSpeed * seconds;
		Quaternion turn = Quaternion.AngleAxis((float)(_angle * Mathf.Rad2Deg % 360.0), _axis) * _baseRotation;
		_rb.rotation = turn;
		transform.rotation = turn;
	}

	public Vector3 VelocityAt(Vector3 point)
	{
		return _body.Velocity + Vector3.Cross(AngularVelocity, point - _rb.position);
	}

	public Vector3 ToLocal(Vector3 point)
	{
		return Quaternion.Inverse(_rb.rotation) * (point - _rb.position);
	}

	public Vector3 ToWorld(Vector3 local)
	{
		return _rb.position + _rb.rotation * local;
	}

	/// The body with the strongest pull on this one at the start (its sun, or its planet for a moon)
	private CelestialBody Primary()
	{
		CelestialBody best = null;
		float bestPull = 0f;
		foreach (CelestialBody other in FindObjectsByType<CelestialBody>(FindObjectsSortMode.None))
		{
			if (other == _body)
			{
				continue;
			}

			float mass = other.surfaceGravity * other.radius * other.radius;
			float pull = mass / (other.transform.position - transform.position).sqrMagnitude;
			if (pull > bestPull)
			{
				bestPull = pull;
				best = other;
			}
		}

		return best;
	}
}
