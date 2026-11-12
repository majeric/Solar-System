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
		private static float SqrDistance(Vector3 p1, Vector3 q1, Vector3 p2, Vector3 q2)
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
		private float furthest;

		public int Granted { get; private set; }
		public int Refused { get; private set; }

		/// Whether a claimed spot is a meeting, holding its ground against others
		public static bool IsMeeting(ClaimKind kind) =>
			kind == ClaimKind.Bridge || kind == ClaimKind.GradeCrossing || kind == ClaimKind.Confluence || kind == ClaimKind.Junction || kind == ClaimKind.LaneCrossing ||
			kind == ClaimKind.RailPortal;

		/// The grounds held before the town ways are laid. The turnouts come from the corridors, as they make no claim.
		/// Without the lanes' crossings for the one asking on their behalf (CellPackBaker.Crossings), or each would find its
		/// own claim in its way
		public static MeetingGrounds From(WorldClaims claims, WorldCorridors corridors, bool laneCrossings = true)
		{
			MeetingGrounds grounds = new MeetingGrounds();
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
