using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace GeometryNodes.Editor
{
	public partial class GeometryNodesTests
	{
		[Test]
		public void SlopeMeasuresTheGroundsSteepness()
		{
			// A plane tilted 30 degrees: every point reads 30; the same plane level reads 0
			foreach (var tilt in new[] { 0f, 30f })
			{
				var r = Run(b =>
				{
					var plane = b.Node("Geometry/Transform").Set("Rotation", new Vector3(tilt, 0, 0)).From(b.Node("Mesh/Grid").Set("Vertices X", 3).Set("Vertices Y", 3), "Mesh", "Geometry");
					var slope = b.Node("Terrain/Slope");
					b.Output(b.Node("Attribute/Store Named Attribute").Setting("Domain", "Point").Set("Name", "slope").From(plane, "Geometry", "Geometry").From(slope, "Angle", "Value"));
				});
				foreach (var angle in r.Geometry.Mesh.PointAttrs.Get("slope").Floats()) Assert.AreEqual(tilt, angle, 0.01f);
			}
		}

		[Test]
		public void HeightfieldIsNoiseHillsThatFaceUpAndChangeWithTheSeed()
		{
			MeshData Hills(int seed) => Run(b => b.Output(b.Node("Terrain/Heightfield").Set("Vertices X", 21).Set("Vertices Y", 11).Set("Height", 5f).Set("Seed", seed), "Mesh")).Geometry.Mesh;
			var m = Hills(1);
			Assert.AreEqual(21 * 11, m.PointCount);
			Assert.AreEqual(20 * 10, m.FaceCount);
			Assert.IsTrue(m.Positions.All(p => p.y >= 0 && p.y <= 5), "between 0 and Height");
			Assert.Greater(m.Positions.Max(p => p.y) - m.Positions.Min(p => p.y), 0.5f, "hills, not flat");
			for (var f = 0; f < m.FaceCount; f++) Assert.Greater(m.FaceNormal(f).y, 0, "faces up");
			CollectionAssert.AreEqual(m.Positions, Hills(1).Positions, "the same seed, the same ground");
			CollectionAssert.AreNotEqual(m.Positions, Hills(2).Positions);
		}
	}
}
