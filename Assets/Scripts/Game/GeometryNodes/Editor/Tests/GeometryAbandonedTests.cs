using NUnit.Framework;
using UnityEngine;
using GeometryNodes;
using GeometryNodes.Editor;
using static GeometryNodes.Editor.GeometryNodesTests;

namespace Heliopause.GeometryNodes.Editor
{
	public partial class HeliopauseNodesTests
	{
		private static GraphResult WornPaving(float wear, float width = 4)
		{
			return Run(b =>
			{
				var ground = b.Node("Mesh/Grid").Set("Size X", 60f).Set("Size Y", 20f).Set("Vertices X", 7).Set("Vertices Y", 3);
				var lane = b.Node("Curve/Curve From Points").Set("Points", "-20,0,0; 20,0,0");
				var paving = b.Node("Town/Worn Paving").Set("Width", width).Set("Wear", wear).Set("Seed", 1).From(lane, "Curve", "Curve").From(ground, "Mesh", "Ground");
				b.Output(paving, "Mesh");
				b.Graph.AddOutput("Tufts", ValueKind.Geometry);
				b.Link(paving, "Tufts", b.OutputNode, "Tufts");
			});
		}

		[Test]
		public void WornPavingLosesSlabsToTheGrass()
		{
			// Unworn: 20 rows of 2 m slabs in two strips across 4 m, each a top and four sides, 0.08 m over the ground
			var clean = WornPaving(-1);
			Assert.AreEqual(20 * 2 * 5, clean.Geometry.Mesh.FaceCount);
			Assert.AreEqual(0.08f, clean.Geometry.Bounds().max.y, 1e-4f);
			Assert.AreEqual(-0.22f, clean.Geometry.Bounds().min.y, 1e-4f);
			foreach (var c in clean.Geometry.Mesh.FaceAttrs.Get("color").Colors()) Assert.AreEqual(WornPavingNode.Paved, c);
			// Three strips over 4 m wide
			Assert.AreEqual(20 * 3 * 5, WornPaving(-1, 6).Geometry.Mesh.FaceCount);

			// As the towns are: some slabs gone, some mossy, the edges first
			var worn = WornPaving(0);
			var slabs = worn.Geometry.Mesh.FaceCount / 5;
			Assert.Less(slabs, 40);
			Assert.Greater(slabs, 5);
			var tufts = ((Geometry)worn.Outputs["Tufts"]).Points.Count;
			Assert.Greater(tufts, 0);
			Assert.Less(tufts, 20);

			// Long gone: nothing left
			Assert.AreEqual(0, WornPaving(1).Geometry.Count(Domain.Face));
		}

		[Test]
		public void AbandonedLaneExampleBuildsWithAFewLights()
		{
			var r = Run(HeliopauseExampleGraphs.AbandonedLane);
			Assert.Greater(r.Geometry.Count(Domain.Face), 200);
			Assert.Greater(r.Geometry.Count(Domain.Instance), 3);
		}
	}
}
