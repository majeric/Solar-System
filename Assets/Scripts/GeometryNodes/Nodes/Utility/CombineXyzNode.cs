using UnityEngine;

namespace GeometryNodes
{
	[GeoNode("Utility/Combine XYZ")]
	public class CombineXyzNode : GeoNode
	{
		public override void Define()
		{
			InFloat("X");
			InFloat("Y");
			InFloat("Z");
			Out("Vector", ValueKind.Vector);
		}

		public override void Run(NodeContext ctx)
		{
			var x = ctx.Field("X");
			var y = ctx.Field("Y");
			var z = ctx.Field("Z");
			if (x.IsConstant && y.IsConstant && z.IsConstant)
			{
				ctx.Set("Vector", new Vector3(x.Float(), y.Float(), z.Float()));
			}
			else
			{
				ctx.Set("Vector", Field.Of(c =>
				{
					var a = x.Floats(c);
					var b = y.Floats(c);
					var d = z.Floats(c);
					var r = new Vector3[c.Count];
					for (var i = 0; i < r.Length; i++)
					{
						r[i] = new Vector3(a[i], b[i], d[i]);
					}
					return r;
				}));
			}
		}
	}
}
