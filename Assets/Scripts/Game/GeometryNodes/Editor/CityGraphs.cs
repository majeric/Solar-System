using System;
using System.Collections.Generic;
using System.Globalization;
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
	/// The garden city's visual target (Majeric's reference, 2026-10-01) as graphs the landscape places: the cyan tram
	/// and its track and stops, skywalks, red cycle lanes, wind turbines, roof solar arrays and cafés, vines down the
	/// facades, blossom trees, the fountain plaza at the city's heart, and planting round the buildings (gardens gone
	/// wild, roof planting). Built at real size standing on y = 0; curve-driven graphs follow their Curve input (a
	/// default arc when none is given, so they show in the editor). Material slots as the landscape's renderer has
	/// them: 0 plain (white, metal, glass at alpha 0), 1 dappled plants, 2 earthen stucco. Every graph has a Seed.
	/// The building blocks here are shared with WaterGraphs.
	public static class CityGraphs
	{
		public const string Folder = "Assets/GeometryNodes/City";

		public static readonly string[] Names =
		{
			"Tram", "Tram Track", "Tram Stop", "Skywalk", "Cycle Lane", "Wind Turbine", "Roof Solar Array", "Roof Cafe", "Facade Vines",
			"Blossom Tree", "White Blossom Tree", "Fountain Plaza", "Garden Gone Wild", "Roof Planting",
		};

		/// The tram's wheels stand on the rails, this far above the track's curve
		public const float RailTop = 0.3f;

		internal const int Plain = 0, Dappled = 1, Earthen = 2;

		// Fair Weather's palette: white structure, blue glass, cyan only for transit, lights and railings
		public static readonly Color White = new(0.97f, 0.97f, 0.96f);
		public static readonly Color WarmWhite = new(0.95f, 0.92f, 0.86f);
		public static readonly Color Accent = new(0.30f, 0.80f, 0.90f);
		public static readonly Color Glass = new(0.20f, 0.42f, 0.68f, 0);
		public static readonly Color DoorGlass = new(0.12f, 0.26f, 0.44f, 0);
		public static readonly Color Dark = new(0.20f, 0.21f, 0.23f);
		public static readonly Color Metal = new(0.52f, 0.54f, 0.57f);
		public static readonly Color Wood = new(0.56f, 0.41f, 0.28f);
		public static readonly Color CutWood = new(0.72f, 0.57f, 0.40f);
		public static readonly Color Stone = new(0.64f, 0.62f, 0.58f);
		public static readonly Color Paving = new(0.88f, 0.84f, 0.77f);
		public static readonly Color PavingDark = new(0.74f, 0.66f, 0.58f);
		/// The reference's cycle lanes: a soft brick red
		public static readonly Color CycleRed = new(0.78f, 0.42f, 0.38f);
		public static readonly Color Solar = new(0.13f, 0.20f, 0.40f);
		public static readonly Color Hedge = new(0.27f, 0.48f, 0.20f);
		public static readonly Color Garden = new(0.40f, 0.63f, 0.29f);
		public static readonly Color Grass = new(0.46f, 0.64f, 0.28f);
		public static readonly Color Vine = new(0.36f, 0.52f, 0.22f);
		public static readonly Color VineLight = new(0.48f, 0.62f, 0.26f);
		public static readonly Color Pink = new(0.95f, 0.66f, 0.78f);
		public static readonly Color BlossomWhite = new(0.97f, 0.95f, 0.93f);
		public static readonly Color[] Flowers = { new(0.95f, 0.82f, 0.25f), new(0.96f, 0.95f, 0.92f), new(0.64f, 0.44f, 0.80f) };

		/// True while CreateAll saves assets; false builds every graph in memory (tests, renders of unsaved code)
		private static bool _save;

		[MenuItem("Tools/Geometry Nodes/Create City Graphs")]
		private static void Menu() => Debug.Log($"Made {CreateAll().Count} city graphs in {Folder}");

		/// Makes (or remakes, keeping their asset ids) every city graph; save false builds them in memory only. Returns
		/// them by name.
		public static Dictionary<string, GeometryGraph> CreateAll(bool save = true)
		{
			_save = save;
			if (save) EnsureFolder(Folder);
			var all = new Dictionary<string, GeometryGraph>
			{
				["Tram"] = Make(Folder, "Tram", Tram),
				["Tram Track"] = Make(Folder, "Tram Track", TramTrack),
				["Tram Stop"] = Make(Folder, "Tram Stop", TramStop),
				["Skywalk"] = Make(Folder, "Skywalk", Skywalk),
				["Cycle Lane"] = Make(Folder, "Cycle Lane", CycleLane),
				["Wind Turbine"] = Make(Folder, "Wind Turbine", WindTurbine),
				["Roof Solar Array"] = Make(Folder, "Roof Solar Array", RoofSolarArray),
				["Roof Cafe"] = Make(Folder, "Roof Cafe", RoofCafe),
				["Facade Vines"] = Make(Folder, "Facade Vines", FacadeVines),
				["Blossom Tree"] = Make(Folder, "Blossom Tree", b => BlossomTree(b, Pink, new Color(1, 0.88f, 0.92f))),
				["White Blossom Tree"] = Make(Folder, "White Blossom Tree", b => BlossomTree(b, BlossomWhite, new Color(0.98f, 0.76f, 0.84f))),
			};
			all["Fountain Plaza"] = Make(Folder, "Fountain Plaza", b => FountainPlaza(b, all["Blossom Tree"], all["White Blossom Tree"]));
			all["Garden Gone Wild"] = Make(Folder, "Garden Gone Wild", GardenGoneWild);
			all["Roof Planting"] = Make(Folder, "Roof Planting", RoofPlanting);
			if (save) AssetDatabase.SaveAssets();
			return all;
		}

		/// A saved city graph by name, or null before Create City Graphs has run
		public static GeometryGraph Load(string name) => AssetDatabase.LoadAssetAtPath<GeometryGraph>($"{Folder}/{name}.asset");

		// ---- transit

		private const float SectionLength = 9, SectionGap = 0.6f;

		/// The car body's section (x across, y up from the wheels' foot): a skirt, upright sides, a rounded roof
		private static readonly Vector2[] BodySection =
		{
			new(1.3f, 0.55f), new(1.35f, 1.1f), new(1.35f, 2.7f), new(1.22f, 3.2f), new(0.75f, 3.42f),
			new(-0.75f, 3.42f), new(-1.22f, 3.2f), new(-1.35f, 2.7f), new(-1.35f, 1.1f), new(-1.3f, 0.55f),
		};

		/// A low-floor tram in white with a cyan band, its length along z (front +z, so it follows a curve's points'
		/// rotation), the wheels' foot on y = 0 (stand it RailTop above the track's curve): two or three 9 m sections
		/// (by seed) joined by bellows, a blunt nose with a raked windscreen at each end, glass along the sides, two
		/// doors a side per section, a pantograph on the roof
		private static void Tram(GraphBuilder b)
		{
			Seed(b);
			var section = Part(b, "Car Section", p =>
			{
				var line = p.Node("Curve/Curve Line").Set("Start", new Vector3(0, 0, -SectionLength / 2)).Set("End", new Vector3(0, 0, SectionLength / 2));
				var body = Paint(p, Sweep(p, line, Profile(p, BodySection, 0)), White).Label("Body");
				var windows = Pair(p, new Vector3(0.05f, 1.05f, SectionLength - 1), new Vector3(1.36f, 2.1f, 0), Glass).Label("Windows");
				var band = Pair(p, new Vector3(0.05f, 0.22f, SectionLength - 0.2f), new Vector3(1.365f, 1.4f, 0), Accent).Label("Cyan band");
				var doors = Join(p, Pair(p, new Vector3(0.06f, 2.0f, 1.3f), new Vector3(1.375f, 1.55f, -2.2f), DoorGlass),
					Pair(p, new Vector3(0.06f, 2.0f, 1.3f), new Vector3(1.375f, 1.55f, 2.2f), DoorGlass)).Label("Doors");
				var bogies = Join(p, BoxAt(p, new Vector3(2.2f, 0.5f, 2.2f), new Vector3(0, 0.28f, -2.8f), Dark), BoxAt(p, new Vector3(2.2f, 0.5f, 2.2f), new Vector3(0, 0.28f, 2.8f), Dark)).Label("Bogies");
				var roof = Join(p,
					BoxAt(p, new Vector3(1.8f, 0.3f, 2.4f), new Vector3(0, 3.55f, -2.6f), White).Label("Roof unit"),
					Paint(p, Move(p, Box(p, new Vector3(0.06f, 0.06f, 1.3f)), new Vector3(0, 3.82f, -0.35f), null, new Vector3(-30, 0, 0)), Dark),
					Paint(p, Move(p, Box(p, new Vector3(0.06f, 0.06f, 1.3f)), new Vector3(0, 3.82f, 0.35f), null, new Vector3(30, 0, 0)), Dark),
					BoxAt(p, new Vector3(1.6f, 0.05f, 0.08f), new Vector3(0, 4.15f, 0), Dark)).Label("Roof unit and pantograph");
				return Join(p, body, windows, band, doors, bogies, roof);
			});
			var nose = Part(b, "Nose", p =>
			{
				// The body's section swept along a short line at mid height, narrowing towards the front (the points'
				// radius), so the nose rounds in and rakes up; a flat cap carries the windscreen
				var line = p.Node("Curve/Curve From Points").Set("Points", "0,1.9,0,1; 0,1.9,0.6,0.96; 0,1.86,1.1,0.86; 0,1.78,1.45,0.7");
				var shell = Paint(p, Sweep(p, line, Profile(p, BodySection, -1.9f)), White).Label("Shell");
				var face = Join(p,
					BoxAt(p, new Vector3(1.55f, 0.85f, 0.04f), new Vector3(0, 2.3f, 1.47f), Glass).Label("Windscreen"),
					BoxAt(p, new Vector3(1.75f, 0.16f, 0.04f), new Vector3(0, 1.5f, 1.47f), Accent).Label("Cyan band"),
					Pair(p, new Vector3(0.3f, 0.12f, 0.04f), new Vector3(0.55f, 1.18f, 1.47f), WarmWhite).Label("Headlamps"));
				return Join(p, shell, face);
			});

			GraphBuilder.NodeRef Train(int sections)
			{
				var parts = new List<GraphBuilder.NodeRef>();
				const float pitch = SectionLength + SectionGap;
				var half = (sections * SectionLength + (sections - 1) * SectionGap) / 2;
				for (var k = 0; k < sections; k++) parts.Add(Move(b, section, new Vector3(0, 0, (k - (sections - 1) / 2f) * pitch)));
				for (var k = 0; k < sections - 1; k++)
					parts.Add(BoxAt(b, new Vector3(2.4f, 2.6f, SectionGap + 0.1f), new Vector3(0, 1.95f, (k - (sections - 2) / 2f) * pitch), Dark).Label("Bellows"));
				parts.Add(Move(b, nose, new Vector3(0, 0, half)));
				parts.Add(Move(b, nose, new Vector3(0, 0, -half), null, new Vector3(0, 180, 0)));
				return Join(b, parts.ToArray()).Label($"{sections} sections");
			}

			var tram = b.Node("Utility/Switch").Setting("Type", "Geometry").From(RandBool(b, 0.5f, 1).Node, "Value", "Switch")
				.From(Train(3), "Geometry", "True").From(Train(2), "Geometry", "False").Label("Two or three sections");
			b.Output(Slot(b, tram, Plain));
		}

		/// A tram track along the Curve: a planted bed between stone kerbs, two rails at standard gauge whose tops are
		/// RailTop above the curve
		private static void TramTrack(GraphBuilder b)
		{
			Seed(b);
			var curve = CurveIn(b, DefaultArc(b, 30, 18));
			const float gauge = 1.435f / 2, rail = 0.035f;
			var bed = Slot(b, Paint(b, Sweep(b, curve, Profile(b, new Vector2[] { new(-1.65f, -0.2f), new(1.65f, -0.2f), new(1.55f, 0.15f), new(-1.55f, 0.15f) }, 0)), Grass), Dappled)
				.Label("Planted bed");
			var kerbs = Paint(b, Sweep(b, curve, Join(b, Rect(b, -1.9f, -1.6f, -0.25f, 0.22f), Rect(b, 1.6f, 1.9f, -0.25f, 0.22f))), Stone).Label("Kerbs");
			var rails = Paint(b, Sweep(b, curve, Join(b, Rect(b, -gauge - rail, -gauge + rail, 0.1f, RailTop), Rect(b, gauge - rail, gauge + rail, 0.1f, RailTop))), Metal)
				.Label("Rails");
			b.Output(Join(b, bed, Slot(b, Join(b, kerbs, rails), Plain)));
		}

		/// A tram stop, its platform 16 m along x, the track's side towards +z: a raised platform with a cyan edge, a
		/// cyan canopy on white posts over a glass back and sides, a bench under it, a planter and a lamp (a real light)
		/// at the ends, a cyan stop sign
		private static void TramStop(GraphBuilder b)
		{
			Seed(b);
			const float top = 0.35f;
			var platform = Part(b, "Platform", p => Join(p,
				BoxAt(p, new Vector3(16, top, 3), new Vector3(0, top / 2, 0), Paving),
				BoxAt(p, new Vector3(16, 0.02f, 0.3f), new Vector3(0, top + 0.01f, 1.3f), Accent).Label("Cyan edge")));
			var shelter = Part(b, "Shelter", p => Join(p,
				BoxAt(p, new Vector3(6.6f, 0.12f, 2.4f), new Vector3(0, top + 2.6f, -0.3f), Accent).Label("Cyan canopy"),
				Pair(p, new Vector3(0.12f, 2.6f, 0.12f), new Vector3(3.1f, top + 1.3f, -1.2f), White).Label("Posts"),
				BoxAt(p, new Vector3(6.1f, 2.3f, 0.05f), new Vector3(0, top + 1.2f, -1.2f), Glass).Label("Glass back"),
				Pair(p, new Vector3(0.05f, 2.3f, 1.5f), new Vector3(3.05f, top + 1.2f, -0.45f), Glass).Label("Glass sides")));
			var sign = Part(b, "Sign", p => Join(p,
				BoxAt(p, new Vector3(0.1f, 2.6f, 0.1f), new Vector3(5.6f, top + 1.3f, 0.6f), White),
				BoxAt(p, new Vector3(0.7f, 0.7f, 0.08f), new Vector3(5.6f, top + 2.4f, 0.6f), Accent).Label("Transit sign")));
			var bench = Move(b, Group(b, PropGraphs.Load("Bench"), "Bench").FromInput("Seed", "Seed"), new Vector3(0, top, -0.6f));
			var planter = Move(b, Group(b, PropGraphs.Load("Planter"), "Planter").FromInput("Seed", "Seed"), new Vector3(7, top, -0.5f));
			var lamp = Move(b, Group(b, PropGraphs.Load("Lamp"), "Lamp"), new Vector3(-7, top, -0.9f));
			b.Output(Join(b, Slot(b, Join(b, platform, shelter, sign), Plain), bench, planter, lamp));
		}

		/// A glass skywalk from Start to End (its deck's walking surface; in the graph's frame): Town/Way's raised deck
		/// with glass railings under a glass barrel roof on white ribs every 4 m. Piers only where it stands over a
		/// Ground given (none: the towers at its ends hold it).
		private static void Skywalk(GraphBuilder b)
		{
			Seed(b);
			Param(b, "Start", ValueKind.Vector, new Vector3(-14, 10, 0), "One end of the deck (its walking surface)");
			Param(b, "End", ValueKind.Vector, new Vector3(14, 10, 0), "The other end");
			Param(b, "Width", ValueKind.Float, 3f, "The deck's width (m)", 1.5f, 6, true);
			Param(b, "Ground", ValueKind.Geometry, null, "The ground under it, for piers where it stands high over it (none: no piers)");
			var line = b.Node("Curve/Curve Line").FromInput("Start", "Start").FromInput("End", "End").Label("Start to end");
			var deck = b.Node("Town/Way").Setting("Mode", "Raised").Setting("Union", false).Set("Height", 0f).FromInput("Width", "Width")
				.From(line, "Curve", "Curve").FromInput("Ground", "Ground").Label("Deck, railings, piers");
			var vault = CivicPart("Vault");
			var along = b.Node("Utility/Vector Math").Setting("Operation", "Subtract").FromInput("End", "A").FromInput("Start", "B").Label("Along");
			var length = b.Node("Utility/Vector Math").Setting("Operation", "Length").From(along, "Vector", "A");
			var middle = b.Node("Utility/Vector Math").Setting("Operation", "Multiply Add").FromInput("Start", "A").Set("B", Vector3.one * 0.5f)
				.From(b.Node("Utility/Vector Math").Setting("Operation", "Scale").FromInput("End", "A").Set("Scale", 0.5f), "Vector", "C").Label("Middle");
			var turn = b.Node("Utility/Align Rotation to Vector").Setting("Axis", "Z").From(along, "Vector", "Vector");
			var half = Math(b, "Multiply", "Width", 0.5f);
			var shell = b.Node("Geometry/Transform").From(b.Node("Group/Node Group").Set("Graph", vault).Set("Colour", Glass).Set("Segments", 8).Label("Glass vault"), "Geometry", "Geometry")
				.From(middle, "Vector", "Translation").From(turn, "Rotation", "Rotation").From(Vec(b, half, 2.7f, new F(length, "Value")).Node, "Vector", "Scale").Label("Glass roof");
			var ribSpots = b.Node("Curve/Curve to Points").Setting("Mode", "Length").Set("Length", 4f).From(line, "Curve", "Curve");
			var rib = b.Node("Group/Node Group").Set("Graph", vault).Set("Colour", White).Set("Segments", 8).Label("Rib");
			var ribs = Realize(b, b.Node("Point/Instance on Points").From(ribSpots, "Points", "Points").From(rib, "Geometry", "Instance")
				.From(Vec(b, Math(b, "Add", half, 0.04f), 2.76f, 0.16f).Node, "Vector", "Scale")).Label("White ribs");
			b.Output(Slot(b, Join(b, deck, shell, ribs), Plain));
		}

		/// A red cycle lane along the Curve, Offset to its right (negative: left), a dashed white line down its middle
		private static void CycleLane(GraphBuilder b)
		{
			Seed(b);
			var input = CurveIn(b, DefaultArc(b, 30, 14));
			Param(b, "Offset", ValueKind.Float, 3f, "How far right of the curve its middle runs (m; negative: left)", -10, 10, true);
			Param(b, "Width", ValueKind.Float, 1.8f, "The lane's width (m)", 1, 4, true);
			var curve = b.Node("Curve/Offset Curve").From(input, "Output", "Curve").FromInput("Offset", "Offset").Label("Beside the walk");
			var flat = b.Node("Curve/Quadrilateral").FromInput("Width", "Width").Set("Height", 0.2f).Label("Lane section");
			var raised = b.Node("Geometry/Set Position").From(curve, "Curve", "Geometry").Set("Offset", new Vector3(0, 0.03f, 0)).Label("0.13 m proud");
			var lane = Paint(b, Sweep(b, raised, flat), CycleRed).Label("Red lane");
			var dashSpots = b.Node("Curve/Curve to Points").Setting("Mode", "Length").Set("Length", 3f).From(curve, "Curve", "Curve");
			var dash = Paint(b, Move(b, b.Node("Mesh/Grid").Set("Size X", 0.12f).Set("Size Y", 1.4f).Set("Vertices X", 2).Set("Vertices Y", 2), new Vector3(0, 0.135f, 0)), White);
			var dashes = Realize(b, b.Node("Point/Instance on Points").From(dashSpots, "Points", "Points").From(dash, "Geometry", "Instance")).Label("Dashed line");
			b.Output(Slot(b, Join(b, lane, dashes), Plain));
		}

		// ---- energy and roofs

		/// A wind turbine: a tapering white tower (hub 32-38 m up, by seed) on a pad, a nacelle facing +z, a spinner
		/// and three 16 m blades, the seed turning the rotor
		private static void WindTurbine(GraphBuilder b)
		{
			Seed(b);
			var hub = Const(b, 32, 38, 1);
			var tower = Part(b, "Tower", p =>
			{
				var height = Const(p, 32, 38, 1);
				var unit = Move(p, Frustum(p, 10, 1.5f, 0.75f, 1), new Vector3(0, 0.5f, 0));
				return Join(p, Paint(p, Place(p, unit, null, null, Vec(p, 1f, height, 1f)), White),
					Paint(p, Move(p, Cyl(p, 12, 3, 0.4f), new Vector3(0, 0.2f, 0)), Stone).Label("Pad"));
			});
			var head = Part(b, "Nacelle and Rotor", p =>
			{
				var nacelle = Join(p,
					BoxAt(p, new Vector3(1.7f, 1.8f, 5), new Vector3(0, 0, -0.8f), White),
					Paint(p, Move(p, Frustum(p, 8, 0.95f, 0.12f, 1.6f), new Vector3(0, 0, 2.5f), null, new Vector3(90, 0, 0)), White).Label("Spinner"));
				// A blade along +y from the hub, flattened; three of them turned about z, the rotor's axis
				var blade = Paint(p, Move(p, Frustum(p, 4, 0.7f, 0.12f, 16), new Vector3(0, 8.4f, 0), new Vector3(1, 1, 0.25f)), White);
				var spots = p.Node("Mesh/Points").Set("Count", 3).Set("Position", new Vector3(0, 0, 2.1f));
				var turn = AddF(p, Mul(p, Index(p), 120), Const(p, 0, 120, 2));
				var blades = Realize(p, Instance(p, spots, "Points", blade, Vec(p, null, null, turn))).Label("Three blades");
				return Join(p, nacelle, blades);
			});
			var up = Place(b, head, Vec(b, 0f, Math(b, "Add", hub, 0.6f), 0f)).Label("On top");
			b.Output(Slot(b, Join(b, tower, up), Plain));
		}

		/// Rows of solar panels on frames over a Width x Depth roof (centred, y = 0 the roof): 1 x 1.6 m modules tilted
		/// Tilt degrees towards +z, white frames, a back leg each
		private static void RoofSolarArray(GraphBuilder b)
		{
			Seed(b);
			Param(b, "Width", ValueKind.Float, 10f, "Along x (m)", 2, 60, true);
			Param(b, "Depth", ValueKind.Float, 6f, "Along z (m)", 2.5f, 60, true);
			Param(b, "Tilt", ValueKind.Float, 25f, "The panels' tilt (degrees)", 0, 45, true);
			var cols = Floor(b, Math(b, "Divide", Math(b, "Subtract", "Width", 0.6f), 1.05f));
			var rows = Floor(b, Math(b, "Divide", Math(b, "Subtract", "Depth", 0.6f), 2.4f));
			var grid = b.Node("Mesh/Grid").From(Math(b, "Multiply", Math(b, "Subtract", new F(cols, "Integer"), 1f), 1.05f).Node, "Value", "Size X")
				.From(Math(b, "Multiply", Math(b, "Subtract", new F(rows, "Integer"), 1f), 2.4f).Node, "Value", "Size Y")
				.From(cols, "Integer", "Vertices X").From(rows, "Integer", "Vertices Y").Label("A module every 1.05 m, a row every 2.4 m");
			var spots = b.Node("Mesh/Mesh to Points").From(grid, "Mesh", "Mesh");
			var module = Part(b, "Module", p =>
			{
				var panel = Join(p,
					BoxAt(p, new Vector3(1.0f, 0.04f, 1.6f), new Vector3(0, 0.02f, 0), Solar).Label("Panel"),
					BoxAt(p, new Vector3(1.04f, 0.03f, 1.64f), new Vector3(0, -0.015f, 0), White).Label("Frame"));
				// Turned about x by +Tilt: the back (-z) edge rises, so the panel faces +z; the leg holds up that edge
				var tilted = Place(p, panel, new Vector3(0, 0.25f, 0), Vec(p, "Tilt", 0f, 0f));
				var leg = BoxAt(p, new Vector3(0.06f, 0.5f, 0.06f), new Vector3(0, 0.25f, -0.62f), White).Label("Back leg");
				return Join(p, tilted, leg);
			});
			b.Output(Slot(b, Realize(b, Instance(b, spots, "Points", module, Vec(b, null, null, null))), Plain));
		}

		/// A roof café over a Width x Depth roof (centred, y = 0 the roof): a timber pergola with vines over a long
		/// table at the back left, tables with umbrellas (the Colour) and stools in the front, planters along the front
		/// edge
		private static void RoofCafe(GraphBuilder b)
		{
			Seed(b);
			Param(b, "Width", ValueKind.Float, 12f, "Along x (m)", 6, 40, true);
			Param(b, "Depth", ValueKind.Float, 8f, "Along z (m)", 6, 40, true);
			Colour(b, WarmWhite, "The umbrellas");
			var pergola = Part(b, "Pergola", p =>
			{
				var posts = Join(p, Pair(p, new Vector3(0.16f, 2.6f, 0.16f), new Vector3(2.4f, 1.3f, -1.6f), Wood), Pair(p, new Vector3(0.16f, 2.6f, 0.16f), new Vector3(2.4f, 1.3f, 1.6f), Wood));
				var beams = Join(p, BoxAt(p, new Vector3(5.4f, 0.2f, 0.14f), new Vector3(0, 2.7f, -1.6f), Wood), BoxAt(p, new Vector3(5.4f, 0.2f, 0.14f), new Vector3(0, 2.7f, 1.6f), Wood));
				var slats = Row(p, Paint(p, Box(p, new Vector3(0.08f, 0.12f, 4)), Wood), 11, new Vector3(-2.5f, 2.86f, 0), new Vector3(2.5f, 2.86f, 0), "Slats");
				var vines = Slot(p, Join(p,
					Paint(p, Move(p, Ico(p, 0.8f, 0), new Vector3(-1.6f, 3.0f, -1.2f), new Vector3(1.4f, 0.4f, 1)), Vine),
					Paint(p, Move(p, Ico(p, 0.7f, 0), new Vector3(1.2f, 3.0f, 0.9f), new Vector3(1.5f, 0.4f, 1.1f)), VineLight),
					Paint(p, Move(p, Ico(p, 0.5f, 0), new Vector3(2.4f, 1.6f, 1.6f), new Vector3(0.5f, 2.2f, 0.5f)), Vine)), Dappled).Label("Vines");
				var table = Join(p, BoxAt(p, new Vector3(3.6f, 0.06f, 0.9f), new Vector3(0, 0.75f, 0), CutWood), Pair(p, new Vector3(0.08f, 0.72f, 0.7f), new Vector3(1.5f, 0.36f, 0), Wood),
					Pair(p, new Vector3(3.4f, 0.45f, 0.3f), new Vector3(0, 0.225f, 0.85f), Wood)).Label("Long table and benches");
				return Join(p, Slot(p, Join(p, posts, beams, slats, table), Dappled), vines);
			});
			var pergolaAt = Place(b, pergola, Vec(b, Math(b, "Add", Math(b, "Multiply", "Width", -0.5f), 3.6f), 0f, Math(b, "Add", Math(b, "Multiply", "Depth", -0.5f), 2.6f)))
				.Label("Back left");
			var table1 = Part(b, "Table and Umbrella", p => Join(p,
				Paint(p, Move(p, Cyl(p, 6, 0.45f, 0.04f), new Vector3(0, 0.74f, 0)), White),
				Paint(p, Move(p, Cyl(p, 4, 0.05f, 2.3f), new Vector3(0, 1.15f, 0)), White),
				Paint(p, Move(p, Frustum(p, 8, 1.3f, 0.05f, 0.45f, false), new Vector3(0, 2.3f, 0)), "Colour").Label("Umbrella"),
				Paint(p, Move(p, Frustum(p, 8, 1.3f, 0.05f, 0.45f, false), new Vector3(0, 2.29f, 0), new Vector3(-1, 1, 1)), "Colour").Label("Umbrella underside"),
				Slot(p, Join(p, BoxAt(p, new Vector3(0.36f, 0.44f, 0.36f), new Vector3(0.75f, 0.22f, 0), Wood), BoxAt(p, new Vector3(0.36f, 0.44f, 0.36f), new Vector3(-0.75f, 0.22f, 0), Wood)), Dappled)
					.Label("Stools")));
			var tableGrid = b.Node("Mesh/Grid").From(Math(b, "Subtract", "Width", 3.5f).Node, "Value", "Size X").From(Math(b, "Maximum", Math(b, "Subtract", "Depth", 6.5f), 0.01f).Node, "Value", "Size Y")
				.From(Floor(b, Math(b, "Divide", "Width", 3.4f)), "Integer", "Vertices X").From(Floor(b, Math(b, "Maximum", Math(b, "Divide", Math(b, "Subtract", "Depth", 3.5f), 3.2f), 1f)), "Integer", "Vertices Y")
				.Label("Tables every 3.4 m");
			var tableSpots = Place(b, b.Node("Mesh/Mesh to Points").From(tableGrid, "Mesh", "Mesh"), Vec(b, 0f, 0f, Math(b, "Multiply", "Depth", 0.2f)));
			var tables = Realize(b, Instance(b, tableSpots, "Geometry", table1, Vec(b, null, Rand(b, 0, 90, 3), null))).Label("Tables");
			var planters = Part(b, "Planters", p =>
			{
				var planter = Join(p, BoxAt(p, new Vector3(1.4f, 0.5f, 0.5f), new Vector3(0, 0.25f, 0), White),
					Slot(p, Paint(p, Move(p, Ico(p, 0.45f, 0), new Vector3(0, 0.62f, 0), new Vector3(1.4f, 0.7f, 0.6f)), Garden), Dappled).Label("Planting"));
				var count = Floor(p, Math(p, "Divide", "Width", 3f));
				var line = p.Node("Curve/Curve Line").From(Vec(p, Math(p, "Add", Math(p, "Multiply", "Width", -0.5f), 1f), 0f, Math(p, "Add", Math(p, "Multiply", "Depth", 0.5f), -0.4f)).Node, "Vector", "Start")
					.From(Vec(p, Math(p, "Add", Math(p, "Multiply", "Width", 0.5f), -1f), 0f, Math(p, "Add", Math(p, "Multiply", "Depth", 0.5f), -0.4f)).Node, "Vector", "End");
				var spots = p.Node("Curve/Curve to Points").Setting("Mode", "Count").From(line, "Curve", "Curve").From(count, "Integer", "Count");
				return Realize(p, Instance(p, spots, "Points", planter, Vec(p, null, null, null)));
			});
			b.Output(Join(b, pergolaAt, Slot(b, tables, Plain), planters));
		}

		/// Vines hanging from the Curve (a facade's top edge, a roof's or a balcony's outline), Height above it and
		/// Offset to its right (outwards for a clockwise outline seen from above): green strands every Spacing or so,
		/// some gaps, up to Length long, in two greens
		private static void FacadeVines(GraphBuilder b)
		{
			Seed(b);
			var input = CurveIn(b, DefaultArc(b, 16, 6, 8));
			Param(b, "Height", ValueKind.Float, 0f, "Raised this far above the curve (m)", -20, 20, true);
			Param(b, "Offset", ValueKind.Float, 0.2f, "Out from the wall, to the curve's right (m)", -2, 2, true);
			Param(b, "Length", ValueKind.Float, 5f, "The longest strand (m)", 0.5f, 20, true);
			Param(b, "Spacing", ValueKind.Float, 0.45f, "Between strands along the curve (m)", 0.2f, 5, true);
			var offset = b.Node("Curve/Offset Curve").From(input, "Output", "Curve").FromInput("Offset", "Offset");
			var raised = b.Node("Geometry/Set Position").From(offset, "Curve", "Geometry").From(Vec(b, 0f, "Height", 0f).Node, "Vector", "Offset");
			var spots = b.Node("Curve/Curve to Points").Setting("Mode", "Length").From(raised, "Geometry", "Curve").FromInput("Spacing", "Length");
			var gaps = b.Node("Geometry/Delete Geometry").Setting("Domain", "Point").From(spots, "Points", "Geometry").From(RandBool(b, 0.3f, 1).Node, "Value", "Selection").Label("Some gaps");
			var strand = Part(b, "Strand", p =>
			{
				// Thin across the wall (x, with the points' rotation), wide along it; its top at the origin, a leafy knot
				// halfway down
				var blade = Move(p, Frustum(p, 4, 0, 1, 1, false), new Vector3(0, -0.5f, 0), new Vector3(0.15f, 1, 0.55f));
				var knot = Move(p, Ico(p, 1, 0), new Vector3(0, -0.2f, 0), new Vector3(0.2f, 0.12f, 0.5f));
				return Join(p, blade, knot);
			});
			var long1 = Math(b, "Multiply", Rand(b, 0.3f, 1, 2), "Length");
			var hung = Instance(b, gaps, "Geometry", strand, null, Vec(b, 1f, long1, 1f)).Label("Strands");
			var shade = b.Node("Utility/Mix").Setting("Type", "Color").Set("A", Vine).Set("B", VineLight).From(Rand(b, 0, 1, 3).Node, "Value", "Factor");
			var shaded = b.Node("Mesh/Set Color").Setting("Domain", "Instance").From(hung, "Instances", "Geometry").From(shade, "Result", "Color").Label("Two greens");
			b.Output(Slot(b, Realize(b, shaded), Dappled));
		}

		/// A blossom tree 4.7-6.3 m tall (by seed): the Fruit Tree species with its leaves the blossom's Colour and its
		/// fruit a paler blossom
		private static void BlossomTree(GraphBuilder b, Color blossom, Color flowers)
		{
			Seed(b);
			Colour(b, blossom, "The blossom");
			Param(b, "Height", ValueKind.Float, 5.5f, "About this tall (m); the seed varies it by up to 15%", 2, 12, true);
			var tree = Group(b, TreeGraphs.Load("Fruit Tree"), "Fruit Tree").FromInput("Seed", "Seed").FromInput("Colour", "Colour").Set("Fruit Colour", flowers);
			var height = Math(b, "Multiply", "Height", Const(b, 0.85f, 1.15f, 1));
			b.Output(Slot(b, Place(b, tree, null, null, Vec(b, height, height, height)).Label("To height"), Dappled));
		}

		// ---- the city's heart

		/// The fountain plaza at the city's heart, Radius across: rings of paving, the civic Fountain in the middle,
		/// six benches facing it, planters between them, four blossom trees and four lamps (real lights) round the
		/// edge
		private static void FountainPlaza(GraphBuilder b, GeometryGraph pinkTree, GeometryGraph whiteTree)
		{
			Seed(b);
			Param(b, "Radius", ValueKind.Float, 16f, "The plaza's radius (m)", 12, 40, true);
			// Paving: discs stepping up a few millimetres inwards, so each ring shows without fighting the next
			var paving = Part(b, "Paving", p =>
			{
				GraphBuilder.NodeRef Disc(object radius, float top, Color colour)
				{
					var cyl = p.Node("Mesh/Cylinder").Set("Vertices", 28).Set("Depth", 0.2f);
					Put(cyl, "Radius", radius);
					return Paint(p, Move(p, cyl, new Vector3(0, top - 0.1f, 0)), colour);
				}

				return Join(p,
					Disc("Radius", 0.06f, Paving),
					Disc(Math(p, "Subtract", "Radius", 2.5f), 0.064f, PavingDark),
					Disc(Math(p, "Subtract", "Radius", 3.1f), 0.068f, Paving),
					Disc(7.6f, 0.072f, PavingDark),
					Disc(7.0f, 0.076f, Paving));
			});
			var plot = b.Node("Mesh/Grid").Set("Size X", 9.5f).Set("Size Y", 9.5f).Set("Vertices X", 2).Set("Vertices Y", 2).Label("The fountain's plot");
			var fountain = b.Node("Group/For Each Region").Set("Graph", CivicGraphs.Load("Fountain")).From(plot, "Mesh", "Regions").Label("Fountain");
			var bench = Group(b, PropGraphs.Load("Bench"), "Bench").FromInput("Seed", "Seed");
			var planter = Group(b, PropGraphs.Load("Planter"), "Planter").FromInput("Seed", "Seed");
			var lamp = Group(b, PropGraphs.Load("Lamp"), "Lamp");
			var pink = Group(b, pinkTree, "Blossom Tree").FromInput("Seed", "Seed");
			var white = Group(b, whiteTree, "White Blossom Tree").FromInput("Seed", "Seed");
			var round = new List<GraphBuilder.NodeRef>();
			for (var k = 0; k < 6; k++)
			{
				// Benches front +z: turned to face the middle
				var a = k * Mathf.PI / 3;
				var at = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
				round.Add(Move(b, bench, at * 9 + Vector3.up * 0.08f, null, new Vector3(0, Mathf.Atan2(-at.x, -at.z) * Mathf.Rad2Deg, 0)));
				if (k % 3 != 0) round.Add(Move(b, planter, Quaternion.Euler(0, -30, 0) * at * 10.5f + Vector3.up * 0.08f));
			}

			for (var k = 0; k < 4; k++)
			{
				// Lamps and trees alternate round the edge, a little in from it
				var lampAngle = (k * 90 + 45) * Mathf.Deg2Rad;
				var treeAngle = k * 90 * Mathf.Deg2Rad;
				var edge = Math(b, "Subtract", "Radius", 1.6f);
				round.Add(Place(b, lamp, Vec(b, Math(b, "Multiply", edge, Mathf.Cos(lampAngle)), 0.08f, Math(b, "Multiply", edge, Mathf.Sin(lampAngle)))).Label("Lamp"));
				var ring = Math(b, "Subtract", "Radius", 4.5f);
				round.Add(Place(b, k % 2 == 0 ? pink : white, Vec(b, Math(b, "Multiply", ring, Mathf.Cos(treeAngle)), 0.08f, Math(b, "Multiply", ring, Mathf.Sin(treeAngle)))).Label("Tree"));
			}

			b.Output(Join(b, Slot(b, paving, Plain), fountain, Join(b, round.ToArray()).Label("Round the plaza")));
		}

		// ---- planting on and round buildings

		/// A back garden gone wild, a For Each Region body (Region, Seed): shrubs, long grass, wildflowers and a fruit
		/// tree or two over the region
		private static void GardenGoneWild(GraphBuilder b)
		{
			Param(b, "Region", ValueKind.Geometry, null, "The garden: a face in plan (For Each Region hands it over)");
			Seed(b);
			GraphBuilder.NodeRef Scatter(float distance, float density, int salt) =>
				b.Node("Point/Distribute Points on Faces").Setting("Mode", "Poisson Disk").FromInput("Region", "Mesh").Set("Distance Min", distance).Set("Density Max", density)
					.From(SeedPlus(b, salt), "Value", "Seed");
			var bush = b.Node("Group/Node Group").Set("Graph", CivicPart("Bush")).Set("Colour", Hedge).Label("Bush");
			var bushSize = Rand(b, 0.8f, 1.7f, 2);
			var shrubs = Instance(b, Scatter(2.2f, 0.6f, 1), "Points", bush, Vec(b, null, Rand(b, 0, 360, 3), null), Vec(b, bushSize, Math(b, "Multiply", bushSize, 0.85f), bushSize));
			var shrubShade = b.Node("Utility/Mix").Setting("Type", "Color").Set("A", Hedge).Set("B", Garden).From(Rand(b, 0, 1, 4).Node, "Value", "Factor");
			var shrubsShaded = b.Node("Mesh/Set Color").Setting("Domain", "Instance").From(shrubs, "Instances", "Geometry").From(shrubShade, "Result", "Color").Label("Shrubs");
			var grassHeight = Rand(b, 0.5f, 0.9f, 5);
			var grass = Instance(b, Scatter(2f, 1.2f, 6), "Points", Group(b, PropGraphs.Load("Tussock"), "Tussock").FromInput("Seed", "Seed"),
				Vec(b, null, Rand(b, 0, 360, 7), null), Vec(b, grassHeight, grassHeight, grassHeight)).Label("Long grass");
			var flower = Part(b, "Wildflower", p => Join(p,
				Paint(p, Move(p, Cyl(p, 3, 0.012f, 0.4f, false), new Vector3(0, 0.2f, 0)), Garden),
				Paint(p, Move(p, Ico(p, 0.09f, 0), new Vector3(0, 0.42f, 0)), Color.white).Label("Flower")));
			var flowers = Instance(b, Scatter(1.4f, 2, 8), "Points", flower, Vec(b, null, Rand(b, 0, 360, 9), null));
			var flowerColour = b.Node("Utility/Mix").Setting("Type", "Color").Set("A", Flowers[0]).Set("B", Flowers[2]).From(Rand(b, 0, 1, 10).Node, "Value", "Factor");
			var flowersShaded = b.Node("Mesh/Set Color").Setting("Domain", "Instance").From(flowers, "Instances", "Geometry").From(flowerColour, "Result", "Color").Label("Wildflowers");
			var treeSpots = b.Node("Point/Pick Heroes").Set("Count", 2).Set("Spacing", 7f).From(Scatter(3, 0.3f, 11), "Points", "Points").From(Rand(b, 0, 1, 12).Node, "Value", "Score");
			var treeHeight = Rand(b, 3.5f, 5f, 13);
			var trees = Instance(b, treeSpots, "Heroes", Group(b, TreeGraphs.Load("Fruit Tree"), "Fruit Tree").FromInput("Seed", "Seed"),
				Vec(b, null, Rand(b, 0, 360, 14), null), Vec(b, treeHeight, treeHeight, treeHeight)).Label("Fruit trees");
			b.Output(Slot(b, Realize(b, Join(b, shrubsShaded, grass, flowersShaded, trees)), Dappled));
		}

		/// Planting for a roof's or terrace's Plants points (Building/Roof Garden, Crown: points with a "size"): a
		/// shrub at size 1, a big flowering shrub at 2, a small tree at 3, turned and sized a little at random
		private static void RoofPlanting(GraphBuilder b)
		{
			Param(b, "Plants", ValueKind.Geometry, null, "Planting spots: points with a size, 1 small to 3 a tree");
			Seed(b);
			var bush = CivicPart("Bush");
			var small = b.Node("Group/Node Group").Set("Graph", bush).Set("Colour", Garden).Label("Shrub");
			var big = Part(b, "Flowering Shrub", p => Join(p,
				Move(p, p.Node("Group/Node Group").Set("Graph", bush).Set("Colour", Hedge), Vector3.zero, Vector3.one * 1.6f),
				Slot(p, Join(p,
					Paint(p, Move(p, Ico(p, 0.12f, 0), new Vector3(0.35f, 0.95f, 0.2f)), Pink),
					Paint(p, Move(p, Ico(p, 0.12f, 0), new Vector3(-0.3f, 0.85f, -0.25f)), Flowers[0]),
					Paint(p, Move(p, Ico(p, 0.12f, 0), new Vector3(0.05f, 1.05f, -0.1f)), BlossomWhite)), Dappled).Label("Flowers")));
			var tree = Move(b, Group(b, TreeGraphs.Load("Maple"), "Small Tree").FromInput("Seed", "Seed"), Vector3.zero, Vector3.one * 3.4f);
			GraphBuilder.NodeRef Choice(GraphBuilder.NodeRef shape) =>
				b.Node("Point/Instance on Points").From(b.Node("Mesh/Points").Set("Count", 1), "Points", "Points").From(shape, Out(shape), "Instance").From(b.Node("Input/Vector"), "Value", "Rotation");
			var choices = Join(b, Choice(small), Choice(big), Choice(tree)).Label("By size: shrub, flowering shrub, small tree");
			var size = b.Node("Input/Named Attribute").Set("Name", "size");
			var which = b.Node("Utility/Clamp").From(Math(b, "Subtract", new F(size, "Attribute"), 1f).Node, "Value", "Value").Set("Min", 0f).Set("Max", 2f);
			var scale = Rand(b, 0.85f, 1.15f, 1);
			var placed = b.Node("Point/Instance on Points").FromInput("Plants", "Points").From(choices, "Geometry", "Instance").Set("Pick Instance", true)
				.From(Floor(b, new F(which, "Result")), "Integer", "Instance Index").From(Vec(b, null, Rand(b, 0, 360, 2), null).Node, "Vector", "Rotation")
				.From(Vec(b, scale, scale, scale).Node, "Vector", "Scale").Label("Planting");
			b.Output(Slot(b, Realize(b, placed), Dappled));
		}

		// ---- inputs for tests and the contact sheet

		/// Inputs that show a graph in isolation: a garden region, roof planting spots; null when it needs none
		public static Dictionary<string, object> SampleInputs(string name, int seed)
		{
			var p = new Dictionary<string, object> { ["Seed"] = seed };
			if (name == "Garden Gone Wild") p["Region"] = CivicGraphs.Plot(Vector3.zero, 14, 10);
			if (name == "Roof Planting")
			{
				var cloud = new PointCloud();
				var sizes = new List<float>();
				for (var k = 0; k < 9; k++)
				{
					cloud.Add(new Vector3((k % 3 - 1) * 3.5f, 0, (k / 3 - 1) * 3.5f));
					sizes.Add(1 + k % 3);
				}

				cloud.Attrs.Set("size", sizes.ToArray());
				p["Plants"] = new Geometry { Points = cloud };
			}

			return p;
		}

		// ---- building blocks, shared with WaterGraphs

		/// A field: a node and which of its outputs carries it
		internal readonly struct F
		{
			public readonly GraphBuilder.NodeRef Node;
			public readonly string Port;

			public F(GraphBuilder.NodeRef node, string port)
			{
				Node = node;
				Port = port;
			}

			public GraphBuilder.NodeRef To(GraphBuilder.NodeRef target, string port) => target.From(Node, Port, port);
		}

		/// The graph inputs declared so far (name: kind, default, tooltip), so a part's own graph can declare the ones it
		/// reads
		private static readonly Dictionary<string, (ValueKind Kind, object Value, string Tip)> Declared = new();

		private static GeometryGraph Make(string folder, string name, Action<GraphBuilder> build) => Make(folder, name, build, _save);

		/// Makes (or remakes, keeping its asset id) a graph saved at folder/name.asset, or one in memory only
		internal static GeometryGraph Make(string folder, string name, Action<GraphBuilder> build, bool save)
		{
			Declared.Clear();
			if (save) return GeometryNodesExamples.CreateGraphAt($"{folder}/{name}.asset", build);
			var b = GraphBuilder.New(name);
			b.Graph.hideFlags = HideFlags.DontSave;
			build(b);
			return b.Graph;
		}

		internal static void EnsureFolder(string path)
		{
			if (AssetDatabase.IsValidFolder(path)) return;
			var parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
			EnsureFolder(parent);
			AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
		}

		internal static void Param(GraphBuilder b, string name, ValueKind kind, object value, string tip, float min = 0, float max = 1, bool range = false)
		{
			Declared[name] = (kind, value, tip);
			b.Parameter(name, kind, value, min, max, range, tip);
		}

		internal static void Seed(GraphBuilder b) => Param(b, "Seed", ValueKind.Int, 1, "Makes a different one", 0, 100, true);
		internal static void Colour(GraphBuilder b, Color colour, string what) => Param(b, "Colour", ValueKind.Color, colour, "The main colour: " + what.ToLowerInvariant());

		/// The Curve input, or a fallback curve when nothing is connected (so the graph shows on its own): the Switch's
		/// "Output"
		internal static GraphBuilder.NodeRef CurveIn(GraphBuilder b, GraphBuilder.NodeRef fallback)
		{
			Param(b, "Curve", ValueKind.Geometry, null, "The curve to follow (a default curve when none)");
			var size = b.Node("Input/Domain Size").FromInput("Curve", "Geometry");
			var has = b.Node("Utility/Compare").Setting("Operation", "Greater Than").From(size, "Spline Count", "A").Set("B", 0f);
			return b.Node("Utility/Switch").Setting("Type", "Geometry").From(has, "Result", "Switch").FromInput("Curve", "True").From(fallback, Out(fallback), "False")
				.Label("The curve, or a default one");
		}

		/// A gentle arc in plan from (-half, 0, 0) to (half, 0, 0), bowing rise towards +z, at height y
		internal static GraphBuilder.NodeRef DefaultArc(GraphBuilder b, float half, float rise, float y = 0) =>
			b.Node("Curve/Quadratic Bezier").Set("Resolution", 16).Set("Start", new Vector3(-half, y, 0)).Set("Middle", new Vector3(0, y, rise * 2)).Set("End", new Vector3(half, y, 0))
				.Label("Default curve");

		/// A named part: its nodes in a graph of their own (one group node in the editor, opened to see inside),
		/// declaring the graph inputs it reads, which the group node passes through
		internal static GraphBuilder.NodeRef Part(GraphBuilder b, string name, Func<GraphBuilder, GraphBuilder.NodeRef> build)
		{
			var inner = GraphBuilder.New(name);
			inner.Graph.hideFlags = HideFlags.DontSave;
			var made = build(inner);
			inner.Output(made, Out(made));
			var inputId = inner.Input.Data.id;
			var used = new List<string>();
			foreach (var l in inner.Graph.links)
				if (l.fromNode == inputId && !used.Contains(l.fromPort)) used.Add(l.fromPort);
			foreach (var n in used)
			{
				var d = Declared[n];
				inner.Parameter(n, d.Kind, d.Value, tooltip: d.Tip);
			}

			var group = b.Node("Group/Node Group").Set("Graph", inner.Graph).Label(name);
			foreach (var n in used) group.FromInput(n, n);
			return group;
		}

		/// A saved graph as a Node Group (a prop, a tree, a civic building), failing clearly if it hasn't been made
		internal static GraphBuilder.NodeRef Group(GraphBuilder b, GeometryGraph graph, string label)
		{
			if (graph == null) throw new InvalidOperationException($"No saved graph for {label}: run its Create menu first");
			return b.Node("Group/Node Group").Set("Graph", graph).Label(label);
		}

		/// One of the civic graphs' shared parts (Vault, Bush, Facet Dome, Park Tree)
		internal static GeometryGraph CivicPart(string name) =>
			AssetDatabase.LoadAssetAtPath<GeometryGraph>($"{CivicGraphs.PartsFolder}/{name}.asset") ?? throw new InvalidOperationException($"No civic part {name}: run Create Civic Graphs");

		/// The node's geometry output's name ("Mesh", "Geometry", "Instances", "Output"...)
		internal static string Out(GraphBuilder.NodeRef n) => NodeRegistry.Create(n.Data.type, n.Data).Outputs.Find(p => p.Kind == ValueKind.Geometry).Name;

		internal static GraphBuilder.NodeRef Box(GraphBuilder b, Vector3 size) => b.Node("Mesh/Cube").Set("Size", size);

		/// A box of a size centred at a place, painted
		internal static GraphBuilder.NodeRef BoxAt(GraphBuilder b, Vector3 size, Vector3 at, Color colour) => Paint(b, Move(b, Box(b, size), at), colour);

		/// A box and its mirror image across x = 0
		internal static GraphBuilder.NodeRef Pair(GraphBuilder b, Vector3 size, Vector3 at, Color colour) =>
			Join(b, BoxAt(b, size, at, colour), BoxAt(b, size, new Vector3(-at.x, at.y, at.z), colour));

		internal static GraphBuilder.NodeRef Cyl(GraphBuilder b, int sides, float radius, float depth, bool caps = true) =>
			b.Node("Mesh/Cylinder").Set("Vertices", sides).Set("Radius", radius).Set("Depth", depth).Set("Fill Caps", caps);

		/// A cone cut off at the top (top 0: a point), centred on the origin
		internal static GraphBuilder.NodeRef Frustum(GraphBuilder b, int sides, float bottom, float top, float depth, bool caps = true) =>
			b.Node("Mesh/Cone").Set("Vertices", sides).Set("Radius Bottom", bottom).Set("Radius Top", top).Set("Depth", depth).Set("Fill Caps", caps);

		internal static GraphBuilder.NodeRef Ico(GraphBuilder b, float radius, int subdivisions) => b.Node("Mesh/Ico Sphere").Set("Radius", radius).Set("Subdivisions", subdivisions);

		/// A closed section in the plane across a curve (x across, y up), lifted by dy: Curve to Mesh's profile
		internal static GraphBuilder.NodeRef Profile(GraphBuilder b, Vector2[] points, float dy) =>
			b.Node("Curve/Curve From Points").Setting("Cyclic", true).Set("Points", string.Join("; ", points.Select(p => Fmt(p.x, p.y + dy, 0))));

		/// A rectangle section from x0 to x1, y0 to y1
		internal static GraphBuilder.NodeRef Rect(GraphBuilder b, float x0, float x1, float y0, float y1) =>
			Profile(b, new Vector2[] { new(x0, y0), new(x1, y0), new(x1, y1), new(x0, y1) }, 0);

		/// A profile swept along a curve, its ends capped
		internal static GraphBuilder.NodeRef Sweep(GraphBuilder b, GraphBuilder.NodeRef curve, GraphBuilder.NodeRef profile) =>
			b.Node("Curve/Curve to Mesh").Set("Fill Caps", true).From(curve, Out(curve), "Curve").From(profile, Out(profile), "Profile Curve");

		/// Moved, scaled, turned (Euler degrees), by constants
		internal static GraphBuilder.NodeRef Move(GraphBuilder b, GraphBuilder.NodeRef geometry, Vector3 at, Vector3? scale = null, Vector3? rotation = null) =>
			b.Node("Geometry/Transform").Set("Translation", at).Set("Scale", scale ?? Vector3.one).Set("Rotation", rotation ?? Vector3.zero).From(geometry, Out(geometry), "Geometry");

		/// Moved, turned and scaled: each a Vector3, a field (a vector), or null to leave it
		internal static GraphBuilder.NodeRef Place(GraphBuilder b, GraphBuilder.NodeRef geometry, object at, object rotation = null, object scale = null)
		{
			var t = b.Node("Geometry/Transform").From(geometry, Out(geometry), "Geometry");
			void Put(object value, string port)
			{
				if (value is F f) f.To(t, port);
				else if (value is Vector3 v) t.Set(port, v);
				else if (value is string input) t.FromInput(input, port);
			}

			Put(at, "Translation");
			Put(rotation, "Rotation");
			Put(scale, "Scale");
			return t;
		}

		/// Painted a colour, or a colour input's name
		internal static GraphBuilder.NodeRef Paint(GraphBuilder b, GraphBuilder.NodeRef geometry, object colour)
		{
			var paint = b.Node("Mesh/Set Color").From(geometry, Out(geometry), "Geometry");
			if (colour is Color c) paint.Set("Color", c);
			else paint.FromInput((string)colour, "Color");
			return paint;
		}

		internal static GraphBuilder.NodeRef Slot(GraphBuilder b, GraphBuilder.NodeRef geometry, int slot) =>
			b.Node("Mesh/Set Material").Set("Material Index", slot).From(geometry, Out(geometry), "Geometry");

		/// Joins any number of parts, in eights (Join Geometry has eight inputs)
		internal static GraphBuilder.NodeRef Join(GraphBuilder b, params GraphBuilder.NodeRef[] parts)
		{
			if (parts.Length > 8)
			{
				var groups = new List<GraphBuilder.NodeRef>();
				for (var i = 0; i < parts.Length; i += 8) groups.Add(Join(b, parts.Skip(i).Take(8).ToArray()));
				return Join(b, groups.ToArray());
			}

			var join = b.Node("Geometry/Join Geometry");
			for (var i = 0; i < parts.Length; i++) join.From(parts[i], Out(parts[i]), "Geometry " + (i + 1));
			return join;
		}

		/// Copies of a part evenly spaced from start to end, made real
		internal static GraphBuilder.NodeRef Row(GraphBuilder b, GraphBuilder.NodeRef part, int count, Vector3 start, Vector3 end, string label)
		{
			var line = b.Node("Curve/Curve Line").Set("Start", start).Set("End", end);
			var spots = b.Node("Curve/Curve to Points").Setting("Mode", "Count").Set("Count", count).From(line, "Curve", "Curve");
			return Realize(b, Instance(b, spots, "Points", part, Vec(b, null, null, null)).Label(label));
		}

		/// A part instanced on the points, turned by rotation (Euler degrees; null keeps the points' own rotation) and
		/// scaled when given
		internal static GraphBuilder.NodeRef Instance(GraphBuilder b, GraphBuilder.NodeRef points, string port, GraphBuilder.NodeRef part, F? rotation, F? scale = null)
		{
			var copies = b.Node("Point/Instance on Points").From(points, port, "Points").From(part, Out(part), "Instance");
			rotation?.To(copies, "Rotation");
			scale?.To(copies, "Scale");
			return copies;
		}

		internal static GraphBuilder.NodeRef Realize(GraphBuilder b, GraphBuilder.NodeRef instances) => b.Node("Point/Realize Instances").From(instances, Out(instances), "Geometry");

		/// The graph's Seed plus salt: one random stream per use
		internal static GraphBuilder.NodeRef SeedPlus(GraphBuilder b, int salt) => b.Node("Utility/Math").Setting("Operation", "Add").FromInput("Seed", "A").Set("B", (float)salt * 7919);

		/// A random number per element (per point, per instance)
		internal static F Rand(GraphBuilder b, float min, float max, int salt) =>
			new(b.Node("Input/Random Value").Set("Min", min).Set("Max", max).From(SeedPlus(b, salt), "Value", "Seed"), "Value");

		internal static F RandInt(GraphBuilder b, int min, int max, int salt) =>
			new(b.Node("Input/Random Value").Setting("Type", "Int").Set("Min", (float)min).Set("Max", (float)max).From(SeedPlus(b, salt), "Value", "Seed"), "Value");

		internal static F RandBool(GraphBuilder b, float probability, int salt) =>
			new(b.Node("Input/Random Value").Setting("Type", "Bool").Set("Probability", probability).From(SeedPlus(b, salt), "Value", "Seed"), "Value");

		internal static F RandVec(GraphBuilder b, Vector3 min, Vector3 max, int salt) =>
			new(b.Node("Input/Random Value").Setting("Type", "Vector").Set("Min Vector", min).Set("Max Vector", max).From(SeedPlus(b, salt), "Value", "Seed"), "Value");

		/// One random number for the whole graph (the same for every element): Random Value with its ID wired to a
		/// constant
		internal static F Const(GraphBuilder b, float min, float max, int salt) =>
			new(b.Node("Input/Random Value").Set("Min", min).Set("Max", max).From(b.Node("Input/Integer").Set("Value", salt), "Value", "ID").FromInput("Seed", "Seed"), "Value");

		internal static F Index(GraphBuilder b) => new(b.Node("Input/Index"), "Index");

		internal static F Mul(GraphBuilder b, F a, float k) => Math(b, "Multiply", a, k);

		internal static F AddF(GraphBuilder b, F a, F c) => Math(b, "Add", a, c);

		/// A Math node: each operand a constant (float), a graph input's name (string) or a field; d is the third
		/// (Multiply Add's addend)
		internal static F Math(GraphBuilder b, string op, object a, object c = null, object d = null)
		{
			var n = b.Node("Utility/Math").Setting("Operation", op);
			Put(n, "A", a);
			if (c != null) Put(n, "B", c);
			if (d != null) Put(n, "C", d);
			return new F(n, "Value");
		}

		/// A float rounded down to an integer (the node's "Integer")
		internal static GraphBuilder.NodeRef Floor(GraphBuilder b, F value) => value.To(b.Node("Utility/Float to Integer").Setting("Mode", "Floor"), "Float");

		/// A vector from constants (float), graph inputs (string) or fields; null leaves a component 0
		internal static F Vec(GraphBuilder b, object x, object y, object z)
		{
			var v = b.Node("Utility/Combine XYZ");
			if (x != null) Put(v, "X", x);
			if (y != null) Put(v, "Y", y);
			if (z != null) Put(v, "Z", z);
			return new F(v, "Vector");
		}

		private static void Put(GraphBuilder.NodeRef n, string port, object value)
		{
			switch (value)
			{
				case float f:
					n.Set(port, f);
					break;
				case int i:
					n.Set(port, (float)i);
					break;
				case string input:
					n.FromInput(input, port);
					break;
				case F field:
					field.To(n, port);
					break;
				default:
					throw new ArgumentException($"Can't wire {value} into {port}");
			}
		}

		internal static string Fmt(params float[] values) => string.Join(",", values.Select(v => v.ToString("0.####", CultureInfo.InvariantCulture)));

		// ---- the contact sheet

		/// Renders each graph (seeds 1 and 2) into a contact sheet, four tiles across, in a temporary additive scene 20
		/// km out with its own sun, camera and a ground collider (for the Fountain's foundation), the open scenes' lights
		/// off meanwhile, closed unsaved; the landscape's materials on slots 1 and 2. Run it from an editor job.
		public static string RenderSheet(string path) => RenderKit(path, CreateAll(save: false), SampleInputs);

		/// The sheet's far point: out of everything else's way (other sheets stand at 20-28 km on the axes)
		private static readonly Vector3 Far = new(20000, 0, -20000);

		internal static string RenderKit(string path, Dictionary<string, GeometryGraph> graphs, Func<string, int, Dictionary<string, object>> inputs, int tileWidth = 640,
			int tileHeight = 440)
		{
			var names = graphs.Keys.ToList();
			var materials = new List<Material>
			{
				null,
				AssetDatabase.LoadAssetAtPath<Material>("Assets/GeometryNodes/Landscape/Terrain/Landscape Plants.mat"),
				AssetDatabase.LoadAssetAtPath<Material>("Assets/GeometryNodes/Landscape/Terrain/Landscape Earth.mat"),
			};
			var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
			var meshes = new List<Mesh>();
			var others = Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.enabled && l.gameObject.scene != scene).ToList();
			try
			{
				foreach (var l in others) l.enabled = false;
				GameObject Make(string name)
				{
					var go = new GameObject(name);
					SceneManager.MoveGameObjectToScene(go, scene);
					return go;
				}

				var sun = Make("Sun").AddComponent<Light>();
				sun.type = LightType.Directional;
				sun.intensity = 1.0f;
				sun.shadows = LightShadows.Soft;
				sun.transform.rotation = Quaternion.Euler(40, 30, 0);

				var ground = new Mesh { name = "Sheet ground" };
				meshes.Add(ground);
				var grass = new Color(0.46f, 0.60f, 0.30f);
				const float g = 300;
				ground.vertices = new[] { new Vector3(-g, 0, -g), new Vector3(-g, 0, g), new Vector3(g, 0, g), new Vector3(g, 0, -g) };
				ground.normals = Enumerable.Repeat(Vector3.up, 4).ToArray();
				ground.colors = new[] { grass, grass, grass, grass };
				ground.triangles = new[] { 0, 1, 2, 0, 2, 3 };
				var plane = Make("Ground");
				plane.transform.position = Far;
				plane.AddComponent<MeshFilter>().sharedMesh = ground;
				plane.AddComponent<MeshRenderer>().sharedMaterial = GeometryOutput.DefaultMaterial;
				var box = plane.AddComponent<BoxCollider>();
				box.center = new Vector3(0, -0.5f, 0);
				box.size = new Vector3(2 * g, 1, 2 * g);
				Physics.SyncTransforms();

				var cam = Make("Camera").AddComponent<Camera>();
				cam.clearFlags = CameraClearFlags.SolidColor;
				cam.backgroundColor = new Color(0.62f, 0.76f, 0.88f);
				cam.fieldOfView = 40;
				cam.farClipPlane = 1500;
				cam.scene = scene;
				var rt = new RenderTexture(tileWidth, tileHeight, 24);
				cam.targetTexture = rt;
				const int across = 4;
				var tiles = names.Count * 2;
				var rows = (tiles + across - 1) / across;
				var sheet = new Texture2D(tileWidth * across, tileHeight * rows, TextureFormat.RGB24, false);
				var i = 0;
				foreach (var name in names)
				{
					for (var seed = 1; seed <= 2; seed++, i++)
					{
						var output = GeometryOutput.From(graphs[name].Evaluate(inputs(name, seed), Matrix4x4.Translate(Far)));
						foreach (var part in output.Meshes) meshes.Add(part.Mesh);
						var holder = Make(name + " " + seed);
						holder.transform.position = Far;
						output.Build(holder.transform, materials, colliders: false);
						var renderers = holder.GetComponentsInChildren<Renderer>();
						var bounds = renderers.Length > 0 ? renderers[0].bounds : new Bounds(Far, Vector3.one);
						foreach (var r in renderers) bounds.Encapsulate(r.bounds);
						var reach = bounds.extents.magnitude * 2.3f;
						cam.transform.position = bounds.center + new Vector3(0.55f, 0.45f, -1f).normalized * reach;
						cam.transform.LookAt(bounds.center);
						cam.Render();
						RenderTexture.active = rt;
						sheet.ReadPixels(new Rect(0, 0, tileWidth, tileHeight), (i % across) * tileWidth, (rows - 1 - i / across) * tileHeight);
						RenderTexture.active = null;
						Object.DestroyImmediate(holder);
					}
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
				foreach (var m in meshes) Object.DestroyImmediate(m);
				foreach (var l in others) if (l != null) l.enabled = true;
				EditorSceneManager.CloseScene(scene, true);
			}
		}
	}
}
