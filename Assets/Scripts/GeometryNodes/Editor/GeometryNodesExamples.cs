using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GeometryNodes.Editor
{
	/// Makes the example graph assets and a scene showing them (Assets/GeometryNodes/Examples). Re-running
	/// overwrites the graphs with the code's version, so hand edits to them are lost: copy one to keep it.
	public static class GeometryNodesExamples
	{
		public const string Folder = "Assets/GeometryNodes/Examples";
		public const string ScenePath = Folder + "/GeometryNodesExamples.unity";

		/// The package's own examples
		private static readonly (string name, Action<GraphBuilder> build)[] Package =
		{
			("Ruined Wall", ExampleGraphs.RuinedWall),
			("Fence", ExampleGraphs.Fence),
			("Rocks", ExampleGraphs.Rocks),
			("Tower", ExampleGraphs.Tower),
			("Garden City", ExampleGraphs.GardenCity),
			("Regions", ExampleGraphs.RegionsDemo),
			("Scatter on Hills", ExampleGraphs.ScatterOnHills),
			("Winding Path", ExampleGraphs.WindingPath),
			("Terraced Lamps", ExampleGraphs.TerracedLamps),
			("Ruin and Walkways", ExampleGraphs.RuinAndWalkways),
			("Levels of Detail", ExampleGraphs.LevelsOfDetail),
			("Tram", ExampleGraphs.Tram),
		};

		/// An example a game adds: its plot's ground (a height in metres at x, z from the plot's centre; null: flat)
		/// and what its renderer needs once made in the scene (materials, instancing, a model beside it; null: nothing)
		private sealed class Added
		{
			public string Name;
			public Action<GraphBuilder> Build;
			public Func<float, float, float> Ground;
			public Action<GeometryGraphRenderer, Transform> Setup;
		}

		private static readonly List<Added> Extra = new();

		/// Adds an example after the package's (a game's editor code calls it when the editor loads; HeliopauseExamples
		/// does); adding a name again replaces it. Its plot is wherever Plots.txt first put it.
		public static void Add(string name, Action<GraphBuilder> build, Func<float, float, float> ground = null,
			Action<GeometryGraphRenderer, Transform> setup = null)
		{
			Extra.RemoveAll(e => e.Name == name);
			Extra.Add(new Added { Name = name, Build = build, Ground = ground, Setup = setup });
		}

		/// Every example: the package's, then those added
		public static (string name, Action<GraphBuilder> build)[] All
		{
			get
			{
				var all = new List<(string name, Action<GraphBuilder> build)>(Package);
				foreach (var e in Extra)
				{
					all.Add((e.Name, e.Build));
				}

				return all.ToArray();
			}
		}

		[MenuItem("Tools/Geometry Nodes/Create Examples")]
		public static void Create()
		{
			Directory.CreateDirectory(Folder);
			foreach (var (name, build) in All)
			{
				CreateGraph(name, build);
			}

			AssetDatabase.SaveAssets();
			AssetDatabase.Refresh();
			CreateScene();
		}

		public static GeometryGraph CreateGraph(string name, Action<GraphBuilder> build) => CreateGraphAt($"{Folder}/{name}.asset", build);

		/// How many graphs CreateGraphAt wrote, and how many it left as they were (their content unchanged)
		public static int GraphsWritten, GraphsUnchanged;

		/// A code-built graph saved (or rebuilt in place, keeping its asset id) at path, its inner graphs inside it.
		/// Built in memory first: when its content is what's saved already, the asset is left untouched (no write, no
		/// import), which is most of a landscape rebuild's graphs (Majeric, 2026-10-02: only rebuild what changed).
		private static void EnsureGraphFolder(string folder)
		{
			if (string.IsNullOrEmpty(folder) || AssetDatabase.IsValidFolder(folder))
			{
				return;
			}

			string parent = Path.GetDirectoryName(folder)?.Replace('\\', '/');
			EnsureGraphFolder(parent);
			AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
		}

		public static GeometryGraph CreateGraphAt(string path, Action<GraphBuilder> build)
		{
			// Where a graph made in this folder is kept now (GraphFolders), its folder made if it's new
			path = GraphFolders.Resolve(path);
			EnsureGraphFolder(Path.GetDirectoryName(path)?.Replace('\\', '/'));
			var graph = AssetDatabase.LoadAssetAtPath<GeometryGraph>(path);
			var fresh = ScriptableObject.CreateInstance<GeometryGraph>();
			fresh.name = Path.GetFileNameWithoutExtension(path);
			build(new GraphBuilder(fresh));
			if (graph != null && GraphContentPrint.Of(fresh, null) == GraphContentPrint.Of(graph, path))
			{
				// Only the shell: an in-memory group inside it may be shared with another graph built in the same run
				UnityEngine.Object.DestroyImmediate(fresh);
				GraphsUnchanged++;
				return graph;
			}

			if (graph == null)
			{
				graph = ScriptableObject.CreateInstance<GeometryGraph>();
				AssetDatabase.CreateAsset(graph, path);
			}

			// Inner graphs (For Each Region, Repeat, Node Group bodies) from the last run are rebuilt too
			foreach (var o in AssetDatabase.LoadAllAssetRepresentationsAtPath(path))
			{
				if (o is GeometryGraph old && old != graph)
				{
					UnityEngine.Object.DestroyImmediate(old, true);
				}
			}

			graph.nodes.Clear();
			graph.links.Clear();
			graph.inputs.Clear();
			graph.outputs.Clear();
			graph.nodes.AddRange(fresh.nodes);
			graph.links.AddRange(fresh.links);
			graph.inputs.AddRange(fresh.inputs);
			graph.outputs.AddRange(fresh.outputs);
			graph.nextId = fresh.nextId;
			graph.notes = fresh.notes;
			graph.Own();
			// The fresh graph's inner graphs now belong to graph (KeepInnerGraphs saves them inside it): only the shell goes
			UnityEngine.Object.DestroyImmediate(fresh);
			Layout(graph);
			KeepInnerGraphs(graph, graph);
			EditorUtility.SetDirty(graph);
			GraphsWritten++;
			return graph;
		}

		/// Code-built examples make their inner graphs in memory; they're saved inside the example's asset
		private static void KeepInnerGraphs(GeometryGraph owner, GeometryGraph graph)
		{
			foreach (var n in graph.nodes)
			{
				foreach (var d in n.defaults)
				{
					if (d.obj is not GeometryGraph inner || inner == owner || AssetDatabase.Contains(inner))
					{
						continue;
					}

					inner.hideFlags = HideFlags.None;
					Layout(inner);
					AssetDatabase.AddObjectToAsset(inner, owner);
					KeepInnerGraphs(owner, inner);
				}
			}
		}

		/// Lays a code-built graph out so it's readable (GeometryGraphLayout)
		public static void Layout(GeometryGraph graph) => GeometryGraphLayout.Layout(graph);

		/// The old layout: a column per depth from the output, rows in node order
		public static void LayoutByDepth(GeometryGraph graph)
		{
			var depth = new Dictionary<int, int>();
			int Depth(int id)
			{
				if (depth.TryGetValue(id, out var d))
				{
					return d;
				}

				depth[id] = 0;
				var best = 0;
				foreach (var l in graph.links)
				{
					if (l.toNode != id)
					{
						continue;
					}

					best = Math.Max(best, Depth(l.fromNode) + 1);
				}

				return depth[id] = best;
			}

			var output = graph.FindNode(GroupOutputNode.Path);
			var maxDepth = 0;
			foreach (var n in graph.nodes)
			{
				maxDepth = Math.Max(maxDepth, Depth(n.id));
			}

			var rows = new int[maxDepth + 2];
			foreach (var n in graph.nodes)
			{
				var d = n.type == GroupInputNode.Path ? 0 : n.type == GroupOutputNode.Path ? maxDepth + 1 : Math.Max(1, depth[n.id]);
				var column = maxDepth + 1 - d;
				n.position = new Vector2(-column * 300, rows[column] * 190);
				rows[column]++;
			}

			if (output != null)
			{
				output.position = new Vector2(0, 0);
			}
		}

		/// Each example stands in the middle of its own plot of Unity Terrain this size, four plots to a row
		public const float PlotSize = 50;

		/// The ground of an example's plot, a height in metres at (x, z) from the plot's centre: flat unless the example
		/// was added with a ground of its own (a slope for foundations to find)
		public static float PlotGround(string name, float x, float z)
		{
			var added = Extra.Find(e => e.Name == name);
			return added?.Ground != null ? added.Ground(x, z) : 0;
		}

		/// Made additively so the scene that's open (the game, with others' unsaved work) is left alone. If the
		/// examples scene itself is open, it is rebuilt in place (saving a new scene over an open one fails).
		/// Layout: Environment (sun, camera), then Plots, one per example: its terrain and the example in the middle.
		public static void CreateScene()
		{
			var open = SceneManager.GetSceneByPath(ScenePath);
			var reuse = open.IsValid() && open.isLoaded;
			var previous = SceneManager.GetActiveScene();
			var scene = reuse ? open : EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
			if (reuse)
			{
				foreach (var root in scene.GetRootGameObjects())
				{
					UnityEngine.Object.DestroyImmediate(root);
				}
			}

			SceneManager.SetActiveScene(scene);

			var slots = PlotSlots();
			var rows = 1;
			foreach (var slot in slots.Values)
			{
				rows = Math.Max(rows, slot / 4 + 1);
			}

			var middle = new Vector3(0, 0, (rows - 1) * PlotSize / 2);
			var environment = new GameObject("Environment").transform;
			var sun = new GameObject("Sun").AddComponent<Light>();
			sun.transform.SetParent(environment);
			sun.type = LightType.Directional;
			sun.transform.rotation = Quaternion.Euler(50, -30, 0);
			sun.shadows = LightShadows.Soft;
			var cam = new GameObject("Main Camera").AddComponent<Camera>();
			cam.transform.SetParent(environment);
			cam.tag = "MainCamera";
			cam.transform.position = middle + new Vector3(0, 110, -150);
			cam.transform.LookAt(middle);
			cam.farClipPlane = 1000;
			cam.clearFlags = CameraClearFlags.SolidColor;
			cam.backgroundColor = new Color(0.55f, 0.7f, 0.85f);

			var layer = GrassLayer();
			var plots = new GameObject("Plots").transform;
			var renderers = new List<GeometryGraphRenderer>();
			var all = All;
			for (var i = 0; i < all.Length; i++)
			{
				var name = all[i].name;
				var plot = new GameObject("Plot - " + name).transform;
				plot.SetParent(plots);
				var at = slots[name];
				int row = at / 4;
				plot.position = new Vector3((at % 4 - 1.5f) * PlotSize, 0, row * PlotSize);
				var terrain = PlotTerrain(name, layer);
				terrain.transform.SetParent(plot, false);

				var graph = AssetDatabase.LoadAssetAtPath<GeometryGraph>(global::GeometryNodes.GraphFolders.Resolve($"{Folder}/{name}.asset"));
				var go = new GameObject(name);
				go.transform.SetParent(plot, false);
				var r = go.AddComponent<GeometryGraphRenderer>();
				r.graph = graph;
				r.SyncParameters();
				renderers.Add(r);
				// The trees drawn by GPU instancing: one tree mesh, a transform per tree
				if (name == "Levels of Detail")
				{
					r.realiseInstances = false;
					r.gpuInstancing = true;
				}

				Extra.Find(e => e.Name == name)?.Setup?.Invoke(r, plot);
			}

			// Every plot's terrain is in place before any graph looks for the ground
			Physics.SyncTransforms();
			foreach (var r in renderers)
			{
				r.Rebuild();
			}

			if (!EditorSceneManager.SaveScene(scene, ScenePath))
			{
				Debug.LogError("Geometry Nodes examples: couldn't save " + ScenePath);
			}

			if (reuse)
			{
				if (previous.IsValid() && previous.isLoaded && previous != scene)
				{
					SceneManager.SetActiveScene(previous);
				}
			}
			else
			{
				if (previous.IsValid())
				{
					SceneManager.SetActiveScene(previous);
				}

				EditorSceneManager.CloseScene(scene, true);
			}
		}

		/// Where each example's plot is: slot n is column n % 4, row n / 4. Kept in Plots.txt ("slot: name") so plots
		/// never move once placed (Majeric: add a new plot, don't move the existing ones); an example new to the list
		/// gets the slot after the last, wherever it sits in All.
		public static Dictionary<string, int> PlotSlots()
		{
			var path = Folder + "/Plots.txt";
			var slots = new Dictionary<string, int>();
			if (File.Exists(path))
			{
				foreach (var line in File.ReadAllLines(path))
				{
					var colon = line.IndexOf(':');
					if (colon > 0 && int.TryParse(line.Substring(0, colon), out var slot))
					{
						slots[line.Substring(colon + 1).Trim()] = slot;
					}
				}
			}

			var next = 0;
			foreach (var slot in slots.Values)
			{
				next = Math.Max(next, slot + 1);
			}

			var changed = !File.Exists(path);
			foreach (var (name, _) in All)
			{
				if (slots.ContainsKey(name))
				{
					continue;
				}

				slots[name] = next++;
				changed = true;
			}

			if (changed)
			{
				var lines = new List<string>();
				foreach (var kv in slots)
				{
					lines.Add(kv.Value + ": " + kv.Key);
				}

				lines.Sort((a, b) => int.Parse(a.Substring(0, a.IndexOf(':'))).CompareTo(int.Parse(b.Substring(0, b.IndexOf(':')))));
				File.WriteAllLines(path, lines);
			}

			return slots;
		}

		/// A plot's terrain, saved as an asset (the scene refers to it), centred on the plot. Its surface sits 5 cm
		/// down, so examples that lay their own ground at y = 0 (paths, beds) don't fight it.
		private static Terrain PlotTerrain(string name, TerrainLayer layer)
		{
			var folder = Folder + "/Terrain";
			Directory.CreateDirectory(folder);
			var path = $"{folder}/{name}.asset";
			AssetDatabase.DeleteAsset(path);
			var data = PlotTerrainData(name);
			data.terrainLayers = new[] { layer };
			AssetDatabase.CreateAsset(data, path);
			var terrain = Terrain.CreateTerrainGameObject(data).GetComponent<Terrain>();
			terrain.name = "Terrain";
			terrain.transform.localPosition = PlotTerrainOffset;
			return terrain;
		}

		/// The heights of a plot's terrain (not saved): PlotSize square, PlotTerrainDepth deep, its middle level with
		/// the plot's centre when placed at PlotTerrainOffset from it (tests stand a copy far off to evaluate on)
		public static TerrainData PlotTerrainData(string name)
		{
			const int resolution = 65;
			var data = new TerrainData { heightmapResolution = resolution };
			data.size = new Vector3(PlotSize, PlotTerrainDepth, PlotSize);
			var heights = new float[resolution, resolution];
			for (var z = 0; z < resolution; z++)
			{
				for (var x = 0; x < resolution; x++)
			{
				var px = (x / (float)(resolution - 1) - 0.5f) * PlotSize;
				var pz = (z / (float)(resolution - 1) - 0.5f) * PlotSize;
				heights[z, x] = Mathf.Clamp01((PlotGround(name, px, pz) + PlotTerrainDepth / 2) / PlotTerrainDepth);
			}
			}

			data.SetHeights(0, 0, heights);
			return data;
		}

		public const float PlotTerrainDepth = 20;

		/// Where a plot's terrain stands from the plot's centre (its surface 5 cm under the plot's ground)
		public static readonly Vector3 PlotTerrainOffset = new(-PlotSize / 2, -PlotTerrainDepth / 2 - 0.05f, -PlotSize / 2);

		/// One plain grass layer for every plot, made once (a flat colour: our look is flat colours)
		private static TerrainLayer GrassLayer()
		{
			var folder = Folder + "/Terrain";
			Directory.CreateDirectory(folder);
			var path = folder + "/Grass.terrainlayer";
			var layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);
			if (layer != null)
			{
				return layer;
			}

			var texture = new Texture2D(4, 4, TextureFormat.RGBA32, false) { name = "Grass" };
			var pixels = new Color[16];
			for (var i = 0; i < pixels.Length; i++)
			{
				pixels[i] = ExampleGraphs.Grass;
			}

			texture.SetPixels(pixels);
			texture.Apply();
			AssetDatabase.CreateAsset(texture, folder + "/Grass Texture.asset");
			layer = new TerrainLayer { diffuseTexture = texture, tileSize = new Vector2(10, 10) };
			AssetDatabase.CreateAsset(layer, path);
			return layer;
		}

		/// Where Render stands the examples scene: far enough off that the other open scenes' things near the origin
		/// (the Landscape's city and terrain) are beyond the camera's far plane, near enough for float precision
		public static readonly Vector3 RenderOffset = new(40000, 0, 0);

		/// Stands scene's roots offset away and switches off the other open scenes' lights (they light every scene,
		/// however far off); the returned action puts both back
		public static Action SetApart(Scene scene, Vector3 offset)
		{
			var roots = scene.GetRootGameObjects();
			foreach (var root in roots)
			{
				root.transform.position += offset;
			}

			var others = new List<Light>();
			foreach (var light in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
			{
				if (!light.enabled || light.gameObject.scene == scene)
				{
					continue;
				}

				light.enabled = false;
				others.Add(light);
			}

			Physics.SyncTransforms();
			return () =>
			{
				foreach (var light in others)
				{
					if (light != null)
					{
						light.enabled = true;
					}
				}

				foreach (var root in roots)
				{
					if (root != null)
					{
						root.transform.position -= offset;
					}
				}

				Physics.SyncTransforms();
			};
		}

		/// Renders the examples scene (opened additively, closed after) from a viewpoint, without play mode, stood
		/// RenderOffset away from the other open scenes with their lights off (eye and lookAt are in the examples
		/// scene's own coordinates). set, if given, sets each example's parameters before it's built (by the
		/// renderer's name: ("Ship", "Iris Open", 1f))
		public static string Render(string path, Vector3 eye, Vector3 lookAt, int width = 1600, int height = 900, float fov = 50,
			params (string example, string parameter, object value)[] set)
		{
			var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
			var restore = SetApart(scene, RenderOffset);
			try
			{
				foreach (var r in UnityEngine.Object.FindObjectsByType<GeometryGraphRenderer>(FindObjectsSortMode.None))
				{
					if (r.gameObject.scene != scene)
					{
						continue;
					}

					foreach (var (example, parameter, value) in set)
					{
						if (r.name == example)
						{
							r.SetParameter(parameter, value);
						}
					}

					r.Rebuild();
				}
				var go = new GameObject("Render Camera");
				SceneManager.MoveGameObjectToScene(go, scene);
				var cam = go.AddComponent<Camera>();
				cam.transform.position = eye + RenderOffset;
				cam.transform.LookAt(lookAt + RenderOffset);
				cam.fieldOfView = fov;
				cam.clearFlags = CameraClearFlags.SolidColor;
				cam.backgroundColor = new Color(0.55f, 0.7f, 0.85f);
				cam.scene = scene;
				var rt = new RenderTexture(width, height, 24);
				cam.targetTexture = rt;
				cam.Render();
				RenderTexture.active = rt;
				var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
				tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
				tex.Apply();
				RenderTexture.active = null;
				File.WriteAllBytes(path, tex.EncodeToPNG());
				UnityEngine.Object.DestroyImmediate(tex);
				UnityEngine.Object.DestroyImmediate(rt);
				UnityEngine.Object.DestroyImmediate(go);
				return "ok";
			}
			finally
			{
				restore();
				EditorSceneManager.CloseScene(scene, true);
			}
		}
	}
}
