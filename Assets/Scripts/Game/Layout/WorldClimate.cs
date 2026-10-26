using System.Collections.Generic;
using System.IO;
using HumbleAbode;
using UnityEngine;

namespace Layout
{
	/// The climate layer: each cell's climate from the game's one climate table (HumbleAbode.Climate, which the wild
	/// planting and the ground's colouring read too), so the plan and the planted world agree. Latitude from the
	/// spin axis made colder by height above the sea, wetness from latitude and from how far the cell lies from the
	/// sea, measured across the cells from the shore inward, and the polar ice
	public class WorldClimate
	{
		private const int Magic = 0x4B575048; // "HPWK"
		private const int Version = 1;

		/// The band with most weight in each cell
		public readonly ClimateBand[] Bands;

		/// 0 dry .. 1 wet
		public readonly float[] Wetness;

		/// 0 .. 1: under the polar ice
		public readonly float[] Ice;

		/// How far each cell's seed lies from the sea (m) across the cells: 0 for shore and sea cells
		public readonly float[] SeaDistance;

		public WorldClimate(ClimateBand[] bands, float[] wetness, float[] ice, float[] seaDistance)
		{
			Bands = bands;
			Wetness = wetness;
			Ice = ice;
			SeaDistance = seaDistance;
		}

		public static WorldClimate Work(WorldCells cells, WorldShore shore, ClimateSettings settings)
		{
			float[] distance = SeaDistances(cells, shore);
			ClimateBand[] bands = new ClimateBand[cells.Count];
			float[] wetness = new float[cells.Count];
			float[] ice = new float[cells.Count];
			for (int c = 0; c < cells.Count; c++)
			{
				float above = Mathf.Max(0, cells.Mean[c] - shore.Settings.SeaLevel);
				ClimateSample sample = Climate.Sample(cells.Seeds[c], above, distance[c], settings);
				bands[c] = sample.Dominant;
				wetness[c] = sample.wetness;
				ice[c] = sample.ice;
			}
			return new WorldClimate(bands, wetness, ice, distance);
		}

		/// Each cell's distance from the sea (m), along the cells from the nearest shore or sea cell: Dijkstra over the
		/// neighbours, each step the distance between their seeds
		public static float[] SeaDistances(WorldCells cells, WorldShore shore)
		{
			float[] distance = new float[cells.Count];
			SortedSet<(float distance, int cell)> open = new SortedSet<(float, int)>();
			for (int c = 0; c < cells.Count; c++)
			{
				distance[c] = shore.Kinds[c] == CellKind.Land ? float.PositiveInfinity : 0;
				if (distance[c] == 0)
				{
					open.Add((0, c));
				}
			}
			while (open.Count > 0)
			{
				(float d, int c) = open.Min;
				open.Remove(open.Min);
				for (int k = 0; k < cells.CornerCount(c); k++)
				{
					int next = cells.Neighbour(c, k);
					float through = d + Vector3.Distance(cells.Seeds[c], cells.Seeds[next]);
					if (through < distance[next])
					{
						if (!float.IsPositiveInfinity(distance[next]))
						{
							open.Remove((distance[next], next));
						}
						distance[next] = through;
						open.Add((through, next));
					}
				}
			}
			return distance;
		}

		/// How many cells of each band (land and shore only), in ClimateBand's order
		public int[] Counts(WorldShore shore)
		{
			int[] counts = new int[5];
			for (int c = 0; c < Bands.Length; c++)
			{
				if (shore.Kinds[c] == CellKind.Land || shore.Kinds[c] == CellKind.Shore)
				{
					counts[(int)Bands[c]]++;
				}
			}
			return counts;
		}

		public byte[] ToBytes()
		{
			using MemoryStream stream = new MemoryStream();
			using BinaryWriter writer = new BinaryWriter(stream);
			writer.Write(Magic);
			writer.Write(Version);
			writer.Write(Bands.Length);
			for (int c = 0; c < Bands.Length; c++)
			{
				writer.Write((byte)Bands[c]);
				writer.Write(Wetness[c]);
				writer.Write(Ice[c]);
				writer.Write(SeaDistance[c]);
			}
			writer.Flush();
			return stream.ToArray();
		}

		public static WorldClimate FromBytes(byte[] bytes)
		{
			using MemoryStream stream = new MemoryStream(bytes);
			using BinaryReader reader = new BinaryReader(stream);
			if (reader.ReadInt32() != Magic)
			{
				throw new InvalidDataException("not a world climate file");
			}
			int version = reader.ReadInt32();
			if (version != Version)
			{
				throw new InvalidDataException($"world climate version {version}, expected {Version}: work it out again");
			}
			int count = reader.ReadInt32();
			ClimateBand[] bands = new ClimateBand[count];
			float[] wetness = new float[count];
			float[] ice = new float[count];
			float[] distance = new float[count];
			for (int c = 0; c < count; c++)
			{
				bands[c] = (ClimateBand)reader.ReadByte();
				wetness[c] = reader.ReadSingle();
				ice[c] = reader.ReadSingle();
				distance[c] = reader.ReadSingle();
			}
			return new WorldClimate(bands, wetness, ice, distance);
		}
	}
}
