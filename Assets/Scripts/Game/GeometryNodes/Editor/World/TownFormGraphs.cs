using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using GeometryNodes;
using GeometryNodes.Editor;

namespace Heliopause.GeometryNodes.Editor
{
	/// The graphs of the town buildings: the kit's parts (TownKit), one small graph each under Assets/GeometryNodes/World/Town Kit, and the
	/// forms not yet composed from them (TownForms), a province form on a stone plinth with one box collider. A sheet of composed
	/// buildings is shot in edit mode, each part a copy of its one mesh, as the game draws them
	public static class TownFormGraphs
	{
		private static readonly string[] Inputs = { "Width", "Depth", "Storeys", "Seed" };

		/// How far a plinth reaches down (m): past the fall across the largest block on the trial towns' slopes
		private const float Drop = 3;

		[MenuItem("Tools/Geometry Nodes/Create Town Forms")]
		private static void Menu() => Debug.Log($"Made {CreateAll().Count} town graphs in {TownForms.Root}");

		/// Makes (or remakes, keeping their asset ids) every part and form. By name
		public static Dictionary<string, GeometryGraph> CreateAll()
		{
			Dictionary<string, GeometryGraph> all = new Dictionary<string, GeometryGraph>();
			CityGraphs.EnsureFolder("Assets/GeometryNodes/" + TownKit.Folder);
			CityGraphs.EnsureFolder("Assets/GeometryNodes/" + TownKit.Folder + "/Levels");
			foreach (TownKit.Part part in TownKit.Parts)
			{
				GeometryGraph made = all[part.Name] = GeometryNodesExamples.CreateGraphAt(part.Path, b => b.Output(b.Node("World/Town Part").Set("Part", part.Name).Label(part.Name), "Mesh"));
				GeometryNodesExamples.CreateGraphAt(part.LevelsPath, b => LodGraphs.BuildBuildingWithLevels(b, made));
			}

			foreach (TownForm form in TownForms.All.Where(f => !f.Composed))
			{
				GeometryGraph source = AssetDatabase.LoadAssetAtPath<GeometryGraph>(global::GeometryNodes.GraphFolders.Resolve(form.Source));
				CityGraphs.EnsureFolder(Path.GetDirectoryName(form.Path)?.Replace('\\', '/'));
				all[form.Name] = GeometryNodesExamples.CreateGraphAt(form.Path, b => Form(b, form, source));
			}

			AssetDatabase.SaveAssets();
			return all;
		}

		private static void Form(GraphBuilder b, TownForm form, GeometryGraph source)
		{
			(float width, float depth, int storeys) = form.Sizes[form.Sizes.Length / 2];
			b.Parameter("Width", ValueKind.Float, width, 3, 60, true, "The block across, along x (m)");
			b.Parameter("Depth", ValueKind.Float, depth, 3, 40, true, "The block from back to front, along z; the front is +z (m)");
			b.Parameter("Storeys", ValueKind.Int, storeys, 1, 6, true, "Storeys");
			b.Parameter("Seed", ValueKind.Int, 1, 0, 99, true, "Grain within one building, never what it is");
			GraphBuilder.NodeRef building = b.Node("Group/Node Group").Set("Graph", source).Label(form.Name);
			foreach (string input in Inputs)
			{
				building.FromInput(input, input);
			}

			GraphBuilder.NodeRef plinth = b.Node("World/Town Plinth").FromInput("Width", "Width").FromInput("Depth", "Depth").Set("Drop", Drop).Label("Plinth");
			GraphBuilder.NodeRef all = b.Node("Geometry/Join Geometry").From(building, "Geometry", "Geometry 1").From(plinth, "Mesh", "Geometry 2").Label("On its plinth");
			b.Output(form.AddCollider ? b.Node("Geometry/Box Collider").From(all, "Geometry", "Geometry").Set("Name", form.Name).Label("Collider") : all);
		}

		/// Tiles of the buildings the house style was drawn from, at their own defaults
		public static string ShootSources(string dir, params string[] paths)
		{
			Directory.CreateDirectory(dir);
			List<string> said = new List<string>();
			foreach (string path in paths)
			{
				GeometryGraph graph = AssetDatabase.LoadAssetAtPath<GeometryGraph>(global::GeometryNodes.GraphFolders.Resolve(path));
				said.Add(graph ? FarmFormGraphs.Tile(dir, graph, "Existing-" + Path.GetFileNameWithoutExtension(path).Replace(' ', '-'), 24, 24, new Dictionary<string, object>()) : "no graph at " + path);
			}

			return string.Join("\n", said);
		}

		/// Tiles into dir of each composed form at each of its sizes and both seeds; returns a line a tile, then the kit's own count
		public static string Shoot(string dir)
		{
			Directory.CreateDirectory(dir);
			Mesh[] meshes = TownKit.Parts.Select(p => AssetDatabase.LoadAssetAtPath<GeometryGraph>(global::GeometryNodes.GraphFolders.Resolve(p.Path)).Build(new Dictionary<string, object>()).Meshes[0].Mesh).ToArray();
			List<string> said = new List<string>();
			foreach (TownForm form in TownForms.All.Where(f => f.Composed))
			{
				foreach ((float width, float depth, int storeys) in form.Sizes)
				{
					for (int seed = 0; seed < 2; seed++)
					{
						List<TownPiece> pieces = new List<TownPiece>();
						TownComposer.Compose(form.Name, width, depth, storeys, seed, pieces);
						string line = FarmFormGraphs.Tile(dir, $"{form.Province}-{form.Name.Replace(' ', '-')}-{width:0}x{depth:0}-s{seed}", width, depth, root => Place(root, pieces, meshes));
						said.Add($"{line}, {pieces.Count} pieces of {pieces.Select(p => p.Part).Distinct().Count()} parts");
					}
				}
			}

			foreach (TownKit.Part part in TownKit.Parts)
			{
				said.Add($"part {(part.Province.Length == 0 ? "shared" : part.Province)} {part.Name}: {meshes[TownKit.Of(part.Name)].triangles.Length / 3} tris");
			}

			return string.Join("\n", said);
		}

		private static void Place(Transform root, List<TownPiece> pieces, Mesh[] meshes)
		{
			foreach (TownPiece piece in pieces)
			{
				GameObject go = new GameObject(TownKit.Parts[piece.Part].Name);
				go.transform.SetParent(root, false);
				go.transform.localPosition = piece.At;
				go.transform.localRotation = Quaternion.Euler(0, piece.Turn, 0);
				go.transform.localScale = piece.Scale;
				go.AddComponent<MeshFilter>().sharedMesh = meshes[piece.Part];
				go.AddComponent<MeshRenderer>().sharedMaterial = GeometryOutput.DefaultMaterial;
			}
		}
	}
}
