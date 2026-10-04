using UnityEngine;
using GeometryNodes;
using static GeometryNodes.ExampleGraphs;

namespace Heliopause.GeometryNodes
{
	public static partial class HeliopauseExampleGraphs
	{
		/// A small Fair Weather-style town on rolling ground (its plot rises 1 in 10 to the east, with a steep knoll in
		/// the north-west): a main path across and two branches, their decks following the ground and unioned where
		/// they meet; houses on plots set back from the paths (none where the ground is too steep, so the knoll stays
		/// wild), each on a foundation that finds the terrain, its door facing the nearest path: a mix of villas, low
		/// curved blocks and tower houses (HillHouse); lamps with real lights, a bench and street trees along the main
		/// path; and shrubs scattered on the ground, kept off the paths and the plots. Everything that stands on the ground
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

		/// The rise (m) of a plot's ground over which Hill Town builds a villa, whose stepped volumes suit a slope
		public const float HillVillaRise = 1.5f;

		/// HillHouse's forms, its faces' "form" attribute
		public const int HillTower = 0, HillCurvedBlock = 1, HillVilla = 2;

		/// For Each Region's body for HillTown: a building fitted inside its plot, on a foundation that finds the
		/// ground, its door facing the nearest path, in one of three of the grammar's forms (Majeric, 2026-09-30:
		/// all-towers read as a cluster of towers): on ground rising over HillVillaRise, a villa (one storey, a
		/// smaller room turned on its roof, gardens on both); elsewhere by chance a low curved block (a band of one or
		/// two floors under a garden strip, about half), a tower house (a rounded block or superellipse of one to three
		/// floors under a roof garden or a planted crown) or a villa. Plots are all one size here, so size doesn't
		/// choose. In memory only (DontSave): saving it inside the example is the menu's job.
		public static GeometryGraph HillHouse()
		{
			var b = GraphBuilder.New("Hill House");
			b.Graph.hideFlags = HideFlags.DontSave;
			b.Parameter("Region", ValueKind.Geometry, null).Parameter("Seed", ValueKind.Int, 0).Parameter("Paths", ValueKind.Geometry, null);
			GraphBuilder.NodeRef Seed(float salt) => b.Node("Utility/Math").Setting("Operation", "Add").Set("B", salt).FromInput("Seed", "A");
			GraphBuilder.NodeRef Door(GraphBuilder.NodeRef footprint, string port, GraphBuilder.NodeRef foundation) => b.Node("Building/Doors").Set("Offset", 0.25f)
				.From(footprint, port, "Footprint").From(foundation, "Base Height", "Base Height").FromInput("Paths", "Face Towards");
			// The plinth reaches 0.6 m out, so the door (0.25 m out, clear of the slab rim) stands on it
			GraphBuilder.NodeRef Foundation(GraphBuilder.NodeRef footprint, string port) => b.Node("Building/Foundation").Set("Margin", 0.6f).From(footprint, port, "Footprint");
			// Each form's faces carry "form" (HillForm), so tests and the landscape can tell which was built
			GraphBuilder.NodeRef Form(GraphBuilder.NodeRef join, int form) => b.Node("Attribute/Store Named Attribute").Setting("Type", "Int").Setting("Domain", "Face")
				.Set("Name", "form").Set("Value", form).From(join, "Geometry", "Geometry");

			// Tower house: a rounded block or a superellipse, one to three floors, a roof garden or (one in three) a crown
			var block = b.Node("Building/Footprint").Set("Corner Radius", 1.6f).Set("Plot Margin", 0.7f).FromInput("Region", "Plot");
			var round = b.Node("Building/Footprint").Setting("Shape", "Superellipse").Set("Exponent", 3f).Set("Plot Margin", 0.7f).FromInput("Region", "Plot");
			var pick = b.Node("Input/Random Value").Setting("Type", "Bool").From(Seed(1), "Value", "Seed");
			var footprint = b.Node("Utility/Switch").Setting("Type", "Geometry").From(pick, "Value", "Switch").From(block, "Curve", "False").From(round, "Curve", "True")
				.Label("Block or rounded");
			var foundation = Foundation(footprint, "Output");
			var storeys = b.Node("Input/Random Value").Setting("Type", "Int").Set("Min", 1f).Set("Max", 3f).From(Seed(2), "Value", "Seed");
			var floors = b.Node("Building/Floors").From(storeys, "Value", "Floors").From(footprint, "Output", "Footprint").From(foundation, "Base Height", "Base Height");
			var garden = b.Node("Building/Roof Garden").From(floors, "Roof", "Roof");
			var crown = b.Node("Building/Crown").Setting("Kind", "Planted").From(floors, "Roof", "Roof");
			var crowned = b.Node("Input/Random Value").Setting("Type", "Bool").Set("Probability", 0.33f).From(Seed(3), "Value", "Seed");
			var roof = b.Node("Utility/Switch").Setting("Type", "Geometry").From(crowned, "Value", "Switch").From(garden, "Mesh", "False").From(crown, "Mesh", "True")
				.Label("Garden or crown");
			var tower = Form(b.Node("Geometry/Join Geometry").From(foundation, "Mesh", "Geometry 1").From(floors, "Mesh", "Geometry 2").From(roof, "Output", "Geometry 3")
				.From(Door(footprint, "Output", foundation), "Mesh", "Geometry 4").Label("Tower house"), HillTower);

			// Low curved block: a band bowed along the plot, one or two floors, a garden strip on top
			var band = b.Node("Building/Footprint").Setting("Shape", "Band").Set("Sag", 1.2f).Set("Plot Margin", 0.7f).FromInput("Region", "Plot");
			var bandFoundation = Foundation(band, "Curve");
			var bandStoreys = b.Node("Input/Random Value").Setting("Type", "Int").Set("Min", 1f).Set("Max", 2f).From(Seed(5), "Value", "Seed");
			var bandFloors = b.Node("Building/Floors").From(bandStoreys, "Value", "Floors").From(band, "Curve", "Footprint").From(bandFoundation, "Base Height", "Base Height");
			var strip = b.Node("Building/Roof Garden").From(bandFloors, "Roof", "Roof");
			var curved = Form(b.Node("Geometry/Join Geometry").From(bandFoundation, "Mesh", "Geometry 1").From(bandFloors, "Mesh", "Geometry 2").From(strip, "Mesh", "Geometry 3")
				.From(Door(band, "Curve", bandFoundation), "Mesh", "Geometry 4").Label("Low curved block"), HillCurvedBlock);

			// Villa: one storey, then a smaller room turned 18 degrees about the plot's middle, gardens on both roofs
			var lower = b.Node("Building/Footprint").Setting("Shape", "Superellipse").Set("Exponent", 4f).Set("Plot Margin", 0.7f).FromInput("Region", "Plot");
			var villaFoundation = Foundation(lower, "Curve");
			var ground = b.Node("Building/Floors").Set("Floors", 1).From(lower, "Curve", "Footprint").From(villaFoundation, "Base Height", "Base Height");
			var frame = b.Node("Building/Plot Frame").FromInput("Region", "Plot");
			var back = b.Node("Utility/Vector Math").Setting("Operation", "Scale").Set("Scale", -1f).From(frame, "Centre", "A");
			var upper = b.Node("Building/Footprint").Setting("Shape", "Capsule").Set("Plot Margin", 1.9f).FromInput("Region", "Plot");
			var toOrigin = b.Node("Geometry/Transform").From(upper, "Curve", "Geometry").From(back, "Vector", "Translation");
			var turned = b.Node("Geometry/Transform").Set("Rotation", new Vector3(0, 18, 0)).From(toOrigin, "Geometry", "Geometry");
			var upperAt = b.Node("Geometry/Transform").From(turned, "Geometry", "Geometry").From(frame, "Centre", "Translation").Label("Turned upper room");
			var room = b.Node("Building/Floors").Set("Floors", 1).Set("Floor Height", 3.2f).From(upperAt, "Geometry", "Footprint").From(ground, "Top", "Base Height");
			var villa = Form(b.Node("Geometry/Join Geometry").From(villaFoundation, "Mesh", "Geometry 1").From(ground, "Mesh", "Geometry 2").From(room, "Mesh", "Geometry 3")
				.From(b.Node("Building/Roof Garden").From(ground, "Roof", "Roof"), "Mesh", "Geometry 4").From(b.Node("Building/Roof Garden").From(room, "Roof", "Roof"), "Mesh", "Geometry 5")
				.From(Door(lower, "Curve", villaFoundation), "Mesh", "Geometry 6").Label("Villa"), HillVilla);

			// Which: a villa on a slope, else by chance (a little over half curved blocks, the rest towers and villas)
			var plotGround = b.Node("Building/Foundation").FromInput("Region", "Footprint").Label("The plot's ground (not built)");
			var rise = b.Node("Utility/Math").Setting("Operation", "Subtract").From(plotGround, "Base Height", "A").From(plotGround, "Low", "B");
			var steep = b.Node("Utility/Compare").Setting("Operation", "Greater Than").Set("B", HillVillaRise).From(rise, "Value", "A");
			var chance = b.Node("Input/Random Value").Set("Min", 0f).Set("Max", 1f).From(Seed(4), "Value", "Seed");
			var villaByChance = b.Node("Utility/Compare").Setting("Operation", "Less Than").Set("B", 0.15f).From(chance, "Value", "A");
			var isVilla = b.Node("Utility/Boolean Math").Setting("Operation", "Or").From(steep, "Result", "A").From(villaByChance, "Result", "B").Label("A villa?");
			var isTower = b.Node("Utility/Compare").Setting("Operation", "Greater Than").Set("B", 0.7f).From(chance, "Value", "A");
			var flat = b.Node("Utility/Switch").Setting("Type", "Geometry").From(isTower, "Result", "Switch").From(curved, "Geometry", "False").From(tower, "Geometry", "True")
				.Label("Curved block or tower");
			b.Output(b.Node("Utility/Switch").Setting("Type", "Geometry").From(isVilla, "Result", "Switch").From(flat, "Output", "False").From(villa, "Geometry", "True")
				.Label("The building"), "Output");
			return b.Graph;
		}
	}
}
