using UnityEngine;

namespace Layout
{
	/// The whole world's ground as one image of heights: each pixel the height query at the point its centre shows, in
	/// the grid's own map projection (a planet's is longitude by latitude). Rows run from the bottom (v 0) up, as
	/// Unity's textures do. Built in parallel: the query only reads.
	public class WorldHeightMap
	{
		public readonly int Width;
		public readonly int Height;

		/// Metres above the base surface, row by row from the bottom
		public readonly float[] Metres;

		public readonly float Low;
		public readonly float High;

		/// How far apart neighbouring pixels are across the middle row (m): the map's finest spacing on a planet
		public readonly float PixelMetres;

		private WorldHeightMap(int width, int height, float[] metres, float pixelMetres)
		{
			Width = width;
			Height = height;
			Metres = metres;
			PixelMetres = pixelMetres;
			Low = float.PositiveInfinity;
			High = float.NegativeInfinity;
			foreach (float m in metres)
			{
				Low = Mathf.Min(Low, m);
				High = Mathf.Max(High, m);
			}
		}

		public float At(int x, int y)
		{
			return Metres[y * Width + x];
		}

		/// The point a pixel's centre shows
		public static Vector3 PixelPoint(ISurfaceGrid grid, int width, int height, int x, int y)
		{
			return grid.MapPoint((x + 0.5f) / width, (y + 0.5f) / height);
		}

		public static WorldHeightMap Build(WorldHeights heights, int width)
		{
			ISurfaceGrid grid = heights.Grid;
			int height = Mathf.Max(1, Mathf.RoundToInt(width / grid.MapAspect));
			float[] metres = new float[width * height];
			System.Threading.Tasks.Parallel.For(0, height, y =>
			{
				for (int x = 0; x < width; x++)
				{
					metres[y * width + x] = heights.HeightAt(PixelPoint(grid, width, height, x, y));
				}
			});
			float pixelMetres = Vector3.Distance(PixelPoint(grid, width, height, 0, height / 2), PixelPoint(grid, width, height, 1, height / 2));
			return new WorldHeightMap(width, height, metres, pixelMetres);
		}
	}
}
