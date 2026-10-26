using UnityEngine;

namespace Layout
{
	/// Grows a body's regions over its cells and saves them with a map (Assets/Generated/Layout, out of git)
	public static class WorldRegionsBaker
	{
		public static string PathFor(string body) => $"{WorldHeightsBaker.Folder}/{body} Regions.bytes";

		public static string MapPathFor(string body) => $"{WorldHeightsBaker.Folder}/{body} Regions Map.png";

		/// Grow, save and map; returns a line for the log
		public static string GrowAndSave(string bodyName, RegionSettings settings)
		{
			System.Diagnostics.Stopwatch timer = System.Diagnostics.Stopwatch.StartNew();
			WorldCells cells = WorldCellsBaker.Load(bodyName);
			WorldShore shore = WorldShoreBaker.Load(bodyName);
			WorldRivers rivers = WorldRiversBaker.Load(bodyName);
			WorldClimate climate = WorldClimateBaker.Load(bodyName);
			if (cells == null || cells.Mean == null || shore == null || rivers == null || climate == null)
			{
				return "Make the cells, shoreline, climate and rivers first";
			}
			WorldRegions regions = WorldRegions.Grow(cells, shore, rivers, climate, settings);
			System.IO.File.WriteAllBytes(PathFor(bodyName), regions.ToBytes());
			long grown = timer.ElapsedMilliseconds;
			Texture2D map = LayoutPictures.RegionsMap(WorldHeightsBaker.Load(bodyName), cells, shore, regions, 4096);
			System.IO.File.WriteAllBytes(MapPathFor(bodyName), map.EncodeToPNG());
			Object.DestroyImmediate(map);
			return $"{bodyName}: {regions.Seats.Length} regions, land {Areas(regions, cells, shore)}, and {International(regions, cells, shore) / 100:F1} km² international ice; grown in {grown} ms, mapped in {timer.ElapsedMilliseconds - grown} ms";
		}

		/// Each region's land, in km², for reading
		public static string Areas(WorldRegions regions, WorldCells cells, WorldShore shore)
		{
			float[] area = regions.LandArea(cells, shore);
			return string.Join(", ", System.Array.ConvertAll(area, a => $"{a / 100:F1} km²"));
		}

		/// The international region's land (ha)
		public static float International(WorldRegions regions, WorldCells cells, WorldShore shore)
		{
			float area = 0;
			for (int c = 0; c < cells.Count; c++)
			{
				area += regions.Region[c] == WorldRegions.International && WorldRegions.IsLand(shore, c) ? cells.Area[c] / 10000 : 0;
			}
			return area;
		}

		public static WorldRegions Load(string bodyName)
		{
			string path = PathFor(bodyName);
			return System.IO.File.Exists(path) ? WorldRegions.FromBytes(System.IO.File.ReadAllBytes(path)) : null;
		}
	}
}
