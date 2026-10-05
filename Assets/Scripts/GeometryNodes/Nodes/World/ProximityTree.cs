using System;
using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	/// The primitives a ProximityTree is built from: points, segments and triangles as indices into one position list
	public sealed class ProximityPrimitives
	{
		public readonly List<Vector3> Positions = new();
		public readonly List<int> A = new();
		public readonly List<int> B = new();
		public readonly List<int> C = new();
		public readonly List<int> Owner = new();

		public int Count => A.Count;

		/// Adds positions and returns the index of the first, for the primitives that use them
		public int AddPositions(IList<Vector3> positions)
		{
			var offset = Positions.Count;
			for (var i = 0; i < positions.Count; i++)
			{
				Positions.Add(positions[i]);
			}
			return offset;
		}

		public void Point(int a, int owner) => Add(a, -1, -1, owner);
		public void Segment(int a, int b, int owner) => Add(a, b, -1, owner);
		public void Triangle(int a, int b, int c, int owner) => Add(a, b, c, owner);

		private void Add(int a, int b, int c, int owner)
		{
			A.Add(a);
			B.Add(b);
			C.Add(c);
			Owner.Add(owner);
		}

		/// Every point of a list, owned by its index
		public void AddPoints(IList<Vector3> positions)
		{
			var o = AddPositions(positions);
			for (var i = 0; i < positions.Count; i++)
			{
				Point(o + i, i);
			}
		}

		/// A mesh's faces fanned into triangles, each owned by its face (point indices stay the mesh's own when the
		/// mesh is added first)
		public void AddFaces(MeshData m)
		{
			var o = AddPositions(m.Positions);
			for (var f = 0; f < m.FaceCount; f++)
			{
				var s = m.FaceStart[f];
				for (var i = 1; i + 1 < m.FaceSize[f]; i++)
				{
					Triangle(o + m.Corners[s], o + m.Corners[s + i], o + m.Corners[s + i + 1], f);
				}
			}
		}

		public void AddEdges(MeshData m)
		{
			var o = AddPositions(m.Positions);
			var n = 0;
			foreach (var e in m.Edges().Keys)
			{
				Segment(o + e.Item1, o + e.Item2, n++);
			}
		}

		/// A curve's segments, including the closing one of a cyclic spline, each owned by its first point
		public void AddSegments(CurveData c)
		{
			var o = AddPositions(c.Positions);
			for (var s = 0; s < c.SplineCount; s++)
			{
				var start = c.SplineStart[s];
				var size = c.SplineSize[s];
				if (size == 1)
				{
					Point(o + start, start);
				}
				for (var i = 0; i + 1 < size; i++)
				{
					Segment(o + start + i, o + start + i + 1, start + i);
				}
				if (c.Cyclic[s] && size > 2)
				{
					Segment(o + start + size - 1, o + start, start + size - 1);
				}
			}
		}
	}

	public struct ProximityHit
	{
		public int Primitive;
		public int Owner;
		/// The point indices of the primitive (B and C are -1 for a point, C for a segment) and their weights
		public int A, B, C;
		public Vector3 Weights;
		/// The real (unflattened) position on the target
		public Vector3 Point;
		/// Distance along the ray, or from the query point (in plan when the tree is flat)
		public float Distance;
	}

	/// A bounding volume hierarchy over points, segments and triangles, for the world nodes' ray casts and nearest
	/// queries: thousands of queries against thousands of primitives stay well under a second. Queries allocate
	/// nothing. A flat tree measures in the XZ plane (every y taken as 0) but still reports the real 3D point.
	public sealed class ProximityTree
	{
		private struct Node
		{
			public Vector3 Min, Max;
			/// First child (the second is Left + 1), or -1 for a leaf holding Count primitives from Start in the order
			public int Left, Start, Count;
		}

		private const int LeafSize = 4;
		private readonly Vector3[] _query;
		private readonly Vector3[] _real;
		private readonly int[] _a, _b, _c, _owner;
		private readonly int[] _order;
		private readonly Node[] _nodes;
		private readonly int[] _stack = new int[128];
		public readonly bool Flat;

		public int Count => _a.Length;

		public ProximityTree(ProximityPrimitives p, bool flat = false)
		{
			Flat = flat;
			_real = p.Positions.ToArray();
			_query = (Vector3[])_real.Clone();
			if (flat)
			{
				for (var i = 0; i < _query.Length; i++)
				{
					_query[i].y = 0;
				}
			}
			_a = p.A.ToArray();
			_b = p.B.ToArray();
			_c = p.C.ToArray();
			_owner = p.Owner.ToArray();
			var n = _a.Length;
			_order = new int[n];
			var centroid = new Vector3[n];
			var min = new Vector3[n];
			var max = new Vector3[n];
			for (var i = 0; i < n; i++)
			{
				_order[i] = i;
				var a = _query[_a[i]];
				var lo = a;
				var hi = a;
				var sum = a;
				var k = 1;
				if (_b[i] >= 0) { var b = _query[_b[i]]; lo = Vector3.Min(lo, b); hi = Vector3.Max(hi, b); sum += b; k++; }
				if (_c[i] >= 0) { var c = _query[_c[i]]; lo = Vector3.Min(lo, c); hi = Vector3.Max(hi, c); sum += c; k++; }
				min[i] = lo;
				max[i] = hi;
				centroid[i] = sum / k;
			}

			var nodes = new List<Node> { default };
			if (n > 0)
			{
				Build(nodes, 0, 0, n, centroid, min, max, new float[n]);
			}
			_nodes = nodes.ToArray();
		}

		private void Build(List<Node> nodes, int index, int start, int count, Vector3[] centroid, Vector3[] min, Vector3[] max, float[] keys)
		{
			var lo = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
			var hi = -lo;
			var clo = lo;
			var chi = hi;
			for (var i = start; i < start + count; i++)
			{
				var p = _order[i];
				lo = Vector3.Min(lo, min[p]);
				hi = Vector3.Max(hi, max[p]);
				clo = Vector3.Min(clo, centroid[p]);
				chi = Vector3.Max(chi, centroid[p]);
			}

			var node = new Node { Min = lo, Max = hi, Left = -1, Start = start, Count = count };
			var extent = chi - clo;
			var axis = extent.x >= extent.y && extent.x >= extent.z ? 0 : extent.y >= extent.z ? 1 : 2;
			if (count <= LeafSize || extent[axis] <= 1e-9f)
			{
				nodes[index] = node;
				return;
			}

			// Median split along the longest spread of centres
			for (var i = start; i < start + count; i++)
			{
				keys[i] = centroid[_order[i]][axis];
			}
			Array.Sort(keys, _order, start, count);
			var half = count / 2;
			node.Left = nodes.Count;
			nodes.Add(default);
			nodes.Add(default);
			nodes[index] = node;
			Build(nodes, node.Left, start, half, centroid, min, max, keys);
			Build(nodes, node.Left + 1, start + half, count - half, centroid, min, max, keys);
		}

		/// The first triangle a ray meets within maxDistance, from either side. Direction must be unit length.
		public bool Raycast(Vector3 origin, Vector3 direction, float maxDistance, out ProximityHit hit)
		{
			hit = default;
			if (Count == 0 || direction.sqrMagnitude < 1e-12f || maxDistance < 0)
			{
				return false;
			}
			var inv = new Vector3(Inverse(direction.x), Inverse(direction.y), Inverse(direction.z));
			var best = maxDistance;
			var found = -1;
			var bu = 0f;
			var bv = 0f;
			var sp = 0;
			_stack[sp++] = 0;
			while (sp > 0)
			{
				var node = _nodes[_stack[--sp]];
				if (!RayBox(origin, inv, node.Min, node.Max, best))
				{
					continue;
				}
				if (node.Left >= 0)
				{
					_stack[sp++] = node.Left;
					_stack[sp++] = node.Left + 1;
					continue;
				}

				for (var k = node.Start; k < node.Start + node.Count; k++)
				{
					var p = _order[k];
					if (_c[p] < 0)
					{
						continue;
					}
					if (RayTriangle(origin, direction, _query[_a[p]], _query[_b[p]], _query[_c[p]], best, out var t, out var u, out var v))
					{
						best = t;
						found = p;
						bu = u;
						bv = v;
					}
				}
			}

			if (found < 0)
			{
				return false;
			}
			hit = Hit(found, new Vector3(1 - bu - bv, bu, bv), best);
			return true;
		}

		/// The nearest primitive to a point (measured in plan for a flat tree)
		public bool Nearest(Vector3 point, out ProximityHit hit)
		{
			hit = default;
			if (Count == 0)
			{
				return false;
			}
			if (Flat)
			{
				point.y = 0;
			}
			var best = float.MaxValue;
			var found = -1;
			var weights = Vector3.zero;
			var sp = 0;
			_stack[sp++] = 0;
			while (sp > 0)
			{
				var node = _nodes[_stack[--sp]];
				if (BoxDistanceSq(point, node.Min, node.Max) >= best)
				{
					continue;
				}
				if (node.Left >= 0)
				{
					// Visit the nearer child first (pushed last) so the far one is usually pruned
					var l = _nodes[node.Left];
					var r = _nodes[node.Left + 1];
					var nearLeft = BoxDistanceSq(point, l.Min, l.Max) <= BoxDistanceSq(point, r.Min, r.Max);
					_stack[sp++] = nearLeft ? node.Left + 1 : node.Left;
					_stack[sp++] = nearLeft ? node.Left : node.Left + 1;
					continue;
				}

				for (var k = node.Start; k < node.Start + node.Count; k++)
				{
					var p = _order[k];
					var w = Closest(point, p);
					var q = _query[_a[p]] * w.x;
					if (_b[p] >= 0)
					{
						q += _query[_b[p]] * w.y;
					}
					if (_c[p] >= 0)
					{
						q += _query[_c[p]] * w.z;
					}
					var d = (q - point).sqrMagnitude;
					if (d < best)
					{
						best = d;
						found = p;
						weights = w;
					}
				}
			}

			if (found < 0)
			{
				return false;
			}
			hit = Hit(found, weights, Mathf.Sqrt(best));
			return true;
		}

		private ProximityHit Hit(int p, Vector3 w, float distance)
		{
			var pt = _real[_a[p]] * w.x;
			if (_b[p] >= 0)
			{
				pt += _real[_b[p]] * w.y;
			}
			if (_c[p] >= 0)
			{
				pt += _real[_c[p]] * w.z;
			}
			return new ProximityHit { Primitive = p, Owner = _owner[p], A = _a[p], B = _b[p], C = _c[p], Weights = w, Point = pt, Distance = distance };
		}

		/// Weights on the primitive's points for its nearest point to p
		private Vector3 Closest(Vector3 p, int prim)
		{
			var a = _query[_a[prim]];
			if (_b[prim] < 0)
			{
				return new Vector3(1, 0, 0);
			}
			var b = _query[_b[prim]];
			if (_c[prim] < 0)
			{
				var t = SegmentT(p, a, b);
				return new Vector3(1 - t, t, 0);
			}

			var c = _query[_c[prim]];
			// A triangle seen edge-on (a wall flattened into the plan) has no inside: take its best edge
			if (Vector3.Cross(b - a, c - a).sqrMagnitude < 1e-16f)
			{
				var tab = SegmentT(p, a, b);
				var tbc = SegmentT(p, b, c);
				var tca = SegmentT(p, c, a);
				var dab = (Vector3.Lerp(a, b, tab) - p).sqrMagnitude;
				var dbc = (Vector3.Lerp(b, c, tbc) - p).sqrMagnitude;
				var dca = (Vector3.Lerp(c, a, tca) - p).sqrMagnitude;
				if (dab <= dbc && dab <= dca)
				{
					return new Vector3(1 - tab, tab, 0);
				}
				if (dbc <= dca)
				{
					return new Vector3(0, 1 - tbc, tbc);
				}
				return new Vector3(tca, 0, 1 - tca);
			}

			return ClosestOnTriangle(p, a, b, c);
		}

		private static float SegmentT(Vector3 p, Vector3 a, Vector3 b)
		{
			var ab = b - a;
			var len = ab.sqrMagnitude;
			return len < 1e-20f ? 0 : Mathf.Clamp01(Vector3.Dot(p - a, ab) / len);
		}

		/// Ericson's closest point on a triangle, as weights on its corners
		private static Vector3 ClosestOnTriangle(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
		{
			var ab = b - a;
			var ac = c - a;
			var ap = p - a;
			var d1 = Vector3.Dot(ab, ap);
			var d2 = Vector3.Dot(ac, ap);
			if (d1 <= 0 && d2 <= 0)
			{
				return new Vector3(1, 0, 0);
			}
			var bp = p - b;
			var d3 = Vector3.Dot(ab, bp);
			var d4 = Vector3.Dot(ac, bp);
			if (d3 >= 0 && d4 <= d3)
			{
				return new Vector3(0, 1, 0);
			}
			var vc = d1 * d4 - d3 * d2;
			if (vc <= 0 && d1 >= 0 && d3 <= 0)
			{
				var v = d1 / (d1 - d3);
				return new Vector3(1 - v, v, 0);
			}

			var cp = p - c;
			var d5 = Vector3.Dot(ab, cp);
			var d6 = Vector3.Dot(ac, cp);
			if (d6 >= 0 && d5 <= d6)
			{
				return new Vector3(0, 0, 1);
			}
			var vb = d5 * d2 - d1 * d6;
			if (vb <= 0 && d2 >= 0 && d6 <= 0)
			{
				var w = d2 / (d2 - d6);
				return new Vector3(1 - w, 0, w);
			}

			var va = d3 * d6 - d5 * d4;
			if (va <= 0 && d4 - d3 >= 0 && d5 - d6 >= 0)
			{
				var w = (d4 - d3) / (d4 - d3 + (d5 - d6));
				return new Vector3(0, 1 - w, w);
			}

			var denom = 1 / (va + vb + vc);
			var v2 = vb * denom;
			var w2 = vc * denom;
			return new Vector3(1 - v2 - w2, v2, w2);
		}

		/// Möller and Trumbore's test, two-sided, with a hair of tolerance so rays down shared edges don't slip through
		private static bool RayTriangle(Vector3 o, Vector3 d, Vector3 a, Vector3 b, Vector3 c, float maxT, out float t, out float u, out float v)
		{
			t = u = v = 0;
			var e1 = b - a;
			var e2 = c - a;
			var p = Vector3.Cross(d, e2);
			var det = Vector3.Dot(e1, p);
			if (Mathf.Abs(det) < 1e-12f)
			{
				return false;
			}
			var inv = 1 / det;
			var s = o - a;
			u = Vector3.Dot(s, p) * inv;
			if (u < -1e-6f || u > 1 + 1e-6f)
			{
				return false;
			}
			var q = Vector3.Cross(s, e1);
			v = Vector3.Dot(d, q) * inv;
			if (v < -1e-6f || u + v > 1 + 1e-6f)
			{
				return false;
			}
			t = Vector3.Dot(e2, q) * inv;
			return t >= 0 && t <= maxT;
		}

		/// A zero direction component gets a huge finite inverse, so the slab test never meets 0 x infinity
		private static float Inverse(float d) => Mathf.Abs(d) > 1e-12f ? 1 / d : 1e30f;

		private static bool RayBox(Vector3 o, Vector3 inv, Vector3 min, Vector3 max, float maxT)
		{
			var t1 = (min.x - o.x) * inv.x;
			var t2 = (max.x - o.x) * inv.x;
			var tmin = Mathf.Min(t1, t2);
			var tmax = Mathf.Max(t1, t2);
			t1 = (min.y - o.y) * inv.y;
			t2 = (max.y - o.y) * inv.y;
			tmin = Mathf.Max(tmin, Mathf.Min(t1, t2));
			tmax = Mathf.Min(tmax, Mathf.Max(t1, t2));
			t1 = (min.z - o.z) * inv.z;
			t2 = (max.z - o.z) * inv.z;
			tmin = Mathf.Max(tmin, Mathf.Min(t1, t2));
			tmax = Mathf.Min(tmax, Mathf.Max(t1, t2));
			return tmax >= Mathf.Max(tmin, 0) && tmin <= maxT;
		}

		private static float BoxDistanceSq(Vector3 p, Vector3 min, Vector3 max)
		{
			var dx = Mathf.Max(0, Mathf.Max(min.x - p.x, p.x - max.x));
			var dy = Mathf.Max(0, Mathf.Max(min.y - p.y, p.y - max.y));
			var dz = Mathf.Max(0, Mathf.Max(min.z - p.z, p.z - max.z));
			return dx * dx + dy * dy + dz * dz;
		}
	}

	/// Small helpers the world nodes share
	public static class WorldFields
	{
		/// A position input that defaults to where each element already is: the field when connected, else the
		/// context's positions. Always the context's length.
		public static Vector3[] Positions(FieldContext c, Field field, bool connected)
		{
			var p = connected ? field.Vectors(c) : c.Geometry?.Positions(c.Domain);
			if (p != null && p.Length == c.Count)
			{
				return p;
			}
			var r = new Vector3[c.Count];
			if (p != null)
			{
				Array.Copy(p, r, Math.Min(p.Length, r.Length));
			}
			return r;
		}

		/// Remembers the last context's result so several outputs of one node (Is Hit, Hit Position...) read by the
		/// same geometry node do the work once
		public sealed class Memo<T> where T : class
		{
			private FieldContext _context;
			private T _value;
			private readonly Func<FieldContext, T> _make;

			public Memo(Func<FieldContext, T> make) => _make = make;

			public T Get(FieldContext c)
			{
				if (_value != null && ReferenceEquals(c, _context))
				{
					return _value;
				}
				_context = c;
				_value = _make(c);
				return _value;
			}
		}
	}
}
