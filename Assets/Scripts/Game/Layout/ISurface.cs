using FairWeather;
using UnityEngine;

namespace Layout
{
	/// The shape's maths, which every builder and streamer asks rather than assuming a planet: which way is up, and how a
	/// point sits in a frame round another. Stateless, so it's safe on workers, and small, so nothing has to load a grid
	/// for it. A planet's is SphereSurface, a ring's StripSurface. Points are in the body's own frame (m)
	public interface ISurface
	{
		/// The way up at a point, unit length
		Vector3 Up(Vector3 point);

		/// Which up line a point is on, for At to stand on it. A token: only At and Foot read it
		Vector3 Foot(Vector3 point);

		/// A point's place along its up line. Only differences between levels mean anything
		float Level(Vector3 point);

		/// The point on a foot's up line at a level (Foot and Level's inverse)
		Vector3 At(Vector3 foot, float level);

		/// What a distance between two feet is multiplied by to give metres at a level
		float FootScale(float level);

		/// The foot at a weighted mean of feet (a weight may be 0)
		Vector3 Blend(Vector3 a, float wa, Vector3 b, float wb, Vector3 c, float wc);

		/// A flat frame round a foot in which the ground's triangle edges stay straight, for cutting things against them
		ISurfacePlane Plane(Vector3 foot);

		/// A frame round a point: east and north across the ground there, with east cross north up
		void Frame(Vector3 seed, out Vector3 east, out Vector3 north);

		/// A point into a frame round a seed, which may be any point. ToWorld takes it back exactly
		Vector2 ToLocal(Vector3 seed, Vector3 point);

		/// A point in a frame round a seed back onto the surface, at the seed's level
		Vector3 ToWorld(Vector3 seed, Vector2 local);
	}

	/// A flat frame over the ground, in doubles: see ISurface.Plane
	public interface ISurfacePlane
	{
		/// Where a point falls in the frame
		void Project(Vector3 point, out double x, out double y);

		/// The up line through a place in the frame: a point on it and its way up, unit length
		void Line(double x, double y, out Vector3d origin, out Vector3d up);
	}

	/// The surface a body's layout stands on
	public static class LayoutSurfaces
	{
		private static readonly ISurface Ring = new StripSurface(GroundSpace.Ring);

		public static ISurface For(string bodyName) => bodyName == "Fair Weather" ? Ring : SphereSurface.Instance;
	}
}
