namespace Layout
{
	/// Which plants are planted where (Majeric, 2026-11-05: "Diversify the plants in the environment"): chosen, as a tended place's
	/// are, by what the spot is for and by the climate. A street has an avenue of one kind, a square a specimen, a park mixed groves
	/// and meadow, a river's edge willows and reeds, an allotment fruit trees; the kinds follow the climate band and the rainfall
	/// (decorations reflect latitude and rainfall). Trees are LaneSides' species, the smaller plants WildPlanting's, so every plant is
	/// one of the kits already drawn in batches
	public static class PlantPalette
	{
		public enum Setting
		{
			/// An avenue along a street: one kind a street
			Street,

			/// A square's specimen: a tree to stand out
			Specimen,

			/// A park's groves: a kind a grove, mixed across the park
			Grove,

			/// A river's or a lake's edge
			Riverside,

			/// An allotment's or a garden's fruit trees
			Orchard,
		}

		/// LaneSides' tree species by name
		private const byte Acacia = 0, Palm = 1, Jacaranda = 2, Cypress = 3, UmbrellaPine = 4, Oak = 5, Beech = 6, Maple = 7, Spruce = 8, Larch = 9, Birch = 10, Willow = 11;

		/// The fruit tree, after LaneSides' own species
		public const byte Fruit = 12;

		/// WildPlanting's smaller plants by name: the meadow's tuft, its first flower (seven colours follow), reeds and a shrub
		public const byte Tuft = 0, FirstFlower = 1, Reeds = 12, Shrub = 20;

		/// A tree for a setting in a climate, the pick (0 to 1) choosing among the kinds that suit it; dry ground leaves out the
		/// thirstiest, wet ground the driest
		public static byte Tree(Setting setting, HumbleAbode.ClimateBand band, float wetness, float pick)
		{
			byte[] kinds = Kinds(setting, band, wetness);
			return kinds[UnityEngine.Mathf.Min(kinds.Length - 1, (int)(pick * kinds.Length))];
		}

		private static byte[] Kinds(Setting setting, HumbleAbode.ClimateBand band, float wetness)
		{
			bool dry = wetness < 0.34f, wet = wetness > 0.67f;
			if (setting == Setting.Orchard)
			{
				return new[] { Fruit };
			}
			switch (band)
			{
				case HumbleAbode.ClimateBand.Polar:
				case HumbleAbode.ClimateBand.Boreal:
					return setting switch
					{
						Setting.Street => new[] { Birch, Larch },
						Setting.Specimen => new[] { Spruce, Larch },
						Setting.Riverside => new[] { Birch, Willow },
						_ => new[] { Spruce, Larch, Birch },
					};
				case HumbleAbode.ClimateBand.Temperate:
					return setting switch
					{
						Setting.Street => wet ? new[] { Maple, Beech, Birch } : new[] { Maple, Beech, Oak, Birch },
						Setting.Specimen => new[] { Oak, Beech, Maple },
						Setting.Riverside => new[] { Willow, Willow, Birch },
						_ => dry ? new[] { Oak, Birch, UmbrellaPine } : new[] { Oak, Beech, Maple, Birch },
					};
				case HumbleAbode.ClimateBand.Warm:
					return setting switch
					{
						Setting.Street => dry ? new[] { UmbrellaPine, Cypress, Jacaranda } : new[] { Jacaranda, UmbrellaPine, Cypress, Oak },
						Setting.Specimen => new[] { UmbrellaPine, Oak, Jacaranda },
						Setting.Riverside => dry ? new[] { Willow, Cypress } : new[] { Willow, Willow, Oak },
						_ => dry ? new[] { UmbrellaPine, Cypress, Oak, Acacia } : new[] { Oak, UmbrellaPine, Cypress, Jacaranda },
					};
				default:
					return setting switch
					{
						Setting.Street => new[] { Palm, Jacaranda },
						Setting.Specimen => new[] { Jacaranda, Acacia },
						Setting.Riverside => new[] { Palm, Willow },
						_ => dry ? new[] { Acacia, Palm } : new[] { Palm, Jacaranda, Acacia },
					};
			}
		}

		/// A meadow flower in the climate's colours (as WildPlanting's meadows flower): white, blue and yellow in the cold, yellow,
		/// white and purple in the temperate, poppies and purple in the warm, orange and pink in the tropics
		public static byte Flower(HumbleAbode.ClimateBand band, float pick)
		{
			int[] colours = band switch
			{
				HumbleAbode.ClimateBand.Polar or HumbleAbode.ClimateBand.Boreal => new[] { 1, 4, 0 },
				HumbleAbode.ClimateBand.Warm => new[] { 3, 0, 2 },
				HumbleAbode.ClimateBand.Tropical => new[] { 5, 6, 0 },
				_ => new[] { 0, 1, 2 },
			};
			return (byte)(FirstFlower + colours[UnityEngine.Mathf.Min(colours.Length - 1, (int)(pick * colours.Length))]);
		}
	}
}
