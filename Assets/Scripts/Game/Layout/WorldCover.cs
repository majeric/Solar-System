using System.IO;
using HumbleAbode;
using UnityEngine;

namespace Layout
{
	/// What grows on a wood, wild or rock cell (the old world map's kinds)
	public enum Cover : byte
	{
		None,
		Rainforest,
		Mangrove,
		Bamboo,
		Evergreen,
		Beech,
		Oak,
		Pine,
		Birch,
		Coppice,
		Savanna,
		Scrub,
		Meadow,
		Heath,
		Bog,
		Tundra,
		Fell,
		Crag,
	}

	/// The woods and wild layer's settings, tunable in the World Layout window
	[System.Serializable]
	public struct CoverSettings
	{
		[Tooltip("Wetness (0 dry .. 1 wet) above which a place counts as wet: rainforest, beech, meadow, bog")]
		[Range(0, 1)] public float WetFrom;

		[Tooltip("Wetness below which a place counts as dry: bamboo, scrub, savanna, heath")]
		[Range(0, 1)] public float DryBelow;

		[Tooltip("Woods within this many reaches of a place are managed: coppice and hangers, kept by people")]
		[Range(0, 4)] public float ManagedWithin;

		[Tooltip("Wild ground at least this high (m above the sea) next to rock is fell")]
		[Range(0, 800)] public float FellFrom;

		public static CoverSettings Default => new CoverSettings { WetFrom = 0.6f, DryBelow = 0.35f, ManagedWithin = 1.5f, FellFrom = 250 };
	}

	/// Woods and wild: what grows on each wood, wild and rock cell, from its climate (the game's one climate table, as
	/// the land use's ground is from its slope): rainforest, mangrove on tropical shores, bamboo; evergreen woods in the
	/// warm band; beech where the temperate band is wet and oak where it is drier; pine and birch in the boreal; woods
	/// near a place's worked land managed as coppice. The wild: savanna and scrub where dry and warm, meadow and heath
	/// in the temperate, bog and tundra in the cold, fell high beside the rock. Nothing is completely wild: even the
	/// far woods read as looked after (docs/world-plan.md), which is the builder's to show
	public class WorldCover
	{
		private const int Magic = 0x56575048; // "HPWV"
		private const int Version = 1;

		public readonly CoverSettings Settings;
		public readonly Cover[] Covers;

		public WorldCover(CoverSettings settings, Cover[] covers)
		{
			Settings = settings;
			Covers = covers;
		}

		public static WorldCover Work(WorldCells cells, WorldShore shore, WorldClimate climate, WorldLandUse landUse, CoverSettings settings)
		{
			Cover[] covers = new Cover[cells.Count];
			for (int c = 0; c < cells.Count; c++)
			{
				float above = cells.Mean[c] - shore.Settings.SeaLevel;
				bool besideRock = false;
				for (int k = 0; k < cells.CornerCount(c); k++)
				{
					besideRock |= landUse.Uses[cells.Neighbour(c, k)] == LandUse.Rock;
				}
				covers[c] = CoverOf(landUse.Uses[c], climate.Bands[c], climate.Wetness[c], shore.Kinds[c] == CellKind.Shore, landUse.Reach[c], above, besideRock, settings);
			}
			return new WorldCover(settings, covers);
		}

		public static Cover CoverOf(LandUse use, ClimateBand band, float wetness, bool shore, float reach, float above, bool besideRock, CoverSettings settings)
		{
			bool wet = wetness >= settings.WetFrom;
			bool dry = wetness < settings.DryBelow;
			// (a kept meadow is a meadow whatever the climate: its flowers' colours say where it is)
			if (use == LandUse.Meadow)
			{
				return Cover.Meadow;
			}
			if (use == LandUse.Rock)
			{
				return Cover.Crag;
			}
			if (use == LandUse.Woodland)
			{
				if (reach <= settings.ManagedWithin && band != ClimateBand.Tropical)
				{
					return Cover.Coppice;
				}
				return band switch
				{
					ClimateBand.Tropical => shore && wet ? Cover.Mangrove : dry ? Cover.Bamboo : Cover.Rainforest,
					ClimateBand.Warm => Cover.Evergreen,
					ClimateBand.Temperate => wet ? Cover.Beech : Cover.Oak,
					ClimateBand.Boreal => wet ? Cover.Birch : Cover.Pine,
					_ => Cover.Birch,
				};
			}
			if (use == LandUse.Wild)
			{
				if (besideRock && above >= settings.FellFrom)
				{
					return Cover.Fell;
				}
				return band switch
				{
					ClimateBand.Tropical => dry ? Cover.Savanna : Cover.Rainforest,
					ClimateBand.Warm => dry ? Cover.Scrub : Cover.Savanna,
					ClimateBand.Temperate => wet ? Cover.Meadow : Cover.Heath,
					ClimateBand.Boreal => wet ? Cover.Bog : Cover.Heath,
					_ => Cover.Tundra,
				};
			}
			return Cover.None;
		}

		/// How many cells of each cover, in Cover's order
		public int[] Counts()
		{
			int[] counts = new int[System.Enum.GetValues(typeof(Cover)).Length];
			foreach (Cover cover in Covers)
			{
				counts[(int)cover]++;
			}
			return counts;
		}

		public byte[] ToBytes()
		{
			using MemoryStream stream = new MemoryStream();
			using BinaryWriter writer = new BinaryWriter(stream);
			writer.Write(Magic);
			writer.Write(Version);
			writer.Write(JsonUtility.ToJson(Settings));
			writer.Write(Covers.Length);
			foreach (Cover cover in Covers)
			{
				writer.Write((byte)cover);
			}
			writer.Flush();
			return stream.ToArray();
		}

		public static WorldCover FromBytes(byte[] bytes)
		{
			using MemoryStream stream = new MemoryStream(bytes);
			using BinaryReader reader = new BinaryReader(stream);
			if (reader.ReadInt32() != Magic)
			{
				throw new InvalidDataException("not a world cover file");
			}
			int version = reader.ReadInt32();
			if (version != Version)
			{
				throw new InvalidDataException($"world cover version {version}, expected {Version}: work it out again");
			}
			CoverSettings settings = JsonUtility.FromJson<CoverSettings>(reader.ReadString());
			Cover[] covers = new Cover[reader.ReadInt32()];
			for (int c = 0; c < covers.Length; c++)
			{
				covers[c] = (Cover)reader.ReadByte();
			}
			return new WorldCover(settings, covers);
		}
	}
}
