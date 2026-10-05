using NUnit.Framework;
using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes.Editor
{
	public partial class HeliopauseNodesTests
	{
		/// A 10 m square footprint on a Foundation over the given ground (null: the scene's colliders), with the
		/// foundation's base and low heights as graph outputs
		private static GraphBuilder FoundationGraph(System.Action<GraphBuilder, GraphBuilder.NodeRef> ground = null)
		{
			GraphBuilder b = GraphBuilder.New();
			GraphBuilder.NodeRef square = b.Node("Building/Footprint").Set("Width", 10f).Set("Depth", 10f).Set("Corner Radius", 0f);
			GraphBuilder.NodeRef foundation = b.Node("Building/Foundation").From(square, "Curve", "Footprint");
			ground?.Invoke(b, foundation);
			b.Output(foundation, "Mesh");
			b.Graph.AddOutput("Base", ValueKind.Float);
			b.Graph.AddOutput("Low", ValueKind.Float);
			b.Graph.AddOutput("Hit", ValueKind.Bool);
			b.Link(foundation, "Base Height", b.OutputNode, "Base");
			b.Link(foundation, "Low", b.OutputNode, "Low");
			b.Link(foundation, "Is Hit", b.OutputNode, "Hit");
			return b;
		}

		[Test]
		public void FoundationOnATiltedMeshRunsFromTheLowPointToTheHighPoint()
		{
			GraphBuilder b = FoundationGraph((g, foundation) =>
			{
				GraphBuilder.NodeRef grid = g.Node("Mesh/Grid").Set("Size X", 30f).Set("Size Y", 30f).Set("Vertices X", 2).Set("Vertices Y", 2);
				GraphBuilder.NodeRef tilted = g.Node("Geometry/Transform").Set("Rotation", new Vector3(0, 0, 10)).From(grid, "Mesh", "Geometry");
				g.Link(tilted, "Geometry", foundation, "Ground");
			});
			try
			{
				GraphResult r = b.Graph.Evaluate();
				Assert.IsTrue(r.Ok, string.Join("; ", r.Errors));
				// The ground rises tan 10 deg per metre along x: the square's edges at x = +-5 are its high point, and
				// the plinth's outer edge 0.4 m beyond them its low point
				float rise = 5 * Mathf.Tan(10 * Mathf.Deg2Rad);
				float fall = 5.4f * Mathf.Tan(10 * Mathf.Deg2Rad);
				Assert.AreEqual(true, r.Outputs["Hit"]);
				Assert.AreEqual(rise, (float)r.Outputs["Base"], 1e-3f);
				Assert.AreEqual(-fall, (float)r.Outputs["Low"], 1e-3f);
				Bounds bounds = r.Geometry.Bounds();
				Assert.AreEqual(-fall - 0.3f, bounds.min.y, 1e-3f, "the plinth goes 0.3 m below the low point");
				Assert.AreEqual(rise + 0.05f, bounds.max.y, 1e-3f, "and up to just above the base");
				Assert.AreEqual(5.4f, bounds.extents.x, 1e-3f, "standing 0.4 m out from the walls");
			}
			finally { Object.DestroyImmediate(b.Graph); }
		}

		[Test]
		public void FoundationFindsAUnityTerrainUnderTheRenderer()
		{
			TerrainData data = new TerrainData { heightmapResolution = 33 };
			data.size = new Vector3(100, 20, 100);
			float[,] heights = new float[33, 33];
			for (int z = 0; z < 33; z++)
			{
				for (int x = 0; x < 33; x++)
			{
				heights[z, x] = x / 32f;
			}
			}
			data.SetHeights(0, 0, heights);
			GameObject terrain = Terrain.CreateTerrainGameObject(data);
			terrain.transform.position = new Vector3(6000, 6000, 6000);
			GraphBuilder b = FoundationGraph();
			try
			{
				Physics.SyncTransforms();
				// The terrain rises 20 m over 100 m along x; stand the graph in its middle, 10 m up it
				GraphResult r = b.Graph.Evaluate(null, Matrix4x4.Translate(new Vector3(6050, 6010, 6050)));
				Assert.IsTrue(r.Ok, string.Join("; ", r.Errors));
				Assert.AreEqual(true, r.Outputs["Hit"]);
				Assert.AreEqual(1f, (float)r.Outputs["Base"], 0.02f);
				Assert.AreEqual(-1.08f, (float)r.Outputs["Low"], 0.02f, "under the plinth's edge, 0.4 m out");
			}
			finally
			{
				Object.DestroyImmediate(b.Graph);
				Object.DestroyImmediate(terrain);
				Object.DestroyImmediate(data);
			}
		}

		[Test]
		public void FoundationAndPhysicsRaycastUseAPlanetsDown()
		{
			// A 100 m planet; the graph stands on its side (+x), its up turned to point away from the centre
			SphereCollider planet = new GameObject("Test planet").AddComponent<SphereCollider>();
			planet.radius = 100;
			Vector3 centre = new Vector3(-6000, 6000, -6000);
			planet.transform.position = centre;
			Matrix4x4 place = Matrix4x4.TRS(centre + new Vector3(100, 0, 0), Quaternion.FromToRotation(Vector3.up, Vector3.right), Vector3.one);
			GraphBuilder b = FoundationGraph();
			GraphBuilder probe = GraphBuilder.New();
			try
			{
				Physics.SyncTransforms();
				GraphResult r = b.Graph.Evaluate(null, place);
				Assert.IsTrue(r.Ok, string.Join("; ", r.Errors));
				// The middle of the square touches the sphere; the plinth's corners, 5.4 m out each way, drop
				// 100 - sqrt(100^2 - 2 x 5.4^2)
				Assert.AreEqual(0f, (float)r.Outputs["Base"], 0.01f);
				Assert.AreEqual(Mathf.Sqrt(10000 - 2 * 5.4f * 5.4f) - 100, (float)r.Outputs["Low"], 0.01f);

				// Physics Raycast in the same place: a point 5 m up the graph's y lands on the surface below it
				GraphBuilder.NodeRef point = probe.Node("Mesh/Grid").Set("Size X", 0.01f).Set("Size Y", 0.01f).Set("Vertices X", 2).Set("Vertices Y", 2);
				GraphBuilder.NodeRef up = probe.Node("Geometry/Transform").Set("Translation", new Vector3(0, 5, 0)).From(point, "Mesh", "Geometry");
				GraphBuilder.NodeRef ray = probe.Node("Sample/Physics Raycast");
				probe.Output(probe.Node("Geometry/Set Position").From(up, "Geometry", "Geometry").From(ray, "Hit Position", "Position"));
				GraphResult hit = probe.Graph.Evaluate(null, place);
				Assert.IsTrue(hit.Ok, string.Join("; ", hit.Errors));
				Assert.AreEqual(0f, hit.Geometry.Bounds().center.y, 0.01f);
			}
			finally
			{
				Object.DestroyImmediate(b.Graph);
				Object.DestroyImmediate(probe.Graph);
				Object.DestroyImmediate(planet.gameObject);
			}
		}

		[Test]
		public void BuildingsOnASlopeFindTheTerrainUnderThem()
		{
			// With no ground under them (far from anything in the open scene) they stand at 0 with no plinths
			GraphBuilder empty = GraphBuilder.New();
			HeliopauseExampleGraphs.BuildingsOnASlope(empty);
			GraphResult bare = empty.Graph.Evaluate(null, Matrix4x4.Translate(new Vector3(-9000, 9000, 9000)));
			Object.DestroyImmediate(empty.Graph);
			Assert.IsTrue(bare.Ok, string.Join("; ", bare.Errors));
			Assert.AreEqual(0f, bare.Geometry.Bounds().min.y, 1e-3f);

			// On a Unity Terrain rising 20 m over 100 m, each plinth reaches down to the ground's low point
			TerrainData data = new TerrainData { heightmapResolution = 33 };
			data.size = new Vector3(100, 20, 100);
			float[,] heights = new float[33, 33];
			for (int z = 0; z < 33; z++)
			{
				for (int x = 0; x < 33; x++)
			{
				heights[z, x] = x / 32f;
			}
			}
			data.SetHeights(0, 0, heights);
			GameObject terrain = Terrain.CreateTerrainGameObject(data);
			terrain.transform.position = new Vector3(6000, 6000, -6000);
			GraphBuilder b = GraphBuilder.New();
			try
			{
				HeliopauseExampleGraphs.BuildingsOnASlope(b);
				Physics.SyncTransforms();
				GraphResult r = b.Graph.Evaluate(null, Matrix4x4.Translate(new Vector3(6050, 6010, -5950)));
				Assert.IsTrue(r.Ok, string.Join("; ", r.Errors));
				// The hall spans x -15..-1 (rotated footprints aside): ground there is 0.2 x, so its low point is
				// about -3 m and the plinth reaches 0.3 m below that
				Assert.Less(r.Geometry.Bounds().min.y, -3f);
				Assert.Greater(r.Geometry.Count(Domain.Face), bare.Geometry.Count(Domain.Face), "plinths were added");
			}
			finally
			{
				Object.DestroyImmediate(b.Graph);
				Object.DestroyImmediate(terrain);
				Object.DestroyImmediate(data);
			}
		}
	}
}
