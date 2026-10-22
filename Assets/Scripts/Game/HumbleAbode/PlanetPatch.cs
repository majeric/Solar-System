using FairWeather;
using UnityEngine;

namespace HumbleAbode
{
	/// A patch of a planet's surface as a chart the generator can build into: the other ground beside Fair Weather's
	/// ring (see FairWeather.GroundSpace). The chart's (s, a, h) are
	///   s  metres east across the patch, 0 at its western edge to Length at its eastern one
	///   a  metres north of the patch's centre line, -HalfWidth to +HalfWidth (the line a town's main street runs on,
	///      the planet's answer to the canal down the middle of the ring)
	///   h  metres above the datum, a sphere at DatumRadius (the planet's own radius, or a site's terrace)
	/// A PatchFrame does the projection, so the chart sits on the planet exactly where the terrain, the holes and the
	/// scatter think it does. Two things differ from the ring and both come out of the frame: the patch is open at
	/// both ends rather than wrapping, and up leans by about a degree every hundred metres instead of staying put, so
	/// a building half a kilometre away stands on its own vertical. Everything else the generator asks - how far along
	/// to a point, which chunk a point is in, where the water stands - the patch answers the same way the ring does,
	/// which is why one generator can read either.
	/// A patch's meshes are built about a near origin rather than about the planet's centre (a million metres away
	/// loses all the precision), so the chart is told where that origin is and hands out positions in it.
	public sealed class PlanetPatch : GroundSpace
	{
		/// Where the chart sits on the planet, and the projection
		public readonly PatchFrame Frame;

		/// The sphere h is measured from, metres from the planet's centre
		public readonly float DatumRadius;

		/// The chart's origin in the frame's own map: (s, a) = (0, 0) is here
		public readonly Vector2 MapOrigin;

		/// Where the place's local space sits in the planet's, and the turns between them
		private readonly Vector3 placeOrigin;
		private readonly Quaternion toPlace, toPlanet;

		private PlanetPatch(PatchFrame frame, Rect map, float datumRadius, float waterLevel, int chunks,
			Vector3 origin, Quaternion rotation)
			: base(false, map.width, map.height / 2, chunks, map.width / chunks, 0, 0, waterLevel, frame.Radius)
		{
			Frame = frame;
			DatumRadius = datumRadius;
			MapOrigin = new Vector2(map.xMin, map.center.y);
			placeOrigin = origin;
			toPlanet = rotation;
			toPlace = Quaternion.Inverse(rotation);
		}

		/// A chart over a rectangle of a frame's map, cut into chunks of about chunkLength for streaming. The datum
		/// is the sphere h is measured from; sea is the sea's radius, so water stands where the ground falls below it.
		/// origin and rotation place the chart's output in the patch's own local space (identity: the planet's).
		public static PlanetPatch Over(PatchFrame frame, Rect map, float datumRadius, float sea,
			float chunkLength = 60, Vector3 origin = default, Quaternion rotation = default)
		{
			if (rotation == default)
			{
				rotation = Quaternion.identity;
			}
			int chunks = Mathf.Max(1, Mathf.CeilToInt(map.width / chunkLength));
			return new PlanetPatch(frame, map, datumRadius, sea - datumRadius, chunks, origin, rotation);
		}

		/// A chart centred on a frame, reaching halfLength east and west and halfWidth north and south
		public static PlanetPatch Around(PatchFrame frame, float halfLength, float halfWidth, float datumRadius,
			float sea, float chunkLength = 60) =>
			Over(frame, new Rect(-halfLength, -halfWidth, 2 * halfLength, 2 * halfWidth), datumRadius, sea, chunkLength);

		/// The frame's own map point for a chart point
		public Vector2 Map(float s, float a) => new Vector2(s + MapOrigin.x, a + MapOrigin.y);

		/// The chart point for a map point
		public Vector2 Chart(Vector2 map) => map - MapOrigin;

		/// The yaw (degrees) a facing direction in the map comes to in the chart: 0 faces east along the chart
		public static float Yaw(Vector2 front) => Mathf.Atan2(-front.x, front.y) * Mathf.Rad2Deg;

		public override Vector3 ToLocal(float s, float a, float h)
		{
			Vector2 map = Map(s, a);
			return toPlace * (Frame.Point(map.x, map.y, DatumRadius + h) - placeOrigin);
		}

		public override Vector3 FromLocal(Vector3 local)
		{
			Vector3 planet = placeOrigin + toPlanet * local;
			Vector2 map = Frame.ToMap(planet.normalized);
			Vector2 chart = Chart(map);
			return new Vector3(chart.x, chart.y, planet.magnitude - DatumRadius);
		}

		/// Up is the planet's own radial at that point, so it leans across the patch
		public override Vector3 Up(float s, float a)
		{
			Vector2 map = Map(s, a);
			return toPlace * Frame.Direction(map.x, map.y);
		}

		/// East at that point: the frame's east, laid flat against the planet where the chart leans
		public override Vector3 Along(float s, float a)
		{
			Vector2 map = Map(s, a);
			Vector3 up = Frame.Direction(map.x, map.y);
			return toPlace * Vector3.ProjectOnPlane(Frame.East, up).normalized;
		}

		public override Vector3 Across(float s, float a) => Vector3.Cross(Up(s, a), Along(s, a));
	}
}
