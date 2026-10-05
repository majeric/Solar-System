using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes
{
	public static partial class HeliopauseExampleGraphs
	{
		/// A lane with houses on plots set back either side (Humble Abode's FillAlong), on a plot whose south side
		/// rises steeply: plots there are refused, the rest each get a house on its foundation with a roof garden
		public static void PlotsAlongAWay(GraphBuilder b)
		{
			GraphBuilder.NodeRef lane = b.Node("Curve/Curve From Points").Set("Points", "-24,0,2; -8,0,-1; 8,0,2; 24,0,0").Label("Lane");
			GraphBuilder.NodeRef deck = b.Node("Town/Way").Set("Width", 4.5f).From(lane, "Curve", "Curve");
			GraphBuilder.NodeRef plots = b.Node("Town/Plots Along Way").Set("Width", 4.5f).Set("Setback", 3f).Set("Length", 10f).Set("Depth", 8f).Set("Seed", 2)
				.From(lane, "Curve", "Curve").Label("Plots off steep ground");
			GraphBuilder.NodeRef houses = b.Node("Group/For Each Region").Set("Graph", PlotHouse()).From(plots, "Plots", "Regions").Label("A house on each plot");
			b.Output(b.Node("Geometry/Join Geometry").From(deck, "Mesh", "Geometry 1").From(houses, "Geometry", "Geometry 2"));
		}

		/// For Each Region's body for PlotsAlongAWay: a two-floor house filling the plot, on its foundation, with a
		/// roof garden. In memory only (DontSave): saving it inside the example is the menu's job.
		private static GeometryGraph PlotHouse()
		{
			GraphBuilder b = GraphBuilder.New("Plot House");
			b.Graph.hideFlags = HideFlags.DontSave;
			b.Parameter("Region", ValueKind.Geometry, null);
			GraphBuilder.NodeRef foundation = b.Node("Building/Foundation").FromInput("Region", "Footprint");
			GraphBuilder.NodeRef floors = b.Node("Building/Floors").Set("Floors", 2).FromInput("Region", "Footprint").From(foundation, "Base Height", "Base Height");
			GraphBuilder.NodeRef garden = b.Node("Building/Roof Garden").From(floors, "Roof", "Roof");
			b.Output(b.Node("Geometry/Join Geometry").From(foundation, "Mesh", "Geometry 1").From(floors, "Mesh", "Geometry 2").From(garden, "Mesh", "Geometry 3"));
			return b.Graph;
		}
	}
}
