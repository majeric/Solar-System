using System.Collections.Generic;
using GeometryNodes;
using UnityEditor;
using UnityEngine;
using static Heliopause.GeometryNodes.Editor.CityGraphs;

namespace Heliopause.GeometryNodes.Editor
{
	/// The greenhouse that stands in a field, the Landscape Farmland's own with one box to walk into, and the plain block a farm
	/// building stands as where its place has no form. The fields' crops are the Landscape scene's own graphs (FarmPlanner). Saved
	/// to Assets/GeometryNodes/World/Crops
	public static class FieldGraphs
	{
		/// The greenhouse the Landscape Farmland builds on its fields (HomesGraphs: a ribbed glass vault on a low white wall), used as
		/// it is, and the plot it's given there (m)
		private const string FarmlandGreenhouse = HomesGraphs.Folder + "/Greenhouse.asset";
		private const float PlotLength = 24, PlotWidth = 12;

		[MenuItem("Tools/Geometry Nodes/Create Field Graphs")]
		private static void Menu() => Debug.Log($"Made {CreateAll().Count} field graphs in {CropGraphs.Folder}");

		/// Makes (or remakes, keeping their asset ids) the field graphs; save false builds them in memory only
		public static Dictionary<string, GeometryGraph> CreateAll(bool save = true)
		{
			if (save)
			{
				EnsureFolder(CropGraphs.Folder);
			}
			Dictionary<string, GeometryGraph> all = new Dictionary<string, GeometryGraph>
			{
				["Field Greenhouse"] = Make(CropGraphs.Folder, "Field Greenhouse", FieldGreenhouse, save),
				["Farm Block"] = Make(CropGraphs.Folder, "Farm Block", FarmBlock, save),
			};
			if (save)
			{
				AssetDatabase.SaveAssets();
			}
			return all;
		}

		/// The Landscape Farmland's greenhouse on its plot, with one box collider round it, as the farm forms have, so a walker can't
		/// pass through it. Full size, its vault along x
		private static void FieldGreenhouse(GraphBuilder b)
		{
			Seed(b);
			GeometryGraph house = AssetDatabase.LoadAssetAtPath<GeometryGraph>(global::GeometryNodes.GraphFolders.Resolve(FarmlandGreenhouse));
			GraphBuilder.NodeRef plot = b.Node("Building/Footprint").Setting("Shape", "Rounded Rect").Set("Width", PlotLength).Set("Depth", PlotWidth).Set("Corner Radius", 0.01f).Set("Resolution", 1).Label("Its plot");
			// (marked Rooted, Majeric's review: "the bushes around the greenhouse float in mid-air". A mark reads the node at the top of this graph,
			// and the greenhouse's bed is inside its group, so the group is marked: each piece of it moves as one to the ground under its own
			// middle, every shrub to its own ground, and the house, whose middle is where the model stands, not at all)
			GraphBuilder.NodeRef built = b.Node("Group/Node Group").Set("Graph", house).From(plot, "Curve", "Region").FromInput("Seed", "Seed").Label("Rooted: Greenhouse and its bed");
			// (its foundation: stone under its vault, sunk through the ground, so that on a slope it meets the ground)
			GraphBuilder.NodeRef vault = b.Node("Building/Footprint").Setting("Shape", "Rounded Rect").Set("Width", 20f).Set("Depth", 8f).Set("Corner Radius", 0.01f).Set("Resolution", 1)
				.Label("Under its vault");
			GraphBuilder.NodeRef foundation = b.Node("Building/Prism").From(vault, "Curve", "Outline").Set("Bottom", -VillageKit.FoundationDepth).Set("Height", VillageKit.FoundationDepth - 0.02f)
				.Set("Wall Color", HomesGraphs.Stone).Set("Top Color", HomesGraphs.Stone).Set("Bottom Color", HomesGraphs.Stone).Label("Foundation");
			GraphBuilder.NodeRef whole = b.Node("Geometry/Join Geometry").From(built, "Geometry", "Geometry 1").From(foundation, "Mesh", "Geometry 2").Label("Greenhouse on its foundation");
			b.Output(b.Node("Geometry/Box Collider").From(whole, "Geometry", "Geometry").Set("Name", "Greenhouse").Label("Collider"));
		}

		/// A plain white block of a building's size, standing where a form will
		private static void FarmBlock(GraphBuilder b)
		{
			Param(b, "Width", ValueKind.Float, 12f, "Across, along x (m)", 2, 40, true);
			Param(b, "Height", ValueKind.Float, 12f, "Twice the height above the ground, as the block is half sunk (m)", 2, 40, true);
			Param(b, "Depth", ValueKind.Float, 9f, "From back to front, along z (m)", 2, 40, true);
			Colour(b, new Color(0.92f, 0.92f, 0.88f), "the walls");
			Seed(b);
			GraphBuilder.NodeRef size = b.Node("Utility/Combine XYZ").FromInput("Width", "X").FromInput("Height", "Y").FromInput("Depth", "Z");
			GraphBuilder.NodeRef block = b.Node("Mesh/Cube").From(size, "Vector", "Size").Label("The block");
			b.Output(Paint(b, block, "Colour"));
		}
	}
}
