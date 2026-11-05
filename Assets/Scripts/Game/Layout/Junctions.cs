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
		/// Ways within this (degrees) of running straight on: their edges never meet, so they simply join at the node. Kept
		/// tiny: a wider bevel leaves a slight bend's ends apart with a bow-tie of no area between them
		private const float RunningOn = 0.05f;

		/// A meeting point is kept within this many half widths of the node (two ways nearly side by side meet far away)
		private const float Farthest = 4;

		/// Solves one node. directions: each way's direction away from the node (unit); halves: each way's half width.
		/// Returns how far from the node each way's own strip should start (a lone way: minus its half width, a square end
		/// past the node); fills outline with the patch round the node, anticlockwise, to be fanned from the node (empty
		/// for a lone way). Given them, lefts and rights get where each way's left and right edges (looking away from the
		/// node) leave the patch: a verge along that side starts there. corners, if given, gets each pair of ways whose edges
		/// meet (way i's left edge and the next way round's right edge) and where: the inside corner of their verges
		public static float[] Solve(IList<Vector2> directions, IList<float> halves, List<Vector2> outline, float[] lefts = null, float[] rights = null,
			List<(int left, int right, Vector2 meet)> corners = null)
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
				corners?.Add((i, j, meet));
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

		/// A point near a node of the planet, given in the node's own frame (CellPlan's, round the node): along the way
		/// from it towards another point, and across to its left. The junctions' patches are worked out in this frame, so
		/// a way's ends taken here are the patch's corners exactly, whichever cell lays either
		public static Vector3 AtNode(ISurface surface, Vector3 node, Vector3 toward, float along, float across)
		{
			Vector2 d = surface.ToLocal(node, toward).normalized;
			return surface.ToWorld(node, d * along + new Vector2(-d.y, d.x) * across);
		}

		/// How far a point lies from a node, in the node's own frame
		public static float Distance(ISurface surface, Vector3 node, Vector3 other) => surface.ToLocal(node, other).magnitude;

		/// How long the two handles of a lane's ease onto a socket are, as a share of the ease's length
		public const float EaseHandle = 0.4f;

		/// The tightest bend (m) of a lane's ease, in plan: leaving the point start heading along heading, arriving at end
		/// heading against facing. LayoutEdges lays this same curve
		public static float EaseBend(Vector2 start, Vector2 heading, Vector2 end, Vector2 facing)
		{
			const int Samples = 24;
			float handle = (end - start).magnitude * EaseHandle;
			Vector2 c1 = start + heading * handle, c2 = end + facing * handle;
			float tightest = float.MaxValue;
			for (int i = 0; i <= Samples; i++)
			{
				float t = i / (float)Samples, u = 1 - t;
				Vector2 first = 3 * u * u * (c1 - start) + 6 * u * t * (c2 - c1) + 3 * t * t * (end - c2);
				Vector2 second = 6 * u * (c2 - 2 * c1 + start) + 6 * t * (end - 2 * c2 + c1);
				float cross = Mathf.Abs(first.x * second.y - first.y * second.x);
				if (cross > 1e-6f)
				{
					tightest = Mathf.Min(tightest, Mathf.Pow(first.magnitude, 3) / cross);
				}
			}
			return tightest;
		}

		/// Each way keeps at least this much of its own between the patches at its ends (m); a shorter one is merged away
		public const float ShortestWay = 1.5f;

		/// A merged junction's nodes stay within this of its middle (m), so a run of short ways can't grow one without end
		private const float WidestMerge = 25;

		/// Joins nodes too close for their patches (junction consolidation, as OSMnx's consolidate_intersections, SUMO's
		/// junctions.join and CityEngine's node snapping do): where the patches at a way's two ends would leave it less than
		/// ShortestWay, its two nodes become one, at their middle, and the way disappears into the one patch there. Repeated
		/// until every way has room, since a merged node's patch is bigger. corners: every node's place by its number;
		/// ways: the nodes each way joins and its half width; links: other pairs of nodes that lie close (cell edges no way
		/// runs along), merged when their patches would overlap. Returns where each moved node now is (others stay put).
		/// refused counts merges left undone: one that would lay two ways over each other, or spread a junction too wide
		public static Dictionary<int, Vector3> Merge(ISurface surface, IList<Vector3> corners, IList<(int a, int b, float half)> ways, out int merged, out int refused,
			IList<(int a, int b)> links = null)
		{
			Dictionary<int, int> parent = new Dictionary<int, int>();
			Dictionary<int, List<int>> members = new Dictionary<int, List<int>>();
			int Find(int x)
			{
				while (parent.TryGetValue(x, out int p) && p != x)
				{
					x = p;
				}
				return x;
			}
			foreach ((int a, int b, float _) in ways)
			{
				foreach (int x in new[] { a, b })
				{
					if (!parent.ContainsKey(x))
					{
						parent[x] = x;
						members[x] = new List<int> { x };
					}
				}
			}
			Dictionary<int, Vector3> place = new Dictionary<int, Vector3>();
			Vector3 Place(int root)
			{
				if (place.TryGetValue(root, out Vector3 known))
				{
					return known;
				}
				List<int> group = members[root];
				if (group.Count == 1)
				{
					return corners[group[0]];
				}
				Vector3 sum = Vector3.zero;
				float size = 0;
				foreach (int m in group)
				{
					sum += surface.Foot(corners[m]);
					size += surface.Level(corners[m]);
				}
				return place[root] = surface.At(surface.Foot(sum), size / group.Count);
			}

			merged = refused = 0;
			HashSet<(int, int)> refusedPairs = new HashSet<(int, int)>();
			List<Vector2> directions = new List<Vector2>();
			List<float> halves = new List<float>();
			List<Vector2> outline = new List<Vector2>();
			for (int round = 0; round < 12; round++)
			{
				// Each node's arms, and how far its patch reaches along each
				Dictionary<int, List<(int way, int other)>> arms = new Dictionary<int, List<(int, int)>>();
				for (int w = 0; w < ways.Count; w++)
				{
					int ra = Find(ways[w].a), rb = Find(ways[w].b);
					if (ra == rb)
					{
						continue;
					}
					foreach ((int here, int there) in new[] { (ra, rb), (rb, ra) })
					{
						if (!arms.TryGetValue(here, out List<(int, int)> list))
						{
							arms[here] = list = new List<(int, int)>();
						}
						list.Add((w, there));
					}
				}
				Dictionary<(int node, int way), float> reach = new Dictionary<(int, int), float>();
				Dictionary<int, float> size = new Dictionary<int, float>();
				foreach (KeyValuePair<int, List<(int way, int other)>> entry in arms)
				{
					Vector3 node = Place(entry.Key);
					directions.Clear();
					halves.Clear();
					foreach ((int way, int other) in entry.Value)
					{
						directions.Add(surface.ToLocal(node, Place(other)).normalized);
						halves.Add(ways[way].half);
					}
					float[] trims = Solve(directions, halves, outline);
					float widest = 0;
					foreach (Vector2 p in outline)
					{
						widest = Mathf.Max(widest, p.magnitude);
					}
					size[entry.Key] = widest;
					for (int i = 0; i < entry.Value.Count; i++)
					{
						float most = Mathf.Max(0, trims[i]);
						foreach (Vector2 p in outline)
						{
							most = Mathf.Max(most, Vector2.Dot(p, directions[i]));
						}
						reach[(entry.Key, entry.Value[i].way)] = most;
					}
				}

				// The ways left too short, the shortest first
				List<(float slack, int a, int b)> tooShort = new List<(float, int, int)>();
				for (int w = 0; w < ways.Count; w++)
				{
					int ra = Find(ways[w].a), rb = Find(ways[w].b);
					if (ra == rb || refusedPairs.Contains((Mathf.Min(ra, rb), Mathf.Max(ra, rb))))
					{
						continue;
					}
					float slack = Distance(surface, Place(ra), Place(rb)) - reach[(ra, w)] - reach[(rb, w)];
					if (slack < ShortestWay)
					{
						tooShort.Add((slack, ra, rb));
					}
				}
				// Patches at nodes no way joins, close enough to overlap
				for (int l = 0; links != null && l < links.Count; l++)
				{
					int ra = Find(links[l].a), rb = Find(links[l].b);
					if (ra == rb || !size.TryGetValue(ra, out float sa) || !size.TryGetValue(rb, out float sb) || sa <= 0 || sb <= 0 ||
					    refusedPairs.Contains((Mathf.Min(ra, rb), Mathf.Max(ra, rb))))
					{
						continue;
					}
					float slack = Distance(surface, Place(ra), Place(rb)) - sa - sb;
					if (slack < 0)
					{
						tooShort.Add((slack, ra, rb));
					}
				}
				if (tooShort.Count == 0)
				{
					break;
				}
				tooShort.Sort((x, y) => x.slack.CompareTo(y.slack));
				foreach ((float _, int a, int b) in tooShort)
				{
					int ra = Find(a), rb = Find(b);
					if (ra == rb)
					{
						continue;
					}
					// Not where two of the ways would then join the same two nodes (a way each side of a small cell), nor too wide
					HashSet<int> fromA = new HashSet<int>();
					HashSet<int> fromB = new HashSet<int>();
					foreach ((int wa, int wb, float _) in ways)
					{
						int x = Find(wa), y = Find(wb);
						if (x == ra || y == ra)
						{
							fromA.Add(x == ra ? y : x);
						}
						if (x == rb || y == rb)
						{
							fromB.Add(x == rb ? y : x);
						}
					}
					fromA.Remove(ra);
					fromA.Remove(rb);
					bool twice = fromA.Overlaps(fromB);
					List<int> group = new List<int>(members[ra]);
					group.AddRange(members[rb]);
					Vector3 middle = Vector3.zero;
					foreach (int m in group)
					{
						middle += surface.Foot(corners[m]);
					}
					middle = surface.At(surface.Foot(middle), surface.Level(corners[group[0]]));
					bool wide = false;
					foreach (int m in group)
					{
						wide |= Distance(surface, middle, corners[m]) > WidestMerge;
					}
					if (twice || wide)
					{
						refusedPairs.Add((Mathf.Min(ra, rb), Mathf.Max(ra, rb)));
						refused++;
						continue;
					}
					parent[rb] = ra;
					members[ra] = group;
					members.Remove(rb);
					place.Remove(ra);
					place.Remove(rb);
					merged++;
				}
			}

			Dictionary<int, Vector3> moved = new Dictionary<int, Vector3>();
			foreach (KeyValuePair<int, List<int>> entry in members)
			{
				if (entry.Value.Count < 2)
				{
					continue;
				}
				Vector3 at = Place(entry.Key);
				foreach (int m in entry.Value)
				{
					moved[m] = at;
				}
			}
			return moved;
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
