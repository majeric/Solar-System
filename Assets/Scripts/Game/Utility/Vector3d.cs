using System;
using UnityEngine;

/// Minimal double-precision vector for the N-body integration, which runs at distances where
/// float positions can't represent small per-step movements.
[Serializable]
public struct Vector3d
{
	public double x, y, z;

	public Vector3d(double x, double y, double z)
	{
		this.x = x;
		this.y = y;
		this.z = z;
	}

	public Vector3d(Vector3 v) : this(v.x, v.y, v.z)
	{
	}

	public double SqrMagnitude => x * x + y * y + z * z;

	public Vector3 ToVector3()
	{
		return new Vector3((float)x, (float)y, (float)z);
	}

	public static Vector3d operator +(Vector3d a, Vector3d b) => new(a.x + b.x, a.y + b.y, a.z + b.z);
	public static Vector3d operator -(Vector3d a, Vector3d b) => new(a.x - b.x, a.y - b.y, a.z - b.z);
	public static Vector3d operator *(Vector3d a, double d) => new(a.x * d, a.y * d, a.z * d);
	public static Vector3d operator *(double d, Vector3d a) => new(a.x * d, a.y * d, a.z * d);
	public static Vector3d operator /(Vector3d a, double d) => new(a.x / d, a.y / d, a.z / d);
}
