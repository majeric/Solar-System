using UnityEngine;

namespace GeometryNodes
{
	/// Keeps the part of each spline between Start and End (factors 0..1 or lengths from the start), with new end
	/// points interpolated, attributes included. A cyclic spline is opened at its first point. Start and End are
	/// fields on the splines, so each can be trimmed differently.
	[GeoNode("Curve/Trim Curve")]
	public class TrimCurveNode : GeoNode
	{
		public override void Define()
		{
			Setting("Mode", "Factor", "Factor", "Length");
			InGeometry("Curve");
			InFloat("Start");
			InFloat("End", 1);
			OutGeometry("Curve");
		}

		public override void Run(NodeContext ctx)
		{
			var g = ctx.GeometryRead("Curve");
			var src = g.Curves;
			if (src == null || src.PointCount == 0)
			{
				ctx.Set("Curve", g.Clone());
				return;
			}

			var byLength = ctx.Setting("Mode") == "Length";
			var fc = new FieldContext(new Geometry { Curves = src }, Domain.Curve, src.SplineCount);
			var starts = ctx.Field("Start").Floats(fc);
			var ends = ctx.Field("End").Floats(fc);
			var w = new CurveWriter(src);
			for (var s = 0; s < src.SplineCount; s++)
			{
				var n = src.SplineSize[s];
				var first = src.SplineStart[s];
				if (n < 2)
				{
					for (var i = 0; i < n; i++)
					{
						w.Add(src.Positions[first + i], first + i, first + i, 0);
					}

					w.EndSpline(s, false);
					continue;
				}

				var cum = CurveEditOps.Cumulative(src, s);
				var total = cum[cum.Length - 1];
				var a = Mathf.Clamp(byLength ? starts[s] : starts[s] * total, 0, total);
				var b = Mathf.Clamp(byLength ? ends[s] : ends[s] * total, 0, total);
				if (b < a)
				{
					(a, b) = (b, a);
				}

				const float eps = 1e-5f;
				AddAt(w, src, s, cum, a);
				// The original points strictly inside the kept stretch (a cyclic spline's last entry is its closing
				// point, the first point again)
				for (var j = 0; j < cum.Length; j++)
				{
					if (cum[j] <= a + eps || cum[j] >= b - eps)
					{
						continue;
					}

					var k = first + j % n;
					w.Add(src.Positions[k], k, k, 0);
				}

				AddAt(w, src, s, cum, b);
				w.EndSpline(s, false);
			}

			ctx.Set("Curve", CurveEditOps.WithCurves(g, w.Finish()));
		}

		private static void AddAt(CurveWriter w, CurveData c, int s, float[] cum, float length)
		{
			CurveEditOps.Locate(cum, length, out var seg, out var t);
			var n = c.SplineSize[s];
			var a = c.SplineStart[s] + seg;
			var b = c.SplineStart[s] + (seg + 1) % n;
			w.Add(Vector3.Lerp(c.Positions[a], c.Positions[b], t), a, b, t);
		}
	}
}
