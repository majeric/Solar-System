using System.Globalization;
using System.Text;
using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes
{
	/// The shuttle: a one-seat craft, the sleek opposite of the old jalopy (Majeric, 2026-10-05: "create me a cool
	/// looking 1 person craft that can be flown as well", then a solarpunk concept picture as the guide, with "something
	/// that could dock at an airlock"). A long white teardrop with a deep tinted bubble canopy, low swept wings with solar
	/// cells and small intakes at their roots, two ducted engines high on the rear quarters under canted fins with
	/// green leading edges, four jointed legs on sled feet, and the jalopy's iris door on the flat transom, smaller (Majeric:
	/// "I want to have an iris door like the other ship ... to be able to dock like the jalopy"): it docks tail first at
	/// the same airlock ports, their 3 m collar seating on its ring. The picture's glowing lines and intakes are left out (no fake glows).
	/// The way in and out is the airlock (Majeric: "Not hinged canopy. The exit is the airlock"): the outside is drawn
	/// in design units and scaled up by Scale so the 2 m astronaut walks in through a 2.2 m hatch, onto one floor that
	/// runs from the door to the seat; the door, the cabin's furniture, the legs and the boarding stair are in metres.
	/// The frame is the ship's: y up, +z the nose, origin on the ground between the feet.
	public static class ShuttleGraph
	{
		public static readonly Color Hull = new(0.92f, 0.92f, 0.9f);
		public static readonly Color Glass = new(0.1f, 0.2f, 0.24f, 0.45f);
		public static readonly Color TealGlow = new(0.2f, 0.95f, 0.85f);
		public static readonly Color Cells = new(0.1f, 0.15f, 0.3f);
		public static readonly Color Metal = new(0.6f, 0.6f, 0.62f);
		public static readonly Color Dark = new(0.12f, 0.12f, 0.13f);
		public static readonly Color Leaf = new(0.28f, 0.55f, 0.38f);
		public static readonly Color Hatch = new(0.74f, 0.75f, 0.74f);
		public static readonly Color Cockpit = new(0.8f, 0.78f, 0.72f);
		public static readonly Color Seat = new(0.86f, 0.82f, 0.7f);
		public static readonly Color Console = new(0.22f, 0.23f, 0.25f);
		public static readonly Color Screen = new(0.08f, 0.16f, 0.2f);
		public static readonly Color Wood = new(0.55f, 0.4f, 0.27f);

		/// The renderer's material slots the canopy uses (as the jalopy's windscreen does): the glass seen from outside,
		/// and from inside
		public const int GlassMaterial = 1, GlassInsideMaterial = 2;

		/// The slot of the light strips' material (Heliopause/Vertex Glow)
		public const int GlowMaterial = 3;

		/// The shuttle's colour themes (Majeric, 2026-10-05: he liked the picture's teal lines, "I'd like to theme versions
		/// of it"): the hull, the fins' accent, the light strips and the canopy's tint (its alpha how dark). The first is
		/// the graph's defaults; Tools > Shuttle > Theme puts one on the selected shuttle
		public static readonly (string Name, Color Hull, Color Accent, Color Glow, Color Tint)[] Themes =
		{
			("Teal", Hull, Leaf, TealGlow, Glass),
			("Amber", new Color(0.9f, 0.88f, 0.82f), new Color(0.7f, 0.45f, 0.22f), new Color(1f, 0.62f, 0.2f), new Color(0.22f, 0.15f, 0.08f, 0.45f)),
			("Fern", new Color(0.88f, 0.92f, 0.86f), new Color(0.25f, 0.5f, 0.3f), new Color(0.45f, 1f, 0.35f), new Color(0.1f, 0.22f, 0.12f, 0.45f)),
			("Violet", new Color(0.9f, 0.9f, 0.94f), new Color(0.4f, 0.3f, 0.6f), new Color(0.7f, 0.45f, 1f), new Color(0.14f, 0.1f, 0.25f, 0.45f)),
			("Midnight", new Color(0.2f, 0.22f, 0.26f), new Color(0.85f, 0.85f, 0.85f), new Color(0.2f, 0.95f, 0.85f), new Color(0.05f, 0.08f, 0.1f, 0.6f))
		};

		/// Puts a theme on a renderer showing the shuttle (its colour inputs) and rebuilds it
		public static void ApplyTheme(GeometryGraphRenderer renderer, int theme)
		{
			(string Name, Color Hull, Color Accent, Color Glow, Color Tint) chosen = Themes[theme];
			renderer.SetParameter("Hull Colour", chosen.Hull);
			renderer.SetParameter("Accent Colour", chosen.Accent);
			renderer.SetParameter("Trim Glow", chosen.Glow);
			renderer.SetParameter("Canopy Tint", chosen.Tint);
			renderer.Rebuild();
		}

		/// The cockpit's opening in the hull under the canopy: faces between these lengths, within this half width and
		/// above this height are cut away
		private const float OpeningBack = -2.35f, OpeningFront = 1.6f, OpeningHalfWidth = 0.68f, OpeningSill = 0.05f;

		/// The outside's design units to metres (Majeric chose it 1.4 times bigger, so the astronaut walks in)
		public const float Scale = 1.4f;

		/// The body's axis over the ground in metres (the feet's soles are at 0)
		public const float AxisHeight = 1.45f;

		/// The transom's z (design units): the docking ring's face is just behind it
		public const float TransomZ = -3.3f;

		/// The iris's centre height on the transom (design units, about its middle) and its opening's radius in metres:
		/// 2.2 m across, for the 2 m astronaut (the jalopy's is 2.6 m). Its blades and ring are the jalopy's, scaled by
		/// IrisScale, the ring 3.3 m across
		private const float PortY = 0.24f;
		public const float DoorRadius = 1.1f;
		public const float IrisScale = DoorRadius / ShipGraph.Aperture;

		/// The cabin floor's top in metres from the axis: one floor from the door to the dash
		public const float FloorY = -0.72f;

		/// The seated camera's place (the pilot's eyes) in metres, looking forward
		public static readonly Vector3 EyePoint = new(0, 0.5f + AxisHeight, -1.54f);

		/// The iris's centre in metres from the axis, on the transom
		public static Vector3 DoorCentre => new(0, PortY * Scale, TransomZ * Scale);

		/// The hull's sections, nose to transom: (along, spine, belly, half width, waist), the waist being the height of
		/// the side's sharp chine. A low pointed nose, a deep front pod whose top is the canopy's sill, a flat belly, and
		/// behind the canopy a spine as high as the canopy's top (Majeric: the body raised to meet it), the tail swelling a
		/// little round the iris. Three quarters of its first length (Majeric: the nose comes back, the inside shortens, the
		/// canopy keeps its length and reaches back between the fins)
		private static readonly Section[] HullSections =
		{
			new(2.25f, -0.15f, -0.15f, 0, -0.15f),
			new(1.95f, 0.05f, -0.42f, 0.36f, -0.2f),
			new(1.45f, 0.2f, -0.66f, 0.66f, -0.24f),
			new(0.75f, 0.3f, -0.82f, 0.9f, -0.25f),
			new(-0.05f, 0.36f, -0.88f, 1.04f, -0.25f),
			new(-1.05f, 0.42f, -0.88f, 1.1f, -0.24f),
			new(-1.85f, 0.9f, -0.8f, 1.06f, -0.1f),
			new(-2.6f, 1.25f, -0.78f, 1.04f, 0.12f),
			new(-2.9f, 1.28f, -0.8f, 1.04f, 0.18f),
			new(TransomZ, 1.31f, -0.83f, 1.05f, PortY)
		};

		/// The canopy's sections, from its point near the nose to its back between the fins: its sill (the waist) sits on
		/// the hull with a short skirt below it hidden inside, and its tail ends high on the spine, so nothing of it hangs
		/// down into the cabin you walk through
		private static readonly Section[] CanopySections =
		{
			new(1.95f, 0.12f, 0.12f, 0, 0.12f),
			new(1.55f, 0.48f, 0, 0.46f, 0.12f),
			new(0.95f, 0.82f, 0.06f, 0.68f, 0.18f),
			new(0.15f, 1.08f, 0.12f, 0.8f, 0.24f),
			new(-0.65f, 1.22f, 0.16f, 0.84f, 0.28f),
			new(-1.45f, 1.24f, 0.22f, 0.78f, 0.34f),
			new(-2.05f, 1.18f, 0.38f, 0.56f, 0.5f),
			new(-2.35f, 1.15f, 1.05f, 0, 1.1f)
		};

		/// The cabin's lining inside the hull, from the nose of the cockpit to the transom: the hull's sections drawn in,
		/// the chine kept where it is
		private static readonly Section[] LiningSections = Inset(0.92f, 0.88f);

		private static Section[] Inset(float upper, float lower)
		{
			Section[] lining = new Section[HullSections.Length - 2];
			for (int i = 2; i < HullSections.Length; i++)
			{
				Section h = HullSections[i];
				float along = i == HullSections.Length - 1 ? h.Along + 0.03f : h.Along;
				lining[i - 2] = new Section(along, h.Waist + (h.Top - h.Waist) * upper, h.Waist - (h.Waist - h.Bottom) * lower, h.HalfWidth * upper, h.Waist);
			}

			return lining;
		}

		/// A section of a lofted shape: at along (z), the top's and the bottom's heights, the half width, and the waist
		/// (the height where it is widest; above and below it the sides curve in to the top and the bottom)
		private readonly struct Section
		{
			public readonly float Along, Top, Bottom, HalfWidth, Waist;

			public Section(float along, float top, float bottom, float halfWidth, float waist)
			{
				Along = along;
				Top = top;
				Bottom = bottom;
				HalfWidth = halfWidth;
				Waist = waist;
			}
		}

		/// One wing from above, (out, 0, along): a strake running forward along the chine to the cockpit, then sharply
		/// swept, and its solar panel inset on top
		private const string WingOutline = "0.85,0,0.55; 1.25,0,-0.7; 3,0,-2; 3.1,0,-2.9; 0.75,0,-3.1";
		private const string PanelOutline = "1.4,0,-1; 2.6,0,-2.05; 2.6,0,-2.6; 1.4,0,-2.6";

		/// A fin side on, (up, 0, along), raked back; and the band along its leading edge
		private const string FinOutline = "0,0,-1.5; 1.2,0,-2.6; 1.3,0,-3.2; 0,0,-3";
		private const string FinEdgeOutline = "0,0,-1.5; 1.2,0,-2.6; 1.22,0,-2.82; 0,0,-1.78";

		/// The shuttle as a graph of its own (not saved with a scene)
		public static GeometryGraph Build()
		{
			GraphBuilder b = GraphBuilder.New("Shuttle");
			b.Graph.hideFlags = HideFlags.DontSave;
			Build(b);
			return b.Graph;
		}

		/// The shuttle built into b's graph (an asset's, for GeometryNodesExamples.CreateGraphAt)
		public static void Build(GraphBuilder b)
		{
			b.Parameter("Iris Open", ValueKind.Float, 0f, 0, 1, true, "The iris door: 0 shut, 1 open (Live: the shuttle's code sets it in play)");
			b.Graph.Input("Iris Open").live = true;
			b.Parameter("Hull Colour", ValueKind.Color, Hull, 0, 1, false, "The hull, the wings, the engines, the fins and the iris's ring")
				.Parameter("Accent Colour", ValueKind.Color, Leaf, 0, 1, false, "The fins' leading edges")
				.Parameter("Trim Glow", ValueKind.Color, TealGlow, 0, 1, false, "The light strips along the hull and wings, in the intakes and round the iris")
				.Parameter("Canopy Tint", ValueKind.Color, Glass, 0, 1, false, "The canopy's glass: its colour, and in its alpha how dark it is");
			GraphBuilder.NodeRef outside = Join(b, Body(b), Canopy(b), Lining(b), Wings(b), Engines(b), Trim(b));
			GraphBuilder.NodeRef scaled = b.Node("Geometry/Transform").Set("Scale", Vector3.one * Scale).From(outside, "Geometry", "Geometry").Label("To metres");
			GraphBuilder.NodeRef craft = Join(b, scaled, Iris(b), Interior(b), Legs(b), Stair(b));
			b.Output(b.Node("Geometry/Transform").Set("Translation", new Vector3(0, AxisHeight, 0)).From(craft, "Geometry", "Geometry").Label("On its feet"));
		}

		/// The lofted hull, open over the cockpit, its transom a plate round the iris's opening
		private static GraphBuilder.NodeRef Body(GraphBuilder b)
		{
			GraphBuilder.NodeRef hull = Paint(b, Opened(b, Loft(b, HullSections, 28, 20, false)), "Hull Colour").Label("Hull");
			GraphBuilder.NodeRef transom = Paint(b, Between(b, Ring(HullSections[^1], 20, false), DoorCircle(TransomZ, 20)), "Hull Colour").Label("Transom");
			return Join(b, hull, transom).Label("Body");
		}

		/// The cabin's lining (the hull's inside, facing in, open under the canopy as the hull is) and the transom's
		/// inside round the hatch
		private static GraphBuilder.NodeRef Lining(GraphBuilder b)
		{
			GraphBuilder.NodeRef walls = Paint(b, b.Node("Mesh/Flip Faces").From(Opened(b, Loft(b, LiningSections, 24, 20, false)), "Geometry", "Mesh"), Cockpit, "Mesh").Label("Lining");
			float back = LiningSections[^1].Along;
			GraphBuilder.NodeRef wall = Paint(b, b.Node("Mesh/Flip Faces").From(Between(b, Ring(LiningSections[^1], 20, false), DoorCircle(back, 20)), "Geometry", "Mesh"), Cockpit, "Mesh").Label("Back wall");
			return Join(b, walls, wall).Label("Cabin lining");
		}

		/// The iris's opening in the transom, design units: around + 1 points from its right round, as Ring's are
		private static string DoorCircle(float along, int around)
		{
			StringBuilder ring = new StringBuilder();
			float radius = DoorRadius / Scale;
			for (int i = 0; i <= around; i++)
			{
				float angle = 2 * Mathf.PI * i / around;
				ring.Append($"{F(radius * Mathf.Cos(angle))},{F(PortY + radius * Mathf.Sin(angle))},{F(along)}; ");
			}

			return ring.ToString();
		}

		/// A flat band between two rings of matching points (the outer first): faces aft
		private static GraphBuilder.NodeRef Between(GraphBuilder b, string outer, string inner)
		{
			int columns = outer.Split(';', System.StringSplitOptions.RemoveEmptyEntries).Length - 1;
			GraphBuilder.NodeRef cloud = b.Node("Curve/Curve From Points").Set("Points", (outer + inner).TrimEnd(' ', ';'));
			GraphBuilder.NodeRef grid = b.Node("Mesh/Grid").Set("Vertices X", columns).Set("Vertices Y", 2);
			GraphBuilder.NodeRef sample = b.Node("Sample/Sample Index").Setting("Data Type", "Vector").From(cloud, "Curve", "Geometry").From(b.Node("Input/Position"), "Position", "Value");
			return b.Node("Geometry/Set Position").From(grid, "Mesh", "Geometry").From(sample, "Value", "Position");
		}

		/// The hull with the cockpit's opening cut out of its top (faces whose centres are in it)
		private static GraphBuilder.NodeRef Opened(GraphBuilder b, GraphBuilder.NodeRef hull)
		{
			GraphBuilder.NodeRef at = b.Node("Utility/Separate XYZ").From(b.Node("Input/Position"), "Position", "Vector");
			GraphBuilder.NodeRef Test(string operation, string axis, float than, bool absolute = false)
			{
				GraphBuilder.NodeRef compare = b.Node("Utility/Compare").Setting("Operation", operation).Set("B", than);
				return absolute ? compare.From(b.Node("Utility/Math").Setting("Operation", "Absolute").From(at, axis, "A"), "Value", "A") : compare.From(at, axis, "A");
			}

			GraphBuilder.NodeRef And(GraphBuilder.NodeRef x, GraphBuilder.NodeRef y) => b.Node("Utility/Boolean Math").Setting("Operation", "And").From(x, "Result", "A").From(y, "Result", "B");
			GraphBuilder.NodeRef inside = And(And(Test("Greater Than", "Z", OpeningBack), Test("Less Than", "Z", OpeningFront)), And(Test("Less Than", "X", OpeningHalfWidth, true), Test("Greater Than", "Y", OpeningSill)));
			return b.Node("Geometry/Delete Geometry").Setting("Domain", "Face").From(hull, "Geometry", "Geometry").From(inside, "Result", "Selection").Label("Cockpit opening");
		}

		/// The canopy, lofted over the cockpit and fixed (the way in and out is the airlock): the glass seen from
		/// outside and, turned inwards, from inside
		private static GraphBuilder.NodeRef Canopy(GraphBuilder b)
		{
			GraphBuilder.NodeRef shell = Paint(b, Loft(b, CanopySections, 20, 20, false), "Canopy Tint");
			GraphBuilder.NodeRef outside = b.Node("Mesh/Set Material").Set("Material Index", GlassMaterial).From(shell, "Geometry", "Geometry");
			GraphBuilder.NodeRef inside = b.Node("Mesh/Set Material").Set("Material Index", GlassInsideMaterial).From(b.Node("Mesh/Flip Faces").From(shell, "Geometry", "Mesh"), "Mesh", "Geometry");
			return Join(b, outside, inside).Label("Canopy");
		}

		/// The cabin in metres: a wooden floor from the hatch to the dash, the seat, the dash with its screen, side
		/// consoles and the stick
		private static GraphBuilder.NodeRef Interior(GraphBuilder b)
		{
			const string floorOutline = "-0.85,0,-4.55; 0.85,0,-4.55; 0.95,0,-1.09; 0.75,0,0.41; -0.75,0,0.41; -0.95,0,-1.09";
			GraphBuilder.NodeRef floor = Moved(b, Plate(b, floorOutline, 0.08f, Wood), new Vector3(0, FloorY - 0.08f, 0), Vector3.zero).Label("Floor");
			GraphBuilder.NodeRef seat = Join(b,
				Box(b, new Vector3(0.3f, 0.33f, 0.4f), new Vector3(0, FloorY + 0.165f, -1.59f), Console).Label("Seat base"),
				Box(b, new Vector3(0.56f, 0.12f, 0.55f), new Vector3(0, FloorY + 0.39f, -1.59f), Seat).Label("Seat cushion"),
				Box(b, new Vector3(0.56f, 0.8f, 0.12f), new Vector3(0, FloorY + 0.82f, -1.87f), Seat, new Vector3(-12, 0, 0)).Label("Seat back"),
				Box(b, new Vector3(0.34f, 0.22f, 0.1f), new Vector3(0, FloorY + 1.32f, -1.97f), Seat).Label("Headrest")).Label("Seat");
			GraphBuilder.NodeRef dash = Join(b,
				Box(b, new Vector3(1.3f, 0.8f, 0.5f), new Vector3(0, FloorY + 0.4f, 0.11f), Console).Label("Dash"),
				Box(b, new Vector3(1.1f, 0.32f, 0.04f), new Vector3(0, FloorY + 0.92f, -0.09f), Screen, new Vector3(35, 0, 0)).Label("Dash screen"),
				Box(b, new Vector3(0.18f, 0.12f, 0.9f), new Vector3(0.6f, FloorY + 0.47f, -1.14f), Console).Label("Right console"),
				Box(b, new Vector3(0.18f, 0.12f, 0.9f), new Vector3(-0.6f, FloorY + 0.47f, -1.14f), Console).Label("Left console"),
				b.Node("Group/Node Group").Set("Graph", ShipGraph.Strut()).Set("Start", new Vector3(0, FloorY + 0.1f, -1.04f)).Set("End", new Vector3(0, FloorY + 0.52f, -0.97f)).Set("Thickness", 0.025f).Set("Sides", 6).Set("Color", Console).Label("Stick")).Label("Controls");
			return Join(b, floor, seat, dash).Label("Cabin");
		}

		/// A shape lofted through sections: rings of points around each, a smooth (Catmull-Rom) way between them,
		/// computed here and laid onto a grid by Sample Index (the grid's point j * columns + i takes ring j's point i;
		/// the last column repeats the first, closing the seam; or, lowerHalf, a trough from waist to waist)
		private static GraphBuilder.NodeRef Loft(GraphBuilder b, Section[] sections, int rings, int around, bool lowerHalf)
		{
			StringBuilder points = new StringBuilder();
			for (int j = 0; j < rings; j++)
			{
				float z = Mathf.Lerp(sections[0].Along, sections[^1].Along, j / (rings - 1f));
				points.Append(lowerHalf ? LowerHalf(At(sections, z), around) : Ring(At(sections, z), around, false));
			}

			GraphBuilder.NodeRef cloud = b.Node("Curve/Curve From Points").Set("Points", points.ToString().TrimEnd(' ', ';')).Label("Loft points");
			GraphBuilder.NodeRef grid = b.Node("Mesh/Grid").Set("Vertices X", lowerHalf ? around / 2 + 1 : around + 1).Set("Vertices Y", rings);
			GraphBuilder.NodeRef sample = b.Node("Sample/Sample Index").Setting("Data Type", "Vector").From(cloud, "Curve", "Geometry").From(b.Node("Input/Position"), "Position", "Value");
			return b.Node("Geometry/Set Position").From(grid, "Mesh", "Geometry").From(sample, "Value", "Position").Label("Loft");
		}

		/// The section at along, each measure eased between the sections either side (Catmull-Rom)
		private static Section At(Section[] s, float z)
		{
			int k = 0;
			while (k < s.Length - 2 && z < s[k + 1].Along)
			{
				k++;
			}

			float t = Mathf.Clamp01((s[k].Along - z) / (s[k].Along - s[k + 1].Along));
			Section p0 = s[Mathf.Max(k - 1, 0)], p1 = s[k], p2 = s[k + 1], p3 = s[Mathf.Min(k + 2, s.Length - 1)];
			float Ease(float a, float c, float d, float e) => 0.5f * (2 * c + (d - a) * t + (2 * a - 5 * c + 4 * d - e) * t * t + (3 * c - a - 3 * d + e) * t * t * t);
			return new Section(z, Ease(p0.Top, p1.Top, p2.Top, p3.Top), Ease(p0.Bottom, p1.Bottom, p2.Bottom, p3.Bottom), Mathf.Max(0, Ease(p0.HalfWidth, p1.HalfWidth, p2.HalfWidth, p3.HalfWidth)), Ease(p0.Waist, p1.Waist, p2.Waist, p3.Waist));
		}

		/// A section's ring of points, "x,y,z; " each: a superellipse, rounder than a diamond and squarer than an
		/// ellipse, its upper half to the top and its lower, squarer still (a flat belly), to the bottom. around + 1 points (the first repeated), or,
		/// flat, around points laid in the XZ plane as (x, 0, y) for Fill Curve
		private static string Ring(Section s, int around, bool flat)
		{
			StringBuilder ring = new StringBuilder();
			int count = flat ? around : around + 1;
			for (int i = 0; i < count; i++)
			{
				float angle = 2 * Mathf.PI * i / around;
				float c = Mathf.Cos(angle), n = Mathf.Sin(angle);
				float x = s.HalfWidth * Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), 0.8f);
				float y = n >= 0 ? s.Waist + (s.Top - s.Waist) * Mathf.Pow(n, 0.8f) : s.Waist - (s.Waist - s.Bottom) * Mathf.Pow(-n, 0.5f);
				ring.Append(flat ? $"{F(x)},0,{F(y)}; " : $"{F(x)},{F(y)},{F(s.Along)}; ");
			}

			return flat ? ring.ToString().TrimEnd(' ', ';') : ring.ToString();
		}

		/// A section's lower half, from the waist on one side round the bottom to the other: around / 2 + 1 points
		private static string LowerHalf(Section s, int around)
		{
			StringBuilder ring = new StringBuilder();
			int half = around / 2;
			for (int i = 0; i <= half; i++)
			{
				float angle = Mathf.PI + Mathf.PI * i / half;
				float c = Mathf.Cos(angle), n = Mathf.Sin(angle);
				float x = s.HalfWidth * Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), 0.8f);
				float y = s.Waist - (s.Waist - s.Bottom) * Mathf.Pow(Mathf.Max(0, -n), 0.5f);
				ring.Append($"{F(x)},{F(y)},{F(s.Along)}; ");
			}

			return ring.ToString();
		}

		private static string F(float v) => v.ToString("0.####", CultureInfo.InvariantCulture);

		/// A closed outline (x, 0, z) filled, facing +y
		private static GraphBuilder.NodeRef Fill(GraphBuilder b, string outline) => b.Node("Curve/Fill Curve").From(b.Node("Curve/Curve From Points").Setting("Cyclic", true).Set("Points", outline), "Curve", "Curve");

		/// A wing on each side, low on the body, its solar panel on top and an intake where it meets the body (a
		/// white cowl round a dark throat). One side built, mirrored
		private static GraphBuilder.NodeRef Wings(GraphBuilder b)
		{
			const float y = -0.28f, thickness = 0.14f;
			GraphBuilder.NodeRef wing = Moved(b, Plate(b, WingOutline, thickness, "Hull Colour"), new Vector3(0, y, 0), Vector3.zero).Label("Wing");
			GraphBuilder.NodeRef panel = Moved(b, Plate(b, PanelOutline, 0.02f, Cells), new Vector3(0, y + thickness, 0), Vector3.zero).Label("Solar panel");
			Vector3 at = new Vector3(1.12f, -0.1f, -0.2f);
			GraphBuilder.NodeRef cowl = Ring(b, 0.25f, 0.05f, 0.5f, at, "Hull Colour").Label("Intake cowl");
			GraphBuilder.NodeRef throat = Cyl(b, 12, 0.2f, 0.04f, at + new Vector3(0, 0, 0.1f), Dark).Label("Intake throat");
			GraphBuilder.NodeRef side = Join(b, wing, panel, cowl, throat);
			return b.Node("Mesh/Mirror").Setting("Axis", "X").From(side, "Geometry", "Geometry").Label("Wings");
		}

		/// The light strips, in Trim Glow (Majeric liked the picture's teal lines; the themes choose their colour): one along
		/// each side just above the chine, from the nose to the engines, and one along each wing's leading edge
		private static GraphBuilder.NodeRef Trim(GraphBuilder b)
		{
			StringBuilder chine = new StringBuilder();
			float up = 35 * Mathf.Deg2Rad;
			for (float z = 1.8f; z >= -1.5f; z -= 0.15f)
			{
				Section at = At(HullSections, z);
				float x = at.HalfWidth * Mathf.Pow(Mathf.Cos(up), 0.8f) + 0.01f;
				float y = at.Waist + (at.Top - at.Waist) * Mathf.Pow(Mathf.Sin(up), 0.8f);
				chine.Append($"{F(x)},{F(y)},{F(z)}; ");
			}

			GraphBuilder.NodeRef side = Join(b, Strip(b, chine.ToString().TrimEnd(' ', ';')).Label("Chine strip"), Strip(b, "1.32,-0.13,-0.82; 2.95,-0.13,-2.02").Label("Wing strip"));
			return b.Node("Mesh/Mirror").Setting("Axis", "X").From(side, "Geometry", "Geometry").Label("Light strips");
		}

		/// A thin glowing line along points (design units): a small tube swept along them
		private static GraphBuilder.NodeRef Strip(GraphBuilder b, string points)
		{
			GraphBuilder.NodeRef path = b.Node("Curve/Curve From Points").Set("Points", points);
			GraphBuilder.NodeRef profile = b.Node("Curve/Curve Circle").Setting("Plane", "XY").Set("Resolution", 4).Set("Radius", 0.014f);
			GraphBuilder.NodeRef tube = b.Node("Curve/Curve to Mesh").Set("Fill Caps", true).From(path, "Curve", "Curve").From(profile, "Curve", "Profile Curve");
			return OnGlow(b, Paint(b, tube, "Trim Glow", "Mesh"));
		}

		/// On the light strips' material (Heliopause/Vertex Glow): it glows in its own colour
		private static GraphBuilder.NodeRef OnGlow(GraphBuilder b, GraphBuilder.NodeRef from) => b.Node("Mesh/Set Material").Set("Material Index", GlowMaterial).From(from, "Geometry", "Geometry");

		/// Two ducted engines high on the rear quarters, out to the sides so the canopy runs back between them and their
		/// fins: a white cowl on a pylon, the fan's dark face and its metal
		/// spinner a little inside the front, a metal cone in the exhaust; and above each a fin canted outwards
		private static GraphBuilder.NodeRef Engines(GraphBuilder b)
		{
			Vector3 at = new Vector3(1.2f, 0.75f, -2.4f);
			const float length = 1.6f;
			GraphBuilder.NodeRef cowl = Ring(b, 0.42f, 0.06f, length, at, "Hull Colour").Label("Engine cowl");
			GraphBuilder.NodeRef lip = OnGlow(b, Ring(b, 0.385f, 0.02f, 0.06f, at + new Vector3(0, 0, length / 2 - 0.06f), "Trim Glow")).Label("Intake light");
			GraphBuilder.NodeRef fan = Cyl(b, 16, 0.37f, 0.04f, at + new Vector3(0, 0, length / 2 - 0.25f), Dark).Label("Fan");
			GraphBuilder.NodeRef spinner = Cone(b, 12, 0.13f, 0.22f, at + new Vector3(0, 0, length / 2 - 0.12f), new Vector3(90, 0, 0), Metal).Label("Spinner");
			GraphBuilder.NodeRef core = Cyl(b, 16, 0.37f, 0.04f, at + new Vector3(0, 0, -length / 2 + 0.3f), Dark).Label("Exhaust");
			GraphBuilder.NodeRef cone = Cone(b, 12, 0.22f, 0.4f, at + new Vector3(0, 0, -length / 2 + 0.1f), new Vector3(-90, 0, 0), Metal).Label("Exhaust cone");
			GraphBuilder.NodeRef pylon = Box(b, new Vector3(0.35f, 0.3f, 1.2f), at + new Vector3(-0.3f, -0.15f, 0), "Hull Colour").Label("Pylon");
			GraphBuilder.NodeRef fin = Moved(b, Join(b, Plate(b, FinOutline, 0.07f, "Hull Colour"), Moved(b, Plate(b, FinEdgeOutline, 0.08f, "Accent Colour"), new Vector3(0, -0.005f, 0), Vector3.zero)), new Vector3(at.x + 0.05f, at.y + 0.38f, 0), new Vector3(0, 0, 75)).Label("Fin");
			GraphBuilder.NodeRef side = Join(b, cowl, lip, fan, spinner, core, cone, pylon, fin).Label("Engine");
			return b.Node("Mesh/Mirror").Setting("Axis", "X").From(side, "Geometry", "Geometry").Label("Engines");
		}

		/// The iris door on the transom, in metres: the jalopy's twelve blades (its Iris Blade group and blade shape)
		/// scaled to this opening and opened by Iris Open, behind a ring that hides them, standing a little proud of the
		/// tail like a docking collar
		private static GraphBuilder.NodeRef Iris(GraphBuilder b)
		{
			Vector3 door = DoorCentre;
			float ringWidth = 0.66f * IrisScale;
			GraphBuilder.NodeRef ring = Ring(b, DoorRadius + ringWidth / 2, ringWidth, ShipGraph.RingDepth, door + new Vector3(0, 0, -0.005f - ShipGraph.RingDepth / 2), "Hull Colour").Label("Iris ring");
			GraphBuilder.NodeRef light = OnGlow(b, Ring(b, DoorRadius + 0.03f, 0.03f, 0.03f, door + new Vector3(0, 0, -0.02f - ShipGraph.RingDepth), "Trim Glow")).Label("Iris light");
			GraphBuilder.NodeRef blades = b.Node("Group/Repeat").Set("Iterations", 12).Set("Graph", ShipGraph.IrisBlade()).From(ShipGraph.BladeShape(b), "Geometry", "Blade").FromInput("Iris Open", "Open").Set("Height", door.y).Set("Scale", IrisScale).Label("Iris blades");
			// The jalopy's blades stack aft of its door plane: moved onto this transom
			GraphBuilder.NodeRef placed = Moved(b, blades, new Vector3(0, 0, door.z + ShipGraph.DoorY), Vector3.zero).Label("On the transom");
			return Join(b, ring, light, placed).Label("Iris door");
		}

		/// Two steps up to the iris's sill from the ground behind the ring, in metres
		private static GraphBuilder.NodeRef Stair(GraphBuilder b)
		{
			float back = TransomZ * Scale - ShipGraph.RingDepth;
			GraphBuilder.NodeRef low = Box(b, new Vector3(1.2f, 0.23f, 0.4f), new Vector3(0, -AxisHeight + 0.115f, back - 0.75f), Metal).Label("Low step");
			GraphBuilder.NodeRef high = Box(b, new Vector3(1.2f, 0.46f, 0.4f), new Vector3(0, -AxisHeight + 0.23f, back - 0.35f), Metal).Label("High step");
			return Join(b, low, high).Label("Boarding stair");
		}

		/// Four jointed legs on sled feet, in metres: a front and a rear on one side (each two struts from the belly
		/// meeting at the foot) and mirrored
		private static GraphBuilder.NodeRef Legs(GraphBuilder b)
		{
			const float sole = -AxisHeight;
			GraphBuilder.NodeRef side = Join(b, Leg(0.8f, -1.0f, 1.0f, 1.2f), Leg(1.0f, -0.85f, 1.35f, -2.6f));
			return b.Node("Mesh/Mirror").Setting("Axis", "X").From(side, "Geometry", "Geometry").Label("Legs");

			GraphBuilder.NodeRef Leg(float hipX, float hipY, float footX, float z)
			{
				Vector3 foot = new Vector3(footX, sole + 0.14f, z);
				GraphBuilder.NodeRef front = Strut(b, new Vector3(hipX, hipY, z + 0.35f), foot);
				GraphBuilder.NodeRef back = Strut(b, new Vector3(hipX, hipY, z - 0.35f), foot);
				GraphBuilder.NodeRef sled = Box(b, new Vector3(0.36f, 0.12f, 1.0f), new Vector3(footX, sole + 0.06f, z), Dark).Label("Sled foot");
				return Join(b, front, back, sled).Label(z > 0 ? "Front leg" : "Rear leg");
			}
		}

		private static GraphBuilder.NodeRef Strut(GraphBuilder b, Vector3 start, Vector3 end) => b.Node("Group/Node Group").Set("Graph", ShipGraph.Strut()).Set("Start", start).Set("End", end).Set("Thickness", 0.07f).Set("Sides", 6).Set("Color", Metal).Label("Strut");

		/// A ring about the z axis (a short tube with walls of thickness): a lathe-turned rectangle
		private static GraphBuilder.NodeRef Ring(GraphBuilder b, float radius, float thickness, float depth, Vector3 centre, object colour)
		{
			float inner = radius - thickness / 2, outer = radius + thickness / 2, half = depth / 2;
			string points = $"{F(inner)},0,{F(-half)}; {F(outer)},0,{F(-half)}; {F(outer)},0,{F(half)}; {F(inner)},0,{F(half)}";
			GraphBuilder.NodeRef section = b.Node("Curve/Curve From Points").Setting("Cyclic", true).Set("Points", points);
			GraphBuilder.NodeRef turned = b.Node("Mesh/Revolve").Set("Segments", 16).From(section, "Curve", "Profile");
			return Paint(b, Moved(b, turned, centre, Vector3.zero, "Mesh"), colour);
		}

		/// A flat plate: the outline (x, 0, z) filled facing +y and thickened upwards, closed underneath
		private static GraphBuilder.NodeRef Plate(GraphBuilder b, string outline, float thickness, object colour)
		{
			GraphBuilder.NodeRef fill = b.Node("Curve/Fill Curve").From(b.Node("Curve/Curve From Points").Setting("Cyclic", true).Set("Points", outline), "Curve", "Curve");
			GraphBuilder.NodeRef thick = b.Node("Mesh/Extrude Faces").Set("Offset Scale", thickness).From(fill, "Mesh", "Mesh");
			GraphBuilder.NodeRef under = b.Node("Mesh/Flip Faces").From(fill, "Mesh", "Mesh");
			return Paint(b, b.Node("Geometry/Join Geometry").From(thick, "Mesh", "Geometry 1").From(under, "Mesh", "Geometry 2"), colour);
		}

		/// A disc about the z axis (a cylinder of radius and depth turned to face along z)
		private static GraphBuilder.NodeRef Cyl(GraphBuilder b, int vertices, float radius, float depth, Vector3 centre, object colour)
		{
			GraphBuilder.NodeRef prim = b.Node("Mesh/Cylinder").Set("Vertices", vertices).Set("Radius", radius).Set("Depth", depth);
			return Paint(b, Moved(b, prim, centre, new Vector3(90, 0, 0), "Mesh"), colour);
		}

		/// A cone to a point, turned by rotation (Euler degrees; it starts pointing up y)
		private static GraphBuilder.NodeRef Cone(GraphBuilder b, int vertices, float radius, float depth, Vector3 centre, Vector3 rotation, object colour)
		{
			GraphBuilder.NodeRef prim = b.Node("Mesh/Cone").Set("Vertices", vertices).Set("Radius Bottom", radius).Set("Radius Top", 0f).Set("Depth", depth);
			return Paint(b, Moved(b, prim, centre, rotation, "Mesh"), colour);
		}

		/// A box of size at centre, turned by rotation (Euler degrees) about its centre
		private static GraphBuilder.NodeRef Box(GraphBuilder b, Vector3 size, Vector3 centre, object colour, Vector3 rotation = default) => Paint(b, Moved(b, b.Node("Mesh/Cube").Set("Size", size), centre, rotation, "Mesh"), colour);

		private static GraphBuilder.NodeRef Moved(GraphBuilder b, GraphBuilder.NodeRef from, Vector3 translation, Vector3 rotation, string port = "Geometry") => b.Node("Geometry/Transform").Set("Translation", translation).Set("Rotation", rotation).From(from, port, "Geometry");

		/// Painted a colour, or the colour of the graph input named
		private static GraphBuilder.NodeRef Paint(GraphBuilder b, GraphBuilder.NodeRef from, object colour, string port = "Geometry")
		{
			GraphBuilder.NodeRef set = b.Node("Mesh/Set Color").From(from, port, "Geometry");
			return colour is Color c ? set.Set("Color", c) : set.FromInput((string)colour, "Color");
		}

		private static GraphBuilder.NodeRef Join(GraphBuilder b, params GraphBuilder.NodeRef[] parts)
		{
			GraphBuilder.NodeRef join = b.Node("Geometry/Join Geometry");
			for (int i = 0; i < parts.Length; i++)
			{
				join.From(parts[i], "Geometry", "Geometry " + (i + 1));
			}

			return join;
		}
	}
}
