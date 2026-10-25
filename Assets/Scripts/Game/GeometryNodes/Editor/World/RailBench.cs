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
	/// A bench for the rail kit: a test line through a made-up valley, hill, headland and sea, the demo graph laid along
	/// it, and renders of each part and of the whole. Everything is built in a temporary additive scene far from the
	/// game and closed unsaved; nothing is left in the open scenes.
	public static class RailBench
	{
		private static readonly Vector3 Far = new(20000, 0, -20000);
		private const float SeaLevel = 0f, Plateau = 1.5f, SeabedDepth = -17f;

		/// The test line, a point every 2 m of its length: a gentle S in plan, level on the plateau, then diving off the
		/// headland. Local to the bench's origin.
		public static List<Vector3> TestLine(float length = 940)
		{
			List<Vector3> points = new List<Vector3>();
			Vector2 position = Vector2.zero;
			for (float s = 0; s <= length; s += 2f)
			{
				points.Add(new Vector3(position.x, TrackHeight(s), position.y));
				float heading = 0.20f * Mathf.Cos(s / 110f) * Mathf.Clamp01(1.5f - s / 700f);
				position += new Vector2(Mathf.Sin(heading), Mathf.Cos(heading)) * 2f;
			}
			return points;
		}

		/// The line's height at a distance along it: the plateau, then down to the seabed from the headland on
		public static float TrackHeight(float s)
		{
			float t = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(700, 810, s));
			return Mathf.Lerp(Plateau, SeabedDepth + 2.5f, t);
		}

		public static GeometryGraph Demo() => RailGraphs.CreateAll(save: false)["Rail Demo"];

		public static Geometry CurveGeometry(IList<Vector3> points)
		{
			CurveData curves = new CurveData();
			curves.AddSpline(new List<Vector3>(points), false);
			return new Geometry { Curves = curves };
		}

		/// A short S for the part sheets
		public static List<Vector3> PartLine(float length = 80, float y = 0)
		{
			List<Vector3> points = new List<Vector3>();
			for (float z = 0; z <= length; z += 2f)
			{
				points.Add(new Vector3(8f * Mathf.Sin(z / length * Mathf.PI * 1.5f), y, z));
			}
			return points;
		}

		/// Triangles per 100 m of each swept part (the difference between 300 m and 100 m of straight line, halved), and
		/// the totals of the fixed ones
		public static string Report(string unused = "")
		{
			Dictionary<string, GeometryGraph> graphs = RailGraphs.CreateAll(save: false);
			List<string> lines = new List<string>();
			List<Vector3> Straight(float length) => Enumerable.Range(0, Mathf.RoundToInt(length / 2f) + 1).Select(i => new Vector3(0, 0, i * 2f)).ToList();
			foreach (string name in new[] { "Rail Track", "Rail Viaduct", "Rail Bore", "Rail Glass Tunnel" })
			{
				int a = GeometryOutput.From(graphs[name].Evaluate(new Dictionary<string, object> { ["Curve"] = CurveGeometry(Straight(100)) })).Triangles;
				int b = GeometryOutput.From(graphs[name].Evaluate(new Dictionary<string, object> { ["Curve"] = CurveGeometry(Straight(300)) })).Triangles;
				lines.Add($"{name}: {(b - a) / 2} per 100 m");
			}
			foreach (string name in new[] { "Rail Mountain Portal", "Rail Shore Portal", "Rail Station", "Rail Train" })
			{
				lines.Add($"{name}: {GeometryOutput.From(graphs[name].Evaluate(new Dictionary<string, object> { ["Seed"] = 1 })).Triangles} in all");
			}
			string text = string.Join("; ", lines);
			File.WriteAllText("Temp/rail-report.txt", text);
			return text;
		}

		// ------------------------------------------------------------------------------------------------------------
		// Materials

		public static List<Material> Materials()
		{
			string landscape = "Assets/GeometryNodes/Landscape/Terrain";
			Material structure = AssetDatabase.LoadAssetAtPath<Material>($"{landscape}/Landscape Structure.mat");
			return new List<Material>
			{
				structure,
				AssetDatabase.LoadAssetAtPath<Material>($"{landscape}/Landscape Plants.mat"),
				AssetDatabase.LoadAssetAtPath<Material>($"{landscape}/Landscape Earth.mat"),
				RailGraphs.GlassMaterial(),
				RailGraphs.EmissiveMaterial("Rail Lamp", new Color(1f, 0.88f, 0.62f), 2.2f),
				RailGraphs.EmissiveMaterial("Rail Cyan Strip", new Color(0.25f, 0.85f, 0.95f), 2.2f),
			};
		}

		// ------------------------------------------------------------------------------------------------------------
		// The bench terrain

		private sealed class Land
		{
			public readonly List<Vector3> Line;
			public readonly float[] Stops;

			public Land(List<Vector3> line, float[] stops)
			{
				Line = line;
				Stops = stops;
			}

			/// The line's point at a length
			public Vector3 At(float s) => Line[Mathf.Clamp(Mathf.RoundToInt(s / 2f), 0, Line.Count - 1)];

			/// The length along the line nearest a plan position: lines run mostly in z, so search near z
			public float Nearest(float x, float z, out float distance)
			{
				int best = 0;
				float bestSquared = float.MaxValue;
				int start = Mathf.Clamp(Mathf.FloorToInt(z / 2f) - 40, 0, Line.Count - 1);
				int end = Mathf.Clamp(Mathf.FloorToInt(z / 2f) + 40, 0, Line.Count - 1);
				for (int i = start; i <= end; i++)
				{
					float d = (Line[i].x - x) * (Line[i].x - x) + (Line[i].z - z) * (Line[i].z - z);
					if (d < bestSquared)
					{
						bestSquared = d;
						best = i;
					}
				}
				distance = Mathf.Sqrt(bestSquared);
				return best * 2f;
			}

			private static float Bump(float s, float centre, float width) => Mathf.Exp(-Mathf.Pow((s - centre) / width, 2));

			/// Ground height at a plan position, by its place along the line
			public float Height(float x, float z, out Color colour)
			{
				float s = Nearest(x, z, out float lateral);
				float along = Mathf.Max(z, 0);
				float land = 1.1f;
				land -= 22f * Bump(along, At(335).z, 40f);
				land += 52f * Bump(along, At(515).z, 80f) * Mathf.Exp(-Mathf.Pow(x / 170f, 2));
				land += 11f * Bump(along, At(730).z, 38f) * Mathf.Exp(-Mathf.Pow(x / 90f, 2));
				float shore = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(At(760).z, At(810).z, z));
				float h = Mathf.Lerp(land, SeabedDepth, shore);
				// Cuttings into the hill and the headland: the ground is taken down to the track either side of each portal
				foreach ((float from, float to, bool entering) cut in new[] { (Stops[3] - 80, Stops[3], true), (Stops[4], Stops[4] + 80, false), (Stops[5] - 60, Stops[5], true) })
				{
					if (s >= cut.from - 12 && s <= cut.to + 12)
					{
						float far = cut.entering ? s - cut.from : cut.to - s;
						float edge = Mathf.Clamp01(far / 40f + 0.15f);
						float trench = Plateau - 0.4f + Mathf.Max(0, lateral - 7f) * 0.75f;
						h = Mathf.Min(h, Mathf.Lerp(h, trench, edge));
					}
				}

				float height = h;
				colour = height < SeaLevel + 0.4f ? new Color(0.78f, 0.72f, 0.52f)
					: height > 22f ? Color.Lerp(new Color(0.45f, 0.5f, 0.38f), new Color(0.56f, 0.55f, 0.5f), Mathf.InverseLerp(22, 50, height))
					: new Color(0.42f, 0.58f, 0.27f);
				return h;
			}
		}

		private static Mesh Terrain(Land land, out Mesh sea)
		{
			const float step = 4f, xHalf = 260f, z0 = -120f, z1 = 1000f;
			int nx = Mathf.RoundToInt(2 * xHalf / step) + 1, nz = Mathf.RoundToInt((z1 - z0) / step) + 1;
			Vector3[] vertices = new Vector3[nx * nz];
			Color[] colours = new Color[nx * nz];
			for (int j = 0; j < nz; j++)
			{
				for (int i = 0; i < nx; i++)
				{
					float x = -xHalf + i * step, z = z0 + j * step;
					float h = land.Height(x, z, out Color c);
					vertices[j * nx + i] = new Vector3(x, h, z);
					colours[j * nx + i] = c;
				}
			}

			List<int> triangles = new List<int>();
			for (int j = 0; j < nz - 1; j++)
			{
				for (int i = 0; i < nx - 1; i++)
				{
					int a = j * nx + i, b = a + 1, c = a + nx, d = c + 1;
					triangles.AddRange(new[] { a, c, d, a, d, b });
				}
			}

			Mesh mesh = new Mesh { name = "Bench terrain", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
			mesh.vertices = vertices;
			mesh.colors = colours;
			mesh.triangles = triangles.ToArray();
			mesh.RecalculateNormals();

			sea = new Mesh { name = "Bench sea" };
			Color water = new Color(0.10f, 0.38f, 0.58f, 0.62f);
			sea.vertices = new[] { new Vector3(-xHalf, SeaLevel, z0), new Vector3(-xHalf, SeaLevel, z1), new Vector3(xHalf, SeaLevel, z1), new Vector3(xHalf, SeaLevel, z0) };
			sea.colors = new[] { water, water, water, water };
			sea.normals = Enumerable.Repeat(Vector3.up, 4).ToArray();
			sea.triangles = new[] { 0, 1, 2, 0, 2, 3, 0, 2, 1, 0, 3, 2 };
			return mesh;
		}

		// ------------------------------------------------------------------------------------------------------------
		// Rendering

		private sealed class Stage
		{
			public Scene Scene;
			public Camera Camera;
			public RenderTexture Target;
			public readonly List<Mesh> Meshes = new();
			public readonly List<Light> Others = new();

			public GameObject Make(string name)
			{
				GameObject go = new GameObject(name);
				SceneManager.MoveGameObjectToScene(go, Scene);
				go.transform.position = Far;
				return go;
			}
		}

		private static Stage Open(int width, int height)
		{
			Stage stage = new Stage { Scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive) };
			stage.Others.AddRange(Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.enabled && l.gameObject.scene != stage.Scene));
			foreach (Light l in stage.Others)
			{
				l.enabled = false;
			}

			Light sun = stage.Make("Sun").AddComponent<Light>();
			sun.type = LightType.Directional;
			sun.intensity = 1.1f;
			sun.shadows = LightShadows.Soft;
			sun.transform.rotation = Quaternion.Euler(38, -35, 0);
			stage.Camera = stage.Make("Camera").AddComponent<Camera>();
			stage.Camera.clearFlags = CameraClearFlags.SolidColor;
			stage.Camera.backgroundColor = new Color(0.62f, 0.76f, 0.88f);
			stage.Camera.nearClipPlane = 0.1f;
			stage.Camera.farClipPlane = 3000;
			stage.Camera.scene = stage.Scene;
			stage.Target = new RenderTexture(width, height, 24);
			stage.Camera.targetTexture = stage.Target;
			return stage;
		}

		private static void Close(Stage stage)
		{
			stage.Camera.targetTexture = null;
			Object.DestroyImmediate(stage.Target);
			foreach (Mesh m in stage.Meshes)
			{
				Object.DestroyImmediate(m);
			}
			foreach (Light l in stage.Others)
			{
				if (l != null)
				{
					l.enabled = true;
				}
			}
			EditorSceneManager.CloseScene(stage.Scene, true);
		}

		private static void Shoot(Stage stage, string path, Vector3 from, Vector3 to, float fov)
		{
			stage.Camera.fieldOfView = fov;
			stage.Camera.transform.position = Far + from;
			stage.Camera.transform.rotation = Quaternion.LookRotation(to - from, Vector3.up);
			stage.Camera.Render();
			Texture2D picture = new Texture2D(stage.Target.width, stage.Target.height, TextureFormat.RGB24, false);
			RenderTexture.active = stage.Target;
			picture.ReadPixels(new Rect(0, 0, stage.Target.width, stage.Target.height), 0, 0);
			RenderTexture.active = null;
			picture.Apply();
			Directory.CreateDirectory(Path.GetDirectoryName(path));
			File.WriteAllBytes(path, picture.EncodeToPNG());
			Object.DestroyImmediate(picture);
		}

		/// Builds a graph's output at the bench origin, returning its holder
		private static GameObject Place(Stage stage, GeometryGraph graph, Dictionary<string, object> parameters, string name, List<Material> materials, bool colliders = false)
		{
			GeometryOutput output = GeometryOutput.From(graph.Evaluate(parameters, Matrix4x4.Translate(Far)));
			foreach (GeometryOutput.MeshPart part in output.Meshes)
			{
				stage.Meshes.Add(part.Mesh);
			}
			foreach ((string _, List<GeometryOutput.MeshPart> meshes) in output.Parts)
			{
				stage.Meshes.AddRange(meshes.Select(m => m.Mesh));
			}
			GameObject holder = stage.Make(name);
			output.Build(holder.transform, materials, colliders);
			return holder;
		}

		/// The whole demo, laid along the test line, and renders of it from the views listed below
		public static string RenderDemo(string directory)
		{
			List<Vector3> line = TestLine();
			Land land = new Land(line, RailGraphs.DemoStopLengths);
			Stage stage = Open(1600, 900);
			try
			{
				List<Material> materials = Materials();
				Mesh terrain = Terrain(land, out Mesh sea);
				stage.Meshes.Add(terrain);
				stage.Meshes.Add(sea);
				GameObject ground = stage.Make("Bench terrain");
				ground.AddComponent<MeshFilter>().sharedMesh = terrain;
				ground.AddComponent<MeshRenderer>().sharedMaterial = GeometryOutput.DefaultMaterial;
				ground.AddComponent<MeshCollider>().sharedMesh = terrain;
				GameObject water = stage.Make("Bench sea");
				water.AddComponent<MeshFilter>().sharedMesh = sea;
				water.AddComponent<MeshRenderer>().sharedMaterial = materials[RailGraphs.GlassSlot];
				Physics.SyncTransforms();

				Dictionary<string, object> parameters = new Dictionary<string, object> { ["Curve"] = CurveGeometry(line) };
				GameObject kit = Place(stage, RailGraphs.CreateAll(save: false)["Rail Demo"], parameters, "Rail Demo", materials);

				Vector3 Frame(float s, out Vector3 forward, out Vector3 right)
				{
					Vector3 p = land.At(s);
					forward = (land.At(s + 2) - land.At(Mathf.Max(0, s - 2))).normalized;
					right = Vector3.Cross(Vector3.up, forward).normalized;
					return p;
				}

				void View(string name, float s, Vector3 camera, Vector3 target, float fov)
				{
					Vector3 p = Frame(s, out Vector3 f, out Vector3 r);
					Vector3 World(Vector3 v) => p + r * v.x + Vector3.up * v.y + f * v.z;
					Shoot(stage, Path.Combine(directory, name + ".png"), World(camera), World(target), fov);
				}

				Shoot(stage, Path.Combine(directory, "demo_aerial_whole.png"), new Vector3(-420, 260, 470), new Vector3(0, -10, 450), 45);
				Shoot(stage, Path.Combine(directory, "demo_aerial_coast.png"), new Vector3(150, 120, 560), new Vector3(0, -8, 780), 55);
				View("demo_station_aerial", 55, new Vector3(34, 20, -42), new Vector3(2, 1, 4), 50);
				View("demo_station_eye", 55, new Vector3(6, 2.7f, -36), new Vector3(3, 2.4f, 12), 70);
				View("demo_track_masts", 190, new Vector3(13, 3.5f, -18), new Vector3(0, 2.5f, 22), 60);
				View("demo_viaduct_side", 335, new Vector3(95, 16, -20), new Vector3(0, -6, 0), 55);
				View("demo_viaduct_deck", 300, new Vector3(2.5f, 3.2f, -22), new Vector3(0, 2, 12), 65);
				View("demo_portal_in", 430, new Vector3(5, 3.4f, -40), new Vector3(0, 4.5f, 0), 50);
				View("demo_bore_inside", 520, new Vector3(0.6f, 1.9f, 0), new Vector3(0, 2.4f, 40), 75);
				View("demo_portal_out", 600, new Vector3(-5, 3.4f, 40), new Vector3(0, 4.5f, 0), 50);
				View("demo_shore_portal", 690, new Vector3(6, 3.6f, -40), new Vector3(0, 4, 0), 50);
				View("demo_glass_eye", 830, new Vector3(0.5f, 1.75f, 0), new Vector3(0.2f, 2.2f, 45), 80);
				View("demo_glass_eye_side", 860, new Vector3(1.8f, 1.7f, 0), new Vector3(-2.5f, 3f, 40), 80);
				View("demo_glass_aerial", 840, new Vector3(30, 52, -60), new Vector3(0, -8, 20), 55);
				Object.DestroyImmediate(kit);
				return "ok " + directory;
			}
			finally
			{
				Close(stage);
			}
		}

		/// Each part on its own over plain ground (a deep ravine for the viaduct), one image per part
		public static string RenderParts(string directory)
		{
			Stage stage = Open(1280, 760);
			try
			{
				List<Material> materials = Materials();
				Dictionary<string, GeometryGraph> graphs = RailGraphs.CreateAll(save: false);
				Mesh floor = new Mesh { name = "Part ground" };
				stage.Meshes.Add(floor);
				const float g = 400;
				floor.vertices = new[] { new Vector3(-g, 0, -g), new Vector3(-g, 0, g), new Vector3(g, 0, g), new Vector3(g, 0, -g) };
				floor.normals = Enumerable.Repeat(Vector3.up, 4).ToArray();
				Color grass = new Color(0.42f, 0.58f, 0.27f);
				floor.colors = new[] { grass, grass, grass, grass };
				floor.triangles = new[] { 0, 1, 2, 0, 2, 3 };
				GameObject plane = stage.Make("Part ground");
				plane.AddComponent<MeshFilter>().sharedMesh = floor;
				plane.AddComponent<MeshRenderer>().sharedMaterial = GeometryOutput.DefaultMaterial;
				BoxCollider box = plane.AddComponent<BoxCollider>();
				box.center = new Vector3(0, -0.5f, 0);
				box.size = new Vector3(2 * g, 1, 2 * g);
				Physics.SyncTransforms();

				Geometry line = CurveGeometry(PartLine(80, 0.3f));
				Geometry lineHigh = CurveGeometry(PartLine(96, 0.3f));
				foreach (string name in new[] { "Rail Track", "Rail Station", "Rail Train", "Rail Mountain Portal", "Rail Shore Portal", "Rail Viaduct", "Rail Bore", "Rail Glass Tunnel" })
				{
					Dictionary<string, object> parameters = new Dictionary<string, object> { ["Seed"] = 1 };
					if (name is "Rail Track" or "Rail Viaduct" or "Rail Bore" or "Rail Glass Tunnel")
					{
						parameters["Curve"] = name == "Rail Viaduct" ? lineHigh : line;
					}

					bool deep = name == "Rail Viaduct";
					if (deep)
					{
						plane.transform.position = Far + new Vector3(0, -16, 0);
						Physics.SyncTransforms();
					}
					else
					{
						plane.transform.position = Far;
						Physics.SyncTransforms();
					}

					GameObject holder = Place(stage, graphs[name], parameters, name, materials);
					Renderer[] renderers = holder.GetComponentsInChildren<Renderer>();
					Bounds bounds = renderers[0].bounds;
					foreach (Renderer r in renderers)
					{
						bounds.Encapsulate(r.bounds);
					}
					Vector3 centre = bounds.center - Far;
					float reach = bounds.extents.magnitude * 2.1f;
					Vector3 from;
					Vector3 to = centre;
					float fov = 40;
					if (name is "Rail Bore" or "Rail Glass Tunnel")
					{
						from = new Vector3(0.4f, 1.8f, -1f);
						to = new Vector3(0.1f, 2.3f, 40f);
						fov = 80;
					}
					else
					{
						from = centre + new Vector3(0.55f, 0.4f, -1f).normalized * reach;
					}

					Shoot(stage, Path.Combine(directory, "part_" + name.Replace("Rail ", "").Replace(' ', '_').ToLowerInvariant() + ".png"), from, to, fov);
					Object.DestroyImmediate(holder);
				}

				return "ok " + directory;
			}
			finally
			{
				Close(stage);
			}
		}
	}
}
