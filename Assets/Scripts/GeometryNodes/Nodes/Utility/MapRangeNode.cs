using System;
using UnityEngine;

namespace GeometryNodes
{
	[GeoNode("Utility/Map Range")]
	public class MapRangeNode : GeoNode
	{
		public override void Define()
		{
			InFloat("Value", 1);
			InFloat("From Min", 0);
			InFloat("From Max", 1);
			InFloat("To Min", 0);
			InFloat("To Max", 1);
			InBool("Clamp", true);
			Out("Result", ValueKind.Float);
		}

		public override void Run(NodeContext ctx)
		{
			var v = ctx.Field("Value");
			var fmin = ctx.Field("From Min");
			var fmax = ctx.Field("From Max");
			var tmin = ctx.Field("To Min");
			var tmax = ctx.Field("To Max");
			var clamp = ctx.Bool("Clamp");
			var t = Field.Map(v, fmin, fmax, (x, lo, hi) => hi != lo ? (x - lo) / (hi - lo) : 0);
			if (clamp) t = Field.Map(t, Mathf.Clamp01);
			ctx.Set("Result", Field.Map(t, tmin, tmax, (f, lo, hi) => lo + (hi - lo) * f));
		}
	}
}
