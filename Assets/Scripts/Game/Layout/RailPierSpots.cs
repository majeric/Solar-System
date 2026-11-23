using System.Collections.Generic;
using UnityEngine;

namespace Layout
{
	/// Where a viaduct's piers stand (Majeric, 2026-11-05: "You need to check if tressel pilots intersect paths"). The
	/// spacing puts them every RailPiers.ColumnEvery or TowerEvery plan points; ways, rivers and other railways are
	/// exclusive zones (Majeric, 2026-10-30), so a pier whose footprint, with a clearance, stands on one moves by rule:
	/// to the nearest clear point along the line, else it's left out and the span over the way is longer, as a viaduct's
	/// over a road is. Only where that would leave a span longer than LongestSpan spacings does it stay, counted. Whether
	/// a spot is free is the claim rules' answer for Occupant.RailStructure (ClaimRules.Allows, the join tiles with it), so it
	/// follows the paths as they change. The kit's rule (docs/intersections-kit.md, piece 13): a pier stands 1 m off a stream's channel and
	/// 1.5 m off each way's edge, and never in a way: an arcade's pier isn't moved (its arches keep one rhythm) but left out, the bay over
	/// the way then a deck span; where leaving it out would make a span too long, a pier in a way or a channel is left to a straddle
	/// (Straddle), never stood in it
	public static class RailPierSpots
	{
		/// What a pier stands on
		[System.Flags]
		public enum Hit : byte
		{
			None = 0,
			Way = 1,
			River = 2,
			Railway = 4,

			/// Another claim keeping a railway's structures off: a plot
			Other = 8,
		}

		/// How far a pier keeps from what it mustn't stand on (m): a river's channel, a plot, another railway
		public const float Clearance = 1;

		/// How far a pier keeps from a way's edge (m)
		public const float WayClearance = 1.5f;

		/// Half a pier's footprint across the line and along it (m: the viaduct kit's stone pier at its foot, a tower's foot tier), and a
		/// straddle's leg's
		private static readonly Vector2 ColumnHalf = new Vector2(3.0f, 0.9f), TowerHalf = new Vector2(3.7f, 2.4f), LegHalf = new Vector2(0.75f, 0.9f);

		/// The farthest a straddle's leg stands from the line (m), and the nearest (the leg beside the deck's own width)
		private const float StraddleFarthest = 10, StraddleNearest = 2.5f;

		/// The headroom a way under a viaduct needs (m: the kit's structure gauge for what passes under): a lane or a street, and a path
		public const float LaneHeadroom = 4.0f, PathHeadroom = 2.7f, EdgeHeadroom = 3.0f;

		/// For the counts only, which kind of claim it was: the ways (lanes, streets and paths, their junctions and crossings,
		/// the join tiles, the ring's spine), and the rivers' channels
		private static readonly ClaimRules Ways = Rules(ClaimKind.Lane, ClaimKind.TownPath, ClaimKind.LaneCrossing, ClaimKind.JoinTile, ClaimKind.Spine);
		private static readonly ClaimRules Rivers = Rules(ClaimKind.River);

		/// What's counted, for the check (RailPierCheck); null when building
		public class Tally
		{
			public int Wanted, Moved, Dropped;

			/// Piers that would have stood in a way or a channel, left to a straddle or out
			public int Straddled;
			public readonly int[] Before = new int[4], After = new int[4];
			public readonly List<int> Unresolved = new List<int>();
			public readonly List<(int cell, Hit hit)> Examples = new List<(int, Hit)>();
		}

		/// Rules where only these kinds keep a pier off (every other kind given a row keeping nothing off, as a kind without a
		/// row takes the default one)
		private static ClaimRules Rules(params ClaimKind[] kinds)
		{
			ClaimKind[] all = (ClaimKind[])System.Enum.GetValues(typeof(ClaimKind));
			ClaimRule[] rows = new ClaimRule[all.Length];
			for (int i = 0; i < all.Length; i++)
			{
				rows[i] = new ClaimRule { kind = all[i], core = System.Array.IndexOf(kinds, all[i]) >= 0 ? Occupant.Building : Occupant.None };
			}
			return new ClaimRules { rows = rows, claimsOnly = true };
		}

		/// What a pier of a kind standing at a piece's point (or between two) would stand on: its footprint and clearance,
		/// turned along the line
		public static Hit Blocked(CellPlan plan, CellPiece own, float point, RailPier kind) => Blocked(plan, own, point, kind == RailPier.Tower ? TowerHalf : ColumnHalf, 0);

		/// What a footprint of half sizes at a piece's point, offset across the line (+ to its left), would stand on: anything within
		/// Clearance of it, and a way within WayClearance
		private static Hit Blocked(CellPlan plan, CellPiece own, float point, Vector2 core, float offset)
		{
			Vector2 along = Along(own, point);
			Vector2 across = new Vector2(-along.y, along.x);
			Vector2 at = PointOf(own, point) + across * offset;
			Vector2 reach = core + Vector2.one * WayClearance, inner = core + Vector2.one * Clearance;
			ClaimRules rules = FarmPlanner.RulesFor(plan.surface);
			Hit hit = Hit.None;
			const int Across = 10, Lengthwise = 4;
			for (int i = 0; i <= Across; i++)
			{
				for (int j = 0; j <= Lengthwise; j++)
				{
					float u = Mathf.Lerp(-reach.x, reach.x, i / (float)Across), v = Mathf.Lerp(-reach.y, reach.y, j / (float)Lengthwise);
					bool near = Mathf.Abs(u) <= inner.x + 1e-4f && Mathf.Abs(v) <= inner.y + 1e-4f;
					Vector2 p = at + across * u + along * v;
					if (!rules.Allows(plan, p, Occupant.RailStructure))
					{
						Hit under = Under(plan, p);
						hit |= near ? under != Hit.None ? under : Hit.Other : under & Hit.Way;
					}
					hit |= near && OnRailway(plan, own, p) ? Hit.Railway : Hit.None;
				}
			}
			return hit;
		}

		/// A piece's point (or between two) in the plan, and its direction there
		public static Vector2 PointOf(CellPiece own, float point)
		{
			int n = own.points.Length;
			int i0 = Mathf.Clamp(Mathf.FloorToInt(point), 0, n - 1), i1 = Mathf.Min(i0 + 1, n - 1);
			return Vector2.Lerp(own.points[i0], own.points[i1], point - i0);
		}

		private static Vector2 Along(CellPiece own, float point)
		{
			int n = own.points.Length;
			int i0 = Mathf.Clamp(Mathf.FloorToInt(point), 0, n - 1);
			return (own.points[Mathf.Min(i0 + 1, n - 1)] - own.points[Mathf.Max(i0 - 1, 0)]).normalized;
		}

		/// The headroom a way at a point of a cell needs under a viaduct, and the way's width (0: no way there): a lane, a lane's crossing
		/// or a street 4 m, an edge path 3 m, any other path (a park path, a terrace path, a river walk) 2.7 m
		public static float Headroom(CellPlan plan, Vector2 p, out float width)
		{
			width = 0;
			float need = 0;
			float lane = plan.laneWidth > 0 ? plan.laneWidth : 4;
			for (int k = 0; k < plan.corners.Length; k++)
			{
				if (plan.edges[k] == EdgeKind.Lane && ClaimRules.Distance(p, plan.NodeAt(k), plan.NodeAt((k + 1) % plan.corners.Length), out float _) <= lane / 2)
				{
					need = LaneHeadroom;
					width = Mathf.Max(width, lane);
				}
			}
			foreach (CellCrossing crossing in plan.crossings)
			{
				Vector2 reach = crossing.along * (crossing.span / 2);
				if (crossing.kind != LaneCrossing.Refused && ClaimRules.Distance(p, crossing.centre - reach, crossing.centre + reach, out float _) <= lane / 2)
				{
					need = LaneHeadroom;
					width = Mathf.Max(width, lane);
				}
			}
			foreach (CellPath path in plan.paths)
			{
				if (ClaimRules.Distance(p, path.a, path.b, out float _) <= path.width / 2 + ClaimRules.TownVerge)
				{
					need = Mathf.Max(need, path.kind == PathKind.Street ? LaneHeadroom : path.kind == PathKind.Edge ? EdgeHeadroom : PathHeadroom);
					width = Mathf.Max(width, path.width);
				}
			}
			return need;
		}

		/// A straddle's two legs for a pier that can't stand at a point (in a way running along under the line): the nearest clear spot each
		/// side of the line out to StraddleFarthest, and the headroom the ways between them need; false if a side has none
		public static bool Straddle(CellPlan plan, CellPiece own, float point, out Vector2 legA, out Vector2 legB, out float headroom)
		{
			legA = legB = Vector2.zero;
			headroom = 0;
			Vector2 along = Along(own, point);
			Vector2 across = new Vector2(-along.y, along.x), at = PointOf(own, point);
			float left = -1, right = -1;
			for (float d = StraddleNearest; d <= StraddleFarthest && (left < 0 || right < 0); d += 0.5f)
			{
				if (left < 0 && Blocked(plan, own, point, LegHalf, d) == Hit.None)
				{
					left = d;
				}
				if (right < 0 && Blocked(plan, own, point, LegHalf, -d) == Hit.None)
				{
					right = d;
				}
			}
			if (left < 0 || right < 0)
			{
				return false;
			}
			legA = at + across * left;
			legB = at - across * right;
			for (int s = 0; s <= 8; s++)
			{
				headroom = Mathf.Max(headroom, Headroom(plan, Vector2.Lerp(legA, legB, s / 8f), out float _));
			}
			return true;
		}

		/// Whether a point of a cell lies on a way or in a river's channel, for the counts and the sketch
		public static Hit Under(CellPlan plan, Vector2 p) =>
			(Ways.Allows(plan, p, Occupant.Building) ? Hit.None : Hit.Way) | (Rivers.Allows(plan, p, Occupant.Building) ? Hit.None : Hit.River);

		/// A pier's footprint and clearance at a piece's point, as four corners, for drawing
		public static Vector2[] Footprint(CellPiece own, float point, RailPier kind)
		{
			Vector2 at = PointOf(own, point);
			Vector2 along = Along(own, point);
			Vector2 across = new Vector2(-along.y, along.x);
			Vector2 half = kind == RailPier.Tower ? TowerHalf : ColumnHalf;
			return new[] { at - across * half.x - along * half.y, at + across * half.x - along * half.y, at + across * half.x + along * half.y, at - across * half.x + along * half.y };
		}

		/// Whether a point lies on another railway's corridor where it's on the ground (beside another viaduct, whose bed is
		/// in the air, piers stand side by side)
		private static bool OnRailway(CellPlan plan, CellPiece own, Vector2 p)
		{
			foreach (CellPiece piece in plan.pieces)
			{
				if (piece == own || !WorldCorridors.IsRailway(piece.kind) || piece.points.Length < 2)
				{
					continue;
				}
				for (int i = 0; i + 1 < piece.points.Length; i++)
				{
					bool raised = piece.editHeight != null && float.IsNaN(piece.editHeight[i]) && float.IsNaN(piece.editHeight[i + 1]) && (piece.bore == null || !piece.bore[i]);
					if (!raised && ClaimRules.Distance(p, piece.points[i], piece.points[i + 1], out float along) <= Mathf.Lerp(piece.widths[i], piece.widths[i + 1], along) / 2)
					{
						return true;
					}
				}
			}
			return false;
		}

		/// How far a pier may move along the line, in plan points (a column a point, a tower two), in steps of half a point,
		/// and the longest span leaving piers out may make, in spacings
		private const float ColumnReach = 1, TowerReach = 2, Step = 0.5f, LongestSpan = 3;

		/// The longest span leaving a stone pier out may make, in plan points (the kit's deck between stone piers: to 30 m)
		private const int LongestDeckSpan = 3;

		/// A run's piers, from those the spacing wants (piece points, in order), each kept where it is clear, else moved to
		/// the nearest clear place within reach and more than a point from another pier (an arcade's never: its arches keep one
		/// rhythm), else left out unless that leaves a span over the longest (a tower's LongestSpan spacings, a stone pier's
		/// LongestDeckSpan points). One left standing where it is blocked stands in it only if what blocks it is another railway or
		/// another claim: never in a way or a river's channel, which go to straddles instead (the builder's to try) or are left out.
		/// Points from first to last may carry a pier; a moved one may stand between two
		public static List<(float point, RailPier kind)> Placed(CellPlan plan, CellPiece piece, List<(int point, RailPier kind)> wanted, int first, int last, Tally tally = null,
			List<float> straddles = null)
		{
			List<(float point, RailPier kind)> placed = new List<(float, RailPier)>();
			float previous = first - 1;
			for (int w = 0; w < wanted.Count; w++)
			{
				(int point, RailPier kind) = wanted[w];
				Hit hit = Blocked(plan, piece, point, kind);
				Count(tally, hit, true, plan.cell);
				if (hit == Hit.None)
				{
					placed.Add((point, kind));
					previous = point;
					continue;
				}
				float reach = kind == RailPier.Tower ? TowerReach : kind == RailPier.Column ? ColumnReach : 0;
				int next = w + 1 < wanted.Count ? wanted[w + 1].point : last + 1;
				float moved = -1;
				for (float step = Step; step <= reach && moved < 0; step += Step)
				{
					foreach (float to in new[] { point - step, point + step })
					{
						if (moved < 0 && to >= first && to <= last && to > previous + 1 && to < next - 1 && Blocked(plan, piece, to, kind) == Hit.None)
						{
							moved = to;
						}
					}
				}
				if (moved >= 0)
				{
					placed.Add((moved, kind));
					previous = moved;
					if (tally != null)
					{
						tally.Moved++;
					}
					continue;
				}
				float longest = kind == RailPier.Tower ? LongestSpan * RailPiers.TowerEvery : LongestDeckSpan;
				if (next - previous <= longest)
				{
					if (tally != null)
					{
						tally.Dropped++;
					}
					continue;
				}
				Count(tally, hit, false, plan.cell);
				tally?.Unresolved.Add(plan.cell);
				if ((hit & (Hit.Way | Hit.River)) != 0)
				{
					// (a straddle carries the deck as a pier would, so the next pier's span is counted from it)
					straddles?.Add(point);
					previous = point;
					if (tally != null)
					{
						tally.Straddled++;
					}
					continue;
				}
				placed.Add((point, kind));
				previous = point;
			}
			if (tally != null)
			{
				tally.Wanted += wanted.Count;
			}
			return placed;
		}

		private static void Count(Tally tally, Hit hit, bool before, int cell)
		{
			if (tally == null || hit == Hit.None)
			{
				return;
			}
			int[] counts = before ? tally.Before : tally.After;
			for (int k = 0; k < 4; k++)
			{
				counts[k] += ((int)hit & (1 << k)) != 0 ? 1 : 0;
			}
			if (before && tally.Examples.Count < 12)
			{
				tally.Examples.Add((cell, hit));
			}
		}
	}
}
