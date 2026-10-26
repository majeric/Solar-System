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
			WorldGroundEdits edits = WorldGroundEditsBaker.Load(bodyName);
			WorldStreets streets = WorldStreetsBaker.Load(bodyName);
			if (cells == null || shore == null || climate == null || regions == null || settlements == null || landUse == null || cover == null || lanes == null ||
			    claims == null || corridors == null || special == null || edits == null || streets == null)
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
					terraceStep = settlements.SettlementOf[c] >= 0 ? edits.Steps[settlements.SettlementOf[c]] : 0, station = claims.WholeCell[c] == ClaimKind.Station,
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

			// The strips: each corridor's pieces reaching each cell, with their widths, track and ground edit (the edits'
			// pieces reach as far as their earthworks, so a cell has every bit of strip or bank that touches it)
			List<(LineEdit piece, int line, int first)>[] editPieces = edits.ByCell(cells);
			for (int c = 0; c < cells.Count; c++)
			{
				if (editPieces[c] == null)
				{
					continue;
				}
				CellPlan plan = plans[c];
				foreach ((LineEdit edit, int l, int first) in editPieces[c])
				{
					Corridor corridor = corridors.Corridors[l];
					int n = edit.points.Length;
					CellPiece piece = new CellPiece
					{
						kind = corridor.kind, margin = corridor.kind == ClaimKind.River ? claims.Settings.RiverBank : claims.Settings.RailwayMargin, points = new Vector2[n],
						widths = new float[n], track = corridor.track != null ? new float[n] : null, editHalf = edit.half, editSides = edit.sides, editHeight = edit.height,
					};
					for (int i = 0; i < n; i++)
					{
						piece.points[i] = CellPlan.ToLocal(plan.seed, corridor.points[first + i]);
						piece.widths[i] = corridor.widths[first + i];
						if (piece.track != null)
						{
							piece.track[i] = corridor.track[first + i];
						}
					}
					plan.pieces.Add(piece);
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

			// Each settled cell's piece of its settlement's outline
			List<Vector3>[] outlines = edits.OutlineByCell(cells, settlements);
			for (int c = 0; c < cells.Count; c++)
			{
				if (outlines[c] == null || plans[c].terraceStep <= 0)
				{
					continue;
				}
				foreach (Vector3 p in outlines[c])
				{
					plans[c].outline.Add(CellPlan.ToLocal(plans[c].seed, p));
				}
			}

			// The junctions' pads, levelling their spots
			List<PadEdit>[] pads = edits.PadsByCell(cells);
			for (int c = 0; c < cells.Count; c++)
			{
				if (pads[c] == null)
				{
					continue;
				}
				foreach (PadEdit pad in pads[c])
				{
					foreach (CellSpot spot in plans[c].spots)
					{
						if ((plans[c].ToWorld(spot.centre) - pad.centre).sqrMagnitude < 0.01f)
						{
							spot.level = pad.height;
						}
					}
				}
			}

			// The paths inside the settlements reaching each cell, and each settled cell's plots
			streets.ByCell(cells, out List<StreetPath>[] cellPaths, out List<Plot>[] cellPlots);
			List<Bench>[] cellBenches = streets.BenchesByCell(cells);
			for (int c = 0; c < cells.Count; c++)
			{
				CellPlan plan = plans[c];
				foreach (StreetPath path in cellPaths[c] ?? new List<StreetPath>())
				{
					plan.paths.Add(new CellPath { kind = path.kind, a = CellPlan.ToLocal(plan.seed, path.a), b = CellPlan.ToLocal(plan.seed, path.b), width = path.width });
				}
				foreach (Plot plot in cellPlots[c] ?? new List<Plot>())
				{
					Vector2[] corners = new Vector2[plot.corners.Length];
					for (int k = 0; k < corners.Length; k++)
					{
						corners[k] = CellPlan.ToLocal(plan.seed, plot.corners[k]);
					}
					plan.plots.Add(new CellPlot { ring = plot.ring, corners = corners });
				}
				foreach (Bench bench in cellBenches[c] ?? new List<Bench>())
				{
					Vector2[] corners = new Vector2[bench.corners.Length];
					for (int k = 0; k < corners.Length; k++)
					{
						corners[k] = CellPlan.ToLocal(plan.seed, bench.corners[k]);
					}
					plan.benches.Add(new CellBench { level = bench.level, corners = corners });
				}
			}

			// The special places, at their cells
			foreach (SpecialPlace place in special.Places)
			{
				plans[place.cell].specials.Add(new CellSpecial { kind = place.kind, at = CellPlan.ToLocal(plans[place.cell].seed, cells.Seeds[place.cell]) });
			}
			return plans;
		}

		private static HashSet<int> Reached(WorldCells cells, Vector3 a, Vector3 b, float reach) => WorldGroundEdits.Reached(cells, a, b, reach);

		/// Cut and write; returns a line for the log
		public static string CutAndSave(string bodyName)
		{
			System.Diagnostics.Stopwatch timer = System.Diagnostics.Stopwatch.StartNew();
			List<CellPlan> plans = Cut(bodyName);
			if (plans == null)
			{
				return "Make every layer up to the claims and the paths and plots inside the settlements first";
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
