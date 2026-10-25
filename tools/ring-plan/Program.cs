using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace World
{
	/// Plans Fair Weather outside Unity: reads the generator's land use (regions, lakes, tram stations) and writes the
	/// ring's plan
	public static class Program
	{
		private static readonly string[] LandUses = { "Forest", "City", "Suburb", "Farmland", "Rural", "Lake", "Mountain", "Parkland" };

		public static int Main(string[] args)
		{
			string root = args.Length > 0 ? args[0] : FindRoot();
			int seed = args.Length > 1 ? int.Parse(args[1]) : RingWorldBuilder.FairWeatherSeed;
			string landUse = Path.Combine(root, "Assets/Generated/FairWeather/landuse.json");
			RingInput input = Read(File.ReadAllText(landUse));
			RingPlan plan = RingWorldBuilder.Plan(input, seed, out List<string> log);
			string output = Path.Combine(root, RingWorldBuilder.PlanFile);
			File.WriteAllText(output, PlanJson.Write(plan));
			log.AddRange(plan.timings);
			Console.WriteLine(string.Join("\n", log));
			return 0;
		}

		private static RingInput Read(string json)
		{
			using (JsonDocument doc = JsonDocument.Parse(json))
			{
				JsonElement root = doc.RootElement;
				List<RingRegion> regions = new List<RingRegion>();
				foreach (JsonElement c in root.GetProperty("cells").EnumerateArray())
				{
					List<int> neighbours = new List<int>();
					foreach (JsonElement n in c.GetProperty("neighbours").EnumerateArray())
					{
						neighbours.Add(n.GetInt32());
					}

					regions.Add(new RingRegion
					{
						id = c.GetProperty("id").GetInt32(),
						name = c.GetProperty("name").GetString(),
						landUse = LandUses[c.GetProperty("use").GetInt32()],
						siteS = c.GetProperty("siteS").GetSingle(),
						siteA = c.GetProperty("siteA").GetSingle(),
						s = c.GetProperty("s").GetSingle(),
						a = c.GetProperty("a").GetSingle(),
						neighbours = neighbours.ToArray(),
					});
				}

				List<RingLake> lakes = new List<RingLake>();
				foreach (JsonElement l in root.GetProperty("lakes").EnumerateArray())
				{
					lakes.Add(new RingLake
					{
						Name = l.GetProperty("name").GetString(),
						S = l.GetProperty("s").GetDouble(),
						A = l.GetProperty("a").GetDouble(),
						Radius = l.GetProperty("radius").GetDouble(),
						Stretch = l.GetProperty("stretch").GetDouble(),
					});
				}

				List<(string, double)> stations = new List<(string, double)>();
				foreach (JsonElement s in root.GetProperty("stations").EnumerateArray())
				{
					stations.Add((s.GetProperty("name").GetString(), s.GetProperty("s").GetDouble()));
				}

				return new RingInput { Regions = regions.ToArray(), Lakes = lakes.ToArray(), Stations = stations.ToArray() };
			}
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
