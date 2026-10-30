using System.Collections.Generic;
using UnityEngine;

namespace Layout
{
	/// Pictures of the world layout for review, drawn from the lookup itself: every pixel asks WorldTriangles which
	/// triangle it falls in, so what shows is what the layers will read
	/// The layers a cell's picture can show, each switched on and off in the Cell Inspector
	[System.Flags]
	public enum CellLayers
	{
		None = 0,
		Edges = 1,
		Strips = 2,
		Spots = 4,
		Specials = 8,
		Benches = 16,
		Plots = 32,
		Paths = 64,
		All = Edges | Strips | Spots | Specials | Benches | Plots | Paths,
	}

	public static class LayoutPictures
	{
		private static readonly Color[] faceColours =
		{
			new Color(0.85f, 0.45f, 0.35f), new Color(0.90f, 0.70f, 0.35f), new Color(0.55f, 0.75f, 0.40f), new Color(0.35f, 0.65f, 0.75f),
			new Color(0.55f, 0.50f, 0.80f), new Color(0.80f, 0.45f, 0.65f), new Color(0.45f, 0.70f, 0.60f), new Color(0.70f, 0.65f, 0.50f),
		};

		/// The whole world on a coarse grid (longitude across, latitude up), beside a close-up of the planet's grid
		/// (600 divisions, about 16 m triangles) where four faces meet; saved as a PNG
		public static string Triangles(string path, int coarse = 7, int planet = 600, float closeUpMetres = 300, float radius = 6000)
		{
			const int height = 1024;
			Texture2D picture = new Texture2D(height * 3, height, TextureFormat.RGB24, false);

			WorldTriangles world = WorldTriangles.Grid(coarse);
			for (int y = 0; y < height; y++)
			{
				float latitude = ((y + 0.5f) / height - 0.5f) * Mathf.PI;
				for (int x = 0; x < height * 2; x++)
				{
					float longitude = ((x + 0.5f) / (height * 2) - 0.5f) * 2 * Mathf.PI;
					Vector3 direction = new Vector3(Mathf.Cos(latitude) * Mathf.Sin(longitude), Mathf.Sin(latitude), -Mathf.Cos(latitude) * Mathf.Cos(longitude));
					picture.SetPixel(x, y, Shade(world, coarse, direction, 0.04f));
				}
			}

			// The close-up looks straight down at the octahedron's corner on the equator (+x), where four faces meet
			WorldTriangles near = WorldTriangles.Grid(planet);
			float across = closeUpMetres / radius;
			for (int y = 0; y < height; y++)
			{
				for (int x = 0; x < height; x++)
				{
					float east = ((x + 0.5f) / height - 0.5f) * across;
					float north = ((y + 0.5f) / height - 0.5f) * across;
					Vector3 direction = new Vector3(1, north, east).normalized;
					picture.SetPixel(height * 2 + x, y, Shade(near, planet, direction, 0.025f));
				}
			}
			for (int y = 0; y < height; y++)
			{
				picture.SetPixel(height * 2, y, Color.white);
			}

			picture.Apply();
			System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
			System.IO.File.WriteAllBytes(path, picture.EncodeToPNG());
			Object.DestroyImmediate(picture);
			return $"{world.TriangleCount} coarse triangles, {near.TriangleCount} on the planet's grid; saved {path}";
		}

		/// The baked heights: the whole world (longitude across, latitude up) beside a close-up looking down on one place,
		/// coloured low (dark blue) to high (yellow) over the planet's whole range and shaded from the north-west, each
		/// pixel read through the height query. Returns a line for the log
		public static string Heights(string path, WorldHeights heights, Vector3 closeUpCentre, float closeUpMetres = 1500)
		{
			const int height = 1024;
			float low = float.PositiveInfinity;
			float high = float.NegativeInfinity;
			foreach (float metres in heights.Metres)
			{
				low = Mathf.Min(low, metres);
				high = Mathf.Max(high, metres);
			}

			float[,] world = new float[height * 2, height];
			for (int y = 0; y < height; y++)
			{
				float latitude = ((y + 0.5f) / height - 0.5f) * Mathf.PI;
				for (int x = 0; x < height * 2; x++)
				{
					float longitude = ((x + 0.5f) / (height * 2) - 0.5f) * 2 * Mathf.PI;
					world[x, y] = Sample(heights, new Vector3(Mathf.Cos(latitude) * Mathf.Sin(longitude), Mathf.Sin(latitude), -Mathf.Cos(latitude) * Mathf.Cos(longitude)));
				}
			}

			// The close-up: a square on the ground round the centre, north up
			float radius = ((SphereGrid)heights.Grid).Radius;
			Vector3 up = closeUpCentre.normalized;
			Vector3 east = Vector3.Cross(Vector3.up, up).sqrMagnitude > 1e-6f ? Vector3.Cross(Vector3.up, up).normalized : Vector3.right;
			Vector3 north = Vector3.Cross(up, east);
			float[,] near = new float[height, height];
			float nearLow = float.PositiveInfinity;
			float nearHigh = float.NegativeInfinity;
			for (int y = 0; y < height; y++)
			{
				for (int x = 0; x < height; x++)
				{
					float e = ((x + 0.5f) / height - 0.5f) * closeUpMetres / radius;
					float n = ((y + 0.5f) / height - 0.5f) * closeUpMetres / radius;
					near[x, y] = Sample(heights, up + east * e + north * n);
					nearLow = Mathf.Min(nearLow, near[x, y]);
					nearHigh = Mathf.Max(nearHigh, near[x, y]);
				}
			}

			Texture2D picture = new Texture2D(height * 3, height, TextureFormat.RGB24, false);
			float worldPixel = 2 * Mathf.PI * radius / (height * 2);
			Paint(picture, world, 0, low, high, worldPixel * 0.05f);
			Paint(picture, near, height * 2, nearLow, nearHigh, closeUpMetres / height);
			for (int y = 0; y < height; y++)
			{
				picture.SetPixel(height * 2, y, Color.white);
			}
			picture.Apply();
			System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
			System.IO.File.WriteAllBytes(path, picture.EncodeToPNG());
			Object.DestroyImmediate(picture);
			return $"world {low:F0} to {high:F0} m, close-up {nearLow:F1} to {nearHigh:F1} m over {closeUpMetres:F0} m; saved {path}";
		}

		/// A height map to look at: low (dark blue) to high (yellow) over its range, lit from the north-west with the
		/// relief exaggerated twenty times so a planet's hills show at a whole-world scale
		public static Texture2D Preview(WorldHeightMap map)
		{
			float[,] heights = new float[map.Width, map.Height];
			for (int y = 0; y < map.Height; y++)
			{
				for (int x = 0; x < map.Width; x++)
				{
					heights[x, y] = map.At(x, y);
				}
			}
			Texture2D picture = new Texture2D(map.Width, map.Height, TextureFormat.RGB24, false);
			Paint(picture, heights, 0, map.Low, map.High, map.PixelMetres * 0.05f);
			picture.Apply();
			return picture;
		}

		/// The whole world's cells as a patchwork, in the grid's map projection: each cell one flat colour for its mean
		/// height (sea blues below the sea level, then lowland greens, upland olives, fell browns and grey peaks), a
		/// touch lighter or darker at random so neighbours tell apart, over the ground's shading, with thin edges
		public static Texture2D CellsMap(WorldHeights heights, WorldCells cells, float seaLevel, int width)
		{
			float low = float.PositiveInfinity;
			float high = float.NegativeInfinity;
			for (int c = 0; c < cells.Count; c++)
			{
				low = Mathf.Min(low, cells.Mean[c]);
				high = Mathf.Max(high, cells.Mean[c]);
			}
			Color[] colours = new Color[cells.Count];
			bool[] shaded = new bool[cells.Count];
			System.Random random = new System.Random(cells.Settings.Seed);
			for (int c = 0; c < cells.Count; c++)
			{
				colours[c] = CellColour(cells.Mean[c], seaLevel, low, high) * Vary(random);
				shaded[c] = cells.Mean[c] > seaLevel;
			}
			return Patchwork(heights, cells, colours, shaded, float.NaN, width);
		}

		/// The shoreline: land cells coloured for their mean height as in the cells map, shore cells sand, sea pale
		/// blue and deep sea dark, with the coast itself drawn through the shore cells
		public static Texture2D ShoreMap(WorldHeights heights, WorldCells cells, WorldShore shore, int width)
		{
			float sea = shore.Settings.SeaLevel;
			float high = float.NegativeInfinity;
			for (int c = 0; c < cells.Count; c++)
			{
				high = Mathf.Max(high, cells.Mean[c]);
			}
			Color[] colours = new Color[cells.Count];
			bool[] shaded = new bool[cells.Count];
			System.Random random = new System.Random(cells.Settings.Seed);
			for (int c = 0; c < cells.Count; c++)
			{
				Color colour = shore.Kinds[c] switch
				{
					CellKind.Land => CellColour(cells.Mean[c], sea, sea, high),
					CellKind.Shore => new Color(0.86f, 0.8f, 0.58f),
					CellKind.Sea => new Color(0.45f, 0.66f, 0.85f),
					_ => new Color(0.14f, 0.27f, 0.5f),
				};
				colours[c] = colour * Vary(random);
				shaded[c] = shore.Kinds[c] == CellKind.Land || shore.Kinds[c] == CellKind.Shore;
			}
			return Patchwork(heights, cells, colours, shaded, sea, width);
		}

		/// The climate: land and shore cells coloured by their band (tropical deep green, warm olive, temperate green,
		/// boreal dark blue-green, polar grey), drier ones faded toward sand, the ice white; the sea as in the shoreline
		public static Texture2D ClimateMap(WorldHeights heights, WorldCells cells, WorldShore shore, WorldClimate climate, int width)
		{
			Color[] bands =
			{
				new Color(0.12f, 0.5f, 0.22f), new Color(0.6f, 0.62f, 0.25f), new Color(0.38f, 0.66f, 0.3f), new Color(0.2f, 0.42f, 0.36f), new Color(0.6f, 0.6f, 0.58f),
			};
			Color dry = new Color(0.86f, 0.76f, 0.52f);
			Color[] colours = new Color[cells.Count];
			bool[] shaded = new bool[cells.Count];
			System.Random random = new System.Random(cells.Settings.Seed);
			for (int c = 0; c < cells.Count; c++)
			{
				Color colour;
				if (shore.Kinds[c] == CellKind.Sea)
				{
					colour = new Color(0.45f, 0.66f, 0.85f);
				}
				else if (shore.Kinds[c] == CellKind.DeepSea)
				{
					colour = new Color(0.14f, 0.27f, 0.5f);
				}
				else
				{
					colour = Color.Lerp(bands[(int)climate.Bands[c]], dry, (1 - climate.Wetness[c]) * 0.75f);
					colour = Color.Lerp(colour, new Color(0.95f, 0.96f, 0.98f), climate.Ice[c]);
					shaded[c] = true;
				}
				colours[c] = colour * Vary(random);
			}
			return Patchwork(heights, cells, colours, shaded, shore.Settings.SeaLevel, width);
		}

		/// Rivers and lakes: land faded so the water stands out, shore sand, sea blue, lakes a clear blue, and each river
		/// drawn from cell to cell downhill, wider as its flow grows
		public static Texture2D RiversMap(WorldHeights heights, WorldCells cells, WorldShore shore, WorldRivers rivers, int width)
		{
			float sea = shore.Settings.SeaLevel;
			float high = float.NegativeInfinity;
			for (int c = 0; c < cells.Count; c++)
			{
				high = Mathf.Max(high, cells.Mean[c]);
			}
			Color lakeBlue = new Color(0.3f, 0.58f, 0.86f);
			Color[] colours = new Color[cells.Count];
			bool[] shaded = new bool[cells.Count];
			System.Random random = new System.Random(cells.Settings.Seed);
			for (int c = 0; c < cells.Count; c++)
			{
				Color colour = shore.Kinds[c] switch
				{
					CellKind.Land => Color.Lerp(CellColour(cells.Mean[c], sea, sea, high), new Color(0.9f, 0.9f, 0.86f), 0.45f),
					CellKind.Shore => new Color(0.88f, 0.84f, 0.68f),
					CellKind.Sea => new Color(0.45f, 0.66f, 0.85f),
					_ => new Color(0.14f, 0.27f, 0.5f),
				};
				if (rivers.Lake[c] >= 0)
				{
					colour = lakeBlue;
				}
				colours[c] = colour * Vary(random);
				shaded[c] = shore.Kinds[c] != CellKind.Sea && shore.Kinds[c] != CellKind.DeepSea && rivers.Lake[c] < 0;
			}
			Texture2D picture = Patchwork(heights, cells, colours, shaded, sea, width);

			ISurfaceGrid grid = heights.Grid;
			int height = picture.height;
			float pixelMetres = Vector3.Distance(WorldHeightMap.PixelPoint(grid, width, height, 0, height / 2), WorldHeightMap.PixelPoint(grid, width, height, 1, height / 2));
			Color river = new Color(0.08f, 0.3f, 0.75f);
			for (int c = 0; c < cells.Count; c++)
			{
				if (!rivers.IsRiver(c))
				{
					continue;
				}
				Vector3 from = cells.Seeds[c];
				Vector3 to = cells.Seeds[rivers.Downstream[c]];
				// At least three pixels across, so the smallest streams show at a whole-world scale (wider than they are)
				float radius = Mathf.Max(1.5f, rivers.Width(c) / pixelMetres / 2 * 3);
				int steps = Mathf.CeilToInt(Vector3.Distance(from, to) / (pixelMetres * 0.5f)) + 1;
				for (int s = 0; s <= steps; s++)
				{
					Vector2 uv = grid.MapPosition(Vector3.Lerp(from, to, s / (float)steps));
					Dot(picture, uv.x * width, uv.y * height, radius, river);
				}
			}
			picture.Apply();
			return picture;
		}

		private static readonly Color[] regionColours =
		{
			new Color(0.86f, 0.52f, 0.42f), new Color(0.52f, 0.7f, 0.42f), new Color(0.46f, 0.6f, 0.84f), new Color(0.9f, 0.76f, 0.38f),
			new Color(0.7f, 0.5f, 0.78f), new Color(0.42f, 0.74f, 0.72f), new Color(0.84f, 0.6f, 0.7f), new Color(0.66f, 0.66f, 0.4f),
			new Color(0.56f, 0.56f, 0.74f), new Color(0.78f, 0.66f, 0.52f), new Color(0.5f, 0.78f, 0.56f), new Color(0.86f, 0.46f, 0.58f),
		};

		/// A region's colour on the maps
		public static Color RegionColour(int region) => regionColours[region % regionColours.Length];

		/// The regions: each its own colour over the ground's shading, the international ice white, coastal waters tinted
		/// with their owner's colour, open sea blue, the borders drawn, and each seat marked
		public static Texture2D RegionsMap(WorldHeights heights, WorldCells cells, WorldShore shore, WorldRegions regions, int width)
		{
			Color sea = new Color(0.2f, 0.34f, 0.56f);
			Color[] colours = new Color[cells.Count];
			bool[] shaded = new bool[cells.Count];
			System.Random random = new System.Random(cells.Settings.Seed);
			for (int c = 0; c < cells.Count; c++)
			{
				int r = regions.Region[c];
				bool land = WorldRegions.IsLand(shore, c);
				Color own = r == WorldRegions.International ? new Color(0.93f, 0.95f, 1f) : r >= 0 ? RegionColour(r) : sea;
				Color colour = r == WorldRegions.OpenSea ? sea : land ? own : Color.Lerp(sea, own, 0.3f);
				colours[c] = colour * Vary(random);
				shaded[c] = land;
			}
			Texture2D picture = Patchwork(heights, cells, colours, shaded, shore.Settings.SeaLevel, width, regions.Region);
			foreach (int seat in regions.Seats)
			{
				Vector2 uv = heights.Grid.MapPosition(cells.Seeds[seat]);
				Dot(picture, uv.x * width, uv.y * picture.height, 7, Color.white);
				Dot(picture, uv.x * width, uv.y * picture.height, 4.5f, new Color(0.15f, 0.08f, 0.12f));
			}
			picture.Apply();
			return picture;
		}

		/// The colour of each land use on the maps, in LandUse's order (after the old world map's)
		public static readonly Color[] LandUseColours =
		{
			new Color(0.82f, 0.2f, 0.22f), new Color(0.67f, 0.82f, 0.43f), new Color(0.89f, 0.81f, 0.47f), new Color(0.59f, 0.77f, 0.31f),
			new Color(0.42f, 0.66f, 0.38f), new Color(0.76f, 0.86f, 0.6f), new Color(0.77f, 0.75f, 0.51f), new Color(0.26f, 0.47f, 0.25f),
			new Color(0.62f, 0.62f, 0.44f), new Color(0.6f, 0.59f, 0.58f), new Color(0.93f, 0.95f, 0.97f), new Color(0.3f, 0.58f, 0.86f), new Color(0.2f, 0.33f, 0.55f),
		};

		/// Land use: each cell its use's colour over the ground's shading, the railways drawn over it
		public static Texture2D LandUseMap(WorldHeights heights, WorldCells cells, WorldShore shore, WorldLandUse landUse, WorldRoutes routes, int width)
		{
			Color[] colours = new Color[cells.Count];
			bool[] shaded = new bool[cells.Count];
			System.Random random = new System.Random(cells.Settings.Seed);
			for (int c = 0; c < cells.Count; c++)
			{
				LandUse use = landUse.Uses[c];
				colours[c] = LandUseColours[(int)use] * Vary(random);
				shaded[c] = use != LandUse.Sea && use != LandUse.Lake;
			}
			Texture2D picture = Patchwork(heights, cells, colours, shaded, shore.Settings.SeaLevel, width);
			if (routes != null)
			{
				ISurfaceGrid grid = heights.Grid;
				int height = picture.height;
				float pixelMetres = Vector3.Distance(WorldHeightMap.PixelPoint(grid, width, height, 0, height / 2), WorldHeightMap.PixelPoint(grid, width, height, 1, height / 2));
				foreach (Route route in routes.Routes)
				{
					for (int i = 1; i < route.cells.Length; i++)
					{
						Vector3 from = cells.Seeds[route.cells[i - 1]];
						Vector3 to = cells.Seeds[route.cells[i]];
						int steps = Mathf.CeilToInt(Vector3.Distance(from, to) / pixelMetres) + 1;
						for (int s = 0; s <= steps; s++)
						{
							Vector2 uv = grid.MapPosition(Vector3.Lerp(from, to, s / (float)steps));
							Dot(picture, uv.x * width, uv.y * height, route.main ? 1.6f : 1f, new Color(0.1f, 0.1f, 0.12f));
						}
					}
				}
				picture.Apply();
			}
			return picture;
		}

		/// The colour of each cover on the maps, in Cover's order (after the old world map's)
		public static readonly Color[] CoverColours =
		{
			Color.clear, new Color(0.09f, 0.39f, 0.2f), new Color(0.2f, 0.43f, 0.35f), new Color(0.35f, 0.59f, 0.16f), new Color(0.35f, 0.47f, 0.27f),
			new Color(0.27f, 0.47f, 0.2f), new Color(0.24f, 0.43f, 0.22f), new Color(0.16f, 0.33f, 0.24f), new Color(0.43f, 0.55f, 0.39f), new Color(0.39f, 0.55f, 0.27f),
			new Color(0.78f, 0.75f, 0.43f), new Color(0.75f, 0.67f, 0.47f), new Color(0.75f, 0.8f, 0.47f), new Color(0.59f, 0.47f, 0.51f), new Color(0.47f, 0.47f, 0.35f),
			new Color(0.67f, 0.69f, 0.63f), new Color(0.53f, 0.49f, 0.45f), new Color(0.6f, 0.59f, 0.58f),
		};

		/// Woods and wild: each wood, wild and rock cell its cover's colour, the rest as on the land use map, the
		/// worked land and settlements faded so the woods and wild stand out (the sea, lakes and ice as they are)
		public static Texture2D CoverMap(WorldHeights heights, WorldCells cells, WorldShore shore, WorldLandUse landUse, WorldCover cover, int width)
		{
			Color[] colours = new Color[cells.Count];
			bool[] shaded = new bool[cells.Count];
			System.Random random = new System.Random(cells.Settings.Seed);
			for (int c = 0; c < cells.Count; c++)
			{
				LandUse use = landUse.Uses[c];
				bool water = use == LandUse.Sea || use == LandUse.Lake || use == LandUse.Ice;
				Color colour = cover.Covers[c] != Cover.None ? CoverColours[(int)cover.Covers[c]] : water ? LandUseColours[(int)use] : Color.Lerp(LandUseColours[(int)use], new Color(0.92f, 0.92f, 0.9f), 0.5f);
				colours[c] = colour * Vary(random);
				shaded[c] = use != LandUse.Sea && use != LandUse.Lake;
			}
			return Patchwork(heights, cells, colours, shaded, shore.Settings.SeaLevel, width);
		}

		/// Special places over the woods and wild: settlement heroes small white dots, landmarks gold, ancient sites
		/// violet, each ringed dark
		public static Texture2D SpecialPlacesMap(WorldHeights heights, WorldCells cells, WorldShore shore, WorldLandUse landUse, WorldCover cover, WorldSpecialPlaces special, int width)
		{
			Texture2D picture = CoverMap(heights, cells, shore, landUse, cover, width);
			Color ring = new Color(0.1f, 0.06f, 0.08f);
			foreach (SpecialPlace place in special.Places)
			{
				Vector2 uv = heights.Grid.MapPosition(cells.Seeds[place.cell]);
				bool hero = WorldSpecialPlaces.IsHero(place.kind);
				bool ancient = WorldSpecialPlaces.IsAncient(place.kind);
				float radius = hero ? 4 : 7;
				Color colour = hero ? Color.white : ancient ? new Color(0.62f, 0.35f, 0.9f) : new Color(1f, 0.8f, 0.15f);
				Dot(picture, uv.x * width, uv.y * picture.height, radius + 2, ring);
				Dot(picture, uv.x * width, uv.y * picture.height, radius, colour);
			}
			picture.Apply();
			return picture;
		}

		/// The colour of each claim on the maps, in ClaimKind's order
		public static readonly Color[] ClaimColours =
		{
			Color.clear, new Color(0.15f, 0.45f, 0.9f), new Color(0.1f, 0.1f, 0.12f), new Color(0.3f, 0.3f, 0.34f), new Color(0.85f, 0.25f, 0.25f),
			new Color(0.3f, 0.58f, 0.86f), new Color(1f, 0.8f, 0.15f), new Color(0.62f, 0.35f, 0.9f),
			new Color(0.6f, 0.36f, 0.16f), new Color(0.9f, 0.45f, 0.1f), new Color(0.4f, 0.8f, 0.95f), new Color(0.95f, 0.85f, 0.2f),
			new Color(0.86f, 0.74f, 0.5f), new Color(0.12f, 0.36f, 0.14f), new Color(0.55f, 0.55f, 0.52f), new Color(0.45f, 0.3f, 0.18f), new Color(1f, 1f, 1f),
			new Color(0.75f, 0.75f, 0.8f), new Color(0.4f, 0.7f, 0.85f), new Color(0.95f, 0.95f, 1f), new Color(0.8f, 0.9f, 1f),
		};

		/// The claims at a whole-world scale: each cell shaded by how much of it is still usable (white all of it, deep
		/// red none), settlements and lakes in their colours, the sea blue
		public static Texture2D ClaimsMap(WorldHeights heights, WorldCells cells, WorldShore shore, WorldClaims claims, int width)
		{
			Color[] colours = new Color[cells.Count];
			bool[] shaded = new bool[cells.Count];
			for (int c = 0; c < cells.Count; c++)
			{
				bool water = shore.Kinds[c] == CellKind.Sea || shore.Kinds[c] == CellKind.DeepSea;
				if (water)
				{
					colours[c] = new Color(0.2f, 0.33f, 0.55f);
				}
				else if (claims.WholeCell[c] != ClaimKind.None)
				{
					colours[c] = ClaimColours[(int)claims.WholeCell[c]];
				}
				else
				{
					colours[c] = Color.Lerp(new Color(0.55f, 0.08f, 0.1f), new Color(0.95f, 0.95f, 0.92f), claims.Usable[c]);
				}
				shaded[c] = !water;
			}
			return Patchwork(heights, cells, colours, shaded, shore.Settings.SeaLevel, width);
		}

		/// The lanes over the land use: lanes drawn as pale tracks along the cell edges, the rest as on the land use map
		public static Texture2D LanesMap(WorldHeights heights, WorldCells cells, WorldShore shore, WorldLandUse landUse, WorldLanes lanes, int width)
		{
			Texture2D picture = LandUseMap(heights, cells, shore, landUse, null, width);
			ISurfaceGrid grid = heights.Grid;
			int height = picture.height;
			float pixelMetres = Vector3.Distance(WorldHeightMap.PixelPoint(grid, width, height, 0, height / 2), WorldHeightMap.PixelPoint(grid, width, height, 1, height / 2));
			Color lane = new Color(0.98f, 0.92f, 0.75f);
			foreach (CellEdge edge in lanes.Edges)
			{
				if (edge.kind != EdgeKind.Lane)
				{
					continue;
				}
				Vector3 from = cells.Corners[edge.from];
				Vector3 to = cells.Corners[edge.to];
				int steps = Mathf.CeilToInt(Vector3.Distance(from, to) / pixelMetres) + 1;
				for (int s = 0; s <= steps; s++)
				{
					Vector2 uv = grid.MapPosition(Vector3.Lerp(from, to, s / (float)steps));
					Dot(picture, uv.x * width, uv.y * height, 0.8f, lane);
				}
			}
			picture.Apply();
			return picture;
		}

		/// One cell drawn from its plan alone (nothing else read): its ground in its use's or cover's colour, its edges
		/// in what runs along them at their widths, its strips and spots at theirs, its special places as dots; the
		/// neighbouring ground pale. North up, the seed in the middle
		public static Texture2D CellFromPlan(CellPlan plan, float metres, int size, LaneSettings laneWidths, CellLayers layers = CellLayers.All)
		{
			Texture2D picture = new Texture2D(size, size, TextureFormat.RGB24, false);
			Color[] pixels = new Color[size * size];
			Color ground = plan.cover != Cover.None ? CoverColours[(int)plan.cover] : LandUseColours[(int)plan.use];
			Color outside = new Color(0.93f, 0.93f, 0.9f);
			float pixel = metres / size;
			float lowBench = float.PositiveInfinity;
			float highBench = float.NegativeInfinity;
			foreach (CellBench bench in plan.benches)
			{
				lowBench = Mathf.Min(lowBench, bench.level);
				highBench = Mathf.Max(highBench, bench.level);
			}
			Color plotCore = new Color(0.62f, 0.30f, 0.22f);
			Color plotOuter = new Color(0.93f, 0.86f, 0.72f);
			System.Threading.Tasks.Parallel.For(0, size, y =>
			{
				for (int x = 0; x < size; x++)
				{
					Vector2 p = new Vector2((x + 0.5f - size / 2f) * pixel, (y + 0.5f - size / 2f) * pixel);
					bool inside = Inside(plan.corners, p);
					Color colour = inside ? plan.station ? ClaimColours[(int)ClaimKind.Station] : ground : outside;
					if ((layers & CellLayers.Benches) != 0 && !plan.station)
					{
						foreach (CellBench bench in plan.benches)
						{
							if (Inside(bench.corners, p))
							{
								float t = highBench > lowBench ? (bench.level - lowBench) / (highBench - lowBench) : 0.5f;
								colour = Color.Lerp(new Color(0.35f, 0.45f, 0.30f), new Color(0.85f, 0.9f, 0.6f), t);
							}
						}
					}
					if ((layers & CellLayers.Plots) != 0)
					{
						foreach (CellPlot plot in plan.plots)
						{
							if (!Inside(plot.corners, p))
							{
								continue;
							}
							float edge = float.PositiveInfinity;
							for (int k = 0; k < plot.corners.Length; k++)
							{
								edge = Mathf.Min(edge, DistanceToSegment(p, plot.corners[k], plot.corners[(k + 1) % plot.corners.Length]));
							}
							colour = edge < pixel * 0.9f ? new Color(0.12f, 0.1f, 0.1f) : Color.Lerp(plotCore, plotOuter, Mathf.Clamp01(plot.ring / 4f));
						}
					}
					for (int k = 0; k < plan.corners.Length; k++)
					{
						EdgeKind kind = plan.edges[k];
						float half = kind switch
						{
							EdgeKind.Lane => laneWidths.LaneWidth,
							EdgeKind.Hedge => laneWidths.HedgeWidth,
							EdgeKind.Wall => laneWidths.WallWidth,
							EdgeKind.Fence => laneWidths.FenceWidth,
							_ => 0,
						} / 2;
						float d = DistanceToSegment(p, plan.corners[k], plan.corners[(k + 1) % plan.corners.Length]);
						if ((layers & CellLayers.Edges) != 0 && kind != EdgeKind.None && d <= Mathf.Max(half, pixel * 0.7f))
						{
							colour = ClaimColours[(int)ClaimKind.Lane + (int)kind - 1];
						}
						else if (d <= pixel * 0.6f)
						{
							colour = Color.Lerp(colour, Color.black, 0.6f);
						}
					}
					foreach (CellPiece piece in (layers & CellLayers.Strips) != 0 ? plan.pieces : new List<CellPiece>())
					{
						for (int i = 0; i < piece.points.Length - 1; i++)
						{
							Vector2 a = piece.points[i];
							Vector2 ab = piece.points[i + 1] - a;
							float along = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
							float half = Mathf.Lerp(piece.widths[i], piece.widths[i + 1], along) / 2;
							float d = (a + ab * along - p).magnitude;
							if (d <= half)
							{
								colour = ClaimColours[(int)piece.kind];
							}
							else if (d <= half + piece.margin)
							{
								colour = Color.Lerp(colour, ClaimColours[(int)piece.kind], 0.35f);
							}
							else if (piece.editSides != null && d <= Mathf.Lerp(piece.editHalf[i] + piece.editSides[i], piece.editHalf[i + 1] + piece.editSides[i + 1], along))
							{
								colour = Color.Lerp(colour, ClaimColours[(int)piece.kind], 0.18f);
							}
						}
					}
					foreach (CellPath path in (layers & CellLayers.Paths) != 0 ? plan.paths : new List<CellPath>())
					{
						if (DistanceToSegment(p, path.a, path.b) <= Mathf.Max(path.width / 2, pixel * 0.6f))
						{
							colour = path.kind == PathKind.Terrace ? new Color(0.85f, 0.75f, 0.5f) : Color.white;
						}
					}
					foreach (CellSpot spot in (layers & CellLayers.Spots) != 0 ? plan.spots : new List<CellSpot>())
					{
						if ((spot.centre - p).magnitude <= spot.radius)
						{
							colour = Color.Lerp(colour, ClaimColours[(int)spot.kind], 0.6f);
						}
					}
					foreach (CellSpecial special in (layers & CellLayers.Specials) != 0 ? plan.specials : new List<CellSpecial>())
					{
						if ((special.at - p).magnitude <= pixel * 5)
						{
							colour = WorldSpecialPlaces.IsHero(special.kind) ? Color.white : new Color(1f, 0.8f, 0.15f);
						}
					}
					if (!inside)
					{
						colour = Color.Lerp(colour, outside, 0.55f);
					}
					pixels[y * size + x] = colour;
				}
			});
			picture.SetPixels(pixels);
			picture.Apply();
			return picture;
		}

		private static bool Inside(Vector2[] polygon, Vector2 p)
		{
			bool inside = false;
			for (int i = 0, j = polygon.Length - 1; i < polygon.Length; j = i++)
			{
				if ((polygon[i].y > p.y) != (polygon[j].y > p.y) && p.x < (polygon[j].x - polygon[i].x) * (p.y - polygon[i].y) / (polygon[j].y - polygon[i].y) + polygon[i].x)
				{
					inside = !inside;
				}
			}
			return inside;
		}

		private static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
		{
			Vector2 ab = b - a;
			float along = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
			return (a + ab * along - p).magnitude;
		}

		/// A close look at the ground once the edits are made, beside the same ground as it was: straight down, north up,
		/// each coloured over the pair's range and lit from the north-west with the relief doubled, so terraces, cuttings,
		/// banks and channels show
		public static Texture2D EditsCloseUp(WorldHeights heights, WorldCells cells, WorldSettlements settlements, WorldGroundEdits edits, WorldStreets streets, Vector3 centre,
			float metres, int size)
		{
			float radius = ((SphereGrid)heights.Grid).Radius;
			Vector3 up = centre.normalized;
			Vector3 east = Vector3.Cross(Vector3.up, up).sqrMagnitude > 1e-6f ? Vector3.Cross(Vector3.up, up).normalized : Vector3.right;
			Vector3 north = Vector3.Cross(up, east);
			List<(LineEdit piece, int line, int first)>[] byCell = edits.ByCell(cells);
			List<PadEdit>[] pads = edits.PadsByCell(cells);
			List<PadEdit> noPads = new List<PadEdit>();
			List<Vector3>[] outlines = edits.OutlineByCell(cells, settlements);
			List<Vector3> noOutline = new List<Vector3>();
			List<Bench>[] benches = streets.BenchesByCell(cells);
			float[,] before = new float[size, size];
			float[,] after = new float[size, size];
			System.Threading.Tasks.Parallel.For(0, size, y =>
			{
				List<LineEdit> lines = new List<LineEdit>();
				for (int x = 0; x < size; x++)
				{
					Vector3 point = (up + (east * ((x + 0.5f) / size - 0.5f) + north * ((y + 0.5f) / size - 0.5f)) * (metres / radius)).normalized * radius;
					float ground = heights.HeightAt(point);
					int cell = cells.CellAt(point);
					lines.Clear();
					if (byCell[cell] != null)
					{
						foreach ((LineEdit piece, int _, int _) in byCell[cell])
						{
							lines.Add(piece);
						}
					}
					before[x, y] = ground;
					float level = WorldStreets.LevelAt(cells.Seeds[cell], point, benches[cell], out float fromEdge);
					float weight = float.IsNaN(level) ? 0 : WorldGroundEdits.TerraceWeight(point, outlines[cell] ?? noOutline, edits.Settings.EdgeBlend) *
					                                        WorldGroundEdits.Bank(fromEdge, edits.Settings.BankWidth);
					after[x, y] = WorldGroundEdits.Edited(point, ground, level, weight, lines, pads[cell] ?? noPads, edits.Settings.PadFlat, edits.Settings.SideSlope);
				}
			});
			float low = float.PositiveInfinity;
			float high = float.NegativeInfinity;
			foreach (float h in before)
			{
				low = Mathf.Min(low, h);
				high = Mathf.Max(high, h);
			}
			foreach (float h in after)
			{
				low = Mathf.Min(low, h);
				high = Mathf.Max(high, h);
			}
			Texture2D picture = new Texture2D(size * 2, size, TextureFormat.RGB24, false);
			float pixel = metres / size;
			Paint(picture, before, 0, low, Mathf.Max(high, low + 1), pixel * 0.5f);
			Paint(picture, after, size, low, Mathf.Max(high, low + 1), pixel * 0.5f);
			for (int y = 0; y < size; y++)
			{
				picture.SetPixel(size, y, Color.white);
			}
			picture.Apply();
			return picture;
		}

		/// A town's paths and plots from above, north up, over its ground and claims: plots by age (the old core
		/// red-brown, the later rings paler) with dark outlines, streets white, terrace paths sand
		public static Texture2D TownMap(string bodyName, int settlement, int size)
		{
			WorldHeights heights = WorldHeightsBaker.Load(bodyName);
			WorldCells cells = WorldCellsBaker.Load(bodyName);
			WorldSettlements settlements = WorldSettlementsBaker.Load(bodyName);
			WorldClaims claims = WorldClaimsBaker.Load(bodyName);
			WorldStreets streets = WorldStreetsBaker.Load(bodyName);
			if (heights == null || cells == null || settlements == null || streets == null || settlement >= settlements.Places.Length)
			{
				return null;
			}
			Vector3 centre = Vector3.zero;
			foreach (int c in settlements.Places[settlement].cells)
			{
				centre += cells.Seeds[c];
			}
			centre /= settlements.Places[settlement].cells.Length;
			float reach = 0;
			foreach (int c in settlements.Places[settlement].cells)
			{
				for (int k = 0; k < cells.CornerCount(c); k++)
				{
					reach = Mathf.Max(reach, Vector3.Distance(centre, cells.Corner(c, k)));
				}
			}
			float metres = Mathf.Max(200, reach * 2.4f);
			Texture2D picture = CloseUp(heights, cells, centre, metres, size, out float _, out float _, claims);
			// The planet's radius (a seed's), not the averaged centre's, which lies below the surface across a city
			float radius = cells.Seeds[settlements.Places[settlement].centre].magnitude;
			Vector3 up = centre.normalized;
			Vector3 east = Vector3.Cross(Vector3.up, up).sqrMagnitude > 1e-6f ? Vector3.Cross(Vector3.up, up).normalized : Vector3.right;
			Vector3 north = Vector3.Cross(up, east);
			float pixel = metres / size;
			Vector2 ToPixel(Vector3 p)
			{
				Vector3 d = p.normalized * radius - up * radius;
				return new Vector2(Vector3.Dot(d, east) / pixel + size / 2f, Vector3.Dot(d, north) / pixel + size / 2f);
			}
			Color core = new Color(0.62f, 0.30f, 0.22f);
			Color outer = new Color(0.93f, 0.86f, 0.72f);
			Color outline = new Color(0.12f, 0.1f, 0.1f);
			foreach (Plot plot in streets.Plots)
			{
				if (plot.settlement != settlement)
				{
					continue;
				}
				Vector2[] corners = new Vector2[plot.corners.Length];
				Vector2 min = new Vector2(float.MaxValue, float.MaxValue);
				Vector2 max = new Vector2(float.MinValue, float.MinValue);
				for (int k = 0; k < corners.Length; k++)
				{
					corners[k] = ToPixel(plot.corners[k]);
					min = Vector2.Min(min, corners[k]);
					max = Vector2.Max(max, corners[k]);
				}
				Color fill = Color.Lerp(core, outer, Mathf.Clamp01((float)plot.ring / streets.Settings.OuterRing));
				for (int y = Mathf.Max(0, (int)min.y); y <= Mathf.Min(size - 1, (int)max.y + 1); y++)
				{
					for (int x = Mathf.Max(0, (int)min.x); x <= Mathf.Min(size - 1, (int)max.x + 1); x++)
					{
						Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
						if (!Inside(corners, p))
						{
							continue;
						}
						float edge = float.PositiveInfinity;
						for (int k = 0; k < corners.Length; k++)
						{
							edge = Mathf.Min(edge, DistanceToSegment(p, corners[k], corners[(k + 1) % corners.Length]));
						}
						picture.SetPixel(x, y, edge < 0.9f ? outline : fill);
					}
				}
			}
			// The rivers, railways and crossings running through the town, over its plots (the close-up shows only the
			// settlement's whole-cell claim there)
			if (claims != null)
			{
				claims.Candidates(cells, out List<int>[] lineCandidates, out List<int>[] spotCandidates);
				List<int> none = new List<int>();
				Color[] pixels = picture.GetPixels();
				System.Threading.Tasks.Parallel.For(0, size, y =>
				{
					for (int x = 0; x < size; x++)
					{
						Vector3 point = (up + (east * ((x + 0.5f) / size - 0.5f) + north * ((y + 0.5f) / size - 0.5f)) * (metres / radius)).normalized * radius;
						int cell = cells.CellAt(point);
						if (settlements.SettlementOf[cell] != settlement)
						{
							continue;
						}
						ClaimKind kind = claims.StripAt(point, lineCandidates[cell] ?? none, spotCandidates[cell] ?? none, false);
						if (kind != ClaimKind.None)
						{
							pixels[y * size + x] = Color.Lerp(pixels[y * size + x], ClaimColours[(int)kind], 0.85f);
						}
					}
				});
				picture.SetPixels(pixels);
			}
			foreach (StreetPath path in streets.Paths)
			{
				Vector2 a = ToPixel(path.a);
				Vector2 b = ToPixel(path.b);
				float half = Mathf.Max(0.6f, path.width / 2 / pixel);
				Color colour = path.kind == PathKind.Terrace ? new Color(0.85f, 0.75f, 0.5f) : Color.white;
				Vector2 min = Vector2.Min(a, b) - Vector2.one * (half + 1);
				Vector2 max = Vector2.Max(a, b) + Vector2.one * (half + 1);
				for (int y = Mathf.Max(0, (int)min.y); y <= Mathf.Min(size - 1, (int)max.y); y++)
				{
					for (int x = Mathf.Max(0, (int)min.x); x <= Mathf.Min(size - 1, (int)max.x); x++)
					{
						if (DistanceToSegment(new Vector2(x + 0.5f, y + 0.5f), a, b) <= half)
						{
							picture.SetPixel(x, y, colour);
						}
					}
				}
			}
			picture.Apply();
			return picture;
		}

		/// The colour of each kind of settlement on the maps, in SettlementKind's order
		public static readonly Color[] SettlementColours =
		{
			new Color(0.62f, 0.05f, 0.12f), new Color(0.85f, 0.18f, 0.2f), new Color(0.95f, 0.5f, 0.2f), new Color(0.96f, 0.76f, 0.25f), new Color(0.9f, 0.3f, 0.7f),
		};

		/// The railways over the settlements: main lines thick, branches thin, plain track and earthworks dark, viaducts
		/// and bridges brown, tunnels dashed, sea crossings cyan and dashed, each station ringed
		public static Texture2D RoutesMap(WorldHeights heights, WorldCells cells, WorldShore shore, WorldRegions regions, WorldSettlements settlements, WorldRoutes routes, int width)
		{
			Texture2D picture = SettlementsMap(heights, cells, shore, regions, settlements, width);
			ISurfaceGrid grid = heights.Grid;
			int height = picture.height;
			float pixelMetres = Vector3.Distance(WorldHeightMap.PixelPoint(grid, width, height, 0, height / 2), WorldHeightMap.PixelPoint(grid, width, height, 1, height / 2));
			Color dark = new Color(0.08f, 0.08f, 0.1f);
			Color brown = new Color(0.55f, 0.3f, 0.12f);
			Color cyan = new Color(0.1f, 0.85f, 0.95f);
			foreach (Route route in routes.Routes)
			{
				float radius = route.main ? 2.6f : 1.5f;
				float travelled = 0;
				for (int i = 1; i < route.cells.Length; i++)
				{
					Vector3 from = cells.Seeds[route.cells[i - 1]];
					Vector3 to = cells.Seeds[route.cells[i]];
					RouteStructure structure = route.structures[i];
					Color colour = structure switch
					{
						RouteStructure.Viaduct => brown,
						RouteStructure.Bridge => brown,
						RouteStructure.SeaCrossing => cyan,
						_ => dark,
					};
					bool dashed = structure == RouteStructure.Tunnel || structure == RouteStructure.SeaCrossing;
					float length = Vector3.Distance(from, to);
					int steps = Mathf.CeilToInt(length / (pixelMetres * 0.5f)) + 1;
					for (int s = 0; s <= steps; s++)
					{
						float along = travelled + length * s / steps;
						if (dashed && (int)(along / (pixelMetres * 6)) % 2 == 1)
						{
							continue;
						}
						Vector2 uv = grid.MapPosition(Vector3.Lerp(from, to, s / (float)steps));
						Dot(picture, uv.x * width, uv.y * height, radius, colour);
					}
					travelled += length;
				}
			}
			foreach (Route route in routes.Routes)
			{
				foreach (int end in new[] { route.cells[0], route.cells[route.cells.Length - 1] })
				{
					Vector2 uv = grid.MapPosition(cells.Seeds[end]);
					Dot(picture, uv.x * width, uv.y * height, 4.5f, dark);
					Dot(picture, uv.x * width, uv.y * height, 2.5f, Color.white);
				}
			}
			picture.Apply();
			return picture;
		}

		/// The settlements: each place's cells in its kind's colour and outlined, over its province's colour faded, the
		/// sea blue; each centre a dot, the planet's capital a large ringed one
		public static Texture2D SettlementsMap(WorldHeights heights, WorldCells cells, WorldShore shore, WorldRegions regions, WorldSettlements settlements, int width)
		{
			Color sea = new Color(0.22f, 0.36f, 0.58f);
			Color[] colours = new Color[cells.Count];
			bool[] shaded = new bool[cells.Count];
			for (int c = 0; c < cells.Count; c++)
			{
				int r = regions.Region[c];
				bool land = WorldRegions.IsLand(shore, c);
				Color own = r == WorldRegions.International ? new Color(0.93f, 0.95f, 1f) : r >= 0 ? RegionColour(r) : sea;
				Color colour = land ? Color.Lerp(own, new Color(0.92f, 0.92f, 0.9f), 0.55f) : sea;
				int s = settlements.SettlementOf[c];
				if (s >= 0)
				{
					colour = SettlementColours[(int)settlements.Places[s].kind];
				}
				colours[c] = colour;
				shaded[c] = land;
			}
			Texture2D picture = Patchwork(heights, cells, colours, shaded, shore.Settings.SeaLevel, width, settlements.SettlementOf);
			foreach (Settlement place in settlements.Places)
			{
				Vector2 uv = heights.Grid.MapPosition(cells.Seeds[place.centre]);
				bool capital = place.kind == SettlementKind.Capital;
				Dot(picture, uv.x * width, uv.y * picture.height, capital ? 9 : 4, Color.white);
				Dot(picture, uv.x * width, uv.y * picture.height, capital ? 6 : 2.5f, new Color(0.1f, 0.05f, 0.08f));
			}
			picture.Apply();
			return picture;
		}

		/// A filled round dot on a map, wrapping round its left and right edges
		private static void Dot(Texture2D picture, float cx, float cy, float radius, Color colour)
		{
			int reach = Mathf.CeilToInt(radius);
			for (int dy = -reach; dy <= reach; dy++)
			{
				for (int dx = -reach; dx <= reach; dx++)
				{
					if (dx * dx + dy * dy > radius * radius + 0.25f)
					{
						continue;
					}
					int x = ((Mathf.FloorToInt(cx) + dx) % picture.width + picture.width) % picture.width;
					int y = Mathf.FloorToInt(cy) + dy;
					if (y >= 0 && y < picture.height)
					{
						picture.SetPixel(x, y, colour);
					}
				}
			}
		}

		/// A touch lighter or darker, so neighbouring cells tell apart
		private static float Vary(System.Random random) => 0.93f + 0.14f * (float)random.NextDouble();

		/// Cells filled with their colours over the ground's shading (where shaded), thin edges, and a line where the
		/// ground crosses a level (NaN: none)
		private static Texture2D Patchwork(WorldHeights heights, WorldCells cells, Color[] colours, bool[] shadedCells, float lineLevel, int width, int[] groups = null)
		{
			ISurfaceGrid grid = heights.Grid;
			int height = Mathf.Max(1, Mathf.RoundToInt(width / grid.MapAspect));
			float[,] ground = new float[width, height];
			int[,] cellOf = new int[width, height];
			float[,] fromEdge = new float[width, height];
			System.Threading.Tasks.Parallel.For(0, height, y =>
			{
				for (int x = 0; x < width; x++)
				{
					Vector3 point = WorldHeightMap.PixelPoint(grid, width, height, x, y);
					ground[x, y] = heights.HeightAt(point);
					cellOf[x, y] = cells.CellAt(point, out float edge);
					fromEdge[x, y] = edge;
				}
			});

			float pixelMetres = Vector3.Distance(WorldHeightMap.PixelPoint(grid, width, height, 0, height / 2), WorldHeightMap.PixelPoint(grid, width, height, 1, height / 2));
			Vector3 light = new Vector3(-1, 1, 1.2f).normalized;
			Color line = new Color(0.1f, 0.1f, 0.12f);
			Color32[] pixels = new Color32[width * height];
			System.Threading.Tasks.Parallel.For(0, height, y =>
			{
				for (int x = 0; x < width; x++)
				{
					int c = cellOf[x, y];
					Color colour = colours[c];
					if (shadedCells[c])
					{
						float dx = ground[(x + 1) % width, y] - ground[(x + width - 1) % width, y];
						float dy = ground[x, Mathf.Min(y + 1, height - 1)] - ground[x, Mathf.Max(y - 1, 0)];
						Vector3 normal = new Vector3(-dx, -dy, 2 * pixelMetres * 0.1f).normalized;
						colour *= Mathf.Lerp(0.7f, 1.12f, Mathf.Clamp01(Vector3.Dot(normal, light)));
					}
					if (fromEdge[x, y] < pixelMetres * 0.5f)
					{
						colour = Color.Lerp(colour, line, shadedCells[c] ? 0.35f : 0.15f);
					}
					// Borders between groups (regions): where the next pixel along or up is another group's
					if (groups != null)
					{
						int group = groups[c];
						int right = groups[cellOf[(x + 1) % width, y]];
						int up = groups[cellOf[x, Mathf.Min(y + 1, height - 1)]];
						if ((right != group || up != group) && (group >= 0 || right >= 0 || up >= 0))
						{
							colour = Color.Lerp(colour, new Color(0.15f, 0.08f, 0.12f), 0.85f);
						}
					}
					if (!float.IsNaN(lineLevel))
					{
						bool above = ground[x, y] > lineLevel;
						if (above != ground[(x + 1) % width, y] > lineLevel || above != ground[x, Mathf.Min(y + 1, height - 1)] > lineLevel)
						{
							colour = new Color(0.1f, 0.18f, 0.32f);
						}
					}
					colour.a = 1;
					pixels[y * width + x] = colour;
				}
			});
			Texture2D picture = new Texture2D(width, height, TextureFormat.RGBA32, false);
			picture.SetPixels32(pixels);
			picture.Apply();
			return picture;
		}

		/// A cell's colour for its mean height: blues under the sea, deeper darker; then green to olive to brown to grey
		private static Color CellColour(float mean, float seaLevel, float low, float high)
		{
			if (mean <= seaLevel)
			{
				float depth = Mathf.InverseLerp(seaLevel, low, mean);
				return Color.Lerp(new Color(0.42f, 0.62f, 0.82f), new Color(0.12f, 0.24f, 0.45f), Mathf.Sqrt(depth));
			}
			Color[] land = { new Color(0.55f, 0.72f, 0.38f), new Color(0.45f, 0.62f, 0.32f), new Color(0.62f, 0.6f, 0.38f), new Color(0.55f, 0.47f, 0.38f), new Color(0.72f, 0.7f, 0.68f), new Color(0.93f, 0.94f, 0.95f) };
			float t = Mathf.InverseLerp(seaLevel, high, mean) * (land.Length - 1);
			int k = Mathf.Min((int)t, land.Length - 2);
			return Color.Lerp(land[k], land[k + 1], t - k);
		}

		/// A close look at one place, straight down, north up: the ground shaded and coloured over its own range, and the
		/// cells' edges drawn on it where there are cells
		public static Texture2D CloseUp(WorldHeights heights, WorldCells cells, Vector3 centre, float metres, int size, out float low, out float high, WorldClaims claims = null)
		{
			List<int>[] lineCandidates = null;
			List<int>[] spotCandidates = null;
			if (claims != null && cells != null)
			{
				claims.Candidates(cells, out lineCandidates, out spotCandidates);
			}
			List<int> none = new List<int>();
			ClaimKind[,] claimed = new ClaimKind[size, size];
			float radius = ((SphereGrid)heights.Grid).Radius;
			Vector3 up = centre.normalized;
			Vector3 east = Vector3.Cross(Vector3.up, up).sqrMagnitude > 1e-6f ? Vector3.Cross(Vector3.up, up).normalized : Vector3.right;
			Vector3 north = Vector3.Cross(up, east);
			float pixel = metres / size;
			float[,] ground = new float[size, size];
			float[,] edges = new float[size, size];
			System.Threading.Tasks.Parallel.For(0, size, y =>
			{
				for (int x = 0; x < size; x++)
				{
					Vector3 point = (up + (east * ((x + 0.5f) / size - 0.5f) + north * ((y + 0.5f) / size - 0.5f)) * (metres / radius)).normalized * radius;
					ground[x, y] = heights.HeightAt(point);
					edges[x, y] = float.PositiveInfinity;
					if (cells != null)
					{
						int cell = cells.CellAt(point, out float fromEdge);
						edges[x, y] = fromEdge;
						if (lineCandidates != null)
						{
							claimed[x, y] = claims.ClaimAt(point, cell, lineCandidates[cell] ?? none, spotCandidates[cell] ?? none);
						}
					}
				}
			});
			low = float.PositiveInfinity;
			high = float.NegativeInfinity;
			foreach (float h in ground)
			{
				low = Mathf.Min(low, h);
				high = Mathf.Max(high, h);
			}
			Texture2D picture = new Texture2D(size, size, TextureFormat.RGB24, false);
			Paint(picture, ground, 0, low, Mathf.Max(high, low + 1), pixel * 0.5f);
			Color line = new Color(0.08f, 0.08f, 0.1f);
			for (int y = 0; y < size; y++)
			{
				for (int x = 0; x < size; x++)
				{
					if (claimed[x, y] != ClaimKind.None)
					{
						picture.SetPixel(x, y, Color.Lerp(picture.GetPixel(x, y), ClaimColours[(int)claimed[x, y]], claimed[x, y] == ClaimKind.Settlement ? 0.45f : 0.85f));
					}
					if (edges[x, y] < pixel * 0.8f)
					{
						picture.SetPixel(x, y, Color.Lerp(picture.GetPixel(x, y), line, 0.75f));
					}
				}
			}
			picture.Apply();
			return picture;
		}

		/// A direction's height (m), from the query
		private static float Sample(WorldHeights heights, Vector3 direction)
		{
			return heights.HeightAt(direction);
		}

		/// Heights into a panel: a dark-blue to yellow ramp from low to high, lit from the north-west
		private static void Paint(Texture2D picture, float[,] heights, int left, float low, float high, float pixelMetres)
		{
			Color[] ramp = { new Color(0.18f, 0.10f, 0.35f), new Color(0.15f, 0.40f, 0.55f), new Color(0.20f, 0.65f, 0.50f), new Color(0.70f, 0.80f, 0.30f), new Color(0.98f, 0.92f, 0.55f) };
			int width = heights.GetLength(0);
			int rows = heights.GetLength(1);
			Vector3 light = new Vector3(-1, 1, 1.2f).normalized;
			for (int y = 0; y < rows; y++)
			{
				for (int x = 0; x < width; x++)
				{
					float t = Mathf.InverseLerp(low, high, heights[x, y]) * (ramp.Length - 1);
					int k = Mathf.Min((int)t, ramp.Length - 2);
					Color colour = Color.Lerp(ramp[k], ramp[k + 1], t - k);
					float dx = heights[Mathf.Min(x + 1, width - 1), y] - heights[Mathf.Max(x - 1, 0), y];
					float dy = heights[x, Mathf.Min(y + 1, rows - 1)] - heights[x, Mathf.Max(y - 1, 0)];
					Vector3 normal = new Vector3(-dx, -dy, 2 * pixelMetres).normalized;
					float shade = Mathf.Lerp(0.55f, 1.15f, Mathf.Clamp01(Vector3.Dot(normal, light)));
					picture.SetPixel(left + x, y, colour * shade);
				}
			}
		}

		/// A triangle's colour: its face's, lighter for the row's upright triangles, darker for the upside-down ones,
		/// with its edges drawn where a weight is near zero
		private static Color Shade(WorldTriangles world, int divisions, Vector3 direction, float edge)
		{
			int triangle = world.Locate(direction, out Vector3 weights);
			int steps = divisions + 1;
			int face = triangle / (steps * steps);
			int inFace = triangle % (steps * steps);
			int row = (int)Mathf.Sqrt(inFace);
			bool upright = (inFace - row * row) % 2 == 0;
			Color colour = faceColours[face] * (upright ? 1f : 0.82f);
			colour.a = 1;
			if (Mathf.Min(weights.x, Mathf.Min(weights.y, weights.z)) < edge)
			{
				colour = Color.Lerp(colour, new Color(0.15f, 0.15f, 0.18f), 0.8f);
			}
			return colour;
		}
	}
}
