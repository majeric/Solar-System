using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace GeometryNodes.Editor
{
	/// Tests of Scene Time: a graph moving its own pieces by the clock (the tram on its track), at the cost of
	/// transforms only, and graphs without it left exactly as they were
	public partial class GeometryNodesTests
	{
		private static GeometryGraph TramGraph()
		{
			var b = GraphBuilder.New("Tram");
			ExampleGraphs.Tram(b);
			return b.Graph;
		}

		/// The tram's track as the example builds it (the same code)
		private static CurveData TramTrackCurve()
		{
			var b = GraphBuilder.New("Track");
			try
			{
				b.Output(ExampleGraphs.TramTrack(b), "Curve");
				var r = b.Graph.Evaluate();
				Assert.IsTrue(r.Ok, string.Join("; ", r.Errors));
				return r.Geometry.Curves;
			}
			finally { GeometryGraph.Free(b.Graph); }
		}

		/// The point a distance along a cyclic polyline (wrapped round its length), and the direction of its leg there
		private static (Vector3 Point, Vector3 Direction, float Length) AlongLoop(CurveData c, float distance)
		{
			var n = c.SplineSize[0];
			var total = 0f;
			for (var i = 0; i < n; i++)
			{
				total += Vector3.Distance(c.Point(0, i), c.Point(0, (i + 1) % n));
			}
			var d = distance - total * Mathf.Floor(distance / total);
			for (var i = 0; i < n; i++)
			{
				var a = c.Point(0, i);
				var b = c.Point(0, (i + 1) % n);
				var leg = Vector3.Distance(a, b);
				if (d <= leg || i == n - 1)
				{
					return (Vector3.Lerp(a, b, leg > 0 ? Mathf.Clamp01(d / leg) : 0), (b - a).normalized, total);
				}
				d -= leg;
			}

			return (c.Point(0, 0), Vector3.forward, total);
		}

		private static Dictionary<string, object> At(double seconds) => new() { [SceneTimeNode.Key] = seconds };

		[Test]
		public void SceneTimeTramCarSitsOnItsTrackAtSpeedTimesTime()
		{
			var graph = TramGraph();
			try
			{
				var track = TramTrackCurve();
				var baked = GraphBaker.Bake(graph, At(0), Matrix4x4.identity);
				Assert.IsTrue(baked.Ok, string.Join("; ", baked.Problems.Concat(baked.Errors.Select(e => e.ToString()))));
				CollectionAssert.AreEqual(new[] { SceneTimeNode.Key }, baked.LiveInputs, "the clock is the graph's one Live value");
				Assert.AreEqual(1, baked.Pieces.Count, "the car is the one moving piece");
				Assert.AreEqual("Tram car", baked.Pieces[0].Name.Split('/').Last());
				Assert.Greater(baked.Static.Mesh.FaceCount, 100, "the track is frozen");
				Assert.IsNotNull(baked.Plan, "the pose flattens");
				var id = baked.Pieces[0].Id;
				var length = AlongLoop(track, 0).Length;
				// Round the straights, the bends and past a lap
				foreach (var t in new[] { 0.0, 2.5, 7.0, 13.25, length / ExampleGraphs.TramSpeed + 3.0, 1000.0 })
				{
					var expected = AlongLoop(track, (float)(ExampleGraphs.TramSpeed * t));
					var flat = baked.Plan.Run(At(t))[id];
					var pose = GraphBaker.Pose(graph, At(t), Matrix4x4.identity)[id];
					Vector3 at = flat.GetColumn(3);
					Assert.Less(Vector3.Distance(expected.Point, at), 0.01f, $"at {t} s the car is {ExampleGraphs.TramSpeed * t} m along the track");
					Assert.Less(Vector3.Distance(at, pose.GetColumn(3)), 1e-4f, $"the flattened pose agrees with posing at {t} s");
					Assert.Greater(Vector3.Dot(flat.GetColumn(2), expected.Direction), 0.999f, $"facing along the track at {t} s");
				}
			}
			finally { GeometryGraph.Free(graph); }
		}

		[Test]
		public void SceneTimeOnlyMovesTheCarWithNoEvaluation()
		{
			var graph = TramGraph();
			var go = new GameObject("Tram");
			try
			{
				var track = TramTrackCurve();
				var renderer = go.AddComponent<GeometryGraphRenderer>();
				renderer.graph = graph;
				renderer.SyncParameters();
				renderer.Rebuild();
				Assert.IsTrue(renderer.UsesSceneTime);
				Assert.IsFalse(renderer.Animating, "edit mode keeps the clock still unless asked");
				renderer.animateInEditor = true;
				Assert.IsTrue(renderer.Animating);
				renderer.animateInEditor = false;
				Assert.IsNotNull(renderer.Baked, renderer.Status);
				Assert.IsTrue(renderer.Baked.Ok, renderer.Status);
				var bake = renderer.Baked;
				var car = go.transform.Find("GN Tram/Tram car");
				Assert.IsNotNull(car, "the car is its own object, named for its node");
				var evaluations = GraphEvaluator.Evaluations;
				foreach (var t in new[] { 1.0, 4.0, 9.5, 30.0 })
				{
					renderer.SetSceneTime(t);
					var expected = AlongLoop(track, (float)(ExampleGraphs.TramSpeed * t));
					Assert.Less(Vector3.Distance(expected.Point, car.localPosition), 0.01f, $"the car at {t} s");
				}

				Assert.AreEqual(evaluations, GraphEvaluator.Evaluations, "setting the time evaluates nothing");
				Assert.AreSame(bake, renderer.Baked, "nor rebakes");
				// Speed isn't Live: changing it rebakes (once), and the clock then moves the car at the new speed
				renderer.SetParameter("Speed", 8f);
				renderer.Refresh();
				Assert.AreNotSame(bake, renderer.Baked);
				car = go.transform.Find("GN Tram/Tram car");
				renderer.SetSceneTime(3);
				Assert.Less(Vector3.Distance(AlongLoop(track, 24).Point, car.localPosition), 0.01f);
			}
			finally
			{
				Object.DestroyImmediate(go);
				GeometryGraph.Free(graph);
			}
		}

		[Test]
		public void SceneTimeInsideAGroupMovesItsPiece()
		{
			// A body that lifts a cube by the clock, used by a Node Group: the group's piece moves with the time
			var body = GraphBuilder.New("Lift");
			body.Graph.hideFlags = HideFlags.DontSave;
			var up = body.Node("Utility/Combine XYZ").From(body.Node(SceneTimeNode.Path), "Seconds", "Y");
			body.Output(body.Node("Geometry/Transform").From(body.Node("Mesh/Cube"), "Mesh", "Geometry").From(up, "Vector", "Translation").Label("Lifted"));
			var b = GraphBuilder.New("Outer");
			b.Output(b.Node(NodeGroupNode.Path).Set("Graph", body.Graph).Label("Lift group"));
			try
			{
				Assert.IsTrue(GeometryGraph.UsesSceneTime(b.Graph), "found inside the group");
				var baked = GraphBaker.Bake(b.Graph, At(0), Matrix4x4.identity);
				Assert.IsTrue(baked.Ok, string.Join("; ", baked.Problems.Concat(baked.Errors.Select(e => e.ToString()))));
				Assert.AreEqual(1, baked.Pieces.Count);
				Assert.AreEqual(0, baked.Static.Mesh?.FaceCount ?? 0, "nothing else to freeze");
				Assert.IsNotNull(baked.Plan);
				Assert.AreEqual(2.5f, baked.Plan.Run(At(2.5))[baked.Pieces[0].Id].GetColumn(3).y, 1e-5f);
				Assert.AreEqual(7f, GraphBaker.Pose(b.Graph, At(7), Matrix4x4.identity)[baked.Pieces[0].Id].GetColumn(3).y, 1e-5f);
			}
			finally { GeometryGraph.Free(b.Graph); }
		}

		[Test]
		public void AGraphWithoutSceneTimeIsAsBefore()
		{
			var b = GraphBuilder.New("Rocks");
			ExampleGraphs.Rocks(b);
			var go = new GameObject("Rocks");
			try
			{
				Assert.IsFalse(GeometryGraph.UsesSceneTime(b.Graph));
				CollectionAssert.IsEmpty(GraphBaker.LiveInputs(b.Graph), "no clock among the Live inputs");
				var renderer = go.AddComponent<GeometryGraphRenderer>();
				renderer.graph = b.Graph;
				renderer.SyncParameters();
				renderer.Rebuild();
				Assert.IsFalse(renderer.UsesSceneTime);
				Assert.IsFalse(renderer.Animating);
				CollectionAssert.IsEmpty(renderer.LiveInputs());
				Assert.IsNull(renderer.Baked, "evaluated, not baked");
				Assert.IsFalse(renderer.ParameterValues().ContainsKey(SceneTimeNode.Key));
				var output = renderer.Output;
				var evaluations = GraphEvaluator.Evaluations;
				renderer.SetSceneTime(12);
				Assert.AreEqual(evaluations, GraphEvaluator.Evaluations);
				Assert.AreSame(output, renderer.Output, "the clock changes nothing");
				// A time passed in anyway changes nothing either
				var plain = b.Graph.Evaluate().Geometry.Mesh;
				var timed = b.Graph.Evaluate(At(12)).Geometry.Mesh;
				Assert.AreEqual(plain.PointCount, timed.PointCount);
				for (var i = 0; i < plain.PointCount; i++)
				{
					Assert.AreEqual(plain.Positions[i], timed.Positions[i]);
				}
			}
			finally
			{
				Object.DestroyImmediate(go);
				GeometryGraph.Free(b.Graph);
			}
		}
	}
}
