using UnityEngine;

namespace Layout
{
	/// Works out a body's ground edits and saves them (Assets/Generated/Layout, out of git)
	public static class WorldGroundEditsBaker
	{
		public static string PathFor(string body) => $"{WorldHeightsBaker.Folder}/{body} Ground Edits.bytes";

		/// Work out and save; returns a line for the log
		public static string WorkAndSave(string bodyName, GroundEditSettings settings)
		{
			System.Diagnostics.Stopwatch timer = System.Diagnostics.Stopwatch.StartNew();
			WorldHeights heights = WorldHeightsBaker.Load(bodyName);
			WorldCorridors corridors = WorldCorridorsBaker.Load(bodyName);
			WorldRoutes routes = WorldRoutesBaker.Load(bodyName);
			WorldCells cells = WorldCellsBaker.Load(bodyName);
			WorldSettlements settlements = WorldSettlementsBaker.Load(bodyName);
			if (heights == null || corridors == null || routes == null || cells == null || settlements == null)
			{
				return "Shape the curves and crossings first";
			}
			LayoutSettings layout = LayoutSettingsAssets.For(bodyName);
			WorldLakes lakes = WorldLakesBaker.Load(bodyName);
			WorldGroundEdits Worked() => WorldGroundEdits.Work(heights, cells, settlements, corridors, routes.Settings, layout.claims, settings, WorldLanesBaker.Load(bodyName), lakes, layout.shore.SeaLevel);
			WorldGroundEdits edits = Worked();
			// (the railways' cuttings let down the lakes they go through, and the rivers then meet the lakes where they stand)
			int lowered = lakes != null ? lakes.LowerToRailways(edits.Lines, corridors.Corridors) : 0;
			if (lowered > 0)
			{
				System.IO.File.WriteAllBytes(WorldLakesBaker.PathFor(bodyName), lakes.ToBytes());
				edits = Worked();
			}
			System.IO.File.WriteAllBytes(PathFor(bodyName), edits.ToBytes());
			return $"{bodyName}: {Summary(edits, heights)}, {lowered} lakes let down to the railways through them; worked out in {timer.ElapsedMilliseconds} ms";
		}

		/// The edits, for reading
		public static string Summary(WorldGroundEdits edits, WorldHeights heights)
		{
			edits.Extremes(heights, out float deepest, out float highest, out float widestSides);
			int terraced = 0;
			float steepest = 0;
			foreach (float step in edits.Steps)
			{
				terraced += step > 0 ? 1 : 0;
				steepest = Mathf.Max(steepest, step);
			}
			int railways = 0;
			int rivers = 0;
			foreach (LineEdit line in edits.Lines)
			{
				railways += line.railway ? 1 : 0;
				rivers += line.railway ? 0 : 1;
			}
			return $"{railways} railway beds (deepest cutting {-deepest:F0} m, highest bank {highest:F0} m, sides out to {widestSides:F0} m), {rivers} river channels, " +
			       $"{edits.Pads.Length} junction pads, {terraced} of {edits.Steps.Length} settlements terraced (steps up to {steepest:F1} m, benches {edits.Settings.BenchDepth:F0} m deep)";
		}

		public static WorldGroundEdits Load(string bodyName)
		{
			string path = PathFor(bodyName);
			return System.IO.File.Exists(path) ? WorldGroundEdits.FromBytes(System.IO.File.ReadAllBytes(path)) : null;
		}
	}
}
