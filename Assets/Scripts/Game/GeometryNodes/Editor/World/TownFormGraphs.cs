using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using GeometryNodes;
using GeometryNodes.Editor;

namespace Heliopause.GeometryNodes.Editor
{
	/// The graphs of the town buildings (TownForms lists them): the province form in a group, on its stone plinth, with one box
	/// collider. Saved to Assets/GeometryNodes/World/&lt;Province&gt;/Town. The forms themselves are ProvinceFormsA's and B's
	public static class TownFormGraphs
	{
		/// How far a plinth reaches down (m): past the fall across the largest block on the trial towns' slopes
		private const float Drop = 3;

		[MenuItem("Tools/Geometry Nodes/Create Town Forms")]
		private static void Menu() => Debug.Log($"Made {CreateAll().Count} town forms in {TownForms.Root}");

		/// Makes (or remakes, keeping their asset ids) every form. By name
		public static Dictionary<string, GeometryGraph> CreateAll()
		{
			Dictionary<string, GeometryGraph> all = new Dictionary<string, GeometryGraph>();
			foreach (TownForm form in TownForms.All)
			{
				GeometryGraph source = AssetDatabase.LoadAssetAtPath<GeometryGraph>(form.Source);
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
			foreach (string input in new[] { "Width", "Depth", "Storeys", "Seed" })
			{
				building.FromInput(input, input);
			}

			GraphBuilder.NodeRef plinth = b.Node("World/Town Plinth").FromInput("Width", "Width").FromInput("Depth", "Depth").Set("Drop", Drop).Label("Plinth");
			GraphBuilder.NodeRef all = b.Node("Geometry/Join Geometry").From(building, "Geometry", "Geometry 1").From(plinth, "Mesh", "Geometry 2").Label("On its plinth");
			b.Output(form.AddCollider ? b.Node("Geometry/Box Collider").From(all, "Geometry", "Geometry").Set("Name", form.Name).Label("Collider") : all);
		}

		/// Tiles into dir, each listed form at each of its sizes; returns lines naming each tile and its triangles
		public static string Shoot(string dir, params string[] provinces)
		{
			Directory.CreateDirectory(dir);
			List<string> said = new List<string>();
			foreach (TownForm form in TownForms.All)
			{
				if (System.Array.IndexOf(provinces, form.Province) < 0)
				{
					continue;
				}

				GeometryGraph graph = AssetDatabase.LoadAssetAtPath<GeometryGraph>(form.Path);
				foreach ((float width, float depth, int storeys) in form.Sizes)
				{
					Dictionary<string, object> inputs = new Dictionary<string, object> { ["Width"] = width, ["Depth"] = depth, ["Storeys"] = storeys, ["Seed"] = 1 };
					said.Add(FarmFormGraphs.Tile(dir, graph, $"{form.Province}-{form.Name.Replace(' ', '-')}-{width:0}x{depth:0}", width, depth, inputs));
				}
			}

			return string.Join("\n", said);
		}
	}
}
