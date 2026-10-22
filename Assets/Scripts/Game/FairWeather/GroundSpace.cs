using UnityEngine;

namespace FairWeather
{
	/// A chart of ground the generator builds into, in (s, a, h) coordinates:
	///   s  distance along the spine, 0 to Length metres (wrapping when the ground is closed)
	///   a  offset across it, -HalfWidth to +HalfWidth metres (0 is the spine: Fair Weather's canal)
	///   h  height above the datum, metres
	/// Every layer of the generator - land use, terrain, networks, parcels, buildings, ecology, props - works in this
	/// chart and nothing else, so the same code builds any ground that can answer these questions. Fair Weather's ring
	/// is a RingStrip: closed in s, a flat faceted floor round a circle. A town on a planet is a PlanetPatch: open in
	/// both axes, its frame the planet's own gnomonic patch. What a space answers one way and another answers the
	/// other is exactly the difference between the two places.
	/// There is no "current" space: every class that works in a chart is given the one it works in, so two places can
	/// be built or streamed at the same time without fighting over it.
	public abstract class GroundSpace
	{
		/// Fair Weather's ring, the one closed strip in the game
		public static readonly RingStrip Ring = RingStrip.FairWeather();

		/// Closed grounds wrap round in s (the ring); open ones stop at their ends
		public readonly bool IsClosed;

		/// The spine's length in metres: the ring's circumference, a patch's east-west reach
		public readonly float Length;

		/// Half the ground's width across the spine, metres
		public readonly float HalfWidth;

		/// How many slices along the spine the ground is cut into, for streaming and for staleness
		public readonly int Chunks;
		public readonly float ChunkLength;

		/// The spine's own water: Fair Weather's canal, half its width in metres (0 where there is none)
		public readonly float CanalHalfWidth;

		/// How far out the paths beside the spine reach, metres (0 where there are none)
		public readonly float PathOuter;

		/// Water's level, metres above the datum (negative: below it). Any hollow deeper than this fills.
		public readonly float WaterLevel;

		/// The radius the chart is projected on: the ring's floor, or the planet's
		public readonly float Radius;

		protected GroundSpace(bool closed, float length, float halfWidth, int chunks, float chunkLength,
			float canalHalfWidth, float pathOuter, float waterLevel, float radius)
		{
			IsClosed = closed;
			Length = length;
			HalfWidth = halfWidth;
			Chunks = chunks;
			ChunkLength = chunkLength;
			CanalHalfWidth = canalHalfWidth;
			PathOuter = pathOuter;
			WaterLevel = waterLevel;
			Radius = radius;
		}

		// ---- along the spine (the same for every ground: only IsClosed tells them apart)

		public float Wrap(float s) => IsClosed ? Mathf.Repeat(s, Length) : Mathf.Clamp(s, 0, Length);

		/// Shortest signed distance along the spine from s0 to s1 (round either way where it is closed)
		public float Delta(float s0, float s1)
		{
			if (!IsClosed)
			{
				return s1 - s0;
			}
			float d = Mathf.Repeat(s1 - s0, Length);
			return d > Length / 2 ? d - Length : d;
		}

		public float Distance(float s0, float a0, float s1, float a1)
		{
			float ds = Delta(s0, s1);
			float da = a1 - a0;
			return Mathf.Sqrt(ds * ds + da * da);
		}

		public int ChunkOf(float s) => Mathf.Clamp((int)(Wrap(s) / ChunkLength), 0, Chunks - 1);
		public float ChunkStart(int chunk) => chunk * ChunkLength;

		/// Metres along the spine for a fraction of the way round, in degrees (the ring's angle; a patch's arc)
		public float SFromDegrees(float degrees) => Mathf.Repeat(degrees, 360) * Mathf.Deg2Rad * Radius;

		// ---- the frame (what every ground has to answer for itself)

		/// Position in the place's own space of a chart point
		public abstract Vector3 ToLocal(float s, float a, float h);

		/// Chart point (s, a, h) of a position in the place's own space
		public abstract Vector3 FromLocal(Vector3 local);

		/// Which way is up at a chart point. On the ring this is the same all the way across the floor; on a planet
		/// patch it leans by a degree every hundred metres, so both coordinates matter.
		public abstract Vector3 Up(float s, float a);

		/// Which way the spine runs (increasing s) at a chart point
		public abstract Vector3 Along(float s, float a);

		/// Which way across the ground (increasing a) at a chart point. On the ring this is the spin axis, the same
		/// everywhere; on a planet patch it is north, which turns with the point. Everything built in a chart needs
		/// all three, so a building put together from along, across and up stands correctly on either ground.
		public abstract Vector3 Across(float s, float a);

		public Vector3 Up(float s) => Up(s, 0);
		public Vector3 Along(float s) => Along(s, 0);
		public Vector3 Across(float s) => Across(s, 0);

		/// A rotation standing upright on the ground, facing along the spine, turned by yaw (degrees) about up
		public Quaternion Upright(float s, float a, float yawDegrees)
		{
			Vector3 up = Up(s, a);
			return Quaternion.AngleAxis(yawDegrees, up) * Quaternion.LookRotation(Along(s, a), up);
		}

		public Quaternion Upright(float s, float yawDegrees = 0) => Upright(s, 0, yawDegrees);
	}

	/// A strip of ground closed round a circle: Fair Weather's ring. Its floor is flat facets, one per chunk (the
	/// walls and hull are faceted to match), so "the floor" at an angle is the facet's surface, not a true circle.
	/// The spin axis is along +Y and the floor round it in XZ, so a point is radial(s / R) * (floor radius - h) + Y * a.
	public sealed class RingStrip : GroundSpace
	{
		/// The angle each flat floor facet spans
		private readonly float facetStep;

		private RingStrip(float radius, float halfWidth, int chunks, float canalHalfWidth, float pathOuter,
			float waterLevel)
			: base(true, 2 * Mathf.PI * radius, halfWidth, chunks, 2 * Mathf.PI * radius / chunks,
				canalHalfWidth, pathOuter, waterLevel, radius)
		{
			facetStep = 2 * Mathf.PI / chunks;
		}

		/// Fair Weather's own ring: 1.5 km across, a 400 m floor in 96 facets, its canal 44 m wide
		public static RingStrip FairWeather() => new RingStrip(1500, 200, 96, 22, 40, -1.0f);

		public float Theta(float s) => s / Radius;
		public float S(float theta) => Mathf.Repeat(theta, 2 * Mathf.PI) * Radius;

		/// Distance from the axis to the flat floor facet under an angle (facet corners at Radius)
		public float FacetRadius(float theta)
		{
			float step = facetStep;
			float k = Mathf.Floor(theta / step);
			float d = theta - (k + 0.5f) * step;
			return Radius * Mathf.Cos(step / 2) / Mathf.Cos(d);
		}

		public Vector3 Radial(float s)
		{
			float theta = Theta(s);
			return new Vector3(Mathf.Cos(theta), 0, Mathf.Sin(theta));
		}

		public override Vector3 ToLocal(float s, float a, float h)
		{
			float theta = Theta(s);
			Vector3 radial = new Vector3(Mathf.Cos(theta), 0, Mathf.Sin(theta));
			return radial * (FacetRadius(theta) - h) + Vector3.up * a;
		}

		public override Vector3 FromLocal(Vector3 local)
		{
			float theta = Mathf.Atan2(local.z, local.x);
			float r = new Vector2(local.x, local.z).magnitude;
			float s = S(theta);
			return new Vector3(s, local.y, FacetRadius(Theta(s)) - r);
		}

		/// Up is towards the spin axis, the same all the way across the floor
		public override Vector3 Up(float s, float a) => -Radial(s);

		public override Vector3 Along(float s, float a)
		{
			float theta = Theta(s);
			return new Vector3(-Mathf.Sin(theta), 0, Mathf.Cos(theta));
		}

		/// Across the floor is along the spin axis
		public override Vector3 Across(float s, float a) => Vector3.up;
	}
}
