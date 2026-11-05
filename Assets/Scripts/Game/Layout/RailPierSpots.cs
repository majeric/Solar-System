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
	/// follows the paths as they change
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

		/// How far a pier keeps from what it mustn't stand on (m)
		public const float Clearance = 1;

		/// Half a pier's footprint across the line and along it (m: RailGraphs' pier columns and a tower's foot tier)
		private static readonly Vector2 ColumnHalf = new Vector2(2.8f, 0.9f), TowerHalf = new Vector2(3.7f, 2.4f);

		/// For the counts only, which kind of claim it was: the ways (lanes, streets and paths, their junctions and crossings,
		/// the join tiles, the ring's spine), and the rivers' channels
		private static readonly ClaimRules Ways = Rules(ClaimKind.Lane, ClaimKind.TownPath, ClaimKind.LaneCrossing, ClaimKind.JoinTile, ClaimKind.Spine);
		private static readonly ClaimRules Rivers = Rules(ClaimKind.River);

		/// What's counted, for the check (RailPierCheck); null when building
		public class Tally
		{
			public int Wanted, Moved, Dropped;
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
			return new ClaimRules { rows = rows };
		}

		/// What a pier of a kind standing at a piece's point (or between two) would stand on: its footprint and clearance,
		/// turned along the line
		public static Hit Blocked(CellPlan plan, CellPiece own, float point, RailPier kind)
		{
			int n = own.points.Length;
			int i0 = Mathf.Clamp(Mathf.FloorToInt(point), 0, n - 1), i1 = Mathf.Min(i0 + 1, n - 1);
			Vector2 at = Vector2.Lerp(own.points[i0], own.points[i1], point - i0);
			Vector2 along = (own.points[Mathf.Min(i0 + 1, n - 1)] - own.points[Mathf.Max(i0 - 1, 0)]).normalized;
			Vector2 across = new Vector2(-along.y, along.x);
			Vector2 half = (kind == RailPier.Tower ? TowerHalf : ColumnHalf) + Vector2.one * Clearance;
			ClaimRules rules = FarmPlanner.RulesFor(plan.surface);
			Hit hit = Hit.None;
			for (int i = 0; i <= 6; i++)
			{
				for (int j = 0; j <= 2; j++)
				{
					Vector2 p = at + across * Mathf.Lerp(-half.x, half.x, i / 6f) + along * Mathf.Lerp(-half.y, half.y, j / 2f);
					if (!rules.Allows(plan, p, Occupant.RailStructure))
					{
						Hit under = Under(plan, p);
						hit |= under != Hit.None ? under : Hit.Other;
					}
					hit |= OnRailway(plan, own, p) ? Hit.Railway : Hit.None;
				}
			}
			return hit;
		}

		/// Whether a point of a cell lies on a way or in a river's channel, for the counts and the sketch
		public static Hit Under(CellPlan plan, Vector2 p) =>
			(Ways.Allows(plan, p, Occupant.Building) ? Hit.None : Hit.Way) | (Rivers.Allows(plan, p, Occupant.Building) ? Hit.None : Hit.River);

		/// A pier's footprint and clearance at a piece's point, as four corners, for drawing
		public static Vector2[] Footprint(CellPiece own, float point, RailPier kind)
		{
			int n = own.points.Length;
			int i0 = Mathf.Clamp(Mathf.FloorToInt(point), 0, n - 1), i1 = Mathf.Min(i0 + 1, n - 1);
			Vector2 at = Vector2.Lerp(own.points[i0], own.points[i1], point - i0);
			Vector2 along = (own.points[Mathf.Min(i0 + 1, n - 1)] - own.points[Mathf.Max(i0 - 1, 0)]).normalized;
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

		/// A run's piers, from those the spacing wants (piece points, in order), each kept where it is clear, else moved to
		/// the nearest clear place within reach and more than a point from another pier, else left out unless that leaves a
		/// span over LongestSpan spacings. Points from first to last may carry a pier; a moved one may stand between two
		public static List<(float point, RailPier kind)> Placed(CellPlan plan, CellPiece piece, List<(int point, RailPier kind)> wanted, int first, int last, Tally tally = null)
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
				float reach = kind == RailPier.Tower ? TowerReach : ColumnReach;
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
				int spacing = kind == RailPier.Tower ? RailPiers.TowerEvery : RailPiers.ColumnEvery;
				if (next - previous <= LongestSpan * spacing)
				{
					if (tally != null)
					{
						tally.Dropped++;
					}
					continue;
				}
				placed.Add((point, kind));
				previous = point;
				Count(tally, hit, false, plan.cell);
				tally?.Unresolved.Add(plan.cell);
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
