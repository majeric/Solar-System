using System.IO;
using UnityEngine;

namespace FairWeather
{
	/// A field over the whole ring floor in ring space, stored per chunk: CellsAlong x CellsAcross cells per chunk
	/// (about 2 m), with vertices on both edges so each chunk stands alone
	public class RingGrid
	{
		public const int CellsAlong = 48;
		public const int CellsAcross = 200;
		public const int VertsAlong = CellsAlong + 1;
		public const int VertsAcross = CellsAcross + 1;
		public static float CellAlong => RingSpace.ChunkLength / CellsAlong;
		public static float CellAcross => 2 * RingSpace.HalfWidth / CellsAcross;

		public readonly float[][] Chunks = new float[RingSpace.Chunks][];

		public float[] Chunk(int chunk) => Chunks[chunk] ??= new float[VertsAlong * VertsAcross];

		public static float S(int chunk, int i) => RingSpace.ChunkStart(chunk) + i * CellAlong;
		public static float A(int j) => -RingSpace.HalfWidth + j * CellAcross;

		public void Set(int chunk, int i, int j, float value) => Chunk(chunk)[i * VertsAcross + j] = value;
		public float Get(int chunk, int i, int j) => Chunk(chunk)[i * VertsAcross + j];

		/// Bilinear sample at any ring-space point
		public float Sample(float s, float a)
		{
			s = RingSpace.Wrap(s);
			var chunk = RingSpace.ChunkOf(s);
			var fi = (s - RingSpace.ChunkStart(chunk)) / CellAlong;
			var fj = (Mathf.Clamp(a, -RingSpace.HalfWidth, RingSpace.HalfWidth) + RingSpace.HalfWidth) / CellAcross;
			var i = Mathf.Clamp((int)fi, 0, CellsAlong - 1);
			var j = Mathf.Clamp((int)fj, 0, CellsAcross - 1);
			var ti = Mathf.Clamp01(fi - i);
			var tj = Mathf.Clamp01(fj - j);
			var data = Chunk(chunk);
			var v00 = data[i * VertsAcross + j];
			var v01 = data[i * VertsAcross + j + 1];
			var v10 = data[(i + 1) * VertsAcross + j];
			var v11 = data[(i + 1) * VertsAcross + j + 1];
			return Mathf.Lerp(Mathf.Lerp(v00, v01, tj), Mathf.Lerp(v10, v11, tj), ti);
		}

		/// Colours are stored in a grid as their four bytes, reinterpreted as a float (not interpolated)
		public static float PackColour(Color32 c) => System.BitConverter.Int32BitsToSingle(c.r | (c.g << 8) | (c.b << 16) | (c.a << 24));

		public static Color32 UnpackColour(float f)
		{
			var bits = System.BitConverter.SingleToInt32Bits(f);
			return new Color32((byte)bits, (byte)(bits >> 8), (byte)(bits >> 16), (byte)(bits >> 24));
		}

		public void Save(string path)
		{
			using var writer = new BinaryWriter(File.Create(path));
			writer.Write(VertsAlong);
			writer.Write(VertsAcross);
			for (var c = 0; c < RingSpace.Chunks; c++)
			{
				var data = Chunk(c);
				foreach (var v in data)
				{
					writer.Write(v);
				}
			}
		}

		public static RingGrid Load(string path) => File.Exists(path) ? Load(File.ReadAllBytes(path)) : null;

		public static RingGrid Load(byte[] bytes)
		{
			if (bytes == null || bytes.Length < 8)
			{
				return null;
			}
			using var reader = new BinaryReader(new MemoryStream(bytes));
			if (reader.ReadInt32() != VertsAlong || reader.ReadInt32() != VertsAcross)
			{
				return null;
			}
			var grid = new RingGrid();
			for (var c = 0; c < RingSpace.Chunks; c++)
			{
				var data = grid.Chunk(c);
				for (var k = 0; k < data.Length; k++)
				{
					data[k] = reader.ReadSingle();
				}
			}

			return grid;
		}
	}

}
