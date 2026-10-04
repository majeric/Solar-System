using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace GeometryNodes.Editor
{
	/// Tests of Curve/Curve Intersections with crossings worked by hand
	public partial class GeometryNodesTests
	{
		/// The crossings of Curves (and Curves B, when given) as Curve From Points texts; cyclic splines start with "~"
		private static PointCloud Intersections(string[] curves, string[] curvesB = null, bool self = false)
		{
			var r = CurveEditRun(b =>
			{
				var node = b.Node("Curve/Curve Intersections").Set("Self", self).From(IntersectCurves(b, curves), "Geometry", "Curves");
				if (curvesB != null) node.From(IntersectCurves(b, curvesB), "Geometry", "Curves B");
				b.Output(node, "Points");
			});
			return r.Geometry.Points ?? new PointCloud();
		}

		private static GraphBuilder.NodeRef IntersectCurves(GraphBuilder b, string[] splines)
		{
			var join = b.Node("Geometry/Join Geometry");
			for (var i = 0; i < splines.Length; i++)
			{
				var cyclic = splines[i].StartsWith("~");
				join.From(b.Node("Curve/Curve From Points").Setting("Cyclic", cyclic).Set("Points", splines[i].TrimStart('~')), "Curve", "Geometry " + (i + 1));
			}

			return join;
		}

		private static T IntersectAttr<T>(PointCloud p, string name, int i) => ((T[])p.Attrs.Get(name).Data)[i];

		[Test]
		public void IntersectTwoCrossingLines()
		{
			// A path along x on the ground and a skywalk 5 m up along z crossing it at x = 2
			var p = Intersections(new[] { "-10,0,0; 10,0,0", "2,5,-4; 2,5,12" });
			Assert.AreEqual(1, p.Count);
			CurveEditNear(new Vector3(2, 0, 0), p.Positions[0], "at curve A's height");
			Assert.AreEqual(0, IntersectAttr<int>(p, "curve_a", 0));
			Assert.AreEqual(1, IntersectAttr<int>(p, "curve_b", 0));
			Assert.AreEqual(0.6f, IntersectAttr<float>(p, "factor_a", 0), 1e-4f, "12 m along 20");
			Assert.AreEqual(0.25f, IntersectAttr<float>(p, "factor_b", 0), 1e-4f, "4 m along 16");
			Assert.AreEqual(12f, IntersectAttr<float>(p, "length_a", 0), 1e-4f);
			Assert.AreEqual(0f, IntersectAttr<float>(p, "height_a", 0), 1e-4f);
			Assert.AreEqual(5f, IntersectAttr<float>(p, "height_b", 0), 1e-4f, "the skywalk's own height");
			CurveEditNear(Vector3.right, IntersectAttr<Vector3>(p, "direction_a", 0), "direction a");
			CurveEditNear(Vector3.forward, IntersectAttr<Vector3>(p, "direction_b", 0), "direction b");
			Assert.AreEqual(45f, IntersectAttr<Vector3>(p, "rotation", 0).y, 1e-3f, "facing between +x and +z");

			// The same lines as Curves and Curves B: each is spline 0 of its own
			var ab = Intersections(new[] { "-10,0,0; 10,0,0" }, new[] { "2,5,-4; 2,5,12" });
			Assert.AreEqual(1, ab.Count);
			Assert.AreEqual(0, IntersectAttr<int>(ab, "curve_a", 0));
			Assert.AreEqual(0, IntersectAttr<int>(ab, "curve_b", 0));
			Assert.AreEqual(0.25f, IntersectAttr<float>(ab, "factor_b", 0), 1e-4f);
		}

		[Test]
		public void IntersectFigureEightCrossesItselfOnlyWithSelf()
		{
			// A closed bow tie: its two diagonals cross at the origin, 5.66 m and 24.97 m along its 38.63 m
			var bowTie = new[] { "~-4,0,-4; 4,0,4; 4,0,-4; -4,0,4" };
			var p = Intersections(bowTie, self: true);
			Assert.AreEqual(1, p.Count);
			CurveEditNear(Vector3.zero, p.Positions[0], "the middle");
			Assert.AreEqual(0, IntersectAttr<int>(p, "curve_a", 0));
			Assert.AreEqual(0, IntersectAttr<int>(p, "curve_b", 0));
			var total = 2 * 8 * Mathf.Sqrt(2) + 16;
			Assert.AreEqual(4 * Mathf.Sqrt(2) / total, IntersectAttr<float>(p, "factor_a", 0), 1e-4f);
			Assert.AreEqual((12 * Mathf.Sqrt(2) + 8) / total, IntersectAttr<float>(p, "factor_b", 0), 1e-4f);
			Assert.AreEqual(0, Intersections(bowTie).Count, "Self off: no crossing");

			// A figure eight whose crossing is one of its points (and its start), so four segments meet there: still one
			var eight = new[] { "~0,0,0; 4,0,4; 8,0,0; 4,0,-4; 0,0,0; -4,0,4; -8,0,0; -4,0,-4" };
			var e = Intersections(eight, self: true);
			Assert.AreEqual(1, e.Count);
			Assert.AreEqual(0f, IntersectAttr<float>(e, "factor_a", 0), 1e-4f);
			Assert.AreEqual(0.5f, IntersectAttr<float>(e, "factor_b", 0), 1e-4f);
			Assert.AreEqual(0, Intersections(eight).Count);
		}

		[Test]
		public void IntersectParallelAndTouchingCurves()
		{
			Assert.AreEqual(0, Intersections(new[] { "0,0,0; 10,0,0", "0,0,1; 10,0,1" }).Count, "side by side");
			Assert.AreEqual(0, Intersections(new[] { "0,0,0; 10,0,0", "5,0,0; 15,0,0" }).Count, "overlapping");
			Assert.AreEqual(0, Intersections(new[] { "0,0,0; 10,0,0", "0,0,5; 10,0,5", "0,0,-5; 10,0,-6" }).Count, "apart");

			// One straight on from the other, end to end: they meet at that end
			var ends = Intersections(new[] { "0,0,0; 10,0,0", "10,0,0; 15,0,0" });
			Assert.AreEqual(1, ends.Count);
			CurveEditNear(new Vector3(10, 0, 0), ends.Positions[0], "end to end");
			Assert.AreEqual(1f, IntersectAttr<float>(ends, "factor_a", 0), 1e-4f);
			Assert.AreEqual(0f, IntersectAttr<float>(ends, "factor_b", 0), 1e-4f);

			// A side path ending on the main one (a junction), and one stopping 5 mm short: within Tolerance
			foreach (var start in new[] { "4,0,0", "4,0,0.005" })
			{
				var tee = Intersections(new[] { "0,0,0; 10,0,0", start + "; 4,0,6" });
				Assert.AreEqual(1, tee.Count, start);
				CurveEditNear(new Vector3(4, 0, 0), tee.Positions[0], "the junction", 0.01f);
				Assert.AreEqual(0.4f, IntersectAttr<float>(tee, "factor_a", 0), 1e-4f);
				Assert.AreEqual(0f, IntersectAttr<float>(tee, "factor_b", 0), 1e-3f);
			}

			Assert.AreEqual(0, Intersections(new[] { "0,0,0; 10,0,0", "4,0,0.05; 4,0,6" }).Count, "5 cm short is apart");
			// Crossing at a point of each: found by two segments of each, kept once
			Assert.AreEqual(1, Intersections(new[] { "0,0,0; 5,0,0; 10,0,0", "5,0,-5; 5,0,0; 5,0,5" }).Count);
		}

		[Test]
		public void IntersectPolygonAgainstALine()
		{
			// A closed 10 m square against a line across it at z = 5, as Curves and Curves B
			var square = new[] { "~0,0,0; 10,0,0; 10,0,10; 0,0,10" };
			var p = Intersections(square, new[] { "-5,0,5; 15,0,5" });
			Assert.AreEqual(2, p.Count);
			// In order along the square: its right side (15 m round), then its left (35 m)
			CurveEditNear(new Vector3(10, 0, 5), p.Positions[0], "right side");
			CurveEditNear(new Vector3(0, 0, 5), p.Positions[1], "left side");
			Assert.AreEqual(0.375f, IntersectAttr<float>(p, "factor_a", 0), 1e-4f);
			Assert.AreEqual(0.875f, IntersectAttr<float>(p, "factor_a", 1), 1e-4f);
			Assert.AreEqual(0.75f, IntersectAttr<float>(p, "factor_b", 0), 1e-4f);
			Assert.AreEqual(0.25f, IntersectAttr<float>(p, "factor_b", 1), 1e-4f);
			// A diagonal through two corners: one point at each, not one per side
			Assert.AreEqual(2, Intersections(square, new[] { "-5,0,-5; 15,0,15" }).Count);
		}

		[Test]
		public void IntersectClosedLoopsStartIsNoCrossing()
		{
			Assert.AreEqual(0, Intersections(new[] { "~0,0,0; 10,0,0; 10,0,10; 0,0,10" }, self: true).Count, "a cyclic square");
			Assert.AreEqual(0, Intersections(new[] { "0,0,0; 10,0,0; 10,0,10; 0,0,10; 0,0,0" }, self: true).Count, "a square closed by its first point again");
		}
	}
}
