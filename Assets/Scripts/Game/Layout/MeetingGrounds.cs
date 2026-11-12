using System.Collections.Generic;
using UnityEngine;

namespace Layout
{
	/// The ground one meeting holds: a strip from a to b, this far either side of it (a disc where they are one point)
	public struct MeetingGround
	{
		public Vector3 a, b;
		public float radius;

		/// A turnout's ground runs from its toe to where its two lines stand this far apart (m): room for a structure
		/// each; and this far either side of the line (m)
		private const float TurnoutClear = 12, TurnoutHalf = 6;

		/// What a way's crossing keeps clear beside it, past its own verge (m), and the furthest its ground runs along
		/// the way from the crossing's middle (m), however shallow the angle
		private const float WayClear = 5, LongestReach = 60;

		/// The ground a railway's crossing of a river takes each way from its middle, at the least (m): a culvert's headwalls
		/// and wings, a bridge's abutments. Its claim is often smaller, the stream's own width
		public const float RailOverRiver = 15;

		public Vector3 Middle => (a + b) / 2;

		/// The furthest any of it lies from its middle
		public float Extent => (b - a).magnitude / 2 + radius;

		public static MeetingGround Disc(Vector3 centre, float radius) => new MeetingGround { a = centre, b = centre, radius = radius };

		/// How far a turnout's ground runs from its toe (m): to where its leg, curving away at this radius, stands clear
		public static float TurnoutLength(float legRadius) => Mathf.Sqrt(2 * Mathf.Max(legRadius, 50) * TurnoutClear);

		/// A turnout's: from its toe the way its lines go, to where they have parted
		public static MeetingGround Turnout(Vector3 toe, Vector3 along, float legRadius) =>
			new MeetingGround { a = toe, b = toe + along.normalized * TurnoutLength(legRadius), radius = TurnoutHalf };

		/// A way's crossing of a river or a railway: along the way as far each side of the crossing's middle as what it
		/// crosses reaches, and the way's own width with its verge and a little clear
		public static MeetingGround Crossing(Vector3 at, Vector3 alongWay, float reach, float wayWidth)
		{
			Vector3 half = alongWay.normalized * Mathf.Min(reach, LongestReach);
			return new MeetingGround { a = at - half, b = at + half, radius = wayWidth / 2 + ClaimRules.TownVerge + WayClear };
		}

		public bool Overlaps(MeetingGround other)
		{
			float reach = radius + other.radius;
			return SqrDistance(a, b, other.a, other.b) < reach * reach;
		}

		/// The least distance, squared, between two segments
		internal static float SqrDistance(Vector3 p1, Vector3 q1, Vector3 p2, Vector3 q2)
		{
			Vector3 d1 = q1 - p1, d2 = q2 - p2, r = p1 - p2;
			float a = d1.sqrMagnitude, e = d2.sqrMagnitude, f = Vector3.Dot(d2, r);
			float s, t;
			if (a <= 1e-9f && e <= 1e-9f)
			{
				return r.sqrMagnitude;
			}

			if (a <= 1e-9f)
			{
				s = 0;
				t = Mathf.Clamp01(f / e);
			}
			else
			{
				float c = Vector3.Dot(d1, r);
				if (e <= 1e-9f)
				{
					t = 0;
					s = Mathf.Clamp01(-c / a);
				}
				else
				{
					float b = Vector3.Dot(d1, d2), denominator = a * e - b * b;
					s = denominator > 1e-9f ? Mathf.Clamp01((b * f - c * e) / denominator) : 0;
					t = (b * s + f) / e;
					if (t < 0)
					{
						t = 0;
						s = Mathf.Clamp01(-c / a);
					}
					else if (t > 1)
					{
						t = 1;
						s = Mathf.Clamp01((b - c) / a);
					}
				}
			}

			return (p1 + d1 * s - (p2 + d2 * t)).sqrMagnitude;
		}
	}

	/// A railway station as its ground, its benches and the railway all read it: where it stands on its line (a terminus's
	/// LayoutRailway.TerminusReach in from its buffer, so its plinth ends at the buffer), the way the line runs there, the
	/// way across it (right of along), its level (the track's), and whether only one line ends at its node
	public struct StationSite
	{
		public Vector3 node, centre, along, across;
		public float level;
		public bool terminus;

		/// A terminus's station stands this far in from its line's end (m: LayoutRailway.TerminusReach)
		public const float TerminusReach = 46;

		/// The station's footprint: half its width either side of the line (m; the plinth's back 16 m out and its courses,
		/// the deck 16 m out on the far side) and half its length (the plinth's 46 m and its courses); the forecourt's half
		/// length along the line
		public const float Half = 17.5f, HalfLength = 47.5f, ForecourtHalf = 17;

		/// The graded slope round a station: 1 in 3, 1 in 2 where 1 in 3 would run past 20 m, and no further than the
		/// benches grade (WorldStreets.BenchBank)
		public static float Graded(float height) => Mathf.Min(height * 3 > 20 ? height * 2 : height * 3, 45);

		/// Every station of the corridors, once each
		public static List<StationSite> All(WorldCorridors corridors)
		{
			List<StationSite> sites = new List<StationSite>();
			if (corridors == null)
			{
				return sites;
			}

			List<(Vector3 at, Corridor line, bool last)> ends = new List<(Vector3, Corridor, bool)>();
			foreach (Corridor line in corridors.Corridors)
			{
				if (line.track == null || line.points.Length < 2)
				{
					continue;
				}
				if (line.startStation)
				{
					ends.Add((line.points[0], line, false));
				}
				if (line.endStation)
				{
					ends.Add((line.points[line.points.Length - 1], line, true));
				}
			}

			foreach ((Vector3 at, Corridor line, bool last) in ends)
			{
				if (sites.Exists(s => (s.node - at).sqrMagnitude < 1))
				{
					continue;
				}
				int n = line.points.Length, count = ends.FindAll(e => (e.at - at).sqrMagnitude < 1).Count;
				Vector3 Point(int k) => line.points[last ? n - 1 - k : k];
				float Track(int k) => line.track[last ? n - 1 - k : k];
				Vector3 up = at.normalized;
				Vector3 ahead = at;
				for (int k = 1; k < n && (ahead - at).magnitude < 20; k++)
				{
					ahead = Point(k);
				}
				Vector3 along = Vector3.ProjectOnPlane(ahead - at, up).normalized;
				StationSite site = new StationSite { node = at, along = along, across = Vector3.Cross(up, along), terminus = count <= 1, centre = at, level = Track(0) };
				if (site.terminus)
				{
					float run = 0;
					for (int k = 1; k < n; k++)
					{
						run += Vector3.Distance(Point(k - 1), Point(k));
						if (run >= TerminusReach)
						{
							site.centre = Point(k);
							site.level = Track(k);
							break;
						}
					}
				}
				sites.Add(site);
			}
			return sites;
		}

		/// The land's mean over its forecourt on one side (+1 across, -1 the other) as a height over the station's level to
		/// the half metre (as the railway reads it back), and the forecourt's middle, where the flight down to that height
		/// puts it (StationMeasures.StreetSocket); found three times so the two agree
		public float Forecourt(float side, WorldHeights heights, out Vector3 middle)
		{
			float radius = centre.magnitude, height = 0;
			middle = centre;
			const float half = World.StationMeasures.ForecourtDepth / 2;
			for (int pass = 0; pass < 3; pass++)
			{
				middle = centre + across * (side * (World.StationMeasures.StreetSocket(height) - half));
				if (heights == null)
				{
					break;
				}
				float sum = 0;
				for (int i = -1; i <= 1; i++)
				{
					for (int j = -1; j <= 1; j++)
					{
						sum += heights.HeightAt((middle + across * (i * half) + along * (j * ForecourtHalf)).normalized * radius);
					}
				}
				height = Mathf.Clamp(Mathf.Round((sum / 9 - level) * 2) / 2, -World.StationMeasures.GroundReach, World.StationMeasures.GroundReach);
			}
			return height;
		}

		/// Which sides its forecourt may stand on: the one facing its town's centre (StationMeasures.TownSide), or both where
		/// that is too near the line to say or unknown (the outside of the line's curve then decides in the game)
		public float[] Sides(WorldCells cells, WorldSettlements settlements)
		{
			int place = cells != null && settlements != null ? settlements.SettlementOf[cells.CellAt(node)] : -1;
			float facing = place >= 0 ? World.StationMeasures.TownSide(cells.Seeds[settlements.Places[place].centre], centre, across) : 0;
			return facing != 0 ? new[] { facing } : new[] { -1f, 1f };
		}

		/// How far the plinth's level stands from the land round it at the most (m), over its outline and, with heights, the
		/// land's mean under it (m; signed, the level over the land)
		public float Relief(WorldHeights heights, out float overMean)
		{
			overMean = 0;
			if (heights == null)
			{
				return 5;
			}
			float most = 0, sum = 0;
			float[] land = Land(heights);
			foreach (float h in land)
			{
				most = Mathf.Max(most, Mathf.Abs(h - level));
				sum += h;
			}
			overMean = level - sum / land.Length;
			return most;
		}

		/// The land's heights under its plinth, at the points the railway reads them at (StationMeasures.Footprint)
		public float[] Land(WorldHeights heights)
		{
			Vector3[] points = World.StationMeasures.Footprint(centre, along, across);
			float[] land = new float[points.Length];
			for (int i = 0; i < points.Length; i++)
			{
				land[i] = heights.HeightAt(points[i]);
			}
			return land;
		}

		/// Its form (StationMeasures.FormOf): on levelled ground, raised on arches, or sunk; with its height over the land's mean
		/// and its piers' reach below that, as the railway reads them back. Without heights, on the ground
		public World.StationMeasures.Form Form(WorldHeights heights, out float overLand, out float footing)
		{
			overLand = footing = 0;
			if (heights == null)
			{
				return World.StationMeasures.Form.Ground;
			}
			overLand = World.StationMeasures.OverLand(level, Land(heights), out footing);
			return World.StationMeasures.FormOf(overLand);
		}

		/// Its ground (docs/station-concepts.md): the plinth and its bench with the graded slope round it, and on each side
		/// its forecourt may take, the walk out and the forecourt with its own slope. Held by MeetingGrounds so ways, crossings
		/// and stubs keep off it (Majeric, 2026-11-11: "Every procedural gen system needs to use the reservation system")
		public List<MeetingGround> Grounds(WorldHeights heights, WorldCells cells, WorldSettlements settlements)
		{
			List<MeetingGround> grounds = new List<MeetingGround>();
			float slope = Graded(Relief(heights, out float _));
			grounds.Add(new MeetingGround { a = centre - along * HalfLength, b = centre + along * HalfLength, radius = Half + slope });
			foreach (float side in Sides(cells, settlements))
			{
				float height = Forecourt(side, heights, out Vector3 middle);
				float reach = ForecourtHalf + Graded(Mathf.Abs(height) * 0.25f + 1);
				Vector3 far = middle + across * (side * World.StationMeasures.ForecourtDepth / 2);
				Vector3 near = centre + across * (side * Half);
				float length = Vector3.Distance(near, far);
				Vector3 end = length > reach - 3 ? far - across * (side * (reach - 3)) : near;
				grounds.Add(new MeetingGround { a = near, b = end, radius = reach });
			}
			return grounds;
		}
	}

	/// The ground every meeting of the plan holds, asked and added to as the plan is laid (Majeric, 2026-11-11: "Every
	/// procedural gen system needs to use the reservation system"; "It should be a function of the code"; and, on
	/// snapshot YJFY's turnout, culverts and river walks in one place, "How do we create a better system where we don't
	/// get messy intersections?"). A meeting is anywhere two things of the plan come together and something is built for
	/// it. Each holds its ground, and a new one is laid only by reserving ground no other holds: Reserve is the one way
	/// to get a crossing, so two can't stack. One refused isn't built; what asked stops short of it (docs/world-plan.md,
	/// "How it runs": no room, a dead end short of the obstacle). Starts with what the first layers made: the railways'
	/// bridges, culverts, junctions, portals and turnouts, the rivers' confluences, the lanes' crossings
	public class MeetingGrounds
	{
		private const float Cell = 200;

		private readonly Dictionary<Vector3Int, List<MeetingGround>> held = new Dictionary<Vector3Int, List<MeetingGround>>();
		private readonly List<MeetingGround> stations = new List<MeetingGround>();
		private float furthest;

		/// The stations' grounds (StationSite.Grounds), held among the rest
		public IReadOnlyList<MeetingGround> Stations => stations;

		/// The stretches of a way from a to b, half as wide as given, that keep off every station's ground, as fractions of
		/// its length: a way meeting a station stops short of its slope (and a stub's turning head with it)
		public List<(float from, float to)> OffStations(Vector3 a, Vector3 b, float half)
		{
			List<(float, float)> free = new List<(float, float)>();
			List<MeetingGround> near = stations.FindAll(g => MeetingGround.SqrDistance(a, b, g.a, g.b) < (g.radius + half) * (g.radius + half));
			if (near.Count == 0)
			{
				free.Add((0, 1));
				return free;
			}

			int steps = Mathf.Max(2, Mathf.CeilToInt(Vector3.Distance(a, b) / 2));
			float start = -1;
			for (int i = 0; i <= steps; i++)
			{
				float t = i / (float)steps;
				Vector3 p = Vector3.Lerp(a, b, t);
				bool on = near.Exists(g => MeetingGround.SqrDistance(p, p, g.a, g.b) < (g.radius + half) * (g.radius + half));
				if (!on && start < 0)
				{
					start = t;
				}
				else if (on && start >= 0)
				{
					free.Add((start, t));
					start = -1;
				}
			}
			if (start >= 0)
			{
				free.Add((start, 1));
			}
			return free;
		}

		public int Granted { get; private set; }
		public int Refused { get; private set; }

		/// Whether a claimed spot is a meeting, holding its ground against others
		public static bool IsMeeting(ClaimKind kind) =>
			kind == ClaimKind.Bridge || kind == ClaimKind.GradeCrossing || kind == ClaimKind.Confluence || kind == ClaimKind.Junction || kind == ClaimKind.LaneCrossing ||
			kind == ClaimKind.RailPortal;

		/// The grounds held before the town ways are laid. The turnouts come from the corridors, as they make no claim.
		/// Without the lanes' crossings for the one asking on their behalf (CellPackBaker.Crossings), or each would find its
		/// own claim in its way
		public static MeetingGrounds From(WorldClaims claims, WorldCorridors corridors, bool laneCrossings = true, WorldHeights heights = null, WorldCells cells = null,
			WorldSettlements settlements = null)
		{
			MeetingGrounds grounds = new MeetingGrounds();
			// Each station's whole ground, as its benches level and grade it (with no heights, a slope of 15 m round it and a
			// forecourt either side)
			foreach (StationSite site in StationSite.All(corridors))
			{
				foreach (MeetingGround ground in site.Grounds(heights, cells, settlements))
				{
					grounds.Hold(ground);
					grounds.stations.Add(ground);
				}
			}

			foreach (SpotClaim spot in claims.Spots)
			{
				if (IsMeeting(spot.kind) && (laneCrossings || spot.kind != ClaimKind.LaneCrossing))
				{
					grounds.Hold(MeetingGround.Disc(spot.centre, spot.kind == ClaimKind.Bridge ? Mathf.Max(spot.radius, MeetingGround.RailOverRiver) : spot.radius));
				}
			}

			if (corridors != null)
			{
				foreach (Node node in corridors.Nodes)
				{
					if (node.kind == NodeKind.Turnout)
					{
						grounds.Hold(MeetingGround.Turnout(node.centre, node.along, node.legRadius));
					}
				}
			}

			return grounds;
		}

		private static Vector3Int Key(Vector3 at) => new Vector3Int(Mathf.FloorToInt(at.x / Cell), Mathf.FloorToInt(at.y / Cell), Mathf.FloorToInt(at.z / Cell));

		/// Whether no meeting holds any of this ground
		public bool Free(MeetingGround ground)
		{
			Vector3 middle = ground.Middle;
			int reach = Mathf.CeilToInt((ground.Extent + furthest) / Cell);
			Vector3Int key = Key(middle);
			for (int x = -reach; x <= reach; x++)
			{
				for (int y = -reach; y <= reach; y++)
				{
					for (int z = -reach; z <= reach; z++)
					{
						if (!held.TryGetValue(key + new Vector3Int(x, y, z), out List<MeetingGround> list))
						{
							continue;
						}

						foreach (MeetingGround other in list)
						{
							if (ground.Overlaps(other))
							{
								return false;
							}
						}
					}
				}
			}

			return true;
		}

		/// Holds this ground without asking: for what is already laid
		public void Hold(MeetingGround ground)
		{
			Vector3Int key = Key(ground.Middle);
			if (!held.TryGetValue(key, out List<MeetingGround> list))
			{
				held[key] = list = new List<MeetingGround>();
			}

			list.Add(ground);
			furthest = Mathf.Max(furthest, ground.Extent);
		}

		/// Asks for this ground and holds it if no other meeting has any of it. False: the meeting may not be made here
		public bool Reserve(MeetingGround ground)
		{
			if (!Free(ground))
			{
				Refused++;
				return false;
			}

			Hold(ground);
			Granted++;
			return true;
		}
	}
}
