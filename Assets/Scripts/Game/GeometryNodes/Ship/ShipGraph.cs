using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes
{
	/// The player's ship as a Geometry Nodes graph: Lague's hull with the four-station cabin, the iris door in the
	/// transom, the tanks slung under the hull, the thruster clusters, the skids and the cabin's furniture, rebuilt from the
	/// numbers in Assets/Graphics/Models/Ship/Editor~/build_ship.py so the ship can be customised live in the game.
	/// The frame is the imported model's: y up, +z the nose, x across (the model's x is Blender's negated), origin
	/// between the skids at ground level. V and S turn the script's Blender numbers (-y nose, z up) into it.
	public static class ShipGraph
	{
		public const float FloorZ = 3.83f; // the cabin floor's top
		public const float HullFrontY = -5.47f; // where the hull tube meets the nose cover
		public const float TailY = 6.36f; // where the hull skin ends and the transom starts
		public const float HullLength = TailY - HullFrontY;
		public const float DoorY = TailY + 0.3f; // the door plane, on the transom's outer face
		public const float Aperture = 1.3f; // the model's iris radius, what the blades are drawn for (2.6 m)

		/// The ship's size against the model's (Majeric, 2026-10-06: half, "a cube van from spy movies where people can
		/// barely fit in"; the astronaut is 1.93 m): the hull, the cabin's shell, the console and the gear are drawn at
		/// this, about the origin on the ground between the skids. The furniture is a person's size: built in metres
		/// (InMetres) or grown back about its foot (PersonSized); and the door's radius is in metres (DoorRadius)
		public const float ShipScale = 0.5f;

		/// The iris's opening radius in metres: 2.2 m across for the 2 m astronaut, as the shuttle's (the model's 2.6 m
		/// iris and its ring didn't fit the half-size tail)
		public const float DoorRadius = 1.1f;
		public const float RingDepth = 0.04f + 12 * 0.03f + 0.06f;
		public const float ThreshZ = FloorZ + 0.15f;
		public const float Clearance = 3.61f; // the hull's floor over the ground
		public const float SectionCentre = 6.5f; // the hull section's centre height, the loft's spine

		/// The hull skin's section at the tail (build_ship.py's TAIL_OUTLINE), about SectionCentre, wound so
		/// Curve to Mesh's faces point out
		public const string HullSection = "-2.35,-2.89; -2.85,-2.31; -3.41,0.31; -2.39,2.07; 0,2.9; 2.39,2.07; 3.41,0.31; 2.85,-2.31; 2.35,-2.89; 0,-2.89";

		/// The inner skin (INNER), flipped after sweeping so it faces into the cabin
		public const string InnerSection = "-2.24,-2.65; -2.64,-2.2; -3.12,0.27; -2.23,1.87; 0,2.65; 2.23,1.87; 3.12,0.27; 2.64,-2.2; 2.24,-2.65";

		public static readonly Color Hull = Grey(0.632f);
		public static readonly Color Dark = Grey(0.142f);
		public static readonly Color Black = Grey(0.02f);
		public static readonly Color HullSupport = Grey(0.151f);
		public static readonly Color Netting = new(0.82f, 0.82f, 0.8f);
		public static readonly Color Screen = new(0.05f, 0.09f, 0.14f);
		public static readonly Color Rungs = Grey(0.55f);
		public static readonly Color InnerHull = Grey(0.292f);
		public static readonly Color Support = Grey(0.151f);
		public static readonly Color Skids = Grey(0.208f);
		public static readonly Color Thruster = new(0.292f, 0.288f, 0.292f);
		public static readonly Color ThrusterHolder = Grey(0.425f);
		public static readonly Color Tanks = new(0.877f, 0.443f, 0.203f);
		public static readonly Color Window = new(0.325f, 0.252f, 0.821f);
		public static readonly Color Seat = new(0.317f, 0.519f, 0.242f);
		public static readonly Color Terminal = new(0.443f, 0.358f, 0.358f);
		public static readonly Color Floor = Grey(0.06f);
		public static readonly Color White = new(0.819f, 0.942f, 1f);

		private static Color Grey(float v) => new(v, v, v);
		private static Vector3 V(float xb, float yb, float zb) => new(-xb, zb, -yb);
		private static Vector3 S(float sx, float sy, float sz) => new(sx, sz, sy);

		/// The ship's inputs (name, kind, default, slider range); each part declares the ones it reads, and its compound
		/// node passes them through from the ship's
		private static readonly (string Name, ValueKind Kind, object Value, float Min, float Max, bool Range, string Tip)[] ShipInputs = { ("Hull Length", ValueKind.Float, HullLength, 8, 20, true, "The hull's length from the nose's collar to the tail, in the model's numbers (metres at full size; the ship is drawn at ShipScale); the tail and rear skids move back with it"), ("Ground Clearance", ValueKind.Float, Clearance, 2, 6, true, "Height of the cabin floor's underside over the ground, in the model's numbers (metres at full size; the ship is drawn at ShipScale); the skids' struts stretch to suit"), ("Door Radius", ValueKind.Float, DoorRadius, 0.9f, 1.25f, true, "The iris door's opening radius in metres (the ship is drawn at ShipScale; the door stays a person's size); the ring and blades scale with it"), ("Hull Colour", ValueKind.Color, Hull, 0, 1, false, "The hull, transom, lockers and cabinets"), ("Trim Colour", ValueKind.Color, Dark, 0, 1, false, "The belly, threshold and porch"), ("Tank Colour", ValueKind.Color, Tanks, 0, 1, false, "The fuel tanks slung under the hull"), ("Window Colour", ValueKind.Color, Window, 0, 1, false, "The windscreen's tint"), ("Seat Colour", ValueKind.Color, Seat, 0, 1, false, "Every seat"), ("Iris Open", ValueKind.Float, 0f, 0, 1, true, "The iris door: 0 shut, 1 open (Live: the door's code sets it in play)"), ("Ladder Down", ValueKind.Float, 1f, 0, 1, true, "The ladder: 0 stowed, 1 down to flat ground (Live: the ladder's code sets it in play)") };

		/// The inputs that change while the game runs: a bake keeps the iris blades and ladder sections as moving
		/// pieces and freezes the rest of the ship
		private static readonly string[] LiveShipInputs = { "Iris Open", "Ladder Down" };

		/// The ship as a hierarchy of named parts (Majeric: each part identified by its compound node): the hull, the
		/// roof, the underside, the cabin and the tail ride on the ground clearance; the skids stand on the ground
		public static void Build(GraphBuilder b)
		{
			_top = b.Graph;
			foreach ((string Name, ValueKind Kind, object Value, float Min, float Max, bool Range, string Tip) input in ShipInputs)
			{
				b.Parameter(input.Name, input.Kind, input.Value, input.Min, input.Max, input.Range, input.Tip);
			}
			foreach (string name in LiveShipInputs)
			{
				b.Graph.Input(name).live = true;
			}

			// The tail assembly, built where the model has it and shifted back by any extra hull length
			GraphBuilder.NodeRef tailShift = b.Node("Utility/Math").Setting("Operation", "Multiply").From(ExtraLength(b), "Value", "A").Set("B", -1f);
			GraphBuilder.NodeRef tailOffset = b.Node("Utility/Combine XYZ").From(tailShift, "Value", "Z");
			GraphBuilder.NodeRef tail = b.Node("Geometry/Transform").From(Part(b, "Tail", Tail), "Geometry", "Geometry").From(tailOffset, "Vector", "Translation").Label("Tail, behind the hull");

			// Everything but the skids rides on the ground clearance
			GraphBuilder.NodeRef body = Join(b, Part(b, "Hull", HullPart), Part(b, "Roof", Roof), Part(b, "Underside", Underside), Part(b, "Cabin", Cabin), tail);
			GraphBuilder.NodeRef lift = b.Node("Utility/Math").Setting("Operation", "Subtract").FromInput("Ground Clearance", "A").Set("B", Clearance).Label("Extra clearance");
			GraphBuilder.NodeRef liftVector = b.Node("Utility/Combine XYZ").From(lift, "Value", "Y");
			GraphBuilder.NodeRef bodyUp = b.Node("Geometry/Transform").From(body, "Geometry", "Geometry").From(liftVector, "Vector", "Translation").Label("Body on its legs");
			// The whole ship at its scale, about its origin on the ground between the skids
			b.Output(b.Node("Geometry/Transform").Set("Scale", Vector3.one * ShipScale).From(Join(b, bodyUp, Part(b, "Skids", SkidPairs)), "Geometry", "Geometry").Label("At the ship's scale"));
		}

		/// The ship graph being built, so its own parts are given the door's radius in the model's units (the Door
		/// Radius input is in metres; the whole ship is drawn at ShipScale afterwards)
		private static GeometryGraph _top;

		/// Something a person's size in the ship drawn at ShipScale: grown back to its own size about the middle of its
		/// foot (or, wall, the foot of its face against the wall on that side, +1 or -1, so it stays flush with the
		/// curving wall), so once the whole ship is scaled it stands where it was, moved in with the walls (the pilot's
		/// seat, the extinguisher)
		private static GraphBuilder.NodeRef PersonSized(GraphBuilder b, GraphBuilder.NodeRef part, int wall = 0)
		{
			GraphBuilder.NodeRef bounds = b.Node("Geometry/Bounding Box").From(part, "Geometry", "Geometry");
			GraphBuilder.NodeRef low = b.Node("Utility/Separate XYZ").From(bounds, "Min", "Vector");
			GraphBuilder.NodeRef high = b.Node("Utility/Separate XYZ").From(bounds, "Max", "Vector");
			GraphBuilder.NodeRef Mid(string axis) => b.Node("Utility/Math").Setting("Operation", "Multiply").Set("B", 0.5f).From(b.Node("Utility/Math").Setting("Operation", "Add").From(low, axis, "A").From(high, axis, "B"), "Value", "A");
			GraphBuilder.NodeRef Less(GraphBuilder.NodeRef value, string port) => b.Node("Utility/Math").Setting("Operation", "Multiply").Set("B", -1f).From(value, port, "A");
			GraphBuilder.NodeRef midX = wall > 0 ? b.Node("Utility/Math").Setting("Operation", "Add").Set("B", 0f).From(high, "X", "A") : wall < 0 ? b.Node("Utility/Math").Setting("Operation", "Add").Set("B", 0f).From(low, "X", "A") : Mid("X");
			GraphBuilder.NodeRef midZ = Mid("Z");
			GraphBuilder.NodeRef foot = b.Node("Utility/Combine XYZ").From(midX, "Value", "X").From(low, "Y", "Y").From(midZ, "Value", "Z");
			GraphBuilder.NodeRef back = b.Node("Utility/Combine XYZ").From(Less(midX, "Value"), "Value", "X").From(Less(low, "Y"), "Value", "Y").From(Less(midZ, "Value"), "Value", "Z");
			GraphBuilder.NodeRef atFoot = b.Node("Geometry/Transform").From(part, "Geometry", "Geometry").From(back, "Vector", "Translation");
			GraphBuilder.NodeRef grown = b.Node("Geometry/Transform").Set("Scale", Vector3.one / ShipScale).From(atFoot, "Geometry", "Geometry");
			return b.Node("Geometry/Transform").From(grown, "Geometry", "Geometry").From(foot, "Vector", "Translation").Label("A person's size");
		}

		/// A named part of the ship: its nodes built in a graph of their own (one compound node in the editor, opened
		/// to see inside), declaring the ship's inputs it reads; the compound node passes those through
		private static GraphBuilder.NodeRef Part(GraphBuilder b, string name, System.Func<GraphBuilder, GraphBuilder.NodeRef> build)
		{
			GraphBuilder inner = GraphBuilder.New(name);
			inner.Graph.hideFlags = HideFlags.DontSave;
			GraphBuilder.NodeRef made = build(inner);
			inner.Output(made, GeometryPort(made));
			int inputId = inner.Input.Data.id;
			foreach ((string Name, ValueKind Kind, object Value, float Min, float Max, bool Range, string Tip) input in ShipInputs)
			{
				if (inner.Graph.links.Exists(l => l.fromNode == inputId && l.fromPort == input.Name))
				{
					inner.Parameter(input.Name, input.Kind, input.Value, input.Min, input.Max, input.Range, input.Tip);
				}
			}
			GraphBuilder.NodeRef group = b.Node("Group/Node Group").Set("Graph", inner.Graph).Label(name);
			foreach (GraphParameter input in inner.Graph.inputs)
			{
				if (input.name == "Door Radius" && b.Graph == _top)
				{
					// In metres on the ship; in the model's units inside it (the ship is drawn at ShipScale)
					GraphBuilder.NodeRef design = b.Node("Utility/Math").Setting("Operation", "Divide").FromInput("Door Radius", "A").Set("B", ShipScale).Label("Door radius in the model's units");
					group.From(design, "Value", input.name);
				}
				else
				{
					group.FromInput(input.name, input.name);
				}
			}
			return group;
		}

		/// How much longer than the model the hull is: the tail assembly and the rear skids move back by it
		private static GraphBuilder.NodeRef ExtraLength(GraphBuilder b) => b.Node("Utility/Math").Setting("Operation", "Subtract").FromInput("Hull Length", "A").Set("B", HullLength).Label("Extra length");

		/// The hull's axis at the tail end (it follows the hull length)
		private static GraphBuilder.NodeRef TailEnd(GraphBuilder b)
		{
			GraphBuilder.NodeRef tailZ = b.Node("Utility/Math").Setting("Operation", "Subtract").Set("A", -HullFrontY).FromInput("Hull Length", "B").Label("Tail z");
			return b.Node("Utility/Combine XYZ").Set("Y", SectionCentre).From(tailZ, "Value", "Z");
		}

		/// The hull: the section swept from the nose cover to the tail (open at both ends: the nose and the transom
		/// close them), the nose, the inner skin, the belly and the middle and front bands
		private static GraphBuilder.NodeRef HullPart(GraphBuilder b)
		{
			GraphBuilder.NodeRef tube = Part(b, "Hull Tube", p =>
			{
				GraphBuilder.NodeRef section = p.Node("Curve/Curve From Points").Setting("Cyclic", true).Set("Points", HullSection).Label("Hull section");
				GraphBuilder.NodeRef spine = p.Node("Curve/Curve Line").Set("Start", new Vector3(0, SectionCentre, -HullFrontY - 0.04f)).From(TailEnd(p), "Vector", "End");
				GraphBuilder.NodeRef swept = p.Node("Curve/Curve to Mesh").From(spine, "Curve", "Curve").From(section, "Curve", "Profile Curve").Label("Hull tube");
				return p.Node("Mesh/Set Color").FromInput("Hull Colour", "Color").From(swept, "Mesh", "Geometry");
			});
			GraphBuilder.NodeRef innerSkin = Part(b, "Inner Skin", p =>
			{
				GraphBuilder.NodeRef inner = p.Node("Curve/Curve From Points").Setting("Cyclic", true).Set("Points", InnerSection).Label("Inner skin section");
				GraphBuilder.NodeRef innerSpine = p.Node("Curve/Curve Line").Set("Start", new Vector3(0, SectionCentre, -HullFrontY)).From(TailEnd(p), "Vector", "End");
				GraphBuilder.NodeRef swept = p.Node("Curve/Curve to Mesh").From(innerSpine, "Curve", "Curve").From(inner, "Curve", "Profile Curve");
				GraphBuilder.NodeRef innerIn = p.Node("Mesh/Flip Faces").From(swept, "Mesh", "Mesh").Label("Faces into the cabin");
				return p.Node("Mesh/Set Color").Set("Color", InnerHull).From(innerIn, "Mesh", "Geometry");
			});
			return Join(b, tube, Part(b, "Nose", Nose), innerSkin, Part(b, "Belly", p => SideProfile(p, BellyProfile, 5.173f, "Trim Colour")), Part(b, "Middle Hull Band", p => HullBand(p, HullBands[1])), Part(b, "Front Hull Band", p => HullBand(p, HullBands[2])));
		}

		/// The nose: the white cover (a collar) and the window, each a profile turned about the ship's axis, as the
		/// model's are (32 segments), shaded smooth; the cover is 2% taller than wide, like the model's. The black
		/// strap round the joint between the round collar and the hull's six-sided section (the model's Ring): a band
		/// turned about the nose's axis, wider than the hull's widest corner (3.50 m) all round, so it closes the
		/// joint (Majeric: it can't let air leak out)
		private static GraphBuilder.NodeRef Nose(GraphBuilder b)
		{
			GraphBuilder.NodeRef cover = Part(b, "Nose Cover", p =>
			{
				GraphBuilder.NodeRef coverProfile = p.Node("Curve/Curve From Points").Setting("Cyclic", true).Set("Points", CoverProfile).Label("Cover profile (r, 0, z)");
				GraphBuilder.NodeRef turned = p.Node("Mesh/Revolve").Set("Segments", 32).From(coverProfile, "Curve", "Profile").Label("Nose cover");
				GraphBuilder.NodeRef coverPlaced = p.Node("Geometry/Transform").Set("Translation", new Vector3(0, NoseAxisY, 0)).Set("Scale", new Vector3(1, 1.022f, 1)).From(turned, "Mesh", "Geometry");
				GraphBuilder.NodeRef coverSmooth = p.Node("Mesh/Set Shade Smooth").From(coverPlaced, "Geometry", "Geometry");
				return p.Node("Mesh/Set Color").Set("Color", White).From(coverSmooth, "Geometry", "Geometry");
			});
			GraphBuilder.NodeRef window = Part(b, "Window", p =>
			{
				GraphBuilder.NodeRef windowOut = p.Node("Curve/Curve From Points").Set("Points", WindowOuter).Label("Window, outer skin");
				GraphBuilder.NodeRef windowIn = p.Node("Curve/Curve From Points").Set("Points", WindowInner).Label("Window, inner skin");
				GraphBuilder.NodeRef glassOut = p.Node("Mesh/Revolve").Set("Segments", 32).From(windowOut, "Curve", "Profile");
				GraphBuilder.NodeRef glassIn = p.Node("Mesh/Revolve").Set("Segments", 32).Set("Flip", true).From(windowIn, "Curve", "Profile").Label("Faces into the cabin");
				GraphBuilder.NodeRef glassOutMat = p.Node("Mesh/Set Material").Set("Material Index", WindowMaterial).From(glassOut, "Mesh", "Geometry");
				GraphBuilder.NodeRef glassInMat = p.Node("Mesh/Set Material").Set("Material Index", WindowInsideMaterial).From(glassIn, "Mesh", "Geometry");
				GraphBuilder.NodeRef glass = p.Node("Geometry/Join Geometry").From(glassOutMat, "Geometry", "Geometry 1").From(glassInMat, "Geometry", "Geometry 2");
				GraphBuilder.NodeRef glassPlaced = p.Node("Geometry/Transform").Set("Translation", new Vector3(0, NoseAxisY, 0)).From(glass, "Geometry", "Geometry");
				GraphBuilder.NodeRef glassSmooth = p.Node("Mesh/Set Shade Smooth").From(glassPlaced, "Geometry", "Geometry");
				GraphBuilder.NodeRef coloured = p.Node("Mesh/Set Color").FromInput("Window Colour", "Color").From(glassSmooth, "Geometry", "Geometry").Label("Window (transparent materials)");
				// Its own object, named as the model's: the game hides the windscreen while piloting
				return p.Node("Geometry/Named Object").From(coloured, "Geometry", "Geometry").Set("Name", "Front Window");
			});
			GraphBuilder.NodeRef strap = Part(b, "Joint Strap", p =>
			{
				GraphBuilder.NodeRef strapProfile = p.Node("Curve/Curve From Points").Setting("Cyclic", true).Set("Points", JointStrapProfile).Label("Strap profile (r, 0, z)");
				GraphBuilder.NodeRef turned = p.Node("Mesh/Revolve").Set("Segments", 32).From(strapProfile, "Curve", "Profile").Label("Joint strap");
				GraphBuilder.NodeRef strapPlaced = p.Node("Geometry/Transform").Set("Translation", new Vector3(0, NoseAxisY, 0)).From(turned, "Mesh", "Geometry");
				GraphBuilder.NodeRef strapSmooth = p.Node("Mesh/Set Shade Smooth").From(strapPlaced, "Geometry", "Geometry");
				return Paint(p, strapSmooth, "Geometry", Dark);
			});
			return Join(b, cover, window, strap);
		}

		/// Lague's fixed parts on the roof: the comms dish and the telescope (build_ship.py's telescope(): in the
		/// model's Hardware_D): a dark base tapering 0.55 to 0.5 m, the tube leaning 26.6 degrees to the nose, and its
		/// black end cap tapering to 0.24 m
		private static GraphBuilder.NodeRef Roof(GraphBuilder b)
		{
			GraphBuilder.NodeRef dish = b.Node("Group/Node Group").Set("Graph", Dish()).Label("Comms Dish");
			GraphBuilder.NodeRef telescope = Part(b, "Telescope", p =>
			{
				GraphBuilder.NodeRef scopeBase = Cyl(p, "Mesh/Cone", 12, 0.55f, 0.35f, V(0, -3.2f, 9.35f + 0.175f), Vector3.zero, Dark, top: 0.5f).Label("Telescope base");
				Vector3 tilt = new Vector3(0, 1, 0.5f).normalized;
				Vector3 tubeStart = new Vector3(0, 9.7f, 3.2f);
				GraphBuilder.NodeRef scopeTube = Cyl(p, "Mesh/Cylinder", 10, 0.28f, 1.3f, tubeStart + tilt * 0.65f, new Vector3(26.57f, 0, 0), Hull).Label("Telescope tube");
				GraphBuilder.NodeRef scopeCap = Cyl(p, "Mesh/Cone", 10, 0.28f, 0.1f, tubeStart + tilt * 1.35f, new Vector3(26.57f, 0, 0), Black, top: 0.24f).Label("Telescope cap");
				return Join(p, scopeBase, scopeTube, scopeCap);
			});
			return Join(b, dish, telescope);
		}

		/// Under the hull: the slung tanks and the headlight
		private static GraphBuilder.NodeRef Underside(GraphBuilder b) => Join(b, Part(b, "Slung Tanks", SlungTanks), Part(b, "Headlight", Headlight));

		/// The cabin: the floor, the cockpit, the three stations, the lockers, the ceiling and the wall fittings, with
		/// box colliders on what the astronaut walks on or into
		private static GraphBuilder.NodeRef Cabin(GraphBuilder b) => Join(b, Part(b, "Floor", CabinFloor), Part(b, "Cockpit", Cockpit), Part(b, "Stations", Stations), FittedInside(b, InMetres(b, Part(b, "Cubbies", Cubbies))), Part(b, "Ceiling", Ceiling), Part(b, "Wall Fittings", WallFittings), Part(b, "Cabin Anchors", p => Anchors(p, System.Array.FindAll(CabinAnchors, a => !StationAnchor(a.Name) && !a.Name.StartsWith("Bed_")))));

		/// The floor: a slab cut by the hull (Majeric: a box the hull cuts out, so the floor is even wall to wall).
		/// Aft of the nose, the slab meets the hull's inner section swept the cabin's length; in the nose, the nose's
		/// inside (the solid the console is cut with too). Its top is FloorTop, just above the inner skin. Then the
		/// seams (the model's CabinFloor): dark strips a metre wide every 0.85 m down the middle
		/// The cabin's inside, the hull's inner skin closed at the ends (the model's units): the cookie cutter that what
		/// stands in the cabin is intersected with so nothing pokes through the walls (Majeric, 2026-10-06)
		private static GraphBuilder.NodeRef CabinInside(GraphBuilder b)
		{
			GraphBuilder.NodeRef inner = b.Node("Curve/Curve From Points").Setting("Cyclic", true).Set("Points", InnerSection).Label("Inner skin section");
			GraphBuilder.NodeRef cabinInsideLine = b.Node("Curve/Curve Line").Set("Start", new Vector3(0, SectionCentre, NoseFloorStart + 0.1f)).From(TailEnd(b), "Vector", "End");
			return b.Node("Curve/Curve to Mesh").Set("Fill Caps", true).From(cabinInsideLine, "Curve", "Curve").From(inner, "Curve", "Profile Curve").Label("Inside the hull");
		}

		/// What stands in the cabin, cut to the hull's inside (CabinInside): it can be built against the wall at its
		/// widest and is trimmed flush with the curve
		private static GraphBuilder.NodeRef FittedInside(GraphBuilder b, GraphBuilder.NodeRef part, bool backInMetres = false)
		{
			GraphBuilder.NodeRef fitted = b.Node("Mesh/Boolean").Setting("Operation", "Intersect").From(part, "Geometry", "Mesh A").From(CabinInside(b), "Mesh", "Mesh B").Label("Fitted inside the hull");
			// (the cutter is in the model's units: something built in metres goes in through InMetres and, inside a
			// part that is in metres, comes back out)
			return backInMetres ? b.Node("Geometry/Transform").Set("Scale", Vector3.one * ShipScale).From(fitted, "Mesh", "Geometry").Label("Back in metres") : fitted;
		}

		private static GraphBuilder.NodeRef CabinFloor(GraphBuilder b)
		{
			GraphBuilder.NodeRef cabinLength = b.Node("Utility/Math").Setting("Operation", "Add").FromInput("Hull Length", "A").Set("B", NoseFloorStart + HullFrontY - 0.02f).Label("Cabin floor length (to 2 cm short of the tail)");
			GraphBuilder.NodeRef cabinHalf = b.Node("Utility/Math").Setting("Operation", "Multiply").From(cabinLength, "Value", "A").Set("B", 0.5f);
			GraphBuilder.NodeRef cabinZ = b.Node("Utility/Math").Setting("Operation", "Subtract").Set("A", NoseFloorStart).From(cabinHalf, "Value", "B");
			GraphBuilder.NodeRef slabSize = b.Node("Utility/Combine XYZ").Set("X", 7.2f).Set("Y", FloorTop - (FloorZ - 0.13f)).From(cabinLength, "Value", "Z");
			GraphBuilder.NodeRef slabAt = b.Node("Utility/Combine XYZ").Set("Y", (FloorTop + FloorZ - 0.13f) / 2).From(cabinZ, "Value", "Z");
			GraphBuilder.NodeRef slab = b.Node("Geometry/Transform").From(b.Node("Mesh/Cube").From(slabSize, "Vector", "Size"), "Mesh", "Geometry").From(slabAt, "Vector", "Translation").Label("Cabin slab");
			GraphBuilder.NodeRef cabinFloor = b.Node("Mesh/Boolean").Setting("Operation", "Intersect").From(slab, "Geometry", "Mesh A").From(CabinInside(b), "Mesh", "Mesh B").Label("Cabin floor, cut by the hull");
			GraphBuilder.NodeRef noseSlab = Box(b, new Vector3(7.2f, FloorTop - (FloorZ - 0.13f), 9.2f - NoseFloorStart), new Vector3(0, (FloorTop + FloorZ - 0.13f) / 2, (9.2f + NoseFloorStart) / 2), Floor);
			GraphBuilder.NodeRef noseFloor = b.Node("Mesh/Boolean").Setting("Operation", "Intersect").From(noseSlab, "Geometry", "Mesh A").From(NoseInside(b), "Geometry", "Mesh B").Label("Nose floor, cut by the collar and window");
			GraphBuilder.NodeRef floorColour = b.Node("Mesh/Set Color").Set("Color", Floor).From(Join(b, cabinFloor, noseFloor), "Geometry", "Geometry").Label("Floor");
			GraphBuilder.NodeRef floor = b.Node("Geometry/Box Collider").From(floorColour, "Geometry", "Geometry").Set("Name", "COL_Floor");
			GraphBuilder.NodeRef seams = Part(b, "Floor Seams", p => Row(p, new Vector3(1f, 0.006f, 0.04f), Dark, new Vector3(0, FloorTop + 0.003f, -5.8f), new Vector3(0, FloorTop + 0.003f, 1f), 9));
			return Join(b, floor, seams);
		}

		/// The cockpit: the pilot's console cut to fit the nose, its controls, the pilot's seat and the fire
		/// extinguisher on the starboard wall
		private static GraphBuilder.NodeRef Cockpit(GraphBuilder b)
		{
			GraphBuilder.NodeRef console = Part(b, "Pilot Console", p => Collide(p, PilotConsole(p, NoseInside(p)), "COL_Terminal"));
			return Join(b, console, Part(b, "Pilot Controls", PilotControls), InMetres(b, b.Node("Geometry/Transform").Set("Translation", PilotChairAt(Vector3.zero)).From(Part(b, "Pilot Seat", PilotSeat), "Geometry", "Geometry").Label("Pilot's chair, in metres")), PersonSized(b, Part(b, "Fire Extinguisher", FireExtinguisher), 1));
		}

		/// The pilot's seat, a person's size (Majeric, 2026-10-03: "the captain's chair is a bit big"; the model's was a
		/// 1.38 m cushion nearly a metre up): a pedestal, a cushion with softened edges at a chair's height for the
		/// driving pose, and a back leaning back with a headrest, the armrests and their controls. It faces the console;
		/// the pilot's view (the camera) stays where it was
		public const float PilotCushionTop = FloorZ + 0.38f;

		public const float PilotCushionZ = 6.55f;
		public const float PilotArmOffset = 0.37f;

		private static GraphBuilder.NodeRef PilotSeat(GraphBuilder b) => Chair(b, true, "COL_PilotSeat", "COL_PilotSeatBack");

		/// The pilot's chair (pedestal, cushion, back, headrest and armrests, the joystick and throttle on the armrests
		/// with controls), built in the cockpit at a person's size; the stations' chairs are the same without the
		/// controls (Majeric, 2026-10-06)
		private static GraphBuilder.NodeRef Chair(GraphBuilder b, bool controls, string panName, string backName)
		{
			const float width = 0.62f, depth = 0.6f, thick = 0.12f;
			GraphBuilder.NodeRef pedestal = Box(b, new Vector3(0.36f, PilotCushionTop - thick - FloorZ, 0.5f), new Vector3(PilotSeatX, (FloorZ + PilotCushionTop - thick) / 2, PilotCushionZ), "Seat Colour").Label("Seat pedestal");
			GraphBuilder.NodeRef cushion = Paint(b, b.Node("Mesh/Bevel").Set("Width", 0.03f).From(Box(b, new Vector3(width, thick, depth), new Vector3(PilotSeatX, PilotCushionTop - thick / 2, PilotCushionZ), "Seat Colour"), "Geometry", "Mesh"), "Mesh", "Seat Colour").Label("Seat cushion");
			GraphBuilder.NodeRef pilotPan = Collide(b, Join(b, pedestal, cushion), panName);
			GraphBuilder.NodeRef back = b.Node("Geometry/Transform").Set("Translation", new Vector3(PilotSeatX, 0, 0)).From(SideProfile(b, PilotBackProfile, width, "Seat Colour"), "Geometry", "Geometry").Label("Seat back");
			GraphBuilder.NodeRef headrest = Box(b, new Vector3(0.36f, 0.2f, 0.12f), new Vector3(PilotSeatX, PilotCushionTop + 0.85f, PilotCushionZ - 0.42f), "Seat Colour").Label("Headrest");
			GraphBuilder.NodeRef pilotBack = Collide(b, Join(b, Part(b, "Armrests", p => PilotArmrests(p, controls)), back, headrest), backName);
			return Join(b, pilotPan, pilotBack);
		}

		/// The three stations (one Station graph, placed three times) and what sets each apart
		private static GraphBuilder.NodeRef Stations(GraphBuilder b)
		{
			GeometryGraph stationGraph = Station();
			GraphBuilder.NodeRef At(float side, float z, string name) => b.Node("Group/Node Group").Set("Graph", stationGraph).Set("Side", side).Set("Z", z).Set("Length", 2f).FromInput("Seat Colour", "Seat Colour").FromInput("Hull Colour", "Hull Colour").Label(name);
			// Compact stations in metres against the half-size cabin's walls (Majeric, 2026-10-06: keep all four), at the
			// model's places along the cabin; the extras on the walls go with the hull
			// (spaced along the cabin so the pilot has room to stand up behind the pilot's chair and each chair is clear of
			// the next; the telescope's desk and the comms' meet a rib, as the model's did)
			GraphBuilder.NodeRef compact = Join(b, CompactStation(b, "Telescope", 1, 1.65f), CompactStation(b, "Comms", -1, 0.3f), CompactStation(b, "Engineering", -1, -1.3f));
			return Join(b, InMetres(b, compact.Label("Compact stations")), StationExtras(b));
		}

		/// The lockers along the port wall and their fronts
		private static GraphBuilder.NodeRef Lockers(GraphBuilder b) => Join(b, Collide(b, Box(b, new Vector3(0.52f, 1.92f, 4.8f), V(-2.04f, 3.0f, FloorZ + 0.96f), "Hull Colour"), "COL_Lockers").Label("Locker block"), Part(b, "Locker Fronts", LockerFronts));

		/// The ceiling: its lights and the overhead (ribs, ducts and hangers)
		private static GraphBuilder.NodeRef Ceiling(GraphBuilder b) => Join(b, Part(b, "Ceiling Lights", CeilingLights), Part(b, "Overhead", Overhead));

		/// On the walls: the wall fitting, the two cat shelves and the starboard fittings
		private static GraphBuilder.NodeRef WallFittings(GraphBuilder b)
		{
			// Drawn with the hull the shelves came down to the screens (a metre over the floor): lifted 1.52 in the model's
			// units (to 1.72 m) and in 0.15 to the narrower wall there, their cat beds with them (cutting the netted shelves
			// to the wall took 0.4 s; only the shelf's top outer edge goes 2 cm into the hull's skin)
			GraphBuilder.NodeRef Lifted(int side, GraphBuilder.NodeRef shelf) => b.Node("Geometry/Transform").Set("Translation", new Vector3(-side * 0.15f, 1.52f, 0)).From(Join(b, shelf, Anchors(b, System.Array.FindAll(CabinAnchors, a => a.Name.StartsWith("Bed_") && Mathf.Sign(a.At.x) == side))), "Geometry", "Geometry").Label("Over the heads");
			GraphBuilder.NodeRef starboard = Lifted(1, Part(b, "Starboard Cat Shelf", p => CatShelf(p, 1, -3.0f, 4.8f, -5.1f, 4)));
			GraphBuilder.NodeRef port = Lifted(-1, Part(b, "Port Cat Shelf", p => CatShelf(p, -1, -1.85f, 8.5f, -4.9f, 6)));
			return Join(b, starboard, port);
		}

		/// The skids: one side of each pair built by the Skid group and mirrored; the rear pair follows the tail.
		/// One skid built once, placed front and rear (the same inputs make the same shape: no need to build it twice)
		private static GraphBuilder.NodeRef SkidPairs(GraphBuilder b)
		{
			GraphBuilder.NodeRef skid = b.Node("Group/Node Group").Set("Graph", Skid()).FromInput("Ground Clearance", "Clearance").Label("Skid");
			GraphBuilder.NodeRef frontAt = b.Node("Geometry/Transform").Set("Translation", new Vector3(0, 0, 5.85f)).From(skid, "Geometry", "Geometry").Label("Front skid");
			GraphBuilder.NodeRef rearZ = b.Node("Utility/Math").Setting("Operation", "Subtract").Set("A", -5.05f).From(ExtraLength(b), "Value", "B");
			GraphBuilder.NodeRef rearAt = b.Node("Utility/Combine XYZ").From(rearZ, "Value", "Z");
			GraphBuilder.NodeRef rearMoved = b.Node("Geometry/Transform").From(skid, "Geometry", "Geometry").From(rearAt, "Vector", "Translation").Label("Rear skid");
			return b.Node("Mesh/Mirror").From(Join(b, frontAt, rearMoved), "Geometry", "Geometry").Label("Both sides' skids");
		}

		/// The tail: the transom with the door opening, the threshold and porch, the iris, the ladder, the engines
		/// and the rear hull band, all in the model's place
		private static GraphBuilder.NodeRef Tail(GraphBuilder b) => Join(b, Part(b, "Door", Door), Part(b, "Iris", Iris), Part(b, "Ladder", LadderPart), Part(b, "Engines", Engines), Part(b, "Rear Hull Band", p => HullBand(p, HullBands[0])));

		/// The model's empties the game finds the ship's parts by (ShipStationsBuilder, IrisDoor, Ladder, CatRescue,
		/// ShipModules): name, position and rotation, measured from Ship.fbx (they keep Blender's axes, Z up and -Y
		/// the way they face, so their rotations are copied exactly; the hardpoints keep Blender's ".003" too). The cabin's ride with the body, the tail's
		/// Blender's Z-up axes in Unity's frame: the rotation most of the model's empties have
		private static readonly Quaternion Upright = new(-0.707107f, 0, 0, 0.707107f);

		/// with the tail when the hull stretches.
		public static readonly (string Name, Vector3 At, Quaternion Turn)[] CabinAnchors = { ("Seat_Comms_Point", new(-0.99f, 5.0f, 0.3f), new(-0.5f, -0.5f, -0.5f, 0.5f)), ("Seat_Engineering_Point", new(-0.99f, 5.0f, -3.3f), new(-0.5f, -0.5f, -0.5f, 0.5f)), ("Seat_Telescope_Point", new(0.99f, 5.0f, 3.4f), new(-0.5f, 0.5f, 0.5f, 0.5f)), ("Zone_Comms", new(-0.99f, 4.83f, 0.3f), Upright), ("Zone_Engineering", new(-0.99f, 4.83f, -3.3f), Upright), ("Zone_Telescope", new(0.99f, 4.83f, 3.4f), Upright), ("Bed_00", new(-2.7018f, 5.75f, 1.8f), new(0.073913f, 0.703233f, 0.703233f, -0.073913f)), ("Bed_01", new(-2.7018f, 5.75f, 0.4f), new(-0.703233f, -0.073913f, -0.073913f, 0.703233f)), ("Bed_02", new(-2.7018f, 5.75f, -1.0f), new(-0.073913f, 0.703233f, 0.703233f, 0.073913f)), ("Bed_03", new(-2.7018f, 5.75f, -2.4f), new(-0.703233f, 0.073913f, 0.073913f, 0.703233f)), ("Bed_04", new(-2.7018f, 5.75f, -3.8f), new(-0.073913f, 0.703233f, 0.703233f, 0.073913f)), ("Bed_05", new(-2.7018f, 5.75f, -5.2f), new(-0.703233f, -0.073913f, -0.073913f, 0.703233f)), ("Bed_06", new(2.7018f, 5.75f, -0.95f), new(0.073913f, 0.703233f, 0.703233f, -0.073913f)), ("Bed_07", new(2.7018f, 5.75f, -1.85f), new(-0.703233f, -0.073913f, -0.073913f, 0.703233f)), ("Bed_08", new(2.7018f, 5.75f, -2.75f), new(-0.073913f, 0.703233f, 0.703233f, 0.073913f)), ("Bed_09", new(2.7018f, 5.75f, -3.65f), new(-0.703233f, 0.073913f, 0.073913f, 0.703233f)), ("Bed_10", new(2.7018f, 5.75f, -4.55f), new(-0.073913f, 0.703233f, 0.703233f, 0.073913f)), ("Bed_11", new(2.7018f, 5.75f, -5.2f), new(-0.703233f, -0.073913f, -0.073913f, 0.703233f)), ("HP_Dish.003", new(0, 9.5f, -1.2f), Upright), ("HP_Telescope.003", new(0, 9.35f, 3.2f), Upright), };

		/// The tail's empties, in the model's place (the tail moves back as the hull stretches)
		public static readonly (string Name, Vector3 At, Quaternion Turn)[] TailAnchors = { ("Tail_D", Vector3.zero, Upright), ("LadderTop", new(0, 3.96f, -7.36f), Upright), ("Panel_DoorInside", new(-2.5f, 5.18f, -6.355f), Upright), ("Panel_DoorPorch", new(-2.5f, 4.83f, -7.125f), Upright), ("Zone_DoorInside", new(-1.4f, 4.83f, -5.41f), Upright), ("Zone_DoorLadder", new(0, 0.8f, -8.06f), Upright), ("Zone_DoorOutside", new(0, 1.6f, -5.46f), Upright), ("Zone_DoorPorch", new(-0.8f, 4.98f, -7.71f), Upright), ("HP_Pod_L.003", new(3.9f, 5.0f, -5.4f), Upright), ("HP_Pod_R.003", new(-3.9f, 5.0f, -5.4f), Upright), ("HP_Tail.003", new(0, 7.6f, -6.66f), Upright), ("IrisPivot_D_0", new(-1.45f, 5.13f, -6.68f), Upright), ("IrisPivot_D_1", new(-1.2557f, 5.855f, -6.71f), Upright), ("IrisPivot_D_2", new(-0.725f, 6.3857f, -6.74f), Upright), ("IrisPivot_D_3", new(0, 6.58f, -6.77f), Upright), ("IrisPivot_D_4", new(0.725f, 6.3857f, -6.8f), Upright), ("IrisPivot_D_5", new(1.2557f, 5.855f, -6.83f), Upright), ("IrisPivot_D_6", new(1.45f, 5.13f, -6.86f), Upright), ("IrisPivot_D_7", new(1.2557f, 4.405f, -6.89f), Upright), ("IrisPivot_D_8", new(0.725f, 3.8743f, -6.92f), Upright), ("IrisPivot_D_9", new(0, 3.68f, -6.95f), Upright), ("IrisPivot_D_10", new(-0.725f, 3.8743f, -6.98f), Upright), ("IrisPivot_D_11", new(-1.2557f, 4.405f, -7.01f), Upright), };

		/// The anchors as Anchor nodes (no geometry, only named points)
		private static GraphBuilder.NodeRef Anchors(GraphBuilder b, (string Name, Vector3 At, Quaternion Turn)[] anchors)
		{
			List<GraphBuilder.NodeRef> parts = new List<GraphBuilder.NodeRef>();
			foreach ((string name, Vector3 at, Quaternion turn) in anchors)
			{
				parts.Add(b.Node("Geometry/Anchor").Set("Name", name).Set("Translation", at).Set("Rotation", turn.eulerAngles).Label(name));
			}
			return Join(b, parts.ToArray());
		}

		/// The door's colliders, as the model's (build_ship.py): the transom round the opening in four blocks, eight
		/// boxes tangent to the opening so the doorway is round, and COL_Door, the disc that makes the shut door
		/// solid (IrisDoor switches it off half open). For the standard door radius (DoorRadius, a person's size in
		/// the half-size ship; the model's were for its 1.3 m: a 1.3 m doorway once halved)
		private static GraphBuilder.NodeRef DoorColliders(GraphBuilder b)
		{
			const float radius = DoorRadius / ShipScale, ap = radius + 0.02f;
			float tz = FloorZ + radius;
			float z = -(TailY + DoorY) / 2;
			List<GraphBuilder.NodeRef> parts = new List<GraphBuilder.NodeRef>
			{
				ColliderBox(b, "COL_Transom_L", new Vector3(3.6f - ap, 6.2f, 0.3f), new Vector3((3.6f + ap) / 2, 6.5f, z), 0), ColliderBox(b, "COL_Transom_R", new Vector3(3.6f - ap, 6.2f, 0.3f), new Vector3(-(3.6f + ap) / 2, 6.5f, z), 0), ColliderBox(b, "COL_Transom_T", new Vector3(2 * ap, 9.6f - (tz + ap), 0.3f), new Vector3(0, (9.6f + tz + ap) / 2, z), 0), ColliderBox(b, "COL_Transom_B", new Vector3(2 * ap, FloorZ - 0.02f - 3.4f, 0.3f), new Vector3(0, (FloorZ - 0.02f + 3.4f) / 2, z), 0),
			};
			for (int k = 0; k < 8; k++)
			{
				float a = 45f * k + 22.5f;
				float r = a * Mathf.Deg2Rad;
				Vector3 centre = new Vector3(-Mathf.Cos(r) * (ap + 0.25f), tz + Mathf.Sin(r) * (ap + 0.25f), z);
				parts.Add(ColliderBox(b, "COL_DoorFrame_" + k, new Vector3(1.1f * radius / Aperture, 0.5f, 0.3f), centre, 90 - a));
			}

			float depth = RingDepth - 0.02f;
			GraphBuilder.NodeRef door = b.Node("Geometry/Cylinder Collider").Setting("Direction", "Z").Set("Fit Bounds", false).Set("Sides", 16).Set("Radius", radius + 0.15f).Set("Height", depth).Set("Name", "COL_Door");
			parts.Add(b.Node("Geometry/Transform").From(door, "Geometry", "Geometry").Set("Translation", new Vector3(0, tz, -(DoorY + 0.01f + depth / 2))).Label("COL_Door"));
			return Join(b, parts.ToArray());
		}

		/// A named box collider with no mesh: size, centre, and a turn about the ship's length (degrees)
		private static GraphBuilder.NodeRef ColliderBox(GraphBuilder b, string name, Vector3 size, Vector3 centre, float turn)
		{
			GraphBuilder.NodeRef collider = b.Node("Geometry/Box Collider").From(b.Node("Mesh/Cube").Set("Size", size), "Mesh", "Geometry").Set("Name", name);
			GraphBuilder.NodeRef bare = b.Node("Geometry/Delete Geometry").Setting("Domain", "Face").From(collider, "Geometry", "Geometry");
			return b.Node("Geometry/Transform").From(bare, "Geometry", "Geometry").Set("Rotation", new Vector3(0, 0, turn)).Set("Translation", centre).Label(name);
		}

		/// The door's centre height (it grows with the door's radius, from the floor)
		private static GraphBuilder.NodeRef DoorHeight(GraphBuilder b) => b.Node("Utility/Math").Setting("Operation", "Add").FromInput("Door Radius", "A").Set("B", FloorZ).Label("Door centre height");

		/// The transom: the hull section as a 0.3 m slab, the opening cut by a cylinder of the door's radius; the
		/// threshold inside the door and the porch lip outside it (the ladder hangs from the porch)
		private static GraphBuilder.NodeRef Door(GraphBuilder b)
		{
			GraphBuilder.NodeRef section = b.Node("Curve/Curve From Points").Setting("Cyclic", true).Set("Points", HullSection);
			GraphBuilder.NodeRef slabSpine = b.Node("Curve/Curve Line").Set("Start", new Vector3(0, SectionCentre, -TailY)).Set("End", new Vector3(0, SectionCentre, -DoorY));
			GraphBuilder.NodeRef slab = b.Node("Curve/Curve to Mesh").Set("Fill Caps", true).From(slabSpine, "Curve", "Curve").From(section, "Curve", "Profile Curve").Label("Transom slab");
			GraphBuilder.NodeRef slabColour = b.Node("Mesh/Set Color").FromInput("Hull Colour", "Color").From(slab, "Mesh", "Geometry");
			GraphBuilder.NodeRef holeAt = b.Node("Utility/Combine XYZ").From(DoorHeight(b), "Value", "Y").Set("Z", -(TailY + 0.15f));
			GraphBuilder.NodeRef hole = b.Node("Mesh/Cylinder").Set("Vertices", 24).Set("Depth", 0.8f).FromInput("Door Radius", "Radius");
			GraphBuilder.NodeRef holeTurned = b.Node("Geometry/Transform").Set("Rotation", new Vector3(90, 0, 0)).From(hole, "Mesh", "Geometry");
			GraphBuilder.NodeRef holeMoved = b.Node("Geometry/Transform").From(holeTurned, "Geometry", "Geometry").From(holeAt, "Vector", "Translation");
			GraphBuilder.NodeRef holeColour = b.Node("Mesh/Set Color").Set("Color", Dark).From(holeMoved, "Geometry", "Geometry");
			GraphBuilder.NodeRef transom = b.Node("Mesh/Boolean").Setting("Operation", "Difference").From(slabColour, "Geometry", "Mesh A").From(holeColour, "Geometry", "Mesh B").Label("Door opening");
			GraphBuilder.NodeRef threshold = Collide(b, Box(b, S(1.3f, 0.28f, ThreshZ - FloorZ), V(0, DoorY - 0.15f, (FloorZ + ThreshZ) * 0.5f), "Trim Colour"), "COL_Threshold").Label("Threshold");
			GraphBuilder.NodeRef porch = Collide(b, Box(b, S(1.5f, 0.16f, 0.2f), V(0, DoorY + RingDepth + 0.01f + 0.08f, ThreshZ - 0.1f), "Trim Colour"), "COL_Porch").Label("Porch");
			return Join(b, transom, threshold, porch, Part(b, "Door Colliders", DoorColliders), Part(b, "Tail Anchors", p => Anchors(p, System.Array.FindAll(TailAnchors, a => !a.Name.StartsWith("IrisPivot_")))));
		}

		/// The iris ring (a rectangle swept round a circle, then turned to face aft), the twelve blades (Repeat adds
		/// one per run), sized with the door, opened by the Iris Open input, and the pins their pivots turn on, on
		/// the ring's aft face
		private static GraphBuilder.NodeRef Iris(GraphBuilder b)
		{
			GraphBuilder.NodeRef doorHeight = DoorHeight(b);
			GraphBuilder.NodeRef ringRadius = b.Node("Utility/Math").Setting("Operation", "Add").FromInput("Door Radius", "A").Set("B", 0.33f).Label("Ring mid radius");
			GraphBuilder.NodeRef ringPath = b.Node("Curve/Curve Circle").Set("Resolution", 24).From(ringRadius, "Value", "Radius");
			GraphBuilder.NodeRef ringProfile = b.Node("Curve/Quadrilateral").Set("Width", 0.66f).Set("Height", RingDepth);
			GraphBuilder.NodeRef ring = b.Node("Curve/Curve to Mesh").From(ringPath, "Curve", "Curve").From(ringProfile, "Curve", "Profile Curve").Label("Iris ring");
			GraphBuilder.NodeRef ringAt = b.Node("Utility/Combine XYZ").From(doorHeight, "Value", "Y").Set("Z", -(DoorY + 0.005f + RingDepth * 0.5f));
			GraphBuilder.NodeRef ringTurned = b.Node("Geometry/Transform").Set("Rotation", new Vector3(90, 0, 0)).From(ring, "Mesh", "Geometry");
			GraphBuilder.NodeRef ringMoved = b.Node("Geometry/Transform").From(ringTurned, "Geometry", "Geometry").From(ringAt, "Vector", "Translation");
			GraphBuilder.NodeRef ringColour = b.Node("Mesh/Set Color").FromInput("Hull Colour", "Color").From(ringMoved, "Geometry", "Geometry");
			GraphBuilder.NodeRef doorScale = b.Node("Utility/Math").Setting("Operation", "Divide").FromInput("Door Radius", "A").Set("B", Aperture).Label("Door size");
			GraphBuilder.NodeRef bladesColour = b.Node("Group/Repeat").Set("Iterations", 12).Set("Graph", IrisBlade()).From(BladeShape(b), "Geometry", "Blade").FromInput("Iris Open", "Open").From(doorHeight, "Value", "Height").From(doorScale, "Value", "Scale").Label("Iris blades");
			GraphBuilder.NodeRef pinCircleRadius = b.Node("Utility/Math").Setting("Operation", "Multiply").From(doorScale, "Value", "A").Set("B", IrisPivotRadius);
			GraphBuilder.NodeRef pinCircle = b.Node("Curve/Curve Circle").Setting("Plane", "XY").Set("Resolution", 12).From(pinCircleRadius, "Value", "Radius");
			GraphBuilder.NodeRef pin = Cyl(b, "Mesh/Cylinder", 8, 0.05f, 0.03f, Vector3.zero, new Vector3(90, 0, 0), Dark);
			GraphBuilder.NodeRef pins = b.Node("Point/Instance on Points").From(pinCircle, "Curve", "Points").From(pin, "Geometry", "Instance").From(b.Node("Input/Vector"), "Value", "Rotation");
			GraphBuilder.NodeRef pinsAt = b.Node("Utility/Combine XYZ").From(doorHeight, "Value", "Y").Set("Z", -(DoorY + RingDepth + 0.015f));
			GraphBuilder.NodeRef pinsPlaced = b.Node("Geometry/Transform").From(b.Node("Point/Realize Instances").From(pins, "Instances", "Geometry"), "Geometry", "Geometry").From(pinsAt, "Vector", "Translation").Label("Pivot pins");
			// The pivots' empties (the game's door stands at their middle) sized with the door about the floor line, as the
			// blades are: the model's are for its 1.3 m opening
			GraphBuilder.NodeRef pivots = Anchors(b, System.Array.FindAll(TailAnchors, a => a.Name.StartsWith("IrisPivot_")));
			GraphBuilder.NodeRef pivotsDown = b.Node("Geometry/Transform").Set("Translation", new Vector3(0, -FloorZ, 0)).From(pivots, "Geometry", "Geometry");
			GraphBuilder.NodeRef pivotSize = b.Node("Utility/Combine XYZ").From(doorScale, "Value", "X").From(doorScale, "Value", "Y").Set("Z", 1f);
			GraphBuilder.NodeRef pivotsSized = b.Node("Geometry/Transform").From(pivotsDown, "Geometry", "Geometry").From(pivotSize, "Vector", "Scale");
			GraphBuilder.NodeRef pivotsPlaced = b.Node("Geometry/Transform").Set("Translation", new Vector3(0, FloorZ, 0)).From(pivotsSized, "Geometry", "Geometry").Label("Pivot empties, with the door");
			return Join(b, ringColour, bladesColour, pinsPlaced, pivotsPlaced);
		}

		/// The ladder from the porch's aft edge (the model's LadderTop), its foot 0.4 m off the ground when down
		private static GraphBuilder.NodeRef LadderPart(GraphBuilder b)
		{
			GraphBuilder.NodeRef ladderTop = b.Node("Utility/Math").Setting("Operation", "Add").FromInput("Ground Clearance", "A").Set("B", LadderTopY - Clearance);
			GraphBuilder.NodeRef reach = b.Node("Utility/Math").Setting("Operation", "Subtract").From(ladderTop, "Value", "A").Set("B", 0.4f + LadderSection).Label("Reach below one section");
			GraphBuilder.NodeRef drop = b.Node("Utility/Math").Setting("Operation", "Multiply").From(reach, "Value", "A").FromInput("Ladder Down", "B");
			GraphBuilder.NodeRef length = b.Node("Utility/Math").Setting("Operation", "Add").From(drop, "Value", "A").Set("B", LadderSection).Label("Ladder length");
			GraphBuilder.NodeRef ladder = b.Node("Group/Node Group").Set("Graph", Ladder()).From(length, "Value", "Length").Label("Ladder sections");
			// A person's width (0.5 m between the rails) in the half-size ship: wider and deeper about its own line, its
			// length still the ship's, to the ground
			GraphBuilder.NodeRef wide = b.Node("Geometry/Transform").Set("Scale", new Vector3(1 / ShipScale, 1, 1 / ShipScale)).From(ladder, "Geometry", "Geometry").Label("A person's width");
			GraphBuilder.NodeRef ladderAt = b.Node("Utility/Combine XYZ").From(ladderTop, "Value", "Y").Set("Z", LadderTopZ);
			return b.Node("Geometry/Transform").From(wide, "Geometry", "Geometry").From(ladderAt, "Vector", "Translation");
		}

		/// The engines (the flank pods): a pair tucked under the hull inboard of the rear skids, and a pair on the
		/// roof (Majeric, 2026-09-30), each pair mirrored across the ship
		private static GraphBuilder.NodeRef Engines(GraphBuilder b)
		{
			GraphBuilder.NodeRef engineNozzle = b.Node("Group/Node Group").Set("Graph", RcsNozzle()).Set("Segments", 24).Label("Engine nozzle");
			return b.Node("Mesh/Mirror").From(Join(b, Pod(b, PodCentres[0], engineNozzle).Label("Lower engine"), Pod(b, PodCentres[1], engineNozzle).Label("Upper engine")), "Geometry", "Geometry").Label("Four engines");
		}

		/// The cabin's ceiling lights (the model's Hull.003, measured): on each side a thin panel following the roof's
		/// slope from the wall (x 2.2, 8.4 m up) almost to the middle (x 0.2, 9.1 m up), in two runs along the cabin.
		/// The model's panels glow; here each run has a real warm Point Light under it (real light sources only)
		public static readonly Vector2[] CeilingRuns = { new(-3.69f, -0.59f), new(0.45f, 2.08f) };

		public static readonly Color CeilingPanel = new(1f, 0.95f, 0.82f);

		// Warm white: the old olive (0.66, 0.58, 0.22) at intensity 1 and a 6 m range left the cabin murky (Majeric,
		// 2026-10-02). The lamps hang 3 m over the floor, so a range of about four times that reaches it (see real-lighting)
		public static readonly Color CabinLight = new(1f, 0.9f, 0.75f);

		private static GraphBuilder.NodeRef CeilingLights(GraphBuilder b)
		{
			List<GraphBuilder.NodeRef> parts = new List<GraphBuilder.NodeRef>();
			foreach (Vector2 run in CeilingRuns)
			{
				foreach (float side in new[] { -1f, 1f })
				{
					// A panel: the strip along the run (a box turned to the roof's slope)
					float slope = Mathf.Atan2(9.09f - 8.4f, 2.19f - 0.2f) * Mathf.Rad2Deg;
					GraphBuilder.NodeRef panel = b.Node("Geometry/Transform").Set("Rotation", new Vector3(0, 0, -side * slope)).Set("Translation", new Vector3(side * 1.195f, 8.745f, (run.x + run.y) / 2)).From(b.Node("Mesh/Cube").Set("Size", new Vector3(2.1f, 0.03f, run.y - run.x)), "Mesh", "Geometry");
					parts.Add(Paint(b, panel, "Geometry", CeilingPanel));
				}

				parts.Add(b.Node("Geometry/Point Light").Set("Position", new Vector3(0, 8.4f, (run.x + run.y) / 2)).Set("Color", CabinLight).Set("Range", 11f).Set("Intensity", 1.8f).Label("Ceiling lamp"));
			}

			return Join(b, parts.ToArray()).Label("Ceiling lights");
		}
		
		/// Count copies of a box (size, colour) evenly from start to end, inclusive: rails, slats, brackets, dividers
		private static GraphBuilder.NodeRef Row(GraphBuilder b, Vector3 size, object colour, Vector3 start, Vector3 end, int count)
		{
			GraphBuilder.NodeRef line = b.Node("Curve/Curve Line").Set("Start", start).Set("End", end);
			GraphBuilder.NodeRef points = b.Node("Curve/Curve to Points").Setting("Mode", "Count").Set("Count", count).From(line, "Curve", "Curve");
			GraphBuilder.NodeRef box = Box(b, size, Vector3.zero, colour);
			GraphBuilder.NodeRef copies = b.Node("Point/Instance on Points").From(points, "Points", "Points").From(box, "Geometry", "Instance").From(b.Node("Input/Vector"), "Value", "Rotation");
			return b.Node("Point/Realize Instances").From(copies, "Instances", "Geometry");
		}

		/// The lockers' fronts (the model's Lockers, measured): a dark divider between doors every 1.2 m, a black
		/// handle and a black vent on each of the four doors, on the lockers' face (x 1.775)
		private static GraphBuilder.NodeRef LockerFronts(GraphBuilder b)
		{
			GraphBuilder.NodeRef dividers = Row(b, new Vector3(0.01f, 1.82f, 0.024f), Dark, new Vector3(1.775f, 4.79f, -5.4f), new Vector3(1.775f, 4.79f, -0.6f), 5);
			GraphBuilder.NodeRef handles = Row(b, new Vector3(0.04f, 0.2f, 0.1f), Black, new Vector3(1.76f, 4.83f, -5.2f), new Vector3(1.76f, 4.83f, -1.6f), 4);
			GraphBuilder.NodeRef vents = Row(b, new Vector3(0.005f, 0.2f, 0.35f), Black, new Vector3(1.778f, 5.5f, -4.475f), new Vector3(1.778f, 5.5f, -0.875f), 4);
			return Join(b, dividers, handles, vents).Label("Locker fronts");
		}

		/// A cat shelf on a wall (the model's CatShelf_P and _S, measured): the shelf (0.5 m deep, 0.18 thick) on
		/// dark brackets every 1.4 m, and a netting rail along its cabin edge: slats every 16 cm between two straps.
		/// Side +1 is starboard (x 2.47 to 2.97); centre z and length; the first bracket's z and the bracket count.
		private static GraphBuilder.NodeRef CatShelf(GraphBuilder b, float side, float centreZ, float length, float firstBracket, int brackets)
		{
			GraphBuilder.NodeRef shelf = Box(b, new Vector3(0.5f, 0.18f, length), new Vector3(side * 2.722f, 5.78f, centreZ), HullSupport);
			GraphBuilder.NodeRef bracketRow = Row(b, new Vector3(0.4f, 0.3f, 0.04f), Dark, new Vector3(side * 2.772f, 5.54f, firstBracket), new Vector3(side * 2.772f, 5.54f, firstBracket + 1.4f * (brackets - 1)), brackets);
			int slats = Mathf.RoundToInt(length / 0.16f) + 1;
			GraphBuilder.NodeRef netting = Row(b, new Vector3(0.015f, 0.3f, 0.016f), Netting, new Vector3(side * 2.479f, 6.02f, centreZ - length / 2), new Vector3(side * 2.479f, 6.02f, centreZ + length / 2), slats);
			GraphBuilder.NodeRef lower = Box(b, new Vector3(0.015f, 0.016f, length), new Vector3(side * 2.479f, 6.02f, centreZ), Straps);
			GraphBuilder.NodeRef upper = Box(b, new Vector3(0.015f, 0.016f, length), new Vector3(side * 2.479f, 6.17f, centreZ), Straps);
			return Collide(b, Join(b, shelf, bracketRow, netting, lower, upper), side > 0 ? "COL_CatShelf_P" : "COL_CatShelf_S").Label(side > 0 ? "Cat shelf (starboard)" : "Cat shelf (port)");
		}

		/// The overhead (the model's Overhead, measured): three rib frames following the inside of the hull at z -4.1,
		/// -0.8 and 2.5 (a 0.5 m by 0.14 m section swept round the inner skin's outline, its outer half inside the hull
		/// wall; open at the bottom, since the original's ribs stop at the floor), the two ducts along the ceiling (x 1.55, 7.75 m up, z -6.2 to 5.2) and their hangers
		public static readonly float[] RibZ = { -4.1f, -0.8f, 2.5f };

		private static GraphBuilder.NodeRef Overhead(GraphBuilder b)
		{
			// The inner skin's outline in the xz plane (z = -y), so the swept rectangle's width runs radially; turned up
			StringBuilder outline = new StringBuilder();
			foreach (string pair in InnerSection.Split(';'))
			{
				string[] xy = pair.Split(',');
				if (outline.Length > 0)
				{
					outline.Append("; ");
				}
				outline.Append(xy[0].Trim() + ",0," + (-float.Parse(xy[1], System.Globalization.CultureInfo.InvariantCulture)).ToString(System.Globalization.CultureInfo.InvariantCulture));
			}

			GraphBuilder.NodeRef path = b.Node("Curve/Curve From Points").Setting("Cyclic", false).Set("Points", outline.ToString());
			GraphBuilder.NodeRef section = b.Node("Curve/Quadrilateral").Set("Width", 0.5f).Set("Height", 0.14f);
			GraphBuilder.NodeRef ring = b.Node("Curve/Curve to Mesh").Set("Fill Caps", true).From(path, "Curve", "Curve").From(section, "Curve", "Profile Curve");
			GraphBuilder.NodeRef upright = b.Node("Geometry/Transform").Set("Rotation", new Vector3(90, 0, 0)).From(ring, "Mesh", "Geometry").Label("A rib, round the inner skin");
			GraphBuilder.NodeRef ribColour = Paint(b, upright, "Geometry", Dark);
			List<GraphBuilder.NodeRef> parts = new List<GraphBuilder.NodeRef>();
			foreach (float z in RibZ)
			{
				parts.Add(b.Node("Geometry/Transform").Set("Translation", new Vector3(0, SectionCentre, z)).From(ribColour, "Geometry", "Geometry").Label("Rib"));
			}
			foreach (float side in new[] { -1f, 1f })
			{
				parts.Add(Cyl(b, "Mesh/Cylinder", 8, 0.27f, 11.4f, new Vector3(side * 1.55f, 7.75f, -0.5f), new Vector3(90, 0, 0), HullSupport).Label("Duct"));
				// The hangers sit at the model's own (uneven) spacing
				foreach (float z in new[] { -3.4f, 0.5f, 4.6f })
				{
					parts.Add(Box(b, new Vector3(0.556f, 0.947f, 0.059f), new Vector3(side * 1.803f, 8.21f, z), Dark).Label("Duct hanger"));
				}
			}

			return Join(b, parts.ToArray()).Label("Overhead");
		}

		/// The dark bands round the hull (the model's Hull.002 and Hull.004, measured): rings standing proud of the
		/// hull through to its inside, each (start z, end z, growth across, growth up and down) of the hull's section
		/// (the rear band 9 cm proud, the others 4 to 6 cm); the first rides with the tail, over the rear skid
		public static readonly Vector4[] HullBands = { new(-6.14f, -4.52f, 1.027f, 1.026f), new(-1.85f, 0.84f, 1.0146f, 1.0212f), new(2.89f, 4.01f, 1.012f, 1.0216f) };

		private static GraphBuilder.NodeRef HullBand(GraphBuilder b, Vector4 band)
		{
			Vector2 z = new Vector2(band.x, band.y);

			string Scaled(string section, float k, float ky = -1)
			{
				if (ky < 0)
				{
					ky = k;
				}
				StringBuilder points = new StringBuilder();
				foreach (string pair in section.Split(';'))
				{
					string[] xy = pair.Split(',');
					if (points.Length > 0)
					{
						points.Append("; ");
					}
					points.Append((float.Parse(xy[0], System.Globalization.CultureInfo.InvariantCulture) * k).ToString(System.Globalization.CultureInfo.InvariantCulture) + "," + (float.Parse(xy[1], System.Globalization.CultureInfo.InvariantCulture) * ky).ToString(System.Globalization.CultureInfo.InvariantCulture));
				}

				return points.ToString();
			}

			GraphBuilder.NodeRef Prism(string section, float z0, float z1)
			{
				GraphBuilder.NodeRef profile = b.Node("Curve/Curve From Points").Setting("Cyclic", true).Set("Points", section);
				GraphBuilder.NodeRef line = b.Node("Curve/Curve Line").Set("Start", new Vector3(0, SectionCentre, z0)).Set("End", new Vector3(0, SectionCentre, z1));
				return b.Node("Curve/Curve to Mesh").Set("Fill Caps", true).From(line, "Curve", "Curve").From(profile, "Curve", "Profile Curve");
			}

			// The hole a little larger than the inner skin, so the band's inside sits in the wall rather than on it
			GraphBuilder.NodeRef ring = b.Node("Mesh/Boolean").Setting("Operation", "Difference").From(Prism(Scaled(HullSection, band.z, band.w), z.x, z.y), "Mesh", "Mesh A").From(Prism(Scaled(InnerSection, 1.01f), z.x - 0.05f, z.y + 0.05f), "Mesh", "Mesh B");
			return Paint(b, ring, "Mesh", HullSupport).Label("Hull band");
		}

		/// What sets each station apart (the model's consoles, measured): the comms station's overhead cabinet with a
		/// black strip and four round buttons on its face; the telescope's eyepiece column (a pole up to the ceiling, a dark barrel and the
		/// black eyepiece towards the seat); the engineering station's three wall gauges (a post, a dark dial and a
		/// white cap each) under a pipe
		private static GraphBuilder.NodeRef StationExtras(GraphBuilder b)
		{
			// The telescope's column up to its turret and the comms cable up to the dish go with the hull, to the roof's
			// gear; the rest of each station's things are the compact stations' own, in metres
			GraphBuilder.NodeRef column = Box(b, new Vector3(0.12f, 4f, 0.12f), new Vector3(2.2f, 6.8f, 2.6f), HullSupport).Label("Telescope column");
			GraphBuilder.NodeRef cable = b.Node("Group/Node Group").Set("Graph", Strut()).Set("Start", new Vector3(-2.65f, 6.65f, -0.45f)).Set("End", new Vector3(-1.75f, 8.55f, -0.45f)).Set("Thickness", 0.04f).Set("Sides", 6).Set("Color", Black).Label("Cable to the dish");
			return Join(b, column, cable).Label("Station extras");
		}

		/// The stations' ergonomics: the desk's top, the screen's middle height and its tilt from upright (its top
		/// leaning away from the seat so it faces the seated eye at 5.0 m)
		public const float StationDeskTop = 4.6f;

		/// A station seat pan's top over the floor: the Universal Animation Library's Sitting clip sits at about this
		/// height (its hips bone 0.40 m over the feet), so a crewmate sits on the cushion with their feet on the floor
		/// (Majeric, 2026-10-03: "fix the seat to accommodate the model"; it was 0.5 m)
		public const float StationSeatTop = 0.34f;

		public const float StationScreenY = 4.95f;
		public const float StationScreenTilt = 10f;
		public static readonly Color CommsAmber = new(0.95f, 0.62f, 0.15f);
		public static readonly Color StarWhite = new(1f, 1f, 0.92f);
		public static readonly Color HazardYellow = new(0.95f, 0.8f, 0.1f);
		public static readonly Color ToolboxOrange = new(0.95f, 0.45f, 0.1f);

		/// The pilot's armrests on the seat, with the controls in hand's reach (the console's are 2 m away): a
		/// joystick on the right, a throttle in its slot on the left
		private static GraphBuilder.NodeRef PilotArmrests(GraphBuilder b, bool controls)
		{
			List<GraphBuilder.NodeRef> parts = new List<GraphBuilder.NodeRef>();
			// The armrests' tops 0.22 m over the cushion; the controls on them, as they were on the old seat's
			float armTop = PilotCushionTop + 0.22f, z = PilotCushionZ;
			foreach (float side in new[] { -1f, 1f })
			{
				parts.Add(Box(b, new Vector3(0.1f, 0.2f, 0.55f), new Vector3(PilotSeatX + side * PilotArmOffset, armTop - 0.1f, z), "Seat Colour").Label("Armrest"));
			}
			if (!controls)
			{
				return Join(b, parts.ToArray()).Label("Armrests");
			}
			float stick = PilotSeatX + PilotArmOffset;
			parts.Add(Cyl(b, "Mesh/Cylinder", 10, 0.05f, 0.04f, new Vector3(stick, armTop + 0.02f, z + 0.18f), Vector3.zero, Black).Label("Joystick base"));
			parts.Add(Cyl(b, "Mesh/Cylinder", 8, 0.02f, 0.14f, new Vector3(stick, armTop + 0.11f, z + 0.18f), Vector3.zero, Dark));
			parts.Add(Cyl(b, "Mesh/Cylinder", 8, 0.04f, 0.12f, new Vector3(stick, armTop + 0.24f, z + 0.18f), Vector3.zero, Black).Label("Joystick grip"));
			float throttle = PilotSeatX - PilotArmOffset;
			parts.Add(Box(b, new Vector3(0.07f, 0.02f, 0.22f), new Vector3(throttle, armTop + 0.01f, z + 0.15f), Black).Label("Throttle slot"));
			parts.Add(Cyl(b, "Mesh/Cylinder", 8, 0.018f, 0.15f, new Vector3(throttle, armTop + 0.09f, z + 0.19f), new Vector3(15, 0, 0), Dark));
			parts.Add(Box(b, new Vector3(0.09f, 0.05f, 0.07f), new Vector3(throttle, armTop + 0.17f, z + 0.21f), Black).Label("Throttle handle"));
			return Join(b, parts.ToArray()).Label("Pilot armrests");
		}

		/// The pilot seat's middle (it sits 3 cm to starboard in the model) and its back's side outline (z, y)
		public const float PilotSeatX = 0.03f;

		public const string PilotBackProfile = "6.18,4.2; 6.27,4.2; 6.19,4.98; 6.1,4.98";

		/// The belly (the model's Belly, measured): its side outline (z, y), flat underneath at 2.5 m, sloping up to
		/// 3.03 m at its back end
		public const string BellyProfile = "1.6,3.929; 1.6,3.029; 1.68,3.009; 3.28,2.517; 3.34,2.495; 4.74,2.495; 4.74,3.929";

		/// The headlight under the nose (the model's Cube and Circle.002, measured): a 2 m wide case, its underside
		/// sloping down to the front; in its front face a grey rim and a domed lens. The model's lens glows; ours is
		/// a pale lens only (real light sources only: a lamp in it would be a Point Light)
		public const string HeadlightCaseProfile = "6.64,3.121; 6.64,2.44; 6.68,2.414; 8.08,2.239; 8.1,2.02; 8.12,2.025; 8.12,3.121";

		public const float HeadlightY = 2.48f;
		public static readonly Color HeadlightCase = Grey(0.8f);
		public static readonly Color HeadlightRim = Grey(0.264f);
		public static readonly Color HeadlightLens = new(1f, 0.95f, 0.85f);

		private static GraphBuilder.NodeRef Headlight(GraphBuilder b)
		{
			GraphBuilder.NodeRef caseShape = SideProfile(b, HeadlightCaseProfile, 2f, HeadlightCase).Label("Headlight case");
			GraphBuilder.NodeRef rim = b.Node("Mesh/Revolve").Set("Segments", 24).From(b.Node("Curve/Curve From Points").Setting("Cyclic", true).Set("Points", "0.329,0,8.04; 0.362,0,8.04; 0.362,0,8.18; 0.329,0,8.18"), "Curve", "Profile");
			// The lens stops 9 mm inside the rim: at the rim's own inner radius the two fought (z-fighting, 2026-10-08)
			GraphBuilder.NodeRef lens = b.Node("Mesh/Revolve").Set("Segments", 24).From(b.Node("Curve/Curve From Points").Set("Points", "0,0,8.1; 0.32,0,8.1; 0.32,0,8.18; 0.309,0,8.22; 0.22,0,8.24; 0.089,0,8.26; 0,0,8.265"), "Curve", "Profile");
			GraphBuilder.NodeRef rimColour = Paint(b, rim, "Mesh", HeadlightRim);
			GraphBuilder.NodeRef lensColour = Paint(b, b.Node("Mesh/Set Shade Smooth").From(lens, "Mesh", "Geometry"), "Geometry", HeadlightLens);
			GraphBuilder.NodeRef lamp = b.Node("Geometry/Transform").Set("Translation", new Vector3(0, HeadlightY, 0)).From(Join(b, rimColour, lensColour), "Geometry", "Geometry").Label("Rim and lens");
			return Join(b, caseShape, lamp).Label("Headlight");
		}

		/// A solid from its side outline ("z,y; ..." in the ship's frame), width metres across, centred on x = 0: the
		/// outline filled and thickened, then turned so its thickness runs across the ship
		private static GraphBuilder.NodeRef SideProfile(GraphBuilder b, string outline, float width, object colour)
		{
			// Outline point (z, y) goes in at (-y, 0, z): filled facing +y, thickened along +y, then turned -90 about z
			// (which carries (x, y, z) to (y, -x, z)) and moved back half the width
			StringBuilder points = new StringBuilder();
			foreach (string pair in outline.Split(';'))
			{
				string[] zy = pair.Split(',');
				if (points.Length > 0)
				{
					points.Append("; ");
				}
				points.Append("-" + zy[1].Trim() + ",0," + zy[0].Trim());
			}

			GraphBuilder.NodeRef fill = b.Node("Curve/Fill Curve").From(b.Node("Curve/Curve From Points").Setting("Cyclic", true).Set("Points", points.ToString()), "Curve", "Curve");
			GraphBuilder.NodeRef thick = b.Node("Mesh/Extrude Faces").Set("Offset Scale", width).From(fill, "Mesh", "Mesh");
			// Extrude moves the face across (as Blender's does): the outline, flipped, closes the near side
			GraphBuilder.NodeRef solid = Join(b, thick, b.Node("Mesh/Flip Faces").From(fill, "Mesh", "Mesh"));
			GraphBuilder.NodeRef turned = b.Node("Geometry/Transform").Set("Rotation", new Vector3(0, 0, -90)).From(solid, "Geometry", "Geometry");
			GraphBuilder.NodeRef centred = b.Node("Geometry/Transform").Set("Translation", new Vector3(-width / 2, 0, 0)).From(turned, "Geometry", "Geometry");
			return Paint(b, centred, "Geometry", colour);
		}

		/// Lague's tank (the model's Tank_D, measured): a capsule turned about its length, 32 sides, its back end rounder
		/// with a nub, and two dark straps standing 4 cm proud. Majeric (2026-09-30) never liked the hexagonal
		/// housing on the tail: the tanks now hang under the hull, side by side between the front and rear skids,
		/// their straps against the hull's flat bottom (3.61 m up).
		public const string TankProfile = "0,0,-1.62; 0.139,0,-1.62; 0.264,0,-1.58; 0.351,0,-1.55; 0.496,0,-1.46; 0.603,0,-1.37; 0.643,0,-1.24; 0.664,0,-1.12; " + "0.664,0,1.11; 0.543,0,1.36; 0.305,0,1.62; 0,0,1.62";

		// The straps' inner faces sit 1.4 cm inside the tank (Majeric, 2026-10-08: z-fighting on the jalopy): at the tank's own
		// radius, the first strap's inner face and the tank's skin were one surface, and the dark strap fought the orange
		public static readonly string[] StrapProfiles = { "0.65,0,-0.57; 0.705,0,-0.55; 0.705,0,-0.28; 0.65,0,-0.24", "0.65,0,0.42; 0.705,0,0.45; 0.705,0,0.7; 0.65,0,0.74" };
		public static readonly Vector3 TankCentre = new(0.95f, Clearance - 0.705f, -0.1f);
		public static readonly Color Straps = new(0.066f, 0.042f, 0.031f);

		/// Both tanks with their straps, under the hull, with a box collider round them
		private static GraphBuilder.NodeRef SlungTanks(GraphBuilder b)
		{
			GraphBuilder.NodeRef profile = b.Node("Curve/Curve From Points").Set("Points", TankProfile).Label("Tank profile (r, 0, z)");
			GraphBuilder.NodeRef tank = b.Node("Mesh/Revolve").Set("Segments", 32).From(profile, "Curve", "Profile").Label("Tank");
			GraphBuilder.NodeRef tankColour = b.Node("Mesh/Set Color").FromInput("Tank Colour", "Color").From(tank, "Mesh", "Geometry");
			List<GraphBuilder.NodeRef> parts = new List<GraphBuilder.NodeRef> { tankColour };
			foreach (string strap in StrapProfiles)
			{
				GraphBuilder.NodeRef band = b.Node("Mesh/Revolve").Set("Segments", 32).From(b.Node("Curve/Curve From Points").Setting("Cyclic", true).Set("Points", strap), "Curve", "Profile").Label("Strap");
				parts.Add(Paint(b, band, "Mesh", Straps));
			}

			GraphBuilder.NodeRef smooth = b.Node("Mesh/Set Shade Smooth").From(Join(b, parts.ToArray()), "Geometry", "Geometry");
			GraphBuilder.NodeRef placed = b.Node("Geometry/Transform").Set("Translation", TankCentre).From(smooth, "Geometry", "Geometry").Label("Under the hull");
			GraphBuilder.NodeRef both = b.Node("Mesh/Mirror").From(placed, "Geometry", "Geometry").Label("Both tanks");
			return Collide(b, both);
		}

		/// One flank pod: at Blender (3.9, 5.4, 5.0), radius 0.55, 3.6 m long, the nose cone forward
		private static GraphBuilder.NodeRef Pod(GraphBuilder b, Vector3 at, GraphBuilder.NodeRef nozzleShape)
		{
			GraphBuilder.NodeRef body = Cyl(b, "Mesh/Cylinder", 10, PodRadius, 2.3f, at + new Vector3(0, 0, 0.15f), new Vector3(90, 0, 0), "Hull Colour");
			GraphBuilder.NodeRef noseCone = Cyl(b, "Mesh/Cone", 10, PodRadius, 0.8f, at + new Vector3(0, 0, 1.7f), new Vector3(90, 0, 0), "Hull Colour", top: 0.28f);
			// Its own cone at the back (Majeric): the RCS nozzle at full size, its 0.55 m rim the pod's own radius,
			// on the body's aft face and pointing aft
			GraphBuilder.NodeRef nozzle = b.Node("Geometry/Transform").Set("Rotation", new Vector3(-90, 0, 0)).Set("Translation", at - new Vector3(0, 0, 1.0f)).From(nozzleShape, "Geometry", "Geometry");
			return Join(b, body, noseCone, nozzle).Label("Pod");
		}

		/// The starboard engines' centres (each pod 3.6 m long, 0.55 m in radius, along z over the rear skids): one
		/// under the hull's flat bottom (3.61 m) at its corner, inboard of the skid's struts and the RCS down nozzle;
		/// one on the roof, whose slope at x 1.6 is 8.84 m up. Both sit 2 cm into the hull.
		public const float PodRadius = 0.55f;

		public static readonly Vector3[] PodCentres = { new(2.3f, Clearance - PodRadius + 0.02f, -5.4f), new(1.6f, 8.844f + PodRadius - 0.02f, -5.4f) };

		/// The iris (the model's IrisPivot_D_0..11 and IrisBlade_D_0..11, measured): pivots 1.45 m from the door's
		/// centre every 30 degrees, blade 0 at the left; each blade 3 cm further aft than the last, so they overlap
		/// like shingles. Blade 0's outline in the door's plane about its centre (x, y): its outer arc over the top
		/// to its tip, then its inner edge back; the black stripe runs along that inner edge.
		public const float IrisPivotRadius = 1.45f;

		public const string BladeOutline = "-1.895,0,0.241; -1.569,0,0.446; -1.209,0,0.582; -0.829,0,0.641; -0.444,0,0.623; -0.071,0,0.528; 0.275,0,0.36; 0.58,0,0.125; 0.831,0,-0.166; " + "0.422,0,-0.453; 0.364,0,-0.493; 0.188,0,-0.289; -0.025,0,-0.125; -0.267,0,-0.007; -0.528,0,0.06; -0.798,0,0.072; -1.064,0,0.03; -1.316,0,-0.064; -1.544,0,-0.208; -1.587,0,-0.153";
		public const string BladeStripe = "0.422,0,-0.453; 0.236,0,-0.238; 0.012,0,-0.065; -0.243,0,0.059; -0.518,0,0.129; -0.801,0,0.142; -1.081,0,0.098; -1.347,0,-0.001; -1.587,0,-0.153; " + "-1.544,0,-0.208; -1.316,0,-0.064; -1.064,0,0.03; -0.798,0,0.072; -0.528,0,0.06; -0.267,0,-0.007; -0.025,0,-0.125; 0.188,0,-0.289; 0.364,0,-0.493";
		public const float IrisOpenAngle = 60;

		/// Repeat's body for the iris: blade Iteration, turned about its pivot by Open x 60 degrees (as IrisDoor
		/// swings it), then set round the door (30 degrees on per blade) and 3 cm further aft per blade
		public static GeometryGraph IrisBlade()
		{
			GraphBuilder b = GraphBuilder.New("Iris Blade");
			b.Graph.hideFlags = HideFlags.DontSave;
			b.Parameter("Geometry", ValueKind.Geometry, null).Parameter("Iteration", ValueKind.Int, 0).Parameter("Blade", ValueKind.Geometry, null).Parameter("Open", ValueKind.Float, 0f).Parameter("Height", ValueKind.Float, FloorZ + Aperture).Parameter("Scale", ValueKind.Float, 1f);
			// Swung about its pivot (at x -1.45): to the pivot, turn, back
			GraphBuilder.NodeRef toPivot = b.Node("Geometry/Transform").Set("Translation", new Vector3(IrisPivotRadius, 0, 0)).FromInput("Blade", "Geometry");
			GraphBuilder.NodeRef swing = b.Node("Utility/Math").Setting("Operation", "Multiply").FromInput("Open", "A").Set("B", IrisOpenAngle);
			GraphBuilder.NodeRef swingZ = b.Node("Utility/Combine XYZ").From(swing, "Value", "Z");
			GraphBuilder.NodeRef swung = b.Node("Geometry/Transform").From(toPivot, "Geometry", "Geometry").From(swingZ, "Vector", "Rotation").Label("Blade swing");
			GraphBuilder.NodeRef back = b.Node("Geometry/Transform").Set("Translation", new Vector3(-IrisPivotRadius, 0, 0)).From(swung, "Geometry", "Geometry").Label("Swung open");
			GraphBuilder.NodeRef scaleXY = b.Node("Utility/Combine XYZ").Set("Z", 1f).FromInput("Scale", "X").FromInput("Scale", "Y");
			GraphBuilder.NodeRef sized = b.Node("Geometry/Transform").From(back, "Geometry", "Geometry").From(scaleXY, "Vector", "Scale");
			// Round the door: -30 degrees per blade (left, then up and over), each 3 cm further aft
			GraphBuilder.NodeRef turn = b.Node("Utility/Math").Setting("Operation", "Multiply").FromInput("Iteration", "A").Set("B", -30f);
			GraphBuilder.NodeRef turnZ = b.Node("Utility/Combine XYZ").From(turn, "Value", "Z");
			GraphBuilder.NodeRef aft = b.Node("Utility/Math").Setting("Operation", "Multiply Add").FromInput("Iteration", "A").Set("B", -0.03f).Set("C", -(DoorY + 0.02f));
			GraphBuilder.NodeRef at = b.Node("Utility/Combine XYZ").FromInput("Height", "Y").From(aft, "Value", "Z");
			GraphBuilder.NodeRef placed = b.Node("Geometry/Transform").From(sized, "Geometry", "Geometry").From(turnZ, "Vector", "Rotation").From(at, "Vector", "Translation");
			b.Output(b.Node("Geometry/Join Geometry").FromInput("Geometry", "Geometry 1").From(placed, "Geometry", "Geometry 2"));
			return b.Graph;
		}

		/// The pilot's console (the model's Terminal: 5.4 m across, z 7.76 to 8.91, from below the floor to 5.36 m),
		/// its face towards the seat sloped back about 31 degrees so the controls face a seated pilot's eyes, then cut
		/// by Boolean to fit inside the window and collar (Majeric, 2026-09-30: it went through the windscreen)
		public const string CabinNoseProfile = "0,0,5.3; 3.43,0,5.3; 3.43,0,5.52; 3.05,0,7; 2.8,0,8.1; 2.72,0,8.16; 2.6,0,8.47; 2.44,0,8.77; 1.91,0,8.9; 1.52,0,8.975; 1,0,9.05; 0,0,9.05";

		/// The floor's top (just above the inner skin's flat bottom at 3.85 m) and where the nose's floor starts
		public const float FloorTop = 3.86f;

		public const float NoseFloorStart = 5.43f;

		/// The nose's inside: the collar's and window's inner skins turned into a solid, 3 cm in from the glass;
		/// 16 segments are fine enough for cuts that close to it, and a quarter of a Boolean's work of 32
		private static GraphBuilder.NodeRef NoseInside(GraphBuilder b)
		{
			GraphBuilder.NodeRef inside = b.Node("Mesh/Revolve").Set("Segments", 16).From(b.Node("Curve/Curve From Points").Setting("Cyclic", true).Set("Points", CabinNoseProfile), "Curve", "Profile");
			return b.Node("Geometry/Transform").Set("Translation", new Vector3(0, NoseAxisY, 0)).From(inside, "Mesh", "Geometry").Label("Inside the nose");
		}

		// The face's plane is the original console's (its controls lie on it, 33.7 degrees from level, facing the
		// seat): a vertical front 0.7 m tall, then the slope. ConsoleSlope is the face's normal from straight up.
		public static readonly Vector3 ConsoleFaceBottom = new(0, 4.556f, 7.76f);
		public const float ConsoleSlope = 56.3f;

		private static GraphBuilder.NodeRef PilotConsole(GraphBuilder b, GraphBuilder.NodeRef insideAt)
		{
			GraphBuilder.NodeRef block = b.Node("Mesh/Cube").Set("Size", new Vector3(5.4f, 2.58f, 1.15f));
			GraphBuilder.NodeRef blockAt = b.Node("Geometry/Transform").Set("Translation", new Vector3(0, 4.07f, 8.335f)).From(block, "Mesh", "Geometry").Label("Console block");
			// The slope: a box whose face lies on the plane through the face's bottom edge, leaning back ConsoleSlope
			Vector3 normal = new Vector3(0, Mathf.Sin(ConsoleSlope * Mathf.Deg2Rad), -Mathf.Cos(ConsoleSlope * Mathf.Deg2Rad));
			GraphBuilder.NodeRef cutter = b.Node("Mesh/Cube").Set("Size", new Vector3(8, 8, 2));
			GraphBuilder.NodeRef cutterAt = b.Node("Geometry/Transform").Set("Rotation", new Vector3(ConsoleSlope, 0, 0)).Set("Translation", ConsoleFaceBottom + normal).From(cutter, "Mesh", "Geometry").Label("Slope cutter");
			GraphBuilder.NodeRef sloped = b.Node("Mesh/Boolean").Setting("Operation", "Difference").From(blockAt, "Geometry", "Mesh A").From(cutterAt, "Geometry", "Mesh B").Label("Slope the face to the seat");
			// Inside the window and collar (NoseInside)
			GraphBuilder.NodeRef fitted = b.Node("Mesh/Boolean").Setting("Operation", "Intersect").From(sloped, "Mesh", "Mesh A").From(insideAt, "Geometry", "Mesh B").Label("Fit inside the windscreen");
			return Paint(b, fitted, "Mesh", Terminal).Label("Pilot console");
		}

		/// The pilot console's controls (the model's Cube.002 to .011, Cylinder.002 to .006, Icosphere, Sphere.002 and
		/// .003, measured), on its sloped face: the central panel, a raised block and screen to the right, buttons,
		/// three dials and a lever to the left, a ball knob and a joystick. Plates and dials lie on the slope.
		public static readonly Color Controls = new(0.95f, 0.95f, 0.95f);

		private static GraphBuilder.NodeRef PilotControls(GraphBuilder b)
		{
			Vector3 slope = new Vector3(-(90 - ConsoleSlope), 0, 0);
			GraphBuilder.NodeRef Plate(Vector3 size, Vector3 at) => Paint(b, b.Node("Geometry/Transform").Set("Rotation", slope).Set("Translation", at).From(b.Node("Mesh/Cube").Set("Size", size), "Mesh", "Geometry"), "Geometry", Controls);
			GraphBuilder.NodeRef Dial(float radius, float depth, Vector3 at) => Cyl(b, "Mesh/Cylinder", 12, radius, depth, at, slope, Controls);
			GraphBuilder.NodeRef Ball(Vector3 radii, Vector3 at) => Paint(b, b.Node("Geometry/Transform").Set("Scale", radii).Set("Translation", at).From(b.Node("Mesh/UV Sphere").Set("Segments", 12).Set("Rings", 6).Set("Radius", 1f), "Mesh", "Geometry"), "Geometry", Controls);
			List<GraphBuilder.NodeRef> parts = new List<GraphBuilder.NodeRef>
			{
				Plate(new Vector3(1.08f, 0.084f, 0.63f), new Vector3(0, 5.08f, 8.48f)).Label("Central panel"),
				Plate(new Vector3(0.19f, 0.115f, 0.584f), new Vector3(1.57f, 5.02f, 8.47f)),
				Plate(new Vector3(0.09f, 0.274f, 0.166f), new Vector3(1.58f, 5.21f, 8.46f)),
				Box(b, new Vector3(0.11f, 0.29f, 0.36f), new Vector3(1.58f, 5.36f, 8.35f), Controls),
				Dial(0.1f, 0.19f, new Vector3(-1.67f, 5.15f, 8.65f)),
				Dial(0.1f, 0.19f, new Vector3(-1.35f, 5.15f, 8.65f)),
				Dial(0.1f, 0.19f, new Vector3(-1.01f, 5.15f, 8.65f)),
				Dial(0.075f, 0.272f, new Vector3(-2.06f, 5.03f, 8.35f)).Label("Lever"),
				Dial(0.115f, 0.219f, new Vector3(0.98f, 4.98f, 8.52f)),
				Ball(Vector3.one * 0.065f, new Vector3(-2.06f, 5.19f, 8.22f)).Label("Ball knob"),
				Ball(new Vector3(0.16f, 0.115f, 0.09f), new Vector3(0.99f, 5.13f, 8.43f)).Label("Joystick base"),
				Ball(new Vector3(0.055f, 0.175f, 0.19f), new Vector3(0.99f, 5.11f, 8.44f)).Label("Joystick")
			};
			foreach (Vector3 at in new[] { new Vector3(-1.53f, 4.93f, 8.26f), new Vector3(-1.34f, 4.94f, 8.26f), new Vector3(-1.16f, 4.94f, 8.26f), new Vector3(-1.24f, 5.0f, 8.36f), new Vector3(-1.43f, 5.0f, 8.37f), new Vector3(-1.34f, 5.07f, 8.47f) })
			{
				parts.Add(Box(b, new Vector3(0.1f, 0.08f, 0.09f), at, Controls).Label("Button"));
			}
			return Join(b, parts.ToArray()).Label("Pilot controls");
		}

		/// The fire extinguisher on the cockpit's starboard wall, in the model's box (measured): a red bottle on a black
		/// foot, its shoulder stepped in to a chrome neck and valve with a gauge facing the cabin, the safety pin, the
		/// carrying handle and the squeeze lever hinged together at the stem and opening aft, a wall strap and a cream label, and a black hose
		/// bending over the shoulder and down the front to a horn clipped low on the bottle
		public static readonly Color ExtinguisherRed = new(0.57f, 0f, 0f);

		public static readonly Color ExtinguisherLabel = new(0.86f, 0.82f, 0.7f);
		public static readonly Color Chrome = Grey(0.68f);
		public static readonly Color SafetyPin = new(0.9f, 0.72f, 0.1f);

		private static GraphBuilder.NodeRef FireExtinguisher(GraphBuilder b)
		{
			const float x = 2.913f, z = 6.774f;
			GraphBuilder.NodeRef bottle = Join(b,
				Cyl(b, "Mesh/Cylinder", 16, 0.255f, 0.1f, new Vector3(x, 4.95f, z), Vector3.zero, Black).Label("Foot"),
				Cyl(b, "Mesh/Cylinder", 16, 0.25f, 0.66f, new Vector3(x, 5.33f, z), Vector3.zero, ExtinguisherRed).Label("Body"),
				Cyl(b, "Mesh/Cone", 16, 0.25f, 0.08f, new Vector3(x, 5.70f, z), Vector3.zero, ExtinguisherRed, 0.18f).Label("Shoulder"),
				Cyl(b, "Mesh/Cone", 16, 0.18f, 0.06f, new Vector3(x, 5.77f, z), Vector3.zero, ExtinguisherRed, 0.07f).Label("Dome"),
				Cyl(b, "Mesh/Cylinder", 16, 0.252f, 0.24f, new Vector3(x, 5.25f, z), Vector3.zero, ExtinguisherLabel).Label("Label"),
				Cyl(b, "Mesh/Cylinder", 16, 0.258f, 0.04f, new Vector3(x, 5.52f, z), Vector3.zero, Dark).Label("Wall strap")).Label("Bottle");
			GraphBuilder.NodeRef valve = Join(b,
				Cyl(b, "Mesh/Cylinder", 8, 0.05f, 0.06f, new Vector3(x, 5.83f, z), Vector3.zero, Chrome).Label("Neck"),
				Box(b, new Vector3(0.1f, 0.08f, 0.13f), new Vector3(x, 5.9f, z), Chrome).Label("Valve body"),
				Cyl(b, "Mesh/Cylinder", 12, 0.035f, 0.02f, new Vector3(x - 0.06f, 5.9f, z + 0.01f), new Vector3(0, 0, 90), Black).Label("Gauge rim"),
				Cyl(b, "Mesh/Cylinder", 12, 0.027f, 0.022f, new Vector3(x - 0.062f, 5.9f, z + 0.01f), new Vector3(0, 0, 90), White).Label("Gauge face"),
				Cyl(b, "Mesh/Cylinder", 8, 0.022f, 0.008f, new Vector3(x + 0.06f, 5.92f, z - 0.04f), new Vector3(0, 0, 90), SafetyPin).Label("Safety pin"),
				Handle(-6).Label("Carrying handle"),
				Handle(14).Label("Squeeze lever")).Label("Valve");
			// Out of the valve's front, over the shoulder and down the bottle's front to the horn
			string path = $"{x},5.9,{z + 0.065f}; {x - 0.01f},5.89,{z + 0.17f}; {x - 0.03f},5.82,{z + 0.265f}; {x - 0.05f},5.68,{z + 0.29f}; {x - 0.06f},5.32,{z + 0.29f}";
			GraphBuilder.NodeRef hoseLine = b.Node("Curve/Curve From Points").Set("Points", path);
			GraphBuilder.NodeRef hoseProfile = b.Node("Curve/Curve Circle").Setting("Plane", "XY").Set("Resolution", 6).Set("Radius", 0.022f);
			GraphBuilder.NodeRef hose = Paint(b, b.Node("Curve/Curve to Mesh").Set("Fill Caps", true).From(hoseLine, "Curve", "Curve").From(hoseProfile, "Curve", "Profile Curve"), "Mesh", Black).Label("Hose");
			GraphBuilder.NodeRef horn = Cyl(b, "Mesh/Cone", 8, 0.028f, 0.16f, new Vector3(x - 0.06f, 5.24f, z + 0.29f), new Vector3(180, 0, 0), Black, 0.055f).Label("Horn");
			GraphBuilder.NodeRef clip = Box(b, new Vector3(0.07f, 0.03f, 0.05f), new Vector3(x - 0.06f, 5.2f, z + 0.255f), Dark).Label("Horn clip");
			return Join(b, bottle, valve, hose, horn, clip).Label("Fire extinguisher");

			// A grey bar hinged in the back of the valve and reaching aft, its far end raised by degrees: the handle and
			// the lever meet at the stem and open apart, as a real pair does
			GraphBuilder.NodeRef Handle(float degrees)
			{
				const float length = 0.33f;
				Vector3 hinge = new Vector3(x, 5.91f, z - 0.05f);
				float a = degrees * Mathf.Deg2Rad;
				Vector3 centre = hinge + new Vector3(0, Mathf.Sin(a), -Mathf.Cos(a)) * (length / 2);
				GraphBuilder.NodeRef cube = b.Node("Mesh/Cube").Set("Size", new Vector3(0.06f, 0.025f, length));
				return Paint(b, b.Node("Geometry/Transform").Set("Translation", centre).Set("Rotation", new Vector3(degrees, 0, 0)).From(cube, "Mesh", "Geometry"), "Geometry", Chrome);
			}
		}

		/// Blade 0 about the door's centre, in its plane, 2 cm thick with the black stripe on its aft face: built once,
		/// then placed twelve times by the Repeat
		internal static GraphBuilder.NodeRef BladeShape(GraphBuilder b)
		{
			GraphBuilder.NodeRef Plate(string outline, float thickness, float behind, Color colour)
			{
				// The outline filled facing +y, thickened, then stood up so +y faces aft (-z): a plate in the door's plane
				GraphBuilder.NodeRef fill = b.Node("Curve/Fill Curve").From(b.Node("Curve/Curve From Points").Setting("Cyclic", true).Set("Points", outline), "Curve", "Curve");
				GraphBuilder.NodeRef thick = b.Node("Mesh/Extrude Faces").Set("Offset Scale", thickness).From(fill, "Mesh", "Mesh");
				// Extrude moves the face up (as Blender's does): the outline, flipped, is the plate's other side
				GraphBuilder.NodeRef solid = Join(b, thick, b.Node("Mesh/Flip Faces").From(fill, "Mesh", "Mesh"));
				GraphBuilder.NodeRef up = b.Node("Geometry/Transform").Set("Rotation", new Vector3(-90, 0, 0)).Set("Translation", new Vector3(0, 0, -behind)).From(solid, "Geometry", "Geometry");
				return Paint(b, up, "Geometry", colour);
			}

			return Join(b, Plate(BladeOutline, 0.02f, 0, Dark), Plate(BladeStripe, 0.001f, 0.0205f, Black)).Label("Iris blade shape");
		}

		/// The ladder (the game builds it in Ship/Ladder.cs; the same sizes here): five telescoping sections of 1.1 m,
		/// 0.25 m kept inside the one above when out, rails 0.5 m apart, four rungs each, every section a little
		/// slimmer so they nest; brackets on the first, a foot bar on the last. It hangs from its top (y 0) down to
		/// Length, the sections sharing the extension.
		public const float LadderTopY = 3.96f;

		public const float LadderTopZ = -7.36f;
		public const float LadderSection = 1.1f;

		public static GeometryGraph Ladder()
		{
			GraphBuilder b = GraphBuilder.New("Ladder");
			b.Graph.hideFlags = HideFlags.DontSave;
			b.Parameter("Length", ValueKind.Float, 4f);
			const int sections = 5;
			const float overlap = 0.25f, width = 0.5f;
			// Each section's drop below the one above: (Length - one section) shared by the other four, 0..0.85 m
			GraphBuilder.NodeRef per = b.Node("Utility/Math").Setting("Operation", "Multiply Add").FromInput("Length", "A").Set("B", 1f / (sections - 1)).Set("C", -LadderSection / (sections - 1));
			GraphBuilder.NodeRef perClamped = b.Node("Utility/Clamp").From(per, "Value", "Value").Set("Min", 0f).Set("Max", LadderSection - overlap).Label("Drop per section");
			List<GraphBuilder.NodeRef> parts = new List<GraphBuilder.NodeRef>();
			for (int k = 0; k < sections; k++)
			{
				float tx = 0.035f - 0.004f * k;
				float tz = 0.03f - 0.003f * k;
				float r = 0.02f - 0.0015f * k;
				List<GraphBuilder.NodeRef> pieces = new List<GraphBuilder.NodeRef>();
				foreach (float side in new[] { -1f, 1f })
				{
					pieces.Add(Box(b, new Vector3(tx * 2, LadderSection, tz * 2), new Vector3(side * width / 2, -LadderSection / 2, 0), Dark));
					if (k == 0)
					{
						pieces.Add(Box(b, new Vector3(0.04f, 0.12f, 0.16f), new Vector3(side * width / 2, -0.06f, 0.08f), Dark));
					}
				}

				if (k == sections - 1)
				{
					pieces.Add(Box(b, new Vector3(width + 0.12f, 0.04f, 0.08f), new Vector3(0, -LadderSection - 0.02f, 0), Dark));
				}
				for (int j = 0; j < 4; j++)
				{
					float along = -(LadderSection / 4 * (j + 0.5f)) - 0.03f * k;
					pieces.Add(Cyl(b, "Mesh/Cylinder", 8, r, width - 2 * tx, new Vector3(0, along, 0), new Vector3(0, 0, 90), Rungs));
				}

				GraphBuilder.NodeRef drop = b.Node("Utility/Math").Setting("Operation", "Multiply").From(perClamped, "Result", "A").Set("B", -k);
				GraphBuilder.NodeRef dropY = b.Node("Utility/Combine XYZ").From(drop, "Value", "Y");
				parts.Add(b.Node("Geometry/Transform").From(Join(b, pieces.ToArray()), "Geometry", "Geometry").From(dropY, "Vector", "Translation").Label("Section " + k));
			}

			b.Output(Join(b, parts.ToArray()));
			return b.Graph;
		}

		/// Lague's RCS cluster (the model's Thruster Holder and Thruster.001-.005, measured): a 1.6 m cube on an
		/// octagonal flange against the hull, a nozzle on each of its other five faces. Its centre sits RcsX out,
		/// the flange on the hull's side.
		public const float RcsHalf = 0.8f;

		/// Majeric (2026-09-30): the clusters at 60% of Lague's size; their flange still on the hull at x 3.0
		public const float RcsScale = 0.6f;

		public const float RcsX = 3.0f + RcsScale * (0.3f + RcsHalf);

		/// One RCS nozzle along +y from a face at y = 0 (the model's up thruster, measured): a collar and a neck
		/// sunk into the face, the bell flaring to a 0.55 m rim, hollow to a black disc near its mouth's floor
		public const string NozzleProfile = "0,-0.18,0; 0.33,-0.18,0; 0.369,0.003,0; 0.372,0.018,0; 0.317,0.028,0; 0.317,0.038,0; 0.395,0.408,0; 0.475,0.788,0; " + "0.499,0.898,0; 0.519,1.008,0; 0.535,1.133,0; 0.545,1.218,0; 0.547,1.233,0; 0.38,1.233,0; 0.379,1.228,0; 0.318,1.008,0; 0.314,0.993,0; 0,0.993,0";

		public static GeometryGraph RcsNozzle()
		{
			GraphBuilder b = GraphBuilder.New("RCS Nozzle");
			b.Graph.hideFlags = HideFlags.DontSave;
			b.Parameter("Segments", ValueKind.Int, 16, 6, 64, hasRange: true);
			GraphBuilder.NodeRef profile = b.Node("Curve/Curve From Points").Set("Points", NozzleProfile).Label("Bell profile (r, h)");
			GraphBuilder.NodeRef bell = b.Node("Mesh/Revolve").Setting("Axis", "Y").FromInput("Segments", "Segments").From(profile, "Curve", "Profile").Label("Bell");
			GraphBuilder.NodeRef bellSmooth = b.Node("Mesh/Set Shade Smooth").From(bell, "Mesh", "Geometry");
			GraphBuilder.NodeRef bellColour = Paint(b, bellSmooth, "Geometry", Thruster);
			GraphBuilder.NodeRef rim = b.Node("Curve/Curve Circle").FromInput("Segments", "Resolution").Set("Radius", 0.31f);
			GraphBuilder.NodeRef disc = b.Node("Curve/Fill Curve").From(rim, "Curve", "Curve").Label("Black disc, facing out of the bell");
			GraphBuilder.NodeRef discUp = b.Node("Geometry/Transform").Set("Translation", new Vector3(0, 0.995f, 0)).From(disc, "Mesh", "Geometry");
			b.Output(Join(b, bellColour, Paint(b, discUp, "Geometry", Black)));
			return b.Graph;
		}

		/// The cluster about its centre, the hull on its -x side: the cube, the octagonal flange between it and the
		/// hull (an 8-sided Revolve of a rectangle), and nozzles up, down, fore, aft and outward
		public static GeometryGraph RcsCluster()
		{
			GraphBuilder b = GraphBuilder.New("RCS Cluster");
			b.Graph.hideFlags = HideFlags.DontSave;
			GraphBuilder.NodeRef cube = Box(b, Vector3.one * RcsHalf * 2, Vector3.zero, ThrusterHolder).Label("Cube");
			GraphBuilder.NodeRef flangeProfile = b.Node("Curve/Curve From Points").Setting("Cyclic", true).Set("Points", "0,0,0; 1.288,0,0; 1.288,0.3,0; 0,0.3,0");
			GraphBuilder.NodeRef flange = b.Node("Mesh/Revolve").Setting("Axis", "Y").Set("Segments", 8).From(flangeProfile, "Curve", "Profile");
			GraphBuilder.NodeRef flangeSquare = b.Node("Geometry/Transform").Set("Rotation", new Vector3(0, 22.5f, 0)).From(flange, "Mesh", "Geometry").Label("Flats square to the cube");
			GraphBuilder.NodeRef flangePlaced = b.Node("Geometry/Transform").Set("Rotation", new Vector3(0, 0, 90)).Set("Translation", new Vector3(-RcsHalf, 0, 0)).From(flangeSquare, "Geometry", "Geometry").Label("Octagonal flange, 2.38 m across the flats");
			GraphBuilder.NodeRef flangeColour = Paint(b, flangePlaced, "Geometry", ThrusterHolder);
			GeometryGraph nozzle = RcsNozzle();
			// One nozzle built once, set on five faces
			GraphBuilder.NodeRef nozzleShape = b.Node("Group/Node Group").Set("Graph", nozzle).Label("RCS nozzle");
			GraphBuilder.NodeRef On(Vector3 rotation, Vector3 face) => b.Node("Geometry/Transform").Set("Rotation", rotation).Set("Translation", face).From(nozzleShape, "Geometry", "Geometry");
			GraphBuilder.NodeRef nozzles = Join(b, On(Vector3.zero, new Vector3(0, RcsHalf, 0)), On(new Vector3(180, 0, 0), new Vector3(0, -RcsHalf, 0)), On(new Vector3(90, 0, 0), new Vector3(0, 0, RcsHalf)), On(new Vector3(-90, 0, 0), new Vector3(0, 0, -RcsHalf)), On(new Vector3(0, 0, -90), new Vector3(RcsHalf, 0, 0))).Label("Five nozzles");
			b.Output(Join(b, cube, flangeColour, nozzles));
			return b.Graph;
		}

		/// Built in metres in the ship's final frame (the ship is drawn at ShipScale afterwards): undone here, so what is
		/// inside is placed and sized in metres
		private static GraphBuilder.NodeRef InMetres(GraphBuilder b, GraphBuilder.NodeRef part) => b.Node("Geometry/Transform").Set("Scale", Vector3.one / ShipScale).From(part, "Geometry", "Geometry").Label("In metres");

		/// The cabin floor's top in metres, at the ship's scale
		public const float FloorTopMetres = FloorTop * ShipScale;

		/// How high a chair's cushion is over the floor (m): the pilot's chair, the stations' the same
		public const float CushionOverFloor = PilotCushionTop - FloorTop;

		/// A point of the pilot's chair (built in the cockpit's place, in the model's numbers but a person's size) where
		/// it is in the ship in metres: the chair keeps its size and stands on the floor at its place scaled to the ship
		/// (CrewSync seats the pilot by this)
		public static Vector3 PilotChairAt(Vector3 point) => point - new Vector3(PilotSeatX, FloorTop, PilotCushionZ) + new Vector3(PilotSeatX * ShipScale, FloorTopMetres, PilotCushionZ * ShipScale);

		/// How far the cabin's wall is from the middle (m) at a height over the floor, from the hull's inner section at
		/// the ship's scale
		public static float WallAt(float overFloor)
		{
			float y = (FloorTopMetres + overFloor) / ShipScale - SectionCentre;
			// The section's right half, sorted bottom to top (it is listed round the loop)
			List<Vector2> half = new List<Vector2>();
			foreach (string pair in InnerSection.Split(';'))
			{
				string[] xy = pair.Split(',');
				Vector2 point = new Vector2(float.Parse(xy[0], System.Globalization.CultureInfo.InvariantCulture), float.Parse(xy[1], System.Globalization.CultureInfo.InvariantCulture));
				if (point.x >= 0)
				{
					half.Add(point);
				}
			}
			half.Sort((p, q) => p.y.CompareTo(q.y));
			for (int i = 1; i < half.Count; i++)
			{
				if (y <= half[i].y)
				{
					return Mathf.Lerp(half[i - 1].x, half[i].x, Mathf.InverseLerp(half[i - 1].y, half[i].y, y)) * ShipScale;
				}
			}
			return 0;
		}

		/// The stations' seat points and zones (the compact stations make them)
		private static bool StationAnchor(string name) => name is "Seat_Comms_Point" or "Seat_Engineering_Point" or "Seat_Telescope_Point" or "Zone_Comms" or "Zone_Engineering" or "Zone_Telescope";

		/// A station's seat height, as the clips sit (the hips 0.1 m above it: CrewSync)
		public const float CompactSeatTop = StationSeatTop;

		/// A compact station in metres (the ship at half size, 2026-10-06): a desk on brackets and a narrow cabinet against
		/// the wall on one side (+1 the +x wall), the screen above it tilted to the seat, and the seat facing the wall,
		/// the eye 1.17 m over the floor as before; its seat point and zone for the game (ShipStationsBuilder)
		private static GraphBuilder.NodeRef CompactStation(GraphBuilder b, string name, int side, float z)
		{
			const float length = 1.0f, deskDepth = 0.4f;
			float floor = FloorTopMetres;
			float seatTop = floor + CompactSeatTop;
			float deskTop = seatTop + 0.3f;
			float deskWall = WallAt(deskTop - floor) - 0.02f;
			float deskX = deskWall - deskDepth / 2;
			GraphBuilder.NodeRef desk = Box(b, new Vector3(deskDepth, 0.04f, length), new Vector3(side * deskX, deskTop - 0.02f, z), Terminal).Label("Desk");
			// The desk on two brackets at its ends, against the wall: the chair goes under it (a cabinet under it left the
			// chair in the aisle)
			List<GraphBuilder.NodeRef> brackets = new List<GraphBuilder.NodeRef>();
			foreach (float end in new[] { -1f, 1f })
			{
				brackets.Add(Box(b, new Vector3(0.3f, 0.3f, 0.03f), new Vector3(side * (deskWall - 0.15f), deskTop - 0.04f - 0.15f, z + end * (length / 2 - 0.05f)), Terminal).Label("Desk bracket"));
			}
			// Only what meets the wall is cut to it: a Boolean of the whole station, chairs and all, took a second
			GraphBuilder.NodeRef console = Collide(b, FittedInside(b, InMetres(b, Join(b, desk, Join(b, brackets.ToArray()))), true)).Label("Console");
			float screenY = floor + 0.98f;
			float screenWall = WallAt(screenY - floor) - 0.07f;
			GraphBuilder.NodeRef panel = Box(b, new Vector3(0.06f, 0.44f, length - 0.2f), new Vector3(side * screenWall, screenY, z), Dark, new Vector3(0, 0, -side * StationScreenTilt)).Label("Screen panel");
			GraphBuilder.NodeRef screen = Box(b, new Vector3(0.01f, 0.34f, length - 0.34f), new Vector3(side * (screenWall - 0.036f), screenY, z), Screen, new Vector3(0, 0, -side * StationScreenTilt)).Label("Screen");
			GraphBuilder.NodeRef tray = Box(b, new Vector3(0.2f, 0.025f, 0.5f), new Vector3(side * (deskWall - deskDepth + 0.12f), deskTop + 0.012f, z - 0.15f), Dark).Label("Keyboard tray");
			List<GraphBuilder.NodeRef> knobs = new List<GraphBuilder.NodeRef>();
			for (int k = 0; k < 4; k++)
			{
				knobs.Add(Cyl(b, "Mesh/Cylinder", 8, 0.03f, 0.04f, new Vector3(side * (deskWall - deskDepth + 0.1f), deskTop + 0.02f, z + 0.18f + 0.1f * k), Vector3.zero, k % 2 == 0 ? Black : White));
			}
			// The seat: its cushion's front 0.13 m under the desk (the armrests just under it), so its back is clear of the
			// aisle's middle
			float seatX = deskWall - deskDepth - 0.17f;
			// The chair: the pilot's without its controls (built in the cockpit, facing forward), its foot brought to the
			// origin, turned to face the wall and set on the floor
			GraphBuilder.NodeRef chair = Part(b, $"{name} Chair", p => Chair(p, false, $"COL_{name}Seat", $"COL_{name}SeatBack"));
			GraphBuilder.NodeRef chairFoot = b.Node("Geometry/Transform").Set("Translation", new Vector3(-PilotSeatX, -FloorTop, -PilotCushionZ)).From(chair, "Geometry", "Geometry");
			GraphBuilder.NodeRef seat = b.Node("Geometry/Transform").Set("Rotation", new Vector3(0, side * 90, 0)).Set("Translation", new Vector3(side * seatX, floor, z)).From(chairFoot, "Geometry", "Geometry").Label("Chair");
			// The seat point (the seated eye, facing the wall) and the zone round the seat, as the model's were turned
			Quaternion facing = side > 0 ? new Quaternion(-0.5f, 0.5f, 0.5f, 0.5f) : new Quaternion(-0.5f, -0.5f, -0.5f, 0.5f);
			GraphBuilder.NodeRef seatPoint = b.Node("Geometry/Anchor").Set("Name", $"Seat_{name}_Point").Set("Translation", new Vector3(side * seatX, floor + 1.17f, z)).Set("Rotation", facing.eulerAngles).Label("Seat point");
			GraphBuilder.NodeRef zone = b.Node("Geometry/Anchor").Set("Name", $"Zone_{name}").Set("Translation", new Vector3(side * seatX, floor + 1.0f, z)).Set("Rotation", Upright.eulerAngles).Label("Zone");
			GraphBuilder.NodeRef extras = CompactExtras(b, name, side, z, deskTop, deskWall, screenWall - 0.036f, screenY, seatX);
			return Join(b, console, panel, screen, tray, Join(b, knobs.ToArray()).Label("Knobs"), seat, extras, Join(b, seatPoint, zone)).Label($"{name} station");
		}

		/// Each station's own things, in metres, as the model's stations had them: the comms radio stack, the
		/// telescope's eyepiece and star chart, the engineering gauges, hazard stripes and toolbox
		private static GraphBuilder.NodeRef CompactExtras(GraphBuilder b, string name, int side, float z, float deskTop, float deskWall, float screenFace, float screenY, float seatX)
		{
			const float length = 1.0f, deskDepth = 0.4f;
			float floor = FloorTopMetres;
			List<GraphBuilder.NodeRef> parts = new List<GraphBuilder.NodeRef>();
			if (name == "Comms")
			{
				// A radio stack at the back of the desk's far end, amber dials towards the aisle
				float radioZ = z + length / 2 - 0.12f;
				foreach (float y in new[] { deskTop + 0.06f, deskTop + 0.18f })
				{
					parts.Add(Box(b, new Vector3(0.2f, 0.11f, 0.16f), new Vector3(side * (deskWall - 0.12f), y, radioZ), Dark).Label("Radio"));
					foreach (float dz in new[] { -0.04f, 0.04f })
					{
						parts.Add(Cyl(b, "Mesh/Cylinder", 8, 0.02f, 0.02f, new Vector3(side * (deskWall - 0.225f), y, radioZ + dz), new Vector3(0, 0, 90), CommsAmber).Label("Amber dial"));
					}
				}
			}
			else if (name == "Telescope")
			{
				// The eyepiece on an arm from the wall beside the screen's near end, at the seated eye; stars on the
				// screen (a star chart)
				Vector3 eyepiece = new Vector3(side * (seatX + 0.32f), floor + 1.15f, z - length / 2 + 0.06f);
				parts.Add(b.Node("Group/Node Group").Set("Graph", Strut()).Set("Start", new Vector3(side * (WallAt(1.3f) - 0.02f), floor + 1.3f, z - length / 2 + 0.06f)).Set("End", eyepiece).Set("Thickness", 0.02f).Set("Sides", 6).Set("Color", HullSupport).Label("Eyepiece arm"));
				parts.Add(Box(b, new Vector3(0.12f, 0.09f, 0.09f), eyepiece, Black).Label("Eyepiece"));
				float tilt = StationScreenTilt * Mathf.Deg2Rad;
				Vector3 up = new Vector3(side * Mathf.Sin(tilt), Mathf.Cos(tilt), 0);
				Vector3 towardSeat = new Vector3(-side * Mathf.Cos(tilt), Mathf.Sin(tilt), 0);
				Vector3 centre = new Vector3(side * screenFace, screenY, z);
				List<GraphBuilder.NodeRef> stars = new List<GraphBuilder.NodeRef>();
				for (int i = 0; i < 24; i++)
				{
					float u = (GeoRandom.Value(i, 71) - 0.5f) * (length - 0.4f);
					float v = (GeoRandom.Value(i, 72) - 0.5f) * 0.3f;
					float size = GeoRandom.Value(i, 73) < 0.2f ? 0.014f : 0.008f;
					stars.Add(Box(b, Vector3.one * size, centre + Vector3.forward * u + up * v + towardSeat * 0.006f, StarWhite));
				}
				parts.Add(Join(b, stars.ToArray()).Label("Star chart"));
			}
			else
			{
				// A pipe along the wall over the screen with three gauges hanging from it, hazard stripes along the
				// desk's front edge, and the toolbox on the floor past the desk's end
				float pipeY = floor + 1.5f, gaugeY = floor + 1.33f;
				parts.Add(Box(b, new Vector3(0.07f, 0.07f, length + 0.2f), new Vector3(side * (WallAt(1.5f) - 0.05f), pipeY, z), HullSupport).Label("Pipe"));
				foreach (float dz in new[] { -0.3f, 0f, 0.3f })
				{
					float wall = WallAt(1.33f);
					parts.Add(Box(b, new Vector3(0.04f, 0.14f, 0.04f), new Vector3(side * (wall - 0.04f), (pipeY + gaugeY) / 2, z + dz), HullSupport).Label("Gauge stem"));
					parts.Add(Cyl(b, "Mesh/Cylinder", 12, 0.06f, 0.02f, new Vector3(side * (wall - 0.05f), gaugeY, z + dz), new Vector3(0, 0, 90), Dark).Label("Gauge"));
					parts.Add(Cyl(b, "Mesh/Cylinder", 12, 0.045f, 0.022f, new Vector3(side * (wall - 0.055f), gaugeY, z + dz), new Vector3(0, 0, 90), White).Label("Gauge face"));
				}
				List<GraphBuilder.NodeRef> stripes = new List<GraphBuilder.NodeRef>();
				for (int k = 0; k < 10; k++)
				{
					stripes.Add(Box(b, new Vector3(0.01f, 0.03f, length / 10), new Vector3(side * (deskWall - deskDepth - 0.005f), deskTop - 0.02f, z - length / 2 + (k + 0.5f) * length / 10), k % 2 == 0 ? HazardYellow : Black));
				}
				parts.Add(Join(b, stripes.ToArray()).Label("Hazard stripes"));
				parts.Add(Box(b, new Vector3(0.2f, 0.12f, 0.24f), new Vector3(side * (WallAt(0.06f) - 0.16f), floor + 0.06f, z - length / 2 - 0.16f), ToolboxOrange).Label("Toolbox"));
			}
			return Join(b, parts.ToArray()).Label($"{name} things");
		}

		/// Small cubbyholes on the +x wall instead of the lockers (Majeric, 2026-10-06: "rather than floor to ceiling
		/// lockers we have small cubbyholes"): a frame of three by two open boxes at chest height, in metres
		private static GraphBuilder.NodeRef Cubbies(GraphBuilder b)
		{
			const float width = 1.2f, height = 0.62f, depth = 0.32f, board = 0.025f;
			const int across = 3, up = 2;
			float floor = FloorTopMetres;
			float bottom = floor + 0.85f;
			float wall = WallAt(0.85f + height / 2) - 0.02f;
			float x = wall - depth / 2, z = -3.0f * ShipScale;
			List<GraphBuilder.NodeRef> boards = new List<GraphBuilder.NodeRef>
			{
				Box(b, new Vector3(board, height, width), new Vector3(wall - board / 2, bottom + height / 2, z), Dark).Label("Back"),
			};
			for (int i = 0; i <= up; i++)
			{
				boards.Add(Box(b, new Vector3(depth, board, width), new Vector3(x, bottom + i * (height - board) / up + board / 2, z), "Hull Colour").Label("Shelf"));
			}
			for (int i = 0; i <= across; i++)
			{
				boards.Add(Box(b, new Vector3(depth, height, board), new Vector3(x, bottom + height / 2, z - width / 2 + board / 2 + i * (width - board) / across), "Hull Colour").Label("Divider"));
			}
			return Collide(b, Join(b, boards.ToArray()), "COL_Cubbies").Label("Cubbyholes");
		}

		/// A station: the console against the side wall, its sloped screen, the seat (pan, back, pedestal) facing
		/// it, with colliders. Inputs: Side (build_ship.py's, +1 is the model's -x), Z (the model's z of its centre),
		/// Length (the console's), Seat Colour. In memory only (DontSave): the examples menu saves it in the asset.
		public static GeometryGraph Station()
		{
			GraphBuilder b = GraphBuilder.New("Station");
			b.Graph.hideFlags = HideFlags.DontSave;
			b.Parameter("Side", ValueKind.Float, 1f).Parameter("Z", ValueKind.Float, 0f).Parameter("Length", ValueKind.Float, 2f).Parameter("Seat Colour", ValueKind.Color, Seat).Parameter("Hull Colour", ValueKind.Color, Hull);

			GraphBuilder.NodeRef X(float blenderX) => b.Node("Utility/Math").Setting("Operation", "Multiply").FromInput("Side", "A").Set("B", -blenderX);
			GraphBuilder.NodeRef At(GraphBuilder.NodeRef x, float y) => b.Node("Utility/Combine XYZ").From(x, "Value", "X").Set("Y", y).FromInput("Z", "Z");

			GraphBuilder.NodeRef PartAt(GraphBuilder.NodeRef size, GraphBuilder.NodeRef at, object colour, GraphBuilder.NodeRef? rotation = null)
			{
				GraphBuilder.NodeRef cube = b.Node("Mesh/Cube").From(size, "Vector", "Size");
				GraphBuilder.NodeRef moved = b.Node("Geometry/Transform").From(cube, "Mesh", "Geometry").From(at, "Vector", "Translation");
				if (rotation != null)
				{
					moved.From(rotation.Value, "Vector", "Rotation");
				}
				return Paint(b, moved, "Geometry", colour);
			}

			// Ergonomics (Majeric, 2026-09-30): seated, the eye is 5.0 m up, 0.99 m from the middle (the seat points).
			// The desk is 0.3 m above the seat on a cabinet against the wall, leaving the knees room under its front;
			// the screen sits just below the eye 0.87 m away, tilted 10 degrees to face it
			GraphBuilder.NodeRef Shorter(float by) => b.Node("Utility/Math").Setting("Operation", "Subtract").FromInput("Length", "A").Set("B", by);
			GraphBuilder.NodeRef deskSize = b.Node("Utility/Combine XYZ").Set("X", 0.9f).Set("Y", 0.05f).FromInput("Length", "Z");
			GraphBuilder.NodeRef desk = PartAt(deskSize, At(X(1.85f), StationDeskTop - 0.025f), Terminal).Label("Desk");
			GraphBuilder.NodeRef cabinetBelowSize = b.Node("Utility/Combine XYZ").Set("X", 0.35f).Set("Y", StationDeskTop - 0.05f - FloorZ).From(Shorter(0.1f), "Value", "Z");
			GraphBuilder.NodeRef cabinetBelow = PartAt(cabinetBelowSize, At(X(2.125f), (StationDeskTop - 0.05f + FloorZ) / 2), Terminal).Label("Desk cabinet");
			GraphBuilder.NodeRef console = Collide(b, Join(b, desk, cabinetBelow)).Label("Console");
			GraphBuilder.NodeRef panelSize = b.Node("Utility/Combine XYZ").Set("X", 0.1f).Set("Y", 0.72f).From(Shorter(0.3f), "Value", "Z");
			GraphBuilder.NodeRef panelTilt = b.Node("Utility/Math").Setting("Operation", "Multiply").FromInput("Side", "A").Set("B", StationScreenTilt);
			GraphBuilder.NodeRef panelRotation = b.Node("Utility/Combine XYZ").From(panelTilt, "Value", "Z");
			GraphBuilder.NodeRef panel = PartAt(panelSize, At(X(1.92f), StationScreenY), Dark, panelRotation).Label("Screen panel");
			GraphBuilder.NodeRef panSize = b.Node("Utility/Combine XYZ").Set("X", 0.56f).Set("Y", 0.06f).Set("Z", 0.56f);
			GraphBuilder.NodeRef pan = Collide(b, PartAt(panSize, At(X(0.99f), FloorZ + StationSeatTop - 0.03f), "Seat Colour").Label("Seat pan"));
			GraphBuilder.NodeRef backSize = b.Node("Utility/Combine XYZ").Set("X", 0.08f).Set("Y", 0.6f).Set("Z", 0.54f);
			GraphBuilder.NodeRef back = Collide(b, PartAt(backSize, At(X(0.67f), FloorZ + StationSeatTop + 0.3f), "Seat Colour").Label("Seat back"));
			GraphBuilder.NodeRef pedestal = b.Node("Mesh/Cylinder").Set("Vertices", 8).Set("Radius", 0.1f).Set("Depth", StationSeatTop - 0.06f);
			GraphBuilder.NodeRef pedestalMoved = b.Node("Geometry/Transform").From(pedestal, "Mesh", "Geometry").From(At(X(0.99f), FloorZ + (StationSeatTop - 0.06f) / 2), "Vector", "Translation");
			GraphBuilder.NodeRef pedestalColour = Paint(b, pedestalMoved, "Geometry", Black);

			// The screen on the panel's face towards the seat
			GraphBuilder.NodeRef screenSize = b.Node("Utility/Combine XYZ").Set("X", 0.02f).Set("Y", 0.5f).From(Shorter(0.5f), "Value", "Z");
			GraphBuilder.NodeRef screenOut = b.Node("Utility/Math").Setting("Operation", "Multiply").FromInput("Side", "A").Set("B", 0.06f);
			GraphBuilder.NodeRef screenOffset = b.Node("Utility/Combine XYZ").From(screenOut, "Value", "X");
			GraphBuilder.NodeRef screenFlat = b.Node("Geometry/Transform").From(b.Node("Mesh/Cube").From(screenSize, "Vector", "Size"), "Mesh", "Geometry").From(screenOffset, "Vector", "Translation");
			GraphBuilder.NodeRef screenTurned = b.Node("Geometry/Transform").From(screenFlat, "Geometry", "Geometry").From(panelRotation, "Vector", "Rotation");
			GraphBuilder.NodeRef screen = Paint(b, b.Node("Geometry/Transform").From(screenTurned, "Geometry", "Geometry").From(At(X(1.92f), StationScreenY), "Vector", "Translation"), "Geometry", Screen).Label("Screen");

			// The keyboard tray and a row of five knobs, black and white in turn, at the desk's front edge, in reach
			GraphBuilder.NodeRef AtZ(GraphBuilder.NodeRef x, float y, float dz) => b.Node("Utility/Combine XYZ").From(x, "Value", "X").Set("Y", y).From(b.Node("Utility/Math").Setting("Operation", "Add").FromInput("Z", "A").Set("B", dz), "Value", "Z");
			GraphBuilder.NodeRef traySize = b.Node("Utility/Combine XYZ").Set("X", 0.35f).Set("Y", 0.03f).Set("Z", 0.6f);
			GraphBuilder.NodeRef tray = PartAt(traySize, AtZ(X(1.6f), StationDeskTop + 0.015f, -0.25f), Dark).Label("Keyboard tray");
			List<GraphBuilder.NodeRef> knobs = new List<GraphBuilder.NodeRef>();
			for (int k = 0; k < 5; k++)
			{
				GraphBuilder.NodeRef knob = b.Node("Mesh/Cylinder").Set("Vertices", 8).Set("Radius", 0.035f).Set("Depth", 0.05f);
				GraphBuilder.NodeRef knobAt = b.Node("Geometry/Transform").From(knob, "Mesh", "Geometry").From(AtZ(X(1.58f), StationDeskTop + 0.025f, 0.25f + 0.13f * k), "Vector", "Translation");
				knobs.Add(Paint(b, knobAt, "Geometry", k % 2 == 0 ? Black : White));
			}

			b.Output(Join(b, console, panel, pan, back, pedestalColour, screen, tray, Join(b, knobs.ToArray()).Label("Knobs")));
			return b.Graph;
		}

		/// The skid rail's centre line (the model's Skids meshes, measured): flat on the ground, the back end lifting a
		/// little and the front sweeping up and in towards the hull; the fourth number tapers the tube towards the
		/// tips (the model's front tip is about 0.5 m across, its back tip about 0.2 m tall). Filleted, then swept
		/// with RailRadius.
		public const string RailPath = "5.05,0.47,-3.2,0.35; 5.05,0.40,-2.85,0.85; 5.05,0.34,-2.4,1; 5.05,0.34,-2.0,1; 5.05,0.34,1.2,1; 5.0,0.45,1.75,1; 4.93,0.72,2.2,0.92; 4.8,1.05,2.65,0.8; 4.6,1.45,3.0,0.68";

		public const float RailRadius = 0.35f;

		/// The nose's axis height; the cover and window profiles (x = distance from the axis, z along the ship), read
		/// off the model's rings. The cover is closed (outer skin forward, its front face, the inner skin back); the
		/// window is two open skins 8-10 cm apart, each ending on the axis in a flat front pane.
		public const float NoseAxisY = 6.03f;

		public const string CoverProfile = "3.453,0,5.432; 3.674,0,5.47; 3.736,0,5.481; 3.712,0,5.578; 3.622,0,5.935; 3.177,0,7.719; 3.073,0,8.134; 3.055,0,8.207; 2.81,0,8.207; 2.834,0,8.103; 3.433,0,5.519";
		public const string WindowOuter = "2.895,0,8.207; 2.872,0,8.251; 2.722,0,8.545; 2.564,0,8.841; 2.541,0,8.882; 2.27,0,8.957; 1.955,0,9.031; 1.56,0,9.105; 1.04,0,9.179; 0,0,9.179";
		public const string JointStrapProfile = "2.93,0,4.8; 3.15,0,4.76; 3.545,0,4.74; 3.565,0,4.78; 3.565,0,5.5; 3.33,0,5.48; 3.02,0,5.4; 2.93,0,5.38";
		public const string WindowInner = "2.75,0,8.162; 2.78,0,8.206; 2.633,0,8.498; 2.47,0,8.8; 1.94,0,8.933; 1.55,0,9.006; 1.035,0,9.079; 0,0,9.079";

		/// Material slots the graph uses beyond 0 (the renderer's list): the window's outer and inner glass
		public const int WindowMaterial = 1;

		public const int WindowInsideMaterial = 2;
		public const string WindowMaterialPath = "Assets/Graphics/Materials/Old/Ship/Window.mat";
		public const string WindowInsideMaterialPath = "Assets/Graphics/Models/Ship Mat/Window Inside.mat";

		/// The comms dish (the model's Circle, Circle.001 and Cube.001, measured): its centre, and its axis leaning
		/// 7.5 degrees towards the nose. In its own frame (y its axis, origin the centre) the bowl is a closed
		/// profile (the concave top out to the rim, the back in again: a 4 cm shell with a hole in the middle) turned
		/// 32 times, and the feed a post stepping out to a head, turned with 6 sides (it is hexagonal).
		public static readonly Vector3 DishCentre = new(0, 10.207f, -1.19f);

		public const float DishTilt = 7.49f;
		public const string DishProfile = "0.273,-0.23,0; 1.121,-0.18,0; 1.709,-0.115,0; 2.017,-0.035,0; 2.302,0.055,0; 2.451,0.14,0; 2.562,0.23,0; 2.605,0.28,0; " + "2.636,0.255,0; 2.59,0.2,0; 2.474,0.11,0; 2.319,0.015,0; 2.028,-0.075,0; 1.716,-0.155,0; 1.124,-0.22,0; 0.274,-0.27,0";
		public const string FeedProfile = "0,-0.269,0; 0.088,-0.269,0; 0.088,0.476,0; 0.13,0.476,0; 0.13,0.781,0; 0.181,0.781,0; 0.181,0.905,0; " + "0.281,1.193,0; 0.289,1.235,0; 0.218,1.25,0; 0.217,1.434,0; 0,1.434,0";

		/// The comms dish on its arm: bowl and feed in the dish's tilted frame, the feed's three square legs from the
		/// rim to its head, the long beam along the roof and the post from it up to the bowl's back (ship frame)
		public static GeometryGraph Dish()
		{
			GraphBuilder b = GraphBuilder.New("Comms Dish");
			b.Graph.hideFlags = HideFlags.DontSave;
			GraphBuilder.NodeRef bowlProfile = b.Node("Curve/Curve From Points").Setting("Cyclic", true).Set("Points", DishProfile).Label("Bowl profile (r, h)");
			GraphBuilder.NodeRef bowl = b.Node("Mesh/Revolve").Setting("Axis", "Y").Set("Segments", 32).From(bowlProfile, "Curve", "Profile").Label("Bowl");
			GraphBuilder.NodeRef bowlSmooth = b.Node("Mesh/Set Shade Smooth").From(bowl, "Mesh", "Geometry");
			GraphBuilder.NodeRef bowlColour = Paint(b, bowlSmooth, "Geometry", White);
			GraphBuilder.NodeRef feedProfile = b.Node("Curve/Curve From Points").Set("Points", FeedProfile).Label("Feed profile (r, h)");
			GraphBuilder.NodeRef feed = b.Node("Mesh/Revolve").Setting("Axis", "Y").Set("Segments", 6).From(feedProfile, "Curve", "Profile").Label("Feed (hexagonal)");
			GraphBuilder.NodeRef feedTurned = b.Node("Geometry/Transform").Set("Rotation", new Vector3(0, 30, 0)).From(feed, "Mesh", "Geometry");
			GraphBuilder.NodeRef feedColour = Paint(b, feedTurned, "Geometry", Dark);
			GraphBuilder.NodeRef tilted = b.Node("Geometry/Transform").Set("Translation", DishCentre).Set("Rotation", new Vector3(DishTilt, 0, 0)).From(Join(b, bowlColour, feedColour), "Geometry", "Geometry").Label("Leaning towards the nose");

			GeometryGraph strutGraph = Strut();
			GraphBuilder.NodeRef Leg(Vector3 rim, Vector3 head, float thickness) => b.Node("Group/Node Group").Set("Graph", strutGraph).Set("Start", rim).Set("End", head).Set("Thickness", thickness).Set("Sides", 4).Set("Color", Dark);
			GraphBuilder.NodeRef legs = Join(b, Leg(new Vector3(2.106f, 10.635f, -2.52f), new Vector3(0.165f, 11.575f, -1.12f), 0.043f), Leg(new Vector3(-2.089f, 10.638f, -2.544f), new Vector3(-0.162f, 11.575f, -1.122f), 0.043f), Leg(new Vector3(0, 10.129f, 1.333f), new Vector3(0, 11.535f, -0.819f), 0.043f)).Label("Feed legs");
			GraphBuilder.NodeRef beam = Box(b, new Vector3(0.486f, 0.235f, 4.824f), new Vector3(0, 9.354f, 0.739f), Dark).Label("Roof beam");
			GraphBuilder.NodeRef post = Leg(new Vector3(0, 9.2f, -1.5f), new Vector3(0, 9.97f, -1.27f), 0.14f).Label("Post to the bowl");
			b.Output(Join(b, tilted, legs, beam, post));
			return b.Graph;
		}

		/// One side's skid (the model's +x): the rail, a line bent up at both ends and fattened into a tube (Curve to
		/// Mesh), and two hexagonal struts leaning in to the hull's side, whose tops follow the Clearance input.
		/// Mirror it for the other side.
		public static GeometryGraph Skid()
		{
			GraphBuilder b = GraphBuilder.New("Skid");
			b.Graph.hideFlags = HideFlags.DontSave;
			b.Parameter("Clearance", ValueKind.Float, Clearance);
			GraphBuilder.NodeRef path = b.Node("Curve/Curve From Points").Set("Points", RailPath).Label("Rail line");
			GraphBuilder.NodeRef smooth = b.Node("Curve/Fillet Curve").Set("Radius", 0.8f).Set("Count", 3).From(path, "Curve", "Curve").Label("Round its bends");
			GraphBuilder.NodeRef section = b.Node("Curve/Curve Circle").Setting("Plane", "XY").Set("Resolution", 8).Set("Radius", RailRadius);
			GraphBuilder.NodeRef tube = b.Node("Curve/Curve to Mesh").Set("Fill Caps", true).From(smooth, "Curve", "Curve").From(section, "Curve", "Profile Curve");
			GraphBuilder.NodeRef rail = Paint(b, tube, "Mesh", Skids).Label("Rail");
			GraphBuilder.NodeRef top = b.Node("Utility/Math").Setting("Operation", "Add").FromInput("Clearance", "A").Set("B", 0.55f).Label("Strut top height");
			GeometryGraph strutGraph = Strut();

			GraphBuilder.NodeRef StrutAt(float zTop, Vector3 foot)
			{
				GraphBuilder.NodeRef start = b.Node("Utility/Combine XYZ").Set("X", 2.87f).From(top, "Value", "Y").Set("Z", zTop);
				return b.Node("Group/Node Group").Set("Graph", strutGraph).From(start, "Vector", "Start").Set("End", foot).Set("Thickness", 0.25f).Set("Sides", 6).Set("Color", Skids);
			}

			// An RCS cluster on the hull where the struts meet it, standing on the struts' tops (Majeric: four sets,
			// one per skid, instead of Lague's two mid-ship)
			GraphBuilder.NodeRef rcsHeight = b.Node("Utility/Math").Setting("Operation", "Add").FromInput("Clearance", "A").Set("B", 0.55f + RcsScale * RcsHalf).Label("On the struts' tops");
			GraphBuilder.NodeRef rcsAt = b.Node("Utility/Combine XYZ").Set("X", RcsX).From(rcsHeight, "Value", "Y").Set("Z", -0.265f);
			GraphBuilder.NodeRef rcs = b.Node("Group/Node Group").Set("Graph", RcsCluster()).Label("RCS cluster");
			GraphBuilder.NodeRef rcsPlaced = b.Node("Geometry/Transform").Set("Scale", Vector3.one * RcsScale).From(rcs, "Geometry", "Geometry").From(rcsAt, "Vector", "Translation");
			b.Output(Join(b, rail, StrutAt(0.22f, new Vector3(5.05f, 0.45f, 0.7f)), StrutAt(-0.75f, new Vector3(5.0f, 0.52f, -1.38f)), rcsPlaced));
			return b.Graph;
		}

		/// A beam between two points (a strut, a rung, a rail): a line swept with a regular profile of Sides sides
		public static GeometryGraph Strut()
		{
			GraphBuilder b = GraphBuilder.New("Strut");
			b.Graph.hideFlags = HideFlags.DontSave;
			b.Parameter("Start", ValueKind.Vector, Vector3.zero).Parameter("End", ValueKind.Vector, Vector3.up).Parameter("Thickness", ValueKind.Float, 0.1f).Parameter("Sides", ValueKind.Int, 4).Parameter("Color", ValueKind.Color, Color.white);
			GraphBuilder.NodeRef line = b.Node("Curve/Curve Line").FromInput("Start", "Start").FromInput("End", "End");
			GraphBuilder.NodeRef profile = b.Node("Curve/Curve Circle").Setting("Plane", "XY").FromInput("Sides", "Resolution").FromInput("Thickness", "Radius");
			GraphBuilder.NodeRef beam = b.Node("Curve/Curve to Mesh").Set("Fill Caps", true).From(line, "Curve", "Curve").From(profile, "Curve", "Profile Curve");
			b.Output(b.Node("Mesh/Set Color").FromInput("Color", "Color").From(beam, "Mesh", "Geometry"));
			return b.Graph;
		}

		/// A box of size at centre, coloured by a Color or by the name of a graph input
		private static GraphBuilder.NodeRef Box(GraphBuilder b, Vector3 size, Vector3 centre, object colour)
		{
			GraphBuilder.NodeRef cube = b.Node("Mesh/Cube").Set("Size", size);
			GraphBuilder.NodeRef moved = b.Node("Geometry/Transform").Set("Translation", centre).From(cube, "Mesh", "Geometry");
			return Paint(b, moved, "Geometry", colour);
		}

		/// A box turned by rotation (Euler degrees) about its centre
		private static GraphBuilder.NodeRef Box(GraphBuilder b, Vector3 size, Vector3 centre, object colour, Vector3 rotation)
		{
			GraphBuilder.NodeRef cube = b.Node("Mesh/Cube").Set("Size", size);
			GraphBuilder.NodeRef moved = b.Node("Geometry/Transform").Set("Translation", centre).Set("Rotation", rotation).From(cube, "Mesh", "Geometry");
			return Paint(b, moved, "Geometry", colour);
		}

		/// A cylinder or cone (type "Mesh/Cylinder" or "Mesh/Cone") of radius and depth, centred at centre and
		/// turned by rotation (Euler degrees; its axis starts along y)
		private static GraphBuilder.NodeRef Cyl(GraphBuilder b, string type, int vertices, float radius, float depth, Vector3 centre, Vector3 rotation, object colour, float top = 0)
		{
			GraphBuilder.NodeRef prim = b.Node(type).Set("Vertices", vertices).Set("Depth", depth);
			if (type == "Mesh/Cone")
			{
				prim.Set("Radius Bottom", radius).Set("Radius Top", top);
			}
			else
			{
				prim.Set("Radius", radius);
			}
			GraphBuilder.NodeRef moved = b.Node("Geometry/Transform").Set("Translation", centre).Set("Rotation", rotation).From(prim, "Mesh", "Geometry");
			return Paint(b, moved, "Geometry", colour);
		}

		private static GraphBuilder.NodeRef Paint(GraphBuilder b, GraphBuilder.NodeRef from, string port, object colour)
		{
			GraphBuilder.NodeRef set = b.Node("Mesh/Set Color").From(from, port, "Geometry");
			if (colour is Color c)
			{
				set.Set("Color", c);
			}
			else
			{
				set.FromInput((string)colour, "Color");
			}
			return set;
		}

		/// A box collider round the part's bounds
		private static GraphBuilder.NodeRef Collide(GraphBuilder b, GraphBuilder.NodeRef part, string name = "") => b.Node("Geometry/Box Collider").From(part, "Geometry", "Geometry").Set("Name", name);

		/// Joins any number of parts: Join Geometry has eight inputs, so more are joined in eights first (a link to a
		/// ninth input would connect nothing, silently, and lose the part)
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
				join.From(parts[i], GeometryPort(parts[i]), "Geometry " + (i + 1));
			}
			return join;
		}

		/// The node's geometry output ("Geometry" for most, "Mesh" for primitives and Boolean)
		private static string GeometryPort(GraphBuilder.NodeRef n)
		{
			foreach (PortDef p in NodeRegistry.Create(n.Data.type, n.Data).Outputs)
			{
				if (p.Kind == ValueKind.Geometry)
				{
					return p.Name;
				}
			}
			return "Geometry";
		}
	}
}