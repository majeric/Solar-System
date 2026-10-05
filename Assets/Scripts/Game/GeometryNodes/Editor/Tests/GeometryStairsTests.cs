using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using GeometryNodes;
using static GeometryNodes.Editor.GeometryNodesTests;

namespace Heliopause.GeometryNodes.Editor
{
	public partial class HeliopauseNodesTests
	{
		[Test]
		public void StairsClimbInRisersNoHigherThanTheLimitWithLandings()
		{
			GraphResult r = Run(b => b.Output(b.Node("Town/Stairs").From(b.Node("Curve/Curve From Points").Set("Points", "0,3,0; 5.5,0,0; 8,0,0"), "Curve", "Curve"), "Mesh"));
			MeshData m = r.Geometry.Mesh;
			Color[] colours = m.FaceAttrs.Get("color").Colors();
			SortedSet<float> treads = new SortedSet<float>();
			for (int f = 0; f < m.FaceCount; f++)
			{
				if (colours[f] == WayNode.Paving && m.FaceNormal(f).y > 0.99f)
				{
					treads.Add(Mathf.Round(m.FaceCentre(f).y * 1000) / 1000);
				}
			}

			// 3 m down in 17 risers of 0.176 m, then the landing on the ground
			Assert.AreEqual(17, treads.Count);
			Assert.AreEqual(0f, treads.Min, 1e-3f);
			Assert.AreEqual(3f - 3f / 17, treads.Max, 1e-3f);
			List<float> list = new List<float>(treads);
			for (int i = 1; i < list.Count; i++)
			{
				Assert.LessOrEqual(list[i] - list[i - 1], 0.18f + 1e-3f);
			}
			// 2.5 m wide between 0.12 m stringers that stand 1 m over the pitch line at the top
			Bounds bounds = r.Geometry.Bounds();
			Assert.AreEqual(1.25f + 0.12f, bounds.extents.z, 1e-3f);
			Assert.AreEqual(4f, bounds.max.y, 1e-3f);
			Assert.AreEqual(8f, bounds.max.x, 1e-3f);
			// Every piece is a closed solid
			MeshData welded = m.Clone();
			MeshOps.MergeByDistance(welded, 1e-4f, null);
			Assert.Greater(ModellingVolume(welded), 0);
		}

		[Test]
		public void StairsExampleBuilds()
		{
			GraphResult r = Run(HeliopauseExampleGraphs.Stairs);
			Assert.AreEqual(6f + 1.1f + 0.08f, r.Geometry.Bounds().max.y, 0.01f, "the skywalk's cap rail is the top");
		}
	}
}
