using System;
using System.Collections.Generic;
using UnityEngine;

namespace FairWeather.Generation
{
	/// Every generator's settings, one section per node. Change a section and that node (and what depends on it)
	/// shows as stale in the Fair Weather Generator window.
	public class GenerationSettings : ScriptableObject
	{
		public LandUseSettings landUse = new();
		public TerrainSettings terrain = new();
		public NetworkSettings networks = new();
		public ParcelSettings parcels = new();
		public BuildingSettings buildings = new();
		public PropSettings props = new();
		public SurfaceSettings surface = new();
		public EcologySettings ecology = new();

		[Serializable]
		public class LandUseSettings
		{
			[Tooltip("Lloyd relaxation passes: evens out the cells")]
			[Range(0, 6)] public int lloydIterations = 3;
			[Tooltip("How far the sites stray from an even grid before relaxing, 0 to 1")]
			[Range(0, 1)] public float jitter = 0.8f;
			[Tooltip("Sample spacing when measuring the cells (metres)")]
			public float rasterStep = 5;
			[Tooltip("How far city centres stray from even spacing, as a share of the spacing")]
			[Range(0, 0.4f)] public float cityJitter = 0.12f;
			[Tooltip("A lake is within reach of a city this many cells away")]
			public int lakeReach = 3;
			public int cellsPerMassif = 2;
			[Tooltip("Massifs: height (metres; the walls are 160 m, the tallest may top them), radius across the ring, how far their peak stands from the wall, and how much longer they are along the ring")]
			public Vector2 peakHeight = new(110, 190);
			public Vector2 peakRadius = new(115, 135);
			public float peakFromWall = 32;
			public Vector2 peakStretch = new(1.5f, 2.2f);
			[Tooltip("Lakes: radius across the ring (the bank's width caps it), and how much longer they are along the ring")]
			public Vector2 lakeRadius = new(42, 62);
			public Vector2 lakeStretch = new(1.8f, 3f);
			[Tooltip("Landing pads on the stations' roofs: radius (metres)")]
			public float padRadius = 28;
			public Vector2 lakeDepth = new(4, 8);
			[Tooltip("Walking speed for the stories' walking times (metres a minute)")]
			public float walkSpeed = 80;
		}

		[Serializable]
		public class NetworkSettings
		{
			[Header("Monorail and stations")]
			public float archSpacing = 50;
			public float deckLength = 80;
			public float haltDeckLength = 80;
			public float deckWidth = 20;
			[Tooltip("Station ramps run along each bank this far from the canal's centre line")]
			public float rampA = 52;
			[Tooltip("Metres of ramp per metre of rise (12: 1 in 12)")]
			public float rampRun = 12;
			public float rampWidth = 5;

			[Header("Crossings")]
			public float footbridgeCity = 250;
			public float footbridgeSuburb = 400;
			public float footbridgeCountry = 900;
			public float footbridgeWild = 1500;
			public float footbridgeWidth = 6;

			[Header("Paths (no roads: every way is for people on foot and small, slow shuttles)")]
			[Tooltip("The main promenade runs down the middle of each bank, this far from the canal's centre line")]
			public float mainStreetA = 115;
			public float cityStreetWidth = 6;
			public float suburbStreetWidth = 4.5f;
			public float crossStreetWidth = 4;
			[Tooltip("Cross streets every so far along a city (a block; its mid-block walk halves it)")]
			public Vector2 blockLength = new(80, 115);
			public float walkwayWidth = 3;
			public float skywalkWidth = 4;
			[Tooltip("The skywalk's legs: above the garden strip by the promenade, and along the main street's verge")]
			public float skywalkInner = 46;
			public float skywalkOuter = 107;
			public float skywalkWander = 2;
			public float stairWidth = 2.5f;
			[Tooltip("How far the avenue wanders through the suburbs, and the lanes through the country (metres)")]
			public float suburbWander = 9;
			public float laneWander = 16;
			public Vector2 closeSpacing = new(70, 95);
			public Vector2 closeLength = new(38, 55);
			public float closeWidth = 3.5f;
			public float closeCircle = 8;

			[Header("Country")]
			public float laneWidth = 3.5f;
			public float trackWidth = 3;
			public float padRoadWidth = 4;
			public float pathWidth = 2.5f;
			[Tooltip("Trails avoid grades steeper than this (rise over run)")]
			public float trailGrade = 0.15f;
			public float mountainGrade = 0.2f;
			[Range(0, 2)] public float trailWander = 0.6f;
		}

		[Serializable]
		public class ParcelSettings
		{
			[Tooltip("Gap between neighbouring plots (metres)")]
			public Vector2 plotGap = new(4, 9);
			[Tooltip("Plots keep this far from the edge of any way")]
			public float wayMargin = 2;
			[Header("Suburbs")]
			public Vector2 villaLength = new(18, 24);
			public Vector2 villaDepth = new(20, 26);
			public float frontGarden = 6;
			[Range(0, 1)] public float terraceShare = 0.3f;
			[Range(0, 1)] public float crescentShare = 0.35f;
			[Header("Country")]
			public Vector2Int homesteadsPerCell = new(1, 3);
			public float homesteadSpacing = 90;
			[Header("The machine beneath (chances per cell)")]
			[Range(0, 1)] public float hatchChance = 0.45f;
			[Range(0, 1)] public float processorChance = 0.25f;
			[Range(0, 1)] public float ventChance = 0.2f;
			[Range(0, 1)] public float pylonChance = 0.12f;
			[Range(0, 1)] public float monitorChance = 0.2f;
		}

		[Serializable]
		public class BuildingSettings
		{
			[Tooltip("Floors of the towers by the canal, and of those against the wall (taller, looming over the city)")]
			public Vector2 canalSideFloors = new(9, 16);
			public Vector2 wallSideFloors = new(13, 24);
			public Vector2Int midRiseFloors = new(4, 6);
			[Tooltip("The needle towers' height (metres)")]
			public Vector2 needleHeight = new(80, 105);
			[Tooltip("Towers are tallest at the station, stepping down to this share of their height at the city's edge, this far away (metres)")]
			[Range(0.2f, 1)] public float edgeHeight = 0.5f;
			public float coreReach = 280;
			public float frontGarden = 4;
			[Tooltip("Floor area a person lives in, and a job takes (square metres, gross)")]
			public float homeArea = 40;
			public float jobArea = 18;
			[Tooltip("Share of the people who work: a town keeps at least this many jobs per resident")]
			[Range(0, 1)] public float workingShare = 0.5f;
		}

		[Serializable]
		public class PropSettings
		{
			[Tooltip("Lamps every so far along the ways (metres; 0: none)")]
			public float cityLamps = 22;
			public float suburbLamps = 30;
			public float laneLamps = 70;
			public float parkLamps = 40;
			[Tooltip("Benches every so far along the walkways and park and lake paths, and the promenade")]
			public float walkBenches = 45;
			public float parkBenches = 50;
			public float promenadeBenches = 36;
			[Tooltip("Boats moored along the city and suburb quays, one every so far (metres)")]
			public Vector2 mooringSpacing = new(35, 120);
			[Range(0, 1)] public float sailShare = 0.35f;
			public int sailsPerLake = 3;
			public float fallWidth = 4;
			[Tooltip("Shuttle stops along the promenades and avenues, and picnic tables along the park and woodland paths (metres apart)")]
			public float shuttleStops = 350;
			public float picnicTables = 90;
			[Tooltip("Hedge pieces along the town paths, one every so far (metres; each is 6 m long)")]
			public float hedgeSpacing = 6.5f;
			[Tooltip("Kiosk pods along the city promenades, one every so far (metres)")]
			public float promenadePods = 160;
		}

		[Serializable]
		public class TerrainSettings
		{
			[Header("Rolling hills")]
			public int hillCount = 90;
			public Vector2 hillHeight = new(4, 16);
			public Vector2 hillRadius = new(35, 100);
			[Tooltip("No hill rises higher than this (metres)")]
			public float hillCap = 24;
			[Tooltip("The lawns are flat out to here from the canal's centre line (the paths and the street lamps)")]
			public float flatTo = 52;
			[Tooltip("... and roll fully from here")]
			public float rollFrom = 88;

			[Header("Mountains")]
			[Tooltip("Crag size: the scale of the ridged detail on the peaks (metres)")]
			public float cragScale = 45;
			[Range(0, 1)] public float cragStrength = 0.35f;
			[Tooltip("The foothills round each massif, as a share of its height")]
			[Range(0, 0.4f)] public float foothills = 0.16f;
			[Tooltip("Where the ground meets the wall it stays below this height (the walls are 160 m)")]
			public float wallTop = 150;

			[Header("Canal")]
			public float canalDepth = 6;
			[Tooltip("Height of the quay wall, from the path down to the water's edge")]
			public float quayDrop = 1.6f;

			[Header("Land use")]
			[Tooltip("How strongly the ground rolls in each use, 0 (flat) to 1 (the full rolling hills)")]
			public List<UseRoll> roll = DefaultRoll();
			[Tooltip("Width of the soft blend across cell borders (metres)")]
			public float blendWidth = 30;

			[Header("Falls and lakes")]
			public float gullyWidth = 7;
			public float gullyDepth = 3;
			[Range(0, 1)] public float islandChance = 0.6f;

			[Header("Level ground")]
			[Tooltip("Radius of the level ground round the ship's landing pad")]
			public float padClearing = 75;
			[Tooltip("... and round the other landing pads")]
			public float depotClearing = 45;

			public float Roll(LandUse.Use use) => roll.Find(r => r.use == use)?.roll ?? 1;

			private static List<UseRoll> DefaultRoll() => new()
			{
				new UseRoll { use = LandUse.Use.Forest, roll = 1 },
				new UseRoll { use = LandUse.Use.City, roll = 0.08f },
				new UseRoll { use = LandUse.Use.Suburb, roll = 0.3f },
				new UseRoll { use = LandUse.Use.Farmland, roll = 0.12f },
				new UseRoll { use = LandUse.Use.Rural, roll = 0.55f },
				new UseRoll { use = LandUse.Use.Lake, roll = 0.45f },
				new UseRoll { use = LandUse.Use.Mountain, roll = 1 },
				new UseRoll { use = LandUse.Use.Parkland, roll = 0.5f },
			};
		}

		[Serializable]
		public class UseRoll
		{
			public LandUse.Use use;
			[Range(0, 1.5f)] public float roll = 1;
		}

		[Serializable]
		public class SurfaceSettings
		{
			public Color grass = new(0.435f, 0.659f, 0.290f);
			public Color darkGrass = new(0.306f, 0.541f, 0.227f);
			public Color path = new(0.902f, 0.863f, 0.765f);
			public Color canalBed = new(0.55f, 0.50f, 0.38f);
			public Color shore = new(0.80f, 0.74f, 0.58f);
			public Color rock = new(0.55f, 0.55f, 0.52f);
			[Tooltip("The reedy meadow at the lakes' margins")]
			public Color wetland = new(0.56f, 0.62f, 0.33f);
			[Tooltip("Mown lawns in cities and suburbs")]
			public Color lawn = new(0.47f, 0.69f, 0.31f);
			[Tooltip("Meadows in parkland and the country round the homesteads")]
			public Color meadow = new(0.53f, 0.69f, 0.30f);
			[Tooltip("The ways on the ground, by kind: walkways and streets (stone), lanes (gravel), tracks (earth), paths")]
			public Color stone = new(0.84f, 0.80f, 0.71f);
			public Color gravel = new(0.76f, 0.71f, 0.60f);
			public Color earth = new(0.60f, 0.50f, 0.37f);
			public Color footpath = new(0.80f, 0.74f, 0.60f);
			[Tooltip("Aprons round the hangars and depots, and the playgrounds' sand")]
			public Color apron = new(0.70f, 0.70f, 0.68f);
			public Color sand = new(0.88f, 0.80f, 0.60f);
			[Tooltip("Sports fields' turf")]
			public Color pitch = new(0.34f, 0.62f, 0.25f);
			[Tooltip("Farmland strips, each one crop: planted in rows along the strip, its leaves dappled, with a hint of what it " +
			         "grows (orange for pumpkins). At most 8 (the terrain shader's slots)")]
			public List<CropKind> cropKinds = CropKind.Defaults();
			[Tooltip("Bare soil between the crop rows")]
			public Color soil = new(0.40f, 0.30f, 0.20f);
			[Tooltip("Paths and tracks: dappled between these, like the grass")]
			public Color pathGrey = new(0.66f, 0.64f, 0.60f);
			public Color pathBrown = new(0.56f, 0.45f, 0.32f);
			[Tooltip("Slopes steeper than this (degrees) begin to show rock")]
			public float rockFrom = 28;
			public float rockFull = 40;
			[Range(0, 0.2f)] public float variation = 0.06f;
			[Tooltip("Flat-shaded facets (low-poly) rather than smooth")]
			public bool flatShaded = true;
		}
	
		[Serializable]
		public class Weighted
		{
			public string name;
			public float weight = 1;
		}

		[Serializable]
		public class Species
		{
			public string name;
			[Tooltip("CC0 model files, one picked per plant")]
			public List<string> models = new();
			[Tooltip("Height range, metres")]
			public Vector2 height = new(10, 14);
			[Tooltip("Trunk collider radius as a fraction of height (0: no collider)")]
			public float trunkRadius;
			[Tooltip("Sunk this far into the ground, metres")]
			public float sink = 0.2f;
			[Tooltip("Far stand-in shape: Blob, Cone or Rock")]
			public string shape = "Blob";
			[Tooltip("Recolour the leaves (alpha 0: keep the model's colours), e.g. blossom")]
			public Color leafTint = new(0, 0, 0, 0);
		}

		[Serializable]
		public class CropKind
		{
			public string name;
			public Color leaf;
			[Tooltip("The crop itself, glimpsed among the leaves (pumpkins, tomatoes, flowers)")]
			public Color fruit;
			[Range(0, 1)] public float fruitAmount;
			[Tooltip("Metres between rows")]
			public float rowSpacing = 1.4f;
			[Tooltip("Share of each row's width the plants cover")]
			[Range(0, 1)] public float cover = 0.6f;

			public static List<CropKind> Defaults() => new()
			{
				new CropKind { name = "Wheat", leaf = new Color(0.84f, 0.72f, 0.36f), fruit = new Color(0.95f, 0.85f, 0.50f), fruitAmount = 0.3f, rowSpacing = 0.8f, cover = 0.85f },
				new CropKind { name = "Pumpkins", leaf = new Color(0.30f, 0.50f, 0.20f), fruit = new Color(0.95f, 0.52f, 0.10f), fruitAmount = 0.35f, rowSpacing = 2.2f, cover = 0.7f },
				new CropKind { name = "Lettuce", leaf = new Color(0.50f, 0.74f, 0.28f), fruit = new Color(0.62f, 0.82f, 0.36f), fruitAmount = 0.2f, rowSpacing = 1.0f, cover = 0.55f },
				new CropKind { name = "Tomatoes", leaf = new Color(0.24f, 0.44f, 0.18f), fruit = new Color(0.86f, 0.16f, 0.10f), fruitAmount = 0.25f, rowSpacing = 1.6f, cover = 0.55f },
				new CropKind { name = "Lavender", leaf = new Color(0.44f, 0.50f, 0.40f), fruit = new Color(0.56f, 0.42f, 0.78f), fruitAmount = 0.6f, rowSpacing = 1.5f, cover = 0.6f },
				new CropKind { name = "Sunflowers", leaf = new Color(0.30f, 0.50f, 0.20f), fruit = new Color(1.00f, 0.82f, 0.10f), fruitAmount = 0.45f, rowSpacing = 1.2f, cover = 0.6f },
				new CropKind { name = "Kale", leaf = new Color(0.30f, 0.48f, 0.42f), fruit = new Color(0.42f, 0.56f, 0.52f), fruitAmount = 0.3f, rowSpacing = 1.1f, cover = 0.65f },
				new CropKind { name = "Tilth", leaf = new Color(0.46f, 0.35f, 0.24f), fruit = new Color(0.52f, 0.40f, 0.28f), fruitAmount = 0.2f, rowSpacing = 0.9f, cover = 0.5f },
			};
		}

		[Serializable]
		public class GroveRecipe
		{
			public LandUse.Use use;
			[Range(0, 1)] public float chance = 0.5f;
			public Vector2 radius = new(10, 30);
			[Range(0, 1)] public float density = 0.85f;
		}

		[Serializable]
		public class Community
		{
			public LandUse.Use use;
			[Range(0, 1)] public float density = 0.5f;
			[Range(0, 1)] public float undergrowth = 0.05f;
			public List<Weighted> treeMix = new();
			public List<Weighted> undergrowthMix = new();
		}

		[Serializable]
		public class EcologySettings
		{
			[Tooltip("Tree grid cell, metres: at most one tree per cell (5 m: 400 per hectare at full density)")]
			public float treeCell = 5;
			public float shrubCell = 3;
			public float maxTreeSlope = 38;
			[Header("Groves (natural woodland comes up in patches)")]
			[Tooltip("Grove seeds sit on a loose grid this far apart (metres)")]
			public float groveSpacing = 55;
			[Tooltip("Per use: the chance of a grove round each seed, its radius (metres) and its core's density")]
			public List<GroveRecipe> groves = DefaultGroves();
			[Tooltip("Groves out in the open meadows, as a share of the chance elsewhere")]
			[Range(0, 1)] public float meadowGroves = 0.15f;
			[Tooltip("Seedlings just beyond a grove's edge (density)")]
			[Range(0, 0.3f)] public float seedlings = 0.07f;
			[Tooltip("Share of a grove's trees of its dominant species")]
			[Range(0, 1)] public float groveDominance = 0.8f;
			[Tooltip("Bushes round a grove's edge (density in the edge band)")]
			[Range(0, 1)] public float groveEdgeShrubs = 0.3f;

			[Header("Planted by people (following geometry)")]
			public float circuitTreeSpacing = 12;
			public float shoreWillowSpacing = 16;
			public float hedgeTreeSpacing = 11;
			[Tooltip("Rings of trees round the clearings (pavilions, sculptures, shelters): this far beyond their plots")]
			public float clearingRing = 8;

			public GroveRecipe Recipe(LandUse.Use use) => groves.Find(g => g.use == use);

			private static List<GroveRecipe> DefaultGroves() => new()
			{
				new GroveRecipe { use = LandUse.Use.Forest, chance = 0.92f, radius = new Vector2(22, 42), density = 0.9f },
				new GroveRecipe { use = LandUse.Use.Mountain, chance = 0.75f, radius = new Vector2(16, 30), density = 0.85f },
				new GroveRecipe { use = LandUse.Use.Lake, chance = 0.45f, radius = new Vector2(10, 20), density = 0.8f },
				new GroveRecipe { use = LandUse.Use.Parkland, chance = 0.25f, radius = new Vector2(8, 16), density = 0.8f },
				new GroveRecipe { use = LandUse.Use.Rural, chance = 0.3f, radius = new Vector2(8, 18), density = 0.8f },
			};

			[Header("Meadows")]
			[Tooltip("The groves-and-meadows pattern: its scale (metres), the share left open (noise over the threshold is meadow), and how crisp the groves' edges are")]
			public float meadowScale = 230;
			[Range(0.3f, 0.7f)] public float meadowThreshold = 0.47f;
			[Range(0.01f, 0.2f)] public float meadowEdge = 0.05f;
			[Tooltip("Undergrowth out in the meadows, as a share of its density in the groves")]
			[Range(0, 1)] public float meadowShrubs = 0.12f;

			[Header("Transitions")]
			[Tooltip("Communities blend across cell borders over this width (metres): forest thins through woodland to meadow")]
			public float transitionWidth = 45;
			[Tooltip("Clearings in the deep woods: their size (metres) and how rare (noise threshold, higher is rarer)")]
			public float clearingScale = 110;
			[Range(0.5f, 0.9f)] public float clearingThreshold = 0.7f;
			[Tooltip("Lakes' margins: a meadow and reed band out to this share of the lake's radius beyond its shore")]
			public float lakeMargin = 0.45f;
			public float marginPlants = 0.25f;
			[Tooltip("Scattered rocks towards the mountains' feet")]
			public float footRocks = 0.12f;
			[Tooltip("Weekend woods are this much thinner than the deep woods: glades for picnics")]
			[Range(0, 1)] public float weekendThinning = 0.75f;
			[Tooltip("Size of the groves and glades, metres")]
			public float clumpScale = 70;
			[Range(0, 1)] public float clumpStrength = 0.65f;
			[Tooltip("On mountains, trees thin out above this height, metres")]
			public float treeline = 45;
			[Tooltip("Pines take over above this height, metres")]
			public float pineAbove = 30;
			[Range(0, 1)] public float willowByWater = 0.7f;
			public float orchardSpacing = 9;
			public float padClearing = 60;
			[Tooltip("Keep trees and shrubs this far from any way (metres)")]
			public float treeClearance = 2.5f;
			public float shrubClearance = 0.8f;
			public float streetTreeSpacing = 12;
			[Tooltip("Plants on the buildings' terraces and roofs: small trees (scaled down), and shrubs")]
			public List<Weighted> terraceTrees = W("Blossom", 3, "Common", 2, "Birch", 1);
			public List<Weighted> terraceShrubs = W("Bush", 3, "BerryBush", 1, "Plant", 2);
			[Tooltip("Street trees stand this far out from the edge of the way")]
			public float streetTreeOffset = 2.5f;
			public float depotClearing = 40;
			public List<Species> species = DefaultSpecies();
			public List<Community> communities = DefaultCommunities();

			public Community Community(LandUse.Use use) => communities.Find(c => c.use == use) ?? communities[0];

			private const string Nature = "Assets/CC0Assets/FBX/";
			private const string Crops = "Assets/CC0Assets/Nature Crops Pack - Jan 2020/FBX/";

			private static Species S(string name, string folder, string pattern, int count, float h0, float h1, float trunk, string shape, float sink = 0.2f)
			{
				Species species = new Species { name = name, height = new Vector2(h0, h1), trunkRadius = trunk, shape = shape, sink = sink };
				for (int i = 1; i <= count; i++)
				{
					species.models.Add(folder + string.Format(pattern, i) + ".fbx");
				}
				if (count == 0)
				{
					species.models.Add(folder + pattern + ".fbx");
				}
				return species;
			}

			/// The first flowering cactus's file is named in the singular (CactusFlower_1)
			private static Species Flowering(Species species)
			{
				species.models[0] = species.models[0].Replace("CactusFlowers_1", "CactusFlower_1");
				return species;
			}

			private static Species Tinted(Species species, Color tint)
			{
				species.leafTint = tint;
				return species;
			}

			private static List<Species> DefaultSpecies() => new()
			{
				S("Common", Nature, "CommonTree_{0}", 5, 10, 14, 0.035f, "Blob"),
				S("CommonAutumn", Nature, "CommonTree_Autumn_{0}", 5, 10, 14, 0.035f, "Blob"),
				S("Birch", Nature, "BirchTree_{0}", 5, 12, 17, 0.022f, "Blob"),
				S("BirchAutumn", Nature, "BirchTree_Autumn_{0}", 5, 12, 17, 0.022f, "Blob"),
				S("Pine", Nature, "PineTree_{0}", 5, 13, 20, 0.03f, "Cone"),
				S("Willow", Nature, "Willow_{0}", 5, 9, 13, 0.045f, "Blob"),
				Tinted(S("Blossom", Nature, "CommonTree_{0}", 5, 7, 10, 0.035f, "Blob"), new Color(0.96f, 0.66f, 0.78f)),
				S("Apple", Crops, "Apple_4", 0, 5, 7, 0.04f, "Blob"),
				S("Orange", Crops, "Orange_4", 0, 5, 7, 0.04f, "Blob"),
				S("Bush", Nature, "Bush_{0}", 2, 1.2f, 2.4f, 0, "Rock"),
				S("BerryBush", Nature, "BushBerries_{0}", 2, 1.2f, 2.2f, 0, "Rock"),
				S("Rock", Nature, "Rock_{0}", 7, 0.8f, 2.8f, 0.3f, "Rock", 0.3f),
				S("MossRock", Nature, "Rock_Moss_{0}", 7, 0.8f, 2.4f, 0.3f, "Rock", 0.3f),
				S("Stump", Nature, "TreeStump", 0, 0.6f, 1.0f, 0.4f, "Rock"),
				S("Log", Nature, "WoodLog_Moss", 0, 0.6f, 0.9f, 0, "Rock", 0.1f),
				S("Plant", Nature, "Plant_{0}", 5, 0.6f, 1.4f, 0, "Rock", 0.05f),
				// Warm and tropical plants for Humble Abode's climate bands (not used on Fair Weather)
				S("Palm", Nature, "PalmTree_{0}", 4, 9, 15, 0.025f, "Cone"),
				S("Cactus", Nature, "Cactus_{0}", 5, 1.2f, 3.5f, 0.12f, "Cone", 0.1f),
				Flowering(S("CactusFlowers", Nature, "CactusFlowers_{0}", 5, 1, 2.5f, 0.12f, "Cone", 0.1f)),
			};

			private static List<Weighted> W(params object[] pairs)
			{
				List<Weighted> list = new List<Weighted>();
				for (int i = 0; i < pairs.Length; i += 2)
				{
					list.Add(new Weighted { name = (string)pairs[i], weight = Convert.ToSingle(pairs[i + 1]) });
				}
				return list;
			}

			private static List<Community> DefaultCommunities() => new()
			{
				new Community { use = LandUse.Use.Forest, density = 0.85f, undergrowth = 0.12f,
					treeMix = W("Common", 4, "Birch", 2, "Pine", 1, "CommonAutumn", 0.5f),
					undergrowthMix = W("Bush", 3, "BerryBush", 1, "MossRock", 1, "Stump", 1, "Log", 1, "Plant", 1) },
				new Community { use = LandUse.Use.City, density = 0.05f, undergrowth = 0.02f,
					treeMix = W("Blossom", 3, "Common", 1, "Birch", 1), undergrowthMix = W("Bush", 1, "Plant", 1) },
				new Community { use = LandUse.Use.Suburb, density = 0.12f, undergrowth = 0.05f,
					treeMix = W("Common", 2, "Blossom", 2, "Birch", 1, "Apple", 1), undergrowthMix = W("Bush", 2, "BerryBush", 1, "Plant", 2) },
				new Community { use = LandUse.Use.Farmland, density = 0.03f, undergrowth = 0.02f,
					treeMix = W("Common", 1, "Willow", 0.5f), undergrowthMix = W("Bush", 3) },
				new Community { use = LandUse.Use.Rural, density = 0.15f, undergrowth = 0.04f,
					treeMix = W("Common", 2, "Birch", 1, "Apple", 1, "CommonAutumn", 1), undergrowthMix = W("Bush", 2, "BerryBush", 1, "Rock", 1) },
				new Community { use = LandUse.Use.Lake, density = 0.3f, undergrowth = 0.06f,
					treeMix = W("Birch", 3, "Common", 2, "Willow", 2, "BirchAutumn", 0.5f), undergrowthMix = W("Bush", 2, "Plant", 2, "MossRock", 1) },
				new Community { use = LandUse.Use.Mountain, density = 0.55f, undergrowth = 0.1f,
					treeMix = W("Pine", 5, "Birch", 1), undergrowthMix = W("Rock", 2, "MossRock", 2, "Bush", 1) },
				new Community { use = LandUse.Use.Parkland, density = 0.1f, undergrowth = 0.03f,
					treeMix = W("Common", 3, "Birch", 1, "Blossom", 1, "CommonAutumn", 1, "BirchAutumn", 0.5f), undergrowthMix = W("Bush", 3, "Plant", 2) },
			};
		}
	}
}
