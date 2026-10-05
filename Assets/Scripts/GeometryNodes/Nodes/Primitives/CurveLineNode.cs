using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	[GeoNode("Curve/Curve Line")]
	public class CurveLineNode : GeoNode
	{
		public override void Define()
		{
			InVector("Start", Vector3.zero);
			InVector("End", new Vector3(0, 0, 1));
			InInt("Resolution", 2);
			OutGeometry("Curve");
		}

		public override void Run(NodeContext ctx)
		{
			var a = ctx.Vector("Start");
			var b = ctx.Vector("End");
			var n = Mathf.Max(2, ctx.Int("Resolution"));
			var pts = new List<Vector3>();
			for (var i = 0; i < n; i++)
			{
				pts.Add(Vector3.Lerp(a, b, i / (float)(n - 1)));
			}
			var c = new CurveData();
			c.AddSpline(pts, false);
			ctx.Set("Curve", new Geometry { Curves = c });
		}
	}
}
