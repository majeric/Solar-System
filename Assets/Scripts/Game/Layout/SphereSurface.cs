using UnityEngine;

namespace Layout
{
	/// A planet's answers: up is away from the centre, and a cell's frame is the plane touching the planet at its seed
	public sealed class SphereSurface : ISurface
	{
		public static readonly SphereSurface Instance = new SphereSurface();

		private SphereSurface()
		{
		}

		public Vector3 Up(Vector3 point) => point.normalized;

		public Vector3 Foot(Vector3 point) => point.normalized;

		public float Level(Vector3 point) => point.magnitude;

		public Vector3 At(Vector3 foot, float level) => foot * level;

		public float FootScale(float level) => level;

		/// East and north across the plane touching the planet at the seed (the same as the claims' sampling, so both agree)
		public void Frame(Vector3 seed, out Vector3 east, out Vector3 north)
		{
			Vector3 up = seed.normalized;
			east = Vector3.Cross(Mathf.Abs(up.y) < 0.9f ? Vector3.up : Vector3.right, up).normalized;
			north = Vector3.Cross(up, east);
		}

		/// Along the point's line from the planet's centre onto the plane touching the planet at the seed, so ToWorld takes
		/// it back exactly
		public Vector2 ToLocal(Vector3 seed, Vector3 point)
		{
			Frame(seed, out Vector3 east, out Vector3 north);
			Vector3 onPlane = point * (seed.sqrMagnitude / Vector3.Dot(point, seed));
			Vector3 d = onPlane - seed;
			return new Vector2(Vector3.Dot(d, east), Vector3.Dot(d, north));
		}

		public Vector3 ToWorld(Vector3 seed, Vector2 local)
		{
			Frame(seed, out Vector3 east, out Vector3 north);
			return (seed + east * local.x + north * local.y).normalized * seed.magnitude;
		}
	}
}
