using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes.Editor
{
	public partial class HeliopauseNodesTests
	{
		/// The water graphs built fresh in memory from WaterGraphs (the saved assets may be older than the code)
		private static Dictionary<string, GeometryGraph> _waterGraphs;

		private static Dictionary<string, GeometryGraph> WaterGraphSet => _waterGraphs ??= WaterGraphs.CreateAll(save: false);

		/// Each water graph's triangle budget with its default inputs (curve-driven ones on their default curve)
		private static readonly Dictionary<string, int> WaterBudgets = new()
		{
			["Waterfall"] = 3000, ["Jetty"] = 1500, ["Moored Boats"] = 3000, ["Marsh Boardwalk"] = 3000, ["Island"] = 9000, ["Hedgerow"] = 7000,
			["Shore Pebbles"] = 3500,
		};

		/// The curve-driven water graphs, and how far from their curve (in plan) their geometry may reach
		private static readonly Dictionary<string, float> WaterReach = new()
		{
			["Moored Boats"] = 6 + 4.5f, ["Marsh Boardwalk"] = 5.6f, ["Hedgerow"] = 5.5f, ["Shore Pebbles"] = 1.9f,
		};

		[Test]
		public void EveryWaterGraphBuildsForSeedsOneToThreeWithinItsBudget()
		{
			Assert.AreEqual(WaterGraphs.Names.Length, WaterGraphSet.Count);
			List<string> report = new List<string>();
			foreach (string name in WaterGraphs.Names)
			{
				for (int seed = 1; seed <= 3; seed++)
				{
					MeshData m = ContentMesh(WaterGraphSet[name], name, new Dictionary<string, object> { ["Seed"] = seed });
					int triangles = TreeWriter.Triangles(m);
					Bounds bounds = new Geometry { Mesh = m }.Bounds();
					if (seed == 1)
					{
						report.Add($"{name}: {triangles} tris, {bounds.size.x:0.#} x {bounds.size.y:0.#} x {bounds.size.z:0.#}");
					}
					Assert.LessOrEqual(triangles, WaterBudgets[name], $"{name} {seed}: over budget");
					CheckContentFaces(m, $"{name} {seed}");
				}
			}

			Debug.Log("Water graphs:\n" + string.Join("\n", report));
		}

		[Test]
		public void CurveDrivenWaterGraphsFollowTheirCurve()
		{
			Geometry path = BentPath(0);
			foreach (KeyValuePair<string, float> kv in WaterReach)
			{
				MeshData m = ContentMesh(WaterGraphSet[kv.Key], kv.Key, new Dictionary<string, object> { ["Seed"] = 2, ["Curve"] = path });
				CheckFollows(m, path.Curves, kv.Value, kv.Key, kv.Key != "Moored Boats");
			}

			// The boardwalk's deck stands Height above its curve; the pebbles lie on it
			MeshData walk = ContentMesh(WaterGraphSet["Marsh Boardwalk"], "Marsh Boardwalk", new Dictionary<string, object> { ["Seed"] = 1, ["Curve"] = path, ["Height"] = 0.8f });
			Assert.Less(walk.Positions.Min(p => p.y), -1, "posts reach into the ground");
			Bounds pebbles = new Geometry { Mesh = ContentMesh(WaterGraphSet["Shore Pebbles"], "Shore Pebbles", new Dictionary<string, object> { ["Seed"] = 1, ["Curve"] = path }) }.Bounds();
			Assert.That(pebbles.max.y, Is.InRange(0.02f, 0.3f), "pebbles lie on the shore");
		}

		[Test]
		public void TheWaterfallFallsFromStartToEnd()
		{
			Vector3 start = new Vector3(10, 30, 5);
			Vector3 end = new Vector3(10, 2, 15);
			MeshData m = ContentMesh(WaterGraphSet["Waterfall"], "Waterfall", new Dictionary<string, object> { ["Seed"] = 1, ["Start"] = start, ["End"] = end, ["Width"] = 4f });
			Bounds bounds = new Geometry { Mesh = m }.Bounds();
			Assert.That(bounds.max.y, Is.InRange(29.5f, 31.5f), "from the lip");
			Assert.That(bounds.min.y, Is.InRange(0.5f, 2), "into the pool");
			Assert.That(bounds.center.x, Is.InRange(7, 13), "centred on the fall");
			// Water faces (the pool, alpha 0) lie at End's height
			Color[] colours = m.FaceAttrs.Get("color").Colors();
			Assert.Greater(Enumerable.Range(0, m.FaceCount).Count(f => colours[f].a < 0.01f && Mathf.Abs(m.FaceCentre(f).y - 2) < 0.2f), 0, "a pool at the bottom");
		}

		[Test]
		public void TheJettyRunsOutItsLengthAndTheIslandStandsInTheWater()
		{
			Bounds jetty = new Geometry { Mesh = ContentMesh(WaterGraphSet["Jetty"], "Jetty", new Dictionary<string, object> { ["Seed"] = 1, ["Length"] = 15f }) }.Bounds();
			Assert.That(jetty.max.z, Is.InRange(15, 16), "its length out along +z");
			Assert.Less(jetty.min.y, -2, "posts down into the water");
			MeshData island = ContentMesh(WaterGraphSet["Island"], "Island", new Dictionary<string, object> { ["Seed"] = 1, ["Radius"] = 14f });
			Bounds bounds = new Geometry { Mesh = island }.Bounds();
			Assert.Less(Mathf.Max(bounds.size.x, bounds.size.z), 2 * 14 * 1.2f, "its size");
			Assert.Greater(bounds.max.y, 8, "trees on it");
			Assert.Less(bounds.min.y, 0, "its rim under the water");
		}
	}
}
