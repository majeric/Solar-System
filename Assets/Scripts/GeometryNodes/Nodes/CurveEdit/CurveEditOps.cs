using System;
using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	/// Shared pieces of the curve editing nodes: running lengths along a spline, finding the point at a length, and
	/// blending point attributes onto points made between others
	public static class CurveEditOps
	{
		/// A spline's segments; a cyclic one has its closing segment too
		public static int SegmentCount(CurveData c, int s)
		{
			var n = c.SplineSize[s];
			if (n < 2)
			{
				return 0;
			}
			return c.Cyclic[s] ? n : n - 1;
		}

		/// The length along the spline at the start of each segment, ending with the total (one entry per segment + 1)
		public static float[] Cumulative(CurveData c, int s)
		{
			var segs = SegmentCount(c, s);
			var n = c.SplineSize[s];
			var cum = new float[segs + 1];
			for (var k = 0; k < segs; k++)
			{
				cum[k + 1] = cum[k] + Vector3.Distance(c.Point(s, k), c.Point(s, (k + 1) % n));
			}
			return cum;
		}

		/// The segment a length along the spline falls in and how far along it (0..1); lengths outside are clamped
		public static void Locate(float[] cum, float length, out int seg, out float t)
		{
			var segs = cum.Length - 1;
			if (segs <= 0)
			{
				seg = 0;
				t = 0;
				return;
			}

			length = Mathf.Clamp(length, 0, cum[segs]);
			int lo = 0, hi = segs - 1;
			while (lo < hi)
			{
				var mid = (lo + hi + 1) >> 1;
				if (cum[mid] <= length)
				{
					lo = mid;
				}
				else
				{
					hi = mid - 1;
				}
			}

			seg = lo;
			var len = cum[seg + 1] - cum[seg];
			t = len > 0 ? Mathf.Clamp01((length - cum[seg]) / len) : 0;
		}

		/// The geometry with its curves replaced and every other part kept
		public static Geometry WithCurves(Geometry g, CurveData curves)
		{
			var r = new Geometry { Mesh = g.Mesh?.Clone(), Points = g.Points?.Clone(), Curves = curves, Instances = g.Instances?.Clone() };
			r.Colliders.AddRange(g.Colliders);
			return r;
		}

		/// An attribute for new points, each blended from two source elements: numbers, vectors and colours linearly,
		/// the "rotation" Euler angles through quaternions (so 350 and 10 degrees meet at 0), and whole values
		/// (ints, bools) from the nearer source
		public static Attribute Blend(Attribute a, string name, List<int> from, List<int> to, List<float> t)
		{
			var n = from.Count;
			switch (a.Data)
			{
				case float[] f:
				{
					var r = new float[n];
					for (var i = 0; i < n; i++)
					{
						r[i] = Mathf.Lerp(f[from[i]], f[to[i]], t[i]);
					}
					return new Attribute { Kind = a.Kind, Data = r };
				}
				case Vector3[] v:
				{
					var r = new Vector3[n];
					var euler = name == "rotation";
					for (var i = 0; i < n; i++)
					{
						r[i] = euler
							? Quaternion.Slerp(Quaternion.Euler(v[from[i]]), Quaternion.Euler(v[to[i]]), t[i]).eulerAngles
							: Vector3.Lerp(v[from[i]], v[to[i]], t[i]);
					}

					return new Attribute { Kind = a.Kind, Data = r };
				}
				case Color[] c:
				{
					var r = new Color[n];
					for (var i = 0; i < n; i++)
					{
						r[i] = Color.Lerp(c[from[i]], c[to[i]], t[i]);
					}
					return new Attribute { Kind = a.Kind, Data = r };
				}
				default:
				{
					var r = Array.CreateInstance(a.Data.GetType().GetElementType(), n);
					for (var i = 0; i < n; i++)
					{
						r.SetValue(a.Data.GetValue(t[i] < 0.5f ? from[i] : to[i]), i);
					}
					return new Attribute { Kind = a.Kind, Data = r };
				}
			}
		}
	}

	/// Builds a new curve point by point, remembering which two source points each lies between, so the source's
	/// point attributes (radius, colour...) follow onto the new points when it's finished
	public sealed class CurveWriter
	{
		public readonly CurveData Result = new();
		private readonly CurveData _source;
		private readonly List<Vector3> _spline = new();
		private readonly List<int> _from = new();
		private readonly List<int> _to = new();
		private readonly List<float> _t = new();
		private readonly List<int> _splines = new();

		public CurveWriter(CurveData source) => _source = source;

		/// A point made between source points a and b (indices into the whole curve), blend t from a to b
		public void Add(Vector3 p, int a, int b, float t)
		{
			_spline.Add(p);
			_from.Add(a);
			_to.Add(b);
			_t.Add(t);
		}

		/// Closes the spline being written; it takes the spline attributes of the source spline given
		public void EndSpline(int sourceSpline, bool cyclic)
		{
			Result.AddSpline(_spline, cyclic);
			_spline.Clear();
			_splines.Add(sourceSpline);
		}

		public CurveData Finish()
		{
			foreach (var name in _source.PointAttrs.Names)
			{
				Result.PointAttrs.Set(name, CurveEditOps.Blend(_source.PointAttrs.Get(name), name, _from, _to, _t));
			}

			Result.SplineAttrs.CopyFrom(_source.SplineAttrs, _splines);
			return Result;
		}
	}
}
