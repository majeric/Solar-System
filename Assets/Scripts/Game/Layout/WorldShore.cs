using System.IO;
using UnityEngine;

namespace Layout
{
	/// What a cell is, by the water: wholly above the sea, crossed by the coast, under the sea, or under deep sea
	public enum CellKind : byte
	{
		Land,
		Shore,
		Sea,
		DeepSea,
	}

	/// The shoreline layer's settings, tunable in the World Layout window
	[System.Serializable]
	public struct ShoreSettings
	{
		/// The sea's height (m above the radius): the planet's own ocean, which the window keeps in step
		[Tooltip("The sea's height (m above the radius); the World Layout window sets the planet's own ocean to it")]
		public float SeaLevel;

		/// How far a sea cell's mean ground lies under the sea before it counts as deep sea (m)
		[Tooltip("How far under the sea a cell's mean ground lies before it counts as deep sea (m)")]
		[Range(5, 400)] public float DeepBelow;

		public void Write(BinaryWriter writer)
		{
			writer.Write(SeaLevel);
			writer.Write(DeepBelow);
		}

		public static ShoreSettings Read(BinaryReader reader)
		{
			return new ShoreSettings { SeaLevel = reader.ReadSingle(), DeepBelow = reader.ReadSingle() };
		}
	}

	/// The shoreline: every cell labelled by the sea against its ground (WorldCells.MeasureGround). Cells stay whole
	/// (Majeric, 2026-10-25): the coast runs through the shore cells rather than cutting them. A land cell never
	/// borders a sea cell, since neighbours share their corners and so the heights read there
	public class WorldShore
	{
		private const int Magic = 0x53575048; // "HPWS"
		private const int Version = 1;

		public readonly ShoreSettings Settings;
		public readonly CellKind[] Kinds;

		public WorldShore(ShoreSettings settings, CellKind[] kinds)
		{
			Settings = settings;
			Kinds = kinds;
		}

		public static WorldShore Label(WorldCells cells, ShoreSettings settings)
		{
			CellKind[] kinds = new CellKind[cells.Count];
			for (int c = 0; c < cells.Count; c++)
			{
				kinds[c] = KindOf(cells.Low[c], cells.Mean[c], cells.High[c], settings);
			}
			return new WorldShore(settings, kinds);
		}

		public static CellKind KindOf(float low, float mean, float high, ShoreSettings settings)
		{
			if (low > settings.SeaLevel)
			{
				return CellKind.Land;
			}
			if (high > settings.SeaLevel)
			{
				return CellKind.Shore;
			}
			return settings.SeaLevel - mean > settings.DeepBelow ? CellKind.DeepSea : CellKind.Sea;
		}

		/// How many cells of each kind, in CellKind's order
		public int[] Counts()
		{
			int[] counts = new int[4];
			foreach (CellKind kind in Kinds)
			{
				counts[(int)kind]++;
			}
			return counts;
		}

		public byte[] ToBytes()
		{
			using MemoryStream stream = new MemoryStream();
			using BinaryWriter writer = new BinaryWriter(stream);
			writer.Write(Magic);
			writer.Write(Version);
			Settings.Write(writer);
			writer.Write(Kinds.Length);
			foreach (CellKind kind in Kinds)
			{
				writer.Write((byte)kind);
			}
			writer.Flush();
			return stream.ToArray();
		}

		public static WorldShore FromBytes(byte[] bytes)
		{
			using MemoryStream stream = new MemoryStream(bytes);
			using BinaryReader reader = new BinaryReader(stream);
			if (reader.ReadInt32() != Magic)
			{
				throw new InvalidDataException("not a world shore file");
			}
			int version = reader.ReadInt32();
			if (version != Version)
			{
				throw new InvalidDataException($"world shore version {version}, expected {Version}: label again");
			}
			ShoreSettings settings = ShoreSettings.Read(reader);
			CellKind[] kinds = new CellKind[reader.ReadInt32()];
			for (int i = 0; i < kinds.Length; i++)
			{
				kinds[i] = (CellKind)reader.ReadByte();
			}
			return new WorldShore(settings, kinds);
		}
	}
}
