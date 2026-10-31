using System.Collections.Generic;
using UnityEngine;

namespace Layout
{
	/// Where a way (a lane or a town's way, a straight piece in a cell plan's frame) meets the rivers and railways in the
	/// plan: the middle of each meeting, how far along the way what it crosses reaches (a river's channel and banks, a
	/// railway's bed and the slopes of its cutting or bank, wider the shallower the angle, at most 3 times), and whether
	/// the plan leaves the ground alone there (a viaduct or a tunnel). Shared by the cell plans' baker (the lanes) and
	/// the edges' builder (the town's ways), so both see the same crossings. A railway's meeting carries the track's
	/// height there, which a level crossing is laid at
	public static class WayCrossings
	{
		public struct Meeting
		{
			public bool river;
			public Vector2 centre;
			public float span;
			public float width;

			/// The length of way a level crossing's panels take to reach past the sleepers on both the way's edges, by the
			/// meeting's angle, without the way's own width (Panels)
			public float sleepers;

			/// The sine of the angle they meet at (at least a third), 1 square on
			public float sine;

			/// The same as it really is, for asking how square they meet
			public float trueSine;
			public bool structure;

			/// The railway's track height (m over the base surface, as CellPiece.track), NaN for a river
			public float track;

			/// Which way what it crosses runs here (unit, in the plan's frame)
			public Vector2 crossed;

			/// How long a deck square on a river has to be to span it (m), as span is for this angle
			public float square;

			/// How long a level crossing's panels are for a way this wide
			public float Panels(float width) => sleepers + width * Mathf.Sqrt(1 - sine * sine) / sine;
		}

		/// The sleepers' half length, and how far past them a panel runs (m)
		private const float SleeperHalf = 1.3f, PastSleepers = 0.7f;

		/// A deck's end stands this far past the water (m), and its corners are allowed for this wide a way when the
		/// way meets the river on the skew
		private const float PastWater = 1, SkewedWay = 5;

		public static List<Meeting> Along(CellPlan plan, Vector2 a, Vector2 b)
		{
			List<Meeting> meetings = new List<Meeting>();
			Vector2 along = (b - a).normalized;
			foreach (CellPiece piece in plan.pieces)
			{
				bool river = piece.kind == ClaimKind.River;
				if ((!river && !WorldCorridors.IsRailway(piece.kind)) || piece.points.Length < 2)
				{
					continue;
				}
				for (int i = 0; i + 1 < piece.points.Length; i++)
				{
					Vector2 p = piece.points[i], q = piece.points[i + 1];
					if (!Meet(a, b, p, q, out float t))
					{
						continue;
					}
					Vector2 crossed = (q - p).normalized;
					float half = piece.editHalf != null ? Mathf.Lerp(piece.editHalf[i], piece.editHalf[i + 1], t) : Mathf.Lerp(piece.widths[i], piece.widths[i + 1], t) / 2;
					float sides = piece.editSides != null ? Mathf.Lerp(piece.editSides[i], piece.editSides[i + 1], t) : 0;
					float trueSine = Mathf.Abs(along.x * crossed.y - along.y * crossed.x);
					float sine = Mathf.Max(trueSine, 1 / 3f);
					// A bridge spans the water, which stands part way up the banks (LayoutRivers), its ground on either side
					// raised to it (WaySeats); a railway's crossing takes in its bed and the slopes of its earthworks
					float skew = SkewedWay * Mathf.Sqrt(1 - sine * sine) / sine;
					float span = river ? 2 * (half + sides * LayoutRivers.WaterUpTheBanks + PastWater) / sine + skew : 2 * (half + sides + 1) / sine;
					meetings.Add(new Meeting
					{
						river = river, centre = Vector2.Lerp(p, q, t), span = span, width = Mathf.Lerp(piece.widths[i], piece.widths[i + 1], t), sine = sine, trueSine = trueSine,
						sleepers = 2 * (SleeperHalf + PastSleepers) / sine, crossed = crossed, square = 2 * (half + sides * LayoutRivers.WaterUpTheBanks + PastWater),
						structure = piece.bore != null && piece.bore[i] && piece.bore[i + 1] || piece.editHeight != null && float.IsNaN(piece.editHeight[i]) && float.IsNaN(piece.editHeight[i + 1]),
						track = !river && piece.track != null ? Mathf.Lerp(piece.track[i], piece.track[i + 1], t) : float.NaN,
					});
				}
			}
			return Joined(meetings, a, along);
		}

		/// Meetings of the same kind whose reaches along the way overlap as one, reaching over both: where a river's
		/// course is cut into stretches that overlap in a plan, one crossing, not two built over each other (to-do
		/// bug-overlapping-town-bridges-9204)
		private static List<Meeting> Joined(List<Meeting> meetings, Vector2 a, Vector2 along)
		{
			if (meetings.Count < 2)
			{
				return meetings;
			}
			meetings.Sort((x, y) => Vector2.Dot(x.centre - a, along).CompareTo(Vector2.Dot(y.centre - a, along)));
			List<Meeting> joined = new List<Meeting>();
			foreach (Meeting meeting in meetings)
			{
				int last = joined.FindLastIndex(m => m.river == meeting.river);
				if (last >= 0)
				{
					Meeting before = joined[last];
					float s0 = Vector2.Dot(before.centre - a, along) - before.span / 2, e0 = s0 + before.span;
					float s1 = Vector2.Dot(meeting.centre - a, along) - meeting.span / 2, e1 = s1 + meeting.span;
					if (s1 <= e0)
					{
						float start = Mathf.Min(s0, s1), end = Mathf.Max(e0, e1);
						before.centre = a + along * ((start + end) / 2);
						before.span = end - start;
						before.width = Mathf.Max(before.width, meeting.width);
						before.square = Mathf.Max(before.square, meeting.square + Mathf.Abs(Vector2.Dot(meeting.centre - before.centre, along)) * 2);
						before.sleepers = Mathf.Abs(Vector2.Dot(meeting.centre - before.centre, along)) * 2 + Mathf.Max(before.sleepers, meeting.sleepers);
						before.sine = Mathf.Min(before.sine, meeting.sine);
						before.trueSine = Mathf.Min(before.trueSine, meeting.trueSine);
						before.structure &= meeting.structure;
						joined[last] = before;
						continue;
					}
				}
				joined.Add(meeting);
			}
			return joined;
		}

		/// The track's height (as CellPiece.track) where the plan's railway passes nearest this point, NaN with no railway
		public static float TrackAt(CellPlan plan, Vector2 at)
		{
			float nearest = float.PositiveInfinity, track = float.NaN;
			foreach (CellPiece piece in plan.pieces)
			{
				if (!WorldCorridors.IsRailway(piece.kind) || piece.track == null || piece.points.Length < 2)
				{
					continue;
				}
				for (int i = 0; i + 1 < piece.points.Length; i++)
				{
					Vector2 p = piece.points[i], q = piece.points[i + 1];
					Vector2 s = q - p;
					float t = s.sqrMagnitude > 0 ? Mathf.Clamp01(Vector2.Dot(at - p, s) / s.sqrMagnitude) : 0;
					float d = (p + s * t - at).sqrMagnitude;
					if (d < nearest)
					{
						nearest = d;
						track = Mathf.Lerp(piece.track[i], piece.track[i + 1], t);
					}
				}
			}
			return track;
		}

		/// Whether a point lies within this far of the banks of a river in the plan, and the water's level there (m, as the
		/// heights are), of the highest where two come close
		public static bool RiverAt(CellPlan plan, Vector2 at, float beyond, out float water)
		{
			water = float.NaN;
			foreach (CellPiece piece in plan.pieces)
			{
				if (piece.kind != ClaimKind.River || piece.editHeight == null)
				{
					continue;
				}
				for (int i = 0; i + 1 < piece.points.Length; i++)
				{
					Vector2 p = piece.points[i], s = piece.points[i + 1] - p;
					float t = s.sqrMagnitude > 0 ? Mathf.Clamp01(Vector2.Dot(at - p, s) / s.sqrMagnitude) : 0;
					float d = (p + s * t - at).magnitude;
					float reach = Mathf.Lerp(piece.editHalf[i], piece.editHalf[i + 1], t) + Mathf.Lerp(piece.editSides[i], piece.editSides[i + 1], t) + beyond;
					float level = Mathf.Lerp(piece.editHeight[i], piece.editHeight[i + 1], t) + LayoutRivers.WaterDepth;
					if (d <= reach && !(level <= water))
					{
						water = level;
					}
				}
			}
			return !float.IsNaN(water);
		}

		/// Whether segment a-b meets segment p-q, and how far along p-q (0 to 1)
		private static bool Meet(Vector2 a, Vector2 b, Vector2 p, Vector2 q, out float t)
		{
			Vector2 r = b - a, s = q - p;
			float denominator = r.x * s.y - r.y * s.x;
			t = 0;
			if (Mathf.Abs(denominator) < 1e-6f)
			{
				return false;
			}
			Vector2 ap = p - a;
			float u = (ap.x * s.y - ap.y * s.x) / denominator;
			t = (ap.x * r.y - ap.y * r.x) / denominator;
			return u >= 0 && u <= 1 && t >= 0 && t <= 1;
		}
	}
}
