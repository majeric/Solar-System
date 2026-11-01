using UnityEngine;

namespace Layout
{
	/// Makes a body's cells from its settings, measures the ground under each from the baked heights, and saves them
	/// beside the heights (Assets/Generated/Layout, out of git: remade from the World Layout window)
	public static class WorldCellsBaker
	{
		public static string PathFor(string body) => $"{WorldHeightsBaker.Folder}/{body} Cells.bytes";

		public static string MapPathFor(string body) => $"{WorldHeightsBaker.Folder}/{body} Cells Map.png";

		/// The sea's height (m) as the game draws it now (CelestialBodyGenerator's ocean radius: between the lowest
		/// ground and the radius by the shading's ocean level), until the shoreline layer sets its own
		public static float SeaLevelNow(string bodyName)
		{
			CelestialBody body = WorldHeightsBaker.Find(bodyName);
			BodyPlaceholder placeholder = body.GetComponentInChildren<BodyPlaceholder>(true);
			WorldHeights heights = WorldHeightsBaker.Load(bodyName);
			if (heights.Grid is StripGrid strip)
			{
				return strip.Space.WaterLevel;
			}
			float low = float.PositiveInfinity;
			foreach (float m in heights.Metres)
			{
				low = Mathf.Min(low, m);
			}
			float level = placeholder && placeholder.bodySettings && placeholder.bodySettings.shading ? placeholder.bodySettings.shading.oceanLevel : 0;
			return Mathf.Lerp(low, 0, level);
		}

		public static WorldCells Make(string bodyName, CellSettings settings)
		{
			WorldHeights heights = WorldHeightsBaker.Load(bodyName);
			WorldCells cells = heights.Grid is StripGrid strip ? StripVoronoi.Make(strip.Space, settings) : SphereVoronoi.Make(((SphereGrid)heights.Grid).Radius, settings);
			cells.MeasureGround(heights);
			return cells;
		}

		/// Make and save; returns a line for the log
		public static string MakeAndSave(string bodyName, CellSettings settings)
		{
			System.Diagnostics.Stopwatch timer = System.Diagnostics.Stopwatch.StartNew();
			WorldCells cells = Make(bodyName, settings);
			string path = PathFor(bodyName);
			System.IO.File.WriteAllBytes(path, cells.ToBytes());
			long made = timer.ElapsedMilliseconds;
			WorldHeights heights = WorldHeightsBaker.Load(bodyName);
			Texture2D map = LayoutPictures.CellsMap(heights, cells, SeaLevelNow(bodyName), 4096);
			System.IO.File.WriteAllBytes(MapPathFor(bodyName), map.EncodeToPNG());
			Object.DestroyImmediate(map);
			float smallest = float.PositiveInfinity;
			float largest = 0;
			double total = 0;
			// A ring's two caps are walls, not ground
			int floor = heights.Grid is StripGrid ? cells.Count - 2 : cells.Count;
			for (int c = 0; c < floor; c++)
			{
				float area = cells.Area[c];
				smallest = Mathf.Min(smallest, area);
				largest = Mathf.Max(largest, area);
				total += area;
			}
			return $"{bodyName}: {cells.Count:N0} cells of {settings.Size:F0} m, {total / floor / 10000:F2} ha on average " +
			       $"({smallest / 10000:F2} to {largest / 10000:F2} ha), {cells.Corners.Length:N0} corners, made in {made} ms, mapped in {timer.ElapsedMilliseconds - made} ms";
		}

		public static WorldCells Load(string bodyName)
		{
			string path = PathFor(bodyName);
			if (!System.IO.File.Exists(path))
			{
				return null;
			}
			WorldCells cells = WorldCells.FromBytes(System.IO.File.ReadAllBytes(path));
			cells.Surface = LayoutSurfaces.For(bodyName);
			return cells;
		}
	}
}
