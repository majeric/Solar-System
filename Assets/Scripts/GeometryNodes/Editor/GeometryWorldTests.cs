using NUnit.Framework;
using UnityEngine;

namespace GeometryNodes.Editor
{
	/// Tests of the world-reading nodes: Raycast, Physics Raycast, Geometry Proximity, Sample Nearest, Sample Index
	/// and Planet Up
	public partial class GeometryNodesTests
	{
		/// Point cloud points at given places, in order (a join of single-point nodes)
		private static GraphBuilder.NodeRef WorldPoints(GraphBuilder b, params Vector3[] at)
		{
			var join = b.Node("Geometry/Join Geometry");
			for (var i = 0; i < at.Length; i++)
			{
				join.From(b.Node("Mesh/Points").Set("Position", at[i]), "Points", "Geometry " + (i + 1));
			}
			return join;
		}

		/// Stores a field on the points of geo under name, to read back after evaluating
		private static GraphBuilder.NodeRef WorldStore(GraphBuilder b, GraphBuilder.NodeRef geo, string name, string type, GraphBuilder.NodeRef from, string port)
		{
			return b.Node("Attribute/Store Named Attribute").Setting("Type", type).Setting("Domain", "Point").Set("Name", name)
				.From(geo, "Geometry", "Geometry").From(from, port, "Value");
		}

		private static GraphResult WorldEvaluate(GraphBuilder b, GraphBuilder.NodeRef output)
		{
			b.Output(output);
			var r = b.Graph.Evaluate();
			Assert.IsTrue(r.Ok, string.Join("; ", r.Errors));
			return r;
		}

		private static void AssertNear(Vector3 expected, Vector3 actual, float tolerance, string message)
		{
			Assert.Less(Vector3.Distance(expected, actual), tolerance, $"{message}: expected {expected}, got {actual}");
		}

		[Test]
		public void RaycastDownOntoATiltedGridGivesThePlanesHeightAndNormal()
		{
			var b = GraphBuilder.New();
			try
			{
				var grid = b.Node("Mesh/Grid").Set("Size X", 20f).Set("Size Y", 20f).Set("Vertices X", 11).Set("Vertices Y", 11);
				var tilt = b.Node("Geometry/Transform").Set("Rotation", new Vector3(20, 0, 0)).From(grid, "Mesh", "Geometry");
				// The first source is straight above a grid vertex, where four triangles meet
				var src = WorldPoints(b, new Vector3(0, 10, 0), new Vector3(2.3f, 10, 3.1f), new Vector3(-4.4f, 10, -5.2f), new Vector3(50, 10, 0));
				var ray = b.Node("Sample/Raycast").From(tilt, "Geometry", "Target Geometry");
				var n = WorldStore(b, src, "n", "Vector", ray, "Hit Normal");
				var d = WorldStore(b, n, "d", "Float", ray, "Hit Distance");
				var hit = WorldStore(b, d, "hit", "Bool", ray, "Is Hit");
				var move = b.Node("Geometry/Set Position").From(hit, "Geometry", "Geometry").From(ray, "Hit Position", "Position").From(ray, "Is Hit", "Selection");
				var r = WorldEvaluate(b, move);

				var pts = r.Geometry.Points;
				var normal = Quaternion.Euler(20, 0, 0) * Vector3.up;
				var hits = pts.Attrs.Get("hit").Bools();
				var normals = pts.Attrs.Get("n").Vectors();
				var dists = pts.Attrs.Get("d").Floats();
				var sourcesXz = new[] { new Vector2(0, 0), new Vector2(2.3f, 3.1f), new Vector2(-4.4f, -5.2f) };
				for (var i = 0; i < 3; i++)
				{
					var p = pts.Positions[i];
					Assert.IsTrue(hits[i], "ray " + i + " hits");
					Assert.AreEqual(0, Vector3.Dot(p, normal), 1e-3f, "hit " + i + " lies on the plane");
					Assert.AreEqual(sourcesXz[i].x, p.x, 1e-3f);
					Assert.AreEqual(sourcesXz[i].y, p.z, 1e-3f);
					// The plane's height under (x, z): n.y h + n.z z = 0
					Assert.AreEqual(-normal.z * p.z / normal.y, p.y, 1e-3f);
					AssertNear(normal, normals[i], 1e-3f, "normal " + i);
					Assert.AreEqual(10 - p.y, dists[i], 1e-3f, "distance " + i);
				}

				Assert.IsFalse(hits[3], "the ray beside the grid misses");
				AssertNear(new Vector3(50, 10, 0), pts.Positions[3], 1e-4f, "a miss isn't moved");
				Assert.AreEqual(0, dists[3]);
			}
			finally
			{
				Object.DestroyImmediate(b.Graph);
			}
		}

		[Test]
		public void RaycastMissesBeyondItsLengthAndPointingAway()
		{
			var b = GraphBuilder.New();
			try
			{
				var grid = b.Node("Mesh/Grid").Set("Size X", 10f).Set("Size Y", 10f);
				var src = WorldPoints(b, new Vector3(1, 5, 1));
				var shortRay = b.Node("Sample/Raycast").Set("Ray Length", 4f).From(grid, "Mesh", "Target Geometry");
				var upRay = b.Node("Sample/Raycast").Set("Ray Direction", Vector3.up).From(grid, "Mesh", "Target Geometry");
				var longRay = b.Node("Sample/Raycast").Set("Ray Length", 6f).From(grid, "Mesh", "Target Geometry");
				var s1 = WorldStore(b, src, "short", "Bool", shortRay, "Is Hit");
				var s2 = WorldStore(b, s1, "up", "Bool", upRay, "Is Hit");
				var s3 = WorldStore(b, s2, "long", "Float", longRay, "Hit Distance");
				var r = WorldEvaluate(b, s3);
				var a = r.Geometry.Points.Attrs;
				Assert.IsFalse(a.Get("short").Bools()[0], "4 m doesn't reach ground 5 m below");
				Assert.IsFalse(a.Get("up").Bools()[0], "a ray pointing up misses the ground");
				Assert.AreEqual(5f, a.Get("long").Floats()[0], 1e-4f);
			}
			finally
			{
				Object.DestroyImmediate(b.Graph);
			}
		}

		[Test]
		public void RaycastReadsTheTargetsAttributeAtTheHit()
		{
			var b = GraphBuilder.New();
			try
			{
				// 1 m faces from -5 to 5; face index = row (z) x 10 + column (x)
				var grid = b.Node("Mesh/Grid").Set("Size X", 10f).Set("Size Y", 10f).Set("Vertices X", 11).Set("Vertices Y", 11);
				var src = WorldPoints(b, new Vector3(0.5f, 5, 0.5f), new Vector3(-4.5f, 5, -4.5f), new Vector3(1.3f, 5, -2.7f));
				var faceIndex = b.Node("Input/Index");
				var byFace = b.Node("Sample/Raycast").Setting("Data Type", "Float").Setting("Domain", "Face")
					.From(grid, "Mesh", "Target Geometry").From(faceIndex, "Index", "Attribute");
				var position = b.Node("Input/Position");
				var byPoint = b.Node("Sample/Raycast").Setting("Data Type", "Vector").Setting("Domain", "Point")
					.From(grid, "Mesh", "Target Geometry").From(position, "Position", "Attribute");
				var s1 = WorldStore(b, src, "face", "Float", byFace, "Attribute");
				var s2 = WorldStore(b, s1, "pos", "Vector", byPoint, "Attribute");
				var r = WorldEvaluate(b, s2);
				var faces = r.Geometry.Points.Attrs.Get("face").Floats();
				Assert.AreEqual(55, faces[0], 1e-4f);
				Assert.AreEqual(0, faces[1], 1e-4f);
				Assert.AreEqual(26, faces[2], 1e-4f);
				// Position blended from the hit triangle's corners is the hit point itself
				AssertNear(new Vector3(1.3f, 0, -2.7f), r.Geometry.Points.Attrs.Get("pos").Vectors()[2], 1e-4f, "interpolated position");
			}
			finally
			{
				Object.DestroyImmediate(b.Graph);
			}
		}

		[Test]
		public void RaycastTenThousandRaysOntoTwentyThousandTrianglesIsQuick()
		{
			var b = GraphBuilder.New();
			try
			{
				var ground = b.Node("Mesh/Grid").Set("Size X", 100f).Set("Size Y", 100f).Set("Vertices X", 101).Set("Vertices Y", 101);
				var tilt = b.Node("Geometry/Transform").Set("Rotation", new Vector3(0, 0, 10)).From(ground, "Mesh", "Geometry");
				var sources = b.Node("Mesh/Grid").Set("Size X", 90f).Set("Size Y", 90f).Set("Vertices X", 100).Set("Vertices Y", 100);
				var points = b.Node("Mesh/Mesh to Points").From(sources, "Mesh", "Mesh");
				var up = b.Node("Geometry/Transform").Set("Translation", new Vector3(0, 30, 0)).From(points, "Points", "Geometry");
				var ray = b.Node("Sample/Raycast").From(tilt, "Geometry", "Target Geometry");
				var move = b.Node("Geometry/Set Position").From(up, "Geometry", "Geometry").From(ray, "Hit Position", "Position").From(ray, "Is Hit", "Selection");
				var r = WorldEvaluate(b, move);
				var pts = r.Geometry.Points;
				Assert.AreEqual(10000, pts.Count);
				var normal = Quaternion.Euler(0, 0, 10) * Vector3.up;
				for (var i = 0; i < pts.Count; i++)
				{
					Assert.AreEqual(0, Vector3.Dot(pts.Positions[i], normal), 1e-3f, "point " + i + " on the ground");
				}
				Assert.Less(r.Milliseconds, 2000, "10k rays against 20k triangles took " + r.Milliseconds + " ms");
			}
			finally
			{
				Object.DestroyImmediate(b.Graph);
			}
		}

		[Test]
		public void PhysicsRaycastLandsOnABoxCollider()
		{
			// Far from anything the open scene might hold
			var far = new Vector3(3000, 3000, 3000);
			var box = new GameObject("Geometry Nodes test box");
			var b = GraphBuilder.New();
			try
			{
				box.AddComponent<BoxCollider>().size = new Vector3(4, 1, 4);
				box.transform.position = far + new Vector3(0, 2, 0);
				Physics.SyncTransforms();

				var src = WorldPoints(b, far + new Vector3(0.5f, 10, -1), far + new Vector3(10, 10, 0));
				var ray = b.Node("Sample/Physics Raycast").Set("Ray Length", 20f);
				var n = WorldStore(b, src, "n", "Vector", ray, "Hit Normal");
				var d = WorldStore(b, n, "d", "Float", ray, "Hit Distance");
				var hit = WorldStore(b, d, "hit", "Bool", ray, "Is Hit");
				var move = b.Node("Geometry/Set Position").From(hit, "Geometry", "Geometry").From(ray, "Hit Position", "Position").From(ray, "Is Hit", "Selection");
				var r = WorldEvaluate(b, move);
				var pts = r.Geometry.Points;
				var hits = pts.Attrs.Get("hit").Bools();
				Assert.IsTrue(hits[0], "the ray over the box hits it");
				AssertNear(far + new Vector3(0.5f, 2.5f, -1), pts.Positions[0], 1e-3f, "hit on the box's top");
				AssertNear(Vector3.up, pts.Attrs.Get("n").Vectors()[0], 1e-4f, "top face normal");
				Assert.AreEqual(7.5f, pts.Attrs.Get("d").Floats()[0], 1e-3f);
				Assert.IsFalse(hits[1], "the ray beside the box misses");
			}
			finally
			{
				Object.DestroyImmediate(box);
				Object.DestroyImmediate(b.Graph);
			}
		}

		[Test]
		public void GeometryProximityToALineCurveInSpaceAndInPlan()
		{
			var b = GraphBuilder.New();
			try
			{
				var line = b.Node("Curve/Curve Line").Set("Start", new Vector3(-5, 0, 0)).Set("End", new Vector3(5, 0, 0));
				var src = WorldPoints(b, new Vector3(0, 3, 2), new Vector3(8, 0, 0), new Vector3(-2, 0, -1), new Vector3(1, -4, 0));
				var edges = b.Node("Sample/Geometry Proximity").Setting("Target Element", "Edges").From(line, "Curve", "Target");
				var plan = b.Node("Sample/Geometry Proximity").Setting("Target Element", "Edges").Setting("Plan (XZ)", true).From(line, "Curve", "Target");
				var ends = b.Node("Sample/Geometry Proximity").Setting("Target Element", "Points").From(line, "Curve", "Target");
				var s1 = WorldStore(b, src, "d", "Float", edges, "Distance");
				var s2 = WorldStore(b, s1, "p", "Vector", edges, "Position");
				var s3 = WorldStore(b, s2, "dPlan", "Float", plan, "Distance");
				var s4 = WorldStore(b, s3, "dEnds", "Float", ends, "Distance");
				var s5 = WorldStore(b, s4, "pEnds", "Vector", ends, "Position");
				var r = WorldEvaluate(b, s5);
				var a = r.Geometry.Points.Attrs;
				var d = a.Get("d").Floats();
				var p = a.Get("p").Vectors();
				var dPlan = a.Get("dPlan").Floats();
				var dEnds = a.Get("dEnds").Floats();
				var pEnds = a.Get("pEnds").Vectors();

				Assert.AreEqual(Mathf.Sqrt(13), d[0], 1e-4f);
				Assert.AreEqual(3, d[1], 1e-4f);
				Assert.AreEqual(1, d[2], 1e-4f);
				Assert.AreEqual(4, d[3], 1e-4f);
				AssertNear(Vector3.zero, p[0], 1e-4f, "foot of the perpendicular");
				AssertNear(new Vector3(5, 0, 0), p[1], 1e-4f, "past the end: the end");
				AssertNear(new Vector3(-2, 0, 0), p[2], 1e-4f, "beside the line");
				// In plan the height doesn't count
				Assert.AreEqual(2, dPlan[0], 1e-4f);
				Assert.AreEqual(3, dPlan[1], 1e-4f);
				Assert.AreEqual(1, dPlan[2], 1e-4f);
				Assert.AreEqual(0, dPlan[3], 1e-4f);
				// Points: only the line's two ends
				Assert.AreEqual(3, dEnds[1], 1e-4f);
				Assert.AreEqual(Mathf.Sqrt(10), dEnds[2], 1e-4f);
				AssertNear(new Vector3(-5, 0, 0), pEnds[2], 1e-4f, "nearest end");
			}
			finally
			{
				Object.DestroyImmediate(b.Graph);
			}
		}

		[Test]
		public void GeometryProximityToFacesFindsTheSurfaceAndItsHeightInPlan()
		{
			var b = GraphBuilder.New();
			try
			{
				var flat = b.Node("Mesh/Grid").Set("Size X", 10f).Set("Size Y", 10f);
				var tilted = b.Node("Geometry/Transform").Set("Rotation", new Vector3(20, 0, 0)).From(flat, "Mesh", "Geometry");
				var src = WorldPoints(b, new Vector3(1, 4, 1), new Vector3(8, 2, 0), new Vector3(2, 10, 3));
				var faces = b.Node("Sample/Geometry Proximity").From(flat, "Mesh", "Target");
				var plan = b.Node("Sample/Geometry Proximity").Setting("Plan (XZ)", true).From(tilted, "Geometry", "Target");
				var s1 = WorldStore(b, src, "d", "Float", faces, "Distance");
				var s2 = WorldStore(b, s1, "p", "Vector", faces, "Position");
				var s3 = WorldStore(b, s2, "dPlan", "Float", plan, "Distance");
				var s4 = WorldStore(b, s3, "pPlan", "Vector", plan, "Position");
				var r = WorldEvaluate(b, s4);
				var a = r.Geometry.Points.Attrs;
				Assert.AreEqual(4, a.Get("d").Floats()[0], 1e-4f);
				AssertNear(new Vector3(1, 0, 1), a.Get("p").Vectors()[0], 1e-4f, "straight below");
				Assert.AreEqual(Mathf.Sqrt(13), a.Get("d").Floats()[1], 1e-4f);
				AssertNear(new Vector3(5, 0, 0), a.Get("p").Vectors()[1], 1e-4f, "the nearest edge");
				// In plan a point over the tilted grid is on it, and Position is the ground's real height there
				var normal = Quaternion.Euler(20, 0, 0) * Vector3.up;
				Assert.AreEqual(0, a.Get("dPlan").Floats()[2], 1e-4f);
				var ground = a.Get("pPlan").Vectors()[2];
				Assert.AreEqual(2, ground.x, 1e-3f);
				Assert.AreEqual(3, ground.z, 1e-3f);
				Assert.AreEqual(0, Vector3.Dot(ground, normal), 1e-3f, "on the tilted plane");
			}
			finally
			{
				Object.DestroyImmediate(b.Graph);
			}
		}

		[Test]
		public void SampleNearestAndSampleIndexCopyTheNearestPointsColour()
		{
			var b = GraphBuilder.New();
			try
			{
				var red = b.Node("Attribute/Store Named Attribute").Setting("Type", "Color").Setting("Domain", "Point").Set("Name", "col").Set("Value", Color.red)
					.From(b.Node("Mesh/Points").Set("Position", Vector3.zero), "Points", "Geometry");
				var green = b.Node("Attribute/Store Named Attribute").Setting("Type", "Color").Setting("Domain", "Point").Set("Name", "col").Set("Value", Color.green)
					.From(b.Node("Mesh/Points").Set("Position", new Vector3(5, 0, 0)), "Points", "Geometry");
				var blue = b.Node("Attribute/Store Named Attribute").Setting("Type", "Color").Setting("Domain", "Point").Set("Name", "col").Set("Value", Color.blue)
					.From(b.Node("Mesh/Points").Set("Position", new Vector3(0, 0, 5)), "Points", "Geometry");
				var seeds = b.Node("Geometry/Join Geometry").From(red, "Geometry", "Geometry 1").From(green, "Geometry", "Geometry 2").From(blue, "Geometry", "Geometry 3");

				var src = WorldPoints(b, new Vector3(4, 0, 1), new Vector3(0.5f, 0, 0.2f), new Vector3(1, 0, 6));
				var nearest = b.Node("Sample/Sample Nearest").From(seeds, "Geometry", "Geometry");
				var colour = b.Node("Input/Named Attribute").Setting("Type", "Color").Set("Name", "col");
				var sample = b.Node("Sample/Sample Index").Setting("Data Type", "Color").Setting("Domain", "Point")
					.From(seeds, "Geometry", "Geometry").From(colour, "Attribute", "Value").From(nearest, "Index", "Index");
				var s1 = WorldStore(b, src, "idx", "Int", nearest, "Index");
				var s2 = WorldStore(b, s1, "col", "Color", sample, "Value");
				var r = WorldEvaluate(b, s2);
				var a = r.Geometry.Points.Attrs;
				CollectionAssert.AreEqual(new[] { 1, 0, 2 }, a.Get("idx").Ints());
				var cols = a.Get("col").Colors();
				Assert.AreEqual(Color.green, cols[0]);
				Assert.AreEqual(Color.red, cols[1]);
				Assert.AreEqual(Color.blue, cols[2]);
			}
			finally
			{
				Object.DestroyImmediate(b.Graph);
			}
		}

		[Test]
		public void SampleIndexClampsAndSampleNearestFindsFaces()
		{
			var b = GraphBuilder.New();
			try
			{
				// Four 1 m faces: 0 (-x,-z), 1 (+x,-z), 2 (-x,+z), 3 (+x,+z)
				var grid = b.Node("Mesh/Grid").Set("Size X", 2f).Set("Size Y", 2f);
				var src = WorldPoints(b, new Vector3(0.6f, 3, -0.7f));
				var position = b.Node("Input/Position");
				var nearest = b.Node("Sample/Sample Nearest").Setting("Domain", "Face").From(grid, "Mesh", "Geometry");
				var atNearest = b.Node("Sample/Sample Index").Setting("Data Type", "Vector").Setting("Domain", "Face")
					.From(grid, "Mesh", "Geometry").From(position, "Position", "Value").From(nearest, "Index", "Index");
				// An unconnected Index is each element's own index, so a constant index comes from an Integer node
				var high = b.Node("Input/Integer").Set("Value", 99);
				var low = b.Node("Input/Integer").Set("Value", -5);
				var tooHigh = b.Node("Sample/Sample Index").Setting("Data Type", "Vector").Setting("Domain", "Face")
					.From(grid, "Mesh", "Geometry").From(position, "Position", "Value").From(high, "Value", "Index");
				var tooLow = b.Node("Sample/Sample Index").Setting("Data Type", "Vector").Setting("Domain", "Face")
					.From(grid, "Mesh", "Geometry").From(position, "Position", "Value").From(low, "Value", "Index");
				var s1 = WorldStore(b, src, "near", "Vector", atNearest, "Value");
				var s2 = WorldStore(b, s1, "high", "Vector", tooHigh, "Value");
				var s3 = WorldStore(b, s2, "low", "Vector", tooLow, "Value");
				var s4 = WorldStore(b, s3, "face", "Int", nearest, "Index");
				var r = WorldEvaluate(b, s4);
				var a = r.Geometry.Points.Attrs;
				Assert.AreEqual(1, a.Get("face").Ints()[0]);
				AssertNear(new Vector3(0.5f, 0, -0.5f), a.Get("near").Vectors()[0], 1e-4f, "centre of the nearest face");
				AssertNear(new Vector3(0.5f, 0, 0.5f), a.Get("high").Vectors()[0], 1e-4f, "99 clamps to the last face");
				AssertNear(new Vector3(-0.5f, 0, -0.5f), a.Get("low").Vectors()[0], 1e-4f, "-5 clamps to the first face");
			}
			finally
			{
				Object.DestroyImmediate(b.Graph);
			}
		}

		[Test]
		public void PlanetUpPointsAwayFromTheCentreAndItsRotationTurnsYOntoIt()
		{
			var b = GraphBuilder.New();
			try
			{
				var src = WorldPoints(b, new Vector3(0, 10, 0), new Vector3(10, 0, 0), new Vector3(0, 0, -3));
				var up = b.Node("Sample/Planet Up");
				var offCentre = b.Node("Sample/Planet Up").Set("Centre", new Vector3(0, -10, 0));
				var s1 = WorldStore(b, src, "up", "Vector", up, "Up");
				var s2 = WorldStore(b, s1, "rot", "Vector", up, "Rotation");
				var s3 = WorldStore(b, s2, "up2", "Vector", offCentre, "Up");
				var r = WorldEvaluate(b, s3);
				var a = r.Geometry.Points.Attrs;
				var ups = a.Get("up").Vectors();
				var rots = a.Get("rot").Vectors();
				var expected = new[] { Vector3.up, Vector3.right, Vector3.back };
				for (var i = 0; i < 3; i++)
				{
					AssertNear(expected[i], ups[i], 1e-5f, "up " + i);
					AssertNear(expected[i], Quaternion.Euler(rots[i]) * Vector3.up, 1e-4f, "rotation " + i + " turns +Y up");
				}

				AssertNear(Vector3.zero, rots[0], 1e-4f, "no turn at the top");
				AssertNear(new Vector3(1, 1, 0).normalized, a.Get("up2").Vectors()[1], 1e-5f, "from a centre below");
			}
			finally
			{
				Object.DestroyImmediate(b.Graph);
			}
		}

		[Test]
		public void ScatterOnHillsExampleEvaluatesAtAboutTenMetres()
		{
			var b = GraphBuilder.New();
			try
			{
				ExampleGraphs.ScatterOnHills(b);
				var r = b.Graph.Evaluate();
				Assert.IsTrue(r.Ok, string.Join("; ", r.Errors));
				var bounds = r.Geometry.Bounds();
				Assert.Greater(r.Geometry.Mesh.FaceCount, 800, "ground, posts, slabs and rocks");
				Assert.Less(bounds.size.x, 11.5f);
				Assert.Less(bounds.size.z, 11.5f);
				Assert.Less(Mathf.Abs(bounds.min.y), 2f, "sits about y = 0");
			}
			finally
			{
				Object.DestroyImmediate(b.Graph);
			}
		}
	}
}
