using System.Collections.Generic;
using Heliopause.GeometryNodes;
using UnityEngine;

namespace Layout
{
	/// Which planners lay out a settled or a farmed cell: the first ones, with their rules in their code (TownPlanner, CityPlanner,
	/// FarmPlanner), or the ones that read the same rules from the recipe book (RecipeTowns, RecipeCities, RecipeFarms). The first
	/// planners' own entry points ask this, so every caller is switched at once. Off unless Heliopause &gt; World &gt; Recipe Planners
	/// turns it on, so a bake or a build never sees it by accident
	public static class RecipePlanners
	{
		private static volatile bool on;

		public static bool On
		{
			get => on;
			set => on = value;
		}
	}

	/// A building a plot may take: one of the composer's forms, or the village's earth house
	[System.Serializable]
	public struct BuildingChoice
	{
		public bool house;
		public CityComposer.Form form;

		public static readonly BuildingChoice House = new BuildingChoice { house = true };

		public static implicit operator BuildingChoice(CityComposer.Form form) => new BuildingChoice { form = form };

		/// Whether it is this form of the composer's
		public bool Is(CityComposer.Form which) => !house && form == which;

		/// The least ground it stands on (m, along its front and back from it)
		public Vector2 Least(Vector2 houseLeast) => house ? houseLeast : CityComposer.Least(form);

		/// The number a feature carries it by (CellFeature.size.y, VillageBuilding)
		public int Code => house ? 1 : (int)form + 2;
	}

	/// One line of a ring's table: for a plot whose chance falls under upTo, the buildings it tries, best first
	[System.Serializable]
	public class FormChain
	{
		public float upTo = 1;
		public BuildingChoice[] tries;
	}

	/// What the plots of one ring out from a place's middle try. The rule whose ring is Otherwise serves every ring without its own
	[System.Serializable]
	public class RingRule
	{
		public const int Otherwise = -1;

		public int ring;
		public FormChain[] chains;

		private static readonly BuildingChoice[] Nothing = new BuildingChoice[0];

		/// What a plot of a ring tries, by its chance (0 to 1): its ring's line, or the line of the rings without their own; nothing
		/// where the table has neither
		public static BuildingChoice[] Tries(RingRule[] rings, int ring, float chance)
		{
			RingRule found = null;
			foreach (RingRule rule in rings ?? new RingRule[0])
			{
				if (rule.ring == ring)
				{
					found = rule;
					break;
				}
				found = rule.ring == Otherwise ? rule : found;
			}
			if (found == null || found.chains == null || found.chains.Length == 0)
			{
				return Nothing;
			}
			foreach (FormChain chain in found.chains)
			{
				if (chance < chain.upTo)
				{
					return chain.tries;
				}
			}
			return found.chains[found.chains.Length - 1].tries;
		}
	}

	/// How a settlement's plots are filled
	public enum PlotLayout
	{
		/// An earth house on every plot that holds one
		HousePerPlot,

		/// By how far out from the middle a plot lies: its ring's table
		ByRing,
	}

	/// One building of a city's middle where its streets leave no plots, and how much bigger than its least it stands
	[System.Serializable]
	public struct DowntownForm
	{
		public CityComposer.Form form;
		public float scale;
	}

	/// A city's middle, its cells streets with no plots between them: the forms tried in order over a grid of spots, each clear of
	/// the others
	[System.Serializable]
	public class DowntownRecipe
	{
		/// The grid of spots tried, and the room kept between two buildings (m)
		public float step = 6, apart = 2;

		public DowntownForm[] forms;
	}

	/// What a settlement of a kind is made of, where its cells have no role of a city's (RecipeTowns)
	[System.Serializable]
	public class SettlementRecipe
	{
		public string name;
		public SettlementKind kind;

		/// The province whose settlements follow it, or none for every province without its own
		public string province;

		public PlotLayout layout;
		public RingRule[] rings;

		/// None for a place whose every cell has plots
		public DowntownRecipe downtown;
	}

	/// One thing done to a city's cell, in its role's order
	public enum CityStep
	{
		Towers,
		Buildings,
		Square,
		Avenues,
		GardenFruit,
		Planting,
		Reeds,
	}

	[System.Serializable]
	public struct RoleStep
	{
		public CityStep step;

		/// Only where the province has its own family of buildings (CityRecipe.families)
		public bool familyOnly;

		/// Planting: the noise a grove grows over (0 to 1; lower, more groves)
		public float threshold;
	}

	/// A quarter's character (Majeric, 2026-11-06: "each quarter its own character"): how many storeys its terraces stand by its
	/// square, how far out from the square they run (by ring), where its building line stands (m), its bays' widest (m), its shares of
	/// shops and workshops by the square, how often a home has balconies, and whether its shops' awnings are sage
	[System.Serializable]
	public class QuarterCharacter
	{
		public string name;
		public int storeys, terraceRings;
		public float line, bay, shops, workshops, balconies;
		public bool sage;
	}

	/// What a city's cell of one role holds: its steps in order
	[System.Serializable]
	public class RoleRecipe
	{
		public CellRole role;
		public RoleStep[] steps;

		/// Its plots build rows to the street (a square's, the civic square's, a quarter's), not a house in a garden
		public bool built;

		/// A civic hall stands beside its square
		public bool hall;

		/// Its own character, or none for the quarter's (CityRecipe.quarters, by its square)
		public QuarterCharacter character;
	}

	/// The towers in the centre's park
	[System.Serializable]
	public class TowerRecipe
	{
		/// Their heights (m), the tallest nearest the middle: as many towers as heights
		public float[] heights = { 200, 170, 150, 135, 120 };

		/// How far apart they stand, the grid of spots tried, and the room kept round a tower and from the paths beyond it (m)
		public float apart = 48, step = 4, margin = 2, pathClear = 2;
	}

	/// How a built cell's plots are filled (Majeric's "blocks and frontages", 2026-11-05): rows along the streets, shared gardens
	/// behind them, houses and allotments at the edge
	[System.Serializable]
	public class BlockRecipe
	{
		/// What a plot tries where it builds no row
		public RingRule[] rings;

		/// The ring whose plots are left as garden now and then, and how often
		public int thinnedRing = 3;
		public float thinned = 0.45f;

		/// The rings that build rows to the street in a built cell, and the outer rings whose houses must face a street or stay garden
		public int rowRings = 2;
		public int[] outerRings = { 3, WorldStreets.GardenHouse };

		/// How often a plot inside a block is allotments rather than lawn, and how much bigger than its least an allotment and any
		/// other building may stand
		public float sharedAllotment = 0.55f, allotmentMost = 2.2f, formMost = 1.7f;

		/// By ring: how far the building line stands back from the street, and how far a building keeps from its plot's sides (m)
		public float[] buildingLine = { 0.3f, 1.2f, 3 };
		public float[] sideGap = { 0.2f, 0.4f, 2.2f };

		/// A passage through a row to the gardens behind (m), and how often a row of two or more has one
		public float passage = 3.5f, passageChance = 0.3f;

		/// How deep a row's building may be and how slim it may go, as shares of its form's least
		public float deepest = 1.4f, slimmest = 0.85f;

		/// Rings under this one take turns between two forms along a row
		public int alternateUnder = 2;

		public bool Outer(int ring) => System.Array.IndexOf(outerRings, ring) >= 0;
	}

	/// The smooth terrace along a frontage (Majeric's concept A, 2026-11-06)
	[System.Serializable]
	public class TerraceRecipe
	{
		/// A bay's narrowest, deepest and shallowest, and the sliver kept at a frontage's ends (m)
		public float narrowest = 7, deepest = 13, shallowest = 9.5f, edge = 0.05f;

		/// How much further back the line stands a ring out (m), the shares of shops and workshops kept a ring out, and the fewest storeys
		public float ringSetback = 0.6f, outerShops = 0.5f, outerWorkshops = 0.8f;
		public int fewestStoreys = 2;
	}

	/// The civic hall: its footprint (m across), the gap between it and its square, and how far past it plots are kept empty
	[System.Serializable]
	public class HallRecipe
	{
		public float size = 24, gap = 1.6f, clear = 4;
	}

	/// A square's furnishing: how wide a square has a fountain, and trees at its corners (m)
	[System.Serializable]
	public class SquareRecipe
	{
		public float fountainFrom = 18, treesFrom = 20;
	}

	/// A green cell's planting, a built cell's avenues and the gardens' fruit trees
	[System.Serializable]
	public class PlantingRecipe
	{
		/// The trees' grid, a grove's size, the meadow's spacing and how far from the water a bank's trees stand (m)
		public float treeStep = 12, groveSize = 26, meadowStep = 3.5f, riverBank = 10;

		/// How far trees keep from a path's edge and from a building (m)
		public float pathClear = 2.5f, buildingClear = 6;

		/// The noise a drift of flowers grows over, how much of a drift flowers, and how much of the rest is tufts of grass
		public float drift = 0.6f, flowers = 0.7f, tufts = 0.3f;

		/// Benches by the paths: the first and the spacing along a path (m), and the most in a cell
		public float benchFirst = 20, benchEvery = 40;
		public int mostBenches = 8;

		/// Reeds: their spacing along a bank (m) and the noise they grow over
		public float reedStep = 2.2f, reedNoise = 0.45f;

		/// Avenues: the spacing, the first tree and the last tree's distance from a street's ends, and how far out from its edge (m)
		public float avenueStep = 11, avenueFirst = 6, avenueLast = 4, avenueOut = 1.3f;

		/// The gardens' fruit trees: how far beside an allotment and behind a house (m)
		public float besideAllotment = 1.8f, behindHouse = 3;
	}

	/// A city laid out by role (CityRoles; RecipeCities)
	[System.Serializable]
	public class CityRecipe
	{
		public string name;

		/// The province whose cities follow it, or none for every province without its own
		public string province;

		/// The provinces whose cities have their own family of buildings so far: the others' are laid out and planted, their buildings held
		public string[] families;

		public RoleRecipe[] roles;

		/// The quarters' characters, a quarter taking one by its square's place among the city's squares
		public QuarterCharacter[] quarters;

		public TowerRecipe towers = new TowerRecipe();
		public BlockRecipe block = new BlockRecipe();
		public TerraceRecipe terrace = new TerraceRecipe();
		public HallRecipe hall = new HallRecipe();
		public SquareRecipe square = new SquareRecipe();
		public PlantingRecipe planting = new PlantingRecipe();

		public RoleRecipe Role(CellRole role)
		{
			foreach (RoleRecipe recipe in roles)
			{
				if (recipe.role == role)
				{
					return recipe;
				}
			}
			return null;
		}

		public bool HasFamily(string which) => System.Array.IndexOf(families, which) >= 0;
	}

	/// What a farmed cell's parcels grow
	public enum CropRule
	{
		/// One of its climate's crops a parcel (FarmlandRecipe.crops)
		ByClimate,

		/// Fruit trees where anything fruits, grass where nothing does
		Orchard,

		/// Grass, with no rows
		Grass,
	}

	/// A farmed cell of one use (Majeric, 2026-11-04: "All farmed land"): the land grades out from the settlements, worked fields,
	/// then pasture, then rough pasture in fewer, bigger enclosures with fewer farms
	[System.Serializable]
	public class FarmRecipe
	{
		public string name;
		public LandUse use;

		/// The province whose farms follow it, or none for every province without its own
		public string province;

		/// The most parcels, and how many times the fields' least ground each takes
		public int mostParcels;
		public float areaFactor = 1;

		/// The share of cells holding a farmstead (Majeric, 2026-11-02: about 60%), and of those holding a second
		public float farmShare = 0.6f, secondFarm = 0.125f;

		/// Its parcels walled whatever the cell's own edges are (rough pasture, as the hill country is)
		public bool walled;

		public CropRule crops;

		/// A greenhouse in the field nearest the first yard, and an orchard by the farmstead
		public bool greenhouse, houseOrchard;
	}

	[System.Serializable]
	public struct BandCrops
	{
		public HumbleAbode.ClimateBand band;
		public FieldCrop[] crops;
	}

	/// The fruits a climate's orchards grow (FarmPlanner.FruitColour's numbers): a cell takes the first or the last; none where it's
	/// too cold for fruit
	[System.Serializable]
	public struct BandFruit
	{
		public HumbleAbode.ClimateBand band;
		public int[] fruits;
	}

	/// What every farmed cell shares: how its ground is parcelled, where its yards go and what its climate grows
	[System.Serializable]
	public class FarmlandRecipe
	{
		/// How far parcels keep from the cell's edges (m): the verge inside its hedge
		public float verge = 7;

		/// The most parcels beside a place and out in the country, the ground each needs at the least (m2), and how far off its
		/// piece's middle a cut may fall (a share of the piece)
		public int nearParcels = 8, farParcels = 4;
		public float parcelArea = 1500, cutJitter = 0.18f;

		/// A yard's side for the room its platform takes, the least room its bank has past it, and how far a second farmstead keeps
		/// from the first beyond their platforms (m)
		public float yardSide = 0.75f, yardBank = 5, farmsApart = 50;

		/// The spots tried along a lane (shares of it), and how far in from it past the yard's own room (m)
		public float[] alongLane = { 0.2f, 0.35f, 0.5f, 0.65f, 0.8f };
		public float[] inFromLane = { 6, 14, 24 };

		/// A house orchard: the fewest parcels a cell has besides, its rows' spacing and how far from the yard's middle it is planted (m)
		public int orchardFewestParcels = 3;
		public float orchardRows = 6.5f, orchardReach = 48;

		/// The most crop plants a cell draws
		public int mostPlants = 14000;

		/// The crops each climate grows, the Landscape scene's; the band of a climate without its own
		public BandCrops[] crops;
		public HumbleAbode.ClimateBand otherwise = HumbleAbode.ClimateBand.Temperate;

		/// The fruit each climate grows, and where a climate has no line
		public BandFruit[] fruit;
		public int[] otherFruit = { 2 };

		public FieldCrop[] Grown(HumbleAbode.ClimateBand band)
		{
			FieldCrop[] instead = null;
			foreach (BandCrops grown in crops)
			{
				if (grown.band == band)
				{
					return grown.crops;
				}
				instead = grown.band == otherwise ? grown.crops : instead;
			}
			return instead;
		}

		public int[] Fruits(HumbleAbode.ClimateBand band)
		{
			foreach (BandFruit grown in fruit)
			{
				if (grown.band == band)
				{
					return grown.fruits;
				}
			}
			return otherFruit;
		}
	}

	/// The rules the recipe planners follow, as data: what a settlement of each kind is made of, what a city's cell of each role
	/// holds, what a farmed cell of each use grows. The planners (RecipeTowns, RecipeCities, RecipeFarms) only read it, ask the claims
	/// and fit what it names to the ground, so a new kind of place is a new recipe here and a province's own is a recipe carrying its
	/// name. The defaults say what TownPlanner, CityPlanner and FarmPlanner do, number for number
	[System.Serializable]
	public class RecipeBook
	{
		/// The least ground the village's earth house stands on (m)
		public Vector2 houseLeast = new Vector2(11, 9.5f);

		public SettlementRecipe[] settlements;
		public CityRecipe[] cities;
		public FarmRecipe[] farms;
		public FarmlandRecipe farmland = new FarmlandRecipe();

		/// The book the planners read. Planners work on other threads: put a whole new book here, never change one being read
		public static RecipeBook Current { get; set; } = Defaults();

		private static bool Any(string province) => string.IsNullOrEmpty(province);

		/// A kind of settlement's recipe: its province's own, or every province's; none for a kind nothing is built for
		public SettlementRecipe Settlement(SettlementKind kind, string province)
		{
			SettlementRecipe general = null;
			foreach (SettlementRecipe recipe in settlements)
			{
				if (recipe.kind != kind)
				{
					continue;
				}
				if (!Any(recipe.province) && recipe.province == province)
				{
					return recipe;
				}
				general = Any(recipe.province) && general == null ? recipe : general;
			}
			return general;
		}

		public CityRecipe City(string province)
		{
			CityRecipe general = null;
			foreach (CityRecipe recipe in cities)
			{
				if (!Any(recipe.province) && recipe.province == province)
				{
					return recipe;
				}
				general = Any(recipe.province) && general == null ? recipe : general;
			}
			return general;
		}

		/// Whether land of a use is farmed anywhere
		public bool Farmed(LandUse use)
		{
			foreach (FarmRecipe recipe in farms)
			{
				if (recipe.use == use)
				{
					return true;
				}
			}
			return false;
		}

		public FarmRecipe Farm(LandUse use, string province)
		{
			FarmRecipe general = null;
			foreach (FarmRecipe recipe in farms)
			{
				if (recipe.use != use)
				{
					continue;
				}
				if (!Any(recipe.province) && recipe.province == province)
				{
					return recipe;
				}
				general = Any(recipe.province) && general == null ? recipe : general;
			}
			return general;
		}

		private static FormChain Try(float upTo, params BuildingChoice[] tries) => new FormChain { upTo = upTo, tries = tries };

		private static RingRule Ring(int ring, params FormChain[] chains) => new RingRule { ring = ring, chains = chains };

		private static RoleStep Step(CityStep step, bool familyOnly = false, float threshold = 0) => new RoleStep { step = step, familyOnly = familyOnly, threshold = threshold };

		/// The first planners' rules, as they stood on 2026-11-21
		public static RecipeBook Defaults()
		{
			const CityComposer.Form Pebble = CityComposer.Form.PebbleTower, Twin = CityComposer.Form.TwinPebble, Market = CityComposer.Form.MarketRow;
			const CityComposer.Form Steps = CityComposer.Form.TerraceSteps, Court = CityComposer.Form.CourtHouse, Town = CityComposer.Form.TownHouse;
			BuildingChoice house = BuildingChoice.House;

			// A city's plots where its cells have no role: its middle pebble towers and market rows, then terraces and courts, town
			// houses, and earth houses at its edge
			RingRule[] cityRings =
			{
				Ring(0, Try(0.22f, Pebble, Market, Town, house), Try(0.32f, Twin, Pebble, Market, Town, house), Try(1, Market, Steps, Town, house)),
				Ring(1, Try(0.3f, Market, Steps, Town, house), Try(0.65f, Steps, Town, house), Try(1, Court, Steps, Town, house)),
				Ring(2, Try(0.6f, Town, house), Try(1, Steps, Town, house)),
				Ring(RingRule.Otherwise, Try(1, house)),
			};
			DowntownRecipe downtown = new DowntownRecipe
			{
				forms = new[]
				{
					new DowntownForm { form = Twin, scale = 1.1f }, new DowntownForm { form = Pebble, scale = 1.25f }, new DowntownForm { form = Market, scale = 1.25f },
					new DowntownForm { form = Steps, scale = 1.25f },
				},
			};
			// A town's: its middle market rows and courts, then terraces and town houses, earth houses beyond
			RingRule[] townRings =
			{
				Ring(0, Try(0.5f, Market, Town, house), Try(0.75f, Court, Town, house), Try(1, Steps, Town, house)),
				Ring(1, Try(0.4f, Steps, Town, house), Try(1, Town, house)),
				Ring(RingRule.Otherwise, Try(0.4f, Town, house), Try(1, house)),
			};

			// A city's quarters by role: by the square market rows, terraces, courts and now and then a pebble tower; then terraces,
			// courts and town houses; then town houses and earth houses; in the gardens an earth house or an allotment
			BlockRecipe block = new BlockRecipe
			{
				rings = new[]
				{
					Ring(0, Try(0.15f, Pebble, Market, house), Try(0.6f, Market, Steps, Town, house), Try(0.8f, Steps, Town, house), Try(1, Court, Steps, Town, house)),
					Ring(1, Try(0.4f, Steps, Town, house), Try(0.65f, Court, Town, house), Try(1, Town, house)),
					Ring(2, Try(0.6f, Town, house), Try(1, house)),
					Ring(WorldStreets.Allotment, Try(1, CityComposer.Form.Allotment)),
					Ring(RingRule.Otherwise, Try(1, house)),
				},
			};
			RoleStep[] builtSquare = { Step(CityStep.Buildings, true), Step(CityStep.Square), Step(CityStep.Avenues) };
			CityRecipe city = new CityRecipe
			{
				name = "City by role",
				families = new[] { "Saltmere", "Carrowmoor", "Appleforth" },
				block = block,
				quarters = new[]
				{
					new QuarterCharacter { name = "Market", storeys = 4, terraceRings = 1, line = 0.3f, bay = 11, shops = 0.6f, workshops = 0.1f, balconies = 0.4f },
					new QuarterCharacter { name = "Makers", storeys = 3, terraceRings = 1, line = 1.5f, bay = 14, shops = 0.15f, workshops = 0.6f, balconies = 0.2f, sage = true },
					new QuarterCharacter { name = "Learning", storeys = 5, terraceRings = 2, line = 2.5f, bay = 12, shops = 0.15f, workshops = 0.05f, balconies = 0.9f },
					new QuarterCharacter { name = "Harbour", storeys = 3, terraceRings = 2, line = 0.6f, bay = 9, shops = 0.35f, workshops = 0.25f, balconies = 0.6f },
				},
				roles = new[]
				{
					new RoleRecipe { role = CellRole.Towers, steps = new[] { Step(CityStep.Towers, true), Step(CityStep.Planting, false, 0.55f) } },
					new RoleRecipe { role = CellRole.Park, steps = new[] { Step(CityStep.Planting, false, 0.5f), Step(CityStep.Reeds) } },
					new RoleRecipe { role = CellRole.Water, steps = new[] { Step(CityStep.Planting, false, 0.55f), Step(CityStep.Reeds) } },
					new RoleRecipe { role = CellRole.Square, built = true, steps = builtSquare },
					new RoleRecipe
					{
						role = CellRole.Civic, built = true, hall = true, steps = builtSquare,
						character = new QuarterCharacter { name = "Civic", storeys = 5, terraceRings = 1, line = 0.3f, bay = 11, shops = 0.55f, workshops = 0.05f, balconies = 0.5f },
					},
					new RoleRecipe { role = CellRole.Quarter, built = true, steps = new[] { Step(CityStep.Buildings, true), Step(CityStep.Avenues) } },
					new RoleRecipe { role = CellRole.Gardens, steps = new[] { Step(CityStep.Buildings, true), Step(CityStep.Avenues), Step(CityStep.GardenFruit) } },
				},
			};

			List<BandCrops> crops = new List<BandCrops>
			{
				new BandCrops { band = HumbleAbode.ClimateBand.Polar, crops = new[] { FieldCrop.Greens, FieldCrop.Kale, FieldCrop.Fallow } },
				new BandCrops { band = HumbleAbode.ClimateBand.Boreal, crops = new[] { FieldCrop.Greens, FieldCrop.Kale, FieldCrop.Ploughed, FieldCrop.Fallow } },
				new BandCrops
				{
					band = HumbleAbode.ClimateBand.Temperate,
					crops = new[] { FieldCrop.Greens, FieldCrop.Kale, FieldCrop.Wheat, FieldCrop.Pumpkins, FieldCrop.Lavender, FieldCrop.Ploughed },
				},
				new BandCrops { band = HumbleAbode.ClimateBand.Warm, crops = new[] { FieldCrop.Tomatoes, FieldCrop.Sunflowers, FieldCrop.Wheat, FieldCrop.Lavender, FieldCrop.Greens } },
				new BandCrops { band = HumbleAbode.ClimateBand.Tropical, crops = new[] { FieldCrop.Pumpkins, FieldCrop.Tomatoes, FieldCrop.Greens, FieldCrop.Kale } },
			};
			return new RecipeBook
			{
				settlements = new[]
				{
					new SettlementRecipe { name = "Village", kind = SettlementKind.Village, layout = PlotLayout.HousePerPlot },
					new SettlementRecipe { name = "Town", kind = SettlementKind.Town, layout = PlotLayout.ByRing, rings = townRings },
					new SettlementRecipe { name = "City", kind = SettlementKind.City, layout = PlotLayout.ByRing, rings = cityRings, downtown = downtown },
					new SettlementRecipe { name = "Capital", kind = SettlementKind.Capital, layout = PlotLayout.ByRing, rings = cityRings, downtown = downtown },
				},
				cities = new[] { city },
				farms = new[]
				{
					new FarmRecipe { name = "Worked fields", use = LandUse.Fields, mostParcels = 8, crops = CropRule.ByClimate, greenhouse = true, houseOrchard = true },
					new FarmRecipe { name = "Orchards", use = LandUse.Orchards, mostParcels = 8, crops = CropRule.Orchard },
					new FarmRecipe { name = "Pasture", use = LandUse.Pasture, mostParcels = 3, areaFactor = 3, crops = CropRule.Grass },
					new FarmRecipe { name = "Rough pasture", use = LandUse.RoughPasture, mostParcels = 2, areaFactor = 6, farmShare = 0.6f * 0.4f, walled = true, crops = CropRule.Grass },
				},
				farmland = new FarmlandRecipe
				{
					crops = crops.ToArray(),
					fruit = new[]
					{
						new BandFruit { band = HumbleAbode.ClimateBand.Polar, fruits = new int[0] }, new BandFruit { band = HumbleAbode.ClimateBand.Boreal, fruits = new[] { 0 } },
						new BandFruit { band = HumbleAbode.ClimateBand.Temperate, fruits = new[] { 0, 1 } }, new BandFruit { band = HumbleAbode.ClimateBand.Warm, fruits = new[] { 2, 3 } },
					},
				},
			};
		}
	}
}
