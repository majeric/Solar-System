using NUnit.Framework;
using UnityEngine;
using GeometryNodes;
using static GeometryNodes.Editor.GeometryNodesTests;

namespace Heliopause.GeometryNodes.Editor
{
	public partial class HeliopauseNodesTests
	{
		[Test]
		public void GrammarFormsExampleBuildsTheNeedleDomeVillaAndCrescent()
		{
			GraphResult r = Run(HeliopauseExampleGraphs.GrammarForms);
			MeshData m = r.Geometry.Mesh;
			// The needle's spire tip: 1.08 of its 60 m, at 0.6 scale
			Assert.AreEqual(60 * 1.08f * 0.6f, r.Geometry.Bounds().max.y, 0.01f);
			int glass = 0;
			int white = 0;
			int garden = 0;
			foreach (Color c in m.FaceAttrs.Get("color").Colors())
			{
				if (c == FloorsNode.Glass)
				{
					glass++;
				}
				if (c == FloorsNode.White)
				{
					white++;
				}
				if (c == RoofGardenNode.Garden)
				{
					garden++;
				}
			}

			Assert.Greater(glass, 50);
			Assert.Greater(white, glass, "white structure, blue glass set in");
			Assert.Greater(garden, 3, "a garden on the villa and on each of the crescent's steps");
			// Small enough to change live
			Assert.Less(m.FaceCount, 20000);
		}
	}
}
