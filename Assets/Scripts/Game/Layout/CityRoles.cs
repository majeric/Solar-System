using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Layout
{
	/// What a city's cell is for (docs/settlement-plan.html, "The city"), given before any street or plot is laid
	public enum CellRole : byte
	{
		/// Not a city's planned cell: its streets and plots are laid as every settlement's are
		None,

		/// The centre: very tall towers standing in a park
		Towers,

		/// The railway's station
		Station,

		/// The civic square beside the station, the promenade from it to the towers
		Civic,

		/// A quarter's heart: its square and main street, the tallest and densest of its building round them
		Square,

		/// The rest of a quarter, its building thinning away from its square
		Quarter,

		/// A green wedge of water: a river through the city, with its banks as park
		Water,

		/// A green wedge of park and meadow, paths through it, between the quarters out to the fields
		Park,

		/// The frayed edge: houses in big gardens, then allotments
		Gardens,

		/// The capital's centre, the space elevator's base: kept as its own place, no towers, plots or paths through it
		Landmark,

		/// A town's square, where its two ways meet, its hero on it (docs/settlement-plan.html, "The town")
		Market,

		/// A town's old core round its square: short, irregular blocks built to the street
		OldCore,

		/// A village's cell: one lane through it, houses either side with gardens behind, a green with the hero at its head, allotments
		/// at one end and a paddock at the other (docs/settlement-plan.html, "The village")
		Village,
	}

	/// Each cell of a city given a role at bake time, before the streets (Majeric, 2026-11-04: "A city, particularly a post-scarcity
	/// society city isn't one that's a dense grid of buildings"). The plan: towers in a park at the centre, the station with the civic
	/// square beside it, four or five quarters round their own squares, green wedges between them out to the fields, with any big river
	/// as a wedge of water, and gardens at the frayed edge. About half the cells are built. The roles are saved beside the streets
	/// (a byte a cell) for the game to read as it builds a cell
	public static class CityRoles
	{
		/// The flow (as WorldRivers keeps it) from which a river through a city is a wedge of water
		private const float RiverFlow = 50;

		/// The share of a city's cells in its quarters, the civic square and station aside
		private const float QuarterShare = 0.42f;

		public static string PathFor(string body) => $"Assets/Generated/Layout/{body} City Roles.bytes";

		/// Built roles: streets between them, plots in them
		public static bool Built(CellRole role) => role is CellRole.Station or CellRole.Civic or CellRole.Square or CellRole.Quarter or CellRole.Market or CellRole.OldCore;

		/// Green roles with no plots: paths through them instead of along their edges (the capital's landmark none: a way meets it at its
		/// edge)
		public static bool Open(CellRole role) => role is CellRole.Towers or CellRole.Water or CellRole.Park or CellRole.Landmark;

		/// Every cell's role (None outside the cities and towns), and for a quarter's cells the cell holding its square (-1 elsewhere). Every
		/// city and the capital, as Saltmere's city 8 was laid out first (Majeric, 2026-11-06, on city 8: "It's workable", then "roll out to
		/// all cities"); and every town, as town 14 was (Majeric, 2026-11-21, snapshot 3HJH: "the settlements are just a grid of buildings.
		/// They need a coherent structure"; 2026-11-22: "Roll out")
		public static CellRole[] Work(WorldCells cells, WorldSettlements settlements, WorldRivers rivers, WorldRoutes routes, out int[] squareOf)
		{
			CellRole[] roles = new CellRole[cells.Count];
			squareOf = new int[cells.Count];
			System.Array.Fill(squareOf, -1);
			if (!(cells.Surface is SphereSurface))
			{
				return roles;
			}
			for (int s = 0; s < settlements.Places.Length; s++)
			{
				if (settlements.Places[s].kind is SettlementKind.City or SettlementKind.Capital)
				{
					City(cells, settlements, s, rivers, routes, roles, squareOf);
				}
				else if (settlements.Places[s].kind == SettlementKind.Town)
				{
					Town(cells, settlements, s, rivers, routes, roles, squareOf);
				}
				else if (settlements.Places[s].kind == SettlementKind.Village)
				{
					// (every village: Majeric, 2026-11-22, "Yes, villages"; a station's cell stays the station's)
					foreach (int c in settlements.Places[s].cells)
					{
						roles[c] = routes != null && routes.IsStation(c) ? CellRole.Station : CellRole.Village;
					}
				}
			}
			return roles;
		}

		private static void City(WorldCells cells, WorldSettlements settlements, int s, WorldRivers rivers, WorldRoutes routes, CellRole[] roles, int[] squareOf)
		{
			Settlement place = settlements.Places[s];
			ISurface surface = cells.Surface;
			Vector3 origin = cells.Seeds[place.centre];
			Dictionary<int, Vector2> at = new Dictionary<int, Vector2>();
			foreach (int c in place.cells)
			{
				at[c] = surface.ToLocal(origin, cells.Seeds[c]);
			}
			bool Inside(int c) => settlements.SettlementOf[c] == s;
			bool Free(int c) => roles[c] == CellRole.None;
			IEnumerable<int> Around(int c)
			{
				for (int k = 0; k < cells.CornerCount(c); k++)
				{
					int n = cells.Neighbour(c, k);
					if (Inside(n))
					{
						yield return n;
					}
				}
			}

			// The towers at the centre, the station where the railway arrives, and the civic square between them. The capital keeps the
			// space elevator's base as its centre (Majeric, 2026-11-06): its towers stand in the cell beside it farthest from the station
			bool capital = place.kind == SettlementKind.Capital;
			int towers = place.centre;
			if (capital)
			{
				roles[place.centre] = CellRole.Landmark;
			}
			else
			{
				roles[towers] = CellRole.Towers;
			}
			List<int> stations = new List<int>();
			foreach (int c in place.cells)
			{
				if (routes != null && System.Array.IndexOf(routes.Stations, c) >= 0 && Free(c))
				{
					roles[c] = CellRole.Station;
					stations.Add(c);
				}
			}
			if (capital)
			{
				float farthest = float.NegativeInfinity;
				foreach (int n in Around(place.centre))
				{
					float d = float.PositiveInfinity;
					foreach (int station in stations)
					{
						d = Mathf.Min(d, (at[n] - at[station]).magnitude);
					}
					if (Free(n) && d > farthest)
					{
						farthest = d;
						towers = n;
					}
				}
				if (towers != place.centre)
				{
					roles[towers] = CellRole.Towers;
				}
			}
			int civic = -1;
			float nearest = float.PositiveInfinity;
			foreach (int n in Around(towers))
			{
				if (!Free(n))
				{
					continue;
				}
				bool beside = false;
				float d = float.PositiveInfinity;
				foreach (int station in stations)
				{
					beside |= new List<int>(Around(station)).Contains(n);
					d = Mathf.Min(d, (at[n] - at[station]).magnitude);
				}
				d -= beside ? 1e6f : 0;
				if (d < nearest)
				{
					nearest = d;
					civic = n;
				}
			}
			if (civic >= 0)
			{
				roles[civic] = CellRole.Civic;
			}

			// A big river or a lake through the city is a wedge of water
			foreach (int c in place.cells)
			{
				if (Free(c) && rivers != null && (rivers.Flow[c] >= RiverFlow || rivers.Lake[c] >= 0))
				{
					roles[c] = CellRole.Water;
				}
			}

			// The quarters' squares: as far apart as can be, and from the towers, station, civic square and water, in the first rings
			int quarters = Mathf.Clamp(place.cells.Length / 6, 3, 5);
			List<int> kept = new List<int>();
			List<int> candidates = new List<int>();
			foreach (int c in place.cells)
			{
				if (!Free(c))
				{
					kept.Add(c);
				}
				else if (settlements.Ring[c] is 1 or 2)
				{
					candidates.Add(c);
				}
			}
			quarters = Mathf.Min(quarters, candidates.Count);
			int[] best = null;
			float bestScore = float.NegativeInfinity;
			int[] pick = new int[quarters];
			void Choose(int from, int depth)
			{
				if (depth == quarters)
				{
					float apart = float.PositiveInfinity, clear = float.PositiveInfinity, rings = 0;
					for (int i = 0; i < quarters; i++)
					{
						rings += settlements.Ring[pick[i]];
						for (int j = i + 1; j < quarters; j++)
						{
							apart = Mathf.Min(apart, (at[pick[i]] - at[pick[j]]).magnitude);
						}
						foreach (int k in kept)
						{
							clear = Mathf.Min(clear, (at[pick[i]] - at[k]).magnitude);
						}
					}
					float score = Mathf.Min(apart, 1.5f * clear) - 20 * rings / quarters;
					if (score > bestScore)
					{
						bestScore = score;
						best = (int[])pick.Clone();
					}
					return;
				}
				for (int i = from; i <= candidates.Count - (quarters - depth); i++)
				{
					pick[depth] = candidates[i];
					Choose(i + 1, depth + 1);
				}
			}
			if (quarters > 0)
			{
				Choose(0, 0);
			}
			List<int> squares = new List<int>(best ?? new int[0]);
			foreach (int square in squares)
			{
				roles[square] = CellRole.Square;
				squareOf[square] = square;
			}

			// Each quarter grown from its square, nearest first, never touching another quarter, so green lies between them
			int cap = Mathf.RoundToInt(place.cells.Length * QuarterShare);
			int built = squares.Count;
			for (int round = 0; round < 2; round++)
			{
				foreach (int square in squares)
				{
					if (built >= cap)
					{
						break;
					}
					int chosen = -1;
					(int ring, float d) chosenKey = (int.MaxValue, float.PositiveInfinity);
					foreach (int c in place.cells)
					{
						if (squareOf[c] != square)
						{
							continue;
						}
						foreach (int n in Around(c))
						{
							if (!Free(n) || Nearest(n, squares, at) != square)
							{
								continue;
							}
							bool touches = false;
							foreach (int m in Around(n))
							{
								touches |= squareOf[m] >= 0 && squareOf[m] != square;
							}
							(int, float) key = (settlements.Ring[n], (at[n] - at[square]).magnitude);
							if (!touches && key.CompareTo(chosenKey) < 0)
							{
								chosenKey = key;
								chosen = n;
							}
						}
					}
					if (chosen >= 0)
					{
						roles[chosen] = CellRole.Quarter;
						squareOf[chosen] = square;
						built++;
					}
				}
			}

			// The rest green: gardens at the frayed edge, park between the quarters
			foreach (int c in place.cells)
			{
				if (!Free(c))
				{
					continue;
				}
				bool edge = false;
				for (int k = 0; k < cells.CornerCount(c); k++)
				{
					edge |= !Inside(cells.Neighbour(c, k));
				}
				roles[c] = edge && settlements.Ring[c] >= 3 ? CellRole.Gardens : CellRole.Park;
			}
		}

		/// A town's cells (docs/settlement-plan.html, "The town"): the station on the line's cell; the square, with the hero, at its
		/// centre (the nearest other cell where the centre is the station, as the hero's cell is chosen: WorldSpecialPlaces); the old core
		/// beside the square, on the station's side first; one green, on the river where there is one, else farthest from the square; and
		/// the rest later rows in gardens, with allotments at the edge
		private static void Town(WorldCells cells, WorldSettlements settlements, int s, WorldRivers rivers, WorldRoutes routes, CellRole[] roles, int[] squareOf)
		{
			Settlement place = settlements.Places[s];
			bool Free(int c) => roles[c] == CellRole.None;
			bool Beside(int a, int b)
			{
				for (int k = 0; k < cells.CornerCount(a); k++)
				{
					if (cells.Neighbour(a, k) == b)
					{
						return true;
					}
				}
				return false;
			}
			float Apart(int a, int b) => Vector3.Distance(cells.Seeds[a], cells.Seeds[b]);

			int station = -1;
			foreach (int c in place.cells)
			{
				if (routes != null && routes.IsStation(c))
				{
					roles[c] = CellRole.Station;
					station = c;
				}
			}
			int market = -1;
			foreach (int c in place.cells)
			{
				if (Free(c) && (market < 0 || Apart(c, place.centre) < Apart(market, place.centre)))
				{
					market = c;
				}
			}
			if (market < 0)
			{
				return;
			}
			roles[market] = CellRole.Market;
			squareOf[market] = market;

			int cores = Mathf.Max(1, (place.cells.Length - 3) / 2);
			for (int i = 0; i < cores; i++)
			{
				int core = -1;
				(int away, float d) coreKey = (int.MaxValue, float.PositiveInfinity);
				foreach (int c in place.cells)
				{
					(int, float) key = (station >= 0 && Beside(c, station) ? 0 : 1, Apart(c, market));
					if (Free(c) && Beside(c, market) && key.CompareTo(coreKey) < 0)
					{
						coreKey = key;
						core = c;
					}
				}
				if (core < 0)
				{
					break;
				}
				roles[core] = CellRole.OldCore;
				squareOf[core] = market;
			}

			int green = -1;
			(int dry, float d) greenKey = (int.MaxValue, float.PositiveInfinity);
			foreach (int c in place.cells)
			{
				bool river = rivers != null && (rivers.IsRiver(c) || rivers.Lake[c] >= 0);
				(int, float) key = (river ? 0 : 1, -Apart(c, market));
				if (Free(c) && key.CompareTo(greenKey) < 0)
				{
					greenKey = key;
					green = c;
				}
			}
			if (green >= 0)
			{
				roles[green] = CellRole.Park;
			}
			foreach (int c in place.cells)
			{
				if (Free(c))
				{
					roles[c] = CellRole.Gardens;
				}
			}
		}

		private static int Nearest(int c, List<int> squares, Dictionary<int, Vector2> at)
		{
			int nearest = -1;
			float least = float.PositiveInfinity;
			foreach (int square in squares)
			{
				float d = (at[c] - at[square]).magnitude;
				if (d < least)
				{
					least = d;
					nearest = square;
				}
			}
			return nearest;
		}

		public static byte[] ToBytes(CellRole[] roles)
		{
			using MemoryStream stream = new MemoryStream();
			using BinaryWriter writer = new BinaryWriter(stream);
			writer.Write(roles.Length);
			foreach (CellRole role in roles)
			{
				writer.Write((byte)role);
			}
			return stream.ToArray();
		}

		public static CellRole[] FromBytes(byte[] bytes)
		{
			using BinaryReader reader = new BinaryReader(new MemoryStream(bytes));
			CellRole[] roles = new CellRole[reader.ReadInt32()];
			for (int c = 0; c < roles.Length; c++)
			{
				roles[c] = (CellRole)reader.ReadByte();
			}
			return roles;
		}

		private static readonly Dictionary<string, (System.DateTime written, CellRole[] roles)> Read = new Dictionary<string, (System.DateTime, CellRole[])>();

		/// A cell's role as the game reads it, from the roles saved beside the streets (read again when they are saved again)
		public static CellRole Of(ISurface surface, int cell)
		{
			CellRole[] roles = RolesOf(surface);
			return cell < roles.Length ? roles[cell] : CellRole.None;
		}

		/// The cells with a role, as the game reads them
		public static List<int> CellsOf(ISurface surface, CellRole role)
		{
			CellRole[] roles = RolesOf(surface);
			List<int> found = new List<int>();
			for (int c = 0; c < roles.Length; c++)
			{
				if (roles[c] == role)
				{
					found.Add(c);
				}
			}
			return found;
		}

		private static CellRole[] RolesOf(ISurface surface)
		{
			string body = surface == SphereSurface.Instance ? "Humble Abode" : "Fair Weather";
			string path = GameAssets.Data(PathFor(body));
			lock (Read)
			{
				System.DateTime written = File.Exists(path) ? File.GetLastWriteTimeUtc(path) : default;
				if (!Read.TryGetValue(body, out (System.DateTime written, CellRole[] roles) known) || known.written != written)
				{
					known = (written, written != default ? FromBytes(File.ReadAllBytes(path)) : new CellRole[0]);
					Read[body] = known;
				}
				return known.roles;
			}
		}
	}
}
