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

	/// Where a ground plant grows from the map (Majeric, 2026-10-07: the wild follows the land): anywhere, in the shade
	/// under and beside trees (ferns, woodland plants, logs and stumps), or out in the open (grasses and flowers)
	public enum WildShade
	{
		Any,
		Shade,
		Open,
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
		[Tooltip("Where it grows from the wild map: anywhere, in the shade of trees, or in the open")]
		public WildShade shade = WildShade.Any;
		[Tooltip("If set, this is a stand-in from Fair Weather's temperate set, to be replaced by the model named here")]
		public string standInFor = "";

		public bool IsStandIn => !string.IsNullOrEmpty(standInFor);
	}

	/// A regional look for a band's woods (Majeric, 2026-10-07: "I should be able to fly over and say 'Oh, that's X
	/// region. I've seen that before'"): each land-use region's woods follow one of its band's themes, which weights its
	/// trees (a plant's label and the factor its share is multiplied by; the rest keep theirs)
	[Serializable]
	public class WildTheme
	{
		public string name;
		[Tooltip("How often a region takes this theme, against the band's other themes")]
		public float weight = 1;
		public List<string> favoured = new();
		public List<float> factors = new();

		public WildTheme(string name, float weight, params (string label, float factor)[] trees)
		{
			this.name = name;
			this.weight = weight;
			foreach ((string label, float factor) in trees)
			{
				favoured.Add(label);
				factors.Add(factor);
			}
		}

		/// The factor a plant's share is multiplied by in this theme
		public float Factor(WildPlant plant)
		{
			int i = favoured.IndexOf(plant.label);
			return i >= 0 ? factors[i] : 1;
		}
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
		[Tooltip("The regional looks its woods take, one a land-use region")]
		public List<WildTheme> themes = new();

		/// The theme a region takes (none if the band has none), by a draw from 0 to 1
		public WildTheme ThemeFor(float draw)
		{
			float total = 0;
			foreach (WildTheme theme in themes)
			{
				total += theme.weight;
			}
			float x = draw * total;
			foreach (WildTheme theme in themes)
			{
				if ((x -= theme.weight) <= 0)
				{
					return theme;
				}
			}
			return themes.Count > 0 ? themes[^1] : null;
		}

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

		/// The code-built bushes' two seeds of a style (BushPrototypeBaker: WildBush_&lt;style&gt;_1 and _2; Majeric, 2026-10-07:
		/// "we need more bush types")
		private static string[] WildBush(string style) => new[] { $"WildBush_{style}_1", $"WildBush_{style}_2" };

		/// The code-built trees' two seeds of a species (TreePrototypeBaker: WildTree_&lt;species&gt;_1 and _2; Majeric,
		/// 2026-10-07: regions you know again from the air need trees of their own shapes)
		private static string[] WildTree(string species) => new[] { $"WildTree_{species}_1", $"WildTree_{species}_2" };

		private static string[] Join(params string[][] lists)
		{
			List<string> all = new List<string>();
			foreach (string[] list in lists)
			{
				all.AddRange(list);
			}
			return all.ToArray();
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

		/// A plant that wants the shade of trees, or the open
		private static WildPlant In(WildShade shade, WildPlant plant)
		{
			plant.shade = shade;
			return plant;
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
					// (not on cliff faces: the planet's collider, which things are set on, is coarser than its drawn ground
					// there, and rocks hung in the air beside the faces, 2026-10-07)
					plant.maxSlope = 40;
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
					themes =
					{
						new WildTheme("Rainforest", 3, ("Rainforest canopy", 2), ("Kapok", 2)),
						new WildTheme("Palm groves", 1, ("Coconut palm", 8), ("Rainforest canopy", 0.3f)),
						new WildTheme("Savanna woods", 1.5f, ("Acacia", 6), ("Baobab", 3), ("Rainforest canopy", 0.2f)),
						new WildTheme("Baobab grove", 0.5f, ("Baobab", 12)),
					},
					plants =
					{
						P("Rainforest canopy", WildKind.Tree, Common, 16, 24, 3, 0.45f, 1, "tropical broadleaf canopy tree (kapok, fig)"),
						P("Coconut palm", WildKind.Tree, Palm, 10, 16, 1.5f, 0.75f),
						P("Kapok", WildKind.Tree, WildTree("Kapok"), 28, 40, 0.6f, 0.55f, 1),
						P("Acacia", WildKind.Tree, WildTree("Acacia"), 6, 10, 2, 0, 0.5f),
						P("Baobab", WildKind.Tree, WildTree("Baobab"), 10, 18, 0.5f, 0, 0.4f),
						P("Understory", WildKind.Bush, WildBush("TropicalUnderstorey"), 1.5f, 3, 2, 0.4f, 1),
						P("Dry thicket", WildKind.Bush, WildBush("Thornbush"), 1.2f, 2.2f, 1, 0, 0.5f),
						P("Mossy rock", WildKind.Rock, MossRock, 0.8f, 2.2f),
						In(WildShade.Shade, P("Ferns and broad leaves", WildKind.Ground, Plant, 0.8f, 1.8f, 1, 0.35f, 1, "tree ferns, monstera")),
						In(WildShade.Open, P("Tall grass", WildKind.Ground, Plant, 0.5f, 1.1f, 1, 0, 1, "savanna and elephant grass")),
					},
				},
				// Dry woods, scrub and grassland
				new WildBand
				{
					band = ClimateBand.Warm, trees = 35, openTrees = 3, woodland = 0.3f, bushes = 60, rocks = 12, ground = 8,
					themes =
					{
						new WildTheme("Olive groves", 2, ("Olive", 4)),
						new WildTheme("Cypress and olive", 1, ("Italian cypress", 8), ("Olive", 2)),
						new WildTheme("Stone pine woods", 1.5f, ("Stone pine", 5)),
						new WildTheme("Autumn oaks", 1, ("Dry broadleaf", 5)),
					},
					plants =
					{
						P("Olive", WildKind.Tree, WildTree("Olive"), 4, 7, 3, 0, 0.8f),
						P("Italian cypress", WildKind.Tree, WildTree("ItalianCypress"), 12, 18, 1, 0, 0.8f),
						P("Stone pine", WildKind.Tree, Pine, 9, 14, 2, 0.3f, 1, "umbrella pine, cypress"),
						P("Dry broadleaf", WildKind.Tree, CommonAutumn, 8, 12, 1, 0.4f, 1, "dry-country oak"),
						P("Scrub", WildKind.Bush, WildBush("Lavender"), 0.5f, 0.9f, 2, 0, 0.6f),
						P("Maquis", WildKind.Bush, Bush, 0.8f, 1.8f, 1, 0, 1, "maquis scrub, rosemary"),
						P("Gorse", WildKind.Bush, WildBush("Gorse"), 0.8f, 1.6f, 1.5f, 0, 0.7f),
						P("Berry scrub", WildKind.Bush, Berries, 1, 1.8f, 1, 0.4f, 1, "myrtle, strawberry tree"),
						P("Cactus", WildKind.Bush, Cactus, 1.2f, 3.5f, 1.5f, 0, 0.25f),
						P("Flowering cactus", WildKind.Bush, CactusFlowers, 1, 2.5f, 0.5f, 0, 0.25f),
						P("Bare rock", WildKind.Rock, Rock, 0.8f, 2.8f),
						In(WildShade.Open, P("Dry grass tufts", WildKind.Ground, Plant, 0.4f, 0.9f, 1, 0, 1, "dry grass tussocks (Grass in the project)")),
					},
				},
				// Fair Weather's own set: broadleaf and mixed woods, meadows between
				new WildBand
				{
					band = ClimateBand.Temperate, trees = 70, openTrees = 4, woodland = 0.5f, bushes = 30, rocks = 6, ground = 14,
					themes =
					{
						new WildTheme("Oakwood", 3, ("Oak and beech", 1.5f), ("Turning broadleaf", 0.2f)),
						new WildTheme("Birchwood", 1.5f, ("Birch", 6)),
						new WildTheme("Autumn wood", 1.5f, ("Turning broadleaf", 12), ("Oak and beech", 0.5f)),
						new WildTheme("Maple wood", 1, ("Maple", 6), ("Turning broadleaf", 1.5f)),
						new WildTheme("Copper beech wood", 0.6f, ("Copper beech", 12), ("Oak and beech", 0.5f)),
						new WildTheme("Pinewood", 1, ("Pine", 10), ("Birch", 1)),
						new WildTheme("Blossom wood", 0.7f, ("Blossom", 25), ("Oak and beech", 0.5f)),
						new WildTheme("Willow carr", 0.6f, ("Willow", 6)),
					},
					// Eight trees at most: the map has three bits for which (so the autumn maples turn with the oaks)
					plants =
					{
						P("Oak and beech", WildKind.Tree, Common, 10, 15, 4),
						P("Birch", WildKind.Tree, Birch, 12, 17, 2),
						P("Turning broadleaf", WildKind.Tree, Join(WildTree("AutumnMaple"), CommonAutumn), 10, 14, 0.6f),
						P("Pine", WildKind.Tree, Pine, 13, 19, 1, 0, 0.6f),
						P("Willow", WildKind.Tree, Willow, 9, 13, 1.5f, 0.8f),
						P("Blossom", WildKind.Tree, Names("CommonTree_{0}@Blossom", 5), 9, 13, 0.15f),
						P("Maple", WildKind.Tree, WildTree("Maple"), 10, 15, 1.5f),
						P("Copper beech", WildKind.Tree, WildTree("CopperBeech"), 14, 20, 0.4f, 0.2f),
						P("Hazel and holly", WildKind.Bush, Join(WildBush("Hazel"), WildBush("Holly")), 1.2f, 2.4f, 2),
						P("Hawthorn", WildKind.Bush, WildBush("Hawthorn"), 1.2f, 2.2f, 1.5f, 0.2f),
						P("Bramble", WildKind.Bush, WildBush("Bramble"), 0.8f, 1.4f, 1, 0.3f),
						P("Shrub", WildKind.Bush, WildBush("BroadleafShrub"), 1, 1.8f, 1, 0.2f),
						P("Mossy rock", WildKind.Rock, MossRock, 0.8f, 2.4f, 2, 0.4f),
						P("Rock", WildKind.Rock, Rock, 0.8f, 2.4f),
						In(WildShade.Shade, P("Woodland plants", WildKind.Ground, Plant, 0.6f, 1.4f, 3)),
						In(WildShade.Shade, P("Stump", WildKind.Ground, new[] { "TreeStump" }, 0.6f, 1, 0.5f)),
						In(WildShade.Shade, P("Fallen log", WildKind.Ground, new[] { "WoodLog_Moss" }, 0.6f, 0.9f, 0.5f)),
						In(WildShade.Open, P("Meadow plants", WildKind.Ground, Plant, 0.4f, 0.9f, 2, 0, 1, "meadow grasses and wildflowers")),
					},
				},
				// Conifers with birch, bog where it's wet
				new WildBand
				{
					band = ClimateBand.Boreal, trees = 85, openTrees = 6, woodland = 0.6f, bushes = 18, rocks = 10, ground = 10,
					themes =
					{
						new WildTheme("Spruce forest", 3, ("Spruce and fir", 1.5f)),
						new WildTheme("Birch forest", 1.5f, ("Birch", 5)),
						new WildTheme("Golden birch forest", 1, ("Golden birch", 20), ("Spruce and fir", 0.5f)),
						new WildTheme("Golden larch", 1, ("Larch", 12), ("Spruce and fir", 0.5f)),
						new WildTheme("Blue spruce", 1, ("Blue spruce", 8)),
					},
					plants =
					{
						P("Spruce and fir", WildKind.Tree, Pine, 12, 22, 5, 0, 1, "spruce, fir (and PineTree_Snow near the tree line)"),
						P("Birch", WildKind.Tree, Birch, 10, 15, 1.5f, 0.3f),
						P("Bog birch", WildKind.Tree, Birch, 4, 7, 1, 0.8f, 1, "dwarf bog birch, tamarack"),
						P("Golden birch", WildKind.Tree, Names("BirchTree_Autumn_{0}", 5), 10, 15, 0.1f, 0.2f),
						P("Larch", WildKind.Tree, WildTree("Larch"), 15, 22, 0.6f, 0, 0.8f),
						P("Blue spruce", WildKind.Tree, WildTree("BlueSpruce"), 12, 20, 1, 0, 0.7f),
						P("Juniper", WildKind.Bush, WildBush("Juniper"), 0.8f, 1.8f, 2),
						P("Heath", WildKind.Bush, WildBush("Heather"), 0.3f, 0.6f, 1.5f, 0.2f),
						P("Cloudberry", WildKind.Bush, Berries, 0.4f, 0.8f, 1, 0.6f, 1, "bog cotton, cloudberry, sphagnum hummocks"),
						P("Mossy boulder", WildKind.Rock, MossRock, 0.8f, 2.8f, 2),
						P("Boulder", WildKind.Rock, Rock, 1, 2.8f),
						In(WildShade.Shade, P("Fallen log", WildKind.Ground, new[] { "WoodLog_Moss" }, 0.6f, 0.9f)),
						In(WildShade.Shade, P("Stump", WildKind.Ground, new[] { "TreeStump" }, 0.6f, 1, 0.5f)),
						In(WildShade.Shade, P("Ferns", WildKind.Ground, Plant, 0.5f, 1)),
						In(WildShade.Open, P("Heath plants", WildKind.Ground, Plant, 0.3f, 0.7f, 1, 0, 1, "heather, cotton grass")),
					},
				},
				// Tundra: stunted trees give out, low shrubs, bare rock, then the ice
				new WildBand
				{
					band = ClimateBand.Polar, trees = 3, openTrees = 1, woodland = 0.15f, bushes = 25, rocks = 30, ground = 4,
					plants =
					{
						P("Krummholz", WildKind.Tree, WildTree("Krummholz"), 1.5f, 4, 1),
						P("Dwarf willow", WildKind.Bush, WildBush("ArcticWillow"), 0.3f, 0.6f, 2),
						P("Rock", WildKind.Rock, Rock, 0.8f, 3, 3, 0, 1, "Rock_Snow (in the project)"),
						P("Lichen rock", WildKind.Rock, MossRock, 0.6f, 1.8f, 1, 0.5f, 1, "lichen-covered stone"),
						In(WildShade.Open, P("Tussock", WildKind.Ground, Plant, 0.2f, 0.5f, 1, 0, 1, "tundra tussock grass, cushion plants")),
						P("Dead snag", WildKind.Ground, new[] { "TreeStump" }, 0.5f, 0.9f, 0.3f, 0, 1, "TreeStump_Snow, *_Dead_Snow (in the project)"),
					},
				},
			},
		};
	}
}
