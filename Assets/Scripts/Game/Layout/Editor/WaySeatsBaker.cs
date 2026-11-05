namespace Layout
{
	/// Works out the ground a body's ways sit on from its cell plans and saves it (Assets/Generated/Layout, out of git)
	public static class WaySeatsBaker
	{
		public static string PathFor(string body) => $"{WorldHeightsBaker.Folder}/{body} Way Seats.bytes";

		/// Work out and save; returns a line for the log
		public static string WorkAndSave(string bodyName)
		{
			System.Diagnostics.Stopwatch timer = System.Diagnostics.Stopwatch.StartNew();
			WorldHeights heights = WorldHeightsBaker.Load(bodyName);
			if (heights == null || !System.IO.File.Exists(CellPackBaker.PathFor(bodyName)))
			{
				return "Cut the cell plans first";
			}
			using CellPack.Reader reader = new CellPack.Reader(CellPackBaker.PathFor(bodyName), LayoutSurfaces.For(bodyName));
			WaySeats seats = WaySeats.Work(reader, heights);
			System.IO.File.WriteAllBytes(PathFor(bodyName), seats.ToBytes());
			return $"{bodyName}: {seats.Seats.Length:N0} way seats, {seats.Filled} bridges' spans the ways had been filling opened, worked out in {timer.ElapsedMilliseconds} ms";
		}

		public static WaySeats Load(string bodyName)
		{
			string path = PathFor(bodyName);
			return System.IO.File.Exists(path) ? WaySeats.FromBytes(System.IO.File.ReadAllBytes(path)) : null;
		}
	}
}
