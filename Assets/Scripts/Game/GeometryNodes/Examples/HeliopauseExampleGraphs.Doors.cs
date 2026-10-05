using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes
{
	public static partial class HeliopauseExampleGraphs
	{
		/// Doors the grammar's way: a crescent of shops with a 3 m door every 12 m along its bowed front, a row of
		/// houses with a door every 8 m, and a tower with one framed front door; each on its foundation.
		public static void Doors(GraphBuilder b)
		{
			GraphBuilder.NodeRef join = b.Node("Geometry/Join Geometry");
			int slot = 1;

			void Building(GraphBuilder.NodeRef footprint, Vector3 at, int floors, string mode, float width, float spacing)
			{
				GraphBuilder.NodeRef placed = b.Node("Geometry/Transform").Set("Translation", at).From(footprint, "Curve", "Geometry");
				GraphBuilder.NodeRef foundation = b.Node("Building/Foundation").From(placed, "Geometry", "Footprint");
				GraphBuilder.NodeRef body = b.Node("Building/Floors").Set("Floors", floors).From(placed, "Geometry", "Footprint").From(foundation, "Base Height", "Base Height");
				GraphBuilder.NodeRef doors = b.Node("Building/Doors").Setting("Mode", mode).Set("Width", width).Set("Spacing", spacing)
					.From(placed, "Geometry", "Footprint").From(foundation, "Base Height", "Base Height").Label(mode == "Front" ? "Front door" : $"A door every {spacing} m");
				join.From(b.Node("Geometry/Join Geometry").From(foundation, "Mesh", "Geometry 1").From(body, "Mesh", "Geometry 2").From(doors, "Mesh", "Geometry 3"),
					"Geometry", "Geometry " + slot++);
			}

			Building(b.Node("Building/Footprint").Setting("Shape", "Band").Set("Width", 40f).Set("Depth", 9f).Set("Sag", 5f), new Vector3(0, 0, 8), 2, "Along Front", 3f, 12f);
			Building(b.Node("Building/Footprint").Set("Width", 24f).Set("Depth", 7f).Set("Corner Radius", 1f), new Vector3(-8, 0, -14), 2, "Along Front", 1.4f, 8f);
			Building(b.Node("Building/Footprint").Setting("Shape", "Superellipse").Set("Width", 10f).Set("Depth", 10f), new Vector3(14, 0, -14), 5, "Front", 1.8f, 12f);
			b.Output(join);
		}
	}
}
