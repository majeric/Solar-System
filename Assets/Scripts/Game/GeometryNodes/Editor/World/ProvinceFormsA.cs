using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using GeometryNodes;
using GeometryNodes.Editor;
using Object = UnityEngine.Object;

namespace Heliopause.GeometryNodes.Editor
{
	/// Building forms for three of Humble Abode's provinces, each a real-world tradition carried through solarpunk
	/// (Majeric, 2026-10-22: "an architectural diversity of each one"): Dryfield's courtyard house and Yazd-style wind
	/// catcher, Thwaite's stilted house under a saddle roof, Wintermarch's turf-roofed long hall and geodesic glasshouse.
	/// Each is a graph that fills a block: inputs Width (across x), Depth (along z, front towards +z), Storeys and Seed,
	/// standing on y = 0 and centred on the block, so the block builder can carve buildings to fit. Their parts are
	/// nested groups; the curved or fussy parts are nodes of their own (Nodes/World/FormsA). Graphs are saved in
	/// Assets/GeometryNodes/World/Dryfield, Thwaite and Wintermarch.
	public static class ProvinceFormsA
	{
		public const string Root = "Assets/GeometryNodes/World";

		/// A form's size cases for the sheets and tests: a small, a medium and a large block
		public readonly struct Block
		{
			public readonly string Size;
			public readonly float Width, Depth;
			public readonly int Storeys;

			public Block(string size, float width, float depth, int storeys)
			{
				Size = size;
				Width = width;
				Depth = depth;
				Storeys = storeys;
			}
		}

		/// Province, form name, its blocks
		public static readonly (string Province, string Form, Block[] Blocks)[] Forms =
		{
			("Dryfield", "Courtyard House", new[] { new Block("small", 12, 12, 1), new Block("medium", 16, 14, 2), new Block("large", 26, 20, 2) }),
			("Dryfield", "Wind Catcher", new[] { new Block("small", 2.0f, 5.5f, 1), new Block("medium", 2.4f, 7.5f, 1), new Block("large", 3.0f, 10f, 1) }),
			("Thwaite", "Stilted Saddle House", new[] { new Block("small", 9, 7, 1), new Block("medium", 12, 9, 1), new Block("large", 18, 12, 2) }),
			("Wintermarch", "Long Hall", new[] { new Block("small", 10, 8, 1), new Block("medium", 14, 9, 1), new Block("large", 22, 11, 2) }),
			("Wintermarch", "Glasshouse", new[] { new Block("small", 10, 10, 1), new Block("medium", 16, 12, 1), new Block("large", 30, 14, 2) }),
		};

		private static readonly Color Turf = NordicHallNode.Turf;

		[MenuItem("Tools/Geometry Nodes/Create Province Forms A")]
		private static void Menu()
		{
			Debug.Log($"Made {CreateAll().Count} province form graphs in {Root}");
		}

		/// Makes (or remakes, keeping their asset ids) every form graph; save false builds them in memory only. By name.
		public static Dictionary<string, GeometryGraph> CreateAll(bool save = true)
		{
			if (save)
			{
				CityGraphs.EnsureFolder($"{Root}/Dryfield");
				CityGraphs.EnsureFolder($"{Root}/Thwaite");
				CityGraphs.EnsureFolder($"{Root}/Wintermarch");
			}

			Dictionary<string, GeometryGraph> all = new Dictionary<string, GeometryGraph>();
			GeometryGraph catcher = CityGraphs.Make($"{Root}/Dryfield", "Wind Catcher", WindCatcher, save);
			all["Wind Catcher"] = catcher;
			all["Courtyard House"] = CityGraphs.Make($"{Root}/Dryfield", "Courtyard House", b => CourtyardHouse(b, catcher), save);
			all["Stilted Saddle House"] = CityGraphs.Make($"{Root}/Thwaite", "Stilted Saddle House", StiltedSaddleHouse, save);
			all["Long Hall"] = CityGraphs.Make($"{Root}/Wintermarch", "Long Hall", LongHall, save);
			all["Glasshouse"] = CityGraphs.Make($"{Root}/Wintermarch", "Glasshouse", Glasshouse, save);
			if (save)
			{
				AssetDatabase.SaveAssets();
			}

			return all;
		}

		// ---- the graphs

		private static void BlockInputs(GraphBuilder b, float width, float depth, int storeys, int maxStoreys)
		{
			CityGraphs.Param(b, "Width", ValueKind.Float, width, "The block's width, along x (metres)", 6, 40, true);
			CityGraphs.Param(b, "Depth", ValueKind.Float, depth, "The block's depth, along z; the front is +z (metres)", 6, 30, true);
			CityGraphs.Param(b, "Storeys", ValueKind.Int, storeys, "How many storeys", 1, maxStoreys, true);
			CityGraphs.Seed(b);
		}

		private static GraphBuilder.NodeRef FormNode(GraphBuilder b, string type)
		{
			return b.Node(type).FromInput("Width", "Width").FromInput("Depth", "Depth").FromInput("Storeys", "Storeys").FromInput("Seed", "Seed");
		}

		/// A Yazd-style wind catcher: one part, a tower
		private static void WindCatcher(GraphBuilder b)
		{
			CityGraphs.Param(b, "Width", ValueKind.Float, 2.4f, "The tower's footprint, a square (metres)", 1.2f, 4, true);
			CityGraphs.Param(b, "Height", ValueKind.Float, 7.5f, "Its height (metres)", 3, 14, true);
			CityGraphs.Seed(b);
			GraphBuilder.NodeRef tower = CityGraphs.Part(b, "Tower", p => p.Node("World/Wind Catcher").FromInput("Width", "Width").FromInput("Height", "Height").FromInput("Seed", "Seed"));
			b.Output(tower, "Geometry");
		}

		/// The courtyard house, with a wind catcher on a front corner of the roof when asked
		private static void CourtyardHouse(GraphBuilder b, GeometryGraph catcher)
		{
			BlockInputs(b, 16, 14, 2, 3);
			CityGraphs.Param(b, "Wind Catcher", ValueKind.Bool, true, "A wind catcher on a corner of the roof");
			GraphBuilder.NodeRef house = CityGraphs.Part(b, "Court House", p => FormNode(p, "World/Courtyard House"));
			GraphBuilder.NodeRef tower = CityGraphs.Part(b, "Wind Catcher", p =>
			{
				CityGraphs.F width = CityGraphs.Math(p, "Maximum", 1.9f, CityGraphs.Math(p, "Multiply", CityGraphs.Math(p, "Minimum", "Width", "Depth"), 0.11f));
				CityGraphs.F height = CityGraphs.Math(p, "Maximum", 3.4f, CityGraphs.Math(p, "Minimum", CityGraphs.Math(p, "Multiply", CityGraphs.Math(p, "Minimum", "Width", "Depth"), 0.34f), 6.5f));
				// A front corner, 1.5 m in from the walls, on the deck at the top of the walls
				CityGraphs.F x = CityGraphs.Math(p, "Subtract", CityGraphs.Math(p, "Multiply", "Width", 0.5f), CityGraphs.Math(p, "Add", CityGraphs.Math(p, "Multiply", width, 0.5f), CourtyardHouseNode.Margin + 0.45f));
				CityGraphs.F z = CityGraphs.Math(p, "Subtract", CityGraphs.Math(p, "Multiply", "Depth", 0.5f), CityGraphs.Math(p, "Add", CityGraphs.Math(p, "Multiply", width, 0.5f), CourtyardHouseNode.Margin + 0.45f));
				CityGraphs.F y = CityGraphs.Math(p, "Multiply", "Storeys", CourtyardHouseNode.Storey);
				GraphBuilder.NodeRef group = CityGraphs.Group(p, catcher, "Wind Catcher");
				width.To(group, "Width");
				height.To(group, "Height");
				group.FromInput("Seed", "Seed");
				return CityGraphs.Place(p, group, CityGraphs.Vec(p, x, y, z));
			});
			GraphBuilder.NodeRef maybe = b.Node("Utility/Switch").Setting("Type", "Geometry").FromInput("Wind Catcher", "Switch").From(tower, "Geometry", "True").Label("Wind catcher, if wanted");
			b.Output(CityGraphs.Join(b, house, maybe, ProvinceFormsB.Plinth(b)), "Geometry");
		}

		/// Thwaite: the stilted house and its saddle roof, the roof's eaves at the room's top
		private static void StiltedSaddleHouse(GraphBuilder b)
		{
			BlockInputs(b, 12, 9, 1, 2);
			GraphBuilder.NodeRef house = CityGraphs.Part(b, "Bamboo Frame, Room and Veranda", p => FormNode(p, "World/Stilted House"));
			GraphBuilder.NodeRef roof = CityGraphs.Part(b, "Saddle Roof", p =>
			{
				CityGraphs.F eave = CityGraphs.Math(p, "Add", CityGraphs.Math(p, "Multiply", "Storeys", StiltedHouseNode.WallHeight), StiltedHouseNode.StiltHeight);
				GraphBuilder.NodeRef node = p.Node("World/Saddle Roof").FromInput("Width", "Length").FromInput("Depth", "Span").Set("Solar", 0.3f);
				eave.To(node, "Eave");
				return node;
			});
			b.Output(CityGraphs.Join(b, house, roof, ProvinceFormsB.Plinth(b)), "Geometry");
		}

		/// Wintermarch's long hall: walls, plinth, porch and flue, under the existing pitched roof in turf
		private static void LongHall(GraphBuilder b)
		{
			BlockInputs(b, 14, 9, 1, 2);
			GraphBuilder.NodeRef walls = CityGraphs.Part(b, "Plinth, Walls and Porch", p => FormNode(p, "World/Nordic Hall"));
			GraphBuilder.NodeRef roof = CityGraphs.Part(b, "Turf Roof", p =>
			{
				CityGraphs.F eave = CityGraphs.Math(p, "Add", CityGraphs.Math(p, "Multiply", "Storeys", NordicHallNode.StoreyHeight), NordicHallNode.Plinth);
				GraphBuilder.NodeRef outline = p.Node("Building/Footprint").Setting("Shape", "Rounded Rect").Set("Corner Radius", 0f)
					.From(CityGraphs.Math(p, "Subtract", "Width", NordicHallNode.RoofOverhang * 2).Node, "Value", "Width")
					.From(CityGraphs.Math(p, "Subtract", "Depth", NordicHallNode.FrontReserve).Node, "Value", "Depth");
				GraphBuilder.NodeRef shed = p.Node("Building/Pitched Roof").From(outline, "Curve", "Outline").Set("Pitch", NordicHallNode.Pitch).Set("Hip", 0f)
					.Set("Overhang", NordicHallNode.RoofOverhang).Set("Color", Turf).Set("End Color", NordicHallNode.Cladding).Set("Solar", 0.2f);
				eave.To(shed, "Base Height");
				return CityGraphs.Place(p, shed, new Vector3(0, 0, NordicHallNode.RoofCentreZ));
			});
			b.Output(CityGraphs.Join(b, walls, roof, ProvinceFormsB.Plinth(b)), "Geometry");
		}

		/// Wintermarch's glasshouse: domes on plinths, with a real lamp under each crown
		private static void Glasshouse(GraphBuilder b)
		{
			BlockInputs(b, 16, 12, 1, 2);
			CityGraphs.Param(b, "Lamp Range", ValueKind.Float, 14f, "How far each grow lamp lights (metres)", 4, 30, true);
			GraphBuilder.NodeRef domes = CityGraphs.Part(b, "Domes and Grow Lamps", p =>
			{
				GraphBuilder.NodeRef house = FormNode(p, "World/Glasshouse");
				GraphBuilder.NodeRef lamps = p.Node("Geometry/Point Light").Setting("Mode", "At Points").From(house, "Lamps", "Geometry")
					.Set("Color", new Color(1f, 0.82f, 0.62f)).Set("Intensity", 1.4f).FromInput("Lamp Range", "Range").Label("Grow lamps");
				return CityGraphs.Join(p, house, lamps);
			});
			b.Output(CityGraphs.Join(b, domes, ProvinceFormsB.Plinth(b)), "Geometry");
		}

		// ---- the sheets

		/// The sun: 38 degrees up and turned off the street's line, lighting the fronts (a front is +z)
		private static readonly Quaternion Sun = Quaternion.Euler(38, 212, 0);

		/// Every province sheet's tiles into dir: a tile for each form, block size and of two seeds, named
		/// province-form-size-seedN.png, each with the block drawn as a pad underneath. Returns the triangles.
		public static string Shoot(string dir)
		{
			Directory.CreateDirectory(dir);
			Dictionary<string, GeometryGraph> graphs = CreateAll(save: false);
			List<string> said = new List<string>();
			foreach ((string province, string form, Block[] blocks) in Forms)
			{
				foreach (int seed in new[] { 1, 2 })
				{
					foreach (Block block in blocks)
					{
						string file = Path.Combine(dir, $"{province}-{form}-{block.Size}-seed{seed}.png".Replace(' ', '_'));
						GeometryOutput output = graphs[form].Build(Parameters(form, block, seed));
						said.Add($"{Path.GetFileName(file)}: {Tile(file, output, block, form)} tris");
					}
				}
			}

			return string.Join("\n", said);
		}

		public static Dictionary<string, object> Parameters(string form, Block block, int seed)
		{
			if (form == "Wind Catcher")
			{
				return new Dictionary<string, object> { ["Width"] = block.Width, ["Height"] = block.Depth, ["Seed"] = seed };
			}

			return new Dictionary<string, object> { ["Width"] = block.Width, ["Depth"] = block.Depth, ["Storeys"] = block.Storeys, ["Seed"] = seed };
		}

		private static int Tile(string path, GeometryOutput output, Block block, string form)
		{
			const int width = 800, height = 450;
			Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
			GameObject root = new GameObject("Province form");
			SceneManager.MoveGameObjectToScene(root, scene);
			GameObject sun = new GameObject("Sun");
			SceneManager.MoveGameObjectToScene(sun, scene);
			Light light = sun.AddComponent<Light>();
			light.type = LightType.Directional;
			light.intensity = 1.1f;
			light.color = new Color(1f, 0.97f, 0.9f);
			light.shadows = LightShadows.Soft;
			sun.transform.rotation = Sun;
			bool wind = form == "Wind Catcher";
			float padW = wind ? block.Width : block.Width, padD = wind ? block.Width : block.Depth;
			Pad(root, "Grass", 0f, Mathf.Max(padW, padD) * 4 + 30, Mathf.Max(padW, padD) * 4 + 30, new Color(0.46f, 0.60f, 0.33f), 0, 0);
			Pad(root, "Block", 0.02f, padW, padD, new Color(0.80f, 0.77f, 0.71f), 0, 0);
			GameObject go = new GameObject($"{form} ({block.Width:0.#} x {block.Depth:0.#} m)");
			go.transform.SetParent(root.transform, false);
			output.Build(go.transform, null, colliders: false);
			int triangles = 0;
			Bounds bounds = new Bounds(Vector3.zero, Vector3.zero);
			bool first = true;
			foreach (MeshRenderer r in go.GetComponentsInChildren<MeshRenderer>())
			{
				MeshFilter f = r.GetComponent<MeshFilter>();
				triangles += f.sharedMesh.triangles.Length / 3;
				if (first)
				{
					bounds = r.bounds;
					first = false;
				}
				else
				{
					bounds.Encapsulate(r.bounds);
				}
			}

			Action restore = GeometryNodesExamples.SetApart(scene, GeometryNodesExamples.RenderOffset);
			try
			{
				GameObject cg = new GameObject("Render Camera");
				SceneManager.MoveGameObjectToScene(cg, scene);
				Camera cam = cg.AddComponent<Camera>();
				float radius = Mathf.Max(bounds.extents.magnitude, Mathf.Max(padW, padD) * 0.62f);
				Vector3 dir = new Vector3(-0.55f, 0.52f, 0.95f).normalized;
				cam.fieldOfView = 30;
				float distance = radius / Mathf.Sin(cam.fieldOfView * Mathf.Deg2Rad / 2) * 1.0f;
				Vector3 look = new Vector3(bounds.center.x, bounds.center.y * 0.8f, bounds.center.z * 0.9f);
				cam.transform.position = look + dir * distance + GeometryNodesExamples.RenderOffset;
				cam.transform.LookAt(look + GeometryNodesExamples.RenderOffset);
				cam.clearFlags = CameraClearFlags.SolidColor;
				cam.backgroundColor = new Color(0.55f, 0.70f, 0.85f);
				cam.farClipPlane = 2000;
				cam.scene = scene;
				RenderTexture rt = new RenderTexture(width, height, 24);
				cam.targetTexture = rt;
				cam.Render();
				RenderTexture.active = rt;
				Texture2D tex = new Texture2D(width, height, TextureFormat.RGB24, false);
				tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
				tex.Apply();
				RenderTexture.active = null;
				File.WriteAllBytes(path, tex.EncodeToPNG());
				Object.DestroyImmediate(tex);
				Object.DestroyImmediate(rt);
			}
			finally
			{
				restore();
				EditorSceneManager.CloseScene(scene, true);
			}

			return triangles;
		}

		/// A flat painted slab at a height, centred on x, z
		private static void Pad(GameObject root, string name, float y, float x, float z, Color colour, float cx, float cz)
		{
			MeshData mesh = new MeshData();
			int a = mesh.AddPoint(new Vector3(-x / 2 + cx, y, -z / 2 + cz));
			int b = mesh.AddPoint(new Vector3(x / 2 + cx, y, -z / 2 + cz));
			int c = mesh.AddPoint(new Vector3(x / 2 + cx, y, z / 2 + cz));
			int d = mesh.AddPoint(new Vector3(-x / 2 + cx, y, z / 2 + cz));
			mesh.AddFace(d, c, b, a);
			mesh.FaceAttrs.Set("color", new[] { colour });
			GameObject go = new GameObject(name);
			go.transform.SetParent(root.transform, false);
			GeometryOutput.From(new GraphResult { Geometry = new Geometry { Mesh = mesh } }).Build(go.transform, null, colliders: false);
		}
	}
}
