using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using GeometryNodes;
using static Heliopause.GeometryNodes.Editor.CityGraphs;

namespace Heliopause.GeometryNodes.Editor
{
	/// Enclosure: the walls and gates that divide a settlement's gardens, yards and fields from the lanes and from
	/// one another (Majeric, 2026-10-22: "I do like the hedges and stone walls etc. that would look cool"). Boundaries
	/// are what makes country read as looked after from a distance, and they are the cheapest geometry in the game:
	/// a wall is one section swept along a curve, however long the run.
	///
	/// Built the way VillageGraphs' Garden Wall already is - a profile scaled by the height and thickness asked for,
	/// swept with Curve to Mesh, its foot sunk below the ground so uneven ground does not show daylight under it -
	/// and in the tier's own materials, because a village wall is cob and a field wall is stone.
	///
	/// Every graph follows a Curve input and shows a default arc when nothing is connected, as the city graphs do, so
	/// it can be opened and read on its own. Saved to Assets/GeometryNodes/Boundaries.
	public static class BoundaryGraphs
	{
		public const string Folder = "Assets/GeometryNodes/Boundaries";

		public static readonly string[] Names = { "Field Wall", "Garden Wall", "Gate", "Field Gate", "Hedge Run", "Hedge Line" };

		/// The field stone VillageGraphs and TownGraphs already use for walls and footings
		public static readonly Color FieldStone = new(0.66f, 0.60f, 0.50f);
		public static readonly Color Coping = new(0.72f, 0.67f, 0.58f);
		public static readonly Color Cob = new(0.89f, 0.76f, 0.56f);
		public static readonly Color Timber = new(0.50f, 0.34f, 0.20f);
		public static readonly Color Hedge = new(0.27f, 0.48f, 0.20f);

		/// The landscape renderer's dappled plant slot, so a hedge gets Humble Abode's noise texturing
		private const int Dappled = 1;

		/// A wall's triangles per metre of run, and a gate's in all: checked by a unit test, because a boundary that
		/// costs what a building costs is no use at the scale the landscape wants it
		public const int BudgetTrianglesPerMetre = 40;
		public const int BudgetTrianglesGate = 220;

		private static bool _save;

		[MenuItem("Tools/Geometry Nodes/Create Boundary Graphs")]
		private static void Menu() => Debug.Log($"Made {CreateAll().Count} boundary graphs in {Folder}");

		/// Makes (or remakes, keeping their asset ids) every boundary graph; save false builds them in memory only
		public static Dictionary<string, GeometryGraph> CreateAll(bool save = true)
		{
			_save = save;
			if (save)
			{
				EnsureFolder(Folder);
			}
			Dictionary<string, GeometryGraph> all = new Dictionary<string, GeometryGraph>
			{
				["Field Wall"] = Make(Folder, "Field Wall", FieldWall, save),
				["Garden Wall"] = Make(Folder, "Garden Wall", GardenWall, save),
				["Gate"] = Make(Folder, "Gate", Gate, save),
				["Field Gate"] = Make(Folder, "Field Gate", FieldGate, save),
			["Hedge Run"] = Make(Folder, "Hedge Run", HedgeRun, save),
				["Hedge Line"] = Make(Folder, "Hedge Line", HedgeLine, save),
			};
			if (save)
			{
				AssetDatabase.SaveAssets();
			}
			return all;
		}

		public static GeometryGraph Load(string name) => AssetDatabase.LoadAssetAtPath<GeometryGraph>(global::GeometryNodes.GraphFolders.Resolve($"{Folder}/{name}.asset"));

		// ------------------------------------------------------------------------------------------------------------
		// Walls

		/// A dry stone field wall: a battered run (wider at the foot than the head, the way a wall that stands without
		/// mortar is laid) under a flat coping, with a stouter pier every so often. The one that divides the fields.
		private static void FieldWall(GraphBuilder b) => Wall(b, 1.15f, 0.5f, FieldStone, true);

		/// A low garden wall: the same run, lower and thinner and in the tier's own colour, dividing a garden from a
		/// lane or one yard from the next
		private static void GardenWall(GraphBuilder b) => Wall(b, 0.75f, 0.35f, Cob, false);

		/// A wall along its Curve: the run swept from a section, and piers standing at intervals along it. Two named
		/// parts, so each opens on its own in the graph window.
		private static void Wall(GraphBuilder b, float height, float thickness, Color colour, bool piers)
		{
			Param(b, "Curve", ValueKind.Geometry, null, "The line the wall follows (a default curve when none)");
			Param(b, "Height", ValueKind.Float, height, "How high it stands (m)", 0.4f, 2.2f, true);
			Param(b, "Thickness", ValueKind.Float, thickness, "How thick at the head (m)", 0.2f, 0.9f, true);
			Param(b, "Pier Spacing", ValueKind.Float, piers ? 9f : 0f, "A stouter pier every so many metres (0: none)", 0, 24, true);
			Colour(b, colour, "the wall");
			Seed(b);
			GraphBuilder.NodeRef run = Part(b, "Run", Course);
			b.Output(piers ? Join(b, run, Part(b, "Piers", Piers)) : run, "Geometry");
		}

		/// The run: a battered section swept along the curve. The foot reaches 0.5 m below the ground so a wall on a
		/// slope shows no daylight under it, and the head is a flat coping a little wider than the wall.
		private static GraphBuilder.NodeRef Course(GraphBuilder b)
		{
			GraphBuilder.NodeRef curve = CurveIn(b, DefaultArc(b, 9, 1.2f));
			// x is across the wall in half-thicknesses, y up in heights: battered foot, straight face, a coping lip
			GraphBuilder.NodeRef section = b.Node("Geometry/Transform")
				.From(b.Node("Curve/Curve From Points").Setting("Cyclic", true)
					.Set("Points", "-0.9,-0.5,0; -0.9,0.0,0; -0.5,0.88,0; -0.7,0.9,0; -0.7,1.0,0; 0.7,1.0,0; 0.7,0.9,0; 0.5,0.88,0; 0.9,0.0,0; 0.9,-0.5,0"), "Curve", "Geometry")
				.From(Scale(b), "Vector", "Scale").Label("A battered section under a coping");
			return Paint(b, Sweep(b, curve, section), "Colour");
		}

		/// The piers: a stouter block of wall standing every Pier Spacing along the run, turned to face along it.
		/// A spacing of nothing means no piers, which is what a garden wall and a low field boundary want.
		private static GraphBuilder.NodeRef Piers(GraphBuilder b)
		{
			GraphBuilder.NodeRef curve = CurveIn(b, DefaultArc(b, 9, 1.2f));
			GraphBuilder.NodeRef spacing = b.Node("Utility/Math").Setting("Operation", "Maximum").FromInput("Pier Spacing", "A").Set("B", 1f).Label("At least a metre apart");
			GraphBuilder.NodeRef points = b.Node("Curve/Curve to Points").Setting("Mode", "Length").From(curve, "Output", "Curve")
				.From(spacing, "Value", "Length").Label("A pier every so often");
			// A block a third taller and half again as thick as the wall, sunk as the run is
			GraphBuilder.NodeRef block = Paint(b, b.Node("Geometry/Transform").From(Box(b, Vector3.one), "Mesh", "Geometry")
				.From(PierSize(b), "Vector", "Scale").From(PierLift(b), "Vector", "Translation"), "Colour").Label("A pier");
			GraphBuilder.NodeRef piers = Realize(b, b.Node("Point/Instance on Points").From(points, "Points", "Points").From(block, "Geometry", "Instance")
				.From(points, "Rotation", "Rotation").Label("Piers along the run"));
			GraphBuilder.NodeRef wanted = b.Node("Utility/Compare").Setting("Operation", "Greater Than").FromInput("Pier Spacing", "A").Set("B", 0.5f).Label("Any piers?");
			return b.Node("Utility/Switch").Setting("Type", "Geometry").From(wanted, "Result", "Switch")
				.From(piers, "Geometry", "True").From(b.Node("Geometry/Join Geometry").Label("None"), "Geometry", "False").Label("Piers, or none");
		}

		/// The scale that turns the unit section into a wall of the height and thickness asked for
		private static GraphBuilder.NodeRef Scale(GraphBuilder b) => b.Node("Utility/Combine XYZ")
			.From(b.Node("Utility/Math").Setting("Operation", "Multiply").FromInput("Thickness", "A").Set("B", 0.56f), "Value", "X")
			.FromInput("Height", "Y").Set("Z", 1f).Label("Its height and thickness");

		private static GraphBuilder.NodeRef PierSize(GraphBuilder b) => b.Node("Utility/Combine XYZ")
			.From(b.Node("Utility/Math").Setting("Operation", "Multiply").FromInput("Thickness", "A").Set("B", 1.5f), "Value", "X")
			.From(b.Node("Utility/Math").Setting("Operation", "Multiply").FromInput("Height", "A").Set("B", 1.75f), "Value", "Y")
			.From(b.Node("Utility/Math").Setting("Operation", "Multiply").FromInput("Thickness", "A").Set("B", 1.5f), "Value", "Z")
			.Label("Stouter than the wall");

		/// Half the pier's height less the 0.5 m it is sunk by, so its top stands a third above the wall
		private static GraphBuilder.NodeRef PierLift(GraphBuilder b) => b.Node("Utility/Combine XYZ")
			.From(b.Node("Utility/Math").Setting("Operation", "Subtract")
				.From(b.Node("Utility/Math").Setting("Operation", "Multiply").FromInput("Height", "A").Set("B", 0.875f), "Value", "A")
				.Set("B", 0.25f), "Value", "Y").Label("Standing on the ground");

		/// A clipped hedge as a swept run rather than a block: the same shape the props' Hedge gives, built from a
		/// section swept along its length, which is a fifth of the triangles. Built across x and centred on the
		/// origin, as Town/Along Way orients what it instances, so a run of them abuts into one hedge.
		private static void HedgeRun(GraphBuilder b)
		{
			Param(b, "Length", ValueKind.Float, 6.5f, "How long a piece of hedge (m)", 1, 20, true);
			Param(b, "Height", ValueKind.Float, 1.25f, "How high it is clipped (m)", 0.5f, 2.5f, true);
			Param(b, "Width", ValueKind.Float, 0.9f, "How thick it is (m)", 0.3f, 2f, true);
			Colour(b, Hedge, "the hedge's green");
			Seed(b);
			GraphBuilder.NodeRef half = b.Node("Utility/Math").Setting("Operation", "Multiply").FromInput("Length", "A").Set("B", 0.5f).Label("Half its length");
			GraphBuilder.NodeRef line = b.Node("Geometry/Transform")
				.From(b.Node("Curve/Curve Line").Set("Start", new Vector3(-1, 0, 0)).Set("End", new Vector3(1, 0, 0)), "Curve", "Geometry")
				.From(b.Node("Utility/Combine XYZ").From(half, "Value", "X").Set("Y", 1f).Set("Z", 1f), "Vector", "Scale").Label("Along the way");
			// A clipped section: square sides, the top corners taken off, the foot a little below the ground
			GraphBuilder.NodeRef section = b.Node("Geometry/Transform")
				.From(b.Node("Curve/Curve From Points").Setting("Cyclic", true)
					.Set("Points", "-0.5,-0.12,0; -0.5,0.82,0; -0.33,0.98,0; 0.33,0.98,0; 0.5,0.82,0; 0.5,-0.12,0"), "Curve", "Geometry")
				.From(b.Node("Utility/Combine XYZ").FromInput("Width", "X").FromInput("Height", "Y").Set("Z", 1f), "Vector", "Scale").Label("A clipped section");
			b.Output(Slot(b, Paint(b, Sweep(b, line, section), "Colour"), Dappled), "Geometry");
		}

		/// A clipped hedge along its Curve: Hedge Run's section swept along the whole line, which follows the ground, so a
		/// hedge reads as one organic run up and down a slope rather than a row of level blocks (Majeric, 2026-10-26: "the
		/// hedge look stepped or terraced... rather than an organic contiguous shape. The stone walls look right")
		private static void HedgeLine(GraphBuilder b)
		{
			Param(b, "Curve", ValueKind.Geometry, null, "The line the hedge follows (a default curve when none)");
			Param(b, "Height", ValueKind.Float, 1.25f, "How high it is clipped (m)", 0.5f, 2.5f, true);
			Param(b, "Width", ValueKind.Float, 0.9f, "How thick it is (m)", 0.3f, 2f, true);
			Colour(b, Hedge, "the hedge's green");
			Seed(b);
			GraphBuilder.NodeRef curve = CurveIn(b, DefaultArc(b, 9, 1.2f));
			// A clipped section: square sides, the top corners taken off, the foot a little below the ground
			GraphBuilder.NodeRef section = b.Node("Geometry/Transform")
				.From(b.Node("Curve/Curve From Points").Setting("Cyclic", true)
					.Set("Points", "-0.5,-0.12,0; -0.5,0.82,0; -0.33,0.98,0; 0.33,0.98,0; 0.5,0.82,0; 0.5,-0.12,0"), "Curve", "Geometry")
				.From(b.Node("Utility/Combine XYZ").FromInput("Width", "X").FromInput("Height", "Y").Set("Z", 1f), "Vector", "Scale").Label("A clipped section");
			b.Output(Slot(b, Paint(b, Sweep(b, curve, section), "Colour"), Dappled), "Geometry");
		}

		// ------------------------------------------------------------------------------------------------------------
		// Gates

		/// A garden gate between two piers, standing at the origin across x and facing +z, so it can be set at a point
		/// where a path meets a wall
		private static void Gate(GraphBuilder b) => GateOf(b, 1.4f, 1.3f, 5, FieldStone);

		/// A field gate: wider and barred, for a lane into a field or a yard
		private static void FieldGate(GraphBuilder b) => GateOf(b, 3.6f, 1.3f, 5, FieldStone);

		/// Two piers and a barred gate hung between them. One part each, because a gateway is a thing you want to open
		/// and change on its own.
		private static void GateOf(GraphBuilder b, float width, float height, int bars, Color stone)
		{
			Param(b, "Width", ValueKind.Float, width, "The opening between the piers (m)", 0.8f, 6, true);
			Param(b, "Height", ValueKind.Float, height, "How high the gate stands (m)", 0.8f, 2.2f, true);
			Param(b, "Bars", ValueKind.Int, bars, "How many bars across it", 2, 8, true);
			Param(b, "Stone", ValueKind.Color, stone, "The piers' stone");
			Colour(b, Timber, "the gate");
			Seed(b);
			b.Output(Join(b, Part(b, "Piers", GatePiers), Part(b, "Bars", GateBarsOnly), Part(b, "Stiles", GateStiles)), "Geometry");
		}

		/// A pier each side of the opening, a little taller than the gate
		private static GraphBuilder.NodeRef GatePiers(GraphBuilder b)
		{
			GraphBuilder.NodeRef half = b.Node("Utility/Math").Setting("Operation", "Multiply")
				.From(b.Node("Utility/Math").Setting("Operation", "Add").FromInput("Width", "A").Set("B", 0.34f), "Value", "A").Set("B", 0.5f).Label("Out to the pier");
			GraphBuilder.NodeRef lift = b.Node("Utility/Math").Setting("Operation", "Multiply").FromInput("Height", "A").Set("B", 0.6f).Label("Half its height");
			GraphBuilder.NodeRef size = b.Node("Utility/Combine XYZ").Set("X", 0.34f)
				.From(b.Node("Utility/Math").Setting("Operation", "Multiply").FromInput("Height", "A").Set("B", 1.2f), "Value", "Y").Set("Z", 0.34f).Label("A gatepost");
			GraphBuilder.NodeRef Post(int sign)
			{
				GraphBuilder.NodeRef x = sign > 0 ? half : b.Node("Utility/Math").Setting("Operation", "Multiply").From(half, "Value", "A").Set("B", -1f);
				return Paint(b, b.Node("Geometry/Transform").From(Box(b, Vector3.one), "Mesh", "Geometry").From(size, "Vector", "Scale")
					.From(b.Node("Utility/Combine XYZ").From(x, "Value", "X").From(lift, "Value", "Y"), "Vector", "Translation"), "Stone");
			}

			return Join(b, Post(1).Label("Left post"), Post(-1).Label("Right post"));
		}

		/// How wide the gate itself is: the opening less a little play each side
		private static GraphBuilder.NodeRef LeafWidth(GraphBuilder b) =>
			b.Node("Utility/Math").Setting("Operation", "Subtract").FromInput("Width", "A").Set("B", 0.12f).Label("Between the posts");

		/// The bars across the gateway, evenly spaced up it. A gate reads as a gate because you can see through it,
		/// which is also why it is cheap.
		private static GraphBuilder.NodeRef GateBarsOnly(GraphBuilder b)
		{
			GraphBuilder.NodeRef width = LeafWidth(b);
			GraphBuilder.NodeRef bar = Paint(b, b.Node("Geometry/Transform").From(Box(b, Vector3.one), "Mesh", "Geometry")
				.From(b.Node("Utility/Combine XYZ").From(width, "Value", "X").Set("Y", 0.09f).Set("Z", 0.07f), "Vector", "Scale"), "Colour").Label("A bar");
			// A line from the bottom bar to the top one, with a point on it per bar
			GraphBuilder.NodeRef top = b.Node("Utility/Math").Setting("Operation", "Multiply").FromInput("Height", "A").Set("B", 0.92f).Label("The top bar");
			GraphBuilder.NodeRef line = b.Node("Geometry/Transform").From(b.Node("Curve/Curve Line").Set("Start", new Vector3(0, 0.18f, 0)).Set("End", new Vector3(0, 1, 0)), "Curve", "Geometry")
				.From(b.Node("Utility/Combine XYZ").Set("X", 1f).From(top, "Value", "Y").Set("Z", 1f), "Vector", "Scale").Label("Up the gate");
			GraphBuilder.NodeRef points = b.Node("Curve/Curve to Points").Setting("Mode", "Count").From(line, "Geometry", "Curve").FromInput("Bars", "Count").Label("A point per bar");
			// Instance on Points reads the points' own rotation unless a Vector is connected, and a curve's points
			// carry one: without this the bars lie across the gateway instead of along it
			GraphBuilder.NodeRef upright = b.Node("Input/Vector").Set("Value", Vector3.zero).Label("No turn");
			return Realize(b, b.Node("Point/Instance on Points").From(points, "Points", "Points").From(bar, "Geometry", "Instance")
				.From(upright, "Value", "Rotation").Label("The bars"));
		}

		/// The two stiles the bars are held between: the one it hangs on and the one it shuts against
		private static GraphBuilder.NodeRef GateStiles(GraphBuilder b)
		{
			GraphBuilder.NodeRef size = b.Node("Utility/Combine XYZ").Set("X", 0.1f).FromInput("Height", "Y").Set("Z", 0.08f).Label("A stile");
			GraphBuilder.NodeRef lift = b.Node("Utility/Math").Setting("Operation", "Multiply").FromInput("Height", "A").Set("B", 0.5f).Label("Half its height");
			GraphBuilder.NodeRef half = b.Node("Utility/Math").Setting("Operation", "Multiply").From(LeafWidth(b), "Value", "A").Set("B", 0.5f).Label("Out to the stile");
			GraphBuilder.NodeRef Stile(int sign)
			{
				GraphBuilder.NodeRef x = sign > 0 ? half : b.Node("Utility/Math").Setting("Operation", "Multiply").From(half, "Value", "A").Set("B", -1f);
				return Paint(b, b.Node("Geometry/Transform").From(Box(b, Vector3.one), "Mesh", "Geometry").From(size, "Vector", "Scale")
					.From(b.Node("Utility/Combine XYZ").From(x, "Value", "X").From(lift, "Value", "Y"), "Vector", "Translation"), "Colour");
			}

			return Join(b, Stile(1).Label("Hanging stile"), Stile(-1).Label("Shutting stile"));
		}
	}
}
