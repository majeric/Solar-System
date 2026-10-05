using UnityEngine;

namespace GeometryNodes
{
	public static partial class ExampleGraphs
	{
		/// The modelling nodes: two raised walkway decks meeting at a T merged by a Boolean Union (no internal
		/// faces or doubled deck where they join), a stone wall with windows and a doorway cut by Difference and its
		/// top broken off by a jagged cutter, and two small white blocks, one chamfered and one rounded by Bevel
		public static void RuinAndWalkways(GraphBuilder b)
		{
			GraphBuilder.NodeRef Box(Vector3 size, Vector3 at)
			{
				var cube = b.Node("Mesh/Cube").Set("Size", size);
				return b.Node("Geometry/Transform").Set("Translation", at).From(cube, "Mesh", "Geometry");
			}

			GraphBuilder.NodeRef Join(params GraphBuilder.NodeRef[] parts)
			{
				var join = b.Node("Geometry/Join Geometry");
				// Each part from its own geometry output (a Boolean's is "Mesh": joined as "Geometry", the ruin went missing)
				for (var i = 0; i < parts.Length; i++)
				{
					join.From(parts[i], NodeRegistry.Create(parts[i].Data.type, parts[i].Data).Outputs.Find(p => p.Kind == ValueKind.Geometry).Name, "Geometry " + (i + 1));
				}
				return join;
			}

			// Walkways: a deck along x met by one along z, on posts; B holds several parts, all merged in one Union
			var deckA = Box(new Vector3(6, 0.3f, 1.4f), new Vector3(-2, 2.5f, -3));
			var deckB = Box(new Vector3(1.4f, 0.3f, 4), new Vector3(-2, 2.5f, -0.6f));
			var post1 = Box(new Vector3(0.35f, 2.5f, 0.35f), new Vector3(-4.5f, 1.25f, -3));
			var post2 = Box(new Vector3(0.35f, 2.5f, 0.35f), new Vector3(0.5f, 1.25f, -3));
			var post3 = Box(new Vector3(0.35f, 2.5f, 0.35f), new Vector3(-2, 1.25f, 1));
			var walkParts = Join(deckB, post1, post2, post3).Label("Deck, posts");
			var walkways = b.Node("Mesh/Boolean").Setting("Operation", "Union").From(deckA, "Geometry", "Mesh A").From(walkParts, "Geometry", "Mesh B").Label("Merge the walkways");
			var walkWhite = b.Node("Mesh/Set Color").Set("Color", White).From(walkways, "Mesh", "Geometry");

			// The ruin: a stone wall, windows and a doorway cut out (their reveals take the cutters' darker stone)
			var wall = Box(new Vector3(6, 3, 0.5f), new Vector3(-1, 1.5f, 2.5f));
			var wallStone = b.Node("Mesh/Set Color").Set("Color", Stone).From(wall, "Geometry", "Geometry");
			var window1 = Box(new Vector3(0.8f, 1, 1), new Vector3(-3, 1.8f, 2.5f));
			var window2 = Box(new Vector3(0.8f, 1, 1), new Vector3(0.9f, 1.8f, 2.5f));
			var door = Box(new Vector3(1, 2.1f, 1), new Vector3(-1, 1, 2.5f));
			var openings = b.Node("Mesh/Set Color").Set("Color", StoneDark).From(Join(window1, window2, door), "Geometry", "Geometry").Label("Windows and door");
			var holed = b.Node("Mesh/Boolean").Setting("Operation", "Difference").From(wallStone, "Geometry", "Mesh A").From(openings, "Geometry", "Mesh B").Label("Cut the openings");

			// A jagged lump (a subdivided box with its points jittered) bites the top corner off
			var lump = b.Node("Mesh/Cube").Set("Size", new Vector3(3.5f, 2.2f, 2));
			var fine = b.Node("Mesh/Subdivide Mesh").Set("Level", 2).From(lump, "Mesh", "Mesh");
			var jitter = b.Node("Input/Random Value").Setting("Type", "Vector").Set("Min Vector", new Vector3(-0.35f, -0.35f, -0.1f)).Set("Max Vector", new Vector3(0.35f, 0.35f, 0.1f)).Set("Seed", 9);
			var jagged = b.Node("Geometry/Set Position").From(fine, "Mesh", "Geometry").From(jitter, "Value", "Offset").Label("Jagged break");
			var placed = b.Node("Geometry/Transform").Set("Translation", new Vector3(1.6f, 3.4f, 2.5f)).Set("Rotation", new Vector3(0, 0, 20)).From(jagged, "Geometry", "Geometry");
			var breakColour = b.Node("Mesh/Set Color").Set("Color", Rubble).From(placed, "Geometry", "Geometry");
			var ruin = b.Node("Mesh/Boolean").Setting("Operation", "Difference").From(holed, "Mesh", "Mesh A").From(breakColour, "Geometry", "Mesh B").Label("Break the top");

			// Bevel: a chamfered block and a rounded one
			var block1 = b.Node("Mesh/Cube").Set("Size", new Vector3(1.2f, 1.2f, 1.2f));
			var chamfer = b.Node("Mesh/Bevel").Set("Width", 0.15f).Set("Segments", 1).From(block1, "Mesh", "Mesh").Label("Chamfer");
			var chamferPlaced = b.Node("Geometry/Transform").Set("Translation", new Vector3(3.5f, 0.6f, -2.5f)).From(chamfer, "Mesh", "Geometry");
			var block2 = b.Node("Mesh/Cube").Set("Size", new Vector3(1.2f, 1.2f, 1.2f));
			var round = b.Node("Mesh/Bevel").Set("Width", 0.2f).Set("Segments", 3).From(block2, "Mesh", "Mesh").Label("Rounded");
			var roundPlaced = b.Node("Geometry/Transform").Set("Translation", new Vector3(3.5f, 0.6f, -0.5f)).From(round, "Mesh", "Geometry");
			var blocks = b.Node("Mesh/Set Color").Set("Color", White).From(Join(chamferPlaced, roundPlaced), "Geometry", "Geometry");

			b.Output(Join(walkWhite, ruin, blocks));
		}
	}
}
