using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	[GeoNode("Geometry/Join Geometry")]
	public class JoinGeometryNode : GeoNode
	{
		public override void Define()
		{
			for (var i = 1; i <= 8; i++) InGeometry("Geometry " + i);
			OutGeometry();
		}

		public override void Run(NodeContext ctx)
		{
			var parts = new List<Geometry>();
			for (var i = 1; i <= 8; i++) parts.Add(ctx.GeometryRead("Geometry " + i));
			ctx.Set("Geometry", Geometry.Join(parts));
		}
	}
}
