using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	[GeoNode("Mesh/Triangulate")]
	public class TriangulateNode : GeoNode
	{
		public override void Define()
		{
			InGeometry("Mesh");
			OutGeometry("Mesh");
		}

		public override void Run(NodeContext ctx)
		{
			var g = ctx.Geometry("Mesh");
			if (g.Mesh != null) g.Mesh = MeshOps.Triangulate(g.Mesh);
			ctx.Set("Mesh", g);
		}
	}
}
