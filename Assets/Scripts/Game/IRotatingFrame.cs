using UnityEngine;

/// A body that turns: a spinning habitat or a rotating planet. Things resting on it (the astronaut standing still,
/// a parked ship) hold their place in its frame, and speeds are measured against the ground under them.
public interface IRotatingFrame
{
	CelestialBody Body { get; }

	/// Angular velocity, right-handed about the rotation axis (rad/s)
	Vector3 AngularVelocity { get; }

	/// The body's current physics orientation
	Quaternion PhysicsRotation { get; }

	/// Velocity of the body's material (ground, air) at a point: its orbital velocity plus the rotation
	Vector3 VelocityAt(Vector3 point);

	/// A world point in the body's own turning frame, and back, using the physics pose
	Vector3 ToLocal(Vector3 point);

	Vector3 ToWorld(Vector3 local);
}

public static class RotatingFrame
{
	/// The rotating frame of a body, if it turns
	public static IRotatingFrame Of(CelestialBody body)
	{
		return body && body.TryGetComponent(out IRotatingFrame frame) ? frame : null;
	}
}
