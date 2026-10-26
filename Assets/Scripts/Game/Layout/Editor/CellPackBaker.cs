using System.Collections.Generic;
using UnityEngine;

namespace Layout
{
	/// Cuts every layer into the predefined per-cell plans and writes them as one pack (Assets/Generated/Layout, out of
	/// git): each cell's outline and edges, what it is, and its pieces of every strip, spot and special place that
	/// reaches into it, in its own frame
	public static class CellPackBaker
	{
		public static string PathFor(string body) => $"{WorldHeightsBaker.Folder}/{body} Cells Plan.pack";

		public static List<CellPlan> Cut(string bodyName)
		{
			WorldCells cells = WorldCellsBaker.Load(bodyName);
			WorldShore shore = WorldShoreBaker.Load(bodyName);
			WorldClimate climate = WorldClimateBaker.Load(bodyName);
			WorldRegions regions = WorldRegionsBaker.Load(bodyName);
			WorldSettlements settlements = WorldSettlementsBaker.Load(bodyName);
			WorldLandUse landUse = WorldLandUseBaker.Load(bodyName);
			WorldCover cover = WorldCoverBaker.Load(bodyName);
			WorldLanes lanes = WorldLanesBaker.Load(bodyName);
			WorldClaims claims = WorldClaimsBaker.Load(bodyName);
			WorldCorridors corridors = WorldCorridorsBaker.Load(bodyName);
			WorldSpecialPlaces special = WorldSpecialPlacesBaker.Load(bodyName);
			if (cells == null || shore == null || climate == null || regions == null || settlements == null || landUse == null || cover == null || lanes == null ||
			    claims == null || corridors == null || special == null)
			{
				return null;
			}

			// What runs along each edge, by the two cells it parts
			Dictionary<(int, int), EdgeKind> edgeKinds = new Dictionary<(int, int), EdgeKind>();
			foreach (CellEdge edge in lanes.Edges)
			{
				edgeKinds[(Mathf.Min(edge.left, edge.right), Mathf.Max(edge.left, edge.right))] = edge.kind;
			}

			List<CellPlan> plans = new List<CellPlan>(cells.Count);
			for (int c = 0; c < cells.Count; c++)
			{
				int corners = cells.CornerCount(c);
				CellPlan plan = new CellPlan
				{
					cell = c, seed = cells.Seeds[c], corners = new Vector2[corners], neighbours = new int[corners], edges = new EdgeKind[corners], use = landUse.Uses[c],
					cover = cover.Covers[c], shore = shore.Kinds[c], band = climate.Bands[c], wetness = climate.Wetness[c], usable = claims.Usable[c],
					region = regions.Region[c], settlement = settlements.SettlementOf[c], ring = settlements.Ring[c],
				};
				for (int k = 0; k < corners; k++)
				{
					plan.corners[k] = CellPlan.ToLocal(plan.seed, cells.Corner(c, k));
					int n = cells.Neighbour(c, k);
					plan.neighbours[k] = n;
					plan.edges[k] = edgeKinds.TryGetValue((Mathf.Min(c, n), Mathf.Max(c, n)), out EdgeKind kind) ? kind : EdgeKind.None;
				}
				plans.Add(plan);
			}

			// The strips: each corridor's segments, given to every cell they or their width reach, as runs of segments
			foreach (Corridor corridor in corridors.Corridors)
			{
				float margin = corridor.kind == ClaimKind.River ? claims.Settings.RiverBank : claims.Settings.RailwayMargin;
				Dictionary<int, List<int>> segmentsOf = new Dictionary<int, List<int>>();
				for (int s = 0; s < corridor.points.Length - 1; s++)
				{
					foreach (int cell in Reached(cells, corridor.points[s], corridor.points[s + 1], corridor.widths[s] / 2 + margin))
					{
						(segmentsOf.TryGetValue(cell, out List<int> list) ? list : segmentsOf[cell] = new List<int>()).Add(s);
					}
				}
				foreach (KeyValuePair<int, List<int>> entry in segmentsOf)
				{
					CellPlan plan = plans[entry.Key];
					List<int> segments = entry.Value;
					int run = 0;
					while (run < segments.Count)
					{
						int end = run;
						while (end + 1 < segments.Count && segments[end + 1] == segments[end] + 1)
						{
							end++;
						}
						int first = segments[run];
						int last = segments[end] + 1;
						CellPiece piece = new CellPiece
						{
							kind = corridor.kind, margin = margin, points = new Vector2[last - first + 1], widths = new float[last - first + 1],
							track = corridor.track != null ? new float[last - first + 1] : null,
						};
						for (int i = first; i <= last; i++)
						{
							piece.points[i - first] = CellPlan.ToLocal(plan.seed, corridor.points[i]);
							piece.widths[i - first] = corridor.widths[i];
							if (piece.track != null)
							{
								piece.track[i - first] = corridor.track[i];
							}
						}
						plan.pieces.Add(piece);
						run = end + 1;
					}
				}
			}

			// The spots: crossings, landmarks, ancient sites and lane crossings, given to every cell they reach
			foreach (SpotClaim spot in claims.Spots)
			{
				foreach (int cell in Reached(cells, spot.centre, spot.centre, spot.radius))
				{
					plans[cell].spots.Add(new CellSpot { kind = spot.kind, centre = CellPlan.ToLocal(plans[cell].seed, spot.centre), radius = spot.radius });
				}
			}

			// The special places, at their cells
			foreach (SpecialPlace place in special.Places)
			{
				plans[place.cell].specials.Add(new CellSpecial { kind = place.kind, at = CellPlan.ToLocal(plans[place.cell].seed, cells.Seeds[place.cell]) });
			}
			return plans;
		}

		/// The cells a segment, or its width either side, reaches: its ends and middle, and those points moved out sideways
		private static HashSet<int> Reached(WorldCells cells, Vector3 a, Vector3 b, float reach)
		{
			HashSet<int> found = new HashSet<int>();
			Vector3 along = b - a;
			Vector3 up = ((a + b) / 2).normalized;
			Vector3 side = along.sqrMagnitude > 1e-6f ? Vector3.Cross(up, along).normalized : Vector3.Cross(up, Vector3.right).normalized;
			Vector3 forward = along.sqrMagnitude > 1e-6f ? along.normalized : Vector3.Cross(side, up);
			foreach (Vector3 p in new[] { a, (a + b) / 2, b })
			{
				found.Add(cells.CellAt(p));
				found.Add(cells.CellAt(p + side * reach));
				found.Add(cells.CellAt(p - side * reach));
			}
			found.Add(cells.CellAt(a - forward * reach));
			found.Add(cells.CellAt(b + forward * reach));
			return found;
		}

		/// Cut and write; returns a line for the log
		public static string CutAndSave(string bodyName)
		{
			System.Diagnostics.Stopwatch timer = System.Diagnostics.Stopwatch.StartNew();
			List<CellPlan> plans = Cut(bodyName);
			if (plans == null)
			{
				return "Make every layer up to the lanes and claims first";
			}
			long cut = timer.ElapsedMilliseconds;
			string path = PathFor(bodyName);
			CellPack.Save(path, plans);
			return $"{bodyName}: {Summary(path)}; cut in {cut} ms, written in {timer.ElapsedMilliseconds - cut} ms";
		}

		/// The pack's size and its records', for reading
		public static string Summary(string path)
		{
			if (!System.IO.File.Exists(path))
			{
				return "Not written yet.";
			}
			using CellPack.Reader reader = new CellPack.Reader(path);
			long largest = 0;
			int largestCell = 0;
			long total = new System.IO.FileInfo(path).Length;
			for (int c = 0; c < reader.Count; c++)
			{
				long size = reader.Size(c);
				if (size > largest)
				{
					largest = size;
					largestCell = c;
				}
			}
			return $"{reader.Count:N0} cell plans, {total / 1048576f:F1} MB in all, {total / reader.Count / 1024f:F2} KB a cell on average, the largest {largest / 1024f:F1} KB (cell {largestCell})";
		}
	}
}
