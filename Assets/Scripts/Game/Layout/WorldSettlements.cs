using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Layout
{
	/// What a settlement is
	public enum SettlementKind : byte
	{
		Capital,
		City,
		Town,
		Village,
		ResearchStation,
	}

	/// The settlements layer's settings, tunable in the World Layout window
	[System.Serializable]
	public struct SettlementSettings
	{
		[Tooltip("Cities in each province, its capital among them")]
		[Range(1, 6)] public int CitiesPerProvince;

		[Tooltip("Towns in each province")]
		[Range(0, 15)] public int TownsPerProvince;

		[Tooltip("Villages in each province")]
		[Range(0, 30)] public int VillagesPerProvince;

		[Tooltip("Research stations on the international ice")]
		[Range(0, 10)] public int ResearchStations;

		[Tooltip("Cells a city fills (its capital the same; Teakside, the planet's capital at the elevator, the capital size)")]
		[Range(4, 60)] public int CityCells;

		[Tooltip("Cells the planet's capital fills (Teakside, round the space elevator)")]
		[Range(4, 80)] public int CapitalCells;

		[Tooltip("Cells a town fills")]
		[Range(2, 20)] public int TownCells;

		[Tooltip("Cells a village fills")]
		[Range(1, 6)] public int VillageCells;

		[Tooltip("Cells a research station fills")]
		[Range(1, 6)] public int StationCells;

		[Tooltip("How far apart places keep, in multiples of their size across: higher spreads them out")]
		[Range(0.5f, 6)] public float Spacing;

		[Tooltip("The site the planet's capital stands round (a PlanetSites name), or empty to site it like any city")]
		public string CapitalSite;

		public static SettlementSettings Default => new SettlementSettings
		{
			CitiesPerProvince = 2, TownsPerProvince = 5, VillagesPerProvince = 7, ResearchStations = 3,
			CityCells = 24, CapitalCells = 40, TownCells = 6, VillageCells = 2, StationCells = 1, Spacing = 2.5f, CapitalSite = "Space Elevator",
		};
	}

	/// One settlement: what it is, its province, the cell at its centre and the cells it fills
	[System.Serializable]
	public class Settlement
	{
		public SettlementKind kind;
		public int province;
		public int centre;
		public int[] cells;
	}

	/// The settlements: sited where people would found them (gentle ground first, by a river, on the coast, in a kind
	/// climate, never on ice but for research stations), biggest first, each keeping its distance from the places
	/// already there, then grown from its centre over its gentlest neighbours in its province until it fills its
	/// cells. Settlements fill their cells (the plan: only settlements do). Each cell they fill keeps its ring out
	/// from the centre, for the layered cities (core, inner, suburbs, outskirts)
	public class WorldSettlements
	{
		private const int Magic = 0x54575048; // "HPWT"
		private const int Version = 1;

		public readonly SettlementSettings Settings;
		public readonly Settlement[] Places;

		/// Each cell's settlement, or -1
		public readonly int[] SettlementOf;

		/// Each settled cell's ring out from its centre (0 the centre), or -1
		public readonly int[] Ring;

		public WorldSettlements(SettlementSettings settings, Settlement[] places, int cellCount)
		{
			Settings = settings;
			Places = places;
			SettlementOf = new int[cellCount];
			Ring = new int[cellCount];
			for (int c = 0; c < cellCount; c++)
			{
				SettlementOf[c] = -1;
				Ring[c] = -1;
			}
			for (int s = 0; s < places.Length; s++)
			{
				for (int i = 0; i < places[s].cells.Length; i++)
				{
					SettlementOf[places[s].cells[i]] = s;
				}
			}
		}

		/// How many of each kind, in SettlementKind's order
		public int[] Counts()
		{
			int[] counts = new int[5];
			foreach (Settlement place in Places)
			{
				counts[(int)place.kind]++;
			}
			return counts;
		}

		/// How suitable a cell is to found a place on, 0 never .. about 1 ideal: gentle ground counts most, then a
		/// river, the coast and a kind climate
		public static float Suitability(int cell, WorldCells cells, WorldShore shore, WorldClimate climate, WorldRivers rivers, float size)
		{
			if (shore.Kinds[cell] != CellKind.Land || rivers.WetLake(cell) >= 0)
			{
				return 0;
			}
			float relief = cells.High[cell] - cells.Low[cell];
			float gentle = 1 / (1 + Sqr(relief / 25));
			float river = rivers.Flow[cell] >= rivers.Settings.RiverFrom ? 0.25f : 0;
			float coast = climate.SeaDistance[cell] < size * 1.5f ? 0.2f : 0;
			float kind = climate.Bands[cell] switch
			{
				HumbleAbode.ClimateBand.Temperate => 0.2f,
				HumbleAbode.ClimateBand.Warm => 0.15f,
				HumbleAbode.ClimateBand.Tropical => 0.1f,
				HumbleAbode.ClimateBand.Boreal => 0.05f,
				_ => 0,
			};
			float moist = 1 - Mathf.Abs(climate.Wetness[cell] - 0.6f);
			return gentle * (0.6f + river + coast + kind) * (0.6f + 0.4f * moist) * (1 - climate.Ice[cell]);
		}

		private static float Sqr(float x) => x * x;

		public static WorldSettlements Place(WorldCells cells, WorldShore shore, WorldClimate climate, WorldRivers rivers, WorldRegions regions,
			SettlementSettings settings, Vector3 capitalDirection)
		{
			int count = cells.Count;
			int[] taken = new int[count];
			for (int c = 0; c < count; c++)
			{
				taken[c] = -1;
			}
			List<Settlement> places = new List<Settlement>();
			List<(Vector3 at, float keep)> kept = new List<(Vector3, float)>();
			float cellSize = cells.Settings.Size;
			int provinces = regions.Seats.Length;

			// The planet's capital round its site, the first city of the province it falls in
			int capitalProvince = -1;
			if (capitalDirection != Vector3.zero)
			{
				int centre = cells.CellAt(capitalDirection.normalized * cells.Seeds[0].magnitude);
				capitalProvince = regions.Region[centre];
				if (capitalProvince >= 0)
				{
					Found(SettlementKind.Capital, capitalProvince, centre, settings.CapitalCells);
				}
			}

			// Each province's cities (its capital the first), then towns, then villages: biggest first everywhere
			for (int p = 0; p < provinces; p++)
			{
				for (int i = p == capitalProvince ? 1 : 0; i < settings.CitiesPerProvince; i++)
				{
					Site(SettlementKind.City, p, settings.CityCells, c => regions.Region[c] == p);
				}
			}
			for (int p = 0; p < provinces; p++)
			{
				for (int i = 0; i < settings.TownsPerProvince; i++)
				{
					Site(SettlementKind.Town, p, settings.TownCells, c => regions.Region[c] == p);
				}
			}
			for (int p = 0; p < provinces; p++)
			{
				for (int i = 0; i < settings.VillagesPerProvince; i++)
				{
					Site(SettlementKind.Village, p, settings.VillageCells, c => regions.Region[c] == p);
				}
			}

			// Research stations on the ice, spread out: gentle ice, far from the others
			for (int i = 0; i < settings.ResearchStations; i++)
			{
				int best = -1;
				float bestScore = 0;
				for (int c = 0; c < count; c++)
				{
					if (regions.Region[c] != WorldRegions.International || shore.Kinds[c] != CellKind.Land || taken[c] >= 0)
					{
						continue;
					}
					float far = float.PositiveInfinity;
					foreach ((Vector3 at, float _) in kept)
					{
						far = Mathf.Min(far, Vector3.Distance(at, cells.Seeds[c]));
					}
					float gentle = 1 / (1 + Sqr((cells.High[c] - cells.Low[c]) / 25));
					float score = gentle * (float.IsPositiveInfinity(far) ? 1 : far);
					if (score > bestScore)
					{
						bestScore = score;
						best = c;
					}
				}
				if (best >= 0)
				{
					Found(SettlementKind.ResearchStation, WorldRegions.International, best, settings.StationCells);
				}
			}

			WorldSettlements result = new WorldSettlements(settings, places.ToArray(), count);
			result.MeasureRings(cells);
			return result;

			// The best free cell in the province for a place this big, keeping clear of the others, with room for it all
			void Site(SettlementKind kind, int province, int size, System.Func<int, bool> inProvince)
			{
				float across = cellSize * Mathf.Sqrt(size);
				List<(float score, int cell)> candidates = new List<(float, int)>();
				for (int c = 0; c < count; c++)
				{
					if (taken[c] >= 0 || !inProvince(c))
					{
						continue;
					}
					bool clear = true;
					foreach ((Vector3 at, float keep) in kept)
					{
						if (Vector3.Distance(at, cells.Seeds[c]) < (keep + across) / 2 * settings.Spacing)
						{
							clear = false;
							break;
						}
					}
					if (!clear)
					{
						continue;
					}
					float score = Suitability(c, cells, shore, climate, rivers, across);
					if (score > 0)
					{
						candidates.Add((score, c));
					}
				}
				candidates.Sort((a, b) => b.score.CompareTo(a.score));
				foreach ((float _, int c) in candidates)
				{
					if (Room(c, province, size) >= size)
					{
						Found(kind, province, c, size);
						return;
					}
				}
			}

			// How many free cells a place founded here could reach, counting no further than it needs
			int Room(int centre, int province, int size)
			{
				HashSet<int> reached = new HashSet<int> { centre };
				Queue<int> queue = new Queue<int>();
				queue.Enqueue(centre);
				while (queue.Count > 0 && reached.Count < size)
				{
					int c = queue.Dequeue();
					for (int k = 0; k < cells.CornerCount(c); k++)
					{
						int next = cells.Neighbour(c, k);
						if (!reached.Contains(next) && Free(next, province))
						{
							reached.Add(next);
							queue.Enqueue(next);
						}
					}
				}
				return reached.Count;
			}

			bool Free(int c, int province) => taken[c] < 0 && regions.Region[c] == province && shore.Kinds[c] == CellKind.Land && rivers.WetLake(c) < 0;

			// Grows a place from its centre over its gentlest free neighbours in the same region until it fills its cells
			void Found(SettlementKind kind, int province, int centre, int size)
			{
				int id = places.Count;
				List<int> filled = new List<int>();
				SortedSet<(float cost, int cell)> open = new SortedSet<(float, int)> { (0, centre) };
				HashSet<int> seen = new HashSet<int> { centre };
				while (open.Count > 0 && filled.Count < size)
				{
					(float cost, int c) = open.Min;
					open.Remove(open.Min);
					filled.Add(c);
					taken[c] = id;
					for (int k = 0; k < cells.CornerCount(c); k++)
					{
						int next = cells.Neighbour(c, k);
						if (seen.Contains(next) || !Free(next, province))
						{
							continue;
						}
						seen.Add(next);
						float step = Vector3.Distance(cells.Seeds[centre], cells.Seeds[next]) + 3 * (cells.High[next] - cells.Low[next]);
						open.Add((step, next));
					}
				}
				places.Add(new Settlement { kind = kind, province = province, centre = centre, cells = filled.ToArray() });
				kept.Add((cells.Seeds[centre], cellSize * Mathf.Sqrt(filled.Count)));
			}
		}

		/// Each settled cell's ring: its steps out from the centre through its own place's cells
		private void MeasureRings(WorldCells cells)
		{
			for (int s = 0; s < Places.Length; s++)
			{
				Queue<int> queue = new Queue<int>();
				Ring[Places[s].centre] = 0;
				queue.Enqueue(Places[s].centre);
				while (queue.Count > 0)
				{
					int c = queue.Dequeue();
					for (int k = 0; k < cells.CornerCount(c); k++)
					{
						int next = cells.Neighbour(c, k);
						if (SettlementOf[next] == s && Ring[next] < 0)
						{
							Ring[next] = Ring[c] + 1;
							queue.Enqueue(next);
						}
					}
				}
			}
		}

		public byte[] ToBytes()
		{
			using MemoryStream stream = new MemoryStream();
			using BinaryWriter writer = new BinaryWriter(stream);
			writer.Write(Magic);
			writer.Write(Version);
			writer.Write(JsonUtility.ToJson(Settings));
			writer.Write(SettlementOf.Length);
			writer.Write(Places.Length);
			foreach (Settlement place in Places)
			{
				writer.Write((byte)place.kind);
				writer.Write(place.province);
				writer.Write(place.centre);
				writer.Write(place.cells.Length);
				foreach (int c in place.cells)
				{
					writer.Write(c);
				}
			}
			writer.Write(Ring.Length);
			foreach (int r in Ring)
			{
				writer.Write(r);
			}
			writer.Flush();
			return stream.ToArray();
		}

		public static WorldSettlements FromBytes(byte[] bytes)
		{
			using MemoryStream stream = new MemoryStream(bytes);
			using BinaryReader reader = new BinaryReader(stream);
			if (reader.ReadInt32() != Magic)
			{
				throw new InvalidDataException("not a world settlements file");
			}
			int version = reader.ReadInt32();
			if (version != Version)
			{
				throw new InvalidDataException($"world settlements version {version}, expected {Version}: place them again");
			}
			SettlementSettings settings = JsonUtility.FromJson<SettlementSettings>(reader.ReadString());
			int cellCount = reader.ReadInt32();
			Settlement[] places = new Settlement[reader.ReadInt32()];
			for (int s = 0; s < places.Length; s++)
			{
				places[s] = new Settlement { kind = (SettlementKind)reader.ReadByte(), province = reader.ReadInt32(), centre = reader.ReadInt32() };
				places[s].cells = new int[reader.ReadInt32()];
				for (int i = 0; i < places[s].cells.Length; i++)
				{
					places[s].cells[i] = reader.ReadInt32();
				}
			}
			WorldSettlements result = new WorldSettlements(settings, places, cellCount);
			int rings = reader.ReadInt32();
			for (int c = 0; c < rings; c++)
			{
				result.Ring[c] = reader.ReadInt32();
			}
			return result;
		}
	}
}
