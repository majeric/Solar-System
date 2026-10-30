using UnityEngine;

/// Newtonian gravity, written once. A point mass pulls with G M / r squared; inside a uniform sphere only the mass
/// below pulls, so the pull falls off linearly to nothing at the centre. Static, allocation-free and free of Unity
/// objects, so the trajectory solver's worker threads can call it. The maths keeps the order its callers had, so results
/// are unchanged.
public static class Gravity
{
	/// G M, the gravitational parameter
	public static float Mu(float mass)
	{
		return Universe.gravitationalConstant * mass;
	}

	public static double Mu(double mass)
	{
		return Universe.gravitationalConstant * mass;
	}

	/// A point mass's pull at a distance, as a size (pass the distance squared)
	public static float Acceleration(float mass, float sqrDistance)
	{
		return Universe.gravitationalConstant * mass / sqrDistance;
	}

	/// The pull of a body on a point, towards it: a point mass outside radius, a uniform sphere inside. direction is the
	/// unit vector from the point to the body's centre
	public static Vector3 Pull(Vector3 direction, float mass, float sqrDistance, float radius)
	{
		if (sqrDistance < radius * radius)
		{
			return direction * Universe.gravitationalConstant * mass * Mathf.Sqrt(sqrDistance) / (radius * radius * radius);
		}

		return direction * Universe.gravitationalConstant * mass / sqrDistance;
	}

	/// A point mass's pull in double precision, for an offset from the point to the body (not a unit vector)
	public static Vector3d Pull(Vector3d offset, double mu)
	{
		double sqrDistance = offset.SqrMagnitude;
		return offset * (mu / (sqrDistance * System.Math.Sqrt(sqrDistance)));
	}

	/// As above, but weakening linearly inside the body's radius, as the ship feels it
	public static Vector3d Pull(Vector3d offset, double mu, double radius)
	{
		double sqrDistance = offset.SqrMagnitude;
		if (sqrDistance < radius * radius)
		{
			return offset * (mu / (radius * radius * radius));
		}

		return offset * (mu / (sqrDistance * System.Math.Sqrt(sqrDistance)));
	}

	public static float CircularSpeed(float mu, float distance)
	{
		return Mathf.Sqrt(mu / distance);
	}
}
