using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes.Editor
{
	public partial class HeliopauseNodesTests
	{
		/// The prop graphs built fresh in memory from PropGraphs (the saved assets may be older than the code)
		private static Dictionary<string, GeometryGraph> _propGraphs;

		private static Dictionary<string, GeometryGraph> PropGraphSet => _propGraphs ??= PropGraphs.CreateAll(save: false);

		/// Each prop's triangle budget, height range (m) and widest plan size (m); wild graphs are all unit high
		/// and under 300 triangles, light enough to scatter in thousands
		private static readonly Dictionary<string, (int Budget, float MinHeight, float MaxHeight, float MaxWidth)> PropSizes = new()
		{
			["Terraced Planter Seat"] = (500, 1.23f, 1.25f, 3.61f),
			["Garden Retaining Wall"] = (100, 0.93f, 0.95f, 3.61f),
			["Lamp"] = (400, 4.4f, 4.5f, 1),
			["Bench"] = (300, 0.85f, 0.95f, 2.2f),
			["Bin"] = (150, 0.8f, 0.85f, 0.6f),
			["Planter"] = (300, 1.1f, 1.45f, 1.9f),
			["Fingerpost"] = (250, 2.45f, 2.6f, 2),
			["Cafe Table"] = (450, 0.75f, 2.6f, 2.7f),
			["Picnic Table"] = (250, 0.75f, 0.8f, 1.9f),
			["Kiosk"] = (900, 4.1f, 4.25f, 6.3f),
			["Canopy"] = (700, 4.0f, 4.6f, 25),
			["Shuttle Stop"] = (350, 2.9f, 3.2f, 5.5f),
			["Hedge"] = (400, 0.8f, 1.25f, 6.3f),
			["Rowboat"] = (350, 0.4f, 0.5f, 5),
			["Sailboat"] = (350, 6.5f, 9.5f, 8.6f),
		};

		/// Props that are the same whatever the seed
		private static readonly string[] SameEverySeed = { "Terraced Planter Seat", "Garden Retaining Wall", "Lamp", "Bin", "Picnic Table", "Kiosk", "Shuttle Stop" };

		private const int WildTriangleBudget = 300;

		private static MeshData PropFromGraph(string name, int seed, Dictionary<string, object> extra = null)
		{
			Dictionary<string, object> parameters = new Dictionary<string, object> { ["Seed"] = seed };
			if (extra != null)
			{
				foreach (KeyValuePair<string, object> kv in extra)
				{
					parameters[kv.Key] = kv.Value;
				}
			}
			GraphResult r = PropGraphSet[name].Evaluate(parameters);
			Assert.IsTrue(r.Ok, $"{name} {seed}: " + string.Join("; ", r.Errors));
			Assert.IsNotNull(r.Geometry.Mesh, name + " made no mesh");
			Assert.IsTrue(r.Geometry.Instances == null || r.Geometry.Instances.Count == 0, name + " left instances unrealised");
			return r.Geometry.Mesh;
		}

		[Test]
		public void EveryPropAndWildGraphIsItsSizeWithinItsBudget()
		{
			Assert.AreEqual(PropGraphs.Props.Length + PropGraphs.Wild.Length, PropGraphSet.Count);
			List<string> report = new List<string>();
			foreach (string name in PropGraphs.Props.Concat(PropGraphs.Wild))
			{
				bool wild = PropGraphs.Wild.Contains(name);
				for (int seed = 1; seed <= 3; seed++)
				{
					MeshData m = PropFromGraph(name, seed);
					int triangles = TreeWriter.Triangles(m);
					Bounds bounds = new Geometry { Mesh = m }.Bounds();
					if (seed == 1)
					{
						report.Add($"{name}: {triangles} tris, {bounds.size.x:0.##} x {bounds.size.y:0.##} x {bounds.size.z:0.##}");
					}
					bool boat = name.EndsWith("boat");
					if (wild)
					{
						Assert.LessOrEqual(triangles, WildTriangleBudget, $"{name} {seed}: over budget");
						Assert.AreEqual(1f, bounds.max.y, 1e-3f, $"{name} {seed}: top");
						Assert.That(bounds.min.y, Is.InRange(-0.3f, 0.01f), $"{name} {seed}: stands on the ground");
						Assert.Less(new Vector2(bounds.center.x, bounds.center.z).magnitude, 0.6f * Mathf.Max(bounds.size.x, bounds.size.z), $"{name} {seed}: roughly centred");
					}
					else
					{
						(int budget, float low, float high, float width) = PropSizes[name];
						Assert.LessOrEqual(triangles, budget, $"{name} {seed}: over budget");
						Assert.That(bounds.max.y, Is.InRange(low, high), $"{name} {seed}: height");
						Assert.LessOrEqual(Mathf.Max(bounds.size.x, bounds.size.z), width, $"{name} {seed}: width");
						if (boat)
						{
							Assert.That(bounds.min.y, Is.InRange(-0.32f, -0.25f), $"{name} {seed}: keel below the waterline");
						}
						else
						{
							Assert.That(bounds.min.y, Is.InRange(-0.01f, 0.01f), $"{name} {seed}: stands on y = 0");
						}
					}

					Color[] colours = m.FaceAttrs.Get("color")?.Colors();
					Assert.IsNotNull(colours, name + ": no colours");
					for (int f = 0; f < m.FaceCount; f++)
					{
						Assert.IsFalse(float.IsNaN(m.FaceNormal(f).x), $"{name} {seed}: degenerate face {f}");
					}
				}
			}

			Debug.Log("Props and wild graphs:\n" + string.Join("\n", report));
		}

		[Test]
		public void PropsAreTheSameForASeedAndDifferBetweenSeeds()
		{
			foreach (string name in PropGraphs.Props.Concat(PropGraphs.Wild))
			{
				MeshData a = PropFromGraph(name, 2);
				MeshData again = PropFromGraph(name, 2);
				Assert.AreEqual(a.Positions, again.Positions, name + ": not repeatable");
				if (SameEverySeed.Contains(name))
				{
					continue;
				}
				bool differs = false;
				for (int seed = 3; seed <= 5 && !differs; seed++)
				{
					MeshData b = PropFromGraph(name, seed);
					differs = a.PointCount != b.PointCount;
					for (int i = 0; !differs && i < a.PointCount; i++)
					{
						differs = (a.Positions[i] - b.Positions[i]).sqrMagnitude > 1e-6f;
					}
				}

				Assert.IsTrue(differs, name + ": seeds 2 to 5 made the same shape");
			}
		}

		[Test]
		public void TheLampHasARealLightUnderItsLantern()
		{
			GraphResult r = PropGraphSet["Lamp"].Evaluate(new Dictionary<string, object> { ["Seed"] = 1 });
			Assert.IsTrue(r.Ok, string.Join("; ", r.Errors));
			List<PointLightData> lights = r.Geometry.AllLights();
			Assert.AreEqual(1, lights.Count, "one light");
			Assert.That(lights[0].Position.y, Is.InRange(4.0f, 4.39f), "under the halo");
			Assert.Greater(lights[0].Range, 5f);
			// The lantern is glass (alpha 0), facing down
			MeshData m = r.Geometry.Mesh;
			Color[] colours = m.FaceAttrs.Get("color").Colors();
			int lanternDown = Enumerable.Range(0, m.FaceCount).Count(f => colours[f].a < 0.01f && m.FaceNormal(f).y < -0.9f);
			Assert.AreEqual(1, lanternDown, "one lantern face looking down");
		}

		[Test]
		public void PropColourInputsPaintTheirMainPartAndPlantsAreDappled()
		{
			Color magenta = new Color(1, 0, 1);
			foreach (string name in PropGraphs.Props.Concat(PropGraphs.Wild))
			{
				GeometryGraph graph = PropGraphSet[name];
				if (graph.Input("Colour") != null)
				{
					// Some seeds leave a part out (a café table's parasol): any of four will do
					int painted = 0;
					for (int seed = 1; seed <= 4; seed++)
					{
						MeshData m = PropFromGraph(name, seed, new Dictionary<string, object> { ["Colour"] = magenta });
						painted += m.FaceAttrs.Get("color").Colors().Count(c => Mathf.Abs(c.r - 1) < 0.01f && c.g < 0.01f && Mathf.Abs(c.b - 1) < 0.01f);
					}

					Assert.Greater(painted, 0, name + ": Colour paints nothing");
				}

				if (!PropGraphs.Wild.Contains(name))
				{
					continue;
				}
				MeshData plant = PropFromGraph(name, 1);
				int[] slots = plant.FaceAttrs.Get("material")?.Ints();
				Assert.IsNotNull(slots, name + ": no material slots");
				Assert.IsTrue(slots.All(s => s == 1), name + ": not all on the dappled plants slot");
			}
		}
	}
}
