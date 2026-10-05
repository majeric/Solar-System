using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace GeometryNodes.Editor
{
	/// The examples scene's render set apart, and Lloyd Relax (the game's examples' tests: GeometryGameExamplesTests)
	public partial class GeometryNodesTests
	{
		public static List<Vector3> RandomSeeds(int count, float half, int seed)
		{
			var list = new List<Vector3>();
			for (var i = 0; i < count; i++)
			{
				list.Add(new Vector3(GeoRandom.Range(i, seed, -half, half), 0, GeoRandom.Range(i, seed, -half, half, 1)));
			}
			return list;
		}

		private static float AreaSpread(List<Vector3> seeds, List<Vector2> boundary)
		{
			var cells = VoronoiRegionsNode.Cells(seeds, boundary, 0, 0, out _);
			var areas = Enumerable.Range(0, cells.FaceCount).Select(f => RegionOps.SignedArea(RegionOps.FacePolygon(cells, f))).ToList();
			var mean = areas.Average();
			return Mathf.Sqrt(areas.Select(a => (a - mean) * (a - mean)).Average()) / mean;
		}

		[Test]
		public void ExamplesRenderStandsItsSceneApartWithTheOtherScenesLightsOff()
		{
			// The other scene's light first: a new scene becomes the active one, where new objects go
			var elsewhere = new GameObject("Examples render test light", typeof(Light));
			var scene = UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene, UnityEditor.SceneManagement.NewSceneMode.Additive);
			try
			{
				var root = new GameObject("Examples render test root");
				UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
				root.transform.position = new Vector3(1, 2, 3);
				var own = new GameObject("Examples render test sun", typeof(Light));
				UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(own, scene);
				// SetApart switches off every other open scene's lights, the main scene's sun included: put them back
				// even if an assert fails. A failed run once left the open LargeSolarSystem with its sun and its
				// shadow caster off, and the whole game unlit (2026-10-04)
				var restore = GeometryNodesExamples.SetApart(scene, GeometryNodesExamples.RenderOffset);
				var restored = false;
				try
				{
					AssertNear(new Vector3(1, 2, 3) + GeometryNodesExamples.RenderOffset, root.transform.position, 1e-3f, "the scene's roots stand off");
					Assert.IsFalse(elsewhere.GetComponent<Light>().enabled, "another scene's light is off");
					Assert.IsTrue(own.GetComponent<Light>().enabled, "its own sun still shines");
					restore();
					restored = true;
				}
				finally
				{
					if (!restored)
					{
						restore();
					}
				}

				AssertNear(new Vector3(1, 2, 3), root.transform.position, 1e-3f, "and back after");
				Assert.IsTrue(elsewhere.GetComponent<Light>().enabled, "the other scene's light back on");
			}
			finally
			{
				Object.DestroyImmediate(elsewhere);
				UnityEditor.SceneManagement.EditorSceneManager.CloseScene(scene, true);
			}
		}

		[Test]
		public void LloydRelaxSpreadsCellsEvenly()
		{
			var boundary = new List<Vector2> { new(-20, -20), new(20, -20), new(20, 20), new(-20, 20) };
			var seeds = RandomSeeds(60, 20, 5);
			var before = AreaSpread(seeds, boundary);
			for (var i = 0; i < 5; i++)
			{
				LloydRelaxNode.Step(seeds, boundary, 0);
			}
			var after = AreaSpread(seeds, boundary);
			Debug.Log($"Lloyd relax: cell area spread {before:0.00} -> {after:0.00}");
			Assert.Less(after, before * 0.5f, "the cells even out");
			Assert.IsTrue(seeds.All(p => Mathf.Abs(p.x) <= 20 && Mathf.Abs(p.z) <= 20), "the points stay inside");

			// Through the node: the same points, their count and attributes kept
			var b = GraphBuilder.New();
			try
			{
				var where = b.Node("Input/Random Value").Setting("Type", "Vector").Set("Min Vector", new Vector3(-20, 0, -20)).Set("Max Vector", new Vector3(20, 0, 20));
				var points = b.Node("Mesh/Points").Set("Count", 60).From(where, "Value", "Position");
				var tagged = b.Node("Attribute/Store Named Attribute").Setting("Type", "Int").Setting("Domain", "Point").Set("Name", "tag").Set("Value", 7).From(points, "Points", "Geometry");
				b.Output(b.Node("Region/Lloyd Relax").Set("Boundary Size", new Vector3(40, 0, 40)).Set("Iterations", 5).From(tagged, "Geometry", "Points"), "Points");
				var r = b.Graph.Evaluate();
				Assert.IsTrue(r.Ok, string.Join("; ", r.Errors));
				Assert.AreEqual(60, r.Geometry.Count(Domain.Point));
				Assert.IsTrue(r.Geometry.Attributes(Domain.Point).Get("tag").Ints().All(v => v == 7), "attributes kept");
				Assert.Less(AreaSpread(r.Geometry.Positions(Domain.Point).ToList(), boundary), before * 0.5f);
			}
			finally { GeometryGraph.Free(b.Graph); }
		}
	}
}
