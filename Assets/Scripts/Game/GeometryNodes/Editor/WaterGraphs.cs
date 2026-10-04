using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using static Heliopause.GeometryNodes.Editor.CityGraphs;
using GeometryNodes;
using GeometryNodes.Editor;

namespace Heliopause.GeometryNodes.Editor
{
	/// The landscape's water's edge and wild heroes as graphs: a waterfall from the mountains into the lake, a jetty
	/// with its boats, boats moored along a shore, the marsh's boardwalk, a wooded island, hedgerows between fields and
	/// a strip of shore pebbles. At real size; y = 0 is the water level for the jetty and the island, the ground for
	/// the rest; curve-driven graphs follow their Curve input (a default curve when none). Material slots as the
	/// landscape's: 0 plain, 1 dappled plants, 2 earthen stucco. Built with CityGraphs' building blocks.
	public static class WaterGraphs
	{
		public const string Folder = "Assets/GeometryNodes/Water";

		public static readonly string[] Names = { "Waterfall", "Jetty", "Moored Boats", "Marsh Boardwalk", "Island", "Hedgerow", "Shore Pebbles" };

		public static readonly Color Water = CivicGraphs.Water;
		public static readonly Color Falling = new(0.78f, 0.88f, 0.95f);
		public static readonly Color Foam = new(0.93f, 0.96f, 0.98f);
		public static readonly Color Sand = new(0.84f, 0.77f, 0.58f);
		public static readonly Color Rock = new(0.55f, 0.54f, 0.52f);
		public static readonly Color Pebble = new(0.62f, 0.60f, 0.56f);
		public static readonly Color PebbleWarm = new(0.66f, 0.56f, 0.46f);
		public static readonly Color OldWood = new(0.52f, 0.42f, 0.32f);

		[MenuItem("Tools/Geometry Nodes/Create Water Graphs")]
		private static void Menu() => Debug.Log($"Made {CreateAll().Count} water graphs in {Folder}");

		/// Makes (or remakes, keeping their asset ids) every water graph; save false builds them in memory only. Returns
		/// them by name.
		public static Dictionary<string, GeometryGraph> CreateAll(bool save = true)
		{
			if (save) EnsureFolder(Folder);
			var all = new Dictionary<string, GeometryGraph>
			{
				["Waterfall"] = Make(Folder, "Waterfall", Waterfall, save),
				["Jetty"] = Make(Folder, "Jetty", Jetty, save),
				["Moored Boats"] = Make(Folder, "Moored Boats", MooredBoats, save),
				["Marsh Boardwalk"] = Make(Folder, "Marsh Boardwalk", MarshBoardwalk, save),
				["Island"] = Make(Folder, "Island", Island, save),
				["Hedgerow"] = Make(Folder, "Hedgerow", Hedgerow, save),
				["Shore Pebbles"] = Make(Folder, "Shore Pebbles", ShorePebbles, save),
			};
			if (save) AssetDatabase.SaveAssets();
			return all;
		}

		/// A saved water graph by name, or null before Create Water Graphs has run
		public static GeometryGraph Load(string name) => AssetDatabase.LoadAssetAtPath<GeometryGraph>($"{Folder}/{name}.asset");

		/// Renders the water kit's contact sheet (seeds 1 and 2), as CityGraphs.RenderSheet does. Run it from an editor job.
		public static string RenderSheet(string path) => RenderKit(path, CreateAll(save: false), (name, seed) => new Dictionary<string, object> { ["Seed"] = seed });

		/// A waterfall from Start (the lip) falling to End (where it meets the water below): a ribbon Width wide arcing
		/// out over the drop and widening as it falls, a pool of water with a ring of foam and splashes where it lands,
		/// rocks round the pool and either side of the lip
		private static void Waterfall(GraphBuilder b)
		{
			Seed(b);
			Param(b, "Start", ValueKind.Vector, new Vector3(0, 20, 0), "The lip, where the water leaves the rock");
			Param(b, "End", ValueKind.Vector, new Vector3(0, 0, 7), "Where it lands, at the water below");
			Param(b, "Width", ValueKind.Float, 5f, "The fall's width at the lip (m)", 1, 30, true);
			var start = b.Node("Utility/Separate XYZ").FromInput("Start", "Vector");
			var fall = Part(b, "Fall", p =>
			{
				// Out at the lip's speed, down as the square of the way: a curve from Start to End, its height eased in
				var line = p.Node("Curve/Curve Line").FromInput("Start", "Start").FromInput("End", "End").Set("Resolution", 12);
				var t = new F(p.Node("Input/Spline Parameter"), "Factor");
				var s = p.Node("Utility/Separate XYZ").FromInput("Start", "Vector");
				var e = p.Node("Utility/Separate XYZ").FromInput("End", "Vector");
				var drop = Math(p, "Subtract", new F(e, "Y"), new F(s, "Y"));
				var y = Math(p, "Add", new F(s, "Y"), Math(p, "Multiply", drop, Math(p, "Multiply", t, t)));
				var position = p.Node("Utility/Separate XYZ").From(p.Node("Input/Position"), "Position", "Vector");
				var arced = p.Node("Geometry/Set Position").From(line, "Curve", "Geometry").From(Vec(p, new F(position, "X"), y, new F(position, "Z")).Node, "Vector", "Position");
				var wider = p.Node("Curve/Set Curve Radius").From(arced, "Geometry", "Curve").From(Math(p, "Multiply", "Width", Math(p, "Multiply Add", t, 0.35f, 1f)).Node, "Value", "Radius");
				var shade = p.Node("Utility/Mix").Setting("Type", "Color").Set("A", Falling).Set("B", Foam).From(Rand(p, 0, 1, 1).Node, "Value", "Factor");
				var banded = p.Node("Mesh/Set Color").Setting("Domain", "Point").From(wider, "Curve", "Geometry").From(shade, "Result", "Color").Label("Bands of foam");
				// A unit-wide, thin section: the curve's radius sets the width (and the thickness with it)
				return Sweep(p, banded, Rect(p, -0.5f, 0.5f, -0.03f, 0.03f));
			});
			var pool = Part(b, "Pool", p =>
			{
				var radius = Math(p, "Multiply Add", "Width", 0.9f, 1.5f);
				var water = Paint(p, Place(p, p.Node("Mesh/Cylinder").Set("Vertices", 20).Set("Depth", 0.1f).From(radius.Node, "Value", "Radius"), new Vector3(0, -0.03f, 0)), Water)
					.Label("Pool");
				var ring = p.Node("Mesh/Cylinder").Set("Vertices", 16).Set("Depth", 0.04f).From(Math(p, "Multiply", "Width", 0.75f).Node, "Value", "Radius");
				var foam = Paint(p, Place(p, ring, new Vector3(0, 0.04f, 0)), Foam).Label("Foam");
				var splash = Paint(p, Ico(p, 1, 1), Foam);
				var spots = p.Node("Mesh/Points").Set("Count", 6).From(RandVec(p, new Vector3(-1, 0, -1), new Vector3(1, 0.2f, 1), 8).Node, "Value", "Position");
				var size = Rand(p, 0.5f, 1.1f, 2);
				var splashes = Realize(p, Instance(p, Place(p, spots, null, null, Vec(p, "Width", 1f, "Width")), "Geometry", splash, Vec(p, null, Rand(p, 0, 360, 3), null),
					Vec(p, size, Math(p, "Multiply", size, 0.6f), size))).Label("Splashes");
				return Join(p, water, foam, splashes);
			});
			var rock = Group(b, PropGraphs.Load("Rock"), "Rock").FromInput("Seed", "Seed");
			var rim = b.Node("Curve/Curve Circle").Set("Resolution", 9).From(Math(b, "Multiply Add", "Width", 0.9f, 2.2f).Node, "Value", "Radius");
			var rimSpots = b.Node("Geometry/Delete Geometry").Setting("Domain", "Point")
				.From(b.Node("Curve/Curve to Points").Setting("Mode", "Evaluated").From(rim, "Curve", "Curve"), "Points", "Geometry").From(RandBool(b, 0.25f, 4).Node, "Value", "Selection");
			var rockSize = Rand(b, 1.2f, 2.4f, 5);
			var rimRocks = Instance(b, rimSpots, "Geometry", rock, Vec(b, null, Rand(b, 0, 360, 6), null), Vec(b, rockSize, rockSize, rockSize)).Label("Rocks round the pool");
			var lipLine = b.Node("Curve/Curve Line").Set("Start", new Vector3(-0.5f, 0, 0)).Set("End", new Vector3(0.5f, 0, 0));
			var lipSpots = Place(b, b.Node("Curve/Curve to Points").Setting("Mode", "Count").Set("Count", 2).From(lipLine, "Curve", "Curve"), null, null,
				Vec(b, Math(b, "Add", "Width", 2.4f), 1f, 1f));
			var lipRocks = Instance(b, lipSpots, "Geometry", rock, Vec(b, null, Rand(b, 0, 360, 7), null), Vec(b, 2.2f, 2.2f, 2.2f)).Label("Rocks at the lip");
			var poolAt = Place(b, Join(b, pool, Realize(b, rimRocks)), "End");
			var lipAt = Place(b, Realize(b, lipRocks), Vec(b, new F(start, "X"), Math(b, "Subtract", new F(start, "Y"), 1.2f), new F(start, "Z")));
			b.Output(Join(b, Slot(b, fall, Plain), Slot(b, poolAt, Plain), lipAt));
		}

		/// A wooden jetty out along +z from the shore at the origin, y = 0 the water: a planked deck Length long 0.7 m
		/// above the water on posts 2.5 m apart, a rowboat moored on its right and, for half the seeds, a sailboat on
		/// its left
		private static void Jetty(GraphBuilder b)
		{
			Seed(b);
			Param(b, "Length", ValueKind.Float, 12f, "How far it runs out over the water (m)", 4, 40, true);
			Param(b, "Width", ValueKind.Float, 2.4f, "The deck's width (m)", 1.2f, 4, true);
			const float deck = 0.7f;
			var line = b.Node("Curve/Curve Line").Set("Start", new Vector3(0, deck, -1)).From(Vec(b, 0f, deck, "Length").Node, "Vector", "End").Label("Shore to end");
			var plank = Paint(b, Place(b, Box(b, Vector3.one), new Vector3(0, -0.04f, 0), null, Vec(b, "Width", 0.08f, 0.36f)), Wood);
			var planks = Instance(b, b.Node("Curve/Curve to Points").Setting("Mode", "Length").Set("Length", 0.4f).From(line, "Curve", "Curve"), "Points", plank, null);
			var shade = b.Node("Utility/Mix").Setting("Type", "Color").Set("A", Wood).Set("B", OldWood).From(Rand(b, 0, 1, 1).Node, "Value", "Factor");
			var planksShaded = b.Node("Mesh/Set Color").Setting("Domain", "Instance").From(planks, "Instances", "Geometry").From(shade, "Result", "Color").Label("Planks");
			var halfIn = Math(b, "Subtract", Math(b, "Multiply", "Width", 0.5f), 0.12f);
			// Posts from 2.6 m under the water to 0.9 m over the deck (bollards to moor to)
			var post = Paint(b, Box(b, new Vector3(0.2f, 4.2f, 0.2f)), OldWood);
			var postPair = Join(b, Place(b, post, Vec(b, halfIn, -1.2f, 0f)), Place(b, post, Vec(b, Math(b, "Multiply", halfIn, -1f), -1.2f, 0f))).Label("A pair of posts");
			var posts = Instance(b, b.Node("Curve/Curve to Points").Setting("Mode", "Length").Set("Length", 2.5f).From(line, "Curve", "Curve"), "Points", postPair, null).Label("Posts");
			var rowboat = Place(b, Group(b, PropGraphs.Load("Rowboat"), "Rowboat").FromInput("Seed", "Seed"),
				Vec(b, Math(b, "Add", Math(b, "Multiply", "Width", 0.5f), 1.1f), 0f, Math(b, "Multiply", "Length", 0.55f)), new Vector3(0, -90, 0)).Label("Moored rowboat");
			var sailboat = Place(b, Group(b, PropGraphs.Load("Sailboat"), "Sailboat").FromInput("Seed", "Seed"),
				Vec(b, Math(b, "Subtract", Math(b, "Multiply", "Width", -0.5f), 1.6f), 0f, Math(b, "Multiply", "Length", 0.75f)), new Vector3(0, -90, 0));
			var maybe = b.Node("Utility/Switch").Setting("Type", "Geometry").From(RandBool(b, 0.5f, 2).Node, "Value", "Switch").From(sailboat, "Geometry", "True").Label("Sailboat for half");
			b.Output(Join(b, Slot(b, Realize(b, Join(b, planksShaded, posts)), Dappled), rowboat, maybe));
		}

		/// Boats moored along a shore Curve, Offset to its right (the water's side; negative: left), one every Spacing
		/// or so with gaps: rowboats and sailboats at the curve's height (the water level), turned a little at random
		private static void MooredBoats(GraphBuilder b)
		{
			Seed(b);
			var input = CurveIn(b, DefaultArc(b, 35, 10));
			Param(b, "Offset", ValueKind.Float, 6f, "Out from the shore, to the curve's right (m)", -40, 40, true);
			Param(b, "Spacing", ValueKind.Float, 12f, "Between moorings (m)", 4, 100, true);
			var offset = b.Node("Curve/Offset Curve").From(input, "Output", "Curve").FromInput("Offset", "Offset").Label("On the water");
			var spots = b.Node("Curve/Curve to Points").Setting("Mode", "Length").From(offset, "Curve", "Curve").FromInput("Spacing", "Length");
			var gaps = b.Node("Geometry/Delete Geometry").Setting("Domain", "Point").From(spots, "Points", "Geometry").From(RandBool(b, 0.3f, 1).Node, "Value", "Selection").Label("Some empty");
			GraphBuilder.NodeRef Choice(GraphBuilder.NodeRef shape) =>
				b.Node("Point/Instance on Points").From(b.Node("Mesh/Points").Set("Count", 1), "Points", "Points").From(shape, Out(shape), "Instance").From(b.Node("Input/Vector"), "Value", "Rotation");
			var choices = Join(b, Choice(Group(b, PropGraphs.Load("Rowboat"), "Rowboat").FromInput("Seed", "Seed")),
				Choice(Group(b, PropGraphs.Load("Rowboat"), "Rowboat").From(SeedPlus(b, 2), "Value", "Seed")),
				Choice(Group(b, PropGraphs.Load("Sailboat"), "Sailboat").FromInput("Seed", "Seed")));
			// Bows across the shore, give or take: the points' heading plus a quarter turn and some
			var turn = b.Node("Utility/Vector Math").Setting("Operation", "Add").From(spots, "Rotation", "A").From(RandVec(b, new Vector3(0, 60, 0), new Vector3(0, 120, 0), 3).Node, "Value", "B");
			var boats = b.Node("Point/Instance on Points").From(gaps, "Geometry", "Points").From(choices, "Geometry", "Instance").Set("Pick Instance", true)
				.From(RandInt(b, 0, 2, 4).Node, "Value", "Instance Index").From(turn, "Vector", "Rotation").Label("Boats");
			b.Output(Realize(b, boats));
		}

		/// The marsh's hero: a boardwalk along the Curve, Height above it, Width wide, its planks each a shade of weathered
		/// wood, on post pairs every 2.4 m reaching down into the mud, a handrail on its right, and a square viewing
		/// platform with a bench at its far end
		private static void MarshBoardwalk(GraphBuilder b)
		{
			Seed(b);
			var input = CurveIn(b, b.Node("Curve/Curve From Points").Set("Points", "-20,0,0; -8,0,5; 4,0,2; 18,0,8").Label("Default curve"));
			Param(b, "Height", ValueKind.Float, 0.6f, "The deck above the curve (m)", 0.1f, 3, true);
			Param(b, "Width", ValueKind.Float, 1.6f, "The deck's width (m)", 0.8f, 4, true);
			var raised = b.Node("Geometry/Set Position").From(input, "Output", "Geometry").From(Vec(b, 0f, "Height", 0f).Node, "Vector", "Offset").Label("Deck height");
			var planked = b.Node("Curve/Resample Curve").Setting("Mode", "Length").Set("Length", 0.5f).From(raised, "Geometry", "Curve").Label("A plank every 0.5 m");
			var shade = b.Node("Utility/Mix").Setting("Type", "Color").Set("A", Wood).Set("B", OldWood).From(Rand(b, 0, 1, 1).Node, "Value", "Factor");
			var shaded = b.Node("Mesh/Set Color").Setting("Domain", "Point").From(planked, "Curve", "Geometry").From(shade, "Result", "Color");
			var section = b.Node("Curve/Quadrilateral").FromInput("Width", "Width").Set("Height", 0.12f);
			var deck = Sweep(b, Place(b, shaded, new Vector3(0, -0.06f, 0)), section).Label("Planked deck");
			var halfIn = Math(b, "Subtract", Math(b, "Multiply", "Width", 0.5f), 0.1f);
			var post = Paint(b, Box(b, new Vector3(0.14f, 2.2f, 0.14f)), OldWood);
			var tall = Paint(b, Box(b, new Vector3(0.12f, 3.1f, 0.12f)), OldWood);
			var pair = Join(b, Place(b, tall, Vec(b, halfIn, -0.65f, 0f)), Place(b, post, Vec(b, Math(b, "Multiply", halfIn, -1f), -1.1f, 0f))).Label("Posts, the right one up to the rail");
			var posts = Realize(b, Instance(b, b.Node("Curve/Curve to Points").Setting("Mode", "Length").Set("Length", 2.4f).From(raised, "Geometry", "Curve"), "Points", pair, null)).Label("Posts");
			var railLine = b.Node("Curve/Offset Curve").From(raised, "Geometry", "Curve").From(halfIn.Node, "Value", "Offset");
			var rail = Paint(b, Sweep(b, railLine, Rect(b, -0.05f, 0.05f, 0.82f, 0.92f)), OldWood).Label("Handrail");
			// The far end: a square platform turned to the boardwalk's last heading, a bench looking out
			var endAt = b.Node("Curve/Sample Curve").Set("Factor", 1f).From(raised, "Geometry", "Curves");
			var heading = b.Node("Utility/Align Rotation to Vector").Setting("Axis", "Z").From(b.Node("Utility/Vector Math").Setting("Operation", "Multiply")
				.From(endAt, "Tangent", "A").Set("B", new Vector3(1, 0, 1)), "Vector", "Vector");
			var platform = Part(b, "Viewing Platform", p => Join(p,
				Paint(p, Box(p, new Vector3(3.6f, 0.12f, 3.6f)), Wood).Label("Deck"),
				Paint(p, Move(p, Box(p, new Vector3(0.16f, 2.2f, 0.16f)), new Vector3(1.6f, -1.1f, 1.6f)), OldWood),
				Paint(p, Move(p, Box(p, new Vector3(0.16f, 2.2f, 0.16f)), new Vector3(-1.6f, -1.1f, 1.6f)), OldWood),
				Paint(p, Move(p, Box(p, new Vector3(0.16f, 2.2f, 0.16f)), new Vector3(1.6f, -1.1f, 3.4f)), OldWood),
				Paint(p, Move(p, Box(p, new Vector3(0.16f, 2.2f, 0.16f)), new Vector3(-1.6f, -1.1f, 3.4f)), OldWood)));
			var platformAt = Place(b, Move(b, platform, new Vector3(0, -0.06f, 1.7f)), new F(endAt, "Position"), new F(heading, "Rotation")).Label("Viewing platform");
			var bench = Place(b, Move(b, Group(b, PropGraphs.Load("Bench"), "Bench").FromInput("Seed", "Seed"), new Vector3(0, 0, 2.6f)), new F(endAt, "Position"), new F(heading, "Rotation"));
			b.Output(Join(b, Slot(b, Join(b, deck, posts, rail, platformAt), Dappled), bench));
		}

		/// A small rocky wooded island, Radius across, its rim just under the water (y = 0): a lumpy mound, sand at the
		/// waterline, grass on top and rock on its steep sides, boulders round its shore, a few pines and oaks
		private static void Island(GraphBuilder b)
		{
			Seed(b);
			Param(b, "Radius", ValueKind.Float, 14f, "The island's radius at the waterline (m)", 5, 60, true);
			var mound = Part(b, "Mound", p =>
			{
				var ball = p.Node("Mesh/Ico Sphere").Set("Radius", 1f).Set("Subdivisions", 2);
				var rough = p.Node("Geometry/Set Position").From(ball, "Mesh", "Geometry").From(RandVec(p, new Vector3(-0.08f, -0.1f, -0.08f), new Vector3(0.08f, 0.12f, 0.08f), 1).Node, "Value", "Offset");
				var y = p.Node("Utility/Separate XYZ").From(p.Node("Input/Position"), "Position", "Vector");
				var under = p.Node("Utility/Compare").Setting("Operation", "Less Than").From(y, "Y", "A").Set("B", -0.3f);
				var cap = p.Node("Geometry/Delete Geometry").Setting("Domain", "Point").From(rough, "Geometry", "Geometry").From(under, "Result", "Selection").Label("Above the sea bed");
				var sized = Place(p, cap, new Vector3(0, -0.6f, 0), null, Vec(p, Math(p, "Multiply", "Radius", 1.05f), Math(p, "Multiply", "Radius", 0.4f), Math(p, "Multiply", "Radius", 1.05f)));
				var rock = Paint(p, sized, Rock);
				var pos = p.Node("Utility/Separate XYZ").From(p.Node("Input/Position"), "Position", "Vector");
				var normal = p.Node("Utility/Separate XYZ").From(p.Node("Input/Normal"), "Normal", "Vector");
				var gentle = p.Node("Utility/Compare").Setting("Operation", "Greater Than").From(normal, "Y", "A").Set("B", 0.55f);
				var grass = p.Node("Mesh/Set Color").From(rock, "Geometry", "Geometry").From(gentle, "Result", "Selection").Set("Color", Grass).Label("Grass on top");
				var low = p.Node("Utility/Compare").Setting("Operation", "Less Than").From(pos, "Y", "A").Set("B", 0.7f);
				return p.Node("Mesh/Set Color").From(grass, "Geometry", "Geometry").From(low, "Result", "Selection").Set("Color", Sand).Label("Sand at the waterline");
			});
			var shore = b.Node("Curve/Curve Circle").Set("Resolution", 10).From(Math(b, "Multiply", "Radius", 0.92f).Node, "Value", "Radius");
			var shoreSpots = b.Node("Geometry/Delete Geometry").Setting("Domain", "Point")
				.From(b.Node("Curve/Curve to Points").Setting("Mode", "Evaluated").From(shore, "Curve", "Curve"), "Points", "Geometry").From(RandBool(b, 0.35f, 2).Node, "Value", "Selection");
			var boulderSize = Rand(b, 1.2f, 2.6f, 3);
			var boulders = Instance(b, shoreSpots, "Geometry", Group(b, PropGraphs.Load("Rock"), "Rock").FromInput("Seed", "Seed"), Vec(b, null, Rand(b, 0, 360, 4), null),
				Vec(b, boulderSize, boulderSize, boulderSize)).Label("Boulders");
			// Trees on the top: points over a disc on the mound's crown, raised onto it by a ray down onto the mound
			var crown = b.Node("Mesh/Cylinder").Set("Vertices", 10).Set("Depth", 0.01f).From(Math(b, "Multiply", "Radius", 0.55f).Node, "Value", "Radius");
			var spots = b.Node("Point/Distribute Points on Faces").Setting("Mode", "Poisson Disk").From(crown, "Top", "Selection").From(crown, "Mesh", "Mesh").Set("Distance Min", 4.5f)
				.Set("Density Max", 0.2f).From(SeedPlus(b, 5), "Value", "Seed");
			var hit = b.Node("Sample/Raycast").From(mound, "Geometry", "Target Geometry").From(b.Node("Utility/Vector Math").Setting("Operation", "Add").From(b.Node("Input/Position"), "Position", "A").Set("B", new Vector3(0, 50, 0)), "Vector", "Source Position")
				.Set("Ray Direction", Vector3.down).Set("Ray Length", 100f);
			var onMound = b.Node("Geometry/Set Position").From(spots, "Points", "Geometry").From(hit, "Hit Position", "Position").Label("On the mound");
			GraphBuilder.NodeRef Choice(GraphBuilder.NodeRef shape) =>
				b.Node("Point/Instance on Points").From(b.Node("Mesh/Points").Set("Count", 1), "Points", "Points").From(shape, Out(shape), "Instance").From(b.Node("Input/Vector"), "Value", "Rotation");
			var species = Join(b, Choice(Group(b, TreeGraphs.Load("Pine"), "Pine").FromInput("Seed", "Seed")), Choice(Group(b, TreeGraphs.Load("Oak"), "Oak").FromInput("Seed", "Seed")));
			var treeHeight = Rand(b, 6, 10, 6);
			var trees = b.Node("Point/Instance on Points").From(onMound, "Geometry", "Points").From(species, "Geometry", "Instance").Set("Pick Instance", true)
				.From(RandInt(b, 0, 1, 7).Node, "Value", "Instance Index").From(Vec(b, null, Rand(b, 0, 360, 8), null).Node, "Vector", "Rotation")
				.From(Vec(b, treeHeight, treeHeight, treeHeight).Node, "Vector", "Scale").Label("Pines and oaks");
			b.Output(Slot(b, Join(b, mound, Realize(b, boulders), Realize(b, trees)), Dappled));
		}

		/// A hedgerow along a field's edge (the Curve): a clipped hedge Height high and Width wide in a few greens, lumpy
		/// along its top, with a tree standing out of it every Tree Spacing or so (oak, maple, birch)
		private static void Hedgerow(GraphBuilder b)
		{
			Seed(b);
			var input = CurveIn(b, b.Node("Curve/Curve From Points").Set("Points", "-30,0,0; 0,0,3; 30,0,0").Label("Default curve"));
			Param(b, "Height", ValueKind.Float, 1.6f, "The hedge's height (m)", 0.6f, 4, true);
			Param(b, "Width", ValueKind.Float, 1.3f, "The hedge's width (m)", 0.5f, 4, true);
			Param(b, "Tree Spacing", ValueKind.Float, 20f, "About this far between its trees (m)", 4, 100, true);
			var stepped = b.Node("Curve/Resample Curve").Setting("Mode", "Length").Set("Length", 1.5f).From(input, "Output", "Curve");
			var shade = b.Node("Utility/Mix").Setting("Type", "Color").Set("A", Hedge).Set("B", Garden).From(Rand(b, 0, 0.6f, 1).Node, "Value", "Factor");
			var greens = b.Node("Mesh/Set Color").Setting("Domain", "Point").From(stepped, "Curve", "Geometry").From(shade, "Result", "Color");
			var lifted = Place(b, greens, Vec(b, 0f, Math(b, "Multiply Add", "Height", 0.5f, -0.1f), 0f)).Label("Half its height up");
			var hedge = Sweep(b, lifted, b.Node("Curve/Quadrilateral").FromInput("Width", "Width").FromInput("Height", "Height")).Label("Hedge");
			var lump = Ico(b, 1, 0);
			var lumpSize = Rand(b, 0.35f, 0.6f, 2);
			var lumpSpots = Place(b, b.Node("Curve/Curve to Points").Setting("Mode", "Length").Set("Length", 1.8f).From(input, "Output", "Curve"), Vec(b, 0f, Math(b, "Subtract", "Height", 0.15f), 0f));
			var lumps = Instance(b, lumpSpots, "Geometry", Paint(b, lump, Hedge), Vec(b, null, Rand(b, 0, 360, 3), null), Vec(b, Math(b, "Multiply", lumpSize, 1.2f), lumpSize, lumpSize))
				.Label("Lumpy top");
			var treeSpots = b.Node("Geometry/Delete Geometry").Setting("Domain", "Point")
				.From(b.Node("Curve/Curve to Points").Setting("Mode", "Length").FromInput("Tree Spacing", "Length").From(input, "Output", "Curve"), "Points", "Geometry")
				.From(RandBool(b, 0.3f, 4).Node, "Value", "Selection");
			GraphBuilder.NodeRef Choice(GraphBuilder.NodeRef shape) =>
				b.Node("Point/Instance on Points").From(b.Node("Mesh/Points").Set("Count", 1), "Points", "Points").From(shape, Out(shape), "Instance").From(b.Node("Input/Vector"), "Value", "Rotation");
			var species = Join(b, Choice(Group(b, TreeGraphs.Load("Oak"), "Oak").FromInput("Seed", "Seed")), Choice(Group(b, TreeGraphs.Load("Maple"), "Maple").FromInput("Seed", "Seed")),
				Choice(Group(b, TreeGraphs.Load("Birch"), "Birch").FromInput("Seed", "Seed")));
			var treeHeight = Rand(b, 7, 11, 5);
			var trees = b.Node("Point/Instance on Points").From(treeSpots, "Geometry", "Points").From(species, "Geometry", "Instance").Set("Pick Instance", true)
				.From(RandInt(b, 0, 2, 6).Node, "Value", "Instance Index").From(Vec(b, null, Rand(b, 0, 360, 7), null).Node, "Vector", "Rotation")
				.From(Vec(b, treeHeight, treeHeight, treeHeight).Node, "Vector", "Scale").Label("Hedgerow trees");
			b.Output(Slot(b, Join(b, hedge, Realize(b, lumps), Realize(b, trees)), Dappled));
		}

		/// A strip of pebbles Width wide along a shore Curve: small flat stones in greys and warm browns, one every
		/// Spacing or so along it, scattered across the strip
		private static void ShorePebbles(GraphBuilder b)
		{
			Seed(b);
			var input = CurveIn(b, DefaultArc(b, 20, 6));
			Param(b, "Width", ValueKind.Float, 3f, "The strip's width (m)", 0.5f, 20, true);
			Param(b, "Spacing", ValueKind.Float, 0.3f, "One pebble every this far along the shore (m)", 0.05f, 5, true);
			var spots = b.Node("Curve/Curve to Points").Setting("Mode", "Length").From(input, "Output", "Curve").FromInput("Spacing", "Length");
			var across = b.Node("Utility/Vector Math").Setting("Operation", "Cross Product").From(spots, "Tangent", "A").From(spots, "Normal", "B").Label("Across the shore");
			var spread = b.Node("Utility/Vector Math").Setting("Operation", "Scale").From(across, "Vector", "A").From(Math(b, "Multiply", "Width", Rand(b, -0.5f, 0.5f, 1)).Node, "Value", "Scale");
			var scattered = b.Node("Geometry/Set Position").From(spots, "Points", "Geometry").From(spread, "Vector", "Offset").Label("Scattered across");
			var pebble = b.Node("Mesh/UV Sphere").Set("Segments", 5).Set("Rings", 3).Set("Radius", 1f);
			var size = Rand(b, 0.07f, 0.28f, 2);
			var stones = Instance(b, scattered, "Geometry", Place(b, pebble, new Vector3(0, 0.25f, 0)), RandVec(b, new Vector3(-8, 0, -8), new Vector3(8, 360, 8), 3),
				Vec(b, size, Math(b, "Multiply", size, 0.45f), Math(b, "Multiply", size, 0.75f)));
			var tone = b.Node("Utility/Mix").Setting("Type", "Color").Set("A", Pebble).Set("B", PebbleWarm).From(Rand(b, 0, 1, 4).Node, "Value", "Factor");
			var toned = b.Node("Mesh/Set Color").Setting("Domain", "Instance").From(stones, "Instances", "Geometry").From(tone, "Result", "Color").Label("Pebbles");
			b.Output(Slot(b, Realize(b, toned), Plain));
		}
	}
}
