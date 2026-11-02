using UnityEngine;

namespace Layout
{
	/// Finds a body's lakes and ponds on its height grid and saves them (Assets/Generated/Layout, out of git)
	public static class WorldLakesBaker
	{
		/// Lakes a railway can't clear, let down by name before anything plans, so nothing feeds back into the rail levels
		/// (Majeric, 2026-11-02). Each by its number and natural surface, as a check, and the level it falls to. Both of these
		/// fall below their beds, so they dry out. A new height map renumbers the lakes: then look at these again
		private static readonly (string body, int lake, float surface, float level)[] LetDown =
		{
			("Humble Abode", 428, 251.64f, 238), ("Humble Abode", 121, 91.06f, 79.4f),
		};

		public static string PathFor(string body) => $"{WorldHeightsBaker.Folder}/{body} Lakes.bytes";

		public static string CellsPathFor(string body) => $"{WorldHeightsBaker.Folder}/{body} Lake Cells.bytes";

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
			foreach ((string body, int lake, float surface, float level) in LetDown)
			{
				if (body != bodyName)
				{
					continue;
				}
				if (lake >= lakes.Lakes.Length || Mathf.Abs(lakes.Lakes[lake].surface - surface) > 0.5f)
				{
					Debug.LogWarning($"Lake {lake} isn't the lake to let down (surface {surface}): the lakes have changed, so it's left as it is");
					continue;
				}
				lakes.LetDown(lake, level);
			}
			System.IO.File.WriteAllBytes(PathFor(bodyName), lakes.ToBytes());
			System.IO.File.WriteAllBytes(CellsPathFor(bodyName), LakeCells.Over(lakes, cells).ToBytes());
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

		public static LakeCells LoadCells(string bodyName)
		{
			string path = CellsPathFor(bodyName);
			return System.IO.File.Exists(path) ? LakeCells.FromBytes(System.IO.File.ReadAllBytes(path)) : null;
		}

		public static WorldLakes Load(string bodyName)
		{
			string path = PathFor(bodyName);
			return System.IO.File.Exists(path) ? WorldLakes.FromBytes(System.IO.File.ReadAllBytes(path)) : null;
		}
	}
}
