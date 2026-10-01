using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	/// A quadratic Bezier curve as a poly line
	[GeoNode("Curve/Quadratic Bezier")]
	public class QuadraticBezierNode : GeoNode
	{
		public override void Define()
		{
			InInt("Resolution", 16);
			InVector("Start", new Vector3(-1, 0, 0));
			InVector("Middle", new Vector3(0, 0, 2));
			InVector("End", new Vector3(1, 0, 0));
			OutGeometry("Curve");
		}

		public override void Run(NodeContext ctx)
		{
			var n = Mathf.Max(2, ctx.Int("Resolution"));
			var a = ctx.Vector("Start");
			var b = ctx.Vector("Middle");
			var c = ctx.Vector("End");
			var pts = new List<Vector3>();
			for (var i = 0; i < n; i++)
			{
				var t = i / (float)(n - 1);
				pts.Add((1 - t) * (1 - t) * a + 2 * (1 - t) * t * b + t * t * c);
			}

			var curve = new CurveData();
			curve.AddSpline(pts, false);
			ctx.Set("Curve", new Geometry { Curves = curve });
		}
	}
}
