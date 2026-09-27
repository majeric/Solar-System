using System;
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
		Station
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

	// Called by the floating origin; the offset is applied in double precision so no error accumulates
	public void ShiftOrigin(Vector3 offset)
	{
		SimPosition -= new Vector3d(offset);
	}

	public void RecalculateMass()
	{
		Mass = surfaceGravity * radius * radius / Universe.gravitationalConstant;
		Rigidbody.mass = Mass;
	}
}