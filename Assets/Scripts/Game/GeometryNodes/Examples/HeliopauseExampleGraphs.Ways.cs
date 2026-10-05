using GeometryNodes;

namespace Heliopause.GeometryNodes
{
	public static partial class HeliopauseExampleGraphs
	{
		/// Fair Weather's ways: a walkway and a path on the ground, decks that follow the plot's rolling terrain and
		/// union where they cross; above them a skywalk 8 m up turning a corner on a round landing, with a branch
		/// ending on its side where the railings open, on piers kept off the ground ways below.
		public static void Ways(GraphBuilder b)
		{
			GraphBuilder.NodeRef walk = b.Node("Curve/Curve From Points").Set("Points", "-22,0,-6; 0,0,-3; 22,0,-8").Label("Walkway");
			GraphBuilder.NodeRef path = b.Node("Curve/Curve From Points").Set("Points", "-5,0,-22; -5,0,4; -16,0,20").Label("Path");
			GraphBuilder.NodeRef groundWays = b.Node("Geometry/Join Geometry").From(walk, "Curve", "Geometry 1").From(path, "Curve", "Geometry 2");
			GraphBuilder.NodeRef decks = b.Node("Town/Way").Set("Width", 3f).From(groundWays, "Geometry", "Curve").Label("Ground ways");

			GraphBuilder.NodeRef main = b.Node("Curve/Curve From Points").Set("Points", "-20,0,14; 12,0,14; 12,0,-20").Label("Skywalk");
			GraphBuilder.NodeRef branch = b.Node("Curve/Curve From Points").Set("Points", "23,0,-2; 12,0,-2").Label("Branch");
			GraphBuilder.NodeRef raisedWays = b.Node("Geometry/Join Geometry").From(main, "Curve", "Geometry 1").From(branch, "Curve", "Geometry 2");
			GraphBuilder.NodeRef skywalk = b.Node("Town/Way").Setting("Mode", "Raised").Set("Width", 4f).Set("Height", 8f).Set("Clearance", 2.2f)
				.From(raisedWays, "Geometry", "Curve").From(groundWays, "Geometry", "Keep Clear").Label("Skywalks");

			b.Output(b.Node("Geometry/Join Geometry").From(decks, "Mesh", "Geometry 1").From(skywalk, "Mesh", "Geometry 2"));
		}
	}
}
