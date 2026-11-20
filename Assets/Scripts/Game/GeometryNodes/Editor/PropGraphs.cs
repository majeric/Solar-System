using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using GeometryNodes;
using GeometryNodes.Editor;

namespace Heliopause.GeometryNodes.Editor
{
	/// Street furniture, small props and wild ground detail as graphs, after Fair Weather's street props
	/// (TownGrammar.Props.cs) and Humble Abode's countryside. Props are built at real size, standing on y = 0 with their
	/// front towards +z (a bench's sitter looks that way) and their length along x; boats float with y = 0 at the
	/// waterline. Wild plants, rocks and crops stand at unit height (top at y = 1) so the landscape can scale them to a
	/// random height, as it does the trees. Each has a Seed input and, where one colour leads, a Colour input. Each
	/// part is a named group (a graph inside the graph), so the structure reads in the editor; repeated parts (a
	/// bench's slats, a fern's fronds) are one shape instanced on points. Nothing depends on where a prop stands, so
	/// the landscape can instance thousands.
	public static class PropGraphs
	{
		public const string PropsFolder = "Assets/GeometryNodes/Props";
		public const string WildFolder = "Assets/GeometryNodes/Wild";
		/// Shared parts the props load as node groups (Unit Height, Boat Hull)
		public const string PartsFolder = PropsFolder + "/Parts";

		public static readonly string[] Props =
		{
			"Terraced Planter Seat", "Garden Retaining Wall", "Lamp", "Bench", "Bin", "Planter", "Fingerpost", "Cafe Table", "Picnic Table", "Kiosk", "Canopy", "Shuttle Stop", "Hedge", "Rowboat", "Sailboat",
		};

		public static readonly string[] Wild =
		{
			"Fern", "Stump", "Mossy Log", "Rock", "Mossy Rock", "Reeds", "Tussock", "Pumpkin", "Sunflower", "Kale", "Tomato",
		};

		/// The landscape renderer's material slots: plain (white, metal, glass), dappled plants (leaves, wood, crops,
		/// moss), earthen stucco
		private const int Plain = 0, Dappled = 1;

		// Fair Weather's palette (TownGrammar.cs), and the countryside's
		public static readonly Color White = new(0.97f, 0.97f, 0.96f);
		public static readonly Color WarmWhite = new(0.95f, 0.92f, 0.86f);
		/// Cyan: only for transit, lights and railings
		public static readonly Color Accent = new(0.30f, 0.80f, 0.90f);
		/// Glass is alpha 0; a lamp's lantern is glass that lights at night
		public static readonly Color Glass = new(0.20f, 0.42f, 0.68f, 0);
		public static readonly Color Lantern = new(1.0f, 0.93f, 0.78f, 0);
		public static readonly Color Wood = new(0.56f, 0.41f, 0.28f);
		public static readonly Color Dark = new(0.20f, 0.21f, 0.23f);
		public static readonly Color Slate = new(0.36f, 0.38f, 0.42f);
		public static readonly Color Hedge = new(0.27f, 0.48f, 0.20f);
		public static readonly Color Garden = new(0.40f, 0.63f, 0.29f);
		public static readonly Color Stone = new(0.64f, 0.62f, 0.58f);
		public static readonly Color Bark = new(0.40f, 0.30f, 0.21f);
		public static readonly Color CutWood = new(0.80f, 0.66f, 0.46f);
		public static readonly Color Moss = new(0.40f, 0.54f, 0.22f);
		public static readonly Color Leaf = new(0.30f, 0.52f, 0.22f);
		public static readonly Color Frond = new(0.32f, 0.58f, 0.24f);
		public static readonly Color Reed = new(0.54f, 0.60f, 0.30f);
		public static readonly Color Cattail = new(0.40f, 0.26f, 0.16f);
		public static readonly Color Grass = new(0.46f, 0.64f, 0.28f);
		public static readonly Color DryGrass = new(0.78f, 0.74f, 0.46f);
		public static readonly Color PumpkinOrange = new(0.92f, 0.52f, 0.14f);
		public static readonly Color Petal = new(0.98f, 0.78f, 0.12f);
		public static readonly Color SeedHead = new(0.30f, 0.20f, 0.10f);
		public static readonly Color KaleGreen = new(0.30f, 0.46f, 0.40f);
		public static readonly Color TomatoRed = new(0.86f, 0.20f, 0.14f);

		/// The graph inputs declared so far (name: kind, default, tooltip), so a part's own graph can declare the
		/// ones it reads
		private static readonly Dictionary<string, (ValueKind Kind, object Value, string Tip)> Declared = new();

		/// True while CreateAll saves assets; false builds every graph in memory (tests, renders of unsaved code)
		private static bool _save;

		private static GeometryGraph _unitHeight, _hull;

		[MenuItem("Tools/Geometry Nodes/Create Prop Graphs")]
		public static void CreateAllMenu()
		{
			Dictionary<string, GeometryGraph> made = CreateAll();
			Debug.Log($"Made {made.Count} prop graphs in {PropsFolder} and {WildFolder}");
		}

		/// Makes (or remakes, keeping their asset ids) every prop and wild graph; save false builds them in memory
		/// only. Returns them by name.
		public static Dictionary<string, GeometryGraph> CreateAll(bool save = true)
		{
			_save = save;
			if (save)
			{
				Directory.CreateDirectory(PartsFolder);
				Directory.CreateDirectory(WildFolder);
			}

			_unitHeight = Make(PartsFolder, "Unit Height", UnitHeightGraph);
			_hull = Make(PartsFolder, "Boat Hull", BoatHull);
			Dictionary<string, GeometryGraph> all = new Dictionary<string, GeometryGraph>
			{
				["Terraced Planter Seat"] = Make(PropsFolder, "Terraced Planter Seat", TerracedPlanterSeat),
				["Garden Retaining Wall"] = Make(PropsFolder, "Garden Retaining Wall", GardenRetainingWall),
				["Lamp"] = Make(PropsFolder, "Lamp", Lamp),
				["Bench"] = Make(PropsFolder, "Bench", Bench),
				["Bin"] = Make(PropsFolder, "Bin", Bin),
				["Planter"] = Make(PropsFolder, "Planter", Planter),
				["Fingerpost"] = Make(PropsFolder, "Fingerpost", Fingerpost),
				["Cafe Table"] = Make(PropsFolder, "Cafe Table", CafeTable),
				["Picnic Table"] = Make(PropsFolder, "Picnic Table", PicnicTable),
				["Kiosk"] = Make(PropsFolder, "Kiosk", Kiosk),
				["Canopy"] = Make(PropsFolder, "Canopy", Canopy),
				["Shuttle Stop"] = Make(PropsFolder, "Shuttle Stop", ShuttleStop),
				["Hedge"] = Make(PropsFolder, "Hedge", HedgePiece),
				["Rowboat"] = Make(PropsFolder, "Rowboat", Rowboat),
				["Sailboat"] = Make(PropsFolder, "Sailboat", Sailboat),
				["Fern"] = Make(WildFolder, "Fern", Fern),
				["Stump"] = Make(WildFolder, "Stump", Stump),
				["Mossy Log"] = Make(WildFolder, "Mossy Log", MossyLog),
			};
			GeometryGraph rock = Make(WildFolder, "Rock", Rock);
			all["Rock"] = rock;
			all["Mossy Rock"] = Make(WildFolder, "Mossy Rock", b => MossyRock(b, rock));
			all["Reeds"] = Make(WildFolder, "Reeds", Reeds);
			all["Tussock"] = Make(WildFolder, "Tussock", Tussock);
			all["Pumpkin"] = Make(WildFolder, "Pumpkin", Pumpkin);
			all["Sunflower"] = Make(WildFolder, "Sunflower", Sunflower);
			all["Kale"] = Make(WildFolder, "Kale", Kale);
			all["Tomato"] = Make(WildFolder, "Tomato", Tomato);
			if (save)
			{
				AssetDatabase.SaveAssets();
			}
			return all;
		}

		public static GeometryGraph Load(string name) =>
			AssetDatabase.LoadAssetAtPath<GeometryGraph>(global::GeometryNodes.GraphFolders.Resolve($"{(Array.IndexOf(Wild, name) >= 0 ? WildFolder : PropsFolder)}/{name}.asset"));

		private static GeometryGraph Make(string folder, string name, Action<GraphBuilder> build)
		{
			Declared.Clear();
			if (_save)
			{
				return GeometryNodesExamples.CreateGraphAt($"{folder}/{name}.asset", build);
			}
			GraphBuilder b = GraphBuilder.New(name);
			b.Graph.hideFlags = HideFlags.DontSave;
			build(b);
			return b.Graph;
		}


		[MenuItem("Tools/Geometry Nodes/Create Landscaping Props")]
		public static void CreateLandscapingProps()
		{
			_save = true;
			Make(PropsFolder, "Terraced Planter Seat", TerracedPlanterSeat);
			Make(PropsFolder, "Garden Retaining Wall", GardenRetainingWall);
			AssetDatabase.SaveAssets();
		}

		private static GraphBuilder.NodeRef LandscapeSolid(GraphBuilder b, Vector3 size, Vector3 centre, Color colour, string name)
		{
			GraphBuilder.NodeRef mesh = Paint(b, Move(b, Box(b, size), centre), colour);
			return b.Node("Geometry/Box Collider").Set("Name", name).From(mesh, Out(mesh), "Geometry");
		}

		private static void TerracedPlanterSeat(GraphBuilder b)
		{
			Seed(b);
			Colour(b, Hedge, "The clipped planting");
			// A 46 cm seat and a raised bed behind it keep the planting clear of the sitter.
			GraphBuilder.NodeRef baseWall = Part(b, "Seat Plinth", p => LandscapeSolid(p,
				new Vector3(3.6f, 0.40f, 0.56f), new Vector3(0, 0.20f, 0.55f), White, "Seat plinth"));
			GraphBuilder.NodeRef slats = Part(b, "Timber Seat", p => Slot(p, Row(p,
				Paint(p, Box(p, new Vector3(3.56f, 0.06f, 0.12f)), Wood), 4,
				new Vector3(0, 0.43f, 0.34f), new Vector3(0, 0.43f, 0.76f), "Seat slats"), Dappled));
			GraphBuilder.NodeRef bed = Part(b, "Raised Bed", p => LandscapeSolid(p,
				new Vector3(3.6f, 0.85f, 0.9f), new Vector3(0, 0.425f, -0.17f), White, "Raised bed"));
			GraphBuilder.NodeRef soil = Part(b, "Planting Surface", p => Slot(p, Paint(p,
				Move(p, Box(p, new Vector3(3.34f, 0.025f, 0.65f)), new Vector3(0, 0.856f, -0.17f)), Bark), Dappled));
			GraphBuilder.NodeRef plants = Part(b, "Clipped Shrubs", p => Slot(p, Row(p,
				Paint(p, Bevelled(p, new Vector3(0.86f, 0.38f, 0.48f), 0.10f), "Colour"), 3,
				new Vector3(-1.08f, 1.05f, -0.17f), new Vector3(1.08f, 1.05f, -0.17f), "Shrubs"), Dappled));
			b.Output(Join(b, baseWall, slats, bed, soil, plants));
		}

		private static void GardenRetainingWall(GraphBuilder b)
		{
			Seed(b);
			Colour(b, Stone, "The retaining wall stone");
			GraphBuilder.NodeRef wall = Part(b, "Stone Wall", p =>
			{
				GraphBuilder.NodeRef mesh = Paint(p, Move(p, Box(p, new Vector3(3.6f, 0.84f, 0.4f)),
					new Vector3(0, 0.42f, 0)), "Colour");
				return p.Node("Geometry/Box Collider").Set("Name", "Retaining wall").From(mesh, Out(mesh), "Geometry");
			});
			GraphBuilder.NodeRef cap = Part(b, "White Coping", p => LandscapeSolid(p,
				new Vector3(3.6f, 0.10f, 0.52f), new Vector3(0, 0.89f, 0), White, "Coping"));
			GraphBuilder.NodeRef courses = Part(b, "Stone Courses", p => Row(p,
				Paint(p, Box(p, new Vector3(3.6f, 0.018f, 0.012f)), Slate), 3,
				new Vector3(0, 0.21f, 0.202f), new Vector3(0, 0.63f, 0.202f), "Course joints"));
			b.Output(Join(b, wall, cap, courses));
		}

		// ---- street furniture

		/// Fair Weather's lamp: a slim white pole on a foot, a cyan collar at hand height, and the "Halo", a thin
		/// white disc 4.4 m up whose underside is the lantern (glass that lights at night) with a cyan rim; a real
		/// warm light just under it
		private static void Lamp(GraphBuilder b)
		{
			Seed(b);
			Param(b, "Light Colour", ValueKind.Color, PointLightNode.WarmWhite, "The lamp's light");
			GraphBuilder.NodeRef pole = Part(b, "Pole", p => Slot(p, Join(p,
				Paint(p, Move(p, Frustum(p, 8, 0.16f, 0.12f, 0.3f), new Vector3(0, 0.15f, 0)), White),
				Paint(p, Move(p, Frustum(p, 8, 0.075f, 0.045f, 4.1f), new Vector3(0, 2.35f, 0)), White)), Plain));
			GraphBuilder.NodeRef collar = Part(b, "Collar", p => Paint(p, Move(p, Cyl(p, 8, 0.08f, 0.1f), new Vector3(0, 0.95f, 0)), Accent));
			GraphBuilder.NodeRef halo = Part(b, "Halo", p => Join(p,
				Paint(p, Move(p, Cyl(p, 16, 0.42f, 0.07f), new Vector3(0, 4.435f, 0)), White),
				Paint(p, Move(p, Cyl(p, 16, 0.36f, 0.012f), new Vector3(0, 4.394f, 0)), Lantern).Label("Lantern"),
				Paint(p, Move(p, Cyl(p, 16, 0.43f, 0.03f), new Vector3(0, 4.435f, 0)), Accent).Label("Rim")));
			GraphBuilder.NodeRef light = b.Node("Geometry/Point Light").Set("Position", new Vector3(0, 4.25f, 0)).FromInput("Light Colour", "Color")
				.Set("Range", 14f).Set("Intensity", 1.2f).From(Join(b, pole, collar, halo), "Geometry", "Geometry").Label("Lamp light");
			b.Output(light);
		}

		/// A wooden bench 1.8 m long (a little longer or shorter by seed): four seat slats and three back slats on
		/// dark iron frames
		private static void Bench(GraphBuilder b)
		{
			Seed(b);
			Colour(b, Wood, "The slats' wood");
			GraphBuilder.NodeRef seat = Part(b, "Seat Slats", p => Row(p, Slot(p, Paint(p, Box(p, new Vector3(1.8f, 0.04f, 0.1f)), "Colour"), Dappled), 4,
				new Vector3(0, 0.46f, -0.17f), new Vector3(0, 0.46f, 0.17f), "Slats"));
			GraphBuilder.NodeRef back = Part(b, "Back Slats", p => Row(p, Slot(p, Paint(p, Box(p, new Vector3(1.8f, 0.09f, 0.035f)), "Colour"), Dappled), 3,
				new Vector3(0, 0.6f, -0.25f), new Vector3(0, 0.86f, -0.3f), "Slats"));
			GraphBuilder.NodeRef frames = Part(b, "Frames", p => Join(p,
				Row(p, Paint(p, Box(p, new Vector3(0.06f, 0.44f, 0.42f)), Dark), 2, new Vector3(-0.75f, 0.22f, -0.02f), new Vector3(0.75f, 0.22f, -0.02f), "Legs"),
				Row(p, Paint(p, Box(p, new Vector3(0.05f, 0.46f, 0.04f)), Dark), 2, new Vector3(-0.75f, 0.69f, -0.27f), new Vector3(0.75f, 0.69f, -0.27f), "Back posts")));
			F length = Vec(b, Rand(b, 0.9f, 1.15f, 1), null, null, Vector3.one);
			b.Output(b.Node("Geometry/Transform").From(Join(b, seat, back, frames), "Geometry", "Geometry").From(length.Node, length.Port, "Scale").Label("Length by seed"));
		}

		/// A dark bin, a little wider at the top, with a slate lid
		private static void Bin(GraphBuilder b)
		{
			Seed(b);
			Colour(b, Dark, "The bin's body");
			b.Output(Join(b,
				Paint(b, Move(b, Frustum(b, 8, 0.22f, 0.25f, 0.78f), new Vector3(0, 0.39f, 0)), "Colour").Label("Body"),
				Paint(b, Move(b, Cyl(b, 8, 0.265f, 0.05f), new Vector3(0, 0.8f, 0)), Slate).Label("Lid")));
		}

		/// A white planter box with a planted top and a clipped hedge cube in it (its height by seed)
		private static void Planter(GraphBuilder b)
		{
			Seed(b);
			Colour(b, Hedge, "The hedge's green");
			GraphBuilder.NodeRef box = Part(b, "Box", p => Join(p,
				Paint(p, Move(p, Bevelled(p, new Vector3(1.8f, 0.6f, 1.8f), 0.12f), new Vector3(0, 0.3f, 0)), White),
				Slot(p, Paint(p, Move(p, Box(p, new Vector3(1.6f, 0.02f, 1.6f)), new Vector3(0, 0.6f, 0)), Garden), Dappled).Label("Soil and planting")));
			F height = Vec(b, null, Rand(b, 0.8f, 1.15f, 2), null, Vector3.one);
			GraphBuilder.NodeRef clipped = b.Node("Geometry/Transform").From(Move(b, Bevelled(b, new Vector3(1.0f, 0.7f, 1.0f), 0.1f), new Vector3(0, 0.35f, 0)), "Geometry", "Geometry")
				.From(height.Node, height.Port, "Scale").Label("Height by seed");
			GraphBuilder.NodeRef hedge = b.Node("Geometry/Transform").Set("Translation", new Vector3(0, 0.6f, 0)).From(Slot(b, Paint(b, clipped, "Colour"), Dappled), "Geometry", "Geometry").Label("Hedge");
			b.Output(Join(b, box, hedge));
		}

		/// A wooden fingerpost: a post with a pointed cap and two or three arms (by seed) pointing along the eight
		/// compass directions
		private static void Fingerpost(GraphBuilder b)
		{
			Seed(b);
			Colour(b, Wood, "The post's wood");
			GraphBuilder.NodeRef post = Part(b, "Post", p => Join(p,
				Paint(p, Move(p, Box(p, new Vector3(0.12f, 2.4f, 0.12f)), new Vector3(0, 1.2f, 0)), "Colour"),
				Paint(p, Move(p, Frustum(p, 4, 0.1f, 0, 0.12f), new Vector3(0, 2.46f, 0), null, new Vector3(0, 45, 0)), "Colour")));
			GraphBuilder.NodeRef arms = Part(b, "Arms", p =>
			{
				GraphBuilder.NodeRef arm = Paint(p, Move(p, Box(p, new Vector3(0.8f, 0.17f, 0.035f)), new Vector3(0.48f, 0, 0)), "Colour");
				F height = Add(p, Mul(p, Index(p), -0.27f), 2.15f);
				GraphBuilder.NodeRef spots = p.Node("Mesh/Points").From(RandInt(p, 2, 3, 3).Node, "Value", "Count").From(Vec(p, null, height, null, Vector3.zero).Node, "Vector", "Position");
				GraphBuilder.NodeRef heading = p.Node("Utility/Math").Setting("Operation", "Snap").From(Rand(p, 0, 360, 4).Node, "Value", "A").Set("B", 45f).Label("Compass directions");
				return Realize(p, Instance(p, spots, "Points", arm, Vec(p, null, new F(heading, "Value"), null, Vector3.zero)));
			});
			b.Output(Slot(b, Join(b, post, arms), Dappled));
		}

		/// A café table: a white pedestal table, three wooden stools round it (a little off even by seed) and, for
		/// half the seeds, a parasol in the Colour
		private static void CafeTable(GraphBuilder b)
		{
			Seed(b);
			Colour(b, WarmWhite, "The parasol");
			GraphBuilder.NodeRef table = Part(b, "Table", p => Join(p,
				Paint(p, Move(p, Cyl(p, 12, 0.25f, 0.03f), new Vector3(0, 0.015f, 0)), White),
				Paint(p, Move(p, Cyl(p, 6, 0.05f, 0.72f), new Vector3(0, 0.36f, 0)), White),
				Paint(p, Move(p, Cyl(p, 12, 0.45f, 0.04f), new Vector3(0, 0.74f, 0)), White)));
			GraphBuilder.NodeRef stools = Part(b, "Stools", p =>
			{
				GraphBuilder.NodeRef stool = Join(p,
					Slot(p, Paint(p, Move(p, Cyl(p, 8, 0.2f, 0.04f), new Vector3(0, 0.44f, 0.8f)), Wood), Dappled),
					Paint(p, Move(p, Cyl(p, 5, 0.03f, 0.42f), new Vector3(0, 0.21f, 0.8f)), White));
				GraphBuilder.NodeRef spots = p.Node("Mesh/Points").Set("Count", 3);
				F turn = AddF(p, Mul(p, Index(p), 120), Rand(p, -15, 15, 5));
				return Realize(p, Instance(p, spots, "Points", stool, Vec(p, null, turn, null, Vector3.zero)));
			});
			GraphBuilder.NodeRef parasol = Part(b, "Parasol", p => Join(p,
				Paint(p, Move(p, Cyl(p, 5, 0.03f, 1.64f), new Vector3(0, 1.58f, 0)), White),
				Paint(p, Move(p, Frustum(p, 12, 1.3f, 0.05f, 0.45f), new Vector3(0, 2.325f, 0)), "Colour")));
			GraphBuilder.NodeRef shade = b.Node("Utility/Switch").Setting("Type", "Geometry").From(RandBool(b, 0.5f, 6).Node, "Value", "Switch").From(parasol, "Geometry", "True").Label("Parasol for half");
			b.Output(Join(b, table, stools, shade));
		}

		/// A wooden picnic table: five planks on top, a bench plank each side, solid end boards
		private static void PicnicTable(GraphBuilder b)
		{
			Seed(b);
			Colour(b, Wood, "The planks' wood");
			GraphBuilder.NodeRef top = Part(b, "Top", p => Row(p, Paint(p, Box(p, new Vector3(1.8f, 0.05f, 0.15f)), "Colour"), 5, new Vector3(0, 0.75f, -0.32f), new Vector3(0, 0.75f, 0.32f), "Planks"));
			GraphBuilder.NodeRef seats = Part(b, "Seats", p => Row(p, Paint(p, Box(p, new Vector3(1.8f, 0.05f, 0.28f)), "Colour"), 2, new Vector3(0, 0.445f, -0.7f), new Vector3(0, 0.445f, 0.7f), "Seats"));
			GraphBuilder.NodeRef ends = Part(b, "End Boards", p => Row(p, Paint(p, Box(p, new Vector3(0.08f, 0.72f, 1.4f)), "Colour"), 2, new Vector3(-0.7f, 0.36f, 0), new Vector3(0.7f, 0.36f, 0), "Ends"));
			b.Output(Slot(b, Join(b, top, seats, ends), Dappled));
		}

		/// Fair Weather's kiosk pod: a stone plinth, a glass drum, a thick white rim, a cyan band and a white dome,
		/// a white door frame at the front and a counter inside
		private static void Kiosk(GraphBuilder b)
		{
			Seed(b);
			GraphBuilder.NodeRef plinth = Part(b, "Plinth", p => Paint(p, Move(p, Frustum(p, 20, 3.0f, 2.9f, 0.25f), new Vector3(0, 0.125f, 0)), Stone));
			GraphBuilder.NodeRef drum = Part(b, "Glass Drum", p => Paint(p, Move(p, Cyl(p, 20, 2.2f, 2.35f, false), new Vector3(0, 1.425f, 0)), Glass));
			GraphBuilder.NodeRef rim = Part(b, "Rim", p => Paint(p, Revolve(p, "2.1,2.6,0; 3.0,2.6,0; 3.1,2.72,0; 3.1,3.0,0; 2.98,3.15,0; 2.1,3.15,0", true, 20), White));
			GraphBuilder.NodeRef band = Part(b, "Band", p => Paint(p, Move(p, Cyl(p, 20, 2.0f, 0.15f), new Vector3(0, 3.225f, 0)), Accent));
			GraphBuilder.NodeRef dome = Part(b, "Dome", p => Paint(p, Revolve(p, "2.0,3.3,0; 1.7,3.72,0; 1.0,4.05,0; 0,4.18,0", false, 16), White));
			GraphBuilder.NodeRef door = Part(b, "Door", p => Paint(p, Join(p,
				Row(p, Box(p, new Vector3(0.12f, 2.2f, 0.2f)), 2, new Vector3(-0.65f, 1.35f, 2.2f), new Vector3(0.65f, 1.35f, 2.2f), "Jambs"),
				Move(p, Box(p, new Vector3(1.42f, 0.12f, 0.2f)), new Vector3(0, 2.45f, 2.2f))), White));
			GraphBuilder.NodeRef counter = Part(b, "Counter", p => Paint(p, Move(p, Box(p, new Vector3(2.4f, 1.0f, 0.6f)), new Vector3(0, 0.75f, -1.2f)), WarmWhite));
			b.Output(Join(b, plinth, drum, rim, band, dome, door, counter));
		}

		/// Fair Weather's canopy: a low white band of roof sweeping in a curve over 24 m, planted on top, on slender
		/// white columns; its shrubs sized by seed
		private static void Canopy(GraphBuilder b)
		{
			Seed(b);
			Colour(b, Garden, "The planting on top");
			GraphBuilder.NodeRef roof = Part(b, "Roof", p =>
			{
				GraphBuilder.NodeRef grid = p.Node("Mesh/Grid").Set("Size X", 24f).Set("Size Y", 5.5f).Set("Vertices X", 17).Set("Vertices Y", 2);
				GraphBuilder.NodeRef bent = p.Node("Geometry/Set Position").From(grid, "Mesh", "Geometry").From(Bend(p).Node, "Vector", "Offset").Label("Curved in plan");
				GraphBuilder.NodeRef underside = Move(p, bent, new Vector3(0, 3.6f, 0));
				GraphBuilder.NodeRef slab = p.Node("Mesh/Extrude Faces").From(underside, "Geometry", "Mesh").Set("Offset Scale", 0.35f).Label("Roof slab");
				GraphBuilder.NodeRef white = Paint(p, slab, White);
				GraphBuilder.NodeRef planted = p.Node("Mesh/Set Color").From(white, "Geometry", "Geometry").From(slab, "Top", "Selection").FromInput("Colour", "Color").Label("Planted top");
				GraphBuilder.NodeRef dappled = p.Node("Mesh/Set Material").Set("Material Index", Dappled).From(planted, "Geometry", "Geometry").From(slab, "Top", "Selection");
				GraphBuilder.NodeRef below = Paint(p, p.Node("Mesh/Flip Faces").From(underside, "Geometry", "Mesh"), White).Label("Soffit");
				return Join(p, dappled, below);
			});
			GraphBuilder.NodeRef columns = Part(b, "Columns", p =>
			{
				GraphBuilder.NodeRef column = Paint(p, Move(p, Cyl(p, 6, 0.12f, 3.6f), new Vector3(0, 1.8f, 0)), White);
				return Realize(p, Instance(p, AlongBend(p, -10, 10, 5, -1.8f), "Geometry", column, Vec(p, null, null, null, Vector3.zero)));
			});
			GraphBuilder.NodeRef shrubs = Part(b, "Shrubs", p =>
			{
				GraphBuilder.NodeRef shrub = Slot(p, Paint(p, Move(p, Ico(p, 0.6f, 0), new Vector3(0, 4.1f, 0), new Vector3(1, 0.6f, 1)), "Colour"), Dappled);
				F size = Rand(p, 0.7f, 1.2f, 7);
				return Realize(p, Instance(p, AlongBend(p, -9, 9, 5, 0), "Geometry", shrub, Vec(p, null, null, null, Vector3.zero), Vec(p, size, new F(One(p), "Value"), size, Vector3.one)));
			});
			b.Output(Join(b, roof, columns, shrubs));
		}

		/// A shuttle stop: a long wooden bench under a white vault on two posts, and a cyan sign panel (transit) on
		/// its own post
		private static void ShuttleStop(GraphBuilder b)
		{
			Seed(b);
			Colour(b, Wood, "The bench's wood");
			GraphBuilder.NodeRef bench = Part(b, "Bench", p => Join(p,
				Slot(p, Paint(p, Move(p, Box(p, new Vector3(3.6f, 0.06f, 0.5f)), new Vector3(0, 0.45f, -0.6f)), "Colour"), Dappled),
				Row(p, Paint(p, Box(p, new Vector3(0.08f, 0.42f, 0.4f)), Dark), 2, new Vector3(-1.5f, 0.21f, -0.6f), new Vector3(1.5f, 0.21f, -0.6f), "Legs")));
			GraphBuilder.NodeRef vault = Part(b, "Vault", p =>
			{
				// A tube lying along x, its lower half deleted; a smaller flipped copy is the inside
				GraphBuilder.NodeRef tube = Move(p, Cyl(p, 12, 1, 1, false), Vector3.zero, null, new Vector3(0, 0, 90));
				GraphBuilder.NodeRef low = p.Node("Utility/Compare").Setting("Operation", "Less Than").Set("B", 0f).From(Sep(p, p.Node("Input/Position"), "Position").Node, "Y", "A");
				GraphBuilder.NodeRef arch = p.Node("Geometry/Delete Geometry").Setting("Domain", "Face").From(tube, "Geometry", "Geometry").From(low, "Result", "Selection").Label("Upper half");
				GraphBuilder.NodeRef inside = p.Node("Mesh/Flip Faces").From(Move(p, arch, Vector3.zero, new Vector3(1, 0.96f, 0.96f)), "Geometry", "Mesh");
				return Paint(p, Move(p, Join(p, arch, inside), new Vector3(0, 2.4f, -0.4f), new Vector3(4.4f, 0.7f, 1.3f)), White);
			});
			GraphBuilder.NodeRef posts = Part(b, "Posts", p => Paint(p, Row(p, Move(p, Cyl(p, 6, 0.06f, 3.0f), new Vector3(0, 1.5f, 0)), 2, new Vector3(-2.0f, 0, -0.9f), new Vector3(2.0f, 0, -0.9f), "Posts"), White));
			GraphBuilder.NodeRef sign = Part(b, "Sign", p => Join(p,
				Paint(p, Move(p, Cyl(p, 6, 0.07f, 2.8f), new Vector3(2.6f, 1.4f, 0.6f)), White),
				Paint(p, Move(p, Box(p, new Vector3(0.6f, 0.6f, 0.08f)), new Vector3(2.6f, 2.6f, 0.6f)), Accent).Label("Transit sign")));
			b.Output(Join(b, bench, vault, posts, sign));
		}

		/// A 6 m piece of clipped hedge, a little lumpy, its height by seed
		private static void HedgePiece(GraphBuilder b)
		{
			Seed(b);
			Colour(b, Hedge, "The hedge's green");
			GraphBuilder.NodeRef block = Move(b, b.Node("Mesh/Subdivide Mesh").Set("Level", 2).From(Box(b, new Vector3(6, 1, 0.9f)), "Mesh", "Mesh"), new Vector3(0, 0.5f, 0));
			GraphBuilder.NodeRef lump = b.Node("Utility/Vector Math").Setting("Operation", "Scale").From(b.Node("Input/Normal"), "Normal", "A").From(Rand(b, -0.04f, 0.05f, 8).Node, "Value", "Scale");
			GraphBuilder.NodeRef aboveFoot = b.Node("Utility/Compare").Setting("Operation", "Greater Than").Set("B", 0.01f).From(Sep(b, b.Node("Input/Position"), "Position").Node, "Y", "A");
			GraphBuilder.NodeRef lumpy = b.Node("Geometry/Set Position").From(block, "Geometry", "Geometry").From(aboveFoot, "Result", "Selection").From(lump, "Vector", "Offset").Label("Clipped, a little lumpy");
			F height = Vec(b, null, Rand(b, 0.85f, 1.1f, 9), null, Vector3.one);
			GraphBuilder.NodeRef sized = b.Node("Geometry/Transform").From(lumpy, "Geometry", "Geometry").From(height.Node, height.Port, "Scale").Label("Height by seed");
			b.Output(Slot(b, Paint(b, sized, "Colour"), Dappled));
		}

		/// A rowboat: the shared hull (3.6-4.8 m by seed) with two oars inside
		private static void Rowboat(GraphBuilder b)
		{
			Seed(b);
			Colour(b, White, "The hull");
			F length = Rand(b, 1.8f, 2.4f, 10);
			GraphBuilder.NodeRef hull = b.Node("Group/Node Group").Set("Graph", _hull).From(length.Node, length.Port, "Length").Set("Beam", 0.7f).FromInput("Colour", "Colour").Label("Hull");
			GraphBuilder.NodeRef oars = Part(b, "Oars", p => Slot(p, Paint(p, Row(p, Move(p, Box(p, new Vector3(2.4f, 0.03f, 0.1f)), Vector3.zero, null, new Vector3(0, 4, 0)), 2,
				new Vector3(0, 0.3f, -0.2f), new Vector3(0, 0.3f, 0.2f), "Oars"), Wood), Dappled));
			b.Output(Join(b, hull, oars));
		}

		/// A sailboat: the shared hull (6.4-8.4 m by seed), a mast twice its half length high and a white sail
		private static void Sailboat(GraphBuilder b)
		{
			Seed(b);
			Colour(b, White, "The hull");
			F length = Rand(b, 3.2f, 4.2f, 11);
			GraphBuilder.NodeRef hull = b.Node("Group/Node Group").Set("Graph", _hull).From(length.Node, length.Port, "Length").Set("Beam", 1.0f).FromInput("Colour", "Colour").Label("Hull");
			GraphBuilder.NodeRef mast = Part(b, "Mast", p =>
			{
				F top = Mul(p, Rand(p, 3.2f, 4.2f, 11), 2.2f);
				F tall = Vec(p, null, Add(p, top, -0.3f), null, Vector3.one);
				GraphBuilder.NodeRef pole = p.Node("Geometry/Transform").From(Move(p, Frustum(p, 6, 0.06f, 0.04f, 1), new Vector3(0, 0.5f, 0)), "Geometry", "Geometry").From(tall.Node, tall.Port, "Scale");
				return Paint(p, Move(p, pole, new Vector3(0, 0.3f, 0)), White);
			});
			GraphBuilder.NodeRef sail = Part(b, "Sail", p =>
			{
				// A right triangle from the mast's foot to its top and back along the boom: one face each side
				GraphBuilder.NodeRef outline = p.Node("Curve/Curve From Points").Setting("Cyclic", true).Set("Points", "0,0,0; 0,1,0; -1,0,0");
				GraphBuilder.NodeRef face = p.Node("Curve/Fill Curve").From(outline, "Curve", "Curve");
				GraphBuilder.NodeRef twoSided = Join(p, face, p.Node("Mesh/Flip Faces").From(face, "Mesh", "Mesh"));
				F length2 = Rand(p, 3.2f, 4.2f, 11);
				F size = Vec(p, Mul(p, length2, 0.9f), Add(p, Mul(p, length2, 2.1f), -0.9f), null, Vector3.one);
				GraphBuilder.NodeRef sized = p.Node("Geometry/Transform").From(twoSided, "Geometry", "Geometry").From(size.Node, size.Port, "Scale");
				return Paint(p, Move(p, sized, new Vector3(-0.08f, 0.9f, 0)), WarmWhite);
			});
			b.Output(Join(b, hull, mast, sail));
		}

		/// The boats' hull at unit size, scaled by Length (half its length) and Beam (half its width): the bottom of
		/// a sphere, pinched to a bow at +x, its gunwale 0.45 m above the water and keel 0.3 m below; the inside a
		/// flipped copy in wood, two thwarts across
		private static void BoatHull(GraphBuilder b)
		{
			Param(b, "Length", ValueKind.Float, 2.2f, "Half the hull's length (m)");
			Param(b, "Beam", ValueKind.Float, 0.7f, "Half the hull's width (m)");
			Colour(b, White, "The hull's outside");
			Param(b, "Inner Colour", ValueKind.Color, Wood, "The hull's inside");
			GraphBuilder.NodeRef sphere = b.Node("Mesh/UV Sphere").Set("Segments", 12).Set("Rings", 6).Set("Radius", 1f);
			GraphBuilder.NodeRef high = b.Node("Utility/Compare").Setting("Operation", "Greater Than").Set("B", 0.01f).From(Sep(b, b.Node("Input/Position"), "Position").Node, "Y", "A");
			GraphBuilder.NodeRef bowl = b.Node("Geometry/Delete Geometry").Setting("Domain", "Point").From(sphere, "Mesh", "Geometry").From(high, "Result", "Selection").Label("Bottom half");
			// Narrower towards the bow: z times 1 at the middle, 0.12 at the bow
			F position = Sep(b, b.Node("Input/Position"), "Position");
			GraphBuilder.NodeRef narrow = b.Node("Utility/Map Range").From(position.Node, "X", "Value").Set("From Min", 0f).Set("From Max", 1f).Set("To Min", 1f).Set("To Max", 0.12f);
			GraphBuilder.NodeRef z = b.Node("Utility/Math").Setting("Operation", "Multiply").From(position.Node, "Z", "A").From(narrow, "Result", "B");
			GraphBuilder.NodeRef pinched = b.Node("Geometry/Set Position").From(bowl, "Geometry", "Geometry")
				.From(b.Node("Utility/Combine XYZ").From(position.Node, "X", "X").From(position.Node, "Y", "Y").From(z, "Value", "Z"), "Vector", "Position").Label("Bow");
			GraphBuilder.NodeRef outside = Paint(b, pinched, "Colour");
			GraphBuilder.NodeRef inside = b.Node("Mesh/Set Color").FromInput("Inner Colour", "Color")
				.From(b.Node("Mesh/Flip Faces").From(Move(b, pinched, Vector3.zero, new Vector3(0.96f, 0.94f, 0.94f)), "Geometry", "Mesh"), "Mesh", "Geometry").Label("Inside");
			GraphBuilder.NodeRef thwarts = b.Node("Mesh/Set Color").FromInput("Inner Colour", "Color")
				.From(Row(b, Box(b, new Vector3(0.1f, 0.06f, 1.6f)), 2, new Vector3(-0.35f, -0.25f, 0), new Vector3(0.2f, -0.25f, 0), "Thwarts"), "Geometry", "Geometry");
			GraphBuilder.NodeRef size = b.Node("Utility/Combine XYZ").FromInput("Length", "X").Set("Y", 0.75f).FromInput("Beam", "Z");
			GraphBuilder.NodeRef hull = b.Node("Geometry/Transform").Set("Translation", new Vector3(0, 0.45f, 0)).From(Join(b, outside, inside, thwarts), "Geometry", "Geometry").From(size, "Vector", "Scale");
			b.Output(Slot(b, hull, Plain));
		}

		// ---- wild ground detail and crops (unit height)

		/// A fern: nine to thirteen flat fronds (by seed) fanning out of the ground at different angles
		private static void Fern(GraphBuilder b)
		{
			Seed(b);
			Colour(b, Frond, "The fronds' green");
			GraphBuilder.NodeRef fronds = Part(b, "Fronds", p =>
			{
				GraphBuilder.NodeRef frond = Paint(p, Move(p, Frustum(p, 6, 0.11f, 0, 1, false), new Vector3(0, 0.5f, 0)), "Colour");
				GraphBuilder.NodeRef flat = Move(p, frond, Vector3.zero, new Vector3(1, 1, 0.25f));
				GraphBuilder.NodeRef spots = p.Node("Mesh/Points").From(RandInt(p, 9, 13, 12).Node, "Value", "Count");
				F tilt = Rand(p, 32, 68, 13);
				F heading = AddF(p, Mul(p, Index(p), 137.5f), Rand(p, -10, 10, 14));
				F size = Rand(p, 0.7f, 1.05f, 15);
				return Realize(p, Instance(p, spots, "Points", flat, Vec(p, tilt, heading, null, Vector3.zero), Vec(p, size, size, size, Vector3.one)));
			});
			b.Output(UnitHeight(b, Slot(b, fronds, Dappled)));
		}

		/// A tree stump: a tapering trunk with a pale cut top, five root flares round its foot (no splinter on the cut: Majeric's review,
		/// "remove this spike")
		private static void Stump(GraphBuilder b)
		{
			Seed(b);
			Colour(b, Bark, "The bark");
			GraphBuilder.NodeRef trunk = Part(b, "Trunk", p => Join(p,
				Paint(p, Move(p, Frustum(p, 9, 0.62f, 0.5f, 0.8f), new Vector3(0, 0.4f, 0)), "Colour"),
				Paint(p, Move(p, Cyl(p, 9, 0.47f, 0.04f), new Vector3(0, 0.81f, 0)), CutWood).Label("Cut top")));
			GraphBuilder.NodeRef roots = Part(b, "Roots", p =>
			{
				GraphBuilder.NodeRef root = Paint(p, Move(p, Frustum(p, 4, 0.17f, 0, 0.75f), new Vector3(0, 0.1f, 0.5f), new Vector3(1, 1, 0.6f), new Vector3(96, 0, 0)), "Colour");
				GraphBuilder.NodeRef spots = p.Node("Mesh/Points").Set("Count", 5);
				F heading = AddF(p, Mul(p, Index(p), 72), Rand(p, -20, 20, 16));
				return Realize(p, Instance(p, spots, "Points", root, Vec(p, null, heading, null, Vector3.zero)));
			});
			b.Output(UnitHeight(b, Slot(b, Join(b, trunk, roots), Dappled)));
		}

		/// A fallen log, 3.5-5 times as long as it is thick (by seed), cut ends pale, moss along its top, a branch
		/// stub
		private static void MossyLog(GraphBuilder b)
		{
			Seed(b);
			Colour(b, Bark, "The bark");
			Param(b, "Moss Colour", ValueKind.Color, Moss, "The moss");
			F length = Vec(b, Rand(b, 3.5f, 5f, 17), null, null, Vector3.one);
			GraphBuilder.NodeRef log = Part(b, "Log", p =>
			{
				GraphBuilder.NodeRef cyl = Cyl(p, 8, 0.5f, 1);
				GraphBuilder.NodeRef ends = p.Node("Utility/Boolean Math").Setting("Operation", "Or").From(cyl, "Top", "A").From(cyl, "Bottom", "B");
				GraphBuilder.NodeRef cut = p.Node("Mesh/Set Color").Set("Color", CutWood).From(Paint(p, cyl, "Colour"), "Geometry", "Geometry").From(ends, "Result", "Selection").Label("Cut ends");
				return Move(p, cut, new Vector3(0, 0.5f, 0), null, new Vector3(0, 0, 90));
			});
			GraphBuilder.NodeRef moss = Part(b, "Moss", p =>
			{
				GraphBuilder.NodeRef sleeve = Move(p, Cyl(p, 8, 0.53f, 0.75f, false), new Vector3(0, 0.5f, 0), null, new Vector3(0, 0, 90));
				GraphBuilder.NodeRef facingDown = p.Node("Utility/Compare").Setting("Operation", "Less Than").Set("B", 0.3f).From(Sep(p, p.Node("Input/Normal"), "Normal").Node, "Y", "A");
				GraphBuilder.NodeRef top = p.Node("Geometry/Delete Geometry").Setting("Domain", "Face").From(sleeve, "Geometry", "Geometry").From(facingDown, "Result", "Selection").Label("Only the top");
				return Paint(p, top, "Moss Colour");
			});
			GraphBuilder.NodeRef stub = Paint(b, Move(b, Frustum(b, 5, 0.12f, 0.06f, 0.5f), new Vector3(0.2f, 0.95f, 0.15f), null, new Vector3(20, 0, -35)), "Colour").Label("Branch stub");
			GraphBuilder.NodeRef stretched = b.Node("Geometry/Transform").From(Join(b, log, moss), "Geometry", "Geometry").From(length.Node, length.Port, "Scale").Label("Length by seed");
			b.Output(UnitHeight(b, Slot(b, Join(b, stretched, stub), Dappled)));
		}

		/// A rock: a rough ball, its points jittered and its proportions picked by seed, sunk a little into the
		/// ground; Moss (0-1) paints the faces looking up enough in the moss colour (Mossy Rock uses it)
		private static void Rock(GraphBuilder b)
		{
			Seed(b);
			Colour(b, Stone, "The stone");
			Param(b, "Moss", ValueKind.Float, 0f, "How much of the top is mossed: 0 none, 1 everything facing up", 0, 1, true);
			Param(b, "Moss Colour", ValueKind.Color, Moss, "The moss");
			GraphBuilder.NodeRef ball = b.Node("Mesh/Ico Sphere").Set("Radius", 0.5f).Set("Subdivisions", 1);
			GraphBuilder.NodeRef rough = b.Node("Geometry/Set Position").From(ball, "Mesh", "Geometry").From(RandVec(b, new Vector3(-0.09f, -0.09f, -0.09f), new Vector3(0.09f, 0.09f, 0.09f), 18).Node, "Value", "Offset").Label("Rough");
			F shape = RandVec(b, new Vector3(1.2f, 0.65f, 0.9f), new Vector3(1.6f, 0.85f, 1.2f), 19);
			GraphBuilder.NodeRef squat = b.Node("Geometry/Transform").Set("Translation", new Vector3(0, 0.3f, 0)).From(rough, "Geometry", "Geometry").From(shape.Node, shape.Port, "Scale").Label("Proportions by seed");
			GraphBuilder.NodeRef stone = Paint(b, squat, "Colour");
			GraphBuilder.NodeRef threshold = b.Node("Utility/Math").Setting("Operation", "Subtract").Set("A", 1f).FromInput("Moss", "B");
			GraphBuilder.NodeRef up = b.Node("Utility/Compare").Setting("Operation", "Greater Than").From(Sep(b, b.Node("Input/Normal"), "Normal").Node, "Y", "A").From(threshold, "Value", "B");
			GraphBuilder.NodeRef mossed = b.Node("Mesh/Set Color").From(stone, "Geometry", "Geometry").From(up, "Result", "Selection").FromInput("Moss Colour", "Color").Label("Moss on top");
			b.Output(UnitHeight(b, Slot(b, mossed, Dappled)));
		}

		/// The Rock graph with its top half mossed
		private static void MossyRock(GraphBuilder b, GeometryGraph rock)
		{
			Seed(b);
			Colour(b, Stone, "The stone");
			Param(b, "Moss Colour", ValueKind.Color, Moss, "The moss");
			b.Output(b.Node("Group/Node Group").Set("Graph", rock).FromInput("Seed", "Seed").FromInput("Colour", "Colour").FromInput("Moss Colour", "Moss Colour")
				.Set("Moss", 0.45f).Label("Rock"));
		}

		/// A clump of reeds for a lake margin: ten to fourteen thin blades of different heights leaning a little,
		/// three of them carrying a cattail
		private static void Reeds(GraphBuilder b)
		{
			Seed(b);
			Colour(b, Reed, "The reeds' green");
			GraphBuilder.NodeRef blades = Part(b, "Blades", p =>
			{
				GraphBuilder.NodeRef blade = Paint(p, Move(p, Frustum(p, 3, 0.025f, 0, 1, false), new Vector3(0, 0.5f, 0)), "Colour");
				GraphBuilder.NodeRef spots = p.Node("Mesh/Points").From(RandInt(p, 10, 14, 20).Node, "Value", "Count").From(RandVec(p, new Vector3(-0.15f, 0, -0.15f), new Vector3(0.15f, 0, 0.15f), 21).Node, "Value", "Position");
				F lean = RandVec(p, new Vector3(-10, 0, -10), new Vector3(10, 360, 10), 22);
				F tall = Vec(p, null, Rand(p, 0.55f, 0.95f, 23), null, Vector3.one);
				return Realize(p, Instance(p, spots, "Points", blade, lean, tall));
			});
			GraphBuilder.NodeRef cattails = Part(b, "Cattails", p =>
			{
				GraphBuilder.NodeRef stem = Join(p,
					Paint(p, Move(p, Frustum(p, 3, 0.02f, 0.01f, 0.98f), new Vector3(0, 0.49f, 0)), "Colour"),
					Paint(p, Move(p, Cyl(p, 5, 0.03f, 0.16f), new Vector3(0, 0.86f, 0)), Cattail).Label("Head"));
				GraphBuilder.NodeRef spots = p.Node("Mesh/Points").Set("Count", 3).From(RandVec(p, new Vector3(-0.1f, 0, -0.1f), new Vector3(0.1f, 0, 0.1f), 24).Node, "Value", "Position");
				F lean = RandVec(p, new Vector3(-6, 0, -6), new Vector3(6, 360, 6), 25);
				F tall = Vec(p, null, Rand(p, 0.85f, 1.05f, 26), null, Vector3.one);
				return Realize(p, Instance(p, spots, "Points", stem, lean, tall));
			});
			b.Output(UnitHeight(b, Slot(b, Join(b, blades, cattails), Dappled)));
		}

		/// A tussock: sixteen to twenty-two grass blades splaying out of one tuft, each a shade between the Colour
		/// and dry straw
		private static void Tussock(GraphBuilder b)
		{
			Seed(b);
			Colour(b, Grass, "The grass's green");
			GraphBuilder.NodeRef blade = Move(b, Frustum(b, 4, 0.04f, 0, 1, false), new Vector3(0, 0.5f, 0), new Vector3(1, 1, 0.4f));
			GraphBuilder.NodeRef spots = b.Node("Mesh/Points").From(RandInt(b, 16, 22, 27).Node, "Value", "Count").From(RandVec(b, new Vector3(-0.08f, 0, -0.08f), new Vector3(0.08f, 0, 0.08f), 28).Node, "Value", "Position");
			F lean = RandVec(b, new Vector3(8, 0, 0), new Vector3(50, 360, 0), 29);
			F tall = Vec(b, null, Rand(b, 0.5f, 1f, 30), null, Vector3.one);
			GraphBuilder.NodeRef blades = Instance(b, spots, "Points", blade, lean, tall).Label("Blades");
			GraphBuilder.NodeRef shade = b.Node("Utility/Mix").Setting("Type", "Color").FromInput("Colour", "A").Set("B", DryGrass).From(Rand(b, 0, 0.45f, 31).Node, "Value", "Factor");
			GraphBuilder.NodeRef shaded = b.Node("Mesh/Set Color").Setting("Domain", "Instance").From(blades, "Instances", "Geometry").From(shade, "Result", "Color").Label("Each blade's shade");
			b.Output(UnitHeight(b, Slot(b, Realize(b, shaded), Dappled)));
		}

		/// A pumpkin plant: a ribbed pumpkin with its stalk on a bed of broad leaves, and a second smaller one for
		/// half the seeds
		private static void Pumpkin(GraphBuilder b)
		{
			Seed(b);
			Colour(b, PumpkinOrange, "The pumpkins");
			GraphBuilder.NodeRef fruit = Part(b, "Pumpkin", p => Join(p,
				Paint(p, Move(p, p.Node("Mesh/UV Sphere").Set("Segments", 8).Set("Rings", 5).Set("Radius", 0.5f), new Vector3(0, 0.36f, 0), new Vector3(1, 0.72f, 1)), "Colour"),
				Paint(p, Move(p, Cyl(p, 5, 0.05f, 0.18f), new Vector3(0.03f, 0.76f, 0), null, new Vector3(0, 0, -15)), new Color(0.42f, 0.40f, 0.18f)).Label("Stalk")));
			GraphBuilder.NodeRef leaves = Part(b, "Leaves", p =>
			{
				GraphBuilder.NodeRef leaf = Paint(p, Move(p, Ico(p, 0.35f, 0), new Vector3(0, 0.12f, 0.72f), new Vector3(1, 0.18f, 1.25f)), Leaf);
				GraphBuilder.NodeRef spots = p.Node("Mesh/Points").Set("Count", 4);
				F heading = AddF(p, Mul(p, Index(p), 90), Rand(p, -25, 25, 32));
				return Realize(p, Instance(p, spots, "Points", leaf, Vec(p, null, heading, null, Vector3.zero)));
			});
			GraphBuilder.NodeRef second = b.Node("Geometry/Transform").Set("Translation", new Vector3(0.75f, 0, 0.45f)).Set("Scale", Vector3.one * 0.6f).From(fruit, "Geometry", "Geometry").Label("A smaller one");
			GraphBuilder.NodeRef maybe = b.Node("Utility/Switch").Setting("Type", "Geometry").From(RandBool(b, 0.5f, 33).Node, "Value", "Switch").From(second, "Geometry", "True").Label("For half");
			b.Output(UnitHeight(b, Slot(b, Join(b, fruit, leaves, maybe), Dappled)));
		}

		/// A sunflower: a stem with three leaves up it and a head of petals round a seed disc, nodding towards +z
		private static void Sunflower(GraphBuilder b)
		{
			Seed(b);
			Colour(b, Petal, "The petals");
			GraphBuilder.NodeRef stem = Part(b, "Stem", p =>
			{
				GraphBuilder.NodeRef leaf = Paint(p, Move(p, Ico(p, 0.13f, 0), new Vector3(0, 0, 0.14f), new Vector3(0.6f, 0.15f, 1)), Leaf);
				F height = Add(p, Mul(p, Index(p), 0.2f), 0.25f);
				GraphBuilder.NodeRef spots = p.Node("Mesh/Points").Set("Count", 3).From(Vec(p, null, height, null, Vector3.zero).Node, "Vector", "Position");
				F heading = AddF(p, Mul(p, Index(p), 137.5f), Rand(p, 0, 360, 34));
				return Join(p,
					Paint(p, Move(p, Cyl(p, 5, 0.025f, 0.92f), new Vector3(0, 0.46f, 0)), Leaf),
					Realize(p, Instance(p, spots, "Points", leaf, Vec(p, new F(p.Node("Input/Value").Set("Value", -15f), "Value"), heading, null, Vector3.zero))));
			});
			GraphBuilder.NodeRef head = Part(b, "Head", p =>
			{
				GraphBuilder.NodeRef petal = Paint(p, Move(p, Frustum(p, 4, 0.035f, 0, 0.12f, false), new Vector3(0, 0, 0.14f), new Vector3(1, 1, 0.3f), new Vector3(90, 0, 0)), "Colour");
				GraphBuilder.NodeRef spots = p.Node("Mesh/Points").Set("Count", 13);
				F heading = Mul(p, Index(p), 360f / 13);
				GraphBuilder.NodeRef petals = Realize(p, Instance(p, spots, "Points", petal, Vec(p, null, heading, null, Vector3.zero)));
				GraphBuilder.NodeRef disc = Paint(p, Cyl(p, 10, 0.1f, 0.04f), SeedHead);
				return Move(p, Join(p, disc, petals), new Vector3(0, 0.93f, 0.03f), null, new Vector3(70, 0, 0));
			});
			b.Output(UnitHeight(b, Slot(b, Join(b, stem, head), Dappled)));
		}

		/// A kale plant: a rosette of nine crinkled leaves, the inner ones more upright
		private static void Kale(GraphBuilder b)
		{
			Seed(b);
			Colour(b, KaleGreen, "The leaves");
			GraphBuilder.NodeRef rosette = Part(b, "Rosette", p =>
			{
				GraphBuilder.NodeRef leaf = Paint(p, Move(p, Ico(p, 0.5f, 0), new Vector3(0, 0.42f, 0), new Vector3(0.38f, 0.85f, 0.1f)), "Colour");
				GraphBuilder.NodeRef spots = p.Node("Mesh/Points").Set("Count", 9);
				F tilt = AddF(p, Mul(p, Index(p), -4.5f), Rand(p, 45, 60, 35));
				F heading = AddF(p, Mul(p, Index(p), 137.5f), Rand(p, 0, 30, 36));
				return Realize(p, Instance(p, spots, "Points", leaf, Vec(p, tilt, heading, null, Vector3.zero)));
			});
			GraphBuilder.NodeRef stem = Paint(b, Move(b, Cyl(b, 5, 0.04f, 0.2f), new Vector3(0, 0.1f, 0)), new Color(0.50f, 0.58f, 0.44f)).Label("Stem");
			b.Output(UnitHeight(b, Slot(b, Join(b, rosette, stem), Dappled)));
		}

		/// A staked tomato: a wooden stake, leafy clusters up it and three to five tomatoes, each on the side of a cluster (Majeric's
		/// review, "floating tomato": they were scattered round the stake, some clear of every leaf)
		private static void Tomato(GraphBuilder b)
		{
			Seed(b);
			Colour(b, TomatoRed, "The tomatoes");
			GraphBuilder.NodeRef stake = Paint(b, Move(b, Box(b, new Vector3(0.035f, 1, 0.035f)), new Vector3(0, 0.5f, 0)), Wood).Label("Stake");
			GraphBuilder.NodeRef leaves = Part(b, "Leaves", p =>
			{
				GraphBuilder.NodeRef cluster = Paint(p, Ico(p, 0.13f, 0), Leaf);
				F height = Add(p, Mul(p, Index(p), 0.15f), 0.2f);
				F position = Vec(p, Rand(p, -0.08f, 0.08f, 37), height, Rand(p, -0.08f, 0.08f, 38), Vector3.zero);
				GraphBuilder.NodeRef spots = p.Node("Mesh/Points").Set("Count", 5).From(position.Node, position.Port, "Position");
				F size = Rand(p, 0.8f, 1.2f, 39);
				return Realize(p, Instance(p, spots, "Points", cluster, RandVec(p, Vector3.zero, new Vector3(0, 360, 0), 40), Vec(p, size, size, size, Vector3.one)));
			});
			GraphBuilder.NodeRef fruit = Part(b, "Tomatoes", p =>
			{
				GraphBuilder.NodeRef tomato = Paint(p, Ico(p, 0.04f, 0), "Colour");
				// Tomato i hangs on leaf cluster i: the cluster's own place and size (the same salts, read by the same index), out to one
				// side by a little less than the cluster's radius, so it sits half in the leaves
				F size = Rand(p, 0.8f, 1.2f, 39);
				F sideX = Add(p, Mul(p, RandBool(p, 0.5f, 43), 2), -1);
				F sideZ = Add(p, Mul(p, RandBool(p, 0.5f, 44), 2), -1);
				F x = AddF(p, Rand(p, -0.08f, 0.08f, 37), Mul(p, MulF(p, sideX, size), 0.07f));
				F z = AddF(p, Rand(p, -0.08f, 0.08f, 38), Mul(p, MulF(p, sideZ, size), 0.07f));
				F y = AddF(p, Add(p, Mul(p, Index(p), 0.15f), 0.2f), Mul(p, size, -0.03f));
				F position = Vec(p, x, y, z, Vector3.zero);
				GraphBuilder.NodeRef spots = p.Node("Mesh/Points").From(RandInt(p, 3, 5, 41).Node, "Value", "Count").From(position.Node, position.Port, "Position");
				return Realize(p, Instance(p, spots, "Points", tomato, Vec(p, null, null, null, Vector3.zero)));
			});
			b.Output(UnitHeight(b, Slot(b, Join(b, stake, leaves, fruit), Dappled)));
		}

		/// A shape scaled evenly so its top is at y = 1 (the wild plants' convention): a shared group
		private static void UnitHeightGraph(GraphBuilder b)
		{
			Param(b, "Shape", ValueKind.Geometry, null, "The plant to scale");
			GraphBuilder.NodeRef box = b.Node("Geometry/Bounding Box").FromInput("Shape", "Geometry");
			GraphBuilder.NodeRef scale = b.Node("Utility/Math").Setting("Operation", "Divide").Set("A", 1f).From(Sep(b, box, "Max").Node, "Y", "B").Label("1 / top");
			GraphBuilder.NodeRef even = b.Node("Utility/Combine XYZ").From(scale, "Value", "X").From(scale, "Value", "Y").From(scale, "Value", "Z");
			b.Output(b.Node("Geometry/Transform").FromInput("Shape", "Geometry").From(even, "Vector", "Scale").Label("Top at 1"));
		}

		// ---- building blocks

		/// A plant scaled so its top is at y = 1, by the shared Unit Height group
		private static GraphBuilder.NodeRef UnitHeight(GraphBuilder b, GraphBuilder.NodeRef shape) =>
			b.Node("Group/Node Group").Set("Graph", _unitHeight).From(shape, Out(shape), "Shape").Label("Unit height");

		/// A field: a node and which of its outputs carries it
		private readonly struct F
		{
			public readonly GraphBuilder.NodeRef Node;
			public readonly string Port;

			public F(GraphBuilder.NodeRef node, string port)
			{
				Node = node;
				Port = port;
			}
		}

		private static void Param(GraphBuilder b, string name, ValueKind kind, object value, string tip, float min = 0, float max = 1, bool range = false)
		{
			Declared[name] = (kind, value, tip);
			b.Parameter(name, kind, value, min, max, range, tip);
		}

		private static void Seed(GraphBuilder b) => Param(b, "Seed", ValueKind.Int, 1, "Makes a different one", 0, 100, true);
		private static void Colour(GraphBuilder b, Color colour, string what) => Param(b, "Colour", ValueKind.Color, colour, "The main colour: " + what.ToLowerInvariant());

		/// A named part: its nodes in a graph of their own (one group node in the editor, opened to see inside),
		/// declaring the graph inputs it reads, which the group node passes through
		private static GraphBuilder.NodeRef Part(GraphBuilder b, string name, Func<GraphBuilder, GraphBuilder.NodeRef> build)
		{
			GraphBuilder inner = GraphBuilder.New(name);
			inner.Graph.hideFlags = HideFlags.DontSave;
			GraphBuilder.NodeRef made = build(inner);
			inner.Output(made, Out(made));
			int inputId = inner.Input.Data.id;
			List<string> used = new List<string>();
			foreach (LinkData l in inner.Graph.links)
			{
				if (l.fromNode == inputId && !used.Contains(l.fromPort))
				{
					used.Add(l.fromPort);
				}
			}
			foreach (string n in used)
			{
				(ValueKind Kind, object Value, string Tip) d = Declared[n];
				inner.Parameter(n, d.Kind, d.Value, tooltip: d.Tip);
			}

			GraphBuilder.NodeRef group = b.Node("Group/Node Group").Set("Graph", inner.Graph).Label(name);
			foreach (string n in used)
			{
				group.FromInput(n, n);
			}
			return group;
		}

		/// The node's geometry output's name ("Mesh", "Geometry", "Instances"...)
		private static string Out(GraphBuilder.NodeRef n) => NodeRegistry.Create(n.Data.type, n.Data).Outputs.Find(p => p.Kind == ValueKind.Geometry).Name;

		private static GraphBuilder.NodeRef Box(GraphBuilder b, Vector3 size) => b.Node("Mesh/Cube").Set("Size", size);

		private static GraphBuilder.NodeRef Bevelled(GraphBuilder b, Vector3 size, float width) => b.Node("Mesh/Bevel").Set("Width", width).Set("Segments", 1).From(Box(b, size), "Mesh", "Mesh");

		private static GraphBuilder.NodeRef Cyl(GraphBuilder b, int sides, float radius, float depth, bool caps = true) =>
			b.Node("Mesh/Cylinder").Set("Vertices", sides).Set("Radius", radius).Set("Depth", depth).Set("Fill Caps", caps);

		/// A cone cut off at the top (Radius Top 0: a point)
		private static GraphBuilder.NodeRef Frustum(GraphBuilder b, int sides, float bottom, float top, float depth, bool caps = true) =>
			b.Node("Mesh/Cone").Set("Vertices", sides).Set("Radius Bottom", bottom).Set("Radius Top", top).Set("Depth", depth).Set("Fill Caps", caps);

		private static GraphBuilder.NodeRef Ico(GraphBuilder b, float radius, int subdivisions) => b.Node("Mesh/Ico Sphere").Set("Radius", radius).Set("Subdivisions", subdivisions);

		/// A profile ("x,y,z; ..." with x the distance out and y the height) turned about the vertical
		private static GraphBuilder.NodeRef Revolve(GraphBuilder b, string profile, bool closed, int segments)
		{
			GraphBuilder.NodeRef curve = b.Node("Curve/Curve From Points").Setting("Cyclic", closed).Set("Points", profile);
			return b.Node("Mesh/Revolve").Setting("Axis", "Y").Set("Segments", segments).From(curve, "Curve", "Profile");
		}

		/// Moved, scaled, turned (Euler degrees)
		private static GraphBuilder.NodeRef Move(GraphBuilder b, GraphBuilder.NodeRef geometry, Vector3 at, Vector3? scale = null, Vector3? rotation = null) =>
			b.Node("Geometry/Transform").Set("Translation", at).Set("Scale", scale ?? Vector3.one).Set("Rotation", rotation ?? Vector3.zero).From(geometry, Out(geometry), "Geometry");

		/// Painted a colour, or a colour input's name
		private static GraphBuilder.NodeRef Paint(GraphBuilder b, GraphBuilder.NodeRef geometry, object colour)
		{
			GraphBuilder.NodeRef paint = b.Node("Mesh/Set Color").From(geometry, Out(geometry), "Geometry");
			if (colour is Color c)
			{
				paint.Set("Color", c);
			}
			else
			{
				paint.FromInput((string)colour, "Color");
			}
			return paint;
		}

		private static GraphBuilder.NodeRef Slot(GraphBuilder b, GraphBuilder.NodeRef geometry, int slot) =>
			b.Node("Mesh/Set Material").Set("Material Index", slot).From(geometry, Out(geometry), "Geometry");

		/// Joins any number of parts, in eights (Join Geometry has eight inputs)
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
				join.From(parts[i], Out(parts[i]), "Geometry " + (i + 1));
			}
			return join;
		}

		/// Copies of a part evenly spaced from start to end, made real
		private static GraphBuilder.NodeRef Row(GraphBuilder b, GraphBuilder.NodeRef part, int count, Vector3 start, Vector3 end, string label)
		{
			GraphBuilder.NodeRef line = b.Node("Curve/Curve Line").Set("Start", start).Set("End", end);
			GraphBuilder.NodeRef spots = b.Node("Curve/Curve to Points").Setting("Mode", "Count").Set("Count", count).From(line, "Curve", "Curve");
			return Realize(b, Instance(b, spots, "Points", part, Vec(b, null, null, null, Vector3.zero)).Label(label));
		}

		/// A part instanced on the points, turned by rotation (Euler degrees) and scaled when given
		private static GraphBuilder.NodeRef Instance(GraphBuilder b, GraphBuilder.NodeRef points, string port, GraphBuilder.NodeRef part, F rotation, F? scale = null)
		{
			GraphBuilder.NodeRef copies = b.Node("Point/Instance on Points").From(points, port, "Points").From(part, Out(part), "Instance").From(rotation.Node, rotation.Port, "Rotation");
			if (scale.HasValue)
			{
				copies.From(scale.Value.Node, scale.Value.Port, "Scale");
			}
			return copies;
		}

		private static GraphBuilder.NodeRef Realize(GraphBuilder b, GraphBuilder.NodeRef instances) => b.Node("Point/Realize Instances").From(instances, Out(instances), "Geometry");

		/// The Fair Weather canopy's curve in plan: z = 2.2 (1 - (x / 12)^2) - 1.1, as an offset from a point's
		/// position
		private static F Bend(GraphBuilder b)
		{
			F x = Sep(b, b.Node("Input/Position"), "Position");
			GraphBuilder.NodeRef t = b.Node("Utility/Math").Setting("Operation", "Divide").From(x.Node, "X", "A").Set("B", 12f);
			GraphBuilder.NodeRef tt = b.Node("Utility/Math").Setting("Operation", "Multiply").From(t, "Value", "A").From(t, "Value", "B");
			GraphBuilder.NodeRef z = b.Node("Utility/Math").Setting("Operation", "Multiply Add").From(tt, "Value", "A").Set("B", -2.2f).Set("C", 1.1f);
			return new F(b.Node("Utility/Combine XYZ").From(z, "Value", "Z"), "Vector");
		}

		/// count points from x0 to x1 following the canopy's curve, back from it by back (m)
		private static GraphBuilder.NodeRef AlongBend(GraphBuilder b, float x0, float x1, int count, float back)
		{
			GraphBuilder.NodeRef line = b.Node("Curve/Curve Line").Set("Start", new Vector3(x0, 0, back)).Set("End", new Vector3(x1, 0, back));
			GraphBuilder.NodeRef spots = b.Node("Curve/Curve to Points").Setting("Mode", "Count").Set("Count", count).From(line, "Curve", "Curve");
			return b.Node("Geometry/Set Position").From(spots, "Points", "Geometry").From(Bend(b).Node, "Vector", "Offset");
		}

		private static F Sep(GraphBuilder b, GraphBuilder.NodeRef vector, string port) => new(b.Node("Utility/Separate XYZ").From(vector, port, "Vector"), "Vector");

		/// The graph's Seed plus salt: one random stream per use
		private static GraphBuilder.NodeRef SeedPlus(GraphBuilder b, int salt) => b.Node("Utility/Math").Setting("Operation", "Add").FromInput("Seed", "A").Set("B", (float)salt * 7919);

		private static F Rand(GraphBuilder b, float min, float max, int salt) =>
			new(b.Node("Input/Random Value").Set("Min", min).Set("Max", max).From(SeedPlus(b, salt), "Value", "Seed"), "Value");

		private static F RandInt(GraphBuilder b, int min, int max, int salt) =>
			new(b.Node("Input/Random Value").Setting("Type", "Int").Set("Min", (float)min).Set("Max", (float)max).From(SeedPlus(b, salt), "Value", "Seed"), "Value");

		private static F RandBool(GraphBuilder b, float probability, int salt) =>
			new(b.Node("Input/Random Value").Setting("Type", "Bool").Set("Probability", probability).From(SeedPlus(b, salt), "Value", "Seed"), "Value");

		private static F RandVec(GraphBuilder b, Vector3 min, Vector3 max, int salt) =>
			new(b.Node("Input/Random Value").Setting("Type", "Vector").Set("Min Vector", min).Set("Max Vector", max).From(SeedPlus(b, salt), "Value", "Seed"), "Value");

		private static F Index(GraphBuilder b) => new(b.Node("Input/Index"), "Index");

		private static GraphBuilder.NodeRef One(GraphBuilder b) => b.Node("Input/Value").Set("Value", 1f);

		private static F Mul(GraphBuilder b, F a, float k) => new(b.Node("Utility/Math").Setting("Operation", "Multiply").From(a.Node, a.Port, "A").Set("B", k), "Value");

		private static F Add(GraphBuilder b, F a, float k) => new(b.Node("Utility/Math").Setting("Operation", "Add").From(a.Node, a.Port, "A").Set("B", k), "Value");

		private static F MulF(GraphBuilder b, F a, F c) => new(b.Node("Utility/Math").Setting("Operation", "Multiply").From(a.Node, a.Port, "A").From(c.Node, c.Port, "B"), "Value");

		private static F AddF(GraphBuilder b, F a, F c) => new(b.Node("Utility/Math").Setting("Operation", "Add").From(a.Node, a.Port, "A").From(c.Node, c.Port, "B"), "Value");

		/// A vector from fields, the constant's components where a field is missing
		private static F Vec(GraphBuilder b, F? x, F? y, F? z, Vector3 constant)
		{
			GraphBuilder.NodeRef v = b.Node("Utility/Combine XYZ").Set("X", constant.x).Set("Y", constant.y).Set("Z", constant.z);
			if (x.HasValue)
			{
				v.From(x.Value.Node, x.Value.Port, "X");
			}
			if (y.HasValue)
			{
				v.From(y.Value.Node, y.Value.Port, "Y");
			}
			if (z.HasValue)
			{
				v.From(z.Value.Node, z.Value.Port, "Z");
			}
			return new F(v, "Vector");
		}

		// ---- the contact sheet

		/// The sheet stands well away from the origin, out of everything else's way
		private static readonly Vector3 Far = new(20000, 0, 20000);

		/// How tall the wild graphs are shown (they're unit height): about their size in the landscape
		private static readonly Dictionary<string, float> ShownHeight = new()
		{
			["Fern"] = 0.8f, ["Stump"] = 0.5f, ["Mossy Log"] = 0.6f, ["Rock"] = 0.8f, ["Mossy Rock"] = 0.8f, ["Reeds"] = 1.6f, ["Tussock"] = 0.5f,
			["Pumpkin"] = 0.45f, ["Sunflower"] = 1.8f, ["Kale"] = 0.5f, ["Tomato"] = 1.2f,
		};

		/// Renders every prop and wild graph (three seeds side by side, each framed to fit) into one sheet, six
		/// across, in a temporary scene of its own with its own sun and camera, the open scenes' lights off meanwhile,
		/// closed unsaved. Uses the saved graphs (CreateAll first). Run it from an editor job.
		public static string RenderSheet(string path, int seeds = 3, int tileWidth = 640, int tileHeight = 420)
		{
			string[] names = Props.Concat(Wild).ToArray();
			Dictionary<string, GeometryGraph> graphs = names.ToDictionary(n => n, Load);
			if (graphs.Values.Any(g => g == null))
			{
				graphs = CreateAll();
			}
			Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
			List<Mesh> meshes = new List<Mesh>();
			List<Light> others = Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.enabled && l.gameObject.scene != scene).ToList();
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
				sun.intensity = 1.0f;
				sun.shadows = LightShadows.Soft;
				sun.transform.rotation = Quaternion.Euler(40, 200, 0);

				Mesh ground = new Mesh { name = "Sheet ground" };
				meshes.Add(ground);
				const float g = 600;
				ground.vertices = new[] { new Vector3(-g, 0, -g), new Vector3(-g, 0, g), new Vector3(g, 0, g), new Vector3(g, 0, -g) };
				ground.normals = Enumerable.Repeat(Vector3.up, 4).ToArray();
				Color grass = new Color(0.46f, 0.58f, 0.32f);
				ground.colors = new[] { grass, grass, grass, grass };
				ground.triangles = new[] { 0, 1, 2, 0, 2, 3 };
				GameObject plane = MakeObject("Ground");
				plane.transform.position = Far;
				plane.AddComponent<MeshFilter>().sharedMesh = ground;
				plane.AddComponent<MeshRenderer>().sharedMaterial = GeometryOutput.DefaultMaterial;

				Camera cam = MakeObject("Camera").AddComponent<Camera>();
				cam.clearFlags = CameraClearFlags.SolidColor;
				cam.backgroundColor = new Color(0.62f, 0.76f, 0.88f);
				cam.fieldOfView = 30;
				cam.farClipPlane = 1000;
				cam.scene = scene;
				RenderTexture rt = new RenderTexture(tileWidth, tileHeight, 24);
				cam.targetTexture = rt;
				const int across = 6;
				int rows = (names.Length + across - 1) / across;
				Texture2D sheet = new Texture2D(tileWidth * across, tileHeight * rows, TextureFormat.RGB24, false);
				Color[] blank = Enumerable.Repeat(cam.backgroundColor, sheet.width * sheet.height).ToArray();
				sheet.SetPixels(blank);

				for (int n = 0; n < names.Length; n++)
				{
					string name = names[n];
					GameObject row = MakeObject(name);
					row.transform.position = Far;
					float height = ShownHeight.TryGetValue(name, out float h) ? h : 1;
					bool boat = name.EndsWith("boat");
					List<GameObject> holders = new List<GameObject>();
					float width = 0f;
					for (int seed = 1; seed <= seeds; seed++)
					{
						GameObject holder = MakeObject($"{name} {seed}");
						holder.transform.SetParent(row.transform, false);
						holder.transform.localScale = Vector3.one * height;
						GeometryOutput output = graphs[name].Build(new Dictionary<string, object> { ["Seed"] = seed });
						foreach (GeometryOutput.MeshPart part in output.Meshes)
						{
							meshes.Add(part.Mesh);
						}
						output.Build(holder.transform, null, colliders: false);
						holders.Add(holder);
						Vector3 size = Measure(holder).size;
						width = Mathf.Max(width, Mathf.Max(size.x, size.z));
					}

					// Side by side, boats lifted out of the ground to their waterline
					for (int i = 0; i < holders.Count; i++)
					{
						holders[i].transform.localPosition = new Vector3((i - (holders.Count - 1) * 0.5f) * width * 1.15f, boat ? 0.3f : 0, 0);
					}
					Bounds bounds = Measure(row);
					float extent = Mathf.Max(bounds.extents.x / cam.aspect, bounds.extents.y * 1.3f, bounds.extents.z / cam.aspect);
					float distance = extent / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.15f + bounds.extents.z;
					cam.transform.position = bounds.center + new Vector3(0.35f, 0.4f, 1).normalized * distance;
					cam.transform.LookAt(bounds.center);
					cam.Render();
					RenderTexture.active = rt;
					sheet.ReadPixels(new Rect(0, 0, tileWidth, tileHeight), (n % across) * tileWidth, (rows - 1 - n / across) * tileHeight);
					RenderTexture.active = null;
					Object.DestroyImmediate(row);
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

		private static Bounds Measure(GameObject go)
		{
			Renderer[] renderers = go.GetComponentsInChildren<Renderer>();
			if (renderers.Length == 0)
			{
				return new Bounds(go.transform.position, Vector3.one);
			}
			Bounds bounds = renderers[0].bounds;
			foreach (Renderer r in renderers)
			{
				bounds.Encapsulate(r.bounds);
			}
			return bounds;
		}
	}
}
