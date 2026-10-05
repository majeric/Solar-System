using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace GeometryNodes.Editor
{
	/// Placed copies know where they came from (Majeric, 2026-10-01: "nice to know where an object came from... If it's
	/// selectable and has a name that relates to its graph, I can make adjustments to that graph")
	public partial class GeometryNodesTests
	{
		/// A graph, in memory (folder null) or as an asset in folder (a prefab's bake can only keep assets)
		private static GeometryGraph ProvenanceGraph(string name, string folder)
		{
			if (folder == null)
			{
				return GraphBuilder.New(name).Graph;
			}
			var g = ScriptableObject.CreateInstance<GeometryGraph>();
			g.name = name;
			AssetDatabase.CreateAsset(g, folder + "/" + name + ".asset");
			return g;
		}

		/// A shape: a coloured cube (Barn) or cone (Pine), its own graph
		private static GeometryGraph ProvenanceShape(string name, string folder)
		{
			var g = ProvenanceGraph(name, folder);
			var b = new GraphBuilder(g);
			var mesh = name == "Pine" ? b.Node("Mesh/Cone") : b.Node("Mesh/Cube");
			b.Output(b.Node("Mesh/Set Color").Set("Color", Color.red).From(mesh, "Mesh", "Geometry"));
			return g;
		}

		/// count copies of shape in a row 4 m apart, placed by a graph that loads the shape as a Node Group (through a
		/// Set Material, as the landscape does), inside a group labelled area, labelled what in its turn: the copies are
		/// "area/what/shape" (Farmland/Barns/Barn)
		private static GeometryGraph ProvenancePlace(GeometryGraph shape, int count, string area, string what, string folder)
		{
			var row = ProvenanceGraph(what + " row", folder);
			var b = new GraphBuilder(row);
			var points = b.Node("Mesh/Points").Set("Count", count);
			var x = b.Node("Utility/Math").Setting("Operation", "Multiply").From(b.Node("Input/Index"), "Index", "A").Set("B", 4f);
			var at = b.Node("Geometry/Set Position").From(points, "Points", "Geometry").From(b.Node("Utility/Combine XYZ").From(x, "Value", "X"), "Vector", "Position");
			var look = b.Node("Mesh/Set Material").Set("Material Index", 0).From(b.Node("Group/Node Group").Set("Graph", shape).Label(shape.name), "Geometry", "Geometry");
			b.Output(b.Node("Point/Instance on Points").From(at, "Geometry", "Points").From(look, "Geometry", "Instance"), "Instances");

			var outer = ProvenanceGraph(area, folder);
			var o = new GraphBuilder(outer);
			o.Output(o.Node("Group/Node Group").Set("Graph", row).Label(what));
			return outer;
		}

		/// Farmland's barns (barns of them) and the forest's pines (pines of them), joined in one graph
		private static GeometryGraph ProvenanceLandscape(int barns, int pines, string folder, out GeometryGraph barn, out GeometryGraph pine)
		{
			barn = ProvenanceShape("Barn", folder);
			pine = ProvenanceShape("Pine", folder);
			var farmland = ProvenancePlace(barn, barns, "Farmland", "Barns", folder);
			var forest = ProvenancePlace(pine, pines, "Forest", "Pines", folder);
			var top = ProvenanceGraph("Landscape", folder);
			var b = new GraphBuilder(top);
			var join = b.Node("Geometry/Join Geometry")
				.From(b.Node("Group/Node Group").Set("Graph", farmland).Label("Farmland"), "Geometry", "Geometry 1")
				.From(b.Node("Group/Node Group").Set("Graph", forest).Label("Forest"), "Geometry", "Geometry 2");
			b.Output(join);
			return top;
		}

		private static GeometryGraphRenderer ProvenanceRenderer(GameObject go, GeometryGraph graph)
		{
			var r = go.AddComponent<GeometryGraphRenderer>();
			r.graph = graph;
			r.realiseInstances = false;
			r.gpuInstancing = true;
			r.colliders = false;
			return r;
		}

		[Test]
		public void FewCopiesAreNamedObjectsByPlaceAndManyAreOneInstancedHolder()
		{
			var top = ProvenanceLandscape(3, 200, null, out var barn, out var pine);
			var go = new GameObject("Provenance");
			try
			{
				var r = ProvenanceRenderer(go, top);
				r.Rebuild();
				Assert.AreEqual(0, r.Output.Errors.Count, string.Join("; ", r.Output.Errors));
				var holder = go.transform.Find("GN Landscape");

				// Three barns: objects, nested by place, each traced to the barn's graph
				var barns = holder.Find("Farmland/Barns");
				Assert.IsNotNull(barns, "the barns' place");
				Assert.AreEqual(3, barns.childCount);
				for (var i = 1; i <= 3; i++)
				{
					var copy = barns.Find("Barn " + i);
					Assert.IsNotNull(copy, "Barn " + i);
					var source = copy.GetComponent<GraphSource>();
					Assert.AreSame(barn, source.graph, "Open Graph opens the barn's graph");
					Assert.AreEqual("Farmland/Barns/Barn " + i, source.place);
					Assert.IsNotNull(copy.GetComponent<MeshFilter>().sharedMesh, "drawn as an ordinary mesh");
					Assert.IsTrue(copy.gameObject.isStatic);
					Assert.AreEqual(new Vector3(4 * (i - 1), 0, 0), copy.localPosition);
				}

				// Two hundred pines: one holder standing for the GPU-instanced batch
				var pines = holder.Find("Forest/Pines");
				Assert.AreEqual(1, pines.childCount, "no object per pine");
				var group = pines.Find("Pine (200 copies)")?.GetComponent<InstancedCopies>();
				Assert.IsNotNull(group, "the pines' holder");
				Assert.AreSame(pine, group.graph);
				Assert.AreEqual("Forest/Pines/Pine", group.place);
				Assert.AreEqual(200, group.copies);
				Assert.AreEqual(199 * 4f + 2, group.bounds.size.x, 0.5f, "round every pine (2 m wide)");
				Assert.IsTrue(r.LiveBatches.All(b => b.placement == "Forest/Pines/Pine"), "the barns aren't instanced");
				// The row of pines is 800 m long: a batch per 125 m tile it crosses, each culled by its own bounds
				Assert.AreEqual(7, r.LiveBatches.Count, "a batch per tile");
				Assert.IsTrue(r.LiveBatches.All(b => b.bounds.size.x <= GeometryOutput.DefaultTileSize + 2.01f), "each batch's bounds within its tile");
				Assert.AreEqual(200, group.Batches().Sum(b => b.matrices.Count), "the holder finds its batch");
				Assert.AreEqual(0, pines.GetComponentsInChildren<MeshFilter>().Length);

				// Clicking pine 100 in the Scene view picks the pines' holder
				var ray = new Ray(new Vector3(99 * 4, 20, 0), Vector3.down);
				Assert.AreSame(group, InstancedCopiesPicking.Nearest(ray, ~0, null, null, out var distance));
				Assert.Less(distance, 20f);
				Assert.IsNull(InstancedCopiesPicking.Nearest(new Ray(new Vector3(2, 20, 0), Vector3.down), ~0, null, null, out _), "between pines: nothing");

				// The threshold: with it at 2, the three barns are instanced too
				r.copiesAsObjects = 2;
				r.Rebuild();
				holder = go.transform.Find("GN Landscape");
				Assert.IsNotNull(holder.Find("Farmland/Barns/Barn (3 copies)")?.GetComponent<InstancedCopies>());
				Assert.AreEqual(8, r.LiveBatches.Count, "the barns' batch and the pines' seven");
			}
			finally
			{
				Object.DestroyImmediate(go);
				GeometryGraph.Free(top);
			}
		}

		[Test]
		public void ABakeKeepsThePlacesNamesSourcesAndInstancedHolders()
		{
			// A folder of its own each run: Unity gives a path its old id back, so a second bake in a session found its
			// meshes' ids already right and never re-imported them, hiding that the re-import unloads a mesh the barns share
			var name = "ProvenanceTest " + System.Guid.NewGuid().ToString("N").Substring(0, 8);
			var folder = "Assets/GeometryNodes/" + name;
			var prefabPath = folder + "/Provenance.prefab";
			try
			{
				AssetDatabase.CreateFolder("Assets/GeometryNodes", name);
				var top = ProvenanceLandscape(3, 200, folder, out var barn, out var pine);
				AssetDatabase.SaveAssets();
				var go = new GameObject("Provenance");
				ProvenanceRenderer(go, top).SyncParameters();
				PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
				Object.DestroyImmediate(go);

				var watch = System.Diagnostics.Stopwatch.StartNew();
				Assert.AreEqual(1, GeometryBaking.BakePrefab(prefabPath));
				Debug.Log($"Provenance bake: {watch.ElapsedMilliseconds} ms");
				var r = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath).GetComponent<GeometryGraphRenderer>();
				var baked = r.savedBake;
				for (var i = 1; i <= 3; i++)
				{
					var copy = baked.Find("Farmland/Barns/Barn " + i);
					Assert.IsNotNull(copy, "Barn " + i);
					Assert.AreSame(barn, copy.GetComponent<GraphSource>().graph);
					Assert.AreEqual("Farmland/Barns/Barn " + i, copy.GetComponent<GraphSource>().place);
					var mesh = copy.GetComponent<MeshFilter>().sharedMesh;
					StringAssert.StartsWith(folder + "/Provenance.Baked/", AssetDatabase.GetAssetPath(mesh), $"Barn {i}'s mesh ({(mesh ? mesh.name : "none")}) saved with the bake");
				}

				var group = baked.Find("Forest/Pines/Pine (200 copies)").GetComponent<InstancedCopies>();
				Assert.AreSame(pine, group.graph);
				Assert.AreEqual(200, group.copies);
				Assert.AreEqual(7, r.savedInstances.Count, "a batch per tile");
				Assert.IsTrue(r.savedInstances.All(b => b.placement == "Forest/Pines/Pine"));
				Assert.AreEqual(200, r.savedInstances.Sum(b => b.matrices.Count));
				Assert.AreEqual(1, r.savedInstances.Select(b => b.mesh).Distinct().Count(), "the tiles share one saved mesh");
				StringAssert.StartsWith(folder + "/Provenance.Baked/", AssetDatabase.GetAssetPath(r.savedInstances[0].mesh));

				// In a scene, the saved bake shows as it is and the holder finds its saved batch
				var placed = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath));
				try
				{
					var shown = placed.GetComponent<GeometryGraphRenderer>();
					Assert.IsTrue(shown.SavedIsCurrent(), "the bake is current");
					var holder = shown.savedBake.Find("Forest/Pines/Pine (200 copies)").GetComponent<InstancedCopies>();
					Assert.AreEqual(200, holder.Batches().Sum(b => b.matrices.Count));
				}
				finally
				{
					Object.DestroyImmediate(placed);
				}
			}
			finally
			{
				AssetDatabase.DeleteAsset(folder);
				GeometryBaking.Forget(prefabPath);
			}
		}

		[Test]
		public void RandomValueSaltsEachElementsIdWithAnIdSetOnTheNode()
		{
			var b = GraphBuilder.New("Salted");
			try
			{
				// Three draws for one point: salted 3, salted 4, and unsalted (an ID of 0, as the editor stores)
				var points = b.Node("Mesh/Points").Set("Count", 1);
				var three = b.Node("Input/Random Value").Set("ID", 3).Set("Seed", 9);
				var four = b.Node("Input/Random Value").Set("ID", 4).Set("Seed", 9);
				var none = b.Node("Input/Random Value").Set("ID", 0).Set("Seed", 9);
				var at = b.Node("Utility/Combine XYZ").From(three, "Value", "X").From(four, "Value", "Y").From(none, "Value", "Z");
				b.Output(b.Node("Geometry/Set Position").From(points, "Points", "Geometry").From(at, "Vector", "Position"));
				var result = b.Graph.Evaluate();
				Assert.AreEqual(0, result.Errors.Count, string.Join("; ", result.Errors));
				var p = result.Geometry.Points.Positions[0];
				Assert.AreNotEqual(p.x, p.y, "different IDs draw different numbers");
				Assert.AreEqual(GeoRandom.Value(unchecked((int)GeoRandom.Hash(0, 3)), 9), p.x, 1e-6f, "the element's id salted by the set ID");
				Assert.AreEqual(GeoRandom.Value(0, 9), p.z, 1e-6f, "an ID of 0 leaves the element's own id");
			}
			finally
			{
				Object.DestroyImmediate(b.Graph);
			}
		}
	}
}
