using UnityEngine;

namespace GeometryNodes
{
	/// The position, tangent and normal at a factor or length along a curve, as fields: each element of the geometry
	/// that evaluates them (points, instances...) gets its own sample, so an Index-driven factor spreads points along
	/// a path. "All Curves" treats the splines as one, end to end; otherwise Curve Index picks the spline.
	[GeoNode("Curve/Sample Curve")]
	public class SampleCurveNode : GeoNode
	{
		public override void Define()
		{
			Setting("Mode", "Factor", "Factor", "Length");
			SettingToggle("All Curves", false);
			InGeometry("Curves");
			InFloat("Factor");
			InFloat("Length");
			InInt("Curve Index");
			Out("Position", ValueKind.Vector);
			Out("Tangent", ValueKind.Vector);
			Out("Normal", ValueKind.Vector);
		}

		public override void Run(NodeContext ctx)
		{
			var sampler = new Sampler(ctx.GeometryRead("Curves").Curves, ctx.Setting("Mode") == "Length", ctx.SettingBool("All Curves"),
				ctx.Field("Factor"), ctx.Field("Length"), ctx.Field("Curve Index"));
			ctx.Set("Position", Field.Of(c => sampler.Eval(c, 0)));
			ctx.Set("Tangent", Field.Of(c => sampler.Eval(c, 1)));
			ctx.Set("Normal", Field.Of(c => sampler.Eval(c, 2)));
		}

		private sealed class Sampler
		{
			private readonly CurveData _c;
			private readonly bool _byLength;
			private readonly bool _all;
			private readonly Field _factor;
			private readonly Field _length;
			private readonly Field _index;
			private readonly float[][] _cum;
			/// The length of all splines before each one, ending with the total (for All Curves)
			private readonly float[] _starts;
			private MeshOps.Frame[][] _frames;

			public Sampler(CurveData c, bool byLength, bool all, Field factor, Field length, Field index)
			{
				_c = c;
				_byLength = byLength;
				_all = all;
				_factor = factor;
				_length = length;
				_index = index;
				if (c == null)
				{
					return;
				}
				_cum = new float[c.SplineCount][];
				_starts = new float[c.SplineCount + 1];
				for (var s = 0; s < c.SplineCount; s++)
				{
					_cum[s] = CurveEditOps.Cumulative(c, s);
					_starts[s + 1] = _starts[s] + _cum[s][_cum[s].Length - 1];
				}
			}

			/// what: 0 position, 1 tangent, 2 normal
			public Vector3[] Eval(FieldContext ctx, int what)
			{
				var r = new Vector3[ctx.Count];
				if (_c == null || _c.SplineCount == 0 || ctx.Count == 0)
				{
					return r;
				}
				var amount = (_byLength ? _length : _factor).Floats(ctx);
				var index = _all ? null : _index.Ints(ctx);
				var total = _starts[_c.SplineCount];
				for (var i = 0; i < r.Length; i++)
				{
					int s;
					float along;
					if (_all)
					{
						var l = Mathf.Clamp(_byLength ? amount[i] : amount[i] * total, 0, total);
						CurveEditOps.Locate(_starts, l, out s, out _);
						along = l - _starts[s];
					}
					else
					{
						s = Mathf.Clamp(index[i], 0, _c.SplineCount - 1);
						along = _byLength ? amount[i] : amount[i] * _cum[s][_cum[s].Length - 1];
					}

					r[i] = Sample(s, along, what);
				}

				return r;
			}

			private Vector3 Sample(int s, float along, int what)
			{
				var n = _c.SplineSize[s];
				if (n == 0)
				{
					return what == 0 ? Vector3.zero : what == 1 ? Vector3.forward : Vector3.up;
				}
				CurveEditOps.Locate(_cum[s], along, out var a, out var t);
				var b = n > 1 ? (a + 1) % n : a;
				var pa = _c.Point(s, a);
				var pb = _c.Point(s, b);
				if (what == 0)
				{
					return Vector3.Lerp(pa, pb, t);
				}

				// The segment's own direction, so a polyline's samples run exactly along its legs
				var d = pb - pa;
				var frames = Frames(s);
				var tangent = d.sqrMagnitude > 1e-12f ? d.normalized : frames[a].Tangent;
				if (what == 1)
				{
					return tangent;
				}
				var normal = Vector3.ProjectOnPlane(Vector3.Lerp(frames[a].Normal, frames[b].Normal, t), tangent);
				return normal.sqrMagnitude > 1e-12f ? normal.normalized : frames[a].Normal;
			}

			private MeshOps.Frame[] Frames(int s)
			{
				_frames ??= new MeshOps.Frame[_c.SplineCount][];
				return _frames[s] ??= MeshOps.CurveFrames(_c, s);
			}
		}
	}
}
