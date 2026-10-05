using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	/// A flat grid in the XZ plane (Unity's ground plane), centred, with uv 0..1 on its corners
	[GeoNode("Mesh/Grid")]
	public class GridNode : GeoNode
	{
		public override void Define()
		{
			InFloat("Size X", 1);
			InFloat("Size Y", 1);
			InInt("Vertices X", 3);
			InInt("Vertices Y", 3);
			OutGeometry("Mesh");
		}

		public override void Run(NodeContext ctx)
		{
			var sx = ctx.Float("Size X");
			var sy = ctx.Float("Size Y");
			var nx = Mathf.Max(2, ctx.Int("Vertices X"));
			var ny = Mathf.Max(2, ctx.Int("Vertices Y"));
			var m = new MeshData();
			for (var j = 0; j < ny; j++)
			{
				for (var i = 0; i < nx; i++)
			{
				m.Positions.Add(new Vector3((i / (float)(nx - 1) - 0.5f) * sx, 0, (j / (float)(ny - 1) - 0.5f) * sy));
			}
			}

			m.PointAttrs.Grow(nx * ny);
			var uv = new List<Vector3>();
			for (var j = 0; j + 1 < ny; j++)
			{
				for (var i = 0; i + 1 < nx; i++)
			{
				var a = j * nx + i;
				m.AddFace(a, a + nx, a + nx + 1, a + 1);
				uv.Add(new Vector3(i / (float)(nx - 1), j / (float)(ny - 1)));
				uv.Add(new Vector3(i / (float)(nx - 1), (j + 1) / (float)(ny - 1)));
				uv.Add(new Vector3((i + 1) / (float)(nx - 1), (j + 1) / (float)(ny - 1)));
				uv.Add(new Vector3((i + 1) / (float)(nx - 1), j / (float)(ny - 1)));
			}
			}

			m.CornerAttrs.Set("uv", uv.ToArray());
			ctx.Set("Mesh", new Geometry { Mesh = m });
		}
	}
}
