using UnityEngine;

/// The Ark's ring: its hub, spokes, pods and tubes, on a kinematic body of their own that turns about the spine at the
/// rate that gives spin gravity on the pods' floors (Ark). Moved each physics step to where the ark is and the turn
/// has reached (by GameClock, so time warp carries it on), so the physics engine knows how its floors move and carries
/// whoever stands on them round with them.
public class ArkRing : MonoBehaviour, IRotatingFrame
{
	private Ark _ark;
	private Rigidbody _rb;
	private float _sign = 1;

	/// Its ark, and which way it turns about the spine (1 or -1: the rings alternate)
	public void Setup(Ark ark, float sign)
	{
		_ark = ark;
		_sign = sign;
		_rb = gameObject.AddComponent<Rigidbody>();
		_rb.isKinematic = true;
		_rb.useGravity = false;
		_rb.interpolation = RigidbodyInterpolation.Interpolate;
		_rb.automaticCenterOfMass = false;
		_rb.automaticInertiaTensor = false;
	}

	public CelestialBody Body => _ark ? _ark.Body : null;

	/// The spin about the spine (world space)
	public Vector3 AngularVelocity => _ark ? _ark.PhysicsRotation * Vector3.forward * (_ark.AngularSpeed * _sign) : Vector3.zero;

	public Quaternion PhysicsRotation => _rb ? _rb.rotation : transform.rotation;

	private Vector3 Centre => _rb ? _rb.position : transform.position;

	public Vector3 VelocityAt(Vector3 point)
	{
		Vector3 carried = _ark && _ark.Body ? _ark.Body.Velocity : Vector3.zero;
		return carried + Vector3.Cross(AngularVelocity, point - Centre);
	}

	public Vector3 ToLocal(Vector3 point) => Quaternion.Inverse(PhysicsRotation) * (point - Centre);
	public Vector3 ToWorld(Vector3 local) => Centre + PhysicsRotation * local;

	/// To the ark's pose this step, turned on by the spin: straight there when jumping (placed, or on rails), else
	/// moved there so the engine sees the motion
	public void Place(bool jump)
	{
		if (!_ark || !_rb || !_ark.Body)
		{
			return;
		}
		Rigidbody ark = _ark.Body.Rigidbody;
		Vector3 position = _ark.Body.SimPosition.ToVector3();
		double turns = _ark.AngularSpeed * GameClock.Now;
		float angle = (float)(turns % (2 * System.Math.PI)) * Mathf.Rad2Deg * _sign;
		Quaternion rotation = ark.rotation * Quaternion.AngleAxis(angle, Vector3.forward);
		if (jump)
		{
			_rb.position = position;
			_rb.rotation = rotation;
			transform.SetPositionAndRotation(position, rotation);
		}
		else
		{
			_rb.MovePosition(position);
			_rb.MoveRotation(rotation);
		}
	}
}
