using GeometryNodes;
using UnityEditor;
using UnityEngine;

namespace Heliopause.GeometryNodes.Editor
{
	/// The standing stones, Humble Abode's oldest ancient sites (Layout.AncientSites): a ring of tall stones on the fells and the
	/// heath, in the ruins' stone, lichened on top
	public static partial class LandmarkGraphs
	{
		/// Makes (or remakes, keeping its asset id) the standing stones' graph on its own
		public static GeometryGraph CreateStandingStones()
		{
			GeometryGraph graph = Save("Standing Stones", StandingStones);
			AssetDatabase.SaveAssets();
			return graph;
		}

		/// A ring of Count stones Radius out, about one in six gone, each about 3.4 m tall with its broad face to the middle, leaning
		/// a little its own way; a low flat stone in the middle and one fallen outside the ring
		private static void StandingStones(GraphBuilder b)
		{
			// (declared through CityGraphs.Param, so its parts can take them)
			CityGraphs.Param(b, "Seed", ValueKind.Int, 0, "Makes a different one");
			CityGraphs.Param(b, "Radius", ValueKind.Float, 7f, "How far out the ring stands (m)", 4, 12, true);
			CityGraphs.Param(b, "Count", ValueKind.Int, 11, "How many stones the ring had", 6, 20, true);
			// (each stone stands on the ground by itself: marked Rooted, it moves as one to the ground under it where the ring is placed)
			GraphBuilder.NodeRef ring = CityGraphs.Part(b, "Ring", StoneRing).Label("Rooted: Ring");
			GraphBuilder.NodeRef lying = CityGraphs.Part(b, "Lying stones", LyingStones).Label("Rooted: Lying stones");
			b.Output(b.Node("Mesh/Set Material").Set("Material Index", Stone).From(Join(b, ring, lying), "Geometry", "Geometry").Label("All stone"));
		}

		private static GraphBuilder.NodeRef StoneRing(GraphBuilder b)
		{
			GraphBuilder.NodeRef circle = b.Node("Curve/Curve Circle").Set("Resolution", 32).FromInput("Radius", "Radius");
			GraphBuilder.NodeRef spots = b.Node("Curve/Curve to Points").FromInput("Count", "Count").From(circle, "Curve", "Curve").Label("Around the ring");
			GraphBuilder.NodeRef standing = b.Node("Geometry/Delete Geometry").Setting("Domain", "Point").From(spots, "Points", "Geometry")
				.From(b.Node("Input/Random Value").Setting("Type", "Bool").Set("Probability", 0.17f).From(SeedPlus(b, 1), "Value", "Seed"), "Value", "Selection").Label("One in six gone");
			// (turned by its bearing from the middle, so its broad face looks inwards)
			GraphBuilder.NodeRef where = b.Node("Utility/Separate XYZ").From(b.Node("Input/Position"), "Position", "Vector");
			GraphBuilder.NodeRef bearing = M(b, "Multiply", M(b, "Arctan2", V.Of(where, "X"), V.Of(where, "Z")), Mathf.Rad2Deg).Label("Bearing from the middle");
			GraphBuilder.NodeRef lean = b.Node("Utility/Vector Math").Setting("Operation", "Add").From(Vec(b, 0f, bearing, 0f), "Vector", "A")
				.From(RndEach(b, 2, new Vector3(-5, -8, -4), new Vector3(5, 8, 4)), "Value", "B").Label("Facing the middle, leaning");
			GraphBuilder.NodeRef stone = TopBlock(b, new Vector3(1.2f, 3.4f, 0.65f), new Vector3(0, 1.5f, 0), StoneColour(b, 3), RuinWallNode.Lichen);
			GraphBuilder.NodeRef stones = b.Node("Point/Instance on Points").From(standing, "Geometry", "Points").From(stone, "Geometry", "Instance").From(lean, "Vector", "Rotation")
				.From(RndEach(b, 4, new Vector3(0.8f, 0.7f, 0.8f), new Vector3(1.25f, 1.35f, 1.2f)), "Value", "Scale").Label("Standing stones");
			return b.Node("Point/Realize Instances").From(stones, "Instances", "Geometry");
		}

		private static GraphBuilder.NodeRef LyingStones(GraphBuilder b)
		{
			GraphBuilder.NodeRef stone = StoneColour(b, 5);
			GraphBuilder.NodeRef altar = TopBlock(b, new Vector3(1.9f, 0.8f, 1.1f), new Vector3(0, 0.3f, 0), stone, RuinWallNode.Moss).Label("The flat stone in the middle");
			GraphBuilder.NodeRef fallen = TopBlock(b, new Vector3(1.2f, 0.6f, 3.3f), Vector3.zero, stone, RuinWallNode.Moss);
			GraphBuilder.NodeRef outside = b.Node("Geometry/Transform").Set("Rotation", new Vector3(0, 35, 4)).From(Vec(b, M(b, "Add", "Radius", 2.2f), 0.2f, 1.5f), "Vector", "Translation")
				.From(fallen, "Geometry", "Geometry").Label("A fallen stone outside the ring");
			return Join(b, altar, outside);
		}
	}
}
