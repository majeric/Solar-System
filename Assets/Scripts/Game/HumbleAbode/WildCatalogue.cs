using System;
using System.Collections.Generic;
using UnityEngine;

namespace HumbleAbode
{
	public enum WildKind
	{
		Tree,
		Bush,
		Rock,
		Ground,
	}

	/// One kind of thing that grows (or lies) in the wild: which prototypes draw it, how big it is, and where it
	/// will grow
	[Serializable]
	public class WildPlant
	{
		public string label;
		public WildKind kind;
		[Tooltip("Prototype names in Fair Weather's InstancePrototypes library; one is picked at random per plant")]
		public string[] prototypes;
		[Tooltip("Share among the band's plants of the same kind")]
		public float weight = 1;
		[Tooltip("Height range (m)")]
		public Vector2 height = new(8, 12);
		[Tooltip("Grows where the wetness is in this range (0 dry .. 1 wet)")]
		public Vector2 wetness = new(0, 1);
		[Tooltip("Lowest height above the sea (m); 0 lets it stand at the waterline")]
		public float minAboveSea = 1.5f;
		[Tooltip("Steepest ground it grows on (degrees)")]
		public float maxSlope = 32;
		[Tooltip("How far it's sunk into the ground (m), so the collider's coarser triangles don't leave it floating")]
		public float sink = 0.4f;
		[Tooltip("Lean with the ground instead of standing upright (rocks, logs)")]
		public bool followGround;
		[Tooltip("If set, this is a stand-in from Fair Weather's temperate set, to be replaced by the model named here")]
		public string standInFor = "";

		public bool IsStandIn => !string.IsNullOrEmpty(standInFor);
	}

	/// What grows in one climate band, and how thickly
	[Serializable]
	public class WildBand
	{
		public ClimateBand band;
		[Tooltip("Trees per hectare inside the band's woods (a 100 m cell is about a hectare)")]
		public float trees = 60;
		[Tooltip("Trees per hectare in the open, between the woods")]
		public float openTrees = 4;
		[Tooltip("Share of the land under woods, at middling wetness (wetter is more, drier less)")]
		[Range(0, 1)] public float woodland = 0.5f;
		[Tooltip("Bushes per hectare (thickest in the open and at the woods' edges)")]
		public float bushes = 30;
		[Tooltip("Rocks per hectare (more on slopes)")]
		public float rocks = 8;
		[Tooltip("Small things on the ground per hectare: plants, stumps, logs")]
		public float ground = 10;
		public List<WildPlant> plants = new();

		public float Density(WildKind kind) => kind switch
		{
			WildKind.Tree => Mathf.Max(trees, openTrees),
			WildKind.Bush => bushes,
			WildKind.Rock => rocks,
			_ => ground,
		};
	}

	/// The per-band catalogue of what grows. Built from Fair Weather's temperate prototypes for now; each stand-in
	/// names the model it's standing in for. Palms, cacti and the snowy and dead variants are already in the project
	/// (Assets/CC0Assets/FBX, Quaternius's Ultimate Nature pack) and only need adding to the prototype library; the
	/// rest need new CC0 packs.
	[Serializable]
	public class WildCatalogue
	{
		public List<WildBand> bands = new();

		public WildBand this[ClimateBand band]
		{
			get
			{
				foreach (WildBand b in bands)
				{
					if (b.band == band)
					{
						return b;
					}
				}

				return null;
			}
		}

		/// The most of one kind any band has per hectare: how many candidates a cell tries
		public float MaxDensity(WildKind kind)
		{
			float most = 0f;
			foreach (WildBand b in bands)
			{
				most = Mathf.Max(most, b.Density(kind));
			}
			return most;
		}

		private static string[] Names(string pattern, int count)
		{
			string[] names = new string[count];
			for (int i = 0; i < count; i++)
			{
				names[i] = string.Format(pattern, i + 1);
			}
			return names;
		}

		private static WildPlant P(string label, WildKind kind, string[] prototypes, float h0, float h1, float weight = 1,
			float wet0 = 0, float wet1 = 1, string standInFor = "")
		{
			WildPlant plant = new WildPlant
			{
				label = label,
				kind = kind,
				prototypes = prototypes,
				height = new Vector2(h0, h1),
				weight = weight,
				wetness = new Vector2(wet0, wet1),
				standInFor = standInFor,
			};
			switch (kind)
			{
				case WildKind.Bush:
					plant.maxSlope = 38;
					plant.sink = 0.15f;
					break;
				case WildKind.Rock:
					plant.maxSlope = 60;
					plant.sink = 0.35f;
					plant.minAboveSea = 0;
					plant.followGround = true;
					break;
				case WildKind.Ground:
					plant.maxSlope = 35;
					plant.sink = 0.1f;
					break;
			}

			return plant;
		}

		private static readonly string[] Common = Names("CommonTree_{0}", 5);
		private static readonly string[] CommonAutumn = Names("CommonTree_Autumn_{0}", 5);
		private static readonly string[] Birch = Names("BirchTree_{0}", 5);
		private static readonly string[] Pine = Names("PineTree_{0}", 5);
		private static readonly string[] Willow = Names("Willow_{0}", 5);
		private static readonly string[] Bush = Names("Bush_{0}", 2);
		private static readonly string[] Berries = Names("BushBerries_{0}", 2);
		private static readonly string[] Rock = Names("Rock_{0}", 7);
		private static readonly string[] MossRock = Names("Rock_Moss_{0}", 7);
		private static readonly string[] Plant = Names("Plant_{0}", 5);
		private static readonly string[] Fruit = { "Apple_4", "Orange_4" };
		private static readonly string[] Palm = Names("PalmTree_{0}", 4);
		private static readonly string[] Cactus = Names("Cactus_{0}", 5);
		private static readonly string[] CactusFlowers = { "CactusFlowers_2", "CactusFlowers_3", "CactusFlowers_4", "CactusFlowers_5" };

		public static WildCatalogue Default() => new()
		{
			bands =
			{
				// Rainforest where it's wet, open savanna woods where it's dry; palms along the coast
				new WildBand
				{
					band = ClimateBand.Tropical, trees = 90, openTrees = 5, woodland = 0.65f, bushes = 40, rocks = 4, ground = 30,
					plants =
					{
						P("Rainforest canopy", WildKind.Tree, Common, 16, 24, 3, 0.45f, 1, "tropical broadleaf canopy tree (kapok, fig)"),
						P("Coconut palm", WildKind.Tree, Palm, 10, 16, 1.5f, 0.75f),
						P("Savanna tree", WildKind.Tree, Fruit, 6, 9, 2, 0, 0.5f, "acacia / baobab"),
						P("Understory", WildKind.Bush, Berries, 1.5f, 3, 2, 0.4f, 1, "tropical understory (banana, heliconia)"),
						P("Dry thicket", WildKind.Bush, Bush, 1.2f, 2.2f, 1, 0, 0.5f, "thornbush"),
						P("Mossy rock", WildKind.Rock, MossRock, 0.8f, 2.2f),
						P("Ferns and broad leaves", WildKind.Ground, Plant, 0.8f, 1.8f, 1, 0.35f, 1, "tree ferns, monstera"),
					},
				},
				// Dry woods, scrub and grassland
				new WildBand
				{
					band = ClimateBand.Warm, trees = 35, openTrees = 3, woodland = 0.3f, bushes = 60, rocks = 12, ground = 8,
					plants =
					{
						P("Olive / holm oak", WildKind.Tree, Fruit, 5, 8, 3, 0, 1, "olive, holm oak, cork oak"),
						P("Stone pine", WildKind.Tree, Pine, 9, 14, 2, 0.3f, 1, "umbrella pine, cypress"),
						P("Dry broadleaf", WildKind.Tree, CommonAutumn, 8, 12, 1, 0.4f, 1, "dry-country oak"),
						P("Scrub", WildKind.Bush, Bush, 0.8f, 1.8f, 3, 0, 1, "maquis scrub, lavender, rosemary"),
						P("Berry scrub", WildKind.Bush, Berries, 1, 1.8f, 1, 0.4f, 1, "myrtle, strawberry tree"),
						P("Cactus", WildKind.Bush, Cactus, 1.2f, 3.5f, 1.5f, 0, 0.25f),
						P("Flowering cactus", WildKind.Bush, CactusFlowers, 1, 2.5f, 0.5f, 0, 0.25f),
						P("Bare rock", WildKind.Rock, Rock, 0.8f, 2.8f),
						P("Dry grass tufts", WildKind.Ground, Plant, 0.4f, 0.9f, 1, 0, 1, "dry grass tussocks (Grass in the project)"),
					},
				},
				// Fair Weather's own set: broadleaf and mixed woods, meadows between
				new WildBand
				{
					band = ClimateBand.Temperate, trees = 70, openTrees = 4, woodland = 0.5f, bushes = 30, rocks = 6, ground = 14,
					plants =
					{
						P("Oak and beech", WildKind.Tree, Common, 10, 15, 4),
						P("Birch", WildKind.Tree, Birch, 12, 17, 2),
						P("Turning broadleaf", WildKind.Tree, CommonAutumn, 10, 14, 0.6f),
						P("Pine", WildKind.Tree, Pine, 13, 19, 1, 0, 0.6f),
						P("Willow", WildKind.Tree, Willow, 9, 13, 1.5f, 0.8f),
						P("Hazel and holly", WildKind.Bush, Bush, 1.2f, 2.4f, 2),
						P("Bramble", WildKind.Bush, Berries, 1.2f, 2.2f),
						P("Mossy rock", WildKind.Rock, MossRock, 0.8f, 2.4f, 2, 0.4f),
						P("Rock", WildKind.Rock, Rock, 0.8f, 2.4f),
						P("Woodland plants", WildKind.Ground, Plant, 0.6f, 1.4f, 3),
						P("Stump", WildKind.Ground, new[] { "TreeStump" }, 0.6f, 1, 0.5f),
						P("Fallen log", WildKind.Ground, new[] { "WoodLog_Moss" }, 0.6f, 0.9f, 0.5f),
					},
				},
				// Conifers with birch, bog where it's wet
				new WildBand
				{
					band = ClimateBand.Boreal, trees = 85, openTrees = 6, woodland = 0.6f, bushes = 18, rocks = 10, ground = 10,
					plants =
					{
						P("Spruce and fir", WildKind.Tree, Pine, 12, 22, 5, 0, 1, "spruce, fir (and PineTree_Snow near the tree line)"),
						P("Birch", WildKind.Tree, Birch, 10, 15, 1.5f, 0.3f),
						P("Bog birch", WildKind.Tree, Birch, 4, 7, 1, 0.8f, 1, "dwarf bog birch, tamarack"),
						P("Juniper", WildKind.Bush, Bush, 0.6f, 1.4f, 2, 0, 1, "juniper, blueberry heath"),
						P("Cloudberry", WildKind.Bush, Berries, 0.4f, 0.8f, 1, 0.6f, 1, "bog cotton, cloudberry, sphagnum hummocks"),
						P("Mossy boulder", WildKind.Rock, MossRock, 0.8f, 2.8f, 2),
						P("Boulder", WildKind.Rock, Rock, 1, 2.8f),
						P("Fallen log", WildKind.Ground, new[] { "WoodLog_Moss" }, 0.6f, 0.9f),
						P("Stump", WildKind.Ground, new[] { "TreeStump" }, 0.6f, 1, 0.5f),
						P("Ferns", WildKind.Ground, Plant, 0.5f, 1),
					},
				},
				// Tundra: stunted trees give out, low shrubs, bare rock, then the ice
				new WildBand
				{
					band = ClimateBand.Polar, trees = 3, openTrees = 1, woodland = 0.15f, bushes = 25, rocks = 30, ground = 4,
					plants =
					{
						P("Krummholz", WildKind.Tree, Pine, 2.5f, 5, 1, 0, 1, "stunted snowy spruce (PineTree_Snow in the project)"),
						P("Dwarf willow", WildKind.Bush, Bush, 0.3f, 0.7f, 2, 0, 1, "arctic willow, heather (Bush_Snow in the project)"),
						P("Rock", WildKind.Rock, Rock, 0.8f, 3, 3, 0, 1, "Rock_Snow (in the project)"),
						P("Lichen rock", WildKind.Rock, MossRock, 0.6f, 1.8f, 1, 0.5f, 1, "lichen-covered stone"),
						P("Tussock", WildKind.Ground, Plant, 0.2f, 0.5f, 1, 0, 1, "tundra tussock grass, cushion plants"),
						P("Dead snag", WildKind.Ground, new[] { "TreeStump" }, 0.5f, 0.9f, 0.3f, 0, 1, "TreeStump_Snow, *_Dead_Snow (in the project)"),
					},
				},
			},
		};
	}
}
