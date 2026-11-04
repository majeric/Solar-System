using System.Collections.Generic;
using UnityEngine;

namespace Layout
{
	/// The meadows (Majeric, 2026-11-04: "more meadows with minimalist plants"): every cell whose cover is Meadow, the farms' outer half
	/// given back to grass (LandUse.Meadow) and the wild's own wet temperate meadows alike, planted as the game reads the cell. Sparse
	/// and kept, as the Landscape scene's Meadow is (LandscapeGraphs.Meadow, its Tuft and Flower kits reused): grass tufts scattered
	/// over mown-looking ground, and the flowers gathered in a few drifts, each one colour, their colours by the climate. Each plant is
	/// a CellFeature (MeadowPlant: species 0 a tuft, else 1 + its flower colour), drawn as the crops are and faded out at 120 m
	public static class Meadows
	{
		/// The tufts' spacing and the share of their places kept, and the drifts' flowers' (m): about one tuft to 25 m2, and a drift
		/// about one flower to 3 m2
		private const float TuftSpacing = 3, TuftShare = 0.35f, DriftSpacing = 1.4f, DriftShare = 0.5f;

		/// How many drifts a cell has at the least and the most, and their radius (m)
		private const int FewestDrifts = 2, MostDrifts = 5;
		private const float DriftLow = 6, DriftHigh = 13;

		/// The most plants a cell holds
		private const int MostPlants = 3000;

		/// The plants' graphs and sizes (m), as the Landscape's Meadow places them
		public const string TuftGraph = "Landscape/Graphs/Tuft", FlowerGraph = "Landscape/Graphs/Flower";
		private const float TuftLow = 0.45f, TuftHigh = 0.8f, FlowerLow = 0.6f, FlowerHigh = 0.9f;

		/// The tufts' green, the Landscape's grass
		public static readonly Color Grass = new Color(0.46f, 0.64f, 0.28f);

		/// The flowers' colours: the Landscape's yellow, white and purple first
		private static readonly Color[] Colours =
		{
			new Color(0.95f, 0.82f, 0.25f), new Color(0.95f, 0.95f, 0.92f), new Color(0.64f, 0.44f, 0.80f), new Color(0.86f, 0.26f, 0.22f),
			new Color(0.62f, 0.74f, 0.95f), new Color(0.96f, 0.58f, 0.18f), new Color(0.94f, 0.55f, 0.72f),
		};

		/// Which colours each climate's meadows flower in: white, blue and yellow in the cold, the Landscape's in the temperate, poppies
		/// in the warm, orange and pink in the tropics
		private static int[] Palette(HumbleAbode.ClimateBand band) => band switch
		{
			HumbleAbode.ClimateBand.Polar or HumbleAbode.ClimateBand.Boreal => new[] { 1, 4, 0 },
			HumbleAbode.ClimateBand.Warm => new[] { 3, 0, 2 },
			HumbleAbode.ClimateBand.Tropical => new[] { 5, 6, 0 },
			_ => new[] { 0, 1, 2 },
		};

		/// A plant's colour by its species
		public static Color ColourOf(int species) => species == 0 ? Grass : Colours[(species - 1) % Colours.Length];

		private const int Salt = 500;

		private static float Hash(int cell, int salt, int index = 0) => WoodStands.Hash(cell, Salt + salt, index);

		/// Plants a meadow cell's tufts and drifts as features, clear of every claim that keeps plants off; nothing for any other cell
		public static void Gather(CellPlan plan)
		{
			if (plan.cover != Cover.Meadow)
			{
				return;
			}
			ClaimRules rules = FarmPlanner.RulesFor(plan.surface);
			Vector2 low = plan.corners[0], high = plan.corners[0];
			foreach (Vector2 corner in plan.corners)
			{
				low = Vector2.Min(low, corner);
				high = Vector2.Max(high, corner);
			}
			int plants = 0;
			int number = 0;
			// The tufts, scattered over the whole cell
			for (float x = low.x; x <= high.x; x += TuftSpacing)
			{
				for (float y = low.y; y <= high.y; y += TuftSpacing)
				{
					number++;
					if (Hash(plan.cell, 1, number) >= TuftShare)
					{
						continue;
					}
					Vector2 at = new Vector2(x, y) + new Vector2(Hash(plan.cell, 2, number) - 0.5f, Hash(plan.cell, 3, number) - 0.5f) * TuftSpacing;
					plants += Plant(plan, rules, at, 0, Mathf.Lerp(TuftLow, TuftHigh, Hash(plan.cell, 4, number)), number, plants);
				}
			}
			// The drifts, each one colour of the climate's
			int[] palette = Palette(plan.band);
			int drifts = FewestDrifts + Mathf.FloorToInt(Hash(plan.cell, 5) * (MostDrifts - FewestDrifts + 1));
			for (int d = 0; d < drifts; d++)
			{
				Vector2 centre = new Vector2(Mathf.Lerp(low.x, high.x, Hash(plan.cell, 6, d)), Mathf.Lerp(low.y, high.y, Hash(plan.cell, 7, d)));
				float radius = Mathf.Lerp(DriftLow, DriftHigh, Hash(plan.cell, 8, d));
				byte colour = (byte)(1 + palette[d % palette.Length]);
				for (float x = -radius; x <= radius; x += DriftSpacing)
				{
					for (float y = -radius; y <= radius; y += DriftSpacing)
					{
						number++;
						Vector2 at = centre + new Vector2(x, y) + new Vector2(Hash(plan.cell, 9, number) - 0.5f, Hash(plan.cell, 10, number) - 0.5f) * DriftSpacing;
						// (thinning out towards the drift's edge)
						float edge = (at - centre).magnitude / radius;
						if (edge > 1 || Hash(plan.cell, 11, number) >= DriftShare * (1 - edge * edge))
						{
							continue;
						}
						plants += Plant(plan, rules, at, colour, Mathf.Lerp(FlowerLow, FlowerHigh, Hash(plan.cell, 12, number)), number, plants);
					}
				}
			}
		}

		/// One plant at a point, if it's in the cell, clear of the claims and the cell isn't full; how many it planted
		private static int Plant(CellPlan plan, ClaimRules rules, Vector2 at, byte species, float size, int number, int plants)
		{
			if (plants >= MostPlants || !WorldStreets.Inside(plan.corners, at) || !rules.Allows(plan, at, Occupant.Plant))
			{
				return 0;
			}
			plan.features.Add(new CellFeature
			{
				kind = CellFeatureKind.MeadowPlant, at = at, facing = Hash(plan.cell, 13, number) * Mathf.PI * 2, species = species, scale = size,
			});
			return 1;
		}
	}
}
