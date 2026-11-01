using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Layout
{
	/// The world's cells: a Voronoi patchwork over the whole body, land and sea alike, each cell what it contains
	/// (docs/world-plan.md). Grid-agnostic: seeds and corners are points on the base surface in the body's own frame
	/// (m), built by a shape's own maker (SphereVoronoi for a planet). Each cell's corners run round it in order, and
	/// its edge k (from corner k to corner k + 1) borders neighbour k. Every corner is shared by exactly three cells.
	public class WorldCells
	{
		private const int Magic = 0x43575048; // "HPWC"
		private const int Version = 1;

		/// How the cells were made: size (m across, the square root of the mean area), irregularity (0 an even
		/// lattice, 1 fully jittered), relaxation passes, and the random seed
		public readonly CellSettings Settings;

		/// The shape the cells lie on. Not in the file: a ring's baker sets it
		public ISurface Surface = SphereSurface.Instance;

		/// Each cell's seed point
		public readonly Vector3[] Seeds;

		/// Every corner, shared by the three cells round it
		public readonly Vector3[] Corners;

		/// Cell c's corners and neighbours are at [Start[c], Start[c + 1])
		public readonly int[] Start;
		public readonly int[] CellCorners;
		public readonly int[] Neighbours;

		/// Each cell's area (m²) and its ground's lowest, mean and highest height (m), from the height query
		public float[] Area;
		public float[] Low;
		public float[] Mean;
		public float[] High;

		private SeedIndex index;

		public WorldCells(CellSettings settings, Vector3[] seeds, Vector3[] corners, int[] start, int[] cellCorners, int[] neighbours)
		{
			Settings = settings;
			Seeds = seeds;
			Corners = corners;
			Start = start;
			CellCorners = cellCorners;
			Neighbours = neighbours;
		}

		public int Count => Seeds.Length;

		public int CornerCount(int cell) => Start[cell + 1] - Start[cell];

		public Vector3 Corner(int cell, int k) => Corners[CellCorners[Start[cell] + k]];

		public int Neighbour(int cell, int k) => Neighbours[Start[cell] + k];

		/// The cell a point is in: its nearest seed
		public int CellAt(Vector3 point)
		{
			return Index.Nearest(point, out float _, out int _, out float _);
		}

		/// The cell a point is in, and how far it lies inside from the nearest edge, roughly (half the difference of its
		/// two nearest seeds' distances; exact where the two seeds face each other square on): for drawing edges
		public int CellAt(Vector3 point, out float fromEdge)
		{
			int cell = Index.Nearest(point, out float nearest, out int _, out float second);
			fromEdge = (second - nearest) / 2;
			return cell;
		}

		private SeedIndex Index => index ??= new SeedIndex(Seeds, Settings.Size * 2);

		/// Reads the ground under every cell from the heights: its area, and its lowest, mean and highest height over
		/// its seed, its corners and the points halfway out to them
		public void MeasureGround(WorldHeights heights)
		{
			Area = new float[Count];
			Low = new float[Count];
			Mean = new float[Count];
			High = new float[Count];
			System.Threading.Tasks.Parallel.For(0, Count, c =>
			{
				Vector3 seed = Seeds[c];
				int corners = CornerCount(c);
				float area = 0;
				float low = heights.HeightAt(seed);
				float high = low;
				float sum = low;
				int samples = 1;
				for (int k = 0; k < corners; k++)
				{
					Vector3 a = Corner(c, k);
					Vector3 b = Corner(c, (k + 1) % corners);
					area += Vector3.Cross(a - seed, b - seed).magnitude / 2;
					foreach (Vector3 p in new[] { a, (seed + a) / 2 })
					{
						float h = heights.HeightAt(p);
						low = Mathf.Min(low, h);
						high = Mathf.Max(high, h);
						sum += h;
						samples++;
					}
				}
				Area[c] = area;
				Low[c] = low;
				Mean[c] = sum / samples;
				High[c] = high;
			});
		}

		public byte[] ToBytes()
		{
			using MemoryStream stream = new MemoryStream();
			using BinaryWriter writer = new BinaryWriter(stream);
			writer.Write(Magic);
			writer.Write(Version);
			Settings.Write(writer);
			WritePoints(writer, Seeds);
			WritePoints(writer, Corners);
			WriteInts(writer, Start);
			WriteInts(writer, CellCorners);
			WriteInts(writer, Neighbours);
			bool measured = Area != null;
			writer.Write(measured);
			if (measured)
			{
				foreach (float[] values in new[] { Area, Low, Mean, High })
				{
					foreach (float v in values)
					{
						writer.Write(v);
					}
				}
			}
			writer.Flush();
			return stream.ToArray();
		}

		public static WorldCells FromBytes(byte[] bytes)
		{
			using MemoryStream stream = new MemoryStream(bytes);
			using BinaryReader reader = new BinaryReader(stream);
			if (reader.ReadInt32() != Magic)
			{
				throw new InvalidDataException("not a world cells file");
			}
			int version = reader.ReadInt32();
			if (version != Version)
			{
				throw new InvalidDataException($"world cells version {version}, expected {Version}: make them again");
			}
			CellSettings settings = CellSettings.Read(reader);
			WorldCells cells = new WorldCells(settings, ReadPoints(reader), ReadPoints(reader), ReadInts(reader), ReadInts(reader), ReadInts(reader));
			if (reader.ReadBoolean())
			{
				float[][] values = new float[4][];
				for (int i = 0; i < 4; i++)
				{
					values[i] = new float[cells.Count];
					for (int c = 0; c < cells.Count; c++)
					{
						values[i][c] = reader.ReadSingle();
					}
				}
				cells.Area = values[0];
				cells.Low = values[1];
				cells.Mean = values[2];
				cells.High = values[3];
			}
			return cells;
		}

		private static void WritePoints(BinaryWriter writer, Vector3[] points)
		{
			writer.Write(points.Length);
			foreach (Vector3 p in points)
			{
				writer.Write(p.x);
				writer.Write(p.y);
				writer.Write(p.z);
			}
		}

		private static Vector3[] ReadPoints(BinaryReader reader)
		{
			Vector3[] points = new Vector3[reader.ReadInt32()];
			for (int i = 0; i < points.Length; i++)
			{
				points[i] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
			}
			return points;
		}

		private static void WriteInts(BinaryWriter writer, int[] values)
		{
			writer.Write(values.Length);
			foreach (int v in values)
			{
				writer.Write(v);
			}
		}

		private static int[] ReadInts(BinaryReader reader)
		{
			int[] values = new int[reader.ReadInt32()];
			for (int i = 0; i < values.Length; i++)
			{
				values[i] = reader.ReadInt32();
			}
			return values;
		}
	}

	/// The cells' settings, tunable in the World Layout window
	[System.Serializable]
	public struct CellSettings
	{
		/// Metres across: the square root of a cell's mean area (150 m is about 2.25 ha)
		[Tooltip("Metres across: the square root of a cell's mean area (150 m is about 2.25 ha)")]
		[Range(50, 500)] public float Size;

		/// 0 an even lattice of seeds, 1 each seed nudged up to a whole cell's width
		[Tooltip("0 an even lattice of seeds; 1 each seed nudged up to a whole cell's width")]
		[Range(0, 1)] public float Irregularity;

		/// Passes of Lloyd's relaxation, each moving every seed to its cell's centre: evens the sizes out
		[Tooltip("Passes moving each seed to its cell's centre: evens the sizes out")]
		[Range(0, 5)] public int Relaxation;

		[Tooltip("The random seed: another number, another patchwork")]
		public int Seed;

		public static CellSettings Default => new CellSettings { Size = 150, Irregularity = 0.6f, Relaxation = 1, Seed = 1 };

		public void Write(BinaryWriter writer)
		{
			writer.Write(Size);
			writer.Write(Irregularity);
			writer.Write(Relaxation);
			writer.Write(Seed);
		}

		public static CellSettings Read(BinaryReader reader)
		{
			return new CellSettings { Size = reader.ReadSingle(), Irregularity = reader.ReadSingle(), Relaxation = reader.ReadInt32(), Seed = reader.ReadInt32() };
		}
	}

	/// Points hashed into a grid of boxes, for the nearest of them to any point (the boxes at least as big as the
	/// furthest any point lies from its nearest seed, so the box round a point and its neighbours always hold it)
	public class SeedIndex
	{
		private readonly Vector3[] points;
		private readonly float box;
		private readonly Dictionary<long, List<int>> boxes = new Dictionary<long, List<int>>();

		public SeedIndex(Vector3[] points, float box)
		{
			this.points = points;
			this.box = box;
			for (int i = 0; i < points.Length; i++)
			{
				long key = Key(Cell(points[i].x), Cell(points[i].y), Cell(points[i].z));
				if (!boxes.TryGetValue(key, out List<int> list))
				{
					list = new List<int>();
					boxes[key] = list;
				}
				list.Add(i);
			}
		}

		/// The nearest point and the second nearest, with their distances
		public int Nearest(Vector3 point, out float nearest, out int second, out float secondDistance)
		{
			int best = -1;
			second = -1;
			float bestSq = float.PositiveInfinity;
			float secondSq = float.PositiveInfinity;
			int cx = Cell(point.x);
			int cy = Cell(point.y);
			int cz = Cell(point.z);
			for (int x = cx - 1; x <= cx + 1; x++)
			{
				for (int y = cy - 1; y <= cy + 1; y++)
				{
					for (int z = cz - 1; z <= cz + 1; z++)
					{
						if (!boxes.TryGetValue(Key(x, y, z), out List<int> list))
						{
							continue;
						}
						foreach (int i in list)
						{
							float d = (points[i] - point).sqrMagnitude;
							if (d < bestSq)
							{
								second = best;
								secondSq = bestSq;
								best = i;
								bestSq = d;
							}
							else if (d < secondSq)
							{
								second = i;
								secondSq = d;
							}
						}
					}
				}
			}
			nearest = Mathf.Sqrt(bestSq);
			secondDistance = Mathf.Sqrt(secondSq);
			return best;
		}

		/// Every point within a distance of a point
		public void Within(Vector3 point, float distance, List<int> found)
		{
			found.Clear();
			int reach = Mathf.CeilToInt(distance / box);
			int cx = Cell(point.x);
			int cy = Cell(point.y);
			int cz = Cell(point.z);
			float sq = distance * distance;
			for (int x = cx - reach; x <= cx + reach; x++)
			{
				for (int y = cy - reach; y <= cy + reach; y++)
				{
					for (int z = cz - reach; z <= cz + reach; z++)
					{
						if (!boxes.TryGetValue(Key(x, y, z), out List<int> list))
						{
							continue;
						}
						foreach (int i in list)
						{
							if ((points[i] - point).sqrMagnitude <= sq)
							{
								found.Add(i);
							}
						}
					}
				}
			}
		}

		private int Cell(float v) => Mathf.FloorToInt(v / box);

		private static long Key(int x, int y, int z) => ((long)(x & 0x1FFFFF) << 42) | ((long)(y & 0x1FFFFF) << 21) | (long)(z & 0x1FFFFF);
	}
}
