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
			public bool structure;

			/// The railway's track height (m over the base surface, as CellPiece.track), NaN for a river
			public float track;
		}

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
					float sine = Mathf.Max(Mathf.Abs(along.x * crossed.y - along.y * crossed.x), 1 / 3f);
					meetings.Add(new Meeting
					{
						river = river, centre = Vector2.Lerp(p, q, t), span = 2 * (half + sides + 1) / sine, width = Mathf.Lerp(piece.widths[i], piece.widths[i + 1], t),
						structure = piece.editHeight != null && float.IsNaN(piece.editHeight[i]) && float.IsNaN(piece.editHeight[i + 1]),
						track = !river && piece.track != null ? Mathf.Lerp(piece.track[i], piece.track[i + 1], t) : float.NaN,
					});
				}
			}
			return meetings;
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
