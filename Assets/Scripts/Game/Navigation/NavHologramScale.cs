using UnityEngine;

/// The navigation hologram's compressed scale, as orreries draw it: distances from the body the display is centred on
/// are drawn on a logarithmic scale out to the display's edge, so a moon 25 km out and a planet 20 Mm away fit in one
/// view. Distances are measured from the centre body's surface, and the body is drawn at the size its surface has on
/// that scale (within limits), so a ship in a low orbit is always drawn outside the sphere, never inside it.
public readonly struct NavHologramScale
{
	/// How strongly the scale compresses: the edge is this many times the knee, the distance where it bends from even
	/// to logarithmic
	public const double Compression = 200;

	/// The display's radius (m, in the cabin) and the distance from the centre body drawn there (m, in space)
	public readonly float Radius;
	public readonly double Range;
	/// The centre body's real radius (m) and its drawn radius (m, in the cabin)
	public readonly double FocusRadius;
	public readonly float FocusDrawn;
	private readonly double _knee, _outer;

	public NavHologramScale(float radius, double range, double focusRadius, float focusDrawnAtLeast, float focusDrawnAtMost)
	{
		Radius = radius;
		FocusRadius = System.Math.Max(focusRadius, 1);
		Range = System.Math.Max(range, FocusRadius * 1.5);
		_knee = Range / Compression;
		var natural = radius * (float)(System.Math.Log(1 + FocusRadius / _knee) / System.Math.Log(1 + Compression));
		FocusDrawn = Mathf.Clamp(natural, focusDrawnAtLeast, Mathf.Max(focusDrawnAtLeast, focusDrawnAtMost));
		_outer = System.Math.Log(1 + (Range - FocusRadius) / _knee);
	}

	public bool Valid => Radius > 0 && _outer > 0;

	/// A distance from the centre body's centre (m) to its radius in the display (m)
	public float Map(double distance)
	{
		if (!Valid)
		{
			return 0;
		}
		if (distance <= FocusRadius)
		{
			return FocusDrawn * (float)(distance / FocusRadius);
		}
		return FocusDrawn + (Radius - FocusDrawn) * (float)(System.Math.Log(1 + (distance - FocusRadius) / _knee) / _outer);
	}

	/// The inverse: a radius in the display (m) to the distance from the centre body's centre it stands for (m)
	public double Unmap(float drawn)
	{
		if (!Valid)
		{
			return 0;
		}
		if (drawn <= FocusDrawn)
		{
			return FocusRadius * drawn / FocusDrawn;
		}
		return FocusRadius + _knee * (System.Math.Exp((drawn - FocusDrawn) / (Radius - FocusDrawn) * _outer) - 1);
	}

	/// An offset from the centre body, already in the display's axes, to its place in the display: the direction kept,
	/// the distance compressed
	public Vector3 Map(double x, double y, double z)
	{
		var d = System.Math.Sqrt(x * x + y * y + z * z);
		if (d < 1e-9)
		{
			return Vector3.zero;
		}
		var k = Map(d) / d;
		return new Vector3((float)(x * k), (float)(y * k), (float)(z * k));
	}
}
