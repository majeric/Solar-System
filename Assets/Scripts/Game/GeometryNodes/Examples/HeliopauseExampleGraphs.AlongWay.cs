using UnityEngine;
using GeometryNodes;
using static GeometryNodes.ExampleGraphs;

namespace Heliopause.GeometryNodes
{
	public static partial class HeliopauseExampleGraphs
	{
		/// A city walkway furnished the way Fair Weather's props are: lamps with real point lights 0.8 m off its edge
		/// every 22 m on alternating sides, a bench with a bin 1.2 m off every 45 m, clipped hedges both sides every
		/// 6.5 m with every 4th left out, and street trees behind them; all kept clear of the path that crosses it.
		public static void AlongAWay(GraphBuilder b)
		{
			var walk = b.Node("Curve/Curve From Points").Set("Points", "-23,0,-3; -8,0,4; 8,0,-4; 23,0,3").Label("Walkway");
			var cross = b.Node("Curve/Curve From Points").Set("Points", "2,0,-23; 2,0,23").Label("Crossing path");
			var ways = b.Node("Geometry/Join Geometry").From(walk, "Curve", "Geometry 1").From(cross, "Curve", "Geometry 2");
			var decks = b.Node("Town/Way").Set("Width", 3f).From(ways, "Geometry", "Curve");

			// A lamp: a white post 4 m tall with a lantern head, and a real light just under it
			var post = b.Node("Mesh/Cylinder").Set("Vertices", 8).Set("Radius", 0.07f).Set("Depth", 4f);
			var postUp = b.Node("Geometry/Transform").Set("Translation", new Vector3(0, 2, 0)).From(post, "Mesh", "Geometry");
			var head = b.Node("Mesh/Cube").Set("Size", new Vector3(0.35f, 0.25f, 0.35f));
			var headUp = b.Node("Geometry/Transform").Set("Translation", new Vector3(0, 4.1f, 0)).From(head, "Mesh", "Geometry");
			var lampPost = b.Node("Mesh/Set Color").Set("Color", White)
				.From(b.Node("Geometry/Join Geometry").From(postUp, "Geometry", "Geometry 1").From(headUp, "Geometry", "Geometry 2"), "Geometry", "Geometry");
			var lamp = b.Node("Geometry/Point Light").Set("Position", new Vector3(0, 3.8f, 0)).Set("Color", PointLightNode.WarmWhite)
				.Set("Range", 12f).Set("Intensity", 1.5f).From(lampPost, "Geometry", "Geometry").Label("A real lamp");
			var lampSpots = b.Node("Town/Along Way").Set("Spacing", 22f).Set("Offset", 0.8f).Set("Clearance", 2.1f)
				.From(walk, "Curve", "Curve").From(ways, "Geometry", "Keep Clear").Label("Lamps every 22 m");
			var lamps = b.Node("Point/Instance on Points").From(lampSpots, "Points", "Points").From(lamp, "Geometry", "Instance");

			// A bench (seat and back, facing the way) with a bin beside it
			var seat = b.Node("Mesh/Cube").Set("Size", new Vector3(1.8f, 0.1f, 0.5f));
			var seatUp = b.Node("Geometry/Transform").Set("Translation", new Vector3(0, 0.45f, 0)).From(seat, "Mesh", "Geometry");
			var back = b.Node("Mesh/Cube").Set("Size", new Vector3(1.8f, 0.45f, 0.08f));
			var backUp = b.Node("Geometry/Transform").Set("Translation", new Vector3(0, 0.75f, -0.25f)).From(back, "Mesh", "Geometry");
			var legs = b.Node("Mesh/Cube").Set("Size", new Vector3(1.5f, 0.4f, 0.4f));
			var legsUp = b.Node("Geometry/Transform").Set("Translation", new Vector3(0, 0.2f, 0)).From(legs, "Mesh", "Geometry");
			var bench = b.Node("Mesh/Set Color").Set("Color", WoodLight)
				.From(b.Node("Geometry/Join Geometry").From(seatUp, "Geometry", "Geometry 1").From(backUp, "Geometry", "Geometry 2").From(legsUp, "Geometry", "Geometry 3"), "Geometry", "Geometry");
			var bin = b.Node("Mesh/Cylinder").Set("Vertices", 8).Set("Radius", 0.25f).Set("Depth", 0.8f);
			var binAt = b.Node("Mesh/Set Color").Set("Color", White)
				.From(b.Node("Geometry/Transform").Set("Translation", new Vector3(1.6f, 0.4f, 0)).From(bin, "Mesh", "Geometry"), "Geometry", "Geometry");
			var benchAndBin = b.Node("Geometry/Join Geometry").From(bench, "Geometry", "Geometry 1").From(binAt, "Geometry", "Geometry 2");
			var benchSpots = b.Node("Town/Along Way").Set("Spacing", 45f).Set("Offset", 1.2f).Setting("Sides", "Right").Set("Clearance", 2.1f)
				.From(walk, "Curve", "Curve").From(ways, "Geometry", "Keep Clear").Label("Benches every 45 m");
			var benches = b.Node("Point/Instance on Points").From(benchSpots, "Points", "Points").From(benchAndBin, "Geometry", "Instance");

			// Clipped hedges along both sides, gaps every fourth and at the crossing
			var hedge = b.Node("Mesh/Set Color").Set("Color", Planting)
				.From(b.Node("Geometry/Transform").Set("Translation", new Vector3(0, 0.45f, 0)).From(b.Node("Mesh/Cube").Set("Size", new Vector3(5.6f, 0.9f, 0.8f)), "Mesh", "Geometry"), "Geometry", "Geometry");
			var hedgeSpots = b.Node("Town/Along Way").Set("Spacing", 6.5f).Set("Offset", 1.6f).Setting("Sides", "Both").Set("Skip Every", 4).Set("Clearance", 4.5f)
				.From(walk, "Curve", "Curve").From(cross, "Curve", "Keep Clear").Label("Hedges");
			var hedges = b.Node("Point/Instance on Points").From(hedgeSpots, "Points", "Points").From(hedge, "Geometry", "Instance");

			// Street trees behind the hedges
			var trunk = b.Node("Mesh/Set Color").Set("Color", Wood)
				.From(b.Node("Geometry/Transform").Set("Translation", new Vector3(0, 1.2f, 0)).From(b.Node("Mesh/Cylinder").Set("Vertices", 6).Set("Radius", 0.15f).Set("Depth", 2.4f), "Mesh", "Geometry"), "Geometry", "Geometry");
			var crown = b.Node("Mesh/Set Color").Set("Color", Garden)
				.From(b.Node("Geometry/Transform").Set("Translation", new Vector3(0, 3.6f, 0)).From(b.Node("Mesh/Ico Sphere").Set("Radius", 1.6f), "Mesh", "Geometry"), "Geometry", "Geometry");
			var tree = b.Node("Geometry/Join Geometry").From(trunk, "Geometry", "Geometry 1").From(crown, "Geometry", "Geometry 2");
			var treeSpots = b.Node("Town/Along Way").Set("Spacing", 13f).Set("Offset", 3.4f).Set("Clearance", 5f)
				.From(walk, "Curve", "Curve").From(cross, "Curve", "Keep Clear").Label("Street trees");
			var trees = b.Node("Point/Instance on Points").From(treeSpots, "Points", "Points").From(tree, "Geometry", "Instance");

			b.Output(b.Node("Geometry/Join Geometry").From(decks, "Mesh", "Geometry 1").From(lamps, "Instances", "Geometry 2")
				.From(benches, "Instances", "Geometry 3").From(hedges, "Instances", "Geometry 4").From(trees, "Instances", "Geometry 5"));
		}
	}
}
