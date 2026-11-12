using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using GeometryNodes;
using static Heliopause.GeometryNodes.Editor.CityGraphs;

namespace Heliopause.GeometryNodes.Editor
{
	/// Portals and the glass tunnel (see RailGraphs). A portal stands at the origin with its opening looking towards -z
	/// and its body running back to +z, so it sits where a line enters a hill; turn it half way round to end a bore.
	public static partial class RailGraphs
	{
		private const float MountainWallTop = 10f, ShoreWallTop = 8f, PortalBottom = -1.2f, PortalHalfWidth = 9f;
		private const float TubeRadius = 3.9f, TubeCentre = 1.4f;

		/// A portal set into a slope for the bore: a white wall with the horseshoe opening and a stone ring round it,
		/// wing walls running back into the hill, and planting on top
		private static void MountainPortalGraph(GraphBuilder b)
		{
			Seed(b);
			b.Output(Join(b,
				Part(b, "Face", p => Slot(p, WallWithOpening(p, Horseshoe(BoreHalfWidth, BoreSpring, 14), PortalBottom, PortalHalfWidth, MountainWallTop, 1.8f, Concrete), Plain)),
				Part(b, "Ring", p => PortalRing(p, Horseshoe(BoreHalfWidth + 0.45f, BoreSpring, 14), PortalStone)),
				Part(b, "Wings", p => PortalWings(p, MountainWallTop)),
				Part(b, "Planting", p => PortalPlanting(p, MountainWallTop)),
				Part(b, "Dressing", p => PortalDressing(p, MountainWallTop, BoreHalfWidth + 0.9f))), "Geometry");
		}

		// The hill portal's measurements (Layout.WorldTunnels shapes the ground to them): the flat top's half width and
		// height over the ballast, where the wall's falling ends meet the cutting's rising slopes, and how far they turn
		// out towards the cutting, a shallow bay in plan
		private const float HillTop = 8f, HillFlat = 7.5f, HillWing = 8.2f, HillThickness = 3.6f, HillFoot = -6f, HillTurn = 14f;

		/// Half the least pier between a twin portal's two openings (m): the pier is drawn at this width and spread wider
		private const float TwinPierHalf = 1.3f;

		/// Where the twin's pier is drawn: each opening's centre this far from the middle, before it is spread
		private static float TwinDrawn => BoreHalfWidth + TwinPierHalf;

		/// Where a wing's point stands, side -1 or 1, along the wing from the flat top's end
		private static Vector3 HillWingPoint(int side, float along, float y) =>
			new(side * (HillFlat + along * Mathf.Cos(HillTurn * Mathf.Deg2Rad)), y, -along * Mathf.Sin(HillTurn * Mathf.Deg2Rad));

		/// The world layout's tunnel mouth: a headwall in the province's stone across the end of the cutting with its opening,
		/// its wings falling away into the cutting's slopes and turned out as a bay; a round coping, a turf roof with planting
		/// over the box behind, a cyan transit light round the opening and a real lamp above it. Origin at the top of the
		/// ballast in the wall's face, -z out along the line; the hill's ground is shaped to it, and steps up behind it at z = 3.
		/// Two lines entering side by side share it (docs/intersections-kit.md 1f, piece 17): Apart widens it by the distance
		/// between their tracks, everything either side of the middle moving out with its side (Spread), so the opening
		/// becomes one wide one with a flat crown for both (Double); with Twin a pier fills the middle under the crown, and
		/// each track has an opening of its own in the one wall (Twin). Layout.WorldTunnels shapes the ground to the same width
		private static void HillPortalGraph(GraphBuilder b)
		{
			Param(b, "Apart", ValueKind.Float, 0f, "How far apart two tracks sharing the portal stand across its face (m; 0: one track)", 0, 20, true);
			Param(b, "Twin", ValueKind.Bool, false, "An opening for each track with a pier between (Portal, Twin), rather than one wide opening (Portal, Double)");
			Param(b, "Stone", ValueKind.Color, Heliopause.GeometryNodes.PathStyle.Stone(null), "The province's stone, for the wall, its wings, the arch and the coping (PathStyle.Stone)");
			Seed(b);
			b.Output(Join(b,
				Part(b, "Headwall", p => Spread(p, Slot(p, Paint(p, WallWithOpening(p, SplitHorseshoe(BoreHalfWidth), HillFoot, HillFlat, HillTop, HillThickness, Concrete), "Stone"), Plain))),
				Part(b, "Twin Pier", p => OnlyTwin(p, Spread(p, Slot(p, TwinPier(p), Plain), TwinDrawn))),
				Part(b, "Wings", p => Spread(p, HillWings(p))),
				Part(b, "Arch", p => Spread(p, PortalRing(p, SplitHorseshoe(BoreHalfWidth + 0.45f), "Stone"))),
				Part(b, "Coping", p => Spread(p, HillCoping(p))),
				Part(b, "Roof Garden", HillRoof),
				Part(b, "Transit Light", HillLight),
				Part(b, "Solid Sides", HillSolidSides),
				Part(b, "Solid Top", HillSolidTop)), "Geometry");
		}

		/// The bore's outline with its crown point made two, a hair either side of the middle, so a portal spread wider
		/// (Spread) keeps each half of the arch whole and has a level crown between them
		private static List<Vector2> SplitHorseshoe(float halfWidth)
		{
			List<Vector2> points = Horseshoe(halfWidth, BoreSpring, 14);
			int crown = points.Count / 2;
			float top = points[crown].y;
			points[crown] = new Vector2(-Apart, top);
			points.Insert(crown + 1, new Vector2(Apart, top));
			return points;
		}

		/// Pushed apart from x = 0 by half the graph's Apart, less some (never by less than nothing): what stands either side
		/// of the middle moves out with its side, and a face across the middle stretches. Monotonic in x, so no face turns over
		private static GraphBuilder.NodeRef Spread(GraphBuilder b, GraphBuilder.NodeRef geometry, float less = 0)
		{
			GraphBuilder.NodeRef half = b.Node("Utility/Math").Setting("Operation", "Multiply").FromInput("Apart", "A").Set("B", 0.5f);
			GraphBuilder.NodeRef less0 = b.Node("Utility/Math").Setting("Operation", "Subtract").From(half, "Value", "A").Set("B", less);
			GraphBuilder.NodeRef by = b.Node("Utility/Math").Setting("Operation", "Maximum").From(less0, "Value", "A").Set("B", 0f).Label("How far each side moves");
			GraphBuilder.NodeRef x = b.Node("Utility/Separate XYZ").From(b.Node("Input/Position"), "Position", "Vector");
			// (the side a point is on: -1 or 1, anything a millimetre from the middle counting as its side)
			GraphBuilder.NodeRef scaled = b.Node("Utility/Math").Setting("Operation", "Multiply").From(x, "X", "A").Set("B", 10000f);
			GraphBuilder.NodeRef side = b.Node("Utility/Clamp").From(scaled, "Value", "Value").Set("Min", -1f).Set("Max", 1f).Label("Its side");
			GraphBuilder.NodeRef offset = b.Node("Utility/Math").Setting("Operation", "Multiply").From(side, "Result", "A").From(by, "Value", "B");
			GraphBuilder.NodeRef vector = b.Node("Utility/Combine XYZ").From(offset, "Value", "X");
			return b.Node("Geometry/Set Position").From(geometry, Out(geometry), "Geometry").From(vector, "Vector", "Offset").Label("Spread for the tracks apart");
		}

		/// The geometry when the graph's Twin is on, else nothing
		private static GraphBuilder.NodeRef OnlyTwin(GraphBuilder b, GraphBuilder.NodeRef geometry) =>
			b.Node("Utility/Switch").Setting("Type", "Geometry").FromInput("Twin", "Switch").From(geometry, Out(geometry), "True")
				.From(b.Node("Geometry/Join Geometry").Label("None"), "Geometry", "False").Label("Only for a twin");

		/// The pier between a twin's openings, drawn with the openings' centres TwinDrawn from the middle: up the right
		/// opening's inner side and round to its crown, along under the wall's level crown, and down round the left's. It
		/// stops a hair under the crown, so the wall and it are each a closed shell
		private static GraphBuilder.NodeRef TwinPier(GraphBuilder b)
		{
			float top = BoreSpring + BoreHalfWidth - Apart;
			List<Vector3> outline = new List<Vector3> { new(-TwinPierHalf, 0, HillFoot), new(TwinPierHalf, 0, HillFoot) };
			outline.AddRange(Arc(TwinDrawn, BoreSpring, BoreHalfWidth, 180, 90, 7).Select(p => new Vector3(p.x, 0, Mathf.Min(p.y, top))));
			outline.AddRange(Arc(-TwinDrawn, BoreSpring, BoreHalfWidth, 90, 0, 7).Select(p => new Vector3(p.x, 0, Mathf.Min(p.y, top))));
			GraphBuilder.NodeRef face = b.Node("Curve/Fill Curve").From(Path(b, outline).Setting("Cyclic", true), "Curve", "Curve");
			return Paint(b, Move(b, Thick(b, face, HillThickness), new Vector3(0, 0, HillThickness), null, new Vector3(-90, 0, 0)), "Stone").Label("Pier between the openings");
		}

		/// A wing: a thick plate, its top falling to its far end, turned out from the flat top's end
		private static GraphBuilder.NodeRef HillWings(GraphBuilder b)
		{
			GraphBuilder.NodeRef Wing(int side)
			{
				List<Vector3> outline = new List<Vector3>
				{
					new(0, 0, HillFoot), new(side * HillWing, 0, HillFoot), new(side * HillWing, 0, HillTop - HillWing / 2), new(0, 0, HillTop),
				};
				if (side > 0)
				{
					outline.Reverse();
				}
				GraphBuilder.NodeRef face = b.Node("Curve/Fill Curve").From(Path(b, outline).Setting("Cyclic", true), "Curve", "Curve");
				GraphBuilder.NodeRef stood = Move(b, Thick(b, face, HillThickness), new Vector3(0, 0, HillThickness), null, new Vector3(-90, 0, 0));
				// (Apart from the headwall's end, which it would otherwise share an edge with)
				return Paint(b, Move(b, stood, new Vector3(side * (HillFlat + Apart), 0, 0), null, new Vector3(0, side * HillTurn, 0)), "Stone").Label(side < 0 ? "Left wing" : "Right wing");
			}
			return Slot(b, Join(b, Wing(-1), Wing(1)), Plain);
		}

		/// A round stone coping along the wall's top and down its wings
		private static GraphBuilder.NodeRef HillCoping(GraphBuilder b)
		{
			float fall = HillTop - HillWing / 2;
			List<Vector3> top = new List<Vector3>
			{
				HillWingPoint(-1, HillWing, fall + 0.05f), new(-HillFlat, HillTop + 0.05f, 0), new(HillFlat, HillTop + 0.05f, 0), HillWingPoint(1, HillWing, fall + 0.05f),
			};
			return Slot(b, Paint(b, Sweep(b, Path(b, top), Poly(b, -0.35f, -0.2f, 0.35f, -0.2f, 0.4f, 0.05f, 0.25f, 0.22f, -0.25f, 0.22f, -0.4f, 0.05f)), "Stone"), Plain).Label("Coping");
		}

		/// The turf over the box behind the wall, reaching past the step in the ground, with two rows of shrubs on it; as wide
		/// as the wall, the rows spreading with it
		private static GraphBuilder.NodeRef HillRoof(GraphBuilder b)
		{
			const float depth = 7f, middle = 0.8f + depth / 2;
			return Join(b,
				Part(b, "Turf", p => Spread(p, Slot(p, Paint(p, Move(p, Box(p, Vector3.one), new Vector3(0, HillTop + 0.15f, middle), new Vector3(2 * HillFlat + 1, 0.5f, depth)), Grass).Label("Turf roof"), Dappled))),
				Part(b, "Front Shrubs", p => HillShrubs(p, 1.8f, 6, 3)),
				Part(b, "Back Shrubs", p => HillShrubs(p, 5.5f, 5, 4)));
		}

		/// A row of shrubs across the roof, from end to end of the wall however wide it is spread, a shrub to every 2.6 m
		private static GraphBuilder.NodeRef HillShrubs(GraphBuilder b, float z, int count, int salt)
		{
			GraphBuilder.NodeRef row = Spread(b, b.Node("Curve/Curve Line").Set("Start", new Vector3(-HillFlat + 1, HillTop + 0.3f, z)).Set("End", new Vector3(HillFlat - 1, HillTop + 0.3f, z)));
			GraphBuilder.NodeRef more = b.Node("Utility/Math").Setting("Operation", "Add").From(b.Node("Utility/Math").Setting("Operation", "Divide").FromInput("Apart", "A").Set("B", 2.6f), "Value", "A")
				.Set("B", count).Label("Shrubs for its width");
			GraphBuilder.NodeRef spots = b.Node("Curve/Curve to Points").Setting("Mode", "Count").From(more, "Value", "Count").From(row, "Geometry", "Curve");
			GraphBuilder.NodeRef shrub = Paint(b, Move(b, Ico(b, 1f, 1), new Vector3(0, 0.45f, 0), new Vector3(1.5f, 1.1f, 1.3f)), Hedge).Label("Shrub");
			return Slot(b, Realize(b, b.Node("Point/Instance on Points").From(spots, "Points", "Points").From(shrub, Out(shrub), "Instance")
				.From(Vec(b, 0f, Rand(b, 0, 360, salt), 0f).Node, "Vector", "Rotation").Label("Shrubs")), Dappled);
		}

		/// A cyan strip round the opening, the line's own light, and a real lamp over it with its fitting, so the strip's
		/// glow has a light behind it. Spread, the strip runs over both tracks' openings and the one lamp stands between them
		private static GraphBuilder.NodeRef HillLight(GraphBuilder b)
		{
			float crown = BoreSpring + BoreHalfWidth;
			GraphBuilder.NodeRef strip = Spread(b, Slot(b, Paint(b, Sweep(b, Path(b, SplitHorseshoe(BoreHalfWidth + 0.95f).Select(p => new Vector3(p.x, p.y, -0.06f))), Rect(b, -0.07f, 0.07f, -0.07f, 0.07f)), Accent), CyanSlot).Label("Cyan strip"));
			GraphBuilder.NodeRef fitting = Slot(b, BoxAt(b, new Vector3(1.2f, 0.16f, 0.5f), new Vector3(0, crown + 1.5f, -0.3f), White), Plain).Label("Lamp fitting");
			GraphBuilder.NodeRef lamp = b.Node("Geometry/Point Light").Set("Position", new Vector3(0, crown + 1.3f, -1f)).Set("Color", new Color(0.8f, 0.92f, 1f)).Set("Range", 20f).Set("Intensity", 1f)
				.From(fitting, Out(fitting), "Geometry").Label("Portal lamp");
			return Join(b, strip, lamp);
		}

		/// The wall to stand on and walk into, in boxes, the opening left clear; spread with the wall (less: Spread's)
		private static GraphBuilder.NodeRef HillSolid(GraphBuilder b, Vector3 size, Vector3 at, string name, float turn = 0, float less = 0) =>
			Walkable(b, Spread(b, Move(b, Box(b, Vector3.one), at, size, new Vector3(0, turn, 0)), less), name);

		private static GraphBuilder.NodeRef HillSolidSides(GraphBuilder b)
		{
			float inner = BoreHalfWidth + 0.1f, side = HillFlat - inner, wingHigh = HillTop - HillWing / 4;
			Vector3 Wing(int s) => HillWingPoint(s, HillWing / 2, (wingHigh - 3) / 2) + HillThickness / 2 * new Vector3(0, 0, 1);
			float pier = TwinDrawn - inner;
			return Join(b,
				Part(b, "Left Pier", p => HillSolid(p, new Vector3(side, HillTop + 3, HillThickness), new Vector3(-(inner + side / 2), (HillTop - 3) / 2, HillThickness / 2), "Portal Pier")),
				Part(b, "Right Pier", p => HillSolid(p, new Vector3(side, HillTop + 3, HillThickness), new Vector3(inner + side / 2, (HillTop - 3) / 2, HillThickness / 2), "Portal Pier")),
				Part(b, "Left Wing", p => HillSolid(p, new Vector3(HillWing, wingHigh + 3, HillThickness), Wing(-1), "Portal Wing", -HillTurn)),
				Part(b, "Right Wing", p => HillSolid(p, new Vector3(HillWing, wingHigh + 3, HillThickness), Wing(1), "Portal Wing", HillTurn)),
				Part(b, "Middle Pier", p => OnlyTwin(p, HillSolid(p, new Vector3(2 * pier, 5.3f - HillFoot, HillThickness), new Vector3(0, (5.3f + HillFoot) / 2, HillThickness / 2), "Portal Middle Pier", 0, TwinDrawn))));
		}

		private static GraphBuilder.NodeRef HillSolidTop(GraphBuilder b)
		{
			float inner = BoreHalfWidth + 0.1f;
			return Join(b,
				Part(b, "Lintel", p => HillSolid(p, new Vector3(2 * inner, HillTop - 5.3f, HillThickness), new Vector3(0, (HillTop + 5.3f) / 2, HillThickness / 2), "Portal Lintel")),
				Part(b, "Roof", p => HillSolid(p, new Vector3(2 * HillFlat + 1, 0.5f, 7f), new Vector3(0, HillTop + 0.15f, 4.3f), "Portal Roof")));
		}

		/// The shore end of the undersea tunnel: a white headwall with a round opening, standing where the beach drops
		/// away. The glass tube carries on seaward from behind it.
		private static void ShorePortalGraph(GraphBuilder b)
		{
			Seed(b);
			List<Vector2> opening = Arc(0, TubeCentre, TubeRadius + 0.1f, 268, -88, 28);
			List<Vector2> ring = Arc(0, TubeCentre, TubeRadius + 0.55f, 268, -88, 28);
			b.Output(Join(b,
				Part(b, "Face", p => Slot(p, WallWithOpening(p, opening, -3f, PortalHalfWidth, ShoreWallTop, 1.8f, Concrete), Plain)),
				Part(b, "Ring", p => PortalRing(p, ring, Concrete)),
				Part(b, "Wings", p => PortalWings(p, ShoreWallTop)),
				Part(b, "Planting", p => PortalPlanting(p, ShoreWallTop)),
				Part(b, "Dressing", p => PortalDressing(p, ShoreWallTop, TubeRadius + 0.9f)),
				Part(b, "Cyan Ring", p => Slot(p, Paint(p, Sweep(p, Path(p, Arc(0, TubeCentre, TubeRadius + 0.2f, 268, -88, 28).Select(q => new Vector3(q.x, q.y, -0.38f))),
					Rect(p, -0.06f, 0.06f, -0.06f, 0.06f)), Accent), CyanSlot).Label("Cyan light ring"))), "Geometry");
		}

		/// The band round an opening, swept along its outline and standing proud of the face
		private static GraphBuilder.NodeRef PortalRing(GraphBuilder b, List<Vector2> outline, object colour)
		{
			GraphBuilder.NodeRef path = Path(b, outline.Select(p => new Vector3(p.x, p.y, 0)));
			return Slot(b, Paint(b, Sweep(b, path, Rect(b, -0.4f, 0.4f, -0.4f, 0.4f)), colour), Plain).Label("Ring round the opening");
		}

		/// A stone cornice under the turf, stone footings either side of the opening, and a living wall panel on each side
		private static GraphBuilder.NodeRef PortalDressing(GraphBuilder b, float top, float opening)
		{
			float outer = PortalHalfWidth + 0.1f;
			float footing = outer - opening;
			GraphBuilder.NodeRef stone = Join(b,
				BoxAt(b, new Vector3(2 * outer, 0.45f, 2.3f), new Vector3(0, top - 0.2f, 0.5f), PortalStone).Label("Cornice"),
				BoxAt(b, new Vector3(footing, 1.3f, 2.2f), new Vector3(-(opening + footing / 2), PortalBottom + 0.65f, 0.4f), PortalStone).Label("Left footing"),
				BoxAt(b, new Vector3(footing, 1.3f, 2.2f), new Vector3(opening + footing / 2, PortalBottom + 0.65f, 0.4f), PortalStone).Label("Right footing"));
			GraphBuilder.NodeRef green = Pair(b, new Vector3(3.2f, top - 4.5f, 0.24f), new Vector3(6.3f, 1.4f + (top - 4.5f) / 2, -0.1f), Garden).Label("Living wall panels");
			return Join(b, Slot(b, stone, Plain), Slot(b, green, Dappled));
		}

		/// Wing walls flaring back along the slope from each edge of the face
		private static GraphBuilder.NodeRef PortalWings(GraphBuilder b, float top)
		{
			float height = top * 0.62f;
			GraphBuilder.NodeRef Wing(float side)
			{
				Vector3 dir = new Vector3(side * Mathf.Sin(22f * Mathf.Deg2Rad), 0, Mathf.Cos(22f * Mathf.Deg2Rad));
				Vector3 centre = new Vector3(side * PortalHalfWidth, PortalBottom + height / 2, 0) + dir * 4.5f;
				return Paint(b, Move(b, Box(b, Vector3.one), centre, new Vector3(0.9f, height, 9f), new Vector3(0, side * 22f, 0)), Concrete).Label(side < 0 ? "Left wing" : "Right wing");
			}

			return Slot(b, Join(b, Wing(-1), Wing(1)), Plain);
		}

		/// A turf cap on the face with shrubs along it
		private static GraphBuilder.NodeRef PortalPlanting(GraphBuilder b, float top)
		{
			GraphBuilder.NodeRef cap = Paint(b, Move(b, Box(b, Vector3.one), new Vector3(0, top + 0.25f, 0.9f), new Vector3(2 * PortalHalfWidth + 0.4f, 0.5f, 2.6f)), Grass).Label("Turf cap");
			GraphBuilder.NodeRef row = b.Node("Curve/Curve Line").Set("Start", new Vector3(-8f, top + 0.5f, 0.9f)).Set("End", new Vector3(8f, top + 0.5f, 0.9f));
			GraphBuilder.NodeRef spots = b.Node("Curve/Curve to Points").Setting("Mode", "Count").Set("Count", 6).From(row, "Curve", "Curve");
			GraphBuilder.NodeRef shrub = Paint(b, Move(b, Ico(b, 1f, 1), new Vector3(0, 0.45f, 0), new Vector3(1.5f, 0.9f, 1.2f)), Hedge).Label("Shrub");
			GraphBuilder.NodeRef shrubs = Realize(b, b.Node("Point/Instance on Points").From(spots, "Points", "Points").From(shrub, Out(shrub), "Instance")
				.From(Vec(b, 0f, Rand(b, 0, 360, 3), 0f).Node, "Vector", "Rotation").Label("Shrubs"));
			return Slot(b, Join(b, cap, shrubs), Dappled);
		}

		// ------------------------------------------------------------------------------------------------------------
		// Undersea glass tunnel

		/// The glass tube: blue-tinted glass seen from both sides on a slim white frame, a concrete invert carrying the
		/// track, ribs every Rib Spacing, cyan strips along the floor edges and a real lamp every Light Spacing. The
		/// tube is a round arch of 3.9 m radius whose lower part is the invert.
		private static void GlassTunnelGraph(GraphBuilder b)
		{
			Param(b, "Curve", ValueKind.Geometry, null, "The line the tunnel follows: the top of the ballast");
			Param(b, "Segment Length", ValueKind.Float, 4f, "The longest piece swept at a time (m)", 1, 10, true);
			Param(b, "Rib Spacing", ValueKind.Float, 10f, "Between ribs (m)", 4, 30, true);
			Param(b, "Light Spacing", ValueKind.Float, 25f, "A lamp every so many metres", 8, 100, true);
			b.Output(Join(b, TrackGroup(b, 0f, 4.8f), Part(b, "Glass", TubeGlass), Part(b, "Frame", TubeFrame), Part(b, "Ribs", TubeRibs), Part(b, "Floor", TubeFloor), Part(b, "Lighting", TubeLighting)), "Geometry");
		}

		/// The base of the arch: the angle at which a circle of the tube's radius crosses the floor
		private static float FloorAngle => Mathf.Asin((-0.05f - TubeCentre) / TubeRadius) * Mathf.Rad2Deg;

		private static List<Vector3> TubeArc(float radius, int steps) =>
			Arc(0, TubeCentre, radius, FloorAngle, 180 - FloorAngle, steps).Select(p => new Vector3(p.x, p.y, 0)).ToList();

		/// The glass, 2 cm thick, so it shows from inside and out: it was one sheet given again with its faces turned, whose
		/// every edge had four faces
		private static GraphBuilder.NodeRef TubeGlass(GraphBuilder b)
		{
			List<Vector2> arc = TubeArc(TubeRadius, 16).Select(p => new Vector2(p.x, p.y)).ToList();
			GraphBuilder.NodeRef glass = Paint(b, Sweep(b, Line(b), Bands(b, arc, new Vector2(0, TubeCentre), -0.01f, 0.01f)), SeaGlass).Label("Glass");
			return Slot(b, glass, GlassSlot);
		}

		/// The ribs round the glass, one every Rib Spacing
		private static GraphBuilder.NodeRef TubeRibs(GraphBuilder b) =>
			Slot(b, Along(b, Spots(b, Line(b), "Rib Spacing", 4f), Paint(b, Sweep(b, Path(b, TubeArc(TubeRadius + 0.04f, 16)), Rect(b, -0.12f, 0.12f, -0.17f, 0.17f)), Concrete).Label("A rib"), "Ribs"), Plain);

		/// The frame: three slim stringers along the glass, and the invert it stands on
		private static GraphBuilder.NodeRef TubeFrame(GraphBuilder b)
		{
			GraphBuilder.NodeRef line = Line(b);
			List<Vector2> stringers = new List<Vector2> { Arc(0, TubeCentre, TubeRadius + 0.04f, 90, 90, 0)[0], Arc(0, TubeCentre, TubeRadius + 0.04f, 35, 35, 0)[0], Arc(0, TubeCentre, TubeRadius + 0.04f, 145, 145, 0)[0] };
			GraphBuilder.NodeRef beams = Sweep(b, line, Join(b, stringers.Select(s => Rect(b, s.x - 0.1f, s.x + 0.1f, s.y - 0.1f, s.y + 0.1f)).ToArray()));
			GraphBuilder.NodeRef invert = Sweep(b, line, Poly(b, -3.62f, -0.05f, 3.62f, -0.05f, 3.5f, -0.6f, 2.8f, -1.6f, 1.3f, -2.3f, -1.3f, -2.3f, -2.8f, -1.6f, -3.5f, -0.6f)).Label("Invert");
			return Slot(b, Join(b, Paint(b, beams, Concrete), Paint(b, invert, Floor)), Plain);
		}

		/// What you walk on: a box collider every piece of the invert, not drawn
		private static GraphBuilder.NodeRef TubeFloor(GraphBuilder b)
		{
			GraphBuilder.NodeRef spots = Spots(b, Line(b), "Segment Length", 2f);
			return Along(b, spots, Walkable(b, Move(b, Box(b, Vector3.one), new Vector3(0, -0.55f, 0), new Vector3(7f, 1f, 4.4f)), "Tunnel Floor"), "Floor colliders");
		}

		/// Cyan strips at the floor edges (transit light) and a cool white lamp on the crown every Light Spacing
		private static GraphBuilder.NodeRef TubeLighting(GraphBuilder b)
		{
			GraphBuilder.NodeRef line = Line(b);
			GraphBuilder.NodeRef strips = Slot(b, Paint(b, Sweep(b, line, Join(b, Rect(b, -3.45f, -3.3f, -0.05f, 0.05f), Rect(b, 3.3f, 3.45f, -0.05f, 0.05f))), Accent), CyanSlot).Label("Cyan strips");
			GraphBuilder.NodeRef spots = Spots(b, line, "Light Spacing", 8f);
			float crown = TubeCentre + TubeRadius;
			GraphBuilder.NodeRef fixture = BoxAt(b, new Vector3(0.5f, 0.12f, 1.0f), new Vector3(0, crown - 0.25f, 0), White).Label("Lamp fixture");
			GraphBuilder.NodeRef lights = b.Node("Geometry/Point Light").Setting("Mode", "At Points").Set("Position", new Vector3(0, crown - 0.9f, 0)).Set("Color", new Color(0.8f, 0.92f, 1f))
				.Set("Range", 30f).Set("Intensity", 1.1f).From(spots, "Points", "Geometry").Label("Lamps");
			return Join(b, strips, Slot(b, Along(b, spots, fixture, "Fixtures"), Plain), lights);
		}
	}
}
