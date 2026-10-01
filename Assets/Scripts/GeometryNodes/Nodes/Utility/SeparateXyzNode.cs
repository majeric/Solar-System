using System;
using UnityEngine;

namespace GeometryNodes
{
	[GeoNode("Utility/Separate XYZ")]
	public class SeparateXyzNode : GeoNode
	{
		public override void Define()
		{
			InVector("Vector");
			Out("X", ValueKind.Float);
			Out("Y", ValueKind.Float);
			Out("Z", ValueKind.Float);
		}

		public override void Run(NodeContext ctx)
		{
			var v = ctx.Field("Vector");
			ctx.Set("X", Field.MapVecToFloat(v, v, (a, _) => a.x));
			ctx.Set("Y", Field.MapVecToFloat(v, v, (a, _) => a.y));
			ctx.Set("Z", Field.MapVecToFloat(v, v, (a, _) => a.z));
		}
	}
}
