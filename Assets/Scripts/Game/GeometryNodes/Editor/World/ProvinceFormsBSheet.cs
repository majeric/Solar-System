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
	/// A test bench for the province forms: each form at three block sizes and two seeds, in daylight on a plot of
	/// ground with its block outlined in paving, one picture each. Builds a scene off to one side with its own sun and
	/// nothing else lit, as BuildingSheet does; nothing enters play mode and nothing is saved. A contact sheet of a
	/// province is made from the tiles with tools/unity.py sheet (labels are in the tiles' file names).
	public static class ProvinceFormsBSheet
	{
		private static readonly Quaternion Sun = Quaternion.Euler(42, 205, 0);
		private static readonly Color Grass = new(0.46f, 0.60f, 0.33f);
		private static readonly Color Water = new(0.32f, 0.52f, 0.62f);
		private static readonly Color Paving = new(0.82f, 0.79f, 0.73f);
		private static readonly string[] SizeNames = { "small", "medium", "large" };

		[MenuItem("Tools/Geometry Nodes/Shoot Province Forms B")]
		private static void Menu() => Debug.Log(ShootAll(Path.Combine(Path.GetTempPath(), "forms-b")));

		/// Every tile of the three provinces into dir; returns lines naming each file and its triangles
		public static string ShootAll(string dir, string only = "")
		{
			Directory.CreateDirectory(dir);
			Dictionary<string, GeometryGraph> graphs = ProvinceFormsB.CreateAll(save: false);
			List<string> said = new List<string>();
			foreach (ProvinceFormsB.FormDef def in ProvinceFormsB.Forms)
			{
				if (only.Length > 0 && def.Name.IndexOf(only, StringComparison.OrdinalIgnoreCase) < 0 && def.Province.IndexOf(only, StringComparison.OrdinalIgnoreCase) < 0)
				{
					continue;
				}

				for (int size = 0; size < 3; size++)
				{
					for (int seed = 1; seed <= 2; seed++)
					{
						said.Add(Tile(dir, graphs[def.Name], def, size, seed));
					}
				}
			}

			return string.Join("\n", said);
		}

		/// One form at one size and seed; the file is named for what it shows
		private static string Tile(string dir, GeometryGraph graph, ProvinceFormsB.FormDef def, int size, int seed)
		{
			(float width, float depth, int storeys) = def.Blocks[size];
			string file = Path.Combine(dir, $"{def.Province}-{def.Name.Replace(' ', '-')}-{SizeNames[size]}-{width:0.#}x{depth:0.#}-s{seed}.png");
			GeometryOutput output = graph.Build(ProvinceFormsB.Parameters(def, width, depth, storeys, seed));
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

			bool wet = def.Name == "Stilt House";
			Ground(root, Vector3.zero, width + 24, depth + 24, wet ? Water : Grass, -0.03f);
			if (def.Name == "Canal Row")
			{
				Ground(root, new Vector3(0, 0, depth / 2 + 6), width + 24, 12, Water, -0.01f);
			}

			if (!wet)
			{
				Ground(root, Vector3.zero, width, depth, Paving, -0.01f);
			}

			GameObject building = new GameObject($"{def.Name} ({width:0.#} x {depth:0.#}, {storeys} storeys, seed {seed})");
			building.transform.SetParent(root.transform, false);
			output.Build(building.transform, null, colliders: false);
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
				Bounds mb = mf.sharedMesh.bounds;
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
				float reach = Mathf.Max(width, depth, bounds.max.y * 1.5f);
				float dist = reach * 1.4f + 8;
				Vector3 look = new Vector3(0, Mathf.Max(1.5f, bounds.max.y * 0.4f), 0);
				Vector3 eye = look + Quaternion.Euler(0, -32, 0) * new Vector3(0, dist * 0.34f, dist);
				GameObject go = new GameObject("Render Camera");
				SceneManager.MoveGameObjectToScene(go, scene);
				Camera cam = go.AddComponent<Camera>();
				cam.transform.position = eye + GeometryNodesExamples.RenderOffset;
				cam.transform.LookAt(look + GeometryNodesExamples.RenderOffset);
				cam.fieldOfView = 38;
				cam.clearFlags = CameraClearFlags.SolidColor;
				cam.backgroundColor = new Color(0.55f, 0.70f, 0.85f);
				cam.scene = scene;
				RenderTexture rt = new RenderTexture(800, 600, 24);
				cam.targetTexture = rt;
				cam.Render();
				RenderTexture.active = rt;
				Texture2D tex = new Texture2D(800, 600, TextureFormat.RGB24, false);
				tex.ReadPixels(new Rect(0, 0, 800, 600), 0, 0);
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

		/// A flat painted slab of ground centred at a point
		private static void Ground(GameObject root, Vector3 at, float x, float z, Color colour, float y)
		{
			MeshData mesh = new MeshData();
			int a = mesh.AddPoint(new Vector3(-x / 2, y, -z / 2));
			int b = mesh.AddPoint(new Vector3(x / 2, y, -z / 2));
			int c = mesh.AddPoint(new Vector3(x / 2, y, z / 2));
			int d = mesh.AddPoint(new Vector3(-x / 2, y, z / 2));
			mesh.AddFace(d, c, b, a);
			mesh.FaceAttrs.Set("color", new[] { colour });
			GeometryOutput output = GeometryOutput.From(new GraphResult { Geometry = new Geometry { Mesh = mesh } });
			GameObject go = new GameObject("Ground");
			go.transform.SetParent(root.transform, false);
			go.transform.localPosition = at;
			output.Build(go.transform, null, colliders: false);
		}
	}
}
