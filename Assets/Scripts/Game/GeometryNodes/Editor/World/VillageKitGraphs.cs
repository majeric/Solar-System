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
			{ "Light", VillageGraphs.CobLight }, { "Lime", new Color(0.93f, 0.91f, 0.86f) }, { "Terracotta", new Color(0.78f, 0.47f, 0.33f) },
			{ "Umber", new Color(0.60f, 0.47f, 0.34f) }, { "Rose", new Color(0.86f, 0.62f, 0.54f) }, { "Peat", new Color(0.47f, 0.40f, 0.32f) },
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
			CityGraphs.EnsureFolder("Assets/GeometryNodes/" + VillageKit.Folder + "/Levels");
			for (int i = 0; i < VillageKit.Names.Count; i++)
			{
				string name = VillageKit.Names[i];
				GeometryGraph made = GeometryNodesExamples.CreateGraphAt(VillageKit.Path(i), b => Build(b, name));
				GeometryNodesExamples.CreateGraphAt(VillageKit.LevelsPath(i), b => LodGraphs.BuildBuildingWithLevels(b, made));
			}

			AssetDatabase.SaveAssets();
			return VillageKit.Names.Count;
		}

		/// Makes the parts that have no graph yet, leaving the rest as they are; returns their names
		public static string CreateMissing()
		{
			CityGraphs.EnsureFolder("Assets/GeometryNodes/" + VillageKit.Folder);
			CityGraphs.EnsureFolder("Assets/GeometryNodes/" + VillageKit.Folder + "/Levels");
			List<string> made = new List<string>();
			for (int i = 0; i < VillageKit.Names.Count; i++)
			{
				if (AssetDatabase.LoadAssetAtPath<GeometryGraph>(VillageKit.Path(i)))
				{
					continue;
				}
				string name = VillageKit.Names[i];
				GeometryGraph graph = GeometryNodesExamples.CreateGraphAt(VillageKit.Path(i), b => Build(b, name));
				GeometryNodesExamples.CreateGraphAt(VillageKit.LevelsPath(i), b => LodGraphs.BuildBuildingWithLevels(b, graph));
				made.Add(name);
			}

			AssetDatabase.SaveAssets();
			return string.Join(", ", made);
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
				"Tower" => Group("Wind Tower").Set("Radius", VillageKit.TowerRadius).Set("Height", VillageKit.TowerHeight).Set("Color", colour).Set("Segments", 14).Set("Rows", 3).Set("Holes", 5),
				"Garden Wall" => Group("Garden Wall").Set("Length", VillageKit.WallLength).Set("Height", 0.6f).Set("Bow", 0.5f).Set("Color", colour),
				"Shell Cut" => CutShell(b, Footprint(), colour),
				"Floor" => Floor(b, Footprint(), colour),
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

		/// The cob shell cut level at VillageKit.CutShare of its height, for a tier another stands on: its wall's profile (VillageGraphs'
		/// WallProfile, batter 1.3) up to the cut, closed by a chord back to its foot, so it is still a solid ring, its top edge where
		/// the floor slab above it lies
		private static GraphBuilder.NodeRef CutShell(GraphBuilder b, GraphBuilder.NodeRef footprint, Color colour)
		{
			const float batter = 1.3f;
			// (the profile's point at the cut, between its second and third)
			float share = VillageKit.CutShare, inset = Mathf.Lerp(0.04f, 0.30f, (share - 0.17f) / (0.62f - 0.17f));
			GraphBuilder.NodeRef profile = b.Node("Geometry/Transform")
				.From(VillageGraphs.Text(b, $"0,0,0; 0.04,0.17,0; {inset:0.####},{share:0.####},0; 0,0,0"), "Curve", "Geometry")
				.Set("Scale", new Vector3(batter, VillageKit.ShellHeight, 1)).Label("Wall profile, cut");
			GraphBuilder.NodeRef walls = b.Node("Building/Inset Sweep").From(footprint, "Curve", "Footprint").From(profile, "Geometry", "Profile");
			return b.Node("Mesh/Set Material").From(VillageGraphs.Paint(b, walls, "Mesh", colour), "Geometry", "Geometry").Set("Material Index", VillageGraphs.StuccoSlot)
				.Label("Cut shell");
		}

		/// A floor slab the shell's footprint, VillageKit.FloorDepth deep, its top at y = 0: laid under a tier standing on another, its
		/// edge the upper tier's foot, so the joint is closed and the overhang has an underside
		private static GraphBuilder.NodeRef Floor(GraphBuilder b, GraphBuilder.NodeRef footprint, Color colour)
		{
			GraphBuilder.NodeRef fill = b.Node("Curve/Fill Curve").From(footprint, "Curve", "Curve");
			GraphBuilder.NodeRef slab = b.Node("Geometry/Transform").From(VillageGraphs.Slab(b, fill, "Mesh", VillageKit.FloorDepth, colour), "Geometry", "Geometry")
				.Set("Translation", new Vector3(0, -VillageKit.FloorDepth, 0));
			return b.Node("Mesh/Set Material").From(slab, "Geometry", "Geometry").Set("Material Index", VillageGraphs.StuccoSlot).Label("Floor slab");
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
			GeometryOutput.MeshPart[][] meshes = Enumerable.Range(0, VillageKit.Names.Count).Select(i =>
			{
				GeometryOutput output = AssetDatabase.LoadAssetAtPath<GeometryGraph>(VillageKit.Path(i)).Build(new Dictionary<string, object>());
				return output.Meshes.Concat(output.Parts.SelectMany(p => p.Meshes)).ToArray();
			}).ToArray();
			Material[] slots =
			{
				GeometryOutput.DefaultMaterial, AssetDatabase.LoadAssetAtPath<Material>("Assets/GeometryNodes/Landscape/Terrain/Landscape Plants.mat"),
				AssetDatabase.LoadAssetAtPath<Material>("Assets/GeometryNodes/Landscape/Terrain/Landscape Earth.mat"),
			};
			Dictionary<string, (float Warmth, float Wetness)> climates = new Dictionary<string, (float, float)>
			{
				{ "Dryfield", (0.8f, 0.2f) }, { "Saltmere", (0.6f, 0.7f) }, { "Thwaite", (0.9f, 0.9f) }, { "Carrowmoor", (0.4f, 0.5f) }, { "Appleforth", (0.5f, 0.5f) },
				{ "Wintermarch", (0.15f, 0.4f) },
			};
			List<string> said = new List<string>();
			foreach (string province in new[] { "Dryfield", "Saltmere", "Thwaite", "Carrowmoor", "Appleforth", "Wintermarch" })
			{
				foreach ((float width, float depth, int seed) in new[] { (14f, 12f, 1), (18f, 16f, 2), (16f, 20f, 3) })
				{
					List<TownPiece> pieces = new List<TownPiece>();
					VillageComposer.Compose(province, width, depth, seed, climates[province].Warmth, climates[province].Wetness, pieces);
					string line = FarmFormGraphs.Tile(dir, $"{province}-Earth-House-{width:0}x{depth:0}-s{seed}", width, depth, root => Place(root, pieces, meshes, slots));
					said.Add($"{line}, {pieces.Count} pieces of {pieces.Select(p => p.Part).Distinct().Count()} parts");
				}
			}

			for (int i = 0; i < VillageKit.Names.Count; i++)
			{
				said.Add($"part {VillageKit.Names[i]}: {meshes[i].Sum(m => m.Mesh.triangles.Length / 3)} tris");
			}

			return string.Join("\n", said);
		}

		private static void Place(Transform root, List<TownPiece> pieces, GeometryOutput.MeshPart[][] meshes, Material[] slots)
		{
			foreach (TownPiece piece in pieces)
			{
				foreach (GeometryOutput.MeshPart part in meshes[piece.Part])
				{
					Mesh mesh = part.Mesh;
					GameObject go = new GameObject(VillageKit.Names[piece.Part]);
					go.transform.SetParent(root, false);
					go.transform.localPosition = piece.At;
					go.transform.localRotation = Quaternion.Euler(0, piece.Turn, 0);
					go.transform.localScale = piece.Scale;
					go.AddComponent<MeshFilter>().sharedMesh = mesh;
					go.AddComponent<MeshRenderer>().sharedMaterial = part.Material >= 0 && part.Material < slots.Length && slots[part.Material] ? slots[part.Material] : GeometryOutput.DefaultMaterial;
				}
			}
		}
	}
}
