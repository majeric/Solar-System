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
	/// Every member forwards to StripSpace.Current: the ring, unless a corridor on a planet is being built.
	public static class RingSpace
	{
		public static float Radius => StripSpace.Current.Radius;
		public static float HalfWidth => StripSpace.Current.HalfWidth;
		public static int Chunks => StripSpace.Current.Chunks;
		public static float Circumference => StripSpace.Current.Length;
		public static float ChunkLength => StripSpace.Current.ChunkLength;

		// The canal and its paths (the fixed frame)
		public static float CanalHalfWidth => StripSpace.Current.CanalHalfWidth;
		public static float PathOuter => StripSpace.Current.PathOuter;

		/// Water stands at one level everywhere, a little below the floor: the canal bed and any hollow deeper than
		/// this fills with water (height, metres; negative is below the flat floor)
		public static float WaterLevel => StripSpace.Current.WaterLevel;

		public static float Theta(float s) => StripSpace.Current.Theta(s);
		public static float S(float theta) => StripSpace.Current.S(theta);
		public static float SFromDegrees(float degrees) => StripSpace.Current.SFromDegrees(degrees);
		public static float Wrap(float s) => StripSpace.Current.Wrap(s);

		/// Shortest signed arc from s0 to s1
		public static float Delta(float s0, float s1) => StripSpace.Current.Delta(s0, s1);

		public static float Distance(float s0, float a0, float s1, float a1) => StripSpace.Current.Distance(s0, a0, s1, a1);

		public static int ChunkOf(float s) => StripSpace.Current.ChunkOf(s);
		public static float ChunkStart(int chunk) => StripSpace.Current.ChunkStart(chunk);

		/// Distance from the axis to the flat floor facet under an angle (facet corners at Radius)
		public static float FacetRadius(float theta) => StripSpace.Current.FacetRadius(theta);

		public static Vector3 Radial(float s) => StripSpace.Current.Radial(s);

		/// Fair Weather local position of a ring-space point
		public static Vector3 ToLocal(float s, float a, float h) => StripSpace.Current.ToLocal(s, a, h);

		/// Ring-space point of a Fair Weather local position
		public static Vector3 FromLocal(Vector3 local) => StripSpace.Current.FromLocal(local);

		/// Local "up" (towards the axis) at an arc position
		public static Vector3 Up(float s) => StripSpace.Current.Up(s);

		/// Local direction along the ring (increasing s)
		public static Vector3 Along(float s) => StripSpace.Current.Along(s);

		/// A rotation standing upright on the floor at s, facing along the ring, turned by yaw (degrees) about up
		public static Quaternion Upright(float s, float yawDegrees = 0) => StripSpace.Current.Upright(s, yawDegrees);
	}
}
