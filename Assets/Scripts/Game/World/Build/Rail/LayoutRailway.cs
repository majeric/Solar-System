using System.Collections.Generic;
using Layout;
using UnityEngine;

namespace World
{
	/// The train's lines, read from the world layout's bakes: the corridors (RailAlignment's curves and turnouts, the
	/// track's heights), the ground edits (which points are in a bore, which on a viaduct) and the stations of the routes.
	/// The layout's railway is stretches between meetings; a line is stretches joined end to end through meetings, always
	/// out of a meeting on the far side of its one direction, so a train can run it without reversing, and at each turnout
	/// it takes one set road. The first line runs through Central Station and leaves it on a turnout, so a ride from there
	/// goes through the switch and round the leg (Majeric, 2026-10-30: "trains can't make those kinds of turns")
	public static class LayoutRailway
	{
		private const string Folder = "Assets/Generated/Layout";

		/// A stretch steeper than this is one of the routes' rack lines: a train doesn't run on it, so no line takes it
		private const float RackGrade = 0.12f;

		/// A station stands this near its meeting (m): stations are nodes, moved a little off rivers
		private const float StationReach = 60;

		/// Past a turnout's frog a leg stands at least this far off the line it left (m)
		private const float LegClear = 1;

		/// Half the train's length and a little (m): how far inside a line's end it stands at a terminus, its nose at the
		/// end of the rails
		public const float TrainReach = 34;

		/// One way out of a meeting along a stretch
		private sealed class End
		{
			public int Corridor;
			public bool Last;
			public Vector3 Tangent;
			public Meeting Meeting;
		}

		private sealed class Meeting
		{
			public Vector3 At;
			public readonly List<End> Ends = new List<End>();
			public string Station;
		}

		/// What a walk over the network needs to know
		private sealed class Network
		{
			public WorldCorridors Corridors;
			public WorldGroundEdits Edits;
			public List<Meeting> Meetings;
			public Dictionary<End, Meeting> Far;
			public HashSet<int> Taken;

			public End Other(End end) => Far[end].Ends.Find(e => e.Corridor == end.Corridor && e.Last != end.Last);
			public float Length(End end) => Corridors.Corridors[end.Corridor].points.Length * Corridors.Settings.Spacing;
		}

		/// The lines, each stretch in one of them; the first through Central Station. Null if the layout isn't baked
		public static List<RailLine> Read(string bodyName, out string report)
		{
			string corridorPath = $"{Folder}/{bodyName} Corridors.bytes";
			if (!System.IO.File.Exists(corridorPath))
			{
				report = "No layout corridors for " + bodyName;
				return null;
			}

			WorldCorridors corridors = WorldCorridors.FromBytes(System.IO.File.ReadAllBytes(corridorPath));
			WorldRoutes routes = WorldRoutes.FromBytes(System.IO.File.ReadAllBytes($"{Folder}/{bodyName} Routes.bytes"));
			WorldCells cells = WorldCells.FromBytes(System.IO.File.ReadAllBytes($"{Folder}/{bodyName} Cells.bytes"));
			WorldSettlements settlements = WorldSettlements.FromBytes(System.IO.File.ReadAllBytes($"{Folder}/{bodyName} Settlements.bytes"));
			Network network = new Network
			{
				Corridors = corridors, Edits = WorldGroundEdits.FromBytes(System.IO.File.ReadAllBytes($"{Folder}/{bodyName} Ground Edits.bytes")),
				Meetings = Meetings(corridors), Far = new Dictionary<End, Meeting>(), Taken = new HashSet<int>(),
			};
			foreach (Meeting meeting in network.Meetings)
			{
				foreach (End end in meeting.Ends)
				{
					network.Far[end] = network.Meetings.Find(m => m.Ends.Exists(e => e.Corridor == end.Corridor && e.Last != end.Last));
				}
			}

			Meeting central = MarkStations(network, routes, cells, settlements);
			for (int k = 0; k < corridors.Corridors.Length; k++)
			{
				if (WorldCorridors.IsRailway(corridors.Corridors[k].kind) && corridors.Corridors[k].grade > RackGrade)
				{
					network.Taken.Add(k);
				}
			}

			int racks = network.Taken.Count;
			List<RailLine> lines = new List<RailLine>();
			if (central != null)
			{
				lines.Add(FirstLine(network, central));
			}

			// The rest of the network, longest stretch first
			while (true)
			{
				End longest = null;
				foreach (Meeting meeting in network.Meetings)
				{
					foreach (End end in meeting.Ends)
					{
						if (!end.Last && !network.Taken.Contains(end.Corridor) && (longest == null || network.Length(end) > network.Length(longest)))
						{
							longest = end;
						}
					}
				}

				if (longest == null)
				{
					break;
				}

				network.Taken.Add(longest.Corridor);
				List<End> ahead = Walk(network, longest);
				Claim(network, ahead);
				List<End> behind = Walk(network, network.Other(longest));
				Claim(network, behind);
				List<End> way = new List<End>();
				AddBackwards(network, way, behind);
				way.Add(longest);
				way.AddRange(ahead);
				lines.Add(Line($"Line {lines.Count + 1}", way, network));
			}

			int stops = 0;
			float total = 0;
			foreach (RailLine line in lines)
			{
				stops += line.Stops.Count;
				total += line.Length;
			}

			report = $"Railways: {lines.Count} lines from the layout, {total / 1000:F1} km, {stops} stops; {racks} rack stretches left out";
			return lines;
		}

		/// Names each station's meeting; Central Station's meeting, if there is one
		private static Meeting MarkStations(Network network, WorldRoutes routes, WorldCells cells, WorldSettlements settlements)
		{
			Meeting central = null;
			for (int s = 0; s < settlements.Places.Length; s++)
			{
				if (routes.Stations[s] < 0)
				{
					continue;
				}

				Vector3 seed = cells.Seeds[routes.Stations[s]];
				Meeting nearest = null;
				float best = StationReach;
				foreach (Meeting meeting in network.Meetings)
				{
					float d = Vector3.Distance(meeting.At, seed);
					if (d < best)
					{
						best = d;
						nearest = meeting;
					}
				}

				if (nearest == null)
				{
					continue;
				}

				bool capital = settlements.Places[s].kind == Layout.SettlementKind.Capital;
				nearest.Station = capital ? "Central Station" : $"{settlements.Places[s].kind} {s + 1} Station";
				central = capital ? nearest : central;
			}

			return central;
		}

		private static void Claim(Network network, List<End> way)
		{
			foreach (End end in way)
			{
				network.Taken.Add(end.Corridor);
			}
		}

		/// A walk the other way round: the last stretch first, each run from its far end
		private static void AddBackwards(Network network, List<End> way, List<End> walk)
		{
			for (int i = walk.Count - 1; i >= 0; i--)
			{
				way.Add(network.Other(walk[i]));
			}
		}

		/// The ends of every railway gathered by the place they meet, each with its direction away from the meeting
		private static List<Meeting> Meetings(WorldCorridors corridors)
		{
			List<Meeting> meetings = new List<Meeting>();
			void Add(int k, bool last)
			{
				Vector3[] p = corridors.Corridors[k].points;
				Vector3 at = last ? p[p.Length - 1] : p[0];
				Meeting meeting = meetings.Find(m => (m.At - at).sqrMagnitude < 1);
				if (meeting == null)
				{
					meeting = new Meeting { At = at };
					meetings.Add(meeting);
				}

				Vector3 next = last ? p[p.Length - 2] : p[1];
				meeting.Ends.Add(new End { Corridor = k, Last = last, Meeting = meeting, Tangent = Vector3.ProjectOnPlane(next - at, at.normalized).normalized });
			}

			for (int k = 0; k < corridors.Corridors.Length; k++)
			{
				if (WorldCorridors.IsRailway(corridors.Corridors[k].kind))
				{
					Add(k, false);
					Add(k, true);
				}
			}

			return meetings;
		}

		/// The longest way on past the far end of a stretch left by `end`, never twice along a stretch: the ends it leaves
		/// each meeting by
		private static List<End> Walk(Network network, End end)
		{
			End arrived = network.Other(end);
			List<End> best = new List<End>();
			float bestLength = -1;
			foreach (End leave in arrived.Meeting.Ends)
			{
				if (leave == arrived || network.Taken.Contains(leave.Corridor) || Vector3.Dot(arrived.Tangent, leave.Tangent) > -0.9f)
				{
					continue;
				}

				network.Taken.Add(leave.Corridor);
				List<End> on = Walk(network, leave);
				network.Taken.Remove(leave.Corridor);
				on.Insert(0, leave);
				float length = 0;
				foreach (End stretch in on)
				{
					length += network.Length(stretch);
				}

				if (length > bestLength)
				{
					bestLength = length;
					best = on;
				}
			}

			return best;
		}

		/// Through Central Station: on its side with most lines, the one that leaves by a turnout, as far as it goes; on the
		/// other, the longest way out
		private static RailLine FirstLine(Network network, Meeting central)
		{
			List<End> open = central.Ends.FindAll(e => !network.Taken.Contains(e.Corridor));
			End reference = open[0];
			List<End> one = open.FindAll(e => Vector3.Dot(e.Tangent, reference.Tangent) > 0);
			List<End> two = open.FindAll(e => Vector3.Dot(e.Tangent, reference.Tangent) <= 0);
			if (two.Count > one.Count)
			{
				(one, two) = (two, one);
			}

			End leg = one.Find(e => Leaves(e, network.Corridors)) ?? one[0];
			network.Taken.Add(leg.Corridor);
			List<End> ahead = Walk(network, leg);
			Claim(network, ahead);
			List<End> way = new List<End>();
			End far = null;
			float longest = -1;
			foreach (End end in two)
			{
				network.Taken.Add(end.Corridor);
				float length = network.Length(end);
				foreach (End stretch in Walk(network, end))
				{
					length += network.Length(stretch);
				}

				network.Taken.Remove(end.Corridor);
				if (length > longest)
				{
					longest = length;
					far = end;
				}
			}

			if (far != null)
			{
				network.Taken.Add(far.Corridor);
				List<End> behind = Walk(network, far);
				Claim(network, behind);
				AddBackwards(network, way, behind);
				way.Add(network.Other(far));
			}

			way.Add(leg);
			way.AddRange(ahead);
			return Line("Line 1 through Central Station", way, network);
		}

		/// Whether a stretch leaves its meeting at a turnout, rather than running through: past a turnout's frog near the
		/// meeting, it stands off to the turnout's side
		private static bool Leaves(End end, WorldCorridors corridors)
		{
			Vector3[] p = corridors.Corridors[end.Corridor].points;
			float spacing = corridors.Settings.Spacing, frog = 2 * corridors.Settings.TurnoutLength;
			foreach (Node node in corridors.Nodes)
			{
				float d = Vector3.Distance(node.centre, end.Meeting.At);
				if (node.kind != NodeKind.Turnout || d > 400 || Vector3.Dot(node.centre - end.Meeting.At, end.Tangent) < 0)
				{
					continue;
				}

				int step = Mathf.Min(p.Length - 1, Mathf.CeilToInt((d + frog) / spacing));
				Vector3 beyond = end.Last ? p[p.Length - 1 - step] : p[step];
				float lateral = Vector3.Dot(beyond - node.centre, Vector3.Cross(node.centre.normalized, node.along));
				if (lateral * node.side > LegClear)
				{
					return true;
				}
			}

			return false;
		}

		/// A line along stretches, each left by the given end, resampled every RailLine.Spacing metres, with the stops at
		/// the stations it passes
		private static RailLine Line(string name, List<End> way, Network network)
		{
			List<Vector3> up = new List<Vector3>();
			List<float> levels = new List<float>();
			List<char> kinds = new List<char>();
			List<(string Name, float S)> stations = new List<(string, float)>();
			float along = 0, carried = 0;
			if (way[0].Meeting.Station != null)
			{
				stations.Add((way[0].Meeting.Station, 0));
			}

			foreach (End end in way)
			{
				Corridor corridor = network.Corridors.Corridors[end.Corridor];
				LineEdit edit = network.Edits.Lines[end.Corridor];
				int n = corridor.points.Length;
				for (int k = 0; k + 1 < n; k++)
				{
					int i = end.Last ? n - 1 - k : k, j = end.Last ? i - 1 : i + 1;
					// Measured along the rails themselves, 200 m up and climbing: a train's cars are in real metres
					Vector3 a = corridor.points[i].normalized, b = corridor.points[j].normalized;
					float sphere = corridor.points[i].magnitude;
					float step = Vector3.Distance(a * (sphere + corridor.track[i]), b * (sphere + corridor.track[j]));
					bool bored = edit.bore != null && edit.bore[i] && edit.bore[j];
					bool raised = float.IsNaN(edit.height[i]) && float.IsNaN(edit.height[j]);
					while (carried <= step)
					{
						float t = carried / step;
						up.Add(Vector3.Slerp(a, b, t).normalized);
						levels.Add(Mathf.Lerp(corridor.track[i], corridor.track[j], t));
						kinds.Add(bored ? 'T' : raised ? 'B' : 'S');
						carried += RailLine.Spacing;
					}

					carried -= step;
					along += step;
				}

				if (network.Far[end].Station != null)
				{
					stations.Add((network.Far[end].Station, along));
				}
			}

			RailLine line = new RailLine { Name = name, Level = levels.ToArray(), Kind = kinds.ToArray(), Ground = new float[levels.Count] };
			line.Up.AddRange(up);
			foreach ((string station, float s) in stations)
			{
				// A terminus's train stands inside the line's end, its whole length on the rails
				float at = Mathf.Clamp(s, TrainReach, line.Length - TrainReach);
				int sample = Mathf.RoundToInt(at / RailLine.Spacing);
				line.Stops.Add(new RailStop { Name = station, Sample = sample, S = sample * RailLine.Spacing, Forecourt = Vector3.zero });
			}

			line.Stops.Sort((x, y) => x.Sample.CompareTo(y.Sample));
			return line;
		}
	}
}
