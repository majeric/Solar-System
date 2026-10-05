using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	/// Fills each spline's outline: one polygon face when it is convex, otherwise triangles by ear clipping, so
	/// concave outlines (an L-shaped plaza) fill correctly. The fill faces up, or whichever way its winding leans
	/// least against +Y.
	[GeoNode("Curve/Fill Curve")]
	public class FillCurveNode : GeoNode
	{
		public override void Define()
		{
			InGeometry("Curve");
			OutGeometry("Mesh");
		}

		public override void Run(NodeContext ctx)
		{
			var g = ctx.GeometryRead("Curve");
			var m = new MeshData();
			if (g.Curves != null)
			{
				var pts = new List<Vector3>();
				for (var s = 0; s < g.Curves.SplineCount; s++)
				{
					var n = g.Curves.SplineSize[s];
					if (n < 3)
					{
						continue;
					}
					pts.Clear();
					for (var i = 0; i < n; i++)
					{
						pts.Add(g.Curves.Point(s, i));
					}
					Fill(m, pts);
				}
			}

			ctx.Set("Mesh", new Geometry { Mesh = m });
		}

		/// Adds the outline's points and its fill to m
		public static void Fill(MeshData m, List<Vector3> pts)
		{
			var n = pts.Count;
			var ids = new int[n];
			for (var i = 0; i < n; i++)
			{
				ids[i] = m.AddPoint(pts[i]);
			}

			// The corner order: as given, or reversed about the first point (as Flip does) to face up
			var normal = Newell(pts);
			var order = new int[n];
			var flip = Vector3.Dot(normal, Vector3.up) < 0;
			for (var i = 0; i < n; i++)
			{
				order[i] = flip ? (n - i) % n : i;
			}
			if (flip)
			{
				normal = -normal;
			}
			if (normal.sqrMagnitude < 1e-20f)
			{
				normal = Vector3.up;
			}
			normal.Normalize();

			// The outline in its own plane, wound positively about the normal
			var u = Vector3.Cross(normal, Mathf.Abs(normal.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
			var v = Vector3.Cross(normal, u);
			var q = new Vector2[n];
			var lo = new Vector2(float.MaxValue, float.MaxValue);
			var hi = new Vector2(float.MinValue, float.MinValue);
			for (var i = 0; i < n; i++)
			{
				q[i] = new Vector2(Vector3.Dot(pts[order[i]], u), Vector3.Dot(pts[order[i]], v));
				lo = Vector2.Min(lo, q[i]);
				hi = Vector2.Max(hi, q[i]);
			}

			var size = Mathf.Max(hi.x - lo.x, hi.y - lo.y);
			var eps = 1e-6f * size * size;
			var convex = true;
			for (var i = 0; i < n && convex; i++)
			{
				if (RegionOps.Cross(q[(i + n - 1) % n], q[i], q[(i + 1) % n]) < -eps)
				{
					convex = false;
				}
			}

			if (convex)
			{
				var corners = new int[n];
				for (var i = 0; i < n; i++)
				{
					corners[i] = ids[order[i]];
				}
				m.AddFace(corners);
				return;
			}

			// Ear clipping over positions in the ordered list
			var idx = new List<int>(n);
			for (var i = 0; i < n; i++)
			{
				idx.Add(i);
			}
			while (idx.Count > 3)
			{
				var found = false;
				for (var k = 0; k < idx.Count && !found; k++)
				{
					var a = idx[(k + idx.Count - 1) % idx.Count];
					var b = idx[k];
					var c = idx[(k + 1) % idx.Count];
					if (RegionOps.Cross(q[a], q[b], q[c]) <= eps)
					{
						continue;
					}
					var ear = true;
					foreach (var o in idx)
					{
						// Corners on the triangle's edges block it too: a diagonal may not touch the outline
						if (o == a || o == b || o == c)
						{
							continue;
						}
						if (RegionOps.Cross(q[a], q[b], q[o]) >= -eps && RegionOps.Cross(q[b], q[c], q[o]) >= -eps && RegionOps.Cross(q[c], q[a], q[o]) >= -eps)
						{
							ear = false;
							break;
						}
					}

					if (!ear)
					{
						continue;
					}
					m.AddFace(ids[order[a]], ids[order[b]], ids[order[c]]);
					idx.RemoveAt(k);
					found = true;
				}

				if (found)
				{
					continue;
				}
				// Only flat or tangled corners are left: drop a flat one, else fan what remains
				var flat = -1;
				for (var k = 0; k < idx.Count && flat < 0; k++)
				{
					var cross = RegionOps.Cross(q[idx[(k + idx.Count - 1) % idx.Count]], q[idx[k]], q[idx[(k + 1) % idx.Count]]);
					if (Mathf.Abs(cross) <= eps)
					{
						flat = k;
					}
				}

				if (flat >= 0)
				{
					idx.RemoveAt(flat);
					continue;
				}

				for (var k = 1; k + 1 < idx.Count; k++)
				{
					m.AddFace(ids[order[idx[0]]], ids[order[idx[k]]], ids[order[idx[k + 1]]]);
				}
				idx.Clear();
			}

			if (idx.Count == 3 && RegionOps.Cross(q[idx[0]], q[idx[1]], q[idx[2]]) > eps)
			{
				m.AddFace(ids[order[idx[0]]], ids[order[idx[1]]], ids[order[idx[2]]]);
			}
		}

		/// Newell's normal of a closed outline (its length is twice the area)
		private static Vector3 Newell(List<Vector3> pts)
		{
			var normal = Vector3.zero;
			for (var i = 0; i < pts.Count; i++)
			{
				var a = pts[i];
				var b = pts[(i + 1) % pts.Count];
				normal.x += (a.y - b.y) * (a.z + b.z);
				normal.y += (a.z - b.z) * (a.x + b.x);
				normal.z += (a.x - b.x) * (a.y + b.y);
			}

			return normal;
		}
	}
}
