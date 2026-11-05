using System.Collections.Generic;
using UnityEngine;

namespace Heliopause.GeometryNodes
{
	/// The octagon a tile stands on, Size metres across its flats, in the tile's frame: y up, side 0 faces +z, and sides
	/// go clockwise from above, 45 degrees apart, so side 2 faces +x. Plain maths, shared by the nodes, the kit and the
	/// tests
	public readonly struct TileShape
	{
		public const int Sides = 8;
		private const float HalfTurn = 22.5f * Mathf.Deg2Rad;

		public readonly float Size;

		public TileShape(float size)
		{
			Size = size;
		}

		/// From the middle to the middle of a side
		public float Apothem => Size / 2;

		/// From the middle to a corner
		public float Radius => Apothem / Mathf.Cos(HalfTurn);

		/// Half the length of a side, the room a socket has
		public float HalfSide => Apothem * Mathf.Tan(HalfTurn);

		/// Which way a side faces
		public static Vector3 Facing(int side)
		{
			float angle = side * 45 * Mathf.Deg2Rad;
			return new Vector3(Mathf.Sin(angle), 0, Mathf.Cos(angle));
		}

		/// The middle of a side, where its socket sits
		public Vector3 SideMiddle(int side) => Facing(side) * Apothem;

		/// The corners, clockwise from above, the first between sides 7 and 0
		public Vector3[] Corners()
		{
			Vector3[] corners = new Vector3[Sides];
			for (int i = 0; i < Sides; i++)
			{
				float angle = (i - 0.5f) * 45 * Mathf.Deg2Rad;
				corners[i] = new Vector3(Mathf.Sin(angle), 0, Mathf.Cos(angle)) * Radius;
			}
			return corners;
		}

		/// Whether a point lies on the octagon, in plan
		public bool Contains(Vector3 point, float margin = 0.001f)
		{
			for (int side = 0; side < Sides; side++)
			{
				if (Vector3.Dot(new Vector3(point.x, 0, point.z), Facing(side)) > Apothem + margin)
				{
					return false;
				}
			}
			return true;
		}

		/// A point of a tile's frame turned by the tile's yaw (degrees, clockwise from above, as Euler y)
		public static Vector3 Turned(Vector3 point, float yaw)
		{
			float angle = yaw * Mathf.Deg2Rad, cos = Mathf.Cos(angle), sin = Mathf.Sin(angle);
			return new Vector3(point.x * cos + point.z * sin, point.y, -point.x * sin + point.z * cos);
		}
	}

	/// One tile of the kit: its octagon, the socket on each side it uses, what its ground has cut through it, the graph
	/// that draws it and the shared parts that graph mixes
	public sealed class TileDefinition
	{
		public readonly string Name;
		public readonly float Size;

		/// The socket on each of the eight sides, null where a side isn't used
		public readonly Socket[] Sockets;

		/// What runs through the ground along the tile's x axis (sides 2 and 6), or null
		public readonly Socket Channel;

		public readonly string[] Parts;

		public TileDefinition(string name, float size, Socket[] sockets, Socket channel, params string[] parts)
		{
			Name = name;
			Size = size;
			Sockets = sockets;
			Channel = channel;
			Parts = parts;
		}

		public TileShape Shape => new TileShape(Size);

		/// The sides used, as a bit each, for the Junction Plate node
		public int SideMask(SocketKind kind)
		{
			int mask = 0;
			for (int side = 0; side < TileShape.Sides; side++)
			{
				if (Sockets[side] != null && Sockets[side].Kind == kind)
				{
					mask |= 1 << side;
				}
			}
			return mask;
		}
	}

	/// The approved kit and the test yard that lays it all out (docs/world-plan.md, "Paths and where they meet"). Tile sizes are fixed at 20
	/// and 40 m to start. A bridge or a level crossing needs its channel and banks to pass through a side, so those two
	/// are 40 m only: a 20 m tile's side is 8.3 m
	public static class TileKit
	{
		public const string Ground = "Tile Ground", Strip = "Tile Strip", ChannelStrip = "Tile Channel Strip", Planter = "Tile Planter", Yard = "Tile Yard";

		/// How far the bridge's deck and the level crossing's panels run along the lane; the rest of the way to each socket
		/// is a strip. The panels reach over the track's floor, so the strip stands on level ground
		public const float BridgeDeck = 20, CrossingPanels = 8;

		public const float CornerRadius = 4;

		/// The material index a lane's own surface is given, wherever a graph draws one (a tile's plate or strip, a level crossing's
		/// panels): the world draws it in the paths' material (Layout.LayoutEdges.PathMaterial), as it lays its lanes
		public const int PathSlot = 6;

		/// The material index a junction's edges are given (its kerbs or planted verges): a town's tiles draw them in the paths'
		/// material, as their ways' strips do (Layout.LayoutEdges.TownSlots); a lane's in the default, as the ground beside it
		public const int EdgeSlot = 5;

		/// A lane's rolled earth, as Layout.LayoutEdges lays the lanes a tile meets
		public static readonly Color LaneEarth = new Color(0.62f, 0.55f, 0.42f);

		/// How long the planted ramp is from a bridge's raised deck edge down to a strip's verge (m), and how far the edge
		/// stands over the way
		public const float RampLength = 2, DeckEdge = 0.03f;

		public static readonly TileDefinition Junction20 = Junction("Tile T Junction 20", 20);
		public static readonly TileDefinition Junction40 = Junction("Tile T Junction 40", 40);
		public static readonly TileDefinition LaneBridge = Crossing("Tile Lane Bridge", Socket.River);
		public static readonly TileDefinition LevelCrossing = Crossing("Tile Level Crossing", Socket.Railway);

		public static readonly TileDefinition DeadEnd = DeadEndTile();

		/// Three ways meeting about equally (sides 0, 3 and 5), and four at right angles (sides 0, 2, 4 and 6)
		public static readonly TileDefinition Wye20 = Junction("Tile Y Junction 20", 20, 0, 3, 5);
		public static readonly TileDefinition Crossroads20 = Junction("Tile Crossroads 20", 20, 0, 2, 4, 6);
		public static readonly TileDefinition Crossroads40 = Junction("Tile Crossroads 40", 40, 0, 2, 4, 6);

		/// A lane down through a small stream (Majeric, 2026-11-04: fords for "Footpaths and lanes"): its strips ramp down the
		/// banks to a stone causeway across the bed, the water running over it. 20 m, not a bridge's 40: most streams cross a lane
		/// within 30 m of a junction, and a 40 m ford had room at only 7 of 36 (2026-11-05; tile sizes are fitted where a join
		/// doesn't fit the fixed ones, Majeric's default of 2026-11-04)
		public static readonly TileDefinition Ford = new TileDefinition("Tile Ford", 20, CrossingSockets(Socket.River), Socket.River, Ground, Strip, Planter);

		/// A ford's causeway runs Causeway either side of its middle (m), across a stream up to the lanes' ford width (5 m), its
		/// ramps from there out to FordRampTop, the lane level beyond; the water stands FordCover over the causeway. A ford's
		/// ramps are no steeper than 1 in 5, so it is at most FordDeepest deep at its banks, and deeper streams are bridged.
		/// Depths go in FordStep steps, so fords share their looks
		public const float Causeway = 3, FordRampTop = 9, FordCover = 0.15f, FordDeepest = 1.25f, FordStep = 0.25f;

		/// How far a ford's causeway lies under its tile's level, the level and the water's height given (m)
		public static float FordDepth(float level, float water) => Mathf.Max(2 * FordStep, Mathf.Round((level - water + FordCover) / FordStep) * FordStep);

		/// The planter on its own, and a world tile's graph: a tile without its ground, what stands on the world's own
		public const string WorldSuffix = " World";

		/// (the order is saved in the cell plans: add at the end)
		public static readonly TileDefinition[] All = { Junction20, Junction40, LaneBridge, LevelCrossing, DeadEnd, Wye20, Crossroads20, Crossroads40, Ford };

		/// Ways meeting on the sides given: a T's through way along sides 2 and 6 and its branch out of side 4, unless others are given.
		/// Lanes, until the arms a tile is laid with say otherwise (Socket.PackArms)
		private static TileDefinition Junction(string name, float size, params int[] sides)
		{
			Socket[] sockets = new Socket[TileShape.Sides];
			foreach (int side in sides.Length > 0 ? sides : new[] { 2, 4, 6 })
			{
				sockets[side] = Socket.Lane;
			}
			return new TileDefinition(name, size, sockets, null, Ground, "Tile Junction Plate", Planter);
		}

		/// The way that leads a tile's look, of the ways its arms meet (PathStyle.Rank): a lane where they aren't given
		public static SocketKind Leading(int arms)
		{
			SocketKind lead = SocketKind.Lane;
			int best = -1;
			for (int side = 0; side < TileShape.Sides && arms != 0; side++)
			{
				int kind = arms >> (side * 4) & 0xF;
				if (kind != 0 && PathStyle.Rank((SocketKind)(kind - 1)) > best)
				{
					best = PathStyle.Rank((SocketKind)(kind - 1));
					lead = (SocketKind)(kind - 1);
				}
			}
			return lead;
		}

		/// Whether a tile is a junction of ways (a T, a Y, a crossroads), whose plate takes its ways' looks
		public static bool IsJunction(TileDefinition tile) => tile == Junction20 || tile == Junction40 || tile == Wye20 || tile == Crossroads20 || tile == Crossroads40;

		/// Where a way stops: its one socket on side 4, and a tidy round head
		private static TileDefinition DeadEndTile()
		{
			Socket[] sockets = new Socket[TileShape.Sides];
			sockets[4] = Socket.Lane;
			return new TileDefinition("Tile Dead End", 20, sockets, null, Ground, "Tile Dead End Plate", Planter);
		}

		/// A lane along sides 0 and 4 over what runs along sides 2 and 6
		private static TileDefinition Crossing(string name, Socket crossed) =>
			new TileDefinition(name, 40, CrossingSockets(crossed), crossed, Ground, Strip, crossed == Socket.River ? "Lane Bridge" : "Rail Level Crossing", Planter);

		private static Socket[] CrossingSockets(Socket crossed)
		{
			Socket[] sockets = new Socket[TileShape.Sides];
			sockets[0] = sockets[4] = Socket.Lane;
			sockets[2] = sockets[6] = crossed;
			return sockets;
		}

		// The yard: one row west to east down the middle of a table, its lane joining every tile, the river and the
		// track running across the table. x east, z north, y up, the ground at 0

		public const float YardHalfX = 150, YardHalfZ = 60;

		public readonly struct Placed
		{
			public readonly TileDefinition Tile;
			public readonly Vector3 At;
			public readonly float Yaw;

			public Placed(TileDefinition tile, float x, float yaw, float z = 0)
			{
				Tile = tile;
				At = new Vector3(x, 0, z);
				Yaw = yaw;
			}

			/// Where a side's socket lands in the yard
			public Vector3 SocketAt(int side) => At + TileShape.Turned(Tile.Shape.SideMiddle(side), Yaw);

			/// Which way a side faces in the yard
			public Vector3 FacingOf(int side) => TileShape.Turned(TileShape.Facing(side), Yaw);
		}

		/// Turned a quarter turn, the crossings' lanes run east to west and what they cross runs north to south
		public static readonly Placed[] YardTiles =
		{
			new Placed(Junction20, -120, 0), new Placed(LaneBridge, -40, 90), new Placed(LevelCrossing, 40, 90), new Placed(Junction40, 110, 0), new Placed(DeadEnd, -120, 180, -40),
		};

		/// A stretch of the yard that joins sockets: the sockets it starts and ends at, either end may be the table's edge
		public readonly struct YardRun
		{
			public readonly Vector3 From, To;

			public YardRun(Vector3 from, Vector3 to)
			{
				From = from;
				To = to;
			}
		}

		private static Vector3 Edge(Vector3 socket, Vector3 towards) => new Vector3(Mathf.Abs(towards.x) > 0.5f ? Mathf.Sign(towards.x) * YardHalfX : socket.x, 0, Mathf.Abs(towards.z) > 0.5f ? Mathf.Sign(towards.z) * YardHalfZ : socket.z);

		/// The lanes between the tiles and out to the table's edge, so every lane socket is used. Sides as each tile's own
		public static List<YardRun> YardLanes()
		{
			Placed west = YardTiles[0], bridge = YardTiles[1], crossing = YardTiles[2], east = YardTiles[3], dead = YardTiles[4];
			return new List<YardRun>
			{
				new(Edge(west.SocketAt(6), Vector3.left), west.SocketAt(6)),
				new(dead.SocketAt(4), west.SocketAt(4)),
				new(west.SocketAt(2), bridge.SocketAt(4)),
				new(bridge.SocketAt(0), crossing.SocketAt(4)),
				new(crossing.SocketAt(0), east.SocketAt(6)),
				new(east.SocketAt(2), Edge(east.SocketAt(2), Vector3.right)),
				new(east.SocketAt(4), Edge(east.SocketAt(4), Vector3.back)),
			};
		}

		/// Out from a crossing's channel sockets to the table's edges, north and south
		public static List<YardRun> YardChannel(Placed tile)
		{
			Vector3 a = tile.SocketAt(2), b = tile.SocketAt(6);
			return new List<YardRun> { new(a, Edge(a, tile.FacingOf(2))), new(b, Edge(b, tile.FacingOf(6))) };
		}
	}
}
