using System;
using UnityEngine;

namespace GeometryNodes
{
	[GeoNode("Utility/Clamp")]
	public class ClampNode : GeoNode
	{
		public override void Define()
		{
			InFloat("Value", 1);
			InFloat("Min", 0);
			InFloat("Max", 1);
			Out("Result", ValueKind.Float);
		}

		public override void Run(NodeContext ctx)
		{
			ctx.Set("Result", Field.Map(ctx.Field("Value"), ctx.Field("Min"), ctx.Field("Max"), (x, lo, hi) => Mathf.Clamp(x, lo, hi)));
		}
	}
}
