using System.Collections.Generic;
using UnityEngine;

namespace Heliopause.GeometryNodes
{
	/// What a socket is: a way that is walked on, or a channel the ground is cut down for
	public enum SocketKind
	{
		Lane = 0,
		TownPath = 1,
		Railway = 2,
		River = 3,

		/// A town street, paved with a stone kerb, between a settlement's built cells
		Street = 4,

		/// A settlement's edge path, round its outline and where its green meets its building
		EdgePath = 5,

		/// A path through a park or a green wedge
		ParkPath = 6,

		/// A woodland path, down a managed wood's ride
		WoodlandPath = 7,

		/// A walk along a river's bank in a settlement
		RiverWalk = 8,
	}

	/// How the ground meets a socket: lapped against a way's verge, or falling down banks into a channel
	public enum GroundMeet
	{
		AtVerge,
		DownBanks,
	}

	/// One fixed cross-section where a join tile meets what arrives (docs/world-plan.md, "Paths and where they meet"). Tiles and strips both read
	/// their widths and heights from here, so a tile's end and a strip's end are the same shape by construction, which is
	/// the whole point: nothing is negotiated at a seam. Heights are metres over the tile's datum, the ground lying at 0
	public sealed class Socket
	{
		/// The way's surface over the ground, as Layout.LayoutEdges.GroundToTop lays a way
		private const float LaidOnGround = 0.04f;

		/// How far a verge stands over its way: flush, as the world's lanes are, so nothing catches the astronaut. The one setting for it
		public const float VergeRise = 0;

		/// How far a way's and a channel's solid sections reach below their tops, into what they stand on
		public const float SectionDepth = 0.3f;

		/// The hair left between two solids that would otherwise meet face to face (m): the manifold check welds by position, so faces
		/// that touch share edges four ways. Strips stop this short of a tile, a verge stands this far off its way
		public const float Gap = 0.002f;

		/// A level crossing's panels stand this far over the top of the ballast (Rail's level crossing graph)
		public const float PanelTop = 0.31f;

		// Lane: LaneSettings.LaneWidth, town path: StreetSettings.TerracePathWidth, both with LayoutEdges.VergeWidth
		// (SocketSettingsTests holds them together). The railway's floor takes the track's planted verges, the river's is
		// its water; both must fit a 40 m tile's side of 16.6 m with their banks
		public static readonly Socket Lane = new Socket("Lane", SocketKind.Lane, 4, 1, LaidOnGround, LaidOnGround, GroundMeet.AtVerge);
		public static readonly Socket TownPath = new Socket("Town Path", SocketKind.TownPath, 2.5f, 1, LaidOnGround, LaidOnGround, GroundMeet.AtVerge);
		public static readonly Socket Railway = new Socket("Railway", SocketKind.Railway, 8, 1, -0.4f, LaidOnGround - PanelTop, GroundMeet.DownBanks);
		public static readonly Socket River = new Socket("River", SocketKind.River, 10, 3, -2.2f, -1.2f, GroundMeet.DownBanks);

		// Town ways: StreetSettings.StreetWidth and EdgePathWidth, and WorldStreets.ParkPathWidth, each with LayoutEdges.VergeWidth;
		// a street's verge is its kerb (PathStyle)
		public static readonly Socket Street = new Socket("Street", SocketKind.Street, 6, 1, LaidOnGround, LaidOnGround, GroundMeet.AtVerge);
		public static readonly Socket EdgePath = new Socket("Edge Path", SocketKind.EdgePath, 4, 1, LaidOnGround, LaidOnGround, GroundMeet.AtVerge);
		public static readonly Socket ParkPath = new Socket("Park Path", SocketKind.ParkPath, 3, 1, LaidOnGround, LaidOnGround, GroundMeet.AtVerge);

		// A woodland path: 2 m of bare earth down a wood's 6 m ride, the ride's grass its verges (docs/world-plan.md, the path types)
		public static readonly Socket WoodlandPath = new Socket("Woodland Path", SocketKind.WoodlandPath, 2, 2, LaidOnGround, LaidOnGround, GroundMeet.AtVerge);

		// A river walk: WorldStreets.RiverWalkWidth, with no verge drawn (Majeric, 2026-11-11: "the river walk borders look aweful"). Plots and
		// claims keep their own setback (WorldStreets.SetBack, ClaimRules.TownVerge); only what is drawn changes
		public static readonly Socket RiverWalk = new Socket("River Walk", SocketKind.RiverWalk, 2.5f, 0, LaidOnGround, LaidOnGround, GroundMeet.AtVerge);

		public static Socket Of(int kind) => (SocketKind)kind switch
		{
			SocketKind.TownPath => TownPath,
			SocketKind.Railway => Railway,
			SocketKind.River => River,
			SocketKind.Street => Street,
			SocketKind.EdgePath => EdgePath,
			SocketKind.ParkPath => ParkPath,
			SocketKind.WoodlandPath => WoodlandPath,
			SocketKind.RiverWalk => RiverWalk,
			_ => Lane,
		};

		/// A join tile's arms, packed four bits a side (the kind plus one; nought for the tile's own socket), so a tile can meet ways
		/// of several types: each arm takes its own way's width
		public static int PackArms(SocketKind?[] sides)
		{
			int arms = 0;
			for (int side = 0; side < sides.Length && side < 8; side++)
			{
				if (sides[side].HasValue)
				{
					arms |= ((int)sides[side].Value + 1) << (side * 4);
				}
			}
			return arms;
		}

		/// The socket on a side of a tile whose arms are packed, or the tile's own where the side isn't given
		public static Socket OfArm(int arms, int side, Socket own)
		{
			int kind = arms >> (side * 4) & 0xF;
			return kind == 0 ? own : Of(kind - 1);
		}

		public readonly string Name;
		public readonly SocketKind Kind;

		/// The way's width, or a channel's flat floor (m)
		public readonly float WayWidth;

		/// Each verge's width, or each bank's in plan (m)
		public readonly float VergeWidth;

		/// The top of the way, or of a channel's floor (m over the ground)
		public readonly float Surface;

		/// The line running through it: a way's own surface, the top of the ballast, the water's level
		public readonly float Line;

		public readonly GroundMeet Meet;

		private Socket(string name, SocketKind kind, float wayWidth, float vergeWidth, float surface, float line, GroundMeet meet)
		{
			Name = name;
			Kind = kind;
			WayWidth = wayWidth;
			VergeWidth = vergeWidth;
			Surface = surface;
			Line = line;
			Meet = meet;
		}

		public bool IsChannel => Meet == GroundMeet.DownBanks;

		/// Whether its verges are drawn: a street's kerb is; a planted verge is the ground's own (PathStyle.DrawsEdge)
		public bool VergeDrawn => !IsChannel && VergeWidth > 0 && PathStyle.DrawsEdge(Kind);

		/// Everything across, verges or banks and all (m)
		public float Width => WayWidth + 2 * VergeWidth;

		public float HalfWay => WayWidth / 2;

		public float HalfWidth => Width / 2;

		/// The top of a verge at the way's edge (m over the ground)
		public float VergeTop => Surface + VergeRise;

		/// The way's section as closed convex loops (x across, y up), turning as Curve to Mesh wants it, so each sweeps to a closed solid
		/// with flat end caps. A way is one rectangle. A channel is the ground itself, falling from the ground's level down its banks to
		/// the floor: that outline is concave (a cap fanned across it would stand in the channel), so it is three solids, the two banks
		/// and the floor slab between them, a Gap apart
		public Vector2[][] WaySections()
		{
			float low = Surface - SectionDepth;
			if (IsChannel)
			{
				return new[]
				{
					new[] { new Vector2(-HalfWidth, low), new Vector2(-HalfWay - Gap, low), new Vector2(-HalfWay - Gap, Surface), new Vector2(-HalfWidth, 0) },
					Rectangle(-HalfWay + Gap, HalfWay - Gap, low, Surface),
					new[] { new Vector2(HalfWay + Gap, low), new Vector2(HalfWidth, low), new Vector2(HalfWidth, 0), new Vector2(HalfWay + Gap, Surface) },
				};
			}
			return new[] { Rectangle(-HalfWay, HalfWay, low, Surface) };
		}

		/// Each verge's section, closed loops; a channel has none. A verge eases from the way's edge (a Gap off it) down to the
		/// ground, so the two meet without a step
		public Vector2[][] VergeSections()
		{
			if (!VergeDrawn)
			{
				return new Vector2[0][];
			}
			float low = Surface - SectionDepth;
			return new[]
			{
				new[] { new Vector2(-HalfWidth, low), new Vector2(-HalfWay - Gap, low), new Vector2(-HalfWay - Gap, VergeTop), new Vector2(-HalfWidth, 0) },
				new[] { new Vector2(HalfWay + Gap, low), new Vector2(HalfWidth, low), new Vector2(HalfWidth, 0), new Vector2(HalfWay + Gap, VergeTop) },
			};
		}

		/// The top of the section from side to side: what a seam must match, tile to strip, to the millimetre
		public List<Vector2> TopLine()
		{
			if (IsChannel)
			{
				return new List<Vector2> { new(-HalfWidth, 0), new(-HalfWay, Surface), new(HalfWay, Surface), new(HalfWidth, 0) };
			}
			if (!VergeDrawn)
			{
				return new List<Vector2> { new(-HalfWay, 0), new(-HalfWay, Surface), new(HalfWay, Surface), new(HalfWay, 0) };
			}
			return new List<Vector2>
			{
				new(-HalfWidth, 0), new(-HalfWay, VergeTop), new(-HalfWay, Surface), new(HalfWay, Surface), new(HalfWay, VergeTop), new(HalfWidth, 0),
			};
		}

		private static Vector2[] Rectangle(float x0, float x1, float y0, float y1) => new[] { new Vector2(x0, y0), new Vector2(x1, y0), new Vector2(x1, y1), new Vector2(x0, y1) };
	}
}
