using System.Collections.Generic;
using UnityEngine;

namespace HumbleAbode
{
	/// A flat map of a small patch of a planet's surface: x metres east and y metres north of a centre direction, in
	/// the planet's own space, by the gnomonic projection (a direction is centre + east x/R + north y/R, normalised).
	/// Over a few hundred metres on a 6 km planet the projection stretches distances by under 0.2%. The same
	/// coordinates as TerrainHoles' holes (divided by the radius), so a patch can cut its own hole.
	public class PatchFrame
	{
		public readonly Vector3 Centre, East, North;
		public readonly float Radius;

		public PatchFrame(Vector3 centre, Vector3 east, float radius)
		{
			Centre = centre.normalized;
			East = Vector3.ProjectOnPlane(east, Centre).normalized;
			North = Vector3.Cross(Centre, East);
			Radius = radius;
		}

		/// The direction from the planet's centre through a map point
		public Vector3 Direction(float x, float y) => (Centre + East * (x / Radius) + North * (y / Radius)).normalized;

		/// A map point of a direction
		public Vector2 ToMap(Vector3 direction)
		{
			var c = Vector3.Dot(direction, Centre);
			return new Vector2(Vector3.Dot(direction, East), Vector3.Dot(direction, North)) * (Radius / c);
		}

		/// A point in the planet's own space: map point, at a radius from the centre
		public Vector3 Point(float x, float y, float radius) => Direction(x, y) * radius;

		/// A hole over a map rectangle, for TerrainHoles
		public TerrainHoles.Hole Hole(Rect rect) => new()
		{
			centre = Centre, east = East, north = North,
			x = new Vector2(rect.xMin, rect.xMax) / Radius,
			y = new Vector2(rect.yMin, rect.yMax) / Radius,
		};
	}

	/// A planet's coarse mesh near a patch, sampled at any direction: where the ray from the planet's centre meets
	/// it, and its normal and shading data there (interpolated across the triangle as the GPU does). This is what the
	/// patch's ground must meet at the edge of its hole. The mesh is in the planet generator's unit space.
	public class CoarseSurface
	{
		private readonly Vector3[] _vertices;
		private readonly Vector3[] _normals;
		private readonly List<Vector4> _uvs;
		private readonly List<int> _triangles = new();
		private readonly Dictionary<long, List<int>> _cells = new();
		private readonly PatchFrame _frame;
		private const float Cell = 16;

		public CoarseSurface(Mesh mesh, int[] triangles, PatchFrame frame, Rect area)
			: this(mesh.vertices, mesh.normals, UVs(mesh), triangles, frame, area)
		{
		}

		private static List<Vector4> UVs(Mesh mesh)
		{
			var uvs = new List<Vector4>();
			mesh.GetUVs(0, uvs);
			return uvs;
		}

		/// From the mesh's arrays, read once on the main thread (the settlements build on a worker thread; the arrays
		/// are shared, not copied, and only read)
		public CoarseSurface(Vector3[] vertices, Vector3[] normals, List<Vector4> uvs, int[] triangles, PatchFrame frame, Rect area)
		{
			_frame = frame;
			_vertices = vertices;
			_normals = normals;
			_uvs = uvs;
			var reach = Mathf.Max(area.width, area.height) / frame.Radius * 2;
			var near = Mathf.Cos(reach);
			for (var t = 0; t < triangles.Length; t += 3)
			{
				var a = _vertices[triangles[t]];
				if (Vector3.Dot(a.normalized, frame.Centre) < near)
				{
					continue;
				}
				var pa = frame.ToMap(a.normalized);
				var pb = frame.ToMap(_vertices[triangles[t + 1]].normalized);
				var pc = frame.ToMap(_vertices[triangles[t + 2]].normalized);
				var min = Vector2.Min(pa, Vector2.Min(pb, pc));
				var max = Vector2.Max(pa, Vector2.Max(pb, pc));
				if (max.x < area.xMin || min.x > area.xMax || max.y < area.yMin || min.y > area.yMax)
				{
					continue;
				}
				var index = _triangles.Count;
				_triangles.Add(triangles[t]);
				_triangles.Add(triangles[t + 1]);
				_triangles.Add(triangles[t + 2]);
				for (var i = Mathf.FloorToInt(min.x / Cell); i <= Mathf.FloorToInt(max.x / Cell); i++)
				{
					for (var j = Mathf.FloorToInt(min.y / Cell); j <= Mathf.FloorToInt(max.y / Cell); j++)
					{
						var key = Key(i, j);
						if (!_cells.TryGetValue(key, out var list))
						{
							_cells[key] = list = new List<int>();
						}
						list.Add(index);
					}
				}
			}
		}

		private static long Key(int i, int j) => ((long)i << 32) ^ (uint)j;

		/// Where the ray from the centre along direction meets the mesh: its distance (unit space), normal and shading
		public bool Sample(Vector3 direction, out float distance, out Vector3 normal, out Vector4 uv)
		{
			var p = _frame.ToMap(direction);
			distance = 0;
			normal = direction;
			uv = Vector4.zero;
			if (!_cells.TryGetValue(Key(Mathf.FloorToInt(p.x / Cell), Mathf.FloorToInt(p.y / Cell)), out var list))
			{
				return false;
			}
			foreach (var index in list)
			{
				int ia = _triangles[index], ib = _triangles[index + 1], ic = _triangles[index + 2];
				Vector3 a = _vertices[ia], b = _vertices[ib], c = _vertices[ic];
				// Möller-Trumbore, from the centre
				var e1 = b - a;
				var e2 = c - a;
				var h = Vector3.Cross(direction, e2);
				var det = Vector3.Dot(e1, h);
				if (Mathf.Abs(det) < 1e-12f)
				{
					continue;
				}
				var inv = 1 / det;
				var s = -a;
				var u = Vector3.Dot(s, h) * inv;
				if (u < -1e-5f || u > 1 + 1e-5f)
				{
					continue;
				}
				var q = Vector3.Cross(s, e1);
				var v = Vector3.Dot(direction, q) * inv;
				if (v < -1e-5f || u + v > 1 + 1e-5f)
				{
					continue;
				}
				var t = Vector3.Dot(e2, q) * inv;
				if (t <= 0)
				{
					continue;
				}
				var w = 1 - u - v;
				distance = t;
				if (_normals.Length > 0)
				{
					normal = (_normals[ia] * w + _normals[ib] * u + _normals[ic] * v).normalized;
				}
				else
				{
					normal = Vector3.Cross(e1, e2).normalized;
					if (Vector3.Dot(normal, direction) < 0)
					{
						normal = -normal;
					}
				}

				if (_uvs.Count > 0)
				{
					uv = _uvs[ia] * w + _uvs[ib] * u + _uvs[ic] * v;
				}
				return true;
			}

			return false;
		}
	}
}
