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
		}

		private static readonly string[] Names =
		{
			"railway over river", "turnout", "tunnel portal", "lane crossing", "town way over railway", "town way over river", "join tile", "railway junction", "confluence",
		};

		private struct Site
		{
			public Kind kind;
			public int cell;
			public Vector3 at;
			public float reach;
			public string note;
		}

		/// The ground a railway's crossing of a river takes each way along the line (m): a culvert's headwalls and wings
		private const float RailRiverReach = 15;

		/// A turnout's ground runs from its toe to where its two lines stand this far apart (m): room for a structure each
		private const float TurnoutClear = 12;

		/// Sites of a kind this close are the same one seen from two cells (m)
		private const float Same = 1;

		private const float Grid = 120;

		public const string Output = "Temp/meetings-report.txt";

		[MenuItem("Heliopause/World/Count Stacked Meetings")]
		private static void Menu()
		{
			Debug.Log(Write(EditorPrefs.GetString("Layout.Body", "Humble Abode")));
			EditorUtility.RevealInFinder(Output);
		}

		/// Writes the whole report to Temp/meetings-report.txt and gives back its summary
		public static string Write(string body)
		{
			List<Site> sites = new List<Site>();
			int cells;
			using (CellPack.Reader reader = new CellPack.Reader(CellPackBaker.PathFor(body), LayoutSurfaces.For(body)))
			{
				cells = reader.Count;
				for (int c = 0; c < cells; c++)
				{
					Gather(reader.Read(c), sites);
				}
			}

			sites = Distinct(sites);
			List<(int a, int b)> pairs = Stacks(sites);
			string text = Describe(body, cells, sites, pairs, out string summary);
			File.WriteAllText(Output, text);
			return summary;
		}

		private static void Gather(CellPlan plan, List<Site> sites)
		{
			float radius = plan.seed.magnitude;

			void Add(Kind kind, Vector2 local, float reach, string note = null)
			{
				sites.Add(new Site { kind = kind, cell = plan.cell, at = plan.ToWorld(local), reach = reach, note = note });
			}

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
							Add(Kind.RailOverRiver, at, RailRiverReach, string.Format(CultureInfo.InvariantCulture, "{0}, track {1:F1} m over the bed", what, over));
						}
					}
				}
			}

			foreach (CellTurnout turnout in plan.turnouts)
			{
				float length = Mathf.Sqrt(2 * Mathf.Max(turnout.radius, 50) * TurnoutClear);
				Add(Kind.Turnout, turnout.centre + turnout.along.normalized * (length / 2), length / 2, string.Format(CultureInfo.InvariantCulture, "{0:F0} m long", length));
			}

			foreach (CellPortal portal in plan.portals)
			{
				if (portal.own)
				{
					Add(Kind.Portal, portal.centre, portal.radius);
				}
			}

			foreach (CellCrossing crossing in plan.crossings)
			{
				Add(Kind.LaneCrossing, crossing.centre, crossing.span / 2, crossing.kind.ToString());
			}

			foreach (CellPath path in plan.paths)
			{
				foreach (WayCrossings.Meeting meeting in WayCrossings.Along(plan, path.a, path.b))
				{
					if (WorldStreets.Inside(plan.corners, meeting.centre))
					{
						Add(meeting.river ? Kind.WayOverRiver : Kind.WayOverRail, meeting.centre, meeting.span / 2, path.kind + (meeting.structure ? ", under a deck or over a bore" : ""));
					}
				}
			}

			foreach (CellTile tile in plan.tiles)
			{
				if (tile.own)
				{
					sites.Add(new Site { kind = Kind.JoinTile, cell = plan.cell, at = tile.at.normalized * radius, reach = tile.clear, note = "kind " + tile.kind });
				}
			}

			foreach (CellSpot spot in plan.spots)
			{
				if ((spot.kind == ClaimKind.Junction || spot.kind == ClaimKind.Confluence) && WorldStreets.Inside(plan.corners, spot.centre))
				{
					Add(spot.kind == ClaimKind.Junction ? Kind.Junction : Kind.Confluence, spot.centre, spot.radius);
				}
			}
		}

		/// Two meetings that are one thing by design, so their sharing ground is no stack: a turnout stands in its junction,
		/// and a join tile is what a way's crossing is built as
		private static bool Benign(Kind a, Kind b)
		{
			if (a > b)
			{
				(a, b) = (b, a);
			}

			bool crossing = a == Kind.LaneCrossing || a == Kind.WayOverRail || a == Kind.WayOverRiver;
			return a == Kind.Turnout && b == Kind.Junction || crossing && b == Kind.JoinTile;
		}

		private static Vector3Int Key(Vector3 at) => new Vector3Int(Mathf.FloorToInt(at.x / Grid), Mathf.FloorToInt(at.y / Grid), Mathf.FloorToInt(at.z / Grid));

		private static Dictionary<Vector3Int, List<int>> Buckets(List<Site> sites)
		{
			Dictionary<Vector3Int, List<int>> buckets = new Dictionary<Vector3Int, List<int>>();
			for (int i = 0; i < sites.Count; i++)
			{
				Vector3Int key = Key(sites[i].at);
				if (!buckets.TryGetValue(key, out List<int> list))
				{
					buckets[key] = list = new List<int>();
				}

				list.Add(i);
			}

			return buckets;
		}

		private static IEnumerable<int> Near(Dictionary<Vector3Int, List<int>> buckets, Vector3 at)
		{
			Vector3Int key = Key(at);
			for (int x = -1; x <= 1; x++)
			{
				for (int y = -1; y <= 1; y++)
				{
					for (int z = -1; z <= 1; z++)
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
				foreach (int j in Near(buckets, sites[i].at))
				{
					if (j < i && sites[j].kind == sites[i].kind && (sites[j].at - sites[i].at).sqrMagnitude < Same * Same)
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
			for (int i = 0; i < sites.Count; i++)
			{
				foreach (int j in Near(buckets, sites[i].at))
				{
					if (j <= i || Benign(sites[i].kind, sites[j].kind))
					{
						continue;
					}

					float reach = Mathf.Min(sites[i].reach + sites[j].reach, Grid);
					if ((sites[i].at - sites[j].at).sqrMagnitude < reach * reach)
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
					float apart = (site.at - sites[place[0]].at).magnitude;
					all.AppendLine(string.Format(CultureInfo.InvariantCulture, "    {0} (cell {1}, {2:F0} m from the first, needs {3:F0} m){4}", Names[(int)site.kind], site.cell, apart, site.reach, string.IsNullOrEmpty(site.note) ? "" : ": " + site.note));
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
