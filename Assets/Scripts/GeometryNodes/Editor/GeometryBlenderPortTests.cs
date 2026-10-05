using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;

namespace GeometryNodes.Editor
{
	/// The nodes and engine fixes that porting a Blender scene called for (Subdivision Surface, Extrude Edges, Mesh From
	/// Text, Value List, Curve Tangent, Radius, Duplicate Elements, Split to Instances, Color Ramp, Cylinder's side
	/// segments, Realize carrying instance attributes, colours kept through joins, attributes to UV channels)
	public partial class GeometryNodesTests
	{
		/// Catmull-Clark on a cube: 26 points and 24 quads after one level, four times the faces each level after,
		/// closed, and rounder each time (the spread of the points' distances from the centre shrinks)
		[Test]
		public void SubdivisionSurfaceRoundsACube()
		{
			var spread = float.MaxValue;
			for (var level = 1; level <= 3; level++)
			{
				var lv = level;
				var m = Run(b => b.Output(b.Node("Mesh/Subdivision Surface").From(b.Node("Mesh/Cube").Set("Size", Vector3.one * 2), "Mesh", "Mesh").Set("Level", lv), "Mesh")).Geometry.Mesh;
				Assert.AreEqual(6 * (int)Mathf.Pow(4, level), m.FaceCount, "faces at level " + level);
				if (level == 1)
				{
					Assert.AreEqual(26, m.PointCount, "points at level 1");
				}

				Assert.IsTrue(m.Edges().Values.All(f => f.Count == 2), "closed at level " + level);
				var radii = m.Positions.Select(p => p.magnitude).ToArray();
				var s = radii.Max() - radii.Min();
				Assert.Less(s, spread, "rounder at level " + level);
				Assert.Less(radii.Max(), 1.0001f * Mathf.Sqrt(3), "inside the cage");
				spread = s;
			}

			Assert.Less(spread, 0.05f, "nearly a sphere by level 3");
		}

		/// An open grid's rim is smoothed along itself (Blender's "All"), so a flat grid stays flat and keeps its face
		/// attributes
		[Test]
		public void SubdivisionSurfaceKeepsAFlatGridFlatWithItsColours()
		{
			var m = Run(b =>
			{
				var grid = b.Node("Mesh/Grid").Set("Size X", 4f).Set("Size Y", 4f).Set("Vertices X", 5).Set("Vertices Y", 5);
				var red = b.Node("Mesh/Set Color").From(grid, "Mesh", "Geometry").Set("Color", Color.red);
				b.Output(b.Node("Mesh/Subdivision Surface").From(red, "Geometry", "Mesh").Set("Level", 2), "Mesh");
			}).Geometry.Mesh;
			Assert.AreEqual(16 * 16, m.FaceCount);
			Assert.IsTrue(m.Positions.All(p => Mathf.Abs(p.y) < 1e-5f), "flat");
			Assert.IsTrue(m.FaceAttrs.Get("color").Colors().All(c => c == Color.red), "colours carried");
		}

		/// Extrude Edges with Boundary Only hangs walls under a grid's rim down to y = -3, facing outwards, and marks
		/// the walls (Side) and their bottom points (Top)
		[Test]
		public void ExtrudeEdgesHangsWallsUnderAGridsRim()
		{
			var r = Run(b =>
			{
				var grid = b.Node("Mesh/Grid").Set("Size X", 4f).Set("Size Y", 4f).Set("Vertices X", 5).Set("Vertices Y", 5);
				var walls = b.Node("Mesh/Extrude Edges").From(grid, "Mesh", "Mesh").Set("Offset", new Vector3(0, -1, 0)).Set("Offset Scale", 3f);
				var sides = b.Node("Geometry/Separate Geometry").Setting("Domain", "Face").From(walls, "Mesh", "Geometry").From(walls, "Side", "Selection");
				b.Output(sides, "Selection");
			});
			var m = r.Geometry.Mesh;
			Assert.AreEqual(16, m.FaceCount, "one wall per rim edge");
			Assert.AreEqual(-3, m.Positions.Min(p => p.y), 1e-5f, "down 3 m");
			for (var f = 0; f < m.FaceCount; f++)
			{
				var c = m.FaceCentre(f);
				Assert.Greater(Vector3.Dot(m.FaceNormal(f), new Vector3(c.x, 0, c.z)), 0, "wall " + f + " faces out");
				Assert.AreEqual(-1.5f, c.y, 1e-4f, "wall " + f + " hangs from the rim");
			}
		}

		/// Mesh From Text reads what Format writes, skipping faces naming missing points
		[Test]
		public void MeshFromTextRoundTrips()
		{
			var points = new[] { new Vector3(0, 0, 0), new Vector3(0, 0, 1.5f), new Vector3(1, 0.25f, 1), new Vector3(1, 0, 0) };
			var faces = new[] { new[] { 0, 1, 2, 3 }, new[] { 0, 2, 3 } };
			var (p, f) = MeshFromTextNode.Format(points, faces);
			var m = Run(b => b.Output(b.Node("Mesh/Mesh From Text").Set("Points", p).Set("Faces", f + "; 0 1 9"), "Mesh")).Geometry.Mesh;
			Assert.AreEqual(4, m.PointCount);
			Assert.AreEqual(2, m.FaceCount, "the face naming point 9 is skipped");
			for (var i = 0; i < 4; i++)
			{
				Assert.AreEqual(points[i], m.Positions[i]);
			}

			Assert.AreEqual(3, m.FaceSize[1]);
			Assert.AreEqual(2, m.Corner(1, 1));
		}

		/// Value List gives each element its number by index, Default past the end
		[Test]
		public void ValueListGivesEachElementItsNumber()
		{
			var m = Run(b =>
			{
				var grid = b.Node("Mesh/Grid").Set("Vertices X", 3).Set("Vertices Y", 3);
				var list = b.Node("Input/Value List").Set("Values", "0.5, 2;3 -1").Set("Default", 7f);
				b.Output(b.Node("Attribute/Store Named Attribute").Setting("Domain", "Face").From(grid, "Mesh", "Geometry").Set("Name", "v").From(list, "Value", "Value"));
			}).Geometry.Mesh;
			Assert.AreEqual(new[] { 0.5f, 2, 3, -1 }, m.FaceAttrs.Get("v").Floats());
			Assert.AreEqual(new List<float> { 1, 2, 7 }, ValueListNode.Parse("1 x 2 7"));
		}

		/// Each face's colour as the output draws it: corner (its first), else face, else its first point's
		private static Color[] FaceColours(MeshData m)
		{
			var corner = m.CornerAttrs.Get("color")?.Colors();
			var face = m.FaceAttrs.Get("color")?.Colors();
			var point = m.PointAttrs.Get("color")?.Colors();
			var r = new Color[m.FaceCount];
			for (var f = 0; f < r.Length; f++)
			{
				r[f] = corner != null ? corner[m.FaceStart[f]] : face != null ? face[f] : point != null ? point[m.Corner(f, 0)] : Color.white;
			}

			return r;
		}

		[Test]
		public void JoinKeepsColoursOnEveryDomain()
		{
			// A cube coloured by faces joined with one coloured by points: each keeps its colour (the points' used to turn white)
			var r = Run(b =>
			{
				var red = b.Node("Mesh/Set Color").Set("Color", Color.red).From(b.Node("Mesh/Cube"), "Mesh", "Geometry");
				var moved = b.Node("Geometry/Transform").Set("Translation", new Vector3(5, 0, 0)).From(b.Node("Mesh/Cube"), "Mesh", "Geometry");
				var blue = b.Node("Mesh/Set Color").Setting("Domain", "Point").Set("Color", Color.blue).From(moved, "Geometry", "Geometry");
				var both = b.Node("Geometry/Join Geometry").From(red, "Geometry", "Geometry 1").From(blue, "Geometry", "Geometry 2");
				var x = b.Node("Utility/Separate XYZ").From(b.Node("Input/Position"), "Position", "Vector");
				var far = b.Node("Utility/Compare").Setting("Operation", "Greater Than").Set("B", 6f).From(x, "X", "A");
				// Painting faces after the join still shows
				b.Output(b.Node("Mesh/Set Color").Set("Color", Color.green).From(both, "Geometry", "Geometry").From(far, "Result", "Selection"));
			});
			var m = r.Geometry.Mesh;
			var colours = FaceColours(m);
			for (var f = 0; f < m.FaceCount; f++)
			{
				var x = m.FaceCentre(f).x;
				var want = x < 2 ? Color.red : x > 5.9f ? Color.green : Color.blue;
				Assert.AreEqual(want, colours[f], "face at x " + x);
			}
		}

		[Test]
		public void CurveTangentAndRadius()
		{
			var r = Run(b =>
			{
				var line = b.Node("Curve/Curve Line").Set("Start", Vector3.zero).Set("End", new Vector3(3, 0, 0)).Set("Resolution", 4);
				var tangent = b.Node("Attribute/Store Named Attribute").Setting("Type", "Vector").Setting("Domain", "Point").Set("Name", "t")
					.From(line, "Curve", "Geometry").From(b.Node("Input/Curve Tangent"), "Tangent", "Value");
				var before = b.Node("Attribute/Store Named Attribute").Setting("Domain", "Point").Set("Name", "r0")
					.From(tangent, "Geometry", "Geometry").From(b.Node("Input/Radius"), "Radius", "Value");
				var set = b.Node("Curve/Set Curve Radius").Set("Radius", 0.3f).From(before, "Geometry", "Curve");
				b.Output(b.Node("Attribute/Store Named Attribute").Setting("Domain", "Point").Set("Name", "r1")
					.From(set, "Curve", "Geometry").From(b.Node("Input/Radius"), "Radius", "Value"));
			});
			var c = r.Geometry.Curves;
			foreach (var t in c.PointAttrs.Get("t").Vectors())
			{
				Assert.Less(Vector3.Distance(t, Vector3.right), 1e-4f);
			}

			Assert.IsTrue(c.PointAttrs.Get("r0").Floats().All(x => x == 1), "a curve without radii reads 1");
			Assert.IsTrue(c.PointAttrs.Get("r1").Floats().All(x => Mathf.Abs(x - 0.3f) < 1e-6f));
		}

		[Test]
		public void DuplicateElementsCopiesFaces()
		{
			var r = Run(b =>
			{
				var dup = b.Node("Mesh/Duplicate Elements").Set("Amount", 2).From(b.Node("Mesh/Cube"), "Mesh", "Geometry");
				b.Output(b.Node("Attribute/Store Named Attribute").Setting("Type", "Int").Setting("Domain", "Face").Set("Name", "copy")
					.From(dup, "Geometry", "Geometry").From(dup, "Duplicate Index", "Value"));
			});
			var m = r.Geometry.Mesh;
			Assert.AreEqual(12, m.FaceCount);
			Assert.AreEqual(48, m.PointCount, "copies have their own points");
			Assert.AreEqual(6, m.FaceAttrs.Get("copy").Ints().Count(x => x == 1));
		}

		[Test]
		public void SplitToInstancesByGroup()
		{
			GraphResult Split(bool reset) => Run(b =>
			{
				var far = b.Node("Geometry/Transform").Set("Translation", new Vector3(10, 0, 0)).From(b.Node("Mesh/Cube"), "Mesh", "Geometry");
				var both = b.Node("Geometry/Join Geometry").From(b.Node("Mesh/Cube"), "Mesh", "Geometry 1").From(far, "Geometry", "Geometry 2");
				var x = b.Node("Utility/Separate XYZ").From(b.Node("Input/Position"), "Position", "Vector");
				var id = b.Node("Utility/Compare").Setting("Operation", "Greater Than").Set("B", 5f).From(x, "X", "A");
				b.Output(b.Node("Geometry/Split to Instances").Setting("Reset to Origin", reset).From(both, "Geometry", "Geometry").From(id, "Result", "Group ID"), "Instances");
			});
			var kept = Split(false).Geometry.Instances;
			Assert.AreEqual(2, kept.Count);
			Assert.AreEqual(10, kept.Refs[kept.RefIndex[1]].Geometry.Bounds().center.x, 1e-4f, "pieces stay where they were");
			var reset = Split(true).Geometry.Instances;
			for (var i = 0; i < 2; i++)
			{
				Assert.Less(reset.Refs[reset.RefIndex[i]].Geometry.Bounds().center.magnitude, 1e-4f, "each piece moved to the origin");
				Assert.AreEqual(Matrix4x4.identity, reset.Transforms[i]);
			}
		}

		[Test]
		public void ColorRampAndSmootherStep()
		{
			var stops = ColorRampNode.Parse("0: 0, 0, 0; 0.5: 1, 1, 1");
			Assert.AreEqual(0.5f, ColorRampNode.Sample(stops, 0.25f, "Linear").r, 1e-5f);
			Assert.AreEqual(0f, ColorRampNode.Sample(stops, 0.25f, "Constant").r, 1e-5f);
			Assert.AreEqual(1f, ColorRampNode.Sample(stops, 0.9f, "Linear").g, 1e-5f);
			var r = Run(b => b.Output(b.Node("Mesh/Set Color").Setting("Domain", "Point").From(b.Node("Mesh/Cube"), "Mesh", "Geometry")
				.From(b.Node("Utility/Color Ramp").Setting("Stops", "0: 0, 0, 0; 1: 1, 1, 1").From(
					b.Node("Utility/Map Range").Setting("Interpolation", "Smoother Step").Set("Value", 0.25f), "Result", "Fac"), "Color", "Color")));
			Assert.AreEqual(0.103515625f, r.Geometry.Mesh.PointAttrs.Get("color").Colors()[0].r, 1e-5f);
		}

		[Test]
		public void CylinderSegmentsAndCapsOnPoints()
		{
			// Cylinder's Top is a face selection: on points it picks the top ring (points of a selected face), as Blender's
			var r = Run(b =>
			{
				var cyl = b.Node("Mesh/Cylinder").Set("Vertices", 8).Set("Side Segments", 2).Set("Depth", 1f);
				b.Output(b.Node("Geometry/Set Position").Set("Offset", new Vector3(0, 5, 0)).From(cyl, "Mesh", "Geometry").From(cyl, "Top", "Selection"));
			});
			var m = r.Geometry.Mesh;
			Assert.AreEqual(24, m.PointCount, "three rings of eight");
			Assert.AreEqual(8, m.Positions.Count(p => p.y > 5), "the top ring moved");
			Assert.AreEqual(8, m.Positions.Count(p => Mathf.Abs(p.y) < 1e-4f), "a middle ring");
		}

		[Test]
		public void RealizeCarriesInstanceAttributes()
		{
			var r = Run(b =>
			{
				var points = b.Node("Mesh/Points").Set("Count", 3);
				var placed = b.Node("Point/Instance on Points").From(points, "Points", "Points").From(b.Node("Mesh/Cube"), "Mesh", "Instance");
				var tagged = b.Node("Attribute/Store Named Attribute").Setting("Type", "Int").Setting("Domain", "Instance").Set("Name", "tag")
					.From(placed, "Instances", "Geometry").From(b.Node("Input/Index"), "Index", "Value");
				b.Output(b.Node("Point/Realize Instances").From(tagged, "Geometry", "Geometry"));
			});
			var tags = r.Geometry.Mesh.PointAttrs.Get("tag").Ints();
			for (var k = 0; k < 3; k++)
			{
				Assert.AreEqual(8, tags.Count(t => t == k), "copy " + k);
			}
		}

		/// Attributes named uv1-uv3 reach the mesh's UV channels 1-3 (a point vector as xyz, a face float as x), and a mesh
		/// without them gets no extra channels
		[Test]
		public void OutputAttributesReachUvChannels()
		{
			var r = Run(b =>
			{
				var cube = b.Node("Mesh/Cube").Set("Size", new Vector3(2, 4, 6));
				var position = b.Node("Input/Position");
				var uv2 = b.Node("Attribute/Store Named Attribute").Setting("Type", "Vector").Setting("Domain", "Point")
					.From(cube, "Mesh", "Geometry").Set("Name", "uv2").From(position, "Position", "Value");
				var index = b.Node("Input/Index");
				var uv1 = b.Node("Attribute/Store Named Attribute").Setting("Type", "Float").Setting("Domain", "Face")
					.From(uv2, "Geometry", "Geometry").Set("Name", "uv1").From(index, "Index", "Value");
				b.Output(uv1);
			});
			Assert.IsEmpty(r.Errors);
			var mesh = GeometryOutput.ToMeshes(r.Geometry.Mesh).Single().Mesh;
			var vertices = mesh.vertices;
			var second = new List<Vector4>();
			mesh.GetUVs(2, second);
			Assert.AreEqual(vertices.Length, second.Count);
			for (var i = 0; i < vertices.Length; i++)
			{
				Assert.Less(Vector3.Distance(vertices[i], second[i]), 1e-5f, "uv2 at vertex " + i);
			}

			// Each face's 4 vertices carry its index in uv1.x (faces are written in order, a quad's corners together)
			var first = new List<Vector4>();
			mesh.GetUVs(1, first);
			Assert.AreEqual(vertices.Length, first.Count);
			for (var i = 0; i < first.Count; i++)
			{
				int face = i / 4;
				Assert.AreEqual(face, first[i].x, 1e-5f, "uv1 at vertex " + i);
			}

			Assert.IsFalse(mesh.HasVertexAttribute(VertexAttribute.TexCoord3));

			var plain = GeometryOutput.ToMeshes(Run(b => b.Output(b.Node("Mesh/Cube"), "Mesh")).Geometry.Mesh).Single().Mesh;
			Assert.IsFalse(plain.HasVertexAttribute(VertexAttribute.TexCoord1));
			Assert.IsFalse(plain.HasVertexAttribute(VertexAttribute.TexCoord2));
		}
	}
}
