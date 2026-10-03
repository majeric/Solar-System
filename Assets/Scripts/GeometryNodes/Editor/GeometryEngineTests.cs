using System.Collections.Generic;
using System.Diagnostics;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GeometryNodes.Editor
{
	/// Tests of the evaluator itself: evaluating on a worker (GraphJob), cancelling, Unity calls handed back to the
	/// main thread, kept outputs between evaluations (GraphCache), body interfaces on graph inputs, and the builder
	public partial class GeometryNodesTests
	{
		/// A graph slow enough to watch: a 400 x 400 grid lifted by detailed noise
		private static GraphBuilder SlowGraph()
		{
			var b = GraphBuilder.New("Slow");
			var grid = b.Node("Mesh/Grid").Set("Size X", 50f).Set("Size Y", 50f).Set("Vertices X", 400).Set("Vertices Y", 400);
			var noise = b.Node("Input/Noise Texture").Set("Detail", 12f).Set("Scale", 3f);
			var lift = b.Node("Utility/Combine XYZ").From(noise, "Fac", "Y");
			b.Output(b.Node("Geometry/Set Position").From(grid, "Mesh", "Geometry").From(lift, "Vector", "Offset"));
			return b;
		}

		/// Fails unless two results' meshes are the same, point for point and face for face
		private static void AssertSameMesh(GraphResult expected, GraphResult actual, string what)
		{
			var a = expected.Geometry.Mesh;
			var b = actual.Geometry.Mesh;
			Assert.IsNotNull(a, what + ": a mesh expected");
			Assert.IsNotNull(b, what + ": no mesh");
			Assert.AreEqual(a.PointCount, b.PointCount, what + ": points");
			Assert.AreEqual(a.FaceCount, b.FaceCount, what + ": faces");
			for (var i = 0; i < a.PointCount; i++)
				Assert.Less((a.Positions[i] - b.Positions[i]).sqrMagnitude, 1e-12f, $"{what}: point {i}");
			for (var f = 0; f < a.FaceCount; f++) Assert.AreEqual(a.FaceSize[f], b.FaceSize[f], $"{what}: face {f}");
			var ca = a.FaceAttrs.Get("color")?.Colors();
			var cb = b.FaceAttrs.Get("color")?.Colors();
			Assert.AreEqual(ca == null, cb == null, what + ": face colours");
			if (ca != null)
				for (var f = 0; f < ca.Length; f++) Assert.AreEqual(ca[f], cb[f], $"{what}: colour of face {f}");
		}

		private static GraphResult ShipWith(Dictionary<string, object> parameters, GraphCache cache, GeometryGraph graph)
		{
			var r = graph.Evaluate(parameters, Matrix4x4.identity, cache);
			Assert.IsTrue(r.Ok, string.Join("; ", r.Errors));
			return r;
		}

		[Test]
		public void AWorkerEvaluatesTheShipAsTheMainThreadDoes()
		{
			var b = GraphBuilder.New("Ship");
			ShipGraph.Build(b);
			try
			{
				var here = b.Graph.Evaluate();
				var job = GraphJob.Start(b.Graph, null, Matrix4x4.identity);
				var there = job.Complete();
				Assert.IsNull(job.Failure, job.Failure?.ToString());
				Assert.IsTrue(there.Ok, string.Join("; ", there.Errors));
				AssertSameMesh(here, there, "the ship on a worker");
				Assert.AreEqual(1f, job.Progress.Fraction, 1e-4f, "the progress reaches the end");
			}
			finally
			{
				GeometryGraph.Free(b.Graph);
			}
		}

		[Test]
		public void ASlowGraphEvaluatesWithoutBlockingAndCanBeCancelled()
		{
			var b = SlowGraph();
			try
			{
				var watch = Stopwatch.StartNew();
				var completed = 0;
				var job = GraphJob.Start(b.Graph, null, Matrix4x4.identity, completed: _ => completed++);
				var startMs = watch.Elapsed.TotalMilliseconds;
				Assert.IsFalse(job.IsDone, "the job is still running when Start returns");
				var result = job.Complete();
				var totalMs = watch.Elapsed.TotalMilliseconds;
				Assert.IsTrue(result.Ok, string.Join("; ", result.Errors));
				Assert.AreEqual(1, completed, "Completed raised once");
				Assert.Less(startMs, totalMs / 4, $"Start took {startMs:0} ms of the job's {totalMs:0} ms");
				Assert.AreEqual(400 * 400, result.Geometry.Mesh.PointCount);

				// Cancelled: it stops, Completed is never raised, and the next job runs as usual
				completed = 0;
				var cancelled = GraphJob.Start(b.Graph, null, Matrix4x4.identity, completed: _ => completed++);
				cancelled.Cancel();
				cancelled.Complete();
				Assert.IsTrue(cancelled.IsDone, "the cancelled job stopped");
				Assert.AreEqual(0, completed, "a cancelled job doesn't complete");
				var again = GraphJob.Start(b.Graph, null, Matrix4x4.identity).Complete();
				AssertSameMesh(result, again, "a job after a cancelled one");
			}
			finally
			{
				GeometryGraph.Free(b.Graph);
			}
		}

		[Test]
		public void AWorkerHandsPhysicsAndUnityObjectsToTheMainThread()
		{
			var far = new Vector3(3000, 3000, 3000);
			var box = new GameObject("Geometry Nodes engine test box");
			var b = GraphBuilder.New("Physics on a worker");
			var inner = GraphBuilder.New("Inner group");
			inner.Graph.hideFlags = HideFlags.DontSave;
			try
			{
				box.AddComponent<BoxCollider>().size = new Vector3(4, 1, 4);
				box.transform.position = far + new Vector3(0, 2, 0);
				Physics.SyncTransforms();

				// A group (its name read on the worker) whose points drop onto the box through Physics Raycast
				inner.Output(WorldPoints(inner, far + new Vector3(0.5f, 10, -1), far + new Vector3(1, 10, 1)));
				var group = b.Node("Group/Node Group").Set("Graph", inner.Graph).Setting("Own Object", true);
				var ray = b.Node("Sample/Physics Raycast").Set("Ray Length", 20f);
				var move = b.Node("Geometry/Set Position").From(group, "Geometry", "Geometry").From(ray, "Hit Position", "Position").From(ray, "Is Hit", "Selection");
				b.Output(move);

				var here = b.Graph.Evaluate();
				Assert.IsTrue(here.Ok, string.Join("; ", here.Errors));
				var there = GraphJob.Start(b.Graph, null, Matrix4x4.identity).Complete();
				Assert.IsTrue(there.Ok, string.Join("; ", there.Errors));
				var p = there.Geometry.Points.Positions;
				AssertNear(far + new Vector3(0.5f, 2.5f, -1), p[0], 1e-3f, "dropped onto the box, on a worker");
				for (var i = 0; i < p.Count; i++) AssertNear(here.Geometry.Points.Positions[i], p[i], 1e-5f, "as on the main thread");
			}
			finally
			{
				Object.DestroyImmediate(box);
				GeometryGraph.Free(b.Graph);
				GeometryGraph.Free(inner.Graph);
			}
		}

		[Test]
		public void AParameterChangeRerunsOnlyWhatItReaches()
		{
			var b = GraphBuilder.New("Two branches");
			try
			{
				b.Parameter("Size", ValueKind.Float, 2f).Parameter("Lift", ValueKind.Float, 0f);
				var cube = b.Node("Mesh/Cube").Label("Cube");
				var scale = b.Node("Utility/Combine XYZ").FromInput("Size", "X").FromInput("Size", "Y").FromInput("Size", "Z");
				var sized = b.Node("Geometry/Transform").From(cube, "Mesh", "Geometry").From(scale, "Vector", "Scale");
				var grid = b.Node("Mesh/Grid").Set("Vertices X", 20).Set("Vertices Y", 20);
				var lift = b.Node("Utility/Combine XYZ").FromInput("Lift", "Y");
				var lifted = b.Node("Geometry/Set Position").From(grid, "Mesh", "Geometry").From(lift, "Vector", "Offset");
				b.Output(b.Node("Geometry/Join Geometry").From(sized, "Geometry", "Geometry 1").From(lifted, "Geometry", "Geometry 2"));

				var cache = new GraphCache();
				var first = b.Graph.Evaluate(new Dictionary<string, object> { ["Lift"] = 1f }, Matrix4x4.identity, cache);
				Assert.IsTrue(first.Ok, string.Join("; ", first.Errors));
				Assert.AreEqual(0, first.NodesReused, "nothing kept the first time");

				// Lift reaches only the grid's branch and the join: the cube, its scale and the grid itself are kept
				var parameters = new Dictionary<string, object> { ["Lift"] = 3f };
				var second = b.Graph.Evaluate(parameters, Matrix4x4.identity, cache);
				Assert.AreEqual(4, second.NodesReused, "kept: the cube, its size, the sizing and the grid");
				Assert.IsFalse(second.NodeMilliseconds.ContainsKey(cube.Data.id), "the cube didn't run");
				Assert.IsTrue(second.NodeMilliseconds.ContainsKey(lifted.Data.id), "the lift ran");
				AssertSameMesh(b.Graph.Evaluate(parameters), second, "kept outputs");

				// Nothing changed: everything but the group's own input and output is kept
				var third = b.Graph.Evaluate(parameters, Matrix4x4.identity, cache);
				Assert.AreEqual(7, third.NodesReused);

				// An edit to the graph (a node's value) is seen
				grid.Set("Vertices X", 10);
				var edited = b.Graph.Evaluate(parameters, Matrix4x4.identity, cache);
				AssertSameMesh(b.Graph.Evaluate(parameters), edited, "after an edit");
			}
			finally
			{
				GeometryGraph.Free(b.Graph);
			}
		}

		[Test]
		public void KeptShipOutputsGiveTheSameShip()
		{
			var b = GraphBuilder.New("Ship");
			ShipGraph.Build(b);
			try
			{
				var cache = new GraphCache();
				ShipWith(null, cache, b.Graph);
				foreach (var change in new Dictionary<string, object>[]
				         {
					         new() { ["Seat Colour"] = Color.red },
					         new() { ["Seat Colour"] = Color.red, ["Hull Length"] = 14f },
					         new() { ["Seat Colour"] = Color.red, ["Hull Length"] = 14f, ["Iris Open"] = 0.5f },
				         })
				{
					var kept = ShipWith(change, cache, b.Graph);
					Assert.Greater(kept.NodesReused, 0, "some of the ship is kept");
					AssertSameMesh(b.Graph.Evaluate(change), kept, "the ship with " + string.Join(", ", change.Keys));
				}
			}
			finally
			{
				GeometryGraph.Free(b.Graph);
			}
		}

		[Test]
		public void AGraphInputsInterfaceGivesLinkedBodiesTheirPorts()
		{
			var template = GraphBuilder.New("Body interface");
			var body = GraphBuilder.New("Tall body");
			var b = GraphBuilder.New();
			template.Graph.hideFlags = body.Graph.hideFlags = HideFlags.DontSave;
			try
			{
				template.Parameter("Centre", ValueKind.Vector, Vector3.zero).Parameter("Height", ValueKind.Float, 1f);
				// The body passed in has the interface's Height (and its own default for it)
				body.Parameter("Centre", ValueKind.Vector, Vector3.zero).Parameter("Height", ValueKind.Float, 1f);
				var size = body.Node("Utility/Combine XYZ").Set("X", 1f).Set("Z", 1f).FromInput("Height", "Y");
				var cube = body.Node("Mesh/Cube").From(size, "Vector", "Size");
				body.Output(body.Node("Geometry/Transform").From(cube, "Mesh", "Geometry").FromInput("Centre", "Translation"));

				b.Parameter("Building", ValueKind.Object, null).Interface("Building", template.Graph);
				var height = b.Node("Input/Value").Set("Value", 3f);
				var each = b.Node("Group/For Each Region").FromInput("Building", "Graph").From(ThreeRegions(b), "Geometry", "Regions")
					.From(height, "Value", "Height");
				b.Output(each);
				Assert.IsNotNull(NodeRegistry.Create(each.Data).Input("Height"), "the interface's input is a port");

				var r = b.Graph.Evaluate(new Dictionary<string, object> { ["Building"] = body.Graph });
				Assert.IsTrue(r.Ok, string.Join("; ", r.Errors));
				var m = r.Geometry.Mesh;
				Assert.AreEqual(18, m.FaceCount, "a cube per region");
				var top = float.MinValue;
				foreach (var p in m.Positions) top = Mathf.Max(top, p.y);
				Assert.AreEqual(1.5f, top, 1e-4f, "the Height linked into the port reached the body");
			}
			finally
			{
				GeometryGraph.Free(b.Graph);
				GeometryGraph.Free(body.Graph);
				GeometryGraph.Free(template.Graph);
			}
		}

		[Test]
		public void TheBuilderKeepsTheLastValueSetAndRefusesMissingInputs()
		{
			var r = Run(b => b.Output(b.Node("Mesh/Cube").Set("Size", Vector3.one).Set("Size", new Vector3(4, 4, 4)), "Mesh"));
			var top = float.MinValue;
			foreach (var p in r.Geometry.Mesh.Positions) top = Mathf.Max(top, p.y);
			Assert.AreEqual(2f, top, 1e-4f, "the second Set wins");

			var g = GraphBuilder.New();
			try
			{
				g.Parameter("Size", ValueKind.Vector, Vector3.one);
				g.Output(g.Node("Mesh/Cube").FromInput("Szie", "Size"), "Mesh");
				var bad = g.Graph.Evaluate();
				Assert.IsFalse(bad.Ok, "a link from an input the graph doesn't have is an error");
				StringAssert.Contains("Szie", string.Join("; ", bad.Errors));
			}
			finally
			{
				GeometryGraph.Free(g.Graph);
			}
		}
	}
}
