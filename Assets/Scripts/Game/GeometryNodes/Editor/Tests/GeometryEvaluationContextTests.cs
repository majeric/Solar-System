using NUnit.Framework;
using UnityEngine;
using GeometryNodes;
using static GeometryNodes.Editor.GeometryNodesTests;

namespace Heliopause.GeometryNodes.Editor
{
	/// What a streamed place hands a whole evaluation instead of the landscape test scene's colliders and map: the
	/// evaluation-wide ground (FoundationNode.GroundContext) and Biome At's pluggable source
	public partial class HeliopauseNodesTests
	{
		[Test]
		public void FoundationWithNoGroundInputSettlesOnTheEvaluationWideGround()
		{
			// Flat ground 7.5 m up, made by a graph of its own
			Geometry ground = Run(g => g.Output(g.Node("Geometry/Transform").Set("Translation", new Vector3(0, 7.5f, 0))
				.From(g.Node("Mesh/Grid").Set("Size X", 40f).Set("Size Y", 40f), "Mesh", "Geometry"))).Geometry;
			// Far above everything, so no collider is in play: a cast at the scene finds nothing there
			Matrix4x4 far = Matrix4x4.Translate(new Vector3(0, 5e5f, 0));
			GraphBuilder b = FoundationGraph();
			try
			{
				GraphResult bare = new GraphEvaluator { LocalToWorld = far }.Run(b.Graph, null);
				Assert.IsTrue(bare.Ok, string.Join("; ", bare.Errors));
				Assert.AreEqual(false, bare.Outputs["Hit"], "with no ground set there is nothing under it");

				GraphEvaluator evaluator = new GraphEvaluator { LocalToWorld = far, Context = GraphContext.With(null, FoundationNode.GroundContext, ground) };
				GraphResult r = evaluator.Run(b.Graph, null);
				Assert.IsTrue(r.Ok, string.Join("; ", r.Errors));
				Assert.AreEqual(true, r.Outputs["Hit"], "the evaluation-wide ground is found");
				Assert.AreEqual(7.5f, (float)r.Outputs["Base"], 1e-3f, "and stood on");
				Assert.AreEqual(7.5f - 0.3f, r.Geometry.Bounds().min.y, 1e-3f, "the plinth 0.3 m into it");
			}
			finally
			{
				Object.DestroyImmediate(b.Graph);
			}
		}

		[Test]
		public void BiomeAtAnswersFromAnInstalledSourceAndRestoresTheDefault()
		{
			GraphBuilder b = GraphBuilder.New();
			GraphBuilder.NodeRef grid = b.Node("Mesh/Grid").Set("Size X", 400f).Set("Size Y", 400f).Set("Vertices X", 5).Set("Vertices Y", 5);
			GraphBuilder.NodeRef biome = b.Node("Terrain/Biome At");
			b.Output(b.Node("Attribute/Store Named Attribute").Setting("Type", "Int").Set("Name", "biome").From(grid, "Mesh", "Geometry").From(biome, "Biome", "Value"));
			// The graph stands 1 km along x: the source sees the world, so every point reads east
			Matrix4x4 placed = Matrix4x4.Translate(new Vector3(1000, 0, 0));
			try
			{
				BiomeAtNode.Source = (p, toWorld) => toWorld.MultiplyPoint3x4(p).x > 0 ? 7 : 3;
				GraphResult installed = new GraphEvaluator { LocalToWorld = placed }.Run(b.Graph, null);
				Assert.IsTrue(installed.Ok, string.Join("; ", installed.Errors));
				foreach (int value in installed.Geometry.Mesh.PointAttrs.Get("biome").Ints())
				{
					Assert.AreEqual(7, value, "read from the installed source, in world space");
				}

				BiomeAtNode.Source = null;
				GraphResult restored = b.Graph.Evaluate();
				Assert.IsTrue(restored.Ok, string.Join("; ", restored.Errors));
				int[] values = restored.Geometry.Mesh.PointAttrs.Get("biome").Ints();
				for (int i = 0; i < values.Length; i++)
				{
					Vector3 p = restored.Geometry.Mesh.Positions[i];
					Assert.AreEqual((int)LandscapeMap.At(p.x, p.z), values[i], "back on LandscapeMap");
				}
			}
			finally
			{
				BiomeAtNode.Source = null;
				Object.DestroyImmediate(b.Graph);
			}
		}
	}
}
