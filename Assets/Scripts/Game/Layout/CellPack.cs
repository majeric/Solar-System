using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Layout
{
	/// A strip's piece within one cell: its kind and its points in the cell's own frame, with the width (and for
	/// railways the track's height, NaN otherwise) at each
	public class CellPiece
	{
		public ClaimKind kind;
		public Vector2[] points;
		public float[] widths;
		public float[] track;
		public float margin;

		/// Its first point's number along the whole corridor
		public int firstPoint;

		/// The ground edit along it: the bed's or channel's half width, the sides beyond, the height set (NaN: none)
		public float[] editHalf;
		public float[] editSides;
		public float[] editHeight;

		/// A railway's earthworks on each side of it in the plan's frame: over is to the left going along it, under to the right
		/// (sides is the further of them; on a river, or from an older pack, the same both ways)
		public float[] editOver;
		public float[] editUnder;

		/// How high the ground may stand under a structure (NaN: no limit: LineEdit.ceiling)
		public float[] editCeiling;

		/// A railway's points in a bore (WorldTunnels); null off the railways
		public bool[] bore;
	}

	/// A railway portal reaching a cell (WorldTunnels), in the cell's frame: its face's foot, the way into the hill, the
	/// bed there and the cutting's reach. The cell it stands in builds it; the others have it for its ground
	public class CellPortal
	{
		public Vector2 centre;
		public Vector2 forward;
		public float bed;
		public float sides;
		public float radius;
		public bool own;
	}

	/// A turnout, where a railway leaves another, in the cell it stands in's frame: its toe, the way the lines go from it,
	/// the track's height, the side its leg leaves on and the leg's radius
	public class CellTurnout
	{
		public Vector2 centre;
		public Vector2 along;
		public float level;
		public int side;
		public float radius;
	}

	/// A spot within one cell: a crossing, a landmark or an ancient site, in the cell's frame
	public class CellSpot
	{
		public ClaimKind kind;
		public Vector2 centre;
		public float radius;

		/// A pad's level (m), or NaN where the spot levels nothing
		public float level = float.NaN;
	}

	/// A path inside a settlement reaching one cell, in the cell's frame
	public class CellPath
	{
		public PathKind kind;
		public Vector2 a;
		public Vector2 b;
		public float width;

		/// Where the way's paving starts at each end (m in from a, m back from b; Junctions): short of a node where it
		/// meets other ways, past one where it ends
		public float trimA, trimB;

		/// Where its verges start at each end, the side to its left (looking from a to b) first, then its right
		public Vector2 vergeA, vergeB;

		/// Where a join tile takes it at each end (TilePicker): the tile's socket on the planet's base surface and which way it
		/// faces; the way eases round from its trim onto it. False where it meets no tile there
		public bool hasA, hasB;

		public Vector3 socketA, facingA, socketB, facingB;
	}

	/// A patch where ways meet, in the cell's frame: the node, then its outline round it (anticlockwise), to be fanned
	/// from the node; paved where town ways meet, a lane's earth where lanes do
	public class CellJunction
	{
		public bool paved;
		public Vector2[] points;

		/// A town patch's leading way, whose look it takes; with edge, the way whose edge (a kerb or a planted verge) fills the
		/// corner where two ways' edges meet outside the patch (CellPackBaker.TownJunctions)
		public PathKind kind;
		public bool edge;
	}

	/// Where a lane crosses a river or a railway, on one of the cell's edges (by the lower-numbered of its two cells):
	/// what it is (LaneCrossing), its middle, which way the lane runs, and how far along the lane what it crosses
	/// reaches (m: a river's channel and banks, a railway's bed and the slopes of its cutting or bank)
	public class CellCrossing
	{
		public LaneCrossing kind;
		public int edge;
		public Vector2 centre;
		public Vector2 along;
		public float span;
	}

	/// A join tile (docs/world-plan.md, "Paths and where they meet"): which of the kit's (TileKit.All), where and how it's turned on the planet's base
	/// surface, the height of its ground (m), and how far round it its claim reaches (m). In every cell its claim
	/// reaches; the cell it stands in builds it
	public class CellTile
	{
		public byte kind;
		public Vector3 at;
		public Vector3 forward;
		public float level;
		public float clear;
		public bool own;

		/// The ways it meets, packed a side at a time (Socket.PackArms); nought: the tile's own sockets
		public int arms;

		/// A ford's causeway: how far it lies under the tile's level (m, TileKit.FordDepth); nought on every other tile
		public float depth;

		public CellTile CopyFor(bool owner) => new CellTile { kind = kind, at = at, forward = forward, level = level, clear = clear, own = owner, arms = arms, depth = depth };
	}

	/// A stretch taken out of a lane by the tiles, m along it from its first node as Junctions works them: the lane stops
	/// at start, easing round to a socket if it has one, and starts again at end, from a socket if it has one. Sockets are
	/// on the planet's base surface; their facings point out of the tile
	public class CellWayGap
	{
		public byte edge;
		public float start, end;
		public bool hasA, hasB;
		public Vector3 socketA, facingA, socketB, facingB;
	}

	/// One of a settled cell's plots, in the cell's frame, with the ring of the settlement it lies in
	public class CellPlot
	{
		public int ring;
		public Vector2[] corners;
	}

	/// One of a terraced cell's benches, in the cell's frame, with its level (m)
	public class CellBench
	{
		public float level;
		public Vector2[] corners;
	}

	/// A special place within one cell, in the cell's frame
	public class CellSpecial
	{
		public SpecialKind kind;
		public Vector2 at;
	}

	/// Everything planned for one cell, standing alone: its outline and what runs along each edge, what it is, and the
	/// pieces of every layer that reach into it, all in its own frame (metres east and north of its seed, on the plane
	/// touching the planet there). The ground's height comes from the world heights, never copied here. Every cell is
	/// predefined (Majeric, 2026-10-25); the builder and streamer only read these
	public class CellPlan
	{
		public int cell;
		public Vector3 seed;
		public Vector2[] corners;
		public int[] neighbours;
		public EdgeKind[] edges;
		public LandUse use;
		public Cover cover;
		public CellKind shore;
		public HumbleAbode.ClimateBand band;
		public float wetness;
		public float usable;
		public int region;
		public int settlement;
		public int ring;

		/// A settled cell's terrace step (m), or 0
		public float terraceStep;

		/// Whether the cell is its settlement's railway station
		public bool station;

		/// Its settlement's outline near it, as pairs of points, for fading the terraces at the edge
		public List<Vector2> outline = new List<Vector2>();

		public List<CellPiece> pieces = new List<CellPiece>();
		public List<CellSpot> spots = new List<CellSpot>();
		public List<CellSpecial> specials = new List<CellSpecial>();
		public List<CellPath> paths = new List<CellPath>();
		public List<CellPlot> plots = new List<CellPlot>();
		public List<CellBench> benches = new List<CellBench>();

		/// The lanes' width (m), for the builder to keep the borders off the path
		public float laneWidth;

		/// The least sine a way may meet a river or the rails at (LaneSettings.SquareWithin): past it, the way stops short
		public float squareSine;

		/// This cell's side of each edge (in the corners' order): what lines it and where (LaneSides)
		public EdgeSide[] sides;

		/// Trees and signposts where lanes meet, that this cell owns
		public List<CellFeature> features = new List<CellFeature>();

		/// Where each edge's lane path starts and ends (m from its first corner, m back from its next; Junctions): short of
		/// a corner where lanes meet, past it where a lane ends. Null in plans made before junctions
		public Vector2[] laneEnds;

		/// Where the ways at each corner meet: the corner itself, or the junction it was merged into with a close
		/// neighbour (WorldLanes.Merged). A lane runs from its edge's first node to its next. Null: the corners
		public Vector2[] nodes;

		/// The node at corner k (NodeAt)
		public Vector2 NodeAt(int k) => nodes != null ? nodes[k] : corners[k];

		/// The patches where lanes or town ways meet, at the nodes this cell owns
		public List<CellJunction> junctions = new List<CellJunction>();

		/// Where this cell's lanes cross rivers and railways
		public List<CellCrossing> crossings = new List<CellCrossing>();

		/// The railway portals reaching this cell
		public List<CellPortal> portals = new List<CellPortal>();

		/// The turnouts standing in this cell
		public List<CellTurnout> turnouts = new List<CellTurnout>();

		/// The join tiles reaching this cell
		public List<CellTile> tiles = new List<CellTile>();

		/// What the tiles take out of the lanes this cell lays
		public List<CellWayGap> wayGaps = new List<CellWayGap>();

		/// A farmed cell's parcels, borders and yards: worked out as the game reads the cell, so not in the file
		public FarmPlan farm;

		/// The shape this plan stands on, which gives its frame. Not in the pack: the reader sets it
		public ISurface surface = SphereSurface.Instance;

		/// A point of the body into this cell's frame
		public Vector2 ToLocal(Vector3 point) => surface.ToLocal(seed, point);

		/// A point's height in this cell once the edits are made, from the natural ground there: worked out from this plan
		/// alone, the same as the whole world's edits give
		public float EditedHeight(Vector2 local, float ground, GroundEditSettings settings)
		{
			List<LineEdit> lines = new List<LineEdit>();
			foreach (CellPiece piece in pieces)
			{
				if (piece.editHeight == null)
				{
					continue;
				}
				LineEdit line = new LineEdit
				{
					railway = WorldCorridors.IsRailway(piece.kind), points = new Vector3[piece.points.Length], half = piece.editHalf, sides = piece.editSides, height = piece.editHeight, ceiling = piece.editCeiling,
					right = piece.editUnder, left = piece.editOver,
				};
				for (int i = 0; i < piece.points.Length; i++)
				{
					line.points[i] = ToWorld(piece.points[i]);
				}
				lines.Add(line);
			}
			List<PadEdit> pads = new List<PadEdit>();
			foreach (CellSpot spot in spots)
			{
				if (!float.IsNaN(spot.level))
				{
					pads.Add(new PadEdit { centre = ToWorld(spot.centre), radius = spot.radius, height = spot.level });
				}
			}
			foreach (CellPortal portal in portals)
			{
				pads.Add(PortalEdit(portal));
			}
			Vector3 point = ToWorld(local);
			float level = WorldStreets.BenchGround(benches.ConvertAll(bench => (bench.corners, bench.level)), local, ground, settings.SideSlope);
			return WorldGroundEdits.Edited(point, ground, level, float.IsNaN(level) ? 0 : 1, lines, pads, settings.PadFlat, settings.SideSlope);
		}

		/// A portal as the ground edit it is
		public PadEdit PortalEdit(CellPortal portal)
		{
			Vector3 centre = ToWorld(portal.centre);
			return new PadEdit
			{
				portal = true, centre = centre, forward = Vector3.ProjectOnPlane(ToWorld(portal.centre + portal.forward * 10) - centre, surface.Up(centre)).normalized, height = portal.bed,
				sides = portal.sides, radius = portal.radius,
			};
		}

		/// A point in this cell's frame back onto the base surface
		public Vector3 ToWorld(Vector2 local) => surface.ToWorld(seed, local);

		public void Write(BinaryWriter writer)
		{
			writer.Write(cell);
			WriteVector(writer, seed);
			writer.Write((byte)corners.Length);
			for (int k = 0; k < corners.Length; k++)
			{
				writer.Write(corners[k].x);
				writer.Write(corners[k].y);
				writer.Write(neighbours[k]);
				writer.Write((byte)edges[k]);
			}
			writer.Write((byte)use);
			writer.Write((byte)cover);
			writer.Write((byte)shore);
			writer.Write((byte)band);
			writer.Write(wetness);
			writer.Write(usable);
			writer.Write(region);
			writer.Write(settlement);
			writer.Write(ring);
			writer.Write(terraceStep);
			writer.Write(station);
			writer.Write(outline.Count);
			foreach (Vector2 p in outline)
			{
				writer.Write(p.x);
				writer.Write(p.y);
			}
			writer.Write(pieces.Count);
			foreach (CellPiece piece in pieces)
			{
				writer.Write((byte)piece.kind);
				writer.Write(piece.margin);
				writer.Write(piece.track != null);
				writer.Write(piece.firstPoint);
				writer.Write(piece.editHeight != null);
				writer.Write(piece.bore != null);
				writer.Write(piece.points.Length);
				for (int i = 0; i < piece.points.Length; i++)
				{
					writer.Write(piece.points[i].x);
					writer.Write(piece.points[i].y);
					writer.Write(piece.widths[i]);
					if (piece.track != null)
					{
						writer.Write(piece.track[i]);
					}
					if (piece.editHeight != null)
					{
						writer.Write(piece.editHalf[i]);
						writer.Write(piece.editSides[i]);
						writer.Write(piece.editHeight[i]);
						writer.Write(piece.editCeiling != null ? piece.editCeiling[i] : float.NaN);
						writer.Write(piece.editOver[i]);
						writer.Write(piece.editUnder[i]);
					}
					if (piece.bore != null)
					{
						writer.Write(piece.bore[i]);
					}
				}
			}
			writer.Write(spots.Count);
			foreach (CellSpot spot in spots)
			{
				writer.Write((byte)spot.kind);
				writer.Write(spot.centre.x);
				writer.Write(spot.centre.y);
				writer.Write(spot.radius);
				writer.Write(spot.level);
			}
			writer.Write(specials.Count);
			foreach (CellSpecial special in specials)
			{
				writer.Write((byte)special.kind);
				writer.Write(special.at.x);
				writer.Write(special.at.y);
			}
			writer.Write(paths.Count);
			foreach (CellPath path in paths)
			{
				writer.Write((byte)path.kind);
				writer.Write(path.a.x);
				writer.Write(path.a.y);
				writer.Write(path.b.x);
				writer.Write(path.b.y);
				writer.Write(path.width);
				writer.Write(path.trimA);
				writer.Write(path.trimB);
				writer.Write(path.vergeA.x);
				writer.Write(path.vergeA.y);
				writer.Write(path.vergeB.x);
				writer.Write(path.vergeB.y);
				writer.Write(path.hasA);
				if (path.hasA)
				{
					WriteVector(writer, path.socketA);
					WriteVector(writer, path.facingA);
				}
				writer.Write(path.hasB);
				if (path.hasB)
				{
					WriteVector(writer, path.socketB);
					WriteVector(writer, path.facingB);
				}
			}
			writer.Write(plots.Count);
			foreach (CellPlot plot in plots)
			{
				writer.Write(plot.ring);
				writer.Write(plot.corners.Length);
				foreach (Vector2 p in plot.corners)
				{
					writer.Write(p.x);
					writer.Write(p.y);
				}
			}
			writer.Write(benches.Count);
			foreach (CellBench bench in benches)
			{
				writer.Write(bench.level);
				writer.Write(bench.corners.Length);
				foreach (Vector2 p in bench.corners)
				{
					writer.Write(p.x);
					writer.Write(p.y);
				}
			}
			writer.Write(laneWidth);
			writer.Write(squareSine);
			writer.Write(portals.Count);
			foreach (CellPortal portal in portals)
			{
				writer.Write(portal.centre.x);
				writer.Write(portal.centre.y);
				writer.Write(portal.forward.x);
				writer.Write(portal.forward.y);
				writer.Write(portal.bed);
				writer.Write(portal.sides);
				writer.Write(portal.radius);
				writer.Write(portal.own);
			}
			writer.Write(turnouts.Count);
			foreach (CellTurnout turnout in turnouts)
			{
				writer.Write(turnout.centre.x);
				writer.Write(turnout.centre.y);
				writer.Write(turnout.along.x);
				writer.Write(turnout.along.y);
				writer.Write(turnout.level);
				writer.Write(turnout.side);
				writer.Write(turnout.radius);
			}
			for (int k = 0; k < corners.Length; k++)
			{
				EdgeSide side = sides != null && sides[k] != null ? sides[k] : new EdgeSide();
				writer.Write((byte)side.kind);
				writer.Write((byte)side.runs.Count);
				foreach (Vector2 run in side.runs)
				{
					writer.Write(run.x);
					writer.Write(run.y);
				}
			}
			writer.Write(features.Count);
			foreach (CellFeature feature in features)
			{
				writer.Write((byte)feature.kind);
				writer.Write(feature.at.x);
				writer.Write(feature.at.y);
				writer.Write(feature.species);
				writer.Write(feature.facing);
			}
			for (int k = 0; k < corners.Length; k++)
			{
				Vector2 ends = laneEnds != null ? laneEnds[k] : Vector2.zero;
				writer.Write(ends.x);
				writer.Write(ends.y);
			}
			// (only the corners whose node moved)
			for (int k = 0; k < corners.Length; k++)
			{
				bool moved = nodes != null && nodes[k] != corners[k];
				writer.Write(moved);
				if (moved)
				{
					writer.Write(nodes[k].x);
					writer.Write(nodes[k].y);
				}
			}
			writer.Write(junctions.Count);
			foreach (CellJunction junction in junctions)
			{
				writer.Write(junction.paved);
				writer.Write((byte)junction.kind);
				writer.Write(junction.edge);
				writer.Write(junction.points.Length);
				foreach (Vector2 p in junction.points)
				{
					writer.Write(p.x);
					writer.Write(p.y);
				}
			}
			writer.Write(crossings.Count);
			foreach (CellCrossing crossing in crossings)
			{
				writer.Write((byte)crossing.kind);
				writer.Write((byte)crossing.edge);
				writer.Write(crossing.centre.x);
				writer.Write(crossing.centre.y);
				writer.Write(crossing.along.x);
				writer.Write(crossing.along.y);
				writer.Write(crossing.span);
			}
			writer.Write(tiles.Count);
			foreach (CellTile tile in tiles)
			{
				writer.Write(tile.kind);
				WriteVector(writer, tile.at);
				WriteVector(writer, tile.forward);
				writer.Write(tile.level);
				writer.Write(tile.clear);
				writer.Write(tile.own);
				writer.Write(tile.arms);
				writer.Write(tile.depth);
			}
			writer.Write(wayGaps.Count);
			foreach (CellWayGap gap in wayGaps)
			{
				writer.Write(gap.edge);
				writer.Write(gap.start);
				writer.Write(gap.end);
				writer.Write(gap.hasA);
				writer.Write(gap.hasB);
				WriteVector(writer, gap.socketA);
				WriteVector(writer, gap.facingA);
				WriteVector(writer, gap.socketB);
				WriteVector(writer, gap.facingB);
			}
		}

		public static CellPlan Read(BinaryReader reader, int version = CellPack.Version)
		{
			bool twoSided = version >= CellPack.TwoSidedFrom;
			CellPlan plan = new CellPlan { cell = reader.ReadInt32(), seed = ReadVector(reader) };
			int corners = reader.ReadByte();
			plan.corners = new Vector2[corners];
			plan.neighbours = new int[corners];
			plan.edges = new EdgeKind[corners];
			for (int k = 0; k < corners; k++)
			{
				plan.corners[k] = new Vector2(reader.ReadSingle(), reader.ReadSingle());
				plan.neighbours[k] = reader.ReadInt32();
				plan.edges[k] = (EdgeKind)reader.ReadByte();
			}
			plan.use = (LandUse)reader.ReadByte();
			plan.cover = (Cover)reader.ReadByte();
			plan.shore = (CellKind)reader.ReadByte();
			plan.band = (HumbleAbode.ClimateBand)reader.ReadByte();
			plan.wetness = reader.ReadSingle();
			plan.usable = reader.ReadSingle();
			plan.region = reader.ReadInt32();
			plan.settlement = reader.ReadInt32();
			plan.ring = reader.ReadInt32();
			plan.terraceStep = reader.ReadSingle();
			plan.station = reader.ReadBoolean();
			int outline = reader.ReadInt32();
			for (int i = 0; i < outline; i++)
			{
				plan.outline.Add(new Vector2(reader.ReadSingle(), reader.ReadSingle()));
			}
			int pieces = reader.ReadInt32();
			for (int p = 0; p < pieces; p++)
			{
				CellPiece piece = new CellPiece { kind = (ClaimKind)reader.ReadByte(), margin = reader.ReadSingle() };
				bool track = reader.ReadBoolean();
				piece.firstPoint = reader.ReadInt32();
				bool edit = reader.ReadBoolean();
				bool bore = reader.ReadBoolean();
				int n = reader.ReadInt32();
				piece.points = new Vector2[n];
				piece.widths = new float[n];
				piece.track = track ? new float[n] : null;
				piece.bore = bore ? new bool[n] : null;
				if (edit)
				{
					piece.editHalf = new float[n];
					piece.editSides = new float[n];
					piece.editHeight = new float[n];
					piece.editCeiling = new float[n];
					piece.editOver = twoSided ? new float[n] : piece.editSides;
					piece.editUnder = twoSided ? new float[n] : piece.editSides;
				}
				for (int i = 0; i < n; i++)
				{
					piece.points[i] = new Vector2(reader.ReadSingle(), reader.ReadSingle());
					piece.widths[i] = reader.ReadSingle();
					if (track)
					{
						piece.track[i] = reader.ReadSingle();
					}
					if (edit)
					{
						piece.editHalf[i] = reader.ReadSingle();
						piece.editSides[i] = reader.ReadSingle();
						piece.editHeight[i] = reader.ReadSingle();
						piece.editCeiling[i] = reader.ReadSingle();
						if (twoSided)
						{
							piece.editOver[i] = reader.ReadSingle();
							piece.editUnder[i] = reader.ReadSingle();
						}
					}
					if (bore)
					{
						piece.bore[i] = reader.ReadBoolean();
					}
				}
				plan.pieces.Add(piece);
			}
			int spots = reader.ReadInt32();
			for (int s = 0; s < spots; s++)
			{
				plan.spots.Add(new CellSpot
				{
					kind = (ClaimKind)reader.ReadByte(), centre = new Vector2(reader.ReadSingle(), reader.ReadSingle()), radius = reader.ReadSingle(), level = reader.ReadSingle(),
				});
			}
			int specials = reader.ReadInt32();
			for (int s = 0; s < specials; s++)
			{
				plan.specials.Add(new CellSpecial { kind = (SpecialKind)reader.ReadByte(), at = new Vector2(reader.ReadSingle(), reader.ReadSingle()) });
			}
			int paths = reader.ReadInt32();
			for (int i = 0; i < paths; i++)
			{
				CellPath path = new CellPath
				{
					kind = (PathKind)reader.ReadByte(), a = new Vector2(reader.ReadSingle(), reader.ReadSingle()), b = new Vector2(reader.ReadSingle(), reader.ReadSingle()),
					width = reader.ReadSingle(), trimA = reader.ReadSingle(), trimB = reader.ReadSingle(), vergeA = new Vector2(reader.ReadSingle(), reader.ReadSingle()),
					vergeB = new Vector2(reader.ReadSingle(), reader.ReadSingle()),
				};
				if (version >= CellPack.PathEndsFrom)
				{
					path.hasA = reader.ReadBoolean();
					if (path.hasA)
					{
						path.socketA = ReadVector(reader);
						path.facingA = ReadVector(reader);
					}
					path.hasB = reader.ReadBoolean();
					if (path.hasB)
					{
						path.socketB = ReadVector(reader);
						path.facingB = ReadVector(reader);
					}
				}
				plan.paths.Add(path);
			}
			int plots = reader.ReadInt32();
			for (int i = 0; i < plots; i++)
			{
				CellPlot plot = new CellPlot { ring = reader.ReadInt32() };
				plot.corners = new Vector2[reader.ReadInt32()];
				for (int k = 0; k < plot.corners.Length; k++)
				{
					plot.corners[k] = new Vector2(reader.ReadSingle(), reader.ReadSingle());
				}
				plan.plots.Add(plot);
			}
			int benches = reader.ReadInt32();
			for (int i = 0; i < benches; i++)
			{
				CellBench bench = new CellBench { level = reader.ReadSingle() };
				bench.corners = new Vector2[reader.ReadInt32()];
				for (int k = 0; k < bench.corners.Length; k++)
				{
					bench.corners[k] = new Vector2(reader.ReadSingle(), reader.ReadSingle());
				}
				plan.benches.Add(bench);
			}
			plan.laneWidth = reader.ReadSingle();
			plan.squareSine = reader.ReadSingle();
			int portals = reader.ReadInt32();
			for (int i = 0; i < portals; i++)
			{
				plan.portals.Add(new CellPortal
				{
					centre = new Vector2(reader.ReadSingle(), reader.ReadSingle()), forward = new Vector2(reader.ReadSingle(), reader.ReadSingle()), bed = reader.ReadSingle(),
					sides = reader.ReadSingle(), radius = reader.ReadSingle(), own = reader.ReadBoolean(),
				});
			}
			int turnouts = reader.ReadInt32();
			for (int i = 0; i < turnouts; i++)
			{
				plan.turnouts.Add(new CellTurnout
				{
					centre = new Vector2(reader.ReadSingle(), reader.ReadSingle()), along = new Vector2(reader.ReadSingle(), reader.ReadSingle()), level = reader.ReadSingle(),
					side = reader.ReadInt32(), radius = reader.ReadSingle(),
				});
			}
			plan.sides = new EdgeSide[plan.corners.Length];
			for (int k = 0; k < plan.corners.Length; k++)
			{
				EdgeSide side = new EdgeSide { kind = (EdgeKind)reader.ReadByte() };
				int runs = reader.ReadByte();
				for (int r = 0; r < runs; r++)
				{
					side.runs.Add(new Vector2(reader.ReadSingle(), reader.ReadSingle()));
				}
				plan.sides[k] = side;
			}
			int features = reader.ReadInt32();
			for (int i = 0; i < features; i++)
			{
				plan.features.Add(new CellFeature
				{
					kind = (CellFeatureKind)reader.ReadByte(), at = new Vector2(reader.ReadSingle(), reader.ReadSingle()), species = reader.ReadByte(), facing = reader.ReadSingle(),
				});
			}
			plan.laneEnds = new Vector2[plan.corners.Length];
			for (int k = 0; k < plan.corners.Length; k++)
			{
				plan.laneEnds[k] = new Vector2(reader.ReadSingle(), reader.ReadSingle());
			}
			plan.nodes = new Vector2[plan.corners.Length];
			for (int k = 0; k < plan.corners.Length; k++)
			{
				plan.nodes[k] = reader.ReadBoolean() ? new Vector2(reader.ReadSingle(), reader.ReadSingle()) : plan.corners[k];
			}
			int junctions = reader.ReadInt32();
			for (int i = 0; i < junctions; i++)
			{
				CellJunction junction = new CellJunction { paved = reader.ReadBoolean() };
				if (version >= CellPack.JunctionKindsFrom)
				{
					junction.kind = (PathKind)reader.ReadByte();
					junction.edge = reader.ReadBoolean();
				}
				junction.points = new Vector2[reader.ReadInt32()];
				for (int k = 0; k < junction.points.Length; k++)
				{
					junction.points[k] = new Vector2(reader.ReadSingle(), reader.ReadSingle());
				}
				plan.junctions.Add(junction);
			}
			int crossings = reader.ReadInt32();
			for (int i = 0; i < crossings; i++)
			{
				plan.crossings.Add(new CellCrossing
				{
					kind = (LaneCrossing)reader.ReadByte(), edge = reader.ReadByte(), centre = new Vector2(reader.ReadSingle(), reader.ReadSingle()),
					along = new Vector2(reader.ReadSingle(), reader.ReadSingle()), span = reader.ReadSingle(),
				});
			}
			int tiles = reader.ReadInt32();
			for (int i = 0; i < tiles; i++)
			{
				CellTile tile = new CellTile { kind = reader.ReadByte(), at = ReadVector(reader), forward = ReadVector(reader), level = reader.ReadSingle(), clear = reader.ReadSingle(), own = reader.ReadBoolean() };
				tile.arms = version >= CellPack.ArmsFrom ? reader.ReadInt32() : 0;
				tile.depth = version >= CellPack.DepthFrom ? reader.ReadSingle() : 0;
				plan.tiles.Add(tile);
			}
			int gaps = reader.ReadInt32();
			for (int i = 0; i < gaps; i++)
			{
				plan.wayGaps.Add(new CellWayGap
				{
					edge = reader.ReadByte(), start = reader.ReadSingle(), end = reader.ReadSingle(), hasA = reader.ReadBoolean(), hasB = reader.ReadBoolean(), socketA = ReadVector(reader),
					facingA = ReadVector(reader), socketB = ReadVector(reader), facingB = ReadVector(reader),
				});
			}
			return plan;
		}

		private static void WriteVector(BinaryWriter writer, Vector3 v)
		{
			writer.Write(v.x);
			writer.Write(v.y);
			writer.Write(v.z);
		}

		private static Vector3 ReadVector(BinaryReader reader) => new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
	}

	/// Every cell's plan in one file: an index of where each cell's record starts, then the records. The streamer opens
	/// it once and reads any cell by seeking to its record; each record stands alone (CellPlan)
	public class CellPack
	{
		private const int Magic = 0x4B435049; // "IPCK"
		public const int Version = 22;

		/// The version that added a railway's two sides (CellPiece.editOver), and the last before it: Fair Weather's pack can
		/// stand at that one until its own next bake
		public const int TwoSidedFrom = 18;
		private const int LastOneSided = 17;

		/// The version that added a join tile's arms (CellTile.arms); a pack before it reads them as nought, the tile's own sockets
		public const int ArmsFrom = 19;
		private const int LastWithoutArms = 18;

		/// The version that added a ford's depth (CellTile.depth); a pack before it has no fords
		public const int DepthFrom = 20;
		private const int LastWithoutDepth = 19;

		/// The version that added a town way's join tiles at its ends (CellPath.hasA); a pack before it has none
		public const int PathEndsFrom = 21;
		private const int LastWithoutPathEnds = 20;

		/// The version that added a town patch's way and the corners of its edges (CellJunction.kind, edge)
		public const int JunctionKindsFrom = 22;
		private const int LastWithoutJunctionKinds = 21;

		/// Writes every plan to a file: the header, the index of record offsets, then the records
		public static void Save(string path, IReadOnlyList<CellPlan> plans)
		{
			using MemoryStream records = new MemoryStream();
			using BinaryWriter recordWriter = new BinaryWriter(records);
			long[] offsets = new long[plans.Count];
			for (int c = 0; c < plans.Count; c++)
			{
				offsets[c] = records.Position;
				plans[c].Write(recordWriter);
			}
			recordWriter.Flush();
			using FileStream file = File.Create(path);
			using BinaryWriter writer = new BinaryWriter(file);
			writer.Write(Magic);
			writer.Write(Version);
			writer.Write(plans.Count);
			long start = 12 + 8L * plans.Count;
			foreach (long offset in offsets)
			{
				writer.Write(start + offset);
			}
			writer.Write(records.ToArray());
		}

		/// One open pack, read a cell at a time
		public class Reader : System.IDisposable
		{
			private readonly FileStream file;
			private readonly BinaryReader reader;
			private readonly long[] offsets;
			private readonly ISurface surface;
			private readonly int version;

			public Reader(string path, ISurface surface = null)
			{
				this.surface = surface ?? SphereSurface.Instance;
				file = File.OpenRead(path);
				reader = new BinaryReader(file);
				if (reader.ReadInt32() != Magic)
				{
					throw new InvalidDataException("not a cell pack");
				}
				version = reader.ReadInt32();
				if (version != Version && version != LastWithoutJunctionKinds && version != LastWithoutPathEnds && version != LastWithoutDepth && version != LastWithoutArms && version != LastOneSided)
				{
					throw new InvalidDataException($"cell pack version {version}, expected {Version}: write it again");
				}
				offsets = new long[reader.ReadInt32()];
				for (int c = 0; c < offsets.Length; c++)
				{
					offsets[c] = reader.ReadInt64();
				}
			}

			public int Count => offsets.Length;

			/// One cell's plan, read straight from its record
			public CellPlan Read(int cell)
			{
				file.Position = offsets[cell];
				CellPlan plan = CellPlan.Read(reader, version);
				plan.surface = surface;
				return plan;
			}

			/// How many bytes a cell's record takes
			public long Size(int cell) => (cell + 1 < offsets.Length ? offsets[cell + 1] : file.Length) - offsets[cell];

			public void Dispose()
			{
				reader.Dispose();
				file.Dispose();
			}
		}
	}
}
