using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Layout
{
	/// The regions layer's settings, tunable in the World Layout window
	[System.Serializable]
	public struct RegionSettings
	{
		[Tooltip("How many regions (provinces)")]
		[Range(1, 20)] public int Count;

		[Tooltip("How much climbing costs, per metre up or down, against a metre across: higher settles borders on ridges")]
		[Range(0, 20)] public float RidgeCost;

		[Tooltip("How much crossing a river costs (in metres of travel, for a river at its source; wider rivers cost more)")]
		[Range(0, 2000)] public float RiverCost;

		[Tooltip("How much each step over the sea costs, as metres of travel on land per metre of water")]
		[Range(1, 50)] public float SeaCost;

		[Tooltip("0 regions grow as the ground lets them; 1 a region that has more land than its share grows ever more slowly, so they come out nearer the same size")]
		[Range(0, 1)] public float Balance;

		[Tooltip("How many cells out to sea a region's coastal waters reach")]
		[Range(0, 10)] public int CoastalWaters;

		[Tooltip("A landmass needs this share of all the land to hold a region's seat; smaller islands join a neighbour")]
		[Range(0, 0.5f)] public float SeatShare;

		[Tooltip("Land at least this icy (the climate's ice, 0 to 1) is the international region, nobody's province: the polar caps, for research stations")]
		[Range(0, 1)] public float IceFrom;

		[Tooltip("The random seed for where the first seat goes")]
		public int Seed;

		public static RegionSettings Default => new RegionSettings
		{
			Count = 6, RidgeCost = 4, RiverCost = 300, SeaCost = 6, Balance = 0.5f, CoastalWaters = 2, SeatShare = 0.04f, IceFrom = 0.5f, Seed = 1,
		};
	}

	/// The regions (provinces): the artificial division of the land, grown over the whole cells from one seat each,
	/// cheapest ground first, so borders settle where crossing is dear: along ridges, rivers and straits (Majeric,
	/// 2026-10-25: cells first, then regions as groups of cells). The ice caps are one international region, nobody's
	/// province, for research stations (Majeric, 2026-10-25). Coastal waters belong to whoever holds the nearest
	/// coast; the open sea to nobody
	public class WorldRegions
	{
		private const int Magic = 0x47575048; // "HPWG"
		private const int Version = 2;

		/// The region of the ice caps and their waters: nobody's province
		public const int International = -2;

		/// Out at sea: nobody's
		public const int OpenSea = -1;

		public readonly RegionSettings Settings;

		/// Each cell's region: a province (0 up), International or OpenSea
		public readonly int[] Region;

		/// Each region's seat (its first cell)
		public readonly int[] Seats;

		public WorldRegions(RegionSettings settings, int[] region, int[] seats)
		{
			Settings = settings;
			Region = region;
			Seats = seats;
		}

		/// Each region's land area (ha), its land and shore cells'
		public float[] LandArea(WorldCells cells, WorldShore shore)
		{
			float[] area = new float[Seats.Length];
			for (int c = 0; c < Region.Length; c++)
			{
				if (Region[c] >= 0 && IsLand(shore, c))
				{
					area[Region[c]] += cells.Area[c] / 10000;
				}
			}
			return area;
		}

		public static bool IsLand(WorldShore shore, int cell) => shore.Kinds[cell] == CellKind.Land || shore.Kinds[cell] == CellKind.Shore;

		public static WorldRegions Grow(WorldCells cells, WorldShore shore, WorldRivers rivers, WorldClimate climate, RegionSettings settings)
		{
			int count = cells.Count;
			bool[] icy = new bool[count];
			for (int c = 0; c < count; c++)
			{
				icy[c] = IsLand(shore, c) && climate.Ice[c] >= settings.IceFrom;
			}
			int[] seats = PlaceSeats(cells, shore, icy, settings);
			int[] region = new int[count];
			float[] cost = new float[count];
			for (int c = 0; c < count; c++)
			{
				region[c] = -1;
				cost[c] = float.PositiveInfinity;
			}

			// The land each region would hold if they were even, to slow the ones running ahead
			float totalLand = 0;
			for (int c = 0; c < count; c++)
			{
				totalLand += IsLand(shore, c) && !icy[c] ? cells.Area[c] : 0;
			}
			float share = totalLand / Mathf.Max(1, seats.Length);
			float[] held = new float[seats.Length];

			SortedSet<(float cost, int cell)> open = new SortedSet<(float, int)>();
			for (int r = 0; r < seats.Length; r++)
			{
				cost[seats[r]] = 0;
				region[seats[r]] = r;
				open.Add((0, seats[r]));
			}
			bool[] settled = new bool[count];
			while (open.Count > 0)
			{
				(float here, int c) = open.Min;
				open.Remove(open.Min);
				if (settled[c])
				{
					continue;
				}
				settled[c] = true;
				int r = region[c];
				if (IsLand(shore, c))
				{
					held[r] += cells.Area[c];
				}
				float slowing = 1 + settings.Balance * held[r] / Mathf.Max(1, share);
				for (int k = 0; k < cells.CornerCount(c); k++)
				{
					int next = cells.Neighbour(c, k);
					if (settled[next] || icy[next])
					{
						continue;
					}
					float step = StepCost(cells, shore, rivers, settings, c, next) * slowing;
					if (here + step < cost[next])
					{
						open.Remove((cost[next], next));
						cost[next] = here + step;
						region[next] = r;
						open.Add((cost[next], next));
					}
				}
			}

			// The ice is international
			for (int c = 0; c < count; c++)
			{
				if (icy[c])
				{
					region[c] = International;
				}
			}

			// The sea: each cell within the coastal reach goes to whoever holds the nearest coast, the rest to nobody
			int[] fromLand = new int[count];
			Queue<int> queue = new Queue<int>();
			for (int c = 0; c < count; c++)
			{
				fromLand[c] = IsLand(shore, c) ? 0 : int.MaxValue;
				if (fromLand[c] == 0)
				{
					queue.Enqueue(c);
				}
				else
				{
					region[c] = OpenSea;
				}
			}
			while (queue.Count > 0)
			{
				int c = queue.Dequeue();
				if (fromLand[c] >= settings.CoastalWaters)
				{
					continue;
				}
				for (int k = 0; k < cells.CornerCount(c); k++)
				{
					int next = cells.Neighbour(c, k);
					if (fromLand[next] == int.MaxValue)
					{
						fromLand[next] = fromLand[c] + 1;
						region[next] = region[c];
						queue.Enqueue(next);
					}
				}
			}
			return new WorldRegions(settings, region, seats);
		}

		/// What a step from one cell to its neighbour costs: the distance, more for climbing either way, for crossing a
		/// river (wider costs more) and for going over water
		private static float StepCost(WorldCells cells, WorldShore shore, WorldRivers rivers, RegionSettings settings, int from, int to)
		{
			float distance = Vector3.Distance(cells.Seeds[from], cells.Seeds[to]);
			float cost = distance + settings.RidgeCost * Mathf.Abs(cells.Mean[to] - cells.Mean[from]);
			if (!IsLand(shore, to))
			{
				cost += distance * (settings.SeaCost - 1);
			}
			// Across a river: from a river cell to a neighbour that is neither its next step down nor feeding it
			float crossing = 0;
			if (rivers.IsRiver(from) && rivers.Downstream[from] != to && rivers.Downstream[to] != from)
			{
				crossing = Mathf.Max(crossing, rivers.Width(from));
			}
			if (rivers.IsRiver(to) && rivers.Downstream[to] != from && rivers.Downstream[from] != to)
			{
				crossing = Mathf.Max(crossing, rivers.Width(to));
			}
			if (crossing > 0)
			{
				cost += settings.RiverCost * crossing / Mathf.Max(0.1f, rivers.Settings.SourceWidth);
			}
			return cost;
		}

		/// The seats: spread as far apart as they can be over the land, the first at random, each next one the land
		/// cell furthest from those chosen, only on landmasses holding a fair share of the land
		private static int[] PlaceSeats(WorldCells cells, WorldShore shore, bool[] icy, RegionSettings settings)
		{
			int count = cells.Count;
			int[] mass = new int[count];
			List<float> massArea = new List<float>();
			float total = 0;
			for (int c = 0; c < count; c++)
			{
				mass[c] = -1;
			}
			for (int c = 0; c < count; c++)
			{
				if (mass[c] >= 0 || !IsLand(shore, c))
				{
					continue;
				}
				int id = massArea.Count;
				float area = 0;
				Queue<int> queue = new Queue<int>();
				queue.Enqueue(c);
				mass[c] = id;
				while (queue.Count > 0)
				{
					int here = queue.Dequeue();
					area += cells.Area[here];
					for (int k = 0; k < cells.CornerCount(here); k++)
					{
						int next = cells.Neighbour(here, k);
						if (mass[next] < 0 && IsLand(shore, next))
						{
							mass[next] = id;
							queue.Enqueue(next);
						}
					}
				}
				massArea.Add(area);
				total += area;
			}

			List<int> candidates = new List<int>();
			for (int c = 0; c < count; c++)
			{
				if (mass[c] >= 0 && !icy[c] && massArea[mass[c]] >= total * settings.SeatShare)
				{
					candidates.Add(c);
				}
			}
			if (candidates.Count == 0)
			{
				return new int[0];
			}

			int wanted = Mathf.Min(settings.Count, candidates.Count);
			int[] seats = new int[wanted];
			float[] nearest = new float[candidates.Count];
			System.Random random = new System.Random(settings.Seed);
			seats[0] = candidates[random.Next(candidates.Count)];
			for (int i = 0; i < candidates.Count; i++)
			{
				nearest[i] = (cells.Seeds[candidates[i]] - cells.Seeds[seats[0]]).sqrMagnitude;
			}
			for (int s = 1; s < wanted; s++)
			{
				int best = 0;
				for (int i = 1; i < candidates.Count; i++)
				{
					if (nearest[i] > nearest[best])
					{
						best = i;
					}
				}
				seats[s] = candidates[best];
				for (int i = 0; i < candidates.Count; i++)
				{
					nearest[i] = Mathf.Min(nearest[i], (cells.Seeds[candidates[i]] - cells.Seeds[seats[s]]).sqrMagnitude);
				}
			}
			return seats;
		}

		public byte[] ToBytes()
		{
			using MemoryStream stream = new MemoryStream();
			using BinaryWriter writer = new BinaryWriter(stream);
			writer.Write(Magic);
			writer.Write(Version);
			writer.Write(JsonUtility.ToJson(Settings));
			writer.Write(Seats.Length);
			foreach (int seat in Seats)
			{
				writer.Write(seat);
			}
			writer.Write(Region.Length);
			foreach (int r in Region)
			{
				writer.Write(r);
			}
			writer.Flush();
			return stream.ToArray();
		}

		public static WorldRegions FromBytes(byte[] bytes)
		{
			using MemoryStream stream = new MemoryStream(bytes);
			using BinaryReader reader = new BinaryReader(stream);
			if (reader.ReadInt32() != Magic)
			{
				throw new InvalidDataException("not a world regions file");
			}
			int version = reader.ReadInt32();
			if (version != Version)
			{
				throw new InvalidDataException($"world regions version {version}, expected {Version}: grow them again");
			}
			RegionSettings settings = JsonUtility.FromJson<RegionSettings>(reader.ReadString());
			int[] seats = new int[reader.ReadInt32()];
			for (int i = 0; i < seats.Length; i++)
			{
				seats[i] = reader.ReadInt32();
			}
			int[] region = new int[reader.ReadInt32()];
			for (int i = 0; i < region.Length; i++)
			{
				region[i] = reader.ReadInt32();
			}
			return new WorldRegions(settings, region, seats);
		}
	}
}
