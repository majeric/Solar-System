using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using GeometryNodes;
using GeometryNodes.Editor;

namespace Heliopause.GeometryNodes.Editor
{
	/// The building forms of three provinces, each a graph that fills a block: inputs Width (along the street), Depth
	/// (front to back, front +z), Storeys and Seed (and a Step for the hill-town house), centred on the origin and
	/// standing on y = 0, so the block builder can carve one to fit. Each province carries a real-world lineage through
	/// the solarpunk brief (planting everywhere, light walls, blue glass, solar on the roofs, cyan only for railings):
	///
	///   Saltmere    Canal Row (Dutch canal houses with step, bell, neck and spout gables), Stilt House (a Venetian
	///               lagoon boathouse on piers);
	///   Carrowmoor  Turf House (a stone ground floor, jettied timber storeys and a steep turf roof), Hill House (a tall
	///               house stepping back up the slope in planted terraces);
	///   Appleforth  Engawa House (a low Japanese timber house ringed by a veranda under deep eaves), Cottage Pair
	///               (garden-city semi-detached cottages tied by one front gable).
	///
	/// Every graph is three named groups (Walls, Roof, Details) joined, with one box collider round the whole. The
	/// geometry itself is drawn by the nodes under Nodes/World/FormsB, whose shape the groups only select. Saved to
	/// Assets/GeometryNodes/World/&lt;Province&gt;.
	public static class ProvinceFormsB
	{
		public const string Root = "Assets/GeometryNodes/World";

		/// One form: where it lives, the node that draws it, its defaults, and the three block sizes it is shown at
		public sealed class FormDef
		{
			public string Province, Name, Node;
			public float Width, Depth;
			public int Storeys;
			public bool HasStep;
			public (float Width, float Depth, int Storeys)[] Blocks;

			public string Folder => $"{Root}/{Province}";
			public string Path => $"{Folder}/{Name}.asset";
		}

		public static readonly FormDef[] Forms =
		{
			new() { Province = "Saltmere", Name = "Canal Row", Node = "World/Canal Row", Width = 22, Depth = 14, Storeys = 4,
				Blocks = new[] { (10f, 13f, 3), (18f, 14f, 4), (28f, 16f, 5) } },
			new() { Province = "Saltmere", Name = "Stilt House", Node = "World/Stilt House", Width = 18, Depth = 14, Storeys = 2,
				Blocks = new[] { (12f, 11f, 1), (18f, 14f, 2), (26f, 18f, 3) } },
			new() { Province = "Carrowmoor", Name = "Turf House", Node = "World/Turf House", Width = 14, Depth = 11, Storeys = 2,
				Blocks = new[] { (9f, 8f, 2), (14f, 11f, 2), (20f, 14f, 3) } },
			new() { Province = "Carrowmoor", Name = "Hill House", Node = "World/Hill House", Width = 5.5f, Depth = 10, Storeys = 4, HasStep = true,
				Blocks = new[] { (4.5f, 8f, 3), (5.5f, 10f, 4), (8f, 14f, 5) } },
			new() { Province = "Appleforth", Name = "Engawa House", Node = "World/Engawa House", Width = 16, Depth = 13, Storeys = 1,
				Blocks = new[] { (11f, 10f, 1), (16f, 13f, 1), (24f, 18f, 2) } },
			new() { Province = "Appleforth", Name = "Cottage Pair", Node = "World/Cottage Pair", Width = 14, Depth = 15, Storeys = 2,
				Blocks = new[] { (10f, 12f, 2), (14f, 15f, 2), (20f, 18f, 3) } },
		};

		/// What each graph input was declared as, so Part can forward the ones a group reads
		private static readonly Dictionary<string, (ValueKind Kind, object Value, string Tip)> Declared = new();

		[MenuItem("Tools/Geometry Nodes/Create Province Forms B")]
		private static void Menu() => Debug.Log($"Made {CreateAll().Count} province forms in {Root}");

		/// Makes (or remakes, keeping their asset ids) every form; save false builds them in memory only, which is what
		/// the tests do. Returns them by name.
		public static Dictionary<string, GeometryGraph> CreateAll(bool save = true)
		{
			Dictionary<string, GeometryGraph> all = new Dictionary<string, GeometryGraph>();
			foreach (FormDef def in Forms)
			{
				all[def.Name] = Make(def, save);
			}

			if (save)
			{
				AssetDatabase.SaveAssets();
			}

			return all;
		}

		public static GeometryGraph Load(FormDef def) => AssetDatabase.LoadAssetAtPath<GeometryGraph>(global::GeometryNodes.GraphFolders.Resolve(def.Path));

		/// The inputs that build def's form at a block, as the graph names them
		public static Dictionary<string, object> Parameters(FormDef def, float width, float depth, int storeys, int seed, float step = 1.6f)
		{
			Dictionary<string, object> p = new Dictionary<string, object>
			{
				["Width"] = width, ["Depth"] = depth, ["Storeys"] = storeys, ["Seed"] = seed,
			};
			if (def.HasStep)
			{
				p["Step"] = step;
			}

			return p;
		}

		private static GeometryGraph Make(FormDef def, bool save)
		{
			Declared.Clear();
			if (save)
			{
				CityGraphs.EnsureFolder(def.Folder);
				return GeometryNodesExamples.CreateGraphAt(def.Path, b => Form(b, def));
			}

			GraphBuilder builder = GraphBuilder.New(def.Name);
			builder.Graph.hideFlags = HideFlags.DontSave;
			Form(builder, def);
			return builder.Graph;
		}

		/// The graph: the brief as inputs, the three groups, one collider
		private static void Form(GraphBuilder b, FormDef def)
		{
			Input(b, "Width", ValueKind.Float, def.Width, "The block along the street (m)", 3, 60);
			Input(b, "Depth", ValueKind.Float, def.Depth, "The block from back to front (m); the front is +z", 3, 40);
			Input(b, "Storeys", ValueKind.Int, def.Storeys, "Storeys (the tallest, for a row)", 1, 6);
			if (def.HasStep)
			{
				Input(b, "Step", ValueKind.Float, 1.6f, "How far each storey draws back up the slope (m)", 0.3f, 3);
			}

			Input(b, "Seed", ValueKind.Int, 1, "Grain within one building, never what it is", 0, 99);
			GraphBuilder.NodeRef walls = Part(b, def, "Walls");
			GraphBuilder.NodeRef roof = Part(b, def, "Roof");
			GraphBuilder.NodeRef details = Part(b, def, "Details");
			GraphBuilder.NodeRef all = b.Node("Geometry/Join Geometry").From(walls, "Geometry", "Geometry 1").From(roof, "Geometry", "Geometry 2")
				.From(details, "Geometry", "Geometry 3").From(Plinth(b), "Mesh", "Geometry 4").Label("The whole building");
			GraphBuilder.NodeRef solid = b.Node("Geometry/Box Collider").From(all, "Geometry", "Geometry").Set("Name", def.Name).Label("Collider");
			b.Output(solid);
		}

		private static void Input(GraphBuilder b, string name, ValueKind kind, object value, string tip, float min, float max)
		{
			Declared[name] = (kind, value, tip);
			b.Parameter(name, kind, value, min, max, true, tip);
		}

		/// The form's stone plinth, under its whole block from just below its floor down through the ground, so that looked at alone it meets
		/// falling ground (Majeric's review, "The model doesn't sit on the terrain"). It was the town graphs' (TownFormGraphs), which now
		/// take it from here; Drop as theirs, 3 m or more for a large block (TownPlinthNode.DropFor)
		internal static GraphBuilder.NodeRef Plinth(GraphBuilder b) =>
			b.Node("World/Town Plinth").FromInput("Width", "Width").FromInput("Depth", "Depth").Set("Drop", 3f).Label("Plinth");

		/// A named group holding the form's node set to draw one part, the inputs it reads forwarded from the graph's
		private static GraphBuilder.NodeRef Part(GraphBuilder b, FormDef def, string part)
		{
			GraphBuilder inner = GraphBuilder.New(part);
			inner.Graph.hideFlags = HideFlags.DontSave;
			GraphBuilder.NodeRef draw = inner.Node(def.Node).Setting("Part", part).Label(part);
			List<string> used = new List<string>();
			foreach (string name in Declared.Keys)
			{
				(ValueKind Kind, object Value, string Tip) d = Declared[name];
				inner.Parameter(name, d.Kind, d.Value, tooltip: d.Tip);
				draw.FromInput(name, name);
				used.Add(name);
			}

			inner.Output(draw, "Mesh");
			GraphBuilder.NodeRef group = b.Node("Group/Node Group").Set("Graph", inner.Graph).Label(part);
			foreach (string name in used)
			{
				group.FromInput(name, name);
			}

			return group;
		}

		/// Every triangle of a mesh
		public static int Triangles(MeshData m)
		{
			int n = 0;
			for (int f = 0; f < m.FaceCount; f++)
			{
				n += Mathf.Max(0, m.FaceSize[f] - 2);
			}

			return n;
		}
	}
}
