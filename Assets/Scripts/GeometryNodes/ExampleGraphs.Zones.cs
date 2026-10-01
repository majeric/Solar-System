using UnityEngine;

namespace GeometryNodes
{
	public static partial class ExampleGraphs
	{
		/// A terraced white tower built with Repeat (each run adds a smaller tier on top, with planting boxes round
		/// its roof), and a ring of wooden lamp posts round its base, each carrying a real warm point light
		public static void TerracedLamps(GraphBuilder b)
		{
			b.Parameter("Tiers", ValueKind.Int, 4, 1, 4, true);

			var tower = b.Node("Group/Repeat").Set("Graph", TerraceTier()).FromInput("Tiers", "Iterations").Label("Stack the tiers");

			var post = b.Node("Mesh/Cylinder").Set("Vertices", 8).Set("Radius", 0.07f).Set("Depth", 3f);
			var postUp = b.Node("Geometry/Transform").Set("Translation", new Vector3(0, 1.5f, 0)).From(post, "Mesh", "Geometry");
			var postColour = b.Node("Mesh/Set Color").Set("Color", Wood).From(postUp, "Geometry", "Geometry");
			var head = b.Node("Mesh/Cube").Set("Size", new Vector3(0.3f, 0.2f, 0.3f));
			var headUp = b.Node("Geometry/Transform").Set("Translation", new Vector3(0, 3.1f, 0)).From(head, "Mesh", "Geometry");
			var headColour = b.Node("Mesh/Set Color").Set("Color", White).From(headUp, "Geometry", "Geometry");
			var lampPost = b.Node("Geometry/Join Geometry").From(postColour, "Geometry", "Geometry 1").From(headColour, "Geometry", "Geometry 2");
			var lamp = b.Node("Geometry/Point Light").Set("Position", new Vector3(0, 2.85f, 0)).Set("Color", PointLightNode.WarmWhite)
				.Set("Range", 6f).Set("Intensity", 1.5f).From(lampPost, "Geometry", "Geometry").Label("A real lamp");
			var ring = b.Node("Curve/Curve Circle").Set("Resolution", 8).Set("Radius", 5.5f).Label("Round the base");
			var lamps = b.Node("Point/Instance on Points").From(ring, "Curve", "Points").From(lamp, "Geometry", "Instance");

			b.Output(b.Node("Geometry/Join Geometry").From(tower, "Geometry", "Geometry 1").From(lamps, "Instances", "Geometry 2"));
		}

		/// Repeat's body for TerracedLamps: adds tier Iteration (6.5 m square, 1.4 m narrower each tier, 1.2 m high)
		/// on the Geometry so far, with four planting boxes along its roof's edges, clear of the next tier.
		/// In memory only (DontSave): saving it as a sub-asset of the example is the menu's job.
		private static GeometryGraph TerraceTier()
		{
			var b = GraphBuilder.New("Terrace Tier");
			b.Graph.hideFlags = HideFlags.DontSave;
			b.Parameter("Geometry", ValueKind.Geometry, null).Parameter("Iteration", ValueKind.Int, 0);

			var shrink = b.Node("Utility/Math").Setting("Operation", "Multiply").Set("B", -1.4f).FromInput("Iteration", "A");
			var size = b.Node("Utility/Math").Setting("Operation", "Add").Set("B", 6.5f).From(shrink, "Value", "A").Label("Tier width");
			var rise = b.Node("Utility/Math").Setting("Operation", "Multiply").Set("B", 1.2f).FromInput("Iteration", "A");
			var middle = b.Node("Utility/Math").Setting("Operation", "Add").Set("B", 0.6f).From(rise, "Value", "A");
			var tierSize = b.Node("Utility/Combine XYZ").Set("Y", 1.2f).From(size, "Value", "X").From(size, "Value", "Z");
			var tier = b.Node("Mesh/Cube").From(tierSize, "Vector", "Size");
			var tierAt = b.Node("Utility/Combine XYZ").From(middle, "Value", "Y");
			var tierUp = b.Node("Geometry/Transform").From(tier, "Mesh", "Geometry").From(tierAt, "Vector", "Translation");
			var white = b.Node("Mesh/Set Color").Set("Color", White).From(tierUp, "Geometry", "Geometry").Label("White tier");

			// A planting box 0.5 m deep along one roof edge, turned four ways round the middle
			var length = b.Node("Utility/Math").Setting("Operation", "Add").Set("B", -1.6f).From(size, "Value", "A");
			var boxSize = b.Node("Utility/Combine XYZ").Set("Y", 0.35f).Set("Z", 0.5f).From(length, "Value", "X");
			var box = b.Node("Mesh/Cube").From(boxSize, "Vector", "Size");
			var half = b.Node("Utility/Math").Setting("Operation", "Multiply").Set("B", 0.5f).From(size, "Value", "A");
			var edge = b.Node("Utility/Math").Setting("Operation", "Add").Set("B", -0.35f).From(half, "Value", "A");
			var roof = b.Node("Utility/Math").Setting("Operation", "Add").Set("B", 0.775f).From(middle, "Value", "A");
			var boxAt = b.Node("Utility/Combine XYZ").From(roof, "Value", "Y").From(edge, "Value", "Z");
			var front = b.Node("Geometry/Transform").From(box, "Mesh", "Geometry").From(boxAt, "Vector", "Translation");
			var back = b.Node("Geometry/Transform").Set("Rotation", new Vector3(0, 180, 0)).From(front, "Geometry", "Geometry");
			var pair = b.Node("Geometry/Join Geometry").From(front, "Geometry", "Geometry 1").From(back, "Geometry", "Geometry 2");
			var sides = b.Node("Geometry/Transform").Set("Rotation", new Vector3(0, 90, 0)).From(pair, "Geometry", "Geometry");
			var boxes = b.Node("Geometry/Join Geometry").From(pair, "Geometry", "Geometry 1").From(sides, "Geometry", "Geometry 2");
			var planting = b.Node("Mesh/Set Color").Set("Color", Planting).From(boxes, "Geometry", "Geometry").Label("Planting boxes");

			var join = b.Node("Geometry/Join Geometry").FromInput("Geometry", "Geometry 1").From(white, "Geometry", "Geometry 2").From(planting, "Geometry", "Geometry 3");
			b.Output(join);
			return b.Graph;
		}
	}
}
