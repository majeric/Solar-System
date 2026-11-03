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

		/// A Landscape graph made at unit size (its width 1), grown to the form's Width, its walls in the earth (material 2), with the
		/// farm forms' inputs so it's placed as they are
		private static GeometryGraph Wrapped(FarmForm form, bool save)
		{
			GeometryGraph source = AssetDatabase.LoadAssetAtPath<GeometryGraph>(form.Source);
			void Build(GraphBuilder b)
			{
				foreach ((string name, ValueKind kind, string tip) in Inputs)
				{
					bool share = name is "Warmth" or "Wetness";
					b.Parameter(name, kind, Default(form, name), name == "Seed" ? 0 : share ? 0 : 1, name == "Seed" ? 99 : share ? 1 : 60, true, tip);
				}

				bool barn = form.Name.Contains("Barn");
				GraphBuilder.NodeRef made = b.Node("Group/Node Group").Set("Graph", source).Set("Colour", barn ? new Color(0.84f, 0.68f, 0.46f) : new Color(0.55f, 0.75f, 0.85f, 0)).Label(form.Name);
				GraphBuilder.NodeRef slot = b.Node("Mesh/Set Material").Set("Material Index", barn ? 2 : 0).From(made, "Geometry", "Geometry");
				// The unit graphs are this wide along x (the barn's vault overhangs its walls, the greenhouse's glass runs past its base)
				GraphBuilder.NodeRef grow = b.Node("Utility/Math").Setting("Operation", "Divide").FromInput("Width", "A").Set("B", barn ? 1.04f : 1.2f).Label("Unit to metres");
				GraphBuilder.NodeRef size = b.Node("Utility/Combine XYZ").From(grow, "Value", "X").From(grow, "Value", "Y").From(grow, "Value", "Z");
				GraphBuilder.NodeRef grown = b.Node("Geometry/Transform").From(slot, "Geometry", "Geometry").From(size, "Vector", "Scale").Label("To the form's width");
				b.Output(b.Node("Geometry/Box Collider").From(grown, "Geometry", "Geometry").Set("Name", form.Name).Label("Collider"));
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
				.From(details, "Geometry", "Geometry 3").Label("The whole building");
			b.Output(b.Node("Geometry/Box Collider").From(all, "Geometry", "Geometry").Set("Name", form.Name).Label("Collider"));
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
