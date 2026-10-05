using System;
using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	/// Bevels every edge of a polygon mesh: each face shrinks inwards by the width (measured across the face, at
	/// right angles to its edges), each edge becomes a strip of Segments faces between the two shrunk faces (one flat
	/// chamfer, or a rounded profile), and each point becomes a corner patch. A cube gives 6 + 12 + 8 faces.
	/// Made for the low-poly style's convex blocks and extruded footprints; concave edges get a fillet the same way.
	/// Open edges (a mesh border) are left sharp. The width is clamped so no face turns inside out.
	public static class Bevel
	{
		public static MeshData Apply(MeshData source, float width, int segments)
		{
			var m = source.Clone();
			MeshOps.MergeByDistance(m, 1e-5f, null);
			segments = Mathf.Clamp(segments, 1, 16);
			if (m.FaceCount == 0 || width <= 0)
			{
				return m;
			}

			var cornerCount = m.CornerCount;
			var faceOf = new int[cornerCount];
			var half = new Dictionary<(int, int), int>(cornerCount);
			for (var f = 0; f < m.FaceCount; f++)
			{
				for (var i = 0; i < m.FaceSize[f]; i++)
				{
					var c = m.FaceStart[f] + i;
					faceOf[c] = f;
					var key = (m.Corners[c], m.Corners[NextCorner(m, c)]);
					if (half.ContainsKey(key))
					{
						throw new InvalidOperationException("Bevel needs a manifold mesh: an edge is used twice the same way round (doubled or flipped faces?)");
					}
					half[key] = c;
				}
			}

			var normals = new Vector3[m.FaceCount];
			for (var f = 0; f < normals.Length; f++)
			{
				normals[f] = m.FaceNormal(f);
			}

			// Where each corner moves for a width of 1: onto the lines of its two edges pushed into the face (edges on
			// a border stay put)
			var unit = new Vector3[cornerCount];
			for (var c = 0; c < cornerCount; c++)
			{
				var n = normals[faceOf[c]];
				var v = m.Positions[m.Corners[c]];
				var prev = m.Positions[m.Corners[PrevCorner(m, c)]];
				var next = m.Positions[m.Corners[NextCorner(m, c)]];
				var eIn = (v - prev).normalized;
				var eOut = (next - v).normalized;
				var nIn = Vector3.Cross(n, eIn);
				var nOut = Vector3.Cross(n, eOut);
				float oIn = half.ContainsKey((m.Corners[c], m.Corners[PrevCorner(m, c)])) ? 1 : 0;
				float oOut = half.ContainsKey((m.Corners[NextCorner(m, c)], m.Corners[c])) ? 1 : 0;
				var denom = Vector3.Dot(eIn, nOut);
				var along = Mathf.Abs(denom) > 1e-6f ? (oOut - oIn * Vector3.Dot(nIn, nOut)) / denom : 0;
				unit[c] = oIn * nIn + along * eIn;
			}

			// No edge may be used up by the corners moving along it from both ends
			var w = width;
			for (var c = 0; c < cornerCount; c++)
			{
				var nc = NextCorner(m, c);
				var d = m.Positions[m.Corners[nc]] - m.Positions[m.Corners[c]];
				var len = d.magnitude;
				if (len < 1e-9f)
				{
					continue;
				}
				var e = d / len;
				var used = Vector3.Dot(unit[c], e) - Vector3.Dot(unit[nc], e);
				if (used > 1e-6f)
				{
					w = Mathf.Min(w, len / used);
				}
			}

			var r = new MeshData();
			var srcPoint = new List<int>();
			var srcFace = new List<int>();
			var srcCorner = new List<int>();
			int AddPoint(Vector3 p, int from)
			{
				r.Positions.Add(p);
				srcPoint.Add(from);
				return r.Positions.Count - 1;
			}

			void AddFace(IList<int> points, int face, IList<int> corners)
			{
				r.FaceStart.Add(r.Corners.Count);
				r.FaceSize.Add(points.Count);
				for (var i = 0; i < points.Count; i++)
				{
					r.Corners.Add(points[i]);
					srcCorner.Add(corners[i]);
				}

				srcFace.Add(face);
			}

			// The shrunk faces
			var moved = new int[cornerCount];
			for (var c = 0; c < cornerCount; c++)
			{
				moved[c] = AddPoint(m.Positions[m.Corners[c]] + unit[c] * w, m.Corners[c]);
			}
			for (var f = 0; f < m.FaceCount; f++)
			{
				var pts = new int[m.FaceSize[f]];
				var cs = new int[pts.Length];
				for (var i = 0; i < pts.Length; i++)
				{
					cs[i] = m.FaceStart[f] + i;
					pts[i] = moved[cs[i]];
				}

				AddFace(pts, f, cs);
			}

			// The edge strips; each keeps its profile at both ends for the corner patches
			var profiles = new Dictionary<(int, int, int), int[]>();
			var weights = new Dictionary<(int, int), float>();
			foreach (var kv in half)
			{
				var (a, b) = kv.Key;
				var c = kv.Value;
				if (!half.TryGetValue((b, a), out var twin) || twin < c)
				{
					continue;
				}
				var f = faceOf[c];
				var g = faceOf[twin];
				var angle = Mathf.Acos(Mathf.Clamp(Vector3.Dot(normals[f], normals[g]), -1, 1));
				var weight = Mathf.Cos(angle * 0.5f);
				weights[(a, b)] = weight;
				var e = (m.Positions[b] - m.Positions[a]).normalized;
				var profA = Profile(m, a, e, moved[c], moved[NextCorner(m, twin)], weight, segments, r, srcPoint);
				var profB = Profile(m, b, e, moved[NextCorner(m, c)], moved[twin], weight, segments, r, srcPoint);
				profiles[(a, f, g)] = profA;
				profiles[(a, g, f)] = Reversed(profA);
				profiles[(b, f, g)] = profB;
				profiles[(b, g, f)] = Reversed(profB);
				for (var k = 0; k < segments; k++)
				{
					var face = k * 2 < segments ? f : g;
					var corner = k * 2 < segments ? c : twin;
					AddFace(new[] { profB[k], profA[k], profA[k + 1], profB[k + 1] }, face, new[] { corner, corner, corner, corner });
				}
			}

			// The corner patches: walk round each point's faces in order
			var cornersAt = new List<int>[m.PointCount];
			for (var c = 0; c < cornerCount; c++)
			{
				(cornersAt[m.Corners[c]] ??= new List<int>()).Add(c);
			}
			var visited = new bool[cornerCount];
			var ring = new List<int>();
			var loop = new List<int>();
			for (var v = 0; v < m.PointCount; v++)
			{
				if (cornersAt[v] == null)
				{
					continue;
				}
				foreach (var c0 in cornersAt[v])
				{
					if (visited[c0])
					{
						continue;
					}
					// Back up to the start of an open fan
					var start = c0;
					while (true)
					{
						var next = m.Corners[NextCorner(m, start)];
						if (!half.TryGetValue((next, v), out var h))
						{
							break;
						}
						var prevOnRing = NextCorner(m, h);
						if (prevOnRing == c0)
						{
							break;
						}
						start = prevOnRing;
					}

					ring.Clear();
					var closed = false;
					var at = start;
					while (true)
					{
						ring.Add(at);
						visited[at] = true;
						var prev = m.Corners[PrevCorner(m, at)];
						if (!half.TryGetValue((v, prev), out var step))
						{
							break;
						}
						if (step == start)
						{
							closed = true;
							break;
						}

						if (visited[step])
						{
							break;
						}
						at = step;
					}

					if (ring.Count < 2)
					{
						continue;
					}
					var reference = Vector3.zero;
					foreach (var rc in ring)
					{
						reference += normals[faceOf[rc]];
					}
					loop.Clear();
					var weightSum = 0f;
					var weightCount = 0;
					var count = closed ? ring.Count : ring.Count - 1;
					for (var k = 0; k < count; k++)
					{
						var fa = faceOf[ring[k]];
						var fb = faceOf[ring[(k + 1) % ring.Count]];
						if (segments == 1 || !profiles.TryGetValue((v, fa, fb), out var prof))
						{
							loop.Add(moved[ring[k]]);
							continue;
						}

						for (var i = 0; i < prof.Length - 1; i++)
						{
							loop.Add(prof[i]);
						}
						var prevPoint = m.Corners[PrevCorner(m, ring[k])];
						if (weights.TryGetValue((v, prevPoint), out var wt) || weights.TryGetValue((prevPoint, v), out wt))
						{
							weightSum += wt;
							weightCount++;
						}
					}

					if (!closed)
					{
						loop.Add(moved[ring[ring.Count - 1]]);
					}
					if (loop.Count < 3)
					{
						continue;
					}
					if (Vector3.Dot(LoopNormal(r.Positions, loop), reference) < 0)
					{
						loop.Reverse();
					}
					var face = faceOf[ring[0]];
					var corners = new[] { ring[0], ring[0], ring[0], ring[0] };
					if (segments == 1)
					{
						var cs = new int[loop.Count];
						for (var i = 0; i < cs.Length; i++)
						{
							cs[i] = ring[0];
						}
						AddFace(loop.ToArray(), face, cs);
						continue;
					}

					// A rounded corner: a fan of triangles from a point pulled towards the original corner
					var mean = Vector3.zero;
					foreach (var p in loop)
					{
						mean += r.Positions[p];
					}
					mean /= loop.Count;
					var weightMean = weightCount > 0 ? weightSum / weightCount : 1;
					var centre = AddPoint((mean + weightMean * m.Positions[v]) / (1 + weightMean), v);
					var tris = closed ? loop.Count : loop.Count - 1;
					for (var i = 0; i < tris; i++)
					{
						AddFace(new[] { centre, loop[i], loop[(i + 1) % loop.Count] }, face, corners);
					}
				}
			}

			r.PointAttrs.CopyFrom(m.PointAttrs, srcPoint);
			r.FaceAttrs.CopyFrom(m.FaceAttrs, srcFace);
			r.CornerAttrs.CopyFrom(m.CornerAttrs, srcCorner);
			return r;
		}

		/// The points across an edge's end from one face's shrunk corner to the other's: a circular arc as a
		/// rational quadratic Bezier whose control point is on the original edge
		private static int[] Profile(MeshData m, int point, Vector3 edge, int from, int to, float weight, int segments, MeshData r, List<int> srcPoint)
		{
			var prof = new int[segments + 1];
			prof[0] = from;
			prof[segments] = to;
			if (segments == 1)
			{
				return prof;
			}
			var v = m.Positions[point];
			var p0 = r.Positions[from];
			var p2 = r.Positions[to];
			var control = v + edge * ((Vector3.Dot(p0 - v, edge) + Vector3.Dot(p2 - v, edge)) * 0.5f);
			for (var k = 1; k < segments; k++)
			{
				var t = (float)k / segments;
				var a = (1 - t) * (1 - t);
				var b = 2 * t * (1 - t) * weight;
				var c = t * t;
				r.Positions.Add((a * p0 + b * control + c * p2) / (a + b + c));
				srcPoint.Add(point);
				prof[k] = r.Positions.Count - 1;
			}

			return prof;
		}

		private static int[] Reversed(int[] a)
		{
			var r = (int[])a.Clone();
			Array.Reverse(r);
			return r;
		}

		private static Vector3 LoopNormal(List<Vector3> positions, List<int> loop)
		{
			var normal = Vector3.zero;
			for (var i = 0; i < loop.Count; i++)
			{
				normal += Vector3.Cross(positions[loop[i]], positions[loop[(i + 1) % loop.Count]]);
			}

			return normal;
		}

		private static int NextCorner(MeshData m, int c)
		{
			var f = FaceOfCorner(m, c);
			var s = m.FaceStart[f];
			return s + (c - s + 1) % m.FaceSize[f];
		}

		private static int PrevCorner(MeshData m, int c)
		{
			var f = FaceOfCorner(m, c);
			var s = m.FaceStart[f];
			var n = m.FaceSize[f];
			return s + (c - s + n - 1) % n;
		}

		/// Faces are stored in corner order, so a binary search over their starts finds a corner's face
		private static int FaceOfCorner(MeshData m, int c)
		{
			var lo = 0;
			var hi = m.FaceCount - 1;
			while (lo < hi)
			{
				var mid = (lo + hi + 1) / 2;
				if (m.FaceStart[mid] <= c)
				{
					lo = mid;
				}
				else
				{
					hi = mid - 1;
				}
			}

			return lo;
		}
	}
}
