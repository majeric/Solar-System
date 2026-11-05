using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Layout
{
	/// What meets at a crossing
	public enum NodeKind : byte
	{
		/// A railway over a river
		Bridge,

		/// Two railways crossing out in the country: one bridged over the other
		GradeCrossing,

		/// A river joining another
		Confluence,

		/// Railways parting out in the country: points, and the room for them
		Junction,

		/// Where a river rises: its spring, capped with rocks
		Spring,

		/// A line leaving another along its direction: the switch rails at the centre, the frog a turnout's length on
		Turnout,

		/// A railway over a stream on its bank, the stream passing through a culvert in it (RailAlignment.RiverCrossingKind)
		Culvert,

		/// A railway under a stream, the stream carried over its cutting in a trough, or deep under it in a bore
		Aqueduct,
	}

	/// The curves and crossings layer's settings, tunable in the World Layout window
	[System.Serializable]
	public struct CorridorSettings
	{
		[Tooltip("The tightest curve a main line may take (m of radius): 300 m is about 80 km/h with full cant")]
		[Range(30, 1000)] public float MainRadius;

		[Tooltip("The tightest curve a branch line may take (m of radius): 190 m is the curve of a 1 in 9 turnout, so a branch leaves its main line and carries on at one radius")]
		[Range(20, 600)] public float BranchRadius;

		[Tooltip("How far a railway's curve may stray from its cells' path (m), so smoothing never carries it into the sea or over a hill")]
		[Range(10, 150)] public float MaxStray;

		[Tooltip("Passes of corner cutting that round a river's course")]
		[Range(0, 6)] public int RiverRounding;

		[Tooltip("Points along every curve, this far apart (m)")]
		[Range(2, 30)] public float Spacing;

		[Tooltip("A bridge's abutments and approaches: the ground claimed each side of the river (m)")]
		[Range(0, 60)] public float BridgeApproach;

		[Tooltip("The ground claimed round a crossing of two railways (m of radius)")]
		[Range(5, 100)] public float GradeCrossingRadius;

		[Tooltip("The ground claimed round a junction where railways part out in the country (m of radius)")]
		[Range(5, 150)] public float JunctionRadius;

		[Tooltip("How far a railway keeps off a river beyond both their widths (m): the river's banks and the line's margin")]
		[Range(0, 30)] public float RiverClearance;

		[Tooltip("A turnout's length, toe to the end of its frog (m): the next turnout on a ladder stands this far on, and lines stay level this far past their last")]
		[Range(20, 100)] public float TurnoutLength;

		[Tooltip("The straight a line keeps either side of a station (m), for the platform: its turnouts stand beyond it, in the throat")]
		[Range(0, 150)] public float StationStraight;

		[Tooltip("How far the laid-out line may cut the routed path's wiggles without a corner of its own (m)")]
		[Range(5, 80)] public float AlignTolerance;

		[Tooltip("Junctions joined by a link shorter than this (m) become one ladder on one straight")]
		[Range(0, 800)] public float MergeBelow;

		public static CorridorSettings Default => new CorridorSettings
		{
			MainRadius = 300, BranchRadius = 190, MaxStray = 60, RiverRounding = 3, Spacing = 10, BridgeApproach = 15, GradeCrossingRadius = 30, JunctionRadius = 50, RiverClearance = 7,
			TurnoutLength = 40, StationStraight = 50, AlignTolerance = 20, MergeBelow = 500,
		};
	}

	/// One corridor: a river or a railway as a smooth curve on the base surface (m, the body's frame), its width at each
	/// point, and for railways the track's height (m) at each
	[System.Serializable]
	public class Corridor
	{
		public ClaimKind kind;
		public Vector3[] points;
		public float[] widths;
		public float[] track;

		/// A railway's steepest climb (rise over run): its kind's, or its route's where the route needs more
		public float grade;

		/// Whether a railway's ends are at stations: every line meeting at one, so all of them come out into the open there
		public bool startStation, endStation;

		/// How far from each end a railway's platform and turnouts reach (m), which a bore must stay clear of
		public float startClear, endClear;
	}

	/// One crossing: what meets there, where, the ground it claims round it, and the corridors meeting
	[System.Serializable]
	public class Node
	{
		public NodeKind kind;
		public Vector3 centre;
		public float radius;
		public int first;
		public int second;

		/// A junction's or turnout's direction, flat on the surface, and the track's height there
		public Vector3 along;
		public float level;

		/// Which side of its direction a turnout's leg leaves on (1 to the right, -1 to the left), and the leg's radius
		public int side;
		public float legRadius;
	}

	/// Curves and crossings: the long lines' final shapes, decided whole before they are cut into the cells they cross
	/// (docs/world-plan.md: lines first, then the intersections found, typed and claimed). Rivers are joined from their
	/// stretches into whole courses, source to mouth or confluence, and rounded by corner cutting. Railways are
	/// smoothed until no curve is tighter than their kind allows, never straying further than a set distance from the
	/// cells they were routed through, and their track's height carried along. Railways sharing cells share one
	/// corridor: the lines are first merged into one network, each stretch between stations and junctions smoothed once
	/// (a main line if any main line uses it), with a junction where lines part out in the country. Then every place
	/// two corridors meet is found and typed: a bridge where a railway crosses a river, a grade crossing where two
	/// railways cross, a confluence where rivers join; each claims its ground
	public class WorldCorridors
	{
		private const int Magic = 0x52575049; // "IWPR"
		private const int Version = 3;

		public readonly CorridorSettings Settings;
		public readonly Corridor[] Corridors;
		public readonly Node[] Nodes;

		/// What laying out the railways did, for the report: stretches that could only be joined by a loop, links merged
		public int Looped, MergedLinks;
		public string LoopNotes = "";

		/// What standing over the lakes asked of the lines, for reading (not saved)
		public string LakeNotes = "";

		public WorldCorridors(CorridorSettings settings, Corridor[] corridors, Node[] nodes)
		{
			Settings = settings;
			Corridors = corridors;
			Nodes = nodes;
		}

		public static bool IsRailway(ClaimKind kind) => kind == ClaimKind.MainLine || kind == ClaimKind.BranchLine;

		public static WorldCorridors Shape(WorldCells cells, WorldRivers rivers, WorldRoutes routes, WorldSettlements settlements, CorridorSettings settings,
			RiverCourse[] gridRivers = null, System.Func<Vector3, float> railGround = null, System.Func<Vector3, float> railLake = null,
			System.Func<Vector3, Vector3> railMeeting = null, System.Func<Vector3, float> railBare = null, System.Func<Vector3, float> railMostOff = null, float channelDepth = 2)
		{
			List<Corridor> corridors = new List<Corridor>();
			corridors.AddRange(gridRivers != null ? GridCourses(gridRivers, cells, settings) : RiverCourses(cells, rivers, settings));
			List<Node> junctions = new List<Node>();
			int looped = 0, merged = 0;
			string notes = "";
			string lakeNotes = "";
			List<RailAlignment.RiverCrossing> riverCrossings = new List<RailAlignment.RiverCrossing>();
			if (routes != null)
			{
				corridors.AddRange(RailNetwork(cells, routes, settlements, settings));
				KeepRailwaysOffRivers(corridors, settings);
				RailAlignment.Result aligned = RailAlignment.Align(corridors, settings, at => settlements.SettlementOf[cells.CellAt(at)] >= 0, railGround, railLake, railMeeting, railBare,
					routes.Settings.TunnelFrom, railMostOff, channelDepth);
				riverCrossings = aligned.RiverCrossings;
				junctions.AddRange(aligned.Junctions);
				junctions.AddRange(aligned.Turnouts);
				looped = aligned.Looped;
				merged = aligned.Merged;
				notes = aligned.Notes;
				lakeNotes = aligned.Lifted > 0 ? $"; {aligned.Lifted} stretches lifted for lakes' rims, by up to {aligned.MostLifted:F0} m at {aligned.MostLiftedAt}" : "";
				lakeNotes += aligned.Raised > 0 ? $"; {aligned.Raised} nodes raised for them, by up to {aligned.MostRaised:F0} m at {aligned.MostRaisedAt}" : "";
				lakeNotes += aligned.HeldDown > 0 ? $"; {aligned.HeldDown} nodes held below what their lakes asked" : "";
				lakeNotes += aligned.PastBand > 0 ? $"; {aligned.PastBand} nodes moved off their ground by a climb past a rack's limit, up to {aligned.MostPastBand:F0} m further at {aligned.MostPastBandAt}" : "";
				lakeNotes += RiverNotes(aligned);
			}
			List<Node> nodes = FindCrossings(corridors, cells, settlements, settings);
			// Each railway's crossing of a river is what the line's fitting made it: a bridge, a culvert or a trough over it
			foreach (Node node in nodes)
			{
				if (node.kind != NodeKind.Bridge)
				{
					continue;
				}
				RailAlignment.RiverCrossing nearest = null;
				foreach (RailAlignment.RiverCrossing crossing in riverCrossings)
				{
					if ((crossing.At - node.centre).sqrMagnitude < 4 && (nearest == null || (crossing.At - node.centre).sqrMagnitude < (nearest.At - node.centre).sqrMagnitude))
					{
						nearest = crossing;
					}
				}
				node.kind = nearest == null ? NodeKind.Bridge : nearest.Kind switch
				{
					RailAlignment.RiverCrossingKind.Culvert => NodeKind.Culvert,
					RailAlignment.RiverCrossingKind.Bridge => NodeKind.Bridge,
					_ => NodeKind.Aqueduct,
				};
			}
			nodes.AddRange(junctions);
			if (gridRivers != null)
			{
				nodes.AddRange(Springs(gridRivers, cells));
			}
			return new WorldCorridors(settings, corridors.ToArray(), nodes.ToArray()) { Looped = looped, MergedLinks = merged, LoopNotes = notes, LakeNotes = lakeNotes };
		}

		/// The railways merged into one network over the cells: every step any line takes is one edge, a main line's if
		/// any main line takes it, the track's height in each cell the mean of the lines through it. Stretches run between
		/// the network's nodes (stations, and cells where lines part) and each is smoothed once; where lines part out in
		/// the country there is a junction
		private static List<Corridor> RailNetwork(WorldCells cells, WorldRoutes routes, WorldSettlements settlements, CorridorSettings settings)
		{
			Dictionary<int, HashSet<int>> links = new Dictionary<int, HashSet<int>>();
			HashSet<(int, int)> mainSteps = new HashSet<(int, int)>();
			Dictionary<int, (float sum, int count)> heights = new Dictionary<int, (float, int)>();
			Dictionary<(int, int), float> stepGrades = new Dictionary<(int, int), float>();
			HashSet<int> stations = new HashSet<int>();
			foreach (Route route in routes.Routes)
			{
				stations.Add(route.cells[0]);
				stations.Add(route.cells[route.cells.Length - 1]);
				for (int i = 0; i < route.cells.Length; i++)
				{
					int c = route.cells[i];
					heights[c] = heights.TryGetValue(c, out (float sum, int count) h) ? (h.sum + route.track[i], h.count + 1) : (route.track[i], 1);
					if (i == 0)
					{
						continue;
					}
					int b = route.cells[i - 1];
					(links.TryGetValue(c, out HashSet<int> lc) ? lc : links[c] = new HashSet<int>()).Add(b);
					(links.TryGetValue(b, out HashSet<int> lb) ? lb : links[b] = new HashSet<int>()).Add(c);
					(int, int) step = (Mathf.Min(b, c), Mathf.Max(b, c));
					stepGrades[step] = Mathf.Max(route.grade, stepGrades.TryGetValue(step, out float already) ? already : 0);
					if (route.main)
					{
						mainSteps.Add(step);
					}
				}
			}

			bool IsNode(int c) => stations.Contains(c) || links[c].Count != 2;
			List<Corridor> corridors = new List<Corridor>();
			HashSet<(int, int)> walked = new HashSet<(int, int)>();
			foreach (int start in links.Keys)
			{
				if (!IsNode(start))
				{
					continue;
				}
				foreach (int first in links[start])
				{
					if (walked.Contains((start, first)))
					{
						continue;
					}
					// Walk the stretch to the next node
					List<int> stretch = new List<int> { start };
					int previous = start;
					int here = first;
					bool main = false;
					float grade = 0;
					while (true)
					{
						walked.Add((previous, here));
						walked.Add((here, previous));
						main |= mainSteps.Contains((Mathf.Min(previous, here), Mathf.Max(previous, here)));
						grade = Mathf.Max(grade, stepGrades[(Mathf.Min(previous, here), Mathf.Max(previous, here))]);
						stretch.Add(here);
						if (IsNode(here))
						{
							break;
						}
						int next = -1;
						foreach (int n in links[here])
						{
							if (n != previous)
							{
								next = n;
							}
						}
						previous = here;
						here = next;
					}
					List<Vector3> path = new List<Vector3>();
					List<float> track = new List<float>();
					foreach (int c in stretch)
					{
						path.Add(cells.Seeds[c]);
						track.Add(heights[c].sum / heights[c].count);
					}
					Corridor railway = Railway(path, track, main, routes.Settings, settings);
					railway.grade = grade;
					railway.startStation = stations.Contains(stretch[0]);
					railway.endStation = stations.Contains(stretch[stretch.Count - 1]);
					corridors.Add(railway);
				}
			}
			return corridors;
		}

		/// The rivers as whole courses: from each source (or each confluence) down to where the river ends or joins
		/// another, each course rounded by corner cutting with its ends held
		private static List<Corridor> RiverCourses(WorldCells cells, WorldRivers rivers, CorridorSettings settings)
		{
			int count = cells.Count;
			int[] feeders = new int[count];
			for (int c = 0; c < count; c++)
			{
				if (rivers.IsRiver(c))
				{
					feeders[rivers.Downstream[c]]++;
				}
			}
			List<Corridor> courses = new List<Corridor>();
			for (int c = 0; c < count; c++)
			{
				// A course starts at a river cell nothing feeds (a source) or where two or more join (below a confluence)
				if (!rivers.IsRiver(c) || feeders[c] == 1)
				{
					continue;
				}
				List<Vector3> points = new List<Vector3>();
				List<float> widths = new List<float>();
				int here = c;
				while (true)
				{
					points.Add(cells.Seeds[here]);
					widths.Add(rivers.IsRiver(here) ? rivers.Width(here) : widths[widths.Count - 1]);
					int next = rivers.Downstream[here];
					if (!rivers.IsRiver(here) || next < 0)
					{
						break;
					}
					// Stop at the next confluence (it starts its own course) or where the river leaves the river cells
					if (feeders[next] != 1 || !rivers.IsRiver(next))
					{
						points.Add(cells.Seeds[next]);
						widths.Add(rivers.IsRiver(next) ? rivers.Width(next) : widths[widths.Count - 1]);
						break;
					}
					here = next;
				}
				if (points.Count < 2)
				{
					continue;
				}
				Round(points, widths, settings.RiverRounding);
				Resample(points, widths, null, settings.Spacing, out Vector3[] p, out float[] w, out float[] _);
				courses.Add(new Corridor { kind = ClaimKind.River, points = p, widths = w });
			}
			return courses;
		}

		/// The rivers traced on the height grid (WorldLakes), each rounded by corner cutting and resampled as the cells'
		/// courses are, onto the cells' base surface
		private static List<Corridor> GridCourses(RiverCourse[] gridRivers, WorldCells cells, CorridorSettings settings)
		{
			float seedRadius = cells.Seeds[0].magnitude;
			List<Corridor> courses = new List<Corridor>();
			foreach (RiverCourse course in gridRivers)
			{
				List<Vector3> points = new List<Vector3>(course.points.Length);
				foreach (Vector3 p in course.points)
				{
					points.Add(p.normalized * seedRadius);
				}
				List<float> widths = new List<float>(course.widths);
				Round(points, widths, settings.RiverRounding);
				Resample(points, widths, null, settings.Spacing, out Vector3[] p2, out float[] w, out float[] _);
				if (p2.Length >= 2)
				{
					courses.Add(new Corridor { kind = ClaimKind.River, points = p2, widths = w });
				}
			}
			return courses;
		}

		/// Where each river traced on the grid rises, on the cells' base surface
		private static IEnumerable<Node> Springs(RiverCourse[] gridRivers, WorldCells cells)
		{
			float seedRadius = cells.Seeds[0].magnitude;
			foreach (RiverCourse course in gridRivers)
			{
				if (course.spring && course.points.Length >= 2)
				{
					yield return new Node { kind = NodeKind.Spring, centre = course.points[0].normalized * seedRadius, radius = SpringRadius, first = -1, second = -1 };
				}
			}
		}

		/// The ground a spring keeps round it (m), for its rocks
		private const float SpringRadius = 4;

		/// Chaikin's corner cutting: each pass replaces every corner by two points a quarter of the way along its sides,
		/// the ends held, back on the sphere
		private static void Round(List<Vector3> points, List<float> widths, int passes)
		{
			float radius = points[0].magnitude;
			for (int pass = 0; pass < passes; pass++)
			{
				List<Vector3> p = new List<Vector3> { points[0] };
				List<float> w = new List<float> { widths[0] };
				for (int i = 0; i < points.Count - 1; i++)
				{
					p.Add(Vector3.Lerp(points[i], points[i + 1], 0.25f).normalized * radius);
					p.Add(Vector3.Lerp(points[i], points[i + 1], 0.75f).normalized * radius);
					w.Add(Mathf.Lerp(widths[i], widths[i + 1], 0.25f));
					w.Add(Mathf.Lerp(widths[i], widths[i + 1], 0.75f));
				}
				p.Add(points[points.Count - 1]);
				w.Add(widths[widths.Count - 1]);
				points.Clear();
				points.AddRange(p);
				widths.Clear();
				widths.AddRange(w);
			}
		}

		/// Points evenly spaced along a polyline, the widths (and track heights) carried along
		private static void Resample(List<Vector3> points, List<float> widths, List<float> track, float spacing, out Vector3[] p, out float[] w, out float[] t)
		{
			float radius = points[0].magnitude;
			float[] along = new float[points.Count];
			for (int i = 1; i < points.Count; i++)
			{
				along[i] = along[i - 1] + Vector3.Distance(points[i - 1], points[i]);
			}
			float total = along[points.Count - 1];
			int n = Mathf.Max(2, Mathf.CeilToInt(total / spacing) + 1);
			p = new Vector3[n];
			w = new float[n];
			t = track != null ? new float[n] : null;
			int segment = 0;
			for (int k = 0; k < n; k++)
			{
				float d = total * k / (n - 1);
				while (segment < points.Count - 2 && along[segment + 1] < d)
				{
					segment++;
				}
				float length = Mathf.Max(1e-6f, along[segment + 1] - along[segment]);
				float f = Mathf.Clamp01((d - along[segment]) / length);
				p[k] = Vector3.Lerp(points[segment], points[segment + 1], f).normalized * radius;
				w[k] = Mathf.Lerp(widths[segment], widths[segment + 1], f);
				if (t != null)
				{
					t[k] = Mathf.Lerp(track[segment], track[segment + 1], f);
				}
			}
		}

		/// A railway as a curve: its cells' path resampled, then smoothed pass by pass (each point drawn toward its
		/// neighbours' middle) while any curve is tighter than the kind allows, no point straying further than the limit
		/// from the path it was routed along; the track's height carried with it
		private static Corridor Railway(List<Vector3> path, List<float> track, bool main, RouteSettings routeSettings, CorridorSettings settings)
		{
			List<float> widths = new List<float>();
			float width = main ? routeSettings.MainWidth : routeSettings.BranchWidth;
			foreach (Vector3 _ in path)
			{
				widths.Add(width);
			}
			Resample(path, widths, track, settings.Spacing, out Vector3[] p, out float[] w, out float[] t);
			Vector3[] original = (Vector3[])p.Clone();
			float radius = p[0].magnitude;
			float tightest = main ? settings.MainRadius : settings.BranchRadius;
			for (int pass = 0; pass < 400; pass++)
			{
				if (TightestCurve(p) >= tightest)
				{
					break;
				}
				Vector3[] next = (Vector3[])p.Clone();
				for (int i = 1; i < p.Length - 1; i++)
				{
					Vector3 moved = Vector3.Lerp(p[i], (p[i - 1] + p[i + 1]) / 2, 0.5f).normalized * radius;
					// Held near its own stretch of the routed path
					Vector3 offset = moved - original[i];
					if (offset.magnitude > settings.MaxStray)
					{
						moved = (original[i] + offset.normalized * settings.MaxStray).normalized * radius;
					}
					next[i] = moved;
				}
				p = next;
			}
			return new Corridor { kind = main ? ClaimKind.MainLine : ClaimKind.BranchLine, points = p, widths = w, track = t };
		}

		/// A river's segments near a point, found through a coarse grid of boxes
		private class RiverIndex
		{
			private readonly List<Corridor> corridors;
			private readonly Dictionary<(int, int, int), List<(int corridor, int segment)>> boxes = new Dictionary<(int, int, int), List<(int, int)>>();
			private const float Box = 60;

			public RiverIndex(List<Corridor> corridors)
			{
				this.corridors = corridors;
				for (int k = 0; k < corridors.Count; k++)
				{
					if (corridors[k].kind != ClaimKind.River)
					{
						continue;
					}
					Vector3[] p = corridors[k].points;
					for (int s = 0; s < p.Length - 1; s++)
					{
						(int, int, int) key = Key((p[s] + p[s + 1]) / 2);
						if (!boxes.TryGetValue(key, out List<(int, int)> list))
						{
							list = new List<(int, int)>();
							boxes[key] = list;
						}
						list.Add((k, s));
					}
				}
			}

			private static (int, int, int) Key(Vector3 p) => (Mathf.FloorToInt(p.x / Box), Mathf.FloorToInt(p.y / Box), Mathf.FloorToInt(p.z / Box));

			/// The nearest river to a point within the boxes round it: the closest point on it, its half width there and
			/// the direction it flows
			public bool Nearest(Vector3 point, out Vector3 closest, out float halfWidth, out Vector3 along)
			{
				closest = Vector3.zero;
				halfWidth = 0;
				along = Vector3.zero;
				float best = float.PositiveInfinity;
				(int x, int y, int z) = Key(point);
				for (int i = x - 1; i <= x + 1; i++)
				{
					for (int j = y - 1; j <= y + 1; j++)
					{
						for (int k = z - 1; k <= z + 1; k++)
						{
							if (!boxes.TryGetValue((i, j, k), out List<(int corridor, int segment)> list))
							{
								continue;
							}
							foreach ((int c, int s) in list)
							{
								Corridor river = corridors[c];
								Vector3 a = river.points[s];
								Vector3 ab = river.points[s + 1] - a;
								float t = Mathf.Clamp01(Vector3.Dot(point - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
								Vector3 q = a + ab * t;
								float d = (q - point).sqrMagnitude;
								if (d < best)
								{
									best = d;
									closest = q;
									halfWidth = Mathf.Lerp(river.widths[s], river.widths[s + 1], t) / 2;
									along = ab.normalized;
								}
							}
						}
					}
				}
				return !float.IsPositiveInfinity(best);
			}
		}

		/// A later layer keeps clear of an earlier one's ground (docs/world-plan.md): railways run beside rivers, not on
		/// them. Where a line truly crosses a river it stays (a bridge); everywhere else each point closer to a river than
		/// both widths and the clearance is pushed out to the bank it is on, stations too (each moved once, so every line
		/// meeting there still meets), then the line is drawn smooth again; repeated until nothing moves
		private static void KeepRailwaysOffRivers(List<Corridor> corridors, CorridorSettings settings)
		{
			RiverIndex rivers = new RiverIndex(corridors);
			List<Corridor> railways = corridors.FindAll(c => IsRailway(c.kind));

			// The true crossings, where a line goes from one bank to the other: left as they are, for the bridges
			List<Vector3> crossings = new List<Vector3>();
			foreach (Corridor railway in railways)
			{
				foreach (Corridor river in corridors)
				{
					if (river.kind != ClaimKind.River)
					{
						continue;
					}
					for (int i = 0; i < railway.points.Length - 1; i++)
					{
						for (int j = 0; j < river.points.Length - 1; j++)
						{
							if ((railway.points[i] - river.points[j]).sqrMagnitude > 400 * 400)
							{
								j += 20;
								continue;
							}
							if (Cross(railway.points[i], railway.points[i + 1], river.points[j], river.points[j + 1], out Vector3 at))
							{
								crossings.Add(at);
							}
						}
					}
				}
			}
			bool NearCrossing(Vector3 p, float reach)
			{
				foreach (Vector3 c in crossings)
				{
					if ((c - p).sqrMagnitude < reach * reach)
					{
						return true;
					}
				}
				return false;
			}

			// Where a point must be to clear the river beside it, or the point itself when it is clear
			Vector3 Cleared(Vector3 point, float railHalf, Vector3 sideHint)
			{
				if (!rivers.Nearest(point, out Vector3 closest, out float riverHalf, out Vector3 along))
				{
					return point;
				}
				float needed = riverHalf + railHalf + settings.RiverClearance;
				Vector3 away = point - closest;
				if (away.magnitude >= needed)
				{
					return point;
				}
				Vector3 up = point.normalized;
				Vector3 normal = Vector3.Cross(up, along).normalized;
				float side = Vector3.Dot(away, normal);
				if (Mathf.Abs(side) < 0.5f)
				{
					side = Vector3.Dot(sideHint, normal);
				}
				float radius = point.magnitude;
				return (closest + normal * (side >= 0 ? needed : -needed)).normalized * radius;
			}

			// Stations first: each end shared by several lines is moved once, to the bank its lines mostly leave by
			Dictionary<Vector3, Vector3> movedEnds = new Dictionary<Vector3, Vector3>();
			foreach (Corridor railway in railways)
			{
				foreach (int end in new[] { 0, railway.points.Length - 1 })
				{
					Vector3 at = railway.points[end];
					if (movedEnds.ContainsKey(at))
					{
						continue;
					}
					Vector3 leaving = Vector3.zero;
					foreach (Corridor other in railways)
					{
						if (other.points[0] == at)
						{
							leaving += other.points[Mathf.Min(5, other.points.Length - 1)] - at;
						}
						else if (other.points[other.points.Length - 1] == at)
						{
							leaving += other.points[Mathf.Max(0, other.points.Length - 6)] - at;
						}
					}
					movedEnds[at] = Cleared(at, railway.widths[end] / 2, leaving);
				}
			}
			foreach (Corridor railway in railways)
			{
				railway.points[0] = movedEnds[railway.points[0]];
				railway.points[railway.points.Length - 1] = movedEnds[railway.points[railway.points.Length - 1]];
			}

			// Then the lines: pushed out, drawn smooth, again until nothing moves
			for (int pass = 0; pass < 30; pass++)
			{
				float moved = 0;
				foreach (Corridor railway in railways)
				{
					Vector3[] p = railway.points;
					float radius = p[0].magnitude;
					for (int i = 1; i < p.Length - 1; i++)
					{
						float half = railway.widths[i] / 2;
						if (NearCrossing(p[i], half + settings.BridgeApproach + 20))
						{
							continue;
						}
						Vector3 cleared = Cleared(p[i], half, p[i] - p[i - 1] + (p[i + 1] - p[i]));
						moved = Mathf.Max(moved, Vector3.Distance(cleared, p[i]));
						p[i] = cleared;
					}
					// A light smoothing pass, so the pushed stretch rejoins the line without a kink
					Vector3[] next = (Vector3[])p.Clone();
					for (int i = 1; i < p.Length - 1; i++)
					{
						next[i] = Vector3.Lerp(p[i], (p[i - 1] + p[i + 1]) / 2, 0.3f).normalized * radius;
					}
					System.Array.Copy(next, p, p.Length);
				}
				if (moved < 0.05f)
				{
					break;
				}
			}
			// A last push, so the smoothing leaves nothing on a bank
			foreach (Corridor railway in railways)
			{
				Vector3[] p = railway.points;
				for (int i = 1; i < p.Length - 1; i++)
				{
					if (!NearCrossing(p[i], railway.widths[i] / 2 + settings.BridgeApproach + 20))
					{
						p[i] = Cleared(p[i], railway.widths[i] / 2, p[i + 1] - p[i - 1]);
					}
				}
			}
		}

		/// The tightest radius along a curve (m): the circle through each point and the ones three either side. Next-door
		/// points 10 m apart on a 6 km sphere round to a sagitta too small to measure in single precision
		public static float TightestCurve(Vector3[] points)
		{
			float tightest = float.PositiveInfinity;
			int reach = Mathf.Min(3, (points.Length - 1) / 2);
			for (int i = reach; reach > 0 && i < points.Length - reach; i++)
			{
				tightest = Mathf.Min(tightest, CurveRadius(points[i - reach], points[i], points[i + reach]));
			}
			return tightest;
		}

		/// The radius of the circle through three points (infinite when they are in a line)
		public static float CurveRadius(Vector3 a, Vector3 b, Vector3 c)
		{
			float ab = Vector3.Distance(a, b);
			float bc = Vector3.Distance(b, c);
			float ca = Vector3.Distance(c, a);
			float area2 = Vector3.Cross(b - a, c - a).magnitude;
			return area2 < 1e-6f ? float.PositiveInfinity : ab * bc * ca / (2 * area2);
		}

		/// Every place two corridors meet, typed: segments are bucketed by cell, and each pair near enough is tested
		private static List<Node> FindCrossings(List<Corridor> corridors, WorldCells cells, WorldSettlements settlements, CorridorSettings settings)
		{
			List<Node> nodes = new List<Node>();
			Dictionary<int, List<(int corridor, int segment)>> byCell = new Dictionary<int, List<(int, int)>>();
			for (int k = 0; k < corridors.Count; k++)
			{
				Vector3[] p = corridors[k].points;
				for (int s = 0; s < p.Length - 1; s++)
				{
					int cell = cells.CellAt((p[s] + p[s + 1]) / 2);
					if (!byCell.TryGetValue(cell, out List<(int, int)> list))
					{
						list = new List<(int, int)>();
						byCell[cell] = list;
					}
					list.Add((k, s));
				}
			}

			// Each pair of segments once (a bucket's neighbours overlap the next bucket's)
			HashSet<(int, int, int, int)> seen = new HashSet<(int, int, int, int)>();
			foreach (KeyValuePair<int, List<(int corridor, int segment)>> bucket in byCell)
			{
				// Segments in this cell against those in this cell and its neighbours
				List<(int corridor, int segment)> near = new List<(int, int)>(bucket.Value);
				for (int n = 0; n < cells.CornerCount(bucket.Key); n++)
				{
					if (byCell.TryGetValue(cells.Neighbour(bucket.Key, n), out List<(int, int)> more))
					{
						near.AddRange(more);
					}
				}
				foreach ((int a, int sa) in bucket.Value)
				{
					foreach ((int b, int sb) in near)
					{
						if (b <= a)
						{
							continue;
						}
						if (!seen.Add((a, sa, b, sb)))
						{
							continue;
						}
						Corridor ca = corridors[a];
						Corridor cb = corridors[b];
						if (!Cross(ca.points[sa], ca.points[sa + 1], cb.points[sb], cb.points[sb + 1], out Vector3 at))
						{
							continue;
						}
						Node node = Type(ca, cb, a, b, at, sa, sb, cells, settlements, settings);
						if (node != null)
						{
							nodes.Add(node);
						}
					}
				}
			}

			// Confluences: a river course's end lying on another course
			for (int a = 0; a < corridors.Count; a++)
			{
				if (corridors[a].kind != ClaimKind.River)
				{
					continue;
				}
				Vector3 end = corridors[a].points[corridors[a].points.Length - 1];
				for (int b = 0; b < corridors.Count; b++)
				{
					if (b == a || corridors[b].kind != ClaimKind.River)
					{
						continue;
					}
					Vector3 start = corridors[b].points[0];
					if (Vector3.Distance(end, start) < 1)
					{
						nodes.Add(new Node { kind = NodeKind.Confluence, centre = end, radius = corridors[b].widths[0], first = a, second = b });
						break;
					}
				}
			}
			return nodes;
		}

		/// How the railways cross the rivers, for reading
		private static string RiverNotes(RailAlignment.Result aligned)
		{
			int[] counts = new int[4];
			foreach (RailAlignment.RiverCrossing crossing in aligned.RiverCrossings)
			{
				counts[(int)crossing.Kind]++;
			}
			string notes = $"; rivers crossed by {counts[0]} culverts, {counts[1]} bridges, {counts[2]} troughs and {counts[3]} tunnels";
			return notes + (aligned.RiversUnresolved > 0 ? $" ({aligned.RiversUnresolved} held by their lines' ends, neither over nor under at their grade: on a low culvert, or a deck)" : "");
		}

		/// What a meeting of two corridors is, or null for none worth a node (railways meeting in a town meet at its
		/// station; rivers crossing each other only ever join)
		private static Node Type(Corridor a, Corridor b, int ia, int ib, Vector3 at, int sa, int sb, WorldCells cells, WorldSettlements settlements,
			CorridorSettings settings)
		{
			bool railA = IsRailway(a.kind);
			bool railB = IsRailway(b.kind);
			if (railA != railB)
			{
				Corridor river = railA ? b : a;
				int segment = railA ? sb : sa;
				float width = (river.widths[segment] + river.widths[segment + 1]) / 2;
				return new Node { kind = NodeKind.Bridge, centre = at, radius = width / 2 + settings.BridgeApproach, first = ia, second = ib };
			}
			if (railA && railB)
			{
				if (settlements.SettlementOf[cells.CellAt(at)] >= 0 || InThroat(a, b, at, settings.JunctionRadius * 6))
				{
					return null;
				}
				return new Node { kind = NodeKind.GradeCrossing, centre = at, radius = settings.GradeCrossingRadius, first = ia, second = ib };
			}
			return null;
		}

		/// Whether a crossing of two railways lies within a reach of an end they share: their station or junction's
		/// throat, where stretches leaving the same node may swap sides, part of that node rather than a crossing
		private static bool InThroat(Corridor a, Corridor b, Vector3 at, float reach)
		{
			foreach (Vector3 ea in new[] { a.points[0], a.points[a.points.Length - 1] })
			{
				foreach (Vector3 eb in new[] { b.points[0], b.points[b.points.Length - 1] })
				{
					if (Vector3.Distance(ea, eb) < 1 && Vector3.Distance(ea, at) < reach)
					{
						return true;
					}
				}
			}
			return false;
		}

		/// Whether two short segments on the sphere cross, and where: in the tangent plane at their middle
		public static bool Cross(Vector3 a0, Vector3 a1, Vector3 b0, Vector3 b1, out Vector3 at)
		{
			at = Vector3.zero;
			Vector3 mid = (a0 + a1 + b0 + b1) / 4;
			Vector3 up = mid.normalized;
			Vector3 east = Vector3.Cross(Mathf.Abs(up.y) < 0.9f ? Vector3.up : Vector3.right, up).normalized;
			Vector3 north = Vector3.Cross(up, east);
			Vector2 P(Vector3 v) => new Vector2(Vector3.Dot(v - mid, east), Vector3.Dot(v - mid, north));
			Vector2 p = P(a0);
			Vector2 r = P(a1) - p;
			Vector2 q = P(b0);
			Vector2 s = P(b1) - q;
			float denominator = r.x * s.y - r.y * s.x;
			if (Mathf.Abs(denominator) < 1e-9f)
			{
				return false;
			}
			Vector2 qp = q - p;
			float t = (qp.x * s.y - qp.y * s.x) / denominator;
			float u = (qp.x * r.y - qp.y * r.x) / denominator;
			if (t < 0 || t > 1 || u < 0 || u > 1)
			{
				return false;
			}
			at = Vector3.Lerp(a0, a1, t).normalized * a0.magnitude;
			return true;
		}

		/// How many nodes of each kind, in NodeKind's order
		public int[] Counts()
		{
			int[] counts = new int[System.Enum.GetValues(typeof(NodeKind)).Length];
			foreach (Node node in Nodes)
			{
				counts[(int)node.kind]++;
			}
			return counts;
		}

		public byte[] ToBytes()
		{
			using MemoryStream stream = new MemoryStream();
			using BinaryWriter writer = new BinaryWriter(stream);
			writer.Write(Magic);
			writer.Write(Version);
			writer.Write(JsonUtility.ToJson(Settings));
			writer.Write(Looped);
			writer.Write(MergedLinks);
			writer.Write(LoopNotes);
			writer.Write(Corridors.Length);
			foreach (Corridor corridor in Corridors)
			{
				writer.Write((byte)corridor.kind);
				writer.Write(corridor.track != null);
				writer.Write(corridor.grade);
				writer.Write(corridor.startStation);
				writer.Write(corridor.endStation);
				writer.Write(corridor.startClear);
				writer.Write(corridor.endClear);
				writer.Write(corridor.points.Length);
				for (int i = 0; i < corridor.points.Length; i++)
				{
					writer.Write(corridor.points[i].x);
					writer.Write(corridor.points[i].y);
					writer.Write(corridor.points[i].z);
					writer.Write(corridor.widths[i]);
					if (corridor.track != null)
					{
						writer.Write(corridor.track[i]);
					}
				}
			}
			writer.Write(Nodes.Length);
			foreach (Node node in Nodes)
			{
				writer.Write((byte)node.kind);
				writer.Write(node.centre.x);
				writer.Write(node.centre.y);
				writer.Write(node.centre.z);
				writer.Write(node.radius);
				writer.Write(node.first);
				writer.Write(node.second);
				writer.Write(node.along.x);
				writer.Write(node.along.y);
				writer.Write(node.along.z);
				writer.Write(node.level);
				writer.Write(node.side);
				writer.Write(node.legRadius);
			}
			writer.Flush();
			return stream.ToArray();
		}

		public static WorldCorridors FromBytes(byte[] bytes)
		{
			using MemoryStream stream = new MemoryStream(bytes);
			using BinaryReader reader = new BinaryReader(stream);
			if (reader.ReadInt32() != Magic)
			{
				throw new InvalidDataException("not a world corridors file");
			}
			int version = reader.ReadInt32();
			if (version != Version)
			{
				throw new InvalidDataException($"world corridors version {version}, expected {Version}: shape them again");
			}
			CorridorSettings settings = JsonUtility.FromJson<CorridorSettings>(reader.ReadString());
			int looped = reader.ReadInt32();
			int merged = reader.ReadInt32();
			string notes = reader.ReadString();
			Corridor[] corridors = new Corridor[reader.ReadInt32()];
			for (int k = 0; k < corridors.Length; k++)
			{
				Corridor corridor = new Corridor { kind = (ClaimKind)reader.ReadByte() };
				bool hasTrack = reader.ReadBoolean();
				corridor.grade = reader.ReadSingle();
				corridor.startStation = reader.ReadBoolean();
				corridor.endStation = reader.ReadBoolean();
				corridor.startClear = reader.ReadSingle();
				corridor.endClear = reader.ReadSingle();
				int n = reader.ReadInt32();
				corridor.points = new Vector3[n];
				corridor.widths = new float[n];
				corridor.track = hasTrack ? new float[n] : null;
				for (int i = 0; i < n; i++)
				{
					corridor.points[i] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
					corridor.widths[i] = reader.ReadSingle();
					if (hasTrack)
					{
						corridor.track[i] = reader.ReadSingle();
					}
				}
				corridors[k] = corridor;
			}
			Node[] nodes = new Node[reader.ReadInt32()];
			for (int i = 0; i < nodes.Length; i++)
			{
				nodes[i] = new Node
				{
					kind = (NodeKind)reader.ReadByte(), centre = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle()), radius = reader.ReadSingle(),
					first = reader.ReadInt32(), second = reader.ReadInt32(), along = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle()), level = reader.ReadSingle(),
					side = reader.ReadInt32(), legRadius = reader.ReadSingle(),
				};
			}
			return new WorldCorridors(settings, corridors, nodes) { Looped = looped, MergedLinks = merged, LoopNotes = notes };
		}
	}
}
