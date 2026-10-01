using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	[GeoNode("Mesh/Subdivide Mesh")]
	public class SubdivideMeshNode : GeoNode
	{
		public override void Define()
		{
			InGeometry("Mesh");
			InInt("Level", 1);
			OutGeometry("Mesh");
		}

		public override void Run(NodeContext ctx)
		{
			var g = ctx.Geometry("Mesh");
			if (g.Mesh != null) g.Mesh = MeshOps.Subdivide(g.Mesh, Mathf.Clamp(ctx.Int("Level"), 0, 6));
			ctx.Set("Mesh", g);
		}
	}
}
