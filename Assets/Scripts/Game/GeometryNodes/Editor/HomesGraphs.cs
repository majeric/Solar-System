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
	/// The town grammar's homes, blocks, towers and farm buildings as graphs (Fair Weather's TownGrammar.Homes,
	/// Towers and Country for art direction, rebuilt from nodes), each a For Each Region body for the landscape:
	/// inputs Region, Seed and Paths, built at the origin facing +Z, stood on the ground under it by Foundation and set
	/// on its plot by Plot Frame, facing the nearest path. Repeated parts are graphs of their own: the units of a
	/// terrace row, a mid-rise's levels, a disc tower's discs and a glass tower's tiers are bodies run by For Each
	/// Region and Repeat; the three tower crowns and the roof shrub are assets the buildings load. Saved to
	/// Assets/GeometryNodes/Buildings/Homes.
	public static class HomesGraphs
	{
		public const string Folder = "Assets/GeometryNodes/Buildings/Homes";

		// Fair Weather's palette (TownGrammar.cs); glass has alpha 0 so the shaders leave it clean and glossy
		public static readonly Color White = new(0.97f, 0.97f, 0.96f);
		public static readonly Color WarmWhite = new(0.95f, 0.92f, 0.86f);
		public static readonly Color Glass = new(0.20f, 0.42f, 0.68f, 0);
		public static readonly Color DarkGlass = new(0.14f, 0.28f, 0.46f, 0);
		public static readonly Color DoorGlass = new(0.13f, 0.27f, 0.45f, 0);
		public static readonly Color LightGlass = new(0.38f, 0.62f, 0.86f, 0);
		public static readonly Color Railing = new(0.45f, 0.86f, 0.95f, 0);
		public static readonly Color Accent = new(0.30f, 0.80f, 0.90f);
		public static readonly Color Garden = new(0.40f, 0.63f, 0.29f);
		public static readonly Color Wood = new(0.56f, 0.41f, 0.28f);
		public static readonly Color Stone = new(0.64f, 0.62f, 0.58f);
		public static readonly Color Dark = new(0.20f, 0.21f, 0.23f);
		public static readonly Color Shrub = new(0.34f, 0.50f, 0.24f);

		/// The grammar's floor height (m), and a level's height standing on the last one's 0.5 m roof rim
		private const float FloorHeight = FloorsNode.FloorHeight;

		/// The plot each building wants (width along the path x depth), for the landscape and the tests
		public static readonly Dictionary<string, Vector2> PlotSizes = new()
		{
			["Terrace Row"] = new Vector2(32, 16),
			["Mid-Rise"] = new Vector2(44, 34),
			["Disc Tower"] = new Vector2(30, 30),
			["Glass Tower"] = new Vector2(30, 24),
			["Farmhouse"] = new Vector2(24, 16),
			["Barn"] = new Vector2(22, 16),
			["Shed"] = new Vector2(10, 8),
			["Summit Hut"] = new Vector2(10, 9),
			["Silo"] = new Vector2(10, 10),
			["Greenhouse"] = new Vector2(24, 12),
		};

		private static GeometryGraph _shrub, _tree, _crownDisc, _crownPlanted, _crownRings;

		[MenuItem("Tools/Geometry Nodes/Create Homes Graphs")]
		private static void Menu() => CreateAll();

		/// False while CreateAll builds in memory only (a render sheet must not rewrite the saved assets)
		private static bool _save = true;

		/// Makes (or remakes, keeping their asset ids) the shared parts and every building; returns them by name. Save
		/// false builds them in memory only.
		public static Dictionary<string, GeometryGraph> CreateAll(bool save = true)
		{
			_save = save;
			if (save)
			{
				Directory.CreateDirectory(Folder);
			}
			Dictionary<string, GeometryGraph> all = new Dictionary<string, GeometryGraph>();
			_shrub = all["Roof Shrub"] = Save("Roof Shrub", RoofShrub);
			// The crowns' trees are the tree species' graphs (TreeGraphs); a shrub stands in if they haven't been made
			_tree = AssetDatabase.LoadAssetAtPath<GeometryGraph>(global::GeometryNodes.GraphFolders.Resolve("Assets/GeometryNodes/Trees/Oak.asset"));
			_crownDisc = all["Crown Disc"] = Save("Crown Disc", b => Crown(b, "Disc"));
			_crownPlanted = all["Crown Planted"] = Save("Crown Planted", b => Crown(b, "Planted"));
			_crownRings = all["Crown Rings"] = Save("Crown Rings", b => Crown(b, "Rings"));
			all["Terrace Row"] = Save("Terrace Row", TerraceRow);
			all["Mid-Rise"] = Save("Mid-Rise", MidRise);
			all["Disc Tower"] = Save("Disc Tower", DiscTower);
			all["Glass Tower"] = Save("Glass Tower", GlassTower);
			all["Farmhouse"] = Save("Farmhouse", Farmhouse);
			all["Barn"] = Save("Barn", b => VaultedShed(b, 20, 12, 2.5f, 4.0f, White, LightGlass, Garden));
			all["Shed"] = Save("Shed", b => VaultedShed(b, 6, 4, 1.2f, 1.6f, Wood, Wood));
			all["Summit Hut"] = Save("Summit Hut", b => VaultedShed(b, 6, 5, 1.4f, 1.8f, Stone, LightGlass));
			all["Silo"] = Save("Silo", Silo);
			all["Greenhouse"] = Save("Greenhouse", Greenhouse);
			if (save)
			{
				AssetDatabase.SaveAssets();
			}
			return all;
		}

		public static GeometryGraph Load(string name) => AssetDatabase.LoadAssetAtPath<GeometryGraph>(global::GeometryNodes.GraphFolders.Resolve($"{Folder}/{name}.asset"));

		// ---- homes

		/// TownGrammar.TerraceRow: a curved band of houses (Row Units cuts it), each house a run of Terrace House
		/// (For Each Region) with its own floors (2-4) and tint, white fins standing at the joins
		private static void TerraceRow(GraphBuilder b)
		{
			GraphBuilder.NodeRef frame = Frame(b);
			GraphBuilder.NodeRef sag = Rnd(b, 1, 1.5f, 4f).Label("Sag");
			// Room in front for the doors (their canopies reach 1.8 m out)
			GraphBuilder.NodeRef d = M(b, "Minimum", M(b, "Subtract", M(b, "Subtract", V.Of(frame, "Depth"), 4f), sag), Rnd(b, 2, 9f, 11f)).Label("Row depth");
			GraphBuilder.NodeRef w = BandWidth(b, frame, d, sag).Label("Row width");
			GraphBuilder.NodeRef units = b.Node("Utility/Float to Integer").Setting("Mode", "Round")
				.From(M(b, "Maximum", M(b, "Divide", w, Rnd(b, 3, 5.5f, 7.5f)), 2f), "Value", "Float").Label("Houses");
			GraphBuilder.NodeRef band = Footprint(b, "Band", w, d).From(sag, "Value", "Sag").Set("Resolution", 48).Label("The row's band");
			(GraphBuilder.NodeRef foundation, GraphBuilder.NodeRef lift) = Stand(b, frame, band, "Curve", 0.4f);
			GraphBuilder.NodeRef row = b.Node("Building/Row Units").From(w, "Value", "Width").From(d, "Value", "Depth").From(sag, "Value", "Sag")
				.From(units, "Integer", "Units").FromInput("Seed", "Seed").From(lift, "Value", "Base Height").Label("Cut into houses");
			GraphBuilder.NodeRef houses = b.Node("Group/For Each Region").Setting("Name Each Run", false).Set("Graph", TerraceHouse())
				.From(row, "Units", "Regions").FromInput("Seed", "Row Seed").From(lift, "Value", "Base").Label("Each house");
			GraphBuilder.NodeRef fins = b.Node("Geometry/Transform").From(row, "Fins", "Geometry").Label("Fins at the joins");
			b.Output(Grounded(b, Join(b, foundation, OnPlot(b, frame, Join(b, houses, fins)))));
		}

		/// For Each Region's body for Terrace Row: one house on its slice of the band, its floors from the slice's
		/// "floors", a tint between white and warm white, a roof garden with shrubs round it, a door in the middle
		/// of its front
		private static GeometryGraph TerraceHouse()
		{
			GraphBuilder b = GraphBuilder.New("Terrace House");
			b.Graph.hideFlags = HideFlags.DontSave;
			b.Parameter("Region", ValueKind.Geometry, null).Parameter("Region Index", ValueKind.Int, 0).Parameter("Row Seed", ValueKind.Int, 0)
				.Parameter("Base", ValueKind.Float, 0f);
			GraphBuilder.NodeRef HouseRnd(int salt, float min, float max) =>
				b.Node("Input/Random Value").Set("Min", min).Set("Max", max)
					.From(b.Node("Utility/Math").Setting("Operation", "Multiply Add").FromInput("Region Index", "A").Set("B", 31f).Set("C", (float)salt), "Value", "ID")
					.FromInput("Row Seed", "Seed");

			GraphBuilder.NodeRef floors = b.Node("Utility/Attribute Statistic").Setting("Domain", "Face").FromInput("Region", "Geometry")
				.From(b.Node("Input/Named Attribute").Setting("Type", "Int").Set("Name", "floors"), "Attribute", "Attribute").Label("This house's floors");
			GraphBuilder.NodeRef tint = Tint(b, HouseRnd(1, 0, 0.8f));
			GraphBuilder.NodeRef house = b.Node("Building/Floors").FromInput("Region", "Footprint").From(floors, "Max", "Floors").FromInput("Base", "Base Height")
				.Set("Slab Depth", 0.45f).Set("Proud", 0.25f).Set("Spandrel", 0.6f).From(tint, "Result", "Slab Color").Set("Glass Color", Glass).Label("Floors");
			GraphBuilder.NodeRef garden = b.Node("Building/Roof Garden").From(house, "Roof", "Roof").From(tint, "Result", "Color").Label("Roof garden");
			GraphBuilder.NodeRef spots = b.Node("Building/Plant Rim").From(house, "Roof", "Outline").Set("Inset", 1.2f).Set("Spacing", 4.5f).Set("Height", 0.25f)
				.FromInput("Region Index", "Seed").Label("Shrubs round the roof");
			GraphBuilder.NodeRef box = b.Node("Geometry/Bounding Box").FromInput("Region", "Geometry");
			GraphBuilder.NodeRef width = M(b, "Subtract", V.Of(b.Node("Utility/Separate XYZ").From(box, "Max", "Vector"), "X"), V.Of(b.Node("Utility/Separate XYZ").From(box, "Min", "Vector"), "X"));
			GraphBuilder.NodeRef door = b.Node("Building/Doors").Setting("Mode", "Along Front").FromInput("Region", "Footprint").FromInput("Base", "Base Height")
				.From(width, "Value", "Spacing").Set("Width", 1.2f).Set("Height", 2.5f).Set("Glass Color", DoorGlass).Label("Front door");
			b.Output(Join(b, house, garden, door, Shrubs(b, spots, "Plants")));
			return b.Graph;
		}

		/// TownGrammar.CurvedBlock (the city's mid-rise): a curved band of four to six levels, each set back from the
		/// one below so every level opens onto a planted terrace strip along its front (Repeat runs Mid-Rise Level);
		/// shop fronts below, a roof garden with a hedge and a planted rim on top, doors every 12 m
		private static void MidRise(GraphBuilder b)
		{
			GraphBuilder.NodeRef frame = Frame(b);
			GraphBuilder.NodeRef levels = Rnd(b, 1, 4, 6, "Int").Label("Levels");
			GraphBuilder.NodeRef sag = Rnd(b, 2, 3f, 6f).Label("Sag");
			GraphBuilder.NodeRef setback = Rnd(b, 3, 2.4f, 3.2f).Label("Setback");
			// The levels' setbacks take depth: the ground level is as deep as what's left, 7 to 14 m
			GraphBuilder.NodeRef spare = M(b, "Multiply", M(b, "Subtract", V.Of(levels, "Value"), 1f), M(b, "Subtract", setback, 0.2f)).Label("Depth the setbacks take");
			GraphBuilder.NodeRef d = M(b, "Maximum", M(b, "Minimum", M(b, "Subtract", M(b, "Subtract", M(b, "Subtract", V.Of(frame, "Depth"), 4.5f), sag), spare), 14f), 7f)
				.Label("Block depth");
			GraphBuilder.NodeRef w = BandWidth(b, frame, d, sag).Label("Block width");
			GraphBuilder.NodeRef shift = M(b, "Multiply", spare, 0.5f);
			GraphBuilder.NodeRef ground = b.Node("Geometry/Transform").From(Footprint(b, "Band", w, d).From(sag, "Value", "Sag").Set("Resolution", 48), "Curve", "Geometry")
				.From(Vec(b, 0f, 0f, shift), "Vector", "Translation").Label("Ground level, forward");
			(GraphBuilder.NodeRef foundation, GraphBuilder.NodeRef lift) = Stand(b, frame, ground, "Geometry", 0.4f);
			GraphBuilder.NodeRef block = b.Node("Group/Repeat").Set("Graph", MidRiseLevel()).From(levels, "Value", "Iterations").From(levels, "Value", "Levels")
				.From(w, "Value", "Width").From(d, "Value", "Depth").From(sag, "Value", "Sag").From(setback, "Value", "Setback").From(shift, "Value", "Shift")
				.From(lift, "Value", "Base").From(Tint(b, Rnd(b, 4, 0, 1)), "Result", "Tint").FromInput("Seed", "Seed").Label("Stack the levels");
			GraphBuilder.NodeRef doors = b.Node("Building/Doors").Setting("Mode", "Along Front").Set("Spacing", 12f).Set("Width", 3f).Set("Glass Color", DoorGlass)
				.From(ground, "Geometry", "Footprint").From(lift, "Value", "Base Height").Label("Shop doors every 12 m");
			b.Output(Grounded(b, Join(b, foundation, OnPlot(b, frame, Join(b, block, doors)))));
		}

		/// Repeat's body for Mid-Rise: level Iteration, 5% shorter, 0.4 m shallower and Setback further back than
		/// the last, standing on its roof rim (4 m a level); shop glass on the ground level; a garden on its roof,
		/// shrubs along the terrace's front, or round the whole roof on the top level
		private static GeometryGraph MidRiseLevel()
		{
			GraphBuilder b = GraphBuilder.New("Mid-Rise Level");
			b.Graph.hideFlags = HideFlags.DontSave;
			b.Parameter("Geometry", ValueKind.Geometry, null).Parameter("Iteration", ValueKind.Int, 0).Parameter("Levels", ValueKind.Int, 5)
				.Parameter("Width", ValueKind.Float, 40f).Parameter("Depth", ValueKind.Float, 12f).Parameter("Sag", ValueKind.Float, 4f)
				.Parameter("Setback", ValueKind.Float, 2.6f).Parameter("Shift", ValueKind.Float, 0f).Parameter("Base", ValueKind.Float, 0f)
				.Parameter("Tint", ValueKind.Color, White).Parameter("Seed", ValueKind.Int, 0);
			GraphBuilder.NodeRef lw = M(b, "Multiply", "Width", M(b, "Multiply Add", "Iteration", -0.05f, 1f));
			GraphBuilder.NodeRef ld = M(b, "Multiply Add", "Iteration", -0.4f, "Depth");
			GraphBuilder.NodeRef z = M(b, "Multiply Add", "Iteration", M(b, "Multiply", "Setback", -1f), "Shift");
			GraphBuilder.NodeRef band = b.Node("Geometry/Transform").From(Footprint(b, "Band", lw, ld).FromInput("Sag", "Sag").Set("Resolution", 48), "Curve", "Geometry")
				.From(Vec(b, 0f, 0f, z), "Vector", "Translation").Label("This level, set back");
			GraphBuilder.NodeRef shop = b.Node("Utility/Compare").Setting("Operation", "Equal").FromInput("Iteration", "A").Set("B", 0f).Label("Shops below");
			GraphBuilder.NodeRef top = b.Node("Utility/Compare").Setting("Operation", "Equal").FromInput("Iteration", "A").From(M(b, "Subtract", "Levels", 1f), "Value", "B").Label("Top level?");
			GraphBuilder.NodeRef floors = b.Node("Building/Floors").Set("Floors", 1).From(band, "Geometry", "Footprint").From(M(b, "Multiply Add", "Iteration", FloorHeight + 0.5f, "Base"), "Value", "Base Height")
				.From(b.Node("Utility/Switch").From(shop, "Result", "Switch").Set("False", 0.4f).Set("True", 0.6f), "Output", "Proud")
				.From(b.Node("Utility/Switch").From(shop, "Result", "Switch").Set("False", 0.5f).Set("True", 0.2f), "Output", "Spandrel")
				.FromInput("Tint", "Slab Color").Set("Glass Color", Glass).Label("The level's floor");
			GraphBuilder.NodeRef garden = b.Node("Building/Roof Garden").From(floors, "Roof", "Roof").FromInput("Tint", "Color").Label("Terrace (the top's roof garden, its hedge)");
			GraphBuilder.NodeRef front = b.Node("Building/Plant Rim").Setting("Side", "Front").From(floors, "Roof", "Outline").Set("Inset", 0.8f).Set("Spacing", 6f)
				.Set("Height", 0.25f).Set("Big Share", 0.5f).FromInput("Iteration", "Seed").Label("Terrace front planting");
			GraphBuilder.NodeRef rim = b.Node("Building/Plant Rim").From(floors, "Roof", "Outline").Set("Inset", 0.9f).Set("Spacing", 5.5f).Set("Height", 0.25f)
				.FromInput("Iteration", "Seed").Label("Planted rim on top");
			GraphBuilder.NodeRef spots = b.Node("Utility/Switch").Setting("Type", "Geometry").From(top, "Result", "Switch").From(front, "Plants", "False").From(rim, "Plants", "True");
			b.Output(Join(b, b.Input, floors, garden, Shrubs(b, spots, "Output")));
			return b.Graph;
		}

		/// TownGrammar.Villa as a farmhouse (always two floors): a superellipse ground floor (a white base, glass, a
		/// planted slab), an upper volume (a capsule or a softer superellipse) turned and shifted over a planted
		/// terrace, a planted rim round its roof; a covered terrace (a white disc on two posts) off one side
		private static void Farmhouse(GraphBuilder b)
		{
			GraphBuilder.NodeRef frame = Frame(b);
			GraphBuilder.NodeRef w = M(b, "Minimum", M(b, "Subtract", V.Of(frame, "Width"), 10f), 15f).Label("House width");
			GraphBuilder.NodeRef d = M(b, "Minimum", M(b, "Subtract", V.Of(frame, "Depth"), 4f), 10f).Label("House depth");
			GraphBuilder.NodeRef lower = Footprint(b, "Superellipse", w, d).Set("Resolution", 24).From(Rnd(b, 1, 2.3f, 3.6f), "Value", "Exponent").Label("Ground floor");
			(GraphBuilder.NodeRef foundation, GraphBuilder.NodeRef lift) = Stand(b, frame, lower, "Curve", 0.4f);
			GraphBuilder.NodeRef tint = Tint(b, Rnd(b, 2, 0, 1));
			List<GraphBuilder.NodeRef> parts = new List<GraphBuilder.NodeRef>
			{
				Prism(b, lower, "Curve", lift, 0f, 0.9f, tint, inset: 0.1f).Label("White base"),
				Prism(b, lower, "Curve", lift, 0.9f, 1.7f, Glass, inset: 0.25f).Label("Ground floor glass"),
				Prism(b, lower, "Curve", lift, 2.6f, 0.9f, tint, top: Garden).Label("Planted slab"),
			};

			// The upper volume, turned up to 28 degrees and shifted back
			GraphBuilder.NodeRef turn = Rnd(b, 3, -28, 28);
			GraphBuilder.NodeRef capsule = b.Node("Building/Footprint").Setting("Shape", "Capsule").From(M(b, "Multiply", w, Rnd(b, 4, 0.7f, 0.95f)), "Value", "Width")
				.From(M(b, "Multiply", d, Rnd(b, 5, 0.55f, 0.75f)), "Value", "Depth").From(turn, "Value", "Rotation");
			GraphBuilder.NodeRef soft = b.Node("Building/Footprint").Setting("Shape", "Superellipse").Set("Resolution", 22).From(M(b, "Multiply", w, Rnd(b, 6, 0.65f, 0.9f)), "Value", "Width")
				.From(M(b, "Multiply", d, Rnd(b, 7, 0.6f, 0.8f)), "Value", "Depth").From(Rnd(b, 8, 2.2f, 3f), "Value", "Exponent").From(turn, "Value", "Rotation");
			GraphBuilder.NodeRef shape = b.Node("Utility/Switch").Setting("Type", "Geometry").From(Chance(b, 9, 0.5f), "Value", "Switch").From(soft, "Curve", "False").From(capsule, "Curve", "True");
			GraphBuilder.NodeRef shift = Vec(b, M(b, "Multiply", w, Rnd(b, 10, -0.15f, 0.15f)), 0f, M(b, "Multiply", d, Rnd(b, 11, -0.17f, 0.05f)));
			GraphBuilder.NodeRef upper = b.Node("Geometry/Transform").From(shape, "Output", "Geometry").From(shift, "Vector", "Translation").Label("Upper floor, turned");
			parts.Add(Prism(b, upper, "Geometry", lift, FloorHeight, 0.4f, tint, bottom2: tint, top: tint).Label("Upper slab"));
			parts.Add(Prism(b, upper, "Geometry", lift, FloorHeight + 0.4f, 0.7f, tint, inset: 0.3f).Set("Cap Top", false).Label("Upper spandrel"));
			parts.Add(Prism(b, upper, "Geometry", lift, FloorHeight + 1.1f, 2.0f, Glass, inset: 0.3f).Set("Cap Bottom", false).Label("Upper glass"));
			parts.Add(Prism(b, upper, "Geometry", lift, 2 * FloorHeight - 0.4f, 0.4f, tint, top: Garden).Label("Planted roof"));

			// The terrace on the ground floor's roof, its plants kept clear of the upper floor
			GraphBuilder.NodeRef lowerRoof = b.Node("Geometry/Transform").From(lower, "Curve", "Geometry").From(Vec(b, 0f, M(b, "Add", lift, FloorHeight), 0f), "Vector", "Translation");
			GraphBuilder.NodeRef terrace = b.Node("Building/Roof Garden").Setting("Style", "Terrace").From(lowerRoof, "Geometry", "Roof").From(tint, "Result", "Color")
				.Set("Railing Color", Railing).Set("Spacing", 5f).FromInput("Seed", "Seed").Label("Terrace");
			GraphBuilder.NodeRef clear = b.Node("Region/Footprint Exclusion").From(terrace, "Plants", "Geometry").Set("Margin", 1.5f)
				.From(b.Node("Curve/Fill Curve").From(upper, "Geometry", "Curve"), "Mesh", "Footprint").Label("Clear of the upper floor");
			GraphBuilder.NodeRef rim = b.Node("Building/Plant Rim").From(upper, "Geometry", "Outline").Set("Inset", 0.8f).Set("Spacing", 3.5f).Set("Big Share", 0.2f)
				.From(M(b, "Add", lift, 2 * FloorHeight), "Value", "Height").FromInput("Seed", "Seed").Label("Planted rim");
			parts.Add(terrace);
			parts.Add(Shrubs(b, clear, "Geometry"));
			parts.Add(Shrubs(b, rim, "Plants"));

			// The covered terrace: a thin white disc on two slender posts, 1.5 m off one side
			GraphBuilder.NodeRef side = b.Node("Utility/Switch").From(Chance(b, 12, 0.5f), "Value", "Switch").Set("False", -1f).Set("True", 1f).Label("Canopy side");
			GraphBuilder.NodeRef cx = M(b, "Multiply", M(b, "Multiply Add", w, 0.5f, 1.5f), V.Of(side, "Output"));
			GraphBuilder.NodeRef cz = M(b, "Multiply", d, 0.15f);
			GraphBuilder.NodeRef disc = b.Node("Geometry/Transform").From(Footprint(b, "Superellipse", 6.4f, 5.2f).Set("Exponent", 2f).Set("Resolution", 16), "Curve", "Geometry")
				.From(Vec(b, cx, 0f, cz), "Vector", "Translation");
			parts.Add(Prism(b, disc, "Geometry", lift, FloorHeight - 0.45f, 0.25f, tint, bottom2: tint, top: tint).Label("Canopy"));
			GraphBuilder.NodeRef postX = M(b, "Add", cx, M(b, "Multiply", V.Of(side, "Output"), 2.2f));
			GraphBuilder.NodeRef postY = M(b, "Add", lift, (FloorHeight - 0.45f) / 2);
			foreach (float dz in new[] { -1.5f, 1.5f })
			{
				GraphBuilder.NodeRef post = b.Node("Mesh/Cylinder").Set("Vertices", 6).Set("Radius", 0.08f).Set("Depth", FloorHeight - 0.45f);
				parts.Add(b.Node("Mesh/Set Color").From(Prim(b, post, Vec(b, postX, postY, M(b, "Add", cz, dz)), White), "Geometry", "Geometry").From(tint, "Result", "Color").Label("Post"));
			}

			parts.Add(b.Node("Building/Doors").From(lower, "Curve", "Footprint").From(lift, "Value", "Base Height").Set("Glass Color", DoorGlass).Label("Front door"));
			b.Output(Grounded(b, Join(b, foundation, OnPlot(b, frame, Join(b, parts.ToArray())))));
		}

		// ---- towers

		/// TownGrammar.DiscTower: a stack of broad white discs with thick bullnose rims, the glass set deep between
		/// them; the discs swell and narrow up the tower (a sine over its height, tapering), every third disc a
		/// planted rim; a top rim and the planted crown. Each disc is a run of Disc (Repeat).
		private static void DiscTower(GraphBuilder b)
		{
			GraphBuilder.NodeRef frame = Frame(b);
			// The widest disc (0.98) plus its rim (up to 1.8 m proud) fits the plot, with room in front for the door's
			// vestibule
			GraphBuilder.NodeRef w = M(b, "Subtract", V.Of(frame, "Width"), 4.4f).Label("Tower width");
			GraphBuilder.NodeRef d = M(b, "Subtract", V.Of(frame, "Depth"), 8f).Label("Tower depth");
			GraphBuilder.NodeRef exponent = Rnd(b, 1, 2f, 2.4f).Label("Roundness");
			GraphBuilder.NodeRef waves = Rnd(b, 2, 0.8f, 1.8f).Label("Swell waves");
			GraphBuilder.NodeRef phase = Rnd(b, 3, 0, 2 * Mathf.PI).Label("Swell phase");
			GraphBuilder.NodeRef bulge = Rnd(b, 4, 0.08f, 0.16f).Label("Swell");
			GraphBuilder.NodeRef taper = Rnd(b, 5, 0.15f, 0.3f).Label("Taper");
			GraphBuilder.NodeRef rim = Rnd(b, 6, 1.3f, 1.7f).Label("Rim thickness");
			GraphBuilder.NodeRef proud = Rnd(b, 7, 1.0f, 1.8f).Label("Rim reach");
			GraphBuilder.NodeRef discs = Rnd(b, 8, 9, 16, "Int").Label("Discs");
			GraphBuilder.NodeRef tint = Tint(b, Rnd(b, 9, 0, 1));
			GraphBuilder.NodeRef core = Footprint(b, "Superellipse", M(b, "Multiply", w, 0.8f), M(b, "Multiply", d, 0.8f)).Set("Resolution", 32).From(exponent, "Value", "Exponent").Label("Core");
			(GraphBuilder.NodeRef foundation, GraphBuilder.NodeRef lift) = Stand(b, frame, core, "Curve", 0.6f);
			GraphBuilder.NodeRef stack = b.Node("Group/Repeat").Set("Graph", Disc()).From(discs, "Value", "Iterations").From(discs, "Value", "Discs")
				.From(w, "Value", "Width").From(d, "Value", "Depth").From(exponent, "Value", "Exponent").From(waves, "Value", "Waves").From(phase, "Value", "Phase")
				.From(bulge, "Value", "Bulge").From(taper, "Value", "Taper").From(rim, "Value", "Rim").From(proud, "Value", "Proud").From(lift, "Value", "Base")
				.From(tint, "Result", "Tint").Label("Stack the discs");

			// On top: a last rim and the planted crown, on the top disc's outline
			GraphBuilder.NodeRef last = M(b, "Subtract", V.Of(discs, "Value"), 1f);
			GraphBuilder.NodeRef topDisc = DiscShape(b, last, V.Of(discs, "Value"), w, d, exponent, waves, phase, bulge, taper).Label("Top disc");
			GraphBuilder.NodeRef roofY = M(b, "Add", lift, M(b, "Multiply", V.Of(discs, "Value"), FloorHeight));
			GraphBuilder.NodeRef topRim = b.Node("Building/Prism").Setting("Style", "Bullnose").From(topDisc, "Curve", "Outline").From(roofY, "Value", "Bottom").Set("Height", 1.0f)
				.Set("Proud", 1.4f).From(tint, "Result", "Wall Color").Label("Top rim");
			GraphBuilder.NodeRef crownRoof = b.Node("Geometry/Transform").From(topDisc, "Curve", "Geometry").From(Vec(b, 0f, M(b, "Add", roofY, 1.0f), 0f), "Vector", "Translation");
			GraphBuilder.NodeRef crown = b.Node("Group/Node Group").Set("Graph", _crownPlanted).From(crownRoof, "Geometry", "Roof").FromInput("Seed", "Seed").Label("Crown");

			// The door in a vestibule just in front of the first rim
			GraphBuilder.NodeRef firstDisc = DiscShape(b, 0f, V.Of(discs, "Value"), w, d, exponent, waves, phase, bulge, taper).Label("First disc");
			GraphBuilder.NodeRef door = b.Node("Building/Doors").From(firstDisc, "Curve", "Footprint").From(lift, "Value", "Base Height").From(M(b, "Add", proud, 0.4f), "Value", "Offset")
				.Set("Width", 2.4f).Set("Glass Color", DoorGlass).Label("Front door");
			b.Output(Grounded(b, Join(b, foundation, OnPlot(b, frame, Join(b, stack, topRim, crown, door)))));
		}

		/// Disc k of n's outline: scale 0.82, swelling by Bulge along a sine (Waves over the height, from Phase),
		/// tapering by Taper, kept between 0.5 and 0.98
		private static GraphBuilder.NodeRef DiscShape(GraphBuilder b, V k, V n, V w, V d, V exponent, V waves, V phase, V bulge, V taper)
		{
			GraphBuilder.NodeRef t = M(b, "Divide", k, n);
			GraphBuilder.NodeRef wave = M(b, "Sine", M(b, "Multiply Add", M(b, "Multiply", t, Mathf.PI), waves, phase), 0f);
			GraphBuilder.NodeRef scale = M(b, "Subtract", M(b, "Multiply Add", wave, bulge, 0.82f), M(b, "Multiply", t, taper));
			GraphBuilder.NodeRef clamped = M(b, "Maximum", M(b, "Minimum", scale, 0.98f), 0.5f).Label("Disc scale");
			return exponent.To(Footprint(b, "Superellipse", M(b, "Multiply", w, clamped), M(b, "Multiply", d, clamped)).Set("Resolution", 32), "Exponent");
		}

		/// Repeat's body for Disc Tower: disc Iteration, one floor (3.5 m) high: a bullnose rim Rim thick standing
		/// Proud, then blue glass set 0.6 m in; on every third, shrubs along the rim's top
		private static GeometryGraph Disc()
		{
			GraphBuilder b = GraphBuilder.New("Disc");
			b.Graph.hideFlags = HideFlags.DontSave;
			b.Parameter("Geometry", ValueKind.Geometry, null).Parameter("Iteration", ValueKind.Int, 0).Parameter("Discs", ValueKind.Int, 12)
				.Parameter("Width", ValueKind.Float, 24f).Parameter("Depth", ValueKind.Float, 24f).Parameter("Exponent", ValueKind.Float, 2.2f)
				.Parameter("Waves", ValueKind.Float, 1.2f).Parameter("Phase", ValueKind.Float, 0f).Parameter("Bulge", ValueKind.Float, 0.12f)
				.Parameter("Taper", ValueKind.Float, 0.2f).Parameter("Rim", ValueKind.Float, 1.5f).Parameter("Proud", ValueKind.Float, 1.4f)
				.Parameter("Base", ValueKind.Float, 0f).Parameter("Tint", ValueKind.Color, White);
			GraphBuilder.NodeRef disc = DiscShape(b, "Iteration", "Discs", "Width", "Depth", "Exponent", "Waves", "Phase", "Bulge", "Taper").Label("This disc");
			GraphBuilder.NodeRef y = M(b, "Multiply Add", "Iteration", FloorHeight, "Base");
			GraphBuilder.NodeRef rim = b.Node("Building/Prism").Setting("Style", "Bullnose").From(disc, "Curve", "Outline").From(y, "Value", "Bottom").FromInput("Rim", "Height")
				.FromInput("Proud", "Proud").FromInput("Tint", "Wall Color").Label("Rim");
			GraphBuilder.NodeRef glass = b.Node("Building/Prism").From(disc, "Curve", "Outline").From(M(b, "Add", y, "Rim"), "Value", "Bottom")
				.From(M(b, "Subtract", FloorHeight, "Rim"), "Value", "Height").Set("Inset", 0.6f).Set("Wall Color", Glass)
				.Label("Glass, set deep");
			GraphBuilder.NodeRef planted = b.Node("Utility/Compare").Setting("Operation", "Equal").From(M(b, "Modulo", "Iteration", 3f), "Value", "A").Set("B", 2f).Label("Every third disc");
			GraphBuilder.NodeRef spots = b.Node("Building/Plant Rim").From(disc, "Curve", "Outline").From(M(b, "Add", M(b, "Multiply", "Proud", -1f), 0.7f), "Value", "Inset")
				.Set("Spacing", 3f).Set("Big Share", 0.5f).From(M(b, "Add", y, "Rim"), "Value", "Height").FromInput("Iteration", "Seed").Label("Planted rim");
			GraphBuilder.NodeRef some = b.Node("Utility/Switch").Setting("Type", "Geometry").From(planted, "Result", "Switch").From(spots, "Plants", "True");
			b.Output(Join(b, b.Input, rim, glass, Shrubs(b, some, "Output")));
			return b.Graph;
		}

		/// TownGrammar.GlassTower: two or three tiers of five to seven floors of dark glass banded in white, each
		/// smaller, drifting back and turning (Repeat runs Glass Tier), the terraces they leave planted; a crown on
		/// top, the glass drum and disc or the stepped rings and spire
		private static void GlassTower(GraphBuilder b)
		{
			GraphBuilder.NodeRef frame = Frame(b);
			GraphBuilder.NodeRef w = M(b, "Subtract", V.Of(frame, "Width"), 3f).Label("Tower width");
			GraphBuilder.NodeRef d = M(b, "Subtract", V.Of(frame, "Depth"), 5f).Label("Tower depth");
			GraphBuilder.NodeRef tiers = Rnd(b, 1, 2, 3, "Int").Label("Tiers");
			GraphBuilder.NodeRef floors = Rnd(b, 2, 5, 7, "Int").Label("Floors a tier");
			GraphBuilder.NodeRef shrink = Rnd(b, 3, 0.09f, 0.13f).Label("Shrink a tier");
			GraphBuilder.NodeRef drift = Rnd(b, 4, 0.8f, 1.5f).Label("Drift back a tier");
			GraphBuilder.NodeRef turn = Rnd(b, 5, -10f, 10f).Label("Turn a tier");
			GraphBuilder.NodeRef capsule = Chance(b, 6, 0.4f).Label("Capsule?");
			GraphBuilder.NodeRef ground = TierShape(b, 0f, w, d, shrink, drift, turn, V.Of(capsule, "Value")).Label("Ground tier");
			(GraphBuilder.NodeRef foundation, GraphBuilder.NodeRef lift) = Stand(b, frame, ground, "Geometry", 0.6f);
			GraphBuilder.NodeRef stack = b.Node("Group/Repeat").Set("Graph", GlassTier()).From(tiers, "Value", "Iterations").From(floors, "Value", "Floors")
				.From(w, "Value", "Width").From(d, "Value", "Depth").From(shrink, "Value", "Shrink").From(drift, "Value", "Drift").From(turn, "Value", "Turn")
				.From(capsule, "Value", "Capsule").From(lift, "Value", "Base").FromInput("Seed", "Seed").Label("Stack the tiers");

			// The crown on the top tier's roof: tiers x (floors x 3.5 m + the 0.4 m roof rim) up
			GraphBuilder.NodeRef last = M(b, "Subtract", V.Of(tiers, "Value"), 1f);
			GraphBuilder.NodeRef tierHeight = M(b, "Multiply Add", V.Of(floors, "Value"), FloorHeight, 0.4f);
			GraphBuilder.NodeRef roofY = M(b, "Multiply Add", V.Of(tiers, "Value"), tierHeight, lift);
			GraphBuilder.NodeRef crownRoof = b.Node("Geometry/Transform").From(TierShape(b, last, w, d, shrink, drift, turn, V.Of(capsule, "Value")), "Geometry", "Geometry")
				.From(Vec(b, 0f, roofY, 0f), "Vector", "Translation").Label("Top tier's roof");
			GraphBuilder.NodeRef disc = b.Node("Group/Node Group").Set("Graph", _crownDisc).From(crownRoof, "Geometry", "Roof").FromInput("Seed", "Seed");
			GraphBuilder.NodeRef rings = b.Node("Group/Node Group").Set("Graph", _crownRings).From(crownRoof, "Geometry", "Roof").FromInput("Seed", "Seed");
			GraphBuilder.NodeRef crown = b.Node("Utility/Switch").Setting("Type", "Geometry").From(Chance(b, 7, 0.5f), "Value", "Switch").From(disc, "Geometry", "False")
				.From(rings, "Geometry", "True").Label("Crown: disc or rings");
			GraphBuilder.NodeRef door = b.Node("Building/Doors").From(ground, "Geometry", "Footprint").From(lift, "Value", "Base Height").Set("Width", 2.4f)
				.Set("Glass Color", DoorGlass).Label("Front door");
			b.Output(Grounded(b, Join(b, foundation, OnPlot(b, frame, Join(b, stack, crown, door)))));
		}

		/// Tier k's outline: an ellipse or a capsule, shrunk by Shrink a tier, Drift further back and turned Turn
		private static GraphBuilder.NodeRef TierShape(GraphBuilder b, V k, V w, V d, V shrink, V drift, V turn, V capsule)
		{
			GraphBuilder.NodeRef ellipse = Footprint(b, "Superellipse", w, d).Set("Exponent", 2f).Set("Resolution", 28);
			GraphBuilder.NodeRef caps = Footprint(b, "Capsule", w, d).Set("Resolution", 24);
			GraphBuilder.NodeRef shape = capsule.To(b.Node("Utility/Switch").Setting("Type", "Geometry").From(ellipse, "Curve", "False").From(caps, "Curve", "True"), "Switch");
			GraphBuilder.NodeRef f = M(b, "Multiply Add", k, M(b, "Multiply", shrink, -1f), 1f);
			return b.Node("Geometry/Transform").From(shape, "Output", "Geometry").From(Vec(b, f, 1f, f), "Vector", "Scale")
				.From(Vec(b, 0f, M(b, "Multiply", k, turn), 0f), "Vector", "Rotation").From(Vec(b, 0f, 0f, M(b, "Multiply", k, M(b, "Multiply", drift, -1f))), "Vector", "Translation");
		}

		/// Repeat's body for Glass Tower: tier Iteration of Floors floors of dark glass, white slab edges, on the last
		/// tier's roof rim; its roof a planted terrace, shrubs kept off where the next tier stands
		private static GeometryGraph GlassTier()
		{
			GraphBuilder b = GraphBuilder.New("Glass Tier");
			b.Graph.hideFlags = HideFlags.DontSave;
			b.Parameter("Geometry", ValueKind.Geometry, null).Parameter("Iteration", ValueKind.Int, 0).Parameter("Floors", ValueKind.Int, 6)
				.Parameter("Width", ValueKind.Float, 26f).Parameter("Depth", ValueKind.Float, 20f).Parameter("Shrink", ValueKind.Float, 0.1f)
				.Parameter("Drift", ValueKind.Float, 1f).Parameter("Turn", ValueKind.Float, 6f).Parameter("Capsule", ValueKind.Bool, false)
				.Parameter("Base", ValueKind.Float, 0f).Parameter("Seed", ValueKind.Int, 0);
			GraphBuilder.NodeRef tier = TierShape(b, "Iteration", "Width", "Depth", "Shrink", "Drift", "Turn", "Capsule").Label("This tier");
			GraphBuilder.NodeRef y = M(b, "Multiply Add", "Iteration", M(b, "Multiply Add", "Floors", FloorHeight, 0.4f), "Base");
			GraphBuilder.NodeRef floors = b.Node("Building/Floors").From(tier, "Geometry", "Footprint").FromInput("Floors", "Floors").From(y, "Value", "Base Height")
				.Set("Slab Depth", 0.4f).Set("Proud", 0.3f).Set("Spandrel", 0.7f).Set("Slab Color", White).Set("Glass Color", DarkGlass).Label("The tier's floors");
			GraphBuilder.NodeRef terrace = b.Node("Building/Roof Garden").Setting("Style", "Terrace").From(floors, "Roof", "Roof").Set("Railing Color", Railing)
				.FromInput("Iteration", "Seed").Label("Planted terrace");
			GraphBuilder.NodeRef next = TierShape(b, M(b, "Add", "Iteration", 1f), "Width", "Depth", "Shrink", "Drift", "Turn", "Capsule").Label("The next tier");
			GraphBuilder.NodeRef clear = b.Node("Region/Footprint Exclusion").From(terrace, "Plants", "Geometry").Set("Margin", 1.5f)
				.From(b.Node("Curve/Fill Curve").From(next, "Geometry", "Curve"), "Mesh", "Footprint").Label("Clear of the next tier");
			b.Output(Join(b, b.Input, floors, terrace, Shrubs(b, clear, "Geometry")));
			return b.Graph;
		}

		/// A tower crown (TownGrammar.Crown, Building/Crown) on the Roof it's given (an outline at its height): Disc
		/// (a glass drum under a cantilevered disc with a terrace), Planted (trees and a pergola ring on posts), Rings
		/// (three stepped rings with planted ledges and a cyan spire). Its plants grown: shrubs, and trees where the
		/// crown asks for them (size 3).
		private static void Crown(GraphBuilder b, string kind)
		{
			b.Parameter("Roof", ValueKind.Geometry, null).Parameter("Seed", ValueKind.Int, 0);
			GraphBuilder.NodeRef crown = b.Node("Building/Crown").Setting("Kind", kind).FromInput("Roof", "Roof").FromInput("Seed", "Seed").Set("Glass Color", Glass)
				.Set("Ring Glass Color", DarkGlass).Set("Railing Color", Railing).Label("Crown: " + kind);
			GraphBuilder.NodeRef big = b.Node("Utility/Compare").Setting("Operation", "Greater Than").Set("B", 2.5f)
				.From(b.Node("Input/Named Attribute").Set("Name", "size"), "Attribute", "A");
			GraphBuilder.NodeRef split = b.Node("Geometry/Separate Geometry").Setting("Domain", "Point").From(crown, "Plants", "Geometry").From(big, "Result", "Selection").Label("Trees or shrubs");
			GraphBuilder.NodeRef tree = _tree != null
				? b.Node("Group/Node Group").Set("Graph", _tree).Set("Seed", 3)
				: b.Node("Group/Node Group").Set("Graph", _shrub);
			GraphBuilder.NodeRef trees = b.Node("Point/Instance on Points").From(split, "Selection", "Points").From(tree, "Geometry", "Instance")
				.Set("Scale", Vector3.one * 4.5f).From(b.Node("Input/Vector"), "Value", "Rotation").Label("Trees");
			b.Output(Join(b, crown, trees, Shrubs(b, split, "Inverted")));
		}

		// ---- farm buildings

		/// TownGrammar.VaultedShed (barns, sheds, summit huts): a barrel vault on a low wall, its ends to the front and
		/// back, a timber double door in a white frame in the front end, a bed of shrubs round its foot leaving the doorway clear. Shell:
		/// the vault's colour, a planted turf for the barn (the solarpunk revision, docs/solarpunk-building-review.md), else a white by seed
		private static void VaultedShed(GraphBuilder b, float maxWidth, float maxDepth, float wall, float rise, Color walls, Color ends, Color? shell = null)
		{
			GraphBuilder.NodeRef frame = Frame(b);
			// (never under 60% of its largest: given no plot, or a small one, it is still a shed rather than a sliver; Majeric's review of the
			// Barn alone, "How is this a barn?")
			GraphBuilder.NodeRef w = M(b, "Maximum", M(b, "Minimum", M(b, "Subtract", V.Of(frame, "Width"), 4f), maxWidth), maxWidth * 0.6f).Label("Width");
			GraphBuilder.NodeRef d = M(b, "Maximum", M(b, "Minimum", M(b, "Subtract", V.Of(frame, "Depth"), 4f), maxDepth), maxDepth * 0.6f).Label("Depth");
			GraphBuilder.NodeRef footprint = Footprint(b, "Rounded Rect", w, d).Set("Corner Radius", 0.01f).Set("Resolution", 8).Label("Footprint");
			(GraphBuilder.NodeRef foundation, GraphBuilder.NodeRef lift) = Stand(b, frame, footprint, "Curve", 0.4f);
			GraphBuilder.NodeRef tint = Tint(b, Rnd(b, 1, 0, 1));
			GraphBuilder.NodeRef low = Prism(b, footprint, "Curve", lift, 0f, wall - 0.002f, walls).Label("Low wall");
			GraphBuilder.NodeRef vault = b.Node("Building/Barrel Vault").From(w, "Value", "Width").From(d, "Value", "Length").Set("Rise", rise)
				.From(M(b, "Add", lift, wall), "Value", "Bottom").Set("End Color", ends).Label("Barrel vault");
			if (shell.HasValue)
			{
				vault.Set("Shell Color", shell.Value);
			}
			else
			{
				vault.From(tint, "Result", "Shell Color");
			}

			float slotHeight = wall + rise * 0.55f;
			// (a real door where a dark slot was, Majeric's review of the Barn: a white frame standing out of the front end, two timber leaves
			// in it and the meeting line between them)
			GraphBuilder.NodeRef doorZ = M(b, "Multiply", d, 0.5f);
			GraphBuilder.NodeRef slot = Join(b,
				Box(b, Vec(b, M(b, "Add", M(b, "Multiply", w, 0.35f), 0.3f), slotHeight + 0.15f, 0.16f), Vec(b, 0f, M(b, "Add", lift, (slotHeight + 0.15f) / 2), M(b, "Add", doorZ, 0.03f)), White),
				Box(b, Vec(b, M(b, "Multiply", w, 0.35f), slotHeight, 0.1f), Vec(b, 0f, M(b, "Add", lift, slotHeight / 2), M(b, "Add", doorZ, 0.1f)), Wood),
				Box(b, Vec(b, 0.05f, slotHeight - 0.1f, 0.11f), Vec(b, 0f, M(b, "Add", lift, slotHeight / 2), M(b, "Add", doorZ, 0.105f)), Dark)).Label("Door");
			// Every face designed (Majeric, 2026-11-19): where the wall is tall enough, three windows down each side in white frames, and a
			// door at the back
			if (wall >= 2.2f)
			{
				List<GraphBuilder.NodeRef> faces = new List<GraphBuilder.NodeRef> { slot };
				foreach (float side in new[] { -1f, 1f })
				{
					foreach (float t in new[] { -0.3f, 0f, 0.3f })
					{
						GraphBuilder.NodeRef z = M(b, "Multiply", d, t);
						faces.Add(Box(b, Vec(b, 0.06f, 1.16f, 1.36f), Vec(b, M(b, "Add", M(b, "Multiply", w, 0.5f * side), 0.015f * side), M(b, "Add", lift, 1.4f), z), White));
						faces.Add(Box(b, Vec(b, 0.08f, 1.0f, 1.2f), Vec(b, M(b, "Add", M(b, "Multiply", w, 0.5f * side), 0.03f * side), M(b, "Add", lift, 1.4f), z), Glass));
					}
				}

				GraphBuilder.NodeRef backZ = M(b, "Multiply", d, -0.5f);
				faces.Add(Box(b, Vec(b, 1.5f, 2.45f, 0.12f), Vec(b, 0f, M(b, "Add", lift, 1.225f), M(b, "Add", backZ, -0.03f)), White));
				faces.Add(Box(b, Vec(b, 1.2f, 2.3f, 0.08f), Vec(b, 0f, M(b, "Add", lift, 1.15f), M(b, "Add", backZ, -0.08f)), Wood));
				slot = Join(b, faces.ToArray()).Label("Doors and windows");
			}
			GraphBuilder.NodeRef bed = b.Node("Building/Plant Rim").From(footprint, "Curve", "Outline").Set("Inset", -1.2f).Set("Spacing", 4f).Set("Big Share", 0f)
				.From(M(b, "Multiply Add", w, 0.2f, 1.5f), "Value", "Door Clear").FromInput("Seed", "Seed").Label("Bed round the foot");
			b.Output(Join(b, Grounded(b, Join(b, foundation, OnPlot(b, frame, Join(b, low, vault, slot)))), Bed(b, frame, Shrubs(b, bed, "Plants"))));
		}

		/// TownGrammar.Silo: a white cylinder, a cyan band half way up, a faceted cap (a quarter circle of three steps
		/// turned), a ring of shrubs round its foot, a small door
		private static void Silo(GraphBuilder b)
		{
			GraphBuilder.NodeRef frame = Frame(b);
			GraphBuilder.NodeRef r = M(b, "Maximum", M(b, "Minimum", M(b, "Multiply", M(b, "Subtract", M(b, "Minimum", V.Of(frame, "Width"), V.Of(frame, "Depth")), 4.6f), 0.5f), 3.5f), 2.1f).Label("Radius");
			GraphBuilder.NodeRef h = Rnd(b, 1, 10f, 14f).Label("Height");
			GraphBuilder.NodeRef circle = Footprint(b, "Circle", M(b, "Multiply", r, 2f), M(b, "Multiply", r, 2f)).Set("Resolution", 14).Label("Footprint");
			(GraphBuilder.NodeRef foundation, GraphBuilder.NodeRef lift) = Stand(b, frame, circle, "Curve", 0.4f);
			GraphBuilder.NodeRef shell = Prism(b, circle, "Curve", lift, 0f, h, White).Set("Cap Top", false).Label("Cylinder");
			GraphBuilder.NodeRef band = b.Node("Building/Prism").From(circle, "Curve", "Outline").From(M(b, "Add", lift, M(b, "Multiply", h, 0.5f)), "Value", "Bottom").Set("Height", 0.4f)
				.Set("Inset", -0.05f).Set("Wall Color", Accent).Set("Top Color", Accent).Set("Bottom Color", Accent).Label("Cyan band");
			// The cap: a quarter circle in three facets, 0.6 of the radius high, turned in 14
			GraphBuilder.NodeRef profile = b.Node("Curve/Curve From Points").Set("Points", "1,0,0; 0.866,0.5,0; 0.5,0.866,0; 0,1,0");
			GraphBuilder.NodeRef cap = b.Node("Mesh/Revolve").Setting("Axis", "Y").From(profile, "Curve", "Profile").Set("Segments", 14);
			// Built at unit size: scaled about its foot, then lifted onto the cylinder
			GraphBuilder.NodeRef capPlaced = Prim(b, b.Node("Geometry/Transform").From(cap, "Mesh", "Geometry").From(Vec(b, r, M(b, "Multiply", r, 0.6f), r), "Vector", "Scale"),
				Vec(b, 0f, M(b, "Add", lift, h), 0f), White).Label("Faceted cap");
			GraphBuilder.NodeRef ring = b.Node("Building/Plant Rim").From(circle, "Curve", "Outline").Set("Inset", -1.3f).Set("Spacing", 3.5f).Set("Big Share", 0f)
				.Set("Door Clear", 1.6f).FromInput("Seed", "Seed").Label("Shrub ring");
			GraphBuilder.NodeRef door = b.Node("Building/Doors").From(circle, "Curve", "Footprint").From(lift, "Value", "Base Height").Set("Width", 1.2f).Set("Height", 2.5f)
				.Set("Offset", 0.15f).Set("Glass Color", DoorGlass).Label("Door");
			b.Output(Join(b, Grounded(b, Join(b, foundation, OnPlot(b, frame, Join(b, shell, band, capPlaced, door)))), Bed(b, frame, Shrubs(b, ring, "Plants"))));
		}

		/// TownGrammar.Greenhouse: a ribbed light-glass barrel vault (its rise and rib spacing by the seed) along its length on a low white wall, a bed of
		/// shrubs round it, a door on the front
		private static void Greenhouse(GraphBuilder b)
		{
			GraphBuilder.NodeRef frame = Frame(b);
			GraphBuilder.NodeRef w = M(b, "Maximum", M(b, "Minimum", M(b, "Subtract", V.Of(frame, "Width"), 4f), 20f), 12f).Label("Length");
			GraphBuilder.NodeRef d = M(b, "Maximum", M(b, "Minimum", M(b, "Subtract", V.Of(frame, "Depth"), 4f), 8f), 4.8f).Label("Span");
			GraphBuilder.NodeRef footprint = Footprint(b, "Rounded Rect", w, d).Set("Corner Radius", 0.01f).Set("Resolution", 8).Label("Footprint");
			(GraphBuilder.NodeRef foundation, GraphBuilder.NodeRef lift) = Stand(b, frame, footprint, "Curve", 0.4f);
			GraphBuilder.NodeRef low = Prism(b, footprint, "Curve", lift, 0f, 0.798f, White).Label("Low white wall");
			// The vault runs along z; turned to run along the length
			GraphBuilder.NodeRef vault = b.Node("Building/Barrel Vault").From(d, "Value", "Width").From(w, "Value", "Length").From(Rnd(b, 1, 2.8f, 3.6f), "Value", "Rise")
				.From(M(b, "Add", lift, 0.8f), "Value", "Bottom").Set("Shell Color", LightGlass).Set("End Color", LightGlass).Set("Ribs", true)
				.Set("Rib Color", White).From(Rnd(b, 2, 2f, 3f), "Value", "Rib Spacing").Label("Ribbed glass vault");
			GraphBuilder.NodeRef turned = b.Node("Geometry/Transform").From(vault, "Mesh", "Geometry").Set("Rotation", new Vector3(0, 90, 0));
			GraphBuilder.NodeRef bed = b.Node("Building/Plant Rim").From(footprint, "Curve", "Outline").Set("Inset", -1.2f).Set("Spacing", 4f).Set("Big Share", 0f)
				.From(M(b, "Multiply Add", w, 0.3f, 1.5f), "Value", "Door Clear").FromInput("Seed", "Seed").Label("Bed round the foot");
			GraphBuilder.NodeRef door = b.Node("Building/Doors").From(footprint, "Curve", "Footprint").From(lift, "Value", "Base Height").Set("Glass Color", DoorGlass).Label("Door");
			b.Output(Join(b, Grounded(b, Join(b, foundation, OnPlot(b, frame, Join(b, low, turned, door)))), Bed(b, frame, Shrubs(b, bed, "Plants"))));
		}

		// ---- shared parts

		/// A roof shrub at unit size (about a metre across), plant material: one low-poly blob, squat
		private static void RoofShrub(GraphBuilder b)
		{
			GraphBuilder.NodeRef blob = Prim(b, b.Node("Mesh/Ico Sphere").Set("Radius", 0.5f).Set("Subdivisions", 1), new Vector3(0, 0.3f, 0), Shrub, new Vector3(1, 0.75f, 1));
			b.Output(b.Node("Mesh/Set Material").From(blob, "Geometry", "Geometry").Set("Material Index", 1));
		}

		/// Shrubs on planting spots, sized by their "size" (1 a shrub, 2 a big one): instances of Roof Shrub, left as
		/// instances so the output can draw them instanced
		private static GraphBuilder.NodeRef Shrubs(GraphBuilder b, GraphBuilder.NodeRef points, string port)
		{
			GraphBuilder.NodeRef size = M(b, "Multiply Add", V.Of(b.Node("Input/Named Attribute").Set("Name", "size"), "Attribute"), 0.45f, 0.6f);
			return b.Node("Point/Instance on Points").From(points, port, "Points").From(b.Node("Group/Node Group").Set("Graph", _shrub), "Geometry", "Instance")
				.From(Vec(b, size, size, size), "Vector", "Scale").From(b.Node("Input/Vector"), "Value", "Rotation").Label("Shrubs");
		}

		// ---- building blocks

		/// A curved band's width that keeps it on its plot: a band's ends lean out with its curve, by about depth x sag /
		/// half width each side, so it is narrowed by that and a metre's margin
		private static GraphBuilder.NodeRef BandWidth(GraphBuilder b, GraphBuilder.NodeRef frame, V depth, V sag)
		{
			GraphBuilder.NodeRef lean = M(b, "Divide", M(b, "Multiply", depth, sag), M(b, "Multiply", M(b, "Subtract", V.Of(frame, "Width"), 2f), 0.5f));
			return M(b, "Subtract", M(b, "Subtract", V.Of(frame, "Width"), 2f), M(b, "Multiply", lean, 2f));
		}

		/// The plot a body is given, as a frame: Centre, Rotation, Width, Depth
		private static GraphBuilder.NodeRef Frame(GraphBuilder b)
		{
			b.Parameter("Region", ValueKind.Geometry, null).Parameter("Seed", ValueKind.Int, 0).Parameter("Paths", ValueKind.Geometry, null);
			return b.Node("Building/Plot Frame").FromInput("Region", "Plot").FromInput("Paths", "Face Towards").Label("The plot, facing its path");
		}

		/// The finished building with its leftovers set on the ground: every piece the Foundation doesn't carry (posts,
		/// steps, beds, shrubs) reaches down to the ground under it (Settle on Ground, Reach Down)
		private static GraphBuilder.NodeRef Grounded(GraphBuilder b, GraphBuilder.NodeRef building) =>
			b.Node("Building/Settle on Ground").Setting("Mode", "Reach Down").From(building, "Geometry", "Geometry").Label("Down to the ground");

		/// Shrubs (instances, built in the plot's frame) set on the plot, each on the ground under it, sunk 0.3 m so a
		/// slope doesn't show under its low side. Marked as ground parts (Ada3DGroundMarks, Rooted: each shrub moves as one to the
		/// ground under it wherever the model is placed), so nothing feeding it may make the building's faces: the rim's
		/// spots are drawn at the floor line (no Height from the Foundation), as a bake has no ground and the lift there is 0
		private static GraphBuilder.NodeRef Bed(GraphBuilder b, GraphBuilder.NodeRef frame, GraphBuilder.NodeRef shrubs) =>
			b.Node("Building/Settle on Ground").Set("Sink", 0.3f).From(b.Node("Geometry/Transform").From(shrubs, "Instances", "Geometry").From(frame, "Centre", "Translation")
				.From(frame, "Rotation", "Rotation"), "Geometry", "Geometry").Label("Rooted: Bed on the ground");

		/// Geometry built in the plot's frame, set on the plot
		private static GraphBuilder.NodeRef OnPlot(GraphBuilder b, GraphBuilder.NodeRef frame, GraphBuilder.NodeRef local) =>
			b.Node("Geometry/Transform").From(local, "Geometry", "Geometry").From(frame, "Centre", "Translation").From(frame, "Rotation", "Rotation").Label("On the plot");

		/// Stands a footprint (built at the origin) on the ground: Foundation under it set on the plot, and the lift
		/// from the plot's height to Foundation's base, the height everything is built from in the plot's frame
		private static (GraphBuilder.NodeRef foundation, GraphBuilder.NodeRef lift) Stand(GraphBuilder b, GraphBuilder.NodeRef frame, GraphBuilder.NodeRef footprint,
			string port, float margin)
		{
			GraphBuilder.NodeRef placed = b.Node("Geometry/Transform").From(footprint, port, "Geometry").From(frame, "Centre", "Translation").From(frame, "Rotation", "Rotation");
			GraphBuilder.NodeRef foundation = b.Node("Building/Foundation").Set("Margin", margin).From(placed, "Geometry", "Footprint").Label("Foundation");
			GraphBuilder.NodeRef centre = b.Node("Utility/Separate XYZ").From(frame, "Centre", "Vector");
			return (foundation, M(b, "Subtract", V.Of(foundation, "Base Height"), V.Of(centre, "Y")).Label("Ground height"));
		}

		private static GraphBuilder.NodeRef Footprint(GraphBuilder b, string shape, V w, V d) =>
			d.To(w.To(b.Node("Building/Footprint").Setting("Shape", shape), "Width"), "Depth");

		/// A Prism on an outline from lift + bottom, height high
		private static GraphBuilder.NodeRef Prism(GraphBuilder b, GraphBuilder.NodeRef outline, string port, V lift, float bottom, V height, Color wall,
			float inset = 0, bool caps = true, Color? top = null, Color? bottom2 = null) =>
			PrismOn(b, outline, port, lift, bottom, height, wall, inset, caps, top, bottom2);

		private static GraphBuilder.NodeRef Prism(GraphBuilder b, GraphBuilder.NodeRef outline, string port, V lift, float bottom, V height, GraphBuilder.NodeRef tint,
			float inset = 0, bool caps = true, GraphBuilder.NodeRef? top = null, GraphBuilder.NodeRef? bottom2 = null)
		{
			GraphBuilder.NodeRef p = PrismOn(b, outline, port, lift, bottom, height, White, inset, caps, null, null).From(tint, "Result", "Wall Color");
			p.From(top ?? tint, "Result", "Top Color");
			return p.From(bottom2 ?? tint, "Result", "Bottom Color");
		}

		private static GraphBuilder.NodeRef Prism(GraphBuilder b, GraphBuilder.NodeRef outline, string port, V lift, float bottom, V height, GraphBuilder.NodeRef tint,
			Color top, float inset = 0) =>
			PrismOn(b, outline, port, lift, bottom, height, White, inset, true, top, null).From(tint, "Result", "Wall Color").From(tint, "Result", "Bottom Color");

		private static GraphBuilder.NodeRef PrismOn(GraphBuilder b, GraphBuilder.NodeRef outline, string port, V lift, float bottom, V height, Color wall,
			float inset, bool caps, Color? top, Color? under)
		{
			GraphBuilder.NodeRef p = b.Node("Building/Prism").From(outline, port, "Outline").From(M(b, "Add", lift, bottom), "Value", "Bottom").Set("Inset", inset)
				.Set("Wall Color", wall).Set("Cap Top", caps).Set("Cap Bottom", caps).Set("Top Color", top ?? wall).Set("Bottom Color", under ?? wall);
			return height.To(p, "Height");
		}

		/// A tint between white and warm white (the grammar's Color.Lerp(White, WarmWhite, t))
		private static GraphBuilder.NodeRef Tint(GraphBuilder b, GraphBuilder.NodeRef t) =>
			b.Node("Utility/Mix").Setting("Type", "Color").Set("A", White).Set("B", WarmWhite).From(t, "Value", "Factor").Label("Tint");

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

		private static GraphBuilder.NodeRef M(GraphBuilder b, string op, V a, V c, V e) =>
			e.To(c.To(a.To(b.Node("Utility/Math").Setting("Operation", op), "A"), "B"), "C");

		private static GraphBuilder.NodeRef Vec(GraphBuilder b, V x, V y, V z) =>
			z.To(y.To(x.To(b.Node("Utility/Combine XYZ"), "X"), "Y"), "Z");

		/// A random number from the plot's seed; salt picks which (Random Value ignores an unconnected ID, so it is
		/// wired from an Integer node)
		private static GraphBuilder.NodeRef Rnd(GraphBuilder b, int salt, float min, float max, string type = "Float") =>
			b.Node("Input/Random Value").Setting("Type", type).Set("Min", min).Set("Max", max)
				.From(b.Node("Input/Integer").Set("Value", salt), "Value", "ID").FromInput("Seed", "Seed");

		private static GraphBuilder.NodeRef Chance(GraphBuilder b, int salt, float probability) =>
			b.Node("Input/Random Value").Setting("Type", "Bool").Set("Probability", probability)
				.From(b.Node("Input/Integer").Set("Value", salt), "Value", "ID").FromInput("Seed", "Seed");

		/// A mesh moved (to a Vector3 or a Combine XYZ), scaled, painted a colour
		private static GraphBuilder.NodeRef Prim(GraphBuilder b, GraphBuilder.NodeRef mesh, object at, Color colour, Vector3? scale = null)
		{
			string port = NodeRegistry.Create(mesh.Data.type, mesh.Data).Outputs.Find(p => p.Kind == ValueKind.Geometry).Name;
			GraphBuilder.NodeRef moved = b.Node("Geometry/Transform").Set("Scale", scale ?? Vector3.one).From(mesh, port, "Geometry");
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

		/// A box of a size (a Combine XYZ) centred at a place (a Combine XYZ)
		private static GraphBuilder.NodeRef Box(GraphBuilder b, GraphBuilder.NodeRef size, GraphBuilder.NodeRef at, Color colour) =>
			Prim(b, b.Node("Mesh/Cube").From(size, "Vector", "Size"), at, colour);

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
				// The body's own Group Input passes the Geometry so far
				string port = data.type == GroupInputNode.Path ? "Geometry" : NodeRegistry.Create(data.type, data).Outputs.Find(p => p.Kind == ValueKind.Geometry).Name;
				join.From(parts[i], port, "Geometry " + (i + 1));
			}

			return join;
		}

		private static GeometryGraph Save(string name, System.Action<GraphBuilder> build) => CityGraphs.Make(Folder, name, build, _save);

		// ---- plots and the contact sheet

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

		/// Far from everything else (the other agents' lineups stand at 20-24 km)
		private static readonly Vector3 Far = new(0, 0, -26000);

		/// Renders every building for seeds 1 and 2, each on its plot facing a path along its front, from a
		/// three-quarter view in front, in a temporary scene with its own sun, camera and a ground collider for
		/// Foundation; tiles four across, labelled by nothing but their order (PlotSizes' order, two seeds each).
		/// Run it from an editor job (several seconds).
		public static string RenderSheet(string path, int tileWidth = 640, int tileHeight = 440)
		{
			Dictionary<string, GeometryGraph> graphs = CreateAll(save: false);
			List<string> names = PlotSizes.Keys.ToList();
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
					Vector2 size = PlotSizes[name];
					for (int seed = 1; seed <= 2; seed++, i++)
					{
						Dictionary<string, object> parameters = new Dictionary<string, object>
						{
							["Region"] = Plot(Far, size.x, size.y), ["Seed"] = seed,
							["Paths"] = PathLine(Far + new Vector3(-80, 0, -size.y / 2 - 1.5f), Far + new Vector3(80, 0, -size.y / 2 - 1.5f)),
						};
						GeometryOutput output = GeometryOutput.From(graphs[name].Evaluate(parameters, Matrix4x4.identity));
						foreach (GeometryOutput.MeshPart part in output.Meshes)
						{
							meshes.Add(part.Mesh);
						}
						GameObject holder = Make(name + " " + seed);
						output.Build(holder.transform, null, colliders: false);
						Bounds bounds = new Bounds(Far, Vector3.one);
						foreach (Renderer r in holder.GetComponentsInChildren<Renderer>())
						{
							bounds.Encapsulate(r.bounds);
						}
						float reach = bounds.extents.magnitude * 3.0f;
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
