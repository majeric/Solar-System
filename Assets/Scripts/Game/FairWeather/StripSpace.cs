using UnityEngine;

namespace FairWeather
{
	/// A strip of ground the Fair Weather generator works on, in (s, a, h) coordinates (see RingSpace and the
	/// "Corridor space" section of docs/humble-abode-decoration-plan.md):
	///   s  distance along the spine, 0 to Length metres (wrapping when the strip is closed)
	///   a  offset across it, -HalfWidth to +HalfWidth metres (0 is the canal's centre line)
	///   h  height above the floor, metres
	/// The ring is a closed strip round a circle. A corridor on a planet will be an open strip along a curve; for now
	/// only Wrap and Delta know the difference, and the geometry is the ring's circle for both.
	/// RingSpace's static members forward to Current, which is the ring unless a corridor is being built.
	public sealed class StripSpace
	{
		// The ring's numbers, as constants, so its fields hold exactly the values the old RingSpace constants had
		private const float RingRadius = 1500;
		private const float RingHalfWidth = 200;
		private const int RingChunks = 96;
		private const float RingCircumference = 2 * Mathf.PI * RingRadius;
		private const float RingChunkLength = RingCircumference / RingChunks;
		private const float RingFacetStep = 2 * Mathf.PI / RingChunks;

		/// Fair Weather's ring
		public static readonly StripSpace Ring = new StripSpace(true, RingRadius, RingHalfWidth, RingChunks,
			RingCircumference, RingChunkLength, RingFacetStep, 22, 40, -1.0f);

		/// The strip the generator is working on now (the ring unless a corridor is being built)
		public static StripSpace Current = Ring;

		/// Closed strips wrap round (the ring); open ones stop at their ends
		public readonly bool IsClosed;

		/// The spine's radius (the ring's floor corners; the circle its floor is faceted round)
		public readonly float Radius;
		public readonly float HalfWidth;
		public readonly int Chunks;

		/// The spine's length: the ring's circumference
		public readonly float Length;
		public readonly float ChunkLength;

		// The canal and its paths (the fixed frame)
		public readonly float CanalHalfWidth;
		public readonly float PathOuter;

		/// Water's level, metres above the flat floor (negative: below it)
		public readonly float WaterLevel;

		/// The angle each flat floor facet spans
		private readonly float facetStep;

		private StripSpace(bool closed, float radius, float halfWidth, int chunks, float length, float chunkLength,
			float facetStep, float canalHalfWidth, float pathOuter, float waterLevel)
		{
			IsClosed = closed;
			Radius = radius;
			HalfWidth = halfWidth;
			Chunks = chunks;
			Length = length;
			ChunkLength = chunkLength;
			this.facetStep = facetStep;
			CanalHalfWidth = canalHalfWidth;
			PathOuter = pathOuter;
			WaterLevel = waterLevel;
		}

		/// An open strip of a given length, cut into chunks of about chunkLength (its spine is still to come; until
		/// then its geometry is a circle of the given radius)
		public static StripSpace Open(float length, float halfWidth, float chunkLength, float radius,
			float canalHalfWidth, float pathOuter, float waterLevel)
		{
			int chunks = Mathf.Max(1, Mathf.CeilToInt(length / chunkLength));
			return new StripSpace(false, radius, halfWidth, chunks, length, length / chunks, 2 * Mathf.PI / chunks,
				canalHalfWidth, pathOuter, waterLevel);
		}

		public float Theta(float s) => s / Radius;
		public float S(float theta) => Mathf.Repeat(theta, 2 * Mathf.PI) * Radius;
		public float SFromDegrees(float degrees) => Mathf.Repeat(degrees, 360) * Mathf.Deg2Rad * Radius;
		public float Wrap(float s) => IsClosed ? Mathf.Repeat(s, Length) : Mathf.Clamp(s, 0, Length);

		/// Shortest signed distance along the strip from s0 to s1 (round either way on a closed strip)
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

		/// Local position of a strip-space point
		public Vector3 ToLocal(float s, float a, float h)
		{
			float theta = Theta(s);
			Vector3 radial = new Vector3(Mathf.Cos(theta), 0, Mathf.Sin(theta));
			return radial * (FacetRadius(theta) - h) + Vector3.up * a;
		}

		/// Strip-space point of a local position
		public Vector3 FromLocal(Vector3 local)
		{
			float theta = Mathf.Atan2(local.z, local.x);
			float r = new Vector2(local.x, local.z).magnitude;
			float s = S(theta);
			return new Vector3(s, local.y, FacetRadius(Theta(s)) - r);
		}

		/// Local "up" (towards the axis) at a position along the strip
		public Vector3 Up(float s) => -Radial(s);

		/// Local direction along the strip (increasing s)
		public Vector3 Along(float s)
		{
			float theta = Theta(s);
			return new Vector3(-Mathf.Sin(theta), 0, Mathf.Cos(theta));
		}

		/// A rotation standing upright on the floor at s, facing along the strip, turned by yaw (degrees) about up
		public Quaternion Upright(float s, float yawDegrees = 0)
		{
			Vector3 up = Up(s);
			return Quaternion.AngleAxis(yawDegrees, up) * Quaternion.LookRotation(Along(s), up);
		}
	}
}
