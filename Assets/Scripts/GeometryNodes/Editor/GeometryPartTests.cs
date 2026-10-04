using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace GeometryNodes.Editor
{
	/// Each Node Group's faces come out as their own named part (Majeric: "identify the mesh made by a particular
	/// compound node"), to select, inspect and move without evaluating the graph again
	public partial class GeometryNodesTests
	{
		/// A group graph making mesh, in memory
		private static GeometryGraph PartGroup(string name, System.Func<GraphBuilder, GraphBuilder.NodeRef> mesh, string port = "Mesh")
		{
			var g = GraphBuilder.New(name);
			g.Graph.hideFlags = HideFlags.DontSave;
			g.Output(mesh(g), port);
			return g.Graph;
		}

		private static int Triangles(Transform t) => t.GetComponentsInChildren<MeshFilter>(true).Sum(f => f.sharedMesh.triangles.Length / 3);

		[Test]
		public void TwoNodeGroupsBuildTwoNamedPartsAndLooseFacesStayAtTheRoot()
		{
			// Hull: a cube in material 0 and a smaller one in material 1 (glass); Fins: a cylinder; a loose cone made by
			// no group
			var hull = PartGroup("Hull shape", g =>
			{
				var glass = g.Node("Mesh/Set Material").Set("Material Index", 1).From(g.Node("Mesh/Cube").Set("Size", Vector3.one * 0.5f), "Mesh", "Geometry");
				return g.Node("Geometry/Join Geometry").From(g.Node("Mesh/Cube"), "Mesh", "Geometry 1").From(glass, "Geometry", "Geometry 2");
			}, "Geometry");
			var fins = PartGroup("Fins", g => g.Node("Mesh/Cylinder").Set("Vertices", 6));
			var graphs = new List<GeometryGraph> { hull, fins };
			var parent = new GameObject("Parts");
			var glassMaterial = new Material(GeometryOutput.DefaultMaterial) { name = "Glass" };
			try
			{
				var r = Run(b =>
				{
					var h = b.Node("Group/Node Group").Set("Graph", hull).Label("Hull");
					var f = b.Node("Geometry/Transform").Set("Translation", new Vector3(5, 0, 0)).From(b.Node("Group/Node Group").Set("Graph", fins), "Geometry", "Geometry");
					var cone = b.Node("Geometry/Transform").Set("Translation", new Vector3(-5, 0, 0)).From(b.Node("Mesh/Cone").Set("Vertices", 8), "Mesh", "Geometry");
					b.Output(b.Node("Geometry/Join Geometry").From(h, "Geometry", "Geometry 1").From(f, "Geometry", "Geometry 2").From(cone, "Geometry", "Geometry 3"));
				});
				var o = GeometryOutput.From(r);
				CollectionAssert.AreEqual(new[] { "Hull", "Fins" }, o.Parts.Select(p => p.Name).ToArray(), "a part per group, by its label (else its graph's name), in order");
				var hullPart = o.Parts[0].Meshes;
				CollectionAssert.AreEqual(new[] { 0, 1 }, hullPart.Select(p => p.Material).ToArray(), "one mesh per material inside a part");
				Assert.AreEqual(24, hullPart.Sum(p => p.Mesh.triangles.Length / 3), "both cubes' faces, nothing else");
				Assert.IsTrue(o.Parts[1].Meshes.All(p => p.Mesh.bounds.center.x > 4), "the fins where the transform put them");
				Assert.AreEqual(1, o.Meshes.Count, "the cone made by no group stays loose");
				Assert.Less(o.Meshes[0].Mesh.bounds.center.x, -4);
				Assert.AreEqual(o.Triangles, o.Meshes.Concat(o.Parts.SelectMany(p => p.Meshes)).Sum(p => p.Mesh.triangles.Length / 3), "every triangle counted once");

				// Built: GN > Hull > (Plain surfaces, Glass); GN > Fins > Plain surfaces; the cone at the root
				o.Build(parent.transform, new Material[] { null, glassMaterial }, colliders: false);
				var builtHull = parent.transform.Find("Hull");
				Assert.IsNotNull(builtHull, "the hull's part");
				CollectionAssert.AreEquivalent(new[] { "Plain surfaces", "Glass" }, builtHull.Cast<Transform>().Select(t => t.name).ToArray());
				Assert.AreEqual(glassMaterial, builtHull.Find("Glass").GetComponent<MeshRenderer>().sharedMaterial);
				Assert.IsNotNull(parent.transform.Find("Fins/Plain surfaces")?.GetComponent<MeshFilter>());
				Assert.AreEqual(o.Parts[1].Meshes.Sum(p => p.Mesh.triangles.Length / 3), Triangles(parent.transform.Find("Fins")));
				var loose = parent.transform.Find("Plain surfaces");
				Assert.IsNotNull(loose?.GetComponent<MeshFilter>(), "the cone's mesh at the root as before");
				Assert.AreEqual(o.Meshes[0].Mesh, loose.GetComponent<MeshFilter>().sharedMesh);
				Assert.IsFalse(builtHull.gameObject.isStatic || builtHull.Find("Glass").gameObject.isStatic, "parts aren't static: they're there to be moved");
			}
			finally
			{
				Object.DestroyImmediate(parent);
				Object.DestroyImmediate(glassMaterial);
				foreach (var g in graphs) GeometryGraph.Free(g);
			}
		}

		[Test]
		public void NestedGroupsMakeAPartPathAndTheInnermostGroupKeepsItsFaces()
		{
			var blade = PartGroup("Blade", g => g.Node("Mesh/Cube").Set("Size", new Vector3(1, 0.1f, 0.3f)));
			var door = GraphBuilder.New("Door");
			door.Graph.hideFlags = HideFlags.DontSave;
			var blades = door.Node("Group/Node Group").Set("Graph", blade).Label("Iris blades");
			var ring = door.Node("Mesh/Cylinder").Set("Vertices", 8).Set("Radius", 2f);
			door.Output(door.Node("Geometry/Join Geometry").From(blades, "Geometry", "Geometry 1").From(ring, "Mesh", "Geometry 2"));
			var parent = new GameObject("Nested parts");
			try
			{
				var r = Run(b => b.Output(b.Node("Group/Node Group").Set("Graph", door.Graph).Label("Iris door")));
				var o = GeometryOutput.From(r);
				CollectionAssert.AreEquivalent(new[] { "Iris door", "Iris door/Iris blades" }, o.Parts.Select(p => p.Name).ToArray());
				Assert.AreEqual(12, o.Parts.Single(p => p.Name == "Iris door/Iris blades").Meshes.Sum(p => p.Mesh.triangles.Length / 3), "the blade's cube alone");
				Assert.AreEqual(0, o.Meshes.Count, "everything was made by a group");

				// Built nested: Iris door > (Plain surfaces: the ring, Iris blades > Plain surfaces)
				o.Build(parent.transform, null, colliders: false);
				var built = parent.transform.Find("Iris door");
				Assert.IsNotNull(built.Find("Plain surfaces")?.GetComponent<MeshFilter>(), "the door's own ring");
				Assert.AreEqual(12, Triangles(built.Find("Iris blades")));
				Assert.AreEqual(1, parent.transform.childCount, "one holder at the root");
			}
			finally
			{
				Object.DestroyImmediate(parent);
				GeometryGraph.Free(door.Graph);
				GeometryGraph.Free(blade);
			}
		}

		[Test]
		public void BakingKeepsPartsInTheFrozenGeometryAndInItsMovingPieces()
		{
			// A frame (a group) stays; a door (a group) slides by a Live input
			var frame = PartGroup("Frame", g => g.Node("Mesh/Cube").Set("Size", new Vector3(3, 3, 0.2f)));
			var door = PartGroup("Door", g => g.Node("Mesh/Cube").Set("Size", new Vector3(1, 2, 0.1f)));
			var b = GraphBuilder.New("Sliding door");
			var parent = new GameObject("Baked parts");
			try
			{
				b.Parameter("Open", ValueKind.Float, 0f, 0, 1, hasRange: true);
				b.Graph.Input("Open").live = true;
				var slide = b.Node("Utility/Combine XYZ").FromInput("Open", "X");
				var slid = b.Node("Geometry/Transform").From(b.Node("Group/Node Group").Set("Graph", door), "Geometry", "Geometry").From(slide, "Vector", "Translation");
				b.Output(b.Node("Geometry/Join Geometry").From(b.Node("Group/Node Group").Set("Graph", frame), "Geometry", "Geometry 1").From(slid, "Geometry", "Geometry 2"));
				var baked = GraphBaker.Bake(b.Graph, new Dictionary<string, object> { ["Open"] = 0.5f }, Matrix4x4.identity);
				Assert.IsTrue(baked.Ok, string.Join("; ", baked.Problems));
				Assert.AreEqual(1, baked.Pieces.Count);
				var still = GeometryOutput.From(new GraphResult { Geometry = baked.Static });
				Assert.AreEqual("Frame", still.Parts.Single().Name, "the frozen part keeps its part");
				Assert.AreEqual(0, still.Meshes.Count);
				var moving = GeometryOutput.From(new GraphResult { Geometry = baked.Pieces[0].Geometry });
				Assert.AreEqual("Door", moving.Parts.Single().Name, "the moving piece keeps its part");
				Assert.AreEqual(12, moving.Triangles);
				still.Build(parent.transform, null, colliders: false);
				Assert.AreEqual(12, Triangles(parent.transform.Find("Frame")));
			}
			finally
			{
				Object.DestroyImmediate(parent);
				Object.DestroyImmediate(b.Graph);
				GeometryGraph.Free(frame);
				GeometryGraph.Free(door);
			}
		}

		[Test]
		public void PartsSurviveRealisingAndTheGroupCachesBytes()
		{
			// Copies of a group's shape realised are still its part; written and read back (the group cache), too
			var shape = PartGroup("Lamp post", g => g.Node("Mesh/Cylinder").Set("Vertices", 6).Set("Radius", 0.1f));
			try
			{
				var r = Run(b =>
				{
					var points = b.Node("Mesh/Points").Set("Count", 3);
					var copies = b.Node("Point/Instance on Points").From(points, "Points", "Points").From(b.Node("Group/Node Group").Set("Graph", shape), "Geometry", "Instance");
					b.Output(b.Node("Point/Realize Instances").From(copies, "Instances", "Geometry"));
				});
				var o = GeometryOutput.From(r);
				Assert.AreEqual("Lamp post", o.Parts.Single().Name);
				Assert.AreEqual(0, o.Meshes.Count);

				var stream = new MemoryStream();
				GeometrySerializer.Write(new BinaryWriter(stream), r.Geometry, _ => null);
				stream.Position = 0;
				var back = GeometrySerializer.Read(new BinaryReader(stream), _ => null);
				CollectionAssert.AreEquivalent(r.Geometry.PartNames, back.PartNames);
				Assert.AreEqual("Lamp post", GeometryOutput.From(new GraphResult { Geometry = back }).Parts.Single().Name);
			}
			finally { GeometryGraph.Free(shape); }
		}

		[Test]
		public void TheShipsPartsAreItsGroups()
		{
			var graph = BakeShip();
			try
			{
				var o = GeometryOutput.From(graph.Evaluate(null));
				Assert.AreEqual(0, o.Errors.Count, string.Join("; ", o.Errors));
				var names = o.Parts.Select(p => p.Name).ToList();
				// The ship's own groups, nested: the dish on the roof, the ladder's sections in the tail
				foreach (var part in new[] { "Roof/Comms Dish", "Tail/Iris", "Tail/Ladder/Ladder sections" })
					Assert.Contains(part, names, $"the ship's {part}: parts were {string.Join(", ", names)}");
				Assert.AreEqual(names.Count, names.Distinct().Count(), "each part once");
			}
			finally { FreeShip(graph); }
		}
	}
}
