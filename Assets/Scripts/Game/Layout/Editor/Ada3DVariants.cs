using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using UnityEditor;
using UnityEngine;

namespace Layout
{
	/// How many variants of each model the world places (Majeric, 2026-11-17: "Bake each variant", of the models the game
	/// gives values to as it builds a place): read from the baked cell plans without building anything, as MeetingsReport
	/// reads them. Every feature of every cell is given the key the tiles file its kind under (LayoutEdges.FeatureKey: the
	/// graph, and the size, seed, warmth and wetness that make it a different mesh), and the distinct keys of each graph
	/// are counted. A tree's and a signpost's variant comes from its place's name, one of three, so those count as three.
	/// The plan is completed as the game completes it when a cell loads (its farms, hero, town, ancient site and wild planting).
	/// What a cell's features don't hold is not counted: the borders, ways and rails swept along curves, the town and
	/// village kits' parts (fixed meshes), the tiles. Runs as a job, some cells a frame; writes Temp/ada3d-variants.txt
	/// and Temp/ada3d-variants-progress.txt ("done" when finished). Plan: docs/geometry-nodes/ada3d-building-kits-plan.md
	public static class Ada3DVariants
	{
		public const string Output = "Temp/ada3d-variants.txt";

		/// The variants and the values each is built with, for the bake (Ada3DBake) to make each one: by graph (its path
		/// under Assets/GeometryNodes without ".asset"), a list of { key, file, inputs }. An input is a number, true or
		/// false, a colour as [r, g, b, a], or "geometry" for a curve or a plot the game hands in, which a bake cannot take
		public const string ListPath = "Assets/Ada3D/Models/variants.json";
		private static Dictionary<string, Dictionary<string, object>> inputsOf;
		private const string Progress = "Temp/ada3d-variants-progress.txt";
		private const int CellsAFrame = 40;

		private static CellPack.Reader reader;
		private static int next;
		private static string world;
		private static Dictionary<string, HashSet<string>> keys;
		private static Dictionary<string, int> placed;
		private static int composed;

		[MenuItem("Tools/Ada3D/Count the world's variants")]
		private static void Menu() => Debug.Log(Start(Worlds));

		/// The worlds with a baked plan: one list of variants serves both, as one builder builds both
		public static readonly string[] Worlds = { "Humble Abode", "Fair Weather" };

		private static Queue<string> worldsLeft;
		private static StringBuilder worldLines;

		/// Counts the worlds named, one after another, into one list
		public static string Start(params string[] bodies)
		{
			Stop();
			worldsLeft = new Queue<string>(bodies);
			worldLines = new StringBuilder();
			keys = new Dictionary<string, HashSet<string>>();
			placed = new Dictionary<string, int>();
			composed = 0;
			inputsOf = new Dictionary<string, Dictionary<string, object>>();
			// What the code places by name, whatever the plans hold: every tile's world graph and the river crossings' bank
			// face (shaped to each crossing, so with no variants to bake), and the rivers' rocks and plants by seed
			foreach (Heliopause.GeometryNodes.TileDefinition tile in Heliopause.GeometryNodes.TileKit.All)
			{
				Add($"World/Tiles/{tile.Name}{Heliopause.GeometryNodes.TileKit.WorldSuffix}", null, null);
			}

			Add("World/Rail/Rail Bank Face", null, null);
			foreach ((string graph, string key, Dictionary<string, object> inputs) in LayoutRivers.BakeVariants())
			{
				Add(graph, key, inputs);
			}

			string began = Open();
			EditorApplication.update += Step;
			return began;
		}

		/// The next world's plan opened for reading; null when none is left
		private static string Open()
		{
			reader?.Dispose();
			reader = null;
			if (worldsLeft.Count == 0)
			{
				return null;
			}

			world = worldsLeft.Dequeue();
			reader = new CellPack.Reader(CellPackBaker.PathFor(world), LayoutSurfaces.For(world));
			next = 0;
			File.WriteAllText(Progress, $"{world} 0/{reader.Count}");
			return $"counting {reader.Count} cells of {world}";
		}

		/// A graph as placed, and with a key, one variant of it with its values
		private static void Add(string graph, string key, Dictionary<string, object> inputs)
		{
			if (!keys.TryGetValue(graph, out HashSet<string> seen))
			{
				keys[graph] = seen = new HashSet<string>();
				placed[graph] = 0;
			}

			if (key != null && seen.Add(key))
			{
				inputsOf[key] = inputs;
			}
		}

		private static void WriteList()
		{
			JsonObject graphs = new JsonObject();
			foreach (KeyValuePair<string, HashSet<string>> graph in keys.OrderBy(k => k.Key, System.StringComparer.Ordinal))
			{
				string path = Ada3DBaked.PathFor(graph.Key);
				if (path == null)
				{
					// (a graph kept outside Assets/GeometryNodes, the ruins': listed under its own path)
					path = graph.Key;
				}

				const string root = "Assets/Ada3D/Baked/";
				string name = path.StartsWith(root) ? path.Substring(root.Length, path.Length - root.Length - ".asset".Length) : path;
				// (one graph may be named two ways, by an old folder and by its whole path: its variants are one list)
				JsonArray variants = graphs[name] as JsonArray ?? new JsonArray();
				foreach (string key in graph.Value.OrderBy(k => k, System.StringComparer.Ordinal))
				{
					JsonObject values = new JsonObject();
					foreach (KeyValuePair<string, object> input in inputsOf[key].OrderBy(i => i.Key, System.StringComparer.Ordinal))
					{
						values[input.Key] = input.Value switch
						{
							int i => i,
							// (always with a decimal point, so the bake reads 5 m as a float and a seed of 5 as a whole number)
							float f => JsonNode.Parse(f.ToString("0.0######", System.Globalization.CultureInfo.InvariantCulture)),
							bool b => b,
							Color c => new JsonArray(c.r, c.g, c.b, c.a),
							_ => "geometry"
						};
					}

					variants.Add(new JsonObject { ["key"] = key, ["file"] = Ada3DBaked.VariantFile(graph.Key, key), ["inputs"] = values });
				}

				graphs[name] = variants;
			}

			JsonObject list = new JsonObject { ["world"] = world, ["graphs"] = graphs };
			Directory.CreateDirectory(Path.GetDirectoryName(ListPath)!);
			File.WriteAllText(ListPath, list.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) + "\n");
		}

		/// The height table the cell loading sorts by (HeightTable): how far every baked model stands above its root, from
		/// the bakes' own bounds. Written after a bake (Ada3DBake calls it), and from the menu; reads the meshes, bakes nothing
		[MenuItem("Tools/Ada3D/Write the models' heights")]
		public static void WriteHeights()
		{
			const string baked = "Assets/Ada3D/Baked";
			Dictionary<string, float> tops = new Dictionary<string, float>();
			if (AssetDatabase.IsValidFolder(baked))
			{
				foreach (string guid in AssetDatabase.FindAssets("t:Mesh", new[] { baked }))
				{
					string path = AssetDatabase.GUIDToAssetPath(guid);
					Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
					if (mesh != null && mesh.vertexCount > 0)
					{
						tops[HeightTable.NameOf(path)] = mesh.bounds.max.y;
					}
				}
			}

			File.WriteAllText(HeightTable.Path, HeightTable.Text(tops));
			AssetDatabase.ImportAsset(HeightTable.Path);
			Debug.Log($"Ada3D: {tops.Count} models' heights written to {HeightTable.Path}");
		}

		private static void Stop()
		{
			EditorApplication.update -= Step;
			reader?.Dispose();
			reader = null;
		}

		private static void Step()
		{
			if (reader == null || EditorApplication.isPlayingOrWillChangePlaymode)
			{
				Stop();
				File.WriteAllText(Progress, "stopped");
				return;
			}

			for (int n = 0; n < CellsAFrame && next < reader.Count; n++, next++)
			{
				// The cell's plan as the game completes it when the cell loads (LayoutEdges.Prepare): its farms, hero, town,
				// ancient site and wild planting are planned then, not kept in the baked plan
				CellPlan plan = reader.Read(next);
				EnergyGardens.Gather(plan);
				FarmPlanner.Gather(plan, reader);
				Heroes.Gather(plan);
				TownPlanner.Gather(plan);
				AncientSites.Gather(plan);
				WildPlanting.Gather(plan, reader);
				foreach (CellFeature feature in plan.features)
				{
					// (a village's, town's or city's building is composed of the kits' parts, which are fixed meshes)
					if (feature.kind == CellFeatureKind.VillageBuilding)
					{
						composed++;
						continue;
					}

					string key = LayoutEdges.FeatureKey(feature, "", out string graph, out int variant);
					bool three = feature.kind == CellFeatureKind.Tree || feature.kind == CellFeatureKind.Signpost;
					if (!keys.TryGetValue(graph, out HashSet<string> seen))
					{
						keys[graph] = seen = new HashSet<string>();
						placed[graph] = 0;
					}

					for (int v = three ? 0 : variant; v <= (three ? 2 : variant); v++)
					{
						string one = three ? graph + v : key;
						if (seen.Add(one))
						{
							inputsOf[one] = LayoutEdges.FeatureInputs(feature, v);
						}
					}

					placed[graph]++;
				}

				// The join tiles the cell stands, each in the look the ways it meets give it, and the hill portals by their
				// width and stone: what LayoutEdges builds besides the features
				foreach (CellTile tile in plan.tiles)
				{
					if (!tile.own || tile.kind >= Heliopause.GeometryNodes.TileKit.All.Length)
					{
						continue;
					}

					string name = Heliopause.GeometryNodes.TileKit.All[tile.kind].Name + Heliopause.GeometryNodes.TileKit.WorldSuffix;
					Add($"World/Tiles/{name}", LayoutEdges.TileLookKey(plan, tile, name, out Dictionary<string, object> look), look);
					placed[$"World/Tiles/{name}"]++;
				}

				foreach (CellPortal portal in plan.portals)
				{
					if (!portal.own)
					{
						continue;
					}

					(string portalName, Dictionary<string, object> portalInputs) = LayoutEdges.PortalInputs(plan, portal);
					Add("World/Rail/Rail Hill Portal", $"World/Rail/{portalName}", portalInputs);
					placed["World/Rail/Rail Hill Portal"]++;
				}
			}

			File.WriteAllText(Progress, $"{world} {next}/{reader.Count}");
			if (next < reader.Count)
			{
				return;
			}

			// (the running totals after each world, so each world's share can be read off)
			worldLines.AppendLine($"after {world}: {reader.Count} cells, {placed.Values.Sum()} features placed from {keys.Count} graphs, {keys.Values.Sum(k => k.Count)} variants; "
				+ $"{composed} buildings composed of kit parts");
			if (Open() != null)
			{
				return;
			}

			world = string.Join(" and ", Worlds);
			StringBuilder report = new StringBuilder(worldLines.ToString());
			int variants = keys.Values.Sum(k => k.Count), places = placed.Values.Sum();
			report.AppendLine($"in all: {places} features placed from {keys.Count} graphs, {variants} variants to bake; and {composed} buildings composed of kit parts");
			foreach (KeyValuePair<string, HashSet<string>> graph in keys.OrderByDescending(k => k.Value.Count))
			{
				report.AppendLine($"{graph.Value.Count,6} variants  {placed[graph.Key],7} placed  {graph.Key}");
			}

			File.WriteAllText(Output, report.ToString());
			WriteList();
			Stop();
			File.WriteAllText(Progress, "done");
		}
	}
}
