using UnityEngine;

namespace Heliopause.GeometryNodes
{
	/// Each path type's look, the one place it comes from (docs/world-plan.md, "Paths and where they meet"; Majeric, 2026-11-04:
	/// join tiles "need to align with the style of the paths"): the colour of its surface and of its edges, a planted verge or, for a
	/// street, a kerb of the province's own stone ("Paved, stone kerb"). The world's strips, the join tiles' plates and arms, their
	/// verges and end caps all read it, so a street's T-junction looks like the street and a park path's like the path
	public static class PathStyle
	{
		/// A planted verge's colour, where a structure still carries its own planting (a bridge's planted edges, a lane bridge tile's
		/// verge ramps): a way's verge beside the ground is not drawn (DrawsEdge)
		public static readonly Color Verge = new Color(0.30f, 0.50f, 0.22f);

		/// A way's surface: a lane's rolled earth, a street's paving stone, an edge path's lighter paving, a park path's fine
		/// gravel, a terrace path's or footpath's coarser gravel, a woodland path's bare earth under leaf litter, a river walk's
		/// stone flags
		public static Color Surface(SocketKind kind) => kind switch
		{
			SocketKind.Street => new Color(0.80f, 0.78f, 0.73f),
			SocketKind.EdgePath => new Color(0.86f, 0.84f, 0.78f),
			SocketKind.ParkPath => new Color(0.79f, 0.73f, 0.60f),
			SocketKind.TownPath => new Color(0.76f, 0.70f, 0.58f),
			SocketKind.WoodlandPath => new Color(0.50f, 0.41f, 0.29f),
			SocketKind.RiverWalk => new Color(0.72f, 0.70f, 0.64f),
			_ => TileKit.LaneEarth,
		};

		/// Whether a type's edges are a stone kerb rather than a planted verge
		public static bool Kerbed(SocketKind kind) => kind == SocketKind.Street;

		/// Whether a type's edges are drawn: a street's kerb is, in the province's stone; a planted verge is not. It is the ground
		/// itself, which its own shader colours and dapples for the climate and cover there, at any distance and in any light, where a
		/// strip of a green of its own matched nothing round it (Majeric, 2026-11-11: "accents on paths and intersections should really
		/// match the surrounding texture and colouring"). The verge keeps its width (Socket.VergeWidth), which claims, setbacks and the
		/// plates' outlines read; only what is drawn changes. The one place this is decided: strips, plates, end caps and eases read it
		public static bool DrawsEdge(SocketKind kind) => Kerbed(kind);

		/// A type's edge colour in a province: its stone for a kerb, the planted verge otherwise
		public static Color Edge(SocketKind kind, string province) => Kerbed(kind) ? Kerb(Stone(province), Surface(kind)) : Verge;

		/// How much darker than its paving a kerb is at least (grey scale): a pale stone (Saltmere's limestone) was lost against the
		/// paving on the strips (Majeric, 2026-11-05: "do they align with the roads that match to them?")
		private const float KerbContrast = 0.22f;

		/// A province's stone as a kerb: as it is where it stands out from the paving, otherwise darkened till it does
		private static Color Kerb(Color stone, Color paving)
		{
			float lightness = stone.grayscale, most = paving.grayscale - KerbContrast;
			if (lightness <= most)
			{
				return stone;
			}
			Color kerb = stone * (most / lightness);
			kerb.a = 1;
			return kerb;
		}

		/// Each province's own stone, for its kerbs: Dryfield's pale sandstone, Saltmere's limestone, Thwaite's red sandstone,
		/// Carrowmoor's granite, Appleforth's honey stone, Wintermarch's slate; field stone where there's no province (the ring)
		public static Color Stone(string province) => province switch
		{
			"Dryfield" => new Color(0.82f, 0.74f, 0.58f),
			"Saltmere" => new Color(0.74f, 0.73f, 0.68f),
			"Thwaite" => new Color(0.62f, 0.44f, 0.36f),
			"Carrowmoor" => new Color(0.56f, 0.56f, 0.57f),
			"Appleforth" => new Color(0.78f, 0.66f, 0.46f),
			"Wintermarch" => new Color(0.42f, 0.44f, 0.48f),
			_ => new Color(0.66f, 0.60f, 0.50f),
		};

		/// Which way leads where several meet: a join tile's plate takes the leading type's look (street, lane, edge path, park
		/// path, footpath); the railway and a river never lead a way's plate
		public static int Rank(SocketKind kind) => kind switch
		{
			SocketKind.Street => 5,
			SocketKind.Lane => 4,
			SocketKind.EdgePath => 3,
			SocketKind.ParkPath => 2,
			SocketKind.TownPath => 1,
			SocketKind.WoodlandPath => 1,
			SocketKind.RiverWalk => 1,
			_ => 0,
		};
	}
}
