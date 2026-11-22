using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using GeometryNodes;
using GeometryNodes.Editor;
using Object = UnityEngine.Object;

namespace Heliopause.GeometryNodes.Editor
{
	/// The graphs of Humble Abode's farm buildings (FarmForms lists them): three named groups, Walls, Roof and Details, joined, with
	/// one box collider round the whole, as the province forms are. Saved to Assets/GeometryNodes/World/&lt;Province&gt;/Farm. A
	/// contact sheet of them is shot in edit mode, off to one side with its own sun, as ProvinceFormsBSheet does
	public static class FarmFormGraphs
	{
		private static readonly (string Name, ValueKind Kind, string Tip)[] Inputs =
		{
			("Width", ValueKind.Float, "The block across, along x (m)"),
			("Depth", ValueKind.Float, "The block from back to front, along z; the front is +z (m)"),
			("Storeys", ValueKind.Int, "Storeys, where the form has them"),
			("Seed", ValueKind.Int, "Grain within one building, never what it is"),
			("Warmth", ValueKind.Float, "The place's warmth, 0 to 1: deeper eaves and shade when warm"),
			("Wetness", ValueKind.Float, "The place's wetness, 0 to 1: steeper roofs and deeper eaves when wet"),
		};

		[MenuItem("Tools/Geometry Nodes/Create Farm Forms")]
		private static void Menu() => Debug.Log($"Made {CreateAll().Count} farm forms in {FarmForms.Root}");

		[MenuItem("Tools/Geometry Nodes/Shoot Farm Forms")]
		private static void ShootMenu() => Debug.Log(Shoot(Path.Combine(Path.GetTempPath(), "farm-forms")));

		/// Makes (or remakes, keeping their asset ids) every form; save false builds them in memory only. By name
		public static Dictionary<string, GeometryGraph> CreateAll(bool save = true)
		{
			Dictionary<string, GeometryGraph> all = new Dictionary<string, GeometryGraph>();
			foreach (FarmForm form in FarmForms.All)
			{
				all[form.Name] = Make(form, save);
				if (save)
				{
					GeometryGraph building = all[form.Name];
					CityGraphs.EnsureFolder(Path.GetDirectoryName(form.LevelsPath)?.Replace('\\', '/'));
					GeometryNodesExamples.CreateGraphAt(form.LevelsPath, b => LodGraphs.BuildBuildingWithLevels(b, building));
				}
			}

			if (save)
			{
				AssetDatabase.SaveAssets();
			}

			return all;
		}

		private static GeometryGraph Make(FarmForm form, bool save)
		{
			if (form.Source != null)
			{
				return Wrapped(form, save);
			}

			if (save)
			{
				CityGraphs.EnsureFolder(Path.GetDirectoryName(form.Path)?.Replace('\\', '/'));
				return GeometryNodesExamples.CreateGraphAt(form.Path, b => Form(b, form));
			}

			GraphBuilder builder = GraphBuilder.New(form.Name);
			builder.Graph.hideFlags = HideFlags.DontSave;
			Form(builder, form);
			return builder.Graph;
		}

		/// The Homes Barn's shape (HomesGraphs' VaultedShed, the barn the target picture shows) at the form's Width by Depth, with the farm
		/// forms' inputs so it's placed as they are: a stone low wall 2.5 m high, a timber barrel vault rising 4 m over it, its ends to the
		/// front (+z) and back, in the picture's colours, and a dark door slot in the front end. Built on y = 0, not on a plot, so it needs no ground under it
		private static GeometryGraph Wrapped(FarmForm form, bool save)
		{
			const float Wall = 2.5f, Rise = 4.0f, Slot = Wall + Rise * 0.55f;
			void Build(GraphBuilder b)
			{
				foreach ((string name, ValueKind kind, string tip) in Inputs)
				{
					bool share = name is "Warmth" or "Wetness";
					b.Parameter(name, kind, Default(form, name), name == "Seed" ? 0 : share ? 0 : 1, name == "Seed" ? 99 : share ? 1 : 60, true, tip);
				}

				GraphBuilder.NodeRef footprint = b.Node("Building/Footprint").Setting("Shape", "Rounded Rect").Set("Corner Radius", 0.01f).Set("Resolution", 8)
					.FromInput("Width", "Width").FromInput("Depth", "Depth").Label("Footprint");
				GraphBuilder.NodeRef low = b.Node("Building/Prism").From(footprint, "Curve", "Outline").Set("Bottom", -VillageKit.FoundationDepth)
					.Set("Height", Wall + VillageKit.FoundationDepth - 0.002f)
					.Set("Wall Color", HomesGraphs.White).Set("Top Color", HomesGraphs.White).Set("Bottom Color", HomesGraphs.Stone).Label("Low wall");
				// (a planted turf vault with glass ends on a white wall, a real door in the front end: the solarpunk revision,
				// docs/solarpunk-building-review.md; it was a timber vault with a dark slot for a door)
				GraphBuilder.NodeRef vault = b.Node("Building/Barrel Vault").FromInput("Width", "Width").FromInput("Depth", "Length").Set("Rise", Rise).Set("Bottom", Wall)
					.Set("Shell Color", HomesGraphs.Garden).Set("End Color", HomesGraphs.LightGlass).Label("Barrel vault");
				// The door: a white frame out of the front end, two timber leaves in it, the line where they meet
				GraphBuilder.NodeRef halfDepth = b.Node("Utility/Math").Setting("Operation", "Multiply").FromInput("Depth", "A").Set("B", 0.5f);
				GraphBuilder.NodeRef doorWidth = b.Node("Utility/Math").Setting("Operation", "Multiply").FromInput("Width", "A").Set("B", 0.35f);
				GraphBuilder.NodeRef Piece(GraphBuilder.NodeRef? width, float widthMore, float height, float deep, float out1, Color colour)
				{
					GraphBuilder.NodeRef size = b.Node("Utility/Combine XYZ").Set("Y", height).Set("Z", deep);
					if (width.HasValue)
					{
						size.From(b.Node("Utility/Math").Setting("Operation", "Add").From(width.Value, "Value", "A").Set("B", widthMore), "Value", "X");
					}
					else
					{
						size.Set("X", widthMore);
					}

					GraphBuilder.NodeRef at = b.Node("Utility/Combine XYZ").Set("Y", height / 2)
						.From(b.Node("Utility/Math").Setting("Operation", "Add").From(halfDepth, "Value", "A").Set("B", out1), "Value", "Z");
					return b.Node("Geometry/Transform").From(b.Node("Mesh/Set Color").From(b.Node("Mesh/Cube").From(size, "Vector", "Size"), "Mesh", "Geometry")
						.Set("Color", colour), "Geometry", "Geometry").From(at, "Vector", "Translation");
				}

				GraphBuilder.NodeRef slot = b.Node("Geometry/Join Geometry").From(Piece(doorWidth, 0.3f, Slot + 0.15f, 0.16f, 0.03f, HomesGraphs.White), "Geometry", "Geometry 1")
					.From(Piece(doorWidth, 0f, Slot, 0.1f, 0.1f, HomesGraphs.Wood), "Geometry", "Geometry 2")
					.From(Piece(null, 0.05f, Slot - 0.1f, 0.11f, 0.105f, HomesGraphs.Dark), "Geometry", "Geometry 3").Label("Door");
				// Every face designed (Majeric, 2026-11-19): three windows down each side in white frames, a door at the back
				GraphBuilder.NodeRef Math(string op, object a, object c)
				{
					GraphBuilder.NodeRef m = b.Node("Utility/Math").Setting("Operation", op);
					if (a is string input)
					{
						m.FromInput(input, "A");
					}
					else if (a is GraphBuilder.NodeRef node)
					{
						m.From(node, "Value", "A");
					}
					else
					{
						m.Set("A", (float)a);
					}

					return m.Set("B", (float)c);
				}

				GraphBuilder.NodeRef Block(Vector3 size, object x, float y, object z, Color colour)
				{
					GraphBuilder.NodeRef at = b.Node("Utility/Combine XYZ").Set("Y", y);
					if (x is GraphBuilder.NodeRef xn)
					{
						at.From(xn, "Value", "X");
					}
					if (z is GraphBuilder.NodeRef zn)
					{
						at.From(zn, "Value", "Z");
					}

					return b.Node("Geometry/Transform").From(b.Node("Mesh/Set Color").From(b.Node("Mesh/Cube").Set("Size", size), "Mesh", "Geometry")
						.Set("Color", colour), "Geometry", "Geometry").From(at, "Vector", "Translation");
				}

				GraphBuilder.NodeRef faces = b.Node("Geometry/Join Geometry").Label("Windows and back door");
				int port = 1;
				foreach (float side in new[] { -1f, 1f })
				{
					foreach (float t in new[] { -0.3f, 0f, 0.3f })
					{
						GraphBuilder.NodeRef z = Math("Multiply", "Depth", t);
						faces.From(Block(new Vector3(0.06f, 1.16f, 1.36f), Math("Add", Math("Multiply", "Width", 0.5f * side), 0.015f * side), 1.4f, z, HomesGraphs.White), "Geometry", "Geometry " + port++);
						faces.From(Block(new Vector3(0.08f, 1.0f, 1.2f), Math("Add", Math("Multiply", "Width", 0.5f * side), 0.03f * side), 1.4f, z, HomesGraphs.Glass), "Geometry", "Geometry " + port++);
					}
				}

				faces.From(Block(new Vector3(1.5f, 2.45f, 0.12f), 0f, 1.225f, Math("Add", Math("Multiply", "Depth", -0.5f), -0.03f), HomesGraphs.White), "Geometry", "Geometry " + port++);
				faces.From(Block(new Vector3(1.2f, 2.3f, 0.08f), 0f, 1.15f, Math("Add", Math("Multiply", "Depth", -0.5f), -0.08f), HomesGraphs.Wood), "Geometry", "Geometry " + port);
				GraphBuilder.NodeRef barn = b.Node("Geometry/Join Geometry").From(low, "Mesh", "Geometry 1").From(vault, "Mesh", "Geometry 2").From(slot, "Geometry", "Geometry 3")
					.From(faces, "Geometry", "Geometry 4")
					.Label(form.Name);
				b.Output(b.Node("Geometry/Box Collider").From(barn, "Geometry", "Geometry").Set("Name", form.Name).Label("Collider"));
			}

			if (save)
			{
				CityGraphs.EnsureFolder(Path.GetDirectoryName(form.Path)?.Replace('\\', '/'));
				return GeometryNodesExamples.CreateGraphAt(form.Path, Build);
			}

			GraphBuilder builder = GraphBuilder.New(form.Name);
			builder.Graph.hideFlags = HideFlags.DontSave;
			Build(builder);
			return builder.Graph;
		}

		private static object Default(FarmForm form, string input) => input switch
		{
			"Width" => form.Width,
			"Depth" => form.Depth,
			"Storeys" => form.Storeys,
			"Seed" => 1,
			_ => 0.5f,
		};

		private static void Form(GraphBuilder b, FarmForm form)
		{
			foreach ((string name, ValueKind kind, string tip) in Inputs)
			{
				bool share = name is "Warmth" or "Wetness";
				b.Parameter(name, kind, Default(form, name), name == "Seed" ? 0 : share ? 0 : 1, name == "Seed" ? 99 : share ? 1 : 60, true, tip);
			}

			GraphBuilder.NodeRef walls = Part(b, form, "Walls");
			GraphBuilder.NodeRef roof = Part(b, form, "Roof");
			GraphBuilder.NodeRef details = Part(b, form, "Details");
			GraphBuilder.NodeRef all = b.Node("Geometry/Join Geometry").From(walls, "Geometry", "Geometry 1").From(roof, "Geometry", "Geometry 2")
				.From(details, "Geometry", "Geometry 3").From(Foundation(b), "Mesh", "Geometry 4").Label("The whole building");
			b.Output(b.Node("Geometry/Box Collider").From(all, "Geometry", "Geometry").Set("Name", form.Name).Label("Collider"));
		}

		/// The building's foundation: stone under its block, from just under its floor down through the ground, so that on a slope it meets
		/// the ground: VillageKit.FoundationDepth, or deeper for a long block, as far as its half falls on the steepest ground a building stands on
		/// (GroundRule.Depth at BuildingSlope, as the town plinths are sized). A fixed 3 m left the Einhof's far corner hanging on the Model
		/// Review's rough slope (Majeric's review of its ramp and foundation)
		private static GraphBuilder.NodeRef Foundation(GraphBuilder b)
		{
			GraphBuilder.NodeRef block = b.Node("Building/Footprint").Setting("Shape", "Rounded Rect").Set("Corner Radius", 0.3f).Set("Resolution", 4)
				.FromInput("Width", "Width").FromInput("Depth", "Depth").Label("Its block");
			CityGraphs.F longSide = CityGraphs.Math(b, "Maximum", "Width", "Depth");
			CityGraphs.F fall = CityGraphs.Math(b, "Add", CityGraphs.Math(b, "Multiply", longSide, 0.5f * Mathf.Tan(GroundRule.BuildingSlope * Mathf.Deg2Rad)), GroundRule.Margin);
			CityGraphs.F depth = CityGraphs.Math(b, "Maximum", VillageKit.FoundationDepth, fall);
			CityGraphs.F bottom = CityGraphs.Math(b, "Multiply", depth, -1f);
			CityGraphs.F height = CityGraphs.Math(b, "Subtract", depth, 0.02f);
			return b.Node("Building/Prism").From(block, "Curve", "Outline").From(bottom.Node, bottom.Port, "Bottom").From(height.Node, height.Port, "Height")
				.Set("Wall Color", HomesGraphs.Stone).Set("Top Color", HomesGraphs.Stone).Set("Bottom Color", HomesGraphs.Stone).Label("Foundation");
		}

		/// A named group holding the form's node set to draw one part, with the graph's inputs forwarded to it
		private static GraphBuilder.NodeRef Part(GraphBuilder b, FarmForm form, string part)
		{
			GraphBuilder inner = GraphBuilder.New(part);
			inner.Graph.hideFlags = HideFlags.DontSave;
			GraphBuilder.NodeRef draw = inner.Node(form.Node).Setting("Part", part).Label(part);
			foreach ((string name, ValueKind kind, string tip) in Inputs)
			{
				inner.Parameter(name, kind, Default(form, name), tooltip: tip);
				draw.FromInput(name, name);
			}

			inner.Output(draw, "Mesh");
			GraphBuilder.NodeRef group = b.Node("Group/Node Group").Set("Graph", inner.Graph).Label(part);
			foreach ((string name, ValueKind _, string _) in Inputs)
			{
				group.FromInput(name, name);
			}

			return group;
		}

		// ---- the sheet

		private static readonly Quaternion Sun = Quaternion.Euler(42, 205, 0);
		private static readonly Color Grass = new(0.46f, 0.60f, 0.33f);

		/// Tiles into dir, by province: each building as its tradition builds it, then each farmhouse hot and dry and cold and wet.
		/// Returns lines naming each tile and its triangles
		public static string Shoot(string dir)
		{
			Directory.CreateDirectory(dir);
			Dictionary<string, GeometryGraph> graphs = CreateAll(save: false);
			List<string> said = new List<string>();
			foreach (FarmForm form in FarmForms.All)
			{
				said.Add(Tile(dir, graphs[form.Name], form, 0.5f, 0.5f, "as-built"));
				if (form.Role == FarmRole.Farmhouse)
				{
					said.Add(Tile(dir, graphs[form.Name], form, 0.95f, 0.1f, "hot-dry"));
					said.Add(Tile(dir, graphs[form.Name], form, 0.1f, 0.95f, "cold-wet"));
				}
			}

			return string.Join("\n", said);
		}

		private static string Tile(string dir, GeometryGraph graph, FarmForm form, float warmth, float wetness, string note)
		{
			return Tile(dir, graph, $"{form.Province}-{form.Name.Replace(' ', '-')}-{note}", form.Width, form.Depth, new Dictionary<string, object>
			{
				["Width"] = form.Width, ["Depth"] = form.Depth, ["Storeys"] = form.Storeys, ["Seed"] = 1, ["Warmth"] = warmth, ["Wetness"] = wetness,
			});
		}

		/// One building at one block, on a plot of grass in daylight; the file is named for what it shows
		public static string Tile(string dir, GeometryGraph graph, string name, float width, float depth, Dictionary<string, object> inputs)
		{
			GeometryOutput output = graph.Build(inputs);
			return Tile(dir, name, width, depth, root => output.Build(root, null, colliders: false));
		}

		/// The same for a building made by make, under the transform it's given
		public static string Tile(string dir, string name, float width, float depth, Action<Transform> make)
		{
			string file = Path.Combine(dir, name + ".png");
			Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
			GameObject root = new GameObject("Bench");
			SceneManager.MoveGameObjectToScene(root, scene);
			GameObject sun = new GameObject("Sun");
			SceneManager.MoveGameObjectToScene(sun, scene);
			Light light = sun.AddComponent<Light>();
			light.type = LightType.Directional;
			light.intensity = 1.15f;
			light.color = new Color(1f, 0.97f, 0.9f);
			light.shadows = LightShadows.Soft;
			sun.transform.rotation = Sun;
			Ground(root, width + 30, depth + 30);
			GameObject building = new GameObject(name);
			building.transform.SetParent(root.transform, false);
			make(building.transform);
			int triangles = 0;
			Bounds bounds = new Bounds(Vector3.zero, Vector3.zero);
			bool first = true;
			foreach (MeshFilter mf in building.GetComponentsInChildren<MeshFilter>())
			{
				if (mf.sharedMesh == null)
				{
					continue;
				}

				triangles += mf.sharedMesh.triangles.Length / 3;
				Bounds mb = mf.GetComponent<MeshRenderer>().bounds;
				if (first)
				{
					bounds = mb;
					first = false;
				}
				else
				{
					bounds.Encapsulate(mb);
				}
			}

			Action restore = GeometryNodesExamples.SetApart(scene, GeometryNodesExamples.RenderOffset);
			try
			{
				float reach = Mathf.Max(width, depth, bounds.max.y * 1.6f);
				float distance = reach * 1.45f + 5;
				Vector3 look = new Vector3(0, Mathf.Max(1.2f, bounds.max.y * 0.42f), 0);
				Vector3 eye = look + Quaternion.Euler(0, -32, 0) * new Vector3(0, distance * 0.3f, distance);
				GameObject go = new GameObject("Render Camera");
				SceneManager.MoveGameObjectToScene(go, scene);
				Camera cam = go.AddComponent<Camera>();
				cam.transform.position = eye + GeometryNodesExamples.RenderOffset;
				cam.transform.LookAt(look + GeometryNodesExamples.RenderOffset);
				cam.fieldOfView = 38;
				cam.clearFlags = CameraClearFlags.SolidColor;
				cam.backgroundColor = new Color(0.55f, 0.70f, 0.85f);
				cam.scene = scene;
				RenderTexture rt = new RenderTexture(640, 480, 24);
				cam.targetTexture = rt;
				cam.Render();
				RenderTexture.active = rt;
				Texture2D tex = new Texture2D(640, 480, TextureFormat.RGB24, false);
				tex.ReadPixels(new Rect(0, 0, 640, 480), 0, 0);
				tex.Apply();
				RenderTexture.active = null;
				File.WriteAllBytes(file, tex.EncodeToPNG());
				Object.DestroyImmediate(tex);
				Object.DestroyImmediate(rt);
			}
			finally
			{
				restore();
				EditorSceneManager.CloseScene(scene, true);
			}

			return $"{Path.GetFileName(file)} {triangles} tris";
		}

		/// A flat plot of grass under the building
		private static void Ground(GameObject root, float x, float z)
		{
			MeshData mesh = new MeshData();
			int a = mesh.AddPoint(new Vector3(-x / 2, -0.02f, -z / 2));
			int b = mesh.AddPoint(new Vector3(x / 2, -0.02f, -z / 2));
			int c = mesh.AddPoint(new Vector3(x / 2, -0.02f, z / 2));
			int d = mesh.AddPoint(new Vector3(-x / 2, -0.02f, z / 2));
			mesh.AddFace(d, c, b, a);
			mesh.FaceAttrs.Set("color", new[] { Grass });
			GameObject go = new GameObject("Ground");
			go.transform.SetParent(root.transform, false);
			GeometryOutput.From(new GraphResult { Geometry = new Geometry { Mesh = mesh } }).Build(go.transform, null, colliders: false);
		}
	}
}
