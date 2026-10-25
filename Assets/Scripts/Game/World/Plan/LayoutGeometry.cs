using System;
using System.Collections.Generic;

namespace World
{
	/// A point or direction on a settlement's local plane, in metres (x east, y north)
	public readonly struct V2
	{
		public readonly double X, Y;

		public V2(double x, double y)
		{
			X = x;
			Y = y;
		}

		public static V2 operator +(V2 a, V2 b) => new V2(a.X + b.X, a.Y + b.Y);
		public static V2 operator -(V2 a, V2 b) => new V2(a.X - b.X, a.Y - b.Y);
		public static V2 operator -(V2 a) => new V2(-a.X, -a.Y);
		public static V2 operator *(V2 a, double s) => new V2(a.X * s, a.Y * s);

		public double Dot(V2 b) => X * b.X + Y * b.Y;
		public double Cross(V2 b) => X * b.Y - Y * b.X;
		public double Length => Math.Sqrt(X * X + Y * Y);

		public V2 Normalised
		{
			get
			{
				double l = Length;
				return l > 1e-12 ? new V2(X / l, Y / l) : new V2(1, 0);
			}
		}

		/// Turned a quarter anticlockwise
		public V2 Left => new V2(-Y, X);

		public static V2 Angle(double radians) => new V2(Math.Cos(radians), Math.Sin(radians));

		public double Heading => Math.Atan2(Y, X);

		public static V2 Lerp(V2 a, V2 b, double t) => new V2(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);
	}

	/// A settlement's own flat frame: a gnomonic projection about its centre, so the planet's great circles (and so
	/// the Voronoi borders between cells) are straight lines. A local point (x, y) in metres is the direction
	/// normalise(O + E x / R + N y / R)
	public sealed class LocalFrame
	{
		public readonly Vec3 O, E, N;
		public readonly double R;

		public LocalFrame(Vec3 origin, double radius)
		{
			O = origin.Normalised;
			R = radius;
			E = new Vec3(-O.Z, 0, O.X).Normalised;
			N = new Vec3(E.Y * O.Z - E.Z * O.Y, E.Z * O.X - E.X * O.Z, E.X * O.Y - E.Y * O.X);
		}

		public V2 ToLocal(Vec3 d)
		{
			double k = d.Dot(O);
			if (k < 1e-6)
			{
				k = 1e-6;
			}

			return new V2(R * d.Dot(E) / k, R * d.Dot(N) / k);
		}

		public Vec3 ToDirection(V2 p) => (O + E * (p.X / R) + N * (p.Y / R)).Normalised;

		/// The half of the plane nearer site a than site b (their Voronoi border), as a cut line with that half on its left
		public void Bisector(Vec3 a, Vec3 b, out V2 point, out V2 dir)
		{
			Vec3 d = a - b;
			V2 n = new V2(d.Dot(E) / R, d.Dot(N) / R);
			double k = d.Dot(O);
			double nn = n.Dot(n);
			point = n * (-k / nn);
			dir = new V2(n.Y, -n.X).Normalised;
		}
	}

	/// A line every cut is made along: a path's centreline (its kind and width), a railway or river corridor, or a
	/// settlement's edge lane. Pieces' edges carry the id of the line they lie on
	public sealed class CutLine
	{
		public int Id;
		public V2 P, D;
		public PathKind Kind;
		public double Width;
		/// A sky tram rides above it
		public bool Tram;
		/// For an edge lane: the cell outside it
		public int Outside = -1;

		public double Side(V2 p) => D.Cross(p - P);

		public double T(V2 p) => (p - P).Dot(D);

		public V2 At(double t) => P + D * t;
	}

	/// A convex polygon of a settlement being cut into blocks, anticlockwise, with each edge's line (Soft: no path,
	/// a party line or a cell border inside the settlement)
	public sealed class Piece
	{
		public List<V2> Pts = new List<V2>();
		public List<int> Edges = new List<int>();
		public int Cell;
		public int District;
		public int Wedge = -1;
		/// A reserved site (station, pad, plaza, the elevator), never cut again
		public BlockClass Reserved = BlockClass.Dwelling;
		public bool Locked;

		public Piece CopyMeta(Piece into)
		{
			into.Cell = Cell;
			into.District = District;
			into.Wedge = Wedge;
			into.Reserved = Reserved;
			into.Locked = Locked;
			return into;
		}

		public double Area => Poly.Area(Pts);
		public V2 Centroid => Poly.Centroid(Pts);
	}

	/// Convex polygon operations for the settlement layout: clipping with edge labels, splitting, widths and chords
	public static class Poly
	{
		public const int Soft = -1;
		private const double Eps = 1e-7;

		public static double Area(List<V2> pts)
		{
			double a = 0;
			for (int i = 0; i < pts.Count; i++)
			{
				a += pts[i].Cross(pts[(i + 1) % pts.Count]);
			}

			return a * 0.5;
		}

		public static V2 Centroid(List<V2> pts)
		{
			double a = 0, x = 0, y = 0;
			for (int i = 0; i < pts.Count; i++)
			{
				V2 p = pts[i], q = pts[(i + 1) % pts.Count];
				double c = p.Cross(q);
				a += c;
				x += (p.X + q.X) * c;
				y += (p.Y + q.Y) * c;
			}

			if (Math.Abs(a) < 1e-9)
			{
				return pts[0];
			}

			return new V2(x / (3 * a), y / (3 * a));
		}

		/// Keeps the part of a convex piece on the left of a line; the new edge along the line takes the label. Null if
		/// nothing (or next to nothing) is left
		public static Piece Clip(Piece src, V2 p0, V2 d, int label)
		{
			int n = src.Pts.Count;
			Piece o = src.CopyMeta(new Piece());
			for (int i = 0; i < n; i++)
			{
				V2 a = src.Pts[i], b = src.Pts[(i + 1) % n];
				double sa = d.Cross(a - p0), sb = d.Cross(b - p0);
				bool ina = sa >= -Eps, inb = sb >= -Eps;
				if (ina)
				{
					o.Pts.Add(a);
					if (inb)
					{
						o.Edges.Add(src.Edges[i]);
					}
					else if (sa <= Eps)
					{
						o.Edges.Add(label);
					}
					else
					{
						o.Edges.Add(src.Edges[i]);
						o.Pts.Add(V2.Lerp(a, b, sa / (sa - sb)));
						o.Edges.Add(label);
					}
				}
				else if (inb && sb > Eps)
				{
					o.Pts.Add(V2.Lerp(a, b, sa / (sa - sb)));
					o.Edges.Add(src.Edges[i]);
				}
			}

			return Clean(o);
		}

		/// Drops repeated points; null if fewer than three are left or the area is next to nothing
		public static Piece Clean(Piece p)
		{
			for (int i = 0; i < p.Pts.Count && p.Pts.Count > 0;)
			{
				int j = (i + 1) % p.Pts.Count;
				if (p.Pts.Count > 1 && (p.Pts[i] - p.Pts[j]).Length < 1e-3)
				{
					p.Pts.RemoveAt(i);
					p.Edges.RemoveAt(i);
					continue;
				}

				i++;
			}

			if (p.Pts.Count < 3 || Area(p.Pts) < 0.05)
			{
				return null;
			}

			return p;
		}

		public static void Split(Piece src, V2 p0, V2 d, int label, out Piece left, out Piece right)
		{
			left = Clip(src, p0, d, label);
			right = Clip(src, p0, -d, label);
		}

		/// Whether a line properly crosses a piece (some of it more than a margin on each side)
		public static bool Crosses(List<V2> pts, V2 p0, V2 d, double margin)
		{
			bool l = false, r = false;
			foreach (V2 p in pts)
			{
				double s = d.Cross(p - p0);
				l |= s > margin;
				r |= s < -margin;
			}

			return l && r;
		}

		/// The narrowest width of a convex polygon (the least, over its edges, of the furthest point from the edge)
		public static double MinWidth(List<V2> pts)
		{
			double best = double.MaxValue;
			for (int i = 0; i < pts.Count; i++)
			{
				V2 a = pts[i];
				V2 e = (pts[(i + 1) % pts.Count] - a).Normalised;
				double far = 0;
				foreach (V2 p in pts)
				{
					far = Math.Max(far, e.Cross(p - a));
				}

				best = Math.Min(best, far);
			}

			return best;
		}

		public static void Extent(List<V2> pts, V2 dir, out double lo, out double hi)
		{
			lo = double.MaxValue;
			hi = double.MinValue;
			foreach (V2 p in pts)
			{
				double t = p.Dot(dir);
				lo = Math.Min(lo, t);
				hi = Math.Max(hi, t);
			}
		}

		public static bool Contains(List<V2> pts, V2 p, double eps = 1e-6)
		{
			for (int i = 0; i < pts.Count; i++)
			{
				V2 a = pts[i], b = pts[(i + 1) % pts.Count];
				if ((b - a).Length > 1e-6 && (b - a).Normalised.Cross(p - a) < -eps)
				{
					return false;
				}
			}

			return true;
		}

		/// The span of a line inside a convex polygon, as distances along the line from p0; false if it misses
		public static bool Chord(List<V2> pts, V2 p0, V2 d, out double lo, out double hi)
		{
			lo = double.MinValue;
			hi = double.MaxValue;
			for (int i = 0; i < pts.Count; i++)
			{
				V2 a = pts[i], b = pts[(i + 1) % pts.Count];
				V2 e = b - a;
				// Inside is left of each edge: e x (p - a) >= 0, p = p0 + d t
				double num = e.Cross(p0 - a);
				double den = e.Cross(d);
				if (Math.Abs(den) < 1e-12)
				{
					if (num < 0)
					{
						return false;
					}

					continue;
				}

				double t = -num / den;
				if (den > 0)
				{
					lo = Math.Max(lo, t);
				}
				else
				{
					hi = Math.Min(hi, t);
				}
			}

			return hi > lo;
		}

		public static double PointSegment(V2 p, V2 a, V2 b)
		{
			V2 ab = b - a;
			double l2 = ab.Dot(ab);
			double t = l2 > 0 ? Math.Max(0, Math.Min(1, (p - a).Dot(ab) / l2)) : 0;
			return (p - (a + ab * t)).Length;
		}

		private static bool SegmentsCross(V2 a, V2 b, V2 c, V2 d)
		{
			double d1 = (b - a).Cross(c - a), d2 = (b - a).Cross(d - a);
			double d3 = (d - c).Cross(a - c), d4 = (d - c).Cross(b - c);
			return d1 * d2 < 0 && d3 * d4 < 0;
		}

		/// The distance between a segment and a convex polygon (0 if they touch or overlap)
		public static double SegmentPolygon(V2 a, V2 b, List<V2> pts)
		{
			if (Contains(pts, a) || Contains(pts, b))
			{
				return 0;
			}

			double best = double.MaxValue;
			for (int i = 0; i < pts.Count; i++)
			{
				V2 p = pts[i], q = pts[(i + 1) % pts.Count];
				if (SegmentsCross(a, b, p, q))
				{
					return 0;
				}

				best = Math.Min(best, PointSegment(p, a, b));
				best = Math.Min(best, PointSegment(a, p, q));
				best = Math.Min(best, PointSegment(b, p, q));
			}

			return best;
		}

		/// A path's ground as a convex polygon: a flat-ended strip of a half width along a segment
		public static List<V2> Strip(V2 a, V2 b, double half)
		{
			V2 n = (b - a).Normalised.Left * half;
			return new List<V2> { a - n, b - n, b + n, a + n };
		}

		/// Whether two convex polygons overlap (separating axes; touching is not overlapping)
		public static bool Overlap(List<V2> a, List<V2> b)
		{
			return !Separated(a, b) && !Separated(b, a);
		}

		private static bool Separated(List<V2> a, List<V2> b)
		{
			for (int i = 0; i < a.Count; i++)
			{
				V2 axis = (a[(i + 1) % a.Count] - a[i]).Left;
				Extent(a, axis, out double a0, out double a1);
				Extent(b, axis, out double b0, out double b1);
				if (a1 <= b0 + 1e-6 || b1 <= a0 + 1e-6)
				{
					return true;
				}
			}

			return false;
		}

		/// The piece's edges offset inwards, each by its own distance (half the width of the path on it)
		public static Piece Inset(Piece src, Func<int, double> by)
		{
			Piece p = src;
			int n = src.Pts.Count;
			for (int i = 0; i < n && p != null; i++)
			{
				double h = by(src.Edges[i]);
				if (h <= 0)
				{
					continue;
				}

				V2 a = src.Pts[i];
				V2 d = (src.Pts[(i + 1) % n] - a).Normalised;
				p = Clip(p, a + d.Left * h, d, src.Edges[i]);
			}

			return p;
		}

		public static Piece Polygon(IList<V2> pts, int label)
		{
			Piece p = new Piece();
			foreach (V2 v in pts)
			{
				p.Pts.Add(v);
				p.Edges.Add(label);
			}

			if (Area(p.Pts) < 0)
			{
				p.Pts.Reverse();
			}

			return p;
		}
	}
}
