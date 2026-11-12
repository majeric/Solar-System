using UnityEngine;

namespace World
{
	/// The Pad Bridge station's measures the game needs, as the station graph builds them (RailGraphs.Stations is in the
	/// editor's assembly, which the game can't see): where its pad stands, and where its forecourt's street socket lies
	/// for a given height of the town's ground
	public static class StationMeasures
	{
		/// The plinth's back across the line, the platform's top, the deck's centre across the line and the pad's top over
		/// the line, the forecourt's depth (m)
		public const float PlinthBack = 16, PlatformTop = 0.95f, DeckX = 2, PadTop = 7.1f, ForecourtDepth = 20;

		/// A station's ground inputs are kept within this of its level (m), as the graph's ranges are
		public const float GroundReach = 15;

		private const float Riser = 0.17f, Tread = 0.28f, LongestTread = 0.9f, LandingLength = 1.5f, CoursesRun = 3 * 0.45f;
		private const int RisersPerFlight = 12;

		/// How far a flight from the plinth's top runs out to land height metres over the levelled ground (m): its steps'
		/// least run, or the courses and the graded slope's (1 in 3, 1 in 2 where that would run past 20 m), whichever is
		/// longer
		public static float FlightRun(float height)
		{
			float slope = Mathf.Abs(height) * (Mathf.Abs(height) * 3 > 20 ? 2 : 3) + CoursesRun;
			float count = Mathf.Max(3, Mathf.Max(Mathf.Ceil(Mathf.Abs(height - PlatformTop) / Riser), Mathf.Floor(slope / LongestTread)));
			float landings = Mathf.Floor((count - 1) / RisersPerFlight);
			float least = count * Tread + landings * LandingLength;
			return Mathf.Max(least, slope);
		}

		/// Where a station's town's centre lies, clearly beyond this either side of its line (m), the platform faces it
		public const float TownClear = 10;

		/// Which side of a station's line its town's centre lies: +1 on the side right points to, -1 the other, 0 too near
		/// the line to say or unknown (then the outside of the line's curve decides). Read the same at the bake (WorldStreets'
		/// forecourt bench) and in the game (RailNetwork), so the forecourt's ground and the platform agree
		public static float TownSide(Vector3 town, Vector3 at, Vector3 right)
		{
			if (town == Vector3.zero)
			{
				return 0;
			}
			Vector3 up = at.normalized;
			float side = Vector3.Dot(Vector3.ProjectOnPlane(town.normalized * at.magnitude - at, up), right.normalized);
			return Mathf.Abs(side) < TownClear ? 0 : Mathf.Sign(side);
		}

		/// The forecourt's street socket (the middle of its town edge) across the line from the track's centre (m)
		public static float StreetSocket(float townGround) => PlinthBack + FlightRun(townGround) + ForecourtDepth;
	}
}
