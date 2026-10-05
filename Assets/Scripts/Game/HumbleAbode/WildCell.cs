using System;
using UnityEngine;

namespace HumbleAbode
{
	/// A cell of the sphere for the wild: a cube-sphere face and a square on it. The faces use an equal-angle
	/// (tangent) mapping, so the cells are close to one size everywhere (within about a third). The index depends only
	/// on the direction, so the same cell always has the same seed and grows the same plants.
	public readonly struct WildCell : IEquatable<WildCell>
	{
		public readonly int face, i, j;

		public WildCell(int face, int i, int j)
		{
			this.face = face;
			this.i = i;
			this.j = j;
		}

		/// Cells along a face's edge, for cells about cellSize metres across on a sphere of this radius
		public static int PerFace(float radius, float cellSize) => Mathf.Max(1, Mathf.RoundToInt(radius * Mathf.PI / 2 / Mathf.Max(1, cellSize)));

		// Each face's outward normal and its two in-face axes (right-handed)
		private static readonly Vector3[] Normal = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
		private static readonly Vector3[] AxisU = { Vector3.forward, Vector3.back, Vector3.right, Vector3.right, Vector3.left, Vector3.right };
		private static readonly Vector3[] AxisV = { Vector3.up, Vector3.up, Vector3.forward, Vector3.back, Vector3.up, Vector3.up };

		/// The cell a direction (in the planet's frame) falls in
		public static WildCell Of(Vector3 direction, int perFace)
		{
			float ax = Mathf.Abs(direction.x);
			float ay = Mathf.Abs(direction.y);
			float az = Mathf.Abs(direction.z);
			int face;
			if (ax >= ay && ax >= az)
			{
				face = direction.x >= 0 ? 0 : 1;
			}
			else if (ay >= az)
			{
				face = direction.y >= 0 ? 2 : 3;
			}
			else
			{
				face = direction.z >= 0 ? 4 : 5;
			}

			float major = Vector3.Dot(direction, Normal[face]);
			float s = Mathf.Atan(Vector3.Dot(direction, AxisU[face]) / major) * 4 / Mathf.PI;
			float t = Mathf.Atan(Vector3.Dot(direction, AxisV[face]) / major) * 4 / Mathf.PI;
			int i = Mathf.Clamp(Mathf.FloorToInt((s + 1) / 2 * perFace), 0, perFace - 1);
			int j = Mathf.Clamp(Mathf.FloorToInt((t + 1) / 2 * perFace), 0, perFace - 1);
			return new WildCell(face, i, j);
		}

		/// A unit direction at (u, v) across the cell, each 0..1 (values outside reach into the neighbours)
		public Vector3 Direction(float u, float v, int perFace)
		{
			float s = (i + u) / perFace * 2 - 1;
			float t = (j + v) / perFace * 2 - 1;
			float a = Mathf.Tan(s * Mathf.PI / 4);
			float b = Mathf.Tan(t * Mathf.PI / 4);
			return (Normal[face] + AxisU[face] * a + AxisV[face] * b).normalized;
		}

		public Vector3 Centre(int perFace) => Direction(0.5f, 0.5f, perFace);

		/// The neighbour one step along i (di) or j (dj), across a face edge if need be
		public WildCell Step(int di, int dj, int perFace)
		{
			int ni = i + di;
			int nj = j + dj;
			if (ni >= 0 && ni < perFace && nj >= 0 && nj < perFace)
			{
				return new WildCell(face, ni, nj);
			}
			return Of(Direction(0.5f + di, 0.5f + dj, perFace), perFace);
		}

		/// The cell's area on a sphere of this radius (m²), from its corners
		public float Area(float radius, int perFace)
		{
			Vector3 c00 = Direction(0, 0, perFace) * radius;
			Vector3 c10 = Direction(1, 0, perFace) * radius;
			Vector3 c01 = Direction(0, 1, perFace) * radius;
			Vector3 c11 = Direction(1, 1, perFace) * radius;
			return (Vector3.Cross(c10 - c00, c01 - c00).magnitude + Vector3.Cross(c10 - c11, c01 - c11).magnitude) / 2;
		}

		/// A seed for this cell's random numbers, the same every run
		public uint Seed(int seed, int salt)
		{
			unchecked
			{
				uint h = (uint)seed ^ ((uint)face * 2654435761u) ^ ((uint)i * 73856093u) ^ ((uint)j * 19349663u) ^ ((uint)salt * 83492791u);
				h ^= h >> 16;
				h *= 0x7FEB352Du;
				h ^= h >> 15;
				h *= 0x846CA68Bu;
				h ^= h >> 16;
				return h == 0 ? 1u : h;
			}
		}

		public bool Equals(WildCell other) => face == other.face && i == other.i && j == other.j;
		public override bool Equals(object obj) => obj is WildCell other && Equals(other);
		public override int GetHashCode() => (face * 8191 + i) * 8191 + j;
		public override string ToString() => $"{face}/{i}/{j}";
	}

	/// A deterministic stream of random numbers (xorshift), seeded per cell
	public struct WildRandom
	{
		private uint _state;

		public WildRandom(uint seed)
		{
			_state = seed == 0 ? 1u : seed;
			Next();
		}

		public float Next()
		{
			unchecked
			{
				_state ^= _state << 13;
				_state ^= _state >> 17;
				_state ^= _state << 5;
				return (_state & 0xFFFFFF) / 16777216f;
			}
		}

		public float Range(float a, float b) => Mathf.Lerp(a, b, Next());

		public float Range(Vector2 range) => Mathf.Lerp(range.x, range.y, Next());
	}
}
