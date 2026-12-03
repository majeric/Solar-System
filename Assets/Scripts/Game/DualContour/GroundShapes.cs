using System.Collections.Generic;
using Heliopause.GeometryNodes;
using Layout;
using UnityEngine;

namespace DualContour
{
	/// A river's course, smoothed: where each station stands (its foot, GroundFrame: on the sphere a direction from the middle), its bed's height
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

	/// A railway as the layout planned it: where each of its points stands (its foot, GroundFrame: on the sphere a direction from the middle), its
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

		/// A part of what stands under a viaduct, and nothing else: 0 none, a part of the viaduct kit and one more, or a
		/// tower or its head (GroundShapes.PierTower, PierHead); how it is stretched, and its province's stone
		public int pier;
		public Vector3 scale;
		public Color stone;

		/// One thing of a river's dressing, and nothing else (a tussock, reeds, a rock: GroundShapes.Dressing): its graph,
		/// its kind's name, its bake's key and its seed as a tile's are kept, its size in scale; whether it casts a shadow
		public bool dressing, shadows;
	}

	/// What a length of railway over the ground is: a viaduct's deck, plain track where the deck has not left the
	/// ground yet, a river bridge's girder, or its abutment
	public enum SpanKind
	{
		Deck,
		Track,
		Girder,
		Abutment,
	}

	/// A length of what carries a railway over the ground, as the layout lays it (LayoutEdges.BuildStretch,
	/// LayoutEdges.RailBridges): its graph swept along its points, in the body's metres
	public class PlannedSpan
	{
		public long key;
		public string label;
		public SpanKind kind;
		public Vector3[] points;
		public Vector3 middle;

		/// A girder's and an abutment's width and verge (m); 0 on the others
		public float width, verge;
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
				bool[] ground = new bool[n], low = new bool[n], carried = new bool[n], high = new bool[n];
				for (int i = 0; i < n; i++)
				{
					course.directions[i] = recipe.Frame.FootOf(corridor.points[i]);
					ground[i] = !float.IsNaN(line.height[i]);
					if (!ground[i] && !line.bore[i])
					{
						// (carried under the layout's own height for a viaduct: a bridge or a deck, which stays)
						Vector3 at = corridor.points[i];
						float offset = corridor.track[i] - recipe.Heights.HeightAt(at);
						float clear = UnderpassReach + Mathf.Max(offset, 0) * GroundRecipe.FillRun;
						bool underpass = underpasses.Exists(u => (u - at).sqrMagnitude < clear * clear);
						carried[i] = true;
						high[i] = offset >= plannedFrom;
						low[i] = offset < plannedFrom && !underpass;
						ground[i] = offset >= plannedFrom && offset < BankUpTo && !underpass;
					}
				}
				// A viaduct's low ends are the bank's too: where a carried run rises to a viaduct's height, the points at each
				// end of it that the layout carried under that height. Left carried, the track up to the deck lay in the end
				// of the bank beside it. A run that never rises so high is a bridge or a deck, and stays whole
				for (int s = 0; s < n; s++)
				{
					if (!carried[s])
					{
						continue;
					}
					int e = s;
					bool viaduct = high[s];
					while (e + 1 < n && carried[e + 1])
					{
						e++;
						viaduct |= high[e];
					}
					if (viaduct)
					{
						for (int i = s; i <= e && low[i]; i++)
						{
							ground[i] = true;
						}
						for (int i = e; i >= s && low[i]; i--)
						{
							ground[i] = true;
						}
					}
					s = e;
				}
				for (int i = 0; i < n; i++)
				{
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
						a = recipe.Frame.Lift(course.directions[i], recipe.BaseRadius + corridor.track[i]),
						b = recipe.Frame.Lift(course.directions[i + 1], recipe.BaseRadius + corridor.track[i + 1]),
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
			recipe.Courses = railways;
			recipe.Shared = new SharedDecks(corridors);
			return railways;
		}

		/// The bores' linings, in lengths of at most RunPoints points
		public static List<BoreRun> BoreRuns(List<RailCourse> railways, GroundFrame frame)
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
							points[p] = frame.Lift(course.directions[from + p], frame.BaseRadius + course.track[from + p]);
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
		public static List<BoreRun> TrackRuns(List<RailCourse> railways, GroundFrame frame)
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
							Vector3 a = frame.Lift(course.directions[p], frame.BaseRadius + course.track[p] + TrackLift), b = frame.Lift(course.directions[p + 1], frame.BaseRadius + course.track[p + 1] + TrackLift);
							int steps = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(a, b) / TrackStep));
							for (int k = 0; k < steps; k++)
							{
								laid.Add(Vector3.Lerp(a, b, k / (float)steps));
							}
						}
						laid.Add(frame.Lift(course.directions[to], frame.BaseRadius + course.track[to] + TrackLift));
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

		/// A tower under a tall viaduct and its head, as PlannedBuilding.pier has them
		public const int PierTower = 100, PierHead = 101;

		/// Carried points the layout bridged over a river that this world banks up instead, since the world was read (a
		/// count for the dry run)
		public static int BridgesBanked;

		/// Each carried run as it was planned, for the dry run, when a list is put here: its cell, railway and points, how
		/// each point stands (o on the ground, b bored, - carried) and which of them the deck covers
		public static System.Collections.Concurrent.ConcurrentQueue<string> CarriedRuns;

		/// What carries a cell's railways over the ground, as the layout builds it (LayoutEdges.BuildStretch, .Piers,
		/// .RailBridges): every stretch that is neither in a bore nor laid on the ground (TrackRuns) is a viaduct's deck in
		/// the province's stone, drawn from where the ground has dropped clear of it (LayoutEdges.DeckEnds), without its
		/// parapet where another line shares it (SharedDecks); under it piers where the spacing wants them, moved off ways
		/// and rivers (RailPierSpots), and arches between them where they fit; and over a river low down, the kit's girder
		/// bridge with its abutments and track. The ground under a pier is this world's own, finished. Which points are
		/// carried is this world's to say (it banks up what the layout carried under BankUpTo), so a deck here is shorter
		/// than the layout's
		public static void Viaducts(CellPlan plan, GroundRecipe recipe, GroundRecipe.Scratch scratch, List<PlannedSpan> spans, List<PlannedBuilding> piers)
		{
			if (recipe.Courses == null)
			{
				return;
			}
			GroundFrame frame = recipe.Frame;
			float radius = recipe.BaseRadius;
			string province = LayoutEdges.ProvinceOf(plan);
			Color stone = PathStyle.Stone(province);
			int bridges = 0;
			foreach (CellPiece piece in plan.pieces)
			{
				if (!WorldCorridors.IsRailway(piece.kind) || piece.track == null || piece.editHeight == null || piece.points.Length < 2)
				{
					continue;
				}
				int n = piece.points.Length, first = piece.firstPoint;
				Vector3[] directions = new Vector3[n];
				for (int k = 0; k < n; k++)
				{
					directions[k] = frame.FootOf(plan.ToWorld(piece.points[k]));
				}
				RailCourse course = CourseOf(recipe.Courses, first, directions);
				if (course == null)
				{
					continue;
				}
				Vector3[] rail = new Vector3[n], ground = new Vector3[n];
				bool[] onBridge = new bool[n];
				Dictionary<CellSpot, List<int>> bridged = new Dictionary<CellSpot, List<int>>();
				for (int k = 0; k < n; k++)
				{
					rail[k] = frame.Lift(directions[k], radius + course.track[first + k]);
					ground[k] = frame.Lift(directions[k], recipe.RadiusAt(directions[k], scratch));
					// (a river bridge's point, as LayoutEdges.OnRailBridges finds it: carried, in a river bridge's spot, low)
					if (!float.IsNaN(piece.editHeight[k]) || course.bore[first + k] || course.track[first + k] - recipe.HeightAt(directions[k]) > LayoutEdges.RailBridgeHighest)
					{
						continue;
					}
					foreach (CellSpot spot in plan.spots)
					{
						if (spot.kind != ClaimKind.Bridge || (spot.centre - piece.points[k]).sqrMagnitude > spot.radius * spot.radius)
						{
							continue;
						}
						if (course.open[first + k])
						{
							System.Threading.Interlocked.Increment(ref BridgesBanked);
							break;
						}
						onBridge[k] = true;
						if (!bridged.TryGetValue(spot, out List<int> held))
						{
							bridged[spot] = held = new List<int>();
						}
						held.Add(k);
						break;
					}
				}
				// (a cell's pieces reach past it, as far as their earthworks, so its neighbours' pieces hold the same points:
				// each cell draws what stands in it, Owned, and its keys are its own)
				long keys = plan.cell * (1L << 40) + course.corridor * 100000L + first;
				for (int a = 0; a < n - 1; a++)
				{
					if (!Carried(course, first + a))
					{
						continue;
					}
					int b = a + 1;
					while (b < n - 1 && Carried(course, first + b))
					{
						b++;
					}
					Carry(plan, piece, course, a, b, rail, ground, onBridge, stone, (keys + a) * 64, recipe, scratch, spans, piers);
					a = b - 1;
				}
				foreach (KeyValuePair<CellSpot, List<int>> bridge in bridged)
				{
					if (WorldStreets.Inside(plan.corners, bridge.Key.centre))
					{
						RiverBridge(plan, piece, bridge.Value, rail, ground, province, stone, $"River Bridge {++bridges}", (keys + bridge.Value[0]) * 64 + 32, recipe, spans, piers);
					}
				}
			}
		}

		/// Whether the stretch from a point of a railway to the next is carried over the ground: not bored, not laid
		private static bool Carried(RailCourse course, int i)
		{
			return !(course.bore[i] && course.bore[i + 1]) && !Laid(course, i);
		}

		/// The railway a cell's piece is a part of: the one whose points at the piece's numbers stand where the piece's do
		private static RailCourse CourseOf(List<RailCourse> courses, int first, Vector3[] directions)
		{
			int last = first + directions.Length - 1;
			foreach (RailCourse course in courses)
			{
				if (first >= 0 && last < course.directions.Length && (course.directions[first] - directions[0]).sqrMagnitude < 1e-8f
				    && (course.directions[last] - directions[directions.Length - 1]).sqrMagnitude < 1e-8f)
				{
					return course;
				}
			}
			return null;
		}

		/// One carried run of a piece, from its point a to its point b: its deck's lengths, the track up to the deck, and
		/// its piers and arches
		private static void Carry(CellPlan plan, CellPiece piece, RailCourse course, int a, int b, Vector3[] rail, Vector3[] ground, bool[] onBridge, Color stone, long keys,
			GroundRecipe recipe, GroundRecipe.Scratch scratch, List<PlannedSpan> spans, List<PlannedBuilding> piers)
		{
			int count = b - a + 1, first = piece.firstPoint;
			Vector3[] line = new Vector3[count];
			System.Array.Copy(rail, a, line, 0, count);
			bool bridgedHere = false;
			int inAir = 0;
			for (int k = a; k <= b; k++)
			{
				bridgedHere |= onBridge[k];
				inAir += !course.open[first + k] && !course.bore[first + k] ? 1 : 0;
			}
			string what = $"Railway {course.corridor} Viaduct from {first + a}";
			int deckFirst = 0, deckLast = count - 1;
			List<Vector3[]> decks = new List<Vector3[]>(), approaches = new List<Vector3[]>();
			if (bridgedHere)
			{
				// (the deck only where the run carries on past the bridge, whose own girder and track are over the rest)
				List<Vector3> off = new List<Vector3>();
				for (int i = 0; i <= count; i++)
				{
					if (i < count && !onBridge[a + i])
					{
						off.Add(line[i]);
						continue;
					}
					if (off.Count >= 2)
					{
						decks.Add(off.ToArray());
					}
					off.Clear();
				}
			}
			else
			{
				// (the whole run, from the bank's last point to the next bank's first: the layout's deck starts where the
				// ground has dropped clear, LayoutEdges.DeckEnds, with plain track up to it over its own level ground; here
				// each end is a bank's end, which falls away at once, and the deck's end stands in it as in an abutment)
				decks.Add(line);
			}
			approaches = Owned(plan, approaches, recipe.Frame);
			decks = Owned(plan, decks, recipe.Frame);
			if (CarriedRuns != null)
			{
				System.Text.StringBuilder stands = new System.Text.StringBuilder();
				for (int k = a; k <= b; k++)
				{
					stands.Append(course.bore[first + k] ? 'b' : course.open[first + k] ? 'o' : '-');
				}
				stands.Append(", the line over the ground");
				for (int k = Mathf.Max(a - 2, 0); k <= Mathf.Min(b + 2, rail.Length - 1); k++)
				{
					stands.Append($" {recipe.Frame.Level(rail[k]) - recipe.Frame.Level(ground[k]):F1}");
				}
				CarriedRuns.Enqueue($"cell {plan.cell}, railway {course.corridor}, piece {first} to {first + piece.points.Length - 1}, run {first + a} to {first + b} {stands}, deck {first + a + deckFirst} to {first + a + deckLast}, {approaches.Count} approaches, {(bridgedHere ? "over a river bridge" : "no bridge")}");
			}
			int serial = 0;
			foreach (Vector3[] approach in approaches)
			{
				spans.Add(new PlannedSpan { key = keys + serial++, label = $"{what} Approach", kind = SpanKind.Track, points = approach, middle = (approach[0] + approach[approach.Length - 1]) / 2 });
			}
			foreach (Vector3[] deck in decks)
			{
				foreach ((Vector3[] points, bool left, bool right) in Sides(deck, recipe))
				{
					// (in lengths, as the track and the linings are, each ending on the point the next begins on)
					const int RunPoints = 7;
					for (int from = 0; from < points.Length - 1; from += RunPoints - 1)
					{
						int to = Mathf.Min(from + RunPoints - 1, points.Length - 1);
						if (points.Length - 1 - to == 1)
						{
							to = points.Length - 1;
						}
						Vector3[] length = new Vector3[to - from + 1];
						System.Array.Copy(points, from, length, 0, length.Length);
						spans.Add(new PlannedSpan
						{
							key = keys + serial++, label = $"{what} Deck {serial}", kind = SpanKind.Deck, points = length, middle = (length[0] + length[length.Length - 1]) / 2,
							inputs = new Dictionary<string, object> { ["Stone"] = stone, ["Left Side"] = left ? 1f : 0f, ["Right Side"] = right ? 1f : 0f },
						});
						from = to == points.Length - 1 ? to : from;
					}
				}
			}
			// The piers: none under a lone raised point (LayoutEdges.ShortSpan), which the deck carries by itself
			if (inAir <= LayoutEdges.ShortSpan)
			{
				return;
			}
			List<(int point, RailPier kind)> wanted = new List<(int, RailPier)>();
			for (int k = a + deckFirst; k <= a + deckLast; k++)
			{
				if (course.open[first + k] || course.bore[first + k] || onBridge[k])
				{
					continue;
				}
				RailPier kind = RailPiers.At(first + k, recipe.Frame.Level(rail[k]) - recipe.Frame.Level(ground[k]));
				if (kind != RailPier.None)
				{
					wanted.Add((k, kind));
				}
			}
			List<Standing> standing = new List<Standing>();
			foreach ((float at, RailPier kind) in RailPierSpots.Placed(plan, piece, wanted, a + deckFirst, a + deckLast))
			{
				// (a pier moved between two points stands on a line of three through it)
				int p = Mathf.Clamp(Mathf.FloorToInt(at), 0, rail.Length - 1), q = Mathf.Min(p + 1, rail.Length - 1);
				float f = at - p;
				Vector3 here = Vector3.Lerp(rail[p], rail[q], f);
				string label = $"{(kind == RailPier.Tower ? "Tower" : "Pier")} {first + p}{(f > 0 ? " and a half" : "")} of {what}";
				List<PlannedBuilding> made = new List<PlannedBuilding>();
				if (Pier(plan.cell, kind == RailPier.Tower, rail[Mathf.Max(f > 0 ? p : p - 1, 0)], here, rail[q], label, stone, recipe, scratch, made, out Standing stood))
				{
					stood.point = at;
					stood.kind = kind;
					// (a pier is the cell's it stands in, and so is the bay that starts on it)
					stood.mine = WorldStreets.Inside(plan.corners, plan.ToLocal(recipe.Frame.ToSurface(here)));
					standing.Add(stood);
					if (stood.mine)
					{
						piers.AddRange(made);
					}
				}
			}
			Bays(plan, piece, standing, what, stone, piers, recipe.Frame);
		}

		/// A pier as it stands, for the bays between piers
		private struct Standing
		{
			public float point;
			public RailPier kind;
			public Vector3 top, up;
			public float ground;
			public bool mine;
		}

		/// The parts of some lines that stand in a cell: each stretch from a point inside the cell to the next, joined up.
		/// The neighbours keep the rest, so nothing is drawn twice where pieces overlap
		private static List<Vector3[]> Owned(CellPlan plan, List<Vector3[]> lines, GroundFrame frame)
		{
			List<Vector3[]> kept = new List<Vector3[]>();
			foreach (Vector3[] line in lines)
			{
				int from = -1;
				for (int i = 0; i < line.Length; i++)
				{
					bool mine = i < line.Length - 1 && WorldStreets.Inside(plan.corners, plan.ToLocal(frame.ToSurface(line[i])));
					if (mine && from < 0)
					{
						from = i;
					}
					else if (!mine && from >= 0)
					{
						kept.Add(line[from..(i + 1)]);
						from = -1;
					}
				}
			}
			return kept;
		}

		/// A stone pier under the deck at the middle of three points of the line, stretched down to this world's ground and
		/// into it, or a tower and its head (LayoutEdges.StonePier, StoneTower); false where the deck is too near the ground
		/// How far from a pier's middle its foot is asked for the ground (m): about the half width of a tower's base
		private const float FootReach = 4;

		private static bool Pier(int cell, bool tower, Vector3 before, Vector3 here, Vector3 after, string label, Color stone, GroundRecipe recipe, GroundRecipe.Scratch scratch,
			List<PlannedBuilding> piers, out Standing stood)
		{
			GroundFrame frame = recipe.Frame;
			Vector3 up = frame.Up(here);
			Vector3 top = here - up * LayoutEdges.DeckDepth;
			Vector3 along = Vector3.ProjectOnPlane(after - before, up);
			along = along.sqrMagnitude > 1e-6f ? along.normalized : Aside(up);
			// (down to the lowest ground under its foot, not the ground under its middle: on a steep hillside the downhill
			// side of the foot stood out in the air)
			float foot = recipe.RadiusAt(frame.Foot(here), scratch);
			Vector3 across = Vector3.Cross(up, along);
			for (int corner = 0; corner < 4; corner++)
			{
				Vector3 aside = (corner < 2 ? along : across) * ((corner & 1) == 0 ? FootReach : -FootReach);
				foot = Mathf.Min(foot, recipe.RadiusAt(here + aside, scratch));
			}
			float height = frame.Level(top) - foot + LayoutEdges.PierSink;
			stood = new Standing { top = top, up = up, ground = foot };
			if (height < LayoutEdges.PierSink + 1)
			{
				return false;
			}
			piers.Add(new PlannedBuilding
			{
				cell = cell, whole = true, pier = tower ? PierTower : 1 + (int)ViaductKit.Part.Pier, label = label, at = top, forward = along, up = up, scale = new Vector3(1, height, 1), stone = stone,
			});
			if (tower)
			{
				// (its head is the long girder under the deck from tower to tower: along the line and up its grade, as
				// LayoutEdges.Tower turns it. Level on a climbing line, each stood across the deck like a plank)
				Vector3 grade = after - before;
				piers.Add(new PlannedBuilding
				{
					cell = cell, whole = true, pier = PierHead, label = $"{label} Head", at = top, forward = grade.sqrMagnitude > 1e-6f ? grade.normalized : along, up = up, scale = Vector3.one, stone = stone,
				});
			}
			return true;
		}

		/// The bays between neighbouring piers, as LayoutEdges.Bays fills them: an arch where the span is short and the room
		/// under the deck lets it clear what passes under, and in a town a shop in two arches of three that nothing passes under
		private static void Bays(CellPlan plan, CellPiece piece, List<Standing> standing, string what, Color stone, List<PlannedBuilding> piers, GroundFrame frame)
		{
			int arches = 0;
			for (int j = 0; j + 1 < standing.Count; j++)
			{
				Standing a = standing[j], b = standing[j + 1];
				if (!a.mine || a.kind == RailPier.Tower || b.kind == RailPier.Tower)
				{
					continue;
				}
				Vector3 up = (a.up + b.up).normalized;
				Vector3 along = Vector3.ProjectOnPlane(b.top - a.top, up);
				float clear = along.magnitude - ViaductKit.PierThick;
				float level = Mathf.Max(frame.Level(a.top), frame.Level(b.top));
				float footing = Mathf.Max(a.ground, b.ground);
				float upScale = ViaductKit.ArchScale(clear, level - footing);
				if (upScale <= 0)
				{
					continue;
				}
				float spring = level - footing - ViaductKit.UnitHeight * upScale;
				bool water = false, way = false, fits = true;
				float pitch = along.magnitude;
				for (int s = 1; s < 10; s++)
				{
					float t = s / 10f;
					Vector2 p = RailPierSpots.PointOf(piece, Mathf.Lerp(a.point, b.point, t));
					water |= (RailPierSpots.Under(plan, p) & RailPierSpots.Hit.River) != 0;
					float headroom = RailPierSpots.Headroom(plan, p, out float width);
					if (headroom > 0)
					{
						way = true;
						fits &= ViaductKit.ClearAt(clear, upScale, spring, Mathf.Abs(t - 0.5f) * pitch + width / 2 + 0.5f) >= headroom;
					}
				}
				if (!fits)
				{
					continue;
				}
				Vector3 middle = Vector3.Lerp(a.top, b.top, 0.5f);
				middle += up * (level - frame.Level(middle));
				Vector3 forward = along.normalized;
				Vector3 scale = new Vector3(1, upScale, clear / ViaductKit.UnitClear);
				arches++;
				piers.Add(new PlannedBuilding
				{
					cell = plan.cell, whole = true, pier = 1 + (int)ViaductKit.Part.ArchBay, label = $"Arch {arches} of {what}", at = middle, forward = forward, up = up, scale = scale, stone = stone,
				});
				if (plan.settlement < 0 || water || way || Mathf.Abs(a.ground - b.ground) > LayoutEdges.ShopLevel || spring < LayoutEdges.ShopLowest || spring > LayoutEdges.ShopHighest
				    || Mathf.Abs((plan.cell * 7919 + Mathf.RoundToInt(a.point * 2) * 104729) % 3) == 0)
				{
					continue;
				}
				piers.Add(new PlannedBuilding
				{
					cell = plan.cell, whole = true, pier = 1 + (int)ViaductKit.Part.ShopHead, label = $"Shop Head in Arch {arches} of {what}", at = middle, forward = forward, up = up, scale = scale, stone = stone,
				});
				float tall = level - ViaductKit.UnitHeight * upScale - (a.ground + b.ground) / 2 + 0.1f;
				piers.Add(new PlannedBuilding
				{
					cell = plan.cell, whole = true, pier = 1 + (int)ViaductKit.Part.Shopfront, label = $"Shopfront in Arch {arches} of {what}", at = middle - up * (ViaductKit.UnitHeight * upScale),
					forward = forward, up = up, scale = new Vector3(1, tall / ViaductKit.ShopUnitHeight, clear / ViaductKit.UnitClear), stone = stone,
				});
			}
		}

		/// A deck's points cut where a side starts or stops being shared with another railway, each piece with the sides it
		/// keeps (LayoutEdges.DeckSides)
		private static List<(Vector3[] points, bool left, bool right)> Sides(Vector3[] points, GroundRecipe recipe)
		{
			List<(Vector3[] points, bool left, bool right)> pieces = new List<(Vector3[], bool, bool)>();
			if (recipe.Shared == null || points.Length < 2)
			{
				pieces.Add((points, true, true));
				return pieces;
			}
			const int Steps = 4;
			int first = 0;
			bool keptLeft = true, keptRight = true;
			for (int i = 0; i + 1 < points.Length; i++)
			{
				bool left = true, right = true;
				Vector3 along = points[i + 1] - points[i];
				for (int step = 0; step <= Steps; step++)
				{
					Vector3 place = Vector3.Lerp(points[i], points[i + 1], step / (float)Steps);
					recipe.Shared.Sides(recipe.Frame.ToSurface(recipe.Frame.Foot(place)), recipe.Frame.Level(place) - recipe.BaseRadius, recipe.Frame.ToSurfaceDirection(place, along), ref left, ref right);
				}
				if (i > 0 && (left != keptLeft || right != keptRight))
				{
					pieces.Add((points[first..(i + 1)], keptLeft, keptRight));
					first = i;
				}
				keptLeft = left;
				keptRight = right;
			}
			pieces.Add((first == 0 ? points : points[first..], keptLeft, keptRight));
			return pieces;
		}

		/// A river bridge this cell owns, as LayoutEdges.RailBridges builds it: from the line's last point before the span
		/// to its first after, the kit's girder a ballast under the track, an abutment at each end facing the span, the
		/// track over it, and a stone pier off each side of the channel where the span is longer than a deck may carry
		private static void RiverBridge(CellPlan plan, CellPiece piece, List<int> points, Vector3[] rail, Vector3[] ground, string province, Color stone, string what, long keys,
			GroundRecipe recipe, List<PlannedSpan> spans, List<PlannedBuilding> piers)
		{
			int from = Mathf.Max(points[0] - 1, 0), to = Mathf.Min(points[points.Count - 1] + 1, rail.Length - 1);
			int n = to - from + 1;
			if (n < 2)
			{
				return;
			}
			Vector3[] track = new Vector3[n], deck = new Vector3[n];
			float span = 0;
			for (int i = 0; i < n; i++)
			{
				track[i] = rail[from + i];
				deck[i] = track[i] - recipe.Frame.Up(track[i]) * LayoutEdges.BridgeBallast;
				span += i > 0 ? Vector3.Distance(deck[i - 1], deck[i]) : 0;
			}
			float top = (recipe.Frame.Level(deck[0]) + recipe.Frame.Level(deck[n - 1])) / 2;
			Vector3 middle = (deck[0] + deck[n - 1]) / 2;
			float water = WayCrossings.RiverAt(plan, plan.ToLocal(recipe.Frame.ToSurface(middle)), 2, out float river) ? top - (recipe.BaseRadius + river) : 1.6f;
			float bed = Mathf.Max(water + 0.6f, top - recipe.Frame.Level(ground[from + n / 2]));
			Dictionary<string, object> inputs = new Dictionary<string, object>
			{
				["Style"] = 1, ["Longest"] = span, ["Water"] = Mathf.Max(0.3f, water), ["Bed"] = bed, ["Surface"] = LayoutEdges.StripColour(what, province),
				["Edge"] = LayoutEdges.StripColour($"Verge of {what}", province), ["Stone"] = stone, ["Channel From"] = 0f, ["Channel To"] = 0f,
			};
			string label = $"{what}, cell {plan.cell}";
			float width = piece.widths[points[0]];
			Vector3 inFrom = (deck[1] - deck[0]).normalized, inTo = (deck[n - 2] - deck[n - 1]).normalized;
			spans.Add(new PlannedSpan { key = keys, label = label, kind = SpanKind.Girder, points = deck, middle = middle, width = width, verge = LayoutEdges.BridgeVerge, inputs = inputs });
			spans.Add(new PlannedSpan
			{
				key = keys + 1, label = $"{label} Near Abutment", kind = SpanKind.Abutment, points = new[] { deck[0] - inFrom, deck[0] + inFrom }, middle = deck[0], width = width,
				verge = LayoutEdges.BridgeVerge, inputs = inputs,
			});
			spans.Add(new PlannedSpan
			{
				key = keys + 2, label = $"{label} Far Abutment", kind = SpanKind.Abutment, points = new[] { deck[n - 1] - inTo, deck[n - 1] + inTo }, middle = deck[n - 1], width = width,
				verge = LayoutEdges.BridgeVerge, inputs = inputs,
			});
			spans.Add(new PlannedSpan { key = keys + 3, label = $"{label} Track", kind = SpanKind.Track, points = track, middle = (track[0] + track[n - 1]) / 2 });
			if (span <= ViaductKit.LongestDeck)
			{
				return;
			}
			(float channelFrom, float channelTo) = LayoutEdges.Channel(plan, recipe.Frame.ToSurface(deck));
			if (channelTo <= channelFrom)
			{
				return;
			}
			float keep = ViaductKit.PierThick / 2 + RailPierSpots.Clearance;
			int made = 0;
			GroundRecipe.Scratch scratch = new GroundRecipe.Scratch();
			foreach (float z in new[] { channelFrom - keep, channelTo + keep })
			{
				float d = z + span / 2;
				if (d < 4 || d > span - 4)
				{
					continue;
				}
				float walked = 0;
				for (int i = 1; i < n; i++)
				{
					float step = Vector3.Distance(track[i - 1], track[i]);
					if (walked + step >= d || i == n - 1)
					{
						float f = step > 1e-4f ? Mathf.Clamp01((d - walked) / step) : 0;
						Pier(plan.cell, false, track[i - 1], Vector3.Lerp(track[i - 1], track[i], f), track[i], $"Pier {++made} of {label}", stone, recipe, scratch, piers, out Standing _);
						break;
					}
					walked += step;
				}
			}
		}

		/// The rivers as channels in the recipe, and their courses for the water
		public static List<RiverCourse> Rivers(WorldGroundEdits edits, GroundRecipe recipe, WorldLakes lakes)
		{
			GroundFrame frame = recipe.Frame;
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
					// (smoothed in the recipe's own space: the strip's chart is flat, so the curve and its lengths are the ground's)
				Vector3 p0 = frame.FromSurface(line.points[Mathf.Max(i - 1, 0)]), p1 = frame.FromSurface(line.points[i]);
				Vector3 p2 = frame.FromSurface(line.points[i + 1]), p3 = frame.FromSurface(line.points[Mathf.Min(i + 2, n - 1)]);
					float length = Vector3.Distance(p1, p2);
					int steps = Mathf.Max(1, Mathf.CeilToInt(length / Spacing));
					// (the last stretch's own end too)
					int last = i == n - 2 ? steps : steps - 1;
					for (int s = 0; s <= last; s++)
					{
						float t = s / (float)steps;
						directions.Add(frame.Foot(Smooth(p0, p1, p2, p3, t)));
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
					Vector3 station = frame.ToSurface(frame.Lift(river.directions[i], recipe.BaseRadius));
					float surface = lakes.SurfaceAt(station, LakeNear);
					river.inLake[i] = !float.IsNaN(surface) && Mathf.Abs(river.bed[i] + LayoutRivers.WaterDepth - surface) <= LakeLevel;
					river.byLake[i] = river.inLake[i] || !float.IsNaN(lakes.SurfaceAt(station, LakeBeside));
				}
				rivers.Add(river);
			}

			Join(rivers, frame);
			foreach (RiverCourse river in rivers)
			{
				for (int i = 0; i < river.directions.Length - 1; i++)
				{
					recipe.Add(new ChannelReach
					{
						a = frame.Lift(river.directions[i], recipe.BaseRadius + river.bed[i]),
						b = frame.Lift(river.directions[i + 1], recipe.BaseRadius + river.bed[i + 1]),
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
		private static void Join(List<RiverCourse> rivers, GroundFrame frame)
		{
			const float cell = 16;
			Dictionary<Vector3Int, List<(int river, int station)>> byCell = new Dictionary<Vector3Int, List<(int, int)>>();
			Vector3Int Cell(Vector3 point) => new Vector3Int(Mathf.FloorToInt(point.x / cell), Mathf.FloorToInt(point.y / cell), Mathf.FloorToInt(point.z / cell));
			for (int r = 0; r < rivers.Count; r++)
			{
				for (int i = 0; i < rivers[r].directions.Length; i++)
				{
					Vector3Int key = Cell(frame.Lift(rivers[r].directions[i], frame.BaseRadius));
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
				Vector3 end = frame.Lift(river.directions[last], frame.BaseRadius);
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
								float away = Vector3.Distance(frame.Lift(rivers[other].directions[station], frame.BaseRadius), end);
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
			GroundFrame frame = recipe.Frame;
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
					Vector3 node = frame.FootOf(directions[from]);
					float reach = 0;
					for (int i = 1; i < count; i++)
					{
						reach = Mathf.Max(reach, frame.Apart(frame.FootOf(directions[from + i]), node));
					}
					Vector3 hub = frame.Lift(node, recipe.BaseRadius + recipe.HeightAt(node));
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
				Vector3 last = Vector3.zero, first = Vector3.zero;
				float lastHalf = 0, firstHalf = 0;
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
					Vector3 direction = frame.FootOf(directions[middle + i]);
					Vector3 at = frame.Lift(direction, recipe.BaseRadius + level);
					float half = frame.Apart(frame.FootOf(directions[from + i]), direction) + kerb;
					if (i > 0)
					{
						recipe.Add(new WayReach { a = last, b = at, halfA = lastHalf, halfB = half, look = look }, changed);
					}
					else
					{
						first = at;
						firstHalf = half;
					}
					last = at;
					lastHalf = half;
				}
				Paved(recipe, changed, first, firstHalf, look);
				Paved(recipe, changed, last, lastHalf, look);
				p += 2;
			}
			return recipe.Ways.Count - before;
		}

		/// How far past a junction tile's socket a way's end may lie and still be carried on to the tile's middle (m)
		private const float PavedPast = 8;

		/// A junction's paving, drawn in the ground as the ways are: a way that ends at a junction tile (a T, a Y, a
		/// crossroads) is carried on at its own width to the tile's middle, with a round of it there, so the ways run
		/// unbroken into one another in one look and the tile's own plate isn't drawn (DualContourWorld draws its planters).
		/// An end's the same (Majeric, 2026-11-27: "Yes, do those"): the way runs on to its middle and opens into the
		/// head's round, or a landing's, as its plate had it, a street's kerb running on round it; its walls, rails, gate
		/// and planters stand as they did
		private static void Paved(GroundRecipe recipe, HashSet<Vector3Int> changed, Vector3 end, float half, int look)
		{
			if (half <= 0)
			{
				return;
			}
			foreach (CellTile tile in recipe.PavedTiles)
			{
				if (Paved(recipe, changed, tile, end, half, look))
				{
					return;
				}
			}
			recipe.WayEnds.Add((end, half, look));
		}

		/// A tile whose paving is drawn in the ground, as its cell is read: kept for the ways read after it, and met with
		/// the ends of those read before
		private static void Paved(GroundRecipe recipe, HashSet<Vector3Int> changed, CellTile tile)
		{
			recipe.PavedTiles.Add(tile);
			recipe.WayEnds.RemoveAll(way => Paved(recipe, changed, tile, way.end, way.half, way.look));
		}

		/// A way's end carried on to a tile's middle, if it ends at that tile; whether it did
		private static bool Paved(GroundRecipe recipe, HashSet<Vector3Int> changed, CellTile tile, Vector3 end, float half, int look)
		{
			Vector3 foot = recipe.Frame.FootOf(tile.at);
			float away = recipe.Frame.Apart(foot, recipe.Frame.Foot(end));
			if (away > TileKit.All[tile.kind].Size / 2 + PavedPast)
			{
				return false;
			}
			Vector3 middle = recipe.Frame.Lift(foot, recipe.BaseRadius + recipe.HeightAt(foot));
			TileDefinition kind = TileKit.All[tile.kind];
			if (TileKit.IsEnd(kind))
			{
				// (the plate's own round: a head's as Tile/Dead End Plate has it unset, a landing's octagon as a round)
				float round = Mathf.Max(TileKit.IsLanding(kind) ? TileKit.LandingPaved + 0.2f : HeadRound, half);
				recipe.Add(new WayReach { a = end, b = middle, halfA = half, halfB = half, look = look }, changed);
				recipe.Add(new WayReach { a = middle, b = middle, halfA = round, halfB = round, look = look }, changed);
				return true;
			}
			// (no kerb across a junction: the ways' surfaces run into one another there, and a street's kerbs stop at it)
			recipe.Add(new WayReach { a = end, b = middle, halfA = half, halfB = half, look = look | NoKerb }, changed);
			recipe.Add(new WayReach { a = middle, b = middle, halfA = half * 1.4f, halfB = half * 1.4f, look = look | NoKerb }, changed);
			return true;
		}

		/// A look's mark for a street's surface drawn without its kerb (a junction's paving), above the kind and the province;
		/// the ground's shader reads it (EarthContoured)
		public const int NoKerb = 64;

		/// A turning head's round of paving (m), as Tile/Dead End Plate's Head Radius has it
		private const float HeadRound = 5.5f;

		/// Whether a tile's paving is drawn in the ground (a junction of ways, or a way's end), not as its plate
		public static bool PavedInGround(CellTile tile) =>
			tile.depth <= 0 && tile.kind < TileKit.All.Length && (TileKit.IsJunction(TileKit.All[tile.kind]) || TileKit.IsEnd(TileKit.All[tile.kind]));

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
					Facing(recipe.Frame, plan, yard.centre, yard.inward, out Vector3 _, out Vector3 foot, out Vector3 up, out Vector3 forward, out Vector3 right);
					Plot(recipe, changed, recipe.Frame.Lift(foot, recipe.BaseRadius + yard.level), right, forward, up, yard.half + YardPast, yard.half + YardPast, YardMargin);
				}
				foreach ((Vector2 centre, Vector2 along, float halfLength, float halfWidth) glass in farm.greenhouses)
				{
					float level = FarmPlanner.GlassPad(plan, recipe.Heights, glass, 0.6f).height;
					glassLevels.Add(level);
					Facing(recipe.Frame, plan, glass.centre, glass.along, out Vector3 _, out Vector3 foot, out Vector3 up, out Vector3 forward, out Vector3 right);
					Plot(recipe, changed, recipe.Frame.Lift(foot, recipe.BaseRadius + level), right, forward, up, glass.halfWidth + GroundRecipe.Apron, glass.halfLength + GroundRecipe.Apron, GlassMargin);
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
				Vector3 foot = recipe.Frame.FootOf(tile.at);
				Vector3 up = recipe.Frame.FootUp(foot);
				if (PavedInGround(tile))
				{
					Paved(recipe, changed, tile);
				}
				// The ground is held level under the plate, as far as the tile keeps clear, so the flat plate lies on it and
				// not half in it (Majeric, 2026-11-24: "paths are clipping the surface"). A ford's causeway lies in its
				// river's channel, which is the channel's to shape
				if (tile.depth <= 0 && tile.clear > 0)
				{
					Vector3 seat = recipe.Frame.Lift(foot, recipe.BaseRadius + recipe.HeightAt(foot));
					recipe.Add(new WayReach { a = seat + up * 0.001f, b = seat + up * 0.001f, halfA = tile.clear, halfB = tile.clear, unseen = true }, changed);
				}
				buildings.Add(new PlannedBuilding
				{
					cell = plan.cell, tile = tile, whole = true, planted = true, graph = $"World/Tiles/{asset}", kit = bake ?? $"World/Tiles/{asset}", bake = bake, inputs = inputs,
					label = Heliopause.GeometryNodes.TileKit.All[tile.kind].Name, at = recipe.Frame.Lift(foot, recipe.BaseRadius),
					forward = Vector3.ProjectOnPlane(recipe.Frame.FromSurfaceDirection(tile.at, tile.forward), up).normalized, up = up,
				});
			}
			foreach (CellTurnout turnout in plan.turnouts)
			{
				Vector3 centre = recipe.Frame.FromSurface(plan.ToWorld(turnout.centre));
				Vector3 foot = recipe.Frame.Foot(centre);
				Vector3 up = recipe.Frame.FootUp(foot);
				string graph = $"World/Rail/{LayoutEdges.TurnoutName(turnout.radius, turnout.side)}";
				buildings.Add(new PlannedBuilding
				{
					cell = plan.cell, turnout = turnout, whole = true, graph = graph, kit = graph, label = "Turnout", at = recipe.Frame.Lift(foot, recipe.BaseRadius + turnout.level + 0.04f),
					forward = Vector3.ProjectOnPlane(recipe.Frame.FromSurface(plan.ToWorld(turnout.centre + turnout.along * 10)) - centre, up).normalized, up = up,
				});
			}
			for (int f = 0; f < plan.features.Count; f++)
			{
				CellFeature feature = plan.features[f];
				bool composed = LayoutEdges.IsComposed(feature, out bool village);
				bool farmBuilding = feature.kind == CellFeatureKind.FarmBuilding;
				bool glassHouse = feature.kind == CellFeatureKind.CropPatch && feature.species == (byte)FieldCrop.Greenhouse;
				Vector2 facing = new Vector2(Mathf.Cos(feature.facing), Mathf.Sin(feature.facing));
				Facing(recipe.Frame, plan, feature.at, facing, out Vector3 chartFoot, out Vector3 under, out Vector3 up, out Vector3 forward, out Vector3 right);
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
					buildings.Add(new PlannedBuilding { cell = plan.cell, feature = feature, index = f, whole = true, planted = true, at = recipe.Frame.Lift(under, recipe.BaseRadius), forward = forward, up = up });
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
					Plot(recipe, changed, recipe.Frame.Lift(under, recipe.BaseRadius + level), right, forward, up, flat, flat, hero ? 6 : Mathf.Clamp((high - low) * 0.6f, 10, 30));
				}

				// Anything else on a plot of its own: the mean of the natural ground over its foot, its middle, corners and sides
				if (float.IsNaN(level))
				{
					level = 0;
					for (int z = -1; z <= 1; z++)
					{
						for (int x = -1; x <= 1; x++)
						{
							level += recipe.HeightAt(chartFoot + right * (x * feature.size.x / 2) + forward * (z * feature.size.z / 2));
						}
					}
					level /= 9;
					Plot(recipe, changed, recipe.Frame.Lift(under, recipe.BaseRadius + level), right, forward, up, feature.size.x / 2 + GroundRecipe.Apron, feature.size.z / 2 + GroundRecipe.Apron,
						Mathf.Clamp(Mathf.Max(feature.size.x, feature.size.z) * 0.9f, 6, 14));
				}
				buildings.Add(new PlannedBuilding { cell = plan.cell, feature = feature, index = f, village = village, whole = !composed, at = recipe.Frame.Lift(under, recipe.BaseRadius + level), forward = forward, up = up });
			}
			return buildings;
		}

		/// A cell's hedges, walls and fences, as the layout lays them (every piece of LayoutEdges.Prepared that is not a
		/// way): each a run of directions, stood on the ground by Stand once the recipe is whole
		public static List<PlannedBuilding> Borders(LayoutEdges.Prepared prepared, GroundFrame frame)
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
					run[i] = frame.FootOf(prepared.directions[from + i]);
				}
				borders.Add(new PlannedBuilding { cell = prepared.plan.cell, border = kind, label = what, run = run, up = frame.Up(run[0] + run[count - 1]) });
			}
			return borders;
		}

		/// What each claim keeps off its ground, for the rivers' dressing: read on the main thread before the first round
		/// (ClaimRules.Load finds its path there the first time)
		public static ClaimRules Rules;

		/// A cell's rivers' dressing as the first world stands it (LayoutRivers.DressingOf: river grass and reeds seeded
		/// along the banks, gravel inside the bends, rocks at the cut banks and in the rapids), each thing planted on this
		/// world's own ground
		public static List<PlannedBuilding> Dressing(CellPack.Reader reader, WorldCells cells, int cell, GroundRecipe recipe)
		{
			Rules ??= ClaimRules.Load(DualContourWorld.Body);
			List<PlannedBuilding> planted = new List<PlannedBuilding>();
			GroundRecipe.Scratch scratch = new GroundRecipe.Scratch();
			foreach (LayoutRivers.Dressed thing in LayoutRivers.DressingOf(reader, cells, cell, Rules))
			{
				LayoutRivers.Dressed stands = thing;
				if (!thing.graph.Contains("Rock"))
				{
					// The bank's plants drawn in to the water's edge (Majeric, 2026-11-27: "make the plants closer to the
					// river's edge"): the first world's band starts up its own bank, wider than this world's cut one, so each
					// plant keeps its place along the river and BankKept of its distance from the water
					Vector3 foot = recipe.Frame.FootOf(thing.at);
					Vector3 up = recipe.Frame.FootUp(foot);
					Vector3 at = recipe.Frame.Lift(foot, recipe.BaseRadius + recipe.HeightAt(foot));
					if (recipe.WaterEdge(at, scratch, out Vector3 middle, out float edge))
					{
						Vector3 aside = Vector3.ProjectOnPlane(at - middle, up);
						float away = aside.magnitude - edge;
						if (away > 0 && aside.sqrMagnitude > 1e-6f)
						{
							// (a dressed thing stands in the surface's own space until Dressed brings it in)
							stands.at = recipe.Frame.ToSurface(middle + aside.normalized * (edge + away * BankKept));
						}
					}
				}
				planted.Add(Dressed(stands, cell, recipe));
			}
			return planted;
		}

		/// How much of its distance from the water's edge a bank's plant keeps
		private const float BankKept = 0.3f;

		private static PlannedBuilding Dressed(LayoutRivers.Dressed thing, int cell, GroundRecipe recipe)
		{
			Vector3 foot = recipe.Frame.FootOf(thing.at);
			Vector3 up = recipe.Frame.FootUp(foot);
			Vector3 forward = Vector3.ProjectOnPlane(Quaternion.AngleAxis(thing.turn * Mathf.Rad2Deg, up) * Vector3.Cross(up, Vector3.right), up);
			return new PlannedBuilding
			{
				cell = cell, whole = true, planted = true, dressing = true, shadows = thing.shadows, graph = thing.graph, bake = thing.key,
				kit = thing.shadows ? thing.key + ", shadowed" : thing.key, inputs = new Dictionary<string, object> { ["Seed"] = thing.seed }, label = thing.graph,
				at = recipe.Frame.Lift(foot, recipe.BaseRadius), up = up, forward = forward.sqrMagnitude > 1e-6f ? forward.normalized : Vector3.Cross(up, Vector3.forward).normalized,
				scale = Vector3.one * thing.scale,
			};
		}

		/// How far inside a headwall's thickness the ground's bank stops (m: the wall is 2 m thick, and the ground's cells
		/// wander by most of a metre), and how near the track's height the ground must stand at a crossing for the line to
		/// be on the ground there, on its bank or in its cutting, not carried over or bored under (m)
		private const float FaceIn = 0.9f, OnTheLine = 2;

		/// The graphs of the layout's culvert face and of its metre block
		public const string BankFaceGraph = "World/Rail/Rail Bank Face", BlockGraph = "World/Rail/Rail Block";

		/// Where a railway crosses a river in a cell, the stonework the first world stands there (LayoutEdges.RiverCrossings,
		/// by its own rules and sizes): on a bank over a stream, the kit's Bank Face, a headwall at each toe of the bank
		/// with the stream's arch in it, a barrel between, an apron and wing walls; in a cutting under a stream, a trough
		/// carrying the stream over the line. Whether the line is on the ground there is asked of this world's ground,
		/// which banks track the layout carries (BankUpTo). The ground is stopped square behind each headwall (FaceCut).
		/// No Passage for a riverside walk yet
		public static List<PlannedBuilding> RiverCrossings(CellPlan plan, GroundRecipe recipe, HashSet<Vector3Int> changed)
		{
			List<PlannedBuilding> made = new List<PlannedBuilding>();
			if (plan.corners == null)
			{
				return made;
			}
			GroundRecipe.Scratch scratch = new GroundRecipe.Scratch();
			int faces = 0, troughs = 0;
			string province = LayoutEdges.ProvinceOf(plan);
			Color stone = PathStyle.Stone(province);
			Vector3 Point(Vector2 local, float height) => recipe.Frame.Lift(recipe.Frame.FootOf(plan.ToWorld(local)), recipe.BaseRadius + height);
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
							if (!LayoutEdges.Meet(rail.points[a], rail.points[a + 1], river.points[b], river.points[b + 1], out float s, out float u))
							{
								continue;
							}
							Vector2 at = Vector2.Lerp(rail.points[a], rail.points[a + 1], s);
							if (!LayoutEdges.Inside(plan.corners, at) || rail.bore != null && rail.bore[a] && rail.bore[a + 1])
							{
								continue;
							}
							float track = Mathf.Lerp(rail.track[a], rail.track[a + 1], s);
							float bed = Mathf.Lerp(river.editHeight[b], river.editHeight[b + 1], u);
							if (float.IsNaN(track) || float.IsNaN(bed))
							{
								continue;
							}
							Vector3 centre = Point(at, bed);
							Vector3 up = recipe.Frame.Up(centre);
							// (the line on the ground here: this world's bank's top, or its cutting's floor)
							if (Mathf.Abs(recipe.RadiusAt(recipe.Frame.Foot(centre), scratch) - recipe.BaseRadius - track) > OnTheLine)
							{
								continue;
							}
							bool bank = track - bed >= LayoutEdges.CulvertOver;
							if (!bank && track > bed - LayoutEdges.TroughUnder)
							{
								continue;
							}
							Vector3 along = Vector3.ProjectOnPlane(Point(rail.points[a + 1], track) - Point(rail.points[a], track), up).normalized;
							Vector3 flow = Vector3.ProjectOnPlane(Point(river.points[b + 1], bed) - Point(river.points[b], bed), up).normalized;
							float width = Mathf.Lerp(river.widths[b], river.widths[b + 1], u);
							float half = rail.editHalf != null ? Mathf.Lerp(rail.editHalf[a], rail.editHalf[a + 1], s) : float.NaN;
							half = float.IsNaN(half) ? GroundRecipe.BoreHalf : Mathf.Max(half, GroundRecipe.BoreHalf);
							if (!bank)
							{
								troughs++;
								Quaternion looks = Quaternion.LookRotation(flow, up);
								Matrix4x4 frame = Matrix4x4.TRS(centre, looks, Vector3.one);
								foreach ((string label, Vector3 least, Vector3 size) in LayoutEdges.TroughBlocks(up, along, flow, width, half, bed - track))
								{
									made.Add(new PlannedBuilding
									{
										cell = plan.cell, whole = true, dressing = true, shadows = true, graph = BlockGraph, stone = stone * LayoutEdges.WallShade,
										kit = $"Rail Block in {ColorUtility.ToHtmlStringRGB(stone * LayoutEdges.WallShade)}", label = $"Trough {troughs}, {label}",
										at = frame.MultiplyPoint3x4(least), up = up, forward = flow, scale = size,
									});
								}
								continue;
							}
							Vector3 side = Vector3.Cross(up, along);
							Quaternion rotation = Quaternion.LookRotation(side, up);
							Vector3 right = rotation * Vector3.right;
							// (the stream's way through, turned to run out along +z; its skew off square to the line, up to the kit's steepest)
							if (Vector3.Dot(flow, side) < 0)
							{
								flow = -flow;
							}
							float skew = Mathf.Clamp(Mathf.Atan2(Vector3.Dot(flow, right), Vector3.Dot(flow, side)) * Mathf.Rad2Deg, -LayoutEdges.SteepestSkew, LayoutEdges.SteepestSkew);
							Vector3 across = right * Mathf.Cos(skew * Mathf.Deg2Rad) - side * Mathf.Sin(skew * Mathf.Deg2Rad);
							float over = track - bed;
							Dictionary<string, object> inputs = LayoutEdges.BankFaceInputs(plan, width, half, over, skew, stone, province, out float inner, out float reach);
							recipe.Add(new FaceCut { centre = centre, side = side, across = across, inner = inner + FaceIn, reach = reach, far = half + GroundRecipe.FillRun * over + 6 }, changed);
							faces++;
							made.Add(new PlannedBuilding
							{
								cell = plan.cell, whole = true, dressing = true, shadows = true, graph = BankFaceGraph, kit = $"Bank Face {faces}, cell {plan.cell}", inputs = inputs,
								label = $"Bank Face {faces}{(over < BankFace.StandardOver ? ", Low Arch" : "")}", at = centre, up = up, forward = side, scale = Vector3.one,
							});
						}
					}
				}
			}
			return made;
		}

		/// A first look over a cell for a lake is this coarse (m): the height grid's triangles under a lake are wider
		private const float ShoreLook = 12;

		/// The grass and stones round the shores of a cell's lakes, as the first world seeds them (LayoutRivers.ShoreDressing):
		/// the spots are this world's own to find, a grid over the cell's ground kept where the ground lies from a little
		/// under a lake's surface to a little over it. Nothing for a cell with no lake
		public static List<PlannedBuilding> Shores(CellPlan plan, GroundRecipe recipe)
		{
			List<PlannedBuilding> planted = new List<PlannedBuilding>();
			if (plan.corners == null || plan.corners.Length < 3)
			{
				return planted;
			}
			Rules ??= ClaimRules.Load(DualContourWorld.Body);
			Vector2 low = plan.corners[0], high = plan.corners[0];
			foreach (Vector2 corner in plan.corners)
			{
				low = Vector2.Min(low, corner);
				high = Vector2.Max(high, corner);
			}
			GroundRecipe.Scratch scratch = new GroundRecipe.Scratch();
			// (whether any lake lies over the cell at all, before the fine grid)
			bool any = false;
			for (float y = low.y; y <= high.y && !any; y += ShoreLook)
			{
				for (float x = low.x; x <= high.x && !any; x += ShoreLook)
				{
					any = !float.IsNaN(LakeOver(plan, recipe, scratch, new Vector2(x, y), out Vector3 _));
				}
			}
			if (!any)
			{
				return planted;
			}
			List<Vector3> spots = new List<Vector3>();
			List<float> above = new List<float>();
			for (float y = low.y; y <= high.y; y += LayoutRivers.ShoreSpots)
			{
				// (a thread's facets are kept for a box of the ground: let go each row, so the list stays short)
				scratch.met.Clear();
				scratch.facets.Clear();
				scratch.any = false;
				for (float x = low.x; x <= high.x; x += LayoutRivers.ShoreSpots)
				{
					Vector2 local = new Vector2(x, y);
					if (!Within(plan.corners, local))
					{
						continue;
					}
					float surface = LakeOver(plan, recipe, scratch, local, out Vector3 at);
					float rise = recipe.Frame.Level(at) - recipe.BaseRadius - surface;
					if (float.IsNaN(surface) || rise < -LayoutRivers.ShoreUnder || rise > LayoutRivers.ShoreOver)
					{
						continue;
					}
					// (the layout's dressing and claims ask in the surface's own space)
					spots.Add(recipe.Frame.ToSurface(at));
					above.Add(rise);
				}
			}
			foreach (LayoutRivers.Dressed thing in LayoutRivers.ShoreDressing(spots, above, plan.cell, (at, who) => Rules.Allows(plan, at, who)))
			{
				planted.Add(Dressed(thing, plan.cell, recipe));
			}
			return planted;
		}

		/// The surface of the lake over a point of a cell's plan (m; NaN with none), and the natural ground there
		private static float LakeOver(CellPlan plan, GroundRecipe recipe, GroundRecipe.Scratch scratch, Vector2 local, out Vector3 at)
		{
			Vector3 foot = recipe.Frame.FootOf(plan.ToWorld(local));
			at = recipe.Frame.Lift(foot, recipe.BaseRadius + recipe.HeightAt(foot));
			recipe.Natural(at, scratch);
			return scratch.last.lake;
		}

		/// Whether a point lies inside a cell's outline, both in the cell's own frame
		private static bool Within(Vector2[] corners, Vector2 point)
		{
			bool inside = false;
			for (int i = 0, j = corners.Length - 1; i < corners.Length; j = i++)
			{
				if (corners[i].y > point.y != corners[j].y > point.y && point.x < (corners[j].x - corners[i].x) * (point.y - corners[i].y) / (corners[j].y - corners[i].y) + corners[i].x)
				{
					inside = !inside;
				}
			}
			return inside;
		}

		/// How far into the ground a planted thing's foot and a border's are set (m), so none shows a gap under it where
		/// the ground falls away between its points
		public const float PlantedSink = 0.05f, BorderSink = 0.12f;

		/// How much of a boulder's size stands over the water where the stream is deeper than it (its foot that far under)
		private const float BoulderShows = 0.35f;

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
					planned.run[i] = recipe.Frame.Lift(planned.run[i], recipe.RadiusAt(planned.run[i], scratch) - BorderSink);
				}
				planned.at = (planned.run[0] + planned.run[planned.run.Length - 1]) / 2;
				return;
			}
			// (a tile's plate lies on the ground, a little over it so the two are never one surface)
			Vector3 foot = recipe.Frame.FootUnder(planned.at, planned.up);
			float ground = recipe.RadiusAt(foot, scratch);
			if (planned.dressing && planned.shadows)
			{
				// A boulder in the stream breaks the water (Majeric, 2026-11-27: "finish rivers"): where the bed lies deeper
				// under the water than it would show over, it is stood up to show BoulderShows of its size
				float deep = scratch.bed - GroundRecipe.BedOver;
				ground += Mathf.Max(0, deep - BoulderShows * planned.scale.x);
			}
			planned.at = recipe.Frame.Lift(foot, ground + (planned.tile != null ? TileLift : -PlantedSink));
		}

		/// How far past a yard's square its ground is held (m), and how far past that it eases back to the ground round it;
		/// a greenhouse's bed's easing
		private const float YardPast = 1, YardMargin = 12, GlassMargin = 8;

		/// The frame of something standing at a point of a cell's plan and facing a way in it, in the recipe's space: the
		/// point, the foot of its up line, up, and forward and right along the ground
		private static void Facing(GroundFrame frame, CellPlan plan, Vector2 at, Vector2 facing, out Vector3 point, out Vector3 foot, out Vector3 up, out Vector3 forward,
			out Vector3 right)
		{
			point = frame.FromSurface(plan.ToWorld(at));
			foot = frame.Foot(point);
			up = frame.FootUp(foot);
			forward = Vector3.ProjectOnPlane(frame.FromSurface(plan.ToWorld(at + facing)) - point, up).normalized;
			if (forward.sqrMagnitude < 0.5f)
			{
				forward = Aside(up);
			}
			right = Vector3.Cross(up, forward);
		}

		/// Some way along the ground where nothing else says which: across the world's y axis, or its x where up is y itself
		/// (the strip's up everywhere)
		private static Vector3 Aside(Vector3 up)
		{
			Vector3 side = Vector3.Cross(up, Vector3.up);
			if (side.sqrMagnitude < 1e-12f)
			{
				side = Vector3.Cross(up, Vector3.right);
			}
			return side.normalized;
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
				GroundFrame frame = recipe.Frame;
				Vector3[] directions = new Vector3[count];
				float[] tops = new float[count];
				for (int i = 0; i < count; i++)
				{
					directions[i] = frame.FootOf(prepared.directions[from + i]);
					// (the ends from the ground as the recipe leaves it: a channel's bank is cut back under where the way stops)
					bool end = i == 0 || i == count - 1;
					tops[i] = (end ? recipe.RadiusAt(directions[i], scratch) : recipe.BaseRadius + recipe.HeightAt(directions[i])) + CrossingLift;
				}
				float span = frame.Apart(directions[count - 1], directions[0]);
				float level = float.IsNaN(track) ? float.NaN : recipe.BaseRadius + track;
				float[] profile = LayoutEdges.CrossingProfile(bridge, tops, 0, count, span, level);
				Vector3[] deck = new Vector3[count];
				for (int i = 0; i < count; i++)
				{
					deck[i] = frame.Lift(directions[i], profile[i]);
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
					float water = WayCrossings.RiverAt(plan, plan.ToLocal(frame.ToSurface(crossing.middle)), 2, out float river) ? top - (recipe.BaseRadius + river) : 1.6f;
					float bed = Mathf.Max(water + 0.6f, top - recipe.RadiusAt(directions[count / 2], scratch));
					string province = LayoutEdges.ProvinceOf(plan);
					(float channelFrom, float channelTo) = LayoutEdges.Channel(plan, frame.ToSurface(deck));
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
						recipe.Add(new WayReach { a = frame.Lift(directions[i - 1], a), b = frame.Lift(directions[i], b), halfA = width / 2, halfB = width / 2, look = WayLook(what, LayoutEdges.ProvinceOf(plan)) }, changed);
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
			float level = recipe.Frame.Level(building.at);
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
