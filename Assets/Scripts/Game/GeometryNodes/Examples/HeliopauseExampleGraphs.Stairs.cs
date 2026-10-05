using GeometryNodes;

namespace Heliopause.GeometryNodes
{
	public static partial class HeliopauseExampleGraphs
	{
		/// A skywalk 6 m up ending in stairs down to the ground: two 3 m flights of 0.18 m risers with a landing
		/// between, 2.5 m wide between concrete stringers
		public static void Stairs(GraphBuilder b)
		{
			GraphBuilder.NodeRef skywalkLine = b.Node("Curve/Curve From Points").Set("Points", "-22,0,0; 0,0,0").Label("Skywalk");
			GraphBuilder.NodeRef skywalk = b.Node("Town/Way").Setting("Mode", "Raised").Set("Width", 4f).Set("Height", 6f).From(skywalkLine, "Curve", "Curve");
			GraphBuilder.NodeRef flight = b.Node("Curve/Curve From Points").Set("Points", "0,6,0; 5.5,3,0; 8,3,0; 13.5,0,0").Label("Flight, landing, flight");
			GraphBuilder.NodeRef stairs = b.Node("Town/Stairs").From(flight, "Curve", "Curve");
			b.Output(b.Node("Geometry/Join Geometry").From(skywalk, "Mesh", "Geometry 1").From(stairs, "Mesh", "Geometry 2"));
		}
	}
}
