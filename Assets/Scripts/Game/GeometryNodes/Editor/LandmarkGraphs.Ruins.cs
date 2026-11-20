using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using GeometryNodes;
using GeometryNodes.Editor;

namespace Heliopause.GeometryNodes.Editor
{
	/// Humble Abode's older ruins, from the age before the rewilding, as graphs the game evaluates where each one is
	/// planned (HumbleAbode.RuinStreamer): the Collapsed Viaduct, the Sea Lighthouse, the Launch Gantry and the
	/// Arcology Frame. Each wraps its game node (Ruins/...) with its fallen blocks, and takes the ground it stands on
	/// as a mesh in its own frame (Ground: y up, metres), its Seed, and the planet's radius for anything long enough
	/// to need the curve. Saved under Resources so the game can load them in a build.
	public static partial class LandmarkGraphs
	{
		public const string RuinsFolder = "Assets/Resources/" + RuinsResources;

		/// Where the game loads the ruin graphs from (Resources)
		public const string RuinsResources = "HumbleAbode/Ruins";

		/// The ruin graphs by kind, as the plans and the streamer name them
		public static readonly string[] RuinKinds = { "Viaduct", "Sea Lighthouse", "Launch Gantry", "Arcology Frame", "Hill Castle", "Step Pyramid", "Mountain Temple" };

		[MenuItem("Tools/Geometry Nodes/Create Ruin Graphs")]
		private static void RuinsMenu() => CreateRuins();

		/// Makes (or remakes, keeping their asset ids) the ruin graphs; returns them by kind
		public static Dictionary<string, GeometryGraph> CreateRuins()
		{
			Directory.CreateDirectory(RuinsFolder);
			Dictionary<string, GeometryGraph> all = new Dictionary<string, GeometryGraph>
			{
				["Viaduct"] = SaveRuin("Viaduct", Viaduct),
				["Sea Lighthouse"] = SaveRuin("Sea Lighthouse", SeaLighthouse),
				["Launch Gantry"] = SaveRuin("Launch Gantry", LaunchGantry),
				["Arcology Frame"] = SaveRuin("Arcology Frame", ArcologyFrame),
				["Hill Castle"] = SaveRuin("Hill Castle", HillCastle),
				["Step Pyramid"] = SaveRuin("Step Pyramid", StepPyramid),
				["Mountain Temple"] = SaveRuin("Mountain Temple", MountainTemple),
			};
			AssetDatabase.SaveAssets();
			return all;
		}

		/// The saved ruin graphs by kind, made first if any isn't there
		public static Dictionary<string, GeometryGraph> LoadRuins()
		{
			Dictionary<string, GeometryGraph> all = RuinKinds.ToDictionary(k => k, k => AssetDatabase.LoadAssetAtPath<GeometryGraph>(global::GeometryNodes.GraphFolders.Resolve($"{RuinsFolder}/{k}.asset")));
			return all.Values.Any(g => g == null) ? CreateRuins() : all;
		}

		private static GeometryGraph SaveRuin(string name, System.Action<GraphBuilder> build) => GeometryNodesExamples.CreateGraphAt($"{RuinsFolder}/{name}.asset", build);

		/// The inputs every ruin graph has: the ground under it, its seed, the planet's radius (0: flat). Declared through
		/// CityGraphs.Param, so the graph's parts (CityGraphs.Part) can take them
		private static void RuinInputs(GraphBuilder b)
		{
			CityGraphs.Param(b, "Ground", ValueKind.Geometry, null, "The ground under the ruin, a mesh in its frame (y up); none: flat ground");
			CityGraphs.Param(b, "Seed", ValueKind.Int, 0, "Makes a different one");
			CityGraphs.Param(b, "Planet Radius", ValueKind.Float, 0f, "The planet's radius (m), for ruins long enough to follow its curve; 0 for flat ground");
		}

		/// A ruin's node (kind) taking the graph inputs named, writing only one of its parts (RuinWriter.Part; 0 its body)
		private static GraphBuilder.NodeRef Ruin(GraphBuilder b, string kind, string[] inputs, int part, string label)
		{
			GraphBuilder.NodeRef node = b.Node(kind);
			foreach (string input in inputs)
			{
				node = node.FromInput(input, input);
			}
			return node.Set("Part", part).Label(label);
		}

		/// The fallen blocks strewn on the ground round a ruin, in a part of their own: the ruin's node run for its Rubble
		/// alone and the blocks on those points, marked as standing on the ground (Ada3DGroundMarks), so each block moves
		/// to the ground under it wherever the ruin is placed
		private static GraphBuilder.NodeRef FallenBlocks(GraphBuilder b, string kind, string[] inputs, float size, int salt) =>
			CityGraphs.Part(b, "Fallen blocks", g => RubbleBlocks(g, Ruin(g, kind, inputs, RuinWriter.RubblePart, "Where they fell"), "Rubble", size, salt, true))
				.Label("Rooted: Fallen blocks");

		/// The fallen blocks lying on the ruin itself (its Rubble On: on a pad, a terrace), which stay with it
		private static GraphBuilder.NodeRef BlocksOnIt(GraphBuilder b, string kind, string[] inputs, float size, int salt) =>
			CityGraphs.Part(b, "Fallen blocks on it", g => RubbleBlocks(g, Ruin(g, kind, inputs, RuinWriter.RubblePart, "Where they lie"), "Rubble On", size, salt, false));

		/// Fallen blocks on a node's points: stone in a shade by the seed, weathered on top, each tumbled its own way and
		/// sized about size times a 0.8 x 0.45 x 0.55 m block. Blocks standing on the ground by themselves (rooted) are
		/// tumbled less and lifted a little, so each one's foot is between 0.05 m over and 0.5 m into the ground under it
		/// (what a rooted piece's foot may be) whatever its size and turn
		private static GraphBuilder.NodeRef RubbleBlocks(GraphBuilder b, GraphBuilder.NodeRef node, string port, float size, int salt, bool rooted)
		{
			float tilt = rooted ? 10 : 25;
			// (a block's lowest corner, tumbled at most 10 degrees, lies between 0.135 and 0.46 times its size under its middle)
			float lift = rooted ? (0.595f * size - 0.45f) / 2 : 0;
			GraphBuilder.NodeRef stone = StoneColour(b, salt);
			GraphBuilder.NodeRef block = TopBlock(b, new Vector3(0.8f, 0.45f, 0.55f) * size, new Vector3(0, lift, 0), stone, RuinWriter.Weathering);
			GraphBuilder.NodeRef blocks = b.Node("Point/Instance on Points").From(node, port, "Points").From(block, "Geometry", "Instance")
				.From(RndEach(b, salt + 1, new Vector3(-tilt, 0, -tilt), new Vector3(tilt, 360, tilt)), "Value", "Rotation")
				.From(RndEach(b, salt + 2, new Vector3(0.5f, 0.6f, 0.6f), new Vector3(1.5f, 1.3f, 1.4f)), "Value", "Scale").Label("Fallen blocks");
			return b.Node("Mesh/Set Material").Set("Material Index", Stone).From(b.Node("Point/Realize Instances").From(blocks, "Instances", "Geometry"), "Geometry", "Geometry");
		}

		// ---- the collapsed viaduct

		private static readonly string[] ViaductInputs = { "Ground", "Seed", "Planet Radius", "Length", "Deck Level", "Span", "Width", "Fallen" };

		/// A stone viaduct across a valley (Ruins/Viaduct): Length between its abutments, its deck at Deck Level over
		/// the frame's origin, arches of about Span, Width across, a run of Fallen spans down in the valley with their
		/// blocks strewn under them
		private static void Viaduct(GraphBuilder b)
		{
			RuinInputs(b);
			CityGraphs.Param(b, "Length", ValueKind.Float, 220f, "Between the abutments (m)", 60, 420, true);
			CityGraphs.Param(b, "Deck Level", ValueKind.Float, 30f, "The deck's height over the origin (m)");
			CityGraphs.Param(b, "Span", ValueKind.Float, 18f, "About how wide each arch is (m)", 10, 30, true);
			CityGraphs.Param(b, "Width", ValueKind.Float, 7f, "Across the deck (m)", 4, 12, true);
			CityGraphs.Param(b, "Fallen", ValueKind.Int, 2, "How many spans have fallen", 0, 5, true);
			GraphBuilder.NodeRef viaduct = Ruin(b, "Ruins/Viaduct", ViaductInputs, 0, "Viaduct");
			b.Output(Join(b, viaduct, FallenBlocks(b, "Ruins/Viaduct", ViaductInputs, 1.3f, 200)));
		}

		// ---- the sea lighthouse

		private static readonly string[] LighthouseInputs = { "Ground", "Seed", "Height", "Base Radius", "Top Radius" };

		/// A lighthouse on a sea cliff (Ruins/Sea Lighthouse), the sea towards +z: its tower Height tall, broken open on
		/// the seaward side over its spiral stair, the lamp room's frame open to the sky, the keeper's cottage roofless
		/// beside it, the blocks strewn towards the sea
		private static void SeaLighthouse(GraphBuilder b)
		{
			RuinInputs(b);
			CityGraphs.Param(b, "Height", ValueKind.Float, 28f, "The tower's height (m)", 16, 40, true);
			CityGraphs.Param(b, "Base Radius", ValueKind.Float, 4.6f, "The tower's radius at its foot (m)", 3, 7, true);
			CityGraphs.Param(b, "Top Radius", ValueKind.Float, 3.3f, "The tower's radius at its top (m)", 2, 6, true);
			GraphBuilder.NodeRef light = Ruin(b, "Ruins/Sea Lighthouse", LighthouseInputs, 0, "Lighthouse");
			b.Output(Join(b, light, FallenBlocks(b, "Ruins/Sea Lighthouse", LighthouseInputs, 1.1f, 210)));
		}

		// ---- the launch gantry

		private static readonly string[] GantryInputs = { "Ground", "Seed", "Height", "Pad Size", "Crawlerway" };

		/// A launch gantry (Ruins/Launch Gantry): its rusted tower Height tall beside a cracked pad Pad Size square with its
		/// blast pit, the service arms, one fallen, and the crawlerway running Crawlerway metres off along +x. The pad and
		/// tower are its body; the crawlerway lies on the ground (Draped) and the blocks off the pad stand on it (Rooted),
		/// so it fits whatever ground it is placed on (Majeric, 2026-11-20)
		private static void LaunchGantry(GraphBuilder b)
		{
			RuinInputs(b);
			CityGraphs.Param(b, "Height", ValueKind.Float, 80f, "The tower's height (m)", 40, 100, true);
			CityGraphs.Param(b, "Pad Size", ValueKind.Float, 56f, "The pad's side (m)", 36, 80, true);
			CityGraphs.Param(b, "Crawlerway", ValueKind.Float, 200f, "How far the crawlerway runs off (m)", 0, 300, true);
			GraphBuilder.NodeRef gantry = Ruin(b, "Ruins/Launch Gantry", GantryInputs, GantryNode.Body, "Gantry");
			GraphBuilder.NodeRef crawlerway = Ruin(b, "Ruins/Launch Gantry", GantryInputs, GantryNode.Crawlerway, "Draped: Crawlerway");
			b.Output(Join(b, gantry, crawlerway, BlocksOnIt(b, "Ruins/Launch Gantry", GantryInputs, 1.0f, 270), FallenBlocks(b, "Ruins/Launch Gantry", GantryInputs, 1.0f, 220)));
		}

		// ---- the arcology frame

		private static readonly string[] ArcologyInputs = { "Ground", "Seed", "Radius", "Rise", "Ribs" };

		/// The ribs of a domed habitat (Ruins/Arcology Frame) Radius across its foot and Rise high, Ribs of them, some
		/// fallen inside, the glass gone; its floor kept clear and mown
		private static void ArcologyFrame(GraphBuilder b)
		{
			RuinInputs(b);
			CityGraphs.Param(b, "Radius", ValueKind.Float, 110f, "The dome's radius at its foot (m)", 60, 130, true);
			CityGraphs.Param(b, "Rise", ValueKind.Float, 62f, "The dome's height (m)", 30, 90, true);
			CityGraphs.Param(b, "Ribs", ValueKind.Int, 20, "How many ribs", 8, 32, true);
			GraphBuilder.NodeRef frame = Ruin(b, "Ruins/Arcology Frame", ArcologyInputs, 0, "Arcology");
			b.Output(Join(b, frame, FallenBlocks(b, "Ruins/Arcology Frame", ArcologyInputs, 1.4f, 230)));
		}

		// ---- the hill castle

		private static readonly string[] CastleInputs = { "Ground", "Seed", "Radius", "Wall Height", "Keep Height" };

		/// A ruined castle on a hilltop (Ruins/Hill Castle), its gate towards +z: the curtain wall about Radius out
		/// with its towers, some fallen, a breach, the gatehouse and its ramp down the hill, the broken keep at the
		/// back, the court kept clear; its blocks strewn down the slopes
		private static void HillCastle(GraphBuilder b)
		{
			RuinInputs(b);
			CityGraphs.Param(b, "Radius", ValueKind.Float, 30f, "How far out the curtain wall stands (m)", 15, 60, true);
			CityGraphs.Param(b, "Wall Height", ValueKind.Float, 8f, "The curtain wall's height (m)", 4, 16, true);
			CityGraphs.Param(b, "Keep Height", ValueKind.Float, 22f, "The keep's height (m)", 10, 40, true);
			GraphBuilder.NodeRef castle = Ruin(b, "Ruins/Hill Castle", CastleInputs, 0, "Castle");
			b.Output(Join(b, castle, FallenBlocks(b, "Ruins/Hill Castle", CastleInputs, 1.3f, 240)));
		}

		// ---- the step pyramid

		private static readonly string[] PyramidInputs = { "Ground", "Seed", "Height", "Base", "Tiers" };

		/// A stepped temple pyramid in the rainforest (Ruins/Step Pyramid), its stair up the +z face: Tiers weathered
		/// tiers from a square Base wide up to the platform Height over the ground, the shrine and its roof comb on top,
		/// its terraces kept clear; its fallen casing round the foot, and stones fallen on its tiers and stair
		private static void StepPyramid(GraphBuilder b)
		{
			RuinInputs(b);
			CityGraphs.Param(b, "Height", ValueKind.Float, 36f, "The platform's height over the ground (m)", 12, 70, true);
			CityGraphs.Param(b, "Base", ValueKind.Float, 72f, "The foot's side (m)", 30, 140, true);
			CityGraphs.Param(b, "Tiers", ValueKind.Int, 9, "How many tiers", 3, 14, true);
			GraphBuilder.NodeRef pyramid = Ruin(b, "Ruins/Step Pyramid", PyramidInputs, 0, "Pyramid");
			b.Output(Join(b, pyramid, BlocksOnIt(b, "Ruins/Step Pyramid", PyramidInputs, 1.2f, 280), FallenBlocks(b, "Ruins/Step Pyramid", PyramidInputs, 1.2f, 250)));
		}

		// ---- the mountain temple

		private static readonly string[] TempleInputs = { "Ground", "Seed", "Snow" };

		/// A monastery high on a mountainside (Ruins/Mountain Temple), the slope falling towards +z: three whitewashed
		/// halls stepping up it under maroon bands, one roofless, stupas, a zig-zag stair up from below, prayer flags;
		/// Snow (0..1) on its ledges; its fallen blocks below the broken walls. It follows the contour of whatever ground
		/// it is placed on (Majeric, 2026-11-20), so it is all ground parts (Ada3DGroundMarks): each hall, each footing,
		/// each stupa and flag pole, and each fallen block stands on its own ground (Rooted); the stair lies on it (Draped)
		private static void MountainTemple(GraphBuilder b)
		{
			RuinInputs(b);
			CityGraphs.Param(b, "Snow", ValueKind.Float, 0.6f, "How much snow lies on its ledges (0..1)", 0, 1, true);
			const string Kind = "Ruins/Mountain Temple";
			b.Output(Join(b,
				Ruin(b, Kind, TempleInputs, TempleNode.Halls, "Rooted: Halls"),
				Ruin(b, Kind, TempleInputs, TempleNode.FootingsA, "Rooted: Footings"),
				Ruin(b, Kind, TempleInputs, TempleNode.FootingsB, "Rooted: Footings between"),
				Ruin(b, Kind, TempleInputs, TempleNode.Stairs, "Draped: Stair"),
				Ruin(b, Kind, TempleInputs, TempleNode.Stupas, "Rooted: Stupas and flag poles"),
				FallenBlocks(b, Kind, TempleInputs, 1.0f, 260)));
		}
	}
}
