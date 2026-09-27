using System;
using System.Collections.Generic;
using UnityEngine;

namespace FairWeather.Generation
{
	/// Every generator's settings, one section per node. Change a section and that node (and what depends on it)
	/// shows as stale in the Fair Weather Generator window.
	public class GenerationSettings : ScriptableObject
	{
		public TerrainSettings terrain = new();
		public SurfaceSettings surface = new();
		public EcologySettings ecology = new();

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

			[Header("Canal")]
			public float canalDepth = 6;
			[Tooltip("Height of the quay wall, from the path down to the water's edge")]
			public float quayDrop = 1.6f;

			[Header("Level ground")]
			[Tooltip("Radius of the level ground round the landing pad")]
			public float padClearing = 75;
			[Range(0, 1)] public float townFlattening = 0.6f;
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
		}

		[Serializable]
		public class Community
		{
			public FairWeatherPlan.RegionType region;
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
			public List<Species> species = DefaultSpecies();
			public List<Community> communities = DefaultCommunities();

			public Community Community(FairWeatherPlan.RegionType type) => communities.Find(c => c.region == type) ?? communities[0];

			private const string Nature = "Assets/CC0Assets/FBX/";
			private const string Crops = "Assets/CC0Assets/Nature Crops Pack - Jan 2020/FBX/";

			private static Species S(string name, string folder, string pattern, int count, float h0, float h1, float trunk, string shape, float sink = 0.2f)
			{
				var species = new Species { name = name, height = new Vector2(h0, h1), trunkRadius = trunk, shape = shape, sink = sink };
				for (var i = 1; i <= count; i++) species.models.Add(folder + string.Format(pattern, i) + ".fbx");
				if (count == 0) species.models.Add(folder + pattern + ".fbx");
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
				S("Apple", Crops, "Apple_4", 0, 5, 7, 0.04f, "Blob"),
				S("Orange", Crops, "Orange_4", 0, 5, 7, 0.04f, "Blob"),
				S("Bush", Nature, "Bush_{0}", 2, 1.2f, 2.4f, 0, "Rock"),
				S("BerryBush", Nature, "BushBerries_{0}", 2, 1.2f, 2.2f, 0, "Rock"),
				S("Rock", Nature, "Rock_{0}", 7, 0.8f, 2.8f, 0.3f, "Rock", 0.3f),
				S("MossRock", Nature, "Rock_Moss_{0}", 7, 0.8f, 2.4f, 0.3f, "Rock", 0.3f),
				S("Stump", Nature, "TreeStump", 0, 0.6f, 1.0f, 0.4f, "Rock"),
				S("Log", Nature, "WoodLog_Moss", 0, 0.6f, 0.9f, 0, "Rock", 0.1f),
				S("Plant", Nature, "Plant_{0}", 5, 0.6f, 1.4f, 0, "Rock", 0.05f),
			};

			private static List<Weighted> W(params object[] pairs)
			{
				var list = new List<Weighted>();
				for (var i = 0; i < pairs.Length; i += 2) list.Add(new Weighted { name = (string)pairs[i], weight = Convert.ToSingle(pairs[i + 1]) });
				return list;
			}

			private static List<Community> DefaultCommunities() => new()
			{
				new Community { region = FairWeatherPlan.RegionType.Parkland, density = 0.14f, undergrowth = 0.03f,
					treeMix = W("Common", 3, "Birch", 1, "CommonAutumn", 1, "BirchAutumn", 0.5f), undergrowthMix = W("Bush", 3, "Plant", 2) },
				new Community { region = FairWeatherPlan.RegionType.Forest, density = 0.85f, undergrowth = 0.12f,
					treeMix = W("Common", 4, "Birch", 2, "Pine", 1, "CommonAutumn", 0.5f),
					undergrowthMix = W("Bush", 3, "BerryBush", 1, "MossRock", 1, "Stump", 1, "Log", 1, "Plant", 1) },
				new Community { region = FairWeatherPlan.RegionType.Mountain, density = 0.55f, undergrowth = 0.1f,
					treeMix = W("Pine", 5, "Birch", 1), undergrowthMix = W("Rock", 2, "MossRock", 2, "Bush", 1) },
				new Community { region = FairWeatherPlan.RegionType.LakeDistrict, density = 0.3f, undergrowth = 0.06f,
					treeMix = W("Birch", 3, "Common", 2, "Willow", 2, "BirchAutumn", 0.5f), undergrowthMix = W("Bush", 2, "Plant", 2, "MossRock", 1) },
				new Community { region = FairWeatherPlan.RegionType.Town, density = 0.05f, undergrowth = 0.02f,
					treeMix = W("Common", 2, "Birch", 1), undergrowthMix = W("Bush", 1, "Plant", 1) },
				new Community { region = FairWeatherPlan.RegionType.Farmland, density = 0.04f, undergrowth = 0.02f,
					treeMix = W("Common", 1, "Willow", 0.5f), undergrowthMix = W("Bush", 3) },
			};
		}
}
}
