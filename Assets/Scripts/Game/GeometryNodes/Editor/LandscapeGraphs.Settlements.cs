using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using GeometryNodes;
using GeometryNodes.Editor;

namespace Heliopause.GeometryNodes.Editor
{
	/// The landscape's settlements as a hierarchy of graphs. Building graphs (House, Tower, Ruin) are run once per plot
	/// by For Each Region; a District graph fills a set of paths with plots, houses, street trees and lamps, keeps them
	/// to its own biome, and puts its hero building on the plot nearest its centre; the City and the Town lay their
	/// paths once and load a District graph for each of their quarters (the Suburb graph serves both). Every place has a
	/// hero: the city's tower, the town's hall, the village's great tree, the ruins' broken tower, the stewardship
	/// post's lookout, and the elevator's tether.
	public static partial class LandscapeGraphs
	{

		private static GeometryGraph _district;

		/// Makes the building, district and place graphs; returns the places, for the Landscape graph
		private static List<(string, GeometryGraph)> Settlements()
		{
			Buildings();
			_spokes = Save("Spokes", SpokesGraph);
			_skywalk = Save("Skywalk", SkywalkGraph);
			Save("Ruin", Ruin);
			_district = Save("District", District);
			GeometryGraph park = Save("City Park", CityPark);
			return new List<(string, GeometryGraph)>
			{
				("City", Save("City", b => City(b, park))),
				("Town", Save("Town", Town)),
				("Village", Save("Village", Village)),
				("Ruins", Save("Ruins", Ruins)),
				("Stewardship", Save("Stewardship", Stewardship)),
			};
		}

		// ---- buildings (one plot each, For Each Region's bodies)

		/// What's left of a house: its foundation walls, broken and mossed
		private static void Ruin(GraphBuilder b)
		{
			b.Parameter("Region", ValueKind.Geometry, null).Parameter("Seed", ValueKind.Int, 0);
			GraphBuilder.NodeRef footprint = b.Node("Building/Footprint").Set("Corner Radius", 0.5f).Set("Plot Margin", 1f).FromInput("Region", "Plot");
			b.Output(b.Node("Town/Ruin Wall").Set("Max Height", 2.6f).From(footprint, "Curve", "Curve").FromInput("Seed", "Seed"), "Mesh");
		}

		// ---- districts

		/// One quarter of a settlement along its Paths: plots kept to its Biomes, each built with Building A or (B Share
		/// of them) Building B, the Hero graph on the plot(s) nearest Centre, street trees and lamps
		private static void District(GraphBuilder b)
		{
			b.Parameter("Paths", ValueKind.Geometry, null, tooltip: "The settlement's path centre lines")
				.Parameter("Ways", ValueKind.Geometry, null, tooltip: "The place's other ways (tram lines, skywalks...), each with its own width (WayNode.WidthAttribute): plots, trees, lamps, benches and hedges keep clear of them")
				.Parameter("Biomes", ValueKind.String, "CityDistrict", tooltip: "The biomes this district builds on (\"Suburb\", \"CityCore, TownCentre\")")
				.Parameter("Way Width", ValueKind.Float, 4f, tooltip: "The paths' width, so plots and trees keep clear")
				.Parameter("Plot Length", ValueKind.Float, 14f, tooltip: "A plot's frontage along the path (m)")
				.Parameter("Plot Depth", ValueKind.Float, 12f, tooltip: "A plot's depth back from the path (m)")
				.Parameter("Setback", ValueKind.Float, 3f, tooltip: "Room between the path's edge and the plots, for trees and lamps")
				.Parameter("Gap Min", ValueKind.Float, 2f, tooltip: "The least space between neighbouring plots")
				.Parameter("Gap Max", ValueKind.Float, 6f, tooltip: "The most space between neighbouring plots")
				.Parameter("Clear Radius", ValueKind.Float, 0f, tooltip: "No plots within this distance of Centre (a square kept open); 0 for none")
				.Parameter("Within", ValueKind.Float, 1e6f, tooltip: "Only plots whose centre lies within this many metres of Centre along x and along z (a town's inner blocks)")
				.Parameter("Beyond", ValueKind.Float, 0f, tooltip: "Only plots whose centre lies at least this many metres from Centre along x or z (a town's outer blocks)")
				.Parameter("Push Back", ValueKind.Float, 0f, tooltip: "How far a plot may step back from its path to clear the other Ways (m)")
				.Parameter("Max Rise", ValueKind.Float, 3f, tooltip: "The most the ground may rise across a plot (m); a hillside village allows more, its plinths taking up the slope")
				.Parameter("Building A", ValueKind.Object, null, tooltip: "The usual building graph (a body for For Each Region)")
				.Parameter("Building B", ValueKind.Object, null, tooltip: "The other building graph")
				.Parameter("B Share", ValueKind.Float, 0.3f, 0, 1, true, "How many plots get Building B")
				.Parameter("Building C", ValueKind.Object, null, tooltip: "A third building graph (none: its share goes to A)")
				.Parameter("C Share", ValueKind.Float, 0f, 0, 1, true, "Of the plots left after B, how many get Building C")
				.Parameter("Building D", ValueKind.Object, null, tooltip: "A fourth building graph (none: its share goes to A)")
				.Parameter("D Share", ValueKind.Float, 0f, 0, 1, true, "Of the plots left after B and C, how many get Building D")
				.Parameter("Centre", ValueKind.Vector, Vector3.zero, tooltip: "The heart of the place: the hero stands on the plot nearest it")
				.Parameter("Heroes", ValueKind.Int, 0, tooltip: "How many hero buildings (0 for none)")
				.Parameter("Hero", ValueKind.Object, null, tooltip: "The hero's building graph")
				.Parameter("Tree Spacing", ValueKind.Float, 12f, tooltip: "Street trees along the paths, this far apart")
				.Parameter("Lamp Spacing", ValueKind.Float, 30f, tooltip: "Lamps (real lights) along the paths, this far apart; very large for none")
				.Parameter("Bench Spacing", ValueKind.Float, 45f, tooltip: "Benches along the paths, this far apart; very large for none")
				.Parameter("Hedge Spacing", ValueKind.Float, 100000f, tooltip: "Clipped hedges along the paths, this far apart (a hedge is 6 m); very large for none")
				.Parameter("Seed", ValueKind.Int, 0);
			// Every building graph takes the same Region, Seed and Paths: the villa's interface gives the For Each Regions their ports
			foreach (string slot in new[] { "Building A", "Building B", "Building C", "Building D", "Hero" })
			{
				b.Interface(slot, _villa);
			}

			GraphBuilder.NodeRef plots = b.Node("Town/Plots Along Way").FromInput("Max Rise", "Max Rise").FromInput("Paths", "Curve").FromInput("Ways", "Keep Clear").FromInput("Push Back", "Push Back").FromInput("Way Width", "Width").FromInput("Setback", "Setback")
				.FromInput("Plot Length", "Length").FromInput("Plot Depth", "Depth").FromInput("Gap Min", "Gap Min").FromInput("Gap Max", "Gap Max").FromInput("Seed", "Seed");
			GraphBuilder.NodeRef here = b.Node("Terrain/Biome At").FromInput("Biomes", "Biomes").Label("In this district");
			GraphBuilder.NodeRef fromCentre = b.Node("Utility/Vector Math").Setting("Operation", "Distance").From(b.Node("Input/Position"), "Position", "A").FromInput("Centre", "B");
			GraphBuilder.NodeRef outside = b.Node("Utility/Compare").Setting("Operation", "Greater Equal").From(fromCentre, "Value", "A").FromInput("Clear Radius", "B").Label("Off the square");
			// How far out along the grid: the larger of the x and z offsets from Centre
			GraphBuilder.NodeRef offset = b.Node("Utility/Separate XYZ").From(b.Node("Utility/Vector Math").Setting("Operation", "Absolute")
				.From(b.Node("Utility/Vector Math").Setting("Operation", "Subtract").From(b.Node("Input/Position"), "Position", "A").FromInput("Centre", "B"), "Vector", "A"), "Vector", "Vector");
			GraphBuilder.NodeRef gridDistance = b.Node("Utility/Math").Setting("Operation", "Maximum").From(offset, "X", "A").From(offset, "Z", "B");
			GraphBuilder.NodeRef within = b.Node("Utility/Compare").Setting("Operation", "Less Than").From(gridDistance, "Value", "A").FromInput("Within", "B");
			GraphBuilder.NodeRef beyond = b.Node("Utility/Compare").Setting("Operation", "Greater Equal").From(gridDistance, "Value", "A").FromInput("Beyond", "B");
			GraphBuilder.NodeRef band = b.Node("Utility/Boolean Math").From(within, "Result", "A").From(beyond, "Result", "B").Label("In its blocks");
			GraphBuilder.NodeRef placed = b.Node("Utility/Boolean Math").From(here, "Is", "A").From(outside, "Result", "B");
			GraphBuilder.NodeRef ours = b.Node("Utility/Boolean Math").From(placed, "Result", "A").From(band, "Result", "B");
			GraphBuilder.NodeRef mine = b.Node("Geometry/Separate Geometry").Setting("Domain", "Face").From(plots, "Plots", "Geometry").From(ours, "Result", "Selection").Label("Its own plots");
			// The hero comes from the plots kept (off the square, in its blocks), not every plot laid out: the nearest
			// centre of a refused plot left the city without its needle (2026-10-02)
			GraphBuilder.NodeRef myCentres = b.Node("Geometry/Separate Geometry").Setting("Domain", "Point").From(plots, "Centres", "Geometry").From(ours, "Result", "Selection");

			// The hero: the plot nearest the centre
			GraphBuilder.NodeRef away = b.Node("Utility/Vector Math").Setting("Operation", "Distance").From(b.Node("Input/Position"), "Position", "A").FromInput("Centre", "B");
			GraphBuilder.NodeRef near = b.Node("Utility/Math").Setting("Operation", "Multiply").From(away, "Value", "A").Set("B", -1f);
			GraphBuilder.NodeRef heroes = b.Node("Point/Pick Heroes").Set("Spacing", 60f).From(myCentres, "Selection", "Points").From(near, "Value", "Score").FromInput("Heroes", "Count")
				.Label("Hero: nearest the centre");
			GraphBuilder.NodeRef proximity = b.Node("Sample/Geometry Proximity").Setting("Target Element", "Points").From(heroes, "Heroes", "Target");
			GraphBuilder.NodeRef onHero = b.Node("Utility/Compare").Setting("Operation", "Less Than").Set("B", 3f).From(proximity, "Distance", "A");
			GraphBuilder.NodeRef isHero = b.Node("Utility/Boolean Math").From(onHero, "Result", "A").From(proximity, "Is Valid", "B");
			GraphBuilder.NodeRef split = b.Node("Geometry/Separate Geometry").Setting("Domain", "Face").From(mine, "Selection", "Geometry").From(isHero, "Result", "Selection");

			// The rest, A or B by chance (then C and D from what's left)
			GraphBuilder.NodeRef pickB = b.Node("Input/Random Value").Setting("Type", "Bool").FromInput("B Share", "Probability").FromInput("Seed", "Seed");
			GraphBuilder.NodeRef ab = b.Node("Geometry/Separate Geometry").Setting("Domain", "Face").From(split, "Inverted", "Geometry").From(pickB, "Value", "Selection").Label("A or B");
			GraphBuilder.NodeRef seedC = b.Node("Utility/Math").Setting("Operation", "Add").FromInput("Seed", "A").Set("B", 7919f);
			GraphBuilder.NodeRef pickC = b.Node("Input/Random Value").Setting("Type", "Bool").FromInput("C Share", "Probability").From(seedC, "Value", "Seed");
			GraphBuilder.NodeRef restC = b.Node("Geometry/Separate Geometry").Setting("Domain", "Face").From(ab, "Inverted", "Geometry").From(pickC, "Value", "Selection").Label("C or the rest");
			GraphBuilder.NodeRef seedD = b.Node("Utility/Math").Setting("Operation", "Add").FromInput("Seed", "A").Set("B", 104729f);
			GraphBuilder.NodeRef pickD = b.Node("Input/Random Value").Setting("Type", "Bool").FromInput("D Share", "Probability").From(seedD, "Value", "Seed");
			GraphBuilder.NodeRef restD = b.Node("Geometry/Separate Geometry").Setting("Domain", "Face").From(restC, "Inverted", "Geometry").From(pickD, "Value", "Selection").Label("D or A");
			GraphBuilder.NodeRef buildingsC = b.Node("Group/For Each Region").FromInput("Building C", "Graph").From(restC, "Selection", "Regions").FromInput("Paths", "Paths").Label("Building C");
			GraphBuilder.NodeRef buildingsD = b.Node("Group/For Each Region").FromInput("Building D", "Graph").From(restD, "Selection", "Regions").FromInput("Paths", "Paths").Label("Building D");
			GraphBuilder.NodeRef buildingsA = b.Node("Group/For Each Region").FromInput("Building A", "Graph").From(restD, "Inverted", "Regions").FromInput("Paths", "Paths").Label("Building A");
			GraphBuilder.NodeRef buildingsB = b.Node("Group/For Each Region").FromInput("Building B", "Graph").From(ab, "Selection", "Regions").FromInput("Paths", "Paths").Label("Building B");
			GraphBuilder.NodeRef hero = b.Node("Group/For Each Region").FromInput("Hero", "Graph").From(split, "Selection", "Regions").FromInput("Paths", "Paths").Label("The hero");

			// Street trees and lamps, kept to the district
			GraphBuilder.NodeRef treeSpots = b.Node("Town/Along Way").Set("Offset", 1.6f).Set("Clearance", 4f).FromInput("Paths", "Curve").FromInput("Ways", "Keep Clear").FromInput("Way Width", "Width")
				.FromInput("Tree Spacing", "Spacing");
			GraphBuilder.NodeRef myTrees = b.Node("Geometry/Separate Geometry").Setting("Domain", "Point").From(treeSpots, "Points", "Geometry").From(here, "Is", "Selection");
			(Pts birches, Pts blossoms) = Chance(b, new Pts(myTrees, "Selection"), 0.7f, 302);
			(Pts pink, Pts white) = Chance(b, blossoms, 0.5f, 303);
			GraphBuilder.NodeRef trees = Join(b, PlaceTree(b, birches, "Birch", 6, 8, 301),
				Copies(b, pink.Node, pink.Port, CityGraph("Blossom Tree"), "Blossom trees"),
				Copies(b, white.Node, white.Port, CityGraph("White Blossom Tree"), "White blossom trees", 2)).Label("Street trees");
			GraphBuilder.NodeRef lampSpots = b.Node("Town/Along Way").Set("Offset", 0.8f).Set("Clearance", 2.4f).FromInput("Paths", "Curve").FromInput("Ways", "Keep Clear").FromInput("Way Width", "Width")
				.FromInput("Lamp Spacing", "Spacing");
			GraphBuilder.NodeRef myLamps = b.Node("Geometry/Separate Geometry").Setting("Domain", "Point").From(lampSpots, "Points", "Geometry").From(here, "Is", "Selection");
			// Fair Weather's halo lamp (PropGraphs), a real light in it
			GraphBuilder.NodeRef lamps = b.Node("Point/Instance on Points").From(myLamps, "Selection", "Points")
				.From(b.Node("Group/Node Group").Set("Graph", PropGraphs.Load("Lamp")).Label("Lamp"), "Geometry", "Instance").From(b.Node("Input/Vector"), "Value", "Rotation")
				.Label("Lamps");

			// Benches on one side, facing the path; clipped hedges both sides where the district has them
			GraphBuilder.NodeRef benchSpots = b.Node("Town/Along Way").Setting("Sides", "Right").Set("Offset", 1.2f).Set("Clearance", 3.5f).FromInput("Paths", "Curve").FromInput("Ways", "Keep Clear")
				.FromInput("Way Width", "Width").FromInput("Bench Spacing", "Spacing");
			GraphBuilder.NodeRef myBenches = b.Node("Geometry/Separate Geometry").Setting("Domain", "Point").From(benchSpots, "Points", "Geometry").From(here, "Is", "Selection");
			GraphBuilder.NodeRef hedgeSpots = b.Node("Town/Along Way").Setting("Sides", "Both").Set("Offset", 2.4f).Set("Clearance", 4f).FromInput("Paths", "Curve").FromInput("Ways", "Keep Clear")
				.FromInput("Way Width", "Width").FromInput("Hedge Spacing", "Spacing");
			GraphBuilder.NodeRef myHedges = b.Node("Geometry/Separate Geometry").Setting("Domain", "Point").From(hedgeSpots, "Points", "Geometry").From(here, "Is", "Selection");
			b.Output(Join(b, buildingsA, buildingsB, buildingsC, buildingsD, hero, trees, lamps,
				PlaceAlong(b, myBenches, "Selection", "Bench").Label("Benches"),
				Hedges(b, myHedges).Label("Hedges")));
			AddOutput(b, mine, "Selection", "Plots");
		}

		/// The clipped hedges beside a way. Each spot carries a piece of hedge as long as the spacing, so consecutive
		/// pieces abut into one run: a swept section rather than the props' subdivided block, which is 20 triangles a
		/// piece against 192 (Majeric, 2026-10-22: boundaries are wanted everywhere, so they have to be cheap).
		private static GraphBuilder.NodeRef Hedges(GraphBuilder b, GraphBuilder.NodeRef spots) =>
			b.Node("Point/Instance on Points").From(spots, "Selection", "Points")
				.From(b.Node("Group/Node Group").Set("Graph", BoundaryGraphs.Load("Hedge Run") ?? BoundaryGraphs.CreateAll(save: false)["Hedge Run"])
					.FromInput("Hedge Spacing", "Length").Label("Hedge Run"), "Geometry", "Instance");

		/// A loaded District graph: one quarter's settings
		private static GraphBuilder.NodeRef Quarter(GraphBuilder b, GraphBuilder.NodeRef paths, string label, string biomes, float wayWidth, float length, float depth,
			GeometryGraph a, GeometryGraph other, float otherShare, GeometryGraph hero, float trees, float lamps, int seed, float maxRise = 3,
			float hedges = 100000, GeometryGraph c = null, float cShare = 0, GeometryGraph d = null, float dShare = 0, float clear = 0, float gapMin = 2, float gapMax = 6,
			float setback = 3, float within = 1e6f, float beyond = 0) =>
			b.Node("Group/Node Group").Set("Graph", _district).From(paths, "Geometry", "Paths").Set("Biomes", biomes).Set("Way Width", wayWidth)
				.Set("Plot Length", length).Set("Plot Depth", depth).Set("Building A", Levels(a)).Set("Building B", Levels(other)).Set("B Share", otherShare)
				.Set("Building C", Levels(c ?? a)).Set("C Share", c != null ? cShare : 0).Set("Building D", Levels(d ?? a)).Set("D Share", d != null ? dShare : 0)
				.FromInput("Centre", "Centre").Set("Heroes", hero != null ? 1 : 0).Set("Hero", Levels(hero)).Set("Tree Spacing", trees)
				.Set("Lamp Spacing", lamps).Set("Seed", seed).Set("Max Rise", maxRise).Set("Hedge Spacing", hedges).Set("Clear Radius", clear)
				.Set("Gap Min", gapMin).Set("Gap Max", gapMax).Set("Setback", setback).Set("Within", within).Set("Beyond", beyond).Label(label);

		// ---- places

		/// The garden city: eight spoke paths and four rings, laid once, and four quarters loaded from graphs: the core
		/// (tall, lamps, the hero tower nearest the centre), the districts, the suburbs and the parks
		private static void City(GraphBuilder b, GeometryGraph park)
		{
			Centre(b, LandscapeMap.CityCentre);
			GraphBuilder.NodeRef spokes = SpokesFrom(b, 8, SpokeInner, SpokeOuter, SpokeBend, SpokePhase);
			GraphBuilder.NodeRef rings = Rings(b, 34, 85, 190);
			// The way network, decided before anything is built: the paths, and the tram running down the middle of a
			// boulevard ring between the districts and the suburbs (paving either side of its track). Each way carries its
			// width, so plots set back from the boulevard's edge and nothing stands on the tram
			GraphBuilder.NodeRef boulevard = Way(b, Rings(b, BoulevardRadius), "Geometry", WayNode.PathKind, BoulevardWidth, "The tram boulevard (a way)");
			GraphBuilder.NodeRef tramLine = Way(b, Rings(b, BoulevardRadius), "Geometry", WayNode.TramKind, TramWidth, "The tram line (a way)");
			// The spokes as ways are corridors: the path with its cycle lane on one side and room for a skywalk on the other,
			// so what stands beside them stands beyond both
			GraphBuilder.NodeRef spokeWays = Way(b, spokes, "Geometry", WayNode.PathKind, SpokeCorridor, "The spokes (with their lanes) as ways");
			GraphBuilder.NodeRef paths = Join(b, spokeWays, rings, boulevard).Label("All the paths");
			// Skywalks beside every other spoke, from the core out over the boulevard: a corridor of their own that plots
			// step back from and street trees leave clear
			GraphBuilder.NodeRef skyLines = b.Node("Curve/Offset Curve").Set("Offset", -SkywalkOffset)
				.From(SpokesFrom(b, 4, SkywalkInner, SkywalkOuter, SpokeBend * (SkywalkOuter - SkywalkInner) / (SpokeOuter - SpokeInner),
					SpokePhase + SpokeBend * 360 * (SkywalkInner - SpokeInner) / (SpokeOuter - SpokeInner)), "Geometry", "Curve").Label("Skywalk lines (beside the spokes)");
			GraphBuilder.NodeRef skyWays = Way(b, skyLines, "Curve", WayNode.SkywalkKind, SkywalkWidth, "The skywalks (ways)");
			GraphBuilder.NodeRef otherWays = Join(b, tramLine, skyWays).Label("The city's other ways");
			GraphBuilder.NodeRef paving = Rings(b, BoulevardRadius - BoulevardPaving, BoulevardRadius + BoulevardPaving).Label("The boulevard's paving");
			GraphBuilder.NodeRef ways = Join(b,
				b.Node("Town/Way").Setting("Union", false).Set("Width", 4.5f).Set("Colliders", false).From(spokes, "Geometry", "Curve"),
				b.Node("Town/Way").Setting("Union", false).Set("Width", 3.5f).Set("Deck Height", 0.16f).Set("Colliders", false).From(rings, "Geometry", "Curve"),
				b.Node("Town/Way").Setting("Union", false).Set("Width", 2.5f).Set("Deck Height", 0.16f).Set("Colliders", false).From(paving, "Geometry", "Curve")
					.Label("Boulevard paving"));
			GraphBuilder.NodeRef core = Quarter(b, paths, "Core (hero: the needle)", "CityCore", 4.5f, 30, 28, Home("Disc Tower"), Home("Glass Tower"), 0.25f, _needle, 12, 26, 1,
				3, 100000, _terracedTower, 0.4f, _dome, 0.2f, 26)
				.From(otherWays, "Geometry", "Ways").Set("Push Back", 4f);
			GraphBuilder.NodeRef districts = Quarter(b, paths, "Districts", "CityDistrict", 4.5f, 34, 18, Home("Terrace Row"), _crescent, 0.3f, null, 12, 40, 2,
				3, 100000, Home("Mid-Rise"), 0.35f, _terracedTower, 0.2f)
				.From(otherWays, "Geometry", "Ways").Set("Push Back", 4f);
			GraphBuilder.NodeRef suburbs = Quarter(b, paths, "Suburbs", "Suburb", 4.5f, 18, 14, _villa, Home("Farmhouse"), 0.25f, null, 15, 100000, 3, 3, 7.5f,
				Home("Greenhouse"), 0.1f)
				.From(otherWays, "Geometry", "Ways").Set("Push Back", 4f);
			GraphBuilder.NodeRef stopSpots = b.Node("Town/Along Way").Setting("Sides", "Right").Set("Width", SpokeCorridor).Set("Spacing", 140f).Set("Offset", 3f).Set("Clearance", 5f)
				.From(spokes, "Geometry", "Curve").Label("A stop every 140 m (beyond the cycle lane: the shelter is 3 m deep)");
			GraphBuilder.NodeRef stops = PlaceAlong(b, stopSpots, "Points", "Shuttle Stop").Label("Shuttle stops");
			GraphBuilder.NodeRef keepClear = KeepClear(b, (paths, "Geometry"), (paving, "Geometry"), (core, "Plots"), (districts, "Plots"), (suburbs, "Plots"));
			// A fountain at the city's heart, by the needle
			// The city's heart: a fountain plaza round the needle's foot
			GraphBuilder.NodeRef cityFountain = b.Node("Geometry/Transform").From(GroundAt(b, Vector3.zero, "The plaza's ground"), "Vector", "Translation")
				.From(b.Node("Group/Node Group").Set("Graph", CityGraph("Fountain Plaza")).Set("Seed", 2).Set("Radius", 18f), "Geometry", "Geometry").Label("Fountain plaza");

			// The skywalks: each a raised way on the ground's line, with stairs down at both ends (the Skywalk graph, once
			// per line), its piers kept off the paths and the tram
			GraphBuilder.NodeRef skywalks = b.Node("Group/Repeat").Set("Graph", _skywalk).Set("Iterations", 4)
				.From(OnGround(b, skyLines, "Curve", 15, "Skywalk lines on the ground"), "Geometry", "Lines").Set("Height", SkywalkHeight).Set("Width", SkywalkWidth)
				.From(Join(b, spokes, rings, boulevard, tramLine), "Geometry", "Keep Clear").Label("Skywalks");

			// A tram on a ring line between the districts and the suburbs: track, two trams, stops
			GraphBuilder.NodeRef tramRing = OnGround(b, Rings(b, BoulevardRadius), "Geometry", 3, "The tram ring on the ground");
			GraphBuilder.NodeRef track = b.Node("Group/Node Group").Set("Graph", CityGraph("Tram Track")).Set("Seed", 1).From(tramRing, "Geometry", "Curve").Label("Tram track");
			GraphBuilder.NodeRef tramSpots = b.Node("Geometry/Set Position").Set("Offset", new Vector3(0, CityGraphs.RailTop, 0))
				.From(b.Node("Curve/Curve to Points").Set("Count", 2).From(tramRing, "Geometry", "Curve"), "Points", "Geometry").Label("On the rails");
			GraphBuilder.NodeRef trams = Copies(b, tramSpots, "Geometry", CityGraph("Tram"), "Trams", 3);
			GraphBuilder.NodeRef stopPlaces = b.Node("Town/Along Way").Setting("Sides", "Right").Set("Width", 3f).Set("Spacing", 170f).Set("Offset", 2f).Set("Clearance", 6f)
				.From(Rings(b, BoulevardRadius), "Geometry", "Curve").From(paths, "Geometry", "Keep Clear").Label("A tram stop every 170 m");
			GraphBuilder.NodeRef tramStops = Copies(b, stopPlaces, "Points", CityGraph("Tram Stop"), "Tram stops");

			// Red cycle lanes beside the spokes
			GraphBuilder.NodeRef lanes = b.Node("Group/Node Group").Set("Graph", CityGraph("Cycle Lane")).Set("Seed", 1).Set("Offset", 3.6f)
				.From(OnGround(b, spokes, "Geometry", 3, "The spokes on the ground"), "Geometry", "Curve").Label("Cycle lanes");

			// Wind turbines on the heights round the city
			Pts heights = Cells(b, "Grassland, Scrub, Meadow, Farmland", 18, 1, 160);
			GraphBuilder.NodeRef fromCity = b.Node("Utility/Vector Math").Setting("Operation", "Distance").From(b.Node("Input/Position"), "Position", "A").FromInput("Centre", "B");
			GraphBuilder.NodeRef ring = b.Node("Utility/Boolean Math").From(b.Node("Utility/Compare").Setting("Operation", "Greater Than").Set("B", 235f).From(fromCity, "Value", "A"), "Result", "A")
				.From(b.Node("Utility/Compare").Setting("Operation", "Less Than").Set("B", 340f).From(fromCity, "Value", "A"), "Result", "B");
			GraphBuilder.NodeRef nearby = b.Node("Geometry/Separate Geometry").Setting("Domain", "Point").From(heights.Node, heights.Port, "Geometry").From(ring, "Result", "Selection");
			GraphBuilder.NodeRef turbineSpots = b.Node("Point/Pick Heroes").Set("Count", 5).Set("Spacing", 90f).From(nearby, "Selection", "Points").From(Attr(b, "height"), "Attribute", "Score")
				.Label("The highest ground round the city");
			GraphBuilder.NodeRef turbines = b.Node("Point/Instance on Points").From(turbineSpots, "Heroes", "Points").Set("Rotation", new Vector3(0, 200, 0))
				.From(b.Node("Group/Node Group").Set("Graph", CityGraph("Wind Turbine")).Set("Seed", 4).Label("Wind Turbine"), "Geometry", "Instance").Label("Wind turbines");
			b.Output(Join(b, ways, core, districts, suburbs, stops, cityFountain, track, trams, tramStops, lanes, skywalks, turbines,
				Scoped(b, "Keep Clear", keepClear, "Geometry", b.Node("Group/Node Group").Set("Graph", park).Label("Parks"), "Geometry")));
			AddOutput(b, keepClear, "Geometry", "Keep Clear");
		}

		/// The city's parks: big trees, grass and flowers
		private static void CityPark(GraphBuilder b)
		{
			// A few park buildings well apart (Humble Abode's parks: pavilions, playgrounds, sculptures, shelters)
			GraphBuilder.NodeRef spots = b.Node("Point/Pick Heroes").Set("Count", 8).Set("Spacing", 40f).From(Cells(b, "CityPark", 10, 1, 319).Node, "Geometry", "Points")
				.From(b.Node("Input/Random Value").Set("Seed", 320), "Value", "Score").Label("Park buildings");
			GraphBuilder.NodeRef plots = PlotsAt(b, spots, "Heroes", 13, 14, 321, "Park plots");
			(GraphBuilder.NodeRef, string, GraphBuilder.NodeRef, string) Split2(GraphBuilder.NodeRef from, string port, float share, int seed)
			{
				GraphBuilder.NodeRef pick = b.Node("Input/Random Value").Setting("Type", "Bool").Set("Probability", share).Set("Seed", seed);
				GraphBuilder.NodeRef node = b.Node("Geometry/Separate Geometry").Setting("Domain", "Face").From(from, port, "Geometry").From(pick, "Value", "Selection");
				return (node, "Selection", node, "Inverted");
			}

			(GraphBuilder.NodeRef pav, string pavPort, GraphBuilder.NodeRef rest, string restPort) = Split2(plots, "Geometry", 0.35f, 322);
			(GraphBuilder.NodeRef play, string playPort, GraphBuilder.NodeRef rest2, string rest2Port) = Split2(rest, restPort, 0.4f, 323);
			(GraphBuilder.NodeRef art, string artPort, GraphBuilder.NodeRef shelter, string shelterPort) = Split2(rest2, rest2Port, 0.5f, 324);
			GraphBuilder.NodeRef buildings = Join(b, Civic(b, pav, pavPort, "Pavilion"), Civic(b, play, playPort, "Playground"), Civic(b, art, artPort, "Sculpture"),
				Civic(b, shelter, shelterPort, "Shelter"));

			// Plants off the buildings' plots
			Pts Off(Pts cells) => new(b.Node("Region/Footprint Exclusion").Set("Margin", 1.5f).From(cells.Node, cells.Port, "Geometry").From(plots, "Geometry", "Footprint"), "Geometry");
			Pts plants = Keep(b, Off(Cells(b, "CityPark", 1.8f, 1, 311)), 0.45f, 312);
			(Pts flowers, Pts grass) = Chance(b, plants, 0.3f, 313);
			b.Output(Join(b, buildings,
				MixedTrees(b, Keep(b, Off(Cells(b, "CityPark", 14, 1, 314)), 0.5f, 315), 8, 12, 316, "Oak", "Beech", "Jacaranda"),
				Place(b, grass, "Tuft", Grass, 0.45f, 0.8f, 317),
				Place(b, flowers, "Flower", Flowers[0], 0.6f, 0.9f, 318)));
		}

		/// The market town, laid out as Humble Abode's town centres are: a grid of streets 56 m apart round a square at
		/// its heart, the fountain in the middle, caf� tables and benches round it, the civic hall (the hero) on the
		/// square; the centre's blocks built up with crescents, terrace rows, a lab and a terraced tower, the suburbs'
		/// with villas, farmhouses and the odd greenhouse
		private static void Town(GraphBuilder b)
		{
			Centre(b, LandscapeMap.TownCentre);
			string Street(float x0, float z0, float x1, float z1) => $"{x0},0,{z0}; {(x0 + x1) / 2},0,{(z0 + z1) / 2}; {x1},0,{z1}";
			GraphBuilder.NodeRef main = Lanes(b, "Main streets (round the square)", Street(-28, -112, -28, 112), Street(28, -112, 28, 112), Street(-112, -28, 112, -28),
				Street(-112, 28, 112, 28));
			GraphBuilder.NodeRef back = Lanes(b, "Back streets", Street(-84, -112, -84, 112), Street(84, -112, 84, 112), Street(-112, -84, 112, -84), Street(-112, 84, 112, 84));
			GraphBuilder.NodeRef paths = b.Node("Geometry/Join Geometry").From(main, "Geometry", "Geometry 1").From(back, "Geometry", "Geometry 2").Label("The street grid");
			// The town's own style (TownGraphs): earthen shops and arcades below, white floors with timber balconies above
			GraphBuilder.NodeRef centre = Quarter(b, paths, "Centre (hero: the town hall)", "TownCentre, Suburb", 5, 30, 18, Town("Town Terrace"), Town("Corner House"), 0.25f, Town("Town Hall"),
				12, 24, 11, 8, 100000, Town("Shop House"), 0.35f, null, 0, 30, 1.5f, 4, 2, 84);
			GraphBuilder.NodeRef suburbs = Quarter(b, paths, "Suburbs", "TownCentre, Suburb", 4, 18, 15, _villa, Home("Farmhouse"), 0.25f, null, 14, 100000, 12, 8, 7.5f,
				Home("Greenhouse"), 0.1f, null, 0, 0, 1, 3, 2, 1e6f, 84);

			// The square: the fountain, a walk round it, caf� tables and benches along the walk, planters at its corners
			GraphBuilder.NodeRef heart = b.Node("Mesh/Points").Set("Count", 1).FromInput("Centre", "Position").Label("The town's heart");
			GraphBuilder.NodeRef fountain = Civic(b, PlotsAt(b, heart, "Points", 9.5f, 9.5f, 12, "Fountain plot"), "Geometry", "Fountain").Label("The fountain");
			GraphBuilder.NodeRef walk = b.Node("Geometry/Transform").FromInput("Centre", "Translation")
				.From(b.Node("Curve/Curve Circle").Set("Radius", 15f).Set("Resolution", 24), "Curve", "Geometry").Label("The walk round the fountain");
			GraphBuilder.NodeRef cafes = b.Node("Town/Along Way").Setting("Sides", "Left").Set("Width", 3f).Set("Spacing", 9f).Set("Offset", 2.5f).Set("Clearance", 0f)
				.From(walk, "Geometry", "Curve").Label("Caf� tables");
			GraphBuilder.NodeRef seats = b.Node("Town/Along Way").Setting("Sides", "Right").Set("Width", 3f).Set("Spacing", 8f).Set("Offset", 1f).Set("Clearance", 0f)
				.From(walk, "Geometry", "Curve").Label("Benches");
			GraphBuilder.NodeRef corners = b.Node("Geometry/Transform").FromInput("Centre", "Translation")
				.From(b.Node("Curve/Curve From Points").Set("Points", "-20,0,-20; -20,0,20; 20,0,20; 20,0,-20"), "Curve", "Geometry");
			GraphBuilder.NodeRef pergolaSpots = b.Node("Curve/Curve to Points").Setting("Mode", "Evaluated").From(corners, "Geometry", "Curve").Label("The square's corners");
			GraphBuilder.NodeRef market = b.Node("Geometry/Transform").FromInput("Centre", "Translation")
				.From(b.Node("Curve/Curve Circle").Set("Radius", 21.5f).Set("Resolution", 32), "Curve", "Geometry").Label("The market ring");
			GraphBuilder.NodeRef stalls = b.Node("Town/Along Way").Setting("Sides", "Left").Set("Width", 0.5f).Set("Spacing", 10f).Set("Offset", 0f).Set("Clearance", 0f)
				.From(market, "Geometry", "Curve").Label("Market stalls");
			GraphBuilder.NodeRef square = Join(b, fountain,
				b.Node("Town/Way").Setting("Union", false).Set("Width", 3f).Set("Colliders", false).From(walk, "Geometry", "Curve"),
				PlaceAlong(b, cafes, "Points", "Cafe Table"), PlaceAlong(b, seats, "Points", "Bench"),
				b.Node("Point/Instance on Points").From(pergolaSpots, "Points", "Points")
					.From(b.Node("Group/Node Group").Set("Graph", Town("Square Pergola")).Label("Square Pergola"), "Geometry", "Instance")
					.From(b.Node("Input/Vector"), "Value", "Rotation").Label("Pergolas"),
				b.Node("Point/Instance on Points").From(stalls, "Points", "Points")
					.From(b.Node("Group/Node Group").Set("Graph", Town("Market Stall")).Label("Market Stall"), "Geometry", "Instance").Label("Market stalls")).Label("The square");

			b.Output(Join(b,
				b.Node("Town/Way").Setting("Union", false).Set("Width", 5f).Set("Colliders", false).From(main, "Geometry", "Curve"),
				b.Node("Town/Way").Setting("Union", false).Set("Width", 4f).Set("Deck Height", 0.12f).Set("Colliders", false).From(back, "Geometry", "Curve"),
				centre, suburbs, square));
			GraphBuilder.NodeRef squareEdge = b.Node("Geometry/Transform").FromInput("Centre", "Translation")
				.From(b.Node("Curve/Curve Circle").Set("Radius", 24f).Set("Resolution", 24), "Curve", "Geometry");
			AddOutput(b, KeepClear(b, (paths, "Geometry"), (centre, "Plots"), (suburbs, "Plots"), (squareEdge, "Geometry")), "Geometry", "Keep Clear");
		}

		/// A village on a winding lane, its hero the great tree on the green at its heart
		private static void Village(GraphBuilder b)
		{
			Centre(b, LandscapeMap.VillageCentre);
			GraphBuilder.NodeRef lane = Lanes(b, "Lanes", "-60,0,-10; -25,0,-18; 0,0,-16; 28,0,-22; 62,0,-12", "0,0,-16; -4,0,18; 6,0,50");
			GraphBuilder.NodeRef green = GroundAt(b, Vector3.zero, "The green");
			GraphBuilder.NodeRef tree = b.Node("Geometry/Transform").From(green, "Vector", "Translation").Set("Scale", Vector3.one * 18)
				.From(Dapple(b, b.Node("Group/Node Group").Set("Graph", Trees["Oak"]).Set("Seed", 3).Set("Colour", Autumn), PlantsMaterial), "Geometry", "Geometry")
				.Label("Hero: the great oak");
			// The village's own solarpunk: earthen houses (VillageGraphs), not the city's white terraces
			GeometryGraph earth = VillageGraphs.Load() ?? VillageGraphs.CreateAll();
			GraphBuilder.NodeRef houses = Quarter(b, lane, "Houses", "Village", 3, 13, 10, earth, earth, 0, null, 18, 100000, 21, 6);
			// The earth house sets its own materials (cob on the stucco slot, glass left clean)
			b.Output(Join(b,
				b.Node("Town/Way").Setting("Union", false).Set("Width", 3f).Set("Colliders", false).From(lane, "Geometry", "Curve"),
				houses, tree));
			GraphBuilder.NodeRef round = b.Node("Geometry/Transform").From(green, "Vector", "Translation").From(b.Node("Curve/Curve Circle").Set("Radius", 6f).Set("Resolution", 12), "Curve", "Geometry");
			AddOutput(b, KeepClear(b, (lane, "Geometry"), (houses, "Plots"), (round, "Geometry")), "Geometry", "Keep Clear");
		}

		/// An older ruin: a worn lane, broken foundations along it, and a round tower's stump, the hero
		private static void Ruins(GraphBuilder b)
		{
			Centre(b, LandscapeMap.RuinsSite);
			// The landmarks' Ruin Site (LandmarkGraphs): foundations, tower stumps (the hero), a colonnade, long walls, rubble
			GraphBuilder.NodeRef site = b.Node("Group/Node Group").Setting("Own Object", true).Set("Graph", LandmarkGraphs.Load()["Ruin Site"]).FromInput("Centre", "Site").Set("Yaw", 12f).Set("Size", 80f)
				.Set("Seed", 5).Label("Ruin site (hero: the broken towers)");
			b.Output(site);
			GraphBuilder.NodeRef clear = b.Node("Geometry/Transform").FromInput("Centre", "Translation")
				.From(b.Node("Curve/Curve Circle").Set("Radius", 36f).Set("Resolution", 24), "Curve", "Geometry");
			AddOutput(b, KeepClear(b, (clear, "Geometry")), "Geometry", "Keep Clear");
		}

		/// A working stewardship post: a loop of lane, a few houses, and its lookout tower as the hero
		private static void Stewardship(GraphBuilder b)
		{
			Centre(b, LandscapeMap.StewardshipSite);
			GraphBuilder.NodeRef lane = Rings(b, 18);
			GraphBuilder.NodeRef post = Quarter(b, lane, "Post", "Stewardship", 3, 13, 10, _villa, _villa, 0, null, 14, 24, 41, 6);

			// The post's work (LandmarkGraphs): a weather mast, a seed station, a solar flower array, a landing pad, each
			// set on the ground at its place round the post, with room kept clear round it
			Dictionary<string, GeometryGraph> kits = LandmarkGraphs.Load();
			List<GraphBuilder.NodeRef> parts = new List<GraphBuilder.NodeRef> { b.Node("Town/Way").Setting("Union", false).Set("Width", 3f).Set("Colliders", false).From(lane, "Geometry", "Curve"), post };
			List<(GraphBuilder.NodeRef, string)> clear = new List<(GraphBuilder.NodeRef, string)> { (lane, "Geometry"), (post, "Plots") };
			void PlaceKit(string name, Vector3 offset, float yaw, float room, string label = null)
			{
				GraphBuilder.NodeRef at = GroundAt(b, offset, name + "'s ground");
				parts.Add(b.Node("Geometry/Transform").From(at, "Vector", "Translation").Set("Rotation", new Vector3(0, yaw, 0))
					.From(b.Node("Group/Node Group").Setting("Own Object", true).Set("Graph", kits[name]).Set("Seed", 3)
						.From(at, "Vector", "Site").Set("Yaw", yaw).Label(label ?? name), "Geometry", "Geometry")
					.Label(label ?? name));
				clear.Add((b.Node("Geometry/Transform").From(at, "Vector", "Translation")
					.From(b.Node("Curve/Curve Circle").Set("Radius", room).Set("Resolution", 16), "Curve", "Geometry"), "Geometry"));
			}

			PlaceKit("Weather Mast", new Vector3(-42, 0, 12), 0, 14, "Weather Mast (hero)");
			PlaceKit("Seed Station", new Vector3(38, 0, -4), -90, 12);
			PlaceKit("Solar Flower Array", new Vector3(70, 0, 20), 90, 30);
			PlaceKit("Landing Pad", new Vector3(75, 0, -60), 135, 17);
			b.Output(Join(b, parts.ToArray()));
			AddOutput(b, KeepClear(b, clear.ToArray()), "Geometry", "Keep Clear");
		}

		/// A building graph with its levels of detail (LodGraphs): itself near, a simpler shell from 120 m, a massing
		/// block from 300 m; made once per graph and saved beside the buildings
		private static readonly Dictionary<GeometryGraph, GeometryGraph> WithLevels = new();

		private static GeometryGraph Levels(GeometryGraph graph)
		{
			if (graph == null)
			{
				return null;
			}
			if (!WithLevels.TryGetValue(graph, out GeometryGraph levels))
			{
				WithLevels[graph] = levels = LodGraphs.BuildingWithLevels(graph);
			}
			return levels;
		}

		/// One of the town style's graphs (TownGraphs), made if it isn't saved yet
		private static GeometryGraph Town(string name)
		{
			GeometryGraph graph = TownGraphs.Load(name);
			if (graph != null)
			{
				return graph;
			}
			TownGraphs.CreateAll();
			return TownGraphs.Load(name) ?? throw new System.Exception($"No town graph {name}");
		}

		/// One of the homes agent's building graphs (HomesGraphs), made if it isn't saved yet
		private static GeometryGraph Home(string name)
		{
			GeometryGraph graph = HomesGraphs.Load(name);
			if (graph != null)
			{
				return graph;
			}
			HomesGraphs.CreateAll();
			return HomesGraphs.Load(name) ?? throw new System.Exception($"No homes graph {name}");
		}

		/// The tram line's width as a way: the tram (2.65 m) and a clearance either side
		private const float TramWidth = 6;

		/// The city's tram boulevard: its ring, its whole width (tram and paving) and where its paving runs either side
		private const float BoulevardRadius = 135, BoulevardWidth = 12, BoulevardPaving = 4.5f;

		/// The city's spokes: from Inner to Outer m, swinging Bend turns, the first at Phase degrees
		private const float SpokeInner = 22, SpokeOuter = 215, SpokeBend = 0.05f, SpokePhase = 11;

		/// A spoke's corridor: its 4.5 m path, the cycle lane 3.6 m right of its middle (1.8 m wide) and the same
		/// again on its left, where the skywalks run
		private const float SpokeCorridor = 9.5f;

		/// The skywalks: beside the spokes (Offset from their centre lines, clear of the path and short of the plots),
		/// from Inner to Outer m, Height up (well over a tram)
		private const float SkywalkOffset = 4.2f, SkywalkWidth = 3, SkywalkInner = 40, SkywalkOuter = 180, SkywalkHeight = 7;

		/// Curves made a way of a place's network: each carries its kind and width (WayNode.KindAttribute, WidthAttribute)
		private static GraphBuilder.NodeRef Way(GraphBuilder b, GraphBuilder.NodeRef curves, string port, int kind, float width, string label)
		{
			GraphBuilder.NodeRef kinded = b.Node("Attribute/Store Named Attribute").Setting("Type", "Int").Setting("Domain", "Curve").Set("Name", WayNode.KindAttribute).Set("Value", kind)
				.From(curves, port, "Geometry");
			return b.Node("Attribute/Store Named Attribute").Setting("Domain", "Curve").Set("Name", WayNode.WidthAttribute).Set("Value", width)
				.From(kinded, "Geometry", "Geometry").Label(label);
		}

		/// What a place keeps clear of plants: its paths (curves), plots (faces) and the like, joined
		private static GraphBuilder.NodeRef KeepClear(GraphBuilder b, params (GraphBuilder.NodeRef node, string port)[] parts)
		{
			GraphBuilder.NodeRef join = b.Node("Geometry/Join Geometry").Label("Keep clear");
			for (int i = 0; i < parts.Length; i++)
			{
				join.From(parts[i].node, parts[i].port, "Geometry " + (i + 1));
			}
			return join;
		}

		/// A further geometry output of the graph (after its main one)
		private static void AddOutput(GraphBuilder b, GraphBuilder.NodeRef node, string port, string name)
		{
			b.Graph.AddOutput(name, ValueKind.Geometry);
			b.Link(node, port, b.OutputNode, name);
		}

		// ---- paths, built in the graphs

		private static GeometryGraph _spokes;

		/// The place graph's Centre input: where it stands (default: the map's site, where the terrain made its ground)
		private static void Centre(GraphBuilder b, Vector2 site) =>
			b.Parameter("Centre", ValueKind.Vector, new Vector3(site.x, 0, site.y), tooltip: "Where the place stands (map metres, x and z)");

		/// Rings of path round the Centre, one Curve Circle each (a point every 12 m or so)
		private static GraphBuilder.NodeRef Rings(GraphBuilder b, params float[] radii) =>
			Join(b, radii.Select(r => b.Node("Geometry/Transform").FromInput("Centre", "Translation")
				.From(b.Node("Curve/Curve Circle").Set("Radius", r).Set("Resolution", Mathf.Max(12, Mathf.RoundToInt(r * 2 * Mathf.PI / 12))), "Curve", "Geometry")
				.Label($"Ring at {r:0} m")).ToArray()).Label("Rings");

		/// Spokes from the Centre, gently curving: the Spokes graph turns one spiral spoke about it (bend in turns)
		private static GraphBuilder.NodeRef SpokesFrom(GraphBuilder b, int count, float inner, float outer, float bend, float phase) =>
			b.Node("Group/Node Group").Set("Graph", _spokes ??= Save("Spokes", SpokesGraph)).Set("Count", count).Set("Inner", inner).Set("Outer", outer)
				.Set("Bend", bend).Set("Phase", phase).FromInput("Centre", "Centre").Label("Spokes");

		/// Lanes in the place's own frame (x east, z north, metres from its Centre), moved to the Centre
		private static GraphBuilder.NodeRef Lanes(GraphBuilder b, string label, params string[] points) =>
			b.Node("Geometry/Transform").FromInput("Centre", "Translation")
				.From(Join(b, points.Select(p => b.Node("Curve/Curve From Points").Set("Points", p)).ToArray()), "Geometry", "Geometry").Label(label);

		/// A point on the ground at offset from the Centre (a Foundation under a small circle finds the ground's height):
		/// its "Vector" out
		private static GraphBuilder.NodeRef GroundAt(GraphBuilder b, Vector3 offset, string label)
		{
			GraphBuilder.NodeRef at = b.Node("Utility/Vector Math").Setting("Operation", "Add").FromInput("Centre", "A").Set("B", offset);
			GraphBuilder.NodeRef foot = b.Node("Geometry/Transform").From(at, "Vector", "Translation")
				.From(b.Node("Curve/Curve Circle").Set("Radius", 1f).Set("Resolution", 8), "Curve", "Geometry");
			GraphBuilder.NodeRef ground = b.Node("Building/Foundation").Set("Margin", 0f).From(foot, "Geometry", "Footprint");
			GraphBuilder.NodeRef xz = b.Node("Utility/Separate XYZ").From(at, "Vector", "Vector");
			return b.Node("Utility/Combine XYZ").From(xz, "X", "X").From(ground, "Base Height", "Y").From(xz, "Z", "Z").Label(label);
		}

		private static GeometryGraph _skywalk;

		/// Repeat's body for skywalks: line Iteration of Lines (on the ground) raised Height as a Fair Weather way, with
		/// a flight of stairs at each end running on down its line to the ground (the railings open where they arrive)
		private static void SkywalkGraph(GraphBuilder b)
		{
			b.Parameter("Geometry", ValueKind.Geometry, null).Parameter("Iteration", ValueKind.Int, 0)
				.Parameter("Lines", ValueKind.Geometry, null, tooltip: "The skywalks' lines on the ground, a curve each")
				.Parameter("Height", ValueKind.Float, 7f, tooltip: "The deck's height over the ground (m)")
				.Parameter("Width", ValueKind.Float, 3f)
				.Parameter("Stair Run", ValueKind.Float, 13f, tooltip: "How far each flight runs to reach the ground (m)")
				.Parameter("Keep Clear", ValueKind.Geometry, null, tooltip: "Ways the piers keep off");
			GraphBuilder.NodeRef isThis = b.Node("Utility/Compare").Setting("Operation", "Equal").From(b.Node("Input/Index"), "Index", "A").FromInput("Iteration", "B");
			GraphBuilder.NodeRef line = b.Node("Geometry/Separate Geometry").Setting("Domain", "Curve").FromInput("Lines", "Geometry").From(isThis, "Result", "Selection").Label("This skywalk's line");
			GraphBuilder.NodeRef up = b.Node("Utility/Combine XYZ").FromInput("Height", "Y");
			GraphBuilder.NodeRef Flight(float factor, bool outward, string label)
			{
				GraphBuilder.NodeRef end = b.Node("Curve/Sample Curve").FromInput("Lines", "Curves").Set("Factor", factor).FromInput("Iteration", "Curve Index");
				GraphBuilder.NodeRef top = b.Node("Utility/Vector Math").Setting("Operation", "Add").From(end, "Position", "A").From(up, "Vector", "B");
				GraphBuilder.NodeRef run = b.Node("Utility/Vector Math").Setting("Operation", "Scale").From(end, "Tangent", "A").FromInput("Stair Run", "Scale");
				GraphBuilder.NodeRef foot = b.Node("Utility/Vector Math").Setting("Operation", outward ? "Add" : "Subtract").From(end, "Position", "A").From(run, "Vector", "B");
				return b.Node("Curve/Curve Line").From(top, "Vector", "Start").From(foot, "Vector", "End").Label(label);
			}

			GraphBuilder.NodeRef stairs = Join(b, Flight(0, false, "Stairs at the inner end"), Flight(1, true, "Stairs at the outer end")).Label("Stair lines");
			GraphBuilder.NodeRef deck = b.Node("Town/Way").Setting("Mode", "Raised").Setting("Union", false).FromInput("Height", "Height").FromInput("Width", "Width")
				.From(line, "Selection", "Curve").FromInput("Keep Clear", "Keep Clear").From(stairs, "Geometry", "Openings").Label("Deck");
			GraphBuilder.NodeRef flights = b.Node("Town/Stairs").From(stairs, "Geometry", "Curve").Label("Stairs");
			b.Output(b.Node("Geometry/Join Geometry").FromInput("Geometry", "Geometry 1").From(deck, "Mesh", "Geometry 2").From(flights, "Mesh", "Geometry 3"));
		}

		/// The Spokes graph: Count spokes about Centre from Inner to Outer radius, each a spiral of Bend turns, the
		/// first at Phase degrees (Repeat runs Spoke once per spoke)
		private static void SpokesGraph(GraphBuilder b)
		{
			b.Parameter("Count", ValueKind.Int, 6, tooltip: "How many spokes")
				.Parameter("Inner", ValueKind.Float, 20f, tooltip: "Where they start, from the centre (m)")
				.Parameter("Outer", ValueKind.Float, 200f, tooltip: "Where they end (m)")
				.Parameter("Bend", ValueKind.Float, 0.05f, tooltip: "How far each swings round over its length (turns)")
				.Parameter("Phase", ValueKind.Float, 0f, tooltip: "The first spoke's direction (degrees)")
				.Parameter("Centre", ValueKind.Vector, Vector3.zero);
			GraphBuilder.NodeRef all = b.Node("Group/Repeat").Set("Graph", SpokeBody()).FromInput("Count", "Iterations").FromInput("Count", "Count")
				.FromInput("Inner", "Inner").FromInput("Outer", "Outer").FromInput("Bend", "Bend").FromInput("Phase", "Phase").Label("A spoke each turn");
			b.Output(b.Node("Geometry/Transform").FromInput("Centre", "Translation").From(all, "Geometry", "Geometry"));
		}

		/// Repeat's body for Spokes: spoke Iteration, a spiral turned to its place round the circle, joined to the rest
		private static GeometryGraph SpokeBody()
		{
			GraphBuilder b = GraphBuilder.New("Spoke");
			b.Graph.hideFlags = HideFlags.DontSave;
			b.Parameter("Geometry", ValueKind.Geometry, null).Parameter("Iteration", ValueKind.Int, 0)
				.Parameter("Count", ValueKind.Int, 6).Parameter("Inner", ValueKind.Float, 20f).Parameter("Outer", ValueKind.Float, 200f)
				.Parameter("Bend", ValueKind.Float, 0.05f).Parameter("Phase", ValueKind.Float, 0f);
			GraphBuilder.NodeRef spiral = b.Node("Curve/Curve Spiral").Set("Resolution", 9).Set("Height", 0f).FromInput("Bend", "Rotations")
				.FromInput("Inner", "Start Radius").FromInput("Outer", "End Radius").Label("One spoke");
			GraphBuilder.NodeRef step = b.Node("Utility/Math").Setting("Operation", "Divide").Set("A", 360f).FromInput("Count", "B");
			GraphBuilder.NodeRef angle = b.Node("Utility/Math").Setting("Operation", "Multiply Add").FromInput("Iteration", "A").From(step, "Value", "B").FromInput("Phase", "C");
			GraphBuilder.NodeRef turned = b.Node("Geometry/Transform").From(spiral, "Curve", "Geometry").From(b.Node("Utility/Combine XYZ").From(angle, "Value", "Y"), "Vector", "Rotation")
				.Label("Turned to its place");
			b.Output(b.Node("Geometry/Join Geometry").FromInput("Geometry", "Geometry 1").From(turned, "Geometry", "Geometry 2"));
			return b.Graph;
		}
	}
}
