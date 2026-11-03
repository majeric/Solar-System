using System.Collections.Generic;
using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes
{
	public static partial class HeliopauseExampleGraphs
	{
		/// Four of the town grammar's other forms made from the building nodes and plain meshes: the needle (a white
		/// shaft, a glass saucer, a cyan spire; TownGrammar.Needle's numbers at 0.6 scale), a faceted glass dome on a
		/// white drum, a villa with its upper volume turned and shifted over a planted roof, and a crescent stepping
		/// back each floor with a garden strip on every step.
		public static void GrammarForms(GraphBuilder b)
		{
			GraphBuilder.NodeRef join = b.Node("Geometry/Join Geometry");
			int slot = 1;
			void Add(GraphBuilder.NodeRef node, string port) => join.From(node, port, "Geometry " + slot++);

			Add(b.Node("Geometry/Transform").Set("Translation", new Vector3(-14, 0, -14)).Set("Scale", Vector3.one * 0.6f).From(Needle(b), "Geometry", "Geometry")
				.Label("Needle"), "Geometry");
			Add(b.Node("Geometry/Transform").Set("Translation", new Vector3(14, 0, -14)).From(Dome(b, 8), "Geometry", "Geometry").Label("Dome"), "Geometry");

			// The villa: a ground floor, then an upper volume turned 20 degrees and shifted, a garden on top
			GraphBuilder.NodeRef lower = b.Node("Geometry/Transform").Set("Translation", new Vector3(-14, 0, 14))
				.From(b.Node("Building/Footprint").Setting("Shape", "Superellipse").Set("Width", 14f).Set("Depth", 10f), "Curve", "Geometry");
			GraphBuilder.NodeRef upper = b.Node("Geometry/Transform").Set("Translation", new Vector3(-13, 0, 13))
				.From(b.Node("Building/Footprint").Setting("Shape", "Capsule").Set("Width", 11f).Set("Depth", 6.5f).Set("Rotation", 20f), "Curve", "Geometry");
			GraphBuilder.NodeRef ground = b.Node("Building/Floors").Set("Floors", 1).From(lower, "Geometry", "Footprint").Label("Villa ground floor");
			GraphBuilder.NodeRef turned = b.Node("Building/Floors").Set("Floors", 1).From(upper, "Geometry", "Footprint").From(ground, "Top", "Base Height").Label("Turned upper volume");
			GraphBuilder.NodeRef villaGarden = b.Node("Building/Roof Garden").From(turned, "Roof", "Roof");
			GraphBuilder.NodeRef villaDoor = b.Node("Building/Doors").From(lower, "Geometry", "Footprint");
			Add(b.Node("Geometry/Join Geometry").From(ground, "Mesh", "Geometry 1").From(turned, "Mesh", "Geometry 2").From(villaGarden, "Mesh", "Geometry 3")
				.From(villaDoor, "Mesh", "Geometry 4"), "Geometry");

			// The crescent: three floors, each 2 m shallower at the front, a garden strip on every step
			GraphBuilder.NodeRef crescent = b.Node("Geometry/Join Geometry");
			GraphBuilder.NodeRef below = default;
			for (int i = 0; i < 3; i++)
			{
				GraphBuilder.NodeRef tier = b.Node("Geometry/Transform").Set("Translation", new Vector3(12, 0, 14 - i))
					.From(b.Node("Building/Footprint").Setting("Shape", "Band").Set("Width", 24f).Set("Depth", 9f - 2 * i).Set("Sag", 4f), "Curve", "Geometry");
				GraphBuilder.NodeRef floors = b.Node("Building/Floors").Set("Floors", 1).From(tier, "Geometry", "Footprint").Label($"Crescent floor {i + 1}");
				if (i > 0)
				{
					floors.From(below, "Top", "Base Height");
				}
				GraphBuilder.NodeRef strip = b.Node("Building/Roof Garden").From(floors, "Roof", "Roof");
				crescent.From(b.Node("Geometry/Join Geometry").From(floors, "Mesh", "Geometry 1").From(strip, "Mesh", "Geometry 2"), "Geometry", "Geometry " + (i + 1));
				below = floors;
			}

			Add(crescent, "Geometry");
			b.Output(join);
		}

		/// A frustum of n sides from radius r0 at y0 to r1 at y1, joined into slot index of into
		private static void Frustum(GraphBuilder b, GraphBuilder.NodeRef into, int index, float r0, float r1, float y0, float y1, int n, Color colour)
		{
			GraphBuilder.NodeRef cone = b.Node("Mesh/Cone").Set("Vertices", n).Set("Radius Bottom", r0).Set("Radius Top", r1).Set("Depth", y1 - y0);
			GraphBuilder.NodeRef up = b.Node("Geometry/Transform").Set("Translation", new Vector3(0, (y0 + y1) / 2, 0)).From(cone, "Mesh", "Geometry");
			into.From(b.Node("Mesh/Set Color").Set("Color", colour).From(up, "Geometry", "Geometry"), "Geometry", "Geometry " + index);
		}

		/// The grammar's needle at full size (60 m; TownGrammar.Needle's numbers): a white shaft, a glass saucer, a cyan
		/// spire. Its "Geometry" out, standing at the origin.
		public static GraphBuilder.NodeRef Needle(GraphBuilder b)
		{
			const float h = 60;
			const float disc = h * 0.78f;
			GraphBuilder.NodeRef needleA = b.Node("Geometry/Join Geometry");
			Frustum(b, needleA, 1, 7, 7, 0, 5, 16, FloorsNode.Glass);
			Frustum(b, needleA, 2, 3.4f, 2.6f, 0, disc - 5, 12, FloorsNode.White);
			Frustum(b, needleA, 3, 4.5f, 4.5f, h * 0.42f, h * 0.42f + 1.2f, 16, FloorsNode.White);
			Frustum(b, needleA, 4, 2.6f, 12.5f, disc - 5, disc, 20, FloorsNode.White);
			Frustum(b, needleA, 5, 12.5f, 12.5f, disc, disc + 3.6f, 24, FloorsNode.Glass);
			GraphBuilder.NodeRef needleB = b.Node("Geometry/Join Geometry");
			Frustum(b, needleB, 1, 13.2f, 13.2f, disc + 3.6f, disc + 4.2f, 24, FloorsNode.White);
			Frustum(b, needleB, 2, 13.2f, 4, disc + 4.2f, disc + 7, 20, FloorsNode.White);
			Frustum(b, needleB, 3, 2.2f, 1.6f, disc + 7, h * 0.93f, 8, FloorsNode.White);
			Frustum(b, needleB, 4, 0.45f, 0.05f, h * 0.93f, h * 1.08f, 6, CrownNode.Accent);
			return b.Node("Geometry/Join Geometry").From(needleA, "Geometry", "Geometry 1").From(needleB, "Geometry", "Geometry 2");
		}

		/// The grammar's dome of radius r: a white base ring, a glass drum a floor high, a white band, facets of light
		/// glass above, a door at its front (+Z). Its "Geometry" out, standing at the origin.
		public static GraphBuilder.NodeRef Dome(GraphBuilder b, float r)
		{
			GraphBuilder.NodeRef dome = b.Node("Geometry/Join Geometry");
			Frustum(b, dome, 1, r + 0.3f, r + 0.3f, 0, 0.6f, 28, FloorsNode.White);
			Frustum(b, dome, 2, r - 0.2f, r - 0.2f, 0.6f, 3.5f, 28, FloorsNode.Glass);
			Frustum(b, dome, 3, r + 0.5f, r + 0.5f, 3.5f, 4.3f, 28, FloorsNode.White);
			// Its lower half hides inside the drum
			GraphBuilder.NodeRef facets = b.Node("Geometry/Transform").Set("Translation", new Vector3(0, 4.3f, 0)).Set("Scale", new Vector3(1, 0.7f, 1))
				.From(b.Node("Mesh/Ico Sphere").Set("Radius", r * 0.97f).Set("Subdivisions", 2), "Mesh", "Geometry");
			dome.From(b.Node("Mesh/Set Color").Set("Color", FloorsNode.Railing).From(facets, "Geometry", "Geometry"), "Geometry", "Geometry 4");

			// White ribs over the glass, as the grammar's dome has: twelve meridians and two rings
			GraphBuilder.NodeRef ribs = b.Node("Geometry/Join Geometry");
			int rib = 1;
			float radius = r * 0.97f * 1.01f;
			Vector3 On(float a, float t) => new(radius * Mathf.Cos(t) * Mathf.Cos(a), 4.3f + radius * 0.7f * Mathf.Sin(t), radius * Mathf.Cos(t) * Mathf.Sin(a));
			string Points(IEnumerable<Vector3> ps) =>
				string.Join("; ", System.Linq.Enumerable.Select(ps, p => string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0:0.###},{1:0.###},{2:0.###}", p.x, p.y, p.z)));
			List<(string, bool)> curves = new List<(string, bool)>();
			for (int k = 0; k < 12; k++)
			{
				float a = k * Mathf.PI * 2 / 12;
				curves.Add((Points(System.Linq.Enumerable.Select(System.Linq.Enumerable.Range(0, 9), i => On(a, i * Mathf.PI / 2 / 8.4f))), false));
			}

			foreach (float t in new[] { Mathf.PI / 7, Mathf.PI / 3.2f })
			{
				curves.Add((Points(System.Linq.Enumerable.Select(System.Linq.Enumerable.Range(0, 24), i => On(i * Mathf.PI * 2 / 24, t))), true));
			}
			GraphBuilder.NodeRef group = ribs;
			foreach ((string points, bool cyclic) in curves)
			{
				if (rib > 8)
				{
					group = b.Node("Geometry/Join Geometry").From(group, "Geometry", "Geometry 1");
					rib = 2;
				}

				group.From(b.Node("Curve/Curve From Points").Setting("Cyclic", cyclic).Set("Points", points), "Curve", "Geometry " + rib++);
			}

			GraphBuilder.NodeRef profile = b.Node("Curve/Curve Circle").Setting("Plane", "XY").Set("Radius", 0.1f).Set("Resolution", 5);
			// Capped, so each meridian's ends are closed rather than open tubes
			GraphBuilder.NodeRef struts = b.Node("Curve/Curve to Mesh").Set("Fill Caps", true).From(group, "Geometry", "Curve").From(profile, "Curve", "Profile Curve");
			dome.From(b.Node("Mesh/Set Color").Set("Color", FloorsNode.White).From(struts, "Mesh", "Geometry"), "Geometry", "Geometry 6");
			GraphBuilder.NodeRef door = b.Node("Building/Doors").Set("Width", 2.4f).Set("Height", 2.8f).Set("Offset", 0.5f)
				.From(b.Node("Building/Footprint").Setting("Shape", "Circle").Set("Width", 2 * r).Set("Resolution", 28), "Curve", "Footprint");
			dome.From(door, "Mesh", "Geometry 5");
			return dome;
		}
	}
}
