using System.Collections.Generic;
using UnityEngine;

namespace GeometryNodes
{
	/// Writes a low-poly tree into one polygon mesh with a colour per face: tapered limbs, faceted leaf clusters,
	/// conifer skirts and hanging strands. Plain maths only (no Quaternion), so the geonodes harness can run it
	/// outside Unity.
	public sealed class TreeWriter
	{
		public readonly MeshData Mesh = new();
		private readonly List<Color> _colours = new();
		private GeoRandom.Stream _random;

		public TreeWriter(int seed) => _random = new GeoRandom.Stream(seed);

		public float Range(float min, float max) => _random.Range(min, max);
		public int Int(int maxExclusive) => _random.Int(maxExclusive);

		/// Turns v about axis by degrees (Rodrigues), the harness can't run Unity's native Quaternion
		public static Vector3 Rotate(Vector3 v, Vector3 axis, float degrees)
		{
			axis = axis.normalized;
			var a = degrees * Mathf.Deg2Rad;
			var cos = Mathf.Cos(a);
			return v * cos + Vector3.Cross(axis, v) * Mathf.Sin(a) + axis * (Vector3.Dot(axis, v) * (1 - cos));
		}

		/// Any unit vector at right angles to v
		public static Vector3 Perpendicular(Vector3 v) => Vector3.Cross(v, Mathf.Abs(v.normalized.y) < 0.9f ? Vector3.up : Vector3.right).normalized;

		/// A colour a few percent lighter or darker, so neighbouring facets don't read as one sheet
		public Color Vary(Color c, float amount)
		{
			var k = 1 + Range(-amount, amount);
			return new Color(c.r * k, c.g * k, c.b * k, 1);
		}

		/// A polygon turned to face along outward (the cross product of its first edges then points out)
		public void Face(Color colour, Vector3 outward, params Vector3[] points)
		{
			var n = Vector3.zero;
			for (var i = 0; i < points.Length; i++)
			{
				var p = points[i];
				var q = points[(i + 1) % points.Length];
				n += new Vector3((p.y - q.y) * (p.z + q.z), (p.z - q.z) * (p.x + q.x), (p.x - q.x) * (p.y + q.y));
			}

			// Newell's normal (sound even when a quad has a zero-length edge) must agree with outward
			if (Vector3.Dot(n, outward) < 0)
			{
				System.Array.Reverse(points);
			}
			var corners = new int[points.Length];
			for (var i = 0; i < points.Length; i++)
			{
				corners[i] = Mesh.AddPoint(points[i]);
			}
			Mesh.AddFace(corners);
			_colours.Add(colour);
		}

		/// A limb along a path: a ring of sides round each point, turned along with the path (parallel transport) so
		/// the faces don't twist. A last radius of 0 ends in a point. flare widens the first ring in lobes (roots).
		/// bands, when given, colours the faces from each point to the next (a palm's rings).
		public void Limb(IList<Vector3> path, IList<float> radii, int sides, Color bark, float flare = 0, Color? mark = null, float markChance = 0,
			IList<Color> bands = null)
		{
			var count = path.Count;
			var rings = new Vector3[count][];
			var u = Perpendicular(path[1] - path[0]);
			var turn = Range(0, 360);
			for (var k = 0; k < count; k++)
			{
				var tangent = (path[Mathf.Min(k + 1, count - 1)] - path[Mathf.Max(k - 1, 0)]).normalized;
				u = (u - tangent * Vector3.Dot(u, tangent)).normalized;
				var v = Vector3.Cross(tangent, u);
				rings[k] = new Vector3[sides];
				for (var s = 0; s < sides; s++)
				{
					var a = (turn + 360f * s / sides) * Mathf.Deg2Rad;
					var r = radii[k];
					if (k == 0 && flare > 0)
					{
						r *= 1 + (s % 2 == 0 ? flare : flare * 0.35f);
					}
					rings[k][s] = path[k] + (u * Mathf.Cos(a) + v * Mathf.Sin(a)) * r;
				}
			}

			for (var k = 0; k < count - 1; k++)
			{
				var axis = (path[k] + path[k + 1]) * 0.5f;
				var tip = k == count - 2 && radii[k + 1] < 1e-5f;
				for (var s = 0; s < sides; s++)
				{
					var s1 = (s + 1) % sides;
					var colour = mark.HasValue && Range(0, 1) < markChance ? Vary(mark.Value, 0.1f) : Vary(bands != null ? bands[Mathf.Min(k, bands.Count - 1)] : bark, 0.06f);
					if (tip)
					{
						var outward = (rings[k][s] + rings[k][s1]) * 0.5f - path[k];
						Face(colour, outward, rings[k][s], rings[k][s1], path[k + 1]);
					}
					else
					{
						var centre = (rings[k][s] + rings[k][s1] + rings[k + 1][s1] + rings[k + 1][s]) * 0.25f;
						Face(colour, centre - axis, rings[k][s], rings[k][s1], rings[k + 1][s1], rings[k + 1][s]);
					}
				}
			}
		}

		/// A path from start to end in segments, bowed sideways by bow (m, at the middle) and jittered a little
		public List<Vector3> Path(Vector3 start, Vector3 end, int segments, Vector3 bow, float jitter = 0)
		{
			var path = new List<Vector3>();
			for (var k = 0; k <= segments; k++)
			{
				var t = (float)k / segments;
				var p = Vector3.Lerp(start, end, t) + bow * Mathf.Sin(Mathf.PI * t);
				if (k > 0 && k < segments)
				{
					p += new Vector3(Range(-jitter, jitter), Range(-jitter, jitter) * 0.5f, Range(-jitter, jitter));
				}
				path.Add(p);
			}

			return path;
		}

		/// Radii tapering from r0 to r1 along count points
		public static List<float> Taper(int count, float r0, float r1)
		{
			var radii = new List<float>();
			for (var k = 0; k < count; k++)
			{
				radii.Add(Mathf.Lerp(r0, r1, (float)k / (count - 1)));
			}
			return radii;
		}

		// The icosahedron and its once-subdivided form (12 points and 20 faces, 42 and 80)
		private static (Vector3[] Points, int[] Faces)[] _ico;

		private static (Vector3[], int[]) Ico(int level)
		{
			if (_ico == null)
			{
				var t = (1 + Mathf.Sqrt(5)) / 2;
				var points = new List<Vector3>
				{
					new(-1, t, 0), new(1, t, 0), new(-1, -t, 0), new(1, -t, 0), new(0, -1, t), new(0, 1, t),
					new(0, -1, -t), new(0, 1, -t), new(t, 0, -1), new(t, 0, 1), new(-t, 0, -1), new(-t, 0, 1),
				};
				for (var i = 0; i < points.Count; i++)
				{
					points[i] = points[i].normalized;
				}
				var faces = new List<int>
				{
					0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
					3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
				};
				var level0 = (points.ToArray(), faces.ToArray());
				var mids = new Dictionary<(int, int), int>();
				int Mid(int a, int b)
				{
					var key = a < b ? (a, b) : (b, a);
					if (mids.TryGetValue(key, out var id))
					{
						return id;
					}
					points.Add(((points[a] + points[b]) * 0.5f).normalized);
					return mids[key] = points.Count - 1;
				}

				var fine = new List<int>();
				for (var f = 0; f < faces.Count; f += 3)
				{
					int p0 = faces[f], p1 = faces[f + 1], p2 = faces[f + 2];
					int a = Mid(p0, p1), b = Mid(p1, p2), c = Mid(p2, p0);
					fine.AddRange(new[] { p0, a, c, p1, b, a, p2, c, b, a, b, c });
				}

				_ico = new[] { level0, (points.ToArray(), fine.ToArray()) };
			}

			return _ico[Mathf.Clamp(level, 0, 1)];
		}

		/// A leaf cluster: an icosahedron (level 0, 20 faces) or its subdivision (level 1, 80), each point pushed in
		/// or out at random so the facets catch the light unevenly, scaled by size. Faces turned down get a touch
		/// darker (the cluster's own shade, painted, not lit).
		public void Cluster(Vector3 centre, Vector3 size, int level, float lumpiness, Color colour)
		{
			var (unit, faces) = Ico(level);
			var turn = Range(0, 360);
			var points = new Vector3[unit.Length];
			for (var i = 0; i < unit.Length; i++)
			{
				var p = Rotate(unit[i], Vector3.up, turn) * (1 + Range(-lumpiness, lumpiness));
				points[i] = centre + Vector3.Scale(p, size);
			}

			for (var f = 0; f < faces.Length; f += 3)
			{
				var p0 = points[faces[f]];
				var p1 = points[faces[f + 1]];
				var p2 = points[faces[f + 2]];
				var middle = (p0 + p1 + p2) / 3;
				var down = Mathf.InverseLerp(0.4f, -0.8f, (middle - centre).normalized.y);
				var shade = Vary(Color.Lerp(colour, colour * 0.78f, down), 0.05f);
				Face(shade, middle - centre, p0, p1, p2);
			}
		}

		/// One tier of a conifer: a star of drooping, jagged needle tips round the trunk, from an apex above down to
		/// the tips, with a shallow underside back up to the trunk. points is the number of tips.
		public void Skirt(float baseY, float height, float radius, int points, float droop, float notch, Color colour, Vector3 lean)
		{
			var apex = new Vector3(0, baseY + height, 0) + lean;
			var under = new Vector3(0, baseY + height * 0.22f, 0) + lean * 0.5f;
			var offset = Range(0, 360);
			var tips = new Vector3[points];
			var notches = new Vector3[points];
			var mids = new Vector3[points];
			for (var i = 0; i < points; i++)
			{
				var a = (offset + 360f * i / points) * Mathf.Deg2Rad;
				var b = (offset + 360f * (i + 0.5f) / points) * Mathf.Deg2Rad;
				var r = radius * Range(0.85f, 1.12f);
				tips[i] = new Vector3(Mathf.Cos(a) * r, baseY - droop * r * Range(0.7f, 1.2f), Mathf.Sin(a) * r) + lean * 0.3f;
				notches[i] = new Vector3(Mathf.Cos(b) * radius * notch, baseY + height * 0.12f, Mathf.Sin(b) * radius * notch) + lean * 0.3f;
				mids[i] = new Vector3(Mathf.Cos(a) * radius * 0.5f, baseY + height * 0.5f, Mathf.Sin(a) * radius * 0.5f) + lean * 0.65f;
			}

			for (var i = 0; i < points; i++)
			{
				var j = (i + 1) % points;
				var c = Vary(colour, 0.06f);
				var up = Vector3.up * 0.6f;
				Face(c, up + (mids[i] + mids[j]) * 0.5f - apex, apex, mids[i], mids[j]);
				Face(Vary(colour, 0.06f), up + tips[i] - apex, mids[i], tips[i], notches[i]);
				Face(Vary(colour * 0.9f, 0.05f), up + notches[i] - apex, mids[i], notches[i], mids[j]);
				Face(Vary(colour, 0.06f), up + tips[j] - apex, mids[j], notches[i], tips[j]);
				var dark = Vary(colour * 0.7f, 0.05f);
				Face(dark, Vector3.down, under, tips[i], notches[i]);
				Face(dark, Vector3.down, under, notches[i], tips[j]);
			}
		}

		/// A hanging strand (willow): a narrow blade from top falling length metres, bowing outward as it falls
		public void Strand(Vector3 top, Vector3 outward, float length, float width, Color colour)
		{
			outward.y = 0;
			outward = outward.sqrMagnitude > 1e-6f ? outward.normalized : Vector3.forward;
			var across = Vector3.Cross(Vector3.up, outward);
			var mid = top + Vector3.down * length * 0.5f + outward * length * 0.12f;
			var tip = top + Vector3.down * length + outward * length * 0.2f;
			Vector3[] Ring(Vector3 c, float w) => new[] { c + across * w, c + outward * w * 0.45f, c - across * w, c - outward * w * 0.45f };
			var a = Ring(top, width);
			var b = Ring(mid, width * 0.8f);
			for (var s = 0; s < 4; s++)
			{
				var s1 = (s + 1) % 4;
				var shade = Vary(s == 3 ? colour * 0.8f : colour, 0.06f);
				var centre = (a[s] + a[s1] + b[s] + b[s1]) * 0.25f;
				Face(shade, centre - (top + mid) * 0.5f, a[s], a[s1], b[s1], b[s]);
				Face(shade, (b[s] + b[s1]) * 0.5f - mid, b[s], b[s1], tip);
			}
		}

		/// The mesh scaled so its top is at height (the tree stands on y = 0), its face colours set
		public MeshData Finish(float height)
		{
			var top = 1e-4f;
			foreach (var p in Mesh.Positions)
			{
				top = Mathf.Max(top, p.y);
			}
			var k = height / top;
			for (var i = 0; i < Mesh.Positions.Count; i++)
			{
				Mesh.Positions[i] *= k;
			}
			Mesh.FaceAttrs.Set("color", _colours.ToArray());
			return Mesh;
		}

		/// The mesh as it stands, its face colours set (for the small shape nodes, which aren't scaled)
		public MeshData Done()
		{
			Mesh.FaceAttrs.Set("color", _colours.ToArray());
			return Mesh;
		}

		/// Triangles once each polygon is fanned (what the GPU draws)
		public static int Triangles(MeshData m)
		{
			var n = 0;
			for (var f = 0; f < m.FaceCount; f++)
			{
				n += m.FaceSize[f] - 2;
			}
			return n;
		}
	}
}
