using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using GeometryNodes;
using static GeometryNodes.Editor.GeometryNodesTests;

namespace Heliopause.GeometryNodes.Editor
{
	public partial class HeliopauseNodesTests
	{
		/// Plots along a 60 m way on x, on a 100 m grid whose ground is height(x, z)
		private static (MeshData plots, PointCloud centres) PlotsAlong(System.Func<float, float, float> height, string keepClear = null, float keepClearWidth = 0, float pushBack = 0)
		{
			// The ground: a 100 m grid of 2 m quads at the given heights, passed in as a graph input
			MeshData mesh = new MeshData();
			for (int i = 0; i <= 50; i++)
			{
				for (int j = 0; j <= 50; j++)
				{
					float x = -50 + 2 * i, z = -50 + 2 * j;
					mesh.AddPoint(new Vector3(x, height(x, z), z));
				}
			}

			for (int i = 0; i < 50; i++)
			{
				for (int j = 0; j < 50; j++)
				{
					mesh.AddFace(i * 51 + j, i * 51 + j + 1, (i + 1) * 51 + j + 1, (i + 1) * 51 + j);
				}
			}

			GraphResult r = Run(b =>
			{
				b.Parameter("Ground", ValueKind.Geometry, null);
				GraphBuilder.NodeRef way = b.Node("Curve/Curve From Points").Set("Points", "-30,0,0; 30,0,0");
				GraphBuilder.NodeRef plots = b.Node("Town/Plots Along Way").From(way, "Curve", "Curve").FromInput("Ground", "Ground").Set("Push Back", pushBack);
				if (keepClear != null)
				{
					GraphBuilder.NodeRef other = b.Node("Curve/Curve From Points").Set("Points", keepClear);
					// A way network's own width for it (WayNode.WidthAttribute), when given
					if (keepClearWidth > 0)
					{
						other = b.Node("Attribute/Store Named Attribute").Setting("Domain", "Curve").Set("Name", WayNode.WidthAttribute).Set("Value", keepClearWidth)
							.From(other, "Curve", "Geometry");
					}
					plots.From(other, keepClearWidth > 0 ? "Geometry" : "Curve", "Keep Clear");
				}
				b.Output(plots, "Plots");
				b.Graph.AddOutput("Centres", ValueKind.Geometry);
				b.Link(plots, "Centres", b.OutputNode, "Centres");
			}, new Dictionary<string, object> { ["Ground"] = new Geometry { Mesh = mesh } });
			return (r.Geometry.Mesh, ((Geometry)r.Outputs["Centres"]).Points);
		}

		[Test]
		public void PlotsStandSetBackFromTheWayFacingItWithGaps()
		{
			(MeshData plots, PointCloud centres) = PlotsAlong((_, _) => 0);
			Assert.GreaterOrEqual(plots.FaceCount, 6, "both sides of 60 m of lane");
			Assert.AreEqual(plots.FaceCount, centres.Count);
			Vector3[] rotations = centres.Attrs.Get("rotation").Vectors();
			List<float> north = new List<float>();
			for (int i = 0; i < centres.Count; i++)
			{
				Vector3 p = centres.Positions[i];
				// Half the 4.5 m way, the 3 m setback and half the 8 m depth out from the way's centre line
				Assert.AreEqual(9.25f, Mathf.Abs(p.z), 1e-3f);
				Vector3 forward = Quaternion.Euler(rotations[i]) * Vector3.forward;
				Assert.AreEqual(-Mathf.Sign(p.z), forward.z, 1e-4f, "the front faces the way");
				Assert.Greater(plots.FaceNormal(i).y, 0.99f, "a region faces up");
				Assert.AreEqual(80f, plots.FaceArea(i), 1e-2f);
				if (p.z > 0)
				{
					north.Add(p.x);
				}
			}

			north.Sort();
			for (int i = 1; i < north.Count; i++)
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
			(_, PointCloud level) = PlotsAlong((_, _) => 0);
			(_, PointCloud south) = PlotsAlong((_, z) => z < -6 ? (-6 - z) * 0.9f : 0);
			Assert.Greater(level.Count, south.Count);
			foreach (Vector3 p in south.Positions)
			{
				Assert.Greater(p.z, 0, "no plot on the steep side");
			}

			// A way crossing at x = 0: plots keep its half width and 1.5 m clear
			(_, PointCloud crossed) = PlotsAlong((_, _) => 0, "0,0,-30; 0,0,30");
			foreach (Vector3 p in crossed.Positions)
			{
				Assert.GreaterOrEqual(Mathf.Abs(p.x), 5 + 2.25f + 1.5f - 1e-3f);
			}
		}

		[Test]
		public void PlotsKeepClearOfOtherWaysAtTheirOwnWidths()
		{
			// A tram line 18 m off the lane: at the lane's own width it leaves room for the plots between; 12 m wide
			// (WayNode.WidthAttribute), it takes that side's plots, and leaves the other side's
			(MeshData narrow, _) = PlotsAlong((_, _) => 0, "-30,0,18; 30,0,18");
			(MeshData wide, _) = PlotsAlong((_, _) => 0, "-30,0,18; 30,0,18", 12);
			int Near(MeshData m)
			{
				int n = 0;
				for (int i = 0; i < m.PointCount; i++)
				{
					if (m.Positions[i].z > 0)
					{
						n++;
					}
				}
				return n;
			}

			Assert.Greater(Near(narrow), 0, "plots between the lane and a way of the lane's width");
			Assert.AreEqual(0, Near(wide), "no plots within a wide way's half width (and 1.5 m) of it");
			Assert.Greater(wide.PointCount, 0, "the far side's plots stand");
		}

		[Test]
		public void PlotsStepBackFromAWayBesideTheirOwn()
		{
			// A skywalk's corridor (3 m wide) 4 m off the lane, between it and its plots: they're refused, unless they may
			// step back from the lane far enough to clear it (its edge and 1.5 m)
			(MeshData refused, _) = PlotsAlong((_, _) => 0, "-30,0,4; 30,0,4", 3);
			(MeshData stepped, _) = PlotsAlong((_, _) => 0, "-30,0,4; 30,0,4", 3, 4);
			float Nearest(MeshData m)
			{
				float near = float.MaxValue;
				for (int i = 0; i < m.PointCount; i++)
				{
					if (m.Positions[i].z > 0)
					{
						near = Mathf.Min(near, m.Positions[i].z);
					}
				}
				return near;
			}

			Assert.AreEqual(float.MaxValue, Nearest(refused), "no plots on the corridor's side without Push Back");
			Assert.Less(Nearest(stepped), 20, "plots on that side, stepped back");
			Assert.GreaterOrEqual(Nearest(stepped), 4 + 1.5f + 1.5f - 0.01f, "clear of the corridor's edge and 1.5 m");
		}

		[Test]
		public void PlotsAlongAWayExampleBuilds()
		{
			GraphResult r = Run(HeliopauseExampleGraphs.PlotsAlongAWay);
			Assert.Greater(r.Geometry.Count(Domain.Face), 500);
		}
	}
}
