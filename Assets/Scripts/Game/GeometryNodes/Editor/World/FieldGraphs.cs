using System.Collections.Generic;
using GeometryNodes;
using UnityEditor;
using UnityEngine;
using static Heliopause.GeometryNodes.Editor.CityGraphs;

namespace Heliopause.GeometryNodes.Editor
{
	/// What stands in a farmed cell's parcels (Majeric, 2026-11-02: grain, roots and grass ley as new small graphs), each a patch 24 m
	/// square with its rows 2.4 m apart along z, as FarmPlanner lays them on the ground's own rows, and the plain block a farm
	/// building stands as until its place has a form. Saved to Assets/GeometryNodes/World/Crops
	public static class FieldGraphs
	{
		private const int Dappled = 1;
		private const float Patch = 24, Row = 2.4f;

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
				["Grain Patch"] = Make(CropGraphs.Folder, "Grain Patch", GrainPatch, save),
				["Root Rows"] = Make(CropGraphs.Folder, "Root Rows", RootRows, save),
				["Grass Ley"] = Make(CropGraphs.Folder, "Grass Ley", GrassLey, save),
				["Farm Block"] = Make(CropGraphs.Folder, "Farm Block", FarmBlock, save),
			};
			if (save)
			{
				AssetDatabase.SaveAssets();
			}
			return all;
		}

		/// Rows of standing grain: long flat-topped beds, a metre clear of the ground, the gaps between them the ground's furrows
		private static void GrainPatch(GraphBuilder b)
		{
			Colour(b, new Color(0.80f, 0.66f, 0.28f), "the ripe grain");
			Seed(b);
			b.Output(Slot(b, Paint(b, Rows(b, 1.9f, 2f), "Colour").Label("Grain rows"), Dappled));
		}

		/// Rows of root crops: low ridges of leaf
		private static void RootRows(GraphBuilder b)
		{
			Colour(b, new Color(0.26f, 0.42f, 0.20f), "the leaves");
			Seed(b);
			b.Output(Slot(b, Paint(b, Rows(b, 1.5f, 0.9f), "Colour").Label("Root rows"), Dappled));
		}

		/// Grass cut for hay: low tufts scattered over the patch, with no rows
		private static void GrassLey(GraphBuilder b)
		{
			Colour(b, new Color(0.42f, 0.60f, 0.26f), "the grass");
			Seed(b);
			GraphBuilder.NodeRef square = b.Node("Mesh/Grid").Set("Size X", Patch).Set("Size Y", Patch).Set("Vertices X", 2).Set("Vertices Y", 2).Label("The patch");
			GraphBuilder.NodeRef spots = b.Node("Point/Distribute Points on Faces").Setting("Mode", "Poisson Disk").From(square, "Mesh", "Mesh").Set("Distance Min", 3.5f).Set("Density Max", 0.1f).FromInput("Seed", "Seed");
			GraphBuilder.NodeRef tuft = Box(b, new Vector3(1.6f, 0.7f, 1.6f)).Label("A tuft");
			GraphBuilder.NodeRef tufts = b.Node("Point/Realize Instances").From(b.Node("Point/Instance on Points").From(spots, "Points", "Points").From(tuft, "Mesh", "Instance"), "Instances", "Geometry");
			b.Output(Slot(b, Paint(b, tufts, "Colour").Label("Grass tufts"), Dappled));
		}

		/// The patch's rows as blocks half sunk, so that a tilt of the ground doesn't lift them off it. Ten rows, each two blocks long
		private static GraphBuilder.NodeRef Rows(GraphBuilder b, float width, float height)
		{
			GraphBuilder.NodeRef spots = b.Node("Mesh/Grid").Set("Size X", Patch - Row).Set("Size Y", Patch / 2).Set("Vertices X", Mathf.RoundToInt(Patch / Row)).Set("Vertices Y", 2).Label("Where the rows lie");
			GraphBuilder.NodeRef block = Box(b, new Vector3(width, height, Patch / 2)).Label("A length of row");
			return b.Node("Point/Realize Instances").From(b.Node("Point/Instance on Points").From(spots, "Mesh", "Points").From(block, "Mesh", "Instance"), "Instances", "Geometry");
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
