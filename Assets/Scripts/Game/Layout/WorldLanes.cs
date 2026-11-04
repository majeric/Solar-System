using System.Collections.Generic;
using System.IO;
using HumbleAbode;
using UnityEngine;

namespace Layout
{
	/// What runs along a cell edge
	public enum EdgeKind : byte
	{
		None,
		Lane,
		Hedge,
		Wall,
		Fence,
	}

	/// What a lane meets
	public enum LaneCrossing : byte
	{
		/// Across the rails on the level
		LevelCrossing,

		/// Over the railway, where the track is in a cutting
		OverBridge,

		/// Under the railway, where the track is on an embankment or a viaduct
		UnderBridge,

		/// Through a narrow river
		Ford,

		/// Over a wider river
		LaneBridge,

		/// Nothing: it wouldn't meet cleanly, so the way stops short each side (Majeric, 2026-10-30: "Sometimes if you can't
		/// make an intersection fit. Just end one of the paths")
		Refused,
	}

	/// The lanes layer's settings, tunable in the World Layout window
	[System.Serializable]
	public struct LaneSettings
	{
		[Tooltip("A lane's width (m)")]
		[Range(2, 8)] public float LaneWidth;

		[Tooltip("A hedge's width (m)")]
		[Range(0.5f, 4)] public float HedgeWidth;

		[Tooltip("A dry-stone wall's width (m)")]
		[Range(0.3f, 2)] public float WallWidth;

		[Tooltip("A fence's width (m)")]
		[Range(0.1f, 1)] public float FenceWidth;

		[Tooltip("How much climbing costs a lane, per metre up or down against a metre along: higher keeps lanes to the gentle edges")]
		[Range(0, 20)] public float ClimbCost;

		[Tooltip("What crossing a river costs a lane (in metres of lane)")]
		[Range(0, 2000)] public float RiverCost;

		[Tooltip("What crossing a railway costs a lane (in metres of lane)")]
		[Range(0, 2000)] public float RailwayCost;

		[Tooltip("Boundaries are walls on ground steeper than this (degrees)")]
		[Range(5, 40)] public float WallSlope;

		[Tooltip("Boundaries are walls on ground higher than this (m above the sea)")]
		[Range(0, 800)] public float WallHeight;

		[Tooltip("A river narrower than this (m) is forded; wider ones are bridged")]
		[Range(1, 20)] public float FordWidth;

		[Tooltip("The track this far below (or above) the ground (m) takes the lane over (or under) it rather than across")]
		[Range(1, 10)] public float BridgeFrom;

		[Tooltip("How far off square a bridge or a level crossing may meet what it crosses (degrees); past it the way stops short")]
		[Range(5, 45)] public float SquareWithin;

		[Tooltip("The ground a lane's crossing claims round it (m of radius)")]
		[Range(3, 40)] public float CrossingRadius;

		/// The least sine a crossing may meet at (SquareWithin; the default where saved settings lack it)
		public float SquareSine => Mathf.Cos((SquareWithin > 0 ? SquareWithin : 20) * Mathf.Deg2Rad);

		public static LaneSettings Default => new LaneSettings
		{
			LaneWidth = 4, HedgeWidth = 1.5f, WallWidth = 1, FenceWidth = 0.3f, ClimbCost = 3, RiverCost = 400, RailwayCost = 300, WallSlope = 18, WallHeight = 250,
			FordWidth = 5, BridgeFrom = 3, CrossingRadius = 10, SquareWithin = 20,
		};
	}

	/// One cell edge: its two corners, the two cells it parts, and what runs along it
	[System.Serializable]
	public struct CellEdge
	{
		public int from;
		public int to;
		public int left;
		public int right;
		public EdgeKind kind;
	}

	/// Where a lane meets a river or a railway
	[System.Serializable]
	public struct LaneNode
	{
		public LaneCrossing kind;
		public Vector3 centre;
		public int edge;
	}

	/// Lanes, hedges and walls: the edge routes (docs/world-plan.md), what makes the country read as looked after from
	/// a distance. The cell edges form a network; on it, lanes join every settlement on each landmass (cheapest edges
	/// first: climbing, rivers and railways dear), then give every farmed cell a lane along one of its edges, its gate.
	/// The other edges between farmed cells are boundaries: dry-stone walls on steep, high or dry ground, hedges on the
	/// wetter lowland, fences in the tropics. Among the woods and wild the edges are left open. Where a lane meets a
	/// railway it crosses on the level, or over or under a bridge where the track is in a cutting or up on a bank; where
	/// it meets a river it fords a narrow one and bridges a wider
	public class WorldLanes
	{
		private const int Magic = 0x4E575049; // "IWPN"
		private const int Version = 2;

		public readonly LaneSettings Settings;
		public readonly CellEdge[] Edges;
		public readonly LaneNode[] Nodes;

		/// The corners merged into one junction with their neighbours (Junctions.Merge), by corner, and where that junction
		/// is: every way at such a corner, lane or town way, runs from there instead (Majeric, 2026-10-29: "merge close
		/// junctions"). Corners not listed are their own nodes
		public readonly Dictionary<int, Vector3> Merged;

		public WorldLanes(LaneSettings settings, CellEdge[] edges, LaneNode[] nodes, Dictionary<int, Vector3> merged = null)
		{
			Settings = settings;
			Edges = edges;
			Nodes = nodes;
			Merged = merged ?? new Dictionary<int, Vector3>();
		}

		/// Where the ways at a corner meet: the corner, or the junction it was merged into
		public Vector3 NodeAt(WorldCells cells, int corner) => Merged.TryGetValue(corner, out Vector3 at) ? at : cells.Corners[corner];

		/// Whether an edge's two corners were merged into one junction, or a town's way has taken it over: no lane runs
		/// along it any more
		public bool Collapsed(CellEdge edge) => UnderWay(edge.from, edge.to) || Merged.TryGetValue(edge.from, out Vector3 a) && Merged.TryGetValue(edge.to, out Vector3 b) && a == b;

		/// Whether a town's way has taken over the lane between two corners (GiveWayToTown)
		public bool UnderWay(int from, int to) => underWays.Contains((from, to));

		/// The cell plans lay no lane along one of a town's ways: it is the same line, laid at the same height, and the two
		/// showed through each other in patches (Majeric, 2026-10-31: "this z-fighting path problem"). The town's way stays,
		/// with its paving and verges, and the lane's network carries on along it
		public void GiveWayToTown(CellEdge edge)
		{
			underWays.Add((edge.from, edge.to));
			underWays.Add((edge.to, edge.from));
		}

		private readonly HashSet<(int, int)> underWays = new HashSet<(int, int)>();

		/// The ways along the cell edges, for merging close junctions: every lane, and every edge of a settled cell (a
		/// street inside its settlement, an edge path on its outline), each with its half width (the widest on an edge)
		private static Dictionary<int, Vector3> MergeJunctions(WorldCells cells, WorldSettlements settlements, List<CellEdge> edges, bool[] lane, LaneSettings settings,
			StreetSettings streets, out int merged, out int refused)
		{
			List<(int a, int b, float half)> ways = new List<(int, int, float)>();
			List<(int a, int b)> links = new List<(int, int)>();
			for (int e = 0; e < edges.Count; e++)
			{
				CellEdge edge = edges[e];
				int left = settlements.SettlementOf[edge.left], right = settlements.SettlementOf[edge.right];
				float half = lane[e] ? settings.LaneWidth / 2 : 0;
				if (left >= 0 || right >= 0)
				{
					half = Mathf.Max(half, (left == right ? streets.StreetWidth : streets.EdgePathWidth) / 2);
				}
				if (half > 0)
				{
					ways.Add((edge.from, edge.to, half));
				}
				else
				{
					links.Add((edge.from, edge.to));
				}
			}
			return Junctions.Merge(cells.Surface, cells.Corners, ways, out merged, out refused, links);
		}

		/// How many junctions were merged and refused when these lanes were laid (for the log)
		public int MergedCount, RefusedCount;

		public float WidthOf(EdgeKind kind) => kind switch
		{
			EdgeKind.Lane => Settings.LaneWidth,
			EdgeKind.Hedge => Settings.HedgeWidth,
			EdgeKind.Wall => Settings.WallWidth,
			EdgeKind.Fence => Settings.FenceWidth,
			_ => 0,
		};

		/// Farmed ground, which wants a gate and is bounded
		public static bool Farmed(LandUse use) => use == LandUse.Gardens || use == LandUse.Fields || use == LandUse.Orchards || use == LandUse.Terraces ||
		                                          use == LandUse.Pasture || use == LandUse.RoughPasture || use == LandUse.EnergyGardens || use == LandUse.Meadow;

		/// Ground a lane may run beside: land, not a lake or the ice
		private static bool Passable(LandUse use) => use != LandUse.Sea && use != LandUse.Lake && use != LandUse.Ice;

		/// The lakes' shore discs (WorldLakes.ShoreDiscs) by place, for asking whether a way reaches them
		private class ShoreIndex
		{
			private const float Size = 32;
			private readonly Dictionary<Vector3Int, List<(Vector3 centre, float radius)>> discs = new Dictionary<Vector3Int, List<(Vector3, float)>>();
			private readonly List<(Vector3 centre, float radius)> big = new List<(Vector3, float)>();

			private float biggest;

			public ShoreIndex(List<SpotClaim> all)
			{
				foreach (SpotClaim spot in all)
				{
					// (a big spot, the elevator's site, is held apart and always asked)
					if (spot.radius > Size)
					{
						big.Add((spot.centre, spot.radius));
						biggest = Mathf.Max(biggest, spot.radius);
						continue;
					}
					Vector3Int key = Vector3Int.FloorToInt(spot.centre / Size);
					if (!discs.TryGetValue(key, out List<(Vector3, float)> list))
					{
						discs[key] = list = new List<(Vector3, float)>();
					}
					list.Add((spot.centre, spot.radius));
				}
			}

			/// Whether a way this far either side of the line from a to b reaches a disc
			public bool Reaches(Vector3 a, Vector3 b, float half)
			{
				Vector3 ab = b - a;
				foreach ((Vector3 centre, float radius) in big)
				{
					float t = ab.sqrMagnitude > 0 ? Mathf.Clamp01(Vector3.Dot(centre - a, ab) / ab.sqrMagnitude) : 0;
					if ((a + ab * t - centre).magnitude < radius + half)
					{
						return true;
					}
				}
				int steps = Mathf.Max(1, Mathf.CeilToInt(ab.magnitude / Size));
				for (int i = 0; i <= steps; i++)
				{
					Vector3Int key = Vector3Int.FloorToInt((a + ab * (i / (float)steps)) / Size);
					for (int x = -1; x <= 1; x++)
					{
						for (int y = -1; y <= 1; y++)
						{
							for (int z = -1; z <= 1; z++)
							{
								if (!discs.TryGetValue(key + new Vector3Int(x, y, z), out List<(Vector3 centre, float radius)> list))
								{
									continue;
								}
								foreach ((Vector3 centre, float radius) in list)
								{
									float t = ab.sqrMagnitude > 0 ? Mathf.Clamp01(Vector3.Dot(centre - a, ab) / ab.sqrMagnitude) : 0;
									if ((a + ab * t - centre).magnitude < radius + half)
									{
										return true;
									}
								}
							}
						}
					}
				}
				return false;
			}
		}

		/// Where each corridor crosses each cell edge: the edge, the point, and for railways the track's height over the
		/// ground there (NaN for rivers), with the river's width and the sine of the angle between them (1 square on)
		private struct EdgeCrossing
		{
			public int edge;
			public Vector3 at;
			public bool railway;
			public float offset;
			public float width;
			public float sine;
		}

		/// A crossing's price grows as its angle flattens (over the sine squared, from this sine down held there), as a
		/// road is laid to cross a river or a line square on: a shallow crossing is a long skewed bridge, or a level
		/// crossing the lane runs along
		private const float ShallowestSine = 0.2f;

		public static WorldLanes Lay(WorldCells cells, WorldShore shore, WorldClimate climate, WorldSettlements settlements, WorldLandUse landUse,
			WorldCorridors corridors, LaneSettings settings, StreetSettings? streets = null, List<SpotClaim> reserved = null, ClaimRules rules = null, WorldClaims spine = null)
		{
			List<CellEdge> edges = AllEdges(cells);
			ClaimRules table = rules ?? ClaimRules.Default;
			ShoreIndex kept = reserved != null ? new ShoreIndex(reserved.FindAll(spot => table.Excludes(spot.kind, false, Occupant.Way))) : null;
			List<int>[] spineNear = null;
			spine?.Candidates(cells, out spineNear, out List<int>[] _);
			List<int>[] edgesOfCell = new List<int>[cells.Count];
			for (int e = 0; e < edges.Count; e++)
			{
				(edgesOfCell[edges[e].left] ??= new List<int>()).Add(e);
				(edgesOfCell[edges[e].right] ??= new List<int>()).Add(e);
			}
			List<EdgeCrossing> crossings = Crossings(cells, edges, corridors);
			float[] riverWidth = new float[edges.Count];
			bool[] railway = new bool[edges.Count];
			float[] riverSine = new float[edges.Count];
			float[] railSine = new float[edges.Count];
			for (int e = 0; e < edges.Count; e++)
			{
				riverSine[e] = railSine[e] = 1;
			}
			bool[] skewed = new bool[edges.Count];
			int[] riversCrossed = new int[edges.Count];
			foreach (EdgeCrossing crossing in crossings)
			{
				bool level = crossing.railway && Mathf.Abs(crossing.offset) < settings.BridgeFrom;
				riversCrossed[crossing.edge] += crossing.railway ? 0 : 1;
				skewed[crossing.edge] |= (!crossing.railway || level) && crossing.sine < settings.SquareSine || riversCrossed[crossing.edge] > 1;
				float sine = Mathf.Max(crossing.sine, ShallowestSine);
				if (crossing.railway)
				{
					railway[crossing.edge] = true;
					railSine[crossing.edge] = Mathf.Min(railSine[crossing.edge], sine);
				}
				else
				{
					riverWidth[crossing.edge] = Mathf.Max(riverWidth[crossing.edge], crossing.width);
					riverSine[crossing.edge] = Mathf.Min(riverSine[crossing.edge], sine);
				}
			}

			// The corner graph: each passable edge a link, priced by its length, its climb and what it crosses, and at what angle
			Dictionary<int, List<(int to, int edge)>> links = new Dictionary<int, List<(int, int)>>();
			float[] cost = new float[edges.Count];
			for (int e = 0; e < edges.Count; e++)
			{
				CellEdge edge = edges[e];
				// (a lake's water spills past the cells marked as lake: its claim keeps ways off the real shore)
				// (nor is a lane laid where it would meet a river or the rails on the skew, or a river twice: Majeric, 2026-10-30:
				// "bridges over rivers should be orthogonal to the river within a certain angle tolerance")
				if (!Passable(landUse.Uses[edge.left]) || !Passable(landUse.Uses[edge.right]) ||
				    kept != null && kept.Reaches(cells.Corners[edge.from], cells.Corners[edge.to], settings.LaneWidth / 2) ||
				    skewed[e] || spine != null && OnSpine(spine, cells, edge, settings, table, spineNear))
				{
					cost[e] = float.PositiveInfinity;
					continue;
				}
				float length = Vector3.Distance(cells.Corners[edge.from], cells.Corners[edge.to]);
				float climb = Mathf.Abs(cells.Mean[edge.left] - cells.Mean[edge.right]);
				cost[e] = length + settings.ClimbCost * climb + (riverWidth[e] > 0 ? settings.RiverCost / (riverSine[e] * riverSine[e]) : 0) +
				          (railway[e] ? settings.RailwayCost / (railSine[e] * railSine[e]) : 0);
				(links.TryGetValue(edge.from, out List<(int, int)> a) ? a : links[edge.from] = new List<(int, int)>()).Add((edge.to, e));
				(links.TryGetValue(edge.to, out List<(int, int)> b) ? b : links[edge.to] = new List<(int, int)>()).Add((edge.from, e));
			}

			bool[] lane = new bool[edges.Count];
			HashSet<int> network = new HashSet<int>();
			void Pave(List<int> path)
			{
				foreach (int e in path)
				{
					lane[e] = true;
					network.Add(edges[e].from);
					network.Add(edges[e].to);
				}
			}

			// Each settlement's corners
			List<int>[] cornersOf = new List<int>[settlements.Places.Length];
			for (int s = 0; s < settlements.Places.Length; s++)
			{
				HashSet<int> set = new HashSet<int>();
				foreach (int c in settlements.Places[s].cells)
				{
					for (int k = 0; k < cells.CornerCount(c); k++)
					{
						set.Add(cells.CellCorners[cells.Start[c] + k]);
					}
				}
				cornersOf[s] = new List<int>(set);
			}

			// Join the settlements: from one settlement, keep adding the nearest one not yet joined by its cheapest path
			// from the network (Prim's over shortest paths); a landmass done, start again on the next
			List<int> waiting = new List<int>();
			for (int s = 0; s < settlements.Places.Length; s++)
			{
				if (settlements.Places[s].kind != SettlementKind.ResearchStation)
				{
					waiting.Add(s);
				}
			}
			while (waiting.Count > 0)
			{
				int first = waiting[0];
				waiting.RemoveAt(0);
				network.UnionWith(cornersOf[first]);
				while (waiting.Count > 0)
				{
					Dictionary<int, int> settlementAt = new Dictionary<int, int>();
					foreach (int s in waiting)
					{
						foreach (int c in cornersOf[s])
						{
							settlementAt[c] = s;
						}
					}
					List<int> path = Nearest(network, settlementAt.Keys, links, cost, edges, out int reached);
					if (path == null)
					{
						break;
					}
					Pave(path);
					int joined = settlementAt[reached];
					waiting.Remove(joined);
					network.UnionWith(cornersOf[joined]);
				}
			}

			// Every farmed cell a gate: if none of its edges is a lane, the cheapest way from one of its corners to the
			// network, and the cheapest of its own edges at that corner as the gate
			for (int c = 0; c < cells.Count; c++)
			{
				if (!Farmed(landUse.Uses[c]) || edgesOfCell[c] == null || edgesOfCell[c].Exists(e => lane[e]))
				{
					continue;
				}
				List<int> mine = new List<int>();
				for (int k = 0; k < cells.CornerCount(c); k++)
				{
					mine.Add(cells.CellCorners[cells.Start[c] + k]);
				}
				int at = -1;
				foreach (int corner in mine)
				{
					if (network.Contains(corner))
					{
						at = corner;
						break;
					}
				}
				if (at < 0)
				{
					// Searched outward from this cell's few corners until the network is met (not from the whole network)
					List<int> path = Nearest(mine, network, links, cost, edges, out int _);
					if (path != null && path.Count > 0)
					{
						Pave(path);
						at = mine.Contains(edges[path[0]].from) ? edges[path[0]].from : edges[path[0]].to;
					}
				}
				// The gate: this cell's cheapest passable edge at that corner (or anywhere, if the cell stands alone)
				int gate = -1;
				foreach (int e in edgesOfCell[c])
				{
					bool atCorner = at < 0 || edges[e].from == at || edges[e].to == at;
					if (atCorner && !float.IsPositiveInfinity(cost[e]) && (gate < 0 || cost[e] < cost[gate]))
					{
						gate = e;
					}
				}
				if (gate >= 0)
				{
					Pave(new List<int> { gate });
				}
			}

			// What runs along each edge: lanes; boundaries between farmed cells; nothing elsewhere
			for (int e = 0; e < edges.Count; e++)
			{
				CellEdge edge = edges[e];
				if (lane[e])
				{
					edge.kind = EdgeKind.Lane;
				}
				else if (Farmed(landUse.Uses[edge.left]) && Farmed(landUse.Uses[edge.right]))
				{
					edge.kind = Boundary(cells, climate, shore, edge, settings);
				}
				edges[e] = edge;
			}

			// Where lanes meet the rivers and railways
			List<LaneNode> nodes = new List<LaneNode>();
			foreach (EdgeCrossing crossing in crossings)
			{
				if (!lane[crossing.edge])
				{
					continue;
				}
				LaneCrossing kind = crossing.railway
					? crossing.offset <= -settings.BridgeFrom ? LaneCrossing.OverBridge : crossing.offset >= settings.BridgeFrom ? LaneCrossing.UnderBridge : LaneCrossing.LevelCrossing
					: crossing.width < settings.FordWidth ? LaneCrossing.Ford : LaneCrossing.LaneBridge;
				nodes.Add(new LaneNode { kind = kind, centre = crossing.at, edge = crossing.edge });
			}

			// Junctions too close together for their patches merged into one, lanes' and town ways' alike
			Dictionary<int, Vector3> merged = MergeJunctions(cells, settlements, edges, lane, settings, streets ?? StreetSettings.Default, out int merges, out int refused);
			return new WorldLanes(settings, edges.ToArray(), nodes.ToArray(), merged) { MergedCount = merges, RefusedCount = refused };
		}

		/// Whether a lane along an edge would reach the ground a ring keeps for its spine; a lane there goes round
		private static bool OnSpine(WorldClaims spine, WorldCells cells, CellEdge edge, LaneSettings settings, ClaimRules rules, List<int>[] near)
		{
			Vector3 from = cells.Corners[edge.from];
			Vector3 to = cells.Corners[edge.to];
			List<(Vector3 from, Vector3 to)> pieces = spine.WayPieces(from, to, settings.LaneWidth / 2 + ClaimRules.TownVerge, rules, near[edge.left] ?? new List<int>());
			return pieces.Count != 1 || pieces[0].from != from || pieces[0].to != to;
		}

		/// Every cell edge once, with its two corners and the two cells it parts
		public static List<CellEdge> AllEdges(WorldCells cells)
		{
			List<CellEdge> edges = new List<CellEdge>();
			for (int c = 0; c < cells.Count; c++)
			{
				int corners = cells.CornerCount(c);
				for (int k = 0; k < corners; k++)
				{
					int other = cells.Neighbour(c, k);
					if (other < c)
					{
						continue;
					}
					edges.Add(new CellEdge { from = cells.CellCorners[cells.Start[c] + k], to = cells.CellCorners[cells.Start[c] + (k + 1) % corners], left = c, right = other });
				}
			}
			return edges;
		}

		/// The cheapest path of edges from any source corner to any target corner (Dijkstra, kept to the corners it
		/// reaches), the edges in order from the source, and the target reached; null when no target can be reached
		private static List<int> Nearest(ICollection<int> sources, ICollection<int> targets, Dictionary<int, List<(int to, int edge)>> links, float[] cost,
			List<CellEdge> edges, out int reached)
		{
			reached = -1;
			HashSet<int> goal = new HashSet<int>(targets);
			if (goal.Count == 0)
			{
				return null;
			}
			Dictionary<int, float> best = new Dictionary<int, float>();
			Dictionary<int, int> cameBy = new Dictionary<int, int>();
			SortedSet<(float cost, int corner)> open = new SortedSet<(float, int)>();
			foreach (int s in sources)
			{
				best[s] = 0;
				open.Add((0, s));
			}
			while (open.Count > 0)
			{
				(float here, int c) = open.Min;
				open.Remove(open.Min);
				if (goal.Contains(c))
				{
					reached = c;
					break;
				}
				if (!links.TryGetValue(c, out List<(int to, int edge)> next))
				{
					continue;
				}
				foreach ((int to, int edge) in next)
				{
					float through = here + cost[edge];
					if (!best.TryGetValue(to, out float known) || through < known)
					{
						if (best.ContainsKey(to))
						{
							open.Remove((known, to));
						}
						best[to] = through;
						cameBy[to] = edge;
						open.Add((through, to));
					}
				}
			}
			if (reached < 0)
			{
				return null;
			}
			List<int> path = new List<int>();
			for (int c = reached; cameBy.TryGetValue(c, out int e); c = edges[e].from == c ? edges[e].to : edges[e].from)
			{
				path.Add(e);
			}
			path.Reverse();
			return path;
		}

		/// One cell's own border's kind, by the same rule as a boundary's: a wall on steep, high or dry ground, a fence in
		/// the tropics, a hedge otherwise
		public static EdgeKind BorderFor(WorldCells cells, WorldClimate climate, WorldShore shore, int cell, LaneSettings settings)
		{
			float above = cells.Mean[cell] - shore.Settings.SeaLevel;
			if (WorldLandUse.Slope(cells, cell) >= settings.WallSlope || above >= settings.WallHeight || climate.Wetness[cell] < 0.35f)
			{
				return EdgeKind.Wall;
			}
			return climate.Bands[cell] == ClimateBand.Tropical ? EdgeKind.Fence : EdgeKind.Hedge;
		}

		/// A boundary's kind: a wall on steep, high or dry ground, a fence in the tropics, a hedge otherwise
		private static EdgeKind Boundary(WorldCells cells, WorldClimate climate, WorldShore shore, CellEdge edge, LaneSettings settings)
		{
			float slope = Mathf.Max(WorldLandUse.Slope(cells, edge.left), WorldLandUse.Slope(cells, edge.right));
			float above = Mathf.Max(cells.Mean[edge.left], cells.Mean[edge.right]) - shore.Settings.SeaLevel;
			float wetness = (climate.Wetness[edge.left] + climate.Wetness[edge.right]) / 2;
			if (slope >= settings.WallSlope || above >= settings.WallHeight || wetness < 0.35f)
			{
				return EdgeKind.Wall;
			}
			return climate.Bands[edge.left] == ClimateBand.Tropical ? EdgeKind.Fence : EdgeKind.Hedge;
		}

		/// Where each corridor crosses a cell edge: following each curve, every step from one cell into its neighbour
		private static List<EdgeCrossing> Crossings(WorldCells cells, List<CellEdge> edges, WorldCorridors corridors)
		{
			List<EdgeCrossing> crossings = new List<EdgeCrossing>();
			if (corridors == null)
			{
				return crossings;
			}
			Dictionary<(int, int), int> edgeOf = new Dictionary<(int, int), int>();
			for (int e = 0; e < edges.Count; e++)
			{
				edgeOf[(Mathf.Min(edges[e].left, edges[e].right), Mathf.Max(edges[e].left, edges[e].right))] = e;
			}
			foreach (Corridor corridor in corridors.Corridors)
			{
				bool rail = WorldCorridors.IsRailway(corridor.kind);
				int previous = cells.CellAt(corridor.points[0]);
				for (int i = 1; i < corridor.points.Length; i++)
				{
					int here = cells.CellAt(corridor.points[i]);
					if (here != previous && edgeOf.TryGetValue((Mathf.Min(here, previous), Mathf.Max(here, previous)), out int e))
					{
						float ground = (cells.Mean[here] + cells.Mean[previous]) / 2;
						Vector3 runs = (corridor.points[i] - corridor.points[i - 1]).normalized;
						Vector3 side = (cells.Corners[edges[e].to] - cells.Corners[edges[e].from]).normalized;
						crossings.Add(new EdgeCrossing
						{
							edge = e, at = (corridor.points[i - 1] + corridor.points[i]) / 2, railway = rail, offset = rail ? corridor.track[i] - ground : float.NaN,
							width = corridor.widths[i], sine = Vector3.Cross(runs, side).magnitude,
						});
					}
					previous = here;
				}
			}
			return crossings;
		}

		/// How many edges of each kind, in EdgeKind's order
		public int[] Counts()
		{
			int[] counts = new int[5];
			foreach (CellEdge edge in Edges)
			{
				counts[(int)edge.kind]++;
			}
			return counts;
		}

		/// How many crossings of each kind, in LaneCrossing's order
		public int[] CrossingCounts()
		{
			int[] counts = new int[5];
			foreach (LaneNode node in Nodes)
			{
				counts[(int)node.kind]++;
			}
			return counts;
		}

		public byte[] ToBytes()
		{
			using MemoryStream stream = new MemoryStream();
			using BinaryWriter writer = new BinaryWriter(stream);
			writer.Write(Magic);
			writer.Write(Version);
			writer.Write(JsonUtility.ToJson(Settings));
			writer.Write(Edges.Length);
			foreach (CellEdge edge in Edges)
			{
				writer.Write(edge.from);
				writer.Write(edge.to);
				writer.Write(edge.left);
				writer.Write(edge.right);
				writer.Write((byte)edge.kind);
			}
			writer.Write(Nodes.Length);
			foreach (LaneNode node in Nodes)
			{
				writer.Write((byte)node.kind);
				writer.Write(node.centre.x);
				writer.Write(node.centre.y);
				writer.Write(node.centre.z);
				writer.Write(node.edge);
			}
			writer.Write(Merged.Count);
			foreach (KeyValuePair<int, Vector3> entry in Merged)
			{
				writer.Write(entry.Key);
				writer.Write(entry.Value.x);
				writer.Write(entry.Value.y);
				writer.Write(entry.Value.z);
			}
			writer.Flush();
			return stream.ToArray();
		}

		public static WorldLanes FromBytes(byte[] bytes)
		{
			using MemoryStream stream = new MemoryStream(bytes);
			using BinaryReader reader = new BinaryReader(stream);
			if (reader.ReadInt32() != Magic)
			{
				throw new InvalidDataException("not a world lanes file");
			}
			int version = reader.ReadInt32();
			if (version != Version)
			{
				throw new InvalidDataException($"world lanes version {version}, expected {Version}: lay them again");
			}
			LaneSettings settings = JsonUtility.FromJson<LaneSettings>(reader.ReadString());
			CellEdge[] edges = new CellEdge[reader.ReadInt32()];
			for (int e = 0; e < edges.Length; e++)
			{
				edges[e] = new CellEdge { from = reader.ReadInt32(), to = reader.ReadInt32(), left = reader.ReadInt32(), right = reader.ReadInt32(), kind = (EdgeKind)reader.ReadByte() };
			}
			LaneNode[] nodes = new LaneNode[reader.ReadInt32()];
			for (int i = 0; i < nodes.Length; i++)
			{
				nodes[i] = new LaneNode
				{
					kind = (LaneCrossing)reader.ReadByte(), centre = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle()), edge = reader.ReadInt32(),
				};
			}
			Dictionary<int, Vector3> merged = new Dictionary<int, Vector3>();
			int count = reader.ReadInt32();
			for (int i = 0; i < count; i++)
			{
				merged[reader.ReadInt32()] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
			}
			return new WorldLanes(settings, edges, nodes, merged);
		}
	}
}
