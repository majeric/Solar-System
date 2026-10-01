using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	[GeoNode("Geometry/Bounding Box")]
	public class BoundingBoxNode : GeoNode
	{
		public override void Define()
		{
			InGeometry();
			OutGeometry("Bounding Box");
			Out("Min", ValueKind.Vector);
			Out("Max", ValueKind.Vector);
		}

		public override void Run(NodeContext ctx)
		{
			var g = ctx.GeometryRead();
			var b = g.Bounds();
			var box = CubeNode.Box(b.size);
			box.Transform(Matrix4x4.Translate(b.center));
			ctx.Set("Bounding Box", new Geometry { Mesh = box });
			ctx.Set("Min", b.min);
			ctx.Set("Max", b.max);
		}
	}
}
