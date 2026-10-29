using UnityEngine;

namespace Layout
{
	/// Finds a body's lakes and ponds on its height grid and saves them (Assets/Generated/Layout, out of git)
	public static class WorldLakesBaker
	{
		public static string PathFor(string body) => $"{WorldHeightsBaker.Folder}/{body} Lakes.bytes";

		/// Find and save; returns a line for the log
		public static string WorkAndSave(string bodyName, LakeSettings settings, RiverSettings rivers)
		{
			System.Diagnostics.Stopwatch timer = System.Diagnostics.Stopwatch.StartNew();
			WorldHeights heights = WorldHeightsBaker.Load(bodyName);
			WorldShore shore = WorldShoreBaker.Load(bodyName);
			WorldCells cells = WorldCellsBaker.Load(bodyName);
			WorldClimate climate = WorldClimateBaker.Load(bodyName);
			if (heights == null || shore == null || cells == null || climate == null)
			{
				return "Bake the heights, make the cells, label the shoreline and work out the climate first";
			}
			WorldLakes lakes = WorldLakes.Work(heights, shore.Settings.SeaLevel, settings, cells, climate, rivers);
			System.IO.File.WriteAllBytes(PathFor(bodyName), lakes.ToBytes());
			return $"{bodyName}: {Summary(lakes, heights)}; found in {timer.ElapsedMilliseconds} ms";
		}

		public static string Summary(WorldLakes lakes, WorldHeights heights)
		{
			int corners = 0;
			float deepest = 0;
			foreach (Lake lake in lakes.Lakes)
			{
				corners += lake.corners.Length;
				deepest = Mathf.Max(deepest, lake.depth);
			}
			// Each corner stands for about the planet's area over the corners
			float radius = heights.Grid.Place(0, 0).magnitude;
			float hectares = corners * (4 * Mathf.PI * radius * radius / heights.Metres.Length) / 10000;
			float length = 0;
			foreach (RiverCourse course in lakes.Rivers)
			{
				for (int i = 0; i + 1 < course.points.Length; i++)
				{
					length += Vector3.Distance(course.points[i], course.points[i + 1]);
				}
			}
			return $"{lakes.Lakes.Length:N0} lakes and ponds ({lakes.Deeper(3):N0} deeper than 3 m), {hectares:N0} ha of water, the deepest {deepest:F1} m; " +
			       $"{lakes.Rivers.Length:N0} river courses traced on the grid, {length / 1000:N0} km";
		}

		public static WorldLakes Load(string bodyName)
		{
			string path = PathFor(bodyName);
			return System.IO.File.Exists(path) ? WorldLakes.FromBytes(System.IO.File.ReadAllBytes(path)) : null;
		}
	}
}
