using System.Collections.Generic;
using GeometryNodes;
using UnityEditor;
using UnityEngine;
using static Heliopause.GeometryNodes.Editor.CityGraphs;

namespace Heliopause.GeometryNodes.Editor
{
	/// The greenhouse that stands in a field, the Landscape scene's own kit with one box to walk into, and the plain block a farm
	/// building stands as where its place has no form. The fields' crops are the Landscape scene's own graphs (FarmPlanner). Saved
	/// to Assets/GeometryNodes/World/Crops
	public static class FieldGraphs
	{
		/// The Landscape scene's greenhouse kit (LandscapeGraphs), used as it is
		private const string LandscapeGreenhouse = "Assets/GeometryNodes/Landscape/Graphs/Greenhouse.asset";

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

		/// The Landscape scene's greenhouse in its glass colour, with one box collider round it, as the farm forms have, so a walker
		/// can't pass through it. Unit size, as the kit is: FarmPlanner scales it
		private static void FieldGreenhouse(GraphBuilder b)
		{
			Colour(b, new Color(0.45f, 0.66f, 0.92f), "the glass");
			GeometryGraph kit = AssetDatabase.LoadAssetAtPath<GeometryGraph>(LandscapeGreenhouse);
			GraphBuilder.NodeRef house = b.Node("Group/Node Group").Set("Graph", kit).FromInput("Colour", "Colour").Label("Greenhouse");
			b.Output(b.Node("Geometry/Box Collider").From(house, "Geometry", "Geometry").Set("Name", "Greenhouse").Label("Collider"));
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
