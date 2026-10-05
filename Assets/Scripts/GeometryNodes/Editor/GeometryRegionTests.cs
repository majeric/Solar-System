using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace GeometryNodes.Editor
{
	/// Tests of the region nodes (Voronoi, grid, split lots, inside region, footprint exclusion) and Fill Curve
	public partial class GeometryNodesTests
	{
		private static Geometry RegionGraph(System.Action<GraphBuilder> build)
		{
			var b = GraphBuilder.New();
			try
			{
				build(b);
				var r = b.Graph.Evaluate();
				Assert.IsTrue(r.Ok, string.Join("; ", r.Errors));
				return r.Geometry;
			}
			finally
			{
				Object.DestroyImmediate(b.Graph);
			}
		}

		private static int[] RegionFaceInts(MeshData m, string name)
		{
			var a = m.FaceAttrs.Get(name);
			Assert.IsNotNull(a, "no face attribute " + name);
			return a.Ints();
		}

		private static void RegionAssertFacesUp(MeshData m)
		{
			for (var f = 0; f < m.FaceCount; f++)
			{
				Assert.Greater(m.FaceNormal(f).y, 0.999f, "face " + f + " does not face up");
			}
		}

		private static float RegionTotalArea(MeshData m)
		{
			var sum = 0f;
			for (var f = 0; f < m.FaceCount; f++)
			{
				sum += m.FaceArea(f);
			}
			return sum;
		}

		private static void RegionFaceExtent(MeshData m, int f, out Vector2 lo, out Vector2 hi)
		{
			lo = new Vector2(float.MaxValue, float.MaxValue);
			hi = new Vector2(float.MinValue, float.MinValue);
			for (var i = 0; i < m.FaceSize[f]; i++)
			{
				var p = m.Positions[m.Corner(f, i)];
				lo = Vector2.Min(lo, new Vector2(p.x, p.z));
				hi = Vector2.Max(hi, new Vector2(p.x, p.z));
			}
		}

		private static GraphBuilder.NodeRef RegionTwoSeeds(GraphBuilder b, Vector3 a, Vector3 c)
		{
			var pa = b.Node("Mesh/Points").Set("Position", a);
			var pc = b.Node("Mesh/Points").Set("Position", c);
			return b.Node("Geometry/Join Geometry").From(pa, "Points", "Geometry 1").From(pc, "Points", "Geometry 2");
		}

		[Test]
		public void VoronoiOfTwoSeedsSplitsTheRectangleAtTheBisector()
		{
			foreach (var gap in new[] { 0f, 2f })
			{
				var g = RegionGraph(b =>
				{
					var seeds = RegionTwoSeeds(b, new Vector3(-5, 0, 0), new Vector3(3, 0, 0));
					var v = b.Node("Region/Voronoi Regions").Set("Boundary Size", new Vector3(20, 0, 20)).Set("Gap", gap).From(seeds, "Geometry", "Points");
					b.Output(v, "Regions");
				});
				var m = g.Mesh;
				Assert.AreEqual(2, m.FaceCount);
				CollectionAssert.AreEqual(new[] { 0, 1 }, RegionFaceInts(m, "region"));
				RegionAssertFacesUp(m);
				// The bisector is x = -1: 9 x 20 and 11 x 20; a gap of 2 takes 1 m off every side of each cell
				Assert.AreEqual(gap == 0 ? 180f : 7 * 18f, m.FaceArea(0), 1e-3f);
				Assert.AreEqual(gap == 0 ? 220f : 9 * 18f, m.FaceArea(1), 1e-3f);
				RegionFaceExtent(m, 0, out var lo0, out var hi0);
				RegionFaceExtent(m, 1, out var lo1, out _);
				Assert.AreEqual(gap == 0 ? -1f : -2f, hi0.x, 1e-4f);
				Assert.AreEqual(gap, lo1.x - hi0.x, 1e-4f, "the path between the cells is the gap wide");
				Assert.AreEqual(-10 + gap * 0.5f, lo0.x, 1e-4f);
			}
		}

		[Test]
		public void VoronoiCellsTileTheSquareAndHoldTheirSeeds()
		{
			var min = new Vector3(-9, 0, -9);
			var max = new Vector3(9, 0, 9);
			foreach (var count in new[] { 12, 300 })
			{
				var g = RegionGraph(b =>
				{
					var where = b.Node("Input/Random Value").Setting("Type", "Vector").Set("Min Vector", min).Set("Max Vector", max).Set("Seed", 3);
					var seeds = b.Node("Mesh/Points").Set("Count", count).From(where, "Value", "Position");
					var v = b.Node("Region/Voronoi Regions").Set("Boundary Size", new Vector3(20, 0, 20)).From(seeds, "Points", "Points");
					b.Output(v, "Regions");
				});
				var m = g.Mesh;
				var seeds2 = new Vector2[count];
				for (var i = 0; i < count; i++)
				{
					var p = GeoRandom.Vector(i, 3, min, max);
					seeds2[i] = new Vector2(p.x, p.z);
				}

				Assert.AreEqual(count, m.FaceCount);
				Assert.AreEqual(400f, RegionTotalArea(m), 0.05f, "the cells cover the square once");
				RegionAssertFacesUp(m);
				var region = RegionFaceInts(m, "region");
				for (var f = 0; f < m.FaceCount; f++)
				{
					var own = seeds2[region[f]];
					Assert.IsTrue(RegionOps.Contains(RegionOps.FacePolygon(m, f), own), $"face {f} misses its seed");
					// Every corner of a cell is at least as close to its own seed as to any other
					for (var i = 0; i < m.FaceSize[f]; i++)
					{
						var p3 = m.Positions[m.Corner(f, i)];
						var p = new Vector2(p3.x, p3.z);
						var d = (p - own).magnitude;
						foreach (var s in seeds2)
						{
							Assert.LessOrEqual(d, (p - s).magnitude + 1e-3f, $"face {f} reaches past a bisector");
						}
					}
				}
			}
		}

		[Test]
		public void GridRegionsLaysLotsWithStreetsBetween()
		{
			var g = RegionGraph(b =>
			{
				var grid = b.Node("Region/Grid Regions").Set("Size X", 20f).Set("Size Z", 12f).Set("Lots X", 4).Set("Lots Z", 3).Set("Gap", 1f);
				b.Output(grid, "Regions");
			});
			var m = g.Mesh;
			Assert.AreEqual(12, m.FaceCount);
			RegionAssertFacesUp(m);
			var region = RegionFaceInts(m, "region");
			var row = RegionFaceInts(m, "row");
			var column = RegionFaceInts(m, "column");
			for (var f = 0; f < m.FaceCount; f++)
			{
				Assert.AreEqual(row[f] * 4 + column[f], region[f]);
				RegionFaceExtent(m, f, out var lo, out var hi);
				Assert.AreEqual(4f, hi.x - lo.x, 1e-4f, "lot width is the 5 m pitch less the street");
				Assert.AreEqual(3f, hi.y - lo.y, 1e-4f);
				Assert.AreEqual(-10 + (column[f] + 0.5f) * 5, (lo.x + hi.x) * 0.5f, 1e-4f);
				Assert.AreEqual(-6 + (row[f] + 0.5f) * 4, (lo.y + hi.y) * 0.5f, 1e-4f);
			}

			// Neighbours in a row are one street apart
			RegionFaceExtent(m, 0, out _, out var hi0);
			RegionFaceExtent(m, 1, out var lo1, out _);
			Assert.AreEqual(1f, lo1.x - hi0.x, 1e-4f);
		}

		[Test]
		public void SplitLotsCutsBelowMinSizeAndKeepsTheArea()
		{
			var g = RegionGraph(b =>
			{
				var lots = b.Node("Region/Grid Regions").Set("Size X", 40f).Set("Size Z", 10f).Set("Lots X", 2).Set("Lots Z", 1).Set("Gap", 0f);
				var split = b.Node("Region/Split Lots").Set("Min Size", 4f).Set("Max Depth", 20).Set("Jitter", 0.4f).Set("Seed", 3).Set("Gap", 0f).From(lots, "Regions", "Regions");
				b.Output(split, "Regions");
			});
			var m = g.Mesh;
			Assert.Greater(m.FaceCount, 16);
			Assert.AreEqual(400f, RegionTotalArea(m), 0.01f, "the lots cover their regions exactly");
			RegionAssertFacesUp(m);
			var region = RegionFaceInts(m, "region");
			var parent = RegionFaceInts(m, "parent");
			for (var f = 0; f < m.FaceCount; f++)
			{
				Assert.AreEqual(f, region[f], "fresh region ids");
				RegionFaceExtent(m, f, out var lo, out var hi);
				Assert.LessOrEqual(Mathf.Max(hi.x - lo.x, hi.y - lo.y), 4f + 1e-3f, $"lot {f} is bigger than Min Size");
				// Each lot lies in its parent: region 0 is x in [-20, 0], region 1 is [0, 20]
				Assert.AreEqual(lo.x + hi.x < 0 ? 0 : 1, parent[f], $"lot {f} has the wrong parent");
			}
		}

		[Test]
		public void SplitLotsStopsAtMaxDepthAndLeavesTheGap()
		{
			var g = RegionGraph(b =>
			{
				var lot = b.Node("Region/Grid Regions").Set("Size X", 20f).Set("Size Z", 10f).Set("Lots X", 1).Set("Lots Z", 1).Set("Gap", 0f);
				var split = b.Node("Region/Split Lots").Set("Min Size", 1f).Set("Max Depth", 2).Set("Jitter", 0.5f).Set("Seed", 1).From(lot, "Regions", "Regions");
				b.Output(split, "Regions");
			});
			Assert.AreEqual(4, g.Mesh.FaceCount, "two levels of cuts make four lots");
			Assert.AreEqual(200f, RegionTotalArea(g.Mesh), 0.01f);

			// One cut, no jitter, a 1 m gap: two 9.5 x 10 lots either side of x = 0
			g = RegionGraph(b =>
			{
				var lot = b.Node("Region/Grid Regions").Set("Size X", 20f).Set("Size Z", 10f).Set("Lots X", 1).Set("Lots Z", 1).Set("Gap", 0f);
				var split = b.Node("Region/Split Lots").Set("Min Size", 1f).Set("Max Depth", 1).Set("Jitter", 0f).Set("Gap", 1f).From(lot, "Regions", "Regions");
				b.Output(split, "Regions");
			});
			var m = g.Mesh;
			Assert.AreEqual(2, m.FaceCount);
			Assert.AreEqual(95f, m.FaceArea(0), 1e-3f);
			Assert.AreEqual(95f, m.FaceArea(1), 1e-3f);
			RegionFaceExtent(m, 0, out var lo0, out var hi0);
			RegionFaceExtent(m, 1, out var lo1, out var hi1);
			Assert.AreEqual(1f, Mathf.Max(lo0.x, lo1.x) - Mathf.Min(hi0.x, hi1.x), 1e-4f);
		}

		[Test]
		public void InsideRegionFindsTheLotUnderEachPoint()
		{
			var g = RegionGraph(b =>
			{
				var lots = b.Node("Region/Grid Regions").Set("Size X", 10f).Set("Size Z", 10f).Set("Lots X", 2).Set("Lots Z", 2).Set("Gap", 2f);
				var points = b.Node("Mesh/Grid").Set("Size X", 5f).Set("Size Y", 5f).Set("Vertices X", 3).Set("Vertices Y", 3);
				var inside = b.Node("Region/Inside Region").From(lots, "Regions", "Regions");
				var storeRegion = b.Node("Attribute/Store Named Attribute").Setting("Type", "Int").Set("Name", "r").From(points, "Mesh", "Geometry").From(inside, "Region", "Value");
				var storeInside = b.Node("Attribute/Store Named Attribute").Setting("Type", "Bool").Set("Name", "in").From(storeRegion, "Geometry", "Geometry").From(inside, "Inside", "Value");
				b.Output(storeInside);
			});
			var m = g.Mesh;
			var r = m.PointAttrs.Get("r").Ints();
			var inside = m.PointAttrs.Get("in").Bools();
			Assert.AreEqual(9, r.Length);
			for (var j = 0; j < 3; j++)
			{
				for (var i = 0; i < 3; i++)
			{
				// Points at -2.5, 0, 2.5: the lots span [-4, -1] and [1, 4], so 0 is in the street
				var expected = i != 1 && j != 1 ? (j / 2) * 2 + i / 2 : -1;
				Assert.AreEqual(expected, r[j * 3 + i], $"point ({i}, {j})");
				Assert.AreEqual(expected >= 0, inside[j * 3 + i]);
			}
			}
		}

		[Test]
		public void InsideRegionPutsEachVoronoiCentreInItsOwnCell()
		{
			var g = RegionGraph(b =>
			{
				var where = b.Node("Input/Random Value").Setting("Type", "Vector").Set("Min Vector", new Vector3(-9, 0, -9)).Set("Max Vector", new Vector3(9, 0, 9)).Set("Seed", 5);
				var seeds = b.Node("Mesh/Points").Set("Count", 40).From(where, "Value", "Position");
				var v = b.Node("Region/Voronoi Regions").Set("Gap", 0.5f).From(seeds, "Points", "Points");
				var inside = b.Node("Region/Inside Region").From(v, "Regions", "Regions");
				var store = b.Node("Attribute/Store Named Attribute").Setting("Type", "Int").Setting("Domain", "Face").Set("Name", "found").From(v, "Regions", "Geometry").From(inside, "Region", "Value");
				b.Output(store);
			});
			var m = g.Mesh;
			// A cell squeezed thinner than the gap on every side vanishes; nearly all survive
			Assert.Greater(m.FaceCount, 30);
			CollectionAssert.AreEqual(RegionFaceInts(m, "region"), RegionFaceInts(m, "found"));
		}

		[Test]
		public void FootprintExclusionClearsFootprintsAndMargins()
		{
			foreach (var margin in new[] { 0f, 1.2f })
			{
				var g = RegionGraph(b =>
				{
					// Points on every whole metre from -10 to 10 in x and z
					var grid = b.Node("Mesh/Grid").Set("Size X", 20f).Set("Size Y", 20f).Set("Vertices X", 21).Set("Vertices Y", 21);
					var points = b.Node("Mesh/Mesh to Points").From(grid, "Mesh", "Mesh");
					var square = b.Node("Mesh/Grid").Set("Size X", 5f).Set("Size Y", 5f).Set("Vertices X", 2).Set("Vertices Y", 2);
					var line = b.Node("Curve/Curve Line").Set("Start", new Vector3(-12, 0, 6)).Set("End", new Vector3(12, 0, 6));
					var footprint = b.Node("Geometry/Join Geometry").From(square, "Mesh", "Geometry 1").From(line, "Curve", "Geometry 2");
					var clear = b.Node("Region/Footprint Exclusion").Set("Margin", margin).From(points, "Points", "Geometry").From(footprint, "Geometry", "Footprint");
					b.Output(clear);
				});
				var kept = g.Points.Positions;
				if (margin == 0)
				{
					// The 5 x 5 points inside the square go; the line with no margin takes none
					Assert.AreEqual(441 - 25, kept.Count);
					foreach (var p in kept)
					{
						Assert.IsFalse(Mathf.Abs(p.x) < 2.5f && Mathf.Abs(p.z) < 2.5f, $"{p} is inside the footprint");
					}
				}
				else
				{
					// Within 1.2 m of the square: -3..3 in both (49 points); of the line at z = 6: z 5..7 (63 points)
					Assert.AreEqual(441 - 49 - 63, kept.Count);
					foreach (var p in kept)
					{
						Assert.IsFalse(Mathf.Abs(p.x) <= 3.01f && Mathf.Abs(p.z) <= 3.01f, $"{p} is within the margin of the square");
						Assert.IsFalse(Mathf.Abs(p.z - 6) <= 1.01f, $"{p} is within the margin of the line");
					}
				}
			}
		}

		[Test]
		public void FillCurveTriangulatesAnLShapedOutline()
		{
			var outline = new[] { new Vector3(0, 0, 0), new Vector3(4, 0, 0), new Vector3(4, 0, 2), new Vector3(2, 0, 2), new Vector3(2, 0, 4), new Vector3(0, 0, 4) };
			var plan = new List<Vector2>();
			foreach (var p in outline)
			{
				plan.Add(new Vector2(p.x, p.z));
			}
			foreach (var reversed in new[] { false, true })
			{
				var g = RegionGraph(b =>
				{
					var join = b.Node("Geometry/Join Geometry");
					for (var i = 0; i < outline.Length; i++)
					{
						var p = b.Node("Mesh/Points").Set("Position", outline[reversed ? outline.Length - 1 - i : i]);
						b.Link(p, "Points", join, "Geometry " + (i + 1));
					}

					var curve = b.Node("Curve/Points to Curve").Set("Cyclic", true).From(join, "Geometry", "Points");
					var fill = b.Node("Curve/Fill Curve").From(curve, "Curve", "Curve");
					b.Output(fill, "Mesh");
				});
				var m = g.Mesh;
				Assert.AreEqual(6, m.PointCount);
				Assert.AreEqual(4, m.FaceCount, "a hexagon makes four triangles");
				Assert.AreEqual(12f, RegionTotalArea(m), 1e-4f, "the L's area");
				RegionAssertFacesUp(m);
				for (var f = 0; f < m.FaceCount; f++)
				{
					Assert.AreEqual(3, m.FaceSize[f]);
					var c = m.FaceCentre(f);
					Assert.IsTrue(RegionOps.Contains(plan, new Vector2(c.x, c.z)), $"triangle {f} lies outside the L");
				}
			}
		}

		[Test]
		public void FillCurveKeepsConvexOutlinesAsOneFace()
		{
			var g = RegionGraph(b =>
			{
				var circle = b.Node("Curve/Curve Circle").Set("Resolution", 8).Set("Radius", 2f);
				b.Output(b.Node("Curve/Fill Curve").From(circle, "Curve", "Curve"), "Mesh");
			});
			var m = g.Mesh;
			Assert.AreEqual(1, m.FaceCount);
			Assert.AreEqual(8, m.FaceSize[0]);
			Assert.AreEqual(8 * 0.5f * 4 * Mathf.Sin(Mathf.PI / 4), m.FaceArea(0), 1e-3f);
			RegionAssertFacesUp(m);
		}

		[Test]
		public void RegionsDemoEvaluates()
		{
			var g = RegionGraph(ExampleGraphs.RegionsDemo);
			Assert.Greater(g.Mesh.FaceCount, 30);
			var bounds = g.Bounds();
			Assert.AreEqual(20f, bounds.size.x, 1e-3f);
			Assert.AreEqual(0f, bounds.min.y, 1e-4f);
			Assert.AreEqual(0.3f, bounds.max.y, 1e-4f);
		}
	}
}
