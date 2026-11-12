using GeometryNodes;
using UnityEngine;

namespace Heliopause.GeometryNodes
{
	/// The viaduct's own parts (docs/intersections-kit.md, piece 13): the railway's viaduct is a stone arcade where it is low and its spans
	/// short, stone piers carrying the deck where it is tall or a span long (Majeric, 2026-11-11: "Favour viaducts over banks"). One set
	/// of parts, each copied, stretched and turned by the builder (LayoutEdges.Piers), all in the province's stone:
	/// a pier a metre tall, stretched down to the ground; an arch bay, the arch and its spandrels between two piers' faces, stretched along
	/// to the bay and up to the room under the deck (a semicircle where there is room, flattening to an ellipse rising a quarter of its
	/// span); in a town a shop set into a bay (Majeric chose shops in the arches): a glazed head filling the arch and a glazed front
	/// below it, white frames, blue glass at alpha 0 so the structure shader lights it at night; and a straddle (two legs and a lintel)
	/// for a pier that would otherwise stand in a way running along under the line.
	/// The frame: x across the line, y up, z along it; the origin at the deck's underside over the part's middle. Built of closed
	/// prisms only, parts meeting face to face Apart from each other, as the rail kit's are.
	public static class ViaductKit
	{
		public enum Part
		{
			/// A stone pier a metre tall hanging from the origin, its foot a little wider than its head
			Pier,

			/// An arch and its spandrels between two piers' faces, UnitClear long and UnitHeight deep
			ArchBay,

			/// A shop's glazed head filling an arch bay's opening (placed with the bay's own scale)
			ShopHead,

			/// A shop's glazed front from the springing down to the ground, ShopUnitHeight tall (scaled to the room)
			Shopfront,

			/// One leg of a straddle, a metre tall hanging from the origin
			Leg,

			/// A straddle's lintel under the deck, a metre long across (scaled to the legs' spread)
			Lintel,
		}

		/// The deck's width the piers and arches carry (m): the deck is 6 m, its parapets on it
		public const float Width = 5.6f;

		/// A pier's head across the line, its foot, and its thickness along the line (m)
		public const float PierFoot = 6.0f, PierThick = 1.8f;

		/// An arch bay at scale 1: its clear span (a 10 m pitch less a pier) and its depth from the deck's underside to the springing (m)
		public const float UnitClear = 8.2f, UnitHeight = 5.0f;

		/// The arch's stone ring on the faces, and the spandrel's least height over the ring's crown (m, at scale 1)
		public const float Ring = 0.6f, OverCrown = 0.3f;

		/// The longest an arch spans (m, as the bridge kit's), the most a deck spans between stone piers, and the flattest an arch may be
		/// (rise over span)
		public const float LongestArch = 14, LongestDeck = 30, Flattest = 0.25f;

		/// How far a shop's glazing stands back from the arch's faces, and the front's height at scale 1 (m)
		public const float ShopSetBack = 0.5f, ShopUnitHeight = 3f;

		/// A straddle's leg across and along, and its lintel's depth (m)
		public const float LegWidth = 1.2f, LintelDepth = 0.7f;

		/// Pieces that meet face to face stand this far apart, so each is a closed shell of its own
		private const float Apart = 0.001f;

		private const int Steps = 12;

		public static readonly Color Frame = new(0.95f, 0.95f, 0.93f), Glass = new(0.42f, 0.62f, 0.80f, 0f);

		public static Geometry Build(Part part, Color stone, bool colliders)
		{
			RuinWriter w = new RuinWriter(colliders) { Material = RuinWriter.Plain };
			switch (part)
			{
				case Part.Pier:
					Tapered(w, Width / 2, PierFoot / 2, PierThick / 2, stone);
					w.Collide("Pier", new Vector3(-PierFoot / 2, -1, -PierThick / 2), new Vector3(PierFoot / 2, 0, PierThick / 2));
					break;
				case Part.ArchBay:
					ArchBay(w, stone);
					break;
				case Part.ShopHead:
					foreach (float side in new[] { 1f, -1f })
					{
						ShopHead(w, side * (Width / 2 - ShopSetBack));
					}
					break;
				case Part.Shopfront:
					foreach (float side in new[] { 1f, -1f })
					{
						Shopfront(w, side * (Width / 2 - ShopSetBack));
					}
					break;
				case Part.Leg:
					Tapered(w, LegWidth / 2, LegWidth / 2 + 0.15f, PierThick / 2, stone);
					w.Collide("Leg", new Vector3(-LegWidth / 2, -1, -PierThick / 2), new Vector3(LegWidth / 2, 0, PierThick / 2));
					break;
				default:
					w.Block(new Vector3(-0.5f, -LintelDepth, -PierThick / 2), new Vector3(0.5f, 0, PierThick / 2), stone, stone);
					w.Collide("Lintel", new Vector3(-0.5f, -LintelDepth, -PierThick / 2), new Vector3(0.5f, 0, PierThick / 2));
					break;
			}
			return w.Geometry();
		}

		/// The arch's opening at scale 1: its intrados (semicircular), springing at -UnitHeight
		private static Vector2 Intrados(int i)
		{
			float t = Mathf.PI * i / Steps, r = UnitClear / 2;
			return new Vector2(-r * Mathf.Cos(t), -UnitHeight + r * Mathf.Sin(t));
		}

		/// The ring's back: a larger semicircle about the same centre, cut by the piers' faces, so the ring dies into the pier at the haunch
		/// as neighbouring arches' rings meet over a pier (x along, y up)
		private static Vector2 Extrados(int i)
		{
			float r = UnitClear / 2, outer = r + Ring, from = Mathf.Acos(r / outer);
			float t = from + (Mathf.PI - 2 * from) * i / Steps;
			return new Vector2(-outer * Mathf.Cos(t), -UnitHeight + outer * Mathf.Sin(t));
		}

		/// A block a metre tall hanging from the origin, half a head and half a foot across, half thick along: one closed prism
		private static void Tapered(RuinWriter w, float head, float foot, float half, Color stone)
		{
			Vector3[] c =
			{
				new(-foot, -1, -half), new(foot, -1, -half), new(foot, -1, half), new(-foot, -1, half),
				new(-head, 0, -half), new(head, 0, -half), new(head, 0, half), new(-head, 0, half),
			};
			Color side = RuinWriter.Shade(stone, 0.94f);
			w.Polygon(new[] { c[0], c[1], c[2], c[3] }, Vector3.down, stone);
			w.Polygon(new[] { c[4], c[5], c[6], c[7] }, Vector3.up, stone);
			w.Polygon(new[] { c[0], c[1], c[5], c[4] }, Vector3.back, stone);
			w.Polygon(new[] { c[3], c[2], c[6], c[7] }, Vector3.forward, stone);
			w.Polygon(new[] { c[0], c[3], c[7], c[4] }, new Vector3(-1, (foot - head), 0).normalized, side);
			w.Polygon(new[] { c[1], c[2], c[6], c[5] }, new Vector3(1, (foot - head), 0).normalized, side);
		}

		/// The arch bay: a closed prism across the deck's width whose face is the spandrel between the arch and the deck's underside, its
		/// ring a shade apart from the spandrel walls (as BridgeKit's stone arch draws them), its soffit in shadow
		private static void ArchBay(RuinWriter w, Color stone)
		{
			float half = Width / 2;
			Color spandrel = RuinWriter.Shade(stone, 0.95f), soffit = RuinWriter.Shade(stone, 0.82f);
			for (int i = 0; i < Steps; i++)
			{
				Vector2 in0 = Intrados(i), in1 = Intrados(i + 1), out0 = Extrados(i), out1 = Extrados(i + 1);
				Vector2 top0 = new Vector2(out0.x, 0), top1 = new Vector2(out1.x, 0);
				Vector2 mid = (in0 + in1) / 2 - new Vector2(0, -UnitHeight);
				Vector3 inward = new Vector3(0, -mid.y, -mid.x).normalized;
				w.Polygon(new[] { At(-half, in0), At(half, in0), At(half, in1), At(-half, in1) }, inward, soffit);
				w.Polygon(new[] { At(-half, top0), At(half, top0), At(half, top1), At(-half, top1) }, Vector3.up, stone);
				foreach (float side in new[] { 1f, -1f })
				{
					float x = side * half;
					Vector3 facing = Vector3.right * side;
					w.Polygon(new[] { At(x, in0), At(x, out0), At(x, out1), At(x, in1) }, facing, stone);
					w.Polygon(new[] { At(x, out0), At(x, top0), At(x, top1), At(x, out1) }, facing, spandrel);
				}
			}
			// Its ends against the piers' faces, in two, below the ring's back and above it
			foreach (int i in new[] { 0, Steps })
			{
				Vector2 springing = Intrados(i), back = Extrados(i), top = new Vector2(back.x, 0);
				Vector3 facing = i == 0 ? Vector3.back : Vector3.forward;
				w.Polygon(new[] { At(-half, springing), At(half, springing), At(half, back), At(-half, back) }, facing, stone);
				w.Polygon(new[] { At(-half, back), At(half, back), At(half, top), At(-half, top) }, facing, spandrel);
			}
		}

		/// A point of a section at x across: the section's x is along the line (z), its y up
		private static Vector3 At(float x, Vector2 section) => new Vector3(x, section.y, section.x);

		/// One glazed head at x across: a white frame along the arch's underside and blue glass filling the rest, each a closed slab
		private static void ShopHead(RuinWriter w, float x)
		{
			const float FrameWide = 0.15f, FrameThick = 0.12f, GlassThick = 0.04f;
			float r = UnitClear / 2;
			// (the frame one closed band along the arch, Apart under the soffit: its faces, its rims inside and out, its two ends)
			float near = x - FrameThick / 2, far = x + FrameThick / 2;
			for (int i = 0; i < Steps; i++)
			{
				Vector2 a0 = Ray(i, r - Apart), a1 = Ray(i + 1, r - Apart), b0 = Ray(i, r - FrameWide), b1 = Ray(i + 1, r - FrameWide);
				w.Polygon(new[] { At(near, b0), At(near, a0), At(near, a1), At(near, b1) }, Vector3.left, Frame);
				w.Polygon(new[] { At(far, b0), At(far, a0), At(far, a1), At(far, b1) }, Vector3.right, Frame);
				Vector2 mid = (a0 + a1) / 2 - new Vector2(0, -UnitHeight);
				Vector3 outward = new Vector3(0, mid.y, mid.x).normalized;
				w.Polygon(new[] { At(near, a0), At(far, a0), At(far, a1), At(near, a1) }, outward, Frame);
				w.Polygon(new[] { At(near, b0), At(far, b0), At(far, b1), At(near, b1) }, -outward, Frame);
			}
			foreach (int i in new[] { 0, Steps })
			{
				Vector2 a = Ray(i, r - Apart), c = Ray(i, r - FrameWide);
				w.Polygon(new[] { At(near, a), At(far, a), At(far, c), At(near, c) }, Vector3.down, Frame);
			}
			Vector2[] glass = new Vector2[Steps + 1];
			for (int i = 0; i <= Steps; i++)
			{
				glass[i] = Ray(i, r - FrameWide - Apart);
			}
			Slab(w, x, GlassThick, glass, Glass);
		}

		/// A point on the arch's semicircle at radius from its centre (the springing line's middle), step i of Steps from the left
		private static Vector2 Ray(int i, float radius)
		{
			float t = Mathf.PI * i / Steps;
			return new Vector2(-radius * Mathf.Cos(t), -UnitHeight + radius * Mathf.Sin(t));
		}

		/// A convex outline (along, up) made a closed slab thick across, centred on x
		private static void Slab(RuinWriter w, float x, float thick, Vector2[] outline, Color colour)
		{
			int n = outline.Length;
			Vector3[] near = new Vector3[n], far = new Vector3[n];
			for (int i = 0; i < n; i++)
			{
				near[i] = At(x - thick / 2, outline[i]);
				far[i] = At(x + thick / 2, outline[i]);
			}
			w.Polygon(near, Vector3.left, colour);
			w.Polygon(far, Vector3.right, colour);
			Vector2 centre = Vector2.zero;
			foreach (Vector2 p in outline)
			{
				centre += p / n;
			}
			for (int i = 0; i < n; i++)
			{
				int j = (i + 1) % n;
				Vector2 edge = outline[j] - outline[i], normal = new Vector2(edge.y, -edge.x);
				if (Vector2.Dot(normal, (outline[i] + outline[j]) / 2 - centre) < 0)
				{
					normal = -normal;
				}
				w.Polygon(new[] { near[i], near[j], far[j], far[i] }, new Vector3(0, normal.y, normal.x).normalized, colour);
			}
		}

		/// One glazed front at x across, from the springing (y = 0) down ShopUnitHeight: a white head and plinth, posts at the piers, two
		/// mullions, and a door in the middle bay under a white door head; blue glass between, each piece its own closed block
		private static void Shopfront(RuinWriter w, float x)
		{
			const float Thick = 0.14f, GlassThick = 0.04f, Post = 0.2f, Mullion = 0.12f, Head = 0.18f, Plinth = 0.4f, DoorHead = -0.75f, Bar = 0.12f;
			float end = UnitClear / 2 - Apart, bottom = -ShopUnitHeight, m = UnitClear / 6;
			void Piece(float z0, float z1, float y0, float y1, float thick, Color colour) =>
				w.Block(new Vector3(x - thick / 2, y0, z0), new Vector3(x + thick / 2, y1, z1), colour, colour);

			// (its head Apart under the springing, where the shop's arched head stands on it)
			Piece(-end, end, -Head, -Apart, Thick, Frame);
			Piece(-end, end, bottom, bottom + Plinth, Thick, Frame);
			float lowGlass = bottom + Plinth + Apart, highGlass = -Head - Apart;
			Piece(-end, -end + Post, bottom + Plinth + Apart, -Head - Apart, Thick, Frame);
			Piece(end - Post, end, bottom + Plinth + Apart, -Head - Apart, Thick, Frame);
			foreach (float z in new[] { -m, m })
			{
				Piece(z - Mullion / 2, z + Mullion / 2, lowGlass, highGlass, Thick, Frame);
			}
			Piece(-m + Mullion / 2 + Apart, m - Mullion / 2 - Apart, DoorHead - Bar / 2, DoorHead + Bar / 2, Thick, Frame);
			Piece(-end + Post + Apart, -m - Mullion / 2 - Apart, lowGlass, highGlass, GlassThick, Glass);
			Piece(m + Mullion / 2 + Apart, end - Post - Apart, lowGlass, highGlass, GlassThick, Glass);
			Piece(-m + Mullion / 2 + Apart, m - Mullion / 2 - Apart, lowGlass, DoorHead - Bar / 2 - Apart, GlassThick, Glass);
			Piece(-m + Mullion / 2 + Apart, m - Mullion / 2 - Apart, DoorHead + Bar / 2 + Apart, highGlass, GlassThick, Glass);
			w.Collide("Shopfront", new Vector3(x - Thick / 2, bottom, -end), new Vector3(x + Thick / 2, 0, end));
		}

		/// The most an arch bay may be squashed up and down (its scale's y) for the room under the deck between two piers: the springing
		/// kept a little over the ground, never higher than a semicircle; 0 when the arch would be flatter than Flattest or its span too
		/// long or short for an arch (a deck span then)
		public static float ArchScale(float clear, float room)
		{
			float along = clear / UnitClear;
			if (clear > LongestArch || clear < 3)
			{
				return 0;
			}
			float up = Mathf.Min(along, (room - 0.3f) / UnitHeight);
			return up * (UnitClear / 2) / clear >= Flattest ? up : 0;
		}

		/// The clear height under an arch bay of a clear span, squashed by up, whose springing stands spring over the ground, at
		/// distance out from its middle (m)
		public static float ClearAt(float clear, float up, float spring, float out_)
		{
			float half = clear / 2;
			if (out_ >= half)
			{
				return 0;
			}
			float rise = UnitClear / 2 * up;
			return spring + rise * Mathf.Sqrt(1 - out_ * out_ / (half * half));
		}
	}

	/// A part of the viaduct kit (ViaductKit) in the province's stone
	[GeoNode("World/Rail Viaduct")]
	public class RailViaductNode : GeoNode
	{
		public override void Define()
		{
			Setting("Part", "Pier", System.Enum.GetNames(typeof(ViaductKit.Part)));
			InColor("Stone", new Color(0.66f, 0.60f, 0.50f));
			InBool("Colliders", true);
			OutGeometry("Mesh");
		}

		public override void Run(NodeContext ctx)
		{
			ViaductKit.Part part = (ViaductKit.Part)System.Enum.Parse(typeof(ViaductKit.Part), ctx.Setting("Part"));
			ctx.Set("Mesh", ViaductKit.Build(part, ctx.Color("Stone"), ctx.Bool("Colliders")));
		}
	}
}
