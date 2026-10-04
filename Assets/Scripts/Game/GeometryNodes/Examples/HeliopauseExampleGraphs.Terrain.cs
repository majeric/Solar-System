using UnityEngine;
using GeometryNodes;
using static GeometryNodes.ExampleGraphs;

namespace Heliopause.GeometryNodes
{
	public static partial class HeliopauseExampleGraphs
	{
		public static readonly Color Needles = new(0.20f, 0.42f, 0.24f);

		/// A forest grown by Kerr's seeding (Majeric, 2026-10-01; docs/procedural-trees "Seeding"): noise hills, the
		/// ground's vertices as the cells, trees only where it's gentle (Slope under Steepest Slope) and below the Tree Line
		/// (a fraction of the hills' height).
		/// Six first trees grow into stands that fill in and join, stopping at 40% cover; each tree is jittered within its
		/// cell and dropped back onto the ground, the oldest biggest.
		public static void KerrForest(GraphBuilder b)
		{
			// Sliders to play with (Majeric): Kerr's parameters, where trees may grow, and the hills
			b.Parameter("Initial Trees", ValueKind.Int, 6, 1, 40, true, "The first trees: each grows into a stand, so this sets roughly how many stands you get")
				.Parameter("Seed Radius", ValueKind.Float, 2.2f, 0.7f, 8, true, "How far (m) a tree drops its seed: small gives tight clumps, large a looser wood with gaps")
				.Parameter("Seed Strength", ValueKind.Float, 0.15f, 0.01f, 1, true, "Seed each tree drops per round: high fills every seeded cell at once, giving round blobs")
				.Parameter("Decay", ValueKind.Float, 0.2f, 0, 1, true, "Share of the seed on the ground lost each round: high keeps stands small and patchy")
				.Parameter("Target Cover", ValueKind.Float, 0.4f, 0.02f, 1, true, "Stop growing once trees cover this share of the ground they can grow on")
				.Parameter("Forest Seed", ValueKind.Int, 7, 0, 100, true, "Another forest from the same settings")
				.Parameter("Steepest Slope", ValueKind.Float, 30f, 0, 90, true, "No trees on ground steeper than this (degrees)")
				.Parameter("Tree Line", ValueKind.Float, 0.78f, 0, 1, true, "No trees above this share of the hills' height")
				.Parameter("Hill Height", ValueKind.Float, 7f, 0, 20, true, "How tall the hills are (m)")
				.Parameter("Hill Seed", ValueKind.Int, 4, 0, 100, true, "Other hills from the same settings");
			var ground = b.Node("Terrain/Heightfield").Set("Size X", 40f).Set("Size Y", 40f).Set("Vertices X", 61).Set("Vertices Y", 61)
				.FromInput("Hill Height", "Height").Set("Scale", 0.05f).FromInput("Hill Seed", "Seed").Label("Hills");
			var grass = b.Node("Mesh/Set Color").Set("Color", Grass).From(ground, "Mesh", "Geometry");

			// Where trees can grow: not steep, and not on the tops
			var slope = b.Node("Terrain/Slope");
			var gentle = b.Node("Utility/Compare").Setting("Operation", "Less Than").FromInput("Steepest Slope", "B").From(slope, "Angle", "A").Label("Gentle");
			var height = b.Node("Input/Named Attribute").Set("Name", "height");
			var low = b.Node("Utility/Compare").Setting("Operation", "Less Than").FromInput("Tree Line", "B").From(height, "Attribute", "A").Label("Below the tree line");
			var canGrow = b.Node("Utility/Boolean Math").Setting("Operation", "And").From(gentle, "Result", "A").From(low, "Result", "B");
			var forest = b.Node("Terrain/Kerr Seeding").From(ground, "Mesh", "Cells").From(canGrow, "Result", "Can Grow")
				.FromInput("Initial Trees", "Initial Trees").FromInput("Seed Radius", "Seed Radius").FromInput("Seed Strength", "Seed Strength")
				.FromInput("Decay", "Decay").FromInput("Target Cover", "Target Cover").FromInput("Forest Seed", "Seed").Label("Kerr seeding");

			// Off the grid: each tree nudged within its cell, then dropped back onto the ground
			var nudge = b.Node("Input/Random Value").Setting("Type", "Vector").Set("Min Vector", new Vector3(-0.3f, 0, -0.3f)).Set("Max Vector", new Vector3(0.3f, 0, 0.3f)).Set("Seed", 8);
			var nudged = b.Node("Geometry/Set Position").From(forest, "Trees", "Geometry").From(nudge, "Value", "Offset");
			var position = b.Node("Input/Position");
			var above = b.Node("Utility/Vector Math").Setting("Operation", "Add").Set("B", new Vector3(0, 20, 0)).From(position, "Position", "A");
			var drop = b.Node("Sample/Raycast").Set("Ray Length", 40f).From(ground, "Mesh", "Target Geometry").From(above, "Vector", "Source Position");
			var seated = b.Node("Geometry/Set Position").From(nudged, "Geometry", "Geometry").From(drop, "Hit Position", "Position").From(drop, "Is Hit", "Selection").Label("On the ground");

			// A low-poly conifer, sized by age: the first trees biggest
			var trunk = Paint(b, b.Node("Geometry/Transform").Set("Translation", new Vector3(0, 0.6f, 0)).From(b.Node("Mesh/Cylinder").Set("Vertices", 6).Set("Radius", 0.12f).Set("Depth", 1.2f), "Mesh", "Geometry"), Wood);
			var crown = b.Node("Geometry/Transform").Set("Translation", new Vector3(0, 2.3f, 0)).From(b.Node("Mesh/Cone").Set("Vertices", 7).Set("Radius Bottom", 0.95f).Set("Radius Top", 0f).Set("Depth", 2.6f), "Mesh", "Geometry");
			var top = b.Node("Geometry/Transform").Set("Translation", new Vector3(0, 3.4f, 0)).From(b.Node("Mesh/Cone").Set("Vertices", 7).Set("Radius Bottom", 0.65f).Set("Radius Top", 0f).Set("Depth", 1.6f), "Mesh", "Geometry");
			var age = b.Node("Input/Named Attribute").Set("Name", "age");
			var size = b.Node("Utility/Map Range").Set("To Min", 0.55f).Set("To Max", 1.2f).From(age, "Attribute", "Value");
			var scale = b.Node("Utility/Combine XYZ").From(size, "Result", "X").From(size, "Result", "Y").From(size, "Result", "Z");
			var turn = b.Node("Input/Random Value").Setting("Type", "Vector").Set("Min Vector", Vector3.zero).Set("Max Vector", new Vector3(0, 360, 0)).Set("Seed", 9);
			var needles = Paint(b, b.Node("Geometry/Join Geometry").From(crown, "Geometry", "Geometry 1").From(top, "Geometry", "Geometry 2"), Needles);
			var tree = b.Node("Geometry/Join Geometry").From(trunk, "Geometry", "Geometry 1").From(needles, "Geometry", "Geometry 2");
			var trees = b.Node("Point/Instance on Points").From(seated, "Geometry", "Points").From(tree, "Geometry", "Instance").From(scale, "Vector", "Scale").From(turn, "Value", "Rotation");

			b.Output(b.Node("Geometry/Join Geometry").From(grass, "Geometry", "Geometry 1").From(trees, "Instances", "Geometry 2"));
		}

		private static GraphBuilder.NodeRef Paint(GraphBuilder b, GraphBuilder.NodeRef geometry, Color colour) =>
			b.Node("Mesh/Set Color").Set("Color", colour).From(geometry, "Geometry", "Geometry");
	}
}
