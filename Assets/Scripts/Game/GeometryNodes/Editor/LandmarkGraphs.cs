using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using GeometryNodes;
using GeometryNodes.Editor;

namespace Heliopause.GeometryNodes.Editor
{
	/// Humble Abode's landmarks as graphs, after LandmarkPosts, LandmarkRuins and the landing pads (art direction
	/// only): the stewardship posts' equipment kits (Weather Mast, Seed Station, Solar Flower Array), each standing on
	/// y = 0 at the origin, its front towards +Z and south towards -Z, for the landscape to set beside a post's house;
	/// the Landing Pad (its Path output a stub towards its place along +Z); and the ruins, a Ruin Site built round a
	/// point (Site, Yaw, Size, Seed) out of piece graphs (Ruin Foundation, Tower Stump, Colonnade), and Ruins, the
	/// same as a For Each Region body (Region, Seed, Paths). Saved to Assets/GeometryNodes/Landmarks.
	public static partial class LandmarkGraphs
	{
		public const string Folder = "Assets/GeometryNodes/Landmarks";

		// Fair Weather's and Humble Abode's flat colours (TownGrammar, LandmarkShapes, SettlementBuild)
		public static readonly Color White = new(0.97f, 0.97f, 0.96f);
		public static readonly Color WarmWhite = new(0.95f, 0.92f, 0.86f);
		public static readonly Color Concrete = new(0.74f, 0.73f, 0.70f);
		public static readonly Color Slate = new(0.36f, 0.38f, 0.42f);
		public static readonly Color Metal = new(0.66f, 0.68f, 0.70f);
		public static readonly Color Dark = new(0.20f, 0.21f, 0.23f);
		public static readonly Color Garden = new(0.40f, 0.63f, 0.29f);
		public static readonly Color Hedge = new(0.27f, 0.48f, 0.20f);
		public static readonly Color Panel = new(0.14f, 0.20f, 0.38f);
		public static readonly Color LightGlass = new(0.38f, 0.62f, 0.86f, 0);
		public static readonly Color DarkGlass = new(0.13f, 0.27f, 0.45f, 0);
		public static readonly Color BeaconGlass = new(1f, 0.25f, 0.2f, 0);
		public static readonly Color BeaconLight = new(1f, 0.1f, 0.05f);
		public static readonly Color PadWhite = new(0.93f, 0.92f, 0.88f);
		public static readonly Color PadBlue = new(0.22f, 0.42f, 0.70f);
		public static readonly Color PadGreening = new(0.81f, 0.83f, 0.73f);
		public static readonly Color PadLampGlass = new(0.85f, 0.95f, 1f, 0);
		public static readonly Color PadLight = new(0.72f, 0.9f, 1f);
		private static readonly Color[] Trays =
		{
			new(0.55f, 0.42f, 0.28f), new(0.47f, 0.60f, 0.30f), new(0.62f, 0.52f, 0.33f), new(0.38f, 0.52f, 0.26f),
		};

		/// Material slots: plain (white, metal, glass), dappled plants and moss, earthen stucco and stone
		public const int Plain = 0, Plants = 1, Stone = 2;

		/// The weather mast's height and the solar array's mast height and flower radius (m)
		public const float MastHeight = 22, FlowerMast = 8.5f, FlowerRadius = 7.92f;

		/// The landing pad's radius and its top over the ground (m)
		public const float PadRadius = 15, PadTop = 0.3f;

		private static GeometryGraph _head, _dome, _silo, _racks, _foundation, _tower, _colonnade, _site;

		[MenuItem("Tools/Geometry Nodes/Create Landmark Graphs")]
		private static void Menu() => CreateAll();

		/// Makes (or remakes, keeping their asset ids) the parts and the landmarks; returns the landmarks by name
		public static Dictionary<string, GeometryGraph> CreateAll()
		{
			Directory.CreateDirectory(Folder);
			_head = Save("Sunflower Head", SunflowerHead);
			Save("Solar Flower Stem", SolarFlowerStem);
			Save("Solar Flower Hub", SolarFlowerHub);
			Save("Solar Flower Petal", SolarFlowerPetal);
			Save("Solar Flower Truss", SolarFlowerTruss);
			_dome = Save("Greenhouse Dome", GreenhouseDome);
			_silo = Save("Seed Silo", SeedSilo);
			_racks = Save("Seed Racks", SeedRacks);
			_foundation = Save("Ruin Foundation", RuinFoundation);
			_tower = Save("Tower Stump", TowerStump);
			_colonnade = Save("Colonnade", Colonnade);
			Dictionary<string, GeometryGraph> all = new Dictionary<string, GeometryGraph>
			{
				["Weather Mast"] = Save("Weather Mast", WeatherMast),
				["Seed Station"] = Save("Seed Station", SeedStation),
				["Solar Flower Array"] = Save("Solar Flower Array", SolarFlowerArray),
				["Landing Pad"] = Save("Landing Pad", LandingPad),
			};
			_site = all["Ruin Site"] = Save("Ruin Site", RuinSite);
			all["Ruins"] = Save("Ruins", Ruins);
			AssetDatabase.SaveAssets();
			return all;
		}

		/// The saved landmarks by name, made first if they aren't there yet
		public static Dictionary<string, GeometryGraph> Load()
		{
			string[] names = new[] { "Weather Mast", "Seed Station", "Solar Flower Array", "Landing Pad", "Ruin Site", "Ruins" };
			Dictionary<string, GeometryGraph> all = names.ToDictionary(n => n, n => AssetDatabase.LoadAssetAtPath<GeometryGraph>(global::GeometryNodes.GraphFolders.Resolve($"{Folder}/{n}.asset")));
			return all.Values.Any(g => g == null) ? CreateAll() : all;
		}

		// ---- the weather mast

		/// A 22 m guyed lattice mast on a concrete plinth: three pairs of guys to sunk anchors 12 m out; on the tip a
		/// pole and a crossarm with an anemometer at one end and a wind vane at the other, and the red aviation beacon
		/// (a glass fitting and a real red light); a sensor box out on a boom halfway up, a small panel to the south
		/// low down; a louvred screen on legs and a rain gauge on the ground beside it. Seed: where the vane points,
		/// the cups' turn and the panel's tilt.
		private static void WeatherMast(GraphBuilder b)
		{
			b.Parameter("Seed", ValueKind.Int, 0);
			Placement(b);
			const float foot = 0.25f, top = foot + MastHeight;
			GraphBuilder.NodeRef plinth = Box(b, new Vector3(2.4f, 0.85f, 2.4f), new Vector3(0, foot - 0.425f, 0), Concrete).Label("Plinth");
			GraphBuilder.NodeRef lattice = b.Node("Geometry/Transform").Set("Translation", new Vector3(0, foot, 0))
				.From(b.Node("Mesh/Lattice Mast").Set("Height", MastHeight).Set("Width", 1f).Set("Sides", 3).Set("Pitch", 1.4f), "Mesh", "Geometry").Label("Lattice");
			GraphBuilder.NodeRef mast = b.Node("Geometry/Box Collider").From(Join(b, plinth, lattice), "Geometry", "Geometry").Set("Name", "Weather Mast");

			// Guys from two heights to three anchors, half sunk
			List<(Vector3, Vector3)> guys = new List<(Vector3, Vector3)>();
			List<GraphBuilder.NodeRef> anchors = new List<GraphBuilder.NodeRef>();
			for (int i = 0; i < 3; i++)
			{
				float a = (150 + 120 * i) * Mathf.Deg2Rad;
				Vector3 anchor = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 12;
				anchors.Add(Box(b, Vector3.one * 0.8f, anchor, Concrete));
				foreach (float h in new[] { 0.55f, 0.92f })
				{
					guys.Add((anchor + Vector3.up * (h < 0.7f ? 0.33f : 0.38f), Vector3.up * (foot + MastHeight * h)));
				}
			}

			GraphBuilder.NodeRef stays = Join(b, Bars(b, Slate, 0.015f, 4, guys.ToArray()), Join(b, anchors.ToArray())).Label("Guys and anchors");

			// The tip: a pole, a crossarm, the anemometer's cups (turned by the seed) and the vane (pointing where the wind is)
			GraphBuilder.NodeRef pole = Prim(b, Cone(b, 6, 0.06f, 0.07f, 2), new Vector3(0, top + 1, 0), LatticeMastNode.Lattice);
			GraphBuilder.NodeRef arm = Box(b, new Vector3(1.8f, 0.05f, 0.05f), new Vector3(0, top + 1.3f, 0), LatticeMastNode.Lattice);
			List<GraphBuilder.NodeRef> cups = new List<GraphBuilder.NodeRef> { Prim(b, Cyl(b, 5, 0.025f, 0.35f), new Vector3(0, 0.175f, 0), Slate) };
			List<(Vector3, Vector3)> arms = new List<(Vector3, Vector3)>();
			for (int k = 0; k < 3; k++)
			{
				Vector3 d = Quaternion.Euler(0, 120 * k, 0) * Vector3.right;
				arms.Add((Vector3.up * 0.3f, Vector3.up * 0.3f + d * 0.3f));
				cups.Add(Prim(b, Cone(b, 6, 0.06f, 0.02f, 0.1f), Vector3.up * 0.3f + d * 0.33f, White, null, new Vector3(0, 0, 90)));
			}

			cups.Add(Bars(b, Slate, 0.012f, 4, arms.ToArray()));
			GraphBuilder.NodeRef anemometer = b.Node("Geometry/Transform").Set("Translation", new Vector3(0.9f, top + 1.3f, 0))
				.From(Vec(b, 0f, Rnd(b, 1, 0, 120), 0f), "Vector", "Rotation").From(Join(b, cups.ToArray()), "Geometry", "Geometry").Label("Anemometer");
			GraphBuilder.NodeRef vaneParts = Join(b,
				Prim(b, Cyl(b, 5, 0.02f, 0.25f), new Vector3(0, -0.125f, 0), Slate),
				Box(b, new Vector3(0.025f, 0.025f, 0.7f), Vector3.zero, Slate),
				Box(b, new Vector3(0.01f, 0.3f, 0.25f), new Vector3(0, 0.03f, -0.47f), White).Label("Tail fin"),
				Prim(b, Cone(b, 5, 0, 0.05f, 0.14f), new Vector3(0, 0, 0.42f), Slate, null, new Vector3(90, 0, 0)));
			GraphBuilder.NodeRef vane = b.Node("Geometry/Transform").Set("Translation", new Vector3(-0.9f, top + 1.55f, 0))
				.From(Vec(b, 0f, Rnd(b, 2, 0, 360), 0f), "Vector", "Rotation").From(vaneParts, "Geometry", "Geometry").Label("Wind vane");

			Vector3 beaconAt = new Vector3(0, top + 2.12f, 0);
			GraphBuilder.NodeRef beacon = b.Node("Geometry/Point Light").Set("Position", beaconAt + Vector3.up * 0.15f).Set("Color", BeaconLight).Set("Range", 9f).Set("Intensity", 1.6f)
				.From(Box(b, new Vector3(0.24f, 0.2f, 0.24f), beaconAt, BeaconGlass), "Geometry", "Geometry").Label("Aviation beacon");
			GraphBuilder.NodeRef tip = Join(b, pole, arm, anemometer, vane, beacon).Label("Tip");

			// On the way up: a sensor box out on a boom, and a small panel to the south, its tilt by the seed
			GraphBuilder.NodeRef boom = Join(b, Box(b, new Vector3(1.6f, 0.06f, 0.06f), new Vector3(0.8f, 10.5f, 0), LatticeMastNode.Lattice),
				Box(b, new Vector3(0.36f, 0.5f, 0.36f), new Vector3(1.7f, 10.35f, 0), White)).Label("Sensor boom");
			GraphBuilder.NodeRef panel = b.Node("Geometry/Transform").Set("Translation", new Vector3(0, 4.5f, -0.9f))
				.From(Vec(b, Rnd(b, 3, 30, 45), 0f, 0f), "Vector", "Rotation").From(Box(b, new Vector3(1.2f, 0.06f, 0.8f), Vector3.zero, Panel), "Geometry", "Geometry")
				.Label("Panel to the south");

			// On the ground: a louvred screen on legs, and a rain gauge
			List<GraphBuilder.NodeRef> screen = new List<GraphBuilder.NodeRef>();
			foreach (float x in new[] { -0.3f, 0.3f })
			{
				foreach (float z in new[] { -0.25f, 0.25f })
				{
					screen.Add(Box(b, new Vector3(0.05f, 1.4f, 0.05f), new Vector3(x, 0.4f, z), White));
				}
			}

			screen.Add(Box(b, new Vector3(0.76f, 0.64f, 0.64f), new Vector3(0, 1.4f, 0), White));
			screen.Add(Box(b, new Vector3(0.92f, 0.08f, 0.8f), new Vector3(0, 1.76f, 0), White));
			for (int k = 0; k < 4; k++)
			{
				screen.Add(Box(b, new Vector3(0.72f, 0.03f, 0.04f), new Vector3(0, 1.2f + k * 0.14f, 0.33f), Metal));
			}
			GraphBuilder.NodeRef screenPlaced = b.Node("Geometry/Transform").Set("Translation", new Vector3(4.5f, 0, 3.5f))
				.From(b.Node("Geometry/Box Collider").From(Join(b, screen.ToArray()), "Geometry", "Geometry"), "Geometry", "Geometry").Label("Louvred screen");
			GraphBuilder.NodeRef gauge = Join(b, Prim(b, Cyl(b, 6, 0.05f, 1.2f), new Vector3(6.5f, 0.3f, 1.2f), Metal),
				TopColoured(b, Cyl(b, 8, 0.11f, 0.35f), new Vector3(6.5f, 1.075f, 1.2f), White, Dark)).Label("Rain gauge");

			// Footings down to the ground under the plinth, each anchor, the screen and the gauge
			List<GraphBuilder.NodeRef> footings = new List<GraphBuilder.NodeRef> { Footing(b, Vector3.zero, 2.4f), Footing(b, new Vector3(4.5f, 0, 3.5f), 0.8f), Footing(b, new Vector3(6.5f, 0, 1.2f), 0.3f) };
			for (int i = 0; i < 3; i++)
			{
				float a = (150 + 120 * i) * Mathf.Deg2Rad;
				footings.Add(Footing(b, new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 12, 0.8f));
			}

			b.Output(Join(b, mast, stays, tip, boom, panel, screenPlaced, gauge, Join(b, footings.ToArray()).Label("Footings")));
		}

		// ---- the seed station

		/// A seed station: the grammar's glass dome as a greenhouse (radius 5 m, its door to the front), two seed silos
		/// (7 and 8 m, which is which by the seed), and seed racks of coloured trays under a planted canopy
		private static void SeedStation(GraphBuilder b)
		{
			b.Parameter("Seed", ValueKind.Int, 0);
			Placement(b);
			GraphBuilder.NodeRef dome = Place(b, b.Node("Group/Node Group").Set("Graph", _dome).FromInput("Seed", "Seed").Label("Greenhouse dome"), new Vector3(5, 0, 0));
			GraphBuilder.NodeRef tall = b.Node("Utility/Switch").From(Chance(b, 1, 0.5f), "Value", "Switch").Set("False", 7f).Set("True", 8f).Label("Which silo is taller");
			GraphBuilder.NodeRef other = M(b, "Subtract", 15f, V.Of(tall, "Output"));
			GraphBuilder.NodeRef silo1 = Place(b, b.Node("Group/Node Group").Set("Graph", _silo).From(tall, "Output", "Height").Label("Silo"), new Vector3(-4.5f, 0, -4.2f));
			GraphBuilder.NodeRef silo2 = Place(b, b.Node("Group/Node Group").Set("Graph", _silo).From(other, "Value", "Height").Label("Silo"), new Vector3(-4.5f, 0, 0));
			GraphBuilder.NodeRef racks = Place(b, b.Node("Group/Node Group").Set("Graph", _racks).FromInput("Seed", "Seed").Label("Seed racks"), new Vector3(-4.5f, 0, 6.2f));
			GraphBuilder.NodeRef footings = Join(b, Footing(b, new Vector3(5, 0, 0), 10.6f, circle: true), Footing(b, new Vector3(-4.5f, 0, -4.2f), 3.4f, circle: true),
				Footing(b, new Vector3(-4.5f, 0, 0), 3.4f, circle: true), Footing(b, new Vector3(-4.5f, 0, 6.2f), 6.4f, 4.4f)).Label("Footings");
			b.Output(Join(b, dome, silo1, silo2, racks, footings));
		}

		/// The grammar's dome as a greenhouse: a white plinth ring, a glass drum, a white band with shrubs round its
		/// ledge, a faceted glass dome ribbed in white, and a framed door to the front (+Z). Seed: the dome's rise.
		private static void GreenhouseDome(GraphBuilder b)
		{
			b.Parameter("Seed", ValueKind.Int, 0);
			const float r = 5, drum = 3.5f, band = drum + 0.8f;
			GraphBuilder.NodeRef plinth = Prim(b, Cyl(b, 28, r + 0.3f, 1.2f), Vector3.zero, White).Label("Plinth");
			GraphBuilder.NodeRef glass = Prim(b, Cyl(b, 28, r - 0.2f, drum - 0.6f + 0.1f), new Vector3(0, (drum + 0.6f) / 2, 0), LightGlass).Label("Glass drum");
			GraphBuilder.NodeRef ring = Prim(b, Cyl(b, 28, r + 0.5f, 0.8f), new Vector3(0, drum + 0.4f, 0), White).Label("Band");

			// The dome: a quarter ellipse turned in twenty facets, its rise 0.62-0.8 of its radius
			List<Vector3> profile = new List<Vector3>();
			for (int k = 0; k <= 6; k++)
			{
				float t = k / 6f * Mathf.PI / 2;
				profile.Add(new Vector3(r * 0.97f * Mathf.Cos(t), Mathf.Sin(t), 0));
			}

			// Closed under the band's top, so the shell is a solid
			List<Vector3> closed = new List<Vector3>(profile) { new Vector3(0, -0.01f, 0) };

			GraphBuilder.NodeRef rise = Rnd(b, 1, r * 0.62f, r * 0.8f);
			GraphBuilder.NodeRef domeScale = Vec(b, 1f, rise, 1f);
			GraphBuilder.NodeRef Risen(List<Vector3> points, bool cyclic = false) => b.Node("Geometry/Transform").From(domeScale, "Vector", "Scale").From(Points(b, points).Setting("Cyclic", cyclic), "Curve", "Geometry");
			GraphBuilder.NodeRef shell = b.Node("Mesh/Revolve").Setting("Axis", "Y").Set("Segments", 20).From(Risen(closed, true), "Geometry", "Profile");
			GraphBuilder.NodeRef domeGlass = b.Node("Geometry/Transform").Set("Translation", new Vector3(0, band, 0))
				.From(b.Node("Mesh/Set Color").Set("Color", LightGlass).From(shell, "Mesh", "Geometry"), "Geometry", "Geometry").Label("Glass dome");
			List<Vector3> ribPath = profile.Select(p => p * 1.01f).ToList();
			GraphBuilder.NodeRef rib = Sweep(b, Risen(ribPath), 0.06f, 4, White);
			GraphBuilder.NodeRef ribs = b.Node("Point/Instance on Points").From(b.Node("Mesh/Points").Set("Count", 10), "Points", "Points").From(rib, "Geometry", "Instance")
				.From(Vec(b, 0f, M(b, "Multiply", V.Of(b.Node("Input/Index"), "Index"), 36f), 0f), "Vector", "Rotation");
			GraphBuilder.NodeRef ribsPlaced = b.Node("Geometry/Transform").Set("Translation", new Vector3(0, band, 0))
				.From(b.Node("Point/Realize Instances").From(ribs, "Instances", "Geometry"), "Geometry", "Geometry").Label("White ribs");
			GraphBuilder.NodeRef door = Join(b, Box(b, new Vector3(1.5f, 2.7f, 0.6f), new Vector3(0, 1.95f, r - 0.1f), White),
				Box(b, new Vector3(1.0f, 2.3f, 0.64f), new Vector3(0, 1.85f, r - 0.1f), DarkGlass)).Label("Door");
			GraphBuilder.NodeRef shrubs = Bushes(b, RingPoints(b, 8, r + 0.15f, 0.5f, band), 0.55f, Garden, 2).Label("Planted ledge");
			GraphBuilder.NodeRef solid = b.Node("Geometry/Box Collider").From(Join(b, plinth, glass, ring, domeGlass), "Geometry", "Geometry").Set("Name", "Greenhouse");
			b.Output(Join(b, solid, ribsPlaced, door, shrubs));
		}

		/// A seed silo Height tall: a white drum on a sunk plinth, a warm white band halfway, a low faceted dome, and
		/// shrubs round its foot
		private static void SeedSilo(GraphBuilder b)
		{
			b.Parameter("Height", ValueKind.Float, 7f, 4, 12, hasRange: true);
			const float r = 1.6f;
			GraphBuilder.NodeRef drum = b.Node("Geometry/Transform").From(Vec(b, 0f, M(b, "Multiply", M(b, "Subtract", "Height", 0.6f), 0.5f), 0f), "Vector", "Translation")
				.From(b.Node("Mesh/Set Color").Set("Color", White).From(b.Node("Mesh/Cylinder").Set("Vertices", 14).Set("Radius", r)
					.From(M(b, "Add", "Height", 0.6f), "Value", "Depth"), "Mesh", "Geometry"), "Geometry", "Geometry").Label("Drum");
			GraphBuilder.NodeRef bandAt = Vec(b, 0f, M(b, "Multiply", "Height", 0.5f), 0f);
			GraphBuilder.NodeRef band = Prim(b, Cyl(b, 14, r + 0.05f, 0.4f), bandAt, WarmWhite).Label("Band");
			List<Vector3> profile = new List<Vector3>();
			for (int k = 0; k <= 3; k++)
			{
				float t = k / 3f * Mathf.PI / 2;
				profile.Add(new Vector3((r + 0.02f) * Mathf.Cos(t), r * 0.6f * Mathf.Sin(t), 0));
			}

			// Closed under the drum's top, so the cap is a solid, and 2 cm wider so its ring doesn't meet the drum's
			profile.Add(new Vector3(0, -0.02f, 0));

			GraphBuilder.NodeRef cap = b.Node("Geometry/Transform").From(Vec(b, 0f, "Height", 0f), "Vector", "Translation")
				.From(b.Node("Mesh/Set Color").Set("Color", WarmWhite).From(b.Node("Mesh/Revolve").Setting("Axis", "Y").Set("Segments", 14)
					.From(Points(b, profile).Setting("Cyclic", true), "Curve", "Profile"), "Mesh", "Geometry"), "Geometry", "Geometry").Label("Dome cap");
			GraphBuilder.NodeRef shrubs = Bushes(b, RingPoints(b, 5, r + 0.35f, 0.1f, 0), 0.5f, Hedge, 1).Label("Planted foot");
			b.Output(Join(b, b.Node("Geometry/Box Collider").From(Join(b, drum, band, cap), "Geometry", "Geometry").Set("Name", "Silo"), shrubs));
		}

		/// Seed racks under a canopy: a concrete pad, four white posts, a white slab roof planted on top with a few
		/// bushes, and two racks of four shelves, five trays a shelf, the trays' colours by the seed
		private static void SeedRacks(GraphBuilder b)
		{
			b.Parameter("Seed", ValueKind.Int, 0);
			List<GraphBuilder.NodeRef> parts = new List<GraphBuilder.NodeRef>
			{
				Box(b, new Vector3(6.4f, 0.8f, 4.4f), new Vector3(0, -0.3f, 0), Concrete).Label("Pad"),
				TopBlock(b, new Vector3(6.6f, 0.3f, 4.6f), new Vector3(0, 3.0f, 0), White, Garden, Plants).Label("Planted canopy"),
			};
			foreach (float x in new[] { -2.9f, 2.9f })
			{
				foreach (float z in new[] { -1.9f, 1.9f })
				{
					parts.Add(Prim(b, Cyl(b, 6, 0.09f, 2.9f), new Vector3(x, 1.45f, z), White));
				}
			}

			for (int k = 0; k < 4; k++)
			{
				parts.Add(Blob(b, Vec(b, -2.4f + k * 1.6f, 3.35f, Rnd(b, 10 + k, -1.4f, 1.4f)), new Vector3(1.0f, 0.6f, 1.0f), k % 2 == 0 ? Garden : Hedge, Plants));
			}

			foreach (float z in new[] { -0.9f, 0.9f })
			{
				foreach (float x in new[] { -2.2f, 2.2f })
				{
					parts.Add(Box(b, new Vector3(0.06f, 2.0f, 0.06f), new Vector3(x, 1.1f, z), Metal));
				}
				for (int s = 0; s < 4; s++)
				{
					parts.Add(Box(b, new Vector3(4.5f, 0.05f, 0.6f), new Vector3(0, 0.4f + s * 0.5f, z), Metal));
				}
			}

			// The trays: forty points (five along, four shelves up, two racks), each tray one of four colours by the seed
			V index = V.Of(b.Node("Input/Index"), "Index");
			GraphBuilder.NodeRef along = M(b, "Add", M(b, "Multiply", M(b, "Modulo", index, 5f), 0.9f), -1.8f);
			GraphBuilder.NodeRef shelf = M(b, "Add", M(b, "Multiply", M(b, "Modulo", M(b, "Floor", M(b, "Divide", index, 5f), 0f), 4f), 0.5f), 0.5f);
			GraphBuilder.NodeRef rack = M(b, "Subtract", M(b, "Multiply", M(b, "Floor", M(b, "Divide", index, 20f), 0f), 1.8f), 0.9f);
			GraphBuilder.NodeRef spots = b.Node("Mesh/Points").Set("Count", 40).From(Vec(b, along, shelf, rack), "Vector", "Position").Label("Tray spots");
			GraphBuilder.NodeRef pick = b.Node("Input/Random Value").Setting("Type", "Int").Set("Min", 0f).Set("Max", 3f).From(SeedPlus(b, 20), "Value", "Seed");
			for (int c = 0; c < Trays.Length; c++)
			{
				GraphBuilder.NodeRef mine = b.Node("Utility/Compare").Setting("Operation", "Equal").From(pick, "Value", "A").Set("B", (float)c);
				GraphBuilder.NodeRef tray = Box(b, new Vector3(0.76f, 0.14f, 0.52f), Vector3.zero, Trays[c]);
				parts.Add(b.Node("Point/Realize Instances").From(b.Node("Point/Instance on Points").From(spots, "Points", "Points").From(mine, "Result", "Selection")
					.From(tray, "Geometry", "Instance").From(b.Node("Input/Vector"), "Value", "Rotation"), "Instances", "Geometry"));
			}

			b.Output(b.Node("Geometry/Box Collider").From(Join(b, parts.ToArray()), "Geometry", "Geometry").Set("Name", "Seed Racks"));
		}

		// ---- the solar flower array

		/// Three of Fair Weather's sunflower heads, about 16 m across, on 8.5 m white masts 18 m apart along x, open and
		/// facing up and to the south (-Z), tilted 32-40 degrees and turned a little each by the seed (static: they
		/// don't track); and the inverter cabinet they feed, north of the middle mast
		private static void SolarFlowerArray(GraphBuilder b)
		{
			b.Parameter("Seed", ValueKind.Int, 0);
			Placement(b);
			List<GraphBuilder.NodeRef> parts = new List<GraphBuilder.NodeRef>();
			for (int k = -1; k <= 1; k++)
			{
				Vector3 at = new Vector3(k * 18, 0, 0);
				GraphBuilder.NodeRef tilt = Vec(b, M(b, "Multiply", Rnd(b, 1 + k * 3 + 3, 32, 40), -1f), Rnd(b, 2 + k * 3 + 3, -6, 6), 0f);
				GraphBuilder.NodeRef head = b.Node("Geometry/Transform").Set("Translation", at + new Vector3(0, 0.2f + FlowerMast + 0.95f, 0)).From(tilt, "Vector", "Rotation")
					.From(b.Node("Group/Node Group").Set("Graph", _head), "Geometry", "Geometry").Label("Head, open to the south");
				parts.Add(Join(b, FlowerStem(b, at), head).Label("Sunflower " + (k + 2)));
			}

			GraphBuilder.NodeRef cabinet = Join(b, TopBlock(b, new Vector3(1.8f, 2.4f, 1.0f), new Vector3(0, 0.6f, 5), White, Garden, Plants),
				Box(b, new Vector3(1.2f, 0.8f, 0.04f), new Vector3(0, 1.1f, 5.5f), DarkGlass));
			parts.Add(b.Node("Geometry/Box Collider").From(cabinet, "Geometry", "Geometry").Set("Name", "Inverter").Label("Inverter cabinet"));
			parts.Add(Join(b, Footing(b, new Vector3(-18, 0, 0), 1.8f), Footing(b, Vector3.zero, 1.8f), Footing(b, new Vector3(18, 0, 0), 1.8f),
				Footing(b, new Vector3(0, 0, 5.1f), 1.8f, 1.2f)).Label("Footings"));
			b.Output(Join(b, parts.ToArray()));
		}

		/// A sunflower's footing, mast and collar, with its head left off so that one mast can carry a head at any tilt
		private static GraphBuilder.NodeRef FlowerStem(GraphBuilder b, Vector3 at)
		{
			GraphBuilder.NodeRef footing = Box(b, new Vector3(1.8f, 0.8f, 1.8f), at + new Vector3(0, -0.2f, 0), Concrete);
			GraphBuilder.NodeRef mast = Prim(b, Cone(b, 10, 0.24f, 0.34f, FlowerMast), at + new Vector3(0, 0.2f + FlowerMast / 2, 0), White);
			GraphBuilder.NodeRef collar = Prim(b, Cyl(b, 10, 0.36f, 0.35f), at + new Vector3(0, 0.2f + FlowerMast + 0.175f, 0), White);
			return b.Node("Geometry/Box Collider").From(Join(b, footing, mast, collar), "Geometry", "Geometry").Set("Name", "Flower Mast");
		}

		/// One flower's stem, on its own, for a solar garden (EnergyPlanter.Panels), which draws many
		private static void SolarFlowerStem(GraphBuilder b)
		{
			b.Output(FlowerStem(b, Vector3.zero).Label("Stem"));
		}

		/// Fair Weather's sunflower head (SolarArray's petals, hub and truss) scaled from its 1.4 km head to about
		/// 16 m, open and facing +Y, centred on the origin: sixteen petals, each a white back with a blue panel on its
		/// face and a white spine, cupped towards their tips; the hub's drum and a short boom behind it; the ring truss
		/// joining the petal tips and stays from the boom out to every third petal
		private static void SunflowerHead(GraphBuilder b)
		{
			GraphBuilder.NodeRef round = b.Node("Point/Instance on Points").From(b.Node("Mesh/Points").Set("Count", FlowerPetals), "Points", "Points").From(FlowerPetal(b, 0), "Geometry", "Instance")
				.From(Vec(b, 0f, M(b, "Multiply", V.Of(b.Node("Input/Index"), "Index"), 360f / FlowerPetals), 0f), "Vector", "Rotation").Label("Sixteen petals");
			b.Output(Join(b, b.Node("Point/Realize Instances").From(round, "Instances", "Geometry"), FlowerHub(b), FlowerTruss(b)));
		}

		private const float FlowerScale = 0.011f, FlowerInner = 70 * FlowerScale;
		private const int FlowerPetals = 16;

		private static float FlowerCup(float r) => 70 * FlowerScale * Mathf.Pow(Mathf.InverseLerp(FlowerInner, FlowerRadius, r), 2);

		private static float FlowerHalf(float t) => Mathf.Lerp(8 * FlowerScale, FlowerRadius * (2 * Mathf.PI / FlowerPetals) * 0.42f, Mathf.Sin(Mathf.Min(1, t * 1.35f) * Mathf.PI / 2))
		                                            * (t > 0.8f ? Mathf.Cos((t - 0.8f) / 0.2f * Mathf.PI / 2 * 0.85f) : 1);

		/// One petal along +X, a white back with a blue panel on its face and a white spine; hinge: how far along X its root is
		/// taken back, so that it turns about its root
		private static GraphBuilder.NodeRef FlowerPetal(GraphBuilder b, float hinge)
		{
			List<Vector4> back = new List<Vector4>();
			List<Vector4> face = new List<Vector4>();
			List<Vector3> spine = new List<Vector3>();
			foreach (float t in new[] { 0, 0.15f, 0.3f, 0.5f, 0.7f, 0.8f, 0.9f, 1 })
			{
				float r = Mathf.Lerp(FlowerInner, FlowerRadius, t);
				back.Add(new Vector4(r - hinge, FlowerCup(r), 0, FlowerHalf(t)));
				face.Add(new Vector4(r - hinge, FlowerCup(r) + 0.025f, 0, FlowerHalf(t) * 0.9f));
				spine.Add(new Vector3(r - hinge, FlowerCup(r) + 0.05f, 0));
			}
			return Join(b,
				Sweep(b, Points(b, back), Quad(b, 2, 0.03f), White).Label("Petal back"),
				Sweep(b, Points(b, face), Quad(b, 2, 0.02f), Panel).Label("Panel"),
				Sweep(b, Points(b, spine), 0.035f, 4, White).Label("Spine"));
		}

		/// The hub's drum and a short boom behind it
		private static GraphBuilder.NodeRef FlowerHub(GraphBuilder b)
		{
			return Join(b, Prim(b, Cyl(b, 16, FlowerInner * 0.7f, 0.18f), Vector3.zero, White), Prim(b, Cyl(b, 8, 0.15f, 1.2f), new Vector3(0, -0.6f, 0), White)).Label("Hub and boom");
		}

		/// The ring round the petals' tips, and the stays out to every third petal (at Unity's turn about y, +x goes to -z)
		private static GraphBuilder.NodeRef FlowerTruss(GraphBuilder b)
		{
			float ringR = FlowerRadius * 0.93f;
			GraphBuilder.NodeRef truss = b.Node("Geometry/Transform").Set("Translation", new Vector3(0, FlowerCup(ringR) - 0.016f, 0))
				.From(Sweep(b, b.Node("Curve/Curve Circle").Set("Resolution", 48).Set("Radius", ringR), 0.03f, 4, White), "Geometry", "Geometry").Label("Ring truss");
			float mid = Mathf.Lerp(FlowerInner, FlowerRadius, 0.55f);
			List<(Vector3, Vector3)> stays = new List<(Vector3, Vector3)>();
			for (int p = 0; p < FlowerPetals; p += 3)
			{
				float a = p * 2 * Mathf.PI / FlowerPetals;
				stays.Add((new Vector3(0, -1.2f, 0), new Vector3(Mathf.Cos(a) * mid, FlowerCup(mid) - 0.03f, -Mathf.Sin(a) * mid)));
			}
			return Join(b, truss, Bars(b, White, 0.025f, 4, stays.ToArray()).Label("Stays"));
		}

		/// The moving parts of a head, each its own graph for a solar garden (SolarFlowers), which draws them as instances
		private static void SolarFlowerPetal(GraphBuilder b)
		{
			b.Output(FlowerPetal(b, FlowerInner));
		}

		private static void SolarFlowerHub(GraphBuilder b)
		{
			b.Output(FlowerHub(b));
		}

		private static void SolarFlowerTruss(GraphBuilder b)
		{
			b.Output(FlowerTruss(b));
		}

		// ---- the landing pad

		/// A round landing pad 15 m in radius, its deck 0.3 m over the ground (a drainage crown of a few millimetres):
		/// white rings of slabs with blue markings (a centre disc, a ring, and four dashes, one pointing along +Z to
		/// its place), some slabs greening at random by the seed; a white rim down into the ground; eight edge posts
		/// with glass tops, every other one with a real cool light; one round collider over the whole deck (a convex
		/// 32-sided cylinder, its flats 7 cm inside the rim). Path: a straight stub of Path Length from the pad's edge along +Z, on the ground,
		/// for the landscape to join to its paths.
		private static void LandingPad(GraphBuilder b)
		{
			b.Parameter("Seed", ValueKind.Int, 0).Parameter("Path Length", ValueKind.Float, 12f, 2, 60, hasRange: true);
			Placement(b);
			float Crown(float r) => PadTop + 0.004f * (1 - r / PadRadius);
			GraphBuilder.NodeRef Rings(params float[] radii)
			{
				List<Vector3> profile = radii.Select(r => new Vector3(r, Crown(r), 0)).ToList();
				return b.Node("Mesh/Revolve").Setting("Axis", "Y").Set("Segments", 48).From(Points(b, profile), "Curve", "Profile");
			}

			// Weathering: one slab in eight greening at its seams, one marking in three faded
			GraphBuilder.NodeRef greening = b.Node("Input/Random Value").Setting("Type", "Bool").Set("Probability", 0.12f).From(SeedPlus(b, 1), "Value", "Seed");
			GraphBuilder.NodeRef white = b.Node("Mesh/Set Color").Set("Color", PadGreening).From(greening, "Value", "Selection")
				.From(b.Node("Mesh/Set Color").Set("Color", PadWhite).From(Join(b, Rings(3, 5.2f, 7.35f, 9.5f, 11), Rings(12, 13.5f, PadRadius)), "Geometry", "Geometry"), "Geometry", "Geometry")
				.Label("White slabs, some greening");
			GraphBuilder.NodeRef fading = b.Node("Input/Random Value").Setting("Type", "Bool").Set("Probability", 0.3f).From(SeedPlus(b, 2), "Value", "Seed");
			List<GraphBuilder.NodeRef> dashes = new List<GraphBuilder.NodeRef>();
			foreach (int a in new[] { 0, 90, 180, 270 })
			{
				Vector3 d = Quaternion.Euler(0, a, 0) * Vector3.forward;
				dashes.Add(Box(b, new Vector3(0.9f, 0.02f, 4.3f), d * 7.35f + Vector3.up * (Crown(7.35f) + 0.002f), PadBlue, new Vector3(0, a, 0)));
			}

			GraphBuilder.NodeRef blue = b.Node("Mesh/Set Color").Set("Color", Color.Lerp(PadBlue, PadWhite, 0.25f)).From(fading, "Value", "Selection")
				.From(b.Node("Mesh/Set Color").Set("Color", PadBlue).From(Join(b, Rings(0, 1.5f, 3), Rings(11, 12)), "Geometry", "Geometry"), "Geometry", "Geometry")
				.Label("Blue markings, some faded");
			GraphBuilder.NodeRef rim = Prim(b, b.Node("Mesh/Revolve").Setting("Axis", "Y").Set("Segments", 48)
				.From(Points(b, new[] { new Vector3(PadRadius, PadTop, 0), new Vector3(PadRadius, -0.5f, 0), new Vector3(0, -0.5f, 0) }), "Curve", "Profile"), Vector3.zero, PadWhite).Label("Rim");

			// The edge posts, a glass top on each, a cool light over every other one
			GraphBuilder.NodeRef posts = RingPoints(b, 8, PadRadius - 0.6f, 0.5f, PadTop);
			GraphBuilder.NodeRef post = Join(b, Box(b, new Vector3(0.36f, 0.24f, 0.36f), new Vector3(0, 0.12f, 0), PadWhite), Box(b, new Vector3(0.28f, 0.16f, 0.28f), new Vector3(0, 0.32f, 0), PadLampGlass));
			GraphBuilder.NodeRef postsBuilt = b.Node("Point/Realize Instances").From(b.Node("Point/Instance on Points").From(posts, "Points", "Points").From(post, "Geometry", "Instance")
				.From(b.Node("Input/Vector"), "Value", "Rotation"), "Instances", "Geometry").Label("Edge posts");
			GraphBuilder.NodeRef everyOther = b.Node("Utility/Compare").Setting("Operation", "Equal").From(M(b, "Modulo", V.Of(b.Node("Input/Index"), "Index"), 2f), "Value", "A").Set("B", 0f);
			GraphBuilder.NodeRef lights = b.Node("Geometry/Point Light").Setting("Mode", "At Points").From(posts, "Points", "Geometry").From(everyOther, "Result", "Selection")
				.Set("Position", new Vector3(0, 0.6f, 0)).Set("Color", PadLight).Set("Range", 10f).Set("Intensity", 2.6f).Label("Pad lights");
			GraphBuilder.NodeRef lightsOnly = b.Node("Geometry/Delete Geometry").Setting("Domain", "Point").Set("Selection", true).From(lights, "Geometry", "Geometry");

			// The collider: one round deck, its top at the deck's. Two squares turned 45 degrees to each other made an
			// eight-pointed star that reached the rim only at its points, leaving notches 3.5 m deep round the edge
			// where the drawn deck had nothing under it (Majeric, 2026-10-29: "I'm sunk into it")
			GraphBuilder.NodeRef solid = b.Node("Geometry/Transform").Set("Translation", new Vector3(0, PadTop - 0.35f, 0))
				.From(b.Node("Geometry/Delete Geometry").Setting("Domain", "Point").Set("Selection", true)
					.From(b.Node("Geometry/Cylinder Collider").Set("Name", "Landing Pad").Set("Sides", 32).Set("Fit Bounds", false).Set("Radius", PadRadius).Set("Height", 0.7f)
						.From(b.Node("Mesh/Cube").Set("Size", new Vector3(2 * PadRadius, 0.7f, 2 * PadRadius)), "Mesh", "Geometry"), "Geometry", "Geometry"),
					"Geometry", "Geometry").Label("Deck collider");

			b.Output(Join(b, white, blue, Join(b, dashes.ToArray()).Label("Dashes"), rim, postsBuilt, lightsOnly, solid,
				Footing(b, Vector3.zero, 2 * PadRadius, circle: true, colour: PadWhite).Label("Footing")));
			b.Graph.AddOutput("Path", ValueKind.Geometry);
			GraphBuilder.NodeRef path = b.Node("Curve/Curve Line").Set("Start", new Vector3(0, 0, PadRadius)).From(Vec(b, 0f, 0f, M(b, "Add", "Path Length", PadRadius)), "Vector", "End")
				.Label("Path stub towards the place");
			b.Output(path, "Curve", "Path");
		}

		// ---- the ruins

		/// The ruins round a point, Humble Abode's older layer laid square to one old plan (Yaw, degrees): 3-5 building
		/// foundations, 1-2 round tower stumps, a colonnade, 0-2 long walls and 12-21 fallen blocks, plus the blocks
		/// the walls and towers shed. Each piece has a slot on a plan Size across (80 m: the slots spread with it, the
		/// pieces keep their real size), nudged by the seed; whether the optional ones stand, their sizes and their
		/// breaks come from the seed too. Everything stands on the scene's ground (Unity Terrain, a planet's collider),
		/// else at the Site's height.
		private static void RuinSite(GraphBuilder b)
		{
			b.Parameter("Site", ValueKind.Vector, Vector3.zero).Parameter("Yaw", ValueKind.Float, 0f).Parameter("Size", ValueKind.Float, 80f, 30, 160, hasRange: true)
				.Parameter("Seed", ValueKind.Int, 0).Parameter(GroundLayers, ValueKind.Int, -1, tooltip: GroundLayersTip);
			GraphBuilder.NodeRef spread = M(b, "Divide", "Size", 80f).Label("Plan scale");
			int salt = 0;

			// A slot's point in the world: its place on the plan, nudged, scaled, turned by Yaw, moved to Site
			GraphBuilder.NodeRef Slot(float x, float z)
			{
				salt += 2;
				GraphBuilder.NodeRef local = Vec(b, M(b, "Multiply", M(b, "Add", x, Rnd(b, 100 + salt, -2.5f, 2.5f)), spread), 0f, M(b, "Multiply", M(b, "Add", z, Rnd(b, 101 + salt, -2.5f, 2.5f)), spread));
				GraphBuilder.NodeRef turned = b.Node("Utility/Vector Rotate").From(local, "Vector", "Vector").FromInput("Yaw", "Angle");
				return b.Node("Utility/Vector Math").Setting("Operation", "Add").From(turned, "Vector", "A").FromInput("Site", "B").Label($"Slot ({x}, {z})");
			}

			GraphBuilder.NodeRef PieceSeed(int s) => M(b, "Add", M(b, "Multiply", "Seed", 13f), s);
			List<GraphBuilder.NodeRef> pieces = new List<GraphBuilder.NodeRef>();
			List<GraphBuilder.NodeRef> rubble = new List<GraphBuilder.NodeRef>();

			// Foundations: three always, a fourth and fifth on chances; each turned a quarter turn or more so the doors vary
			(float, float, float)[] foundations = new[] { (-22f, 18f, 1f), (2f, 24f, 1f), (-24f, -8f, 1f), (22f, 20f, 0.6f), (4f, -26f, 0.5f) };
			for (int i = 0; i < foundations.Length; i++)
			{
				(float x, float z, float chance) = foundations[i];
				GraphBuilder.NodeRef yaw = M(b, "Add", "Yaw", M(b, "Multiply", Rnd(b, 10 + i, 0, 3, "Int"), 90f));
				GraphBuilder.NodeRef piece = b.Node("Group/Node Group").Set("Graph", _foundation).FromInput("Ground Layers", "Ground Layers").From(Slot(x, z), "Vector", "Position").From(yaw, "Value", "Yaw")
					.From(Rnd(b, 20 + i, 8, 14), "Value", "Width").From(Rnd(b, 30 + i, 6, 10), "Value", "Depth").From(PieceSeed(i), "Value", "Seed")
					.Label("Foundation " + (i + 1));
				pieces.Add(chance < 1 ? Maybe(b, piece, 40 + i, chance) : piece);
				rubble.Add(chance < 1 ? Maybe(b, piece, 40 + i, chance, "Rubble") : Out(b, piece, "Rubble"));
			}

			// Tower stumps: one always, a second on a chance
			(float, float, float)[] towers = new[] { (24f, -6f, 1f), (-8f, -12f, 0.5f) };
			for (int i = 0; i < towers.Length; i++)
			{
				(float x, float z, float chance) = towers[i];
				GraphBuilder.NodeRef piece = b.Node("Group/Node Group").Set("Graph", _tower).FromInput("Ground Layers", "Ground Layers").From(Slot(x, z), "Vector", "Position").From(Rnd(b, 50 + i, 2.6f, 4.2f), "Value", "Radius")
					.From(PieceSeed(10 + i), "Value", "Seed").Label("Tower stump " + (i + 1));
				pieces.Add(chance < 1 ? Maybe(b, piece, 55 + i, chance) : piece);
				rubble.Add(chance < 1 ? Maybe(b, piece, 55 + i, chance, "Rubble") : Out(b, piece, "Rubble"));
			}

			pieces.Add(b.Node("Group/Node Group").Set("Graph", _colonnade).FromInput("Ground Layers", "Ground Layers").From(Slot(-2, 8), "Vector", "Position").FromInput("Yaw", "Yaw")
				.From(Rnd(b, 60, 4, 7, "Int"), "Value", "Count").From(PieceSeed(20), "Value", "Seed").Label("Colonnade"));

			// Long walls, 10-24 m: along x on the south edge, along z on the east edge, each on a chance
			(float, float, Vector3, float)[] walls = new[] { (-34f, -34f, Vector3.right, 0.6f), (34f, -30f, Vector3.forward, 0.45f) };
			for (int i = 0; i < walls.Length; i++)
			{
				(float x, float z, Vector3 along, float chance) = walls[i];
				GraphBuilder.NodeRef length = Rnd(b, 70 + i, 10, 24);
				GraphBuilder.NodeRef end = b.Node("Utility/Vector Math").Setting("Operation", "Scale").Set("A", along).From(length, "Value", "Scale");
				GraphBuilder.NodeRef line = b.Node("Curve/Curve Line").From(end, "Vector", "End");
				GraphBuilder.NodeRef placed = b.Node("Geometry/Transform").From(line, "Curve", "Geometry").From(Slot(x, z), "Vector", "Translation")
					.From(Vec(b, 0f, "Yaw", 0f), "Vector", "Rotation");
				GraphBuilder.NodeRef wall = b.Node("Town/Ruin Wall").FromInput("Ground Layers", "Layer Mask").Set("Thickness", 0.8f).From(Rnd(b, 72 + i, 1.2f, 2.8f), "Value", "Max Height").Set("Gap", 0.2f)
					.From(PieceSeed(30 + i), "Value", "Seed").From(placed, "Geometry", "Curve").Label("Long wall " + (i + 1));
				pieces.Add(Maybe(b, wall, 75 + i, chance, "Mesh"));
				rubble.Add(Maybe(b, wall, 75 + i, chance, "Rubble"));
			}

			// Fallen blocks strewn over the site
			GraphBuilder.NodeRef strewn = b.Node("Mesh/Points").From(Rnd(b, 80, 12, 21, "Int"), "Value", "Count")
				.From(b.Node("Input/Random Value").Setting("Type", "Vector").Set("Min Vector", new Vector3(-36, 0, -36)).Set("Max Vector", new Vector3(36, 0, 36))
					.From(SeedPlus(b, 81), "Value", "Seed"), "Value", "Position");
			GraphBuilder.NodeRef strewnPlaced = b.Node("Geometry/Transform").From(strewn, "Points", "Geometry").FromInput("Site", "Translation").From(Vec(b, 0f, "Yaw", 0f), "Vector", "Rotation")
				.From(Vec(b, spread, 1f, spread), "Vector", "Scale");
			rubble.Add(Drop(b, strewnPlaced, "Geometry", 0).Label("Strewn blocks"));

			GraphBuilder.NodeRef stone = StoneColour(b, 90);
			GraphBuilder.NodeRef block = TopBlock(b, new Vector3(0.8f, 0.45f, 0.55f), Vector3.zero, stone, RuinWallNode.Moss);
			GraphBuilder.NodeRef blocks = b.Node("Point/Instance on Points").From(Join(b, rubble.ToArray()), "Geometry", "Points").From(block, "Geometry", "Instance")
				.From(RndEach(b, 82, new Vector3(-25, 0, -25), new Vector3(25, 360, 25)), "Value", "Rotation")
				.From(RndEach(b, 83, new Vector3(0.5f, 0.6f, 0.6f), new Vector3(1.4f, 1.2f, 1.3f)), "Value", "Scale").Label("Rubble");
			pieces.Add(b.Node("Point/Realize Instances").From(blocks, "Instances", "Geometry"));
			// (marked Draped: once baked the pieces stand at the site's height, and wherever it is placed each vertex goes to the ground under it,
			// the walls' feet, the slabs and the blocks alike, Ada3DGroundMarks)
			b.Output(b.Node("Mesh/Set Material").Set("Material Index", Stone).From(Join(b, pieces.ToArray()), "Geometry", "Geometry").Label("Draped: All stone"));
		}

		/// The ruins as a For Each Region body: a Ruin Site on the region, centred on it, laid square to its front (the
		/// nearest path), its plan as wide as the region's smaller side
		private static void Ruins(GraphBuilder b)
		{
			b.Parameter("Region", ValueKind.Geometry, null).Parameter("Seed", ValueKind.Int, 0).Parameter("Paths", ValueKind.Geometry, null)
				.Parameter(GroundLayers, ValueKind.Int, -1, tooltip: GroundLayersTip);
			GraphBuilder.NodeRef frame = b.Node("Building/Plot Frame").FromInput("Region", "Plot").FromInput("Paths", "Face Towards").Label("The region, facing its path");
			GraphBuilder.NodeRef yaw = b.Node("Utility/Separate XYZ").From(frame, "Rotation", "Vector");
			GraphBuilder.NodeRef size = b.Node("Utility/Math").Setting("Operation", "Minimum").From(frame, "Width", "A").From(frame, "Depth", "B");
			b.Output(b.Node("Group/Node Group").Set("Graph", _site).From(frame, "Centre", "Site").From(yaw, "Y", "Yaw").From(size, "Value", "Size")
				.FromInput("Seed", "Seed").FromInput("Ground Layers", "Ground Layers").Label("Draped: Ruin site"));
		}

		/// A building's foundation, Width x Depth, at Position turned by Yaw: four low broken walls 0.6 m thick (the
		/// front one, +Z, with a doorway), a cross wall half the time, and a floor of paving slabs a little askew with
		/// 45% gone; Rubble: the walls' fallen blocks
		private static void RuinFoundation(GraphBuilder b)
		{
			PieceInputs(b).Parameter("Width", ValueKind.Float, 10f, 4, 20, hasRange: true).Parameter("Depth", ValueKind.Float, 8f, 4, 16, hasRange: true);
			GraphBuilder.NodeRef hx = M(b, "Multiply", "Width", 0.5f);
			GraphBuilder.NodeRef hz = M(b, "Multiply", "Depth", 0.5f);
			GraphBuilder.NodeRef nx = M(b, "Multiply", hx, -1f);
			GraphBuilder.NodeRef nz = M(b, "Multiply", hz, -1f);
			GraphBuilder.NodeRef Line(V x0, V z0, V x1, V z1) => b.Node("Curve/Curve Line").From(Vec(b, x0, 0f, z0), "Vector", "Start").From(Vec(b, x1, 0f, z1), "Vector", "End");
			GraphBuilder.NodeRef outline = Join(b, Line(nx, nz, hx, nz), Line(hx, nz, hx, hz), Line(hx, hz, 0.9f, hz), Line(-0.9f, hz, nx, hz), Line(nx, hz, nx, nz)).Label("Walls, a doorway in front");
			GraphBuilder.NodeRef high = Rnd(b, 1, 0.8f, 2.4f);
			GraphBuilder.NodeRef walls = b.Node("Town/Ruin Wall").FromInput("Ground Layers", "Layer Mask").Set("Thickness", 0.6f).From(high, "Value", "Max Height").Set("Gap", 0.2f).FromInput("Seed", "Seed")
				.From(ToWorld(b, outline), "Geometry", "Curve");
			GraphBuilder.NodeRef crossX = M(b, "Multiply", hx, Rnd(b, 2, -0.3f, 0.3f));
			GraphBuilder.NodeRef cross = b.Node("Town/Ruin Wall").FromInput("Ground Layers", "Layer Mask").Set("Thickness", 0.45f).From(M(b, "Multiply", high, 0.6f), "Value", "Max Height").Set("Gap", 0.35f)
				.From(M(b, "Add", "Seed", 1f), "Value", "Seed").From(ToWorld(b, Line(crossX, M(b, "Add", nz, 0.3f), crossX, M(b, "Subtract", hz, 0.3f))), "Geometry", "Curve")
				.Label("Cross wall");

			// The floor: slabs on a 1.8 m grid inside the walls, 45% gone, the rest on the ground a little askew
			GraphBuilder.NodeRef Count(V size) => b.Node("Utility/Float to Integer").From(M(b, "Add", M(b, "Divide", M(b, "Subtract", size, 2.4f), 1.8f), 1f), "Value", "Float");
			GraphBuilder.NodeRef grid = b.Node("Mesh/Grid").From(M(b, "Subtract", "Width", 2.4f), "Value", "Size X").From(M(b, "Subtract", "Depth", 2.4f), "Value", "Size Y")
				.From(Count("Width"), "Integer", "Vertices X").From(Count("Depth"), "Integer", "Vertices Y");
			GraphBuilder.NodeRef spots = b.Node("Geometry/Delete Geometry").Setting("Domain", "Point").From(b.Node("Mesh/Mesh to Points").From(grid, "Mesh", "Mesh"), "Points", "Geometry")
				.From(b.Node("Input/Random Value").Setting("Type", "Bool").Set("Probability", 0.45f).From(SeedPlus(b, 3), "Value", "Seed"), "Value", "Selection");
			GraphBuilder.NodeRef ground = Drop(b, ToWorld(b, spots), "Geometry", -0.03f);
			GraphBuilder.NodeRef mossy = b.Node("Input/Random Value").Setting("Type", "Bool").From(SeedPlus(b, 4), "Value", "Seed");
			GraphBuilder.NodeRef split = b.Node("Geometry/Separate Geometry").Setting("Domain", "Point").From(ground, "Geometry", "Geometry").From(mossy, "Value", "Selection");
			GraphBuilder.NodeRef floor = b.Node("Utility/Mix").Setting("Type", "Color").Set("A", RuinWallNode.StoneDark).Set("B", RuinWallNode.StoneLight).From(Rnd(b, 5, 0.4f, 0.8f), "Value", "Factor");
			GraphBuilder.NodeRef tilt = b.Node("Utility/Vector Math").Setting("Operation", "Add").From(RndEach(b, 6, new Vector3(-2.5f, -4, -2.5f), new Vector3(2.5f, 4, 2.5f)), "Value", "A")
				.From(Vec(b, 0f, "Yaw", 0f), "Vector", "B");
			GraphBuilder.NodeRef Slabs(string port, Color top) => b.Node("Point/Instance on Points").From(split, port, "Points").From(tilt, "Vector", "Rotation")
				.From(TopBlock(b, new Vector3(1.68f, 0.28f, 1.68f), Vector3.zero, floor, top), "Geometry", "Instance");
			GraphBuilder.NodeRef slabs = Join(b, Slabs("Selection", RuinWallNode.Moss), Slabs("Inverted", RuinWallNode.Lichen)).Label("Floor slabs");

			b.Output(b.Node("Mesh/Set Material").Set("Material Index", Stone).From(b.Node("Point/Realize Instances")
				.From(Join(b, walls, Maybe(b, cross, 7, 0.5f, "Mesh"), slabs), "Geometry", "Geometry"), "Geometry", "Geometry").Label("Draped: Walls and floor"));
			b.Graph.AddOutput("Rubble", ValueKind.Geometry);
			b.Output(Join(b, Out(b, walls, "Rubble"), Maybe(b, cross, 7, 0.5f, "Rubble")), "Geometry", "Rubble");
		}

		/// A round tower's stump, Radius 2.6-4.2 m, at Position: twelve sides of wall 0.9 m thick broken off from 0.4 m
		/// on its low side up to 3.5-9 m on its high side, with a doorway; Rubble: its fallen blocks, on the low side
		private static void TowerStump(GraphBuilder b)
		{
			b.Parameter("Position", ValueKind.Vector, Vector3.zero).Parameter("Radius", ValueKind.Float, 3.4f, 2, 6, hasRange: true).Parameter("Seed", ValueKind.Int, 0)
				.Parameter(GroundLayers, ValueKind.Int, -1, tooltip: GroundLayersTip);
			GraphBuilder.NodeRef ring = b.Node("Geometry/Transform").FromInput("Position", "Translation")
				.From(b.Node("Curve/Curve Circle").Set("Resolution", 12).FromInput("Radius", "Radius"), "Curve", "Geometry");
			GraphBuilder.NodeRef tower = b.Node("Town/Ruin Wall").FromInput("Ground Layers", "Layer Mask").Setting("Break", "Tower").Set("Thickness", 0.9f).From(Rnd(b, 1, 3.5f, 9), "Value", "Max Height").FromInput("Seed", "Seed")
				.From(ring, "Geometry", "Curve").Label("Stump, broken to one side");
			b.Output(b.Node("Mesh/Set Material").Set("Material Index", Stone).From(tower, "Mesh", "Geometry").Label("Draped: Stump"));
			b.Graph.AddOutput("Rubble", ValueKind.Geometry);
			b.Output(tower, "Rubble", "Rubble");
		}

		/// A colonnade at Position along its Yaw: Count plinths 3.2 m apart (one in five gone), seven in ten carrying a
		/// column broken off 0.5-3.6 m up, and one or two fallen columns lying in drums beside the line
		private static void Colonnade(GraphBuilder b)
		{
			PieceInputs(b).Parameter("Count", ValueKind.Int, 5, 2, 10, hasRange: true);
			GraphBuilder.NodeRef half = M(b, "Multiply", M(b, "Subtract", "Count", 1f), 1.6f);
			GraphBuilder.NodeRef line = b.Node("Curve/Curve Line").From(Vec(b, M(b, "Multiply", half, -1f), 0f, 0f), "Vector", "Start").From(Vec(b, half, 0f, 0f), "Vector", "End");
			GraphBuilder.NodeRef spots = b.Node("Geometry/Delete Geometry").Setting("Domain", "Point")
				.From(b.Node("Curve/Curve to Points").FromInput("Count", "Count").From(line, "Curve", "Curve"), "Points", "Geometry")
				.From(b.Node("Input/Random Value").Setting("Type", "Bool").Set("Probability", 0.2f).From(SeedPlus(b, 1), "Value", "Seed"), "Value", "Selection");
			GraphBuilder.NodeRef ground = Drop(b, ToWorld(b, spots), "Geometry", 0);
			GraphBuilder.NodeRef stone = b.Node("Utility/Mix").Setting("Type", "Color").Set("A", Color.Lerp(RuinWallNode.StoneDark, RuinWallNode.StoneLight, 0.5f)).Set("B", RuinWallNode.StoneLight)
				.From(Rnd(b, 2, 0, 1), "Value", "Factor").Label("Pale stone");
			GraphBuilder.NodeRef yaw = Vec(b, 0f, "Yaw", 0f);
			GraphBuilder.NodeRef tilt = b.Node("Utility/Vector Math").Setting("Operation", "Add").From(RndEach(b, 3, new Vector3(-3, 0, -3), new Vector3(3, 0, 3)), "Value", "A").From(yaw, "Vector", "B");
			// (each plinth's foot 0.35 m in the ground and each drum's under 0.5 m: rooted pieces, moved as one to the ground under their middles)
			GraphBuilder.NodeRef plinths = b.Node("Point/Instance on Points").From(ground, "Geometry", "Points").From(tilt, "Vector", "Rotation")
				.From(TopBlock(b, new Vector3(1.7f, 1.25f, 1.7f), new Vector3(0, 0.275f, 0), stone, RuinWallNode.Moss), "Geometry", "Instance").Label("Plinths");

			// Broken columns on seven in ten: a ten-sided shaft 1 m high, its top cut on a slant and jagged, scaled up 1.5-4.6 (0.5-3.6 m clear of its plinth)
			GraphBuilder.NodeRef shaft = b.Node("Mesh/Cylinder").Set("Vertices", 10).Set("Radius", 0.42f).Set("Depth", 1f);
			GraphBuilder.NodeRef raised = b.Node("Geometry/Transform").Set("Translation", new Vector3(0, 0.5f, 0)).From(shaft, "Mesh", "Geometry");
			GraphBuilder.NodeRef position = b.Node("Utility/Separate XYZ").From(b.Node("Input/Position"), "Position", "Vector");
			GraphBuilder.NodeRef upper = b.Node("Utility/Compare").Setting("Operation", "Greater Than").From(position, "Y", "A").Set("B", 0.9f);
			GraphBuilder.NodeRef cut = M(b, "Add", M(b, "Multiply", V.Of(position, "X"), 0.5f), RndEach(b, 4, -0.08f, 0.08f));
			GraphBuilder.NodeRef broken = b.Node("Geometry/Set Position").From(raised, "Geometry", "Geometry").From(upper, "Result", "Selection").From(Vec(b, 0f, cut, 0f), "Vector", "Offset");
			GraphBuilder.NodeRef column = b.Node("Mesh/Set Color").Set("Color", RuinWallNode.Moss).From(shaft, "Top", "Selection")
				.From(b.Node("Mesh/Set Color").From(stone, "Result", "Color").From(broken, "Geometry", "Geometry"), "Geometry", "Geometry").Label("Broken column");
			GraphBuilder.NodeRef carrying = b.Node("Geometry/Separate Geometry").Setting("Domain", "Point").From(ground, "Geometry", "Geometry")
				.From(b.Node("Input/Random Value").Setting("Type", "Bool").Set("Probability", 0.7f).From(SeedPlus(b, 5), "Value", "Seed"), "Value", "Selection");
			// (each column stands from just under the ground up through its plinth, its top where it was on the plinth: a rooted piece of its own, its foot
			// meets the ground as the plinth's does)
			GraphBuilder.NodeRef onTop = b.Node("Geometry/Set Position").Set("Offset", new Vector3(0, -0.1f, 0)).From(carrying, "Selection", "Geometry");
			GraphBuilder.NodeRef columns = b.Node("Point/Instance on Points").From(onTop, "Geometry", "Points").From(column, "Geometry", "Instance")
				.From(Vec(b, 1f, RndEach(b, 6, 1.5f, 4.6f), 1f), "Vector", "Scale").From(Vec(b, 0f, RndEach(b, 7, 0, 360), 0f), "Vector", "Rotation").Label("Columns");

			// Fallen columns: two or three drums in a line, half sunk, on one side of the line and maybe the other. Each drum 1.6 m long on a 2 m
			// spacing, so turned its own way it still stands apart from the next and lies on its own ground (a rooted piece is what hangs together)
			GraphBuilder.NodeRef drum = Prim(b, b.Node("Mesh/Cylinder").Set("Vertices", 10).Set("Radius", 0.42f).Set("Depth", 1.6f), Vector3.zero, Color.white, null, new Vector3(90, 0, 0));
			GraphBuilder.NodeRef drumColoured = b.Node("Mesh/Set Color").From(stone, "Result", "Color").From(drum, "Geometry", "Geometry");
			GraphBuilder.NodeRef Fallen(int s, float side)
			{
				GraphBuilder.NodeRef angle = Rnd(b, s, 0, 360);
				GraphBuilder.NodeRef drums = Rnd(b, s + 1, 2, 3, "Int");
				GraphBuilder.NodeRef start = Vec(b, Rnd(b, s + 2, -3, 3), 0f, M(b, "Multiply", Rnd(b, s + 3, 2.5f, 4), side));
				GraphBuilder.NodeRef reach = b.Node("Utility/Vector Rotate").From(Vec(b, 0f, 0f, M(b, "Multiply", M(b, "Subtract", drums, 1f), 2f)), "Vector", "Vector").From(angle, "Value", "Angle");
				GraphBuilder.NodeRef end = b.Node("Utility/Vector Math").Setting("Operation", "Add").From(start, "Vector", "A").From(reach, "Vector", "B");
				GraphBuilder.NodeRef at = b.Node("Curve/Curve to Points").From(drums, "Value", "Count").From(b.Node("Curve/Curve Line").From(start, "Vector", "Start").From(end, "Vector", "End"), "Curve", "Curve");
				GraphBuilder.NodeRef lying = Drop(b, ToWorld(b, at, "Points"), "Geometry", 0.05f);
				GraphBuilder.NodeRef turn = Vec(b, 0f, M(b, "Add", M(b, "Add", angle, "Yaw"), RndEach(b, s + 4, -8, 8)), 0f);
				return b.Node("Point/Instance on Points").From(lying, "Geometry", "Points").From(drumColoured, "Geometry", "Instance").From(turn, "Vector", "Rotation")
					.Label("Fallen column");
			}

			GraphBuilder.NodeRef fallen = Join(b, Fallen(10, 1), Maybe(b, Fallen(20, -1), 30, 0.5f, "Instances"));
			// (each plinth, column and drum stands on the ground by itself: Rooted, each moves as one to the ground under it)
			b.Output(b.Node("Mesh/Set Material").Set("Material Index", Stone).From(b.Node("Point/Realize Instances").From(Join(b, plinths, columns, fallen), "Geometry", "Geometry"), "Geometry", "Geometry")
				.Label("Rooted: Plinths and columns"));
		}

		/// The inputs every ruin piece has: where it stands, its turn, its seed
		private static GraphBuilder PieceInputs(GraphBuilder b) =>
			b.Parameter("Position", ValueKind.Vector, Vector3.zero).Parameter("Yaw", ValueKind.Float, 0f).Parameter("Seed", ValueKind.Int, 0)
				.Parameter(GroundLayers, ValueKind.Int, -1, tooltip: GroundLayersTip);

		/// The ruins' input naming the layers that count as ground (a layer mask; -1 all), so ruins dropped onto the
		/// terrain don't land on trees or buildings standing there
		private const string GroundLayers = "Ground Layers";
		private const string GroundLayersTip = "Layer mask of the colliders the ruins stand on (-1: every layer); give the terrain's layer to skip trees and buildings";

		/// A piece's plan (built about the origin) turned by its Yaw and moved to its Position, before anything reads
		/// the ground there
		private static GraphBuilder.NodeRef ToWorld(GraphBuilder b, GraphBuilder.NodeRef plan, string port = null) =>
			b.Node("Geometry/Transform").From(plan, port ?? GeometryPort(plan), "Geometry").FromInput("Position", "Translation").From(Vec(b, 0f, "Yaw", 0f), "Vector", "Rotation");

		/// Points dropped onto the scene's ground (a ray down from 50 m over each), lifted by lift; points over no
		/// ground stay where they are
		private static GraphBuilder.NodeRef Drop(GraphBuilder b, GraphBuilder.NodeRef points, string port, float lift)
		{
			GraphBuilder.NodeRef position = b.Node("Input/Position");
			GraphBuilder.NodeRef from = b.Node("Utility/Vector Math").Setting("Operation", "Add").From(position, "Position", "A").Set("B", new Vector3(0, 50, 0));
			GraphBuilder.NodeRef ray = b.Node("Sample/Physics Raycast").From(from, "Vector", "Source Position").Set("Ray Length", 120f).FromInput(GroundLayers, "Layer Mask");
			GraphBuilder.NodeRef onGround = b.Node("Utility/Switch").Setting("Type", "Vector").From(ray, "Is Hit", "Switch").From(position, "Position", "False").From(ray, "Hit Position", "True");
			return b.Node("Geometry/Set Position").From(points, port, "Geometry").From(onGround, "Output", "Position").Set("Offset", new Vector3(0, lift, 0)).Label("On the ground");
		}

		/// A stone colour between Humble Abode's pale and weathered stone, by the seed
		private static GraphBuilder.NodeRef StoneColour(GraphBuilder b, int salt) =>
			b.Node("Utility/Mix").Setting("Type", "Color").Set("A", RuinWallNode.StoneLight).Set("B", RuinWallNode.StoneDark).From(Rnd(b, salt, 0, 1), "Value", "Factor");

		// ---- building blocks

		/// A value for a port: a constant, a graph input's name, or a node's output
		private readonly struct V
		{
			public readonly float Constant;
			public readonly string Input;
			public readonly GraphBuilder.NodeRef Node;
			public readonly string Port;

			private V(float constant, string input, GraphBuilder.NodeRef node, string port)
			{
				Constant = constant;
				Input = input;
				Node = node;
				Port = port;
			}

			public static implicit operator V(float f) => new(f, null, default, null);
			public static implicit operator V(string input) => new(0, input, default, null);
			public static implicit operator V(GraphBuilder.NodeRef n) => new(0, null, n, "Value");
			public static V Of(GraphBuilder.NodeRef n, string port) => new(0, null, n, port);

			public GraphBuilder.NodeRef To(GraphBuilder.NodeRef target, string port)
			{
				if (Port != null)
				{
					return target.From(Node, Port, port);
				}
				if (Input != null)
				{
					return target.FromInput(Input, port);
				}
				return target.Set(port, Constant);
			}
		}

		private static GraphBuilder.NodeRef M(GraphBuilder b, string op, V a, V c) =>
			c.To(a.To(b.Node("Utility/Math").Setting("Operation", op), "A"), "B");

		private static GraphBuilder.NodeRef Vec(GraphBuilder b, V x, V y, V z) =>
			z.To(y.To(x.To(b.Node("Utility/Combine XYZ"), "X"), "Y"), "Z");

		/// The graph's Seed with a salt added, for a Random Value that varies element by element
		private static GraphBuilder.NodeRef SeedPlus(GraphBuilder b, int salt) => M(b, "Add", "Seed", salt * 1000f);

		/// One random number for the whole graph from its Seed; salt picks which (Random Value ignores an unconnected
		/// ID, so it is wired from an Integer node)
		private static GraphBuilder.NodeRef Rnd(GraphBuilder b, int salt, float min, float max, string type = "Float") =>
			b.Node("Input/Random Value").Setting("Type", type).Set("Min", min).Set("Max", max)
				.From(b.Node("Input/Integer").Set("Value", salt), "Value", "ID").FromInput("Seed", "Seed");

		/// A random number per element (its id or index) from the Seed and a salt
		private static GraphBuilder.NodeRef RndEach(GraphBuilder b, int salt, float min, float max) =>
			b.Node("Input/Random Value").Set("Min", min).Set("Max", max).From(SeedPlus(b, salt), "Value", "Seed");

		private static GraphBuilder.NodeRef RndEach(GraphBuilder b, int salt, Vector3 min, Vector3 max) =>
			b.Node("Input/Random Value").Setting("Type", "Vector").Set("Min Vector", min).Set("Max Vector", max).From(SeedPlus(b, salt), "Value", "Seed");

		private static GraphBuilder.NodeRef Chance(GraphBuilder b, int salt, float probability) =>
			b.Node("Input/Random Value").Setting("Type", "Bool").Set("Probability", probability)
				.From(b.Node("Input/Integer").Set("Value", salt), "Value", "ID").FromInput("Seed", "Seed");

		/// Kept on a chance from the seed (salt picks which), else nothing; port picks which of part's outputs
		private static GraphBuilder.NodeRef Maybe(GraphBuilder b, GraphBuilder.NodeRef part, int salt, float probability, string port = null) =>
			b.Node("Utility/Switch").Setting("Type", "Geometry").From(Chance(b, salt, probability), "Value", "Switch").From(part, port ?? GeometryPort(part), "True");

		/// One of a node's geometry outputs, as a node Join can take
		private static GraphBuilder.NodeRef Out(GraphBuilder b, GraphBuilder.NodeRef node, string port) =>
			b.Node("Geometry/Join Geometry").From(node, port, "Geometry 1");

		private static GraphBuilder.NodeRef Cyl(GraphBuilder b, int sides, float radius, float depth, bool caps = true) =>
			b.Node("Mesh/Cylinder").Set("Vertices", sides).Set("Radius", radius).Set("Depth", depth).Set("Fill Caps", caps);

		private static GraphBuilder.NodeRef Cone(GraphBuilder b, int sides, float top, float bottom, float depth) =>
			b.Node("Mesh/Cone").Set("Vertices", sides).Set("Radius Top", top).Set("Radius Bottom", bottom).Set("Depth", depth);

		/// A mesh moved (to a Vector3 or a Combine XYZ), scaled and turned, painted a colour
		private static GraphBuilder.NodeRef Prim(GraphBuilder b, GraphBuilder.NodeRef mesh, object at, Color colour, Vector3? scale = null, Vector3? rotation = null)
		{
			GraphBuilder.NodeRef moved = b.Node("Geometry/Transform").Set("Scale", scale ?? Vector3.one).Set("Rotation", rotation ?? Vector3.zero).From(mesh, GeometryPort(mesh), "Geometry");
			if (at is GraphBuilder.NodeRef n)
			{
				moved.From(n, "Vector", "Translation");
			}
			else
			{
				moved.Set("Translation", (Vector3)at);
			}
			return b.Node("Mesh/Set Color").From(moved, "Geometry", "Geometry").Set("Color", colour);
		}

		/// A box of a size centred at a place
		private static GraphBuilder.NodeRef Box(GraphBuilder b, Vector3 size, Vector3 at, Color colour, Vector3? rotation = null) =>
			Prim(b, b.Node("Mesh/Cube").Set("Size", size), at, colour, null, rotation);

		/// A cylinder whose top cap has its own colour
		private static GraphBuilder.NodeRef TopColoured(GraphBuilder b, GraphBuilder.NodeRef cylinder, Vector3 at, Color side, Color top) =>
			b.Node("Mesh/Set Color").Set("Color", top).From(cylinder, "Top", "Selection").From(Prim(b, cylinder, at, side), "Geometry", "Geometry");

		/// A box (a four-sided cylinder, so its top is a selection) whose top has its own colour and, if given, material
		private static GraphBuilder.NodeRef TopBlock(GraphBuilder b, Vector3 size, Vector3 at, Color side, Color top, int topMaterial = -1)
		{
			GraphBuilder.NodeRef block = b.Node("Mesh/Cylinder").Set("Vertices", 4).Set("Radius", Mathf.Sqrt(0.5f)).Set("Depth", 1f);
			GraphBuilder.NodeRef square = b.Node("Geometry/Transform").Set("Rotation", new Vector3(0, 45, 0)).From(block, "Mesh", "Geometry");
			GraphBuilder.NodeRef sized = b.Node("Geometry/Transform").Set("Scale", size).Set("Translation", at).From(square, "Geometry", "Geometry");
			GraphBuilder.NodeRef coloured = b.Node("Mesh/Set Color").Set("Color", top).From(block, "Top", "Selection")
				.From(b.Node("Mesh/Set Color").Set("Color", side).From(sized, "Geometry", "Geometry"), "Geometry", "Geometry");
			return topMaterial < 0 ? coloured
				: b.Node("Mesh/Set Material").Set("Material Index", topMaterial).From(block, "Top", "Selection").From(coloured, "Geometry", "Geometry");
		}

		/// The same, its side colour from a node's Color output (a Mix by the seed)
		private static GraphBuilder.NodeRef TopBlock(GraphBuilder b, Vector3 size, Vector3 at, GraphBuilder.NodeRef side, Color top)
		{
			GraphBuilder.NodeRef block = b.Node("Mesh/Cylinder").Set("Vertices", 4).Set("Radius", Mathf.Sqrt(0.5f)).Set("Depth", 1f);
			GraphBuilder.NodeRef square = b.Node("Geometry/Transform").Set("Rotation", new Vector3(0, 45, 0)).From(block, "Mesh", "Geometry");
			GraphBuilder.NodeRef sized = b.Node("Geometry/Transform").Set("Scale", size).Set("Translation", at).From(square, "Geometry", "Geometry");
			return b.Node("Mesh/Set Color").Set("Color", top).From(block, "Top", "Selection")
				.From(b.Node("Mesh/Set Color").From(side, "Result", "Color").From(sized, "Geometry", "Geometry"), "Geometry", "Geometry");
		}

		/// A leafy blob (an icosphere squashed by scale) on the plants' material
		private static GraphBuilder.NodeRef Blob(GraphBuilder b, object at, Vector3 scale, Color colour, int material) =>
			b.Node("Mesh/Set Material").Set("Material Index", material)
				.From(Prim(b, b.Node("Mesh/Ico Sphere").Set("Radius", 0.5f).Set("Subdivisions", 1), at, colour, scale), "Geometry", "Geometry");

		/// Bushes of a size on points, the plants' material, each turned its own way
		private static GraphBuilder.NodeRef Bushes(GraphBuilder b, GraphBuilder.NodeRef points, float size, Color colour, int salt)
		{
			GraphBuilder.NodeRef bush = Blob(b, new Vector3(0, size * 0.3f, 0), new Vector3(size * 2, size * 1.3f, size * 2), colour, Plants);
			return b.Node("Point/Realize Instances").From(b.Node("Point/Instance on Points").From(points, "Points", "Points").From(bush, "Geometry", "Instance")
				.From(Vec(b, 0f, b.Node("Input/Random Value").Set("Min", 0f).Set("Max", 360f).Set("Seed", salt), 0f), "Vector", "Rotation"), "Instances", "Geometry");
		}

		/// count points evenly round a circle at height y, the first phase of a step round from +x
		private static GraphBuilder.NodeRef RingPoints(GraphBuilder b, int count, float radius, float phase, float y)
		{
			GraphBuilder.NodeRef angle = M(b, "Multiply", M(b, "Add", V.Of(b.Node("Input/Index"), "Index"), phase), 2 * Mathf.PI / count);
			GraphBuilder.NodeRef at = Vec(b, M(b, "Multiply", M(b, "Cosine", angle, 0f), radius), y, M(b, "Multiply", M(b, "Sine", angle, 0f), radius));
			return b.Node("Mesh/Points").Set("Count", count).From(at, "Vector", "Position");
		}

		/// A curve through points (a fourth number is the radius Curve to Mesh scales its profile by)
		private static GraphBuilder.NodeRef Points(GraphBuilder b, IEnumerable<Vector3> points) =>
			b.Node("Curve/Curve From Points").Set("Points", string.Join("; ", points.Select(p => F(p.x) + "," + F(p.y) + "," + F(p.z))));

		private static GraphBuilder.NodeRef Points(GraphBuilder b, IEnumerable<Vector4> points) =>
			b.Node("Curve/Curve From Points").Set("Points", string.Join("; ", points.Select(p => F(p.x) + "," + F(p.y) + "," + F(p.z) + "," + F(p.w))));

		private static string F(float v) => v.ToString("0.####", CultureInfo.InvariantCulture);

		/// A flat rectangle profile, width by height
		private static GraphBuilder.NodeRef Quad(GraphBuilder b, float width, float height) =>
			b.Node("Curve/Quadrilateral").Set("Width", width).Set("Height", height);

		/// A curve swept into a round bar of a radius (sides facets)
		private static GraphBuilder.NodeRef Sweep(GraphBuilder b, GraphBuilder.NodeRef curve, float radius, int sides, Color colour) =>
			Sweep(b, curve, b.Node("Curve/Curve Circle").Setting("Plane", "XY").Set("Resolution", sides).Set("Radius", radius), colour);

		/// A curve swept with a profile, capped, painted
		private static GraphBuilder.NodeRef Sweep(GraphBuilder b, GraphBuilder.NodeRef curve, GraphBuilder.NodeRef profile, Color colour) =>
			b.Node("Mesh/Set Color").Set("Color", colour).From(b.Node("Curve/Curve to Mesh").Set("Fill Caps", true).From(curve, GeometryPort(curve), "Curve")
				.From(profile, "Curve", "Profile Curve"), "Mesh", "Geometry");

		/// Straight bars between pairs of points, one sweep for all of them
		private static GraphBuilder.NodeRef Bars(GraphBuilder b, Color colour, float radius, int sides, params (Vector3 a, Vector3 b)[] bars) =>
			Sweep(b, Join(b, bars.Select(p => Points(b, new[] { p.a, p.b })).ToArray()), radius, sides, colour);

		/// The inputs a kit reads the ground with: where the landscape will set it (Site, in the graph's own space) and
		/// its turn (Yaw, degrees), the same numbers it is placed with. A kit is built at the origin and moved there
		/// afterwards, so without them it could not know which ground is under it.
		private static void Placement(GraphBuilder b) =>
			b.Parameter("Site", ValueKind.Vector, Vector3.zero, tooltip: "Where the kit will be set (the Transform it is placed with), so its footings find the ground there")
				.Parameter("Yaw", ValueKind.Float, 0f, tooltip: "The kit's turn about up when placed (degrees), as the placing Transform's");

		/// A footing under a kit's piece at local, size across (or width x depth): a concrete block from just below the
		/// lowest ground under it up to the piece's foot (y = 0) or the highest ground, whichever is higher. The
		/// footprint is set where the kit will stand (Site, Yaw) for Foundation to read the ground there; the block is
		/// built in the kit's frame. With no ground found it adds nothing, so the kit stands as built.
		private const float FootingMargin = 0.4f;

		private static GraphBuilder.NodeRef Footing(GraphBuilder b, Vector3 local, float width, float depth = 0, bool circle = false, Color? colour = null)
		{
			// A little wider than the piece, so a round piece's facets stay inside the footing's own
			GraphBuilder.NodeRef shape = b.Node("Building/Footprint").Setting("Shape", circle ? "Circle" : "Rounded Rect").Set("Width", width + FootingMargin)
				.Set("Depth", (depth > 0 ? depth : width) + FootingMargin)
				.Set("Corner Radius", 0f).Set("Resolution", circle ? 24 : 4);
			GraphBuilder.NodeRef atLocal = b.Node("Geometry/Transform").Set("Translation", local).From(shape, "Curve", "Geometry");
			GraphBuilder.NodeRef placed = b.Node("Geometry/Transform").FromInput("Site", "Translation").From(Vec(b, 0f, "Yaw", 0f), "Vector", "Rotation").From(atLocal, "Geometry", "Geometry");
			GraphBuilder.NodeRef ground = b.Node("Building/Foundation").Set("Margin", 0f).From(placed, "Geometry", "Footprint").Label("Ground under it");
			GraphBuilder.NodeRef siteY = b.Node("Utility/Separate XYZ").FromInput("Site", "Vector");
			GraphBuilder.NodeRef bottom = M(b, "Subtract", M(b, "Subtract", V.Of(ground, "Low"), V.Of(siteY, "Y")), 0.3f);
			GraphBuilder.NodeRef top = M(b, "Maximum", M(b, "Add", M(b, "Subtract", V.Of(ground, "Base Height"), V.Of(siteY, "Y")), 0.05f), 0f);
			GraphBuilder.NodeRef block = b.Node("Building/Prism").From(atLocal, "Geometry", "Outline").From(bottom, "Value", "Bottom").From(M(b, "Subtract", top, bottom), "Value", "Height")
				.Set("Wall Color", colour ?? Concrete).Set("Top Color", colour ?? Concrete).Set("Bottom Color", colour ?? Concrete);
			return b.Node("Utility/Switch").Setting("Type", "Geometry").From(ground, "Is Hit", "Switch").From(block, "Mesh", "True").Label("Footing");
		}

		/// A Node Group's geometry moved to a place
		private static GraphBuilder.NodeRef Place(GraphBuilder b, GraphBuilder.NodeRef group, Vector3 at) =>
			b.Node("Geometry/Transform").Set("Translation", at).From(group, "Geometry", "Geometry").Label(group.Data.label);

		/// A node's first geometry output's name (Mesh, Geometry, Curve, Points, Instances)
		private static string GeometryPort(GraphBuilder.NodeRef node) =>
			NodeRegistry.Create(node.Data.type, node.Data).Outputs.Find(p => p.Kind == ValueKind.Geometry).Name;

		/// Joins any number of parts (their first geometry output, Curve for Sweep's input), in eights
		private static GraphBuilder.NodeRef Join(GraphBuilder b, params GraphBuilder.NodeRef[] parts)
		{
			if (parts.Length > 8)
			{
				List<GraphBuilder.NodeRef> groups = new List<GraphBuilder.NodeRef>();
				for (int i = 0; i < parts.Length; i += 8)
				{
					groups.Add(Join(b, parts.Skip(i).Take(8).ToArray()));
				}
				return Join(b, groups.ToArray());
			}

			GraphBuilder.NodeRef join = b.Node("Geometry/Join Geometry");
			for (int i = 0; i < parts.Length; i++)
			{
				join.From(parts[i], GeometryPort(parts[i]), "Geometry " + (i + 1));
			}
			return join;
		}

		private static GeometryGraph Save(string name, System.Action<GraphBuilder> build) => GeometryNodesExamples.CreateGraphAt($"{Folder}/{name}.asset", build);

		// ---- the contact sheet

		/// Far from everything else (the trees stand at x = 20 km, the village at z = 24 km)
		private static readonly Vector3 Far = new(-24000, 0, 0);

		/// Renders each landmark (seed 1, and a second seed for the ruins) from a three-quarter view, in a temporary
		/// scene with its own sun, camera and a ground collider, other scenes' lights off while it renders; tiles two
		/// across. Run it from an editor job (a few seconds). Returns "ok" and the path.
		public static string RenderSheet(string path, int tileWidth = 900, int tileHeight = 600)
		{
			Dictionary<string, GeometryGraph> graphs = Load();
			(string name, int seed, Vector3 eye, Vector3 look)[] shots = new (string name, int seed, Vector3 eye, Vector3 look)[]
			{
				("Weather Mast", 1, new Vector3(16, 9, -20), new Vector3(1, 9, 0)),
				("Seed Station", 1, new Vector3(14, 10, -18), new Vector3(0, 2.5f, 1)),
				("Solar Flower Array", 1, new Vector3(18, 14, -34), new Vector3(0, 6, 0)),
				("Landing Pad", 1, new Vector3(18, 16, -26), new Vector3(0, 0, 2)),
				("Ruin Site", 1, new Vector3(40, 34, -58), new Vector3(0, 0, 0)),
				("Ruin Site", 2, new Vector3(-12, 7, -20), new Vector3(-2, 1.5f, 8)),
			};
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

				Mesh ground = new Mesh { name = "Sheet ground" };
				meshes.Add(ground);
				Color grass = new Color(0.46f, 0.60f, 0.30f);
				const float g = 200;
				ground.vertices = new[] { new Vector3(-g, 0, -g), new Vector3(-g, 0, g), new Vector3(g, 0, g), new Vector3(g, 0, -g) };
				ground.normals = Enumerable.Repeat(Vector3.up, 4).ToArray();
				ground.colors = new[] { grass, grass, grass, grass };
				ground.triangles = new[] { 0, 1, 2, 0, 2, 3 };
				GameObject plane = Make("Ground");
				plane.transform.position = Far;
				plane.AddComponent<MeshFilter>().sharedMesh = ground;
				plane.AddComponent<MeshRenderer>().sharedMaterial = GeometryOutput.DefaultMaterial;
				BoxCollider box = plane.AddComponent<BoxCollider>();
				box.center = new Vector3(0, -0.5f, 0);
				box.size = new Vector3(2 * g, 1, 2 * g);
				Physics.SyncTransforms();

				Camera cam = Make("Camera").AddComponent<Camera>();
				cam.clearFlags = CameraClearFlags.SolidColor;
				cam.backgroundColor = new Color(0.62f, 0.76f, 0.88f);
				cam.fieldOfView = 45;
				cam.farClipPlane = 800;
				cam.scene = scene;
				RenderTexture rt = new RenderTexture(tileWidth, tileHeight, 24);
				cam.targetTexture = rt;
				int rows = (shots.Length + 1) / 2;
				Texture2D sheet = new Texture2D(tileWidth * 2, tileHeight * rows, TextureFormat.RGB24, false);
				for (int i = 0; i < shots.Length; i++)
				{
					(string name, int seed, Vector3 eye, Vector3 look) = shots[i];
					Dictionary<string, object> parameters = new Dictionary<string, object> { ["Seed"] = seed };
					if (name == "Ruin Site")
					{
						parameters["Site"] = Far;
					}
					// The kits are built at the origin: render them where the renderer would stand them
					Matrix4x4 place = name == "Ruin Site" ? Matrix4x4.identity : Matrix4x4.Translate(Far);
					GeometryOutput output = GeometryOutput.From(graphs[name].Evaluate(parameters, place));
					foreach (GeometryOutput.MeshPart part in output.Meshes)
					{
						meshes.Add(part.Mesh);
					}
					GameObject holder = Make(name + " " + seed);
					if (name != "Ruin Site")
					{
						holder.transform.position = Far;
					}
					output.Build(holder.transform, null, colliders: false);
					cam.transform.position = Far + eye;
					cam.transform.LookAt(Far + look);
					cam.Render();
					RenderTexture.active = rt;
					sheet.ReadPixels(new Rect(0, 0, tileWidth, tileHeight), (i % 2) * tileWidth, (rows - 1 - i / 2) * tileHeight);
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
