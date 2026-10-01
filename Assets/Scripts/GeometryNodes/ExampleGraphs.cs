using UnityEngine;

namespace GeometryNodes
{
	/// The example graphs, built in code so tests and game code can make them without the editor. The editor's
	/// "Geometry Nodes/Create Examples" menu saves them as assets under Assets/GeometryNodes/Examples.
	public static partial class ExampleGraphs
	{
		public static readonly Color Stone = new(0.62f, 0.60f, 0.56f);
		public static readonly Color StoneDark = new(0.42f, 0.41f, 0.40f);
		public static readonly Color Rubble = new(0.55f, 0.52f, 0.48f);
		public static readonly Color Grass = new(0.36f, 0.55f, 0.28f);
		public static readonly Color Wood = new(0.45f, 0.32f, 0.20f);
		public static readonly Color WoodLight = new(0.62f, 0.47f, 0.30f);
		public static readonly Color Rock = new(0.50f, 0.50f, 0.52f);
		public static readonly Color White = new(0.93f, 0.93f, 0.91f);
		public static readonly Color Glass = new(0.25f, 0.45f, 0.65f, 0f);
		public static readonly Color Planting = new(0.30f, 0.60f, 0.30f);

		/// A wall with a broken, uneven top and rubble scattered on the ground round it
		public static void RuinedWall(GraphBuilder b)
		{
			b.Parameter("Length", ValueKind.Float, 8f, 2, 30, true)
				.Parameter("Height", ValueKind.Float, 2.5f, 0.5f, 6, true)
				.Parameter("Thickness", ValueKind.Float, 0.5f, 0.2f, 2, true)
				.Parameter("Ruin", ValueKind.Float, 0.5f, 0, 1, true)
				.Parameter("Seed", ValueKind.Int, 1);

			// The wall: a strip of quads, lifted into a slab, its top points dropped by a random share of Ruin x Height
			var strip = b.Node("Mesh/Grid").Set("Vertices X", 17).Set("Vertices Y", 2).FromInput("Length", "Size X").FromInput("Thickness", "Size Y").Label("Footprint");
			var slab = b.Node("Mesh/Extrude Faces").From(strip, "Mesh", "Mesh").FromInput("Height", "Offset Scale").Label("Raise the wall");
			var pos = b.Node("Input/Position");
			var xyz = b.Node("Utility/Separate XYZ").From(pos, "Position", "Vector");
			var isTop = b.Node("Utility/Compare").Setting("Operation", "Greater Than").Set("B", 0.01f).From(xyz, "Y", "A").Label("Top points");
			var rnd = b.Node("Input/Random Value").Set("Min", 0f).Set("Max", 1f).FromInput("Seed", "Seed").Label("Per point");
			var ruinHeight = b.Node("Utility/Math").Setting("Operation", "Multiply").FromInput("Ruin", "A").FromInput("Height", "B");
			var drop = b.Node("Utility/Math").Setting("Operation", "Multiply").From(rnd, "Value", "A").From(ruinHeight, "Value", "B");
			var negate = b.Node("Utility/Math").Setting("Operation", "Multiply").Set("B", -1f).From(drop, "Value", "A");
			var offset = b.Node("Utility/Combine XYZ").From(negate, "Value", "Y");
			var broken = b.Node("Geometry/Set Position").From(slab, "Mesh", "Geometry").From(isTop, "Result", "Selection").From(offset, "Vector", "Offset").Label("Break the top");
			var noise = b.Node("Input/Noise Texture").Set("Scale", 1.5f).Set("Detail", 2f);
			var stone = b.Node("Utility/Mix").Setting("Type", "Color").Set("A", Stone).Set("B", StoneDark).From(noise, "Fac", "Factor");
			var coloured = b.Node("Mesh/Set Color").From(broken, "Geometry", "Geometry").From(stone, "Result", "Color").Label("Stone colour");
			var collider = b.Node("Geometry/Box Collider").From(coloured, "Geometry", "Geometry");

			// Rubble: points on a ground strip either side of the wall, each an irregular little ico sphere
			var groundW = b.Node("Utility/Math").Setting("Operation", "Add").Set("B", 2f).FromInput("Length", "A");
			var groundD = b.Node("Utility/Math").Setting("Operation", "Add").Set("B", 2f).FromInput("Thickness", "A");
			var ground = b.Node("Mesh/Grid").Set("Vertices X", 2).Set("Vertices Y", 2).From(groundW, "Value", "Size X").From(groundD, "Value", "Size Y").Label("Rubble area");
			var density = b.Node("Utility/Math").Setting("Operation", "Multiply").Set("B", 3f).FromInput("Ruin", "A");
			var scatter = b.Node("Point/Distribute Points on Faces").Setting("Mode", "Poisson Disk").Set("Distance Min", 0.35f).Set("Density Factor", 1f)
				.From(ground, "Mesh", "Mesh").From(density, "Value", "Density Max").FromInput("Seed", "Seed").Label("Scatter rubble");
			var pebble = b.Node("Mesh/Ico Sphere").Set("Radius", 0.16f).Set("Subdivisions", 1);
			var lumpRnd = b.Node("Input/Random Value").Setting("Type", "Vector").Set("Min Vector", new Vector3(-0.05f, -0.05f, -0.05f)).Set("Max Vector", new Vector3(0.05f, 0.05f, 0.05f)).Set("Seed", 7);
			var lumpy = b.Node("Geometry/Set Position").From(pebble, "Mesh", "Geometry").From(lumpRnd, "Value", "Offset").Label("Lumpy pebble");
			var pebbleColour = b.Node("Mesh/Set Color").Set("Color", Rubble).From(lumpy, "Geometry", "Geometry");
			var scaleRnd = b.Node("Input/Random Value").Setting("Type", "Vector").Set("Min Vector", new Vector3(0.5f, 0.4f, 0.5f)).Set("Max Vector", new Vector3(1.6f, 1.0f, 1.6f)).Set("Seed", 3);
			var rotRnd = b.Node("Input/Random Value").Setting("Type", "Vector").Set("Min Vector", Vector3.zero).Set("Max Vector", new Vector3(360, 360, 360)).Set("Seed", 5);
			var rubble = b.Node("Point/Instance on Points").From(scatter, "Points", "Points").From(pebbleColour, "Geometry", "Instance").From(scaleRnd, "Value", "Scale").From(rotRnd, "Value", "Rotation");
			var realised = b.Node("Point/Realize Instances").From(rubble, "Instances", "Geometry");

			var join = b.Node("Geometry/Join Geometry").From(collider, "Geometry", "Geometry 1").From(realised, "Geometry", "Geometry 2");
			b.Output(join);
		}

		/// Posts along a curve with two rails swept along it
		public static void Fence(GraphBuilder b)
		{
			b.Parameter("Start", ValueKind.Vector, new Vector3(-5, 0, 0))
				.Parameter("Middle", ValueKind.Vector, new Vector3(0, 0, 4))
				.Parameter("End", ValueKind.Vector, new Vector3(5, 0, 0))
				.Parameter("Post Spacing", ValueKind.Float, 1.5f, 0.5f, 5, true)
				.Parameter("Post Height", ValueKind.Float, 1.2f, 0.5f, 3, true);

			var path = b.Node("Curve/Quadratic Bezier").Set("Resolution", 24).FromInput("Start", "Start").FromInput("Middle", "Middle").FromInput("End", "End").Label("The line of the fence");
			var postPoints = b.Node("Curve/Curve to Points").Setting("Mode", "Length").FromInput("Post Spacing", "Length").From(path, "Curve", "Curve").Label("Where the posts go");
			var postSize = b.Node("Utility/Combine XYZ").Set("X", 0.12f).Set("Z", 0.12f).FromInput("Post Height", "Y");
			var post = b.Node("Mesh/Cube").From(postSize, "Vector", "Size");
			var halfHeight = b.Node("Utility/Math").Setting("Operation", "Multiply").Set("B", 0.5f).FromInput("Post Height", "A");
			var lift = b.Node("Utility/Combine XYZ").From(halfHeight, "Value", "Y");
			var postUp = b.Node("Geometry/Transform").From(post, "Mesh", "Geometry").From(lift, "Vector", "Translation").Label("Stand the post on the ground");
			var postColour = b.Node("Mesh/Set Color").Set("Color", Wood).From(postUp, "Geometry", "Geometry");
			var posts = b.Node("Point/Instance on Points").From(postPoints, "Points", "Points").From(postColour, "Geometry", "Instance").Label("Posts (rotation from the curve)");

			var profile = b.Node("Curve/Curve Circle").Setting("Plane", "XY").Set("Resolution", 4).Set("Radius", 0.05f).Label("Rail profile");
			var smooth = b.Node("Curve/Resample Curve").Setting("Mode", "Length").Set("Length", 0.4f).From(path, "Curve", "Curve");
			var railHigh = b.Node("Utility/Math").Setting("Operation", "Multiply").Set("B", 0.85f).FromInput("Post Height", "A");
			var railLow = b.Node("Utility/Math").Setting("Operation", "Multiply").Set("B", 0.45f).FromInput("Post Height", "A");
			var liftHigh = b.Node("Utility/Combine XYZ").From(railHigh, "Value", "Y");
			var liftLow = b.Node("Utility/Combine XYZ").From(railLow, "Value", "Y");
			var pathHigh = b.Node("Geometry/Transform").From(smooth, "Curve", "Geometry").From(liftHigh, "Vector", "Translation");
			var pathLow = b.Node("Geometry/Transform").From(smooth, "Curve", "Geometry").From(liftLow, "Vector", "Translation");
			var railA = b.Node("Curve/Curve to Mesh").Set("Fill Caps", true).From(pathHigh, "Geometry", "Curve").From(profile, "Curve", "Profile Curve").Label("Upper rail");
			var railB = b.Node("Curve/Curve to Mesh").Set("Fill Caps", true).From(pathLow, "Geometry", "Curve").From(profile, "Curve", "Profile Curve").Label("Lower rail");
			var rails = b.Node("Geometry/Join Geometry").From(railA, "Mesh", "Geometry 1").From(railB, "Mesh", "Geometry 2");
			var railColour = b.Node("Mesh/Set Color").Set("Color", WoodLight).From(rails, "Geometry", "Geometry");

			var join = b.Node("Geometry/Join Geometry").From(posts, "Instances", "Geometry 1").From(railColour, "Geometry", "Geometry 2");
			var realised = b.Node("Point/Realize Instances").From(join, "Geometry", "Geometry");
			b.Output(realised);
		}

		/// Lumpy rocks scattered over a patch of ground with random size and turn
		public static void Rocks(GraphBuilder b)
		{
			b.Parameter("Area", ValueKind.Float, 12f, 2, 60, true)
				.Parameter("Spacing", ValueKind.Float, 1.2f, 0.3f, 5, true)
				.Parameter("Size", ValueKind.Float, 0.5f, 0.1f, 3, true)
				.Parameter("Roughness", ValueKind.Float, 0.25f, 0, 0.6f, true)
				.Parameter("Seed", ValueKind.Int, 1);

			var ground = b.Node("Mesh/Grid").Set("Vertices X", 2).Set("Vertices Y", 2).FromInput("Area", "Size X").FromInput("Area", "Size Y");
			var grass = b.Node("Mesh/Set Color").Set("Color", Grass).From(ground, "Mesh", "Geometry");
			var scatter = b.Node("Point/Distribute Points on Faces").Setting("Mode", "Poisson Disk").Set("Density Max", 6f).Set("Density Factor", 1f)
				.From(ground, "Mesh", "Mesh").FromInput("Spacing", "Distance Min").FromInput("Seed", "Seed");

			// The rock: an ico sphere pushed in and out along its normals by a random amount per point
			var sphere = b.Node("Mesh/Ico Sphere").Set("Radius", 1f).Set("Subdivisions", 1);
			var normal = b.Node("Input/Normal");
			var bump = b.Node("Input/Random Value").Set("Min", -1f).Set("Max", 1f).Set("Seed", 11);
			var amount = b.Node("Utility/Math").Setting("Operation", "Multiply").From(bump, "Value", "A").FromInput("Roughness", "B");
			var push = b.Node("Utility/Vector Math").Setting("Operation", "Scale").From(normal, "Normal", "A").From(amount, "Value", "Scale");
			var rock = b.Node("Geometry/Set Position").From(sphere, "Mesh", "Geometry").From(push, "Vector", "Offset").Label("Lumpy rock");
			var shade = b.Node("Input/Random Value").Set("Min", 0.8f).Set("Max", 1.2f).Set("Seed", 13);
			var tint = b.Node("Utility/Mix").Setting("Type", "Color").Set("A", Color.black).Set("B", Rock).From(shade, "Value", "Factor");
			var rockColour = b.Node("Mesh/Set Color").From(rock, "Geometry", "Geometry").From(tint, "Result", "Color").Label("Per-face shade");

			var sizeRnd = b.Node("Input/Random Value").Setting("Type", "Vector").Set("Min Vector", new Vector3(0.6f, 0.4f, 0.6f)).Set("Max Vector", new Vector3(1.5f, 1.0f, 1.5f)).Set("Seed", 2);
			var size = b.Node("Utility/Vector Math").Setting("Operation", "Scale").From(sizeRnd, "Value", "A").FromInput("Size", "Scale");
			var turn = b.Node("Input/Random Value").Setting("Type", "Vector").Set("Min Vector", Vector3.zero).Set("Max Vector", new Vector3(20, 360, 20)).Set("Seed", 4);
			var rocks = b.Node("Point/Instance on Points").From(scatter, "Points", "Points").From(rockColour, "Geometry", "Instance").From(size, "Vector", "Scale").From(turn, "Value", "Rotation");
			var sunk = b.Node("Point/Transform Instances").Set("Translation", new Vector3(0, -0.25f, 0)).From(rocks, "Instances", "Instances").Label("Sink into the ground");
			var realised = b.Node("Point/Realize Instances").From(sunk, "Instances", "Geometry");
			var join = b.Node("Geometry/Join Geometry").From(grass, "Geometry", "Geometry 1").From(realised, "Geometry", "Geometry 2");
			b.Output(join);
		}

		/// A round tower of stacked floors, each a little smaller, a glass band round each and a planted terrace
		public static void Tower(GraphBuilder b)
		{
			b.Parameter("Floors", ValueKind.Int, 6, 1, 20, true)
				.Parameter("Radius", ValueKind.Float, 4f, 1, 12, true)
				.Parameter("Floor Height", ValueKind.Float, 3f, 2, 5, true)
				.Parameter("Taper", ValueKind.Float, 0.45f, 0, 0.8f, true)
				.Parameter("Terrace", ValueKind.Float, 0.8f, 0, 3, true);

			// One floor: a slab with a glass band, and a wider planted terrace ring at its foot
			var slab = b.Node("Mesh/Cylinder").Set("Vertices", 10).Set("Radius", 1f).FromInput("Floor Height", "Depth").Label("Floor (unit radius)");
			var slabWhite = b.Node("Mesh/Set Color").Set("Color", White).From(slab, "Mesh", "Geometry");
			var glass = b.Node("Mesh/Inset Faces").Set("Thickness", 0.15f).Set("Depth", -0.05f).From(slabWhite, "Geometry", "Mesh").From(slab, "Side", "Selection").Label("Window band");
			var glassColour = b.Node("Mesh/Set Color").Set("Color", Glass).From(glass, "Mesh", "Geometry").From(glass, "Top", "Selection");
			var terraceR = b.Node("Utility/Math").Setting("Operation", "Add").Set("A", 1f).FromInput("Terrace", "B");
			var terrace = b.Node("Mesh/Cylinder").Set("Vertices", 10).Set("Depth", 0.3f).From(terraceR, "Value", "Radius");
			var terraceWhite = b.Node("Mesh/Set Color").Set("Color", White).From(terrace, "Mesh", "Geometry");
			var plantColour = b.Node("Mesh/Set Color").Set("Color", Planting).From(terraceWhite, "Geometry", "Geometry").From(terrace, "Top", "Selection").Label("Planted terrace");
			var halfH = b.Node("Utility/Math").Setting("Operation", "Multiply").Set("B", 0.5f).FromInput("Floor Height", "A");
			var terraceLift = b.Node("Utility/Combine XYZ").Set("Y", -0.15f);
			var terraceDown = b.Node("Geometry/Transform").From(plantColour, "Geometry", "Geometry").From(terraceLift, "Vector", "Translation");
			var slabLift = b.Node("Utility/Combine XYZ").From(halfH, "Value", "Y");
			var slabUp = b.Node("Geometry/Transform").From(glassColour, "Geometry", "Geometry").From(slabLift, "Vector", "Translation");
			var floor = b.Node("Geometry/Join Geometry").From(slabUp, "Geometry", "Geometry 1").From(terraceDown, "Geometry", "Geometry 2").Label("One floor");

			// Floors stacked along a line, each scaled down with its index (a field on the points)
			var top = b.Node("Utility/Math").Setting("Operation", "Multiply").FromInput("Floors", "A").FromInput("Floor Height", "B");
			var topV = b.Node("Utility/Combine XYZ").From(top, "Value", "Y");
			var count = b.Node("Utility/Math").Setting("Operation", "Add").Set("B", 1f).FromInput("Floors", "A");
			var countI = b.Node("Utility/Float to Integer").From(count, "Value", "Float");
			var spine = b.Node("Curve/Curve Line").Set("Start", Vector3.zero).From(topV, "Vector", "End").From(countI, "Integer", "Resolution").Label("Spine");
			var floorPoints = b.Node("Curve/Curve to Points").Setting("Mode", "Evaluated").From(spine, "Curve", "Curve");
			var notLast = b.Node("Input/Index");
			var isFloor = b.Node("Utility/Compare").Setting("Operation", "Less Than").From(notLast, "Index", "A").FromInput("Floors", "B").Label("All but the roof point");
			var shrink = b.Node("Utility/Map Range").Set("To Min", 1f).From(notLast, "Index", "Value").FromInput("Floors", "From Max");
			var taperTo = b.Node("Utility/Math").Setting("Operation", "Subtract").Set("A", 1f).FromInput("Taper", "B");
			b.Link(taperTo, "Value", shrink, "To Max");
			var radius = b.Node("Utility/Math").Setting("Operation", "Multiply").From(shrink, "Result", "A").FromInput("Radius", "B");
			var scale = b.Node("Utility/Combine XYZ").Set("Y", 1f).From(radius, "Value", "X").From(radius, "Value", "Z");
			var upright = b.Node("Input/Vector").Set("Value", Vector3.zero).Label("No turn (the spine's own rotation would tip the floors)");
			var floors = b.Node("Point/Instance on Points").From(upright, "Value", "Rotation").From(floorPoints, "Points", "Points").From(isFloor, "Result", "Selection").From(floor, "Geometry", "Instance").From(scale, "Vector", "Scale").Label("Stack the floors");
			var realised = b.Node("Point/Realize Instances").From(floors, "Instances", "Geometry");
			var collider = b.Node("Geometry/Box Collider").From(realised, "Geometry", "Geometry");
			b.Output(collider);
		}
	}
}
