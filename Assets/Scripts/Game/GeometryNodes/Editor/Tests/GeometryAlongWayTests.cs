using NUnit.Framework;
using UnityEngine;
using GeometryNodes;
using static GeometryNodes.Editor.GeometryNodesTests;

namespace Heliopause.GeometryNodes.Editor
{
	public partial class HeliopauseNodesTests
	{
		private static PointCloud AlongWay(System.Action<GraphBuilder, GraphBuilder.NodeRef> set, float slope = 0)
		{
			GraphResult r = Run(b =>
			{
				GraphBuilder.NodeRef grid = b.Node("Mesh/Grid").Set("Size X", 120f).Set("Size Y", 40f).Set("Vertices X", 61).Set("Vertices Y", 21);
				GraphBuilder.NodeRef ground = b.Node("Geometry/Transform").Set("Rotation", new Vector3(0, 0, Mathf.Atan(slope) * Mathf.Rad2Deg)).From(grid, "Mesh", "Geometry");
				GraphBuilder.NodeRef line = b.Node("Curve/Curve From Points").Set("Points", "-50,0,0; 50,0,0");
				GraphBuilder.NodeRef along = b.Node("Town/Along Way").Set("Width", 3f).From(line, "Curve", "Curve").From(ground, "Geometry", "Ground");
				set(b, along);
				b.Output(along, "Points");
			});
			return r.Geometry.Points;
		}

		[Test]
		public void AlongWayPlacesLampsOnAlternatingSidesFacingTheWay()
		{
			// City lamps along 100 m: every 22 m from 11 m in, 0.8 m beyond the 3 m way's edge, starting on the left
			PointCloud lamps = AlongWay((_, n) => n.Set("Spacing", 22f).Set("Offset", 0.8f));
			Assert.AreEqual(5, lamps.Count);
			Vector3[] rotations = lamps.Attrs.Get("rotation").Vectors();
			int[] sides = lamps.Attrs.Get("side").Ints();
			for (int i = 0; i < lamps.Count; i++)
			{
				Vector3 p = lamps.Positions[i];
				Assert.AreEqual(-50 + 11 + 22 * i, p.x, 1e-3f);
				bool left = i % 2 == 0;
				Assert.AreEqual(left ? 2.3f : -2.3f, p.z, 1e-3f);
				Assert.AreEqual(left ? -1 : 1, sides[i]);
				// Its forward points back at the way
				Vector3 forward = Quaternion.Euler(rotations[i]) * Vector3.forward;
				Assert.AreEqual(left ? -1f : 1f, forward.z, 1e-4f);
			}

			// A crossing at x = 5 keeps the middle lamp away
			PointCloud clear = AlongWay((b, n) => n.Set("Spacing", 22f).Set("Clearance", 3f).From(b.Node("Curve/Curve From Points").Set("Points", "5,0,-10; 5,0,10"), "Curve", "Keep Clear"));
			Assert.AreEqual(4, clear.Count);
		}

		[Test]
		public void AlongWayHedgesBothSidesWithGapsOnTheGround()
		{
			// Hedges every 6.5 m on both sides, every 4th station left out: 15 stations along 100 m, 12 kept
			PointCloud hedges = AlongWay((_, n) => n.Setting("Sides", "Both").Set("Spacing", 6.5f).Set("Offset", 1.6f).Set("Skip Every", 4), 0.1f);
			Assert.AreEqual(24, hedges.Count);
			int[] along = hedges.Attrs.Get("along").Ints();
			foreach (int k in along)
			{
				Assert.AreNotEqual(3, k % 4);
			}
			// On the ground: a 1 in 10 slope along x
			foreach (Vector3 p in hedges.Positions)
			{
				Assert.AreEqual(p.x * 0.1f, p.y, 0.01f);
			}

			// Raised: at the way's height above the curve, whatever the ground
			PointCloud raised = AlongWay((_, n) => n.Setting("Mode", "Raised").Set("Height", 8f).Set("Spacing", 22f), 0.1f);
			foreach (Vector3 p in raised.Positions)
			{
				Assert.AreEqual(8f, p.y, 1e-4f);
			}
		}

		[Test]
		public void AlongAWayExampleFurnishesItsWalkway()
		{
			GraphResult r = Run(HeliopauseExampleGraphs.AlongAWay);
			Assert.Greater(r.Geometry.Count(Domain.Instance), 15, "lamps, a bench, hedges and trees along 66 m");
		}
	}
}
