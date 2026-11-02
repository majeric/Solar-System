using UnityEngine;

namespace Layout
{
	/// Works out a body's rivers and lakes from its cells, shoreline and climate, and saves them with a map
	/// (Assets/Generated/Layout, out of git)
	public static class WorldRiversBaker
	{
		public static string PathFor(string body) => $"{WorldHeightsBaker.Folder}/{body} Rivers.bytes";

		public static string MapPathFor(string body) => $"{WorldHeightsBaker.Folder}/{body} Rivers Map.png";

		/// Work out, save and map; returns a line for the log
		public static string WorkAndSave(string bodyName, RiverSettings settings)
		{
			System.Diagnostics.Stopwatch timer = System.Diagnostics.Stopwatch.StartNew();
			WorldCells cells = WorldCellsBaker.Load(bodyName);
			WorldShore shore = WorldShoreBaker.Load(bodyName);
			WorldClimate climate = WorldClimateBaker.Load(bodyName);
			if (cells == null || cells.Mean == null || shore == null || climate == null)
			{
				return "Make the cells, label the shoreline and work out the climate first";
			}
			WorldRivers rivers = WorldRivers.Work(cells, shore, climate, settings);
			System.IO.File.WriteAllBytes(PathFor(bodyName), rivers.ToBytes());
			long worked = timer.ElapsedMilliseconds;
			Texture2D map = LayoutPictures.RiversMap(WorldHeightsBaker.Load(bodyName), cells, shore, rivers, 4096);
			System.IO.File.WriteAllBytes(MapPathFor(bodyName), map.EncodeToPNG());
			Object.DestroyImmediate(map);
			return $"{bodyName}: {rivers.Sources():N0} rivers rising, {rivers.Mouths():N0} reaching the sea, {RiverCells(rivers):N0} river cells, " +
			       $"{rivers.LakeSurface.Length:N0} lakes over {LakeCells(rivers):N0} cells; worked out in {worked} ms, mapped in {timer.ElapsedMilliseconds - worked} ms";
		}

		public static int RiverCells(WorldRivers rivers)
		{
			int count = 0;
			for (int c = 0; c < rivers.Count; c++)
			{
				count += rivers.IsRiver(c) ? 1 : 0;
			}
			return count;
		}

		public static int LakeCells(WorldRivers rivers)
		{
			int count = 0;
			foreach (int lake in rivers.Lake)
			{
				count += lake >= 0 ? 1 : 0;
			}
			return count;
		}

		public static WorldRivers Load(string bodyName)
		{
			string path = PathFor(bodyName);
			if (!System.IO.File.Exists(path))
			{
				return null;
			}
			WorldRivers rivers = WorldRivers.FromBytes(System.IO.File.ReadAllBytes(path));
			LakeCells real = WorldLakesBaker.LoadCells(bodyName);
			if (real != null)
			{
				rivers.TakeRealLakes(real);
			}
			return rivers;
		}
	}
}
