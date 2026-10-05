using UnityEngine;

namespace GeometryNodes
{
	/// Moves a curve sideways: a positive offset goes to the right looking along the curve (+X when it heads +Z).
	/// Corners are mitred so the new line stays parallel to both legs, up to MitreLimit times the offset at sharp
	/// corners. "Plan" offsets flat in XZ (the points keep their height), as kerbs and verges want; without it the
	/// side comes from the curve's own normal. Offset is a field on the curve's points.
	[GeoNode("Curve/Offset Curve")]
	public class OffsetCurveNode : GeoNode
	{
		private const float MitreLimit = 4;

		public override void Define()
		{
			SettingToggle("Plan", true);
			InGeometry("Curve");
			InFloat("Offset", 1);
			OutGeometry("Curve");
		}

		public override void Run(NodeContext ctx)
		{
			var g = ctx.Geometry("Curve");
			var c = g.Curves;
			if (c != null && c.PointCount > 0)
			{
				var plan = ctx.SettingBool("Plan");
				var offset = ctx.Field("Offset").Floats(new FieldContext(new Geometry { Curves = c }, Domain.Point, c.PointCount));
				var moved = c.Positions.ToArray();
				for (var s = 0; s < c.SplineCount; s++)
				{
					var n = c.SplineSize[s];
					if (n < 2)
					{
						continue;
					}
					var cyclic = c.Cyclic[s];
					var frames = plan ? null : MeshOps.CurveFrames(c, s);
					for (var i = 0; i < n; i++)
					{
						var p = c.Point(s, i);
						var up = plan ? Vector3.up : frames[i].Normal;
						var dIn = cyclic || i > 0 ? Dir(c.Point(s, (i + n - 1) % n), p, plan) : Vector3.zero;
						var dOut = cyclic || i < n - 1 ? Dir(p, c.Point(s, (i + 1) % n), plan) : Vector3.zero;
						var k = c.SplineStart[s] + i;
						moved[k] = p + Mitre(Right(up, dIn), Right(up, dOut)) * offset[k];
					}
				}

				for (var k = 0; k < moved.Length; k++)
				{
					c.Positions[k] = moved[k];
				}
			}

			ctx.Set("Curve", g);
		}

		/// The unit sides of the two legs averaged, lengthened so the offset lies the full distance from both
		private static Vector3 Mitre(Vector3 rIn, Vector3 rOut)
		{
			if (rIn == Vector3.zero)
			{
				return rOut;
			}
			if (rOut == Vector3.zero)
			{
				return rIn;
			}
			var m = rIn + rOut;
			// A hairpin has no mitre; keep to the incoming leg's side
			if (m.sqrMagnitude < 1e-8f)
			{
				return rIn;
			}
			m.Normalize();
			return m / Mathf.Max(Vector3.Dot(m, rIn), 1f / MitreLimit);
		}

		private static Vector3 Right(Vector3 up, Vector3 d)
		{
			if (d == Vector3.zero)
			{
				return Vector3.zero;
			}
			var r = Vector3.Cross(up, d);
			return r.sqrMagnitude > 1e-12f ? r.normalized : Vector3.zero;
		}

		private static Vector3 Dir(Vector3 a, Vector3 b, bool plan)
		{
			var d = b - a;
			if (plan)
			{
				d.y = 0;
			}
			return d.sqrMagnitude > 1e-12f ? d.normalized : Vector3.zero;
		}
	}
}
