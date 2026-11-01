using System.Collections.Generic;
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

		/// The seat's middle along the cabin in metres (Majeric, 2026-10-06: further forward, the console further back)
		public const float SeatZ = -1.1f;

		/// The seated camera's place (the pilot's eyes) in metres, looking forward
		public static readonly Vector3 EyePoint = new(0, 0.5f + AxisHeight, SeatZ + 0.05f);

		/// The shuttle's colliders in metres in its frame (origin on the ground), boxes as the jalopy's are; the prefab
		/// builder (ShuttleBuilder) makes them. Inside: the floor on the belly, the walls and roofs round the cabin, the
		/// nose behind the dash, the transom round the iris, the iris itself while shut (COL_Iris), the threshold through
		/// the iris's ring and the boarding stair. Outside: the feet, the wings and the engines
		public static readonly (string Name, Vector3 Centre, Vector3 Size)[] Colliders =
		{
			("COL_Belly", new Vector3(0, 0.49f, -1), new Vector3(2.2f, 0.48f, 7.2f)),
			("COL_Wall_Left", new Vector3(-1.25f, 1.83f, -2.1f), new Vector3(0.2f, 2.2f, 5)),
			("COL_Wall_Right", new Vector3(1.25f, 1.83f, -2.1f), new Vector3(0.2f, 2.2f, 5)),
			("COL_Roof_Aft", new Vector3(0, 3.15f, -3.6f), new Vector3(2.4f, 0.3f, 2.2f)),
			("COL_Roof_Canopy", new Vector3(0, 3.3f, -0.4f), new Vector3(1.8f, 0.2f, 4.4f)),
			("COL_Nose", new Vector3(0, 1.35f, 1.45f), new Vector3(1.9f, 1.3f, 2.4f)),
			("COL_Transom_Top", new Vector3(0, 3.1f, -4.68f), new Vector3(2.6f, 0.4f, 0.2f)),
			("COL_Transom_Left", new Vector3(-1.3f, 1.8f, -4.68f), new Vector3(0.4f, 2.4f, 0.2f)),
			("COL_Transom_Right", new Vector3(1.3f, 1.8f, -4.68f), new Vector3(0.4f, 2.4f, 0.2f)),
			("COL_Iris", new Vector3(0, 1.8f, -4.72f), new Vector3(2.2f, 2.2f, 0.1f)),
			// (down to the high step's top: 12 cm thick, it left a gap over the step, so the astronaut's step ray passed
			// under it, the threshold's edge counted as a wall and they stuck in the doorway, Majeric 2026-10-06)
			("COL_Threshold", new Vector3(0, 0.575f, -4.85f), new Vector3(1.2f, 0.23f, 0.5f)),
			// Docked only (ShuttleStair): the floor from the threshold to the port's tongue, between their heights
			("COL_Dock_Sill", new Vector3(0, 0.67f, -5.26f), new Vector3(1.2f, 0.1f, 0.32f)),
			("COL_Step_High", new Vector3(0, 0.23f, -5.25f), new Vector3(0.8f, 0.46f, 0.3f)),
			("COL_Step_Low", new Vector3(0, 0.115f, -5.55f), new Vector3(0.8f, 0.23f, 0.3f)),
			("COL_Foot_Front_Left", new Vector3(-1, 0.06f, 1.2f), new Vector3(0.36f, 0.12f, 1)),
			("COL_Foot_Front_Right", new Vector3(1, 0.06f, 1.2f), new Vector3(0.36f, 0.12f, 1)),
			("COL_Foot_Rear_Left", new Vector3(-1.35f, 0.06f, -2.6f), new Vector3(0.36f, 0.12f, 1)),
			("COL_Foot_Rear_Right", new Vector3(1.35f, 0.06f, -2.6f), new Vector3(0.36f, 0.12f, 1)),
			("COL_Wing_Left", new Vector3(-2.83f, 1.15f, -2.65f), new Vector3(2.95f, 0.2f, 3.3f)),
			("COL_Wing_Right", new Vector3(2.83f, 1.15f, -2.65f), new Vector3(2.95f, 0.2f, 3.3f)),
			("COL_Engine_Left", new Vector3(-1.68f, 2.5f, -3.36f), new Vector3(1.35f, 1.35f, 2.25f)),
			("COL_Engine_Right", new Vector3(1.68f, 2.5f, -3.36f), new Vector3(1.35f, 1.35f, 2.25f))
		};

		/// The iris's centre in metres from the axis, on the transom
		public static Vector3 DoorCentre => new(0, PortY * Scale, TransomZ * Scale);

		/// The hull's sections, nose to transom: (along, spine, belly, half width, waist), the waist being the height of
		/// the side's sharp chine. A low pointed nose, a deep front pod whose top is the canopy's sill, a flat belly, and
		/// behind the canopy a spine as high as the canopy's top (Majeric: the body raised to meet it), the tail swelling a
		/// little round the iris. Three quarters of its first length (Majeric: the nose comes back, the inside shortens, the
		/// canopy keeps its length and reaches back between the fins)
		private static readonly Section[] HullSections =
		{
			// A blunt, rounded nose (Majeric's sketch, 2026-10-06): its front nearly upright, foremost at the chine, curving
			// back over the top into the glass and under into the belly
			new(1.86f, -0.12f, -0.12f, 0, -0.12f),
			new(1.82f, 0.06f, -0.4f, 0.35f, -0.15f),
			new(1.7f, 0.16f, -0.6f, 0.58f, -0.2f),
			new(1.45f, 0.24f, -0.74f, 0.74f, -0.23f),
			new(1.05f, 0.28f, -0.8f, 0.85f, -0.24f),
			new(0.75f, 0.3f, -0.82f, 0.9f, -0.25f),
			new(-0.05f, 0.36f, -0.88f, 1.04f, -0.25f),
			new(-1.05f, 0.42f, -0.88f, 1.1f, -0.24f),
			new(-1.85f, 0.9f, -0.8f, 1.06f, -0.1f),
			// the spine raised to meet the canopy's higher back
			new(-2.6f, 1.33f, -0.78f, 1.04f, 0.12f),
			new(-2.9f, 1.37f, -0.8f, 1.04f, 0.18f),
			new(TransomZ, 1.39f, -0.83f, 1.05f, PortY)
		};

		/// The canopy's sections, from its point just behind the nose's tip to its back between the fins: it comes down the
		/// front almost to the nose (Majeric, 2026-10-06: "it almost becomes the nose of the shuttle. almost"), its sill (the
		/// waist) on the hull with a short skirt below it hidden inside, and its tail ends high on the spine. The bubble cuts
		/// the hull's opening (CanopyCut); only its top and skirt are glass
		private static readonly Section[] CanopySections =
		{
			// tilted (Majeric's sketch: low at the front, riding higher towards the back): it starts at the nose's front
			// and wraps its top; its sill (the waist, as wide as the hull there, so the glass meets the hull right on it)
			// rises from the nose to under the engines, where it narrows between them
			new(1.84f, -0.08f, -0.14f, 0, -0.1f),
			new(1.5f, 0.25f, -0.12f, 0.69f, -0.02f),
			new(1.0f, 0.6f, -0.1f, 0.83f, 0f),
			new(0.33f, 0.85f, -0.07f, 0.93f, 0.03f),
			new(-0.48f, 1.1f, 0.02f, 0.97f, 0.12f),
			new(-1.2f, 1.27f, 0.18f, 0.92f, 0.28f),
			new(-1.9f, 1.38f, 0.3f, 0.68f, 0.42f),
			new(-2.2f, 1.4f, 0.8f, 0.45f, 0.9f),
			new(-2.35f, 1.4f, 1.25f, 0, 1.3f)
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
			foreach ((string Name, ValueKind Kind, object Value, bool Live, string Tip) input in ShuttleInputs)
			{
				b.Parameter(input.Name, input.Kind, input.Value, 0, 1, input.Kind == ValueKind.Float, input.Tip);
				b.Graph.Input(input.Name).live = input.Live;
			}

			// The shell, drawn in the design's units (the sketch's), then grown to metres
			GraphBuilder.NodeRef outside = Join(b, Part(b, "Hull", Body), Part(b, "Canopy", Canopy), Part(b, "Cabin Lining", Lining), Part(b, "Wings", Wings),
				Part(b, "Engines", Engines), Part(b, "Light Strips", Trim)).Label("The shell");
			GraphBuilder.NodeRef scaled = b.Node("Geometry/Transform").Set("Scale", Vector3.one * Scale).From(outside, "Geometry", "Geometry").Label("To metres");
			// What's built in metres: the door, the cabin, the legs and the stair
			GraphBuilder.NodeRef craft = Join(b, scaled, Part(b, "Iris Door", Iris), Part(b, "Cabin", Interior), Part(b, "Legs", Legs), Part(b, "Boarding Stair", Stair)).Label("The shuttle");
			b.Output(b.Node("Geometry/Transform").Set("Translation", new Vector3(0, AxisHeight, 0)).From(craft, "Geometry", "Geometry").Label("On its feet"));
		}

		/// The shuttle's inputs: name, kind, default, Live (the bake keeps what it moves as moving pieces), tooltip
		private static readonly (string Name, ValueKind Kind, object Value, bool Live, string Tip)[] ShuttleInputs =
		{
			("Iris Open", ValueKind.Float, 0f, true, "The iris door: 0 shut, 1 open (Live: the shuttle's code sets it in play)"),
			("Stair Out", ValueKind.Float, 1f, true, "The boarding stair: 1 out, 0 folded away (Live: out only while parked on the ground)"),
			("Hull Colour", ValueKind.Color, Hull, false, "The hull, the wings, the engines, the fins and the iris's ring"),
			("Accent Colour", ValueKind.Color, Leaf, false, "The fins' leading edges"),
			("Trim Glow", ValueKind.Color, TealGlow, false, "The light strips along the hull and wings, in the intakes and round the iris"),
			("Canopy Tint", ValueKind.Color, Glass, false, "The canopy's glass: its colour, and in its alpha how dark it is"),
		};

		/// A named part of the shuttle as a node group of its own (Majeric, 2026-10-11: the flat graph was "miserable and
		/// unreadable"), as the jalopy's parts are: build makes it inside its own graph, which takes whichever of the
		/// shuttle's inputs it uses, passed down from b's. Parts nest (the cabin's seat inside the cabin), and
		/// GeometryNodesExamples saves each part's graph inside the shuttle's asset and lays it out
		private static GraphBuilder.NodeRef Part(GraphBuilder b, string name, System.Func<GraphBuilder, GraphBuilder.NodeRef> build)
		{
			GraphBuilder inner = GraphBuilder.New(name);
			inner.Graph.hideFlags = HideFlags.DontSave;
			inner.Output(build(inner), "Geometry");
			int inputId = inner.Input.Data.id;
			foreach ((string Name, ValueKind Kind, object Value, bool Live, string Tip) input in ShuttleInputs)
			{
				if (inner.Graph.links.Exists(l => l.fromNode == inputId && l.fromPort == input.Name))
				{
					inner.Parameter(input.Name, input.Kind, input.Value, 0, 1, input.Kind == ValueKind.Float, input.Tip);
				}
			}

			GraphBuilder.NodeRef group = b.Node("Group/Node Group").Set("Graph", inner.Graph).Label(name);
			foreach (GraphParameter input in inner.Graph.inputs)
			{
				group.FromInput(input.name, input.name);
			}

			return group;
		}

		/// The lofted hull, open over the cockpit, its transom a plate round the iris's opening
		private static GraphBuilder.NodeRef Body(GraphBuilder b)
		{
			GraphBuilder.NodeRef hull = Part(b, "Hull Surface", p => Paint(p, CanopyCut(p, Loft(p, HullSections, 28, 20, false)), "Hull Colour").Label("Hull"));
			GraphBuilder.NodeRef transom = Part(b, "Transom", p => Paint(p, Between(p, Ring(HullSections[^1], 20, false), DoorCircle(TransomZ, 20)), "Hull Colour").Label("Transom"));
			return Join(b, hull, transom).Label("Body");
		}

		/// The cabin's lining (the hull's inside, facing in, open under the canopy as the hull is) and the transom's
		/// inside round the hatch
		private static GraphBuilder.NodeRef Lining(GraphBuilder b)
		{
			GraphBuilder.NodeRef walls = Part(b, "Lining Walls", p => Paint(p, p.Node("Mesh/Flip Faces").From(CanopyCut(p, Loft(p, LiningSections, 24, 20, false)), "Geometry", "Mesh"), Cockpit, "Mesh").Label("Lining"));
			float back = LiningSections[^1].Along;
			GraphBuilder.NodeRef wall = Part(b, "Back Wall", p => Paint(p, p.Node("Mesh/Flip Faces").From(Between(p, Ring(LiningSections[^1], 20, false), DoorCircle(back, 20)), "Geometry", "Mesh"), Cockpit, "Mesh").Label("Back wall"));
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
		/// The cockpit's opening: a hull's surface less what is inside the canopy's bubble (Majeric: a Boolean as a cookie
		/// cutter), so the hull meets the glass wherever the glass comes down to it. The hull's surface is open, so the
		/// Difference also brings in the bubble's own faces inside it: the cutter is marked (material CutterMark) and its
		/// faces deleted afterwards (they were a white sheet across the cockpit)
		private static GraphBuilder.NodeRef CanopyCut(GraphBuilder b, GraphBuilder.NodeRef surface)
		{
			GraphBuilder.NodeRef cutter = b.Node("Mesh/Set Material").Set("Material Index", CutterMark).From(Loft(b, CanopySections, 20, 20, false), "Geometry", "Geometry").Label("Canopy bubble, marked");
			GraphBuilder.NodeRef cut = b.Node("Mesh/Boolean").Setting("Operation", "Difference").From(surface, "Geometry", "Mesh A").From(cutter, "Geometry", "Mesh B").Label("Cockpit opening");
			GraphBuilder.NodeRef material = b.Node("Input/Named Attribute").Setting("Type", "Int").Set("Name", "material");
			GraphBuilder.NodeRef marked = b.Node("Utility/Compare").Setting("Operation", "Equal").Set("B", (float)CutterMark).From(material, "Attribute", "A");
			return b.Node("Geometry/Delete Geometry").Setting("Domain", "Face").From(cut, "Mesh", "Geometry").From(marked, "Result", "Selection").Label("Without the bubble's faces");
		}

		/// A material index no slot uses, marking a cutter's faces
		private const int CutterMark = 9;

		/// The canopy, lofted over the cockpit and fixed (the way in and out is the airlock): the glass seen from
		/// outside and, turned inwards, from inside
		private static GraphBuilder.NodeRef Canopy(GraphBuilder b)
		{
			// The bubble's underside (its faces turned down) was a sheet of glass across the cockpit at the pilot's chest
			GraphBuilder.NodeRef normal = b.Node("Utility/Separate XYZ").From(b.Node("Input/Normal"), "Normal", "Vector");
			GraphBuilder.NodeRef under = b.Node("Utility/Compare").Setting("Operation", "Less Than").Set("B", -0.5f).From(normal, "Y", "A");
			GraphBuilder.NodeRef glass = b.Node("Geometry/Delete Geometry").Setting("Domain", "Face").From(Loft(b, CanopySections, 20, 20, false), "Geometry", "Geometry").From(under, "Result", "Selection").Label("Top and skirt");
			GraphBuilder.NodeRef shell = Paint(b, glass, "Canopy Tint");
			GraphBuilder.NodeRef outside = b.Node("Mesh/Set Material").Set("Material Index", GlassMaterial).From(shell, "Geometry", "Geometry");
			GraphBuilder.NodeRef inside = b.Node("Mesh/Set Material").Set("Material Index", GlassInsideMaterial).From(b.Node("Mesh/Flip Faces").From(shell, "Geometry", "Mesh"), "Mesh", "Geometry");
			return Join(b, outside, inside).Label("Canopy");
		}

		/// The cabin in metres: a wooden floor from the hatch to the nose, the seat, and the console wrapped round the
		/// pilot's knees with the stick up from the floor
		private static GraphBuilder.NodeRef Interior(GraphBuilder b)
		{
			const string floorOutline = "-0.85,0,-4.55; 0.85,0,-4.55; 0.95,0,-1.09; 0.75,0,0.41; -0.75,0,0.41; -0.95,0,-1.09";
			GraphBuilder.NodeRef floor = Part(b, "Floor", p => Moved(p, Plate(p, floorOutline, 0.08f, Wood), new Vector3(0, FloorY - 0.08f, 0), Vector3.zero).Label("Floor"));
			GraphBuilder.NodeRef seat = Part(b, "Seat", p => Join(p,
				Box(p, new Vector3(0.3f, 0.33f, 0.4f), new Vector3(0, FloorY + 0.165f, SeatZ), Console).Label("Seat base"),
				Box(p, new Vector3(0.56f, 0.12f, 0.55f), new Vector3(0, FloorY + 0.39f, SeatZ), Seat).Label("Seat cushion"),
				Box(p, new Vector3(0.56f, 0.8f, 0.12f), new Vector3(0, FloorY + 0.82f, SeatZ - 0.28f), Seat, new Vector3(-12, 0, 0)).Label("Seat back"),
				Box(p, new Vector3(0.34f, 0.22f, 0.1f), new Vector3(0, FloorY + 1.32f, SeatZ - 0.38f), Seat).Label("Headrest")).Label("Seat"));
			return Join(b, floor, seat, Part(b, "Pilot Console", PilotConsole), Part(b, "Cat Bed", CatBed)).Label("Cabin");
		}

		/// A round cat bed on the floor in the nose, ahead of the console (Majeric, 2026-10-06): a cushion in a soft rim,
		/// and its Bed_ empty, as the jalopy's shelves have (CatRescue puts a cat 0.13 m over a bed's empty; its rotation
		/// keeps Blender's axes, as the jalopy model's do)
		private static GraphBuilder.NodeRef CatBed(GraphBuilder b)
		{
			const float z = 0.12f, radius = 0.25f;
			GraphBuilder.NodeRef cushion = Paint(b, Moved(b, b.Node("Mesh/Cylinder").Set("Vertices", 16).Set("Radius", radius).Set("Depth", 0.05f), new Vector3(0, FloorY + 0.03f, z), Vector3.zero, "Mesh"), Seat).Label("Cushion");
			GraphBuilder.NodeRef path = b.Node("Curve/Curve Circle").Setting("Plane", "XZ").Set("Resolution", 16).Set("Radius", radius);
			GraphBuilder.NodeRef profile = b.Node("Curve/Curve Circle").Setting("Plane", "XY").Set("Resolution", 6).Set("Radius", 0.06f);
			GraphBuilder.NodeRef rim = b.Node("Curve/Curve to Mesh").From(path, "Curve", "Curve").From(profile, "Curve", "Profile Curve");
			GraphBuilder.NodeRef rimAt = Paint(b, Moved(b, rim, new Vector3(0, FloorY + 0.06f, z), Vector3.zero, "Mesh"), Leaf).Label("Rim");
			GraphBuilder.NodeRef bed = b.Node("Geometry/Anchor").Set("Name", "Bed_Nose").Set("Translation", new Vector3(0, FloorY + 0.055f - 0.12f, z)).Set("Rotation", new Vector3(-90, 0, 0)).Label("Bed_Nose");
			return Join(b, cushion, rimAt, bed).Label("Cat bed");
		}

		/// The pilot's console, one piece round the knees (Majeric, 2026-10-06): three panels, the middle one ahead and
		/// one each side turned in to the pilot, each a pedestal with its top tilted up to the pilot's eyes carrying a
		/// screen and controls; low, so the pilot sees over it down the glass; and the stick up from the floor between the
		/// knees
		private static GraphBuilder.NodeRef PilotConsole(GraphBuilder b)
		{
			const float top = FloorY + 0.55f, tilt = -30f;
			// at: the pedestal's foot on the floor's line (its y is 0, the heights are the console's)
			GraphBuilder.NodeRef Panel(GraphBuilder b, string name, Vector3 at, float yaw, float width)
			{
				Quaternion turn = Quaternion.Euler(0, yaw, 0);
				Vector3 Along(float across, float up, float forward) => at + turn * new Vector3(across, up, forward);
				Vector3 lean = new Vector3(tilt, yaw, 0);
				// The face's own frame: across it, up its slope (towards the far edge) and out of it
				Quaternion face = Quaternion.Euler(lean);
				Vector3 OnFace(float across, float upSlope, float lift) => Along(0, top + 0.02f - at.y, 0) + face * new Vector3(across, lift, upSlope);
				System.Collections.Generic.List<GraphBuilder.NodeRef> parts = new System.Collections.Generic.List<GraphBuilder.NodeRef>
				{
					Box(b, new Vector3(width, top - FloorY, 0.3f), Along(0, (top + FloorY) / 2 - at.y, 0), Console, new Vector3(0, yaw, 0)).Label("Pedestal"),
					Box(b, new Vector3(width + 0.04f, 0.03f, 0.38f), OnFace(0, 0, 0), Console, lean).Label("Top"),
					Box(b, new Vector3(width - 0.12f, 0.01f, 0.2f), OnFace(0, 0.06f, 0.02f), Screen, lean).Label("Screen"),
				};
				for (int k = 0; k < 4; k++)
				{
					parts.Add(Box(b, new Vector3(0.06f, 0.03f, 0.05f), OnFace(-width / 2 + 0.1f + k * (width - 0.2f) / 3, -0.12f, 0.03f), k % 2 == 0 ? Leaf : TealGlow, lean).Label("Button"));
				}
				return Join(b, parts.ToArray()).Label(name);
			}

			GraphBuilder.NodeRef middle = Part(b, "Middle Panel", p => Panel(p, "Middle panel", new Vector3(0, 0, SeatZ + 0.68f), 0, 0.6f));
			GraphBuilder.NodeRef left = Part(b, "Left Panel", p => Panel(p, "Left panel", new Vector3(-0.5f, 0, SeatZ + 0.5f), -40, 0.42f));
			GraphBuilder.NodeRef right = Part(b, "Right Panel", p => Panel(p, "Right panel", new Vector3(0.5f, 0, SeatZ + 0.5f), 40, 0.42f));
			GraphBuilder.NodeRef stick = Part(b, "Stick", p => Join(p,
				p.Node("Group/Node Group").Set("Graph", ShipGraph.Strut()).Set("Start", new Vector3(0, FloorY, SeatZ + 0.36f)).Set("End", new Vector3(0, FloorY + 0.6f, SeatZ + 0.33f)).Set("Thickness", 0.03f).Set("Sides", 6).Set("Color", Console).Label("Shaft"),
				Box(p, new Vector3(0.05f, 0.12f, 0.06f), new Vector3(0, FloorY + 0.64f, SeatZ + 0.33f), Seat).Label("Grip")).Label("Stick"));
			return Join(b, middle, left, right, stick).Label("Console");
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
			GraphBuilder.NodeRef side = Part(b, "Wing", p =>
			{
				GraphBuilder.NodeRef wing = Moved(p, Plate(p, WingOutline, thickness, "Hull Colour"), new Vector3(0, y, 0), Vector3.zero).Label("Wing");
				GraphBuilder.NodeRef panel = Moved(p, Plate(p, PanelOutline, 0.02f, Cells), new Vector3(0, y + thickness, 0), Vector3.zero).Label("Solar panel");
				Vector3 at = new Vector3(1.12f, -0.1f, -0.2f);
				GraphBuilder.NodeRef cowl = Ring(p, 0.25f, 0.05f, 0.5f, at, "Hull Colour").Label("Intake cowl");
				GraphBuilder.NodeRef throat = Cyl(p, 12, 0.2f, 0.04f, at + new Vector3(0, 0, 0.1f), Dark).Label("Intake throat");
				return Join(p, wing, panel, cowl, throat).Label("Wing, its panel and intake");
			});
			return b.Node("Mesh/Mirror").Setting("Axis", "X").From(side, "Geometry", "Geometry").Label("Wings");
		}

		/// The light strips, in Trim Glow (Majeric liked the picture's teal lines; the themes choose their colour): one along
		/// each side on the canopy's sill, where the glass meets the hull, from the nose up to the engines (Majeric's sketch,
		/// 2026-10-06: the line rising towards the back), and one along each wing's leading edge
		private static GraphBuilder.NodeRef Trim(GraphBuilder b)
		{
			StringBuilder chine = new StringBuilder();
			for (float z = 1.6f; z >= -1.9f; z -= 0.15f)
			{
				Section at = At(CanopySections, z);
				chine.Append($"{F(at.HalfWidth + 0.01f)},{F(at.Waist)},{F(z)}; ");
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
			GraphBuilder.NodeRef side = Part(b, "Engine", e =>
			{
				GraphBuilder.NodeRef intake = Part(e, "Cowl and Intake", p =>
				{
					GraphBuilder.NodeRef cowl = Ring(p, 0.42f, 0.06f, length, at, "Hull Colour").Label("Engine cowl");
					GraphBuilder.NodeRef lip = OnGlow(p, Ring(p, 0.385f, 0.02f, 0.06f, at + new Vector3(0, 0, length / 2 - 0.06f), "Trim Glow")).Label("Intake light");
					GraphBuilder.NodeRef fan = Cyl(p, 16, 0.37f, 0.04f, at + new Vector3(0, 0, length / 2 - 0.25f), Dark).Label("Fan");
					GraphBuilder.NodeRef spinner = Cone(p, 12, 0.13f, 0.22f, at + new Vector3(0, 0, length / 2 - 0.12f), new Vector3(90, 0, 0), Metal).Label("Spinner");
					return Join(p, cowl, lip, fan, spinner).Label("Cowl and intake");
				});
				GraphBuilder.NodeRef exhaust = Part(e, "Exhaust", p =>
				{
					GraphBuilder.NodeRef core = Cyl(p, 16, 0.37f, 0.04f, at + new Vector3(0, 0, -length / 2 + 0.3f), Dark).Label("Exhaust");
					GraphBuilder.NodeRef cone = Cone(p, 12, 0.22f, 0.4f, at + new Vector3(0, 0, -length / 2 + 0.1f), new Vector3(-90, 0, 0), Metal).Label("Exhaust cone");
					return Join(p, core, cone).Label("Exhaust");
				});
				GraphBuilder.NodeRef mount = Part(e, "Pylon and Fin", p =>
				{
					GraphBuilder.NodeRef pylon = Box(p, new Vector3(0.35f, 0.3f, 1.2f), at + new Vector3(-0.3f, -0.15f, 0), "Hull Colour").Label("Pylon");
					GraphBuilder.NodeRef fin = Moved(p, Join(p, Plate(p, FinOutline, 0.07f, "Hull Colour"), Moved(p, Plate(p, FinEdgeOutline, 0.08f, "Accent Colour"), new Vector3(0, -0.005f, 0), Vector3.zero)), new Vector3(at.x + 0.05f, at.y + 0.38f, 0), new Vector3(0, 0, 75)).Label("Fin");
					return Join(p, pylon, fin).Label("Pylon and fin");
				});
				return Join(e, intake, exhaust, mount).Label("Engine");
			});
			return b.Node("Mesh/Mirror").Setting("Axis", "X").From(side, "Geometry", "Geometry").Label("Engines");
		}

		/// The iris door on the transom, in metres: the jalopy's twelve blades (its Iris Blade group and blade shape)
		/// scaled to this opening and opened by Iris Open, behind a ring that hides them, standing a little proud of the
		/// tail like a docking collar
		private static GraphBuilder.NodeRef Iris(GraphBuilder b)
		{
			Vector3 door = DoorCentre;
			float ringWidth = 0.66f * IrisScale;
			GraphBuilder.NodeRef collar = Part(b, "Iris Ring", p =>
			{
				GraphBuilder.NodeRef ring = Ring(p, DoorRadius + ringWidth / 2, ringWidth, ShipGraph.RingDepth, door + new Vector3(0, 0, -0.005f - ShipGraph.RingDepth / 2), "Hull Colour").Label("Iris ring");
				GraphBuilder.NodeRef light = OnGlow(p, Ring(p, DoorRadius + 0.03f, 0.03f, 0.03f, door + new Vector3(0, 0, -0.02f - ShipGraph.RingDepth), "Trim Glow")).Label("Iris light");
				return Join(p, ring, light).Label("Ring and light");
			});
			GraphBuilder.NodeRef placed = Part(b, "Iris Blades", p =>
			{
				GraphBuilder.NodeRef blades = p.Node("Group/Repeat").Set("Iterations", 12).Set("Graph", ShipGraph.IrisBlade()).From(ShipGraph.BladeShape(p), "Geometry", "Blade").FromInput("Iris Open", "Open").Set("Height", door.y).Set("Scale", IrisScale).Label("Iris blades");
				// The jalopy's blades stack aft of its door plane: moved onto this transom
				return Moved(p, blades, new Vector3(0, 0, door.z + ShipGraph.DoorY), Vector3.zero).Label("On the transom");
			});
			return Join(b, collar, placed).Label("Iris door");
		}

		/// A fold-down airstair hung from the iris's sill to the ground behind the ring, in metres (Majeric, 2026-10-06:
		/// the two grey blocks "look awful"; no railing): two slanted stringers in the hull's colour, each three telescoping
		/// sections, and two open treads between them (0.23 m risers, 0.3 m goings, as COL_Step_High and COL_Step_Low)
		/// with glowing nosings like the iris's light. Stair Out (Live, ShuttleStair: out only while parked) puts it away
		/// in two steps (Majeric: "slide back and then fold down"): from 1 to 0.5 the treads slide back up the stair as
		/// the stringers telescope into a pack about 0.35 m long; from 0.5 to 0 the pack swings down about the sill to
		/// hang flat against the ring, clear of the ground. Landing runs it the other way.
		private static GraphBuilder.NodeRef Stair(GraphBuilder b)
		{
			float back = TransomZ * Scale - ShipGraph.RingDepth;
			const float ground = -AxisHeight, half = 0.42f, run = 0.7f;
			float sillHeight = DoorCentre.y - DoorRadius - ground;
			Vector3 sill = new Vector3(0, DoorCentre.y - DoorRadius, back);
			float slope = Mathf.Atan2(sillHeight, run) * Mathf.Rad2Deg;
			float length = Mathf.Sqrt(sillHeight * sillHeight + run * run);
			// Down the stair from the sill, up out of its surface, and back up it (all about the sill)
			Vector3 down = new Vector3(0, -sillHeight, -run).normalized;
			Vector3 surface = new Vector3(0, run, -sillHeight).normalized;
			Vector3 upStair = -down;

			// How far out: the slide (1 out .. 0 slid back) over the first half, the fold (1 out .. 0 hanging) over the second
			GraphBuilder.NodeRef fold = b.Node("Utility/Clamp").From(b.Node("Utility/Math").Setting("Operation", "Multiply").FromInput("Stair Out", "A").Set("B", 2f), "Value", "Value").Set("Min", 0f).Set("Max", 1f).Label("Fold");

			// A part slid back up the stair by distance when the slide is 0, not at all at 1; each stringer section and
			// tread works out the slide for itself, so each is a part of its own
			GraphBuilder.NodeRef Slid(GraphBuilder p, GraphBuilder.NodeRef part, float distance)
			{
				GraphBuilder.NodeRef slide = p.Node("Utility/Clamp").From(p.Node("Utility/Math").Setting("Operation", "Multiply Add").FromInput("Stair Out", "A").Set("B", 2f).Set("C", -1f), "Value", "Value").Set("Min", 0f).Set("Max", 1f).Label("Slide");
				GraphBuilder.NodeRef by = p.Node("Utility/Math").Setting("Operation", "Multiply Add").From(slide, "Result", "A").Set("B", -distance).Set("C", distance);
				GraphBuilder.NodeRef y = p.Node("Utility/Math").Setting("Operation", "Multiply").From(by, "Value", "A").Set("B", upStair.y);
				GraphBuilder.NodeRef z = p.Node("Utility/Math").Setting("Operation", "Multiply").From(by, "Value", "A").Set("B", upStair.z);
				GraphBuilder.NodeRef offset = p.Node("Utility/Combine XYZ").From(y, "Value", "Y").From(z, "Value", "Z");
				return p.Node("Geometry/Transform").From(part, "Geometry", "Geometry").From(offset, "Vector", "Translation");
			}

			List<GraphBuilder.NodeRef> parts = new List<GraphBuilder.NodeRef>();
			// The stringers, about the sill: three sections each, nested (the lower inside the upper), which telescope up
			// into the top one; the top one reaches a little into the sill
			(float from, float to, float width, float depth, string name)[] sections =
			{
				(-0.06f, 0.36f, 0.05f, 0.15f, "Top section"), (0.32f, 0.68f, 0.042f, 0.13f, "Middle section"), (0.64f, length, 0.034f, 0.11f, "Foot section"),
			};
			foreach ((float from, float to, float width, float depth, string name) in sections)
			{
				float slideBy = from - sections[0].from - (from > 0 ? 0.02f : 0);
				parts.Add(Part(b, name, p =>
				{
					List<GraphBuilder.NodeRef> pair = new List<GraphBuilder.NodeRef>();
					foreach (float side in new[] { -1f, 1f })
					{
						Vector3 middle = new Vector3(side * half, 0, 0) + down * ((from + to) / 2) + surface * 0.04f;
						pair.Add(Box(p, new Vector3(width, depth, to - from), middle, "Hull Colour", new Vector3(-slope, 0, 0)));
					}
					return Slid(p, Join(p, pair.ToArray()), slideBy).Label(name);
				}));
			}

			// The treads, open between (an airstair's), each with a glowing nosing on its outer edge, slid back to stack
			// near the top
			foreach ((float top, float middle, float slideBy, string name) in new[] { (0.46f, -0.17f, 0.16f, "High tread"), (0.23f, -0.47f, 0.4f, "Low tread") })
			{
				float y = top - sillHeight;
				parts.Add(Part(b, name, p =>
				{
					GraphBuilder.NodeRef plate = Box(p, new Vector3(2 * half - 0.04f, 0.04f, 0.3f), new Vector3(0, y - 0.02f, middle), Metal);
					GraphBuilder.NodeRef nosing = OnGlow(p, Box(p, new Vector3(2 * half - 0.1f, 0.012f, 0.025f), new Vector3(0, y + 0.003f, middle - 0.135f), "Trim Glow")).Label("Nosing light");
					return Slid(p, Join(p, plate, nosing), slideBy).Label(name);
				}));
			}

			// Folded down about the sill: from the stair's slope to hanging straight down against the ring
			GraphBuilder.NodeRef angle = b.Node("Utility/Math").Setting("Operation", "Multiply Add").From(fold, "Result", "A").Set("B", 90 - slope).Set("C", slope - 90);
			GraphBuilder.NodeRef turn = b.Node("Utility/Combine XYZ").From(angle, "Value", "X");
			GraphBuilder.NodeRef folded = b.Node("Geometry/Transform").From(Join(b, parts.ToArray()), "Geometry", "Geometry").From(turn, "Vector", "Rotation").Label("Folded down");
			return Moved(b, folded, sill, Vector3.zero).Label("Boarding stair");
		}

		/// Four jointed legs on sled feet, in metres: a front and a rear on one side (each two struts from the belly
		/// meeting at the foot) and mirrored
		private static GraphBuilder.NodeRef Legs(GraphBuilder b)
		{
			const float sole = -AxisHeight;
			GraphBuilder.NodeRef side = Join(b, Part(b, "Front Leg", p => Leg(p, 0.8f, -1.0f, 1.0f, 1.2f)), Part(b, "Rear Leg", p => Leg(p, 1.0f, -0.85f, 1.35f, -2.6f)));
			return b.Node("Mesh/Mirror").Setting("Axis", "X").From(side, "Geometry", "Geometry").Label("Legs");

			GraphBuilder.NodeRef Leg(GraphBuilder b, float hipX, float hipY, float footX, float z)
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
