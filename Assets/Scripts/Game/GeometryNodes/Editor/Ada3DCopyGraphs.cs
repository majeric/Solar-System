using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEditor;
using UnityEngine;
using GeometryNodes;
using GeometryNodes.Editor;
using NodeRef = GeometryNodes.GraphBuilder.NodeRef;

namespace Heliopause.GeometryNodes.Editor
{
	/// Buildings built again from the nodes Ada3D has too, so Ada3D's converter takes them whole and Majeric can open
	/// and change them there (Majeric, 2026-11-17: "Agents copy, you refine"; plan:
	/// docs/geometry-nodes/ada3d-building-kits-plan.md). The game's own building nodes (Footprint, Floors, Doors) are
	/// code Ada3D hasn't got, so here each is a small group of plain nodes that makes the same shape. A copy stands at
	/// the origin on flat ground, facing +Z, at its own size: it has no plot, foundation or colliders, and what the
	/// seed chose in the original (the crescent's curve, its white) is an input. The graphs are saved under
	/// Assets/Ada3D/Sources, out of the game's models: they are what the converter reads, and once a model is in
	/// Ada3D its document there is the one to change. Tools > Ada3D > Create Copy Graphs.
	public static class Ada3DCopyGraphs
	{
		public const string Folder = "Assets/Ada3D/Sources";

		[MenuItem("Tools/Ada3D/Create Copy Graphs")]
		private static void Menu()
		{
			CreateAll();
			AssetDatabase.SaveAssets();
		}

		/// Makes (or remakes, keeping their asset ids) every copy; returns them by name
		public static Dictionary<string, GeometryGraph> CreateAll()
		{
			Dictionary<string, GeometryGraph> all = new Dictionary<string, GeometryGraph>
			{
				["Civic Hall"] = GeometryNodesExamples.CreateGraphAt($"{Folder}/Buildings/Civic/Civic Hall.asset", CivicHall),
			};
			foreach ((string name, Action<GraphBuilder> build) in TownKitParts)
			{
				all[name] = GeometryNodesExamples.CreateGraphAt($"{Folder}/Kit Parts/Town Kit/{name}.asset", build);
			}

			foreach ((string name, Action<GraphBuilder> build) in Heroes)
			{
				all[name] = GeometryNodesExamples.CreateGraphAt($"{Folder}/Buildings/Civic/{name}.asset", build);
			}

			return all;
		}

		// ---- The settlements' heroes (Layout/Heroes: a village's chapel is the Pavilion, its well the Fountain, a town's clock
		// tower the Lookout), after CivicGraphs. They were plain nodes already but for the plot, the seed and the door; what the
		// seed chose is an input here

		private static readonly (string Name, Action<GraphBuilder> Build)[] Heroes = { ("Pavilion", Pavilion), ("Fountain", Fountain), ("Lookout", Lookout) };

		/// CivicGraphs.Pavilion: a stone base, eight white columns, a white ring and a faceted white dome, a step at the front
		private static void Pavilion(GraphBuilder b)
		{
			b.Parameter("Size", ValueKind.Float, 1f, 0.9f, 1.1f, true, "The whole pavilion's size: 1 is 5 m in radius");
			b.Parameter("Colour", ValueKind.Color, CivicGraphs.White, tooltip: "The dome's white");
			const float r = 5;
			NodeRef columns = b.Node("Group/Node Group").Set("Graph", Group("Columns", g =>
			{
				List<NodeRef> all = new List<NodeRef>();
				for (int k = 0; k < 8; k++)
				{
					float a = (k + 0.5f) * Mathf.PI / 4;
					all.Add(Frustum(g, 0.25f, 0.22f, 0.4f, 3.6f, 6, CivicGraphs.White, Mathf.Cos(a) * (r - 0.8f), Mathf.Sin(a) * (r - 0.8f)));
				}

				g.Output(Join(g, all.ToArray()));
			})).Label("Eight columns");
			NodeRef dome = b.Node("Group/Node Group").Set("Graph", Group("Facet Dome", FacetDome)).FromInput("Colour", "Colour").Label("Faceted dome");
			NodeRef pavilion = Join(b,
				Frustum(b, r, r, 0, 0.4f, 16, CivicGraphs.Stone).Label("Stone base"),
				Paint(b, T(b, b.Node("Mesh/Cube").Set("Size", new Vector3(2.4f, 0.2f, 0.7f)), new Vector3(0, 0.1f, r + 0.3f)), CivicGraphs.Stone).Label("Step"),
				columns,
				Frustum(b, r, r, 3.6f, 4.1f, 16, CivicGraphs.White).Label("Ring"),
				T(b, dome, new Vector3(0, 4.1f, 0), new Vector3(r * 0.95f, r * 0.55f, r * 0.95f)));
			b.Output(b.Node("Geometry/Transform").From(pavilion, "Geometry", "Geometry").From(Vec(b, "Size", "Size", "Size"), "Vector", "Scale").Label("To size"));
		}

		/// CivicGraphs.FacetDome, whole: a quarter circle in four rows turned round y into a dome of flat facets, radius 1 and 1
		/// high, closed under and sunk a hair so it is a solid of its own on whatever it sits on
		private static void FacetDome(GraphBuilder b)
		{
			b.Parameter("Colour", ValueKind.Color, CivicGraphs.White);
			const float sink = 0.01f;
			List<string> points = new List<string> { Fmt(0, -sink, 0) };
			for (int j = 0; j <= 4; j++)
			{
				points.Add(Fmt(Mathf.Cos(j * Mathf.PI / 8), Mathf.Sin(j * Mathf.PI / 8) - sink, 0));
			}

			NodeRef profile = b.Node("Curve/Curve From Points").Setting("Cyclic", true).Set("Points", string.Join("; ", points)).Label("Quarter circle, four rows, and its base");
			NodeRef dome = b.Node("Mesh/Revolve").Setting("Axis", "Y").Set("Segments", 16).From(profile, "Curve", "Profile");
			b.Output(Paint(b, dome, "Colour"));
		}

		/// CivicGraphs.Fountain: a stone basin of water, a pedestal, an upper bowl with water and a finial
		private static void Fountain(GraphBuilder b)
		{
			b.Parameter("Size", ValueKind.Float, 1f, 0.87f, 1.13f, true, "How wide the fountain is: 1 is 3 m in radius");
			const float r = 3;
			NodeRef basin = b.Node("Group/Node Group").Set("Graph", Group("Basin", g => g.Output(Join(g,
				Ring(g, r - 0.4f, r, 0, 0.6f, 20, CivicGraphs.Stone).Label("Basin wall"),
				Frustum(g, r - 0.35f, r - 0.35f, 0, 0.1f, 20, CivicGraphs.Stone).Label("Basin floor"),
				Frustum(g, r - 0.4f, r - 0.4f, 0.4f, 0.45f, 20, CivicGraphs.Water).Label("Water"))))).Label("Basin");
			NodeRef bowl = b.Node("Group/Node Group").Set("Graph", Group("Bowl", g => g.Output(Join(g,
				Frustum(g, 0.5f, 0.4f, 0.45f, 1.8f, 8, CivicGraphs.Stone).Label("Pedestal"),
				Frustum(g, 0.4f, 1.6f, 1.8f, 2.1f, 10, CivicGraphs.Stone).Label("Upper bowl"),
				Frustum(g, 1.5f, 1.5f, 2.1f, 2.14f, 10, CivicGraphs.Water).Label("Bowl water"),
				Frustum(g, 0.25f, 0.1f, 2.1f, 2.9f, 6, CivicGraphs.Stone).Label("Finial"))))).Label("Pedestal, bowl and finial");
			b.Output(b.Node("Geometry/Transform").From(Join(b, basin, bowl), "Geometry", "Geometry").From(Vec(b, "Size", 1f, "Size"), "Vector", "Scale").Label("To size"));
		}

		/// CivicGraphs.Lookout: four slender white legs leaning in from a stone pad to a core, a round platform with a cyan glass
		/// railing and a cyan rim, a door in the core
		private static void Lookout(GraphBuilder b)
		{
			b.Parameter("Platform Height", ValueKind.Float, 16.5f, 14f, 19f, true, "How high the platform stands, in metres");
			NodeRef legs = b.Node("Group/Node Group").Set("Graph", Group("Leaning Legs", g =>
			{
				g.Parameter("Height", ValueKind.Float, 16.5f);
				NodeRef lines = g.Node("Geometry/Join Geometry").Label("Leg lines");
				for (int k = 0; k < 4; k++)
				{
					float a = k * Mathf.PI / 2 + Mathf.PI / 4;
					Vector3 foot = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 3.6f;
					lines.From(g.Node("Curve/Curve Line").Set("Start", foot).From(Vec(g, foot.x * 0.35f, "Height", foot.z * 0.35f), "Vector", "End"), "Curve", "Geometry " + (k + 1));
				}

				NodeRef round = g.Node("Curve/Curve Circle").Setting("Plane", "XY").Set("Radius", 0.17f).Set("Resolution", 6);
				g.Output(Paint(g, g.Node("Curve/Curve to Mesh").Set("Fill Caps", true).From(lines, "Geometry", "Curve").From(round, "Curve", "Profile Curve"), CivicGraphs.White));
			})).FromInput("Platform Height", "Height").Label("Leaning legs");
			NodeRef core = Paint(b, b.Node("Geometry/Transform").From(b.Node("Mesh/Cylinder").Set("Vertices", 10).Set("Radius", 1f).FromInput("Platform Height", "Depth"), "Mesh", "Geometry")
				.From(Vec(b, 0f, M(b, "Multiply", "Platform Height", 0.5f), 0f), "Vector", "Translation"), CivicGraphs.White).Label("Core");
			NodeRef deck = b.Node("Group/Node Group").Set("Graph", Group("Platform", g => g.Output(Join(g,
				Frustum(g, 3.2f, 3.2f, 0, 0.4f, 16, CivicGraphs.White).Label("Deck"),
				Ring(g, 3.14f, 3.19f, 0.4f, 1.4f, 16, CivicGraphs.Railing).Label("Glass railing"),
				Ring(g, 3.08f, 3.3f, 1.4f, 1.5f, 16, CivicGraphs.Accent).Label("Rim"))))).Label("Platform, railing, rim");
			NodeRef platform = b.Node("Geometry/Transform").From(deck, "Geometry", "Geometry").From(Vec(b, 0f, "Platform Height", 0f), "Vector", "Translation").Label("Up at its height");
			NodeRef door = T(b, b.Node("Group/Node Group").Set("Graph", Group("Door", g => Door(g, 1.2f, 2.5f))).Label("Door"), new Vector3(0, 0.3f, 1.05f));
			b.Output(Join(b, legs, core, platform, Frustum(b, 4, 4, 0, 0.3f, 12, CivicGraphs.Stone).Label("Stone pad"), door));
		}

		private static string Fmt(params float[] values) => string.Join(",", values.Select(v => v.ToString("0.####", CultureInfo.InvariantCulture)));

		/// CivicGraphs.Frustum: n sides from radius r0 at y0 to r1 at y1, capped, centred on (x, z)
		private static NodeRef Frustum(GraphBuilder b, float r0, float r1, float y0, float y1, int n, Color colour, float x = 0, float z = 0) =>
			Paint(b, T(b, b.Node("Mesh/Cone").Set("Vertices", n).Set("Radius Bottom", r0).Set("Radius Top", r1).Set("Depth", y1 - y0), new Vector3(x, (y0 + y1) / 2, z)), colour);

		/// CivicGraphs.Ring: a ring wall from radius rIn to rOut, y0 to y1: a rectangle turned round y, so it is closed
		private static NodeRef Ring(GraphBuilder b, float rIn, float rOut, float y0, float y1, int n, Color colour)
		{
			NodeRef section = b.Node("Curve/Curve From Points").Setting("Cyclic", true).Set("Points", string.Join("; ", Fmt(rIn, y0, 0), Fmt(rOut, y0, 0), Fmt(rOut, y1, 0), Fmt(rIn, y1, 0)));
			return Paint(b, b.Node("Mesh/Revolve").Setting("Axis", "Y").Set("Segments", n).From(section, "Curve", "Profile"), colour);
		}

		// ---- The Town Kit (TownKit): each part a small fixed mesh, drawn in batches. A wall's section is a line of points typed
		// into one node, so changing a section in Ada3D changes that part's shape there

		private const float KitStorey = HumanScale.Storey, KitCorner = TownKit.CornerRadius;
		private static readonly Color KitWash = new Color(0.96f, 0.90f, 0.79f), KitLime = new Color(0.95f, 0.93f, 0.87f), KitRailGlass = new Color(0.66f, 0.82f, 0.88f, 0.05f);
		private static readonly Color KitWhite = FloorsNode.White, KitGlass = FormKit.Glass;

		/// How far a swept part runs past each of its ends, as the kit's own parts do, so neighbours lap and no crack shows between them
		private const float KitLap = 0.01f;

		/// The sections (out from the wall's line, height), closed as TownKit.Solid closes them: a band's and a wall's back 5 cm
		/// behind their rearmost line, a rim's straight down from its back
		private static readonly (float Out, float Y)[] BandSection =
		{
			(0f, 0f), (0.18f, 0f), (0.3f, 0.1f), (0.3f, 0.3f), (0.18f, 0.4f), (0f, 0.4f), (0f, 0.4f + HumanScale.Sill), (-0.2f, 0.4f + HumanScale.Sill), (-0.2f, KitStorey),
			(-0.25f, KitStorey), (-0.25f, 0f),
		};

		private static readonly (float Out, float Y)[] WallSection = { (0.14f, 0f), (0.14f, 0.3f), (0f, 0.3f), (0f, KitStorey), (-0.05f, KitStorey), (-0.05f, 0f) };
		private static readonly (float Out, float Y)[] RimSection = { (0f, 0f), (0.18f, 0f), (0.3f, 0.1f), (0.3f, 0.3f), (0.18f, TownKit.RimHeight), (-0.75f, TownKit.RimHeight), (-0.75f, 0f) };
		private static readonly (float Out, float Y)[] RailSection = { (0f, 0f), (0f, HumanScale.Rail), (-0.05f, HumanScale.Rail), (-0.05f, 0f) };

		private static readonly (string Name, Action<GraphBuilder> Build)[] TownKitParts =
		{
			("Band Straight", b => Swept(b, BandSection, false, (g, at) => BandPaint(b, g, at, KitWhite))),
			("Band Corner", b => Swept(b, BandSection, true, (g, at) => BandPaint(b, g, at, KitWhite))),
			("Wash Straight", b => Swept(b, BandSection, false, (g, at) => BandPaint(b, g, at, KitWash))),
			("Wash Corner", b => Swept(b, BandSection, true, (g, at) => BandPaint(b, g, at, KitWash))),
			("Wall Straight", b => Swept(b, WallSection, false, (g, at) => WallPaint(b, g, at))),
			("Wall Corner", b => Swept(b, WallSection, true, (g, at) => WallPaint(b, g, at))),
			("Rim Straight", b => Swept(b, RimSection, false, (g, at) => Paint(b, g, KitWhite))),
			("Rim Corner", b => Swept(b, RimSection, true, (g, at) => Paint(b, g, KitWhite))),
			("Rail Straight", b => Swept(b, RailSection, false, (g, at) => Paint(b, g, KitRailGlass))),
			("Rail Corner", b => Swept(b, RailSection, true, (g, at) => Paint(b, g, KitRailGlass))),
		};

		/// Where a face is on a swept section: how far out from the wall's line, how high, and which way it faces (out, up)
		private readonly struct Across
		{
			public readonly NodeRef Out, Y, FacesOut, FacesUp;

			public Across(NodeRef outFrom, NodeRef y, NodeRef facesOut, NodeRef facesUp)
			{
				Out = outFrom;
				Y = y;
				FacesOut = facesOut;
				FacesUp = facesUp;
			}
		}

		/// A section swept into a kit part and painted: a metre along x, centred, facing +z (TownKit.Straight), or a quarter turn
		/// from facing +z to facing +x about the origin, the wall's line CornerRadius out (TownKit.Corner)
		private static void Swept(GraphBuilder b, (float Out, float Y)[] section, bool corner, Func<NodeRef, Across, NodeRef> paint)
		{
			string points = string.Join("; ", section.Select(p => string.Format(CultureInfo.InvariantCulture, "0,{0},{1}", p.Y, p.Out + (corner ? KitCorner : 0))));
			NodeRef curve = b.Node("Curve/Curve From Points").Set("Points", points).Setting("Cyclic", true).Label("Section: up and out");
			NodeRef solid = b.Node("Group/Node Group").Set("Graph", corner ? Group("Quarter Turn", QuarterTurn) : Group("A Metre Along", MetreAlong)).From(curve, "Curve", "Section")
				.Label(corner ? "Swept a quarter turn" : "Swept a metre");
			NodeRef place = b.Node("Utility/Separate XYZ").From(b.Node("Input/Position"), "Position", "Vector").Label("Where a face is");
			NodeRef facing = b.Node("Utility/Separate XYZ").From(b.Node("Input/Normal"), "Normal", "Vector").Label("Which way it faces");
			Across at;
			if (corner)
			{
				NodeRef radius = M(b, "Square Root", M(b, "Add", M(b, "Multiply", V.Of(place, "X"), V.Of(place, "X")), M(b, "Multiply", V.Of(place, "Z"), V.Of(place, "Z"))), 0f)
					.Label("From the corner's centre");
				NodeRef outward = M(b, "Divide", M(b, "Add", M(b, "Multiply", V.Of(facing, "X"), V.Of(place, "X")), M(b, "Multiply", V.Of(facing, "Z"), V.Of(place, "Z"))), radius)
					.Label("Facing out");
				at = new Across(M(b, "Subtract", radius, KitCorner).Label("Out from the wall's line"), M(b, "Add", V.Of(place, "Y"), 0f), outward, M(b, "Add", V.Of(facing, "Y"), 0f));
			}
			else
			{
				at = new Across(M(b, "Add", V.Of(place, "Z"), 0f).Label("Out from the wall's line"), M(b, "Add", V.Of(place, "Y"), 0f), M(b, "Add", V.Of(facing, "Z"), 0f),
					M(b, "Add", V.Of(facing, "Y"), 0f));
			}

			b.Output(paint(solid, at));
		}

		/// A section (a closed curve in the YZ plane) as a solid a metre long and a lap over at each end, centred on x. Fill Curve
		/// faces a section drawn up and out towards -x, and Extrude Faces carries it that way, so the solid is moved back along +x
		private static void MetreAlong(GraphBuilder b)
		{
			b.Parameter("Section", ValueKind.Geometry, null);
			NodeRef end = b.Node("Curve/Fill Curve").FromInput("Section", "Curve").Label("One end");
			NodeRef along = b.Node("Mesh/Extrude Faces").From(end, "Mesh", "Mesh").Set("Offset Scale", 1 + 2 * KitLap).Label("A metre along");
			NodeRef other = b.Node("Mesh/Flip Faces").From(end, "Mesh", "Mesh").Label("The other end");
			b.Output(b.Node("Geometry/Transform").From(Join(b, along, other), "Geometry", "Geometry").Set("Translation", new Vector3(0.5f + KitLap, 0, 0)).Label("Centred"));
		}

		/// A section (a closed curve in the YZ plane, CornerRadius out) turned a quarter about the up axis, its two ends closed
		private static void QuarterTurn(GraphBuilder b)
		{
			b.Parameter("Section", ValueKind.Geometry, null);
			NodeRef turned = b.Node("Mesh/Revolve").Setting("Axis", "Y").Set("Segments", 4).Set("Angle", 90f).FromInput("Section", "Profile");
			// Each end is carried a lap past the turn and closed there. Fill Curve faces the section towards -x, which is back
			// along the wall at the start; flipped and turned with the corner, it faces on past the far end
			NodeRef end = b.Node("Curve/Fill Curve").FromInput("Section", "Curve").Label("An end");
			NodeRef start = b.Node("Mesh/Extrude Faces").From(end, "Mesh", "Mesh").Set("Offset Scale", KitLap).Label("The start, a lap back along the wall");
			NodeRef flipped = b.Node("Mesh/Flip Faces").From(end, "Mesh", "Mesh");
			NodeRef far = b.Node("Geometry/Transform").From(b.Node("Mesh/Extrude Faces").From(flipped, "Mesh", "Mesh").Set("Offset Scale", KitLap), "Mesh", "Geometry")
				.Set("Rotation", new Vector3(0, 90, 0)).Label("The far end, a lap past the turn");
			b.Output(Join(b, turned, start, far));
		}

		private static NodeRef Is(GraphBuilder b, V a, string operation, float than) => a.To(b.Node("Utility/Compare").Setting("Operation", operation), "A").Set("B", than);

		private static NodeRef Both(GraphBuilder b, NodeRef a, NodeRef c) => b.Node("Utility/Boolean Math").Setting("Operation", "And").From(a, "Result", "A").From(c, "Result", "B");

		private static NodeRef Either(GraphBuilder b, NodeRef a, NodeRef c) => b.Node("Utility/Boolean Math").Setting("Operation", "Or").From(a, "Result", "A").From(c, "Result", "B");

		private static NodeRef PaintWhere(GraphBuilder b, NodeRef geometry, NodeRef where, Color colour, string label) =>
			b.Node("Mesh/Set Color").From(geometry, GeoOrValue(geometry), "Geometry").From(where, "Result", "Selection").Set("Color", colour).Label(label);

		/// A band's colours: the wall's, white on the faces that close it (back, top and the foot behind the wall's line) and glass
		/// on the face set in above the sill
		private static NodeRef BandPaint(GraphBuilder b, NodeRef solid, Across at, Color wall)
		{
			NodeRef painted = Paint(b, solid, wall);
			NodeRef back = Is(b, at.FacesOut, "Less Than", -0.5f);
			NodeRef top = Both(b, Is(b, at.Y, "Greater Than", KitStorey - 0.01f), Is(b, at.FacesUp, "Greater Than", 0.5f));
			NodeRef foot = Both(b, Is(b, at.FacesUp, "Less Than", -0.5f), Is(b, at.Out, "Less Than", 0f));
			painted = PaintWhere(b, painted, Either(b, back, Either(b, top, foot)), KitWhite, "White where it is closed");
			return PaintWhere(b, painted, Both(b, Is(b, at.Out, "Less Than", -0.1f), Is(b, at.FacesOut, "Greater Than", 0.5f)), KitGlass, "Glass above the sill");
		}

		/// A wall's colours: white, with its foot (the step out at the ground and the ledge on it) in lime
		private static NodeRef WallPaint(GraphBuilder b, NodeRef solid, Across at)
		{
			NodeRef low = Both(b, Is(b, at.Y, "Greater Than", 0.01f), Is(b, at.Y, "Less Than", 0.31f));
			NodeRef proud = Both(b, Is(b, at.Out, "Greater Than", 0.01f), Either(b, Is(b, at.FacesOut, "Greater Than", 0.5f), Is(b, at.FacesUp, "Greater Than", 0.5f)));
			return PaintWhere(b, Paint(b, solid, KitWhite), Both(b, low, proud), KitLime, "Lime foot");
		}

		// ---- Civic Hall (CivicGraphs.CivicHall): a glass crescent of two floors on a planted terrace, three doors, a
		// clerestory of dark glass and a sweeping planted roof on slender columns

		private const float Base = 0.9f, Storey = FloorsNode.FloorHeight, Slab = 0.5f, HallTop = Base + 2 * Storey + Slab, RoofLow = HallTop + 1.2f, RoofHigh = HallTop + 2;
		private const float HallWidth = 26, HallDepth = 10, HallBack = -3.5f;

		private static void CivicHall(GraphBuilder b)
		{
			b.Parameter("Sag", ValueKind.Float, 5.5f, 4.5f, 6.5f, true, "How far the crescent curves, in metres");
			b.Parameter("Colour", ValueKind.Color, CivicGraphs.White, tooltip: "The white of the slabs, the terrace and the roof");
			GeometryGraph mesh = Group("Band", BandMesh);
			GeometryGraph slab = Group("Band Slab", g => BandSlab(g, mesh));
			GeometryGraph bush = Group("Bush", Bush);
			GeometryGraph crescent = Group("On the Crescent", OnTheCrescent);
			NodeRef hall = Use(b, Group("Hall", g => Hall(g, slab)), "Hall", ("Sag", "Sag"), ("Colour", "Colour"));
			NodeRef terrace = Use(b, Group("Terrace", g => Terrace(g, slab, bush, crescent)), "Terrace", ("Sag", "Sag"), ("Colour", "Colour"));
			NodeRef roof = Use(b, Group("Roof", g => Roof(g, mesh, slab, bush, crescent)), "Roof", ("Sag", "Sag"), ("Colour", "Colour"));
			b.Output(Join(b, terrace, hall, roof));
		}

		/// The glass crescent: two floors, the roof's rim, the clerestory over it and three doors on its front
		private static void Hall(GraphBuilder b, GeometryGraph slab)
		{
			b.Parameter("Sag", ValueKind.Float, 5.5f);
			b.Parameter("Colour", ValueKind.Color, CivicGraphs.White);
			GeometryGraph rim = Group("Slab Rim", g => SlabRim(g, slab));
			GeometryGraph floor = Group("Floor", g => Floor(g, slab, rim));
			GeometryGraph onBand = Group("Set on the Band", SetOnTheBand);
			NodeRef ground = Use(b, floor, "Ground floor", ("Sag", "Sag"), ("Y", Base), ("Colour", "Colour"));
			NodeRef upper = Use(b, floor, "Upper floor", ("Sag", "Sag"), ("Y", Base + Storey), ("Colour", "Colour"));
			NodeRef top = Use(b, rim, "Roof rim", ("Width", HallWidth), ("Depth", HallDepth), ("Sag", "Sag"), ("Y", Base + 2 * Storey), ("Forward", HallBack), ("Colour", "Colour"));
			NodeRef clerestory = Use(b, slab, "Clerestory", ("Width", 23.4f), ("Depth", 6f), ("Sag", "Sag"), ("Bottom", HallTop), ("Top", RoofLow), ("Forward", HallBack),
				("Colour", CivicGraphs.DarkGlass), ("Top Colour", CivicGraphs.DarkGlass));
			NodeRef door = b.Node("Group/Node Group").Set("Graph", Group("Door", g => Door(g, 2.6f, 3.2f))).Label("Door");
			List<NodeRef> doors = new List<NodeRef>();
			foreach (float t in new[] { -0.6f, 0, 0.6f })
			{
				doors.Add(Use(b, onBand, "Door on the front", ("Geometry", door), ("Width", HallWidth), ("Depth", HallDepth), ("Sag", "Sag"), ("T", t), ("Out", 0.4f), ("Height", Base),
					("Forward", HallBack)));
			}

			b.Output(Join(b, ground, upper, top, clerestory, Join(b, doors.ToArray()).Label("Three doors")));
		}

		/// The plinth the hall stands on, planted along its front edge clear of the doors
		private static void Terrace(GraphBuilder b, GeometryGraph slab, GeometryGraph bush, GeometryGraph crescent)
		{
			b.Parameter("Sag", ValueKind.Float, 5.5f);
			b.Parameter("Colour", ValueKind.Color, CivicGraphs.White);
			NodeRef plinth = Use(b, slab, "Terrace plinth", ("Width", 26.5f), ("Depth", 8f), ("Sag", "Sag"), ("Bottom", 0f), ("Top", Base), ("Forward", 4f), ("Colour", "Colour"),
				("Top Colour", CivicGraphs.WarmWhite));
			NodeRef planter = b.Node("Group/Node Group").Set("Graph", bush).Set("Colour", CivicGraphs.Garden).Label("Bush");
			List<NodeRef> planters = new List<NodeRef>();
			foreach (float t in new[] { -0.8f, -0.4f, 0.4f, 0.8f })
			{
				planters.Add(Use(b, crescent, "Planter", ("Geometry", planter), ("Sag", "Sag"), ("T", t), ("Half Width", 13.25f), ("Forward", 6.8f), ("Height", Base), ("Scale", 1.6f)));
			}

			b.Output(Join(b, plinth, Join(b, planters.ToArray()).Label("Terrace planting")));
		}

		/// The sweeping roof, wider and deeper than the hall, its columns under the front edge and the planting round its rim
		private static void Roof(GraphBuilder b, GeometryGraph mesh, GeometryGraph slab, GeometryGraph bush, GeometryGraph crescent)
		{
			b.Parameter("Sag", ValueKind.Float, 5.5f);
			b.Parameter("Colour", ValueKind.Color, CivicGraphs.White);
			NodeRef roof = Use(b, slab, "Sweeping roof", ("Width", 29f), ("Depth", 17f), ("Sag", "Sag"), ("Bottom", RoofLow), ("Top", RoofHigh), ("Forward", 0f), ("Colour", "Colour"),
				("Top Colour", CivicGraphs.Garden));
			NodeRef column = Paint(b, b.Node("Mesh/Cylinder").Set("Vertices", 8).Set("Radius", 0.25f).Set("Depth", RoofLow - Base).Label("Column"), "Colour");
			List<NodeRef> columns = new List<NodeRef>();
			foreach (float t in new[] { -0.92f, -0.46f, 0, 0.46f, 0.92f })
			{
				columns.Add(Use(b, crescent, "Column", ("Geometry", column), ("Sag", "Sag"), ("T", t), ("Half Width", 13f), ("Forward", 7.5f), ("Height", (Base + RoofLow) / 2), ("Scale", 1f)));
			}

			NodeRef planting = Use(b, Group("Rim Planting", g => RimPlanting(g, mesh, bush)), "Roof planting", ("Width", 29 * 0.92f), ("Depth", 17 * 0.9f), ("Sag", M(b, "Multiply", "Sag", 0.9f)),
				("Height", RoofHigh));
			b.Output(Join(b, roof, Join(b, columns.ToArray()).Label("Columns"), planting));
		}

		// ---- the grammar's shapes from plain nodes

		/// The band (BuildingOps.Band): a strip Depth deep along a parabola Width wide that sags by Sag, as a flat mesh
		/// facing up. A grid is bent onto it: its x becomes the place along the curve, its z the place across. Grow moves
		/// every edge out by that much (in, when negative), as the grammar's inset does, the ends along the curve
		private static void BandMesh(GraphBuilder b)
		{
			b.Parameter("Width", ValueKind.Float, 20f);
			b.Parameter("Depth", ValueKind.Float, 10f);
			b.Parameter("Sag", ValueKind.Float, 4f);
			b.Parameter("Grow", ValueKind.Float, 0f);
			b.Parameter("Columns", ValueKind.Int, 21);
			b.Parameter("Rows", ValueKind.Int, 2);
			NodeRef grid = b.Node("Mesh/Grid").Set("Size X", 2f).Set("Size Y", 1f).FromInput("Columns", "Vertices X").FromInput("Rows", "Vertices Y");
			NodeRef place = b.Node("Utility/Separate XYZ").From(b.Node("Input/Position"), "Position", "Vector").Label("Along and across");
			NodeRef half = M(b, "Multiply", "Width", 0.5f).Label("Half the width");
			NodeRef endSlope = M(b, "Divide", M(b, "Multiply", "Sag", 2f), half).Label("Slope at the ends");
			NodeRef growAlong = M(b, "Divide", "Grow", Root(b, endSlope)).Label("Grow, along the ends");
			NodeRef x = M(b, "Multiply", V.Of(place, "X"), M(b, "Add", half, growAlong)).Label("x on the curve");
			NodeRef t = M(b, "Divide", x, half);
			NodeRef z = M(b, "Multiply", "Sag", M(b, "Subtract", 0.5f, M(b, "Multiply", t, t))).Label("z on the curve");
			NodeRef slope = M(b, "Multiply", endSlope, t);
			NodeRef length = Root(b, slope);
			NodeRef across = M(b, "Multiply", V.Of(place, "Z"), M(b, "Add", "Depth", M(b, "Multiply", "Grow", 2f))).Label("Across the band");
			NodeRef px = M(b, "Add", x, M(b, "Divide", M(b, "Multiply", slope, across), length));
			NodeRef pz = M(b, "Add", z, M(b, "Divide", across, length));
			b.Output(b.Node("Geometry/Set Position").From(grid, "Mesh", "Geometry").From(Vec(b, px, 0f, pz), "Vector", "Position").Label("Bent onto the band"));
		}

		/// The square root of a slope squared plus one: how much longer a sloping step is than a level one
		private static NodeRef Root(GraphBuilder b, NodeRef slope) => M(b, "Square Root", M(b, "Add", M(b, "Multiply", slope, slope), 1f), 0f);

		/// A band as a closed solid from Bottom to Top (the grammar's Prism), its sides and underside one colour and its
		/// top another, moved Forward along z
		private static void BandSlab(GraphBuilder b, GeometryGraph mesh)
		{
			b.Parameter("Width", ValueKind.Float, 20f);
			b.Parameter("Depth", ValueKind.Float, 10f);
			b.Parameter("Sag", ValueKind.Float, 4f);
			b.Parameter("Grow", ValueKind.Float, 0f);
			b.Parameter("Bottom", ValueKind.Float, 0f);
			b.Parameter("Top", ValueKind.Float, 1f);
			b.Parameter("Forward", ValueKind.Float, 0f);
			b.Parameter("Colour", ValueKind.Color, CivicGraphs.White);
			b.Parameter("Top Colour", ValueKind.Color, CivicGraphs.White);
			NodeRef band = Use(b, mesh, "Band", ("Width", "Width"), ("Depth", "Depth"), ("Sag", "Sag"), ("Grow", "Grow"));
			NodeRef raise = b.Node("Mesh/Extrude Faces").From(band, "Geometry", "Mesh").From(Vec(b, 0f, M(b, "Subtract", "Top", "Bottom"), 0f), "Vector", "Offset").Label("Raised");
			NodeRef under = b.Node("Mesh/Flip Faces").From(band, "Geometry", "Mesh").Label("Underside");
			NodeRef sides = b.Node("Mesh/Set Color").From(Join(b, raise, under), "Geometry", "Geometry").FromInput("Colour", "Color");
			NodeRef topped = b.Node("Mesh/Set Color").From(sides, "Geometry", "Geometry").From(raise, "Top", "Selection").FromInput("Top Colour", "Color");
			b.Output(b.Node("Geometry/Transform").From(topped, "Geometry", "Geometry").From(Vec(b, 0f, "Bottom", "Forward"), "Vector", "Translation"));
		}

		/// A floor slab's rounded edge (PrismWriter.Rim, a bullnose): three bands stacked, the middle one standing proudest
		private static void SlabRim(GraphBuilder b, GeometryGraph slab)
		{
			b.Parameter("Width", ValueKind.Float, 20f);
			b.Parameter("Depth", ValueKind.Float, 10f);
			b.Parameter("Sag", ValueKind.Float, 4f);
			b.Parameter("Y", ValueKind.Float, 0f);
			b.Parameter("Forward", ValueKind.Float, 0f);
			b.Parameter("Colour", ValueKind.Color, CivicGraphs.White);
			const float proud = 0.3f, soft = 0.2f, bevel = 0.15f;
			NodeRef Layer(float grow, float from, float to, string label) => Use(b, slab, label, ("Width", "Width"), ("Depth", "Depth"), ("Sag", "Sag"), ("Grow", grow),
				("Bottom", M(b, "Add", "Y", from)), ("Top", M(b, "Add", "Y", to)), ("Forward", "Forward"), ("Colour", "Colour"), ("Top Colour", "Colour"));
			b.Output(Join(b, Layer(proud - soft, 0, bevel, "Lower band"), Layer(proud, bevel, Slab - bevel, "Proud band"), Layer(proud - soft, Slab - bevel, Slab, "Upper band")));
		}

		/// One of the hall's floors (Building/Floors): the slab's rim, a white spandrel over it, then glass set in up to
		/// the next slab
		private static void Floor(GraphBuilder b, GeometryGraph slab, GeometryGraph rim)
		{
			b.Parameter("Sag", ValueKind.Float, 5.5f);
			b.Parameter("Y", ValueKind.Float, 0f);
			b.Parameter("Colour", ValueKind.Color, CivicGraphs.White);
			const float spandrel = 0.6f;
			NodeRef edge = Use(b, rim, "Slab rim", ("Width", HallWidth), ("Depth", HallDepth), ("Sag", "Sag"), ("Y", "Y"), ("Forward", HallBack), ("Colour", "Colour"));
			NodeRef sill = M(b, "Add", "Y", Slab + spandrel).Label("Sill height");
			NodeRef wall = Use(b, slab, "Spandrel", ("Width", HallWidth), ("Depth", HallDepth), ("Sag", "Sag"), ("Grow", -0.05f), ("Bottom", M(b, "Add", "Y", Slab)), ("Top", sill),
				("Forward", HallBack), ("Colour", "Colour"), ("Top Colour", "Colour"));
			NodeRef glass = Use(b, slab, "Glass", ("Width", HallWidth), ("Depth", HallDepth), ("Sag", "Sag"), ("Grow", -0.2f), ("Bottom", sill), ("Top", M(b, "Add", "Y", Storey)),
				("Forward", HallBack), ("Colour", CivicGraphs.Glass), ("Top Colour", CivicGraphs.Glass));
			b.Output(Join(b, edge, wall, glass));
		}

		/// The grammar's door (DoorsNode.Door) at the origin facing +Z, its foot on y = 0: a thin glass leaf, white posts
		/// and a lintel round it, a canopy above
		private static void Door(GraphBuilder b, float width, float height)
		{
			NodeRef Box(float x, float z, float halfX, float halfZ, float y0, float y1, Color colour, string label) => Paint(b,
				T(b, b.Node("Mesh/Cube").Set("Size", new Vector3(halfX * 2, y1 - y0, halfZ * 2)), new Vector3(x, (y0 + y1) / 2, z)), colour).Label(label);
			float post = width / 2 + 0.1f;
			b.Output(Join(b,
				Box(0, 0.12f, width / 2, 0.025f, 0, height, CivicGraphs.DoorGlass, "Glass leaf"),
				Box(-post, 0.17f, 0.1f, 0.1f, 0, height + 0.1f, CivicGraphs.White, "Post"),
				Box(post, 0.17f, 0.1f, 0.1f, 0, height + 0.1f, CivicGraphs.White, "Post"),
				Box(0, 0.17f, width / 2 + 0.2f, 0.1f, height, height + 0.2f, CivicGraphs.White, "Lintel"),
				Box(0, 0.72f, width / 2 + 0.5f, 0.65f, height + 0.27f, height + 0.43f, CivicGraphs.White, "Canopy")));
		}

		/// Sets a thing on a band's front edge, Out beyond it, facing out from the curve: T runs -1 to 1 along the band
		private static void SetOnTheBand(GraphBuilder b)
		{
			b.Parameter("Geometry", ValueKind.Geometry, null);
			b.Parameter("Width", ValueKind.Float, 20f);
			b.Parameter("Depth", ValueKind.Float, 10f);
			b.Parameter("Sag", ValueKind.Float, 4f);
			b.Parameter("T", ValueKind.Float, 0f);
			b.Parameter("Out", ValueKind.Float, 0.4f);
			b.Parameter("Height", ValueKind.Float, 0f);
			b.Parameter("Forward", ValueKind.Float, 0f);
			NodeRef half = M(b, "Multiply", "Width", 0.5f);
			NodeRef slope = M(b, "Divide", M(b, "Multiply", M(b, "Multiply", "Sag", 2f), "T"), half).Label("Slope of the outward normal");
			NodeRef length = Root(b, slope);
			NodeRef reach = M(b, "Add", M(b, "Multiply", "Depth", 0.5f), "Out").Label("From the centre line");
			NodeRef x = M(b, "Add", M(b, "Multiply", "T", half), M(b, "Divide", M(b, "Multiply", slope, reach), length));
			NodeRef onCurve = M(b, "Multiply", "Sag", M(b, "Subtract", 0.5f, M(b, "Multiply", "T", "T")));
			NodeRef z = M(b, "Add", M(b, "Add", onCurve, M(b, "Divide", reach, length)), "Forward");
			NodeRef turn = M(b, "To Degrees", M(b, "Arctan2", slope, 1f), 0f).Label("Facing out");
			b.Output(b.Node("Geometry/Transform").FromInput("Geometry", "Geometry").From(Vec(b, x, "Height", z), "Vector", "Translation").From(Vec(b, 0f, turn, 0f), "Vector", "Rotation"));
		}

		/// Stands a thing on the crescent's curve (the columns, the planters): at T (-1 to 1) of Half Width along x, Forward
		/// of the curve's z, at Height, scaled
		private static void OnTheCrescent(GraphBuilder b)
		{
			b.Parameter("Geometry", ValueKind.Geometry, null);
			b.Parameter("Sag", ValueKind.Float, 5.5f);
			b.Parameter("T", ValueKind.Float, 0f);
			b.Parameter("Half Width", ValueKind.Float, 13f);
			b.Parameter("Forward", ValueKind.Float, 7.5f);
			b.Parameter("Height", ValueKind.Float, 0f);
			b.Parameter("Scale", ValueKind.Float, 1f);
			NodeRef z = M(b, "Add", M(b, "Multiply", "Sag", M(b, "Subtract", 0.5f, M(b, "Multiply", "T", "T"))), "Forward");
			b.Output(b.Node("Geometry/Transform").FromInput("Geometry", "Geometry").From(Vec(b, M(b, "Multiply", "T", "Half Width"), "Height", z), "Vector", "Translation")
				.From(Vec(b, "Scale", "Scale", "Scale"), "Vector", "Scale"));
		}

		/// Bushes round a band's edge at Height: eight along each long edge and four between them at each end
		private static void RimPlanting(GraphBuilder b, GeometryGraph mesh, GeometryGraph bush)
		{
			b.Parameter("Width", ValueKind.Float, 26f);
			b.Parameter("Depth", ValueKind.Float, 15f);
			b.Parameter("Sag", ValueKind.Float, 5f);
			b.Parameter("Height", ValueKind.Float, 0f);
			NodeRef edges = Use(b, mesh, "Along the long edges", ("Width", "Width"), ("Depth", "Depth"), ("Sag", "Sag"), ("Columns", 8), ("Rows", 2));
			NodeRef ends = Use(b, mesh, "Across the ends", ("Width", "Width"), ("Depth", M(b, "Multiply", "Depth", 0.6f)), ("Sag", "Sag"), ("Columns", 2), ("Rows", 4));
			NodeRef points = b.Node("Point/Geometry to Points").From(Join(b, edges, ends), "Geometry", "Geometry");
			NodeRef plant = b.Node("Group/Node Group").Set("Graph", bush).Set("Colour", CivicGraphs.Garden).Label("Bush");
			NodeRef placed = b.Node("Point/Instance on Points").From(points, "Points", "Points").From(plant, "Geometry", "Instance").Set("Scale", new Vector3(1.3f, 1.1f, 1.3f))
				.From(b.Node("Input/Vector"), "Value", "Rotation");
			NodeRef real = b.Node("Point/Realize Instances").From(placed, "Instances", "Geometry");
			b.Output(b.Node("Geometry/Transform").From(real, "Geometry", "Geometry").From(Vec(b, 0f, "Height", 0f), "Vector", "Translation"));
		}

		/// A bush about a metre across, on the plants material (CivicGraphs.Bush)
		private static void Bush(GraphBuilder b)
		{
			b.Parameter("Colour", ValueKind.Color, CivicGraphs.Garden);
			NodeRef ball = Paint(b, T(b, b.Node("Mesh/Ico Sphere").Set("Radius", 0.5f).Set("Subdivisions", 1), new Vector3(0, 0.3f, 0), new Vector3(1, 0.75f, 1)), "Colour");
			NodeRef small = Paint(b, T(b, b.Node("Mesh/Ico Sphere").Set("Radius", 0.32f).Set("Subdivisions", 0), new Vector3(0.3f, 0.22f, 0.1f)), "Colour");
			b.Output(b.Node("Mesh/Set Material").Set("Material Index", CivicGraphs.PlantsMaterial).From(Join(b, ball, small), "Geometry", "Geometry"));
		}

		// ---- helpers

		/// A value for a port: a number, a colour, a graph input's name, or a node's output
		private readonly struct V
		{
			private readonly object _constant;
			private readonly string _input;
			private readonly NodeRef _node;
			private readonly string _port;

			private V(object constant, string input, NodeRef node, string port)
			{
				_constant = constant;
				_input = input;
				_node = node;
				_port = port;
			}

			public static implicit operator V(float f) => new V(f, null, default, null);
			public static implicit operator V(int i) => new V(i, null, default, null);
			public static implicit operator V(Color c) => new V(c, null, default, null);
			public static implicit operator V(string input) => new V(null, input, default, null);
			public static implicit operator V(NodeRef n) => new V(null, null, n, GeoOrValue(n));
			public static V Of(NodeRef n, string port) => new V(null, null, n, port);

			public NodeRef To(NodeRef target, string port)
			{
				if (_port != null)
				{
					return target.From(_node, _port, port);
				}

				if (_input != null)
				{
					return target.FromInput(_input, port);
				}

				return _constant switch
				{
					int i => target.Set(port, i),
					Color c => target.Set(port, c),
					_ => target.Set(port, (float)_constant)
				};
			}
		}

		/// The port a node is read by when none is named: its geometry if it makes any, else its Value
		private static string GeoOrValue(NodeRef n)
		{
			// (a Node Group's ports come from its graph, which a bare node of its kind doesn't know)
			if (n.Data.type == "Group/Node Group")
			{
				return "Geometry";
			}

			PortDef geometry = NodeRegistry.Create(n.Data.type, n.Data).Outputs.Find(p => p.Kind == ValueKind.Geometry);
			return geometry != null ? geometry.Name : "Value";
		}

		/// A graph kept inside the one being built (a Node Group's body)
		private static GeometryGraph Group(string name, Action<GraphBuilder> build)
		{
			GraphBuilder b = GraphBuilder.New(name);
			b.Graph.hideFlags = HideFlags.DontSave;
			build(b);
			return b.Graph;
		}

		/// A Node Group running a graph, its inputs given by name
		private static NodeRef Use(GraphBuilder b, GeometryGraph graph, string label, params (string port, V value)[] inputs)
		{
			NodeRef node = b.Node("Group/Node Group").Set("Graph", graph).Label(label);
			foreach ((string port, V value) in inputs)
			{
				value.To(node, port);
			}

			return node;
		}

		private static NodeRef M(GraphBuilder b, string op, V a, V c) => c.To(a.To(b.Node("Utility/Math").Setting("Operation", op), "A"), "B");

		private static NodeRef Vec(GraphBuilder b, V x, V y, V z) => z.To(y.To(x.To(b.Node("Utility/Combine XYZ"), "X"), "Y"), "Z");

		private static NodeRef T(GraphBuilder b, NodeRef node, Vector3 translation, Vector3? scale = null)
		{
			NodeRef t = b.Node("Geometry/Transform").From(node, GeoOrValue(node), "Geometry").Set("Translation", translation);
			return scale.HasValue ? t.Set("Scale", scale.Value) : t;
		}

		/// A node's geometry painted a colour, or a colour input's name
		private static NodeRef Paint(GraphBuilder b, NodeRef node, V colour) => colour.To(b.Node("Mesh/Set Color").From(node, GeoOrValue(node), "Geometry"), "Color");

		private static NodeRef Join(GraphBuilder b, params NodeRef[] parts)
		{
			NodeRef join = b.Node("Geometry/Join Geometry");
			for (int i = 0; i < parts.Length; i++)
			{
				join.From(parts[i], GeoOrValue(parts[i]), "Geometry " + (i + 1));
			}

			return join;
		}
	}
}
