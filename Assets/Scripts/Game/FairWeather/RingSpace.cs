using UnityEngine;

namespace FairWeather
{
	/// Ring space: the coordinates every Fair Weather generator works in (see docs/fair-weather/procedural-plan.md).
	///   s  arc length round the ring, 0 to Circumference metres, wrapping (the landing pad is at 180 degrees)
	///   a  axial offset across the floor, -HalfWidth to +HalfWidth metres (0 is the canal's centre line)
	///   h  height above the flat floor, towards the spin axis, metres
	/// Fair Weather's local space has the spin axis along +Y and the floor round it in XZ, so a point is
	/// radial(s / R) * (floor radius - h) + Y * a. The floor is 96 flat facets (the walls and hull are faceted to
	/// match), so "the floor" at an angle is the facet's surface, not a true circle.
	public static class RingSpace
	{
		public const float Radius = 1500;
		public const float HalfWidth = 200;
		public const int Chunks = 96;
		public const float Circumference = 2 * Mathf.PI * Radius;
		public const float ChunkLength = Circumference / Chunks;

		// The canal and its paths (the fixed frame)
		public const float CanalHalfWidth = 22;
		public const float PathOuter = 40;

		/// Water stands at one level everywhere, a little below the floor: the canal bed and any hollow deeper than
		/// this fills with water (height, metres; negative is below the flat floor)
		public const float WaterLevel = -1.0f;

		public static float Theta(float s) => s / Radius;
		public static float S(float theta) => Mathf.Repeat(theta, 2 * Mathf.PI) * Radius;
		public static float SFromDegrees(float degrees) => Mathf.Repeat(degrees, 360) * Mathf.Deg2Rad * Radius;
		public static float Wrap(float s) => Mathf.Repeat(s, Circumference);

		/// Shortest signed arc from s0 to s1
		public static float Delta(float s0, float s1)
		{
			var d = Mathf.Repeat(s1 - s0, Circumference);
			return d > Circumference / 2 ? d - Circumference : d;
		}

		public static float Distance(float s0, float a0, float s1, float a1)
		{
			var ds = Delta(s0, s1);
			var da = a1 - a0;
			return Mathf.Sqrt(ds * ds + da * da);
		}

		public static int ChunkOf(float s) => Mathf.Clamp((int)(Wrap(s) / ChunkLength), 0, Chunks - 1);
		public static float ChunkStart(int chunk) => chunk * ChunkLength;

		/// Distance from the axis to the flat floor facet under an angle (facet corners at Radius)
		public static float FacetRadius(float theta)
		{
			const float step = 2 * Mathf.PI / Chunks;
			var k = Mathf.Floor(theta / step);
			var d = theta - (k + 0.5f) * step;
			return Radius * Mathf.Cos(step / 2) / Mathf.Cos(d);
		}

		public static Vector3 Radial(float s)
		{
			var theta = Theta(s);
			return new Vector3(Mathf.Cos(theta), 0, Mathf.Sin(theta));
		}

		/// Fair Weather local position of a ring-space point
		public static Vector3 ToLocal(float s, float a, float h)
		{
			var theta = Theta(s);
			var radial = new Vector3(Mathf.Cos(theta), 0, Mathf.Sin(theta));
			return radial * (FacetRadius(theta) - h) + Vector3.up * a;
		}

		/// Ring-space point of a Fair Weather local position
		public static Vector3 FromLocal(Vector3 local)
		{
			var theta = Mathf.Atan2(local.z, local.x);
			var r = new Vector2(local.x, local.z).magnitude;
			var s = S(theta);
			return new Vector3(s, local.y, FacetRadius(Theta(s)) - r);
		}

		/// Local "up" (towards the axis) at an arc position
		public static Vector3 Up(float s) => -Radial(s);

		/// Local direction along the ring (increasing s)
		public static Vector3 Along(float s)
		{
			var theta = Theta(s);
			return new Vector3(-Mathf.Sin(theta), 0, Mathf.Cos(theta));
		}

		/// A rotation standing upright on the floor at s, facing along the ring, turned by yaw (degrees) about up
		public static Quaternion Upright(float s, float yawDegrees = 0)
		{
			var up = Up(s);
			return Quaternion.AngleAxis(yawDegrees, up) * Quaternion.LookRotation(Along(s), up);
		}
	}
}
