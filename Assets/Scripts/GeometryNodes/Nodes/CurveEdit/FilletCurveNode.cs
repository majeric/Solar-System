using UnityEngine;

namespace GeometryNodes
{
	/// Rounds each corner of a poly curve into a circular arc of Count points whose ends touch the two legs. Radius
	/// is a field on the curve's points. "Limit Radius" shrinks a fillet that would not fit, sharing each leg between
	/// the corners at its two ends, so short zig-zags don't loop back on themselves. Open ends stay put.
	[GeoNode("Curve/Fillet Curve")]
	public class FilletCurveNode : GeoNode
	{
		public override void Define()
		{
			InGeometry("Curve");
			InFloat("Radius", 0.5f);
			InInt("Count", 4);
			InBool("Limit Radius", true);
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

			var radius = ctx.Field("Radius").Floats(new FieldContext(new Geometry { Curves = src }, Domain.Point, src.PointCount));
			var count = Mathf.Max(2, ctx.Int("Count"));
			var limit = ctx.Bool("Limit Radius");
			var w = new CurveWriter(src);
			for (var s = 0; s < src.SplineCount; s++)
			{
				var n = src.SplineSize[s];
				var first = src.SplineStart[s];
				var cyclic = src.Cyclic[s];
				for (var i = 0; i < n; i++)
				{
					var k = first + i;
					var p = src.Positions[k];
					if (n < 3 || (!cyclic && (i == 0 || i == n - 1)) || radius[k] <= 0)
					{
						w.Add(p, k, k, 0);
						continue;
					}

					var ka = first + (i + n - 1) % n;
					var kb = first + (i + 1) % n;
					var la = Vector3.Distance(src.Positions[ka], p);
					var lb = Vector3.Distance(src.Positions[kb], p);
					if (la < 1e-6f || lb < 1e-6f)
					{
						w.Add(p, k, k, 0);
						continue;
					}

					var u = (src.Positions[ka] - p) / la;
					var v = (src.Positions[kb] - p) / lb;
					// The angle between the legs: near 180 degrees is no corner at all, near 0 a reversal
					var angle = Mathf.Acos(Mathf.Clamp(Vector3.Dot(u, v), -1, 1));
					if (angle > Mathf.PI - 1e-3f || angle < 1e-3f)
					{
						w.Add(p, k, k, 0);
						continue;
					}

					var tanHalf = Mathf.Tan(angle / 2);
					var d = radius[k] / tanHalf;
					if (limit)
					{
						var shareA = !cyclic && i == 1 ? 1f : 0.5f;
						var shareB = !cyclic && i == n - 2 ? 1f : 0.5f;
						d = Mathf.Min(d, Mathf.Min(la * shareA, lb * shareB));
					}

					var r = d * tanHalf;
					var centre = p + (u + v).normalized * (r / Mathf.Sin(angle / 2));
					var e1 = p + u * d - centre;
					var e2 = p + v * d - centre;
					for (var j = 0; j < count; j++)
					{
						var f = j / (float)(count - 1);
						var q = centre + Vector3.Slerp(e1, e2, f);
						// Attributes run from the first tangent point in to the corner, then out to the second
						if (f < 0.5f)
						{
							w.Add(q, k, ka, (1 - 2 * f) * d / la);
						}
						else
						{
							w.Add(q, k, kb, (2 * f - 1) * d / lb);
						}
					}
				}

				w.EndSpline(s, cyclic);
			}

			ctx.Set("Curve", CurveEditOps.WithCurves(g, w.Finish()));
		}
	}
}
