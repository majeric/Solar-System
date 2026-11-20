using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using GeometryNodes;
using static Heliopause.GeometryNodes.Editor.CityGraphs;

namespace Heliopause.GeometryNodes.Editor
{
	/// The join tiles' kit (docs/world-plan.md, "Paths and where they meet"): every width and height comes from a Socket and every place comes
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
			AddTile(TileKit.Ford.Name, TileFordGraph);
			AddTile(TileKit.DeadEnd.Name, b => TileJunctionGraph(b, TileKit.DeadEnd));
			foreach (TileDefinition tile in new[] { TileKit.Wye20, TileKit.Crossroads20, TileKit.Crossroads40 })
			{
				AddTile(tile.Name, b => TileJunctionGraph(b, tile));
			}
			// A tile as the world builds it: what stands on the ground, the world's own ground, river and track being there
			// already, its planters left as copies to be drawn in a batch of their own
			foreach (TileDefinition tile in new[] { TileKit.Junction20, TileKit.Junction40, TileKit.DeadEnd, TileKit.Wye20, TileKit.Crossroads20, TileKit.Crossroads40 })
			{
				AddTile(tile.Name + TileKit.WorldSuffix, b => TileJunctionWorldGraph(b, tile));
			}
			// The ends' variants (docs/intersections-kit.md, pieces 28 and 29), each with its world graph
			foreach (TileDefinition tile in new[] { TileKit.TurningHeadGated, TileKit.TurningHeadRiver, TileKit.WalkLanding, TileKit.WalkLandingRiver, TileKit.WalkLandingView })
			{
				AddTile(tile.Name, b => TileEndGraph(b, tile, true));
				AddTile(tile.Name + TileKit.WorldSuffix, b => TileEndGraph(b, tile, false));
			}
			AddTile(TileKit.LaneBridge.Name + TileKit.WorldSuffix, TileLaneBridgeWorldGraph);
			AddTile(TileKit.LevelCrossing.Name + TileKit.WorldSuffix, TileLevelCrossingWorldGraph);
			AddTile(TileKit.Ford.Name + TileKit.WorldSuffix, TileFordWorldGraph);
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

		private static GraphBuilder.NodeRef SweepPort(GraphBuilder b, GraphBuilder.NodeRef line, GraphBuilder.NodeRef section, string port, bool caps = true) =>
			b.Node("Curve/Curve to Mesh").Set("Fill Caps", caps).From(line, Out(line), "Curve").From(section, port, "Profile Curve");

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

		private static GraphBuilder.NodeRef StripWay(GraphBuilder b) => Slot(b, Paint(b, Sweep(b, Line(b), SocketSection(b)), PathStyle.Surface(SocketKind.Lane)), TileKit.PathSlot).Label("Way");

		private static GraphBuilder.NodeRef StripVerges(GraphBuilder b) => Slot(b, Paint(b, SweepPort(b, Line(b), SocketSection(b), "Verges"), PathStyle.Verge), Dappled).Label("Planted verges");

		/// A channel's ground between two sockets, its banks and floor, for a river or the track's bed. The section is three convex
		/// solids (Socket.WaySections), so the sweep's caps are flat and no spike stands in the channel at a socket
		private static void TileChannelStripGraph(GraphBuilder b)
		{
			StripInputs(b);
			b.Output(Slot(b, Paint(b, SweepPort(b, Line(b), SocketSection(b), "Way"), Grass), Dappled).Label("Channel"), "Geometry");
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

		private static GraphBuilder.NodeRef Planters(GraphBuilder b, GraphBuilder.NodeRef spots, string port) => Realize(b, PlanterCopies(b, spots, port));

		private static GraphBuilder.NodeRef PlanterCopies(GraphBuilder b, GraphBuilder.NodeRef spots, string port) =>
			Instance(b, spots, port, Group(b, _made[TileKit.Planter], "Planter"), null).Label("Planters");

		/// The lane's strips from either end of a deck out to its two sockets, along z, each starting a Gap off the deck's end
		private static GraphBuilder.NodeRef LaneArms(GraphBuilder b, TileDefinition tile, float reach)
		{
			float end = tile.Shape.Apothem;
			GraphBuilder.NodeRef lines = Join(b, Straight(b, new Vector3(0, 0, reach + Socket.Gap), new Vector3(0, 0, end)), Straight(b, new Vector3(0, 0, -end), new Vector3(0, 0, -reach - Socket.Gap)));
			return Group(b, _made[TileKit.Strip], "Lane strips").From(lines, Out(lines), "Curve").Set("Socket", (int)SocketKind.Lane);
		}

		private static GraphBuilder.NodeRef CornerPlanters(GraphBuilder b, TileDefinition tile)
		{
			GraphBuilder.NodeRef patch = b.Node("Tile/Ground Patch").Set("Size", tile.Size).Set("Channel", (int)tile.Channel.Kind);
			return Planters(b, patch, "Spots");
		}

		// ------------------------------------------------------------------------------------------------------------
		// The tiles

		/// A junction's inputs: the way that leads it (its plate's socket), the ways each side meets (Socket.PackArms), and the look of
		/// the leading way, its surface and its edges, as PathStyle gives them, so the tile looks like the ways it joins. Unset, a lane's
		private static void JunctionInputs(GraphBuilder b)
		{
			Param(b, "Socket", ValueKind.Int, (int)SocketKind.Lane, "The leading way's socket (0 lane, 1 terrace path, 4 street, 5 edge path, 6 park path)", 0, 6, true);
			Param(b, "Arms", ValueKind.Int, 0, "The ways each side meets, four bits a side (Socket.PackArms); 0: the leading way on every side");
			Param(b, "Surface", ValueKind.Color, PathStyle.Surface(SocketKind.Lane), "The leading way's surface (PathStyle.Surface)");
			Param(b, "Edge", ValueKind.Color, PathStyle.Verge, "The leading way's edges: a planted verge, or a street's kerb in the province's stone (PathStyle.Edge)");
		}

		/// A junction or a dead end: its plate of curved corners and edges in the leading way's look, a planter in each corner. The
		/// edges are the ways' own, a verge or a kerb, as the strips meeting it lay them
		private static void TileJunctionGraph(GraphBuilder b, TileDefinition tile)
		{
			JunctionInputs(b);
			b.Output(Join(b, TileGroundOf(b, tile), Part(b, "Plate", p => JunctionDeck(p, tile)), Part(b, "Corners", p => Planters(p, JunctionPlate(p, tile), "Spots"))), "Geometry");
		}

		private static void TileJunctionWorldGraph(GraphBuilder b, TileDefinition tile)
		{
			JunctionInputs(b);
			b.Output(Join(b, Part(b, "Plate", p => JunctionDeck(p, tile)), PlanterCopies(b, JunctionPlate(b, tile), "Spots")), "Geometry");
		}

		private static GraphBuilder.NodeRef JunctionPlate(GraphBuilder b, TileDefinition tile) => TileKit.IsEnd(tile)
			? b.Node("Tile/Dead End Plate").Set("Size", tile.Size).FromInput("Socket", "Socket")
			: b.Node("Tile/Junction Plate").Set("Size", tile.Size).FromInput("Socket", "Socket").Set("Sides", tile.SideMask(SocketKind.Lane)).FromInput("Arms", "Arms")
				.Set("Corner Radius", TileKit.CornerRadius);

		private static GraphBuilder.NodeRef JunctionDeck(GraphBuilder b, TileDefinition tile)
		{
			GraphBuilder.NodeRef plate = JunctionPlate(b, tile);
			GraphBuilder.NodeRef deck = Slot(b, Paint(b, Port(b, plate, "Deck", "Deck"), "Surface"), TileKit.PathSlot);
			GraphBuilder.NodeRef verges = Slot(b, Paint(b, Port(b, plate, "Verges", "Verges"), "Edge"), TileKit.EdgeSlot);
			return Join(b, deck, verges);
		}

		/// A way's end that isn't the plain head (TileDefinition kept as DeadEnd): its paving in the way's own look (the head's round
		/// plate, or a landing's octagon), what its variant stands on it in the province's stone and timber (Tile/End Furniture), and the
		/// head's planters but where a wall stands. ground: the yard's copy, on its own octagon of ground; the world's stands on the world's
		private static void TileEndGraph(GraphBuilder b, TileDefinition tile, bool ground)
		{
			JunctionInputs(b);
			Param(b, "Stone", ValueKind.Color, PathStyle.Stone(null), "The province's stone, for the walls and parapets (PathStyle.Stone)");
			bool landing = TileKit.IsLanding(tile);
			List<GraphBuilder.NodeRef> parts = new List<GraphBuilder.NodeRef> { Part(b, "Plate", p => EndDeck(p, tile)) };
			if (ground)
			{
				parts.Insert(0, TileGroundOf(b, tile));
			}
			if (TileKit.VariantOf(tile) != TileKit.EndVariant.Plain)
			{
				parts.Add(Part(b, "Furniture", p => EndFurniture(p, tile)));
			}
			if (!landing && TileKit.VariantOf(tile) != TileKit.EndVariant.River)
			{
				parts.Add(ground ? Part(b, "Corners", p => Planters(p, JunctionPlate(p, tile), "Spots")) : PlanterCopies(b, JunctionPlate(b, tile), "Spots"));
			}
			b.Output(Join(b, parts.ToArray()), "Geometry");
		}

		/// An end's plate node: its paving (a head's round plate, or a landing's octagon) and what its variant stands on it
		private static GraphBuilder.NodeRef EndPlate(GraphBuilder b, TileDefinition tile) =>
			b.Node("Tile/Dead End Plate").Set("Size", tile.Size).FromInput("Socket", "Socket").Set("Variant", (int)TileKit.VariantOf(tile)).FromInput("Arms", "Arms")
				.Set("Landing", TileKit.IsLanding(tile)).Label(TileKit.IsLanding(tile) ? "The landing" : "The head");

		/// An end's paving: a head's round plate with its edges (as the plain head's), or a landing's octagon, in the leading way's surface
		private static GraphBuilder.NodeRef EndDeck(GraphBuilder b, TileDefinition tile) =>
			TileKit.IsLanding(tile) ? Slot(b, Paint(b, Port(b, EndPlate(b, tile), "Deck", "Deck"), "Surface"), TileKit.PathSlot) : JunctionDeck(b, tile);

		/// The walls in the province's stone; the rail, posts, seat and gate in timber
		private static GraphBuilder.NodeRef EndFurniture(GraphBuilder b, TileDefinition tile)
		{
			GraphBuilder.NodeRef furniture = EndPlate(b, tile);
			GraphBuilder.NodeRef stone = Slot(b, Paint(b, Port(b, furniture, "Stone", "Stone"), "Stone"), Plain).Label("Stone");
			GraphBuilder.NodeRef timber = Slot(b, Paint(b, Port(b, furniture, "Timber", "Timber"), Wood), Plain).Label("Timber");
			return Join(b, stone, timber);
		}

		/// A lane bridge: the river cut through the ground, the world's lane bridge over it, the lane's strips to its sockets
		private static void TileLaneBridgeGraph(GraphBuilder b)
		{
			TileDefinition tile = TileKit.LaneBridge;
			b.Output(Join(b, TileGroundOf(b, tile), BridgeDeckOn(b), LaneArms(b, tile, TileKit.BridgeDeck / 2), Part(b, "Verge Ramps", TileVergeRamps), Part(b, "Planters", p => CornerPlanters(p, tile))), "Geometry");
		}

		private static void TileLaneBridgeWorldGraph(GraphBuilder b) =>
			b.Output(Join(b, BridgeDeckOn(b), LaneArms(b, TileKit.LaneBridge, TileKit.BridgeDeck / 2), Part(b, "Verge Ramps", TileVergeRamps)), "Geometry");

		private static GraphBuilder.NodeRef BridgeDeckOn(GraphBuilder b)
		{
			Socket lane = Socket.Lane;
			GraphBuilder.NodeRef line = Straight(b, new Vector3(0, lane.Surface, -TileKit.BridgeDeck / 2), new Vector3(0, lane.Surface, TileKit.BridgeDeck / 2));
			return Group(b, _made["Lane Bridge"], "Bridge").From(line, "Curve", "Curve").Set("Segment Length", 2f).Set("Width", lane.WayWidth).Set("Verge", lane.VergeWidth);
		}

		private static GraphBuilder.NodeRef TileVergeRamps(GraphBuilder b) =>
			Slot(b, Paint(b, Port(b, b.Node("Tile/Verge Ramps").Set("Deck", TileKit.BridgeDeck), "Ramps", "Ramps"), PathStyle.Verge), Dappled).Label("Verge ramps");

		/// A level crossing: the track's bed cut through the ground, the track, the world's panels over it (their tops at the
		/// lane's surface) and the lane's strips to its sockets
		private static void TileLevelCrossingGraph(GraphBuilder b)
		{
			TileDefinition tile = TileKit.LevelCrossing;
			float end = tile.Shape.Apothem;
			GraphBuilder.NodeRef along = Straight(b, new Vector3(-end, Socket.Railway.Line, 0), new Vector3(end, Socket.Railway.Line, 0));
			GraphBuilder.NodeRef track = TrackOn(b, along);
			b.Output(Join(b, TileGroundOf(b, tile), track, CrossingPanels(b), LaneArms(b, tile, TileKit.CrossingPanels / 2), Part(b, "Planters", p => CornerPlanters(p, tile))), "Geometry");
		}

		private static void TileLevelCrossingWorldGraph(GraphBuilder b) => b.Output(Join(b, CrossingPanels(b), LaneArms(b, TileKit.LevelCrossing, TileKit.CrossingPanels / 2)), "Geometry");

		private static GraphBuilder.NodeRef CrossingPanels(GraphBuilder b)
		{
			float panels = TileKit.CrossingPanels / 2, line = Socket.Railway.Line;
			GraphBuilder.NodeRef across = Straight(b, new Vector3(0, line, -panels), new Vector3(0, line, panels));
			return Group(b, _made["Rail Level Crossing"], "Panels").From(across, "Curve", "Curve").Set("Segment Length", 1f).Set("Width", Socket.Lane.Width);
		}

		/// A ford's causeway stone, and the cap of its depth posts
		private static readonly Color FordStone = new(0.66f, 0.62f, 0.55f), PostCap = new(0.16f, 0.17f, 0.19f);

		private static void FordInputs(GraphBuilder b) =>
			Param(b, "Depth", ValueKind.Float, 1f, "How far the causeway lies under the tile's ground (m, TileKit.FordDepth)", 2 * TileKit.FordStep, TileKit.FordDeepest, true);

		/// A ford: the stream cut through the ground, the lane's strips ramping down its banks to a stone causeway across the bed,
		/// and a white depth post at each end of the causeway, as far down as the Depth input says
		private static void TileFordGraph(GraphBuilder b)
		{
			FordInputs(b);
			b.Output(Join(b, TileGroundOf(b, TileKit.Ford), FordWay(b), Part(b, "Planters", p => CornerPlanters(p, TileKit.Ford))), "Geometry");
		}

		private static void TileFordWorldGraph(GraphBuilder b)
		{
			FordInputs(b);
			b.Output(FordWay(b), "Geometry");
		}

		private static GraphBuilder.NodeRef FordWay(GraphBuilder b) => Join(b, Part(b, "Ramps", FordRamps), Part(b, "Causeway", FordCauseway));

		/// The lane's strips from each socket down its ramp to the causeway, drawn a metre deep and stretched to the ford's depth
		private static GraphBuilder.NodeRef FordRamps(GraphBuilder b)
		{
			float end = TileKit.Ford.Shape.Apothem, top = TileKit.FordRampTop, foot = TileKit.Causeway;
			GraphBuilder.NodeRef lines = Join(b,
				Straight(b, new Vector3(0, -1, foot + Socket.Gap), new Vector3(0, 0, top)), Straight(b, new Vector3(0, 0, top + Socket.Gap), new Vector3(0, 0, end)),
				Straight(b, new Vector3(0, 0, -end), new Vector3(0, 0, -top - Socket.Gap)), Straight(b, new Vector3(0, 0, -top), new Vector3(0, -1, -foot - Socket.Gap)));
			GraphBuilder.NodeRef deep = b.Node("Utility/Combine XYZ").Set("X", 1f).FromInput("Depth", "Y").Set("Z", 1f).Label("Stretched to the depth");
			GraphBuilder.NodeRef stretched = b.Node("Geometry/Transform").From(lines, Out(lines), "Geometry").From(deep, "Vector", "Scale").Label("The ramps' lines");
			return Group(b, _made[TileKit.Strip], "Lane strips").From(stretched, "Geometry", "Curve").Set("Socket", (int)SocketKind.Lane);
		}

		/// The causeway: a slab of stone the lane's width and its verges', its top at the lane's surface, and a depth post at each
		/// end, all lowered to the ford's depth
		private static GraphBuilder.NodeRef FordCauseway(GraphBuilder b)
		{
			Socket lane = Socket.Lane;
			GraphBuilder.NodeRef slab = Slot(b, BoxAt(b, new Vector3(lane.Width, 0.6f, 2 * TileKit.Causeway), new Vector3(0, lane.Surface - 0.3f, 0), FordStone), Plain).Label("Slab");
			GraphBuilder.NodeRef all = Join(b, slab, DepthPost(b, 1), DepthPost(b, -1));
			GraphBuilder.NodeRef down = b.Node("Utility/Combine XYZ").Set("X", 0f)
				.From(b.Node("Utility/Math").Setting("Operation", "Multiply").FromInput("Depth", "A").Set("B", -1f), "Value", "Y").Set("Z", 0f).Label("Down to the bed");
			return b.Node("Geometry/Transform").Set("Scale", Vector3.one).From(all, Out(all), "Geometry").From(down, "Vector", "Translation").Label("Lowered to the bed");
		}

		/// A white post beside the causeway's end, capped dark, for how deep the water runs
		private static GraphBuilder.NodeRef DepthPost(GraphBuilder b, float end)
		{
			Vector3 at = new Vector3(Socket.Lane.HalfWidth + 0.3f, 0, end * (TileKit.Causeway - 0.4f));
			return Join(b, Slot(b, BoxAt(b, new Vector3(0.15f, 1.6f, 0.15f), at + new Vector3(0, 0.8f, 0), White), Plain),
				Slot(b, BoxAt(b, new Vector3(0.17f, 0.2f, 0.17f), at + new Vector3(0, 1.7f, 0), PostCap), Plain)).Label("Depth post");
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

		private const float YardUnder = 0.005f, YardTurf = 0.3f, YardDeep = 6f;

		private static GraphBuilder.NodeRef YardSlab(GraphBuilder b, float x0, float x1)
		{
			float depth = 2 * TileKit.YardHalfZ, middle = (x0 + x1) / 2;
			return Join(b,
				Slot(b, BoxAt(b, new Vector3(x1 - x0, YardTurf, depth), new Vector3(middle, -YardUnder - YardTurf / 2, 0), Grass), Dappled),
				Slot(b, BoxAt(b, new Vector3(x1 - x0, YardDeep, depth), new Vector3(middle, -YardUnder - YardTurf - Socket.Gap - YardDeep / 2, 0), Concrete), Plain),
				Walkable(b, Move(b, Box(b, Vector3.one), new Vector3(middle, Socket.Lane.Surface - YardDeep / 2, 0), new Vector3(x1 - x0, YardDeep, depth)), "Yard Ground"));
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
