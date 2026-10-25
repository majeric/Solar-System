using GeometryNodes;
using GeometryNodes.Editor;
using UnityEditor;
using UnityEngine;

namespace Heliopause.GeometryNodes.Editor
{
	/// The industry structures for the cells around settlements, as small graphs over their nodes: each has a Seed and
	/// its size inputs, and outputs flat-shaded vertex-coloured geometry with box colliders (and the lighthouse's real
	/// lamp). Saved to Assets/GeometryNodes/World/Industry.
	public static class IndustryGraphs
	{
		public const string Folder = "Assets/GeometryNodes/World/Industry";

		/// Name, node, and the inputs: (name, default, min, max); a Seed is added to every graph
		public static readonly (string Name, string Node, (string Input, float Default, float Min, float Max)[] Inputs, int[] IntDefaults)[] Pieces =
		{
			("Sheepfold", "World/Sheepfold", new[] { ("Radius", 9f, 5f, 20f) }, null),
			("Salt Pans", "World/Salt Pans", new[] { ("Width", 36f, 18f, 80f), ("Depth", 28f, 16f, 60f) }, null),
			("Quarry", "World/Quarry", new[] { ("Width", 26f, 14f, 70f), ("Depth", 26f, 18f, 70f), ("Height", 9f, 4.5f, 24f) }, null),
			("Brickworks", "World/Brickworks", new[] { ("Width", 42f, 30f, 80f), ("Depth", 30f, 24f, 50f) }, null),
			("Small Hydro", "World/Small Hydro", new[] { ("Width", 24f, 20f, 60f), ("Depth", 20f, 18f, 40f) }, null),
			("Lighthouse", "World/Working Lighthouse", new[] { ("Height", 26f, 14f, 50f) }, null),
			("Polar Station", "World/Polar Station", new[] { ("Length", 6f, 4f, 12f), ("Radius", 1.7f, 1.4f, 2.6f) }, new[] { 3, 1 }),
			("Polar Station Module", "World/Polar Station", new[] { ("Length", 6f, 4f, 12f), ("Radius", 1.7f, 1.4f, 2.6f) }, new[] { 1, 0 }),
			("Polar Mast", "World/Polar Mast", new[] { ("Height", 12f, 6f, 30f) }, null),
			("Timber Yard", "World/Timber Yard", new[] { ("Width", 28f, 18f, 60f), ("Depth", 22f, 16f, 50f) }, null),
		};

		[MenuItem("Tools/Geometry Nodes/Create Industry Graphs")]
		public static void CreateAllMenu()
		{
			Debug.Log($"Made {CreateAll(true).Length} industry graphs in {Folder}");
		}

		/// Makes every graph; save false builds them in memory only (tests)
		public static GeometryGraph[] CreateAll(bool save)
		{
			GeometryGraph[] made = new GeometryGraph[Pieces.Length];
			for (int i = 0; i < Pieces.Length; i++)
			{
				made[i] = Make(Pieces[i], save);
			}

			if (save)
			{
				AssetDatabase.SaveAssets();
			}

			return made;
		}

		private static GeometryGraph Make((string Name, string Node, (string Input, float Default, float Min, float Max)[] Inputs, int[] IntDefaults) piece, bool save)
		{
			System.Action<GraphBuilder> build = b =>
			{
				GraphBuilder.NodeRef node = b.Node(piece.Node);
				foreach ((string input, float value, float min, float max) in piece.Inputs)
				{
					b.Parameter(input, ValueKind.Float, value, min, max, hasRange: true);
					node.FromInput(input, input);
				}

				if (piece.IntDefaults != null)
				{
					node.Set("Modules", piece.IntDefaults[0]).Set("Mast", piece.IntDefaults[1]);
					if (piece.Name == "Polar Station")
					{
						b.Parameter("Modules", ValueKind.Int, piece.IntDefaults[0], 1, 6, hasRange: true);
						node.FromInput("Modules", "Modules");
						b.Parameter("Mast", ValueKind.Int, piece.IntDefaults[1], 0, 1, hasRange: true);
						node.FromInput("Mast", "Mast");
					}
				}

				b.Parameter("Seed", ValueKind.Int, 0);
				node.FromInput("Seed", "Seed");
				b.Output(node, "Mesh");
			};

			if (!save)
			{
				GeometryGraph graph = ScriptableObject.CreateInstance<GeometryGraph>();
				graph.name = piece.Name;
				graph.hideFlags = HideFlags.DontSave;
				build(new GraphBuilder(graph));
				return graph;
			}

			if (!AssetDatabase.IsValidFolder("Assets/GeometryNodes/World"))
			{
				AssetDatabase.CreateFolder("Assets/GeometryNodes", "World");
			}

			if (!AssetDatabase.IsValidFolder(Folder))
			{
				AssetDatabase.CreateFolder("Assets/GeometryNodes/World", "Industry");
			}

			return GeometryNodesExamples.CreateGraphAt($"{Folder}/{piece.Name}.asset", build);
		}
	}
}
