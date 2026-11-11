using UnityEngine;

[ExecuteInEditMode]
[RequireComponent(typeof(Rigidbody))]
public class CelestialBody : GravityObject
{
	public enum BodyType
	{
		Planet,
		Moon,
		Sun,
		Station,
		/// A companion star (BinaryStar): a sun, but not the sun the planets circle and are lit by
		Star
	}

	public BodyType bodyType;
	public float radius;
	public float surfaceGravity;
	public Vector3 initialVelocity;
	public string bodyName = "Unnamed";

	private Transform _meshHolder;
	private Rigidbody _rb;
	private IRotatingFrame _frame;
	private bool _frameLooked;

	// The simulation state is kept in double precision: at solar-system scale, float positions far from the
	// origin can't represent the small per-step movement, which slowly corrupts orbits
	public Vector3d SimPosition { get; private set; }
	public Vector3d SimVelocity { get; private set; }
	public Vector3 Velocity => SimVelocity.ToVector3();
	public float Mass { get; private set; }

	public Rigidbody Rigidbody
	{
		get
		{
			if (!_rb)
			{
				_rb = GetComponent<Rigidbody>();
			}

			return _rb;
		}
	}

	public Vector3 Position => _rb.position;

	/// Velocity of the body's surface at a point: its orbital velocity, plus its rotation if it turns (a rotating
	/// planet or a spinning habitat)
	public Vector3 VelocityAt(Vector3 point)
	{
		if (!_frameLooked)
		{
			_frame = GetComponent<IRotatingFrame>();
			_frameLooked = true;
		}

		return _frame != null ? _frame.VelocityAt(point) : Velocity;
	}

	private void Awake()
	{

		_rb = GetComponent<Rigidbody>();
		// A body is moved by hand (MovePosition, and a turning one's MoveRotation), never by forces, so its mass and inertia
		// are never used. Left automatic, they are worked out again from every collider under it whenever one joins or
		// leaves, and every streamed cell's colliders hang under a planet
		if (_rb && _rb.isKinematic)
		{
			_rb.automaticCenterOfMass = false;
			_rb.automaticInertiaTensor = false;
		}
		SimPosition = new Vector3d(transform.position);
		SimVelocity = new Vector3d(initialVelocity);
		RecalculateMass();
	}



	private void OnValidate()
	{

		RecalculateMass();
		if (GetComponentInChildren<CelestialBodyGenerator>())
		{
			GetComponentInChildren<CelestialBodyGenerator>().transform.localScale = Vector3.one * radius;
		}

		gameObject.name = bodyName;
	}

	public void UpdateVelocity(Vector3d acceleration, double timeStep)
	{
		SimVelocity += acceleration * timeStep;
	}

	public void UpdatePosition(double timeStep)
	{
		SimPosition += SimVelocity * timeStep;
		_rb.MovePosition(SimPosition.ToVector3());
	}

	/// On rails (TimeWarp): the position moves on in the simulation's state only
	public void AdvanceOnRails(double timeStep)
	{
		SimPosition += SimVelocity * timeStep;
	}

	/// After stepping on rails: the rigidbody (and what's drawn) goes straight to the simulation's position
	public void PlaceOnRails()
	{
		Vector3 p = SimPosition.ToVector3();
		_rb.position = p;
		transform.position = p;
	}

	// Called by the floating origin; the offset is applied in double precision so no error accumulates
	public void ShiftOrigin(Vector3 offset)
	{
		SimPosition -= new Vector3d(offset);
	}

	/// Starts the body afresh at a position and velocity (for a body added while running, e.g. a companion star)
	public void Launch(Vector3 position, Vector3 velocity)
	{
		RecalculateMass();
		transform.position = position;
		Rigidbody.position = position;
		SimPosition = new Vector3d(position);
		SimVelocity = new Vector3d(velocity);
		initialVelocity = velocity;
	}

	public void RecalculateMass()
	{
		Mass = surfaceGravity * radius * radius / Universe.gravitationalConstant;
		Rigidbody.mass = Mass;
	}
}