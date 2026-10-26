using UnityEngine;

namespace Layout
{
	/// Works out what grows on a body's woods, wild and rock, and saves it with a map (Assets/Generated/Layout, out of
	/// git)
	public static class WorldCoverBaker
	{
		public static string PathFor(string body) => $"{WorldHeightsBaker.Folder}/{body} Cover.bytes";

		public static string MapPathFor(string body) => $"{WorldHeightsBaker.Folder}/{body} Cover Map.png";

		/// Work out, save and map; returns a line for the log
		public static string WorkAndSave(string bodyName, CoverSettings settings)
		{
			System.Diagnostics.Stopwatch timer = System.Diagnostics.Stopwatch.StartNew();
			WorldCells cells = WorldCellsBaker.Load(bodyName);
			WorldShore shore = WorldShoreBaker.Load(bodyName);
			WorldClimate climate = WorldClimateBaker.Load(bodyName);
			WorldLandUse landUse = WorldLandUseBaker.Load(bodyName);
			if (cells == null || cells.Mean == null || shore == null || climate == null || landUse == null)
			{
				return "Make every layer up to the land use first";
			}
			WorldCover cover = WorldCover.Work(cells, shore, climate, landUse, settings);
			System.IO.File.WriteAllBytes(PathFor(bodyName), cover.ToBytes());
			long worked = timer.ElapsedMilliseconds;
			Texture2D map = LayoutPictures.CoverMap(WorldHeightsBaker.Load(bodyName), cells, shore, landUse, cover, 4096);
			System.IO.File.WriteAllBytes(MapPathFor(bodyName), map.EncodeToPNG());
			Object.DestroyImmediate(map);
			return $"{bodyName}: {Summary(cover)}; worked out in {worked} ms, mapped in {timer.ElapsedMilliseconds - worked} ms";
		}

		/// The cells of each cover, for reading
		public static string Summary(WorldCover cover)
		{
			int[] counts = cover.Counts();
			System.Text.StringBuilder parts = new System.Text.StringBuilder();
			foreach (Cover kind in System.Enum.GetValues(typeof(Cover)))
			{
				if (kind == Cover.None || counts[(int)kind] == 0)
				{
					continue;
				}
				parts.Append(parts.Length > 0 ? ", " : "").Append($"{counts[(int)kind]:N0} {kind}");
			}
			return "cells: " + parts;
		}

		public static WorldCover Load(string bodyName)
		{
			string path = PathFor(bodyName);
			return System.IO.File.Exists(path) ? WorldCover.FromBytes(System.IO.File.ReadAllBytes(path)) : null;
		}
	}
}
