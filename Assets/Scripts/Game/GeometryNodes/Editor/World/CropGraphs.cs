using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEditor.SceneManagement;
using Object = UnityEngine.Object;
using GeometryNodes;
using static Heliopause.GeometryNodes.Editor.CityGraphs;

namespace Heliopause.GeometryNodes.Editor
{
	/// The plants and crops the farm types need (Majeric, 2026-10-22: "I want you to use all of those trees. I want you
	/// to designate the type of farm."): bamboo, the date palm and a fan palm, vines on trellis, clipped tea, and a
	/// flooded rice terrace. Plants stand on y = 0 at their real size and take a Seed, colours and a Height; rows take
	/// a Curve (a default arc when none is given, as the boundary graphs do) and the paddy a Width and Depth. Foliage
	/// is on the landscape's dappled plant slot (1), wood and stems have alpha 0 so the dapple passes them by. Saved to
	/// Assets/GeometryNodes/World/Crops.
	public static class CropGraphs
	{
		public const string Folder = "Assets/GeometryNodes/World/Crops";

		public static readonly string[] Names =
		{
			"Bamboo Culm", "Bamboo Clump", "Bamboo Grove", "Date Palm", "Fan Palm", "Vineyard Row", "Tea Row", "Paddy Terrace", "Paddy Terraces",
		};

		/// A single plant's triangles at most (a clump or a palm; groves, rows and fields are priced per metre or per piece)
		public const int BudgetTrianglesPlant = 1500;

		/// A paddy terrace's triangles at most, bunds, water and rice together
		public const int BudgetTrianglesPaddy = 3500;

		/// A row's triangles per metre of run at most
		public const int BudgetTrianglesPerMetre = 70;

		private const int Dappled = 1;

		/// How much each terrace steps down, and the gap between one terrace's back and the next's front (m); the
		/// bunds' bank is this deep, so stacked terraces meet without a gap
		public const float RiserDrop = 1.0f;
		public const float TerraceGap = 1.4f;

		private static bool _save;

		[MenuItem("Tools/Geometry Nodes/Create Crop Graphs")]
		private static void Menu() => Debug.Log($"Made {CreateAll().Count} crop graphs in {Folder}");

		/// Makes (or remakes, keeping their asset ids) every crop graph; save false builds them in memory only
		public static Dictionary<string, GeometryGraph> CreateAll(bool save = true)
		{
			_save = save;
			if (save)
			{
				EnsureFolder(Folder);
			}
			Dictionary<string, GeometryGraph> all = new Dictionary<string, GeometryGraph>();
			GeometryGraph culm = Make(Folder, "Bamboo Culm", BambooCulm, save);
			all["Bamboo Culm"] = culm;
			all["Bamboo Clump"] = Make(Folder, "Bamboo Clump", b => BambooClump(b, culm), save);
			all["Bamboo Grove"] = Make(Folder, "Bamboo Grove", b => BambooGrove(b, culm), save);
			all["Date Palm"] = Make(Folder, "Date Palm", DatePalm, save);
			all["Fan Palm"] = Make(Folder, "Fan Palm", FanPalm, save);
			all["Vineyard Row"] = Make(Folder, "Vineyard Row", VineyardRow, save);
			all["Tea Row"] = Make(Folder, "Tea Row", TeaRow, save);
			GeometryGraph paddy = Make(Folder, "Paddy Terrace", PaddyTerrace, save);
			all["Paddy Terrace"] = paddy;
			all["Paddy Terraces"] = Make(Folder, "Paddy Terraces", b => PaddyTerraces(b, paddy), save);
			if (save)
			{
				AssetDatabase.SaveAssets();
			}
			return all;
		}

		public static GeometryGraph Load(string name) => AssetDatabase.LoadAssetAtPath<GeometryGraph>(global::GeometryNodes.GraphFolders.Resolve($"{Folder}/{name}.asset"));

		/// Renders each graph at two seeds into a contact sheet, the same way the other families do
		public static string RenderSheet(string path) => RenderKit(path, CreateAll(save: false), (_, seed) => new Dictionary<string, object> { ["Seed"] = seed });

		/// Each graph's triangle count and size at seed 1, one line each (for budgets and the contact sheet's captions)
		public static string Report(Dictionary<string, GeometryGraph> graphs = null)
		{
			graphs ??= CreateAll(save: false);
			System.Text.StringBuilder text = new System.Text.StringBuilder();
			foreach (KeyValuePair<string, GeometryGraph> g in graphs)
			{
				GraphResult r = g.Value.Evaluate(new Dictionary<string, object> { ["Seed"] = 1 });
				MeshData m = r.Geometry?.Mesh;
				int triangles = 0;
				for (int f = 0; f < (m?.FaceCount ?? 0); f++)
				{
					triangles += Mathf.Max(0, m.FaceSize[f] - 2);
				}

				Bounds box = m != null ? r.Geometry.Bounds() : new Bounds();
				text.AppendLine($"{g.Key}: {triangles} triangles, size {box.size.x:0.0} x {box.size.y:0.0} x {box.size.z:0.0}{(r.Ok ? "" : " ERRORS " + string.Join("; ", r.Errors))}");
			}

			return text.ToString();
		}

		/// Two views a contact sheet cannot give: paddy terraces stepping down a sloping hillside (from the downhill side
		/// and from the side) and a vineyard block of curved rows, the second from eye level. PNGs in dir, nothing saved.
		public static string RenderViews(string dir)
		{
			Directory.CreateDirectory(dir);
			Dictionary<string, GeometryGraph> graphs = CreateAll(save: false);
			Vector3 far = new Vector3(-31000, 0, 31000);
			Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
			List<Mesh> meshes = new List<Mesh>();
			List<Light> others = Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.enabled && l.gameObject.scene != scene).ToList();
			List<Material> materials = new List<Material>
			{
				null,
				AssetDatabase.LoadAssetAtPath<Material>("Assets/GeometryNodes/Landscape/Terrain/Landscape Plants.mat"),
				AssetDatabase.LoadAssetAtPath<Material>("Assets/GeometryNodes/Landscape/Terrain/Landscape Earth.mat"),
			};
			try
			{
				foreach (Light l in others)
				{
					l.enabled = false;
				}

				GameObject MakeObject(string name)
				{
					GameObject go = new GameObject(name);
					SceneManager.MoveGameObjectToScene(go, scene);
					return go;
				}

				Light sun = MakeObject("Sun").AddComponent<Light>();
				sun.type = LightType.Directional;
				sun.shadows = LightShadows.Soft;
				sun.transform.rotation = Quaternion.Euler(42, 215, 0);
				Camera cam = MakeObject("Camera").AddComponent<Camera>();
				cam.clearFlags = CameraClearFlags.SolidColor;
				cam.backgroundColor = new Color(0.62f, 0.76f, 0.88f);
				cam.fieldOfView = 40;
				cam.farClipPlane = 3000;
				cam.scene = scene;
				RenderTexture rt = new RenderTexture(1280, 800, 24);
				cam.targetTexture = rt;
				Texture2D tile = new Texture2D(1280, 800, TextureFormat.RGB24, false);

				void Ground(float slope, Vector3 origin)
				{
					Mesh ground = new Mesh { name = "View ground" };
					meshes.Add(ground);
					Color grass = new Color(0.50f, 0.62f, 0.32f);
					const float g = 200;
					ground.vertices = new[] { new Vector3(-g, g * slope, -g), new Vector3(-g, -g * slope, g), new Vector3(g, -g * slope, g), new Vector3(g, g * slope, -g) };
					ground.normals = Enumerable.Repeat(Vector3.up, 4).ToArray();
					ground.colors = new[] { grass, grass, grass, grass };
					ground.triangles = new[] { 0, 1, 2, 0, 2, 3 };
					GameObject plane = MakeObject("Ground");
					plane.transform.position = origin;
					plane.AddComponent<MeshFilter>().sharedMesh = ground;
					plane.AddComponent<MeshRenderer>().sharedMaterial = GeometryOutput.DefaultMaterial;
				}

				GameObject Place(string name, GeometryGraph graph, Dictionary<string, object> inputs, Vector3 at)
				{
					GeometryOutput output = GeometryOutput.From(graph.Evaluate(inputs, Matrix4x4.Translate(at)));
					foreach (GeometryOutput.MeshPart part in output.Meshes)
					{
						meshes.Add(part.Mesh);
					}

					GameObject holder = MakeObject(name);
					holder.transform.position = at;
					output.Build(holder.transform, materials, colliders: false);
					return holder;
				}

				void Shoot(string file, Vector3 eye, Vector3 target)
				{
					cam.transform.position = eye;
					cam.transform.LookAt(target);
					cam.Render();
					RenderTexture.active = rt;
					tile.ReadPixels(new Rect(0, 0, 1280, 800), 0, 0);
					tile.Apply();
					RenderTexture.active = null;
					File.WriteAllBytes(Path.Combine(dir, file), tile.EncodeToPNG());
				}

				// Terraces on a hillside falling 1 m in 9.4 m towards +z: the same fall as the stack's pitch
				Ground(1f / (8f + TerraceGap), far);
				Dictionary<string, object> steps = new Dictionary<string, object> { ["Seed"] = 3, ["Steps"] = 5, ["Width"] = 16f, ["Depth"] = 8f, ["Ripeness"] = 0.15f };
				Place("Terraces", graphs["Paddy Terraces"], steps, far);
				Vector3 mid = far + new Vector3(0, -2f, 19f);
				Shoot("paddy-terraces-from-below.png", mid + new Vector3(18, 9, 38), mid);
				Shoot("paddy-terraces-from-the-side.png", mid + new Vector3(-46, 14, 8), mid);
				Shoot("paddy-terraces-from-above.png", mid + new Vector3(10, 55, 16), mid);
				// A vineyard block: eight rows following a gentle bend, two rows of tea bushes beyond them
				Vector3 block = far + new Vector3(500, 0, 0);
				Ground(0f, block);
				for (int row = 0; row < 8; row++)
				{
					CurveData curve = new CurveData();
					List<Vector3> points = new List<Vector3>();
					for (int i = 0; i <= 10; i++)
					{
						float x = -24 + i * 4.8f;
						points.Add(new Vector3(x, 0, row * 2.4f + 3.5f * Mathf.Sin(x / 14f)));
					}

					curve.AddSpline(points, false);
					Place("Vineyard Row " + row, graphs["Vineyard Row"], new Dictionary<string, object> { ["Seed"] = row, ["Curve"] = new Geometry { Curves = curve } }, block);
				}

				for (int row = 0; row < 3; row++)
				{
					CurveData curve = new CurveData();
					List<Vector3> points = new List<Vector3>();
					for (int i = 0; i <= 10; i++)
					{
						float x = -24 + i * 4.8f;
						points.Add(new Vector3(x, 0, 30 + row * 1.9f + 3.5f * Mathf.Sin(x / 14f)));
					}

					curve.AddSpline(points, false);
					Place("Tea Row " + row, graphs["Tea Row"], new Dictionary<string, object> { ["Seed"] = row, ["Curve"] = new Geometry { Curves = curve } }, block);
				}

				Shoot("vineyard-block-aerial.png", block + new Vector3(-30, 24, -16), block + new Vector3(0, 0, 14));
				Shoot("vineyard-block-eye-level.png", block + new Vector3(-8, 1.7f, -4), block + new Vector3(8, 1.2f, 6));
				Shoot("vineyard-and-tea.png", block + new Vector3(30, 7, 12), block + new Vector3(0, 0.5f, 22));
				return "ok " + dir;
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

		// ------------------------------------------------------------------------------------------------------------
		// Small shared helpers

		/// A node's first output name (a colour mix's "Result", a Normal's vector)
		private static string First(GraphBuilder.NodeRef n) => NodeRegistry.Create(n.Data.type, n.Data).Outputs[0].Name;

		/// Geometry painted with a colour node's result
		private static GraphBuilder.NodeRef PaintWith(GraphBuilder b, GraphBuilder.NodeRef geometry, GraphBuilder.NodeRef colour) =>
			b.Node("Mesh/Set Color").From(geometry, Out(geometry), "Geometry").From(colour, First(colour), "Color");

		/// Points evenly round a tiny circle, one for each of count things to stand round a stem
		private static GraphBuilder.NodeRef RingPoints(GraphBuilder b, int count, float radius) =>
			b.Node("Curve/Curve to Points").Setting("Mode", "Count").Set("Count", count)
				.From(b.Node("Curve/Curve Circle").Set("Resolution", count).Set("Radius", radius), "Curve", "Curve");

		/// Where the points are on a filled disc of the Radius input, at least Distance Min apart
		private static GraphBuilder.NodeRef DiscPoints(GraphBuilder b, string radius, string spacing, float density)
		{
			GraphBuilder.NodeRef disc = b.Node("Curve/Fill Curve").From(b.Node("Curve/Curve Circle").Set("Resolution", 14).FromInput(radius, "Radius"), "Curve", "Curve");
			return b.Node("Point/Distribute Points on Faces").Setting("Mode", "Poisson Disk").From(disc, "Mesh", "Mesh")
				.FromInput(spacing, "Distance Min").Set("Density Max", density).FromInput("Seed", "Seed");
		}

		// ------------------------------------------------------------------------------------------------------------
		// Bamboo

		/// One culm at unit height (so a clump scales it by the height it wants): a tapered stem swelling at its nodes
		/// and, over its top third, drooping sprays of narrow leaves
		private static void BambooCulm(GraphBuilder b)
		{
			Seed(b);
			Colour(b, new Color(0.40f, 0.62f, 0.18f), "the leaves");
			Param(b, "Culm Colour", ValueKind.Color, new Color(0.58f, 0.66f, 0.28f, 0f), "The stems' colour");
			b.Output(Join(b, Part(b, "Stem", BambooStem), Part(b, "Leaf Sprays", BambooSprays)), "Geometry");
		}

		/// The stem: nine points up a unit line, each a little thinner than the one below, every other one a swollen
		/// node, swept as a five-sided tube
		private static GraphBuilder.NodeRef BambooStem(GraphBuilder b)
		{
			GraphBuilder.NodeRef line = b.Node("Curve/Curve Line").Set("Start", Vector3.zero).Set("End", Vector3.up).Set("Resolution", 9);
			F taper = Math(b, "Multiply Add", Index(b), -0.056f, 1f);
			F node = Math(b, "Multiply Add", Math(b, "Modulo", Index(b), 2f), -0.4f, 1.4f);
			F radius = Math(b, "Multiply", Math(b, "Multiply", taper, node), 0.0055f);
			GraphBuilder.NodeRef sized = b.Node("Curve/Set Curve Radius").From(line, "Curve", "Curve");
			radius.To(sized, "Radius");
			GraphBuilder.NodeRef profile = b.Node("Curve/Curve Circle").Setting("Plane", "XY").Set("Resolution", 5).Set("Radius", 1f);
			return Paint(b, Sweep(b, sized, profile), "Culm Colour").Label("A culm");
		}

		/// Three sprays up the top third, each two long leaf blades fanned apart and drooping, turned a golden angle
		/// from the last so they do not stack
		private static GraphBuilder.NodeRef BambooSprays(GraphBuilder b)
		{
			GraphBuilder.NodeRef line = b.Node("Curve/Curve Line").Set("Start", new Vector3(0, 0.6f, 0)).Set("End", new Vector3(0, 0.97f, 0)).Set("Resolution", 3);
			GraphBuilder.NodeRef points = b.Node("Curve/Curve to Points").Setting("Mode", "Count").Set("Count", 3).From(line, "Curve", "Curve");
			GraphBuilder.NodeRef Blade(float yaw) => Move(b, Move(b, Ico(b, 1f, 0), new Vector3(0, 0, 0.075f), new Vector3(0.02f, 0.006f, 0.085f)), Vector3.zero, null, new Vector3(0, yaw, 0));
			GraphBuilder.NodeRef spray = Slot(b, Paint(b, Join(b, Blade(-26).Label("Blade"), Blade(26).Label("Blade")), "Colour"), Dappled).Label("A spray");
			F droop = Rand(b, 30f, 55f, 3);
			F yaw = Math(b, "Multiply", Index(b), 137.5f);
			return Realize(b, Instance(b, points, "Points", spray, Vec(b, droop, yaw, null)).Label("Sprays up the culm"));
		}

		/// A clump: culms standing a spacing apart inside a disc, each leaning a little, at its own height
		private static void BambooClump(GraphBuilder b, GeometryGraph culm)
		{
			Seed(b);
			Colour(b, new Color(0.40f, 0.62f, 0.18f), "the leaves");
			Param(b, "Culm Colour", ValueKind.Color, new Color(0.58f, 0.66f, 0.28f, 0f), "The stems' colour");
			Param(b, "Height", ValueKind.Float, 8f, "How tall the culms stand (m)", 3, 14, true);
			Param(b, "Radius", ValueKind.Float, 1.3f, "How wide the clump spreads (m)", 0.6f, 3, true);
			Param(b, "Culm Spacing", ValueKind.Float, 0.85f, "The least distance between culms (m)", 0.4f, 2, true);
			b.Output(BambooStand(b, culm), "Geometry");
		}

		/// A grove: the same culms scattered over a wider disc and closer together, with no clump boundary
		private static void BambooGrove(GraphBuilder b, GeometryGraph culm)
		{
			Seed(b);
			Colour(b, new Color(0.40f, 0.62f, 0.18f), "the leaves");
			Param(b, "Culm Colour", ValueKind.Color, new Color(0.58f, 0.66f, 0.28f, 0f), "The stems' colour");
			Param(b, "Height", ValueKind.Float, 9f, "How tall the culms stand (m)", 3, 14, true);
			Param(b, "Radius", ValueKind.Float, 6f, "How wide the grove spreads (m)", 2, 30, true);
			Param(b, "Culm Spacing", ValueKind.Float, 1.1f, "The least distance between culms (m)", 0.5f, 3, true);
			b.Output(BambooStand(b, culm), "Geometry");
		}

		/// Culms instanced over a disc: leaning up to five degrees, turned at random, 0.75 to 1.15 of the height
		private static GraphBuilder.NodeRef BambooStand(GraphBuilder b, GeometryGraph culm)
		{
			GraphBuilder.NodeRef points = DiscPoints(b, "Radius", "Culm Spacing", 8f).Label("Where the culms stand");
			GraphBuilder.NodeRef one = Group(b, culm, "A culm").FromInput("Seed", "Seed").FromInput("Colour", "Colour").FromInput("Culm Colour", "Culm Colour");
			F size = Math(b, "Multiply", Rand(b, 0.75f, 1.15f, 4), "Height");
			F lean = Vec(b, Rand(b, -5f, 5f, 5), Rand(b, 0f, 360f, 6), Rand(b, -5f, 5f, 7));
			return Realize(b, Instance(b, points, "Points", one, lean, Vec(b, size, size, size)).Label("The culms"));
		}

		// ------------------------------------------------------------------------------------------------------------
		// Palms

		/// A date palm: a tall ringed trunk, a heavy crown of long stiff-arched fronds in three tiers, and hanging
		/// bunches of orange dates under it. Built at unit height and scaled by Height.
		private static void DatePalm(GraphBuilder b)
		{
			Seed(b);
			Colour(b, new Color(0.34f, 0.50f, 0.22f), "the fronds");
			Param(b, "Fruit Colour", ValueKind.Color, new Color(0.82f, 0.44f, 0.10f), "The date bunches' colour");
			Param(b, "Trunk Colour", ValueKind.Color, new Color(0.46f, 0.36f, 0.26f, 0f), "The trunk's colour");
			Param(b, "Height", ValueKind.Float, 12f, "How tall it stands (m)", 4, 22, true);
			GraphBuilder.NodeRef whole = Join(b, Part(b, "Trunk", bb => PalmTrunk(bb, 0.9f, 0.018f, 7)),
				Part(b, "Upright Fronds", bb => Fronds(bb, 8, new Vector3(0.04f, 0.19f, 0), new Vector3(0.20f, 0.23f, 0), 0.045f, 0f, 0.9f, 11)),
				Part(b, "Arching Fronds", bb => Fronds(bb, 10, new Vector3(0.12f, 0.15f, 0), new Vector3(0.29f, 0.09f, 0), 0.05f, 18f, 0.9f, 12)),
				Part(b, "Hanging Fronds", bb => Fronds(bb, 8, new Vector3(0.15f, 0.08f, 0), new Vector3(0.26f, -0.12f, 0), 0.05f, 9f, 0.9f, 13)),
				Part(b, "Crown and Dates", CrownAndDates));
			b.Output(Place(b, whole, null, null, Vec(b, "Height", "Height", "Height")).Label("Scaled to its height"), "Geometry");
		}

		/// A fan palm: a shorter, plainer trunk and a ball of round pleated fans on stalks
		private static void FanPalm(GraphBuilder b)
		{
			Seed(b);
			Colour(b, new Color(0.30f, 0.52f, 0.22f), "the fans");
			Param(b, "Trunk Colour", ValueKind.Color, new Color(0.52f, 0.44f, 0.34f, 0f), "The trunk's colour");
			Param(b, "Height", ValueKind.Float, 6f, "How tall it stands (m)", 2, 14, true);
			GraphBuilder.NodeRef whole = Join(b, Part(b, "Trunk", bb => PalmTrunk(bb, 0.72f, 0.03f, 6)), Part(b, "Fans", Fans));
			b.Output(Place(b, whole, null, null, Vec(b, "Height", "Height", "Height")).Label("Scaled to its height"), "Geometry");
		}

		/// How far the crown leans from the vertical (unit heights): the same for every part of one palm
		private static F PalmLean(GraphBuilder b) => Const(b, -0.05f, 0.05f, 3);

		/// A ringed trunk to the given top, bowed a little to the side, thick at the foot and every other point a leaf
		/// scar swelling
		private static GraphBuilder.NodeRef PalmTrunk(GraphBuilder b, float top, float thickness, int sides)
		{
			F lean = PalmLean(b);
			GraphBuilder.NodeRef bow = b.Node("Curve/Quadratic Bezier").Set("Resolution", 14).Set("Start", new Vector3(0, -0.03f, 0));
			Vec(b, Math(b, "Multiply", lean, 0.4f), top * 0.5f, null).To(bow, "Middle");
			Vec(b, lean, top, null).To(bow, "End");
			F taper = Math(b, "Multiply Add", Index(b), -0.028f, 1.4f);
			F scar = Math(b, "Multiply Add", Math(b, "Modulo", Index(b), 2f), 0.12f, 1f);
			GraphBuilder.NodeRef sized = b.Node("Curve/Set Curve Radius").From(bow, "Curve", "Curve");
			Math(b, "Multiply", Math(b, "Multiply", taper, scar), thickness).To(sized, "Radius");
			GraphBuilder.NodeRef profile = b.Node("Curve/Curve Circle").Setting("Plane", "XY").Set("Resolution", sides).Set("Radius", 1f);
			return Paint(b, Sweep(b, sized, profile), "Trunk Colour").Label("The trunk");
		}

		/// A ring of feather fronds round the trunk's top: each a bowed stalk with leaflets either side, turned evenly
		/// round with a little scatter
		private static GraphBuilder.NodeRef Fronds(GraphBuilder b, int count, Vector3 middle, Vector3 end, float width, float turn, float topY, int salt)
		{
			F lean = PalmLean(b);
			GraphBuilder.NodeRef stalk = b.Node("Curve/Quadratic Bezier").Set("Resolution", 8).Set("Start", Vector3.zero).Set("Middle", middle).Set("End", end);
			GraphBuilder.NodeRef frond = Slot(b, b.Node("Plant/Leaflets").From(stalk, "Curve", "Curve").Set("Width", width).Set("Hang", 0.5f)
				.FromInput("Seed", "Seed").FromInput("Colour", "Colour"), Dappled).Label("A frond");
			F yaw = Math(b, "Add", Math(b, "Add", Math(b, "Multiply", Index(b), 360f / count), turn), Rand(b, -10f, 10f, salt));
			GraphBuilder.NodeRef ring = Realize(b, Instance(b, RingPoints(b, count, 0.01f), "Points", frond, Vec(b, Rand(b, -5f, 5f, salt + 1), yaw, null)).Label("The fronds"));
			return Place(b, ring, Vec(b, lean, topY, null));
		}

		/// The boss the fronds grow from, and five bunches of dates hanging under it
		private static GraphBuilder.NodeRef CrownAndDates(GraphBuilder b)
		{
			F lean = PalmLean(b);
			GraphBuilder.NodeRef boss = Place(b, Paint(b, Ico(b, 1f, 0), "Trunk Colour"), Vec(b, lean, 0.9f, null), null, new Vector3(0.028f, 0.03f, 0.028f)).Label("Boss");
			GraphBuilder.NodeRef date = Paint(b, Move(b, Ico(b, 1f, 0), new Vector3(0, -0.03f, 0), new Vector3(0.011f, 0.032f, 0.011f)), "Fruit Colour").Label("A bunch");
			GraphBuilder.NodeRef bunches = Realize(b, Instance(b, RingPoints(b, 5, 0.025f), "Points", date, Vec(b, null, Math(b, "Multiply", Index(b), 72f), null)).Label("The bunches"));
			return Join(b, boss, Place(b, bunches, Vec(b, lean, 0.885f, null)));
		}

		/// Fourteen fans on stalks, rising and falling round the top of the trunk
		private static GraphBuilder.NodeRef Fans(GraphBuilder b)
		{
			F lean = PalmLean(b);
			GraphBuilder.NodeRef stalk = Paint(b, Move(b, Box(b, Vector3.one), new Vector3(0, 0, 0.07f), new Vector3(0.012f, 0.012f, 0.14f)), "Trunk Colour");
			GraphBuilder.NodeRef fan = Slot(b, Paint(b, Move(b, Frustum(b, 7, 1f, 0f, 1f), new Vector3(0, 0, 0.15f), new Vector3(0.105f, 0.05f, 0.105f)), "Colour"), Dappled);
			GraphBuilder.NodeRef leaf = Join(b, stalk, fan).Label("A fan on its stalk");
			F yaw = Math(b, "Add", Math(b, "Multiply", Index(b), 360f / 14), Rand(b, -12f, 12f, 21));
			GraphBuilder.NodeRef ring = Realize(b, Instance(b, RingPoints(b, 14, 0.01f), "Points", leaf, Vec(b, Rand(b, -62f, 4f, 22), yaw, null)).Label("The fans"));
			return Place(b, ring, Vec(b, lean, 0.72f, null));
		}

		// ------------------------------------------------------------------------------------------------------------
		// Rows

		/// A vineyard row along its Curve: a post every Post Spacing with two wires, a vine every Vine Spacing with
		/// its bunches hanging, and a trained curtain of leaf swept along the wires with the fruiting zone clear below
		private static void VineyardRow(GraphBuilder b)
		{
			Param(b, "Curve", ValueKind.Geometry, null, "The line the row follows (a default curve when none)");
			Param(b, "Height", ValueKind.Float, 1.75f, "How high the canopy reaches (m)", 1.2f, 2.4f, true);
			Param(b, "Post Spacing", ValueKind.Float, 5f, "A post every so many metres", 2, 10, true);
			Param(b, "Vine Spacing", ValueKind.Float, 1.6f, "A vine every so many metres", 0.8f, 3, true);
			Colour(b, new Color(0.38f, 0.56f, 0.18f), "the vine leaves");
			Param(b, "Grape Colour", ValueKind.Color, new Color(0.30f, 0.12f, 0.38f), "The grapes' colour");
			Seed(b);
			b.Output(Join(b, Part(b, "Posts", Posts), Part(b, "Wires", Wires), Part(b, "Canopy", Canopy), Part(b, "Vines", Vines)), "Geometry");
		}

		private static GraphBuilder.NodeRef Resampled(GraphBuilder b, float length) =>
			b.Node("Curve/Resample Curve").Setting("Mode", "Length").Set("Length", length).From(CurveIn(b, DefaultArc(b, 9, 1.2f)), "Output", "Curve");

		private static GraphBuilder.NodeRef EveryMetres(GraphBuilder b, GraphBuilder.NodeRef curve, string spacing)
		{
			GraphBuilder.NodeRef gap = b.Node("Utility/Math").Setting("Operation", "Maximum").FromInput(spacing, "A").Set("B", 0.5f);
			return b.Node("Curve/Curve to Points").Setting("Mode", "Length").From(curve, Out(curve), "Curve").From(gap, "Value", "Length");
		}

		private static GraphBuilder.NodeRef Posts(GraphBuilder b)
		{
			GraphBuilder.NodeRef post = Paint(b, Move(b, Box(b, Vector3.one), new Vector3(0, 0.8f, 0), new Vector3(0.07f, 1.8f, 0.07f)), new Color(0.46f, 0.34f, 0.22f, 0f)).Label("A post");
			GraphBuilder.NodeRef points = EveryMetres(b, CurveIn(b, DefaultArc(b, 9, 1.2f)), "Post Spacing");
			return Realize(b, Instance(b, points, "Points", post, Vec(b, null, null, null)).Label("Posts along the row"));
		}

		private static GraphBuilder.NodeRef Wires(GraphBuilder b)
		{
			GraphBuilder.NodeRef curve = Resampled(b, 2f);
			GraphBuilder.NodeRef wire = Rect(b, -0.008f, 0.008f, -0.008f, 0.008f);
			return Paint(b, Join(b, Sweep(b, Move(b, curve, new Vector3(0, 0.8f, 0)), wire).Label("Lower wire"), Sweep(b, Move(b, curve, new Vector3(0, 1.4f, 0)), wire).Label("Upper wire")),
				new Color(0.34f, 0.35f, 0.37f, 0f));
		}

		/// The leaf curtain: a section with the fruiting zone clear below it, swelling and thinning a little along the row
		private static GraphBuilder.NodeRef Canopy(GraphBuilder b)
		{
			GraphBuilder.NodeRef curve = b.Node("Curve/Set Curve Radius").From(Resampled(b, 0.9f), "Curve", "Curve");
			Rand(b, 0.82f, 1.12f, 5).To(curve, "Radius");
			GraphBuilder.NodeRef section = Place(b, Profile(b, new Vector2[] { new(-0.17f, 0.85f), new(-0.30f, 1.15f), new(-0.25f, 1.75f), new(0.25f, 1.75f), new(0.30f, 1.15f), new(0.17f, 0.85f) }, 0),
				null, null, Vec(b, 1f, Math(b, "Multiply", "Height", 1f / 1.75f), 1f));
			return Slot(b, Paint(b, Sweep(b, curve, section), "Colour"), Dappled).Label("The leaf curtain");
		}

		private static GraphBuilder.NodeRef Vines(GraphBuilder b)
		{
			GraphBuilder.NodeRef stem = Paint(b, Move(b, Cyl(b, 5, 0.03f, 0.9f), new Vector3(0, 0.45f, 0)), new Color(0.30f, 0.22f, 0.15f, 0f)).Label("A stem");
			GraphBuilder.NodeRef Bunch(float x) => Paint(b, Move(b, Ico(b, 1f, 0), new Vector3(x, 0.72f, 0), new Vector3(0.06f, 0.14f, 0.06f)), "Grape Colour").Label("A bunch");
			GraphBuilder.NodeRef vine = Join(b, stem, Bunch(0.13f), Bunch(-0.13f)).Label("A vine");
			GraphBuilder.NodeRef points = EveryMetres(b, CurveIn(b, DefaultArc(b, 9, 1.2f)), "Vine Spacing");
			return Realize(b, Instance(b, points, "Points", vine, Vec(b, null, Rand(b, 0f, 360f, 6), null)).Label("Vines along the row"));
		}

		/// A tea hedge along its Curve: clipped, flat-topped bushes in a continuous row, swelling and thinning a little
		/// from bush to bush, the young flush on top lighter than the leaf below. Contour rows are made of these.
		private static void TeaRow(GraphBuilder b)
		{
			Param(b, "Curve", ValueKind.Geometry, null, "The line the row follows (a default curve when none)");
			Param(b, "Width", ValueKind.Float, 1.1f, "How wide the table is (m)", 0.6f, 1.8f, true);
			Param(b, "Height", ValueKind.Float, 0.85f, "How high it is clipped (m)", 0.5f, 1.3f, true);
			Colour(b, new Color(0.18f, 0.40f, 0.17f), "the leaf");
			Param(b, "Flush Colour", ValueKind.Color, new Color(0.52f, 0.68f, 0.24f), "The new growth on top");
			Seed(b);
			b.Output(Part(b, "Tea Bushes", TeaBushes), "Geometry");
		}

		private static GraphBuilder.NodeRef TeaBushes(GraphBuilder b)
		{
			GraphBuilder.NodeRef curve = b.Node("Curve/Set Curve Radius").From(Resampled(b, 0.9f), "Curve", "Curve");
			Rand(b, 0.88f, 1.1f, 5).To(curve, "Radius");
			// A rounded table with a flat top, the foot a little below the ground
			Vector2[] pts = { new(-0.5f, -0.15f), new(-0.5f, 0.55f), new(-0.4f, 0.8f), new(-0.2f, 0.95f), new(0.2f, 0.95f), new(0.4f, 0.8f), new(0.5f, 0.55f), new(0.5f, -0.15f) };
			GraphBuilder.NodeRef section = Place(b, Profile(b, pts, 0), null, null, Vec(b, "Width", "Height", 1f));
			GraphBuilder.NodeRef swept = Paint(b, Sweep(b, curve, section), "Colour");
			GraphBuilder.NodeRef normal = b.Node("Input/Normal");
			GraphBuilder.NodeRef up = b.Node("Utility/Separate XYZ").From(normal, First(normal), "Vector");
			GraphBuilder.NodeRef onTop = b.Node("Utility/Compare").Setting("Operation", "Greater Than").From(up, "Y", "A").Set("B", 0.5f).Label("Facing up");
			GraphBuilder.NodeRef flush = b.Node("Mesh/Set Color").From(swept, "Geometry", "Geometry").From(onTop, "Result", "Selection").FromInput("Flush Colour", "Color").Label("New growth");
			return Slot(b, flush, Dappled).Label("Clipped tea");
		}

		// ------------------------------------------------------------------------------------------------------------
		// Rice

		/// One flooded rice terrace, Width by Depth, its top at y = 0 and centred: a grassy earth bund round it with a
		/// bank dropping a metre below (the riser to the terrace under it), the soil, a sheet of water and rice in rows.
		/// Growth runs the rice from seedlings to full height, Ripeness from green to gold, Water Level from drained
		/// to flooded.
		private static void PaddyTerrace(GraphBuilder b)
		{
			Seed(b);
			Param(b, "Width", ValueKind.Float, 14f, "Along the contour (m)", 4, 40, true);
			Param(b, "Depth", ValueKind.Float, 8f, "Down the slope (m)", 3, 24, true);
			Param(b, "Growth", ValueKind.Float, 0.6f, "Seedlings (0) to full grown (1)", 0, 1, true);
			Param(b, "Ripeness", ValueKind.Float, 0f, "Green (0) to gold (1)", 0, 1, true);
			Param(b, "Water Level", ValueKind.Float, 0.14f, "How deep the water stands (m); 0 drains it", 0, 0.28f, true);
			Param(b, "Spacing", ValueKind.Float, 0.45f, "Between rice hills, and between rows (m)", 0.3f, 1, true);
			Colour(b, new Color(0.44f, 0.70f, 0.22f), "the young rice");
			Param(b, "Ripe Colour", ValueKind.Color, new Color(0.88f, 0.72f, 0.28f), "The ripe rice");
			Param(b, "Soil Colour", ValueKind.Color, new Color(0.42f, 0.30f, 0.20f), "The mud under the water");
			Param(b, "Water Colour", ValueKind.Color, new Color(0.42f, 0.62f, 0.66f), "The flood");
			Param(b, "Bund Colour", ValueKind.Color, new Color(0.40f, 0.55f, 0.24f), "The grassy bund and bank");
			b.Output(Join(b, Part(b, "Bund and Bank", Bund), Part(b, "Soil and Water", SoilAndWater), Part(b, "Rice", Rice)), "Geometry");
		}

		/// A closed outline round the terrace, inset by inset metres each way: a unit square scaled
		private static GraphBuilder.NodeRef Outline(GraphBuilder b, float inset)
		{
			GraphBuilder.NodeRef square = b.Node("Curve/Curve From Points").Setting("Cyclic", true).Set("Points", "-0.5,0,-0.5; 0.5,0,-0.5; 0.5,0,0.5; -0.5,0,0.5");
			return Place(b, square, null, null, Vec(b, Math(b, "Subtract", "Width", inset), 1f, Math(b, "Subtract", "Depth", inset)));
		}

		private static GraphBuilder.NodeRef Fill(GraphBuilder b, GraphBuilder.NodeRef curve) => b.Node("Curve/Fill Curve").From(curve, Out(curve), "Curve");

		private static GraphBuilder.NodeRef Bund(GraphBuilder b)
		{
			Vector2[] bank = { new(-0.7f, -RiserDrop), new(-0.28f, 0f), new(-0.18f, 0.3f), new(0.18f, 0.3f), new(0.28f, 0f), new(0.7f, -RiserDrop) };
			return Paint(b, Sweep(b, Outline(b, 0f), Profile(b, bank, 0)), "Bund Colour").Label("Bund and bank");
		}

		private static GraphBuilder.NodeRef SoilAndWater(GraphBuilder b)
		{
			GraphBuilder.NodeRef flat = Fill(b, Outline(b, 0.4f));
			GraphBuilder.NodeRef soil = Paint(b, flat, "Soil Colour").Label("Soil");
			GraphBuilder.NodeRef water = Paint(b, Place(b, Fill(b, Outline(b, 0.4f)), Vec(b, null, Math(b, "Maximum", "Water Level", 0.03f), null)), "Water Colour").Label("Water");
			return Join(b, soil, water);
		}

		/// Rice hills on a grid, a Spacing apart, each a small leaning sheaf, sized by Growth and gold by Ripeness
		private static GraphBuilder.NodeRef Rice(GraphBuilder b)
		{
			F sizeX = Math(b, "Subtract", "Width", 1.2f);
			F sizeZ = Math(b, "Subtract", "Depth", 1.2f);
			GraphBuilder.NodeRef grid = b.Node("Mesh/Grid");
			sizeX.To(grid, "Size X");
			sizeZ.To(grid, "Size Y");
			new F(Floor(b, Math(b, "Add", Math(b, "Divide", sizeX, "Spacing"), 1f)), "Integer").To(grid, "Vertices X");
			new F(Floor(b, Math(b, "Add", Math(b, "Divide", sizeZ, "Spacing"), 1f)), "Integer").To(grid, "Vertices Y");
			GraphBuilder.NodeRef points = b.Node("Mesh/Mesh to Points").Setting("Mode", "Vertices").From(grid, "Mesh", "Mesh");
			// The hill's colour: young green mixed towards ripe gold by Ripeness
			GraphBuilder.NodeRef gold = b.Node("Utility/Mix").Setting("Type", "Color").FromInput("Colour", "A").FromInput("Ripe Colour", "B").FromInput("Ripeness", "Factor");
			GraphBuilder.NodeRef hill = Slot(b, PaintWith(b, Move(b, Frustum(b, 5, 0.15f, 0f, 1f, false), new Vector3(0, 0.5f, 0)), gold), Dappled).Label("A rice hill");
			F spread = Math(b, "Multiply", Math(b, "Multiply Add", "Growth", 0.9f, 0.7f), Rand(b, 0.85f, 1.15f, 8));
			F height = Math(b, "Multiply", Math(b, "Multiply Add", "Growth", 0.55f, 0.1f), Rand(b, 0.9f, 1.1f, 9));
			F lean = Vec(b, Rand(b, -8f, 8f, 10), Rand(b, 0f, 360f, 11), Rand(b, -8f, 8f, 12));
			return Realize(b, Instance(b, points, "Points", hill, lean, Vec(b, spread, height, spread)).Label("Rice in rows"));
		}

		/// Terraces stepping down a slope: Steps copies of a paddy, each a RiserDrop lower and a depth plus the bank
		/// further on, a little wider or narrower than the last. A view and a planner's template; a real hillside
		/// places the single terrace itself.
		private static void PaddyTerraces(GraphBuilder b, GeometryGraph paddy)
		{
			Seed(b);
			Param(b, "Steps", ValueKind.Int, 4, "How many terraces", 1, 12, true);
			Param(b, "Width", ValueKind.Float, 14f, "Along the contour (m)", 4, 40, true);
			Param(b, "Depth", ValueKind.Float, 8f, "Down the slope (m)", 3, 24, true);
			Param(b, "Growth", ValueKind.Float, 0.6f, "Seedlings (0) to full grown (1)", 0, 1, true);
			Param(b, "Ripeness", ValueKind.Float, 0f, "Green (0) to gold (1)", 0, 1, true);
			F run = Math(b, "Subtract", "Steps", 1f);
			GraphBuilder.NodeRef line = b.Node("Curve/Curve Line").Set("Start", Vector3.zero).FromInput("Steps", "Resolution");
			Vec(b, 0f, Math(b, "Multiply", run, -RiserDrop), Math(b, "Multiply", run, Math(b, "Add", "Depth", TerraceGap))).To(line, "End");
			GraphBuilder.NodeRef points = b.Node("Curve/Curve to Points").Setting("Mode", "Count").FromInput("Steps", "Count").From(line, "Curve", "Curve");
			GraphBuilder.NodeRef one = Group(b, paddy, "A terrace").FromInput("Seed", "Seed").FromInput("Width", "Width").FromInput("Depth", "Depth")
				.FromInput("Growth", "Growth").FromInput("Ripeness", "Ripeness");
			b.Output(Realize(b, Instance(b, points, "Points", one, Vec(b, null, null, null), Vec(b, Rand(b, 0.85f, 1.12f, 13), 1f, 1f)).Label("The terraces")), "Geometry");
		}
	}
}
