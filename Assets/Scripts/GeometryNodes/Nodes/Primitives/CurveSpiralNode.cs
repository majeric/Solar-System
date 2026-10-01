using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	[GeoNode("Curve/Curve Spiral")]
	public class CurveSpiralNode : GeoNode
	{
		public override void Define()
		{
			InInt("Resolution", 32);
			InFloat("Rotations", 2);
			InFloat("Start Radius", 1);
			InFloat("End Radius", 2);
			InFloat("Height", 2);
			InBool("Reverse");
			OutGeometry("Curve");
		}

		public override void Run(NodeContext ctx)
		{
			var n = Mathf.Max(2, ctx.Int("Resolution"));
			var rot = ctx.Float("Rotations");
			var r0 = ctx.Float("Start Radius");
			var r1 = ctx.Float("End Radius");
			var h = ctx.Float("Height");
			var dir = ctx.Bool("Reverse") ? -1 : 1;
			var pts = new List<Vector3>();
			for (var i = 0; i < n; i++)
			{
				var t = i / (float)(n - 1);
				var a = t * rot * Mathf.PI * 2 * dir;
				var r = Mathf.Lerp(r0, r1, t);
				pts.Add(new Vector3(Mathf.Cos(a) * r, t * h, Mathf.Sin(a) * r));
			}

			var c = new CurveData();
			c.AddSpline(pts, false);
			ctx.Set("Curve", new Geometry { Curves = c });
		}
	}
}
