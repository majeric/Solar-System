using System;
using System.Collections.Generic;
using UnityEngine;

namespace HumbleAbode
{
	/// Grows Humble Abode's provinces over its land once the regions and places are known (Majeric, 2026-10-22:
	/// "Add the broader province regions we can add cultural details. They can be standing for countries etc.",
	/// and "Start with 6 and see how we like it").
	///
	/// The borders are not drawn: they fall out of the ground. Every region is reached from the nearest province
	/// centre by the cheapest path, where climbing and crossing water cost far more than walking over open country,
	/// so a border comes to rest on a range, a coast or a watershed - which is where real cultural borders sit,
	/// because those are the things that kept people apart.
	///
	/// A province's character is then read from the land it got, by RANKING it against the others rather than
	/// against fixed numbers. The first bake used absolute thresholds and came out with six provinces of one
	/// character, because Humble Abode's land all sits within a hundred metres or so of itself: everything counted
	/// as upland. Ranking guarantees they differ, which is the whole point of having them.
	public static class PlanetProvinces
	{
		/// How many provinces Humble Abode starts with (Majeric, 2026-10-22: "Start with 6 and see how we like it")
		public const int Count = 6;

		/// A region counts as land a province can hold when this much of it is dry
		private const float LandShare = 0.4f;

		/// What a step between neighbouring regions costs over the flat cost of 1: per hundred metres climbed, and
		/// for a region that is mostly water. Water is dear enough that a province rarely jumps a strait, and height
		/// dear enough that a range parts two of them
		private const float ClimbCost = 0.9f, WaterCost = 40f;

		/// Grows the provinces and hangs them on the map, filling in each region's province index.
		/// Returns a line per province for the bake's log
		public static string[] Grow(LandUseMap map, int seed, int count = Count)
		{
			if (map?.regions == null || map.regions.Length == 0)
			{
				return Array.Empty<string>();
			}

			List<int> land = new List<int>();
			for (int i = 0; i < map.regions.Length; i++)
			{
				map.regions[i].province = -1;
				if (map.regions[i].land >= LandShare)
				{
					land.Add(i);
				}
			}

			if (land.Count < count)
			{
				return Array.Empty<string>();
			}

			int[] centres = PickCentres(map, land, seed, count);
			int[] owner = Flood(map, centres);

			LandUseProvince[] provinces = new LandUseProvince[count];
			for (int p = 0; p < count; p++)
			{
				List<int> mine = new List<int>();
				for (int i = 0; i < owner.Length; i++)
				{
					if (owner[i] == p)
					{
						mine.Add(i);
						map.regions[i].province = p;
					}
				}

				provinces[p] = Measure(map, p, centres[p], mine);
			}

			Characterise(provinces, seed);
			map.provinces = provinces;

			string[] log = new string[count];
			for (int p = 0; p < count; p++)
			{
				LandUseProvince province = provinces[p];
				log[p] = $"{province.name}: {province.regions.Length} regions, {province.places.Length} places, " +
				         $"{province.height:F0} m, slope {province.roughness:F1}, latitude {province.latitude:F0}, " +
				         $"wetness {province.wetness:F2}, sea {province.seaDistance:F0} m - {province.Enclosure}, " +
				         $"fields {province.fieldSize:F0} m - {province.character}";
			}

			return log;
		}

		/// The provinces' starting regions, spread as far apart over the land as they will go: each after the first
		/// is the land region furthest from every centre chosen so far. Spreading them first is what stops one
		/// province swallowing half the world
		private static int[] PickCentres(LandUseMap map, List<int> land, int seed, int count)
		{
			int[] centres = new int[count];
			System.Random random = new System.Random(seed ^ 0x7F4A7C15);
			centres[0] = land[random.Next(land.Count)];

			float[] nearest = new float[map.regions.Length];
			for (int i = 0; i < nearest.Length; i++)
			{
				nearest[i] = float.MaxValue;
			}

			for (int chosen = 1; chosen < count; chosen++)
			{
				Vector3 last = map.regions[centres[chosen - 1]].site;
				int best = -1;
				float bestDistance = -1;
				foreach (int i in land)
				{
					float angle = Vector3.Angle(map.regions[i].site, last);
					if (angle < nearest[i])
					{
						nearest[i] = angle;
					}

					if (nearest[i] > bestDistance)
					{
						bestDistance = nearest[i];
						best = i;
					}
				}

				centres[chosen] = best;
			}

			return centres;
		}

		/// Every land region goes to whichever centre reaches it most cheaply: a Dijkstra out of all the centres at
		/// once, so the fronts meet where the going is hardest - on a ridge, or across water
		private static int[] Flood(LandUseMap map, int[] centres)
		{
			int n = map.regions.Length;
			int[] owner = new int[n];
			float[] cost = new float[n];
			for (int i = 0; i < n; i++)
			{
				owner[i] = -1;
				cost[i] = float.MaxValue;
			}

			// A sorted set keyed by cost then region: a priority queue without the ceremony
			SortedSet<(float Cost, int Region)> queue = new SortedSet<(float, int)>();
			for (int p = 0; p < centres.Length; p++)
			{
				owner[centres[p]] = p;
				cost[centres[p]] = 0;
				queue.Add((0f, centres[p]));
			}

			while (queue.Count > 0)
			{
				(float Cost, int Region) here = queue.Min;
				queue.Remove(here);
				if (here.Cost > cost[here.Region])
				{
					continue;
				}

				LandUseRegion region = map.regions[here.Region];
				if (region.neighbours == null)
				{
					continue;
				}

				foreach (int next in region.neighbours)
				{
					if (next < 0 || next >= n)
					{
						continue;
					}

					float through = here.Cost + Step(region, map.regions[next]);
					if (through >= cost[next])
					{
						continue;
					}

					queue.Remove((cost[next], next));
					cost[next] = through;
					owner[next] = owner[here.Region];
					queue.Add((through, next));
				}
			}

			// Open sea belongs to nobody
			for (int i = 0; i < n; i++)
			{
				if (map.regions[i].land < LandShare)
				{
					owner[i] = -1;
				}
			}

			return owner;
		}

		/// What it costs to go from one region to the next, so a province spreads along a valley far more readily
		/// than over a ridge or a sound
		private static float Step(LandUseRegion from, LandUseRegion to)
		{
			float climb = Mathf.Abs(to.height - from.height) / 100f * ClimbCost;
			float water = (1 - Mathf.Clamp01(to.land)) * WaterCost;
			return 1 + climb + water;
		}

		/// A province's own numbers: what the land it got is like, which is what its character is then read from
		private static LandUseProvince Measure(LandUseMap map, int index, int centre, List<int> regions)
		{
			LandUseProvince province = new LandUseProvince
			{
				centre = centre,
				regions = regions.ToArray(),
			};

			float height = 0, latitude = 0, wetness = 0, seaDistance = 0, slope = 0;
			foreach (int i in regions)
			{
				LandUseRegion region = map.regions[i];
				height += region.height;
				latitude += region.latitude;
				wetness += region.wetness;
				seaDistance += region.seaDistance;
				slope += region.slope;
			}

			int count = Mathf.Max(1, regions.Count);
			province.height = height / count;
			province.latitude = latitude / count;
			province.wetness = wetness / count;
			province.seaDistance = seaDistance / count;
			province.roughness = slope / count;

			List<int> places = new List<int>();
			if (map.places != null)
			{
				for (int i = 0; i < map.places.Length; i++)
				{
					if (map.places[i].centre >= 0 && map.regions[map.places[i].centre].province == index)
					{
						places.Add(i);
					}
				}
			}

			province.places = places.ToArray();
			return province;
		}

		/// Gives each province its character by ranking it against the others: the coldest is the cold one, the
		/// highest and roughest is hill country, the driest is dry country, the one lying furthest along a shore is
		/// the coast, and what is left is green lowland
		private static void Characterise(LandUseProvince[] provinces, int seed)
		{
			int n = provinces.Length;
			string[] kind = new string[n];

			Claim(kind, Order(provinces, p => p.latitude), "cold");
			Claim(kind, Order(provinces, p => p.height + p.roughness * 8), "upland");
			Claim(kind, Order(provinces, p => -p.wetness), "dry");
			Claim(kind, Order(provinces, p => -p.seaDistance), "coast");
			Claim(kind, Order(provinces, p => p.height + p.roughness * 8), "upland");
			for (int i = 0; i < n; i++)
			{
				kind[i] ??= "green";
			}

			HashSet<string> taken = new HashSet<string>();
			for (int i = 0; i < n; i++)
			{
				Dress(provinces[i], kind[i]);
				provinces[i].name = Name(kind[i], i, seed, taken);
				provinces[i].character = Character(kind[i]);
			}
		}

		/// The province indices in order of a measure, largest first
		private static int[] Order(LandUseProvince[] provinces, Func<LandUseProvince, float> measure)
		{
			int[] order = new int[provinces.Length];
			for (int i = 0; i < order.Length; i++)
			{
				order[i] = i;
			}

			Array.Sort(order, (a, b) => measure(provinces[b]).CompareTo(measure(provinces[a])));
			return order;
		}

		/// Gives the character to the first province in that order which has not taken one already
		private static void Claim(string[] kind, int[] order, string name)
		{
			foreach (int i in order)
			{
				if (kind[i] == null)
				{
					kind[i] = name;
					return;
				}
			}
		}

		/// What a character means on the ground: its enclosure, its fields, its roofs and the colour of its walls
		private static void Dress(LandUseProvince province, string kind)
		{
			switch (kind)
			{
				case "cold":
					Set(province, Enclosure.StoneWall, 70, 0.3f, 0.15f, 0.85f, 0.4f, -0.25f, 0.8f);
					break;
				case "upland":
					Set(province, Enclosure.StoneWall, 60, 0.2f, 0.3f, 0.7f, 0.6f, -0.3f, 0.7f);
					break;
				case "dry":
					Set(province, Enclosure.Open, 220, 0.85f, 0.1f, 0.2f, 0.9f, 0.1f, 0.5f);
					break;
				case "coast":
					Set(province, Enclosure.Bank, 110, 0.5f, 0.5f, 0.45f, 0.7f, 0.3f, 0.25f);
					break;
				default:
					Set(province, Enclosure.Hedge, 140, 0.6f, 0.8f, 0.5f, 0.7f, 0, 0.15f);
					break;
			}
		}

		/// Warmth is how far the walls move off white towards earth: white curved terraces are a wealthy country's
		/// building, and a province with harder land builds in what it has
		private static void Set(LandUseProvince province, Enclosure enclosure, float fieldSize, float fieldOrder,
			float orchards, float roofPitch, float solar, float grandeur, float warmth)
		{
			province.enclosure = (int)enclosure;
			province.fieldSize = fieldSize;
			province.fieldOrder = fieldOrder;
			province.orchards = orchards;
			province.roofPitch = roofPitch;
			province.solar = solar;
			province.grandeur = grandeur;
			province.tint = Color.Lerp(new Color(0.94f, 0.95f, 0.95f), new Color(0.90f, 0.80f, 0.62f), warmth);
			province.trim = Color.Lerp(new Color(0.78f, 0.84f, 0.88f), new Color(0.58f, 0.44f, 0.30f), warmth);
		}

		private static readonly string[] UplandNames = { "Highfell", "Stonereach", "Carrowmoor", "Thwaite" };
		private static readonly string[] ColdNames = { "Wintermarch", "Rimehold", "Northwold", "Frosthern" };
		private static readonly string[] DryNames = { "Sunmarch", "Dryfield", "Amberlea", "Thirlwaste" };
		private static readonly string[] CoastNames = { "Saltmere", "Havenshore", "Tidewick", "Fenmouth" };
		private static readonly string[] GreenNames = { "Greenhollow", "Appleforth", "Willowdale", "Marlbrook" };

		/// A name in the province's own character, and never one already taken
		private static string Name(string kind, int index, int seed, HashSet<string> taken)
		{
			string[] pool = kind switch
			{
				"cold" => ColdNames,
				"upland" => UplandNames,
				"dry" => DryNames,
				"coast" => CoastNames,
				_ => GreenNames,
			};

			int start = Mathf.Abs(seed / 7 + index * 3) % pool.Length;
			for (int i = 0; i < pool.Length; i++)
			{
				string name = pool[(start + i) % pool.Length];
				if (taken.Add(name))
				{
					return name;
				}
			}

			return pool[start] + " " + (index + 1);
		}

		private static string Character(string kind)
		{
			return kind switch
			{
				"cold" => "cold high country: stone walls, small fields, steep roofs and plain building",
				"upland" => "hill country: dry stone walls following the ground, small awkward fields, sober building",
				"dry" => "open dry country: few walls, wide ruled fields, flat roofs turned to the sun",
				"coast" => "coast: earth banks against the wind, middling fields, orchards and a prosperous look",
				_ => "green lowland: clipped hedges, ordered fields, orchards everywhere",
			};
		}
	}
}
