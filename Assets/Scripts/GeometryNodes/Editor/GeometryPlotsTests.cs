using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace GeometryNodes.Editor
{
	public partial class GeometryNodesTests
	{
		/// Plots along a 60 m way on x, on a 100 m grid whose ground is height(x, z)
		private static (MeshData plots, PointCloud centres) PlotsAlong(System.Func<float, float, float> height, string keepClear = null)
		{
			// The ground: a 100 m grid of 2 m quads at the given heights, passed in as a graph input
			var mesh = new MeshData();
			for (var i = 0; i <= 50; i++)
			{
				for (var j = 0; j <= 50; j++)
				{
					float x = -50 + 2 * i, z = -50 + 2 * j;
					mesh.AddPoint(new Vector3(x, height(x, z), z));
				}
			}

			for (var i = 0; i < 50; i++)
			{
				for (var j = 0; j < 50; j++) mesh.AddFace(i * 51 + j, i * 51 + j + 1, (i + 1) * 51 + j + 1, (i + 1) * 51 + j);
			}

			var r = Run(b =>
			{
				b.Parameter("Ground", ValueKind.Geometry, null);
				var way = b.Node("Curve/Curve From Points").Set("Points", "-30,0,0; 30,0,0");
				var plots = b.Node("Town/Plots Along Way").From(way, "Curve", "Curve").FromInput("Ground", "Ground");
				if (keepClear != null) plots.From(b.Node("Curve/Curve From Points").Set("Points", keepClear), "Curve", "Keep Clear");
				b.Output(plots, "Plots");
				b.Graph.AddOutput("Centres", ValueKind.Geometry);
				b.Link(plots, "Centres", b.OutputNode, "Centres");
			}, new Dictionary<string, object> { ["Ground"] = new Geometry { Mesh = mesh } });
			return (r.Geometry.Mesh, ((Geometry)r.Outputs["Centres"]).Points);
		}

		[Test]
		public void PlotsStandSetBackFromTheWayFacingItWithGaps()
		{
			var (plots, centres) = PlotsAlong((x, z) => 0);
			Assert.GreaterOrEqual(plots.FaceCount, 6, "both sides of 60 m of lane");
			Assert.AreEqual(plots.FaceCount, centres.Count);
			var rotations = centres.Attrs.Get("rotation").Vectors();
			var north = new List<float>();
			for (var i = 0; i < centres.Count; i++)
			{
				var p = centres.Positions[i];
				// Half the 4.5 m way, the 3 m setback and half the 8 m depth out from the way's centre line
				Assert.AreEqual(9.25f, Mathf.Abs(p.z), 1e-3f);
				var forward = Quaternion.Euler(rotations[i]) * Vector3.forward;
				Assert.AreEqual(-Mathf.Sign(p.z), forward.z, 1e-4f, "the front faces the way");
				Assert.Greater(plots.FaceNormal(i).y, 0.99f, "a region faces up");
				Assert.AreEqual(80f, plots.FaceArea(i), 1e-2f);
				if (p.z > 0) north.Add(p.x);
			}

			north.Sort();
			for (var i = 1; i < north.Count; i++)
			{
				Assert.GreaterOrEqual(north[i] - north[i - 1], 10 + 2 - 1e-3f, "a 10 m plot and at least a 2 m gap");
				Assert.LessOrEqual(north[i] - north[i - 1], 10 + 6 + 1e-3f);
			}

			CollectionAssert.AreEqual(new[] { 0, 1, 2 }, new List<int>(plots.FaceAttrs.Get("region").Ints()).GetRange(0, 3), "numbered regions");
		}

		[Test]
		public void PlotsKeepOffSteepGroundAndOtherWays()
		{
			// The south side rises 0.9 m in a metre from 6 m out: too steep to build on
			var (_, level) = PlotsAlong((x, z) => 0);
			var (_, south) = PlotsAlong((x, z) => z < -6 ? (-6 - z) * 0.9f : 0);
			Assert.Greater(level.Count, south.Count);
			foreach (var p in south.Positions) Assert.Greater(p.z, 0, "no plot on the steep side");

			// A way crossing at x = 0: plots keep its half width and 1.5 m clear
			var (_, crossed) = PlotsAlong((x, z) => 0, "0,0,-30; 0,0,30");
			foreach (var p in crossed.Positions) Assert.GreaterOrEqual(Mathf.Abs(p.x), 5 + 2.25f + 1.5f - 1e-3f);
		}

		[Test]
		public void PlotsAlongAWayExampleBuilds()
		{
			var r = Run(ExampleGraphs.PlotsAlongAWay);
			Assert.Greater(r.Geometry.Count(Domain.Face), 500);
		}
	}
}
