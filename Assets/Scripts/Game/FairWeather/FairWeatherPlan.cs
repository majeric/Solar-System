using System;
using System.Collections.Generic;
using UnityEngine;

namespace FairWeather
{
	/// Level 1 of Fair Weather's generation, as authored: the seed and the inputs of the Voronoi land use (how many
	/// cells and cities, how large, the balance of farm, forest and lake, and pins). Macro.LandUse generates the rest
	/// (see docs/fair-weather/procedural-plan.md).
	[CreateAssetMenu(menuName = "Fair Weather/Land-use plan")]
	public class FairWeatherPlan : ScriptableObject
	{
		/// The authored inputs of the Voronoi land use (Macro.LandUse): everything else is generated from these
		[Serializable]
		public class LandUseInputs
		{
			[Tooltip("Voronoi cells over the ring (60-90: cells about 250 m across)")]
			[Range(30, 150)] public int cells = 84;
			[Tooltip("One entry per city: its population (what its homes can hold: see the census in the generator's log). The first holds the ship's landing pad at 180 degrees")]
			public List<float> cityPopulations = new() { 3500, 2000, 1500, 1200 };
			[Tooltip("A landing pad every this many degrees round the ring, starting at the ship's pad")]
			public float padSpacing = 45;
			[Tooltip("Mountain massifs, each between two cities")]
			[Range(0, 4)] public int mountains = 2;

			[Header("Balance")]
			[Tooltip("People per city cell: every city has both banks, a large one a cell or two more along the canal")]
			public float peoplePerCityCell = 1100;
			[Tooltip("Suburb cells per thousand people")]
			public float suburbsPerThousand = 1.45f;
			[Tooltip("Farmland cells per thousand people")]
			public float farmsPerThousand = 1.1f;
			[Tooltip("Rural homestead cells beside each city's farmland")]
			public int ruralPerCity = 2;
			[Tooltip("Parkland cells between each city's suburbs and the wild")]
			public int parklandPerCity = 2;
			[Tooltip("Lakes each city needs within reach")]
			public int lakesPerCity = 1;
			[Tooltip("A lake at the foot of each mountain (with a waterfall)")]
			public bool mountainLakes = true;
			[Tooltip("Weekend woods: forest cells kept by each city (the rest of the wild is forest too)")]
			public int woodsPerCity = 1;

			[Tooltip("Force a use at a place: a city, a lake, a mountain here")]
			public List<Pin> pins = new();
		}

		[Serializable]
		public class Pin
		{
			public LandUse.Use use;
			public float degrees;
			[Tooltip("Metres from the canal's centre line (+ north, - south)")]
			public float axial;
			[Tooltip("Optional: the cell's name")]
			public string name;
		}

		public int seed = 1;
		public LandUseInputs landUse = new();

		public void FillDefault()
		{
			seed = 1;
			landUse = new LandUseInputs();
		}
	}
}
