using UnityEngine;
using GeometryNodes;
using static GeometryNodes.ExampleGraphs;

namespace Heliopause.GeometryNodes
{
	public static partial class HeliopauseExampleGraphs
	{
		/// Land-use regions: scattered seeds spread out by Lloyd relaxation into even Voronoi cells, then tagged by
		/// growth through neighbours: a city at the middle, suburbs round it, farmland beyond, forest at the edges.
		/// Each cell a low plate in its use's colour, paths between; white blocks of random height on the city's
		/// cells, trees on the forest's. Extra output: Regions (the tagged cells, face attribute "use"), for tests.
		public static void LandUse(GraphBuilder b)
		{
			b.Parameter("Cells", ValueKind.Int, 70, 10, 200, true)
				.Parameter("Relax", ValueKind.Int, 4, 0, 12, true, "Lloyd relaxation steps: 0 shows the raw Voronoi cells")
				.Parameter("Roughness", ValueKind.Float, 0.5f, 0, 2, true, "How ragged the bands between uses are")
				.Parameter("Seed", ValueKind.Int, 3);

			var where = b.Node("Input/Random Value").Setting("Type", "Vector").Set("Min Vector", new Vector3(-23, 0, -23)).Set("Max Vector", new Vector3(23, 0, 23)).FromInput("Seed", "Seed");
			var seeds = b.Node("Mesh/Points").FromInput("Cells", "Count").From(where, "Value", "Position").Label("Scattered seeds");
			var relaxed = b.Node("Region/Lloyd Relax").Set("Boundary Size", new Vector3(48, 0, 48)).From(seeds, "Points", "Points").FromInput("Relax", "Iterations")
				.Label("Spread out evenly");
			var cells = b.Node("Region/Voronoi Regions").Set("Boundary Size", new Vector3(48, 0, 48)).From(relaxed, "Points", "Points").Label("Cells");
			var uses = b.Node("Region/Land Use").Set("Uses", "City, Suburb, Farmland, Forest").Set("Shares", "0.12, 0.28, 0.32, 0.28").Set("Centre", new Vector3(-3, 0, 2))
				.From(cells, "Regions", "Regions").FromInput("Roughness", "Roughness").FromInput("Seed", "Seed").Label("Grown from the middle");

			// The plates: each cell shrunk for the paths between, lifted 15 cm
			var shrunk = b.Node("Mesh/Scale Faces").Set("Scale", 0.9f).From(uses, "Regions", "Mesh");
			var plates = b.Node("Mesh/Extrude Faces").Setting("Individual", true).Set("Offset Scale", 0.15f).From(shrunk, "Mesh", "Mesh").Label("Plates");
			var ground = b.Node("Mesh/Set Color").Set("Color", StoneDark)
				.From(b.Node("Mesh/Grid").Set("Size X", 48f).Set("Size Y", 48f).Set("Vertices X", 2).Set("Vertices Y", 2), "Mesh", "Geometry").Label("Paths");

			GraphBuilder.NodeRef Is(int use) => b.Node("Utility/Compare").Setting("Operation", "Equal").Set("B", (float)use)
				.From(b.Node("Input/Named Attribute").Setting("Type", "Int").Set("Name", LandUseNode.UseAttribute), "Attribute", "A");

			// The city's blocks: one per cell, 4 to 12 m high
			var centres = b.Node("Mesh/Mesh to Points").Setting("Mode", "Faces").From(uses, "Regions", "Mesh").From(Is(0), "Result", "Selection");
			var block = b.Node("Mesh/Set Color").Set("Color", White)
				.From(b.Node("Geometry/Transform").Set("Translation", new Vector3(0, 0.5f, 0)).From(b.Node("Mesh/Cube").Set("Size", Vector3.one), "Mesh", "Geometry"), "Geometry", "Geometry");
			var size = b.Node("Input/Random Value").Setting("Type", "Vector").Set("Min Vector", new Vector3(2.5f, 4, 2.5f)).Set("Max Vector", new Vector3(3.5f, 12, 3.5f)).Set("Seed", 5);
			var blocks = b.Node("Point/Instance on Points").From(centres, "Points", "Points").From(block, "Geometry", "Instance").From(size, "Value", "Scale")
				.From(b.Node("Input/Vector"), "Value", "Rotation").Label("City blocks");

			// The forest's trees
			var spots = b.Node("Point/Distribute Points on Faces").Set("Density", 0.18f).Set("Seed", 6).From(uses, "Regions", "Mesh").From(Is(3), "Result", "Selection");
			var trunk = b.Node("Mesh/Set Color").Set("Color", Wood)
				.From(b.Node("Geometry/Transform").Set("Translation", new Vector3(0, 0.6f, 0)).From(b.Node("Mesh/Cylinder").Set("Vertices", 5).Set("Radius", 0.12f).Set("Depth", 1.2f), "Mesh", "Geometry"), "Geometry", "Geometry");
			var crown = b.Node("Mesh/Set Color").Set("Color", LandUseNode.Colours["Forest"])
				.From(b.Node("Geometry/Transform").Set("Translation", new Vector3(0, 2.4f, 0)).From(b.Node("Mesh/Cone").Set("Vertices", 6).Set("Radius Bottom", 1f).Set("Depth", 3f), "Mesh", "Geometry"), "Geometry", "Geometry");
			var tree = b.Node("Geometry/Join Geometry").From(trunk, "Geometry", "Geometry 1").From(crown, "Geometry", "Geometry 2");
			var treeSize = b.Node("Input/Random Value").Setting("Type", "Vector").Set("Min Vector", Vector3.one * 0.7f).Set("Max Vector", Vector3.one * 1.3f).Set("Seed", 7);
			var trees = b.Node("Point/Instance on Points").From(spots, "Points", "Points").From(tree, "Geometry", "Instance").From(treeSize, "Value", "Scale")
				.From(b.Node("Input/Vector"), "Value", "Rotation").Label("Forest");

			b.Output(b.Node("Geometry/Join Geometry").From(ground, "Geometry", "Geometry 1").From(plates, "Mesh", "Geometry 2").From(blocks, "Instances", "Geometry 3")
				.From(trees, "Instances", "Geometry 4"));
			b.Graph.AddOutput("Regions", ValueKind.Geometry);
			b.Link(uses, "Regions", b.OutputNode, "Regions");
		}
	}
}
