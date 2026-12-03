using FairWeather;
using UnityEngine;

namespace DualContour
{
	/// The space the ground's recipe and shapes work in, and how it meets the layout's surface (docs/dual-contouring-plan.md,
	/// "Fair Weather on this ground"). Every height, up line and distance along the ground goes through here, so one recipe
	/// shapes a planet's ball and the ring's floor alike.
	///
	/// A point's level is how far up it stands: the planet's radius, or the height over the ring's floor. A foot is a point
	/// at the bottom of its up line, standing for the line: on the sphere its unit direction (a foot is its own up), on the
	/// strip the point on the floor's datum. Lift stands a foot at a level. The layout's points (cells' plans, rivers,
	/// railways, farms) are in the surface's own space: FromSurface brings them in, ToSurface takes the recipe's back.
	public abstract class GroundFrame
	{
		/// Whether the recipe's space is a flat chart (the ring's strip) rather than the planet's ball, for the few sums that
		/// keep the sphere's own maths so its ground stays exactly as it was
		public readonly bool Flat;

		/// The level heights are measured from: the planet's radius, nought on the strip
		public readonly float BaseRadius;

		protected GroundFrame(bool flat, float baseRadius)
		{
			Flat = flat;
			BaseRadius = baseRadius;
		}

		/// How far up a point stands
		public abstract float Level(Vector3 point);

		/// Which way is up at a point
		public abstract Vector3 Up(Vector3 point);

		/// The foot of a point's up line
		public abstract Vector3 Foot(Vector3 point);

		/// Up at a foot
		public abstract Vector3 FootUp(Vector3 foot);

		/// The foot under something standing at a point whose up is known: on the sphere that up, already a foot
		public abstract Vector3 FootUnder(Vector3 point, Vector3 up);

		/// A foot stood at a level
		public abstract Vector3 Lift(Vector3 foot, float level);

		/// The point at the base level on a point's up line, its level known
		public abstract Vector3 Base(Vector3 point, float level);

		/// How far apart two feet are along the ground (m): the chord on the sphere's base, straight on the strip
		public abstract float Apart(Vector3 footA, Vector3 footB);

		/// A point of the recipe's space in the surface's own
		public abstract Vector3 ToSurface(Vector3 point);

		/// A point of the surface's own space in the recipe's
		public abstract Vector3 FromSurface(Vector3 point);

		/// A direction at a point of the recipe's space, in the surface's own
		public abstract Vector3 ToSurfaceDirection(Vector3 point, Vector3 direction);

		/// A direction at a point of the surface's own space, in the recipe's
		public abstract Vector3 FromSurfaceDirection(Vector3 surfacePoint, Vector3 direction);

		/// Up at a point of the surface's own space (the body's), for what is placed there
		public abstract Vector3 SurfaceUp(Vector3 surfacePoint);

		/// Whether a point of the recipe's space lies this far or more past the ground's side edges (the ring's walls); the
		/// sphere has none
		public virtual bool Beyond(Vector3 point, float margin) => false;

		/// A point on the given level over a point
		public Vector3 At(Vector3 point, float level)
		{
			return Lift(Foot(point), level);
		}

		/// The foot under a point of the surface's own space
		public Vector3 FootOf(Vector3 surfacePoint)
		{
			return Foot(FromSurface(surfacePoint));
		}

		/// Points of the recipe's space in the surface's own: the same array on the sphere, where the two are one
		public Vector3[] ToSurface(Vector3[] points)
		{
			if (!Flat)
			{
				return points;
			}
			Vector3[] surface = new Vector3[points.Length];
			for (int i = 0; i < points.Length; i++)
			{
				surface[i] = ToSurface(points[i]);
			}
			return surface;
		}
	}

	/// A planet's ball (Humble Abode): the recipe's space is the planet's own, measured from its middle. Each sum is the
	/// one the recipe made before it had a frame, so the ground is the same to the bit
	public sealed class SphereFrame : GroundFrame
	{
		public SphereFrame(float radius) : base(false, radius)
		{
		}

		public override float Level(Vector3 point) => point.magnitude;

		public override Vector3 Up(Vector3 point) => point.normalized;

		public override Vector3 Foot(Vector3 point) => point.normalized;

		public override Vector3 FootUp(Vector3 foot) => foot;

		public override Vector3 FootUnder(Vector3 point, Vector3 up) => up;

		public override Vector3 Lift(Vector3 foot, float level) => foot * level;

		public override Vector3 Base(Vector3 point, float level) => point * (BaseRadius / level);

		public override float Apart(Vector3 footA, Vector3 footB) => (footA - footB).magnitude * BaseRadius;

		public override Vector3 ToSurface(Vector3 point) => point;

		public override Vector3 FromSurface(Vector3 point) => point;

		public override Vector3 ToSurfaceDirection(Vector3 point, Vector3 direction) => direction;

		public override Vector3 FromSurfaceDirection(Vector3 surfacePoint, Vector3 direction) => direction;

		public override Vector3 SurfaceUp(Vector3 surfacePoint) => surfacePoint.normalized;
	}

	/// A strip of ground round a ring (Fair Weather), unrolled into a flat chart: x along the ring (m), y the height over
	/// the floor, z across it. Along the ring, x is measured from Anchor the short way round, so a chart round the view is
	/// continuous and the ring's seam at s = 0 never splits it
	public sealed class StripFrame : GroundFrame
	{
		public readonly RingStrip Space;

		/// Where along the ring (m) the chart is continuous about: the world sets it to the view's place before a round
		public float Anchor;

		public StripFrame(RingStrip space, float anchor) : base(true, 0)
		{
			Space = space;
			Anchor = anchor;
		}

		public override float Level(Vector3 point) => point.y;

		public override Vector3 Up(Vector3 point) => Vector3.up;

		public override Vector3 Foot(Vector3 point) => new Vector3(point.x, 0, point.z);

		public override Vector3 FootUp(Vector3 foot) => Vector3.up;

		public override Vector3 FootUnder(Vector3 point, Vector3 up) => new Vector3(point.x, 0, point.z);

		public override Vector3 Lift(Vector3 foot, float level) => new Vector3(foot.x, level, foot.z);

		public override Vector3 Base(Vector3 point, float level) => new Vector3(point.x, 0, point.z);

		public override float Apart(Vector3 footA, Vector3 footB) => new Vector2(footA.x - footB.x, footA.z - footB.z).magnitude;

		public override Vector3 ToSurface(Vector3 point) => Space.ToLocal(Space.Wrap(point.x), point.z, point.y);

		public override Vector3 FromSurface(Vector3 point)
		{
			// (the space's chart is (s, a, h); the recipe's is (s, h, a))
			Vector3 chart = Space.FromLocal(point);
			return new Vector3(Anchor + Space.Delta(Anchor, chart.x), chart.z, chart.y);
		}

		public override Vector3 ToSurfaceDirection(Vector3 point, Vector3 direction)
		{
			float s = Space.Wrap(point.x);
			return Space.Along(s, point.z) * direction.x + Space.Up(s, point.z) * direction.y + Space.Across(s, point.z) * direction.z;
		}

		public override Vector3 FromSurfaceDirection(Vector3 surfacePoint, Vector3 direction)
		{
			Vector3 chart = Space.FromLocal(surfacePoint);
			return new Vector3(Vector3.Dot(direction, Space.Along(chart.x, chart.y)), Vector3.Dot(direction, Space.Up(chart.x, chart.y)),
				Vector3.Dot(direction, Space.Across(chart.x, chart.y)));
		}

		public override Vector3 SurfaceUp(Vector3 surfacePoint) => Space.Up(Space.FromLocal(surfacePoint).x);

		public override bool Beyond(Vector3 point, float margin) => Mathf.Abs(point.z) >= Space.HalfWidth + margin;

	}
}
