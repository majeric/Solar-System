using System;
using UnityEngine;

namespace GeometryNodes
{
	[GeoNode("Utility/Float to Integer")]
	public class FloatToIntegerNode : GeoNode
	{
		public override void Define()
		{
			Setting("Mode", "Round", "Round", "Floor", "Ceil", "Truncate");
			InFloat("Float");
			Out("Integer", ValueKind.Int);
		}

		public override void Run(NodeContext ctx)
		{
			var mode = ctx.Setting("Mode");
			var f = ctx.Field("Float");
			Func<float, int> op = mode switch
			{
				"Floor" => Mathf.FloorToInt,
				"Ceil" => Mathf.CeilToInt,
				"Truncate" => x => (int)Math.Truncate(x),
				_ => Mathf.RoundToInt,
			};
			ctx.Set("Integer", Field.Of(c =>
			{
				var x = f.Floats(c);
				var r = new int[c.Count];
				for (var i = 0; i < r.Length; i++)
				{
					r[i] = op(x[i]);
				}
				return r;
			}));
		}
	}
}
