using UnityEngine;

namespace GeometryNodes
{
	[GeoNode("Utility/Map Range")]
	public class MapRangeNode : GeoNode
	{
		public override void Define()
		{
			Setting("Interpolation", "Linear", "Linear", "Smooth Step", "Smoother Step");
			InFloat("Value", 1);
			InFloat("From Min");
			InFloat("From Max", 1);
			InFloat("To Min");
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
			if (clamp)
			{
				t = Field.Map(t, Mathf.Clamp01);
			}
			// Blender clamps the smooth steps whatever Clamp says
			var interpolation = ctx.Setting("Interpolation");
			if (interpolation == "Smooth Step")
			{
				t = Field.Map(t, x => { x = Mathf.Clamp01(x); return x * x * (3 - 2 * x); });
			}
			else if (interpolation == "Smoother Step")
			{
				t = Field.Map(t, x => { x = Mathf.Clamp01(x); return x * x * x * (x * (6 * x - 15) + 10); });
			}
			ctx.Set("Result", Field.Map(t, tmin, tmax, (f, lo, hi) => lo + (hi - lo) * f));
		}
	}
}
