using UnityEngine;

namespace GeometryNodes
{
	/// Deterministic randomness from integer hashes, so a graph gives the same result on every machine and every
	/// evaluation: no System.Random state to drift.
	public static class GeoRandom
	{
		public static uint Hash(uint x)
		{
			x ^= x >> 16;
			x *= 0x7feb352dU;
			x ^= x >> 15;
			x *= 0x846ca68bU;
			x ^= x >> 16;
			return x;
		}

		public static uint Hash(int a, int b) => Hash(unchecked((uint)a * 0x9E3779B1U) ^ Hash(unchecked((uint)b + 0x632BE5ABU)));
		public static uint Hash(int a, int b, int c) => Hash(Hash(a, b) ^ Hash(unchecked((uint)c + 0x1B873593U)));

		/// A float in [0, 1) from an element id and a seed
		public static float Value(int id, int seed, int salt = 0) => (Hash(id, seed, salt) & 0xFFFFFF) / 16777216f;

		public static float Range(int id, int seed, float min, float max, int salt = 0) => min + (max - min) * Value(id, seed, salt);

		public static Vector3 Vector(int id, int seed, Vector3 min, Vector3 max)
		{
			return new Vector3(Range(id, seed, min.x, max.x, 1), Range(id, seed, min.y, max.y, 2), Range(id, seed, min.z, max.z, 3));
		}

		/// A stateful stream for algorithms that need a sequence (Poisson sampling), still seeded by an integer
		public struct Stream
		{
			private uint _state;
			public Stream(int seed) => _state = Hash(unchecked((uint)seed) + 0x9E3779B9U);

			public uint Next()
			{
				_state = Hash(_state + 0x9E3779B9U);
				return _state;
			}

			public float Value() => (Next() & 0xFFFFFF) / 16777216f;
			public float Range(float min, float max) => min + (max - min) * Value();
			public int Int(int maxExclusive) => maxExclusive <= 0 ? 0 : (int)(Next() % (uint)maxExclusive);
		}
	}

	/// 3D gradient noise (Perlin) with fractal sums, in code so it's the same everywhere
	public static class Noise
	{
		private static readonly Vector3[] Gradients =
		{
			new(1, 1, 0), new(-1, 1, 0), new(1, -1, 0), new(-1, -1, 0), new(1, 0, 1), new(-1, 0, 1), new(1, 0, -1), new(-1, 0, -1),
			new(0, 1, 1), new(0, -1, 1), new(0, 1, -1), new(0, -1, -1), new(1, 1, 0), new(-1, 1, 0), new(0, -1, 1), new(0, -1, -1),
		};

		private static float Fade(float t) => t * t * t * (t * (t * 6 - 15) + 10);

		private static float Grad(int x, int y, int z, float dx, float dy, float dz)
		{
			var g = Gradients[GeoRandom.Hash(x, y, z) & 15];
			return g.x * dx + g.y * dy + g.z * dz;
		}

		/// Perlin noise in [-1, 1] (roughly)
		public static float Perlin(Vector3 p)
		{
			var x0 = Mathf.FloorToInt(p.x);
			var y0 = Mathf.FloorToInt(p.y);
			var z0 = Mathf.FloorToInt(p.z);
			var dx = p.x - x0;
			var dy = p.y - y0;
			var dz = p.z - z0;
			var u = Fade(dx);
			var v = Fade(dy);
			var w = Fade(dz);
			var n000 = Grad(x0, y0, z0, dx, dy, dz);
			var n100 = Grad(x0 + 1, y0, z0, dx - 1, dy, dz);
			var n010 = Grad(x0, y0 + 1, z0, dx, dy - 1, dz);
			var n110 = Grad(x0 + 1, y0 + 1, z0, dx - 1, dy - 1, dz);
			var n001 = Grad(x0, y0, z0 + 1, dx, dy, dz - 1);
			var n101 = Grad(x0 + 1, y0, z0 + 1, dx - 1, dy, dz - 1);
			var n011 = Grad(x0, y0 + 1, z0 + 1, dx, dy - 1, dz - 1);
			var n111 = Grad(x0 + 1, y0 + 1, z0 + 1, dx - 1, dy - 1, dz - 1);
			var x00 = Mathf.Lerp(n000, n100, u);
			var x10 = Mathf.Lerp(n010, n110, u);
			var x01 = Mathf.Lerp(n001, n101, u);
			var x11 = Mathf.Lerp(n011, n111, u);
			var y0v = Mathf.Lerp(x00, x10, v);
			var y1v = Mathf.Lerp(x01, x11, v);
			return Mathf.Lerp(y0v, y1v, w);
		}

		/// Fractal noise in [0, 1], as Blender's Noise Texture: detail octaves, roughness as the gain
		public static float Fractal(Vector3 p, float detail, float roughness, float lacunarity = 2)
		{
			var sum = 0f;
			var amp = 1f;
			var norm = 0f;
			var octaves = Mathf.Clamp(Mathf.FloorToInt(detail), 0, 15);
			var rest = detail - octaves;
			for (var i = 0; i <= octaves; i++)
			{
				var a = i == octaves ? amp * rest : amp;
				if (a <= 0)
				{
					break;
				}
				sum += Perlin(p) * a;
				norm += a;
				amp *= roughness;
				p *= lacunarity;
			}

			return norm > 0 ? sum / norm * 0.5f + 0.5f : 0.5f;
		}
	}
}
