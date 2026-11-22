using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using GeometryNodes;
using static Heliopause.GeometryNodes.Editor.CityGraphs;

namespace Heliopause.GeometryNodes.Editor
{
	/// The station, the train, and the demo that sweeps one line through all of the kit (see RailGraphs). The station
	/// and the train are not swept: they stand at the origin along z with the track's centre on x = 0, the platform on
	/// the right (+x), and are set on the line where the railway builder wants them.
	public static partial class RailGraphs
	{
		private const float PlatformEdge = 1.75f, PlatformTop = 0.95f, PlatformHalf = 38f;
		private const float CarLength = 20f, CarPitch = 21f;

		// The Pad Bridge (Majeric, 2026-11-11, Concept 2 of docs/station-concepts.md): a plinth at platform level on the
		// station's levelled ground, a round deck over the track carrying the landing pad, an open rotunda under it, and the
		// deck's stairs down to the platform and the far side, so it is also the footbridge. Every outer edge steps down
		// in stone courses; a flight of stairs at each socket runs down the graded slope to the land, as long as the
		// ground's fall (the Ground inputs) asks.

		/// The plinth: from the platform's edge to its back (x, m), half its length (z), and its stone courses
		private const float PlinthBack = 16f, PlinthHalf = 46f, CourseRise = 0.3f, CourseTread = 0.45f;

		/// A raised station's deck (Majeric, 2026-11-12: "Level first, arches where not"): its top under the ballast and its
		/// underside, where the arches and piers hang from. The plinth's foot is that underside in either form, its foundation on
		/// the levelled ground (docs/props-ground-strategies.md, R12: a 0.4 m foot held only on an exact bench)
		private const float RaisedTop = -0.55f, RaisedUnder = -1.85f, PlinthFoot = RaisedUnder;

		/// The raised deck's far edge across the line (past the far stair), its parapets' height and thickness (m)
		private const float RaisedFar = -16f, ParapetHeight = 1f, ParapetThick = 0.45f;

		/// The arcade under a raised station: arch bays of the viaduct kit's 8.2 m clear between piers 1.8 m thick, a pier at
		/// each end; the flattest it squashes an arch to (rise over the kit's), so a low one springs into the ground
		private const int ArchBays = 9;
		private const float BayPitch = 10f, FlattestBay = 0.5f;
		private const int Courses = 3;

		/// The deck: its centre across the line, radius, underside and top (m over the line); the pad's radius and how
		/// far it stands proud of the deck (LandingPads.Radius and Top)
		private const float DeckX = 2f, DeckRadius = 18f, DeckUnder = 6f, DeckTop = 6.8f, PadRadius = 15f, PadProud = 0.3f;

		/// The glass hall under the deck, behind the platform
		private const float HallX = 11f, HallRadius = 5f, HallTop = 5.6f;

		/// Another track lies this far out on the far side (m)
		private const float TrackSpacing = 4.5f;

		/// Stairs: the steepest riser, the shortest tread and the longest (a garden step, where the slope is gentle), a
		/// landing every so many risers and its length (m)
		private const float Riser = 0.17f, Tread = 0.28f, LongestTread = 0.9f, LandingLength = 1.5f;
		private const int RisersPerFlight = 12;

		/// The street's flight down the back and the paths' flights off the ends (m)
		private const float StreetFlightWidth = 6f, PathFlightWidth = 2.4f, PathFlightX = 9f;

		/// The deck's stairs: to the platform along its back, and down the far side beyond every track (both along the line,
		/// so their feet stay on the station's levelled ground)
		private const float DeckStairWidth = 2.4f, DeckStairX = 11.8f, FarStairX = -13.8f;

		// ------------------------------------------------------------------------------------------------------------
		// Station

		/// The Pad Bridge: a 92 x 16 m plinth at platform level with a 76 m platform, a 36 m round deck over the track at
		/// mid-platform carrying a 15 m landing pad, an open rotunda with planters under the deck, stairs from the deck to the
		/// platform and down the far side, two canopies, stepped stone edges, and a flight of stairs at each socket sized
		/// by the ground's fall (no forecourt: Majeric, 2026-11-15, "remove it from the design entirely"). Real lamps: four on the platform, four at the
		/// apron's edge, one in the hall and one at the far stair's foot (ten).
		private static void StationGraph(GraphBuilder b)
		{
			Seed(b);
			Param(b, "Stone", ValueKind.Color, PathStyle.Stone(null), "The province's stone, for the plinth, its courses, the stairs and the deck (PathStyle.Stone)");
			Param(b, "Tracks", ValueKind.Int, 1, "Tracks through the station: more lie on the far side, the far columns and stair moving out with them", 1, 3, true);
			Param(b, "Ground Town", ValueKind.Float, 0f, "The town's ground at the street flight's foot, over the station's levelled ground (m): sets the street's flight", -15, 15, true);
			Param(b, "Ground Ahead", ValueKind.Float, 0f, "The ground past the plinth's +z end, over the levelled ground (m): sets that end's flight", -15, 15, true);
			Param(b, "Ground Behind", ValueKind.Float, 0f, "The ground past the plinth's -z end, over the levelled ground (m): sets that end's flight", -15, 15, true);
			Param(b, "Size", ValueKind.Int, 1, "The settlement it serves: 0 a village's halt (one canopy), 1 a town's, 2 a city's or the capital's", 0, 2, true);
			Param(b, "Over Land", ValueKind.Float, 0f, "The track's height over the land's mean under the plinth (m; StationMeasures.OverLand): 0 on levelled ground, past StationMeasures.FormBand raised on stone arches", 0, 20, true);
			Param(b, "Footing", ValueKind.Float, 0f, "How far below that mean a raised station's piers and its stairs reach (m): to the lowest land under it and a dig more", 0, 30, true);
			b.Output(Join(b,
				Part(b, "Plinth", StationPlinth),
				Unless(b, "Over Land", Part(b, "Stepped Edge", StationSteppedEdge), "On the ground"),
				When(b, "Over Land", Part(b, "Raised Base", StationRaisedBase), "Raised"),
				Part(b, "Stair Flights", StationFlights),
				Part(b, "Deck", StationDeck),
				Part(b, "Columns", StationColumns),
				Part(b, "Drum Hall", StationHall),
				Part(b, "Pad", StationPad),
				Part(b, "Canopy", StationCanopies),
				Part(b, "Fittings", StationFittings),
				Part(b, "Lighting", StationLighting)), "Geometry");
		}

		/// A box of stone between two corners, walkable
		private static GraphBuilder.NodeRef StoneBlock(GraphBuilder b, Vector3 from, Vector3 to, string name)
		{
			Vector3 size = new Vector3(Mathf.Abs(to.x - from.x), Mathf.Abs(to.y - from.y), Mathf.Abs(to.z - from.z));
			GraphBuilder.NodeRef box = Paint(b, Move(b, Box(b, size), (from + to) / 2), "Stone").Label(name);
			return b.Node("Geometry/Box Collider").Set("Name", name).From(box, "Geometry", "Geometry");
		}

		/// The plinth at platform level: stone under a paved top, the cyan edge along the track
		private static GraphBuilder.NodeRef StationPlinth(GraphBuilder b)
		{
			GraphBuilder.NodeRef body = StoneBlock(b, new Vector3(PlatformEdge, PlinthFoot, -PlinthHalf), new Vector3(PlinthBack, PlatformTop - 0.05f, PlinthHalf), "Platform");
			GraphBuilder.NodeRef paving = BoxAt(b, new Vector3(PlinthBack - PlatformEdge, 0.05f - Apart, 2 * PlinthHalf), new Vector3((PlatformEdge + PlinthBack) / 2, PlatformTop - 0.025f + Apart / 2, 0), Paving).Label("Paving");
			GraphBuilder.NodeRef edge = BoxAt(b, new Vector3(0.4f, 0.03f, 2 * PlatformHalf), new Vector3(PlatformEdge + 0.2f, PlatformTop + 0.015f + Apart, 0), Accent).Label("Cyan edge");
			return Slot(b, Join(b, body, paving, edge), Plain);
		}

		/// Up to three courses of stone, 0.3 m high with 0.45 m treads, round the plinth's back and ends, open where a
		/// flight comes down: the street's in the middle of the back, the paths' at each end
		private static GraphBuilder.NodeRef StationSteppedEdge(GraphBuilder b)
		{
			List<GraphBuilder.NodeRef> blocks = new List<GraphBuilder.NodeRef>();
			float streetGap = StreetFlightWidth / 2, pathFrom = PathFlightX - PathFlightWidth / 2, pathTo = PathFlightX + PathFlightWidth / 2;
			for (int k = 1; k <= Courses; k++)
			{
				float inner = (k - 1) * CourseTread, outer = k * CourseTread, top = PlatformTop - k * CourseRise;
				// Along the back, the corners included, either side of the street's flight
				float x0 = PlinthBack + inner + Apart, x1 = PlinthBack + outer, reach = PlinthHalf + outer;
				blocks.Add(StoneBlock(b, new Vector3(x0, PlinthFoot, -reach), new Vector3(x1, top, -streetGap - Apart), $"Course {k}"));
				blocks.Add(StoneBlock(b, new Vector3(x0, PlinthFoot, streetGap + Apart), new Vector3(x1, top, reach), $"Course {k}"));
				// Across each end, either side of the path's flight
				foreach (float side in new[] { -1f, 1f })
				{
					float z0 = side * (PlinthHalf + inner + Apart), z1 = side * (PlinthHalf + outer);
					blocks.Add(StoneBlock(b, new Vector3(PlatformEdge, PlinthFoot, z0), new Vector3(pathFrom - Apart, top, z1), $"Course {k}"));
					blocks.Add(StoneBlock(b, new Vector3(pathTo + Apart, PlinthFoot, z0), new Vector3(PlinthBack + inner, top, z1), $"Course {k}"));
				}
			}
			return Slot(b, Join(b, blocks.ToArray()), Plain);
		}

		/// A flight's measures as fields: its risers' count and rise, its landings, its run and its tread. fall is the
		/// height from its top to its foot (a number, or a graph input of the ground less start); on the ground the run
		/// is at least the courses' and the graded slope's (1 in 3, 1 in 2 where that would run past 20 m), so the
		/// flight lies on the slope
		private readonly struct Flight
		{
			public readonly F Count, Rise, Landings, Run, TreadLength;

			public Flight(GraphBuilder b, object ground, float start, bool onGround)
			{
				F fall = ground is string input ? Math(b, "Subtract", input, start) : Math(b, "Add", (float)ground, 0f);
				F risers = Math(b, "Ceil", Math(b, "Divide", Math(b, "Absolute", fall), Riser));
				F slope = default;
				if (onGround)
				{
					// The land's height off the levelled ground, the slope's run to it, and enough risers that no tread is
					// longer than a garden step's
					F height = Math(b, "Absolute", Math(b, "Add", fall, start));
					F steep = Math(b, "Greater Than", Math(b, "Multiply", height, 3f), 20f);
					slope = Math(b, "Multiply Add", height, Math(b, "Subtract", 3f, steep), Courses * CourseTread);
					risers = Math(b, "Maximum", risers, Math(b, "Floor", Math(b, "Divide", slope, LongestTread)));
				}
				Count = Math(b, "Maximum", risers, 3f);
				Rise = Math(b, "Divide", fall, Count);
				Landings = Math(b, "Floor", Math(b, "Divide", Math(b, "Subtract", Count, 1f), (float)RisersPerFlight));
				F least = Math(b, "Multiply Add", Count, Tread, Math(b, "Multiply", Landings, LandingLength));
				Run = onGround ? Math(b, "Maximum", least, slope) : least;
				TreadLength = Math(b, "Divide", Math(b, "Subtract", Run, Math(b, "Multiply", Landings, LandingLength)), Count);
			}
		}

		/// A flight of stairs from origin (its top's edge) down or up along its +z turned by yaw: a stone block a step,
		/// each reaching below the step before (into the slope on the ground, a sawtooth slab in the air), a landing
		/// every twelve risers, a walkable box each
		/// floorAtFoot: the flight comes down onto a built floor, which is its last step, so that step isn't made (made,
		/// its tread lay in the floor's top: the deck stair's in the platform's)
		private static GraphBuilder.NodeRef StairFlight(GraphBuilder b, string name, object ground, float start, bool onGround, float width, Vector3 origin, float yaw, bool floorAtFoot = false)
		{
			Flight f = new Flight(b, ground, start, onGround);
			GraphBuilder.NodeRef line = b.Node("Curve/Curve Line").Set("Start", Vector3.zero).Set("End", Vector3.forward);
			GraphBuilder.NodeRef count = CityGraphs.Floor(b, floorAtFoot ? Math(b, "Subtract", f.Count, 1f) : f.Count);
			GraphBuilder.NodeRef points = b.Node("Curve/Curve to Points").Setting("Mode", "Count").From(line, "Curve", "Curve").From(count, "Integer", "Count");
			F i = Index(b);
			F landing = Math(b, "Multiply", Math(b, "Less Than", Math(b, "Modulo", Math(b, "Add", i, 1f), (float)RisersPerFlight), 0.5f),
				Math(b, "Less Than", i, Math(b, "Subtract", f.Count, 1.5f)));
			F from = Math(b, "Multiply Add", i, f.TreadLength, Math(b, "Multiply", Math(b, "Floor", Math(b, "Divide", i, (float)RisersPerFlight)), LandingLength));
			F length = Math(b, "Subtract", Math(b, "Multiply Add", landing, LandingLength, f.TreadLength), 2 * Apart);
			F top = Math(b, "Multiply", Math(b, "Add", i, 1f), f.Rise);
			F depth = Math(b, "Add", Math(b, "Absolute", f.Rise), onGround ? 1.2f : 0.25f);
			if (onGround && ground is string land)
			{
				// Each step a block down to the land, not a sawtooth on a slope it may not find (R12: the flights were sized from four
				// samples): to the lower of its foot and the land under the plinth, the footing and 1.2 m more
				F bottom = Math(b, "Subtract", Math(b, "Subtract", Math(b, "Minimum", land, Math(b, "Multiply", "Over Land", -1f)), "Footing"), 1.2f + start);
				depth = Math(b, "Maximum", depth, Math(b, "Subtract", top, bottom));
			}
			F centre = Vec(b, 0f, Math(b, "Multiply Add", depth, -0.5f, top), Math(b, "Add", Math(b, "Multiply Add", length, 0.5f, from), Apart));
			GraphBuilder.NodeRef placed = b.Node("Geometry/Set Position").From(points, "Points", "Geometry");
			centre.To(placed, "Position");
			GraphBuilder.NodeRef step = b.Node("Geometry/Box Collider").Set("Name", name).From(Paint(b, Box(b, Vector3.one), "Stone"), "Geometry", "Geometry");
			GraphBuilder.NodeRef steps = Realize(b, Instance(b, placed, "Geometry", step, Vec(b, null, null, null), Vec(b, width, depth, length)).Label(name));
			return Move(b, Join(b, steps, Handrails(b, points, f, from, length, top, width)), origin, null, new Vector3(0, yaw, 0)).Label(name);
		}

		/// A flight's handrails, cyan, 0.9 m over its treads either side: on each step a post at its front and a piece of
		/// rail from the step before's height to its own, pitched to match, each a little short of the next so the pieces
		/// stay apart. A post stands from its tread to the rail's underside there (Majeric, 2026-11-15: "railings need to
		/// connect"): where it stands the rail is still at the step before's height, so on a flight going down a post as tall
		/// as the rail over its own tread stopped a riser short of it
		private static GraphBuilder.NodeRef Handrails(GraphBuilder b, GraphBuilder.NodeRef points, Flight f, F from, F length, F top, float width)
		{
			const float height = 0.9f, inset = 0.12f;
			F pitch = Math(b, "To Degrees", Math(b, "Arctan2", f.Rise, length));
			F span = Math(b, "Subtract", Math(b, "Square Root", Math(b, "Multiply Add", length, length, Math(b, "Multiply", f.Rise, f.Rise))), 0.01f);
			// The rail's underside over the post (2 cm off its tread, 5 cm thick, 8 cm in from the step's front), at the lower of
			// the post's two faces along the flight
			F slant = Math(b, "Divide", f.Rise, length);
			F tall = Math(b, "Add", Math(b, "Subtract", height - 0.056f, f.Rise), Math(b, "Minimum", Math(b, "Multiply", slant, 0.105f), Math(b, "Multiply", slant, 0.055f)));
			List<GraphBuilder.NodeRef> sides = new List<GraphBuilder.NodeRef>();
			foreach (float side in new[] { -1f, 1f })
			{
				float x = side * (width / 2 - inset);
				GraphBuilder.NodeRef railAt = b.Node("Geometry/Set Position").From(points, "Points", "Geometry");
				Vec(b, x, Math(b, "Multiply Add", f.Rise, -0.5f, Math(b, "Add", top, height)), Math(b, "Multiply Add", length, 0.5f, from)).To(railAt, "Position");
				GraphBuilder.NodeRef rail = Paint(b, Box(b, Vector3.one), Accent);
				sides.Add(Realize(b, Instance(b, railAt, "Geometry", rail, Vec(b, Math(b, "Multiply", pitch, -1f), 0f, 0f), Vec(b, 0.06f, 0.06f, span)).Label("Rail")));
				GraphBuilder.NodeRef postAt = b.Node("Geometry/Set Position").From(points, "Points", "Geometry");
				Vec(b, x, Math(b, "Add", Math(b, "Multiply Add", tall, 0.5f, top), 0.02f), Math(b, "Add", from, 0.08f)).To(postAt, "Position");
				GraphBuilder.NodeRef post = Paint(b, Box(b, new Vector3(0.05f, 1f, 0.05f)), Accent);
				sides.Add(Realize(b, Instance(b, postAt, "Geometry", post, Vec(b, null, null, null), Vec(b, 1f, tall, 1f)).Label("Posts")));
			}
			return Join(b, sides.ToArray()).Label("Handrails");
		}

		/// The flights: the street's down the back to the town's ground, a path's off each end, the deck's to the platform
		/// and down the far side (out past every track)
		private static GraphBuilder.NodeRef StationFlights(GraphBuilder b)
		{
			GraphBuilder.NodeRef street = Part(b, "Street Flight", p => StairFlight(p, "Street Stairs", "Ground Town", PlatformTop, true, StreetFlightWidth, new Vector3(PlinthBack, PlatformTop, 0), 90f));
			GraphBuilder.NodeRef ahead = Part(b, "Path Flight Ahead", p => StairFlight(p, "Path Stairs", "Ground Ahead", PlatformTop, true, PathFlightWidth, new Vector3(PathFlightX, PlatformTop, PlinthHalf), 0f));
			GraphBuilder.NodeRef behind = Part(b, "Path Flight Behind", p => StairFlight(p, "Path Stairs", "Ground Behind", PlatformTop, true, PathFlightWidth, new Vector3(PathFlightX, PlatformTop, -PlinthHalf), 180f));
			float edgeZ = DeckEdgeZ(DeckStairX - DeckStairWidth / 2) + 0.05f;
			GraphBuilder.NodeRef toPlatform = Part(b, "Deck Stair", p => Join(p, StairFlight(p, "Deck Stairs", PlatformTop - DeckTop, DeckTop, false, DeckStairWidth, new Vector3(DeckStairX, DeckTop, edgeZ), 0f, true),
				DeckLanding(p, DeckStairX, edgeZ, 1f)));
			float farZ = DeckEdgeZ(FarStairX + DeckStairWidth / 2) + 0.05f;
			GraphBuilder.NodeRef farSide = Part(b, "Far Stair", p => Join(p, StairFlight(p, "Footbridge Stairs", -DeckTop, DeckTop, false, DeckStairWidth, new Vector3(FarStairX, DeckTop, -farZ), 180f),
				DeckLanding(p, FarStairX, farZ, -1f)));
			return Slot(b, Join(b, street, ahead, behind, toPlatform, farSide), Plain);
		}

		/// How far along the line the deck's round edge is at a distance across the line (m)
		private static float DeckEdgeZ(float x) => Mathf.Sqrt(Mathf.Max(0, DeckRadius * DeckRadius - (x - DeckX) * (x - DeckX)));

		/// Where a deck stair leaves the round deck: a landing at the deck's top from the deck's edge out to the stair's top
		/// (at z, towards side), in strips a quarter metre wide, each from just outside the circle, so each is a closed
		/// block of its own clear of the deck (a straight stair met the round edge, its top steps inside the deck)
		private static GraphBuilder.NodeRef DeckLanding(GraphBuilder b, float x, float z, float side)
		{
			List<GraphBuilder.NodeRef> strips = new List<GraphBuilder.NodeRef>();
			const float strip = 0.25f;
			for (float x0 = x - DeckStairWidth / 2; x0 < x + DeckStairWidth / 2 - 0.01f; x0 += strip)
			{
				float x1 = Mathf.Min(x0 + strip, x + DeckStairWidth / 2);
				float from = Mathf.Max(DeckEdgeZ(x0), DeckEdgeZ(x1)) + Apart;
				if (from < z - 0.02f)
				{
					strips.Add(StoneBlock(b, new Vector3(x0 + Apart, DeckUnder, side * from), new Vector3(x1 - Apart, DeckTop, side * (z - Apart)), "Deck Landing"));
				}
			}
			return strips.Count > 0 ? Join(b, strips.ToArray()).Label("Landing") : b.Node("Geometry/Join Geometry").Label("No landing");
		}

		/// The geometry when a graph input is at nothing, else empty: When's other side
		private static GraphBuilder.NodeRef Unless(GraphBuilder b, string input, GraphBuilder.NodeRef geometry, string label)
		{
			GraphBuilder.NodeRef wanted = b.Node("Utility/Compare").Setting("Operation", "Greater Than").FromInput(input, "A").Set("B", 0.5f).Label(label);
			return b.Node("Utility/Switch").Setting("Type", "Geometry").From(wanted, "Result", "Switch").From(geometry, Out(geometry), "False")
				.From(b.Node("Geometry/Join Geometry").Label("None"), "Geometry", "True").Label(label);
		}

		/// A raised station (StationMeasures.Form.Raised): no levelled ground and no cut under it, but a stone deck under the
		/// ballast and the far walk, the viaduct kit's arch bays and piers under all of it reaching into the ground, and stone
		/// parapets round its open edges. Its flights come down to the land as stepped stone (StairFlight)
		private static GraphBuilder.NodeRef StationRaisedBase(GraphBuilder b) =>
			Join(b, Part(b, "Raised Deck", RaisedDeck), Part(b, "Arcade", RaisedArcade), Part(b, "Plinth Parapets", PlinthParapets), Part(b, "Walk Parapets", WalkParapets));

		/// How far out the far side stands for the tracks beyond the first (a field)
		private static F Outward(GraphBuilder b) => Vec(b, Math(b, "Multiply", Math(b, "Subtract", "Tracks", 1f), -TrackSpacing), 0f, 0f);

		/// The deck under the track (as wide as the tracks) and the far walk at the track's level, out to RaisedFar, from the
		/// arches' top up; the plinth stands on the same underside
		private static GraphBuilder.NodeRef RaisedDeck(GraphBuilder b)
		{
			GraphBuilder.NodeRef bed = StoneBlock(b, new Vector3(-1f, RaisedUnder, -PlinthHalf), new Vector3(0f, RaisedTop, PlinthHalf), "Station Deck");
			F wide = Vec(b, Math(b, "Multiply Add", "Tracks", TrackSpacing, -Apart), 1f, 1f);
			GraphBuilder.NodeRef under = Place(b, bed, new Vector3(PlatformEdge - Apart, 0, 0), null, wide).Label("Under the tracks");
			GraphBuilder.NodeRef walk = StoneBlock(b, new Vector3(RaisedFar, RaisedUnder, -PlinthHalf), new Vector3(PlatformEdge - TrackSpacing - 2 * Apart, 0f, PlinthHalf), "Far Walk");
			return Slot(b, Join(b, under, Place(b, walk, Outward(b)).Label("Far walk")), Plain);
		}

		/// The arcade: a pier at each end and between every bay, BayPitch apart, and the arch bays between them, each stretched
		/// across the whole deck (RaisedFar to the plinth's back, and the far side's tracks) as a vault; the piers down to the
		/// footing, the arches squashed to spring a little over the land's mean, never flatter than FlattestBay
		private static GraphBuilder.NodeRef RaisedArcade(GraphBuilder b) => Join(b, Part(b, "Piers", ArcadePiers), Part(b, "Arches", ArcadeArches));

		/// How wide across the arcade's parts are stretched (the kit's width to the deck's: a field of the tracks), and where its
		/// middle stands across the line
		private static F ArcadeAcross(GraphBuilder b, out F centre)
		{
			F tracks = Math(b, "Multiply", Math(b, "Subtract", "Tracks", 1f), TrackSpacing);
			centre = Vec(b, Math(b, "Multiply Add", tracks, -0.5f, (PlinthBack + RaisedFar) / 2), 0f, 0f);
			return Math(b, "Divide", Math(b, "Add", tracks, PlinthBack - RaisedFar), ViaductKit.Width);
		}

		/// A part of the viaduct kit stretched across the arcade at count points along the line from -half to half, hanging from the
		/// deck's underside
		private static GraphBuilder.NodeRef ArcadeRow(GraphBuilder b, ViaductKit.Part part, int count, float half, F up, float along, string label)
		{
			F across = ArcadeAcross(b, out F centre);
			GraphBuilder.NodeRef line = b.Node("Curve/Curve Line").Set("Start", new Vector3(0, RaisedUnder - Apart, -half)).Set("End", new Vector3(0, RaisedUnder - Apart, half));
			GraphBuilder.NodeRef spots = b.Node("Curve/Curve to Points").Setting("Mode", "Count").Set("Count", count).From(line, "Curve", "Curve");
			GraphBuilder.NodeRef kit = b.Node("World/Rail Viaduct").Setting("Part", part.ToString()).FromInput("Stone", "Stone").Label(label);
			GraphBuilder.NodeRef row = Realize(b, Instance(b, spots, "Points", kit, Vec(b, null, null, null), Vec(b, across, up, along)).Label(label + "s"));
			return Slot(b, Place(b, row, centre).Label("Under the deck"), Plain);
		}

		/// A pier at each end and between every bay, BayPitch apart, down to the footing
		private static GraphBuilder.NodeRef ArcadePiers(GraphBuilder b) =>
			ArcadeRow(b, ViaductKit.Part.Pier, ArchBays + 1, ArchBays * BayPitch / 2, Math(b, "Add", Math(b, "Add", "Over Land", "Footing"), RaisedUnder), 1f, "Pier");

		/// The arch bays between the piers, squashed to spring a little over the land's mean, never flatter than FlattestBay
		private static GraphBuilder.NodeRef ArcadeArches(GraphBuilder b)
		{
			F up = Math(b, "Minimum", Math(b, "Maximum", Math(b, "Divide", Math(b, "Add", "Over Land", RaisedUnder - 0.3f), ViaductKit.UnitHeight), FlattestBay), 1f);
			return ArcadeRow(b, ViaductKit.Part.ArchBay, ArchBays, (ArchBays - 1) * BayPitch / 2, up, (BayPitch - ViaductKit.PierThick - 2 * Apart) / ViaductKit.UnitClear, "Arch bay");
		}

		/// Stone parapets round the raised plinth's back and ends, open where its flights leave (the street's in the middle of the
		/// back, the paths' at each end)
		private static GraphBuilder.NodeRef PlinthParapets(GraphBuilder b)
		{
			float bottom = PlatformTop + Apart, top = PlatformTop + ParapetHeight, back = PlinthBack - ParapetThick, end = PlinthHalf - ParapetThick;
			float street = StreetFlightWidth / 2 + Apart, pathFrom = PathFlightX - PathFlightWidth / 2 - Apart, pathTo = PathFlightX + PathFlightWidth / 2 + Apart;
			List<GraphBuilder.NodeRef> walls = new List<GraphBuilder.NodeRef>
			{
				StoneBlock(b, new Vector3(back, bottom, -PlinthHalf), new Vector3(PlinthBack, top, -street), "Parapet"),
				StoneBlock(b, new Vector3(back, bottom, street), new Vector3(PlinthBack, top, PlinthHalf), "Parapet"),
			};
			foreach (float side in new[] { -1f, 1f })
			{
				walls.Add(StoneBlock(b, new Vector3(PlatformEdge, bottom, side * end), new Vector3(pathFrom, top, side * PlinthHalf), "Parapet"));
				walls.Add(StoneBlock(b, new Vector3(pathTo, bottom, side * end), new Vector3(back - Apart, top, side * PlinthHalf), "Parapet"));
			}
			return Slot(b, Join(b, walls.ToArray()), Plain);
		}

		/// Stone parapets along the far walk's outer edge and across its ends (moving out with the tracks)
		private static GraphBuilder.NodeRef WalkParapets(GraphBuilder b)
		{
			float top = ParapetHeight, inner = PlatformEdge - TrackSpacing - 2 * Apart, end = PlinthHalf - ParapetThick;
			GraphBuilder.NodeRef walls = Join(b,
				StoneBlock(b, new Vector3(RaisedFar, Apart, -PlinthHalf), new Vector3(RaisedFar + ParapetThick, top, PlinthHalf), "Parapet"),
				StoneBlock(b, new Vector3(RaisedFar + ParapetThick + Apart, Apart, -PlinthHalf), new Vector3(inner, top, -end), "Parapet"),
				StoneBlock(b, new Vector3(RaisedFar + ParapetThick + Apart, Apart, end), new Vector3(inner, top, PlinthHalf), "Parapet"));
			return Slot(b, Place(b, walls, Outward(b)).Label("Far walk parapets"), Plain);
		}

		/// The deck: a 36 m disc of stone 0.8 m deep, its top 6.8 m over the line, round (a 48-sided collider), its handrail
		/// open where its two stairs arrive (Majeric, 2026-11-15: "There needs to be a gap where the landing pad meets the
		/// railing"; it was a whole ring, across the head of both stairs)
		private static GraphBuilder.NodeRef StationDeck(GraphBuilder b)
		{
			float depth = DeckTop - DeckUnder;
			GraphBuilder.NodeRef disc = Paint(b, Move(b, Cyl(b, 48, DeckRadius, depth), new Vector3(DeckX, (DeckTop + DeckUnder) / 2, 0)), "Stone").Label("Deck");
			GraphBuilder.NodeRef solid = b.Node("Geometry/Delete Geometry").Setting("Domain", "Point").Set("Selection", true)
				.From(b.Node("Geometry/Cylinder Collider").Set("Name", "Pad Deck").Set("Sides", 32).Set("Fit Bounds", false).Set("Radius", DeckRadius).Set("Height", depth)
					.From(Move(b, Box(b, new Vector3(2 * DeckRadius, depth, 2 * DeckRadius)), new Vector3(DeckX, (DeckTop + DeckUnder) / 2, 0)), "Geometry", "Geometry"), "Geometry", "Geometry").Label("Deck collider");
			const float half = DeckStairWidth / 2, clear = 0.3f;
			float open = DeckBearing(DeckStairX - half, 1f) - clear, shut = DeckBearing(DeckStairX + half, 1f) + clear;
			float farOpen = DeckBearing(FarStairX + half, -1f) - clear, farShut = DeckBearing(FarStairX - half, -1f) + clear;
			GraphBuilder.NodeRef rail = Paint(b, Join(b, DeckRail(b, shut, farOpen), DeckRail(b, farShut, open + 360f)), Accent).Label("Handrail");
			return Slot(b, Join(b, disc, solid, rail), Plain);
		}

		/// The bearing round the deck's centre (degrees from +z towards +x) of its edge at x across the line, on its +z side
		/// (side 1) or its -z (-1)
		private static float DeckBearing(float x, float side)
		{
			float a = Mathf.Asin(Mathf.Clamp((x - DeckX) / DeckRadius, -1f, 1f)) * Mathf.Rad2Deg;
			return side > 0 ? a : 180f - a;
		}

		/// The deck's handrail between two bearings: a 0.1 x 1.1 m section swept along a chord every 7.5 degrees or so, its
		/// ends closed
		private static GraphBuilder.NodeRef DeckRail(GraphBuilder b, float from, float to)
		{
			const float radius = DeckRadius - 0.07f;
			int pieces = Mathf.Max(1, Mathf.RoundToInt((to - from) / 7.5f));
			string[] points = new string[pieces + 1];
			for (int k = 0; k <= pieces; k++)
			{
				float a = Mathf.Lerp(from, to, k / (float)pieces) * Mathf.Deg2Rad;
				points[k] = Fmt(DeckX + radius * Mathf.Sin(a), DeckTop + Apart, radius * Mathf.Cos(a));
			}
			GraphBuilder.NodeRef arc = b.Node("Curve/Curve From Points").Set("Points", string.Join("; ", points));
			return Sweep(b, arc, Rect(b, -0.05f, 0.05f, 0f, 1.1f - Apart));
		}

		/// A ring (a closed rectangle turned about y), centred over the deck
		private static GraphBuilder.NodeRef Revolve(GraphBuilder b, float inner, float outer, float bottom, float top, int segments)
		{
			GraphBuilder.NodeRef profile = b.Node("Curve/Curve From Points").Setting("Cyclic", true)
				.Set("Points", string.Join("; ", new[] { Fmt(inner, bottom, 0), Fmt(outer, bottom, 0), Fmt(outer, top, 0), Fmt(inner, top, 0) }));
			return Move(b, b.Node("Mesh/Revolve").Setting("Axis", "Y").Set("Segments", segments).From(profile, "Curve", "Profile"), new Vector3(DeckX, 0, 0));
		}

		/// Four round stone columns under the deck, clear of the structure gauge: two on the plinth, two on the far side
		/// past every track
		private static GraphBuilder.NodeRef StationColumns(GraphBuilder b)
		{
			GraphBuilder.NodeRef Column(float x, float z, float foot) =>
				b.Node("Geometry/Box Collider").Set("Name", "Column").From(Paint(b, Move(b, Cyl(b, 12, 0.6f, DeckUnder - foot - 2 * Apart), new Vector3(x, (DeckUnder + foot) / 2, z)), "Stone"), "Geometry", "Geometry");
			GraphBuilder.NodeRef near = Join(b, Column(10f, 9f, PlatformTop), Column(10f, -9f, PlatformTop));
			GraphBuilder.NodeRef far = Join(b, Column(-5f, 7f, 0f), Column(-5f, -7f, 0f));
			F outward = Vec(b, Math(b, "Multiply", Math(b, "Subtract", "Tracks", 1f), -TrackSpacing), 0f, 0f);
			return Slot(b, Join(b, near, Place(b, far, outward).Label("Far columns")), Plain);
		}

		/// The rotunda under the deck: a white roof on eight slim posts over a paved round, open all round and walked straight
		/// through (Majeric, 2026-11-21, of the glass drum hall that stood here with no door: "I can't walk through this. It blocks
		/// my way"; then "Add plants into that rotunda"). Three round stone planters with shrubs stand at each side, off the way
		/// through along the platform, and only they collide
		private static GraphBuilder.NodeRef StationHall(GraphBuilder b)
		{
			float foot = PlatformTop + 0.04f, top = HallTop - 0.2f;
			GraphBuilder.NodeRef paving = Paint(b, Move(b, Cyl(b, 16, HallRadius, 0.04f - Apart), new Vector3(HallX, PlatformTop + 0.02f + Apart, 0)), White).Label("Paving");
			GraphBuilder.NodeRef roof = Paint(b, Move(b, Cyl(b, 16, HallRadius + 0.3f, 0.2f - Apart), new Vector3(HallX, HallTop - 0.1f, 0)), White).Label("Roof");
			List<GraphBuilder.NodeRef> posts = new List<GraphBuilder.NodeRef>();
			for (int k = 0; k < 8; k++)
			{
				float a = (k + 0.5f) * 45f;
				Vector3 at = new Vector3(HallX, (foot + top) / 2, 0) + Quaternion.Euler(0, a, 0) * new Vector3(0, 0, HallRadius - 0.05f);
				posts.Add(Paint(b, Move(b, Box(b, new Vector3(0.12f, top - foot - 2 * Apart, 0.12f)), at, null, new Vector3(0, a, 0)), White));
			}
			return Join(b, Slot(b, Join(b, paving, roof, Join(b, posts.ToArray()).Label("Posts")), Plain), Part(b, "Rotunda Planters", RotundaPlanters));
		}

		/// The rotunda's planters: a stone tub 1.6 m across and a shrub in it, three each side of the way through, each a round collider
		private static GraphBuilder.NodeRef RotundaPlanters(GraphBuilder b)
		{
			const float TubRadius = 0.8f, TubHeight = 0.5f, Ring = 3.7f;
			List<GraphBuilder.NodeRef> tubs = new List<GraphBuilder.NodeRef>();
			List<GraphBuilder.NodeRef> shrubs = new List<GraphBuilder.NodeRef>();
			List<GraphBuilder.NodeRef> solids = new List<GraphBuilder.NodeRef>();
			foreach (float a in new[] { 45f, 90f, 135f, 225f, 270f, 315f })
			{
				Vector3 at = new Vector3(HallX, PlatformTop, 0) + Quaternion.Euler(0, a, 0) * new Vector3(0, 0, Ring);
				tubs.Add(Move(b, Cyl(b, 12, TubRadius, TubHeight - Apart), at + new Vector3(0, TubHeight / 2 + Apart, 0)));
				shrubs.Add(Move(b, Ico(b, 1f, 1), at + new Vector3(0, TubHeight + 0.4f, 0), new Vector3(0.72f, 0.62f, 0.72f)));
				solids.Add(b.Node("Geometry/Delete Geometry").Setting("Domain", "Point").Set("Selection", true)
					.From(b.Node("Geometry/Cylinder Collider").Set("Name", "Rotunda Planter").Set("Sides", 8).Set("Fit Bounds", true)
						.From(Move(b, Box(b, new Vector3(2 * TubRadius, TubHeight, 2 * TubRadius)), at + new Vector3(0, TubHeight / 2, 0)), "Geometry", "Geometry"), "Geometry", "Geometry"));
			}
			return Join(b, Slot(b, Join(b, Paint(b, Join(b, tubs.ToArray()), "Stone").Label("Tubs"), Join(b, solids.ToArray()).Label("Colliders")), Plain),
				Slot(b, Paint(b, Join(b, shrubs.ToArray()), Hedge), Dappled).Label("Shrubs"));
		}

		/// The landing pad on the deck, as the Landing Pad kit draws one (LandmarkGraphs.LandingPad, LandingPads.Radius and
		/// Top): a 15 m disc 0.3 m proud, grey with white markings (a centre disc, a ring, four dashes, one along +z),
		/// inside the 3 m apron of the deck's own top, with a round collider
		private static GraphBuilder.NodeRef StationPad(GraphBuilder b)
		{
			float top = DeckTop + PadProud;
			GraphBuilder.NodeRef disc = Paint(b, Move(b, Cyl(b, 48, PadRadius, PadProud - Apart), new Vector3(DeckX, DeckTop + PadProud / 2 + Apart / 2, 0)), Floor).Label("Pad");
			GraphBuilder.NodeRef centre = Paint(b, Move(b, Cyl(b, 24, 1.5f, 0.02f), new Vector3(DeckX, top + 0.01f + Apart, 0)), LandmarkGraphs.PadWhite).Label("Centre");
			GraphBuilder.NodeRef ring = Paint(b, Revolve(b, 11f, 12f, top + Apart, top + 0.02f, 48), LandmarkGraphs.PadWhite).Label("Ring");
			List<GraphBuilder.NodeRef> dashes = new List<GraphBuilder.NodeRef>();
			foreach (int a in new[] { 0, 90, 180, 270 })
			{
				Vector3 d = Quaternion.Euler(0, a, 0) * Vector3.forward;
				dashes.Add(Paint(b, Move(b, Box(b, new Vector3(0.9f, 0.02f, 4.3f)), new Vector3(DeckX, top + 0.01f + Apart, 0) + d * 7.35f, null, new Vector3(0, a, 0)), LandmarkGraphs.PadWhite));
			}
			GraphBuilder.NodeRef solid = b.Node("Geometry/Delete Geometry").Setting("Domain", "Point").Set("Selection", true)
				.From(b.Node("Geometry/Cylinder Collider").Set("Name", "Landing Pad").Set("Sides", 32).Set("Fit Bounds", false).Set("Radius", PadRadius).Set("Height", PadProud)
					.From(Move(b, Box(b, new Vector3(2 * PadRadius, PadProud, 2 * PadRadius)), new Vector3(DeckX, DeckTop + PadProud / 2, 0)), "Geometry", "Geometry"), "Geometry", "Geometry").Label("Pad collider");
			return Slot(b, Join(b, disc, centre, ring, Join(b, dashes.ToArray()).Label("Dashes"), solid), Plain);
		}

		/// Two canopies over the platform either side of the deck, as before: a white frame tilted up towards the back,
		/// solar panels on it, a planted strip along its high edge, slim white posts
		private static GraphBuilder.NodeRef StationCanopies(GraphBuilder b)
		{
			const float length = 16f, middle = 28f;
			GraphBuilder.NodeRef frame = BoxAt(b, new Vector3(6.6f, 0.15f, length), Vector3.zero, Concrete).Label("Frame");
			GraphBuilder.NodeRef panel = BoxAt(b, new Vector3(5.2f, 0.05f, 6f), new Vector3(-0.4f, 0.1f, 0), Solar).Label("Solar panel");
			GraphBuilder.NodeRef panels = Row(b, panel, 2, new Vector3(0, 0, -4.5f), new Vector3(0, 0, 4.5f), "Solar panels");
			// (2 cm short of the frame at each end: as long as it, their end faces lay in one another)
			GraphBuilder.NodeRef planting = Slot(b, BoxAt(b, new Vector3(0.9f, 0.28f, length - 0.04f), new Vector3(2.65f, 0.2f, 0), Grass), Dappled).Label("Planted edge");
			GraphBuilder.NodeRef canopy = Move(b, Join(b, Slot(b, Join(b, frame, panels), Plain), planting), new Vector3(5.2f, PlatformTop + 4.15f, 0), null, new Vector3(0, 0, 7f));
			GraphBuilder.NodeRef post = Paint(b, Cyl(b, 8, 0.11f, 4.4f), Concrete).Label("Post");
			GraphBuilder.NodeRef posts = Slot(b, Row(b, post, 3, new Vector3(7.9f, PlatformTop + 2.2f, -7f), new Vector3(7.9f, PlatformTop + 2.2f, 7f), "Posts"), Plain);
			GraphBuilder.NodeRef one = Join(b, canopy, posts).Label("Canopy");
			return Join(b, Move(b, one, new Vector3(0, 0, middle)), When(b, "Size", Move(b, one, new Vector3(0, 0, -middle)), "From a town up"));
		}

		/// Benches and planters under the canopies, planters along the plinth's back, a cyan sign at each end
		private static GraphBuilder.NodeRef StationFittings(GraphBuilder b)
		{
			GraphBuilder.NodeRef bench = Join(b,
				BoxAt(b, new Vector3(0.5f, 0.06f, 1.8f), new Vector3(0, 0.45f, 0), Wood).Label("Seat"),
				BoxAt(b, new Vector3(0.06f, 0.45f, 1.8f), new Vector3(0.22f, 0.75f, 0), Wood).Label("Back"),
				BoxAt(b, new Vector3(0.4f, 0.45f, 0.06f), new Vector3(0, 0.225f, 0.8f), Dark).Label("Leg"),
				BoxAt(b, new Vector3(0.4f, 0.45f, 0.06f), new Vector3(0, 0.225f, -0.8f), Dark).Label("Leg"));
			GraphBuilder.NodeRef benches = Join(b, Row(b, bench, 2, new Vector3(6.9f, PlatformTop, 22f), new Vector3(6.9f, PlatformTop, 34f), "Benches"),
				When(b, "Size", Row(b, bench, 2, new Vector3(6.9f, PlatformTop, -34f), new Vector3(6.9f, PlatformTop, -22f), "Benches"), "From a town up"));
			GraphBuilder.NodeRef planter = Join(b, Paint(b, Move(b, Box(b, new Vector3(1.2f, 0.5f, 3f)), new Vector3(0, 0.25f, 0)), "Stone").Label("Box"),
				Slot(b, Paint(b, Move(b, Ico(b, 1f, 1), new Vector3(0, 0.85f, 0), new Vector3(0.65f, 0.6f, 1.3f)), Hedge), Dappled).Label("Shrub"));
			GraphBuilder.NodeRef planters = Join(b, Row(b, planter, 4, new Vector3(14.8f, PlatformTop, 20f), new Vector3(14.8f, PlatformTop, 42f), "Planters"),
				Row(b, planter, 4, new Vector3(14.8f, PlatformTop, -42f), new Vector3(14.8f, PlatformTop, -20f), "Planters"));
			// The board is 1 cm proud of its post each side: as thick as the post, its faces lay in the post's
			GraphBuilder.NodeRef sign = Join(b, BoxAt(b, new Vector3(0.1f, 2.6f, 0.1f), Vector3.zero, Concrete), BoxAt(b, new Vector3(0.12f, 0.7f, 1.1f), new Vector3(0, 1.1f, 0), Accent).Label("Transit sign"));
			GraphBuilder.NodeRef signs = Row(b, sign, 2, new Vector3(3.0f, PlatformTop + 1.3f, -36.5f), new Vector3(3.0f, PlatformTop + 1.3f, 36.5f), "Signs");
			return Join(b, Slot(b, Join(b, benches, signs), Plain), planters);
		}

		/// Real lamps, ten: a warm strip and two lamps under each canopy, a bollard lamp at each of the apron's four
		/// quarters (out of the approach along the line), one in the hall, one at the far stair's foot. Bollards stand
		/// at eight points round the apron's edge; every other one is lit
		private static GraphBuilder.NodeRef StationLighting(GraphBuilder b)
		{
			List<GraphBuilder.NodeRef> parts = new List<GraphBuilder.NodeRef>();
			foreach (float middle in new[] { -28f, 28f })
			{
				List<GraphBuilder.NodeRef> canopy = new List<GraphBuilder.NodeRef>
				{
					Slot(b, BoxAt(b, new Vector3(0.2f, 0.05f, 14f), new Vector3(4.3f, PlatformTop + 3.9f, middle), LampWhite), LampSlot).Label("Light strip"),
				};
				foreach (float dz in new[] { -4f, 4f })
				{
					canopy.Add(Lamp(b, new Vector3(4.5f, PlatformTop + 3.4f, middle + dz), 16f, 1.2f, LampWhite, "Platform lamp"));
				}
				// (a village's halt has the one canopy, at +z)
				parts.Add(middle > 0 ? Join(b, canopy.ToArray()) : When(b, "Size", Join(b, canopy.ToArray()), "From a town up"));
			}

			float apron = DeckRadius - 0.6f;
			for (int k = 0; k < 8; k++)
			{
				float a = (k + 0.5f) * 45f * Mathf.Deg2Rad;
				Vector3 at = new Vector3(DeckX + apron * Mathf.Sin(a), DeckTop, apron * Mathf.Cos(a));
				parts.Add(Join(b, BoxAt(b, new Vector3(0.22f, 0.8f, 0.22f), at + new Vector3(0, 0.4f + Apart, 0), White),
					Slot(b, BoxAt(b, new Vector3(0.18f, 0.12f, 0.18f), at + new Vector3(0, 0.86f + 2 * Apart, 0), LampWhite), LampSlot)).Label("Bollard"));
				if (k % 2 == 0)
				{
					parts.Add(Lamp(b, at + new Vector3(0, 1.1f, 0), 12f, 1.6f, LandmarkGraphs.PadLight, "Apron lamp"));
				}
			}
			parts.Add(Lamp(b, new Vector3(HallX, HallTop - 0.6f, 0), 9f, 1f, LampWhite, "Hall lamp"));
			parts.Add(Lamp(b, new Vector3(FarStairX, 2.5f, -22f), 10f, 1f, LampWhite, "Far stair lamp"));
			return Join(b, parts.ToArray());
		}

		private static GraphBuilder.NodeRef Lamp(GraphBuilder b, Vector3 at, float range, float intensity, Color colour, string name) =>
			b.Node("Geometry/Point Light").Setting("Mode", "Single").Set("Position", at).Set("Range", range).Set("Intensity", intensity).Set("Color", colour).Label(name);

		// ------------------------------------------------------------------------------------------------------------
		// Train

		/// A three-car passenger train, static for now: white bodies, blue glass, a cyan transit stripe, a pantograph on
		/// the middle car. Centred on the origin, nose to +z at the front, wheels on rails 0.33 m up.
		private static void TrainGraph(GraphBuilder b)
		{
			Seed(b);
			GraphBuilder.NodeRef car = Part(b, "Car", p => Join(p, Part(p, "Body", CarBody), Part(p, "Glazing", CarGlazing), Part(p, "Running Gear", CarRunningGear)));
			GraphBuilder.NodeRef nose = Part(b, "Cab Nose", CarNose);
			GraphBuilder.NodeRef gangway = Slot(b, BoxAt(b, new Vector3(2.5f, 2.7f, CarPitch - CarLength), new Vector3(0, 2.05f, 0), Dark), Plain).Label("Gangway");
			GraphBuilder.NodeRef pantograph = Part(b, "Pantograph", CarPantograph);
			b.Output(Join(b,
				Move(b, car, new Vector3(0, 0, CarPitch)), Move(b, car, Vector3.zero), Move(b, car, new Vector3(0, 0, -CarPitch)),
				Move(b, nose, new Vector3(0, 0, CarPitch + CarLength / 2)), Move(b, nose, new Vector3(0, 0, -CarPitch - CarLength / 2), null, new Vector3(0, 180, 0)),
				Move(b, gangway, new Vector3(0, 0, CarPitch / 2)), Move(b, gangway, new Vector3(0, 0, -CarPitch / 2)), Move(b, pantograph, Vector3.zero)), "Geometry");
		}

		/// The shell: an eight-sided section swept the car's length, with the cyan stripe along each side
		private static GraphBuilder.NodeRef CarBody(GraphBuilder b)
		{
			GraphBuilder.NodeRef line = b.Node("Curve/Curve Line").Set("Start", new Vector3(0, 0, -CarLength / 2)).Set("End", new Vector3(0, 0, CarLength / 2));
			GraphBuilder.NodeRef shell = Paint(b, Sweep(b, line, Poly(b, -1.4f, 0.7f, 1.4f, 0.7f, 1.45f, 1f, 1.45f, 3f, 1.15f, 3.55f, -1.15f, 3.55f, -1.45f, 3f, -1.45f, 1f)), White).Label("Shell");
			GraphBuilder.NodeRef stripe = Pair(b, new Vector3(0.03f, 0.2f, CarLength - 0.4f), new Vector3(1.455f, 1.2f, 0), Accent).Label("Cyan stripe");
			GraphBuilder.NodeRef roof = BoxAt(b, new Vector3(1.6f, 0.3f, 5f), new Vector3(0, 3.65f, 0), Concrete).Label("Roof unit");
			return Slot(b, Join(b, shell, stripe, roof), Plain);
		}

		/// Six windows and two doors a side, in blue glass
		private static GraphBuilder.NodeRef CarGlazing(GraphBuilder b)
		{
			GraphBuilder.NodeRef window = Pair(b, new Vector3(0.06f, 1.0f, 2.1f), new Vector3(1.46f, 2.25f, 0), Glass).Label("Window");
			GraphBuilder.NodeRef door = Pair(b, new Vector3(0.07f, 2.1f, 1.2f), new Vector3(1.46f, 1.95f, 0), DoorGlass).Label("Door");
			GraphBuilder.NodeRef windows = Row(b, window, 6, new Vector3(0, 0, -8.2f), new Vector3(0, 0, 8.2f), "Windows");
			GraphBuilder.NodeRef doors = Row(b, door, 2, new Vector3(0, 0, -3.28f), new Vector3(0, 0, 3.28f), "Doors");
			return Slot(b, Join(b, windows, doors), Plain);
		}

		/// A bogie at each end of the car, on the rails
		private static GraphBuilder.NodeRef CarRunningGear(GraphBuilder b)
		{
			GraphBuilder.NodeRef bogie = Join(b, BoxAt(b, new Vector3(2.2f, 0.4f, 3f), new Vector3(0, 0.55f, 0), Dark).Label("Frame"),
				Pair(b, new Vector3(0.12f, 0.64f, 1.9f), new Vector3(0.72f, 0.65f, 0), Steel).Label("Wheels"));
			return Slot(b, Row(b, bogie, 2, new Vector3(0, 0, -6.5f), new Vector3(0, 0, 6.5f), "Bogies"), Plain);
		}

		/// The streamlined cab at the front of a car: a tapering nose and a dark windscreen. At the car's end, nose to +z.
		private static GraphBuilder.NodeRef CarNose(GraphBuilder b)
		{
			GraphBuilder.NodeRef cone = Frustum(b, 8, 1f, 0.5f, 2.6f);
			GraphBuilder.NodeRef nose = Paint(b, Move(b, cone, new Vector3(0, 2.12f, 1.3f), new Vector3(1.45f, 1f, 1.4f), new Vector3(90, 0, 0)), White).Label("Nose");
			GraphBuilder.NodeRef screen = BoxAt(b, new Vector3(1.9f, 0.85f, 0.06f), new Vector3(0, 2.75f, 1.32f), DoorGlass).Label("Windscreen");
			GraphBuilder.NodeRef lamps = Slot(b, Pair(b, new Vector3(0.3f, 0.12f, 0.06f), new Vector3(0.7f, 1.35f, 2.62f), LampWhite), LampSlot).Label("Headlights");
			return Join(b, Slot(b, Join(b, nose, screen), Plain), lamps);
		}

		/// The pantograph on the middle car: a base, one arm and a collector bar that meets the wire
		private static GraphBuilder.NodeRef CarPantograph(GraphBuilder b)
		{
			GraphBuilder.NodeRef parts = Join(b, BoxAt(b, new Vector3(1.4f, 0.12f, 0.9f), new Vector3(0, 3.85f, 0), Dark).Label("Base"),
				Paint(b, Move(b, Box(b, new Vector3(0.08f, 0.08f, 1.9f)), new Vector3(0, 4.55f, 0), null, new Vector3(-45f, 0, 0)), Dark).Label("Arm"),
				BoxAt(b, new Vector3(1.9f, 0.05f, 0.14f), new Vector3(0, 5.2f, 0), Dark).Label("Collector"));
			return Slot(b, parts, Plain);
		}

		// ------------------------------------------------------------------------------------------------------------
		// Demo

		private static readonly string[] DemoStops = { "Station Ends At", "Track Ends At", "Viaduct Ends At", "Cutting Ends At", "Bore Ends At", "Coast Ends At", "Tunnel Ends At" };
		public static readonly float[] DemoStopLengths = { 110, 270, 400, 430, 600, 690, 900 };

		/// One line through every part in order, cut by the distances along it where each stretch ends: station, open
		/// track, viaduct, track to the hill, the mountain bore (a portal at each end), track to the coast, the shore
		/// portal and the glass tunnel under the sea. The station has its train standing in it.
		private static void DemoGraph(GraphBuilder b)
		{
			Param(b, "Curve", ValueKind.Geometry, null, "The line to lay the kit along (a default one when none)");
			for (int i = 0; i < DemoStops.Length; i++)
			{
				Param(b, DemoStops[i], ValueKind.Float, DemoStopLengths[i], "How far along the line this stretch ends (m)", 0, 5000, true);
			}
			Param(b, "Seed", ValueKind.Int, 1, "Makes a different one", 0, 100, true);
			b.Output(Join(b, Part(b, "Open Track", DemoOpenTrack), Part(b, "Viaduct and Bore", DemoViaductAndBore), Part(b, "Tunnel", DemoGlassTunnel), Part(b, "Station", DemoStation),
				Part(b, "Portals", DemoPortals)), "Geometry");
		}

		/// The stretch between two ends along the demo's line
		private static GraphBuilder.NodeRef Stretch(GraphBuilder b, int from, int to)
		{
			GraphBuilder.NodeRef curve = CurveIn(b, DefaultArc(b, 400, 40));
			GraphBuilder.NodeRef trim = b.Node("Curve/Trim Curve").Setting("Mode", "Length").From(curve, Out(curve), "Curve").FromInput(DemoStops[to], "End");
			if (from >= 0)
			{
				// (Apart past the last stretch's end, whose track's end it would otherwise share edges with)
				F start = Math(b, "Add", DemoStops[from], Apart);
				trim.From(start.Node, start.Port, "Start");
			}
			return trim.Label($"To {DemoStops[to]}");
		}

		private static GraphBuilder.NodeRef OfStretch(GraphBuilder b, string graph, int from, int to, System.Action<GraphBuilder.NodeRef> set = null)
		{
			GraphBuilder.NodeRef group = Group(b, _made[graph], graph.Replace("Rail ", "")).From(Stretch(b, from, to), "Curve", "Curve");
			set?.Invoke(group);
			return group;
		}

		private static GraphBuilder.NodeRef DemoOpenTrack(GraphBuilder b) =>
			Join(b, OfStretch(b, "Rail Track", -1, 0), OfStretch(b, "Rail Track", 0, 1), OfStretch(b, "Rail Track", 2, 3), OfStretch(b, "Rail Track", 4, 5));

		private static GraphBuilder.NodeRef DemoViaductAndBore(GraphBuilder b) => Join(b, OfStretch(b, "Rail Viaduct", 1, 2), OfStretch(b, "Rail Bore", 3, 4));

		private static GraphBuilder.NodeRef DemoGlassTunnel(GraphBuilder b) => OfStretch(b, "Rail Glass Tunnel", 5, 6);

		/// A graph placed at a distance along the line, turned along it (plus a turn of its own)
		private static GraphBuilder.NodeRef AtLength(GraphBuilder b, GraphBuilder.NodeRef thing, object length, float turn = 0)
		{
			GraphBuilder.NodeRef curve = CurveIn(b, DefaultArc(b, 400, 40));
			GraphBuilder.NodeRef sample = b.Node("Curve/Sample Curve").Setting("Mode", "Length").From(curve, Out(curve), "Curves");
			if (length is string input)
			{
				sample.FromInput(input, "Length");
			}
			else
			{
				((F)length).To(sample, "Length");
			}

			GraphBuilder.NodeRef heading = b.Node("Utility/Separate XYZ").From(sample, "Tangent", "Vector");
			F yaw = Math(b, "To Degrees", Math(b, "Arctan2", new F(heading, "X"), new F(heading, "Z")));
			F turned = turn == 0 ? yaw : Math(b, "Add", yaw, turn);
			return b.Node("Geometry/Transform").From(thing, Out(thing), "Geometry").From(sample, "Position", "Translation").From(Vec(b, 0f, turned, 0f).Node, "Vector", "Rotation");
		}

		/// The station at the middle of the first stretch, with the train standing in it
		private static GraphBuilder.NodeRef DemoStation(GraphBuilder b)
		{
			GraphBuilder.NodeRef station = Group(b, _made["Rail Station"], "Station");
			GraphBuilder.NodeRef train = Group(b, _made["Rail Train"], "Train");
			return AtLength(b, Join(b, station, train), Math(b, "Multiply", DemoStops[0], 0.5f));
		}

		/// The mountain portal at each end of the bore, and the shore portal where the glass tunnel begins
		private static GraphBuilder.NodeRef DemoPortals(GraphBuilder b)
		{
			GraphBuilder.NodeRef mountain = Group(b, _made["Rail Mountain Portal"], "Mountain Portal");
			GraphBuilder.NodeRef shore = Group(b, _made["Rail Shore Portal"], "Shore Portal");
			return Join(b, AtLength(b, mountain, DemoStops[3]), AtLength(b, mountain, DemoStops[4], 180f), AtLength(b, shore, DemoStops[5]));
		}
	}
}
