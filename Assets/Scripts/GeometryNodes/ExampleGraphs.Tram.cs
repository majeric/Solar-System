using UnityEngine;

namespace GeometryNodes
{
	public static partial class ExampleGraphs
	{
		/// The tram's default speed (m/s)
		public const float TramSpeed = 4f;

		/// A tram car going round its track by itself: Scene Time x Speed is how far it has come, wrapped round the
		/// track's length, and Sample Curve at that distance places and turns the car. The clock is Live, so the
		/// renderer bakes the track and the car once and each frame only moves the car.
		public static void Tram(GraphBuilder b)
		{
			b.Parameter("Speed", ValueKind.Float, TramSpeed, 0, 15, true);
			var track = TramTrack(b);

			// The bed and two cyan rails 1.44 m apart, swept along the track
			var bedProfile = b.Node("Curve/Quadrilateral").Set("Width", 2.6f).Set("Height", 0.3f).Label("Bed profile");
			var bed = b.Node("Curve/Curve to Mesh").Set("Fill Caps", true).From(track, "Curve", "Curve").From(bedProfile, "Curve", "Profile Curve");
			var bedUp = b.Node("Geometry/Transform").Set("Translation", new Vector3(0, 0.15f, 0)).From(bed, "Mesh", "Geometry");
			var bedStone = b.Node("Mesh/Set Color").Set("Color", Stone).From(bedUp, "Geometry", "Geometry").Label("Track bed");
			var railLeft = b.Node("Curve/Offset Curve").Set("Offset", -0.72f).From(track, "Curve", "Curve");
			var railRight = b.Node("Curve/Offset Curve").Set("Offset", 0.72f).From(track, "Curve", "Curve");
			var railLines = b.Node("Geometry/Join Geometry").From(railLeft, "Curve", "Geometry 1").From(railRight, "Curve", "Geometry 2");
			var railProfile = b.Node("Curve/Quadrilateral").Set("Width", 0.1f).Set("Height", 0.12f).Label("Rail profile");
			var rails = b.Node("Curve/Curve to Mesh").Set("Fill Caps", true).From(railLines, "Geometry", "Curve").From(railProfile, "Curve", "Profile Curve");
			var railsUp = b.Node("Geometry/Transform").Set("Translation", new Vector3(0, 0.36f, 0)).From(rails, "Mesh", "Geometry");
			var railCyan = b.Node("Mesh/Set Color").Set("Color", new Color(0.2f, 0.8f, 0.85f)).From(railsUp, "Geometry", "Geometry").Label("Rails (cyan: transit)");

			// The car, built standing at the origin facing +Z: a white body with a blue glass band, on the rails
			var body = b.Node("Mesh/Cube").Set("Size", new Vector3(2.3f, 2.4f, 7f));
			var bodyWhite = b.Node("Mesh/Set Color").Set("Color", White).From(body, "Mesh", "Geometry");
			var band = b.Node("Mesh/Cube").Set("Size", new Vector3(2.36f, 0.8f, 6.4f));
			var bandUp = b.Node("Geometry/Transform").Set("Translation", new Vector3(0, 0.35f, 0)).From(band, "Mesh", "Geometry");
			var bandGlass = b.Node("Mesh/Set Color").Set("Color", Glass).From(bandUp, "Geometry", "Geometry").Label("Windows");
			var car = b.Node("Geometry/Join Geometry").From(bodyWhite, "Geometry", "Geometry 1").From(bandGlass, "Geometry", "Geometry 2");
			var carUp = b.Node("Geometry/Transform").Set("Translation", new Vector3(0, 1.66f, 0)).From(car, "Geometry", "Geometry").Label("Car on the rails");

			// Where it is: Speed x Scene Time along the track, wrapped round its length, and which way the track runs there
			var time = b.Node(SceneTimeNode.Path);
			var travelled = b.Node("Utility/Math").Setting("Operation", "Multiply").From(time, "Seconds", "A").FromInput("Speed", "B").Label("Distance travelled");
			var length = b.Node("Curve/Curve Length").From(track, "Curve", "Curve");
			var along = b.Node("Utility/Math").Setting("Operation", "Wrap").Set("C", 0f).From(travelled, "Value", "A").From(length, "Length", "B").Label("Round the track");
			var sample = b.Node("Curve/Sample Curve").Setting("Mode", "Length").From(track, "Curve", "Curves").From(along, "Value", "Length");
			var heading = b.Node("Utility/Separate XYZ").From(sample, "Tangent", "Vector");
			var yaw = b.Node("Utility/Math").Setting("Operation", "Arctan2").From(heading, "X", "A").From(heading, "Z", "B");
			var degrees = b.Node("Utility/Math").Setting("Operation", "To Degrees").From(yaw, "Value", "A");
			var turn = b.Node("Utility/Combine XYZ").From(degrees, "Value", "Y").Label("Facing along the track");
			var moving = b.Node("Geometry/Transform").From(carUp, "Geometry", "Geometry").From(sample, "Position", "Translation").From(turn, "Vector", "Rotation")
				.Label("Tram car");

			b.Output(b.Node("Geometry/Join Geometry").From(bedStone, "Geometry", "Geometry 1").From(railCyan, "Geometry", "Geometry 2").From(moving, "Geometry", "Geometry 3"));
		}

		/// The tram's track: a 40 x 16 m loop with 6 m round bends, lying on the ground
		public static GraphBuilder.NodeRef TramTrack(GraphBuilder b)
		{
			var corners = b.Node("Curve/Curve From Points").Setting("Cyclic", true).Set("Points", "-20,0,-8; 20,0,-8; 20,0,8; -20,0,8").Label("Track corners");
			return b.Node("Curve/Fillet Curve").Set("Radius", 6f).Set("Count", 12).From(corners, "Curve", "Curve").Label("Track");
		}
	}
}
