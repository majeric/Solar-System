using FairWeather;
using UnityEngine;

namespace Layout
{
	/// A ring's clipping frame: chart metres from a seed, the short way round, so nothing is projected
	public sealed class StripPlane : ISurfacePlane
	{
		private readonly RingStrip space;
		private readonly double seedS, seedA;

		public StripPlane(RingStrip space, Vector3 seed)
		{
			this.space = space;
			Vector3 chart = space.FromLocal(seed);
			seedS = chart.x;
			seedA = chart.y;
		}

		public void Project(Vector3 point, out double x, out double y)
		{
			Vector3 chart = space.FromLocal(point);
			double length = space.Length;
			x = chart.x - seedS;
			x -= length * System.Math.Round(x / length);
			y = chart.y - seedA;
		}

		/// The up line at a place in the frame: the floor point there, and the unit way up
		public void Line(double x, double y, out Vector3d origin, out Vector3d up)
		{
			float s = space.Wrap((float)(seedS + x));
			origin = new Vector3d(space.ToLocal(s, (float)(seedA + y), 0));
			up = new Vector3d(space.Up(s));
		}
	}

	/// A ring's answers to the questions the builders ask of a surface, read straight from its chart, so nothing here is
	/// projected. Along, across and up have the same handedness as a planet's east, north and up, so plans and winding hold.
	/// Stateless, for workers (docs/shared-builder-plan.md)
	public class StripSurface : ISurface
	{
		private readonly RingStrip space;

		public StripSurface(RingStrip space)
		{
			this.space = space;
		}

		/// The way up at a point: toward the axis
		public Vector3 Up(Vector3 point)
		{
			Vector3 chart = space.FromLocal(point);
			return space.Up(chart.x, chart.y);
		}

		/// Which up line a point is on: the floor under it
		public Vector3 Foot(Vector3 point)
		{
			Vector3 chart = space.FromLocal(point);
			return space.ToLocal(chart.x, OnFloor(chart.y), 0);
		}

		/// A place across the floor kept on it, so a camera past a wall still finds a cell
		private float OnFloor(float across) => Mathf.Clamp(across, -space.HalfWidth, space.HalfWidth);

		/// How far up a point stands; only differences between levels mean anything
		public float Level(Vector3 point) => space.FromLocal(point).z;

		/// A point on an up line at a level (Foot and Level's inverse)
		public Vector3 At(Vector3 foot, float level)
		{
			Vector3 chart = space.FromLocal(foot);
			return space.ToLocal(chart.x, OnFloor(chart.y), level);
		}

		/// A cell's frame: along the ring and across it
		public void Frame(Vector3 seed, out Vector3 east, out Vector3 north)
		{
			float s = space.FromLocal(seed).x;
			east = space.Along(s);
			north = space.Across(s);
		}

		/// A point in metres along and across from a seed, the short way round. Any point will do for a seed
		public Vector2 ToLocal(Vector3 seed, Vector3 point)
		{
			Vector3 from = space.FromLocal(seed);
			Vector3 to = space.FromLocal(point);
			return new Vector2(space.Delta(from.x, to.x), to.y - from.y);
		}

		/// A point in a frame round a seed, back at the seed's level
		public Vector3 ToWorld(Vector3 seed, Vector2 local)
		{
			Vector3 from = space.FromLocal(seed);
			return space.ToLocal(space.Wrap(from.x + local.x), from.y + local.y, from.z);
		}

		/// How far apart two points are along the ground; a ring has no radius to take into account
		public float Apart(Vector3 a, Vector3 b, float radius)
		{
			Vector3 from = space.FromLocal(a);
			Vector3 to = space.FromLocal(b);
			return space.Distance(from.x, from.y, to.x, to.y);
		}

		/// What a distance between feet is scaled by at a level: a ring's feet are real floor points, so nothing
		public float FootScale(float level) => 1;

		/// A ring has no horizon: the far side is always in view
		public float HorizonFrom(Vector3 point, float sea) => float.PositiveInfinity;

		/// How far from a level a point is, either way, so a camera outside the hull counts as far off
		public float HeightOver(Vector3 point, float level) => Mathf.Abs(Level(point) - level);

		/// The foot at a weighted mean of three feet. Weights may be 0. Feet are real floor points, so the mean holds at the seam
		public Vector3 Blend(Vector3 a, float wa, Vector3 b, float wb, Vector3 c, float wc) => Foot((a * wa + b * wb + c * wc) / (wa + wb + wc));

		/// A frame for clipping in double precision round a seed
		public ISurfacePlane Plane(Vector3 seed) => new StripPlane(space, seed);
	}
}
