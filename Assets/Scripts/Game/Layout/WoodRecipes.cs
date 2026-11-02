using HumbleAbode;

namespace Layout
{
	/// One kind of plant a wood is made from: which of the kit's models, how tall, and how often
	public struct WoodSpecies
	{
		public string[] models;
		public float low, high;
		public float weight;

		public WoodSpecies(float weight, float low, float high, params string[] models)
		{
			this.weight = weight;
			this.low = low;
			this.high = high;
			this.models = models;
		}
	}

	/// What gives a wood with a hero its reason to go there. Only some woods have one (Majeric, 2026-10-31)
	public enum WoodHero : byte
	{
		None,

		/// One tree far older than the rest, in a mown glade
		GreatTree,

		/// A circle of the wood's own trees on the hill's shoulder, grass inside
		RingClump,

		/// A double row of tall trees across the cell
		Avenue,
	}

	/// What a wooded cell contains (docs/cells/woodland.html, with Majeric's answers in docs/cells/ANSWERS.md): how many
	/// stands, how much of the cell they take, their shape on the hill, what they are made of and what edges them. A
	/// cell contains a wood; the wood doesn't fill it, except deep in a large one
	public class WoodRecipe
	{
		public string name;

		/// How many stands, the share of the cell they take together, how long a stand is for its depth, and how square
		/// its corners are (2 an ellipse, 4 a block with round corners)
		public int stands = 1;
		public float share = 0.25f;
		public float aspect = 1.5f;
		public float squareness = 2;

		/// The gap kept between trunks (m), and how much of the stand Kerr's seeding fills before thinning
		public float spacing = 9;
		public float fill = 0.55f;

		/// A ride along each stand (m wide), or 0
		public float ride = 6;

		/// Above 0, Kerr's seeding alone over the whole cell, at this seed radius (m), from stands first plants to fill of
		/// the ground that can grow: no stands, rides, thinning or laid edge, and trees' species picked by seed. Weak seed that
		/// fades fast gives small loose patches
		public float seedRadius, seedStrength, seedDecay;

		public WoodSpecies[] trees;

		/// Tall trees standing over the coppice stools, a share of the stems
		public WoodSpecies[] standards;
		public float standardShare;

		/// Shrubs along the tended edge, about this far apart (m); none if null
		public WoodSpecies[] edge;
		public float edgeSpacing = 6;

		/// Their size in a wood across cells (WoodSeeding). A low wide bush scaled up by its height is a slab on the ground
		public float edgeScale = 1;

		/// Bushes under the trees, about one for this many trees (0: a clear floor)
		public WoodSpecies[] floor;
		public float floorEvery;

		/// Single trees out in the open ground round the stand
		public int fieldTrees;

		/// Stands take the ground nearest the sea, which they may reach (the mangrove's fringe)
		public bool shoreline;

		/// Each stand a different age, so the hill reads as a patchwork of heights
		public bool ages;

		public WoodHero hero = WoodHero.GreatTree;
	}

	/// Which recipe a wooded cell follows, from what the plan says it grows. One place to tune the woods
	public static class WoodRecipes
	{
		/// Reach (multiples of a place's) within which tropical woods are bamboo (Majeric's answer 10: bamboo moves to the
		/// tropical woods near places), until WorldCover is baked with it
		public const float BambooWithin = 1.2f;

		/// The covers that are woods
		public static bool Wooded(Cover cover) => cover >= Cover.Rainforest && cover <= Cover.Coppice;

		/// Whether a cell holds a wood: woodland, or the tropical wild's half measure of forest garden
		public static bool Holds(LandUse use, Cover cover) => use == LandUse.Woodland && Wooded(cover) || use == LandUse.Wild && cover == Cover.Rainforest || use == LandUse.EnergyGardens;

		private static WoodSpecies[] One(float low, float high, params string[] models) => new[] { new WoodSpecies(1, low, high, models) };

		private static string[] Five(string name) => new[] { $"{name}_1", $"{name}_2", $"{name}_3", $"{name}_4", $"{name}_5" };

		private static string[] Two(string name) => new[] { $"{name}_1", $"{name}_2" };

		/// A cell's recipe, by what it's used for where that decides it
		public static WoodRecipe For(LandUse use, Cover cover, ClimateBand band, float reach)
		{
			return use == LandUse.EnergyGardens ? EnergyGarden : For(cover, band, reach);
		}

		/// Low planting round an energy garden's parts, nothing to shade them: Kerr's seeding alone (Majeric, 2026-11-02: "It
		/// doesn't look natural. Just use the seeding."), to loose patches with open ground between, as a cell holds and doesn't fill
		private static WoodRecipe EnergyGarden
		{
			get
			{
				LiveTuning.EnergyPlanting tuned = LiveTuning.Planting;
				return new WoodRecipe
				{
					name = "Energy garden planting", stands = tuned.firstPlants, fill = tuned.cover, seedRadius = tuned.seedRadius, seedStrength = tuned.seedStrength, seedDecay = tuned.seedDecay,
					trees = new[] { new WoodSpecies(tuned.hawthorn, 1.4f, 2.8f, Two("WildBush_Hawthorn")), new WoodSpecies(tuned.heather, 0.8f, 1.4f, Two("WildBush_Heather")) }, hero = WoodHero.None,
				};
			}
		}

		public static WoodRecipe For(Cover cover, ClimateBand band, float reach)
		{
			switch (cover)
			{
				case Cover.Coppice:
					return Coppice(band);
				case Cover.Oak:
					return new WoodRecipe
					{
						name = "Oak copse", share = 0.3f, aspect = 1.3f, spacing = 9, fill = 0.8f, trees = One(12, 17, "CommonTree_3", "CommonTree_4", "CommonTree_5"),
						edge = One(2, 3.6f, Two("WildBush_Hawthorn")), edgeSpacing = 4.5f, fieldTrees = 4,
					};
				case Cover.Beech:
					return new WoodRecipe
					{
						name = "Beech hanger", share = 0.28f, aspect = 3.4f, squareness = 3, spacing = 9, fill = 0.7f, ride = 0,
						trees = new[] { new WoodSpecies(5, 18, 25, Two("WildTree_Maple")), new WoodSpecies(1, 18, 24, Two("WildTree_CopperBeech")) },
						hero = WoodHero.RingClump,
					};
				case Cover.Pine:
					return new WoodRecipe
					{
						name = "Pine clumps", stands = 2, share = 0.28f, aspect = 1.3f, spacing = 6, fill = 0.75f, ride = 0,
						trees = new[] { new WoodSpecies(5, 13, 19, Five("PineTree")), new WoodSpecies(1, 12, 17, Two("WildTree_BlueSpruce")) },
						edge = One(0.8f, 1.4f, Two("WildBush_Heather")), edgeSpacing = 3.5f,
					};
				case Cover.Birch:
					return new WoodRecipe
					{
						name = "Birch drifts", stands = 3, share = 0.28f, aspect = 1.6f, spacing = 5.5f, fill = 0.7f, ride = 0, trees = One(9, 14, Five("BirchTree")),
						edge = One(1, 1.8f, Two("WildBush_ArcticWillow")), edgeSpacing = 5, edgeScale = 0.45f,
					};
				case Cover.Evergreen:
					return new WoodRecipe
					{
						name = "Wood pasture", share = 0.4f, aspect = 1.4f, spacing = 15, fill = 0.9f, ride = 0,
						trees = new[] { new WoodSpecies(6, 6, 9, Two("WildTree_Olive")), new WoodSpecies(1, 12, 16, Two("WildTree_ItalianCypress")) },
						hero = WoodHero.Avenue,
					};
				case Cover.Mangrove:
					return new WoodRecipe
					{
						name = "Mangrove fringe", share = 0.2f, aspect = 4.5f, squareness = 3, spacing = 6, fill = 0.7f, ride = 0, shoreline = true, trees = One(5, 8, WoodKit.Mangrove),
						hero = WoodHero.None,
					};
				case Cover.Rainforest:
				case Cover.Bamboo:
					return cover == Cover.Bamboo || reach <= BambooWithin ? Bamboo() : ForestGarden();
				default:
					return null;
			}
		}

		private static WoodRecipe Bamboo()
		{
			return new WoodRecipe
			{
				name = "Bamboo grove", share = 0.2f, aspect = 1.3f, spacing = 4, fill = 0.8f, ride = 3, trees = One(8, 13, WoodKit.Bamboo), hero = WoodHero.None,
			};
		}

		private static WoodRecipe ForestGarden()
		{
			return new WoodRecipe
			{
				name = "Forest garden", share = 0.32f, aspect = 1.2f, spacing = 7, fill = 0.8f, ride = 3,
				trees = new[]
				{
					new WoodSpecies(5, 13, 20, "PalmTree_1", "PalmTree_2", "PalmTree_3", "PalmTree_4"), new WoodSpecies(2, 6, 9, "Orange_4", "Apple_4"),
					new WoodSpecies(0.5f, 26, 34, Two("WildTree_Kapok")),
				},
				floor = One(1.2f, 2.2f, Two("WildBush_TropicalUnderstorey")), floorEvery = 1.5f,
			};
		}

		/// Managed coppice, the wood most people will see: blocks of stools of different ages, cut in turn, with tall
		/// standards left over them; the climate chooses the kit
		private static WoodRecipe Coppice(ClimateBand band)
		{
			WoodRecipe recipe = new WoodRecipe
			{
				name = "Hazel coppice", stands = 2, share = 0.34f, aspect = 2.1f, squareness = 4, spacing = 5, fill = 0.9f, ages = true, standardShare = 0.09f, hero = WoodHero.None,
			};
			switch (band)
			{
				case ClimateBand.Boreal:
				case ClimateBand.Polar:
					recipe.name = "Willow coppice";
					recipe.trees = One(2.5f, 4.5f, Two("WildBush_ArcticWillow"));
					recipe.standards = One(9, 13, Five("BirchTree"));
					recipe.stands = 1;
					break;
				case ClimateBand.Warm:
				case ClimateBand.Tropical:
					recipe.name = "Chestnut coppice";
					recipe.trees = One(3.5f, 6.5f, Two("WildBush_BroadleafShrub"));
					recipe.standards = One(13, 18, Two("WildTree_Maple"));
					break;
				default:
					recipe.trees = One(3.5f, 6, Two("WildBush_Hazel"));
					recipe.standards = One(13, 18, "CommonTree_3", "CommonTree_4");
					break;
			}
			return recipe;
		}
	}
}
