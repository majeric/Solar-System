using System.Collections.Generic;
using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes.Editor
{
	/// The landscape's buildings as graphs, one plot each (For Each Region's bodies: Region, Seed, Paths), after the
	/// town grammar's forms as the examples scene makes them (Grammar Forms, Terraced Tower; TownGrammar's numbers for
	/// art direction). Each is built at the origin facing +Z and set on its plot by Plot Frame, facing the nearest path.
	public static partial class LandscapeGraphs
	{
		private static GeometryGraph _villa, _crescent, _terracedTower, _needle, _dome;

		private static void Buildings()
		{
			_villa = Save("Villa", Villa);
			_crescent = Save("Crescent", Crescent);
			_terracedTower = Save("Terraced Tower", TerracedTower);
			_needle = Save("Needle", b => Hero(b, HeliopauseExampleGraphs.Needle(b), 1.3f, 7));
			_dome = Save("Dome", b => Hero(b, HeliopauseExampleGraphs.Dome(b, 9), 1, 9.5f));
		}

		/// The city's buildings by name, built into in-memory graphs (not saved): the grounding tests stand them on a
		/// slope. The roof bushes come from the landscape's saved Bush kit.
		public static GeometryGraph CityBuildingForTests(string name)
		{
			if (!Kits.ContainsKey("Bush"))
			{
				Kits["Bush"] = UnityEditor.AssetDatabase.LoadAssetAtPath<GeometryGraph>(global::GeometryNodes.GraphFolders.Resolve(Folder + "/Bush.asset"));
			}
			GraphBuilder b = GraphBuilder.New(name);
			b.Graph.hideFlags = HideFlags.DontSave;
			switch (name)
			{
				case "Villa": Villa(b); break;
				case "Crescent": Crescent(b); break;
				case "Terraced Tower": TerracedTower(b); break;
				case "Needle": Hero(b, HeliopauseExampleGraphs.Needle(b), 1.3f, 7); break;
				case "Dome": Hero(b, HeliopauseExampleGraphs.Dome(b, 9), 1, 9.5f); break;
				default: throw new System.ArgumentException("No city building " + name);
			}

			return b.Graph;
		}

		/// The plot a body is given, as a frame: Centre, Rotation, Width, Depth
		private static GraphBuilder.NodeRef Frame(GraphBuilder b)
		{
			b.Parameter("Region", ValueKind.Geometry, null).Parameter("Seed", ValueKind.Int, 0).Parameter("Paths", ValueKind.Geometry, null);
			return b.Node("Building/Plot Frame").FromInput("Region", "Plot").FromInput("Paths", "Face Towards").Label("The plot, facing its path");
		}

		/// The frame's Width or Depth, or none metres when the graph is built without a plot (its default build is then a
		/// real building rather than one of negative size); its "Output" out. Where a plot is given, it is the frame's
		private static GraphBuilder.NodeRef PlotSize(GraphBuilder b, GraphBuilder.NodeRef frame, string port, float none) =>
			b.Node("Utility/Switch").From(b.Node("Utility/Compare").Setting("Operation", "Greater Than").Set("B", 0f).From(frame, port, "A"), "Result", "Switch")
				.From(frame, port, "True").Set("False", none).Label($"{port} ({none:0} m without a plot)");

		/// Geometry built at the origin, set on the plot
		private static GraphBuilder.NodeRef Set(GraphBuilder b, GraphBuilder.NodeRef frame, GraphBuilder.NodeRef local, string port) =>
			b.Node("Geometry/Transform").From(local, port, "Geometry").From(frame, "Centre", "Translation").From(frame, "Rotation", "Rotation");

		/// The finished building with its leftovers set on the ground: every piece the Foundation doesn't carry (posts,
		/// steps, beds, shrubs) reaches down to the ground under it (Settle on Ground, Reach Down)
		private static GraphBuilder.NodeRef Grounded(GraphBuilder b, GraphBuilder.NodeRef building) =>
			b.Node("Building/Settle on Ground").Setting("Mode", "Reach Down").From(building, "Geometry", "Geometry").Label("Down to the ground");

		/// A random number from the plot's seed (salt picks which)
		private static GraphBuilder.NodeRef Rnd(GraphBuilder b, int salt, float min, float max, string type = "Float") =>
			b.Node("Input/Random Value").Setting("Type", type).Set("Min", min).Set("Max", max).Set("ID", salt).FromInput("Seed", "Seed");

		private static GraphBuilder.NodeRef Maths(GraphBuilder b, string op, GraphBuilder.NodeRef a, string aPort, float value) =>
			b.Node("Utility/Math").Setting("Operation", op).From(a, aPort, "A").Set("B", value);

		private static GraphBuilder.NodeRef Maths(GraphBuilder b, string op, GraphBuilder.NodeRef a, string aPort, GraphBuilder.NodeRef c, string cPort) =>
			b.Node("Utility/Math").Setting("Operation", op).From(a, aPort, "A").From(c, cPort, "B");

		/// The roof gardens' planting spots, grown as bushes
		private static GraphBuilder.NodeRef RoofPlants(GraphBuilder b, params GraphBuilder.NodeRef[] roofs)
		{
			GraphBuilder.NodeRef spots = b.Node("Geometry/Join Geometry");
			for (int i = 0; i < roofs.Length; i++)
			{
				spots.From(roofs[i], "Plants", "Geometry " + (i + 1));
			}
			return Place(b, new Pts(spots, "Geometry"), "Bush", Shrub, 0.9f, 1.8f, 401);
		}

		/// TownGrammar.Villa: a superellipse ground floor (a white band, glass, a planted slab), and seven in ten have an
		/// upper volume (a capsule or a softer superellipse) turned and shifted over a planted terrace, a garden on top;
		/// a covered terrace on two slender posts off one side, and a door facing the path
		private static void Villa(GraphBuilder b)
		{
			GraphBuilder.NodeRef frame = Frame(b);
			GraphBuilder.NodeRef w = Maths(b, "Subtract", PlotSize(b, frame, "Width", 18), "Output", 4f);
			GraphBuilder.NodeRef d = Maths(b, "Subtract", PlotSize(b, frame, "Depth", 14), "Output", 3f);
			GraphBuilder.NodeRef lower = Set(b, frame, b.Node("Building/Footprint").Setting("Shape", "Superellipse").Set("Resolution", 24).From(w, "Value", "Width")
				.From(d, "Value", "Depth").From(Rnd(b, 1, 2.3f, 3.6f), "Value", "Exponent"), "Curve").Label("Ground floor footprint");
			GraphBuilder.NodeRef foundation = b.Node("Building/Foundation").Set("Margin", 0.4f).From(lower, "Geometry", "Footprint");
			GraphBuilder.NodeRef ground = b.Node("Building/Floors").Set("Floors", 1).From(lower, "Geometry", "Footprint").From(foundation, "Base Height", "Base Height");

			// The upper volume, turned up to 28 degrees and shifted back
			GraphBuilder.NodeRef upperW = Maths(b, "Multiply", w, "Value", Rnd(b, 2, 0.7f, 0.95f), "Value");
			GraphBuilder.NodeRef upperD = Maths(b, "Multiply", d, "Value", Rnd(b, 3, 0.55f, 0.75f), "Value");
			GraphBuilder.NodeRef shiftX = Maths(b, "Multiply", w, "Value", Rnd(b, 4, -0.15f, 0.15f), "Value");
			GraphBuilder.NodeRef shiftZ = Maths(b, "Multiply", d, "Value", Rnd(b, 5, -0.17f, 0.05f), "Value");
			GraphBuilder.NodeRef shift = b.Node("Utility/Combine XYZ").From(shiftX, "Value", "X").From(shiftZ, "Value", "Z");
			GraphBuilder.NodeRef capsule = b.Node("Building/Footprint").Setting("Shape", "Capsule").From(upperW, "Value", "Width").From(upperD, "Value", "Depth")
				.From(Rnd(b, 6, -28, 28), "Value", "Rotation");
			GraphBuilder.NodeRef upperLocal = b.Node("Geometry/Transform").From(capsule, "Curve", "Geometry").From(shift, "Vector", "Translation");
			GraphBuilder.NodeRef upper = Set(b, frame, upperLocal, "Geometry").Label("Upper volume, turned");
			GraphBuilder.NodeRef upperFloors = b.Node("Building/Floors").Set("Floors", 1).From(upper, "Geometry", "Footprint").From(ground, "Top", "Base Height");
			GraphBuilder.NodeRef hasUpper = b.Node("Input/Random Value").Setting("Type", "Bool").Set("Probability", 0.7f).Set("ID", 7).FromInput("Seed", "Seed").Label("Two floors?");
			GraphBuilder.NodeRef terrace = b.Node("Building/Roof Garden").Setting("Style", "Terrace").From(ground, "Roof", "Roof").FromInput("Seed", "Seed");
			GraphBuilder.NodeRef gardenRoof = b.Node("Utility/Switch").Setting("Type", "Geometry").From(hasUpper, "Value", "Switch").From(ground, "Roof", "False").From(upperFloors, "Roof", "True");
			GraphBuilder.NodeRef garden = b.Node("Building/Roof Garden").From(gardenRoof, "Output", "Roof").FromInput("Seed", "Seed");
			GraphBuilder.NodeRef upperParts = b.Node("Utility/Switch").Setting("Type", "Geometry").From(hasUpper, "Value", "Switch")
				.From(Join(b, upperFloors, terrace), "Geometry", "True").Label("Upper floor and terrace");

			// The covered terrace: a thin white disc on two posts, 1.5 m off one side
			GraphBuilder.NodeRef side = b.Node("Utility/Switch").From(hasUpper, "Value", "Switch").Set("False", -1f).Set("True", 1f);
			GraphBuilder.NodeRef off = Maths(b, "Multiply", Maths(b, "Add", Maths(b, "Multiply", w, "Value", 0.5f), "Value", 1.5f), "Value", side, "Output");
			GraphBuilder.NodeRef centreY = b.Node("Utility/Separate XYZ").From(frame, "Centre", "Vector");
			GraphBuilder.NodeRef deckY = Maths(b, "Add", Maths(b, "Subtract", foundation, "Base Height", centreY, "Y"), "Value", FloorsNode.FloorHeight - 0.33f);
			GraphBuilder.NodeRef discAt = b.Node("Utility/Combine XYZ").From(off, "Value", "X").From(deckY, "Value", "Y").Set("Z", 0.5f);
			GraphBuilder.NodeRef disc = b.Node("Geometry/Transform").Set("Scale", new Vector3(3.2f, 1, 2.6f)).From(discAt, "Vector", "Translation")
				.From(Prim(b, Cyl(b, 16, 1, 0.25f), Vector3.zero, FloorsNode.White), "Geometry", "Geometry");
			GraphBuilder.NodeRef postX = Maths(b, "Add", off, "Value", Maths(b, "Multiply", side, "Output", 2.2f), "Value");
			// The posts stand on the ground under the terrace (read by a Foundation of its own, its plinth unused)
			GraphBuilder.NodeRef under = Set(b, frame, b.Node("Geometry/Transform").From(b.Node("Utility/Combine XYZ").From(off, "Value", "X").Set("Z", 0.5f), "Vector", "Translation")
				.From(b.Node("Building/Footprint").Set("Width", 6.4f).Set("Depth", 5.2f).Set("Corner Radius", 0f), "Curve", "Geometry"), "Geometry");
			GraphBuilder.NodeRef postFoot = Maths(b, "Subtract", Maths(b, "Subtract", b.Node("Building/Foundation").Set("Margin", 0f).From(under, "Geometry", "Footprint"), "Low", centreY, "Y"),
				"Value", 0.3f).Label("Ground under the terrace");
			GraphBuilder.NodeRef postScale = b.Node("Utility/Combine XYZ").Set("X", 1f).Set("Z", 1f).From(Maths(b, "Subtract", deckY, "Value", postFoot, "Value"), "Value", "Y");
			GraphBuilder.NodeRef postY = Maths(b, "Multiply", Maths(b, "Add", deckY, "Value", postFoot, "Value"), "Value", 0.5f);
			GraphBuilder.NodeRef posts = Join(b,
				b.Node("Geometry/Transform").From(b.Node("Utility/Combine XYZ").From(postX, "Value", "X").From(postY, "Value", "Y").Set("Z", 2f), "Vector", "Translation")
					.From(b.Node("Geometry/Transform").From(postScale, "Vector", "Scale").From(Prim(b, Cyl(b, 6, 0.08f, 1), Vector3.zero, FloorsNode.White), "Geometry", "Geometry"), "Geometry", "Geometry"),
				b.Node("Geometry/Transform").From(b.Node("Utility/Combine XYZ").From(postX, "Value", "X").From(postY, "Value", "Y").Set("Z", -1f), "Vector", "Translation")
					.From(b.Node("Geometry/Transform").From(postScale, "Vector", "Scale").From(Prim(b, Cyl(b, 6, 0.08f, 1), Vector3.zero, FloorsNode.White), "Geometry", "Geometry"), "Geometry", "Geometry"));
			GraphBuilder.NodeRef cover = Set(b, frame, Join(b, disc, posts), "Geometry").Label("Covered terrace");

			GraphBuilder.NodeRef door = b.Node("Building/Doors").Set("Stoop", true).From(lower, "Geometry", "Footprint").From(foundation, "Base Height", "Base Height").FromInput("Paths", "Face Towards");
			b.Output(Grounded(b, Join(b, foundation, ground, upperParts, garden, cover, door, RoofPlants(b, garden))));
		}

		/// The examples' crescent: three floors on a curved band, each 2 m shallower and a metre further back, a garden
		/// strip on every step; doors along its front
		private static void Crescent(GraphBuilder b)
		{
			GraphBuilder.NodeRef frame = Frame(b);
			GraphBuilder.NodeRef w = Maths(b, "Subtract", frame, "Width", 3f);
			GraphBuilder.NodeRef below = default, foundation = default, first = default;
			List<GraphBuilder.NodeRef> parts = new List<GraphBuilder.NodeRef>();
			List<GraphBuilder.NodeRef> gardens = new List<GraphBuilder.NodeRef>();
			for (int i = 0; i < 3; i++)
			{
				GraphBuilder.NodeRef depth = Maths(b, "Subtract", frame, "Depth", 3f + 2 * i);
				GraphBuilder.NodeRef band = b.Node("Building/Footprint").Setting("Shape", "Band").Set("Sag", 4f).From(w, "Value", "Width").From(depth, "Value", "Depth");
				GraphBuilder.NodeRef tier = Set(b, frame, b.Node("Geometry/Transform").Set("Translation", new Vector3(0, 0, -i)).From(band, "Curve", "Geometry"), "Geometry")
					.Label($"Floor {i + 1}");
				if (i == 0)
				{
					first = tier;
					foundation = b.Node("Building/Foundation").Set("Margin", 0.4f).From(tier, "Geometry", "Footprint");
					parts.Add(foundation);
				}

				GraphBuilder.NodeRef floors = b.Node("Building/Floors").Set("Floors", 1).From(tier, "Geometry", "Footprint");
				floors.From(i == 0 ? foundation : below, i == 0 ? "Base Height" : "Top", "Base Height");
				GraphBuilder.NodeRef strip = b.Node("Building/Roof Garden").From(floors, "Roof", "Roof").FromInput("Seed", "Seed");
				parts.Add(floors);
				parts.Add(strip);
				gardens.Add(strip);
				below = floors;
			}

			parts.Add(b.Node("Building/Doors").Set("Stoop", true).Setting("Mode", "Along Front").Set("Spacing", 8f).From(first, "Geometry", "Footprint")
				.From(foundation, "Base Height", "Base Height").FromInput("Paths", "Face Towards"));
			parts.Add(RoofPlants(b, gardens.ToArray()));
			b.Output(Grounded(b, Join(b, parts.ToArray())));
		}

		/// The examples' terraced tower fitted to its plot: two to four tiers of three or four floors, each tier shrinking,
		/// drifting back and turning, the roof it leaves bare planted
		private static void TerracedTower(GraphBuilder b)
		{
			GraphBuilder.NodeRef frame = Frame(b);
			GraphBuilder.NodeRef w = Maths(b, "Subtract", PlotSize(b, frame, "Width", 30), "Output", 3f);
			GraphBuilder.NodeRef d = Maths(b, "Subtract", PlotSize(b, frame, "Depth", 28), "Output", 3f);
			GraphBuilder.NodeRef footprint = Set(b, frame, b.Node("Building/Footprint").Setting("Shape", "Superellipse").Set("Resolution", 32).From(w, "Value", "Width")
				.From(d, "Value", "Depth"), "Curve");
			GraphBuilder.NodeRef foundation = b.Node("Building/Foundation").Set("Margin", 0.6f).From(footprint, "Geometry", "Footprint");
			GraphBuilder.NodeRef tiers = b.Node("Group/Repeat").Set("Graph", TowerTier()).From(Rnd(b, 1, 2, 4, "Int"), "Value", "Iterations")
				.From(Rnd(b, 2, 3, 4, "Int"), "Value", "Floors").From(w, "Value", "Width").From(d, "Value", "Depth")
				.From(Rnd(b, 3, -8, 8), "Value", "Turn").From(frame, "Centre", "Centre").From(frame, "Rotation", "Rotation")
				.From(foundation, "Base Height", "Base").Label("Stack the tiers");
			GraphBuilder.NodeRef door = b.Node("Building/Doors").Set("Stoop", true).Set("Width", 2.4f).From(footprint, "Geometry", "Footprint").From(foundation, "Base Height", "Base Height")
				.FromInput("Paths", "Face Towards");
			b.Output(Grounded(b, Join(b, foundation, tiers, door)));
		}

		/// Repeat's body for TerracedTower: tier Iteration on top of the Geometry so far (as the example's, set on the plot)
		private static GeometryGraph TowerTier()
		{
			GraphBuilder b = GraphBuilder.New("Tower Tier");
			b.Graph.hideFlags = HideFlags.DontSave;
			b.Parameter("Geometry", ValueKind.Geometry, null).Parameter("Iteration", ValueKind.Int, 0)
				.Parameter("Floors", ValueKind.Int, 4).Parameter("Width", ValueKind.Float, 22f).Parameter("Depth", ValueKind.Float, 16f)
				.Parameter("Turn", ValueKind.Float, 6f).Parameter("Centre", ValueKind.Vector, Vector3.zero).Parameter("Rotation", ValueKind.Vector, Vector3.zero)
				.Parameter("Base", ValueKind.Float, 0f);

			GraphBuilder.NodeRef footprint = b.Node("Building/Footprint").Setting("Shape", "Superellipse").Set("Resolution", 32).FromInput("Width", "Width").FromInput("Depth", "Depth");
			GraphBuilder.NodeRef scale = b.Node("Utility/Math").Setting("Operation", "Power").Set("A", 0.85f).FromInput("Iteration", "B").Label("Shrink per tier");
			GraphBuilder.NodeRef scaleXZ = b.Node("Utility/Combine XYZ").Set("Y", 1f).From(scale, "Value", "X").From(scale, "Value", "Z");
			GraphBuilder.NodeRef turn = b.Node("Utility/Math").Setting("Operation", "Multiply").FromInput("Iteration", "A").FromInput("Turn", "B");
			GraphBuilder.NodeRef drift = b.Node("Utility/Math").Setting("Operation", "Multiply").Set("B", -1.8f).FromInput("Iteration", "A").Label("Drift back");
			GraphBuilder.NodeRef shaped = b.Node("Geometry/Transform").From(footprint, "Curve", "Geometry").From(b.Node("Utility/Combine XYZ").From(drift, "Value", "Z"), "Vector", "Translation")
				.From(b.Node("Utility/Combine XYZ").From(turn, "Value", "Y"), "Vector", "Rotation").From(scaleXZ, "Vector", "Scale");
			GraphBuilder.NodeRef placed = b.Node("Geometry/Transform").From(shaped, "Geometry", "Geometry").FromInput("Centre", "Translation").FromInput("Rotation", "Rotation");

			// Each tier stands on the last one's roof rim: floors x 3.5 m plus the 0.5 m rim
			GraphBuilder.NodeRef tierHeight = b.Node("Utility/Math").Setting("Operation", "Multiply Add").Set("C", 0.5f).FromInput("Floors", "A").Set("B", FloorsNode.FloorHeight);
			GraphBuilder.NodeRef up = b.Node("Utility/Math").Setting("Operation", "Multiply Add").FromInput("Iteration", "A").From(tierHeight, "Value", "B").FromInput("Base", "C");
			GraphBuilder.NodeRef floors = b.Node("Building/Floors").From(placed, "Geometry", "Footprint").FromInput("Floors", "Floors").From(up, "Value", "Base Height").Label("The tier's floors");
			GraphBuilder.NodeRef terrace = b.Node("Building/Roof Garden").Setting("Style", "Terrace").From(floors, "Roof", "Roof").FromInput("Iteration", "Seed").Label("Planted terrace");
			b.Output(b.Node("Geometry/Join Geometry").FromInput("Geometry", "Geometry 1").From(floors, "Mesh", "Geometry 2").From(terrace, "Mesh", "Geometry 3"));
			return b.Graph;
		}

		/// A hero form from the examples (the needle, the dome), scaled and set on its plot, standing on a Foundation
		/// under its round base (radius before scaling) and lifted to its high point
		private static void Hero(GraphBuilder b, GraphBuilder.NodeRef form, float scale, float baseRadius)
		{
			GraphBuilder.NodeRef frame = Frame(b);
			GraphBuilder.NodeRef footprint = Set(b, frame, b.Node("Building/Footprint").Setting("Shape", "Circle").Set("Width", 2 * baseRadius * scale)
				.Set("Depth", 2 * baseRadius * scale).Set("Resolution", 24), "Curve").Label("Round base");
			GraphBuilder.NodeRef foundation = b.Node("Building/Foundation").Set("Margin", 0.4f).From(footprint, "Geometry", "Footprint");
			GraphBuilder.NodeRef centreY = b.Node("Utility/Separate XYZ").From(frame, "Centre", "Vector");
			GraphBuilder.NodeRef lift = b.Node("Utility/Combine XYZ").From(Maths(b, "Subtract", foundation, "Base Height", centreY, "Y"), "Value", "Y");
			GraphBuilder.NodeRef sized = b.Node("Geometry/Transform").Set("Scale", Vector3.one * scale).From(lift, "Vector", "Translation").From(form, "Geometry", "Geometry");
			b.Output(Grounded(b, Join(b, foundation, Set(b, frame, sized, "Geometry"))));
		}
	}
}
