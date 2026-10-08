using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes.Editor
{
	public partial class HeliopauseNodesTests
	{
		/// The bush graphs built fresh in memory from BushGraphs (the saved assets may be older than the code)
		private static Dictionary<string, GeometryGraph> _bushGraphs;

		private static Dictionary<string, GeometryGraph> BushGraphSet => _bushGraphs ??= BushGraphs.CreateAll(save: false);

		private static MeshData BushFromGraph(string style, int seed)
		{
			GraphResult r = BushGraphSet[style].Evaluate(new Dictionary<string, object> { ["Seed"] = seed });
			Assert.IsTrue(r.Ok, $"{style} {seed}: " + string.Join("; ", r.Errors));
			Assert.IsNotNull(r.Geometry.Mesh, style + " made no mesh");
			Assert.IsTrue(r.Geometry.Instances == null || r.Geometry.Instances.Count == 0, style + " left instances unrealised");
			return r.Geometry.Mesh;
		}

		[Test]
		public void EveryBushStandsOnTheOriginAtUnitHeightWithinItsBudget()
		{
			Assert.AreEqual(BushGraphs.Styles.Length, BushGraphSet.Count);
			foreach (string style in BushGraphs.Styles)
			{
				for (int seed = 1; seed <= 3; seed++)
				{
					MeshData m = BushFromGraph(style, seed);
					int triangles = Triangles(m);
					Assert.LessOrEqual(triangles, BushGraphs.BudgetTriangles, $"{style} {seed}: {triangles} triangles");
					Assert.GreaterOrEqual(triangles, 100, $"{style} {seed}: only {triangles} triangles (a part missing?)");
					Bounds b = new Bounds(m.Positions[0], Vector3.zero);
					foreach (Vector3 p in m.Positions)
					{
						b.Encapsulate(p);
					}
					Assert.AreEqual(0, b.min.y, 0.005f, $"{style} {seed}: its foot isn't on the ground");
					Assert.AreEqual(1, b.max.y, 0.005f, $"{style} {seed}: not unit height");
					float width = Mathf.Max(b.size.x, b.size.z);
					Assert.Greater(width, 0.3f, $"{style} {seed}: only {width:F2} wide (a juniper's column is the narrowest)");
					Assert.Less(width, 4, $"{style} {seed}: {width:F2} wide");
					Assert.Less(new Vector2(b.center.x, b.center.z).magnitude, width * 0.2f, $"{style} {seed}: not centred on the origin ({b.center})");
				}
			}
		}

		[Test]
		public void EveryBushHasItsColours()
		{
			foreach (string style in BushGraphs.Styles)
			{
				Mesh near = BushGraphs.BakeNear(BushGraphSet[style], 1, style);
				try
				{
					Color[] colours = near.colors;
					Assert.AreEqual(near.vertexCount, colours.Length, style + ": no vertex colours");
					Assert.IsFalse(colours.Any(c => c.r > 0.99f && c.g > 0.99f && c.b > 0.99f), style + ": some faces were left white (uncoloured)");
					Color leaf = BushGraphs.Leaves[style];
					Assert.IsTrue(colours.Any(c => Close(c, leaf, 0.12f)), style + ": none of its leaf colour");
					if (BushGraphs.Accents.TryGetValue(style, out (string Input, Color Colour) accent))
					{
						Assert.IsTrue(colours.Any(c => Close(c, accent.Colour, 0.15f)), $"{style}: none of its {accent.Input.ToLowerInvariant()}");
					}
				}
				finally
				{
					Object.DestroyImmediate(near);
				}
			}
		}

		private static bool Close(Color a, Color b, float tolerance) =>
			Mathf.Abs(a.r - b.r) < tolerance && Mathf.Abs(a.g - b.g) < tolerance && Mathf.Abs(a.b - b.b) < tolerance;

		[Test]
		public void BushesGrowDifferentlyBySeed()
		{
			foreach (string style in BushGraphs.Styles)
			{
				MeshData a = BushFromGraph(style, 1);
				MeshData b = BushFromGraph(style, 2);
				bool same = a.PointCount == b.PointCount && Enumerable.Range(0, a.PointCount).All(k => (a.Positions[k] - b.Positions[k]).sqrMagnitude < 1e-8f);
				Assert.IsFalse(same, style + ": seeds 1 and 2 are the same bush");
			}
		}

		[Test]
		public void BakedBushesStandOnTheOriginWithACheapStandIn()
		{
			foreach (string style in BushGraphs.Styles)
			{
				Mesh near = BushGraphs.BakeNear(BushGraphSet[style], 2, style);
				Mesh far = BushGraphs.BakeFar(near, style + " far");
				try
				{
					Assert.AreEqual(0, near.bounds.min.y, 0.005f, style + ": the baked foot isn't at the origin");
					Assert.AreEqual(1, near.bounds.max.y, 0.005f, style + ": the baked bush isn't unit height");
					Assert.LessOrEqual(near.triangles.Length / 3, BushGraphs.BudgetTriangles, style);
					Assert.LessOrEqual(far.triangles.Length / 3, 40, style + ": the stand-in is too heavy");
					Assert.AreEqual(1, far.bounds.max.y, 0.01f, style + ": the stand-in isn't the bush's height");
					Assert.Greater(far.bounds.size.x, near.bounds.size.x * 0.6f, style + ": the stand-in is much narrower than the bush");
				}
				finally
				{
					Object.DestroyImmediate(near);
					Object.DestroyImmediate(far);
				}
			}
		}
	}
}
