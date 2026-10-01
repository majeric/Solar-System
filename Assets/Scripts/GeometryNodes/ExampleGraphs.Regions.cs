using UnityEngine;

namespace GeometryNodes
{
	public static partial class ExampleGraphs
	{
		/// Voronoi lots from a dozen scattered seeds in a 20 m square, paths between them, each lot raised a
		/// little as a planted bed (a few paved in stone), coloured per region
		public static void RegionsDemo(GraphBuilder b)
		{
			b.Parameter("Seeds", ValueKind.Int, 12, 2, 60, true)
				.Parameter("Path Width", ValueKind.Float, 0.8f, 0, 3, true)
				.Parameter("Bed Height", ValueKind.Float, 0.3f, 0.05f, 2, true)
				.Parameter("Seed", ValueKind.Int, 7);

			var where = b.Node("Input/Random Value").Setting("Type", "Vector").Set("Min Vector", new Vector3(-9, 0, -9)).Set("Max Vector", new Vector3(9, 0, 9)).FromInput("Seed", "Seed");
			var seeds = b.Node("Mesh/Points").FromInput("Seeds", "Count").From(where, "Value", "Position").Label("Scattered seeds");
			var regions = b.Node("Region/Voronoi Regions").Set("Boundary Size", new Vector3(20, 0, 20)).From(seeds, "Points", "Points").FromInput("Path Width", "Gap").Label("Lots with paths between");
			var beds = b.Node("Mesh/Extrude Faces").Setting("Individual", true).From(regions, "Regions", "Mesh").FromInput("Bed Height", "Offset Scale").Label("Raise the beds");

			// Stone edges, a green per region on top, and some regions paved
			var edges = b.Node("Mesh/Set Color").Set("Color", Stone).From(beds, "Mesh", "Geometry");
			var region = b.Node("Input/Named Attribute").Setting("Type", "Int").Set("Name", "region");
			var shade = b.Node("Input/Random Value").Set("Min", 0f).Set("Max", 1f).Set("Seed", 3).From(region, "Attribute", "ID").Label("Per region");
			var green = b.Node("Utility/Mix").Setting("Type", "Color").Set("A", Grass).Set("B", Planting).From(shade, "Value", "Factor");
			var planted = b.Node("Mesh/Set Color").From(edges, "Geometry", "Geometry").From(beds, "Top", "Selection").From(green, "Result", "Color").Label("Planted tops");
			var paved = b.Node("Input/Random Value").Setting("Type", "Bool").Set("Probability", 0.25f).Set("Seed", 9).From(region, "Attribute", "ID");
			var stone = b.Node("Mesh/Set Color").Set("Color", Stone).From(planted, "Geometry", "Geometry").From(paved, "Value", "Selection").Label("Paved lots");

			// The paths: the ground under the lots
			var ground = b.Node("Mesh/Grid").Set("Size X", 20f).Set("Size Y", 20f).Set("Vertices X", 2).Set("Vertices Y", 2);
			var path = b.Node("Mesh/Set Color").Set("Color", StoneDark).From(ground, "Mesh", "Geometry").Label("Paths");
			var join = b.Node("Geometry/Join Geometry").From(path, "Geometry", "Geometry 1").From(stone, "Geometry", "Geometry 2");
			b.Output(join);
		}
	}
}
