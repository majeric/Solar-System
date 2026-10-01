using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	[GeoNode("Mesh/Cube")]
	public class CubeNode : GeoNode
	{
		public override void Define()
		{
			InVector("Size", Vector3.one);
			OutGeometry("Mesh");
		}

		public override void Run(NodeContext ctx)
		{
			ctx.Set("Mesh", new Geometry { Mesh = Box(ctx.Vector("Size")) });
		}

		public static MeshData Box(Vector3 size)
		{
			var m = new MeshData();
			var h = size * 0.5f;
			for (var i = 0; i < 8; i++)
			{
				m.Positions.Add(new Vector3((i & 1) == 0 ? -h.x : h.x, (i & 2) == 0 ? -h.y : h.y, (i & 4) == 0 ? -h.z : h.z));
			}

			m.PointAttrs.Grow(8);
			// Each face wound so that its normal points out
			m.AddFace(0, 2, 3, 1); // -z
			m.AddFace(4, 5, 7, 6); // +z
			m.AddFace(0, 1, 5, 4); // -y
			m.AddFace(2, 6, 7, 3); // +y
			m.AddFace(0, 4, 6, 2); // -x
			m.AddFace(1, 3, 7, 5); // +x
			return m;
		}
	}
}
