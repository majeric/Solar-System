using System;

namespace Heliopause.MeshAnalysis
{
	/// A point or direction in doubles: world positions far from the origin and nearly equal planes need more than a float's
	/// seven digits to compare
	public readonly struct Double3
	{
		public readonly double X, Y, Z;

		public Double3(double x, double y, double z)
		{
			X = x;
			Y = y;
			Z = z;
		}

		public static readonly Double3 Zero = new Double3(0, 0, 0);

		public static Double3 operator +(Double3 a, Double3 b) => new Double3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
		public static Double3 operator -(Double3 a, Double3 b) => new Double3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
		public static Double3 operator -(Double3 a) => new Double3(-a.X, -a.Y, -a.Z);
		public static Double3 operator *(Double3 a, double s) => new Double3(a.X * s, a.Y * s, a.Z * s);
		public static Double3 operator /(Double3 a, double s) => new Double3(a.X / s, a.Y / s, a.Z / s);

		public static double Dot(Double3 a, Double3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;

		public static Double3 Cross(Double3 a, Double3 b) => new Double3(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);

		public static Double3 Min(Double3 a, Double3 b) => new Double3(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Min(a.Z, b.Z));

		public static Double3 Max(Double3 a, Double3 b) => new Double3(Math.Max(a.X, b.X), Math.Max(a.Y, b.Y), Math.Max(a.Z, b.Z));

		public double SqrLength => X * X + Y * Y + Z * Z;

		public double Length => Math.Sqrt(SqrLength);

		public Double3 Normalized
		{
			get
			{
				double length = Length;
				return length > 0 ? this / length : Zero;
			}
		}

		public double this[int axis] => axis == 0 ? X : axis == 1 ? Y : Z;

		public override string ToString() => $"({X:0.###}, {Y:0.###}, {Z:0.###})";
	}
}
