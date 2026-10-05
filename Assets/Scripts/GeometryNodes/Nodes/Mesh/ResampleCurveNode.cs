using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	[GeoNode("Curve/Resample Curve")]
	public class ResampleCurveNode : GeoNode
	{
		public override void Define()
		{
			Setting("Mode", "Count", "Count", "Length");
			InGeometry("Curve");
			InInt("Count", 10);
			InFloat("Length", 1);
			OutGeometry("Curve");
		}

		public override void Run(NodeContext ctx)
		{
			var g = ctx.GeometryRead("Curve");
			if (g.Curves == null)
			{
				ctx.Set("Curve", g.Clone());
				return;
			}

			// Each new point blends the attributes (radius, colour...) of the two points it lies between, as Trim and
			// Fillet do (it used to drop them)
			var byLength = ctx.Setting("Mode") == "Length";
			var count = Mathf.Max(2, ctx.Int("Count"));
			var length = Mathf.Max(1e-4f, ctx.Float("Length"));
			var curves = g.Curves;
			var writer = new CurveWriter(curves);
			for (var s = 0; s < curves.SplineCount; s++)
			{
				var size = curves.SplineSize[s];
				if (size == 0)
				{
					continue;
				}
				var cyclic = curves.Cyclic[s];
				var cum = CurveEditOps.Cumulative(curves, s);
				var total = cum[cum.Length - 1];
				var n = byLength ? Mathf.Max(2, Mathf.RoundToInt(total / length) + 1) : count;
				var steps = cyclic ? n : n - 1;
				for (var i = 0; i < n; i++)
				{
					CurveEditOps.Locate(cum, steps > 0 ? total * i / steps : 0, out var seg, out var t);
					var a = curves.SplineStart[s] + seg;
					var b = curves.SplineStart[s] + (seg + 1) % size;
					writer.Add(Vector3.Lerp(curves.Positions[a], curves.Positions[b], t), a, b, t);
				}

				writer.EndSpline(s, cyclic);
			}

			ctx.Set("Curve", CurveEditOps.WithCurves(g, writer.Finish()));
		}

		/// n points evenly spaced by arc length (a cyclic spline gets n points round it, none repeated)
		public static List<Vector3> Sample(CurveData c, int s, int n)
		{
			var pts = new List<Vector3>();
			var size = c.SplineSize[s];
			if (size == 0)
			{
				return pts;
			}
			var cyclic = c.Cyclic[s];
			var total = c.Length(s);
			var segCount = cyclic ? size : size - 1;
			var steps = cyclic ? n : n - 1;
			for (var i = 0; i < n; i++)
			{
				var target = steps > 0 ? total * i / steps : 0;
				var run = 0f;
				var placed = false;
				for (var k = 0; k < segCount; k++)
				{
					var a = c.Point(s, k);
					var b = c.Point(s, (k + 1) % size);
					var len = Vector3.Distance(a, b);
					if (run + len >= target || k == segCount - 1)
					{
						pts.Add(len > 0 ? Vector3.Lerp(a, b, Mathf.Clamp01((target - run) / len)) : a);
						placed = true;
						break;
					}

					run += len;
				}

				if (!placed)
				{
					pts.Add(c.Point(s, size - 1));
				}
			}

			return pts;
		}
	}
}
