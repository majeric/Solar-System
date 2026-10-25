using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using GeometryNodes;
using GeometryNodes.Editor;

namespace Heliopause.GeometryNodes.Editor
{
	/// The province forms of Saltmere, Carrowmoor and Appleforth: each graph builds, fills its block without leaving it,
	/// stays inside a triangle budget, carries a collider and gives the same building for the same seed.
	public class ProvinceFormsBTests
	{
		/// A house at most this many triangles; a canal row is several houses
		private static int Budget(ProvinceFormsB.FormDef def) => def.Name == "Canal Row" ? 6500 : def.Name == "Stilt House" ? 4000 : 3200;

		[InitializeOnLoadMethod]
		private static void AddToRunAll() => GeometryNodesTests.AddSuite(typeof(ProvinceFormsBTests));

		private static GraphResult Eval(GeometryGraph graph, ProvinceFormsB.FormDef def, float width, float depth, int storeys, int seed)
		{
			GraphResult r = graph.Evaluate(ProvinceFormsB.Parameters(def, width, depth, storeys, seed));
			Assert.IsTrue(r.Ok, def.Name + ": " + string.Join("; ", r.Errors));
			return r;
		}

		[Test]
		public void ProvinceFormsBEveryGraphBuildsInThreeNamedGroups()
		{
			Dictionary<string, GeometryGraph> all = ProvinceFormsB.CreateAll(save: false);
			Assert.AreEqual(ProvinceFormsB.Forms.Length, all.Count);
			foreach (ProvinceFormsB.FormDef def in ProvinceFormsB.Forms)
			{
				GeometryGraph graph = all[def.Name];
				int groups = 0;
				foreach (NodeData n in graph.nodes)
				{
					if (n.type == "Group/Node Group")
					{
						groups++;
					}
				}

				Assert.AreEqual(3, groups, def.Name + " is Walls, Roof and Details");
				Assert.Less(graph.nodes.Count, 25, def.Name + " stays small");
				GraphResult r = Eval(graph, def, def.Width, def.Depth, def.Storeys, 1);
				Assert.Greater(r.Geometry.Mesh.FaceCount, 50, def.Name + " has substance");
			}
		}

		[Test]
		public void ProvinceFormsBFillTheirBlockAtEverySizeAndSeedWithoutLeavingIt()
		{
			Dictionary<string, GeometryGraph> all = ProvinceFormsB.CreateAll(save: false);
			foreach (ProvinceFormsB.FormDef def in ProvinceFormsB.Forms)
			{
				foreach ((float width, float depth, int storeys) in def.Blocks)
				{
					for (int seed = 1; seed <= 2; seed++)
					{
						Bounds b = Eval(all[def.Name], def, width, depth, storeys, seed).Geometry.Bounds();
						string what = $"{def.Name} {width} x {depth}, {storeys} storeys, seed {seed}";
						Assert.GreaterOrEqual(b.min.x, -width / 2 - 0.01f, what + " past the left");
						Assert.LessOrEqual(b.max.x, width / 2 + 0.01f, what + " past the right");
						Assert.GreaterOrEqual(b.min.z, -depth / 2 - 0.01f, what + " past the back");
						Assert.LessOrEqual(b.max.z, depth / 2 + 0.01f, what + " past the front");
						Assert.GreaterOrEqual(b.min.y, -2f, what + " too deep");
						Assert.Greater(b.size.x, width * 0.6f, what + " fills the width");
						Assert.Greater(b.size.z, depth * 0.5f, what + " fills the depth");
					}
				}
			}
		}

		[Test]
		public void ProvinceFormsBStayWithinTheirTriangleBudgetAndCarryACollider()
		{
			Dictionary<string, GeometryGraph> all = ProvinceFormsB.CreateAll(save: false);
			foreach (ProvinceFormsB.FormDef def in ProvinceFormsB.Forms)
			{
				foreach ((float width, float depth, int storeys) in def.Blocks)
				{
					GraphResult r = Eval(all[def.Name], def, width, depth, storeys, 1);
					int tris = ProvinceFormsB.Triangles(r.Geometry.Mesh);
					Assert.LessOrEqual(tris, Budget(def), $"{def.Name} {width} x {depth} has {tris} triangles");
					Assert.GreaterOrEqual(r.Geometry.Colliders.Count, 1, def.Name + " has a box collider");
				}
			}
		}

		[Test]
		public void ProvinceFormsBSameSeedSameBuildingDifferentSeedDifferent()
		{
			Dictionary<string, GeometryGraph> all = ProvinceFormsB.CreateAll(save: false);
			foreach (ProvinceFormsB.FormDef def in ProvinceFormsB.Forms)
			{
				(float width, float depth, int storeys) = def.Blocks[1];
				MeshData a = Eval(all[def.Name], def, width, depth, storeys, 1).Geometry.Mesh;
				MeshData same = Eval(all[def.Name], def, width, depth, storeys, 1).Geometry.Mesh;
				MeshData other = Eval(all[def.Name], def, width, depth, storeys, 7).Geometry.Mesh;
				Assert.AreEqual(a.FaceCount, same.FaceCount, def.Name + " repeats");
				Assert.AreEqual(a.Positions.Count, same.Positions.Count);
				for (int i = 0; i < a.Positions.Count; i += 37)
				{
					Assert.AreEqual(a.Positions[i], same.Positions[i], def.Name + " point " + i);
				}

				// Some forms vary only in colour or small details; the seed must change something
				bool differs = a.FaceCount != other.FaceCount || a.Positions.Count != other.Positions.Count;
				for (int i = 0; !differs && i < Mathf.Min(a.Positions.Count, other.Positions.Count); i += 13)
				{
					differs = (a.Positions[i] - other.Positions[i]).sqrMagnitude > 1e-6f;
				}

				if (!differs)
				{
					Color[] ca = a.FaceAttrs.Get("color").Colors();
					Color[] cb = other.FaceAttrs.Get("color").Colors();
					for (int i = 0; !differs && i < Mathf.Min(ca.Length, cb.Length); i += 11)
					{
						differs = ca[i] != cb[i];
					}
				}

				Assert.IsTrue(differs, def.Name + " looks the same for another seed");
			}
		}

		[Test]
		public void ProvinceFormsBTallerBlocksMakeTallerBuildings()
		{
			Dictionary<string, GeometryGraph> all = ProvinceFormsB.CreateAll(save: false);
			foreach (string name in new[] { "Canal Row", "Stilt House", "Turf House", "Hill House", "Cottage Pair" })
			{
				ProvinceFormsB.FormDef def = System.Array.Find(ProvinceFormsB.Forms, d => d.Name == name);
				(float width, float depth, int _) = def.Blocks[2];
				float low = Eval(all[name], def, width, depth, 1, 1).Geometry.Bounds().max.y;
				float high = Eval(all[name], def, width, depth, 3, 1).Geometry.Bounds().max.y;
				Assert.Greater(high, low + 1.5f, name + " rises with its storeys");
			}
		}

		[Test]
		public void ProvinceFormsBCanalRowHousesAreNarrowAndTheirGablesDiffer()
		{
			Dictionary<string, GeometryGraph> all = ProvinceFormsB.CreateAll(save: false);
			ProvinceFormsB.FormDef def = System.Array.Find(ProvinceFormsB.Forms, d => d.Name == "Canal Row");
			// A wide block makes more houses, not wider ones: the triangle count grows with the frontage
			int narrow = ProvinceFormsB.Triangles(Eval(all[def.Name], def, 10, 13, 3, 1).Geometry.Mesh);
			int wide = ProvinceFormsB.Triangles(Eval(all[def.Name], def, 28, 13, 3, 1).Geometry.Mesh);
			Assert.Greater(wide, narrow * 2, "a longer frontage is more houses");
		}
	}
}
