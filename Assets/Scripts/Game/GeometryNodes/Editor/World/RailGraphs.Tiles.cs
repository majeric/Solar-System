using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using GeometryNodes;
using static Heliopause.GeometryNodes.Editor.CityGraphs;

namespace Heliopause.GeometryNodes.Editor
{
	/// The join tiles' kit (docs/world-tiles.md, step 1): every width and height comes from a Socket and every place comes
	/// from TileKit, so a tile's graph only says what stands there. They reuse the world's own lane bridge, level crossing
	/// and track as groups, so a tile is built from the same shapes as the rest of the country. A tile's frame is
	/// TileShape's: the ground at y = 0, side 0 facing +z, a lane along sides 0 and 4 on a crossing, and what it crosses
	/// along x. Saved to Assets/GeometryNodes/World/Tiles
	public static partial class RailGraphs
	{
		public const string TileFolder = "Assets/GeometryNodes/World/Tiles";

		private static readonly Color RiverWater = new(0.22f, 0.44f, 0.56f);

		[MenuItem("Tools/Geometry Nodes/Create Tile Graphs")]
		private static void TileMenu() => Debug.Log($"Made {CreateTiles().Count} graphs for the tile kit in {TileFolder}");

		/// Makes (or remakes, keeping their asset ids) the kit's graphs; save false builds them, and the rail graphs they use,
		/// in memory only. Saved, they stand on the saved rail graphs, which it leaves alone
		public static Dictionary<string, GeometryGraph> CreateTiles(bool save = true)
		{
			if (save)
			{
				EnsureFolder(TileFolder);
				_made = new Dictionary<string, GeometryGraph>();
				foreach (string rail in new[] { "Rail Track", "Lane Bridge", "Rail Level Crossing" })
				{
					_made[rail] = Load(rail);
				}
			}
			else
			{
				CreateAll(false);
			}
			_save = save;
			AddTile(TileKit.Ground, TileGroundGraph);
			AddTile(TileKit.Strip, TileStripGraph);
			AddTile(TileKit.ChannelStrip, TileChannelStripGraph);
			AddTile(TileKit.Planter, TilePlanterGraph);
			AddTile(TileKit.Junction20.Name, b => TileJunctionGraph(b, TileKit.Junction20));
			AddTile(TileKit.Junction40.Name, b => TileJunctionGraph(b, TileKit.Junction40));
			AddTile(TileKit.LaneBridge.Name, TileLaneBridgeGraph);
			AddTile(TileKit.LevelCrossing.Name, TileLevelCrossingGraph);
			AddTile(TileKit.Yard, TileYardGraph);
			if (save)
			{
				AssetDatabase.SaveAssets();
			}
			return _made;
		}

		private static void AddTile(string name, System.Action<GraphBuilder> build) => _made[name] = Make(TileFolder, name, build, _save);

		/// One of a node's geometry outputs on its own, for what takes a node's first
		private static GraphBuilder.NodeRef Port(GraphBuilder b, GraphBuilder.NodeRef node, string port, string label) =>
			b.Node("Geometry/Transform").Set("Scale", Vector3.one).From(node, port, "Geometry").Label(label);

		/// A straight line between two points
		private static GraphBuilder.NodeRef Straight(GraphBuilder b, Vector3 from, Vector3 to) => b.Node("Curve/Curve Line").Set("Start", from).Set("End", to);

		private static GraphBuilder.NodeRef SocketSection(GraphBuilder b) => b.Node("Tile/Socket Section").FromInput("Socket", "Socket").Label("The socket's section");

		private static GraphBuilder.NodeRef SweepPort(GraphBuilder b, GraphBuilder.NodeRef line, GraphBuilder.NodeRef section, string port) =>
			b.Node("Curve/Curve to Mesh").Set("Fill Caps", true).From(line, Out(line), "Curve").From(section, port, "Profile Curve");

		// ------------------------------------------------------------------------------------------------------------
		// The strips

		private static void StripInputs(GraphBuilder b)
		{
			Param(b, "Curve", ValueKind.Geometry, null, "The way, on the ground, socket to socket");
			Param(b, "Segment Length", ValueKind.Float, 4f, "The longest piece swept at a time (m)", 0.5f, 10, true);
			Param(b, "Socket", ValueKind.Int, (int)SocketKind.Lane, "Which socket's section (0 lane, 1 town path, 2 railway, 3 river)", 0, 3, true);
		}

		/// A way between two sockets: the socket's section swept along the curve, and nothing else, so its ends are the
		/// socket's shape however it runs
		private static void TileStripGraph(GraphBuilder b)
		{
			StripInputs(b);
			b.Output(Join(b, Part(b, "Way", StripWay), Part(b, "Verges", StripVerges)), "Geometry");
		}

		private static GraphBuilder.NodeRef StripWay(GraphBuilder b) => Slot(b, Paint(b, Sweep(b, Line(b), SocketSection(b)), Concrete), Plain).Label("Way");

		private static GraphBuilder.NodeRef StripVerges(GraphBuilder b) => Slot(b, Paint(b, SweepPort(b, Line(b), SocketSection(b), "Verges"), Grass), Dappled).Label("Planted verges");

		/// A channel's ground between two sockets, its banks and floor, for a river or the track's bed
		private static void TileChannelStripGraph(GraphBuilder b)
		{
			StripInputs(b);
			b.Output(Slot(b, Paint(b, Sweep(b, Line(b), SocketSection(b)), Grass), Dappled).Label("Channel"), "Geometry");
		}

		/// A river's water between two sockets
		private static GraphBuilder.NodeRef RiverWaterStrip(GraphBuilder b, GraphBuilder.NodeRef line)
		{
			GraphBuilder.NodeRef section = b.Node("Tile/Socket Section").Set("Socket", (int)SocketKind.River).Label("The river's section");
			return Slot(b, Paint(b, SweepPort(b, line, section, "Water"), RiverWater), Plain).Label("Water");
		}

		// ------------------------------------------------------------------------------------------------------------
		// Shared parts

		/// A tile's ground: the octagon, planted, and a river's water where there is one
		private static void TileGroundGraph(GraphBuilder b)
		{
			Param(b, "Size", ValueKind.Float, 40f, "Across the octagon's flats (m)", 10, 80, true);
			Param(b, "Channel", ValueKind.Int, -1, "The socket cut along x through sides 2 and 6 (-1 none)", -1, 3, true);
			GraphBuilder.NodeRef patch = b.Node("Tile/Ground Patch").FromInput("Size", "Size").FromInput("Channel", "Channel").Label("The octagon");
			GraphBuilder.NodeRef ground = Slot(b, Paint(b, Port(b, patch, "Ground", "Ground"), Grass), Dappled);
			GraphBuilder.NodeRef water = Slot(b, Paint(b, Port(b, patch, "Water", "Water"), RiverWater), Plain);
			b.Output(Join(b, ground, water), "Geometry");
		}

		private static GraphBuilder.NodeRef TileGroundOf(GraphBuilder b, TileDefinition tile) =>
			Group(b, _made[TileKit.Ground], "Ground").Set("Size", tile.Size).Set("Channel", tile.Channel != null ? (int)tile.Channel.Kind : -1);

		/// A round white planter with a clipped shrub in it, the kit's one bit of garden, set in a tile's corners
		private static void TilePlanterGraph(GraphBuilder b)
		{
			GraphBuilder.NodeRef bowl = Slot(b, Paint(b, Move(b, Cyl(b, 14, 0.85f, 0.55f), new Vector3(0, 0.275f, 0)), White), Plain).Label("Bowl");
			GraphBuilder.NodeRef shrub = Slot(b, Paint(b, Move(b, Ico(b, 1, 1), new Vector3(0, 0.95f, 0), new Vector3(0.8f, 0.7f, 0.8f)), Hedge), Dappled).Label("Shrub");
			b.Output(Join(b, bowl, shrub), "Geometry");
		}

		private static GraphBuilder.NodeRef Planters(GraphBuilder b, GraphBuilder.NodeRef spots, string port) =>
			Realize(b, Instance(b, spots, port, Group(b, _made[TileKit.Planter], "Planter"), null).Label("Planters"));

		/// The lane's strips from either end of a deck out to its two sockets, along z
		private static GraphBuilder.NodeRef LaneArms(GraphBuilder b, TileDefinition tile, float reach)
		{
			float end = tile.Shape.Apothem;
			GraphBuilder.NodeRef lines = Join(b, Straight(b, new Vector3(0, 0, reach), new Vector3(0, 0, end)), Straight(b, new Vector3(0, 0, -end), new Vector3(0, 0, -reach)));
			return Group(b, _made[TileKit.Strip], "Lane strips").From(lines, Out(lines), "Curve").Set("Socket", (int)SocketKind.Lane);
		}

		private static GraphBuilder.NodeRef CornerPlanters(GraphBuilder b, TileDefinition tile)
		{
			GraphBuilder.NodeRef patch = b.Node("Tile/Ground Patch").Set("Size", tile.Size).Set("Channel", (int)tile.Channel.Kind);
			return Planters(b, patch, "Spots");
		}

		// ------------------------------------------------------------------------------------------------------------
		// The tiles

		/// A T junction: its plate of curved corners and verges, a white kerb round each corner, a planter behind it
		private static void TileJunctionGraph(GraphBuilder b, TileDefinition tile) =>
			b.Output(Join(b, TileGroundOf(b, tile), Part(b, "Plate", p => JunctionDeck(p, tile)), Part(b, "Corners", p => JunctionCorners(p, tile))), "Geometry");

		private static GraphBuilder.NodeRef JunctionPlate(GraphBuilder b, TileDefinition tile) =>
			b.Node("Tile/Junction Plate").Set("Size", tile.Size).Set("Socket", (int)SocketKind.Lane).Set("Sides", tile.SideMask(SocketKind.Lane)).Set("Corner Radius", TileKit.CornerRadius);

		private static GraphBuilder.NodeRef JunctionDeck(GraphBuilder b, TileDefinition tile)
		{
			GraphBuilder.NodeRef plate = JunctionPlate(b, tile);
			GraphBuilder.NodeRef deck = Slot(b, Paint(b, Port(b, plate, "Deck", "Deck"), Concrete), Plain);
			GraphBuilder.NodeRef verges = Slot(b, Paint(b, Port(b, plate, "Verges", "Verges"), Grass), Dappled);
			return Join(b, deck, verges);
		}

		private static GraphBuilder.NodeRef JunctionCorners(GraphBuilder b, TileDefinition tile)
		{
			GraphBuilder.NodeRef plate = JunctionPlate(b, tile);
			GraphBuilder.NodeRef kerbs = Slot(b, Paint(b, Sweep(b, Port(b, plate, "Kerbs", "Kerb lines"), Rect(b, -0.12f, 0.12f, -0.3f, 0.12f)), White), Plain).Label("White kerbs");
			return Join(b, kerbs, Planters(b, plate, "Spots"));
		}

		/// A lane bridge: the river cut through the ground, the world's lane bridge over it, the lane's strips to its sockets
		private static void TileLaneBridgeGraph(GraphBuilder b)
		{
			TileDefinition tile = TileKit.LaneBridge;
			Socket lane = Socket.Lane;
			GraphBuilder.NodeRef line = Straight(b, new Vector3(0, lane.Surface, -TileKit.BridgeDeck / 2), new Vector3(0, lane.Surface, TileKit.BridgeDeck / 2));
			GraphBuilder.NodeRef deck = Group(b, _made["Lane Bridge"], "Bridge").From(line, "Curve", "Curve").Set("Segment Length", 2f).Set("Width", lane.WayWidth).Set("Verge", lane.VergeWidth);
			b.Output(Join(b, TileGroundOf(b, tile), deck, LaneArms(b, tile, TileKit.BridgeDeck / 2), Part(b, "Planters", p => CornerPlanters(p, tile))), "Geometry");
		}

		/// A level crossing: the track's bed cut through the ground, the track, the world's panels over it (their tops at the
		/// lane's surface) and the lane's strips to its sockets
		private static void TileLevelCrossingGraph(GraphBuilder b)
		{
			TileDefinition tile = TileKit.LevelCrossing;
			Socket lane = Socket.Lane, rail = Socket.Railway;
			float end = tile.Shape.Apothem, panels = TileKit.CrossingPanels / 2;
			GraphBuilder.NodeRef across = Straight(b, new Vector3(0, rail.Line, -panels), new Vector3(0, rail.Line, panels));
			GraphBuilder.NodeRef crossing = Group(b, _made["Rail Level Crossing"], "Panels").From(across, "Curve", "Curve").Set("Segment Length", 1f).Set("Width", lane.Width);
			GraphBuilder.NodeRef along = Straight(b, new Vector3(-end, rail.Line, 0), new Vector3(end, rail.Line, 0));
			GraphBuilder.NodeRef track = TrackOn(b, along);
			b.Output(Join(b, TileGroundOf(b, tile), track, crossing, LaneArms(b, tile, panels), Part(b, "Planters", p => CornerPlanters(p, tile))), "Geometry");
		}

		/// The world's track, its wires and masts left out while tiles are this short
		private static GraphBuilder.NodeRef TrackOn(GraphBuilder b, GraphBuilder.NodeRef line) =>
			Group(b, _made["Rail Track"], "Track").From(line, Out(line), "Curve").Set("Segment Length", 4f).Set("Mast Spacing", 0f).Set("Wire Height", 0f);

		// ------------------------------------------------------------------------------------------------------------
		// The yard

		/// The test yard: a table with every tile of the kit on it, each a copy of its graph (TileKit.YardTiles), lanes
		/// joining every socket, the river and the track running out to the table's edges
		private static void TileYardGraph(GraphBuilder b)
		{
			List<GraphBuilder.NodeRef> parts = new List<GraphBuilder.NodeRef>
			{
				Part(b, "Table", YardTable), Part(b, "Lanes", YardLanes), Part(b, "River", YardRiver), Part(b, "Track", YardTrack),
			};
			foreach (TileDefinition tile in TileKit.All)
			{
				GraphBuilder.NodeRef spots = b.Node("Tile/Yard Spots").Setting("Tile", tile.Name).Label(tile.Name + " spots");
				parts.Add(Instance(b, spots, "Points", Group(b, _made[tile.Name], tile.Name), null).Label(tile.Name));
			}
			b.Output(Join(b, parts.ToArray()), "Geometry");
		}

		private static GraphBuilder.NodeRef YardRuns(GraphBuilder b, string runs) => b.Node("Tile/Yard Runs").Setting("Runs", runs).Label(runs);

		private static GraphBuilder.NodeRef YardLanes(GraphBuilder b) =>
			Group(b, _made[TileKit.Strip], "Lane strips").From(YardRuns(b, "Lanes"), "Curve", "Curve").Set("Socket", (int)SocketKind.Lane);

		private static GraphBuilder.NodeRef YardRiver(GraphBuilder b)
		{
			GraphBuilder.NodeRef banks = Group(b, _made[TileKit.ChannelStrip], "Banks").From(YardRuns(b, "River"), "Curve", "Curve").Set("Socket", (int)SocketKind.River);
			return Join(b, banks, RiverWaterStrip(b, YardRuns(b, "River")));
		}

		private static GraphBuilder.NodeRef YardTrack(GraphBuilder b)
		{
			GraphBuilder.NodeRef bed = Group(b, _made[TileKit.ChannelStrip], "Track bed").From(YardRuns(b, "Track Bed"), "Curve", "Curve").Set("Socket", (int)SocketKind.Railway);
			return Join(b, bed, TrackOn(b, YardRuns(b, "Track")));
		}

		/// The table: turf on white slabs either side of the channels, deep enough to stand in the sea, just under the tiles'
		/// ground so they don't fight it, and the solid ground to walk on, none of it drawn
		private static GraphBuilder.NodeRef YardTable(GraphBuilder b)
		{
			float river = TileKit.YardTiles[1].At.x, rail = TileKit.YardTiles[2].At.x;
			float[] edges =
			{
				-TileKit.YardHalfX, river - Socket.River.HalfWidth, river + Socket.River.HalfWidth, rail - Socket.Railway.HalfWidth, rail + Socket.Railway.HalfWidth, TileKit.YardHalfX,
			};
			return Join(b, Part(b, "West Slab", p => YardSlab(p, edges[0], edges[1])), Part(b, "Middle Slab", p => YardSlab(p, edges[2], edges[3])), Part(b, "East Slab", p => YardSlab(p, edges[4], edges[5])),
				Part(b, "River Floor", p => YardFloor(p, edges[1], edges[2], Socket.River.Surface)), Part(b, "Track Floor", p => YardFloor(p, edges[3], edges[4], Socket.Railway.Surface)));
		}

		private const float YardUnder = 0.02f, YardTurf = 0.3f, YardDeep = 6f;

		private static GraphBuilder.NodeRef YardSlab(GraphBuilder b, float x0, float x1)
		{
			float depth = 2 * TileKit.YardHalfZ, middle = (x0 + x1) / 2;
			return Join(b,
				Slot(b, BoxAt(b, new Vector3(x1 - x0, YardTurf, depth), new Vector3(middle, -YardUnder - YardTurf / 2, 0), Grass), Dappled),
				Slot(b, BoxAt(b, new Vector3(x1 - x0, YardDeep, depth), new Vector3(middle, -YardUnder - YardTurf - YardDeep / 2, 0), Concrete), Plain),
				Walkable(b, Move(b, Box(b, Vector3.one), new Vector3(middle, -YardUnder - YardDeep / 2, 0), new Vector3(x1 - x0, YardDeep, depth)), "Yard Ground"));
		}

		/// What lies under a channel: the section's own bottom is 0.3 m under its floor
		private static GraphBuilder.NodeRef YardFloor(GraphBuilder b, float x0, float x1, float top)
		{
			float depth = 2 * TileKit.YardHalfZ, middle = (x0 + x1) / 2;
			return Join(b,
				Slot(b, BoxAt(b, new Vector3(x1 - x0, YardDeep, depth), new Vector3(middle, top - 0.3f - YardDeep / 2, 0), Concrete), Plain),
				Walkable(b, Move(b, Box(b, Vector3.one), new Vector3(middle, top - YardDeep / 2, 0), new Vector3(x1 - x0, YardDeep, depth)), "Yard Channel Floor"));
		}
	}
}
