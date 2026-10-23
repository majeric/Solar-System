using System;
using UnityEngine;

namespace HumbleAbode
{
	/// What a region of Humble Abode is: worked country, the wild that is kept rather than left alone, and the
	/// places themselves. Nothing here is completely wild (Majeric, 2026-10-22). The order is kept stable: the stored
	/// map holds these as numbers.
	public enum LandUse
	{
		// Water
		Sea,
		Lake,

		// The wild
		Beach,
		Marsh,
		Grassland,
		Scrub,
		Forest,
		Mountain,
		Tundra,
		Ice,

		// The worked land round a settlement, which takes up more room than the settlement does (Majeric,
		// 2026-10-22: "Fields should be an extension of settlements but take up more room")
		Meadow,
		Orchard,

		// Left behind
		TownCentre,
		Suburb,
		Village,
		Ruins,

		// Still working
		ElevatorBase,
		Stewardship,

		// Cities, added after everything else (appended so the stored numbers above don't shift): the core of towers
		// round a square, the mid-rise districts round it, and its parks (a city's suburbs and farmland use Suburb,
		// Meadow and Orchard)
		CityCore,
		CityDistrict,
		CityPark,
	}

	/// One Voronoi region of the planet: its site, what the ground is like there, and what it's used for
	[Serializable]
	public class LandUseRegion
	{
		/// The site, a unit direction in the planet's own frame (spin axis up)
		public Vector3 site;
		/// What the region is (a LandUse, stored as its number), and its name for people reading the file
		public int use;
		public string label;
		/// The wild the region would be, or is round its buildings: the scatter grows this in the gaps of a town, a
		/// village, a post or ruins (for wild regions it's the same as use)
		public int wild;
		/// Mean height of its land above the sea (m), the highest point (m), and the share of it that's dry land
		public float height, peak, land;
		/// Mean slope of its ground (degrees)
		public float slope;
		/// Distance from its site to the sea (m, 0 on the coast)
		public float seaDistance;
		/// True latitude (degrees) and the climate there
		public float latitude, coldness, wetness;
		public int band;
		/// Its neighbours (region indices)
		public int[] neighbours;
		/// The settlement it belongs to (index into LandUseMap.places), or -1
		public int place = -1;
		/// The province it belongs to (index into LandUseMap.provinces), or -1 for open sea
		public int province = -1;

		public LandUse Use => (LandUse)use;
		public LandUse Wild => (LandUse)wild;
		public ClimateBand Band => (ClimateBand)band;
	}

	/// What a province's boundaries are made of: the thing that most marks one culture's country off from
	/// another's when you look across it
	public enum Enclosure
	{
		/// Dry-built stone, the walls following the ground
		StoneWall,
		/// Clipped hedge, thick and low
		Hedge,
		/// A raised earth bank, often with a hedge along its top
		Bank,
		/// Little enclosure at all: open country divided by tracks and planting alone
		Open,
	}

	/// A province of Humble Abode: a broad tract of country standing in for a country, holding several settlements
	/// and giving them a family resemblance (Majeric, 2026-10-22: "Add the broader province regions we can add
	/// cultural details. They can be standing for countries etc."). Latitude and rainfall already differ the
	/// planet, but they do it in bands, and bands read as a gradient; what makes country read as somewhere rather
	/// than anywhere is that neighbouring settlements resemble each other and differ from the ones over the hill.
	/// A province is to a planet what a quarter is to a settlement: a named part with a character
	[Serializable]
	public class LandUseProvince
	{
		public string name;
		/// The region its growth started from, and every region that belongs to it
		public int centre;
		public int[] regions;
		/// The settlements standing in it (indices into LandUseMap.places)
		public int[] places;

		/// What its country is like, in a sentence, for people reading the file
		public string character;

		/// How its buildings lean within the village/town/city tiers the graphs already author: 0 keeps every
		/// settlement at its own tier, below 0 builds plainer than its size suggests, above 0 grander
		public float grandeur;
		/// Its walls, trim and woodwork, within the solarpunk palette (white walls, blue glass, cyan for transit)
		public Color tint, trim;
		/// How steep its roofs are, 0 flat to 1 steep, and the share of a roof it gives to solar
		public float roofPitch, solar;

		/// What divides its fields (an Enclosure, stored as its number)
		public int enclosure;
		/// How big its fields are (m across) and how regular, 0 wandering to 1 ruled
		public float fieldSize, fieldOrder;
		/// How much of its worked land is orchard rather than open field, 0 to 1
		public float orchards;

		/// Its mean height above the sea (m), latitude, wetness and distance from the sea (m): what the land itself
		/// is like, which is where its culture came from
		public float height, latitude, wetness, seaDistance;
		/// Its mean slope (degrees): rough ground makes a different people from flat
		public float roughness;

		public Enclosure Enclosure => (Enclosure)enclosure;
	}

	/// A named place: a town (centre, suburbs and the fields it works), a village, a stewardship post or the
	/// elevator's base
	[Serializable]
	public class LandUsePlace
	{
		public string name;
		/// "city", "town", "village", "post", "elevator"
		public string kind;
		/// For a post, what it does ("solar array", "weather mast", "seed station")
		public string detail;
		/// Its main region, and every region that's part of it
		public int centre;
		public int[] regions;
	}

	/// The land use of a whole planet: every region, the places, and a lookup from a direction to its region.
	/// Made by PlanetLandUse (from the planet's real heights) and stored as JSON, so the wild scatter and the town
	/// builder read the same map every visit.
	[Serializable]
	public class LandUseMap
	{
		public int seed;
		/// The sea's radius (m) and the planet's surface area per region (m², for a sense of size)
		public float seaRadius, regionArea;
		public LandUseRegion[] regions;
		public LandUsePlace[] places;
		/// The provinces, grown over the land after the places are placed (empty on a map baked before they existed)
		public LandUseProvince[] provinces = System.Array.Empty<LandUseProvince>();
		/// The elevator's base region, or -1
		public int elevatorRegion = -1;
		/// How many samples of the planet's heights the labels were made from
		public int samples;

		[NonSerialized] private SiteGrid _grid;

		public static LandUseMap FromJson(string json)
		{
			LandUseMap map = JsonUtility.FromJson<LandUseMap>(json);
			return map;
		}

		/// Where the baked map lives, under Resources so a build carries it
		public const string ResourcePath = "HumbleAbode/LandUse";

		private static LandUseMap _loaded;
		private static bool _tried;

		/// Humble Abode's baked map, read once and shared (null if it hasn't been baked)
		public static LandUseMap Load()
		{
			if (_tried)
			{
				return _loaded;
			}
			_tried = true;
			TextAsset asset = Resources.Load<TextAsset>(ResourcePath);
			_loaded = asset ? FromJson(asset.text) : null;
			return _loaded;
		}

		/// Statics outlive play mode with domain reload off: read the map afresh (a new bake) each time
		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
		public static void Forget()
		{
			_loaded = null;
			_tried = false;
		}

		public string ToJson() => JsonUtility.ToJson(this);

		/// The region a direction (in the planet's frame, need not be normalised) falls in: the nearest site
		public int RegionAt(Vector3 direction)
		{
			if (_grid == null)
			{
				Vector3[] sites = new Vector3[regions.Length];
				for (int i = 0; i < sites.Length; i++)
				{
					sites[i] = regions[i].site;
				}
				_grid = new SiteGrid(sites);
			}

			return _grid.Nearest(direction.normalized);
		}

		public LandUseRegion At(Vector3 direction) => regions[RegionAt(direction)];
	}

	/// Nearest-site lookup for sites spread evenly on the unit sphere: a 3D grid of buckets about a site spacing
	/// across, so a search looks at the 27 buckets round a point and only falls back to every site when the nearest is
	/// further than a bucket (it never is for an even spread)
	public class SiteGrid
	{
		private readonly Vector3[] _sites;
		private readonly float _cell;
		private readonly int _n;
		private readonly int[] _start, _items;

		public SiteGrid(Vector3[] sites)
		{
			_sites = sites;
			// A site's share of the sphere is 4π/N; buckets a little wider than the spacing
			float spacing = Mathf.Sqrt(4 * Mathf.PI / Mathf.Max(1, sites.Length));
			_cell = spacing * 1.25f;
			_n = Mathf.Max(1, Mathf.CeilToInt(2 / _cell) + 1);
			int[] counts = new int[_n * _n * _n + 1];
			int[] keys = new int[sites.Length];
			for (int i = 0; i < sites.Length; i++)
			{
				keys[i] = Key(sites[i]);
				counts[keys[i] + 1]++;
			}

			for (int k = 1; k < counts.Length; k++)
			{
				counts[k] += counts[k - 1];
			}
			_start = (int[])counts.Clone();
			_items = new int[sites.Length];
			int[] fill = (int[])counts.Clone();
			for (int i = 0; i < sites.Length; i++)
			{
				_items[fill[keys[i]]++] = i;
			}
		}

		private int Coord(float v) => Mathf.Clamp((int)((v + 1) / _cell), 0, _n - 1);
		private int Key(Vector3 p) => (Coord(p.x) * _n + Coord(p.y)) * _n + Coord(p.z);

		public int Nearest(Vector3 p) => Nearest2(p, out _, out _, out _);

		/// The nearest site and the second nearest, with their squared chord distances
		public int Nearest2(Vector3 p, out int second, out float d1, out float d2)
		{
			int cx = Coord(p.x), cy = Coord(p.y), cz = Coord(p.z);
			int best = -1;
			second = -1;
			d1 = float.MaxValue;
			d2 = float.MaxValue;
			for (int x = Mathf.Max(0, cx - 1); x <= Mathf.Min(_n - 1, cx + 1); x++)
			{
				for (int y = Mathf.Max(0, cy - 1); y <= Mathf.Min(_n - 1, cy + 1); y++)
				{
					for (int z = Mathf.Max(0, cz - 1); z <= Mathf.Min(_n - 1, cz + 1); z++)
					{
						int key = (x * _n + y) * _n + z;
						for (int k = _start[key]; k < _start[key + 1]; k++)
						{
							int i = _items[k];
							float d = (_sites[i] - p).sqrMagnitude;
							if (d < d1)
							{
								d2 = d1;
								second = best;
								d1 = d;
								best = i;
							}
							else if (d < d2)
							{
								d2 = d;
								second = i;
							}
						}
					}
				}
			}

			// Both found within a bucket's width: nothing outside the 27 buckets can be nearer
			if (best >= 0 && second >= 0 && d2 <= _cell * _cell)
			{
				return best;
			}

			best = -1;
			second = -1;
			d1 = float.MaxValue;
			d2 = float.MaxValue;
			for (int i = 0; i < _sites.Length; i++)
			{
				float d = (_sites[i] - p).sqrMagnitude;
				if (d < d1)
				{
					d2 = d1;
					second = best;
					d1 = d;
					best = i;
				}
				else if (d < d2)
				{
					d2 = d;
					second = i;
				}
			}

			return best;
		}
	}
}
