using System.Collections.Generic;
using System.Text;
using Heliopause.GeometryNodes;
using UnityEngine;

namespace Layout
{
	/// What the picker chose for a province (docs/world-plan.md, "Paths and where they meet"): the tiles, the stretches they take out of each
	/// lane, the nodes whose patch they replace and the lanes' ends they gave up, with the counts Majeric asked for
	public class TilePicks
	{
		public readonly List<CellTile> Tiles = new List<CellTile>();

		/// The lanes' cuts, by the plan and edge that lays each lane
		public readonly List<(int cell, CellWayGap gap)> Gaps = new List<(int, CellWayGap)>();

		/// The nodes (as CellPackBaker.NodeKey) that take a tile instead of a patch
		public readonly HashSet<Vector3Int> Tiled = new HashSet<Vector3Int>();

		/// The lanes' ends left out of what meets at a node: (the corner it was at, the corner at its other end)
		public readonly HashSet<(int corner, int other)> Dropped = new HashSet<(int, int)>();

		/// The crossings a tile or a dead end took over, gone from the plan
		public readonly List<(int cell, CellCrossing crossing)> Crossings = new List<(int, CellCrossing)>();

		public readonly SortedDictionary<int, SortedDictionary<string, int>> Counts = new SortedDictionary<int, SortedDictionary<string, int>>();

		public void Count(int region, string what, int by = 1)
		{
			if (!Counts.TryGetValue(region, out SortedDictionary<string, int> row))
			{
				Counts[region] = row = new SortedDictionary<string, int>();
			}
			row[what] = row.TryGetValue(what, out int had) ? had + by : by;
		}

		public int Of(int region, string what) => Counts.TryGetValue(region, out SortedDictionary<string, int> row) && row.TryGetValue(what, out int n) ? n : 0;

		public string Report(int region)
		{
			StringBuilder text = new StringBuilder($"province {region}:");
			if (Counts.TryGetValue(region, out SortedDictionary<string, int> row))
			{
				foreach (KeyValuePair<string, int> entry in row)
				{
					text.Append($" {entry.Key} {entry.Value};");
				}
			}
			return text.ToString();
		}
	}

	/// Reads what arrives at each meeting of lanes and each lane's crossing and chooses a tile, turned to line up, or a dead
	/// end where none fits (Majeric: "if you can't make an intersection fit. Just end one of the paths"). At bake time, on
	/// the cell plans, before the plans' borders are cut, so everything after keeps off what it chose. The tile stands at
	/// the node, or on the crossing square to what it crosses; each lane leaves its straight line a little way out and
	/// eases round to arrive square on its socket
	public class TilePicker
	{
		/// Off any socket by more than this (degrees), a T won't take the arms
		private const float WidestTurn = 35;

		/// An ease is as short as bends no tighter than it may, from ShortestEase up to LongestEase, in steps (m)
		private const float ShortestEase = 6, LongestEase = 60, EaseStep = 2;

		/// Set false to leave the towns' junctions as their paved patches, as before Majeric's "A" (for comparing what it changed)
		public static bool Towns = true;

		/// A town's way may ease over less: its blocks are short, and its ways mostly meet nearly square already (m)
		private const float ShortestTownEase = 2;

		/// How tight an ease may bend (m): the first where there's room, and with room for none the join stays a patch. A way
		/// must arrive square, but it mustn't look wiggly
		private static readonly float[] Bends = { 30, 22, 16 };

		/// A way keeps this much straight between what stands at its ends (m)
		private const float Between = 2;

		/// What today's patch takes of a way, near enough (m)
		private const float PatchReach = 8;

		/// All arms this long and a T takes the 40 m tile (m)
		private const float LongArm = 110;

		/// How much of a footprint's ground may stand off its level before the bank is too much (m)
		private const float MostBank = 3;

		/// How far short of what it couldn't cross a dead end stands (m), and how much further it may slide to find room
		private const float StopBack = 6, SlideBy = 5, MostSlide = 40;

		/// A level far past a way's ends, for a cut reaching one
		private const float Past = 1e4f;

		/// The province setting that means all of them (TileSettings.Province)
		public const int Everywhere = -2;

		/// A plot cut back off a town's tile keeps at least this much of itself and this many m², or goes
		private const float KeptShare = 0.35f, SmallestPlot = 40;

		/// How far past a way's ease and its verges its plots are cut back (m): the ease bulges a little off the line it is cut along
		private const float EaseMargin = 0.5f;

		private enum ItemKind
		{
			Tile,
			Refused,
			Today,
		}

		private class Item
		{
			public ItemKind kind;
			public CellCrossing crossing;
			public LaneCrossing laneKind;
			public int region;
			public float s, span, ease, cosine;
			public int tight;
			public TileDefinition tile;
			public Vector3 at, forward;
			public float level, depth;
			public bool tooWide, noRoom;

			/// Why a crossing with no room has none: its neighbours along the way, or what stands on its footprint
			public string crowded;
		}

		private class DeadEnd
		{
			public float s;
			public Vector3 at, forward;
			public float level;
			public bool facesA;
		}

		private class Node
		{
			public int corner, region;
			public Vector3 key3, at;
			public Vector3Int key;
			public bool town;

			/// Too close to what's next along a lane: stays today's patch, so the lane still joins
			public bool patch;
			public readonly List<(Way way, bool atA)> arms = new List<(Way, bool)>();

			// What was decided
			public TileDefinition tile;
			public Vector3 forward;
			public float level;
			public readonly Dictionary<Way, (int side, float ease)> arrivals = new Dictionary<Way, (int, float)>();
			public string why;

			/// Which of Bends its eases keep to
			public int tight;
		}

		private class Way
		{
			public int cell, k, cornerA, cornerB;
			public Vector3 a, b;
			public float total;
			public Node nodeA, nodeB;
			public readonly List<Item> items = new List<Item>();
			public readonly List<DeadEnd> deadEnds = new List<DeadEnd>();
			public bool lostA, lostB, gone;
			public (float start, float end)[] refused = new (float, float)[0];

			/// A town's way (a street, edge path, park path or terrace path): its kind, and every plan's copy of it, flipped where
			/// that copy runs from b to a
			public bool town;
			public PathKind kind;
			public readonly List<(CellPath path, bool flipped)> copies = new List<(CellPath, bool)>();
		}

		private readonly List<CellPlan> plans;
		private readonly WorldCells cells;
		private readonly WorldLanes lanes;
		private readonly WorldHeights heights;
		private readonly ClaimRules rules;
		private readonly float laneWidth, squareSine;
		private readonly Dictionary<(int corner, int other), float> townTrims;
		private readonly List<Way> ways = new List<Way>();
		private readonly Dictionary<Vector3Int, Node> nodes = new Dictionary<Vector3Int, Node>();
		private int province;

		public TilePicker(List<CellPlan> plans, WorldCells cells, WorldLanes lanes, WorldHeights heights, ClaimRules rules, LaneSettings settings, Dictionary<(int corner, int other), float> townTrims)
		{
			this.plans = plans;
			this.cells = cells;
			this.lanes = lanes;
			this.heights = heights;
			this.rules = rules;
			this.townTrims = townTrims;
			laneWidth = settings.LaneWidth;
			squareSine = settings.SquareSine;
		}

		private bool Mine(int region) => province == Everywhere ? region >= 0 : region == province;

		/// Picks for one province, or for all of them at once with Survey (counts by province, for choosing one)
		public TilePicks Pick(int region)
		{
			province = region;
			Gather();
			FindCrossings();
			for (int round = 0; round < 24; round++)
			{
				foreach (Node node in nodes.Values)
				{
					Decide(node);
				}
				bool changed = false;
				foreach (Way way in ways)
				{
					changed |= Settle(way);
				}
				if (!changed)
				{
					break;
				}
			}
			Separate();
			return Finish();
		}

		/// The province a survey looks at; left alone, all of them
		public static int SurveyProvince = Everywhere;

		public TilePicks Survey() => Pick(SurveyProvince);

		// ------------------------------------------------------------------------------------------------------------
		// What's there

		private void Gather()
		{
			foreach (CellEdge edge in lanes.Edges)
			{
				if (edge.kind != EdgeKind.Lane || lanes.Collapsed(edge))
				{
					continue;
				}
				int cell = Mathf.Min(edge.left, edge.right);
				if (cell < 0)
				{
					continue;
				}
				CellPlan plan = plans[cell];
				int k = -1;
				for (int i = 0; i < plan.corners.Length; i++)
				{
					int here = cells.CellCorners[cells.Start[cell] + i], next = cells.CellCorners[cells.Start[cell] + (i + 1) % plan.corners.Length];
					if (here == edge.from && next == edge.to || here == edge.to && next == edge.from)
					{
						k = i;
					}
				}
				if (k < 0)
				{
					continue;
				}
				int cornerA = cells.CellCorners[cells.Start[cell] + k], cornerB = cells.CellCorners[cells.Start[cell] + (k + 1) % plan.corners.Length];
				Way way = new Way { cell = cell, k = k, cornerA = cornerA, cornerB = cornerB, a = plan.ToWorld(plan.NodeAt(k)), b = plan.ToWorld(plan.NodeAt((k + 1) % plan.corners.Length)) };
				way.total = Junctions.Distance(cells.Surface, way.a, way.b);
				way.nodeA = NodeOf(cornerA, way, true, cornerB);
				way.nodeB = NodeOf(cornerB, way, false, cornerA);
				ways.Add(way);
			}
			// The towns' ways too, each once by its two nodes with every plan's copy of it (Majeric, 2026-11-05: town junctions
			// take tiles, "A")
			Dictionary<(Vector3Int, Vector3Int), Way> townWays = new Dictionary<(Vector3Int, Vector3Int), Way>();
			for (int c = 0; c < plans.Count && Towns; c++)
			{
				CellPlan plan = plans[c];
				foreach (CellPath path in plan.paths)
				{
					Vector3 a = plan.ToWorld(path.a), b = plan.ToWorld(path.b);
					Vector3Int keyA = KeyOf(a), keyB = KeyOf(b);
					if (keyA == keyB)
					{
						continue;
					}
					if (townWays.TryGetValue((keyA, keyB), out Way known) || townWays.TryGetValue((keyB, keyA), out known))
					{
						known.copies.Add((path, KeyOf(known.a) != keyA));
						continue;
					}
					Way way = new Way { cell = c, k = -1, town = true, kind = path.kind, a = a, b = b };
					way.total = Junctions.Distance(cells.Surface, a, b);
					way.copies.Add((path, false));
					way.nodeA = TownNodeOf(a, way, true);
					way.nodeB = TownNodeOf(b, way, false);
					townWays[(keyA, keyB)] = way;
					ways.Add(way);
				}
			}
		}

		/// Each node's key as first met. A point read back from another cell's frame lands a few millimetres off, which can round to
		/// the next centimetre (CellPackBaker.NodeKey), so a key a centimetre from one already known is that one
		private readonly Dictionary<Vector3Int, Vector3Int> keys = new Dictionary<Vector3Int, Vector3Int>();

		private Vector3Int KeyOf(Vector3 at)
		{
			Vector3Int raw = CellPackBaker.NodeKey(at, plans);
			if (keys.TryGetValue(raw, out Vector3Int known))
			{
				return known;
			}
			for (int x = -1; x <= 1; x++)
			{
				for (int y = -1; y <= 1; y++)
				{
					for (int z = -1; z <= 1; z++)
					{
						if (keys.TryGetValue(raw + new Vector3Int(x, y, z), out known))
						{
							keys[raw] = known;
							return known;
						}
					}
				}
			}
			keys[raw] = raw;
			return raw;
		}

		private Node TownNodeOf(Vector3 at, Way way, bool atA)
		{
			Vector3Int key = KeyOf(at);
			if (!nodes.TryGetValue(key, out Node node))
			{
				Vector3 onBase = cells.Surface.At(cells.Surface.Foot(at), cells.Surface.Level(plans[0].seed));
				nodes[key] = node = new Node { corner = -1, key = key, at = onBase, region = plans[cells.CellAt(onBase)].region };
			}
			node.town = true;
			node.arms.Add((way, atA));
			return node;
		}

		/// A way's socket kind, for its arm of a tile
		private static SocketKind SocketOf(Way way) => way.town ? WorldStreets.SocketOf(way.kind) : SocketKind.Lane;

		private Node NodeOf(int corner, Way way, bool atA, int other)
		{
			Vector3 at = lanes.NodeAt(cells, corner);
			Vector3Int key = KeyOf(at);
			if (!nodes.TryGetValue(key, out Node node))
			{
				Vector3 onBase = cells.Surface.At(cells.Surface.Foot(at), cells.Surface.Level(plans[0].seed));
				nodes[key] = node = new Node { corner = corner, key = key, at = onBase, region = plans[cells.CellAt(onBase)].region };
			}
			node.town |= townTrims.ContainsKey((corner, other));
			node.arms.Add((way, atA));
			return node;
		}

		private void FindCrossings()
		{
			foreach (Way way in ways)
			{
				CellPlan plan = plans[way.cell];
				if (!Mine(plan.region) || way.town)
				{
					continue;
				}
				List<WayCrossings.Meeting> meetings = null;
				foreach (CellCrossing crossing in plan.crossings)
				{
					if (crossing.edge != way.k)
					{
						continue;
					}
					Vector3 centre = plan.ToWorld(crossing.centre);
					float s = Vector2.Dot(cells.Surface.ToLocal(way.a, centre), cells.Surface.ToLocal(way.a, way.b).normalized);
					Item item = new Item { crossing = crossing, laneKind = crossing.kind, region = plan.region, s = s, span = crossing.span, at = centre };
					way.items.Add(item);
					switch (crossing.kind)
					{
						case LaneCrossing.UnderBridge:
							item.kind = ItemKind.Today;
							item.span = 0;
							break;
						case LaneCrossing.OverBridge:
							item.kind = ItemKind.Today;
							break;
						case LaneCrossing.Refused:
							item.kind = ItemKind.Refused;
							break;
						default:
							meetings ??= WayCrossings.Along(plan, plan.NodeAt(way.k), plan.NodeAt((way.k + 1) % plan.corners.Length));
							Square(way, plan, item, meetings);
							break;
					}
				}
				way.items.Sort((x, y) => x.s.CompareTo(y.s));
			}
		}

		/// A crossing's tile, square on what it crosses, its forward towards the way's b; refused when the river's too wide
		/// for the deck or the ground beside it stands too far off the level. A small stream is forded where its banks are low
		/// enough for the ramps (TileKit.FordDeepest), and bridged where they aren't
		private void Square(Way way, CellPlan plan, Item item, List<WayCrossings.Meeting> meetings)
		{
			bool river = item.laneKind == LaneCrossing.Ford || item.laneKind == LaneCrossing.LaneBridge;
			WayCrossings.Meeting best = default;
			float nearest = float.MaxValue;
			foreach (WayCrossings.Meeting meeting in meetings)
			{
				float d = (meeting.centre - item.crossing.centre).sqrMagnitude;
				if (meeting.river == river && d < nearest)
				{
					nearest = d;
					best = meeting;
				}
			}
			if (nearest == float.MaxValue || best.crossed.sqrMagnitude < 0.5f)
			{
				item.kind = ItemKind.Refused;
				return;
			}
			Vector3 up = cells.Surface.Up(item.at);
			Vector3 along = Vector3.ProjectOnPlane(way.b - way.a, up).normalized;
			Vector3 crossed = Vector3.ProjectOnPlane(plan.ToWorld(item.crossing.centre + best.crossed * 10) - item.at, up).normalized;
			Vector3 forward = Vector3.Cross(up, crossed).normalized;
			if (Vector3.Dot(forward, along) < 0)
			{
				forward = -forward;
			}
			item.forward = forward;
			item.tile = river ? TileKit.LaneBridge : TileKit.LevelCrossing;
			float SocketsLevel(float apothem) => (heights.HeightAt(item.at + forward * apothem) + heights.HeightAt(item.at - forward * apothem)) / 2;
			float atFord = SocketsLevel(TileKit.Ford.Shape.Apothem);
			if (item.laneKind == LaneCrossing.Ford && WayCrossings.RiverAt(plan, item.crossing.centre, 2, out float stream) && TileKit.FordDepth(atFord, stream) <= TileKit.FordDeepest)
			{
				item.tile = TileKit.Ford;
				item.depth = TileKit.FordDepth(atFord, stream);
			}
			float atSockets = SocketsLevel(item.tile.Shape.Apothem);
			item.cosine = Vector3.Dot(forward, along);
			Measure(item);
			if (item.tile == TileKit.Ford)
			{
				item.level = atSockets;
			}
			else if (river)
			{
				if (best.square > TileKit.BridgeDeck)
				{
					item.kind = ItemKind.Refused;
					item.tooWide = true;
					return;
				}
				item.level = WayCrossings.RiverAt(plan, item.crossing.centre, 2, out float water) ? Mathf.Max(atSockets, water + WaySeats.Freeboard) : atSockets;
			}
			else
			{
				item.level = best.track + LayoutEdges.PanelHeight - LayoutEdges.GroundToTop;
			}
			if (Mathf.Abs(item.level - atSockets) > MostBank)
			{
				item.kind = ItemKind.Refused;
				return;
			}
			item.kind = ItemKind.Tile;
		}

		/// How long a lane's ease must be to reach a socket apothem from the middle of what it stands on, the lane's line
		/// running through that middle: cosine, how squarely the socket faces along the line
		private static float Ease(float apothem, float cosine, int tight, float shortest = ShortestEase)
		{
			float sine = Mathf.Sqrt(Mathf.Max(0, 1 - cosine * cosine));
			Vector2 line = new Vector2(Mathf.Abs(cosine), sine), socket = Vector2.right * apothem;
			float ease = shortest;
			while (ease < LongestEase && Junctions.EaseBend(line * (apothem + ease), -line, socket, Vector2.right) < Bends[tight])
			{
				ease += EaseStep;
			}
			return ease;
		}

		private static void Measure(Item item)
		{
			float apothem = item.tile.Shape.Apothem;
			item.ease = Ease(apothem, item.cosine, item.tight);
			item.span = 2 * (apothem + item.ease);
		}

		/// A join with too little room: its eases bend tighter, and with none left it stays a patch
		private static void GiveRoom(Node node)
		{
			if (node.tight + 1 < Bends.Length)
			{
				node.tight++;
			}
			else
			{
				node.patch = true;
			}
		}

		// ------------------------------------------------------------------------------------------------------------
		// A meeting of lanes

		private static List<(Way way, bool atA)> Arms(Node node)
		{
			List<(Way, bool)> arms = new List<(Way, bool)>();
			foreach ((Way way, bool atA) in node.arms)
			{
				if (!way.gone && !(atA ? way.lostA : way.lostB))
				{
					arms.Add((way, atA));
				}
			}
			return arms;
		}

		private Vector3 Arm(Node node, Way way, bool atA) => Vector3.ProjectOnPlane((atA ? way.b : way.a) - node.at, cells.Surface.Up(node.at)).normalized;

		/// The point a distance along a way, at its level
		private Vector3 OnWay(Way way, float s) => cells.Surface.At(cells.Surface.Foot(Junctions.AtNode(cells.Surface, way.a, way.b, s, 0)), cells.Surface.Level(way.a));

		private static readonly int[] TeeSides = { 2, 4, 6 };
		private static readonly int[] WyeSides = { 0, 3, 5 };
		private static readonly int[] CrossSides = { 0, 2, 4, 6 };

		private void Decide(Node node)
		{
			node.tile = null;
			node.arrivals.Clear();
			node.why = null;
			if (!Mine(node.region) || !Towns && node.town)
			{
				return;
			}
			List<(Way way, bool atA)> arms = Arms(node);
			if (arms.Count == 0)
			{
				return;
			}
			if (node.patch)
			{
				node.why = arms.Count == 1 ? "lone end, no room" : "T, no room";
				return;
			}
			if (arms.Count == 2)
			{
				node.why = "bend";
				return;
			}
			if (arms.Count >= 5)
			{
				node.why = "five or more";
				return;
			}
			Vector3 up = cells.Surface.Up(node.at);
			Vector3 first = Arm(node, arms[0].way, arms[0].atA), right = Vector3.Cross(up, first);
			if (arms.Count == 1)
			{
				if (Room(arms[0].way, arms[0].atA) < TileKit.DeadEnd.Shape.Apothem + Between)
				{
					node.why = "lone end, no room";
					return;
				}
				// (the tile's side 4 faces its arm, so its forward points away)
				Stand(node, TileKit.DeadEnd, -first, new[] { (arms[0].way, 4, 0f) }, "lone end");
				return;
			}
			List<(float angle, Way way, Vector3 d)> round = new List<(float, Way, Vector3)>();
			foreach ((Way way, bool atA) in arms)
			{
				Vector3 d = Arm(node, way, atA);
				round.Add((Mathf.Atan2(Vector3.Dot(d, right), Vector3.Dot(d, first)) * Mathf.Rad2Deg, way, d));
			}
			round.Sort((x, y) => x.angle.CompareTo(y.angle));
			// (three ways take a T or a Y, whichever its arms fit better; four a crossroads)
			int[] sides = arms.Count == 4 ? CrossSides : TeeSides;
			string what = arms.Count == 4 ? "crossroads" : "T";
			float turn = Fit(round, sides, out float yaw, out int rotate);
			if (arms.Count == 3)
			{
				float wyeTurn = Fit(round, WyeSides, out float wyeYaw, out int wyeRotate);
				if (wyeTurn < turn)
				{
					(sides, what, turn, yaw, rotate) = (WyeSides, "Y", wyeTurn, wyeYaw, wyeRotate);
				}
			}
			if (turn > WidestTurn)
			{
				node.why = "angles";
				return;
			}
			Vector3 forward = Quaternion.AngleAxis(yaw, up) * first;
			float shortest = float.MaxValue;
			foreach ((Way way, bool atA) in arms)
			{
				shortest = Mathf.Min(shortest, Room(way, atA));
			}
			// (a town's junctions take 20 m tiles: its blocks are short, and a 20 m tile's side still takes a street)
			bool roomy = shortest >= LongArm && !node.town;
			TileDefinition[] sizes = what switch
			{
				"Y" => new[] { TileKit.Wye20 },
				"crossroads" => roomy ? new[] { TileKit.Crossroads40, TileKit.Crossroads20 } : new[] { TileKit.Crossroads20 },
				_ => roomy ? new[] { TileKit.Junction40, TileKit.Junction20 } : new[] { TileKit.Junction20 },
			};
			foreach (TileDefinition tile in sizes)
			{
				float apothem = tile.Shape.Apothem;
				(Way way, int side, float ease)[] arrivals = new (Way, int, float)[round.Count];
				for (int i = 0; i < round.Count; i++)
				{
					int side = sides[(i + rotate) % sides.Length];
					Vector3 facing = Quaternion.AngleAxis(side * 45, up) * forward;
					arrivals[i] = (round[i].way, side, Ease(apothem, Vector3.Dot(facing, round[i].d), node.tight, round[i].way.town ? ShortestTownEase : ShortestEase));
				}
				if (tile.Size >= 40 && !System.Array.TrueForAll(arrivals, arrival => arrival.ease + apothem + PatchReach + Between <= shortest))
				{
					continue;
				}
				if (Stand(node, tile, forward, arrivals, what))
				{
					return;
				}
			}
		}

		/// The least largest turn of a set of arms (sorted round the node, clockwise) onto a tile's sides, the tile's yaw for
		/// it (degrees clockwise from the first arm) and how the sides are rotated round the arms
		private static float Fit(List<(float angle, Way way, Vector3 d)> round, int[] sides, out float yaw, out int rotate)
		{
			float best = float.MaxValue;
			yaw = 0;
			rotate = 0;
			for (int r = 0; r < sides.Length; r++)
			{
				float low = float.MaxValue, high = float.MinValue, first = 0;
				for (int i = 0; i < round.Count; i++)
				{
					float delta = round[i].angle - sides[(i + r) % sides.Length] * 45;
					first = i == 0 ? delta : first;
					delta = first + Mathf.DeltaAngle(first, delta);
					low = Mathf.Min(low, delta);
					high = Mathf.Max(high, delta);
				}
				if ((high - low) / 2 < best)
				{
					best = (high - low) / 2;
					yaw = (high + low) / 2;
					rotate = r;
				}
			}
			return best;
		}

		/// Sets a tile at a node if its ground is free and not too steep; says why not in node.why
		private bool Stand(Node node, TileDefinition tile, Vector3 forward, (Way way, int side, float ease)[] arrivals, string what)
		{
			float radius = tile.Shape.Radius;
			if (!Clear(node.at, radius, node, null))
			{
				node.why = what + ", no room" + (node.town ? $" ({blockedBy})" : "");
				return false;
			}
			if (!LevelOf(node.at, radius, plans[cells.CellAt(node.at)], out float level))
			{
				node.why = what + ", too steep";
				return false;
			}
			node.tile = tile;
			node.forward = forward;
			node.level = level;
			foreach ((Way way, int side, float ease) in arrivals)
			{
				node.arrivals[way] = (side, ease);
			}
			return true;
		}

		/// The ground's level for a footprint: its mean, clear of a river's water; false if it strays too far
		private bool LevelOf(Vector3 at, float radius, CellPlan plan, out float level)
		{
			cells.Surface.Frame(at, out Vector3 east, out Vector3 north);
			float sum = heights.HeightAt(at), low = sum, high = sum;
			for (int i = 0; i < 8; i++)
			{
				float angle = i * 45 * Mathf.Deg2Rad;
				float h = heights.HeightAt(at + (east * Mathf.Sin(angle) + north * Mathf.Cos(angle)) * radius);
				sum += h;
				low = Mathf.Min(low, h);
				high = Mathf.Max(high, h);
			}
			level = sum / 9;
			if (WayCrossings.RiverAt(plan, plan.ToLocal(at), radius + 4, out float water))
			{
				level = Mathf.Max(level, water + WaySeats.Freeboard);
			}
			return high - level <= MostBank && level - low <= MostBank;
		}

		/// How much of a way is free from a node, up to what stands on it next
		private static float Room(Way way, bool atA)
		{
			float room = way.total;
			foreach (Item item in way.items)
			{
				if (item.kind != ItemKind.Refused || item.tooWide)
				{
					room = Mathf.Min(room, (atA ? item.s : way.total - item.s) - item.span / 2);
				}
				else
				{
					room = Mathf.Min(room, (atA ? item.s : way.total - item.s) - item.span / 2 - StopBack);
				}
			}
			foreach (DeadEnd end in way.deadEnds)
			{
				room = Mathf.Min(room, (atA ? end.s : way.total - end.s) - TileKit.DeadEnd.Shape.Apothem);
			}
			return room;
		}

		/// Nothing else stands on a footprint: no river, railway, portal, turnout, reserved ground, plot, town way or other lane.
		/// node: the node whose lanes may reach it; on: the way it stands on
		/// What the last footprint Clear refused stood on, for the counts
		private string blockedBy;

		private bool Clear(Vector3 at, float radius, Node node, Way on)
		{
			foreach (int c in WorldGroundEdits.Reached(cells, at, at, radius))
			{
				CellPlan plan = plans[c];
				Vector2 local = plan.ToLocal(at);
				foreach (CellPiece piece in plan.pieces)
				{
					if (piece.kind != ClaimKind.River && !WorldCorridors.IsRailway(piece.kind))
					{
						continue;
					}
					if (on != null && on.items.Exists(i => i.tile != null && (i.at - at).sqrMagnitude < 1))
					{
						continue;
					}
					for (int i = 0; i + 1 < piece.points.Length; i++)
					{
						float distance = ClaimRules.Distance(local, piece.points[i], piece.points[i + 1], out float along);
						float half = piece.editHalf != null ? Mathf.Lerp(piece.editHalf[i] + piece.editSides[i], piece.editHalf[i + 1] + piece.editSides[i + 1], along) : Mathf.Lerp(piece.widths[i], piece.widths[i + 1], along) / 2;
						if (distance < half + radius)
						{
							blockedBy = "the river or railway";
							return false;
						}
					}
				}
				foreach (CellSpot spot in plan.spots)
				{
					bool held = rules.Excludes(spot.kind, false, Occupant.Way) || spot.kind == ClaimKind.Landmark || spot.kind == ClaimKind.AncientSite;
					if (held && (spot.centre - local).magnitude < spot.radius + radius)
					{
						blockedBy = "a held spot";
						return false;
					}
				}
				foreach (CellPortal portal in plan.portals)
				{
					if ((portal.centre - local).magnitude < portal.radius + radius)
					{
						blockedBy = "a portal";
						return false;
					}
				}
				foreach (CellTurnout turnout in plan.turnouts)
				{
					if ((turnout.centre - local).magnitude < 15 + radius)
					{
						blockedBy = "a turnout";
						return false;
					}
				}
				// (a town's plots give way to its junction's tile: Splay)
				foreach (CellPlot plot in node != null && node.town ? new List<CellPlot>() : plan.plots)
				{
					foreach (Vector2 corner in plot.corners)
					{
						if ((corner - local).magnitude < radius)
						{
							blockedBy = "a plot";
							return false;
						}
					}
					if (WorldStreets.Inside(plot.corners, local))
					{
						blockedBy = "a plot";
						return false;
					}
				}
				foreach (CellPath path in plan.paths)
				{
					if (Touches(node, plan.ToWorld(path.a)) || Touches(node, plan.ToWorld(path.b)))
					{
						continue;
					}
					if (ClaimRules.Distance(local, path.a, path.b, out float _) < path.width / 2 + ClaimRules.TownVerge + radius)
					{
						blockedBy = "a town way";
						return false;
					}
				}
				int count = plan.corners.Length;
				for (int k = 0; k < count; k++)
				{
					if (plan.edges[k] != EdgeKind.Lane || c > plan.neighbours[k])
					{
						continue;
					}
					Vector2 a = plan.NodeAt(k), b = plan.NodeAt((k + 1) % count);
					if (Touches(node, plan.ToWorld(a)) || Touches(node, plan.ToWorld(b)) || on != null && c == on.cell && k == on.k)
					{
						continue;
					}
					if (ClaimRules.Distance(local, a, b, out float _) < laneWidth / 2 + radius)
					{
						blockedBy = "another lane";
						return false;
					}
				}
			}
			return true;
		}

		private bool Touches(Node node, Vector3 point) => node != null && (node.at - cells.Surface.At(cells.Surface.Foot(point), cells.Surface.Level(node.at))).sqrMagnitude < 0.01f;

		// ------------------------------------------------------------------------------------------------------------
		// What each way has room for

		/// How far a node's join takes of a way: true when it's a tile
		private static float Reach(Node node, Way way, bool atA, out bool tile)
		{
			tile = node.tile != null && node.arrivals.ContainsKey(way);
			if (!tile)
			{
				return atA ? way.lostA ? 0 : PatchReach : way.lostB ? 0 : PatchReach;
			}
			return node.tile.Shape.Apothem + node.arrivals[way].ease;
		}

		/// One pass over a way: a crossing with no room is refused, a refused one gets its dead ends, and two tiles too close
		/// lose the way's end. True when it changed anything
		private bool Settle(Way way)
		{
			if (way.gone)
			{
				return false;
			}
			float low = Reach(way.nodeA, way, true, out bool tileA), high = way.total - Reach(way.nodeB, way, false, out bool tileB);
			bool changed = false;
			foreach (Item item in way.items)
			{
				if (item.kind == ItemKind.Today && item.span > 0)
				{
					if (tileA && item.s - item.span / 2 < low + Between)
					{
						GiveRoom(way.nodeA);
						changed = true;
					}
					if (tileB && item.s + item.span / 2 > high - Between)
					{
						GiveRoom(way.nodeB);
						changed = true;
					}
				}
				if (item.kind != ItemKind.Tile)
				{
					continue;
				}
				bool blockedA = item.s - item.span / 2 < low + Between, blockedB = item.s + item.span / 2 > high - Between;
				bool blocked = blockedA || blockedB;
				foreach (Item other in way.items)
				{
					blocked |= other != item && other.kind != ItemKind.Refused && Mathf.Abs(other.s - item.s) < (other.span + item.span) / 2 + Between;
				}
				if (blocked && item.tight + 1 < Bends.Length)
				{
					item.tight++;
					Measure(item);
					changed = true;
					continue;
				}
				// (a crossing can't move, so the join beside it gives way, to a patch in the end)
				if (blockedA && tileA || blockedB && tileB)
				{
					GiveRoom(blockedA && tileA ? way.nodeA : way.nodeB);
					changed = true;
					continue;
				}
				if (blocked || !Clear(item.at, item.tile.Shape.Radius, null, way))
				{
					// (today's crossing stays: only a crossing that can't be made ends a way)
					item.kind = ItemKind.Today;
					item.span = item.crossing.span;
					item.noRoom = true;
					item.crowded = blocked ? "along the way" : "on its ground";
					changed = true;
				}
			}
			if (way.items.Count > 0)
			{
				changed |= SettleDeadEnds(way, low, high);
			}
			if (high - low < Between && (tileA || tileB))
			{
				// Two joins too close: one stays a patch (loosening the kit, not the lanes: docs/world-plan.md, "Paths and where they meet", Risks)
				GiveRoom(tileA && (!tileB || way.nodeA.tight < way.nodeB.tight) ? way.nodeA : way.nodeB);
				changed = true;
			}
			return changed;
		}

		/// (true: the way runs on from the dead end towards b, its socket facing b)
		private void AddDeadEnd(Way way, float s, bool facesB)
		{
			Vector3 at = OnWay(way, s);
			Vector3 towardB = Vector3.ProjectOnPlane(way.b - way.a, cells.Surface.Up(at)).normalized;
			LevelOf(at, TileKit.DeadEnd.Shape.Radius, plans[cells.CellAt(at)], out float level);
			way.deadEnds.Add(new DeadEnd { s = s, at = at, forward = facesB ? -towardB : towardB, level = level, facesA = !facesB });
		}

		private bool SettleDeadEnds(Way way, float low, float high)
		{
			bool changed = false;
			float apothem = TileKit.DeadEnd.Shape.Apothem;
			List<(float start, float end)> refused = new List<(float, float)>();
			foreach (Item item in way.items)
			{
				if (item.kind == ItemKind.Refused)
				{
					refused.Add((item.s - item.span / 2, item.s + item.span / 2));
				}
			}
			if (refused.Count == 0)
			{
				return false;
			}
			refused.Sort((x, y) => x.start.CompareTo(y.start));
			if (way.refused.Length == refused.Count)
			{
				return false;
			}
			way.refused = refused.ToArray();
			way.deadEnds.Clear();
			for (int i = 0; i < refused.Count; i++)
			{
				// The way keeps what lies between one refused crossing and the next only if it joins something: not here
				if (i == 0)
				{
					float s = refused[0].start - StopBack - apothem;
					while (s > low + apothem + Between && !Clear(OnWay(way, s), TileKit.DeadEnd.Shape.Radius, null, way) && refused[0].start - s < MostSlide)
					{
						s -= SlideBy;
					}
					if (s - apothem >= low + Between)
					{
						AddDeadEnd(way, s, false);
					}
					else
					{
						way.lostA = true;
						changed = true;
					}
				}
				if (i == refused.Count - 1)
				{
					float s = refused[i].end + StopBack + apothem;
					while (s < high - apothem - Between && !Clear(OnWay(way, s), TileKit.DeadEnd.Shape.Radius, null, way) && s - refused[i].end < MostSlide)
					{
						s += SlideBy;
					}
					if (s + apothem <= high - Between)
					{
						AddDeadEnd(way, s, true);
					}
					else
					{
						way.lostB = true;
						changed = true;
					}
				}
			}
			if (way.lostA && way.lostB)
			{
				way.gone = true;
			}
			return true;
		}

		// ------------------------------------------------------------------------------------------------------------
		// Tiles apart

		/// No two tiles' footprints overlap: a node's tile that does goes back to its patch, a dead end stays, and a crossing's
		/// that meets a node's keeps its place (rare: they are on different lanes)
		private void Separate()
		{
			List<(Vector3 at, float radius)> placed = new List<(Vector3, float)>();
			foreach (Way way in ways)
			{
				foreach (Item item in way.items)
				{
					if (item.kind == ItemKind.Tile)
					{
						placed.Add((item.at, item.tile.Shape.Radius));
					}
				}
				foreach (DeadEnd end in way.deadEnds)
				{
					placed.Add((end.at, TileKit.DeadEnd.Shape.Radius));
				}
			}
			foreach (Node node in nodes.Values)
			{
				if (node.tile == null)
				{
					continue;
				}
				float radius = node.tile.Shape.Radius;
				if (placed.Exists(p => (p.at - node.at).sqrMagnitude < (p.radius + radius) * (p.radius + radius)))
				{
					node.tile = null;
					node.arrivals.Clear();
					node.why = "another tile in the way";
				}
				else
				{
					placed.Add((node.at, radius));
				}
			}
		}

		// ------------------------------------------------------------------------------------------------------------
		// The result

		private void Add(TilePicks picks, TileDefinition tile, Vector3 at, Vector3 forward, float level, float ease, float depth = 0, int arms = 0)
		{
			picks.Tiles.Add(new CellTile
			{
				kind = (byte)System.Array.IndexOf(TileKit.All, tile), at = at, forward = forward, level = level, clear = tile.Shape.Radius + ease * 0.6f, depth = depth, arms = arms,
			});
		}

		/// The ways a node's tile meets, by side (Socket.PackArms); nought where all are lanes, the tile's own sockets
		private static int ArmsOf(Node node)
		{
			SocketKind?[] sides = new SocketKind?[TileShape.Sides];
			bool town = false;
			foreach (KeyValuePair<Way, (int side, float ease)> arrival in node.arrivals)
			{
				sides[arrival.Value.side] = SocketOf(arrival.Key);
				town |= arrival.Key.town;
			}
			return town ? Socket.PackArms(sides) : 0;
		}

		private TilePicks Finish()
		{
			TilePicks picks = new TilePicks();
			foreach (Node node in nodes.Values)
			{
				if (!Mine(node.region))
				{
					continue;
				}
				List<(Way way, bool atA)> arms = Arms(node);
				if (node.tile != null)
				{
					picks.Tiled.Add(node.key);
					float ease = 0;
					foreach ((int _, float e) in node.arrivals.Values)
					{
						ease = Mathf.Max(ease, e);
					}
					// (a town's tile claims its own footprint, its plots cut back to it)
					Add(picks, node.tile, node.at, node.forward, node.level, node.town ? 0 : ease, 0, ArmsOf(node));
					picks.Count(node.region, node.tile.Name + (node.town ? " (town)" : ""));
					if (node.town)
					{
						picks.Count(node.region, "plots cut back", Splay(node, out int gone));
						picks.Count(node.region, "plots gone", gone);
						Unpave(node);
					}
				}
				else if (node.why != null)
				{
					picks.Count(node.region, "patch: " + node.why);
				}
				foreach ((Way way, bool atA) in node.arms)
				{
					if (way.gone || (atA ? way.lostA : way.lostB))
					{
						picks.Dropped.Add((atA ? way.cornerA : way.cornerB, atA ? way.cornerB : way.cornerA));
					}
				}
			}
			foreach (Way way in ways)
			{
				CellPlan plan = plans[way.cell];
				if (!Mine(plan.region) && !Mine(way.nodeA.region) && !Mine(way.nodeB.region))
				{
					continue;
				}
				if (way.town)
				{
					TownEnds(way);
					continue;
				}
				int region = plan.region;
				foreach (Item item in way.items)
				{
					if (item.kind == ItemKind.Tile)
					{
						Add(picks, item.tile, item.at, item.forward, item.level, item.ease, item.depth);
						picks.Count(region, item.tile.Name);
						picks.Crossings.Add((way.cell, item.crossing));
					}
					else if (item.kind == ItemKind.Refused)
					{
						picks.Count(region, item.tooWide ? "river too wide, way ended" : "crossing refused, way ended");
						picks.Crossings.Add((way.cell, item.crossing));
					}
					else if (item.noRoom)
					{
						picks.Count(region, (item.laneKind == LaneCrossing.LevelCrossing ? "patch: level crossing, no room " : "patch: bridge, no room ") + item.crowded);
					}
					else if (item.laneKind == LaneCrossing.OverBridge)
					{
						picks.Count(region, "patch: lane over rail");
					}
				}
				foreach (DeadEnd end in way.deadEnds)
				{
					Add(picks, TileKit.DeadEnd, end.at, end.forward, end.level, 0);
					picks.Count(region, TileKit.DeadEnd.Name);
				}
				picks.Count(region, "lanes", 1);
				if (way.gone)
				{
					picks.Count(region, "lanes gone");
				}
				else if (way.lostA || way.lostB)
				{
					picks.Count(region, "lanes ended short");
				}
				Cuts(picks, way);
			}
			Connected(picks);
			return picks;
		}

		/// The way's stretches taken out, in its owner's plan
		private void Cuts(TilePicks picks, Way way)
		{
			if (way.gone)
			{
				picks.Gaps.Add((way.cell, new CellWayGap { edge = (byte)way.k, start = -Past, end = Past }));
				return;
			}
			List<CellWayGap> cuts = new List<CellWayGap>();
			CellWayGap Cut(float start, float end) => new CellWayGap { edge = (byte)way.k, start = start, end = end };
			Node a = way.nodeA, b = way.nodeB;
			if (a.tile != null && a.arrivals.TryGetValue(way, out (int side, float ease) atA))
			{
				CellWayGap cut = Cut(-Past, a.tile.Shape.Apothem + atA.ease);
				Arrive(cut, a.at, a.forward, a.tile, atA.side, false);
				cuts.Add(cut);
			}
			if (b.tile != null && b.arrivals.TryGetValue(way, out (int side, float ease) atB))
			{
				CellWayGap cut = Cut(way.total - b.tile.Shape.Apothem - atB.ease, Past);
				Arrive(cut, b.at, b.forward, b.tile, atB.side, true);
				cuts.Add(cut);
			}
			foreach (Item item in way.items)
			{
				if (item.kind == ItemKind.Tile)
				{
					CellWayGap cut = Cut(item.s - item.span / 2, item.s + item.span / 2);
					Arrive(cut, item.at, item.forward, item.tile, 4, true);
					Arrive(cut, item.at, item.forward, item.tile, 0, false);
					cuts.Add(cut);
				}
			}
			float apothem = TileKit.DeadEnd.Shape.Apothem;
			DeadEnd towardA = way.deadEnds.Find(d => d.facesA), towardB = way.deadEnds.Find(d => !d.facesA);
			if (way.refused.Length > 0 || towardA != null || towardB != null)
			{
				float from = towardA != null ? towardA.s - apothem : -Past, to = towardB != null ? towardB.s + apothem : Past;
				if (way.refused.Length == 0)
				{
					from = towardA != null ? from : -Past;
					to = towardB != null ? to : Past;
				}
				CellWayGap cut = Cut(from, to);
				if (towardA != null)
				{
					Arrive(cut, towardA.at, towardA.forward, TileKit.DeadEnd, 4, true);
				}
				if (towardB != null)
				{
					Arrive(cut, towardB.at, towardB.forward, TileKit.DeadEnd, 4, false);
				}
				cuts.Add(cut);
			}
			foreach (CellWayGap cut in cuts)
			{
				picks.Gaps.Add((way.cell, cut));
			}
		}

		/// A town way's ends at tiles, in every plan's copy of it: its paving and verges stop short of the socket by the ease, and
		/// it eases round from there onto the socket (LayoutEdges)
		private void TownEnds(Way way)
		{
			foreach ((Node node, bool atA) in new[] { (way.nodeA, true), (way.nodeB, false) })
			{
				if (node.tile == null || !node.arrivals.TryGetValue(way, out (int side, float ease) arrival))
				{
					continue;
				}
				float trim = node.tile.Shape.Apothem + arrival.ease;
				Vector3 up = cells.Surface.Up(node.at);
				Vector3 facing = Quaternion.AngleAxis(arrival.side * 45, up) * node.forward;
				Vector3 socket = cells.Surface.At(cells.Surface.Foot(node.at + facing * node.tile.Shape.Apothem), cells.Surface.Level(node.at));
				foreach ((CellPath path, bool flipped) in way.copies)
				{
					if (atA != flipped)
					{
						path.trimA = trim;
						path.vergeA = new Vector2(trim, trim);
						path.hasA = true;
						path.socketA = socket;
						path.facingA = facing;
					}
					else
					{
						path.trimB = trim;
						path.vergeB = new Vector2(trim, trim);
						path.hasB = true;
						path.socketB = socket;
						path.facingB = facing;
					}
				}
			}
		}

		/// The plans the tile at a node reaches, with its octagon in the node's frame
		private (HashSet<int> reached, Vector2[] octagon) Footprint(Node node)
		{
			TileShape shape = node.tile.Shape;
			Vector3 up = cells.Surface.Up(node.at);
			Vector2[] octagon = new Vector2[TileShape.Sides];
			for (int i = 0; i < octagon.Length; i++)
			{
				Vector3 corner = node.at + Quaternion.AngleAxis(i * 45 + 22.5f, up) * node.forward * shape.Radius;
				octagon[i] = cells.Surface.ToLocal(node.at, corner);
			}
			return (WorldGroundEdits.Reached(cells, node.at, node.at, shape.Radius + 1), octagon);
		}

		/// A town's junction tile takes the paved patch's place, and its edges' corners' (the tile's plate has its own edges)
		private void Unpave(Node node)
		{
			float radius = node.tile.Shape.Radius;
			foreach (int c in Footprint(node).reached)
			{
				CellPlan plan = plans[c];
				plan.junctions.RemoveAll(j => j.paved && (j.edge
					? cells.Surface.ToLocal(node.at, plan.ToWorld(j.points[0])).magnitude < radius
					: Touches(node, plan.ToWorld(j.points[0]))));
			}
		}

		/// The plots round a town's tile set back off its footprint with a corner splay, as a town keeps its junctions' corners
		/// open (Majeric, 2026-11-05: "A"), and off each way's ease onto it, which bends the way a little off its old line: each
		/// plot one reaches is cut along the side of it that leaves most of the plot, and one left too small goes (buildings
		/// follow the plots). How many were cut, and how many went
		private int Splay(Node node, out int gone)
		{
			(HashSet<int> _, Vector2[] octagon) = Footprint(node);
			List<Vector2[]> taken = new List<Vector2[]> { octagon };
			float reach = node.tile.Shape.Radius;
			foreach (KeyValuePair<Way, (int side, float ease)> arrival in node.arrivals)
			{
				Way way = arrival.Key;
				bool atA = way.nodeA == node;
				float trim = node.tile.Shape.Apothem + arrival.Value.ease;
				float half = (way.town ? way.copies[0].path.width / 2 + LayoutEdges.VergeWidth : Socket.Lane.HalfWidth) + EaseMargin;
				Vector3 facing = Quaternion.AngleAxis(arrival.Value.side * 45, cells.Surface.Up(node.at)) * node.forward;
				Vector2 socket = cells.Surface.ToLocal(node.at, node.at + facing * node.tile.Shape.Apothem);
				Vector2 leaves = cells.Surface.ToLocal(node.at, Junctions.AtNode(cells.Surface, atA ? way.a : way.b, atA ? way.b : way.a, trim, 0));
				Vector2 along = (leaves - socket).normalized, across = new Vector2(-along.y, along.x) * half;
				taken.Add(new[] { socket - across - along * EaseMargin, leaves - across + along * EaseMargin, leaves + across + along * EaseMargin, socket + across - along * EaseMargin });
				reach = Mathf.Max(reach, trim + half);
			}
			int cut = 0;
			gone = 0;
			foreach (int c in WorldGroundEdits.Reached(cells, node.at, node.at, reach + 1))
			{
				CellPlan plan = plans[c];
				for (int p = plan.plots.Count - 1; p >= 0; p--)
				{
					CellPlot plot = plan.plots[p];
					Vector2[] local = new Vector2[plot.corners.Length];
					for (int i = 0; i < local.Length; i++)
					{
						local[i] = cells.Surface.ToLocal(node.at, plan.ToWorld(plot.corners[i]));
					}
					float area = Area(new List<Vector2>(local));
					Vector2[] kept = local;
					foreach (Vector2[] shape in taken)
					{
						if (kept != null && Overlap(kept, shape))
						{
							kept = Off(kept, shape);
						}
					}
					if (kept == local)
					{
						continue;
					}
					if (kept == null || Area(new List<Vector2>(kept)) < Mathf.Max(SmallestPlot, area * KeptShare))
					{
						plan.plots.RemoveAt(p);
						gone++;
						continue;
					}
					Vector2[] corners = new Vector2[kept.Length];
					for (int i = 0; i < corners.Length; i++)
					{
						corners[i] = plan.ToLocal(cells.Surface.ToWorld(node.at, kept[i]));
					}
					plot.corners = corners;
					cut++;
				}
			}
			return cut;
		}

		/// A polygon cut back off a convex shape, along the side of the shape that leaves most of it; null if nothing's left
		private static Vector2[] Off(Vector2[] polygon, Vector2[] shape)
		{
			Vector2 middle = Vector2.zero;
			foreach (Vector2 corner in shape)
			{
				middle += corner / shape.Length;
			}
			List<Vector2> best = null;
			float most = 0;
			for (int s = 0; s < shape.Length; s++)
			{
				Vector2 from = shape[s], to = shape[(s + 1) % shape.Length];
				Vector2 outward = new Vector2(to.y - from.y, from.x - to.x).normalized;
				if (Vector2.Dot(outward, from - middle) < 0)
				{
					outward = -outward;
				}
				List<Vector2> kept = Beyond(polygon, from, outward);
				float area = Area(kept);
				if (area > most)
				{
					most = area;
					best = kept;
				}
			}
			return best != null && best.Count >= 3 ? best.ToArray() : null;
		}

		/// The part of a polygon on the outward side of a line (Sutherland and Hodgman's clip against one edge)
		private static List<Vector2> Beyond(Vector2[] polygon, Vector2 on, Vector2 outward)
		{
			List<Vector2> kept = new List<Vector2>();
			for (int i = 0; i < polygon.Length; i++)
			{
				Vector2 p = polygon[i], q = polygon[(i + 1) % polygon.Length];
				float dp = Vector2.Dot(p - on, outward), dq = Vector2.Dot(q - on, outward);
				if (dp >= 0)
				{
					kept.Add(p);
				}
				if (dp >= 0 != dq >= 0)
				{
					kept.Add(Vector2.Lerp(p, q, dp / (dp - dq)));
				}
			}
			return kept;
		}

		private static float Area(List<Vector2> polygon)
		{
			float sum = 0;
			for (int i = 0; i < polygon.Count; i++)
			{
				Vector2 p = polygon[i], q = polygon[(i + 1) % polygon.Count];
				sum += p.x * q.y - q.x * p.y;
			}
			return Mathf.Abs(sum) / 2;
		}

		/// Whether two polygons overlap: a corner of either inside the other, or their edges crossing
		private static bool Overlap(Vector2[] a, Vector2[] b)
		{
			if (System.Array.Exists(a, p => WorldStreets.Inside(b, p)) || System.Array.Exists(b, p => WorldStreets.Inside(a, p)))
			{
				return true;
			}
			for (int i = 0; i < a.Length; i++)
			{
				for (int j = 0; j < b.Length; j++)
				{
					if (Cross(a[i], a[(i + 1) % a.Length], b[j], b[(j + 1) % b.Length]))
					{
						return true;
					}
				}
			}
			return false;
		}

		private static bool Cross(Vector2 p1, Vector2 p2, Vector2 q1, Vector2 q2)
		{
			float Side(Vector2 a, Vector2 b, Vector2 c) => (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
			return Side(p1, p2, q1) * Side(p1, p2, q2) < 0 && Side(q1, q2, p1) * Side(q1, q2, p2) < 0;
		}

		/// Sets where a cut's end meets a socket: atStart for the end of the way coming to the cut, otherwise for the way
		/// leaving it
		private void Arrive(CellWayGap cut, Vector3 at, Vector3 forward, TileDefinition tile, int side, bool atStart)
		{
			Vector3 up = cells.Surface.Up(at);
			Vector3 facing = Quaternion.AngleAxis(side * 45, up) * forward;
			Vector3 socket = cells.Surface.At(cells.Surface.Foot(at + facing * tile.Shape.Apothem), cells.Surface.Level(at));
			if (atStart)
			{
				cut.socketA = socket;
				cut.facingA = facing;
				cut.hasA = true;
			}
			else
			{
				cut.socketB = socket;
				cut.facingB = facing;
				cut.hasB = true;
			}
		}

		/// How many of each province's lane nodes reach one of its settlements, today and with the tiles
		private void Connected(TilePicks picks)
		{
			foreach ((string label, bool tiled) in new[] { ("reach a settlement today", false), ("reach a settlement with tiles", true) })
			{
				Dictionary<Node, Node> parent = new Dictionary<Node, Node>();
				Node Find(Node x)
				{
					while (parent.TryGetValue(x, out Node p) && p != x)
					{
						x = p;
					}
					return x;
				}
				foreach (Way way in ways)
				{
					bool broken = way.items.Exists(i => i.laneKind == LaneCrossing.Refused);
					if (tiled)
					{
						broken = way.gone || way.lostA || way.lostB || way.items.Exists(i => i.kind == ItemKind.Refused);
					}
					if (broken)
					{
						continue;
					}
					Node a = Find(way.nodeA), b = Find(way.nodeB);
					if (a != b)
					{
						parent[a] = b;
					}
				}
				HashSet<Node> withTown = new HashSet<Node>();
				foreach (Node node in nodes.Values)
				{
					if (node.town)
					{
						withTown.Add(Find(node));
					}
				}
				foreach (Node node in nodes.Values)
				{
					if (Mine(node.region) && node.arms.Count > 0)
					{
						picks.Count(node.region, "nodes");
						if (withTown.Contains(Find(node)))
						{
							picks.Count(node.region, label);
						}
					}
				}
			}
		}
	}
}
