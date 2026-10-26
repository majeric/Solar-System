namespace Layout
{
	/// Shapes a body's rivers and railways into curves and finds their crossings (Assets/Generated/Layout, out of git)
	public static class WorldCorridorsBaker
	{
		public static string PathFor(string body) => $"{WorldHeightsBaker.Folder}/{body} Corridors.bytes";

		/// Shape and save; returns a line for the log
		public static string ShapeAndSave(string bodyName, CorridorSettings settings)
		{
			System.Diagnostics.Stopwatch timer = System.Diagnostics.Stopwatch.StartNew();
			WorldCells cells = WorldCellsBaker.Load(bodyName);
			WorldRivers rivers = WorldRiversBaker.Load(bodyName);
			WorldSettlements settlements = WorldSettlementsBaker.Load(bodyName);
			if (cells == null || rivers == null || settlements == null)
			{
				return "Make every layer up to the railways first";
			}
			WorldCorridors corridors = WorldCorridors.Shape(cells, rivers, WorldRoutesBaker.Load(bodyName), settlements, settings);
			System.IO.File.WriteAllBytes(PathFor(bodyName), corridors.ToBytes());
			return $"{bodyName}: {Summary(corridors)}; shaped in {timer.ElapsedMilliseconds} ms";
		}

		/// The curves and crossings, for reading
		public static string Summary(WorldCorridors corridors)
		{
			int rivers = 0;
			int railways = 0;
			int tight = 0;
			foreach (Corridor corridor in corridors.Corridors)
			{
				if (corridor.kind == ClaimKind.River)
				{
					rivers++;
					continue;
				}
				railways++;
				float allowed = corridor.kind == ClaimKind.MainLine ? corridors.Settings.MainRadius : corridors.Settings.BranchRadius;
				tight += WorldCorridors.TightestCurve(corridor.points) < allowed * 0.99f ? 1 : 0;
			}
			int[] counts = corridors.Counts();
			string held = tight > 0 ? $"; {tight} stretches keep a curve tighter than their kind allows, held near their path" : "; every railway's curves within its kind's radius";
			return $"{rivers} river courses and {railways} railway stretches shaped; {counts[0]} bridges, {counts[1]} grade crossings, {counts[2]} confluences, {counts[3]} junctions{held}";
		}

		public static WorldCorridors Load(string bodyName)
		{
			string path = PathFor(bodyName);
			return System.IO.File.Exists(path) ? WorldCorridors.FromBytes(System.IO.File.ReadAllBytes(path)) : null;
		}
	}
}
