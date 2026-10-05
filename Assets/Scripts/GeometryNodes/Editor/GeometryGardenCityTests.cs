using NUnit.Framework;
using UnityEngine;

namespace GeometryNodes.Editor
{
	public partial class GeometryNodesTests
	{
		[Test]
		public void GardenCityBuildsALotPerRegionInsideTheLand()
		{
			var r = Run(ExampleGraphs.GardenCity);
			var g = r.Geometry;
			var bounds = g.Bounds();
			Assert.LessOrEqual(bounds.extents.x, 20.01f, "stays on the 40 m land");
			Assert.LessOrEqual(bounds.extents.z, 20.01f);
			Assert.GreaterOrEqual(bounds.min.y, -1e-3f, "nothing below the ground it stands on");
			Assert.Greater(bounds.max.y, 3f, "buildings stand up");
			Assert.LessOrEqual(bounds.max.y, 10.05f + 0.02f + 3.6f, "no building taller than the height range, trees included");
			// Lots come from Voronoi districts cut by Split Lots; each lot is a lawn, a building and trees
			Assert.Greater(g.Count(Domain.Face), 60);
			Assert.Greater(g.Count(Domain.Instance), 10, "trees were planted");
			var o = GeometryOutput.From(r);
			try
			{
				Assert.Greater(o.Meshes.Count, 0);
			}
			finally
			{
				foreach (var part in o.Meshes)
				{
					Object.DestroyImmediate(part.Mesh);
				}
			}
		}
	}
}
