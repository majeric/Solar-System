using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using GeometryNodes;
using static GeometryNodes.Editor.GeometryNodesTests;

namespace Heliopause.GeometryNodes.Editor
{
	public partial class HeliopauseNodesTests
	{
		/// Two floors and the 0.5 m roof rim: the roof the roof tests build on
		private const float Roof = 2 * FloorsNode.FloorHeight + 0.5f;

		/// A two-floor 12 x 10 block (roof at Roof) with a roof node on its Roof; outputs Mesh (block and roof),
		/// the roof node's Mesh, Plants and Top
		private static GraphResult RoofOn(string node, string setting, string value, string shape = "Rounded Rect")
		{
			return Run(b =>
			{
				GraphBuilder.NodeRef fp = b.Node("Building/Footprint").Setting("Shape", shape).Set("Width", 12f).Set("Depth", 10f);
				GraphBuilder.NodeRef floors = b.Node("Building/Floors").Set("Floors", 2).From(fp, "Curve", "Footprint");
				GraphBuilder.NodeRef roof = b.Node(node).Setting(setting, value).Set("Seed", 3).From(floors, "Roof", "Roof");
				b.Output(b.Node("Geometry/Join Geometry").From(floors, "Mesh", "Geometry 1").From(roof, "Mesh", "Geometry 2"));
				foreach ((string port, ValueKind kind) in new[] { ("Top", ValueKind.Float), ("Plants", ValueKind.Geometry), ("Roof Mesh", ValueKind.Geometry) })
				{
					b.Graph.AddOutput(port, kind);
					b.Link(roof, port == "Roof Mesh" ? "Mesh" : port, b.OutputNode, port);
				}
			});
		}

		[Test]
		public void RoofGardenIsAGreenTrayWithAHedgeAndTerracesAreRailedAndPlanted()
		{
			List<Vector2> outline = BuildingOps.RoundedRect(6, 5, 3, 3);
			GraphResult garden = RoofOn("Building/Roof Garden", "Style", "Garden");
			Assert.AreEqual((Roof + 0.25f), (float)garden.Outputs["Top"], 1e-4f, "a 0.25 m tray on the roof");
			MeshData m = ((Geometry)garden.Outputs["Roof Mesh"]).Mesh;
			Color[] colours = m.FaceAttrs.Get("color").Colors();
			float green = 0f;
			for (int f = 0; f < m.FaceCount; f++)
			{
				if (colours[f] == RoofGardenNode.Garden && m.FaceNormal(f).y > 0.99f)
				{
					green += m.FaceArea(f);
				}
			}

			// The tray fills the roof 0.4 m in from its edge, the parapet's width
			Assert.AreEqual(BuildingOps.SignedArea(BuildingOps.Inset(outline, 0.4f)), green, 0.5f);
			Assert.AreEqual((Roof + 0.25f) + 0.95f, ((Geometry)garden.Outputs["Roof Mesh"]).Bounds().max.y, 1e-3f, "a clipped hedge in the middle");

			GraphResult terrace = RoofOn("Building/Roof Garden", "Style", "Terrace");
			Assert.AreEqual(Roof + 1.05f, (float)terrace.Outputs["Top"], 1e-4f, "a 1.05 m glass railing");
			PointCloud plants = ((Geometry)terrace.Outputs["Plants"]).Points;
			List<Vector2> edge = BuildingOps.Inset(outline, 1.6f);
			float perimeter = 0f;
			for (int i = 0; i < edge.Count; i++)
			{
				perimeter += (edge[(i + 1) % edge.Count] - edge[i]).magnitude;
			}
			Assert.AreEqual(Mathf.FloorToInt((perimeter - 2.1f) / 4.2f) + 1, plants.Count, "a plant every 4.2 m round the edge, 1.6 m in");
			foreach (Vector3 p in plants.Positions)
			{
				Assert.AreEqual(Roof + 0.3f, p.y, 1e-4f, "on the tray");
			}
			// Seen from anywhere, nothing shows the inside: the railing has two faces and a top
			Assert.AreEqual(0, BuildingBackFaceHits(terrace.Geometry.Mesh, 0.02f, (Roof + 0.25f)), "targets inside, up to just under the tray");
		}

		[Test]
		public void CrownsStandOnTheRoof()
		{
			GraphResult disc = RoofOn("Building/Crown", "Kind", "Disc", "Circle");
			// A glass drum 3.2 m, the 0.5 m disc, then a terrace with its 1.05 m railing
			Assert.AreEqual(Roof + 3.7f + 1.05f, (float)disc.Outputs["Top"], 1e-4f);
			Assert.Greater(((Geometry)disc.Outputs["Roof Mesh"]).Bounds().size.x, 12f, "the disc sweeps out beyond the roof");

			GraphResult planted = RoofOn("Building/Crown", "Kind", "Planted", "Circle");
			Assert.AreEqual(Roof + 3.75f, (float)planted.Outputs["Top"], 1e-4f, "the pergola ring");
			Assert.GreaterOrEqual(((Geometry)planted.Outputs["Plants"]).Points.Count, 5, "a tree in the middle and four round it");

			GraphResult rings = RoofOn("Building/Crown", "Kind", "Rings", "Circle");
			float top = (float)rings.Outputs["Top"];
			Assert.GreaterOrEqual(top, Roof + 3 * 1.4f + 5);
			Assert.LessOrEqual(top, Roof + 3 * 1.4f + 10);
			Assert.AreEqual(top, rings.Geometry.Bounds().max.y, 1e-3f, "the spire is the top");
			Assert.Greater(((Geometry)rings.Outputs["Plants"]).Points.Count, 0, "planted ledges");
			Assert.AreEqual(top, (float)RoofOn("Building/Crown", "Kind", "Rings", "Circle").Outputs["Top"], "the same seed, the same spire");
		}

		[Test]
		public void RoofGardensAndCrownsExampleBuilds()
		{
			GraphResult r = Run(HeliopauseExampleGraphs.RoofGardensAndCrowns);
			Assert.Greater(r.Geometry.Count(Domain.Face), 1000);
			Assert.Greater(r.Geometry.Count(Domain.Instance), 20, "shrubs on the planting spots");
		}
	}
}
