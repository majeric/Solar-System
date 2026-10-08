using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes.Editor
{
	public partial class HeliopauseNodesTests
	{
		/// The wild tree graphs built fresh in memory from WildTreeGraphs (the saved assets may be older than the code)
		private static Dictionary<string, GeometryGraph> _wildTreeGraphs;

		private static Dictionary<string, GeometryGraph> WildTreeGraphSet => _wildTreeGraphs ??= WildTreeGraphs.CreateAll(save: false);

		private static readonly Dictionary<(string, int), MeshData> WildTreeMeshes = new();

		private static MeshData WildTreeFromGraph(string style, int seed)
		{
			if (WildTreeMeshes.TryGetValue((style, seed), out MeshData cached))
			{
				return cached;
			}
			GraphResult r = WildTreeGraphSet[style].Evaluate(new Dictionary<string, object> { ["Seed"] = seed });
			Assert.IsTrue(r.Ok, $"{style} {seed}: " + string.Join("; ", r.Errors));
			Assert.IsNotNull(r.Geometry.Mesh, style + " made no mesh");
			Assert.IsTrue(r.Geometry.Instances == null || r.Geometry.Instances.Count == 0, style + " left instances unrealised");
			WildTreeMeshes[(style, seed)] = r.Geometry.Mesh;
			return r.Geometry.Mesh;
		}

		private static Bounds WildTreeBounds(MeshData m)
		{
			Bounds b = new Bounds(m.Positions[0], Vector3.zero);
			foreach (Vector3 p in m.Positions)
			{
				b.Encapsulate(p);
			}
			return b;
		}

		/// How far out from the upright axis the tree reaches between two heights (0 if nothing is there)
		private static float WildTreeRadius(MeshData m, float y0, float y1) =>
			m.Positions.Where(p => p.y >= y0 && p.y <= y1).Select(p => new Vector2(p.x, p.z).magnitude).DefaultIfEmpty(0).Max();

		[Test]
		public void EveryWildTreeStandsOnTheOriginAtUnitHeightWithinItsBudget()
		{
			Assert.AreEqual(WildTreeGraphs.Styles.Length, WildTreeGraphSet.Count);
			foreach (string style in WildTreeGraphs.Styles)
			{
				for (int seed = 1; seed <= 2; seed++)
				{
					MeshData m = WildTreeFromGraph(style, seed);
					int triangles = Triangles(m);
					Assert.LessOrEqual(triangles, WildTreeGraphs.BudgetTriangles, $"{style} {seed}: {triangles} triangles");
					Assert.GreaterOrEqual(triangles, 150, $"{style} {seed}: only {triangles} triangles (a part missing?)");
					Bounds b = WildTreeBounds(m);
					Assert.AreEqual(0, b.min.y, 0.005f, $"{style} {seed}: its foot isn't on the ground");
					Assert.AreEqual(1, b.max.y, 0.005f, $"{style} {seed}: not unit height");
					float width = Mathf.Max(b.size.x, b.size.z);
					Assert.Less(width, 2.2f, $"{style} {seed}: {width:F2} wide");
					Assert.Less(WildTreeRadius(m, 0, 0.02f), 0.4f, $"{style} {seed}: its foot isn't near the origin");
				}
			}
		}

		/// Each species' silhouette, the thing you'd know it by from the air, in numbers (unit height)
		[Test]
		public void EveryWildTreeHasItsSilhouette()
		{
			foreach (string style in WildTreeGraphs.Styles)
			{
				for (int seed = 1; seed <= 2; seed++)
				{
					MeshData m = WildTreeFromGraph(style, seed);
					Bounds b = WildTreeBounds(m);
					float width = Mathf.Max(b.size.x, b.size.z);
					string at = $"{style} {seed}: ";
					switch (style)
					{
						case "Maple":
						case "Autumn Maple":
							Assert.That(width, Is.InRange(0.7f, 1.2f), at + $"a round crown, not {width:F2} wide");
							Assert.Greater(WildTreeRadius(m, 0.55f, 0.65f), 0.3f, at + "the crown isn't round and full at its middle");
							break;
						case "Copper Beech":
							Assert.Greater(width, 1.2f, at + $"a big dome, not {width:F2} wide");
							break;
						case "Larch":
						case "Blue Spruce":
							Assert.Less(width, style == "Larch" ? 0.55f : 0.8f, at + $"too wide for a conifer ({width:F2})");
							Assert.Greater(WildTreeRadius(m, 0.2f, 0.35f), WildTreeRadius(m, 0.75f, 0.9f) * 1.5f, at + "not a cone, wide below and narrow above");
							break;
						case "Italian Cypress":
							Assert.Less(width, 0.22f, at + $"a narrow column, not {width:F2} wide");
							break;
						case "Olive":
							Assert.Greater(width, 1.1f, at + $"a low, wide tree, not {width:F2} wide");
							break;
						case "Acacia":
							Assert.Greater(width, 1.4f, at + $"a wide umbrella, not {width:F2} wide");
							Assert.Less(WildTreeRadius(m, 0.4f, 0.55f), 0.3f, at + "foliage under the umbrella");
							Assert.Greater(WildTreeRadius(m, 0.78f, 0.9f), 0.6f, at + "the umbrella isn't flat and wide at the top");
							break;
						case "Baobab":
							Assert.Greater(WildTreeRadius(m, 0.2f, 0.35f), 0.13f, at + "the bottle trunk isn't fat");
							Assert.Less(width, 1, at + $"its crown should be small ({width:F2} wide)");
							break;
						case "Kapok":
							Assert.Less(WildTreeRadius(m, 0.35f, 0.6f), 0.06f, at + "the trunk isn't bare and slender");
							Assert.Greater(WildTreeRadius(m, 0, 0.04f), 0.08f, at + "no buttresses at the foot");
							Assert.Greater(width, 0.75f, at + $"the crown isn't broad ({width:F2})");
							break;
						case "Krummholz":
							float lean = m.Positions.Where(p => p.y > 0.6f).Select(p => p.x).DefaultIfEmpty(0).Average();
							Assert.Greater(lean, 0.08f, at + "not bent downwind");
							break;
					}
				}
			}
		}

		[Test]
		public void EveryWildTreeHasItsColours()
		{
			foreach (string style in WildTreeGraphs.Styles)
			{
				Mesh near = WildTreeGraphs.BakeNear(WildTreeGraphSet[style], 1, style);
				try
				{
					Color[] colours = near.colors;
					Assert.AreEqual(near.vertexCount, colours.Length, style + ": no vertex colours");
					Assert.IsFalse(colours.Any(c => c.r > 0.99f && c.g > 0.99f && c.b > 0.99f), style + ": some faces were left white (uncoloured)");
					Assert.IsTrue(colours.Any(c => WildTreeClose(c, WildTreeGraphs.Leaves[style], 0.12f)), style + ": none of its leaf colour");
					if (WildTreeGraphs.Accents.TryGetValue(style, out (string Input, Color Colour) accent))
					{
						Assert.IsTrue(colours.Any(c => WildTreeClose(c, accent.Colour, 0.15f)), $"{style}: none of its {accent.Input.ToLowerInvariant()}");
					}
				}
				finally
				{
					Object.DestroyImmediate(near);
				}
			}
		}

		private static bool WildTreeClose(Color a, Color b, float tolerance) =>
			Mathf.Abs(a.r - b.r) < tolerance && Mathf.Abs(a.g - b.g) < tolerance && Mathf.Abs(a.b - b.b) < tolerance;

		[Test]
		public void WildTreesGrowDifferentlyBySeed()
		{
			foreach (string style in WildTreeGraphs.Styles)
			{
				MeshData a = WildTreeFromGraph(style, 1);
				MeshData b = WildTreeFromGraph(style, 2);
				bool same = a.PointCount == b.PointCount && Enumerable.Range(0, a.PointCount).All(k => (a.Positions[k] - b.Positions[k]).sqrMagnitude < 1e-8f);
				Assert.IsFalse(same, style + ": seeds 1 and 2 are the same tree");
			}
		}

		[Test]
		public void BakedWildTreesKeepTheirSilhouetteInACheapStandIn()
		{
			foreach (string style in WildTreeGraphs.Styles)
			{
				Mesh near = WildTreeGraphs.BakeNear(WildTreeGraphSet[style], 2, style);
				Mesh far = WildTreeGraphs.BakeFar(near, style + " far");
				try
				{
					Assert.AreEqual(0, near.bounds.min.y, 0.005f, style + ": the baked foot isn't at the origin");
					Assert.AreEqual(1, near.bounds.max.y, 0.005f, style + ": the baked tree isn't unit height");
					Assert.LessOrEqual(near.triangles.Length / 3, WildTreeGraphs.BudgetTriangles, style);
					Assert.LessOrEqual(far.triangles.Length / 3, WildTreeGraphs.FarBudgetTriangles, style + ": the stand-in is too heavy");
					Assert.AreEqual(1, far.bounds.max.y, 0.01f, style + ": the stand-in isn't the tree's height");
					// (reach from the trunk's axis, not the bounding box: a round stand-in reaches a conifer's diagonal tips;
					// a hexagon's corners stand a little proud of its sides, so up to 15% beyond)
					float nearReach = near.vertices.Max(p => new Vector2(p.x, p.z).magnitude);
					float farReach = far.vertices.Max(p => new Vector2(p.x, p.z).magnitude);
					Assert.That(farReach / nearReach, Is.InRange(0.7f, 1.15f), $"{style}: the stand-in reaches {farReach:F2} out, the tree {nearReach:F2}");
					Assert.IsFalse(far.colors.Any(c => c.r > 0.99f && c.g > 0.99f && c.b > 0.99f), style + ": the stand-in has white faces");
				}
				finally
				{
					Object.DestroyImmediate(near);
					Object.DestroyImmediate(far);
				}
			}
		}

		[Test]
		public void WildTreePrototypesAreNamedForTheirSpecies()
		{
			HashSet<string> names = new HashSet<string>();
			foreach (string style in WildTreeGraphs.Styles)
			{
				for (int seed = 1; seed <= 2; seed++)
				{
					string name = WildTreeGraphs.PrototypeName(style, seed);
					Assert.IsTrue(Regex.IsMatch(name, @"^WildTree_[A-Za-z]+_\d+$"), name);
					Assert.IsTrue(names.Add(name), name + " twice");
				}
				Assert.IsTrue(WildTreeGraphs.Leaves.ContainsKey(style) && WildTreeGraphs.ShownHeight.ContainsKey(style) && WildTreeGraphs.TrunkRadius.ContainsKey(style),
					style + ": missing from a table");
			}
			Assert.AreEqual("WildTree_AutumnMaple_2", WildTreeGraphs.PrototypeName("Autumn Maple", 2));
		}
	}
}
