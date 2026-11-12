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
		private static string Folder => GameAssets.Data("Assets/Generated/Layout");

		/// A stretch steeper than this is one no train climbs, so no line takes it: a rack's limit (RailAlignment.MostRackGrade).
		/// At 12% the rack stretches were left out, and three stations reached only by one had no platform and no train, the
		/// track stopping dead on a hillside (Majeric, 2026-11-02: "if we end a train track, it should end at a station")
		private const float RackGrade = 0.45f;

		/// A station stands this near its meeting (m): stations are nodes, moved a little off rivers
		private const float StationReach = 60;

		/// Past a turnout's frog a leg stands at least this far off the line it left (m)
		private const float LegClear = 1;

		/// Half the train's length and a little (m): how far inside a line's end it stands at a terminus, its nose at the
		/// end of the rails
		public const float TrainReach = 34;

		/// How far inside a line's end a terminus's station stands (m): half its plinth (RailGraphs' PlinthHalf), so the
		/// plinth ends at the buffer and its platform 8 m short of it, nothing overrunning the rails' end
		public const float TerminusReach = 46;

		/// A train this near a meeting (m) is at it, for choosing the way on: a terminus's train stands TrainReach inside the
		/// line's last sample, and that is up to a sample short of the meeting
		private const float MeetingReach = TerminusReach + 2 * RailLine.Spacing;

		/// What reversing at a station counts for against a longer way round (m)
		private const float ReverseCost = 500;

		/// Past a station a platform's stop is looked for this far either way along a journey (samples)
		private const int PlatformSearch = 16;

		/// How far out from a meeting the ways through it are told left from right (m)
		private const float AsideReach = 60;

		/// One way out of a meeting along a stretch
		public sealed class End
		{
			public int Corridor;
			public bool Last;
			public Vector3 Tangent;
			public Meeting Meeting;
		}

		public sealed class Meeting
		{
			public Vector3 At;
			public readonly List<End> Ends = new List<End>();
			public string Station;
		}

		/// A station a train can run to from where it stands: the shortest way there, which may change lines at meetings
		public sealed class Destination
		{
			public string Name;
			/// How far by rail (m)
			public float Distance;
			/// Where the search reached it, and the first station on the way where the train stops to reverse (itself if none)
			internal Step Reached, Stop;

			/// Whether the train reverses at a station on the way
			public bool Reverses => Stop != Reached;
		}

		/// One stretch of a search over the network: left by Left, arriving at Meeting by Arrived, with Back behind the train
		/// there. The first step is where the train starts, with no stretch. Turned: it reversed at the meeting before
		internal sealed class Step
		{
			public End Left, Arrived;
			public Meeting Meeting;
			public Vector3 Back;
			public float Distance;
			public Step Before;
			public bool Turned;
		}

		/// What a walk over the network needs to know
		public sealed class Network
		{
			public WorldCorridors Corridors;
			public WorldGroundEdits Edits;
			public List<Meeting> Meetings;
			public Dictionary<End, Meeting> Far;
			public HashSet<int> Taken;
			/// The rack stretches, which no train runs on
			public HashSet<int> Racks;
			/// Where each station's platform stands (the line's up there), by name: a station built by a line ending at it stands
			/// a train's length inside that line, not at the meeting
			public readonly Dictionary<string, Vector3> Platforms = new Dictionary<string, Vector3>();

			public End Other(End end) => Far[end].Ends.Find(e => e.Corridor == end.Corridor && e.Last != end.Last);
			public float Length(End end) => Corridors.Corridors[end.Corridor].points.Length * Corridors.Settings.Spacing;

			/// The ways out of a meeting by a train that has `back` behind it: on the far side of that direction, as the lines
			/// themselves are walked (Walk), so it runs through without reversing
			private List<End> Ways(Meeting meeting, Vector3 back)
			{
				return meeting.Ends.FindAll(leave => !Racks.Contains(leave.Corridor) && Vector3.Dot(back, leave.Tangent) <= -0.9f);
			}

			/// The ways a train running `direction` along a line can take through the meeting at its stretch start `k`
			/// (WayStart[k]; 1..n ahead, 0..n-1 back), left to right as it sees them, with how far each lies to its left
			/// AsideReach out (m), and the one the line takes (null where the line ends): for choosing at a junction
			public List<End> Choices(RailLine line, int k, int direction, out End taken, out float[] aside)
			{
				End arrived = direction > 0 ? Other(line.Way[k - 1]) : line.Way[k];
				taken = direction > 0 ? k < line.Way.Count ? line.Way[k] : null : k > 0 ? Other(line.Way[k - 1]) : null;
				Vector3 left = Vector3.Cross(-arrived.Tangent, arrived.Meeting.At.normalized);
				List<End> ways = Ways(arrived.Meeting, arrived.Tangent);
				ways.Sort((a, b) => Aside(b, left).CompareTo(Aside(a, left)));
				aside = new float[ways.Count];
				for (int i = 0; i < ways.Count; i++)
				{
					aside[i] = Aside(ways[i], left);
				}

				return ways;
			}

			/// How far a way lies to the left AsideReach out from its meeting
			private float Aside(End end, Vector3 left)
			{
				Vector3[] p = Corridors.Corridors[end.Corridor].points;
				int m = Mathf.Min(p.Length - 1, Mathf.RoundToInt(AsideReach / Corridors.Settings.Spacing));
				return Vector3.Dot(left, (end.Last ? p[p.Length - 1 - m] : p[m]) - end.Meeting.At);
			}

			/// The line run through a meeting by `chosen` instead of the way it took (`k` and `direction` as for Choices): the
			/// same stretches as far as the meeting, then on along the line `chosen` belongs to. Sampled in step with the line
			/// it replaces, so what stands on it stays put; `along` is where `s` is on the new line
			public RailLine Switched(RailLine line, int k, int direction, End chosen, List<RailLine> lines, float s, out float along)
			{
				List<End> on = Onward(chosen, lines, out string name);
				List<End> way = new List<End>();
				int here;
				if (direction > 0)
				{
					way.AddRange(line.Way.GetRange(0, k));
					here = k;
					way.AddRange(on);
				}
				else
				{
					for (int i = on.Count - 1; i >= 0; i--)
					{
						way.Add(Other(on[i]));
					}

					here = way.Count;
					way.AddRange(line.Way.GetRange(k, line.Way.Count - k));
				}

				// Its first sample put where the old line's fall at the meeting
				float first = Mathf.Repeat(Line(name, way, this).WayStart[here] - line.WayStart[k], RailLine.Spacing);
				RailLine switched = Line(name, way, this, first);
				along = switched.WayStart[here] + s - line.WayStart[k];
				return switched;
			}

			/// The stretches on from `end` along the line it belongs to, the way it leaves, with that line's name
			private List<End> Onward(End end, List<RailLine> lines, out string name)
			{
				foreach (RailLine line in lines)
				{
					int j = line.Way == null ? -1 : line.Way.FindIndex(e => e.Corridor == end.Corridor);
					if (j < 0)
					{
						continue;
					}

					name = line.Name;
					if (line.Way[j] == end)
					{
						return line.Way.GetRange(j, line.Way.Count - j);
					}

					List<End> back = new List<End>();
					for (int i = j; i >= 0; i--)
					{
						back.Add(Other(line.Way[i]));
					}

					return back;
				}

				name = "Branch";
				return new List<End> { end };
			}

			/// The name of the line a way out of a meeting runs on along
			public string LineOf(End end, List<RailLine> lines)
			{
				Onward(end, lines, out string name);
				return name;
			}

			/// Where a train's search starts: the meeting it stands at, else the next that way along its line, with which of the
			/// line's stretch starts that is
			private Step Start(RailLine line, float s, int direction, out int index)
			{
				int n = line.Way.Count;
				index = -1;
				float nearest = MeetingReach;
				for (int k = 0; k <= n; k++)
				{
					if (Mathf.Abs(line.WayStart[k] - s) < nearest)
					{
						nearest = Mathf.Abs(line.WayStart[k] - s);
						index = k;
					}
				}

				for (int k = 0; k <= n && index < 0; k++)
				{
					int i = direction > 0 ? k : n - k;
					if ((line.WayStart[i] - s) * direction > 0)
					{
						index = i;
					}
				}

				Meeting meeting = index < n ? line.Way[index].Meeting : Other(line.Way[n - 1]).Meeting;
				Vector3 along = index < n ? line.Way[index].Tangent : -Other(line.Way[n - 1]).Tangent;
				return new Step { Meeting = meeting, Back = -direction * along, Distance = Mathf.Abs(line.WayStart[index] - s) };
			}

			/// Every station a train can reach setting off that way along its line, nearest first, each by its shortest way: the
			/// lines are only names here, as the switches take it from one to another. Lines often join on the same side of a
			/// station, a train having to reverse there; it can, as a station's straight is one track for a train's length
			/// whichever way out (every pair of legs within 0.4 m over 68 m). `here` is the station it stands at
			public List<Destination> Destinations(RailLine line, float s, int direction, string here)
			{
				List<Destination> found = new List<Destination>();
				if (line.Way == null)
				{
					return found;
				}

				HashSet<string> named = new HashSet<string>();
				if (here != null)
				{
					named.Add(here);
				}

				HashSet<End> walked = new HashSet<End>();
				List<Step> frontier = new List<Step> { Start(line, s, direction, out int _) };
				while (frontier.Count > 0)
				{
					Step step = frontier[0];
					foreach (Step other in frontier)
					{
						if (other.Distance < step.Distance)
						{
							step = other;
						}
					}

					frontier.Remove(step);
					if (step.Before != null && !walked.Add(step.Arrived))
					{
						continue;
					}

					string station = step.Meeting.Station;
					if (station != null && named.Add(station))
					{
						found.Add(Found(station, step));
					}

					foreach (End leave in Ways(step.Meeting, step.Back))
					{
						frontier.Add(Next(step, leave, false));
					}

					if (station != null && step.Before != null)
					{
						// (back the way it came too: a junction facing the other way is reached by going past it to a station)
						foreach (End leave in Ways(step.Meeting, -step.Back))
						{
							frontier.Add(Next(step, leave, true));
						}
					}
				}

				return found;
			}

			private Step Next(Step from, End leave, bool turned)
			{
				End arrived = Other(leave);
				return new Step
				{
					Left = leave, Arrived = arrived, Meeting = arrived.Meeting, Back = arrived.Tangent, Before = from, Turned = turned,
					Distance = from.Distance + Length(leave) + (turned ? ReverseCost : 0),
				};
			}

			private static Destination Found(string name, Step reached)
			{
				Step stop = reached;
				for (Step step = reached; step.Before != null; step = step.Before)
				{
					if (step.Turned)
					{
						stop = step.Before;
					}
				}

				return new Destination { Name = name, Distance = reached.Distance, Reached = reached, Stop = stop };
			}

			/// A line for one run: the line the train is on as far as the meeting it was choosing at, then the way to the first
			/// stop and one stretch past it, so a train stops there with its nose on the rails. Built from the same stretches,
			/// so what the train stands on stays put. Run back along the line it is built the other way on, so a train keeps
			/// its front car ahead along the line; `along` is where the train stands on the new line
			public RailLine Journey(RailLine line, float s, int direction, Destination to, out float along, out RailStop stop)
			{
				Start(line, s, direction, out int index);
				List<End> route = new List<End>();
				for (Step step = to.Stop; step.Left != null; step = step.Before)
				{
					route.Insert(0, step.Left);
				}

				int toMeeting = route.Count;
				End past = null;
				foreach (End leave in Ways(to.Stop.Meeting, to.Stop.Back))
				{
					if (past == null || Length(leave) > Length(past))
					{
						past = leave;
					}
				}

				if (past != null)
				{
					route.Add(past);
				}

				List<End> way = new List<End>();
				int here = index;
				if (direction > 0)
				{
					way.AddRange(line.Way.GetRange(0, index));
					toMeeting += index;
					way.AddRange(route);
				}
				else
				{
					for (int i = route.Count - 1; i >= 0; i--)
					{
						way.Add(Other(route[i]));
					}

					here = way.Count;
					toMeeting = past != null ? 1 : 0;
					way.AddRange(line.Way.GetRange(index, line.Way.Count - index));
				}

				RailLine journey = Line($"To {to.Name}", way, this);
				along = journey.WayStart[here] + s - line.WayStart[index];
				foreach (RailStop platform in journey.Stops)
				{
					ToPlatform(journey, platform);
				}

				float target = journey.WayStart[toMeeting];
				stop = null;
				foreach (RailStop candidate in journey.Stops)
				{
					if (candidate.Name == to.Stop.Meeting.Station && (stop == null || Mathf.Abs(candidate.S - target) < Mathf.Abs(stop.S - target)))
					{
						stop = candidate;
					}
				}

				return journey;
			}

			/// Moves a stop on a journey to the sample nearest its platform
			private void ToPlatform(RailLine line, RailStop stop)
			{
				if (!Platforms.TryGetValue(stop.Name, out Vector3 up))
				{
					return;
				}

				int best = stop.Sample;
				float nearest = float.MaxValue;
				for (int i = Mathf.Max(0, stop.Sample - PlatformSearch); i <= Mathf.Min(line.Count - 1, stop.Sample + PlatformSearch); i++)
				{
					float d = (line.Up[i] - up).sqrMagnitude;
					if (d < nearest)
					{
						nearest = d;
						best = i;
					}
				}

				stop.S = Mathf.Clamp(best * RailLine.Spacing, TerminusReach, line.Length - TerminusReach);
				stop.Sample = Mathf.RoundToInt(stop.S / RailLine.Spacing);
				stop.S = stop.Sample * RailLine.Spacing;
			}
		}

		/// The lines, each stretch in one of them; the first through Central Station. Null if the layout isn't baked
		public static List<RailLine> Read(string bodyName, out string report, out Network network)
		{
			network = null;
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
			network = new Network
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

			network.Racks = new HashSet<int>(network.Taken);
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
		/// the stations it passes. Its first sample is `first` metres along the first stretch (a line switched from another
		/// keeps that one's samples), where it starts
		private static RailLine Line(string name, List<End> way, Network network, float first = 0)
		{
			List<Vector3> up = new List<Vector3>();
			List<float> levels = new List<float>();
			List<char> kinds = new List<char>();
			List<(string Name, float S)> stations = new List<(string, float)>();
			float along = 0, carried = first;
			float[] starts = new float[way.Count + 1];
			int stretch = 0;
			if (way[0].Meeting.Station != null)
			{
				stations.Add((way[0].Meeting.Station, 0));
			}

			foreach (End end in way)
			{
				starts[stretch++] = along;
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

			starts[stretch] = along;
			for (int k = 0; k < starts.Length; k++)
			{
				starts[k] -= first;
			}

			RailLine line = new RailLine { Name = name, Level = levels.ToArray(), Kind = kinds.ToArray(), Ground = new float[levels.Count], Way = way, WayStart = starts };
			line.Up.AddRange(up);
			foreach ((string station, float s) in stations)
			{
				// A terminus's station stands inside the line's end, its whole plinth on the rails, its train in it
				float at = Mathf.Clamp(s - first, TerminusReach, line.Length - TerminusReach);
				int sample = Mathf.RoundToInt(at / RailLine.Spacing);
				line.Stops.Add(new RailStop { Name = station, Sample = sample, S = sample * RailLine.Spacing, Forecourt = Vector3.zero });
			}

			line.Stops.Sort((x, y) => x.Sample.CompareTo(y.Sample));
			return line;
		}
	}
}
