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
			if (g.Mesh != null && g.Mesh.PointCount > 0) return g.Mesh.Positions;
			if (g.Points != null && g.Points.Count > 0) return g.Points.Positions;
			if (g.Curves != null && g.Curves.PointCount > 0) return g.Curves.Positions;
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
			var set = c.Geometry?.Attributes(c.Domain);
			var a = set?.Get(name);
			if (a != null && a.Count == c.Count) return a;
			// A point attribute read on faces or corners: take it through the corners' points
			if (c.Geometry?.Mesh != null && (c.Domain == Domain.Face || c.Domain == Domain.Corner))
			{
				var pa = c.Geometry.Mesh.PointAttrs.Get(name);
				if (pa != null) return Interpolate(c.Geometry.Mesh, pa, c.Domain);
			}

			// A face attribute read on points, Blender's way: numbers averaged over the faces round each point, a
			// selection (Cylinder's Top) true where any of them is
			if (c.Geometry?.Mesh != null && c.Domain == Domain.Point && c.Geometry.Mesh.PointCount == c.Count)
			{
				var fa = c.Geometry.Mesh.FaceAttrs.Get(name);
				if (fa != null && fa.Count == c.Geometry.Mesh.FaceCount) return FacesToPoints(c.Geometry.Mesh, fa);
			}

			return null;
		}

		/// A face attribute onto points: averaged over each point's faces, or for bools true if any face is
		public static Attribute FacesToPoints(MeshData m, Attribute fa)
		{
			var r = Attribute.Blank(fa.Kind, m.PointCount);
			var count = new int[m.PointCount];
			if (fa.Kind == ValueKind.Bool)
			{
				var b = fa.Bools();
				var o = (bool[])r.Data;
				for (var f = 0; f < m.FaceCount; f++)
					if (b[f])
						for (var i = 0; i < m.FaceSize[f]; i++) o[m.Corner(f, i)] = true;
				return r;
			}

			var vectors = fa.Kind == ValueKind.Vector ? fa.Vectors() : null;
			var colors = fa.Kind == ValueKind.Color ? fa.Colors() : null;
			var floats = vectors == null && colors == null ? fa.Floats() : null;
			var sv = new Vector3[m.PointCount];
			var sc = new Color[m.PointCount];
			var sf = new float[m.PointCount];
			for (var f = 0; f < m.FaceCount; f++)
			for (var i = 0; i < m.FaceSize[f]; i++)
			{
				var p = m.Corner(f, i);
				count[p]++;
				if (vectors != null) sv[p] += vectors[f];
				else if (colors != null) sc[p] += colors[f];
				else sf[p] += floats[f];
			}

			for (var p = 0; p < m.PointCount; p++)
			{
				var n = Mathf.Max(1, count[p]);
				if (vectors != null) ((Vector3[])r.Data)[p] = sv[p] / n;
				else if (colors != null) ((Color[])r.Data)[p] = sc[p] / n;
				else r.Data.SetValue(Conv.To(fa.Kind, sf[p] / n), p);
			}

			return r;
		}

		/// A point attribute averaged onto faces, or copied onto corners
		public static Attribute Interpolate(MeshData m, Attribute pa, Domain to)
		{
			if (to == Domain.Corner)
			{
				var a = Attribute.Blank(pa.Kind, m.CornerCount);
				for (var c = 0; c < m.CornerCount; c++) a.Data.SetValue(pa.Data.GetValue(m.Corners[c]), c);
				return a;
			}

			var floats = pa.Kind != ValueKind.Vector && pa.Kind != ValueKind.Color ? pa.Floats() : null;
			var vectors = pa.Kind == ValueKind.Vector ? pa.Vectors() : null;
			var colors = pa.Kind == ValueKind.Color ? pa.Colors() : null;
			var r = Attribute.Blank(pa.Kind, m.FaceCount);
			for (var f = 0; f < m.FaceCount; f++)
			{
				var n = m.FaceSize[f];
				if (vectors != null)
				{
					var s = Vector3.zero;
					for (var i = 0; i < n; i++) s += vectors[m.Corner(f, i)];
					((Vector3[])r.Data)[f] = s / Mathf.Max(1, n);
				}
				else if (colors != null)
				{
					var s = Color.clear;
					for (var i = 0; i < n; i++) s += colors[m.Corner(f, i)];
					((Color[])r.Data)[f] = s / Mathf.Max(1, n);
				}
				else
				{
					var s = 0f;
					for (var i = 0; i < n; i++) s += floats[m.Corner(f, i)];
					r.Data.SetValue(Conv.To(pa.Kind, s / Mathf.Max(1, n)), f);
				}
			}

			return r;
		}

		public static Vector3[] Normals(Geometry g, Domain domain)
		{
			var m = g.Mesh;
			switch (domain)
			{
				case Domain.Point when m != null && m.PointCount > 0: return m.PointNormals();
				case Domain.Point when g.Points != null && g.Points.Count > 0:
				{
					var a = g.Points.Attrs.Get("normal");
					if (a != null) return a.Vectors();
					var r = new Vector3[g.Points.Count];
					for (var i = 0; i < r.Length; i++) r[i] = Vector3.up;
					return r;
				}
				case Domain.Point when g.Curves != null:
				{
					var r = new Vector3[g.Curves.PointCount];
					for (var s = 0; s < g.Curves.SplineCount; s++)
					{
						var frames = CurveFrames(g.Curves, s);
						for (var i = 0; i < frames.Length; i++) r[g.Curves.SplineStart[s] + i] = frames[i].Normal;
					}

					return r;
				}
				case Domain.Face when m != null:
				{
					var r = new Vector3[m.FaceCount];
					for (var f = 0; f < r.Length; f++) r[f] = m.FaceNormal(f);
					return r;
				}
				case Domain.Corner when m != null:
				{
					var r = new Vector3[m.CornerCount];
					for (var f = 0; f < m.FaceCount; f++)
					{
						var n = m.FaceNormal(f);
						for (var i = 0; i < m.FaceSize[f]; i++) r[m.FaceStart[f] + i] = n;
					}

					return r;
				}
				case Domain.Instance when g.Instances != null:
				{
					var r = new Vector3[g.Instances.Count];
					for (var i = 0; i < r.Length; i++) r[i] = g.Instances.Transforms[i].MultiplyVector(Vector3.up).normalized;
					return r;
				}
			}

			var d = new Vector3[g.Count(domain)];
			for (var i = 0; i < d.Length; i++) d[i] = Vector3.up;
			return d;
		}

		/// Euler angles (degrees) turning +Y onto the direction, keeping the result upright-ish
		public static Vector3 EulerAligningUp(Vector3 direction)
		{
			if (direction.sqrMagnitude < 1e-12f) return Vector3.zero;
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
			var n = c.SplineSize[spline];
			var frames = new Frame[n];
			if (n == 0) return frames;
			var cyclic = c.Cyclic[spline];
			for (var i = 0; i < n; i++)
			{
				var p = c.Point(spline, i);
				Vector3 t;
				if (n == 1) t = Vector3.forward;
				else if (cyclic) t = c.Point(spline, (i + 1) % n) - c.Point(spline, (i + n - 1) % n);
				else if (i == 0) t = c.Point(spline, 1) - p;
				else if (i == n - 1) t = p - c.Point(spline, n - 2);
				else t = c.Point(spline, i + 1) - c.Point(spline, i - 1);
				frames[i].Position = p;
				frames[i].Tangent = t.sqrMagnitude > 1e-12f ? t.normalized : (i > 0 ? frames[i - 1].Tangent : Vector3.forward);
			}

			var up = Mathf.Abs(Vector3.Dot(frames[0].Tangent, Vector3.up)) < 0.99f ? Vector3.up : Vector3.right;
			var normal = Vector3.ProjectOnPlane(up, frames[0].Tangent).normalized;
			for (var i = 0; i < n; i++)
			{
				if (i > 0)
				{
					var axis = Vector3.Cross(frames[i - 1].Tangent, frames[i].Tangent);
					if (axis.sqrMagnitude > 1e-12f)
					{
						var angle = Vector3.SignedAngle(frames[i - 1].Tangent, frames[i].Tangent, axis);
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
			var topList = new List<int>();
			var sideList = new List<int>();
			if (individual)
			{
				var faceCount = m.FaceCount;
				for (var f = 0; f < faceCount; f++)
				{
					if (!selected[f]) continue;
					var n = m.FaceSize[f];
					var fresh = new int[n];
					for (var i = 0; i < n; i++)
					{
						var old = m.Corner(f, i);
						fresh[i] = m.AddPoint(m.Positions[old] + offset[f]);
						CopyPointAttrs(m, old, fresh[i]);
					}

					for (var i = 0; i < n; i++)
					{
						var a = m.Corner(f, i);
						var b = m.Corner(f, (i + 1) % n);
						var q = m.AddFace(a, b, fresh[(i + 1) % n], fresh[i]);
						CopyFaceAttrs(m, f, q);
						sideList.Add(q);
					}

					for (var i = 0; i < n; i++) m.Corners[m.FaceStart[f] + i] = fresh[i];
					topList.Add(f);
				}
			}
			else
			{
				var edges = m.Edges();
				var pointOffset = new Vector3[m.PointCount];
				var pointCount = new int[m.PointCount];
				for (var f = 0; f < m.FaceCount; f++)
				{
					if (!selected[f]) continue;
					for (var i = 0; i < m.FaceSize[f]; i++)
					{
						var p = m.Corner(f, i);
						pointOffset[p] += offset[f];
						pointCount[p]++;
					}
				}

				var map = new int[m.PointCount];
				for (var p = 0; p < map.Length; p++)
				{
					map[p] = -1;
					if (pointCount[p] == 0) continue;
					map[p] = m.AddPoint(m.Positions[p] + pointOffset[p] / pointCount[p]);
					CopyPointAttrs(m, p, map[p]);
				}

				var faceCount = m.FaceCount;
				for (var f = 0; f < faceCount; f++)
				{
					if (!selected[f]) continue;
					var n = m.FaceSize[f];
					for (var i = 0; i < n; i++)
					{
						var a = m.Corner(f, i);
						var b = m.Corner(f, (i + 1) % n);
						var key = a < b ? (a, b) : (b, a);
						var around = edges[key];
						var selectedAround = 0;
						foreach (var g in around) if (selected[g]) selectedAround++;
						if (selectedAround != 1) continue;
						var q = m.AddFace(a, b, map[b], map[a]);
						CopyFaceAttrs(m, f, q);
						sideList.Add(q);
					}
				}

				for (var f = 0; f < faceCount; f++)
				{
					if (!selected[f]) continue;
					for (var i = 0; i < m.FaceSize[f]; i++) m.Corners[m.FaceStart[f] + i] = map[m.Corner(f, i)];
					topList.Add(f);
				}
			}

			top = new bool[m.FaceCount];
			side = new bool[m.FaceCount];
			foreach (var f in topList) top[f] = true;
			foreach (var f in sideList) side[f] = true;
		}

		/// Insets each selected face on its own: the face shrinks towards its centre by thickness and lifts by
		/// depth along its normal, with a ring of quads round it
		public static void InsetFaces(MeshData m, bool[] selected, float[] thickness, float[] depth, out bool[] top)
		{
			var topList = new List<int>();
			var faceCount = m.FaceCount;
			for (var f = 0; f < faceCount; f++)
			{
				if (!selected[f]) continue;
				var n = m.FaceSize[f];
				var centre = m.FaceCentre(f);
				var normal = m.FaceNormal(f);
				var inner = new int[n];
				for (var i = 0; i < n; i++)
				{
					var old = m.Corner(f, i);
					var p = m.Positions[old];
					var toCentre = centre - p;
					var d = toCentre.magnitude;
					var move = d > 1e-6f ? toCentre / d * Mathf.Min(thickness[f], d * 0.98f) : Vector3.zero;
					inner[i] = m.AddPoint(p + move + normal * depth[f]);
					CopyPointAttrs(m, old, inner[i]);
				}

				for (var i = 0; i < n; i++)
				{
					var a = m.Corner(f, i);
					var b = m.Corner(f, (i + 1) % n);
					var q = m.AddFace(a, b, inner[(i + 1) % n], inner[i]);
					CopyFaceAttrs(m, f, q);
				}

				for (var i = 0; i < n; i++) m.Corners[m.FaceStart[f] + i] = inner[i];
				topList.Add(f);
			}

			top = new bool[m.FaceCount];
			foreach (var f in topList) top[f] = true;
		}

		/// Simple subdivision: every face becomes a fan of quads round its centre, sharing edge midpoints
		public static MeshData Subdivide(MeshData m, int levels)
		{
			for (var level = 0; level < levels; level++)
			{
				var r = new MeshData();
				r.Positions.AddRange(m.Positions);
				r.PointAttrs.CopyAll(m.PointAttrs);
				var mids = new Dictionary<(int, int), int>();
				for (var f = 0; f < m.FaceCount; f++)
				{
					var n = m.FaceSize[f];
					var centreIndex = r.AddPoint(m.FaceCentre(f));
					AverageAttrs(m, r, f, centreIndex);
					var mid = new int[n];
					for (var i = 0; i < n; i++)
					{
						var a = m.Corner(f, i);
						var b = m.Corner(f, (i + 1) % n);
						var key = a < b ? (a, b) : (b, a);
						if (!mids.TryGetValue(key, out var id))
						{
							id = r.AddPoint((m.Positions[a] + m.Positions[b]) * 0.5f);
							AverageAttrs(m, r, a, b, id);
							mids[key] = id;
						}

						mid[i] = id;
					}

					for (var i = 0; i < n; i++)
					{
						var q = r.AddFace(m.Corner(f, i), mid[i], centreIndex, mid[(i + n - 1) % n]);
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
			if (m.PointCount == 0) return;
			var rep = Representatives(m.Positions, distance, selected);
			var keep = new bool[m.FaceCount];
			for (var f = 0; f < m.FaceCount; f++)
			{
				var n = m.FaceSize[f];
				var s = m.FaceStart[f];
				var unique = new List<int>(n);
				for (var i = 0; i < n; i++)
				{
					var p = rep[m.Corners[s + i]];
					if (unique.Count == 0 || unique[unique.Count - 1] != p) unique.Add(p);
				}

				if (unique.Count > 1 && unique[0] == unique[unique.Count - 1]) unique.RemoveAt(unique.Count - 1);
				keep[f] = unique.Count >= 3;
				// Faces keep their size; a collapsed face repeats a corner until KeepFaces drops it
				for (var i = 0; i < n; i++) m.Corners[s + i] = unique[Mathf.Min(i, unique.Count - 1)];
			}

			var merged = m.KeepFaces(keep);
			Replace(m, merged);
		}

		public static void MergeByDistance(PointCloud p, float distance, bool[] selected)
		{
			if (p.Count == 0) return;
			var rep = Representatives(p.Positions, distance, selected);
			var keep = new List<int>();
			for (var i = 0; i < p.Count; i++) if (rep[i] == i) keep.Add(i);
			var positions = new List<Vector3>();
			foreach (var i in keep) positions.Add(p.Positions[i]);
			var attrs = new AttributeSet();
			attrs.CopyFrom(p.Attrs, keep);
			p.Positions.Clear();
			p.Positions.AddRange(positions);
			p.Attrs.CopyAll(attrs);
		}

		/// For each point, the lowest index of a point within distance (itself when alone or unselected)
		private static int[] Representatives(List<Vector3> positions, float distance, bool[] selected)
		{
			var rep = new int[positions.Count];
			var cell = Mathf.Max(distance, 1e-6f);
			var grid = new Dictionary<(int, int, int), List<int>>();
			var d2 = distance * distance;
			for (var i = 0; i < positions.Count; i++)
			{
				rep[i] = i;
				if (selected != null && !selected[i]) continue;
				var p = positions[i];
				var cx = Mathf.FloorToInt(p.x / cell);
				var cy = Mathf.FloorToInt(p.y / cell);
				var cz = Mathf.FloorToInt(p.z / cell);
				var found = -1;
				for (var x = -1; x <= 1 && found < 0; x++)
				for (var y = -1; y <= 1 && found < 0; y++)
				for (var z = -1; z <= 1 && found < 0; z++)
				{
					if (!grid.TryGetValue((cx + x, cy + y, cz + z), out var list)) continue;
					foreach (var j in list)
					{
						if ((positions[j] - p).sqrMagnitude <= d2)
						{
							found = j;
							break;
						}
					}
				}

				if (found >= 0)
				{
					rep[i] = found;
					continue;
				}

				if (!grid.TryGetValue((cx, cy, cz), out var mine)) grid[(cx, cy, cz)] = mine = new List<int>();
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
			var r = new MeshData();
			r.Positions.AddRange(m.Positions);
			r.PointAttrs.CopyAll(m.PointAttrs);
			for (var f = 0; f < m.FaceCount; f++)
			{
				var n = m.FaceSize[f];
				for (var i = 1; i + 1 < n; i++)
				{
					var t = r.AddFace(m.Corner(f, 0), m.Corner(f, i), m.Corner(f, i + 1));
					CopyFaceAttrs(m, f, r, t);
				}
			}

			return r;
		}

		/// Scatters points over the faces: random by density (per face, expected density x area), or Poisson-disc
		/// with a minimum distance. Returns the point cloud with normal and rotation attributes.
		public static PointCloud DistributeOnFaces(MeshData m, bool[] selected, float[] density, float distanceMin, float densityFactor, int seed, bool poisson)
		{
			var cloud = new PointCloud();
			var normals = new List<Vector3>();
			var faceIndex = new List<int>();
			var stream = new GeoRandom.Stream(seed);
			for (var f = 0; f < m.FaceCount; f++)
			{
				if (!selected[f] || density[f] <= 0) continue;
				var area = m.FaceArea(f);
				var expected = density[f] * area;
				var count = Mathf.FloorToInt(expected);
				if (stream.Value() < expected - count) count++;
				if (count == 0) continue;
				var normal = m.FaceNormal(f);
				var n = m.FaceSize[f];
				// Triangle fan areas, to pick where in the polygon a point lands
				var areas = new float[n - 2];
				var total = 0f;
				var p0 = m.Positions[m.Corner(f, 0)];
				for (var i = 0; i < areas.Length; i++)
				{
					areas[i] = Vector3.Cross(m.Positions[m.Corner(f, i + 1)] - p0, m.Positions[m.Corner(f, i + 2)] - p0).magnitude;
					total += areas[i];
				}

				for (var k = 0; k < count; k++)
				{
					var pick = stream.Value() * total;
					var t = 0;
					while (t < areas.Length - 1 && pick > areas[t])
					{
						pick -= areas[t];
						t++;
					}

					var a = p0;
					var b = m.Positions[m.Corner(f, t + 1)];
					var c = m.Positions[m.Corner(f, t + 2)];
					var u = stream.Value();
					var v = stream.Value();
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

			if (poisson && distanceMin > 0)
			{
				var keepIndex = new List<int>();
				var rep = Representatives(cloud.Positions, distanceMin, null);
				for (var i = 0; i < cloud.Count; i++)
				{
					if (rep[i] == i && stream.Value() <= densityFactor) keepIndex.Add(i);
				}

				var kept = new PointCloud();
				var keptNormals = new List<Vector3>();
				var keptFaces = new List<int>();
				foreach (var i in keepIndex)
				{
					kept.Add(cloud.Positions[i]);
					keptNormals.Add(normals[i]);
					keptFaces.Add(faceIndex[i]);
				}

				cloud = kept;
				normals = keptNormals;
				faceIndex = keptFaces;
			}

			var rotations = new Vector3[cloud.Count];
			for (var i = 0; i < rotations.Length; i++) rotations[i] = EulerAligningUp(normals[i]);
			cloud.Attrs.Set("normal", normals.ToArray());
			cloud.Attrs.Set("rotation", rotations);
			cloud.Attrs.Set("face_index", faceIndex.ToArray());
			// Carry the faces' attributes (colour, material) to the points on them
			foreach (var name in m.FaceAttrs.Names)
			{
				var fa = m.FaceAttrs.Get(name);
				var pa = Attribute.Blank(fa.Kind, cloud.Count);
				for (var i = 0; i < cloud.Count; i++) pa.Data.SetValue(fa.Data.GetValue(faceIndex[i]), i);
				cloud.Attrs.Set(name, pa);
			}

			return cloud;
		}

		public static void CopyPointAttrs(MeshData m, int from, int to)
		{
			foreach (var name in m.PointAttrs.Names)
			{
				var a = m.PointAttrs.Get(name);
				a.Data.SetValue(a.Data.GetValue(from), to);
			}
		}

		public static void CopyFaceAttrs(MeshData m, int from, int to) => CopyFaceAttrs(m, from, m, to);

		public static void CopyFaceAttrs(MeshData from, int f, MeshData to, int t)
		{
			foreach (var name in from.FaceAttrs.Names)
			{
				var a = from.FaceAttrs.Get(name);
				var b = to.FaceAttrs.Get(name);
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
			var n = from.FaceSize[face];
			var ids = new int[n];
			for (var i = 0; i < n; i++) ids[i] = from.Corner(face, i);
			AverageAttrs(from, to, ids, target);
		}

		private static void AverageAttrs(MeshData from, MeshData to, int a, int b, int target) => AverageAttrs(from, to, new[] { a, b }, target);

		private static void AverageAttrs(MeshData from, MeshData to, int[] ids, int target)
		{
			foreach (var name in from.PointAttrs.Names)
			{
				var a = from.PointAttrs.Get(name);
				var b = to.PointAttrs.Get(name);
				if (b == null) continue;
				object value;
				switch (a.Kind)
				{
					case ValueKind.Vector:
					{
						var s = Vector3.zero;
						foreach (var i in ids) s += ((Vector3[])a.Data)[i];
						value = s / ids.Length;
						break;
					}
					case ValueKind.Color:
					{
						var s = Color.clear;
						foreach (var i in ids) s += ((Color[])a.Data)[i];
						value = s / ids.Length;
						break;
					}
					default:
					{
						var s = 0f;
						foreach (var i in ids) s += Conv.ToFloat(a.Data.GetValue(i));
						value = Conv.To(a.Kind, s / ids.Length);
						break;
					}
				}

				b.Data.SetValue(value, target);
			}
		}
	}
}
