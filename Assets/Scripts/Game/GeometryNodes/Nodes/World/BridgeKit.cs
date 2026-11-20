using System.Collections.Generic;
using GeometryNodes;
using UnityEngine;

namespace Heliopause.GeometryNodes
{
	/// The bridge kit (docs/world-plan.md, "Paths and where they meet": Majeric, 2026-11-05, "I think we need bridge models", then "All 3
	/// based on usage and size"): one set of parts, mixed, scaled and turned, for every crossing of water. Stone abutments with wing walls
	/// in the province's stone; a deck in the joining way's look (its surface, and its kerb or verge, on the paths' material slots); and
	/// over the water one of three: stone arches with stone spandrels and planted parapets (A: a creek in a park, a lane over a stream),
	/// a slim white girder on round piers (B: long plain spans, and the railway's), or a white tied arch over the deck (C: a town's landmark
	/// crossing). Proportioned as real bridges are: a segmental arch rises a quarter of its span at most, one to 14 m and more on piers
	/// beyond; a girder runs span/20 deep with piers at most 30 m apart; a tied arch rises a fifth of its span; a parapet stands 1.1 m.
	/// The frame: x across, y up, z along the way, the bridge's middle at the origin, its ends at z = -Span/2 and +Span/2
	public static class BridgeKit
	{
		public enum Style
		{
			StoneArch,
			Girder,
			TiedArch,
		}

		public enum Part
		{
			/// The whole bridge in its style
			Bridge,

			/// A white girder's span on its own, edge beams for parapets (the railway's)
			GirderSpan,

			/// A pair of round white piers under a cap, Bed deep
			Pier,

			/// A stone abutment and its wing walls, at the frame's origin facing +z
			Abutment,
		}

		/// Material slots: plain (white render, stone), planting, a way's edge and a way's surface (TileKit.EdgeSlot and PathSlot), so the
		/// deck takes the paths' material as the ways' strips do
		private const int Plain = 0, Planting = 1, EdgeSlot = 5, SurfaceSlot = 6;

		public static readonly Color White = new(0.95f, 0.95f, 0.93f), Soffit = new(0.80f, 0.80f, 0.77f), Shrub = new(0.20f, 0.40f, 0.16f), Bed = new(0.32f, 0.50f, 0.22f),
			Glass = new(0.66f, 0.80f, 0.86f);

		/// An abutment's length along the way, a pier's thickness, the most one arch spans, the most a girder spans between piers (m)
		public const float AbutmentLength = 2, PierThickness = 1.4f, LongestArch = 14, LongestGirder = 30;

		/// A parapet's height over the deck, and how far a deck's surface stands over its slab (m)
		public const float ParapetHeight = 1.1f, SurfaceLift = 0.04f;

		/// A stone arch bridge's deck slab (m): its spandrel walls stop under it, so the two never share the bridge's side face
		private const float ArchSlab = 0.35f;

		/// The most a tied arch's straight may turn from the way at its ends (degrees): a crossing curving more takes a girder
		public const float TiedArchTurn = 8;

		public struct Spec
		{
			public Style style;
			public Part part;

			/// From one end to the other along the way (m), and the deck's top at each end (m, in the frame)
			public float span, startY, endY;

			/// The way's width and its verges or kerbs (m)
			public float width, verge;

			/// How far under the deck's middle the water and the bed lie (m)
			public float water, bed;

			public Color surface, edge, stone;
			public bool colliders;

			/// The way's centreline from end to end in the frame (the curve's points), which the bridge follows on plan; null: straight along z
			public Vector3[] path;

			/// The most a girder spans before it takes a pair of piers between (m; LongestGirder): the railway sets it to its whole span
			/// and stands its own piers where the claims allow
			public float longest;

			/// Where the river's channel lies along the deck (z, m; LayoutEdges reads it from the river's claim), which piers keep
			/// off; from no less than to: not known
			public float channelFrom, channelTo;
		}

		/// How far a pier keeps from the channel (m, as a viaduct's: RailPierSpots.Clearance)
		public const float ChannelClearance = 1;

		public static Geometry Build(Spec s)
		{
			// (Majeric, 2026-11-05: "Bridge should be able to follow a path and curve": built straight, then laid along the way)
			if (s.part == Part.GirderSpan)
			{
				s.style = Style.Girder;
			}
			Bend bend = s.part == Part.Bridge || s.part == Part.GirderSpan ? Bend.Along(s.path, s.span) : null;
			float clear = s.span - 2 * AbutmentLength;
			if (bend != null && s.part == Part.Bridge && s.style == Style.TiedArch && bend.Turn(-clear / 2, clear / 2) > TiedArchTurn)
			{
				s.style = Style.Girder;
			}
			// (stone arches whose arch over the channel would span more than one arch can: a girder, its piers off the water too)
			if (s.part == Part.Bridge && s.style == Style.StoneArch && Widest(s, Piers(s, LongestArch)) > LongestArch + PierThickness)
			{
				s.style = Style.Girder;
			}
			RuinWriter w = new RuinWriter(s.colliders);
			switch (s.part)
			{
				case Part.GirderSpan:
					GirderDeck(w, s, false);
					break;
				case Part.Pier:
					RoundPiers(w, 0, s.width / 2, -s.bed, -Mathf.Max(0.5f, s.span / 20), s.stone);
					break;
				case Part.Abutment:
					Abutment(w, s, 0, 1, 0);
					break;
				default:
					Whole(w, s);
					break;
			}
			Geometry g = w.Geometry();
			bend?.Lay(g, s.part == Part.Bridge ? Straights(s) : null);
			return g;
		}

		/// Where a bridge runs straight between, end to end: A each arch between its piers, C its arch over the middle (each on the
		/// chord of the way's curve there, as real bridges on a curve are); null: B, which follows the curve throughout
		private static float[] Straights(Spec s)
		{
			if (s.style == Style.Girder)
			{
				return null;
			}
			float half = s.span / 2, clear = s.span - 2 * AbutmentLength;
			List<float> at = new List<float> { -half, -clear / 2 };
			if (s.style == Style.StoneArch)
			{
				at.AddRange(Piers(s, LongestArch));
			}
			at.Add(clear / 2);
			at.Add(half);
			return at.ToArray();
		}

		/// Where a bridge's piers stand along it (z, centres) between its abutments' faces, at most longest apart: where the river's
		/// channel is known, one span over it with the piers a clearance off it (as the claims keep a viaduct's: RailPierSpots), the
		/// rest shared out evenly either side, a side too short for a span of its own joining the one over the water; else evenly
		private static List<float> Piers(Spec s, float longest)
		{
			float low = -(s.span - 2 * AbutmentLength) / 2, high = -low;
			List<float> at = new List<float>();
			if (s.channelTo <= s.channelFrom)
			{
				Even(at, low, high, longest);
				return at;
			}
			float keep = PierThickness / 2 + ChannelClearance;
			float from = s.channelFrom - keep, to = s.channelTo + keep;
			if (from - low >= ShortestSpan)
			{
				Even(at, low, from, longest);
				at.Add(from);
			}
			if (high - to >= ShortestSpan)
			{
				at.Add(to);
				Even(at, to, high, longest);
			}
			return at;
		}

		/// A span between piers too short to stand on its own (m): it joins its neighbour
		private const float ShortestSpan = 3;

		/// The points between low and high splitting it into the fewest equal spans at most longest each
		private static void Even(List<float> at, float low, float high, float longest)
		{
			int n = Mathf.Max(1, Mathf.CeilToInt((high - low) / Mathf.Max(1, longest) - 1e-4f));
			for (int k = 1; k < n; k++)
			{
				at.Add(Mathf.Lerp(low, high, k / (float)n));
			}
		}

		/// The widest span between neighbouring piers, or a pier and an abutment's face (m, centre to face)
		private static float Widest(Spec s, List<float> piers)
		{
			float low = -(s.span - 2 * AbutmentLength) / 2, last = low, widest = 0;
			foreach (float z in piers)
			{
				widest = Mathf.Max(widest, z - last);
				last = z;
			}
			return Mathf.Max(widest, -low - last);
		}

		private static void Whole(RuinWriter w, Spec s)
		{
			float half = s.span / 2;
			Abutment(w, s, -half, 1, DeckY(s, -half));
			Abutment(w, s, half, -1, DeckY(s, half));
			switch (s.style)
			{
				case Style.StoneArch:
					Arches(w, s);
					Parapets(w, s, true);
					break;
				case Style.Girder:
					GirderDeck(w, s, true);
					break;
				default:
					TiedArch(w, s);
					break;
			}
			Surface(w, s);
		}

		/// The deck's top along the way: a girder's at the way's own height along it (its grade, as the railway's); an arch's from end to
		/// end, humped over arches as a stone bridge is, a little over a tied arch
		public static float DeckY(Spec s, float z)
		{
			if (s.style == Style.Girder && s.path != null && s.path.Length > 2)
			{
				return PathY(s.path, s.span, z);
			}
			float t = Mathf.Clamp01(z / s.span + 0.5f), across = 2 * z / s.span;
			float hump = s.style == Style.StoneArch ? Mathf.Min(1, 0.05f * s.span) : s.style == Style.TiedArch ? Mathf.Min(0.4f, 0.02f * s.span) : 0;
			return Mathf.Lerp(s.startY, s.endY, t) + hump * (1 - across * across);
		}

		/// The path's height as far along it on plan as the deck's z
		private static float PathY(Vector3[] path, float span, float z)
		{
			float length = 0;
			for (int i = 1; i < path.Length; i++)
			{
				length += new Vector2(path[i].x - path[i - 1].x, path[i].z - path[i - 1].z).magnitude;
			}
			float d = Mathf.Clamp01(z / span + 0.5f) * length;
			for (int i = 1; i < path.Length; i++)
			{
				float step = new Vector2(path[i].x - path[i - 1].x, path[i].z - path[i - 1].z).magnitude;
				if (d <= step || i == path.Length - 1)
				{
					return Mathf.Lerp(path[i - 1].y, path[i].y, step > 1e-4f ? Mathf.Clamp01(d / step) : 1);
				}
				d -= step;
			}
			return path[^1].y;
		}

		private static float Outer(Spec s) => s.width / 2 + s.verge;

		private static int Steps(float length, float step) => Mathf.Max(2, Mathf.CeilToInt(length / step));

		/// The way over the deck: its surface and its edges in its own look, and a collider to walk on
		private static void Surface(RuinWriter w, Spec s)
		{
			float half = s.span / 2;
			int n = Steps(s.span, 1.5f);
			for (int i = 0; i < n; i++)
			{
				float z0 = Mathf.Lerp(-half, half, i / (float)n), z1 = Mathf.Lerp(-half, half, (i + 1) / (float)n);
				float y0 = DeckY(s, z0) + SurfaceLift, y1 = DeckY(s, z1) + SurfaceLift;
				Strip(w, -s.width / 2, s.width / 2, z0, z1, y0, y1, s.surface, SurfaceSlot);
				Strip(w, s.width / 2, Outer(s), z0, z1, y0, y1, s.edge, EdgeSlot);
				Strip(w, -Outer(s), -s.width / 2, z0, z1, y0, y1, s.edge, EdgeSlot);
				Vector3 along = new Vector3(0, y1 - y0, z1 - z0).normalized;
				Vector3 up = Vector3.Cross(along, Vector3.right);
				w.Collide("Deck", new Vector3(0, (y0 + y1) / 2 - 0.15f, (z0 + z1) / 2), Vector3.right, up, new Vector3(Outer(s), 0.15f, (z1 - z0) / 2 + 0.05f));
			}
		}

		/// A piece of the way's surface: a plate 3 cm thick under its face, which stands SurfaceLift over the deck, so it is a solid clear of
		/// the slab (Majeric, 2026-11-20: "not have any planes"); neighbours keep RuinWriter's hair apart
		private static void Strip(RuinWriter w, float x0, float x1, float z0, float z1, float y0, float y1, Color colour, int slot) =>
			w.Slab(new[] { new Vector3(x0, y0, z0), new Vector3(x0, y1, z1), new Vector3(x1, y1, z1), new Vector3(x1, y0, z0) }, Vector3.up, 0.03f, colour, slot);

		/// A stone abutment at an end of the bridge, facing dir along the way: a block from the bed to under the deck, and wing walls
		/// splayed back along the bank, the stone's coping a shade lighter
		private static void Abutment(RuinWriter w, Spec s, float z, float dir, float top)
		{
			w.Material = Plain;
			float wide = Outer(s) + 0.5f, bottom = -s.bed - 0.5f;
			Vector3 min = new Vector3(-wide, bottom, Mathf.Min(z, z + dir * AbutmentLength)), max = new Vector3(wide, top - 0.3f, Mathf.Max(z, z + dir * AbutmentLength));
			w.Block(min, max, s.stone, RuinWriter.Shade(s.stone, 1.08f));
			w.Collide("Abutment", min, max);
			foreach (float side in new[] { 1f, -1f })
			{
				// (back along the bank from the abutment's face, splayed out, as wing walls hold the bank behind it; their tops just under
				// the way's, so they show only where the bank falls away beside it)
				Vector3 from = new Vector3(side * wide, 0, z), to = from + new Vector3(side * 1.0f, 0, -dir * 2.2f);
				Vector3 alongWall = (to - from).normalized, right = Vector3.Cross(Vector3.up, alongWall);
				float height = top - bottom - 0.45f;
				w.Box((from + to) / 2 + Vector3.up * (bottom + height / 2), right, Vector3.up, new Vector3(0.25f, height / 2, (to - from).magnitude / 2), RuinWriter.Shade(s.stone, 0.9f), s.stone);
			}
		}

		/// A: stone arches between the abutments, one to LongestArch and more on cutwater piers beyond, stone spandrels to the deck
		private static void Arches(RuinWriter w, Spec s)
		{
			float clear = s.span - 2 * AbutmentLength;
			List<float> piers = Piers(s, LongestArch);
			float spring = -s.water - 0.3f, ring = 0.45f, outer = Outer(s);
			for (int k = 0; k <= piers.Count; k++)
			{
				float from = k == 0 ? -clear / 2 : piers[k - 1] + PierThickness / 2, to = k == piers.Count ? clear / 2 : piers[k] - PierThickness / 2;
				float centre = (from + to) / 2, each = to - from;
				float room = DeckY(s, centre) - 0.35f - ring - spring;
				float rise = Mathf.Clamp(Mathf.Min(each / 4, room), 0.3f, each / 2);
				Arch(w, s, centre, each, rise, ring, spring, outer);
				if (k > 0)
				{
					float z = piers[k - 1];
					w.Material = Plain;
					Vector3 min = new Vector3(-outer - 0.2f, -s.bed - 0.4f, z - PierThickness / 2), max = new Vector3(outer + 0.2f, spring + 0.2f, z + PierThickness / 2);
					w.Block(min, max, s.stone, s.stone);
					w.Collide("Pier", min, max);
					foreach (float side in new[] { 1f, -1f })
					{
						// (a cutwater upstream and down: the pier's ends pointed into the flow)
						float h = spring + 0.2f + s.bed + 0.4f;
						w.Box(new Vector3(side * (outer + 0.2f), -s.bed - 0.4f + h / 2, z), new Vector3(0.7071f, 0, 0.7071f), Vector3.up, new Vector3(PierThickness * 0.5f, h / 2, PierThickness * 0.5f),
							RuinWriter.Shade(s.stone, 0.88f), s.stone);
					}
					Spandrel(w, s, z - PierThickness / 2, z + PierThickness / 2, spring + 0.2f, outer);
				}
			}
			// The spandrels over the abutments' faces, and the deck's slab on the spandrels
			Spandrel(w, s, -clear / 2 - 0.01f, -clear / 2 + 0.01f, spring, outer);
			Slab(w, s, ArchSlab, outer, s.stone);
		}

		/// One segmental arch: its ring of stone (underside and faces), stone spandrel walls from its back up to the deck
		private static void Arch(RuinWriter w, Spec s, float centre, float span, float rise, float ring, float spring, float outer)
		{
			float r = (span * span / 4 + rise * rise) / (2 * rise), yc = spring + rise - r, theta = Mathf.Asin(Mathf.Clamp(span / 2 / r, -1, 1));
			int n = 14;
			for (int i = 0; i < n; i++)
			{
				// (each stone a joint's 2 mm short of the next, as RuinWriter's pull-in alone left neighbours sharing an edge where the arch turns)
				float joint = 0.001f / r;
				float a0 = -theta + 2 * theta * i / n + (i > 0 ? joint : 0), a1 = -theta + 2 * theta * (i + 1) / n - (i < n - 1 ? joint : 0);
				Vector2 in0 = new Vector2(centre + r * Mathf.Sin(a0), yc + r * Mathf.Cos(a0)), in1 = new Vector2(centre + r * Mathf.Sin(a1), yc + r * Mathf.Cos(a1));
				Vector2 out0 = new Vector2(centre + (r + ring) * Mathf.Sin(a0), yc + (r + ring) * Mathf.Cos(a0)), out1 = new Vector2(centre + (r + ring) * Mathf.Sin(a1), yc + (r + ring) * Mathf.Cos(a1));
				w.Material = Plain;
				Color shade = RuinWriter.Shade(s.stone, 0.82f);
				// Each voussoir a closed stone across the way, its underside in the arch's shade, and the spandrel over it a closed block up to the
				// slab's underside (not into its side face: Majeric's review found them fighting there). They were faces only, open at the back
				// (Majeric, 2026-11-20: "None of them should have open models")
				Vector3 At(float x, Vector2 p) => new Vector3(x, p.y, p.x);
				w.Prism(new[] { At(-outer, in0), At(-outer, in1), At(-outer, out1), At(-outer, out0) }, new[] { At(outer, in0), At(outer, in1), At(outer, out1), At(outer, out0) },
					s.stone, s.stone, -1, s.stone, new[] { shade, s.stone, s.stone, s.stone });
				float top0 = Mathf.Max(out0.y, DeckY(s, out0.x) - ArchSlab), top1 = Mathf.Max(out1.y, DeckY(s, out1.x) - ArchSlab);
				if (top0 > out0.y + 0.02f || top1 > out1.y + 0.02f)
				{
					Vector2 t0 = new Vector2(out0.x, Mathf.Max(top0, out0.y + 0.02f)), t1 = new Vector2(out1.x, Mathf.Max(top1, out1.y + 0.02f));
					Color wall = RuinWriter.Shade(s.stone, 0.95f);
					Vector2 b0 = out0 + Vector2.up * 0.002f, b1 = out1 + Vector2.up * 0.002f;
					w.Prism(new[] { At(-outer, b0), At(-outer, b1), At(-outer, t1), At(-outer, t0) }, new[] { At(outer, b0), At(outer, b1), At(outer, t1), At(outer, t0) }, wall, wall);
				}
			}
		}

		/// A stone spandrel wall across a pier or an abutment's face, from bottom up to the deck
		private static void Spandrel(RuinWriter w, Spec s, float z0, float z1, float bottom, float outer)
		{
			w.Material = Plain;
			Color wall = RuinWriter.Shade(s.stone, 0.95f);
			Vector3[] Face(float x) => new[] { new Vector3(x, bottom, z0), new Vector3(x, bottom, z1), new Vector3(x, DeckY(s, z1) - ArchSlab, z1), new Vector3(x, DeckY(s, z0) - ArchSlab, z0) };
			w.Prism(Face(-outer), Face(outer), wall, wall);
		}

		/// The deck's slab, thick under the surface, the width of the way and its edges and a little more, following the deck: a closed
		/// solid, its top under the way's surface and its ends capped (a girder span on its own has no surface over it, and an open top
		/// showed its sides from within: Majeric's review, "an interior face that's invisible on one side")
		private static void Slab(RuinWriter w, Spec s, float thick, float outer, Color colour)
		{
			float half = s.span / 2;
			int n = Steps(s.span, 1.5f);
			w.Material = Plain;
			foreach (float end in new[] { -half, half })
			{
				float y = DeckY(s, end);
				w.Polygon(new[] { new Vector3(-outer, y - thick, end), new Vector3(outer, y - thick, end), new Vector3(outer, y, end), new Vector3(-outer, y, end) }, Vector3.forward * Mathf.Sign(end), colour);
			}
			for (int i = 0; i < n; i++)
			{
				float z0 = Mathf.Lerp(-half, half, i / (float)n), z1 = Mathf.Lerp(-half, half, (i + 1) / (float)n);
				float y0 = DeckY(s, z0), y1 = DeckY(s, z1);
				w.Polygon(new[] { new Vector3(-outer, y0, z0), new Vector3(outer, y0, z0), new Vector3(outer, y1, z1), new Vector3(-outer, y1, z1) }, Vector3.up, colour);
				w.Polygon(new[] { new Vector3(-outer, y0 - thick, z0), new Vector3(outer, y0 - thick, z0), new Vector3(outer, y1 - thick, z1), new Vector3(-outer, y1 - thick, z1) }, Vector3.down, RuinWriter.Shade(colour, 0.85f));
				foreach (float side in new[] { 1f, -1f })
				{
					w.Polygon(new[] { new Vector3(side * outer, y0 - thick, z0), new Vector3(side * outer, y0, z0), new Vector3(side * outer, y1, z1), new Vector3(side * outer, y1 - thick, z1) }, Vector3.right * side, colour);
				}
			}
		}

		/// Parapets along both edges: planted (a white wall, a stone coping and a trough of shrubs on it) or plain white edge beams
		private static void Parapets(RuinWriter w, Spec s, bool planted)
		{
			float half = s.span / 2, outer = Outer(s);
			int n = Steps(s.span, 1.5f);
			foreach (float side in new[] { 1f, -1f })
			{
				// (on the slab's edge, its outer face flush with the side walls below: standing outside them it hung over nothing)
				float x = side * (outer - 0.18f);
				for (int i = 0; i < n; i++)
				{
					float z0 = Mathf.Lerp(-half, half, i / (float)n), z1 = Mathf.Lerp(-half, half, (i + 1) / (float)n);
					float y0 = DeckY(s, z0), y1 = DeckY(s, z1), top = planted ? 0.95f : 0.6f;
					Vector3 along = new Vector3(0, y1 - y0, z1 - z0);
					Vector3 a = new Vector3(x, (y0 + y1) / 2 + top / 2, (z0 + z1) / 2);
					Vector3 up = Vector3.Cross(along.normalized, Vector3.right) * -1;
					if (Vector3.Dot(up, Vector3.up) < 0)
					{
						up = -up;
					}
					w.Material = Plain;
					w.Box(a, Vector3.right, up, new Vector3(0.18f, top / 2, along.magnitude / 2 + 0.01f), s.stone, planted ? RuinWriter.Shade(s.stone, 1.08f) : s.stone);
					w.Collide("Parapet", a, Vector3.right, up, new Vector3(0.18f, ParapetHeight / 2, along.magnitude / 2));
					if (planted)
					{
						w.Material = Planting;
						w.Box(a + up * (top / 2 + 0.06f), Vector3.right, up, new Vector3(0.14f, 0.06f, along.magnitude / 2), Bed, Bed);
						if (i % 2 == 0)
						{
							float size = 0.32f + 0.08f * Mathf.Sin(i * 2.1f);
							w.Box(a + up * (top / 2 + 0.12f + size), Vector3.right, up, new Vector3(size, size, size), Shrub, Shrub);
						}
					}
				}
				// (a stone post at each end)
				w.Material = Plain;
				foreach (float end in new[] { -half + 0.35f, half - 0.35f })
				{
					// (sunk into the slab, so its foot follows the deck's rise under it and no gap opens: Majeric's review)
					float y = DeckY(s, end);
					w.Block(new Vector3(x - 0.3f, y - ArchSlab, end - 0.3f), new Vector3(x + 0.3f, y + 1.3f, end + 0.3f), s.stone, RuinWriter.Shade(s.stone, 1.08f));
				}
			}
		}

		/// B: a slim white girder span on round piers at most LongestGirder apart; planted edges, a glass rail (whole), or edge beams (the railway's)
		private static void GirderDeck(RuinWriter w, Spec s, bool whole)
		{
			List<float> piers = Piers(s, s.longest > 0 ? s.longest : LongestGirder);
			float depth = Mathf.Max(0.5f, Widest(s, piers) / 20), outer = Outer(s) + 0.3f;
			Slab(w, s, depth, outer, s.stone);
			foreach (float z in piers)
			{
				RoundPiers(w, z, Outer(s) - 0.4f, -s.bed, DeckY(s, z) - depth, s.stone);
			}
			float half = s.span / 2;
			foreach (float side in new[] { 1f, -1f })
			{
				if (!whole)
				{
					w.Material = Plain;
					w.Block(new Vector3(side > 0 ? outer - 0.3f : -outer, DeckY(s, 0), -half), new Vector3(side > 0 ? outer : -outer + 0.3f, DeckY(s, 0) + 0.9f, half), s.stone, s.stone);
					continue;
				}
				// A planter along the edge, then the glass rail outside it
				float x0 = side * (Outer(s) - 0.05f), x1 = side * (Outer(s) + 0.45f);
				w.Material = Plain;
				Vector3 min = new Vector3(Mathf.Min(x0, x1), DeckY(s, 0), -half + 0.4f), max = new Vector3(Mathf.Max(x0, x1), DeckY(s, 0) + 0.55f, half - 0.4f);
				w.Block(min, max, s.stone, Bed, Planting);
				w.Collide("Planter", min, max);
				for (float z = -half + 1; z < half - 1; z += 1.6f)
				{
					w.Material = Planting;
					float size = 0.28f + 0.07f * Mathf.Sin(z * 1.3f);
					w.Block(new Vector3((x0 + x1) / 2 - size, DeckY(s, 0) + 0.55f, z - size), new Vector3((x0 + x1) / 2 + size, DeckY(s, 0) + 0.55f + 2 * size, z + size), Shrub, Shrub);
				}
				w.Material = Plain;
				float gx = side * (Outer(s) + 0.52f);
				w.Block(new Vector3(gx - 0.02f, DeckY(s, 0), -half + 0.3f), new Vector3(gx + 0.02f, DeckY(s, 0) + ParapetHeight, half - 0.3f), Glass, Glass);
				w.Block(new Vector3(gx - 0.05f, DeckY(s, 0) + ParapetHeight, -half + 0.3f), new Vector3(gx + 0.05f, DeckY(s, 0) + ParapetHeight + 0.06f, half - 0.3f), White, White);
				w.Collide("Rail", new Vector3(gx - 0.05f, DeckY(s, 0), -half), new Vector3(gx + 0.05f, DeckY(s, 0) + ParapetHeight, half));
			}
		}

		/// Two round stone piers across the way at z, under a cap: the railway's and a long girder's
		private static void RoundPiers(RuinWriter w, float z, float apart, float bottom, float top, Color stone)
		{
			w.Material = Plain;
			const int Sides = 12;
			const float Radius = 0.45f;
			foreach (float side in new[] { 1f, -1f })
			{
				Vector3 foot = new Vector3(side * apart, bottom, z);
				// (a closed drum, its top a hair under the cap: it was its sides only)
				Vector3[] low = new Vector3[Sides], high = new Vector3[Sides];
				for (int i = 0; i < Sides; i++)
				{
					float a = i * Mathf.PI * 2 / Sides;
					low[i] = foot + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * Radius;
					high[i] = low[i] + Vector3.up * (top - bottom - 0.402f);
				}

				w.Prism(low, high, stone, stone);
				w.Collide("Pier", foot + Vector3.up * ((top - bottom) / 2), Vector3.right, Vector3.up, new Vector3(Radius, (top - bottom) / 2, Radius));
			}
			w.Block(new Vector3(-apart - 0.6f, top - 0.4f, z - 0.5f), new Vector3(apart + 0.6f, top, z + 0.5f), stone, stone);
		}

		/// C: a white tied arch over the deck, rising a fifth of its span: one over the middle of a narrow deck (hangers out to its edges),
		/// two at its edges over a wide one; a slim slab, an open white railing
		private static void TiedArch(RuinWriter w, Spec s)
		{
			float clear = s.span - 2 * AbutmentLength, outer = Outer(s), rise = clear / 5;
			Slab(w, s, 0.45f, outer + 0.2f, s.stone);
			bool narrow = 2 * outer <= 4.5f;
			float[] arches = narrow ? new[] { 0f } : new[] { outer + 0.25f, -outer - 0.25f };
			float r = (clear * clear / 4 + rise * rise) / (2 * rise);
			foreach (float x in arches)
			{
				Vector3 last = Vector3.zero;
				int n = 20;
				for (int i = 0; i <= n; i++)
				{
					float z = Mathf.Lerp(-clear / 2, clear / 2, i / (float)n);
					float y = DeckY(s, 0) + rise - r + Mathf.Sqrt(Mathf.Max(0, r * r - z * z));
					Vector3 point = new Vector3(x, y, z);
					if (i > 0)
					{
						w.Material = Plain;
						w.Beam(last, point, 0.42f, White, i == 1 || i == n ? "Arch" : null);
					}
					last = point;
					if (i > 0 && i < n && i % 2 == 0)
					{
						if (narrow)
						{
							foreach (float side in new[] { 1f, -1f })
							{
								w.Beam(point, new Vector3(side * (outer + 0.1f), DeckY(s, z) + 0.1f, z), 0.05f, White);
							}
						}
						else
						{
							w.Beam(point, new Vector3(x, DeckY(s, z), z), 0.06f, White);
						}
					}
				}
			}
			// The railing: posts, a top rail and a middle one, each side
			float half = s.span / 2;
			foreach (float side in new[] { 1f, -1f })
			{
				float x = side * (outer + 0.05f);
				int posts = Steps(s.span, 1.8f);
				Vector3 lastTop = Vector3.zero, lastMid = Vector3.zero;
				for (int i = 0; i <= posts; i++)
				{
					float z = Mathf.Lerp(-half + 0.2f, half - 0.2f, i / (float)posts), y = DeckY(s, z);
					w.Beam(new Vector3(x, y, z), new Vector3(x, y + ParapetHeight, z), 0.07f, White);
					Vector3 top = new Vector3(x, y + ParapetHeight, z), mid = new Vector3(x, y + 0.55f, z);
					if (i > 0)
					{
						w.Beam(lastTop, top, 0.08f, White);
						w.Beam(lastMid, mid, 0.04f, White);
						w.Collide("Rail", (lastTop + new Vector3(x, DeckY(s, z), z)) / 2, Vector3.right, Vector3.up, new Vector3(0.05f, ParapetHeight / 2, (z - lastTop.z) / 2));
					}
					lastTop = top;
					lastMid = mid;
				}
			}
		}

		/// The way's curve on plan, measured along its length, onto which a bridge built straight along z is laid: each point goes to the
		/// way's point as far along, out across the way by its x, its height kept. Knots along the deck set where it runs and which way is
		/// across; between two both are interpolated, so a stretch whose knots share one across is laid straight and whole, as an arch is.
		/// Beyond the ends (the wing walls) it carries on along the end's direction
		private sealed class Bend
		{
			/// How far apart the knots of a bridge following the curve throughout stand (m), as the deck's own steps
			private const float Step = 1;

			private readonly Vector3[] points;
			private readonly float[] along;
			private readonly float span, scale;
			private readonly List<float> knotZ = new List<float>();
			private readonly List<Vector3> knotAt = new List<Vector3>(), knotAcross = new List<Vector3>();

			private Bend(Vector3[] path, float span)
			{
				this.span = span;
				points = new Vector3[path.Length];
				along = new float[path.Length];
				for (int i = 0; i < path.Length; i++)
				{
					points[i] = new Vector3(path[i].x, 0, path[i].z);
					along[i] = i == 0 ? 0 : along[i - 1] + (points[i] - points[i - 1]).magnitude;
				}
				scale = along[^1] > 1e-3f ? along[^1] / span : 1;
			}

			/// The bend along a path of two points or more; null: none to follow
			public static Bend Along(Vector3[] path, float span) => path != null && path.Length >= 2 && span > 0 ? new Bend(path, span) : null;

			/// The way's point on plan as far along as the deck's z
			public Vector3 At(float z)
			{
				float d = Mathf.Clamp((z + span / 2) * scale, 0, along[^1]);
				int i = 1;
				while (i < along.Length - 1 && along[i] < d)
				{
					i++;
				}
				float t = along[i] > along[i - 1] ? (d - along[i - 1]) / (along[i] - along[i - 1]) : 0;
				return Vector3.Lerp(points[i - 1], points[i], t);
			}

			/// The way's direction on plan there, over a metre and a half of it
			public Vector3 Forward(float z)
			{
				Vector3 d = At(Mathf.Min(span / 2, z + 0.75f)) - At(Mathf.Max(-span / 2, z - 0.75f));
				return d.sqrMagnitude > 1e-8f ? d.normalized : Vector3.forward;
			}

			/// How far a straight from z0 to z1 turns from the way at either end (degrees)
			public float Turn(float z0, float z1)
			{
				Vector3 chord = At(z1) - At(z0);
				return Mathf.Max(Vector3.Angle(chord, Forward(z0)), Vector3.Angle(chord, Forward(z1)));
			}

			private static Vector3 Across(Vector3 forward) => new Vector3(forward.z, 0, -forward.x).normalized;

			private void Knot(float z, Vector3 across)
			{
				knotZ.Add(z);
				knotAt.Add(At(z));
				knotAcross.Add(across);
			}

			/// Lays the geometry along the way: straight between each pair of the straights (z, end to end), or following the curve
			/// throughout (null); its colliders go whole, turned with the way at their centres
			public void Lay(Geometry g, float[] straights)
			{
				if (straights == null)
				{
					int n = Mathf.Max(1, Mathf.CeilToInt(span / Step));
					for (int i = 0; i <= n; i++)
					{
						float z = Mathf.Lerp(-span / 2, span / 2, i / (float)n);
						Knot(z, Across(Forward(z)));
					}
				}
				else
				{
					for (int k = 0; k + 1 < straights.Length; k++)
					{
						Vector3 across = Across(At(straights[k + 1]) - At(straights[k]));
						Knot(straights[k], across);
						Knot(straights[k + 1], across);
					}
				}
				if (g.Mesh != null)
				{
					for (int i = 0; i < g.Mesh.Positions.Count; i++)
					{
						g.Mesh.Positions[i] = Laid(g.Mesh.Positions[i], out _);
					}
				}
				foreach (IColliderData collider in g.Colliders)
				{
					if (collider is BoxColliderData box)
					{
						box.Centre = Laid(box.Centre, out Vector3 across);
						box.Rotation = Quaternion.FromToRotation(Vector3.right, across) * box.Rotation;
					}
				}
			}

			private Vector3 Laid(Vector3 p, out Vector3 across)
			{
				int last = knotZ.Count - 1;
				Vector3 at;
				if (p.z <= knotZ[0] || p.z >= knotZ[last])
				{
					int end = p.z <= knotZ[0] ? 0 : last;
					across = knotAcross[end];
					at = knotAt[end] + new Vector3(-across.z, 0, across.x) * (p.z - knotZ[end]);
				}
				else
				{
					int k = 1;
					while (k < last && knotZ[k] < p.z)
					{
						k++;
					}
					float t = knotZ[k] > knotZ[k - 1] ? (p.z - knotZ[k - 1]) / (knotZ[k] - knotZ[k - 1]) : 1;
					at = Vector3.Lerp(knotAt[k - 1], knotAt[k], t);
					across = Vector3.Lerp(knotAcross[k - 1], knotAcross[k], t).normalized;
				}
				return at + across * p.x + Vector3.up * p.y;
			}
		}
	}

	/// A bridge from the kit (BridgeKit): it follows its curve on plan, its span the curve's length and its deck's height at each end the
	/// curve's there; the way's look and the province's stone come in as colours
	[GeoNode("World/Bridge")]
	public class BridgeNode : GeoNode
	{
		public override void Define()
		{
			Setting("Part", "Bridge", System.Enum.GetNames(typeof(BridgeKit.Part)));
			InGeometry("Curve");
			InInt("Style");
			InFloat("Width", 4);
			InFloat("Verge", 1);
			InFloat("Water", 1.6f);
			InFloat("Bed", 2.6f);
			InColor("Surface", new Color(0.62f, 0.55f, 0.42f));
			InColor("Edge", new Color(0.30f, 0.50f, 0.22f));
			InColor("Stone", new Color(0.66f, 0.60f, 0.50f));
			InBool("Colliders", true);
			InFloat("Longest", BridgeKit.LongestGirder);
			InFloat("Channel From", 0);
			InFloat("Channel To", 0);
			OutGeometry("Mesh");
		}

		public override void Run(NodeContext ctx)
		{
			Geometry curve = ctx.Geometry("Curve");
			Vector3[] path = { new Vector3(0, 0, -6), new Vector3(0, 0, 6) };
			if (curve != null && curve.Curves != null && curve.Curves.SplineCount > 0 && curve.Curves.SplineSize[0] >= 2)
			{
				path = new Vector3[curve.Curves.SplineSize[0]];
				for (int i = 0; i < path.Length; i++)
				{
					path[i] = curve.Curves.Point(0, i);
				}
			}
			// (its span along the way on plan, which the deck follows)
			float length = 0;
			for (int i = 1; i < path.Length; i++)
			{
				length += new Vector2(path[i].x - path[i - 1].x, path[i].z - path[i - 1].z).magnitude;
			}
			Vector3 start = path[0], end = path[^1];
			float span = Mathf.Max(4, length);
			BridgeKit.Spec spec = new BridgeKit.Spec
			{
				style = (BridgeKit.Style)Mathf.Clamp(ctx.Int("Style"), 0, 2),
				part = (BridgeKit.Part)System.Enum.Parse(typeof(BridgeKit.Part), ctx.Setting("Part")),
				span = span, startY = start.y, endY = end.y,
				width = Mathf.Max(1, ctx.Float("Width")), verge = Mathf.Max(0, ctx.Float("Verge")),
				water = Mathf.Max(0.3f, ctx.Float("Water")), bed = Mathf.Max(0.6f, ctx.Float("Bed")),
				surface = ctx.Color("Surface"), edge = ctx.Color("Edge"), stone = ctx.Color("Stone"),
				colliders = ctx.Bool("Colliders"), path = path, longest = Mathf.Max(4, ctx.Float("Longest")),
				channelFrom = ctx.Float("Channel From"), channelTo = ctx.Float("Channel To"),
			};
			ctx.Set("Mesh", BridgeKit.Build(spec));
		}
	}
}
