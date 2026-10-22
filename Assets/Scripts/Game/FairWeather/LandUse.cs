using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace FairWeather
{
	/// Level 1 of Fair Weather's generation, as data: the floor divided into Voronoi cells, each with a use, a
	/// community, a name and a one-line story (see docs/fair-weather/procedural-plan.md). Written by the Macro.LandUse
	/// node as JSON, beside a cell-id grid; read by everything below it, and later by the HUD and the overlay map.
	[Serializable]
	public class LandUse
	{
		public enum Use
		{
			Forest,
			City,
			Suburb,
			Farmland,
			Rural,
			Lake,
			Mountain,
			Parkland,
		}

		[Serializable]
		public class Cell
		{
			public int id;
			[Tooltip("The Voronoi site: a point is in the cell whose site is nearest")]
			public float siteS, siteA;
			[Tooltip("The cell's centroid")]
			public float s, a;
			public float area;
			public Use use;
			public string name;
			[Tooltip("The city this cell belongs to, or -1 (the wild)")]
			public int city = -1;
			[Tooltip("Cities this cell serves: a lake's swimmers, a mountain's climbers")]
			public List<int> serves = new();
			public List<int> neighbours = new();
			public bool pinned;
			public bool weekendWoods;
			[Tooltip("A mountain cell's massif, or the massif a lake lies under (an index into peaks), or -1")]
			public int massif = -1;
			public string narrative;
		}

		[Serializable]
		public class City
		{
			public string name;
			public float population;
			[Tooltip("The city's centre on the canal (its station)")]
			public float s;
			public int centre;
			public List<int> cells = new();
		}

		/// A named point: a station, a spaceport, a mountain's peak, a lake's centre
		[Serializable]
		public class Place
		{
			public string name;
			public float s, a;
			public int cell;
			[Tooltip("A peak's footprint radius, a lake's radius (metres)")]
			public float radius;
			[Tooltip("A peak's height, a lake's depth (metres)")]
			public float height;
			[Tooltip("How much longer along the ring than across it (lakes and massifs stretch along the ring, the long way)")]
			public float stretch = 1;
			[Tooltip("The city it belongs to or serves (a country spaceport: the nearest town)")]
			public int city = -1;
			[Tooltip("A spaceport inside a city (true) or a country depot; a city station (true) or a halt")]
			public bool inCity;
			public string narrative;

			/// Distance from the centre in units of the place's own radius (1 at its edge), honouring its stretch
			public float Normalised(GroundSpace space, float ps, float pa)
			{
				float ds = space.Delta(s, ps) / (radius * Mathf.Max(0.01f, stretch));
				float da = (pa - a) / radius;
				return Mathf.Sqrt(ds * ds + da * da);
			}

			/// The place's radius in a direction (ring space, not normalised): its ellipse's reach that way
			public float Reach(Vector2 direction)
			{
				Vector2 d = direction.normalized;
				float x = d.x / (radius * Mathf.Max(0.01f, stretch));
				float y = d.y / radius;
				return 1 / Mathf.Sqrt(x * x + y * y);
			}
		}

		/// A waterfall: from a mountain's flank (top) down to the shore of the lake at its foot (bottom)
		[Serializable]
		public class Fall
		{
			public string name;
			public float topS, topA, bottomS, bottomA;
			public int peak, lake;
		}

		public int seed;
		public List<Cell> cells = new();
		public List<City> cities = new();
		public List<Place> stations = new();
		public List<Place> spaceports = new();
		public List<Place> peaks = new();
		public List<Place> lakes = new();
		public List<Fall> falls = new();

		public static LandUse FromJson(string json) => string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<LandUse>(json);

		public string ToJson() => JsonUtility.ToJson(this, true);

		/// The cell a ring-space point lies in (nearest site, wrapping round the ring). Prefer the cell grid where
		/// it is loaded; this is exact and needs nothing else.
		public int CellAt(GroundSpace space, float s, float a)
		{
			int best = -1;
			float bestD = float.MaxValue;
			foreach (Cell cell in cells)
			{
				float ds = space.Delta(s, cell.siteS);
				float da = a - cell.siteA;
				float d = ds * ds + da * da;
				if (d < bestD)
				{
					bestD = d;
					best = cell.id;
				}
			}

			return best;
		}

		public Cell At(GroundSpace space, float s, float a)
		{
			int id = CellAt(space, s, a);
			return id < 0 ? null : cells[id];
		}
	}

	/// Voronoi sites with a nearest-site lookup that wraps round the ring (sites bucketed along s)
	public class CellLookup
	{
		public readonly List<Vector2> Points;
		private const float Bucket = 100;
		private readonly List<int>[] _buckets;
		private readonly int _reach;

		/// The chart the sites live in: its wrap decides whether the buckets run round or stop
		private readonly GroundSpace _space;

		public CellLookup(GroundSpace space, List<Vector2> points)
		{
			_space = space;
			Points = points;
			int n = Mathf.CeilToInt(_space.Length / Bucket);
			_buckets = new List<int>[n];
			for (int b = 0; b < n; b++)
			{
				_buckets[b] = new List<int>();
			}
			for (int k = 0; k < points.Count; k++)
			{
				_buckets[BucketOf(points[k].x)].Add(k);
			}

			// Look far enough along the ring that the nearest site is always found: the largest gap between sites
			// along s, plus the floor's width
			List<float> sorted = points.Select(p => _space.Wrap(p.x)).OrderBy(x => x).ToList();
			float gap = 0f;
			for (int k = 0; k < sorted.Count; k++)
			{
				float next = k + 1 < sorted.Count ? sorted[k + 1] : sorted[0] + _space.Length;
				gap = Mathf.Max(gap, next - sorted[k]);
			}

			_reach = Mathf.Min(n / 2, Mathf.CeilToInt((gap + 2 * _space.HalfWidth) / Bucket) + 1);
		}

		private int BucketOf(float s) => Mathf.Clamp((int)(_space.Wrap(s) / Bucket), 0, _buckets.Length - 1);

		public int Nearest(float s, float a)
		{
			s = _space.Wrap(s);
			int centre = BucketOf(s);
			int best = -1;
			float bestD = float.MaxValue;
			for (int k = -_reach; k <= _reach; k++)
			{
				foreach (int i in _buckets[(centre + k + _buckets.Length) % _buckets.Length])
				{
					Vector2 p = Points[i];
					float ds = p.x - s;
					if (ds > _space.Length / 2)
					{
						ds -= _space.Length;
					}
					else if (ds < -_space.Length / 2)
					{
						ds += _space.Length;
					}
					float d = ds * ds + (p.y - a) * (p.y - a);
					if (d < bestD)
					{
						bestD = d;
						best = i;
					}
				}
			}

			return best;
		}

		public CellLookup(GroundSpace space, LandUse land)
			: this(space, land.cells.Select(c => new Vector2(c.siteS, c.siteA)).ToList())
		{
		}

		/// Soft Voronoi weights: every site within a blend width of the nearest, weighted by how much further it is
		/// (1 for the nearest, falling off over the width). Fills the lists; returns the nearest.
		public int Weights(float s, float a, float width, List<int> ids, List<float> weights)
		{
			ids.Clear();
			weights.Clear();
			s = _space.Wrap(s);
			int centre = BucketOf(s);
			int nearest = -1;
			float nearestD = float.MaxValue;
			for (int k = -_reach; k <= _reach; k++)
			{
				foreach (int i in _buckets[(centre + k + _buckets.Length) % _buckets.Length])
				{
					float d = Distance(i, s, a);
					ids.Add(i);
					weights.Add(d);
					if (d < nearestD)
					{
						nearestD = d;
						nearest = i;
					}
				}
			}

			// Keep only those near the border, weighted smoothly (the bisector between two sites is where their
			// distances are equal, so a difference of distances is twice the distance to the border)
			for (int k = ids.Count - 1; k >= 0; k--)
			{
				float over = (weights[k] - nearestD) / (2 * width);
				if (over >= 1)
				{
					ids.RemoveAt(k);
					weights.RemoveAt(k);
					continue;
				}

				float t = 1 - over;
				weights[k] = t * t * (3 - 2 * t);
			}

			return nearest;
		}

		private float Distance(int i, float s, float a)
		{
			Vector2 p = Points[i];
			float ds = p.x - s;
			if (ds > _space.Length / 2)
			{
				ds -= _space.Length;
			}
			else if (ds < -_space.Length / 2)
			{
				ds += _space.Length;
			}
			return Mathf.Sqrt(ds * ds + (p.y - a) * (p.y - a));
		}
	}
}
