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
		private static readonly string[] Inputs = { "Width", "Depth", "Storeys", "Seed" };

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
				GeometryGraph source = form.Node != null ? null : AssetDatabase.LoadAssetAtPath<GeometryGraph>(form.Source);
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
			GraphBuilder.NodeRef building = form.Node != null ? Drawn(b, form) : Group(b, source, form.Name);
			GraphBuilder.NodeRef plinth = b.Node("World/Town Plinth").FromInput("Width", "Width").FromInput("Depth", "Depth").Set("Drop", Drop).Label("Plinth");
			GraphBuilder.NodeRef all = b.Node("Geometry/Join Geometry").From(building, "Geometry", "Geometry 1").From(plinth, "Mesh", "Geometry 2").Label("On its plinth");
			b.Output(form.AddCollider ? b.Node("Geometry/Box Collider").From(all, "Geometry", "Geometry").Set("Name", form.Name).Label("Collider") : all);
		}

		private static GraphBuilder.NodeRef Group(GraphBuilder b, GeometryGraph graph, string label)
		{
			GraphBuilder.NodeRef group = b.Node("Group/Node Group").Set("Graph", graph).Label(label);
			foreach (string input in Inputs)
			{
				group.FromInput(input, input);
			}

			return group;
		}

		/// A form drawn by its own node: Walls, Roof and Details, each a named group, joined
		private static GraphBuilder.NodeRef Drawn(GraphBuilder b, TownForm form)
		{
			GraphBuilder.NodeRef all = b.Node("Geometry/Join Geometry").Label(form.Name);
			int slot = 1;
			foreach (string part in new[] { "Walls", "Roof", "Details" })
			{
				GraphBuilder inner = GraphBuilder.New(part);
				inner.Graph.hideFlags = HideFlags.DontSave;
				GraphBuilder.NodeRef draw = inner.Node(form.Node).Setting("Part", part).Label(part);
				foreach (string input in Inputs)
				{
					bool metres = input == "Width" || input == "Depth";
					inner.Parameter(input, metres ? ValueKind.Float : ValueKind.Int, metres ? 12f : 1);
					draw.FromInput(input, input);
				}

				inner.Output(draw, "Mesh");
				all.From(Group(b, inner.Graph, part), "Geometry", $"Geometry {slot++}");
			}

			return all;
		}

		/// Tiles of the buildings the house style was drawn from, at their own defaults
		public static string ShootSources(string dir, params string[] paths)
		{
			Directory.CreateDirectory(dir);
			List<string> said = new List<string>();
			foreach (string path in paths)
			{
				GeometryGraph graph = AssetDatabase.LoadAssetAtPath<GeometryGraph>(path);
				said.Add(graph ? FarmFormGraphs.Tile(dir, graph, "Existing-" + Path.GetFileNameWithoutExtension(path).Replace(' ', '-'), 24, 24, new Dictionary<string, object>()) : "no graph at " + path);
			}

			return string.Join("\n", said);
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
