using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using GeometryNodes;

namespace Heliopause.GeometryNodes.Editor
{
	/// Renders of the walk-in train in daylight at the station, outside and inside, with the doors shut and open. Built
	/// in a temporary additive scene far from the game and closed unsaved.
	public static class TrainBench
	{
		private static readonly Vector3 Far = new(20000, 0, -20000);

		private static readonly (string Name, Vector3 From, Vector3 To, float Fov, float Open)[] Views =
		{
			("ext_front_three_quarter", new Vector3(-8, 2.6f, 42), new Vector3(0, 2.0f, 26), 55, 0),
			("ext_platform_shut", new Vector3(7.5f, 2.7f, -14), new Vector3(0, 2.0f, 6), 55, 0),
			("ext_platform_open", new Vector3(7.5f, 2.7f, -14), new Vector3(0, 2.0f, 6), 55, 1),
			("ext_aerial_roof", new Vector3(-17, 12, -46), new Vector3(0, 2, -10), 45, 0),
			("ext_nose", new Vector3(-6, 1.9f, 44), new Vector3(0, 1.8f, 31), 55, 0),
			("int_middle_car_down", new Vector3(0, 2.5f, -9.3f), new Vector3(0, 2.2f, 9), 75, 0),
			("int_through_gangway", new Vector3(0, 2.5f, 6.5f), new Vector3(0, 2.3f, 28), 70, 0),
			("int_cab", new Vector3(-0.9f, 2.5f, 27.9f), new Vector3(0.3f, 1.7f, 31.2f), 70, 0),
			("int_seat_bay", new Vector3(-0.4f, 2.4f, -1.6f), new Vector3(1.3f, 2.0f, 1.6f), 70, 0),
			("int_doorway_open", new Vector3(4.2f, 2.7f, 5.0f), new Vector3(0.6f, 2.0f, 3.6f), 65, 1),
		};

		public static string Render(string directory)
		{
			Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
			List<Light> others = Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.enabled && l.gameObject.scene != scene).ToList();
			foreach (Light l in others)
			{
				l.enabled = false;
			}

			List<Object> junk = new List<Object>();
			RenderTexture target = new RenderTexture(1280, 720, 24);
			try
			{
				GameObject Make(string name)
				{
					GameObject go = new GameObject(name);
					SceneManager.MoveGameObjectToScene(go, scene);
					go.transform.position = Far;
					return go;
				}

				Light sun = Make("Sun").AddComponent<Light>();
				sun.type = LightType.Directional;
				sun.intensity = 1.1f;
				sun.shadows = LightShadows.Soft;
				sun.transform.rotation = Quaternion.Euler(42, -35, 0);
				Camera camera = Make("Camera").AddComponent<Camera>();
				camera.clearFlags = CameraClearFlags.SolidColor;
				camera.backgroundColor = new Color(0.62f, 0.76f, 0.88f);
				camera.nearClipPlane = 0.05f;
				camera.farClipPlane = 600;
				camera.scene = scene;
				camera.targetTexture = target;

				List<Material> materials = RailBench.Materials();
				Dictionary<string, GeometryGraph> kit = RailGraphs.CreateAll(save: false);
				GeometryGraph train = TrainGraphs.Create(save: false);

				Mesh ground = new Mesh { name = "Train bench ground" };
				junk.Add(ground);
				const float g = 200;
				ground.vertices = new[] { new Vector3(-g, -0.55f, -g), new Vector3(-g, -0.55f, g), new Vector3(g, -0.55f, g), new Vector3(g, -0.55f, -g) };
				ground.normals = Enumerable.Repeat(Vector3.up, 4).ToArray();
				Color grass = new Color(0.42f, 0.58f, 0.27f);
				ground.colors = new[] { grass, grass, grass, grass };
				ground.triangles = new[] { 0, 1, 2, 0, 2, 3 };
				GameObject plane = Make("Ground");
				plane.AddComponent<MeshFilter>().sharedMesh = ground;
				plane.AddComponent<MeshRenderer>().sharedMaterial = GeometryOutput.DefaultMaterial;

				GameObject Build(GeometryGraph graph, Dictionary<string, object> parameters, string name)
				{
					GeometryOutput output = GeometryOutput.From(graph.Evaluate(parameters, Matrix4x4.Translate(Far)));
					foreach (GeometryOutput.MeshPart part in output.Meshes)
					{
						junk.Add(part.Mesh);
					}
					foreach ((string _, List<GeometryOutput.MeshPart> meshes) in output.Parts)
					{
						junk.AddRange(meshes.Select(m => m.Mesh));
					}
					foreach ((string _, List<GeometryOutput.MeshPart> meshes, GeometryGraph _) in output.Objects)
					{
						junk.AddRange(meshes.Select(m => m.Mesh));
					}
					GameObject holder = Make(name);
					output.Build(holder.transform, materials, false);
					return holder;
				}

				List<Vector3> line = Enumerable.Range(0, 61).Select(i => new Vector3(0, 0, -60 + i * 2f)).ToList();
				Build(kit["Rail Track"], new Dictionary<string, object> { ["Curve"] = RailBench.CurveGeometry(line) }, "Track");
				Build(kit["Rail Station"], new Dictionary<string, object> { ["Seed"] = 1 }, "Station");
				Directory.CreateDirectory(directory);
				foreach (IGrouping<float, (string Name, Vector3 From, Vector3 To, float Fov, float Open)> open in Views.GroupBy(v => v.Open))
				{
					GameObject holder = Build(train, new Dictionary<string, object> { ["Doors Open"] = open.Key }, "Walk-in train");
					foreach ((string name, Vector3 from, Vector3 to, float fov, float _) in open)
					{
						camera.fieldOfView = fov;
						camera.transform.position = Far + from;
						camera.transform.rotation = Quaternion.LookRotation(to - from, Vector3.up);
						camera.Render();
						Texture2D picture = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
						RenderTexture.active = target;
						picture.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
						RenderTexture.active = null;
						picture.Apply();
						File.WriteAllBytes(Path.Combine(directory, name + ".png"), picture.EncodeToPNG());
						Object.DestroyImmediate(picture);
					}
					Object.DestroyImmediate(holder);
				}

				return "ok " + directory;
			}
			finally
			{
				if (RenderTexture.active == target)
				{
					RenderTexture.active = null;
				}
				Object.DestroyImmediate(target);
				foreach (Object o in junk)
				{
					Object.DestroyImmediate(o);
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
