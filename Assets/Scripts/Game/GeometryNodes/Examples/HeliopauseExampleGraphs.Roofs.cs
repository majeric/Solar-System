using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes
{
	public static partial class HeliopauseExampleGraphs
	{
		/// Five buildings showing the grammar's roofs: the three tower crowns (a cantilevered disc, a planted pergola,
		/// turning rings with a spire), a roof garden and a planted terrace; shrubs on every planting spot.
		public static void RoofGardensAndCrowns(GraphBuilder b)
		{
			GraphBuilder.NodeRef join = b.Node("Geometry/Join Geometry");
			GraphBuilder.NodeRef spots = b.Node("Geometry/Join Geometry");
			int slot = 1;

			void Building(GraphBuilder.NodeRef footprint, Vector3 at, int floors, bool balconies, string node, string setting, string value)
			{
				GraphBuilder.NodeRef placed = b.Node("Geometry/Transform").Set("Translation", at).From(footprint, "Curve", "Geometry");
				GraphBuilder.NodeRef foundation = b.Node("Building/Foundation").From(placed, "Geometry", "Footprint");
				GraphBuilder.NodeRef body = b.Node("Building/Floors").Set("Floors", floors).Set("Balconies", balconies).From(placed, "Geometry", "Footprint")
					.From(foundation, "Base Height", "Base Height");
				GraphBuilder.NodeRef roof = b.Node(node).Setting(setting, value).Set("Seed", slot).From(body, "Roof", "Roof").Label(value);
				GraphBuilder.NodeRef parts = b.Node("Geometry/Join Geometry").From(foundation, "Mesh", "Geometry 1").From(body, "Mesh", "Geometry 2").From(roof, "Mesh", "Geometry 3");
				join.From(parts, "Geometry", "Geometry " + slot);
				spots.From(roof, "Plants", "Geometry " + slot);
				slot++;
			}

			Building(b.Node("Building/Footprint").Set("Width", 12f).Set("Depth", 10f), new Vector3(-15, 0, -11), 4, false, "Building/Crown", "Kind", "Disc");
			Building(b.Node("Building/Footprint").Setting("Shape", "Circle").Set("Width", 10f).Set("Depth", 10f), new Vector3(0, 0, -11), 6, false, "Building/Crown", "Kind", "Rings");
			Building(b.Node("Building/Footprint").Setting("Shape", "Superellipse").Set("Width", 12f).Set("Depth", 12f), new Vector3(15, 0, -11), 3, false, "Building/Crown", "Kind", "Planted");
			Building(b.Node("Building/Footprint").Setting("Shape", "Capsule").Set("Width", 15f).Set("Depth", 8f), new Vector3(-9, 0, 11), 2, false, "Building/Roof Garden", "Style", "Garden");
			Building(b.Node("Building/Footprint").Set("Width", 11f).Set("Depth", 11f), new Vector3(10, 0, 11), 3, true, "Building/Roof Garden", "Style", "Terrace");

			GraphBuilder.NodeRef shrub = b.Node("Mesh/Set Color").Set("Color", RoofGardenNode.Hedge)
				.From(b.Node("Geometry/Transform").Set("Translation", new Vector3(0, 0.5f, 0)).From(b.Node("Mesh/Ico Sphere").Set("Radius", 0.7f), "Mesh", "Geometry"), "Geometry", "Geometry");
			GraphBuilder.NodeRef shrubs = b.Node("Point/Instance on Points").From(spots, "Geometry", "Points").From(shrub, "Geometry", "Instance");
			join.From(shrubs, "Instances", "Geometry " + slot);
			b.Output(join);
		}
	}
}
