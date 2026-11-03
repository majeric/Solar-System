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
		private const float PlatformEdge = 1.75f, PlatformWidth = 6.6f, PlatformTop = 0.95f, PlatformHalf = 38f;
		private const float CarLength = 20f, CarPitch = 21f;

		// ------------------------------------------------------------------------------------------------------------
		// Station

		/// A platform for a three-car train (76 m, the train is 68), with a solar canopy over it, benches, planters, signs
		/// and real lamps. The platform and its steps are walkable.
		private static void StationGraph(GraphBuilder b)
		{
			Seed(b);
			b.Output(Join(b, Part(b, "Platform", StationPlatform), Part(b, "Steps", StationSteps), Part(b, "Posts", StationPosts), Part(b, "Roof", StationRoof),
				Part(b, "Benches", StationBenches), Part(b, "Planters", StationPlanters), Part(b, "Signs", StationSigns), Part(b, "Lighting", StationLighting)), "Geometry");
		}

		private static GraphBuilder.NodeRef StationPlatform(GraphBuilder b)
		{
			GraphBuilder.NodeRef slab = Paint(b, Move(b, Box(b, Vector3.one), new Vector3(PlatformEdge + PlatformWidth / 2, PlatformTop - 0.6f, 0), new Vector3(PlatformWidth, 1.2f, 2 * PlatformHalf)), Concrete)
				.Label("Platform");
			GraphBuilder.NodeRef solid = b.Node("Geometry/Box Collider").Set("Name", "Platform").From(slab, "Geometry", "Geometry");
			GraphBuilder.NodeRef edge = BoxAt(b, new Vector3(0.4f, 0.03f, 2 * PlatformHalf), new Vector3(PlatformEdge + 0.2f, PlatformTop + 0.015f + Apart, 0), Accent).Label("Cyan edge");
			return Slot(b, Join(b, solid, edge), Plain);
		}

		/// A ramp down at each end, walkable
		private static GraphBuilder.NodeRef StationSteps(GraphBuilder b)
		{
			GraphBuilder.NodeRef Ramp(float side)
			{
				GraphBuilder.NodeRef ramp = Paint(b, Move(b, Box(b, Vector3.one), new Vector3(PlatformEdge + PlatformWidth / 2, 0.37f, side * (PlatformHalf + 3.4f)),
					new Vector3(PlatformWidth, 0.2f, 7f), new Vector3(side * 8.5f, 0, 0)), Concrete).Label("Ramp");
				return b.Node("Geometry/Mesh Collider").Set("Name", "Platform Ramp").From(ramp, "Geometry", "Geometry");
			}

			return Slot(b, Join(b, Ramp(-1), Ramp(1)), Plain);
		}

		/// Slim white posts down the back of the platform
		private static GraphBuilder.NodeRef StationPosts(GraphBuilder b)
		{
			GraphBuilder.NodeRef post = Paint(b, Cyl(b, 8, 0.11f, 4.4f), Concrete).Label("Post");
			return Slot(b, Row(b, post, 8, new Vector3(7.9f, PlatformTop + 2.2f, -35f), new Vector3(7.9f, PlatformTop + 2.2f, 35f), "Posts"), Plain);
		}

		/// The canopy: a white frame tilted up towards the back, solar panels in a row on it, and a planted strip along
		/// its high edge
		private static GraphBuilder.NodeRef StationRoof(GraphBuilder b)
		{
			GraphBuilder.NodeRef frame = BoxAt(b, new Vector3(6.6f, 0.15f, 72f), Vector3.zero, Concrete).Label("Frame");
			GraphBuilder.NodeRef panel = BoxAt(b, new Vector3(5.2f, 0.05f, 6f), new Vector3(-0.4f, 0.1f, 0), Solar).Label("Solar panel");
			GraphBuilder.NodeRef panels = Row(b, panel, 11, new Vector3(0, 0, -33f), new Vector3(0, 0, 33f), "Solar panels");
			GraphBuilder.NodeRef planting = Slot(b, BoxAt(b, new Vector3(0.9f, 0.28f, 72f), new Vector3(2.65f, 0.2f, 0), Grass), Dappled).Label("Planted edge");
			GraphBuilder.NodeRef tilted = Move(b, Join(b, Slot(b, Join(b, frame, panels), Plain), planting), new Vector3(5.2f, PlatformTop + 4.15f, 0), null, new Vector3(0, 0, 7f));
			return tilted.Label("Canopy");
		}

		private static GraphBuilder.NodeRef StationBenches(GraphBuilder b)
		{
			GraphBuilder.NodeRef bench = Join(b,
				BoxAt(b, new Vector3(0.5f, 0.06f, 1.8f), new Vector3(0, 0.45f, 0), Wood).Label("Seat"),
				BoxAt(b, new Vector3(0.06f, 0.45f, 1.8f), new Vector3(0.22f, 0.75f, 0), Wood).Label("Back"),
				BoxAt(b, new Vector3(0.4f, 0.45f, 0.06f), new Vector3(0, 0.225f, 0.8f), Dark).Label("Leg"),
				BoxAt(b, new Vector3(0.4f, 0.45f, 0.06f), new Vector3(0, 0.225f, -0.8f), Dark).Label("Leg"));
			return Slot(b, Row(b, bench, 5, new Vector3(6.9f, PlatformTop, -24f), new Vector3(6.9f, PlatformTop, 24f), "Benches"), Plain);
		}

		/// Planters with a shrub each between the posts
		private static GraphBuilder.NodeRef StationPlanters(GraphBuilder b)
		{
			GraphBuilder.NodeRef planter = Join(b, BoxAt(b, new Vector3(1.2f, 0.5f, 3f), new Vector3(0, 0.25f, 0), Concrete).Label("Box"),
				Paint(b, Move(b, Ico(b, 1f, 1), new Vector3(0, 0.85f, 0), new Vector3(0.65f, 0.6f, 1.3f)), Hedge).Label("Shrub"));
			GraphBuilder.NodeRef planters = Row(b, planter, 7, new Vector3(7.7f, PlatformTop, -30f), new Vector3(7.7f, PlatformTop, 30f), "Planters");
			return Slot(b, planters, Dappled);
		}

		/// A cyan transit sign at each end of the platform
		private static GraphBuilder.NodeRef StationSigns(GraphBuilder b)
		{
			GraphBuilder.NodeRef sign = Join(b, BoxAt(b, new Vector3(0.1f, 2.6f, 0.1f), Vector3.zero, Concrete), BoxAt(b, new Vector3(0.1f, 0.7f, 1.1f), new Vector3(0, 1.1f, 0), Accent).Label("Transit sign"));
			GraphBuilder.NodeRef signs = Row(b, sign, 2, new Vector3(3.0f, PlatformTop + 1.3f, -36.5f), new Vector3(3.0f, PlatformTop + 1.3f, 36.5f), "Signs");
			return Slot(b, signs, Plain);
		}

		/// A warm strip along the canopy's underside, and five real lamps
		private static GraphBuilder.NodeRef StationLighting(GraphBuilder b)
		{
			GraphBuilder.NodeRef strip = Slot(b, BoxAt(b, new Vector3(0.2f, 0.05f, 70f), new Vector3(4.3f, PlatformTop + 3.9f, 0), LampWhite), LampSlot).Label("Light strip");
			GraphBuilder.NodeRef row = b.Node("Curve/Curve Line").Set("Start", new Vector3(4.5f, PlatformTop + 3.4f, -30f)).Set("End", new Vector3(4.5f, PlatformTop + 3.4f, 30f));
			GraphBuilder.NodeRef spots = b.Node("Curve/Curve to Points").Setting("Mode", "Count").Set("Count", 5).From(row, "Curve", "Curve");
			GraphBuilder.NodeRef lights = b.Node("Geometry/Point Light").Setting("Mode", "At Points").Set("Range", 16f).Set("Intensity", 1.2f).From(spots, "Points", "Geometry").Label("Platform lamps");
			return Join(b, strip, lights);
		}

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
