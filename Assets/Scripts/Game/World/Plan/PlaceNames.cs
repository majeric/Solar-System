using System.Collections.Generic;

namespace World
{
	/// Names in each province's own style: a first part from what grows or lives there and a second from the lie of
	/// the land, as the old names were made (Junipersound, Osierport), with each province's own words. Old names are
	/// reused first, where they fit.
	public static class PlaceNames
	{
		private class Style
		{
			public string Description;
			public string[] First, Last;
		}

		private static readonly Dictionary<string, Style> Styles = new Dictionary<string, Style>
		{
			{
				"Dryfield", new Style
				{
					Description = "sun, stone and dry herbs: Amberwell, Saffroncote",
					First = new[] { "Amber", "Saffron", "Juniper", "Thyme", "Fig", "Cistus", "Sable", "Myrtle", "Sun", "Ochre", "Almond", "Carob", "Lark", "Dune", "Sumac", "Caper" },
					Last = new[] { "well", "cote", "field", "ridge", "mesa", "court", "tor", "garth", "cistern", "spring", "vault", "stead" },
				}
			},
			{
				"Saltmere", new Style
				{
					Description = "tide, birds and boats: Plovermere, Osierport",
					First = new[] { "Plover", "Osier", "Gull", "Kelp", "Sedge", "Heron", "Brine", "Salt", "Wherry", "Shell", "Tern", "Eel", "Samphire", "Oyster", "Avocet", "Reed" },
					Last = new[] { "port", "strand", "mere", "haven", "wick", "sound", "holm", "quay", "staithe", "ness", "fleet", "hythe" },
				}
			},
			{
				"Thwaite", new Style
				{
					Description = "rain, fern and terrace: Fernthwaite, Cloudgill",
					First = new[] { "Fern", "Cloud", "Rain", "Banyan", "Orchid", "Monsoon", "Kingfisher", "Tamarind", "Lotus", "Mango", "Ginger", "Teak", "Hornbill", "Mist", "Cardamom", "Jade" },
					Last = new[] { "thwaite", "gill", "beck", "side", "force", "terrace", "fold", "ghyll", "steps", "hollow", "falls", "rise" },
				}
			},
			{
				"Carrowmoor", new Style
				{
					Description = "crag, heather and stone: Thistlecombe, Wrencrag",
					First = new[] { "Thistle", "Crag", "Wren", "Rowan", "Larch", "Heather", "Stone", "Corrie", "Scree", "Cairn", "Gentian", "Ibex", "Bracken", "Granite", "Edel", "Merlin" },
					Last = new[] { "combe", "moor", "crag", "dale", "tor", "law", "burn", "fell", "alp", "scar", "brae", "rigg" },
				}
			},
			{
				"Appleforth", new Style
				{
					Description = "orchard and green: Quinceley, Blossomford",
					First = new[] { "Apple", "Pear", "Quince", "Cherry", "Blossom", "Sorrel", "Damson", "Tansy", "Linden", "Clover", "Bramble", "Medlar", "Cowslip", "Primrose", "Hazel", "Plum" },
					Last = new[] { "forth", "ley", "ton", "bury", "green", "ford", "worth", "field", "hurst", "den", "well", "mead" },
				}
			},
			{
				"Wintermarch", new Style
				{
					Description = "frost, birch and light: Rimegarth, Aurorvik",
					First = new[] { "Rime", "Frost", "Snow", "Ptarmigan", "Aurora", "Ermine", "Birch", "Lichen", "Hoar", "Glacier", "Elk", "Polar", "Kittiwake", "Fjell", "Sleet", "Skua" },
					Last = new[] { "hold", "garth", "fjell", "by", "stead", "vik", "heim", "kirk", "berg", "dal", "ness", "set" },
				}
			},
		};

		public static string StyleOf(string province) => Styles.TryGetValue(province, out Style s) ? s.Description : "";

		/// A new name in a province's style, never one already taken
		public static string Make(string province, int seed, int salt, HashSet<string> taken)
		{
			if (!Styles.TryGetValue(province, out Style s))
			{
				s = Styles["Appleforth"];
			}

			for (int attempt = 0; attempt < 200; attempt++)
			{
				string first = s.First[PlanRandom.Hash(seed, salt, attempt * 2) % (uint)s.First.Length];
				string last = s.Last[PlanRandom.Hash(seed, salt, attempt * 2 + 1) % (uint)s.Last.Length];
				string name = first + last;
				if (first.EndsWith(last.Substring(0, 1)) && last.Length > 2)
				{
					name = first + last.Substring(1);
				}

				if (taken.Add(name))
				{
					return name;
				}
			}

			string fallback = province + " " + salt;
			taken.Add(fallback);
			return fallback;
		}
	}
}
