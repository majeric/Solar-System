using System.Diagnostics;
using NUnit.Framework;
using UnityEngine;

namespace GeometryNodes.Editor
{
	/// Tests of the modelling nodes: Boolean (Union, Difference, Intersect) and Bevel
	public partial class GeometryNodesTests
	{
		/// Signed volume from the fan triangles each face renders as (positive when the faces point out)
		public static double ModellingVolume(MeshData m)
		{
			var v = 0.0;
			for (var f = 0; f < m.FaceCount; f++)
			{
				var a = m.Positions[m.Corner(f, 0)];
				for (var i = 1; i + 1 < m.FaceSize[f]; i++)
				{
					v += Vector3.Dot(a, Vector3.Cross(m.Positions[m.Corner(f, i)], m.Positions[m.Corner(f, i + 1)])) / 6.0;
				}
			}

			return v;
		}

		/// Every edge shared by exactly two faces
		public static void ModellingAssertClosed(MeshData m)
		{
			foreach (var kv in m.Edges())
			{
				Assert.AreEqual(2, kv.Value.Count, $"edge {m.Positions[kv.Key.Item1]}-{m.Positions[kv.Key.Item2]} has {kv.Value.Count} faces");
			}
		}

		public static GraphBuilder.NodeRef ModellingBox(GraphBuilder b, Vector3 size, Vector3 at, Color colour)
		{
			var cube = b.Node("Mesh/Cube").Set("Size", size);
			var moved = b.Node("Geometry/Transform").Set("Translation", at).From(cube, "Mesh", "Geometry");
			return b.Node("Mesh/Set Color").Set("Color", colour).From(moved, "Geometry", "Geometry");
		}

		/// Evaluates Boolean(operation) of the geometry the two functions build and returns the mesh
		private static MeshData ModellingBoolean(string operation, System.Func<GraphBuilder, GraphBuilder.NodeRef> a, System.Func<GraphBuilder, GraphBuilder.NodeRef> b)
		{
			var builder = GraphBuilder.New();
			try
			{
				var op = builder.Node("Mesh/Boolean").Setting("Operation", operation).From(a(builder), "Geometry", "Mesh A").From(b(builder), "Geometry", "Mesh B");
				builder.Output(op, "Mesh");
				var r = builder.Graph.Evaluate();
				Assert.IsTrue(r.Ok, string.Join("; ", r.Errors));
				return r.Geometry.Mesh;
			}
			finally
			{
				Object.DestroyImmediate(builder.Graph);
			}
		}

		private static MeshData ModellingBevel(float width, int segments, Color colour)
		{
			var builder = GraphBuilder.New();
			try
			{
				var cube = ModellingBox(builder, new Vector3(2, 2, 2), Vector3.zero, colour);
				builder.Output(builder.Node("Mesh/Bevel").Set("Width", width).Set("Segments", segments).From(cube, "Geometry", "Mesh"), "Mesh");
				var r = builder.Graph.Evaluate();
				Assert.IsTrue(r.Ok, string.Join("; ", r.Errors));
				return r.Geometry.Mesh;
			}
			finally
			{
				Object.DestroyImmediate(builder.Graph);
			}
		}

		[Test]
		public void BooleanUnionOfOffsetCubesIsOneClosedSolid()
		{
			var m = ModellingBoolean("Union", g => ModellingBox(g, Vector3.one, Vector3.zero, Color.red), g => ModellingBox(g, Vector3.one, new Vector3(0.5f, 0, 0), Color.blue));
			Assert.AreEqual(1.5, ModellingVolume(m), 1e-4);
			ModellingAssertClosed(m);
			var bounds = new Bounds(m.Positions[0], Vector3.zero);
			foreach (var p in m.Positions)
			{
				bounds.Encapsulate(p);
			}

			Assert.AreEqual(0, (bounds.min - new Vector3(-0.5f, -0.5f, -0.5f)).magnitude, 1e-5f);
			Assert.AreEqual(0, (bounds.max - new Vector3(1, 0.5f, 0.5f)).magnitude, 1e-5f);
			for (var f = 0; f < m.FaceCount; f++)
			{
				// Nothing left where the cubes overlap (x 0..0.5), only on the outer surface
				var c = m.FaceCentre(f);
				var inside = c.x > 0.001f && c.x < 0.499f && Mathf.Abs(c.y) < 0.499f && Mathf.Abs(c.z) < 0.499f;
				Assert.IsFalse(inside, "face " + f + " at " + c + " is inside the other cube");
			}

			// The pieces of each original face are merged back: the two ends, and four sides shared by both cubes
			Assert.AreEqual(10, m.FaceCount);
		}

		[Test]
		public void BooleanUnionOfSideBySideSlabsLeavesOneDeck()
		{
			// Two deck slabs at the same height overlapping by half a metre: their tops must not overlap (z-fighting)
			var m = ModellingBoolean("Union",
				g => ModellingBox(g, new Vector3(2, 0.3f, 1), new Vector3(1, 0.15f, 0.5f), Color.white),
				g => ModellingBox(g, new Vector3(2, 0.3f, 1), new Vector3(2.5f, 0.15f, 0.5f), Color.white));
			var top = 0f;
			for (var f = 0; f < m.FaceCount; f++)
			{
				if (m.FaceNormal(f).y > 0.99f)
				{
					top += m.FaceArea(f);
				}
			}

			Assert.AreEqual(3.5f, top, 1e-4f, "the top faces add up to the union's area, so none overlap");
			Assert.AreEqual(3.5 * 0.3, ModellingVolume(m), 1e-4);
			ModellingAssertClosed(m);
		}

		[Test]
		public void BooleanUnionMergesEveryPartOfAJoinedMeshB()
		{
			// A walkway met by two others: Mesh B is a Join of two boxes, and both merge into A
			var m = ModellingBoolean("Union", g => ModellingBox(g, Vector3.one, Vector3.zero, Color.white), g =>
			{
				var b1 = ModellingBox(g, Vector3.one, new Vector3(0.5f, 0, 0), Color.white);
				var b2 = ModellingBox(g, Vector3.one, new Vector3(-0.5f, 0.5f, 0), Color.white);
				return g.Node("Geometry/Join Geometry").From(b1, "Geometry", "Geometry 1").From(b2, "Geometry", "Geometry 2");
			});
			// 1.5 for the first two, plus 1 for the third less its quarter overlap with them
			Assert.AreEqual(2.25, ModellingVolume(m), 1e-4);
			ModellingAssertClosed(m);
		}

		[Test]
		public void BooleanDifferenceCutsAWindowAndKeepsTheColours()
		{
			var m = ModellingBoolean("Difference", g => ModellingBox(g, new Vector3(2, 2, 2), Vector3.zero, Color.red), g => ModellingBox(g, new Vector3(0.6f, 0.6f, 3), Vector3.zero, Color.blue));
			Assert.AreEqual(8 - 0.36 * 2, ModellingVolume(m), 1e-4);
			ModellingAssertClosed(m);
			var colours = m.FaceAttrs.Get("color").Colors();
			var outer = 0;
			var reveals = 0;
			for (var f = 0; f < m.FaceCount; f++)
			{
				var c = m.FaceCentre(f);
				var onOutside = Mathf.Abs(Mathf.Abs(c.x) - 1) < 1e-4f || Mathf.Abs(Mathf.Abs(c.y) - 1) < 1e-4f || Mathf.Abs(Mathf.Abs(c.z) - 1) < 1e-4f;
				if (onOutside)
				{
					outer++;
					Assert.AreEqual(Color.red, colours[f], "outside face " + f + " at " + c);
				}
				else
				{
					reveals++;
					Assert.AreEqual(Color.blue, colours[f], "the hole's walls come from the cutter");
					Assert.Less(Vector3.Dot(m.FaceNormal(f), new Vector3(c.x, c.y, 0)), 0, "the hole's walls face into the hole");
				}
			}

			Assert.AreEqual(4, reveals);
			Assert.GreaterOrEqual(outer, 6);
		}

		[Test]
		public void BooleanIntersectOfOffsetCubesIsTheOverlap()
		{
			var m = ModellingBoolean("Intersect", g => ModellingBox(g, Vector3.one, Vector3.zero, Color.red), g => ModellingBox(g, Vector3.one, new Vector3(0.5f, 0, 0), Color.blue));
			Assert.AreEqual(0.5, ModellingVolume(m), 1e-4);
			ModellingAssertClosed(m);
			Assert.AreEqual(6, m.FaceCount);
			foreach (var p in m.Positions)
			{
				Assert.That(p.x, Is.InRange(-1e-4f, 0.5f + 1e-4f));
			}
		}

		[Test]
		public void BooleanUnionOfTwoSpheresIsQuick()
		{
			// Two 512-face UV spheres (32 x 16) overlapping. Outside Unity two 320-face ico spheres took 70 ms.
			GraphBuilder.NodeRef Sphere(GraphBuilder g, Vector3 at)
			{
				var s = g.Node("Mesh/UV Sphere").Set("Segments", 32).Set("Rings", 16).Set("Radius", 1f);
				return g.Node("Geometry/Transform").Set("Translation", at).From(s, "Mesh", "Geometry");
			}

			var watch = Stopwatch.StartNew();
			var m = ModellingBoolean("Union", g => Sphere(g, Vector3.zero), g => Sphere(g, new Vector3(0.7f, 0.2f, 0.1f)));
			watch.Stop();
			Assert.Less(watch.ElapsedMilliseconds, 3000, "union of two 512-face spheres");
			var one = 4 / 3.0 * Mathf.PI;
			var v = ModellingVolume(m);
			Assert.Greater(v, one * 1.2, "more than one sphere");
			Assert.Less(v, one * 2 * 0.9, "less than two apart, as they overlap");
			UnityEngine.Debug.Log($"Boolean union of two 512-face spheres: {watch.ElapsedMilliseconds} ms, {m.FaceCount} faces");
		}

		[Test]
		public void BevelChamfersACube()
		{
			var m = ModellingBevel(0.2f, 1, Color.red);
			const double w = 0.2;
			Assert.AreEqual(6 + 12 + 8, m.FaceCount);
			// Twelve edge prisms of w x w / 2 across, and eight corners each 5/6 of a w cube
			Assert.AreEqual(8 - 12 * w * w + 16.0 / 3 * w * w * w, ModellingVolume(m), 1e-4);
			ModellingAssertClosed(m);
			foreach (var p in m.Positions)
			{
				Assert.LessOrEqual(Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.y), Mathf.Abs(p.z)), 1 + 1e-5f);
			}

			foreach (var c in m.FaceAttrs.Get("color").Colors())
			{
				Assert.AreEqual(Color.red, c, "chamfer faces take a neighbour's colour");
			}

			var triangles = 0;
			for (var f = 0; f < m.FaceCount; f++)
			{
				if (m.FaceSize[f] == 3)
				{
					triangles++;
				}
			}

			Assert.AreEqual(8, triangles, "one corner triangle per cube corner");
		}

		[Test]
		public void BevelClampsTheWidthAndRoundsWithSegments()
		{
			// Too wide: clamped at half the edge, where the chamfers meet and the cube becomes a cuboctahedron
			var clamped = ModellingBevel(5, 1, Color.white);
			Assert.AreEqual(8 - 12 + 16 / 3.0, ModellingVolume(clamped), 1e-4);

			// Three segments: a rounded edge lies between the flat chamfer and the true round
			var m = ModellingBevel(0.2f, 3, Color.white);
			ModellingAssertClosed(m);
			const double w = 0.2;
			var chamfer = 8 - 12 * w * w + 16.0 / 3 * w * w * w;
			var trueRound = 8 - 12 * (w * w - Mathf.PI * w * w / 4) * (2 - 2 * w) - 8 * (w * w * w - Mathf.PI * w * w * w / 6);
			var v = ModellingVolume(m);
			Assert.Greater(v, chamfer);
			Assert.Less(v, trueRound);
			Assert.AreEqual(6 + 12 * 3 + 8 * 9, m.FaceCount, "six faces, three strips per edge, a fan of nine per corner");
		}
	}
}
