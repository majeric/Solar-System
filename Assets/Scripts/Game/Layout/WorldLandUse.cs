using System.Collections.Generic;
using System.IO;
using HumbleAbode;
using UnityEngine;

namespace Layout
{
	/// What a cell is used for. A cell's use is what it contains (a farm or two, a copse), not what fills it; only
	/// settlements fill their cells
	public enum LandUse : byte
	{
		Settlement,
		Gardens,
		Fields,
		Orchards,
		Terraces,
		Pasture,
		RoughPasture,
		Woodland,
		Wild,
		Rock,
		Ice,
		Lake,
		Sea,

		/// A solar array or a couple of wind turbines among planting (EnergyGardens). After Sea: the files hold these as bytes
		EnergyGardens,

		/// A kept meadow (Meadows): the outer half of each place's worked land, given back to grass and wildflowers (Majeric,
		/// 2026-11-04: "Let's cut the farmed landscape in half and replace those removed ones with more meadows")
		Meadow,
	}

	/// The land use layer's settings, tunable in the World Layout window
	[System.Serializable]
	public struct LandUseSettings
	{
		[Tooltip("How far a village's worked land reaches (m); towns and cities reach further, by the square root of their size")]
		[Range(100, 1500)] public float VillageReach;

		[Tooltip("The gardens and allotments: this share of a place's reach, next to its houses")]
		[Range(0, 0.5f)] public float GardenShare;

		[Tooltip("Rough pasture and managed woods carry on out to this many times a place's reach; beyond is wild")]
		[Range(1, 5)] public float RoughReach;

		[Tooltip("Fields only on ground gentler than this (degrees across a cell)")]
		[Range(2, 20)] public float FieldSlope;

		[Tooltip("Pasture and orchards up to this slope (degrees)")]
		[Range(5, 30)] public float PastureSlope;

		[Tooltip("Terraces up to this slope (degrees); steeper worked ground is woodland")]
		[Range(10, 45)] public float TerraceSlope;

		[Tooltip("Wild ground steeper than this (degrees) is bare rock and fell")]
		[Range(20, 60)] public float RockSlope;

		[Tooltip("How much climbing costs against distance when measuring how far a cell is from its place: hills push farms back")]
		[Range(0, 10)] public float ClimbCost;

		[Tooltip("The random seed, for which slopes are orchards rather than pasture")]
		public int Seed;

		public static LandUseSettings Default => new LandUseSettings
		{
			VillageReach = 400, GardenShare = 0.2f, RoughReach = 2.2f, FieldSlope = 10, PastureSlope = 20, TerraceSlope = 30, RockSlope = 50, ClimbCost = 2, Seed = 1,
		};
	}

	/// Land use: fields as the extension of each settlement, taking more room than it does and grading outward, as
	/// the plan has it: gardens and allotments by the houses, then worked fields (orchards and pasture on the gentler
	/// slopes, terraces on the steeper, woods above), then rough pasture and managed woods, then the wild. Distance is
	/// measured over the ground from the nearest place (climbing makes it further), in multiples of that place's reach.
	/// Slope decides what the worked ground can be; the climate decides the crop, at the builder's step
	public class WorldLandUse
	{
		private const int Magic = 0x55575048; // "HPWU"
		private const int Version = 1;

		public readonly LandUseSettings Settings;
		public readonly LandUse[] Uses;

		/// The place each land cell is worked from (nearest by the ground), or -1
		public readonly int[] WorkedFrom;

		/// How far each cell is from that place, in multiples of its reach
		public readonly float[] Reach;

		public WorldLandUse(LandUseSettings settings, LandUse[] uses, int[] workedFrom, float[] reach)
		{
			Settings = settings;
			Uses = uses;
			WorkedFrom = workedFrom;
			Reach = reach;
		}

		/// A cell's slope (degrees): the rise across it, its highest ground less its lowest, over its size
		public static float Slope(WorldCells cells, int cell) => Mathf.Atan2(cells.High[cell] - cells.Low[cell], cells.Settings.Size) * Mathf.Rad2Deg;

		/// How far a place's worked land reaches (m)
		public static float ReachOf(Settlement place, LandUseSettings settings, int villageCells)
		{
			return settings.VillageReach * Mathf.Sqrt(place.cells.Length / (float)Mathf.Max(1, villageCells));
		}

		public static WorldLandUse Work(WorldCells cells, WorldShore shore, WorldClimate climate, WorldRivers rivers, WorldRegions regions, WorldSettlements settlements,
			LandUseSettings settings, WorldRoutes routes = null)
		{
			int count = cells.Count;
			LandUse[] uses = new LandUse[count];
			int[] from = new int[count];
			float[] reach = new float[count];
			float[] distance = new float[count];

			// The nearest place over the ground to each land cell, in multiples of that place's reach: out from every
			// place's edge at once, climbing dear
			SortedSet<(float reach, int cell)> open = new SortedSet<(float, int)>();
			for (int c = 0; c < count; c++)
			{
				from[c] = -1;
				reach[c] = float.PositiveInfinity;
				distance[c] = float.PositiveInfinity;
				int s = settlements.SettlementOf[c];
				if (s >= 0 && settlements.Places[s].kind != SettlementKind.ResearchStation)
				{
					from[c] = s;
					reach[c] = 0;
					distance[c] = 0;
					open.Add((0, c));
				}
			}
			while (open.Count > 0)
			{
				(float _, int c) = open.Min;
				open.Remove(open.Min);
				float placeReach = ReachOf(settlements.Places[from[c]], settings, settlements.Settings.VillageCells);
				for (int k = 0; k < cells.CornerCount(c); k++)
				{
					int n = cells.Neighbour(c, k);
					if (!Workable(n, shore, regions, rivers))
					{
						continue;
					}
					float step = Vector3.Distance(cells.Seeds[c], cells.Seeds[n]) + settings.ClimbCost * Mathf.Abs(cells.Mean[n] - cells.Mean[c]);
					float far = distance[c] + step;
					float multiple = far / placeReach;
					if (multiple < reach[n])
					{
						open.Remove((reach[n], n));
						reach[n] = multiple;
						distance[n] = far;
						from[n] = from[c];
						open.Add((multiple, n));
					}
				}
			}

			System.Random random = new System.Random(settings.Seed);
			for (int c = 0; c < count; c++)
			{
				float chance = (float)random.NextDouble();
				if (settlements.SettlementOf[c] >= 0)
				{
					uses[c] = LandUse.Settlement;
				}
				else if (shore.Kinds[c] == CellKind.Sea || shore.Kinds[c] == CellKind.DeepSea)
				{
					uses[c] = LandUse.Sea;
				}
				else if (rivers.Lake[c] >= 0)
				{
					uses[c] = LandUse.Lake;
				}
				else if (regions.Region[c] == WorldRegions.International)
				{
					uses[c] = LandUse.Ice;
				}
				else
				{
					uses[c] = Use(Slope(cells, c), reach[c], climate.Bands[c], chance, settings);
				}
			}
			if (routes != null)
			{
				EnergyGardens.Place(uses, reach, from, cells, climate, rivers, settlements, routes);
			}
			SpaceOut(uses, cells, settings.Seed);
			return new WorldLandUse(settings, uses, from, reach);
		}

		/// How many kept farms a farmed cell may have beside it (sharing an edge) and still be kept itself, and the most of each use kept
		private const int MostFarmsBeside = 1;
		private const float KeptShare = 0.5f;

		/// The worked land's farms spaced out, with meadows between them, on both worlds (the ring's planner calls it too) (Majeric, 2026-11-04: "I would space out the farms", "don't
		/// clump them all near the cities"): the farmed cells taken in a shuffled order, each kept only while at most one kept farm
		/// shares its edge, the rest turned to meadow. Spacing alone decides, near the place or far from it; the shuffle treats every
		/// use alike, so the mix of fields, orchards, terraces and pastures stays
		public static void SpaceOut(LandUse[] uses, WorldCells cells, int seed)
		{
			List<int> worked = new List<int>();
			for (int c = 0; c < uses.Length; c++)
			{
				if (uses[c] is LandUse.Fields or LandUse.Orchards or LandUse.Terraces or LandUse.Pasture or LandUse.RoughPasture)
				{
					worked.Add(c);
				}
			}
			System.Random random = new System.Random(seed + 41);
			for (int i = worked.Count - 1; i > 0; i--)
			{
				int j = random.Next(i + 1);
				(worked[i], worked[j]) = (worked[j], worked[i]);
			}
			Dictionary<LandUse, int> before = new Dictionary<LandUse, int>(), keeping = new Dictionary<LandUse, int>();
			foreach (int c in worked)
			{
				before[uses[c]] = before.TryGetValue(uses[c], out int n) ? n + 1 : 1;
			}
			bool[] kept = new bool[uses.Length];
			foreach (int c in worked)
			{
				int beside = 0;
				for (int k = 0; k < cells.CornerCount(c); k++)
				{
					beside += kept[cells.Neighbour(c, k)] ? 1 : 0;
				}
				if (beside <= MostFarmsBeside)
				{
					kept[c] = true;
					keeping[uses[c]] = keeping.TryGetValue(uses[c], out int n) ? n + 1 : 1;
				}
				else
				{
					uses[c] = LandUse.Meadow;
				}
			}
			// No use keeps more than half of it (the terraces, among the woods on the slopes, have fewer farms beside them): the last
			// kept of it go to meadow too, which only spaces the rest further apart
			for (int i = worked.Count - 1; i >= 0; i--)
			{
				int c = worked[i];
				if (kept[c] && keeping[uses[c]] > Mathf.CeilToInt(before[uses[c]] * KeptShare))
				{
					keeping[uses[c]]--;
					kept[c] = false;
					uses[c] = LandUse.Meadow;
				}
			}
		}

		private static bool Workable(int cell, WorldShore shore, WorldRegions regions, WorldRivers rivers)
		{
			return (shore.Kinds[cell] == CellKind.Land || shore.Kinds[cell] == CellKind.Shore) && regions.Region[cell] >= 0 && rivers.Lake[cell] < 0;
		}

		/// A land cell's use from its slope, its distance from its place (in reaches) and its climate
		public static LandUse Use(float slope, float reach, ClimateBand band, float chance, LandUseSettings settings)
		{
			if (reach <= settings.GardenShare && slope < settings.PastureSlope)
			{
				return LandUse.Gardens;
			}
			if (reach <= 1)
			{
				if (slope < settings.FieldSlope)
				{
					return LandUse.Fields;
				}
				if (slope < settings.PastureSlope)
				{
					// Orchards on the warmer slopes, a third of the time; pasture otherwise
					bool fruit = band == ClimateBand.Warm || band == ClimateBand.Temperate || band == ClimateBand.Tropical;
					return fruit && chance < 0.33f ? LandUse.Orchards : LandUse.Pasture;
				}
				if (slope < settings.TerraceSlope)
				{
					return LandUse.Terraces;
				}
				return slope < settings.RockSlope ? LandUse.Woodland : LandUse.Rock;
			}
			if (reach <= settings.RoughReach)
			{
				if (slope < settings.PastureSlope)
				{
					return LandUse.RoughPasture;
				}
				return slope < settings.RockSlope ? LandUse.Woodland : LandUse.Rock;
			}
			return slope < settings.RockSlope ? LandUse.Wild : LandUse.Rock;
		}

		/// How many cells of each use, in LandUse's order
		public int[] Counts()
		{
			int[] counts = new int[System.Enum.GetValues(typeof(LandUse)).Length];
			foreach (LandUse use in Uses)
			{
				counts[(int)use]++;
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
			writer.Write(Uses.Length);
			for (int c = 0; c < Uses.Length; c++)
			{
				writer.Write((byte)Uses[c]);
				writer.Write(WorkedFrom[c]);
				writer.Write(Reach[c]);
			}
			writer.Flush();
			return stream.ToArray();
		}

		public static WorldLandUse FromBytes(byte[] bytes)
		{
			using MemoryStream stream = new MemoryStream(bytes);
			using BinaryReader reader = new BinaryReader(stream);
			if (reader.ReadInt32() != Magic)
			{
				throw new InvalidDataException("not a world land use file");
			}
			int version = reader.ReadInt32();
			if (version != Version)
			{
				throw new InvalidDataException($"world land use version {version}, expected {Version}: work it out again");
			}
			LandUseSettings settings = JsonUtility.FromJson<LandUseSettings>(reader.ReadString());
			int count = reader.ReadInt32();
			LandUse[] uses = new LandUse[count];
			int[] from = new int[count];
			float[] reach = new float[count];
			for (int c = 0; c < count; c++)
			{
				uses[c] = (LandUse)reader.ReadByte();
				from[c] = reader.ReadInt32();
				reach[c] = reader.ReadSingle();
			}
			return new WorldLandUse(settings, uses, from, reach);
		}
	}
}
