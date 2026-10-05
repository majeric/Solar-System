using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace GeometryNodes.Editor
{
	/// Tests of the curve editing nodes (Sample, Length, Offset, Fillet, Trim, Reverse) with numbers worked by hand
	public partial class GeometryNodesTests
	{
		private static GraphResult CurveEditRun(System.Action<GraphBuilder> build, Dictionary<string, object> parameters = null)
		{
			var b = GraphBuilder.New();
			try
			{
				build(b);
				var r = b.Graph.Evaluate(parameters);
				Assert.IsTrue(r.Ok, string.Join("; ", r.Errors));
				return r;
			}
			finally
			{
				Object.DestroyImmediate(b.Graph);
			}
		}

		/// A poly curve through the corners: single points joined in order, then Points to Curve (up to 8 corners)
		private static GraphBuilder.NodeRef CurveEditPolyline(GraphBuilder b, bool cyclic, params Vector3[] corners)
		{
			var join = b.Node("Geometry/Join Geometry");
			for (var i = 0; i < corners.Length; i++)
			{
				b.Link(b.Node("Mesh/Points").Set("Position", corners[i]), "Points", join, "Geometry " + (i + 1));
			}
			return b.Node("Curve/Points to Curve").Set("Cyclic", cyclic).From(join, "Geometry", "Points");
		}

		/// Three points at a Sample Curve's position, tangent and normal, in that order
		private static GraphBuilder.NodeRef CurveEditProbe(GraphBuilder b, GraphBuilder.NodeRef sample)
		{
			var join = b.Node("Geometry/Join Geometry");
			var ports = new[] { "Position", "Tangent", "Normal" };
			for (var i = 0; i < ports.Length; i++)
			{
				b.Link(b.Node("Mesh/Points").From(sample, ports[i], "Position"), "Points", join, "Geometry " + (i + 1));
			}
			return join;
		}

		/// A float output carried out as the X of a single point
		private static GraphBuilder.NodeRef CurveEditValue(GraphBuilder b, GraphBuilder.NodeRef node, string port)
		{
			var v = b.Node("Utility/Combine XYZ").From(node, port, "X");
			return b.Node("Mesh/Points").From(v, "Vector", "Position");
		}

		private static void CurveEditNear(Vector3 expected, Vector3 actual, string what, float tolerance = 1e-4f)
		{
			Assert.Less(Vector3.Distance(expected, actual), tolerance, $"{what}: expected {expected:F4}, got {actual:F4}");
		}

		[Test]
		public void SampleCurveHalfwayAlongALineIsItsMiddle()
		{
			var r = CurveEditRun(b =>
			{
				var line = b.Node("Curve/Curve Line").Set("End", new Vector3(10, 0, 0));
				var sample = b.Node("Curve/Sample Curve").Set("Factor", 0.5f).From(line, "Curve", "Curves");
				b.Output(CurveEditProbe(b, sample));
			});
			var p = r.Geometry.Points.Positions;
			CurveEditNear(new Vector3(5, 0, 0), p[0], "position");
			CurveEditNear(Vector3.right, p[1], "tangent");
			CurveEditNear(Vector3.up, p[2], "normal");
		}

		[Test]
		public void SampleCurveGivesEachPointItsOwnFactor()
		{
			var r = CurveEditRun(b =>
			{
				var line = b.Node("Curve/Curve Line").Set("End", new Vector3(10, 0, 0));
				var index = b.Node("Input/Index");
				var factor = b.Node("Utility/Math").Setting("Operation", "Divide").Set("B", 10f).From(index, "Index", "A");
				var sample = b.Node("Curve/Sample Curve").From(line, "Curve", "Curves").From(factor, "Value", "Factor");
				b.Output(b.Node("Mesh/Points").Set("Count", 11).From(sample, "Position", "Position"), "Points");
			});
			var p = r.Geometry.Points.Positions;
			Assert.AreEqual(11, p.Count);
			for (var i = 0; i < 11; i++)
			{
				CurveEditNear(new Vector3(i, 0, 0), p[i], "point " + i);
			}
		}

		[Test]
		public void SampleCurveByLengthFollowsAnLShape()
		{
			void Build(GraphBuilder b)
			{
				b.Parameter("L", ValueKind.Float, 0f);
				var l = CurveEditPolyline(b, false, Vector3.zero, new Vector3(4, 0, 0), new Vector3(4, 0, 3));
				var sample = b.Node("Curve/Sample Curve").Setting("Mode", "Length").From(l, "Curve", "Curves").FromInput("L", "Length");
				b.Output(CurveEditProbe(b, sample));
			}

			var p = CurveEditRun(Build, new Dictionary<string, object> { ["L"] = 2f }).Geometry.Points.Positions;
			CurveEditNear(new Vector3(2, 0, 0), p[0], "2 m along");
			CurveEditNear(Vector3.right, p[1], "tangent on the first leg");
			p = CurveEditRun(Build, new Dictionary<string, object> { ["L"] = 5.5f }).Geometry.Points.Positions;
			CurveEditNear(new Vector3(4, 0, 1.5f), p[0], "5.5 m along");
			CurveEditNear(Vector3.forward, p[1], "tangent on the second leg");
			p = CurveEditRun(Build, new Dictionary<string, object> { ["L"] = 20f }).Geometry.Points.Positions;
			CurveEditNear(new Vector3(4, 0, 3), p[0], "past the end clamps to the end");
		}

		[Test]
		public void SampleCurvePicksASplineOrRunsThemEndToEnd()
		{
			void Build(GraphBuilder b, bool all, float factor, int curve)
			{
				var a = b.Node("Curve/Curve Line").Set("End", new Vector3(4, 0, 0));
				var c = b.Node("Curve/Curve Line").Set("Start", new Vector3(0, 0, 5)).Set("End", new Vector3(6, 0, 5));
				var join = b.Node("Geometry/Join Geometry").From(a, "Curve", "Geometry 1").From(c, "Curve", "Geometry 2");
				var sample = b.Node("Curve/Sample Curve").Setting("All Curves", all).Set("Factor", factor).Set("Curve Index", curve).From(join, "Geometry", "Curves");
				b.Output(CurveEditProbe(b, sample));
			}

			// 10 m in all: 0.7 is 7 m, 3 m into the second line
			CurveEditNear(new Vector3(3, 0, 5), CurveEditRun(b => Build(b, true, 0.7f, 0)).Geometry.Points.Positions[0], "all curves");
			CurveEditNear(new Vector3(1.5f, 0, 5), CurveEditRun(b => Build(b, false, 0.25f, 1)).Geometry.Points.Positions[0], "curve 1");
			CurveEditNear(new Vector3(1, 0, 0), CurveEditRun(b => Build(b, false, 0.25f, 0)).Geometry.Points.Positions[0], "curve 0");
		}

		[Test]
		public void CurveLengthOfACircleAndAPolyline()
		{
			var r = CurveEditRun(b =>
			{
				var circle = b.Node("Curve/Curve Circle").Set("Resolution", 64).Set("Radius", 1f);
				var l = CurveEditPolyline(b, false, Vector3.zero, new Vector3(4, 0, 0), new Vector3(4, 0, 3));
				var join = b.Node("Geometry/Join Geometry")
					.From(CurveEditValue(b, b.Node("Curve/Curve Length").From(circle, "Curve", "Curve"), "Length"), "Points", "Geometry 1")
					.From(CurveEditValue(b, b.Node("Curve/Curve Length").From(l, "Curve", "Curve"), "Length"), "Points", "Geometry 2");
				b.Output(join);
			});
			var p = r.Geometry.Points.Positions;
			Assert.AreEqual(64 * 2 * Mathf.Sin(Mathf.PI / 64), p[0].x, 1e-4f, "a 64-gon's perimeter");
			Assert.AreEqual(2 * Mathf.PI, p[0].x, 0.01f, "close to a circle's");
			Assert.AreEqual(7f, p[1].x, 1e-5f, "the L's legs, 4 + 3");
		}

		[Test]
		public void OffsetLineStaysParallelToTheRight()
		{
			var r = CurveEditRun(b =>
			{
				var line = b.Node("Curve/Curve Line").Set("End", new Vector3(10, 0, 0)).Set("Resolution", 5);
				b.Output(b.Node("Curve/Offset Curve").Set("Offset", 2f).From(line, "Curve", "Curve"), "Curve");
			});
			var c = r.Geometry.Curves;
			Assert.AreEqual(5, c.PointCount);
			// Heading +X, the right-hand side is -Z
			for (var i = 0; i < 5; i++)
			{
				CurveEditNear(new Vector3(i * 2.5f, 0, -2), c.Positions[i], "point " + i);
			}
		}

		[Test]
		public void OffsetSquareOutwardIsMitred()
		{
			var r = CurveEditRun(b =>
			{
				var square = CurveEditPolyline(b, true, Vector3.zero, new Vector3(0, 0, 2), new Vector3(-2, 0, 2), new Vector3(-2, 0, 0));
				b.Output(b.Node("Curve/Offset Curve").Set("Offset", 1f).From(square, "Curve", "Curve"), "Curve");
			});
			var c = r.Geometry.Curves;
			Assert.IsTrue(c.Cyclic[0]);
			CurveEditNear(new Vector3(1, 0, -1), c.Positions[0], "corner 0");
			CurveEditNear(new Vector3(1, 0, 3), c.Positions[1], "corner 1");
			CurveEditNear(new Vector3(-3, 0, 3), c.Positions[2], "corner 2");
			CurveEditNear(new Vector3(-3, 0, -1), c.Positions[3], "corner 3");
			for (var i = 0; i < 4; i++)
			{
				Assert.AreEqual(4f, Vector3.Distance(c.Positions[i], c.Positions[(i + 1) % 4]), 1e-4f, "side " + i);
			}
		}

		[Test]
		public void FilletRoundsARightAngleWithinTheCorner()
		{
			var r = CurveEditRun(b =>
			{
				var l = CurveEditPolyline(b, false, new Vector3(0, 0, 3), Vector3.zero, new Vector3(3, 0, 0));
				b.Output(b.Node("Curve/Fillet Curve").Set("Radius", 1f).Set("Count", 5).From(l, "Curve", "Curve"), "Curve");
			});
			var p = r.Geometry.Curves.Positions;
			Assert.AreEqual(7, p.Count, "two ends and five arc points");
			CurveEditNear(new Vector3(0, 0, 3), p[0], "start kept");
			CurveEditNear(new Vector3(0, 0, 1), p[1], "arc starts 1 m up the first leg");
			var m = 1 - 1 / Mathf.Sqrt(2);
			CurveEditNear(new Vector3(m, 0, m), p[3], "the corner point moves in");
			CurveEditNear(new Vector3(1, 0, 0), p[5], "arc ends 1 m along the second leg");
			CurveEditNear(new Vector3(3, 0, 0), p[6], "end kept");
			for (var i = 1; i <= 5; i++)
			{
				Assert.AreEqual(1f, Vector3.Distance(p[i], new Vector3(1, 0, 1)), 1e-4f, "arc point " + i + " on the circle");
			}
			foreach (var q in p)
			{
				Assert.IsTrue(q.x >= -1e-5f && q.x <= 3 + 1e-5f && q.z >= -1e-5f && q.z <= 3 + 1e-5f && Mathf.Abs(q.y) < 1e-5f, "inside the original bounds: " + q);
			}
		}

		[Test]
		public void FilletLimitRadiusSharesShortLegs()
		{
			GraphResult Fillet(bool limit) => CurveEditRun(b =>
			{
				var z = CurveEditPolyline(b, false, Vector3.zero, new Vector3(1, 0, 0), new Vector3(1, 0, 1), new Vector3(2, 0, 1));
				b.Output(b.Node("Curve/Fillet Curve").Set("Radius", 5f).Set("Count", 4).Set("Limit Radius", limit).From(z, "Curve", "Curve"), "Curve");
			});

			var p = Fillet(true).Geometry.Curves.Positions;
			Assert.AreEqual(10, p.Count);
			// The 1 m middle leg is shared: each fillet takes half, so the two arcs meet in its middle
			CurveEditNear(new Vector3(0.5f, 0, 0), p[1], "first arc starts halfway along the first leg");
			CurveEditNear(new Vector3(1, 0, 0.5f), p[4], "first arc ends mid-leg");
			CurveEditNear(new Vector3(1, 0, 0.5f), p[5], "second arc starts mid-leg");
			CurveEditNear(new Vector3(1.5f, 0, 1), p[8], "second arc ends halfway along the last leg");
			// Unlimited, a 5 m radius overshoots the 1 m legs
			CurveEditNear(new Vector3(-4, 0, 0), Fillet(false).Geometry.Curves.Positions[1], "unlimited fillet overshoots");
		}

		[Test]
		public void TrimKeepsTheStretchBetweenStartAndEnd()
		{
			GraphResult Trim(string mode, float start, float end) => CurveEditRun(b =>
			{
				var line = b.Node("Curve/Curve Line").Set("End", new Vector3(10, 0, 0)).Set("Resolution", 11);
				b.Output(b.Node("Curve/Trim Curve").Setting("Mode", mode).Set("Start", start).Set("End", end).From(line, "Curve", "Curve"), "Curve");
			});

			var c = Trim("Length", 2, 5).Geometry.Curves;
			Assert.AreEqual(4, c.PointCount, "2, 3, 4, 5");
			for (var i = 0; i < 4; i++)
			{
				CurveEditNear(new Vector3(2 + i, 0, 0), c.Positions[i], "point " + i);
			}
			Assert.AreEqual(3f, c.Length(0), 1e-4f);
			c = Trim("Factor", 0.25f, 0.75f).Geometry.Curves;
			CurveEditNear(new Vector3(2.5f, 0, 0), c.Positions[0], "factor start");
			CurveEditNear(new Vector3(7.5f, 0, 0), c.Positions[c.PointCount - 1], "factor end");
			Assert.AreEqual(5f, c.Length(0), 1e-4f);
		}

		[Test]
		public void TrimInterpolatesAttributesAndOpensCyclicSplines()
		{
			var r = CurveEditRun(b =>
			{
				var line = b.Node("Curve/Curve Line").Set("End", new Vector3(10, 0, 0));
				var factor = b.Node("Input/Spline Parameter");
				var radius = b.Node("Curve/Set Curve Radius").From(line, "Curve", "Curve").From(factor, "Factor", "Radius");
				b.Output(b.Node("Curve/Trim Curve").Setting("Mode", "Length").Set("Start", 2f).Set("End", 5f).From(radius, "Curve", "Curve"), "Curve");
			});
			var radii = r.Geometry.Curves.PointAttrs.Get("radius").Floats();
			Assert.AreEqual(2, radii.Length);
			Assert.AreEqual(0.2f, radii[0], 1e-5f, "radius runs 0..1 along the line, so 0.2 at 2 m");
			Assert.AreEqual(0.5f, radii[1], 1e-5f);

			var sq = CurveEditRun(b =>
			{
				var square = CurveEditPolyline(b, true, Vector3.zero, new Vector3(0, 0, 2), new Vector3(-2, 0, 2), new Vector3(-2, 0, 0));
				b.Output(b.Node("Curve/Trim Curve").Set("Start", 0f).Set("End", 0.5f).From(square, "Curve", "Curve"), "Curve");
			}).Geometry.Curves;
			Assert.IsFalse(sq.Cyclic[0]);
			Assert.AreEqual(3, sq.PointCount);
			Assert.AreEqual(4f, sq.Length(0), 1e-4f, "half of the 8 m square");
			CurveEditNear(new Vector3(-2, 0, 2), sq.Positions[2], "ends at the opposite corner");
		}

		[Test]
		public void ReverseSwapsTheEndsOfSelectedSplines()
		{
			var r = CurveEditRun(b =>
			{
				var a = b.Node("Curve/Curve Line").Set("End", new Vector3(10, 0, 0)).Set("Resolution", 3);
				var c = b.Node("Curve/Curve Line").Set("Start", new Vector3(0, 0, 5)).Set("End", new Vector3(4, 0, 5));
				var join = b.Node("Geometry/Join Geometry").From(a, "Curve", "Geometry 1").From(c, "Curve", "Geometry 2");
				var factor = b.Node("Input/Spline Parameter");
				var radius = b.Node("Curve/Set Curve Radius").From(join, "Geometry", "Curve").From(factor, "Factor", "Radius");
				var first = b.Node("Utility/Compare").Setting("Operation", "Less Than").Set("B", 1f).From(b.Node("Input/Index"), "Index", "A");
				b.Output(b.Node("Curve/Reverse Curve").From(radius, "Curve", "Curve").From(first, "Result", "Selection"), "Curve");
			});
			var cv = r.Geometry.Curves;
			var radii = cv.PointAttrs.Get("radius").Floats();
			CurveEditNear(new Vector3(10, 0, 0), cv.Positions[0], "first spline starts at its old end");
			CurveEditNear(new Vector3(5, 0, 0), cv.Positions[1], "middle stays");
			CurveEditNear(Vector3.zero, cv.Positions[2], "and ends at its old start");
			Assert.AreEqual(1f, radii[0], 1e-5f);
			Assert.AreEqual(0.5f, radii[1], 1e-5f);
			Assert.AreEqual(0f, radii[2], 1e-5f);
			CurveEditNear(new Vector3(0, 0, 5), cv.Positions[3], "unselected spline unchanged");
			Assert.AreEqual(0f, radii[3], 1e-5f);
		}

		[Test]
		public void WindingPathExampleIsPavedKerbedAndLit()
		{
			var r = CurveEditRun(ExampleGraphs.WindingPath);
			var m = r.Geometry.Mesh;
			Assert.IsNotNull(m);
			Assert.Greater(m.FaceCount, 100);
			var bounds = r.Geometry.Bounds();
			Assert.That(bounds.size.x, Is.InRange(10f, 14f), "about 10 m across");
			Assert.AreEqual(0f, bounds.min.y, 0.02f, "sits on the ground");
			Assert.AreEqual(2.4f, bounds.max.y, 0.02f, "lamp posts 2.4 m tall");
			var colours = m.FaceAttrs.Get("color").Colors();
			bool Has(Color want) => System.Array.Exists(colours, c => Mathf.Abs(c.r - want.r) + Mathf.Abs(c.g - want.g) + Mathf.Abs(c.b - want.b) < 1e-3f);
			Assert.IsTrue(Has(ExampleGraphs.Stone), "stone paving");
			Assert.IsTrue(Has(ExampleGraphs.White), "white kerbs");
			Assert.IsTrue(Has(ExampleGraphs.Wood), "wooden posts");
		}
	}
}
