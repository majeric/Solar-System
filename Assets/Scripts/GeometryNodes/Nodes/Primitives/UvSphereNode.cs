using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	[GeoNode("Mesh/UV Sphere")]
	public class UvSphereNode : GeoNode
	{
		public override void Define()
		{
			InInt("Segments", 16);
			InInt("Rings", 8);
			InFloat("Radius", 1);
			OutGeometry("Mesh");
		}

		public override void Run(NodeContext ctx)
		{
			var segments = Mathf.Max(3, ctx.Int("Segments"));
			var rings = Mathf.Max(2, ctx.Int("Rings"));
			var r = ctx.Float("Radius");
			var m = new MeshData();
			var top = m.AddPoint(new Vector3(0, r, 0));
			var ringStart = new int[rings - 1];
			for (var j = 1; j < rings; j++)
			{
				var phi = Mathf.PI * j / rings;
				ringStart[j - 1] = m.PointCount;
				for (var i = 0; i < segments; i++)
				{
					var theta = i * Mathf.PI * 2 / segments;
					m.AddPoint(new Vector3(Mathf.Sin(phi) * Mathf.Cos(theta), Mathf.Cos(phi), Mathf.Sin(phi) * Mathf.Sin(theta)) * r);
				}
			}

			var bottom = m.AddPoint(new Vector3(0, -r, 0));
			for (var i = 0; i < segments; i++)
			{
				var j = (i + 1) % segments;
				m.AddFace(top, ringStart[0] + j, ringStart[0] + i);
				for (var k = 0; k + 1 < ringStart.Length; k++)
				{
					m.AddFace(ringStart[k] + i, ringStart[k] + j, ringStart[k + 1] + j, ringStart[k + 1] + i);
				}

				m.AddFace(ringStart[^1] + i, ringStart[^1] + j, bottom);
			}

			ctx.Set("Mesh", new Geometry { Mesh = m });
		}
	}
}
