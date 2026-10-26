using UnityEngine;

namespace Layout
{
	/// Routes a body's railways and saves them with a map (Assets/Generated/Layout, out of git)
	public static class WorldRoutesBaker
	{
		public static string PathFor(string body) => $"{WorldHeightsBaker.Folder}/{body} Routes.bytes";

		public static string MapPathFor(string body) => $"{WorldHeightsBaker.Folder}/{body} Routes Map.png";

		/// Route, save and map; returns a line for the log
		public static string RouteAndSave(string bodyName, RouteSettings settings)
		{
			System.Diagnostics.Stopwatch timer = System.Diagnostics.Stopwatch.StartNew();
			WorldCells cells = WorldCellsBaker.Load(bodyName);
			WorldShore shore = WorldShoreBaker.Load(bodyName);
			WorldRivers rivers = WorldRiversBaker.Load(bodyName);
			WorldRegions regions = WorldRegionsBaker.Load(bodyName);
			WorldSettlements settlements = WorldSettlementsBaker.Load(bodyName);
			if (cells == null || cells.Mean == null || shore == null || rivers == null || regions == null || settlements == null)
			{
				return "Make every layer up to the settlements first";
			}
			WorldRoutes routes = WorldRoutes.Plan(cells, shore, rivers, settlements, settings);
			System.IO.File.WriteAllBytes(PathFor(bodyName), routes.ToBytes());
			long routed = timer.ElapsedMilliseconds;
			Texture2D map = LayoutPictures.RoutesMap(WorldHeightsBaker.Load(bodyName), cells, shore, regions, settlements, routes, 4096);
			System.IO.File.WriteAllBytes(MapPathFor(bodyName), map.EncodeToPNG());
			Object.DestroyImmediate(map);
			return $"{bodyName}: {Summary(routes, cells)}; routed in {routed} ms, mapped in {timer.ElapsedMilliseconds - routed} ms";
		}

		/// The lines and how they are carried, for reading
		public static string Summary(WorldRoutes routes, WorldCells cells)
		{
			int main = 0;
			foreach (Route route in routes.Routes)
			{
				main += route.main ? 1 : 0;
			}
			float[] lengths = routes.Lengths(cells);
			float total = 0;
			foreach (float length in lengths)
			{
				total += length;
			}
			string[] names = { "plain", "cuttings", "embankments", "viaducts", "tunnels", "bridges", "undersea" };
			System.Text.StringBuilder parts = new System.Text.StringBuilder();
			for (int i = 0; i < names.Length; i++)
			{
				if (lengths[i] > 0)
				{
					parts.Append(parts.Length > 0 ? ", " : "").Append($"{lengths[i] / 1000:F1} km {names[i]}");
				}
			}
			int steep = 0;
			foreach (Route route in routes.Routes)
			{
				steep += route.grade > (route.main ? routes.Settings.MainGrade : routes.Settings.BranchGrade) + 1e-4f ? 1 : 0;
			}
			string rack = steep > 0 ? $"; {steep} lines climb steeper than their grade (their ends too far apart in height: rack sections)" : "";
			return $"{main} main lines and {routes.Routes.Length - main} branches, {total / 1000:F1} km of railway: {parts}{rack}";
		}

		public static WorldRoutes Load(string bodyName)
		{
			string path = PathFor(bodyName);
			return System.IO.File.Exists(path) ? WorldRoutes.FromBytes(System.IO.File.ReadAllBytes(path)) : null;
		}
	}
}
