using System.Collections.Generic;
using System.IO;
using System.Linq;
using GeometryNodes;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Heliopause.GeometryNodes.Editor
{
	/// Renders every industry graph at two seeds in daylight, and the lighthouse at night, one PNG each, in a temporary
	/// scene far out (nothing saved, the open scenes' lights off meanwhile). Tiles are named "Name seed N.png".
	public static class IndustrySheet
	{
		private static readonly Vector3 Far = new(-34000, 0, 34000);

		/// Day tiles for the graphs in [start, start + count) at seeds 1 and 2; night true renders the lighthouse by its lamp
		public static string Shoot(string dir, bool night, int start = 0, int count = 99, int width = 640, int height = 440)
		{
			Directory.CreateDirectory(dir);
			Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
			List<Mesh> meshes = new List<Mesh>();
			List<Light> others = Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.enabled && l.gameObject.scene != scene).ToList();
			UnityEngine.Rendering.AmbientMode ambientMode = RenderSettings.ambientMode;
			Color ambient = RenderSettings.ambientLight;
			Color flat = RenderSettings.ambientSkyColor;
			int done = 0;
			try
			{
				foreach (Light l in others)
				{
					l.enabled = false;
				}

				GameObject Make(string name)
				{
					GameObject go = new GameObject(name);
					SceneManager.MoveGameObjectToScene(go, scene);
					return go;
				}

				if (night)
				{
					RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
					RenderSettings.ambientLight = new Color(0.03f, 0.04f, 0.07f);
				}
				else
				{
					Light sun = Make("Sun").AddComponent<Light>();
					sun.type = LightType.Directional;
					sun.shadows = LightShadows.Soft;
					sun.transform.rotation = Quaternion.Euler(40, 30, 0);
				}

				Mesh ground = new Mesh { name = "Sheet ground" };
				meshes.Add(ground);
				Color grass = night ? new Color(0.2f, 0.28f, 0.16f) : new Color(0.46f, 0.60f, 0.30f);
				const float g = 300;
				ground.vertices = new[] { new Vector3(-g, 0, -g), new Vector3(-g, 0, g), new Vector3(g, 0, g), new Vector3(g, 0, -g) };
				ground.normals = Enumerable.Repeat(Vector3.up, 4).ToArray();
				ground.colors = new[] { grass, grass, grass, grass };
				ground.triangles = new[] { 0, 1, 2, 0, 2, 3 };
				GameObject plane = Make("Ground");
				plane.transform.position = Far;
				plane.AddComponent<MeshFilter>().sharedMesh = ground;
				plane.AddComponent<MeshRenderer>().sharedMaterial = GeometryOutput.DefaultMaterial;

				Camera cam = Make("Camera").AddComponent<Camera>();
				cam.clearFlags = CameraClearFlags.SolidColor;
				cam.backgroundColor = night ? new Color(0.02f, 0.03f, 0.07f) : new Color(0.62f, 0.76f, 0.88f);
				cam.fieldOfView = 40;
				cam.farClipPlane = 2000;
				cam.scene = scene;
				RenderTexture rt = new RenderTexture(width, height, 24);
				cam.targetTexture = rt;
				Texture2D tile = new Texture2D(width, height, TextureFormat.RGB24, false);
				List<Material> materials = new List<Material> { null };

				GeometryGraph[] graphs = IndustryGraphs.Pieces.Select(p => AssetDatabase.LoadAssetAtPath<GeometryGraph>(global::GeometryNodes.GraphFolders.Resolve($"{IndustryGraphs.Folder}/{p.Name}.asset"))).ToArray();
				for (int i = start; i < Mathf.Min(graphs.Length, start + count); i++)
				{
					GeometryGraph graph = graphs[i];
					if (graph == null || (night && graph.name != "Lighthouse"))
					{
						continue;
					}

					for (int seed = 1; seed <= (night ? 1 : 2); seed++)
					{
						GameObject holder = Make(graph.name);
						try
						{
							GraphResult evaluated = graph.Evaluate(new Dictionary<string, object> { ["Seed"] = seed }, Matrix4x4.Translate(Far));
							GeometryOutput output = GeometryOutput.From(evaluated);
							foreach (GeometryOutput.MeshPart part in output.Meshes)
							{
								meshes.Add(part.Mesh);
							}

							holder.transform.position = Far;
							output.Build(holder.transform, materials, colliders: false);
							Renderer[] renderers = holder.GetComponentsInChildren<Renderer>();
							Bounds bounds = renderers[0].bounds;
							foreach (Renderer r in renderers)
							{
								bounds.Encapsulate(r.bounds);
							}

							float reach = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z, 1);
							Vector3 look = bounds.center;
							if (graph.name == "Lighthouse")
							{
								look.y = bounds.center.y * 0.9f;
							}

							cam.transform.position = look + new Vector3(0.55f, 0.35f, 1f).normalized * reach * 1.5f;
							cam.transform.LookAt(look);
							cam.Render();
							RenderTexture.active = rt;
							tile.ReadPixels(new Rect(0, 0, width, height), 0, 0);
							tile.Apply();
							RenderTexture.active = null;
							File.WriteAllBytes(Path.Combine(dir, $"{graph.name} {(night ? "night" : "seed " + seed)}.png"), tile.EncodeToPNG());
							done++;
						}
						finally
						{
							Object.DestroyImmediate(holder);
						}
					}
				}

				Object.DestroyImmediate(tile);
				cam.targetTexture = null;
				Object.DestroyImmediate(rt);
			}
			finally
			{
				RenderSettings.ambientMode = ambientMode;
				RenderSettings.ambientLight = ambient;
				RenderSettings.ambientSkyColor = flat;
				foreach (Mesh m in meshes)
				{
					Object.DestroyImmediate(m);
				}

				foreach (Light l in others)
				{
					if (l != null)
					{
						l.enabled = true;
					}
				}

				EditorSceneManager.CloseScene(scene, true);
			}

			return $"{done} tiles";
		}
	}
}
