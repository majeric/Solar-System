using UnityEngine;
using GeometryNodes;
using static GeometryNodes.ExampleGraphs;

namespace Heliopause.GeometryNodes
{
	public static partial class HeliopauseExampleGraphs
	{
		/// The clearing round a stewardship post (m): Humble Abode's working posts stand in clearings 25-36 m across
		public const float StewardshipClearing = 17;

		/// Where the post's weather mast stands, the hero: the tallest thing for kilometres, its beacon the light
		/// that says someone still looks after this land
		public static readonly Vector3 StewardshipMast = new(-12, 0, -6);

		/// One of Humble Abode's working stewardship posts: a single-storey villa (a turned upper terrace and a roof
		/// garden) with a real lamp over its door, a footpath in from the south, and the post's kits from
		/// LandmarkGraphs: the Weather Mast (the hero, 22 m) to the south-west and the Seed Station (its glass seed
		/// dome, silos and racks) to the east, facing the path; all in a clearing 34 m across, oaks round it. mast
		/// and station are the saved kit graphs (Seed in, Geometry out); either missing is left out.
		public static void StewardshipPost(GraphBuilder b, GeometryGraph mast, GeometryGraph station)
		{
			var parts = new System.Collections.Generic.List<(GraphBuilder.NodeRef, string)>();

			// The footpath in from the south to the door
			var path = b.Node("Curve/Curve From Points").Set("Points", "2,0,-25; 1.5,0,-12; 2,0,2").Label("Footpath");
			parts.Add((b.Node("Town/Way").Set("Width", 1.8f).From(path, "Curve", "Curve"), "Mesh"));

			// The villa: one storey, a smaller turned terrace room on its roof, gardens on both roofs, its door to the path
			var lower = b.Node("Geometry/Transform").Set("Translation", new Vector3(2, 0, 8))
				.From(b.Node("Building/Footprint").Setting("Shape", "Superellipse").Set("Width", 13f).Set("Depth", 8.5f), "Curve", "Geometry").Label("Villa footprint");
			var upper = b.Node("Geometry/Transform").Set("Translation", new Vector3(3, 0, 9))
				.From(b.Node("Building/Footprint").Setting("Shape", "Capsule").Set("Width", 7f).Set("Depth", 4.5f).Set("Rotation", 15f), "Curve", "Geometry");
			var foundation = b.Node("Building/Foundation").Set("Margin", 0.6f).From(lower, "Geometry", "Footprint");
			var ground = b.Node("Building/Floors").Set("Floors", 1).From(lower, "Geometry", "Footprint").From(foundation, "Base Height", "Base Height").Label("Single storey");
			var room = b.Node("Building/Floors").Set("Floors", 1).Set("Floor Height", 3.2f).From(upper, "Geometry", "Footprint").From(ground, "Top", "Base Height")
				.Label("Turned roof room");
			var garden = b.Node("Building/Roof Garden").From(ground, "Roof", "Roof");
			var roomGarden = b.Node("Building/Roof Garden").From(room, "Roof", "Roof");
			var door = b.Node("Building/Doors").Set("Offset", 0.3f).From(lower, "Geometry", "Footprint").From(foundation, "Base Height", "Base Height")
				.From(path, "Curve", "Face Towards");
			parts.Add((b.Node("Geometry/Join Geometry").From(foundation, "Mesh", "Geometry 1").From(ground, "Mesh", "Geometry 2").From(room, "Mesh", "Geometry 3")
				.From(garden, "Mesh", "Geometry 4").From(roomGarden, "Mesh", "Geometry 5").From(door, "Mesh", "Geometry 6").Label("Villa"), "Geometry"));

			// A real lamp over the door: a white fitting on a bracket, its light just below it
			var fitting = b.Node("Mesh/Set Color").Set("Color", White)
				.From(b.Node("Geometry/Transform").Set("Translation", new Vector3(0, 3.15f, 0.25f)).From(b.Node("Mesh/Cube").Set("Size", new Vector3(0.35f, 0.18f, 0.45f)), "Mesh", "Geometry"), "Geometry", "Geometry");
			var lamp = b.Node("Geometry/Point Light").Set("Position", new Vector3(0, 2.95f, 0.4f)).Set("Color", PointLightNode.WarmWhite).Set("Range", 9f).Set("Intensity", 1.2f)
				.From(fitting, "Geometry", "Geometry").Label("Lamp over the door");
			parts.Add((b.Node("Point/Instance on Points").From(door, "Doors", "Points").From(lamp, "Geometry", "Instance").Label("At the door"), "Instances"));

			// The kits, standing on the ground where the post put them
			if (mast != null)
			{
				parts.Add((b.Node("Geometry/Transform").Set("Translation", StewardshipMast).Set("Rotation", new Vector3(0, 20, 0))
					.From(b.Node("Group/Node Group").Set("Graph", mast).Set("Seed", 1).Label("Weather Mast (the hero)"), "Geometry", "Geometry"), "Geometry"));
			}
			if (station != null)
			{
				parts.Add((b.Node("Geometry/Transform").Set("Translation", new Vector3(12, 0, -5)).Set("Rotation", new Vector3(0, -90, 0))
					.From(b.Node("Group/Node Group").Set("Graph", station).Set("Seed", 1).Label("Seed Station"), "Geometry", "Geometry"), "Geometry"));
			}

			// Oaks round the clearing, none within it or at the mast's foot
			var field = b.Node("Mesh/Grid").Set("Size X", 49f).Set("Size Y", 49f).Set("Vertices X", 2).Set("Vertices Y", 2);
			var spots = b.Node("Point/Distribute Points on Faces").Setting("Mode", "Poisson Disk").Set("Distance Min", 5.5f).Set("Density Max", 1f).Set("Seed", 11)
				.From(field, "Mesh", "Mesh");
			var position = b.Node("Input/Position");
			var inClearing = b.Node("Utility/Compare").Setting("Operation", "Less Than").Set("B", StewardshipClearing)
				.From(b.Node("Utility/Vector Math").Setting("Operation", "Length").From(position, "Position", "A"), "Value", "A");
			var byMast = b.Node("Utility/Compare").Setting("Operation", "Less Than").Set("B", 9f)
				.From(b.Node("Utility/Vector Math").Setting("Operation", "Distance").Set("B", StewardshipMast).From(position, "Position", "A"), "Value", "A");
			var cleared = b.Node("Geometry/Delete Geometry").Setting("Domain", "Point").From(spots, "Points", "Geometry")
				.From(b.Node("Utility/Boolean Math").Setting("Operation", "Or").From(inClearing, "Result", "A").From(byMast, "Result", "B"), "Result", "Selection")
				.Label("The clearing");
			var oak = b.Node("Plant/Tree").Setting("Species", "Oak").Set("Height", 1f).Set("Seed", 4).Label("Oak");
			var height = b.Node("Input/Random Value").Set("Min", 6f).Set("Max", 9f).Set("Seed", 12);
			var turn = b.Node("Input/Random Value").Setting("Type", "Vector").Set("Min Vector", Vector3.zero).Set("Max Vector", new Vector3(0, 360, 0)).Set("Seed", 13);
			parts.Add((b.Node("Point/Instance on Points").From(cleared, "Geometry", "Points").From(oak, "Mesh", "Instance")
				.From(b.Node("Utility/Combine XYZ").From(height, "Value", "X").From(height, "Value", "Y").From(height, "Value", "Z"), "Vector", "Scale")
				.From(turn, "Value", "Rotation").Label("Oaks round the clearing"), "Instances"));

			b.Output(JoinAll(b, parts));
			b.Graph.AddOutput("Trees", ValueKind.Geometry);
			b.Link(cleared, "Geometry", b.OutputNode, "Trees");
		}
	}
}
