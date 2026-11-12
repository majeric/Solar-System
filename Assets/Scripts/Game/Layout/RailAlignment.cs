using System.Collections.Generic;
using UnityEngine;

namespace Layout
{
	/// A railway's horizontal alignment, laid out the way a railway surveyor does (docs/world-plan.md, How trains split
	/// and merge): straights joined by circular curves no tighter than the line's radius, every line leaving a node along
	/// the node's one direction. Majeric, 2026-10-30: "The train track when it splits, it splits at right angles and
	/// obviously trains can't make those kinds of turns."
	///
	/// Smoothing can't give that: a stretch's ends were pinned, so the sharpest bend stayed at the node. Here each node
	/// picks its through line, the others leave it tangentially at a turnout, the nodes too close for their turnouts are
	/// merged into one ladder, and each stretch becomes tangent points and arcs. The heights are then fitted over the
	/// new line: on the ground it really crosses, level through each turnout, nowhere steeper than the line's grade, and
	/// rounded by vertical curves where the grade changes
	public static class RailAlignment
	{
		/// The curve is laid this much wider than the radius asked for, since the planet's own curvature adds to the
		/// circle measured through three points on it
		private const float RadiusMargin = 1.02f;

		/// A stretch this short takes its node's direction from its own chord, so it can be a straight (m)
		private const float ShortLink = 700;

		/// A through pair not both main lines counts as this much straighter to beat (degrees)
		private const float MainPreference = 25;

		/// A leg can't start with more turn than this: the routed path's first points are cut off instead (degrees)
		private const float MostFirstTurn = 125;

		/// Which turnouts, junctions and lines the alignment left, and what it couldn't do
		public class Result
		{
			public readonly List<Node> Turnouts = new List<Node>();

			/// The turnouts moved along their lines to clear a river, the furthest of them (m), and those that found no clear
			/// ground and stayed (TurnoutHold)
			public int TurnoutsMoved, TurnoutsStuck;
			public float FurthestMoved;
			public readonly List<Node> Junctions = new List<Node>();

			/// Stretches whose ends could only be joined by a loop much longer than the gap between them
			public int Looped;

			/// Stretches removed by merging nodes too close for their turnouts
			public int Merged;

			/// Each looped stretch, for reading
			public string Notes = "";

			/// Stretches lifted over a lake, how far at the most (m) and where, for reading
			public int Lifted;
			public float MostLifted;
			public Vector3 MostLiftedAt;

			/// Nodes raised for a lake by their lines, how far at the most (m) and where, for reading
			public int Raised;
			public float MostRaised;
			public Vector3 MostRaisedAt;

			/// Nodes whose lakes asked them to stand higher than a node may
			public int HeldDown;

			/// Nodes a climb past a rack's limit moved further from their ground than a node may, and the furthest (m) and where
			public int PastBand;
			public float MostPastBand;
			public Vector3 MostPastBandAt;

			/// Where each line crosses a river and how, as fitted; and those its grade could neither lift over nor sink under
			public readonly List<RiverCrossing> RiverCrossings = new List<RiverCrossing>();
			public int RiversUnresolved;
		}

		/// How a railway crosses a river (Majeric, 2026-11-04, choosing "A, else B"): over it where its grade lets it rise
		/// there, through a culvert in its bank for a stream or on a bridge for a river; else under it, the stream carried over
		/// the cutting in a trough (as at Roade Cutting, 1838); or deep under it, in a tunnel already
		public enum RiverCrossingKind : byte
		{
			Culvert,
			Bridge,
			Aqueduct,
			Under,
		}

		/// One railway's crossing of a river: where, the river's width and bed there, and how the line crosses as fitted
		public class RiverCrossing
		{
			public Vector3 At;
			public float Width, Bed;
			public RiverCrossingKind Kind;

			/// The line's point nearest the crossing; the points the floor holds, with the least height there; and the most
			/// the line may stand at to pass under a trough
			internal int Point;
			internal List<(int point, float floor)> Floors;
			internal float Ceiling;
		}

		/// The widest river that passes through a culvert, not under a bridge (m): wider than a real one (Network Rail counts
		/// a span from 1.8 m as a bridge), as the rivers here are drawn wide
		public const float WidestCulvert = 5;

		/// How far over a river's bed the track stands on a culvert: its opening (the water's 1.2 m and air over it), its roof
		/// and a metre of bank; and how far over the ground beside a river a bridge's track stands: the deck's depth and half
		/// a metre clear, so the banks pass under it untouched (m)
		/// (the culvert's 4.5 m, for a segmental stone arch, is Majeric's of 2026-11-11: "Lift the line, flatter arch"; it was
		/// 3.5 m, too low for any arch)
		private const float OverCulvert = 4.5f, OverBanks = 2;

		/// The least a line held by its ends may stand over a stream's bed to cross it on a low culvert, a pipe under a bank at
		/// the ground's own level (m): the water's 1.2 m and a little
		public const float LowCulvert = 1.8f;

		/// How far under a river's bed the track runs for a trough to carry the river over it: a train's height and the
		/// trough's floor (m)
		public const float UnderTrough = 6;

		/// How far either side of a river's water the floor holds a culvert's bank (its banks and a little), and a bridge's
		/// deck (the corridors' bridge approach) (m)
		private const float CulvertReach = 6, BridgeReach = 15;

		/// The blocks river segments are filed in to find the crossings (m)
		private const float CrossingBlock = 50;

		/// One end of a stretch at a node
		private class End
		{
			public Corridor Line;
			public bool Last;
			public bool Station;

			/// The direction the line goes off in at the distance it can start to turn, and its tangent at the node
			public Vector3 Heads;
			public Vector3 Tangent;

			/// Which way along the node's direction it leaves, and whether it may be turned round: a leg can leave either way
			public float Sign = 1;
			public bool Leg;

			/// Its place in the order its side's lines leave in, when Uncross has set one
			public int Rank;

			/// How far it runs straight along the node's direction before it may turn (m)
			public float Hold;

			/// How much further along the line its turnout was moved to clear a river (m), and whether it found no clear ground
			public float Slid;
			public bool Stuck;

			public float Length;

			public Vector3 Point => Last ? Line.points[Line.points.Length - 1] : Line.points[0];
		}

		private class Meeting
		{
			public Vector3 At;
			public readonly List<End> Ends = new List<End>();

			/// The junction and turnouts standing here, given the node's level once it's known
			public readonly List<Node> Marks = new List<Node>();

			/// The ground the rivers near this node hold, with the room a railway's crossing of one takes: what a turnout
			/// here asks before it is set (TurnoutHold). Null: nothing to ask
			public List<MeetingGround> Rivers;

			public Vector3 Along;
			public End First, Second;

			/// The line Uncross has run through on its side, if any
			public End Through;

			/// Kept when a short link's merged away: the link may have been the end that said so
			public bool Station;
		}

		/// Aligns every railway among the corridors in place: merged links are removed from the list
		public static Result Align(List<Corridor> corridors, CorridorSettings settings, System.Func<Vector3, bool> inSettlement, System.Func<Vector3, float> ground = null,
			System.Func<Vector3, float> lake = null, System.Func<Vector3, Vector3> meetingAt = null, System.Func<Vector3, float> bare = null, float boreFrom = float.PositiveInfinity,
			float channelDepth = 2)
		{
			Result result = new Result();
			List<Meeting> meetings = Meetings(corridors);
			result.Merged = MergeClose(corridors, meetings, settings);
			NoteRivers(corridors, meetings);
			foreach (Meeting meeting in meetings)
			{
				if (meetingAt != null && meeting.Station)
				{
					MoveTo(meeting, meetingAt(meeting.At));
				}
			}

			Dictionary<Corridor, (End start, End end, Meeting a, Meeting b)> stretches = new Dictionary<Corridor, (End, End, Meeting, Meeting)>();
			foreach (Meeting meeting in meetings)
			{
				PickDirection(meeting, settings, result, inSettlement);
				foreach (End e in meeting.Ends)
				{
					(End start, End end, Meeting a, Meeting b) known = stretches.TryGetValue(e.Line, out (End, End, Meeting, Meeting) had) ? had : default;
					stretches[e.Line] = e.Last ? (known.start, e, known.a, meeting) : (e, known.end, meeting, known.b);
				}
			}

			// A line that would have to loop round to reach the other end leaves the other way along its node instead
			foreach (KeyValuePair<Corridor, (End start, End end, Meeting a, Meeting b)> stretch in stretches)
			{
				Corridor line = stretch.Key;
				(End start, End end, Meeting a, Meeting b) = stretch.Value;
				float radius = Radius(line, settings);
				float was = LengthOf(line.points);
				double Length() => Total(Plan(line, start, end, radius, settings, out bool _));
				double best = Length();
				if (best <= Wandering * was)
				{
					continue;
				}
				// Judged over every line at both nodes, since turning one line round moves the turnouts of the others there
				double Around()
				{
					double around = 0;
					foreach (End e in a.Ends)
					{
						around += Total(Plan(e.Line, stretches[e.Line].start, stretches[e.Line].end, Radius(e.Line, settings), settings, out bool _));
					}
					foreach (End e in b.Ends)
					{
						around += Total(Plan(e.Line, stretches[e.Line].start, stretches[e.Line].end, Radius(e.Line, settings), settings, out bool _));
					}
					return around;
				}
				float keepStart = start.Sign, keepEnd = end.Sign;
				float bestStart = keepStart, bestEnd = keepEnd;
				best = Around();
				foreach (float s in new[] { keepStart, -keepStart })
				{
					foreach (float e in new[] { keepEnd, -keepEnd })
					{
						start.Sign = s;
						end.Sign = e;
						Share(a, settings);
						Share(b, settings);
						double length = Around();
						if (length < best)
						{
							best = length;
							bestStart = s;
							bestEnd = e;
						}
					}
				}
				start.Sign = bestStart;
				end.Sign = bestEnd;
				Share(a, settings);
				Share(b, settings);
			}

			foreach (Meeting meeting in meetings)
			{
				Uncross(meeting, stretches, settings);
			}

			foreach (KeyValuePair<Corridor, (End start, End end, Meeting a, Meeting b)> stretch in stretches)
			{
				Corridor line = stretch.Key;
				float was = LengthOf(line.points);
				float radius = Radius(line, settings);
				List<Piece> pieces = Plan(line, stretch.Value.start, stretch.Value.end, radius, settings, out bool joined);
				double length = Total(pieces);
				if (length > Wandering * was)
				{
					result.Looped++;
					result.Notes += $"\n{line.kind} {was:F0} m laid {length:F0} m{(joined ? ", joined by a loop" : "")}, between {stretch.Value.a.Ends.Count} lines at {stretch.Value.a.At} and {stretch.Value.b.Ends.Count} at {stretch.Value.b.At}";
				}
				Commit(line, pieces, settings);
			}
			foreach (Meeting meeting in meetings)
			{
				MarkTurnouts(meeting, settings, result);
			}
			LastTurnouts = $"{result.Turnouts.Count} turnouts: {result.TurnoutsMoved} moved along their lines to clear a river (the furthest {result.FurthestMoved:F0} m), {result.TurnoutsStuck} found no clear ground within {FurthestSlide:F0} m and stayed";
			foreach (Meeting meeting in meetings)
			{
				foreach (End e in meeting.Ends)
				{
					e.Line.startStation = e.Last ? e.Line.startStation : meeting.Station;
					e.Line.endStation = e.Last ? meeting.Station : e.Line.endStation;
					// Past its platform and the turnouts on its side; lines parting there go on until each portal has its own
					// cutting (WorldTunnels.OpenAtMeeting)
					float clear = 0;
					List<End> side = meeting.Ends.FindAll(o => o.Sign == e.Sign);
					foreach (End other in side)
					{
						clear = Mathf.Max(clear, side.Count > 1 ? WorldTunnels.OpenAtMeeting : other.Hold + 2 * settings.TurnoutLength);
						// (and past each turnout's own ground and the room a portal takes beyond it, wherever the turnout was
						// moved to: the heights are fitted to keep the line open that far, WorldTunnels.TurnoutRoom)
						if (TurnoutsAsk && side.Count > 1)
						{
							clear = Mathf.Max(clear, other.Hold + MeetingGround.TurnoutLength(Radius(other.Line, settings)) + WorldTunnels.PortalReach);
						}
					}
					e.Line.startClear = e.Last ? e.Line.startClear : clear;
					e.Line.endClear = e.Last ? clear : e.Line.endClear;
				}
			}
			FitHeights(corridors, meetings, settings, ground, lake, bare, boreFrom, channelDepth, result);
			return result;
		}

		/// How far from their node two lines are still parting (m), the least angle at which they truly cross (degrees), and
		/// how far out a crossing is looked for (m): a line swinging round to go the other way does so within its joins
		private const float PartingReach = 120, LeastCrossing = 8, CrossingReach = 3000;

		/// Which order lines part in decides whether they cross: a line that swings right round to go where it's going has to
		/// leave before the ones it would swing across, however little it seems to turn at first. Nothing lifts one line over
		/// another, so two viaducts ran through each other 318 m out of a station (Majeric, 2026-10-31). So a node whose lines
		/// cross tries the orders of the lines leaving on each side, and keeps the shortest that leaves none crossing; failing
		/// that, it turns the one line round that clears them
		private static void Uncross(Meeting meeting, Dictionary<Corridor, (End start, End end, Meeting a, Meeting b)> stretches, CorridorSettings settings)
		{
			if (!Crossed(meeting, stretches, settings))
			{
				return;
			}

			foreach (float sign in new[] { 1f, -1f })
			{
				List<End> best = null;
				double shortest = double.PositiveInfinity;
				foreach (List<End> order in Orders(meeting.Ends.FindAll(e => e.Sign == sign)))
				{
					Leave(meeting, order, settings);
					if (Crossed(meeting, stretches, settings))
					{
						continue;
					}

					double length = Laid(meeting, stretches, settings);
					if (length < shortest)
					{
						shortest = length;
						best = order;
					}
				}

				if (best != null)
				{
					Leave(meeting, best, settings);
					return;
				}
			}

			foreach (End e in meeting.Ends)
			{
				e.Rank = 0;
			}

			meeting.Through = null;

			// No order clears them: the one line that does by leaving the other way along the node
			End turned = null;
			double least = double.PositiveInfinity;
			foreach (End end in meeting.Ends)
			{
				end.Sign = -end.Sign;
				Share(meeting, settings);
				if (!Crossed(meeting, stretches, settings))
				{
					double length = Laid(meeting, stretches, settings);
					if (length < least)
					{
						least = length;
						turned = end;
					}
				}

				end.Sign = -end.Sign;
			}

			if (turned != null)
			{
				turned.Sign = -turned.Sign;
			}

			Share(meeting, settings);
		}

		/// How long all a node's lines would be, laid as they stand
		private static double Laid(Meeting meeting, Dictionary<Corridor, (End start, End end, Meeting a, Meeting b)> stretches, CorridorSettings settings)
		{
			double length = 0;
			foreach (End e in meeting.Ends)
			{
				length += Total(Plan(e.Line, stretches[e.Line].start, stretches[e.Line].end, Radius(e.Line, settings), settings, out bool _));
			}

			return length;
		}

		/// Every order of some lines
		private static List<List<End>> Orders(List<End> ends)
		{
			List<List<End>> orders = new List<List<End>>();
			if (ends.Count <= 1)
			{
				orders.Add(new List<End>(ends));
				return orders;
			}

			foreach (End first in ends)
			{
				List<End> rest = new List<End>(ends);
				rest.Remove(first);
				foreach (List<End> order in Orders(rest))
				{
					order.Insert(0, first);
					orders.Add(order);
				}
			}

			return orders;
		}

		/// Has lines leave a side of a node in this order, the last running through
		private static void Leave(Meeting meeting, List<End> order, CorridorSettings settings)
		{
			for (int i = 0; i < order.Count; i++)
			{
				order[i].Rank = i;
			}

			// (a side no line leaves by has no order to keep)
			meeting.Through = order.Count > 0 ? order[^1] : meeting.Through;
			Share(meeting, settings);
		}

		/// Whether any two of a node's lines, as they'd be laid now, cross past where they part
		private static bool Crossed(Meeting meeting, Dictionary<Corridor, (End start, End end, Meeting a, Meeting b)> stretches, CorridorSettings settings)
		{
			List<Vector3[]> lines = new List<Vector3[]>();
			foreach (End end in meeting.Ends)
			{
				lines.Add(LaidFrom(end, stretches[end.Line], settings));
			}

			for (int a = 0; a < lines.Count; a++)
			{
				for (int b = a + 1; b < lines.Count; b++)
				{
					if (Crosses(lines[a], lines[b], settings))
					{
						return true;
					}
				}
			}

			return false;
		}

		/// A stretch as it would be laid, from this end out as far as a crossing is looked for
		private static Vector3[] LaidFrom(End end, (End start, End end, Meeting a, Meeting b) stretch, CorridorSettings settings)
		{
			Corridor line = end.Line;
			Vector3[] points = Sampled(Plan(line, stretch.start, stretch.end, Radius(line, settings), settings, out bool _), line.points[0].magnitude, settings);
			int count = Mathf.Min(points.Length, Mathf.CeilToInt(CrossingReach / settings.Spacing));
			Vector3[] near = new Vector3[count];
			for (int i = 0; i < count; i++)
			{
				near[i] = end.Last ? points[points.Length - 1 - i] : points[i];
			}

			return near;
		}

		/// Whether two lines from one node cross, anywhere but where both are still parting, at more than the shallow angle of
		/// track they still share
		private static bool Crosses(Vector3[] a, Vector3[] b, CorridorSettings settings)
		{
			int parting = Mathf.CeilToInt(PartingReach / settings.Spacing);
			float near = 2 * settings.Spacing;
			for (int i = 0; i + 1 < a.Length; i++)
			{
				for (int j = 0; j + 1 < b.Length; j++)
				{
					if ((i >= parting || j >= parting) && (a[i] - b[j]).sqrMagnitude < near * near && WorldCorridors.Cross(a[i], a[i + 1], b[j], b[j + 1], out Vector3 _))
					{
						float angle = Vector3.Angle(a[i + 1] - a[i], b[j + 1] - b[j]);
						if (Mathf.Min(angle, 180 - angle) >= LeastCrossing)
						{
							return true;
						}
					}
				}
			}

			return false;
		}

		/// Lines stay level this many turnouts' lengths past their last: a turnout lies in one plane, and two lines parting
		/// at opposite grades would pull the ground between them apart while they are still a few metres from each other
		private const float LevelPast = 1.5f;

		/// A stretch laid longer than this many times its routed length has gone round in a loop
		private const float Wandering = 1.4f;

		private static double Total(List<Piece> pieces)
		{
			double length = 0;
			foreach (Piece piece in pieces)
			{
				length += piece.Length;
			}
			return length;
		}

		private static float Radius(Corridor line, CorridorSettings settings) => (line.kind == ClaimKind.MainLine ? settings.MainRadius : settings.BranchRadius) * RadiusMargin;

		private static float LengthOf(Vector3[] points)
		{
			float length = 0;
			for (int i = 1; i < points.Length; i++)
			{
				length += Vector3.Distance(points[i - 1], points[i]);
			}
			return length;
		}

		/// The ends of every railway gathered by the place they meet
		private static List<Meeting> Meetings(List<Corridor> corridors)
		{
			List<Meeting> meetings = new List<Meeting>();
			void Add(Corridor line, bool last)
			{
				End end = new End { Line = line, Last = last, Station = last ? line.endStation : line.startStation, Length = LengthOf(line.points) };
				Meeting meeting = meetings.Find(m => (m.At - end.Point).sqrMagnitude < 1);
				if (meeting == null)
				{
					meeting = new Meeting { At = end.Point };
					meetings.Add(meeting);
				}
				meeting.Ends.Add(end);
				meeting.Station |= end.Station;
			}
			foreach (Corridor line in corridors)
			{
				if (WorldCorridors.IsRailway(line.kind))
				{
					Add(line, false);
					Add(line, true);
				}
			}
			return meetings;
		}

		/// A node moved, with the ends of its lines
		private static void MoveTo(Meeting meeting, Vector3 at)
		{
			meeting.At = at;
			foreach (End end in meeting.Ends)
			{
				end.Line.points[end.Last ? end.Line.points.Length - 1 : 0] = at;
			}
		}

		/// Nodes joined by a link too short for two sets of turnouts become one node: its station if it has one, otherwise
		/// half way, and the link goes. What was two junctions a cell apart is then one ladder on one straight
		private static int MergeClose(List<Corridor> corridors, List<Meeting> meetings, CorridorSettings settings)
		{
			int merged = 0;
			for (bool again = true; again;)
			{
				again = false;
				foreach (Corridor line in corridors)
				{
					if (!WorldCorridors.IsRailway(line.kind) || LengthOf(line.points) >= settings.MergeBelow)
					{
						continue;
					}
					Meeting a = meetings.Find(m => m.Ends.Exists(e => e.Line == line && !e.Last));
					Meeting b = meetings.Find(m => m.Ends.Exists(e => e.Line == line && e.Last));
					if (a == b || a.Station && b.Station)
					{
						continue;
					}
					Vector3 at = a.Station ? a.At : b.Station ? b.At : (a.At + b.At).normalized * a.At.magnitude;
					a.Ends.RemoveAll(e => e.Line == line);
					b.Ends.RemoveAll(e => e.Line == line);
					a.Ends.AddRange(b.Ends);
					meetings.Remove(b);
					a.At = at;
					a.Station |= b.Station;
					float height = 0;
					foreach (End end in a.Ends)
					{
						height += end.Line.track[end.Last ? end.Line.track.Length - 1 : 0];
					}
					height /= Mathf.Max(1, a.Ends.Count);
					foreach (End end in a.Ends)
					{
						int k = end.Last ? end.Line.points.Length - 1 : 0;
						end.Line.points[k] = at;
						end.Line.track[k] = height;
					}
					corridors.Remove(line);
					merged++;
					again = true;
					break;
				}
			}
			return merged;
		}

		/// Where a line is a distance along from its end, in the plane touching the sphere at the node
		private static Vector3 HeadingFrom(End end, float distance, Vector3 at)
		{
			Vector3[] p = end.Line.points;
			int step = end.Last ? -1 : 1;
			float travelled = 0;
			int i = end.Last ? p.Length - 1 : 0;
			while (i + step >= 0 && i + step < p.Length && travelled < distance)
			{
				travelled += Vector3.Distance(p[i], p[i + step]);
				i += step;
			}
			return Vector3.ProjectOnPlane(p[i] - at, at.normalized).normalized;
		}

		/// The node's one direction, and which way each line leaves along it: the straightest pair runs through (a pair of
		/// main lines before a branch), the rest diverge at turnouts, the widest first so no leg crosses another. A station
		/// keeps a straight for its platform and its turnouts stand off in a throat beyond it
		private static void PickDirection(Meeting meeting, CorridorSettings settings, Result result, System.Func<Vector3, bool> inSettlement)
		{
			List<End> ends = meeting.Ends;
			Vector3 up = meeting.At.normalized;
			foreach (End end in ends)
			{
				float radius = Radius(end.Line, settings);
				end.Heads = HeadingFrom(end, end.Length < ShortLink ? end.Length : 2.5f * radius, meeting.At);
			}
			if (ends.Count == 1)
			{
				ends[0].Tangent = ends[0].Heads;
				ends[0].Hold = meeting.Station ? settings.StationStraight : 0;
				return;
			}

			End first = ends[0], second = ends[1];
			float best = float.PositiveInfinity;
			foreach (End a in ends)
			{
				foreach (End b in ends)
				{
					if (a == b || ends.IndexOf(a) > ends.IndexOf(b))
					{
						continue;
					}
					float score = Vector3.Angle(a.Heads, -b.Heads);
					if (a.Line.kind != ClaimKind.MainLine || b.Line.kind != ClaimKind.MainLine)
					{
						score += MainPreference;
					}
					if (a.Length < ShortLink || b.Length < ShortLink)
					{
						score -= MainPreference;
					}
					if (score < best)
					{
						best = score;
						first = a;
						second = b;
					}
				}
			}
			Vector3 along;
			if (first.Length < ShortLink && second.Length >= ShortLink)
			{
				along = first.Heads;
			}
			else if (second.Length < ShortLink && first.Length >= ShortLink)
			{
				along = -second.Heads;
			}
			else if (Vector3.Dot(first.Heads, second.Heads) > 0.25f)
			{
				// Both go off the same way: a dead-end node, a fork rather than a line running through
				along = (first.Heads + second.Heads).normalized;
			}
			else
			{
				along = (first.Heads - second.Heads).normalized;
			}
			along = Vector3.ProjectOnPlane(along, up).normalized;
			meeting.Along = along;
			meeting.First = first;
			meeting.Second = second;
			foreach (End end in ends)
			{
				end.Sign = Vector3.Dot(end.Heads, along) >= 0 ? 1 : -1;
			}
			Share(meeting, settings);
			if (ends.Count >= 3 && !inSettlement(meeting.At))
			{
				Node junction = new Node { kind = NodeKind.Junction, centre = meeting.At, radius = settings.JunctionRadius, first = -1, second = -1, along = along };
				meeting.Marks.Add(junction);
				result.Junctions.Add(junction);
			}
		}

		/// Each end's direction and straight from the side it leaves on. On each side the through line runs on past every
		/// turnout; the legs leave it one after another, the widest first, so none crosses another
		private static void Share(Meeting meeting, CorridorSettings settings)
		{
			if (meeting.Ends.Count == 1)
			{
				return;
			}
			float baseHold = meeting.Station ? settings.StationStraight : 0;
			foreach (float sign in new[] { 1f, -1f })
			{
				Vector3 way = sign * meeting.Along;
				// The pair's own goes through on its side, or the first there; the rest are legs
				foreach (End end in meeting.Ends.FindAll(e => e.Sign == sign))
				{
					end.Leg = true;
				}
				End onward = meeting.Through != null && meeting.Through.Sign == sign ? meeting.Through : meeting.First.Sign == sign ? meeting.First : meeting.Second.Sign == sign ? meeting.Second : meeting.Ends.Find(e => e.Sign == sign);
				if (onward != null)
				{
					onward.Leg = false;
				}
				List<End> legs = meeting.Ends.FindAll(e => e.Leg && e.Sign == sign);
				legs.Sort((x, y) => x.Rank != y.Rank ? x.Rank.CompareTo(y.Rank) : Vector3.Angle(y.Heads, way).CompareTo(Vector3.Angle(x.Heads, way)));
				float hold = baseHold;
				foreach (End leg in legs)
				{
					float asked = TurnoutHold(meeting, way, hold, Radius(leg.Line, settings), out leg.Stuck);
					leg.Slid = asked - hold;
					hold = asked;
					leg.Tangent = way;
					leg.Hold = hold;
					hold += settings.TurnoutLength;
				}
				foreach (End through in meeting.Ends.FindAll(e => !e.Leg && e.Sign == sign))
				{
					through.Tangent = way;
					through.Hold = hold;
				}
			}
		}

		/// Off, a turnout stands where its node puts it whatever is there, as before 2026-11-11: only for shaping the lines
		/// both ways in a dry run (MeetingsReport.DryRunRailway). Never saved off
		public static bool TurnoutsAsk = true;

		/// What the last alignment's turnouts were told, for the log
		public static string LastTurnouts = "";

		/// How far along its line a turnout may be moved to find clear ground, and by what steps (m)
		private const float FurthestSlide = 300, SlideStep = 10;

		/// How far from a node its rivers are noted (m): past the furthest turnout and its ground
		private const float RiversWithin = 1200;

		/// Gives each node the ground of the rivers near it, each stretch as wide as its water and the room a railway's
		/// crossing of it takes each way (MeetingGround.RailOverRiver)
		private static void NoteRivers(List<Corridor> corridors, List<Meeting> meetings)
		{
			foreach (Meeting meeting in meetings)
			{
				meeting.Rivers = new List<MeetingGround>();
			}
			foreach (Corridor river in corridors)
			{
				if (river.kind != ClaimKind.River)
				{
					continue;
				}
				for (int i = 0; i + 1 < river.points.Length; i++)
				{
					MeetingGround ground = new MeetingGround
					{
						a = river.points[i], b = river.points[i + 1], radius = Mathf.Max(river.widths[i], river.widths[i + 1]) / 2 + MeetingGround.RailOverRiver,
					};
					foreach (Meeting meeting in meetings)
					{
						if ((meeting.At - river.points[i]).sqrMagnitude < RiversWithin * RiversWithin)
						{
							meeting.Rivers.Add(ground);
						}
					}
				}
			}
		}

		/// Where a turnout stands along its node's line: a turnout asks for its ground before it is set (Majeric, 2026-11-11:
		/// "the train track planner would ask if they can put a split at location x.y and the land manager would say 'There's a
		/// river there, no' find a different location"). Set by its distance from the node alone, one stood 44 m short of a
		/// stream (snapshot YJFY), so both its lines crossed the stream 5.7 m apart, each on a culvert of its own. Its ground
		/// (MeetingGround.Turnout: from its toe to where its lines have parted) must be clear of every river and of the room a
		/// crossing of one takes; where it isn't, the turnout stands further along the line, the first place that is, so one
		/// line crosses the water and parts beyond it. None found within FurthestSlide: it stays, and is counted as stuck
		private static float TurnoutHold(Meeting meeting, Vector3 way, float hold, float legRadius, out bool stuck)
		{
			stuck = false;
			if (!TurnoutsAsk || meeting.Rivers == null || meeting.Rivers.Count == 0)
			{
				return hold;
			}
			for (float slid = 0; slid <= FurthestSlide; slid += SlideStep)
			{
				Vector3 toe = (meeting.At + way * (hold + slid)).normalized * meeting.At.magnitude;
				MeetingGround ground = MeetingGround.Turnout(toe, Vector3.ProjectOnPlane(way, toe.normalized), legRadius);
				if (!meeting.Rivers.Exists(river => river.Overlaps(ground)))
				{
					return hold + slid;
				}
			}
			stuck = true;
			return hold;
		}

		/// A turnout at each leg's toe, on the side the laid line actually goes
		private static void MarkTurnouts(Meeting meeting, CorridorSettings settings, Result result)
		{
			foreach (End leg in meeting.Ends.FindAll(e => e.Leg))
			{
				result.TurnoutsMoved += leg.Slid > 0 ? 1 : 0;
				result.TurnoutsStuck += leg.Stuck ? 1 : 0;
				result.FurthestMoved = Mathf.Max(result.FurthestMoved, leg.Slid);
				Vector3 toe = (meeting.At + leg.Tangent * leg.Hold).normalized * meeting.At.magnitude;
				Vector3 along = Vector3.ProjectOnPlane(leg.Tangent, toe.normalized).normalized;
				Vector3[] p = leg.Line.points;
				int steps = Mathf.Min(p.Length - 1, Mathf.CeilToInt((leg.Hold + 2 * settings.TurnoutLength) / settings.Spacing));
				Vector3 beyond = leg.Last ? p[p.Length - 1 - steps] : p[steps];
				float lateral = Vector3.Dot(beyond - toe, Vector3.Cross(toe.normalized, along));
				Node turnout = new Node
				{
					kind = NodeKind.Turnout, centre = toe, radius = settings.TurnoutLength / 2, along = along, side = lateral >= 0 ? 1 : -1, legRadius = Radius(leg.Line, settings), first = -1, second = -1,
				};
				meeting.Marks.Add(turnout);
				result.Turnouts.Add(turnout);
			}
		}

		private readonly struct D3
		{
			public readonly double X, Y, Z;

			public D3(double x, double y, double z)
			{
				X = x;
				Y = y;
				Z = z;
			}

			public D3(Vector3 v) : this(v.x, v.y, v.z)
			{
			}

			public static D3 operator +(D3 a, D3 b) => new D3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
			public static D3 operator -(D3 a, D3 b) => new D3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
			public static D3 operator *(D3 a, double s) => new D3(a.X * s, a.Y * s, a.Z * s);
			public double Dot(D3 o) => X * o.X + Y * o.Y + Z * o.Z;
			public D3 Cross(D3 o) => new D3(Y * o.Z - Z * o.Y, Z * o.X - X * o.Z, X * o.Y - Y * o.X);
			public double Length => System.Math.Sqrt(Dot(this));
			public D3 Unit => this * (1 / Length);
			public Vector3 Float => new Vector3((float)X, (float)Y, (float)Z);
		}

		/// A piece of the line: a great circle between two directions, or an arc in the plane touching the sphere at Origin
		/// (a straight in that plane is a great circle on the sphere, so arcs meet their straights exactly)
		private class Piece
		{
			public double Length;
			public bool Arc;
			public D3 A, B;
			public double Angle;
			public D3 Origin, East, North;
			public double CentreX, CentreY, Radius, From, Sweep;

			public D3 At(double s)
			{
				double f = Length > 0 ? s / Length : 0;
				if (Arc)
				{
					double a = From + Sweep * f;
					return (Origin + East * (CentreX + Radius * System.Math.Cos(a)) + North * (CentreY + Radius * System.Math.Sin(a))).Unit;
				}
				if (Angle < 1e-9)
				{
					return A;
				}
				double sin = System.Math.Sin(Angle);
				return (A * (System.Math.Sin((1 - f) * Angle) / sin) + B * (System.Math.Sin(f * Angle) / sin)).Unit;
			}
		}

		private static Piece Straight(D3 a, D3 b, double sphere)
		{
			double angle = System.Math.Atan2(a.Cross(b).Length, a.Dot(b));
			return new Piece { A = a, B = b, Angle = angle, Length = angle * sphere };
		}

		/// The points of a polyline that matter, within a tolerance of it
		private static List<int> Simplify(Vector3[] points, float tolerance)
		{
			bool[] keep = new bool[points.Length];
			keep[0] = keep[points.Length - 1] = true;
			Stack<(int, int)> spans = new Stack<(int, int)>();
			spans.Push((0, points.Length - 1));
			while (spans.Count > 0)
			{
				(int from, int to) = spans.Pop();
				float farthest = 0;
				int at = -1;
				Vector3 a = points[from];
				Vector3 ab = points[to] - a;
				for (int i = from + 1; i < to; i++)
				{
					float along = Mathf.Clamp01(Vector3.Dot(points[i] - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
					float d = Vector3.Distance(a + ab * along, points[i]);
					if (d > farthest)
					{
						farthest = d;
						at = i;
					}
				}
				if (at >= 0 && farthest > tolerance)
				{
					keep[at] = true;
					spans.Push((from, at));
					spans.Push((at, to));
				}
			}
			List<int> kept = new List<int>();
			for (int i = 1; i < points.Length - 1; i++)
			{
				if (keep[i])
				{
					kept.Add(i);
				}
			}
			return kept;
		}

		/// The angle a line turns through at a point of intersection, in the plane there (radians)
		private static double Deflection(D3 before, D3 at, D3 after)
		{
			D3 up = at.Unit;
			D3 inward = (at - before);
			D3 outward = (after - at);
			inward = (inward - up * inward.Dot(up)).Unit;
			outward = (outward - up * outward.Dot(up)).Unit;
			return System.Math.Atan2(inward.Cross(outward).Length, inward.Dot(outward));
		}

		/// The point on a line's end straight where its first curve must start being turned from: its held straight and
		/// the tangent length of the turn to the next point. Points of the routed path it can't reach are skipped
		private static D3 FirstCorner(D3 node, D3 tangent, float hold, float radius, double sphere, List<D3> ahead, out int used)
		{
			used = 0;
			D3 up = node.Unit;
			double gentlest = double.PositiveInfinity;
			double gentlestCorner = hold + 1;
			for (int q = 0; q < ahead.Count; q++)
			{
				double e = hold + 1;
				double turn = 0;
				for (int pass = 0; pass < 8; pass++)
				{
					D3 corner = ((node + tangent * e).Unit) * sphere;
					D3 out0 = ahead[q] - corner;
					D3 flat = (out0 - up * out0.Dot(up)).Unit;
					turn = System.Math.Atan2(tangent.Cross(flat).Length, tangent.Dot(flat));
					e = hold + 1 + radius * System.Math.Tan(System.Math.Min(turn, 2.8) / 2);
				}
				bool far = (ahead[q] - node).Length > 1.05 * e;
				if (turn < MostFirstTurn * Mathf.Deg2Rad && far)
				{
					used = q;
					return ((node + tangent * e).Unit) * sphere;
				}
				// None may fit: then the gentlest there is, so one awkward end can't lose the whole line
				if (far && turn < gentlest)
				{
					gentlest = turn;
					gentlestCorner = e;
					used = q;
				}
			}
			return ((node + tangent * gentlestCorner).Unit) * sphere;
		}

		/// The point a distance along a line from one end, and the line's direction there, away from that end
		private static int Anchor(Vector3[] points, bool fromLast, float distance, out D3 heading)
		{
			int step = fromLast ? -1 : 1;
			int k = fromLast ? points.Length - 1 : 0;
			float travelled = 0;
			while (travelled < distance && k + step > 0 && k + step < points.Length - 1)
			{
				travelled += Vector3.Distance(points[k], points[k + step]);
				k += step;
			}
			Vector3 before = points[Mathf.Clamp(k - step * 4, 0, points.Length - 1)];
			Vector3 after = points[Mathf.Clamp(k + step * 4, 0, points.Length - 1)];
			Vector3 flat = Vector3.ProjectOnPlane(after - before, points[k].normalized).normalized;
			heading = new D3(flat);
			return k;
		}

		/// A stretch worked out as straights and curves. Its ends can't always reach the routed path by one curve (a line
		/// may have to swing round to take up its node's direction), so each end is joined to the path a few radii out by
		/// the shortest curve, straight and curve, and between those the path's corners are rounded. Looped when the corners
		/// between couldn't be turned and only such a join was left
		private static List<Piece> Plan(Corridor line, End start, End end, float radius, CorridorSettings settings, out bool looped)
		{
			Vector3[] original = line.points;
			double sphere = original[0].magnitude;
			D3 p0 = new D3(original[0]), p1 = new D3(original[original.Length - 1]);
			D3 t0 = new D3(start.Tangent).Unit, t1 = new D3(end.Tangent).Unit;
			// Further out where that costs less: too near a mismatched direction the join would be a whole circle
			List<Piece> head = null, tail = null;
			int from = 0, to = 0;
			D3 headingFrom = default, headingTo = default;
			double bestHead = double.PositiveInfinity, bestTail = double.PositiveInfinity;
			float total = LengthOf(original);
			foreach (float times in JoinChoices)
			{
				float distance = times * radius;
				if (distance + (distance < 4 * radius ? 0 : start.Hold) > total * 0.45f)
				{
					continue;
				}
				int k = Anchor(original, false, distance + start.Hold, out D3 h);
				List<Piece> join = Dubins(p0, t0, start.Hold, new D3(original[k]), h * -1, 0, radius, sphere);
				double cost = Total(join) - distance;
				if (cost < bestHead)
				{
					bestHead = cost;
					head = join;
					from = k;
					headingFrom = h;
				}
				k = Anchor(original, true, distance + end.Hold, out h);
				join = Dubins(new D3(original[k]), h * -1, 0, p1, t1, end.Hold, radius, sphere);
				cost = Total(join) - distance;
				if (cost < bestTail)
				{
					bestTail = cost;
					tail = join;
					to = k;
					headingTo = h;
				}
			}
			if (head == null || to <= from + 2)
			{
				looped = true;
				return Dubins(p0, t0, start.Hold, p1, t1, end.Hold, radius, sphere);
			}
			Vector3[] middle = new Vector3[to - from + 1];
			System.Array.Copy(original, from, middle, 0, middle.Length);
			head.AddRange(Between(middle, headingFrom, headingTo, radius, settings, sphere, out looped));
			head.AddRange(tail);
			return head;
		}

		/// How far out an end may join the routed path (radii)
		private static readonly float[] JoinChoices = { 3, 4, 5, 6 };

		/// The path's corners rounded between two points and directions
		private static List<Piece> Between(Vector3[] original, D3 t0, D3 headingBack, float radius, CorridorSettings settings, double sphere, out bool looped)
		{
			D3 p0 = new D3(original[0]), p1 = new D3(original[original.Length - 1]);
			D3 t1 = headingBack;
			const float hold0 = 0, hold1 = 0;
			List<D3> interior = new List<D3>();
			foreach (int i in Simplify(original, settings.AlignTolerance))
			{
				interior.Add(new D3(original[i]));
			}

			List<D3> corners = null;
			for (int attempt = 0; attempt < 4000; attempt++)
			{
				// Each pass the end corners are worked out afresh from what's left between them
				List<D3> ahead = new List<D3>(interior);
				ahead.Add(p1);
				D3 e0 = FirstCorner(p0, t0, hold0, radius, sphere, ahead, out int skipFront);
				List<D3> behind = new List<D3>(interior);
				behind.Reverse();
				behind.Add(p0);
				D3 e1 = FirstCorner(p1, t1, hold1, radius, sphere, behind, out int skipBack);
				if (skipFront + skipBack >= interior.Count)
				{
					interior.Clear();
				}
				else
				{
					interior.RemoveRange(0, skipFront);
					interior.RemoveRange(interior.Count - skipBack, skipBack);
				}

				List<D3> pi = new List<D3> { p0, e0 };
				pi.AddRange(interior);
				pi.Add(e1);
				pi.Add(p1);
				int n = pi.Count;
				double[] t = new double[n];
				t[0] = hold0;
				t[n - 1] = hold1;
				for (int i = 1; i < n - 1; i++)
				{
					double d = Deflection(pi[i - 1], pi[i], pi[i + 1]);
					t[i] = d > 2.7 ? 1e6 : radius * System.Math.Tan(d / 2);
				}
				int worst = -1;
				double most = 0;
				for (int i = 0; i < n - 1; i++)
				{
					double over = t[i] + t[i + 1] - (pi[i + 1] - pi[i]).Length;
					if (over > most)
					{
						most = over;
						worst = i;
					}
				}
				if (worst < 0)
				{
					corners = pi;
					break;
				}
				// The corners either side of the shortest gap can't both be turned: the least missed goes
				if (interior.Count == 0)
				{
					break;
				}
				int a = Mathf.Clamp(worst - 2, 0, interior.Count - 1);
				int b = Mathf.Clamp(worst - 1, 0, interior.Count - 1);
				if (a == b)
				{
					interior.RemoveAt(a);
					continue;
				}
				D3 before = a > 0 ? interior[a - 1] : e0;
				D3 after = b < interior.Count - 1 ? interior[b + 1] : e1;
				// Either of the two, or both replaced by where the lines either side would meet
				D3 pa = interior[a], pb = interior[b];
				double dropA = Off(pa, before, pb), dropB = Off(pb, pa, after);
				if (Meet(before, pa, pb, after, out D3 x))
				{
					double both = System.Math.Max(Off(pa, before, x), Off(pb, x, after));
					if (both <= dropA && both <= dropB)
					{
						interior[a] = (x.Unit) * sphere;
						interior.RemoveAt(b);
						continue;
					}
				}
				interior.RemoveAt(dropA <= dropB ? a : b);
			}

			looped = corners == null;
			return corners != null ? Pieces(corners, radius, sphere) : Dubins(p0, t0, hold0, p1, t1, hold1, radius, sphere);
		}

		/// Points along pieces, every Spacing or a little less
		private static Vector3[] Sampled(List<Piece> pieces, double sphere, CorridorSettings settings)
		{
			double length = Total(pieces);
			int count = Mathf.Max(2, Mathf.CeilToInt((float)(length / settings.Spacing)) + 1);
			Vector3[] points = new Vector3[count];
			int current = 0;
			double used = 0;
			for (int k = 0; k < count; k++)
			{
				double s = length * k / (count - 1);
				while (current < pieces.Count - 1 && s > used + pieces[current].Length)
				{
					used += pieces[current].Length;
					current++;
				}
				points[k] = (pieces[current].At(System.Math.Min(s - used, pieces[current].Length)) * sphere).Float;
			}
			return points;
		}

		/// A stretch's points from its pieces, the heights it fitted carried over
		private static void Commit(Corridor line, List<Piece> pieces, CorridorSettings settings)
		{
			Vector3[] original = line.points;
			float[] oldTrack = line.track;
			Vector3[] points = Sampled(pieces, original[0].magnitude, settings);
			int count = points.Length;
			points[0] = original[0];
			points[count - 1] = original[original.Length - 1];

			// The target heights carried over from the old line, by nearest point, moving only forward
			float[] track = new float[count];
			int near = 0;
			for (int k = 0; k < count; k++)
			{
				float best = float.PositiveInfinity;
				int from = near;
				for (int i = from; i < original.Length && i < from + 120; i++)
				{
					float d = (original[i] - points[k]).sqrMagnitude;
					if (d < best)
					{
						best = d;
						near = i;
					}
				}
				track[k] = oldTrack[near];
			}
			float width = line.widths[0];
			float[] widths = new float[count];
			System.Array.Fill(widths, width);
			line.points = points;
			line.track = track;
			line.widths = widths;
		}

		/// How far a point is from the straight between two others
		private static double Off(D3 point, D3 a, D3 b)
		{
			D3 ab = b - a;
			double along = System.Math.Max(0, System.Math.Min(1, (point - a).Dot(ab) / System.Math.Max(1e-6, ab.Dot(ab))));
			return (a + ab * along - point).Length;
		}

		/// Where the line through a and b meets the line through c and d, in the plane touching the sphere between them,
		/// when it lies ahead of b and behind c
		private static bool Meet(D3 a, D3 b, D3 c, D3 d, out D3 at)
		{
			at = default;
			D3 mid = (b + c) * 0.5;
			D3 up = mid.Unit;
			D3 east = up.Cross(System.Math.Abs(up.Y) < 0.9 ? new D3(0, 1, 0) : new D3(1, 0, 0)).Unit;
			D3 north = up.Cross(east);
			double ax = (a - mid).Dot(east), ay = (a - mid).Dot(north), bx = (b - mid).Dot(east), by = (b - mid).Dot(north);
			double cx = (c - mid).Dot(east), cy = (c - mid).Dot(north), dx = (d - mid).Dot(east), dy = (d - mid).Dot(north);
			double rx = bx - ax, ry = by - ay, sx = dx - cx, sy = dy - cy;
			double denominator = rx * sy - ry * sx;
			if (System.Math.Abs(denominator) < 1e-6)
			{
				return false;
			}
			double u = ((cx - ax) * sy - (cy - ay) * sx) / denominator;
			double v = ((cx - ax) * ry - (cy - ay) * rx) / denominator;
			if (u < 1 || v > 0 || u > 4 || v < -3)
			{
				return false;
			}
			at = mid + east * (ax + rx * u) + north * (ay + ry * u);
			return true;
		}

		/// The straights and arcs of a line through its corners
		private static List<Piece> Pieces(List<D3> corners, float radius, double sphere)
		{
			List<Piece> pieces = new List<Piece>();
			D3 from = corners[0].Unit;
			for (int i = 1; i < corners.Count - 1; i++)
			{
				D3 here = corners[i];
				D3 up = here.Unit;
				D3 origin = up * sphere;
				D3 inward = corners[i - 1] - here;
				D3 outward = corners[i + 1] - here;
				inward = (inward - up * inward.Dot(up)).Unit;
				outward = (outward - up * outward.Dot(up)).Unit;
				double between = System.Math.Atan2(inward.Cross(outward).Length, inward.Dot(outward));
				double turn = System.Math.PI - between;
				if (turn < 1e-4)
				{
					continue;
				}
				double t = radius * System.Math.Tan(turn / 2);
				D3 north = up.Cross(inward).Unit;
				// In the plane: the way in along +x from the corner, the way out at the angle between, one side or the other
				double side = north.Dot(outward) >= 0 ? 1 : -1;
				double bisector = side * between / 2;
				double h = radius / System.Math.Cos(turn / 2);
				double cx = h * System.Math.Cos(bisector), cy = h * System.Math.Sin(bisector);
				double a0 = System.Math.Atan2(0 - cy, t - cx);
				double a1 = System.Math.Atan2(t * System.Math.Sin(side * between) - cy, t * System.Math.Cos(side * between) - cx);
				double sweep = a1 - a0;
				while (sweep > System.Math.PI)
				{
					sweep -= 2 * System.Math.PI;
				}
				while (sweep < -System.Math.PI)
				{
					sweep += 2 * System.Math.PI;
				}
				Piece arc = new Piece { Arc = true, Origin = origin, East = inward, North = north, CentreX = cx, CentreY = cy, Radius = radius, From = a0, Sweep = sweep, Length = radius * System.Math.Abs(sweep) };
				pieces.Add(Straight(from, arc.At(0), sphere));
				pieces.Add(arc);
				from = arc.At(arc.Length);
			}
			pieces.Add(Straight(from, corners[corners.Count - 1].Unit, sphere));
			return pieces;
		}

		/// When nothing is left between two ends' straights: the shortest curve, straight and curve between them (the
		/// standard answer for a vehicle that can't turn tighter than a radius), in the plane touching the sphere half way
		private static List<Piece> Dubins(D3 p0, D3 t0, float hold0, D3 p1, D3 t1, float hold1, float radius, double sphere)
		{
			D3 s = ((p0 + t0 * hold0).Unit) * sphere;
			D3 g = ((p1 + t1 * hold1).Unit) * sphere;
			D3 mid = (s + g).Unit * sphere;
			D3 up = mid.Unit;
			D3 east = up.Cross(System.Math.Abs(up.Y) < 0.9 ? new D3(0, 1, 0) : new D3(1, 0, 0)).Unit;
			D3 north = up.Cross(east);
			// Through the plane's own map of the sphere: straight there is straight here, but angles away from its middle
			// aren't, so a direction is measured as the map of a step along it
			D3 Flat(D3 v) => v * (sphere / v.Dot(up));
			double Px(D3 v) => (Flat(v) - mid).Dot(east);
			double Py(D3 v) => (Flat(v) - mid).Dot(north);
			double sx = Px(s), sy = Py(s), gx = Px(g), gy = Py(g);
			double heading0 = System.Math.Atan2(Py(s + t0 * 20) - sy, Px(s + t0 * 20) - sx);
			double heading1 = System.Math.Atan2(gy - Py(g + t1 * 20), gx - Px(g + t1 * 20));

			double bestLength = double.PositiveInfinity;
			(double turn0, double c0x, double c0y, double a0, double sweep0, double lx0, double ly0, double lx1, double ly1, double turn1, double c1x, double c1y, double a1, double sweep1) best = default;
			foreach (double first in new[] { 1.0, -1.0 })
			{
				foreach (double last in new[] { 1.0, -1.0 })
				{
					double c0x = sx - first * radius * System.Math.Sin(heading0), c0y = sy + first * radius * System.Math.Cos(heading0);
					double c1x = gx - last * radius * System.Math.Sin(heading1), c1y = gy + last * radius * System.Math.Cos(heading1);
					double dx = c1x - c0x, dy = c1y - c0y;
					double d = System.Math.Sqrt(dx * dx + dy * dy);
					double straight;
					double heading;
					if (first == last)
					{
						straight = d;
						heading = System.Math.Atan2(dy, dx);
					}
					else
					{
						if (d < 2 * radius)
						{
							continue;
						}
						straight = System.Math.Sqrt(d * d - 4 * radius * radius);
						heading = System.Math.Atan2(dy, dx) + first * System.Math.Asin(2 * radius / d);
					}
					double Wrap(double a)
					{
						a %= 2 * System.Math.PI;
						return a < 0 ? a + 2 * System.Math.PI : a;
					}
					double sweep0 = Wrap(first * (heading - heading0));
					double sweep1 = Wrap(last * (heading1 - heading));
					double length = radius * (sweep0 + sweep1) + straight;
					if (length < bestLength)
					{
						bestLength = length;
						double out0x = c0x + first * radius * System.Math.Sin(heading), out0y = c0y - first * radius * System.Math.Cos(heading);
						double in1x = c1x + last * radius * System.Math.Sin(heading), in1y = c1y - last * radius * System.Math.Cos(heading);
						best = (first, c0x, c0y, heading0 - first * System.Math.PI / 2, first * sweep0, out0x, out0y, in1x, in1y, last, c1x, c1y, heading - last * System.Math.PI / 2, last * sweep1);
					}
				}
			}
			D3 P(double x, double y) => (mid + east * x + north * y).Unit;
			Piece Arc(double cx, double cy, double from, double sweep) => new Piece { Arc = true, Origin = mid, East = east, North = north, CentreX = cx, CentreY = cy, Radius = radius, From = from, Sweep = sweep, Length = radius * System.Math.Abs(sweep) };
			List<Piece> pieces = new List<Piece> { Straight(p0.Unit, P(sx, sy), sphere) };
			pieces.Add(Arc(best.c0x, best.c0y, best.a0, best.sweep0));
			pieces.Add(Straight(P(best.lx0, best.ly0), P(best.lx1, best.ly1), sphere));
			pieces.Add(Arc(best.c1x, best.c1y, best.a1, best.sweep1));
			pieces.Add(Straight(P(gx, gy), p1.Unit, sphere));
			return pieces;
		}

		/// A vertical curve's window at most, whatever the grade (m): steep lines take a tighter curve, as a rack line does
		private const float MostCurve = 160;

		/// The tightest a vertical curve is laid on ordinary lines (m of radius): 2000 m is what 0.35 V^2 asks at 75 km/h,
		/// a rider feeling about 0.2 m/s^2
		public const float VerticalRadius = 2000;

		/// A stretch keeps at most this share of its length for the curves at its ends
		private const float MostCurveShare = 0.3f;

		/// A line's window of the moving average that rounds its grade changes (m): the average of a line's grades over a
		/// window can't be steeper than the grades were, and changes by at most twice the grade over the window, so it holds
		/// both the grade and the curve whatever the ground did
		private static float CurveWindow(float grade, float length) => Mathf.Min(2 * grade * VerticalRadius, MostCurve, MostCurveShare * length);

		/// The tightest vertical curve a line of this grade and length has (m of radius)
		public static float CurveRadius(float grade, float length) => CurveWindow(grade, length) / (2 * Mathf.Max(0.001f, grade));

		/// How steep a line may be made to reach its stations' levels: a plain line a little over its grade, as a mountain
		/// adhesion line is; one the route already made steep up to what a train still runs on; and a rack line (no train
		/// runs it) up to a funicular's, since a cliff town's station belongs on the cliff
		private const float MostPlainGrade = 0.06f, MostSteepGrade = 0.12f, MostRackGrade = 0.45f;

		/// How little a station's level moves, against a junction's, when a stretch can't climb between them: a station
		/// stands where its town is, a junction can go up or down the hill
		private const float StationGive = 0.1f;

		/// How far a station or a junction stands from the ground it's on, over it or under (m), whatever a lake or a climb
		/// asks (Majeric, 2026-11-02): past this it's a platform in the air, 265 m up at the worst when nothing held it, or
		/// sunk 91 m when only its height was held. The stretch climbs steeper instead, to a rack's limit (MostRackGrade),
		/// and only a climb even that can't take moves a node further
		public const float MostOffGround = 15;

		/// How far a station's level stands from the land under its plinth (m) while its line can still climb steeper to it
		private const float StationOnLand = 1;

		/// The steepest a line climbs to clear a lake it can't bore past: past this the lake has to give way
		private const float MostLakeGrade = 0.12f;

		/// The heights over the new line, fitted to the ground it really crosses. Where lines meet they share one height,
		/// that of the ground there, moved as little as lets each stretch climb between its ends within its grade (a
		/// station's less than a junction's); each line is level from its node to past its turnouts, since a turnout has to
		/// lie in one plane; between, it keeps as near the ground as the grade allows. Lakes keep their levels (Majeric,
		/// 2026-11-02), so a line runs by one without cutting into its rim (lake: the least height at a point, NaN away from
		/// any). Only that: it need never stand over its own ground, unless it's in the water, and where it's deep enough to
		/// bore (boreFrom under the bare ground) it's left alone. Asked to clear every lake outright, a tarn on a ridge held a
		/// line 5 km long up in the air on 100 m viaducts
		private static void FitHeights(List<Corridor> corridors, List<Meeting> meetings, CorridorSettings settings, System.Func<Vector3, float> ground, System.Func<Vector3, float> lake,
			System.Func<Vector3, float> bare, float boreFrom, float channelDepth, Result result)
		{
			Dictionary<Corridor, List<RiverCrossing>> rivers = RiverCrossings(corridors, bare, channelDepth);
			float[] levels = new float[meetings.Count];
			float[] alongLine = new float[meetings.Count];
			for (int m = 0; m < meetings.Count; m++)
			{
				float sum = 0;
				int count = 0;
				foreach (End end in meetings[m].Ends)
				{
					Vector3[] p = end.Line.points;
					int reach = ground == null ? 0 : Mathf.Min(p.Length - 1, Mathf.CeilToInt(settings.StationStraight / settings.Spacing));
					for (int k = 0; k <= reach; k++)
					{
						int i = end.Last ? p.Length - 1 - k : k;
						sum += ground != null ? ground(p[i]) : end.Line.track[i];
						count++;
					}
				}
				levels[m] = alongLine[m] = sum / Mathf.Max(1, count);
				// A station's level is the bare land's under its whole plinth, not the track's line through it (Majeric, 2026-11-12:
				// "Level first, arches where not"): the line's own points ran down a stream's valley or over a lake's water
				if (meetings[m].Station && bare != null)
				{
					float under = Footprint(meetings[m], ground, bare, out int samples);
					if (samples > 0)
					{
						levels[m] = under;
					}
				}
			}
			List<(Corridor line, int a, int b, float aLevel, float bLevel)> stretches = new List<(Corridor, int, int, float, float)>();
			foreach (Corridor line in corridors)
			{
				if (!WorldCorridors.IsRailway(line.kind))
				{
					continue;
				}
				int a = meetings.FindIndex(m => m.Ends.Exists(e => e.Line == line && !e.Last));
				int b = meetings.FindIndex(m => m.Ends.Exists(e => e.Line == line && e.Last));
				float aLevel = meetings[a].Ends.Find(e => e.Line == line && !e.Last).Hold + LevelPast * settings.TurnoutLength;
				float bLevel = meetings[b].Ends.Find(e => e.Line == line && e.Last).Hold + LevelPast * settings.TurnoutLength;
				stretches.Add((line, a, b, aLevel, bLevel));
			}
			// What each node must stand at for its lines to keep to the lakes' rims where they can't bore, and what each line must
			float[] least = new float[meetings.Count];
			System.Array.Fill(least, float.NegativeInfinity);
			Dictionary<Corridor, float[]> floors = new Dictionary<Corridor, float[]>();
			foreach ((Corridor line, int a, int b, float aLevel, float bLevel) in stretches)
			{
				float[] floor = Floor(line, lake, ground);
				if (floor == null)
				{
					continue;
				}
				floors[line] = floor;
				float curve = CurveWindow(line.grade, LengthOf(line.points));
				least[a] = Mathf.Max(least[a], LeastAtEnd(line, floor, false, aLevel + curve / 2, line.startClear, levels[a], bare, boreFrom));
				least[b] = Mathf.Max(least[b], LeastAtEnd(line, floor, true, bLevel + curve / 2, line.endClear, levels[b], bare, boreFrom));
			}
			float[] byLakes = (float[])least.Clone();
			foreach ((Corridor line, int a, int b, float aLevel, float bLevel) in stretches)
			{
				if (rivers.TryGetValue(line, out List<RiverCrossing> crossings))
				{
					float curve = CurveWindow(line.grade, LengthOf(line.points));
					least[a] = Mathf.Max(least[a], LeastForRivers(line, crossings, false, aLevel + curve / 2, levels[a], PeakLoss(line.grade, curve), bare, boreFrom));
					least[b] = Mathf.Max(least[b], LeastForRivers(line, crossings, true, bLevel + curve / 2, levels[b], PeakLoss(line.grade, curve), bare, boreFrom));
				}
			}
			float[] grounds = (float[])levels.Clone();
			float[] asked = (float[])least.Clone();
			float[] highest = new float[meetings.Count];
			float[] lowest = new float[meetings.Count];
			for (int m = 0; m < meetings.Count; m++)
			{
				highest[m] = levels[m] + MostOffGround;
				if (least[m] > highest[m])
				{
					result.HeldDown++;
					least[m] = highest[m];
				}
				lowest[m] = Mathf.Max(levels[m] - MostOffGround, least[m]);
				if (least[m] > levels[m])
				{
					result.Raised++;
					if (least[m] - levels[m] > result.MostRaised)
					{
						result.MostRaised = least[m] - levels[m];
						result.MostRaisedAt = meetings[m].At;
					}
					levels[m] = least[m];
				}
			}
			for (int pass = 0; pass < 400; pass++)
			{
				float moved = 0;
				foreach ((Corridor line, int a, int b, float aLevel, float bLevel) in stretches)
				{
					float length = LengthOf(line.points);
					float curve = CurveWindow(line.grade, length);
					float room = Room(length, aLevel + curve / 2, bLevel + curve / 2);
					float apart = Mathf.Abs(levels[a] - levels[b]);
					if (a == b || apart <= room * line.grade)
					{
						continue;
					}
					float most = line.grade > MostSteepGrade ? MostRackGrade : line.grade > MostPlainGrade ? MostSteepGrade : MostPlainGrade;
					line.grade = Mathf.Min(most, apart / room);
					float over = apart - room * line.grade;
					if (over <= 0)
					{
						continue;
					}
					// Each end moves only as far as a node may, then the stretch takes the climb; only a climb past a rack's limit
					// moves a node further, a junction before a station, since track that can't be joined up is no track at all
					int high = levels[a] > levels[b] ? a : b, low = high == a ? b : a;
					// A station keeps to its land (StationOnLand) while its line can still be made steeper, to MostSteepGrade; only
					// then does it rise or sink, to MostOffGround, and stand raised (Majeric, 2026-11-12: "Level first, arches where not")
					bool innerHigh = meetings[high].Station && line.grade < MostSteepGrade, innerLow = meetings[low].Station && line.grade < MostSteepGrade;
					float floorHigh = innerHigh ? Mathf.Max(lowest[high], grounds[high] - StationOnLand) : lowest[high];
					float roofLow = innerLow ? Mathf.Min(highest[low], Mathf.Max(grounds[low] + StationOnLand, lowest[low])) : highest[low];
					float down = Mathf.Max(0, levels[high] - floorHigh), up = Mathf.Max(0, roofLow - levels[low]);
					bool held = up < 0.01f || down < 0.01f;
					float steepest = innerHigh && down < 0.01f || innerLow && up < 0.01f ? MostSteepGrade : MostRackGrade;
					if (held && line.grade < steepest)
					{
						line.grade = Mathf.Min(steepest, apart / room);
						moved = Mathf.Max(moved, over);
						continue;
					}
					float giveHigh = meetings[high].Station ? StationGive : 1, giveLow = meetings[low].Station ? StationGive : 1;
					float fromHigh = held ? over * giveHigh / (giveHigh + giveLow) : Mathf.Min(over * giveHigh / (giveHigh + giveLow), down);
					float fromLow = held ? over - fromHigh : Mathf.Min(over - fromHigh, up);
					levels[high] -= fromHigh;
					levels[low] += fromLow;
					moved = Mathf.Max(moved, fromHigh + fromLow);
				}
				if (moved < 0.01f)
				{
					break;
				}
			}
			for (int m = 0; m < meetings.Count; m++)
			{
				float past = Mathf.Abs(levels[m] - grounds[m]) - MostOffGround;
				if (past > 0.5f)
				{
					result.PastBand++;
					if (past > result.MostPastBand)
					{
						result.MostPastBand = past;
						result.MostPastBandAt = meetings[m].At;
					}
				}
			}
			foreach ((Corridor line, int a, int b, float aLevel, float bLevel) in stretches)
			{
				floors.TryGetValue(line, out float[] floor);
				// Tried at its own grade first, to see what it can't reach of what the lakes ask
				if (floor != null)
				{
					Fit(line, levels[a], levels[b], aLevel, bLevel, ground, floor, null, bare, boreFrom, new Result());
					line.grade = Mathf.Max(line.grade, Mathf.Min(MostLakeGrade, GradeForLakes(line, floor, levels[a], levels[b], aLevel, bLevel, bare, boreFrom)));
				}
				// The rivers are crossed at the grade the line has: over where it can rise to them, else under
				rivers.TryGetValue(line, out List<RiverCrossing> crossings);
				Fit(line, levels[a], levels[b], aLevel, bLevel, ground, floor, crossings, bare, boreFrom, result);
				foreach (RiverCrossing crossing in crossings ?? new List<RiverCrossing>())
				{
					Typed(line, crossing, bare, boreFrom, result);
				}
			}
			for (int m = 0; m < meetings.Count; m++)
			{
				foreach (Node mark in meetings[m].Marks)
				{
					mark.level = levels[m];
				}
			}
			LastStations.Clear();
			for (int m = 0; m < meetings.Count; m++)
			{
				if (meetings[m].Station)
				{
					LastStations.Add(new StationLevel { At = meetings[m].At, AlongLine = alongLine[m], Land = grounds[m], Lakes = byLakes[m], Asked = asked[m], Level = levels[m] });
				}
			}
		}

		/// What the last alignment made of each station's level, for the dry run (MeetingsReport.DryRunStations): the old mean
		/// along the line's points, the bare land's mean under the plinth, what the lakes' rims and the rivers' crossings asked
		/// of it (negative infinity: nothing), and the level it was given
		public struct StationLevel
		{
			public Vector3 At;
			public float AlongLine, Land, Lakes, Asked, Level;
		}

		public static readonly List<StationLevel> LastStations = new List<StationLevel>();

		/// A station's plinth, as StationSite stands it: a through station either side of its node, a terminus from its
		/// buffer TerminusReach and as far again, StationSite.Half either side of the line
		private const float PlinthAcross = 17;

		/// The bare land's mean under a station's plinth, leaving out what lies in a lake or the sea (ground over bare); how
		/// many points it was taken over
		private static float Footprint(Meeting meeting, System.Func<Vector3, float> ground, System.Func<Vector3, float> bare, out int samples)
		{
			float sum = 0;
			samples = 0;
			float run = meeting.Ends.Count <= 1 ? 2 * StationSite.TerminusReach : StationSite.TerminusReach;
			foreach (End end in meeting.Ends)
			{
				Vector3[] p = end.Line.points;
				float gone = 0;
				for (int k = 0; k < p.Length && gone <= run; k++)
				{
					int i = end.Last ? p.Length - 1 - k : k, j = end.Last ? Mathf.Max(i - 1, 0) : Mathf.Min(i + 1, p.Length - 1);
					if (k > 0)
					{
						gone += Vector3.Distance(p[i], p[end.Last ? i + 1 : i - 1]);
					}
					Vector3 up = p[i].normalized;
					Vector3 across = Vector3.Cross(up, Vector3.ProjectOnPlane(p[j] - p[i], up)).normalized;
					foreach (float v in new[] { -PlinthAcross, 0, PlinthAcross })
					{
						Vector3 at = (p[i] + across * v).normalized * p[i].magnitude;
						float land = bare(at);
						if (ground != null && ground(at) > land + 0.1f)
						{
							continue;
						}
						sum += land;
						samples++;
					}
				}
			}
			return samples > 0 ? sum / samples : 0;
		}

		/// The least height at each of a line's points, NaN where it runs by no lake; null where it runs by none at all: what
		/// its rim asks, and never more than the line's own ground (which is the water, in the water)
		private static float[] Floor(Corridor line, System.Func<Vector3, float> lake, System.Func<Vector3, float> ground)
		{
			if (lake == null || ground == null)
			{
				return null;
			}
			float[] floor = new float[line.points.Length];
			bool any = false;
			for (int i = 0; i < floor.Length; i++)
			{
				float rim = lake(line.points[i]);
				floor[i] = float.IsNaN(rim) ? float.NaN : Mathf.Min(rim, ground(line.points[i]));
				any |= !float.IsNaN(floor[i]);
			}
			return any ? floor : null;
		}

		/// The grade a fitted line needs to reach from its ends what the lakes ask of it, where it can't bore past them
		private static float GradeForLakes(Corridor line, float[] floor, float from, float to, float fromLevel, float toLevel, System.Func<Vector3, float> bare, float boreFrom)
		{
			int n = line.points.Length;
			float length = LengthOf(line.points);
			float curve = CurveWindow(line.grade, length);
			float keepA = fromLevel + curve / 2, keepB = toLevel + curve / 2;
			float needed = 0;
			float along = 0;
			for (int i = 0; i < n; i++)
			{
				bool open = along < line.startClear || length - along < line.endClear;
				bool bored = !open && bare != null && bare(line.points[i]) - line.track[i] >= boreFrom;
				if (!float.IsNaN(floor[i]) && !bored && line.track[i] < floor[i] - 0.3f)
				{
					needed = along > keepA ? Mathf.Max(needed, (floor[i] - from) / (along - keepA)) : needed;
					needed = length - along > keepB ? Mathf.Max(needed, (floor[i] - to) / (length - along - keepB)) : needed;
				}
				along += i + 1 < n ? Vector3.Distance(line.points[i], line.points[i + 1]) : 0;
			}
			return needed;
		}

		/// How much a moving average over a vertical curve takes off a peak climbed to at a grade (m)
		private static float PeakLoss(float grade, float curve) => grade * curve / 4;

		/// The level a line's end must stand at for what the lakes ask along it, climbing from past its level stretch at its
		/// grade: everywhere it can't bore, which is what it keeps open (clear) and wherever climbing from its level leaves it
		/// too near the ground to. A line already climbing at its grade past a lake can only reach it if its end stands higher
		private static float LeastAtEnd(Corridor line, float[] floor, bool last, float keep, float clear, float level, System.Func<Vector3, float> bare, float boreFrom)
		{
			float least = float.NegativeInfinity;
			float along = 0;
			int n = line.points.Length;
			for (int k = 0; k < n; k++)
			{
				int i = last ? n - 1 - k : k;
				float climb = line.grade * Mathf.Max(0, along - keep);
				if (!float.IsNaN(floor[i]) && (along < clear || bare == null || bare(line.points[i]) - (level + climb) < boreFrom))
				{
					least = Mathf.Max(least, floor[i] - climb);
				}
				along += k + 1 < n ? Vector3.Distance(line.points[i], line.points[last ? i - 1 : i + 1]) : 0;
			}
			return least;
		}

		/// Heights lifted to what the lakes ask, falling away at the grade either side, unless the line's deep enough to bore
		/// there; never past what its ends can climb to, and what's kept level stays
		private static void Lift(float[] t, float[] floor, float[] bare, float boreFrom, float[] along, float grade, float pad, float keepA, float keepB, float from, float to, Corridor line,
			Result result)
		{
			int n = t.Length;
			float length = along[n - 1];
			float[] was = (float[])t.Clone();
			float most = 0;
			int mostAt = 0;
			for (int i = 0; i < n; i++)
			{
				bool open = along[i] < line.startClear || length - along[i] < line.endClear;
				if (float.IsNaN(floor[i]) || !open && bare[i] - was[i] >= boreFrom)
				{
					continue;
				}
				for (int k = 0; k < n; k++)
				{
					if (along[k] <= keepA || length - along[k] <= keepB)
					{
						continue;
					}
					float high = Mathf.Min(from + (along[k] - keepA) * grade, to + (length - keepB - along[k]) * grade);
					float wanted = Mathf.Min(floor[i] + pad - grade * Mathf.Abs(along[i] - along[k]), high);
					if (wanted > t[k])
					{
						if (wanted - t[k] > most)
						{
							most = wanted - t[k];
							mostAt = k;
						}
						t[k] = wanted;
					}
				}
			}
			if (most > 0)
			{
				result.Lifted++;
				if (most > result.MostLifted)
				{
					result.MostLifted = most;
					result.MostLiftedAt = line.points[mostAt];
				}
			}
		}

		/// Each railway's crossings of the rivers, with what the line must stand over to pass over each and under to pass under
		/// it: the rivers' beds as the ground edits cut them, the lowest ground so far down the course less the channel's depth
		private static Dictionary<Corridor, List<RiverCrossing>> RiverCrossings(List<Corridor> corridors, System.Func<Vector3, float> bare, float channelDepth)
		{
			Dictionary<Corridor, List<RiverCrossing>> found = new Dictionary<Corridor, List<RiverCrossing>>();
			if (bare == null)
			{
				return found;
			}
			Dictionary<Vector3Int, List<(Corridor river, float[] bed, int segment)>> blocks = new Dictionary<Vector3Int, List<(Corridor, float[], int)>>();
			foreach (Corridor river in corridors)
			{
				if (river.kind != ClaimKind.River)
				{
					continue;
				}
				Vector3[] p = river.points;
				float[] bed = new float[p.Length];
				float lowest = float.PositiveInfinity;
				for (int i = 0; i < p.Length; i++)
				{
					lowest = Mathf.Min(lowest, bare(p[i]));
					bed[i] = lowest - channelDepth;
				}
				for (int s = 0; s + 1 < p.Length; s++)
				{
					Vector3Int key = Vector3Int.FloorToInt((p[s] + p[s + 1]) / 2 / CrossingBlock);
					if (!blocks.TryGetValue(key, out List<(Corridor, float[], int)> list))
					{
						list = new List<(Corridor, float[], int)>();
						blocks[key] = list;
					}
					list.Add((river, bed, s));
				}
			}
			foreach (Corridor line in corridors)
			{
				if (!WorldCorridors.IsRailway(line.kind))
				{
					continue;
				}
				Vector3[] p = line.points;
				List<RiverCrossing> crossings = new List<RiverCrossing>();
				for (int s = 0; s + 1 < p.Length; s++)
				{
					Vector3Int key = Vector3Int.FloorToInt((p[s] + p[s + 1]) / 2 / CrossingBlock);
					for (int x = -1; x <= 1; x++)
					{
						for (int y = -1; y <= 1; y++)
						{
							for (int z = -1; z <= 1; z++)
							{
								if (!blocks.TryGetValue(key + new Vector3Int(x, y, z), out List<(Corridor river, float[] bed, int segment)> list))
								{
									continue;
								}
								foreach ((Corridor river, float[] bed, int j) in list)
								{
									if (!WorldCorridors.Cross(p[s], p[s + 1], river.points[j], river.points[j + 1], out Vector3 at) || crossings.Exists(c => (c.At - at).sqrMagnitude < 1))
									{
										continue;
									}
									crossings.Add(Crossing(p, s, at, (river.widths[j] + river.widths[j + 1]) / 2, Mathf.Min(bed[j], bed[j + 1]), bare));
								}
							}
						}
					}
				}
				if (crossings.Count > 0)
				{
					found[line] = crossings;
				}
			}
			return found;
		}

		/// A crossing of a river by a line's segment s, at `at`: a culvert's bank is held over the bed across the river and
		/// its banks, a bridge's deck over the ground beside the river as far as its approaches
		private static RiverCrossing Crossing(Vector3[] p, int s, Vector3 at, float width, float bed, System.Func<Vector3, float> bare)
		{
			RiverCrossing crossing = new RiverCrossing
			{
				At = at, Width = width, Bed = bed, Ceiling = bed - UnderTrough, Floors = new List<(int, float)>(),
				Point = (at - p[s]).sqrMagnitude <= (at - p[s + 1]).sqrMagnitude ? s : s + 1,
			};
			bool culvert = width <= WidestCulvert;
			float reach = width / 2 + (culvert ? CulvertReach : BridgeReach);
			for (int k = Mathf.Max(0, s - 10); k <= Mathf.Min(p.Length - 1, s + 11); k++)
			{
				if (k == crossing.Point || Vector3.Distance(p[k], at) <= reach)
				{
					crossing.Floors.Add((k, culvert ? bed + OverCulvert : Mathf.Max(bed + OverCulvert, bare(p[k]) + OverBanks)));
				}
			}
			return crossing;
		}

		/// The level a line's end must stand at to pass over the rivers it crosses near it, climbing from past its level stretch
		/// at its grade: a river crossed where the line keeps level by its node (a station's platform, a junction's turnouts)
		/// is passed over by raising the node, as a lake's rim is. Not where the line at the node's level would pass under it
		/// already, deep enough for a trough or a bore
		private static float LeastForRivers(Corridor line, List<RiverCrossing> crossings, bool last, float keep, float level, float pad, System.Func<Vector3, float> bare,
			float boreFrom)
		{
			Vector3[] p = line.points;
			int n = p.Length;
			float[] from = new float[n];
			for (int k = 1; k < n; k++)
			{
				int i = last ? n - 1 - k : k;
				from[i] = from[last ? i + 1 : i - 1] + Vector3.Distance(p[i], p[last ? i + 1 : i - 1]);
			}
			float least = float.NegativeInfinity;
			foreach (RiverCrossing river in crossings)
			{
				// (nor where the line can fall from the node to pass under at its grade)
				float fall = line.grade * Mathf.Max(0, from[river.Point] - keep);
				if (level - fall <= river.Ceiling - pad || bare != null && bare(p[river.Point]) - level >= boreFrom)
				{
					continue;
				}
				foreach ((int k, float floor) in river.Floors)
				{
					least = Mathf.Max(least, floor + pad - line.grade * Mathf.Max(0, from[k] - keep));
				}
			}
			return least;
		}

		/// Takes a line over each river it crosses, where its grade lets it rise to the crossing's floor from what its ends
		/// keep level; else under, where its grade lets it fall below the trough's ceiling; else leaves it. A line deep enough
		/// to bore there is left alone, in its tunnel. The rise and the fall each spread at the line's grade either side
		private static void OverOrUnder(float[] t, List<RiverCrossing> rivers, float[] bare, float boreFrom, float[] along, float grade, float pad, float keepA, float keepB, float from,
			float to, Corridor line, Result result)
		{
			int n = t.Length;
			float length = along[n - 1];
			float High(int k) => Mathf.Min(from + (along[k] - keepA) * grade, to + (length - keepB - along[k]) * grade);
			float Low(int k) => Mathf.Max(from - (along[k] - keepA) * grade, to - (length - keepB - along[k]) * grade);
			bool Free(int k) => along[k] > keepA && length - along[k] > keepB;
			foreach (RiverCrossing river in rivers)
			{
				int i = river.Point;
				bool open = along[i] < line.startClear || length - along[i] < line.endClear;
				if (!open && bare[i] - t[i] >= boreFrom || t[i] <= river.Ceiling - pad)
				{
					continue;
				}
				bool over = true, canRise = true;
				foreach ((int k, float floor) in river.Floors)
				{
					over &= t[k] >= floor + pad;
					canRise &= Free(k) && High(k) >= floor + pad;
				}
				if (over)
				{
					continue;
				}
				if (canRise)
				{
					foreach ((int k, float floor) in river.Floors)
					{
						for (int m = 0; m < n; m++)
						{
							if (Free(m))
							{
								t[m] = Mathf.Max(t[m], Mathf.Min(floor + pad - grade * Mathf.Abs(along[k] - along[m]), High(m)));
							}
						}
					}
				}
				else if (Free(i) && Low(i) <= river.Ceiling - pad)
				{
					for (int m = 0; m < n; m++)
					{
						if (Free(m))
						{
							t[m] = Mathf.Min(t[m], Mathf.Max(river.Ceiling - pad + grade * Mathf.Abs(along[i] - along[m]), Low(m)));
						}
					}
				}
			}
		}

		/// What a crossing is, as its line was fitted: deep under it in a bore, over it (a culvert for a stream, a bridge for
		/// a river), or under its trough. One the line passes neither way, held by its ends, stays a bridge as before, and is
		/// counted
		private static void Typed(Corridor line, RiverCrossing river, System.Func<Vector3, float> bare, float boreFrom, Result result)
		{
			const float Tolerance = 0.5f;
			Vector3[] p = line.points;
			int i = river.Point;
			float along = 0;
			for (int k = 0; k < i; k++)
			{
				along += Vector3.Distance(p[k], p[k + 1]);
			}
			float length = LengthOf(p);
			bool open = along < line.startClear || length - along < line.endClear;
			bool over = true;
			foreach ((int k, float floor) in river.Floors)
			{
				over &= line.track[k] >= floor - Tolerance;
			}
			if (!open && bare != null && bare(p[i]) - line.track[i] >= boreFrom)
			{
				river.Kind = RiverCrossingKind.Under;
			}
			else if (over)
			{
				river.Kind = river.Width <= WidestCulvert ? RiverCrossingKind.Culvert : RiverCrossingKind.Bridge;
			}
			else if (line.track[i] <= river.Ceiling + Tolerance)
			{
				river.Kind = RiverCrossingKind.Aqueduct;
			}
			else
			{
				// Held, its stream passes through a low culvert if the bank stands high enough over it, else under a deck as before
				river.Kind = line.track[i] >= river.Bed + LowCulvert ? RiverCrossingKind.Culvert : RiverCrossingKind.Bridge;
				result.RiversUnresolved++;
			}
			result.RiverCrossings.Add(river);
		}

		/// How much of a stretch may climb, between what its ends keep level
		private static float Room(float length, float fromLevel, float toLevel) => Mathf.Max(length * 0.4f, length - fromLevel - toLevel);

		/// One stretch's heights between its ends' levels: over the ground it crosses, or the routed heights without it, held
		/// to the grade, then rounded so the grade changes along a vertical curve (the moving average of CurveWindow)
		private static void Fit(Corridor line, float from, float to, float fromLevel, float toLevel, System.Func<Vector3, float> ground, float[] floor, List<RiverCrossing> rivers,
			System.Func<Vector3, float> bare, float boreFrom, Result result)
		{
			int n = line.points.Length;
			float[] along = new float[n];
			for (int i = 1; i < n; i++)
			{
				along[i] = along[i - 1] + Vector3.Distance(line.points[i - 1], line.points[i]);
			}
			float length = along[n - 1];
			float curve = CurveWindow(line.grade, length);
			// The curves stand inside the stretch, so what they round off doesn't reach what must stay level
			fromLevel += curve / 2;
			toLevel += curve / 2;
			float room = Room(length, fromLevel, toLevel);
			float keepA = Mathf.Min(fromLevel, (length - room) * fromLevel / Mathf.Max(1, fromLevel + toLevel));
			float keepB = length - room - keepA;
			float[] wanted = line.track;
			for (int i = 0; ground != null && i < n; i++)
			{
				wanted[i] = ground(line.points[i]);
			}
			for (int i = 0; i < n; i++)
			{
				// The envelope both ends allow, level beside each node
				float fromA = Mathf.Max(0, along[i] - keepA) * line.grade;
				float fromB = Mathf.Max(0, length - keepB - along[i]) * line.grade;
				float low = Mathf.Max(from - fromA, to - fromB);
				float high = Mathf.Min(from + fromA, to + fromB);
				wanted[i] = low <= high ? Mathf.Clamp(wanted[i], low, high) : (low + high) / 2;
			}
			// Worked from each end and the two averaged, so a hill isn't taken differently going up and coming down
			float[] forth = Graded(wanted, along, line.grade, true), back = Graded(wanted, along, line.grade, false);
			float[] t = new float[n];
			for (int i = 0; i < n; i++)
			{
				t[i] = along[i] <= keepA ? from : length - along[i] <= keepB ? to : (forth[i] + back[i]) / 2;
			}
			if (floor != null)
			{
				float[] bareGround = new float[n];
				for (int i = 0; i < n; i++)
				{
					bareGround[i] = bare != null ? bare(line.points[i]) : float.NegativeInfinity;
				}
				Lift(t, floor, bareGround, boreFrom, along, line.grade, PeakLoss(line.grade, curve), keepA, keepB, from, to, line, result);
			}
			if (rivers != null)
			{
				float[] bareGround = new float[n];
				for (int i = 0; i < n; i++)
				{
					bareGround[i] = bare != null ? bare(line.points[i]) : float.NegativeInfinity;
				}
				OverOrUnder(t, rivers, bareGround, boreFrom, along, line.grade, PeakLoss(line.grade, curve), keepA, keepB, from, to, line, result);
			}
			int half = Mathf.RoundToInt(curve / 2 / (length / (n - 1)));
			float[] sums = new float[n + 1];
			for (int i = 0; i < n; i++)
			{
				sums[i + 1] = sums[i] + t[i];
			}
			// The sum up to a point, the ends' heights carried on past them
			float Sum(int last) => last < 0 ? t[0] * (last + 1) : last >= n ? sums[n] + t[n - 1] * (last - n + 1) : sums[last + 1];
			float[] smooth = new float[n];
			for (int i = 0; i < n; i++)
			{
				smooth[i] = (Sum(i + half) - Sum(i - half - 1)) / (2 * half + 1);
			}
			smooth[0] = from;
			smooth[n - 1] = to;
			line.track = smooth;
		}

		/// Heights held to a grade: each pulled within the grade of its neighbour, from one end and back, until they settle
		private static float[] Graded(float[] wanted, float[] along, float grade, bool forward)
		{
			int n = wanted.Length;
			float[] t = (float[])wanted.Clone();
			void Hold(int i, int by)
			{
				float limit = grade * Mathf.Abs(along[i] - along[by]);
				t[i] = Mathf.Clamp(t[i], t[by] - limit, t[by] + limit);
			}
			for (int pass = 0; pass < 200; pass++)
			{
				float[] was = (float[])t.Clone();
				for (int side = 0; side < 2; side++)
				{
					if (forward == (side == 0))
					{
						for (int i = 1; i < n; i++)
						{
							Hold(i, i - 1);
						}
					}
					else
					{
						for (int i = n - 2; i >= 0; i--)
						{
							Hold(i, i + 1);
						}
					}
				}
				float moved = 0;
				for (int i = 0; i < n; i++)
				{
					moved = Mathf.Max(moved, Mathf.Abs(t[i] - was[i]));
				}
				if (moved < 0.005f)
				{
					break;
				}
			}
			return t;
		}
	}
}
