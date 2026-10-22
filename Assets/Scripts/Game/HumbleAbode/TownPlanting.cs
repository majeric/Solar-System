namespace HumbleAbode
{
	/// What a settlement plants, as the code-built species the wild already uses rather than the bought models
	/// (Majeric, 2026-10-22: "I want procedurally generated content. I want to remove more static models"). The names
	/// are the prototypes WildTreeGraphs and BushGraphs bake into the same instance library (WildTree_&lt;species&gt;_1
	/// and _2, WildBush_&lt;style&gt;_1 and _2), so nothing about the streaming or the scatter changes: only which
	/// prototype a spot asks for.
	///
	/// Each list is short and of a kind, because that is itself something that makes a street read as planned: an
	/// avenue is one species, a garden two or three. The caller already picks one name per hedge and per bed and keeps
	/// it, so a clipped row stays one plant.
	///
	/// What has not moved, and why: the ground tufts (hundreds of them per cell, so the swap has to be measured
	/// against the budget first), the crops (a procedural crop row is a job of its own), and the animals and the
	/// astronaut, which are characters.
	public static class TownPlanting
	{
		/// The two baked seeds of a code-built tree species, as TreePrototypeBaker names them
		private static string[] Tree(string species) => new[] { $"WildTree_{species}_1", $"WildTree_{species}_2" };

		/// The two baked seeds of a code-built bush style, as BushPrototypeBaker names them
		private static string[] Bush(string style) => new[] { $"WildBush_{style}_1", $"WildBush_{style}_2" };

		private static string[] Join(params string[][] lists)
		{
			int n = 0;
			foreach (string[] list in lists)
			{
				n += list.Length;
			}
			string[] all = new string[n];
			int k = 0;
			foreach (string[] list in lists)
			{
				foreach (string name in list)
				{
					all[k++] = name;
				}
			}

			return all;
		}

		/// A garden's or an avenue's trees (4 to 8 m), by the band the settlement stands in: the species of the region
		/// round it, so a town looks like it grew where it is
		public static string[] GardenTrees(ClimateBand band) => band switch
		{
			ClimateBand.Tropical => Join(Tree("Kapok"), Tree("Acacia")),
			ClimateBand.Warm => Join(Tree("Olive"), Tree("ItalianCypress")),
			ClimateBand.Boreal or ClimateBand.Polar => Join(Tree("BlueSpruce"), Tree("Larch")),
			_ => Join(Tree("Maple"), Tree("CopperBeech")),
		};

		/// The smaller trees on a terrace rim or a roof (2.5 to 4.5 m)
		public static string[] SmallTrees(ClimateBand band) => band switch
		{
			ClimateBand.Tropical => Join(Tree("Acacia"), Bush("TropicalUnderstorey")),
			ClimateBand.Warm => Join(Tree("Olive"), Bush("Hawthorn")),
			ClimateBand.Boreal or ClimateBand.Polar => Join(Tree("Krummholz"), Bush("Juniper")),
			_ => Join(Tree("AutumnMaple"), Bush("Hazel")),
		};

		/// The clipped shrubs of a hedge, a bed or a roof tray (0.8 to 1.8 m). A hedge in a village is cut, so these are
		/// the ones that take cutting: no brambles or gorse inside a settlement.
		public static string[] Shrubs(ClimateBand band) => band switch
		{
			ClimateBand.Tropical => Join(Bush("TropicalUnderstorey"), Bush("BroadleafShrub")),
			ClimateBand.Warm => Join(Bush("Lavender"), Bush("Juniper"), Bush("BroadleafShrub")),
			ClimateBand.Boreal or ClimateBand.Polar => Join(Bush("Juniper"), Bush("ArcticWillow")),
			_ => Join(Bush("Hazel"), Bush("Holly"), Bush("Hawthorn")),
		};

		/// The ground tufts, still the bought models: there are hundreds per cell, and td-ha-tufts says to measure the
		/// swap against the budget before making it
		public static string[] Tufts => new[] { "Plant_1", "Plant_3", "Plant_4", "Plant_5" };
	}
}
