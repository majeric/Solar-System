using UnityEngine;

namespace Layout
{
	/// Lays a body's lanes, hedges and walls along its cell edges and saves them with a map (Assets/Generated/Layout,
	/// out of git)
	public static class WorldLanesBaker
	{
		public static string PathFor(string body) => $"{WorldHeightsBaker.Folder}/{body} Lanes.bytes";

		public static string MapPathFor(string body) => $"{WorldHeightsBaker.Folder}/{body} Lanes Map.png";

		/// Lay, save and map; returns a line for the log
		public static string LayAndSave(string bodyName, LaneSettings settings)
		{
			System.Diagnostics.Stopwatch timer = System.Diagnostics.Stopwatch.StartNew();
			WorldCells cells = WorldCellsBaker.Load(bodyName);
			WorldShore shore = WorldShoreBaker.Load(bodyName);
			WorldClimate climate = WorldClimateBaker.Load(bodyName);
			WorldSettlements settlements = WorldSettlementsBaker.Load(bodyName);
			WorldLandUse landUse = WorldLandUseBaker.Load(bodyName);
			if (cells == null || cells.Mean == null || shore == null || climate == null || settlements == null || landUse == null)
			{
				return "Make every layer up to the land use first";
			}
			WorldLanes lanes = WorldLanes.Lay(cells, shore, climate, settlements, landUse, WorldCorridorsBaker.Load(bodyName), settings,
				LayoutSettingsAssets.For(bodyName).streets, ReservedSpots.For(bodyName), LayoutSettingsAssets.For(bodyName).claimRules);
			System.IO.File.WriteAllBytes(PathFor(bodyName), lanes.ToBytes());
			long laid = timer.ElapsedMilliseconds;
			Texture2D map = LayoutPictures.LanesMap(WorldHeightsBaker.Load(bodyName), cells, shore, landUse, lanes, 4096);
			System.IO.File.WriteAllBytes(MapPathFor(bodyName), map.EncodeToPNG());
			Object.DestroyImmediate(map);
			return $"{bodyName}: {Summary(lanes)}; laid in {laid} ms, mapped in {timer.ElapsedMilliseconds - laid} ms";
		}

		/// The edges and crossings, for reading
		public static string Summary(WorldLanes lanes)
		{
			int[] edges = lanes.Counts();
			int[] crossings = lanes.CrossingCounts();
			return $"{edges[(int)EdgeKind.Lane]:N0} lane edges, {edges[(int)EdgeKind.Hedge]:N0} hedges, {edges[(int)EdgeKind.Wall]:N0} walls, {edges[(int)EdgeKind.Fence]:N0} fences, " +
			       $"{edges[(int)EdgeKind.None]:N0} open edges; crossings: {crossings[0]} level, {crossings[1]} over the line, {crossings[2]} under it, {crossings[3]} fords, " +
			       $"{crossings[4]} river bridges; {lanes.MergedCount:N0} close junctions merged ({lanes.Merged.Count:N0} corners), {lanes.RefusedCount} merges refused";
		}

		public static WorldLanes Load(string bodyName)
		{
			string path = PathFor(bodyName);
			return System.IO.File.Exists(path) ? WorldLanes.FromBytes(System.IO.File.ReadAllBytes(path)) : null;
		}
	}
}
