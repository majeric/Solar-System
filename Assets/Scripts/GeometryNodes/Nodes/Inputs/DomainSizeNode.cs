using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	[GeoNode("Input/Domain Size")]
	public class DomainSizeNode : GeoNode
	{
		public override void Define()
		{
			InGeometry();
			Out("Point Count", ValueKind.Int);
			Out("Face Count", ValueKind.Int);
			Out("Spline Count", ValueKind.Int);
			Out("Instance Count", ValueKind.Int);
		}

		public override void Run(NodeContext ctx)
		{
			var g = ctx.GeometryRead();
			ctx.Set("Point Count", g.Count(Domain.Point));
			ctx.Set("Face Count", g.Count(Domain.Face));
			ctx.Set("Spline Count", g.Count(Domain.Curve));
			ctx.Set("Instance Count", g.Count(Domain.Instance));
		}
	}
}
