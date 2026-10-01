using UnityEngine;

namespace GeometryNodes
{
	public static partial class ExampleGraphs
	{
		/// A winding garden path about 12 m long: a zig-zag filleted into bends, paved with a flat sweep, white kerbs
		/// along both edges from Offset Curve, and lamp posts (stand-ins) spaced evenly along one side by Sample Curve
		public static void WindingPath(GraphBuilder b)
		{
			b.Parameter("Bend Radius", ValueKind.Float, 1.5f, 0, 4, true)
				.Parameter("Lamp Spacing", ValueKind.Float, 2.6f, 1, 6, true);

			// The zig-zag: six corners 2 m apart in X, alternating 1.2 m either side in Z
			var index = b.Node("Input/Index");
			var x = b.Node("Utility/Math").Setting("Operation", "Multiply Add").Set("B", 2f).Set("C", -5f).From(index, "Index", "A");
			var odd = b.Node("Utility/Math").Setting("Operation", "Modulo").Set("B", 2f).From(index, "Index", "A");
			var z = b.Node("Utility/Math").Setting("Operation", "Multiply Add").Set("B", 2.4f).Set("C", -1.2f).From(odd, "Value", "A");
			var corner = b.Node("Utility/Combine XYZ").From(x, "Value", "X").From(z, "Value", "Z");
			var corners = b.Node("Mesh/Points").Set("Count", 6).From(corner, "Vector", "Position").Label("Zig-zag corners");
			var zigzag = b.Node("Curve/Points to Curve").From(corners, "Points", "Points");
			var path = b.Node("Curve/Fillet Curve").Set("Count", 8).From(zigzag, "Curve", "Curve").FromInput("Bend Radius", "Radius").Label("Round the bends");

			// Paving: a flat 1.8 m profile swept along the path, just above the ground
			var flat = b.Node("Curve/Curve Line").Set("Start", new Vector3(-0.9f, 0, 0)).Set("End", new Vector3(0.9f, 0, 0)).Label("Flat profile");
			var paving = b.Node("Curve/Curve to Mesh").From(path, "Curve", "Curve").From(flat, "Curve", "Profile Curve");
			var pavingUp = b.Node("Geometry/Transform").Set("Translation", new Vector3(0, 0.02f, 0)).From(paving, "Mesh", "Geometry");
			var stone = b.Node("Mesh/Set Color").Set("Color", Stone).From(pavingUp, "Geometry", "Geometry").Label("Stone");

			// Kerbs: the path offset 1 m to each side, swept with a 0.2 m square standing on the ground
			var left = b.Node("Curve/Offset Curve").Set("Offset", -1f).From(path, "Curve", "Curve").Label("Left edge");
			var right = b.Node("Curve/Offset Curve").Set("Offset", 1f).From(path, "Curve", "Curve").Label("Right edge");
			var edges = b.Node("Geometry/Join Geometry").From(left, "Curve", "Geometry 1").From(right, "Curve", "Geometry 2");
			var edgesUp = b.Node("Geometry/Transform").Set("Translation", new Vector3(0, 0.1f, 0)).From(edges, "Geometry", "Geometry");
			var diamond = b.Node("Curve/Curve Circle").Setting("Plane", "XY").Set("Resolution", 4).Set("Radius", 0.1414f);
			var square = b.Node("Geometry/Transform").Set("Rotation", new Vector3(0, 0, 45)).From(diamond, "Curve", "Geometry").Label("Square kerb profile");
			var kerbs = b.Node("Curve/Curve to Mesh").Set("Fill Caps", true).From(edgesUp, "Geometry", "Curve").From(square, "Geometry", "Profile Curve");
			var white = b.Node("Mesh/Set Color").Set("Color", White).From(kerbs, "Mesh", "Geometry").Label("White kerbs");

			// Lamp posts: five points at even lengths along a line just outside the right kerb (inside the tightest
			// bend's radius, so the offset line doesn't loop)
			var lampLine = b.Node("Curve/Offset Curve").Set("Offset", 1.2f).From(path, "Curve", "Curve").Label("Lamp line");
			var lampIndex = b.Node("Input/Index");
			var along = b.Node("Utility/Math").Setting("Operation", "Multiply Add").Set("C", 1f).From(lampIndex, "Index", "A").FromInput("Lamp Spacing", "B");
			var sample = b.Node("Curve/Sample Curve").Setting("Mode", "Length").From(lampLine, "Curve", "Curves").From(along, "Value", "Length");
			var lampPoints = b.Node("Mesh/Points").Set("Count", 5).From(sample, "Position", "Position").Label("Lamp positions");
			var post = b.Node("Mesh/Cylinder").Set("Vertices", 8).Set("Radius", 0.06f).Set("Depth", 2.4f);
			var postUp = b.Node("Geometry/Transform").Set("Translation", new Vector3(0, 1.2f, 0)).From(post, "Mesh", "Geometry");
			var wood = b.Node("Mesh/Set Color").Set("Color", Wood).From(postUp, "Geometry", "Geometry");
			var lamps = b.Node("Point/Instance on Points").From(lampPoints, "Points", "Points").From(wood, "Geometry", "Instance");
			var lampMesh = b.Node("Point/Realize Instances").From(lamps, "Instances", "Geometry");

			var join = b.Node("Geometry/Join Geometry").From(stone, "Geometry", "Geometry 1").From(white, "Geometry", "Geometry 2").From(lampMesh, "Geometry", "Geometry 3");
			b.Output(join);
		}
	}
}
