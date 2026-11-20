using System.Collections.Generic;
using GeometryNodes;
using UnityEngine;

namespace Heliopause.GeometryNodes
{
	/// The Bank Face with its Stream Arch and Passages (docs/intersections-kit.md, pieces 10, 11 and 12): where a railway's bank
	/// crosses a stream, a stone headwall at each toe of the bank, 2 m thick, every opening in it under one coping line, the bank's
	/// turf above (Majeric, 2026-11-11: "a clean culvert thatt directs the river... and two pathway tunnels under the bridge"). The
	/// stream passes under a segmental stone arch, a fifth of its span high, with a 0.6 m ring on each face, a barrel between the
	/// faces and a pitching apron 3 m out; a riverside walk passes beside it through a Passage, an arch of its own with its floor in
	/// the walk's surface. Short wing walls at the outer ends only, their tops falling 1 in 2 with the bank. Sizes shared with the
	/// ground (Layout.WorldGroundEdits cuts the bank to this coping line) so the two agree.
	/// The frame: x along the railway (the faces), y up from the stream's bed, z across the railway, the bed under the line's
	/// middle at the origin. A skewed stream runs along (sin skew, 0, cos skew): every part is sheared that way, so the faces stay
	/// on the line and the openings and wing walls follow the water
	public static class BankFace
	{
		/// The stream's ground over its bed (the channel's depth, GroundEditSettings.ChannelDepth), and its water over the bed
		/// (LayoutRivers.WaterDepth) (m)
		public const float Lip = 2, WaterOver = 1.2f;

		/// A dry ledge each side of the stream in the country (m): a town's stone edge walls are carried through instead
		public const float Ledge = 0.6f;

		/// The ring's depth on the face, the coping's depth and how far it stands proud of the face, the ring's standing proud (m)
		public const float Ring = 0.6f, Coping = 0.3f, CopingProud = 0.15f, RingProud = 0.12f;

		/// A headwall's thickness, its footing under the bed, the barrel's lining, the apron's reach out from the face (m)
		public const float Thick = 2, Footing = 0.6f, Lining = 0.3f, Apron = 3;

		/// How far a part standing on a face runs 2 mm into the wall behind it, so the two never share an edge at the face (the manifold check
		/// welds by position: a ring's arc on the wall's own opening arc was a four-way edge)
		public const float Seat = 0.002f;

		/// A wing wall's length out from the face and its thickness (m); its top falls 1 in 2, as the bank does
		public const float WingLength = 3, WingThick = 0.6f;

		/// The least pier of stone between two openings (m)
		public const float Pier = 1.5f;

		/// The track over the bed for the standard arch (springing at the stream's ground); under it the low arch (springing at the
		/// water and a little) down to 2.4 m and a fifth of the span; from 6 m a viaduct (docs/intersections-kit.md, 1a)
		public const float StandardOver = 4.5f, LowLeast = 2.4f, ViaductOver = 6;

		/// The structure's depth over an arch's crown, ring and coping (d in 1b)
		public const float Depth = Ring + Coping;

		/// A Passage: its clear width past the way each side, its headroom at the crown over a path at its own level and when the
		/// walk is lowered, how far it is lowered, and its lamps' spacing and height (docs/intersections-kit.md, piece 12)
		public const float PassageMargin = 0.5f, PathHeadroom = 2.7f, LoweredHeadroom = 2.4f, Lowered = 0.3f, LampSpacing = 8, LampHeight = 2.2f;

		/// The stream's span (m): its width and a dry ledge each side in the country, its width in a town
		public static float Span(float width, bool town) => town ? width : width + 2 * Ledge;

		/// A segmental arch's rise: a fifth of its span
		public static float Rise(float span) => span / 5;

		/// The stream arch's springing over the bed (m) with the track `over` the bed: at the stream's ground, or lowered to the water
		/// and 0.3 m (the Low Arch) where the coping would otherwise stand over the rails
		public static float StreamSpringing(float over, float span)
		{
			float standard = over >= StandardOver ? Lip : WaterOver + 0.3f;
			return Mathf.Max(WaterOver + 0.3f, Mathf.Min(standard, over - Depth - Rise(span)));
		}

		/// The coping line over the bed for a stream of this width under track this far over its bed, as the ground cuts the bank to
		/// it: always from the country's span, so the ground needn't know the town (a town's arch, 1.2 m narrower, then has 0.24 m
		/// more stone over its ring)
		public static float CopingLine(float width, float over)
		{
			float span = Span(width, false);
			return StreamSpringing(over, span) + Rise(span) + Depth;
		}

		/// How far past a river's bank margin the ground also cuts the bank where a riverside walk's Passage could stand (m): the
		/// walk's middle 3 m and half its 2.5 m out (WorldStreets.RiverWalkClear, RiverWalkWidth), half a 3.5 m Passage, its ring and a
		/// metre of pier to the face's end
		public const float WalkBand = 7.6f;

		/// The face's coping line over the bed: the stream arch's, or a Passage's where the track stands high enough over the walks'
		/// ground for one (1b), whether or not a walk comes: the ground is cut before the walks are laid, so the face is the same
		/// height with a Passage or without
		public static float FaceCoping(float width, float over)
		{
			float coping = CopingLine(width, over);
			if (Passage(over - Lip, out float floor, out float headroom))
			{
				coping = Mathf.Max(coping, Lip + floor + headroom + Depth);
			}
			// (a bank up to FaceToTrack has its face up at the track's shoulder, the bank stopping square at the bed's edge: a strip
			// of turf between the coping and the track, 3 to 15 m of it on the fine ground's 2 m step, drew as a lumpy strip and left
			// the far face's coping a slab standing out of it. Higher, the bank's turf runs down to the coping line, as the kit has it)
			return over <= FaceToTrack ? Mathf.Max(coping, over) : coping;
		}

		/// The tallest bank whose face comes up to the track (m): above it the face stays at its arches' coping line and the bank's
		/// turf runs down to it, so a 12 m bank doesn't stand a 12 m wall
		public const float FaceToTrack = 8;

		/// How far over the arches' coping line a face's top must stand to take a string course there, so a tall face reads in
		/// courses rather than as one plain wall (m)
		public const float StringCourseOver = 1.5f;

		/// Whether the ground cuts the bank over the walks' band beside the stream: a Passage could stand there
		public static bool CutsWalkBand(float over) => Passage(over - Lip, out float _, out float _);

		/// How far out from the bed's edge the bank keeps its slope over the stream before it stops square at the coping line (m):
		/// the headwall's inner face. sideSlope is the bank's (2 is 1 in 2); at least `least`
		public static float CutPast(float width, float over, float sideSlope, float least) => Mathf.Max(least, (over - FaceCoping(width, over)) * sideSlope);

		/// How far the coping reaches back over the bank behind the wall's inner face (m): the ground there is opened where its mesh
		/// steps down over the cut (LayoutCellGround), and the coping's back lies under the turf to close it
		public const float Backing = 1.0f;

		/// Whether a riverside walk gets a Passage, and where its floor stands over the walk's ground and its headroom, with the
		/// track `over` the walk's ground (docs/intersections-kit.md, 1b; the line is never lifted here: that is the plan's)
		public static bool Passage(float over, out float floor, out float headroom)
		{
			floor = 0;
			headroom = PathHeadroom;
			if (over >= ViaductOver)
			{
				return false;
			}
			if (over >= PathHeadroom + Depth)
			{
				return true;
			}
			floor = -Lowered;
			headroom = LoweredHeadroom;
			return over > 0.9f && over >= LoweredHeadroom + Depth - Lowered;
		}

		/// One opening: its middle along the face at z = 0 and its span, both square to the stream (m), its springing and floor over the
		/// bed, and whether it is a Passage (its floor in the way's surface, lamps in a town)
		public struct Opening
		{
			public float middle, span, springing, floor;
			public bool passage;
		}

		public struct Spec
		{
			/// The openings, the stream's first
			public List<Opening> openings;

			/// From the line's middle to each headwall's inner face, square to the line (m)
			public float inner;

			/// The face's ends from the stream's middle, square to the stream (m): left is towards -x
			public float leftEnd, rightEnd;

			/// The stream's angle off square to the line (degrees, 0 to 45)
			public float skew;

			/// The least coping line over the bed, the ground's (m)
			public float leastCoping;

			public Color stone, surface;
			public bool lamps, colliders;
		}

		/// Material slots: plain stone, a lamp's glass (LayoutEdges' Rail Lamp), a way's surface (TileKit.PathSlot)
		private const int Plain = 0, LampSlot = 4, SurfaceSlot = 6;

		private static readonly Color LampGlass = new(1f, 0.92f, 0.78f), LampLight = new(1f, 0.86f, 0.66f);

		/// The coping line a spec's openings need over the bed: the tallest crown, its ring and the coping, and the ground's at least
		public static float CopingOf(Spec s)
		{
			float coping = s.leastCoping;
			foreach (Opening o in s.openings)
			{
				coping = Mathf.Max(coping, o.springing + Rise(o.span) + Depth);
			}
			return coping;
		}

		public static Geometry Build(Spec s)
		{
			RuinWriter w = new RuinWriter(s.colliders) { Material = Plain };
			float skew = Mathf.Clamp(Mathf.Abs(s.skew), 0, 45) * Mathf.Sign(s.skew == 0 ? 1 : s.skew) * Mathf.Deg2Rad;
			Frame f = new Frame { tan = Mathf.Tan(skew), cos = Mathf.Cos(skew), sin = Mathf.Sin(skew) };
			List<Opening> openings = new List<Opening>(s.openings);
			openings.Sort((a, b) => a.middle.CompareTo(b.middle));
			float coping = CopingOf(s);
			float top = coping - Coping;
			// (along the face: a square distance across the stream is stretched by the skew)
			float left = -s.leftEnd / f.cos, right = s.rightEnd / f.cos;
			Color wall = RuinWriter.Shade(s.stone, 0.92f), dressed = s.stone, soffit = RuinWriter.Shade(s.stone, 0.8f), barrel = RuinWriter.Shade(s.stone, 0.45f),
				footing = RuinWriter.Shade(s.stone, 0.75f);
			foreach (float side in new[] { -1f, 1f })
			{
				float z0 = side < 0 ? -s.inner - Thick : s.inner, z1 = side < 0 ? -s.inner : s.inner + Thick;
				float face = side < 0 ? z0 : z1;
				string which = side < 0 ? "Near" : "Far";
				Headwall(w, f, openings, left, right, top, z0, z1, wall, soffit);
				if (s.colliders)
				{
					WallColliders(w, f, openings, left, right, coping, z0, z1, which);
				}
				// The coping along the wall's top, proud of its face
				float c0 = side < 0 ? z0 - CopingProud : z0 - Backing, c1 = side < 0 ? z1 + Backing : z1 + CopingProud;
				Extrude(w, f, Rect(left, right, top, coping), c0, c1, dressed, dressed);
				foreach (Opening o in openings)
				{
					// The ring of dressed stone round the arch on the face, standing a little proud
					float r0 = side < 0 ? face - RingProud : face - Seat, r1 = side < 0 ? face + Seat : face + RingProud;
					Extrude(w, f, RingOutline(f, o, Ring), r0, r1, dressed, dressed);
					if (!o.passage)
					{
						// The pitching apron under the water, out from the face
						float a0 = side < 0 ? face - Apron : face - Seat, a1 = side < 0 ? face + Seat : face + Apron;
						Extrude(w, f, Rect(Left(f, o) - Ring, Right(f, o) + Ring, -0.4f, 0), a0, a1, footing, footing);
					}
				}
				// A string course at the arches' coping line across a face standing well over it, dressed and a little proud
				float arches = 0;
				foreach (Opening o in openings)
				{
					arches = Mathf.Max(arches, o.springing + Rise(o.span) + Depth);
				}
				if (top - arches >= StringCourseOver)
				{
					float b0 = side < 0 ? face - RingProud : face - Seat, b1 = side < 0 ? face + Seat : face + RingProud;
					Extrude(w, f, Rect(left, right, arches - Coping, arches), b0, b1, dressed, dressed);
				}
				// Short wing walls at the outer ends only, along the water, their tops falling 1 in 2 with the bank beside them
				float w0 = face - side * Seat, w1 = face + side * WingLength;
				Wing(w, f, left, left + WingThick, w0, w1, coping, wall, dressed);
				Wing(w, f, right - WingThick, right, w0, w1, coping, wall, dressed);
			}
			List<PointLightData> lights = new List<PointLightData>();
			foreach (Opening o in openings)
			{
				Barrel(w, f, o, s, barrel, footing, lights);
			}
			Geometry g = w.Geometry();
			g.Lights.AddRange(lights);
			return g;
		}

		/// The shear of the frame: tan, cos and sin of the skew
		private struct Frame
		{
			public float tan, cos, sin;
		}

		private static float Left(Frame f, Opening o) => (o.middle - o.span / 2) / f.cos;

		private static float Right(Frame f, Opening o) => (o.middle + o.span / 2) / f.cos;

		/// A rectangle in the face's plane (x along, y up), anticlockwise
		private static List<Vector2> Rect(float x0, float x1, float y0, float y1) => new List<Vector2> { new(x0, y0), new(x1, y0), new(x1, y1), new(x0, y1) };

		/// An arch's centre's height and radius (square to the stream)
		private static void Circle(Opening o, out float radius, out float centre, out float half)
		{
			float rise = Rise(o.span);
			radius = (o.span * o.span / 4 + rise * rise) / (2 * rise);
			centre = o.springing + rise - radius;
			half = Mathf.Asin(Mathf.Clamp(o.span / 2 / radius, -1, 1));
		}

		/// Points on an arch's circle at this radius, from angle a0 to a1 (radians off the crown), along the face
		private static void Arc(List<Vector2> into, Frame f, Opening o, float radius, float a0, float a1)
		{
			Circle(o, out float _, out float centre, out float _);
			const int n = 12;
			for (int i = 0; i <= n; i++)
			{
				float a = Mathf.Lerp(a0, a1, i / (float)n);
				into.Add(new Vector2((o.middle + radius * Mathf.Sin(a)) / f.cos, centre + radius * Mathf.Cos(a)));
			}
		}

		/// The ring round an opening on the face: between the arch's soffit and a band this deep outside it, closed at the springing
		private static List<Vector2> RingOutline(Frame f, Opening o, float depth)
		{
			Circle(o, out float radius, out float _, out float half);
			List<Vector2> ring = new List<Vector2>();
			Arc(ring, f, o, radius, -half, half);
			Arc(ring, f, o, radius + depth, half, -half);
			return ring;
		}

		/// A headwall from end to end, its footing to its top, with every opening left in it: one outline (each opening comes up from
		/// the footing, so the outline has no holes), the opening's sides and soffit through the wall a shade darker
		private static void Headwall(RuinWriter w, Frame f, List<Opening> openings, float left, float right, float top, float z0, float z1, Color wall, Color soffit)
		{
			List<Vector2> outline = new List<Vector2> { new(left, -Footing) };
			List<bool> dark = new List<bool> { false };
			foreach (Opening o in openings)
			{
				Circle(o, out float radius, out float _, out float half);
				outline.Add(new Vector2(Left(f, o), -Footing));
				dark.Add(true);
				List<Vector2> arc = new List<Vector2>();
				Arc(arc, f, o, radius, -half, half);
				foreach (Vector2 p in arc)
				{
					outline.Add(p);
					dark.Add(true);
				}
				outline.Add(new Vector2(Right(f, o), -Footing));
				dark.Add(false);
			}
			outline.Add(new Vector2(right, -Footing));
			dark.Add(false);
			outline.Add(new Vector2(right, top));
			dark.Add(false);
			outline.Add(new Vector2(left, top));
			dark.Add(false);
			Extrude(w, f, outline, z0, z1, wall, soffit, dark);
		}

		/// The barrel through the bank between the faces: its lining (the jambs and the soffit, dark inside), and its floor: the
		/// stream's stone invert, or a Passage's way in its own surface with its lamps
		private static void Barrel(RuinWriter w, Frame f, Opening o, Spec s, Color barrel, Color footing, List<PointLightData> lights)
		{
			Circle(o, out float radius, out float _, out float half);
			float l = Left(f, o), r = Right(f, o), t = Lining / f.cos;
			List<Vector2> lining = new List<Vector2> { new(l - t, -Footing), new(l, -Footing) };
			List<bool> dark = new List<bool> { false, true };
			List<Vector2> arc = new List<Vector2>();
			Arc(arc, f, o, radius, -half, half);
			foreach (Vector2 p in arc)
			{
				lining.Add(p);
				dark.Add(true);
			}
			lining.Add(new Vector2(r, -Footing));
			dark.Add(false);
			lining.Add(new Vector2(r + t, -Footing));
			dark.Add(false);
			lining.Add(new Vector2(r + t, o.springing));
			dark.Add(false);
			List<Vector2> back = new List<Vector2>();
			Arc(back, f, o, radius + Lining, half, -half);
			foreach (Vector2 p in back)
			{
				lining.Add(p);
				dark.Add(false);
			}
			lining.Add(new Vector2(l - t, o.springing));
			dark.Add(false);
			// (the outline runs clockwise here; Extrude winds it and keeps each edge's colour)
			Extrude(w, f, lining, -s.inner - Seat, s.inner + Seat, RuinWriter.Shade(s.stone, 0.92f), barrel, dark);
			float reach = s.inner + Thick;
			if (o.passage)
			{
				Extrude(w, f, Rect(l, r, -Footing, o.floor), -reach, reach, footing, footing, null, s.surface, SurfaceSlot);
			}
			else
			{
				Extrude(w, f, Rect(l, r, -Footing, 0), -reach, reach, footing, footing);
			}
			if (s.colliders)
			{
				Vector3 along = new Vector3(f.sin, 0, f.cos), across = new Vector3(f.cos, 0, -f.sin);
				float length = reach / f.cos, floorTop = o.passage ? o.floor : 0;
				string what = o.passage ? "Passage" : "Stream Arch";
				w.Collide($"{what} Floor", new Vector3(o.middle, (floorTop - Footing) / 2, 0), across, Vector3.up, new Vector3(o.span / 2, (floorTop + Footing) / 2, length));
				foreach (float side in new[] { -1f, 1f })
				{
					float x = o.middle + side * (o.span / 2 + Lining / 2);
					w.Collide($"{what} Wall", new Vector3(x, (o.springing + floorTop) / 2, 0), across, Vector3.up, new Vector3(Lining / 2, (o.springing - floorTop) / 2, s.inner / f.cos));
				}
			}
			if (o.passage && s.lamps)
			{
				Lamps(w, f, o, s, lights);
			}
		}

		/// A Passage's wall lamps: a pair facing each other every 8 m along it at 2.2 m, each an emissive fitting, and one real lamp
		/// between each pair (so a 20 m passage lights three lamps, not six)
		private static void Lamps(RuinWriter w, Frame f, Opening o, Spec s, List<PointLightData> lights)
		{
			float reach = s.inner + Thick;
			int pairs = Mathf.Max(1, Mathf.FloorToInt(2 * reach / LampSpacing));
			float y = o.floor + LampHeight;
			for (int k = 0; k < pairs; k++)
			{
				float z = -reach + 2 * reach * (k + 0.5f) / pairs;
				foreach (float side in new[] { -1f, 1f })
				{
					float x = (o.middle + side * (o.span / 2 - 0.06f)) / f.cos + z * f.tan;
					w.Material = LampSlot;
					w.Block(new Vector3(x - 0.06f, y - 0.12f, z - 0.12f), new Vector3(x + 0.06f, y + 0.12f, z + 0.12f), LampGlass, LampGlass);
					w.Material = Plain;
				}
				lights.Add(new PointLightData(new Vector3(o.middle / f.cos + z * f.tan, y, z), LampLight, 6, 1.2f, false, "Passage Lamps"));
			}
		}

		/// A wing wall from x0 to x1 (along the face at its root), out from the face along the water, its top falling 1 in 2
		private static void Wing(RuinWriter w, Frame f, float x0, float x1, float z0, float z1, float top, Color wall, Color cap)
		{
			float drop = Mathf.Abs(z1 - z0) / 2;
			Vector3 P(float x, float y, float z) => new Vector3(x + z * f.tan, y, z);
			float t0 = top, t1 = top - drop;
			Vector3[] c =
			{
				P(x0, -Footing, z0), P(x1, -Footing, z0), P(x1, -Footing, z1), P(x0, -Footing, z1),
				P(x0, t0, z0), P(x1, t0, z0), P(x1, t1, z1), P(x0, t1, z1),
			};
			Hexahedron(w, c, wall, cap);
			{
				Vector3 min = new Vector3(Mathf.Min(x0, x1) + (z0 + z1) / 2 * f.tan, -Footing, Mathf.Min(z0, z1)), max = new Vector3(Mathf.Max(x0, x1) + (z0 + z1) / 2 * f.tan, (t0 + t1) / 2, Mathf.Max(z0, z1));
				w.Collide("Wing Wall", min, max);
			}
		}

		/// The headwall's solid stretches between its openings as boxes to walk against (the shear across its 2 m ignored)
		private static void WallColliders(RuinWriter w, Frame f, List<Opening> openings, float left, float right, float coping, float z0, float z1, string which)
		{
			float shift = (z0 + z1) / 2 * f.tan;
			float from = left;
			for (int k = 0; k <= openings.Count; k++)
			{
				float to = k < openings.Count ? Left(f, openings[k]) : right;
				if (to - from > 0.05f)
				{
					w.Collide($"{which} Headwall", new Vector3(from + shift, -Footing, z0), new Vector3(to + shift, coping, z1));
				}
				if (k < openings.Count)
				{
					from = Right(f, openings[k]);
				}
			}
		}

		/// Six faces through eight corners (bottom four then top four, in the same order), each turned away from the middle: a closed
		/// solid for sheared boxes and sloping tops
		private static void Hexahedron(RuinWriter w, Vector3[] c, Color side, Color top)
		{
			Vector3 middle = Vector3.zero;
			foreach (Vector3 p in c)
			{
				middle += p / 8;
			}
			int[][] faces = { new[] { 0, 1, 2, 3 }, new[] { 4, 5, 6, 7 }, new[] { 0, 1, 5, 4 }, new[] { 1, 2, 6, 5 }, new[] { 2, 3, 7, 6 }, new[] { 3, 0, 4, 7 } };
			for (int i = 0; i < faces.Length; i++)
			{
				Vector3[] q = { c[faces[i][0]], c[faces[i][1]], c[faces[i][2]], c[faces[i][3]] };
				Vector3 centre = (q[0] + q[1] + q[2] + q[3]) / 4;
				w.Polygon(q, centre - middle, i == 1 ? top : side);
			}
		}

		/// An outline in the face's plane pushed from z0 to z1 along the water (sheared): its two ends ear-clipped, its sides each a
		/// quad, a side in `inside`'s colour where dark says so (the edge from point k to k + 1), the end faces in the wall's. The
		/// top edge (the one facing most nearly up) may take its own colour and material
		private static void Extrude(RuinWriter w, Frame f, List<Vector2> outline, float z0, float z1, Color wall, Color inside, List<bool> dark = null, Color? top = null, int topMaterial = -1)
		{
			int n = outline.Count;
			// Wound anticlockwise (x along, y up), so each edge's outward normal is (dy, -dx)
			float area = 0;
			for (int i = 0; i < n; i++)
			{
				Vector2 a = outline[i], b = outline[(i + 1) % n];
				area += a.x * b.y - b.x * a.y;
			}
			List<Vector2> loop = new List<Vector2>(outline);
			List<bool> shade = dark != null ? new List<bool>(dark) : null;
			if (area < 0)
			{
				loop.Reverse();
				if (shade != null)
				{
					// (edge k ran from k to k + 1; reversed, it runs from n - 2 - k to n - 1 - k)
					List<bool> turned = new List<bool>(n);
					for (int k = 0; k < n; k++)
					{
						turned.Add(shade[(2 * n - 2 - k) % n]);
					}
					shade = turned;
				}
			}
			Vector3 P(Vector2 p, float z) => new Vector3(p.x + z * f.tan, p.y, z);
			foreach (float z in new[] { z0, z1 })
			{
				List<Vector3> cap = new List<Vector3>(n);
				foreach (Vector2 p in loop)
				{
					cap.Add(P(p, z));
				}
				MeshData temp = new MeshData();
				FillCurveNode.Fill(temp, cap);
				Vector3 facing = new Vector3(0, 0, z == z0 ? -1 : 1);
				for (int face = 0; face < temp.FaceCount; face++)
				{
					Vector3[] corners = new Vector3[temp.FaceSize[face]];
					for (int i = 0; i < corners.Length; i++)
					{
						corners[i] = temp.Positions[temp.Corner(face, i)];
					}
					w.Polygon(corners, facing, wall);
				}
			}
			int topEdge = -1;
			if (top.HasValue)
			{
				float best = -1;
				for (int k = 0; k < n; k++)
				{
					Vector2 e = loop[(k + 1) % n] - loop[k];
					float up = -e.x / Mathf.Max(1e-6f, e.magnitude);
					if (up > best)
					{
						best = up;
						topEdge = k;
					}
				}
			}
			for (int k = 0; k < n; k++)
			{
				Vector2 a = loop[k], b = loop[(k + 1) % n];
				if ((b - a).sqrMagnitude < 1e-8f)
				{
					continue;
				}
				Vector3 facing = new Vector3(b.y - a.y, a.x - b.x, 0);
				Vector3[] quad = { P(a, z0), P(b, z0), P(b, z1), P(a, z1) };
				if (k == topEdge)
				{
					w.Polygon(quad, facing, top.Value, topMaterial < 0 ? w.Material : topMaterial);
				}
				else
				{
					w.Polygon(quad, facing, shade != null && shade[k] ? inside : wall);
				}
			}
		}
	}

	/// A Bank Face from the kit (BankFace): the stream's arch and up to two Passages for riverside walks, in the province's stone
	[GeoNode("World/Bank Face")]
	public class BankFaceNode : GeoNode
	{
		public override void Define()
		{
			InFloat("Span", 4.2f);
			InFloat("Springing", BankFace.Lip);
			InFloat("Inner", 8);
			InFloat("Left End", 6);
			InFloat("Right End", 6);
			InFloat("Skew", 0);
			InFloat("Least Coping", 0);
			InFloat("Left Passage", 0);
			InFloat("Left Floor", BankFace.Lip);
			InFloat("Left Headroom", BankFace.PathHeadroom);
			InFloat("Right Passage", 0);
			InFloat("Right Floor", BankFace.Lip);
			InFloat("Right Headroom", BankFace.PathHeadroom);
			InFloat("Passage Width", 3.5f);
			InColor("Stone", new Color(0.66f, 0.60f, 0.50f));
			InColor("Surface", new Color(0.62f, 0.55f, 0.42f));
			InBool("Lamps", false);
			InBool("Colliders", true);
			OutGeometry("Mesh");
		}

		public override void Run(NodeContext ctx)
		{
			float span = Mathf.Max(1, ctx.Float("Span"));
			List<BankFace.Opening> openings = new List<BankFace.Opening>
			{
				new BankFace.Opening { middle = 0, span = span, springing = Mathf.Max(0.3f, ctx.Float("Springing")), floor = 0 },
			};
			float width = Mathf.Max(1.5f, ctx.Float("Passage Width"));
			float leftEnd = Mathf.Max(span / 2 + BankFace.Ring + 1, ctx.Float("Left End")), rightEnd = Mathf.Max(span / 2 + BankFace.Ring + 1, ctx.Float("Right End"));
			foreach ((string name, float sign) in new[] { ("Left", -1f), ("Right", 1f) })
			{
				float at = ctx.Float($"{name} Passage");
				if (at <= 0)
				{
					continue;
				}
				// (never nearer the stream than a pier and both rings allow)
				float least = span / 2 + BankFace.Ring + BankFace.Pier + BankFace.Ring + width / 2;
				at = Mathf.Max(at, least);
				float floor = ctx.Float($"{name} Floor"), crown = floor + Mathf.Max(1.8f, ctx.Float($"{name} Headroom"));
				openings.Add(new BankFace.Opening { middle = sign * at, span = width, springing = crown - BankFace.Rise(width), floor = floor, passage = true });
				float end = at + width / 2 + BankFace.Ring + 1;
				if (sign < 0)
				{
					leftEnd = Mathf.Max(leftEnd, end);
				}
				else
				{
					rightEnd = Mathf.Max(rightEnd, end);
				}
			}
			BankFace.Spec spec = new BankFace.Spec
			{
				openings = openings, inner = Mathf.Max(1, ctx.Float("Inner")), leftEnd = leftEnd, rightEnd = rightEnd, skew = ctx.Float("Skew"),
				leastCoping = ctx.Float("Least Coping"), stone = ctx.Color("Stone"), surface = ctx.Color("Surface"), lamps = ctx.Bool("Lamps"), colliders = ctx.Bool("Colliders"),
			};
			ctx.Set("Mesh", BankFace.Build(spec));
		}
	}
}
