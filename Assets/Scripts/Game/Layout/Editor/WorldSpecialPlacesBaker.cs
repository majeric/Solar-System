using UnityEngine;

namespace Layout
{
	/// Finds a body's special places and saves them with a map (Assets/Generated/Layout, out of git)
	public static class WorldSpecialPlacesBaker
	{
		public static string PathFor(string body) => $"{WorldHeightsBaker.Folder}/{body} Special Places.bytes";

		public static string MapPathFor(string body) => $"{WorldHeightsBaker.Folder}/{body} Special Places Map.png";

		/// Find, save and map; returns a line for the log
		public static string FindAndSave(string bodyName, SpecialPlaceSettings settings)
		{
			System.Diagnostics.Stopwatch timer = System.Diagnostics.Stopwatch.StartNew();
			WorldCells cells = WorldCellsBaker.Load(bodyName);
			WorldShore shore = WorldShoreBaker.Load(bodyName);
			WorldRivers rivers = WorldRiversBaker.Load(bodyName);
			WorldRegions regions = WorldRegionsBaker.Load(bodyName);
			WorldSettlements settlements = WorldSettlementsBaker.Load(bodyName);
			WorldRoutes routes = WorldRoutesBaker.Load(bodyName);
			WorldLandUse landUse = WorldLandUseBaker.Load(bodyName);
			WorldCover cover = WorldCoverBaker.Load(bodyName);
			if (cells == null || cells.Mean == null || shore == null || rivers == null || regions == null || settlements == null || landUse == null || cover == null)
			{
				return "Make every layer up to the woods and wild first";
			}
			// The ancient sites only where their pads can stand: on dry ground, not too steep
			WorldHeights heights = WorldHeightsBaker.Load(bodyName);
			System.Func<int, bool> sound = heights != null ? c => AncientSites.Sound(heights.HeightAt, cells.Surface, cells.Seeds[c], shore.Settings.SeaLevel) : null;
			WorldSpecialPlaces special = WorldSpecialPlaces.Find(cells, shore, rivers, regions, settlements, routes, landUse, cover, settings, sound);
			System.IO.File.WriteAllBytes(PathFor(bodyName), special.ToBytes());
			long found = timer.ElapsedMilliseconds;
			Texture2D map = LayoutPictures.SpecialPlacesMap(heights, cells, shore, landUse, cover, special, 4096);
			System.IO.File.WriteAllBytes(MapPathFor(bodyName), map.EncodeToPNG());
			Object.DestroyImmediate(map);
			return $"{bodyName}: {Summary(special)}; found in {found} ms, mapped in {timer.ElapsedMilliseconds - found} ms";
		}

		/// The places of each kind, for reading
		public static string Summary(WorldSpecialPlaces special)
		{
			int[] counts = special.Counts();
			System.Text.StringBuilder parts = new System.Text.StringBuilder();
			foreach (SpecialKind kind in System.Enum.GetValues(typeof(SpecialKind)))
			{
				if (counts[(int)kind] > 0)
				{
					parts.Append(parts.Length > 0 ? ", " : "").Append($"{counts[(int)kind]} {kind}");
				}
			}
			return $"{special.Places.Length} special places: {parts}";
		}

		public static WorldSpecialPlaces Load(string bodyName)
		{
			string path = PathFor(bodyName);
			return System.IO.File.Exists(path) ? WorldSpecialPlaces.FromBytes(System.IO.File.ReadAllBytes(path)) : null;
		}
	}
}
