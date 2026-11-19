using UnityEngine;

namespace World
{
	/// The Pad Bridge station's measures the game needs, as the station graph builds them (RailGraphs.Stations is in the
	/// editor's assembly, which the game can't see): where its pad stands, and where its street flight's foot (the street's
	/// socket) lies for a given height of the town's ground
	public static class StationMeasures
	{
		/// The plinth's back across the line, the platform's top, the deck's centre across the line and the pad's top over
		/// the line, half the street flight's width (m)
		public const float PlinthBack = 16, PlatformTop = 0.95f, DeckX = 2, PadTop = 7.1f, StreetFlightHalf = 3;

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
		/// the line to say or unknown (then the outside of the line's curve decides). Read the same at the bake (the station's
		/// street, WorldStreets) and in the game (RailNetwork), so the street and the platform agree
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

		/// The street's socket (the foot of the street's flight; Majeric, 2026-11-15: no forecourt, "remove it from the design
		/// entirely") across the line from the track's centre (m)
		public static float StreetSocket(float townGround) => PlinthBack + FlightRun(townGround);

		/// The forms a station takes, by its level over the land under it (Majeric, 2026-11-12: "Level first, arches where not"):
		/// on its own levelled ground, raised on stone arches with no bench under it, or sunk in a cutting
		public enum Form
		{
			Ground,
			Raised,
			Sunk,
		}

		/// How far a station's level may stand from the land's mean under its plinth and still stand on levelled ground (m)
		public const float FormBand = 3;

		/// How far a raised station's piers go into the ground below the lowest land under it (m)
		public const float PierDig = 1.5f;

		/// The one rule for a station's form, asked by the bench (WorldStreets), the railway (RailNetwork) and the graph's
		/// inputs alike: overLand is its level less the land's mean under its plinth
		public static Form FormOf(float overLand) => overLand > FormBand ? Form.Raised : overLand < -FormBand ? Form.Sunk : Form.Ground;

		/// Half the footprint the land is read over across the line and along it (m): the plinth's back and the deck's far
		/// edge, the plinth's ends with their courses
		public const float FootprintHalf = 17.5f, FootprintHalfLength = 47.5f;

		/// The points the land under a station's plinth is read at: a grid of seven along by three across, about its centre
		/// (directions scaled to the centre's radius)
		public static Vector3[] Footprint(Vector3 centre, Vector3 along, Vector3 across)
		{
			Vector3[] points = new Vector3[21];
			float radius = centre.magnitude;
			int k = 0;
			for (int i = -3; i <= 3; i++)
			{
				foreach (float v in new[] { -FootprintHalf, 0, FootprintHalf })
				{
					points[k++] = (centre + along.normalized * (i * FootprintHalfLength / 3) + across.normalized * v).normalized * radius;
				}
			}
			return points;
		}

		/// From the land's heights at the footprint's points and the station's level: its height over the land's mean, rounded to
		/// the half metre as the graph's inputs are, and how far its piers reach below that mean (to the lowest land and PierDig
		/// more); the form follows from the first (FormOf)
		public static float OverLand(float level, float[] land, out float footing)
		{
			float sum = 0, lowest = float.PositiveInfinity;
			foreach (float h in land)
			{
				sum += h;
				lowest = Mathf.Min(lowest, h);
			}
			float mean = sum / Mathf.Max(1, land.Length);
			footing = Mathf.Ceil((mean - lowest + PierDig) * 2) / 2;
			return Mathf.Round((level - mean) * 2) / 2;
		}
	}
}
