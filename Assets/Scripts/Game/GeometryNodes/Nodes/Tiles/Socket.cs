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
	}

	/// How the ground meets a socket: lapped against a way's verge, or falling down banks into a channel
	public enum GroundMeet
	{
		AtVerge,
		DownBanks,
	}

	/// One fixed cross-section where a join tile meets what arrives (docs/world-tiles.md). Tiles and strips both read
	/// their widths and heights from here, so a tile's end and a strip's end are the same shape by construction, which is
	/// the whole point: nothing is negotiated at a seam. Heights are metres over the tile's datum, the ground lying at 0
	public sealed class Socket
	{
		/// The way's surface over the ground, as Layout.LayoutEdges.GroundToTop lays a way
		private const float LaidOnGround = 0.04f;

		/// A planted edge stands this far over the way, as Rail's lane bridge carries its verges
		private const float PlantedEdge = 0.03f;

		/// How far a way's and a channel's solid sections reach below their tops, into what they stand on
		private const float SectionDepth = 0.3f;

		/// A level crossing's panels stand this far over the top of the ballast (Rail's level crossing graph)
		public const float PanelTop = 0.31f;

		// Lane: LaneSettings.LaneWidth, town path: StreetSettings.TerracePathWidth, both with LayoutEdges.VergeWidth
		// (SocketSettingsTests holds them together). The railway's floor takes the track's planted verges, the river's is
		// its water; both must fit a 40 m tile's side of 16.6 m with their banks
		public static readonly Socket Lane = new Socket("Lane", SocketKind.Lane, 4, 1, LaidOnGround, LaidOnGround, GroundMeet.AtVerge);
		public static readonly Socket TownPath = new Socket("Town Path", SocketKind.TownPath, 2.5f, 1, LaidOnGround, LaidOnGround, GroundMeet.AtVerge);
		public static readonly Socket Railway = new Socket("Railway", SocketKind.Railway, 8, 1, -0.4f, LaidOnGround - PanelTop, GroundMeet.DownBanks);
		public static readonly Socket River = new Socket("River", SocketKind.River, 10, 3, -2.2f, -1.2f, GroundMeet.DownBanks);

		public static Socket Of(int kind) => (SocketKind)kind switch
		{
			SocketKind.TownPath => TownPath,
			SocketKind.Railway => Railway,
			SocketKind.River => River,
			_ => Lane,
		};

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

		/// Everything across, verges or banks and all (m)
		public float Width => WayWidth + 2 * VergeWidth;

		public float HalfWay => WayWidth / 2;

		public float HalfWidth => Width / 2;

		/// The top of a verge (m over the ground)
		public float VergeTop => Surface + PlantedEdge;

		/// The way's section, a closed loop (x across, y up), turning as Curve to Mesh wants it: for a channel the ground
		/// itself, falling from the ground's level down its banks to the floor
		public Vector2[] WaySection()
		{
			if (IsChannel)
			{
				float low = Surface - SectionDepth;
				return new[]
				{
					new Vector2(-HalfWidth, low), new Vector2(HalfWidth, low), new Vector2(HalfWidth, 0), new Vector2(HalfWay, Surface), new Vector2(-HalfWay, Surface), new Vector2(-HalfWidth, 0),
				};
			}
			return Rectangle(-HalfWay, HalfWay, Surface - SectionDepth, Surface);
		}

		/// Each verge's section, closed loops; a channel has none
		public Vector2[][] VergeSections() => IsChannel
			? new Vector2[0][]
			: new[]
			{
				Rectangle(-HalfWidth, -HalfWay, Surface - SectionDepth, VergeTop),
				Rectangle(HalfWay, HalfWidth, Surface - SectionDepth, VergeTop),
			};

		/// The top of the section from side to side: what a seam must match, tile to strip, to the millimetre
		public List<Vector2> TopLine()
		{
			if (IsChannel)
			{
				return new List<Vector2> { new(-HalfWidth, 0), new(-HalfWay, Surface), new(HalfWay, Surface), new(HalfWidth, 0) };
			}
			return new List<Vector2>
			{
				new(-HalfWidth, VergeTop), new(-HalfWay, VergeTop), new(-HalfWay, Surface), new(HalfWay, Surface), new(HalfWay, VergeTop), new(HalfWidth, VergeTop),
			};
		}

		private static Vector2[] Rectangle(float x0, float x1, float y0, float y1) => new[] { new Vector2(x0, y0), new Vector2(x1, y0), new Vector2(x1, y1), new Vector2(x0, y1) };
	}
}
