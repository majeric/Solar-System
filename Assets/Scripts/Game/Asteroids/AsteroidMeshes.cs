using System.Collections.Generic;
using UnityEngine;
using Random = System.Random;

namespace Asteroids
{
	/// The rocks' shapes, made in code: an icosphere pushed in and out by noise, dented with a few craters and cut by a
	/// few flat cleavage planes (so it reads as a broken boulder rather than a potato), then flat-shaded, each face its own
	/// shade, for the low-poly look. Each shape comes in two levels of detail with the same outline (the coarse one's
	/// corners are a subset of the detailed one's, displaced the same way), and a welded coarse version for its collider.
	/// The meshes are about unit radius: the largest extent is 1.
	public static class AsteroidMeshes
	{
		public class Rock
		{
			public Mesh detailed;   // 320 faces
			public Mesh coarse;     // 80 faces
			public Mesh collider;   // the coarse one welded (42 corners), for a convex MeshCollider
		}

		public static Rock Build(int seed)
		{
			Shape shape = new Shape(seed);
			Icosphere(1, out List<Vector3> corners1, out List<int> faces1);
			Icosphere(2, out List<Vector3> corners2, out List<int> faces2);

			// Scale so the rock's largest extent is 1 (measured on the detailed mesh, whose corners include the coarse one's)
			float largest = 0f;
			foreach (Vector3 c in corners2)
			{
				largest = Mathf.Max(largest, shape.Radius(c));
			}
			float scale = 1 / largest;

			return new Rock
			{
				detailed = Faceted(corners2, faces2, shape, scale, seed, $"Asteroid {seed} detailed"),
				coarse = Faceted(corners1, faces1, shape, scale, seed, $"Asteroid {seed} coarse"),
				collider = Welded(corners1, faces1, shape, scale, $"Asteroid {seed} collider"),
			};
		}

		/// A camera-facing quad for the far dots: the impostor shader places and sizes it, so only its UVs matter
		public static Mesh Quad()
		{
			Mesh mesh = new Mesh { name = "Asteroid dot" };
			mesh.SetVertices(new List<Vector3> { new(-0.5f, -0.5f, 0), new(0.5f, -0.5f, 0), new(0.5f, 0.5f, 0), new(-0.5f, 0.5f, 0) });
			mesh.SetUVs(0, new List<Vector2> { new(0, 0), new(1, 0), new(1, 1), new(0, 1) });
			mesh.SetTriangles(new[] { 0, 2, 1, 0, 3, 2 }, 0);
			mesh.bounds = new Bounds(Vector3.zero, Vector3.one);
			return mesh;
		}

		private static Mesh Faceted(List<Vector3> corners, List<int> faces, Shape shape, float scale, int seed, string name)
		{
			int faceCount = faces.Count / 3;
			List<Vector3> vertices = new List<Vector3>(faces.Count);
			List<Vector3> normals = new List<Vector3>(faces.Count);
			List<Color> colours = new List<Color>(faces.Count);
			int[] triangles = new int[faces.Count];

			// The radius range, to darken the hollows a little (craters and dips read without any texture)
			float lowest = float.MaxValue;
			float highest = 0f;
			float[] radii = new float[corners.Count];
			for (int i = 0; i < corners.Count; i++)
			{
				radii[i] = shape.Radius(corners[i]) * scale;
				lowest = Mathf.Min(lowest, radii[i]);
				highest = Mathf.Max(highest, radii[i]);
			}

			for (int f = 0; f < faceCount; f++)
			{
				int ia = faces[f * 3];
				int ib = faces[f * 3 + 1];
				int ic = faces[f * 3 + 2];
				Vector3 a = corners[ia] * radii[ia];
				Vector3 b = corners[ib] * radii[ib];
				Vector3 c = corners[ic] * radii[ic];
				Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
				// Unity's front faces wind clockwise, which is Cross(b - a, c - a) pointing out of the face
				if (Vector3.Dot(normal, a + b + c) < 0)
				{
					(b, c) = (c, b);
					normal = -normal;
				}

				// Each face its own shade (the flat low-poly look), and hollows a touch darker. The shade is hashed from
				// the face's centre, not its index, so the two levels of detail agree where their faces coincide
				Vector3 centre = (a + b + c) / 3;
				float jitter = Noise.Hash(Mathf.RoundToInt(centre.x * 997), Mathf.RoundToInt(centre.y * 991), Mathf.RoundToInt(centre.z * 983), seed);
				float height = Mathf.InverseLerp(lowest, highest, (radii[ia] + radii[ib] + radii[ic]) / 3);
				float shade = (0.86f + 0.14f * jitter) * Mathf.Lerp(0.8f, 1.04f, height);

				int start = vertices.Count;
				vertices.Add(a);
				vertices.Add(b);
				vertices.Add(c);
				for (int k = 0; k < 3; k++)
				{
					normals.Add(normal);
					colours.Add(new Color(shade, shade, shade, 1));
					triangles[start + k] = start + k;
				}
			}

			Mesh mesh = new Mesh { name = name };
			mesh.SetVertices(vertices);
			mesh.SetNormals(normals);
			mesh.SetColors(colours);
			mesh.SetTriangles(triangles, 0);
			mesh.RecalculateBounds();
			return mesh;
		}

		private static Mesh Welded(List<Vector3> corners, List<int> faces, Shape shape, float scale, string name)
		{
			List<Vector3> vertices = new List<Vector3>(corners.Count);
			foreach (Vector3 c in corners)
			{
				vertices.Add(c * (shape.Radius(c) * scale));
			}
			Mesh mesh = new Mesh { name = name };
			mesh.SetVertices(vertices);
			mesh.SetTriangles(faces, 0);
			mesh.RecalculateNormals();
			mesh.RecalculateBounds();
			return mesh;
		}

		/// A unit icosphere. Each subdivision keeps the corners it had (new ones are appended), so a coarser sphere's
		/// corners are the first ones of a finer one's
		private static void Icosphere(int subdivisions, out List<Vector3> corners, out List<int> faces)
		{
			float t = (1 + Mathf.Sqrt(5)) / 2;
			corners = new List<Vector3>
			{
				new(-1, t, 0), new(1, t, 0), new(-1, -t, 0), new(1, -t, 0),
				new(0, -1, t), new(0, 1, t), new(0, -1, -t), new(0, 1, -t),
				new(t, 0, -1), new(t, 0, 1), new(-t, 0, -1), new(-t, 0, 1),
			};
			for (int i = 0; i < corners.Count; i++)
			{
				corners[i] = corners[i].normalized;
			}
			faces = new List<int>
			{
				0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11,
				1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
				3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9,
				4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
			};

			for (int s = 0; s < subdivisions; s++)
			{
				Dictionary<long, int> midpoints = new Dictionary<long, int>();
				List<int> finer = new List<int>(faces.Count * 4);
				for (int f = 0; f < faces.Count; f += 3)
				{
					int a = faces[f];
					int b = faces[f + 1];
					int c = faces[f + 2];
					int ab = Midpoint(a, b, corners, midpoints);
					int bc = Midpoint(b, c, corners, midpoints);
					int ca = Midpoint(c, a, corners, midpoints);
					finer.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
				}

				faces = finer;
			}
		}

		private static int Midpoint(int a, int b, List<Vector3> corners, Dictionary<long, int> cache)
		{
			long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
			if (cache.TryGetValue(key, out int index))
			{
				return index;
			}
			index = corners.Count;
			corners.Add(((corners[a] + corners[b]) * 0.5f).normalized);
			cache[key] = index;
			return index;
		}

		/// A rock's outline: how far its surface is from its centre in each direction
		private class Shape
		{
			private readonly Vector3 _noiseOffset;
			private readonly float _noiseStrength;
			private readonly int _seed;
			private readonly Vector3[] _craters;
			private readonly float[] _craterSizes;
			private readonly float[] _craterDepths;
			private readonly Vector3[] _cuts;
			private readonly float[] _cutDistances;

			public Shape(int seed)
			{
				_seed = seed;
				Random random = new Random(seed);
				float Range(float min, float max) => min + (float)random.NextDouble() * (max - min);
				Vector3 Direction()
				{
					float z = Range(-1, 1);
					float angle = Range(0, Mathf.PI * 2);
					float r = Mathf.Sqrt(1 - z * z);
					return new Vector3(r * Mathf.Cos(angle), r * Mathf.Sin(angle), z);
				}

				_noiseOffset = new Vector3(Range(-100, 100), Range(-100, 100), Range(-100, 100));
				_noiseStrength = Range(0.14f, 0.24f);

				int craters = random.Next(2, 6);
				_craters = new Vector3[craters];
				_craterSizes = new float[craters];
				_craterDepths = new float[craters];
				for (int i = 0; i < craters; i++)
				{
					_craters[i] = Direction();
					_craterSizes[i] = Range(0.25f, 0.6f);   // angular radius, radians
					_craterDepths[i] = Range(0.05f, 0.14f);
				}

				int cuts = random.Next(1, 4);
				_cuts = new Vector3[cuts];
				_cutDistances = new float[cuts];
				for (int i = 0; i < cuts; i++)
				{
					_cuts[i] = Direction();
					_cutDistances[i] = Range(0.72f, 0.92f);
				}
			}

			public float Radius(Vector3 direction)
			{
				float r = 1 + _noiseStrength * Noise.Fbm(direction * 1.7f + _noiseOffset, _seed);

				// Craters: a bowl, with a low rim just outside it
				for (int i = 0; i < _craters.Length; i++)
				{
					float angle = Mathf.Acos(Mathf.Clamp(Vector3.Dot(direction, _craters[i]), -1, 1));
					float x = angle / _craterSizes[i];
					if (x < 1)
					{
						r -= _craterDepths[i] * (1 - x * x);
					}
					else if (x < 1.4f)
					{
						r += _craterDepths[i] * 0.3f * Mathf.Sin((x - 1) / 0.4f * Mathf.PI);
					}
				}

				// Cleavage planes: anything beyond a plane is brought back onto it, leaving a flat broken face
				for (int i = 0; i < _cuts.Length; i++)
				{
					float along = Vector3.Dot(direction, _cuts[i]);
					if (along > 0 && along * r > _cutDistances[i])
					{
						r = _cutDistances[i] / along;
					}
				}

				return r;
			}
		}

		/// Value noise, enough for rock shapes (made once at load, so plain C# is fine)
		private static class Noise
		{
			public static float Hash(int x, int y, int z, int seed)
			{
				unchecked
				{
					uint h = (uint)(x * 374761393 + y * 668265263 + z * 1274126177 + seed * 1013904223);
					h = (h ^ (h >> 13)) * 1274126177u;
					h ^= h >> 16;
					return (h & 0xFFFFFF) / (float)0x1000000;
				}
			}

			private static float Value(Vector3 p, int seed)
			{
				int x0 = Mathf.FloorToInt(p.x);
				int y0 = Mathf.FloorToInt(p.y);
				int z0 = Mathf.FloorToInt(p.z);
				float fx = p.x - x0;
				float fy = p.y - y0;
				float fz = p.z - z0;
				fx = fx * fx * (3 - 2 * fx);
				fy = fy * fy * (3 - 2 * fy);
				fz = fz * fz * (3 - 2 * fz);
				float Corner(int dx, int dy, int dz) => Hash(x0 + dx, y0 + dy, z0 + dz, seed);
				float x00 = Mathf.Lerp(Corner(0, 0, 0), Corner(1, 0, 0), fx);
				float x10 = Mathf.Lerp(Corner(0, 1, 0), Corner(1, 1, 0), fx);
				float x01 = Mathf.Lerp(Corner(0, 0, 1), Corner(1, 0, 1), fx);
				float x11 = Mathf.Lerp(Corner(0, 1, 1), Corner(1, 1, 1), fx);
				return Mathf.Lerp(Mathf.Lerp(x00, x10, fy), Mathf.Lerp(x01, x11, fy), fz) * 2 - 1;
			}

			/// Three octaves, about -1..1
			public static float Fbm(Vector3 p, int seed)
			{
				float sum = 0f;
				float amplitude = 0.6f;
				for (int octave = 0; octave < 3; octave++)
				{
					sum += Value(p, seed + octave * 31) * amplitude;
					p *= 2.1f;
					amplitude *= 0.45f;
				}

				return sum;
			}
		}
	}
}
