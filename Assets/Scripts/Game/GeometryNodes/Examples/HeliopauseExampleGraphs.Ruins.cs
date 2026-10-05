using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes
{
	public static partial class HeliopauseExampleGraphs
	{
		/// Humble Abode's older ruins: a building's foundation of low broken walls, a long wall wandering in height
		/// with gaps, a round tower's stump broken off high on one side, and fallen blocks, all mossed on top
		public static void Ruins(GraphBuilder b)
		{
			GraphBuilder.NodeRef outline = b.Node("Geometry/Transform").Set("Translation", new Vector3(-8, 0, 6))
				.From(b.Node("Building/Footprint").Set("Width", 12f).Set("Depth", 8f).Set("Corner Radius", 0f), "Curve", "Geometry");
			GraphBuilder.NodeRef foundation = b.Node("Town/Ruin Wall").Set("Thickness", 0.6f).Set("Max Height", 1.6f).Set("Gap", 0.15f).Set("Seed", 1)
				.From(outline, "Geometry", "Curve").Label("Foundation walls");
			GraphBuilder.NodeRef line = b.Node("Curve/Curve From Points").Set("Points", "-20,0,-6; 0,0,-10; 14,0,-8").Label("Long wall");
			GraphBuilder.NodeRef wall = b.Node("Town/Ruin Wall").Set("Max Height", 2.6f).Set("Gap", 0.2f).Set("Seed", 2).From(line, "Curve", "Curve");
			GraphBuilder.NodeRef ring = b.Node("Geometry/Transform").Set("Translation", new Vector3(12, 0, 8))
				.From(b.Node("Curve/Curve Circle").Set("Resolution", 12).Set("Radius", 3.4f), "Curve", "Geometry");
			GraphBuilder.NodeRef tower = b.Node("Town/Ruin Wall").Setting("Break", "Tower").Set("Thickness", 0.9f).Set("Max Height", 7f).Set("Seed", 3)
				.From(ring, "Geometry", "Curve").Label("Tower stump");

			GraphBuilder.NodeRef fallen = b.Node("Geometry/Join Geometry").From(foundation, "Rubble", "Geometry 1").From(wall, "Rubble", "Geometry 2").From(tower, "Rubble", "Geometry 3");
			GraphBuilder.NodeRef block = b.Node("Mesh/Set Color").Set("Color", RuinWallNode.StoneDark).From(b.Node("Mesh/Cube").Set("Size", new Vector3(0.7f, 0.4f, 0.5f)), "Mesh", "Geometry");
			GraphBuilder.NodeRef turn = b.Node("Input/Random Value").Setting("Type", "Vector").Set("Min Vector", new Vector3(-20, 0, -20)).Set("Max Vector", new Vector3(20, 360, 20)).Set("Seed", 4);
			GraphBuilder.NodeRef rubble = b.Node("Point/Instance on Points").From(fallen, "Geometry", "Points").From(block, "Geometry", "Instance").From(turn, "Value", "Rotation");

			b.Output(b.Node("Geometry/Join Geometry").From(foundation, "Mesh", "Geometry 1").From(wall, "Mesh", "Geometry 2").From(tower, "Mesh", "Geometry 3")
				.From(rubble, "Instances", "Geometry 4"));
		}
	}
}
