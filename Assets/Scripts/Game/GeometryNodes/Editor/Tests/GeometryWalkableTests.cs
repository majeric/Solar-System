using NUnit.Framework;
using UnityEngine;
using GeometryNodes;
using static GeometryNodes.Editor.GeometryNodesTests;

namespace Heliopause.GeometryNodes.Editor
{
	public partial class HeliopauseNodesTests
	{
		[Test]
		public void RaisedWaysAndStairsCanBeWalkedOn()
		{
			// A raised way 8 m up turning a right angle (a landing at the corner), and stairs climbing 3 m over 6 m
			GraphResult r = Run(b =>
			{
				GraphBuilder.NodeRef path = b.Node("Curve/Curve From Points").Set("Points", "0,0,0; 10,0,0; 10,0,10");
				GraphBuilder.NodeRef way = b.Node("Town/Way").Setting("Mode", "Raised").Set("Height", 8f).Set("Width", 3f).Set("Deck Depth", 0.5f).Set("Landing Angle", 45f).From(path, "Curve", "Curve");
				GraphBuilder.NodeRef flight = b.Node("Curve/Curve From Points").Set("Points", "30,0,0; 30,3,6");
				GraphBuilder.NodeRef stairs = b.Node("Town/Stairs").From(flight, "Curve", "Curve");
				b.Output(b.Node("Geometry/Join Geometry").From(way, "Mesh", "Geometry 1").From(stairs, "Mesh", "Geometry 2"));
			});
			GameObject go = new GameObject("Walkable");
			try
			{
				GeometryOutput.From(r).Build(go.transform, null);
				Physics.SyncTransforms();
				float Ground(float x, float z) => Physics.Raycast(new Vector3(x, 50, z), Vector3.down, out RaycastHit hit, 100) && hit.collider.transform.IsChildOf(go.transform) ? hit.point.y : float.NaN;
				Assert.AreEqual(8f, Ground(5, 0), 0.02f, "the first deck's top");
				Assert.AreEqual(8f, Ground(10, 5), 0.02f, "the second deck's top");
				Assert.AreEqual(8f, Ground(10.3f, 0.3f), 0.05f, "the corner: no gap at the bend");
				Assert.AreEqual(1.5f, Ground(30, 3), 0.05f, "half way up the stairs");
				Assert.AreEqual(0.75f, Ground(30, 1.5f), 0.05f, "a quarter of the way up");
				Assert.IsTrue(float.IsNaN(Ground(5, 3)), "nothing beside the deck");
			}
			finally { Object.DestroyImmediate(go); }
		}
	}
}
