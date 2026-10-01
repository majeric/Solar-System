using UnityEngine;

namespace GeometryNodes
{
	public static partial class ExampleGraphs
	{
		/// A small Fair Weather-style town on rolling ground (its plot rises 1 in 10 to the east, with a steep knoll in
		/// the north-west): a main path across and two branches, their decks following the ground and unioned where
		/// they meet; houses on plots set back from the paths (none where the ground is too steep, so the knoll stays
		/// wild), each on a foundation that finds the terrain, one to three floors, a roof garden or a planted crown,
		/// its door facing the nearest path; lamps with real lights, a bench and street trees along the main path; and
		/// shrubs scattered on the ground, kept off the paths and the plots. Everything that stands on the ground
		/// casts onto the scene's colliders (the plot's Unity Terrain), so the graph works on any ground.
		/// Extra outputs for tests: Plots, Paths, Lamps.
		public static void HillTown(GraphBuilder b)
		{
			var main = b.Node("Curve/Curve From Points").Set("Points", "-24,0,-1; -9,0,1.5; 7,0,-1; 24,0,1.5").Label("Main path");
			var north = b.Node("Curve/Curve From Points").Set("Points", "10,0,-0.3; 12,0,10; 9,0,21").Label("North branch");
			var south = b.Node("Curve/Curve From Points").Set("Points", "-12,0,0.8; -14,0,-10; -11,0,-21").Label("South branch");
			var branches = b.Node("Geometry/Join Geometry").From(north, "Curve", "Geometry 1").From(south, "Curve", "Geometry 2");
			var paths = b.Node("Geometry/Join Geometry").From(main, "Curve", "Geometry 1").From(branches, "Geometry", "Geometry 2");

			// The paths: a 4.5 m main path and 3 m branches, one solid where they meet
			var mainDeck = b.Node("Town/Way").Set("Width", 4.5f).From(main, "Curve", "Curve");
			var branchDecks = b.Node("Town/Way").Set("Width", 3f).From(branches, "Geometry", "Curve");
			var decks = b.Node("Mesh/Boolean").Setting("Operation", "Union").From(mainDeck, "Mesh", "Mesh A").From(branchDecks, "Mesh", "Mesh B").Label("Paths joined");

			// Plots 7 x 6.5 m, 2.5 m back from the paths (room for lamps and trees), inside the plot, refused on ground
			// rising over 3 m
			var plots = b.Node("Town/Plots Along Way").Set("Width", 4.5f).Set("Setback", 2.5f).Set("Length", 7f).Set("Depth", 6.5f)
				.Set("Gap Min", 1f).Set("Gap Max", 3f).Set("Max Rise", 3f).Set("Seed", 6).From(paths, "Geometry", "Curve")
				.From(b.Node("Mesh/Grid").Set("Size X", 49f).Set("Size Y", 49f).Set("Vertices X", 2).Set("Vertices Y", 2), "Mesh", "Area").Label("Plots off steep ground");
			var houses = b.Node("Group/For Each Region").Set("Graph", HillHouse()).From(plots, "Plots", "Regions").From(paths, "Geometry", "Paths")
				.Label("A house on each plot");

			// Along the main path: lamps every 22 m on alternating sides, a bench with its bin, street trees
			var lampPost = b.Node("Mesh/Set Color").Set("Color", FloorsNode.White)
				.From(b.Node("Geometry/Transform").Set("Translation", new Vector3(0, 2, 0)).From(b.Node("Mesh/Cylinder").Set("Vertices", 8).Set("Radius", 0.07f).Set("Depth", 4f), "Mesh", "Geometry"), "Geometry", "Geometry");
			var lampHead = b.Node("Mesh/Set Color").Set("Color", FloorsNode.White)
				.From(b.Node("Geometry/Transform").Set("Translation", new Vector3(0, 4.1f, 0)).From(b.Node("Mesh/Cube").Set("Size", new Vector3(0.35f, 0.25f, 0.35f)), "Mesh", "Geometry"), "Geometry", "Geometry");
			var lamp = b.Node("Geometry/Point Light").Set("Position", new Vector3(0, 3.8f, 0)).Set("Color", PointLightNode.WarmWhite).Set("Range", 12f).Set("Intensity", 1.5f)
				.From(b.Node("Geometry/Join Geometry").From(lampPost, "Geometry", "Geometry 1").From(lampHead, "Geometry", "Geometry 2"), "Geometry", "Geometry").Label("A real lamp");
			var lampSpots = b.Node("Town/Along Way").Set("Width", 4.5f).Set("Spacing", 22f).Set("Offset", 0.8f).Set("Clearance", 2.4f)
				.From(main, "Curve", "Curve").From(branches, "Geometry", "Keep Clear").Label("Lamps every 22 m");
			var lamps = b.Node("Point/Instance on Points").From(lampSpots, "Points", "Points").From(lamp, "Geometry", "Instance");

			var seat = b.Node("Geometry/Transform").Set("Translation", new Vector3(0, 0.45f, 0)).From(b.Node("Mesh/Cube").Set("Size", new Vector3(1.8f, 0.1f, 0.5f)), "Mesh", "Geometry");
			var back = b.Node("Geometry/Transform").Set("Translation", new Vector3(0, 0.75f, -0.25f)).From(b.Node("Mesh/Cube").Set("Size", new Vector3(1.8f, 0.45f, 0.08f)), "Mesh", "Geometry");
			var legs = b.Node("Geometry/Transform").Set("Translation", new Vector3(0, 0.2f, 0)).From(b.Node("Mesh/Cube").Set("Size", new Vector3(1.5f, 0.4f, 0.4f)), "Mesh", "Geometry");
			var bin = b.Node("Mesh/Set Color").Set("Color", FloorsNode.White)
				.From(b.Node("Geometry/Transform").Set("Translation", new Vector3(1.6f, 0.4f, 0)).From(b.Node("Mesh/Cylinder").Set("Vertices", 8).Set("Radius", 0.25f).Set("Depth", 0.8f), "Mesh", "Geometry"), "Geometry", "Geometry");
			var bench = b.Node("Geometry/Join Geometry").From(b.Node("Mesh/Set Color").Set("Color", WoodLight)
				.From(b.Node("Geometry/Join Geometry").From(seat, "Geometry", "Geometry 1").From(back, "Geometry", "Geometry 2").From(legs, "Geometry", "Geometry 3"), "Geometry", "Geometry"), "Geometry", "Geometry 1")
				.From(bin, "Geometry", "Geometry 2");
			var benchSpots = b.Node("Town/Along Way").Set("Width", 4.5f).Set("Spacing", 45f).Set("Offset", 1.2f).Setting("Sides", "Right").Set("Clearance", 3.5f)
				.From(main, "Curve", "Curve").From(branches, "Geometry", "Keep Clear").Label("A bench every 45 m");
			var benches = b.Node("Point/Instance on Points").From(benchSpots, "Points", "Points").From(bench, "Geometry", "Instance");

			var trunk = b.Node("Mesh/Set Color").Set("Color", Wood)
				.From(b.Node("Geometry/Transform").Set("Translation", new Vector3(0, 1.1f, 0)).From(b.Node("Mesh/Cylinder").Set("Vertices", 6).Set("Radius", 0.14f).Set("Depth", 2.6f), "Mesh", "Geometry"), "Geometry", "Geometry");
			var crown = b.Node("Mesh/Set Color").Set("Color", Garden)
				.From(b.Node("Geometry/Transform").Set("Translation", new Vector3(0, 3.3f, 0)).From(b.Node("Mesh/Ico Sphere").Set("Radius", 1f), "Mesh", "Geometry"), "Geometry", "Geometry");
			var tree = b.Node("Geometry/Join Geometry").From(trunk, "Geometry", "Geometry 1").From(crown, "Geometry", "Geometry 2");
			var treeSpots = b.Node("Town/Along Way").Set("Width", 4.5f).Set("Spacing", 11f).Set("Offset", 1.6f).Set("Clearance", 4f)
				.From(main, "Curve", "Curve").From(branches, "Geometry", "Keep Clear").Label("Street trees");
			var trees = b.Node("Point/Instance on Points").From(treeSpots, "Points", "Points").From(tree, "Geometry", "Instance");

			// Shrubs over the plot, kept 4.8 m off the paths' centre lines and the plots, dropped onto the ground
			var field = b.Node("Mesh/Grid").Set("Size X", 46f).Set("Size Y", 46f).Set("Vertices X", 2).Set("Vertices Y", 2);
			var spots = b.Node("Point/Distribute Points on Faces").Setting("Mode", "Poisson Disk").Set("Distance Min", 3f).Set("Density Max", 0.4f).Set("Seed", 6)
				.From(field, "Mesh", "Mesh");
			var keepOff = b.Node("Geometry/Join Geometry").From(paths, "Geometry", "Geometry 1").From(plots, "Plots", "Geometry 2");
			var clear = b.Node("Region/Footprint Exclusion").Set("Margin", 4.8f).From(spots, "Points", "Geometry").From(keepOff, "Geometry", "Footprint").Label("Off paths and plots");
			var above = b.Node("Utility/Vector Math").Set("B", new Vector3(0, 60, 0)).From(b.Node("Input/Position"), "Position", "A");
			var cast = b.Node("Sample/Physics Raycast").Set("Ray Length", 120f).From(above, "Vector", "Source Position");
			var dropped = b.Node("Geometry/Set Position").From(clear, "Geometry", "Geometry").From(cast, "Hit Position", "Position").Label("Onto the terrain");
			var shrub = b.Node("Mesh/Set Color").Set("Color", RoofGardenNode.Hedge)
				.From(b.Node("Geometry/Transform").Set("Translation", new Vector3(0, 0.45f, 0)).From(b.Node("Mesh/Ico Sphere").Set("Radius", 0.7f), "Mesh", "Geometry"), "Geometry", "Geometry");
			var shrubs = b.Node("Point/Instance on Points").From(dropped, "Geometry", "Points").From(shrub, "Geometry", "Instance").From(b.Node("Input/Vector"), "Value", "Rotation");

			b.Output(b.Node("Geometry/Join Geometry").From(decks, "Mesh", "Geometry 1").From(houses, "Geometry", "Geometry 2").From(lamps, "Instances", "Geometry 3")
				.From(benches, "Instances", "Geometry 4").From(trees, "Instances", "Geometry 5").From(shrubs, "Instances", "Geometry 6"));
			foreach (var (name, node, port) in new[] { ("Plots", plots, "Plots"), ("Paths", paths, "Geometry"), ("Lamps", lampSpots, "Points") })
			{
				b.Graph.AddOutput(name, ValueKind.Geometry);
				b.Link(node, port, b.OutputNode, name);
			}
		}

		/// For Each Region's body for HillTown: a house fitted inside its plot (a rounded block or a superellipse), on a
		/// foundation that finds the ground, one to three floors, a roof garden or (one in three) a planted crown, and
		/// a door facing the nearest path. In memory only (DontSave): saving it inside the example is the menu's job.
		private static GeometryGraph HillHouse()
		{
			var b = GraphBuilder.New("Hill House");
			b.Graph.hideFlags = HideFlags.DontSave;
			b.Parameter("Region", ValueKind.Geometry, null).Parameter("Seed", ValueKind.Int, 0).Parameter("Paths", ValueKind.Geometry, null);
			GraphBuilder.NodeRef Seed(float salt) => b.Node("Utility/Math").Setting("Operation", "Add").Set("B", salt).FromInput("Seed", "A");

			var block = b.Node("Building/Footprint").Set("Corner Radius", 1.6f).Set("Plot Margin", 0.7f).FromInput("Region", "Plot");
			var round = b.Node("Building/Footprint").Setting("Shape", "Superellipse").Set("Exponent", 3f).Set("Plot Margin", 0.7f).FromInput("Region", "Plot");
			var pick = b.Node("Input/Random Value").Setting("Type", "Bool").From(Seed(1), "Value", "Seed");
			var footprint = b.Node("Utility/Switch").Setting("Type", "Geometry").From(pick, "Value", "Switch").From(block, "Curve", "False").From(round, "Curve", "True")
				.Label("Block or rounded");

			// The plinth reaches 0.6 m out, so the door (0.25 m out, clear of the slab rim) stands on it
			var foundation = b.Node("Building/Foundation").Set("Margin", 0.6f).From(footprint, "Output", "Footprint");
			var storeys = b.Node("Input/Random Value").Setting("Type", "Int").Set("Min", 1f).Set("Max", 3f).From(Seed(2), "Value", "Seed");
			var floors = b.Node("Building/Floors").From(storeys, "Value", "Floors").From(footprint, "Output", "Footprint").From(foundation, "Base Height", "Base Height");
			var garden = b.Node("Building/Roof Garden").From(floors, "Roof", "Roof");
			var crown = b.Node("Building/Crown").Setting("Kind", "Planted").From(floors, "Roof", "Roof");
			var crowned = b.Node("Input/Random Value").Setting("Type", "Bool").Set("Probability", 0.33f).From(Seed(3), "Value", "Seed");
			var roof = b.Node("Utility/Switch").Setting("Type", "Geometry").From(crowned, "Value", "Switch").From(garden, "Mesh", "False").From(crown, "Mesh", "True")
				.Label("Garden or crown");
			var door = b.Node("Building/Doors").Set("Offset", 0.25f).From(footprint, "Output", "Footprint").From(foundation, "Base Height", "Base Height")
				.FromInput("Paths", "Face Towards");

			b.Output(b.Node("Geometry/Join Geometry").From(foundation, "Mesh", "Geometry 1").From(floors, "Mesh", "Geometry 2").From(roof, "Output", "Geometry 3")
				.From(door, "Mesh", "Geometry 4"));
			return b.Graph;
		}
	}
}
