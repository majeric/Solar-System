using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using GeometryNodes;
using GeometryNodes.Editor;
using static Heliopause.GeometryNodes.Editor.VillageGraphs;

namespace Heliopause.GeometryNodes.Editor
{
	/// The round balcony tower (TowerKit): each part as a graph at one size, the Balcony Tower graph that builds a whole tower from
	/// them in named groups (Core, Storeys &gt; Storey &gt; Balcony &gt; Railing, Stair &gt; Stair Unit &gt; Landing and Flights, Top), and
	/// a sheet of towers put together by BalconyTowerComposer, each part a copy of its one mesh, as they are drawn in batches
	public static class TowerKitGraphs
	{
		private const string Building = "Assets/GeometryNodes/" + TowerKit.Folder + "/Balcony Tower";

		// Flat colours after the grid picture's tower: a pale core, cream or clay slabs, warm timber, pale glass rails, planting
		private static readonly Color CoreColour = new(0.90f, 0.88f, 0.83f);
		private static readonly Color Cream = new(0.95f, 0.93f, 0.87f);
		private static readonly Color CreamUnder = new(0.80f, 0.77f, 0.70f);
		private static readonly Color Clay = new(0.87f, 0.52f, 0.26f);
		private static readonly Color ClayUnder = new(0.70f, 0.41f, 0.21f);
		private static readonly Color RailGlass = new(0.66f, 0.82f, 0.88f, 0f);

		private static readonly Dictionary<string, GeometryGraph> Made = new Dictionary<string, GeometryGraph>();

		[MenuItem("Tools/Geometry Nodes/Create Balcony Tower")]
		private static void Menu() => Debug.Log($"Made {CreateAll()} tower graphs");

		/// Makes (or remakes) every part's graph, then the tower's groups and the tower; returns how many graphs
		public static int CreateAll()
		{
			CityGraphs.EnsureFolder("Assets/GeometryNodes/" + TowerKit.Folder);
			CityGraphs.EnsureFolder(Building);
			Made.Clear();
			Kit("Core", Core);
			Kit("Slab Cream", b => Slab(b, Cream, CreamUnder));
			Kit("Slab Clay", b => Slab(b, Clay, ClayUnder));
			Kit("Rail", Rail);
			Kit("Rail Planted", RailPlanted);
			Kit("Stair Rail", StairRail);
			Kit("Window", Window);
			Kit("Door", Door);
			Kit("Stair Flight", StairFlight);
			Kit("Stair Landing", StairLanding);
			Kit("Stair Turn", StairTurn);
			Kit("Bridge", Bridge);
			Kit("Dome", Dome);
			Kit("Roof Garden", RoofGarden);
			Kit("Shrub", Shrub);
			Grouped("Railing", Railing);
			Grouped("Balcony", Balcony);
			Grouped("Storey", Storey);
			Grouped("Storeys", Storeys);
			Grouped("Top", Top);
			Grouped("Landing", Landing);
			Grouped("Flights", Flights);
			Grouped("Stair Unit", StairUnit);
			Grouped("Stair", Stair);
			Grouped("Core", CoreGroup);
			Made["Balcony Tower"] = GeometryNodesExamples.CreateGraphAt($"{Building}/Balcony Tower.asset", Tower);
			AssetDatabase.SaveAssets();
			return Made.Count;
		}

		public static GeometryGraph Load() => AssetDatabase.LoadAssetAtPath<GeometryGraph>(global::GeometryNodes.GraphFolders.Resolve($"{Building}/Balcony Tower.asset"));

		private static void Kit(string name, System.Action<GraphBuilder> build) => Made[name] = GeometryNodesExamples.CreateGraphAt(TowerKit.Path(TowerKit.Of(name)), build);

		private static void Grouped(string name, System.Action<GraphBuilder> build) => Made[name] = GeometryNodesExamples.CreateGraphAt($"{Building}/{name}.asset", build);

		/// A made graph as a Node Group, labelled by its name
		private static GraphBuilder.NodeRef Use(GraphBuilder b, string name) => b.Node("Group/Node Group").Set("Graph", Made[name]).Label(name);

		/// Planting on the Landscape's plants material, as the Landscape scene draws its trees
		private static GraphBuilder.NodeRef Leaf(GraphBuilder b, GraphBuilder.NodeRef plants) =>
			b.Node("Mesh/Set Material").From(plants, "Geometry", "Geometry").Set("Material Index", 1).Label("Planting");

		/// A low-poly leafy blob (an icosahedron squashed by scale), as the grid picture's planting is
		private static GraphBuilder.NodeRef Leafy(GraphBuilder b, Vector3 at, Vector3 scale, Color colour) => Prim(b, Ico(b, 0.5f, 0), at, colour, scale);

		/// A disc (a cylinder turned to face +z) centred at a place
		private static GraphBuilder.NodeRef Disc(GraphBuilder b, float radius, float depth, Vector3 at, Color colour) =>
			Prim(b, Cyl(b, 12, radius, depth), at, colour, null, new Vector3(90, 0, 0));

		// ---- the parts, each built at the origin

		/// The core: a cylinder of unit radius and height, scaled to the tower
		private static void Core(GraphBuilder b) => b.Output(Prim(b, Cyl(b, 16, 1, 1), new Vector3(0, 0.5f, 0), CoreColour));

		/// A floor slab of unit radius, its top the floor at y = 0: a rounded rim over a smaller, darker underside
		private static void Slab(GraphBuilder b, Color rim, Color under)
		{
			GraphBuilder.NodeRef profile = Text(b, "0,0,0; 0.96,0,0; 1,-0.06,0; 1,-0.26,0; 0.94,-0.32,0; 0,-0.32,0").Label("Rim profile");
			GraphBuilder.NodeRef top = Paint(b, b.Node("Mesh/Revolve").Setting("Axis", "Y").Set("Segments", 20).From(profile, "Curve", "Profile"), "Mesh", rim);
			GraphBuilder.NodeRef soffit = Prim(b, Cyl(b, 20, 0.9f, 0.12f), new Vector3(0, -TowerKit.Slab + 0.06f, 0), under);
			b.Output(Join(b, top, soffit));
		}

		/// A metre of balcony rail along x, its outside to +z: a kerb, a glass panel and a timber handrail at HumanScale.Rail
		private static void Rail(GraphBuilder b) => b.Output(Join(b,
			Box(b, new Vector3(1, 0.1f, 0.12f), new Vector3(0, 0.05f, 0), Cream),
			Box(b, new Vector3(1, 0.9f, 0.03f), new Vector3(0, 0.55f, 0), RailGlass),
			Box(b, new Vector3(1.02f, 0.06f, 0.09f), new Vector3(0, HumanScale.Rail - 0.03f, 0), Timber)));

		/// A metre of the stair's timber rail along x, as the picture's stair has: a handrail, a mid rail, a bottom rail and three
		/// balusters
		private static void StairRail(GraphBuilder b) => b.Output(Join(b,
			Box(b, new Vector3(1.02f, 0.06f, 0.08f), new Vector3(0, HumanScale.Rail - 0.03f, 0), Timber),
			Box(b, new Vector3(1, 0.05f, 0.05f), new Vector3(0, 0.55f, 0), Timber),
			Box(b, new Vector3(1, 0.07f, 0.06f), new Vector3(0, 0.08f, 0), DarkTimber),
			Box(b, new Vector3(0.05f, 0.98f, 0.05f), new Vector3(-0.33f, 0.53f, 0), DarkTimber),
			Box(b, new Vector3(0.05f, 0.98f, 0.05f), new Vector3(0, 0.53f, 0), DarkTimber),
			Box(b, new Vector3(0.05f, 0.98f, 0.05f), new Vector3(0.33f, 0.53f, 0), DarkTimber)));

		/// The rail with a planted trough inside it and greenery hanging over the slab's edge outside
		private static void RailPlanted(GraphBuilder b)
		{
			GraphBuilder.NodeRef trough = Box(b, new Vector3(1, 0.4f, 0.38f), new Vector3(0, 0.2f, -0.26f), Cream);
			GraphBuilder.NodeRef plants = Join(b,
				Leafy(b, new Vector3(-0.22f, 0.55f, -0.26f), new Vector3(0.6f, 0.55f, 0.45f), Vine),
				Leafy(b, new Vector3(0.24f, 0.52f, -0.26f), new Vector3(0.55f, 0.5f, 0.45f), VineLight),
				Leafy(b, new Vector3(0, -0.85f, 0.2f), new Vector3(0.95f, 1.5f, 0.25f), Vine));
			b.Output(Join(b, Use(b, "Rail"), trough, Leaf(b, plants)));
		}

		/// An arched window facing +z, its origin halfway up the storey: the sill at HumanScale.Sill over the floor, the eye in the glass
		private static void Window(GraphBuilder b)
		{
			float sill = HumanScale.Sill - HumanScale.Storey / 2;
			b.Output(Join(b,
				Box(b, new Vector3(1.24f, 1.09f, 0.14f), new Vector3(0, sill + 0.545f, 0), Cream),
				Disc(b, 0.62f, 0.14f, new Vector3(0, sill + 1.1f, 0), Cream),
				Box(b, new Vector3(1, 1.09f, 0.04f), new Vector3(0, sill + 0.545f, 0.07f), Glass),
				Disc(b, 0.5f, 0.04f, new Vector3(0, sill + 1.1f, 0.07f), Glass),
				Box(b, new Vector3(1.4f, 0.08f, 0.26f), new Vector3(0, sill - 0.04f, 0.06f), Cream)));
		}

		/// An arched door facing +z, standing on the floor: the leaf HumanScale.Door high and DoorWidth wide, in a cream surround
		private static void Door(GraphBuilder b)
		{
			float half = HumanScale.DoorWidth / 2, spring = HumanScale.Door - half;
			b.Output(Join(b,
				Box(b, new Vector3(HumanScale.DoorWidth + 0.3f, spring - 0.01f, 0.16f), new Vector3(0, spring / 2 - 0.005f, 0), Cream),
				Disc(b, half + 0.15f, 0.16f, new Vector3(0, spring, 0), Cream),
				Box(b, new Vector3(HumanScale.DoorWidth, spring - 0.01f, 0.06f), new Vector3(0, spring / 2 - 0.005f, 0.09f), DoorWood),
				Disc(b, half, 0.06f, new Vector3(0, spring, 0.09f), DoorWood)));
		}

		/// A timber flight of half a storey running up along +x from the origin: open treads on two stringers, a handrail and a
		/// slatted panel each side
		private static void StairFlight(GraphBuilder b)
		{
			float rise = TowerKit.FlightRise / TowerKit.FlightSteps, run = TowerKit.FlightRun, length = Mathf.Sqrt(run * run + TowerKit.FlightRise * TowerKit.FlightRise);
			GraphBuilder.NodeRef index = b.Node("Input/Index");
			GraphBuilder.NodeRef step = b.Node("Utility/Vector Math").Setting("Operation", "Multiply Add").From(Vec(b, V.Of(index, "Index"), V.Of(index, "Index"), 0f), "Vector", "A")
				.Set("B", new Vector3(HumanScale.Tread, rise, 0)).Set("C", new Vector3(HumanScale.Tread / 2, rise - 0.03f, 0)).Label("Tread's place");
			GraphBuilder.NodeRef spots = b.Node("Mesh/Points").Set("Count", TowerKit.FlightSteps).From(step, "Vector", "Position").Label("A step each tread");
			GraphBuilder.NodeRef tread = Paint(b, b.Node("Mesh/Cube").Set("Size", new Vector3(HumanScale.Tread + 0.02f, 0.06f, TowerKit.FlightWidth)), "Mesh", Timber);
			GraphBuilder.NodeRef treads = b.Node("Point/Instance on Points").From(spots, "Points", "Points").From(tread, "Geometry", "Instance").Label("Treads");

			Vector3 pitch = new Vector3(0, 0, Mathf.Atan2(TowerKit.FlightRise, run) * Mathf.Rad2Deg);
			GraphBuilder.NodeRef side = Join(b,
				Box(b, new Vector3(length, 0.24f, 0.07f), new Vector3(run / 2, TowerKit.FlightRise / 2 - 0.1f, 0), DarkTimber, pitch),
				Box(b, new Vector3(length, 0.06f, 0.08f), new Vector3(run / 2, TowerKit.FlightRise / 2 + 0.95f, 0), Timber, pitch),
				Box(b, new Vector3(length, 0.6f, 0.03f), new Vector3(run / 2, TowerKit.FlightRise / 2 + 0.5f, 0), Timber, pitch)).Label("Stringer, rail and panel");
			GraphBuilder.NodeRef across = b.Node("Curve/Curve Line").Set("Start", new Vector3(0, 0, -TowerKit.FlightWidth / 2 - 0.02f)).Set("End", new Vector3(0, 0, TowerKit.FlightWidth / 2 + 0.02f));
			GraphBuilder.NodeRef sidePoints = b.Node("Curve/Curve to Points").Setting("Mode", "Count").Set("Count", 2).From(across, "Curve", "Curve");
			GraphBuilder.NodeRef sides = b.Node("Point/Instance on Points").From(sidePoints, "Points", "Points").From(side, "Geometry", "Instance")
				.From(b.Node("Input/Vector"), "Value", "Rotation").Label("Both sides");
			b.Output(b.Node("Point/Realize Instances").From(Join(b, treads, sides), "Geometry", "Geometry"));
		}

		/// A floor's landing, centred: a timber deck LandingWidth along x by LandingDepth, its top at y = 0, on four posts a storey
		/// long, railed on its outer (+z) side
		private static void StairLanding(GraphBuilder b)
		{
			float hx = TowerKit.LandingWidth / 2 - 0.08f, hz = TowerKit.LandingDepth / 2 - 0.08f;
			List<GraphBuilder.NodeRef> parts = new List<GraphBuilder.NodeRef>
			{
				Box(b, new Vector3(TowerKit.LandingWidth, 0.12f, TowerKit.LandingDepth), new Vector3(0, -0.06f, 0), Timber),
				b.Node("Geometry/Transform").From(Use(b, "Stair Rail"), "Geometry", "Geometry").Set("Translation", new Vector3(0, 0, TowerKit.LandingDepth / 2 - 0.03f))
					.Set("Scale", new Vector3(TowerKit.LandingWidth, 1, 1)).Label("Outer rail"),
			};
			foreach ((float x, float z) in new[] { (-hx, -hz), (hx, -hz), (-hx, hz), (hx, hz) })
			{
				// Topped inside the deck and footed inside the deck below, overlapping the post there rather than meeting it face to face
				parts.Add(Box(b, new Vector3(0.12f, HumanScale.Storey - 0.02f, 0.12f), new Vector3(x, -0.06f - (HumanScale.Storey - 0.02f) / 2, z), DarkTimber));
			}

			b.Output(Join(b, parts.ToArray()));
		}

		/// The landing where the stair turns: the landing, railed too on its inner side and its far (+x) end
		private static void StairTurn(GraphBuilder b)
		{
			GraphBuilder.NodeRef inner = b.Node("Geometry/Transform").From(Use(b, "Stair Rail"), "Geometry", "Geometry").Set("Translation", new Vector3(0, 0, -TowerKit.LandingDepth / 2 + 0.03f))
				.Set("Rotation", new Vector3(0, 180, 0)).Set("Scale", new Vector3(TowerKit.LandingWidth, 1, 1)).Label("Inner rail");
			GraphBuilder.NodeRef end = b.Node("Geometry/Transform").From(Use(b, "Stair Rail"), "Geometry", "Geometry").Set("Translation", new Vector3(TowerKit.LandingWidth / 2 - 0.03f, 0, 0))
				.Set("Rotation", new Vector3(0, 90, 0)).Set("Scale", new Vector3(TowerKit.EndRail, 1, 1)).Label("End rail");
			b.Output(Join(b, Use(b, "Stair Landing"), inner, end));
		}

		/// A walkway a metre long along +z from the origin (scaled to its length), its deck 3 cm over the floor so it doesn't fight the
		/// slab it starts on, railed both sides
		private static void Bridge(GraphBuilder b)
		{
			List<GraphBuilder.NodeRef> parts = new List<GraphBuilder.NodeRef> { Box(b, new Vector3(1.2f, 0.15f, 1), new Vector3(0, -0.045f, 0.5f), Timber) };
			foreach (float x in new[] { -0.57f, 0.57f })
			{
				parts.Add(Box(b, new Vector3(0.05f, 0.05f, 1), new Vector3(x, 0.55f, 0.5f), Timber));
				parts.Add(Box(b, new Vector3(0.08f, 0.06f, 1), new Vector3(x, HumanScale.Rail, 0.5f), Timber));
			}

			b.Output(Join(b, parts.ToArray()));
		}

		/// The dome on the roof, TopRadius across: a cream shell rising 0.9 of its radius, a ring of round windows, a glass lantern
		private static void Dome(GraphBuilder b)
		{
			float r = TowerKit.TopRadius;
			List<Vector3> points = new List<Vector3> { Vector3.zero, new(r + 0.05f, 0, 0), new(r + 0.05f, 0.3f, 0) };
			for (int k = 1; k <= 6; k++)
			{
				float a = k / 6f * Mathf.PI / 2;
				points.Add(new Vector3(r * Mathf.Cos(a), 0.3f + r * 0.82f * Mathf.Sin(a), 0));
			}

			GraphBuilder.NodeRef profile = Text(b, string.Join("; ", points.Select(p => $"{F(p.x)},{F(p.y)},0"))).Label("Dome profile");
			GraphBuilder.NodeRef shell = Paint(b, b.Node("Mesh/Revolve").Setting("Axis", "Y").Set("Segments", 16).From(profile, "Curve", "Profile"), "Mesh", Cream);
			GraphBuilder.NodeRef spots = b.Node("Point/Rows on Revolve").From(profile, "Curve", "Profile").Set("Rows", 1).Set("Count", 6).Set("From", 0.38f).Set("To", 0.38f)
				.Set("Stagger", false).Set("Offset", 0.02f);
			GraphBuilder.NodeRef portholes = b.Node("Point/Realize Instances").From(b.Node("Point/Instance on Points").From(spots, "Points", "Points")
				.From(Disc(b, 0.55f, 0.08f, Vector3.zero, Glass), "Geometry", "Instance"), "Instances", "Geometry").Label("Round windows");
			GraphBuilder.NodeRef lantern = Prim(b, Cyl(b, 10, 0.55f, 0.35f), new Vector3(0, 0.3f + r * 0.82f, 0), Glass);
			b.Output(Join(b, shell, portholes, lantern));
		}

		/// A roof garden TopRadius across: a planted bed, a small tree and shrubs
		private static void RoofGarden(GraphBuilder b)
		{
			GraphBuilder.NodeRef bed = Join(b, Prim(b, Cyl(b, 16, TowerKit.TopRadius - 0.3f, 0.3f), new Vector3(0, 0.15f, 0), Cream),
				Prim(b, Cyl(b, 16, TowerKit.TopRadius - 0.45f, 0.04f), new Vector3(0, 0.31f, 0), Moss));
			GraphBuilder.NodeRef trunk = Prim(b, Cyl(b, 6, 0.12f, 2.2f), new Vector3(0.6f, 1.4f, -0.4f), DarkTimber);
			GraphBuilder.NodeRef plants = Join(b,
				Leafy(b, new Vector3(0.6f, 2.8f, -0.4f), new Vector3(2.2f, 1.5f, 2.2f), Vine),
				Leafy(b, new Vector3(0.9f, 3.3f, -0.2f), new Vector3(1.4f, 1.0f, 1.4f), VineLight),
				Leafy(b, new Vector3(-1.4f, 0.65f, 0.4f), new Vector3(1.6f, 0.8f, 1.6f), VineLight));
			b.Output(Join(b, bed, trunk, Leaf(b, plants)));
		}

		/// A shrub at a wall's foot
		private static void Shrub(GraphBuilder b) => b.Output(Leaf(b, Join(b,
			Leafy(b, new Vector3(0, 0.45f, 0), new Vector3(1.2f, 0.9f, 1.0f), Vine),
			Leafy(b, new Vector3(0.3f, 0.75f, 0.1f), new Vector3(0.7f, 0.6f, 0.7f), VineLight))));

		// ---- the tower's groups: the composer's layout as nodes, so it can be opened and changed in the graph window

		/// A balcony's rail in straight lengths round a circle, planted and plain at random, with a gap where the bridge leaves
		/// along +z
		private static void Railing(GraphBuilder b)
		{
			b.Parameter("Radius", ValueKind.Float, 4.5f).Parameter("Centre X", ValueKind.Float, 0f).Parameter("Centre Z", ValueKind.Float, 0f).Parameter("Seed", ValueKind.Int, 0);
			GraphBuilder.NodeRef r = M(b, "Subtract", "Radius", 0.15f).Label("Rail's radius");
			GraphBuilder.NodeRef axis = b.Node("Curve/Curve Line").Set("Start", Vector3.zero).Set("End", Vector3.up).Label("Axis");
			GraphBuilder.NodeRef round = b.Node("Point/Rows on Revolve").From(axis, "Curve", "Profile").Set("Rows", 1).Set("Count", TowerKit.RailLengths).Set("From", 0f)
				.Set("To", 0f).Set("Stagger", false).From(r, "Value", "Offset").Label("Round the balcony, pushed out to the rail");
			GraphBuilder.NodeRef moved = b.Node("Geometry/Transform").From(round, "Points", "Geometry").From(Vec(b, "Centre X", 0f, "Centre Z"), "Vector", "Translation");
			GraphBuilder.NodeRef length = M(b, "Multiply", r, 2 * Mathf.Tan(Mathf.PI / TowerKit.RailLengths)).Label("A length");
			GraphBuilder.NodeRef where = b.Node("Utility/Separate XYZ").From(b.Node("Input/Position"), "Position", "Vector");
			GraphBuilder.NodeRef inFront = b.Node("Utility/Compare").Setting("Operation", "Greater Than").From(where, "Z", "A").Set("B", 0f);
			GraphBuilder.NodeRef beside = b.Node("Utility/Compare").Setting("Operation", "Less Than").From(M(b, "Absolute", V.Of(where, "X"), 0f), "Value", "A")
				.From(M(b, "Add", M(b, "Multiply", length, 0.5f), 0.6f), "Value", "B");
			GraphBuilder.NodeRef gap = b.Node("Utility/Boolean Math").From(inFront, "Result", "A").From(beside, "Result", "B").Label("Where the bridge leaves");
			GraphBuilder.NodeRef kept = b.Node("Geometry/Delete Geometry").Setting("Domain", "Point").From(moved, "Geometry", "Geometry").From(gap, "Result", "Selection");
			GraphBuilder.NodeRef planted = b.Node("Geometry/Separate Geometry").Setting("Domain", "Point").From(kept, "Geometry", "Geometry")
				.From(b.Node("Input/Random Value").Setting("Type", "Bool").Set("Probability", TowerKit.Planted).FromInput("Seed", "Seed"), "Value", "Selection");
			GraphBuilder.NodeRef scale = Vec(b, length, 1f, 1f);
			GraphBuilder.NodeRef Lengths(string port, string part) => b.Node("Point/Instance on Points").From(planted, port, "Points").From(Use(b, part), "Geometry", "Instance")
				.From(scale, "Vector", "Scale").Label(part);
			b.Output(Join(b, Lengths("Selection", "Rail Planted"), Lengths("Inverted", "Rail")));
		}

		/// A balcony: the slab (cream or clay) at its centre, its railing, and the bridge out along +z from its edge to the stair's
		/// landing
		private static void Balcony(GraphBuilder b)
		{
			b.Parameter("Centre X", ValueKind.Float, 0f).Parameter("Centre Z", ValueKind.Float, 0f).Parameter("Radius", ValueKind.Float, 4.5f)
				.Parameter("Core Radius", ValueKind.Float, 3.2f).Parameter("Seed", ValueKind.Int, 0).Parameter("Clay", ValueKind.Bool, false);
			GraphBuilder.NodeRef slab = b.Node("Utility/Switch").Setting("Type", "Geometry").FromInput("Clay", "Switch").From(Use(b, "Slab Cream"), "Geometry", "False")
				.From(Use(b, "Slab Clay"), "Geometry", "True").Label("Slab");
			GraphBuilder.NodeRef placed = b.Node("Geometry/Transform").From(slab, "Output", "Geometry").From(Vec(b, "Radius", 1f, "Radius"), "Vector", "Scale")
				.From(Vec(b, "Centre X", 0f, "Centre Z"), "Vector", "Translation").Label("Slab, to size");
			GraphBuilder.NodeRef railing = Use(b, "Railing").FromInput("Radius", "Radius").FromInput("Centre X", "Centre X").FromInput("Centre Z", "Centre Z").FromInput("Seed", "Seed");

			// Where the slab's edge crosses +z, and the bridge from there to the landing
			GraphBuilder.NodeRef edge = M(b, "Add", "Centre Z", M(b, "Square Root", M(b, "Subtract", M(b, "Power", "Radius", 2f), M(b, "Power", "Centre X", 2f)), 0f)).Label("Edge on +z");
			GraphBuilder.NodeRef from = M(b, "Subtract", edge, 0.1f);
			GraphBuilder.NodeRef span = M(b, "Subtract", M(b, "Add", "Core Radius", TowerKit.StairOut), from).Label("To the landing");
			GraphBuilder.NodeRef bridge = b.Node("Geometry/Transform").From(Use(b, "Bridge"), "Geometry", "Geometry").From(Vec(b, 0f, 0f, from), "Vector", "Translation")
				.From(Vec(b, 1f, 1f, span), "Vector", "Scale").Label("Bridge");
			b.Output(Join(b, placed, railing, bridge));
		}

		/// One floor at Level: its balcony swung out to the back half by the seed (never towards the stair), and a door onto the bridge
		private static void Storey(GraphBuilder b)
		{
			b.Parameter("Level", ValueKind.Int, 1).Parameter("Core Radius", ValueKind.Float, 3.2f).Parameter("Seed", ValueKind.Int, 0).Parameter("Clay", ValueKind.Bool, false);
			GraphBuilder.NodeRef draw = b.Node("Input/Random Value").Setting("Type", "Vector").Set("Min Vector", new Vector3(0.4f, 120, 0.9f)).Set("Max Vector", new Vector3(1.6f, 240, 1.3f))
				.FromInput("Level", "ID").FromInput("Seed", "Seed").Label("Offset, side, near depth");
			GraphBuilder.NodeRef choice = b.Node("Utility/Separate XYZ").From(draw, "Value", "Vector");
			GraphBuilder.NodeRef side = M(b, "To Radians", V.Of(choice, "Y"), 0f);
			GraphBuilder.NodeRef x = M(b, "Multiply", V.Of(choice, "X"), M(b, "Sine", side, 0f));
			GraphBuilder.NodeRef z = M(b, "Multiply", V.Of(choice, "X"), M(b, "Cosine", side, 0f));
			GraphBuilder.NodeRef radius = M(b, "Add", M(b, "Add", V.Of(choice, "X"), "Core Radius"), V.Of(choice, "Z")).Label("Balcony radius");
			GraphBuilder.NodeRef balcony = Use(b, "Balcony").From(x, "Value", "Centre X").From(z, "Value", "Centre Z").From(radius, "Value", "Radius").FromInput("Core Radius", "Core Radius")
				.From(M(b, "Add", "Seed", "Level"), "Value", "Seed").FromInput("Clay", "Clay");
			GraphBuilder.NodeRef door = Place(b, Use(b, "Door"), Vec(b, 0f, 0f, M(b, "Subtract", "Core Radius", 0.05f)));
			GraphBuilder.NodeRef height = M(b, "Multiply", "Level", HumanScale.Storey);
			b.Output(b.Node("Geometry/Transform").From(Join(b, balcony, door), "Geometry", "Geometry").From(Vec(b, 0f, height, 0f), "Vector", "Translation").Label("Up to its level"));
		}

		/// The floors over the ground: storeys 1 to 5, each kept while under Floors
		private static void Storeys(GraphBuilder b)
		{
			b.Parameter("Floors", ValueKind.Int, 4).Parameter("Core Radius", ValueKind.Float, 3.2f).Parameter("Seed", ValueKind.Int, 0).Parameter("Clay", ValueKind.Bool, false);
			List<GraphBuilder.NodeRef> floors = new List<GraphBuilder.NodeRef>();
			for (int level = 1; level <= 5; level++)
			{
				GraphBuilder.NodeRef storey = Use(b, "Storey").Set("Level", level).FromInput("Core Radius", "Core Radius").FromInput("Seed", "Seed").FromInput("Clay", "Clay").Label($"Storey {level}");
				GraphBuilder.NodeRef below = b.Node("Utility/Compare").Setting("Operation", "Less Than").Set("A", (float)level).FromInput("Floors", "B");
				floors.Add(b.Node("Utility/Switch").Setting("Type", "Geometry").From(below, "Result", "Switch").From(storey, "Geometry", "True").Label($"Storey {level}, if built"));
			}

			b.Output(Join(b, floors.ToArray()));
		}

		/// The roof at Height: a terrace all round (a balcony on the core's axis) with a dome or a roof garden on it
		private static void Top(GraphBuilder b)
		{
			b.Parameter("Core Radius", ValueKind.Float, 3.2f).Parameter("Height", ValueKind.Float, 12.4f).Parameter("Seed", ValueKind.Int, 0).Parameter("Clay", ValueKind.Bool, false);
			GraphBuilder.NodeRef terrace = Use(b, "Balcony").From(M(b, "Add", "Core Radius", 1.2f), "Value", "Radius").FromInput("Core Radius", "Core Radius").FromInput("Seed", "Seed")
				.FromInput("Clay", "Clay").Label("Roof terrace");
			GraphBuilder.NodeRef s = M(b, "Divide", "Core Radius", TowerKit.TopRadius);
			GraphBuilder.NodeRef dome = b.Node("Geometry/Transform").From(Use(b, "Dome"), "Geometry", "Geometry").From(Vec(b, s, s, s), "Vector", "Scale");
			GraphBuilder.NodeRef garden = b.Node("Geometry/Transform").From(Use(b, "Roof Garden"), "Geometry", "Geometry").From(Vec(b, s, 1f, s), "Vector", "Scale");
			GraphBuilder.NodeRef crown = b.Node("Utility/Switch").Setting("Type", "Geometry").From(Chance(b, 5, 0.6f), "Value", "Switch").From(garden, "Geometry", "False")
				.From(dome, "Geometry", "True").Label("Dome or garden");
			b.Output(b.Node("Geometry/Transform").From(Join(b, terrace, crown), "Geometry", "Geometry").From(Vec(b, 0f, "Height", 0f), "Vector", "Translation").Label("On the roof"));
		}

		/// A floor's landing Out from the axis on +z, railed at the end the flights don't reach (Hand: +1, the flights go to +x)
		private static void Landing(GraphBuilder b)
		{
			b.Parameter("Out", ValueKind.Float, 5.6f).Parameter("Hand", ValueKind.Float, 1f);
			GraphBuilder.NodeRef middle = M(b, "Add", "Out", TowerKit.LandingDepth / 2);
			GraphBuilder.NodeRef deck = Place(b, Use(b, "Stair Landing"), Vec(b, 0f, 0f, middle));
			GraphBuilder.NodeRef end = b.Node("Geometry/Transform").From(Use(b, "Stair Rail"), "Geometry", "Geometry")
				.From(Vec(b, M(b, "Multiply", "Hand", -TowerKit.LandingWidth / 2), 0f, middle), "Vector", "Translation")
				.From(Vec(b, 0f, M(b, "Multiply", "Hand", -90f), 0f), "Vector", "Rotation").Set("Scale", new Vector3(TowerKit.EndRail, 1, 1)).Label("End rail");
			b.Output(Join(b, deck, end));
		}

		/// The storey's two flights, side by side: out from the floor's landing to the turn on the outer lane, back up on the inner
		private static void Flights(GraphBuilder b)
		{
			b.Parameter("Out", ValueKind.Float, 5.6f).Parameter("Hand", ValueKind.Float, 1f);
			float turn = TowerKit.LandingWidth / 2 + TowerKit.FlightRun;
			GraphBuilder.NodeRef outward = b.Node("Geometry/Transform").From(Use(b, "Stair Flight"), "Geometry", "Geometry")
				.From(Vec(b, M(b, "Multiply", "Hand", TowerKit.LandingWidth / 2), 0f, M(b, "Add", "Out", 1.8f)), "Vector", "Translation")
				.From(Vec(b, 0f, M(b, "Multiply", M(b, "Subtract", 1f, "Hand"), 90f), 0f), "Vector", "Rotation").Label("Flight out");
			GraphBuilder.NodeRef back = b.Node("Geometry/Transform").From(Use(b, "Stair Flight"), "Geometry", "Geometry")
				.From(Vec(b, M(b, "Multiply", "Hand", turn), TowerKit.FlightRise, M(b, "Add", "Out", 0.6f)), "Vector", "Translation")
				.From(Vec(b, 0f, M(b, "Multiply", M(b, "Add", 1f, "Hand"), 90f), 0f), "Vector", "Rotation").Label("Flight back");
			b.Output(Join(b, outward, back));
		}

		/// One storey of stair: the floor's landing, the flights, and the turn between them half a storey up
		private static void StairUnit(GraphBuilder b)
		{
			b.Parameter("Out", ValueKind.Float, 5.6f).Parameter("Hand", ValueKind.Float, 1f);
			float turnAt = TowerKit.LandingWidth + TowerKit.FlightRun;
			GraphBuilder.NodeRef turn = b.Node("Geometry/Transform").From(Use(b, "Stair Turn"), "Geometry", "Geometry")
				.From(Vec(b, M(b, "Multiply", "Hand", turnAt), TowerKit.FlightRise, M(b, "Add", "Out", TowerKit.LandingDepth / 2)), "Vector", "Translation")
				.From(Vec(b, 0f, M(b, "Multiply", M(b, "Subtract", 1f, "Hand"), 90f), 0f), "Vector", "Rotation").Label("Turn");
			b.Output(Join(b, Use(b, "Landing").FromInput("Out", "Out").FromInput("Hand", "Hand"), Use(b, "Flights").FromInput("Out", "Out").FromInput("Hand", "Hand"), turn));
		}

		/// The outside stair on +z: a storey of stair for every floor, and the landing at the roof
		private static void Stair(GraphBuilder b)
		{
			b.Parameter("Floors", ValueKind.Int, 4).Parameter("Core Radius", ValueKind.Float, 3.2f).Parameter("Hand", ValueKind.Float, 1f);
			GraphBuilder.NodeRef reach = M(b, "Add", "Core Radius", TowerKit.StairOut).Label("Landings out");
			GraphBuilder.NodeRef levels = b.Node("Mesh/Points").FromInput("Floors", "Count")
				.From(Vec(b, 0f, M(b, "Multiply", V.Of(b.Node("Input/Index"), "Index"), HumanScale.Storey), 0f), "Vector", "Position").Label("Each floor");
			GraphBuilder.NodeRef units = b.Node("Point/Instance on Points").From(levels, "Points", "Points")
				.From(Use(b, "Stair Unit").From(reach, "Value", "Out").FromInput("Hand", "Hand"), "Geometry", "Instance").Label("Storeys of stair");
			GraphBuilder.NodeRef roof = Place(b, Use(b, "Landing").From(reach, "Value", "Out").FromInput("Hand", "Hand"), Vec(b, 0f, M(b, "Multiply", "Floors", HumanScale.Storey), 0f));
			b.Output(b.Node("Point/Realize Instances").From(Join(b, units, roof), "Geometry", "Geometry"));
		}

		/// The core: its cylinder Floors storeys high, arched windows in threes on every floor (each row turned half a step), the door
		/// at the stair's foot and shrubs round it
		private static void CoreGroup(GraphBuilder b)
		{
			b.Parameter("Core Radius", ValueKind.Float, 3.2f).Parameter("Floors", ValueKind.Int, 4);
			GraphBuilder.NodeRef height = M(b, "Multiply", "Floors", HumanScale.Storey);
			GraphBuilder.NodeRef core = b.Node("Geometry/Transform").From(Use(b, "Core"), "Geometry", "Geometry").From(Vec(b, "Core Radius", height, "Core Radius"), "Vector", "Scale");
			GraphBuilder.NodeRef face = b.Node("Curve/Curve Line").From(Vec(b, "Core Radius", 0f, 0f), "Vector", "Start").From(Vec(b, "Core Radius", height, 0f), "Vector", "End").Label("Wall");
			GraphBuilder.NodeRef rows = b.Node("Point/Rows on Revolve").From(face, "Curve", "Profile").FromInput("Floors", "Rows").Set("Count", 3).Set("From", 0f).Set("To", 1f)
				.Set("Stagger", true).Set("Offset", 0f).Label("A row a floor");
			GraphBuilder.NodeRef windows = b.Node("Point/Instance on Points").From(rows, "Points", "Points").From(Use(b, "Window"), "Geometry", "Instance").Label("Windows");
			GraphBuilder.NodeRef foot = b.Node("Point/Rows on Revolve").From(face, "Curve", "Profile").Set("Rows", 1).Set("Count", 6).Set("From", 0f).Set("To", 0f)
				.Set("Stagger", false).Set("Offset", 0.6f).Label("Round the foot");
			GraphBuilder.NodeRef shrubs = b.Node("Point/Instance on Points").From(foot, "Points", "Points").From(Use(b, "Shrub"), "Geometry", "Instance").Label("Shrubs");
			GraphBuilder.NodeRef door = Place(b, Use(b, "Door"), Vec(b, 0f, 0f, M(b, "Subtract", "Core Radius", 0.05f)));
			b.Output(b.Node("Point/Realize Instances").From(Join(b, core, windows, shrubs, door), "Geometry", "Geometry"));
		}

		/// The round balcony tower: Seed picks the floors, the core's radius, the stair's hand, the slabs' colour, each balcony and the
		/// top. Its stair is on +z
		private static void Tower(GraphBuilder b)
		{
			b.Parameter("Seed", ValueKind.Int, 1);
			GraphBuilder.NodeRef floors = Rnd(b, 1, 3, 6, "Int").Label("Floors");
			GraphBuilder.NodeRef radius = Rnd(b, 2, 2.8f, 3.6f).Label("Core radius");
			GraphBuilder.NodeRef hand = b.Node("Utility/Switch").From(Chance(b, 3, 0.5f), "Value", "Switch").Set("False", -1f).Set("True", 1f).Label("Stair's hand");
			GraphBuilder.NodeRef clay = Chance(b, 4, 0.4f).Label("Clay slabs");
			GraphBuilder.NodeRef core = Use(b, "Core").From(radius, "Value", "Core Radius").From(floors, "Value", "Floors");
			GraphBuilder.NodeRef storeys = Use(b, "Storeys").From(floors, "Value", "Floors").From(radius, "Value", "Core Radius").FromInput("Seed", "Seed").From(clay, "Value", "Clay");
			GraphBuilder.NodeRef stair = Use(b, "Stair").From(floors, "Value", "Floors").From(radius, "Value", "Core Radius").From(hand, "Output", "Hand");
			GraphBuilder.NodeRef top = Use(b, "Top").From(radius, "Value", "Core Radius").From(M(b, "Multiply", floors, HumanScale.Storey), "Value", "Height")
				.FromInput("Seed", "Seed").From(clay, "Value", "Clay");
			b.Output(b.Node("Geometry/Box Collider").From(Join(b, core, storeys, stair, top), "Geometry", "Geometry").Set("Name", "Balcony Tower").Label("Collider"));
		}

		// ---- the sheet

		/// The sheet's towers are turned so the stair stands at the side, as the pictures show it
		private static readonly Quaternion SheetTurn = Quaternion.Euler(0, 70, 0);

		/// Tiles into dir: the tower from its graph, then towers the composer put together from the kit; returns a line a tile, then
		/// each part's triangles
		public static string Shoot(string dir, int seeds = 8)
		{
			Directory.CreateDirectory(dir);
			GeometryOutput.MeshPart[][] meshes = Enumerable.Range(0, TowerKit.Names.Length).Select(i =>
			{
				GeometryOutput output = AssetDatabase.LoadAssetAtPath<GeometryGraph>(global::GeometryNodes.GraphFolders.Resolve(TowerKit.Path(i))).Build(new Dictionary<string, object>());
				return output.Meshes.Concat(output.Parts.SelectMany(p => p.Meshes)).ToArray();
			}).ToArray();
			Material[] slots =
			{
				GeometryOutput.DefaultMaterial, AssetDatabase.LoadAssetAtPath<Material>("Assets/GeometryNodes/Landscape/Terrain/Landscape Plants.mat"),
				AssetDatabase.LoadAssetAtPath<Material>("Assets/GeometryNodes/Landscape/Terrain/Landscape Earth.mat"),
			};
			GeometryOutput graphed = Load().Build(new Dictionary<string, object> { ["Seed"] = 1 });
			List<string> said = new List<string>
			{
				FarmFormGraphs.Tile(dir, "Balcony-Tower-graph-s1", 20, 20, root =>
				{
					root.localRotation = SheetTurn;
					graphed.Build(root, null, colliders: false);
				}),
			};
			for (int seed = 1; seed <= seeds; seed++)
			{
				List<TownPiece> pieces = new List<TownPiece>();
				BalconyTowerComposer.Compose(seed, pieces);
				string line = FarmFormGraphs.Tile(dir, $"Balcony-Tower-s{seed}", 20, 20, root =>
				{
					root.localRotation = SheetTurn;
					PlaceParts(root, pieces, meshes, slots);
				});
				said.Add($"{line}, {pieces.Count} pieces of {pieces.Select(p => p.Part).Distinct().Count()} parts");
			}

			for (int i = 0; i < TowerKit.Names.Length; i++)
			{
				said.Add($"part {TowerKit.Names[i]}: {meshes[i].Sum(m => m.Mesh.triangles.Length / 3)} tris");
			}

			return string.Join("\n", said);
		}

		private static void PlaceParts(Transform root, List<TownPiece> pieces, GeometryOutput.MeshPart[][] meshes, Material[] slots)
		{
			foreach (TownPiece piece in pieces)
			{
				foreach (GeometryOutput.MeshPart part in meshes[piece.Part])
				{
					GameObject go = new GameObject(TowerKit.Names[piece.Part]);
					go.transform.SetParent(root, false);
					go.transform.localPosition = piece.At;
					go.transform.localRotation = Quaternion.Euler(0, piece.Turn, 0);
					go.transform.localScale = piece.Scale;
					go.AddComponent<MeshFilter>().sharedMesh = part.Mesh;
					go.AddComponent<MeshRenderer>().sharedMaterial = part.Material >= 0 && part.Material < slots.Length && slots[part.Material] ? slots[part.Material] : GeometryOutput.DefaultMaterial;
				}
			}
		}
	}
}
