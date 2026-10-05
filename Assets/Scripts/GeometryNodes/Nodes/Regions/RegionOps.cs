using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	/// Plan-view polygon helpers for the region nodes. A region is a mesh face lying in plan (on XZ, facing +Y)
	/// with an int face attribute "region". Polygons here are (x, z) lists wound with positive area in (x, z);
	/// AddFace writes them reversed, which is the winding whose normal points +Y.
	public static class RegionOps
	{
		public const string RegionAttribute = "region";

		/// The signed area in (x, z), positive for the winding used here
		public static float SignedArea(List<Vector2> p)
		{
			var a = 0f;
			for (int i = 0, j = p.Count - 1; i < p.Count; j = i++)
			{
				a += p[j].x * p[i].y - p[i].x * p[j].y;
			}
			return a * 0.5f;
		}

		/// A face's outline in plan, in the positive winding whichever way the face was wound
		public static List<Vector2> FacePolygon(MeshData m, int f)
		{
			var n = m.FaceSize[f];
			var poly = new List<Vector2>(n);
			for (var i = 0; i < n; i++)
			{
				var p = m.Positions[m.Corner(f, i)];
				poly.Add(new Vector2(p.x, p.z));
			}

			if (SignedArea(poly) < 0)
			{
				poly.Reverse();
			}
			return poly;
		}

		/// Adds the polygon as a face at height y, wound to face +Y; returns the face index
		public static int AddFace(MeshData m, List<Vector2> poly, float y)
		{
			var ids = new int[poly.Count];
			for (var i = 0; i < ids.Length; i++)
			{
				var p = poly[poly.Count - 1 - i];
				ids[i] = m.AddPoint(new Vector3(p.x, y, p.y));
			}

			return m.AddFace(ids);
		}

		/// The part of the polygon where dot(n, p) &lt;= d (Sutherland-Hodgman against one half-plane)
		public static List<Vector2> Clip(List<Vector2> poly, Vector2 n, float d)
		{
			var r = new List<Vector2>(poly.Count + 2);
			var count = poly.Count;
			if (count == 0)
			{
				return r;
			}
			var prev = poly[count - 1];
			var prevD = Vector2.Dot(n, prev) - d;
			for (var i = 0; i < count; i++)
			{
				var cur = poly[i];
				var curD = Vector2.Dot(n, cur) - d;
				if (curD <= 0)
				{
					if (prevD > 0 && curD < 0)
					{
						r.Add(Vector2.Lerp(prev, cur, prevD / (prevD - curD)));
					}
					r.Add(cur);
				}
				else if (prevD < 0)
				{
					r.Add(Vector2.Lerp(prev, cur, prevD / (prevD - curD)));
				}

				prev = cur;
				prevD = curD;
			}

			return r;
		}

		/// Drops repeated points; an empty list when fewer than three remain or the area is next to nothing
		public static List<Vector2> Clean(List<Vector2> poly, float eps = 1e-5f)
		{
			var r = new List<Vector2>(poly.Count);
			foreach (var p in poly)
			{
				if (r.Count > 0 && (r[r.Count - 1] - p).sqrMagnitude < eps * eps)
				{
					continue;
				}
				r.Add(p);
			}

			while (r.Count > 1 && (r[0] - r[r.Count - 1]).sqrMagnitude < eps * eps)
			{
				r.RemoveAt(r.Count - 1);
			}
			if (r.Count < 3 || Mathf.Abs(SignedArea(r)) < eps)
			{
				r.Clear();
			}
			return r;
		}

		/// Shrinks a convex polygon (positive winding) by distance on every side, its edges moved inward
		public static List<Vector2> Inset(List<Vector2> poly, float distance)
		{
			if (distance <= 0 || poly.Count < 3)
			{
				return poly;
			}
			var r = poly;
			for (var i = 0; i < poly.Count; i++)
			{
				var a = poly[i];
				var e = poly[(i + 1) % poly.Count] - a;
				if (e.sqrMagnitude < 1e-12f)
				{
					continue;
				}
				// The outward normal of a positively wound polygon
				var n = new Vector2(e.y, -e.x).normalized;
				r = Clip(r, n, Vector2.Dot(n, a) - distance);
				if (r.Count < 3)
				{
					return new List<Vector2>();
				}
			}

			return Clean(r);
		}

		/// The convex hull in the positive winding (Andrew's monotone chain)
		public static List<Vector2> ConvexHull(List<Vector2> points)
		{
			var p = new List<Vector2>(points);
			p.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
			if (p.Count < 3)
			{
				return p;
			}
			var hull = new List<Vector2>(p.Count + 1);
			for (var pass = 0; pass < 2; pass++)
			{
				var start = hull.Count;
				for (var k = 0; k < p.Count; k++)
				{
					var q = pass == 0 ? p[k] : p[p.Count - 1 - k];
					while (hull.Count >= start + 2 && Cross(hull[hull.Count - 2], hull[hull.Count - 1], q) <= 0)
					{
						hull.RemoveAt(hull.Count - 1);
					}
					hull.Add(q);
				}

				hull.RemoveAt(hull.Count - 1);
			}

			return hull;
		}

		/// The z of (b - a) x (c - a): positive when a, b, c turn the positive way
		public static float Cross(Vector2 a, Vector2 b, Vector2 c) => (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);

		/// Point in polygon by crossings, so concave outlines and either winding work
		public static bool Contains(List<Vector2> poly, Vector2 p)
		{
			var inside = false;
			for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
			{
				var a = poly[i];
				var b = poly[j];
				if ((a.y > p.y) != (b.y > p.y) && p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x)
				{
					inside = !inside;
				}
			}

			return inside;
		}

		public static float SegmentDistanceSq(Vector2 p, Vector2 a, Vector2 b)
		{
			var ab = b - a;
			var len = ab.sqrMagnitude;
			var t = len > 1e-12f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / len) : 0;
			return (a + ab * t - p).sqrMagnitude;
		}

		/// The polygon's long axis: of the boxes aligned to its edges, the one with least area (the oriented
		/// bounding box, as parcels are measured), then whichever of its two sides is longer. min and max are the
		/// polygon's extent along the axis, width its extent across.
		public static void LongAxis(List<Vector2> poly, out Vector2 axis, out float min, out float max, out float width)
		{
			axis = Vector2.right;
			min = max = width = 0;
			var best = float.MaxValue;
			for (var i = 0; i < poly.Count; i++)
			{
				var d = poly[(i + 1) % poly.Count] - poly[i];
				if (d.sqrMagnitude < 1e-12f)
				{
					continue;
				}
				d.Normalize();
				var perp = new Vector2(-d.y, d.x);
				float lo = float.MaxValue, hi = float.MinValue, lo2 = float.MaxValue, hi2 = float.MinValue;
				foreach (var p in poly)
				{
					var s = Vector2.Dot(p, d);
					var t = Vector2.Dot(p, perp);
					lo = Mathf.Min(lo, s);
					hi = Mathf.Max(hi, s);
					lo2 = Mathf.Min(lo2, t);
					hi2 = Mathf.Max(hi2, t);
				}

				var area = (hi - lo) * (hi2 - lo2);
				if (area >= best - 1e-6f)
				{
					continue;
				}
				best = area;
				if (hi - lo >= hi2 - lo2)
				{
					axis = d;
					min = lo;
					max = hi;
					width = hi2 - lo2;
				}
				else
				{
					axis = perp;
					min = lo2;
					max = hi2;
					width = hi - lo;
				}
			}
		}

		/// The region id of each face: its "region" attribute, or its index when it has none
		public static int[] RegionIds(MeshData m)
		{
			var a = m.FaceAttrs.Get(RegionAttribute);
			if (a != null && a.Count == m.FaceCount)
			{
				return (int[])a.Ints().Clone();
			}
			var r = new int[m.FaceCount];
			for (var i = 0; i < r.Length; i++)
			{
				r[i] = i;
			}
			return r;
		}
	}

	/// A uniform grid over a plan rectangle whose cells list the items overlapping them, for fast point queries
	public sealed class PlanGrid
	{
		private readonly Vector2 _min;
		private readonly float _cell;
		private readonly int _nx;
		private readonly int _nz;
		private readonly List<int>[] _cells;

		public PlanGrid(Vector2 min, Vector2 max, int items)
		{
			var size = max - min;
			var side = Mathf.Clamp(Mathf.CeilToInt(Mathf.Sqrt(Mathf.Max(1, items))), 1, 256);
			_cell = Mathf.Max(Mathf.Max(size.x, size.y) / side, 1e-3f);
			_min = min;
			_nx = Mathf.Clamp(Mathf.FloorToInt(size.x / _cell) + 1, 1, 257);
			_nz = Mathf.Clamp(Mathf.FloorToInt(size.y / _cell) + 1, 1, 257);
			_cells = new List<int>[_nx * _nz];
		}

		private int X(float x) => Mathf.Clamp(Mathf.FloorToInt((x - _min.x) / _cell), 0, _nx - 1);
		private int Z(float z) => Mathf.Clamp(Mathf.FloorToInt((z - _min.y) / _cell), 0, _nz - 1);

		public void Insert(int item, Vector2 lo, Vector2 hi)
		{
			for (var z = Z(lo.y); z <= Z(hi.y); z++)
			{
				for (var x = X(lo.x); x <= X(hi.x); x++)
			{
				(_cells[z * _nx + x] ??= new List<int>()).Add(item);
			}
			}
		}

		/// The items whose boxes overlap p's cell (null when none); points outside clamp to the edge cells
		public List<int> At(Vector2 p) => _cells[Z(p.y) * _nx + X(p.x)];
	}

	/// A mesh's faces in plan, bucketed so thousands of points can ask which face holds them
	public sealed class PlanFaces
	{
		public readonly List<List<Vector2>> Polygons = new();
		public readonly int[] Ids;
		private readonly List<Vector2> _lo = new();
		private readonly List<Vector2> _hi = new();
		private readonly PlanGrid _grid;

		public PlanFaces(MeshData m)
		{
			if (m == null || m.FaceCount == 0)
			{
				Ids = new int[0];
				return;
			}

			Ids = RegionOps.RegionIds(m);
			var min = new Vector2(float.MaxValue, float.MaxValue);
			var max = new Vector2(float.MinValue, float.MinValue);
			for (var f = 0; f < m.FaceCount; f++)
			{
				var poly = RegionOps.FacePolygon(m, f);
				var lo = new Vector2(float.MaxValue, float.MaxValue);
				var hi = new Vector2(float.MinValue, float.MinValue);
				foreach (var p in poly)
				{
					lo = Vector2.Min(lo, p);
					hi = Vector2.Max(hi, p);
				}

				Polygons.Add(poly);
				_lo.Add(lo);
				_hi.Add(hi);
				min = Vector2.Min(min, lo);
				max = Vector2.Max(max, hi);
			}

			_grid = new PlanGrid(min, max, m.FaceCount);
			for (var f = 0; f < Polygons.Count; f++)
			{
				_grid.Insert(f, _lo[f], _hi[f]);
			}
		}

		/// The first face (by index) holding p, or -1
		public int Find(Vector2 p)
		{
			var list = _grid?.At(p);
			if (list == null)
			{
				return -1;
			}
			foreach (var f in list)
			{
				if (p.x < _lo[f].x || p.y < _lo[f].y || p.x > _hi[f].x || p.y > _hi[f].y)
				{
					continue;
				}
				if (RegionOps.Contains(Polygons[f], p))
				{
					return f;
				}
			}

			return -1;
		}
	}

	/// Line segments in plan, bucketed to answer "is this point within the margin of any of them"
	public sealed class PlanSegments
	{
		private readonly List<Vector2> _a = new();
		private readonly List<Vector2> _b = new();
		private PlanGrid _grid;
		private float _margin;

		public int Count => _a.Count;

		public void Add(Vector2 a, Vector2 b)
		{
			_a.Add(a);
			_b.Add(b);
		}

		public void Build(float margin)
		{
			_margin = margin;
			if (_a.Count == 0 || margin <= 0)
			{
				return;
			}
			var min = new Vector2(float.MaxValue, float.MaxValue);
			var max = new Vector2(float.MinValue, float.MinValue);
			var pad = new Vector2(margin, margin);
			for (var i = 0; i < _a.Count; i++)
			{
				min = Vector2.Min(min, Vector2.Min(_a[i], _b[i]) - pad);
				max = Vector2.Max(max, Vector2.Max(_a[i], _b[i]) + pad);
			}

			_grid = new PlanGrid(min, max, _a.Count);
			for (var i = 0; i < _a.Count; i++)
			{
				_grid.Insert(i, Vector2.Min(_a[i], _b[i]) - pad, Vector2.Max(_a[i], _b[i]) + pad);
			}
		}

		public bool Near(Vector2 p)
		{
			var list = _grid?.At(p);
			if (list == null)
			{
				return false;
			}
			var m2 = _margin * _margin;
			foreach (var i in list)
			{
				if (RegionOps.SegmentDistanceSq(p, _a[i], _b[i]) <= m2)
				{
					return true;
				}
			}
			return false;
		}
	}
}
