using System;

namespace World
{
	/// The exhibits Fair Weather's builders chose: each region is a curated kind of country, set beside the others as
	/// no nature would. Stored as its number; appended to, never reordered
	public enum RingExhibit
	{
		GardenTerraces,
		OrchardValley,
		RiceTerraces,
		TeaHills,
		VineyardSlopes,
		Meadow,
		DryGarden,
		Heath,
		Wetland,
		LakeShore,
		BambooGrove,
		CloudForest,
		PineWood,
		BirchWood,
		BeechWood,
		Arboretum,
		AlpineGarden,
	}

	/// What an exhibit is made of: the planet biome whose kit it borrows, what grows where nobody farms, what its
	/// farms grow, what its industry makes, and its hero (the thing a visitor comes to see)
	public readonly struct ExhibitKind
	{
		public readonly string Title;
		public readonly Biome Nature;
		public readonly Use Wild, Farm, Industry;
		public readonly bool Wooded;
		public readonly string Hero;
		/// First parts for the names of villages in it
		public readonly string[] Words;

		public ExhibitKind(string title, Biome nature, Use wild, Use farm, Use industry, bool wooded, string hero, string[] words)
		{
			Title = title;
			Nature = nature;
			Wild = wild;
			Farm = farm;
			Industry = industry;
			Wooded = wooded;
			Hero = hero;
			Words = words;
		}
	}

	/// One of the generator's land-use regions, as the ring planner reads it, and the exhibit chosen for it
	[Serializable]
	public class RingRegion
	{
		public int id;
		public string name;
		/// The old land use's name (Forest, City, Suburb, Farmland, Rural, Lake, Mountain, Parkland)
		public string landUse;
		/// Voronoi site and centroid, ring metres (s along the ring, a across it, 0 on the canal)
		public float siteS, siteA, s, a;
		public int exhibit;
		public string hero;
		public int[] neighbours;
		public int cells;
	}

	/// One biome cell: a convex piece of one region on one side of the canal, about 75 m across
	[Serializable]
	public class RingCell
	{
		public int id;
		/// Site and centroid (ring metres); side -1 or +1 of the canal
		public float s, a, cs, ca;
		public float area;
		public int region, side, exhibit;
		public int claim;
		public int use;
		public int owner = -1;
		public int ring;
		public bool edge;
		public int[] neighbours;
		/// The polygon, flattened s, a, anticlockwise, unwrapped near the site (s may run past the seam)
		public float[] pts;
	}

	/// A stop on the central tram: the old stations, plus a halt for each village
	[Serializable]
	public class RingStation
	{
		public int id;
		public string name;
		/// "central", "halt" or "village halt"
		public string grade;
		public float s;
		public int settlement = -1;
		/// Whether a footbridge crosses the canal here (the only crossings there are)
		public bool bridge;
	}

	[Serializable]
	public class RingSettlement
	{
		public int id;
		public string name;
		public int kind;
		public int side;
		public int[] cells;
		/// Centre (ring metres): layouts' local x is s minus this s, wrapped; local y is a
		public float s, a;
		public int station = -1;
		/// The farm and industry this place designates for the cells round it (World.Use)
		public int farm, industry;
		public string hero;
	}

	/// The central river and tram, claimed first: nothing else may stand in |a| &lt; quayHalfWidth but bridges
	[Serializable]
	public class RingSpine
	{
		public float canalHalfWidth, quayHalfWidth, tramA, tramHeight, waterLevel;
	}

	/// Fair Weather's world plan: the same layers as Humble Abode's, on a strip closed round the ring
	[Serializable]
	public class RingPlan
	{
		public string world;
		public int seed;
		/// The ring's floor: length round (m), half width (m), radius (m)
		public float length, halfWidth, radius;
		public float cellSpacing;
		public RingSpine spine;
		public string[] exhibitNames, useNames, kindNames, pathKindNames, blockClassNames, claimNames;
		public RingRegion[] regions;
		public RingCell[] cells;
		public RingStation[] stations;
		public RingSettlement[] settlements;
		/// Paths, blocks and plots per settlement, in local metres (x along the ring from the settlement's s, y = a)
		public PlanLayout[] layouts;
		public string[] timings;
	}

	public static class RingExhibits
	{
		private static readonly string[] Common = { "Cane", "Fern", "Lark", "Linnet", "Willow", "Wren", "Clover", "Sorrel" };

		public static readonly ExhibitKind[] Kinds =
		{
			new ExhibitKind("garden terraces", Biome.Meadow, Use.WildMeadow, Use.Gardens, Use.Glasshouses, false,
				"a hanging garden stepping down to the canal", new[] { "Terrace", "Arbour", "Trellis", "Rose", "Lavender" }),
			new ExhibitKind("orchard valley", Biome.Broadleaf, Use.OakWood, Use.Orchard, Use.SeedBank, false,
				"an old grafted apple tree bearing twelve kinds", new[] { "Apple", "Quince", "Damson", "Medlar", "Pear" }),
			new ExhibitKind("rice terraces", Biome.Paddy, Use.BambooGrove, Use.Paddies, Use.FishPonds, false,
				"a water wheel feeding forty stepped paddies", new[] { "Paddy", "Lotus", "Heron", "Egret", "Sedge" }),
			new ExhibitKind("tea hills", Biome.Rainforest, Use.EvergreenWood, Use.TeaTerraces, Use.Glasshouses, false,
				"a tea pavilion on stilts over the clipped rows", new[] { "Camellia", "Jasmine", "Mist", "Cloud", "Leaf" }),
			new ExhibitKind("vineyard slopes", Biome.Olive, Use.WildScrub, Use.Vineyard, Use.SolarFlowers, false,
				"a white press-house cut into the slope", new[] { "Vine", "Muscat", "Cork", "Rosemary", "Fig" }),
			new ExhibitKind("meadow", Biome.Meadow, Use.WildMeadow, Use.Arable, Use.SolarFlowers, false,
				"a single great lime tree in a sea of flowers", new[] { "Cowslip", "Poppy", "Clover", "Buttercup", "Lark" }),
			new ExhibitKind("dry garden", Biome.Scrub, Use.WildScrub, Use.OliveGrove, Use.SolarFlowers, false,
				"a dragon tree in a raked gravel court", new[] { "Agave", "Thyme", "Sage", "Olive", "Cistus" }),
			new ExhibitKind("heath", Biome.Heath, Use.WildHeath, Use.Sheepfold, Use.SolarFlowers, false,
				"a standing ring of white stones in the heather", new[] { "Heather", "Gorse", "Ling", "Whin", "Stonechat" }),
			new ExhibitKind("wetland", Biome.Bog, Use.WildBog, Use.FishPonds, Use.SmallHydro, false,
				"a boardwalk to a bird hide on a reed island", new[] { "Reed", "Bittern", "Rush", "Moorhen", "Iris" }),
			new ExhibitKind("lake shore", Biome.Lake, Use.WildMeadow, Use.FishPonds, Use.SmallHydro, false,
				"a glass boathouse on the water", new[] { "Mere", "Tarn", "Grebe", "Swan", "Water" }),
			new ExhibitKind("bamboo grove", Biome.Rainforest, Use.BambooGrove, Use.Bamboo, Use.TimberYard, true,
				"a cathedral of giant bamboo forty metres high", new[] { "Bamboo", "Cane", "Panda", "Lantern", "Jade" }),
			new ExhibitKind("cloud forest", Biome.Rainforest, Use.Rainforest, Use.TeaTerraces, Use.ResearchCampus, true,
				"a strangler fig hung with mist nets and orchids", new[] { "Orchid", "Mist", "Fern", "Moss", "Bromeliad" }),
			new ExhibitKind("pine wood", Biome.Conifer, Use.PineWood, Use.Coppice, Use.TimberYard, true,
				"a Scots pine older than the ring, brought up from home", new[] { "Pine", "Resin", "Crossbill", "Needle", "Cone" }),
			new ExhibitKind("birch wood", Biome.Conifer, Use.BirchWood, Use.Coppice, Use.TimberYard, true,
				"a white birch avenue that meets overhead", new[] { "Birch", "Silver", "Aspen", "Catkin", "Bracken" }),
			new ExhibitKind("beech wood", Biome.Broadleaf, Use.BeechHanger, Use.Coppice, Use.TimberYard, true,
				"a pollarded beech with a stair round its trunk", new[] { "Beech", "Mast", "Bluebell", "Copper", "Holly" }),
			new ExhibitKind("arboretum", Biome.Broadleaf, Use.EvergreenWood, Use.Orchard, Use.SeedBank, true,
				"a giant sequoia under a glass collar", new[] { "Cedar", "Ginkgo", "Maple", "Tulip", "Magnolia" }),
			new ExhibitKind("alpine garden", Biome.Mountain, Use.Fell, Use.Sheepfold, Use.Observatory, false,
				"a scree garden of gentians round a mountain hut", new[] { "Gentian", "Edel", "Scree", "Ibex", "Saxifrage" }),
		};

		/// The exhibits a region of each old land use may become
		public static RingExhibit[] Choices(string landUse) => landUse switch
		{
			"Forest" => new[] { RingExhibit.BambooGrove, RingExhibit.CloudForest, RingExhibit.PineWood, RingExhibit.BirchWood, RingExhibit.BeechWood, RingExhibit.Arboretum },
			"Farmland" => new[] { RingExhibit.OrchardValley, RingExhibit.RiceTerraces, RingExhibit.TeaHills, RingExhibit.VineyardSlopes },
			"Rural" => new[] { RingExhibit.Meadow, RingExhibit.DryGarden, RingExhibit.Heath },
			"Parkland" => new[] { RingExhibit.Meadow, RingExhibit.Arboretum, RingExhibit.Wetland, RingExhibit.DryGarden },
			"Suburb" => new[] { RingExhibit.OrchardValley, RingExhibit.Meadow, RingExhibit.TeaHills, RingExhibit.RiceTerraces, RingExhibit.VineyardSlopes, RingExhibit.Wetland, RingExhibit.DryGarden, RingExhibit.GardenTerraces },
			"Lake" => new[] { RingExhibit.LakeShore },
			"Mountain" => new[] { RingExhibit.AlpineGarden },
			_ => new[] { RingExhibit.GardenTerraces },
		};

		public static ExhibitKind Of(int exhibit) => Kinds[exhibit];

		public static string[] WordsOf(int exhibit) => exhibit >= 0 && exhibit < Kinds.Length ? Kinds[exhibit].Words : Common;
	}
}
