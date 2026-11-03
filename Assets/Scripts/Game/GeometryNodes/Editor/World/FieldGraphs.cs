using System.Collections.Generic;
using GeometryNodes;
using UnityEditor;
using UnityEngine;
using static Heliopause.GeometryNodes.Editor.CityGraphs;

namespace Heliopause.GeometryNodes.Editor
{
	/// What stands in a farmed cell's parcels (Majeric, 2026-11-02: grain, roots and grass ley as new small graphs): a length of row
	/// 12 m along z, half sunk so that a tilt of the ground doesn't lift it off, which FarmPlanner stretches to end at its parcel's
	/// edge, and a 12 m patch of grass; and the plain block a farm building stands as where its place has no form. Saved to
	/// Assets/GeometryNodes/World/Crops
	public static class FieldGraphs
	{
		private const int Dappled = 1;
		private const float Length = 12;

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
				["Grain Row"] = Make(CropGraphs.Folder, "Grain Row", GrainRow, save),
				["Root Row"] = Make(CropGraphs.Folder, "Root Row", RootRow, save),
				["Grass Ley"] = Make(CropGraphs.Folder, "Grass Ley", GrassLey, save),
				["Farm Block"] = Make(CropGraphs.Folder, "Farm Block", FarmBlock, save),
			};
			if (save)
			{
				AssetDatabase.SaveAssets();
			}
			return all;
		}

		/// A row of standing grain: a long flat-topped bed a metre tall, the gaps between rows the ground's furrows
		private static void GrainRow(GraphBuilder b)
		{
			Colour(b, new Color(0.72f, 0.57f, 0.25f), "the ripe grain");
			Seed(b);
			b.Output(Slot(b, Paint(b, Box(b, new Vector3(1.9f, 2f, Length)).Label("A length of row"), "Colour"), Dappled));
		}

		/// A row of root crops: a low ridge of leaf
		private static void RootRow(GraphBuilder b)
		{
			Colour(b, new Color(0.26f, 0.42f, 0.20f), "the leaves");
			Seed(b);
			b.Output(Slot(b, Paint(b, Box(b, new Vector3(1.5f, 0.9f, Length)).Label("A length of row"), "Colour"), Dappled));
		}

		/// Grass cut for hay: low tufts scattered over the patch, with no rows
		private static void GrassLey(GraphBuilder b)
		{
			Colour(b, new Color(0.42f, 0.60f, 0.26f), "the grass");
			Seed(b);
			GraphBuilder.NodeRef square = b.Node("Mesh/Grid").Set("Size X", Length).Set("Size Y", Length).Set("Vertices X", 2).Set("Vertices Y", 2).Label("The patch");
			GraphBuilder.NodeRef spots = b.Node("Point/Distribute Points on Faces").Setting("Mode", "Poisson Disk").From(square, "Mesh", "Mesh").Set("Distance Min", 3.5f).Set("Density Max", 0.1f).FromInput("Seed", "Seed");
			GraphBuilder.NodeRef tuft = Box(b, new Vector3(1.6f, 0.7f, 1.6f)).Label("A tuft");
			GraphBuilder.NodeRef tufts = b.Node("Point/Realize Instances").From(b.Node("Point/Instance on Points").From(spots, "Points", "Points").From(tuft, "Mesh", "Instance"), "Instances", "Geometry");
			b.Output(Slot(b, Paint(b, tufts, "Colour").Label("Grass tufts"), Dappled));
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
