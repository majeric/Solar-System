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
		[MenuItem("Tools/Geometry Nodes/Create Village Kit")]
		private static void Menu() => Debug.Log($"Made {CreateAll()} village kit parts");

		private static GeometryGraph Part(string name) => AssetDatabase.LoadAssetAtPath<GeometryGraph>(global::GeometryNodes.GraphFolders.Resolve($"{VillageGraphs.Folder}/{name}.asset"));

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
				GeometryNodesExamples.CreateGraphAt(VillageKit.LevelsPath(i), b => LodGraphs.BuildBuildingWithLevels(b, made, fit: StackedFit(name)));
			}

			AssetDatabase.SaveAssets();
			return VillageKit.Names.Count;
		}

		/// Remakes the levels graphs of the stacked and stretched parts only (the tower and terrace parts), leaving every other asset as it
		/// is; returns how many
		public static int CreateStackedLevels()
		{
			int made = 0;
			for (int i = 0; i < VillageKit.Names.Count; i++)
			{
				string name = VillageKit.Names[i];
				Bounds? fit = StackedFit(name);
				GeometryGraph graph = AssetDatabase.LoadAssetAtPath<GeometryGraph>(global::GeometryNodes.GraphFolders.Resolve(VillageKit.Path(i)));
				if (!fit.HasValue || !graph)
				{
					continue;
				}
				GeometryNodesExamples.CreateGraphAt(VillageKit.LevelsPath(i), b => LodGraphs.BuildBuildingWithLevels(b, graph, fit: fit));
				made++;
			}

			AssetDatabase.SaveAssets();
			return made;
		}

		/// A tower or terrace part's bounds, as its node builds it, for its levels' fitted grids (the composers stack these parts storey on
		/// storey and stretch them across a plot); null for any other part
		public static Bounds? StackedFit(string name)
		{
			string earth = VillageKit.Earths.FirstOrDefault(e => name.EndsWith(" " + e));
			string part = earth == null ? name : name.Substring(0, name.Length - earth.Length - 1);
			Color colour = earth == null ? VillageKit.Canvas(part) : VillageKit.EarthColour(earth);
			MeshData mesh = VillageKit.TowerPart.TryGetValue(part, out TowerParts.Part tower) ? TowerParts.Build(tower, colour)
				: VillageKit.TerracePart.TryGetValue(part, out TerraceParts.Part terrace) ? TerraceParts.Build(terrace, colour) : null;
			if (mesh == null || mesh.PointCount == 0)
			{
				return null;
			}
			Bounds bounds = new Bounds(mesh.Positions[0], Vector3.zero);
			foreach (Vector3 point in mesh.Positions)
			{
				bounds.Encapsulate(point);
			}
			return bounds;
		}

		/// Makes the parts that have no graph yet, leaving the rest as they are; returns their names
		public static string CreateMissing()
		{
			CityGraphs.EnsureFolder("Assets/GeometryNodes/" + VillageKit.Folder);
			CityGraphs.EnsureFolder("Assets/GeometryNodes/" + VillageKit.Folder + "/Levels");
			List<string> made = new List<string>();
			for (int i = 0; i < VillageKit.Names.Count; i++)
			{
				if (AssetDatabase.LoadAssetAtPath<GeometryGraph>(global::GeometryNodes.GraphFolders.Resolve(VillageKit.Path(i))))
				{
					continue;
				}
				string name = VillageKit.Names[i];
				GeometryGraph graph = GeometryNodesExamples.CreateGraphAt(VillageKit.Path(i), b => Build(b, name));
				GeometryNodesExamples.CreateGraphAt(VillageKit.LevelsPath(i), b => LodGraphs.BuildBuildingWithLevels(b, graph, fit: StackedFit(name)));
				made.Add(name);
			}

			AssetDatabase.SaveAssets();
			return string.Join(", ", made);
		}

		private static void Build(GraphBuilder b, string name)
		{
			string earth = VillageKit.Earths.FirstOrDefault(e => name.EndsWith(" " + e));
			string part = earth == null ? name : name.Substring(0, name.Length - earth.Length - 1);
			Color colour = earth == null ? VillageGraphs.Cob : VillageKit.EarthColour(earth);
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
				"Garden Wall" => Group("Garden Wall").Set("Length", VillageKit.WallLength).Set("Height", 0.6f).Set("Bow", VillageKit.GardenWallBow).Set("Thickness", VillageKit.GardenWallThickness).Set("Color", colour),
				_ when VillageKit.TowerPart.TryGetValue(part, out TowerParts.Part tower) => b.Node("Building/Tower Part").Setting("Part", tower.ToString()).Set("Color", colour)
					.Label(name),
				_ when VillageKit.TerracePart.TryGetValue(part, out TerraceParts.Part terrace) => b.Node("Building/Terrace Part").Setting("Part", terrace.ToString())
					.Set("Color", earth == null ? VillageKit.Canvas(part) : colour).Label(name),
				"Small Tree" => b.Node("Geometry/Transform").From(b.Node("Group/Node Group").Set("Graph", AssetDatabase.LoadAssetAtPath<GeometryGraph>(global::GeometryNodes.GraphFolders.Resolve("Assets/GeometryNodes/Trees/Cypress.asset")))
					.Label("Cypress"), "Geometry", "Geometry").Set("Scale", Vector3.one * 3.2f).Label("Small tree"),
				"Pergola" => Group("Pergola").Set("Width", 2.8f).Set("Depth", 2.0f).Set("Height", 2.8f),
				"Shade Sail" => Group("Shade Sail").Set("Width", 2.4f).Set("Depth", 2.6f).Set("Height", 2.8f),
				"Raised Bed" => Group("Raised Bed").Set("Radius", 0.7f),
				"Water Barrel" => Group("Water Barrel"),
				"Solar Panel" => Group("Solar Panel"),
				"Lavender" => Group("Lavender").From(b.Node("Curve/Curve to Points").Setting("Mode", "Count").Set("Count", 1)
					.From(b.Node("Curve/Curve Line").Set("Start", Vector3.zero).Set("End", new Vector3(0.001f, 0, 0)), "Curve", "Curve"), "Points", "Points").Set("Seed", 1),
				"Foundation" => Foundation(b),
				_ => StonePlinth(b),
			};
			b.Output(made, part is "Stone Plinth" or "Foundation" || VillageKit.TowerPart.ContainsKey(part) || VillageKit.TerracePart.ContainsKey(part) ? "Mesh" : "Geometry");
		}

		/// A building's foundation: field stone under a bay's plan, square, from its floor down through the ground
		private static GraphBuilder.NodeRef Foundation(GraphBuilder b)
		{
			GraphBuilder.NodeRef outline = b.Node("Building/Footprint").Setting("Shape", "Rounded Rect").Set("Corner Radius", 0.01f).Set("Resolution", 1)
				.Set("Width", 2 * TerraceParts.HalfWidth).Set("Depth", 2 * TerraceParts.HalfDepth);
			return b.Node("Building/Prism").From(outline, "Curve", "Outline").Set("Bottom", -VillageKit.FoundationDepth).Set("Height", VillageKit.FoundationDepth - 0.01f)
				.Set("Wall Color", VillageGraphs.FieldStone).Set("Top Color", VillageGraphs.FieldStone).Set("Bottom Color", VillageGraphs.FieldStone).Label("Foundation");
		}

		/// The house's foot: field stone round the footprint, from its foundation's depth below the ground to its top
		private static GraphBuilder.NodeRef StonePlinth(GraphBuilder b)
		{
			GraphBuilder.NodeRef outline = b.Node("Building/Footprint").Setting("Shape", "Superellipse").Set("Exponent", 2.6f).Set("Resolution", 28)
				.Set("Width", VillageKit.ShellWidth + 0.5f).Set("Depth", VillageKit.ShellDepth + 0.5f);
			return b.Node("Building/Prism").From(outline, "Curve", "Outline").Set("Bottom", -VillageKit.FoundationDepth).Set("Height", VillageKit.FoundationDepth).Set("Wall Color", VillageGraphs.FieldStone)
				.Set("Top Color", VillageGraphs.FieldStone).Set("Bottom Color", VillageGraphs.FieldStone).Label("Stone plinth");
		}

		/// Tiles into dir: each province's houses on a few plots and seeds; returns a line a tile, then each part's triangles
		public static string Shoot(string dir)
		{
			Directory.CreateDirectory(dir);
			GeometryOutput.MeshPart[][] meshes = Enumerable.Range(0, VillageKit.Names.Count).Select(i =>
			{
				GeometryOutput output = AssetDatabase.LoadAssetAtPath<GeometryGraph>(global::GeometryNodes.GraphFolders.Resolve(VillageKit.Path(i))).Build(new Dictionary<string, object>());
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
