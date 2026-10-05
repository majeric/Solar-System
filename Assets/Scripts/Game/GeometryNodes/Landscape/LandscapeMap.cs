using System.Collections.Generic;
using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes
{
	/// The test landscape's ground and biomes (Majeric, 2026-10-01: a 4 x 4 terrain landscape built with a hierarchy of
	/// graphs, every biome we've discussed). One kilometre square: mountains in the north with tundra and ice on top,
	/// hills and a lake in the middle, a city on a plateau, a coast to the south. Biomes are Humble Abode's land uses
	/// (HumbleAbode.LandUse), given to Voronoi regions about 70 m across by height, slope, wetness and the
	/// settlements' sites, with warped edges. Deterministic: the terrain builder paints from it and graphs read it
	/// (Terrain/Biome Cells), so both agree.
	public static class LandscapeMap
	{
		public const float Size = 1000;
		public const float SeaLevel = 0;
		public const float LakeLevel = 14;
		public static readonly Vector2 LakeCentre = new(230, 430);
		public const float LakeRadius = 95;
		public static readonly Vector2 CityCentre = new(520, 330);
		public const float CityLevel = 24;
		public static readonly Vector2 TownCentre = new(820, 470);
		public static readonly Vector2 VillageCentre = new(70, 500);
		public static readonly Vector2 RuinsSite = new(760, 650);
		public static readonly Vector2 StewardshipSite = new(380, 600);
		public static readonly Vector2 ElevatorSite = new(860, 230);

		/// The biomes: Humble Abode's land uses, in its order (so the numbers match LandUse)
		public enum Biome
		{
			Sea, Lake, Beach, Marsh, Grassland, Scrub, Forest, Mountain, Tundra, Ice, Meadow, Orchard,
			TownCentre, Suburb, Village, Ruins, ElevatorBase, Stewardship, CityCore, CityDistrict, CityPark,
			// Not one of Humble Abode's: fields still farmed round the villages, the town and the post
			Farmland,
		}

		public const int BiomeCount = 22;

		/// Each biome's ground colour (flat colours; the dappled texture adds the variation)
		public static readonly Color[] Ground =
		{
			new(0.20f, 0.36f, 0.48f), new(0.22f, 0.40f, 0.50f), new(0.86f, 0.80f, 0.62f), new(0.36f, 0.42f, 0.28f),
			new(0.50f, 0.62f, 0.32f), new(0.56f, 0.56f, 0.36f), new(0.30f, 0.44f, 0.24f), new(0.52f, 0.50f, 0.48f),
			new(0.58f, 0.60f, 0.50f), new(0.90f, 0.93f, 0.96f), new(0.58f, 0.68f, 0.34f), new(0.48f, 0.60f, 0.30f),
			new(0.78f, 0.76f, 0.70f), new(0.55f, 0.64f, 0.38f), new(0.52f, 0.60f, 0.36f), new(0.50f, 0.52f, 0.40f),
			new(0.74f, 0.74f, 0.72f), new(0.50f, 0.60f, 0.34f), new(0.80f, 0.79f, 0.74f), new(0.72f, 0.72f, 0.66f), new(0.42f, 0.60f, 0.30f),
			new(0.56f, 0.48f, 0.34f),
		};

		/// What a field grows (Farmland regions): bare ploughed soil, greens, wheat, lavender, or fallow grass
		public enum Crop { Ploughed, Greens, Wheat, Lavender, Fallow, Pumpkins, Sunflowers, Kale, Tomatoes }

		/// Fields' rows, this far apart (m): the crops are planted on the first half of each, the ground drawn so
		public const float RowSpacing = 2.8f;

		/// A field's crop and which way its rows run, by its Voronoi region: the one place both the ground's patchwork
		/// and the plants in the rows come from, so they agree
		public static void Field(int region, out Crop crop, out bool alongX)
		{
			crop = (Crop)Mathf.Min(8, Mathf.FloorToInt(GeoRandom.Value(region, 31) * 9));
			alongX = GeoRandom.Value(region, 32) < 0.5f;
		}

		/// The ground's dapple colours at a point (Lague's look: the shader dapples between low and high), and for a
		/// field its rows: strength (0 none) and whether they run along x
		public static void Palette(float x, float z, out Color low, out Color high, out float rows, out bool alongX)
		{
			Biome biome = At(x, z);
			rows = 0;
			alongX = false;
			if (biome == Biome.Farmland)
			{
				Field(RegionAt(x, z), out Crop crop, out alongX);
				switch (crop)
				{
					case Crop.Ploughed: low = new Color(0.50f, 0.38f, 0.25f); high = new Color(0.40f, 0.29f, 0.19f); rows = 0.8f; return;
					case Crop.Greens: low = new Color(0.47f, 0.37f, 0.25f); high = new Color(0.34f, 0.56f, 0.22f); rows = 1; return;
					case Crop.Wheat: low = new Color(0.78f, 0.66f, 0.36f); high = new Color(0.88f, 0.74f, 0.34f); rows = 0.5f; return;
					case Crop.Lavender: low = new Color(0.42f, 0.50f, 0.30f); high = new Color(0.56f, 0.46f, 0.72f); rows = 1; return;
					case Crop.Pumpkins: low = new Color(0.47f, 0.37f, 0.25f); high = new Color(0.30f, 0.48f, 0.20f); rows = 1; return;
					case Crop.Sunflowers: low = new Color(0.45f, 0.38f, 0.24f); high = new Color(0.86f, 0.70f, 0.20f); rows = 1; return;
					case Crop.Kale: low = new Color(0.47f, 0.37f, 0.25f); high = new Color(0.30f, 0.45f, 0.40f); rows = 1; return;
					case Crop.Tomatoes: low = new Color(0.47f, 0.37f, 0.25f); high = new Color(0.38f, 0.52f, 0.22f); rows = 1; return;
					default: low = new Color(0.66f, 0.70f, 0.36f); high = new Color(0.46f, 0.58f, 0.27f); return;
				}
			}

			Color g = Ground[(int)biome];
			// Lague's pairs run from a light, yellower low to a deeper high
			low = new Color(Mathf.Min(1, g.r * 1.22f + 0.05f), Mathf.Min(1, g.g * 1.14f + 0.04f), g.b * 0.9f);
			high = new Color(g.r * 0.72f, g.g * 0.8f, g.b * 0.78f);
		}

		/// The ground's height (m) at a point on the map (x east, z north, 0..Size)
		public static float Height(float x, float z)
		{
			Vector3 p = new Vector3(x, 0, z);
			// Rolling country
			float h = 18 + 26 * (Noise.Fractal(p * 0.0045f + new Vector3(11, 0, 7), 4, 0.5f) - 0.5f) * 2;
			// Mountains rising to the north, ridged
			float north = Smooth(520, 990, z);
			float ridge = 1 - Mathf.Abs(Noise.Fractal(p * 0.006f + new Vector3(3, 0, 41), 4, 0.55f) * 2 - 1);
			h += north * (45 + 120 * ridge * ridge);
			// The coast falling to the sea in the south
			h = Mathf.Lerp(h, -14, Smooth(170, 20, z));
			// The lake's basin
			float lake = 1 - Smooth(LakeRadius * 0.6f, LakeRadius * 1.35f, Vector2.Distance(new Vector2(x, z), LakeCentre));
			h = Mathf.Lerp(h, LakeLevel - 9, lake);
			// The city's plateau, levelled but not flat
			float city = 1 - Smooth(120, 230, Vector2.Distance(new Vector2(x, z), CityCentre));
			h = Mathf.Lerp(h, CityLevel + 3 * (Noise.Fractal(p * 0.01f, 2, 0.5f) - 0.5f), city * 0.85f);
			return h;
		}

		/// The ground's slope (degrees) at a point
		public static float Slope(float x, float z)
		{
			const float d = 2;
			float dx = (Height(x + d, z) - Height(x - d, z)) / (2 * d);
			float dz = (Height(x, z + d) - Height(x, z - d)) / (2 * d);
			return Mathf.Atan(Mathf.Sqrt(dx * dx + dz * dz)) * Mathf.Rad2Deg;
		}

		/// How wet a point is, 0..1: noise, wetter near water and in the low ground
		public static float Wetness(float x, float z)
		{
			float w = Noise.Fractal(new Vector3(x, 0, z) * 0.008f + new Vector3(57, 0, 13), 3, 0.5f);
			float water = Mathf.Min(Vector2.Distance(new Vector2(x, z), LakeCentre) - LakeRadius, z - 80);
			return Mathf.Clamp01(w + 0.25f * (1 - Smooth(0, 120, water)));
		}

		private static Region[] _regions;
		/// The regions by their grid cell (each region's site lies in its own cell of a RegionSpacing grid), so finding
		/// the nearest looks at a few cells, not all of them
		private static int[,] _grid;
		public const float RegionSpacing = 70;

		private struct Region
		{
			public Vector2 Site;
			public Biome Biome;
		}

		/// The biome at a point: its Voronoi region's, with the edges warped by noise so borders wander
		public static Biome At(float x, float z)
		{
			Region[] regions = Regions();
			Biome biome = regions[RegionAt(x, z)].Biome;
			// Water follows the real shoreline, not the region's
			float h = Height(x, z);
			if (h < SeaLevel)
			{
				return Biome.Sea;
			}
			if (h < LakeLevel && Vector2.Distance(new Vector2(x, z), LakeCentre) < LakeRadius * 1.4f)
			{
				return Biome.Lake;
			}
			if (biome == Biome.Sea || biome == Biome.Lake)
			{
				return h < SeaLevel + 3 || h < LakeLevel + 2 ? (biome == Biome.Sea ? Biome.Beach : Biome.Marsh) : Biome.Grassland;
			}
			return biome;
		}

		/// The biome for a plant at a point (id: the point's own number): the map's biome read up to BorderScatter metres
		/// away in a direction of its own, so neighbouring biomes' plants mingle across a border instead of stopping at
		/// one line (Majeric: soft borders). Away from borders it's the same as At.
		public static Biome AtScattered(float x, float z, int id)
		{
			float angle = GeoRandom.Value(id, 71) * Mathf.PI * 2;
			float reach = BorderScatter * Mathf.Sqrt(GeoRandom.Value(id, 72));
			return At(x + Mathf.Cos(angle) * reach, z + Mathf.Sin(angle) * reach);
		}

		/// How far across a border plants mingle (m)
		public const float BorderScatter = 9;

		/// How wide the terrain's biome painting blends across a border (m): a biome's weight falls from 1 to 0 over about
		/// this, centred on the border (Majeric: soft borders, not one splat layer per cell)
		public const float SplatBlend = 10;

		/// The biomes' splat weights over a square of the map (corner x0, z0; side size; resolution texels a side, their
		/// centres at (i + 0.5) / resolution * size), as [z, x, biome] summing to 1: each texel the share of each biome
		/// in a SplatBlend-wide square round it. The biomes are read past the square's edge, so neighbouring squares
		/// agree at their seams.
		public static float[,,] SplatWeights(float x0, float z0, float size, int resolution)
		{
			float step = size / resolution;
			int r = Mathf.Max(0, Mathf.RoundToInt((SplatBlend / step - 1) / 2));
			int n = resolution + 2 * r;
			int[,] biomes = new int[n, n];
			for (int j = 0; j < n; j++)
			{
				for (int i = 0; i < n; i++)
			{
				biomes[j, i] = (int)At(x0 + (i - r + 0.5f) * step, z0 + (j - r + 0.5f) * step);
			}
			}

			float[,,] weights = new float[resolution, resolution, BiomeCount];
			float share = 1f / ((2 * r + 1) * (2 * r + 1));
			for (int z = 0; z < resolution; z++)
			{
				for (int x = 0; x < resolution; x++)
			{
				for (int dz = 0; dz <= 2 * r; dz++)
			{
				for (int dx = 0; dx <= 2 * r; dx++)
			{
				weights[z, x, biomes[z + dz, x + dx]] += share;
			}
			}
			}
			}
			return weights;
		}

		/// Which Voronoi region a point is in (its index): the same warped borders as At, so a graph can give each
		/// region a character of its own (one tree species to a wood)
		public static int RegionAt(float x, float z)
		{
			Region[] regions = Regions();
			Vector2 warp = new Vector2(Noise.Perlin(new Vector3(x, 0, z) * 0.02f), Noise.Perlin(new Vector3(x + 91, 0, z - 37) * 0.02f)) * 18;
			Vector2 p = new Vector2(x, z) + warp;
			int best = 0;
			float bestD = float.MaxValue;
			int cx = Mathf.FloorToInt(p.x / RegionSpacing);
			int cz = Mathf.FloorToInt(p.y / RegionSpacing);
			for (int gz = cz - 2; gz <= cz + 2; gz++)
			{
				for (int gx = cx - 2; gx <= cx + 2; gx++)
			{
				if (gx < 0 || gz < 0 || gx >= _grid.GetLength(0) || gz >= _grid.GetLength(1))
				{
					continue;
				}
				int i = _grid[gx, gz];
				if (i < 0)
				{
					continue;
				}
				float d = (regions[i].Site - p).sqrMagnitude;
				if (d >= bestD)
				{
					continue;
				}
				bestD = d;
				best = i;
			}
			}

			return best;
		}

		/// The regions and their biomes, worked out once
		private static Region[] Regions()
		{
			if (_regions != null)
			{
				return _regions;
			}
			const float spacing = RegionSpacing;
			List<Region> list = new List<Region>();
			int id = 0;
			int cells = Mathf.FloorToInt(Size / spacing) + 1;
			_grid = new int[cells, cells];
			for (int gz = 0; gz < cells; gz++)
			{
				for (int gx = 0; gx < cells; gx++)
			{
				id++;
				_grid[gx, gz] = -1;
				Vector2 site = new Vector2((gx + 0.15f + 0.7f * GeoRandom.Value(id, 5)) * spacing, (gz + 0.15f + 0.7f * GeoRandom.Value(id, 6)) * spacing);
				if (site.x > Size || site.y > Size)
				{
					continue;
				}
				_grid[gx, gz] = list.Count;
				list.Add(new Region { Site = site, Biome = Label(site, id) });
			}
			}

			// Farmland round the settlements: their neighbours become fields, orchards and meadow
			List<Region> settled = list.FindAll(r => r.Biome is Biome.Village or Biome.TownCentre or Biome.Suburb or Biome.Stewardship);
			for (int i = 0; i < list.Count; i++)
			{
				Region r = list[i];
				if (r.Biome is not (Biome.Grassland or Biome.Scrub or Biome.Forest))
				{
					continue;
				}
				foreach (Region s in settled)
				{
					if (Vector2.Distance(r.Site, s.Site) > spacing * 1.6f)
					{
						continue;
					}
					float pick = GeoRandom.Value(i, 9);
					r.Biome = pick < 0.5f ? Biome.Farmland : pick < 0.75f ? Biome.Orchard : Biome.Meadow;
					list[i] = r;
					break;
				}
			}

			return _regions = list.ToArray();
		}

		/// A region's biome from its site: settlements first (by their centres), then water, then the wild by height,
		/// slope and wetness
		private static Biome Label(Vector2 site, int id)
		{
			float D(Vector2 c) => Vector2.Distance(site, c);
			float dCity = D(CityCentre);
			// 75, not 60: since the spokes became 9.5 m corridors, the core's 30 m plots only fit between them this far out
			if (dCity < 75)
			{
				return Biome.CityCore;
			}
			if (dCity < 150)
			{
				return GeoRandom.Value(id, 7) < 0.18f ? Biome.CityPark : Biome.CityDistrict;
			}
			if (dCity < 215)
			{
				return Biome.Suburb;
			}
			if (D(TownCentre) < 75)
			{
				return Biome.TownCentre;
			}
			if (D(TownCentre) < 125)
			{
				return Biome.Suburb;
			}
			if (D(VillageCentre) < 55)
			{
				return Biome.Village;
			}
			if (D(RuinsSite) < 45)
			{
				return Biome.Ruins;
			}
			if (D(StewardshipSite) < 40)
			{
				return Biome.Stewardship;
			}
			float h = Height(site.x, site.y);
			if (h < SeaLevel)
			{
				return Biome.Sea;
			}
			if (h < LakeLevel && D(LakeCentre) < LakeRadius * 1.4f)
			{
				return Biome.Lake;
			}
			if (h < SeaLevel + 4 && site.y < 220)
			{
				return Biome.Beach;
			}
			if (h < LakeLevel + 3 && D(LakeCentre) < LakeRadius * 1.9f)
			{
				return Biome.Marsh;
			}
			if (h > 140)
			{
				return Biome.Ice;
			}
			if (h > 108)
			{
				return Biome.Tundra;
			}
			if (Slope(site.x, site.y) > 26)
			{
				return Biome.Mountain;
			}
			float wet = Wetness(site.x, site.y);
			if (h > 75)
			{
				return wet > 0.45f ? Biome.Forest : Biome.Mountain;
			}
			if (wet > 0.58f)
			{
				return Biome.Forest;
			}
			if (wet > 0.42f)
			{
				return Biome.Grassland;
			}
			return Biome.Scrub;
		}

		private static float Smooth(float a, float b, float x)
		{
			float t = Mathf.Clamp01((x - a) / (b - a));
			return t * t * (3 - 2 * t);
		}
	}
}
