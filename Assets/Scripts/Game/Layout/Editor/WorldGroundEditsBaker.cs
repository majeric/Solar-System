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
			if (heights == null || corridors == null || routes == null)
			{
				return "Shape the curves and crossings first";
			}
			LayoutSettings layout = LayoutSettingsAssets.For(bodyName);
			WorldGroundEdits edits = WorldGroundEdits.Work(heights, corridors, routes.Settings, layout.claims, settings);
			System.IO.File.WriteAllBytes(PathFor(bodyName), edits.ToBytes());
			return $"{bodyName}: {Summary(edits, heights)}; worked out in {timer.ElapsedMilliseconds} ms";
		}

		/// The edits, for reading
		public static string Summary(WorldGroundEdits edits, WorldHeights heights)
		{
			edits.Extremes(heights, out float deepest, out float highest, out float widestSides);
			int railways = 0;
			int rivers = 0;
			foreach (LineEdit line in edits.Lines)
			{
				railways += line.railway ? 1 : 0;
				rivers += line.railway ? 0 : 1;
			}
			return $"{railways} railway beds (deepest cutting {-deepest:F0} m, highest bank {highest:F0} m, sides out to {widestSides:F0} m), {rivers} river channels, " +
			       $"{edits.Pads.Length} junction pads, settlements terraced in {edits.Settings.TerraceStep:F0} m benches";
		}

		public static WorldGroundEdits Load(string bodyName)
		{
			string path = PathFor(bodyName);
			return System.IO.File.Exists(path) ? WorldGroundEdits.FromBytes(System.IO.File.ReadAllBytes(path)) : null;
		}
	}
}
