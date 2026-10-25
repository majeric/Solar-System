using System.Collections.Generic;

namespace World
{
	/// Layer 2: Humble Abode's six provinces, reused as they are (their territory from the old land-use regions, baked
	/// into the ground field). A province is a culture: its architecture, its names, its farming habits; not its biome.
	/// Dry samples the old regions left without a province take their nearest neighbour's.
	public static class ProvinceBuilder
	{
		/// The building tradition each province carries through the solarpunk house style (docs/world-builder.html)
		private static readonly Dictionary<string, string> Lineages = new Dictionary<string, string>
		{
			{ "Dryfield", "Mediterranean and North African courtyard houses, wind-catchers, earth vaults" },
			{ "Saltmere", "Dutch canal houses, Venetian lagoon towns, stilt houses" },
			{ "Thwaite", "Balinese terraces, Toraja saddle roofs, bamboo building" },
			{ "Carrowmoor", "Alpine villages, Norwegian turf roofs, Italian hill towns" },
			{ "Appleforth", "the Garden City movement, Japanese timber houses with engawa" },
			{ "Wintermarch", "Nordic and Sami building, polar research stations, turf domes" },
		};

		public static void Build(PlanContext ctx)
		{
			GroundField g = ctx.Ground;
			int w = g.Width, h = g.Height, n = g.Count;
			int[] province = new int[n];
			Queue<int> queue = new Queue<int>();
			for (int k = 0; k < n; k++)
			{
				bool sea = ctx.Water[k] == 1;
				province[k] = sea || g.Province[k] == 255 ? -1 : g.Province[k];
				if (province[k] >= 0)
				{
					queue.Enqueue(k);
				}
			}

			// Spread into dry ground with none, so every bit of land belongs somewhere
			while (queue.Count > 0)
			{
				int c = queue.Dequeue();
				for (int d = 0; d < 4; d++)
				{
					int m = WaterBuilder.Neighbour(c, d, w, h);
					if (m >= 0 && province[m] < 0 && ctx.Water[m] != 1)
					{
						province[m] = province[c];
						queue.Enqueue(m);
					}
				}
			}

			ctx.ProvinceOf = province;
			PlanProvince[] provinces = new PlanProvince[g.Provinces.Length];
			for (int p = 0; p < provinces.Length; p++)
			{
				string name = g.Provinces[p];
				provinces[p] = new PlanProvince
				{
					id = p,
					name = name,
					lineage = Lineages.TryGetValue(name, out string l) ? l : "",
					naming = PlaceNames.StyleOf(name),
				};
			}

			for (int k = 0; k < n; k++)
			{
				if (province[k] >= 0)
				{
					provinces[province[k]].area += (float)(g.AreaOf(k / w) / 1e6);
				}
			}

			ctx.Plan.provinces = provinces;
			List<string> parts = new List<string>();
			foreach (PlanProvince p in provinces)
			{
				parts.Add($"{p.name} {p.area:F1} km²");
			}

			ctx.Log.Add("Provinces: " + string.Join(", ", parts));
		}
	}
}
