using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using GeometryNodes;
using GeometryNodes.Editor;

namespace Heliopause.GeometryNodes.Editor
{
	/// The village kit's graphs (VillageKit): each part of the Landscape scene's earth house (VillageGraphs) as a graph at one size and
	/// in one earth, so the parts are drawn in batches; and a sheet of houses composed from them, each part a copy of its one mesh
	public static class VillageKitGraphs
	{
		private static readonly Dictionary<string, Color> EarthColours = new Dictionary<string, Color>
		{
			{ "Cob", VillageGraphs.Cob }, { "Rose", VillageGraphs.CobRose }, { "Light", VillageGraphs.CobLight }, { "Lime", new Color(0.93f, 0.91f, 0.86f) },
		};

		[MenuItem("Tools/Geometry Nodes/Create Village Kit")]
		private static void Menu() => Debug.Log($"Made {CreateAll()} village kit parts");

		private static GeometryGraph Part(string name) => AssetDatabase.LoadAssetAtPath<GeometryGraph>($"{VillageGraphs.Folder}/{name}.asset");

		/// Makes (or remakes) every part's graph; returns how many
		public static int CreateAll()
		{
			if (!Part("Earth House"))
			{
				VillageGraphs.CreateAll();
			}

			CityGraphs.EnsureFolder("Assets/GeometryNodes/" + VillageKit.Folder);
			for (int i = 0; i < VillageKit.Names.Count; i++)
			{
				string name = VillageKit.Names[i];
				GeometryNodesExamples.CreateGraphAt(VillageKit.Path(i), b => Build(b, name));
			}

			AssetDatabase.SaveAssets();
			return VillageKit.Names.Count;
		}

		private static void Build(GraphBuilder b, string name)
		{
			string earth = VillageKit.Earths.FirstOrDefault(e => name.EndsWith(" " + e));
			string part = earth == null ? name : name.Substring(0, name.Length - earth.Length - 1);
			Color colour = earth == null ? VillageGraphs.Cob : EarthColours[earth];
			GraphBuilder.NodeRef Footprint() => b.Node("Building/Footprint").Setting("Shape", "Superellipse").Set("Exponent", 2.6f).Set("Resolution", 28)
				.Set("Width", VillageKit.ShellWidth).Set("Depth", VillageKit.ShellDepth).Label("Footprint");
			GraphBuilder.NodeRef Group(string graph) => b.Node("Group/Node Group").Set("Graph", Part(graph)).Label(name);
			GraphBuilder.NodeRef made = part switch
			{
				"Shell" => Group("Cob Shell").From(Footprint(), "Curve", "Footprint").Set("Height", VillageKit.ShellHeight).Set("Batter", 1.3f).Set("Color", colour),
				"Roof" => Group("Planted Roof").From(Footprint(), "Curve", "Footprint").Set("Height", VillageKit.ShellHeight).Set("Batter", 1.3f).Set("Seed", 1).Set("Color", colour),
				"Glazing" => Group("Glazed Front").Set("Width", VillageKit.GlassWidth).Set("Height", VillageKit.GlassHeight).Set("Run", VillageKit.GlassHeight * 0.62f).Set("Bays", 3).Set("Color", colour),
				"Entrance" => Group("Entrance").Set("Color", colour),
				"Tower" => Group("Wind Tower").Set("Radius", VillageKit.TowerRadius).Set("Height", VillageKit.TowerHeight).Set("Color", colour),
				"Garden Wall" => Group("Garden Wall").Set("Length", VillageKit.WallLength).Set("Height", 0.6f).Set("Bow", 0.5f).Set("Color", colour),
				"Pergola" => Group("Pergola").Set("Width", 2.8f).Set("Depth", 2.0f).Set("Height", 2.8f),
				"Shade Sail" => Group("Shade Sail").Set("Width", 2.4f).Set("Depth", 2.6f).Set("Height", 2.8f),
				"Raised Bed" => Group("Raised Bed").Set("Radius", 0.7f),
				"Water Barrel" => Group("Water Barrel"),
				"Solar Panel" => Group("Solar Panel"),
				"Lavender" => Group("Lavender").From(b.Node("Curve/Curve to Points").Setting("Mode", "Count").Set("Count", 1)
					.From(b.Node("Curve/Curve Line").Set("Start", Vector3.zero).Set("End", new Vector3(0.001f, 0, 0)), "Curve", "Curve"), "Points", "Points").Set("Seed", 1),
				_ => StonePlinth(b),
			};
			b.Output(made, part == "Stone Plinth" ? "Mesh" : "Geometry");
		}

		/// The house's foot: field stone round the footprint, from a metre below the ground to its top
		private static GraphBuilder.NodeRef StonePlinth(GraphBuilder b)
		{
			GraphBuilder.NodeRef outline = b.Node("Building/Footprint").Setting("Shape", "Superellipse").Set("Exponent", 2.6f).Set("Resolution", 28)
				.Set("Width", VillageKit.ShellWidth + 0.5f).Set("Depth", VillageKit.ShellDepth + 0.5f);
			return b.Node("Building/Prism").From(outline, "Curve", "Outline").Set("Bottom", -1f).Set("Height", 1f).Set("Wall Color", VillageGraphs.FieldStone)
				.Set("Top Color", VillageGraphs.FieldStone).Set("Bottom Color", VillageGraphs.FieldStone).Label("Stone plinth");
		}

		/// Tiles into dir: each province's houses on a few plots and seeds; returns a line a tile, then each part's triangles
		public static string Shoot(string dir)
		{
			Directory.CreateDirectory(dir);
			Mesh[][] meshes = Enumerable.Range(0, VillageKit.Names.Count).Select(i =>
			{
				GeometryOutput output = AssetDatabase.LoadAssetAtPath<GeometryGraph>(VillageKit.Path(i)).Build(new Dictionary<string, object>());
				return output.Meshes.Select(m => m.Mesh).Concat(output.Parts.SelectMany(p => p.Meshes).Select(m => m.Mesh)).ToArray();
			}).ToArray();
			List<string> said = new List<string>();
			foreach (string province in new[] { "Dryfield", "Saltmere", "Thwaite", "Carrowmoor", "Appleforth", "Wintermarch" })
			{
				foreach ((float width, float depth, int seed) in new[] { (14f, 12f, 1), (18f, 16f, 2), (16f, 20f, 3) })
				{
					List<TownPiece> pieces = new List<TownPiece>();
					VillageComposer.Compose(province, width, depth, seed, pieces);
					string line = FarmFormGraphs.Tile(dir, $"{province}-Earth-House-{width:0}x{depth:0}-s{seed}", width, depth, root => Place(root, pieces, meshes));
					said.Add($"{line}, {pieces.Count} pieces of {pieces.Select(p => p.Part).Distinct().Count()} parts");
				}
			}

			for (int i = 0; i < VillageKit.Names.Count; i++)
			{
				said.Add($"part {VillageKit.Names[i]}: {meshes[i].Sum(m => m.triangles.Length / 3)} tris");
			}

			return string.Join("\n", said);
		}

		private static void Place(Transform root, List<TownPiece> pieces, Mesh[][] meshes)
		{
			foreach (TownPiece piece in pieces)
			{
				foreach (Mesh mesh in meshes[piece.Part])
				{
					GameObject go = new GameObject(VillageKit.Names[piece.Part]);
					go.transform.SetParent(root, false);
					go.transform.localPosition = piece.At;
					go.transform.localRotation = Quaternion.Euler(0, piece.Turn, 0);
					go.transform.localScale = piece.Scale;
					go.AddComponent<MeshFilter>().sharedMesh = mesh;
					go.AddComponent<MeshRenderer>().sharedMaterial = GeometryOutput.DefaultMaterial;
				}
			}
		}
	}
}
