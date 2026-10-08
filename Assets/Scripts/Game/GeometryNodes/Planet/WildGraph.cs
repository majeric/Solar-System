using GeometryNodes;

namespace Heliopause.GeometryNodes
{
	/// The wild on a planet (td-ha-wild; Majeric, 2026-10-06: Humble Abode's decoration in Geometry Nodes): the ground
	/// round where the graph stands as cells (Terrain/Planet Cells), trees grown on them by Kerr's seeding (Majeric:
	/// "Kerr's seeding is the way to go for forests") where the land-use map has woods, the ground is gentle and above
	/// the sea, each the wild's own tree for its climate and wetness (Terrain/Wild Plants), the oldest tallest. One square
	/// of ground for now, with the wild's bushes, rocks and ground plants under and between the trees; its streaming by
	/// cells comes after.
	public static class WildGraph
	{
		public static void Build(GraphBuilder b)
		{
			b.Parameter("Size", ValueKind.Float, 160f, 20, 400, true, "The square of ground the wild covers (m), centred where the graph stands")
				.Parameter("Spacing", ValueKind.Float, 7f, 2, 15, true, "Between the cells a tree can grow in (m): about a crown (the wild's trees are 10-24 m tall, their crowns 6-10 m across: at 3 m they piled into one mass)")
				.Parameter("Initial Trees", ValueKind.Int, 12, 1, 60, true, "The first trees: each grows into a stand")
				.Parameter("Seed Radius", ValueKind.Float, 18f, 3, 50, true, "How far (m) a tree drops its seed: small gives tight clumps, large a looser wood (two or three cells)")
				.Parameter("Seed Strength", ValueKind.Float, 0.15f, 0.01f, 1, true, "Seed each tree drops per round")
				.Parameter("Decay", ValueKind.Float, 0.2f, 0, 1, true, "Share of the seed on the ground lost each round")
				.Parameter("Target Cover", ValueKind.Float, 0.45f, 0.02f, 1, true, "Stop growing once trees cover this share of the ground they can grow on")
				.Parameter("Steepest Slope", ValueKind.Float, 32f, 0, 90, true, "No trees on ground steeper than this (degrees)")
				.Parameter("Understorey Spacing", ValueKind.Float, 2.5f, 1, 8, true, "Between the cells a bush, rock or ground plant can stand in (m); how many do is the land's density")
				.Parameter("Trunk Clearance", ValueKind.Float, 1.5f, 0, 5, true, "How far (m) bushes, rocks and ground plants keep from the trees' trunks")
				.Parameter("Seed", ValueKind.Int, 0, 0, 1000, true, "Another wild from the same settings (a place's own number)");

			GraphBuilder.NodeRef cells = b.Node("Terrain/Planet Cells").FromInput("Size", "Size").FromInput("Spacing", "Spacing").FromInput("Seed", "Seed").Label("Ground cells");

			// Where a tree can grow: gentle ground above the sea, and in the woods as often as the land-use map has them
			GraphBuilder.NodeRef slope = b.Node("Input/Named Attribute").Set("Name", "slope");
			GraphBuilder.NodeRef gentle = b.Node("Utility/Compare").Setting("Operation", "Less Than").FromInput("Steepest Slope", "B").From(slope, "Attribute", "A").Label("Gentle");
			GraphBuilder.NodeRef height = b.Node("Input/Named Attribute").Set("Name", "height");
			GraphBuilder.NodeRef dry = b.Node("Utility/Compare").Setting("Operation", "Greater Than").Set("B", 1f).From(height, "Attribute", "A").Label("Above the sea");
			GraphBuilder.NodeRef wood = b.Node("Input/Named Attribute").Set("Name", "wood");
			GraphBuilder.NodeRef chance = b.Node("Input/Random Value").FromInput("Seed", "Seed");
			GraphBuilder.NodeRef wooded = b.Node("Utility/Compare").Setting("Operation", "Less Than").From(chance, "Value", "A").From(wood, "Attribute", "B").Label("In the woods");
			GraphBuilder.NodeRef ground = b.Node("Utility/Boolean Math").Setting("Operation", "And").From(gentle, "Result", "A").From(dry, "Result", "B");
			GraphBuilder.NodeRef canGrow = b.Node("Utility/Boolean Math").Setting("Operation", "And").From(ground, "Result", "A").From(wooded, "Result", "B").Label("Can grow");

			GraphBuilder.NodeRef forest = b.Node("Terrain/Kerr Seeding").From(cells, "Points", "Cells").From(canGrow, "Result", "Can Grow")
				.FromInput("Initial Trees", "Initial Trees").FromInput("Seed Radius", "Seed Radius").FromInput("Seed Strength", "Seed Strength")
				.FromInput("Decay", "Decay").FromInput("Target Cover", "Target Cover").FromInput("Seed", "Seed").Label("Kerr seeding");

			// The wild's own trees for each cell's climate and wetness (the planet's catalogue: Fair Weather's models on
			// Humble Abode), the oldest tallest
			GraphBuilder.NodeRef trees = b.Node("Terrain/Wild Plants").From(forest, "Trees", "Points").Set("Kind", "Tree").FromInput("Seed", "Seed").Label("Trees");

			// Under and between them: bushes, rocks and ground plants on a finer grid, clear of the trunks, as thick as
			// the band and the land there have them (Terrain/Wild Plants' Cell Area thins them to the density)
			GraphBuilder.NodeRef fine = b.Node("Terrain/Planet Cells").FromInput("Size", "Size").FromInput("Understorey Spacing", "Spacing").Set("Jitter", 1f).FromInput("Seed", "Seed").Label("Understorey cells");
			GraphBuilder.NodeRef position = b.Node("Input/Position");
			GraphBuilder.NodeRef trunk = b.Node("Sample/Geometry Proximity").Setting("Target Element", "Points").From(forest, "Trees", "Target").From(position, "Position", "Source Position");
			GraphBuilder.NodeRef near = b.Node("Utility/Compare").Setting("Operation", "Less Than").From(trunk, "Distance", "A").FromInput("Trunk Clearance", "B").Label("By a trunk");
			GraphBuilder.NodeRef clear = b.Node("Geometry/Delete Geometry").From(fine, "Points", "Geometry").From(near, "Result", "Selection").Label("Clear of the trunks");
			GraphBuilder.NodeRef area = b.Node("Utility/Math").Setting("Operation", "Multiply").FromInput("Understorey Spacing", "A").FromInput("Understorey Spacing", "B").Label("Each cell's ground");
			GraphBuilder.NodeRef Under(string kind) => b.Node("Terrain/Wild Plants").From(clear, "Geometry", "Points").Set("Kind", kind).From(area, "Value", "Cell Area").FromInput("Seed", "Seed").Label(kind == "Ground" ? "Ground plants" : kind + "s");
			GraphBuilder.NodeRef all = b.Node("Geometry/Join Geometry").From(trees, "Instances", "Geometry 1").From(Under("Bush"), "Instances", "Geometry 2").From(Under("Rock"), "Instances", "Geometry 3").From(Under("Ground"), "Instances", "Geometry 4").Label("The wild");
			b.Output(all, "Geometry");
		}

	}
}
