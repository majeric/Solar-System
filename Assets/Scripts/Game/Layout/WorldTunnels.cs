using System.Collections.Generic;
using UnityEngine;

namespace Layout
{
	/// One end of a bore: the plan's point the portal's face stands at, looking out along the line, and how the hill is
	/// shaped to take it
	public class TunnelPortal
	{
		/// The corridor and the plan's point on it
		public int corridor;
		public int point;

		/// Where the face's foot stands (m, on the base surface)
		public Vector3 centre;

		/// Along the line, into the hill, flat on the surface there
		public Vector3 forward;

		/// The top of the ballast at the face (m over the base surface, as Corridor.track)
		public float bed;

		/// How far the cutting's slopes reach from the line at the face (m)
		public float sides;

		/// When two lines enter the hill side by side and share this portal (WorldTunnels.Paired): the other line's corridor
		/// and point (else -1), and how far apart the two tracks' centres stand across the face (m; 0 for one track)
		public int pairedCorridor = -1;
		public int pairedPoint = -1;
		public float apart;
	}

	/// Where the railways go underground, and the hill shaped round each end (to-do 80). Real tunnels start as a short
	/// cut-and-cover box in the end of a cutting: a retained headwall across the cutting, the hill brought back over the
	/// box, and the bored tunnel behind. So here. The cutting runs square up to the portal; at the wall's back the ground
	/// steps up to the wall's top and the hill rises from there; the bore runs under the ground the whole way, so the
	/// only ground in its way is that step, which the fine ground leaves out behind the wall (Hole). The rules for what
	/// is worth boring live here, for the lanes, the ground edits and the tests to agree on
	public static class WorldTunnels
	{
		/// Shorter than this a bore isn't worth two portals: the line stays in its cutting (m)
		public const float ShortestBore = 60;

		/// Daylight shorter than this between two bores: one bore, the ground carried over it (m). 60 m until Majeric's
		/// decision of 2026-11-11 ("Yes, Join them"), taken to rid the plan of pairs of tunnel mouths close together
		public const float ShortestGap = 120;

		/// A line that ends in a bore comes out to the daylight this far before its end (m)
		public const float OpenAtEnd = 40;

		/// A line stays in the open this far from where it meets others (m), unless the bore carries on through the meeting:
		/// by then a leg leaving at a turnout is well clear of the line it left, so each portal has its own cutting. A bore
		/// never carries on through a station, and a line alone on its side of one opens only past its own platform and
		/// turnouts (Corridor.startClear): a platform needs open air, and a further opening is only a deeper cutting
		public const float OpenAtMeeting = 200;

		/// Where lines meet out in the country (a junction, not a station), past this they may bore where the cutting would be
		/// deeper than DeepestOpen (m): by then the turnouts are done and the lines are far enough apart for a portal each.
		/// Held open the whole OpenAtMeeting, a junction in the hills had 30 m cuttings with sheer faces, the lines parting
		/// through them (Majeric, 2026-11-03: "Bore sooner"). Real railways tunnel past about 18 m
		public const float JunctionOpen = 120, DeepestOpen = 18;

		/// Another line's end this near (m) meets this one, and may carry the bore on
		private const float Meets = 20;

		/// The wall's depth along the line, from its face to its back, where the ground steps up (m). The wall's and its
		/// roof's measurements are PortalMeasures', which the portal's model is drawn to as well
		public const float WallDepth = Heliopause.GeometryNodes.PortalMeasures.WallDepth;

		/// The top of the wall over the ballast (m): the bore's crown (5.2) and the box's roof
		public const float WallTop = Heliopause.GeometryNodes.PortalMeasures.WallTop;

		/// The half width the wall's flat top spans (m): a main line's bed and margin; a branch's fits inside
		public const float WallHalf = Heliopause.GeometryNodes.PortalMeasures.WallHalf;

		/// How far the slopes round the portal rise for a metre back from the wall, and how far they go (m)
		private const float BackSlope = 1, BackReach = 30;

		/// How far back from the wall ground lower than the wall's top is brought up to it (m)
		private const float CoverLength = 12;

		/// The hole behind the wall: its half width (the lining's half width and a small triangle's reach) and how far it
		/// runs either side of the step (a small triangle's reach and a little), so every triangle across the opening goes
		public const float HoleHalf = 4.8f, HoleEitherSide = 1.4f;

		/// How far behind the step the ground stays at the wall's top before the hill rises from it (m), under the roof's
		/// slab: past the far corners of the triangles the hole takes (a triangle whose middle is HoleEitherSide behind
		/// the step has corners up to as far again behind it), and well short of the slab's back edge, so the hole's cut
		/// edge lies inside the slab and the hill comes up through the slab's top. Rising from the step itself, the cut
		/// edge stood up to 2.8 m over the roof with nothing between the two: a slot into the hill above every portal,
		/// which the roof's shrubs hid until they came off (2026-11-12)
		private const float Shelf = 2 * HoleEitherSide + 0.4f;

		/// The shelf ends where the slab's top still covers it with room for a triangle's rise (m; PortalMeasures)
		private const float ShelfMost = Heliopause.GeometryNodes.PortalMeasures.RoofFront + Heliopause.GeometryNodes.PortalMeasures.RoofDepth - Heliopause.GeometryNodes.PortalMeasures.WallDepth - 1;

		/// The ground a portal holds as a claim, from its face (m): the wall and its wings. Until 2026-11-11 its whole claim;
		/// now the claim is the ground it really takes (PortalReach, Edit), which the hill cut back behind the wall reaches
		public const float ClaimRadius = 20;

		/// The least ground a portal takes round its face (m): Edit's radius where the cutting has no sides yet. What a
		/// portal's claim holds, and how far past a turnout's ground a bore must stay
		public static readonly float PortalReach = Mathf.Sqrt((BackReach + WallDepth) * (BackReach + WallDepth) + (WallHalf + 2) * (WallHalf + 2));

		/// Two lines entering the hill side by side share one portal (Majeric, 2026-11-11: "Tunnels and tunnel entrances should
		/// be flexible enough to house more than one track"; docs/intersections-kit.md 1f, piece 17). Tracks nearer than
		/// DoubleMost across the face share one wide opening (Portal, Double); nearer than TwinMost, one wall with an opening
		/// each and a pier between (Portal, Twin). The kit says 6 m for a 4.8 m opening; ours is 6.6 m wide, and two of them with
		/// a pier between need 9.2 m, so below that the opening is one (m). A twin reached 20 m until Majeric widened it
		/// (2026-11-12, asked whether it should reach further than the one pair it served: "Yes, up to 32 m")
		public const float DoubleMost = 9.2f, TwinMost = 32;

		/// How far apart along their lines two faces may stand and still share a wall (m), and how far their lines may turn
		/// from each other there (degrees)
		private const float PairAlong = 30, PairTurn = 40;

		/// How near a line must pass a turnout's toe for the turnout to be one of its own (m)
		private const float OwnTurnout = 12;

		/// How far from a line's end its bore must stay open for the turnouts standing on it there (m along the line): past
		/// each one's ground (MeetingGround.Turnout) and the room a portal takes beyond it. A turnout can stand well out from
		/// its node (RailAlignment.TurnoutHold moves it clear of rivers), and the lines share one track as far as its toe: a
		/// bore beginning before it would hold the turnout, and both lines' portals in one place
		private static float TurnoutRoom(Corridor line, float[] along, WorldCorridors corridors, bool fromEnd)
		{
			float room = 0;
			int n = line.points.Length;
			foreach (Node node in corridors.Nodes)
			{
				if (node.kind != NodeKind.Turnout)
				{
					continue;
				}
				int nearest = -1;
				float best = OwnTurnout * OwnTurnout;
				for (int i = 0; i < n; i++)
				{
					float d = (line.points[i] - node.centre).sqrMagnitude;
					if (d < best)
					{
						best = d;
						nearest = i;
					}
				}
				if (nearest < 0)
				{
					continue;
				}
				float toe = fromEnd ? along[n - 1] - along[nearest] : along[nearest];
				// (one near the other end of the line is that end's)
				if (toe < along[n - 1] / 2)
				{
					room = Mathf.Max(room, toe + MeetingGround.TurnoutLength(node.legRadius) + PortalReach);
				}
			}
			return room;
		}

		/// Which of a line's points are underground: from its height under the ground there, without the bores too short
		/// to build, with the gaps too short to come up in, and coming out to the daylight before a dead end
		public static bool[] BorePoints(int corridor, WorldCorridors corridors, WorldHeights heights, RouteSettings settings)
		{
			Corridor line = corridors.Corridors[corridor];
			int n = line.points.Length;
			bool[] bore = new bool[n];
			if (!WorldCorridors.IsRailway(line.kind) || line.track == null)
			{
				return bore;
			}
			for (int i = 0; i < n; i++)
			{
				bore[i] = Deep(line, i, heights, settings);
			}
			float[] along = new float[n];
			for (int i = 1; i < n; i++)
			{
				along[i] = along[i - 1] + Vector3.Distance(line.points[i - 1], line.points[i]);
			}
			// A short gap filled in, then a short bore opened: the order that keeps a long tunnel over a dip whole
			Runs(bore, false, (from, to) =>
			{
				if (from > 0 && to < n - 1 && along[to + 1] - along[from - 1] < ShortestGap)
				{
					System.Array.Fill(bore, true, from, to - from + 1);
				}
			});
			bool first = !line.startStation && LongEnd(line, 0, heights, settings) && Carried(corridor, 0, corridors, heights, settings);
			bool last = !line.endStation && LongEnd(line, n - 1, heights, settings) && Carried(corridor, n - 1, corridors, heights, settings);
			void DropShort()
			{
				Runs(bore, true, (from, to) =>
				{
					bool carried = from == 0 && first || to == n - 1 && last;
					if (along[to] - along[from] < ShortestBore && !carried)
					{
						System.Array.Fill(bore, false, from, to - from + 1);
					}
				});
			}

			DropShort();
			// (a bore asks the turnouts on its line for their ground too: TurnoutRoom)
			float roomFirst = RailAlignment.TurnoutsAsk ? TurnoutRoom(line, along, corridors, false) : 0, roomLast = RailAlignment.TurnoutsAsk ? TurnoutRoom(line, along, corridors, true) : 0;
			float openFirst = Mathf.Max(roomFirst, line.startStation ? line.startClear : MeetsAnother(corridor, 0, corridors) ? OpenAtMeeting : OpenAtEnd);
			float openLast = Mathf.Max(roomLast, line.endStation ? line.endClear : MeetsAnother(corridor, n - 1, corridors) ? OpenAtMeeting : OpenAtEnd);
			bool junctionFirst = !line.startStation && MeetsAnother(corridor, 0, corridors), junctionLast = !line.endStation && MeetsAnother(corridor, n - 1, corridors);
			// By a junction the portal goes at the first point past JunctionOpen too deep to leave open, and the bore runs on
			// from there: opened point by point, a shallow point split a bore into pieces too short to keep
			for (int i = 0; i < n && junctionFirst && along[i] < Mathf.Max(OpenAtMeeting, roomFirst); i++)
			{
				if (along[i] >= Mathf.Max(JunctionOpen, roomFirst) && bore[i] && TooDeepToOpen(line, i, heights))
				{
					openFirst = along[i];
					break;
				}
			}
			for (int i = n - 1; i >= 0 && junctionLast && along[n - 1] - along[i] < Mathf.Max(OpenAtMeeting, roomLast); i--)
			{
				if (along[n - 1] - along[i] >= Mathf.Max(JunctionOpen, roomLast) && bore[i] && TooDeepToOpen(line, i, heights))
				{
					openLast = along[n - 1] - along[i];
					break;
				}
			}
			for (int i = 0; i < n && !first && along[i] < openFirst; i++)
			{
				bore[i] = false;
			}
			for (int i = n - 1; i >= 0 && !last && along[n - 1] - along[i] < openLast; i--)
			{
				bore[i] = false;
			}
			// And again after: opening the ends cuts a bore short, and a stub of one point by a junction stood two portals
			// back to back, the one facing the cutting raising its hill over the open line (Majeric, 2026-11-02, cell 4296)
			DropShort();
			return bore;
		}

		/// Whether another line's end meets a line's end here
		private static bool MeetsAnother(int corridor, int end, WorldCorridors corridors)
		{
			Vector3 at = corridors.Corridors[corridor].points[end];
			for (int k = 0; k < corridors.Corridors.Length; k++)
			{
				Corridor other = corridors.Corridors[k];
				if (k != corridor && WorldCorridors.IsRailway(other.kind) && other.track != null &&
				    ((other.points[0] - at).sqrMagnitude < Meets * Meets || (other.points[other.points.Length - 1] - at).sqrMagnitude < Meets * Meets))
				{
					return true;
				}
			}
			return false;
		}

		private static bool Deep(Corridor line, int i, WorldHeights heights, RouteSettings settings) => line.track[i] - heights.HeightAt(line.points[i]) <= -settings.TunnelFrom;

		private static bool TooDeepToOpen(Corridor line, int i, WorldHeights heights) => line.track[i] - heights.HeightAt(line.points[i]) <= -DeepestOpen;

		/// Each run of points of a kind, first to last
		private static void Runs(bool[] flags, bool kind, System.Action<int, int> run)
		{
			int i = 0;
			while (i < flags.Length)
			{
				if (flags[i] != kind)
				{
					i++;
					continue;
				}
				int end = i;
				while (end + 1 < flags.Length && flags[end + 1] == kind)
				{
					end++;
				}
				run(i, end);
				i = end + 1;
			}
		}

		/// Whether a bore worth building reaches a line's end
		private static bool LongEnd(Corridor line, int end, WorldHeights heights, RouteSettings settings)
		{
			int step = end == 0 ? 1 : -1;
			float length = 0;
			for (int i = end; i >= 0 && i < line.points.Length && Deep(line, i, heights, settings) && length < ShortestBore; i += step)
			{
				length += i + step >= 0 && i + step < line.points.Length ? Vector3.Distance(line.points[i], line.points[i + step]) : 0;
			}
			return length >= ShortestBore;
		}

		/// Whether a line's end goes on underground in another line meeting it there (a junction in a bore)
		private static bool Carried(int corridor, int end, WorldCorridors corridors, WorldHeights heights, RouteSettings settings)
		{
			Vector3 at = corridors.Corridors[corridor].points[end];
			for (int k = 0; k < corridors.Corridors.Length; k++)
			{
				Corridor other = corridors.Corridors[k];
				if (k == corridor || !WorldCorridors.IsRailway(other.kind) || other.track == null)
				{
					continue;
				}
				foreach (int e in new[] { 0, other.points.Length - 1 })
				{
					if ((other.points[e] - at).sqrMagnitude < Meets * Meets && LongEnd(other, e, heights, settings))
					{
						return true;
					}
				}
			}
			return false;
		}

		/// The portals of a line whose bore points are known: one where each bore comes out, its face at the bore's end
		/// point, looking out along the line. A bore's end at the line's end goes on in the line that meets it there.
		/// The sides are the cutting's reach at the point before, which the caller knows
		public static List<TunnelPortal> Portals(int corridor, bool[] bore, Corridor line, System.Func<int, float> sides)
		{
			List<TunnelPortal> portals = new List<TunnelPortal>();
			int n = line.points.Length;
			for (int i = 0; i < n; i++)
			{
				if (!bore[i])
				{
					continue;
				}
				if (i > 0 && !bore[i - 1])
				{
					portals.Add(Make(corridor, i, i + 1, line, sides(i - 1)));
				}
				if (i < n - 1 && !bore[i + 1])
				{
					portals.Add(Make(corridor, i, i - 1, line, sides(i + 1)));
				}
			}
			return portals;
		}

		private static TunnelPortal Make(int corridor, int point, int inward, Corridor line, float sides)
		{
			Vector3 centre = line.points[point];
			// The line's direction here, from either side where it can
			int a = Mathf.Max(0, Mathf.Min(point, inward) - 1), b = Mathf.Min(line.points.Length - 1, Mathf.Max(point, inward) + 1);
			Vector3 forward = line.points[b] - line.points[a];
			if (inward < point)
			{
				forward = -forward;
			}
			return new TunnelPortal
			{
				corridor = corridor, point = point, centre = centre, forward = Vector3.ProjectOnPlane(forward, centre.normalized).normalized, bed = line.track[point], sides = sides,
			};
		}

		/// All the portals on a planet from the corridors alone (the lanes' reserved ground, made before the ground edits), two
		/// lines side by side sharing one (Paired), as the ground edits pair them
		public static List<TunnelPortal> All(WorldCorridors corridors, WorldHeights heights, RouteSettings settings)
		{
			List<TunnelPortal> all = new List<TunnelPortal>();
			for (int k = 0; k < corridors.Corridors.Length; k++)
			{
				Corridor line = corridors.Corridors[k];
				if (WorldCorridors.IsRailway(line.kind) && line.track != null)
				{
					all.AddRange(Portals(k, BorePoints(k, corridors, heights, settings), line, _ => 0));
				}
			}
			return Paired(all);
		}

		/// Portals of different lines entering the hill side by side, joined: one for both (Join), the nearest pairs first, in
		/// place of the first of the two in the list; the rest as they were. It asks only where the faces stand and which way
		/// they look, never the cutting's reach, so the lanes' claims (All) and the ground edits, which list the portals in the
		/// same order with different reaches, join the same pairs
		public static List<TunnelPortal> Paired(List<TunnelPortal> portals)
		{
			float turn = Mathf.Cos(PairTurn * Mathf.Deg2Rad);
			float near = (TwinMost + PairAlong) * (TwinMost + PairAlong);
			List<(float across, int first, int second)> pairs = new List<(float across, int first, int second)>();
			for (int i = 0; i < portals.Count; i++)
			{
				for (int j = i + 1; j < portals.Count; j++)
				{
					TunnelPortal a = portals[i], b = portals[j];
					Vector3 d = b.centre - a.centre;
					if (a.corridor == b.corridor || d.sqrMagnitude > near || Vector3.Dot(a.forward, b.forward) < turn)
					{
						continue;
					}
					Frame(a, b, out Vector3 forward, out Vector3 right);
					float across = Mathf.Abs(Vector3.Dot(d, right));
					if (across <= TwinMost && Mathf.Abs(Vector3.Dot(d, forward)) <= PairAlong)
					{
						pairs.Add((across, i, j));
					}
				}
			}
			pairs.Sort((x, y) => x.across != y.across ? x.across.CompareTo(y.across) : x.first != y.first ? x.first.CompareTo(y.first) : x.second.CompareTo(y.second));
			TunnelPortal[] joined = new TunnelPortal[portals.Count];
			bool[] used = new bool[portals.Count];
			bool[] gone = new bool[portals.Count];
			foreach ((float _, int first, int second) in pairs)
			{
				if (used[first] || used[second])
				{
					continue;
				}
				used[first] = used[second] = gone[second] = true;
				joined[first] = Join(portals[first], portals[second]);
			}
			List<TunnelPortal> result = new List<TunnelPortal>();
			for (int i = 0; i < portals.Count; i++)
			{
				if (!gone[i])
				{
					result.Add(joined[i] ?? portals[i]);
				}
			}
			return result;
		}

		/// Two portals' shared way into the hill and the way across it, flat on the surface between them
		private static void Frame(TunnelPortal a, TunnelPortal b, out Vector3 forward, out Vector3 right)
		{
			Vector3 up = (a.centre + b.centre).normalized;
			forward = Vector3.ProjectOnPlane(a.forward + b.forward, up).normalized;
			right = Vector3.Cross(up, forward);
		}

		/// One portal for two lines: between their tracks, in the face of the one further out of the hill (the other's track
		/// runs a few metres under the box behind the wall before its own bore), on the higher bed (the lower track has the
		/// more headroom; the opening reaches down past both), the cutting's reach the greater
		private static TunnelPortal Join(TunnelPortal a, TunnelPortal b)
		{
			Frame(a, b, out Vector3 forward, out Vector3 right);
			float sa = Vector3.Dot(a.centre, forward), sb = Vector3.Dot(b.centre, forward);
			Vector3 middle = (a.centre + b.centre) / 2 + forward * (Mathf.Min(sa, sb) - (sa + sb) / 2);
			return new TunnelPortal
			{
				corridor = a.corridor, point = a.point, pairedCorridor = b.corridor, pairedPoint = b.point, centre = middle.normalized * ((a.centre.magnitude + b.centre.magnitude) / 2),
				forward = forward, bed = Mathf.Max(a.bed, b.bed), sides = Mathf.Max(a.sides, b.sides), apart = Mathf.Abs(Vector3.Dot(b.centre - a.centre, right)),
			};
		}

		/// The wall's flat top's half width for tracks so far apart (0: one track): the single portal's and half the distance
		public static float HalfWidth(float apart) => WallHalf + apart / 2;

		/// Whether tracks so far apart get an opening each (Portal, Twin) rather than one wide one (Portal, Double)
		public static bool Twin(float apart) => apart > DoubleMost;

		/// How far apart the tracks sharing a portal stand (m; 0 for one). A ground edit and a cell's portal carry it in their
		/// radius, which Edit works out from the wall's half width and the cutting's reach, so the baked files keep their form
		/// and every reader gets it the same way: here, and nowhere else
		public static float Apart(PadEdit portal)
		{
			float reach = BackReach + WallDepth;
			float half = Mathf.Sqrt(Mathf.Max(0, portal.radius * portal.radius - reach * reach)) - portal.sides - 2;
			float apart = 2 * (half - WallHalf);
			return apart < 0.05f ? 0 : apart;
		}

		/// The half width of the hole behind a portal's wall: across both tracks' openings where two share it
		public static float HoleHalfOf(PadEdit portal) => HoleHalf + Apart(portal) / 2;

		/// The ground round a portal, over what the other edits made of it: the cutting's own in front of the wall's back;
		/// behind, the hill cut back to the wall's top, level with it under the roof's slab (Shelf, dying away past the
		/// flat top's ends) and rising from there, and ground lower than the wall's top brought up over the box. The
		/// wall's top falls towards its ends as the cutting's slope rises, so the wall dies into the slope and the step
		/// behind it never stands past the wall
		public static float Ground(Vector3 point, float ground, float edited, PadEdit portal)
		{
			Vector3 up = portal.centre.normalized;
			Vector3 d = point - portal.centre;
			float s = Vector3.Dot(d, portal.forward) - WallDepth;
			if (s < 0 || s > BackReach)
			{
				return edited;
			}
			float x = Mathf.Abs(Vector3.Dot(d, Vector3.Cross(up, portal.forward)));
			float past = Mathf.Max(0, x - HalfWidth(Apart(portal)));
			if (past > portal.sides + 2)
			{
				return edited;
			}
			float wall = portal.height + Mathf.Max(WallTop - past / WorldGroundEdits.RailFace, past / WorldGroundEdits.RailFace);
			float cut = wall + Mathf.Max(0, s - Mathf.Max(0, Mathf.Min(Shelf, ShelfMost) - past)) * BackSlope;
			float cover = portal.height + WallTop - past - Mathf.Max(0, s - CoverLength);
			return Mathf.Clamp(ground, cover, cut);
		}

		/// Whether a point of the planet's surface lies in the hole behind a portal's wall: no ground is drawn or walked on here
		public static bool Hole(Vector3 point, PadEdit portal)
		{
			Vector3 d = point - portal.centre * (Vector3.Dot(point, portal.centre) / portal.centre.sqrMagnitude);
			float s = Vector3.Dot(d, portal.forward) - WallDepth;
			if (Mathf.Abs(s) > HoleEitherSide)
			{
				return false;
			}
			return Mathf.Abs(Vector3.Dot(d, Vector3.Cross(portal.centre.normalized, portal.forward))) <= HoleHalfOf(portal);
		}

		/// A portal as a ground edit. Its radius reaches the back of the hill shaped behind the wall's end, so it carries the
		/// wall's width, and with it how far apart two tracks sharing it stand (Apart)
		public static PadEdit Edit(TunnelPortal portal) => new PadEdit
		{
			portal = true, centre = portal.centre, forward = portal.forward, height = portal.bed, sides = portal.sides,
			radius = Mathf.Sqrt((BackReach + WallDepth) * (BackReach + WallDepth) + (HalfWidth(portal.apart) + portal.sides + 2) * (HalfWidth(portal.apart) + portal.sides + 2)),
		};
	}
}
