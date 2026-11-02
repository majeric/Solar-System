using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Layout
{
	/// The rivers layer's settings, tunable in the World Layout window
	[System.Serializable]
	public struct RiverSettings
	{
		/// How much gathered rain makes a river: wet hectares upstream (a cell's area times its wetness, added up)
		[Tooltip("How much gathered rain makes a river: wet hectares upstream (each cell's area times its wetness, added up). Lower makes more, smaller rivers")]
		[Range(2, 500)] public float RiverFrom;

		/// How deep a filled hollow must be to hold a lake (m): shallower ones are just flats the water crosses
		[Tooltip("How deep a filled hollow must be to hold a lake (m); shallower ones are flats the water crosses")]
		[Range(0.5f, 50)] public float LakeDepth;

		/// A river's width where it starts (m); it widens with the square root of its flow
		[Tooltip("A river's width where it starts (m); it widens with the square root of its flow")]
		[Range(1, 20)] public float SourceWidth;

		/// The shortest river kept (m): a branch shorter than this from its spring to where it joins another, a lake or
		/// the sea is left out, so rivers don't start out of nowhere a stone's throw from their end
		[Tooltip("The shortest river kept (m), from its spring to where it joins another, a lake or the sea; shorter branches are left out")]
		[Range(0, 5000)] public float ShortestRiver;

		public static RiverSettings Default => new RiverSettings { RiverFrom = 15, LakeDepth = 3, SourceWidth = 3, ShortestRiver = 1000 };

		public void Write(BinaryWriter writer)
		{
			writer.Write(RiverFrom);
			writer.Write(LakeDepth);
			writer.Write(SourceWidth);
			writer.Write(ShortestRiver);
		}

		public static RiverSettings Read(BinaryReader reader)
		{
			return new RiverSettings
			{
				RiverFrom = reader.ReadSingle(), LakeDepth = reader.ReadSingle(), SourceWidth = reader.ReadSingle(), ShortestRiver = reader.ReadSingle(),
			};
		}
	}

	/// Rivers and lakes from the ground, as most terrain generators do it: every hollow filled from the sea inward
	/// (priority-flood, Barnes et al. 2014) so each cell has a way down to the sea, hollows deeper than a set depth
	/// kept as lakes at the level they spill over, then each cell's rain (its area times its wetness) passed downhill
	/// and added up. Where enough has gathered there is a river, wider as its flow grows. On the cells: each one drains
	/// to one neighbour, the next step to the sea. Ground is a cell's lowest point (where its water goes)
	public class WorldRivers
	{
		private const int Magic = 0x52575048; // "HPWR"
		private const int Version = 2;

		public readonly RiverSettings Settings;

		/// The cell each cell drains to, or -1 for the sea and the shore (where water leaves the land)
		public readonly int[] Downstream;

		/// The water's level in each cell (m): its ground, or a lake's surface over it, rising a hair each step inland
		public readonly float[] Level;

		/// Wet hectares gathered by each cell, its own included
		public readonly float[] Flow;

		/// The lake each cell lies under, or -1
		public readonly int[] Lake;

		/// Each lake's surface (m)
		public float[] LakeSurface { get; private set; }

		/// The real lakes on the cells, once laid over the cells' own hollows (TakeRealLakes)
		private LakeCells realLakes;

		public WorldRivers(RiverSettings settings, int[] downstream, float[] level, float[] flow, int[] lake, float[] lakeSurface)
		{
			Settings = settings;
			Downstream = downstream;
			Level = level;
			Flow = flow;
			Lake = lake;
			LakeSurface = lakeSurface;
		}

		public int Count => Downstream.Length;

		/// The real lakes in place of the cells' own hollows, for everything that plans by the cell
		public void TakeRealLakes(LakeCells real)
		{
			realLakes = real;
			LakeSurface = real.Surfaces;
			for (int c = 0; c < Lake.Length; c++)
			{
				Lake[c] = real.Share[c] >= LakeCells.HoldsFrom ? real.Lake[c] : -1;
			}
		}

		/// The lake in a cell wet enough to keep towns and stations off, or -1
		public int WetLake(int cell) => realLakes == null ? Lake[cell] : realLakes.Share[cell] >= LakeCells.WetFrom ? realLakes.Lake[cell] : -1;

		/// The share of a cell under water
		public float WaterShare(int cell) => realLakes == null ? Lake[cell] >= 0 ? 1 : 0 : realLakes.Share[cell];

		/// Whether a cell carries a river (not under a lake)
		public bool IsRiver(int cell) => Flow[cell] >= Settings.RiverFrom && Lake[cell] < 0 && Downstream[cell] >= 0;

		/// A river's width in a cell (m)
		public float Width(int cell) => Settings.SourceWidth * Mathf.Sqrt(Flow[cell] / Settings.RiverFrom);

		/// Where rivers start: river cells no river flows into
		public int Sources()
		{
			bool[] fed = new bool[Count];
			for (int c = 0; c < Count; c++)
			{
				if (IsRiver(c) && Downstream[c] >= 0)
				{
					fed[Downstream[c]] = true;
				}
			}
			int sources = 0;
			for (int c = 0; c < Count; c++)
			{
				if (IsRiver(c) && !fed[c])
				{
					sources++;
				}
			}
			return sources;
		}

		/// Where rivers reach the sea: river cells draining into a shore or sea cell
		public int Mouths()
		{
			int mouths = 0;
			for (int c = 0; c < Count; c++)
			{
				if (IsRiver(c) && Downstream[Downstream[c]] < 0)
				{
					mouths++;
				}
			}
			return mouths;
		}

		public static WorldRivers Work(WorldCells cells, WorldShore shore, WorldClimate climate, RiverSettings settings)
		{
			int count = cells.Count;
			int[] downstream = new int[count];
			float[] level = new float[count];
			bool[] done = new bool[count];
			// A tiny rise per step inland, so filled flats still drain one way (m)
			const float rise = 0.001f;

			// Priority-flood: the sea and the shore first, then always the lowest cell not yet reached
			SortedSet<(float level, int cell)> open = new SortedSet<(float, int)>();
			for (int c = 0; c < count; c++)
			{
				downstream[c] = -1;
				if (shore.Kinds[c] != CellKind.Land)
				{
					level[c] = Mathf.Min(cells.Low[c], shore.Settings.SeaLevel);
					done[c] = true;
					open.Add((level[c], c));
				}
			}
			List<int> order = new List<int>(count);
			while (open.Count > 0)
			{
				(float here, int c) = open.Min;
				open.Remove(open.Min);
				order.Add(c);
				for (int k = 0; k < cells.CornerCount(c); k++)
				{
					int next = cells.Neighbour(c, k);
					if (done[next])
					{
						continue;
					}
					done[next] = true;
					level[next] = Mathf.Max(cells.Low[next], here + rise);
					downstream[next] = c;
					open.Add((level[next], next));
				}
			}

			// Lakes: hollows filled deeper than the lake depth, joined where they touch, at their highest water level
			int[] lake = new int[count];
			List<float> surfaces = new List<float>();
			for (int c = 0; c < count; c++)
			{
				lake[c] = -1;
			}
			for (int c = 0; c < count; c++)
			{
				if (lake[c] >= 0 || shore.Kinds[c] != CellKind.Land || level[c] - cells.Low[c] < settings.LakeDepth)
				{
					continue;
				}
				int id = surfaces.Count;
				float surface = level[c];
				Queue<int> queue = new Queue<int>();
				queue.Enqueue(c);
				lake[c] = id;
				while (queue.Count > 0)
				{
					int here = queue.Dequeue();
					surface = Mathf.Max(surface, level[here]);
					for (int k = 0; k < cells.CornerCount(here); k++)
					{
						int next = cells.Neighbour(here, k);
						if (lake[next] < 0 && shore.Kinds[next] == CellKind.Land && level[next] - cells.Low[next] >= settings.LakeDepth)
						{
							lake[next] = id;
							queue.Enqueue(next);
						}
					}
				}
				surfaces.Add(surface);
			}

			// Flow: each cell's own rain, then everything passed downhill, highest water first
			float[] flow = new float[count];
			for (int c = 0; c < count; c++)
			{
				flow[c] = shore.Kinds[c] == CellKind.Land ? cells.Area[c] / 10000 * climate.Wetness[c] : 0;
			}
			for (int i = order.Count - 1; i >= 0; i--)
			{
				int c = order[i];
				if (downstream[c] >= 0)
				{
					flow[downstream[c]] += flow[c];
				}
			}
			return new WorldRivers(settings, downstream, level, flow, lake, surfaces.ToArray());
		}

		public byte[] ToBytes()
		{
			using MemoryStream stream = new MemoryStream();
			using BinaryWriter writer = new BinaryWriter(stream);
			writer.Write(Magic);
			writer.Write(Version);
			Settings.Write(writer);
			writer.Write(Count);
			for (int c = 0; c < Count; c++)
			{
				writer.Write(Downstream[c]);
				writer.Write(Level[c]);
				writer.Write(Flow[c]);
				writer.Write(Lake[c]);
			}
			writer.Write(LakeSurface.Length);
			foreach (float surface in LakeSurface)
			{
				writer.Write(surface);
			}
			writer.Flush();
			return stream.ToArray();
		}

		public static WorldRivers FromBytes(byte[] bytes)
		{
			using MemoryStream stream = new MemoryStream(bytes);
			using BinaryReader reader = new BinaryReader(stream);
			if (reader.ReadInt32() != Magic)
			{
				throw new InvalidDataException("not a world rivers file");
			}
			int version = reader.ReadInt32();
			if (version != Version)
			{
				throw new InvalidDataException($"world rivers version {version}, expected {Version}: work them out again");
			}
			RiverSettings settings = RiverSettings.Read(reader);
			int count = reader.ReadInt32();
			int[] downstream = new int[count];
			float[] level = new float[count];
			float[] flow = new float[count];
			int[] lake = new int[count];
			for (int c = 0; c < count; c++)
			{
				downstream[c] = reader.ReadInt32();
				level[c] = reader.ReadSingle();
				flow[c] = reader.ReadSingle();
				lake[c] = reader.ReadInt32();
			}
			float[] surfaces = new float[reader.ReadInt32()];
			for (int i = 0; i < surfaces.Length; i++)
			{
				surfaces[i] = reader.ReadSingle();
			}
			return new WorldRivers(settings, downstream, level, flow, lake, surfaces);
		}
	}
}
