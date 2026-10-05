using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace GeometryNodes.Editor
{
	public partial class GeometryNodesTests
	{
		/// Three 2 m square regions in a row along x, centres (-2,0,0), (0,0,0), (2,0,0), with "region" = index x 10
		private static GraphBuilder.NodeRef ThreeRegions(GraphBuilder b)
		{
			var grid = b.Node("Mesh/Grid").Set("Size X", 6f).Set("Size Y", 2f).Set("Vertices X", 4).Set("Vertices Y", 2);
			var index = b.Node("Input/Index");
			var id = b.Node("Utility/Math").Setting("Operation", "Multiply").Set("B", 10f).From(index, "Index", "A");
			return b.Node("Attribute/Store Named Attribute").Setting("Type", "Int").Setting("Domain", "Face").Set("Name", "region")
				.From(grid, "Mesh", "Geometry").From(id, "Value", "Value");
		}

		private static GraphBuilder.NodeRef StoreNamed(GraphBuilder b, GraphBuilder.NodeRef geometry, string port, string name, string type)
		{
			return b.Node("Attribute/Store Named Attribute").Setting("Type", type).Setting("Domain", "Face").Set("Name", name).From(geometry, port, "Geometry");
		}

		[Test]
		public void ForEachRegionPlacesACubeAtEachRegionCentre()
		{
			var inner = GraphBuilder.New("Region Body");
			var b = GraphBuilder.New();
			try
			{
				inner.Parameter("Centre", ValueKind.Vector, Vector3.zero).Parameter("Region ID", ValueKind.Int, 0);
				var cube = inner.Node("Mesh/Cube");
				var move = inner.Node("Geometry/Transform").From(cube, "Mesh", "Geometry").FromInput("Centre", "Translation");
				var rid = StoreNamed(inner, move, "Geometry", "rid", "Int").FromInput("Region ID", "Value");
				inner.Output(rid);

				var each = b.Node("Group/For Each Region").Set("Graph", inner.Graph).From(ThreeRegions(b), "Geometry", "Regions");
				b.Output(each);
				var r = b.Graph.Evaluate();
				Assert.IsTrue(r.Ok, string.Join("; ", r.Errors));
				var m = r.Geometry.Mesh;
				Assert.AreEqual(18, m.FaceCount, "three cubes");
				var rids = m.FaceAttrs.Get("rid").Ints();
				for (var k = 0; k < 3; k++)
				{
					var centre = Vector3.zero;
					for (var f = 0; f < 6; f++)
					{
						centre += m.FaceCentre(k * 6 + f) / 6f;
					}
					Assert.AreEqual(-2f + 2f * k, centre.x, 1e-4f);
					Assert.AreEqual(0f, centre.y, 1e-4f);
					Assert.AreEqual(0f, centre.z, 1e-4f);
					Assert.AreEqual(10 * k, rids[k * 6], "Region ID comes from the region attribute");
				}
			}
			finally
			{
				Object.DestroyImmediate(b.Graph);
				Object.DestroyImmediate(inner.Graph);
			}
		}

		[Test]
		public void ForEachRegionGivesTheFaceItsOutlineAreaAndASeedPerRegion()
		{
			var inner = GraphBuilder.New("Region Body");
			var b = GraphBuilder.New();
			try
			{
				inner.Parameter("Region", ValueKind.Geometry, null).Parameter("Area", ValueKind.Float, 0f).Parameter("Seed", ValueKind.Int, 0);
				var area = inner.Node("Attribute/Store Named Attribute").Setting("Type", "Float").Setting("Domain", "Face").Set("Name", "area")
					.FromInput("Region", "Geometry").FromInput("Area", "Value");
				var seed = StoreNamed(inner, area, "Geometry", "seed", "Int").FromInput("Seed", "Value");
				inner.Output(seed);

				b.Output(b.Node("Group/For Each Region").Set("Graph", inner.Graph).From(ThreeRegions(b), "Geometry", "Regions"));
				var r = b.Graph.Evaluate();
				Assert.IsTrue(r.Ok, string.Join("; ", r.Errors));
				var m = r.Geometry.Mesh;
				Assert.AreEqual(3, m.FaceCount);
				Assert.AreEqual(12, m.PointCount, "each region is its own face");
				CollectionAssert.AreEqual(new[] { 0, 10, 20 }, m.FaceAttrs.Get("region").Ints(), "the face keeps its attributes");
				foreach (var a in m.FaceAttrs.Get("area").Floats())
				{
					Assert.AreEqual(4f, a, 1e-4f);
				}
				var seeds = m.FaceAttrs.Get("seed").Ints();
				Assert.AreEqual(ForEachRegionNode.Seed(10), seeds[1]);
				Assert.AreNotEqual(seeds[0], seeds[1]);
				Assert.AreNotEqual(seeds[1], seeds[2]);

				var c = r.Geometry.Curves;
				Assert.AreEqual(3, c.SplineCount, "an outline per region");
				for (var s = 0; s < 3; s++)
				{
					Assert.IsTrue(c.Cyclic[s]);
					Assert.AreEqual(4, c.SplineSize[s]);
					Assert.AreEqual(8f, c.Length(s), 1e-4f, "a 2 m square");
				}

				CollectionAssert.AreEqual(new[] { 0, 10, 20 }, c.SplineAttrs.Get("region").Ints(), "the outline keeps the face's attributes");
			}
			finally
			{
				Object.DestroyImmediate(b.Graph);
				Object.DestroyImmediate(inner.Graph);
			}
		}

		[Test]
		public void ForEachRegionReportsTheRegionOfAFailingRun()
		{
			var inner = GraphBuilder.New("Broken Body");
			var b = GraphBuilder.New();
			try
			{
				var broken = inner.Graph.AddNode("Nope/Not A Node", Vector2.zero);
				inner.Graph.Link(broken.id, "Geometry", inner.OutputNode.Data.id, "Geometry");
				var each = b.Node("Group/For Each Region").Set("Graph", inner.Graph).From(ThreeRegions(b), "Geometry", "Regions");
				b.Output(each);
				var r = b.Graph.Evaluate();
				Assert.IsFalse(r.Ok);
				Assert.AreEqual(each.Data.id, r.Errors[0].NodeId, "the error is on the For Each Region node");
				StringAssert.Contains("Region 0", r.Errors[0].Message);
				StringAssert.Contains("Unknown node type", r.Errors[0].Message);
			}
			finally
			{
				Object.DestroyImmediate(b.Graph);
				Object.DestroyImmediate(inner.Graph);
			}
		}

		/// A body that moves its Geometry input up 1 m
		private static GraphBuilder LiftBody()
		{
			var inner = GraphBuilder.New("Lift");
			inner.Parameter("Geometry", ValueKind.Geometry, null);
			inner.Output(inner.Node("Geometry/Transform").Set("Translation", Vector3.up).FromInput("Geometry", "Geometry"));
			return inner;
		}

		[Test]
		public void RepeatFeedsEachRunIntoTheNext()
		{
			var inner = LiftBody();
			try
			{
				float CentreY(int iterations)
				{
					var b = GraphBuilder.New();
					try
					{
						var cube = b.Node("Mesh/Cube");
						b.Output(b.Node("Group/Repeat").Set("Iterations", iterations).Set("Graph", inner.Graph).From(cube, "Mesh", "Geometry"));
						var r = b.Graph.Evaluate();
						Assert.IsTrue(r.Ok, string.Join("; ", r.Errors));
						Assert.AreEqual(6, r.Geometry.Mesh.FaceCount);
						return r.Geometry.Bounds().center.y;
					}
					finally
					{
						Object.DestroyImmediate(b.Graph);
					}
				}

				Assert.AreEqual(4f, CentreY(4), 1e-4f);
				Assert.AreEqual(0f, CentreY(0), 1e-4f, "no iterations passes the geometry through");
				Assert.AreEqual(256f, CentreY(1000), 1e-3f, "iterations are clamped to 256");
			}
			finally
			{
				Object.DestroyImmediate(inner.Graph);
			}
		}

		[Test]
		public void RepeatPassesTheIterationAndTheBodysOtherInputs()
		{
			var inner = GraphBuilder.New("Add A Cube");
			var b = GraphBuilder.New();
			try
			{
				inner.Parameter("Geometry", ValueKind.Geometry, null).Parameter("Iteration", ValueKind.Int, 0).Parameter("Height", ValueKind.Float, 0f);
				var x = inner.Node("Utility/Math").Setting("Operation", "Multiply").Set("B", 2f).FromInput("Iteration", "A");
				var offset = inner.Node("Utility/Combine XYZ").From(x, "Value", "X").FromInput("Height", "Y");
				var cube = inner.Node("Geometry/Transform").From(inner.Node("Mesh/Cube"), "Mesh", "Geometry").From(offset, "Vector", "Translation");
				inner.Output(inner.Node("Geometry/Join Geometry").FromInput("Geometry", "Geometry 1").From(cube, "Geometry", "Geometry 2"));

				var repeat = b.Node("Group/Repeat").Set("Iterations", 3).Set("Graph", inner.Graph).Set("Height", 5f);
				b.Output(repeat);
				var node = NodeRegistry.Create(repeat.Data);
				CollectionAssert.AreEqual(new[] { "Geometry", "Iterations", "Graph", "Height" }, node.Inputs.Select(p => p.Name), "only the body's own inputs become ports");

				var r = b.Graph.Evaluate();
				Assert.IsTrue(r.Ok, string.Join("; ", r.Errors));
				Assert.AreEqual(18, r.Geometry.Mesh.FaceCount, "a cube per iteration");
				var bounds = r.Geometry.Bounds();
				Assert.AreEqual(-0.5f, bounds.min.x, 1e-4f);
				Assert.AreEqual(4.5f, bounds.max.x, 1e-4f, "the last cube at x = 2 x iteration 2");
				Assert.AreEqual(5f, bounds.center.y, 1e-4f, "Height passed through to every run");
			}
			finally
			{
				Object.DestroyImmediate(b.Graph);
				Object.DestroyImmediate(inner.Graph);
			}
		}

		[Test]
		public void RepeatOfAGraphContainingItselfStopsWithAnError()
		{
			var inner = GraphBuilder.New("Itself");
			try
			{
				inner.Parameter("Geometry", ValueKind.Geometry, null);
				inner.Output(inner.Node("Group/Repeat").Set("Iterations", 1).Set("Graph", inner.Graph).FromInput("Geometry", "Geometry"));
				var r = inner.Graph.Evaluate();
				Assert.IsFalse(r.Ok);
				StringAssert.Contains("nested too deep", r.Errors[0].Message);
			}
			finally
			{
				Object.DestroyImmediate(inner.Graph);
			}
		}

		[Test]
		public void CollectionInfoMakesAnInstancePerObjectAndPicksByWeight()
		{
			var a = new Mesh { name = "A", vertices = new[] { Vector3.zero, Vector3.right, Vector3.forward }, triangles = new[] { 0, 1, 2 } };
			var c = new Mesh { name = "C", vertices = new[] { Vector3.zero, Vector3.up, Vector3.forward }, triangles = new[] { 0, 1, 2 } };
			var graphs = new List<GeometryGraph>();
			try
			{
				Dictionary<Mesh, int> Picks(float weightA, float weightC)
				{
					var b = GraphBuilder.New();
					graphs.Add(b.Graph);
					var points = b.Node("Mesh/Grid").Set("Vertices X", 20).Set("Vertices Y", 10);
					var coll = b.Node("Input/Collection Info").Setting("Count", "3").Set("Object 1", a).Set("Object 3", c)
						.Set("Weight 1", weightA).Set("Weight 3", weightC).Set("Seed", 4);
					var inst = b.Node("Point/Instance on Points").Set("Pick Instance", true).From(points, "Mesh", "Points")
						.From(coll, "Instances", "Instance").From(coll, "Pick", "Instance Index");
					b.Output(inst, "Instances");
					var r = b.Graph.Evaluate();
					Assert.IsTrue(r.Ok, string.Join("; ", r.Errors));
					var d = r.Geometry.Instances;
					Assert.AreEqual(200, d.Count);
					var counts = new Dictionary<Mesh, int> { [a] = 0, [c] = 0 };
					for (var i = 0; i < d.Count; i++)
					{
						counts[d.Refs[d.RefIndex[i]].Mesh]++;
					}
					return counts;
				}

				var one = GraphBuilder.New();
				graphs.Add(one.Graph);
				one.Output(one.Node("Input/Collection Info").Setting("Count", "3").Set("Object 1", a).Set("Object 3", c), "Instances");
				var r0 = one.Graph.Evaluate();
				Assert.IsTrue(r0.Ok, string.Join("; ", r0.Errors));
				Assert.AreEqual(2, r0.Geometry.Instances.Count, "the empty slot makes no instance");
				Assert.AreSame(a, r0.Geometry.Instances.Refs[r0.Geometry.Instances.RefIndex[0]].Mesh);
				Assert.AreSame(c, r0.Geometry.Instances.Refs[r0.Geometry.Instances.RefIndex[1]].Mesh);

				var never = Picks(1, 0);
				Assert.AreEqual(200, never[a], "weight 0 is never picked");
				var even = Picks(1, 1);
				Assert.That(even[a], Is.InRange(70, 130), "equal weights pick about evenly");
				var skewed = Picks(1, 3);
				Assert.That(skewed[c], Is.InRange(125, 175), "weight 3 against 1 picks about three quarters");
			}
			finally
			{
				foreach (var g in graphs)
				{
					Object.DestroyImmediate(g);
				}
				Object.DestroyImmediate(a);
				Object.DestroyImmediate(c);
			}
		}

		[Test]
		public void PointLightAtPointsFollowsATransform()
		{
			var r = Run(b =>
			{
				var line = b.Node("Curve/Curve Line").Set("Start", Vector3.zero).Set("End", new Vector3(4, 0, 0)).Set("Resolution", 5);
				var lights = b.Node("Geometry/Point Light").Setting("Mode", "At Points").Set("Position", new Vector3(0, 2, 0)).Set("Range", 6f)
					.From(line, "Curve", "Geometry");
				b.Output(b.Node("Geometry/Transform").Set("Translation", new Vector3(10, 0, 0)).Set("Scale", new Vector3(2, 2, 2)).From(lights, "Geometry", "Geometry"));
			});
			var list = r.Geometry.Lights;
			Assert.AreEqual(5, list.Count);
			for (var i = 0; i < 5; i++)
			{
				Assert.Less(Vector3.Distance(new Vector3(10 + 2 * i, 4, 0), list[i].Position), 1e-4f, "point i at x = i, lifted 2, then scaled 2 and moved 10");
				Assert.AreEqual(12f, list[i].Range, 1e-4f, "the range scales with the transform");
				Assert.AreEqual(PointLightNode.WarmWhite, list[i].Color);
				Assert.IsFalse(list[i].Shadows);
			}
		}

		/// Three lamp posts: a post with one light 3 m up, instanced on points at x = 0, 5, 10
		private static void LampPosts(GraphBuilder b, bool realise)
		{
			var post = b.Node("Mesh/Cylinder").Set("Radius", 0.1f).Set("Depth", 3f);
			var lamp = b.Node("Geometry/Point Light").Set("Position", new Vector3(0, 3, 0)).Set("Intensity", 2f).From(post, "Mesh", "Geometry");
			var line = b.Node("Curve/Curve Line").Set("Start", Vector3.zero).Set("End", new Vector3(10, 0, 0)).Set("Resolution", 3);
			var inst = b.Node("Point/Instance on Points").From(line, "Curve", "Points").From(lamp, "Geometry", "Instance");
			b.Output(realise ? b.Node("Point/Realize Instances").From(inst, "Instances", "Geometry") : inst, realise ? "Geometry" : "Instances");
		}

		[Test]
		public void PointLightsTravelWithInstancesAndAreBuiltAsLights()
		{
			var r = Run(b => LampPosts(b, false));
			var lights = r.Geometry.AllLights();
			Assert.AreEqual(3, lights.Count, "one light per lamp-post instance");
			for (var i = 0; i < 3; i++)
			{
				Assert.Less(Vector3.Distance(new Vector3(5 * i, 3, 0), lights[i].Position), 1e-4f);
			}

			var output = GeometryOutput.From(r);
			Assert.AreEqual(3, output.Lights.Count);
			var go = new GameObject("Lamp test");
			try
			{
				output.Build(go.transform, null);
				var built = go.GetComponentsInChildren<Light>();
				Assert.AreEqual(3, built.Length);
				for (var i = 0; i < 3; i++)
				{
					Assert.AreEqual(LightType.Point, built[i].type);
					Assert.AreEqual(2f, built[i].intensity, 1e-4f);
					Assert.AreEqual(10f, built[i].range, 1e-4f);
					Assert.AreEqual(LightShadows.None, built[i].shadows);
					Assert.Less(Vector3.Distance(new Vector3(5 * i, 3, 0), built[i].transform.localPosition), 1e-4f);
				}
			}
			finally
			{
				Object.DestroyImmediate(go);
			}
		}

		[Test]
		public void PointLightsSurviveRealizeInstances()
		{
			var r = Run(b => LampPosts(b, true));
			Assert.AreEqual(3, r.Geometry.Lights.Count, "Realize Instances must copy each part's Lights (RealizeInstancesNode.Realize)");
			Assert.AreEqual(3, GeometryOutput.From(r).Lights.Count);
		}

		[Test]
		public void TerracedLampsExampleStacksFourTiersRingedByEightLamps()
		{
			var b = GraphBuilder.New();
			try
			{
				ExampleGraphs.TerracedLamps(b);
				var r = b.Graph.Evaluate();
				Assert.IsTrue(r.Ok, string.Join("; ", r.Errors));
				Assert.AreEqual(4 * 6 + 4 * 4 * 6, r.Geometry.Mesh.FaceCount, "four tiers, each with four planting boxes");
				var tower = r.Geometry.Mesh;
				var top = float.MinValue;
				var bottom = float.MaxValue;
				foreach (var p in tower.Positions)
				{
					top = Mathf.Max(top, p.y);
					bottom = Mathf.Min(bottom, p.y);
				}

				Assert.AreEqual(0f, bottom, 1e-4f, "sits on y = 0");
				Assert.AreEqual(4.8f + 0.35f, top, 1e-4f, "four 1.2 m tiers and the top planting boxes");
				var lights = r.Geometry.AllLights();
				Assert.AreEqual(8, lights.Count);
				foreach (var l in lights)
				{
					Assert.AreEqual(2.85f, l.Position.y, 1e-4f);
					Assert.AreEqual(5.5f, new Vector2(l.Position.x, l.Position.z).magnitude, 1e-3f);
				}
			}
			finally
			{
				foreach (var n in b.Graph.nodes)
				{
					if (n.GetDefault("Graph")?.obj is GeometryGraph inner)
					{
						Object.DestroyImmediate(inner);
					}
				}

				Object.DestroyImmediate(b.Graph);
			}
		}
	}
}
