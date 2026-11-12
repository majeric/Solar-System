using UnityEngine;

namespace GeometryNodes
{
	public static partial class ExampleGraphs
	{
		public static readonly Color Bark = new(0.40f, 0.27f, 0.17f);

		/// A wood of oaks with levels of detail: the full tree near, a simplified one (its points snapped to a coarse
		/// grid) from Middle Distance, a blob on a stick from Far Distance. Walk the camera through it to see them
		/// switch; the renderer draws the trees as copies (objects with a LODGroup, or GPU-instanced by distance).
		public static void LevelsOfDetail(GraphBuilder b)
		{
			b.Parameter("Area", ValueKind.Float, 46f, 10, 200, true)
				.Parameter("Spacing", ValueKind.Float, 5f, 2, 20, true)
				.Parameter("Middle Distance", ValueKind.Float, 25f, 0, 500, true, "Metres from the camera where the simplified tree takes over")
				.Parameter("Far Distance", ValueKind.Float, 50f, 0, 1000, true, "Metres from the camera where the stand-in takes over")
				.Parameter("Cull Distance", ValueKind.Float, 0f, 0, 2000, true, "Metres from the camera past which nothing is drawn (0: never)")
				.Parameter("Seed", ValueKind.Int, 1);

			var tree = b.Node("Plant/Tree").Setting("Species", "Oak").Set("Height", 1f).FromInput("Seed", "Seed").Label("Oak");
			var levels = Levels(b, tree, "Mesh", Simplified(b, tree, "Mesh", 0.12f), StandIn(b, tree, "Mesh", TreeNode.DefaultColour("Oak"), false))
				.FromInput("Middle Distance", "Middle Distance").FromInput("Far Distance", "Far Distance").FromInput("Cull Distance", "Cull Distance");

			var ground = b.Node("Mesh/Grid").Set("Vertices X", 2).Set("Vertices Y", 2).FromInput("Area", "Size X").FromInput("Area", "Size Y");
			var spots = b.Node("Point/Distribute Points on Faces").Setting("Mode", "Poisson Disk").Set("Density Max", 2f).Set("Density Factor", 1f)
				.From(ground, "Mesh", "Mesh").FromInput("Spacing", "Distance Min").FromInput("Seed", "Seed");
			var height = b.Node("Input/Random Value").Set("Min", 5f).Set("Max", 8f).Set("Seed", 3);
			var size = b.Node("Utility/Combine XYZ").From(height, "Value", "X").From(height, "Value", "Y").From(height, "Value", "Z");
			var turn = b.Node("Input/Random Value").Setting("Type", "Vector").Set("Min Vector", Vector3.zero).Set("Max Vector", new Vector3(0, 360, 0)).Set("Seed", 4);
			var wood = b.Node("Point/Instance on Points").From(spots, "Points", "Points").From(levels, "Geometry", "Instance").From(size, "Vector", "Scale")
				.From(turn, "Value", "Rotation").Label("Oak");
			b.Output(wood, "Instances");
		}

		/// A Level of Detail node fed the three levels (each a node's geometry output)
		public static GraphBuilder.NodeRef Levels(GraphBuilder b, GraphBuilder.NodeRef near, string port, GraphBuilder.NodeRef middle, GraphBuilder.NodeRef far) =>
			b.Node("Geometry/Level of Detail").From(near, port, "Near").From(middle, "Geometry", "Middle").From(far, "Geometry", "Far");

		/// A shape simplified by vertex clustering: every point snapped to the middle of its cell of a grid this size,
		/// then points that meet merged, and faces that collapse dropped. Coarse, but it keeps the silhouette and the
		/// colours (faces keep theirs), at a fraction of the faces. Its "Geometry" out. nearest snaps to the grid's
		/// points instead of its cells' middles, so a building standing at height 0 stays on the ground.
		public static GraphBuilder.NodeRef Simplified(GraphBuilder b, GraphBuilder.NodeRef shape, string port, float cell, bool nearest = false)
		{
			var half = Vector3.one * (cell * 0.5f);
			var position = nearest
				? (b.Node("Utility/Vector Math").Setting("Operation", "Add").From(b.Node("Input/Position"), "Position", "A").Set("B", half), "Vector")
				: (b.Node("Input/Position"), "Position");
			var snapped = b.Node("Utility/Vector Math").Setting("Operation", "Snap").From(position.Item1, position.Item2, "A").Set("B", Vector3.one * cell);
			var centred = nearest ? snapped : b.Node("Utility/Vector Math").Setting("Operation", "Add").From(snapped, "Vector", "A").Set("B", half);
			var moved = b.Node("Geometry/Set Position").From(shape, port, "Geometry").From(centred, "Vector", "Position").Label("Snap to a grid");
			return b.Node("Geometry/Merge by Distance").Set("Distance", cell * 0.25f).From(moved, "Geometry", "Geometry").Label("Simplified");
		}

		/// The same, on a grid fitted to the shape's own bounds: on each axis as near the cell as divides the shape's size evenly, from its
		/// lowest corner, so its outer faces stay exactly where they are. A part that is stacked or stretched (a 3.4 m storey, a terrace
		/// bay) then keeps its height and depth, and nothing overlaps its neighbour; a part thinner than the cell keeps its two faces
		public static GraphBuilder.NodeRef Simplified(GraphBuilder b, GraphBuilder.NodeRef shape, string port, float cell, Bounds fit)
		{
			Vector3 size = fit.size;
			Vector3 step = new Vector3(Step(size.x, cell), Step(size.y, cell), Step(size.z, cell));
			var from = b.Node("Utility/Vector Math").Setting("Operation", "Add").From(b.Node("Input/Position"), "Position", "A").Set("B", step * 0.5f - fit.min);
			var snapped = b.Node("Utility/Vector Math").Setting("Operation", "Snap").From(from, "Vector", "A").Set("B", step);
			var back = b.Node("Utility/Vector Math").Setting("Operation", "Add").From(snapped, "Vector", "A").Set("B", fit.min);
			var moved = b.Node("Geometry/Set Position").From(shape, port, "Geometry").From(back, "Vector", "Position").Label("Snap to the part's grid");
			float least = Mathf.Min(step.x > 0 ? step.x : cell, Mathf.Min(step.y > 0 ? step.y : cell, step.z > 0 ? step.z : cell));
			return b.Node("Geometry/Merge by Distance").Set("Distance", least * 0.25f).From(moved, "Geometry", "Geometry").Label("Simplified");
		}

		/// A grid step near the cell that divides a size evenly (0 for no size: the axis is left as it is)
		private static float Step(float size, float cell) => size > 1e-4f ? size / Mathf.Max(1, Mathf.Round(size / cell)) : 0;

		/// A far stand-in of 30-odd triangles sized to the shape's bounding box: a crown (a twenty-faced blob, or a
		/// seven-sided cone for conifers) in colour on a five-sided bark trunk (none with trunk false, for a tree whose
		/// own trunk goes into every level). Its "Geometry" out.
		public static GraphBuilder.NodeRef StandIn(GraphBuilder b, GraphBuilder.NodeRef shape, string port, Color colour, bool cone, string colourInput = null,
			bool trunk = true)
		{
			var box = b.Node("Geometry/Bounding Box").From(shape, port, "Geometry");
			var extent = b.Node("Utility/Vector Math").Setting("Operation", "Subtract").From(box, "Max", "A").From(box, "Min", "B");
			GraphBuilder.NodeRef Part(GraphBuilder.NodeRef mesh, Vector3 centre, Vector3 scale)
			{
				var at = b.Node("Utility/Vector Math").Setting("Operation", "Multiply").From(extent, "Vector", "A").Set("B", centre);
				var place = b.Node("Utility/Vector Math").Setting("Operation", "Add").From(box, "Min", "A").From(at, "Vector", "B");
				var sized = b.Node("Utility/Vector Math").Setting("Operation", "Multiply").From(extent, "Vector", "A").Set("B", scale);
				return b.Node("Geometry/Transform").From(mesh, "Mesh", "Geometry").From(place, "Vector", "Translation").From(sized, "Vector", "Scale");
			}

			// Unit-sized meshes (1 across, 1 tall, centred), placed and stretched by the box
			var crownMesh = cone
				? b.Node("Mesh/Cone").Set("Vertices", 7).Set("Radius Bottom", 0.5f).Set("Depth", 1f)
				: b.Node("Mesh/Ico Sphere").Set("Radius", 0.5f).Set("Subdivisions", 0);
			var crown = cone ? Part(crownMesh, new Vector3(0.5f, 0.6f, 0.5f), new Vector3(0.85f, 0.8f, 0.85f))
				: Part(crownMesh, new Vector3(0.5f, 0.64f, 0.5f), new Vector3(0.9f, 0.64f, 0.9f));
			var green = b.Node("Mesh/Set Color").Set("Color", colour).From(crown, "Geometry", "Geometry").Label("Crown");
			if (colourInput != null)
			{
				green.FromInput(colourInput, "Color");
			}
			if (!trunk)
			{
				return green;
			}
			var stick = Part(b.Node("Mesh/Cylinder").Set("Vertices", 5).Set("Radius", 0.5f).Set("Depth", 1f), new Vector3(0.5f, 0.2f, 0.5f), new Vector3(0.08f, 0.4f, 0.08f));
			var brown = b.Node("Mesh/Set Color").Set("Color", Bark).From(stick, "Geometry", "Geometry").Label("Trunk");
			return b.Node("Geometry/Join Geometry").From(green, "Geometry", "Geometry 1").From(brown, "Geometry", "Geometry 2").Label("Stand-in");
		}
	}
}
