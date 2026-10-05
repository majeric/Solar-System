using System.Collections.Generic;
using System.Diagnostics;
using NUnit.Framework;
using UnityEngine;
using GeometryNodes;
using static GeometryNodes.Editor.GeometryNodesTests;

namespace Heliopause.GeometryNodes.Editor
{
	public partial class HeliopauseNodesTests
	{
		private static float BuildingArea(Geometry curve)
		{
			float a = 0f;
			foreach (List<Vector2> p in BuildingOps.Outlines(curve))
			{
				a += BuildingOps.SignedArea(p);
			}
			return a;
		}

		[Test]
		public void FootprintShapesHaveTheGrammarsAreas()
		{
			void Check(string shape, float expected, float tolerance, System.Action<GraphBuilder.NodeRef> set = null)
			{
				GraphResult r = Run(b =>
				{
					GraphBuilder.NodeRef n = b.Node("Building/Footprint").Setting("Shape", shape).Set("Width", 20f).Set("Depth", 14f).Set("Resolution", 64);
					set?.Invoke(n);
					b.Output(n, "Curve");
				});
				CurveData c = r.Geometry.Curves;
				Assert.AreEqual(1, c.SplineCount, shape);
				Assert.IsTrue(c.Cyclic[0], shape + " is closed");
				Assert.Greater(BuildingOps.SignedArea(BuildingOps.Outlines(r.Geometry)[0]), 0, shape);
				Assert.AreEqual(expected, BuildingArea(r.Geometry), tolerance, shape);
				Assert.AreEqual(0f, r.Geometry.Bounds().size.y, 1e-5f, shape + " lies on the ground");
			}

			// A 20 x 14 rounded rectangle with 3 m corners: 280 - (4 - pi) 9
			Check("Rounded Rect", 280 - (4 - Mathf.PI) * 9, 0.5f);
			Check("Circle", Mathf.PI * 100, 1f);
			// Round ends of radius 7 and a 6 m straight between them
			Check("Capsule", 6 * 14 + Mathf.PI * 49, 1f);
			// A crescent 14 m deep along a parabola bowed 4 m over 20 m: its area is the centre line's length x depth
			float length = 0f;
			for (int i = 0; i < 1000; i++)
			{
				float Y(float x) => 4 * (1 - x * x / 100);
				float x0 = -10 + 20 * i / 1000f;
				float x1 = -10 + 20 * (i + 1) / 1000f;
				length += new Vector2(x1 - x0, Y(x1) - Y(x0)).magnitude;
			}

			Check("Band", length * 14, length * 14 * 0.03f, n => n.Set("Sag", 4f));
			// Rotation turns the outline but keeps it
			GraphResult turned = Run(b => b.Output(b.Node("Building/Footprint").Set("Width", 20f).Set("Depth", 4f).Set("Corner Radius", 0f).Set("Rotation", 90f), "Curve"));
			Assert.AreEqual(4f, turned.Geometry.Bounds().size.x, 1e-3f);
			Assert.AreEqual(20f, turned.Geometry.Bounds().size.z, 1e-3f);
		}

		[Test]
		public void FloorsStackRimsSpandrelsAndInsetGlass()
		{
			GraphResult r = Run(b =>
			{
				GraphBuilder.NodeRef square = b.Node("Building/Footprint").Set("Width", 10f).Set("Depth", 10f).Set("Corner Radius", 0f);
				GraphBuilder.NodeRef floors = b.Node("Building/Floors").Set("Floors", 3).Set("Base Height", 2f).From(square, "Curve", "Footprint");
				GraphBuilder.NodeRef glass = b.Node("Geometry/Separate Geometry").Setting("Domain", "Face").From(floors, "Mesh", "Geometry").From(floors, "Glass", "Selection");
				b.Output(glass, "Selection");
				b.Graph.AddOutput("Top", ValueKind.Float);
				b.Link(floors, "Top", b.OutputNode, "Top");
			});
			// Three floors (FloorsNode.FloorHeight) on a 2 m base, then the 0.5 m roof rim
			Assert.AreEqual(2f + 3 * FloorsNode.FloorHeight + 0.5f, (float)r.Outputs["Top"], 1e-4f);
			Bounds glassBounds = r.Geometry.Bounds();
			Assert.Greater(r.Geometry.Count(Domain.Face), 0);
			// The glass is set 0.2 m in from the 10 m footprint, between each spandrel's top and the next slab
			Assert.AreEqual(4.8f, glassBounds.extents.x, 1e-3f);
			Assert.AreEqual(4.8f, glassBounds.extents.z, 1e-3f);
			Assert.AreEqual(2f + 0.5f + 0.8f, glassBounds.min.y, 1e-3f);
			Assert.AreEqual(2f + 3 * FloorsNode.FloorHeight, glassBounds.max.y, 1e-3f);

			GraphResult whole = Run(b =>
			{
				GraphBuilder.NodeRef square = b.Node("Building/Footprint").Set("Width", 10f).Set("Depth", 10f).Set("Corner Radius", 0f);
				b.Output(b.Node("Building/Floors").Set("Floors", 3).From(square, "Curve", "Footprint"), "Mesh");
			});
			Bounds bounds = whole.Geometry.Bounds();
			Assert.AreEqual(5.3f, bounds.extents.x, 1e-3f, "slab rims stand 0.3 m proud");
			Assert.AreEqual(0f, bounds.min.y, 1e-4f);
			Assert.AreEqual(3 * FloorsNode.FloorHeight + 0.5f, bounds.max.y, 1e-4f);
			Color[] colours = whole.Geometry.Mesh.FaceAttrs.Get("color").Colors();
			int white = 0;
			int glassy = 0;
			foreach (Color c in colours)
			{
				if (c == FloorsNode.White)
				{
					white++;
				}
				if (c == FloorsNode.Glass)
				{
					glassy++;
				}
			}

			Assert.AreEqual(3 * 4, glassy, "one glass wall per side per floor");
			Assert.AreEqual(colours.Length - glassy, white, "everything else is white");
		}

		[Test]
		public void FloorsBalconiesStandOutWithRailingsAndConcaveBandsCap()
		{
			GraphResult r = Run(b =>
			{
				GraphBuilder.NodeRef square = b.Node("Building/Footprint").Set("Width", 10f).Set("Depth", 10f).Set("Corner Radius", 0f);
				b.Output(b.Node("Building/Floors").Set("Floors", 2).Set("Balconies", true).From(square, "Curve", "Footprint"), "Mesh");
			});
			Assert.AreEqual(5f + 1.4f, r.Geometry.Bounds().extents.x, 1e-3f, "balcony decks 1.1 m beyond the usual 0.3 m");

			// A crescent is concave: its caps must cover exactly its area, not fan outside it
			GraphResult band = Run(b =>
			{
				GraphBuilder.NodeRef f = b.Node("Building/Footprint").Setting("Shape", "Band").Set("Width", 40f).Set("Depth", 10f).Set("Sag", 8f);
				b.Output(b.Node("Building/Floors").Set("Floors", 1).Set("Proud", 0f).From(f, "Curve", "Footprint"), "Mesh");
			});
			GraphResult outline = Run(b => b.Output(b.Node("Building/Footprint").Setting("Shape", "Band").Set("Width", 40f).Set("Depth", 10f).Set("Sag", 8f), "Curve"));
			MeshData m = band.Geometry.Mesh;
			float topArea = 0f;
			for (int f = 0; f < m.FaceCount; f++)
			{
				if (Vector3.Dot(m.FaceNormal(f), Vector3.up) > 0.99f && m.FaceCentre(f).y > band.Geometry.Bounds().max.y - 1e-3f)
				{
					topArea += m.FaceArea(f);
				}
			}

			Assert.AreEqual(BuildingArea(outline.Geometry), topArea, 0.5f);
		}

		/// Rays from all round aimed at the building's axis: how many meet a face from behind first (a hole that
		/// shows the inside, since back faces are culled). The old open-ledged rims gave hundreds.
		private static int BuildingBackFaceHits(MeshData m, float yMin, float yMax)
		{
			ProximityPrimitives prims = new ProximityPrimitives();
			prims.AddFaces(m);
			ProximityTree tree = new ProximityTree(prims);
			int back = 0;
			for (int yi = 0; yi <= 20; yi++)
			{
				Vector3 target = new Vector3(0, Mathf.Lerp(yMin, yMax, yi / 20f), 0);
				for (int a = 0; a < 36; a++)
				{
					for (int e = -80; e <= 80; e += 10)
					{
						float az = a * 10 * Mathf.Deg2Rad + 0.013f;
						float el = e * Mathf.Deg2Rad;
						Vector3 dir = new Vector3(Mathf.Cos(el) * Mathf.Cos(az), Mathf.Sin(el), Mathf.Cos(el) * Mathf.Sin(az));
						Assert.IsTrue(tree.Raycast(target - dir * 60, dir, 60, out ProximityHit hit), "a ray at the axis meets the building");
						if (Vector3.Dot(m.FaceNormal(hit.Owner), dir) > 0)
						{
							back++;
						}
					}
				}
			}

			return back;
		}

		[Test]
		public void RimsAreClosedSolidsAndBuildingsShowNoInside()
		{
			// Each bullnose rim alone is one closed, outward-facing solid: 0.2 m at the full 0.3 m proud, 0.3 m at 0.1
			foreach (List<Vector2> poly in new[] { BuildingOps.RoundedRect(10, 7, 3, 6), BuildingOps.Band(20, 10, 8, 24), BuildingOps.Superellipse(8, 8, 2, 48) })
			{
				PrismWriter w = new PrismWriter();
				w.Rim(poly, 0, 0.5f, 0.3f, Color.white);
				MeshData m = w.Finish(null);
				MeshOps.MergeByDistance(m, 1e-4f, null);
				int open = 0;
				foreach (KeyValuePair<(int, int), List<int>> kv in m.Edges())
				{
					if (kv.Value.Count != 2)
					{
						open++;
					}
				}
				Assert.AreEqual(0, open, "no open edges once welded");
				float expected = BuildingOps.SignedArea(BuildingOps.Inset(poly, -0.3f)) * 0.2f + BuildingOps.SignedArea(BuildingOps.Inset(poly, -0.1f)) * 0.3f;
				Assert.AreEqual(expected, ModellingVolume(m), expected * 1e-3f);
			}

			// Whole buildings, from below, level and above: no view into them past a rim, sill or railing
			void Check(string shape, int floors, float spandrel, bool balconies)
			{
				GraphResult r = Run(b =>
				{
					GraphBuilder.NodeRef f = b.Node("Building/Footprint").Setting("Shape", shape).Set("Width", 20f).Set("Depth", 14f).Set("Sag", 4f);
					b.Output(b.Node("Building/Floors").Set("Floors", floors).Set("Spandrel", spandrel).Set("Balconies", balconies).From(f, "Curve", "Footprint"), "Mesh");
				});
				Assert.AreEqual(0, BuildingBackFaceHits(r.Geometry.Mesh, 0.02f, floors * 3.5f + 0.48f), $"{shape}, {floors} floors, spandrel {spandrel}, balconies {balconies}");
			}

			Check("Rounded Rect", 1, 0.8f, false);
			Check("Circle", 3, 0.8f, false);
			Check("Band", 2, 0f, false);
			Check("Rounded Rect", 2, 0.8f, true);
		}

		[Test]
		public void TerracedTowerStacksShrinkingTiersQuickly()
		{
			Stopwatch watch = Stopwatch.StartNew();
			GraphResult r = Run(HeliopauseExampleGraphs.TerracedTower);
			double ms = watch.Elapsed.TotalMilliseconds;
			Bounds bounds = r.Geometry.Bounds();
			// Four tiers of four floors, each on the last one's 0.5 m roof rim, plus the top rim and terrace
			Assert.AreEqual(4 * (4 * FloorsNode.FloorHeight + 0.5f) + 0.05f, bounds.max.y, 0.01f);
			Assert.AreEqual(0f, bounds.min.y, 1e-3f);
			Assert.LessOrEqual(bounds.size.x, 22f + 0.6f + 0.01f, "no tier wider than the first");
			GraphResult fewer = Run(HeliopauseExampleGraphs.TerracedTower, new Dictionary<string, object> { ["Tiers"] = 2 });
			Assert.AreEqual(2 * (4 * FloorsNode.FloorHeight + 0.5f) + 0.05f, fewer.Geometry.Bounds().max.y, 0.01f);
			Assert.Less(ms, 200, "a tower builds fast enough to change live");
		}
	}
}
