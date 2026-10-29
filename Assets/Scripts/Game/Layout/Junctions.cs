using System.Collections.Generic;
using UnityEngine;

namespace Layout
{
	/// Where ways meet at a node, worked out the way road builders do it (CityEngine's crossings, the usual procedural
	/// road junction): each way's edge is run on until it meets the next way's edge round the node; each way stops where
	/// those meeting points are; and one patch fills the middle, so the ways neither overlap there nor leave notches and
	/// spikes (Majeric, 2026-10-28: "work on path intersections"). Works in a plane round the node, the node at the origin
	public static class Junctions
	{
		/// Ways within this (degrees) of running straight on: their edges barely meet, so the patch is bevelled at the node
		private const float RunningOn = 5;

		/// A meeting point is kept within this many half widths of the node (two ways nearly side by side meet far away)
		private const float Farthest = 4;

		/// Solves one node. directions: each way's direction away from the node (unit); halves: each way's half width.
		/// Returns how far from the node each way's own strip should start (a lone way: minus its half width, a square end
		/// past the node); fills outline with the patch round the node, anticlockwise, to be fanned from the node (empty
		/// for a lone way). Given them, lefts and rights get where each way's left and right edges (looking away from the
		/// node) leave the patch: a verge along that side starts there
		public static float[] Solve(IList<Vector2> directions, IList<float> halves, List<Vector2> outline, float[] lefts = null, float[] rights = null)
		{
			int n = directions.Count;
			float[] trims = new float[n];
			lefts ??= new float[n];
			rights ??= new float[n];
			System.Array.Clear(lefts, 0, n);
			System.Array.Clear(rights, 0, n);
			outline.Clear();
			if (n == 0)
			{
				return trims;
			}
			if (n == 1)
			{
				trims[0] = -halves[0];
				return trims;
			}

			// Round the node anticlockwise
			int[] order = new int[n];
			float[] angles = new float[n];
			for (int i = 0; i < n; i++)
			{
				order[i] = i;
				angles[i] = Mathf.Atan2(directions[i].y, directions[i].x);
			}
			System.Array.Sort(angles, order);

			// Where each way's left edge meets the next way's right edge
			List<Vector2>[] between = new List<Vector2>[n];
			for (int o = 0; o < n; o++)
			{
				int i = order[o];
				int j = order[(o + 1) % n];
				Vector2 di = directions[i];
				Vector2 dj = directions[j];
				Vector2 left = new Vector2(-di.y, di.x) * halves[i];
				Vector2 right = new Vector2(dj.y, -dj.x) * halves[j];
				float gap = Vector2.SignedAngle(di, dj);
				if (gap <= 0)
				{
					gap += 360;
				}
				between[o] = new List<Vector2>();
				if (Mathf.Abs(gap - 180) < RunningOn)
				{
					// Running on: bevelled at the node
					between[o].Add(left);
					between[o].Add(right);
					continue;
				}
				// left + di s = right + dj t (round the outside of a bend that is behind the node: a mitre, not a trim)
				Vector2 rhs = right - left;
				float det = Cross(di, -dj);
				Vector2 meet;
				if (Mathf.Abs(det) < 1e-6f)
				{
					meet = (left + right) / 2;
				}
				else
				{
					float s = Cross(rhs, -dj) / det;
					meet = left + di * s;
				}
				float most = Farthest * Mathf.Max(halves[i], halves[j]);
				if (meet.magnitude > most)
				{
					meet = meet.normalized * most;
				}
				between[o].Add(meet);
				lefts[i] = Mathf.Max(0, Vector2.Dot(meet, di));
				rights[j] = Mathf.Max(0, Vector2.Dot(meet, dj));
				trims[i] = Mathf.Max(trims[i], lefts[i]);
				trims[j] = Mathf.Max(trims[j], rights[j]);
			}

			// The patch: each way's end across its width, then the meeting points to the next way
			for (int o = 0; o < n; o++)
			{
				int i = order[o];
				Vector2 d = directions[i];
				Vector2 side = new Vector2(-d.y, d.x) * halves[i];
				outline.Add(d * trims[i] - side);
				outline.Add(d * trims[i] + side);
				outline.AddRange(between[o]);
			}
			return trims;
		}

		/// The patch's area (m²), to leave out one with none (two ways running straight on)
		public static float Area(List<Vector2> outline)
		{
			float area = 0;
			for (int k = 0; k < outline.Count; k++)
			{
				area += Cross(outline[k], outline[(k + 1) % outline.Count]);
			}
			return area / 2;
		}

		private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;
	}
}
