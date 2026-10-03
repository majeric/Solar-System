using System.Collections.Generic;
using UnityEngine;
using Form = FairWeather.Buildings.Form;

namespace FairWeather
{
	/// The building grammar (after CGA shape, Müller et al. 2006), in the station's solarpunk vocabulary: white,
	/// curved, terraced, planted. Footprints from a small curved kit (superellipse, capsule, band, circle, vault) >
	/// masses (tiers that shrink, drift back and turn a little: controlled asymmetry) > floors (a white slab edge
	/// standing proud, a dark glazed band set in) > terraces and roofs (planted, with glass parapets) > crowns.
	/// The grammar also reports where plants belong on each building (Plantings), for the ecology to plant. Everything is built in the building's own frame (x along its front, y
	/// towards its front, z up) and carried into Fair Weather's local space; the ring's curve over a building's
	/// width is a few centimetres, taken up by its plinth.
	public partial class TownGrammar
	{
		// The palette (alpha 0 marks glass)
		public static readonly Color White = new(0.97f, 0.97f, 0.96f);

		public static readonly Color WarmWhite = new(0.95f, 0.92f, 0.86f);

		public static readonly Color Glass = new(0.20f, 0.42f, 0.68f, 0);

		public static readonly Color DarkGlass = new(0.13f, 0.27f, 0.45f, 0);

		public static readonly Color LightGlass = new(0.38f, 0.62f, 0.86f, 0);

		/// The megastructure's cyan, used sparingly: transit, lights, railings, signs
		public static readonly Color Accent = new(0.30f, 0.80f, 0.90f);

		public static readonly Color Garden = new(0.40f, 0.63f, 0.29f);

		public static readonly Color Hedge = new(0.27f, 0.48f, 0.20f);

		public static readonly Color Terracotta = new(0.72f, 0.42f, 0.31f);

		public static readonly Color Slate = new(0.36f, 0.38f, 0.42f);

		public static readonly Color Wood = new(0.56f, 0.41f, 0.28f);

		public static readonly Color BarnRed = new(0.62f, 0.26f, 0.21f);

		public static readonly Color Cream = new(0.93f, 0.88f, 0.76f);

		public static readonly Color Metal = new(0.66f, 0.68f, 0.70f);

		public static readonly Color Stone = new(0.64f, 0.62f, 0.58f);

		public static readonly Color Water = new(0.25f, 0.50f, 0.66f, 0);

		public static readonly Color Dark = new(0.20f, 0.21f, 0.23f);

		public static readonly Color Railing = new(0.45f, 0.86f, 0.95f, 0);

		private readonly MeshKit _kit;

		private Vector3 _origin, _x, _y, _z;

		private System.Random _rng;

		private int _faceSeed;

		/// The far level of detail (FairWeatherTown's chunks over a kilometre from the camera; see ChunkLod): the same
		/// buildings, from the same randoms, in fewer faces. Outlines keep every other point; each floor is one white
		/// slab band (its rim and spandrel as one, standing proud) and one band of glass, so the banding and the lit
		/// windows stay; glass railings, ribs, door frames, undersides and street furniture are left out. Only the
		/// faces change, never the randoms drawn, so each building keeps its shape, its plantings and its doors.
		public readonly bool Far;

		public TownGrammar(MeshKit kit, bool far = false)
		{
			_kit = kit;
			Far = far;
		}

		private float Range(float a, float b) => a + (float)_rng.NextDouble() * (b - a);

		/// A point in the building's frame
		private Vector3 P(float x, float y, float z) => _origin + _x * x + _y * y + _z * z;

		private Vector3 P(Vector2 xy, float z) => P(xy.x, xy.y, z);

		private Vector3 Dir(Vector2 xy) => (_x * xy.x + _y * xy.y).normalized;

		/// Which window lights at night: a stable random per face
		private float Lit()
		{
			var r = ((_faceSeed = _faceSeed * 1103515245 + 12345) >> 8 & 0xFFFF) / 65536f;
			if (_dark) return 1;
			return r < _share ? r / _share * 0.49f : 0.51f + (r - _share) / Mathf.Max(1e-4f, 1 - _share) * 0.49f;
		}

		/// This building's share of windows lit at night, and whether the faces being made now are never lit
		/// (railings, parapets: only windows light up, as if someone had left a light on)
		private float _share = 0.4f;

		private bool _dark;

		/// Each building's own light: homes mostly warm, offices white or a cool blue, civic buildings white,
		/// greenhouses and domes all lit, warm (full-spectrum growing light). From its own random, so its shape doesn't change.
		private void ChooseLight(Buildings.Building b)
		{
			var rng = new System.Random(b.seed ^ 0x5bd1e995);
			var t = (float)rng.NextDouble();
			var share = (float)rng.NextDouble();
			(float tint, float lit) choice = b.form switch
			{
				Form.Greenhouse or Form.Dome => (0.1f, 1.01f),
				Form.CivicHall or Form.School or Form.Lab or Form.Terminal => (0.6f, 0.5f + share * 0.2f),
				Form.Needle => (0.6f, 0.75f),
				_ => b.purpose switch
				{
					Buildings.Purpose.Homes => (t < 0.6f ? 0.1f : t < 0.9f ? 0.35f : 0.6f, 0.35f + share * 0.3f),
					Buildings.Purpose.Work => (t < 0.5f ? 0.6f : t < 0.85f ? 0.85f : 0.1f, 0.12f + share * 0.28f),
					Buildings.Purpose.Mixed => (t < 0.5f ? 0.35f : 0.1f, 0.4f),
					_ => (0.1f, 0.3f),
				},
			};
			_kit.Tint = choice.tint;
			_share = choice.lit;
			_dark = false;
		}

		/// A frame of the caller's to build in instead of the ring (Humble Abode's settlements): an origin and the
		/// building's axes (x along its front, y towards it, z up) in the kit's own space. Off, everything is built at
		/// its ring coordinates as Fair Weather has it.
		private bool _framed;

		private Vector3 _frameOrigin, _frameX, _frameY, _frameZ;

		/// Plant spots in the kit's own space while building in a frame of the caller's (xyz; w = size as in Plantings)
		public readonly List<Vector4> FramedPlantings = new();

		/// Build a building standing at origin with the given axes (x along its front, y towards it, z up), in the kit's
		/// own space; its ring coordinates (s, a, yaw, ground) are ignored, and it reports its plants in FramedPlantings
		public void Build(Buildings.Building b, Vector3 origin, Vector3 x, Vector3 y, Vector3 z)
		{
			SetFrame(origin, x, y, z);
			try
			{
				Build(b);
			}
			finally
			{
				_framed = false;
			}
		}

		/// Build a prop in a frame of the caller's, as Build(Building, origin, x, y, z)
		public void Build(Props.Prop prop, Vector3 origin, Vector3 x, Vector3 y, Vector3 z)
		{
			SetFrame(origin, x, y, z);
			try
			{
				Build(prop);
			}
			finally
			{
				_framed = false;
			}
		}

		private void SetFrame(Vector3 origin, Vector3 x, Vector3 y, Vector3 z)
		{
			_framed = true;
			_frameOrigin = origin;
			_frameX = x;
			_frameY = y;
			_frameZ = z;
		}

		/// Put the caller's frame in place of the ring's, when building in one
		private void UseFrame()
		{
			if (!_framed) return;
			_origin = _frameOrigin;
			_x = _frameX;
			_y = _frameY;
			_z = _frameZ;
		}

		public void Build(Buildings.Building b)
		{
			var yaw = b.yaw * Mathf.Deg2Rad;
			var along = RingSpace.Along(b.s);
			_origin = RingSpace.ToLocal(b.s, b.a, b.ground);
			_x = along * Mathf.Cos(yaw) + Vector3.up * Mathf.Sin(yaw);
			_y = along * -Mathf.Sin(yaw) + Vector3.up * Mathf.Cos(yaw);
			_z = RingSpace.Up(b.s);
			UseFrame();
			_rng = new System.Random(b.seed);
			_faceSeed = b.seed;
			_b = b;
			_triangleStart = _kit.Triangles.Count;
			ChooseLight(b);
			var hx = b.length / 2;
			var hy = b.depth / 2;
			var tint = Color.Lerp(White, WarmWhite, Range(0, 1));

			switch (b.form)
			{
				case Form.TerracedTower: TerracedTower(b, hx, hy, tint); break;
				case Form.GlassTower:
					if (_rng.NextDouble() < 0.75) DiscTower(b, hx, hy, tint);
					else GlassTower(b, hx, hy);
					break;
				case Form.Needle: Needle(b); break;
				case Form.Dome: Dome(b, hx, tint); break;
				case Form.MidRise: CurvedBlock(b, hx, hy, tint, true); break;
				case Form.Crescent: CurvedBlock(b, hx, hy, tint, false); break;
				case Form.Villa: Villa(b, hx, hy, tint); break;
				case Form.TerraceRow: TerraceRow(b, hx, hy); break;
				case Form.Farmhouse: Farmhouse(b, hx, hy, tint); break;
				case Form.Barn: VaultedShed(b, hx, hy, 2.5f, 4.0f, Wood, tint, Wood); break;
				case Form.Shed: VaultedShed(b, hx, hy, 1.2f, 1.6f, Wood, tint, Wood); break;
				case Form.SummitHut: VaultedShed(b, hx, hy, 1.4f, 1.8f, Stone, tint, LightGlass); break;
				case Form.Boathouse: Boathouse(b, hx, hy); break;
				case Form.Silo: Silo(b, hx); break;
				case Form.Greenhouse: Greenhouse(b, hx, hy); break;
				case Form.Hangar: Hangar(b, hx, hy); break;
				case Form.Depot: Depot(b, hx, hy, false); break;
				case Form.Terminal: Depot(b, hx, hy, true); break;
				case Form.Pavilion: Pavilion(b, hx); break;
				case Form.Shelter: Shelter(hx, hy); break;
				case Form.Fountain: Fountain(hx); break;
				case Form.CivicHall: CivicHall(b, hx, hy, tint); break;
				case Form.School: School(b, hx, hy, tint); break;
				case Form.Stand: Stand(b, hx, hy, tint); break;
				case Form.Sculpture: Sculpture(b, hx); break;
				case Form.Lookout: Lookout(b, hx); break;
				case Form.Observatory: Observatory(b, hx); break;
				case Form.Lab: Lab(b, hx, hy, tint); break;
				case Form.Hatch: Hatch(hx); break;
				case Form.Processor: Processor(b, hx); break;
				case Form.Vent: Vent(b, hx, hy); break;
				case Form.TransitEntrance: TransitEntrance(b, hx, hy); break;
				case Form.Pylon: Pylon(b, hx, hy); break;
				case Form.Monitor: Monitor(b); break;
				case Form.Playground: Playground(hx, hy); break;
			}

			if (b.link) SkywalkLink(b);
		}

		// ---------------------------------------------------------------------------------------------------------
		// Footprints

		/// A rectangle with rounded corners, counter-clockwise, centred on (cx, cy)
		public static List<Vector2> RoundedRect(float hx, float hy, float r, int segments = 3, float cx = 0, float cy = 0)
		{
			r = Mathf.Clamp(r, 0, Mathf.Min(hx, hy) - 0.01f);
			var points = new List<Vector2>();
			var corners = new[] { new Vector2(hx - r, hy - r), new Vector2(-hx + r, hy - r), new Vector2(-hx + r, -hy + r), new Vector2(hx - r, -hy + r) };
			var signs = new[] { new Vector2(1, 1), new Vector2(-1, 1), new Vector2(-1, -1), new Vector2(1, -1) };
			for (var c = 0; c < 4; c++)
			{
				if (segments <= 0 || r <= 0.01f)
				{
					points.Add(new Vector2(cx + signs[c].x * hx, cy + signs[c].y * hy));
					continue;
				}

				var start = c * 90f;
				for (var k = 0; k <= segments; k++)
				{
					var angle = (start + 90f * k / segments) * Mathf.Deg2Rad;
					points.Add(new Vector2(cx, cy) + corners[c] + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * r);
				}
			}

			return points;
		}

		public static List<Vector2> Circle(float r, int n, float cx = 0, float cy = 0)
		{
			var points = new List<Vector2>();
			for (var k = 0; k < n; k++)
			{
				var angle = 2 * Mathf.PI * k / n;
				points.Add(new Vector2(cx + Mathf.Cos(angle) * r, cy + Mathf.Sin(angle) * r));
			}

			return points;
		}

		/// A curved band: its centre line bows towards the front by sag over its length; outer points then inner
		/// reversed, so it can be capped as a strip
		public static List<Vector2> Band(float hx, float depth, float sag, int n)
		{
			var outer = new List<Vector2>();
			var inner = new List<Vector2>();
			for (var k = 0; k <= n; k++)
			{
				var x = -hx + 2 * hx * k / n;
				var t = x / hx;
				var y = sag * (1 - t * t) - sag / 2;
				var slope = -2 * sag * t / hx;
				var normal = new Vector2(-slope, 1).normalized;
				outer.Add(new Vector2(x, y) + normal * depth / 2);
				inner.Add(new Vector2(x, y) - normal * depth / 2);
			}

			// Counter-clockwise: along the front from right to left, then back along the rear from left to right
			outer.Reverse();
			var band = new List<Vector2>(outer);
			band.AddRange(inner);
			return band;
		}

		private static List<Vector2> Inset(List<Vector2> poly, float d)
		{
			// Move each point along its corner's bisector (fine for the gentle shapes here)
			var n = poly.Count;
			var result = new List<Vector2>(n);
			for (var k = 0; k < n; k++)
			{
				var prev = poly[(k - 1 + n) % n];
				var next = poly[(k + 1) % n];
				var e0 = (poly[k] - prev).normalized;
				var e1 = (next - poly[k]).normalized;
				var n0 = new Vector2(e0.y, -e0.x);
				var n1 = new Vector2(e1.y, -e1.x);
				var bisector = (n0 + n1).normalized;
				var scale = 1 / Mathf.Max(0.4f, Vector2.Dot(bisector, n0));
				result.Add(poly[k] - bisector * d * scale);
			}

			return result;
		}

		// ---------------------------------------------------------------------------------------------------------
		// Masses

		/// Far: an outline with every other point (from 12 points up). A strip (a band: outer points, then inner
		/// reversed) keeps the same points on both sides, so its cap still pairs them, and keeps both its ends.
		private static List<Vector2> Coarse(List<Vector2> poly, bool strip)
		{
			var n = poly.Count;
			if (n < 12) return poly;
			var result = new List<Vector2>(n / 2 + 2);
			if (!strip)
			{
				for (var k = 0; k < n; k += 2) result.Add(poly[k]);
				return result;
			}

			var half = n / 2;
			var keep = new List<int>();
			for (var k = 0; k < half; k += 2) keep.Add(k);
			if (keep[^1] != half - 1) keep.Add(half - 1);
			foreach (var k in keep) result.Add(poly[k]);
			for (var i = keep.Count - 1; i >= 0; i--) result.Add(poly[n - 1 - keep[i]]);
			return result;
		}

		/// Walls of a counter-clockwise footprint from z0 to z1, with a top (and a bottom) if given colours.
		/// strip: the footprint is a band (outer then inner), capped as a strip rather than a fan.
		/// Far: a coarser outline and no bottom (seen from over a kilometre across the curve, every underside faces away)
		private void Prism(List<Vector2> poly, float z0, float z1, Color wall, Color? top = null, Color? bottom = null, bool strip = false)
		{
			if (Far)
			{
				poly = Coarse(poly, strip);
				bottom = null;
			}

			var n = poly.Count;
			for (var k = 0; k < n; k++)
			{
				var p0 = poly[k];
				var p1 = poly[(k + 1) % n];
				var edge = p1 - p0;
				if (edge.sqrMagnitude < 1e-6f) continue;
				var outward = Dir(new Vector2(edge.y, -edge.x));
				_kit.Quad(P(p0, z0), P(p1, z0), P(p1, z1), P(p0, z1), outward, wall, Lit());
			}

			if (top.HasValue) Cap(poly, z1, _z, top.Value, strip);
			if (bottom.HasValue) Cap(poly, z0, -_z, bottom.Value, strip);
		}

		private void Cap(List<Vector2> poly, float z, Vector3 facing, Color colour, bool strip)
		{
			var n = poly.Count;
			if (strip)
			{
				var half = n / 2;
				for (var k = 0; k < half - 1; k++)
				{
					_kit.Quad(P(poly[k], z), P(poly[k + 1], z), P(poly[n - 2 - k], z), P(poly[n - 1 - k], z), facing, colour);
				}

				return;
			}

			var centre = Vector2.zero;
			foreach (var p in poly) centre += p;
			centre /= n;
			for (var k = 0; k < n; k++)
			{
				_kit.Triangle(P(centre, z), P(poly[k], z), P(poly[(k + 1) % n], z), facing, colour);
			}
		}

		/// A rounded slab edge (a bullnose): three bands, the middle standing proudest, so the rim reads as soft
		private void Rim(List<Vector2> poly, float z, float thickness, float proud, Color colour, bool bottom, bool strip = false)
		{
			if (Far)
			{
				// One band at the rim's full reach
				Prism(Inset(poly, -proud), z, z + thickness, colour, colour, null, strip);
				return;
			}

			var bevel = Mathf.Min(0.25f, thickness * 0.3f);
			var soft = Mathf.Min(proud, 0.2f);
			Prism(Inset(poly, -proud + soft), z, z + bevel, colour, null, bottom ? colour : null, strip);
			Prism(Inset(poly, -proud), z + bevel, z + thickness - bevel, colour, null, null, strip);
			Prism(Inset(poly, -proud + soft), z + thickness - bevel, z + thickness, colour, colour, null, strip);
		}

		/// Floors of a footprint: each a white slab edge (standing proud), a white spandrel, then a band of glass,
		/// set in. Flats' slabs stand further out as balconies, with glass railings.
		private void Floors(List<Vector2> poly, float z0, int floors, Color slab, Color glass, float slabDepth = 0.5f, float proud = 0.3f,
			bool strip = false, float spandrel = 0.8f, bool balconies = false)
		{
			if (balconies)
			{
				proud += 1.1f;
				spandrel = 0;
			}

			var outer = Inset(poly, -proud);
			var wall = Inset(poly, 0.05f);
			var inner = Inset(poly, 0.2f);
			if (Far)
			{
				// Each floor: the slab and its spandrel as one white band standing proud, then the glass (the
				// balconies' glass railings left out)
				for (var f = 0; f < floors; f++)
				{
					var z = z0 + f * Buildings.FloorHeight;
					Prism(outer, z, z + slabDepth + spandrel, slab, slab, null, strip);
					Prism(inner, z + slabDepth + spandrel, z + Buildings.FloorHeight, glass, null, null, strip);
				}

				var top = z0 + floors * Buildings.FloorHeight;
				Prism(outer, top, top + slabDepth, slab, slab, null, strip);
				return;
			}

			for (var f = 0; f < floors; f++)
			{
				var z = z0 + f * Buildings.FloorHeight;
				Rim(poly, z, slabDepth, proud, slab, f == 0, strip);
				if (spandrel > 0) Prism(wall, z + slabDepth, z + slabDepth + spandrel, slab);
				if (balconies)
				{
					_dark = true;
					Prism(Inset(outer, 0.05f), z + slabDepth, z + slabDepth + 1.05f, Railing);
					_dark = false;
				}
				Prism(inner, z + slabDepth + spandrel, z + Buildings.FloorHeight, glass);
			}

			var roof = z0 + floors * Buildings.FloorHeight;
			Rim(poly, roof, slabDepth, proud, slab, false, strip);
		}

		/// A roof garden: a tray of green inside a white parapet, with a hedge or two
		private void RoofGarden(List<Vector2> poly, float z, Color parapet, bool strip = false)
		{
			var inner = Inset(poly, 0.4f);
			Prism(inner, z, z + 0.25f, parapet, Garden, null, strip);
			if (strip || poly.Count < 6) return;
			var centre = Vector2.zero;
			foreach (var p in poly) centre += p;
			centre /= poly.Count;
			var size = Mathf.Max(0.8f, (poly[0] - centre).magnitude * 0.25f);
			Prism(RoundedRect(size, size * 0.5f, 0.2f, 1, centre.x, centre.y), z + 0.25f, z + 1.2f, Hedge, Hedge);
		}

		private void Plinth(Buildings.Building b, List<Vector2> poly)
		{
			var drop = b.ground - b.plinth;
			if (drop < 0.05f) return;
			Prism(Inset(poly, -0.4f), -drop - 0.3f, 0.05f, Stone, Far ? (Color?)null : Stone);
		}

		private void Frustum(float r0, float r1, float z0, float z1, int n, Color colour, Color? top = null, float cx = 0, float cy = 0)
		{
			// Far: half the sides, and slender posts square
			if (Far) n = Mathf.Max(r0, r1) < 0.3f ? Mathf.Min(n, 4) : n >= 12 ? n / 2 : n;
			for (var k = 0; k < n; k++)
			{
				var a0 = 2 * Mathf.PI * k / n;
				var a1 = 2 * Mathf.PI * (k + 1) / n;
				var d0 = new Vector2(Mathf.Cos(a0), Mathf.Sin(a0));
				var d1 = new Vector2(Mathf.Cos(a1), Mathf.Sin(a1));
				var c = new Vector2(cx, cy);
				var outward = Dir((d0 + d1) / 2) * (z1 - z0) + _z * (r0 - r1);
				_kit.Quad(P(c + d0 * r0, z0), P(c + d1 * r0, z0), P(c + d1 * r1, z1), P(c + d0 * r1, z1), outward, colour, Lit());
			}

			if (top.HasValue && r1 > 0.01f) Cap(Circle(r1, n, cx, cy), z1, _z, top.Value, false);
		}

		/// A dome of flat facets (a geodesic look), radius r, rising h, from z0
		private void FacetDome(float r, float h, float z0, int around, int up, Color facet, Color rib, float cx = 0, float cy = 0)
		{
			if (Far)
			{
				around = Mathf.Max(6, around / 2);
				up = Mathf.Max(2, (up + 1) / 2);
			}

			for (var j = 0; j < up; j++)
			{
				var t0 = (float)j / up * Mathf.PI / 2;
				var t1 = (float)(j + 1) / up * Mathf.PI / 2;
				var r0 = r * Mathf.Cos(t0);
				var r1 = r * Mathf.Cos(t1);
				var z0j = z0 + h * Mathf.Sin(t0);
				var z1j = z0 + h * Mathf.Sin(t1);
				var offset = j % 2 == 0 ? 0 : 0.5f;
				for (var k = 0; k < around; k++)
				{
					var a0 = 2 * Mathf.PI * (k + offset) / around;
					var a1 = 2 * Mathf.PI * (k + 1 + offset) / around;
					var c = new Vector2(cx, cy);
					var d0 = new Vector2(Mathf.Cos(a0), Mathf.Sin(a0));
					var d1 = new Vector2(Mathf.Cos(a1), Mathf.Sin(a1));
					var outward = Dir((d0 + d1) / 2) * Mathf.Cos((t0 + t1) / 2) + _z * Mathf.Sin((t0 + t1) / 2);
					var glass = facet.a < 0.5f;
					var colour = glass ? facet : k % 4 == 0 || j == up - 1 && k % 2 == 0 ? rib : facet;
					if (r1 < 0.05f)
					{
						_kit.Triangle(P(c + d0 * r0, z0j), P(c + d1 * r0, z0j), P(c, z1j), outward, colour, Lit());
					}
					else
					{
						_kit.Quad(P(c + d0 * r0, z0j), P(c + d1 * r0, z0j), P(c + d1 * r1, z1j), P(c + d0 * r1, z1j), outward, colour, Lit());
					}

					// Glass domes: a white rib along every facet's edges
					if (glass)
					{
						Rib(P(c + d0 * r0, z0j), P(c + d1 * r0, z0j), outward, rib);
						Rib(P(c + d0 * r0, z0j), r1 < 0.05f ? P(c, z1j) : P(c + d0 * r1, z1j), outward, rib);
						if (r1 < 0.05f) Rib(P(c + d1 * r0, z0j), P(c, z1j), outward, rib);
					}
				}
			}
		}

		// ---------------------------------------------------------------------------------------------------------
		// The curved kit: primitives that shape the silhouette, not rounded boxes

		/// A superellipse, counter-clockwise: n = 2 is an ellipse, 3-4 a rounded slab; turned by rot degrees and
		/// moved to (cx, cy)
		public static List<Vector2> Superellipse(float hx, float hy, float n, int segments, float cx = 0, float cy = 0, float rot = 0)
		{
			var points = new List<Vector2>(segments);
			var turn = rot * Mathf.Deg2Rad;
			var cos = Mathf.Cos(turn);
			var sin = Mathf.Sin(turn);
			for (var k = 0; k < segments; k++)
			{
				var t = 2 * Mathf.PI * k / segments;
				var c = Mathf.Cos(t);
				var s = Mathf.Sin(t);
				var x = hx * Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), 2 / n);
				var y = hy * Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), 2 / n);
				points.Add(new Vector2(cx + x * cos - y * sin, cy + x * sin + y * cos));
			}

			return points;
		}

		/// A capsule: straight sides and round ends, long along x
		public static List<Vector2> Capsule(float hx, float hy, int segments, float cx = 0, float cy = 0, float rot = 0)
		{
			var r = Mathf.Min(hx, hy);
			var straight = hx - r;
			var points = new List<Vector2>();
			var turn = rot * Mathf.Deg2Rad;
			var cos = Mathf.Cos(turn);
			var sin = Mathf.Sin(turn);
			void Add(float x, float y) => points.Add(new Vector2(cx + x * cos - y * sin, cy + x * sin + y * cos));
			for (var k = 0; k <= segments; k++)
			{
				var t = -Mathf.PI / 2 + Mathf.PI * k / segments;
				Add(straight + Mathf.Cos(t) * r, Mathf.Sin(t) * r);
			}

			for (var k = 0; k <= segments; k++)
			{
				var t = Mathf.PI / 2 + Mathf.PI * k / segments;
				Add(-straight + Mathf.Cos(t) * r, Mathf.Sin(t) * r);
			}

			return points;
		}

		private static List<Vector2> Offset(List<Vector2> poly, float dx, float dy)
		{
			var result = new List<Vector2>(poly.Count);
			foreach (var p in poly) result.Add(new Vector2(p.x + dx, p.y + dy));
			return result;
		}

		/// Whether a point is inside a polygon (even-odd)
		private static bool Inside(List<Vector2> poly, Vector2 p)
		{
			var inside = false;
			for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
			{
				if ((poly[i].y > p.y) != (poly[j].y > p.y) &&
				    p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x)
				{
					inside = !inside;
				}
			}

			return inside;
		}

		/// A barrel vault spanning x (half span hx), running along y (half length hy), rising to rise above z0
		private void Vault(float hx, float hy, float rise, float z0, Color shell, Color? ends = null, Color? ribs = null, int segments = 12,
			float cx = 0, float cy = 0)
		{
			// Far: half the segments, the outside only, no ribs
			if (Far) segments = Mathf.Max(4, segments / 2);
			for (var k = 0; k < segments; k++)
			{
				var t0 = Mathf.PI * k / segments;
				var t1 = Mathf.PI * (k + 1) / segments;
				var x0 = cx - hx * Mathf.Cos(t0);
				var x1 = cx - hx * Mathf.Cos(t1);
				var z0k = z0 + rise * Mathf.Sin(t0);
				var z1k = z0 + rise * Mathf.Sin(t1);
				var outward = _x * -Mathf.Cos((t0 + t1) / 2) * rise + _z * Mathf.Sin((t0 + t1) / 2) * hx;
				_kit.Quad(P(x0, cy - hy, z0k), P(x1, cy - hy, z1k), P(x1, cy + hy, z1k), P(x0, cy + hy, z0k), outward, shell, Lit());
				if (!Far) _kit.Quad(P(x0, cy - hy, z0k), P(x1, cy - hy, z1k), P(x1, cy + hy, z1k), P(x0, cy + hy, z0k), -outward, shell, Lit());
				if (ends.HasValue)
				{
					_kit.Triangle(P(x0, cy + hy, z0k), P(x1, cy + hy, z1k), P(cx, cy + hy, z0), _y, ends.Value, Lit());
					_kit.Triangle(P(x0, cy - hy, z0k), P(x1, cy - hy, z1k), P(cx, cy - hy, z0), -_y, ends.Value, Lit());
				}

				if (!ribs.HasValue || Far) continue;
				// Along the vault's length at each segment's edge (the geometry's edges), and across it at intervals
				Rib(P(x0, cy - hy, z0k), P(x0, cy + hy, z0k), outward, ribs.Value);
				if (k == segments - 1) Rib(P(x1, cy - hy, z1k), P(x1, cy + hy, z1k), outward, ribs.Value);
				var count = Mathf.Max(2, Mathf.RoundToInt(hy / 2.5f));
				for (var r = 0; r <= count; r++)
				{
					var y = cy - hy + 2 * hy * r / count;
					_kit.Quad(P(x0 * 1.01f, y - 0.08f, z0k + 0.05f), P(x1 * 1.01f, y - 0.08f, z1k + 0.05f),
						P(x1 * 1.01f, y + 0.08f, z1k + 0.05f), P(x0 * 1.01f, y + 0.08f, z0k + 0.05f), outward, ribs.Value);
				}
			}
		}

		/// A slim white rib along an edge, standing just proud of the surface
		private void Rib(Vector3 from, Vector3 to, Vector3 outward, Color colour, float width = 0.14f)
		{
			if (Far) return;
			var n = outward.normalized;
			var side = Vector3.Cross(to - from, n).normalized * width / 2;
			var lift = n * 0.05f;
			var dark = _dark;
			_dark = true;
			_kit.Quad(from - side + lift, to - side + lift, to + side + lift, from + side + lift, n, colour, Lit());
			_dark = dark;
		}

		// ---------------------------------------------------------------------------------------------------------
		// Doors: every building suggests it could be entered

		/// A framed door on a footprint's front (its point furthest towards the building's front, +y), at z0:
		/// a glass door under a white frame and a small canopy
		private void FrontDoor(List<Vector2> poly, float z0, float width = 1.8f)
		{
			var best = 0;
			for (var k = 1; k < poly.Count; k++)
			{
				if (poly[k].y > poly[best].y) best = k;
			}

			var prev = poly[(best - 1 + poly.Count) % poly.Count];
			var next = poly[(best + 1) % poly.Count];
			var tangent = (next - prev).normalized;
			var normal = new Vector2(tangent.y, -tangent.x);
			if (normal.y < 0) normal = -normal;
			Door(poly[best], normal, z0, width);
		}

		private void Door(Vector2 at, Vector2 normal, float z0, float width = 1.8f, float height = 2.5f)
		{
			// Report doors at the ground, so paths can be run to them
			if (z0 < 1.2f && !_framed)
			{
				var door = RingSpace.FromLocal(P(at, 0));
				var step = RingSpace.FromLocal(P(at + normal * 3, 0));
				Doors.Add(new Vector4(RingSpace.Wrap(door.x), door.y, door.x + RingSpace.Delta(door.x, step.x), step.y));
			}

			var n = Dir(normal);
			var t = Dir(new Vector2(-normal.y, normal.x));
			var foot = P(at + normal * 0.12f, z0);
			var dark = _dark;
			_dark = false;
			_kit.Quad(foot - t * width / 2, foot + t * width / 2, foot + t * width / 2 + _z * height, foot - t * width / 2 + _z * height, n, DarkGlass, Lit());
			if (Far)
			{
				// Far: the glass door alone (it lights at night), no frame or canopy
				_dark = dark;
				return;
			}

			_dark = true;
			_kit.Box(foot - t * (width / 2 + 0.1f) + _z * height / 2 + n * 0.05f, t * 0.1f, _z * (height / 2), n * 0.1f, White, false);
			_kit.Box(foot + t * (width / 2 + 0.1f) + _z * height / 2 + n * 0.05f, t * 0.1f, _z * (height / 2), n * 0.1f, White, false);
			_kit.Box(foot + _z * (height + 0.1f) + n * 0.05f, t * (width / 2 + 0.2f), _z * 0.1f, n * 0.1f, White);
			_kit.Box(foot + _z * (height + 0.35f) + n * 0.6f, t * (width / 2 + 0.5f), _z * 0.08f, n * 0.65f, White);
			_dark = dark;
		}

		// ---------------------------------------------------------------------------------------------------------
		// Planting: the grammar says where plants belong on the buildings; the ecology plants them

		private Buildings.Building _b;

		/// Spots for plants on the buildings: x = s, y = a, z = h (ring space), w = size (1 shrub, 2 small tree, 3 tree)
		public readonly List<Vector4> Plantings = new();

		/// Doors on the ground: x, y = the door (s, a); z, w = a point 3 m out in front of it (s may run past the
		/// circumference). Reported for the paths that run to them.
		public readonly List<Vector4> Doors = new();

		/// Where this building's triangles start in the kit, so it can be tested alone (the skywalk link's door)
		private int _triangleStart;

		private void Plant(Vector2 xy, float z, float size)
		{
			if (_framed)
			{
				var at = P(xy, z);
				FramedPlantings.Add(new Vector4(at.x, at.y, at.z, size));
				return;
			}

			var yaw = _b.yaw * Mathf.Deg2Rad;
			var ds = xy.x * Mathf.Cos(yaw) - xy.y * Mathf.Sin(yaw);
			var da = xy.x * Mathf.Sin(yaw) + xy.y * Mathf.Cos(yaw);
			Plantings.Add(new Vector4(RingSpace.Wrap(_b.s + ds), _b.a + da, _b.ground + z, size));
		}

		/// A planted rim: shrubs and small trees at even spacing along the edge of a roof (or a bed round a building's
		/// foot), inset from the outline. The ecology plants them, so the rim spills over as the terraces' edges do
		private void PlantRim(List<Vector2> poly, float z, float inset, float spacing, float bigShare = 0.3f)
		{
			var edge = Inset(poly, inset);
			var travelled = spacing * 0.5f;
			for (var k = 0; k < edge.Count; k++)
			{
				var p0 = edge[k];
				var p1 = edge[(k + 1) % edge.Count];
				var length = (p1 - p0).magnitude;
				while (travelled < length)
				{
					Plant(Vector2.Lerp(p0, p1, travelled / length), z, _rng.NextDouble() < bigShare ? 2 : 1);
					travelled += spacing;
				}

				travelled -= length;
			}
		}

		/// A planted terrace on top of a tier: a green tray, a glass parapet, and plants along its edge wherever the
		/// tier above leaves room
		private void Terrace(List<Vector2> poly, List<Vector2> above, float z, Color tint, float spacing = 4.2f)
		{
			Prism(Inset(poly, 0.3f), z, z + 0.3f, tint, Garden);
			if (!Far)
			{
				_dark = true;
				Prism(Inset(poly, -0.1f), z, z + 1.05f, Railing);
				_dark = false;
			}

			var edge = Inset(poly, 1.6f);
			var travelled = spacing * 0.5f;
			var big = true;
			for (var k = 0; k < edge.Count; k++)
			{
				var p0 = edge[k];
				var p1 = edge[(k + 1) % edge.Count];
				var length = (p1 - p0).magnitude;
				while (travelled < length)
				{
					var p = Vector2.Lerp(p0, p1, travelled / length);
					travelled += spacing;
					if (above != null && (Inside(above, p) || Inside(Inset(above, -1.5f), p))) continue;
					Plant(p, z + 0.3f, big ? 2 : 1);
					big = _rng.NextDouble() < 0.7;
				}

				travelled -= length;
			}
		}
	}
}
