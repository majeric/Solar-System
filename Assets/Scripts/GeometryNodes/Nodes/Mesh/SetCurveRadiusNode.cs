using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	[GeoNode("Curve/Set Curve Radius")]
	public class SetCurveRadiusNode : GeoNode
	{
		public override void Define()
		{
			InGeometry("Curve");
			InSelection();
			InFloat("Radius", 1);
			OutGeometry("Curve");
		}

		public override void Run(NodeContext ctx)
		{
			var g = ctx.Geometry("Curve");
			if (g.Curves != null && g.Curves.PointCount > 0)
			{
				var fc = new FieldContext(g, Domain.Point, g.Curves.PointCount);
				var sel = ctx.Field("Selection").Bools(fc);
				var r = ctx.Field("Radius").Floats(fc);
				var a = g.Curves.PointAttrs.Get("radius")?.Floats() ?? Ones(g.Curves.PointCount);
				for (var i = 0; i < a.Length; i++) if (sel[i]) a[i] = r[i];
				g.Curves.PointAttrs.Set("radius", a);
			}

			ctx.Set("Curve", g);
		}

		private static float[] Ones(int n)
		{
			var a = new float[n];
			for (var i = 0; i < n; i++) a[i] = 1;
			return a;
		}
	}
}
