using System;
using System.IO;

namespace World
{
	/// Plans Humble Abode outside Unity: reads the ground field the editor baked, writes the plan and its raster
	public static class Program
	{
		public static int Main(string[] args)
		{
			string root = args.Length > 0 ? args[0] : FindRoot();
			int seed = args.Length > 1 ? int.Parse(args[1]) : WorldBuilder.HumbleAbodeSeed;
			string ground = Path.Combine(root, "Assets/Resources/World/HumbleAbodeGround.bytes");
			Console.WriteLine(WorldBuilder.PlanFiles(ground, Path.Combine(root, WorldBuilder.PlanFile),
				Path.Combine(root, WorldBuilder.RasterFile), seed));
			return 0;
		}

		private static string FindRoot()
		{
			string dir = Directory.GetCurrentDirectory();
			while (dir != null && !Directory.Exists(Path.Combine(dir, "Assets")))
			{
				dir = Path.GetDirectoryName(dir);
			}

			return dir ?? ".";
		}
	}
}
