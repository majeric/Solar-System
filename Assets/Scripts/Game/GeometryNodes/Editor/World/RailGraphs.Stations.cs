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
		// station's levelled ground, a round deck over the track carrying the landing pad, a glass hall under it, and the
		// deck's stairs down to the platform and the far side, so it is also the footbridge. Every outer edge steps down
		// in stone courses; a flight of stairs at each socket runs down the graded slope to the land, as long as the
		// ground's fall (the Ground inputs) asks.

		/// The plinth: from the platform's edge to its back (x, m), half its length (z), and its stone courses
		private const float PlinthBack = 16f, PlinthHalf = 46f, CourseRise = 0.3f, CourseTread = 0.45f, PlinthFoot = -0.4f;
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

		/// The street's flight to the forecourt, the paths' flights off the ends and its forecourt (m)
		private const float StreetFlightWidth = 6f, PathFlightWidth = 2.4f, PathFlightX = 9f, ForecourtDepth = 20f, ForecourtHalf = 17f;

		/// The deck's stairs: to the platform along its back, and down the far side beyond every track (both along the line,
		/// so their feet stay on the station's levelled ground)
		private const float DeckStairWidth = 2.4f, DeckStairX = 11.8f, FarStairX = -13.8f;

		// ------------------------------------------------------------------------------------------------------------
		// Station

		/// The Pad Bridge: a 92 x 16 m plinth at platform level with a 76 m platform, a 36 m round deck over the track at
		/// mid-platform carrying a 15 m landing pad, a glass drum hall under the deck, stairs from the deck to the
		/// platform and down the far side, two canopies, the forecourt at the town's ground, stepped stone edges, and a
		/// flight of stairs at each socket sized by the ground's fall. Real lamps: four on the platform, four at the
		/// apron's edge, one in the hall and one at the far stair's foot (ten).
		private static void StationGraph(GraphBuilder b)
		{
			Seed(b);
			Param(b, "Stone", ValueKind.Color, PathStyle.Stone(null), "The province's stone, for the plinth, its courses, the stairs and the deck (PathStyle.Stone)");
			Param(b, "Tracks", ValueKind.Int, 1, "Tracks through the station: more lie on the far side, the far columns and stair moving out with them", 1, 3, true);
			Param(b, "Ground Town", ValueKind.Float, 0f, "The town's ground at the forecourt, over the station's levelled ground (m): sets the street's flight and where the forecourt is", -15, 15, true);
			Param(b, "Ground Ahead", ValueKind.Float, 0f, "The ground past the plinth's +z end, over the levelled ground (m): sets that end's flight", -15, 15, true);
			Param(b, "Ground Behind", ValueKind.Float, 0f, "The ground past the plinth's -z end, over the levelled ground (m): sets that end's flight", -15, 15, true);
			Param(b, "Size", ValueKind.Int, 1, "The settlement it serves: 0 a village's halt (one canopy), 1 a town's, 2 a city's or the capital's", 0, 2, true);
			b.Output(Join(b,
				Part(b, "Plinth", StationPlinth),
				Part(b, "Stepped Edge", StationSteppedEdge),
				Part(b, "Stair Flights", StationFlights),
				Part(b, "Forecourt", StationForecourt),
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
		private static GraphBuilder.NodeRef StairFlight(GraphBuilder b, string name, object ground, float start, bool onGround, float width, Vector3 origin, float yaw)
		{
			Flight f = new Flight(b, ground, start, onGround);
			GraphBuilder.NodeRef line = b.Node("Curve/Curve Line").Set("Start", Vector3.zero).Set("End", Vector3.forward);
			GraphBuilder.NodeRef count = CityGraphs.Floor(b, f.Count);
			GraphBuilder.NodeRef points = b.Node("Curve/Curve to Points").Setting("Mode", "Count").From(line, "Curve", "Curve").From(count, "Integer", "Count");
			F i = Index(b);
			F landing = Math(b, "Multiply", Math(b, "Less Than", Math(b, "Modulo", Math(b, "Add", i, 1f), (float)RisersPerFlight), 0.5f),
				Math(b, "Less Than", i, Math(b, "Subtract", f.Count, 1.5f)));
			F from = Math(b, "Multiply Add", i, f.TreadLength, Math(b, "Multiply", Math(b, "Floor", Math(b, "Divide", i, (float)RisersPerFlight)), LandingLength));
			F length = Math(b, "Subtract", Math(b, "Multiply Add", landing, LandingLength, f.TreadLength), 2 * Apart);
			F depth = Math(b, "Add", Math(b, "Absolute", f.Rise), onGround ? 1.2f : 0.25f);
			F top = Math(b, "Multiply", Math(b, "Add", i, 1f), f.Rise);
			F centre = Vec(b, 0f, Math(b, "Multiply Add", depth, -0.5f, top), Math(b, "Add", Math(b, "Multiply Add", length, 0.5f, from), Apart));
			GraphBuilder.NodeRef placed = b.Node("Geometry/Set Position").From(points, "Points", "Geometry");
			centre.To(placed, "Position");
			GraphBuilder.NodeRef step = b.Node("Geometry/Box Collider").Set("Name", name).From(Paint(b, Box(b, Vector3.one), "Stone"), "Geometry", "Geometry");
			GraphBuilder.NodeRef steps = Realize(b, Instance(b, placed, "Geometry", step, Vec(b, null, null, null), Vec(b, width, depth, length)).Label(name));
			return Move(b, Join(b, steps, Handrails(b, points, f, from, length, top, width)), origin, null, new Vector3(0, yaw, 0)).Label(name);
		}

		/// A flight's handrails, cyan, 0.9 m over its treads either side: on each step a post at its front and a piece of
		/// rail from the step before's height to its own, pitched to match, each a little short of the next so the pieces
		/// stay apart
		private static GraphBuilder.NodeRef Handrails(GraphBuilder b, GraphBuilder.NodeRef points, Flight f, F from, F length, F top, float width)
		{
			const float height = 0.9f, inset = 0.12f;
			F pitch = Math(b, "To Degrees", Math(b, "Arctan2", f.Rise, length));
			F span = Math(b, "Subtract", Math(b, "Square Root", Math(b, "Multiply Add", length, length, Math(b, "Multiply", f.Rise, f.Rise))), 0.01f);
			List<GraphBuilder.NodeRef> sides = new List<GraphBuilder.NodeRef>();
			foreach (float side in new[] { -1f, 1f })
			{
				float x = side * (width / 2 - inset);
				GraphBuilder.NodeRef railAt = b.Node("Geometry/Set Position").From(points, "Points", "Geometry");
				Vec(b, x, Math(b, "Multiply Add", f.Rise, -0.5f, Math(b, "Add", top, height)), Math(b, "Multiply Add", length, 0.5f, from)).To(railAt, "Position");
				GraphBuilder.NodeRef rail = Paint(b, Box(b, Vector3.one), Accent);
				sides.Add(Realize(b, Instance(b, railAt, "Geometry", rail, Vec(b, Math(b, "Multiply", pitch, -1f), 0f, 0f), Vec(b, 0.06f, 0.06f, span)).Label("Rail")));
				GraphBuilder.NodeRef postAt = b.Node("Geometry/Set Position").From(points, "Points", "Geometry");
				Vec(b, x, Math(b, "Add", top, height / 2 - 0.03f), Math(b, "Add", from, 0.08f)).To(postAt, "Position");
				GraphBuilder.NodeRef post = Paint(b, Box(b, new Vector3(0.05f, height - 0.1f, 0.05f)), Accent);
				sides.Add(Realize(b, Instance(b, postAt, "Geometry", post, Vec(b, null, null, null)).Label("Posts")));
			}
			return Join(b, sides.ToArray()).Label("Handrails");
		}

		/// The flights: the street's down the back to the forecourt, a path's off each end, the deck's to the platform
		/// and down the far side (out past every track)
		private static GraphBuilder.NodeRef StationFlights(GraphBuilder b)
		{
			GraphBuilder.NodeRef street = Part(b, "Street Flight", p => StairFlight(p, "Street Stairs", "Ground Town", PlatformTop, true, StreetFlightWidth, new Vector3(PlinthBack, PlatformTop, 0), 90f));
			GraphBuilder.NodeRef ahead = Part(b, "Path Flight Ahead", p => StairFlight(p, "Path Stairs", "Ground Ahead", PlatformTop, true, PathFlightWidth, new Vector3(PathFlightX, PlatformTop, PlinthHalf), 0f));
			GraphBuilder.NodeRef behind = Part(b, "Path Flight Behind", p => StairFlight(p, "Path Stairs", "Ground Behind", PlatformTop, true, PathFlightWidth, new Vector3(PathFlightX, PlatformTop, -PlinthHalf), 180f));
			float edgeZ = DeckEdgeZ(DeckStairX - DeckStairWidth / 2) + 0.05f;
			GraphBuilder.NodeRef toPlatform = Part(b, "Deck Stair", p => Join(p, StairFlight(p, "Deck Stairs", PlatformTop - DeckTop, DeckTop, false, DeckStairWidth, new Vector3(DeckStairX, DeckTop, edgeZ), 0f),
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

		/// The forecourt at the town's ground at the street flight's foot, 34 x 20 m, paved on a stone kerb, a planted
		/// bed in its middle. Its far edge's middle is the street's socket
		private static GraphBuilder.NodeRef StationForecourt(GraphBuilder b)
		{
			Flight f = new Flight(b, "Ground Town", PlatformTop, true);
			// On its own levelled ground (WorldStreets' station benches), 5 cm proud of it, in the street's paving and kerbed in
			// the province's stone as the street that arrives at it is
			Color street = PathStyle.Surface(SocketKind.Street);
			const float kerb = 0.3f;
			GraphBuilder.NodeRef paving = b.Node("Geometry/Box Collider").Set("Name", "Forecourt").From(
				BoxAt(b, new Vector3(ForecourtDepth - 2 * kerb, 0.45f, 2 * ForecourtHalf - 2 * kerb), new Vector3(ForecourtDepth / 2, -0.175f, 0), street), "Geometry", "Geometry").Label("Paving");
			List<GraphBuilder.NodeRef> kerbs = new List<GraphBuilder.NodeRef>();
			foreach (float side in new[] { -1f, 1f })
			{
				kerbs.Add(StoneBlock(b, new Vector3(Apart, -0.4f, side * ForecourtHalf), new Vector3(ForecourtDepth - Apart, 0.08f, side * (ForecourtHalf - kerb + Apart)), "Kerb"));
			}
			// The plinth's side, open where the street flight lands, and the town's side, open where the street arrives
			foreach (float x in new[] { 0f, ForecourtDepth - kerb })
			{
				float gap = x > 0 ? 4f : StreetFlightWidth / 2;
				kerbs.Add(StoneBlock(b, new Vector3(x + Apart, -0.4f, -ForecourtHalf + kerb), new Vector3(x + kerb - Apart, 0.08f, -gap), "Kerb"));
				kerbs.Add(StoneBlock(b, new Vector3(x + Apart, -0.4f, gap), new Vector3(x + kerb - Apart, 0.08f, ForecourtHalf - kerb), "Kerb"));
			}
			GraphBuilder.NodeRef slab = Join(b, paving, Join(b, kerbs.ToArray()).Label("Kerbs"));
			GraphBuilder.NodeRef bed = Join(b, Paint(b, Move(b, Box(b, new Vector3(5f, 0.4f, 5f)), new Vector3(ForecourtDepth / 2, 0.25f + Apart, 0)), "Stone").Label("Bed"),
				Slot(b, Paint(b, Move(b, Ico(b, 1f, 1), new Vector3(ForecourtDepth / 2, 1.6f, 0), new Vector3(2f, 1.8f, 2f)), Hedge), Dappled).Label("Shrub"));
			GraphBuilder.NodeRef court = Join(b, Slot(b, slab, Plain), bed);
			F at = Vec(b, Math(b, "Add", f.Run, PlinthBack + Apart), Math(b, "Add", "Ground Town", 0f), 0f);
			return Place(b, court, at).Label("Forecourt");
		}

		/// The deck: a 36 m disc of stone 0.8 m deep, its top 6.8 m over the line, round (a 48-sided collider)
		private static GraphBuilder.NodeRef StationDeck(GraphBuilder b)
		{
			float depth = DeckTop - DeckUnder;
			GraphBuilder.NodeRef disc = Paint(b, Move(b, Cyl(b, 48, DeckRadius, depth), new Vector3(DeckX, (DeckTop + DeckUnder) / 2, 0)), "Stone").Label("Deck");
			GraphBuilder.NodeRef solid = b.Node("Geometry/Delete Geometry").Setting("Domain", "Point").Set("Selection", true)
				.From(b.Node("Geometry/Cylinder Collider").Set("Name", "Pad Deck").Set("Sides", 32).Set("Fit Bounds", false).Set("Radius", DeckRadius).Set("Height", depth)
					.From(Move(b, Box(b, new Vector3(2 * DeckRadius, depth, 2 * DeckRadius)), new Vector3(DeckX, (DeckTop + DeckUnder) / 2, 0)), "Geometry", "Geometry"), "Geometry", "Geometry").Label("Deck collider");
			GraphBuilder.NodeRef rail = Paint(b, Revolve(b, DeckRadius - 0.12f, DeckRadius - 0.02f, DeckTop + Apart, DeckTop + 1.1f, 48), Accent).Label("Handrail");
			return Slot(b, Join(b, disc, solid, rail), Plain);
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

		/// The glass drum hall under the deck: a white base and roof, blue glass between, white mullions
		private static GraphBuilder.NodeRef StationHall(GraphBuilder b)
		{
			float glassFoot = PlatformTop + 0.2f, glassTop = HallTop - 0.2f;
			GraphBuilder.NodeRef baseRing = Paint(b, Move(b, Cyl(b, 16, HallRadius, 0.2f - Apart), new Vector3(HallX, PlatformTop + 0.1f + Apart, 0)), White).Label("Base");
			GraphBuilder.NodeRef roof = Paint(b, Move(b, Cyl(b, 16, HallRadius + 0.3f, 0.2f - Apart), new Vector3(HallX, HallTop - 0.1f, 0)), White).Label("Roof");
			GraphBuilder.NodeRef glass = Slot(b, Paint(b, Move(b, Cyl(b, 16, HallRadius - 0.15f, glassTop - glassFoot - 2 * Apart), new Vector3(HallX, (glassFoot + glassTop) / 2, 0)), Glass), GlassSlot).Label("Glass");
			List<GraphBuilder.NodeRef> mullions = new List<GraphBuilder.NodeRef>();
			for (int k = 0; k < 8; k++)
			{
				float a = (k + 0.5f) * 45f;
				Vector3 at = new Vector3(HallX, (glassFoot + glassTop) / 2, 0) + Quaternion.Euler(0, a, 0) * new Vector3(0, 0, HallRadius - 0.05f);
				mullions.Add(Paint(b, Move(b, Box(b, new Vector3(0.12f, glassTop - glassFoot - 2 * Apart, 0.12f)), at, null, new Vector3(0, a, 0)), White));
			}
			GraphBuilder.NodeRef solid = b.Node("Geometry/Delete Geometry").Setting("Domain", "Point").Set("Selection", true)
				.From(b.Node("Geometry/Cylinder Collider").Set("Name", "Hall").Set("Sides", 16).Set("Fit Bounds", true)
					.From(Move(b, Box(b, new Vector3(2 * HallRadius, HallTop - PlatformTop, 2 * HallRadius)), new Vector3(HallX, (HallTop + PlatformTop) / 2, 0)), "Geometry", "Geometry"), "Geometry", "Geometry");
			return Join(b, Slot(b, Join(b, baseRing, roof, Join(b, mullions.ToArray()).Label("Mullions"), solid), Plain), glass);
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
			GraphBuilder.NodeRef planting = Slot(b, BoxAt(b, new Vector3(0.9f, 0.28f, length), new Vector3(2.65f, 0.2f, 0), Grass), Dappled).Label("Planted edge");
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
			GraphBuilder.NodeRef sign = Join(b, BoxAt(b, new Vector3(0.1f, 2.6f, 0.1f), Vector3.zero, Concrete), BoxAt(b, new Vector3(0.1f, 0.7f, 1.1f), new Vector3(0, 1.1f, 0), Accent).Label("Transit sign"));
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
