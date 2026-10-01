using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	[GeoNode("Mesh/Cylinder")]
	public class CylinderNode : GeoNode
	{
		public override void Define()
		{
			InInt("Vertices", 16);
			InFloat("Radius", 1);
			InFloat("Depth", 2);
			InBool("Fill Caps", true);
			OutGeometry("Mesh");
			Out("Top", ValueKind.Bool);
			Out("Side", ValueKind.Bool);
			Out("Bottom", ValueKind.Bool);
		}

		public override void Run(NodeContext ctx)
		{
			var r = ctx.Float("Radius");
			var m = ConeNode.Build(Mathf.Max(3, ctx.Int("Vertices")), r, r, ctx.Float("Depth"), ctx.Bool("Fill Caps"));
			ctx.Set("Mesh", new Geometry { Mesh = m });
			ConeNode.SelectionOutputs(ctx, m);
		}
	}
}
