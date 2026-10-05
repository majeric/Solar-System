using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace GeometryNodes.Editor
{
	public partial class GeometryNodesTests
	{
		/// A cube near (6 faces), a twenty-faced ball from 20 m, a three-sided cone from 50 m, nothing past 100 m
		private static GraphBuilder.NodeRef CubeLevels(GraphBuilder b, float middle = 20, float far = 50, float cull = 100) =>
			b.Node("Geometry/Level of Detail")
				.From(b.Node("Mesh/Cube"), "Mesh", "Near")
				.From(b.Node("Mesh/Ico Sphere").Set("Subdivisions", 0), "Mesh", "Middle")
				.From(b.Node("Mesh/Cone").Set("Vertices", 3), "Mesh", "Far")
				.Set("Middle Distance", middle).Set("Far Distance", far).Set("Cull Distance", cull);

		/// How many faces of a mesh are at each level (index 3: faces without levels)
		private static int[] FacesByLevel(MeshData m)
		{
			var counts = new int[4];
			var levels = m.FaceAttrs.Get(Geometry.LevelAttribute)?.Ints();
			var keys = m.FaceAttrs.Get(Geometry.LevelSetAttribute)?.Ints();
			for (var f = 0; f < m.FaceCount; f++)
			{
				if (keys == null || keys[f] == 0)
				{
					counts[3]++;
				}
				else
				{
					counts[levels[f]]++;
				}
			}

			return counts;
		}

		[Test]
		public void LevelsOfDetailSurviveTransformInstancingRealisingJoiningAndNesting()
		{
			var r = Run(b =>
			{
				var moved = b.Node("Geometry/Transform").Set("Translation", new Vector3(0, 1, 0)).From(CubeLevels(b), "Geometry", "Geometry");
				var row = b.Node("Mesh/Points").Set("Count", 3);
				var copies = b.Node("Point/Instance on Points").From(row, "Points", "Points").From(moved, "Geometry", "Instance");
				// Nested: the three copies instanced again, twice
				var twice = b.Node("Point/Instance on Points").From(b.Node("Mesh/Points").Set("Count", 2), "Points", "Points").From(copies, "Instances", "Instance");
				var real = b.Node("Point/Realize Instances").From(twice, "Instances", "Geometry");
				b.Output(b.Node("Geometry/Join Geometry").From(real, "Geometry", "Geometry 1").From(b.Node("Mesh/Cube"), "Mesh", "Geometry 2"));
			});
			var g = r.Geometry;
			var counts = FacesByLevel(g.Mesh);
			Assert.AreEqual(6 * 6, counts[0], "six cubes near");
			Assert.AreEqual(20 * 6, counts[1], "six balls middle");
			Assert.Greater(counts[2], 0, "cones far");
			Assert.AreEqual(6, counts[3], "the plain cube has no levels");
			Assert.AreEqual(1, g.LodSets.Count);
			Assert.AreEqual(new LodDistances(20, 50, 100), g.LodSets.Values.Single());

			// The output splits them: the plain cube as before, the rest by level
			var o = GeometryOutput.From(r);
			Assert.AreEqual(1, o.Meshes.Count(p => !p.Lod.Has));
			CollectionAssert.AreEquivalent(new[] { 0, 1, 2 }, o.Meshes.Where(p => p.Lod.Has).Select(p => p.Level).ToArray());
		}

		[Test]
		public void GeometryWithoutLevelsIsBuiltAsBefore()
		{
			var r = Run(b => b.Output(b.Node("Mesh/Set Material").Set("Material Index", 1).From(b.Node("Mesh/Cube"), "Mesh", "Geometry")));
			Assert.IsNull(r.Geometry.LodSets);
			Assert.IsFalse(r.Geometry.Mesh.FaceAttrs.Has(Geometry.LevelSetAttribute));
			var plain = GeometryOutput.ToMeshes(r.Geometry.Mesh);
			var levelled = GeometryOutput.ToLevelMeshes(r.Geometry.Mesh, null);
			Assert.AreEqual(plain.Count, levelled.Count);
			Assert.AreEqual(plain[0].Mesh.vertexCount, levelled[0].Mesh.vertexCount);
			Assert.IsFalse(levelled[0].Lod.Has);

			// A Level of Detail node with nothing to do (no other levels, no cull) passes Near through untagged
			var through = Run(b => b.Output(b.Node("Geometry/Level of Detail").From(b.Node("Mesh/Cube"), "Mesh", "Near")));
			Assert.IsNull(through.Geometry.LodSets);
			Assert.AreEqual(6, through.Geometry.Mesh.FaceCount);

			var parent = new GameObject("Plain");
			try
			{
				GeometryOutput.From(r).Build(parent.transform, null);
				Assert.AreEqual(0, parent.GetComponentsInChildren<LODGroup>().Length);
			}
			finally
			{
				Object.DestroyImmediate(parent);
			}
		}

		[Test]
		public void ANamedObjectWithLevelsGetsALodGroupAtTheDistances()
		{
			var r = Run(b => b.Output(b.Node("Geometry/Named Object").Set("Name", "Tree").From(CubeLevels(b), "Geometry", "Geometry")));
			var parent = new GameObject("Levels");
			try
			{
				GeometryOutput.From(r).Build(parent.transform, null);
				var tree = parent.transform.Find("Tree");
				var group = tree.GetComponent<LODGroup>();
				Assert.IsNotNull(group, "a LODGroup on the object");
				var lods = group.GetLODs();
				Assert.AreEqual(3, lods.Length);
				Assert.AreEqual("Near", lods[0].renderers.Single().name);
				Assert.AreEqual("Middle", lods[1].renderers.Single().name);
				Assert.AreEqual("Far", lods[2].renderers.Single().name);
				// Heights from the metres: the group's size over the view's height at 20, 50 and 100 m (60 degree view)
				var view = 2 * Mathf.Tan(30 * Mathf.Deg2Rad);
				Assert.AreEqual(group.size / (20 * view), lods[0].screenRelativeTransitionHeight, 1e-4f);
				Assert.AreEqual(group.size / (50 * view), lods[1].screenRelativeTransitionHeight, 1e-4f);
				Assert.AreEqual(group.size / (100 * view), lods[2].screenRelativeTransitionHeight, 1e-4f, "culled past 100 m");
				Assert.AreEqual(UnityEngine.Rendering.ShadowCastingMode.On, lods[0].renderers[0].shadowCastingMode);
				Assert.AreEqual(UnityEngine.Rendering.ShadowCastingMode.Off, lods[2].renderers[0].shadowCastingMode, "only Near casts shadows");
			}
			finally
			{
				Object.DestroyImmediate(parent);
			}

			// No cull distance: the last level is never culled
			var never = Run(b => b.Output(b.Node("Geometry/Named Object").Set("Name", "Tree").From(CubeLevels(b, cull: 0), "Geometry", "Geometry")));
			var parent2 = new GameObject("Levels");
			try
			{
				GeometryOutput.From(never).Build(parent2.transform, null);
				Assert.AreEqual(0, parent2.transform.Find("Tree").GetComponent<LODGroup>().GetLODs()[2].screenRelativeTransitionHeight);
			}
			finally
			{
				Object.DestroyImmediate(parent2);
			}
		}

		[Test]
		public void InstancedCopiesAreSortedIntoLevelsByDistance()
		{
			var lod = new LodDistances(20, 50, 100);
			Assert.AreEqual(0, lod.LevelAt(10));
			Assert.AreEqual(1, lod.LevelAt(30));
			Assert.AreEqual(2, lod.LevelAt(60));
			Assert.AreEqual(-1, lod.LevelAt(150));
			var world = new[] { 10f, 30f, 60f, 150f, 35f }.Select(z => Matrix4x4.Translate(new Vector3(0, 0, z))).ToArray();
			var into = new[] { new Matrix4x4[5], new Matrix4x4[5], new Matrix4x4[5] };
			var counts = new int[3];
			GeometryGraphRenderer.SortLevels(world, Vector3.zero, lod, 1, into, counts);
			CollectionAssert.AreEqual(new[] { 1, 2, 1 }, counts);
			Assert.AreEqual(35f, into[1][1].m23);
			Assert.AreEqual(60f, into[2][0].m23);
			// lodBias stretches the distances as it does LODGroups'
			GeometryGraphRenderer.SortLevels(world, Vector3.zero, lod, 2, into, counts);
			CollectionAssert.AreEqual(new[] { 3, 1, 1 }, counts);
			// A level with no mesh in this batch takes none
			GeometryGraphRenderer.SortLevels(world, Vector3.zero, lod, 1, new[] { new Matrix4x4[5], System.Array.Empty<Matrix4x4>(), new Matrix4x4[5] }, counts);
			CollectionAssert.AreEqual(new[] { 1, 0, 1 }, counts);

			// The landscape's scale: 77,000 copies, timed
			var many = new Matrix4x4[77000];
			for (var i = 0; i < many.Length; i++)
			{
				int row = i / 277;
				many[i] = Matrix4x4.Translate(new Vector3(i % 277 * 3.6f, 0, row * 3.6f));
			}

			var lists = new[] { new Matrix4x4[many.Length], new Matrix4x4[many.Length], new Matrix4x4[many.Length] };
			var eye = new Vector3(500, 2, 500);
			var trees = new LodDistances(80, 220, 0);
			var watch = System.Diagnostics.Stopwatch.StartNew();
			const int runs = 20;
			for (var k = 0; k < runs; k++)
			{
				GeometryGraphRenderer.SortLevels(many, eye, trees, 1, lists, counts);
			}

			var oneByOne = watch.Elapsed.TotalMilliseconds / runs;
			var expected = counts.ToArray();
			// Grouped into cells, whole cells move at once: the same counts, much less work
			var cells = GeometryGraphRenderer.LevelCells(many, GeometryGraphRenderer.LevelCellSize);
			watch.Restart();
			for (var k = 0; k < runs; k++)
			{
				GeometryGraphRenderer.SortLevels(many, cells, eye, trees, 1, lists, counts);
			}

			var byCell = watch.Elapsed.TotalMilliseconds / runs;
			Debug.Log($"Level choice for 77,000 copies: {byCell:0.00} ms by cell ({cells.Length} cells), {oneByOne:0.00} ms one by one ({counts[0]} near, {counts[1]} middle, {counts[2]} far)");
			CollectionAssert.AreEqual(expected, counts);
			Assert.AreEqual(many.Length, counts.Sum());
			Assert.Less(byCell, oneByOne, "cells are quicker");
		}

		/// 100 copies of the cube levels on a 10 x 10 grid
		private static void LevelsOnAGrid(GraphBuilder b)
		{
			var grid = b.Node("Mesh/Grid").Set("Size X", 90f).Set("Size Y", 90f).Set("Vertices X", 10).Set("Vertices Y", 10);
			var points = b.Node("Mesh/Mesh to Points").From(grid, "Mesh", "Mesh");
			b.Output(b.Node("Point/Instance on Points").From(points, "Points", "Points").From(CubeLevels(b), "Geometry", "Instance"), "Instances");
		}

		[Test]
		public void InstancedCopiesWithLevelsShareOneBatchAndFewCopiesGetLodGroups()
		{
			var b = GraphBuilder.New("Levels");
			var go = new GameObject("Levels");
			try
			{
				LevelsOnAGrid(b);
				var r = go.AddComponent<GeometryGraphRenderer>();
				r.graph = b.Graph;
				r.realiseInstances = false;
				r.gpuInstancing = true;
				r.Rebuild();
				Assert.AreEqual(1, r.LiveBatches.Count, "one batch holding every level");
				var batch = r.LiveBatches[0];
				Assert.AreEqual(100, batch.matrices.Count);
				Assert.IsTrue(batch.lod.Has);
				Assert.IsNotNull(batch.mesh);
				Assert.IsNotNull(batch.middle);
				Assert.IsNotNull(batch.far);
				Assert.AreEqual(24, batch.mesh.vertexCount, "the cube near");
				Assert.AreEqual(0, go.GetComponentsInChildren<LODGroup>().Length, "instanced: no objects");

				// Few enough copies to be objects: each its own LODGroup
				r.copiesAsObjects = 1000;
				r.Rebuild();
				var groups = go.GetComponentsInChildren<LODGroup>();
				Assert.AreEqual(100, groups.Length);
				Assert.AreEqual(3, groups[0].lodCount);
			}
			finally
			{
				Object.DestroyImmediate(go);
				Object.DestroyImmediate(b.Graph);
			}
		}

		[Test]
		public void ASavedBakeKeepsItsLevels()
		{
			const string folder = "Assets/GeometryNodes/LodBakeTest";
			const string prefabPath = folder + "/Levels.prefab";
			try
			{
				if (!UnityEditor.AssetDatabase.IsValidFolder(folder))
				{
					UnityEditor.AssetDatabase.CreateFolder("Assets/GeometryNodes", "LodBakeTest");
				}

				var graph = ScriptableObject.CreateInstance<GeometryGraph>();
				UnityEditor.AssetDatabase.CreateAsset(graph, folder + "/Levels Graph.asset");
				var b = new GraphBuilder(graph);
				var grid = b.Node("Mesh/Grid").Set("Size X", 90f).Set("Size Y", 90f).Set("Vertices X", 10).Set("Vertices Y", 10);
				var copies = b.Node("Point/Instance on Points").From(b.Node("Mesh/Mesh to Points").From(grid, "Mesh", "Mesh"), "Points", "Points").From(CubeLevels(b), "Geometry", "Instance");
				var hero = b.Node("Geometry/Named Object").Set("Name", "Hero").From(CubeLevels(b), "Geometry", "Geometry");
				b.Output(b.Node("Geometry/Join Geometry").From(copies, "Instances", "Geometry 1").From(hero, "Geometry", "Geometry 2"));
				UnityEditor.EditorUtility.SetDirty(graph);
				UnityEditor.AssetDatabase.SaveAssets();
				var go = new GameObject("Levels");
				var made = go.AddComponent<GeometryGraphRenderer>();
				made.graph = graph;
				made.realiseInstances = false;
				made.gpuInstancing = true;
				made.SyncParameters();
				UnityEditor.PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
				Object.DestroyImmediate(go);

				Assert.AreEqual(1, GeometryBaking.BakePrefab(prefabPath));
				var renderer = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath).GetComponent<GeometryGraphRenderer>();
				var batch = renderer.savedInstances.Single();
				Assert.AreEqual(100, batch.matrices.Count);
				Assert.IsTrue(batch.lod.Has, "the distances saved");
				foreach (var mesh in new[] { batch.mesh, batch.middle, batch.far })
				{
					StringAssert.StartsWith(folder + "/Levels.Baked/", UnityEditor.AssetDatabase.GetAssetPath(mesh), "every level's mesh saved with the bake");
				}

				var group = renderer.savedBake.GetComponentInChildren<LODGroup>(true);
				Assert.IsNotNull(group, "the named object's LODGroup kept in the prefab");
				Assert.AreEqual("Hero", group.name);
				var lods = group.GetLODs();
				Assert.AreEqual(3, lods.Length);
				foreach (var lod in lods)
				{
					StringAssert.StartsWith(folder + "/Levels.Baked/", UnityEditor.AssetDatabase.GetAssetPath(lod.renderers[0].GetComponent<MeshFilter>().sharedMesh));
				}
			}
			finally
			{
				UnityEditor.AssetDatabase.DeleteAsset(folder);
				GeometryBaking.Forget(prefabPath);
			}
		}

		[Test]
		public void TreeSpeciesGetASimplerMiddleAndASmallStandIn()
		{
			var report = new System.Text.StringBuilder();
			foreach (var species in TreeNode.Species)
			{
				var graph = TreeGraphs.Load(species);
				if (graph == null)
				{
					continue;
				}

				var b = GraphBuilder.New(species + " levels");
				try
				{
					LodGraphs.BuildTreeWithLevels(b, graph);
					Assert.IsNotNull(b.Graph.Input("Seed"), "the species' inputs pass through");
					var r = b.Graph.Evaluate();
					Assert.IsTrue(r.Ok, string.Join("; ", r.Errors));
					var m = r.Geometry.Mesh;
					var triangles = new int[4];
					var levels = m.FaceAttrs.Get(Geometry.LevelAttribute).Ints();
					for (var f = 0; f < m.FaceCount; f++)
					{
						triangles[levels[f]] += Mathf.Max(0, m.FaceSize[f] - 2);
					}

					report.Append($"{species}: {triangles[0]} near, {triangles[1]} middle, {triangles[2]} far triangles; ");
					Assert.Less(triangles[1], triangles[0], species + ": the middle level is simpler");
					// The stand-in plus the tree's own wood (trunk and limbs, kept at every level)
					var wood = (graph.Evaluate(new System.Collections.Generic.Dictionary<string, object>()).Outputs[LodGraphs.Wood] as Geometry)?.Mesh;
					var woodTriangles = 0;
					if (wood != null)
					{
						for (var f = 0; f < wood.FaceCount; f++)
						{
							woodTriangles += Mathf.Max(0, wood.FaceSize[f] - 2);
						}
					}

					Assert.That(triangles[2] - woodTriangles, Is.InRange(12, 60), species + ": the stand-in is small");
					var lod = r.Geometry.LodSets.Values.Single();
					Assert.AreEqual(new LodDistances(LodGraphs.MiddleDistance, LodGraphs.FarDistance, LodGraphs.CullDistance), lod);
				}
				finally
				{
					GeometryGraph.Free(b.Graph);
				}
			}

			Debug.Log(report.ToString());
		}
	}
}
