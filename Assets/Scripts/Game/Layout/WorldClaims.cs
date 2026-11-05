using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Layout
{
	/// What a claim is for
	public enum ClaimKind : byte
	{
		None,
		River,
		MainLine,
		BranchLine,
		Settlement,
		Lake,
		Landmark,
		AncientSite,
		Bridge,
		GradeCrossing,
		Confluence,
		Junction,
		Lane,
		Hedge,
		Wall,
		Fence,
		LaneCrossing,
		Station,
		Spring,

		/// A town's street, edge or terrace path and their junctions (in the cell plans, laid after the claims)
		TownPath,

		/// A settlement's building plot (in the cell plans)
		Plot,

		/// The space elevator's terrace and its pad
		ElevatorSite,

		/// A settlement's landing pad and its apron
		LandingPad,

		/// A railway tunnel's portal, its wall and its wings
		RailPortal,

		/// A join tile's footprint (docs/world-plan.md, "Paths and where they meet")
		JoinTile,

		/// A ring's walkways and the tram's stairs and bridges: the ground that stays the spine's, ways kept off it too
		Spine,
	}

	/// The claims layer's settings, tunable in the World Layout window
	[System.Serializable]
	public struct ClaimSettings
	{
		[Tooltip("A river's banks: the strip kept clear each side of the water (m), for towpaths and reeds")]
		[Range(0, 20)] public float RiverBank;

		[Tooltip("A railway's margin: the strip kept clear each side of its corridor (m), for fences and drains")]
		[Range(0, 20)] public float RailwayMargin;

		[Tooltip("The ground a landmark keeps round it (m)")]
		[Range(5, 100)] public float LandmarkRadius;

		[Tooltip("The ground an ancient site keeps round it (m)")]
		[Range(5, 100)] public float AncientRadius;

		[Tooltip("How finely each cell's usable ground is measured (m between samples)")]
		[Range(2, 20)] public float SampleSpacing;

		public static ClaimSettings Default => new ClaimSettings { RiverBank = 4, RailwayMargin = 3, LandmarkRadius = 20, AncientRadius = 30, SampleSpacing = 5 };
	}

	/// A claimed strip: a line through points (m, in the body's frame) with a width at each, plus a margin each side
	[System.Serializable]
	public class LineClaim
	{
		public ClaimKind kind;
		public Vector3[] points;
		public float[] widths;
		public float margin;

		/// How far the strip reaches from its centreline at a point along a segment
		public float HalfWidth(int segment, float along) => Mathf.Lerp(widths[segment], widths[segment + 1], along) / 2 + margin;
	}

	/// A claimed spot: a disc round a point
	[System.Serializable]
	public class SpotClaim
	{
		public ClaimKind kind;
		public Vector3 centre;
		public float radius;
	}

	/// The claims: the ground the layers have taken, so nothing later is placed on it (docs/world-plan.md: cells stay
	/// whole, every exclusion is a claim). Strips for rivers and railways (a line with its width and a margin each side),
	/// spots round landmarks and ancient sites, and whole cells for settlements and lakes. A cell's usable ground is the
	/// cell less the claims on it, measured by sampling it; a cell crossed by a river keeps a usable part each side. The
	/// shapes are the truth; each cell's image (its claims channel) is drawn from them when cells are laid out
	public class WorldClaims
	{
		/// What a lake's claim keeps past its water (m)
		public const float LakeMargin = 2;

		private const int Magic = 0x43575049; // "IWPC"
		private const int Version = 1;

		public readonly ClaimSettings Settings;
		public readonly LineClaim[] Lines;
		public readonly SpotClaim[] Spots;

		/// A whole cell's claim, or None
		public readonly ClaimKind[] WholeCell;

		/// Each cell's usable share, 0 .. 1
		public readonly float[] Usable;

		public WorldClaims(ClaimSettings settings, LineClaim[] lines, SpotClaim[] spots, ClaimKind[] wholeCell, float[] usable)
		{
			Settings = settings;
			Lines = lines;
			Spots = spots;
			WholeCell = wholeCell;
			Usable = usable;
		}

		public static WorldClaims Gather(WorldCells cells, WorldRivers rivers, WorldSettlements settlements, WorldRoutes routes, WorldSpecialPlaces special,
			ClaimSettings settings, WorldCorridors corridors = null, WorldLanes lanes = null, WorldGroundEdits edits = null, List<SpotClaim> reserved = null)
		{
			int count = cells.Count;
			List<LineClaim> lines = new List<LineClaim>();
			List<SpotClaim> spots = new List<SpotClaim>();

			// What holds its own ground whatever the cells say: the lakes' real water, the elevator's site, pads
			if (reserved != null)
			{
				spots.AddRange(reserved);
			}

			// With the curves and crossings shaped, the strips follow the curves and each crossing claims its ground
			if (corridors != null)
			{
				for (int k = 0; k < corridors.Corridors.Length; k++)
				{
					Corridor corridor = corridors.Corridors[k];
					if (edits != null && WorldCorridors.IsRailway(corridor.kind))
					{
						// The bed (with its margin) and the earthworks' sides, each as far as it goes: a strip with its middle moved
						// uphill, so a face reaching 100 m up a hill doesn't take 100 m of the valley too. Over a tunnel, nothing
						LineEdit edit = edits.Lines[k];
						float[] widths = new float[corridor.points.Length];
						Vector3[] points = new Vector3[widths.Length];
						for (int i = 0; i < widths.Length; i++)
						{
							widths[i] = 2 * edit.half[i] + edit.right[i] + edit.left[i];
							Vector3 moved = corridor.points[i] + WorldGroundEdits.Across(corridor.points, i) * ((edit.right[i] - edit.left[i]) / 2);
							points[i] = moved.normalized * corridor.points[i].magnitude;
						}
						lines.Add(new LineClaim { kind = corridor.kind, points = points, widths = widths, margin = 0 });
						continue;
					}
					lines.Add(new LineClaim
					{
						kind = corridor.kind, points = corridor.points, widths = corridor.widths,
						margin = corridor.kind == ClaimKind.River ? settings.RiverBank : settings.RailwayMargin,
					});
				}
				foreach (Node node in corridors.Nodes)
				{
					// A turnout stands on its lines' own strips
					if (node.kind == NodeKind.Turnout)
					{
						continue;
					}
					ClaimKind kind = node.kind switch
					{
						NodeKind.Bridge or NodeKind.Culvert or NodeKind.Aqueduct => ClaimKind.Bridge,
						NodeKind.GradeCrossing => ClaimKind.GradeCrossing,
						NodeKind.Junction => ClaimKind.Junction,
						NodeKind.Spring => ClaimKind.Spring,
						_ => ClaimKind.Confluence,
					};
					spots.Add(new SpotClaim { kind = kind, centre = node.centre, radius = node.radius });
				}
			}

			// Without them, straight strips: rivers from each river cell to the next one down, its width there and there
			for (int c = 0; c < count && corridors == null; c++)
			{
				if (rivers.IsRiver(c))
				{
					int next = rivers.Downstream[c];
					float nextWidth = rivers.IsRiver(next) ? rivers.Width(next) : rivers.Width(c);
					lines.Add(new LineClaim
					{
						kind = ClaimKind.River, points = new[] { cells.Seeds[c], cells.Seeds[next] }, widths = new[] { rivers.Width(c), nextWidth }, margin = settings.RiverBank,
					});
				}
			}

			// Railways: each line through its cells, its corridor's width all along
			if (routes != null && corridors == null)
			{
				foreach (Route route in routes.Routes)
				{
					Vector3[] points = new Vector3[route.cells.Length];
					float[] widths = new float[route.cells.Length];
					float width = route.main ? routes.Settings.MainWidth : routes.Settings.BranchWidth;
					for (int i = 0; i < points.Length; i++)
					{
						points[i] = cells.Seeds[route.cells[i]];
						widths[i] = width;
					}
					lines.Add(new LineClaim { kind = route.main ? ClaimKind.MainLine : ClaimKind.BranchLine, points = points, widths = widths, margin = settings.RailwayMargin });
				}
			}

			// Whole cells: the settlements fill theirs, a station its own; lakes cover theirs
			ClaimKind[] whole = new ClaimKind[count];
			for (int c = 0; c < count; c++)
			{
				whole[c] = settlements.SettlementOf[c] >= 0 ? ClaimKind.Settlement : rivers.Lake[c] >= 0 ? ClaimKind.Lake : ClaimKind.None;
			}
			if (routes != null)
			{
				foreach (int station in routes.Stations)
				{
					if (station >= 0)
					{
						whole[station] = ClaimKind.Station;
					}
				}
			}

			// Lanes and boundaries along the cell edges, and the lanes' crossings
			if (lanes != null)
			{
				foreach (CellEdge edge in lanes.Edges)
				{
					if (edge.kind == EdgeKind.None)
					{
						continue;
					}
					float width = lanes.WidthOf(edge.kind);
					ClaimKind kind = edge.kind switch
					{
						EdgeKind.Lane => ClaimKind.Lane,
						EdgeKind.Hedge => ClaimKind.Hedge,
						EdgeKind.Wall => ClaimKind.Wall,
						_ => ClaimKind.Fence,
					};
					// A lane runs between its ends' junctions, which may be merged ones (WorldLanes.Merged); one merged away keeps
					// its claim along the edge, inside the merged junction's patch
					bool moved = edge.kind == EdgeKind.Lane && !lanes.Collapsed(edge);
					Vector3 from = moved ? lanes.NodeAt(cells, edge.from) : cells.Corners[edge.from];
					Vector3 to = moved ? lanes.NodeAt(cells, edge.to) : cells.Corners[edge.to];
					lines.Add(new LineClaim { kind = kind, points = new[] { from, to }, widths = new[] { width, width }, margin = 0 });
				}
				foreach (LaneNode node in lanes.Nodes)
				{
					spots.Add(new SpotClaim { kind = ClaimKind.LaneCrossing, centre = node.centre, radius = lanes.Settings.CrossingRadius });
				}
			}

			// Spots: the landmarks and ancient sites outside the settlements (heroes stand in their settlement's cells)
			if (special != null)
			{
				foreach (SpecialPlace place in special.Places)
				{
					if (WorldSpecialPlaces.IsHero(place.kind))
					{
						continue;
					}
					bool ancient = WorldSpecialPlaces.IsAncient(place.kind);
					spots.Add(new SpotClaim
					{
						kind = ancient ? ClaimKind.AncientSite : ClaimKind.Landmark, centre = cells.Seeds[place.cell], radius = ancient ? settings.AncientRadius : settings.LandmarkRadius,
					});
				}
			}

			WorldClaims claims = new WorldClaims(settings, lines.ToArray(), spots.ToArray(), whole, new float[count]);
			claims.MeasureUsable(cells);
			return claims;
		}

		/// Every strip's segments, numbered across all the strips: segment i is segment segmentAt[i] of line lineOf[i]
		private int[] lineOf;
		private int[] segmentAt;

		private void NumberSegments()
		{
			if (lineOf != null)
			{
				return;
			}
			List<int> lines = new List<int>();
			List<int> segments = new List<int>();
			for (int l = 0; l < Lines.Length; l++)
			{
				for (int s = 0; s < Lines[l].points.Length - 1; s++)
				{
					lines.Add(l);
					segments.Add(s);
				}
			}
			lineOf = lines.ToArray();
			segmentAt = segments.ToArray();
		}

		/// The claim covering a point, or None: whole cells first, then strips, then spots (for drawing and sampling).
		/// The strip candidates are numbered segments (from Candidates), so only the few near the point are tried
		public ClaimKind ClaimAt(Vector3 point, int cell, List<int> segmentCandidates, List<int> spotCandidates)
		{
			if (WholeCell[cell] != ClaimKind.None)
			{
				return WholeCell[cell];
			}
			return StripAt(point, segmentCandidates, spotCandidates, true);
		}

		/// The strip or spot covering a point, or None, whatever its cell is; lanes, hedges, walls, fences and their
		/// crossings only when asked for
		public ClaimKind StripAt(Vector3 point, List<int> segmentCandidates, List<int> spotCandidates, bool lanes)
		{
			NumberSegments();
			foreach (int i in segmentCandidates)
			{
				LineClaim line = Lines[lineOf[i]];
				if (!lanes && IsLaneWork(line.kind))
				{
					continue;
				}
				int s = segmentAt[i];
				Vector3 a = line.points[s];
				Vector3 ab = line.points[s + 1] - a;
				float along = Mathf.Clamp01(Vector3.Dot(point - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
				if ((a + ab * along - point).sqrMagnitude <= Sqr(line.HalfWidth(s, along)))
				{
					return line.kind;
				}
			}
			foreach (int s in spotCandidates)
			{
				if (!lanes && IsLaneWork(Spots[s].kind))
				{
					continue;
				}
				if ((Spots[s].centre - point).sqrMagnitude <= Sqr(Spots[s].radius))
				{
					return Spots[s].kind;
				}
			}
			return ClaimKind.None;
		}

		/// Whether anything covering a point keeps this occupant off it (ClaimRules): the cell's whole claim (cell -1:
		/// none), then every strip, core or margin, and every spot covering it, lanes and their work only when asked
		/// for. Not first come, first served: each claim covering the point is asked. Allocates nothing
		public bool Allows(Vector3 point, int cell, Occupant who, ClaimRules rules, List<int> segmentCandidates, List<int> spotCandidates, bool lanes = true)
		{
			NumberSegments();
			if (cell >= 0 && WholeCell[cell] != ClaimKind.None && rules.Excludes(WholeCell[cell], false, who))
			{
				return false;
			}
			foreach (int i in segmentCandidates)
			{
				LineClaim line = Lines[lineOf[i]];
				if (!lanes && IsLaneWork(line.kind))
				{
					continue;
				}
				Occupant core = rules.Excluded(line.kind, false);
				Occupant margin = rules.Excluded(line.kind, true);
				if (((core | margin) & who) == 0)
				{
					continue;
				}
				int s = segmentAt[i];
				Vector3 a = line.points[s];
				Vector3 ab = line.points[s + 1] - a;
				float along = Mathf.Clamp01(Vector3.Dot(point - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
				float distance = (a + ab * along - point).magnitude;
				float half = Mathf.Lerp(line.widths[s], line.widths[s + 1], along) / 2;
				if (distance <= half && (core & who) != 0 || distance > half && distance <= half + line.margin && (margin & who) != 0)
				{
					return false;
				}
			}
			foreach (int s in spotCandidates)
			{
				if (!lanes && IsLaneWork(Spots[s].kind))
				{
					continue;
				}
				if ((Spots[s].centre - point).sqrMagnitude <= Sqr(Spots[s].radius) && rules.Excludes(Spots[s].kind, false, who))
				{
					return false;
				}
			}
			return true;
		}

		private static float Sqr(float x) => x * x;

		/// How finely a way is tested against the strips that keep ways off (m), and the shortest piece left worth laying (m)
		private const float WayStep = 0.5f, ShortestWay = 4;

		/// The pieces of a way from a to b, this far either side of its line, clear of every strip that keeps ways off: the way
		/// itself where none reaches it, as ever on a planet, whose ways cross what they meet
		public List<(Vector3 from, Vector3 to)> WayPieces(Vector3 a, Vector3 b, float half, ClaimRules rules, List<int> segmentCandidates)
		{
			NumberSegments();
			List<int> keeping = segmentCandidates.FindAll(i => rules.Excludes(Lines[lineOf[i]].kind, false, Occupant.Way));
			List<(Vector3, Vector3)> pieces = new List<(Vector3, Vector3)>();
			if (keeping.Count == 0)
			{
				pieces.Add((a, b));
				return pieces;
			}
			int steps = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(a, b) / WayStep));
			int from = -1;
			for (int k = 0; k <= steps + 1; k++)
			{
				bool clear = k <= steps && !Reaches(Vector3.Lerp(a, b, k / (float)steps), half, keeping);
				if (clear && from < 0)
				{
					from = k;
				}
				else if (!clear && from >= 0)
				{
					// (a piece reaching the way's end ends on it exactly, not a lerp's rounding off it: ways meet at nodes keyed to the
					// centimetre, CellPackBaker.NodeKey)
					Vector3 start = from == 0 ? a : Vector3.Lerp(a, b, from / (float)steps);
					Vector3 end = k - 1 == steps ? b : Vector3.Lerp(a, b, (k - 1) / (float)steps);
					if (Vector3.Distance(start, end) >= ShortestWay)
					{
						pieces.Add((start, end));
					}
					from = -1;
				}
			}
			return pieces;
		}

		/// A numbered segment's strip, and which of its segments it is (Candidates' numbering)
		public LineClaim SegmentOf(int i, out int segment)
		{
			NumberSegments();
			segment = segmentAt[i];
			return Lines[lineOf[i]];
		}

		/// Whether a point is within this far of any of these strips
		private bool Reaches(Vector3 point, float half, List<int> segments)
		{
			foreach (int i in segments)
			{
				LineClaim line = Lines[lineOf[i]];
				int s = segmentAt[i];
				Vector3 a = line.points[s];
				Vector3 ab = line.points[s + 1] - a;
				float along = Mathf.Clamp01(Vector3.Dot(point - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
				if ((a + ab * along - point).sqrMagnitude < Sqr(line.HalfWidth(s, along) + half))
				{
					return true;
				}
			}
			return false;
		}

		/// Lanes, hedges, walls, fences and the lanes' crossings: the claims along the cell edges
		public static bool IsLaneWork(ClaimKind kind) => kind >= ClaimKind.Lane && kind <= ClaimKind.LaneCrossing;

		/// Which strip segments (numbered across all strips) and spots might reach each cell: those touching it or its
		/// neighbours
		public void Candidates(WorldCells cells, out List<int>[] lineCandidates, out List<int>[] spotCandidates)
		{
			NumberSegments();
			int count = cells.Count;
			lineCandidates = new List<int>[count];
			spotCandidates = new List<int>[count];
			List<int>[] lines = lineCandidates;
			List<int>[] spots = spotCandidates;
			void Add(List<int>[] lists, int cell, int claim)
			{
				List<int> list = lists[cell] ??= new List<int>();
				if (list.Count == 0 || list[list.Count - 1] != claim)
				{
					list.Add(claim);
				}
			}
			void Around(List<int>[] lists, int cell, int claim)
			{
				Add(lists, cell, claim);
				for (int k = 0; k < cells.CornerCount(cell); k++)
				{
					Add(lists, cells.Neighbour(cell, k), claim);
				}
			}
			for (int i = 0; i < lineOf.Length; i++)
			{
				LineClaim line = Lines[lineOf[i]];
				int s = segmentAt[i];
				// A wide strip (a railway's earthworks) reaches cells beyond its ends' neighbours: its sides too
				float half = Mathf.Max(line.HalfWidth(s, 0), line.HalfWidth(s, 1));
				if (half > 10)
				{
					foreach (int c in WorldGroundEdits.Reached(cells, line.points[s], line.points[s + 1], half))
					{
						Around(lines, c, i);
					}
					continue;
				}
				Around(lines, cells.CellAt(line.points[s]), i);
				Around(lines, cells.CellAt(line.points[s + 1]), i);
			}
			for (int s = 0; s < Spots.Length; s++)
			{
				Around(spots, cells.CellAt(Spots[s].centre), s);
				foreach (int c in CellsReaching(cells, Spots[s]))
				{
					Around(spots, c, s);
				}
			}
			for (int c = 0; c < count; c++)
			{
				if (lines[c] != null)
				{
					lines[c] = new List<int>(new HashSet<int>(lines[c]));
				}
			}
		}

		/// The cells a big spot (the elevator's site) covers, which its middle and its edges alone would miss; none for a
		/// small one
		public static List<int> CellsReaching(WorldCells cells, SpotClaim spot)
		{
			List<int> reached = new List<int>();
			if (spot.radius < BigSpot)
			{
				return reached;
			}
			for (int c = 0; c < cells.Count; c++)
			{
				if ((cells.Seeds[c] - spot.centre).sqrMagnitude < (spot.radius + CellReach) * (spot.radius + CellReach))
				{
					reached.Add(c);
				}
			}
			return reached;
		}

		private const float BigSpot = 60, CellReach = 250;

		/// Each cell's usable share: the samples over it, on a grid in its tangent plane, not under a claim
		private void MeasureUsable(WorldCells cells)
		{
			Candidates(cells, out List<int>[] lineCandidates, out List<int>[] spotCandidates);
			List<int> none = new List<int>();
			float spacing = Settings.SampleSpacing;
			System.Threading.Tasks.Parallel.For(0, cells.Count, c =>
			{
				if (WholeCell[c] != ClaimKind.None)
				{
					Usable[c] = 0;
					return;
				}
				List<int> lines = lineCandidates[c] ?? none;
				List<int> spots = spotCandidates[c] ?? none;
				if (lines.Count == 0 && spots.Count == 0)
				{
					Usable[c] = 1;
					return;
				}
				int inside = 0;
				int claimed = 0;
				foreach (Vector3 point in Samples(cells, c, spacing))
				{
					inside++;
					claimed += ClaimAt(point, c, lines, spots) != ClaimKind.None ? 1 : 0;
				}
				Usable[c] = inside > 0 ? 1 - claimed / (float)inside : 1;
			});
		}

		/// Points over a cell on a grid in its tangent plane (inside its corners), lifted back to its sphere
		public static IEnumerable<Vector3> Samples(WorldCells cells, int cell, float spacing)
		{
			Vector3 seed = cells.Seeds[cell];
			ISurface surface = cells.Surface;
			int corners = cells.CornerCount(cell);
			Vector2[] polygon = new Vector2[corners];
			float reach = 0;
			for (int k = 0; k < corners; k++)
			{
				polygon[k] = Tangent(surface, seed, cells.Corner(cell, k));
				reach = Mathf.Max(reach, polygon[k].magnitude);
			}
			int steps = Mathf.CeilToInt(reach / spacing);
			for (int y = -steps; y <= steps; y++)
			{
				for (int x = -steps; x <= steps; x++)
				{
					Vector2 p = new Vector2((x + 0.5f) * spacing, (y + 0.5f) * spacing);
					if (Inside(polygon, p))
					{
						yield return surface.ToWorld(seed, p);
					}
				}
			}
		}

		/// A point in a seed's frame as it stands, without projecting it onto the frame's plane first
		private static Vector2 Tangent(ISurface surface, Vector3 seed, Vector3 point)
		{
			surface.Frame(seed, out Vector3 east, out Vector3 north);
			Vector3 d = point - seed;
			return new Vector2(Vector3.Dot(d, east), Vector3.Dot(d, north));
		}

		/// Whether a point is inside a convex polygon whose corners go round one way
		private static bool Inside(Vector2[] polygon, Vector2 p)
		{
			int sign = 0;
			for (int k = 0; k < polygon.Length; k++)
			{
				Vector2 a = polygon[k];
				Vector2 b = polygon[(k + 1) % polygon.Length];
				float cross = (b.x - a.x) * (p.y - a.y) - (b.y - a.y) * (p.x - a.x);
				int s = cross > 0 ? 1 : cross < 0 ? -1 : 0;
				if (s != 0)
				{
					if (sign != 0 && s != sign)
					{
						return false;
					}
					sign = s;
				}
			}
			return true;
		}

		public byte[] ToBytes()
		{
			using MemoryStream stream = new MemoryStream();
			using BinaryWriter writer = new BinaryWriter(stream);
			writer.Write(Magic);
			writer.Write(Version);
			writer.Write(JsonUtility.ToJson(Settings));
			writer.Write(Lines.Length);
			foreach (LineClaim line in Lines)
			{
				writer.Write((byte)line.kind);
				writer.Write(line.margin);
				writer.Write(line.points.Length);
				for (int i = 0; i < line.points.Length; i++)
				{
					writer.Write(line.points[i].x);
					writer.Write(line.points[i].y);
					writer.Write(line.points[i].z);
					writer.Write(line.widths[i]);
				}
			}
			writer.Write(Spots.Length);
			foreach (SpotClaim spot in Spots)
			{
				writer.Write((byte)spot.kind);
				writer.Write(spot.centre.x);
				writer.Write(spot.centre.y);
				writer.Write(spot.centre.z);
				writer.Write(spot.radius);
			}
			writer.Write(WholeCell.Length);
			for (int c = 0; c < WholeCell.Length; c++)
			{
				writer.Write((byte)WholeCell[c]);
				writer.Write(Usable[c]);
			}
			writer.Flush();
			return stream.ToArray();
		}

		public static WorldClaims FromBytes(byte[] bytes)
		{
			using MemoryStream stream = new MemoryStream(bytes);
			using BinaryReader reader = new BinaryReader(stream);
			if (reader.ReadInt32() != Magic)
			{
				throw new InvalidDataException("not a world claims file");
			}
			int version = reader.ReadInt32();
			if (version != Version)
			{
				throw new InvalidDataException($"world claims version {version}, expected {Version}: gather them again");
			}
			ClaimSettings settings = JsonUtility.FromJson<ClaimSettings>(reader.ReadString());
			LineClaim[] lines = new LineClaim[reader.ReadInt32()];
			for (int l = 0; l < lines.Length; l++)
			{
				LineClaim line = new LineClaim { kind = (ClaimKind)reader.ReadByte(), margin = reader.ReadSingle() };
				int n = reader.ReadInt32();
				line.points = new Vector3[n];
				line.widths = new float[n];
				for (int i = 0; i < n; i++)
				{
					line.points[i] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
					line.widths[i] = reader.ReadSingle();
				}
				lines[l] = line;
			}
			SpotClaim[] spots = new SpotClaim[reader.ReadInt32()];
			for (int s = 0; s < spots.Length; s++)
			{
				spots[s] = new SpotClaim { kind = (ClaimKind)reader.ReadByte(), centre = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle()), radius = reader.ReadSingle() };
			}
			int count = reader.ReadInt32();
			ClaimKind[] whole = new ClaimKind[count];
			float[] usable = new float[count];
			for (int c = 0; c < count; c++)
			{
				whole[c] = (ClaimKind)reader.ReadByte();
				usable[c] = reader.ReadSingle();
			}
			return new WorldClaims(settings, lines, spots, whole, usable);
		}
	}
}
