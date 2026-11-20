using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes
{
	/// Faces for the province and farm forms that never come out with a zero-area triangle. PrismWriter keeps a polygon whole and the
	/// output fans it, so a ring cap with corners along a straight run, or an outline with a point part-way along an edge, fans into
	/// slivers with no area. Poly writes such a polygon as triangles that all have area (an ear is only cut when no other corner
	/// touches it), keeping every corner so the neighbours' edges still meet it
	///
	/// It also keeps each solid apart from the next. A form is many boxes, drums and roofs set against one another, so where two touch
	/// they share faces and edges, and an edge shared by four faces is not a surface. Begin and End bracket one solid (nested ones are
	/// part of it); faces outside any bracket are the loose group. Finish then slides every group a different hair's breadth (steps of
	/// 0.15 mm, so no two meet within the manifold check's tenth of a millimetre) and caps whatever each leaves open
	public static class FormMesh
	{
		private const float Eps = 5e-7f;

		private sealed class Groups
		{
			public readonly List<int> OfFace = new List<int>();
			public int Current;
			public int Depth;
			public int Last;

			public void Sync(int faces)
			{
				while (OfFace.Count < faces)
				{
					OfFace.Add(Current);
				}
			}
		}

		private static readonly ConditionalWeakTable<PrismWriter, Groups> States = new ConditionalWeakTable<PrismWriter, Groups>();

		/// Starts one solid: its faces move together, apart from every other solid's
		public static void Begin(PrismWriter w)
		{
			Groups g = States.GetOrCreateValue(w);
			if (g.Depth == 0)
			{
				g.Sync(w.Mesh.FaceCount);
				g.Current = ++g.Last;
			}

			g.Depth++;
		}

		/// Whether a solid is being written (between Begin and End)
		public static bool Inside(PrismWriter w) => States.TryGetValue(w, out Groups g) && g.Depth > 0;

		/// Ends the solid Begin started
		public static void End(PrismWriter w)
		{
			Groups g = States.GetOrCreateValue(w);
			if (--g.Depth == 0)
			{
				g.Sync(w.Mesh.FaceCount);
				g.Current = 0;
			}
		}

		private sealed class Face
		{
			public List<Vector3> Points;
			public Vector3 Normal;
			public Color Colour;
			public int Group;
		}

		/// The writer's mesh, finished so it is manifold: points that lie along another face's edge are put into that edge (so the two
		/// meet corner to corner), each group is slid its own hair's breadth so solids set against one another stop sharing faces, every
		/// hole is capped to the manifold check's own weld, and polygons are cut into triangles with area
		public static MeshData Finish(PrismWriter w)
		{
			Groups g = States.GetOrCreateValue(w);
			MeshData m = w.Finish(null);
			g.Sync(m.FaceCount);
			Color[] colours = m.FaceAttrs.Get("color").Colors();
			List<Face> faces = new List<Face>(m.FaceCount);
			for (int f = 0; f < m.FaceCount; f++)
			{
				List<Vector3> pts = new List<Vector3>(m.FaceSize[f]);
				for (int i = 0; i < m.FaceSize[f]; i++)
				{
					pts.Add(m.Positions[m.Corner(f, i)]);
				}

				faces.Add(new Face { Points = pts, Normal = m.FaceNormal(f), Colour = colours[f], Group = g.OfFace[f] });
			}

			Stitch(faces);
			PrismWriter held = new PrismWriter();
			foreach (Face face in faces)
			{
				int k = face.Group == 0 ? 0 : face.Group % 4095 + 1;
				Vector3 shift = new Vector3(k % 16, k / 16 % 16, k / 256 % 16) * 0.00015f;
				for (int i = 0; i < face.Points.Count; i++)
				{
					face.Points[i] += shift;
				}

				Write(held, face.Points, face.Normal, face.Colour, false);
			}

			held.CloseHoles(1e-4f);
			MeshData closed = held.Finish(null);
			Color[] closedColours = closed.FaceAttrs.Get("color").Colors();
			PrismWriter again = new PrismWriter();
			List<Vector3> corners = new List<Vector3>();
			for (int f = 0; f < closed.FaceCount; f++)
			{
				corners.Clear();
				for (int i = 0; i < closed.FaceSize[f]; i++)
				{
					corners.Add(closed.Positions[closed.Corner(f, i)]);
				}

				Write(again, corners, closed.FaceNormal(f), closedColours[f], false);
			}

			return again.Finish(null);
		}

		/// Inserts into each face's edges the corners of the group's other faces that lie along them
		private static void Stitch(List<Face> faces)
		{
			const float Along = 2e-5f;
			Dictionary<int, List<Face>> byGroup = new Dictionary<int, List<Face>>();
			foreach (Face face in faces)
			{
				if (!byGroup.TryGetValue(face.Group, out List<Face> list))
				{
					byGroup[face.Group] = list = new List<Face>();
				}

				list.Add(face);
			}

			foreach (List<Face> list in byGroup.Values)
			{
				Dictionary<(long, long, long), Vector3> unique = new Dictionary<(long, long, long), Vector3>();
				foreach (Face face in list)
				{
					foreach (Vector3 p in face.Points)
					{
						unique[((long)Mathf.Round(p.x * 1e4f), (long)Mathf.Round(p.y * 1e4f), (long)Mathf.Round(p.z * 1e4f))] = p;
					}
				}

				Vector3[] sorted = new Vector3[unique.Count];
				unique.Values.CopyTo(sorted, 0);
				System.Array.Sort(sorted, (a, b) => a.x.CompareTo(b.x));
				float[] xs = new float[sorted.Length];
				for (int i = 0; i < xs.Length; i++)
				{
					xs[i] = sorted[i].x;
				}

				foreach (Face face in list)
				{
					List<Vector3> result = new List<Vector3>(face.Points.Count);
					bool changed = false;
					int n = face.Points.Count;
					for (int e = 0; e < n; e++)
					{
						Vector3 p = face.Points[e], q = face.Points[(e + 1) % n];
						Vector3 edge = q - p;
						float length2 = edge.sqrMagnitude, length = Mathf.Sqrt(length2);
						List<(float t, Vector3 at)> hits = null;
						if (length2 > 1e-8f)
						{
							float lo = Mathf.Min(p.x, q.x) - Along, hi = Mathf.Max(p.x, q.x) + Along;
							int start = System.Array.BinarySearch(xs, lo);
							if (start < 0)
							{
								start = ~start;
							}

							while (start > 0 && xs[start - 1] >= lo)
							{
								start--;
							}

							for (int i = start; i < xs.Length && xs[i] <= hi; i++)
							{
								Vector3 v = sorted[i];
								float t = Vector3.Dot(v - p, edge) / length2;
								if (t * length < 2e-4f || (1 - t) * length < 2e-4f || t < 0 || t > 1)
								{
									continue;
								}

								if ((p + edge * t - v).sqrMagnitude <= Along * Along)
								{
									hits ??= new List<(float, Vector3)>();
									hits.Add((t, v));
								}
							}
						}

						result.Add(p);
						if (hits != null)
						{
							changed = true;
							hits.Sort((a, b) => a.t.CompareTo(b.t));
							foreach ((float t, Vector3 at) in hits)
							{
								result.Add(at);
							}
						}
					}

					if (changed)
					{
						face.Points = result;
					}
				}
			}
		}

		/// A flat plate with thickness (Majeric, 2026-11-20: "not have any planes"): the polygon through the points as its face, facing
		/// the way given, a copy thickness behind it as its underside and the sides between, one closed solid. For panels, panes and
		/// canopies that were a sheet
		public static void Slab(PrismWriter w, IList<Vector3> points, Vector3 facing, float thickness, Color face, Color under)
		{
			Vector3 back = -facing.normalized * thickness;
			Vector3 centre = Vector3.zero;
			foreach (Vector3 p in points)
			{
				centre += p;
			}

			centre /= points.Count;
			List<Vector3> low = new List<Vector3>(points.Count);
			for (int i = points.Count - 1; i >= 0; i--)
			{
				low.Add(points[i] + back);
			}

			Begin(w);
			Poly(w, points, facing, face);
			Poly(w, low, -facing, under);
			for (int k = 0; k < points.Count; k++)
			{
				Vector3 a = points[k], b = points[(k + 1) % points.Count];
				Vector3 side = Vector3.Cross(b - a, facing);
				if (Vector3.Dot(side, (a + b) / 2 - centre) < 0)
				{
					side = -side;
				}

				Poly(w, new[] { a, b, b + back, a + back }, side, under);
			}

			End(w);
		}

		/// A polygon through the points facing the way given; an ordinary convex one is passed on whole
		public static void Poly(PrismWriter w, IList<Vector3> points, Vector3 facing, Color colour, bool mark = false)
		{
			Groups g = States.GetOrCreateValue(w);
			g.Sync(w.Mesh.FaceCount);
			Write(w, points, facing, colour, mark);
			g.Sync(w.Mesh.FaceCount);
		}

		private static void Write(PrismWriter w, IList<Vector3> points, Vector3 facing, Color colour, bool mark)
		{
			List<Vector3> pts = new List<Vector3>(points.Count);
			foreach (Vector3 p in points)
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

			if (pts.Count == 3)
			{
				w.Polygon(pts, facing, colour, mark);
				return;
			}

			Vector3 normal = Vector3.zero;
			for (int i = 0; i < pts.Count; i++)
			{
				normal += Vector3.Cross(pts[i], pts[(i + 1) % pts.Count]);
			}

			if (normal.sqrMagnitude < 1e-12f)
			{
				return;
			}

			normal.Normalize();
			float d = Vector3.Dot(pts[0], normal);
			bool flat = true;
			foreach (Vector3 p in pts)
			{
				if (Mathf.Abs(Vector3.Dot(p, normal) - d) > 1e-3f)
				{
					flat = false;
				}
			}

			if (!flat)
			{
				w.Polygon(pts, facing, colour, mark);
				return;
			}

			Vector3 u = Vector3.Cross(normal, Mathf.Abs(normal.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
			Vector3 v = Vector3.Cross(normal, u);
			int n = pts.Count;
			Vector2[] q = new Vector2[n];
			for (int i = 0; i < n; i++)
			{
				q[i] = new Vector2(Vector3.Dot(pts[i], u), Vector3.Dot(pts[i], v));
			}

			// Whole when every corner turns the same way by some margin and none is straight; otherwise cut into ears
			bool plain = true;
			for (int i = 0; i < n && plain; i++)
			{
				if (Cross(q[(i + n - 1) % n], q[i], q[(i + 1) % n]) <= Eps)
				{
					plain = false;
				}
			}

			if (plain)
			{
				w.Polygon(pts, facing, colour, mark);
				return;
			}

			List<int> idx = new List<int>(n);
			for (int i = 0; i < n; i++)
			{
				idx.Add(i);
			}

			while (idx.Count > 3)
			{
				bool cut = false;
				for (int k = 0; k < idx.Count && !cut; k++)
				{
					int a = idx[(k + idx.Count - 1) % idx.Count], b = idx[k], c = idx[(k + 1) % idx.Count];
					if (Cross(q[a], q[b], q[c]) <= Eps)
					{
						continue;
					}

					bool ear = true;
					foreach (int o in idx)
					{
						if (o == a || o == b || o == c)
						{
							continue;
						}

						if (Cross(q[a], q[b], q[o]) >= -Eps && Cross(q[b], q[c], q[o]) >= -Eps && Cross(q[c], q[a], q[o]) >= -Eps)
						{
							ear = false;
							break;
						}
					}

					if (ear)
					{
						w.Polygon(new[] { pts[a], pts[b], pts[c] }, facing, colour, mark);
						idx.RemoveAt(k);
						cut = true;
					}
				}

				if (!cut)
				{
					// No clean ear (a pinched outline): drop the flattest corner and go on
					int flattest = 0;
					float least = float.MaxValue;
					for (int k = 0; k < idx.Count; k++)
					{
						float area = Mathf.Abs(Cross(q[idx[(k + idx.Count - 1) % idx.Count]], q[idx[k]], q[idx[(k + 1) % idx.Count]]));
						if (area < least)
						{
							least = area;
							flattest = k;
						}
					}

					idx.RemoveAt(flattest);
				}
			}

			if (idx.Count == 3 && Cross(q[idx[0]], q[idx[1]], q[idx[2]]) > Eps)
			{
				w.Polygon(new[] { pts[idx[0]], pts[idx[1]], pts[idx[2]] }, facing, colour, mark);
			}
		}

		/// Twice the signed area of a, b, c: positive when they turn anticlockwise in the plan's own axes
		private static float Cross(Vector2 a, Vector2 b, Vector2 c) => (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
	}
}
