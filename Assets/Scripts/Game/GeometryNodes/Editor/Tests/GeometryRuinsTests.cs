using NUnit.Framework;
using UnityEngine;
using GeometryNodes;
using static GeometryNodes.Editor.GeometryNodesTests;

namespace Heliopause.GeometryNodes.Editor
{
	public partial class HeliopauseNodesTests
	{
		private static GraphResult RuinWall(string curve, System.Action<GraphBuilder.NodeRef> set)
		{
			return Run(b =>
			{
				GraphBuilder.NodeRef ground = b.Node("Mesh/Grid").Set("Size X", 60f).Set("Size Y", 60f).Set("Vertices X", 7).Set("Vertices Y", 7);
				GraphBuilder.NodeRef wall = b.Node("Town/Ruin Wall").From(ground, "Mesh", "Ground");
				wall.From(curve == "circle" ? b.Node("Curve/Curve Circle").Set("Resolution", 12).Set("Radius", 3.4f) : b.Node("Curve/Curve From Points").Set("Points", curve), "Curve", "Curve");
				set(wall);
				b.Output(wall, "Mesh");
				b.Graph.AddOutput("Rubble", ValueKind.Geometry);
				b.Link(wall, "Rubble", b.OutputNode, "Rubble");
			});
		}

		private static int MossedTops(MeshData m)
		{
			int tops = 0;
			for (int f = 0; f < m.FaceCount; f++)
			{
				if (m.FaceNormal(f).y > 0.5f)
				{
					tops++;
				}
			}
			return tops;
		}

		[Test]
		public void RuinWallsBreakInPiecesWanderingInHeight()
		{
			// 16 m of wall in 1.6 m pieces, none missing: ten closed blocks from 0.5 m under the ground
			GraphResult whole = RuinWall("-8,0,0; 8,0,0", n => n.Set("Gap", 0f).Set("Max Height", 2f));
			MeshData m = whole.Geometry.Mesh;
			Assert.AreEqual(10 * 6, m.FaceCount);
			Assert.AreEqual(10, MossedTops(m));
			Bounds bounds = whole.Geometry.Bounds();
			Assert.AreEqual(-0.5f, bounds.min.y, 1e-4f);
			Assert.LessOrEqual(bounds.max.y, 2f + 1e-4f);
			Assert.AreEqual(0.8f, bounds.size.z, 1e-3f, "0.8 m thick");
			MeshData welded = m.Clone();
			MeshOps.MergeByDistance(welded, 1e-4f, null);
			Assert.Greater(ModellingVolume(welded), 16 * 0.8f * (0.5f + 0.15f), "at least 0.15 m standing everywhere");

			// All gaps: nothing standing, fallen blocks beside some
			GraphResult gone = RuinWall("-8,0,0; 8,0,0", n => n.Set("Gap", 1f));
			Assert.AreEqual(0, gone.Geometry.Count(Domain.Face));
			Assert.Greater(((Geometry)gone.Outputs["Rubble"]).Points.Count, 0);
		}

		[Test]
		public void TowerStumpIsHighOnOneSideLowOnTheOtherWithADoor()
		{
			GraphResult r = RuinWall("circle", n => n.Setting("Break", "Tower").Set("Thickness", 0.9f).Set("Max Height", 7f).Set("Seed", 3));
			MeshData m = r.Geometry.Mesh;
			Assert.AreEqual(11, MossedTops(m), "twelve sides, one left open for a doorway");
			float high = float.MinValue;
			float low = float.MaxValue;
			for (int f = 0; f < m.FaceCount; f++)
			{
				if (m.FaceNormal(f).y < 0.5f)
				{
					continue;
				}
				high = Mathf.Max(high, m.FaceCentre(f).y);
				low = Mathf.Min(low, m.FaceCentre(f).y);
			}

			Assert.Greater(high, 4.5f, "broken off high on one side");
			Assert.Less(low, 2f, "and low on the other");
			Assert.GreaterOrEqual(((Geometry)r.Outputs["Rubble"]).Points.Count, 4, "blocks fallen on the low side");
		}

		[Test]
		public void RuinsExampleBuilds()
		{
			GraphResult r = Run(HeliopauseExampleGraphs.Ruins);
			Assert.Greater(r.Geometry.Count(Domain.Face), 200);
			Assert.Greater(r.Geometry.Count(Domain.Instance), 4);
		}
	}
}
