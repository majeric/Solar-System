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
	/// The town's style, between the city's white curved terraces and the village's earthen solarpunk (Majeric,
	/// 2026-10-02: "an intermediary design between the city and village aesthetics ... for the town"): ground floors
	/// of rammed earth with timber shopfronts, arched doors and arcades; one or two of the city's white slab-and-glass
	/// floors above with timber balconies instead of glass railings; planted roofs with the village's solar panels and
	/// short white-rendered wind towers; terracotta window boxes and a tiled band under the first slab. Every building
	/// is a For Each Region body (Region, Seed, Paths) built from part graphs loaded as Node Groups (and the village's
	/// Wind Tower, Solar Panel and Shade Sail), so each piece can be opened and changed in the graph window. Saved to
	/// Assets/GeometryNodes/Buildings/Town.
	public static class TownGraphs
	{
		public const string Folder = "Assets/GeometryNodes/Buildings/Town";

		/// Material slots: 0 plain (white, glass, timber), 1 dappled plants, 2 earthen stucco
		public const int PlantSlot = 1, StuccoSlot = 2;

		public static readonly Color White = FloorsNode.White;
		/// Lime render on the wind towers and the bell tower: whiter than cob, warmer than the slabs
		public static readonly Color Render = new(0.95f, 0.93f, 0.88f);
		public static readonly Color Glass = new(0.20f, 0.42f, 0.68f, 0f);
		public static readonly Color Terracotta = new(0.74f, 0.40f, 0.25f);
		public static readonly Color Garden = new(0.40f, 0.58f, 0.27f);
		public static readonly Color Cob = VillageGraphs.Cob;
		public static readonly Color CobLight = VillageGraphs.CobLight;
		public static readonly Color Timber = VillageGraphs.Timber;
		public static readonly Color DarkTimber = VillageGraphs.DarkTimber;
		public static readonly Color DoorWood = VillageGraphs.DoorWood;
		public static readonly Color Vine = VillageGraphs.Vine;
		public static readonly Color VineLight = VillageGraphs.VineLight;
		public static readonly Color Canvas = VillageGraphs.Canvas;
		public static readonly Color Brass = VillageGraphs.Brass;
		public static readonly Color FieldStone = VillageGraphs.FieldStone;
		public static readonly Color Olive = new(0.45f, 0.52f, 0.30f);
		public static readonly Color Ochre = new(0.80f, 0.60f, 0.25f);
		public static readonly Color CrateWood = new(0.72f, 0.55f, 0.36f);
		public static readonly Color ClockFace = new(0.96f, 0.94f, 0.88f);
		private static readonly Color[] Produce =
		{
			new(0.82f, 0.18f, 0.12f), new(0.95f, 0.55f, 0.12f), new(0.45f, 0.70f, 0.22f),
			new(0.95f, 0.82f, 0.25f), new(0.45f, 0.20f, 0.45f), new(0.30f, 0.55f, 0.20f),
		};

		/// Floor to floor (m): every graph's (4.2; 3.5 read as a 7 ft ceiling)
		private const float Storey = FloorsNode.FloorHeight;

		/// The first white floor's deck: the earth storey plus the white slab on it
		private const float Deck = Storey + 0.5f;

		/// The white floors' spandrel (m): deeper than the city's 0.8, so a town house shows more white than glass
		private const float WhiteSpandrel = 1.1f;

		/// The white floors' windows (m): punched into white walls rather than the city's glass all round (the town
		/// style agent: the upper floors read as heavy blue glass bands), white piers between them up to the slab (a
		/// head band too cost a terrace row its triangle budget)
		private const float WindowWidth = 1.5f, PierWidth = 1.3f, WindowHead = 0f;

		/// The plot each piece wants (width along the path x depth), for the landscape and the tests
		public static readonly Dictionary<string, Vector2> Plots = new()
		{
			["Shop House"] = new Vector2(14, 12),
			["Town Terrace"] = new Vector2(30, 14),
			["Corner House"] = new Vector2(18, 18),
			["Town Hall"] = new Vector2(34, 24),
			["Market Stall"] = new Vector2(3, 2),
			["Square Pergola"] = new Vector2(6, 6),
		};

		/// The buildings (For Each Region bodies); the rest of Plots are props standing on y = 0
		public static readonly string[] Buildings = { "Shop House", "Town Terrace", "Corner House", "Town Hall" };

		private static GeometryGraph _earth, _door, _shopfront, _awning, _arcade, _balcony, _windowBox, _roof, _pergola, _bellTower;
		private static GeometryGraph _windTower, _solar, _sail;

		[MenuItem("Tools/Geometry Nodes/Create Town Graphs")]
		private static void Menu() => CreateAll();

		/// False while CreateAll builds in memory only (a render sheet must not rewrite the saved assets)
		private static bool _save = true;

		/// Makes (or remakes, keeping their asset ids) the parts, the props and the buildings; returns them by name.
		/// Save false builds them in memory only (the village parts are still made if they haven't been).
		public static Dictionary<string, GeometryGraph> CreateAll(bool save = true)
		{
			_save = save;
			if (save && !AssetDatabase.IsValidFolder(Folder))
			{
				AssetDatabase.CreateFolder("Assets/GeometryNodes/Buildings", "Town");
			}
			_windTower = Village("Wind Tower");
			_solar = Village("Solar Panel");
			_sail = Village("Shade Sail");
			Dictionary<string, GeometryGraph> all = new Dictionary<string, GeometryGraph>();
			_earth = all["Earth Storey"] = Save("Earth Storey", EarthStorey);
			_door = all["Arched Door"] = Save("Arched Door", ArchedDoor);
			_shopfront = all["Shopfront"] = Save("Shopfront", Shopfront);
			_awning = all["Striped Awning"] = Save("Striped Awning", Awning);
			_arcade = all["Arcade"] = Save("Arcade", Arcade);
			_balcony = all["Timber Balcony"] = Save("Timber Balcony", TimberBalcony);
			_windowBox = all["Window Box"] = Save("Window Box", WindowBox);
			_roof = all["Town Roof"] = Save("Town Roof", TownRoof);
			_pergola = all["Square Pergola"] = Save("Square Pergola", SquarePergola);
			_bellTower = all["Bell Tower"] = Save("Bell Tower", BellTower);
			all["Market Stall"] = Save("Market Stall", MarketStall);
			all["Shop House"] = Save("Shop House", ShopHouse);
			all["Town Terrace"] = Save("Town Terrace", TownTerrace);
			all["Corner House"] = Save("Corner House", CornerHouse);
			all["Town Hall"] = Save("Town Hall", TownHall);
			if (save)
			{
				AssetDatabase.SaveAssets();
			}
			return all;
		}

		public static GeometryGraph Load(string name) => AssetDatabase.LoadAssetAtPath<GeometryGraph>(global::GeometryNodes.GraphFolders.Resolve($"{Folder}/{name}.asset"));

		/// One of the village's part graphs, made if they haven't been
		private static GeometryGraph Village(string name)
		{
			string path = $"{VillageGraphs.Folder}/{name}.asset";
			GeometryGraph graph = AssetDatabase.LoadAssetAtPath<GeometryGraph>(global::GeometryNodes.GraphFolders.Resolve(path));
			if (graph != null)
			{
				return graph;
			}
			VillageGraphs.CreateAll();
			return AssetDatabase.LoadAssetAtPath<GeometryGraph>(global::GeometryNodes.GraphFolders.Resolve(path));
		}

		// ---- the buildings, each built at the origin facing +z and set on its plot

		/// A shop on the ground floor of earth (a timber-framed glass shopfront on one side under a striped awning or a
		/// sail, an arched door on the other with a planter by it), one or two white floors above with a timber
		/// balcony over the shop and a window box over the door, a planted roof with maybe a solar panel and a short
		/// wind tower. Set back in its plot, leaving the front for the awning or sail.
		private static void ShopHouse(GraphBuilder b)
		{
			GraphBuilder.NodeRef frame = Frame(b);
			V plotD = V.Of(frame, "Depth");
			V side = V.Of(Sign(b, 1).Label("Shop side"), "Output");
			GraphBuilder.NodeRef w = M(b, "Minimum", M(b, "Subtract", V.Of(frame, "Width"), 2f), Rnd(b, 2, 9.5f, 11.5f)).Label("Width");
			GraphBuilder.NodeRef d = M(b, "Minimum", M(b, "Subtract", plotD, 4f), Rnd(b, 3, 7f, 8f)).Label("Depth");
			GraphBuilder.NodeRef uppers = Rnd(b, 4, 1, 2, "Int").Label("White floors");
			GraphBuilder.NodeRef earthColour = EarthColour(b, Rnd(b, 5, 0f, 1f));
			GraphBuilder.NodeRef footprint = Footprint(b, "Rounded Rect", w, d).Set("Corner Radius", 1.2f).Label("Footprint");
			GraphBuilder.NodeRef front = M(b, "Multiply", d, 0.5f);

			GraphBuilder.NodeRef earth = Group(b, _earth).From(footprint, "Curve", "Footprint").From(earthColour, "Result", "Color");
			GraphBuilder.NodeRef upper = WhiteFloors(b, footprint, "Curve", uppers, Storey);
			V top = V.Of(upper, "Top");
			GraphBuilder.NodeRef roof = Group(b, _roof).From(upper, "Roof", "Roof").FromInput("Seed", "Seed");

			// The shop: its glass on one side of the front, the door on the other
			GraphBuilder.NodeRef shopW = M(b, "Multiply", w, 0.48f).Label("Shop width");
			GraphBuilder.NodeRef shopX = M(b, "Multiply", M(b, "Multiply", w, 0.17f), side);
			GraphBuilder.NodeRef doorX = M(b, "Multiply", M(b, "Multiply", w, -0.3f), side).Label("Door, opposite the shop");
			GraphBuilder.NodeRef shop = Place(b, Group(b, _shopfront).From(shopW, "Value", "Width").Set("Height", 2.7f).Set("Sill", 0.45f).From(Count(b, shopW, 1.1f), "Integer", "Bays"),
				Vec(b, shopX, 0f, front));
			GraphBuilder.NodeRef awning = Place(b, Group(b, _awning).From(M(b, "Add", shopW, 0.3f), "Value", "Width").From(AwningColour(b), "Output", "Color"), Vec(b, shopX, 3.55f, front));
			GraphBuilder.NodeRef sail = PlaceTurned(b, Group(b, _sail).Set("Width", 2.4f).Set("Depth", 3.4f).Set("Height", 3.3f), Vec(b, shopX, 0f, front), new Vector3(0, -90, 0));
			GraphBuilder.NodeRef canopy = Either(b, 6, 0.6f, awning, sail).Label("Awning or sail");
			GraphBuilder.NodeRef door = Place(b, Group(b, _door).From(earthColour, "Result", "Color"), Vec(b, doorX, 0f, front));
			GraphBuilder.NodeRef planter = Place(b, Group(b, _windowBox).Set("Width", 1.0f), Vec(b, M(b, "Add", doorX, M(b, "Multiply", side, 1.5f)), 0f, M(b, "Add", front, 0.1f)));

			// Upstairs: a timber balcony over the shop, a window box under the top floor's glass over the door
			GraphBuilder.NodeRef balcony = Place(b, Group(b, _balcony).From(M(b, "Minimum", shopW, 4.2f), "Value", "Width").Set("Depth", 1.3f), Vec(b, shopX, Deck, M(b, "Add", front, 0.3f)));
			GraphBuilder.NodeRef windowBox = Place(b, Group(b, _windowBox).Set("Width", 1.8f), Vec(b, doorX, SillOf(b, uppers), M(b, "Subtract", front, 0.05f)));

			GraphBuilder.NodeRef tower = Place(b, Group(b, _windTower).From(Rnd(b, 7, 2.4f, 3.2f), "Value", "Height").Set("Radius", 0.8f).Set("Color", Render),
				Vec(b, M(b, "Multiply", M(b, "Multiply", w, -0.3f), side), M(b, "Subtract", top, 0.3f), M(b, "Multiply", d, -0.22f)));
			GraphBuilder.NodeRef solar = Place(b, Group(b, _solar), Vec(b, M(b, "Multiply", M(b, "Multiply", w, 0.2f), side), M(b, "Subtract", top, 0.15f), M(b, "Multiply", d, -0.1f)));

			GraphBuilder.NodeRef house = Join(b, earth, upper, roof, shop, canopy, door, planter, balcony, windowBox, Maybe(b, tower, 8, 0.5f), Maybe(b, solar, 9, 0.6f));
			GraphBuilder.NodeRef back = M(b, "Add", M(b, "Multiply", M(b, "Subtract", d, plotD), 0.5f), 1.0f).Label("Set back a metre from the back");
			GraphBuilder.NodeRef at = Vec(b, 0f, 0f, back);
			Finish(b, frame, Move(b, house, at), Move(b, footprint, at, "Curve"), 0.3f);
		}

		/// A row of three to five narrow town houses (Row Units cuts a gently bowed band), each a Town House (For Each
		/// Region) of its own height with white fins at the joins. Three segments a house along the bow: it strays under
		/// 2 cm from the curve, and every outline point costs triangles in every storey (seed 3 was over its budget)
		private static void TownTerrace(GraphBuilder b)
		{
			GraphBuilder.NodeRef frame = Frame(b);
			GraphBuilder.NodeRef sag = Rnd(b, 1, 0.6f, 1.6f).Label("Bow");
			// Room in front for the balconies and the doors' steps
			GraphBuilder.NodeRef d = M(b, "Minimum", M(b, "Subtract", M(b, "Subtract", V.Of(frame, "Depth"), 4.4f), sag), Rnd(b, 2, 8.5f, 10f)).Label("Row depth");
			GraphBuilder.NodeRef w = BandWidth(b, frame, d, sag).Label("Row width");
			GraphBuilder.NodeRef units = b.Node("Utility/Float to Integer").Setting("Mode", "Round")
				.From(M(b, "Minimum", M(b, "Maximum", M(b, "Divide", w, Rnd(b, 3, 5.4f, 7f)), 3f), 5f), "Value", "Float").Label("Houses");
			GraphBuilder.NodeRef row = b.Node("Building/Row Units").From(w, "Value", "Width").From(d, "Value", "Depth").From(sag, "Value", "Sag").From(units, "Integer", "Units")
				.Set("Floors Min", 2).Set("Floors Max", 3).Set("Floor Height", Storey).Set("Fin Above", 0.9f).Set("Resolution", 3).FromInput("Seed", "Seed").Label("Cut into houses");
			GraphBuilder.NodeRef houses = b.Node("Group/For Each Region").Setting("Name Each Run", false).Set("Graph", TownHouse()).From(row, "Units", "Regions")
				.FromInput("Seed", "Row Seed").From(sag, "Value", "Sag").From(M(b, "Multiply", w, 0.5f), "Value", "Half Width").From(d, "Value", "Depth")
				.Label("Each house");
			Finish(b, frame, Join(b, houses, b.Node("Geometry/Transform").From(row, "Fins", "Geometry").Label("Fins at the joins")),
				b.Node("Geometry/Transform").From(row, "Outline", "Geometry"), 0.4f);
		}

		/// For Each Region's body for Town Terrace: one house on its slice of the band (its storeys from the slice's
		/// "floors", the first of earth), an arched door and a timber-framed window, a timber balcony or a pergola on
		/// the roof, maybe a window box, a wind tower and a solar panel, each drawn per house
		private static GeometryGraph TownHouse()
		{
			GraphBuilder b = GraphBuilder.New("Town House");
			b.Graph.hideFlags = HideFlags.DontSave;
			b.Parameter("Region", ValueKind.Geometry, null).Parameter("Region Index", ValueKind.Int, 0).Parameter("Row Seed", ValueKind.Int, 0)
				.Parameter("Sag", ValueKind.Float, 1f).Parameter("Half Width", ValueKind.Float, 12f).Parameter("Depth", ValueKind.Float, 9f);
			GraphBuilder.NodeRef Id(int salt) => b.Node("Utility/Math").Setting("Operation", "Multiply Add").FromInput("Region Index", "A").Set("B", 31f).Set("C", (float)salt);
			GraphBuilder.NodeRef HouseRnd(int salt, float min, float max) =>
				b.Node("Input/Random Value").Set("Min", min).Set("Max", max).From(Id(salt), "Value", "ID").FromInput("Row Seed", "Seed");
			GraphBuilder.NodeRef HouseChance(int salt, float p) =>
				b.Node("Input/Random Value").Setting("Type", "Bool").Set("Probability", p).From(Id(salt), "Value", "ID").FromInput("Row Seed", "Seed");
			GraphBuilder.NodeRef HouseMaybe(GraphBuilder.NodeRef part, int salt, float p) =>
				b.Node("Utility/Switch").Setting("Type", "Geometry").From(HouseChance(salt, p), "Value", "Switch").From(part, "Geometry", "True");

			// A wind tower only on every other house, and on a chance there: at most two to a row, the terrace's budget
			GraphBuilder.NodeRef OddHouse(GraphBuilder.NodeRef part)
			{
				GraphBuilder.NodeRef odd = b.Node("Utility/Compare").Setting("Operation", "Greater Than").From(b.Node("Utility/Math").Setting("Operation", "Modulo").FromInput("Region Index", "A")
					.Set("B", 2f), "Value", "A").Set("B", 0.5f);
				GraphBuilder.NodeRef keep = b.Node("Utility/Boolean Math").From(odd, "Result", "A").From(HouseChance(7, 0.6f), "Value", "B").Label("Wind tower here?");
				return b.Node("Utility/Switch").Setting("Type", "Geometry").From(keep, "Result", "Switch").From(part, "Geometry", "True");
			}

			GraphBuilder.NodeRef storeys = b.Node("Utility/Attribute Statistic").Setting("Domain", "Face").FromInput("Region", "Geometry")
				.From(b.Node("Input/Named Attribute").Setting("Type", "Int").Set("Name", "floors"), "Attribute", "Attribute").Label("This house's storeys");
			GraphBuilder.NodeRef uppers = M(b, "Subtract", V.Of(storeys, "Max"), 1f).Label("White floors");
			GraphBuilder.NodeRef box = b.Node("Geometry/Bounding Box").FromInput("Region", "Geometry");
			GraphBuilder.NodeRef lo = b.Node("Utility/Separate XYZ").From(box, "Min", "Vector");
			GraphBuilder.NodeRef hi = b.Node("Utility/Separate XYZ").From(box, "Max", "Vector");
			GraphBuilder.NodeRef uw = M(b, "Subtract", V.Of(hi, "X"), V.Of(lo, "X")).Label("House width");
			GraphBuilder.NodeRef cx = M(b, "Multiply", M(b, "Add", V.Of(hi, "X"), V.Of(lo, "X")), 0.5f).Label("House centre");
			// The band's front at the house's middle (Row Units' centre line, sag (1 - t^2) - sag / 2, plus half the depth)
			GraphBuilder.NodeRef t = M(b, "Divide", cx, "Half Width");
			GraphBuilder.NodeRef front = M(b, "Add", M(b, "Subtract", M(b, "Multiply", "Sag", M(b, "Subtract", 1f, M(b, "Multiply", t, t))), M(b, "Multiply", "Sag", 0.5f)),
				M(b, "Multiply", "Depth", 0.5f)).Label("Front");
			V side = V.Of(b.Node("Utility/Switch").From(HouseChance(1, 0.5f), "Value", "Switch").Set("False", -1f).Set("True", 1f).Label("Door side"), "Output");
			GraphBuilder.NodeRef earthColour = EarthColour(b, HouseRnd(2, 0f, 1f));
			GraphBuilder.NodeRef slab = b.Node("Utility/Mix").Setting("Type", "Color").Set("A", White).Set("B", HomesGraphs.WarmWhite).From(HouseRnd(3, 0f, 0.8f), "Value", "Factor").Label("Tint");

			GraphBuilder.NodeRef earth = Group(b, _earth).FromInput("Region", "Footprint").From(earthColour, "Result", "Color");
			GraphBuilder.NodeRef upper = b.Node("Building/Floors").FromInput("Region", "Footprint").From(uppers, "Value", "Floors").Set("Base Height", Storey).Set("Glass Color", Glass).Set("Spandrel", WhiteSpandrel).Set("Window Width", WindowWidth).Set("Pier Width", PierWidth).Set("Head", WindowHead)
				.From(slab, "Result", "Slab Color").Label("White floors");
			V top = V.Of(upper, "Top");
			GraphBuilder.NodeRef roof = Group(b, _roof).From(upper, "Roof", "Roof").FromInput("Region Index", "Seed");

			GraphBuilder.NodeRef doorX = M(b, "Subtract", cx, M(b, "Multiply", M(b, "Multiply", uw, 0.25f), side));
			GraphBuilder.NodeRef door = Place(b, Group(b, _door).From(earthColour, "Result", "Color"), Vec(b, doorX, 0f, front));
			GraphBuilder.NodeRef windowW = M(b, "Multiply", uw, 0.36f);
			GraphBuilder.NodeRef window = Place(b, Group(b, _shopfront).From(windowW, "Value", "Width").Set("Height", 2.0f).Set("Sill", 0.9f).Set("Bays", 2),
				Vec(b, M(b, "Add", cx, M(b, "Multiply", M(b, "Multiply", uw, 0.18f), side)), 0f, front));
			GraphBuilder.NodeRef balconyX = M(b, "Add", cx, M(b, "Multiply", M(b, "Multiply", uw, 0.12f), side));
			GraphBuilder.NodeRef balcony = Place(b, Group(b, _balcony).From(M(b, "Multiply", uw, 0.5f), "Value", "Width").Set("Depth", 1.2f), Vec(b, balconyX, Deck, M(b, "Add", front, 0.3f)));
			GraphBuilder.NodeRef pergola = Place(b, Group(b, _pergola).From(M(b, "Multiply", uw, 0.55f), "Value", "Width").Set("Depth", 2.4f).Set("Height", 2.4f).FromInput("Region Index", "Seed"),
				Vec(b, cx, M(b, "Subtract", top, 0.15f), M(b, "Subtract", front, 2.3f)));
			GraphBuilder.NodeRef balconyOrPergola = b.Node("Utility/Switch").Setting("Type", "Geometry").From(HouseChance(4, 0.55f), "Value", "Switch")
				.From(balcony, "Geometry", "True").From(pergola, "Geometry", "False").Label("Balcony or roof pergola");
			GraphBuilder.NodeRef windowBox = Place(b, Group(b, _windowBox).From(M(b, "Multiply", uw, 0.22f), "Value", "Width"),
				Vec(b, doorX, SillOf(b, uppers), M(b, "Subtract", front, 0.05f)));
			GraphBuilder.NodeRef tower = Place(b, Group(b, _windTower).From(HouseRnd(5, 2.4f, 3.2f), "Value", "Height").Set("Radius", 0.75f).Set("Color", Render),
				Vec(b, M(b, "Subtract", cx, M(b, "Multiply", M(b, "Multiply", uw, 0.2f), side)), M(b, "Subtract", top, 0.3f), M(b, "Subtract", front, M(b, "Multiply", "Depth", 0.75f))));
			GraphBuilder.NodeRef solar = Place(b, Group(b, _solar),
				Vec(b, M(b, "Add", cx, M(b, "Multiply", M(b, "Multiply", uw, 0.15f), side)), M(b, "Subtract", top, 0.15f), M(b, "Subtract", front, M(b, "Multiply", "Depth", 0.55f))));
			b.Output(Join(b, earth, upper, roof, door, window, balconyOrPergola, HouseMaybe(windowBox, 6, 0.65f), OddHouse(tower), HouseMaybe(solar, 8, 0.4f)));
			return b.Graph;
		}

		/// An L on the corner, its outer corner rounded into an earth drum: arcades along both arms' fronts with the
		/// door and shopfronts behind them, two white floors over all, timber balconies, a planted roof with a pergola
		/// over the corner. The seed picks which side the second arm runs to (mirrored outlines, not a flipped mesh).
		private static void CornerHouse(GraphBuilder b)
		{
			GraphBuilder.NodeRef frame = Frame(b);
			GraphBuilder.NodeRef right = Chance(b, 1, 0.5f).Label("Arm to the right?");
			V side = V.Of(b.Node("Utility/Switch").From(right, "Value", "Switch").Set("False", -1f).Set("True", 1f), "Output");
			// One scale for both ways, so the arches stay round
			GraphBuilder.NodeRef s = M(b, "Minimum", M(b, "Subtract", M(b, "Minimum", V.Of(frame, "Width"), V.Of(frame, "Depth")), 4.5f), 15f).Label("Size");
			GraphBuilder.NodeRef scale = Vec(b, s, 1f, s);
			GraphBuilder.NodeRef Outline(string name, bool earthen)
			{
				GraphBuilder.NodeRef pick = b.Node("Utility/Switch").Setting("Type", "Geometry").From(right, "Value", "Switch")
					.From(Text(b, CornerOutline(earthen, 1), true), "Curve", "True").From(Text(b, CornerOutline(earthen, -1), true), "Curve", "False");
				return b.Node("Geometry/Transform").From(pick, "Output", "Geometry").From(scale, "Vector", "Scale").Label(name);
			}

			GraphBuilder.NodeRef outer = Outline("The L, its corner rounded", false);
			GraphBuilder.NodeRef earthOutline = Outline("The earth walls, behind the arcades", true);
			GraphBuilder.NodeRef earthColour = EarthColour(b, Rnd(b, 2, 0f, 1f));
			GraphBuilder.NodeRef earth = Group(b, _earth).From(earthOutline, "Geometry", "Footprint").From(earthColour, "Result", "Color");
			GraphBuilder.NodeRef upper = WhiteFloors(b, outer, "Geometry", 2, Storey);
			V top = V.Of(upper, "Top");
			GraphBuilder.NodeRef roof = Group(b, _roof).From(upper, "Roof", "Roof").FromInput("Seed", "Seed");

			// The arcades: along the front and down the arm, each 0.7 of the size long (to where the corner turns)
			GraphBuilder.NodeRef run = M(b, "Multiply", s, 0.7f).Label("Arcade length");
			GraphBuilder.NodeRef bays = OddCount(b, run, 3.6f).Label("Bays");
			GraphBuilder.NodeRef bay = M(b, "Divide", run, V.Of(bays, "Integer")).Label("Bay width");
			GraphBuilder.NodeRef deep = M(b, "Multiply", s, CornerArcade);
			GraphBuilder.NodeRef half = M(b, "Multiply", s, 0.5f);
			GraphBuilder.NodeRef ArcadeOn() => Group(b, _arcade).From(run, "Value", "Length").From(bays, "Integer", "Bays").Set("Height", Storey).Set("Spring", 2.4f)
				.From(deep, "Value", "Depth").From(earthColour, "Result", "Color");
			GraphBuilder.NodeRef runX = M(b, "Multiply", M(b, "Multiply", s, -0.15f), side).Label("Front run's middle");
			GraphBuilder.NodeRef frontArcade = Place(b, ArcadeOn(), Vec(b, runX, 0f, half));
			GraphBuilder.NodeRef armArcade = PlaceTurned(b, ArcadeOn(), Vec(b, M(b, "Multiply", half, side), 0f, M(b, "Multiply", s, -0.15f)), Vec(b, 0f, M(b, "Multiply", side, 90f), 0f));

			// Behind them: the door in the front's middle bay, shopfronts either side and one down the arm
			GraphBuilder.NodeRef wall = M(b, "Multiply", s, 0.5f - CornerArcade);
			GraphBuilder.NodeRef door = Place(b, Group(b, _door).From(earthColour, "Result", "Color"), Vec(b, runX, 0f, wall));
			GraphBuilder.NodeRef shopW = M(b, "Subtract", bay, 1.3f);
			GraphBuilder.NodeRef Shop() => Group(b, _shopfront).From(shopW, "Value", "Width").Set("Height", 2.0f).Set("Sill", 0.4f).Set("Bays", 2);
			GraphBuilder.NodeRef shopLeft = Place(b, Shop(), Vec(b, M(b, "Subtract", runX, bay), 0f, wall));
			GraphBuilder.NodeRef shopRight = Place(b, Shop(), Vec(b, M(b, "Add", runX, bay), 0f, wall));
			GraphBuilder.NodeRef shopArm = PlaceTurned(b, Shop(), Vec(b, M(b, "Multiply", wall, side), 0f, M(b, "Multiply", s, -0.15f)), Vec(b, 0f, M(b, "Multiply", side, 90f), 0f));
			// A planter at the drum's foot, turned to the corner
			GraphBuilder.NodeRef drum = M(b, "Multiply", s, 0.2f + 0.3f * 0.7071f + 0.02f);
			GraphBuilder.NodeRef planter = PlaceTurned(b, Group(b, _windowBox).Set("Width", 1.6f), Vec(b, M(b, "Multiply", drum, side), 0f, drum), Vec(b, 0f, M(b, "Multiply", side, 45f), 0f));

			// Upstairs: a balcony on the front, maybe another down the arm on the top floor, window boxes over the door
			GraphBuilder.NodeRef balcony = Place(b, Group(b, _balcony).Set("Width", 3.2f).Set("Depth", 1.2f), Vec(b, M(b, "Multiply", M(b, "Multiply", s, -0.38f), side), Deck, M(b, "Add", half, 0.3f)));
			GraphBuilder.NodeRef armBalcony = PlaceTurned(b, Group(b, _balcony).Set("Width", 3.2f).Set("Depth", 1.2f),
				Vec(b, M(b, "Multiply", M(b, "Add", half, 0.3f), side), Deck + Storey, M(b, "Multiply", s, -0.3f)), Vec(b, 0f, M(b, "Multiply", side, 90f), 0f));
			GraphBuilder.NodeRef windowBox = Place(b, Group(b, _windowBox).Set("Width", 2.2f), Vec(b, runX, SillOf(b, 2f), M(b, "Subtract", half, 0.05f)));

			// The roof: a pergola over the corner, maybe a wind tower at the arm's end and a solar panel on the front
			GraphBuilder.NodeRef pergola = Place(b, Group(b, _pergola).Set("Width", 4.5f).Set("Depth", 4.5f).Set("Height", 2.6f).FromInput("Seed", "Seed"),
				Vec(b, M(b, "Multiply", M(b, "Multiply", s, 0.25f), side), M(b, "Subtract", top, 0.15f), M(b, "Multiply", s, 0.25f)));
			GraphBuilder.NodeRef tower = Place(b, Group(b, _windTower).From(Rnd(b, 3, 2.6f, 3.4f), "Value", "Height").Set("Radius", 0.85f).Set("Color", Render),
				Vec(b, M(b, "Multiply", M(b, "Multiply", s, 0.28f), side), M(b, "Subtract", top, 0.3f), M(b, "Multiply", s, -0.36f)));
			GraphBuilder.NodeRef solar = Place(b, Group(b, _solar), Vec(b, M(b, "Multiply", M(b, "Multiply", s, -0.35f), side), M(b, "Subtract", top, 0.15f), M(b, "Multiply", s, 0.27f)));

			GraphBuilder.NodeRef house = Join(b, earth, upper, roof, frontArcade, armArcade, door, shopLeft, shopRight, shopArm, planter, balcony, Maybe(b, armBalcony, 4, 0.6f), windowBox,
				pergola, Maybe(b, tower, 5, 0.5f), Maybe(b, solar, 6, 0.6f));
			Finish(b, frame, house, outer, 0.4f);
		}

		/// The arcade's depth in the corner house, as a share of its size
		private const float CornerArcade = 0.14f;

		/// The town's hero: an arcaded earth ground floor (the great door in the middle bay, glazed screens either
		/// side), a white slab with a planted terrace on it, a white upper hall of tall glass set back with a pergola
		/// on the terrace before it, a roof garden with another, and the bell tower rising from one end of the terrace:
		/// a white-rendered shaft with clock faces, an open belfry with its bell, and a perforated lantern on top.
		private static void TownHall(GraphBuilder b)
		{
			GraphBuilder.NodeRef frame = Frame(b);
			V side = V.Of(Sign(b, 1).Label("Tower side"), "Output");
			GraphBuilder.NodeRef w = M(b, "Minimum", M(b, "Subtract", V.Of(frame, "Width"), 3f), 31f).Label("Width");
			GraphBuilder.NodeRef d = M(b, "Minimum", M(b, "Subtract", V.Of(frame, "Depth"), 4f), 19f).Label("Depth");
			const float arcadeDepth = 2.6f;
			GraphBuilder.NodeRef half = M(b, "Multiply", d, 0.5f);
			GraphBuilder.NodeRef earthColour = EarthColour(b, Rnd(b, 2, 0f, 1f));
			GraphBuilder.NodeRef footprint = Footprint(b, "Rounded Rect", w, d).Set("Corner Radius", 0.8f).Label("Footprint");
			GraphBuilder.NodeRef earthOutline = b.Node("Geometry/Transform").From(Footprint(b, "Rounded Rect", w, M(b, "Subtract", d, arcadeDepth)).Set("Corner Radius", 0.8f), "Curve", "Geometry")
				.Set("Translation", new Vector3(0, 0, -arcadeDepth / 2)).Label("The earth walls, behind the arcade");
			GraphBuilder.NodeRef earth = Group(b, _earth).From(earthOutline, "Geometry", "Footprint").From(earthColour, "Result", "Color");

			GraphBuilder.NodeRef run = M(b, "Subtract", w, 1.6f);
			GraphBuilder.NodeRef bays = OddCount(b, run, 3.6f).Label("Bays");
			GraphBuilder.NodeRef bay = M(b, "Divide", run, V.Of(bays, "Integer"));
			GraphBuilder.NodeRef arcade = Place(b, Group(b, _arcade).From(run, "Value", "Length").From(bays, "Integer", "Bays").Set("Height", Storey).Set("Spring", 2.4f)
				.Set("Depth", arcadeDepth).From(earthColour, "Result", "Color"), Vec(b, 0f, 0f, half));
			GraphBuilder.NodeRef wall = M(b, "Subtract", half, arcadeDepth);
			GraphBuilder.NodeRef door = b.Node("Geometry/Transform").From(Group(b, _door).From(earthColour, "Result", "Color"), "Geometry", "Geometry").Set("Scale", new Vector3(1.25f, 1.2f, 1))
				.From(Vec(b, 0f, 0f, wall), "Vector", "Translation").Label("The great door");
			GraphBuilder.NodeRef shopW = M(b, "Subtract", bay, 1.3f);
			GraphBuilder.NodeRef Screen(float bays2) => Place(b, Group(b, _shopfront).From(shopW, "Value", "Width").Set("Height", 2.0f).Set("Sill", 0.4f).Set("Bays", 2),
				Vec(b, M(b, "Multiply", bay, bays2), 0f, wall));

			// The slab and its terrace, the hall set back on it, away from the tower
			GraphBuilder.NodeRef slab = b.Node("Building/Prism").Setting("Style", "Bullnose").From(footprint, "Curve", "Outline").Set("Bottom", Storey).Set("Height", 0.5f).Set("Proud", 0.3f)
				.Label("White slab");
			GraphBuilder.NodeRef terrace = Group(b, _roof).From(slab, "Top Outline", "Roof").FromInput("Seed", "Seed").Label("Planted terrace");
			GraphBuilder.NodeRef hallX = M(b, "Multiply", side, -2f);
			GraphBuilder.NodeRef hallOutline = b.Node("Geometry/Transform").From(Footprint(b, "Rounded Rect", M(b, "Subtract", w, 10f), M(b, "Subtract", d, 7f))
				.From(Rnd(b, 3, 1.5f, 4f), "Value", "Corner Radius"), "Curve", "Geometry").From(Vec(b, hallX, 0f, -1.5f), "Vector", "Translation").Label("Hall");
			GraphBuilder.NodeRef hall = b.Node("Building/Floors").From(hallOutline, "Geometry", "Footprint").Set("Floors", 1).Set("Base Height", Deck).Set("Floor Height", 6.0f).Set("Spandrel", 0.5f).Set("Window Width", 2.2f).Set("Pier Width", 0.9f).Set("Head", 0.9f)
				.Set("Glass Color", Glass).Label("The hall, tall glass");
			V hallTop = V.Of(hall, "Top");
			GraphBuilder.NodeRef hallRoof = Group(b, _roof).From(hall, "Roof", "Roof").FromInput("Seed", "Seed");
			GraphBuilder.NodeRef frontPergola = Place(b, Group(b, _pergola).Set("Width", 6f).Set("Depth", 3f).Set("Height", 2.6f).FromInput("Seed", "Seed"),
				Vec(b, hallX, Deck + 0.15f, M(b, "Subtract", half, 2.4f)));
			GraphBuilder.NodeRef roofPergola = Place(b, Group(b, _pergola).Set("Width", 6f).Set("Depth", 4f).Set("Height", 2.6f).FromInput("Seed", "Seed"),
				Vec(b, hallX, M(b, "Subtract", hallTop, 0.15f), -1.5f));
			GraphBuilder.NodeRef Solar(float x) => Place(b, Group(b, _solar), Vec(b, M(b, "Add", hallX, x), M(b, "Subtract", hallTop, 0.15f), M(b, "Multiply", d, -0.28f)));

			GraphBuilder.NodeRef tower = Place(b, Group(b, _bellTower).From(Rnd(b, 4, 12f, 15f), "Value", "Height").Set("Width", 4.2f).Set("Color", Render),
				Vec(b, M(b, "Multiply", M(b, "Subtract", M(b, "Multiply", w, 0.5f), 3.9f), side), Deck, -1f)).Label("Bell tower (hero)");

			GraphBuilder.NodeRef hallParts = Join(b, earth, arcade, door, Screen(-1), Screen(1), slab, terrace, hall, hallRoof);
			Finish(b, frame, Join(b, hallParts, frontPergola, roofPergola, Maybe(b, Solar(-4f), 5, 0.7f), Maybe(b, Solar(4f), 6, 0.5f), tower), footprint, 0.5f, "Curve");
		}

		/// The corner house's outlines in a unit square (x across, z towards the front, +x the arm's side, mirrored by
		/// sign): the outer L with its outer corner rounded (radius 0.3, arms 0.45 thick), or the earth walls behind the
		/// arcades (front and arm faces moved in by CornerArcade; the corner's drum stays out)
		private static string CornerOutline(bool earthen, float sign)
		{
			const float r = 0.3f;
			float a = earthen ? CornerArcade : 0;
			List<Vector2> points = new List<Vector2> { new(-0.5f, 0.05f), new(-0.5f, 0.5f - a), new(0.5f - r, 0.5f - a) };
			if (earthen)
			{
				points.Add(new Vector2(0.5f - r, 0.5f));
			}
			for (int i = 0; i <= 6; i++)
			{
				float angle = Mathf.PI / 2 * (1 - i / 6f);
				points.Add(new Vector2(0.5f - r + r * Mathf.Cos(angle), 0.5f - r + r * Mathf.Sin(angle)));
			}

			if (earthen)
			{
				points.Add(new Vector2(0.5f - a, 0.5f - r));
			}
			points.Add(new Vector2(0.5f - a, -0.5f));
			points.Add(new Vector2(0.05f, -0.5f));
			points.Add(new Vector2(0.05f, 0.05f));
			return string.Join("; ", points.Select(p => F(p.x * sign) + ",0," + F(p.y)));
		}

		// ---- the parts, each a graph built at the origin standing on y = 0 (fronts facing +z)

		/// The rammed-earth ground floor: walls of earth up a footprint, capped, on the stucco slot; a terracotta
		/// tiled band standing proud just under the white slab that will sit on top
		private static void EarthStorey(GraphBuilder b)
		{
			Inputs(b, ("Footprint", null), ("Height", Storey), ("Color", Cob));
			GraphBuilder.NodeRef walls = b.Node("Building/Prism").FromInput("Footprint", "Outline").FromInput("Height", "Height").FromInput("Color", "Wall Color").FromInput("Color", "Top Color")
				.Label("Earth walls");
			GraphBuilder.NodeRef band = b.Node("Building/Prism").FromInput("Footprint", "Outline").From(M(b, "Subtract", "Height", 0.6f), "Value", "Bottom").Set("Height", 0.28f).Set("Inset", -0.08f)
				.Set("Wall Color", Terracotta).Set("Top Color", Terracotta).Set("Bottom Color", Terracotta).Label("Tiled band");
			b.Output(Join(b, Slot(b, walls, "Mesh", StuccoSlot), band));
		}

		/// An arched timber door (2.72 m to the crown, for the 1.8 m astronaut with room) in a squared earth surround
		/// standing 5 cm proud of the wall at z = 0, a stone step before it
		private static void ArchedDoor(GraphBuilder b)
		{
			Inputs(b, ("Color", Cob));
			GraphBuilder.NodeRef surround = Slot(b, Paint(b, Box(b, new Vector3(2.1f, 3.3f, 0.3f), new Vector3(0, 1.65f, -0.1f), Cob), "Geometry", "Color"), "Geometry", StuccoSlot);
			GraphBuilder.NodeRef frame = Paint(b, Thin(b, b.Node("Curve/Fill Curve").From(Text(b, Arch(0.74f, 2.84f, 0.06f), true), "Curve", "Curve")), "Geometry", DarkTimber).Label("Door frame");
			GraphBuilder.NodeRef door = Paint(b, Thin(b, b.Node("Curve/Fill Curve").From(Text(b, Arch(0.62f, 2.72f, 0.08f), true), "Curve", "Curve")), "Geometry", DoorWood).Label("Arched door");
			GraphBuilder.NodeRef step = Box(b, new Vector3(1.7f, 0.4f, 0.6f), new Vector3(0, -0.12f, 0.3f), FieldStone);
			b.Output(Join(b, surround, frame, door, step));
		}

		/// A flat filled outline given a centimetre of depth along its normal, its back the outline flipped: a closed solid
		private static GraphBuilder.NodeRef Thin(GraphBuilder b, GraphBuilder.NodeRef fill) =>
			Join(b, b.Node("Mesh/Extrude Faces").From(fill, "Mesh", "Mesh").Set("Offset Scale", 0.01f), b.Node("Mesh/Flip Faces").From(fill, "Mesh", "Mesh"));

		/// A timber-framed glass front, Width wide, its glass Height tall from Sill, on a timber riser: mullions
		/// between Bays, a transom, a sill board and a head beam; its back at z = 0
		private static void Shopfront(GraphBuilder b)
		{
			Inputs(b, ("Width", 3f), ("Height", 2.6f), ("Sill", 0.45f), ("Bays", 3));
			GraphBuilder.NodeRef middle = M(b, "Add", "Sill", M(b, "Multiply", "Height", 0.5f));
			GraphBuilder.NodeRef riser = Box(b, Vec(b, "Width", "Sill", 0.12f), Vec(b, 0f, M(b, "Multiply", "Sill", 0.5f), 0.06f), Timber);
			GraphBuilder.NodeRef glass = Box(b, Vec(b, "Width", "Height", 0.04f), Vec(b, 0f, middle, 0.06f), Glass).Label("Glass");
			GraphBuilder.NodeRef sill = Box(b, Vec(b, M(b, "Add", "Width", 0.2f), 0.08f, 0.26f), Vec(b, 0f, "Sill", 0.13f), DarkTimber);
			GraphBuilder.NodeRef head = Box(b, Vec(b, M(b, "Add", "Width", 0.2f), 0.18f, 0.18f), Vec(b, 0f, M(b, "Add", M(b, "Add", "Sill", "Height"), 0.09f), 0.09f), DarkTimber);
			GraphBuilder.NodeRef transom = Box(b, Vec(b, "Width", 0.08f, 0.12f), Vec(b, 0f, M(b, "Add", "Sill", M(b, "Multiply", "Height", 0.72f)), 0.08f), DarkTimber);
			GraphBuilder.NodeRef halfWidth = M(b, "Multiply", "Width", 0.5f);
			GraphBuilder.NodeRef line = b.Node("Curve/Curve Line").From(Vec(b, M(b, "Multiply", halfWidth, -1f), 0f, 0f), "Vector", "Start").From(Vec(b, halfWidth, 0f, 0f), "Vector", "End");
			GraphBuilder.NodeRef spots = b.Node("Curve/Curve to Points").From(line, "Curve", "Curve").From(M(b, "Add", "Bays", 1f), "Value", "Count");
			GraphBuilder.NodeRef mullions = Realize(b, spots, Box(b, Vec(b, 0.1f, "Height", 0.14f), Vec(b, 0f, middle, 0.08f), DarkTimber)).Label("Mullions");
			b.Output(Join(b, riser, glass, sill, head, transom, mullions));
		}

		/// A striped canvas awning, hung from the origin (on the wall) and sloping 20 degrees down over 1.5 m:
		/// stripes in pairs, canvas and Color, as many as fit Width, a valance along its front, a timber rail
		private static void Awning(GraphBuilder b)
		{
			Inputs(b, ("Width", 3f), ("Color", Terracotta));
			GraphBuilder.NodeRef pairs = b.Node("Utility/Float to Integer").Setting("Mode", "Floor").From(M(b, "Maximum", M(b, "Divide", "Width", 0.5f), 1f), "Value", "Float").Label("Stripe pairs");
			GraphBuilder.NodeRef reach = M(b, "Multiply", M(b, "Subtract", V.Of(pairs, "Integer"), 1f), 0.25f);
			GraphBuilder.NodeRef line = b.Node("Curve/Curve Line").From(Vec(b, M(b, "Multiply", reach, -1f), 0f, 0f), "Vector", "Start").From(Vec(b, reach, 0f, 0f), "Vector", "End");
			GraphBuilder.NodeRef spots = b.Node("Curve/Curve to Points").From(line, "Curve", "Curve").From(pairs, "Integer", "Count");
			Vector3 tilt = new Vector3(20, 0, 0);
			float drop = 0.75f * Mathf.Sin(20 * Mathf.Deg2Rad);
			float out1 = 0.75f * Mathf.Cos(20 * Mathf.Deg2Rad);
			GraphBuilder.NodeRef pair = Join(b, Box(b, new Vector3(0.248f, 0.04f, 1.5f), new Vector3(-0.125f, -drop, out1), Canvas, tilt),
				Paint(b, Box(b, new Vector3(0.248f, 0.04f, 1.5f), new Vector3(0.125f, -drop, out1), Canvas, tilt), "Geometry", "Color"));
			GraphBuilder.NodeRef stripes = Realize(b, spots, pair).Label("Stripes");
			GraphBuilder.NodeRef width = M(b, "Multiply", V.Of(pairs, "Integer"), 0.5f);
			GraphBuilder.NodeRef valance = Paint(b, Box(b, Vec(b, width, 0.24f, 0.03f), new Vector3(0, -2 * drop - 0.1f, 2 * out1), Canvas), "Geometry", "Color");
			GraphBuilder.NodeRef rail = Box(b, Vec(b, M(b, "Add", width, 0.1f), 0.1f, 0.1f), new Vector3(0, 0, 0.05f), DarkTimber);
			b.Output(Join(b, stripes, valance, rail));
		}

		/// An arcade along x, Length long in Bays, its face at z = 0 and Depth deep back to the wall: earth piers,
		/// arches springing at Spring (a unit spandrel, its arch cut out, filled, given thickness and scaled to the
		/// bay), the ceiling under the white slab at Height. All on the stucco slot.
		private static void Arcade(GraphBuilder b)
		{
			Inputs(b, ("Length", 12f), ("Bays", 3), ("Height", Storey), ("Spring", 2.4f), ("Depth", 2.4f), ("Color", Cob));
			GraphBuilder.NodeRef bay = M(b, "Divide", "Length", "Bays").Label("Bay");
			GraphBuilder.NodeRef rise = M(b, "Subtract", "Height", "Spring");
			GraphBuilder.NodeRef halfLength = M(b, "Multiply", "Length", 0.5f);

			GraphBuilder.NodeRef outline = b.Node("Curve/Fill Curve").From(Text(b, Spandrel(), true), "Curve", "Curve");
			GraphBuilder.NodeRef solid = Join(b, b.Node("Mesh/Extrude Faces").From(outline, "Mesh", "Mesh").Set("Offset Scale", 0.5f), b.Node("Mesh/Flip Faces").From(outline, "Mesh", "Mesh"));
			GraphBuilder.NodeRef spandrel = b.Node("Geometry/Transform").From(solid, "Geometry", "Geometry").From(Vec(b, M(b, "Multiply", bay, 0.999f), rise, 1f), "Vector", "Scale")
				.From(Vec(b, 0f, "Spring", -0.5f), "Vector", "Translation").Label("Arch, sized to the bay");
			GraphBuilder.NodeRef inner = M(b, "Subtract", halfLength, M(b, "Multiply", bay, 0.5f));
			GraphBuilder.NodeRef middles = b.Node("Curve/Curve to Points").From(Line(b, M(b, "Multiply", inner, -1f), inner), "Curve", "Curve").FromInput("Bays", "Count");
			GraphBuilder.NodeRef arches = Realize(b, middles, spandrel).Label("Arches");
			// The piers reach half way up the arch, so its springing is buried in them
			GraphBuilder.NodeRef pierHeight = M(b, "Add", "Spring", M(b, "Multiply", rise, 0.5f));
			GraphBuilder.NodeRef ends = b.Node("Curve/Curve to Points").From(Line(b, M(b, "Multiply", halfLength, -1f), halfLength), "Curve", "Curve").From(M(b, "Add", "Bays", 1f), "Value", "Count");
			GraphBuilder.NodeRef piers = Realize(b, ends, Box(b, Vec(b, 0.6f, pierHeight, 0.5f), Vec(b, 0f, M(b, "Multiply", pierHeight, 0.5f), -0.25f), Cob)).Label("Piers");
			GraphBuilder.NodeRef ceiling = Box(b, Vec(b, M(b, "Add", "Length", 0.3f), 0.3f, "Depth"), Vec(b, 0f, M(b, "Subtract", "Height", 0.15f), M(b, "Multiply", "Depth", -0.5f)), Cob).Label("Ceiling");
			b.Output(Slot(b, Paint(b, Join(b, arches, piers, ceiling), "Geometry", "Color"), "Geometry", StuccoSlot));
		}

		/// A timber balcony off a wall at z = 0, Width wide and Depth deep, its deck's top at y = 0: balusters,
		/// rails, two brackets under it
		private static void TimberBalcony(GraphBuilder b)
		{
			Inputs(b, ("Width", 3f), ("Depth", 1.2f));
			GraphBuilder.NodeRef halfWidth = M(b, "Multiply", "Width", 0.5f);
			GraphBuilder.NodeRef edge = M(b, "Subtract", "Depth", 0.05f);
			List<GraphBuilder.NodeRef> parts = new List<GraphBuilder.NodeRef>
			{
				Box(b, Vec(b, "Width", 0.14f, "Depth"), Vec(b, 0f, -0.07f, M(b, "Multiply", "Depth", 0.5f)), Timber).Label("Deck"),
				Box(b, Vec(b, M(b, "Add", "Width", 0.1f), 0.08f, 0.1f), Vec(b, 0f, 1.0f, edge), DarkTimber).Label("Top rail"),
				Box(b, Vec(b, "Width", 0.06f, 0.06f), Vec(b, 0f, 0.45f, edge), DarkTimber),
			};
			foreach (float s in new[] { -1f, 1f })
			{
				GraphBuilder.NodeRef x = M(b, "Multiply", M(b, "Subtract", halfWidth, 0.05f), s);
				parts.Add(Box(b, Vec(b, 0.1f, 0.08f, "Depth"), Vec(b, x, 1.0f, M(b, "Multiply", "Depth", 0.5f)), DarkTimber));
				parts.Add(Box(b, Vec(b, 0.08f, 1.0f, 0.08f), Vec(b, x, 0.5f, M(b, "Multiply", "Depth", 0.5f)), DarkTimber));
				parts.Add(Box(b, Vec(b, 0.09f, 0.09f, M(b, "Multiply", "Depth", 1.2f)), Vec(b, M(b, "Multiply", M(b, "Subtract", halfWidth, 0.4f), s), -0.45f, M(b, "Multiply", "Depth", 0.45f)),
					DarkTimber, new Vector3(-32, 0, 0)));
			}

			GraphBuilder.NodeRef count = b.Node("Utility/Float to Integer").Setting("Mode", "Round").From(M(b, "Add", M(b, "Divide", "Width", 0.4f), 1f), "Value", "Float");
			GraphBuilder.NodeRef spots = b.Node("Curve/Curve to Points").From(Line(b, M(b, "Multiply", halfWidth, -1f), halfWidth), "Curve", "Curve").From(count, "Integer", "Count");
			parts.Add(Realize(b, spots, Box(b, Vec(b, 0.05f, 1.0f, 0.05f), Vec(b, 0f, 0.5f, edge), Timber)).Label("Balusters"));
			b.Output(Join(b, parts.ToArray()));
		}

		/// A terracotta window box (or planter), Width long, standing on y = 0 against z = 0: greens and flowers in it
		private static void WindowBox(GraphBuilder b)
		{
			Inputs(b, ("Width", 1.6f));
			GraphBuilder.NodeRef box = Box(b, Vec(b, "Width", 0.28f, 0.32f), new Vector3(0, 0.14f, 0.16f), Terracotta).Label("Terracotta box");
			GraphBuilder.NodeRef greens = Blob(b, new Vector3(0, 0.34f, 0.16f), Vec(b, M(b, "Multiply", "Width", 0.95f), 0.28f, 0.34f), Vine);
			List<GraphBuilder.NodeRef> flowers = new List<GraphBuilder.NodeRef> { greens };
			foreach ((float x, Color c) in new[] { (-0.3f, new Color(0.86f, 0.28f, 0.30f)), (0f, new Color(0.95f, 0.78f, 0.30f)), (0.3f, new Color(0.88f, 0.50f, 0.70f)) })
			{
				flowers.Add(Blob(b, Vec(b, M(b, "Multiply", "Width", x), 0.46f, 0.2f), new Vector3(0.16f, 0.12f, 0.16f), c));
			}
			b.Output(Join(b, box, Slot(b, Join(b, flowers.ToArray()), "Geometry", PlantSlot)));
		}

		/// A planted roof on a roof outline (Floors' Roof, at its height): a green tray sunk in the parapet, shrubs
		/// round it on the plants slot
		private static void TownRoof(GraphBuilder b)
		{
			Inputs(b, ("Roof", null), ("Seed", 0));
			GraphBuilder.NodeRef tray = b.Node("Building/Prism").FromInput("Roof", "Outline").Set("Inset", 0.35f).Set("Bottom", -0.15f).Set("Height", 0.3f).Set("Wall Color", White)
				.Set("Top Color", Garden).Label("Planted tray");
			GraphBuilder.NodeRef spots = b.Node("Building/Plant Rim").FromInput("Roof", "Outline").Set("Inset", 1.2f).Set("Spacing", 2.6f).Set("Height", 0.15f).FromInput("Seed", "Seed");
			GraphBuilder.NodeRef size = M(b, "Multiply Add", V.Of(b.Node("Input/Named Attribute").Set("Name", "size"), "Attribute"), 0.35f, 0.65f);
			GraphBuilder.NodeRef light = b.Node("Input/Random Value").Setting("Type", "Bool").FromInput("Seed", "Seed");
			GraphBuilder.NodeRef split = b.Node("Geometry/Separate Geometry").Setting("Domain", "Point").From(spots, "Plants", "Geometry").From(light, "Value", "Selection");
			GraphBuilder.NodeRef Shrubs(string port, Color colour) => b.Node("Point/Instance on Points").From(split, port, "Points")
				.From(Prim(b, Ico(b, 0.6f, 0), new Vector3(0, 0.3f, 0), colour, new Vector3(1, 0.8f, 1)), "Geometry", "Instance").From(Vec(b, size, size, size), "Vector", "Scale")
				.From(b.Node("Input/Vector"), "Value", "Rotation");
			GraphBuilder.NodeRef shrubs = b.Node("Point/Realize Instances").From(Join(b, Shrubs("Selection", Vine), Shrubs("Inverted", VineLight)), "Geometry", "Geometry").Label("Roof shrubs");
			b.Output(Join(b, tray, Slot(b, shrubs, "Geometry", PlantSlot)));
		}

		/// A timber pergola for the square and the roof terraces: six posts, two beams, rafters across, vines over the
		/// top and up two posts (on the plants slot)
		private static void SquarePergola(GraphBuilder b)
		{
			b.Parameter("Width", ValueKind.Float, 6f, 2, 10, hasRange: true).Parameter("Depth", ValueKind.Float, 6f, 2, 10, hasRange: true)
				.Parameter("Height", ValueKind.Float, 2.8f, 2.2f, 4, hasRange: true).Parameter("Seed", ValueKind.Int, 0);
			GraphBuilder.NodeRef halfH = M(b, "Multiply", "Height", 0.5f);
			List<GraphBuilder.NodeRef> timber = new List<GraphBuilder.NodeRef>();
			foreach (float sx in new[] { -0.5f, 0f, 0.5f })
			{
				foreach (float sz in new[] { -0.5f, 0.5f })
				{
					timber.Add(Box(b, Vec(b, 0.18f, "Height", 0.18f), Vec(b, M(b, "Multiply", M(b, "Subtract", "Width", 0.2f), sx), halfH, M(b, "Multiply", M(b, "Subtract", "Depth", 0.2f), sz)), Timber));
				}
			}

			foreach (float sz in new[] { -0.5f, 0.5f })
			{
				timber.Add(Box(b, Vec(b, M(b, "Add", "Width", 0.4f), 0.22f, 0.14f), Vec(b, 0f, M(b, "Add", "Height", 0.11f), M(b, "Multiply", M(b, "Subtract", "Depth", 0.2f), sz)), Timber));
			}
			GraphBuilder.NodeRef halfW = M(b, "Multiply", M(b, "Subtract", "Width", 0.2f), 0.5f);
			GraphBuilder.NodeRef rafterCount = b.Node("Utility/Float to Integer").Setting("Mode", "Round").From(M(b, "Add", M(b, "Divide", "Width", 0.85f), 1f), "Value", "Float");
			GraphBuilder.NodeRef rafterSpots = b.Node("Curve/Curve to Points").From(Line(b, M(b, "Multiply", halfW, -1f), halfW), "Curve", "Curve").From(rafterCount, "Integer", "Count");
			timber.Add(Realize(b, rafterSpots, Box(b, Vec(b, 0.09f, 0.14f, M(b, "Add", "Depth", 0.3f)), Vec(b, 0f, M(b, "Add", "Height", 0.29f), 0f), Timber)).Label("Rafters"));

			// Vines along two lines over the rafters, sized at random, and two climbing the front posts
			GraphBuilder.NodeRef vineY = M(b, "Add", "Height", 0.42f);
			List<GraphBuilder.NodeRef> lines = new List<GraphBuilder.NodeRef>();
			foreach (float sz in new[] { -0.25f, 0.25f })
			{
				GraphBuilder.NodeRef z = M(b, "Multiply", "Depth", sz);
				lines.Add(b.Node("Curve/Curve Line").From(Vec(b, M(b, "Multiply", halfW, -0.78f), vineY, z), "Vector", "Start").From(Vec(b, M(b, "Multiply", halfW, 0.78f), vineY, z), "Vector", "End"));
			}

			GraphBuilder.NodeRef vineSpots = b.Node("Curve/Curve to Points").Setting("Mode", "Length").Set("Length", 0.85f).From(Join(b, lines.ToArray()), "Geometry", "Curve");
			GraphBuilder.NodeRef size = b.Node("Input/Random Value").Setting("Type", "Vector").Set("Min Vector", new Vector3(1.0f, 0.55f, 0.9f)).Set("Max Vector", new Vector3(1.5f, 0.8f, 1.4f))
				.FromInput("Seed", "Seed");
			GraphBuilder.NodeRef light = b.Node("Input/Random Value").Setting("Type", "Bool").FromInput("Seed", "Seed");
			GraphBuilder.NodeRef split = b.Node("Geometry/Separate Geometry").Setting("Domain", "Point").From(vineSpots, "Points", "Geometry").From(light, "Value", "Selection");
			GraphBuilder.NodeRef Vines(string port, Color colour) => b.Node("Point/Instance on Points").From(split, port, "Points")
				.From(Prim(b, Ico(b, 0.5f, 0), Vector3.zero, colour), "Geometry", "Instance").From(size, "Value", "Scale").From(b.Node("Input/Vector"), "Value", "Rotation");
			GraphBuilder.NodeRef over = b.Node("Point/Realize Instances").From(Join(b, Vines("Selection", Vine), Vines("Inverted", VineLight)), "Geometry", "Geometry").Label("Vines over the top");
			List<GraphBuilder.NodeRef> climbers = new List<GraphBuilder.NodeRef> { over };
			foreach (float sx in new[] { -0.5f, 0.5f })
			{
				climbers.Add(Blob(b, Vec(b, M(b, "Multiply", M(b, "Subtract", "Width", 0.2f), sx), M(b, "Multiply", "Height", 0.5f), M(b, "Multiply", M(b, "Subtract", "Depth", 0.2f), 0.5f)),
					Vec(b, 0.4f, M(b, "Multiply", "Height", 0.95f), 0.4f), Vine));
			}
			b.Output(Join(b, Join(b, timber.ToArray()), Slot(b, Join(b, climbers.ToArray()), "Geometry", PlantSlot)));
		}

		/// The town hall's bell tower, Height to its cornice: a white-rendered shaft (stucco slot) with a clock face on
		/// its front and back, a cornice, an open belfry of four single arches with the bell inside, a cap, and the
		/// village's perforated wind tower on top as its lantern, brass orb and all
		private static void BellTower(GraphBuilder b)
		{
			Inputs(b, ("Height", 13f), ("Width", 4.2f), ("Color", Render));
			GraphBuilder.NodeRef outline = b.Node("Building/Footprint").Setting("Shape", "Rounded Rect").FromInput("Width", "Width").FromInput("Width", "Depth").Set("Corner Radius", 0.5f);
			GraphBuilder.NodeRef shaft = Slot(b, b.Node("Building/Prism").From(outline, "Curve", "Outline").FromInput("Height", "Height").FromInput("Color", "Wall Color").FromInput("Color", "Top Color"), "Mesh", StuccoSlot)
				.Label("Shaft");
			GraphBuilder.NodeRef cornice = b.Node("Building/Prism").Setting("Style", "Bullnose").From(outline, "Curve", "Outline").FromInput("Height", "Bottom").Set("Height", 0.4f).Set("Proud", 0.25f)
				.Label("Cornice");
			GraphBuilder.NodeRef belfryBase = M(b, "Add", "Height", 0.4f);
			GraphBuilder.NodeRef halfW = M(b, "Multiply", "Width", 0.5f);
			List<GraphBuilder.NodeRef> parts = new List<GraphBuilder.NodeRef> { shaft, cornice };
			foreach (float turn in new[] { 0f, 90f, 180f, 270f })
			{
				Vector3 q = Quaternion.Euler(0, turn, 0) * Vector3.forward;
				GraphBuilder.NodeRef arch = Group(b, _arcade).FromInput("Width", "Length").Set("Bays", 1).Set("Height", 3f).Set("Spring", 1.5f).Set("Depth", 0.5f).FromInput("Color", "Color");
				parts.Add(PlaceTurned(b, arch, Vec(b, M(b, "Multiply", halfW, q.x), belfryBase, M(b, "Multiply", halfW, q.z)), new Vector3(0, turn, 0)));
			}

			parts[2].Label("Belfry");
			GraphBuilder.NodeRef capBase = M(b, "Add", belfryBase, 3f);
			parts.Add(b.Node("Building/Prism").Setting("Style", "Bullnose").From(outline, "Curve", "Outline").From(capBase, "Value", "Bottom").Set("Height", 0.45f).Set("Proud", 0.3f)
				.Label("Cap"));
			parts.Add(Prim(b, Cone(b, 8, 0.75f, 0.95f), Vec(b, 0f, M(b, "Add", belfryBase, 1.8f), 0f), Brass).Label("Bell"));
			parts.Add(Place(b, Group(b, _windTower).Set("Height", 2.6f).From(M(b, "Multiply", "Width", 0.3f), "Value", "Radius").FromInput("Color", "Color"),
				Vec(b, 0f, M(b, "Add", capBase, 0.4f), 0f)).Label("Lantern"));
			// Clock faces, front and back, a little under the cornice
			GraphBuilder.NodeRef clockY = M(b, "Subtract", "Height", 1.6f);
			foreach (float s in new[] { -1f, 1f })
			{
				Vector3 turn = new Vector3(90, s > 0 ? 0 : 180, 0);
				GraphBuilder.NodeRef z = M(b, "Multiply", halfW, s);
				parts.Add(Prim(b, Cyl(b, 16, 1.05f, 0.06f), Vec(b, 0f, clockY, M(b, "Add", z, 0.02f * s)), Brass, null, turn));
				parts.Add(Prim(b, Cyl(b, 16, 0.92f, 0.06f), Vec(b, 0f, clockY, M(b, "Add", z, 0.05f * s)), ClockFace, null, turn).Label("Clock face"));
				parts.Add(Box(b, new Vector3(0.08f, 0.75f, 0.03f), Vec(b, 0f, M(b, "Add", clockY, 0.3f), M(b, "Add", z, 0.1f * s)), DarkTimber));
				parts.Add(Box(b, new Vector3(0.5f, 0.07f, 0.03f), Vec(b, 0.2f * s, clockY, M(b, "Add", z, 0.1f * s)), DarkTimber));
			}

			b.Output(Join(b, parts.ToArray()));
		}

		/// A market stall (3 x 2 m, front +z): a timber table with four crates of produce, two crates stacked behind,
		/// a sail stretched over it on four posts sloping down to the front; the seed picks the produce and sail colours
		private static void MarketStall(GraphBuilder b)
		{
			b.Parameter("Seed", ValueKind.Int, 0);
			List<GraphBuilder.NodeRef> parts = new List<GraphBuilder.NodeRef>
			{
				Box(b, new Vector3(2.6f, 0.08f, 1.0f), new Vector3(0, 0.86f, 0.25f), Timber).Label("Table"),
			};
			foreach (float x in new[] { -1.2f, 1.2f })
			{
				foreach (float z in new[] { -0.15f, 0.65f })
				{
					parts.Add(Box(b, new Vector3(0.08f, 0.82f, 0.08f), new Vector3(x, 0.41f, z), Timber));
				}
			}

			// Crates: one Ico ball per spot, two rows of four, each crate's produce one of two colours by the seed
			List<GraphBuilder.NodeRef> produce = new List<GraphBuilder.NodeRef>();
			GraphBuilder.NodeRef row = b.Node("Curve/Curve to Points").Set("Count", 4).From(Join(b,
				b.Node("Curve/Curve Line").Set("Start", new Vector3(-0.2f, 0, -0.08f)).Set("End", new Vector3(0.2f, 0, -0.08f)),
				b.Node("Curve/Curve Line").Set("Start", new Vector3(-0.2f, 0, 0.08f)).Set("End", new Vector3(0.2f, 0, 0.08f))), "Geometry", "Curve");
			for (int i = 0; i < 4; i++)
			{
				float x = -0.93f + 0.62f * i;
				parts.Add(Box(b, new Vector3(0.56f, 0.22f, 0.4f), new Vector3(x, 1.01f, 0.35f), CrateWood));
				GraphBuilder.NodeRef colour = b.Node("Utility/Switch").Setting("Type", "Color").From(Chance(b, 10 + i, 0.5f), "Value", "Switch").Set("False", Produce[i]).Set("True", Produce[(i + 3) % 6]);
				GraphBuilder.NodeRef ball = b.Node("Mesh/Set Color").From(Prim(b, Ico(b, 0.085f, 0), new Vector3(x, 1.15f, 0.35f), Produce[i]), "Geometry", "Geometry").From(colour, "Output", "Color");
				produce.Add(Realize(b, row, ball));
			}

			foreach (float y in new[] { 0.15f, 0.45f })
			{
				parts.Add(Box(b, new Vector3(0.6f, 0.28f, 0.42f), new Vector3(-0.9f, y, -0.6f), Timber));
			}
			// The sail: back posts 2.5 m, front 2.2 m, a canvas sheet between them
			foreach ((float z, float h) in new[] { (-0.9f, 2.5f), (0.9f, 2.2f) })
			{
				foreach (float x in new[] { -1.4f, 1.4f })
				{
					parts.Add(Box(b, new Vector3(0.07f, h, 0.07f), new Vector3(x, h / 2, z), DarkTimber));
				}
			}

			GraphBuilder.NodeRef sailColour = b.Node("Utility/Switch").Setting("Type", "Color").From(Chance(b, 20, 0.5f), "Value", "Switch").Set("False", Canvas).Set("True", new Color(0.80f, 0.50f, 0.36f));
			parts.Add(b.Node("Mesh/Set Color").From(Box(b, new Vector3(3.0f, 0.03f, 1.95f), new Vector3(0, 2.36f, 0), Canvas, new Vector3(9.5f, 0, 0)), "Geometry", "Geometry")
				.From(sailColour, "Output", "Color").Label("Sail"));
			b.Output(Join(b, Join(b, parts.ToArray()), Slot(b, Join(b, produce.ToArray()), "Geometry", PlantSlot)));
		}

		/// The arch spandrel in a unit bay (x -0.5 to 0.5, y 0 to 1, at z = 0): the square with an arch cut from its
		/// foot (half span 0.5, rise 0.8), anticlockwise from +z so its fill faces the front
		private static string Spandrel()
		{
			List<Vector2> points = new List<Vector2> { new(0.5f, 1), new(-0.5f, 1), new(-0.5f, 0) };
			const int steps = 8;
			for (int i = 1; i < steps; i++)
			{
				float a = Mathf.PI * (1 - i / (float)steps);
				points.Add(new Vector2(0.5f * Mathf.Cos(a), 0.8f * Mathf.Sin(a)));
			}

			points.Add(new Vector2(0.5f, 0));
			return string.Join("; ", points.Select(p => F(p.x) + "," + F(p.y) + ",0"));
		}

		/// An arched outline in XY at depth z, centred on x = 0, standing from y = 0: jambs and a round head,
		/// anticlockwise seen from +z so its fill faces +z
		private static string Arch(float halfWidth, float height, float z, int steps = 6)
		{
			float spring = height - halfWidth;
			List<Vector3> points = new List<Vector3> { new(-halfWidth, 0, z), new(halfWidth, 0, z) };
			for (int i = 0; i <= steps; i++)
			{
				float a = Mathf.PI * i / steps;
				points.Add(new Vector3(Mathf.Cos(a) * halfWidth, spring + Mathf.Sin(a) * halfWidth, z));
			}

			return string.Join("; ", points.Select(p => F(p.x) + "," + F(p.y) + "," + F(p.z)));
		}

		private static string F(float v) => v.ToString("0.####", CultureInfo.InvariantCulture);

		// ---- building blocks

		/// The plot a body is given, as a frame: Centre, Rotation, Width, Depth
		private static GraphBuilder.NodeRef Frame(GraphBuilder b)
		{
			b.Parameter("Region", ValueKind.Geometry, null).Parameter("Seed", ValueKind.Int, 0).Parameter("Paths", ValueKind.Geometry, null);
			return b.Node("Building/Plot Frame").FromInput("Region", "Plot").FromInput("Paths", "Face Towards").Label("The plot, facing its path");
		}

		/// Stands a building built at the origin on its plot: Foundation under its footprint (set on the plot), the
		/// building lifted to Foundation's base and set on the plot, facing its path
		private static void Finish(GraphBuilder b, GraphBuilder.NodeRef frame, GraphBuilder.NodeRef local, GraphBuilder.NodeRef footprint, float margin, string port = "Geometry")
		{
			GraphBuilder.NodeRef placed = b.Node("Geometry/Transform").From(footprint, port, "Geometry").From(frame, "Centre", "Translation").From(frame, "Rotation", "Rotation");
			GraphBuilder.NodeRef foundation = b.Node("Building/Foundation").Set("Margin", margin).Set("Color", FieldStone).From(placed, "Geometry", "Footprint").Label("Foundation");
			GraphBuilder.NodeRef centre = b.Node("Utility/Separate XYZ").From(frame, "Centre", "Vector");
			GraphBuilder.NodeRef lift = M(b, "Subtract", V.Of(foundation, "Base Height"), V.Of(centre, "Y")).Label("Ground height");
			GraphBuilder.NodeRef raised = b.Node("Geometry/Transform").From(local, "Geometry", "Geometry").From(Vec(b, 0f, lift, 0f), "Vector", "Translation");
			GraphBuilder.NodeRef onPlot = b.Node("Geometry/Transform").From(raised, "Geometry", "Geometry").From(frame, "Centre", "Translation").From(frame, "Rotation", "Rotation").Label("On the plot");
			b.Output(Grounded(b, Join(b, foundation, onPlot)));
		}

		/// The finished building with its leftovers set on the ground: every piece the Foundation doesn't carry (posts,
		/// steps, beds, shrubs) reaches down to the ground under it (Settle on Ground, Reach Down)
		private static GraphBuilder.NodeRef Grounded(GraphBuilder b, GraphBuilder.NodeRef building) =>
			b.Node("Building/Settle on Ground").Setting("Mode", "Reach Down").From(building, "Geometry", "Geometry").Label("Down to the ground");

		/// The city's white floors (Floors: slab rims, spandrels, glass set in, alpha 0) from a base height
		private static GraphBuilder.NodeRef WhiteFloors(GraphBuilder b, GraphBuilder.NodeRef footprint, string port, V floors, float baseHeight) =>
			floors.To(b.Node("Building/Floors").From(footprint, port, "Footprint").Set("Base Height", baseHeight).Set("Glass Color", Glass).Set("Slab Color", White).Set("Spandrel", WhiteSpandrel).Set("Window Width", WindowWidth).Set("Pier Width", PierWidth).Set("Head", WindowHead), "Floors")
				.Label("White floors");

		private static GraphBuilder.NodeRef WhiteFloors(GraphBuilder b, GraphBuilder.NodeRef footprint, string port, int floors, float baseHeight) =>
			b.Node("Building/Floors").From(footprint, port, "Footprint").Set("Floors", floors).Set("Base Height", baseHeight).Set("Glass Color", Glass).Set("Slab Color", White).Set("Spandrel", WhiteSpandrel).Set("Window Width", WindowWidth).Set("Pier Width", PierWidth).Set("Head", WindowHead)
				.Label("White floors");

		/// The top white floor's sill (where a window box hangs, its top at the glass's foot): the earth storey, the
		/// floors below, the 0.5 m slab and the spandrel, less the box's 0.28 m
		private static GraphBuilder.NodeRef SillOf(GraphBuilder b, V uppers) => M(b, "Add", M(b, "Multiply", M(b, "Subtract", uppers, 1f), Storey), Storey + 0.5f + WhiteSpandrel - 0.28f);

		/// A count of Size-wide pieces in a length, at least one, odd (so a middle one sits on the centre line)
		private static GraphBuilder.NodeRef OddCount(GraphBuilder b, V length, float size)
		{
			GraphBuilder.NodeRef half = b.Node("Utility/Float to Integer").Setting("Mode", "Round").From(M(b, "Maximum", M(b, "Multiply", M(b, "Subtract", M(b, "Divide", length, size), 1f), 0.5f), 0f), "Value", "Float");
			return b.Node("Utility/Float to Integer").Setting("Mode", "Round").From(M(b, "Add", M(b, "Multiply", V.Of(half, "Integer"), 2f), 1f), "Value", "Float");
		}

		/// How many Size-wide pieces fit a length, at least one
		private static GraphBuilder.NodeRef Count(GraphBuilder b, V length, float size) =>
			b.Node("Utility/Float to Integer").Setting("Mode", "Round").From(M(b, "Maximum", M(b, "Divide", length, size), 1f), "Value", "Float");

		/// A curved band's width that keeps it on its plot (HomesGraphs.BandWidth: its ends lean out with its curve)
		private static GraphBuilder.NodeRef BandWidth(GraphBuilder b, GraphBuilder.NodeRef frame, V depth, V sag)
		{
			GraphBuilder.NodeRef lean = M(b, "Divide", M(b, "Multiply", depth, sag), M(b, "Multiply", M(b, "Subtract", V.Of(frame, "Width"), 2f), 0.5f));
			return M(b, "Subtract", M(b, "Subtract", V.Of(frame, "Width"), 2f), M(b, "Multiply", lean, 2f));
		}

		/// An earth colour between the village's cob and its lighter cob
		private static GraphBuilder.NodeRef EarthColour(GraphBuilder b, GraphBuilder.NodeRef t) =>
			b.Node("Utility/Mix").Setting("Type", "Color").Set("A", Cob).Set("B", CobLight).From(t, "Value", "Factor").Label("Earth colour");

		/// An awning colour from the seed: terracotta, olive or ochre
		private static GraphBuilder.NodeRef AwningColour(GraphBuilder b)
		{
			GraphBuilder.NodeRef warm = b.Node("Utility/Switch").Setting("Type", "Color").From(Chance(b, 21, 0.5f), "Value", "Switch").Set("False", Terracotta).Set("True", Ochre);
			return b.Node("Utility/Switch").Setting("Type", "Color").From(Chance(b, 22, 0.35f), "Value", "Switch").From(warm, "Output", "False").Set("True", Olive).Label("Awning colour");
		}

		private static GraphBuilder.NodeRef Footprint(GraphBuilder b, string shape, V w, V d) =>
			d.To(w.To(b.Node("Building/Footprint").Setting("Shape", shape), "Width"), "Depth");

		/// Geometry moved by a Combine XYZ
		private static GraphBuilder.NodeRef Move(GraphBuilder b, GraphBuilder.NodeRef part, GraphBuilder.NodeRef at, string port = "Geometry") =>
			b.Node("Geometry/Transform").From(part, port, "Geometry").From(at, "Vector", "Translation");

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

		/// Declares a part graph's inputs: (name, default), the kind from the default (null: Geometry)
		private static void Inputs(GraphBuilder b, params (string name, object value)[] inputs)
		{
			foreach ((string name, object value) in inputs)
			{
				ValueKind kind = value switch { null => ValueKind.Geometry, int => ValueKind.Int, float => ValueKind.Float, Color => ValueKind.Color, _ => ValueKind.Float };
				b.Parameter(name, kind, value);
			}
		}

		private static GraphBuilder.NodeRef Group(GraphBuilder b, GeometryGraph graph) => b.Node("Group/Node Group").Set("Graph", graph).Label(graph.name);

		private static GraphBuilder.NodeRef Text(GraphBuilder b, string points, bool cyclic = false) =>
			b.Node("Curve/Curve From Points").Setting("Cyclic", cyclic).Set("Points", points);

		/// A straight line along x from a to c, at the origin's height
		private static GraphBuilder.NodeRef Line(GraphBuilder b, V a, V c) =>
			b.Node("Curve/Curve Line").From(Vec(b, a, 0f, 0f), "Vector", "Start").From(Vec(b, c, 0f, 0f), "Vector", "End");

		/// A part copied onto points (Instance on Points, turned by nothing), realised
		private static GraphBuilder.NodeRef Realize(GraphBuilder b, GraphBuilder.NodeRef points, GraphBuilder.NodeRef part) =>
			b.Node("Point/Realize Instances").From(b.Node("Point/Instance on Points").From(points, "Points", "Points").From(part, "Geometry", "Instance")
				.From(b.Node("Input/Vector"), "Value", "Rotation"), "Instances", "Geometry");

		private static GraphBuilder.NodeRef Slot(GraphBuilder b, GraphBuilder.NodeRef mesh, string port, int slot) =>
			b.Node("Mesh/Set Material").From(mesh, port, "Geometry").Set("Material Index", slot);

		private static GraphBuilder.NodeRef Paint(GraphBuilder b, GraphBuilder.NodeRef mesh, string port, object colour)
		{
			GraphBuilder.NodeRef paint = b.Node("Mesh/Set Color").From(mesh, port, "Geometry");
			return colour is Color c ? paint.Set("Color", c) : paint.FromInput((string)colour, "Color");
		}

		private static GraphBuilder.NodeRef M(GraphBuilder b, string op, V a, V c) =>
			c.To(a.To(b.Node("Utility/Math").Setting("Operation", op), "A"), "B");

		private static GraphBuilder.NodeRef M(GraphBuilder b, string op, V a, V c, V e) =>
			e.To(c.To(a.To(b.Node("Utility/Math").Setting("Operation", op), "A"), "B"), "C");

		private static GraphBuilder.NodeRef Vec(GraphBuilder b, V x, V y, V z) =>
			z.To(y.To(x.To(b.Node("Utility/Combine XYZ"), "X"), "Y"), "Z");

		/// A random number from the plot's seed; salt picks which (wired from an Integer node)
		private static GraphBuilder.NodeRef Rnd(GraphBuilder b, int salt, float min, float max, string type = "Float") =>
			b.Node("Input/Random Value").Setting("Type", type).Set("Min", min).Set("Max", max)
				.From(b.Node("Input/Integer").Set("Value", salt), "Value", "ID").FromInput("Seed", "Seed");

		private static GraphBuilder.NodeRef Chance(GraphBuilder b, int salt, float probability) =>
			b.Node("Input/Random Value").Setting("Type", "Bool").Set("Probability", probability)
				.From(b.Node("Input/Integer").Set("Value", salt), "Value", "ID").FromInput("Seed", "Seed");

		/// -1 or 1 from the seed
		private static GraphBuilder.NodeRef Sign(GraphBuilder b, int salt) =>
			b.Node("Utility/Switch").From(Chance(b, salt, 0.5f), "Value", "Switch").Set("False", -1f).Set("True", 1f);

		/// Kept on a chance from the seed (salt picks which), else nothing
		private static GraphBuilder.NodeRef Maybe(GraphBuilder b, GraphBuilder.NodeRef part, int salt, float probability) =>
			b.Node("Utility/Switch").Setting("Type", "Geometry").From(Chance(b, salt, probability), "Value", "Switch").From(part, "Geometry", "True");

		/// One part or the other on a chance from the seed
		private static GraphBuilder.NodeRef Either(GraphBuilder b, int salt, float probability, GraphBuilder.NodeRef yes, GraphBuilder.NodeRef no) =>
			b.Node("Utility/Switch").Setting("Type", "Geometry").From(Chance(b, salt, probability), "Value", "Switch").From(yes, "Geometry", "True").From(no, "Geometry", "False");

		/// A Node Group's geometry moved to a place
		private static GraphBuilder.NodeRef Place(GraphBuilder b, GraphBuilder.NodeRef group, GraphBuilder.NodeRef at) =>
			b.Node("Geometry/Transform").From(group, "Geometry", "Geometry").From(at, "Vector", "Translation").Label(group.Data.label);

		/// A Node Group's geometry turned (a Vector3 or a Combine XYZ, degrees) and moved to a place
		private static GraphBuilder.NodeRef PlaceTurned(GraphBuilder b, GraphBuilder.NodeRef group, GraphBuilder.NodeRef at, object rotation)
		{
			GraphBuilder.NodeRef moved = Place(b, group, at);
			return rotation is GraphBuilder.NodeRef r ? moved.From(r, "Vector", "Rotation") : moved.Set("Rotation", (Vector3)rotation);
		}

		private static GraphBuilder.NodeRef Cyl(GraphBuilder b, int sides, float radius, float depth) =>
			b.Node("Mesh/Cylinder").Set("Vertices", sides).Set("Radius", radius).Set("Depth", depth);

		private static GraphBuilder.NodeRef Cone(GraphBuilder b, int sides, float radius, float depth) =>
			b.Node("Mesh/Cone").Set("Vertices", sides).Set("Radius Bottom", radius).Set("Radius Top", 0f).Set("Depth", depth);

		private static GraphBuilder.NodeRef Ico(GraphBuilder b, float radius, int subdivisions) =>
			b.Node("Mesh/Ico Sphere").Set("Radius", radius).Set("Subdivisions", subdivisions);

		/// A mesh moved (to a Vector3 or a Combine XYZ), scaled (a Vector3 or a Combine XYZ) and turned (a Vector3),
		/// painted
		private static GraphBuilder.NodeRef Prim(GraphBuilder b, GraphBuilder.NodeRef mesh, object at, Color colour, object scale = null, object rotation = null)
		{
			GraphBuilder.NodeRef moved = b.Node("Geometry/Transform").From(mesh, "Mesh", "Geometry");
			if (scale is GraphBuilder.NodeRef s)
			{
				moved.From(s, "Vector", "Scale");
			}
			else
			{
				moved.Set("Scale", scale is Vector3 v3 ? v3 : Vector3.one);
			}
			if (at is GraphBuilder.NodeRef n)
			{
				moved.From(n, "Vector", "Translation");
			}
			else
			{
				moved.Set("Translation", (Vector3)at);
			}
			moved.Set("Rotation", rotation is Vector3 v ? v : Vector3.zero);
			return b.Node("Mesh/Set Color").From(moved, "Geometry", "Geometry").Set("Color", colour);
		}

		/// A box of a size (a Vector3 or a Combine XYZ) centred at a place, turned
		private static GraphBuilder.NodeRef Box(GraphBuilder b, object size, object at, Color colour, object rotation = null)
		{
			GraphBuilder.NodeRef cube = b.Node("Mesh/Cube");
			if (size is GraphBuilder.NodeRef n)
			{
				cube.From(n, "Vector", "Size");
			}
			else
			{
				cube.Set("Size", (Vector3)size);
			}
			return Prim(b, cube, at, colour, null, rotation);
		}

		/// A leafy blob (an icosahedron squashed by scale)
		private static GraphBuilder.NodeRef Blob(GraphBuilder b, object at, object scale, Color colour) => Prim(b, Ico(b, 0.5f, 0), at, colour, scale);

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
				NodeData data = parts[i].Data;
				string port = data.type == "Utility/Switch" ? "Output" : NodeRegistry.Create(data.type, data).Outputs.Find(p => p.Kind == ValueKind.Geometry).Name;
				join.From(parts[i], port, "Geometry " + (i + 1));
			}

			return join;
		}

		private static GeometryGraph Save(string name, System.Action<GraphBuilder> build) => CityGraphs.Make(Folder, name, build, _save);

		// ---- the contact sheet

		/// Far from everything else (the other lineups stand at 20-26 km)
		private static readonly Vector3 Far = new(0, 0, 28000);

		/// Renders every building and prop for seeds 1 and 2, each on its plot facing a path along its front, from a
		/// three-quarter view in front, in a temporary scene with its own sun, camera and a ground collider for
		/// Foundation, with the landscape's materials (plants on slot 1, earth on slot 2); four tiles across in Plots'
		/// order. Run it from an editor job (several seconds).
		public static string RenderSheet(string path, int tileWidth = 640, int tileHeight = 440)
		{
			Dictionary<string, GeometryGraph> graphs = CreateAll(save: false);
			List<string> names = Plots.Keys.ToList();
			List<Material> materials = new List<Material>
			{
				null,
				AssetDatabase.LoadAssetAtPath<Material>("Assets/GeometryNodes/Landscape/Terrain/Landscape Plants.mat"),
				AssetDatabase.LoadAssetAtPath<Material>("Assets/GeometryNodes/Landscape/Terrain/Landscape Earth.mat"),
			};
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
				sun.transform.rotation = Quaternion.Euler(40, 30, 0);

				Mesh ground = new Mesh { name = "Sheet ground" };
				meshes.Add(ground);
				Color grass = new Color(0.46f, 0.60f, 0.30f);
				const float g = 300;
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
				cam.farClipPlane = 1000;
				cam.scene = scene;
				RenderTexture rt = new RenderTexture(tileWidth, tileHeight, 24);
				cam.targetTexture = rt;
				const int across = 4;
				int tiles = names.Count * 2;
				int rows = (tiles + across - 1) / across;
				Texture2D sheet = new Texture2D(tileWidth * across, tileHeight * rows, TextureFormat.RGB24, false);
				int i = 0;
				foreach (string name in names)
				{
					Vector2 size = Plots[name];
					bool building = Buildings.Contains(name);
					for (int seed = 1; seed <= 2; seed++, i++)
					{
						Dictionary<string, object> parameters = building
							? new Dictionary<string, object>
							{
								["Region"] = VillageGraphs.Plot(Far, size.x, size.y), ["Seed"] = seed,
								["Paths"] = VillageGraphs.PathLine(Far + new Vector3(-80, 0, -size.y / 2 - 1.5f), Far + new Vector3(80, 0, -size.y / 2 - 1.5f)),
							}
							: new Dictionary<string, object> { ["Seed"] = seed };
						GeometryOutput output = GeometryOutput.From(graphs[name].Evaluate(parameters, Matrix4x4.identity));
						foreach (GeometryOutput.MeshPart part in output.Meshes)
						{
							meshes.Add(part.Mesh);
						}
						GameObject holder = Make(name + " " + seed);
						// Props are built at the origin facing +z: turned to face the camera like the buildings
						if (!building)
						{
							holder.transform.position = Far;
							holder.transform.rotation = Quaternion.Euler(0, 180, 0);
						}

						output.Build(holder.transform, materials, colliders: false);
						Renderer[] renderers = holder.GetComponentsInChildren<Renderer>();
						Bounds bounds = renderers.Length > 0 ? renderers[0].bounds : new Bounds(Far, Vector3.one);
						foreach (Renderer r in renderers)
						{
							bounds.Encapsulate(r.bounds);
						}
						float reach = bounds.extents.magnitude * 2.6f;
						cam.transform.position = bounds.center + new Vector3(0.55f, 0.42f, -1f).normalized * reach;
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
