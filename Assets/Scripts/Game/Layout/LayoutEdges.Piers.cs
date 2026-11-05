using System.Collections.Generic;
using UnityEngine;

namespace Layout
{
	/// A viaduct's piers: where its spacing wants them (RailPiers), moved off the ways, rivers and other railways by rule
	/// (RailPierSpots), each a column pair or a tower with its girder
	public partial class LayoutEdges
	{
		/// The piers under a viaduct run's deck (its points from deckFirst to deckLast): the run's plan points, their
		/// directions and ground, and the spacing's piers as (run point, plan point); none on a river bridge's points (skip),
		/// which the bridge kit carries (LayoutEdges.RailBridges)
		private void Piers(Transform holder, CellPlan plan, Vector3[] railPoints, Vector3[] directions, Vector3[] ground, int from, List<(int at, int point)> piers, int deckFirst,
			int deckLast, string what, bool[] skip = null)
		{
			if (piers.Count == 0)
			{
				return;
			}
			// The piece's points from the run's: a run point p is the piece's point p + start
			CellPiece piece = PieceAt(plan, piers[0].point, directions[from + piers[0].at]);
			int start = piece != null ? piers[0].point - piece.firstPoint - piers[0].at : 0;
			List<(int point, RailPier kind)> wanted = new List<(int, RailPier)>();
			foreach ((int p, int point) in piers)
			{
				RailPier kind = p < deckFirst || p > deckLast || skip != null && skip[p] ? RailPier.None : RailPiers.At(point, railPoints[p].magnitude - ground[from + p].magnitude);
				if (kind != RailPier.None)
				{
					wanted.Add((point - (piece?.firstPoint ?? 0), kind));
				}
			}
			// (no piece found: the piers stand where the spacing put them, as before)
			List<(float point, RailPier kind)> placed = piece != null
				? RailPierSpots.Placed(plan, piece, wanted, start + deckFirst, start + deckLast)
				: wanted.ConvertAll(w => ((float)w.point, w.kind));
			int count = railPoints.Length;
			foreach ((float k, RailPier kind) in placed)
			{
				// A pier moved between two points stands on a line of three through it, the ground under it between theirs
				float at = piece != null ? k - start : k - piers[0].point + piers[0].at;
				int p = Mathf.Clamp(Mathf.FloorToInt(at), 0, count - 1), q = Mathf.Min(p + 1, count - 1);
				float f = at - p;
				Vector3 here = Vector3.Lerp(railPoints[p], railPoints[q], f);
				Vector3[] line = { railPoints[Mathf.Max(f > 0 ? p : p - 1, 0)], here, railPoints[q] };
				Vector3 under = Vector3.Lerp(ground[from + p], ground[from + q], f);
				string label = $"{(kind == RailPier.Column ? "Pier" : "Tower")} {p + 1}{(f > 0 ? " and a half" : "")} of {what}";
				if (kind == RailPier.Column)
				{
					Pier(holder, line, 1, under, label);
				}
				else
				{
					Tower(holder, line, 1, under, label);
				}
			}
		}

		/// The plan's railway piece holding a plan point that lies at a direction from the planet's centre
		private CellPiece PieceAt(CellPlan plan, int point, Vector3 direction)
		{
			foreach (CellPiece piece in plan.pieces)
			{
				int k = point - piece.firstPoint;
				if (WorldCorridors.IsRailway(piece.kind) && k >= 0 && k < piece.points.Length && (host.Surface.Foot(plan.ToWorld(piece.points[k])) - direction).sqrMagnitude < 1e-8f)
				{
					return piece;
				}
			}
			return null;
		}
	}
}
