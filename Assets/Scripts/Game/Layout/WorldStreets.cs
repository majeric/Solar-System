using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Layout
{
	/// The kinds of path inside a settlement: streets on the cell edges between its cells, a path round its outline,
	/// and terrace paths along the slope between benches
	public enum PathKind : byte
	{
		None,
		Street,
		Edge,
		Terrace,

		/// A path through a city's park or green wedge, cell middle to cell middle (CityRoles)
		Park,

		/// A walk along a river's bank where the bank is a settlement's (RiverWalks)
		RiverWalk,
	}

	/// The inside-settlements layer's settings, tunable in the World Layout window
	[System.Serializable]
	public struct StreetSettings
	{
		[Tooltip("A street's width (m), on the cell edges between a settlement's cells")]
		[Range(2, 16)] public float StreetWidth;

		[Tooltip("The path round a settlement's outline (m wide)")]
		[Range(1, 10)] public float EdgePathWidth;

		[Tooltip("A terrace path's width (m), along the slope between benches")]
		[Range(1, 6)] public float TerracePathWidth;

		[Tooltip("The plot size aimed at in the old core, the settlement's centre (m²)")]
		[Range(50, 1000)] public float CorePlot;

		[Tooltip("The plot size aimed at from the outer ring on (m²): later building, on larger, more regular plots")]
		[Range(100, 3000)] public float OuterPlot;

		[Tooltip("The ring of cells (counted out from the centre) where the plots reach their outer size")]
		[Range(1, 10)] public int OuterRing;

		[Tooltip("A block deeper than twice this (m) is first cut lengthwise, so every plot keeps a street in front")]
		[Range(8, 60)] public float PlotDepth;

		[Tooltip("How irregular the old core's cuts are (share of a cut's length it may move, and its turn)")]
		[Range(0, 0.5f)] public float CoreJitter;

		[Tooltip("How irregular the outer rings' cuts are")]
		[Range(0, 0.5f)] public float OuterJitter;

		[Tooltip("Plots smaller than this (m²) are left as open ground")]
		[Range(5, 200)] public float SmallestPlot;

		[Tooltip("Change for a different cut of plots")]
		public int Seed;

		public static StreetSettings Default => new StreetSettings
		{
			StreetWidth = 6, EdgePathWidth = 4, TerracePathWidth = 2.5f, CorePlot = 150, OuterPlot = 700, OuterRing = 4, PlotDepth = 22, CoreJitter = 0.3f,
			OuterJitter = 0.05f, SmallestPlot = 40, Seed = 1,
		};
	}

	/// A straight path inside a settlement, on the planet
	public class StreetPath
	{
		public PathKind kind;
		public Vector3 a;
		public Vector3 b;
		public float width;
	}

	/// A plot: a settlement's piece of ground with a path in front of it, for one building and its garden
	public class Plot
	{
		public int settlement;
		public int cell;
		public int ring;
		public Vector3[] corners;
	}

	/// A bench: one strip of a terraced settlement's block, between its terrace paths, levelled at the ground's height
	/// at its middle
	public class Bench
	{
		public int cell;
		public float level;
		public Vector3[] corners;
	}

	/// Inside the settlements: streets on the cell edges between a settlement's cells and a path round its outline,
	/// terrace paths along the slope where it is terraced, and the blocks between them cut into plots. A block is its
	/// cell (Voronoi cells are convex) drawn in from each edge by half the path there, then split into strips by the
	/// terrace paths; each strip is cut in two again and again across its length, as CityEngine and Watabou's city
	/// generator cut lots, until the plots are the size aimed at: small and irregular in the old core, larger and
	/// regular in the later rings round it (Majeric, 2026-10-22: towns are built in layers over time). A block deeper
	/// than twice the plot depth is first cut once lengthwise, so every plot keeps a path in front. Plots that would
	/// lie on a railway, river, crossing or other claimed spot are left as open ground. In a terraced settlement each
	/// strip is a bench, levelled at its middle's height; the terrace paths keep the natural slope between them, so
	/// the ground's terraces follow the paths and every plot sits on one bench
	public class WorldStreets
	{
		private const int Magic = 0x54535049; // "IPST"
		private const int Version = 2;

		public readonly StreetSettings Settings;
		public readonly StreetPath[] Paths;
		public readonly Plot[] Plots;
		public readonly Bench[] Benches;

		public WorldStreets(StreetSettings settings, StreetPath[] paths, Plot[] plots, Bench[] benches)
		{
			Settings = settings;
			Paths = paths;
			Plots = plots;
			Benches = benches;
		}

		public static WorldStreets Lay(WorldHeights heights, WorldCells cells, WorldSettlements settlements, WorldClaims claims, WorldGroundEdits edits, WorldRoutes routes,
			StreetSettings settings, ClaimRules rules = null, WorldLanes lanes = null, WorldCorridors corridors = null, CellRole[] roles = null, int[] squareOf = null)
		{
			rules ??= ClaimRules.Default;
			ISurface surface = cells.Surface;
			claims.Candidates(cells, out List<int>[] lineCandidates, out List<int>[] spotCandidates);
			// The ground every meeting already holds: each town way's crossing asks it, and holds its own once granted
			MeetingGrounds grounds = MeetingGrounds.From(claims, corridors, true, heights, cells, settlements);
			passages = Passages(edits);
			List<int> none = new List<int>();
			List<StreetPath> paths = new List<StreetPath>();
			List<Plot> plots = new List<Plot>();
			List<Bench> benches = new List<Bench>();
			List<int> stationCells = new List<int>();
			for (int c = 0; c < cells.Count; c++)
			{
				int s = settlements.SettlementOf[c];
				if (s < 0)
				{
					continue;
				}
				Vector3 seed = cells.Seeds[c];
				int corners = cells.CornerCount(c);
				Vector2[] outline = new Vector2[corners];
				for (int k = 0; k < corners; k++)
				{
					outline[k] = surface.ToLocal(seed, cells.Corner(c, k));
				}

				// The block: the cell drawn in from each edge by half the path along it. A way runs between its corners' nodes,
				// which may be merged junctions (WorldLanes.Merged): the block is drawn in from that line too, and a way merged
				// away is gone (its junction's patch takes its place)
				List<Vector2> block = new List<Vector2>(outline);
				CellRole own = roles != null ? roles[c] : CellRole.None;
				for (int k = 0; k < corners; k++)
				{
					Vector2 a = outline[k];
					Vector2 b = outline[(k + 1) % corners];
					bool inside = settlements.SettlementOf[cells.Neighbour(c, k)] == s;
					float width = inside ? settings.StreetWidth : settings.EdgePathWidth;
					// (in a city laid out by role, a street only between built cells, a path where green meets them, nothing between green ones
					// nor round the green's outline: the park runs on into the fields)
					if (own != CellRole.None)
					{
						width = inside ? WayBetween(own, roles[cells.Neighbour(c, k)], settings) : CityRoles.Open(own) ? 0 : width;
						if (width <= 0)
						{
							continue;
						}
					}
					int from = cells.CellCorners[cells.Start[c] + k], to = cells.CellCorners[cells.Start[c] + (k + 1) % corners];
					Vector3 nodeA = lanes != null ? lanes.NodeAt(cells, from) : cells.Corners[from];
					Vector3 nodeB = lanes != null ? lanes.NodeAt(cells, to) : cells.Corners[to];
					bool gone = nodeA == nodeB;
					if (!gone && (!inside || c < cells.Neighbour(c, k)) && !OverRailBridge(nodeA, nodeB, width, claims, spotCandidates[c] ?? none) &&
					    !KeptOff(nodeA, nodeB, width, claims, rules, spotCandidates[c] ?? none))
					{
						foreach ((Vector3 pieceA, Vector3 pieceB) in Asked(claims.WayPieces(nodeA, nodeB, width / 2 + ClaimRules.TownVerge, rules, Bridged(nodeA, nodeB, lineCandidates[c] ?? none, claims, surface)),
							         width, false, lineCandidates[c] ?? none, claims, grounds, surface))
						{
							paths.Add(new StreetPath { kind = inside && width >= settings.StreetWidth ? PathKind.Street : PathKind.Edge, a = pieceA, b = pieceB, width = width });
						}
					}
					block = Clip(block, a, Inward(a, b, outline), width / 2);
					if (!gone && (nodeA != cells.Corners[from] || nodeB != cells.Corners[to]))
					{
						Vector2 na = surface.ToLocal(seed, nodeA), nb = surface.ToLocal(seed, nodeB);
						block = Clip(block, na, Inward(na, nb, outline), width / 2);
					}
				}
				if (block.Count < 3)
				{
					continue;
				}

				// A station's cell has no plots, and its ground stays its own but for a bench round the platform (PlatformBench);
				// before the railway is shaped, one level floor at the routed ground
				int station = routes != null ? System.Array.IndexOf(routes.Stations, c) : -1;
				if (station >= 0 && corridors != null)
				{
					PlatformBenches(c, cells, corridors, heights, settlements, claims, benches);
					stationCells.Add(c);
					continue;
				}
				if (station >= 0)
				{
					Vector3[] level = new Vector3[block.Count];
					for (int i = 0; i < block.Count; i++)
					{
						level[i] = surface.ToWorld(seed, block[i]);
					}
					benches.Add(new Bench { cell = c, level = routes.StationLevels[station], corners = level });
					continue;
				}

				// A city laid out by role: its own paths and plots (CityRoles)
				if (own != CellRole.None)
				{
					Planned(c, own, block, heights, cells, settlements, claims, rules, roles, squareOf, settings, lineCandidates, spotCandidates, paths, plots, grounds);
					continue;
				}

				// Terrace paths along the slope, one bench apart, where the settlement is terraced
				List<List<Vector2>> strips = new List<List<Vector2>> { block };
				if (edits != null && edits.Steps[s] > 0)
				{
					const float probe = 20;
					float hx = heights.HeightAt(surface.ToWorld(seed, new Vector2(probe, 0))) - heights.HeightAt(surface.ToWorld(seed, new Vector2(-probe, 0)));
					float hy = heights.HeightAt(surface.ToWorld(seed, new Vector2(0, probe))) - heights.HeightAt(surface.ToWorld(seed, new Vector2(0, -probe)));
					Vector2 uphill = new Vector2(hx, hy) / (2 * probe);
					if (uphill.magnitude > 0.01f)
					{
						strips = Terraces(block, uphill.normalized, edits.Settings.BenchDepth, settings.TerracePathWidth, surface, seed, paths);
					}
				}

				// Each strip of a terraced settlement a bench, level at its middle's height
				if (edits != null && edits.Steps[s] > 0)
				{
					foreach (List<Vector2> strip in strips)
					{
						Vector2 middle = Vector2.zero;
						Vector3[] world = new Vector3[strip.Count];
						for (int i = 0; i < strip.Count; i++)
						{
							middle += strip[i] / strip.Count;
							world[i] = surface.ToWorld(seed, strip[i]);
						}
						benches.Add(new Bench { cell = c, level = heights.HeightAt(surface.ToWorld(seed, middle)), corners = world });
					}
				}

				// Each strip cut into plots, the size aimed at growing ring by ring out from the centre
				int ring = Mathf.Max(0, settlements.Ring[c]);
				float share = Mathf.Clamp01((float)ring / settings.OuterRing);
				float target = Mathf.Lerp(settings.CorePlot, settings.OuterPlot, share);
				float jitter = Mathf.Lerp(settings.CoreJitter, settings.OuterJitter, share);
				System.Random random = new System.Random(c * 7919 + settings.Seed);
				List<List<Vector2>> pieces = new List<List<Vector2>>();
				foreach (List<Vector2> strip in strips)
				{
					Cut(strip, target, jitter, settings.PlotDepth, false, random, pieces);
				}
				foreach (List<Vector2> piece in pieces)
				{
					if (Area(piece) < settings.SmallestPlot)
					{
						continue;
					}
					Vector3[] world = new Vector3[piece.Count];
					for (int i = 0; i < piece.Count; i++)
					{
						world[i] = surface.ToWorld(seed, piece[i]);
					}
					if (OnClaim(world, claims, rules, lineCandidates[c] ?? none, spotCandidates[c] ?? none))
					{
						continue;
					}
					plots.Add(new Plot { settlement = s, cell = c, ring = ring, corners = world });
				}
			}
			// Each station's street once every cell's streets are laid, so it finds those of cells laid after its own
			foreach (int c in stationCells)
			{
				StationStreets(c, cells, corridors, heights, settlements, claims, rules, grounds, lineCandidates[c] ?? none, settings, paths);
			}
			if (surface == SphereSurface.Instance)
			{
				SetBack(plots, RiverWalks(cells, settlements, claims, rules, lineCandidates, paths, grounds), cells);
			}
			LastAsking = $"{grounds.Granted} crossings granted their ground, {grounds.Refused} refused";
			return new WorldStreets(settings, paths.ToArray(), plots.ToArray(), benches.ToArray());
		}

		/// A river walk's width (m), and how far it keeps from its river's claim (m)
		public const float RiverWalkWidth = 2.5f, RiverWalkClear = 3;

		/// A town way crosses a river on a bridge where it crosses this squarely at least (the sine of its angle to the river: within
		/// about 53 degrees of square, a skew bridge, its deck straight along the way; LayoutEdges builds it to the same); a more
		/// skewed one is still cut back short
		public const float BridgeSine = 0.6f;

		/// How far round a bridged crossing the river no longer cuts its way (m), past the river's own half width
		private const float BridgeReach = 12;

		/// The claims a way is cut round, less the rivers it crosses squarely enough to bridge: a street meets a river at a bridge
		/// (LayoutEdges builds it), not at two stubs facing each other across the water (Majeric, 2026-11-05: solve "the street,
		/// river walk and water" meeting). Near the crossing every piece of that river is left out, so its strips don't cut the way
		/// either side of it
		private static List<int> Bridged(Vector3 a, Vector3 b, List<int> candidates, WorldClaims claims, ISurface surface)
		{
			List<int> kept = null;
			Vector2 way = surface.ToLocal(a, b);
			foreach (int i in candidates)
			{
				LineClaim line = claims.SegmentOf(i, out int s);
				if (line.kind != ClaimKind.River)
				{
					continue;
				}
				Vector2 p = surface.ToLocal(a, line.points[s]), q = surface.ToLocal(a, line.points[s + 1]);
				if (!Crossing(Vector2.zero, way, p, q, out float t, out float _))
				{
					continue;
				}
				Vector2 river = (q - p).normalized;
				if (Mathf.Abs(way.normalized.x * river.y - way.normalized.y * river.x) < BridgeSine)
				{
					continue;
				}
				Vector2 at = way * t;
				kept ??= new List<int>(candidates);
				kept.RemoveAll(other =>
				{
					LineClaim near = claims.SegmentOf(other, out int segment);
					return near == line && ClaimRules.Distance(at, surface.ToLocal(a, near.points[segment]), surface.ToLocal(a, near.points[segment + 1]), out float _) <
						near.HalfWidth(segment, 0) + BridgeReach;
				});
			}
			return kept ?? candidates;
		}

		/// A river walk keeps a point where its river has turned this much since the last it kept (degrees), or come this far (m)
		private const float WalkTurn = 12, WalkStretch = 40;

		/// The walks along the rivers through the settlements (docs/world-plan.md, the path types: "River walk"): a path along
		/// each bank just outside the river's claim, wherever both its ends are a settlement's, its points eased round the river's
		/// bends, in pieces clear of what keeps ways off. Each piece, with the way away from its river
		private static List<(Vector3 a, Vector3 b, Vector3 away)> RiverWalks(WorldCells cells, WorldSettlements settlements, WorldClaims claims, ClaimRules rules,
			List<int>[] lineCandidates, List<StreetPath> paths, MeetingGrounds grounds)
		{
			ISurface surface = cells.Surface;
			float level = surface.Level(cells.Seeds[0]);
			List<(Vector3, Vector3, Vector3)> walks = new List<(Vector3, Vector3, Vector3)>();
			List<int> none = new List<int>();
			int firstWalk = paths.Count;
			foreach (LineClaim line in claims.Lines)
			{
				int n = line.points.Length;
				if (line.kind != ClaimKind.River || n < 2)
				{
					continue;
				}
				foreach (float side in new[] { 1f, -1f })
				{
					List<(Vector3 at, Vector3 away)> kept = new List<(Vector3, Vector3)>();
					Vector3 lastAlong = Vector3.zero;
					for (int i = 0; i < n; i++)
					{
						Vector3 p = line.points[i];
						Vector3 up = surface.Up(p);
						Vector3 along = Vector3.ProjectOnPlane(line.points[Mathf.Min(i + 1, n - 1)] - line.points[Mathf.Max(i - 1, 0)], up).normalized;
						Vector3 away = Vector3.Cross(up, along) * side;
						Vector3 at = surface.At(surface.Foot(p + away * (line.widths[i] / 2 + line.margin + RiverWalkClear + RiverWalkWidth / 2)), level);
						bool turned = kept.Count > 0 && Vector3.Angle(along, lastAlong) > WalkTurn;
						bool far = kept.Count > 0 && Vector3.Distance(at, kept[kept.Count - 1].at) > WalkStretch;
						if (kept.Count == 0 || i == n - 1 || turned || far)
						{
							kept.Add((at, away));
							lastAlong = along;
						}
					}
					for (int i = 0; i + 1 < kept.Count; i++)
					{
						Vector3 a = kept[i].at, b = kept[i + 1].at;
						int ca = cells.CellAt(a), cb = cells.CellAt(b);
						if (ca < 0 || cb < 0 || settlements.SettlementOf[ca] < 0 || settlements.SettlementOf[cb] < 0)
						{
							continue;
						}
						List<int> candidates = new List<int>(lineCandidates[ca] ?? none);
						candidates.AddRange(lineCandidates[cb] ?? none);
						foreach ((Vector3 pieceA, Vector3 pieceB) in Asked(claims.WayPieces(a, b, RiverWalkWidth / 2 + ClaimRules.TownVerge, rules, candidates), RiverWalkWidth, true, candidates, claims,
							         grounds, surface))
						{
							paths.Add(new StreetPath { kind = PathKind.RiverWalk, a = pieceA, b = pieceB, width = RiverWalkWidth });
							walks.Add((pieceA, pieceB, (kept[i].away + kept[i + 1].away).normalized));
						}
					}
				}
			}
			Cross(paths, firstWalk, cells);
			return walks;
		}

		/// The shortest piece of a way worth laying (m), as WorldClaims.WayPieces has it
		private const float ShortestPiece = 4;

		/// Room left past a way's end for a stub's turning head (m), where it stops short of a station's ground
		private const float StubHead = 8;

		/// Off, the town ways cross whatever they meet without asking, as they did before 2026-11-11: only for laying the
		/// ways both ways in a dry run, to see what the asking alone changes (MeetingsReport.DryRun). Never saved off
		public static bool AskCrossings = true;

		/// What the last laying's crossings were told, for the log
		public static string LastAsking = "";

		/// A town way's pieces once each of its crossings of a river or a railway has asked for its ground (MeetingGrounds;
		/// Majeric, 2026-11-11: "Every procedural gen system needs to use the reservation system"). A crossing granted holds
		/// its ground, so no other meeting is laid on it; one refused (a turnout, a railway's bridge, a portal, a confluence or
		/// another way's crossing has that ground) is left out of the way, which stops short on both sides of what it would
		/// have crossed (docs/world-plan.md, "How it runs": no room, a dead end short of the obstacle). A river walk follows
		/// its water and never crosses a river, so it asks for no ground over one
		private static List<(Vector3 from, Vector3 to)> Asked(List<(Vector3 from, Vector3 to)> pieces, float width, bool riverWalk, List<int> candidates, WorldClaims claims,
			MeetingGrounds grounds, ISurface surface, bool toStation = false)
		{
			if (!AskCrossings)
			{
				return pieces;
			}
			List<(Vector3, Vector3)> laid = new List<(Vector3, Vector3)>();
			foreach ((Vector3 a, Vector3 b) in pieces)
			{
				Vector2 way = surface.ToLocal(a, b);
				float length = way.magnitude;
				if (length < 1e-3f)
				{
					laid.Add((a, b));
					continue;
				}
				Vector2 along = way / length;
				// Each crossing: how far along the way, how far what it crosses reaches along the way from there, and whether it is a river
				List<(float at, float reach, bool river)> crossings = new List<(float, float, bool)>();
				foreach (int i in candidates)
				{
					LineClaim line = claims.SegmentOf(i, out int s);
					bool river = line.kind == ClaimKind.River;
					if (!river && !WorldCorridors.IsRailway(line.kind))
					{
						continue;
					}
					Vector2 p = surface.ToLocal(a, line.points[s]), q = surface.ToLocal(a, line.points[s + 1]);
					if (!Crossing(Vector2.zero, way, p, q, out float t, out float u))
					{
						continue;
					}
					// (a strip's corner is met on both its segments, and a list of candidates may hold a segment twice: once)
					float at = t * length;
					if (crossings.Exists(c => c.river == river && Mathf.Abs(c.at - at) < 1))
					{
						continue;
					}
					Vector2 crossed = (q - p).normalized;
					float sine = Mathf.Max(Mathf.Abs(along.x * crossed.y - along.y * crossed.x), 1 / 3f);
					crossings.Add((at, (line.HalfWidth(s, u) + width / 2) / sine, river));
				}
				crossings.Sort((x, y) => x.at.CompareTo(y.at));
				float from = 0;
				foreach ((float at, float reach, bool river) in crossings)
				{
					// (a way crossing the railway on the level beside a Bank Face, whose Passages carry the walks under it, stops short
					// instead: at 3005 a walk cut short by a station's ground crossed beside its own Passage)
					bool besidePassage = !river && NearPassage(Vector3.Lerp(a, b, at / length));
					if (!(riverWalk && river) && !besidePassage && grounds.Reserve(MeetingGround.Crossing(Vector3.Lerp(a, b, at / length), b - a, reach, width)))
					{
						continue;
					}
					float stop = at - reach - ClaimRules.TownVerge;
					if (stop - from >= ShortestPiece)
					{
						laid.Add((from <= 0 ? a : Vector3.Lerp(a, b, from / length), Vector3.Lerp(a, b, stop / length)));
					}
					from = Mathf.Max(from, at + reach + ClaimRules.TownVerge);
				}
				if (from <= 0)
				{
					laid.Add((a, b));
				}
				else if (length - from >= ShortestPiece)
				{
					laid.Add((Vector3.Lerp(a, b, from / length), b));
				}
			}
			// A station's whole ground is a meeting too (StationSite.Grounds): a way stops short of it with room for a stub's
			// turning head, unless it is the street that serves the station's forecourt
			if (!toStation)
			{
				List<(Vector3, Vector3)> kept = new List<(Vector3, Vector3)>();
				foreach ((Vector3 a, Vector3 b) in laid)
				{
					float length = Vector3.Distance(a, b);
					foreach ((float from, float to) in grounds.OffStations(a, b, width / 2 + ClaimRules.TownVerge + StubHead))
					{
						if ((to - from) * length >= ShortestPiece)
						{
							kept.Add((Vector3.Lerp(a, b, from), Vector3.Lerp(a, b, to)));
						}
					}
				}
				laid = kept;
			}
			return riverWalk ? ToPassages(laid, surface) : laid;
		}

		/// Where a river walk meets a railway's bank over its stream with room for a Passage (docs/intersections-kit.md, 1b), it
		/// goes on through the Bank Face's Passage rather than stopping at the railway's claim: each culvert stretch's points, with
		/// the line's half width, the headwalls' inner face from it and whether the walks' band is cut there. Set as the ways are laid
		private static List<(Vector3 at, Vector3 along, float face)> passages;

		/// The culvert stretches' points where a Passage could stand (WorldGroundEdits marks them; BankFace sizes them), each with the
		/// way along its line and how far from it the headwall's outer face stands
		private static List<(Vector3 at, Vector3 along, float face)> Passages(WorldGroundEdits edits)
		{
			List<(Vector3, Vector3, float)> found = new List<(Vector3, Vector3, float)>();
			if (edits == null)
			{
				return found;
			}
			foreach (LineEdit line in edits.Lines)
			{
				if (!line.railway || line.right == null)
				{
					continue;
				}
				for (int i = 0; i < line.points.Length; i++)
				{
					if (line.sides[i] > WorldGroundEdits.CulvertFace + 0.01f || float.IsNaN(line.height[i]))
					{
						continue;
					}
					// (the stream it crosses: the nearest river's bed and width)
					float best = 60, bed = float.NaN, width = 0;
					foreach (LineEdit river in edits.Lines)
					{
						if (river.railway)
						{
							continue;
						}
						for (int k = 0; k < river.points.Length; k++)
						{
							float d = Vector3.Distance(river.points[k], line.points[i]);
							if (d < best)
							{
								best = d;
								bed = river.height[k];
								width = 2 * river.half[k];
							}
						}
					}
					float over = line.height[i] - bed;
					if (float.IsNaN(bed) || !Heliopause.GeometryNodes.BankFace.CutsWalkBand(over))
					{
						continue;
					}
					Vector3 along = line.points[System.Math.Min(i + 1, line.points.Length - 1)] - line.points[System.Math.Max(i - 1, 0)];
					float face = line.half[i] + Heliopause.GeometryNodes.BankFace.CutPast(width, over, edits.Settings.SideSlope, WorldGroundEdits.CulvertFace) + Heliopause.GeometryNodes.BankFace.Thick;
					found.Add((line.points[i], along.normalized, face));
				}
			}
			return found;
		}

		/// A river walk's pieces with each end that stops at a railway's claim beside a Bank Face moved to the face's outer side, so it
		/// meets the Passage's floor there (the walk's ground is seated up to it; the Passage carries it through)
		private static List<(Vector3 from, Vector3 to)> ToPassages(List<(Vector3 from, Vector3 to)> laid, ISurface surface)
		{
			if (passages == null || passages.Count == 0)
			{
				return laid;
			}
			List<(Vector3, Vector3)> moved = new List<(Vector3, Vector3)>(laid.Count);
			foreach ((Vector3 a, Vector3 b) in laid)
			{
				Vector3 from = ToFace(a, b, surface), to = ToFace(b, a, surface);
				if (Vector3.Distance(from, to) >= ShortestPiece)
				{
					moved.Add((from, to));
				}
			}
			return moved;
		}

		/// How near a culvert stretch's point with room for a Passage a way may cross the railway on the level (m): the face's width
		/// and a walk's lead-in beyond (docs/intersections-kit.md, rule 1: walk 10 m before a Bank Face)
		private const float PassageKeepOff = 30;

		/// Whether a point lies near a Bank Face that has room for Passages
		private static bool NearPassage(Vector3 point)
		{
			if (passages == null)
			{
				return false;
			}
			foreach ((Vector3 at, Vector3 _, float _) in passages)
			{
				if ((at - point).sqrMagnitude < PassageKeepOff * PassageKeepOff)
				{
					return true;
				}
			}
			return false;
		}

		/// A walk's end moved along the walk (towards other) or away from it to the outer face of a Bank Face it stops beside
		private static Vector3 ToFace(Vector3 end, Vector3 other, ISurface surface)
		{
			foreach ((Vector3 at, Vector3 along, float face) in passages)
			{
				if ((at - end).sqrMagnitude > 30 * 30)
				{
					continue;
				}
				Vector2 way = surface.ToLocal(end, other), toLine = surface.ToLocal(end, at), line = surface.ToLocal(end, at + along) - toLine;
				Vector2 normal = new Vector2(-line.y, line.x).normalized;
				float signed = Vector2.Dot(toLine, normal), fromLine = Mathf.Abs(signed);
				// (only an end within the claim's reach of the line whose walk runs away from it: how steeply, as a sine)
				float sine = way.sqrMagnitude < 1e-6f ? 0 : -Vector2.Dot(way.normalized, normal) * Mathf.Sign(signed);
				if (sine < 0.3f || fromLine > face + 4)
				{
					continue;
				}
				float shift = (face - fromLine) / sine;
				return Vector3.Lerp(end, other, shift / way.magnitude);
			}
			return end;
		}

		/// Where a river walk crosses a town's other way, both are split there, so they meet at a node and the junction there joins
		/// them (a patch or a join tile) rather than one running over the other
		private static void Cross(List<StreetPath> paths, int firstWalk, WorldCells cells)
		{
			ISurface surface = cells.Surface;
			Dictionary<int, List<int>> byCell = new Dictionary<int, List<int>>();
			IEnumerable<int> CellsOf(StreetPath path)
			{
				foreach (Vector3 at in new[] { path.a, path.b, (path.a + path.b) / 2 })
				{
					int c = cells.CellAt(at);
					if (c >= 0)
					{
						yield return c;
					}
				}
			}
			void File(int i)
			{
				foreach (int c in CellsOf(paths[i]))
				{
					if (!byCell.TryGetValue(c, out List<int> list))
					{
						byCell[c] = list = new List<int>();
					}
					if (!list.Contains(i))
					{
						list.Add(i);
					}
				}
			}
			for (int i = 0; i < firstWalk; i++)
			{
				File(i);
			}
			// Whether no other way ends at a way's end
			bool Lone(Vector3 end, int self)
			{
				for (int i = 0; i < paths.Count; i++)
				{
					if (i != self && ((paths[i].a - end).sqrMagnitude < 0.01f || (paths[i].b - end).sqrMagnitude < 0.01f))
					{
						return false;
					}
				}
				return true;
			}
			Queue<int> walks = new Queue<int>();
			for (int i = firstWalk; i < paths.Count; i++)
			{
				walks.Enqueue(i);
			}
			while (walks.Count > 0)
			{
				int w = walks.Dequeue();
				StreetPath walk = paths[w];
				HashSet<int> near = new HashSet<int>();
				foreach (int c in CellsOf(walk))
				{
					if (byCell.TryGetValue(c, out List<int> list))
					{
						near.UnionWith(list);
					}
				}
				foreach (int o in near)
				{
					StreetPath other = paths[o];
					Vector2 wb = surface.ToLocal(walk.a, walk.b), oa = surface.ToLocal(walk.a, other.a), ob = surface.ToLocal(walk.a, other.b);
					if (!Crossing(Vector2.zero, wb, oa, ob, out float t, out float u) || u < SplitLeast || u > 1 - SplitLeast)
					{
						continue;
					}
					Vector3 at = surface.ToWorld(walk.a, wb * t);
					// (a crossing near one of the walk's own bends is moved onto it, so the two meet at one node, not two
					// overlapping patches a step apart)
					float walkLength = wb.magnitude;
					bool onA = t * walkLength < SnapReach, onB = (1 - t) * walkLength < SnapReach;
					at = onA ? walk.a : onB ? walk.b : at;
					// (a way the river cut back ends at the walk, a T on the bank: what was left of it between the walk and the
					// water, a stub to a lone end, goes)
					float length = Vector3.Distance(other.a, other.b);
					bool stubA = u * length < StubLeast && Lone(other.a, o), stubB = (1 - u) * length < StubLeast && Lone(other.b, o);
					paths[o] = new StreetPath { kind = other.kind, a = stubA ? at : other.a, b = stubA || stubB ? (stubA ? other.b : at) : at, width = other.width };
					if (!stubA && !stubB)
					{
						paths.Add(new StreetPath { kind = other.kind, a = at, b = other.b, width = other.width });
						File(paths.Count - 1);
					}
					if (onA || onB)
					{
						walks.Enqueue(w);
						break;
					}
					paths[w] = new StreetPath { kind = walk.kind, a = walk.a, b = at, width = walk.width };
					paths.Add(new StreetPath { kind = walk.kind, a = at, b = walk.b, width = walk.width });
					walks.Enqueue(w);
					walks.Enqueue(paths.Count - 1);
					break;
				}
			}
			// A way the river cut back ends just short of the walk (its end is the river's claim, the walk just outside it), its
			// square end lying over the walk: carried on to the walk and joined there, a T on the bank
			Dictionary<Vector3Int, int> ends = new Dictionary<Vector3Int, int>();
			Vector3Int EndKey(Vector3 at) => Vector3Int.RoundToInt(at * 20);
			foreach (StreetPath path in paths)
			{
				foreach (Vector3 at in new[] { path.a, path.b })
				{
					ends[EndKey(at)] = ends.TryGetValue(EndKey(at), out int n) ? n + 1 : 1;
				}
			}
			int count = paths.Count;
			for (int o = 0; o < count; o++)
			{
				if (paths[o].kind == PathKind.RiverWalk)
				{
					continue;
				}
				foreach (bool atA in new[] { true, false })
				{
					StreetPath way = paths[o];
					Vector3 end = atA ? way.a : way.b;
					if (ends[EndKey(end)] != 1)
					{
						continue;
					}
					int nearest = -1;
					float best = JoinReach, along = 0;
					for (int w = 0; w < paths.Count; w++)
					{
						if (paths[w].kind != PathKind.RiverWalk || Far(end, paths[w]))
						{
							continue;
						}
						Vector2 a = surface.ToLocal(end, paths[w].a), b = surface.ToLocal(end, paths[w].b);
						float d = ClaimRules.Distance(Vector2.zero, a, b, out float s);
						if (d < best && s > SplitLeast && s < 1 - SplitLeast)
						{
							best = d;
							nearest = w;
							along = s;
						}
					}
					if (nearest < 0)
					{
						continue;
					}
					StreetPath walk = paths[nearest];
					float walkLength = Vector3.Distance(walk.a, walk.b);
					bool onA = along * walkLength < SnapReach, onB = (1 - along) * walkLength < SnapReach;
					Vector3 at = onA ? walk.a : onB ? walk.b : Vector3.Lerp(walk.a, walk.b, along);
					paths[o] = new StreetPath { kind = way.kind, a = atA ? at : way.a, b = atA ? way.b : at, width = way.width };
					if (!onA && !onB)
					{
						paths[nearest] = new StreetPath { kind = walk.kind, a = walk.a, b = at, width = walk.width };
						paths.Add(new StreetPath { kind = walk.kind, a = at, b = walk.b, width = walk.width });
					}
				}
			}
			// A walk the other way's claim cut back ends just short of it, often by a bridge's end on the bank: carried on to the way
			// and joined there, a T, as a way's end is to a walk above, rather than stopping at the way's verge (2026-11-05: in the
			// renders a walk ran up to a stone bridge's end and stopped)
			ends.Clear();
			foreach (StreetPath path in paths)
			{
				foreach (Vector3 at in new[] { path.a, path.b })
				{
					ends[EndKey(at)] = ends.TryGetValue(EndKey(at), out int n) ? n + 1 : 1;
				}
			}
			count = paths.Count;
			for (int w = 0; w < count; w++)
			{
				if (paths[w].kind != PathKind.RiverWalk)
				{
					continue;
				}
				foreach (bool atA in new[] { true, false })
				{
					StreetPath walk = paths[w];
					Vector3 end = atA ? walk.a : walk.b;
					if (ends[EndKey(end)] != 1)
					{
						continue;
					}
					int nearest = -1;
					float best = float.MaxValue, along = 0;
					for (int o = 0; o < paths.Count; o++)
					{
						if (paths[o].kind == PathKind.RiverWalk || Far(end, paths[o]))
						{
							continue;
						}
						Vector2 a = surface.ToLocal(end, paths[o].a), b = surface.ToLocal(end, paths[o].b);
						float d = ClaimRules.Distance(Vector2.zero, a, b, out float s);
						// (as far as the way's claim cut the walk back: its half and verge, the walk's, and a metre)
						float reach = paths[o].width / 2 + ClaimRules.TownVerge + RiverWalkWidth / 2 + ClaimRules.TownVerge + 1;
						if (d < reach && d < best && s > SplitLeast && s < 1 - SplitLeast)
						{
							best = d;
							nearest = o;
							along = s;
						}
					}
					if (nearest < 0)
					{
						continue;
					}
					StreetPath way = paths[nearest];
					float wayLength = Vector3.Distance(way.a, way.b);
					bool onA = along * wayLength < SnapReach, onB = (1 - along) * wayLength < SnapReach;
					Vector3 at = onA ? way.a : onB ? way.b : Vector3.Lerp(way.a, way.b, along);
					paths[w] = new StreetPath { kind = walk.kind, a = atA ? at : walk.a, b = atA ? walk.b : at, width = walk.width };
					if (!onA && !onB)
					{
						paths[nearest] = new StreetPath { kind = way.kind, a = way.a, b = at, width = way.width };
						paths.Add(new StreetPath { kind = way.kind, a = at, b = way.b, width = way.width });
					}
					ends[EndKey(at)] = ends.TryGetValue(EndKey(at), out int had) ? had + 2 : 2;
				}
			}
		}

		/// How near a river walk a way's lone end is carried on to join it (m), and how near one of the walk's own bends a meeting
		/// is moved onto it (m)
		private const float JoinReach = 5, SnapReach = 4;

		/// Whether a way lies nowhere near a point. The joins above look for the nearest way in the plane of the point's own
		/// frame, which can't tell near from far once a way is a quarter of the way round the world or more: one there reads
		/// as lying under the point. Four river walks were joined to ways 8 to 12 km off, straight through the planet
		/// (found 2026-11-11, in the bake of 2026-11-05)
		private static bool Far(Vector3 point, StreetPath way) => (way.a - point).sqrMagnitude > NearBy * NearBy || (way.b - point).sqrMagnitude > NearBy * NearBy;

		private const float NearBy = 500;

		/// A town way's socket: its look (PathStyle) and its arm of a join tile
		public static Heliopause.GeometryNodes.SocketKind SocketOf(PathKind kind) => kind switch
		{
			PathKind.Street => Heliopause.GeometryNodes.SocketKind.Street,
			PathKind.Edge => Heliopause.GeometryNodes.SocketKind.EdgePath,
			PathKind.Park => Heliopause.GeometryNodes.SocketKind.ParkPath,
			PathKind.RiverWalk => Heliopause.GeometryNodes.SocketKind.RiverWalk,
			_ => Heliopause.GeometryNodes.SocketKind.TownPath,
		};

		/// A crossing nearer a way's end than this share of it is left to the end's own junction
		private const float SplitLeast = 0.02f;

		/// What's left of a way beyond a river walk, to a lone end, shorter than this (m) is a stub towards the water, and goes
		private const float StubLeast = 12;

		/// Where two segments cross, as shares along each
		private static bool Crossing(Vector2 a, Vector2 b, Vector2 c, Vector2 d, out float t, out float u)
		{
			Vector2 r = b - a, s = d - c;
			float denominator = r.x * s.y - r.y * s.x;
			t = u = 0;
			if (Mathf.Abs(denominator) < 1e-6f)
			{
				return false;
			}
			Vector2 ac = c - a;
			t = (ac.x * s.y - ac.y * s.x) / denominator;
			u = (ac.x * r.y - ac.y * r.x) / denominator;
			return t >= 0 && t <= 1 && u >= 0 && u <= 1;
		}

		/// The plots a river walk reaches cut back to the side away from its river, past the walk and its verge, as a town keeps its
		/// river's front open; one left too small goes
		private static void SetBack(List<Plot> plots, List<(Vector3 a, Vector3 b, Vector3 away)> walks, WorldCells cells)
		{
			if (walks.Count == 0)
			{
				return;
			}
			ISurface surface = cells.Surface;
			float reach = RiverWalkWidth / 2 + ClaimRules.TownVerge;
			Dictionary<int, List<int>> byCell = new Dictionary<int, List<int>>();
			for (int w = 0; w < walks.Count; w++)
			{
				foreach (Vector3 at in new[] { walks[w].a, walks[w].b, (walks[w].a + walks[w].b) / 2 })
				{
					int c = cells.CellAt(at);
					if (c < 0)
					{
						continue;
					}
					for (int k = -1; k < cells.CornerCount(c); k++)
					{
						int near = k < 0 ? c : cells.Neighbour(c, k);
						if (!byCell.TryGetValue(near, out List<int> list))
						{
							byCell[near] = list = new List<int>();
						}
						if (!list.Contains(w))
						{
							list.Add(w);
						}
					}
				}
			}
			for (int p = plots.Count - 1; p >= 0; p--)
			{
				Plot plot = plots[p];
				if (!byCell.TryGetValue(plot.cell, out List<int> nearWalks))
				{
					continue;
				}
				Vector3 seed = cells.Seeds[plot.cell];
				List<Vector2> local = new List<Vector2>();
				foreach (Vector3 corner in plot.corners)
				{
					local.Add(surface.ToLocal(seed, corner));
				}
				float area = Area(local);
				bool cut = false;
				foreach (int w in nearWalks)
				{
					Vector2 a = surface.ToLocal(seed, walks[w].a), b = surface.ToLocal(seed, walks[w].b);
					if (local.Count < 3 || !Near(local, a, b, reach))
					{
						continue;
					}
					Vector2 away = (surface.ToLocal(seed, walks[w].a + walks[w].away) - a).normalized;
					local = Clip(local, a, away, reach);
					cut = true;
				}
				if (!cut)
				{
					continue;
				}
				if (local.Count < 3 || Area(local) < Mathf.Max(PlotLeast, area * PlotKept))
				{
					plots.RemoveAt(p);
					continue;
				}
				Vector3[] corners = new Vector3[local.Count];
				for (int i = 0; i < corners.Length; i++)
				{
					corners[i] = surface.ToWorld(seed, local[i]);
				}
				plot.corners = corners;
			}
		}

		/// A plot set back from a river walk keeps at least this share of itself and this many m², or goes
		private const float PlotKept = 0.35f, PlotLeast = 40;

		/// Whether a polygon comes within reach of a segment, sampled a metre at a time
		private static bool Near(List<Vector2> polygon, Vector2 a, Vector2 b, float reach)
		{
			int steps = Mathf.Max(1, Mathf.CeilToInt((b - a).magnitude));
			for (int s = 0; s <= steps; s++)
			{
				Vector2 p = Vector2.Lerp(a, b, s / (float)steps);
				if (Inside(polygon, p) || FromEdge(polygon, p) < reach)
				{
					return true;
				}
			}
			return false;
		}

		/// A planned city's square (m across, at its widest), and how far from its square a quarter builds (m)
		public const float SquareWidth = 26, QuarterReach = 190;

		/// The narrowest a square is made on a slope (m), and the most its ground may rise across it (m): steeper, it moves or narrows
		public const float SquareLeast = 14, SquareRise = 1.5f;

		/// Where a square stands and how wide: on its main street within 30 m of its cell's middle, on the flattest ground there, as wide
		/// as keeps its ground within SquareRise, never cut into steps (bug-city-squares-cut-deep-steps; docs/settlement-plan.html, "the
		/// joins"); the narrowest and flattest when nothing is level enough
		/// A town's square also keeps to ground a way may be laid on (free, asked of each spot and width: a station's ground reaches the
		/// middle of the cell beside it in some towns, and the square was cut away with the streets through it), looking farther for it
		private static (Vector2 at, float width) SquareSpot(List<Vector2> block, WorldHeights heights, ISurface surface, Vector3 seed, Vector2 middle, Vector2 along,
			System.Func<Vector2, float, bool> free = null, float reach = 30)
		{
			Vector2 across = new Vector2(-along.y, along.x);
			(Vector2 at, float width, float rise) best = (middle, SquareLeast, float.PositiveInfinity);
			for (float width = SquareWidth; width >= SquareLeast - 0.01f; width -= 4)
			{
				(Vector2 at, float rise) flattest = (middle, float.PositiveInfinity);
				for (float t = 0; t <= reach; t += 5)
				{
					foreach (float sign in t == 0 ? new[] { 1f } : new[] { 1f, -1f })
					{
						Vector2 at = middle + along * t * sign;
						float low = float.PositiveInfinity, high = float.NegativeInfinity;
						bool inside = free == null || free(at, width);
						for (int i = 0; i < 9 && inside; i++)
						{
							Vector2 p = at + along * (3 + width / 2) * (i % 3 - 1) + across * width / 2 * (i / 3 - 1);
							inside = Inside(block, p);
							float h = heights.HeightAt(surface.ToWorld(seed, p));
							low = Mathf.Min(low, h);
							high = Mathf.Max(high, h);
						}
						if (inside && high - low < flattest.rise)
						{
							flattest = (at, high - low);
						}
					}
				}
				if (flattest.rise <= SquareRise)
				{
					return (flattest.at, width);
				}
				if (flattest.rise < best.rise || width <= SquareLeast)
				{
					best = (flattest.at, width, Mathf.Min(best.rise, flattest.rise));
				}
			}
			return (best.at, best.width);
		}

		/// A plot's part clear of a square (its paving and verge, a rectangle round its short way), cut along the square's side the plot
		/// lies beyond; the plot whole when it doesn't reach the square
		private static List<Vector2> OffSquare(List<Vector2> piece, Vector2 at, Vector2 along, float width)
		{
			Vector2 across = new Vector2(-along.y, along.x);
			float reachAlong = 3 + width / 2 + SquareVerge, reachAcross = width / 2 + SquareVerge;
			bool over = false;
			Vector2 mid = Vector2.zero;
			foreach (Vector2 p in piece)
			{
				mid += p / piece.Count;
				over |= Mathf.Abs(Vector2.Dot(p - at, along)) < reachAlong && Mathf.Abs(Vector2.Dot(p - at, across)) < reachAcross;
			}
			if (!over)
			{
				return piece;
			}
			float a = Vector2.Dot(mid - at, along) / reachAlong, c = Vector2.Dot(mid - at, across) / reachAcross;
			return Mathf.Abs(a) > Mathf.Abs(c) ? Clip(piece, at, along * Mathf.Sign(a), reachAlong) : Clip(piece, at, across * Mathf.Sign(c), reachAcross);
		}

		/// How far past a square's paving its plots stand back (m): its verge, and a little so the plot keeps off the square's claim
		private const float SquareVerge = 1.3f;

		/// A park path's width (m): narrower than an edge path, gravel rather than paving (PathStyle)
		public const float ParkPathWidth = 3;

		/// The plot size aimed at in a quarter's square cell and the civic square's, in the rest of a quarter, and in the gardens (m²)
		private const float SquarePlot = 500, QuarterPlot = 750, GardenPlot = 1600;

		/// A town's plots (m�) round its square and in its old core: short blocks, a building each, smaller than a city's
		private const float MarketPlot = 320, OldCorePlot = 380;

		/// A planned city's plot rings: how dense its building is, by how far the plot lies from its quarter's square (0 at the square
		/// to 3 at the quarter's edge); a garden house's plot; an allotment
		public const int GardenHouse = 4, Allotment = 5;

		/// A village's plots beyond its houses' (which are garden houses', GardenHouse) and its allotments': its paddock, fenced, and its
		/// green, left open, where its hero stands. A village plot's first two corners are its front on the lane
		public const int Paddock = 6, Green = 7;

		/// A village plot's front on its lane and its depth back from it, house and garden (m); and the houses a side in each cell
		private const float VillageFront = 22, VillageDepth = 38;
		private const int VillageHouses = 3;

		/// The way on an edge between two cells of a city laid out by role (m wide; 0 for none)
		private static float WayBetween(CellRole own, CellRole other, StreetSettings settings)
		{
			if (CityRoles.Built(own) && CityRoles.Built(other))
			{
				return settings.StreetWidth;
			}
			return CityRoles.Open(own) && CityRoles.Open(other) ? 0 : settings.EdgePathWidth;
		}

		/// A cell of a city laid out by role. Open green (the towers' park, the wedges) has paths through it, cell middle to cell middle,
		/// and no plots. A square's cell (and the civic square's) has its square at its middle, paved, and its main street through it
		/// toward the towers, the civic square's going on to them as the promenade; its plots are small. A quarter's other cells have
		/// larger plots, none farther than QuarterReach from the square; each plot's ring says how near the square it is. The gardens'
		/// plots are large, the half nearer the city's middle for houses, the rest allotments
		private static void Planned(int c, CellRole own, List<Vector2> block, WorldHeights heights, WorldCells cells, WorldSettlements settlements, WorldClaims claims, ClaimRules rules,
			CellRole[] roles, int[] squareOf, StreetSettings settings, List<int>[] lineCandidates, List<int>[] spotCandidates, List<StreetPath> paths, List<Plot> plots, MeetingGrounds grounds)
		{
			ISurface surface = cells.Surface;
			Vector3 seed = cells.Seeds[c];
			int s = settlements.SettlementOf[c];
			// (the towers' cell: the centre, or in the capital the cell beside the elevator's base that holds them)
			// (a town's heart is its square's cell, and its square's main street heads for its station: CityRoles.Town)
			int towers = settlements.Places[s].centre;
			int station = -1;
			foreach (int t in settlements.Places[s].cells)
			{
				towers = roles[t] is CellRole.Towers or CellRole.Market ? t : towers;
				station = roles[t] == CellRole.Station ? t : station;
			}
			List<int> none = new List<int>();
			List<int> lines = new List<int>(lineCandidates[c] ?? none);
			void Way(Vector3 a, Vector3 b, float width, PathKind kind, List<int> candidates)
			{
				foreach ((Vector3 pieceA, Vector3 pieceB) in Asked(claims.WayPieces(a, b, width / 2 + ClaimRules.TownVerge, rules, Bridged(a, b, candidates, claims, surface)), width, false,
					         candidates, claims, grounds, surface))
				{
					paths.Add(new StreetPath { kind = kind, a = pieceA, b = pieceB, width = width });
				}
			}

			// A village's cell (docs/settlement-plan.html, "The village"): one lane through its middle, on to the middle of the village's
			// other cell, or along the contour where it has none; three houses a side at the cell's middle, each plot a front on the lane
			// with its garden behind; the green in their midst on one side, in the cell the hero stands in; and at the cell's outer end
			// allotments (the hero's cell) or the paddock (the other). No square, no grid
			if (own == CellRole.Village)
			{
				Settlement place = settlements.Places[s];
				Vector2 MiddleOf(int cell)
				{
					Vector2 sum = Vector2.zero;
					int corners = cells.CornerCount(cell);
					for (int k = 0; k < corners; k++)
					{
						sum += surface.ToLocal(seed, cells.Corner(cell, k)) / corners;
					}
					return sum;
				}
				Vector2 mid = MiddleOf(c);
				int partner = -1;
				foreach (int t in place.cells)
				{
					partner = t != c && roles[t] == CellRole.Village ? t : partner;
				}
				Vector2 run;
				if (partner >= 0)
				{
					run = (MiddleOf(partner) - mid).normalized;
				}
				else
				{
					const float probe = 20;
					float hx = heights.HeightAt(surface.ToWorld(seed, mid + new Vector2(probe, 0))) - heights.HeightAt(surface.ToWorld(seed, mid - new Vector2(probe, 0)));
					float hy = heights.HeightAt(surface.ToWorld(seed, mid + new Vector2(0, probe))) - heights.HeightAt(surface.ToWorld(seed, mid - new Vector2(0, probe)));
					Vector2 uphill = new Vector2(hx, hy);
					run = uphill.magnitude > 0.01f ? new Vector2(-uphill.y, uphill.x).normalized : Vector2.right;
				}
				if (!Chord(block, mid, run, out float back, out float ahead))
				{
					return;
				}
				Way(surface.ToWorld(seed, mid + run * back), surface.ToWorld(seed, mid + run * ahead), settings.EdgePathWidth, PathKind.Edge, lines);
				Vector2 side = new Vector2(-run.y, run.x);
				float half = settings.EdgePathWidth / 2;
				bool heros = c == place.centre || roles[place.centre] != CellRole.Village;
				bool Slot(float sign, float t0, float t1, int ring, float least, float frontLeast = 8)
				{
					List<Vector2> piece = Clip(block, mid, side * sign, half);
					piece = Clip(piece, mid, -side * sign, -(half + VillageDepth));
					piece = Clip(Clip(piece, mid + run * t0, run, 0), mid + run * t1, -run, 0);
					if (piece.Count < 3 || Area(piece) < least * (t1 - t0) * VillageDepth)
					{
						return false;
					}
					// (its front first: the edge along the lane)
					int front = -1;
					for (int i = 0; i < piece.Count; i++)
					{
						Vector2 a = piece[i], b = piece[(i + 1) % piece.Count];
						if (Mathf.Abs(Vector2.Dot(a - mid, side * sign) - half) < 0.1f && Mathf.Abs(Vector2.Dot(b - mid, side * sign) - half) < 0.1f && (b - a).magnitude > frontLeast)
						{
							front = i;
						}
					}
					if (front < 0)
					{
						return false;
					}
					Vector3[] world = new Vector3[piece.Count];
					for (int i = 0; i < piece.Count; i++)
					{
						world[i] = surface.ToWorld(seed, piece[(front + i) % piece.Count]);
					}
					if (OnClaim(world, claims, rules, lineCandidates[c] ?? none, spotCandidates[c] ?? none))
					{
						return false;
					}
					plots.Add(new Plot { settlement = s, cell = c, ring = ring, corners = world });
					return true;
				}
				// The houses: the green takes the middle of the hero's cell on one side (the other where the first has no room), its houses
				// either side of it; the fronts taken from the middle outward, passing over any a river or a railway holds, so a cell with
				// one through it still has its houses
				float[] signs = { 1f, -1f };
				float[] low = { -VillageFront / 2, -VillageFront / 2 }, high = { VillageFront / 2, VillageFront / 2 };
				bool greenLaid = false;
				int houses = 0, lastHouse = -1;
				float lastAway = -1;
				for (int i = 0; i < 2; i++)
				{
					bool green = heros && !greenLaid;
					int want = VillageHouses + (green ? 1 : 0), laid = 0;
					for (int n = 0; n < 13 && laid < want; n++)
					{
						float t0 = ((n % 2 == 0 ? n / 2 : -(n + 1) / 2) - 0.5f) * VillageFront;
						if (Slot(signs[i], t0, t0 + VillageFront, green && laid == 0 ? Green : GardenHouse, 0.7f))
						{
							if (green && laid == 0)
							{
								greenLaid = true;
							}
							else
							{
								// (the farthest from the cell's middle, and so from the hero)
								houses++;
								if (Mathf.Abs(t0 + VillageFront / 2) > lastAway)
								{
									lastAway = Mathf.Abs(t0 + VillageFront / 2);
									lastHouse = plots.Count - 1;
								}
							}
							laid++;
							low[i] = Mathf.Min(low[i], t0);
							high[i] = Mathf.Max(high[i], t0 + VillageFront);
						}
					}
				}
				// Beyond the houses: allotments (the hero's cell) or the paddock (the other) at the end away from the village's other cell;
				// in a village of one cell allotments at one end and the paddock at the other. Where that end has no room on either side
				// of the lane, at the cell's other end, so no village goes without
				bool End(float end, bool allotments)
				{
					bool any = false;
					for (int i = 0; i < 2; i++)
					{
						float from = (end > 0 ? high[i] : -low[i]) + 4;
						if (allotments)
						{
							for (int k = 0; k < 2; k++)
							{
								float t0 = from + k * VillageFront;
								// (a front wide enough for its beds)
								any |= Slot(signs[i], end > 0 ? t0 : -t0 - VillageFront, end > 0 ? t0 + VillageFront : -t0, Allotment, 0.5f, 15);
							}
						}
						else
						{
							// (as long as the cell's end has room for, a front's width at the least)
							any |= Slot(signs[i], end > 0 ? from : -from - 2 * VillageFront, end > 0 ? from + 2 * VillageFront : -from, Paddock, 0.5f) ||
							       Slot(signs[i], end > 0 ? from : -from - VillageFront, end > 0 ? from + VillageFront : -from, Paddock, 0.35f);
						}
					}
					return any;
				}
				if (partner >= 0)
				{
					// (and where neither end has room for allotments, the outermost house's plot is theirs, in a cell with houses to spare)
					if (!End(-1, heros) && !End(1, heros) && heros && houses >= 5 && lastHouse >= 0)
					{
						plots[lastHouse].ring = Allotment;
					}
				}
				else
				{
					End(-1, true);
					End(1, false);
				}
				return;
			}

			if (CityRoles.Open(own))
			{
				for (int k = 0; k < cells.CornerCount(c) && own != CellRole.Landmark; k++)
				{
					int n = cells.Neighbour(c, k);
					if (settlements.SettlementOf[n] == s && n > c && CityRoles.Open(roles[n]) && roles[n] != CellRole.Landmark)
					{
						List<int> both = new List<int>(lines);
						both.AddRange(lineCandidates[n] ?? none);
						Way(seed, cells.Seeds[n], ParkPathWidth, PathKind.Park, both);
					}
				}
				return;
			}

			// The square at the middle of its quarter's square cell, the main street through it toward the towers
			Vector2 middle = Vector2.zero;
			int square = own == CellRole.Civic ? c : squareOf[c];
			if (square >= 0)
			{
				int count = cells.CornerCount(square);
				for (int k = 0; k < count; k++)
				{
					middle += surface.ToLocal(seed, cells.Corner(square, k)) / count;
				}
			}
			List<List<Vector2>> halves = new List<List<Vector2>> { block };
			bool paved = own is CellRole.Square or CellRole.Civic or CellRole.Market;
			Vector2 squareAt = middle;
			float squareWidth = SquareWidth;
			Vector2 along = surface.ToLocal(seed, cells.Seeds[own == CellRole.Market && station >= 0 ? station : towers]) - middle;
			along = along.sqrMagnitude > 1 ? along.normalized : Vector2.right;
			if (paved)
			{
				Vector2 across = new Vector2(-along.y, along.x);
				halves = new List<List<Vector2>> { Clip(block, middle, across, settings.StreetWidth / 2), Clip(block, middle, -across, settings.StreetWidth / 2) };
				// A town's two ways meet at its square: its second street crosses the first there, and the cell's ground is in four
				if (own == CellRole.Market)
				{
					bool Free(Vector2 at, float width)
					{
						Vector3 a = surface.ToWorld(seed, at - along * 3), b = surface.ToWorld(seed, at + along * 3);
						int stretches = 0;
						bool whole = false;
						foreach ((float from, float to) in grounds.OffStations(a, b, width / 2 + ClaimRules.TownVerge + StubHead))
						{
							stretches++;
							whole = from <= 0.001f && to >= 0.999f;
						}
						// (nor on a river or a railway: the square's way would be cut at the crossing)
						foreach (int i in lines)
						{
							LineClaim line = claims.SegmentOf(i, out int segment);
							if (line.kind != ClaimKind.River && !WorldCorridors.IsRailway(line.kind))
							{
								continue;
							}
							float away = ClaimRules.Distance(at, surface.ToLocal(seed, line.points[segment]), surface.ToLocal(seed, line.points[segment + 1]), out float on);
							whole &= away > line.HalfWidth(segment, on) + width / 2 + 3 + ClaimRules.TownVerge;
						}
						return stretches == 1 && whole;
					}
					// (near the cell's middle first, farther along the main street only when nothing there is free)
					(squareAt, squareWidth) = SquareSpot(block, heights, surface, seed, middle, along, Free);
					if (!Free(squareAt, squareWidth))
					{
						(squareAt, squareWidth) = SquareSpot(block, heights, surface, seed, middle, along, Free, 70);
					}
					if (Chord(block, squareAt, across, out float left, out float right))
					{
						Way(surface.ToWorld(seed, squareAt + across * left), surface.ToWorld(seed, squareAt + across * right), settings.StreetWidth, PathKind.Street, lines);
						List<List<Vector2>> quarters = new List<List<Vector2>>();
						foreach (List<Vector2> half in halves)
						{
							quarters.Add(Clip(half, squareAt, along, settings.StreetWidth / 2));
							quarters.Add(Clip(half, squareAt, -along, settings.StreetWidth / 2));
						}
						halves = quarters;
					}
				}
				if (Chord(block, middle, along, out float back, out float ahead))
				{
					Way(surface.ToWorld(seed, middle + along * back), surface.ToWorld(seed, middle + along * ahead), settings.StreetWidth, PathKind.Street, lines);
					if (own == CellRole.Civic)
					{
						List<int> both = new List<int>(lines);
						both.AddRange(lineCandidates[towers] ?? none);
						Way(surface.ToWorld(seed, middle + along * ahead), cells.Seeds[towers], settings.StreetWidth + 2, PathKind.Street, both);
					}
				}
				if (own != CellRole.Market)
				{
					(squareAt, squareWidth) = SquareSpot(block, heights, surface, seed, middle, along);
				}
				Way(surface.ToWorld(seed, squareAt - along * 3), surface.ToWorld(seed, squareAt + along * 3), squareWidth, PathKind.Street, lines);
			}

			// The plots, small by the square, larger beyond, and none past the quarter's reach
			float target = own == CellRole.Market ? MarketPlot : own == CellRole.OldCore ? OldCorePlot : paved ? SquarePlot : own == CellRole.Gardens ? GardenPlot : QuarterPlot;
			System.Random random = new System.Random(c * 7919 + settings.Seed);
			List<List<Vector2>> pieces = new List<List<Vector2>>();
			foreach (List<Vector2> half in halves)
			{
				if (half.Count >= 3)
				{
					Cut(half, target, settings.CoreJitter, settings.PlotDepth, false, random, pieces);
				}
			}
			Vector2 centre = surface.ToLocal(seed, cells.Seeds[towers]);
			List<(Plot plot, float fromCentre)> kept = new List<(Plot, float)>();
			foreach (List<Vector2> cut in pieces)
			{
				// (a plot over the square is cut back to the square's side it lies beyond, so the square has plots, and buildings, round it,
				// not a ring of lawn where whole plots were dropped: Majeric's "squares and parks have edges", 2026-11-05)
				List<Vector2> piece = paved ? OffSquare(cut, squareAt, along, squareWidth) : cut;
				if (piece.Count < 3 || Area(piece) < settings.SmallestPlot)
				{
					continue;
				}
				Vector2 mid = Vector2.zero;
				foreach (Vector2 p in piece)
				{
					mid += p / piece.Count;
				}
				float fromSquare = (mid - middle).magnitude;
				if (square >= 0 && fromSquare > QuarterReach)
				{
					continue;
				}
				Vector3[] world = new Vector3[piece.Count];
				for (int i = 0; i < piece.Count; i++)
				{
					world[i] = surface.ToWorld(seed, piece[i]);
				}
				if (OnClaim(world, claims, rules, lineCandidates[c] ?? none, spotCandidates[c] ?? none))
				{
					continue;
				}
				int ring = fromSquare < 55 ? 0 : fromSquare < 100 ? 1 : fromSquare < 150 ? 2 : 3;
				kept.Add((new Plot { settlement = s, cell = c, ring = ring, corners = world }, (mid - centre).magnitude));
			}
			if (own == CellRole.Gardens)
			{
				kept.Sort((x, y) => x.fromCentre.CompareTo(y.fromCentre));
				for (int i = 0; i < kept.Count; i++)
				{
					kept[i].plot.ring = i < (kept.Count + 1) / 2 ? GardenHouse : Allotment;
				}
			}
			foreach ((Plot plot, float _) in kept)
			{
				plots.Add(plot);
			}
		}

		/// Where a line through a point crosses a convex polygon, as distances along it either side (back negative, ahead positive)
		private static bool Chord(List<Vector2> polygon, Vector2 point, Vector2 along, out float back, out float ahead)
		{
			back = float.PositiveInfinity;
			ahead = float.NegativeInfinity;
			Vector2 across = new Vector2(-along.y, along.x);
			for (int i = 0; i < polygon.Count; i++)
			{
				Vector2 a = polygon[i], b = polygon[(i + 1) % polygon.Count];
				float da = Vector2.Dot(a - point, across), db = Vector2.Dot(b - point, across);
				if (da * db > 0 || Mathf.Approximately(da, db))
				{
					continue;
				}
				float t = Vector2.Dot(Vector2.Lerp(a, b, da / (da - db)) - point, along);
				back = Mathf.Min(back, t);
				ahead = Mathf.Max(ahead, t);
			}
			return back < 0 && ahead > 0;
		}

		/// A bench at each station: the station's own footprint (the Pad Bridge's plinth, deck and stairs, either side of the
		/// line) levelled once at the track's level as RailAlignment left it, not the routing's stored height, which was as
		/// much as 21 m off it. Each line's end at the station gives its half: a through station's ends meet at the node, a
		/// terminus's runs in from its buffer the whole plinth (LayoutRailway.TerminusReach). Round it the ground is graded
		/// back to the land (BenchGround) and the station's stairs come down that slope; it replaces a 20 m strip at track
		/// level with raw banks (docs/station-concepts.md)
		private static void PlatformBenches(int cell, WorldCells cells, WorldCorridors corridors, WorldHeights heights, WorldSettlements settlements, WorldClaims claims,
			List<Bench> benches)
		{
			List<StationSite> sites = StationSite.All(corridors);
			// A raised station stands on its arches over the land (StationMeasures.FormOf, as the railway asks it): no bench under it
			bool Raised(Vector3 at)
			{
				int k = sites.FindIndex(o => (o.node - at).sqrMagnitude < 1);
				return k >= 0 && sites[k].Form(heights, out float _, out float _) == World.StationMeasures.Form.Raised;
			}
			foreach (Corridor line in corridors.Corridors)
			{
				if (line.track == null)
				{
					continue;
				}
				int last = line.points.Length - 1;
				if (line.startStation && cells.CellAt(line.points[0]) == cell && !Raised(line.points[0]))
				{
					PlatformBench(line, false, Terminus(corridors, line.points[0]), cells, benches);
				}
				if (line.endStation && cells.CellAt(line.points[last]) == cell && !Raised(line.points[last]))
				{
					PlatformBench(line, true, Terminus(corridors, line.points[last]), cells, benches);
				}
			}
		}

		/// The street that serves a station: from its street flight's foot (StationMeasures.StreetSocket; no forecourt,
		/// Majeric, 2026-11-15) to the nearest end of a street or edge path already laid within FurthestToStation, asking for
		/// its crossings as every town way does but free to enter the station's own ground (RailStop.Forecourt is the same
		/// point in the game). Only where the flight's side is known (it faces the town's centre); else no street is led
		private static void StationStreets(int cell, WorldCells cells, WorldCorridors corridors, WorldHeights heights, WorldSettlements settlements, WorldClaims claims, ClaimRules rules,
			MeetingGrounds grounds, List<int> candidates, StreetSettings settings, List<StreetPath> paths)
		{
			ISurface surface = cells.Surface;
			foreach (StationSite site in StationSite.All(corridors))
			{
				float[] sides = site.Sides(cells, settlements);
				if (cells.CellAt(site.node) != cell || sides.Length != 1)
				{
					continue;
				}
				site.StreetFoot(sides[0], heights, out Vector3 foot);
				Vector3 socket = foot.normalized * site.centre.magnitude;
				Vector3 nearest = socket;
				float best = FurthestToStation;
				foreach (StreetPath path in paths)
				{
					foreach (Vector3 end in new[] { path.a, path.b })
					{
						float d = Vector3.Distance(end, socket);
						if (d < best && Vector3.Dot(end - socket, site.across * sides[0]) > -1)
						{
							best = d;
							nearest = end;
						}
					}
				}
				if (nearest == socket)
				{
					continue;
				}
				float width = settings.StreetWidth;
				foreach ((Vector3 a, Vector3 b) in Asked(claims.WayPieces(socket, nearest, width / 2 + ClaimRules.TownVerge, rules, Bridged(socket, nearest, candidates, claims, surface)),
					         width, false, candidates, claims, grounds, surface, true))
				{
					paths.Add(new StreetPath { kind = PathKind.Street, a = a, b = b, width = width });
				}
			}
		}

		/// How far from a station's street flight a street may be led to it from the town's ways (m)
		private const float FurthestToStation = 250;

		/// Whether a station's point ends only one railway: a terminus
		private static bool Terminus(WorldCorridors corridors, Vector3 at)
		{
			int ends = 0;
			foreach (Corridor line in corridors.Corridors)
			{
				if (line.track == null)
				{
					continue;
				}
				if (line.startStation && (line.points[0] - at).sqrMagnitude < 1)
				{
					ends++;
				}
				if (line.endStation && (line.points[line.points.Length - 1] - at).sqrMagnitude < 1)
				{
					ends++;
				}
			}
			return ends <= 1;
		}

		/// One line's part of a station's footprint, from its end at the station on along it, given to every cell it reaches,
		/// as a cell asks only its own benches. Either side of the line alike: the platform stands on the outside of what
		/// curve there is, which the railway decides when it is built
		private static void PlatformBench(Corridor line, bool last, bool terminus, WorldCells cells, List<Bench> benches)
		{
			int n = line.points.Length;
			Vector3 Point(int k) => line.points[last ? n - 1 - k : k];
			Vector3 first = Point(0);
			float radius = first.magnitude;
			float reach = terminus ? StationTerminusReach + StationBenchLength : StationBenchLength;
			Vector3 Across(Vector3 at, Vector3 along) => Vector3.Cross(at.normalized, along).normalized * StationBenchHalf;
			Vector3 back = first - (Point(1) - first).normalized * StationBenchBack;
			List<Vector3> left = new List<Vector3> { back + Across(back, Point(1) - first) };
			List<Vector3> right = new List<Vector3> { back - Across(back, Point(1) - first) };
			float along = 0;
			for (int k = 0; k < n && along < reach; k++)
			{
				Vector3 at = Point(k);
				Vector3 ahead = Point(Mathf.Min(k + 1, n - 1)) - Point(Mathf.Max(k - 1, 0));
				left.Add(at + Across(at, ahead));
				right.Add(at - Across(at, ahead));
				along += k + 1 < n ? Vector3.Distance(at, Point(k + 1)) : reach;
			}
			right.Reverse();
			left.AddRange(right);
			Vector3[] corners = new Vector3[left.Count];
			HashSet<int> reached = new HashSet<int>();
			for (int i = 0; i < corners.Length; i++)
			{
				corners[i] = left[i].normalized * radius;
				reached.Add(cells.CellAt(corners[i]));
			}
			float level = line.track[last ? n - 1 : 0];
			reached.UnionWith(WorldGroundEdits.Reached(cells, back, first, StationBenchHalf + BenchBank));
			along = 0;
			for (int k = 0; k + 1 < n && along < reach; k++)
			{
				reached.UnionWith(WorldGroundEdits.Reached(cells, Point(k), Point(k + 1), StationBenchHalf + BenchBank));
				along += Vector3.Distance(Point(k), Point(k + 1));
			}
			foreach (int cell in reached)
			{
				benches.Add(new Bench { cell = cell, level = level, corners = corners });
			}
		}

		/// A station's footprint: half its width either side of the line (m; the plinth's back is 16 m out and its courses
		/// 1.35 m more, the deck reaches 16 m out on the far side), half its length (the plinth's 46 m and its courses), how
		/// far back past a line's end it starts, and how far in a terminus's station stands (LayoutRailway.TerminusReach)
		private const float StationBenchHalf = 17.5f, StationBenchLength = 47.5f, StationBenchBack = 2, StationTerminusReach = 46;

		/// The graded slope round a station: 1 in 3, steepened to the railway's own where it would run past 20 m
		private const float GradedSlope = 3, GradedLongest = 20;

		/// What the benches round a point make of its ground, or NaN if none reaches it. On a bench the ground is its level.
		/// Off it a smooth graded slope back to the land (Majeric, 2026-11-11: "minimize the use of terraces"; a fixed bank
		/// left a viaduct's station on a block with sheer sides, 2026-11-01): 1 in 3, 1 in 2 (sideSlope, the railway's own)
		/// where that would run past 20 m. Its width is whatever the height asks, up to BenchBank; the station's stepped
		/// edges and stairs stand on it
		public static float BenchGround(IEnumerable<(Vector2[] corners, float level)> benches, Vector2 local, float ground, float sideSlope)
		{
			float nearest = BenchBank;
			float level = float.NaN;
			foreach ((Vector2[] corners, float height) in benches)
			{
				float outside = Inside(corners, local) ? 0 : FromEdge(corners, local);
				if (outside <= nearest)
				{
					nearest = outside;
					level = height;
				}
			}
			if (float.IsNaN(level))
			{
				return float.NaN;
			}
			// 1 in 3, steepened towards the railway's own side slope where 1 in 3 would run past GradedLongest, blended over a
			// few metres of height so the slope has no seam
			float steepen = Mathf.SmoothStep(0, 1, (Mathf.Abs(ground - level) * GradedSlope - GradedLongest) / 6f + 0.5f);
			float rise = nearest / Mathf.Lerp(GradedSlope, sideSlope, steepen);
			return ground > level ? Mathf.Min(ground, level + rise) : Mathf.Max(ground, level - rise);
		}

		/// As BenchGround, from benches on the planet: a cell's, whose seed gives the frame
		public static float BenchGround(ISurface surface, Vector3 seed, Vector3 point, List<Bench> benches, float ground, float sideSlope)
		{
			if (benches == null)
			{
				return float.NaN;
			}
			List<(Vector2[] corners, float level)> frames = new List<(Vector2[], float)>(benches.Count);
			foreach (Bench bench in benches)
			{
				Vector2[] corners = new Vector2[bench.corners.Length];
				for (int i = 0; i < corners.Length; i++)
				{
					corners[i] = surface.ToLocal(seed, bench.corners[i]);
				}
				frames.Add((corners, bench.level));
			}
			return BenchGround(frames, surface.ToLocal(seed, point), ground, sideSlope);
		}

		/// How far from a bench its slope reaches (m): 22 m of height at the usual 1 in 2. Past that the ground is its own
		public const float BenchBank = 45;

		/// Each cell's benches
		public List<Bench>[] BenchesByCell(WorldCells cells)
		{
			List<Bench>[] byCell = new List<Bench>[cells.Count];
			foreach (Bench bench in Benches)
			{
				(byCell[bench.cell] ??= new List<Bench>()).Add(bench);
			}
			return byCell;
		}

		/// The level of the bench a point is on, or NaN off every bench (on a path, or outside a terraced settlement):
		/// the benches of the point's cell, whose seed gives the frame
		public static float LevelAt(ISurface surface, Vector3 seed, Vector3 point, List<Bench> benches)
		{
			return LevelAt(surface, seed, point, benches, out float _);
		}

		/// As LevelAt, also giving how far inside its bench's edge the point lies (m), for the bench's bank
		public static float LevelAt(ISurface surface, Vector3 seed, Vector3 point, List<Bench> benches, out float fromEdge)
		{
			fromEdge = 0;
			if (benches == null)
			{
				return float.NaN;
			}
			Vector2 local = surface.ToLocal(seed, point);
			foreach (Bench bench in benches)
			{
				Vector2[] corners = new Vector2[bench.corners.Length];
				for (int i = 0; i < corners.Length; i++)
				{
					corners[i] = surface.ToLocal(seed, bench.corners[i]);
				}
				if (Inside(corners, local))
				{
					fromEdge = FromEdge(corners, local);
					return bench.level;
				}
			}
			return float.NaN;
		}

		/// How far a point lies from a polygon's nearest side (m)
		public static float FromEdge(IReadOnlyList<Vector2> polygon, Vector2 p)
		{
			float nearest = float.PositiveInfinity;
			for (int i = 0; i < polygon.Count; i++)
			{
				Vector2 a = polygon[i];
				Vector2 ab = polygon[(i + 1) % polygon.Count] - a;
				float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
				nearest = Mathf.Min(nearest, (a + ab * t - p).magnitude);
			}
			return nearest;
		}

		public static bool Inside(IReadOnlyList<Vector2> polygon, Vector2 p)
		{
			bool inside = false;
			for (int i = 0, j = polygon.Count - 1; i < polygon.Count; j = i++)
			{
				if ((polygon[i].y > p.y) != (polygon[j].y > p.y) && p.x < (polygon[j].x - polygon[i].x) * (p.y - polygon[i].y) / (polygon[j].y - polygon[i].y) + polygon[i].x)
				{
					inside = !inside;
				}
			}
			return inside;
		}

		/// The unit normal of an edge pointing into the convex outline it belongs to
		private static Vector2 Inward(Vector2 a, Vector2 b, Vector2[] outline)
		{
			Vector2 along = (b - a).normalized;
			Vector2 normal = new Vector2(-along.y, along.x);
			Vector2 centre = Vector2.zero;
			foreach (Vector2 p in outline)
			{
				centre += p;
			}
			centre /= outline.Length;
			return Vector2.Dot(centre - a, normal) >= 0 ? normal : -normal;
		}

		/// A convex polygon's part on the inner side of a line, drawn in by an offset: the points p with
		/// (p - point)·normal at least the offset (Sutherland and Hodgman's clipping, one edge)
		public static List<Vector2> Clip(List<Vector2> polygon, Vector2 point, Vector2 normal, float offset)
		{
			List<Vector2> kept = new List<Vector2>();
			for (int i = 0; i < polygon.Count; i++)
			{
				Vector2 p = polygon[i];
				Vector2 q = polygon[(i + 1) % polygon.Count];
				float dp = Vector2.Dot(p - point, normal) - offset;
				float dq = Vector2.Dot(q - point, normal) - offset;
				if (dp >= 0)
				{
					kept.Add(p);
				}
				if ((dp >= 0) != (dq >= 0))
				{
					kept.Add(Vector2.Lerp(p, q, dp / (dp - dq)));
				}
			}
			return kept;
		}

		/// A block cut into strips by terrace paths across the slope, one bench apart; the paths are added (as long as
		/// they cross the block)
		private static List<List<Vector2>> Terraces(List<Vector2> block, Vector2 uphill, float bench, float width, ISurface surface, Vector3 seed, List<StreetPath> paths)
		{
			float low = float.PositiveInfinity;
			float high = float.NegativeInfinity;
			foreach (Vector2 p in block)
			{
				low = Mathf.Min(low, Vector2.Dot(p, uphill));
				high = Mathf.Max(high, Vector2.Dot(p, uphill));
			}
			List<float> cuts = new List<float>();
			int count = Mathf.FloorToInt((high - low) / bench + 0.5f);
			for (int k = 1; k < count; k++)
			{
				cuts.Add(low + (high - low) * k / count);
			}
			List<List<Vector2>> strips = new List<List<Vector2>>();
			Vector2 origin = Vector2.zero;
			for (int k = 0; k <= cuts.Count; k++)
			{
				List<Vector2> strip = block;
				if (k > 0)
				{
					strip = Clip(strip, origin, uphill, cuts[k - 1] + width / 2);
				}
				if (k < cuts.Count)
				{
					strip = Clip(strip, origin, -uphill, -cuts[k] + width / 2);
					if (Chord(block, uphill, cuts[k], out Vector2 a, out Vector2 b))
					{
						paths.Add(new StreetPath { kind = PathKind.Terrace, a = surface.ToWorld(seed, a), b = surface.ToWorld(seed, b), width = width });
					}
				}
				if (strip.Count >= 3)
				{
					strips.Add(strip);
				}
			}
			return strips;
		}

		/// Where the line of points p with p·normal = level crosses a convex polygon
		private static bool Chord(List<Vector2> polygon, Vector2 normal, float level, out Vector2 a, out Vector2 b)
		{
			List<Vector2> found = new List<Vector2>();
			for (int i = 0; i < polygon.Count; i++)
			{
				Vector2 p = polygon[i];
				Vector2 q = polygon[(i + 1) % polygon.Count];
				float dp = Vector2.Dot(p, normal) - level;
				float dq = Vector2.Dot(q, normal) - level;
				if ((dp >= 0) != (dq >= 0))
				{
					found.Add(Vector2.Lerp(p, q, dp / (dp - dq)));
				}
			}
			a = found.Count > 0 ? found[0] : Vector2.zero;
			b = found.Count > 1 ? found[1] : a;
			return found.Count >= 2;
		}

		/// Cut a convex piece in two across its length, again and again, until it is no bigger than half again the size
		/// aimed at. A piece deeper than twice the plot depth is first cut once lengthwise (only once, so each half keeps
		/// its long side on the path)
		private static void Cut(List<Vector2> piece, float target, float jitter, float depth, bool cutLengthwise, System.Random random, List<List<Vector2>> plots)
		{
			float area = Area(piece);
			if (area <= target * 1.5f || piece.Count < 3)
			{
				plots.Add(piece);
				return;
			}
			Bounds2(piece, out Vector2 axis, out Vector2 centre, out float length, out float width);
			bool lengthwise = !cutLengthwise && width > 2 * depth;
			Vector2 across = new Vector2(-axis.y, axis.x);
			Vector2 normal = lengthwise ? across : axis;
			float span = lengthwise ? width : length;
			float turn = ((float)random.NextDouble() * 2 - 1) * jitter * 30 * Mathf.Deg2Rad;
			normal = new Vector2(normal.x * Mathf.Cos(turn) - normal.y * Mathf.Sin(turn), normal.x * Mathf.Sin(turn) + normal.y * Mathf.Cos(turn));
			Vector2 at = centre + (lengthwise ? across : axis) * (((float)random.NextDouble() * 2 - 1) * jitter * span * 0.5f);
			List<Vector2> one = Clip(piece, at, normal, 0);
			List<Vector2> other = Clip(piece, at, -normal, 0);
			if (one.Count < 3 || other.Count < 3)
			{
				plots.Add(piece);
				return;
			}
			Cut(one, target, jitter, depth, cutLengthwise || lengthwise, random, plots);
			Cut(other, target, jitter, depth, cutLengthwise || lengthwise, random, plots);
		}

		/// The smallest rectangle round a convex polygon, by trying each edge's direction: its long axis, centre, length
		/// along the axis and width across it
		public static void Bounds2(List<Vector2> polygon, out Vector2 axis, out Vector2 centre, out float length, out float width)
		{
			axis = Vector2.right;
			centre = Vector2.zero;
			length = 0;
			width = 0;
			float best = float.PositiveInfinity;
			for (int i = 0; i < polygon.Count; i++)
			{
				Vector2 u = polygon[(i + 1) % polygon.Count] - polygon[i];
				if (u.sqrMagnitude < 1e-6f)
				{
					continue;
				}
				u.Normalize();
				Vector2 v = new Vector2(-u.y, u.x);
				float uMin = float.PositiveInfinity;
				float uMax = float.NegativeInfinity;
				float vMin = float.PositiveInfinity;
				float vMax = float.NegativeInfinity;
				foreach (Vector2 p in polygon)
				{
					uMin = Mathf.Min(uMin, Vector2.Dot(p, u));
					uMax = Mathf.Max(uMax, Vector2.Dot(p, u));
					vMin = Mathf.Min(vMin, Vector2.Dot(p, v));
					vMax = Mathf.Max(vMax, Vector2.Dot(p, v));
				}
				float area = (uMax - uMin) * (vMax - vMin);
				if (area < best)
				{
					best = area;
					bool longAlongU = uMax - uMin >= vMax - vMin;
					axis = longAlongU ? u : v;
					length = longAlongU ? uMax - uMin : vMax - vMin;
					width = longAlongU ? vMax - vMin : uMax - uMin;
					centre = u * ((uMin + uMax) / 2) + v * ((vMin + vMax) / 2);
				}
			}
		}

		public static float Area(IReadOnlyList<Vector2> polygon)
		{
			float twice = 0;
			for (int i = 0; i < polygon.Count; i++)
			{
				Vector2 p = polygon[i];
				Vector2 q = polygon[(i + 1) % polygon.Count];
				twice += p.x * q.y - q.x * p.y;
			}
			return Mathf.Abs(twice) / 2;
		}

		/// Whether a path from a to b would run over a railway's bridge, where a line crosses a river: a path doesn't cross
		/// the line on its bridge (Majeric, 2026-10-28), so that stretch is left out and its ground stays open
		private static bool OverRailBridge(Vector3 a, Vector3 b, float width, WorldClaims claims, List<int> spots)
		{
			Vector3 s = b - a;
			foreach (int i in spots)
			{
				SpotClaim spot = claims.Spots[i];
				if (spot.kind != ClaimKind.Bridge)
				{
					continue;
				}
				float t = s.sqrMagnitude > 0 ? Mathf.Clamp01(Vector3.Dot(spot.centre - a, s) / s.sqrMagnitude) : 0;
				if ((a + s * t - spot.centre).magnitude < spot.radius + width / 2)
				{
					return true;
				}
			}
			return false;
		}

		/// Whether a path from a to b would reach a claimed spot that keeps ways off (ClaimRules: a lake): left out, its
		/// ground open
		private static bool KeptOff(Vector3 a, Vector3 b, float width, WorldClaims claims, ClaimRules rules, List<int> spots)
		{
			Vector3 s = b - a;
			foreach (int i in spots)
			{
				SpotClaim spot = claims.Spots[i];
				if (!rules.Excludes(spot.kind, false, Occupant.Way))
				{
					continue;
				}
				float t = s.sqrMagnitude > 0 ? Mathf.Clamp01(Vector3.Dot(spot.centre - a, s) / s.sqrMagnitude) : 0;
				if ((a + s * t - spot.centre).magnitude < spot.radius + width / 2)
				{
					return true;
				}
			}
			return false;
		}

		/// Whether a plot lies where a claim keeps buildings off (ClaimRules: a railway, river, crossing or other claimed
		/// spot): tried at its corners, the middles of its sides, its centre and halfway from its centre to each corner
		/// (lanes and walls on the cell edges give way to the streets)
		private static bool OnClaim(Vector3[] corners, WorldClaims claims, ClaimRules rules, List<int> lines, List<int> spots)
		{
			Vector3 centre = Vector3.zero;
			foreach (Vector3 p in corners)
			{
				centre += p;
			}
			centre /= corners.Length;
			bool Taken(Vector3 p) => !claims.Allows(p, -1, Occupant.Building, rules, lines, spots, false);
			if (Taken(centre))
			{
				return true;
			}
			for (int i = 0; i < corners.Length; i++)
			{
				Vector3 p = corners[i];
				Vector3 q = corners[(i + 1) % corners.Length];
				if (Taken(p) || Taken((p + q) / 2) || Taken((p + centre) / 2))
				{
					return true;
				}
			}
			return false;
		}

		/// The paths reaching each cell, and each cell's plots
		public void ByCell(WorldCells cells, out List<StreetPath>[] paths, out List<Plot>[] plots)
		{
			paths = new List<StreetPath>[cells.Count];
			plots = new List<Plot>[cells.Count];
			foreach (StreetPath path in Paths)
			{
				foreach (int c in WorldGroundEdits.Reached(cells, path.a, path.b, path.width / 2))
				{
					(paths[c] ??= new List<StreetPath>()).Add(path);
				}
			}
			foreach (Plot plot in Plots)
			{
				(plots[plot.cell] ??= new List<Plot>()).Add(plot);
			}
		}

		public byte[] ToBytes()
		{
			using MemoryStream stream = new MemoryStream();
			using BinaryWriter writer = new BinaryWriter(stream);
			writer.Write(Magic);
			writer.Write(Version);
			writer.Write(JsonUtility.ToJson(Settings));
			writer.Write(Paths.Length);
			foreach (StreetPath path in Paths)
			{
				writer.Write((byte)path.kind);
				Write(writer, path.a);
				Write(writer, path.b);
				writer.Write(path.width);
			}
			writer.Write(Plots.Length);
			foreach (Plot plot in Plots)
			{
				writer.Write(plot.settlement);
				writer.Write(plot.cell);
				writer.Write(plot.ring);
				writer.Write(plot.corners.Length);
				foreach (Vector3 p in plot.corners)
				{
					Write(writer, p);
				}
			}
			writer.Write(Benches.Length);
			foreach (Bench bench in Benches)
			{
				writer.Write(bench.cell);
				writer.Write(bench.level);
				writer.Write(bench.corners.Length);
				foreach (Vector3 p in bench.corners)
				{
					Write(writer, p);
				}
			}
			writer.Flush();
			return stream.ToArray();
		}

		public static WorldStreets FromBytes(byte[] bytes)
		{
			using MemoryStream stream = new MemoryStream(bytes);
			using BinaryReader reader = new BinaryReader(stream);
			if (reader.ReadInt32() != Magic)
			{
				throw new InvalidDataException("not a streets file");
			}
			int version = reader.ReadInt32();
			if (version != Version)
			{
				throw new InvalidDataException($"streets version {version}, expected {Version}: lay them out again");
			}
			StreetSettings settings = JsonUtility.FromJson<StreetSettings>(reader.ReadString());
			StreetPath[] paths = new StreetPath[reader.ReadInt32()];
			for (int i = 0; i < paths.Length; i++)
			{
				paths[i] = new StreetPath { kind = (PathKind)reader.ReadByte(), a = Read(reader), b = Read(reader), width = reader.ReadSingle() };
			}
			Plot[] plots = new Plot[reader.ReadInt32()];
			for (int i = 0; i < plots.Length; i++)
			{
				Plot plot = new Plot { settlement = reader.ReadInt32(), cell = reader.ReadInt32(), ring = reader.ReadInt32() };
				plot.corners = new Vector3[reader.ReadInt32()];
				for (int k = 0; k < plot.corners.Length; k++)
				{
					plot.corners[k] = Read(reader);
				}
				plots[i] = plot;
			}
			Bench[] benches = new Bench[reader.ReadInt32()];
			for (int i = 0; i < benches.Length; i++)
			{
				Bench bench = new Bench { cell = reader.ReadInt32(), level = reader.ReadSingle() };
				bench.corners = new Vector3[reader.ReadInt32()];
				for (int k = 0; k < bench.corners.Length; k++)
				{
					bench.corners[k] = Read(reader);
				}
				benches[i] = bench;
			}
			return new WorldStreets(settings, paths, plots, benches);
		}

		private static void Write(BinaryWriter writer, Vector3 v)
		{
			writer.Write(v.x);
			writer.Write(v.y);
			writer.Write(v.z);
		}

		private static Vector3 Read(BinaryReader reader) => new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
	}
}
