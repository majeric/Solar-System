using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Layout
{
	/// Counts where the plan's meetings stack up (Majeric, 2026-11-11: "How do we create a better system where we don't
	/// get messy intersections?", after snapshot YJFY: a turnout, two culverts and two river walks in one place). A meeting
	/// is anywhere two things of the plan come together and something has to be built for it: a railway over a river, a
	/// turnout, a portal, a lane's or a town way's crossing, a join tile, a junction, a confluence. Each is given the
	/// ground it needs, and two whose grounds overlap are a stack: nothing in the plan made them one place or kept them
	/// apart. Reads the baked cell plans only and changes nothing; the count is the measure a generator's fix is judged by
	public static class MeetingsReport
	{
		private enum Kind
		{
			RailOverRiver,
			Turnout,
			Portal,
			LaneCrossing,
			WayOverRail,
			WayOverRiver,
			JoinTile,
			Junction,
			Confluence,
			Station,
		}

		private static readonly string[] Names =
		{
			"railway over river", "turnout", "tunnel portal", "lane crossing", "town way over railway", "town way over river", "join tile", "railway junction", "confluence", "station",
		};

		private struct Site
		{
			public Kind kind;
			public int cell;
			public MeetingGround ground;
			public string note;

			public Vector3 At => ground.Middle;
		}

		private const float RailRiverReach = MeetingGround.RailOverRiver;

		/// Sites of a kind this close are the same one seen from two cells (m)
		private const float Same = 1;

		private const float Grid = 200;

		public const string Output = "Temp/meetings-report.txt";

		[MenuItem("Heliopause/World/Count Stacked Meetings")]
		private static void Menu()
		{
			Debug.Log(Write(EditorPrefs.GetString("Layout.Body", "Humble Abode")));
			EditorUtility.RevealInFinder(Output);
		}

		/// Writes the whole report on the baked plans to Temp/meetings-report.txt and gives back its summary
		public static string Write(string body)
		{
			List<CellPlan> plans = new List<CellPlan>();
			using (CellPack.Reader reader = new CellPack.Reader(CellPackBaker.PathFor(body), LayoutSurfaces.For(body)))
			{
				for (int c = 0; c < reader.Count; c++)
				{
					plans.Add(reader.Read(c));
				}
			}

			return Write(body, plans, Output);
		}

		public const string DryOutput = "Temp/meetings-dry-run.txt";

		/// Tries the streets layer as the code now lays it, without baking: the paths and plots laid in memory from the saved
		/// layers, the cell plans cut from them in memory, and the count made on those (Temp/meetings-dry-run.txt). Nothing is
		/// saved. Gives back the summary, with the ways' lengths before and after
		public static string DryRun(string body, bool asking = true)
		{
			System.Diagnostics.Stopwatch timer = System.Diagnostics.Stopwatch.StartNew();
			WorldStreets before = WorldStreetsBaker.Load(body);
			WorldStreets tried;
			WorldCells cells;
			WorldStreets.AskCrossings = asking;
			try
			{
				tried = WorldStreetsBaker.Lay(body, LayoutSettingsAssets.For(body).streets, out CellRole[] _, out cells);
			}
			finally
			{
				WorldStreets.AskCrossings = true;
			}
			if (tried == null || before == null)
			{
				return "the layers the streets are laid from aren't all baked";
			}

			long laid = timer.ElapsedMilliseconds;
			List<CellPlan> plans = CellPackBaker.Cut(body, tried);
			if (plans == null)
			{
				return "the layers the cell plans are cut from aren't all baked";
			}

			long cut = timer.ElapsedMilliseconds - laid;
			string summary = Write(body + (asking ? " (dry run)" : " (dry run, the ways not asking)"), plans, asking ? DryOutput : DryOutput.Replace(".txt", "-not-asking.txt"));
			return $"{summary}\nBaked: {WorldStreetsBaker.Summary(before, cells.Surface)}\nTried: {WorldStreetsBaker.Summary(tried, cells.Surface)}\n{(asking ? WorldStreets.LastAsking : "not asking")}\nLaid in {laid} ms, cut in {cut} ms";
		}

		/// Tries the curves and crossings as the code now shapes them, without baking: shaped in memory from the saved layers,
		/// once with the turnouts asking for their ground and once without, and each counted for turnouts standing on a
		/// railway's crossing of a river (their grounds overlapping). Nothing is saved; what follows the corridors in the bake
		/// (claims, lanes, ground edits, streets, cell plans) isn't made, so this counts the railway's own meetings only
		public static string DryRunRailway(string body)
		{
			StringBuilder text = new StringBuilder();
			WorldCorridors baked = WorldCorridorsBaker.Load(body);
			WorldHeights heights = WorldHeightsBaker.Load(body);
			WorldRoutes routes = WorldRoutesBaker.Load(body);
			text.AppendLine("Baked: " + (baked != null ? Railway(baked, heights, routes) : "none"));
			foreach (bool asking in new[] { false, true })
			{
				System.Diagnostics.Stopwatch timer = System.Diagnostics.Stopwatch.StartNew();
				RailAlignment.TurnoutsAsk = asking;
				WorldCorridors tried;
				try
				{
					tried = WorldCorridorsBaker.Shape(body, LayoutSettingsAssets.For(body).corridors);
				}
				finally
				{
					RailAlignment.TurnoutsAsk = true;
				}

				if (tried == null)
				{
					return "the layers the corridors are shaped from aren't all baked";
				}

				RailAlignment.TurnoutsAsk = asking;
				try
				{
					text.AppendLine((asking ? "Asking: " : "Not asking: ") + Railway(tried, heights, routes) + $"; {WorldCorridorsBaker.Summary(tried)}; shaped in {timer.ElapsedMilliseconds} ms");
				}
				finally
				{
					RailAlignment.TurnoutsAsk = true;
				}
				if (asking)
				{
					text.AppendLine(RailAlignment.LastTurnouts);
				}
			}

			return text.ToString();
		}

		/// A set of corridors' turnouts and portals against its railways' crossings of rivers, and against each other
		private static string Railway(WorldCorridors corridors, WorldHeights heights, WorldRoutes routes)
		{
			List<MeetingGround> turnouts = new List<MeetingGround>(), crossings = new List<MeetingGround>();
			foreach (Node node in corridors.Nodes)
			{
				if (node.kind == NodeKind.Turnout)
				{
					turnouts.Add(MeetingGround.Turnout(node.centre, node.along, node.legRadius));
				}
				else if (node.kind == NodeKind.Bridge || node.kind == NodeKind.Culvert || node.kind == NodeKind.Aqueduct)
				{
					crossings.Add(MeetingGround.Disc(node.centre, Mathf.Max(node.radius, MeetingGround.RailOverRiver)));
				}
			}

			int onRivers = 0, together = 0;
			for (int i = 0; i < turnouts.Count; i++)
			{
				onRivers += crossings.Exists(crossing => crossing.Overlaps(turnouts[i])) ? 1 : 0;
				for (int j = i + 1; j < turnouts.Count; j++)
				{
					together += turnouts[i].Overlaps(turnouts[j]) ? 1 : 0;
				}
			}

			string portals = "";
			if (heights != null && routes != null)
			{
				List<MeetingGround> faces = new List<MeetingGround>();
				foreach (TunnelPortal portal in WorldTunnels.All(corridors, heights, routes.Settings))
				{
					faces.Add(MeetingGround.Disc(portal.centre, WorldTunnels.Edit(portal).radius));
				}

				int byTurnouts = 0, byRivers = 0, pairs = 0;
				for (int i = 0; i < faces.Count; i++)
				{
					byTurnouts += turnouts.Exists(turnout => turnout.Overlaps(faces[i])) ? 1 : 0;
					byRivers += crossings.Exists(crossing => crossing.Overlaps(faces[i])) ? 1 : 0;
					for (int j = i + 1; j < faces.Count; j++)
					{
						pairs += faces[i].Overlaps(faces[j]) ? 1 : 0;
					}
				}

				portals = $"; {faces.Count} portals, {byTurnouts} on a turnout's ground, {byRivers} on a river crossing's ground, {pairs} pairs of portals sharing ground";
			}

			return $"{turnouts.Count} turnouts, {crossings.Count} crossings of rivers, {onRivers} turnouts on a crossing's ground, {together} pairs of turnouts in a ladder{portals}";
		}

		public const string VariantsOutput = "Temp/meetings-variants.txt";

		/// Which piece of the kit each railway's crossing of water would get, and what the riverside walks beside it would do,
		/// counted from the baked plan by the rules of docs/intersections-kit.md, 1a and 1b (Majeric's decisions of 2026-11-11:
		/// a viaduct from 6 m, the line lifted to 4.5 m over a stream's bed for a segmental arch, a walk under the line where
		/// the line stands over half a person's height above it and by steps over it where less, stations on the ground). So
		/// that most places get the piece and not its fallback, this is counted before anything is modelled. Writes
		/// Temp/meetings-variants.txt and gives back the counts
		public static string Variants(string body)
		{
			// The kit's numbers: a viaduct from this height over the ground; the bank top over the bed; the line over the bed
			// for the arch; the least for a low arch and for a slab; a walk's headroom, the arch's depth, and how far it may dip
			const float viaductFrom = 6, bankOverBed = 2, archOver = 4.5f, lowOver = 2.4f, headroom = 2.7f, depth = 0.9f, dip = 0.3f, halfAPerson = 0.9f;
			// A lift is allowed outside a station's level stretch and a turnout's, with the climb and the curve's window past it
			const float stationLevel = 190, turnoutLevel = 60, climb = 155, walkNear = 40, turnoutKeepOff = 70;

			List<CellPlan> plans = new List<CellPlan>();
			using (CellPack.Reader reader = new CellPack.Reader(CellPackBaker.PathFor(body), LayoutSurfaces.For(body)))
			{
				for (int c = 0; c < reader.Count; c++)
				{
					plans.Add(reader.Read(c));
				}
			}

			List<Vector3> stations = new List<Vector3>(), turnouts = new List<Vector3>();
			foreach (CellPlan plan in plans)
			{
				if (plan.station)
				{
					stations.Add(plan.ToWorld(Vector2.zero));
				}

				foreach (CellTurnout turnout in plan.turnouts)
				{
					turnouts.Add(plan.ToWorld(turnout.centre));
				}
			}

			float Nearest(List<Vector3> points, Vector3 at)
			{
				float best = float.PositiveInfinity;
				foreach (Vector3 point in points)
				{
					best = Mathf.Min(best, (point - at).magnitude);
				}

				return best;
			}

			SortedDictionary<string, List<string>> crossings = new SortedDictionary<string, List<string>>(), walks = new SortedDictionary<string, List<string>>();
			void Count(SortedDictionary<string, List<string>> table, string variant, string place)
			{
				if (!table.TryGetValue(variant, out List<string> list))
				{
					table[variant] = list = new List<string>();
				}

				list.Add(place);
			}

			foreach (CellPlan plan in plans)
			{
				foreach (CellPiece rail in plan.pieces)
				{
					if (!WorldCorridors.IsRailway(rail.kind) || rail.track == null)
					{
						continue;
					}

					foreach (CellPiece river in plan.pieces)
					{
						if (river.kind != ClaimKind.River || river.editHeight == null)
						{
							continue;
						}

						for (int a = 0; a + 1 < rail.points.Length; a++)
						{
							for (int b = 0; b + 1 < river.points.Length; b++)
							{
								if (!Meet(rail.points[a], rail.points[a + 1], river.points[b], river.points[b + 1], out float s, out float u))
								{
									continue;
								}

								Vector2 at = Vector2.Lerp(rail.points[a], rail.points[a + 1], s);
								if (!WorldStreets.Inside(plan.corners, at))
								{
									continue;
								}

								Vector3 world = plan.ToWorld(at);
								float over = Mathf.Lerp(rail.track[a], rail.track[a + 1], s) - Mathf.Lerp(river.editHeight[b], river.editHeight[b + 1], u);
								float width = Mathf.Lerp(river.widths[b], river.widths[b + 1], u);
								bool town = plan.settlement >= 0;
								float toStation = Nearest(stations, world), toTurnout = Nearest(turnouts, world);
								bool lift = toStation > stationLevel + climb && toTurnout > turnoutLevel + climb;
								string place = string.Format(CultureInfo.InvariantCulture, "cell {0} ({1}, water {2:F1} m wide, line {3:F1} m over the bed, station {4:F0} m, turnout {5:F0} m)",
									plan.cell, town ? "town" : "country", width, over, toStation, toTurnout > 9999 ? 9999 : toTurnout);
								string variant;
								float after = over;
								if (rail.bore != null && rail.bore[a] && rail.bore[a + 1])
								{
									variant = "0 in a tunnel under the water: nothing built";
								}
								else if (over - bankOverBed >= viaductFrom)
								{
									variant = "1 Viaduct: the water and each way under their own spans";
								}
								else if (width > 5)
								{
									variant = "2 Rail Bridge over a river, a land span each side for the walks";
								}
								else if (over >= archOver)
								{
									variant = "3 Stream Arch in a Bank Face, the line high enough already";
								}
								else if (lift)
								{
									variant = "4 Stream Arch in a Bank Face, the line lifted to 4.5 m";
									after = archOver;
								}
								else if (over >= lowOver + (town ? width : width + 1.2f) / 5)
								{
									variant = "5 Low Arch (no lift allowed: by a station or a turnout)";
								}
								else if (over >= lowOver)
								{
									variant = "6 Rail Bridge, short slab span (no lift allowed)";
								}
								else
								{
									variant = "7 unresolved: the line under 2.4 m over the bed and no lift allowed";
								}

								Count(crossings, variant, place);

								// The riverside walks beside it, where there are any within reach
								int near = 0;
								foreach (CellPath path in plan.paths)
								{
									near += path.kind == PathKind.RiverWalk && (Mathf.Min((path.a - at).magnitude, (path.b - at).magnitude) < walkNear) ? 1 : 0;
								}

								if (near == 0 || variant[0] == '0')
								{
									continue;
								}

								float h = after - bankOverBed;
								string walk;
								if (toTurnout < turnoutKeepOff)
								{
									walk = "f inside a turnout's keep-off: the walk turns to the nearest crossing, or ends at a landing";
								}
								else if (h >= viaductFrom)
								{
									walk = "a between the viaduct's piers: nothing built";
								}
								else if (h >= headroom + depth)
								{
									walk = "b Passage at the walk's own level, 2.7 m headroom";
								}
								else if (h > halfAPerson && lift)
								{
									walk = "c line lifted to 3.0 m over the walk, walk lowered 0.3 m: passes under (Majeric's rule)";
								}
								else if (h > halfAPerson && h >= headroom - 0.3f + depth - dip)
								{
									walk = "d Passage with the walk lowered 0.3 m, no lift";
								}
								else
								{
									walk = "e Stone Steps over the line (under half a person's height, or no room to lift)";
								}

								Count(walks, walk, place + string.Format(CultureInfo.InvariantCulture, ", {0} walk pieces near, line {1:F1} m over the walk", near, h));
							}
						}
					}
				}
			}

			StringBuilder head = new StringBuilder($"Which piece each railway crossing of water would get in {body}'s plan (docs/intersections-kit.md, 1a and 1b):\n");
			foreach (KeyValuePair<string, List<string>> row in crossings)
			{
				head.AppendLine($"  {row.Value.Count,4}  {row.Key.Substring(2)}");
			}

			head.AppendLine("Riverside walks at those crossings:");
			foreach (KeyValuePair<string, List<string>> row in walks)
			{
				head.AppendLine($"  {row.Value.Count,4}  {row.Key.Substring(2)}");
			}

			StringBuilder all = new StringBuilder(head.ToString());
			foreach (SortedDictionary<string, List<string>> table in new[] { crossings, walks })
			{
				foreach (KeyValuePair<string, List<string>> row in table)
				{
					all.AppendLine().AppendLine(row.Key.Substring(2) + ":");
					foreach (string place in row.Value)
					{
						all.AppendLine("    " + place);
					}
				}
			}

			File.WriteAllText(VariantsOutput, all.ToString());
			return head.ToString();
		}

		private static string Write(string body, List<CellPlan> plans, string path)
		{
			List<Site> sites = new List<Site>();
			foreach (CellPlan plan in plans)
			{
				Gather(plan, sites);
			}

			// Each station's whole ground (StationSite.Grounds: its plinth's bench and slope, its forecourt and the walk out)
			string named = body.Split(" (")[0];
			WorldCells cells = WorldCellsBaker.Load(named);
			WorldHeights heights = WorldHeightsBaker.Load(named);
			WorldSettlements settlements = WorldSettlementsBaker.Load(named);
			foreach (StationSite station in StationSite.All(WorldCorridorsBaker.Load(named)))
			{
				foreach (MeetingGround ground in station.Grounds(heights, cells, settlements))
				{
					sites.Add(new Site { kind = Kind.Station, cell = cells != null ? cells.CellAt(station.node) : -1, ground = ground, note = station.terminus ? "terminus" : "through" });
				}
			}

			sites = Distinct(sites);
			List<(int a, int b)> pairs = Stacks(sites);
			string text = Describe(body, plans.Count, sites, pairs, out string summary);
			File.WriteAllText(path, text);
			return summary;
		}

		private static void Gather(CellPlan plan, List<Site> sites)
		{
			float radius = plan.seed.magnitude;

			void Add(Kind kind, MeetingGround ground, string note = null)
			{
				sites.Add(new Site { kind = kind, cell = plan.cell, ground = ground, note = note });
			}

			MeetingGround Disc(Vector2 local, float reach) => MeetingGround.Disc(plan.ToWorld(local), reach);

			// A direction of the plan's frame at a point of it, on the planet
			Vector3 Way(Vector2 local, Vector2 along) => plan.ToWorld(local + along.normalized * 10) - plan.ToWorld(local);

			// A railway over a river: found as the builder finds it (LayoutEdges.RiverCrossings), every one counted
			foreach (CellPiece rail in plan.pieces)
			{
				if (!WorldCorridors.IsRailway(rail.kind) || rail.track == null)
				{
					continue;
				}

				foreach (CellPiece river in plan.pieces)
				{
					if (river.kind != ClaimKind.River || river.editHeight == null)
					{
						continue;
					}

					for (int a = 0; a + 1 < rail.points.Length; a++)
					{
						for (int b = 0; b + 1 < river.points.Length; b++)
						{
							if (!Meet(rail.points[a], rail.points[a + 1], river.points[b], river.points[b + 1], out float s, out float u))
							{
								continue;
							}

							Vector2 at = Vector2.Lerp(rail.points[a], rail.points[a + 1], s);
							if (!WorldStreets.Inside(plan.corners, at))
							{
								continue;
							}

							float over = Mathf.Lerp(rail.track[a], rail.track[a + 1], s) - Mathf.Lerp(river.editHeight[b], river.editHeight[b + 1], u);
							bool bored = rail.bore != null && rail.bore[a] && rail.bore[a + 1];
							bool deck = rail.editHeight == null || float.IsNaN(rail.editHeight[a]) && float.IsNaN(rail.editHeight[a + 1]);
							string what = bored ? "bore" : deck ? "deck" : over >= RailAlignment.LowCulvert - 0.2f ? "culvert" : over <= -4 ? "trough" : "nothing built";
							Add(Kind.RailOverRiver, Disc(at, RailRiverReach), string.Format(CultureInfo.InvariantCulture, "{0}, track {1:F1} m over the bed", what, over));
						}
					}
				}
			}

			foreach (CellTurnout turnout in plan.turnouts)
			{
				Add(Kind.Turnout, MeetingGround.Turnout(plan.ToWorld(turnout.centre), Way(turnout.centre, turnout.along), turnout.radius));
			}

			foreach (CellPortal portal in plan.portals)
			{
				if (portal.own)
				{
					Add(Kind.Portal, Disc(portal.centre, portal.radius));
				}
			}

			foreach (CellCrossing crossing in plan.crossings)
			{
				Add(Kind.LaneCrossing, MeetingGround.Crossing(plan.ToWorld(crossing.centre), Way(crossing.centre, crossing.along), crossing.span / 2, plan.laneWidth), crossing.kind.ToString());
			}

			foreach (CellPath path in plan.paths)
			{
				foreach (WayCrossings.Meeting meeting in WayCrossings.Along(plan, path.a, path.b))
				{
					if (WorldStreets.Inside(plan.corners, meeting.centre))
					{
						Add(meeting.river ? Kind.WayOverRiver : Kind.WayOverRail, MeetingGround.Crossing(plan.ToWorld(meeting.centre), Way(meeting.centre, path.b - path.a), meeting.span / 2, path.width),
							path.kind + (meeting.structure ? ", under a deck or over a bore" : ""));
					}
				}
			}

			foreach (CellTile tile in plan.tiles)
			{
				if (tile.own)
				{
					Add(Kind.JoinTile, MeetingGround.Disc(tile.at.normalized * radius, tile.clear), "kind " + tile.kind);
				}
			}

			foreach (CellSpot spot in plan.spots)
			{
				if ((spot.kind == ClaimKind.Junction || spot.kind == ClaimKind.Confluence) && WorldStreets.Inside(plan.corners, spot.centre))
				{
					Add(spot.kind == ClaimKind.Junction ? Kind.Junction : Kind.Confluence, Disc(spot.centre, spot.radius));
				}
			}
		}

		/// Two meetings that are one thing by design, so their sharing ground is no stack: a turnout stands in its junction,
		/// turnouts one after another are one ladder (docs/world-plan.md, How trains split and merge: "junctions under 500 m
		/// apart merge into one ladder"), and a join tile is what a way's crossing is built as
		private static bool Benign(Kind a, Kind b)
		{
			if (a > b)
			{
				(a, b) = (b, a);
			}

			bool crossing = a == Kind.LaneCrossing || a == Kind.WayOverRail || a == Kind.WayOverRiver;
			// (and a station stands at its node's junction, its forecourt's walk on its own plinth's ground)
			return a == Kind.Turnout && (b == Kind.Junction || b == Kind.Turnout) || crossing && b == Kind.JoinTile || a == Kind.Junction && b == Kind.Station || a == Kind.Station && b == Kind.Station;
		}

		private static Vector3Int Key(Vector3 at) => new Vector3Int(Mathf.FloorToInt(at.x / Grid), Mathf.FloorToInt(at.y / Grid), Mathf.FloorToInt(at.z / Grid));

		private static Dictionary<Vector3Int, List<int>> Buckets(List<Site> sites)
		{
			Dictionary<Vector3Int, List<int>> buckets = new Dictionary<Vector3Int, List<int>>();
			for (int i = 0; i < sites.Count; i++)
			{
				Vector3Int key = Key(sites[i].At);
				if (!buckets.TryGetValue(key, out List<int> list))
				{
					buckets[key] = list = new List<int>();
				}

				list.Add(i);
			}

			return buckets;
		}

		private static IEnumerable<int> Near(Dictionary<Vector3Int, List<int>> buckets, Vector3 at, int reach = 1)
		{
			Vector3Int key = Key(at);
			for (int x = -reach; x <= reach; x++)
			{
				for (int y = -reach; y <= reach; y++)
				{
					for (int z = -reach; z <= reach; z++)
					{
						if (buckets.TryGetValue(key + new Vector3Int(x, y, z), out List<int> list))
						{
							foreach (int i in list)
							{
								yield return i;
							}
						}
					}
				}
			}
		}

		/// One of each: a site two cells both hold is counted once
		private static List<Site> Distinct(List<Site> sites)
		{
			Dictionary<Vector3Int, List<int>> buckets = Buckets(sites);
			List<Site> kept = new List<Site>();
			for (int i = 0; i < sites.Count; i++)
			{
				bool seen = false;
				foreach (int j in Near(buckets, sites[i].At))
				{
					if (j < i && sites[j].kind == sites[i].kind && (sites[j].At - sites[i].At).sqrMagnitude < Same * Same)
					{
						seen = true;
						break;
					}
				}

				if (!seen)
				{
					kept.Add(sites[i]);
				}
			}

			return kept;
		}

		private static List<(int a, int b)> Stacks(List<Site> sites)
		{
			Dictionary<Vector3Int, List<int>> buckets = Buckets(sites);
			List<(int a, int b)> pairs = new List<(int a, int b)>();
			float furthest = 0;
			foreach (Site site in sites)
			{
				furthest = Mathf.Max(furthest, site.ground.Extent);
			}

			for (int i = 0; i < sites.Count; i++)
			{
				foreach (int j in Near(buckets, sites[i].At, Mathf.CeilToInt((sites[i].ground.Extent + furthest) / Grid)))
				{
					if (j > i && !Benign(sites[i].kind, sites[j].kind) && sites[i].ground.Overlaps(sites[j].ground))
					{
						pairs.Add((i, j));
					}
				}
			}

			return pairs;
		}

		private static string Describe(string body, int cells, List<Site> sites, List<(int a, int b)> pairs, out string summary)
		{
			int kinds = Names.Length;
			int[] totals = new int[kinds];
			foreach (Site site in sites)
			{
				totals[(int)site.kind]++;
			}

			// The stacks as places: every site joined to those it overlaps
			int[] parent = new int[sites.Count];
			for (int i = 0; i < parent.Length; i++)
			{
				parent[i] = i;
			}

			int Root(int i)
			{
				while (parent[i] != i)
				{
					parent[i] = parent[parent[i]];
					i = parent[i];
				}

				return i;
			}

			int[,] byKinds = new int[kinds, kinds];
			foreach ((int a, int b) in pairs)
			{
				int ka = Mathf.Min((int)sites[a].kind, (int)sites[b].kind), kb = Mathf.Max((int)sites[a].kind, (int)sites[b].kind);
				byKinds[ka, kb]++;
				parent[Root(a)] = Root(b);
			}

			Dictionary<int, List<int>> places = new Dictionary<int, List<int>>();
			foreach ((int a, int _) in pairs)
			{
				int root = Root(a);
				if (!places.ContainsKey(root))
				{
					places[root] = new List<int>();
				}
			}

			for (int i = 0; i < sites.Count; i++)
			{
				if (places.TryGetValue(Root(i), out List<int> members))
				{
					members.Add(i);
				}
			}

			List<List<int>> ordered = new List<List<int>>(places.Values);
			ordered.Sort((x, y) => y.Count != x.Count ? y.Count.CompareTo(x.Count) : sites[x[0]].cell.CompareTo(sites[y[0]].cell));

			StringBuilder head = new StringBuilder();
			head.AppendLine($"Stacked meetings in {body}'s plan ({cells} cells): {sites.Count} meetings, {ordered.Count} places where two or more share ground ({pairs.Count} overlapping pairs)");
			head.AppendLine();
			head.AppendLine("Meetings by kind:");
			for (int k = 0; k < kinds; k++)
			{
				head.AppendLine($"  {totals[k],6}  {Names[k]}");
			}

			head.AppendLine();
			head.AppendLine("Overlapping pairs by kind:");
			for (int a = 0; a < kinds; a++)
			{
				for (int b = a; b < kinds; b++)
				{
					if (byKinds[a, b] > 0)
					{
						head.AppendLine($"  {byKinds[a, b],6}  {Names[a]} + {Names[b]}");
					}
				}
			}

			head.AppendLine();
			head.AppendLine("Places by how many meetings share them:");
			Dictionary<int, int> sizes = new Dictionary<int, int>();
			foreach (List<int> place in ordered)
			{
				sizes[place.Count] = sizes.TryGetValue(place.Count, out int n) ? n + 1 : 1;
			}

			List<int> sizeKeys = new List<int>(sizes.Keys);
			sizeKeys.Sort((x, y) => y.CompareTo(x));
			foreach (int size in sizeKeys)
			{
				head.AppendLine($"  {sizes[size],6}  with {size}");
			}

			// What the railway's crossings of rivers are built as: the ones with nothing, and the culverts taller than designed
			int nothing = 0, tall = 0;
			float tallest = 0;
			foreach (Site site in sites)
			{
				if (site.kind != Kind.RailOverRiver)
				{
					continue;
				}

				if (site.note.StartsWith("nothing"))
				{
					nothing++;
				}

				if (site.note.StartsWith("culvert"))
				{
					float over = float.Parse(site.note.Substring(site.note.IndexOf("track ", System.StringComparison.Ordinal) + 6).Split(' ')[0], CultureInfo.InvariantCulture);
					tallest = Mathf.Max(tallest, over);
					if (over > 6)
					{
						tall++;
					}
				}
			}

			head.AppendLine();
			head.AppendLine(string.Format(CultureInfo.InvariantCulture, "Railway over river: {0} with nothing built (the track neither clear of the stream nor under it), {1} culverts over 6 m tall (the tallest {2:F1} m; designed for 3.5)", nothing, tall, tallest));
			summary = head.ToString();

			StringBuilder all = new StringBuilder(summary);
			all.AppendLine();
			all.AppendLine("Every place, the most crowded first (type the cell's number into F7 to go there):");
			foreach (List<int> place in ordered)
			{
				all.AppendLine();
				all.AppendLine($"Cell {sites[place[0]].cell}: {place.Count} meetings");
				foreach (int i in place)
				{
					Site site = sites[i];
					float apart = (site.At - sites[place[0]].At).magnitude;
					all.AppendLine(string.Format(CultureInfo.InvariantCulture, "    {0} (cell {1}, {2:F0} m from the first, its ground {3:F0} m long and {4:F0} m wide){5}", Names[(int)site.kind], site.cell, apart,
						(site.ground.b - site.ground.a).magnitude + 2 * site.ground.radius, 2 * site.ground.radius, string.IsNullOrEmpty(site.note) ? "" : ": " + site.note));
				}
			}

			all.AppendLine();
			all.AppendLine("Railway crossings of rivers with nothing built:");
			foreach (Site site in sites)
			{
				if (site.kind == Kind.RailOverRiver && site.note.StartsWith("nothing"))
				{
					all.AppendLine($"    cell {site.cell}: {site.note}");
				}
			}

			return all.ToString();
		}

		/// Where two segments cross, as shares along each
		private static bool Meet(Vector2 a0, Vector2 a1, Vector2 b0, Vector2 b1, out float s, out float u)
		{
			Vector2 d = a1 - a0, e = b1 - b0;
			float cross = d.x * e.y - d.y * e.x;
			s = u = 0;
			if (Mathf.Abs(cross) < 1e-9f)
			{
				return false;
			}

			Vector2 w = b0 - a0;
			s = (w.x * e.y - w.y * e.x) / cross;
			u = (w.x * d.y - w.y * d.x) / cross;
			return s >= 0 && s <= 1 && u >= 0 && u <= 1;
		}
	}
}
