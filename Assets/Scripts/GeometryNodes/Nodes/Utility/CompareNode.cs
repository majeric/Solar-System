using System;
using UnityEngine;

namespace GeometryNodes
{
	[GeoNode("Utility/Compare")]
	public class CompareNode : GeoNode
	{
		public override void Define()
		{
			Setting("Operation", "Less Than", "Less Than", "Less Equal", "Greater Than", "Greater Equal", "Equal", "Not Equal");
			InFloat("A");
			InFloat("B");
			InFloat("Epsilon", 0.001f);
			Out("Result", ValueKind.Bool);
		}

		public override void Run(NodeContext ctx)
		{
			var op = ctx.Setting("Operation");
			var a = ctx.Field("A");
			var b = ctx.Field("B");
			var e = ctx.Float("Epsilon");
			Func<float, float, bool> f = op switch
			{
				"Less Equal" => (x, y) => x <= y,
				"Greater Than" => (x, y) => x > y,
				"Greater Equal" => (x, y) => x >= y,
				"Equal" => (x, y) => Mathf.Abs(x - y) <= e,
				"Not Equal" => (x, y) => Mathf.Abs(x - y) > e,
				_ => (x, y) => x < y,
			};
			if (a.IsConstant && b.IsConstant)
			{
				ctx.Set("Result", f(a.Float(), b.Float()));
			}
			else
			{
				ctx.Set("Result", Field.Of(c =>
				{
					var x = a.Floats(c);
					var y = b.Floats(c);
					var r = new bool[c.Count];
					for (var i = 0; i < r.Length; i++)
					{
						r[i] = f(x[i], y[i]);
					}
					return r;
				}));
			}
		}
	}
}
