using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace GeometryNodes.Editor
{
	public partial class GeometryNodesTests
	{
		/// 100 cubes on a 10 x 10 grid, as instances
		private static void CubesOnAGrid(GraphBuilder b)
		{
			var grid = b.Node("Mesh/Grid").Set("Size X", 9f).Set("Size Y", 9f).Set("Vertices X", 10).Set("Vertices Y", 10);
			var points = b.Node("Mesh/Mesh to Points").From(grid, "Mesh", "Mesh");
			var cube = b.Node("Mesh/Set Color").Set("Color", Color.red).From(b.Node("Mesh/Cube").Set("Size", Vector3.one * 0.5f), "Mesh", "Geometry");
			b.Output(b.Node("Point/Instance on Points").From(points, "Points", "Points").From(cube, "Geometry", "Instance"), "Instances");
		}

		[Test]
		public void GpuInstancingDrawsCopiesFromOneBatchInsteadOfAnObjectEach()
		{
			var b = GraphBuilder.New("Cubes");
			var go = new GameObject("Cubes");
			try
			{
				CubesOnAGrid(b);
				var r = go.AddComponent<GeometryGraphRenderer>();
				r.graph = b.Graph;
				r.realiseInstances = false;
				r.Rebuild();
				var holder = go.transform.Find("GN Cubes");
				Assert.AreEqual(100, holder.childCount, "without GPU instancing: an object per copy");
				r.gpuInstancing = true;
				r.Rebuild();
				holder = go.transform.Find("GN Cubes");
				Assert.AreEqual(1, holder.childCount, "with it: no object per copy, one holder standing for them all");
				Assert.IsNotNull(holder.Find("Cube (100 copies)")?.GetComponent<InstancedCopies>());
				Assert.AreEqual(1, r.LiveBatches.Count, "one mesh, one batch");
				var batch = r.LiveBatches[0];
				Assert.AreEqual(100, batch.matrices.Count);
				Assert.AreEqual(new Vector3(4.5f, 0, 4.5f), (Vector3)batch.matrices.Last().GetColumn(3));
				Assert.AreEqual(new Vector3(9.5f, 0.5f, 9.5f), batch.bounds.size, "round every copy");
				Assert.IsTrue(GeometryOutput.DefaultMaterial.enableInstancing, "the default material instances");
			}
			finally
			{
				Object.DestroyImmediate(go);
				Object.DestroyImmediate(b.Graph);
			}
		}

		[Test]
		public void InstanceOnPointsNamesAMeshOnAWorkerWithoutTheMainThread()
		{
			var b = GraphBuilder.New("Pebbles");
			var mesh = new Mesh { name = "Pebble mesh" };
			try
			{
				var grid = b.Node("Mesh/Grid").Set("Size X", 4f).Set("Size Y", 4f).Set("Vertices X", 3).Set("Vertices Y", 3);
				var points = b.Node("Mesh/Mesh to Points").From(grid, "Mesh", "Mesh");
				b.Output(b.Node("Point/Instance on Points").From(points, "Points", "Points").Set("Object", mesh), "Instances");
				var r = GraphJob.Start(b.Graph, null, Matrix4x4.identity).Complete();
				Assert.IsTrue(r.Ok, string.Join("; ", r.Errors));
				var instances = r.Geometry.Instances;
				Assert.AreEqual(9, instances.Count);
				Assert.AreEqual("Pebble mesh", instances.Refs[0].Name, "named for the mesh, read on a worker");
				Assert.IsFalse(MainThread.NeedsMain("Point/Instance on Points"), "Unity didn't refuse it there, so it isn't sent to the main thread from now on");
			}
			finally
			{
				Object.DestroyImmediate(mesh);
				GeometryGraph.Free(b.Graph);
			}
		}

		[Test]
		public void ASavedBakeKeepsItsGpuInstancedCopies()
		{
			const string folder = "Assets/GeometryNodes/BakeTest";
			const string prefabPath = folder + "/Cubes.prefab";
			try
			{
				if (!UnityEditor.AssetDatabase.IsValidFolder(folder))
				{
					UnityEditor.AssetDatabase.CreateFolder("Assets/GeometryNodes", "BakeTest");
				}
				var graph = ScriptableObject.CreateInstance<GeometryGraph>();
				UnityEditor.AssetDatabase.CreateAsset(graph, folder + "/Cubes Graph.asset");
				CubesOnAGrid(new GraphBuilder(graph));
				graph.AddInput("Spin", ValueKind.Float, 0f).live = true;
				UnityEditor.EditorUtility.SetDirty(graph);
				UnityEditor.AssetDatabase.SaveAssets();
				var go = new GameObject("Cubes");
				var made = go.AddComponent<GeometryGraphRenderer>();
				made.graph = graph;
				made.realiseInstances = false;
				made.gpuInstancing = true;
				made.SyncParameters();
				UnityEditor.PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
				Object.DestroyImmediate(go);

				Assert.AreEqual(1, GeometryBaking.BakePrefab(prefabPath));
				var renderer = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath).GetComponent<GeometryGraphRenderer>();
				Assert.AreEqual(1, renderer.savedInstances.Count);
				Assert.AreEqual(100, renderer.savedInstances[0].matrices.Count);
				StringAssert.StartsWith(folder + "/Cubes.Baked/", UnityEditor.AssetDatabase.GetAssetPath(renderer.savedInstances[0].mesh), "the copies' mesh saved with the bake");
				Assert.AreEqual(0, renderer.savedBake.GetComponentsInChildren<MeshFilter>(true).Length, "and no object per copy");
			}
			finally
			{
				UnityEditor.AssetDatabase.DeleteAsset(folder);
				GeometryBaking.Forget(prefabPath);
			}
		}
	}
}
