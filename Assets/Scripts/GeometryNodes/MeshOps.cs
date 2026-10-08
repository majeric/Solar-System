using System;
using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	/// The mesh algorithms behind the nodes, kept apart so they can be tested and reused from code
	public static class MeshOps
	{
		/// The list a Point-domain field applies to: the mesh's points first, else the point cloud's, else the curves'
		public static List<Vector3> PointList(Geometry g)
		{
			if (g.Mesh != null && g.Mesh.PointCount > 0)
			{
				return g.Mesh.Positions;
			}

			if (g.Points != null && g.Points.Count > 0)
			{
				return g.Points.Positions;
			}

			if (g.Curves != null && g.Curves.PointCount > 0)
			{
				return g.Curves.Positions;
			}

			return null;
		}

		/// A field reading a named attribute of the context's domain (zeros when it's missing)
		public static Field AttributeField(string name, ValueKind kind)
		{
			switch (kind)
			{
				case ValueKind.Int: return Field.Of(c => Read(c, name)?.Ints() ?? new int[c.Count]);
				case ValueKind.Bool: return Field.Of(c => Read(c, name)?.Bools() ?? new bool[c.Count]);
				case ValueKind.Vector: return Field.Of(c => Read(c, name)?.Vectors() ?? new Vector3[c.Count]);
				case ValueKind.Color: return Field.Of(c => Read(c, name)?.Colors() ?? Attribute.Blank(ValueKind.Color, c.Count).Colors());
				default: return Field.Of(c => Read(c, name)?.Floats() ?? new float[c.Count]);
			}
		}

		private static Attribute Read(FieldContext c, string name)
		{
			AttributeSet set = c.Geometry?.Attributes(c.Domain);
			Attribute a = set?.Get(name);
			if (a != null && a.Count == c.Count)
			{
				return a;
			}

			// A point attribute read on faces or corners: take it through the corners' points
			if (c.Geometry?.Mesh != null && (c.Domain == Domain.Face || c.Domain == Domain.Corner))
			{
				Attribute pa = c.Geometry.Mesh.PointAttrs.Get(name);
				if (pa != null)
				{
					return Interpolate(c.Geometry.Mesh, pa, c.Domain);
				}
			}

			// A face attribute read on points, Blender's way: numbers averaged over the faces round each point, a
			// selection (Cylinder's Top) true where any of them is
			if (c.Geometry?.Mesh != null && c.Domain == Domain.Point && c.Geometry.Mesh.PointCount == c.Count)
			{
				Attribute fa = c.Geometry.Mesh.FaceAttrs.Get(name);
				if (fa != null && fa.Count == c.Geometry.Mesh.FaceCount)
				{
					return FacesToPoints(c.Geometry.Mesh, fa);
				}
			}

			return null;
		}

		/// A face attribute onto points: averaged over each point's faces, or for bools true if any face is
		public static Attribute FacesToPoints(MeshData m, Attribute fa)
		{
			Attribute r = Attribute.Blank(fa.Kind, m.PointCount);
			int[] count = new int[m.PointCount];
			if (fa.Kind == ValueKind.Bool)
			{
				bool[] b = fa.Bools();
				bool[] o = (bool[])r.Data;
				for (int f = 0; f < m.FaceCount; f++)
				{
					if (b[f])
					{
						for (int i = 0; i < m.FaceSize[f]; i++)
						{
							o[m.Corner(f, i)] = true;
						}
					}
				}

				return r;
			}

			Vector3[] vectors = fa.Kind == ValueKind.Vector ? fa.Vectors() : null;
			Color[] colors = fa.Kind == ValueKind.Color ? fa.Colors() : null;
			float[] floats = vectors == null && colors == null ? fa.Floats() : null;
			Vector3[] sv = new Vector3[m.PointCount];
			Color[] sc = new Color[m.PointCount];
			float[] sf = new float[m.PointCount];
			for (int f = 0; f < m.FaceCount; f++)
			{
				for (int i = 0; i < m.FaceSize[f]; i++)
			{
				int p = m.Corner(f, i);
				count[p]++;
				if (vectors != null)
				{
					sv[p] += vectors[f];
				}
				else if (colors != null)
				{
					sc[p] += colors[f];
				}
				else
				{
					sf[p] += floats[f];
				}
			}
			}

			for (int p = 0; p < m.PointCount; p++)
			{
				int n = Mathf.Max(1, count[p]);
				if (vectors != null)
				{
					((Vector3[])r.Data)[p] = sv[p] / n;
				}
				else if (colors != null)
				{
					((Color[])r.Data)[p] = sc[p] / n;
				}
				else
				{
					r.Data.SetValue(Conv.To(fa.Kind, sf[p] / n), p);
				}
			}

			return r;
		}

		/// A point attribute averaged onto faces, or copied onto corners
		public static Attribute Interpolate(MeshData m, Attribute pa, Domain to)
		{
			if (to == Domain.Corner)
			{
				Attribute a = Attribute.Blank(pa.Kind, m.CornerCount);
				for (int c = 0; c < m.CornerCount; c++)
				{
					a.Data.SetValue(pa.Data.GetValue(m.Corners[c]), c);
				}

				return a;
			}

			float[] floats = pa.Kind != ValueKind.Vector && pa.Kind != ValueKind.Color ? pa.Floats() : null;
			Vector3[] vectors = pa.Kind == ValueKind.Vector ? pa.Vectors() : null;
			Color[] colors = pa.Kind == ValueKind.Color ? pa.Colors() : null;
			Attribute r = Attribute.Blank(pa.Kind, m.FaceCount);
			for (int f = 0; f < m.FaceCount; f++)
			{
				int n = m.FaceSize[f];
				if (vectors != null)
				{
					Vector3 s = Vector3.zero;
					for (int i = 0; i < n; i++)
					{
						s += vectors[m.Corner(f, i)];
					}

					((Vector3[])r.Data)[f] = s / Mathf.Max(1, n);
				}
				else if (colors != null)
				{
					Color s = Color.clear;
					for (int i = 0; i < n; i++)
					{
						s += colors[m.Corner(f, i)];
					}

					((Color[])r.Data)[f] = s / Mathf.Max(1, n);
				}
				else
				{
					float s = 0f;
					for (int i = 0; i < n; i++)
					{
						s += floats[m.Corner(f, i)];
					}

					r.Data.SetValue(Conv.To(pa.Kind, s / Mathf.Max(1, n)), f);
				}
			}

			return r;
		}

		public static Vector3[] Normals(Geometry g, Domain domain)
		{
			MeshData m = g.Mesh;
			switch (domain)
			{
				case Domain.Point when m != null && m.PointCount > 0: return m.PointNormals();
				case Domain.Point when g.Points != null && g.Points.Count > 0:
				{
					Attribute a = g.Points.Attrs.Get("normal");
					if (a != null)
					{
						return a.Vectors();
					}

					Vector3[] r = new Vector3[g.Points.Count];
					for (int i = 0; i < r.Length; i++)
					{
						r[i] = Vector3.up;
					}

					return r;
				}
				case Domain.Point when g.Curves != null:
				{
					Vector3[] r = new Vector3[g.Curves.PointCount];
					for (int s = 0; s < g.Curves.SplineCount; s++)
					{
						Frame[] frames = CurveFrames(g.Curves, s);
						for (int i = 0; i < frames.Length; i++)
						{
							r[g.Curves.SplineStart[s] + i] = frames[i].Normal;
						}
					}

					return r;
				}
				case Domain.Face when m != null:
				{
					Vector3[] r = new Vector3[m.FaceCount];
					for (int f = 0; f < r.Length; f++)
					{
						r[f] = m.FaceNormal(f);
					}

					return r;
				}
				case Domain.Corner when m != null:
				{
					Vector3[] r = new Vector3[m.CornerCount];
					for (int f = 0; f < m.FaceCount; f++)
					{
						Vector3 n = m.FaceNormal(f);
						for (int i = 0; i < m.FaceSize[f]; i++)
						{
							r[m.FaceStart[f] + i] = n;
						}
					}

					return r;
				}
				case Domain.Instance when g.Instances != null:
				{
					Vector3[] r = new Vector3[g.Instances.Count];
					for (int i = 0; i < r.Length; i++)
					{
						r[i] = g.Instances.Transforms[i].MultiplyVector(Vector3.up).normalized;
					}

					return r;
				}
			}

			Vector3[] d = new Vector3[g.Count(domain)];
			for (int i = 0; i < d.Length; i++)
			{
				d[i] = Vector3.up;
			}

			return d;
		}

		/// Euler angles (degrees) turning +Y onto the direction, keeping the result upright-ish
		public static Vector3 EulerAligningUp(Vector3 direction)
		{
			if (direction.sqrMagnitude < 1e-12f)
			{
				return Vector3.zero;
			}

			return Quaternion.FromToRotation(Vector3.up, direction.normalized).eulerAngles;
		}

		public struct Frame
		{
			public Vector3 Position, Tangent, Normal, Binormal;
		}

		/// Parallel-transport frames along a spline: the normal starts as close to world up as it can and turns with
		/// the curve without twisting
		public static Frame[] CurveFrames(CurveData c, int spline)
		{
			int n = c.SplineSize[spline];
			Frame[] frames = new Frame[n];
			if (n == 0)
			{
				return frames;
			}

			bool cyclic = c.Cyclic[spline];
			for (int i = 0; i < n; i++)
			{
				Vector3 p = c.Point(spline, i);
				Vector3 t;
				if (n == 1)
				{
					t = Vector3.forward;
				}
				else if (cyclic)
				{
					t = c.Point(spline, (i + 1) % n) - c.Point(spline, (i + n - 1) % n);
				}
				else if (i == 0)
				{
					t = c.Point(spline, 1) - p;
				}
				else if (i == n - 1)
				{
					t = p - c.Point(spline, n - 2);
				}
				else
				{
					t = c.Point(spline, i + 1) - c.Point(spline, i - 1);
				}

				frames[i].Position = p;
				frames[i].Tangent = t.sqrMagnitude > 1e-12f ? t.normalized : (i > 0 ? frames[i - 1].Tangent : Vector3.forward);
			}

			Vector3 up = Mathf.Abs(Vector3.Dot(frames[0].Tangent, Vector3.up)) < 0.99f ? Vector3.up : Vector3.right;
			Vector3 normal = Vector3.ProjectOnPlane(up, frames[0].Tangent).normalized;
			for (int i = 0; i < n; i++)
			{
				if (i > 0)
				{
					Vector3 axis = Vector3.Cross(frames[i - 1].Tangent, frames[i].Tangent);
					if (axis.sqrMagnitude > 1e-12f)
					{
						float angle = Vector3.SignedAngle(frames[i - 1].Tangent, frames[i].Tangent, axis);
						normal = Quaternion.AngleAxis(angle, axis.normalized) * normal;
					}

					normal = Vector3.ProjectOnPlane(normal, frames[i].Tangent).normalized;
				}

				frames[i].Normal = normal;
				frames[i].Binormal = Vector3.Cross(frames[i].Tangent, normal).normalized;
			}

			return frames;
		}

		/// Extrudes the selected faces: as one region (side walls only on the region's rim) or each on its own.
		/// The offset is per face; a region averages it onto its points. Marks the new top and side faces.
		public static void ExtrudeFaces(MeshData m, bool[] selected, Vector3[] offset, bool individual, out bool[] top, out bool[] side)
		{
			List<int> topList = new List<int>();
			List<int> sideList = new List<int>();
			if (individual)
			{
				int faceCount = m.FaceCount;
				for (int f = 0; f < faceCount; f++)
				{
					if (!selected[f])
					{
						continue;
					}

					int n = m.FaceSize[f];
					int[] fresh = new int[n];
					for (int i = 0; i < n; i++)
					{
						int old = m.Corner(f, i);
						fresh[i] = m.AddPoint(m.Positions[old] + offset[f]);
						CopyPointAttrs(m, old, fresh[i]);
					}

					for (int i = 0; i < n; i++)
					{
						int a = m.Corner(f, i);
						int b = m.Corner(f, (i + 1) % n);
						int q = m.AddFace(a, b, fresh[(i + 1) % n], fresh[i]);
						CopyFaceAttrs(m, f, q);
						sideList.Add(q);
					}

					for (int i = 0; i < n; i++)
					{
						m.Corners[m.FaceStart[f] + i] = fresh[i];
					}

					topList.Add(f);
				}
			}
			else
			{
				Dictionary<(int, int), List<int>> edges = m.Edges();
				Vector3[] pointOffset = new Vector3[m.PointCount];
				int[] pointCount = new int[m.PointCount];
				for (int f = 0; f < m.FaceCount; f++)
				{
					if (!selected[f])
					{
						continue;
					}

					for (int i = 0; i < m.FaceSize[f]; i++)
					{
						int p = m.Corner(f, i);
						pointOffset[p] += offset[f];
						pointCount[p]++;
					}
				}

				int[] map = new int[m.PointCount];
				for (int p = 0; p < map.Length; p++)
				{
					map[p] = -1;
					if (pointCount[p] == 0)
					{
						continue;
					}

					map[p] = m.AddPoint(m.Positions[p] + pointOffset[p] / pointCount[p]);
					CopyPointAttrs(m, p, map[p]);
				}

				int faceCount = m.FaceCount;
				for (int f = 0; f < faceCount; f++)
				{
					if (!selected[f])
					{
						continue;
					}

					int n = m.FaceSize[f];
					for (int i = 0; i < n; i++)
					{
						int a = m.Corner(f, i);
						int b = m.Corner(f, (i + 1) % n);
						(int, int) key = a < b ? (a, b) : (b, a);
						List<int> around = edges[key];
						int selectedAround = 0;
						foreach (int g in around)
						{
							if (selected[g])
							{
								selectedAround++;
							}
						}

						if (selectedAround != 1)
						{
							continue;
						}

						int q = m.AddFace(a, b, map[b], map[a]);
						CopyFaceAttrs(m, f, q);
						sideList.Add(q);
					}
				}

				for (int f = 0; f < faceCount; f++)
				{
					if (!selected[f])
					{
						continue;
					}

					for (int i = 0; i < m.FaceSize[f]; i++)
					{
						m.Corners[m.FaceStart[f] + i] = map[m.Corner(f, i)];
					}

					topList.Add(f);
				}
			}

			top = new bool[m.FaceCount];
			side = new bool[m.FaceCount];
			foreach (int f in topList)
			{
				top[f] = true;
			}

			foreach (int f in sideList)
			{
				side[f] = true;
			}
		}

		/// Insets each selected face on its own: the face shrinks towards its centre by thickness and lifts by
		/// depth along its normal, with a ring of quads round it
		public static void InsetFaces(MeshData m, bool[] selected, float[] thickness, float[] depth, out bool[] top)
		{
			List<int> topList = new List<int>();
			int faceCount = m.FaceCount;
			for (int f = 0; f < faceCount; f++)
			{
				if (!selected[f])
				{
					continue;
				}

				int n = m.FaceSize[f];
				Vector3 centre = m.FaceCentre(f);
				Vector3 normal = m.FaceNormal(f);
				int[] inner = new int[n];
				for (int i = 0; i < n; i++)
				{
					int old = m.Corner(f, i);
					Vector3 p = m.Positions[old];
					Vector3 toCentre = centre - p;
					float d = toCentre.magnitude;
					Vector3 move = d > 1e-6f ? toCentre / d * Mathf.Min(thickness[f], d * 0.98f) : Vector3.zero;
					inner[i] = m.AddPoint(p + move + normal * depth[f]);
					CopyPointAttrs(m, old, inner[i]);
				}

				for (int i = 0; i < n; i++)
				{
					int a = m.Corner(f, i);
					int b = m.Corner(f, (i + 1) % n);
					int q = m.AddFace(a, b, inner[(i + 1) % n], inner[i]);
					CopyFaceAttrs(m, f, q);
				}

				for (int i = 0; i < n; i++)
				{
					m.Corners[m.FaceStart[f] + i] = inner[i];
				}

				topList.Add(f);
			}

			top = new bool[m.FaceCount];
			foreach (int f in topList)
			{
				top[f] = true;
			}
		}

		/// Simple subdivision: every face becomes a fan of quads round its centre, sharing edge midpoints
		public static MeshData Subdivide(MeshData m, int levels)
		{
			for (int level = 0; level < levels; level++)
			{
				MeshData r = new MeshData();
				r.Positions.AddRange(m.Positions);
				r.PointAttrs.CopyAll(m.PointAttrs);
				Dictionary<(int, int), int> mids = new Dictionary<(int, int), int>();
				for (int f = 0; f < m.FaceCount; f++)
				{
					int n = m.FaceSize[f];
					int centreIndex = r.AddPoint(m.FaceCentre(f));
					AverageAttrs(m, r, f, centreIndex);
					int[] mid = new int[n];
					for (int i = 0; i < n; i++)
					{
						int a = m.Corner(f, i);
						int b = m.Corner(f, (i + 1) % n);
						(int, int) key = a < b ? (a, b) : (b, a);
						if (!mids.TryGetValue(key, out int id))
						{
							id = r.AddPoint((m.Positions[a] + m.Positions[b]) * 0.5f);
							AverageAttrs(m, r, a, b, id);
							mids[key] = id;
						}

						mid[i] = id;
					}

					for (int i = 0; i < n; i++)
					{
						int q = r.AddFace(m.Corner(f, i), mid[i], centreIndex, mid[(i + n - 1) % n]);
						CopyFaceAttrs(m, f, r, q);
					}
				}

				m = r;
			}

			return m;
		}

		/// Welds points closer than distance (a grid of that cell size), drops faces that collapse
		public static void MergeByDistance(MeshData m, float distance, bool[] selected)
		{
			if (m.PointCount == 0)
			{
				return;
			}

			int[] rep = Representatives(m.Positions, distance, selected);
			bool[] keep = new bool[m.FaceCount];
			for (int f = 0; f < m.FaceCount; f++)
			{
				int n = m.FaceSize[f];
				int s = m.FaceStart[f];
				List<int> unique = new List<int>(n);
				for (int i = 0; i < n; i++)
				{
					int p = rep[m.Corners[s + i]];
					if (unique.Count == 0 || unique[unique.Count - 1] != p)
					{
						unique.Add(p);
					}
				}

				if (unique.Count > 1 && unique[0] == unique[unique.Count - 1])
				{
					unique.RemoveAt(unique.Count - 1);
				}

				keep[f] = unique.Count >= 3;
				// Faces keep their size; a collapsed face repeats a corner until KeepFaces drops it
				for (int i = 0; i < n; i++)
				{
					m.Corners[s + i] = unique[Mathf.Min(i, unique.Count - 1)];
				}
			}

			MeshData merged = m.KeepFaces(keep);
			Replace(m, merged);
		}

		public static void MergeByDistance(PointCloud p, float distance, bool[] selected)
		{
			if (p.Count == 0)
			{
				return;
			}

			int[] rep = Representatives(p.Positions, distance, selected);
			List<int> keep = new List<int>();
			for (int i = 0; i < p.Count; i++)
			{
				if (rep[i] == i)
				{
					keep.Add(i);
				}
			}

			List<Vector3> positions = new List<Vector3>();
			foreach (int i in keep)
			{
				positions.Add(p.Positions[i]);
			}

			AttributeSet attrs = new AttributeSet();
			attrs.CopyFrom(p.Attrs, keep);
			p.Positions.Clear();
			p.Positions.AddRange(positions);
			p.Attrs.CopyAll(attrs);
		}

		/// For each point, the lowest index of a point within distance (itself when alone or unselected)
		private static int[] Representatives(List<Vector3> positions, float distance, bool[] selected)
		{
			int[] rep = new int[positions.Count];
			float cell = Mathf.Max(distance, 1e-6f);
			Dictionary<(int, int, int), List<int>> grid = new Dictionary<(int, int, int), List<int>>();
			float d2 = distance * distance;
			for (int i = 0; i < positions.Count; i++)
			{
				rep[i] = i;
				if (selected != null && !selected[i])
				{
					continue;
				}

				Vector3 p = positions[i];
				int cx = Mathf.FloorToInt(p.x / cell);
				int cy = Mathf.FloorToInt(p.y / cell);
				int cz = Mathf.FloorToInt(p.z / cell);
				int found = -1;
				for (int x = -1; x <= 1 && found < 0; x++)
				{
					for (int y = -1; y <= 1 && found < 0; y++)
				{
					for (int z = -1; z <= 1 && found < 0; z++)
				{
					if (!grid.TryGetValue((cx + x, cy + y, cz + z), out List<int> list))
					{
						continue;
					}

					foreach (int j in list)
					{
						if ((positions[j] - p).sqrMagnitude <= d2)
						{
							found = j;
							break;
						}
					}
				}
				}
				}

				if (found >= 0)
				{
					rep[i] = found;
					continue;
				}

				if (!grid.TryGetValue((cx, cy, cz), out List<int> mine))
				{
					grid[(cx, cy, cz)] = mine = new List<int>();
				}

				mine.Add(i);
			}

			return rep;
		}

		public static void Replace(MeshData target, MeshData source)
		{
			target.Positions.Clear();
			target.Corners.Clear();
			target.FaceStart.Clear();
			target.FaceSize.Clear();
			target.PointAttrs.CopyFrom(source.PointAttrs, Array.Empty<int>());
			target.FaceAttrs.CopyFrom(source.FaceAttrs, Array.Empty<int>());
			target.CornerAttrs.CopyFrom(source.CornerAttrs, Array.Empty<int>());
			target.Append(source);
		}

		/// Every face split into a fan of triangles from its first corner
		public static MeshData Triangulate(MeshData m)
		{
			MeshData r = new MeshData();
			r.Positions.AddRange(m.Positions);
			r.PointAttrs.CopyAll(m.PointAttrs);
			for (int f = 0; f < m.FaceCount; f++)
			{
				int n = m.FaceSize[f];
				for (int i = 1; i + 1 < n; i++)
				{
					int t = r.AddFace(m.Corner(f, 0), m.Corner(f, i), m.Corner(f, i + 1));
					CopyFaceAttrs(m, f, r, t);
				}
			}

			return r;
		}

		/// Scatters points over the faces: random by density (per face, expected density x area), or Poisson-disc
		/// with a minimum distance. Returns the point cloud with normal and rotation attributes.
		public static PointCloud DistributeOnFaces(MeshData m, bool[] selected, float[] density, float distanceMin, float densityFactor, int seed, bool poisson)
		{
			PointCloud cloud = new PointCloud();
			List<Vector3> normals = new List<Vector3>();
			List<int> faceIndex = new List<int>();
			GeoRandom.Stream stream = new GeoRandom.Stream(seed);
			for (int f = 0; f < m.FaceCount; f++)
			{
				if (!selected[f] || density[f] <= 0)
				{
					continue;
				}

				float area = m.FaceArea(f);
				float expected = density[f] * area;
				int count = Mathf.FloorToInt(expected);
				if (stream.Value() < expected - count)
				{
					count++;
				}

				if (count == 0)
				{
					continue;
				}

				Vector3 normal = m.FaceNormal(f);
				int n = m.FaceSize[f];
				// Triangle fan areas, to pick where in the polygon a point lands
				float[] areas = new float[n - 2];
				float total = 0f;
				Vector3 p0 = m.Positions[m.Corner(f, 0)];
				for (int i = 0; i < areas.Length; i++)
				{
					areas[i] = Vector3.Cross(m.Positions[m.Corner(f, i + 1)] - p0, m.Positions[m.Corner(f, i + 2)] - p0).magnitude;
					total += areas[i];
				}

				for (int k = 0; k < count; k++)
				{
					float pick = stream.Value() * total;
					int t = 0;
					while (t < areas.Length - 1 && pick > areas[t])
					{
						pick -= areas[t];
						t++;
					}

					Vector3 a = p0;
					Vector3 b = m.Positions[m.Corner(f, t + 1)];
					Vector3 c = m.Positions[m.Corner(f, t + 2)];
					float u = stream.Value();
					float v = stream.Value();
					if (u + v > 1)
					{
						u = 1 - u;
						v = 1 - v;
					}

					cloud.Add(a + (b - a) * u + (c - a) * v);
					normals.Add(normal);
					faceIndex.Add(f);
				}
			}

			// Poisson: thinned to Distance Min apart, and by Density Factor, which applies with no distance too (as
			// Blender's does: it once only scaled while thinning by distance)
			if (poisson && (distanceMin > 0 || densityFactor < 1))
			{
				List<int> keepIndex = new List<int>();
				int[] rep = distanceMin > 0 ? Representatives(cloud.Positions, distanceMin, null) : null;
				for (int i = 0; i < cloud.Count; i++)
				{
					if ((rep == null || rep[i] == i) && stream.Value() <= densityFactor)
					{
						keepIndex.Add(i);
					}
				}

				PointCloud kept = new PointCloud();
				List<Vector3> keptNormals = new List<Vector3>();
				List<int> keptFaces = new List<int>();
				foreach (int i in keepIndex)
				{
					kept.Add(cloud.Positions[i]);
					keptNormals.Add(normals[i]);
					keptFaces.Add(faceIndex[i]);
				}

				cloud = kept;
				normals = keptNormals;
				faceIndex = keptFaces;
			}

			Vector3[] rotations = new Vector3[cloud.Count];
			for (int i = 0; i < rotations.Length; i++)
			{
				rotations[i] = EulerAligningUp(normals[i]);
			}

			cloud.Attrs.Set("normal", normals.ToArray());
			cloud.Attrs.Set("rotation", rotations);
			cloud.Attrs.Set("face_index", faceIndex.ToArray());
			// Carry the faces' attributes (colour, material) to the points on them
			foreach (string name in m.FaceAttrs.Names)
			{
				Attribute fa = m.FaceAttrs.Get(name);
				Attribute pa = Attribute.Blank(fa.Kind, cloud.Count);
				for (int i = 0; i < cloud.Count; i++)
				{
					pa.Data.SetValue(fa.Data.GetValue(faceIndex[i]), i);
				}

				cloud.Attrs.Set(name, pa);
			}

			return cloud;
		}

		public static void CopyPointAttrs(MeshData m, int from, int to)
		{
			foreach (string name in m.PointAttrs.Names)
			{
				Attribute a = m.PointAttrs.Get(name);
				a.Data.SetValue(a.Data.GetValue(from), to);
			}
		}

		public static void CopyFaceAttrs(MeshData m, int from, int to) => CopyFaceAttrs(m, from, m, to);

		public static void CopyFaceAttrs(MeshData from, int f, MeshData to, int t)
		{
			foreach (string name in from.FaceAttrs.Names)
			{
				Attribute a = from.FaceAttrs.Get(name);
				Attribute b = to.FaceAttrs.Get(name);
				if (b == null)
				{
					to.FaceAttrs.Set(name, Attribute.Blank(a.Kind, to.FaceCount));
					b = to.FaceAttrs.Get(name);
				}

				b.Data.SetValue(a.Data.GetValue(f), t);
			}
		}

		private static void AverageAttrs(MeshData from, MeshData to, int face, int target)
		{
			int n = from.FaceSize[face];
			int[] ids = new int[n];
			for (int i = 0; i < n; i++)
			{
				ids[i] = from.Corner(face, i);
			}

			AverageAttrs(from, to, ids, target);
		}

		private static void AverageAttrs(MeshData from, MeshData to, int a, int b, int target) => AverageAttrs(from, to, new[] { a, b }, target);

		private static void AverageAttrs(MeshData from, MeshData to, int[] ids, int target)
		{
			foreach (string name in from.PointAttrs.Names)
			{
				Attribute a = from.PointAttrs.Get(name);
				Attribute b = to.PointAttrs.Get(name);
				if (b == null)
				{
					continue;
				}

				object value;
				switch (a.Kind)
				{
					case ValueKind.Vector:
					{
						Vector3 s = Vector3.zero;
						foreach (int i in ids)
						{
							s += ((Vector3[])a.Data)[i];
						}

						value = s / ids.Length;
						break;
					}
					case ValueKind.Color:
					{
						Color s = Color.clear;
						foreach (int i in ids)
						{
							s += ((Color[])a.Data)[i];
						}

						value = s / ids.Length;
						break;
					}
					default:
					{
						float s = 0f;
						foreach (int i in ids)
						{
							s += Conv.ToFloat(a.Data.GetValue(i));
						}

						value = Conv.To(a.Kind, s / ids.Length);
						break;
					}
				}

				b.Data.SetValue(value, target);
			}
		}
	}
}
