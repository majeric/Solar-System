using System.Collections.Generic;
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
	/// The town grammar's civic, park and landmark buildings as graphs (art direction: TownGrammar.Civic, .Machine,
	/// .Country): civic hall, school, lab, pavilion, fountain, shelter, sculpture, lookout, observatory, boathouse,
	/// playground and sports stand, each a body for For Each Region (Region, Seed, Paths); and goalposts, a plain prop
	/// for a pitch's ends. Each is built at the origin facing +Z at its own size (the seed varies it), centred on its
	/// plot and shrunk in plan as one if it must to fit a metre in from the edges, stood on Foundation's height and set
	/// on the plot facing its path. The shapes they
	/// share (a faceted dome, a vault, a bush, a tree) are small graphs of their own under Parts, free of where they
	/// stand, so they can be instanced.
	public static class CivicGraphs
	{
		public const string Folder = "Assets/GeometryNodes/Buildings/Civic";
		public const string PartsFolder = Folder + "/Parts";

		// Fair Weather's colours (TownGrammar); glass and water have alpha 0, so the shaders leave them clean and glossy
		public static readonly Color White = new(0.97f, 0.97f, 0.96f);
		public static readonly Color WarmWhite = new(0.95f, 0.92f, 0.86f);
		public static readonly Color Glass = new(0.20f, 0.42f, 0.68f, 0);
		public static readonly Color DarkGlass = new(0.13f, 0.27f, 0.45f, 0);
		public static readonly Color LightGlass = new(0.38f, 0.62f, 0.86f, 0);
		public static readonly Color Railing = new(0.45f, 0.86f, 0.95f, 0);
		public static readonly Color Accent = new(0.30f, 0.80f, 0.90f);
		public static readonly Color Garden = new(0.40f, 0.63f, 0.29f);
		public static readonly Color Hedge = new(0.27f, 0.48f, 0.20f);
		public static readonly Color Leaves = new(0.36f, 0.58f, 0.26f);
		public static readonly Color Wood = new(0.56f, 0.41f, 0.28f);
		public static readonly Color Stone = new(0.64f, 0.62f, 0.58f);
		public static readonly Color Water = new(0.25f, 0.50f, 0.66f, 0);
		public static readonly Color Dark = new(0.20f, 0.21f, 0.23f);

		/// The doors' glass: a shade of its own, so tests can find the doors
		public static readonly Color DoorGlass = new(0.12f, 0.26f, 0.44f, 0);

		/// The landscape renderer's material slots: plain (white, glass, stone), dappled plants
		public const int PlainMaterial = 0, PlantsMaterial = 1;

		/// How far a building may shrink in plan to fit its plot (beyond it, doors and posts look wrong); it never grows,
		/// so a bigger plot leaves it room and the seed's size shows
		public const float MinFit = 0.75f, MaxFit = 1;

		/// The clear ground kept between a building and its plot's edges (m)
		public const float Room = 1;

		/// The buildings, and the plot each is designed for (width along the front, depth): room for its largest seed,
		/// and it shrinks to fit plots down to about MinFit times that
		public static readonly Dictionary<string, Vector2> Plots = new()
		{
			["Civic Hall"] = new Vector2(43, 26),
			["School"] = new Vector2(45, 32),
			["Lab"] = new Vector2(21, 15),
			["Pavilion"] = new Vector2(13, 14.5f),
			["Fountain"] = new Vector2(9.5f, 9.5f),
			["Shelter"] = new Vector2(10, 8),
			["Sculpture"] = new Vector2(7, 7),
			["Lookout"] = new Vector2(11, 11),
			["Observatory"] = new Vector2(14, 16),
			["Boathouse"] = new Vector2(9.5f, 21),
			["Playground"] = new Vector2(11.5f, 6.5f),
			["Sports Stand"] = new Vector2(21, 9),
		};

		private static GeometryGraph _dome, _vault, _bush, _tree;

		/// False while CreateAll builds in memory only (a render sheet must not rewrite the saved assets)
		private static bool _save = true;

		[MenuItem("Tools/Geometry Nodes/Create Civic Graphs")]
		private static void Menu() => CreateAll();

		/// Makes (or remakes, keeping their asset ids) the parts and every building; returns them by name. Save false
		/// builds them in memory only.
		public static Dictionary<string, GeometryGraph> CreateAll(bool save = true)
		{
			_save = save;
			if (save)
			{
				EnsureFolder(PartsFolder);
			}
			_dome = Save(PartsFolder, "Facet Dome", FacetDome);
			_vault = Save(PartsFolder, "Vault", Vault);
			_bush = Save(PartsFolder, "Bush", Bush);
			_tree = Save(PartsFolder, "Park Tree", ParkTree);
			Dictionary<string, GeometryGraph> all = new Dictionary<string, GeometryGraph>
			{
				["Civic Hall"] = Save(Folder, "Civic Hall", CivicHall),
				["School"] = Save(Folder, "School", School),
				["Lab"] = Save(Folder, "Lab", Lab),
				["Pavilion"] = Save(Folder, "Pavilion", Pavilion),
				["Fountain"] = Save(Folder, "Fountain", Fountain),
				["Shelter"] = Save(Folder, "Shelter", Shelter),
				["Sculpture"] = Save(Folder, "Sculpture", Sculpture),
				["Lookout"] = Save(Folder, "Lookout", Lookout),
				["Observatory"] = Save(Folder, "Observatory", Observatory),
				["Boathouse"] = Save(Folder, "Boathouse", Boathouse),
				["Playground"] = Save(Folder, "Playground", Playground),
				["Sports Stand"] = Save(Folder, "Sports Stand", SportsStand),
				["Goal"] = Save(Folder, "Goal", Goal),
			};
			if (save)
			{
				AssetDatabase.SaveAssets();
			}
			return all;
		}

		/// A saved graph by name ("Civic Hall"), or null before Create Civic Graphs has run
		public static GeometryGraph Load(string name) => AssetDatabase.LoadAssetAtPath<GeometryGraph>(global::GeometryNodes.GraphFolders.Resolve($"{Folder}/{name}.asset"));

		// ---- the civic buildings

		/// TownGrammar.CivicHall: a glass crescent of two floors on a terrace plinth planted along its edge, three doors,
		/// a clerestory of dark glass, and a sweeping planted roof wider and deeper than the hall, overhanging the
		/// terrace on slender columns. The seed sets the crescent's curve and its white.
		private static void CivicHall(GraphBuilder b)
		{
			Body body = new Body(b);
			GraphBuilder.NodeRef sag = Rnd(b, 1, 4.5f, 6.5f).Label("Curve of the crescent");
			GraphBuilder.NodeRef tint = Tint(b, 2);
			GraphBuilder.NodeRef Band(float width, float depth, float z, string label) => T(b,
				b.Node("Building/Footprint").Setting("Shape", "Band").Set("Width", width).Set("Depth", depth).From(sag, "Value", "Sag").Set("Resolution", 40),
				new Vector3(0, 0, z)).Label(label);

			GraphBuilder.NodeRef hall = Band(26, 10, -3.5f, "Hall footprint");
			GraphBuilder.NodeRef terrace = Band(26.5f, 8, 4, "Terrace footprint");
			GraphBuilder.NodeRef roof = Band(29, 17, 0, "Roof footprint");
			GraphBuilder.NodeRef clerestory = Band(23.4f, 6, -3.5f, "Clerestory footprint");
			const float base0 = 0.9f, top = base0 + 2 * FloorsNode.FloorHeight + 0.5f, roofLow = top + 1.2f, roofHigh = top + 2;

			// The hall on a plinth of its own as well as the terrace: the crescent's ends reach past the terrace (Majeric's review: "Nothing under
			// the door"), and the hall would hang there over the ground
			body.Add(Prism(b, terrace, 0, base0, tint, WarmWhite), "Terrace plinth");
			body.Add(Prism(b, hall, 0, base0, tint, WarmWhite), "Hall plinth");
			body.Add(b.Node("Building/Floors").Set("Floors", 2).Set("Base Height", base0).Set("Spandrel", 0.6f).Set("Glass Color", Glass)
				.From(tint, "Output", "Slab Color").From(hall, "Geometry", "Footprint"), "Glass crescent, two floors");
			// Three doors on the crescent where the terrace lies in front of it, each where the hall's front faces as the columns' points do
			List<GraphBuilder.NodeRef> doors = new List<GraphBuilder.NodeRef>();
			foreach (float t in new[] { -0.46f, 0, 0.46f })
			{
				GraphBuilder.NodeRef facing = Vec(b, M(b, "Multiply", sag, 2 * t / 13), 0f, 1f);
				doors.Add(b.Node("Building/Doors").Set("Width", 2.6f).Set("Height", 3.2f).Set("Base Height", base0).Set("Glass Color", DoorGlass)
					.From(hall, GeoPort(hall), "Footprint").From(facing, "Vector", "Front"));
			}

			body.Add(Join(b, doors.ToArray()), "Three doors");
			// Steps down from the terrace's front at its middle, running on below the floor line so on falling ground they still meet it
			List<GraphBuilder.NodeRef> steps = new List<GraphBuilder.NodeRef>();
			const float stepsBottom = -0.6f, riser = 0.15f, tread = 0.3f;
			for (int k = 1; base0 - k * riser > stepsBottom + 0.01f; k++)
			{
				float stepTop = base0 - k * riser;
				// (each step a block from the terrace's face out to its own nose, nested in the one above, so no two share a face)
				GraphBuilder.NodeRef at = Vec(b, 0f, (stepTop + stepsBottom) / 2, M(b, "Add", M(b, "Multiply", sag, 0.5f), 8 - 0.05f + tread * k / 2));
				steps.Add(Paint(b, T(b, b.Node("Mesh/Cube").Set("Size", new Vector3(4 - 0.002f * k, stepTop - stepsBottom - 0.002f * k, tread * k + 0.05f)), at), Stone));
			}

			body.Add(Join(b, steps.ToArray()), "Front steps");
			body.Add(Prism(b, clerestory, top, roofLow, DarkGlass, DarkGlass), "Clerestory");
			body.Add(Prism(b, roof, roofLow, roofHigh, tint, Garden), "Sweeping roof");

			// Columns under the roof's front edge, on the band's curve: z = sag (0.5 - t^2) + 7.5
			List<GraphBuilder.NodeRef> columns = new List<GraphBuilder.NodeRef>();
			foreach (float t in new[] { -0.92f, -0.46f, 0, 0.46f, 0.92f })
			{
				GraphBuilder.NodeRef z = M(b, "Add", M(b, "Multiply", sag, 0.5f - t * t), 7.5f);
				columns.Add(Paint(b, T(b, Cyl(b, 8, 0.25f, roofLow - base0), Vec(b, 13 * t, (base0 + roofLow) / 2, z)), tint));
			}

			body.Add(Join(b, columns.ToArray()), "Columns");

			// Planters along the terrace's front edge, clear of the doors
			List<GraphBuilder.NodeRef> planters = new List<GraphBuilder.NodeRef>();
			foreach (float t in new[] { -0.8f, -0.4f, 0.4f, 0.8f })
			{
				GraphBuilder.NodeRef z = M(b, "Add", M(b, "Multiply", sag, 0.5f - t * t), 6.8f);
				planters.Add(BushAt(b, Vec(b, 13.25f * t, base0, z), 1.6f, Garden));
			}

			body.Add(Join(b, planters.ToArray()), "Terrace planting");

			// The forecourt, at the floor line's ground and marked so the placing fits it to the ground there (Majeric's decision of
			// 2026-11-19, "Models know their ground and their plot"): a bush each side of the steps stands as a whole piece (Rooted), and
			// the paving in front of the steps' foot lies on the ground a quad at a time (Draped), cut about a metre square to follow it.
			// Each is built from nodes of its own, so its mark reaches nothing of the body's
			GraphBuilder.NodeRef bushZ = M(b, "Add", M(b, "Multiply", sag, 0.5f - 0.077f), 9f);
			body.Add(Join(b, BushAt(b, Vec(b, -3.6f, 0f, bushZ), 1.6f, Garden), BushAt(b, Vec(b, 3.6f, 0f, bushZ), 1.6f, Garden)), "Rooted: Forecourt planting");
			GraphBuilder.NodeRef slab = b.Node("Mesh/Subdivide Mesh").Set("Level", 3).From(b.Node("Mesh/Cube").Set("Size", new Vector3(6, 0.06f, 5)), "Mesh", "Mesh");
			GraphBuilder.NodeRef pavingAt = Vec(b, 0f, 0.03f, M(b, "Add", M(b, "Multiply", sag, 0.5f), 9.8f + 2.5f));
			body.Add(Paint(b, T(b, slab, pavingAt), Stone), "Draped: Forecourt paving");

			// The roof planted round its rim: points on the roof's outline drawn 8-10% in (about 1.2 m)
			GraphBuilder.NodeRef rim = b.Node("Curve/Curve to Points").Setting("Mode", "Length").Set("Length", 4.5f).From(roof, "Geometry", "Curve");
			GraphBuilder.NodeRef rimIn = T(b, rim, new Vector3(0, roofHigh, 0), null, new Vector3(0.92f, 1, 0.9f));
			body.Add(Bushes(b, rimIn, "Geometry", new Vector3(1.3f, 1.1f, 1.3f), Garden), "Roof planting");
			// (the foundation under the roof's outline and the hall's too: the crescent's ends reach past the roof's. The two share their back
			// line, so the hall's is set 3 mm forward and their plinths don't meet along an edge)
			body.Finish(Join(b, roof, T(b, hall, new Vector3(0, 0, 0.003f))));
		}

		/// TownGrammar.School: a two-floor crescent with balconies and a roof garden, a glass drum and faceted glass dome
		/// over the hall behind it, trees in the courtyard in front; one door at the middle of the front
		private static void School(GraphBuilder b)
		{
			Body body = new Body(b);
			GraphBuilder.NodeRef sag = Rnd(b, 1, 4.5f, 7).Label("Curve of the crescent");
			GraphBuilder.NodeRef tint = Tint(b, 2);
			GraphBuilder.NodeRef wing = T(b, b.Node("Building/Footprint").Setting("Shape", "Band").Set("Width", 32f).Set("Depth", 9f).From(sag, "Value", "Sag").Set("Resolution", 32),
				new Vector3(0, 0, 1)).Label("Wing footprint");
			GraphBuilder.NodeRef floors = b.Node("Building/Floors").Set("Floors", 2).Set("Spandrel", 0.5f).Set("Balconies", true).Set("Glass Color", Glass).Set("Railing Color", Railing)
				.From(tint, "Output", "Slab Color").From(wing, "Geometry", "Footprint");
			body.Add(floors, "Wing, two floors");
			body.Add(b.Node("Building/Roof Garden").From(floors, "Roof", "Roof").FromInput("Seed", "Seed").From(tint, "Output", "Color"), "Roof garden");
			body.Add(b.Node("Building/Doors").Set("Width", 2.4f).Set("Height", 2.9f).Set("Glass Color", DoorGlass).From(wing, "Geometry", "Footprint"), "Door");

			// The hall: a glass drum a floor high and a faceted glass dome, with a white ring between
			const float hallZ = -8.5f;
			body.Add(Join(b,
				Frustum(b, 6, 6, 0, 4, 20, Glass, 0, hallZ),
				Ring(b, 5.9f, 6.5f, 4, 4.35f, 20, White, 0, hallZ),
				Dome(b, 6.3f, 3.5f, 4.35f, 16, LightGlass, 0, hallZ)), "Hall: drum and dome");

			// The courtyard's trees, either side of the door
			List<GraphBuilder.NodeRef> trees = new List<GraphBuilder.NodeRef>();
			foreach (float x in new[] { -11f, -5.5f, 5.5f, 11f })
			{
				trees.Add(TreeAt(b, new Vector3(x, 0, 12.3f), M(b, "Add", Rnd(b, 10 + (int)x, 0, 1.5f), 5.5f)));
			}
			body.Add(Join(b, trees.ToArray()), "Courtyard trees");
			GraphBuilder.NodeRef plinth = b.Node("Building/Footprint").Setting("Shape", "Rounded Rect").Set("Width", 35f).Set("Depth", 30f).Set("Corner Radius", 2f);
			body.Finish(T(b, plinth, new Vector3(0, 0, -0.5f)));
		}

		/// TownGrammar.Lab: a white capsule of two floors, a planted terrace on its roof and a small glass dome on one
		/// side of it; a door at the front. The seed sets the capsule's length and the dome's side.
		private static void Lab(GraphBuilder b)
		{
			Body body = new Body(b);
			GraphBuilder.NodeRef length = Rnd(b, 1, 14, 18).Label("Length");
			GraphBuilder.NodeRef side = Sign(b, 2);
			GraphBuilder.NodeRef capsule = b.Node("Building/Footprint").Setting("Shape", "Capsule").From(length, "Value", "Width").Set("Depth", 10f).Set("Resolution", 24).Label("Capsule footprint");
			GraphBuilder.NodeRef floors = b.Node("Building/Floors").Set("Floors", 2).Set("Spandrel", 0.4f).Set("Glass Inset", 0.5f).Set("Glass Color", Glass).From(capsule, "Curve", "Footprint");
			body.Add(floors, "Two floors");
			GraphBuilder.NodeRef terrace = b.Node("Building/Roof Garden").Setting("Style", "Terrace").Set("Spacing", 5f).From(floors, "Roof", "Roof").FromInput("Seed", "Seed");
			body.Add(terrace, "Roof terrace");
			body.Add(RealizedBushes(b, terrace, "Plants", Garden), "Terrace planting");
			const float top = 2 * FloorsNode.FloorHeight + 0.5f + 0.3f;
			GraphBuilder.NodeRef domeAt = Vec(b, M(b, "Multiply", M(b, "Multiply", length, 0.2f), V.Of(side, "Output")), top, 0f);
			body.Add(T(b, Join(b, Ring(b, 2.3f, 2.7f, 0, 0.3f, 12, White), Dome(b, 2.5f, 1.75f, 0.3f, 12, LightGlass)), domeAt), "Glass dome");
			body.Add(b.Node("Building/Doors").Set("Width", 2f).Set("Height", 2.9f).Set("Glass Color", DoorGlass).From(capsule, "Curve", "Footprint"), "Door");
			body.Finish(capsule);
		}

		/// TownGrammar.Pavilion: a stone base, eight white columns, a white ring and a faceted white dome, a step at
		/// the front; in the house style (the solarpunk revision, docs/solarpunk-building-review.md) a planted ring round the dome's
		/// rim and four white urns of shrubs on the base between the columns. The seed sizes it (radius 4.5-5.5 m) and picks its white.
		private static void Pavilion(GraphBuilder b)
		{
			Body body = new Body(b);
			const float r = 5;
			List<GraphBuilder.NodeRef> columns = new List<GraphBuilder.NodeRef>();
			List<GraphBuilder.NodeRef> urns = new List<GraphBuilder.NodeRef>();
			for (int k = 0; k < 8; k++)
			{
				float a = (k + 0.5f) * Mathf.PI / 4;
				columns.Add(Frustum(b, 0.25f, 0.22f, 0.4f, 3.6f, 6, White, Mathf.Cos(a) * (r - 0.8f), Mathf.Sin(a) * (r - 0.8f)));
			}

			// (the urns stand between the columns at the corners, clear of the step at the front; each shrub sits on its urn's top)
			for (int k = 0; k < 4; k++)
			{
				float a = (k * 2 + 1) * Mathf.PI / 4;
				float x = Mathf.Cos(a) * (r - 0.55f), z = Mathf.Sin(a) * (r - 0.55f);
				urns.Add(Frustum(b, 0.22f, 0.36f, 0.402f, 1f, 8, White, x, z));
				urns.Add(BushPart(b, new Vector3(x, 1.002f, z), 0.85f, Garden));
			}

			GraphBuilder.NodeRef tint = Tint(b, 2);
			GraphBuilder.NodeRef pavilion = Join(b,
				Frustum(b, r, r, 0, 0.4f, 16, Stone).Label("Stone base"),
				// (the step stands past the base and its foundation: it runs on below the floor line, so on falling ground it still meets it)
				Box(b, new Vector3(2.4f, 0.8f, 0.7f), new Vector3(0, -0.2f, r + 0.3f), Stone).Label("Step"),
				Join(b, columns.ToArray()).Label("Eight columns"),
				Frustum(b, r, r, 3.6f, 4.1f, 16, White).Label("Ring"),
				// (the planting stands a hair on the ring and clear of the dome's foot, so the three are solids apart)
				Paint(b, b.Node("Mesh/Set Material").Set("Material Index", PlantsMaterial).From(Ring(b, r * 0.95f + 0.04f, r - 0.02f, 4.102f, 4.5f, 16, Hedge), "Geometry", "Geometry"), Hedge)
					.Label("Planted rim"),
				Join(b, urns.ToArray()).Label("Urns of shrubs"),
				Dome(b, r * 0.95f, r * 0.55f, 4.1f, 16, tint).Label("Faceted dome"));
			GraphBuilder.NodeRef size = Rnd(b, 1, 0.9f, 1.1f).Label("Size");
			body.Add(T(b, pavilion, Vector3.zero, null, Vec(b, size, size, size)), "Pavilion");
			body.Finish(Circle(b, r));
		}

		/// TownGrammar.Fountain: a basin of water, a pedestal, an upper bowl with water and a finial; in the house style (the solarpunk
		/// revision, docs/solarpunk-building-review.md: a white curved basin with planting in it, the reference's tree island) the basin,
		/// bowl and finial are white and the pedestal rises from a planted island in the middle of the water. The seed sizes it (radius
		/// 2.6-3.4 m)
		private static void Fountain(GraphBuilder b)
		{
			Body body = new Body(b);
			const float r = 3, island = 1.05f;
			List<GraphBuilder.NodeRef> shrubs = new List<GraphBuilder.NodeRef>();
			for (int k = 0; k < 3; k++)
			{
				float a = k * Mathf.PI * 2 / 3 + 0.4f;
				shrubs.Add(BushPart(b, new Vector3(Mathf.Cos(a) * 0.62f, 0.6f, Mathf.Sin(a) * 0.62f), 0.6f, k == 1 ? Hedge : Garden));
			}

			// (the water is a ring round the island, so no solid passes through another; the pedestal stands a hair on the island's earth)
			GraphBuilder.NodeRef fountain = Join(b,
				Ring(b, r - 0.4f, r, 0, 0.6f, 20, White).Label("Basin wall"),
				Frustum(b, r - 0.35f, r - 0.35f, 0, 0.1f, 20, Stone).Label("Basin floor"),
				Ring(b, island + 0.02f, r - 0.4f, 0.4f, 0.45f, 20, Water).Label("Water"),
				Ring(b, island - 0.2f, island, 0.102f, 0.66f, 16, White).Label("Island's rim"),
				Paint(b, b.Node("Mesh/Set Material").Set("Material Index", PlantsMaterial).From(Frustum(b, island - 0.22f, island - 0.22f, 0.102f, 0.598f, 16, Garden), "Geometry", "Geometry"), Garden)
					.Label("Island's planting"),
				Join(b, shrubs.ToArray()).Label("Shrubs on the island"),
				Frustum(b, 0.5f, 0.4f, 0.6f, 1.8f, 8, White).Label("Pedestal"),
				Frustum(b, 0.4f, 1.6f, 1.8f, 2.1f, 10, White).Label("Upper bowl"),
				Frustum(b, 1.5f, 1.5f, 2.1f, 2.14f, 10, Water).Label("Bowl water"),
				Frustum(b, 0.25f, 0.1f, 2.1f, 2.9f, 6, White).Label("Finial"));
			GraphBuilder.NodeRef size = Rnd(b, 1, 0.87f, 1.13f).Label("Size");
			body.Add(T(b, fountain, Vector3.zero, null, Vec(b, size, 1f, size)), "Fountain");
			body.Finish(Circle(b, r));
		}

		/// TownGrammar.Shelter: a thin white vault canopy on four slender posts over a wooden table and two benches; in the house style
		/// (the solarpunk revision, docs/solarpunk-building-review.md) a strip of solar along the canopy's crown and a white planter of
		/// shrubs along each long side, the ends left open to walk in. The seed sets the canopy's rise.
		private static void Shelter(GraphBuilder b)
		{
			Body body = new Body(b);
			const float hx = 3, hz = 2, posts = 2.4f;
			List<GraphBuilder.NodeRef> parts = new List<GraphBuilder.NodeRef>();
			foreach (float x in new[] { -hx + 0.4f, hx - 0.4f })
			{
				foreach (float z in new[] { -hz + 0.4f, hz - 0.4f })
				{
					parts.Add(Frustum(b, 0.08f, 0.08f, 0, posts + 0.2f, 6, White, x, z));
				}
			}

			body.Add(Join(b, parts.ToArray()), "Posts");
			body.Add(Join(b,
				Box(b, new Vector3(3.6f, 0.06f, 0.9f), new Vector3(0, 0.75f, 0), Wood),
				Box(b, new Vector3(0.1f, 0.72f, 0.7f), new Vector3(-1.4f, 0.36f, 0), Wood),
				Box(b, new Vector3(0.1f, 0.72f, 0.7f), new Vector3(1.4f, 0.36f, 0), Wood),
				Box(b, new Vector3(3.6f, 0.06f, 0.32f), new Vector3(0, 0.45f, -0.85f), Wood),
				Box(b, new Vector3(3.6f, 0.06f, 0.32f), new Vector3(0, 0.45f, 0.85f), Wood),
				Box(b, new Vector3(0.1f, 0.42f, 0.25f), new Vector3(0, 0.21f, -0.85f), Wood),
				Box(b, new Vector3(0.1f, 0.42f, 0.25f), new Vector3(0, 0.21f, 0.85f), Wood)), "Table and benches");
			GraphBuilder.NodeRef rise = Rnd(b, 1, 0.7f, 1.1f).Label("Canopy rise");
			body.Add(VaultAt(b, 2 * hx + 1.2f, 2 * hz + 1.2f, rise, posts, White, Vector3.zero), "Canopy");
			// (the panel's underside a hair over the crown, which is a vertex of the vault's ten segments; the facets either side fall away
			// under its edges)
			GraphBuilder.NodeRef panelAt = Vec(b, 0f, M(b, "Add", rise, posts + 0.03f), 0f);
			body.Add(Paint(b, T(b, b.Node("Mesh/Cube").Set("Size", new Vector3(1.8f, 0.05f, 2 * hz + 0.8f)), panelAt), DarkGlass), "Solar along the crown");
			List<GraphBuilder.NodeRef> planting = new List<GraphBuilder.NodeRef>();
			foreach (float side in new[] { -1f, 1f })
			{
				float z = side * (hz - 0.25f);
				planting.Add(Box(b, new Vector3(2 * hx - 1.4f, 0.45f, 0.4f), new Vector3(0, 0.225f, z), White));
				for (int k = 0; k < 3; k++)
				{
					planting.Add(BushPart(b, new Vector3((k - 1) * 1.5f, 0.452f, z), 0.6f, k == 1 ? Hedge : Garden));
				}
			}

			body.Add(Join(b, planting.ToArray()), "Planters");
			body.Finish(Rect(b, 2 * hx, 2 * hz));
		}

		/// TownGrammar.Sculpture: a white arc sweeping up 5-8 m out of a stone disc, twisting out of its plane and
		/// widening at its crown; the seed sets its height and which way it faces
		private static void Sculpture(GraphBuilder b)
		{
			Body body = new Body(b);
			List<string> points = new List<string>();
			for (int k = 0; k <= 16; k++)
			{
				float t = Mathf.PI * k / 16;
				points.Add(Fmt(-1.6f * Mathf.Cos(t), Mathf.Sin(t), 0.6f * Mathf.Sin(2 * t), 0.35f + 0.25f * Mathf.Sin(t)));
			}

			GraphBuilder.NodeRef height = Rnd(b, 1, 5, 8).Label("Height");
			GraphBuilder.NodeRef arc = b.Node("Curve/Curve From Points").Set("Points", string.Join("; ", points)).Label("Arc, unit height");
			GraphBuilder.NodeRef tall = T(b, arc, Vec(b, 0f, 0.3f, 0f), Vec(b, 0f, Rnd(b, 2, 0, 360), 0f), Vec(b, 1f, height, 1f));
			GraphBuilder.NodeRef section = b.Node("Curve/Quadrilateral").Set("Width", 2f).Set("Height", 0.5f);
			GraphBuilder.NodeRef swept = b.Node("Curve/Curve to Mesh").Set("Fill Caps", true).From(tall, "Geometry", "Curve").From(section, "Curve", "Profile Curve");
			body.Add(Paint(b, swept, White), "Twisting arc");
			body.Add(Frustum(b, 2, 2, 0, 0.35f, 16, Stone), "Stone disc");
			body.Finish(Circle(b, 2));
		}

		/// TownGrammar.Lookout: four slender white legs leaning in from a stone pad to a core, a round platform 14-19 m
		/// up (the seed's) with a cyan glass railing and a cyan rim; a door in the core
		private static void Lookout(GraphBuilder b)
		{
			Body body = new Body(b);
			GraphBuilder.NodeRef h = Rnd(b, 1, 14, 19).Label("Platform height");
			GraphBuilder.NodeRef legs = b.Node("Geometry/Join Geometry").Label("Leg lines");
			for (int k = 0; k < 4; k++)
			{
				float a = k * Mathf.PI / 2 + Mathf.PI / 4;
				Vector3 foot = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 3.6f;
				legs.From(b.Node("Curve/Curve Line").Set("Start", foot).From(Vec(b, foot.x * 0.35f, h, foot.z * 0.35f), "Vector", "End"), "Curve", "Geometry " + (k + 1));
			}

			GraphBuilder.NodeRef legProfile = b.Node("Curve/Curve Circle").Setting("Plane", "XY").Set("Radius", 0.17f).Set("Resolution", 6);
			body.Add(Paint(b, b.Node("Curve/Curve to Mesh").Set("Fill Caps", true).From(legs, "Geometry", "Curve").From(legProfile, "Curve", "Profile Curve"), White), "Leaning legs");
			GraphBuilder.NodeRef core = b.Node("Mesh/Cylinder").Set("Vertices", 10).Set("Radius", 1f).From(h, "Value", "Depth");
			body.Add(Paint(b, T(b, core, Vec(b, 0f, M(b, "Multiply", h, 0.5f), 0f)), White), "Core");
			GraphBuilder.NodeRef platform = Join(b,
				Frustum(b, 3.2f, 3.2f, 0, 0.4f, 16, White),
				Ring(b, 3.14f, 3.19f, 0.4f, 1.4f, 16, Railing),
				Ring(b, 3.08f, 3.3f, 1.4f, 1.5f, 16, Accent));
			body.Add(T(b, platform, Vec(b, 0f, h, 0f)), "Platform, railing, rim");
			body.Add(Frustum(b, 4, 4, 0, 0.3f, 12, Stone), "Stone pad");
			// (a door no wider than the core can carry: its frame stands within the core's two metres, Majeric's review)
			body.Add(b.Node("Building/Doors").Set("Width", 0.8f).Set("Height", 2.3f).Set("Offset", 0.05f).Set("Base Height", 0.3f).Set("Glass Color", DoorGlass)
				.From(Circle(b, 1), "Geometry", "Footprint"), "Door");
			body.Finish(Circle(b, 4));
		}

		/// TownGrammar.Observatory: a white drum with a dark glass band, a faceted white dome with a dark slit (the
		/// seed turns it), a door at the front
		private static void Observatory(GraphBuilder b)
		{
			Body body = new Body(b);
			const float r = 5, drum = 4.5f;
			GraphBuilder.NodeRef slitTurn = M(b, "Add", Rnd(b, 2, -50, 50), -97f).Label("Slit's turn");
			GraphBuilder.NodeRef slit = b.Node("Group/Node Group").Set("Graph", _dome).Set("Around", 2).Set("Angle", 14f).Set("Colour", Dark).Label("Slit");
			GraphBuilder.NodeRef observatory = Join(b,
				Frustum(b, r, r, 0, drum, 20, White).Label("Drum"),
				Ring(b, r - 0.05f, r + 0.05f, 3.2f, 4.2f, 20, DarkGlass).Label("Dark band"),
				Dome(b, r, r * 0.95f, drum, 20, White).Label("Faceted dome"),
				T(b, slit, new Vector3(0, drum, 0), Vec(b, 0f, slitTurn, 0f), new Vector3(r * 1.015f, r * 0.95f * 1.015f, r * 1.015f)).Label("Slit, on the dome"),
				Telescope(b, drum, slitTurn),
				b.Node("Building/Doors").Set("Width", 1.8f).Set("Height", 2.7f).Set("Offset", 0.05f).Set("Glass Color", DoorGlass).From(Circle(b, r), "Geometry", "Footprint"));
			GraphBuilder.NodeRef size = Rnd(b, 1, 0.85f, 1.1f).Label("Size");
			body.Add(T(b, observatory, Vector3.zero, null, Vec(b, size, size, size)), "Observatory");
			body.Finish(Circle(b, r));
		}

		/// The observatory's telescope: a white tube on a pivot inside the dome, raised 40 degrees and turned with the slit (the slice
		/// Revolve sweeps from +x towards -z, its middle 7 degrees round), out through it by about two and a half metres (Majeric's review:
		/// "No telescope protruding from the gap in the dome")
		private static GraphBuilder.NodeRef Telescope(GraphBuilder b, float drum, GraphBuilder.NodeRef slitTurn)
		{
			const float length = 6.8f;
			GraphBuilder.NodeRef tube = Join(b,
				Paint(b, T(b, Cyl(b, 12, 0.35f, length), new Vector3(0, length / 2, 0)), White),
				// (the dark rim stands a centimetre past the tube's end, so their ends don't share a plane: Majeric's review, "z-fighting")
				Paint(b, T(b, Cyl(b, 12, 0.42f, 0.4f), new Vector3(0, length - 0.19f, 0)), Dark));
			GraphBuilder.NodeRef raised = T(b, tube, Vector3.zero, new Vector3(0, 0, -50));
			return T(b, raised, new Vector3(0, drum + 0.8f, 0), Vec(b, 0f, M(b, "Add", slitTurn, 7f), 0f)).Label("Telescope, out through the slit");
		}

		/// TownGrammar.Boathouse: walls under a vault, a boat door at the front, and a jetty on posts running out from it 6-10 m (the
		/// seed's); the landscape sets the front at the water's edge. In the house style (the solarpunk revision,
		/// docs/solarpunk-building-review.md) the walls are white with windows down both sides, the vault is planted turf with blue glass
		/// ends, and a white planter of shrubs stands either side of the door
		private static void Boathouse(GraphBuilder b)
		{
			Body body = new Body(b);
			const float hx = 3, hz = 4, walls = 2.8f, houseZ = -5;
			GraphBuilder.NodeRef house = Rect(b, 2 * hx, 2 * hz, houseZ);
			body.Add(Box(b, new Vector3(2 * hx, walls, 2 * hz), new Vector3(0, walls / 2, houseZ), White), "White walls");
			body.Add(b.Node("Mesh/Set Material").Set("Material Index", PlantsMaterial)
				.From(VaultAt(b, 2 * hx + 0.8f, 2 * hz + 0.8f, 2.4f, walls, Garden, new Vector3(0, 0, houseZ), LightGlass), "Geometry", "Geometry"), "Planted vault, glass ends");

			// Windows down both sides (frame and glass, each a thin solid standing a hair off the wall), and the planters by the door
			List<GraphBuilder.NodeRef> sides = new List<GraphBuilder.NodeRef>();
			foreach (float side in new[] { -1f, 1f })
			{
				foreach (float z in new[] { houseZ - 2.2f, houseZ + 1.2f })
				{
					sides.Add(Box(b, new Vector3(0.05f, 1.2f, 1.6f), new Vector3(side * (hx + 0.03f), 1.6f, z), Wood));
					sides.Add(Box(b, new Vector3(0.04f, 1.0f, 1.4f), new Vector3(side * (hx + 0.08f), 1.6f, z), Glass));
				}

				sides.Add(Box(b, new Vector3(1.1f, 0.5f, 0.5f), new Vector3(side * 2.15f, 0.25f, houseZ + hz + 0.3f), White));
				sides.Add(BushPart(b, new Vector3(side * 2.15f, 0.502f, houseZ + hz + 0.3f), 0.7f, side < 0 ? Garden : Hedge));
			}

			body.Add(Join(b, sides.ToArray()), "Windows and planters");
			body.Add(b.Node("Building/Doors").Set("Width", 2.6f).Set("Height", 2.6f).Set("Offset", 0.05f).Set("Glass Color", DoorGlass)
				.Set("Frame Color", White).From(house, "Geometry", "Footprint"), "Boat door");

			// The jetty: a deck just above the ground's height, out from the front on posts reaching 3 m down
			GraphBuilder.NodeRef length = Rnd(b, 1, 6, 10).Label("Jetty length");
			const float front = houseZ + hz, deck = 0.3f;
			GraphBuilder.NodeRef deckSize = Vec(b, 2.8f, 0.25f, length);
			GraphBuilder.NodeRef deckAt = Vec(b, 0f, deck - 0.125f, M(b, "Add", M(b, "Multiply", length, 0.5f), front));
			List<GraphBuilder.NodeRef> jetty = new List<GraphBuilder.NodeRef> { Paint(b, T(b, b.Node("Mesh/Cube").From(deckSize, "Vector", "Size"), deckAt), Wood) };
			foreach (float f in new[] { 0.3f, 0.62f, 0.95f })
			{
				GraphBuilder.NodeRef z = M(b, "Add", M(b, "Multiply", length, f), front);
				foreach (float x in new[] { -1.2f, 1.2f })
				{
					jetty.Add(Paint(b, T(b, b.Node("Mesh/Cube").Set("Size", new Vector3(0.22f, 3, 0.22f)), Vec(b, x, deck - 0.25f - 1.5f, z)), Wood));
				}
			}

			body.Add(Join(b, jetty.ToArray()), "Jetty on posts");
			body.Finish(house);
		}

		/// TownGrammar.Playground: two low arches (white, cyan) turned by the seed, and four stepped posts with wooden
		/// tops
		private static void Playground(GraphBuilder b)
		{
			Body body = new Body(b);
			body.Add(VaultAt(b, 4.4f, 0.3f, 2.2f, 0, White, new Vector3(-2.4f, 0, 0), null, Rnd(b, 1, -35, 35)), "White arch");
			body.Add(VaultAt(b, 3.2f, 0.3f, 1.6f, 0, Accent, new Vector3(2.4f, 0, 1.2f), null, Rnd(b, 2, -35, 35)), "Cyan arch");
			List<GraphBuilder.NodeRef> posts = new List<GraphBuilder.NodeRef>();
			for (int k = 0; k < 4; k++)
			{
				float h = 1.2f + k * 0.3f;
				float x = 0.6f + k * 0.8f;
				posts.Add(Frustum(b, 0.12f, 0.12f, 0, h, 6, k % 2 == 0 ? White : Accent, x, -1.8f));
				posts.Add(Frustum(b, 0.22f, 0.22f, h, h + 0.06f, 6, Wood, x, -1.8f));
			}

			body.Add(Join(b, posts.ToArray()), "Stepped posts");
			body.Finish(Rect(b, 10, 6));
		}

		/// TownGrammar.Stand: four white steps rising to the back, facing the pitch at the front, under a long low
		/// vault on four posts. The pitch's goals are the Goal graph.
		private static void SportsStand(GraphBuilder b)
		{
			Body body = new Body(b);
			GraphBuilder.NodeRef tint = Tint(b, 2);
			List<GraphBuilder.NodeRef> steps = new List<GraphBuilder.NodeRef>();
			for (int k = 0; k < 4; k++)
			{
				// Each step runs back under the taller ones behind it (its back face a hair apart from theirs), so the four are
				// solids that overlap rather than touch face to face
				float h = 0.45f * (k + 1);
				float front = 2.4f - 1.2f * k, back = -2.4f + 0.01f * (3 - k);
				steps.Add(Box(b, new Vector3(16, h, front - back), new Vector3(0, h / 2, (front + back) / 2), Color.white));
			}

			body.Add(b.Node("Mesh/Set Color").From(Join(b, steps.ToArray()), "Geometry", "Geometry").From(tint, "Output", "Color"), "Four steps");
			List<GraphBuilder.NodeRef> posts = new List<GraphBuilder.NodeRef>();
			foreach (float x in new[] { -8.2f, 8.2f })
			{
				foreach (float z in new[] { -2.6f, 2.6f })
				{
					posts.Add(Frustum(b, 0.12f, 0.12f, 0, 3.9f, 6, White, x, z));
				}
			}

			body.Add(Join(b, posts.ToArray()), "Posts");
			body.Add(VaultAt(b, 17, 6, Rnd(b, 1, 1.2f, 1.8f), 3.8f, White, Vector3.zero), "Canopy");
			body.Finish(Rect(b, 17, 6));
		}

		/// Goalposts for a pitch's end, standing at the origin, the mouth facing +Z: two posts and a crossbar
		private static void Goal(GraphBuilder b)
		{
			b.Parameter("Width", ValueKind.Float, 7.2f, 3, 8, hasRange: true).Parameter("Height", ValueKind.Float, 2.4f, 1.5f, 2.6f, hasRange: true);
			GraphBuilder.NodeRef half = M(b, "Multiply", "Width", 0.5f);
			GraphBuilder.NodeRef Post(float side) => Paint(b, T(b, b.Node("Mesh/Cylinder").Set("Vertices", 6).Set("Radius", 0.06f).FromInput("Height", "Depth"),
				Vec(b, M(b, "Multiply", half, side), M(b, "Multiply", "Height", 0.5f), 0f)), White);
			GraphBuilder.NodeRef bar = Paint(b, T(b, b.Node("Mesh/Cube").From(Vec(b, M(b, "Add", "Width", 0.12f), 0.12f, 0.12f), "Vector", "Size"), Vec(b, 0f, M(b, "Subtract", "Height", 0.06f), 0f)), White);
			b.Output(Join(b, Post(-1).Label("Left post"), Post(1).Label("Right post"), bar.Label("Crossbar")));
		}

		// ---- the parts, shared shapes free of where they stand

		/// A dome of flat facets (TownGrammar.FacetDome's geodesic look), radius 1 and 1 high on y = 0: a quarter
		/// circle in four rows turned round y. Scale it to the radius and rise. Angle less than 360 makes a slice (the
		/// observatory's slit).
		private static void FacetDome(GraphBuilder b)
		{
			b.Parameter("Around", ValueKind.Int, 16, 3, 48, hasRange: true).Parameter("Angle", ValueKind.Float, 360f, 1, 360, hasRange: true)
				.Parameter("Colour", ValueKind.Color, White);
			// Closed under the axis, and sunk a hair below y = 0, so the dome is a solid of its own: sat on a drum of the same
			// radius its rim would share edges with the drum's
			const float sink = 0.01f;
			List<string> points = new List<string> { Fmt(0, -sink, 0) };
			for (int j = 0; j <= 4; j++)
			{
				points.Add(Fmt(Mathf.Cos(j * Mathf.PI / 8), Mathf.Sin(j * Mathf.PI / 8) - sink, 0));
			}
			GraphBuilder.NodeRef profile = b.Node("Curve/Curve From Points").Setting("Cyclic", true).Set("Points", string.Join("; ", points)).Label("Quarter circle, four rows, and its base");
			GraphBuilder.NodeRef dome = b.Node("Mesh/Revolve").Setting("Axis", "Y").From(profile, "Curve", "Profile").FromInput("Around", "Segments").FromInput("Angle", "Angle");
			// A slice (Angle under 360) is cut open at both ends: the profile's own face closes each
			GraphBuilder.NodeRef cap = b.Node("Curve/Fill Curve").From(profile, "Curve", "Curve");
			GraphBuilder.NodeRef endCap = b.Node("Geometry/Transform").From(b.Node("Mesh/Flip Faces").From(cap, "Mesh", "Mesh"), "Mesh", "Geometry")
				.From(b.Node("Utility/Combine XYZ").FromInput("Angle", "Y"), "Vector", "Rotation");
			GraphBuilder.NodeRef sliced = b.Node("Geometry/Join Geometry").From(dome, "Mesh", "Geometry 1").From(cap, "Mesh", "Geometry 2").From(endCap, "Geometry", "Geometry 3");
			GraphBuilder.NodeRef isSlice = b.Node("Utility/Compare").Setting("Operation", "Less Than").Set("B", 359.99f).FromInput("Angle", "A");
			GraphBuilder.NodeRef shape = b.Node("Utility/Switch").Setting("Type", "Geometry").From(isSlice, "Result", "Switch").From(sliced, "Geometry", "True").From(dome, "Mesh", "False");
			b.Output(b.Node("Mesh/Set Color").From(shape, "Output", "Geometry").FromInput("Colour", "Color"));
		}

		/// A barrel vault (TownGrammar.Vault): a thin shell arching over x from -1 to 1, rising 1, from z = -0.5 to 0.5,
		/// its feet on y = 0; with Ends, half-disc walls closing both ends. Scale it to half the span, the rise and the
		/// length.
		private static void Vault(GraphBuilder b)
		{
			b.Parameter("Segments", ValueKind.Int, 10, 3, 32, hasRange: true).Parameter("Colour", ValueKind.Color, White)
				.Parameter("Ends", ValueKind.Bool, false).Parameter("End Colour", ValueKind.Color, Wood);
			// A thin rectangle in the plane holding the z axis, turned half round it: the shell
			GraphBuilder.NodeRef section = b.Node("Curve/Curve From Points").Setting("Cyclic", true).Set("Points", "1,0,-0.5; 1,0,0.5; 0.96,0,0.5; 0.96,0,-0.5").Label("Shell section");
			GraphBuilder.NodeRef shell = b.Node("Mesh/Revolve").Setting("Axis", "Z").Set("Angle", 180f).From(section, "Curve", "Profile").FromInput("Segments", "Segments");
			GraphBuilder.NodeRef shellPainted = b.Node("Mesh/Set Color").From(Closed(b, shell, section), "Geometry", "Geometry").FromInput("Colour", "Color").Label("Shell");
			GraphBuilder.NodeRef back = b.Node("Curve/Curve From Points").Setting("Cyclic", true).Set("Points", "0,0,-0.499; 0.97,0,-0.499; 0.97,0,-0.47; 0,0,-0.47");
			GraphBuilder.NodeRef front = b.Node("Curve/Curve From Points").Setting("Cyclic", true).Set("Points", "0,0,0.47; 0.97,0,0.47; 0.97,0,0.499; 0,0,0.499");
			GraphBuilder.NodeRef ends = b.Node("Mesh/Revolve").Setting("Axis", "Z").Set("Angle", 180f).FromInput("Segments", "Segments")
				.From(b.Node("Geometry/Join Geometry").From(back, "Curve", "Geometry 1").From(front, "Curve", "Geometry 2"), "Geometry", "Profile");
			GraphBuilder.NodeRef endsPainted = b.Node("Mesh/Set Color").From(Closed(b, ends, b.Node("Geometry/Join Geometry").From(back, "Curve", "Geometry 1").From(front, "Curve", "Geometry 2")), "Geometry", "Geometry").FromInput("End Colour", "Color").Label("End walls");
			GraphBuilder.NodeRef withEnds = b.Node("Utility/Switch").Setting("Type", "Geometry").FromInput("Ends", "Switch")
				.From(b.Node("Geometry/Join Geometry").From(shellPainted, "Geometry", "Geometry 1").From(endsPainted, "Geometry", "Geometry 2"), "Geometry", "True")
				.From(shellPainted, "Geometry", "False");
			b.Output(withEnds, "Output");
		}

		/// A half turn about z that left both of its ends open, closed: the section (a flat outline on y = 0) filled facing
		/// down at the start, and the same turned half way round at the end
		private static GraphBuilder.NodeRef Closed(GraphBuilder b, GraphBuilder.NodeRef turned, GraphBuilder.NodeRef section)
		{
			GraphBuilder.NodeRef fill = b.Node("Curve/Fill Curve").From(section, GeoPort(section), "Curve");
			GraphBuilder.NodeRef start = b.Node("Mesh/Flip Faces").From(fill, "Mesh", "Mesh");
			GraphBuilder.NodeRef end = T(b, fill, null, new Vector3(0, 0, 180));
			return Join(b, turned, start, end);
		}

		/// A bush, about a metre across, on the plants material
		private static void Bush(GraphBuilder b)
		{
			b.Parameter("Colour", ValueKind.Color, Garden);
			GraphBuilder.NodeRef ball = Paint(b, T(b, b.Node("Mesh/Ico Sphere").Set("Radius", 0.5f).Set("Subdivisions", 1), new Vector3(0, 0.3f, 0), null, new Vector3(1, 0.75f, 1)), "Colour");
			GraphBuilder.NodeRef small = Paint(b, T(b, b.Node("Mesh/Ico Sphere").Set("Radius", 0.32f).Set("Subdivisions", 0), new Vector3(0.3f, 0.22f, 0.1f)), "Colour");
			b.Output(b.Node("Mesh/Set Material").Set("Material Index", PlantsMaterial).From(Join(b, ball, small), "Geometry", "Geometry"));
		}

		/// A park tree a metre high (scale it to the height): a wooden trunk, a crown of two blobs on the plants
		/// material
		private static void ParkTree(GraphBuilder b)
		{
			b.Parameter("Colour", ValueKind.Color, Leaves);
			GraphBuilder.NodeRef trunk = Paint(b, T(b, Cyl(b, 6, 0.04f, 0.5f), new Vector3(0, 0.25f, 0)), Wood);
			GraphBuilder.NodeRef crown = Join(b,
				Paint(b, T(b, b.Node("Mesh/Ico Sphere").Set("Radius", 0.3f).Set("Subdivisions", 1), new Vector3(0, 0.68f, 0), null, new Vector3(1, 0.85f, 1)), "Colour"),
				Paint(b, T(b, b.Node("Mesh/Ico Sphere").Set("Radius", 0.2f).Set("Subdivisions", 1), new Vector3(0.15f, 0.8f, 0.05f)), "Colour"));
			b.Output(Join(b, trunk, b.Node("Mesh/Set Material").Set("Material Index", PlantsMaterial).From(crown, "Geometry", "Geometry").Label("Crown")));
		}

		// ---- building blocks

		/// A building on its plot: the inputs For Each Region hands over, the plot's frame, and the parts, built at the
		/// origin facing +Z, set on the plot by Finish
		private sealed class Body
		{
			public readonly GraphBuilder B;
			public readonly GraphBuilder.NodeRef Frame;
			public readonly List<GraphBuilder.NodeRef> Parts = new();

			public Body(GraphBuilder b)
			{
				B = b;
				b.Parameter("Region", ValueKind.Geometry, null).Parameter("Seed", ValueKind.Int, 0).Parameter("Paths", ValueKind.Geometry, null);
				Frame = b.Node("Building/Plot Frame").FromInput("Region", "Plot").FromInput("Paths", "Face Towards").Label("The plot, facing its path");
			}

			public void Add(GraphBuilder.NodeRef part, string label) => Parts.Add(part.Label(label));

			/// Centres the parts on the plot and scales them in plan, as one, to fit it a metre in from its edges (by their
			/// bounding box, within MinFit..MaxFit), stands them on Foundation's height under the footprint (a curve in the
			/// parts' frame) and sets them on the plot
			public void Finish(GraphBuilder.NodeRef footprint)
			{
				GraphBuilder b = B;
				GraphBuilder.NodeRef parts = Join(b, Parts.ToArray());
				GraphBuilder.NodeRef box = b.Node("Geometry/Bounding Box").From(parts, "Geometry", "Geometry").Label("Size before fitting");
				GraphBuilder.NodeRef min = b.Node("Utility/Separate XYZ").From(box, "Min", "Vector");
				GraphBuilder.NodeRef max = b.Node("Utility/Separate XYZ").From(box, "Max", "Vector");
				GraphBuilder.NodeRef fitW = M(b, "Divide", M(b, "Subtract", V.Of(Frame, "Width"), 2 * Room), M(b, "Subtract", V.Of(max, "X"), V.Of(min, "X")));
				GraphBuilder.NodeRef fitD = M(b, "Divide", M(b, "Subtract", V.Of(Frame, "Depth"), 2 * Room), M(b, "Subtract", V.Of(max, "Z"), V.Of(min, "Z")));
				GraphBuilder.NodeRef fit = b.Node("Utility/Clamp").From(M(b, "Minimum", fitW, fitD), "Value", "Value").Set("Min", MinFit).Set("Max", MaxFit).Label("Fit the plot");
				GraphBuilder.NodeRef scale = Vec(b, V.Of(fit, "Result"), 1f, V.Of(fit, "Result"));
				GraphBuilder.NodeRef recentre = Vec(b, M(b, "Multiply", M(b, "Add", V.Of(min, "X"), V.Of(max, "X")), -0.5f), 0f,
					M(b, "Multiply", M(b, "Add", V.Of(min, "Z"), V.Of(max, "Z")), -0.5f)).Label("Centre on the plot");
				GraphBuilder.NodeRef footprintPlaced = OnPlot(b, Frame, T(b, T(b, footprint, recentre), null, null, scale)).Label("Footprint on the plot");
				// The hero's pad is level under it, but a later edit (a river, a railway) can cut a pad's edge: the base reaches down as the
				// footprint needs on the steepest ground (GroundRule.Depth at HeroSlope), as every building's foundation does
				// footprint needs on the steepest ground (GroundRule.Depth at HeroSlope), as every building's foundation does. Sized by the plot or
				// by the building itself, whichever is the larger: a model baked on its own has no plot (Ada3DBake), and its base must still reach
				GraphBuilder.NodeRef span = M(b, "Maximum", M(b, "Maximum", V.Of(Frame, "Width"), V.Of(Frame, "Depth")),
					M(b, "Maximum", M(b, "Subtract", V.Of(max, "X"), V.Of(min, "X")), M(b, "Subtract", V.Of(max, "Z"), V.Of(min, "Z"))));
				GraphBuilder.NodeRef below = M(b, "Add", M(b, "Multiply", span, 0.5f * Mathf.Tan(GroundRule.HeroSlope * Mathf.Deg2Rad)), GroundRule.Margin);
				GraphBuilder.NodeRef foundation = b.Node("Building/Foundation").Set("Margin", 0.4f).From(footprintPlaced, "Geometry", "Footprint").From(below, "Value", "Below");
				GraphBuilder.NodeRef centre = b.Node("Utility/Separate XYZ").From(Frame, "Centre", "Vector");
				GraphBuilder.NodeRef lift = M(b, "Subtract", V.Of(foundation, "Base Height"), V.Of(centre, "Y"));
				GraphBuilder.NodeRef local = T(b, T(b, parts, recentre), Vec(b, 0f, lift, 0f), null, scale).Label("Fitted, on the ground");
				b.Output(Grounded(b, Join(b, foundation, OnPlot(b, Frame, local).Label("On its plot"))));
			}
		}

		/// The finished building with its leftovers set on the ground: every piece the Foundation doesn't carry (posts,
		/// steps, beds, shrubs) reaches down to the ground under it (Settle on Ground, Reach Down)
		private static GraphBuilder.NodeRef Grounded(GraphBuilder b, GraphBuilder.NodeRef building) =>
			b.Node("Building/Settle on Ground").Setting("Mode", "Reach Down").From(building, "Geometry", "Geometry").Label("Down to the ground");

		/// Geometry built in the plot's frame, set on the plot
		private static GraphBuilder.NodeRef OnPlot(GraphBuilder b, GraphBuilder.NodeRef frame, GraphBuilder.NodeRef local) =>
			b.Node("Geometry/Transform").From(local, GeoPort(local), "Geometry").From(frame, "Centre", "Translation").From(frame, "Rotation", "Rotation");

		/// A value for a port: a constant, a graph input's name, or a node's output
		private readonly struct V
		{
			private readonly float _constant;
			private readonly string _input;
			private readonly GraphBuilder.NodeRef _node;
			private readonly string _port;

			private V(float constant, string input, GraphBuilder.NodeRef node, string port)
			{
				_constant = constant;
				_input = input;
				_node = node;
				_port = port;
			}

			public static implicit operator V(float f) => new(f, null, default, null);
			public static implicit operator V(string input) => new(0, input, default, null);
			public static implicit operator V(GraphBuilder.NodeRef n) => new(0, null, n, "Value");
			public static V Of(GraphBuilder.NodeRef n, string port) => new(0, null, n, port);

			public GraphBuilder.NodeRef To(GraphBuilder.NodeRef target, string port)
			{
				if (_port != null)
				{
					return target.From(_node, _port, port);
				}
				if (_input != null)
				{
					return target.FromInput(_input, port);
				}
				return target.Set(port, _constant);
			}
		}

		private static GraphBuilder.NodeRef M(GraphBuilder b, string op, V a, V c) => c.To(a.To(b.Node("Utility/Math").Setting("Operation", op), "A"), "B");

		private static GraphBuilder.NodeRef Vec(GraphBuilder b, V x, V y, V z) => z.To(y.To(x.To(b.Node("Utility/Combine XYZ"), "X"), "Y"), "Z");

		/// A random number from the plot's seed; salt picks which (wired from an Integer node: Random Value ignores an
		/// ID that is set but not connected)
		private static GraphBuilder.NodeRef Rnd(GraphBuilder b, int salt, float min, float max) =>
			b.Node("Input/Random Value").Set("Min", min).Set("Max", max).From(b.Node("Input/Integer").Set("Value", salt), "Value", "ID").FromInput("Seed", "Seed");

		private static GraphBuilder.NodeRef Chance(GraphBuilder b, int salt) =>
			b.Node("Input/Random Value").Setting("Type", "Bool").Set("Probability", 0.5f).From(b.Node("Input/Integer").Set("Value", salt), "Value", "ID").FromInput("Seed", "Seed");

		/// White or warm white, by the seed (its "Output")
		private static GraphBuilder.NodeRef Tint(GraphBuilder b, int salt) =>
			b.Node("Utility/Switch").Setting("Type", "Color").From(Chance(b, salt), "Value", "Switch").Set("False", White).Set("True", WarmWhite).Label("White or warm white");

		/// -1 or 1, by the seed (its "Output")
		private static GraphBuilder.NodeRef Sign(GraphBuilder b, int salt) =>
			b.Node("Utility/Switch").From(Chance(b, salt), "Value", "Switch").Set("False", -1f).Set("True", 1f).Label("Which side");

		/// The first geometry output of a node (Transform and Join: Geometry; meshes: Mesh; curves: Curve)
		private static string GeoPort(GraphBuilder.NodeRef n) => NodeRegistry.Create(n.Data.type, n.Data).Outputs.Find(p => p.Kind == ValueKind.Geometry).Name;

		/// A node's geometry moved, turned and scaled: each a Vector3, a Combine XYZ (a node), or null to leave it
		private static GraphBuilder.NodeRef T(GraphBuilder b, GraphBuilder.NodeRef node, object translation, object rotation = null, object scale = null)
		{
			GraphBuilder.NodeRef t = b.Node("Geometry/Transform").From(node, GeoPort(node), "Geometry");
			void Put(object value, string port)
			{
				if (value is GraphBuilder.NodeRef n)
				{
					t.From(n, "Vector", port);
				}
				else if (value is Vector3 v)
				{
					t.Set(port, v);
				}
			}

			Put(translation, "Translation");
			Put(rotation, "Rotation");
			Put(scale, "Scale");
			return t;
		}

		/// A node's geometry painted a colour, a Switch's colour, or a colour input's name
		private static GraphBuilder.NodeRef Paint(GraphBuilder b, GraphBuilder.NodeRef node, object colour)
		{
			GraphBuilder.NodeRef paint = b.Node("Mesh/Set Color").From(node, GeoPort(node), "Geometry");
			if (colour is Color c)
			{
				paint.Set("Color", c);
			}
			else if (colour is GraphBuilder.NodeRef n)
			{
				paint.From(n, "Output", "Color");
			}
			else
			{
				paint.FromInput((string)colour, "Color");
			}
			return paint;
		}

		private static GraphBuilder.NodeRef Cyl(GraphBuilder b, int sides, float radius, float depth) =>
			b.Node("Mesh/Cylinder").Set("Vertices", sides).Set("Radius", radius).Set("Depth", depth);

		/// TownGrammar.Frustum: n sides from radius r0 at y0 to r1 at y1, capped, centred on (x, z)
		private static GraphBuilder.NodeRef Frustum(GraphBuilder b, float r0, float r1, float y0, float y1, int n, Color colour, float x = 0, float z = 0) =>
			Paint(b, T(b, b.Node("Mesh/Cone").Set("Vertices", n).Set("Radius Bottom", r0).Set("Radius Top", r1).Set("Depth", y1 - y0),
				new Vector3(x, (y0 + y1) / 2, z)), colour);

		/// A ring wall from radius rIn to rOut, y0 to y1: a rectangle turned round y, so it is closed and seen from
		/// both sides (a basin's wall, a railing)
		private static GraphBuilder.NodeRef Ring(GraphBuilder b, float rIn, float rOut, float y0, float y1, int n, Color colour, float x = 0, float z = 0)
		{
			GraphBuilder.NodeRef section = b.Node("Curve/Curve From Points").Setting("Cyclic", true)
				.Set("Points", string.Join("; ", Fmt(rIn, y0, 0), Fmt(rOut, y0, 0), Fmt(rOut, y1, 0), Fmt(rIn, y1, 0)));
			GraphBuilder.NodeRef ring = b.Node("Mesh/Revolve").Setting("Axis", "Y").Set("Segments", n).From(section, "Curve", "Profile");
			return Paint(b, x == 0 && z == 0 ? ring : T(b, ring, new Vector3(x, 0, z)), colour);
		}

		/// The Facet Dome part, radius r rising h from y0, centred on (x, z), painted a colour (or a Switch's colour)
		private static GraphBuilder.NodeRef Dome(GraphBuilder b, float r, float h, float y0, int around, object colour, float x = 0, float z = 0)
		{
			GraphBuilder.NodeRef dome = b.Node("Group/Node Group").Set("Graph", _dome).Set("Around", around).Label("Facet Dome");
			if (colour is Color c)
			{
				dome.Set("Colour", c);
			}
			else
			{
				dome.From((GraphBuilder.NodeRef)colour, "Output", "Colour");
			}
			return T(b, dome, new Vector3(x, y0, z), null, new Vector3(r, h, r));
		}

		/// The Vault part: span across x, length along z, rise (a constant or a node's Value) from y0, at a place,
		/// turned about y (degrees, or a node's Value); with an end colour, closed at both ends
		private static GraphBuilder.NodeRef VaultAt(GraphBuilder b, float span, float length, V rise, float y0, Color colour, Vector3 at, Color? ends = null, V? turn = null)
		{
			GraphBuilder.NodeRef vault = b.Node("Group/Node Group").Set("Graph", _vault).Set("Colour", colour).Set("Segments", 10).Label("Vault");
			if (ends.HasValue)
			{
				vault.Set("Ends", true).Set("End Colour", ends.Value);
			}
			return T(b, vault, new Vector3(at.x, y0, at.z), turn.HasValue ? Vec(b, 0f, turn.Value, 0f) : null, Vec(b, span / 2, rise, length));
		}

		/// A box of a size centred at a place
		private static GraphBuilder.NodeRef Box(GraphBuilder b, Vector3 size, Vector3 at, Color colour) => Paint(b, T(b, b.Node("Mesh/Cube").Set("Size", size), at), colour);

		/// TownGrammar.Prism: a footprint curve (a node's first geometry output) filled and raised from y0 to y1,
		/// its sides one colour and its top another; the fill flipped under it closes the base
		private static GraphBuilder.NodeRef Prism(GraphBuilder b, GraphBuilder.NodeRef footprint, float y0, float y1, object side, Color top)
		{
			GraphBuilder.NodeRef fill = b.Node("Curve/Fill Curve").From(footprint, GeoPort(footprint), "Curve");
			GraphBuilder.NodeRef raise = b.Node("Mesh/Extrude Faces").From(fill, "Mesh", "Mesh").From(b.Node("Input/Vector").Set("Value", new Vector3(0, y1 - y0, 0)), "Value", "Offset");
			GraphBuilder.NodeRef under = b.Node("Mesh/Flip Faces").From(fill, "Mesh", "Mesh");
			GraphBuilder.NodeRef sides = b.Node("Mesh/Set Color").From(b.Node("Geometry/Join Geometry").From(raise, "Mesh", "Geometry 1").From(under, "Mesh", "Geometry 2"), "Geometry", "Geometry");
			if (side is Color c)
			{
				sides.Set("Color", c);
			}
			else
			{
				sides.From((GraphBuilder.NodeRef)side, "Output", "Color");
			}
			GraphBuilder.NodeRef topped = b.Node("Mesh/Set Color").From(sides, "Geometry", "Geometry").From(raise, "Top", "Selection").Set("Color", top);
			return T(b, topped, new Vector3(0, y0, 0));
		}

		/// Doors along a footprint's front (+Z), on a base height, every spacing
		private static GraphBuilder.NodeRef Doors(GraphBuilder b, GraphBuilder.NodeRef footprint, float baseHeight, float width, float height, float spacing) =>
			b.Node("Building/Doors").Setting("Mode", "Along Front").Set("Spacing", spacing).Set("Width", width).Set("Height", height).Set("Base Height", baseHeight)
				.Set("Glass Color", DoorGlass).From(footprint, GeoPort(footprint), "Footprint");

		/// The Bush part at a place, a size (metres across), a colour
		private static GraphBuilder.NodeRef BushAt(GraphBuilder b, GraphBuilder.NodeRef at, float size, Color colour) =>
			T(b, b.Node("Group/Node Group").Set("Graph", _bush).Set("Colour", colour).Label("Bush"), at, null, Vector3.one * size);

		/// The Bush part on every point, at one scale, realised into the mesh
		private static GraphBuilder.NodeRef Bushes(GraphBuilder b, GraphBuilder.NodeRef points, string port, Vector3 scale, Color colour)
		{
			GraphBuilder.NodeRef bush = b.Node("Group/Node Group").Set("Graph", _bush).Set("Colour", colour).Label("Bush");
			GraphBuilder.NodeRef placed = b.Node("Point/Instance on Points").From(points, port, "Points").From(bush, "Geometry", "Instance").Set("Scale", scale)
				.From(b.Node("Input/Vector"), "Value", "Rotation");
			return b.Node("Point/Realize Instances").From(placed, "Instances", "Geometry");
		}

		/// The Bush part on a roof garden's Plants (points sized 1 or 2 by their "size"), realised into the mesh
		private static GraphBuilder.NodeRef RealizedBushes(GraphBuilder b, GraphBuilder.NodeRef points, string port, Color colour)
		{
			V size = V.Of(b.Node("Input/Named Attribute").Set("Name", "size"), "Attribute");
			GraphBuilder.NodeRef bush = b.Node("Group/Node Group").Set("Graph", _bush).Set("Colour", colour).Label("Bush");
			GraphBuilder.NodeRef placed = b.Node("Point/Instance on Points").From(points, port, "Points").From(bush, "Geometry", "Instance").From(Vec(b, size, size, size), "Vector", "Scale")
				.From(b.Node("Input/Vector"), "Value", "Rotation");
			return b.Node("Point/Realize Instances").From(placed, "Instances", "Geometry");
		}

		/// The Bush part at a fixed place, a size (metres across), a colour
		private static GraphBuilder.NodeRef BushPart(GraphBuilder b, Vector3 at, float size, Color colour) =>
			T(b, b.Node("Group/Node Group").Set("Graph", _bush).Set("Colour", colour).Label("Bush"), at, null, Vector3.one * size);

		/// The Park Tree part at a place, height a node's Value
		private static GraphBuilder.NodeRef TreeAt(GraphBuilder b, Vector3 at, GraphBuilder.NodeRef height) =>
			T(b, b.Node("Group/Node Group").Set("Graph", _tree).Label("Park Tree"), at, null, Vec(b, height, height, height));

		/// Footprints, centred, front +Z: a circle, a rectangle (its centre at z)
		private static GraphBuilder.NodeRef Circle(GraphBuilder b, float r) => T(b, b.Node("Building/Footprint").Setting("Shape", "Circle").Set("Width", 2 * r).Set("Resolution", 16), null);

		private static GraphBuilder.NodeRef Rect(GraphBuilder b, float width, float depth, float z = 0) =>
			T(b, b.Node("Building/Footprint").Setting("Shape", "Rounded Rect").Set("Width", width).Set("Depth", depth).Set("Corner Radius", 0.05f), new Vector3(0, 0, z));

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
				join.From(parts[i], GeoPort(parts[i]), "Geometry " + (i + 1));
			}
			return join;
		}

		private static string Fmt(params float[] values) =>
			string.Join(",", values.Select(v => v.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture)));

		private static GeometryGraph Save(string folder, string name, System.Action<GraphBuilder> build) =>
			CityGraphs.Make(folder, name, build, _save);

		private static void EnsureFolder(string path)
		{
			path = global::GeometryNodes.GraphFolders.ResolveFolder(path);
			if (AssetDatabase.IsValidFolder(path))
			{
				return;
			}
			string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
			EnsureFolder(parent);
			AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
		}

		// ---- plots for tests and the contact sheet

		/// A plot as For Each Region hands it over: the face and its outline, width along x, depth along z, at c
		public static Geometry Plot(Vector3 c, float width, float depth)
		{
			List<Vector3> corners = new List<Vector3>
			{
				c + new Vector3(-width / 2, 0, -depth / 2), c + new Vector3(width / 2, 0, -depth / 2),
				c + new Vector3(width / 2, 0, depth / 2), c + new Vector3(-width / 2, 0, depth / 2),
			};
			MeshData mesh = new MeshData();
			int[] ids = corners.Select(mesh.AddPoint).ToArray();
			// Facing up: the corners run clockwise seen from above
			mesh.AddFace(ids[3], ids[2], ids[1], ids[0]);
			CurveData curves = new CurveData();
			curves.AddSpline(corners, true);
			return new Geometry { Mesh = mesh, Curves = curves };
		}

		/// A straight path centre line from a to b
		public static Geometry PathLine(Vector3 a, Vector3 b)
		{
			CurveData curves = new CurveData();
			curves.AddSpline(new List<Vector3> { a, b }, false);
			return new Geometry { Curves = curves };
		}

		/// A building's parameters on its designed plot centred at c, its path along the front 2 m off
		public static Dictionary<string, object> OnPlot(string name, Vector3 c, int seed)
		{
			Vector2 size = Plots[name];
			float pathZ = -size.y / 2 - 2;
			return new Dictionary<string, object>
			{
				["Region"] = Plot(c, size.x, size.y), ["Seed"] = seed,
				["Paths"] = PathLine(c + new Vector3(-60, 0, pathZ), c + new Vector3(60, 0, pathZ)),
			};
		}

		// ---- the contact sheet

		/// Far from everything else (the tree lineup stands at x = 20 km, the village sheet at z = 24 km)
		private static readonly Vector3 Far = new(-24000, 0, 0);

		/// Renders every building (and the goal) on its plot facing a path, seed 1, from a three-quarter view above the
		/// path, in a temporary scene with its own sun, camera and a ground collider for the Foundation to find; tiles
		/// four across. Run it from an editor job (a few seconds).
		public static string RenderSheet(string path, int seed = 1, int tileWidth = 640, int tileHeight = 440)
		{
			Dictionary<string, GeometryGraph> graphs = CreateAll(save: false);
			List<string> names = Plots.Keys.Concat(new[] { "Goal" }).ToList();
			Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
			List<Mesh> meshes = new List<Mesh>();
			// The open scenes' own suns light everything, however far off: switched off for the render, then back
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
				sun.transform.rotation = Quaternion.Euler(38, 28, 0);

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
				cam.fieldOfView = 40;
				cam.farClipPlane = 800;
				cam.scene = scene;
				RenderTexture rt = new RenderTexture(tileWidth, tileHeight, 24);
				cam.targetTexture = rt;
				const int across = 4;
				int rows = (names.Count + across - 1) / across;
				Texture2D sheet = new Texture2D(tileWidth * across, tileHeight * rows, TextureFormat.RGB24, false);
				for (int i = 0; i < names.Count; i++)
				{
					string name = names[i];
					Dictionary<string, object> parameters = name == "Goal" ? null : OnPlot(name, Far, seed);
					GraphResult result = graphs[name].Evaluate(parameters, Matrix4x4.identity);
					GeometryOutput output = GeometryOutput.From(result);
					foreach (GeometryOutput.MeshPart part in output.Meshes)
					{
						meshes.Add(part.Mesh);
					}
					GameObject holder = Make(name);
					if (name == "Goal")
					{
						holder.transform.position = Far;
					}
					output.Build(holder.transform, null, colliders: false);
					Bounds bounds = result.Geometry.Bounds();
					if (name == "Goal")
					{
						bounds.center += Far;
					}
					float reach = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
					cam.transform.position = bounds.center + new Vector3(0.45f, 0.5f, -1f).normalized * reach * 1.55f;
					cam.transform.LookAt(bounds.center);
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
