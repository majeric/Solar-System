using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace GeometryNodes.Editor
{
	/// Tests of the nodes' debug views (the scene view's drawings of what a node makes): the toggle, what the evaluator
	/// keeps for it, and the shapes the generic and node views turn that into (the data the drawing reads, not pixels)
	public partial class GeometryNodesTests
	{
		/// Evaluates a graph built by build, with the nodes it returns ticked for their debug view
		private static GraphResult DebugRun(System.Func<GraphBuilder, GraphBuilder.NodeRef[]> build)
		{
			var b = GraphBuilder.New();
			try
			{
				foreach (var n in build(b))
				{
					n.Data.debugView = true;
				}

				var r = b.Graph.Evaluate();
				Assert.IsTrue(r.Ok, string.Join("; ", r.Errors));
				return r;
			}
			finally
			{
				GeometryGraph.Free(b.Graph);
			}
		}

		[Test]
		public void DebugViewIsOffByDefaultAndSurvivesSaveAndLoad()
		{
			var b = GraphBuilder.New();
			var copy = ScriptableObject.CreateInstance<GeometryGraph>();
			try
			{
				var cube = b.Node("Mesh/Cube");
				var grid = b.Node("Mesh/Grid");
				b.Output(cube, "Mesh");
				Assert.IsFalse(cube.Data.debugView, "a new node starts with its debug view off");
				grid.Data.debugView = true;
				var json = JsonUtility.ToJson(b.Graph);
				JsonUtility.FromJsonOverwrite(json, copy);
				Assert.IsTrue(copy.Node(grid.Data.id).debugView, "the tick is saved");
				Assert.IsFalse(copy.Node(cube.Data.id).debugView);
				// An asset saved before the field existed loads with every view off
				var old = ScriptableObject.CreateInstance<GeometryGraph>();
				JsonUtility.FromJsonOverwrite(json.Replace("\"debugView\":true", "").Replace("\"debugView\":false", "").Replace(",,", ",").Replace("{,", "{").Replace(",}", "}"), old);
				Assert.IsFalse(old.Node(grid.Data.id).debugView);
				Object.DestroyImmediate(old);
			}
			finally
			{
				GeometryGraph.Free(b.Graph);
				Object.DestroyImmediate(copy);
			}
		}

		[Test]
		public void DebugViewCapturesOnlyTheTickedNodes()
		{
			GraphBuilder.NodeRef grid = default;
			var none = DebugRun(b =>
			{
				b.Output(b.Node("Mesh/Cube"), "Mesh");
				return new GraphBuilder.NodeRef[0];
			});
			Assert.IsNull(none.Captures, "nothing is kept when no view is on");

			var r = DebugRun(b =>
			{
				grid = b.Node("Region/Grid Regions").Set("Lots X", 2).Set("Lots Z", 2);
				GraphBuilder.NodeRef cube = b.Node("Mesh/Cube");
				var join = b.Node("Geometry/Join Geometry").From(grid, "Regions", "Geometry 1").From(cube, "Mesh", "Geometry 2");
				b.Output(join);
				return new[] { grid };
			});
			Assert.IsNotNull(r.Captures);
			Assert.AreEqual(1, r.Captures.Count);
			Assert.IsTrue(r.Captures.TryGetValue(grid.Data.id, out var c));
			Assert.AreEqual("Region/Grid Regions", c.Type);
			Assert.AreEqual(4, ((Geometry)c.Outputs["Regions"]).Mesh.FaceCount);
		}

		[Test]
		public void DebugViewShowsANodeNothingReachesYet()
		{
			GraphBuilder.NodeRef loose = default;
			var r = DebugRun(b =>
			{
				b.Output(b.Node("Mesh/Cube"), "Mesh");
				loose = b.Node("Curve/Curve Circle").Set("Resolution", 8);
				return new[] { loose };
			});
			Assert.IsTrue(r.Captures.ContainsKey(loose.Data.id), "a ticked node off the output still runs for its view");
			Assert.AreEqual(1, DebugViews.For(r.Captures[loose.Data.id]).Count("curve"));
		}

		[Test]
		public void DebugViewOutlinesEachRegionOnce()
		{
			GraphBuilder.NodeRef grid = default;
			var r = DebugRun(b =>
			{
				grid = b.Node("Region/Grid Regions").Set("Lots X", 4).Set("Lots Z", 3).Set("Gap", 1f);
				b.Output(grid, "Regions");
				return new[] { grid };
			});
			var shapes = DebugViews.For(r.Captures[grid.Data.id], r.Geometry);
			Assert.AreEqual(12, shapes.Count("region"));
			foreach (var l in shapes.Lines)
			{
				if (l.Kind == "region")
				{
					Assert.AreEqual(4, l.Points.Length, "a lot's outline is its four corners");
				}
			}

			var labels = new HashSet<string>();
			foreach (var t in shapes.Labels)
			{
				labels.Add(t.Value);
			}

			for (var i = 0; i < 12; i++)
			{
				Assert.IsTrue(labels.Contains(i.ToString()), "region " + i + " is numbered");
			}

			Assert.AreEqual(1, shapes.Boxes.Count, "the regions' bounds");
		}

		[Test]
		public void DebugViewJoinsARegionsFacesIntoOneOutline()
		{
			// Two squares side by side, each with its own corners, in one region: one outline of six points round both
			var m = new MeshData();
			void Square(float x0)
			{
				var a = m.AddPoint(new Vector3(x0, 0, 0));
				var b = m.AddPoint(new Vector3(x0, 0, 1));
				var c = m.AddPoint(new Vector3(x0 + 1, 0, 1));
				var d = m.AddPoint(new Vector3(x0 + 1, 0, 0));
				m.AddFace(a, b, c, d);
			}

			Square(0);
			Square(1);
			m.FaceAttrs.Set(RegionOps.RegionAttribute, new[] { 5, 5 });
			var loops = DebugViews.Outlines(m, new[] { 0, 1 });
			Assert.AreEqual(1, loops.Count);
			Assert.AreEqual(6, loops[0].Length);
			var shapes = new DebugShapes();
			DebugViews.Regions(m, shapes);
			Assert.AreEqual(1, shapes.Count("region"));
			Assert.AreEqual(2, shapes.Fills.Count, "each face tinted");
		}

		[Test]
		public void DebugViewMarksPointsWithTheirFacing()
		{
			var cloud = new PointCloud();
			for (var i = 0; i < 5; i++)
			{
				cloud.Add(new Vector3(i, 0, 0));
			}

			cloud.Attrs.Set("rotation", new Vector3[5]);
			var capture = new NodeCapture { Type = "Test/Points", Name = "Points" };
			capture.Outputs["Points"] = new Geometry { Points = cloud };
			var shapes = DebugViews.For(capture);
			Assert.AreEqual(5, shapes.Count("point"));
			Assert.AreEqual(5, shapes.Count("rotation"), "each point's facing as a short line");
			Assert.AreEqual(0, shapes.Count("normal"), "no normals to show");

			// Scattered points, through the evaluator: dots, and their Normal field coloured onto them
			GraphBuilder.NodeRef scatter = default;
			var r = DebugRun(b =>
			{
				var grid = b.Node("Mesh/Grid");
				scatter = b.Node("Point/Distribute Points on Faces").From(grid, "Mesh", "Mesh").Set("Density", 20f);
				b.Output(scatter, "Points");
				return new[] { scatter };
			});
			var count = r.Geometry.Count(Domain.Point);
			Assert.Greater(count, 0);
			Assert.AreEqual(count, DebugViews.For(r.Captures[scatter.Data.id], r.Geometry).Count("point"));
		}

		[Test]
		public void DebugViewDrawsCurvesAsLinesWithDirection()
		{
			var c = new CurveData();
			c.AddSpline(new[] { Vector3.zero, Vector3.right, new Vector3(2, 0, 1) }, false);
			c.AddSpline(new[] { Vector3.zero, Vector3.forward, Vector3.one, Vector3.right }, true);
			var capture = new NodeCapture { Type = "Test/Curves", Name = "Curves" };
			capture.Outputs["Curve"] = new Geometry { Curves = c };
			var shapes = DebugViews.For(capture);
			Assert.AreEqual(2, shapes.Count("curve"));
			var lines = shapes.Lines.FindAll(l => l.Kind == "curve");
			Assert.IsFalse(lines[0].Closed);
			Assert.IsTrue(lines[1].Closed, "a cyclic spline is drawn closed");
			Assert.IsTrue(lines[0].Arrows, "with arrows along its direction");
			Assert.AreEqual(3, lines[0].Points.Length);
			Assert.AreEqual(7, shapes.Labels.Count - 1, "every point numbered, and the node's name");
		}

		[Test]
		public void DebugViewReadsAFieldOnTheGeometryThatUsedIt()
		{
			// Position feeds Set Position's Offset on a grid: its view shows values on the grid's faces
			GraphBuilder.NodeRef position = default;
			var r = DebugRun(b =>
			{
				GraphBuilder.NodeRef grid = b.Node("Mesh/Grid");
				position = b.Node("Input/Position");
				var set = b.Node("Geometry/Set Position").From(grid, "Mesh", "Geometry").From(position, "Position", "Offset");
				b.Output(set);
				return new[] { position };
			});
			var capture = r.Captures[position.Data.id];
			Assert.IsNotNull(capture.UsedOn, "the geometry Set Position worked on");
			Assert.AreEqual(r.Geometry.Count(Domain.Face), capture.UsedOn.Count(Domain.Face));
			var shapes = DebugViews.For(capture, r.Geometry);
			Assert.AreEqual(r.Geometry.Count(Domain.Face), shapes.Count("vector"), "a vector field as a dot per face");
			Assert.Greater(shapes.Labels.Count, 1, "values labelled at a few faces");
		}

		[Test]
		public void DebugViewShowsFootprintExclusionZonesAndWhatItTookOut()
		{
			GraphBuilder.NodeRef exclusion = default;
			var r = DebugRun(b =>
			{
				var ground = b.Node("Mesh/Grid").Set("Size X", 10f).Set("Size Y", 10f);
				var points = b.Node("Point/Distribute Points on Faces").From(ground, "Mesh", "Mesh").Set("Density", 4f);
				var lot = b.Node("Region/Grid Regions").Set("Size X", 4f).Set("Size Z", 4f).Set("Lots X", 1).Set("Lots Z", 1).Set("Gap", 0f);
				exclusion = b.Node("Region/Footprint Exclusion").From(points, "Points", "Geometry").From(lot, "Regions", "Footprint").Set("Margin", 0.5f);
				b.Output(exclusion);
				return new[] { exclusion };
			});
			var capture = r.Captures[exclusion.Data.id];
			var shapes = DebugViews.For(capture, r.Geometry);
			Assert.AreEqual(1, shapes.Count("zone"), "the footprint's face");
			Assert.AreEqual(4 * 2 + 4 * 2, shapes.Count("margin"), "two sides and two round ends per edge");
			var before = ((Geometry)capture.Inputs["Geometry"]).Count(Domain.Point);
			Assert.Greater(shapes.Count("removed"), 0);
			Assert.AreEqual(before - r.Geometry.Count(Domain.Point), shapes.Count("removed"));
		}

		[Test]
		public void DebugViewRegistryFindsNodeViews()
		{
			Assert.IsTrue(DebugViews.Views.ContainsKey("Region/Footprint Exclusion"));
			Assert.IsTrue(DebugViews.Views.ContainsKey("Sample/Raycast"));
			foreach (var type in DebugViews.Views.Keys)
			{
				Assert.IsTrue(NodeRegistry.Types.ContainsKey(type), type + " is a node type");
			}
		}
	}
}
