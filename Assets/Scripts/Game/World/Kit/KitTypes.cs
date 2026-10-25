using System;
using UnityEngine;

namespace World
{
	/// What a kit piece is for, as the builders ask for it
	public enum KitCategory
	{
		Dwelling,
		Civic,
		Shop,
		FarmBuilding,
		Industry,
		Energy,
		Transit,
		WaterFeature,
		Boundary,
		StreetProp,
		Tree,
		Shrub,
		Crop,
		GroundCover,
		/// A piece of a building or of another kit (a door, a roof, a crown), not placed alone
		Part,
		Ruin,
		/// A whole place or biome graph from the landscape scene: reference for how the pieces were combined
		Place,
	}

	/// Where a piece's geometry comes from
	public enum KitSource
	{
		/// A saved graph asset; Path is its asset path
		GraphAsset,
		/// A graph an editor class builds in memory (or saves on its menu); Path is "Class: name"
		GraphBuilder,
		/// C# mesh code, not a graph; Path is "Type.Method"
		CodeBuilt,
		/// A baked prototype in the instance library; Path is the prototype name pattern
		Prototype,
	}

	/// Humble Abode's six provinces, and Fair Weather's ring as a seventh lineage
	[Flags]
	public enum KitProvinces
	{
		None = 0,
		Dryfield = 1,
		Saltmere = 2,
		Thwaite = 4,
		Carrowmoor = 8,
		Appleforth = 16,
		Wintermarch = 32,
		FairWeather = 64,
		HumbleAbode = Dryfield | Saltmere | Thwaite | Carrowmoor | Appleforth | Wintermarch,
		All = HumbleAbode | FairWeather,
	}

	/// The climate bands (HumbleAbode.ClimateBand) as flags, so a piece can suit several
	[Flags]
	public enum KitBands
	{
		None = 0,
		Tropical = 1,
		Warm = 2,
		Temperate = 4,
		Boreal = 8,
		Polar = 16,
		All = Tropical | Warm | Temperate | Boreal | Polar,
	}

	/// The kinds of country the world builder's biome cells take (the design's list, by band)
	[Flags]
	public enum KitBiomes
	{
		None = 0,
		Rainforest = 1 << 0,
		Mangrove = 1 << 1,
		Savanna = 1 << 2,
		DryScrub = 1 << 3,
		OliveCountry = 1 << 4,
		Broadleaf = 1 << 5,
		Meadow = 1 << 6,
		Heath = 1 << 7,
		Conifer = 1 << 8,
		Bog = 1 << 9,
		Tundra = 1 << 10,
		Ice = 1 << 11,
		Coast = 1 << 12,
		Wetland = 1 << 13,
		Mountain = 1 << 14,
		Grassland = 1 << 15,
		/// Built-up ground: streets, squares, gardens
		Settled = 1 << 16,
		All = (1 << 17) - 1,
	}

	/// The farm and industry designations a settlement's cells take (the design's layer 5)
	[Flags]
	public enum KitUses : long
	{
		None = 0,
		Allotments = 1L << 0,
		Arable = 1L << 1,
		Paddy = 1L << 2,
		Tea = 1L << 3,
		Orchard = 1L << 4,
		Vineyard = 1L << 5,
		OliveGrove = 1L << 6,
		DatePalms = 1L << 7,
		Coppice = 1L << 8,
		Bamboo = 1L << 9,
		Sheepfold = 1L << 10,
		Dairy = 1L << 11,
		Aquaculture = 1L << 12,
		Kelp = 1L << 13,
		Glasshouse = 1L << 14,
		SolarField = 1L << 15,
		WindFarm = 1L << 16,
		Hydro = 1L << 17,
		Quarry = 1L << 18,
		Brickworks = 1L << 19,
		SaltPans = 1L << 20,
		TimberYard = 1L << 21,
		RailDepot = 1L << 22,
		Research = 1L << 23,
		Observatory = 1L << 24,
		Monastery = 1L << 25,
		SeedBank = 1L << 26,
		FestivalGround = 1L << 27,
	}

	/// One piece of the kit: what it is, where its geometry comes from, its rough size and where it belongs
	public sealed class KitItem
	{
		public readonly string Name;
		public readonly KitCategory Category;
		public readonly KitSource Source;
		/// Asset path, "Class: name" for a builder, "Type.Method" for code, or a prototype name pattern
		public readonly string Path;
		/// Rough plan size, width along the front by depth (m); for a unit-height plant, its usual spread
		public readonly Vector2 Footprint;
		/// Rough height (m); for a unit-height plant, its usual height in the world
		public readonly float Height;
		/// Its graph inputs, as the graph names them
		public readonly string Inputs;
		public readonly KitBands Bands;
		public readonly KitBiomes Biomes;
		public readonly KitProvinces Provinces;
		public readonly KitUses Uses;
		/// Made to answer "why am I here?": a place's hero
		public readonly bool Hero;
		public readonly string Note;

		public KitItem(string name, KitCategory category, KitSource source, string path, Vector2 footprint, float height, string inputs,
			KitBands bands, KitBiomes biomes, KitProvinces provinces, KitUses uses, bool hero, string note)
		{
			Name = name;
			Category = category;
			Source = source;
			Path = path;
			Footprint = footprint;
			Height = height;
			Inputs = inputs;
			Bands = bands;
			Biomes = biomes;
			Provinces = provinces;
			Uses = uses;
			Hero = hero;
			Note = note;
		}

		public override string ToString() => $"{Name} ({Category}, {Footprint.x:0.#} x {Footprint.y:0.#} x {Height:0.#} m)";
	}
}
