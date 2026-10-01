using UnityEngine;

namespace GeometryNodes
{
	public static partial class ExampleGraphs
	{
		/// Hills with a row of posts dropped onto them by Raycast, a paved path laid along the ground the same way,
		/// and rocks scattered everywhere except within 1.5 m of the path (Geometry Proximity in plan)
		public static void ScatterOnHills(GraphBuilder b)
		{
			// The ground: a 10 m grid lifted into gentle hills by noise
			var grid = b.Node("Mesh/Grid").Set("Size X", 10f).Set("Size Y", 10f).Set("Vertices X", 21).Set("Vertices Y", 21);
			var noise = b.Node("Input/Noise Texture").Set("Scale", 0.25f).Set("Detail", 1f);
			var height = b.Node("Utility/Math").Setting("Operation", "Multiply Add").Set("B", 3f).Set("C", -1.2f).From(noise, "Fac", "A");
			var lift = b.Node("Utility/Combine XYZ").From(height, "Value", "Y");
			var hills = b.Node("Geometry/Set Position").From(grid, "Mesh", "Geometry").From(lift, "Vector", "Offset").Label("Hills");
			var grass = b.Node("Mesh/Set Color").Set("Color", Grass).From(hills, "Geometry", "Geometry");

			// Posts: a line of points high above, each dropped straight down onto the hills
			var line = b.Node("Curve/Curve Line").Set("Start", new Vector3(-4, 6, -3.5f)).Set("End", new Vector3(4, 6, -3.5f)).Set("Resolution", 9);
			var linePoints = b.Node("Curve/Curve to Points").Setting("Mode", "Evaluated").From(line, "Curve", "Curve");
			var drop = b.Node("Sample/Raycast").From(hills, "Geometry", "Target Geometry").Label("Down onto the ground");
			var postSpots = b.Node("Geometry/Set Position").From(linePoints, "Points", "Geometry").From(drop, "Hit Position", "Position").From(drop, "Is Hit", "Selection");
			var post = b.Node("Mesh/Cube").Set("Size", new Vector3(0.15f, 1.2f, 0.15f));
			var postUp = b.Node("Geometry/Transform").Set("Translation", new Vector3(0, 0.6f, 0)).From(post, "Mesh", "Geometry");
			var postColour = b.Node("Mesh/Set Color").Set("Color", Wood).From(postUp, "Geometry", "Geometry");
			var upright = b.Node("Input/Vector").Set("Value", Vector3.zero);
			var posts = b.Node("Point/Instance on Points").From(postSpots, "Geometry", "Points").From(postColour, "Geometry", "Instance").From(upright, "Value", "Rotation");

			// The path: a curve on y = 0, paved with slabs laid onto the hills by casting down from above each one
			var path = b.Node("Curve/Quadratic Bezier").Set("Resolution", 24).Set("Start", new Vector3(-5, 0, 1.5f)).Set("Middle", new Vector3(0, 0, -2)).Set("End", new Vector3(5, 0, 1.5f)).Label("Path");
			var slabPoints = b.Node("Curve/Curve to Points").Setting("Mode", "Length").Set("Length", 0.5f).From(path, "Curve", "Curve");
			var position = b.Node("Input/Position");
			var above = b.Node("Utility/Vector Math").Setting("Operation", "Add").Set("B", new Vector3(0, 10, 0)).From(position, "Position", "A");
			var lay = b.Node("Sample/Raycast").Set("Ray Length", 20f).From(hills, "Geometry", "Target Geometry").From(above, "Vector", "Source Position");
			var slabSpots = b.Node("Geometry/Set Position").From(slabPoints, "Points", "Geometry").From(lay, "Hit Position", "Position").From(lay, "Is Hit", "Selection");
			var slab = b.Node("Mesh/Cube").Set("Size", new Vector3(1.0f, 0.14f, 0.42f));
			var slabColour = b.Node("Mesh/Set Color").Set("Color", Stone).From(slab, "Mesh", "Geometry");
			var slabs = b.Node("Point/Instance on Points").From(slabSpots, "Geometry", "Points").From(slabColour, "Geometry", "Instance").Label("Slabs (turned along the path)");

			// Rocks: scattered over the hills, then any within 1.5 m of the path (measured across the ground) deleted
			var scatter = b.Node("Point/Distribute Points on Faces").Setting("Mode", "Poisson Disk").Set("Distance Min", 0.8f).Set("Density Max", 4f).Set("Seed", 3)
				.From(hills, "Geometry", "Mesh");
			var near = b.Node("Sample/Geometry Proximity").Setting("Target Element", "Edges").Setting("Plan (XZ)", true).From(path, "Curve", "Target");
			var onPath = b.Node("Utility/Compare").Setting("Operation", "Less Than").Set("B", 1.5f).From(near, "Distance", "A");
			var clear = b.Node("Geometry/Delete Geometry").Setting("Domain", "Point").From(scatter, "Points", "Geometry").From(onPath, "Result", "Selection").Label("Keep the path clear");
			var rock = b.Node("Mesh/Ico Sphere").Set("Radius", 0.22f).Set("Subdivisions", 1);
			var rockColour = b.Node("Mesh/Set Color").Set("Color", Rock).From(rock, "Mesh", "Geometry");
			var size = b.Node("Input/Random Value").Setting("Type", "Vector").Set("Min Vector", new Vector3(0.6f, 0.4f, 0.6f)).Set("Max Vector", new Vector3(1.6f, 1.1f, 1.6f)).Set("Seed", 5);
			var turn = b.Node("Input/Random Value").Setting("Type", "Vector").Set("Min Vector", Vector3.zero).Set("Max Vector", new Vector3(20, 360, 20)).Set("Seed", 6);
			var rocks = b.Node("Point/Instance on Points").From(clear, "Geometry", "Points").From(rockColour, "Geometry", "Instance").From(size, "Value", "Scale").From(turn, "Value", "Rotation");

			var join = b.Node("Geometry/Join Geometry").From(grass, "Geometry", "Geometry 1").From(posts, "Instances", "Geometry 2")
				.From(slabs, "Instances", "Geometry 3").From(rocks, "Instances", "Geometry 4");
			var realised = b.Node("Point/Realize Instances").From(join, "Geometry", "Geometry");
			b.Output(realised);
		}
	}
}
