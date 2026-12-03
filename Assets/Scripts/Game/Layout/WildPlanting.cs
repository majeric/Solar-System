using System.Collections.Generic;
using UnityEngine;

namespace Layout
{
	/// The open wild's planting (Majeric, 2026-11-04: "more meadows with minimalist plants", then the wild covers): one recipe for each
	/// cover, sparse and kept, used by every cell of that cover on both worlds, planted as the game reads the cell. The Landscape
	/// scene's own kits and recipes (LandscapeGraphs: Meadow, Scrub, Marsh, Tundra, Mountain; its Tuft, Flower, Bush, Rock and Reeds)
	/// reused: meadows of grass tufts with drifts of flowers, heath of heather drifts and gorse, savanna of dry tussocks under a few
	/// lone acacias, bog of reed beds and tussocks, tundra of lichen and moss mounds, fell of short grass, scree and boulders. Each
	/// small plant is a CellFeature (WildPlant: species its place in Plants), drawn as the crops are, with no shadow, faded out at
	/// 120 m; a lone tree is a lane's Tree. Where a wood spreads into the cell (WoodSeeding), the planting gives way to it
	public static class WildPlanting
	{
		/// A plant: its graph (under Assets/GeometryNodes), its colour, its size (m, at least and at most) and its name
		private static readonly (string graph, Color colour, float low, float high, string name)[] Plants =
		{
			(Tuft, new Color(0.46f, 0.64f, 0.28f), 0.45f, 0.8f, "Meadow Tuft"),
			(Flower, new Color(0.95f, 0.82f, 0.25f), 0.6f, 0.9f, "Meadow Flower"), (Flower, new Color(0.95f, 0.95f, 0.92f), 0.6f, 0.9f, "Meadow Flower"),
			(Flower, new Color(0.64f, 0.44f, 0.80f), 0.6f, 0.9f, "Meadow Flower"), (Flower, new Color(0.86f, 0.26f, 0.22f), 0.6f, 0.9f, "Meadow Flower"),
			(Flower, new Color(0.62f, 0.74f, 0.95f), 0.6f, 0.9f, "Meadow Flower"), (Flower, new Color(0.96f, 0.58f, 0.18f), 0.6f, 0.9f, "Meadow Flower"),
			(Flower, new Color(0.94f, 0.55f, 0.72f), 0.6f, 0.9f, "Meadow Flower"),
			(Bush, new Color(0.48f, 0.32f, 0.45f), 0.5f, 0.8f, "Heather"),
			(Bush, new Color(0.55f, 0.58f, 0.20f), 0.8f, 1.2f, "Gorse"),
			(Rock, new Color(0.54f, 0.54f, 0.56f), 0.4f, 1f, "Stone"),
			(Tuft, new Color(0.74f, 0.70f, 0.44f), 0.5f, 0.9f, "Dry Tussock"),
			(Reeds, new Color(0.52f, 0.58f, 0.30f), 1f, 1.6f, "Reeds"),
			(Tuft, new Color(0.42f, 0.52f, 0.28f), 0.4f, 0.7f, "Bog Tussock"),
			(Rock, new Color(0.62f, 0.63f, 0.50f), 0.5f, 0.9f, "Lichen"),
			(Rock, new Color(0.36f, 0.46f, 0.24f), 0.5f, 0.9f, "Moss"),
			(Tuft, new Color(0.62f, 0.60f, 0.42f), 0.3f, 0.5f, "Tundra Tussock"),
			(Tuft, new Color(0.50f, 0.58f, 0.32f), 0.3f, 0.5f, "Fell Grass"),
			(Rock, new Color(0.58f, 0.57f, 0.54f), 0.2f, 0.45f, "Scree"),
			(Rock, new Color(0.52f, 0.52f, 0.50f), 1.2f, 2.4f, "Boulder"),
			(Bush, new Color(0.48f, 0.52f, 0.28f), 1f, 2f, "Scrub Bush"),
		};

		private const string Tuft = "Landscape/Graphs/Tuft", Flower = "Landscape/Graphs/Flower", Bush = "Landscape/Graphs/Bush", Rock = "Landscape/Graphs/Rock", Reeds = "Landscape/Graphs/Reeds";

		private const byte MeadowTuft = 0, FirstFlower = 1, Heather = 8, Gorse = 9, Stone = 10, DryTussock = 11, ReedBed = 12, BogTussock = 13, Lichen = 14, Moss = 15,
			TundraTussock = 16, FellGrass = 17, Scree = 18, Boulder = 19, ScrubBush = 20;

		/// One layer of a recipe: a plant scattered over the cell, its places spacing apart (m) and this share of them kept; or, with
		/// drifts, gathered in fewest to most drifts of a radius between low and high (m), thinning to their edges. A meadow's flowers
		/// take the climate's colours, a drift each
		private struct Layer
		{
			public byte plant;
			public float spacing, share;
			public int fewest, most;
			public float low, high;
			public bool climate;
		}

		private static Layer Scatter(byte plant, float spacing, float share) => new Layer { plant = plant, spacing = spacing, share = share };

		private static Layer Drifts(byte plant, float spacing, float share, int fewest, int most, float low, float high, bool climate = false) =>
			new Layer { plant = plant, spacing = spacing, share = share, fewest = fewest, most = most, low = low, high = high, climate = climate };

		/// Each cover's recipe, and the spacing of its lone trees (m; 0 for none)
		private static readonly Dictionary<Cover, (Layer[] layers, float trees)> Recipes = new Dictionary<Cover, (Layer[], float)>
		{
			[Cover.Meadow] = (new[] { Scatter(MeadowTuft, 3, 0.35f), Drifts(FirstFlower, 1.4f, 0.5f, 2, 5, 6, 13, true) }, 0),
			[Cover.Heath] = (new[] { Drifts(Heather, 1.8f, 0.55f, 3, 6, 5, 11), Scatter(Heather, 4.5f, 0.2f), Scatter(Gorse, 10, 0.3f), Scatter(Stone, 14, 0.25f) }, 0),
			[Cover.Savanna] = (new[] { Scatter(DryTussock, 3.2f, 0.35f), Scatter(Stone, 18, 0.2f) }, 45),
			[Cover.Bog] = (new[] { Drifts(ReedBed, 1.5f, 0.5f, 3, 5, 4, 9), Scatter(BogTussock, 3, 0.35f) }, 0),
			[Cover.Tundra] = (new[] { Scatter(Lichen, 5, 0.35f), Scatter(Moss, 7, 0.3f), Scatter(TundraTussock, 3.5f, 0.25f), Scatter(Stone, 12, 0.3f) }, 0),
			[Cover.Scrub] = (new[] { Drifts(ScrubBush, 2.2f, 0.45f, 3, 5, 5, 10), Scatter(DryTussock, 3.5f, 0.3f), Scatter(Stone, 12, 0.3f) }, 0),
			[Cover.Fell] = (new[] { Scatter(FellGrass, 3, 0.35f), Drifts(Scree, 1.6f, 0.45f, 2, 4, 4, 8), Scatter(Boulder, 16, 0.3f) }, 0),
		};

		/// Fair Weather's alpine gardens, on its massifs' crags (StripExhibits' AlpineGarden; Majeric, 2026-12-03, of the ring: "All the
		/// cells populated"): cushions of moss and lichen, fell grass, heather in a few drifts, scree and the odd boulder
		private static readonly (Layer[] layers, float trees) AlpineGarden = (new[]
		{
			Scatter(FellGrass, 3.5f, 0.3f), Drifts(Heather, 1.8f, 0.5f, 1, 3, 3, 7), Scatter(Moss, 6, 0.3f), Scatter(Lichen, 7, 0.3f), Drifts(Scree, 1.6f, 0.45f, 1, 3, 3, 6),
			Scatter(Boulder, 18, 0.3f),
		}, 0);

		/// The share of a savanna's tree places kept, and the lone tree's species (LaneSides.Species: the Landscape's acacia)
		private const float TreeShare = 0.3f;
		private const byte Acacia = 0;

		/// The most plants a cell holds
		private const int MostPlants = 3000;

		/// Which of the meadows' flower colours each climate's meadows flower in: white, blue and yellow in the cold, the Landscape's
		/// yellow, white and purple in the temperate, poppies in the warm, orange and pink in the tropics
		private static int[] Palette(HumbleAbode.ClimateBand band) => band switch
		{
			HumbleAbode.ClimateBand.Polar or HumbleAbode.ClimateBand.Boreal => new[] { 1, 4, 0 },
			HumbleAbode.ClimateBand.Warm => new[] { 3, 0, 2 },
			HumbleAbode.ClimateBand.Tropical => new[] { 5, 6, 0 },
			_ => new[] { 0, 1, 2 },
		};

		/// A plant's graph, colour and name, by its species
		public static string GraphOf(int species) => Plants[species].graph;

		public static Color ColourOf(int species) => Plants[species].colour;

		/// A plant's size, at least and at most (m)
		public static Vector2 SizeOf(int species) => new Vector2(Plants[species].low, Plants[species].high);

		public static string NameOf(int species) => Plants[species].name;

		/// The largest a kind of plant is planted (m): the one size a kind is built and drawn by (LayoutEdges' height index)
		public static float TallestScale(int species) => Plants[species].high;

		/// Whether a cover is planted here
		public static bool Holds(Cover cover) => Recipes.ContainsKey(cover);

		private const int Salt = 500;

		private static float Hash(int cell, int salt, int index = 0) => WoodStands.Hash(cell, Salt + salt, index);

		/// What grows in a meadow besides its grass and flowers (Majeric, 2026-11-22: "in the meadows, that we should mix a few different
		/// types of plants"): two of its climate's companions, by the cell, so one meadow has heather and gorse and the next bushes and
		/// stones
		private static Layer[] Companions(CellPlan plan)
		{
			Layer[] choices = plan.band switch
			{
				HumbleAbode.ClimateBand.Polar or HumbleAbode.ClimateBand.Boreal => new[]
				{
					Drifts(Heather, 1.8f, 0.5f, 1, 3, 4, 8), Scatter(FellGrass, 4, 0.3f), Scatter(Stone, 16, 0.25f), Drifts(Moss, 2.2f, 0.4f, 1, 2, 3, 6),
				},
				HumbleAbode.ClimateBand.Temperate => new[]
				{
					Drifts(Heather, 1.8f, 0.5f, 1, 3, 4, 8), Scatter(Gorse, 9, 0.3f), Drifts(ScrubBush, 2.4f, 0.4f, 1, 3, 3, 7), Drifts(ReedBed, 1.6f, 0.45f, 1, 2, 3, 6),
				},
				_ => new[] { Scatter(DryTussock, 3.5f, 0.3f), Drifts(ScrubBush, 2.4f, 0.4f, 1, 3, 3, 7), Scatter(Gorse, 9, 0.3f), Scatter(Stone, 16, 0.2f) },
			};
			int first = Mathf.Min(choices.Length - 1, (int)(Hash(plan.cell, 20) * choices.Length));
			int second = (first + 1 + Mathf.Min(choices.Length - 2, (int)(Hash(plan.cell, 21) * (choices.Length - 1)))) % choices.Length;
			return new[] { choices[first], choices[second] };
		}

		/// Plants a wild cell's cover as features, clear of every claim that keeps plants off and of the band a wood spreading in
		/// takes; nothing for any other cell. reader: for the neighbours, whose woods may spread in
		public static void Gather(CellPlan plan, CellPack.Reader reader)
		{
			if (!Recipes.TryGetValue(plan.cover, out (Layer[] layers, float trees) recipe))
			{
				// (the ring's two massifs are its alpine gardens, an exhibit as its other country is: their crags planted)
				if (plan.cover != Cover.Crag || plan.surface == SphereSurface.Instance)
				{
					return;
				}
				recipe = AlpineGarden;
			}
			ClaimRules rules = FarmPlanner.RulesFor(plan.surface);
			System.Func<Vector2, bool> band = WoodSeeding.WoodBand(plan, reader);
			// (and clear of a meadow's turbines, arrays and solar flowers: EnergyGardens.Meadow)
			List<(Vector2 at, float room)> parts = EnergyGardens.PartsRoom(plan);
			System.Func<Vector2, bool> wooded = parts.Count == 0 ? band : at => band(at) || parts.Exists(part => (part.at - at).sqrMagnitude < part.room * part.room);
			if (plan.cover == Cover.Meadow)
			{
				List<Layer> mixed = new List<Layer>(recipe.layers);
				mixed.AddRange(Companions(plan));
				recipe = (mixed.ToArray(), recipe.trees);
			}
			Vector2 low = plan.corners[0], high = plan.corners[0];
			foreach (Vector2 corner in plan.corners)
			{
				low = Vector2.Min(low, corner);
				high = Vector2.Max(high, corner);
			}
			int plants = 0, number = 0;
			for (int l = 0; l < recipe.layers.Length; l++)
			{
				Layer layer = recipe.layers[l];
				if (layer.most == 0)
				{
					for (float x = low.x; x <= high.x; x += layer.spacing)
					{
						for (float y = low.y; y <= high.y; y += layer.spacing)
						{
							number++;
							if (Hash(plan.cell, 1, number) >= layer.share)
							{
								continue;
							}
							Vector2 at = new Vector2(x, y) + new Vector2(Hash(plan.cell, 2, number) - 0.5f, Hash(plan.cell, 3, number) - 0.5f) * layer.spacing;
							plants += Plant(plan, rules, wooded, at, layer.plant, number, plants);
						}
					}
					continue;
				}
				int[] palette = Palette(plan.band);
				int drifts = layer.fewest + Mathf.FloorToInt(Hash(plan.cell, 5, l) * (layer.most - layer.fewest + 1));
				for (int d = 0; d < drifts; d++)
				{
					int key = l * 16 + d;
					Vector2 centre = new Vector2(Mathf.Lerp(low.x, high.x, Hash(plan.cell, 6, key)), Mathf.Lerp(low.y, high.y, Hash(plan.cell, 7, key)));
					float radius = Mathf.Lerp(layer.low, layer.high, Hash(plan.cell, 8, key));
					byte plant = layer.climate ? (byte)(layer.plant + palette[d % palette.Length]) : layer.plant;
					for (float x = -radius; x <= radius; x += layer.spacing)
					{
						for (float y = -radius; y <= radius; y += layer.spacing)
						{
							number++;
							Vector2 at = centre + new Vector2(x, y) + new Vector2(Hash(plan.cell, 9, number) - 0.5f, Hash(plan.cell, 10, number) - 0.5f) * layer.spacing;
							// (thinning out towards the drift's edge)
							float edge = (at - centre).magnitude / radius;
							if (edge > 1 || Hash(plan.cell, 11, number) >= layer.share * (1 - edge * edge))
							{
								continue;
							}
							plants += Plant(plan, rules, wooded, at, plant, number, plants);
						}
					}
				}
			}
			if (recipe.trees > 0)
			{
				for (float x = low.x; x <= high.x; x += recipe.trees)
				{
					for (float y = low.y; y <= high.y; y += recipe.trees)
					{
						number++;
						Vector2 at = new Vector2(x, y) + new Vector2(Hash(plan.cell, 2, number) - 0.5f, Hash(plan.cell, 3, number) - 0.5f) * recipe.trees * 0.6f;
						if (Hash(plan.cell, 1, number) < TreeShare && WorldStreets.Inside(plan.corners, at) && rules.Allows(plan, at, Occupant.Tree) && !wooded(at))
						{
							plan.features.Add(new CellFeature { kind = CellFeatureKind.Tree, at = at, facing = Hash(plan.cell, 13, number) * Mathf.PI * 2, species = Acacia });
						}
					}
				}
			}
		}

		/// One plant at a point, if it's in the cell, clear of the claims and of a wood, and the cell isn't full; how many it planted
		private static int Plant(CellPlan plan, ClaimRules rules, System.Func<Vector2, bool> wooded, Vector2 at, byte species, int number, int plants)
		{
			if (plants >= MostPlants || !WorldStreets.Inside(plan.corners, at) || !rules.Allows(plan, at, Occupant.Plant) || wooded(at))
			{
				return 0;
			}
			(string _, Color _, float least, float most, string _) = Plants[species];
			plan.features.Add(new CellFeature
			{
				kind = CellFeatureKind.WildPlant, at = at, facing = Hash(plan.cell, 13, number) * Mathf.PI * 2, species = species,
				scale = Mathf.Lerp(least, most, Hash(plan.cell, 12, number)),
			});
			return 1;
		}
	}
}
