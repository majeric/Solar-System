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

		/// The inputs every ruin graph has: the ground under it, its seed, the planet's radius (0: flat)
		private static void RuinInputs(GraphBuilder b) =>
			b.Parameter("Ground", ValueKind.Geometry, null, tooltip: "The ground under the ruin, a mesh in its frame (y up); none: flat ground")
				.Parameter("Seed", ValueKind.Int, 0)
				.Parameter("Planet Radius", ValueKind.Float, 0f, tooltip: "The planet's radius (m), for ruins long enough to follow its curve; 0 for flat ground");

		/// Fallen blocks on a node's points (Rubble): stone in a shade by the seed, weathered on top, each tumbled its own
		/// way and sized about size times a 0.8 x 0.45 x 0.55 m block
		private static GraphBuilder.NodeRef RubbleBlocks(GraphBuilder b, GraphBuilder.NodeRef node, string port, float size, int salt)
		{
			GraphBuilder.NodeRef stone = StoneColour(b, salt);
			GraphBuilder.NodeRef block = TopBlock(b, new Vector3(0.8f, 0.45f, 0.55f) * size, Vector3.zero, stone, RuinWriter.Weathering);
			GraphBuilder.NodeRef blocks = b.Node("Point/Instance on Points").From(node, port, "Points").From(block, "Geometry", "Instance")
				.From(RndEach(b, salt + 1, new Vector3(-25, 0, -25), new Vector3(25, 360, 25)), "Value", "Rotation")
				.From(RndEach(b, salt + 2, new Vector3(0.5f, 0.6f, 0.6f), new Vector3(1.5f, 1.3f, 1.4f)), "Value", "Scale").Label("Fallen blocks");
			return b.Node("Mesh/Set Material").Set("Material Index", Stone).From(b.Node("Point/Realize Instances").From(blocks, "Instances", "Geometry"), "Geometry", "Geometry");
		}

		// ---- the collapsed viaduct

		/// A stone viaduct across a valley (Ruins/Viaduct): Length between its abutments, its deck at Deck Level over
		/// the frame's origin, arches of about Span, Width across, a run of Fallen spans down in the valley with their
		/// blocks strewn under them
		private static void Viaduct(GraphBuilder b)
		{
			RuinInputs(b);
			b.Parameter("Length", ValueKind.Float, 220f, 60, 420, hasRange: true).Parameter("Deck Level", ValueKind.Float, 30f)
				.Parameter("Span", ValueKind.Float, 18f, 10, 30, hasRange: true).Parameter("Width", ValueKind.Float, 7f, 4, 12, hasRange: true)
				.Parameter("Fallen", ValueKind.Int, 2, 0, 5, hasRange: true);
			GraphBuilder.NodeRef viaduct = b.Node("Ruins/Viaduct").FromInput("Ground", "Ground").FromInput("Seed", "Seed").FromInput("Planet Radius", "Planet Radius")
				.FromInput("Length", "Length").FromInput("Deck Level", "Deck Level").FromInput("Span", "Span").FromInput("Width", "Width").FromInput("Fallen", "Fallen")
				.Label("Viaduct");
			b.Output(Join(b, viaduct, RubbleBlocks(b, viaduct, "Rubble", 1.3f, 200)));
		}

		// ---- the sea lighthouse

		/// A lighthouse on a sea cliff (Ruins/Sea Lighthouse), the sea towards +z: its tower Height tall, broken open on
		/// the seaward side over its spiral stair, the lamp room's frame open to the sky, the keeper's cottage roofless
		/// beside it, the blocks strewn towards the sea
		private static void SeaLighthouse(GraphBuilder b)
		{
			RuinInputs(b);
			b.Parameter("Height", ValueKind.Float, 28f, 16, 40, hasRange: true).Parameter("Base Radius", ValueKind.Float, 4.6f, 3, 7, hasRange: true)
				.Parameter("Top Radius", ValueKind.Float, 3.3f, 2, 6, hasRange: true);
			GraphBuilder.NodeRef light = b.Node("Ruins/Sea Lighthouse").FromInput("Ground", "Ground").FromInput("Seed", "Seed").FromInput("Height", "Height")
				.FromInput("Base Radius", "Base Radius").FromInput("Top Radius", "Top Radius").Label("Lighthouse");
			b.Output(Join(b, light, RubbleBlocks(b, light, "Rubble", 1.1f, 210)));
		}

		// ---- the launch gantry

		/// A launch gantry (Ruins/Launch Gantry): its rusted tower Height tall beside a cracked pad Pad Size square with its
		/// blast pit, the service arms, one fallen, and the crawlerway running Crawlerway metres off along +x
		private static void LaunchGantry(GraphBuilder b)
		{
			RuinInputs(b);
			b.Parameter("Height", ValueKind.Float, 80f, 40, 100, hasRange: true).Parameter("Pad Size", ValueKind.Float, 56f, 36, 80, hasRange: true)
				.Parameter("Crawlerway", ValueKind.Float, 200f, 0, 300, hasRange: true);
			GraphBuilder.NodeRef gantry = b.Node("Ruins/Launch Gantry").FromInput("Ground", "Ground").FromInput("Seed", "Seed").FromInput("Height", "Height")
				.FromInput("Pad Size", "Pad Size").FromInput("Crawlerway", "Crawlerway").Label("Gantry");
			b.Output(Join(b, gantry, RubbleBlocks(b, gantry, "Rubble", 1.0f, 220)));
		}

		// ---- the arcology frame

		/// The ribs of a domed habitat (Ruins/Arcology Frame) Radius across its foot and Rise high, Ribs of them, some
		/// fallen inside, the glass gone; its floor kept clear and mown
		private static void ArcologyFrame(GraphBuilder b)
		{
			RuinInputs(b);
			b.Parameter("Radius", ValueKind.Float, 110f, 60, 130, hasRange: true).Parameter("Rise", ValueKind.Float, 62f, 30, 90, hasRange: true)
				.Parameter("Ribs", ValueKind.Int, 20, 8, 32, hasRange: true);
			GraphBuilder.NodeRef frame = b.Node("Ruins/Arcology Frame").FromInput("Ground", "Ground").FromInput("Seed", "Seed").FromInput("Radius", "Radius")
				.FromInput("Rise", "Rise").FromInput("Ribs", "Ribs").Label("Arcology");
			b.Output(Join(b, frame, RubbleBlocks(b, frame, "Rubble", 1.4f, 230)));
		}

		// ---- the hill castle

		/// A ruined castle on a hilltop (Ruins/Hill Castle), its gate towards +z: the curtain wall about Radius out
		/// with its towers, some fallen, a breach, the gatehouse and its ramp down the hill, the broken keep at the
		/// back, the court kept clear; its blocks strewn down the slopes
		private static void HillCastle(GraphBuilder b)
		{
			RuinInputs(b);
			b.Parameter("Radius", ValueKind.Float, 30f, 15, 60, hasRange: true).Parameter("Wall Height", ValueKind.Float, 8f, 4, 16, hasRange: true)
				.Parameter("Keep Height", ValueKind.Float, 22f, 10, 40, hasRange: true);
			GraphBuilder.NodeRef castle = b.Node("Ruins/Hill Castle").FromInput("Ground", "Ground").FromInput("Seed", "Seed").FromInput("Radius", "Radius")
				.FromInput("Wall Height", "Wall Height").FromInput("Keep Height", "Keep Height").Label("Castle");
			b.Output(Join(b, castle, RubbleBlocks(b, castle, "Rubble", 1.3f, 240)));
		}

		// ---- the step pyramid

		/// A stepped temple pyramid in the rainforest (Ruins/Step Pyramid), its stair up the +z face: Tiers weathered
		/// tiers from a square Base wide up to the platform Height over the ground, the shrine and its roof comb on top,
		/// its terraces kept clear; its fallen casing round the foot
		private static void StepPyramid(GraphBuilder b)
		{
			RuinInputs(b);
			b.Parameter("Height", ValueKind.Float, 36f, 12, 70, hasRange: true).Parameter("Base", ValueKind.Float, 72f, 30, 140, hasRange: true)
				.Parameter("Tiers", ValueKind.Int, 9, 3, 14, hasRange: true);
			GraphBuilder.NodeRef pyramid = b.Node("Ruins/Step Pyramid").FromInput("Ground", "Ground").FromInput("Seed", "Seed").FromInput("Height", "Height")
				.FromInput("Base", "Base").FromInput("Tiers", "Tiers").Label("Pyramid");
			b.Output(Join(b, pyramid, RubbleBlocks(b, pyramid, "Rubble", 1.2f, 250)));
		}

		// ---- the mountain temple

		/// A monastery high on a mountainside (Ruins/Mountain Temple), the slope falling towards +z: three whitewashed
		/// halls stepping up it under maroon bands, one roofless, stupas, a zig-zag stair up from below, prayer flags;
		/// Snow (0..1) on its ledges; its fallen blocks below the broken walls
		private static void MountainTemple(GraphBuilder b)
		{
			RuinInputs(b);
			b.Parameter("Snow", ValueKind.Float, 0.6f, 0, 1, hasRange: true);
			GraphBuilder.NodeRef temple = b.Node("Ruins/Mountain Temple").FromInput("Ground", "Ground").FromInput("Seed", "Seed").FromInput("Snow", "Snow")
				.Label("Temple");
			b.Output(Join(b, temple, RubbleBlocks(b, temple, "Rubble", 1.0f, 260)));
		}
	}
}
