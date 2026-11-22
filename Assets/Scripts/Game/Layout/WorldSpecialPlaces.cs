using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Layout
{
	/// What a special place is
	public enum SpecialKind : byte
	{
		// A settlement's hero
		Downtown,
		ClockTower,
		MarketHall,
		BridgeHouse,
		HarbourLight,
		Mill,
		Chapel,
		GreatTree,
		Well,

		// A landmark at a natural feature or a work of the network
		Summit,
		LakeFolly,
		Lighthouse,
		Waterfall,
		GreatViaduct,
		AncientTree,

		// An ancient site, left in the wild
		Ruin,
		Temple,
		StandingStones,
		Gantry,
	}

	/// The special places layer's settings, tunable in the World Layout window
	[System.Serializable]
	public struct SpecialPlaceSettings
	{
		[Tooltip("The highest summits marked (local tops, spaced apart)")]
		[Range(0, 30)] public int Summits;

		[Tooltip("The largest lakes given an island folly")]
		[Range(0, 30)] public int LakeFollies;

		[Tooltip("Lighthouses on the sharpest capes")]
		[Range(0, 30)] public int Lighthouses;

		[Tooltip("Waterfalls where rivers drop furthest")]
		[Range(0, 30)] public int Waterfalls;

		[Tooltip("A river drops at least this far (m) from one cell to the next to fall")]
		[Range(2, 100)] public float WaterfallDrop;

		[Tooltip("The highest viaducts marked as great viaducts")]
		[Range(0, 20)] public int GreatViaducts;

		[Tooltip("The largest natural woods given an ancient tree")]
		[Range(0, 30)] public int AncientTrees;

		[Tooltip("Ancient sites (ruins, temples, standing stones, old gantries) in each province's wild and woods")]
		[Range(0, 10)] public int AncientPerProvince;

		[Tooltip("How far apart landmarks and ancient sites keep from each other (m)")]
		[Range(100, 3000)] public float Spacing;

		[Tooltip("The random seed, for which wild cells hold the ancient sites")]
		public int Seed;

		public static SpecialPlaceSettings Default => new SpecialPlaceSettings
		{
			Summits = 8, LakeFollies = 6, Lighthouses = 10, Waterfalls = 8, WaterfallDrop = 20, GreatViaducts = 4, AncientTrees = 6, AncientPerProvince = 3, Spacing = 700, Seed = 1,
		};
	}

	/// One special place: what it is, the cell it stands in, and the settlement it belongs to (or -1)
	[System.Serializable]
	public class SpecialPlace
	{
		public SpecialKind kind;
		public int cell;
		public int settlement = -1;
	}

	/// Special places: what answers "why am I here?" (every place has a hero item, Majeric 2026-10-01) and what the
	/// custodians find left behind. Each settlement's hero, picked for its setting (a mill by a river, a chapel on a
	/// hill); landmarks at the planet's notable features (the highest summits, the largest lakes, the sharpest capes,
	/// the furthest falls, the highest viaducts, the biggest natural woods); and ancient sites in each province's wild
	/// and woods, never on its farmland. Landmarks and ancient sites keep their distance from each other and stand
	/// outside the settlements; each will claim its spot when cells are laid out
	public class WorldSpecialPlaces
	{
		private const int Magic = 0x50575048; // "HPWP"
		private const int Version = 1;

		public readonly SpecialPlaceSettings Settings;
		public readonly SpecialPlace[] Places;

		public WorldSpecialPlaces(SpecialPlaceSettings settings, SpecialPlace[] places)
		{
			Settings = settings;
			Places = places;
		}

		public static bool IsHero(SpecialKind kind) => kind <= SpecialKind.Well;

		public static bool IsAncient(SpecialKind kind) => kind >= SpecialKind.Ruin;

		public static WorldSpecialPlaces Find(WorldCells cells, WorldShore shore, WorldRivers rivers, WorldRegions regions, WorldSettlements settlements,
			WorldRoutes routes, WorldLandUse landUse, WorldCover cover, SpecialPlaceSettings settings, System.Func<int, bool> sound = null)
		{
			List<SpecialPlace> places = new List<SpecialPlace>();
			List<Vector3> kept = new List<Vector3>();
			int count = cells.Count;
			bool ring = !(cells.Surface is SphereSurface);

			// Each settlement's hero, at its centre, chosen by its setting
			List<float> landHeights = new List<float>();
			for (int c = 0; c < count; c++)
			{
				if (shore.Kinds[c] == CellKind.Land)
				{
					landHeights.Add(cells.Mean[c]);
				}
			}
			landHeights.Sort();
			float median = landHeights.Count > 0 ? landHeights[landHeights.Count / 2] : 0;
			for (int s = 0; s < settlements.Places.Length; s++)
			{
				Settlement place = settlements.Places[s];
				if (place.kind == SettlementKind.ResearchStation)
				{
					continue;
				}
				// (a harbour light only where one of the settlement's own cells is at the ocean's edge, and in that cell: Majeric,
				// 2026-11-21, of thirty standing inland, "they are spawned in cells that are at the edge of an ocean")
				int station = routes != null && s < routes.Stations.Length ? routes.Stations[s] : -1;
				int harbour = ring ? -1 : HarbourCell(place, cells, shore, station);
				SpecialKind kind = HeroFor(place, cells, rivers, cover, median, harbour >= 0);
				places.Add(new SpecialPlace { kind = kind, cell = kind == SpecialKind.HarbourLight ? harbour : HeroCell(place, cells, station), settlement = s });
			}

			// Landmarks, the most striking of each kind first, each where it keeps clear of the others
			bool Clear(int c)
			{
				if (settlements.SettlementOf[c] >= 0)
				{
					return false;
				}
				foreach (Vector3 at in kept)
				{
					if (Vector3.Distance(at, cells.Seeds[c]) < settings.Spacing)
					{
						return false;
					}
				}
				return true;
			}
			void Take(SpecialKind kind, IEnumerable<(float score, int cell)> ranked, int wanted)
			{
				List<(float score, int cell)> list = new List<(float, int)>(ranked);
				list.Sort((a, b) => b.score.CompareTo(a.score));
				int taken = 0;
				foreach ((float _, int c) in list)
				{
					if (taken >= wanted)
					{
						break;
					}
					if (Clear(c))
					{
						places.Add(new SpecialPlace { kind = kind, cell = c });
						kept.Add(cells.Seeds[c]);
						taken++;
					}
				}
			}

			Take(SpecialKind.Summit, Summits(cells, shore), settings.Summits);
			Take(SpecialKind.LakeFolly, LakeIslands(cells, rivers), settings.LakeFollies);
			Take(SpecialKind.Lighthouse, Capes(cells, shore), settings.Lighthouses);
			Take(SpecialKind.Waterfall, Falls(cells, rivers, settings.WaterfallDrop), settings.Waterfalls);
			Take(SpecialKind.GreatViaduct, Viaducts(cells, routes), settings.GreatViaducts);
			Take(SpecialKind.AncientTree, Woods(cells, cover), settings.AncientTrees);

			// Ancient sites: in each province's wild and woods, far from its places, their kind from the ground they stand on
			System.Random random = new System.Random(settings.Seed);
			// One draw for which wild cells hold the sites, another for what each is, so the first does not bias the second
			float[] chance = new float[count];
			float[] kindChance = new float[count];
			for (int c = 0; c < count; c++)
			{
				chance[c] = (float)random.NextDouble();
				kindChance[c] = (float)random.NextDouble();
			}
			for (int p = 0; p < regions.Seats.Length; p++)
			{
				int province = p;
				List<(float score, int cell)> wild = new List<(float, int)>();
				for (int c = 0; c < count; c++)
				{
					// (sound: where a site can stand, on dry ground not too steep for its pad; AncientSites.Sound)
					if (regions.Region[c] == province && Untended(landUse.Uses[c]) && !float.IsPositiveInfinity(landUse.Reach[c]) && (sound == null || sound(c)))
					{
						wild.Add((Mathf.Min(landUse.Reach[c], 4) * (0.5f + chance[c]), c));
					}
				}
				wild.Sort((a, b) => b.score.CompareTo(a.score));
				int taken = 0;
				foreach ((float _, int c) in wild)
				{
					if (taken >= settings.AncientPerProvince)
					{
						break;
					}
					if (Clear(c))
					{
						// (the ring was built, not grown: its relics are its builders' gantries, not ruins)
						places.Add(new SpecialPlace { kind = ring ? SpecialKind.Gantry : AncientFor(cover.Covers[c], shore, cells, c, kindChance[c]), cell = c });
						kept.Add(cells.Seeds[c]);
						taken++;
					}
				}
			}
			return new WorldSpecialPlaces(settings, places.ToArray());
		}

		/// Ground nobody farms: the woods, the wild and the rock
		public static bool Untended(LandUse use) => use == LandUse.Woodland || use == LandUse.Wild || use == LandUse.Rock;

		/// How many of a cell's neighbours are sea
		private static int SeaSides(WorldCells cells, WorldShore shore, int cell)
		{
			int sea = 0;
			for (int k = 0; k < cells.CornerCount(cell); k++)
			{
				CellKind next = shore.Kinds[cells.Neighbour(cell, k)];
				sea += next == CellKind.Sea || next == CellKind.DeepSea ? 1 : 0;
			}
			return sea;
		}

		/// The settlement's cell for a harbour light: the one of its own with the most sea beside it (the nearest its centre
		/// among equals), never its station's, which has no room; -1 where none of its cells is at the ocean's edge
		private static int HarbourCell(Settlement place, WorldCells cells, WorldShore shore, int station)
		{
			int best = -1;
			int most = 0;
			float nearest = float.PositiveInfinity;
			foreach (int c in place.cells)
			{
				int sea = c == station || shore.Kinds[c] == CellKind.Sea || shore.Kinds[c] == CellKind.DeepSea ? 0 : SeaSides(cells, shore, c);
				float away = Vector3.Distance(cells.Seeds[c], cells.Seeds[place.centre]);
				if (sea > most || sea == most && sea > 0 && away < nearest)
				{
					best = c;
					most = sea;
					nearest = away;
				}
			}
			return best;
		}

		/// The cell a town's or a village's hero stands in: its centre, or where that is its railway station (the station fills
		/// its cell, so town 34's clock tower found no room in cell 14786) the nearest other of its cells. A city's stays at
		/// its centre, where its roles are laid out round it (CityRoles)
		private static int HeroCell(Settlement place, WorldCells cells, int station)
		{
			if (place.centre != station || place.kind == SettlementKind.Capital || place.kind == SettlementKind.City)
			{
				return place.centre;
			}
			int best = place.centre;
			float nearest = float.PositiveInfinity;
			foreach (int c in place.cells)
			{
				float away = Vector3.Distance(cells.Seeds[c], cells.Seeds[place.centre]);
				if (c != station && away < nearest)
				{
					best = c;
					nearest = away;
				}
			}
			return best;
		}

		/// coast: whether one of its cells is at the ocean's edge (HarbourCell; never on the ring, whose canal and lakes are no coast)
		private static SpecialKind HeroFor(Settlement place, WorldCells cells, WorldRivers rivers, WorldCover cover, float median, bool coast)
		{
			if (place.kind == SettlementKind.Capital || place.kind == SettlementKind.City)
			{
				return SpecialKind.Downtown;
			}
			bool river = false;
			bool wooded = false;
			foreach (int c in place.cells)
			{
				river |= rivers.IsRiver(c);
				for (int k = 0; k < cells.CornerCount(c); k++)
				{
					int n = cells.Neighbour(c, k);
					wooded |= cover.Covers[n] >= Cover.Rainforest && cover.Covers[n] <= Cover.Coppice;
				}
			}
			bool high = cells.Mean[place.centre] > median;
			if (place.kind == SettlementKind.Town)
			{
				return river ? SpecialKind.BridgeHouse : coast ? SpecialKind.HarbourLight : high ? SpecialKind.ClockTower : SpecialKind.MarketHall;
			}
			return river ? SpecialKind.Mill : coast ? SpecialKind.HarbourLight : high ? SpecialKind.Chapel : wooded ? SpecialKind.GreatTree : SpecialKind.Well;
		}

		private static SpecialKind AncientFor(Cover ground, WorldShore shore, WorldCells cells, int cell, float chance)
		{
			bool coast = shore.Kinds[cell] == CellKind.Shore;
			if (coast && chance < 0.5f)
			{
				return SpecialKind.Gantry;
			}
			return ground switch
			{
				Cover.Fell or Cover.Heath or Cover.Tundra or Cover.Crag => chance < 0.6f ? SpecialKind.StandingStones : SpecialKind.Ruin,
				Cover.Rainforest or Cover.Mangrove or Cover.Bamboo or Cover.Evergreen => chance < 0.6f ? SpecialKind.Temple : SpecialKind.Ruin,
				_ => chance < 0.3f ? SpecialKind.Temple : SpecialKind.Ruin,
			};
		}

		/// Local tops: land cells whose highest ground no neighbour's beats, by height
		private static IEnumerable<(float, int)> Summits(WorldCells cells, WorldShore shore)
		{
			for (int c = 0; c < cells.Count; c++)
			{
				if (shore.Kinds[c] != CellKind.Land)
				{
					continue;
				}
				bool top = true;
				for (int k = 0; k < cells.CornerCount(c) && top; k++)
				{
					top = cells.High[cells.Neighbour(c, k)] <= cells.High[c];
				}
				if (top)
				{
					yield return (cells.High[c], c);
				}
			}
		}

		/// Each lake's deepest cell, by the lake's size
		private static IEnumerable<(float, int)> LakeIslands(WorldCells cells, WorldRivers rivers)
		{
			int[] size = new int[rivers.LakeSurface.Length];
			int[] deepest = new int[rivers.LakeSurface.Length];
			float[] depth = new float[rivers.LakeSurface.Length];
			for (int c = 0; c < cells.Count; c++)
			{
				int lake = rivers.Lake[c];
				if (lake < 0)
				{
					continue;
				}
				size[lake]++;
				float d = rivers.LakeSurface[lake] - cells.Low[c];
				if (d >= depth[lake])
				{
					depth[lake] = d;
					deepest[lake] = c;
				}
			}
			for (int lake = 0; lake < size.Length; lake++)
			{
				if (size[lake] > 0)
				{
					yield return (size[lake], deepest[lake]);
				}
			}
		}

		/// Shore cells by how much sea surrounds them: the tips of capes
		private static IEnumerable<(float, int)> Capes(WorldCells cells, WorldShore shore)
		{
			for (int c = 0; c < cells.Count; c++)
			{
				if (shore.Kinds[c] != CellKind.Shore)
				{
					continue;
				}
				// (every shore cell ranked, those with no sea beside them last and never reached: leaving them out would change
				// which of several equal capes the sort takes)
				yield return (SeaSides(cells, shore, c) / (float)cells.CornerCount(c), c);
			}
		}

		/// River cells by how far the river drops to its next cell
		private static IEnumerable<(float, int)> Falls(WorldCells cells, WorldRivers rivers, float least)
		{
			for (int c = 0; c < cells.Count; c++)
			{
				if (!rivers.IsRiver(c))
				{
					continue;
				}
				float drop = cells.Low[c] - cells.Low[rivers.Downstream[c]];
				if (drop >= least)
				{
					yield return (drop, c);
				}
			}
		}

		/// Viaduct cells by how high the track stands over the ground there
		private static IEnumerable<(float, int)> Viaducts(WorldCells cells, WorldRoutes routes)
		{
			if (routes == null)
			{
				yield break;
			}
			foreach (Route route in routes.Routes)
			{
				for (int i = 0; i < route.cells.Length; i++)
				{
					if (route.structures[i] == RouteStructure.Viaduct)
					{
						yield return (route.track[i] - cells.Mean[route.cells[i]], route.cells[i]);
					}
				}
			}
		}

		/// The natural woods (not coppice), each joined wood by its size, at its innermost cell
		private static IEnumerable<(float, int)> Woods(WorldCells cells, WorldCover cover)
		{
			bool Natural(int c) => cover.Covers[c] >= Cover.Rainforest && cover.Covers[c] <= Cover.Birch;
			int[] wood = new int[cells.Count];
			for (int c = 0; c < cells.Count; c++)
			{
				wood[c] = -1;
			}
			int id = 0;
			for (int c = 0; c < cells.Count; c++)
			{
				if (wood[c] >= 0 || !Natural(c))
				{
					continue;
				}
				List<int> members = new List<int>();
				Queue<int> queue = new Queue<int>();
				queue.Enqueue(c);
				wood[c] = id;
				while (queue.Count > 0)
				{
					int here = queue.Dequeue();
					members.Add(here);
					for (int k = 0; k < cells.CornerCount(here); k++)
					{
						int next = cells.Neighbour(here, k);
						if (wood[next] < 0 && Natural(next))
						{
							wood[next] = id;
							queue.Enqueue(next);
						}
					}
				}
				// The innermost cell: the one with the most of its neighbours in the wood
				int best = members[0];
				int bestInside = -1;
				foreach (int m in members)
				{
					int inside = 0;
					for (int k = 0; k < cells.CornerCount(m); k++)
					{
						inside += wood[cells.Neighbour(m, k)] == id ? 1 : 0;
					}
					if (inside > bestInside)
					{
						bestInside = inside;
						best = m;
					}
				}
				yield return (members.Count, best);
				id++;
			}
		}

		/// How many of each kind, in SpecialKind's order
		public int[] Counts()
		{
			int[] counts = new int[System.Enum.GetValues(typeof(SpecialKind)).Length];
			foreach (SpecialPlace place in Places)
			{
				counts[(int)place.kind]++;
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
			writer.Write(Places.Length);
			foreach (SpecialPlace place in Places)
			{
				writer.Write((byte)place.kind);
				writer.Write(place.cell);
				writer.Write(place.settlement);
			}
			writer.Flush();
			return stream.ToArray();
		}

		public static WorldSpecialPlaces FromBytes(byte[] bytes)
		{
			using MemoryStream stream = new MemoryStream(bytes);
			using BinaryReader reader = new BinaryReader(stream);
			if (reader.ReadInt32() != Magic)
			{
				throw new InvalidDataException("not a world special places file");
			}
			int version = reader.ReadInt32();
			if (version != Version)
			{
				throw new InvalidDataException($"world special places version {version}, expected {Version}: find them again");
			}
			SpecialPlaceSettings settings = JsonUtility.FromJson<SpecialPlaceSettings>(reader.ReadString());
			SpecialPlace[] places = new SpecialPlace[reader.ReadInt32()];
			for (int i = 0; i < places.Length; i++)
			{
				places[i] = new SpecialPlace { kind = (SpecialKind)reader.ReadByte(), cell = reader.ReadInt32(), settlement = reader.ReadInt32() };
			}
			return new WorldSpecialPlaces(settings, places);
		}
	}
}
