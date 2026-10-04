using UnityEngine;
using GeometryNodes;
using static GeometryNodes.ExampleGraphs;

namespace Heliopause.GeometryNodes
{
	public static partial class HeliopauseExampleGraphs
	{
		/// Two buildings on whatever ground they stand on (in the examples scene, a plot of rough sloping Unity
		/// Terrain), each on a stone foundation from the ground's low point under it up to its high point, where the
		/// floors start. Foundation's Ground is left unconnected, so it casts onto the scene's colliders along the
		/// renderer's down: the same graph stands on a Unity Terrain or a planet.
		public static void BuildingsOnASlope(GraphBuilder b)
		{
			var hall = b.Node("Building/Footprint").Set("Width", 14f).Set("Depth", 10f);
			var hallAt = b.Node("Geometry/Transform").Set("Translation", new Vector3(-8, 0, 3)).From(hall, "Curve", "Geometry");
			var hallBase = b.Node("Building/Foundation").From(hallAt, "Geometry", "Footprint").Label("Hall foundation");
			var hallFloors = b.Node("Building/Floors").Set("Floors", 3).From(hallAt, "Geometry", "Footprint").From(hallBase, "Base Height", "Base Height");

			var villa = b.Node("Building/Footprint").Setting("Shape", "Capsule").Set("Width", 13f).Set("Depth", 7f).Set("Rotation", 30f);
			var villaAt = b.Node("Geometry/Transform").Set("Translation", new Vector3(9, 0, -6)).From(villa, "Curve", "Geometry");
			var villaBase = b.Node("Building/Foundation").From(villaAt, "Geometry", "Footprint").Label("Villa foundation");
			var villaFloors = b.Node("Building/Floors").Set("Floors", 2).Set("Balconies", true).From(villaAt, "Geometry", "Footprint")
				.From(villaBase, "Base Height", "Base Height");

			b.Output(b.Node("Geometry/Join Geometry").From(hallBase, "Mesh", "Geometry 1").From(hallFloors, "Mesh", "Geometry 2")
				.From(villaBase, "Mesh", "Geometry 3").From(villaFloors, "Mesh", "Geometry 4"));
		}
	}
}
