using System.Collections.Generic;

namespace GeometryNodes
{
	/// Where the graphs are kept (Majeric, 2026-11-06: "I also want to re-organize the graph", into folders by what each
	/// model is). Code names a graph by the folder it was made in, "Assets/GeometryNodes/World/Rail/Rail Station.asset", and
	/// every load and save goes through Resolve, which gives the path it has now. So when graphs move, only these two tables
	/// change: Folders for a whole folder, Graphs for a single graph that went somewhere its folder didn't. A folder or graph
	/// not listed is where its name says. A graph's distance levels follow it ("Village Kit/Levels/Small Tree" goes where
	/// "Village Kit/Small Tree" went, into that folder's Levels). tools/graph-library.py reads these tables too
	public static class GraphFolders
	{
		public const string Root = "Assets/GeometryNodes";

		/// The folder a path names (under Root, without Root) to where its contents are now
		// By category (2026-11-06)
		private static readonly Dictionary<string, string> Folders = new Dictionary<string, string>
		{
			{ "Wild", "Wild Plants and Crops" },
			{ "Buildings/Town", "Buildings/Shared" },
			{ "Buildings/Homes", "Buildings/Shared" },
			{ "World/Dryfield", "Buildings/Dryfield" },
			{ "World/Saltmere", "Buildings/Saltmere" },
			{ "World/Thwaite", "Buildings/Thwaite" },
			{ "World/Carrowmoor", "Buildings/Carrowmoor" },
			{ "World/Appleforth", "Buildings/Appleforth" },
			{ "World/Wintermarch", "Buildings/Wintermarch" },
			{ "World/Every", "Buildings/Every" },
			{ "World/Crops", "Buildings/Farm" },
			{ "World/Industry", "Buildings/Industry" },
			{ "Village Kit", "Kit Parts/Village Kit" },
			{ "World/Town Kit", "Kit Parts/Town Kit" },
			{ "Village", "Kit Parts/Village" },
			{ "City", "Kit Parts/City" },
			{ "Tower Kit", "Towers" },
			{ "World/Bridges", "Bridges" },
			{ "World/Tiles", "Join Tiles and Paths" },
			{ "World/Rail", "Rail" },
		};

		/// A graph by the folder and name code uses ("Village Kit/Small Tree") to the folder it's in now
		private static readonly Dictionary<string, string> Graphs = new Dictionary<string, string>
		{
			{ "Buildings/Civic/Parts/Bush", "Bushes/Parts" },
			// (retired, Majeric's call on 2026-11-21: "Replace, then retire"; the Outbuilding graphs stand in its places)
			{ "World/Crops/Farm Block", "Deprecated" },
			{ "Buildings/Civic/Parts/Park Tree", "Trees/Parts" },
			{ "Buildings/Homes/Barn", "Buildings/Farm" },
			{ "Buildings/Homes/Crown Disc", "Towers" },
			{ "Buildings/Homes/Crown Planted", "Towers" },
			{ "Buildings/Homes/Crown Rings", "Towers" },
			{ "Buildings/Homes/Disc Tower", "Towers" },
			{ "Buildings/Homes/Farmhouse", "Buildings/Farm" },
			{ "Buildings/Homes/Glass Tower", "Towers" },
			{ "Buildings/Homes/Greenhouse", "Buildings/Farm" },
			{ "Buildings/Homes/Mid-Rise", "Towers" },
			{ "Buildings/Homes/Roof Shrub", "Bushes" },
			{ "Buildings/Homes/Shed", "Buildings/Farm" },
			{ "Buildings/Homes/Silo", "Buildings/Farm" },
			{ "City/Blossom Tree", "Trees" },
			{ "City/Cycle Lane", "Join Tiles and Paths" },
			{ "City/Facade Vines", "Wild Plants and Crops" },
			{ "City/Fountain Plaza", "Props" },
			{ "City/Garden Gone Wild", "Wild Plants and Crops" },
			{ "City/Roof Cafe", "Props" },
			{ "City/Roof Planting", "Wild Plants and Crops" },
			{ "City/Skywalk", "Join Tiles and Paths" },
			{ "City/Tram", "Rail" },
			{ "City/Tram Stop", "Rail" },
			{ "City/Tram Track", "Rail" },
			{ "City/White Blossom Tree", "Trees" },
			{ "Landmarks/Landing Pad", "Props" },
			{ "Landmarks/Ruin Foundation", "Ruins" },
			{ "Landmarks/Ruin Site", "Ruins" },
			{ "Landmarks/Ruins", "Ruins" },
			{ "Landmarks/Standing Stones", "Ruins" },
			{ "Landmarks/Tower Stump", "Ruins" },
			{ "Props/Garden Retaining Wall", "Boundaries" },
			{ "Props/Hedge", "Boundaries" },
			{ "Props/Parts/Boat Hull", "Water/Parts" },
			{ "Props/Rowboat", "Water" },
			{ "Props/Sailboat", "Water" },
			{ "Tower Kit/Shrub", "Bushes" },
			{ "Village Kit/Lamp Post", "Props" },
			{ "Village Kit/Lavender", "Wild Plants and Crops/Village Kit" },
			{ "Village Kit/Raised Bed", "Props/Village Kit" },
			{ "Village Kit/Shade Sail", "Props/Village Kit" },
			{ "Village Kit/Shop Sign", "Props" },
			{ "Village Kit/Small Tree", "Trees" },
			{ "Village Kit/Water Barrel", "Props/Village Kit" },
			{ "Village/Garden Wall", "Boundaries/Village" },
			{ "Village/Lavender", "Wild Plants and Crops/Village" },
			{ "Village/Raised Bed", "Props/Village" },
			{ "Village/Shade Sail", "Props/Village" },
			{ "Village/Water Barrel", "Props/Village" },
			{ "Water/Hedgerow", "Boundaries" },
			{ "Wild/Mossy Rock", "Rocks" },
			{ "Wild/Rock", "Rocks" },
			{ "World/Industry/Sheepfold", "Buildings/Farm" },
			// A demo of the rail kit, not placed: kept with the examples, apart from the game's models (2026-11-07)
			{ "World/Rail/Rail Demo", "Examples" },
			{ "World/Town Kit/Court Tree", "Trees" },
			{ "World/Town Kit/Shrub Round", "Bushes" },
			{ "World/Town Kit/Shrub Tall", "Bushes" },
		};

		/// The path an asset under Root has now; any other path comes back as it is
		public static string Resolve(string path)
		{
			if (string.IsNullOrEmpty(path) || !path.StartsWith(Root + "/") || (Folders.Count == 0 && Graphs.Count == 0))
			{
				return path;
			}

			string relative = path.Substring(Root.Length + 1);
			int slash = relative.LastIndexOf('/');
			if (slash < 0)
			{
				return path;
			}

			string folder = relative.Substring(0, slash);
			string file = relative.Substring(slash + 1);
			int dot = file.LastIndexOf('.');
			string name = dot > 0 ? file.Substring(0, dot) : file;
			if (Graphs.TryGetValue(folder + "/" + name, out string moved))
			{
				return $"{Root}/{moved}/{file}";
			}

			const string levels = "/Levels";
			if (folder.EndsWith(levels) && Graphs.TryGetValue(folder.Substring(0, folder.Length - levels.Length) + "/" + name, out string movedLevels))
			{
				return $"{Root}/{movedLevels}{levels}/{file}";
			}

			return $"{Root}/{MapFolder(folder)}/{file}";
		}

		/// The folder a folder path (under Root) has now
		public static string ResolveFolder(string folderPath)
		{
			if (string.IsNullOrEmpty(folderPath) || !folderPath.StartsWith(Root + "/") || Folders.Count == 0)
			{
				return folderPath;
			}

			return $"{Root}/{MapFolder(folderPath.Substring(Root.Length + 1).TrimEnd('/'))}";
		}

		/// The longest listed folder the path starts with, swapped for where it went
		private static string MapFolder(string folder)
		{
			string probe = folder;
			while (true)
			{
				if (Folders.TryGetValue(probe, out string now))
				{
					return now + folder.Substring(probe.Length);
				}

				int slash = probe.LastIndexOf('/');
				if (slash < 0)
				{
					return folder;
				}

				probe = probe.Substring(0, slash);
			}
		}
	}
}
