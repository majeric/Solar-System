using FairWeather;
using FairWeather.Generation;
using UnityEngine;

namespace Layout
{
	/// Plans a ring's regions, exhibits, settlements and land use and saves each where the planet's bakers do
	/// (Assets/Generated/Layout, out of git), with the same maps. The exhibits' map is the regions map drawn by span
	public static class StripPlacesBaker
	{
		public static string ExhibitsMapPathFor(string body) => $"{WorldHeightsBaker.Folder}/{body} Exhibits Map.png";

		public static string SettlementsSummary(WorldSettlements settlements)
		{
			int[] counts = settlements.Counts();
			return $"{counts[(int)SettlementKind.City]} cities, {counts[(int)SettlementKind.Town]} towns, {counts[(int)SettlementKind.Village]} villages";
		}

		/// Plan, save and map; returns a line for the log
		public static string PlanAndSave(string bodyName, LayoutSettings settings)
		{
			System.Diagnostics.Stopwatch timer = System.Diagnostics.Stopwatch.StartNew();
			WorldCells cells = WorldCellsBaker.Load(bodyName);
			WorldShore shore = WorldShoreBaker.Load(bodyName);
			if (cells == null || cells.Mean == null || shore == null)
			{
				return "Make the cells and label them first";
			}
			WorldHeights heights = WorldHeightsBaker.Load(bodyName);
			RingStrip space = ((StripGrid)heights.Grid).Space;
			Networks networks = Networks.FromJson(System.IO.File.ReadAllText(NetworkNode.JsonPath));
			StripPlaces places = StripPlaces.Plan(cells, shore, space, StripPlaces.StopsOf(space, networks), settings.regions, settings.settlements, settings.landUse);
			WorldCover cover = WorldCover.Work(cells, shore, places.Climate, places.LandUse, settings.cover);

			System.IO.File.WriteAllBytes(WorldClimateBaker.PathFor(bodyName), places.Climate.ToBytes());
			System.IO.File.WriteAllBytes(WorldRegionsBaker.PathFor(bodyName), places.Regions.ToBytes());
			System.IO.File.WriteAllBytes(WorldSettlementsBaker.PathFor(bodyName), places.Settlements.ToBytes());
			System.IO.File.WriteAllBytes(WorldLandUseBaker.PathFor(bodyName), places.LandUse.ToBytes());
			System.IO.File.WriteAllBytes(WorldCoverBaker.PathFor(bodyName), cover.ToBytes());

			Save(LayoutPictures.RegionsMap(heights, cells, shore, places.Regions, 4096), WorldRegionsBaker.MapPathFor(bodyName));
			Save(LayoutPictures.RegionsMap(heights, cells, shore, new WorldRegions(settings.regions, places.Span, new int[0]), 4096), ExhibitsMapPathFor(bodyName));
			Save(LayoutPictures.SettlementsMap(heights, cells, shore, places.Regions, places.Settlements, 4096), WorldSettlementsBaker.MapPathFor(bodyName));
			Save(LayoutPictures.LandUseMap(heights, cells, shore, places.LandUse, null, 4096), WorldLandUseBaker.MapPathFor(bodyName));
			return $"{bodyName}: {places.Stops.Length} regions, {StripExhibits.Spans.Length} exhibits, {SettlementsSummary(places.Settlements)}; {WorldLandUseBaker.Summary(places.LandUse)}; in {timer.ElapsedMilliseconds} ms";
		}

		private static void Save(Texture2D map, string path)
		{
			System.IO.File.WriteAllBytes(path, map.EncodeToPNG());
			Object.DestroyImmediate(map);
		}
	}
}
