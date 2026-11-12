using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Layout
{
	/// What carries a line across one step
	public enum RouteStructure : byte
	{
		Plain,
		Cutting,
		Embankment,
		Viaduct,
		Tunnel,
		Bridge,
		SeaCrossing,
	}

	/// What stands under a viaduct at a plan point
	public enum RailPier : byte
	{
		None,

		/// A stone pier carrying the deck over spans to 30 m, every 20 m (a viaduct too tall for an arcade)
		Column,

		/// A stepped tower carrying a haunched girder, every 60 m
		Tower,

		/// A stone arcade's pier, every 10 m, the arches between (ViaductKit; LayoutEdges.Piers)
		Arch,
	}

	/// Which structure carries a line at which height. Real trestles stop at about 40 m, where slender columns every 20 m
	/// stop making sense and a viaduct goes to fewer, heavier piers and longer spans (Majeric, 2026-10-30: "Some of the
	/// train tressels are unusually tall"). Decided from the corridor's own point number, so cells agree where they meet
	public static class RailPiers
	{
		/// The tallest pier of a trestle (m): above it, towers
		public const float TrestleLimit = 40;

		/// The tallest an arcade stands (m, the line over the ground): low viaducts are stone arches on piers every point, taller ones
		/// stone piers every DeckEvery points carrying the deck (docs/intersections-kit.md, piece 13: "low and short spans: arches")
		public const float ArcadeLimit = 20;

		/// Plan points between piers: ColumnEvery is the finest, every point offered to At (LayoutEdges, RailPierCheck), an arcade's;
		/// DeckEvery a tall viaduct's stone piers; TowerEvery a tower's
		public const int ColumnEvery = 1, DeckEvery = 2, TowerEvery = 6;

		/// The plan points between piers of a kind
		public static int Every(RailPier kind) => kind == RailPier.Tower ? TowerEvery : kind == RailPier.Column ? DeckEvery : ColumnEvery;

		public static RailPier At(int point, float height) =>
			height > TrestleLimit ? point % TowerEvery == 0 ? RailPier.Tower : RailPier.None
			: height > ArcadeLimit ? point % DeckEvery == 0 ? RailPier.Column : RailPier.None : RailPier.Arch;
	}

	/// The routes layer's settings: what each way of crossing the land costs per metre (plain track on gentle ground
	/// is 1), and the lines' grades and widths. Tunnels and viaducts are priced a little below real life, so they
	/// appear where they make sense (docs/world-plan.md, How routing should work)
	[System.Serializable]
	public struct RouteSettings
	{
		[Tooltip("Steepest a main line may climb (rise over run)")]
		[Range(0.01f, 0.08f)] public float MainGrade;

		[Tooltip("Steepest a branch line may climb (rise over run)")]
		[Range(0.01f, 0.1f)] public float BranchGrade;

		[Tooltip("Earthworks: cost per metre, added for each metre the track is cut below or banked above the ground")]
		[Range(0, 1)] public float EarthworkPerMetre;

		[Tooltip("Track this far above the ground (m) is on a viaduct")]
		[Range(4, 30)] public float ViaductFrom;

		[Tooltip("A viaduct's cost per metre, plus its height times the next setting")]
		[Range(1, 20)] public float ViaductCost;

		[Tooltip("A viaduct's cost per metre for each metre of its height")]
		[Range(0, 1)] public float ViaductPerMetre;

		[Tooltip("Track this far below the ground (m) is in a tunnel")]
		[Range(4, 30)] public float TunnelFrom;

		[Tooltip("A tunnel's cost per metre: the same however deep")]
		[Range(1, 30)] public float TunnelCost;


		[Tooltip("A bridge over a river: cost for each metre of the river's width")]
		[Range(0, 50)] public float BridgePerMetre;

		[Tooltip("Crossing a lake (a causeway or a long bridge): cost per metre")]
		[Range(1, 30)] public float LakeCost;

		[Tooltip("Crossing the sea (an undersea glass tunnel): cost per metre")]
		[Range(1, 100)] public float SeaCost;

		[Tooltip("A main line's corridor width (m): double track")]
		[Range(4, 20)] public float MainWidth;

		[Tooltip("A branch line's corridor width (m): single track")]
		[Range(3, 12)] public float BranchWidth;

		public static RouteSettings Default => new RouteSettings
		{
			MainGrade = 0.03f, BranchGrade = 0.04f, EarthworkPerMetre = 0.15f, ViaductFrom = 6, ViaductCost = 3, ViaductPerMetre = 0.08f,
			TunnelFrom = 10, TunnelCost = 6, BridgePerMetre = 8, LakeCost = 10, SeaCost = 25, MainWidth = 9, BranchWidth = 4.5f,
		};
	}

	/// One line between two settlements: its cells in order, the track's height in each (m), and what carries it into
	/// each cell from the one before
	[System.Serializable]
	public class Route
	{
		public bool main;
		public int from;
		public int to;
		public int[] cells;
		public float[] track;
		public RouteStructure[] structures;

		/// The grade the line climbs at: its kind's, or steeper where its ends stand further apart in height than that
		/// grade can climb over its length (a rack section)
		public float grade;
	}

	/// The railways, routed by cost (docs/world-plan.md): main lines join the capital and the cities as a relative
	/// neighbourhood graph (two are joined unless a third is nearer both), branches join each town to the nearest place
	/// already on the network. Each line is the cheapest path over the cells with each step's climb priced in (the
	/// earthworks, tunnel or viaduct it would need beyond the grade), so going round is weighed against going through;
	/// then the track's profile is fitted within the grade and each stretch labelled from its height over the ground.
	/// Each place's station is the first of its cells its first line enters (Majeric, 2026-10-25: "have them end at the
	/// first cell it enters in the settlement"), the capital's too since its station left the space elevator's base
	/// (Majeric, 2026-11-11: "Remove the station off the Space elevator").
	/// Every later line to a place ends at that station, going round the place's other cells rather than through them
	public class WorldRoutes
	{
		private const int Magic = 0x4C575048; // "HPWL"
		private const int Version = 3;

		/// A step into a settlement's cell, other than to its station, costs this many times more: lines go round towns
		private const float ThroughTown = 4;

		/// Within this of the ground (m) the track is plain; beyond it, a cutting or an embankment
		private const float Plain = 1.25f;

		/// Where a station may stand: ground this steep (the cell's rise over its width) costs nothing; what steeper costs for
		/// each unit of slope past it, and for each metre of hill standing over a station past what a tunnel would take, and for
		/// the whole of a cell under water, all in metres of plain track. So a line comes into a place by its gentlest cell: the
		/// first it enters, still (Majeric, 2026-10-25), but it chooses which that is. Cell 16491's station stood on a 45 degree
		/// slope with a 72 m cut, whose wall no earthwork could hide
		private const float GentleSite = 0.2f, SteepSite = 2000, HillOverSite = 40, WetSite = 5000;

		/// A new line that climbs steeper than this from its station to the network it joins, over the whole way, is searched
		/// again with its steep steps priced up, so it goes round and lengthens the climb, as a real railway would: a junction
		/// in a valley 1 km from a station on a 390 m cliff is a climb no train can make. Only that line; steps steeper than
		/// the next value cost the last for each unit of slope past it, times their length. (A step-by-step limit on every line
		/// would have changed 31 of the 43, which climb past their steep steps in tunnels.) It keeps off every cell already on
		/// the network until its goal: the network is built by the cell, so a line that touches another makes a node there,
		/// and a first try wove along its neighbour, making loops, parallel track and a crossing
		private const float MostJoinClimb = 0.25f, DetourFrom = 0.2f, DetourCost = 30;

		public readonly RouteSettings Settings;
		public readonly Route[] Routes;

		/// Each settlement's station cell, -1 where no line reaches it, and the ground's height there as routed: not the track,
		/// which is fitted later (Corridor.track)
		public readonly int[] Stations;
		public readonly float[] StationLevels;

		public WorldRoutes(RouteSettings settings, Route[] routes, int[] stations, float[] stationLevels)
		{
			Settings = settings;
			Routes = routes;
			Stations = stations;
			StationLevels = stationLevels;
		}

		/// Whether a cell is a station
		public bool IsStation(int cell) => System.Array.IndexOf(Stations, cell) >= 0;

		/// The track's ground in a cell for routing: the sea's level over the sea, a lake's surface over a lake and at least
		/// that in a cell with water in it, otherwise the cell's mean ground
		private static float Ground(int cell, WorldCells cells, WorldShore shore, WorldRivers rivers)
		{
			if (shore.Kinds[cell] == CellKind.Sea || shore.Kinds[cell] == CellKind.DeepSea)
			{
				return shore.Settings.SeaLevel;
			}
			if (rivers.Lake[cell] >= 0)
			{
				return rivers.LakeSurface[rivers.Lake[cell]];
			}
			float ground = Mathf.Max(cells.Mean[cell], shore.Settings.SeaLevel);
			int wet = rivers.WetLake(cell);
			return wet >= 0 ? Mathf.Max(ground, rivers.LakeSurface[wet]) : ground;
		}

		/// What making a cell a station costs, as metres of plain track
		private static float SiteCost(int cell, WorldCells cells, WorldShore shore, WorldRivers rivers, RouteSettings settings, float grade)
		{
			float slope = (cells.High[cell] - cells.Low[cell]) / cells.Settings.Size;
			float level = Ground(cell, cells, shore, rivers);
			float over = cells.High[cell] - level;
			for (int k = 0; k < cells.CornerCount(cell); k++)
			{
				int n = cells.Neighbour(cell, k);
				over = Mathf.Max(over, cells.Mean[n] - level - grade * Vector3.Distance(cells.Seeds[cell], cells.Seeds[n]));
			}
			return SteepSite * Mathf.Max(0, slope - GentleSite) + HillOverSite * Mathf.Max(0, over - settings.TunnelFrom) + WetSite * rivers.WaterShare(cell);
		}

		public static WorldRoutes Plan(WorldCells cells, WorldShore shore, WorldRivers rivers, WorldSettlements settlements, RouteSettings settings)
		{
			List<int> hubs = new List<int>();
			List<int> towns = new List<int>();
			for (int s = 0; s < settlements.Places.Length; s++)
			{
				SettlementKind kind = settlements.Places[s].kind;
				if (kind == SettlementKind.Capital || kind == SettlementKind.City)
				{
					hubs.Add(s);
				}
				else if (kind == SettlementKind.Town)
				{
					towns.Add(s);
				}
			}

			List<Route> routes = new List<Route>();
			Vector3 At(int s) => cells.Seeds[settlements.Places[s].centre];
			int places = settlements.Places.Length;
			int[] stations = new int[places];
			float[] stationLevels = new float[places];
			System.Array.Fill(stations, -1);

			// A line between two places: from and to each one's station, or where there is none yet from its centre, cut
			// back to the first of its cells the line enters, which becomes its station
			HashSet<int> network = new HashSet<int>();
			Route Connect(int a, int b, float grade)
			{
				Route Find(float steepFrom, HashSet<int> keepOff) => Search(cells, shore, rivers, settings, stations[a] >= 0 ? stations[a] : settlements.Places[a].centre,
					stations[b] >= 0 ? stations[b] : settlements.Places[b].centre, grade, settlements.SettlementOf, stations[a] < 0 ? a : -1, stations[b] < 0 ? b : -1,
					stations, steepFrom, keepOff);
				Route route = Find(float.PositiveInfinity, null);
				if (route == null)
				{
					return null;
				}
				float climb = JoinClimb(route, network, cells, shore, rivers);
				if (climb > MostJoinClimb)
				{
					Route longer = Find(DetourFrom, network);
					route = longer != null && JoinClimb(longer, network, cells, shore, rivers) < climb ? longer : route;
				}
				network.UnionWith(route.cells);
				if (stations[a] < 0)
				{
					stations[a] = route.cells[0];
					stationLevels[a] = route.track[0];
				}
				if (stations[b] < 0)
				{
					stations[b] = route.cells[route.cells.Length - 1];
					stationLevels[b] = route.track[route.cells.Length - 1];
				}
				return route;
			}

			// Main lines: the relative neighbourhood graph over the capital and the cities
			for (int i = 0; i < hubs.Count; i++)
			{
				for (int j = i + 1; j < hubs.Count; j++)
				{
					float apart = Vector3.Distance(At(hubs[i]), At(hubs[j]));
					bool joined = true;
					for (int k = 0; k < hubs.Count && joined; k++)
					{
						if (k != i && k != j && Mathf.Max(Vector3.Distance(At(hubs[i]), At(hubs[k])), Vector3.Distance(At(hubs[j]), At(hubs[k]))) < apart)
						{
							joined = false;
						}
					}
					if (joined)
					{
						Route route = Connect(hubs[i], hubs[j], settings.MainGrade);
						if (route != null)
						{
							route.main = true;
							route.from = hubs[i];
							route.to = hubs[j];
							routes.Add(route);
						}
					}
				}
			}

			// Branches: each town, nearest first, to the nearest place already on the network
			List<int> connected = new List<int>(hubs);
			List<int> waiting = new List<int>(towns);
			while (waiting.Count > 0)
			{
				int bestTown = -1;
				int bestTo = -1;
				float bestApart = float.PositiveInfinity;
				foreach (int town in waiting)
				{
					foreach (int on in connected)
					{
						float apart = Vector3.Distance(At(town), At(on));
						if (apart < bestApart)
						{
							bestApart = apart;
							bestTown = town;
							bestTo = on;
						}
					}
				}
				waiting.Remove(bestTown);
				Route route = Connect(bestTown, bestTo, settings.BranchGrade);
				if (route != null)
				{
					route.main = false;
					route.from = bestTown;
					route.to = bestTo;
					routes.Add(route);
					connected.Add(bestTown);
				}
			}
			// Each station's level, from the lines reaching it
			for (int s = 0; s < places; s++)
			{
				foreach (Route route in routes)
				{
					if (route.cells[0] == stations[s])
					{
						stationLevels[s] = route.track[0];
					}
					else if (route.cells[route.cells.Length - 1] == stations[s])
					{
						stationLevels[s] = route.track[route.cells.Length - 1];
					}
				}
			}
			return new WorldRoutes(settings, routes.ToArray(), stations, stationLevels);
		}

		/// The cheapest line between two cells over the cells (A*, the straight distance as the estimate). A step costs its
		/// length times what carries it: on water a lake crossing or an undersea one; on land plain track, plus for any
		/// climb steeper than the grade allows the cheaper of the earthworks that would take it up (their depth growing
		/// with the climb) or a tunnel or viaduct, plus a bridge across a river. So the route is chosen knowing what its
		/// climbs will cost, without ever doubling back to change height. With the settlements given, a step into one's cell
		/// costs more (lines go round towns), except into the places the line leaves from or goes to that have no station
		/// yet, or into a station; and the line is cut back at those places to the first of their cells it enters. Then
		/// the track's profile is fitted
		public static Route Search(WorldCells cells, WorldShore shore, WorldRivers rivers, RouteSettings settings, int start, int goal, float grade, int[] settlementOf = null,
			int cutFrom = -1, int cutTo = -1, int[] stations = null, float steepFrom = float.PositiveInfinity, HashSet<int> keepOff = null)
		{
			int count = cells.Count;
			float[] best = new float[count];
			int[] cameFrom = new int[count];
			for (int c = 0; c < count; c++)
			{
				best[c] = float.PositiveInfinity;
				cameFrom[c] = -1;
			}
			Vector3 goalAt = cells.Seeds[goal];
			SortedSet<(float estimate, int cell)> open = new SortedSet<(float, int)>();
			best[start] = 0;
			open.Add((Vector3.Distance(cells.Seeds[start], goalAt), start));
			bool found = false;
			while (open.Count > 0)
			{
				(float _, int c) = open.Min;
				open.Remove(open.Min);
				if (c == goal)
				{
					found = true;
					break;
				}
				for (int k = 0; k < cells.CornerCount(c); k++)
				{
					int n = cells.Neighbour(c, k);
					if (keepOff != null && n != goal && keepOff.Contains(n))
					{
						continue;
					}
					float step = StepCost(c, n, cells, shore, rivers, settings, grade);
					if (!float.IsPositiveInfinity(steepFrom))
					{
						float across = Vector3.Distance(cells.Seeds[c], cells.Seeds[n]);
						float slope = Mathf.Abs(Ground(n, cells, shore, rivers) - Ground(c, cells, shore, rivers)) / Mathf.Max(1, across);
						step += across * DetourCost * Mathf.Max(0, slope - steepFrom);
					}
					if (settlementOf != null && settlementOf[n] >= 0 && settlementOf[n] != cutFrom && settlementOf[n] != cutTo &&
					    (stations == null || stations[settlementOf[n]] != n))
					{
						step *= ThroughTown;
					}
					// The cell a line enters a place by, or leaves it by, is that place's station
					if (settlementOf != null && cutTo >= 0 && settlementOf[n] == cutTo && settlementOf[c] != cutTo)
					{
						step += SiteCost(n, cells, shore, rivers, settings, grade);
					}
					if (settlementOf != null && cutFrom >= 0 && settlementOf[c] == cutFrom && settlementOf[n] != cutFrom)
					{
						step += SiteCost(c, cells, shore, rivers, settings, grade);
					}
					float through = best[c] + step;
					if (through < best[n])
					{
						open.Remove((best[n] + Vector3.Distance(cells.Seeds[n], goalAt), n));
						best[n] = through;
						cameFrom[n] = c;
						open.Add((through + Vector3.Distance(cells.Seeds[n], goalAt), n));
					}
				}
			}
			if (!found)
			{
				return null;
			}

			List<int> path = new List<int>();
			for (int c = goal; c >= 0; c = cameFrom[c])
			{
				path.Add(c);
			}
			path.Reverse();
			// Cut back to the first cell the line enters in each place without a station yet
			if (settlementOf != null)
			{
				int first = 0;
				while (cutFrom >= 0 && first + 1 < path.Count && settlementOf[path[first + 1]] == cutFrom)
				{
					first++;
				}
				int last = path.Count - 1;
				while (cutTo >= 0 && last - 1 > first && settlementOf[path[last - 1]] == cutTo)
				{
					last--;
				}
				path = path.GetRange(first, last - first + 1);
				start = path[0];
				goal = path[path.Count - 1];
			}
			// A line too short to climb between its ends at the grade climbs at the grade it needs
			float length = 0;
			for (int i = 1; i < path.Count; i++)
			{
				length += Vector3.Distance(cells.Seeds[path[i - 1]], cells.Seeds[path[i]]);
			}
			float needed = Mathf.Abs(Ground(goal, cells, shore, rivers) - Ground(start, cells, shore, rivers)) / Mathf.Max(1, length);
			float lineGrade = Mathf.Max(grade, needed * 1.05f);
			Route route = new Route { cells = path.ToArray(), track = FitProfile(path, cells, shore, rivers, lineGrade), structures = new RouteStructure[path.Count], grade = lineGrade };
			for (int i = 0; i < path.Count; i++)
			{
				int c = path[i];
				route.structures[i] = Classify(c, route.track[i] - Ground(c, cells, shore, rivers), cells, shore, rivers, settings);
				if (i > 0 && route.structures[i] == RouteStructure.Plain && Crossing(path[i - 1], c, rivers, settings) > 0)
				{
					route.structures[i] = RouteStructure.Bridge;
				}
			}
			return route;
		}

		/// How steeply a new line climbs from either end to the first cell it shares with the network, over the whole way
		private static float JoinClimb(Route route, HashSet<int> network, WorldCells cells, WorldShore shore, WorldRivers rivers)
		{
			int n = route.cells.Length;
			float Over(int from, int step)
			{
				float along = 0;
				for (int i = from; i + step >= 0 && i + step < n; i += step)
				{
					along += Vector3.Distance(cells.Seeds[route.cells[i]], cells.Seeds[route.cells[i + step]]);
					if (network.Contains(route.cells[i + step]))
					{
						return Mathf.Abs(Ground(route.cells[i + step], cells, shore, rivers) - Ground(route.cells[from], cells, shore, rivers)) / Mathf.Max(1, along);
					}
				}
				return 0;
			}
			return Mathf.Max(Over(0, 1), Over(n - 1, -1));
		}

		/// What a step from one cell to its neighbour costs, its climb priced in
		private static float StepCost(int c, int n, WorldCells cells, WorldShore shore, WorldRivers rivers, RouteSettings settings, float grade)
		{
			float distance = Vector3.Distance(cells.Seeds[c], cells.Seeds[n]);
			if (shore.Kinds[n] == CellKind.Sea || shore.Kinds[n] == CellKind.DeepSea)
			{
				return distance * settings.SeaCost;
			}
			if (rivers.Lake[n] >= 0)
			{
				return distance * settings.LakeCost;
			}
			float wet = distance * settings.LakeCost * Mathf.Clamp01(rivers.WaterShare(n) / LakeCells.HoldsFrom);
			float excess = Mathf.Max(0, Mathf.Abs(Ground(n, cells, shore, rivers) - Ground(c, cells, shore, rivers)) - grade * distance);
			// The climb beyond the grade, taken up by earthworks averaging half its depth, or by a structure
			float earthworks = 1 + settings.EarthworkPerMetre * excess / 2;
			float structure = Mathf.Min(settings.TunnelCost, settings.ViaductCost + settings.ViaductPerMetre * excess / 2);
			return Mathf.Max(distance * Mathf.Min(earthworks, structure), wet) + Crossing(c, n, rivers, settings);
		}

		/// The track's height along a line: as close to the ground as it can be while no step climbs steeper than the
		/// grade, both ends at ground level. Passes forward and back, each pulling the track toward the ground and then
		/// within the grade of its neighbour, until it settles
		private static float[] FitProfile(List<int> path, WorldCells cells, WorldShore shore, WorldRivers rivers, float grade)
		{
			int length = path.Count;
			float[] ground = new float[length];
			float[] allowed = new float[length];
			for (int i = 0; i < length; i++)
			{
				ground[i] = Ground(path[i], cells, shore, rivers);
				allowed[i] = i > 0 ? grade * Vector3.Distance(cells.Seeds[path[i - 1]], cells.Seeds[path[i]]) : 0;
			}
			float[] track = (float[])ground.Clone();
			for (int pass = 0; pass < 200; pass++)
			{
				float moved = 0;
				for (int i = 1; i < length; i++)
				{
					float was = track[i];
					track[i] = Mathf.Clamp(track[i], track[i - 1] - allowed[i], track[i - 1] + allowed[i]);
					moved = Mathf.Max(moved, Mathf.Abs(track[i] - was));
				}
				track[length - 1] = ground[length - 1];
				for (int i = length - 2; i >= 0; i--)
				{
					float was = track[i];
					track[i] = Mathf.Clamp(track[i], track[i + 1] - allowed[i + 1], track[i + 1] + allowed[i + 1]);
					moved = Mathf.Max(moved, Mathf.Abs(track[i] - was));
				}
				track[0] = ground[0];
				if (moved < 0.01f)
				{
					break;
				}
			}
			return track;
		}

		/// What carries the track in a cell at an offset from its ground
		public static RouteStructure Classify(int cell, float offset, WorldCells cells, WorldShore shore, WorldRivers rivers, RouteSettings settings)
		{
			if (shore.Kinds[cell] == CellKind.Sea || shore.Kinds[cell] == CellKind.DeepSea)
			{
				return RouteStructure.SeaCrossing;
			}
			if (rivers.Lake[cell] >= 0)
			{
				return RouteStructure.Bridge;
			}
			if (offset >= settings.ViaductFrom)
			{
				return RouteStructure.Viaduct;
			}
			if (offset <= -settings.TunnelFrom)
			{
				return RouteStructure.Tunnel;
			}
			if (offset > Plain)
			{
				return RouteStructure.Embankment;
			}
			if (offset < -Plain)
			{
				return RouteStructure.Cutting;
			}
			return RouteStructure.Plain;
		}

		/// A bridge's cost for crossing a river between two cells: across a river cell, not along it
		private static float Crossing(int from, int to, WorldRivers rivers, RouteSettings settings)
		{
			float width = 0;
			if (rivers.IsRiver(to) && rivers.Downstream[to] != from && rivers.Downstream[from] != to)
			{
				width = rivers.Width(to);
			}
			return width * settings.BridgePerMetre;
		}

		/// How many metres of line are carried each way, in RouteStructure's order
		public float[] Lengths(WorldCells cells)
		{
			float[] lengths = new float[7];
			foreach (Route route in Routes)
			{
				for (int i = 1; i < route.cells.Length; i++)
				{
					lengths[(int)route.structures[i]] += Vector3.Distance(cells.Seeds[route.cells[i - 1]], cells.Seeds[route.cells[i]]);
				}
			}
			return lengths;
		}

		public byte[] ToBytes()
		{
			using MemoryStream stream = new MemoryStream();
			using BinaryWriter writer = new BinaryWriter(stream);
			writer.Write(Magic);
			writer.Write(Version);
			writer.Write(JsonUtility.ToJson(Settings));
			writer.Write(Routes.Length);
			foreach (Route route in Routes)
			{
				writer.Write(route.main);
				writer.Write(route.from);
				writer.Write(route.to);
				writer.Write(route.grade);
				writer.Write(route.cells.Length);
				for (int i = 0; i < route.cells.Length; i++)
				{
					writer.Write(route.cells[i]);
					writer.Write(route.track[i]);
					writer.Write((byte)route.structures[i]);
				}
			}
			writer.Write(Stations.Length);
			for (int s = 0; s < Stations.Length; s++)
			{
				writer.Write(Stations[s]);
				writer.Write(StationLevels[s]);
			}
			writer.Flush();
			return stream.ToArray();
		}

		public static WorldRoutes FromBytes(byte[] bytes)
		{
			using MemoryStream stream = new MemoryStream(bytes);
			using BinaryReader reader = new BinaryReader(stream);
			if (reader.ReadInt32() != Magic)
			{
				throw new InvalidDataException("not a world routes file");
			}
			int version = reader.ReadInt32();
			if (version != Version)
			{
				throw new InvalidDataException($"world routes version {version}, expected {Version}: route them again");
			}
			RouteSettings settings = JsonUtility.FromJson<RouteSettings>(reader.ReadString());
			Route[] routes = new Route[reader.ReadInt32()];
			for (int r = 0; r < routes.Length; r++)
			{
				Route route = new Route { main = reader.ReadBoolean(), from = reader.ReadInt32(), to = reader.ReadInt32(), grade = reader.ReadSingle() };
				int length = reader.ReadInt32();
				route.cells = new int[length];
				route.track = new float[length];
				route.structures = new RouteStructure[length];
				for (int i = 0; i < length; i++)
				{
					route.cells[i] = reader.ReadInt32();
					route.track[i] = reader.ReadSingle();
					route.structures[i] = (RouteStructure)reader.ReadByte();
				}
				routes[r] = route;
			}
			int[] stations = new int[reader.ReadInt32()];
			float[] stationLevels = new float[stations.Length];
			for (int s = 0; s < stations.Length; s++)
			{
				stations[s] = reader.ReadInt32();
				stationLevels[s] = reader.ReadSingle();
			}
			return new WorldRoutes(settings, routes, stations, stationLevels);
		}
	}
}
