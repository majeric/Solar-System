using System;

namespace GeometryNodes
{
	[GeoNode("Utility/Boolean Math")]
	public class BooleanMathNode : GeoNode
	{
		public override void Define()
		{
			Setting("Operation", "And", "And", "Or", "Not", "Not And", "Nor", "Xor");
			InBool("A");
			InBool("B");
			Out("Result", ValueKind.Bool);
		}

		public override void Run(NodeContext ctx)
		{
			var op = ctx.Setting("Operation");
			var a = ctx.Field("A");
			var b = ctx.Field("B");
			Func<bool, bool, bool> f = op switch
			{
				"Or" => (x, y) => x || y,
				"Not" => (x, _) => !x,
				"Not And" => (x, y) => !(x && y),
				"Nor" => (x, y) => !(x || y),
				"Xor" => (x, y) => x ^ y,
				_ => (x, y) => x && y,
			};
			if (a.IsConstant && b.IsConstant)
			{
				ctx.Set("Result", f(a.Bool(), b.Bool()));
			}
			else
			{
				ctx.Set("Result", Field.Of(c =>
				{
					var x = a.Bools(c);
					var y = b.Bools(c);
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
