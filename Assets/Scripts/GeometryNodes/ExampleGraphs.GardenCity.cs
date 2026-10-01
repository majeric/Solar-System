using UnityEngine;

namespace GeometryNodes
{
	public static partial class ExampleGraphs
	{
		/// Fair Weather's garden city in miniature: Voronoi districts with paths between them, each cut into lots,
		/// and every lot run through one body graph (For Each Region) that sets a white building with a roof garden
		/// on a lawn and plants trees clear of the building's footprint
		public static void GardenCity(GraphBuilder b)
		{
			b.Parameter("Size", ValueKind.Float, 40f, 20, 80, true)
				.Parameter("District Spacing", ValueKind.Float, 11f, 6, 20, true)
				.Parameter("Path Width", ValueKind.Float, 2.5f, 1, 5, true)
				.Parameter("Lot Size", ValueKind.Float, 12f, 5, 20, true)
				.Parameter("Seed", ValueKind.Int, 3);

			var size = b.Node("Utility/Combine XYZ").FromInput("Size", "X").FromInput("Size", "Z");
			var land = b.Node("Mesh/Grid").FromInput("Size", "Size X").FromInput("Size", "Size Y").Label("The land");
			var seeds = b.Node("Point/Distribute Points on Faces").Setting("Mode", "Poisson Disk").Set("Density Max", 1f)
				.FromInput("District Spacing", "Distance Min").FromInput("Seed", "Seed").From(land, "Mesh", "Mesh").Label("District centres");
			var districts = b.Node("Region/Voronoi Regions").From(seeds, "Points", "Points").From(size, "Vector", "Boundary Size")
				.FromInput("Path Width", "Gap").Label("Districts, paths between");
			var lots = b.Node("Region/Split Lots").Set("Max Depth", 3).Set("Jitter", 0.4f).Set("Gap", 1f)
				.FromInput("Lot Size", "Min Size").FromInput("Seed", "Seed").From(districts, "Regions", "Regions").Label("Cut into lots");
			// The paths are the gaps between lots: whatever ground the city stands on shows through
			var city = b.Node("Group/For Each Region").Set("Graph", GardenLot()).From(lots, "Regions", "Regions").Label("Build each lot");
			b.Output(city);
		}

		/// For Each Region's body for GardenCity: one lot. The lawn is the lot itself; the building is the lot
		/// shrunk and extruded to a height hashed from the lot's seed, white with a planted roof; trees are
		/// scattered on the lawn, kept 0.7 m clear of the building's footprint and of the lot's edge (the Region
		/// carries its outline as a curve, which Footprint Exclusion also keeps clear of).
		private static GeometryGraph GardenLot()
		{
			var b = GraphBuilder.New("Garden Lot");
			b.Graph.hideFlags = HideFlags.DontSave;
			b.Parameter("Region", ValueKind.Geometry, null).Parameter("Seed", ValueKind.Int, 0);

			var lawnUp = b.Node("Geometry/Transform").Set("Translation", new Vector3(0, 0.02f, 0)).FromInput("Region", "Geometry");
			var lawn = b.Node("Mesh/Set Color").Set("Color", Grass).From(lawnUp, "Geometry", "Geometry").Label("Lawn");

			var footprint = b.Node("Mesh/Scale Faces").Set("Scale", 0.45f).FromInput("Region", "Mesh").Label("Building footprint");
			var height = b.Node("Input/Random Value").Set("Min", 3f).Set("Max", 10f).FromInput("Seed", "Seed");
			var building = b.Node("Mesh/Extrude Faces").From(footprint, "Mesh", "Mesh").From(height, "Value", "Offset Scale");
			var white = b.Node("Mesh/Set Color").Set("Color", White).From(building, "Mesh", "Geometry");
			var roof = b.Node("Mesh/Set Color").Set("Color", Planting).From(white, "Geometry", "Geometry").From(building, "Top", "Selection")
				.Label("Roof garden");

			var spots = b.Node("Point/Distribute Points on Faces").Set("Density", 0.15f).FromInput("Region", "Mesh").FromInput("Seed", "Seed");
			var clear = b.Node("Region/Footprint Exclusion").Set("Margin", 0.7f).From(spots, "Points", "Geometry").From(footprint, "Mesh", "Footprint")
				.Label("Keep clear of the building");
			var crown = b.Node("Mesh/Cone").Set("Vertices", 7).Set("Radius Bottom", 0.9f).Set("Depth", 2.6f);
			var crownUp = b.Node("Geometry/Transform").Set("Translation", new Vector3(0, 2.3f, 0)).From(crown, "Mesh", "Geometry");
			var crownColour = b.Node("Mesh/Set Color").Set("Color", Planting).From(crownUp, "Geometry", "Geometry");
			var trunk = b.Node("Mesh/Cylinder").Set("Vertices", 5).Set("Radius", 0.12f).Set("Depth", 1.2f);
			var trunkUp = b.Node("Geometry/Transform").Set("Translation", new Vector3(0, 0.6f, 0)).From(trunk, "Mesh", "Geometry");
			var trunkColour = b.Node("Mesh/Set Color").Set("Color", Wood).From(trunkUp, "Geometry", "Geometry");
			var tree = b.Node("Geometry/Join Geometry").From(crownColour, "Geometry", "Geometry 1").From(trunkColour, "Geometry", "Geometry 2");
			var upright = b.Node("Input/Vector");
			var trees = b.Node("Point/Instance on Points").From(clear, "Geometry", "Points").From(tree, "Geometry", "Instance")
				.From(upright, "Value", "Rotation").Label("Trees");

			b.Output(b.Node("Geometry/Join Geometry").From(lawn, "Geometry", "Geometry 1").From(roof, "Geometry", "Geometry 2")
				.From(trees, "Instances", "Geometry 3"));
			return b.Graph;
		}
	}
}
