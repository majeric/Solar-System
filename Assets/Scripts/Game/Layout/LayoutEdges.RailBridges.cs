using System.Collections;
using System.Collections.Generic;
using GeometryNodes;
using UnityEngine;

namespace Layout
{
	/// The railway's river bridges from the bridge kit, in its style B, a white girder on round white piers (Majeric, 2026-11-05:
	/// rail bridges are style B; "Bridge should be able to follow a path and curve"). A point of the line is a bridge's where it's
	/// carried (no bed) inside a river bridge's claim spot (a culvert's or a trough's keeps its bed) and stands lower over the
	/// ground than a viaduct (RailBridgeHighest): every cell holding it leaves the viaduct's deck and piers off it, and the cell
	/// the spot's middle stands in builds the bridge once: the kit's girder span along the line's own points (BridgeKit follows
	/// them), the track over it, and a stone abutment at each end facing the span. Higher, a river's crossing stays the
	/// viaduct's
	public partial class LayoutEdges
	{
		private GeometryGraph railGirder, railAbutment;

		/// Over the ground higher than this at a bridge's points, the line crosses on the viaduct instead (m): the low bridges stand
		/// 4 to 11 m up, the viaducts over rivers 16 m and more, so no bridge is split between the two
		internal const float RailBridgeHighest = 15;

		/// How far the track's top stands over the girder's deck (m: its ballast and sleepers), and the girder's verge beyond the
		/// rails' corridor
		internal const float BridgeBallast = 0.35f, BridgeVerge = 0.5f;

		/// What a cell gathers of a bridge as its runs go by: its points by number along the line, each the rail's place and the
		/// ground's, and the corridor's width
		private sealed class RailBridgeParts
		{
			public readonly SortedDictionary<int, (Vector3 rail, Vector3 ground)> points = new SortedDictionary<int, (Vector3, Vector3)>();
			public CellPiece piece;
			public float width;
			public bool own;
		}

		private void LoadRailBridgeGraphs()
		{
			railGirder = FeatureGraph("World/Bridges/Bridge Girder Span");
			railAbutment = FeatureGraph("World/Bridges/Bridge Abutment");
		}

		/// Which of a run's points are a river bridge's (and gathers them by bridge): a carried run's points inside a river
		/// bridge's spot, standing lower than RailBridgeHighest over the ground there. Every run's points are noted in seen, by
		/// piece and point, for the bridges' ends on the banks
		private bool[] OnRailBridges(CellPlan plan, Vector3[] railPoints, Vector3[] ground, Vector3[] directions, int from, int count, Dictionary<CellSpot, RailBridgeParts> bridges,
			Dictionary<(CellPiece, int), (Vector3 rail, Vector3 ground)> seen)
		{
			bool[] on = new bool[count];
			if (!railGirder)
			{
				return on;
			}
			for (int i = 0; i < count; i++)
			{
				(CellPiece piece, int k) = PieceAt(plan, directions[from + i]);
				if (piece != null)
				{
					seen[(piece, k)] = (railPoints[i], ground[from + i]);
				}
				if (piece == null || !float.IsNaN(piece.editHeight[k]) || piece.bore != null && piece.bore[k] || railPoints[i].magnitude - ground[from + i].magnitude > RailBridgeHighest)
				{
					continue;
				}
				foreach (CellSpot spot in plan.spots)
				{
					if (spot.kind != ClaimKind.Bridge || (spot.centre - piece.points[k]).sqrMagnitude > spot.radius * spot.radius)
					{
						continue;
					}
					on[i] = true;
					if (!bridges.TryGetValue(spot, out RailBridgeParts parts))
					{
						bridges[spot] = parts = new RailBridgeParts { own = Inside(plan.corners, spot.centre), width = piece.widths[k], piece = piece };
					}
					parts.points[k] = (railPoints[i], ground[from + i]);
					break;
				}
			}
			return on;
		}

		/// The plan's railway piece and point lying at a direction from the planet's centre
		private (CellPiece piece, int k) PieceAt(CellPlan plan, Vector3 direction)
		{
			foreach (CellPiece piece in plan.pieces)
			{
				if (!WorldCorridors.IsRailway(piece.kind) || piece.track == null || piece.editHeight == null)
				{
					continue;
				}
				for (int k = 0; k < piece.points.Length; k++)
				{
					if ((host.Surface.Foot(plan.ToWorld(piece.points[k])) - direction).sqrMagnitude < 1e-8f)
					{
						return (piece, k);
					}
				}
			}
			return (null, 0);
		}

		/// The bridges this cell owns: each from the line's last point on its bed before the span to its first after (the banks,
		/// where the embankment ends), the line carried on the kit's girder a ballast below the track, the track along it, and an
		/// abutment at each end turned to face the span
		private IEnumerator RailBridges(GameObject holder, CellPlan plan, Dictionary<CellSpot, RailBridgeParts> bridges, Dictionary<(CellPiece, int), (Vector3 rail, Vector3 ground)> seen,
			float bodyScale)
		{
			int made = 0;
			foreach (RailBridgeParts parts in bridges.Values)
			{
				if (!parts.own || parts.points.Count < 1)
				{
					continue;
				}
				int first = int.MaxValue, last = int.MinValue;
				foreach (int k in parts.points.Keys)
				{
					first = Mathf.Min(first, k);
					last = Mathf.Max(last, k);
				}
				foreach (int bank in new[] { first - 1, last + 1 })
				{
					if (seen.TryGetValue((parts.piece, bank), out (Vector3 rail, Vector3 ground) end))
					{
						parts.points[bank] = end;
					}
				}
				if (parts.points.Count < 2)
				{
					continue;
				}
				List<Vector3> rail = new List<Vector3>(), under = new List<Vector3>();
				foreach ((Vector3 at, Vector3 ground) in parts.points.Values)
				{
					rail.Add(at);
					under.Add(ground);
				}
				Vector3[] deck = rail.ConvertAll(p => p - host.Surface.Up(p) * BridgeBallast).ToArray();
				int n = deck.Length;
				float span = 0;
				for (int i = 1; i < n; i++)
				{
					span += Vector3.Distance(deck[i - 1], deck[i]);
				}
				string what = $"River Bridge {++made}";
				Dictionary<string, object> inputs = BridgeInputs(plan, what, span, deck, under[n / 2], bodyScale);
				inputs["Style"] = 1;
				inputs["Longest"] = span;
				// No kit piers on the railway's girder: its round piers stood as thin poles by the stream (Majeric's pictures, 2026-11-12).
				// The girder spans the stream alone; a span longer than a deck between stone piers may carry takes a stone pier the kit's
				// clearance off each side of the channel instead (LayoutEdges.Piers)
				RiverBridgePiers(holder.transform, plan, rail, under, span, (float)inputs["Channel From"], (float)inputs["Channel To"], what);
				inputs["Channel From"] = 0f;
				inputs["Channel To"] = 0f;
				foreach ((GeometryGraph graph, Vector3[] points, string label) in new[]
				{
					(railGirder, deck, what),
					(railAbutment, End(deck, 0), $"{what} Near Abutment"),
					(railAbutment, End(deck, n - 1), $"{what} Far Abutment"),
				})
				{
					if (!graph)
					{
						continue;
					}
					IEnumerator building = Run(holder.transform, graph, EdgeKind.None, points, 0, points.Length, label, parts.width, BridgeVerge, BridgeSlots, extra: inputs);
					while (building.MoveNext())
					{
						yield return building.Current;
					}
				}
				// The track on the girder, from bank to bank
				IEnumerator laying = Run(holder.transform, track, EdgeKind.None, rail.ToArray(), 0, n, $"{what} Track");
				while (laying.MoveNext())
				{
					yield return laying.Current;
				}
			}
		}

		/// A run's stretches of two or more points off the river bridges, for the viaduct's deck where the run carries on past one
		private static List<Vector3[]> OffBridge(Vector3[] points, bool[] onBridge)
		{
			List<Vector3[]> off = new List<Vector3[]>();
			List<Vector3> stretch = new List<Vector3>();
			for (int i = 0; i <= points.Length; i++)
			{
				if (i < points.Length && !onBridge[i])
				{
					stretch.Add(points[i]);
					continue;
				}
				if (stretch.Count >= 2)
				{
					off.Add(stretch.ToArray());
				}
				stretch.Clear();
			}
			return off;
		}

		/// Two points about a bridge's end, along the span from it, so an abutment set on their middle faces the span
		private static Vector3[] End(Vector3[] deck, int end)
		{
			int inward = end == 0 ? 1 : deck.Length - 2;
			Vector3 along = (deck[inward] - deck[end]).normalized;
			return new[] { deck[end] - along, deck[end] + along };
		}
	}
}
