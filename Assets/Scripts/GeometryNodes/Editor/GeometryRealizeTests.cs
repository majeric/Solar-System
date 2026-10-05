using NUnit.Framework;
using UnityEngine;

namespace GeometryNodes.Editor
{
	public partial class GeometryNodesTests
	{
		[Test]
		public void RealizingThousandsOfInstancesIsQuickAndKeepsEveryCopy()
		{
			// 3,600 coloured cubes: each realised from one shared cube, joined in one pass. Realised one by one and
			// joined by appending, 1,400 of the Kerr Forest's trees took 2.4 s (2026-10-01); now well under a second
			var r = Run(b =>
			{
				var grid = b.Node("Mesh/Grid").Set("Size X", 59f).Set("Size Y", 59f).Set("Vertices X", 60).Set("Vertices Y", 60);
				var points = b.Node("Mesh/Mesh to Points").From(grid, "Mesh", "Mesh");
				var cube = b.Node("Mesh/Set Color").Set("Color", Color.red).From(b.Node("Mesh/Cube").Set("Size", Vector3.one * 0.5f), "Mesh", "Geometry");
				var copies = b.Node("Point/Instance on Points").From(points, "Points", "Points").From(cube, "Geometry", "Instance");
				b.Output(copies, "Instances");
			});
			var watch = System.Diagnostics.Stopwatch.StartNew();
			var g = RealizeInstancesNode.Realize(r.Geometry, 0);
			Assert.Less(watch.ElapsedMilliseconds, 1000, "realising 3,600 cubes");
			Assert.AreEqual(3600 * 6, g.Mesh.FaceCount);
			Assert.AreEqual(3600 * 8, g.Mesh.PointCount);
			var colours = g.Mesh.FaceAttrs.Get("color").Colors();
			Assert.AreEqual(Color.red, colours[0]);
			Assert.AreEqual(Color.red, colours[colours.Length - 1]);
			// Each copy where its point is: the last cube's centre at the grid's far corner
			var last = Vector3.zero;
			for (var i = g.Mesh.PointCount - 8; i < g.Mesh.PointCount; i++)
			{
				last += g.Mesh.Positions[i] / 8;
			}
			Assert.AreEqual(new Vector3(29.5f, 0, 29.5f), last);
		}
	}
}
