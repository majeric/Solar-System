using System;
using System.Collections.Generic;
using UnityEngine;
using GeometryNodes;
using GeometryNodes.Editor;

namespace Heliopause.GeometryNodes.Editor
{
	/// The examples that show the saved building graphs (HomesGraphs, CivicGraphs, TownGraphs, VillageGraphs,
	/// LandmarkGraphs) on plots, loaded from their assets rather than rebuilt, so the examples show what the
	/// landscape builds. A family too big for one 50 m plot is split over several. Run its Create menu first (Create
	/// Homes Graphs and so on): a building not yet made leaves its plot empty.
	public static partial class HeliopauseExamples
	{
		/// The showcase examples, by name, in the order they join the examples (a property: partial classes' static
		/// fields initialise in no set order)
		public static (string name, Action<GraphBuilder> build)[] Buildings => new (string name, Action<GraphBuilder> build)[]
		{
			("Homes", b => HeliopauseExampleGraphs.BuildingShowcase(b,
				Row(Home("Terrace Row"), Home("Shed")),
				Row(Home("Glass Tower"), Home("Summit Hut")))),
			("Mid-Rise", b => HeliopauseExampleGraphs.BuildingShowcase(b, Row(Home("Mid-Rise")), Row(Home("Silo")))),
			("Disc Tower", b => HeliopauseExampleGraphs.BuildingShowcase(b, Row(Home("Disc Tower")), Row(Home("Greenhouse")))),
			("Farm", b => HeliopauseExampleGraphs.BuildingShowcase(b, Row(Home("Farmhouse"), Home("Barn")), Row(Home("Shed", 2), Home("Silo", 2)))),
			("Civic Hall", b => HeliopauseExampleGraphs.BuildingShowcase(b, Row(Civic("Civic Hall")), Row(Civic("Lab"), Civic("Observatory")))),
			("School", b => HeliopauseExampleGraphs.BuildingShowcase(b, Row(Civic("School")), Row(Civic("Sports Stand"), Civic("Playground"), Civic("Sculpture")))),
			("Park", b => HeliopauseExampleGraphs.BuildingShowcase(b,
				Row(Civic("Pavilion"), Civic("Fountain"), Civic("Shelter"), Civic("Lookout")),
				Row(Civic("Boathouse")))),
			("Town Style", b => HeliopauseExampleGraphs.BuildingShowcase(b,
				Row(Town("Town Hall"), Town("Shop House")),
				Row(Town("Town Terrace"), Town("Corner House")))),
			("Village", b => HeliopauseExampleGraphs.BuildingShowcase(b, Row(Earth(1), Earth(2), Earth(3)), Row(Earth(4), Earth(5), Earth(6)))),
			("Stewardship Post", b => HeliopauseExampleGraphs.StewardshipPost(b, Landmark("Weather Mast"), Landmark("Seed Station"))),
			("Landing Pad", b => Kit(b, "Landing Pad")),
			("Solar Flower Array", b => Kit(b, "Solar Flower Array")),
		};

		private static HeliopauseExampleGraphs.ShowcasePlot[] Row(params HeliopauseExampleGraphs.ShowcasePlot[] plots) => plots;

		private static HeliopauseExampleGraphs.ShowcasePlot Home(string name, int seed = 1) => new(name, HomesGraphs.Load(name), HomesGraphs.PlotSizes[name], seed);
		private static HeliopauseExampleGraphs.ShowcasePlot Civic(string name, int seed = 1) => new(name, CivicGraphs.Load(name), CivicGraphs.Plots[name], seed);
		private static HeliopauseExampleGraphs.ShowcasePlot Town(string name, int seed = 1) => new(name, TownGraphs.Load(name), TownGraphs.Plots[name], seed);

		/// The village's Earth House on the 13 x 10 m plot VillageGraphs designs it for
		private static HeliopauseExampleGraphs.ShowcasePlot Earth(int seed) => new("Earth House", VillageGraphs.Load(), new Vector2(13, 10), seed);

		/// A landmark kit by name, or null before Create Landmark Graphs has run (never made here: that's its menu's job)
		private static GeometryGraph Landmark(string name) =>
			UnityEditor.AssetDatabase.LoadAssetAtPath<GeometryGraph>($"{LandmarkGraphs.Folder}/{name}.asset");

		/// A kit alone in the middle of its plot (it stands on y = 0 at the origin)
		private static void Kit(GraphBuilder b, string name)
		{
			var graph = Landmark(name);
			if (graph == null)
			{
				b.Output(b.Node("Geometry/Join Geometry"));
				return;
			}

			b.Output(b.Node("Group/Node Group").Set("Graph", graph).Set("Seed", 1).Label(name), "Geometry");
		}
	}
}
