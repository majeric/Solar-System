using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	/// Fair Weather's town grammar (Game/FairWeather/TownGrammar.cs) as reusable pieces: the footprint shapes and a
	/// writer for prisms, rims and caps. Outlines are counter-clockwise in plan, as Vector2(x, z).
	public static class BuildingOps
	{
		public static List<Vector2> RoundedRect(float hx, float hy, float r, int segments)
		{
			r = Mathf.Clamp(r, 0, Mathf.Min(hx, hy) - 0.01f);
			var points = new List<Vector2>();
			var corners = new[] { new Vector2(hx - r, hy - r), new Vector2(-hx + r, hy - r), new Vector2(-hx + r, -hy + r), new Vector2(hx - r, -hy + r) };
			var signs = new[] { new Vector2(1, 1), new Vector2(-1, 1), new Vector2(-1, -1), new Vector2(1, -1) };
			for (var c = 0; c < 4; c++)
			{
				if (segments <= 0 || r <= 0.01f)
				{
					points.Add(new Vector2(signs[c].x * hx, signs[c].y * hy));
					continue;
				}

				for (var k = 0; k <= segments; k++)
				{
					var angle = (c * 90f + 90f * k / segments) * Mathf.Deg2Rad;
					points.Add(corners[c] + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * r);
				}
			}

			return points;
		}

		/// n = 2 is an ellipse, 3-4 a rounded slab
		public static List<Vector2> Superellipse(float hx, float hy, float n, int segments)
		{
			var points = new List<Vector2>(segments);
			n = Mathf.Max(0.5f, n);
			for (var k = 0; k < segments; k++)
			{
				var t = 2 * Mathf.PI * k / segments;
				var c = Mathf.Cos(t);
				var s = Mathf.Sin(t);
				points.Add(new Vector2(hx * Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), 2 / n), hy * Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), 2 / n)));
			}

			return points;
		}

		/// Straight sides and round ends, long along x
		public static List<Vector2> Capsule(float hx, float hy, int segments)
		{
			var r = Mathf.Min(hx, hy);
			var straight = hx - r;
			var points = new List<Vector2>();
			for (var k = 0; k <= segments; k++)
			{
				var t = -Mathf.PI / 2 + Mathf.PI * k / segments;
				points.Add(new Vector2(straight + Mathf.Cos(t) * r, Mathf.Sin(t) * r));
			}

			for (var k = 0; k <= segments; k++)
			{
				var t = Mathf.PI / 2 + Mathf.PI * k / segments;
				points.Add(new Vector2(-straight + Mathf.Cos(t) * r, Mathf.Sin(t) * r));
			}

			return points;
		}

		/// A curved band (the crescents): its centre line bows towards the front (+z) by sag over its width
		public static List<Vector2> Band(float hx, float depth, float sag, int n)
		{
			var outer = new List<Vector2>();
			var inner = new List<Vector2>();
			for (var k = 0; k <= n; k++)
			{
				var x = -hx + 2 * hx * k / n;
				var t = x / hx;
				var y = sag * (1 - t * t) - sag / 2;
				var normal = new Vector2(2 * sag * t / hx, 1).normalized;
				outer.Add(new Vector2(x, y) + normal * depth / 2);
				inner.Add(new Vector2(x, y) - normal * depth / 2);
			}

			outer.Reverse();
			outer.AddRange(inner);
			return outer;
		}

		public static float SignedArea(List<Vector2> p)
		{
			var a = 0f;
			for (int i = 0, j = p.Count - 1; i < p.Count; j = i++)
			{
				a += p[j].x * p[i].y - p[i].x * p[j].y;
			}
			return a * 0.5f;
		}

		/// Moves each point along its corner's bisector: inward for positive d (the grammar's way; fine for its gentle
		/// shapes, concave bands included, where clipping would not be)
		public static List<Vector2> Inset(List<Vector2> poly, float d)
		{
			var n = poly.Count;
			var result = new List<Vector2>(n);
			for (var k = 0; k < n; k++)
			{
				var e0 = (poly[k] - poly[(k - 1 + n) % n]).normalized;
				var e1 = (poly[(k + 1) % n] - poly[k]).normalized;
				var n0 = new Vector2(e0.y, -e0.x);
				var bisector = (n0 + new Vector2(e1.y, -e1.x)).normalized;
				result.Add(poly[k] - bisector * d / Mathf.Max(0.4f, Vector2.Dot(bisector, n0)));
			}

			return result;
		}

		/// The outlines of a geometry's curves, counter-clockwise in plan
		public static List<List<Vector2>> Outlines(Geometry g)
		{
			var list = new List<List<Vector2>>();
			var c = g.Curves;
			if (c == null)
			{
				return list;
			}
			for (var s = 0; s < c.SplineCount; s++)
			{
				var poly = new List<Vector2>();
				for (var i = 0; i < c.SplineSize[s]; i++)
				{
					var p = c.Positions[c.SplineStart[s] + i];
					var q = new Vector2(p.x, p.z);
					if (poly.Count == 0 || (poly[poly.Count - 1] - q).sqrMagnitude > 1e-8f)
					{
						poly.Add(q);
					}
				}

				if (poly.Count > 2 && (poly[0] - poly[poly.Count - 1]).sqrMagnitude < 1e-8f)
				{
					poly.RemoveAt(poly.Count - 1);
				}
				if (poly.Count < 3)
				{
					continue;
				}
				if (SignedArea(poly) < 0)
				{
					poly.Reverse();
				}
				list.Add(poly);
			}

			return list;
		}
	}

	/// Builds grammar-style masses into one MeshData with a colour per face and a mark on chosen faces
	public sealed class PrismWriter
	{
		public readonly MeshData Mesh = new();
		private readonly List<Color> _colours = new();
		private readonly List<bool> _marked = new();

		private static Vector3 P(Vector2 p, float y) => new(p.x, y, p.y);

		private void Face(IList<int> ids, Vector3 facing, Color colour, bool mark)
		{
			var m = Mesh;
			// Newell's normal: right even when a corner repeats (a ring quad where an outline pinches to a point)
			var n = Vector3.zero;
			for (var i = 0; i < ids.Count; i++)
			{
				n += Vector3.Cross(m.Positions[ids[i]], m.Positions[ids[(i + 1) % ids.Count]]);
			}
			if (Vector3.Dot(n, facing) < 0)
			{
				var r = new int[ids.Count];
				for (var i = 0; i < r.Length; i++)
				{
					r[i] = ids[ids.Count - 1 - i];
				}
				ids = r;
			}

			m.AddFace(ids);
			_colours.Add(colour);
			_marked.Add(mark);
		}

		/// One face through the points (repeats dropped; a quad that isn't flat split in two, so a Boolean can use it)
		public void Polygon(IList<Vector3> points, Vector3 facing, Color colour, bool mark = false)
		{
			var pts = new List<Vector3>(points.Count);
			foreach (var p in points)
			{
				if (pts.Count == 0 || (pts[pts.Count - 1] - p).sqrMagnitude > 1e-8f)
				{
					pts.Add(p);
				}
			}

			if (pts.Count > 3 && (pts[0] - pts[pts.Count - 1]).sqrMagnitude <= 1e-8f)
			{
				pts.RemoveAt(pts.Count - 1);
			}
			if (pts.Count < 3)
			{
				return;
			}
			if (pts.Count == 4)
			{
				var n = Vector3.Cross(pts[1] - pts[0], pts[2] - pts[0]);
				if (n.sqrMagnitude > 1e-12f && Mathf.Abs(Vector3.Dot(n.normalized, pts[3] - pts[0])) > 1e-4f)
				{
					Polygon(new[] { pts[0], pts[1], pts[2] }, facing, colour, mark);
					Polygon(new[] { pts[0], pts[2], pts[3] }, facing, colour, mark);
					return;
				}
			}

			var ids = new int[pts.Count];
			for (var i = 0; i < ids.Length; i++)
			{
				ids[i] = Mesh.AddPoint(pts[i]);
			}
			Face(ids, facing, colour, mark);
		}

		/// Walls of an outline from y0 to y1, facing out, with a top and bottom cap when given colours
		public void Prism(List<Vector2> poly, float y0, float y1, Color wall, Color? top = null, Color? bottom = null, bool mark = false)
		{
			Walls(poly, y0, y1, true, wall, mark);
			if (top.HasValue)
			{
				Cap(poly, y1, true, top.Value);
			}
			if (bottom.HasValue)
			{
				Cap(poly, y0, false, bottom.Value);
			}
		}

		/// Walls of an outline from y0 to y1, facing out of it or into it
		public void Walls(List<Vector2> poly, float y0, float y1, bool outward, Color colour, bool mark = false)
		{
			var n = poly.Count;
			for (var k = 0; k < n; k++)
			{
				var p0 = poly[k];
				var p1 = poly[(k + 1) % n];
				var edge = p1 - p0;
				if (edge.sqrMagnitude < 1e-6f)
				{
					continue;
				}
				var ids = new[] { Mesh.AddPoint(P(p0, y0)), Mesh.AddPoint(P(p1, y0)), Mesh.AddPoint(P(p1, y1)), Mesh.AddPoint(P(p0, y1)) };
				var facing = new Vector3(edge.y, 0, -edge.x);
				Face(ids, outward ? facing : -facing, colour, mark);
			}
		}

		/// A flat ring between two outlines of the same point count (one an inset of the other) at height y, facing
		/// up or down: the ledge where a wall steps in or out
		public void Ring(List<Vector2> a, List<Vector2> b, float y, bool up, Color colour, bool mark = false)
		{
			var n = Mathf.Min(a.Count, b.Count);
			for (var k = 0; k < n; k++)
			{
				var ids = new List<int>(4);
				void Add(Vector2 p)
				{
					var i = Mesh.AddPoint(P(p, y));
					if (ids.Count == 0 || (Mesh.Positions[ids[ids.Count - 1]] - Mesh.Positions[i]).sqrMagnitude > 1e-6f)
					{
						ids.Add(i);
					}
				}

				Add(a[k]);
				Add(a[(k + 1) % n]);
				Add(b[(k + 1) % n]);
				Add(b[k]);
				if (ids.Count > 3 && (Mesh.Positions[ids[0]] - Mesh.Positions[ids[ids.Count - 1]]).sqrMagnitude < 1e-6f)
				{
					ids.RemoveAt(ids.Count - 1);
				}
				if (ids.Count < 3)
				{
					continue;
				}
				Face(ids, up ? Vector3.up : Vector3.down, colour, mark);
			}
		}

		/// A cap, ear-clipped (Fill Curve's triangulation) so concave outlines fill correctly
		public void Cap(List<Vector2> poly, float y, bool up, Color colour, bool mark = false)
		{
			var temp = new MeshData();
			var pts = new List<Vector3>(poly.Count);
			foreach (var p in poly)
			{
				pts.Add(P(p, y));
			}
			FillCurveNode.Fill(temp, pts);
			for (var f = 0; f < temp.FaceCount; f++)
			{
				var ids = new int[temp.FaceSize[f]];
				for (var i = 0; i < ids.Length; i++)
				{
					ids[i] = Mesh.AddPoint(temp.Positions[temp.Corner(f, i)]);
				}
				Face(ids, up ? Vector3.up : Vector3.down, colour, mark);
			}
		}

		/// A rounded slab edge (a bullnose): three bands, the middle standing proudest, closed into one solid (the
		/// ledges between the bands and a cap under and over it) so no angle sees into the building through it
		public void Rim(List<Vector2> poly, float y, float thickness, float proud, Color colour)
		{
			var bevel = Mathf.Min(0.25f, thickness * 0.3f);
			var soft = Mathf.Min(proud, 0.2f);
			var outer = BuildingOps.Inset(poly, -proud);
			if (soft < 1e-3f)
			{
				Prism(outer, y, y + thickness, colour, colour, colour);
				return;
			}

			var band = BuildingOps.Inset(poly, -proud + soft);
			Prism(band, y, y + bevel, colour, null, colour);
			Ring(band, outer, y + bevel, false, colour);
			Walls(outer, y + bevel, y + thickness - bevel, true, colour);
			Ring(band, outer, y + thickness - bevel, true, colour);
			Prism(band, y + thickness - bevel, y + thickness, colour, colour);
		}

		/// Caps every hole so the mesh is closed: each loop of edges with a face on one side only gets a face (or a fan of them) on its
		/// other side, in the colour of the face beside it. A window laid on a wall becomes a sheet with a back, a box left without
		/// its hidden sides is closed, an open sweep gets its ends. Points within Weld of each other are one. An edge two or more faces
		/// already share is left as it is
		public void CloseHoles(float weld = 0.001f)
		{
			var m = Mesh;
			var ids = new int[m.Positions.Count];
			var keys = new Dictionary<Vector3Int, int>();
			for (var i = 0; i < ids.Length; i++)
			{
				var p = m.Positions[i];
				var key = new Vector3Int(Mathf.RoundToInt(p.x / weld), Mathf.RoundToInt(p.y / weld), Mathf.RoundToInt(p.z / weld));
				if (!keys.TryGetValue(key, out var id))
				{
					id = keys.Count;
					keys[key] = id;
				}
				ids[i] = id;
			}

			// Each directed edge's faces, and so the edges with no partner running the other way
			var edges = new Dictionary<(int, int), List<int>>();
			var at = new Dictionary<int, Vector3>();
			var faces = m.FaceCount;
			for (var f = 0; f < faces; f++)
			{
				var n = m.FaceSize[f];
				for (var k = 0; k < n; k++)
				{
					int ca = m.Corner(f, k), cb = m.Corner(f, (k + 1) % n);
					int a = ids[ca], b = ids[cb];
					if (a == b)
					{
						continue;
					}
					at[a] = m.Positions[ca];
					at[b] = m.Positions[cb];
					if (!edges.TryGetValue((a, b), out var list))
					{
						edges[(a, b)] = list = new List<int>();
					}
					list.Add(f);
				}
			}

			// Only an edge with one face in all is open: two faces wound the same way, or three or more, are left as they are, as a cap
			// there would only add to them
			var open = new Dictionary<int, List<(int to, int face)>>();
			foreach (var pair in edges)
			{
				edges.TryGetValue((pair.Key.Item2, pair.Key.Item1), out var back);
				if (pair.Value.Count + (back?.Count ?? 0) != 1)
				{
					continue;
				}
				for (var k = 0; k < pair.Value.Count; k++)
				{
					if (!open.TryGetValue(pair.Key.Item1, out var from))
					{
						open[pair.Key.Item1] = from = new List<(int, int)>();
					}
					from.Add((pair.Key.Item2, pair.Value[k]));
				}
			}

			// Walk each hole along its open edges and cap it, turned to face away from the faces round it
			foreach (var start in new List<int>(open.Keys))
			{
				while (open.TryGetValue(start, out var first) && first.Count > 0)
				{
					var loop = new List<int> { start };
					var colour = _colours[first[0].face];
					var here = start;
					var closed = false;
					for (var guard = 0; guard < 4096; guard++)
					{
						if (!open.TryGetValue(here, out var next) || next.Count == 0)
						{
							break;
						}
						var to = next[next.Count - 1].to;
						next.RemoveAt(next.Count - 1);
						if (to == start)
						{
							closed = true;
							break;
						}
						loop.Add(to);
						here = to;
					}
					if (!closed || loop.Count < 3)
					{
						continue;
					}

					var points = new List<Vector3>(loop.Count);
					for (var k = loop.Count - 1; k >= 0; k--)
					{
						points.Add(at[loop[k]]);
					}
					Cap(points, colour);
				}
			}
		}

		/// How far a cap over a flat hole stands back from it (m): a sheet capped with no depth would share its edges front and back
		private const float CapDepth = 0.01f;

		/// A cap over a hole's outline (wound as the cap faces): ear-clipped in its plane, or a fan where that finds nothing. Over a
		/// flat hole the cap stands CapDepth back, joined to the hole's edge by a band, so what it closes is a thin solid
		private void Cap(List<Vector3> points, Color colour)
		{
			var facing = Vector3.zero;
			for (var i = 0; i < points.Count; i++)
			{
				facing += Vector3.Cross(points[i], points[(i + 1) % points.Count]);
			}
			if (facing.sqrMagnitude > 1e-12f && Flat(points, facing.normalized))
			{
				var back = facing.normalized * CapDepth;
				var moved = new List<Vector3>(points.Count);
				for (var i = 0; i < points.Count; i++)
				{
					var p = points[i];
					var q = points[(i + 1) % points.Count];
					Face(new[] { Mesh.AddPoint(p), Mesh.AddPoint(q), Mesh.AddPoint(q + back), Mesh.AddPoint(p + back) }, Vector3.Cross(q - p, facing), colour, false);
					moved.Add(p + back);
				}
				points = moved;
			}
			var temp = new MeshData();
			FillCurveNode.Fill(temp, points);
			if (temp.FaceCount == 0)
			{
				for (var i = 1; i + 1 < points.Count; i++)
				{
					Face(new[] { Mesh.AddPoint(points[0]), Mesh.AddPoint(points[i]), Mesh.AddPoint(points[i + 1]) }, facing, colour, false);
				}
				return;
			}
			for (var f = 0; f < temp.FaceCount; f++)
			{
				var corners = new int[temp.FaceSize[f]];
				for (var i = 0; i < corners.Length; i++)
				{
					corners[i] = Mesh.AddPoint(temp.Positions[temp.Corner(f, i)]);
				}
				Face(corners, facing, colour, false);
			}
		}

		/// Whether an outline lies in one plane, to a millimetre
		private static bool Flat(List<Vector3> points, Vector3 normal)
		{
			var d = Vector3.Dot(points[0], normal);
			foreach (var p in points)
			{
				if (Mathf.Abs(Vector3.Dot(p, normal) - d) > 0.001f)
				{
					return false;
				}
			}
			return true;
		}

		/// The mesh with its colours and the mark as a face attribute (for a selection output)
		public MeshData Finish(string markName)
		{
			Mesh.FaceAttrs.Set("color", _colours.ToArray());
			if (markName != null)
			{
				Mesh.FaceAttrs.Set(markName, _marked.ToArray());
			}
			return Mesh;
		}
	}
}
