using System;
using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	/// Boolean operations on closed polygon meshes: the BSP-tree method of Evan Wallace's csg.js, in double
	/// precision, then a clean-up so the result is one welded mesh. Points are merged, T-junctions split so every
	/// edge has a partner, the pieces of each original face are merged back into one polygon where they make a
	/// convex one, and points left in the middle of a straight edge are removed. Faces keep their source face's
	/// attributes; point and corner attributes are interpolated along the cuts.
	///
	/// Each input is split into its connected parts first, so a Join of overlapping boxes unions cleanly, and parts
	/// whose bounds don't touch are never cut against each other. Inputs are assumed closed: an open mesh has no
	/// proper inside, so its faces act as half-space cutters and the result can have holes or stray faces.
	public static class Csg
	{
		public enum Operation { Union, Difference, Intersect }

		/// How far from a plane a point still counts as on it (metres)
		private const double Epsilon = 1e-5;

		/// Points closer than this become one
		private const double WeldDistance = 1e-4;

		public static MeshData Apply(MeshData a, MeshData b, Operation op)
		{
			var all = new MeshData();
			if (a != null)
			{
				all.Append(a);
			}

			var aFaces = all.FaceCount;
			if (b != null)
			{
				all.Append(b);
			}

			var layout = new Layout(all);
			var welded = WeldPoints(all.Positions);
			var partsA = Parts(all, welded, 0, aFaces, layout);
			var partsB = Parts(all, welded, aFaces, all.FaceCount, layout);

			var result = new List<Polygon>();
			switch (op)
			{
				case Operation.Union:
				{
					partsA.AddRange(partsB);
					foreach (var s in UnionAll(partsA))
					{
						result.AddRange(s.Polygons);
					}

					break;
				}
				case Operation.Difference:
				{
					var solids = UnionAll(partsA);
					foreach (var cutter in partsB)
					{
						for (var i = 0; i < solids.Count; i++)
						{
							if (solids[i].Overlaps(cutter))
							{
								solids[i] = new Solid(Subtract(solids[i].Polygons, cutter.Clone().Polygons));
							}
						}
					}

					foreach (var s in solids)
					{
						result.AddRange(s.Polygons);
					}

					break;
				}
				case Operation.Intersect:
				{
					var solidsA = UnionAll(partsA);
					var solidsB = UnionAll(partsB);
					foreach (var sa in solidsA)
					{
						foreach (var sb in solidsB)
					{
						if (sa.Overlaps(sb))
						{
							result.AddRange(Intersect(sa.Clone().Polygons, sb.Clone().Polygons));
						}
					}
					}

					break;
				}
			}

			return ToMesh(result, all, layout);
		}

		private static List<Solid> UnionAll(List<Solid> parts)
		{
			var solids = new List<Solid>();
			foreach (var part in parts)
			{
				var s = part;
				for (var i = solids.Count - 1; i >= 0; i--)
				{
					if (!solids[i].Overlaps(s))
					{
						continue;
					}

					s = new Solid(Union(solids[i].Polygons, s.Polygons));
					solids.RemoveAt(i);
					// The grown solid may now reach solids already passed over
					i = solids.Count;
				}

				solids.Add(s);
			}

			return solids;
		}

		private static List<Polygon> Union(List<Polygon> a, List<Polygon> b)
		{
			var na = new Node();
			na.Build(a);
			var nb = new Node();
			nb.Build(b);
			na.ClipTo(nb);
			nb.ClipTo(na);
			nb.Invert();
			nb.ClipTo(na);
			nb.Invert();
			na.Build(nb.AllPolygons());
			return na.AllPolygons();
		}

		private static List<Polygon> Subtract(List<Polygon> a, List<Polygon> b)
		{
			var na = new Node();
			na.Build(a);
			var nb = new Node();
			nb.Build(b);
			na.Invert();
			na.ClipTo(nb);
			nb.ClipTo(na);
			nb.Invert();
			nb.ClipTo(na);
			nb.Invert();
			na.Build(nb.AllPolygons());
			na.Invert();
			return na.AllPolygons();
		}

		private static List<Polygon> Intersect(List<Polygon> a, List<Polygon> b)
		{
			var na = new Node();
			na.Build(a);
			var nb = new Node();
			nb.Build(b);
			na.Invert();
			nb.ClipTo(na);
			nb.Invert();
			na.ClipTo(nb);
			nb.ClipTo(na);
			na.Build(nb.AllPolygons());
			na.Invert();
			return na.AllPolygons();
		}

		// ---- Geometry in doubles ----

		internal struct V3
		{
			public double X, Y, Z;
			public V3(double x, double y, double z) { X = x; Y = y; Z = z; }
			public V3(Vector3 v) { X = v.x; Y = v.y; Z = v.z; }
			public static V3 operator +(V3 a, V3 b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
			public static V3 operator -(V3 a, V3 b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
			public static V3 operator *(V3 a, double s) => new(a.X * s, a.Y * s, a.Z * s);
			public static double Dot(V3 a, V3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
			public static V3 Cross(V3 a, V3 b) => new(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
			public double Length => Math.Sqrt(Dot(this, this));
			public Vector3 ToVector3() => new((float)X, (float)Y, (float)Z);
			public static V3 Min(V3 a, V3 b) => new(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Min(a.Z, b.Z));
			public static V3 Max(V3 a, V3 b) => new(Math.Max(a.X, b.X), Math.Max(a.Y, b.Y), Math.Max(a.Z, b.Z));
		}

		/// A polygon corner: its position and its point and corner attribute values flattened to floats (null when
		/// the mesh has none)
		private struct Vert
		{
			public V3 P;
			public float[] D;

			public Vert(V3 p, float[] d) { P = p; D = d; }

			public Vert Lerp(Vert o, double t) => new(P + (o.P - P) * t, LerpData(D, o.D, t));
		}

		private static float[] LerpData(float[] a, float[] b, double t)
		{
			if (a == null || b == null)
			{
				return a ?? b;
			}

			var r = new float[a.Length];
			var ft = (float)t;
			for (var i = 0; i < r.Length; i++)
			{
				r[i] = a[i] + (b[i] - a[i]) * ft;
			}

			return r;
		}

		private struct Plane
		{
			public V3 N;
			public double W;

			public Plane(V3 n, double w) { N = n; W = w; }
			public Plane Flipped => new(N * -1, -W);
		}

		private sealed class Polygon
		{
			public List<Vert> Verts;
			public Plane Plane;
			public int Tag;

			public Polygon(List<Vert> verts, Plane plane, int tag)
			{
				Verts = verts;
				Plane = plane;
				Tag = tag;
			}

			public void Flip()
			{
				Verts.Reverse();
				Plane = Plane.Flipped;
			}

			public Polygon Clone() => new(new List<Vert>(Verts), Plane, Tag);
		}

		private const int Coplanar = 0, Front = 1, Back = 2, Spanning = 3;

		/// Sorts a polygon against a plane, cutting it in two when it spans it. Split pieces keep the parent's plane,
		/// which is exact, rather than one re-fitted to their (rounded) corners.
		private static void Split(Plane plane, Polygon poly, List<Polygon> coplanarFront, List<Polygon> coplanarBack, List<Polygon> front, List<Polygon> back)
		{
			var n = poly.Verts.Count;
			Span<int> types = n <= 16 ? stackalloc int[n] : new int[n];
			var polygonType = 0;
			for (var i = 0; i < n; i++)
			{
				var t = V3.Dot(plane.N, poly.Verts[i].P) - plane.W;
				var type = t < -Epsilon ? Back : t > Epsilon ? Front : Coplanar;
				polygonType |= type;
				types[i] = type;
			}

			switch (polygonType)
			{
				case Coplanar:
					(V3.Dot(plane.N, poly.Plane.N) > 0 ? coplanarFront : coplanarBack).Add(poly);
					break;
				case Front:
					front.Add(poly);
					break;
				case Back:
					back.Add(poly);
					break;
				default:
				{
					var f = new List<Vert>(n + 1);
					var b = new List<Vert>(n + 1);
					for (var i = 0; i < n; i++)
					{
						var j = (i + 1) % n;
						var ti = types[i];
						var tj = types[j];
						var vi = poly.Verts[i];
						var vj = poly.Verts[j];
						if (ti != Back)
						{
							f.Add(vi);
						}

						if (ti != Front)
						{
							b.Add(vi);
						}

						if ((ti | tj) == Spanning)
						{
							var t = (plane.W - V3.Dot(plane.N, vi.P)) / V3.Dot(plane.N, vj.P - vi.P);
							var v = vi.Lerp(vj, t);
							f.Add(v);
							b.Add(v);
						}
					}

					if (f.Count >= 3)
					{
						front.Add(new Polygon(f, poly.Plane, poly.Tag));
					}

					if (b.Count >= 3)
					{
						back.Add(new Polygon(b, poly.Plane, poly.Tag));
					}

					break;
				}
			}
		}

		/// A BSP tree node. Every walk is iterative: a convex solid makes a tree as deep as its face count, which
		/// would overflow the stack for big meshes if recursive.
		private sealed class Node
		{
			public bool HasPlane;
			public Plane Plane;
			public Node FrontNode, BackNode;
			public List<Polygon> Polygons = new();

			private IEnumerable<Node> All()
			{
				var stack = new Stack<Node>();
				stack.Push(this);
				while (stack.Count > 0)
				{
					var n = stack.Pop();
					yield return n;
					if (n.FrontNode != null)
					{
						stack.Push(n.FrontNode);
					}

					if (n.BackNode != null)
					{
						stack.Push(n.BackNode);
					}
				}
			}

			public void Invert()
			{
				foreach (var n in All())
				{
					foreach (var p in n.Polygons)
					{
						p.Flip();
					}

					n.Plane = n.Plane.Flipped;
					(n.FrontNode, n.BackNode) = (n.BackNode, n.FrontNode);
				}
			}

			/// The parts of polygons outside this tree's solid
			public List<Polygon> ClipPolygons(List<Polygon> polygons)
			{
				var result = new List<Polygon>();
				var stack = new Stack<(Node, List<Polygon>)>();
				stack.Push((this, polygons));
				while (stack.Count > 0)
				{
					var (node, list) = stack.Pop();
					if (!node.HasPlane)
					{
						result.AddRange(list);
						continue;
					}

					var front = new List<Polygon>();
					var back = new List<Polygon>();
					foreach (var p in list)
					{
						Split(node.Plane, p, front, back, front, back);
					}

					if (node.FrontNode != null)
					{
						stack.Push((node.FrontNode, front));
					}
					else
					{
						result.AddRange(front);
					}

					if (node.BackNode != null)
					{
						stack.Push((node.BackNode, back));
					}
				}

				return result;
			}

			/// Clips every polygon of this tree in one batch (clipping node by node costs a walk of the other tree per
			/// node); the survivors are kept at the root, since only the planes' structure matters from here on
			public void ClipTo(Node bsp)
			{
				var all = AllPolygons();
				foreach (var n in All())
				{
					n.Polygons = new List<Polygon>();
				}

				Polygons = bsp.ClipPolygons(all);
			}

			public List<Polygon> AllPolygons()
			{
				var r = new List<Polygon>();
				foreach (var n in All())
				{
					r.AddRange(n.Polygons);
				}

				return r;
			}

			public void Build(List<Polygon> polygons)
			{
				var stack = new Stack<(Node, List<Polygon>)>();
				stack.Push((this, polygons));
				while (stack.Count > 0)
				{
					var (node, list) = stack.Pop();
					if (list.Count == 0)
					{
						continue;
					}

					if (!node.HasPlane)
					{
						node.Plane = list[0].Plane;
						node.HasPlane = true;
					}

					var front = new List<Polygon>();
					var back = new List<Polygon>();
					foreach (var p in list)
					{
						Split(node.Plane, p, node.Polygons, node.Polygons, front, back);
					}

					if (front.Count > 0)
					{
						stack.Push((node.FrontNode ??= new Node(), front));
					}

					if (back.Count > 0)
					{
						stack.Push((node.BackNode ??= new Node(), back));
					}
				}
			}
		}

		/// A closed piece of a mesh and its bounds
		private sealed class Solid
		{
			public readonly List<Polygon> Polygons;
			public V3 Min, Max;

			public Solid(List<Polygon> polygons)
			{
				Polygons = polygons;
				Min = new V3(double.MaxValue, double.MaxValue, double.MaxValue);
				Max = new V3(double.MinValue, double.MinValue, double.MinValue);
				foreach (var p in polygons)
				{
					foreach (var v in p.Verts)
				{
					Min = V3.Min(Min, v.P);
					Max = V3.Max(Max, v.P);
				}
				}
			}

			public bool Overlaps(Solid o)
			{
				const double e = WeldDistance;
				return Min.X <= o.Max.X + e && o.Min.X <= Max.X + e && Min.Y <= o.Max.Y + e && o.Min.Y <= Max.Y + e
					&& Min.Z <= o.Max.Z + e && o.Min.Z <= Max.Z + e;
			}

			public Solid Clone()
			{
				var list = new List<Polygon>(Polygons.Count);
				foreach (var p in Polygons)
				{
					list.Add(p.Clone());
				}

				return new Solid(list);
			}
		}

		// ---- Mesh in ----

		/// The faces from..to of the mesh as polygons, one Solid per connected part (faces sharing a point, by position)
		private static List<Solid> Parts(MeshData m, int[] welded, int from, int to, Layout layout)
		{
			var parent = new int[to - from];
			for (var i = 0; i < parent.Length; i++)
			{
				parent[i] = i;
			}

			int Find(int x)
			{
				while (parent[x] != x)
				{
					x = parent[x] = parent[parent[x]];
				}

				return x;
			}

			var owner = new Dictionary<int, int>();
			for (var f = from; f < to; f++)
			{
				for (var i = 0; i < m.FaceSize[f]; i++)
				{
					var p = welded[m.Corner(f, i)];
					if (owner.TryGetValue(p, out var o))
					{
						parent[Find(f - from)] = Find(o - from);
					}
					else
					{
						owner[p] = f;
					}
				}
			}

			var byRoot = new Dictionary<int, List<Polygon>>();
			var order = new List<List<Polygon>>();
			for (var f = from; f < to; f++)
			{
				var root = Find(f - from);
				if (!byRoot.TryGetValue(root, out var list))
				{
					byRoot[root] = list = new List<Polygon>();
					order.Add(list);
				}

				AddFace(m, f, layout, list);
			}

			var parts = new List<Solid>();
			foreach (var list in order)
			{
				if (list.Count > 0)
				{
					parts.Add(new Solid(list));
				}
			}

			return parts;
		}

		/// A face as one polygon when it is planar and convex, else as the fan of triangles it renders as
		private static void AddFace(MeshData m, int f, Layout layout, List<Polygon> into)
		{
			var n = m.FaceSize[f];
			if (n < 3)
			{
				return;
			}

			var s = m.FaceStart[f];
			var verts = new List<Vert>(n);
			for (var i = 0; i < n; i++)
			{
				var p = m.Corners[s + i];
				verts.Add(new Vert(new V3(m.Positions[p]), layout.Read(p, s + i)));
			}

			if (FitPlane(verts, out var plane) && IsConvex(verts, plane.N))
			{
				into.Add(new Polygon(verts, plane, f));
				return;
			}

			for (var i = 1; i + 1 < n; i++)
			{
				var tri = new List<Vert>(3) { verts[0], verts[i], verts[i + 1] };
				if (FitPlane(tri, out var tp))
				{
					into.Add(new Polygon(tri, tp, f));
				}
			}
		}

		/// Newell's normal through the centroid; false when the polygon has no area or isn't flat
		private static bool FitPlane(List<Vert> verts, out Plane plane)
		{
			var normal = new V3();
			var centre = new V3();
			var n = verts.Count;
			for (var i = 0; i < n; i++)
			{
				var a = verts[i].P;
				var b = verts[(i + 1) % n].P;
				normal.X += (a.Y - b.Y) * (a.Z + b.Z);
				normal.Y += (a.Z - b.Z) * (a.X + b.X);
				normal.Z += (a.X - b.X) * (a.Y + b.Y);
				centre += a;
			}

			var len = normal.Length;
			plane = default;
			if (len < 1e-12)
			{
				return false;
			}

			normal *= 1 / len;
			centre *= 1.0 / n;
			plane = new Plane(normal, V3.Dot(normal, centre));
			foreach (var v in verts)
			{
				if (Math.Abs(V3.Dot(normal, v.P) - plane.W) > Epsilon)
				{
					return false;
				}
			}

			return true;
		}

		private static bool IsConvex(List<Vert> verts, V3 normal)
		{
			var n = verts.Count;
			for (var i = 0; i < n; i++)
			{
				var a = verts[i].P;
				var b = verts[(i + 1) % n].P;
				var c = verts[(i + 2) % n].P;
				if (V3.Dot(V3.Cross(b - a, c - b), normal) < -1e-9)
				{
					return false;
				}
			}

			return true;
		}

		/// For each point, the index of the first point within the weld distance
		private static int[] WeldPoints(List<Vector3> positions)
		{
			var welder = new Welder();
			var r = new int[positions.Count];
			for (var i = 0; i < r.Length; i++)
			{
				r[i] = welder.Add(new V3(positions[i]));
			}

			return r;
		}

		/// Merges points closer than the weld distance, with a hash grid of that cell size
		private sealed class Welder
		{
			public readonly List<V3> Points = new();
			private readonly Dictionary<(long, long, long), List<int>> _grid = new();

			public int Add(V3 p)
			{
				var cx = (long)Math.Floor(p.X / WeldDistance);
				var cy = (long)Math.Floor(p.Y / WeldDistance);
				var cz = (long)Math.Floor(p.Z / WeldDistance);
				for (var x = -1; x <= 1; x++)
				{
					for (var y = -1; y <= 1; y++)
				{
					for (var z = -1; z <= 1; z++)
				{
					if (!_grid.TryGetValue((cx + x, cy + y, cz + z), out var list))
					{
						continue;
					}

					foreach (var j in list)
					{
						var d = Points[j] - p;
						if (V3.Dot(d, d) <= WeldDistance * WeldDistance)
						{
							return j;
						}
					}
				}
				}
				}

				if (!_grid.TryGetValue((cx, cy, cz), out var mine))
				{
					_grid[(cx, cy, cz)] = mine = new List<int>();
				}

				mine.Add(Points.Count);
				Points.Add(p);
				return Points.Count - 1;
			}
		}

		// ---- Mesh out ----

		private sealed class OutPoly
		{
			public List<int> P = new();
			public List<float[]> D = new();
			public int Tag;
			public V3 N;
			public bool Dead;
		}

		private static MeshData ToMesh(List<Polygon> polygons, MeshData source, Layout layout)
		{
			var welder = new Welder();
			var polys = new List<OutPoly>(polygons.Count);
			foreach (var poly in polygons)
			{
				var o = new OutPoly { Tag = poly.Tag, N = poly.Plane.N };
				foreach (var v in poly.Verts)
				{
					var id = welder.Add(v.P);
					if (o.P.Count > 0 && o.P[o.P.Count - 1] == id)
					{
						continue;
					}

					o.P.Add(id);
					o.D.Add(v.D);
				}

				while (o.P.Count > 1 && o.P[0] == o.P[o.P.Count - 1])
				{
					o.P.RemoveAt(o.P.Count - 1);
					o.D.RemoveAt(o.D.Count - 1);
				}

				if (o.P.Count >= 3 && Area(welder.Points, o.P) > 1e-12)
				{
					polys.Add(o);
				}
			}

			var points = welder.Points;
			FixTJunctions(points, polys);
			MergeFaceParts(points, polys);
			RemoveStraightPoints(points, polys);

			// Compact the points still in use and write the mesh
			var map = new int[points.Count];
			for (var i = 0; i < map.Length; i++)
			{
				map[i] = -1;
			}

			var m = new MeshData();
			var tags = new List<int>();
			var pointData = new List<float[]>();
			var cornerData = new List<float[]>();
			foreach (var o in polys)
			{
				if (o.Dead)
				{
					continue;
				}

				m.FaceStart.Add(m.Corners.Count);
				m.FaceSize.Add(o.P.Count);
				for (var i = 0; i < o.P.Count; i++)
				{
					var p = o.P[i];
					if (map[p] < 0)
					{
						map[p] = m.Positions.Count;
						m.Positions.Add(points[p].ToVector3());
						pointData.Add(o.D[i]);
					}

					m.Corners.Add(map[p]);
					cornerData.Add(o.D[i]);
				}

				tags.Add(o.Tag);
			}

			m.PointAttrs.Grow(m.PointCount);
			m.CornerAttrs.Grow(m.CornerCount);
			m.FaceAttrs.CopyFrom(source.FaceAttrs, tags);
			layout.Write(m, pointData, cornerData);
			return m;
		}

		private static double Area(List<V3> points, List<int> loop)
		{
			var sum = new V3();
			for (var i = 0; i < loop.Count; i++)
			{
				sum += V3.Cross(points[loop[i]], points[loop[(i + 1) % loop.Count]]);
			}

			return sum.Length * 0.5;
		}

		/// Where a point lies inside another polygon's edge (a cut ended there on one side only), adds it to that
		/// edge, so every edge meets exactly one partner and the mesh is closed
		private static void FixTJunctions(List<V3> points, List<OutPoly> polys)
		{
			var totalLength = 0.0;
			var edges = 0;
			foreach (var o in polys)
			{
				for (var i = 0; i < o.P.Count; i++)
				{
					totalLength += (points[o.P[(i + 1) % o.P.Count]] - points[o.P[i]]).Length;
					edges++;
				}
			}

			if (edges == 0)
			{
				return;
			}

			var cell = Math.Max(totalLength / edges, 1e-3);
			var grid = new Dictionary<(long, long, long), List<int>>();
			(long, long, long) Key(V3 p) => ((long)Math.Floor(p.X / cell), (long)Math.Floor(p.Y / cell), (long)Math.Floor(p.Z / cell));
			for (var i = 0; i < points.Count; i++)
			{
				var k = Key(points[i]);
				if (!grid.TryGetValue(k, out var list))
				{
					grid[k] = list = new List<int>();
				}

				list.Add(i);
			}

			var stamp = new int[points.Count];
			var edgeId = 0;
			var found = new List<(double t, int p)>();
			foreach (var o in polys)
			{
				for (var i = 0; i < o.P.Count; i++)
				{
					var a = o.P[i];
					var b = o.P[(i + 1) % o.P.Count];
					var pa = points[a];
					var d = points[b] - pa;
					var len2 = V3.Dot(d, d);
					if (len2 < 1e-18)
					{
						continue;
					}

					edgeId++;
					found.Clear();
					var steps = (int)Math.Ceiling(Math.Sqrt(len2) / cell);
					for (var s = 0; s <= steps; s++)
					{
						var (kx, ky, kz) = Key(pa + d * ((double)s / steps));
						for (var x = -1; x <= 1; x++)
						{
							for (var y = -1; y <= 1; y++)
						{
							for (var z = -1; z <= 1; z++)
						{
							if (!grid.TryGetValue((kx + x, ky + y, kz + z), out var list))
							{
								continue;
							}

							foreach (var p in list)
							{
								if (stamp[p] == edgeId || p == a || p == b)
								{
									continue;
								}

								stamp[p] = edgeId;
								var ap = points[p] - pa;
								var t = V3.Dot(ap, d) / len2;
								if (t <= 1e-9 || t >= 1 - 1e-9)
								{
									continue;
								}

								var off = ap - d * t;
								if (V3.Dot(off, off) <= WeldDistance * WeldDistance)
								{
									found.Add((t, p));
								}
							}
						}
						}
						}
					}

					if (found.Count == 0)
					{
						continue;
					}

					found.Sort((u, v) => u.t.CompareTo(v.t));
					var da = o.D[i];
					var db = o.D[(i + 1) % o.D.Count];
					for (var k = 0; k < found.Count; k++)
					{
						o.P.Insert(i + 1 + k, found[k].p);
						o.D.Insert(i + 1 + k, LerpData(da, db, found[k].t));
					}

					i += found.Count;
				}
			}
		}

		/// Puts the pieces of each original face back together where they form one convex polygon
		private static void MergeFaceParts(List<V3> points, List<OutPoly> polys)
		{
			var groups = new Dictionary<int, List<OutPoly>>();
			foreach (var o in polys)
			{
				if (!groups.TryGetValue(o.Tag, out var list))
				{
					groups[o.Tag] = list = new List<OutPoly>();
				}

				list.Add(o);
			}

			var edges = new Dictionary<(int, int), float[]>();
			var next = new Dictionary<int, (int to, float[] d)>();
			foreach (var group in groups.Values)
			{
				if (group.Count < 2)
				{
					continue;
				}

				edges.Clear();
				next.Clear();
				var ok = true;
				foreach (var o in group)
				{
					for (var i = 0; i < o.P.Count && ok; i++)
					{
						var key = (o.P[i], o.P[(i + 1) % o.P.Count]);
						if (edges.ContainsKey(key))
						{
							ok = false;
						}
						else
						{
							edges[key] = o.D[i];
						}
					}
				}

				if (!ok)
				{
					continue;
				}

				foreach (var kv in edges)
				{
					var (a, b) = kv.Key;
					if (edges.ContainsKey((b, a)))
					{
						continue;
					}

					if (next.ContainsKey(a))
					{
						ok = false;
						break;
					}

					next[a] = (b, kv.Value);
				}

				if (!ok || next.Count < 3)
				{
					continue;
				}

				var merged = new OutPoly { Tag = group[0].Tag, N = group[0].N };
				var start = -1;
				foreach (var k in next.Keys)
				{
					start = k;
					break;
				}

				var at = start;
				do
				{
					var (to, d) = next[at];
					merged.P.Add(at);
					merged.D.Add(d);
					at = to;
				} while (at != start && merged.P.Count <= next.Count && next.ContainsKey(at));

				if (at != start || merged.P.Count != next.Count)
				{
					continue;
				}

				var mp = new List<Vert>(merged.P.Count);
				foreach (var p in merged.P)
				{
					mp.Add(new Vert(points[p], null));
				}

				if (!IsConvex(mp, merged.N))
				{
					continue;
				}

				var sum = 0.0;
				foreach (var o in group)
				{
					sum += Area(points, o.P);
				}

				if (Math.Abs(Area(points, merged.P) - sum) > 1e-6 * Math.Max(1, sum))
				{
					continue;
				}

				foreach (var o in group)
				{
					o.Dead = true;
				}

				polys.Add(merged);
			}

			polys.RemoveAll(o => o.Dead);
		}

		/// Drops points that sit in the middle of a straight edge with nothing else meeting them (left by cuts
		/// whose pieces were merged again)
		private static void RemoveStraightPoints(List<V3> points, List<OutPoly> polys)
		{
			var n1 = new int[points.Count];
			var n2 = new int[points.Count];
			var degree = new int[points.Count];
			var seen = new HashSet<(int, int)>();
			foreach (var o in polys)
			{
				for (var i = 0; i < o.P.Count; i++)
				{
					var a = o.P[i];
					var b = o.P[(i + 1) % o.P.Count];
					if (!seen.Add(a < b ? (a, b) : (b, a)))
					{
						continue;
					}

					Link(a, b);
					Link(b, a);
				}
			}

			void Link(int a, int b)
			{
				if (degree[a] == 0)
				{
					n1[a] = b;
				}
				else if (degree[a] == 1)
				{
					n2[a] = b;
				}

				degree[a]++;
			}

			var remove = new bool[points.Count];
			var any = false;
			for (var p = 0; p < points.Count; p++)
			{
				if (degree[p] != 2)
				{
					continue;
				}

				var a = points[n1[p]];
				var d = points[n2[p]] - a;
				var len2 = V3.Dot(d, d);
				if (len2 < 1e-18)
				{
					continue;
				}

				var ap = points[p] - a;
				var t = V3.Dot(ap, d) / len2;
				var off = ap - d * t;
				if (t > 0 && t < 1 && V3.Dot(off, off) <= WeldDistance * WeldDistance)
				{
					remove[p] = any = true;
				}
			}

			if (!any)
			{
				return;
			}

			foreach (var o in polys)
			{
				var keep = 0;
				foreach (var p in o.P)
				{
					if (!remove[p])
					{
						keep++;
					}
				}

				if (keep < 3 || keep == o.P.Count)
				{
					continue;
				}

				for (var i = o.P.Count - 1; i >= 0; i--)
				{
					if (!remove[o.P[i]])
					{
						continue;
					}

					o.P.RemoveAt(i);
					o.D.RemoveAt(i);
				}
			}
		}

		/// Point and corner attributes flattened into one float array per corner, so cuts can interpolate them:
		/// colours and vectors blend, integers and booleans round back
		private sealed class Layout
		{
			private readonly List<(string name, ValueKind kind, int offset, bool point)> _fields = new();
			private readonly MeshData _mesh;
			private int _width;

			public Layout(MeshData m)
			{
				_mesh = m;
				foreach (var name in m.PointAttrs.Names)
				{
					Add(name, m.PointAttrs.Get(name).Kind, true);
				}

				foreach (var name in m.CornerAttrs.Names)
				{
					Add(name, m.CornerAttrs.Get(name).Kind, false);
				}
			}

			private void Add(string name, ValueKind kind, bool point)
			{
				_fields.Add((name, kind, _width, point));
				_width += Width(kind);
			}

			private static int Width(ValueKind kind) => kind == ValueKind.Vector ? 3 : kind == ValueKind.Color ? 4 : 1;

			public float[] Read(int point, int corner)
			{
				if (_fields.Count == 0)
				{
					return null;
				}

				var d = new float[_width];
				foreach (var (name, _, offset, isPoint) in _fields)
				{
					var data = (isPoint ? _mesh.PointAttrs : _mesh.CornerAttrs).Get(name).Data;
					var i = isPoint ? point : corner;
					switch (data)
					{
						case float[] f: d[offset] = f[i]; break;
						case int[] n: d[offset] = n[i]; break;
						case bool[] b: d[offset] = b[i] ? 1 : 0; break;
						case Vector3[] v:
							d[offset] = v[i].x;
							d[offset + 1] = v[i].y;
							d[offset + 2] = v[i].z;
							break;
						case Color[] c:
							d[offset] = c[i].r;
							d[offset + 1] = c[i].g;
							d[offset + 2] = c[i].b;
							d[offset + 3] = c[i].a;
							break;
					}
				}

				return d;
			}

			public void Write(MeshData m, List<float[]> pointData, List<float[]> cornerData)
			{
				foreach (var (name, kind, offset, isPoint) in _fields)
				{
					var rows = isPoint ? pointData : cornerData;
					var a = Attribute.Blank(kind, rows.Count);
					for (var i = 0; i < rows.Count; i++)
					{
						var d = rows[i];
						if (d == null)
						{
							continue;
						}

						switch (a.Data)
						{
							case float[] f: f[i] = d[offset]; break;
							case int[] n: n[i] = Mathf.RoundToInt(d[offset]); break;
							case bool[] b: b[i] = d[offset] > 0.5f; break;
							case Vector3[] v: v[i] = new Vector3(d[offset], d[offset + 1], d[offset + 2]); break;
							case Color[] c: c[i] = new Color(d[offset], d[offset + 1], d[offset + 2], d[offset + 3]); break;
						}
					}

					(isPoint ? m.PointAttrs : m.CornerAttrs).Set(name, a);
				}
			}
		}
	}
}
