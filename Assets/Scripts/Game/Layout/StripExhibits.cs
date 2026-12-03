using HumbleAbode;

namespace Layout
{
	/// What Fair Weather's builders chose to show along each bank: each a curated kind of country, set beside the others
	/// as no nature would. Stored by number; appended to, never reordered
	public enum Exhibit : byte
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

	/// How an exhibit is worked
	public enum ExhibitWork : byte
	{
		/// Gardens all through
		Gardened,

		/// Farmed all through
		Farmed,

		/// A wood, worked only at its edge by a place beside it
		Wooded,

		/// Open country
		Open,
	}

	/// What an exhibit is made of. It stands in for a planet's climate: its band and wetness give the same cover and
	/// recipes a place with that climate would have
	public readonly struct ExhibitKind
	{
		public readonly ClimateBand Band;
		public readonly float Wetness;
		public readonly ExhibitWork Work;
		public readonly LandUse Worked;

		public ExhibitKind(ClimateBand band, float wetness, ExhibitWork work, LandUse worked)
		{
			Band = band;
			Wetness = wetness;
			Work = work;
			Worked = worked;
		}
	}

	/// A named stretch of one bank (south -1, north +1), from and to in metres along the ring
	public readonly struct ExhibitSpan
	{
		public readonly int Bank;
		public readonly float From, To;
		public readonly Exhibit Exhibit;
		public readonly string Name;

		public ExhibitSpan(int bank, float from, float to, Exhibit exhibit, string name)
		{
			Bank = bank;
			From = from;
			To = to;
			Exhibit = exhibit;
			Name = name;
		}

		public bool Holds(float s) => From < To ? s >= From && s < To : s >= From || s < To;
	}

	/// Fair Weather's exhibits, by the builders' choice (Majeric, 2026-10-23: "the builders chose biomes to be
	/// representative"). The spans follow the land: lake shores round the lakes, alpine gardens on the two massifs, garden
	/// terraces within 350 m of each city's stop. Their names are the old regions' where those fit
	public static class StripExhibits
	{
		public static readonly ExhibitKind[] Kinds =
		{
			// (the garden terraces round each city are worked as market gardens, and the rice and tea as fields in their climates' crops:
			// the shared planner lays out fields, with their greenhouses and house orchards, and neither gardens nor terraces yet, which
			// left these cells bare. Majeric, 2026-12-03, of the ring: "no missing cells")
			new ExhibitKind(ClimateBand.Temperate, 0.6f, ExhibitWork.Gardened, LandUse.Fields),
			new ExhibitKind(ClimateBand.Temperate, 0.5f, ExhibitWork.Farmed, LandUse.Orchards),
			new ExhibitKind(ClimateBand.Tropical, 0.8f, ExhibitWork.Farmed, LandUse.Fields),
			new ExhibitKind(ClimateBand.Warm, 0.7f, ExhibitWork.Farmed, LandUse.Fields),
			new ExhibitKind(ClimateBand.Warm, 0.4f, ExhibitWork.Farmed, LandUse.Orchards),
			new ExhibitKind(ClimateBand.Temperate, 0.7f, ExhibitWork.Open, LandUse.Pasture),
			new ExhibitKind(ClimateBand.Warm, 0.2f, ExhibitWork.Open, LandUse.Pasture),
			new ExhibitKind(ClimateBand.Temperate, 0.3f, ExhibitWork.Open, LandUse.Pasture),
			new ExhibitKind(ClimateBand.Boreal, 0.8f, ExhibitWork.Open, LandUse.Pasture),
			new ExhibitKind(ClimateBand.Temperate, 0.7f, ExhibitWork.Open, LandUse.Pasture),
			new ExhibitKind(ClimateBand.Tropical, 0.2f, ExhibitWork.Wooded, LandUse.Woodland),
			new ExhibitKind(ClimateBand.Tropical, 0.8f, ExhibitWork.Wooded, LandUse.Woodland),
			new ExhibitKind(ClimateBand.Boreal, 0.3f, ExhibitWork.Wooded, LandUse.Woodland),
			new ExhibitKind(ClimateBand.Boreal, 0.8f, ExhibitWork.Wooded, LandUse.Woodland),
			new ExhibitKind(ClimateBand.Temperate, 0.8f, ExhibitWork.Wooded, LandUse.Woodland),
			new ExhibitKind(ClimateBand.Warm, 0.6f, ExhibitWork.Wooded, LandUse.Woodland),
			new ExhibitKind(ClimateBand.Boreal, 0.4f, ExhibitWork.Open, LandUse.RoughPasture),
		};

		public static readonly ExhibitSpan[] Spans =
		{
			new ExhibitSpan(1, 9075, 350, Exhibit.GardenTerraces, "Ivybridge"),
			new ExhibitSpan(1, 350, 890, Exhibit.PineWood, "Tarningwood"),
			new ExhibitSpan(1, 890, 1470, Exhibit.BeechWood, "Ember Chase"),
			new ExhibitSpan(1, 1470, 2006, Exhibit.BambooGrove, "Linden Forest"),
			new ExhibitSpan(1, 2006, 2706, Exhibit.GardenTerraces, "Valemouth Gardens"),
			new ExhibitSpan(1, 2706, 3260, Exhibit.Meadow, "Yarthwaite"),
			new ExhibitSpan(1, 3260, 3800, Exhibit.VineyardSlopes, "Lindenby Acres"),
			new ExhibitSpan(1, 3800, 4362, Exhibit.BirchWood, "Larkdenwood"),
			new ExhibitSpan(1, 4362, 5062, Exhibit.GardenTerraces, "Linford Terraces"),
			new ExhibitSpan(1, 5062, 5600, Exhibit.TeaHills, "Wil Fields"),
			new ExhibitSpan(1, 5600, 6130, Exhibit.Arboretum, "Holwood"),
			new ExhibitSpan(1, 6130, 6719, Exhibit.CloudForest, "Cleve Chase"),
			new ExhibitSpan(1, 6719, 7419, Exhibit.GardenTerraces, "Wrenstead"),
			new ExhibitSpan(1, 7419, 7960, Exhibit.LakeShore, "Pellmere"),
			new ExhibitSpan(1, 7960, 8520, Exhibit.RiceTerraces, "Penden Acres"),
			new ExhibitSpan(1, 8520, 9075, Exhibit.DryGarden, "Marshingthwaite"),
			new ExhibitSpan(-1, 9075, 350, Exhibit.GardenTerraces, "Ivybridge Quay"),
			new ExhibitSpan(-1, 350, 900, Exhibit.OrchardValley, "Eskbrook Farms"),
			new ExhibitSpan(-1, 900, 1300, Exhibit.PineWood, "Tor Chase"),
			new ExhibitSpan(-1, 1300, 1650, Exhibit.LakeShore, "Woldbymere"),
			new ExhibitSpan(-1, 1650, 2006, Exhibit.AlpineGarden, "Holly Edge"),
			new ExhibitSpan(-1, 2006, 2620, Exhibit.GardenTerraces, "Valemouth Hill"),
			new ExhibitSpan(-1, 2620, 3030, Exhibit.LakeShore, "Lake Cal"),
			new ExhibitSpan(-1, 3030, 3560, Exhibit.BeechWood, "Dalden Forest"),
			new ExhibitSpan(-1, 3560, 4362, Exhibit.RiceTerraces, "Wend Fields"),
			new ExhibitSpan(-1, 4362, 5062, Exhibit.GardenTerraces, "Linford Arcades"),
			new ExhibitSpan(-1, 5062, 5320, Exhibit.Wetland, "Garwick Acres"),
			new ExhibitSpan(-1, 5320, 5720, Exhibit.LakeShore, "Thornmere"),
			new ExhibitSpan(-1, 5720, 6240, Exhibit.BambooGrove, "Birkhurst"),
			new ExhibitSpan(-1, 6240, 6680, Exhibit.AlpineGarden, "Mount Harting"),
			new ExhibitSpan(-1, 6680, 7120, Exhibit.LakeShore, "Dornby Water"),
			new ExhibitSpan(-1, 7120, 7419, Exhibit.GardenTerraces, "Wrenstead Old Town"),
			new ExhibitSpan(-1, 7419, 8000, Exhibit.Wetland, "Dorn Lea"),
			new ExhibitSpan(-1, 8000, 8700, Exhibit.Heath, "Hazel End"),
			new ExhibitSpan(-1, 8700, 9075, Exhibit.LakeShore, "Sel Tarn"),
		};

		public static ExhibitKind Of(Exhibit exhibit) => Kinds[(int)exhibit];

		/// What a span is called and what it holds, in words, for the HUD
		public static string Story(int span)
		{
			string kind = System.Text.RegularExpressions.Regex.Replace(Spans[span].Exhibit.ToString(), "(?<=.)([A-Z])", " $1").ToLowerInvariant();
			return $"{Spans[span].Name}: {kind}";
		}

		/// The span holding a point on the floor, by the side of the spine it's on
		public static int SpanAt(float s, float across)
		{
			int bank = across > 0 ? 1 : -1;
			for (int k = 0; k < Spans.Length; k++)
			{
				if (Spans[k].Bank == bank && Spans[k].Holds(s))
				{
					return k;
				}
			}
			return -1;
		}
	}
}
