using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using NUnit.Framework;
using UnityEngine;

namespace GeometryNodes.Editor
{
	/// EditMode tests of the evaluator, fields and the mesh algorithms (Window &gt; General &gt; Test Runner, EditMode)
	public partial class GeometryNodesTests
	{
		/// Test classes a game adds (its editor code calls AddSuite when the editor loads: HeliopauseNodesTests), run
		/// after these by RunAll
		private static readonly List<System.Type> Suites = new();

		public static void AddSuite(System.Type suite)
		{
			if (!Suites.Contains(suite))
			{
				Suites.Add(suite);
			}
		}

		/// Runs every test here, then every added suite's, by reflection and returns a report (for the CLI:
		/// tools/geonodes-tests.sh), so the suites can run from an eval without the Test Runner window. Only the tests
		/// whose names contain any of the filter's parts run ("Way|Terrace"; empty: all), so agents sharing the editor
		/// run only what their change touches (tools/geonodes-tests.sh "filter").
		public static string RunAll(string filter = "")
		{
			var report = new System.Text.StringBuilder();
			var passed = 0;
			var failed = 0;
			var wanted = (filter ?? "").Split('|').Select(f => f.Trim()).Where(f => f.Length > 0).ToArray();
			foreach (var type in new[] { typeof(GeometryNodesTests) }.Concat(Suites))
			{
				var suite = System.Activator.CreateInstance(type);
				foreach (var m in type.GetMethods())
				{
					if (m.GetCustomAttributes(typeof(TestAttribute), false).Length == 0)
					{
						continue;
					}
					if (wanted.Length > 0 && !wanted.Any(w => m.Name.IndexOf(w, System.StringComparison.OrdinalIgnoreCase) >= 0))
					{
						continue;
					}
					try
					{
						m.Invoke(suite, null);
						passed++;
						report.AppendLine("pass " + m.Name);
					}
					catch (System.Exception e)
					{
						failed++;
						var inner = e.InnerException ?? e;
						report.AppendLine("FAIL " + m.Name + ": " + inner.Message.Replace('\r', ' ').Replace('\n', ' '));
					}
				}
			}

			report.AppendLine($"{passed} passed, {failed} failed");
			return report.ToString();
		}

		public static GraphResult Run(System.Action<GraphBuilder> build, Dictionary<string, object> parameters = null)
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
				// The result doesn't need the graph; left alive, test graphs pile up and slow the editor
				GeometryGraph.Free(b.Graph);
			}
		}

		[Test]
		public void CubeHasSixFacesAndOutwardNormals()
		{
			var r = Run(b => b.Output(b.Node("Mesh/Cube").Set("Size", new Vector3(2, 2, 2)), "Mesh"));
			var m = r.Geometry.Mesh;
			Assert.AreEqual(8, m.PointCount);
			Assert.AreEqual(6, m.FaceCount);
			for (var f = 0; f < 6; f++)
			{
				Assert.Greater(Vector3.Dot(m.FaceNormal(f), m.FaceCentre(f)), 0, "face " + f + " points in");
			}
		}

		[Test]
		public void PrimitivesFaceOutward()
		{
			foreach (var type in new[] { "Mesh/Cylinder", "Mesh/Cone", "Mesh/UV Sphere", "Mesh/Ico Sphere" })
			{
				var r = Run(b => b.Output(b.Node(type), "Mesh"));
				var m = r.Geometry.Mesh;
				Assert.Greater(m.FaceCount, 0, type);
				for (var f = 0; f < m.FaceCount; f++)
				{
					var c = m.FaceCentre(f);
					Assert.GreaterOrEqual(Vector3.Dot(m.FaceNormal(f), c), -1e-4f, $"{type} face {f} points in");
				}
			}
		}

		[Test]
		public void ParametersReachGroupInput()
		{
			var r = Run(b =>
			{
				b.Parameter("Size", ValueKind.Vector, Vector3.one);
				b.Output(b.Node("Mesh/Cube").FromInput("Size", "Size"), "Mesh");
			}, new Dictionary<string, object> { ["Size"] = new Vector3(4, 2, 1) });
			var bounds = r.Geometry.Bounds();
			Assert.AreEqual(new Vector3(4, 2, 1), bounds.size);
		}

		[Test]
		public void SetPositionWithFieldMovesOnlySelectedPoints()
		{
			var r = Run(b =>
			{
				var grid = b.Node("Mesh/Grid").Set("Size X", 2f).Set("Size Y", 2f).Set("Vertices X", 3).Set("Vertices Y", 3);
				var pos = b.Node("Input/Position");
				var xyz = b.Node("Utility/Separate XYZ").From(pos, "Position", "Vector");
				var right = b.Node("Utility/Compare").Setting("Operation", "Greater Than").Set("B", 0.5f).From(xyz, "X", "A");
				var move = b.Node("Geometry/Set Position").Set("Offset", Vector3.up).From(grid, "Mesh", "Geometry").From(right, "Result", "Selection");
				b.Output(move);
			});
			var m = r.Geometry.Mesh;
			var lifted = 0;
			foreach (var p in m.Positions)
			{
				if (p.y > 0.5f)
				{
					lifted++;
				}
			}
			Assert.AreEqual(3, lifted);
		}

		[Test]
		public void ExtrudeRegionAddsRimOnly()
		{
			var r = Run(b =>
			{
				var grid = b.Node("Mesh/Grid").Set("Vertices X", 3).Set("Vertices Y", 3);
				var ex = b.Node("Mesh/Extrude Faces").Set("Offset Scale", 1f).From(grid, "Mesh", "Mesh");
				b.Output(ex, "Mesh");
			});
			// 4 top faces plus 8 rim faces; interior points don't get doubled walls
			Assert.AreEqual(12, r.Geometry.Mesh.FaceCount);
			Assert.AreEqual(18, r.Geometry.Mesh.PointCount);
		}

		[Test]
		public void ExtrudeIndividualAddsWallsPerFace()
		{
			var r = Run(b =>
			{
				var grid = b.Node("Mesh/Grid").Set("Vertices X", 3).Set("Vertices Y", 3);
				var ex = b.Node("Mesh/Extrude Faces").Setting("Individual", true).Set("Offset Scale", 1f).From(grid, "Mesh", "Mesh");
				b.Output(ex, "Mesh");
			});
			Assert.AreEqual(4 + 16, r.Geometry.Mesh.FaceCount);
		}

		[Test]
		public void SubdivideQuadruplesQuads()
		{
			var r = Run(b => b.Output(b.Node("Mesh/Subdivide Mesh").Set("Level", 2).From(b.Node("Mesh/Cube"), "Mesh", "Mesh"), "Mesh"));
			Assert.AreEqual(6 * 16, r.Geometry.Mesh.FaceCount);
		}

		[Test]
		public void MergeByDistanceWeldsJoinedCubes()
		{
			var r = Run(b =>
			{
				var a = b.Node("Mesh/Cube");
				var c = b.Node("Geometry/Transform").Set("Translation", new Vector3(1, 0, 0)).From(b.Node("Mesh/Cube"), "Mesh", "Geometry");
				var join = b.Node("Geometry/Join Geometry").From(a, "Mesh", "Geometry 1").From(c, "Geometry", "Geometry 2");
				b.Output(b.Node("Geometry/Merge by Distance").Set("Distance", 0.01f).From(join, "Geometry", "Geometry"));
			});
			Assert.AreEqual(12, r.Geometry.Mesh.PointCount);
		}

		[Test]
		public void DistributeAndInstanceIsDeterministic()
		{
			GraphResult Once() => Run(b =>
			{
				var grid = b.Node("Mesh/Grid").Set("Size X", 10f).Set("Size Y", 10f);
				var pts = b.Node("Point/Distribute Points on Faces").Set("Density", 2f).Set("Seed", 3).From(grid, "Mesh", "Mesh");
				var inst = b.Node("Point/Instance on Points").From(pts, "Points", "Points").From(b.Node("Mesh/Cube"), "Mesh", "Instance");
				b.Output(b.Node("Point/Realize Instances").From(inst, "Instances", "Geometry"));
			});
			var a = Once();
			var c = Once();
			Assert.Greater(a.Geometry.Mesh.FaceCount, 6 * 100);
			Assert.AreEqual(a.Geometry.Mesh.PointCount, c.Geometry.Mesh.PointCount);
			for (var i = 0; i < a.Geometry.Mesh.PointCount; i += 97)
			{
				Assert.AreEqual(a.Geometry.Mesh.Positions[i], c.Geometry.Mesh.Positions[i]);
			}
		}

		[Test]
		public void PoissonKeepsMinimumDistance()
		{
			var r = Run(b =>
			{
				var grid = b.Node("Mesh/Grid").Set("Size X", 10f).Set("Size Y", 10f);
				b.Output(b.Node("Point/Distribute Points on Faces").Setting("Mode", "Poisson Disk").Set("Distance Min", 1f).Set("Density Max", 20f).From(grid, "Mesh", "Mesh"), "Points");
			});
			var p = r.Geometry.Points.Positions;
			Assert.Greater(p.Count, 30);
			for (var i = 0; i < p.Count; i++)
			{
				for (var j = i + 1; j < p.Count; j++)
			{
				Assert.Greater(Vector3.Distance(p[i], p[j]), 1f - 1e-4f);
			}
			}
		}

		[Test]
		public void CurveToMeshSweepsProfile()
		{
			var r = Run(b =>
			{
				var line = b.Node("Curve/Curve Line").Set("End", new Vector3(0, 0, 4)).Set("Resolution", 5);
				var profile = b.Node("Curve/Curve Circle").Setting("Plane", "XY").Set("Resolution", 6);
				b.Output(b.Node("Curve/Curve to Mesh").Set("Fill Caps", true).From(line, "Curve", "Curve").From(profile, "Curve", "Profile Curve"), "Mesh");
			});
			Assert.AreEqual(4 * 6 + 2, r.Geometry.Mesh.FaceCount);
		}

		[Test]
		public void CurveToMeshFacesOutWhicheverWayTheProfileRuns()
		{
			// A Curve Circle runs anticlockwise and used to sweep an inside-out tube (Majeric saw it on the ship's
			// struts); a clockwise outline was fine. Both must face out: a positive signed volume, caps included
			foreach (var profileType in new[] { "circle", "clockwise", "anticlockwise" })
			{
				var r = Run(b =>
				{
					var line = b.Node("Curve/Curve Line").Set("Start", new Vector3(1, 2, 3)).Set("End", new Vector3(2, 5, 1));
					var profile = profileType == "circle" ? b.Node("Curve/Curve Circle").Setting("Plane", "XY").Set("Resolution", 6)
						: b.Node("Curve/Curve From Points").Setting("Cyclic", true).Set("Points", profileType == "clockwise" ? "-1,-1; -1,1; 1,1; 1,-1" : "-1,-1; 1,-1; 1,1; -1,1");
					b.Output(b.Node("Curve/Curve to Mesh").Set("Fill Caps", true).From(line, "Curve", "Curve").From(profile, "Curve", "Profile Curve"), "Mesh");
				});
				var m = r.Geometry.Mesh;
				var volume = 0f;
				for (var f = 0; f < m.FaceCount; f++)
				{
					var a = m.Positions[m.Corner(f, 0)];
					for (var i = 1; i + 1 < m.FaceSize[f]; i++)
					{
						volume += Vector3.Dot(a, Vector3.Cross(m.Positions[m.Corner(f, i)], m.Positions[m.Corner(f, i + 1)])) / 6f;
					}
				}

				Assert.Greater(volume, 0.1f, profileType + " profile");
			}
		}

		[Test]
		public void NodeGroupEvaluatesInnerGraph()
		{
			var inner = GraphBuilder.New("Inner");
			inner.Parameter("Size", ValueKind.Float, 1f);
			var size = inner.Node("Utility/Combine XYZ").FromInput("Size", "X").FromInput("Size", "Y").FromInput("Size", "Z");
			inner.Output(inner.Node("Mesh/Cube").From(size, "Vector", "Size"), "Mesh");
			var r = Run(b =>
			{
				var group = b.Node(NodeGroupNode.Path).Set("Graph", inner.Graph);
				// Configure runs when the node is created for evaluation, so the port exists by then
				group.Data.EnsureDefault("Size", ValueKind.Float, 3f);
				b.Output(group);
			});
			Assert.AreEqual(3f, r.Geometry.Bounds().size.x, 1e-4f);
		}

		[Test]
		public void CycleIsReportedNotHung()
		{
			var b = GraphBuilder.New();
			var t1 = b.Node("Geometry/Transform");
			var t2 = b.Node("Geometry/Transform").From(t1, "Geometry", "Geometry");
			b.Link(t2, "Geometry", t1, "Geometry");
			b.Output(t2);
			var r = b.Graph.Evaluate();
			Assert.IsFalse(r.Ok);
		}

		[Test]
		public void ExamplesEvaluateCleanly()
		{
			foreach (var (name, build) in GeometryNodesExamples.All)
			{
				var r = Run(build);
				var o = GeometryOutput.From(r);
				Assert.Greater(o.Vertices, 0, name);
				UnityEngine.Debug.Log($"{name}: {o.Vertices} vertices, {o.Triangles} triangles, {r.Milliseconds:0.0} ms");
			}
		}

		[Test]
		public void OutputMeshesSplitByMaterialAndAreFlat()
		{
			var r = Run(b =>
			{
				var cube = b.Node("Mesh/Cube");
				var idx = b.Node("Input/Index");
				var odd = b.Node("Utility/Math").Setting("Operation", "Modulo").Set("B", 2f).From(idx, "Index", "A");
				b.Output(b.Node("Mesh/Set Material").From(cube, "Mesh", "Geometry").From(odd, "Value", "Material Index"));
			});
			var o = GeometryOutput.From(r);
			Assert.AreEqual(2, o.Meshes.Count);
			Assert.AreEqual(12, o.Meshes[0].Mesh.vertexCount);
		}

		[Test]
		public void PerformanceOnATypicalMesh()
		{
			// A subdivided sphere moved by noise then scattered over: the kind of thing a landmark graph does
			var watch = Stopwatch.StartNew();
			var r = Run(b =>
			{
				var sphere = b.Node("Mesh/Ico Sphere").Set("Subdivisions", 5); // 20480 faces
				var noise = b.Node("Input/Noise Texture").Set("Scale", 2f);
				var normal = b.Node("Input/Normal");
				var push = b.Node("Utility/Vector Math").Setting("Operation", "Scale").From(normal, "Normal", "A").From(noise, "Fac", "Scale");
				var bumpy = b.Node("Geometry/Set Position").From(sphere, "Mesh", "Geometry").From(push, "Vector", "Offset");
				var col = b.Node("Mesh/Set Color").From(bumpy, "Geometry", "Geometry").From(noise, "Color", "Color");
				b.Output(col);
			});
			var o = GeometryOutput.From(r);
			watch.Stop();
			UnityEngine.Debug.Log($"Performance: {o.Vertices} vertices in {r.Milliseconds:0.0} ms evaluate, {watch.ElapsedMilliseconds} ms with mesh building");
			Assert.Less(watch.ElapsedMilliseconds, 2000);
		}
	}
}
