using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace HumbleAbode
{
	/// The numbers behind the planet's land use: how many regions, and the rules that label them
	[Serializable]
	public class LandUseSettings
	{
		public int seed = 300926;

		[Header("Regions")]
		[Tooltip("How many regions over the whole sphere. Humble Abode's surface is 452 km², so 1,000 regions are about " +
		         "0.45 km² each, some 700 m across; 2,000 are 0.23 km², some 500 m")]
		public int regions = 2000;
		[Tooltip("Lloyd relaxation steps: each moves every site to the middle of its region, so the regions even out")]
		public int relax = 4;
		[Tooltip("How far each site starts off its place on the Fibonacci spiral (share of the spacing), so the " +
		         "regions aren't a regular pattern")]
		[Range(0, 0.5f)] public float jitter = 0.35f;
		[Tooltip("Samples of the planet's heights over the sphere (each read three times, for the slope)")]
		public int samples = 524288;
		[Tooltip("The step for measuring slope (m)")]
		public float slopeStep = 20;

		[Header("Water")]
		[Tooltip("A region is water when less than this share of it is dry land")]
		[Range(0, 1)] public float waterShare = 0.35f;
		[Tooltip("A body of water this many regions or fewer is a lake; bigger is the sea")]
		public int lakeRegions = 16;

		[Header("The wild")]
		[Tooltip("Mean slope (degrees) above which a region is mountain")]
		public float mountainSlope = 33;
		[Tooltip("Mean height (m) above which a region is mountain")]
		public float mountainHeight = 420;
		[Tooltip("A coastal region lower than this (m) and gentler than beachSlope is beach")]
		public float beachHeight = 30;
		public float beachSlope = 16;
		[Tooltip("A region lower than this (m), gentler than marshSlope and wetter than marshWetness is marsh")]
		public float marshHeight = 40;
		public float marshSlope = 12;
		[Range(0, 1)] public float marshWetness = 0.9f;
		[Tooltip("How much a regional noise moves the wetness when choosing forest, grassland or scrub")]
		public float coverNoise = 0.35f;
		[Tooltip("Size of that noise over the ground (m)")]
		public float coverNoiseScale = 2500;

		[Header("Towns")]
		public int towns = 4;
		[Tooltip("The steepest mean slope (degrees) for a town's centre, and for its suburbs")]
		public float townSlope = 10;
		public float suburbSlope = 16;
		[Tooltip("The highest a town's centre may be (m above the sea)")]
		public float townHeight = 250;
		[Tooltip("A town's centre must be this close to water (m; 0 is on the coast or a lake shore)")]
		public float townWater = 400;
		[Tooltip("Suburbs round a town's centre: at most, and at least (fewer and it's no place for a town)")]
		public int suburbs = 6;
		public int minSuburbs = 2;
		[Tooltip("The fields a town works, radiating out from it: at most this many regions")]
		public int farmland = 12;
		[Tooltip("The steepest farmland (degrees)")]
		public float farmSlope = 22;
		[Tooltip("Least distance between two towns' centres (m)")]
		public float townSeparation = 3500;

		[Header("Villages, posts and ruins")]
		public int villages = 3;
		public float villageSeparation = 3000;
		public float villageWater = 1200;
		public int posts = 5;
		[Tooltip("Share of the wild land left with ruins of what was taken down for the rewilding")]
		[Range(0, 0.2f)] public float ruinsShare = 0.04f;

		[Header("Cities (a pass of their own after everything else: nothing above changes)")]
		public int cities = 3;
		[Tooltip("Least distance from a city's core to a town's, a village's or the elevator's centre (m)")]
		public float citySeparation = 3000;
		[Tooltip("Least distance between two cities' cores (m)")]
		public float cityGap = 5000;
		[Tooltip("Regions in a city: districts round the core, parks, suburbs and farmland beyond (at most)")]
		public int cityDistricts = 6, cityParks = 2, citySuburbs = 6, cityFarmland = 5;
		[Tooltip("The steepest ground for a city's core and districts (degrees)")]
		public float citySlope = 14;
		[Tooltip("The highest a city's core stands (m) and the furthest it lies from the sea (m)")]
		public float cityHeight = 300, cityWater = 1500;
		[Tooltip("At least this many free gentle regions round the core, and this many in the city in all")]
		public int cityMinDistricts = 3, cityMinRegions = 9;
	}

	/// Divides a planet into Voronoi regions and labels each from its ground, its climate and its neighbours: nearly
	/// all wild (by latitude band, height, slope and wetness), with a few towns where it's flat by the water, their
	/// suburbs and the fields they work, villages, ruins, the elevator's base and a few stewardship posts.
	///
	/// The steps: sites on a Fibonacci spiral, jittered, then relaxed (Lloyd) so the regions are about one size; an
	/// even spread of samples over the sphere, each given to its nearest site, gives every region its share of the
	/// planet's heights and slopes, and the samples on a border between two regions give the neighbours. Everything is
	/// deterministic from the seed and the heights.
	public static class PlanetLandUse
	{
		/// Reads the planet's radius (m from its centre) in each of these directions (in the planet's frame)
		public delegate float[] HeightReader(Vector3[] directions);

		private const float Golden = 2.39996323f;   // the golden angle, radians

		/// Evenly spread unit directions: the Fibonacci spiral, optionally jittered across the spacing
		public static Vector3[] Fibonacci(int n, float jitter, uint seed)
		{
			Vector3[] points = new Vector3[n];
			WildRandom rng = new WildRandom(seed);
			float spacing = Mathf.Sqrt(4 * Mathf.PI / n);
			for (int i = 0; i < n; i++)
			{
				float y = 1 - (i + 0.5f) * 2 / n;
				float r = Mathf.Sqrt(Mathf.Max(0, 1 - y * y));
				float phi = i * Golden;
				Vector3 p = new Vector3(Mathf.Cos(phi) * r, y, Mathf.Sin(phi) * r);
				if (jitter > 0)
				{
					Tangents(p, out Vector3 east, out Vector3 north);
					float a = rng.Next() * Mathf.PI * 2;
					float d = Mathf.Sqrt(rng.Next()) * jitter * spacing;
					p = (p + (east * Mathf.Cos(a) + north * Mathf.Sin(a)) * d).normalized;
				}

				points[i] = p;
			}

			return points;
		}

		/// East and north at a direction (spin axis up); near the poles any perpendicular pair
		public static void Tangents(Vector3 p, out Vector3 east, out Vector3 north)
		{
			east = Vector3.Cross(Vector3.up, p);
			if (east.sqrMagnitude < 1e-8f)
			{
				east = Vector3.Cross(Vector3.forward, p);
			}
			east.Normalize();
			north = Vector3.Cross(p, east);
		}

		/// The elevator's site the way SpaceElevator.FindSite chooses it (the highest flat dry land on the equator,
		/// every 5°), from the heights instead of the collider. Zero if there's none.
		public static Vector3 ElevatorSite(HeightReader heights, float sea, float step = 47)
		{
			Vector3[] dirs = new Vector3[72 * 3];
			for (int k = 0; k < 72; k++)
			{
				Vector3 d = Quaternion.AngleAxis(k * 5f, Vector3.up) * Vector3.forward;
				Tangents(d, out Vector3 east, out Vector3 north);
				float a = step / sea;
				dirs[k * 3] = d;
				dirs[k * 3 + 1] = (d + east * a).normalized;
				dirs[k * 3 + 2] = (d + north * a).normalized;
			}

			float[] r = heights(dirs);
			float best = -1f;
			Vector3 site = Vector3.zero;
			for (int k = 0; k < 72; k++)
			{
				float h = r[k * 3];
				float gx = (r[k * 3 + 1] - h) / step;
				float gy = (r[k * 3 + 2] - h) / step;
				float flat = 1 / Mathf.Sqrt(1 + gx * gx + gy * gy);
				float score = (h - sea) * flat;
				if (h > sea + 20 && flat > 0.9f && score > best)
				{
					best = score;
					site = dirs[k * 3];
				}
			}

			return site;
		}

		public static LandUseMap Generate(LandUseSettings s, ClimateSettings climate, float sea, Vector3 elevatorSite,
			HeightReader heights, StringBuilder log = null)
		{
			int n = s.regions;
			uint seed = (uint)s.seed;
			LandUseMap map = new LandUseMap { seed = s.seed, seaRadius = sea, samples = s.samples };
			map.regionArea = 4 * Mathf.PI * sea * sea / n;

			// ---- Samples of the planet: each direction, and a step east and north of it for the slope
			Vector3[] samples = Fibonacci(s.samples, 0, 0);
			int m = samples.Length;
			Vector3[] dirs = new Vector3[m * 3];
			float stepAngle = s.slopeStep / sea;
			for (int k = 0; k < m; k++)
			{
				Tangents(samples[k], out Vector3 east, out Vector3 north);
				dirs[k] = samples[k];
				dirs[m + k] = (samples[k] + east * stepAngle).normalized;
				dirs[2 * m + k] = (samples[k] + north * stepAngle).normalized;
			}

			float[] radii = heights(dirs);
			float[] height = new float[m];
			float[] slope = new float[m];
			for (int k = 0; k < m; k++)
			{
				height[k] = radii[k] - sea;
				float gx = (radii[m + k] - radii[k]) / s.slopeStep;
				float gy = (radii[2 * m + k] - radii[k]) / s.slopeStep;
				slope[k] = Mathf.Atan(Mathf.Sqrt(gx * gx + gy * gy)) * Mathf.Rad2Deg;
			}

			// ---- Sites, relaxed: each moved to the mean of the samples nearest it
			Vector3[] sites = Fibonacci(n, s.jitter, seed);
			for (int it = 0; it < s.relax; it++)
			{
				SiteGrid grid = new SiteGrid(sites);
				Vector3[] sums = new Vector3[n];
				for (int k = 0; k < m; k++)
				{
					sums[grid.Nearest(samples[k])] += samples[k];
				}
				for (int i = 0; i < n; i++)
				{
					if (sums[i].sqrMagnitude > 1e-12f)
					{
						sites[i] = sums[i].normalized;
					}
				}
			}

			// ---- Each sample to its region; the samples on a border make the neighbours
			SiteGrid final = new SiteGrid(sites);
			int[] count = new int[n];
			int[] landCount = new int[n];
			double[] sumHeight = new double[n];
			double[] sumSlope = new double[n];
			float[] peak = new float[n];
			for (int i = 0; i < n; i++)
			{
				peak[i] = float.MinValue;
			}
			Dictionary<long, int> borders = new Dictionary<long, int>();
			float sampleChord = Mathf.Sqrt(4 * Mathf.PI / m);
			for (int k = 0; k < m; k++)
			{
				int a = final.Nearest2(samples[k], out int b, out float d1, out float d2);
				count[a]++;
				peak[a] = Mathf.Max(peak[a], height[k]);
				if (height[k] > 0)
				{
					landCount[a]++;
					sumHeight[a] += height[k];
					sumSlope[a] += slope[k];
				}

				if (b >= 0 && Mathf.Sqrt(d2) - Mathf.Sqrt(d1) < sampleChord * 1.5f)
				{
					long key = a < b ? (long)a * n + b : (long)b * n + a;
					borders.TryGetValue(key, out int c);
					borders[key] = c + 1;
				}
			}

			List<int>[] neighbours = new List<int>[n];
			for (int i = 0; i < n; i++)
			{
				neighbours[i] = new List<int>();
			}
			foreach (KeyValuePair<long, int> pair in borders)
			{
				if (pair.Value < 2)
				{
					continue; // corners touching
				}
				int a = (int)(pair.Key / n);
				int b = (int)(pair.Key % n);
				neighbours[a].Add(b);
				neighbours[b].Add(a);
			}

			LandUseRegion[] regions = new LandUseRegion[n];
			for (int i = 0; i < n; i++)
			{
				neighbours[i].Sort();
				float land = count[i] > 0 ? landCount[i] / (float)count[i] : 0;
				regions[i] = new LandUseRegion
				{
					site = sites[i],
					land = land,
					height = landCount[i] > 0 ? (float)(sumHeight[i] / landCount[i]) : 0,
					slope = landCount[i] > 0 ? (float)(sumSlope[i] / landCount[i]) : 0,
					peak = peak[i],
					neighbours = neighbours[i].ToArray(),
					latitude = Climate.Latitude(sites[i]),
				};
			}

			map.regions = regions;
			float Distance(int a, int b) => Mathf.Acos(Mathf.Clamp(Vector3.Dot(sites[a], sites[b]), -1, 1)) * sea;

			// ---- Water: the sea, and small bodies of water cut off from it are lakes
			LandUse[] use = new LandUse[n];
			bool[] water = new bool[n];
			for (int i = 0; i < n; i++)
			{
				water[i] = regions[i].land < s.waterShare;
			}
			bool[] seen = new bool[n];
			for (int i = 0; i < n; i++)
			{
				if (!water[i] || seen[i])
				{
					continue;
				}
				List<int> body = new List<int> { i };
				seen[i] = true;
				for (int q = 0; q < body.Count; q++)
				{
					foreach (int j in neighbours[body[q]])
					{
						if (!water[j] || seen[j])
						{
							continue;
						}
						seen[j] = true;
						body.Add(j);
					}
				}

				foreach (int j in body)
				{
					use[j] = body.Count <= s.lakeRegions ? LandUse.Lake : LandUse.Sea;
				}
			}

			// ---- Distance to the water over the land (Dijkstra from the shore)
			bool[] shore = new bool[n];
			float[] dist = new float[n];
			SortedSet<(float, int)> queue = new SortedSet<(float, int)>();
			for (int i = 0; i < n; i++)
			{
				dist[i] = water[i] ? 0 : float.MaxValue;
				if (water[i])
				{
					continue;
				}
				foreach (int j in neighbours[i])
				{
					if (water[j])
					{
						shore[i] = true;
					}
				}

				if (shore[i])
				{
					dist[i] = 0;
					queue.Add((0, i));
				}
			}

			while (queue.Count > 0)
			{
				(float d, int i) = queue.Min;
				queue.Remove(queue.Min);
				foreach (int j in neighbours[i])
				{
					if (water[j])
					{
						continue;
					}
					float nd = d + Distance(i, j);
					if (nd >= dist[j])
					{
						continue;
					}
					if (dist[j] < float.MaxValue)
					{
						queue.Remove((dist[j], j));
					}
					dist[j] = nd;
					queue.Add((nd, j));
				}
			}

			for (int i = 0; i < n; i++)
			{
				regions[i].seaDistance = dist[i] < float.MaxValue ? dist[i] : 20000;
			}

			// ---- Climate, and the wild each land region grows
			for (int i = 0; i < n; i++)
			{
				LandUseRegion r = regions[i];
				ClimateSample c = Climate.Sample(r.site, r.height, r.seaDistance, climate);
				r.coldness = c.coldness;
				r.wetness = c.wetness;
				r.band = (int)c.Dominant;
				if (water[i])
				{
					continue;
				}
				use[i] = WildCover(r, c, shore[i], s, sea);
			}

			// One pass of smoothing: a forest, grassland or scrub region mostly surrounded by one other of those
			// takes it, so the cover comes in patches rather than speckles
			LandUse[] smoothed = (LandUse[])use.Clone();
			for (int i = 0; i < n; i++)
			{
				if (!Soft(use[i]))
				{
					continue;
				}
				Dictionary<LandUse, int> votes = new Dictionary<LandUse, int>();
				foreach (int j in neighbours[i])
				{
					if (!Soft(use[j]))
					{
						continue;
					}
					votes.TryGetValue(use[j], out int v);
					votes[use[j]] = v + 1;
				}

				foreach (KeyValuePair<LandUse, int> vote in votes)
				{
					if (vote.Key != use[i] && vote.Value * 2 > neighbours[i].Count)
					{
						smoothed[i] = vote.Key;
					}
				}
			}

			use = smoothed;
			LandUse[] wild = (LandUse[])use.Clone();

			// ---- The places left behind and still working
			List<LandUsePlace> places = new List<LandUsePlace>();
			bool[] claimed = new bool[n];
			NameMaker names = new NameMaker(seed);

			// The elevator's base
			if (elevatorSite != Vector3.zero)
			{
				int e = map.RegionAt(elevatorSite);
				map.elevatorRegion = e;
				use[e] = LandUse.ElevatorBase;
				claimed[e] = true;
				regions[e].place = places.Count;
				places.Add(new LandUsePlace { name = "The Elevator", kind = "elevator", centre = e, regions = new[] { e } });
			}

			bool Buildable(int i, float maxSlope) =>
				!water[i] && !claimed[i] && regions[i].slope <= maxSlope && regions[i].Band != ClimateBand.Polar &&
				wild[i] != LandUse.Mountain && wild[i] != LandUse.Ice && wild[i] != LandUse.Tundra &&
				wild[i] != LandUse.Marsh;

			float Near(int i)
			{
				float nearest = float.MaxValue;
				foreach (LandUsePlace place in places)
				{
					if (place.kind == "post")
					{
						continue;
					}
					nearest = Mathf.Min(nearest, Distance(i, place.centre));
				}

				return nearest;
			}

			bool ByLake(int i)
			{
				foreach (int j in neighbours[i])
				{
					if (use[j] == LandUse.Lake)
					{
						return true;
					}
				}

				return false;
			}

			// Towns: where it's flat, low and by the water, with room for suburbs round the centre
			List<(float score, int i)> candidates = new List<(float score, int i)>();
			for (int i = 0; i < n; i++)
			{
				LandUseRegion r = regions[i];
				if (!Buildable(i, s.townSlope) || r.height > s.townHeight || r.seaDistance > s.townWater)
				{
					continue;
				}
				int room = 0;
				foreach (int j in neighbours[i])
				{
					if (Buildable(j, s.suburbSlope))
					{
						room++;
					}
				}

				if (room < s.minSuburbs)
				{
					continue;
				}
				float score = 1 - r.slope / s.townSlope;
				score += r.seaDistance <= 0 ? 1 : 0.5f;
				score += ByLake(i) ? 0.4f : 0;
				score += 0.15f * room;
				score += r.Band switch
				{
					ClimateBand.Temperate => 0.6f,
					ClimateBand.Warm => 0.5f,
					ClimateBand.Tropical => 0.35f,
					_ => 0.1f,
				};
				score += Hash01(seed, i, 1) * 0.5f;
				candidates.Add((score, i));
			}

			candidates.Sort((a, b) => b.score.CompareTo(a.score));
			int townCount = 0;
			foreach ((float _, int i) in candidates)
			{
				if (townCount >= s.towns)
				{
					break;
				}
				if (claimed[i] || Near(i) < s.townSeparation)
				{
					continue;
				}

				// The suburbs: the flattest free neighbours
				List<int> ring = new List<int>();
				foreach (int j in neighbours[i])
				{
					if (Buildable(j, s.suburbSlope))
					{
						ring.Add(j);
					}
				}

				if (ring.Count < s.minSuburbs)
				{
					continue;
				}
				ring.Sort((a, b) => regions[a].slope.CompareTo(regions[b].slope));
				if (ring.Count > s.suburbs)
				{
					ring.RemoveRange(s.suburbs, ring.Count - s.suburbs);
				}

				int index = places.Count;
				List<int> town = new List<int> { i };
				use[i] = LandUse.TownCentre;
				claimed[i] = true;
				foreach (int j in ring)
				{
					use[j] = LandUse.Suburb;
					claimed[j] = true;
					town.Add(j);
				}

				// The fields beyond: gentle land round the town, meadow and orchard, worked and kept
				List<int> farms = new List<int>();
				foreach (int t in town.ToArray())
				{
					foreach (int j in neighbours[t])
					{
						if (farms.Count >= s.farmland)
						{
							break;
						}
						if (!Buildable(j, s.farmSlope) || wild[j] == LandUse.Beach)
						{
							continue;
						}
						claimed[j] = true;
						use[j] = Hash01(seed, j, 2) < OrchardShare(regions[j].Band) ? LandUse.Orchard : LandUse.Meadow;
						farms.Add(j);
					}
				}

				town.AddRange(farms);
				foreach (int j in town)
				{
					regions[j].place = index;
				}
				places.Add(new LandUsePlace
				{
					name = names.Town(shore[i], ByLake(i)),
					kind = "town",
					centre = i,
					regions = town.ToArray(),
				});
				townCount++;
			}

			// Villages: one region, a little farmland, not so particular about the water
			candidates.Clear();
			for (int i = 0; i < n; i++)
			{
				LandUseRegion r = regions[i];
				if (!Buildable(i, s.suburbSlope) || r.seaDistance > s.villageWater)
				{
					continue;
				}
				candidates.Add((1 - r.slope / s.suburbSlope + Hash01(seed, i, 3), i));
			}

			candidates.Sort((a, b) => b.score.CompareTo(a.score));
			int villageCount = 0;
			foreach ((float _, int i) in candidates)
			{
				if (villageCount >= s.villages)
				{
					break;
				}
				if (claimed[i] || Near(i) < s.villageSeparation)
				{
					continue;
				}
				int index = places.Count;
				List<int> village = new List<int> { i };
				use[i] = LandUse.Village;
				claimed[i] = true;
				foreach (int j in neighbours[i])
				{
					if (village.Count >= 3)
					{
						break;
					}
					if (!Buildable(j, s.farmSlope) || wild[j] == LandUse.Beach)
					{
						continue;
					}
					claimed[j] = true;
					use[j] = Hash01(seed, j, 4) < OrchardShare(regions[j].Band) ? LandUse.Orchard : LandUse.Meadow;
					village.Add(j);
				}

				foreach (int j in village)
				{
					regions[j].place = index;
				}
				places.Add(new LandUsePlace
				{
					name = names.Village(shore[i], ByLake(i)),
					kind = "village",
					centre = i,
					regions = village.ToArray(),
				});
				villageCount++;
			}

			// Stewardship posts: spread far from everything else and from each other, over the wild land (the polar
			// band included: someone watches the ice)
			for (int p = 0; p < s.posts; p++)
			{
				int best = -1;
				float bestScore = float.MinValue;
				for (int i = 0; i < n; i++)
				{
					if (water[i] || claimed[i] || wild[i] == LandUse.Ice || regions[i].slope > s.suburbSlope * 1.5f)
					{
						continue;
					}
					float nearest = float.MaxValue;
					foreach (LandUsePlace place in places)
					{
						nearest = Mathf.Min(nearest, Distance(i, place.centre));
					}
					float score = Mathf.Min(nearest, 12000) * (0.8f + 0.4f * Hash01(seed, i, 5));
					if (score > bestScore)
					{
						bestScore = score;
						best = i;
					}
				}

				if (best < 0)
				{
					break;
				}
				LandUseRegion r = regions[best];
				use[best] = LandUse.Stewardship;
				claimed[best] = true;
				r.place = places.Count;
				places.Add(new LandUsePlace
				{
					name = names.Post(),
					kind = "post",
					centre = best,
					regions = new[] { best },
				});
			}

			// What each post does: the highest watches the weather, the rest share out seed stations (in the woods
			// and the wet), solar arrays and weather masts in turn
			List<LandUsePlace> posts = places.FindAll(x => x.kind == "post");
			posts.Sort((a, b) => regions[b.centre].peak.CompareTo(regions[a.centre].peak));
			string[] jobs = { "weather mast", "seed station", "solar array" };
			for (int p = 0; p < posts.Count; p++)
			{
				LandUse w = wild[posts[p].centre];
				posts[p].detail = p == 0 ? jobs[0] : w == LandUse.Forest || w == LandUse.Marsh ? jobs[1] : jobs[(p + 1) % 3];
			}

			// Ruins: a few of the wild regions keep the foundations and stumps of what was taken down, more often
			// where it's flat and low (where people once lived)
			for (int i = 0; i < n; i++)
			{
				if (water[i] || claimed[i] || wild[i] == LandUse.Ice || regions[i].Band == ClimateBand.Polar)
				{
					continue;
				}
				float flat = Mathf.Clamp(1.5f - regions[i].slope / 30, 0.4f, 1.5f);
				if (Hash01(seed, i, 6) < s.ruinsShare * flat)
				{
					use[i] = LandUse.Ruins;
				}
			}

			// Cities: a pass of their own, after everything else and from their own random stream (salts 20+), so the
			// towns, villages, posts, ruins and wild above are exactly as they were. Only free wild land is taken (no
			// ruins, nothing claimed), on the largest flat, low, coastal stretches well away from the other places,
			// preferring a climate band no other city has
			List<ClimateBand> cityBands = new List<ClimateBand>();
			bool Free(int i, float maxSlope) => Buildable(i, maxSlope) && use[i] != LandUse.Ruins;
			for (int c = 0; c < s.cities; c++)
			{
				int best = -1;
				float bestScore = float.MinValue;
				for (int i = 0; i < n; i++)
				{
					LandUseRegion r = regions[i];
					if (!Free(i, s.citySlope) || r.height > s.cityHeight || r.seaDistance > s.cityWater)
					{
						continue;
					}
					bool far = true;
					foreach (LandUsePlace place in places)
					{
						if (place.kind == "post")
						{
							continue;
						}
						float gap = place.kind == "city" ? s.cityGap : s.citySeparation;
						if (Distance(i, place.centre) < gap)
						{
							far = false;
						}
					}

					if (!far)
					{
						continue;
					}
					// Room: the free gentle regions round it (the districts' ring) and the ring beyond; too few and it's
					// a town, not a city
					HashSet<int> inner = new HashSet<int>();
					HashSet<int> outer = new HashSet<int>();
					foreach (int j in neighbours[i])
					{
						if (!Free(j, s.citySlope))
						{
							continue;
						}
						inner.Add(j);
					}

					foreach (int j in inner)
					{
						foreach (int k in neighbours[j])
						{
							if (k != i && !inner.Contains(k) && Free(k, s.farmSlope))
							{
								outer.Add(k);
							}
						}
					}

					if (inner.Count < s.cityMinDistricts || 1 + inner.Count + outer.Count < s.cityMinRegions)
					{
						continue;
					}
					int room = 2 * inner.Count + outer.Count;
					float score = room * 0.1f + (1 - r.slope / s.citySlope) + (r.seaDistance <= 0 ? 1 : 0) + (1 - r.height / s.cityHeight) * 0.5f;
					// Spread over the climate bands if the land allows
					score += cityBands.Contains(r.Band) ? -5 : 0;
					score += Hash01(seed, i, 20) * 0.5f;
					if (score > bestScore)
					{
						bestScore = score;
						best = i;
					}
				}

				if (best < 0)
				{
					break;
				}
				int index = places.Count;
				List<int> city = new List<int> { best };
				use[best] = LandUse.CityCore;
				claimed[best] = true;
				cityBands.Add(regions[best].Band);

				// Take a ring outward from the city so far: the flattest free regions first
				List<int> Ring(float maxSlope, bool noBeach)
				{
					List<int> ring = new List<int>();
					foreach (int t in city)
					{
						foreach (int j in neighbours[t])
						{
							if (ring.Contains(j) || !Free(j, maxSlope) || (noBeach && wild[j] == LandUse.Beach))
							{
								continue;
							}
							ring.Add(j);
						}
					}

					ring.Sort((a, b) => regions[a].slope.CompareTo(regions[b].slope));
					return ring;
				}

				void Take(List<int> ring, int most, Func<int, LandUse> label)
				{
					for (int k = 0; k < ring.Count && k < most; k++)
					{
						int j = ring[k];
						use[j] = label(j);
						claimed[j] = true;
						city.Add(j);
					}
				}

				Take(Ring(s.citySlope, false), s.cityDistricts, _ => LandUse.CityDistrict);
				// Parks: the gentlest of the next ring, the rest of it suburbs
				List<int> next = Ring(s.suburbSlope, false);
				Take(next, s.cityParks, _ => LandUse.CityPark);
				Take(Ring(s.suburbSlope, false), s.citySuburbs, _ => LandUse.Suburb);
				Take(Ring(s.farmSlope, true), s.cityFarmland,
					j => Hash01(seed, j, 21) < OrchardShare(regions[j].Band) ? LandUse.Orchard : LandUse.Meadow);
				foreach (int j in city)
				{
					regions[j].place = index;
				}
				places.Add(new LandUsePlace
				{
					name = names.Town(shore[best], ByLake(best)),
					kind = "city",
					centre = best,
					regions = city.ToArray(),
				});
			}

			for (int i = 0; i < n; i++)
			{
				regions[i].use = (int)use[i];
				regions[i].label = use[i].ToString();
				regions[i].wild = (int)wild[i];
			}

			map.places = places.ToArray();

			// The provinces last: grown over the finished land, and they need the places to know which
			// settlements stand in each of them (PlanetProvinces)
			string[] provinceLog = PlanetProvinces.Grow(map, s.seed);
			if (log != null)
			{
				foreach (string line in provinceLog)
				{
					log.AppendLine(line);
				}
			}

			if (log != null)
			{
				List<float> land = new List<float>();
				List<float> slopes = new List<float>();
				int degree = 0;
				for (int i = 0; i < n; i++)
				{
					degree += neighbours[i].Count;
					if (water[i])
					{
						continue;
					}
					land.Add(regions[i].height);
					slopes.Add(regions[i].slope);
				}

				land.Sort();
				slopes.Sort();
				string P(List<float> v) => v.Count == 0 ? "-" :
					$"p10 {v[v.Count / 10]:F0}, p50 {v[v.Count / 2]:F0}, p90 {v[v.Count * 9 / 10]:F0}, max {v[v.Count - 1]:F0}";
				log.AppendLine($"regions {n}, land {land.Count}, mean neighbours {degree / (float)n:F2}, area each {map.regionArea / 1e6f:F3} km²");
				log.AppendLine($"land height (m): {P(land)}");
				log.AppendLine($"land slope (deg): {P(slopes)}");
				int[] tally = new int[Enum.GetValues(typeof(LandUse)).Length];
				foreach (LandUse u in use)
				{
					tally[(int)u]++;
				}
				for (int u = 0; u < tally.Length; u++)
				{
					log.AppendLine($"  {(LandUse)u}: {tally[u]}");
				}
				foreach (LandUsePlace place in places)
				{
					log.AppendLine($"{place.kind} {place.name} {place.detail}: {place.regions.Length} regions, centre {place.centre}, " +
					               $"height {regions[place.centre].height:F0} m, slope {regions[place.centre].slope:F1}, " +
					               $"latitude {regions[place.centre].latitude:F0}");
				}
			}

			return map;
		}

		private static bool Soft(LandUse u) => u == LandUse.Forest || u == LandUse.Grassland || u == LandUse.Scrub;

		private static float OrchardShare(ClimateBand band) => band switch
		{
			ClimateBand.Tropical => 0.5f,
			ClimateBand.Warm => 0.55f,
			ClimateBand.Temperate => 0.35f,
			_ => 0.15f,
		};

		/// The wild a land region grows: ice and tundra by the cold, mountain by height and slope, beach and marsh
		/// by the water, then forest, grassland or scrub by band and wetness (a regional noise moves the wetness, so
		/// each band has its woods and its open country). The planet is small and nowhere is far from the sea, so
		/// nearly all its land is wet (0.6-1): the thresholds sit in that range.
		private static LandUse WildCover(LandUseRegion r, ClimateSample c, bool shore, LandUseSettings s, float sea)
		{
			if (c.ice > 0.5f)
			{
				return LandUse.Ice;
			}
			ClimateBand band = c.Dominant;
			if (r.slope > s.mountainSlope || r.height > s.mountainHeight)
			{
				return band == ClimateBand.Polar ? LandUse.Ice : LandUse.Mountain;
			}
			if (band == ClimateBand.Polar)
			{
				return LandUse.Tundra;
			}
			if (shore && r.height < s.beachHeight && r.slope < s.beachSlope && band != ClimateBand.Boreal)
			{
				return LandUse.Beach;
			}
			if (r.height < s.marshHeight && r.slope < s.marshSlope && c.wetness > s.marshWetness)
			{
				return LandUse.Marsh;
			}

			Vector3 p = r.site * (sea / Mathf.Max(1, s.coverNoiseScale));
			float w = c.wetness + ClimateNoise.Fbm(p, s.seed + 21, 2) * 2 * s.coverNoise;
			switch (band)
			{
				case ClimateBand.Tropical:
					return w > 0.8f ? LandUse.Forest : w > 0.65f ? LandUse.Grassland : LandUse.Scrub;
				case ClimateBand.Warm:
					return w > 0.95f ? LandUse.Forest : w > 0.78f ? LandUse.Grassland : LandUse.Scrub;
				case ClimateBand.Temperate:
					return w > 0.8f ? LandUse.Forest : w > 0.64f ? LandUse.Grassland : LandUse.Scrub;
				default:
					return w > 0.7f ? LandUse.Forest : LandUse.Tundra;
			}
		}

		private static float Hash01(uint seed, int i, int salt)
		{
			WildRandom rng = new WildRandom(seed * 2654435761u ^ (uint)(i * 40503 + salt * 9176 + 1));
			rng.Next();
			return rng.Next();
		}

		/// Made-up place names in the civilisation's plain English style: a word for what was there and an ending
		/// for the kind of place (coast, lake shore or inland), never the same twice
		private class NameMaker
		{
			private static readonly string[] Heads =
			{
				"Amber", "Linden", "Heron", "Willow", "Sorrel", "Fern", "Lark", "Clover", "Alder", "Rowan", "Bramble",
				"Hazel", "Marten", "Wren", "Thistle", "Sedge", "Kestrel", "Juniper", "Tansy", "Oriel",
				"Saffron", "Plover", "Quill", "Larch", "Sundew", "Eider", "Osier", "Campion", "Teasel",
			};

			private static readonly string[] Coast = { "haven", "mouth", "strand", "sound", "wick", "port" };
			private static readonly string[] Lake = { "mere", "water", "holm" };
			private static readonly string[] Inland = { "ford", "stead", "field", "combe", "ley", "dale", "hurst" };
			private static readonly string[] Posts = { "Post", "Station", "Watch", "Lookout" };

			private WildRandom _state;
			private readonly HashSet<string> _used = new();

			public NameMaker(uint seed)
			{
				_state = new WildRandom(seed ^ 0x5A17u);
			}

			private string Pick(string[] from) => from[Mathf.Min(from.Length - 1, (int)(_state.Next() * from.Length))];

			private string Unique(Func<string> make)
			{
				for (int tries = 0; tries < 50; tries++)
				{
					string name = make();
					if (_used.Add(name))
					{
						return name;
					}
				}

				return make() + " " + _used.Count;
			}

			private readonly HashSet<string> _heads = new();

			/// A head word not used yet, so two places never share one ("Osierport" and "Osiermouth")
			private string Head()
			{
				for (int tries = 0; tries < 50; tries++)
				{
					string head = Pick(Heads);
					if (_heads.Add(head))
					{
						return head;
					}
				}

				return Pick(Heads);
			}

			private string Place(bool coast, bool lake)
			{
				string head = Head();
				string tail = Pick(lake ? Lake : coast ? Coast : Inland);
				return head + tail;
			}

			public string Town(bool coast, bool lake) => Unique(() => Place(coast, lake));
			public string Village(bool coast, bool lake) => Unique(() => Place(coast, lake));
			public string Post() => Unique(() => Head() + " " + Pick(Posts));
		}
	}
}
