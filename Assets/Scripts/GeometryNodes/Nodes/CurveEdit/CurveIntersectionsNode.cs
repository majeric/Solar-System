using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	/// The points where curves cross in plan (XZ, heights ignored, so a skywalk crosses the path under it): every
	/// spline of Curves against every other, or with Curves B connected each of Curves' splines against each of B's.
	/// Self adds where a spline crosses itself. Curves that touch (an end on another's side, a junction) meet at one
	/// point; parallel and overlapping stretches have none. Tolerance is how near counts as touching and how close two
	/// finds of one crossing are taken as one. One point per crossing and pair of splines, at curve A's height, with
	/// the point attributes curve_a and curve_b (the two spline indices; a &lt; b within one geometry, a = b on Self),
	/// factor_a/factor_b and length_a/length_b (how far along each spline), height_a/height_b (each curve's own
	/// height there), direction_a/direction_b (each curve's direction), rotation facing between the two directions in
	/// plan, and normal up.
	[GeoNode("Curve/Curve Intersections")]
	public class CurveIntersectionsNode : GeoNode
	{
		public override void Define()
		{
			InGeometry("Curves");
			InGeometry("Curves B");
			InBool("Self");
			InFloat("Tolerance", 0.01f);
			OutGeometry("Points");
			Out("Curve A", ValueKind.Int);
			Out("Curve B", ValueKind.Int);
			Out("Factor A", ValueKind.Float);
			Out("Factor B", ValueKind.Float);
		}

		/// One straight piece of a spline, with how far along the spline it starts
		private struct Segment
		{
			public int Set, Spline, Index;
			public Vector3 A, B;
			public float Start, MinX, MaxX;
		}

		/// A crossing as found: on spline a of set 0 (or the only set) and spline b, so far along each
		private struct Hit
		{
			public int A, B;
			public float LengthA, LengthB;
			public Vector3 OnA, OnB, DirA, DirB;
		}

		public override void Run(NodeContext ctx)
		{
			var a = ctx.GeometryRead("Curves").Curves;
			var hasB = ctx.IsConnected("Curves B");
			var b = hasB ? ctx.GeometryRead("Curves B").Curves : null;
			var self = !hasB && ctx.Bool("Self");
			var tol = Mathf.Max(1e-5f, ctx.Float("Tolerance"));
			var hits = Find(a, b, hasB, self, tol);

			var points = new PointCloud();
			var n = hits.Count;
			var curveA = new int[n];
			var curveB = new int[n];
			var factorA = new float[n];
			var factorB = new float[n];
			var lengthA = new float[n];
			var lengthB = new float[n];
			var heightA = new float[n];
			var heightB = new float[n];
			var dirA = new Vector3[n];
			var dirB = new Vector3[n];
			var rotations = new Vector3[n];
			var normals = new Vector3[n];
			for (var i = 0; i < n; i++)
			{
				var h = hits[i];
				points.Add(h.OnA);
				curveA[i] = h.A;
				curveB[i] = h.B;
				lengthA[i] = h.LengthA;
				lengthB[i] = h.LengthB;
				var totalA = Total(a, h.A);
				var totalB = Total(hasB ? b : a, h.B);
				factorA[i] = totalA > 0 ? h.LengthA / totalA : 0;
				factorB[i] = totalB > 0 ? h.LengthB / totalB : 0;
				heightA[i] = h.OnA.y;
				heightB[i] = h.OnB.y;
				dirA[i] = h.DirA;
				dirB[i] = h.DirB;
				// Between the two directions in plan; curves meeting head on (touching) face along A
				var pa = new Vector2(h.DirA.x, h.DirA.z).normalized;
				var pb = new Vector2(h.DirB.x, h.DirB.z).normalized;
				var mid = pa + pb;
				if (mid.sqrMagnitude < 1e-6f)
				{
					mid = pa;
				}

				rotations[i] = new Vector3(0, Mathf.Atan2(mid.x, mid.y) * Mathf.Rad2Deg, 0);
				normals[i] = Vector3.up;
			}

			points.Attrs.Set("curve_a", curveA);
			points.Attrs.Set("curve_b", curveB);
			points.Attrs.Set("factor_a", factorA);
			points.Attrs.Set("factor_b", factorB);
			points.Attrs.Set("length_a", lengthA);
			points.Attrs.Set("length_b", lengthB);
			points.Attrs.Set("height_a", heightA);
			points.Attrs.Set("height_b", heightB);
			points.Attrs.Set("direction_a", dirA);
			points.Attrs.Set("direction_b", dirB);
			points.Attrs.Set("rotation", rotations);
			points.Attrs.Set("normal", normals);
			ctx.Set("Points", new Geometry { Points = points });
			ctx.Set("Curve A", MeshOps.AttributeField("curve_a", ValueKind.Int));
			ctx.Set("Curve B", MeshOps.AttributeField("curve_b", ValueKind.Int));
			ctx.Set("Factor A", MeshOps.AttributeField("factor_a", ValueKind.Float));
			ctx.Set("Factor B", MeshOps.AttributeField("factor_b", ValueKind.Float));
		}

		private static float Total(CurveData c, int s)
		{
			var cum = CurveEditOps.Cumulative(c, s);
			return cum[cum.Length - 1];
		}

		/// Every crossing, sorted by spline pair and then along A. The segments are swept in order of their least x, so
		/// only those whose spans in x overlap are tested against each other.
		private static List<Hit> Find(CurveData a, CurveData b, bool hasB, bool self, float tol)
		{
			var segs = new List<Segment>();
			Add(segs, a, 0);
			if (hasB)
			{
				Add(segs, b, 1);
			}

			segs.Sort((p, q) => p.MinX.CompareTo(q.MinX));
			var totals = new Dictionary<(int, int), float>();
			float TotalOf(int set, int s)
			{
				if (!totals.TryGetValue((set, s), out var t))
				{
					totals[(set, s)] = t = Total(set == 0 ? a : b, s);
				}

				return t;
			}

			var hits = new List<Hit>();
			for (var i = 0; i < segs.Count; i++)
			{
				var p = segs[i];
				for (var j = i + 1; j < segs.Count && segs[j].MinX <= p.MaxX + tol; j++)
				{
					var q = segs[j];
					if (hasB && p.Set == q.Set)
					{
						continue;
					}

					if (!hasB && p.Spline == q.Spline && !self)
					{
						continue;
					}

					// Curves' segment first, then B's (or the lower spline index, or the earlier along a self crossing)
					var first = p;
					var second = q;
					if (hasB ? p.Set > q.Set : p.Spline > q.Spline || (p.Spline == q.Spline && p.Index > q.Index))
					{
						(first, second) = (second, first);
					}

					if (!Cross(first, second, tol, out var t, out var u))
					{
						continue;
					}

					var h = new Hit
					{
						A = first.Spline, B = second.Spline,
						LengthA = first.Start + t * Vector3.Distance(first.A, first.B),
						LengthB = second.Start + u * Vector3.Distance(second.A, second.B),
						OnA = Vector3.Lerp(first.A, first.B, t), OnB = Vector3.Lerp(second.A, second.B, u),
						DirA = Tangent(first.Set == 0 ? a : b, first, t), DirB = Tangent(second.Set == 0 ? a : b, second, u),
					};
					var totalA = TotalOf(first.Set, first.Spline);
					var totalB = TotalOf(second.Set, second.Spline);
					// On a closed spline the end is the start: a crossing there is at 0
					if (Closed(first.Set == 0 ? a : b, first.Spline) && h.LengthA >= totalA - tol)
					{
						h.LengthA = 0;
					}

					if (Closed(second.Set == 0 ? a : b, second.Spline) && h.LengthB >= totalB - tol)
					{
						h.LengthB = 0;
					}

					// A self crossing reads from its earlier place along the spline to its later one, whichever segments
					// found it
					if (!hasB && h.A == h.B && h.LengthA > h.LengthB)
					{
						h = new Hit { A = h.A, B = h.B, LengthA = h.LengthB, LengthB = h.LengthA, OnA = h.OnB, OnB = h.OnA, DirA = h.DirB, DirB = h.DirA };
					}

					// A spline meeting itself where its pieces join (or where a closed one's end meets its start) isn't
					// a crossing
					if (first.Set == second.Set && first.Spline == second.Spline && Apart(h.LengthA, h.LengthB, totalA, Closed(first.Set == 0 ? a : b, first.Spline)) <= 2 * tol)
					{
						continue;
					}

					if (Seen(hits, h, tol, totalA, totalB, a, hasB ? b : a))
					{
						continue;
					}

					hits.Add(h);
				}
			}

			hits.Sort((p, q) => p.A != q.A ? p.A.CompareTo(q.A) : p.B != q.B ? p.B.CompareTo(q.B) : p.LengthA.CompareTo(q.LengthA));
			return hits;
		}

		private static void Add(List<Segment> segs, CurveData c, int set)
		{
			if (c == null)
			{
				return;
			}

			for (var s = 0; s < c.SplineCount; s++)
			{
				var n = c.SplineSize[s];
				var count = CurveEditOps.SegmentCount(c, s);
				var along = 0f;
				for (var k = 0; k < count; k++)
				{
					var p = c.Point(s, k);
					var q = c.Point(s, (k + 1) % n);
					var length = Vector3.Distance(p, q);
					if (new Vector2(q.x - p.x, q.z - p.z).sqrMagnitude > 1e-12f)
					{
						segs.Add(new Segment { Set = set, Spline = s, Index = k, A = p, B = q, Start = along, MinX = Mathf.Min(p.x, q.x), MaxX = Mathf.Max(p.x, q.x) });
					}

					along += length;
				}
			}
		}

		/// Where two segments meet in plan: t along p, u along q (0..1). Ends within tol of the other count (touching);
		/// parallel segments never meet.
		private static bool Cross(Segment p, Segment q, float tol, out float t, out float u)
		{
			var r = new Vector2(p.B.x - p.A.x, p.B.z - p.A.z);
			var s = new Vector2(q.B.x - q.A.x, q.B.z - q.A.z);
			var w = new Vector2(q.A.x - p.A.x, q.A.z - p.A.z);
			var rl = r.magnitude;
			var sl = s.magnitude;
			var denom = r.x * s.y - r.y * s.x;
			t = u = 0;
			if (Mathf.Abs(denom) <= 1e-6f * rl * sl)
			{
				// Parallel: only one straight on from the other, end to end, meets (at that end); side by side or
				// overlapping stretches have no one point
				if (Mathf.Abs(w.x * r.y - w.y * r.x) / rl > tol)
				{
					return false;
				}

				var ta = Vector2.Dot(w, r) / (rl * rl);
				var tb = Vector2.Dot(w + s, r) / (rl * rl);
				var lo = Mathf.Max(0, Mathf.Min(ta, tb));
				var hi = Mathf.Min(1, Mathf.Max(ta, tb));
				if (hi < lo - tol / rl || (hi - lo) * rl > tol)
				{
					return false;
				}

				t = Mathf.Clamp01((lo + hi) / 2);
				u = Mathf.Clamp01(Vector2.Dot(r * t - w, s) / (sl * sl));
				return true;
			}

			t = (w.x * s.y - w.y * s.x) / denom;
			u = (w.x * r.y - w.y * r.x) / denom;
			var tt = tol / rl;
			var tu = tol / sl;
			if (t < -tt || t > 1 + tt || u < -tu || u > 1 + tu)
			{
				return false;
			}

			t = Mathf.Clamp01(t);
			u = Mathf.Clamp01(u);
			return true;
		}

		/// A segment's direction t along it; at a point between two segments, between theirs (as the curve turns there)
		private static Vector3 Tangent(CurveData c, Segment seg, float t)
		{
			var d = (seg.B - seg.A).normalized;
			var n = c.SplineSize[seg.Spline];
			var count = CurveEditOps.SegmentCount(c, seg.Spline);
			var cyclic = c.Cyclic[seg.Spline];
			var length = Vector3.Distance(seg.A, seg.B);
			Vector3 Dir(int k) => (c.Point(seg.Spline, (k + 1) % n) - c.Point(seg.Spline, k)).normalized;
			var turned = d;
			if (t * length <= 1e-4f && (seg.Index > 0 || cyclic))
			{
				turned = d + Dir((seg.Index - 1 + count) % count);
			}
			else if ((1 - t) * length <= 1e-4f && (seg.Index < count - 1 || cyclic))
			{
				turned = d + Dir((seg.Index + 1) % count);
			}

			// A hairpin turns right round: keep the segment's own
			return turned.sqrMagnitude > 1e-6f ? turned.normalized : d;
		}

		/// A cyclic spline, or one whose last point is back on its first
		private static bool Closed(CurveData c, int s)
		{
			var n = c.SplineSize[s];
			return c.Cyclic[s] || (n > 2 && (c.Point(s, 0) - c.Point(s, n - 1)).sqrMagnitude < 1e-10f);
		}

		/// How far apart two lengths along a spline are, the short way round on a closed one
		private static float Apart(float x, float y, float total, bool closed)
		{
			var d = Mathf.Abs(x - y);
			return closed ? Mathf.Min(d, total - d) : d;
		}

		/// The same crossing found again, by the next segment where it falls on a point between two
		private static bool Seen(List<Hit> hits, Hit h, float tol, float totalA, float totalB, CurveData ca, CurveData cb)
		{
			for (var i = hits.Count - 1; i >= 0; i--)
			{
				var o = hits[i];
				if (o.A != h.A || o.B != h.B)
				{
					continue;
				}

				if (Apart(o.LengthA, h.LengthA, totalA, Closed(ca, h.A)) <= 2 * tol && Apart(o.LengthB, h.LengthB, totalB, Closed(cb, h.B)) <= 2 * tol)
				{
					return true;
				}
			}

			return false;
		}
	}
}
