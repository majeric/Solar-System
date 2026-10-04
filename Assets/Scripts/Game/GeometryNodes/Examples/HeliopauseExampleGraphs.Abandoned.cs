using UnityEngine;
using GeometryNodes;
using static GeometryNodes.ExampleGraphs;

namespace Heliopause.GeometryNodes
{
	public static partial class HeliopauseExampleGraphs
	{
		/// The lawns of Humble Abode's abandoned towns gone to meadow: tall tufts, meadow grasses and wild flowers
		public static readonly Color MeadowGrass = new(0.45f, 0.58f, 0.27f);
		public static readonly Color MeadowStraw = new(0.66f, 0.64f, 0.36f);
		public static readonly Color FlowerYellow = new(0.93f, 0.80f, 0.25f);
		public static readonly Color FlowerWhite = new(0.95f, 0.94f, 0.88f);
		public static readonly Color FlowerViolet = new(0.58f, 0.45f, 0.78f);

		/// A lane in one of Humble Abode's abandoned towns: its 2 m slabs clean, mossy or gone to grass, tufts in the
		/// cracks, houses with dark windows on their plots, and lamp posts of which only about one in four still has
		/// a working light
		public static void AbandonedLane(GraphBuilder b)
		{
			var lane = b.Node("Curve/Curve From Points").Set("Points", "-24,0,-2; -8,0,1; 8,0,-2; 24,0,1").Label("Lane");
			var paving = b.Node("Town/Worn Paving").Set("Width", 4f).Set("Seed", 5).From(lane, "Curve", "Curve");
			var tuft = b.Node("Mesh/Set Color").Set("Color", WornPavingNode.Grass)
				.From(b.Node("Geometry/Transform").Set("Translation", new Vector3(0, 0.2f, 0)).From(b.Node("Mesh/Cone").Set("Vertices", 5).Set("Radius Bottom", 0.3f).Set("Depth", 0.4f), "Mesh", "Geometry"), "Geometry", "Geometry");
			var tufts = b.Node("Point/Instance on Points").From(paving, "Tufts", "Points").From(tuft, "Geometry", "Instance");

			var plots = b.Node("Town/Plots Along Way").Set("Width", 4f).Set("Setback", 3f).Set("Length", 9f).Set("Depth", 7f).Set("Seed", 4)
				.From(lane, "Curve", "Curve");
			var houses = b.Node("Group/For Each Region").Set("Graph", AbandonedHouse(false)).From(plots, "Plots", "Regions").Label("Empty houses");

			// Lamp posts every 22 m; a quarter keep a real light
			var post = b.Node("Mesh/Set Color").Set("Color", White)
				.From(b.Node("Geometry/Transform").Set("Translation", new Vector3(0, 2, 0)).From(b.Node("Mesh/Cylinder").Set("Vertices", 8).Set("Radius", 0.07f).Set("Depth", 4f), "Mesh", "Geometry"), "Geometry", "Geometry");
			var lit = b.Node("Geometry/Point Light").Set("Position", new Vector3(0, 3.8f, 0)).Set("Color", PointLightNode.WarmWhite).Set("Range", 12f)
				.From(post, "Geometry", "Geometry").Label("Still working");
			var spots = b.Node("Town/Along Way").Set("Width", 4f).Set("Spacing", 22f).From(lane, "Curve", "Curve");
			var working = b.Node("Input/Random Value").Setting("Type", "Bool").Set("Probability", 0.25f).Set("Seed", 7);
			var split = b.Node("Geometry/Separate Geometry").Setting("Domain", "Point").From(spots, "Points", "Geometry").From(working, "Value", "Selection");
			var litPosts = b.Node("Point/Instance on Points").From(split, "Selection", "Points").From(lit, "Geometry", "Instance");
			var darkPosts = b.Node("Point/Instance on Points").From(split, "Inverted", "Points").From(post, "Geometry", "Instance");

			b.Output(b.Node("Geometry/Join Geometry").From(paving, "Mesh", "Geometry 1").From(tufts, "Instances", "Geometry 2").From(houses, "Geometry", "Geometry 3")
				.From(litPosts, "Instances", "Geometry 4").From(darkPosts, "Instances", "Geometry 5"));
		}

		/// A whole abandoned town a few years after its people left (Humble Abode's setting): a lane across and a
		/// branch in worn 2 m slabs; houses on their plots with dark windows, one or two floors, about one in four
		/// already a ruin (broken walls on its footprint); lamp posts of which about one in four still has a real
		/// light; and the lawns gone to meadow, tall grass and wild flowers everywhere but the slabs and the
		/// buildings. The hero: the old town hall up the green, three floors under a crown gone wild, the one
		/// building still standing tall. Extra outputs for tests: Plots (the house and ruin plots), Lamps, Meadow.
		public static void AbandonedTown(GraphBuilder b)
		{
			var lane = b.Node("Curve/Curve From Points").Set("Points", "-24,0,-6; -8,0,-3; 8,0,-6; 24,0,-3").Label("The lane");
			var branch = b.Node("Curve/Curve From Points").Set("Points", "3,0,-5; 5,0,8; 2,0,24").Label("The branch");
			var lanes = b.Node("Geometry/Join Geometry").From(lane, "Curve", "Geometry 1").From(branch, "Curve", "Geometry 2");
			var paving = b.Node("Town/Worn Paving").Set("Width", 4f).Set("Seed", 8).From(lane, "Curve", "Curve");
			var branchPaving = b.Node("Town/Worn Paving").Set("Width", 3f).Set("Wear", 0.15f).Set("Seed", 9).From(branch, "Curve", "Curve");
			var tuft = b.Node("Mesh/Set Color").Set("Color", WornPavingNode.Grass)
				.From(b.Node("Geometry/Transform").Set("Translation", new Vector3(0, 0.2f, 0)).From(b.Node("Mesh/Cone").Set("Vertices", 5).Set("Radius Bottom", 0.3f).Set("Depth", 0.4f), "Mesh", "Geometry"), "Geometry", "Geometry");
			var cracks = b.Node("Geometry/Join Geometry").From(paving, "Tufts", "Geometry 1").From(branchPaving, "Tufts", "Geometry 2");
			var tufts = b.Node("Point/Instance on Points").From(cracks, "Geometry", "Points").From(tuft, "Geometry", "Instance").Label("Grass in the cracks");

			// The hall's plot up the green to the north-west; plots off the lanes, about one in four gone to ruin
			var hallPlot = b.Node("Geometry/Transform").Set("Translation", new Vector3(-18.5f, 0, 17f))
				.From(b.Node("Mesh/Grid").Set("Size X", 11f).Set("Size Y", 9f).Set("Vertices X", 2).Set("Vertices Y", 2), "Mesh", "Geometry").Label("The hall's plot");
			// Keep Clear takes ways (curves): the hall plot's outline and its middle line keep plots off it
			var hallClear = b.Node("Geometry/Join Geometry")
				.From(b.Node("Curve/Curve From Points").Setting("Cyclic", true).Set("Points", "-24,0,12.5; -13,0,12.5; -13,0,21.5; -24,0,21.5"), "Curve", "Geometry 1")
				.From(b.Node("Curve/Curve From Points").Set("Points", "-24,0,17; -13,0,17"), "Curve", "Geometry 2").Label("Clear of the hall");
			var plots = b.Node("Town/Plots Along Way").Set("Width", 4f).Set("Setback", 2.5f).Set("Length", 8f).Set("Depth", 7f).Set("Gap Min", 1.5f).Set("Gap Max", 4f).Set("Seed", 3)
				.From(lanes, "Geometry", "Curve").From(hallClear, "Geometry", "Keep Clear")
				.From(b.Node("Mesh/Grid").Set("Size X", 48f).Set("Size Y", 48f).Set("Vertices X", 2).Set("Vertices Y", 2), "Mesh", "Area").Label("Plots");
			var region = b.Node("Input/Named Attribute").Setting("Type", "Int").Set("Name", "region");
			// Every fourth plot along the lanes (not by chance: a handful of plots could all come up houses)
			var ruined = b.Node("Utility/Compare").Setting("Operation", "Equal").Set("B", 1f)
				.From(b.Node("Utility/Math").Setting("Operation", "Modulo").Set("B", 4f).From(region, "Attribute", "A"), "Value", "A");
			var split = b.Node("Geometry/Separate Geometry").Setting("Domain", "Face").From(plots, "Plots", "Geometry").From(ruined, "Result", "Selection").Label("Ruins or houses");
			var houses = b.Node("Group/For Each Region").Set("Graph", AbandonedHouse(true)).From(split, "Inverted", "Regions").From(lanes, "Geometry", "Paths").Label("Empty houses");
			var ruins = b.Node("Group/For Each Region").Set("Graph", RuinedHouse()).From(split, "Selection", "Regions").Label("Gone to ruin");
			var hall = b.Node("Group/For Each Region").Set("Graph", AbandonedHall()).From(hallPlot, "Geometry", "Regions").From(lanes, "Geometry", "Paths").Label("The old town hall (the hero)");

			// Lamp posts every 18 m along both lanes; a quarter keep a real light
			var post = b.Node("Mesh/Set Color").Set("Color", White)
				.From(b.Node("Geometry/Transform").Set("Translation", new Vector3(0, 2, 0)).From(b.Node("Mesh/Cylinder").Set("Vertices", 8).Set("Radius", 0.07f).Set("Depth", 4f), "Mesh", "Geometry"), "Geometry", "Geometry");
			var head = b.Node("Mesh/Set Color").Set("Color", White)
				.From(b.Node("Geometry/Transform").Set("Translation", new Vector3(0, 4.05f, 0)).From(b.Node("Mesh/Cube").Set("Size", new Vector3(0.3f, 0.2f, 0.3f)), "Mesh", "Geometry"), "Geometry", "Geometry");
			var fitting = b.Node("Geometry/Join Geometry").From(post, "Geometry", "Geometry 1").From(head, "Geometry", "Geometry 2");
			var lit = b.Node("Geometry/Point Light").Set("Position", new Vector3(0, 3.8f, 0)).Set("Color", PointLightNode.WarmWhite).Set("Range", 12f)
				.From(fitting, "Geometry", "Geometry").Label("Still working");
			var spots = b.Node("Town/Along Way").Set("Width", 4f).Set("Spacing", 18f).Set("Offset", 0.6f).Set("Clearance", 2.5f).From(lanes, "Geometry", "Curve").Label("Lamp spots");
			var working = b.Node("Input/Random Value").Setting("Type", "Bool").Set("Probability", 0.25f).Set("Seed", 7);
			var lamps = b.Node("Geometry/Separate Geometry").Setting("Domain", "Point").From(spots, "Points", "Geometry").From(working, "Value", "Selection");
			var litPosts = b.Node("Point/Instance on Points").From(lamps, "Selection", "Points").From(lit, "Geometry", "Instance").From(b.Node("Input/Vector"), "Value", "Rotation");
			var darkPosts = b.Node("Point/Instance on Points").From(lamps, "Inverted", "Points").From(fitting, "Geometry", "Instance").From(b.Node("Input/Vector"), "Value", "Rotation");

			// The lawns gone to meadow: everywhere off the slabs, the plots and the hall
			var keepOff = b.Node("Geometry/Join Geometry").From(lanes, "Geometry", "Geometry 1").From(plots, "Plots", "Geometry 2").From(hallPlot, "Geometry", "Geometry 3");
			var meadow = Meadow(b, 48, keepOff, 2.4f, 4);

			b.Output(JoinAll(b, new[]
			{
				(paving, "Mesh"), (branchPaving, "Mesh"), (tufts, "Instances"), (houses, "Geometry"), (ruins, "Geometry"), (hall, "Geometry"),
				(litPosts, "Instances"), (darkPosts, "Instances"), (meadow, "Geometry"),
			}));
			foreach (var (name, node, port) in new[] { ("Plots", plots, "Plots"), ("Lamps", spots, "Points"), ("Meadow", meadow, "Geometry") })
			{
				b.Graph.AddOutput(name, ValueKind.Geometry);
				b.Link(node, port, b.OutputNode, name);
			}
		}

		/// A meadow over a square of side size at the origin, kept margin off keepOff's curves and faces: tall tufts
		/// of meadow grass and straw, and wild flowers in three colours, as instances (the "Geometry" out)
		public static GraphBuilder.NodeRef Meadow(GraphBuilder b, float size, GraphBuilder.NodeRef keepOff, float margin, int seed)
		{
			var field = b.Node("Mesh/Grid").Set("Size X", size).Set("Size Y", size).Set("Vertices X", 2).Set("Vertices Y", 2).Label("The meadow's square");
			var parts = new System.Collections.Generic.List<(GraphBuilder.NodeRef, string)>();
			void Scatter(float density, int salt, GraphBuilder.NodeRef shape, string label)
			{
				var spots = b.Node("Point/Distribute Points on Faces").Set("Density", density).Set("Seed", seed * 31 + salt).From(field, "Mesh", "Mesh");
				var clear = b.Node("Region/Footprint Exclusion").Set("Margin", margin).From(spots, "Points", "Geometry").From(keepOff, "Geometry", "Footprint");
				var scale = b.Node("Input/Random Value").Setting("Type", "Vector").Set("Min Vector", new Vector3(0.7f, 0.6f, 0.7f)).Set("Max Vector", new Vector3(1.3f, 1.5f, 1.3f))
					.Set("Seed", seed * 31 + salt + 1);
				var turn = b.Node("Input/Random Value").Setting("Type", "Vector").Set("Min Vector", new Vector3(-8, 0, -8)).Set("Max Vector", new Vector3(8, 360, 8))
					.Set("Seed", seed * 31 + salt + 2);
				parts.Add((b.Node("Point/Instance on Points").From(clear, "Geometry", "Points").From(shape, "Geometry", "Instance").From(scale, "Value", "Scale")
					.From(turn, "Value", "Rotation").Label(label), "Instances"));
			}

			GraphBuilder.NodeRef Tuft(Color colour, float height) => b.Node("Mesh/Set Color").Set("Color", colour)
				.From(b.Node("Geometry/Transform").Set("Translation", new Vector3(0, height / 2, 0))
					.From(b.Node("Mesh/Cone").Set("Vertices", 5).Set("Radius Bottom", 0.28f).Set("Depth", height), "Mesh", "Geometry"), "Geometry", "Geometry");
			GraphBuilder.NodeRef Flower(Color colour) => b.Node("Geometry/Join Geometry")
				.From(Tuft(MeadowGrass, 0.5f), "Geometry", "Geometry 1")
				.From(b.Node("Mesh/Set Color").Set("Color", colour).From(b.Node("Geometry/Transform").Set("Translation", new Vector3(0, 0.55f, 0))
					.From(b.Node("Mesh/Ico Sphere").Set("Radius", 0.12f).Set("Subdivisions", 1), "Mesh", "Geometry"), "Geometry", "Geometry"), "Geometry", "Geometry 2");

			Scatter(1.1f, 1, Tuft(MeadowGrass, 0.8f), "Meadow grass");
			Scatter(0.5f, 2, Tuft(MeadowStraw, 0.95f), "Straw-coloured grass");
			Scatter(0.12f, 3, Flower(FlowerYellow), "Yellow flowers");
			Scatter(0.08f, 4, Flower(FlowerWhite), "White flowers");
			Scatter(0.06f, 5, Flower(FlowerViolet), "Violet flowers");
			return JoinAll(b, parts).Label("Meadow");
		}

		/// For Each Region's body for AbandonedLane (two floors) and AbandonedTown (varied: one or two floors and a
		/// door facing the nearest path): a house on its foundation, its windows dark. In memory only (DontSave).
		private static GeometryGraph AbandonedHouse(bool varied)
		{
			var b = GraphBuilder.New("Abandoned House");
			b.Graph.hideFlags = HideFlags.DontSave;
			b.Parameter("Region", ValueKind.Geometry, null);
			if (!varied)
			{
				var plinth = b.Node("Building/Foundation").FromInput("Region", "Footprint");
				var two = b.Node("Building/Floors").Set("Floors", 2).Set("Glass Color", DoorsNode.DarkGlass).FromInput("Region", "Footprint")
					.From(plinth, "Base Height", "Base Height");
				b.Output(b.Node("Geometry/Join Geometry").From(plinth, "Mesh", "Geometry 1").From(two, "Mesh", "Geometry 2"));
				return b.Graph;
			}

			b.Parameter("Seed", ValueKind.Int, 0).Parameter("Paths", ValueKind.Geometry, null);
			var footprint = b.Node("Building/Footprint").Set("Corner Radius", 1.2f).Set("Plot Margin", 0.8f).FromInput("Region", "Plot");
			var foundation = b.Node("Building/Foundation").Set("Margin", 0.6f).From(footprint, "Curve", "Footprint");
			var storeys = b.Node("Input/Random Value").Setting("Type", "Int").Set("Min", 1f).Set("Max", 2f).FromInput("Seed", "Seed");
			var floors = b.Node("Building/Floors").Set("Glass Color", DoorsNode.DarkGlass).From(storeys, "Value", "Floors").From(footprint, "Curve", "Footprint")
				.From(foundation, "Base Height", "Base Height");
			var door = b.Node("Building/Doors").Set("Offset", 0.25f).From(footprint, "Curve", "Footprint").From(foundation, "Base Height", "Base Height")
				.FromInput("Paths", "Face Towards");
			b.Output(b.Node("Geometry/Join Geometry").From(foundation, "Mesh", "Geometry 1").From(floors, "Mesh", "Geometry 2").From(door, "Mesh", "Geometry 3"));
			return b.Graph;
		}

		/// For Each Region's body for AbandonedTown: a house gone to ruin, broken walls on its footprint and rubble
		private static GeometryGraph RuinedHouse()
		{
			var b = GraphBuilder.New("Ruined House");
			b.Graph.hideFlags = HideFlags.DontSave;
			b.Parameter("Region", ValueKind.Geometry, null).Parameter("Seed", ValueKind.Int, 0);
			var outline = b.Node("Building/Footprint").Set("Corner Radius", 0.6f).Set("Plot Margin", 1f).FromInput("Region", "Plot");
			var walls = b.Node("Town/Ruin Wall").Set("Thickness", 0.4f).Set("Max Height", 3.2f).Set("Gap", 0.25f).FromInput("Seed", "Seed").From(outline, "Curve", "Curve");
			var block = b.Node("Mesh/Set Color").Set("Color", RuinWallNode.StoneDark).From(b.Node("Mesh/Cube").Set("Size", new Vector3(0.6f, 0.35f, 0.45f)), "Mesh", "Geometry");
			var turn = b.Node("Input/Random Value").Setting("Type", "Vector").Set("Min Vector", new Vector3(-20, 0, -20)).Set("Max Vector", new Vector3(20, 360, 20))
				.FromInput("Seed", "Seed");
			var rubble = b.Node("Point/Instance on Points").From(walls, "Rubble", "Points").From(block, "Geometry", "Instance").From(turn, "Value", "Rotation");
			b.Output(b.Node("Geometry/Join Geometry").From(walls, "Mesh", "Geometry 1").From(rubble, "Instances", "Geometry 2"));
			return b.Graph;
		}

		/// For Each Region's body for AbandonedTown: the old town hall, three floors of dark windows with balconies, a
		/// planted crown gone wild, its door to the lane
		private static GeometryGraph AbandonedHall()
		{
			var b = GraphBuilder.New("Abandoned Hall");
			b.Graph.hideFlags = HideFlags.DontSave;
			b.Parameter("Region", ValueKind.Geometry, null).Parameter("Paths", ValueKind.Geometry, null);
			var footprint = b.Node("Building/Footprint").Setting("Shape", "Superellipse").Set("Exponent", 3f).Set("Plot Margin", 0.6f).FromInput("Region", "Plot");
			var foundation = b.Node("Building/Foundation").Set("Margin", 0.6f).From(footprint, "Curve", "Footprint");
			var floors = b.Node("Building/Floors").Set("Floors", 3).Set("Balconies", true).Set("Glass Color", DoorsNode.DarkGlass).From(footprint, "Curve", "Footprint")
				.From(foundation, "Base Height", "Base Height");
			var crown = b.Node("Building/Crown").Setting("Kind", "Planted").From(floors, "Roof", "Roof");
			var door = b.Node("Building/Doors").Set("Offset", 0.25f).From(footprint, "Curve", "Footprint").From(foundation, "Base Height", "Base Height")
				.FromInput("Paths", "Face Towards");
			b.Output(b.Node("Geometry/Join Geometry").From(foundation, "Mesh", "Geometry 1").From(floors, "Mesh", "Geometry 2").From(crown, "Mesh", "Geometry 3")
				.From(door, "Mesh", "Geometry 4"));
			return b.Graph;
		}
	}
}
