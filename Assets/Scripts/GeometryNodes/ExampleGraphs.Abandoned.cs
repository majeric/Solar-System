using UnityEngine;

namespace GeometryNodes
{
	public static partial class ExampleGraphs
	{
		/// A lane in one of Humble Abode's abandoned towns: its 2 m slabs clean, mossy or gone to grass, tufts in the
		/// cracks, houses with dark windows on their plots, and lamp posts of which only about one in four still has
		/// a working light
		public static void AbandonedLane(GraphBuilder b)
		{
			var lane = b.Node("Curve/Curve From Points").Set("Points", "-24,0,-2; -8,0,1; 8,0,-2; 24,0,1").Label("Lane");
			var paving = b.Node("Town/Worn Paving").Set("Width", 4f).Set("Seed", 5).From(lane, "Curve", "Curve");
			var tuft = b.Node("Mesh/Set Color").Set("Color", WornPavingNode.Grass)
				.From(b.Node("Geometry/Transform").Set("Translation", new Vector3(0, 0.2f, 0)).From(b.Node("Mesh/Cone").Set("Vertices", 5).Set("Radius Bottom", 0.3f).Set("Depth", 0.4f), "Mesh", "Geometry"), "Geometry", "Geometry");
			var tufts = b.Node("Point/Instance on Points").From(paving, "Tufts", "Points").From(tuft, "Geometry", "Instance");

			var plots = b.Node("Town/Plots Along Way").Set("Width", 4f).Set("Setback", 3f).Set("Length", 9f).Set("Depth", 7f).Set("Seed", 4)
				.From(lane, "Curve", "Curve");
			var houses = b.Node("Group/For Each Region").Set("Graph", AbandonedHouse()).From(plots, "Plots", "Regions").Label("Empty houses");

			// Lamp posts every 22 m; a quarter keep a real light
			var post = b.Node("Mesh/Set Color").Set("Color", White)
				.From(b.Node("Geometry/Transform").Set("Translation", new Vector3(0, 2, 0)).From(b.Node("Mesh/Cylinder").Set("Vertices", 8).Set("Radius", 0.07f).Set("Depth", 4f), "Mesh", "Geometry"), "Geometry", "Geometry");
			var lit = b.Node("Geometry/Point Light").Set("Position", new Vector3(0, 3.8f, 0)).Set("Color", PointLightNode.WarmWhite).Set("Range", 12f)
				.From(post, "Geometry", "Geometry").Label("Still working");
			var spots = b.Node("Town/Along Way").Set("Width", 4f).Set("Spacing", 22f).From(lane, "Curve", "Curve");
			var working = b.Node("Input/Random Value").Setting("Type", "Bool").Set("Probability", 0.25f).Set("Seed", 7);
			var split = b.Node("Geometry/Separate Geometry").Setting("Domain", "Point").From(spots, "Points", "Geometry").From(working, "Value", "Selection");
			var litPosts = b.Node("Point/Instance on Points").From(split, "Selection", "Points").From(lit, "Geometry", "Instance");
			var darkPosts = b.Node("Point/Instance on Points").From(split, "Inverted", "Points").From(post, "Geometry", "Instance");

			b.Output(b.Node("Geometry/Join Geometry").From(paving, "Mesh", "Geometry 1").From(tufts, "Instances", "Geometry 2").From(houses, "Geometry", "Geometry 3")
				.From(litPosts, "Instances", "Geometry 4").From(darkPosts, "Instances", "Geometry 5"));
		}

		/// For Each Region's body for AbandonedLane: a two-floor house on its foundation, its windows dark
		private static GeometryGraph AbandonedHouse()
		{
			var b = GraphBuilder.New("Abandoned House");
			b.Graph.hideFlags = HideFlags.DontSave;
			b.Parameter("Region", ValueKind.Geometry, null);
			var foundation = b.Node("Building/Foundation").FromInput("Region", "Footprint");
			var floors = b.Node("Building/Floors").Set("Floors", 2).Set("Glass Color", DoorsNode.DarkGlass).FromInput("Region", "Footprint")
				.From(foundation, "Base Height", "Base Height");
			b.Output(b.Node("Geometry/Join Geometry").From(foundation, "Mesh", "Geometry 1").From(floors, "Mesh", "Geometry 2"));
			return b.Graph;
		}
	}
}
