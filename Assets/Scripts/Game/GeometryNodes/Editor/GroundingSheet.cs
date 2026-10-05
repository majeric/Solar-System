using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using GeometryNodes;

namespace Heliopause.GeometryNodes.Editor
{
	/// A contact sheet of buildings standing on a 12 degree slope, seen from low down on the downhill side so a
	/// floating foot would show (to-do gn-foundations-grounded), in a temporary additive scene far from everything with
	/// its own sun, camera and a tilted ground collider for Foundation, Doors and Settle on Ground to find; the open
	/// scenes' lights are off while it renders. Close-ups (a town house's windows, the village wind tower) follow.
	public static class GroundingSheet
	{
		private static readonly Vector3 Far = new(-26000, 0, 26000);
		private const float Slope = 12;

		public static string Render(string path, int tileWidth = 640, int tileHeight = 440)
		{
			Dictionary<string, GeometryGraph> homes = HomesGraphs.CreateAll();
			Dictionary<string, GeometryGraph> civic = CivicGraphs.CreateAll();
			Dictionary<string, GeometryGraph> town = TownGraphs.CreateAll();
			GeometryGraph village = VillageGraphs.CreateAll();
			Dictionary<string, GeometryGraph> kits = LandmarkGraphs.CreateAll();
			List<(string name, GeometryGraph graph, Vector2 plot, bool kit, bool close)> shots = new List<(string name, GeometryGraph graph, Vector2 plot, bool kit, bool close)>
			{
				("Villa", LandscapeGraphs.CityBuildingForTests("Villa"), new Vector2(16, 13), false, false),
				("Dome", LandscapeGraphs.CityBuildingForTests("Dome"), new Vector2(30, 28), false, false),
				("Terrace Row", homes["Terrace Row"], HomesGraphs.PlotSizes["Terrace Row"], false, false),
				("Barn", homes["Barn"], HomesGraphs.PlotSizes["Barn"], false, false),
				("Silo", homes["Silo"], HomesGraphs.PlotSizes["Silo"], false, false),
				("Lookout", civic["Lookout"], CivicGraphs.Plots["Lookout"], false, false),
				("Shop House", town["Shop House"], TownGraphs.Plots["Shop House"], false, false),
				("Corner House", town["Corner House"], TownGraphs.Plots["Corner House"], false, false),
				("Earth House", village, new Vector2(13, 10), false, false),
				("Weather Mast", kits["Weather Mast"], Vector2.zero, true, false),
				("Corner House", town["Corner House"], TownGraphs.Plots["Corner House"], false, true),
				("Earth House", village, new Vector2(13, 10), false, true),
			};
			List<Material> materials = new List<Material>
			{
				null,
				AssetDatabase.LoadAssetAtPath<Material>("Assets/GeometryNodes/Landscape/Terrain/Landscape Plants.mat"),
				AssetDatabase.LoadAssetAtPath<Material>("Assets/GeometryNodes/Landscape/Terrain/Landscape Earth.mat"),
			};
			Vector3 up = Quaternion.AngleAxis(Slope, new Vector3(0.5f, 0, -1).normalized) * Vector3.up;
			float GroundAt(float x, float z) => Far.y - (up.x * (x - Far.x) + up.z * (z - Far.z)) / up.y;
			Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
			List<Mesh> meshes = new List<Mesh>();
			List<Light> others = Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.enabled && l.gameObject.scene != scene).ToList();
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

				Light sun = Make("Sun").AddComponent<Light>();
				sun.type = LightType.Directional;
				sun.intensity = 1.0f;
				sun.shadows = LightShadows.Soft;
				sun.transform.rotation = Quaternion.Euler(40, 30, 0);

				// The tilted ground: a big quad on the slope, and a box collider under it
				Mesh ground = new Mesh { name = "Sheet slope" };
				meshes.Add(ground);
				Color grass = new Color(0.46f, 0.60f, 0.30f);
				const float g = 200;
				Quaternion turn = Quaternion.FromToRotation(Vector3.up, up);
				ground.vertices = new[] { new Vector3(-g, 0, -g), new Vector3(-g, 0, g), new Vector3(g, 0, g), new Vector3(g, 0, -g) }.Select(v => turn * v).ToArray();
				ground.normals = Enumerable.Repeat(up, 4).ToArray();
				ground.colors = new[] { grass, grass, grass, grass };
				ground.triangles = new[] { 0, 1, 2, 0, 2, 3 };
				GameObject plane = Make("Ground");
				plane.transform.position = Far;
				plane.AddComponent<MeshFilter>().sharedMesh = ground;
				plane.AddComponent<MeshRenderer>().sharedMaterial = GeometryOutput.DefaultMaterial;
				BoxCollider box = Make("Ground collider").AddComponent<BoxCollider>();
				box.size = new Vector3(2 * g, 1, 2 * g);
				box.transform.SetPositionAndRotation(Far - up * 0.5f, turn);
				Physics.SyncTransforms();

				Camera cam = Make("Camera").AddComponent<Camera>();
				cam.clearFlags = CameraClearFlags.SolidColor;
				cam.backgroundColor = new Color(0.62f, 0.76f, 0.88f);
				cam.fieldOfView = 40;
				cam.farClipPlane = 1000;
				cam.scene = scene;
				RenderTexture rt = new RenderTexture(tileWidth, tileHeight, 24);
				cam.targetTexture = rt;
				const int across = 4;
				int rows = (shots.Count + across - 1) / across;
				Texture2D sheet = new Texture2D(tileWidth * across, tileHeight * rows, TextureFormat.RGB24, false);
				// Downhill: the way the ground falls, in plan
				Vector3 downhill = new Vector3(up.x, 0, up.z).normalized;
				for (int i = 0; i < shots.Count; i++)
				{
					(string name, GeometryGraph graph, Vector2 plot, bool kit, bool close) = shots[i];
					Vector3 site = new Vector3(Far.x, GroundAt(Far.x, Far.z), Far.z);
					Dictionary<string, object> parameters = kit
						? new Dictionary<string, object> { ["Seed"] = 3, ["Site"] = site, ["Yaw"] = 0f }
						: new Dictionary<string, object>
						{
							["Region"] = CivicGraphs.Plot(site, plot.x, plot.y), ["Seed"] = 1,
							["Paths"] = CivicGraphs.PathLine(site + new Vector3(-80, 0, -plot.y / 2 - 2), site + new Vector3(80, 0, -plot.y / 2 - 2)),
						};
					GeometryOutput output = GeometryOutput.From(graph.Evaluate(parameters, Matrix4x4.identity));
					foreach (GeometryOutput.MeshPart part in output.Meshes)
					{
						meshes.Add(part.Mesh);
					}
					GameObject holder = Make(name);
					if (kit)
					{
						holder.transform.position = site;
					}
					output.Build(holder.transform, materials, colliders: false);
					Renderer[] renderers = holder.GetComponentsInChildren<Renderer>();
					Bounds bounds = renderers.Length > 0 ? renderers[0].bounds : new Bounds(site, Vector3.one);
					foreach (Renderer r in renderers)
					{
						bounds.Encapsulate(r.bounds);
					}
					float reach = bounds.extents.magnitude * (close ? 1.1f : 2.2f);
					// Low and from the downhill side (a little to one side, and from the front for the close-ups)
					Vector3 from = close ? new Vector3(0.35f, 0.25f, -1f).normalized : (downhill + new Vector3(0, 0.12f, 0) + Vector3.Cross(Vector3.up, downhill) * 0.4f).normalized;
					Vector3 look = close ? bounds.center + Vector3.up * bounds.extents.y * 0.3f : new Vector3(bounds.center.x, bounds.min.y + bounds.size.y * 0.3f, bounds.center.z);
					cam.transform.position = look + from * reach;
					cam.transform.LookAt(look);
					cam.Render();
					RenderTexture.active = rt;
					sheet.ReadPixels(new Rect(0, 0, tileWidth, tileHeight), (i % across) * tileWidth, (rows - 1 - i / across) * tileHeight);
					RenderTexture.active = null;
					Object.DestroyImmediate(holder);
				}

				sheet.Apply();
				Directory.CreateDirectory(Path.GetDirectoryName(path));
				File.WriteAllBytes(path, sheet.EncodeToPNG());
				Object.DestroyImmediate(sheet);
				cam.targetTexture = null;
				Object.DestroyImmediate(rt);
				return "ok " + path;
			}
			finally
			{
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
		}
	}
}
