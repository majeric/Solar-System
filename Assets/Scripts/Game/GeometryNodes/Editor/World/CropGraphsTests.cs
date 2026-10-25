using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes.Editor
{
	/// The crop graphs build, make a mesh with nothing left as instances, stay in their triangle budgets and stand
	/// to the size they are asked for.
	public partial class HeliopauseNodesTests
	{
		private static Dictionary<string, GeometryGraph> _crops;

		private static GraphResult Crop(string name, Dictionary<string, object> set = null)
		{
			_crops ??= CropGraphs.CreateAll(save: false);
			Dictionary<string, object> parameters = new Dictionary<string, object> { ["Seed"] = 2 };
			if (set != null)
			{
				foreach (KeyValuePair<string, object> p in set)
				{
					parameters[p.Key] = p.Value;
				}
			}

			GraphResult r = _crops[name].Evaluate(parameters);
			Assert.IsTrue(r.Ok, name + ": " + string.Join("; ", r.Errors));
			Assert.IsNotNull(r.Geometry.Mesh, name + " made no mesh");
			Assert.IsTrue(r.Geometry.Instances == null || r.Geometry.Instances.Count == 0, name + " left instances unrealised");
			return r;
		}

		private static int CropTriangles(GraphResult r)
		{
			int triangles = 0;
			MeshData m = r.Geometry.Mesh;
			for (int f = 0; f < m.FaceCount; f++)
			{
				triangles += Mathf.Max(0, m.FaceSize[f] - 2);
			}

			return triangles;
		}

		[Test]
		public void EveryCropGraphBuildsAMeshAtTwoSeeds()
		{
			_crops ??= CropGraphs.CreateAll(save: false);
			Assert.AreEqual(CropGraphs.Names.Length, _crops.Count);
			foreach (string name in CropGraphs.Names)
			{
				foreach (int seed in new[] { 1, 2 })
				{
					GraphResult r = Crop(name, new Dictionary<string, object> { ["Seed"] = seed });
					Assert.Greater(CropTriangles(r), 30, name + " is something");
				}
			}
		}

		[Test]
		public void PlantsStayInsideTheirBudgetAndStandToTheirHeight()
		{
			foreach ((string name, float height) in new[] { ("Bamboo Clump", 8f), ("Date Palm", 12f), ("Fan Palm", 6f) })
			{
				GraphResult r = Crop(name, new Dictionary<string, object> { ["Height"] = height });
				Assert.LessOrEqual(CropTriangles(r), CropGraphs.BudgetTrianglesPlant, name + " is inside its budget (" + CropTriangles(r) + ")");
				Bounds box = r.Geometry.Bounds();
				Assert.AreEqual(height, box.max.y, height * 0.25f, name + " stands about as tall as asked");
				Assert.GreaterOrEqual(box.min.y, -height * 0.05f, name + " does not sink");
			}
		}

		[Test]
		public void ARowFollowsItsCurveAndCostsLittlePerMetre()
		{
			foreach (string name in new[] { "Vineyard Row", "Tea Row" })
			{
				CurveData curves = new CurveData();
				curves.AddSpline(new List<Vector3> { new Vector3(-30, 0, 0), new Vector3(30, 0, 0) }, false);
				GraphResult r = Crop(name, new Dictionary<string, object> { ["Curve"] = new Geometry { Curves = curves } });
				Bounds box = r.Geometry.Bounds();
				Assert.AreEqual(60f, box.size.x, 2f, name + " runs the length of its curve");
				Assert.Less(box.size.z, 2f, name + " is a row, not a field");
				Assert.LessOrEqual(CropTriangles(r) / 60f, CropGraphs.BudgetTrianglesPerMetre, name + " costs " + CropTriangles(r) / 60f + " triangles a metre");
			}
		}

		[Test]
		public void APaddyFillsItsSizeAndTerracesStepDown()
		{
			GraphResult one = Crop("Paddy Terrace", new Dictionary<string, object> { ["Width"] = 12f, ["Depth"] = 6f });
			Bounds box = one.Geometry.Bounds();
			Assert.AreEqual(12f + 0.8f, box.size.x, 0.6f, "as wide as asked, bank included");
			Assert.AreEqual(6f + 0.8f, box.size.z, 0.6f, "as deep as asked");
			Assert.AreEqual(-CropGraphs.RiserDrop, box.min.y, 0.05f, "its bank drops a riser");
			Assert.LessOrEqual(CropTriangles(one), CropGraphs.BudgetTrianglesPaddy, "inside its budget (" + CropTriangles(one) + ")");

			GraphResult three = Crop("Paddy Terraces", new Dictionary<string, object> { ["Steps"] = 3, ["Width"] = 12f, ["Depth"] = 6f });
			Assert.Less(three.Geometry.Bounds().min.y, -2f * CropGraphs.RiserDrop - 0.5f, "three terraces step down two risers and a bank");
			Assert.Greater(three.Geometry.Bounds().size.z, 2f * 7f, "and run down the slope");
		}
	}
}
