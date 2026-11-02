using UnityEngine;

namespace Layout
{
	/// Works out a body's land use and saves it with a map (Assets/Generated/Layout, out of git)
	public static class WorldLandUseBaker
	{
		public static string PathFor(string body) => $"{WorldHeightsBaker.Folder}/{body} Land Use.bytes";

		public static string MapPathFor(string body) => $"{WorldHeightsBaker.Folder}/{body} Land Use Map.png";

		/// Work out, save and map; returns a line for the log
		public static string WorkAndSave(string bodyName, LandUseSettings settings)
		{
			System.Diagnostics.Stopwatch timer = System.Diagnostics.Stopwatch.StartNew();
			WorldCells cells = WorldCellsBaker.Load(bodyName);
			WorldShore shore = WorldShoreBaker.Load(bodyName);
			WorldClimate climate = WorldClimateBaker.Load(bodyName);
			WorldRivers rivers = WorldRiversBaker.Load(bodyName);
			WorldRegions regions = WorldRegionsBaker.Load(bodyName);
			WorldSettlements settlements = WorldSettlementsBaker.Load(bodyName);
			if (cells == null || cells.Mean == null || shore == null || climate == null || rivers == null || regions == null || settlements == null)
			{
				return "Make every layer up to the settlements first";
			}
			WorldLandUse landUse = WorldLandUse.Work(cells, shore, climate, rivers, regions, settlements, settings, WorldRoutesBaker.Load(bodyName));
			System.IO.File.WriteAllBytes(PathFor(bodyName), landUse.ToBytes());
			long worked = timer.ElapsedMilliseconds;
			Texture2D map = LayoutPictures.LandUseMap(WorldHeightsBaker.Load(bodyName), cells, shore, landUse, WorldRoutesBaker.Load(bodyName), 4096);
			System.IO.File.WriteAllBytes(MapPathFor(bodyName), map.EncodeToPNG());
			Object.DestroyImmediate(map);
			return $"{bodyName}: {Summary(landUse)}; worked out in {worked} ms, mapped in {timer.ElapsedMilliseconds - worked} ms";
		}

		/// The land cells of each use, for reading
		public static string Summary(WorldLandUse landUse)
		{
			int[] counts = landUse.Counts();
			System.Text.StringBuilder parts = new System.Text.StringBuilder();
			foreach (LandUse use in System.Enum.GetValues(typeof(LandUse)))
			{
				if (use == LandUse.Sea || counts[(int)use] == 0)
				{
					continue;
				}
				parts.Append(parts.Length > 0 ? ", " : "").Append($"{counts[(int)use]:N0} {use}");
			}
			return "cells: " + parts;
		}

		public static WorldLandUse Load(string bodyName)
		{
			string path = PathFor(bodyName);
			return System.IO.File.Exists(path) ? WorldLandUse.FromBytes(System.IO.File.ReadAllBytes(path)) : null;
		}
	}
}
