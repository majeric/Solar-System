using FairWeather;
using UnityEngine;

namespace Layout
{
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
			return space.ToLocal(chart.x, chart.y, 0);
		}

		/// How far up a point stands; only differences between levels mean anything
		public float Level(Vector3 point) => space.FromLocal(point).z;

		/// A point on an up line at a level (Foot and Level's inverse)
		public Vector3 At(Vector3 foot, float level)
		{
			Vector3 chart = space.FromLocal(foot);
			return space.ToLocal(chart.x, chart.y, level);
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

		/// How far apart two points are along the ground
		public float Apart(Vector3 a, Vector3 b)
		{
			Vector3 from = space.FromLocal(a);
			Vector3 to = space.FromLocal(b);
			return space.Distance(from.x, from.y, to.x, to.y);
		}

		/// What a distance between feet is scaled by at a level: a ring's feet are real floor points, so nothing
		public float FootScale(float level) => 1;

		/// A ring has no horizon: the far side is always in view
		public float HorizonFrom(Vector3 point) => float.PositiveInfinity;
	}
}
