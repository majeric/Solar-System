using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using GeometryNodes;
using GeometryNodes.Editor;

namespace Heliopause.GeometryNodes.Editor
{
	/// The six envelopes a BuildingBrief can come out as, as graphs: Block, Row Unit, Tower, Hall, Vault and Shelter.
	/// Between them they cover what the old grammar's thirty-five named forms covered, and nothing picks between them -
	/// BuildingBrief.Envelope derives which one a lot gets, and every other difference between two buildings is a
	/// number the brief carried in. A villa and a farmhouse are both blocks; what separates them is a pitch and a yard
	/// gate. A crescent is a row unit with a curve.
	///
	/// Each graph declares the brief as its inputs (the names BuildingBrief.Parameters uses) and is organised into the
	/// named parts the plan asks for - Plinth, Shell, Floors, Frontage, Roof - as node groups built with Part, so each
	/// group is one node in the editor and opens to show its insides. A part only ever reads the graph's inputs and a
	/// couple of heights passed to it, never another part's geometry, which is what keeps every group small.
	///
	/// Neither world is mentioned: the same graphs serve Humble Abode's planner and Fair Weather's, which is the point
	/// of the brief. Saved to Assets/GeometryNodes/Buildings/Envelopes.
	public static class BuildingGraphs
	{
		public const string Folder = "Assets/GeometryNodes/Buildings/Envelopes";

		/// Every envelope's triangles at most, at the standard brief its test builds, with about a fifth in hand.
		/// Checked by a unit test rather than by eye, because generated geometry drifts towards smooth realism if
		/// nothing holds it. For comparison, the old named forms' budgets are Mid-Rise 30,000 and Terrace Row 14,000
		/// (with their plants realised, which these do not carry).
		public static readonly Dictionary<string, int> BudgetTriangles = new()
		{
			["Block"] = 2000,
			["Row Unit"] = 1700,
			["Tower"] = 3800,
			["Hall"] = 1400,
			["Vault"] = 600,
			["Shelter"] = 160,
		};

		public static readonly string[] Names = { "Block", "Row Unit", "Tower", "Hall", "Vault", "Shelter" };

		// The palette: white structure, blue glass, cyan only for railings and lights, stone and slate for the ground
		// and the roofs. Glass has alpha 0 so the shaders leave it clean.
		public static readonly Color White = new(0.97f, 0.97f, 0.96f);
		public static readonly Color Glass = new(0.20f, 0.42f, 0.68f, 0);
		public static readonly Color DoorGlass = new(0.13f, 0.27f, 0.45f, 0);
		public static readonly Color Railing = new(0.38f, 0.62f, 0.86f, 0);
		public static readonly Color Stone = new(0.64f, 0.62f, 0.58f);
		/// A pale roof, as PitchedRoofNode paints one (Majeric, 2026-10-22: no slate)
		public static readonly Color Pale = PitchedRoofNode.Pale;
		public static readonly Color Wood = new(0.56f, 0.41f, 0.28f);

		/// The brief's inputs, with the defaults a graph shows when it stands on its own in the editor
		private static readonly (string Name, ValueKind Kind, object Value, string Tip)[] BriefInputs =
		{
			("Frontage", ValueKind.Float, 12f, "Along the street (m)"),
			("Depth", ValueKind.Float, 11f, "Front to back (m)"),
			("Floors", ValueKind.Int, 2, "Storeys"),
			("Height", ValueKind.Float, 7f, "Total height above its ground (m)"),
			("Age", ValueKind.Float, 0.4f, "0 the newest street, 1 the settlement's first"),
			("Curve", ValueKind.Float, 0f, "How far a curved front bows (m)"),
			("Span", ValueKind.Float, 10f, "A clear span with no storeys in it (m)"),
			("Glazed", ValueKind.Float, 0f, "How much of the walls are glass, 0 to 1"),
			("Open", ValueKind.Float, 0f, "How much of the walls are missing, 0 to 1"),
			("Pitch", ValueKind.Float, 0f, "The roof's rise over its half-span"),
			("Ground Floor", ValueKind.Int, 1, "0 shop-front, 1 doorway, 2 blank, 3 yard gate"),
			("Party Walls", ValueKind.Int, 0, "0 detached, 1 end of a row, 2 mid-row"),
			("Rise", ValueKind.Float, 0f, "The fall across the plot (m)"),
			("Window Width", ValueKind.Float, 1.9f, "Wide on the newest streets, narrow in the old core"),
			("Pier Width", ValueKind.Float, 1.2f, "The wall between the windows"),
			("Proud", ValueKind.Float, 0.22f, "How far a floor's rim stands proud"),
			("Balconies", ValueKind.Bool, false, "The newer homes have them"),
			("Plinth Height", ValueKind.Float, 0.5f, "The stone course under it"),
			("Shuttered", ValueKind.Float, 0f, "The share of shop bays with a panel instead of glass"),
			("Sign", ValueKind.Float, 0f, "A shop in use hangs a board out over the way"),
			("Crown", ValueKind.Int, 0, "A tower's top: 0 disc, 1 planted, 2 rings"),
			("Colour", ValueKind.Color, White, "The wall colour, from the settlement's tier"),
			("Trim", ValueKind.Color, new Color(0.72f, 0.52f, 0.34f), "The woodwork: a shop's piers, a gate's slats"),
			("Stone", ValueKind.Color, Stone, "A plinth's or a coping's stone"),
			("Solar", ValueKind.Float, 0.75f, "How much of the sunward roof slope carries solar"),
			("Seed", ValueKind.Int, 1, "Grain within one building, never what it is"),
			("Ground", ValueKind.Geometry, null, "The ground under it; with none, the scene's colliders"),
		};

		/// What each input was declared as, so Part can forward the ones a group reads
		private static readonly Dictionary<string, (ValueKind Kind, object Value, string Tip)> Declared = new();

		[MenuItem("Tools/Geometry Nodes/Create Building Envelopes")]
		private static void Menu() => Debug.Log($"Made {CreateAll().Count} building envelopes in {Folder}");

		/// Makes (or remakes, keeping their asset ids) every envelope; save false builds them in memory only, which is
		/// what the tests do. Returns them by name.
		public static Dictionary<string, GeometryGraph> CreateAll(bool save = true)
		{
			Dictionary<string, GeometryGraph> all = new Dictionary<string, GeometryGraph>
			{
				["Block"] = Make(save, "Block", Block),
				["Row Unit"] = Make(save, "Row Unit", RowUnit),
				["Tower"] = Make(save, "Tower", Tower),
				["Hall"] = Make(save, "Hall", Hall),
				["Vault"] = Make(save, "Vault", Vault),
				["Shelter"] = Make(save, "Shelter", Shelter),
			};
			if (save)
			{
				AssetDatabase.SaveAssets();
			}
			return all;
		}

		/// The envelope graph a brief wants, loaded from the assets (null until Create Building Envelopes has run)
		public static GeometryGraph Load(string name) => AssetDatabase.LoadAssetAtPath<GeometryGraph>(global::GeometryNodes.GraphFolders.Resolve($"{Folder}/{name}.asset"));

		// ------------------------------------------------------------------------------------------------------------
		// The envelopes

		/// A free-standing building of a couple of storeys: a villa, a farmhouse, a mid-rise, a laboratory. Pitch and a
		/// yard gate are all that make the farmhouse out of the villa.
		private static void Block(GraphBuilder b)
		{
			Brief(b);
			GraphBuilder.NodeRef foot = Plan(b, "Rounded Rect", 0.4f);
			Stand(b, foot, out GraphBuilder.NodeRef ground, out GraphBuilder.NodeRef level, out GraphBuilder.NodeRef floorBase,
				out GraphBuilder.NodeRef top, out GraphBuilder.NodeRef storey);
			b.Output(Join(b,
				ground,
				Part(b, "Plinth", Course, Foot(foot), Base("Level", level, "Base Height")),
				Part(b, "Shell", Storeys, Foot(foot), Base("Base", floorBase), Base("Storey", storey)),
				Part(b, "Frontage", Street, Foot(foot), Base("Base", floorBase), Base("Storey", storey)),
				Part(b, "Roof", Cap, Foot(foot), Base("Top", top))), "Geometry");
		}

		/// One house of a row, with party walls where its neighbours built to the same line. A crescent is this with a
		/// curve: the band bows, so the front is not straight and the row reads as planned rather than repeated.
		private static void RowUnit(GraphBuilder b)
		{
			Brief(b);
			GraphBuilder.NodeRef foot = Plan(b, "Band", 0);
			Stand(b, foot, out GraphBuilder.NodeRef ground, out GraphBuilder.NodeRef level, out GraphBuilder.NodeRef floorBase,
				out GraphBuilder.NodeRef top, out GraphBuilder.NodeRef storey);
			b.Output(Join(b,
				ground,
				Part(b, "Plinth", Course, Foot(foot), Base("Level", level, "Base Height")),
				Part(b, "Shell", Storeys, Foot(foot), Base("Base", floorBase), Base("Storey", storey)),
				Part(b, "Floors", PartyWalls, Base("Base", floorBase), Base("Storey", storey)),
				Part(b, "Frontage", Street, Foot(foot), Base("Base", floorBase), Base("Storey", storey)),
				Part(b, "Roof", Cap, Foot(foot), Base("Top", top))), "Geometry");
		}

		/// Tall enough to be read from away, so it is crowned: the terraced tower, the glass tower, the needle, the
		/// silo. Which of the three crowns it wears comes from what it is for, not from a draw.
		private static void Tower(GraphBuilder b)
		{
			Brief(b);
			GraphBuilder.NodeRef foot = Plan(b, "Superellipse", 0);
			Stand(b, foot, out GraphBuilder.NodeRef ground, out GraphBuilder.NodeRef level, out GraphBuilder.NodeRef floorBase,
				out GraphBuilder.NodeRef top, out GraphBuilder.NodeRef storey);
			b.Output(Join(b,
				ground,
				Part(b, "Plinth", Course, Foot(foot), Base("Level", level, "Base Height")),
				Part(b, "Shell", Storeys, Foot(foot), Base("Base", floorBase), Base("Storey", storey)),
				Part(b, "Frontage", Street, Foot(foot), Base("Base", floorBase), Base("Storey", storey)),
				Part(b, "Roof", Crown, Base("Top", top))), "Geometry");
		}

		/// One big room under one or two storeys and nobody sleeping in it: the civic hall, the school, the depot, the
		/// terminal, the dome. Its windows are wider than a house's and its doors come every dozen metres.
		private static void Hall(GraphBuilder b)
		{
			Brief(b);
			GraphBuilder.NodeRef foot = Plan(b, "Rounded Rect", 1.6f);
			Stand(b, foot, out GraphBuilder.NodeRef ground, out GraphBuilder.NodeRef level, out GraphBuilder.NodeRef floorBase,
				out GraphBuilder.NodeRef top, out GraphBuilder.NodeRef storey);
			b.Output(Join(b,
				ground,
				Part(b, "Plinth", Course, Foot(foot), Base("Level", level, "Base Height")),
				Part(b, "Shell", GreatRoom, Foot(foot), Base("Base", floorBase), Base("Storey", storey)),
				Part(b, "Frontage", Entrances, Foot(foot), Base("Base", floorBase), Base("Storey", storey)),
				Part(b, "Roof", Cap, Foot(foot), Base("Top", top))), "Geometry");
		}

		/// A clear span with nothing above it, so the roof is the building: the barn, the glasshouse, the hangar, the
		/// byre. Glazed carries it from a timber barn to a glasshouse without a second graph.
		private static void Vault(GraphBuilder b)
		{
			Brief(b);
			GraphBuilder.NodeRef foot = Plan(b, "Rounded Rect", 0.3f);
			Stand(b, foot, out GraphBuilder.NodeRef ground, out GraphBuilder.NodeRef level, out GraphBuilder.NodeRef floorBase, out _, out _);
			// The wall under the vault: what is left of the height once the vault's own rise is taken off it
			GraphBuilder.NodeRef rise = b.Node("Utility/Math").Setting("Operation", "Multiply").FromInput("Span", "A").Set("B", 0.34f).Label("The vault's rise");
			GraphBuilder.NodeRef wall = b.Node("Utility/Math").Setting("Operation", "Maximum").Set("A", 2.4f)
				.From(b.Node("Utility/Math").Setting("Operation", "Subtract").FromInput("Height", "A").From(rise, "Value", "B"), "Value", "B").Label("The wall under it");
			b.Output(Join(b,
				ground,
				Part(b, "Plinth", Course, Foot(foot), Base("Level", level, "Base Height")),
				Part(b, "Shell", Span, Foot(foot), Base("Base", floorBase)),
				Part(b, "Frontage", Street, Foot(foot), Base("Base", floorBase), Base("Storey", wall))), "Geometry");
		}

		/// Small, or open to the weather, so there is no inside to speak of: the shed, the summit hut, the stand, the
		/// field shelter. Open takes the walls away and leaves the roof on its beam.
		private static void Shelter(GraphBuilder b)
		{
			Brief(b);
			GraphBuilder.NodeRef foot = Plan(b, "Rounded Rect", 0.25f);
			Stand(b, foot, out GraphBuilder.NodeRef ground, out GraphBuilder.NodeRef level, out GraphBuilder.NodeRef floorBase, out _, out _);
			// How high the walls reach: all the way for a shed, hardly at all for a pavilion
			GraphBuilder.NodeRef kept = b.Node("Utility/Math").Setting("Operation", "Subtract").Set("A", 1f).FromInput("Open", "B").Label("Walled share");
			GraphBuilder.NodeRef head = b.Node("Utility/Math").Setting("Operation", "Add").From(floorBase, "Value", "A")
				.From(b.Node("Utility/Math").Setting("Operation", "Multiply").FromInput("Height", "A").From(kept, "Value", "B"), "Value", "B").Label("The wall head");
			GraphBuilder.NodeRef eaves = b.Node("Utility/Math").Setting("Operation", "Add").From(head, "Value", "A").Set("B", 0.22f).Label("On top of the beam");
			b.Output(Join(b,
				ground,
				Part(b, "Plinth", Course, Foot(foot), Base("Level", level, "Base Height")),
				Part(b, "Shell", Lean, Foot(foot), Base("Base", floorBase), Base("Head", head)),
				Part(b, "Roof", Pitched, Base("Top", eaves))), "Geometry");
		}

		// ------------------------------------------------------------------------------------------------------------
		// The parts, shared between the envelopes that have them

		/// Plinth: the stone course under the walls, from the height Foundation found up by the brief's plinth height -
		/// taller on the old streets - and standing a little proud of the walls
		private static GraphBuilder.NodeRef Course(GraphBuilder b) =>
			b.Node("Building/Prism").FromInput("Footprint", "Outline").FromInput("Level", "Bottom").FromInput("Plinth Height", "Height").Set("Inset", -0.14f)
				.FromInput("Stone", "Wall Color").FromInput("Stone", "Top Color").Set("Cap Bottom", false).Label("Stone course");

		/// Shell: the storeys. Building/Floors does the mass and the storey lines at once, so there is nothing else
		/// here: the window width, the piers, the stringcourse and the balconies all came in from the brief, and they
		/// are what makes the building beside this one look different.
		private static GraphBuilder.NodeRef Storeys(GraphBuilder b) =>
			b.Node("Building/Floors").FromInput("Footprint", "Footprint").FromInput("Floors", "Floors").FromInput("Base", "Base Height")
				.FromInput("Storey", "Floor Height").FromInput("Window Width", "Window Width").FromInput("Pier Width", "Pier Width")
				.FromInput("Proud", "Proud").FromInput("Balconies", "Balconies").FromInput("Colour", "Slab Color")
				.Set("Glass Color", Glass).Set("Railing Color", Railing).Label("Storeys, windows and balconies");

		/// Shell for a hall: the same storeys, but its windows are wider than a house's, because a room nobody sleeps
		/// in wants the light
		private static GraphBuilder.NodeRef GreatRoom(GraphBuilder b)
		{
			GraphBuilder.NodeRef wide = b.Node("Utility/Math").Setting("Operation", "Multiply").FromInput("Window Width", "A").Set("B", 1.7f).Label("Wider windows");
			return b.Node("Building/Floors").FromInput("Footprint", "Footprint").FromInput("Floors", "Floors").FromInput("Base", "Base Height")
				.FromInput("Storey", "Floor Height").From(wide, "Value", "Window Width").FromInput("Pier Width", "Pier Width")
				.FromInput("Proud", "Proud").FromInput("Colour", "Slab Color").Set("Glass Color", Glass).Set("Railing Color", Railing)
				.Label("One great room");
		}

		/// Floors for a row unit: the white fins that stand at the party walls, so a row reads as houses joined rather
		/// than as one long block. Row Units with one unit gives a fin at each side; only its Fins are wanted here,
		/// since the walls between them are the Shell's.
		private static GraphBuilder.NodeRef PartyWalls(GraphBuilder b)
		{
			GraphBuilder.NodeRef row = b.Node("Building/Row Units").FromInput("Frontage", "Width").FromInput("Depth", "Depth").FromInput("Curve", "Sag").Set("Units", 1)
				.FromInput("Floors", "Floors Min").FromInput("Floors", "Floors Max").FromInput("Base", "Base Height").FromInput("Storey", "Floor Height")
				.FromInput("Seed", "Seed").FromInput("Colour", "Fin Color").Label("One house of a row");
			return b.Node("Geometry/Transform").From(row, "Fins", "Geometry").Label("Party wall fins");
		}

		/// Shell for a vault: a dwarf wall with a barrel vault over it, ribbed and glassy where the brief says glazed
		/// (a glasshouse) and plain and timber where it does not (a barn)
		private static GraphBuilder.NodeRef Span(GraphBuilder b)
		{
			GraphBuilder.NodeRef rise = b.Node("Utility/Math").Setting("Operation", "Multiply").FromInput("Span", "A").Set("B", 0.34f).Label("The vault's rise");
			GraphBuilder.NodeRef wall = b.Node("Utility/Math").Setting("Operation", "Maximum").Set("A", 0.9f)
				.From(b.Node("Utility/Math").Setting("Operation", "Subtract").FromInput("Height", "A").From(rise, "Value", "B"), "Value", "B").Label("The wall under it");
			GraphBuilder.NodeRef eaves = b.Node("Utility/Math").Setting("Operation", "Add").FromInput("Base", "A").From(wall, "Value", "B").Label("Eaves height");
			GraphBuilder.NodeRef glassy = b.Node("Utility/Compare").Setting("Operation", "Greater Than").FromInput("Glazed", "A").Set("B", 0.5f).Label("A glasshouse?");
			GraphBuilder.NodeRef skin = b.Node("Utility/Mix").Setting("Type", "Color").FromInput("Glazed", "Factor").FromInput("Colour", "A").Set("B", Glass).Label("Timber or glass");
			GraphBuilder.NodeRef walls = b.Node("Building/Prism").FromInput("Footprint", "Outline").FromInput("Base", "Bottom").From(wall, "Value", "Height")
				.FromInput("Colour", "Wall Color").Set("Cap Top", false).Set("Cap Bottom", false).Label("Dwarf wall");
			GraphBuilder.NodeRef vault = b.Node("Building/Barrel Vault").FromInput("Span", "Width").FromInput("Frontage", "Length").From(rise, "Value", "Rise")
				.From(eaves, "Value", "Bottom").From(skin, "Result", "Shell Color").From(glassy, "Result", "Ribs").Set("Rib Color", White)
				.From(skin, "Result", "End Color").Label("The vault over it");
			// Barrel Vault spans x and runs along z; a barn's ridge runs along its frontage, so it is turned a quarter
			// turn and the span lands across the depth, where the clear span belongs
			GraphBuilder.NodeRef turned = b.Node("Geometry/Transform").From(vault, "Mesh", "Geometry").Set("Rotation", new Vector3(0, 90, 0)).Label("Ridge along the street");
			return Join(b, walls, turned);
		}

		/// Shell for a shelter: the walls up to the head the brief's Open left of them, and an eaves beam on top of
		/// them, so a pavilion is a roof on a rim and a shed is the same thing walled in
		private static GraphBuilder.NodeRef Lean(GraphBuilder b)
		{
			GraphBuilder.NodeRef height = b.Node("Utility/Math").Setting("Operation", "Subtract").FromInput("Head", "A").FromInput("Base", "B").Label("Wall height");
			GraphBuilder.NodeRef walls = b.Node("Building/Prism").FromInput("Footprint", "Outline").FromInput("Base", "Bottom").From(height, "Value", "Height")
				.FromInput("Colour", "Wall Color").Set("Cap Top", false).Set("Cap Bottom", false).Label("Walls, as far as they go");
			GraphBuilder.NodeRef beam = b.Node("Building/Prism").FromInput("Footprint", "Outline").FromInput("Head", "Bottom").Set("Height", 0.22f)
				.Set("Inset", -0.12f).FromInput("Trim", "Wall Color").FromInput("Trim", "Top Color").Set("Cap Bottom", false).Label("Eaves beam");
			return Join(b, walls, beam);
		}

		/// Frontage: what the street sees. Ground Floor builds the shop-front, doorway, blank wall or yard gate the
		/// brief asked for, and Doors puts the way in and a point for the path to it.
		private static GraphBuilder.NodeRef Street(GraphBuilder b)
		{
			GraphBuilder.NodeRef bay = b.Node("Utility/Math").Setting("Operation", "Add").FromInput("Window Width", "A").FromInput("Pier Width", "B").Label("A bay");
			GraphBuilder.NodeRef shop = b.Node("Building/Ground Floor").FromInput("Footprint", "Footprint").FromInput("Base", "Base Height")
				.FromInput("Storey", "Height").FromInput("Ground Floor", "Kind").From(bay, "Value", "Bay Width").FromInput("Shuttered", "Shuttered")
				.FromInput("Sign", "Sign").FromInput("Trim", "Frame Color").FromInput("Trim", "Gate Color").Set("Glass Color", DoorGlass).FromInput("Seed", "Seed").Label("The ground floor");
			GraphBuilder.NodeRef door = b.Node("Building/Doors").FromInput("Footprint", "Footprint").FromInput("Base", "Base Height")
				.FromInput("Colour", "Frame Color").Set("Glass Color", DoorGlass).Set("Stoop", true).FromInput("Ground", "Ground").Label("The door");
			return Join(b, shop, door);
		}

		/// Frontage for a hall: the same ground floor, but doors every dozen metres along the front, as a public room
		/// has
		private static GraphBuilder.NodeRef Entrances(GraphBuilder b)
		{
			GraphBuilder.NodeRef bay = b.Node("Utility/Math").Setting("Operation", "Add").FromInput("Window Width", "A").FromInput("Pier Width", "B").Label("A bay");
			GraphBuilder.NodeRef shop = b.Node("Building/Ground Floor").FromInput("Footprint", "Footprint").FromInput("Base", "Base Height")
				.FromInput("Storey", "Height").FromInput("Ground Floor", "Kind").From(bay, "Value", "Bay Width").FromInput("Shuttered", "Shuttered")
				.FromInput("Sign", "Sign").FromInput("Trim", "Frame Color").FromInput("Trim", "Gate Color").Set("Glass Color", DoorGlass).FromInput("Seed", "Seed").Label("The ground floor");
			GraphBuilder.NodeRef door = b.Node("Building/Doors").Setting("Mode", "Along Front").FromInput("Footprint", "Footprint")
				.FromInput("Base", "Base Height").Set("Spacing", 12f).Set("Width", 2.4f).Set("Height", 3.2f)
				.FromInput("Colour", "Frame Color").Set("Glass Color", DoorGlass).Set("Stoop", true).FromInput("Ground", "Ground").Label("Doors along the front");
			return Join(b, shop, door);
		}

		/// Roof: pitched where the brief gives it a pitch (a farmhouse, a byre), a planted garden tray where it does
		/// not (the solarpunk town's flat roofs). One Switch, so one graph covers both.
		private static GraphBuilder.NodeRef Cap(GraphBuilder b)
		{
			GraphBuilder.NodeRef outline = RoofOutline(b);
			GraphBuilder.NodeRef steep = b.Node("Utility/Compare").Setting("Operation", "Greater Than").FromInput("Pitch", "A").Set("B", 0.15f).Label("Pitched?");
			GraphBuilder.NodeRef pitched = b.Node("Building/Pitched Roof").From(outline, "Geometry", "Outline").FromInput("Pitch", "Pitch")
				.Set("Hip", 0.3f).Set("Color", Pale).FromInput("Solar", "Solar").FromInput("Colour", "End Color").Label("A pitched roof");
			GraphBuilder.NodeRef garden = b.Node("Building/Roof Garden").From(outline, "Geometry", "Roof").FromInput("Seed", "Seed")
				.FromInput("Colour", "Color").Set("Railing Color", Railing).Label("A planted roof");
			return b.Node("Utility/Switch").Setting("Type", "Geometry").From(steep, "Result", "Switch")
				.From(pitched, "Mesh", "True").From(garden, "Mesh", "False").Label("Pitched, or planted");
		}

		/// Roof for a shelter: always pitched, and steeply enough to throw the weather off, whatever the brief says
		private static GraphBuilder.NodeRef Pitched(GraphBuilder b)
		{
			GraphBuilder.NodeRef pitch = b.Node("Utility/Math").Setting("Operation", "Maximum").FromInput("Pitch", "A").Set("B", 0.45f).Label("At least this steep");
			return b.Node("Building/Pitched Roof").From(RoofOutline(b), "Geometry", "Outline").From(pitch, "Value", "Pitch")
				.Set("Hip", 0.15f).Set("Overhang", 0.5f).Set("Color", Pale).FromInput("Solar", "Solar").FromInput("Colour", "End Color").Label("A pitched roof");
		}

		/// A part's Footprint input, wired from the plan the envelope made
		private static (string, ValueKind, GraphBuilder.NodeRef, string) Foot(GraphBuilder.NodeRef plan) => ("Footprint", ValueKind.Geometry, plan, "Curve");

		/// A height a part stands on, wired from the arithmetic the envelope did
		private static (string, ValueKind, GraphBuilder.NodeRef, string) Base(string name, GraphBuilder.NodeRef from, string port = "Value") =>
			(name, ValueKind.Float, from, port);

		/// Roof for a tower: one of Building/Crown's three, by what the building is for. The crown is also where a
		/// tower's setbacks live, the rings and the disc stepping in as they rise.
		private static GraphBuilder.NodeRef Crown(GraphBuilder b)
		{
			GraphBuilder.NodeRef outline = RoofOutline(b);
			GraphBuilder.NodeRef disc = b.Node("Building/Crown").Setting("Kind", "Disc").From(outline, "Geometry", "Roof").FromInput("Seed", "Seed")
				.FromInput("Colour", "Color").Set("Glass Color", Glass).Set("Railing Color", Railing).Label("A cantilevered disc");
			GraphBuilder.NodeRef planted = b.Node("Building/Crown").Setting("Kind", "Planted").From(outline, "Geometry", "Roof").FromInput("Seed", "Seed")
				.FromInput("Colour", "Color").Set("Glass Color", Glass).Set("Railing Color", Railing).Label("A planted terrace");
			GraphBuilder.NodeRef rings = b.Node("Building/Crown").Setting("Kind", "Rings").From(outline, "Geometry", "Roof").FromInput("Seed", "Seed")
				.FromInput("Colour", "Color").Set("Glass Color", Glass).Set("Ring Glass Color", DoorGlass).Set("Railing Color", Railing).Label("Turning rings");
			GraphBuilder.NodeRef isDisc = b.Node("Utility/Compare").Setting("Operation", "Less Than").FromInput("Crown", "A").Set("B", 0.5f).Label("A disc?");
			GraphBuilder.NodeRef isPlanted = b.Node("Utility/Compare").Setting("Operation", "Less Than").FromInput("Crown", "A").Set("B", 1.5f).Label("Planted?");
			GraphBuilder.NodeRef orRings = b.Node("Utility/Switch").Setting("Type", "Geometry").From(isPlanted, "Result", "Switch")
				.From(planted, "Mesh", "True").From(rings, "Mesh", "False").Label("Planted, or rings");
			return b.Node("Utility/Switch").Setting("Type", "Geometry").From(isDisc, "Result", "Switch")
				.From(disc, "Mesh", "True").From(orRings, "Output", "False").Label("The crown");
		}

		/// The footprint again, lifted to the top of the walls: what a roof is built on. A part never reads another
		/// part's geometry, so it makes its own from the same inputs - the same numbers give the same curve.
		private static GraphBuilder.NodeRef RoofOutline(GraphBuilder b)
		{
			GraphBuilder.NodeRef foot = b.Node("Building/Footprint").Setting("Shape", "Rounded Rect").FromInput("Frontage", "Width").FromInput("Depth", "Depth")
				.FromInput("Curve", "Sag").Set("Corner Radius", 0.4f).Set("Resolution", 12).Label("The plan again");
			GraphBuilder.NodeRef up = b.Node("Utility/Combine XYZ").FromInput("Top", "Y").Label("Up to the wall head");
			return b.Node("Geometry/Transform").From(foot, "Curve", "Geometry").From(up, "Vector", "Translation").Label("The wall head");
		}

		// ------------------------------------------------------------------------------------------------------------
		// Shared scaffolding

		/// Declares the brief as the graph's inputs, in one place, so every envelope speaks the same language and
		/// BuildingBrief.Parameters fits all six
		private static void Brief(GraphBuilder b)
		{
			foreach ((string Name, ValueKind Kind, object Value, string Tip) p in BriefInputs)
			{
				Declared[p.Name] = (p.Kind, p.Value, p.Tip);
				b.Parameter(p.Name, p.Kind, p.Value, tooltip: p.Tip);
			}
		}

		/// The plan: the footprint from the frontage, the depth and however far the front bows
		private static GraphBuilder.NodeRef Plan(GraphBuilder b, string shape, float corner) =>
			b.Node("Building/Footprint").Setting("Shape", shape).FromInput("Frontage", "Width").FromInput("Depth", "Depth")
				.FromInput("Curve", "Sag").Set("Corner Radius", corner).Set("Resolution", shape == "Band" ? 8 : 12).Label("The plan");

		/// Stands the building on the ground under it: Foundation's plinth and the height it found, then the floor of the
		/// lowest storey on top of the stone course, the head of the walls above that, and how tall one storey is
		private static void Stand(GraphBuilder b, GraphBuilder.NodeRef foot, out GraphBuilder.NodeRef ground,
			out GraphBuilder.NodeRef level, out GraphBuilder.NodeRef floorBase, out GraphBuilder.NodeRef top, out GraphBuilder.NodeRef storey)
		{
			ground = b.Node("Building/Foundation").From(foot, "Curve", "Footprint").FromInput("Ground", "Ground")
				.Set("Margin", 0.5f).Set("Color", Stone).Label("Standing on the ground");
			level = ground;
			floorBase = b.Node("Utility/Math").Setting("Operation", "Add").From(ground, "Base Height", "A").FromInput("Plinth Height", "B").Label("The ground floor");
			top = b.Node("Utility/Math").Setting("Operation", "Add").From(floorBase, "Value", "A").FromInput("Height", "B").Label("The wall head");
			storey = b.Node("Utility/Math").Setting("Operation", "Divide").FromInput("Height", "A")
				.From(b.Node("Utility/Math").Setting("Operation", "Maximum").FromInput("Floors", "A").Set("B", 1f), "Value", "B").Label("A storey");
		}

		/// A named part: its nodes in a graph of their own (one group node in the editor, which opens to show them).
		/// The graph inputs a part reads are forwarded for it; anything else it needs is passed in by name, which is
		/// how a part can stand on a height another part worked out without reaching into it.
		private static GraphBuilder.NodeRef Part(GraphBuilder b, string name, Func<GraphBuilder, GraphBuilder.NodeRef> build,
			params (string Name, ValueKind Kind, GraphBuilder.NodeRef From, string Port)[] extra)
		{
			GraphBuilder inner = GraphBuilder.New(name);
			inner.Graph.hideFlags = HideFlags.DontSave;
			foreach ((string Name, ValueKind Kind, GraphBuilder.NodeRef From, string Port) e in extra)
			{
				inner.Parameter(e.Name, e.Kind, e.Kind == ValueKind.Float ? 0f : null);
			}
			GraphBuilder.NodeRef made = build(inner);
			inner.Output(made, Out(made));
			List<string> used = new List<string>();
			foreach (LinkData l in inner.Graph.links)
			{
				if (l.fromNode == inner.Input.Data.id && !used.Contains(l.fromPort))
				{
					used.Add(l.fromPort);
				}
			}

			foreach (string n in used)
			{
				if (Declared.TryGetValue(n, out (ValueKind Kind, object Value, string Tip) d))
				{
					inner.Parameter(n, d.Kind, d.Value, tooltip: d.Tip);
				}
			}

			GraphBuilder.NodeRef group = b.Node("Group/Node Group").Set("Graph", inner.Graph).Label(name);
			foreach (string n in used)
			{
				if (Declared.ContainsKey(n))
				{
					group.FromInput(n, n);
				}
			}

			foreach ((string Name, ValueKind Kind, GraphBuilder.NodeRef From, string Port) e in extra)
			{
				if (used.Contains(e.Name))
				{
					group.From(e.From, e.Port, e.Name);
				}
			}

			return group;
		}

		/// Joins parts in eights (Join Geometry has eight inputs, and a ninth link would silently vanish)
		private static GraphBuilder.NodeRef Join(GraphBuilder b, params GraphBuilder.NodeRef[] parts)
		{
			if (parts.Length == 1)
			{
				return parts[0];
			}
			GraphBuilder.NodeRef join = b.Node("Geometry/Join Geometry");
			int k = 0;
			foreach (GraphBuilder.NodeRef p in parts)
			{
				if (k == 8)
				{
					GraphBuilder.NodeRef next = b.Node("Geometry/Join Geometry").From(join, "Geometry", "Geometry 1");
					join = next;
					k = 1;
				}

				join.From(p, Out(p), $"Geometry {k + 1}");
				k++;
			}

			return join;
		}

		/// The node's geometry output's name ("Mesh", "Geometry", "Output"...)
		private static string Out(GraphBuilder.NodeRef n) =>
			NodeRegistry.Create(n.Data.type, n.Data).Outputs.Find(p => p.Kind == ValueKind.Geometry).Name;

		/// Makes (or remakes, keeping its asset id) one envelope, or builds it in memory only for the tests
		private static GeometryGraph Make(bool save, string name, Action<GraphBuilder> build)
		{
			Declared.Clear();
			if (save)
			{
				CityGraphs.EnsureFolder(Folder);
				return GeometryNodesExamples.CreateGraphAt($"{Folder}/{name}.asset", build);
			}
			GraphBuilder b = GraphBuilder.New(name);
			b.Graph.hideFlags = HideFlags.DontSave;
			build(b);
			return b.Graph;
		}
	}
}
