using UnityEngine;

namespace GeometryNodes
{
	public static partial class ExampleGraphs
	{
		/// Four of the town grammar's other forms made from the building nodes and plain meshes: the needle (a white
		/// shaft, a glass saucer, a cyan spire; TownGrammar.Needle's numbers at 0.6 scale), a faceted glass dome on a
		/// white drum, a villa with its upper volume turned and shifted over a planted roof, and a crescent stepping
		/// back each floor with a garden strip on every step.
		public static void GrammarForms(GraphBuilder b)
		{
			var join = b.Node("Geometry/Join Geometry");
			var slot = 1;
			void Add(GraphBuilder.NodeRef node, string port) => join.From(node, port, "Geometry " + slot++);

			// A frustum of n sides from radius r0 at y0 to r1 at y1
			GraphBuilder.NodeRef Frustum(GraphBuilder.NodeRef into, int index, float r0, float r1, float y0, float y1, int n, Color colour)
			{
				var cone = b.Node("Mesh/Cone").Set("Vertices", n).Set("Radius Bottom", r0).Set("Radius Top", r1).Set("Depth", y1 - y0);
				var up = b.Node("Geometry/Transform").Set("Translation", new Vector3(0, (y0 + y1) / 2, 0)).From(cone, "Mesh", "Geometry");
				into.From(b.Node("Mesh/Set Color").Set("Color", colour).From(up, "Geometry", "Geometry"), "Geometry", "Geometry " + index);
				return into;
			}

			// The needle, 60 m in the grammar's numbers, set down at 0.6 scale
			const float h = 60;
			const float disc = h * 0.78f;
			var needleA = b.Node("Geometry/Join Geometry");
			Frustum(needleA, 1, 7, 7, 0, 5, 16, FloorsNode.Glass);
			Frustum(needleA, 2, 3.4f, 2.6f, 0, disc - 5, 12, FloorsNode.White);
			Frustum(needleA, 3, 4.5f, 4.5f, h * 0.42f, h * 0.42f + 1.2f, 16, FloorsNode.White);
			Frustum(needleA, 4, 2.6f, 12.5f, disc - 5, disc, 20, FloorsNode.White);
			Frustum(needleA, 5, 12.5f, 12.5f, disc, disc + 3.6f, 24, FloorsNode.Glass);
			var needleB = b.Node("Geometry/Join Geometry");
			Frustum(needleB, 1, 13.2f, 13.2f, disc + 3.6f, disc + 4.2f, 24, FloorsNode.White);
			Frustum(needleB, 2, 13.2f, 4, disc + 4.2f, disc + 7, 20, FloorsNode.White);
			Frustum(needleB, 3, 2.2f, 1.6f, disc + 7, h * 0.93f, 8, FloorsNode.White);
			Frustum(needleB, 4, 0.45f, 0.05f, h * 0.93f, h * 1.08f, 6, CrownNode.Accent);
			var needle = b.Node("Geometry/Transform").Set("Translation", new Vector3(-14, 0, -14)).Set("Scale", Vector3.one * 0.6f)
				.From(b.Node("Geometry/Join Geometry").From(needleA, "Geometry", "Geometry 1").From(needleB, "Geometry", "Geometry 2"), "Geometry", "Geometry").Label("Needle");
			Add(needle, "Geometry");

			// The dome: a white base ring, a glass drum a floor high, a white band, facets of light glass above
			const float r = 8;
			var dome = b.Node("Geometry/Join Geometry");
			Frustum(dome, 1, r + 0.3f, r + 0.3f, 0, 0.6f, 28, FloorsNode.White);
			Frustum(dome, 2, r - 0.2f, r - 0.2f, 0.6f, 3.5f, 28, FloorsNode.Glass);
			Frustum(dome, 3, r + 0.5f, r + 0.5f, 3.5f, 4.3f, 28, FloorsNode.White);
			// Its lower half hides inside the drum
			var facets = b.Node("Geometry/Transform").Set("Translation", new Vector3(0, 4.3f, 0)).Set("Scale", new Vector3(1, 0.7f, 1))
				.From(b.Node("Mesh/Ico Sphere").Set("Radius", r * 0.97f).Set("Subdivisions", 2), "Mesh", "Geometry");
			dome.From(b.Node("Mesh/Set Color").Set("Color", FloorsNode.Railing).From(facets, "Geometry", "Geometry"), "Geometry", "Geometry 4");
			var domeDoor = b.Node("Building/Doors").Set("Width", 2.4f).Set("Height", 2.8f).Set("Offset", 0.5f)
				.From(b.Node("Building/Footprint").Setting("Shape", "Circle").Set("Width", 2 * r).Set("Resolution", 28), "Curve", "Footprint");
			dome.From(domeDoor, "Mesh", "Geometry 5");
			Add(b.Node("Geometry/Transform").Set("Translation", new Vector3(14, 0, -14)).From(dome, "Geometry", "Geometry").Label("Dome"), "Geometry");

			// The villa: a ground floor, then an upper volume turned 20 degrees and shifted, a garden on top
			var lower = b.Node("Geometry/Transform").Set("Translation", new Vector3(-14, 0, 14))
				.From(b.Node("Building/Footprint").Setting("Shape", "Superellipse").Set("Width", 14f).Set("Depth", 10f), "Curve", "Geometry");
			var upper = b.Node("Geometry/Transform").Set("Translation", new Vector3(-13, 0, 13))
				.From(b.Node("Building/Footprint").Setting("Shape", "Capsule").Set("Width", 11f).Set("Depth", 6.5f).Set("Rotation", 20f), "Curve", "Geometry");
			var ground = b.Node("Building/Floors").Set("Floors", 1).From(lower, "Geometry", "Footprint").Label("Villa ground floor");
			var turned = b.Node("Building/Floors").Set("Floors", 1).From(upper, "Geometry", "Footprint").From(ground, "Top", "Base Height").Label("Turned upper volume");
			var villaGarden = b.Node("Building/Roof Garden").From(turned, "Roof", "Roof");
			var villaDoor = b.Node("Building/Doors").From(lower, "Geometry", "Footprint");
			Add(b.Node("Geometry/Join Geometry").From(ground, "Mesh", "Geometry 1").From(turned, "Mesh", "Geometry 2").From(villaGarden, "Mesh", "Geometry 3")
				.From(villaDoor, "Mesh", "Geometry 4"), "Geometry");

			// The crescent: three floors, each 2 m shallower at the front, a garden strip on every step
			var crescent = b.Node("Geometry/Join Geometry");
			GraphBuilder.NodeRef below = default;
			for (var i = 0; i < 3; i++)
			{
				var tier = b.Node("Geometry/Transform").Set("Translation", new Vector3(12, 0, 14 - i))
					.From(b.Node("Building/Footprint").Setting("Shape", "Band").Set("Width", 24f).Set("Depth", 9f - 2 * i).Set("Sag", 4f), "Curve", "Geometry");
				var floors = b.Node("Building/Floors").Set("Floors", 1).From(tier, "Geometry", "Footprint").Label($"Crescent floor {i + 1}");
				if (i > 0) floors.From(below, "Top", "Base Height");
				var strip = b.Node("Building/Roof Garden").From(floors, "Roof", "Roof");
				crescent.From(b.Node("Geometry/Join Geometry").From(floors, "Mesh", "Geometry 1").From(strip, "Mesh", "Geometry 2"), "Geometry", "Geometry " + (i + 1));
				below = floors;
			}

			Add(crescent, "Geometry");
			b.Output(join);
		}
	}
}
