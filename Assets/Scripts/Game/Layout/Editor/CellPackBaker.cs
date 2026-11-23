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

		/// Set, Cut only surveys the join tiles (all provinces at once) and hands them here, saving nothing
		public static System.Action<TilePicks> TileSurvey;

		public static List<CellPlan> Cut(string bodyName) => Cut(bodyName, null);

		/// The same with these paths and plots in place of the saved ones (null: the saved ones), for trying a change to the
		/// streets layer before baking it
		public static List<CellPlan> Cut(string bodyName, WorldStreets tried)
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
			WorldStreets streets = tried ?? WorldStreetsBaker.Load(bodyName);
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
				BakeProgress.Report(c, cells.Count, "cutting cells");
				// A ring's wall cell, its corners all the way round, holds nothing a plan could say (other cells have 10 at most)
				int corners = cells.CornerCount(c) > 32 ? 0 : cells.CornerCount(c);
				CellPlan plan = new CellPlan
				{
					cell = c, surface = cells.Surface, seed = cells.Seeds[c], corners = new Vector2[corners], neighbours = new int[corners], edges = new EdgeKind[corners], use = landUse.Uses[c],
					cover = cover.Covers[c], shore = shore.Kinds[c], band = climate.Bands[c], wetness = climate.Wetness[c], usable = claims.Usable[c],
					region = regions.Region[c], settlement = settlements.SettlementOf[c], ring = settlements.Ring[c],
					terraceStep = settlements.SettlementOf[c] >= 0 ? edits.Steps[settlements.SettlementOf[c]] : 0, station = claims.WholeCell[c] == ClaimKind.Station,
				};
				plan.nodes = new Vector2[corners];
				for (int k = 0; k < corners; k++)
				{
					plan.corners[k] = plan.ToLocal(cells.Corner(c, k));
					int corner = cells.CellCorners[cells.Start[c] + k];
					plan.nodes[k] = lanes.Merged.ContainsKey(corner) ? plan.ToLocal(lanes.NodeAt(cells, corner)) : plan.corners[k];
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
				BakeProgress.Report(c, cells.Count, "earthworks");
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
						kind = corridor.kind, margin = corridor.kind == ClaimKind.River ? claims.Settings.RiverBank : claims.Settings.RailwayMargin, firstPoint = first, points = new Vector2[n],
						widths = new float[n], track = corridor.track != null ? new float[n] : null, editHalf = edit.half, editSides = edit.sides, editHeight = edit.height, editCeiling = edit.ceiling, bore = edit.bore,
					};
					for (int i = 0; i < n; i++)
					{
						// The edit's own points: a river's stop at the waterline, short of its course (WorldGroundEdits.MeetSea)
						piece.points[i] = plan.ToLocal(edit.points[i]);
						piece.widths[i] = corridor.widths[first + i];
						if (piece.track != null)
						{
							piece.track[i] = corridor.track[first + i];
						}
					}
					TwoSides(piece, edit, plan);
					plan.pieces.Add(piece);
				}
			}
			// The turnouts, each in the cell it stands in
			foreach (Node node in corridors.Nodes)
			{
				if (node.kind == NodeKind.Turnout)
				{
					CellPlan plan = plans[cells.CellAt(node.centre)];
					Vector2 centre = plan.ToLocal(node.centre);
					plan.turnouts.Add(new CellTurnout
					{
						centre = centre, along = (plan.ToLocal(node.centre + node.along * 10) - centre).normalized, level = node.level, side = node.side, radius = node.legRadius,
					});
				}
			}

			// The railway portals: to every cell their ground reaches, and built by the cell each stands in
			foreach (PadEdit portal in edits.Pads)
			{
				if (!portal.portal)
				{
					continue;
				}
				int home = cells.CellAt(portal.centre);
				foreach (int cell in Reached(cells, portal.centre, portal.centre, portal.radius))
				{
					CellPlan plan = plans[cell];
					Vector2 centre = plan.ToLocal(portal.centre);
					plan.portals.Add(new CellPortal
					{
						centre = centre, forward = (plan.ToLocal(portal.centre + portal.forward * 10) - centre).normalized, bed = portal.height, sides = portal.sides,
						radius = portal.radius, own = cell == home,
					});
				}
			}
			// The spots: crossings, landmarks, ancient sites and lane crossings, given to every cell they reach
			foreach (SpotClaim spot in claims.Spots)
			{
				HashSet<int> reached = Reached(cells, spot.centre, spot.centre, spot.radius);
				reached.UnionWith(WorldClaims.CellsReaching(cells, spot));
				foreach (int cell in reached)
				{
					plans[cell].spots.Add(new CellSpot { kind = spot.kind, centre = plans[cell].ToLocal(spot.centre), radius = spot.radius });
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
					plans[c].outline.Add(plans[c].ToLocal(p));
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
			GiveLanesToTowns(cells, lanes, streets, plans);
			// (a lane coming into a town at one of its ways' nodes is solved with the town's ways there, one patch for all)
			LaneSettings laneSettings = LayoutSettingsAssets.For(bodyName).lanes;
			Dictionary<(int corner, int other), float> laneTrims = new Dictionary<(int, int), float>();
			// (and a lane with a town's way along part of it is cut there, its cut end solved with the town's ways at that node)
			List<LaneCover> covers = LaneCovers(cells, lanes, cellPaths);
			Dictionary<Vector3Int, List<(int corner, int other, Vector3 toward, int left, int right)>> laneArms = LaneArms(cells, lanes, plans);
			CoverArms(covers, laneArms, cells, lanes, plans, laneTrims);
			Dictionary<(Vector3Int, Vector3Int), float[]> wayEnds = TownJunctions(cellPaths, plans, laneArms, laneSettings.LaneWidth / 2, laneTrims);
			CoverGaps(covers, plans, laneTrims);
			List<Bench>[] cellBenches = streets.BenchesByCell(cells);
			for (int c = 0; c < cells.Count; c++)
			{
				BakeProgress.Report(c, cells.Count, "town paths");
				CellPlan plan = plans[c];
				foreach (StreetPath path in cellPaths[c] ?? new List<StreetPath>())
				{
					CellPath way = new CellPath { kind = path.kind, a = plan.ToLocal(path.a), b = plan.ToLocal(path.b), width = path.width };
					(Vector3Int a, Vector3Int b) = (NodeKey(path.a, plans), NodeKey(path.b, plans));
					if (wayEnds.TryGetValue((a, b), out float[] ends))
					{
						way.trimA = ends[0];
						way.trimB = ends[1];
						way.vergeA = new Vector2(ends[2], ends[3]);
						way.vergeB = new Vector2(ends[4], ends[5]);
					}
					else
					{
						way.trimA = way.trimB = -path.width / 2;
					}
					// A short way between two junctions keeps a little paving of its own (close junctions are merged, so only
					// where a merge was refused: WorldLanes)
					float most = (way.b - way.a).magnitude - 1;
					if (way.trimA + way.trimB > most && most > 0)
					{
						float scale = most / (way.trimA + way.trimB);
						way.trimA *= scale;
						way.trimB *= scale;
						way.vergeA *= scale;
						way.vergeB *= scale;
					}
					plan.paths.Add(way);
				}
				foreach (Plot plot in cellPlots[c] ?? new List<Plot>())
				{
					Vector2[] corners = new Vector2[plot.corners.Length];
					for (int k = 0; k < corners.Length; k++)
					{
						corners[k] = plan.ToLocal(plot.corners[k]);
					}
					plan.plots.Add(new CellPlot { ring = plot.ring, corners = corners });
				}
				foreach (Bench bench in cellBenches[c] ?? new List<Bench>())
				{
					Vector2[] corners = new Vector2[bench.corners.Length];
					for (int k = 0; k < corners.Length; k++)
					{
						corners[k] = plan.ToLocal(bench.corners[k]);
					}
					plan.benches.Add(new CellBench { level = bench.level, corners = corners });
				}
			}

			ClaimRules rules = LayoutSettingsAssets.For(bodyName).claimRules ?? ClaimRules.Default;
			WorldHeights worldHeights = WorldHeightsBaker.Load(bodyName);
			Crossings(plans, lanes, worldHeights, laneSettings.FordWidth, laneSettings.LaneWidth, laneSettings.SquareSine, laneSettings.BridgeFrom,
				MeetingGrounds.From(claims, corridors, false));
			// The tiles before the borders and features, so they keep off them
			TileSettings tileSettings = LayoutSettingsAssets.For(bodyName).tiles;
			TilePicks picks = null;
			if (TileSurvey != null)
			{
				TileSurvey(new TilePicker(plans, cells, lanes, worldHeights, rules, laneSettings, laneTrims).Survey());
				return plans;
			}
			if (tileSettings.Use)
			{
				picks = new TilePicker(plans, cells, lanes, worldHeights, rules, laneSettings, laneTrims).Pick(tileSettings.Province);
				Apply(picks, plans, cells);
				Debug.Log("Join tiles, " + picks.Report(tileSettings.Province));
			}
			Sides(plans, cells, lanes, climate, shore, claims, laneSettings, rules, laneTrims, picks);
			EnergyGardens.Furnish(plans, cells, landUse, rules);

			// The special places, at their cells
			foreach (SpecialPlace place in special.Places)
			{
				plans[place.cell].specials.Add(new CellSpecial { kind = place.kind, at = plans[place.cell].ToLocal(cells.Seeds[place.cell]) });
			}
			return plans;
		}

		/// Where lanes cross rivers and railways, found where each lane edge (by the lower-numbered of its cells, which
		/// builds it) meets a river or railway piece in that cell's plan: the crossing's middle, the lane's way, and how far
		/// along it the river's channel and banks or the railway's bed and earthworks reach (wider the shallower the angle,
		/// at most 3 times). A river crossing is a ford below the lanes' ford width and a bridge above; a railway crossing
		/// takes its kind from the lanes' own crossing nearby (level, over or under the line by the track's height)
		private const float RepeatedBridge = 80;

		private static void Crossings(List<CellPlan> plans, WorldLanes lanes, WorldHeights heights, float fordWidth, float laneWidth, float squareSine, float bridgeFrom,
			MeetingGrounds grounds)
		{
			List<LaneNode>[] railNodes = new List<LaneNode>[plans.Count];
			foreach (LaneNode node in lanes.Nodes)
			{
				if (node.kind == LaneCrossing.Ford || node.kind == LaneCrossing.LaneBridge)
				{
					continue;
				}
				CellEdge edge = lanes.Edges[node.edge];
				int owner = Mathf.Min(edge.left, edge.right);
				(railNodes[owner] ??= new List<LaneNode>()).Add(node);
			}
			// The river bridges so far by the nodes of their lanes: a lane running along a river doesn't cross it twice in a row
			Dictionary<Vector3Int, List<Vector3>> bridgedAt = new Dictionary<Vector3Int, List<Vector3>>();
			foreach (CellPlan plan in plans)
			{
				plan.squareSine = squareSine;
				int count = plan.corners.Length;
				for (int k = 0; k < count; k++)
				{
					Vector2 a = plan.NodeAt(k), b = plan.NodeAt((k + 1) % count);
					if (plan.edges[k] != EdgeKind.Lane || plan.cell > plan.neighbours[k] || a == b)
					{
						continue;
					}
					Vector2 along = (b - a).normalized;
					foreach (WayCrossings.Meeting meeting in WayCrossings.Along(plan, a, b))
					{
						LaneCrossing kind;
						if (meeting.river)
						{
							kind = meeting.width < fordWidth ? LaneCrossing.Ford : LaneCrossing.LaneBridge;
						}
						else
						{
							kind = LaneCrossing.LevelCrossing;
							float nearest = 40 * 40;
							foreach (LaneNode node in railNodes[plan.cell] ?? new List<LaneNode>())
							{
								float d = (plan.ToLocal(node.centre) - meeting.centre).sqrMagnitude;
								if (d < nearest)
								{
									nearest = d;
									kind = node.kind;
								}
							}
							// Over a tunnel there is nothing to cross; under a viaduct the lane passes between its piers
							if (meeting.structure && kind != LaneCrossing.LevelCrossing)
							{
								continue;
							}
						}
						bool level = kind == LaneCrossing.LevelCrossing;
						float span = level ? meeting.Panels(laneWidth) : meeting.span;
						// Not square enough: the lane stops short each side
						// (nor at a level crossing with the track too far off the ground to ramp to)
						if ((meeting.river || level) && meeting.trueSine < squareSine ||
						    level && !float.IsNaN(meeting.track) && Mathf.Abs(meeting.track - heights.HeightAt(plan.ToWorld(meeting.centre))) > bridgeFrom)
						{
							kind = LaneCrossing.Refused;
						}
						else if (meeting.river)
						{
							Vector3 at = plan.ToWorld(meeting.centre);
							foreach (Vector2 node in new[] { a, b })
							{
								Vector3Int key = NodeKey(plan.ToWorld(node), plans);
								if (!bridgedAt.TryGetValue(key, out List<Vector3> near))
								{
									bridgedAt[key] = near = new List<Vector3>();
								}
								if (near.Exists(p => (p - at).sqrMagnitude < RepeatedBridge * RepeatedBridge))
								{
									kind = LaneCrossing.Refused;
								}
								near.Add(at);
							}
						}
						// A crossing asks for its ground (MeetingGrounds; Majeric, 2026-11-11: "Every procedural gen system needs to use the
						// reservation system"): where a portal, a turnout, a railway's bridge or a confluence has it, or another lane's
						// crossing, the lane stops short each side, as one not square enough does
						if (kind != LaneCrossing.Refused && grounds != null)
						{
							Vector3 middle = plan.ToWorld(meeting.centre);
							if (!grounds.Reserve(MeetingGround.Crossing(middle, plan.ToWorld(meeting.centre + along * 10) - middle, span / 2, laneWidth)))
							{
								kind = LaneCrossing.Refused;
							}
						}
						plan.crossings.Add(new CellCrossing { kind = kind, edge = k, centre = meeting.centre, along = along, span = span });
					}
				}
			}
		}

		/// A piece's earthworks on each side, in its plan's frame, whichever way round that holds the line
		private static void TwoSides(CellPiece piece, LineEdit edit, CellPlan plan)
		{
			int n = piece.points.Length;
			piece.editOver = edit.right != null ? new float[n] : edit.sides;
			piece.editUnder = edit.right != null ? new float[n] : edit.sides;
			for (int i = 0; i < n && edit.right != null; i++)
			{
				Vector2 forward = piece.points[Mathf.Min(i + 1, n - 1)] - piece.points[Mathf.Max(i - 1, 0)];
				Vector2 right = plan.ToLocal(edit.points[i] + WorldGroundEdits.Across(edit.points, i) * 10) - piece.points[i];
				bool over = forward.x * right.y - forward.y * right.x > 0;
				piece.editOver[i] = over ? edit.right[i] : edit.left[i];
				piece.editUnder[i] = over ? edit.left[i] : edit.right[i];
			}
		}

		private static HashSet<int> Reached(WorldCells cells, Vector3 a, Vector3 b, float reach) => WorldGroundEdits.Reached(cells, a, b, reach);

		/// Writes what the picker chose into the plans: each tile to the cells its claim reaches, each lane's cuts to the
		/// cell that lays it, and the crossings it took over out of theirs
		private static void Apply(TilePicks picks, List<CellPlan> plans, WorldCells cells)
		{
			foreach (CellTile tile in picks.Tiles)
			{
				int home = cells.CellAt(tile.at);
				HashSet<int> reached = Reached(cells, tile.at, tile.at, tile.clear);
				reached.Add(home);
				foreach (int c in reached)
				{
					plans[c].tiles.Add(tile.CopyFor(c == home));
				}
			}
			foreach ((int cell, CellWayGap gap) in picks.Gaps)
			{
				plans[cell].wayGaps.Add(gap);
			}
			foreach ((int cell, CellCrossing crossing) in picks.Crossings)
			{
				plans[cell].crossings.Remove(crossing);
			}
		}

		/// Every cell's side of each edge and the features where lanes meet (LaneSides): along a lane a farmed cell lines
		/// its side with its own border, the whole way, at the corners or not at all, and one of its lane sides has a gap
		/// into it; between two fields with no lane the lower-numbered cell's border stands on the edge, now and then
		/// with a gap; where three or more lanes meet a signpost or a tree, and now and then a tree at a lane's bend, on
		/// the lowest-numbered land cell there
		private static void Sides(List<CellPlan> plans, WorldCells cells, WorldLanes lanes, WorldClimate climate, WorldShore shore, WorldClaims claims,
			LaneSettings settings, ClaimRules rules, Dictionary<(int corner, int other), float> townTrims, TilePicks picks)
		{
			claims.Candidates(cells, out List<int>[] lineCandidates, out List<int>[] spotCandidates);
			List<int> none = new List<int>();
			// How many lanes meet at each node (a corner, or a merged junction: WorldLanes.Merged, counted at its
			// lowest-numbered corner), and the lowest-numbered cell round it
			Dictionary<Vector3Int, int> lanesAtNode = new Dictionary<Vector3Int, int>();
			Dictionary<Vector3Int, int> firstCorner = new Dictionary<Vector3Int, int>();
			foreach (CellEdge edge in lanes.Edges)
			{
				if (edge.kind == EdgeKind.Lane && !lanes.Collapsed(edge))
				{
					foreach (int end in new[] { edge.from, edge.to })
					{
						Vector3Int key = NodeKey(lanes.NodeAt(cells, end), plans);
						lanesAtNode[key] = lanesAtNode.TryGetValue(key, out int a) ? a + 1 : 1;
						firstCorner[key] = firstCorner.TryGetValue(key, out int f) ? Mathf.Min(f, end) : end;
					}
				}
			}
			Dictionary<int, int> lanesAt = new Dictionary<int, int>();
			foreach (KeyValuePair<Vector3Int, int> entry in lanesAtNode)
			{
				lanesAt[firstCorner[entry.Key]] = entry.Value;
			}
			Dictionary<int, int> ownerAt = new Dictionary<int, int>();
			for (int c = 0; c < cells.Count; c++)
			{
				for (int k = 0; k < cells.CornerCount(c); k++)
				{
					int corner = cells.CellCorners[cells.Start[c] + k];
					if (shore.Kinds[c] == CellKind.Land && plans[c].settlement < 0 && (!ownerAt.TryGetValue(corner, out int owner) || c < owner))
					{
						ownerAt[corner] = c;
					}
				}
			}

			// Where lanes meet (Junctions, Majeric 2026-10-28: "work on path intersections"): each lane's end at each of its
			// corners, and the patch at a corner where two or more meet, owned by the lowest-numbered cell round it
			// (by node: corners merged into one junction share it, and a lane merged away is in none)
			Dictionary<Vector3Int, List<(int e, int corner)>> lanesOf = new Dictionary<Vector3Int, List<(int, int)>>();
			for (int e = 0; e < lanes.Edges.Length; e++)
			{
				if (lanes.Edges[e].kind != EdgeKind.Lane || lanes.Collapsed(lanes.Edges[e]))
				{
					continue;
				}
				foreach (int corner in new[] { lanes.Edges[e].from, lanes.Edges[e].to })
				{
					Vector3Int key = NodeKey(lanes.NodeAt(cells, corner), plans);
					// (a tile's node has no patch, and a lane's end given up isn't part of the one that's left)
					int far = corner == lanes.Edges[e].from ? lanes.Edges[e].to : lanes.Edges[e].from;
					if (picks != null && (picks.Tiled.Contains(key) || picks.Dropped.Contains((corner, far))))
					{
						continue;
					}
					if (!lanesOf.TryGetValue(key, out List<(int, int)> list))
					{
						lanesOf[key] = list = new List<(int, int)>();
					}
					list.Add((e, corner));
				}
			}
			float half = settings.LaneWidth / 2;
			float radius = plans.Count > 0 ? plans[0].surface.Level(plans[0].seed) : 1;
			Dictionary<(int, int), float> endAt = new Dictionary<(int, int), float>();
			List<Vector2> directions = new List<Vector2>();
			List<float> halves = new List<float>();
			List<Vector2> outline = new List<Vector2>();
			foreach (KeyValuePair<Vector3Int, List<(int e, int corner)>> entry in lanesOf)
			{
				// Where the lanes come into a town at one of its ways' nodes, the town's patch takes them (TownJunctions)
				bool town = false;
				foreach ((int e, int corner) in entry.Value)
				{
					CellEdge edge = lanes.Edges[e];
					int other = edge.from == corner ? edge.to : edge.from;
					if (townTrims.TryGetValue((corner, other), out float trim))
					{
						endAt[(corner, other)] = trim;
						town = true;
					}
				}
				if (town)
				{
					continue;
				}
				Vector3 node = cells.Surface.At(cells.Surface.Foot(lanes.NodeAt(cells, entry.Value[0].corner)), radius);
				directions.Clear();
				halves.Clear();
				int junctionOwner = int.MaxValue;
				foreach ((int e, int corner) in entry.Value)
				{
					CellEdge edge = lanes.Edges[e];
					int other = edge.from == corner ? edge.to : edge.from;
					directions.Add(cells.Surface.ToLocal(node, lanes.NodeAt(cells, other)).normalized);
					halves.Add(half);
					foreach (int round in new[] { edge.left, edge.right })
					{
						if (round >= 0)
						{
							junctionOwner = Mathf.Min(junctionOwner, round);
						}
					}
				}
				float[] trims = Junctions.Solve(directions, halves, outline);
				for (int i = 0; i < entry.Value.Count; i++)
				{
					(int e, int corner) = entry.Value[i];
					CellEdge edge = lanes.Edges[e];
					endAt[(corner, edge.from == corner ? edge.to : edge.from)] = trims[i];
				}
				// (any patch with room in it: two ways running nearly straight on need their sliver, so their ends meet)
				if (entry.Value.Count >= 2 && junctionOwner < plans.Count && Junctions.Area(outline) > 0.001f)
				{
					Vector3 seed = plans[junctionOwner].seed;
					Vector2[] patch = new Vector2[outline.Count + 1];
					patch[0] = cells.Surface.ToLocal(seed, node);
					for (int k = 0; k < outline.Count; k++)
					{
						patch[k + 1] = cells.Surface.ToLocal(seed, cells.Surface.ToWorld(node, outline[k]));
					}
					plans[junctionOwner].junctions.Add(new CellJunction { paved = false, points = patch });
				}
			}

			for (int c = 0; c < cells.Count; c++)
			{
				CellPlan plan = plans[c];
				int count = plan.corners.Length;
				plan.laneWidth = settings.LaneWidth;
				plan.laneEnds = new Vector2[count];
				for (int k = 0; k < count; k++)
				{
					int a = cells.CellCorners[cells.Start[c] + k];
					int b = cells.CellCorners[cells.Start[c] + (k + 1) % count];
					if (lanes.UnderWay(a, b))
					{
						plan.laneEnds[k] = new Vector2(float.NaN, float.NaN);
						continue;
					}
					float atA = endAt.TryGetValue((a, b), out float ta) ? ta : -half;
					float atB = endAt.TryGetValue((b, a), out float tb) ? tb : -half;
					// A short lane between two junctions keeps a little of its own path (close junctions are merged, so only
					// where a merge was refused: WorldLanes)
					float most = (plan.NodeAt((k + 1) % count) - plan.NodeAt(k)).magnitude - 1;
					if (atA + atB > most && atA + atB > 0 && most > 0)
					{
						float scale = most / (atA + atB);
						atA *= scale;
						atB *= scale;
					}
					plan.laneEnds[k] = new Vector2(atA, atB);
				}
				plan.sides = new EdgeSide[count];
				bool farmed = WorldLanes.Farmed(plan.use) && plan.settlement < 0;
				EdgeKind own = farmed ? WorldLanes.BorderFor(cells, climate, shore, c, settings) : EdgeKind.None;
				// The gate: the longest of its lane edges
				int gate = -1;
				for (int k = 0; k < count; k++)
				{
					if (plan.edges[k] == EdgeKind.Lane && (gate < 0 || Length(plan, k) > Length(plan, gate)))
					{
						gate = k;
					}
				}
				for (int k = 0; k < count; k++)
				{
					System.Random random = new System.Random(c * 7919 + k * 104729 + 17);
					EdgeSide side = new EdgeSide();
					if (plan.edges[k] == EdgeKind.Lane && own != EdgeKind.None)
					{
						side.kind = own;
						side.runs = LaneSides.Runs(Length(plan, k), random, k == gate);
					}
					else if (plan.edges[k] != EdgeKind.Lane && plan.edges[k] != EdgeKind.None && c < plan.neighbours[k])
					{
						side.kind = plan.edges[k];
						side.runs = LaneSides.Runs(Length(plan, k), random, random.NextDouble() < 0.25);
						if (side.runs.Count == 0)
						{
							side.runs.Add(new Vector2(0, 1));
						}
					}
					// Cut back wherever the ground is already taken (Majeric, 2026-10-26: the cells are "a thing you can query
					// to determine if you can place an object in that particular location")
					if (side.runs.Count > 0 && LaneSides.BorderLine(plan, k, out Vector2 start, out Vector2 end))
					{
						side.runs = Unclaimed(side.runs, plan, start, end, claims, rules, lineCandidates[c] ?? none, spotCandidates[c] ?? none);
					}
					else
					{
						side.runs.Clear();
					}
					if (side.runs.Count == 0)
					{
						side.kind = EdgeKind.None;
					}
					plan.sides[k] = side;

					// Where lanes meet at this corner, if this cell owns it
					int corner = cells.CellCorners[cells.Start[c] + k];
					if (!lanesAt.TryGetValue(corner, out int meeting) || meeting < 2 || !ownerAt.TryGetValue(corner, out int owner) || owner != c)
					{
						continue;
					}
					System.Random roll = new System.Random(corner * 31 + 5);
					double chance = roll.NextDouble();
					CellFeatureKind? kind = meeting >= 3 ? chance < 0.5 ? CellFeatureKind.Signpost : chance < 0.85 ? CellFeatureKind.Tree : null : chance < 0.25 ? CellFeatureKind.Tree : null;
					if (kind == null)
					{
						continue;
					}
					// Off the paths, in this cell's corner: on the line halving the corner, far enough out to stand clear of a
					// lane down either edge (a tree's trunk with room for its spread, a signpost at the verge). Placed from the
					// corner towards the seed it stood in the junction itself (Majeric's look, 2026-10-28)
					Vector2 at = plan.NodeAt(k);
					Vector2 toPrevious = (plan.corners[(k - 1 + count) % count] - at).normalized;
					Vector2 toNext = (plan.corners[(k + 1) % count] - at).normalized;
					Vector2 inward = (toPrevious + toNext).normalized;
					if (inward.sqrMagnitude < 0.5f)
					{
						inward = (-at).normalized;
					}
					float sine = Mathf.Max(0.3f, Mathf.Sin(Vector2.Angle(toPrevious, toNext) * Mathf.Deg2Rad / 2));
					float clear = half + (kind.Value == CellFeatureKind.Tree ? 4 : 1.5f);
					float reach = Mathf.Min(clear / sine, 0.4f * Mathf.Min(Length(plan, k), Length(plan, (k - 1 + count) % count)));
					// Only where nothing covering the spot keeps a tree or a signpost off (a river, a railway, a crossing)
					if (!rules.Allows(plan, at + inward * reach, kind.Value == CellFeatureKind.Tree ? Occupant.Tree : Occupant.Prop))
					{
						continue;
					}
					plan.features.Add(new CellFeature
					{
						kind = kind.Value, at = at + inward * reach, species = LaneSides.SpeciesFor(plan.band, plan.wetness, roll),
						facing = Mathf.Atan2(-inward.y, -inward.x),
					});
				}
			}
		}

		/// A border's runs with whatever crosses ground that keeps borders off taken out (ClaimRules: rivers, railways,
		/// crossings, landmarks, other lanes' paths and their crossings; not the borders' own claims along the edges):
		/// tried every half metre along its line, each cut a metre clear and nothing under three metres kept
		private static List<Vector2> Unclaimed(List<Vector2> runs, CellPlan plan, Vector2 start, Vector2 end, WorldClaims claims, ClaimRules rules, List<int> lines,
			List<int> spots)
		{
			const float Sample = 0.5f, Clear = 1, Shortest = 3;
			float length = (end - start).magnitude;
			List<Vector2> kept = new List<Vector2>();
			foreach (Vector2 run in runs)
			{
				float from = run.x * length;
				float to = run.y * length;
				float openFrom = float.NaN;
				for (float s = from; s <= to + 1e-3f; s += Sample)
				{
					float at = Mathf.Min(s, to);
					bool blocked = !claims.Allows(plan.ToWorld(Vector2.Lerp(start, end, at / length)), -1, Occupant.Border, rules, lines, spots) ||
					               !rules.TilesAllow(plan, Vector2.Lerp(start, end, at / length), Occupant.Border) ||
					               !GroundSay.Holds(plan, Vector2.Lerp(start, end, at / length), Occupant.Border);
					if (!blocked && float.IsNaN(openFrom))
					{
						openFrom = at;
					}
					bool last = s + Sample > to + 1e-3f;
					if (!float.IsNaN(openFrom) && (blocked || last))
					{
						float a = openFrom + (openFrom > from ? Clear : 0);
						float b = (blocked ? at - Clear : at);
						if (b - a >= Shortest)
						{
							kept.Add(new Vector2(a / length, b / length));
						}
						openFrom = float.NaN;
					}
				}
			}
			return kept;
		}

		/// A town way's end as a node, to the centimetre (the streets layer gives ways that meet the same end point)
		public static Vector3Int NodeKey(Vector3 point, List<CellPlan> plans)
		{
			Vector3 p = (plans.Count > 0 ? plans[0].surface.At(plans[0].surface.Foot(point), plans[0].surface.Level(plans[0].seed)) : point.normalized) * 100;
			return new Vector3Int(Mathf.RoundToInt(p.x), Mathf.RoundToInt(p.y), Mathf.RoundToInt(p.z));
		}

		/// The town's ways where they meet (Junctions): for every way (by its ends, either way round) where its paving and
		/// its verges start and end ({trim a, trim b, verge a left, verge a right, verge b left, verge b right}, left and
		/// right looking from a to b), and a paved patch at each node where two or more meet, in the plan of every cell
		/// that has a way there (the builder lays it once, by its place, as it does the ways)
		/// Every lane's ends, by the node they are at (as NodeKey), each with its corner, the corner at its other end (and
		/// where it is) and the two cells it parts
		/// Every lane between the same two nodes as one of a town's ways gives way to it (WorldLanes.GiveWayToTown)
		private static void GiveLanesToTowns(WorldCells cells, WorldLanes lanes, WorldStreets streets, List<CellPlan> plans)
		{
			HashSet<(Vector3Int, Vector3Int)> ways = new HashSet<(Vector3Int, Vector3Int)>();
			foreach (StreetPath path in streets.Paths)
			{
				Vector3Int a = NodeKey(path.a, plans);
				Vector3Int b = NodeKey(path.b, plans);
				ways.Add((a, b));
				ways.Add((b, a));
			}
			foreach (CellEdge edge in lanes.Edges)
			{
				if (edge.kind == EdgeKind.Lane && ways.Contains((NodeKey(lanes.NodeAt(cells, edge.from), plans), NodeKey(lanes.NodeAt(cells, edge.to), plans))))
				{
					lanes.GiveWayToTown(edge);
				}
			}
		}

		/// A stretch of a lane that a town's way lies along without running the lane's whole length (the way stops short where a
		/// railway or a river keeps it off): by the cell that lays the lane and its edge there, from where to where (m from the
		/// lane's first node, and on the planet), and whether it reaches either of the lane's own ends
		private class LaneCover
		{
			public int cell, k, from, to, left, right;
			public float start, end;
			public bool atStart, atEnd;
			public Vector3 startAt, endAt;
		}

		/// A way lies along a lane when both its ends are this close to the lane's line (m)
		private const float OnLane = 0.3f;

		/// A gap's end that takes in the lane's own end, as the join tiles' gaps have it (TilePicker)
		private const float PastEnd = 1e4f;

		/// Every stretch of a lane with a town's way along it (Majeric, 2026-11-21, snapshot HJY9: "This path is z-fighting":
		/// GiveLanesToTowns takes only a lane whose way runs between the same two nodes, and an edge path in pieces is not that)
		private static List<LaneCover> LaneCovers(WorldCells cells, WorldLanes lanes, List<StreetPath>[] cellPaths)
		{
			List<LaneCover> covers = new List<LaneCover>();
			List<(float start, float end, Vector3 startAt, Vector3 endAt)> runs = new List<(float, float, Vector3, Vector3)>();
			foreach (CellEdge edge in lanes.Edges)
			{
				if (edge.kind != EdgeKind.Lane || lanes.Collapsed(edge) || edge.left < 0 || edge.right < 0)
				{
					continue;
				}
				// (as the cell that lays it has it: the lower-numbered, from its edge's first corner)
				int cell = Mathf.Min(edge.left, edge.right);
				int count = cells.CornerCount(cell);
				int k = -1;
				bool turned = false;
				for (int i = 0; i < count; i++)
				{
					int a = cells.CellCorners[cells.Start[cell] + i], b = cells.CellCorners[cells.Start[cell] + (i + 1) % count];
					if (a == edge.from && b == edge.to || a == edge.to && b == edge.from)
					{
						k = i;
						turned = a == edge.to;
					}
				}
				if (k < 0)
				{
					continue;
				}
				int from = turned ? edge.to : edge.from, to = turned ? edge.from : edge.to;
				Vector3 node = lanes.NodeAt(cells, from);
				Vector2 line = cells.Surface.ToLocal(node, lanes.NodeAt(cells, to));
				float total = line.magnitude;
				if (total < 1)
				{
					continue;
				}
				Vector2 along = line / total;
				runs.Clear();
				foreach (int side in new[] { edge.left, edge.right })
				{
					foreach (StreetPath path in cellPaths[side] ?? new List<StreetPath>())
					{
						Vector2 a = cells.Surface.ToLocal(node, path.a), b = cells.Surface.ToLocal(node, path.b);
						float sa = Vector2.Dot(a, along), sb = Vector2.Dot(b, along);
						if (Mathf.Abs(along.x * a.y - along.y * a.x) > OnLane || Mathf.Abs(along.x * b.y - along.y * b.x) > OnLane || Mathf.Min(sa, sb) < -OnLane ||
						    Mathf.Max(sa, sb) > total + OnLane)
						{
							continue;
						}
						runs.Add(sa <= sb ? (sa, sb, path.a, path.b) : (sb, sa, path.b, path.a));
					}
				}
				// (a way is in both cells' lists, and pieces end to end are one stretch)
				runs.Sort((x, y) => x.start.CompareTo(y.start));
				for (int r = 0; r < runs.Count;)
				{
					(float start, float end, Vector3 startAt, Vector3 endAt) = runs[r++];
					for (; r < runs.Count && runs[r].start <= end + OnLane; r++)
					{
						if (runs[r].end > end)
						{
							end = runs[r].end;
							endAt = runs[r].endAt;
						}
					}
					covers.Add(new LaneCover
					{
						cell = cell, k = k, from = from, to = to, left = edge.left, right = edge.right, start = start, end = end, startAt = startAt, endAt = endAt,
						atStart = start < OnLane, atEnd = end > total - OnLane,
					});
				}
			}
			return covers;
		}

		/// The name a cover's cut end goes by among the lanes' arms and trims (below every corner's number), its start or its end
		private static int CoverEnd(int cover, bool start) => -2 - cover * 2 - (start ? 0 : 1);

		/// The lanes' arms round each cover: none at a corner the town's way reaches (the way is the arm there, and the corner
		/// is a town's node to the lane: trim 0), and one at each cut end, at the way's own node, heading back along the lane
		private static void CoverArms(List<LaneCover> covers, Dictionary<Vector3Int, List<(int corner, int other, Vector3 toward, int left, int right)>> arms, WorldCells cells,
			WorldLanes lanes, List<CellPlan> plans, Dictionary<(int corner, int other), float> laneTrims)
		{
			for (int i = 0; i < covers.Count; i++)
			{
				LaneCover cover = covers[i];
				foreach ((bool atCorner, int corner, int other, Vector3 at, bool start) in new[]
				         {
					         (cover.atStart, cover.from, cover.to, cover.startAt, true), (cover.atEnd, cover.to, cover.from, cover.endAt, false),
				         })
				{
					Vector3Int key = NodeKey(atCorner ? lanes.NodeAt(cells, corner) : at, plans);
					if (!arms.TryGetValue(key, out List<(int corner, int other, Vector3 toward, int left, int right)> list))
					{
						arms[key] = list = new List<(int, int, Vector3, int, int)>();
					}
					if (atCorner)
					{
						list.RemoveAll(arm => arm.corner == corner && arm.other == other);
						laneTrims[(corner, other)] = 0;
					}
					else
					{
						list.Add((CoverEnd(i, start), 0, lanes.NodeAt(cells, corner), cover.left, cover.right));
					}
				}
			}
		}

		/// Each cover as a gap in its lane (CellWayGap, as the join tiles cut one): from where the lane meets the town's patch at
		/// one cut end to where it leaves the patch at the other, or past the lane's own end where the way reaches it
		private static void CoverGaps(List<LaneCover> covers, List<CellPlan> plans, Dictionary<(int corner, int other), float> laneTrims)
		{
			for (int i = 0; i < covers.Count; i++)
			{
				LaneCover cover = covers[i];
				float start = -PastEnd, end = PastEnd;
				if (!cover.atStart)
				{
					start = cover.start - (laneTrims.TryGetValue((CoverEnd(i, true), 0), out float trimStart) ? trimStart : 0);
					laneTrims.Remove((CoverEnd(i, true), 0));
				}
				if (!cover.atEnd)
				{
					end = cover.end + (laneTrims.TryGetValue((CoverEnd(i, false), 0), out float trimEnd) ? trimEnd : 0);
					laneTrims.Remove((CoverEnd(i, false), 0));
				}
				plans[cover.cell].wayGaps.Add(new CellWayGap { edge = (byte)cover.k, start = start, end = end });
			}
			Debug.Log($"Lanes cut where a town's way lies along part of them: {covers.Count}");
		}

		private static Dictionary<Vector3Int, List<(int corner, int other, Vector3 toward, int left, int right)>> LaneArms(WorldCells cells, WorldLanes lanes, List<CellPlan> plans)
		{
			Dictionary<Vector3Int, List<(int, int, Vector3, int, int)>> arms = new Dictionary<Vector3Int, List<(int, int, Vector3, int, int)>>();
			foreach (CellEdge edge in lanes.Edges)
			{
				if (edge.kind != EdgeKind.Lane || lanes.Collapsed(edge))
				{
					continue;
				}
				foreach ((int corner, int other) in new[] { (edge.from, edge.to), (edge.to, edge.from) })
				{
					Vector3Int key = NodeKey(lanes.NodeAt(cells, corner), plans);
					if (!arms.TryGetValue(key, out List<(int, int, Vector3, int, int)> list))
					{
						arms[key] = list = new List<(int, int, Vector3, int, int)>();
					}
					list.Add((corner, other, lanes.NodeAt(cells, other), edge.left, edge.right));
				}
			}
			return arms;
		}

		private static Dictionary<(Vector3Int, Vector3Int), float[]> TownJunctions(List<StreetPath>[] cellPaths, List<CellPlan> plans,
			Dictionary<Vector3Int, List<(int corner, int other, Vector3 toward, int left, int right)>> laneArms, float laneHalf, Dictionary<(int corner, int other), float> laneTrims)
		{
			float radius = plans.Count > 0 ? plans[0].surface.Level(plans[0].seed) : 1;
			Dictionary<Vector3Int, List<(StreetPath path, bool atA)>> nodes = new Dictionary<Vector3Int, List<(StreetPath, bool)>>();
			Dictionary<Vector3Int, HashSet<int>> cellsAt = new Dictionary<Vector3Int, HashSet<int>>();
			HashSet<(Vector3Int, Vector3Int)> seen = new HashSet<(Vector3Int, Vector3Int)>();
			for (int c = 0; c < cellPaths.Length; c++)
			{
				foreach (StreetPath path in cellPaths[c] ?? new List<StreetPath>())
				{
					Vector3Int a = NodeKey(path.a, plans);
					Vector3Int b = NodeKey(path.b, plans);
					foreach (Vector3Int key in new[] { a, b })
					{
						if (!cellsAt.TryGetValue(key, out HashSet<int> around))
						{
							cellsAt[key] = around = new HashSet<int>();
						}
						around.Add(c);
					}
					if (!seen.Add((a, b)) || !seen.Add((b, a)))
					{
						continue;
					}
					foreach ((Vector3Int key, bool atA) in new[] { (a, true), (b, false) })
					{
						if (!nodes.TryGetValue(key, out List<(StreetPath, bool)> list))
						{
							nodes[key] = list = new List<(StreetPath, bool)>();
						}
						list.Add((path, atA));
					}
				}
			}

			Dictionary<(Vector3Int, Vector3Int), float[]> ends = new Dictionary<(Vector3Int, Vector3Int), float[]>();
			List<Vector2> directions = new List<Vector2>();
			List<float> halves = new List<float>();
			List<Vector2> outline = new List<Vector2>();
			foreach (KeyValuePair<Vector3Int, List<(StreetPath path, bool atA)>> node in nodes)
			{
				List<(StreetPath path, bool atA)> ways = node.Value;
				Vector3 at = plans[0].surface.At(plans[0].surface.Foot(ways[0].atA ? ways[0].path.a : ways[0].path.b), radius);
				directions.Clear();
				halves.Clear();
				foreach ((StreetPath path, bool atA) in ways)
				{
					directions.Add(plans[0].surface.ToLocal(at, atA ? path.b : path.a).normalized);
					halves.Add(path.width / 2);
				}
				// The lanes coming in at this node too, after the ways (Majeric, 2026-10-29: "Intersections must flawlessly
				// seam with their paths": solved apart, a lane ran on into the town's patch)
				laneArms.TryGetValue(node.Key, out List<(int corner, int other, Vector3 toward, int left, int right)> arms);
				foreach ((int _, int _, Vector3 toward, int _, int _) in arms ?? new List<(int, int, Vector3, int, int)>())
				{
					directions.Add(plans[0].surface.ToLocal(at, toward).normalized);
					halves.Add(laneHalf);
				}
				float[] lefts = new float[directions.Count];
				float[] rights = new float[directions.Count];
				List<(int left, int right, Vector2 meet)> corners = new List<(int, int, Vector2)>();
				float[] trims = Junctions.Solve(directions, halves, outline, lefts, rights, corners);
				for (int i = 0; arms != null && i < arms.Count; i++)
				{
					laneTrims[(arms[i].corner, arms[i].other)] = trims[ways.Count + i];
					foreach (int round in new[] { arms[i].left, arms[i].right })
					{
						if (round >= 0)
						{
							cellsAt[node.Key].Add(round);
						}
					}
				}
				for (int i = 0; i < ways.Count; i++)
				{
					(StreetPath path, bool atA) = ways[i];
					(Vector3Int, Vector3Int) key = (NodeKey(path.a, plans), NodeKey(path.b, plans));
					if (!ends.TryGetValue(key, out float[] end))
					{
						ends[key] = end = new float[6];
						ends[(key.Item2, key.Item1)] = null;
					}
					if (atA)
					{
						end[0] = trims[i];
						end[2] = lefts[i];
						end[3] = rights[i];
					}
					else
					{
						// Looking from b, its left is the way's right
						end[1] = trims[i];
						end[4] = rights[i];
						end[5] = lefts[i];
					}
				}
				if (directions.Count >= 2 && Junctions.Area(outline) > 0.001f)
				{
					// (the patch in its leading way's look, and the corners where two town ways' edges meet outside it filled with
					// their edge, a kerb or a planted verge, so an edge runs on round a corner unbroken; a lane's side is the ground)
					PathKind lead = Leading(ways.ConvertAll(w => w.path.kind));
					List<(PathKind kind, Vector2[] shape)> pieces = new List<(PathKind, Vector2[])> { (lead, null) };
					foreach ((int left, int right, Vector2 meet) in corners)
					{
						if (left < ways.Count && right < ways.Count)
						{
							pieces.Add((Leading(new List<PathKind> { ways[left].path.kind, ways[right].path.kind }), EdgeCorner(directions[left], directions[right], meet)));
						}
					}
					foreach (int c in cellsAt[node.Key])
					{
						CellPlan plan = plans[c];
						foreach ((PathKind kind, Vector2[] shape) in pieces)
						{
							Vector2[] round = shape ?? outline.ToArray();
							Vector2[] points = new Vector2[round.Length + (shape == null ? 1 : 0)];
							int first = 0;
							if (shape == null)
							{
								points[0] = plan.ToLocal(at);
								first = 1;
							}
							for (int k = 0; k < round.Length; k++)
							{
								points[k + first] = plan.ToLocal(plans[0].surface.ToWorld(at, round[k]));
							}
							plan.junctions.Add(new CellJunction { paved = true, points = points, kind = kind, edge = shape != null });
						}
					}
				}
			}
			// Either way round: b to a has its ends and verges swapped
			List<(Vector3Int, Vector3Int)> forward = new List<(Vector3Int, Vector3Int)>();
			foreach (KeyValuePair<(Vector3Int, Vector3Int), float[]> entry in ends)
			{
				if (entry.Value != null)
				{
					forward.Add(entry.Key);
				}
			}
			foreach ((Vector3Int a, Vector3Int b) in forward)
			{
				float[] e = ends[(a, b)];
				ends[(b, a)] = new[] { e[1], e[0], e[5], e[4], e[3], e[2] };
			}
			return ends;
		}

		/// The leading kind of town ways (PathStyle.Rank), whose look a patch takes
		private static PathKind Leading(List<PathKind> kinds)
		{
			PathKind lead = kinds[0];
			foreach (PathKind kind in kinds)
			{
				if (Heliopause.GeometryNodes.PathStyle.Rank(WorldStreets.SocketOf(kind)) > Heliopause.GeometryNodes.PathStyle.Rank(WorldStreets.SocketOf(lead)))
				{
					lead = kind;
				}
			}
			return lead;
		}

		/// The corner outside a patch where one way's left edge meets the next way's right edge: their two verges' strips leave a
		/// wedge between them there, from the meeting point out to where the verges' outer lines meet, which this fills (fanned
		/// from the meeting point, its first point)
		private static Vector2[] EdgeCorner(Vector2 left, Vector2 right, Vector2 meet)
		{
			float verge = LayoutEdges.VergeWidth;
			Vector2 outLeft = new Vector2(-left.y, left.x), outRight = new Vector2(right.y, -right.x);
			Vector2 a = meet + outLeft * verge, b = meet + outRight * verge;
			// a + left s = b + right t
			float det = left.x * -right.y + right.x * left.y;
			Vector2 q = (a + b) / 2;
			if (Mathf.Abs(det) > 1e-6f)
			{
				Vector2 rhs = b - a;
				float s = (rhs.x * -right.y + right.x * rhs.y) / det;
				q = a + left * s;
			}
			if ((q - meet).magnitude > CornerReach * verge)
			{
				q = meet + (q - meet).normalized * (CornerReach * verge);
			}
			return new[] { meet, a, q, b };
		}

		/// How far an edge's corner reaches from its meeting point, in verge widths: two ways nearly side by side meet far away
		private const float CornerReach = 4;

		private static float Length(CellPlan plan, int k) => (plan.corners[(k + 1) % plan.corners.Length] - plan.corners[k]).magnitude;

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
			// The rules the plans were cut with, for the game's placers to ask too
			(LayoutSettingsAssets.For(bodyName).claimRules ?? ClaimRules.Default).Save(bodyName);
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
