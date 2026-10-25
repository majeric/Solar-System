using System.Collections.Generic;
using System.Linq;
using HumbleAbode;
using UnityEngine;

namespace World
{
	/// Every structure, part, prop and plant the landscape scene and its graphs can make, for the world builder's
	/// building, farm and forest builders to draw from (Majeric, 2026-10-22: "use all of the existing structures in
	/// Landscape and then add more"). Sizes are rough, for choosing; the graphs decide the real ones. What the kit
	/// lacks per province and per farm type is in docs/world-kit.md.
	public static class KitCatalogue
	{
		private const string G = "Assets/GeometryNodes/";
		private const string Homes = G + "Buildings/Homes/";
		private const string Civic = G + "Buildings/Civic/";
		private const string Town = G + "Buildings/Town/";
		private const string Land = G + "Landscape/Graphs/";
		private const string Marks = G + "Landmarks/";
		private const string City = G + "City/";
		private const string Props = G + "Props/";
		private const string Wild = G + "Wild/";
		private const string Water = G + "Water/";
		private const string Village = G + "Village/";
		private const string TreeDir = G + "Trees/";
		private const string Bushes = G + "Bushes/";
		private const string Crop_ = G + "World/Crops/";
		private const string Ruins = "Assets/Resources/HumbleAbode/Ruins/";
		private const string IND = G + "World/Industry/";

		private const string Plot = "Region, Seed, Paths";
		private const string Plant = "Seed, Colour";
		private const string Unit = "Colour (unit kit, scaled by its placer)";

		private const KitCategory Dwelling = KitCategory.Dwelling, CivicC = KitCategory.Civic, Shop = KitCategory.Shop, Farm = KitCategory.FarmBuilding,
			Industry = KitCategory.Industry, Energy = KitCategory.Energy, Transit = KitCategory.Transit, WaterF = KitCategory.WaterFeature,
			Bound = KitCategory.Boundary, Street = KitCategory.StreetProp, TreeC = KitCategory.Tree, Shrub = KitCategory.Shrub, Crop = KitCategory.Crop,
			Ground = KitCategory.GroundCover, Part = KitCategory.Part, Ruin = KitCategory.Ruin, Place = KitCategory.Place;

		private const KitSource Asset = KitSource.GraphAsset, Builder = KitSource.GraphBuilder, Code = KitSource.CodeBuilt, Proto = KitSource.Prototype;

		private const KitBands Trop = KitBands.Tropical, Warm = KitBands.Warm, Temp = KitBands.Temperate, Bor = KitBands.Boreal, Pol = KitBands.Polar,
			AnyBand = KitBands.All, Mild = Trop | Warm | Temp, NotPolar = Trop | Warm | Temp | Bor, Cool = Temp | Bor | Pol;

		private const KitBiomes Rain = KitBiomes.Rainforest, Mangrove = KitBiomes.Mangrove, Savanna = KitBiomes.Savanna, Scrub = KitBiomes.DryScrub,
			Olive = KitBiomes.OliveCountry, Broad = KitBiomes.Broadleaf, Meadow = KitBiomes.Meadow, Heath = KitBiomes.Heath, Conifer = KitBiomes.Conifer,
			Bog = KitBiomes.Bog, Tundra = KitBiomes.Tundra, Ice = KitBiomes.Ice, Coast = KitBiomes.Coast, Wet = KitBiomes.Wetland,
			Mount = KitBiomes.Mountain, Grass = KitBiomes.Grassland, Settled = KitBiomes.Settled, AnyBiome = KitBiomes.All;

		private const KitProvinces Dry = KitProvinces.Dryfield, Salt = KitProvinces.Saltmere, Thw = KitProvinces.Thwaite, Carr = KitProvinces.Carrowmoor,
			Apple = KitProvinces.Appleforth, Wint = KitProvinces.Wintermarch, FW = KitProvinces.FairWeather, HA = KitProvinces.HumbleAbode,
			AnyWhere = KitProvinces.All;

		private const KitUses NoUse = KitUses.None;

		/// Every piece, in families
		public static readonly IReadOnlyList<KitItem> All = new[]
		{
			// ---- Homes (HomesGraphs): TownGrammar's forms as For Each Region bodies
			K("Terrace Row", Dwelling, Asset, Homes + "Terrace Row.asset", 32, 16, 12, Plot, Warm | Temp | Bor, Settled, Salt | Apple | FW, NoUse, false, "curved band of 2-4 floor houses, white fins at the joins"),
			K("Mid-Rise", Dwelling, Asset, Homes + "Mid-Rise.asset", 44, 34, 20, Plot, Mild, Settled, FW | Apple, NoUse, false, "4-6 stepped levels with planted terraces, shops below"),
			K("Disc Tower", Dwelling, Asset, Homes + "Disc Tower.asset", 30, 30, 45, Plot, Mild, Settled, FW, NoUse, true, "stack of white bullnose discs, planted crown"),
			K("Glass Tower", Dwelling, Asset, Homes + "Glass Tower.asset", 30, 24, 60, Plot, Mild, Settled, FW, NoUse, true, "2-3 tiers of dark glass banded in white, crowned"),
			K("Farmhouse", Dwelling, Asset, Homes + "Farmhouse.asset", 24, 16, 8, Plot, NotPolar, Settled | Grass | Meadow, Apple | Carr | FW, KitUses.Arable | KitUses.Dairy | KitUses.Orchard, false, "white superellipse villa as a farmhouse, covered terrace"),
			K("Barn", Farm, Asset, Homes + "Barn.asset", 22, 16, 7, Plot, NotPolar, AnyBiome, HA, KitUses.Arable | KitUses.Dairy | KitUses.Orchard | KitUses.Sheepfold | KitUses.TimberYard, false, "timber barrel-vault barn"),
			K("Shed", Farm, Asset, Homes + "Shed.asset", 10, 8, 3.5f, Plot, AnyBand, AnyBiome, AnyWhere, KitUses.Allotments | KitUses.Arable | KitUses.Orchard | KitUses.Coppice, false, "small timber vaulted shed"),
			K("Summit Hut", Dwelling, Asset, Homes + "Summit Hut.asset", 10, 9, 4, Plot, Cool, Mount | Tundra | Heath, Carr | Wint, KitUses.Sheepfold | KitUses.Observatory, false, "stone vaulted hut, glazed ends"),
			K("Silo", Farm, Asset, Homes + "Silo.asset", 10, 10, 12, Plot, NotPolar, Grass | Meadow | Savanna, HA, KitUses.Arable | KitUses.Dairy, false, "white drum, cyan band, faceted cap"),
			K("Greenhouse", Farm, Asset, Homes + "Greenhouse.asset", 24, 12, 5, Plot, AnyBand, AnyBiome, AnyWhere, KitUses.Glasshouse | KitUses.Allotments, false, "ribbed glass barrel vault on a white wall"),
			K("Crown Disc", Part, Asset, Homes + "Crown Disc.asset", 20, 20, 8, "Roof, Seed", Mild, Settled, FW, NoUse, false, "tower crown: glass drum under a cantilevered disc"),
			K("Crown Planted", Part, Asset, Homes + "Crown Planted.asset", 20, 20, 6, "Roof, Seed", Mild, Settled, FW | Apple, NoUse, false, "tower crown: trees and a pergola ring"),
			K("Crown Rings", Part, Asset, Homes + "Crown Rings.asset", 20, 20, 14, "Roof, Seed", Mild, Settled, FW, NoUse, false, "tower crown: stepped rings and a cyan spire"),
			K("Roof Shrub", Part, Asset, Homes + "Roof Shrub.asset", 1, 1, 0.7f, "Seed", AnyBand, Settled, AnyWhere, NoUse, false, "unit shrub for roof gardens"),

			// ---- The landscape scene's own buildings (LandscapeGraphs.Buildings)
			K("Villa", Dwelling, Asset, Land + "Villa.asset", 16, 12, 7, Plot, Mild, Settled | Meadow, Apple | FW | Dry, NoUse, false, "white superellipse house, planted upper terrace"),
			K("Crescent", Dwelling, Asset, Land + "Crescent.asset", 40, 14, 11, Plot, Mild, Settled, Apple | FW | Salt, NoUse, false, "three stepped floors on a curved band, garden strips"),
			K("Terraced Tower", Dwelling, Asset, Land + "Terraced Tower.asset", 24, 24, 40, Plot, Mild, Settled, FW | Thw, NoUse, true, "2-4 tiers shrinking and turning, planted terraces"),
			K("Needle", CivicC, Asset, Land + "Needle.asset", 18, 18, 60, Plot, AnyBand, Settled, FW, NoUse, true, "slender hero spire"),
			K("Dome", CivicC, Asset, Land + "Dome.asset", 25, 25, 12, Plot, AnyBand, Settled | Tundra, FW | Wint, NoUse, true, "hero dome on a round base"),
			K("Field Barn", Farm, Asset, Land + "Barn.asset", 1, 0.6f, 0.75f, Unit, NotPolar, Grass | Meadow, HA, KitUses.Arable, false, "unit-size barn with a planted vault, scaled per field by Farmland"),
			K("Field Greenhouse", Farm, Asset, Land + "Greenhouse.asset", 1.2f, 0.5f, 0.6f, Unit, AnyBand, Grass | Meadow, AnyWhere, KitUses.Glasshouse, false, "unit-size glass vault, scaled per field by Farmland"),
			K("Landscape Skywalk", Transit, Asset, Land + "Skywalk.asset", 4, 30, 8, "Lines, Iteration, Height", Mild, Settled, FW, NoUse, false, "Repeat body: raised way with stairs at each end"),
			K("Spokes", Part, Asset, Land + "Spokes.asset", 400, 400, 0, "Centre, Count, Inner, Outer, Bend, Phase", AnyBand, Settled, Apple | FW, NoUse, false, "radial spiral spoke paths (a Garden City plan)"),
			K("House Ruin", Ruin, Asset, Land + "Ruin.asset", 10, 8, 1.5f, Plot, AnyBand, AnyBiome, HA, NoUse, false, "a house's broken, mossed foundation walls"),
			K("Landscape Tower (orphan)", Dwelling, Asset, Land + "Tower.asset", 20, 20, 30, "?", Mild, Settled, FW, NoUse, false, "orphaned asset: no builder in code, likely stale"),
			K("Landscape House (orphan)", Dwelling, Asset, Land + "House.asset", 12, 10, 6, "?", Mild, Settled, FW, NoUse, false, "orphaned asset: no builder in code, likely stale"),
			K("Elevator Base (orphan)", Transit, Asset, Land + "Elevator Base.asset", 60, 60, 10, "?", AnyBand, Settled, HA, NoUse, false, "orphaned asset: no builder in code, likely stale"),

			// ---- Envelopes (BuildingGraphs, driven by BuildingBrief): one graph per form, briefs make the variety
			K("Envelope Block", Dwelling, Builder, "BuildingGraphs: Block", 12, 10, 10, "BuildingBrief (frontage, depth, floors, pitch, tier, ground, seed)", AnyBand, Settled, AnyWhere, KitUses.Arable, false, "free-standing villa/farmhouse/lab; pitch gives a pitched roof"),
			K("Envelope Row Unit", Dwelling, Builder, "BuildingGraphs: Row Unit", 8, 10, 11, "BuildingBrief", AnyBand, Settled, AnyWhere, NoUse, false, "one house of a row with party walls; bows into a crescent"),
			K("Envelope Tower", Dwelling, Builder, "BuildingGraphs: Tower", 20, 20, 40, "BuildingBrief", Mild, Settled, FW | Apple | Salt, NoUse, true, "crowned tower: terraced, glass, needle or silo"),
			K("Envelope Hall", CivicC, Builder, "BuildingGraphs: Hall", 30, 18, 9, "BuildingBrief", AnyBand, Settled, AnyWhere, KitUses.RailDepot | KitUses.Research | KitUses.FestivalGround, false, "one big room: civic hall, school, depot, terminal; the Wintermarch long hall's start"),
			K("Envelope Vault", Farm, Builder, "BuildingGraphs: Vault", 20, 12, 7, "BuildingBrief (glazed)", AnyBand, AnyBiome, AnyWhere, KitUses.Arable | KitUses.Dairy | KitUses.Glasshouse | KitUses.TimberYard, false, "clear span: barn, glasshouse, hangar, byre"),
			K("Envelope Shelter", Farm, Builder, "BuildingGraphs: Shelter", 6, 4, 3.5f, "BuildingBrief (open)", AnyBand, AnyBiome, AnyWhere, KitUses.Sheepfold | KitUses.Allotments | KitUses.FestivalGround, false, "shed, summit hut, stand, field shelter; open takes the walls away"),

			// ---- Civic (CivicGraphs)
			K("Civic Hall", CivicC, Asset, Civic + "Civic Hall.asset", 43, 26, 12, Plot, Mild, Settled, FW | Apple | Salt, NoUse, true, "glass crescent under a sweeping planted roof on columns"),
			K("School", CivicC, Asset, Civic + "School.asset", 45, 32, 12, Plot, NotPolar, Settled, FW | Apple, NoUse, false, "crescent with a glass drum and faceted dome"),
			K("Lab", CivicC, Asset, Civic + "Lab.asset", 21, 15, 9, Plot, AnyBand, Settled | Tundra, FW | Wint | Apple, KitUses.Research, false, "white capsule, roof terrace, small glass dome"),
			K("Pavilion", CivicC, Asset, Civic + "Pavilion.asset", 13, 14.5f, 7, Plot, Mild, Settled | Meadow, FW | Apple | Thw, KitUses.FestivalGround, false, "eight columns under a faceted white dome"),
			K("Fountain", WaterF, Asset, Civic + "Fountain.asset", 9.5f, 9.5f, 3.5f, Plot, Mild, Settled, Dry | Apple | Salt | FW, NoUse, false, "stone basin, upper bowl, finial"),
			K("Shelter", Street, Asset, Civic + "Shelter.asset", 10, 8, 4, Plot, AnyBand, AnyBiome, AnyWhere, KitUses.FestivalGround | KitUses.Allotments, false, "thin vault canopy over a table and benches"),
			K("Sculpture", Street, Asset, Civic + "Sculpture.asset", 7, 7, 8, Plot, AnyBand, Settled, FW | Apple, NoUse, true, "white twisting arc"),
			K("Lookout", CivicC, Asset, Civic + "Lookout.asset", 11, 11, 19, Plot, AnyBand, Coast | Mount | Heath | Settled, Salt | Carr | Wint | FW, KitUses.Observatory | KitUses.Research, true, "four leaning legs to a round platform, cyan rail"),
			K("Observatory", CivicC, Asset, Civic + "Observatory.asset", 14, 16, 10, Plot, AnyBand, Mount | Scrub | Tundra, Carr | Wint | Dry, KitUses.Observatory | KitUses.Research, true, "white drum, faceted dome with a slit"),
			K("Boathouse", WaterF, Asset, Civic + "Boathouse.asset", 9.5f, 21, 6, Plot, NotPolar, Coast | Wet, Salt | Apple | Carr, KitUses.Aquaculture | KitUses.Kelp, false, "timber walls under a white vault, jetty out front"),
			K("Playground", Street, Asset, Civic + "Playground.asset", 11.5f, 6.5f, 3, Plot, AnyBand, Settled, AnyWhere, KitUses.FestivalGround, false, "arches and stepped posts"),
			K("Sports Stand", CivicC, Asset, Civic + "Sports Stand.asset", 21, 9, 6, Plot, AnyBand, Settled | Grass, AnyWhere, KitUses.FestivalGround, false, "four steps under a long low vault"),
			K("Goal", Street, Asset, Civic + "Goal.asset", 7, 2, 2.4f, "Seed", AnyBand, Settled | Grass, AnyWhere, KitUses.FestivalGround, false, "goalposts for a pitch"),
			K("Facet Dome", Part, Asset, Civic + "Parts/Facet Dome.asset", 2, 2, 1, "Angle", AnyBand, AnyBiome, AnyWhere, NoUse, false, "unit geodesic-look dome; the Wintermarch dome's start"),
			K("Vault", Part, Asset, Civic + "Parts/Vault.asset", 2, 1, 1, "Ends", AnyBand, AnyBiome, AnyWhere, NoUse, false, "unit barrel vault (Fathy's earth vault's start)"),
			K("Civic Bush", Part, Asset, Civic + "Parts/Bush.asset", 1, 1, 0.7f, "", AnyBand, Settled, AnyWhere, NoUse, false, "unit bush"),
			K("Park Tree", TreeC, Asset, Civic + "Parts/Park Tree.asset", 0.6f, 0.6f, 1, "(unit height)", Mild, Settled, AnyWhere, NoUse, false, "simple two-blob park tree"),

			// ---- Town style (TownGraphs): earth ground floor, white floors above (the Dryfield/hill-town look)
			K("Shop House", Shop, Asset, Town + "Shop House.asset", 14, 12, 10, Plot, Warm | Temp, Settled, Dry | Salt | Carr, NoUse, false, "earth shop storey, awning or sail, white floors, balcony"),
			K("Town Terrace", Dwelling, Asset, Town + "Town Terrace.asset", 30, 14, 11, Plot, Warm | Temp, Settled, Dry | Salt | Carr, NoUse, false, "3-5 narrow town houses on a bowed band"),
			K("Corner House", Shop, Asset, Town + "Corner House.asset", 18, 18, 10, Plot, Warm | Temp, Settled, Dry | Salt, NoUse, false, "L with an earth drum corner, arcades, pergola roof"),
			K("Town Hall", CivicC, Asset, Town + "Town Hall.asset", 34, 24, 22, Plot, Warm | Temp, Settled, Dry | Carr | Salt, NoUse, true, "arcaded earth hall, upper glass hall, clock/bell tower"),
			K("Market Stall", Shop, Asset, Town + "Market Stall.asset", 3, 2, 2.6f, "Seed", AnyBand, Settled, AnyWhere, KitUses.FestivalGround | KitUses.Allotments, false, "timber table, produce crates, sail over"),
			K("Square Pergola", Street, Asset, Town + "Square Pergola.asset", 6, 6, 3, "Width, Depth, Height, Seed", Mild, Settled, Dry | Apple | Thw | Salt, NoUse, false, "timber pergola with vines"),
			K("Bell Tower", Part, Asset, Town + "Bell Tower.asset", 4, 4, 18, "Height, Seed", Warm | Temp, Settled, Dry | Carr | Salt, NoUse, true, "clock faces, open belfry, wind-tower lantern"),
			K("Earth Storey", Part, Asset, Town + "Earth Storey.asset", 10, 10, 3.5f, "Footprint, Height", Warm | Temp, Settled, Dry | Carr, NoUse, false, "rammed-earth ground floor, terracotta band"),
			K("Arched Door", Part, Asset, Town + "Arched Door.asset", 1.6f, 0.4f, 2.9f, "", Warm | Temp, Settled, Dry | Carr, NoUse, false, "arched timber door in an earth surround"),
			K("Shopfront", Part, Asset, Town + "Shopfront.asset", 4, 0.2f, 3, "Width, Height, Sill, Bays", AnyBand, Settled, AnyWhere, NoUse, false, "timber-framed glass front"),
			K("Striped Awning", Part, Asset, Town + "Striped Awning.asset", 4, 1.5f, 0.6f, "Width, Color", Warm | Temp, Settled, Dry | Salt, NoUse, false, "striped canvas awning"),
			K("Arcade", Part, Asset, Town + "Arcade.asset", 12, 3, 4, "Length, Bays, Depth, Spring, Height", Warm | Temp, Settled, Dry | Carr, NoUse, false, "earth piers and arches"),
			K("Timber Balcony", Part, Asset, Town + "Timber Balcony.asset", 3, 1.2f, 1.1f, "Width, Depth", AnyBand, Settled, AnyWhere, NoUse, false, "balusters on brackets"),
			K("Window Box", Part, Asset, Town + "Window Box.asset", 1.5f, 0.3f, 0.5f, "Width", AnyBand, Settled, AnyWhere, NoUse, false, "terracotta box of greens and flowers"),
			K("Town Roof", Part, Asset, Town + "Town Roof.asset", 10, 10, 0.6f, "Roof", AnyBand, Settled, AnyWhere, NoUse, false, "planted roof tray in a parapet"),

			// ---- Village (VillageGraphs): earthship houses
			K("Earth House", Dwelling, Asset, Village + "Earth House.asset", 13, 10, 5, Plot, Warm | Trop, Scrub | Olive | Savanna | Settled, Dry, KitUses.Allotments, false, "leaning cob earthship, glazed front, wind tower, front garden"),
			K("Cob Shell", Part, Asset, Village + "Cob Shell.asset", 10, 8, 3, "Footprint, Batter, Height", Warm | Trop, AnyBiome, Dry, NoUse, false, "leaning cob walls"),
			K("Planted Roof", Part, Asset, Village + "Planted Roof.asset", 10, 8, 0.5f, "Roof", AnyBand, AnyBiome, AnyWhere, NoUse, false, "rim and sunk planted roof"),
			K("Glazed Front", Part, Asset, Village + "Glazed Front.asset", 6, 2, 3, "Run, Height, Bays", Warm | Temp, AnyBiome, Dry | Apple, NoUse, false, "earthship glass slope framed in timber"),
			K("Entrance", Part, Asset, Village + "Entrance.asset", 1.8f, 1.2f, 2.8f, "", Warm | Trop, AnyBiome, Dry, NoUse, false, "squared cob block with an arched door"),
			K("Wind Tower", Part, Asset, Village + "Wind Tower.asset", 1.4f, 1.4f, 3.5f, "Height", Warm, Scrub | Olive | Savanna, Dry, NoUse, false, "small beehive tower full of holes: a cooling chimney, not yet a Yazd wind-catcher"),
			K("Lavender Clumps", Crop, Asset, Village + "Lavender.asset", 0.6f, 0.6f, 0.6f, "Points, Seed", Warm | Temp, Scrub | Olive | Settled, Dry | Apple, KitUses.Allotments | KitUses.Arable, false, "green base, purple spike, on points"),
			K("Pergola", Street, Asset, Village + "Pergola.asset", 3, 2.5f, 2.5f, "Width, Depth, Height, Seed", Mild, Settled, Dry | Thw | Apple, NoUse, false, "four posts, rafters, vines"),
			K("Shade Sail", Street, Asset, Village + "Shade Sail.asset", 3, 3, 3.3f, "Width, Depth, Height", Warm | Trop, Settled | Scrub, Dry | Thw, NoUse, false, "triangular sail over a table and benches"),
			K("Raised Bed", Street, Asset, Village + "Raised Bed.asset", 1.8f, 1.8f, 0.6f, "Seed", AnyBand, Settled, AnyWhere, KitUses.Allotments, false, "field-stone ring of soil, greens, lavender"),
			K("Cob Garden Wall", Bound, Asset, Village + "Garden Wall.asset", 6, 0.4f, 0.8f, "Length, Bow", Warm | Trop, Settled, Dry, KitUses.Allotments, false, "low curved cob wall"),
			K("Water Barrel", Street, Asset, Village + "Water Barrel.asset", 0.7f, 0.7f, 1, "", AnyBand, Settled, AnyWhere, KitUses.Allotments, false, "rain barrel"),
			K("Solar Panel", Energy, Asset, Village + "Solar Panel.asset", 1.2f, 1, 1.2f, "", AnyBand, AnyBiome, AnyWhere, KitUses.SolarField | KitUses.Allotments, false, "small panel on a timber stand"),

			// ---- Landmarks (LandmarkGraphs): the stewardship post's kits
			K("Weather Mast", CivicC, Asset, Marks + "Weather Mast.asset", 24, 24, 24, "Seed, Site, Yaw", AnyBand, Mount | Heath | Tundra | Coast | Grass, Wint | Carr | Salt, KitUses.Research, true, "guyed lattice mast, instruments, red beacon"),
			K("Seed Station", CivicC, Asset, Marks + "Seed Station.asset", 30, 20, 9, "Seed, Site, Yaw", AnyBand, AnyBiome, AnyWhere, KitUses.SeedBank | KitUses.Research, false, "greenhouse dome, two seed silos, racks"),
			K("Greenhouse Dome", Farm, Asset, Marks + "Greenhouse Dome.asset", 12, 12, 9, "Seed", AnyBand, AnyBiome, Wint | FW | Apple, KitUses.Glasshouse | KitUses.SeedBank, false, "glass drum and faceted glass dome: the geothermal glasshouse's start"),
			K("Seed Silo", Farm, Asset, Marks + "Seed Silo.asset", 5, 5, 8, "Height, Seed", AnyBand, AnyBiome, AnyWhere, KitUses.SeedBank | KitUses.Arable, false, "white drum, low faceted dome"),
			K("Seed Racks", Farm, Asset, Marks + "Seed Racks.asset", 6, 4, 3, "Seed", AnyBand, AnyBiome, AnyWhere, KitUses.SeedBank | KitUses.Allotments, false, "racks of coloured trays under a planted canopy"),
			K("Solar Flower Array", Energy, Asset, Marks + "Solar Flower Array.asset", 52, 18, 17, "Seed, Site, Yaw", AnyBand, AnyBiome, AnyWhere, KitUses.SolarField, true, "three 16 m sunflower heads on masts"),
			K("Sunflower Head", Part, Asset, Marks + "Sunflower Head.asset", 16, 16, 3, "", AnyBand, AnyBiome, AnyWhere, KitUses.SolarField, false, "petal solar collector head"),
			K("Landing Pad", Transit, Asset, Marks + "Landing Pad.asset", 30, 30, 0.5f, "Seed, Path Length", AnyBand, AnyBiome, AnyWhere, NoUse, false, "round pad, markings, lit posts, path stub"),
			K("Ruin Site", Ruin, Asset, Marks + "Ruin Site.asset", 80, 80, 9, "Site, Yaw, Size, Seed", AnyBand, AnyBiome, HA, NoUse, true, "foundations, tower stumps, colonnade, walls, blocks"),
			K("Ruins Body", Ruin, Asset, Marks + "Ruins.asset", 60, 60, 9, Plot, AnyBand, AnyBiome, HA, NoUse, true, "Ruin Site fitted to a region"),
			K("Ruin Foundation", Ruin, Asset, Marks + "Ruin Foundation.asset", 10, 8, 1.5f, "Width, Depth, Position, Yaw, Seed", AnyBand, AnyBiome, HA, NoUse, false, "broken walls and paving"),
			K("Tower Stump", Ruin, Asset, Marks + "Tower Stump.asset", 8, 8, 9, "Radius, Position, Seed", AnyBand, AnyBiome, HA, NoUse, false, "round tower broken off"),
			K("Colonnade", Ruin, Asset, Marks + "Colonnade.asset", 30, 2, 3.6f, "Count, Position, Yaw, Seed", Warm | Temp, AnyBiome, Dry | Carr, NoUse, false, "plinths and broken columns"),

			// ---- Older ruins (LandmarkGraphs.Ruins), streamed by RuinStreamer
			K("Viaduct", Ruin, Asset, Ruins + "Viaduct.asset", 200, 8, 30, "Ground, Seed, Planet Radius, Length, Deck Level, Span, Width", AnyBand, Mount | Broad | Grass, Carr | Apple, NoUse, true, "stone arched viaduct, fallen spans"),
			K("Sea Lighthouse", Ruin, Asset, Ruins + "Sea Lighthouse.asset", 20, 20, 25, "Ground, Seed, Planet Radius, Height", AnyBand, Coast, Salt, NoUse, true, "broken lighthouse and keeper's cottage"),
			K("Launch Gantry", Ruin, Asset, Ruins + "Launch Gantry.asset", 60, 60, 60, "Ground, Seed, Planet Radius, Height, Pad Size, Crawlerway", AnyBand, Grass | Scrub | Coast, Dry, NoUse, true, "rusted tower, pad, crawlerway"),
			K("Arcology Frame", Ruin, Asset, Ruins + "Arcology Frame.asset", 120, 120, 50, "Ground, Seed, Planet Radius, Radius, Rise, Ribs", AnyBand, AnyBiome, Wint | Apple, NoUse, true, "ribs of a domed habitat"),
			K("Hill Castle", Ruin, Asset, Ruins + "Hill Castle.asset", 80, 80, 20, "Ground, Seed, Planet Radius, Radius", Temp | Bor, Mount | Heath | Broad, Carr, NoUse, true, "curtain wall, towers, keep"),
			K("Step Pyramid", Ruin, Asset, Ruins + "Step Pyramid.asset", 50, 50, 30, "Ground, Seed, Planet Radius, Tiers, Base, Height", Trop, Rain, Thw, NoUse, true, "stepped temple in the rainforest"),
			K("Mountain Temple", Ruin, Asset, Ruins + "Mountain Temple.asset", 60, 40, 20, "Ground, Seed, Planet Radius, Snow", AnyBand, Mount, Thw | Carr | Wint, KitUses.Monastery, true, "whitewashed halls stepping up a slope, stupas"),

			// ---- City (CityGraphs)
			K("Tram", Transit, Asset, City + "Tram.asset", 2.6f, 27, 3.8f, "Seed", AnyBand, Settled, AnyWhere, NoUse, false, "low-floor white tram, cyan band, 2-3 sections"),
			K("Tram Track", Transit, Asset, City + "Tram Track.asset", 3.5f, 0, 0.3f, "Curve", AnyBand, Settled, AnyWhere, NoUse, false, "planted bed, kerbs, rails along a curve"),
			K("Tram Stop", Transit, Asset, City + "Tram Stop.asset", 16, 4, 3.5f, "Seed", AnyBand, Settled, AnyWhere, KitUses.RailDepot, false, "platform, cyan canopy, bench, lamps"),
			K("Skywalk", Transit, Asset, City + "Skywalk.asset", 4, 0, 4, "Start, End, Ground", Mild, Settled, FW | Apple, NoUse, false, "glass skywalk between towers"),
			K("Cycle Lane", Transit, Asset, City + "Cycle Lane.asset", 2, 0, 0.05f, "Curve, Offset", AnyBand, Settled, AnyWhere, NoUse, false, "red lane, dashed line"),
			K("Wind Turbine", Energy, Asset, City + "Wind Turbine.asset", 34, 34, 52, "Seed", AnyBand, Mount | Coast | Grass | Heath | Tundra, Carr | Salt | Wint | Dry, KitUses.WindFarm, true, "white tower, three 16 m blades"),
			K("Roof Solar Array", Energy, Asset, City + "Roof Solar Array.asset", 10, 10, 1.2f, "Width, Depth, Tilt", AnyBand, AnyBiome, AnyWhere, KitUses.SolarField, false, "rows of panels over a roof or a field"),
			K("Roof Cafe", Shop, Asset, City + "Roof Cafe.asset", 10, 8, 3, "Width, Depth, Colour, Seed", Mild, Settled, FW | Apple | Dry, NoUse, false, "pergola, tables, umbrellas on a roof"),
			K("Facade Vines", Part, Asset, City + "Facade Vines.asset", 10, 0.3f, 3, "Curve, Height, Offset, Spacing, Length", Mild, Settled, AnyWhere, NoUse, false, "hanging green strands"),
			K("Blossom Tree", TreeC, Asset, City + "Blossom Tree.asset", 5, 5, 5.5f, "Seed, Colour", Warm | Temp, Settled | Meadow, Apple | FW, KitUses.Orchard, false, "pink blossom fruit tree"),
			K("White Blossom Tree", TreeC, Asset, City + "White Blossom Tree.asset", 5, 5, 5.5f, "Seed, Colour", Warm | Temp, Settled | Meadow, Apple | FW, KitUses.Orchard, false, "white blossom fruit tree"),
			K("Fountain Plaza", WaterF, Asset, City + "Fountain Plaza.asset", 40, 40, 6, "Radius, Seed", Mild, Settled, FW | Apple | Dry, NoUse, true, "paving rings, fountain, benches, blossom trees, lamps"),
			K("Garden Gone Wild", Ground, Asset, City + "Garden Gone Wild.asset", 15, 15, 4, "Region, Seed", Mild, Settled, AnyWhere, NoUse, false, "shrubs, long grass, wildflowers, a fruit tree"),
			K("Roof Planting", Part, Asset, City + "Roof Planting.asset", 10, 10, 3, "Plants, Seed", AnyBand, Settled, AnyWhere, NoUse, false, "shrubs and small trees on roof planting points"),

			// ---- Street props (PropGraphs)
			K("Lamp", Street, Asset, Props + "Lamp.asset", 0.8f, 0.8f, 4.6f, "Seed", AnyBand, AnyBiome, AnyWhere, NoUse, false, "white pole, cyan collar, halo lantern, real light"),
			K("Terraced Planter Seat", Street, Asset, Props + "Terraced Planter Seat.asset", 3.6f, 1.44f, 1.24f, "Seed, Colour", AnyBand, Settled, AnyWhere, NoUse, false, "timber seat against a white raised bed with clipped planting"),
			K("Garden Retaining Wall", Bound, Asset, Props + "Garden Retaining Wall.asset", 3.6f, 0.52f, 0.94f, "Seed, Colour", AnyBand, Settled, AnyWhere, NoUse, false, "stone terrace edge with white coping; straight modular section"),
			K("Bench", Street, Asset, Props + "Bench.asset", 1.8f, 0.6f, 0.9f, "Seed", AnyBand, AnyBiome, AnyWhere, NoUse, false, "wooden slats on iron frames"),
			K("Bin", Street, Asset, Props + "Bin.asset", 0.6f, 0.6f, 1, "Seed", AnyBand, Settled, AnyWhere, NoUse, false, "dark bin, slate lid"),
			K("Planter", Street, Asset, Props + "Planter.asset", 1.2f, 1.2f, 1.3f, "Seed", AnyBand, Settled, AnyWhere, NoUse, false, "white box with a clipped hedge cube"),
			K("Fingerpost", Street, Asset, Props + "Fingerpost.asset", 1, 1, 2.6f, "Seed", AnyBand, AnyBiome, AnyWhere, NoUse, false, "wooden signpost, 2-3 arms"),
			K("Cafe Table", Street, Asset, Props + "Cafe Table.asset", 2.5f, 2.5f, 2.4f, "Seed, Colour", Mild, Settled, AnyWhere, NoUse, false, "pedestal table, stools, parasol"),
			K("Picnic Table", Street, Asset, Props + "Picnic Table.asset", 2, 1.8f, 0.8f, "Seed", AnyBand, AnyBiome, AnyWhere, KitUses.FestivalGround, false, "wooden picnic table"),
			K("Kiosk", Shop, Asset, Props + "Kiosk.asset", 4, 4, 3.5f, "Seed", Mild, Settled, FW | Apple, KitUses.FestivalGround, false, "glass drum pod, white dome"),
			K("Canopy", Street, Asset, Props + "Canopy.asset", 24, 6, 4, "Seed", Mild, Settled, FW, NoUse, false, "curved planted roof on columns"),
			K("Shuttle Stop", Transit, Asset, Props + "Shuttle Stop.asset", 6, 2, 3, "Seed", AnyBand, AnyBiome, AnyWhere, NoUse, false, "bench under a white vault, cyan sign"),
			K("Hedge", Bound, Asset, Props + "Hedge.asset", 6, 1, 1.4f, "Seed", Mild, AnyBiome, AnyWhere, NoUse, false, "6 m clipped hedge block (Hedge Run is cheaper)"),
			K("Rowboat", WaterF, Asset, Props + "Rowboat.asset", 1.4f, 4.2f, 0.8f, "Seed", AnyBand, Coast | Wet, AnyWhere, KitUses.Aquaculture | KitUses.Kelp, false, "rowboat with oars"),
			K("Sailboat", WaterF, Asset, Props + "Sailboat.asset", 2.5f, 7.5f, 8, "Seed", AnyBand, Coast | Wet, Salt | Apple | Dry, NoUse, false, "hull, mast, white sail"),
			K("Boat Hull", Part, Asset, Props + "Parts/Boat Hull.asset", 1, 2, 0.75f, "Length, Beam", AnyBand, Coast, AnyWhere, NoUse, false, "unit hull for the boats"),
			K("Fence Post", Bound, Asset, G + "Groups/Fence Post.asset", 0.2f, 0.2f, 1.2f, "", AnyBand, AnyBiome, AnyWhere, KitUses.Sheepfold | KitUses.Dairy, false, "a fence's post (the examples' Fence)"),

			// ---- Water (WaterGraphs)
			K("Waterfall", WaterF, Asset, Water + "Waterfall.asset", 6, 10, 10, "Start, End, Width, Seed", AnyBand, Mount | Rain | Broad, AnyWhere, KitUses.Hydro, true, "ribbon of water, pool, foam, rocks"),
			K("Jetty", WaterF, Asset, Water + "Jetty.asset", 2.5f, 15, 1.5f, "Length, Seed", AnyBand, Coast | Wet, AnyWhere, KitUses.Aquaculture | KitUses.Kelp, false, "planked jetty on posts, boats moored"),
			K("Moored Boats", WaterF, Asset, Water + "Moored Boats.asset", 0, 0, 8, "Curve, Offset, Spacing, Seed", AnyBand, Coast | Wet, Salt | Apple, KitUses.Kelp, false, "boats along a shore curve"),
			K("Marsh Boardwalk", WaterF, Asset, Water + "Marsh Boardwalk.asset", 2, 0, 1.5f, "Curve, Height, Width, Seed", AnyBand, Wet | Bog | Mangrove, Salt | Thw | Wint, KitUses.Aquaculture, true, "boardwalk on posts, viewing platform"),
			K("Island", WaterF, Asset, Water + "Island.asset", 30, 30, 10, "Radius, Seed", NotPolar, Coast | Wet, AnyWhere, NoUse, false, "rocky wooded islet"),
			K("Hedgerow", Bound, Asset, Water + "Hedgerow.asset", 0, 1.5f, 2, "Curve, Height, Width, Tree Spacing, Seed", Temp | Warm, Grass | Meadow | Broad, Carr | Apple | Salt, KitUses.Arable | KitUses.Dairy | KitUses.Sheepfold, false, "clipped hedge with standard trees (oak, maple, birch)"),
			K("Shore Pebbles", WaterF, Asset, Water + "Shore Pebbles.asset", 0, 3, 0.2f, "Curve, Width, Spacing, Seed", AnyBand, Coast, AnyWhere, NoUse, false, "pebble strip along a shore"),

			// ---- Boundaries (BoundaryGraphs, built in memory; folder not saved yet)
			K("Field Wall", Bound, Builder, "BoundaryGraphs: Field Wall", 0, 0.5f, 1.15f, "Curve, Seed", AnyBand, AnyBiome, Carr | Apple | Wint | Salt, KitUses.Arable | KitUses.Sheepfold | KitUses.Dairy, false, "dry stone wall along a curve, piers"),
			K("Garden Wall", Bound, Builder, "BoundaryGraphs: Garden Wall", 0, 0.35f, 0.75f, "Curve, Colour", AnyBand, Settled, AnyWhere, KitUses.Allotments, false, "low wall in the tier's colour"),
			K("Gate", Bound, Builder, "BoundaryGraphs: Gate", 1.4f, 0.4f, 1.5f, "", AnyBand, AnyBiome, AnyWhere, KitUses.Allotments, false, "garden gate between piers"),
			K("Field Gate", Bound, Builder, "BoundaryGraphs: Field Gate", 3.6f, 0.4f, 1.5f, "", AnyBand, AnyBiome, HA, KitUses.Arable | KitUses.Sheepfold | KitUses.Dairy, false, "wide barred gate"),
			K("Hedge Run", Bound, Builder, "BoundaryGraphs: Hedge Run", 6, 1, 1.4f, "Length, Seed", Mild, AnyBiome, AnyWhere, KitUses.Arable | KitUses.Allotments, false, "swept clipped hedge, abuts into runs (cheap)"),

			// ---- Fair Weather's code-built pieces (TownGrammar, C# meshes, no graph yet)
			K("Hangar", Industry, Code, "FairWeather.TownGrammar.Hangar", 30, 20, 10, "hx, hy", AnyBand, Settled, FW, KitUses.RailDepot | KitUses.TimberYard, false, "code only: vaulted hangar"),
			K("Depot / Terminal", Transit, Code, "FairWeather.TownGrammar.Depot", 30, 16, 8, "hx, hy, terminal", AnyBand, Settled, FW, KitUses.RailDepot, false, "code only: depot or station terminal"),
			K("Atmospheric Processor", Industry, Code, "FairWeather.TownGrammar.Processor", 14, 14, 28, "r", AnyBand, AnyBiome, FW, NoUse, false, "code only: great banded cylinder"),
			K("Vent", Industry, Code, "FairWeather.TownGrammar.Vent", 20, 8, 5, "hx, hy", AnyBand, AnyBiome, FW, NoUse, false, "code only: long louvred shell"),
			K("Transit Entrance", Transit, Code, "FairWeather.TownGrammar.TransitEntrance", 8, 5, 3, "hx, hy", AnyBand, Settled, FW, NoUse, false, "code only: glass canopy over a ramp down (rail tunnel mouth)"),
			K("Pylon", Energy, Code, "FairWeather.TownGrammar.Pylon", 4, 4, 15, "hx, hy", AnyBand, AnyBiome, FW, NoUse, false, "code only"),
			K("Monitor", Street, Code, "FairWeather.TownGrammar.Monitor", 1, 1, 2, "", AnyBand, AnyBiome, FW, KitUses.Research, false, "code only: environment monitor"),
			K("Maintenance Hatch", Street, Code, "FairWeather.TownGrammar.Hatch", 3, 3, 0.3f, "r", AnyBand, AnyBiome, FW, NoUse, false, "code only: ring-specific"),

			// ---- Trees: the package's species (TreeNode.Species; unit height, LodGraphs levels)
			K("Pine", TreeC, Asset, TreeDir + "Pine.asset", 6, 6, 16, Plant, Temp | Bor, Conifer | Mount | Heath, Carr | Wint | Apple, KitUses.TimberYard | KitUses.Coppice, false, ""),
			K("Spruce", TreeC, Asset, TreeDir + "Spruce.asset", 5, 5, 18, Plant, Bor | Pol, Conifer | Mount | Tundra, Wint | Carr, KitUses.TimberYard, false, ""),
			K("Oak", TreeC, Asset, TreeDir + "Oak.asset", 12, 12, 14, Plant, Temp | Warm, Broad | Meadow | Grass | Settled, Carr | Apple | Salt, NoUse, true, "the elder and the village green's great oak"),
			K("Maple", TreeC, Asset, TreeDir + "Maple.asset", 9, 9, 12, Plant, Temp, Broad | Meadow | Settled, Apple | Carr, NoUse, false, ""),
			K("Birch", TreeC, Asset, TreeDir + "Birch.asset", 5, 5, 14, Plant, Temp | Bor, Broad | Conifer | Bog | Heath, Wint | Carr | Apple, KitUses.Coppice, false, ""),
			K("Willow", TreeC, Asset, TreeDir + "Willow.asset", 9, 9, 8, Plant, Temp | Warm | Bor, Wet | Bog, Salt | Apple, KitUses.Coppice, false, ""),
			K("Cypress", TreeC, Asset, TreeDir + "Cypress.asset", 3, 3, 10, Plant, Warm, Olive | Scrub | Grass | Settled, Dry, NoUse, false, ""),
			K("Acacia", TreeC, Asset, TreeDir + "Acacia.asset", 8, 8, 7, Plant, Trop | Warm, Savanna | Scrub, Dry | Thw, NoUse, false, ""),
			K("Palm", TreeC, Asset, TreeDir + "Palm.asset", 5, 5, 9, Plant, Trop | Warm, Coast | Rain | Mangrove | Savanna, Thw | Dry, KitUses.DatePalms, false, "stands in for the date palm"),
			K("Fruit Tree", TreeC, Asset, TreeDir + "Fruit Tree.asset", 4, 4, 4.2f, "Seed, Colour, Fruit", Warm | Temp, Meadow | Settled | Olive, Apple | Dry | Carr, KitUses.Orchard, false, "apples, oranges, lemons, plums by fruit colour"),
			K("Poplar", TreeC, Asset, TreeDir + "Poplar.asset", 3, 3, 12, Plant, Temp | Warm, Broad | Wet | Grass, Salt | Apple | Dry, KitUses.Coppice, false, "shelterbelts and lanes"),
			K("Umbrella Pine", TreeC, Asset, TreeDir + "Umbrella Pine.asset", 9, 9, 10, Plant, Warm, Olive | Grass | Coast, Dry, NoUse, false, ""),
			K("Beech", TreeC, Asset, TreeDir + "Beech.asset", 11, 11, 15, Plant, Temp, Broad | Meadow, Carr | Apple, NoUse, false, "beech hangers"),
			K("Jacaranda", TreeC, Asset, TreeDir + "Jacaranda.asset", 8, 8, 9, Plant, Trop | Warm, Settled | Meadow | Savanna, Thw | Dry, NoUse, true, "lilac blossom"),
			K("Larch", TreeC, Asset, TreeDir + "Larch.asset", 5, 5, 18, Plant, Bor | Temp, Conifer | Mount, Wint | Carr, KitUses.TimberYard, false, ""),

			// ---- Trees: the wild's regional species (WildTreeGraphs, baked to WildTree_* prototypes)
			K("Wild Maple", TreeC, Proto, "WildTree_Maple_{1,2}", 9, 9, 12, Plant + ", Second Colour", Temp, Broad, Apple | Carr, NoUse, false, ""),
			K("Autumn Maple", TreeC, Proto, "WildTree_AutumnMaple_{1,2}", 9, 9, 12, Plant + ", Second Colour", Temp, Broad | Settled, Apple | Carr, NoUse, true, "red autumn crown"),
			K("Copper Beech", TreeC, Proto, "WildTree_CopperBeech_{1,2}", 12, 12, 16, Plant, Temp, Broad | Meadow, Carr | Apple, NoUse, true, ""),
			K("Wild Larch", TreeC, Proto, "WildTree_Larch_{1,2}", 5, 5, 18, Plant, Bor, Conifer | Mount, Wint, KitUses.TimberYard, false, "golden larch"),
			K("Italian Cypress", TreeC, Proto, "WildTree_ItalianCypress_{1,2}", 2.5f, 2.5f, 15, Plant, Warm, Olive | Scrub | Settled, Dry, NoUse, false, ""),
			K("Olive", TreeC, Proto, "WildTree_Olive_{1,2}", 6, 6, 6, Plant + ", Silver Colour", Warm, Olive | Scrub, Dry, KitUses.OliveGrove, false, ""),
			K("Wild Acacia", TreeC, Proto, "WildTree_Acacia_{1,2}", 9, 9, 8, Plant, Trop | Warm, Savanna, Dry | Thw, NoUse, false, ""),
			K("Baobab", TreeC, Proto, "WildTree_Baobab_{1,2}", 10, 10, 14, Plant, Trop, Savanna, Dry | Thw, NoUse, true, ""),
			K("Kapok", TreeC, Proto, "WildTree_Kapok_{1,2}", 18, 18, 34, Plant, Trop, Rain, Thw, NoUse, true, "rainforest emergent"),
			K("Blue Spruce", TreeC, Proto, "WildTree_BlueSpruce_{1,2}", 5, 5, 16, Plant, Bor | Pol, Conifer | Mount, Wint, NoUse, false, ""),
			K("Krummholz", TreeC, Proto, "WildTree_Krummholz_{1,2}", 3, 3, 3, Plant + ", Snow Colour", Pol | Bor, Tundra | Mount, Wint, NoUse, false, "wind-stunted conifer"),

			// ---- Trees: the CC0 pack's prototypes (Fair Weather's InstancePrototypes, used by WildCatalogue)
			K("Common Tree", TreeC, Proto, "CommonTree_{1..5}", 9, 9, 13, "", Trop | Temp, Broad | Rain, Carr | Apple | Thw, NoUse, false, "oak, beech; stands in for the rainforest canopy"),
			K("Common Tree Autumn", TreeC, Proto, "CommonTree_Autumn_{1..5}", 9, 9, 11, "", Warm | Temp, Broad | Olive, Carr | Apple | Dry, NoUse, false, "dry-country oak, turning broadleaf"),
			K("Common Tree Blossom", TreeC, Proto, "CommonTree_{1..5}@Blossom", 9, 9, 11, "", Temp, Broad | Meadow, Apple, NoUse, false, "blossom wood"),
			K("Birch Tree", TreeC, Proto, "BirchTree_{1..5}", 5, 5, 14, "", Temp | Bor, Broad | Conifer | Bog, Wint | Carr, NoUse, false, ""),
			K("Golden Birch", TreeC, Proto, "BirchTree_Autumn_{1..5}", 5, 5, 13, "", Bor, Conifer, Wint, NoUse, false, ""),
			K("Pine Tree", TreeC, Proto, "PineTree_{1..5}", 6, 6, 17, "", Warm | Temp | Bor, Conifer | Olive | Mount, Wint | Carr | Dry, KitUses.TimberYard, false, "spruce, fir, stone pine stand-in"),
			K("Willow Tree", TreeC, Proto, "Willow_{1..5}", 9, 9, 11, "", Temp, Wet, Salt | Apple, KitUses.Coppice, false, ""),
			K("Palm Tree", TreeC, Proto, "PalmTree_{1..4}", 5, 5, 13, "", Trop, Coast | Rain | Mangrove, Thw, KitUses.DatePalms, false, "coconut palm"),

			// ---- Trees: the landscape's low-poly unit kits
			K("Conifer Kit", TreeC, Asset, Land + "Conifer.asset", 0.5f, 0.5f, 1, Unit, Bor | Temp, Conifer, AnyWhere, NoUse, false, "three-cone stand-in"),
			K("Broadleaf Kit", TreeC, Asset, Land + "Broadleaf.asset", 0.6f, 0.6f, 1, Unit, Temp, Broad, AnyWhere, NoUse, false, "trunk and blobs stand-in"),
			K("Fruit Tree Kit", TreeC, Asset, Land + "Fruit Tree.asset", 0.7f, 0.7f, 1, Unit, Warm | Temp, Meadow, AnyWhere, KitUses.Orchard, false, "blob with red fruit"),

			// ---- Shrubs (BushGraphs, baked to WildBush_* prototypes)
			K("Broadleaf Shrub", Shrub, Asset, Bushes + "Broadleaf Shrub.asset", 1.4f, 1.4f, 1.4f, Plant, Trop | Temp, Broad | Rain | Settled, AnyWhere, NoUse, false, ""),
			K("Hazel", Shrub, Asset, Bushes + "Hazel.asset", 2.2f, 2.2f, 2.2f, Plant + ", Catkin Colour", Temp, Broad | Settled, Carr | Apple, KitUses.Coppice, false, "coppice stools"),
			K("Holly", Shrub, Asset, Bushes + "Holly.asset", 1.5f, 1.5f, 1.8f, Plant + ", Berry Colour", Temp, Broad | Settled, Carr | Apple, NoUse, false, ""),
			K("Hawthorn", Shrub, Asset, Bushes + "Hawthorn.asset", 1.8f, 1.8f, 1.8f, Plant + ", Blossom Colour", Temp | Warm, Broad | Grass | Meadow, Carr | Apple | Salt, KitUses.Arable, false, "hedging"),
			K("Gorse", Shrub, Asset, Bushes + "Gorse.asset", 1.4f, 1.4f, 1.3f, Plant + ", Flower Colour", Temp | Warm, Heath | Scrub | Coast, Carr | Salt, NoUse, false, ""),
			K("Juniper", Shrub, Asset, Bushes + "Juniper.asset", 1.2f, 1.2f, 1.6f, Plant, Warm | Bor | Pol, Conifer | Heath | Mount | Olive, Wint | Carr | Dry, NoUse, false, ""),
			K("Heather", Shrub, Asset, Bushes + "Heather.asset", 0.8f, 0.8f, 0.5f, Plant + ", Flower Colour", Temp | Bor, Heath | Bog, Carr | Wint, KitUses.Sheepfold, false, ""),
			K("Arctic Willow", Shrub, Asset, Bushes + "Arctic Willow.asset", 0.8f, 0.8f, 0.4f, Plant + ", Catkin Colour", Pol | Bor, Tundra, Wint, NoUse, false, ""),
			K("Lavender", Shrub, Asset, Bushes + "Lavender.asset", 0.8f, 0.8f, 0.7f, Plant + ", Flower Colour", Warm, Olive | Scrub | Settled, Dry, KitUses.Arable, false, "also a field crop"),
			K("Thornbush", Shrub, Asset, Bushes + "Thornbush.asset", 1.8f, 1.8f, 1.6f, Plant, Trop | Warm, Savanna | Scrub, Dry | Thw, NoUse, false, ""),
			K("Tropical Understorey", Shrub, Asset, Bushes + "Tropical Understorey.asset", 2, 2, 2.2f, Plant + ", Flower Colour", Trop, Rain | Mangrove, Thw, NoUse, false, "banana and heliconia"),
			K("Bramble", Shrub, Asset, Bushes + "Bramble.asset", 1.5f, 1.5f, 1.2f, Plant + ", Berry Colour", Temp, Broad | Grass, Carr | Apple, NoUse, false, ""),
			K("Bush Kit", Shrub, Asset, Land + "Bush.asset", 1, 1, 0.6f, Unit, AnyBand, AnyBiome, AnyWhere, NoUse, false, "two-blob stand-in; also greens and lavender rows"),
			K("CC0 Bush", Shrub, Proto, "Bush_{1,2}", 1.5f, 1.5f, 1.3f, "", Warm | Temp, Scrub | Olive, Dry, NoUse, false, "maquis scrub"),
			K("CC0 Berry Bush", Shrub, Proto, "BushBerries_{1,2}", 1.5f, 1.5f, 1.3f, "", Warm | Bor, Scrub | Bog, Dry | Wint, NoUse, false, "myrtle, cloudberry stand-in"),
			K("Cactus", Shrub, Proto, "Cactus_{1..5}", 1.5f, 1.5f, 2.5f, "", Warm, Scrub, Dry, NoUse, false, ""),
			K("Flowering Cactus", Shrub, Proto, "CactusFlowers_{2..5}", 1.5f, 1.5f, 2, "", Warm, Scrub, Dry, NoUse, false, ""),

			// ---- Crops
			K("Wheat", Crop, Asset, Land + "Tuft.asset", 0.2f, 0.2f, 1, "Tuft kit in wheat gold, along Farmland rows", Warm | Temp, Grass | Meadow, Carr | Apple | Dry, KitUses.Arable, false, "LandscapeMap.Crop.Wheat"),
			K("Greens", Crop, Asset, Land + "Bush.asset", 0.4f, 0.4f, 0.45f, "Bush kit in green, along Farmland rows", AnyBand, Grass | Meadow | Settled, AnyWhere, KitUses.Arable | KitUses.Allotments, false, "LandscapeMap.Crop.Greens"),
			K("Lavender Rows", Crop, Asset, Land + "Bush.asset", 0.6f, 0.6f, 0.6f, "Bush kit in lavender, along Farmland rows", Warm, Olive | Scrub, Dry, KitUses.Arable, false, "LandscapeMap.Crop.Lavender"),
			K("Pumpkin", Crop, Asset, Wild + "Pumpkin.asset", 1, 1, 0.5f, "Seed", Warm | Temp, Settled | Meadow, AnyWhere, KitUses.Arable | KitUses.Allotments, false, ""),
			K("Sunflower", Crop, Asset, Wild + "Sunflower.asset", 0.5f, 0.5f, 2, "Seed", Warm | Temp, Grass | Meadow, Dry | Apple, KitUses.Arable, false, ""),
			K("Kale", Crop, Asset, Wild + "Kale.asset", 0.6f, 0.6f, 0.5f, "Seed", Temp | Bor, Settled, AnyWhere, KitUses.Allotments | KitUses.Glasshouse, false, ""),
			K("Tomato", Crop, Asset, Wild + "Tomato.asset", 0.5f, 0.5f, 1.5f, "Seed", Warm | Temp, Settled, AnyWhere, KitUses.Allotments | KitUses.Glasshouse, false, "staked"),

			// ---- Crops (CropGraphs): bamboo, palms, vines, tea and rice, at real size on y = 0
			K("Bamboo Culm", Crop, Asset, Crop_ + "Bamboo Culm.asset", 0.3f, 0.3f, 1, "Seed, Colour, Culm Colour", Trop | Warm, Rain | Settled | Wet, Thw | Apple, KitUses.Bamboo, false, "one culm at height 1 with leaf sprays; scale it, it is what clumps and groves instance"),
			K("Bamboo Clump", Crop, Asset, Crop_ + "Bamboo Clump.asset", 2.6f, 2.6f, 8, "Seed, Colour, Culm Colour, Height, Radius, Culm Spacing", Trop | Warm, Rain | Settled | Wet, Thw | Apple, KitUses.Bamboo, false, "6-8 segmented culms leaning, drooping leaf sprays"),
			K("Bamboo Grove", Crop, Asset, Crop_ + "Bamboo Grove.asset", 12, 12, 9, "Seed, Colour, Culm Colour, Height, Radius, Culm Spacing", Trop | Warm, Rain | Settled | Wet, Thw, KitUses.Bamboo, true, "culms scattered over a disc; the grove is the hero of a bamboo cell"),
			K("Date Palm", TreeC, Asset, Crop_ + "Date Palm.asset", 7, 7, 12, "Seed, Colour, Fruit Colour, Trunk Colour, Height", Trop | Warm, Scrub | Savanna | Coast | Settled, Dry | Salt, KitUses.DatePalms, true, "ringed trunk, three tiers of long arched fronds, hanging orange bunches"),
			K("Fan Palm", TreeC, Asset, Crop_ + "Fan Palm.asset", 3.5f, 3.5f, 6, "Seed, Colour, Trunk Colour, Height", Warm | Trop, Scrub | Coast | Settled, Dry | Salt | Thw, NoUse, false, "short trunk, round pleated fans on stalks"),
			K("Vineyard Row", Crop, Asset, Crop_ + "Vineyard Row.asset", 20, 1, 1.75f, "Curve, Seed, Colour, Grape Colour, Height, Post Spacing, Vine Spacing", Warm | Temp, Meadow | Olive | Settled, Dry | Apple | Carr, KitUses.Vineyard, false, "posts, two wires, a leaf curtain with the fruiting zone clear, vines with grape bunches; follows a curve"),
			K("Tea Row", Crop, Asset, Crop_ + "Tea Row.asset", 20, 1.1f, 0.85f, "Curve, Seed, Colour, Flush Colour, Width, Height", Trop | Warm | Temp, Mount | Settled | Rain, Thw | Apple, KitUses.Tea, false, "clipped flat-topped bushes, pale new growth on top; follows a contour curve"),
			K("Paddy Terrace", Crop, Asset, Crop_ + "Paddy Terrace.asset", 14, 8, 0.8f, "Seed, Width, Depth, Growth, Ripeness, Water Level, Spacing, Colour, Ripe Colour, Soil Colour, Water Colour, Bund Colour", Trop | Warm, Wet | Settled | Grass, Thw | Apple, KitUses.Paddy, false, "flooded terrace: grassy bund and 1 m bank, water, rice hills in rows; stack downslope with RiserDrop and TerraceGap"),
			K("Paddy Terraces", Crop, Asset, Crop_ + "Paddy Terraces.asset", 15, 25, 4, "Seed, Steps, Width, Depth, Growth, Ripeness", Trop | Warm, Wet | Settled | Grass, Thw | Apple, KitUses.Paddy, true, "Steps paddy terraces stepping down a slope: the view and the planner's template"),
			// ---- Ground cover
			K("Tuft", Ground, Asset, Land + "Tuft.asset", 0.2f, 0.2f, 0.7f, Unit, AnyBand, AnyBiome, AnyWhere, NoUse, false, "grass tuft kit"),
			K("Flower", Ground, Asset, Land + "Flower.asset", 0.15f, 0.15f, 0.7f, Unit, Mild, Meadow | Settled, AnyWhere, NoUse, false, "wildflower kit"),
			K("Reeds Kit", Ground, Asset, Land + "Reeds.asset", 0.3f, 0.3f, 1.4f, Unit, AnyBand, Wet | Bog | Mangrove, AnyWhere, KitUses.Aquaculture, false, ""),
			K("Rock Kit", Ground, Asset, Land + "Rock.asset", 1, 0.8f, 0.6f, Unit, AnyBand, AnyBiome, AnyWhere, NoUse, false, "also ice boulders in blue-white"),
			K("Log Kit", Ground, Asset, Land + "Log.asset", 1.6f, 0.3f, 0.3f, Unit, AnyBand, Coast | Broad | Conifer, AnyWhere, NoUse, false, "driftwood"),
			K("Fern", Ground, Asset, Wild + "Fern.asset", 1, 1, 0.8f, "Seed", Trop | Temp | Bor, Broad | Rain | Conifer, AnyWhere, NoUse, false, ""),
			K("Reeds", Ground, Asset, Wild + "Reeds.asset", 0.5f, 0.5f, 1.6f, "Seed", AnyBand, Wet | Bog | Mangrove, AnyWhere, NoUse, false, "with cattails"),
			K("Tussock", Ground, Asset, Wild + "Tussock.asset", 0.5f, 0.5f, 0.5f, "Seed, Colour", AnyBand, Tundra | Heath | Grass | Savanna, AnyWhere, KitUses.Sheepfold, false, ""),
			K("Rock", Ground, Asset, Wild + "Rock.asset", 1, 1, 0.7f, "Seed, Moss", AnyBand, AnyBiome, AnyWhere, KitUses.Quarry, false, ""),
			K("Mossy Rock", Ground, Asset, Wild + "Mossy Rock.asset", 1, 1, 0.7f, "Seed", Trop | Temp | Bor, Broad | Rain | Conifer, AnyWhere, NoUse, false, ""),
			K("Stump", Ground, Asset, Wild + "Stump.asset", 0.8f, 0.8f, 0.6f, "Seed", Temp | Bor, Broad | Conifer, AnyWhere, KitUses.TimberYard | KitUses.Coppice, false, "tidy cut stump"),
			K("Mossy Log", Ground, Asset, Wild + "Mossy Log.asset", 3, 0.8f, 0.6f, "Seed", Temp | Bor, Broad | Conifer, AnyWhere, KitUses.TimberYard, false, "against the no-clutter rule outside wild woods"),
			K("CC0 Ground Plants", Ground, Proto, "Plant_{1..5}", 1, 1, 1, "", AnyBand, AnyBiome, AnyWhere, NoUse, false, "ferns, meadow plants, grasses by band"),
			K("CC0 Rocks", Ground, Proto, "Rock_{1..7}, Rock_Moss_{1..7}", 2, 2, 1.5f, "", AnyBand, AnyBiome, AnyWhere, NoUse, false, ""),
			K("CC0 Stump and Log", Ground, Proto, "TreeStump, WoodLog_Moss", 1, 1, 0.6f, "", Temp | Bor | Pol, Broad | Conifer | Tundra, AnyWhere, NoUse, false, ""),

			// ---- Places and biomes from the landscape scene: how the pieces were combined (reference)
			K("City", Place, Asset, Land + "City.asset", 400, 400, 60, "Centre", Mild, Settled, FW | Apple, NoUse, false, "eight spokes and four rings, four quarters"),
			K("District", Place, Asset, Land + "District.asset", 150, 150, 40, "Paths, Biomes, Building A/B, Hero", Mild, Settled, AnyWhere, NoUse, false, "a quarter of plots, two building graphs and a hero"),
			K("City Park", Place, Asset, Land + "City Park.asset", 100, 100, 12, "Centre", Mild, Settled, AnyWhere, NoUse, false, "trees, grass, flowers"),
			K("Market Town", Place, Asset, Land + "Town.asset", 250, 250, 22, "Centre", Warm | Temp, Settled, AnyWhere, NoUse, false, "grid round a square with the fountain and civic hall"),
			K("Village", Place, Asset, Land + "Village.asset", 150, 120, 18, "Centre", Warm | Temp, Settled, Dry, NoUse, false, "earth houses on a winding lane, great oak on the green"),
			K("Ruins Place", Place, Asset, Land + "Ruins.asset", 80, 80, 9, "Centre", AnyBand, AnyBiome, HA, NoUse, false, "worn lane, foundations, tower stump"),
			K("Stewardship Post", Place, Asset, Land + "Stewardship.asset", 160, 120, 24, "Centre", AnyBand, AnyBiome, HA, KitUses.Research | KitUses.SeedBank | KitUses.SolarField, false, "villas, weather mast, seed station, solar array, pad"),
			K("Forest", Place, Asset, Land + "Forest.asset", 0, 0, 20, "(biome cells)", Temp | Bor, Broad | Conifer, AnyWhere, NoUse, false, "Kerr seeding, one species a wood, two elder heroes"),
			K("Grassland", Place, Asset, Land + "Grassland.asset", 0, 0, 10, "(biome cells)", Warm, Grass, Dry, NoUse, false, "tufts, bushes, cypress and umbrella pine"),
			K("Meadow", Place, Asset, Land + "Meadow.asset", 0, 0, 10, "(biome cells)", Temp, Meadow, Apple | Carr, NoUse, false, "flowers, boundary trees"),
			K("Scrub", Place, Asset, Land + "Scrub.asset", 0, 0, 8, "(biome cells)", Warm, Scrub, Dry, NoUse, false, "thickets, rocks, acacia"),
			K("Orchard", Place, Asset, Land + "Orchard.asset", 0, 0, 5, "(biome cells)", Warm | Temp, Meadow, Apple | Dry, KitUses.Orchard, false, "rows of one fruit per region"),
			K("Farmland", Place, Asset, Land + "Farmland.asset", 0, 0, 7, "(biome cells)", Warm | Temp, Grass | Meadow, HA, KitUses.Arable, false, "patchwork fields by LandscapeMap.Field, barn or greenhouse per field"),
			K("Marsh", Place, Asset, Land + "Marsh.asset", 0, 0, 8, "(biome cells)", AnyBand, Wet, Salt, NoUse, false, "reed beds, willows"),
			K("Beach", Place, Asset, Land + "Beach.asset", 0, 0, 10, "(biome cells)", Trop | Warm, Coast, Salt | Thw, NoUse, false, "dune grass, driftwood, palms"),
			K("Mountain", Place, Asset, Land + "Mountain.asset", 0, 0, 5, "(biome cells)", Cool, Mount, Carr | Wint, NoUse, false, "boulders, dwarf pine and larch"),
			K("Tundra", Place, Asset, Land + "Tundra.asset", 0, 0, 1, "(biome cells)", Pol | Bor, Tundra, Wint, NoUse, false, "low shrubs, lichened rocks"),
			K("Ice", Place, Asset, Land + "Ice.asset", 0, 0, 4, "(biome cells)", Pol, KitBiomes.Ice, Wint, NoUse, false, "blue-white boulders"),
			K("Waters", Place, Asset, Land + "Waters.asset", 0, 0, 8, "(biome cells)", AnyBand, Coast | Wet, AnyWhere, NoUse, false, "sailboats on the lake and sea"),

			// ---- Industry (IndustryGraphs): the structures for the cells round a settlement, nodes in Nodes/World/Industry
			K("Sheepfold", Farm, Asset, IND + "Sheepfold.asset", 20, 27, 2.7f, "Radius, Seed", Temp | Bor | Pol, Heath | Mount | Grass | Meadow | Tundra, Carr | Wint | HA, KitUses.Sheepfold, false, "round dry-stone fold with a timber gate, inner pen and a stone shelter with a turf solar roof"),
			K("Salt Pans", Industry, Asset, IND + "Salt Pans.asset", 36, 28, 3.3f, "Width, Depth, Seed", Trop | Warm, Coast | Wet | Scrub | Savanna, Salt | Dry, KitUses.SaltPans, true, "grid of clay-walled evaporation pans, white heaps, a rake shed"),
			K("Quarry", Industry, Asset, IND + "Quarry.asset", 26, 36, 16, "Width, Depth, Height, Seed", Warm | Temp | Bor, Mount | Heath | Grass | Meadow, Carr | Wint | Dry | HA, KitUses.Quarry, true, "three-bench cut face in a hillside, a jib crane and a stone-dressing shed"),
			K("Brickworks", Industry, Asset, IND + "Brickworks.asset", 42, 30, 26, "Width, Depth, Seed", Warm | Temp, Grass | Meadow | Settled, AnyWhere, KitUses.Brickworks, true, "long vaulted kiln hall with a tall chimney and louvred drying sheds"),
			K("Small Hydro", Energy, Asset, IND + "Small Hydro.asset", 24, 20, 5, "Width, Depth, Seed", Temp | Bor | Pol, Mount | Broad | Conifer | Wet, Carr | Wint | Apple | HA, KitUses.Hydro, false, "weir on a stone leat, a footbridge, penstock and a planted turbine house"),
			K("Working Lighthouse", CivicC, Asset, IND + "Lighthouse.asset", 20, 18, 28, "Height, Seed", AnyBand, Coast, Salt | Carr | HA, NoUse, true, "white tapered tower, glazed lantern with a real lamp, keeper's cottage"),
			K("Polar Station", Industry, Asset, IND + "Polar Station.asset", 30, 14, 9, "Modules, Length, Radius, Mast, Seed", Pol | Bor, Tundra | Ice | Mount, Wint, KitUses.Research, true, "rounded pods on legs joined by glazed walkways, with a radio and weather mast"),
			K("Polar Station Module", Industry, Asset, IND + "Polar Station Module.asset", 8, 14, 5, "Length, Radius, Seed", Pol | Bor, Tundra | Ice | Mount, Wint, KitUses.Research, false, "one insulated pod on legs with a stair and deck"),
			K("Polar Mast", Industry, Asset, IND + "Polar Mast.asset", 12, 12, 13, "Height, Seed", Pol | Bor, Tundra | Ice | Mount, Wint, KitUses.Research, false, "guyed radio and weather mast with a dish and a screen"),
			K("Timber Yard", Industry, Asset, IND + "Timber Yard.asset", 28, 22, 6.5f, "Width, Depth, Seed", Temp | Bor, Broad | Conifer | Meadow, AnyWhere, KitUses.TimberYard | KitUses.Coppice, false, "open drying barn of stickered boards, cross-stacks and a log deck"),

			// ---- Ruins and landmarks (code-built): HumbleAbode.LandmarkRuins and LandmarkPosts, meshes in code, no graph asset
			K("Ruin Foundations (code)", Ruin, Code, "HumbleAbode.LandmarkRuins.Foundation", 18, 12, 2.5f, "hx 4-9, hz 3-6", AnyBand, AnyBiome, HA, NoUse, false, "code only: broken mossed foundation walls"),
			K("Round Tower Stump (code)", Ruin, Code, "HumbleAbode.LandmarkRuins.Tower", 8.4f, 8.4f, 5, "radius 2.6-4.2", AnyBand, AnyBiome, HA, NoUse, false, "code only: broken round tower"),
			K("Colonnade (code)", Ruin, Code, "HumbleAbode.LandmarkRuins.Colonnade", 24, 10, 6, "count 4-7, alongX", AnyBand, AnyBiome, HA, NoUse, true, "code only: columns on plinths, some fallen"),
			K("Long Broken Wall (code)", Ruin, Code, "HumbleAbode.LandmarkRuins.Wall", 24, 1, 2.8f, "from, to, height", AnyBand, AnyBiome, HA, NoUse, false, "code only: long mossed wall, broken at the top"),
			K("Fallen Block (code)", Ruin, Code, "HumbleAbode.LandmarkRuins.Rubble", 1, 1, 0.6f, "p", AnyBand, AnyBiome, HA, NoUse, false, "code only: askew half-sunk stone block"),
			K("Stewardship House (code)", CivicC, Code, "HumbleAbode.LandmarkPosts.Build", 14, 11, 5, "region", AnyBand, AnyBiome, HA, KitUses.Research, false, "code only: single-storey villa with a lamp and a planted roof"),
			K("Weather Mast (code)", CivicC, Code, "HumbleAbode.LandmarkPosts.WeatherMast", 24, 24, 24, "at", AnyBand, AnyBiome, HA, KitUses.Research, false, "code only: guyed lattice mast, duplicate of the graph"),
			K("Seed Station (code)", CivicC, Code, "HumbleAbode.LandmarkPosts.SeedStation", 30, 20, 9, "rng", AnyBand, AnyBiome, HA, KitUses.SeedBank, false, "code only: dome and silos, duplicate of the graph"),
			K("Solar Array (code)", Energy, Code, "HumbleAbode.LandmarkPosts.SolarArray", 52, 18, 17, "kit", AnyBand, AnyBiome, HA, KitUses.SolarField, false, "code only: sunflower heads on masts, duplicate of the graph"),

			// ---- Industry (IndustryGraphs): the structures for the cells round a settlement, nodes in Nodes/World/Industry
			K("Sheepfold", Farm, Asset, IND + "Sheepfold.asset", 20, 27, 2.7f, "Radius, Seed", Temp | Bor | Pol, Heath | Mount | Grass | Meadow | Tundra, Carr | Wint | HA, KitUses.Sheepfold, false, "round dry-stone fold with a timber gate, inner pen and a stone shelter with a turf solar roof"),
			K("Salt Pans", Industry, Asset, IND + "Salt Pans.asset", 36, 28, 3.3f, "Width, Depth, Seed", Trop | Warm, Coast | Wet | Scrub | Savanna, Salt | Dry, KitUses.SaltPans, true, "grid of clay-walled evaporation pans, white heaps, a rake shed"),
			K("Quarry", Industry, Asset, IND + "Quarry.asset", 26, 36, 16, "Width, Depth, Height, Seed", Warm | Temp | Bor, Mount | Heath | Grass | Meadow, Carr | Wint | Dry | HA, KitUses.Quarry, true, "three-bench cut face in a hillside, a jib crane and a stone-dressing shed"),
			K("Brickworks", Industry, Asset, IND + "Brickworks.asset", 42, 30, 26, "Width, Depth, Seed", Warm | Temp, Grass | Meadow | Settled, AnyWhere, KitUses.Brickworks, true, "long vaulted kiln hall with a tall chimney and louvred drying sheds"),
			K("Small Hydro", Energy, Asset, IND + "Small Hydro.asset", 24, 20, 5, "Width, Depth, Seed", Temp | Bor | Cool, Mount | Broad | Conifer | Wet, Carr | Wint | Apple | HA, KitUses.Hydro, false, "weir on a stone leat, a footbridge, penstock and a planted turbine house"),
			K("Working Lighthouse", CivicC, Asset, IND + "Lighthouse.asset", 20, 18, 28, "Height, Seed", AnyBand, Coast, Salt | Carr | HA, NoUse, true, "white tapered tower, glazed lantern with a real lamp, keeper's cottage"),
			K("Polar Station", Industry, Asset, IND + "Polar Station.asset", 30, 14, 9, "Modules, Length, Radius, Mast, Seed", Pol | Bor, Tundra | Ice | Mount, Wint, KitUses.Research, true, "rounded pods on legs joined by glazed walkways, with a radio and weather mast"),
			K("Polar Station Module", Industry, Asset, IND + "Polar Station Module.asset", 8, 14, 5, "Length, Radius, Seed", Pol | Bor, Tundra | Ice | Mount, Wint, KitUses.Research, false, "one insulated pod on legs with a stair and deck"),
			K("Polar Mast", Industry, Asset, IND + "Polar Mast.asset", 12, 12, 13, "Height, Seed", Pol | Bor, Tundra | Ice | Mount, Wint, KitUses.Research, false, "guyed radio and weather mast with a dish and a screen"),
			K("Timber Yard", Industry, Asset, IND + "Timber Yard.asset", 28, 22, 6.5f, "Width, Depth, Seed", Temp | Bor, Broad | Conifer | Meadow, AnyWhere, KitUses.TimberYard | KitUses.Coppice, false, "open drying barn of stickered boards, cross-stacks and a log deck"),

			// ---- Ruins and landmarks (code-built): HumbleAbode.LandmarkRuins and LandmarkPosts, meshes in code, no graph asset
			K("Ruin Foundations (code)", Ruin, Code, "HumbleAbode.LandmarkRuins.Foundation", 18, 12, 2.5f, "hx 4-9, hz 3-6", AnyBand, AnyBiome, HA, NoUse, false, "code only: broken mossed foundation walls"),
			K("Round Tower Stump (code)", Ruin, Code, "HumbleAbode.LandmarkRuins.Tower", 8.4f, 8.4f, 5, "radius 2.6-4.2", AnyBand, AnyBiome, HA, NoUse, false, "code only: broken round tower"),
			K("Colonnade (code)", Ruin, Code, "HumbleAbode.LandmarkRuins.Colonnade", 24, 10, 6, "count 4-7, alongX", AnyBand, AnyBiome, HA, NoUse, true, "code only: columns on plinths, some fallen"),
			K("Long Broken Wall (code)", Ruin, Code, "HumbleAbode.LandmarkRuins.Wall", 24, 1, 2.8f, "from, to, height", AnyBand, AnyBiome, HA, NoUse, false, "code only: long mossed wall, broken at the top"),
			K("Fallen Block (code)", Ruin, Code, "HumbleAbode.LandmarkRuins.Rubble", 1, 1, 0.6f, "p", AnyBand, AnyBiome, HA, NoUse, false, "code only: askew half-sunk stone block"),
			K("Stewardship House (code)", CivicC, Code, "HumbleAbode.LandmarkPosts.Build", 14, 11, 5, "region", AnyBand, AnyBiome, HA, KitUses.Research, false, "code only: single-storey villa with a lamp and a planted roof"),
			K("Weather Mast (code)", CivicC, Code, "HumbleAbode.LandmarkPosts.WeatherMast", 24, 24, 24, "at", AnyBand, AnyBiome, HA, KitUses.Research, false, "code only: guyed lattice mast, duplicate of the graph"),
			K("Seed Station (code)", CivicC, Code, "HumbleAbode.LandmarkPosts.SeedStation", 30, 20, 9, "rng", AnyBand, AnyBiome, HA, KitUses.SeedBank, false, "code only: dome and silos, duplicate of the graph"),
			K("Solar Array (code)", Energy, Code, "HumbleAbode.LandmarkPosts.SolarArray", 52, 18, 17, "kit", AnyBand, AnyBiome, HA, KitUses.SolarField, false, "code only: sunflower heads on masts, duplicate of the graph"),
		};

		/// Everything of one category
		public static IEnumerable<KitItem> Of(KitCategory category) => All.Where(k => k.Category == category);

		/// Everything of one category that suits a province (any of the flags given)
		public static IEnumerable<KitItem> For(KitProvinces province, KitCategory category) =>
			All.Where(k => k.Category == category && (k.Provinces & province) != 0);

		/// Homes for a province
		public static IEnumerable<KitItem> Dwellings(KitProvinces province) => For(province, KitCategory.Dwelling);

		/// Heroes (stand-out buildings, trees, features) for a province
		public static IEnumerable<KitItem> Heroes(KitProvinces province) => All.Where(k => k.Hero && (k.Provinces & province) != 0);

		/// Trees that grow in a biome
		public static IEnumerable<KitItem> Trees(KitBiomes biome) => All.Where(k => k.Category == KitCategory.Tree && (k.Biomes & biome) != 0);

		/// Trees that grow in a climate band
		public static IEnumerable<KitItem> Trees(ClimateBand band) => All.Where(k => k.Category == KitCategory.Tree && (k.Bands & Band(band)) != 0);

		/// Shrubs that grow in a biome
		public static IEnumerable<KitItem> Shrubs(KitBiomes biome) => All.Where(k => k.Category == KitCategory.Shrub && (k.Biomes & biome) != 0);

		/// Everything a farm or industry designation can use (buildings, crops, trees, boundaries)
		public static IEnumerable<KitItem> ForUse(KitUses use) => All.Where(k => (k.Uses & use) != 0);

		/// The farm buildings for a farm or industry designation
		public static IEnumerable<KitItem> FarmBuildings(KitUses use) =>
			ForUse(use).Where(k => k.Category is KitCategory.FarmBuilding or KitCategory.Industry or KitCategory.Energy);

		/// The crops for a farm designation
		public static IEnumerable<KitItem> Crops(KitUses use) => ForUse(use).Where(k => k.Category == KitCategory.Crop);

		/// A piece by name, or null
		public static KitItem Find(string name) => All.FirstOrDefault(k => k.Name == name);

		/// A climate band as the kit's flag
		public static KitBands Band(ClimateBand band) => (KitBands)(1 << (int)band);

		/// A province by its name ("Dryfield"), None if it isn't one
		public static KitProvinces Province(string name) => System.Enum.TryParse(name, out KitProvinces p) ? p : KitProvinces.None;

		private static KitItem K(string name, KitCategory category, KitSource source, string path, float width, float depth, float height, string inputs,
			KitBands bands, KitBiomes biomes, KitProvinces provinces, KitUses uses, bool hero, string note) =>
			new(name, category, source, path, new Vector2(width, depth), height, inputs, bands, biomes, provinces, uses, hero, note);
	}
}
