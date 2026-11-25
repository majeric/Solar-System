using System.Collections.Generic;
using Layout;
using UnityEngine;

namespace DualContour
{
	/// A river's course, smoothed: where each station stands (a direction from the planet's middle), its bed's height
	/// and half width (m), and how far along it is (m)
	public class RiverCourse
	{
		public Vector3[] directions;
		public float[] bed;
		public float[] half;
		public float[] along;

		/// Stations whose water is a lake's: the river held at the lake's level where it runs in or out, so the lake's
		/// own water is what is drawn there
		public bool[] inLake;

		/// Stations in a lake or within a bank's reach of one
		public bool[] byLake;
	}

	/// A railway as the layout planned it: where each of its points stands (a direction from the planet's middle), its
	/// track's height there (m), and what it is at that point: in a bore, in the open on the ground (a cutting where
	/// the ground stands over it, an embankment where it lies under), or carried over the ground on something not
	/// built here yet (a viaduct, a bridge, a deck over a lane)
	public class RailCourse
	{
		public int corridor;
		public Vector3[] directions;
		public float[] track;
		public float[] half;
		public bool[] bore;
		public bool[] open;
	}

	/// A length of a bore's lining: the points of the track it follows (the body's metres), a few at a time, each
	/// length ending on the point the next begins on
	public class BoreRun
	{
		public long key;
		public string label;
		public Vector3[] points;
		public Vector3 middle;

		/// Track in the open (ballast, sleepers, rails and masts: the layout's Rail Track) and not a bore's lining
		public bool track;
	}

	/// A building of a village, a town or a city as the cell's plan has it, standing on its plot
	public class PlannedBuilding
	{
		public int cell;
		public CellFeature feature;
		public bool village;

		/// A model of one graph (a farm's building, a greenhouse), not composed of a kit's parts
		public bool whole;

		/// Where its foot's middle stands, in the body's metres, and how it is turned
		public Vector3 at, forward, up;

		/// Whether the ground comes up to its floor all round its foot (GroundShapes.Levelled), so it needs no foundation
		/// to reach down to it (Majeric, 2026-11-23: "minimize the foundations on buildings by gently flattening their footprint")
		public bool levelled;

		/// Its number among its plan's features: its label, its variant and its seeds hang on it (LayoutEdges.FeatureKey)
		public int index;

		/// Something that stands on the ground as it is, with no plot of its own: a tree, a signpost, a patch of crop, a
		/// wild plant. Its foot is asked of the finished ground (GroundShapes.Stand)
		public bool planted;

		/// A run of hedge, wall or fence along a cell's edge or a field's (LayoutEdges.Prepared.pieces), and nothing else:
		/// its name, and its points on the finished ground, in the body's metres (directions until GroundShapes.Stand)
		public EdgeKind border;
		public string label;
		public Vector3[] run;

		/// A join tile of the ways (the plan's tiles: a junction's plate, a dead end, a ford's causeway) or a railway's
		/// turnout, and nothing else: its graph, the name its kind is kept under, the key of its bake where its look has
		/// one, and what its graph is given
		public CellTile tile;
		public CellTurnout turnout;
		public string graph, kit, bake;
		public Dictionary<string, object> inputs;
	}

	/// Where a way crosses a river or a railway, as the layout lays it (LayoutEdges.Prepared.crossings): a bridge from bank
	/// to bank or from rim to rim of a cutting, or a level crossing's panels over the rails
	public class PlannedCrossing
	{
		/// Its cell and its number there, as one number
		public long key;
		public string label;
		public LaneCrossing kind;

		/// Along the way's middle from one end to the other, at the deck's own heights, in the body's metres
		public Vector3[] deck;
		public Vector3 middle;

		/// The way it carries: its whole width and its verge each side (m)
		public float width, verge;

		/// What its graph is given beyond its curve and its width (a kit bridge's style, water, stone and colours)
		public Dictionary<string, object> inputs;
	}

	/// The shapes of a world's ground, read from what the layout has already planned for it: the rivers' courses and
	/// beds (the ground edits' lines) and the settlements' buildings (the cells' plans, completed as the game
	/// completes them). Nothing here plans anything anew.
	public static class GroundShapes
	{
		/// A river's stations are this far apart (m)
		private const float Spacing = 4;

		/// A bed is at least this wide either side of its middle (m): the ground's cells are 2 m, and a narrower bed
		/// than a cell and a half is lost between them, its water with it
		public const float LeastHalf = 1.5f;

		/// A lake's water within this far of a station (m), and the river's water within LakeLevel of its surface (m),
		/// make the station the lake's
		private const float LakeNear = 10, LakeLevel = 0.15f;

		/// A river ending within JoinWithin of another's station joins it, its bed eased down over JoinOver (m)
		private const float JoinWithin = 14, JoinOver = 25;

		/// No banks are made up within this far of a lake's water (m)
		private const float LakeBeside = 30;

		/// Track up to this far over the ground stands on an embankment here (m; Majeric, 2026-11-23, asked how far to
		/// reduce the viaducts: "Banks up to 15 m"). The layout carries anything over RouteSettings.ViaductFrom (6 m) on
		/// a viaduct; this world alone banks it up to here, and the first world is as it was
		public const float BankUpTo = 15;

		/// A lane under the railway keeps its opening: no embankment within this of it along the line, and as far again
		/// as the bank's side would run (m; WorldGroundEdits' own reach for an underpass)
		private const float UnderpassReach = 12;

		/// The railways as cuttings, embankments and bores in the recipe. Which points are in a bore is the ground edits'
		/// (the layout's own decision, WorldTunnels), the track's height the corridors'. A stretch is a bore between two
		/// bore points, and earthworks between two points on the ground, a portal's point among them. On the ground are
		/// the points the layout put there and, of those it carried, the ones under BankUpTo over the ground that it
		/// carried for their height alone: not a river's bridge or a lane's deck, which stay carried, and are left out.
		public static List<RailCourse> Railways(WorldGroundEdits edits, WorldCorridors corridors, GroundRecipe recipe, WorldLanes lanes)
		{
			List<Vector3> underpasses = new List<Vector3>();
			foreach (LaneNode node in lanes != null ? lanes.Nodes : new LaneNode[0])
			{
				if (node.kind == LaneCrossing.UnderBridge)
				{
					underpasses.Add(node.centre);
				}
			}
			float plannedFrom = RouteSettings.Default.ViaductFrom;
			List<RailCourse> railways = new List<RailCourse>();
			for (int k = 0; k < edits.Lines.Length && k < corridors.Corridors.Length; k++)
			{
				LineEdit line = edits.Lines[k];
				Corridor corridor = corridors.Corridors[k];
				if (line == null || !line.railway || line.bore == null || corridor.track == null || corridor.points.Length != line.points.Length || corridor.points.Length < 2)
				{
					continue;
				}
				int n = corridor.points.Length;
				RailCourse course = new RailCourse { corridor = k, directions = new Vector3[n], track = corridor.track, half = line.half, bore = line.bore, open = new bool[n] };
				bool[] ground = new bool[n];
				for (int i = 0; i < n; i++)
				{
					course.directions[i] = corridor.points[i].normalized;
					ground[i] = !float.IsNaN(line.height[i]);
					if (!ground[i] && !line.bore[i])
					{
						// (carried under the layout's own height for a viaduct: a bridge or a deck, which stays)
						Vector3 at = corridor.points[i];
						float offset = corridor.track[i] - recipe.Heights.HeightAt(at);
						float clear = UnderpassReach + offset * GroundRecipe.FillRun;
						ground[i] = offset >= plannedFrom && offset < BankUpTo && !underpasses.Exists(u => (u - at).sqrMagnitude < clear * clear);
					}
					// (a bore's point under thin cover has a height too, its cover's: it is still a bore's)
					course.open[i] = !line.bore[i] && ground[i];
				}
				for (int i = 0; i < n - 1; i++)
				{
					bool bore = line.bore[i] && line.bore[i + 1];
					// (a portal's point is a bore's last, and has the cutting's width: the cutting runs up to it)
					bool cutting = !bore && ground[i] && ground[i + 1];
					if (!bore && !cutting)
					{
						continue;
					}
					recipe.Add(new RailReach
					{
						a = course.directions[i] * (recipe.BaseRadius + corridor.track[i]),
						b = course.directions[i + 1] * (recipe.BaseRadius + corridor.track[i + 1]),
						halfA = Mathf.Max(line.half[i], GroundRecipe.BoreHalf),
						halfB = Mathf.Max(line.half[i + 1], GroundRecipe.BoreHalf),
						bore = bore,
						// (a cutting's end on a bore's point, or a bore's end point with the open beyond it: a mouth)
						headA = cutting ? line.bore[i] : i > 0 && !line.bore[i - 1],
						headB = cutting ? line.bore[i + 1] : i + 2 < n && !line.bore[i + 2],
					});
				}
				railways.Add(course);
			}
			return railways;
		}

		/// The bores' linings, in lengths of at most RunPoints points
		public static List<BoreRun> BoreRuns(List<RailCourse> railways, float radius)
		{
			const int RunPoints = 7;
			List<BoreRun> runs = new List<BoreRun>();
			foreach (RailCourse course in railways)
			{
				int bore = 0;
				for (int i = 0; i < course.bore.Length; i++)
				{
					if (!course.bore[i])
					{
						continue;
					}
					int last = i;
					while (last + 1 < course.bore.Length && course.bore[last + 1])
					{
						last++;
					}
					bore++;
					for (int from = i; from < last; from += RunPoints - 1)
					{
						int to = Mathf.Min(from + RunPoints - 1, last);
						// (a last length of one stretch would be a stub: it takes the one before it too)
						if (last - to == 1)
						{
							to = last;
						}
						Vector3[] points = new Vector3[to - from + 1];
						for (int p = 0; p < points.Length; p++)
						{
							points[p] = course.directions[from + p] * (radius + course.track[from + p]);
						}
						runs.Add(new BoreRun { key = course.corridor * 100000L + from, label = $"Railway {course.corridor} Bore {bore} Lining {from}", points = points, middle = (points[0] + points[points.Length - 1]) / 2 });
						from = to == last ? last : from;
					}
					i = last;
				}
			}
			return runs;
		}

		/// The track in the open, in lengths of at most RunPoints points as the linings are: every stretch between two
		/// points on the ground (a cutting, an embankment, level ground), a bore's last point among them, so the track
		/// runs on into the portal where the lining's own takes over. What is carried (a bridge, a deck, a tall
		/// viaduct) is not here
		public static List<BoreRun> TrackRuns(List<RailCourse> railways, float radius)
		{
			const int RunPoints = 7;
			List<BoreRun> runs = new List<BoreRun>();
			foreach (RailCourse course in railways)
			{
				int n = course.directions.Length, stretch = 0;
				for (int i = 0; i < n - 1; i++)
				{
					if (!Laid(course, i))
					{
						continue;
					}
					int last = i + 1;
					while (last < n - 1 && Laid(course, last))
					{
						last++;
					}
					stretch++;
					for (int from = i; from < last; from += RunPoints - 1)
					{
						int to = Mathf.Min(from + RunPoints - 1, last);
						if (last - to == 1)
						{
							to = last;
						}
						// The track follows the ground's own surface (Majeric, 2026-11-24: "If you look at how paths were originally
						// created they follow the surface geometry of the world"): the bed is cut and made up straight from each
						// point of the line to the next (GroundRecipe.Railed), so the track's points lie along those same
						// straights, a few metres apart, and a curve through them has no room to leave the bed. Through the
						// line's own points alone it dipped under the ballast between them ("The train track is clipping the path")
						List<Vector3> laid = new List<Vector3>();
						for (int p = from; p < to; p++)
						{
							Vector3 a = course.directions[p] * (radius + course.track[p] + TrackLift), b = course.directions[p + 1] * (radius + course.track[p + 1] + TrackLift);
							int steps = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(a, b) / TrackStep));
							for (int k = 0; k < steps; k++)
							{
								laid.Add(Vector3.Lerp(a, b, k / (float)steps));
							}
						}
						laid.Add(course.directions[to] * (radius + course.track[to] + TrackLift));
						Vector3[] points = laid.ToArray();
						runs.Add(new BoreRun
						{
							key = TrackKeys + course.corridor * 100000L + from, label = $"Railway {course.corridor} Track {stretch} from {from}", points = points,
							middle = (points[0] + points[points.Length - 1]) / 2, track = true,
						});
						from = to == last ? last : from;
					}
					i = last - 1;
				}
			}
			return runs;
		}

		/// The track's points are this far apart along the bed at most, and stand this far over it, so the ballast's top
		/// and the ground's are never one surface (m)
		private const float TrackStep = 4, TrackLift = 0.04f;

		/// A track run's key stands this far over any lining's
		private const long TrackKeys = 1L << 40;

		/// Whether the stretch from a point of a railway to the next is track laid on the ground in the open
		private static bool Laid(RailCourse course, int i)
		{
			bool bored = course.bore[i] && course.bore[i + 1];
			return !bored && (course.open[i] || course.bore[i]) && (course.open[i + 1] || course.bore[i + 1]);
		}

		/// The rivers as channels in the recipe, and their courses for the water
		public static List<RiverCourse> Rivers(WorldGroundEdits edits, GroundRecipe recipe, WorldLakes lakes)
		{
			List<RiverCourse> rivers = new List<RiverCourse>();
			List<Vector3> directions = new List<Vector3>();
			List<float> beds = new List<float>(), halves = new List<float>(), alongs = new List<float>();
			foreach (LineEdit line in edits.Lines)
			{
				if (line == null || line.railway || line.points == null || line.points.Length < 2)
				{
					continue;
				}
				directions.Clear();
				beds.Clear();
				halves.Clear();
				alongs.Clear();
				int n = line.points.Length;
				float along = 0;
				for (int i = 0; i < n - 1; i++)
				{
					if (float.IsNaN(line.height[i]) || float.IsNaN(line.height[i + 1]))
					{
						continue;
					}
					Vector3 p0 = line.points[Mathf.Max(i - 1, 0)], p1 = line.points[i], p2 = line.points[i + 1], p3 = line.points[Mathf.Min(i + 2, n - 1)];
					float length = Vector3.Distance(p1, p2);
					int steps = Mathf.Max(1, Mathf.CeilToInt(length / Spacing));
					// (the last stretch's own end too)
					int last = i == n - 2 ? steps : steps - 1;
					for (int s = 0; s <= last; s++)
					{
						float t = s / (float)steps;
						directions.Add(Smooth(p0, p1, p2, p3, t).normalized);
						// The bed and the width go straight from point to point: a curve through them could rise downstream
						beds.Add(Mathf.Lerp(line.height[i], line.height[i + 1], t));
						halves.Add(Mathf.Max(LeastHalf, Mathf.Lerp(line.half[i], line.half[i + 1], t)));
						alongs.Add(along + length * t);
					}
					along += length;
				}
				if (directions.Count < 2)
				{
					continue;
				}

				RiverCourse river = new RiverCourse { directions = directions.ToArray(), bed = beds.ToArray(), half = halves.ToArray(), along = alongs.ToArray() };
				river.inLake = new bool[river.directions.Length];
				river.byLake = new bool[river.directions.Length];
				for (int i = 0; lakes != null && i < river.inLake.Length; i++)
				{
					Vector3 station = river.directions[i] * recipe.BaseRadius;
					float surface = lakes.SurfaceAt(station, LakeNear);
					river.inLake[i] = !float.IsNaN(surface) && Mathf.Abs(river.bed[i] + LayoutRivers.WaterDepth - surface) <= LakeLevel;
					river.byLake[i] = river.inLake[i] || !float.IsNaN(lakes.SurfaceAt(station, LakeBeside));
				}
				rivers.Add(river);
			}

			Join(rivers, recipe.BaseRadius);
			foreach (RiverCourse river in rivers)
			{
				for (int i = 0; i < river.directions.Length - 1; i++)
				{
					recipe.Add(new ChannelReach
					{
						a = river.directions[i] * (recipe.BaseRadius + river.bed[i]),
						b = river.directions[i + 1] * (recipe.BaseRadius + river.bed[i + 1]),
						halfA = river.half[i],
						halfB = river.half[i + 1],
						// (not in a lake or beside one: there the low ground is the lake's own, and its water holds the river's)
						banked = !river.byLake[i] && !river.byLake[i + 1],
					});
				}
			}
			return rivers;
		}

		/// Where a river ends on another, its bed is eased down to that river's over its last JoinOver metres, so the
		/// two waters meet at one level and the tributary's doesn't hang over the deeper cut it runs into. A bed is only
		/// ever lowered, and more the nearer its end, so it still never rises downstream.
		private static void Join(List<RiverCourse> rivers, float radius)
		{
			const float cell = 16;
			Dictionary<Vector3Int, List<(int river, int station)>> byCell = new Dictionary<Vector3Int, List<(int, int)>>();
			Vector3Int Cell(Vector3 point) => new Vector3Int(Mathf.FloorToInt(point.x / cell), Mathf.FloorToInt(point.y / cell), Mathf.FloorToInt(point.z / cell));
			for (int r = 0; r < rivers.Count; r++)
			{
				for (int i = 0; i < rivers[r].directions.Length; i++)
				{
					Vector3Int key = Cell(rivers[r].directions[i] * radius);
					if (!byCell.TryGetValue(key, out List<(int, int)> list))
					{
						byCell[key] = list = new List<(int, int)>();
					}
					list.Add((r, i));
				}
			}

			for (int r = 0; r < rivers.Count; r++)
			{
				RiverCourse river = rivers[r];
				int last = river.directions.Length - 1;
				Vector3 end = river.directions[last] * radius;
				Vector3Int middle = Cell(end);
				float nearest = JoinWithin, joined = float.NaN;
				for (int z = -1; z <= 1; z++)
				{
					for (int y = -1; y <= 1; y++)
					{
						for (int x = -1; x <= 1; x++)
						{
							if (!byCell.TryGetValue(middle + new Vector3Int(x, y, z), out List<(int river, int station)> list))
							{
								continue;
							}
							foreach ((int other, int station) in list)
							{
								float away = Vector3.Distance(rivers[other].directions[station] * radius, end);
								if (other != r && away < nearest)
								{
									nearest = away;
									joined = rivers[other].bed[station];
								}
							}
						}
					}
				}
				if (float.IsNaN(joined) || joined >= river.bed[last])
				{
					continue;
				}
				float length = river.along[last];
				for (int i = 0; i <= last; i++)
				{
					float toEnd = length - river.along[i];
					if (toEnd < JoinOver)
					{
						river.bed[i] = Mathf.Min(river.bed[i], Mathf.Lerp(joined, river.bed[i], toEnd / JoinOver));
					}
				}
			}
		}

		/// A point on the smooth curve through p1 and p2 (Catmull-Rom)
		private static Vector3 Smooth(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
		{
			float t2 = t * t, t3 = t2 * t;
			return 0.5f * (2 * p1 + (p2 - p0) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t2 + (3 * p1 - p0 - 3 * p2 + p3) * t3);
		}

		/// A way's level follows the ground along its middle, smoothed over this many of its points either way (the
		/// layout's 2 m steps), and a stretch is added to the recipe every WayEvery points
		private const int WaySmooth = 3, WayEvery = 3;

		/// A cell's ways as the layout lays them (LayoutEdges.Prepare, from the baked plan alone): every lane, street,
		/// path and farm's track, a strip of three lines of which the second is its middle, and each junction's patch.
		/// Each is added to the recipe at the natural ground's height along its middle, the bumps smoothed out of it
		/// and its two ends left where the ground has them, so the next stretch and the junction meet it. Crossings of
		/// rivers and railways are not ways here: a way stops each side of one. Returns how many stretches were added
		public static int Ways(LayoutEdges.Prepared prepared, GroundRecipe recipe, HashSet<Vector3Int> changed)
		{
			string province = LayoutEdges.ProvinceOf(prepared.plan);
			List<(string what, EdgeKind kind, int from, int count, float length)> pieces = prepared.pieces;
			List<Vector3> directions = prepared.directions;
			int before = recipe.Ways.Count;
			for (int p = 0; p < pieces.Count; p++)
			{
				(string what, EdgeKind kind, int from, int count, float _) = pieces[p];
				if (kind != EdgeKind.Lane || what == "" || what.StartsWith("Verge") || count < 1)
				{
					continue;
				}
				if (what.Contains("unction"))
				{
					// (a patch's first point is its node, the rest its outline)
					Vector3 node = directions[from].normalized;
					float reach = 0;
					for (int i = 1; i < count; i++)
					{
						reach = Mathf.Max(reach, (directions[from + i].normalized - node).magnitude * recipe.BaseRadius);
					}
					Vector3 hub = node * (recipe.BaseRadius + recipe.Heights.HeightAt(node));
					recipe.Add(new WayReach { a = hub, b = hub, halfA = reach, halfB = reach, look = WayLook(what, province) }, changed);
					continue;
				}
				if (count < 2 || p + 2 >= pieces.Count || pieces[p + 1].what != "" || pieces[p + 2].what != "" || pieces[p + 1].count != count)
				{
					continue;
				}
				int middle = pieces[p + 1].from;
				int look = WayLook(what, province);
				// (a street's kerb lies outside its paving, a verge wide, and is drawn in the ground with it)
				float kerb = (look & 7) == StreetLook ? LayoutEdges.VergeWidth : 0;
				float[] heights = new float[count];
				for (int i = 0; i < count; i++)
				{
					heights[i] = recipe.Heights.HeightAt(directions[middle + i]);
				}
				Vector3 last = Vector3.zero;
				float lastHalf = 0;
				for (int i = 0; i < count; i = i == count - 1 ? count : Mathf.Min(i + WayEvery, count - 1))
				{
					// (the window shrinks to nothing at the ends, which stay on the ground as it is)
					int window = Mathf.Min(WaySmooth, Mathf.Min(i, count - 1 - i));
					float level = 0;
					for (int j = i - window; j <= i + window; j++)
					{
						level += heights[j];
					}
					level /= 2 * window + 1;
					Vector3 direction = directions[middle + i].normalized;
					Vector3 at = direction * (recipe.BaseRadius + level);
					float half = (directions[from + i].normalized - direction).magnitude * recipe.BaseRadius + kerb;
					if (i > 0)
					{
						recipe.Add(new WayReach { a = last, b = at, halfA = lastHalf, halfB = half, look = look }, changed);
					}
					last = at;
					lastHalf = half;
				}
				p += 2;
			}
			return recipe.Ways.Count - before;
		}

		/// A street's number among the looks, the highest, as a street leads wherever ways meet
		public const int StreetLook = 7;

		/// A way's look by its name, as the first world's strips take their colour from it (LayoutEdges.StripColour): its
		/// kind in the low three bits, in the order ways lead where they meet (PathStyle.Rank: a river walk 1, a terrace
		/// path 2, a park path 4, an edge path 5, a lane or a farm's track 6, a street 7), and above them one more than
		/// its province's place in Provinces.Names, for its kerb's stone (nought: none, as on the ring)
		public static int WayLook(string what, string province)
		{
			int kind = what.StartsWith("Street") ? StreetLook : what.StartsWith("Edge") ? 5 : what.StartsWith("Park") ? 4 : what.StartsWith("River walk") ? 1 : what.StartsWith("Terrace") ? 2 : 6;
			return kind + 8 * (System.Array.IndexOf(Heliopause.GeometryNodes.Provinces.Names, province) + 1);
		}

		/// The looks' colours for the ground's shader, by kind (a way's surface: PathStyle.Surface) and by province (a
		/// street's kerb in its stone: PathStyle.Edge), set once for every ground
		public static void SetWayLooks()
		{
			Heliopause.GeometryNodes.SocketKind[] kinds =
			{
				Heliopause.GeometryNodes.SocketKind.Lane, Heliopause.GeometryNodes.SocketKind.RiverWalk, Heliopause.GeometryNodes.SocketKind.TownPath, Heliopause.GeometryNodes.SocketKind.WoodlandPath,
				Heliopause.GeometryNodes.SocketKind.ParkPath, Heliopause.GeometryNodes.SocketKind.EdgePath, Heliopause.GeometryNodes.SocketKind.Lane, Heliopause.GeometryNodes.SocketKind.Street,
			};
			string[] provinces = Heliopause.GeometryNodes.Provinces.Names;
			Vector4[] surfaces = new Vector4[8], kerbs = new Vector4[8];
			for (int i = 0; i < 8; i++)
			{
				surfaces[i] = Heliopause.GeometryNodes.PathStyle.Surface(kinds[i]);
				kerbs[i] = Heliopause.GeometryNodes.PathStyle.Edge(Heliopause.GeometryNodes.SocketKind.Street, i >= 1 && i <= provinces.Length ? provinces[i - 1] : null);
			}
			Shader.SetGlobalVectorArray("_ContourWayColours", surfaces);
			Shader.SetGlobalVectorArray("_ContourKerbColours", kerbs);
			Shader.SetGlobalFloat("_ContourKerbWidth", LayoutEdges.VergeWidth);
		}

		/// A cell's buildings, each on a plot added to the recipe, from the plan as the game completes it (LayoutEdges.Prepare).
		/// A village's, a town's or a city's building has its ground held level at the mean height of the natural ground
		/// under it, so as much is cut as filled. A farm's yard is one plot at the level the layout gives it (FarmYard.level,
		/// where its way meets the lane), its buildings standing on that; a greenhouse in the fields has a bed of its own at
		/// the level the layout's pad has (FarmPlanner.GlassPad). Returns the lattice boxes the new plots reach in changed.
		public static List<PlannedBuilding> Buildings(CellPlan plan, GroundRecipe recipe, HashSet<Vector3Int> changed)
		{
			List<PlannedBuilding> buildings = new List<PlannedBuilding>();
			FarmPlan farm = plan.farm;
			List<float> glassLevels = new List<float>();
			if (farm != null)
			{
				foreach (FarmYard yard in farm.yards)
				{
					Frame(plan, yard.centre, yard.inward, out Vector3 up, out Vector3 forward, out Vector3 right);
					Plot(recipe, changed, up * (recipe.BaseRadius + yard.level), right, forward, up, yard.half + YardPast, yard.half + YardPast, YardMargin);
				}
				foreach ((Vector2 centre, Vector2 along, float halfLength, float halfWidth) glass in farm.greenhouses)
				{
					float level = FarmPlanner.GlassPad(plan, recipe.Heights, glass, 0.6f).height;
					glassLevels.Add(level);
					Frame(plan, glass.centre, glass.along, out Vector3 up, out Vector3 forward, out Vector3 right);
					Plot(recipe, changed, up * (recipe.BaseRadius + level), right, forward, up, glass.halfWidth + GroundRecipe.Apron, glass.halfLength + GroundRecipe.Apron, GlassMargin);
				}
			}
			// The join tiles this cell stands, each in the look of the ways it meets as the first world draws it
			// (LayoutEdges.TileLookKey), on the finished ground; and the railway's turnouts, at the track's level
			foreach (CellTile tile in plan.tiles)
			{
				if (!tile.own || tile.kind >= Heliopause.GeometryNodes.TileKit.All.Length)
				{
					continue;
				}
				string asset = Heliopause.GeometryNodes.TileKit.All[tile.kind].Name + Heliopause.GeometryNodes.TileKit.WorldSuffix;
				string bake = LayoutEdges.TileLookKey(plan, tile, asset, out Dictionary<string, object> inputs);
				Vector3 up = tile.at.normalized;
				// The ground is held level under the plate, as far as the tile keeps clear, so the flat plate lies on it and
				// not half in it (Majeric, 2026-11-24: "paths are clipping the surface"). A ford's causeway lies in its
				// river's channel, which is the channel's to shape
				if (tile.depth <= 0 && tile.clear > 0)
				{
					Vector3 seat = up * (recipe.BaseRadius + recipe.Heights.HeightAt(up));
					recipe.Add(new WayReach { a = seat + up * 0.001f, b = seat + up * 0.001f, halfA = tile.clear, halfB = tile.clear, unseen = true }, changed);
				}
				buildings.Add(new PlannedBuilding
				{
					cell = plan.cell, tile = tile, whole = true, planted = true, graph = $"World/Tiles/{asset}", kit = bake ?? $"World/Tiles/{asset}", bake = bake, inputs = inputs,
					label = Heliopause.GeometryNodes.TileKit.All[tile.kind].Name, at = up * recipe.BaseRadius, forward = Vector3.ProjectOnPlane(tile.forward, up).normalized, up = up,
				});
			}
			foreach (CellTurnout turnout in plan.turnouts)
			{
				Vector3 centre = plan.ToWorld(turnout.centre);
				Vector3 up = centre.normalized;
				string graph = $"World/Rail/{LayoutEdges.TurnoutName(turnout.radius, turnout.side)}";
				buildings.Add(new PlannedBuilding
				{
					cell = plan.cell, turnout = turnout, whole = true, graph = graph, kit = graph, label = "Turnout", at = up * (recipe.BaseRadius + turnout.level + 0.04f),
					forward = Vector3.ProjectOnPlane(plan.ToWorld(turnout.centre + turnout.along * 10) - centre, up).normalized, up = up,
				});
			}
			for (int f = 0; f < plan.features.Count; f++)
			{
				CellFeature feature = plan.features[f];
				bool composed = LayoutEdges.IsComposed(feature, out bool village);
				bool farmBuilding = feature.kind == CellFeatureKind.FarmBuilding;
				bool glassHouse = feature.kind == CellFeatureKind.CropPatch && feature.species == (byte)FieldCrop.Greenhouse;
				Vector2 facing = new Vector2(Mathf.Cos(feature.facing), Mathf.Sin(feature.facing));
				Frame(plan, feature.at, facing, out Vector3 up, out Vector3 forward, out Vector3 right);
				Vector3 foot = plan.ToWorld(feature.at);
				// (a settlement's hero and an ancient site stand on a pad of their own; a great tree on the ground as it is)
				bool hero = feature.kind == CellFeatureKind.Hero && (HeroForm)feature.species != HeroForm.GreatTree;
				bool ancient = feature.kind == CellFeatureKind.AncientSite;
				if (!composed && !farmBuilding && !glassHouse && !hero && !ancient)
				{
					// What stands on the ground as it is: a tree, a signpost, a bench, a patch of crop, a wild plant, an array.
					// A solar flower's stem, hub, truss and petals are a feature each at one spot (a garden's marker is nothing to stand)
					if (feature.kind == CellFeatureKind.SolarGarden)
					{
						continue;
					}
					buildings.Add(new PlannedBuilding { cell = plan.cell, feature = feature, index = f, whole = true, planted = true, at = up * recipe.BaseRadius, forward = forward, up = up });
					continue;
				}

				// A farm's building on its yard's level, a greenhouse on its bed's
				float level = float.NaN;
				if (farm != null && farmBuilding)
				{
					foreach (FarmYard yard in farm.yards)
					{
						if (yard.Outside(feature.at) <= 0)
						{
							level = yard.level;
						}
					}
				}
				if (farm != null && glassHouse)
				{
					float nearest = 6 * 6;
					for (int g = 0; g < farm.greenhouses.Count; g++)
					{
						float away = (farm.greenhouses[g].centre - feature.at).sqrMagnitude;
						if (away < nearest)
						{
							nearest = away;
							level = glassLevels[g];
						}
					}
				}

				// A hero's pad and an ancient site's, as the layout levels them (Heroes.Pads, AncientSites.Pads): level at the
				// mean of the natural ground at its middle and round its flat's rim, and eased back past it, the further the
				// more an ancient site's ground rises and falls across it
				if (hero || ancient)
				{
					float flat = hero ? new Vector2(feature.size.x, feature.size.z).magnitude / 2 + 1 : AncientSites.Flat((AncientForm)feature.species);
					level = recipe.Heights.HeightAt(foot);
					float low = level, high = level;
					for (int k = 0; k < 8; k++)
					{
						float there = recipe.Heights.HeightAt(plan.ToWorld(feature.at + new Vector2(Mathf.Cos(k * Mathf.PI / 4), Mathf.Sin(k * Mathf.PI / 4)) * flat));
						level += there;
						low = Mathf.Min(low, there);
						high = Mathf.Max(high, there);
					}
					level /= 9;
					Plot(recipe, changed, up * (recipe.BaseRadius + level), right, forward, up, flat, flat, hero ? 6 : Mathf.Clamp((high - low) * 0.6f, 10, 30));
				}

				// Anything else on a plot of its own: the mean of the natural ground over its foot, its middle, corners and sides
				if (float.IsNaN(level))
				{
					level = 0;
					for (int z = -1; z <= 1; z++)
					{
						for (int x = -1; x <= 1; x++)
						{
							level += recipe.Heights.HeightAt(foot + right * (x * feature.size.x / 2) + forward * (z * feature.size.z / 2));
						}
					}
					level /= 9;
					Plot(recipe, changed, up * (recipe.BaseRadius + level), right, forward, up, feature.size.x / 2 + GroundRecipe.Apron, feature.size.z / 2 + GroundRecipe.Apron,
						Mathf.Clamp(Mathf.Max(feature.size.x, feature.size.z) * 0.9f, 6, 14));
				}
				buildings.Add(new PlannedBuilding { cell = plan.cell, feature = feature, index = f, village = village, whole = !composed, at = up * (recipe.BaseRadius + level), forward = forward, up = up });
			}
			return buildings;
		}

		/// A cell's hedges, walls and fences, as the layout lays them (every piece of LayoutEdges.Prepared that is not a
		/// way): each a run of directions, stood on the ground by Stand once the recipe is whole
		public static List<PlannedBuilding> Borders(LayoutEdges.Prepared prepared)
		{
			List<PlannedBuilding> borders = new List<PlannedBuilding>();
			foreach ((string what, EdgeKind kind, int from, int count, float _) in prepared.pieces)
			{
				if (kind == EdgeKind.Lane || kind == EdgeKind.None || count < 2)
				{
					continue;
				}
				Vector3[] run = new Vector3[count];
				for (int i = 0; i < count; i++)
				{
					run[i] = prepared.directions[from + i].normalized;
				}
				borders.Add(new PlannedBuilding { cell = prepared.plan.cell, border = kind, label = what, run = run, up = (run[0] + run[count - 1]).normalized });
			}
			return borders;
		}

		/// How far into the ground a planted thing's foot and a border's are set (m), so none shows a gap under it where
		/// the ground falls away between its points
		public const float PlantedSink = 0.05f, BorderSink = 0.12f;

		/// How far over the ground a join tile's plate lies (m): more than the mesh strays from the ground it draws
		public const float TileLift = 0.08f;

		/// Something planted or a border, stood on the ground as the recipe leaves it: a planted thing's foot, and every
		/// point of a border's run. Asked once every plot, way and crossing of its cell is in the recipe
		public static void Stand(PlannedBuilding planned, GroundRecipe recipe, GroundRecipe.Scratch scratch)
		{
			if (planned.border != EdgeKind.None)
			{
				for (int i = 0; i < planned.run.Length; i++)
				{
					planned.run[i] *= recipe.RadiusAt(planned.run[i], scratch) - BorderSink;
				}
				planned.at = (planned.run[0] + planned.run[planned.run.Length - 1]) / 2;
				return;
			}
			// (a tile's plate lies on the ground, a little over it so the two are never one surface)
			planned.at = planned.up * (recipe.RadiusAt(planned.up, scratch) + (planned.tile != null ? TileLift : -PlantedSink));
		}

		/// How far past a yard's square its ground is held (m), and how far past that it eases back to the ground round it;
		/// a greenhouse's bed's easing
		private const float YardPast = 1, YardMargin = 12, GlassMargin = 8;

		/// The frame of something standing at a point of a cell's plan and facing a way in it: up, and forward and right along the ground
		private static void Frame(CellPlan plan, Vector2 at, Vector2 facing, out Vector3 up, out Vector3 forward, out Vector3 right)
		{
			Vector3 foot = plan.ToWorld(at);
			up = foot.normalized;
			forward = Vector3.ProjectOnPlane(plan.ToWorld(at + facing) - foot, up).normalized;
			if (forward.sqrMagnitude < 0.5f)
			{
				forward = Vector3.Cross(up, Vector3.up).normalized;
			}
			right = Vector3.Cross(up, forward);
		}

		/// A plot into the recipe, and every lattice box it can change into changed
		private static void Plot(GroundRecipe recipe, HashSet<Vector3Int> changed, Vector3 centre, Vector3 right, Vector3 forward, Vector3 up, float halfX, float halfZ, float margin)
		{
			recipe.Add(new BuildingPlot { centre = centre, right = right, forward = forward, up = up, halfX = halfX, halfZ = halfZ, margin = margin });
			float reach = new Vector2(halfX, halfZ).magnitude + margin + 4;
			Vector3Int low = recipe.Box(centre - Vector3.one * reach), high = recipe.Box(centre + Vector3.one * reach);
			for (int z = low.z; z <= high.z; z++)
			{
				for (int y = low.y; y <= high.y; y++)
				{
					for (int x = low.x; x <= high.x; x++)
					{
						changed.Add(new Vector3Int(x, y, z));
					}
				}
			}
		}

		/// A cell's crossings as the layout lays them: each one's deck worked out as LayoutEdges works it out
		/// (CrossingProfile), from this world's ground at its two ends, where the ways stop, a bridge humped a little between
		/// them and a level crossing at the track's bed. A level crossing's way is seated across the line as any way is, its
		/// level the track's between its ends (the railway's own ground overrules it on the bed). A bridge over water from
		/// the kit is told how far under its deck the water and the bed lie, asked of the recipe's ground under its middle.
		/// A way under the line is not here: the layout lays it unbroken, and it is seated with the rest (Ways)
		public static List<PlannedCrossing> Crossings(LayoutEdges.Prepared prepared, GroundRecipe recipe, GroundRecipe.Scratch scratch, HashSet<Vector3Int> changed)
		{
			List<PlannedCrossing> made = new List<PlannedCrossing>();
			CellPlan plan = prepared.plan;
			for (int w = 0; w < prepared.crossings.Count; w++)
			{
				(string what, LaneCrossing kind, int from, int count, float width, float track) = prepared.crossings[w];
				if (count < 2)
				{
					continue;
				}
				bool bridge = kind != LaneCrossing.LevelCrossing;
				Vector3[] directions = new Vector3[count];
				float[] tops = new float[count];
				for (int i = 0; i < count; i++)
				{
					directions[i] = prepared.directions[from + i].normalized;
					// (the ends from the ground as the recipe leaves it: a channel's bank is cut back under where the way stops)
					bool end = i == 0 || i == count - 1;
					tops[i] = (end ? recipe.RadiusAt(directions[i], scratch) : recipe.BaseRadius + recipe.Heights.HeightAt(directions[i])) + CrossingLift;
				}
				float span = (directions[count - 1] - directions[0]).magnitude * recipe.BaseRadius;
				float level = float.IsNaN(track) ? float.NaN : recipe.BaseRadius + track;
				float[] profile = LayoutEdges.CrossingProfile(bridge, tops, 0, count, span, level);
				Vector3[] deck = new Vector3[count];
				for (int i = 0; i < count; i++)
				{
					deck[i] = directions[i] * profile[i];
				}
				float verge = prepared.crossingWays[w].verge;
				PlannedCrossing crossing = new PlannedCrossing
				{
					key = plan.cell * 64L + w, label = $"{what}, cell {plan.cell}", kind = kind, deck = deck, middle = (deck[0] + deck[count - 1]) / 2, width = width, verge = verge,
					inputs = new Dictionary<string, object>(),
				};
				if (kind == LaneCrossing.LaneBridge || kind == LaneCrossing.Ford)
				{
					float top = (profile[0] + profile[count - 1]) / 2;
					float water = WayCrossings.RiverAt(plan, plan.ToLocal(crossing.middle), 2, out float river) ? top - (recipe.BaseRadius + river) : 1.6f;
					float bed = Mathf.Max(water + 0.6f, top - recipe.RadiusAt(directions[count / 2], scratch));
					string province = LayoutEdges.ProvinceOf(plan);
					(float channelFrom, float channelTo) = LayoutEdges.Channel(plan, deck);
					crossing.inputs["Style"] = LayoutEdges.BridgeStyle(what, span);
					crossing.inputs["Water"] = Mathf.Max(0.3f, water);
					crossing.inputs["Bed"] = bed;
					crossing.inputs["Surface"] = LayoutEdges.StripColour(what, province);
					crossing.inputs["Edge"] = LayoutEdges.StripColour($"Verge of {what}", province);
					crossing.inputs["Stone"] = Heliopause.GeometryNodes.PathStyle.Stone(province);
					crossing.inputs["Channel From"] = channelFrom;
					crossing.inputs["Channel To"] = channelTo;
				}
				if (!bridge)
				{
					// (its ends on the ground as it is, where the ways stop; between them the track's bed)
					for (int i = 1; i < count; i++)
					{
						bool first = i == 1, last = i == count - 1;
						float a = first || float.IsNaN(level) ? tops[i - 1] - CrossingLift : level;
						float b = last || float.IsNaN(level) ? tops[i] - CrossingLift : level;
						recipe.Add(new WayReach { a = directions[i - 1] * a, b = directions[i] * b, halfA = width / 2, halfB = width / 2, look = WayLook(what, LayoutEdges.ProvinceOf(plan)) }, changed);
					}
				}
				made.Add(crossing);
			}
			return made;
		}

		/// How far a crossing's deck's ends stand over the ground (m), so the two never share a surface
		public const float CrossingLift = 0.04f;

		/// How far under a building's floor the ground may lie at its foot and still count as coming up to it (m): the building
		/// is sunk 0.1 m, and the ground's cells wander by a little more
		public const float FloorGap = 0.25f;

		/// Whether the ground as the recipe now has it comes up to a building's floor at its foot's middle, corners and sides. A
		/// plot holds the ground there unless something exact overrules it (a river's channel, a railway's cutting), and where one
		/// does the building keeps its foundation
		public static bool Levelled(PlannedBuilding building, GroundRecipe recipe, GroundRecipe.Scratch scratch)
		{
			Vector3 right = Vector3.Cross(building.up, building.forward);
			float level = building.at.magnitude;
			for (int z = -1; z <= 1; z++)
			{
				for (int x = -1; x <= 1; x++)
				{
					Vector3 point = building.at + right * (x * building.feature.size.x / 2) + building.forward * (z * building.feature.size.z / 2);
					if (level - recipe.RadiusAt(point, scratch) > FloorGap)
					{
						return false;
					}
				}
			}
			return true;
		}
	}
}
