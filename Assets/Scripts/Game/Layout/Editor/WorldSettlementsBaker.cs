using UnityEngine;

namespace Layout
{
	/// Places a body's settlements and saves them with a map (Assets/Generated/Layout, out of git). The planet's
	/// capital stands round the site the settings name (the space elevator's), found in the planet's own sites
	public static class WorldSettlementsBaker
	{
		public static string PathFor(string body) => $"{WorldHeightsBaker.Folder}/{body} Settlements.bytes";

		public static string MapPathFor(string body) => $"{WorldHeightsBaker.Folder}/{body} Settlements Map.png";

		/// The direction of the capital's site, or zero to site the capital like any city
		public static Vector3 CapitalDirection(string bodyName, SettlementSettings settings)
		{
			// (a body with no shape, the ring, has no sites: its capital is sited as any city, and its ground edits bake)
			BodyPlaceholder placeholder = WorldHeightsBaker.Find(bodyName).GetComponentInChildren<BodyPlaceholder>(true);
			if (string.IsNullOrEmpty(settings.CapitalSite) || !placeholder || !placeholder.bodySettings || !placeholder.bodySettings.shape)
			{
				return Vector3.zero;
			}
			CelestialBodyShape shape = WorldHeightsBaker.ShapeOf(WorldHeightsBaker.Find(bodyName));
			if (!string.IsNullOrEmpty(settings.CapitalSite) && shape.sites && shape.sites.TryGet(settings.CapitalSite, out PlanetSite site))
			{
				return site.direction;
			}
			return Vector3.zero;
		}

		/// Place, save and map; returns a line for the log
		public static string PlaceAndSave(string bodyName, SettlementSettings settings)
		{
			System.Diagnostics.Stopwatch timer = System.Diagnostics.Stopwatch.StartNew();
			WorldCells cells = WorldCellsBaker.Load(bodyName);
			WorldShore shore = WorldShoreBaker.Load(bodyName);
			WorldClimate climate = WorldClimateBaker.Load(bodyName);
			WorldRivers rivers = WorldRiversBaker.Load(bodyName);
			WorldRegions regions = WorldRegionsBaker.Load(bodyName);
			if (cells == null || cells.Mean == null || shore == null || climate == null || rivers == null || regions == null)
			{
				return "Make the cells, shoreline, climate, rivers and regions first";
			}
			WorldSettlements settlements = WorldSettlements.Place(cells, shore, climate, rivers, regions, settings, CapitalDirection(bodyName, settings));
			System.IO.File.WriteAllBytes(PathFor(bodyName), settlements.ToBytes());
			long placed = timer.ElapsedMilliseconds;
			Texture2D map = LayoutPictures.SettlementsMap(WorldHeightsBaker.Load(bodyName), cells, shore, regions, settlements, 4096);
			System.IO.File.WriteAllBytes(MapPathFor(bodyName), map.EncodeToPNG());
			Object.DestroyImmediate(map);
			return $"{bodyName}: {Summary(settlements)}; placed in {placed} ms, mapped in {timer.ElapsedMilliseconds - placed} ms";
		}

		/// The counts and the land they fill, for reading
		public static string Summary(WorldSettlements settlements)
		{
			int[] counts = settlements.Counts();
			int settled = 0;
			foreach (Settlement place in settlements.Places)
			{
				settled += place.cells.Length;
			}
			return $"{counts[0]} capital, {counts[1]} cities, {counts[2]} towns, {counts[3]} villages and {counts[4]} research stations, filling {settled:N0} cells";
		}

		public static WorldSettlements Load(string bodyName)
		{
			string path = PathFor(bodyName);
			return System.IO.File.Exists(path) ? WorldSettlements.FromBytes(System.IO.File.ReadAllBytes(path)) : null;
		}
	}
}
