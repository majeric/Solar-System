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

		public Vector3 Blend(Vector3 a, float wa, Vector3 b, float wb, Vector3 c, float wc) => (a * wa + b * wb + c * wc).normalized;

		public ISurfacePlane Plane(Vector3 foot) => new SpherePlane(foot);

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

		/// A gnomonic frame about a direction: a point's direction to the plane touching the sphere there and back. Straight
		/// lines in it are great circles, so the ground's triangle edges stay straight
		private sealed class SpherePlane : ISurfacePlane
		{
			private readonly Vector3d middle, east, north;

			public SpherePlane(Vector3 direction)
			{
				middle = new Vector3d(direction.normalized);
				Vector3d e = Cross(new Vector3d(Vector3.up), middle);
				if (e.SqrMagnitude < 1e-18)
				{
					e = Cross(new Vector3d(Vector3.right), middle);
				}
				east = Unit(e);
				north = Cross(middle, east);
			}

			private static Vector3d Unit(Vector3d v) => v * (1 / System.Math.Sqrt(v.SqrMagnitude));

			private static double Dot(Vector3d a, Vector3d b) => a.x * b.x + a.y * b.y + a.z * b.z;

			private static Vector3d Cross(Vector3d a, Vector3d b) => new Vector3d(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x);

			public void Project(Vector3 point, out double x, out double y)
			{
				Vector3d p = new Vector3d(point);
				double along = Dot(p, middle);
				x = Dot(p, east) / along;
				y = Dot(p, north) / along;
			}

			public void Line(double x, double y, out Vector3d origin, out Vector3d up)
			{
				origin = new Vector3d(0, 0, 0);
				up = Unit(middle + east * x + north * y);
			}
		}
	}
}
