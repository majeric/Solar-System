using System.Collections.Generic;
using GeometryNodes;
using UnityEditor;
using UnityEngine;

namespace Heliopause.GeometryNodes.Editor
{
	/// The graphs of the small buildings that replaced Farm Block (Majeric's call, "Replace, then retire"): the lighthouse keeper's
	/// hut and the launch gantry's shed (Heroes, HeroForm.Hut) and a farm's fallback building where no form is chosen (FarmPlanner,
	/// species 0), each the Outbuilding node (World/Outbuilding) of its kind. They take Farm Block's inputs (Width, Depth, Height, Seed),
	/// so the plans don't change. Each graph runs the node once per part in a named group: the body (Walls, Roof, Details) under one box
	/// collider, and what stands at its foot apart from it, marked so the placing fits it to the ground (Ada3DGroundMarks): Ground
	/// Rooted (a bed, a water butt), Paving Draped (slabs before a wide door). Saved to Assets/GeometryNodes/World/Crops
	public static class OutbuildingGraphs
	{
		/// The graphs' names under World/Crops, the kind each builds, and its defaults (Width, Depth, Height as Farm Block took it)
		public static readonly (string Name, string Kind, float Width, float Depth, float Height)[] All =
		{
			("Farm Building", "Farm Building", 12, 9, 12),
			("Keeper Hut", "Keeper's Hut", 7, 5, 3.2f),
			("Gantry Shed", "Shed", 7, 5, 3.2f),
		};

		private static readonly string[] Inputs = { "Width", "Depth", "Height", "Seed" };

		[MenuItem("Tools/Geometry Nodes/Create Outbuilding Graphs")]
		private static void Menu() => Debug.Log($"Made {CreateAll().Count} outbuilding graphs in {CropGraphs.Folder}");

		/// Makes (or remakes, keeping their asset ids) the three graphs; save false builds them in memory only
		public static Dictionary<string, GeometryGraph> CreateAll(bool save = true)
		{
			if (save)
			{
				CityGraphs.EnsureFolder(CropGraphs.Folder);
			}
			Dictionary<string, GeometryGraph> all = new Dictionary<string, GeometryGraph>();
			foreach ((string name, string kind, float width, float depth, float height) in All)
			{
				all[name] = CityGraphs.Make(CropGraphs.Folder, name, b => Build(b, name, kind, width, depth, height), save);
			}
			if (save)
			{
				AssetDatabase.SaveAssets();
			}
			return all;
		}

		private static void Build(GraphBuilder b, string name, string kind, float width, float depth, float height)
		{
			b.Parameter("Width", ValueKind.Float, width, 4, 40, true, "The block across, along x (m)");
			b.Parameter("Depth", ValueKind.Float, depth, 4, 30, true, "The block from back to front, along z; the front is +z (m)");
			b.Parameter("Height", ValueKind.Float, height, 1, 40, true, "As Farm Block took it, twice the height above the ground; a farm building given 10 m or more is a two-storey house");
			b.Parameter("Seed", ValueKind.Int, 1, 0, 99, true, "Grain within one building");
			GraphBuilder.NodeRef walls = Part(b, kind, "Walls", "Walls");
			GraphBuilder.NodeRef roof = Part(b, kind, "Roof", "Roof");
			GraphBuilder.NodeRef details = Part(b, kind, "Details", "Details");
			GraphBuilder.NodeRef body = b.Node("Geometry/Join Geometry").From(walls, "Geometry", "Geometry 1").From(roof, "Geometry", "Geometry 2")
				.From(details, "Geometry", "Geometry 3").Label("The building");
			GraphBuilder.NodeRef solid = b.Node("Geometry/Box Collider").From(body, "Geometry", "Geometry").Set("Name", name).Label("Collider");
			// (each its own run of the node, so a mark reaches nothing of the body's)
			GraphBuilder.NodeRef ground = Part(b, kind, "Ground", "Rooted: Bed and water butt");
			GraphBuilder.NodeRef paving = Part(b, kind, "Paving", "Draped: Slabs before the door");
			b.Output(b.Node("Geometry/Join Geometry").From(solid, "Geometry", "Geometry 1").From(ground, "Geometry", "Geometry 2").From(paving, "Geometry", "Geometry 3")
				.Label("With its foot"));
		}

		/// A named group holding the node set to draw one part, the graph's inputs forwarded to it
		private static GraphBuilder.NodeRef Part(GraphBuilder b, string kind, string part, string label)
		{
			GraphBuilder inner = GraphBuilder.New(part);
			inner.Graph.hideFlags = HideFlags.DontSave;
			GraphBuilder.NodeRef draw = inner.Node("World/Outbuilding").Setting("Kind", kind).Setting("Part", part).Label(part);
			foreach (string input in Inputs)
			{
				inner.Parameter(input, input == "Seed" ? ValueKind.Int : ValueKind.Float, input == "Seed" ? 1 : 0f);
				draw.FromInput(input, input);
			}

			inner.Output(draw, "Mesh");
			GraphBuilder.NodeRef group = b.Node("Group/Node Group").Set("Graph", inner.Graph).Label(label);
			foreach (string input in Inputs)
			{
				group.FromInput(input, input);
			}

			return group;
		}
	}
}
