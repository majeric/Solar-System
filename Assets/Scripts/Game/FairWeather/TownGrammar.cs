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
	public class TownGrammar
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

		public void Build(Buildings.Building b)
		{
			var yaw = b.yaw * Mathf.Deg2Rad;
			var along = RingSpace.Along(b.s);
			_origin = RingSpace.ToLocal(b.s, b.a, b.ground);
			_x = along * Mathf.Cos(yaw) + Vector3.up * Mathf.Sin(yaw);
			_y = along * -Mathf.Sin(yaw) + Vector3.up * Mathf.Cos(yaw);
			_z = RingSpace.Up(b.s);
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
			if (z0 < 1.2f)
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

		// ---------------------------------------------------------------------------------------------------------
		// Forms

		/// Tiers of floors, each smaller than the one below, drifting back from the front (the canal) and turning a
		/// few degrees: controlled asymmetry, never a concentric stack. Each tier's exposed top is a planted terrace.
		/// Returns the top tier's footprint and the height of its roof.
		private (List<Vector2> top, float z) Tiers(Buildings.Building b, float hx, float hy, Color tint, int tierMin, int tierMax,
			float shrink, float drift, float turn, float exponent, bool capsule, float slab, float proud, float spandrel, bool balconies)
		{
			float cx = 0, cy = 0, rot = Range(-turn, turn) * 0.5f;
			var z = 0f;
			var done = 0;
			var k = 0;
			List<Vector2> Shape(float sx, float sy, float ox, float oy, float r) =>
				capsule ? Capsule(sx, sy, 6, ox, oy, r) : Superellipse(sx, sy, exponent, 28, ox, oy, r);

			var poly = Shape(hx, hy, cx, cy, rot);
			Plinth(b, poly);
			FrontDoor(Inset(poly, -0.35f), 0);
			while (done < b.floors)
			{
				var floors = Mathf.Min(_rng.Next(tierMin, tierMax + 1), b.floors - done);
				var f = Mathf.Max(0.45f, 1 - k * shrink);
				poly = Shape(hx * f, hy * f, cx, cy, rot);
				Floors(poly, z, floors, tint, Glass, slab, proud, false, spandrel, balconies);
				z += floors * Buildings.FloorHeight;
				done += floors;
				k++;

				// The next tier: smaller, drifted back and sideways, turned; its terrace is what this tier leaves
				var fNext = Mathf.Max(0.45f, 1 - k * shrink);
				var room = new Vector2(hx * (f - fNext), hy * (f - fNext));
				cx = Mathf.Clamp(cx + Range(-1, 1) * drift * 0.7f, -hx * (1 - fNext) * 0.8f, hx * (1 - fNext) * 0.8f);
				cy = Mathf.Clamp(cy - Range(0.4f, 1.2f) * drift, -hy * (1 - fNext) * 0.9f, hy * (1 - fNext) * 0.9f);
				rot += Range(-turn, turn);
				var above = done < b.floors ? Shape(hx * fNext, hy * fNext, cx, cy, rot) : null;
				if (above != null && room.magnitude > 0.5f) Terrace(poly, above, z + slab, tint);
			}

			return (poly, z + slab);
		}

		/// A crown: a sweeping cantilevered disc over a glass drum, a planted crown with a pergola ring, or a few
		/// turning rings tapering up
		private void Crown(List<Vector2> top, float z, Color tint, int kind)
		{
			var centre = Vector2.zero;
			foreach (var p in top) centre += p;
			centre /= top.Count;
			var reach = 0f;
			foreach (var p in top) reach = Mathf.Max(reach, (p - centre).magnitude);
			switch (kind)
			{
				case 0:
					Prism(Offset(Superellipse(reach * 0.55f, reach * 0.45f, 2.2f, 20), centre.x, centre.y), z, z + 3.2f, Glass);
					Prism(Offset(Superellipse(reach * 1.08f, reach * 0.9f, 2.4f, 28, 0, 0, Range(-20, 20)), centre.x, centre.y - 0.8f), z + 3.2f, z + 3.7f, tint, tint, tint);
					Terrace(Offset(Superellipse(reach * 0.9f, reach * 0.72f, 2.4f, 24), centre.x, centre.y), null, z + 3.7f, tint, 7);
					break;
				case 1:
					Terrace(top, null, z, tint, 3.2f);
					Plant(centre, z + 0.3f, 3);
					for (var i = 0; i < 4; i++)
					{
						var turn = i * Mathf.PI / 2 + Range(0, 1);
						Plant(centre + new Vector2(Mathf.Cos(turn), Mathf.Sin(turn)) * reach * 0.4f, z + 0.3f, 3);
					}

					var ring = Superellipse(reach * 0.55f, reach * 0.55f, 2, 16, centre.x, centre.y);
					for (var i = 0; i < ring.Count; i += 4) Frustum(0.18f, 0.18f, z + 0.3f, z + 3.4f, 6, tint, null, ring[i].x, ring[i].y);
					Prism(Inset(ring, -0.4f), z + 3.4f, z + 3.75f, tint, tint, tint);
					break;
				default:
					var r = reach * 0.7f;
					var h = z;
					for (var i = 0; i < 3; i++)
					{
						var ring2 = Superellipse(r, r * 0.8f, 2.3f, 20, centre.x, centre.y - i * 0.6f, i * 12);
						Prism(ring2, h, h + 1.4f, i % 2 == 0 ? tint : DarkGlass, tint);
						// The ring the next one steps back from is a planted ledge
						if (i < 2) PlantRim(ring2, h + 1.4f, 0.8f, 4.5f);
						h += 1.4f;
						r *= 0.72f;
					}

					Frustum(0.25f, 0.04f, h, h + Range(5, 10), 6, Accent);
					break;
			}
		}

		/// Terraced towers: a rounded slab or ellipse in tiers of 3-5 floors, drifting back and turning, every
		/// terrace planted; flats have deep balconies with cyan glass railings; a crown on top
		private void TerracedTower(Buildings.Building b, float hx, float hy, Color tint)
		{
			var (top, z) = Tiers(b, hx, hy, tint, 3, 5, Range(0.12f, 0.18f), Range(1.5f, 2.5f), Range(3, 8),
				Range(2.4f, 3.8f), _rng.NextDouble() < 0.25, 0.6f, 0.4f, 1.0f, b.purpose == Buildings.Purpose.Homes);
			Crown(top, z, tint, _rng.Next(3));
		}

		/// Disc towers (after the reference): a stack of broad white discs with thick rounded rims, blue glass set
		/// deep between them; the discs swell and narrow up the tower rather than only shrinking; every few discs a
		/// planted rim with plants spilling over; a dense garden crown
		private void DiscTower(Buildings.Building b, float hx, float hy, Color tint)
		{
			var exponent = Range(2, 2.4f);
			var waves = Range(0.8f, 1.8f);
			var phase = Range(0, Mathf.PI * 2);
			var bulge = Range(0.08f, 0.16f);
			var taper = Range(0.15f, 0.3f);
			var core = Superellipse(hx * 0.8f, hy * 0.8f, exponent, 32);
			Plinth(b, core);
			var firstScale = Mathf.Clamp(0.82f + bulge * Mathf.Sin(phase) , 0.5f, 0.98f);
			// At ground level, just in front of the first rim (which stands up to 1.8 m proud): a vestibule
			FrontDoor(Inset(Superellipse(hx * firstScale, hy * firstScale, exponent, 32), -1.9f), 0);
			var z = 0f;
			var done = 0;
			var k = 0;
			var disc = core;
			while (done < b.floors)
			{
				var floors = Mathf.Min(_rng.Next(1, 3), b.floors - done);
				var t = (float)done / Mathf.Max(1, b.floors);
				var scale = Mathf.Clamp(0.82f + bulge * Mathf.Sin(t * Mathf.PI * waves + phase) - taper * t, 0.5f, 0.98f);
				disc = Superellipse(hx * scale, hy * scale, exponent, 32);
				// Thick white rims, as in the reference: nearly half the facade white, the blue glass set deep between
				var rim = Range(1.3f, 1.7f);
				var proud = Range(1.0f, 1.8f);
				Rim(disc, z, rim, proud, tint, k == 0);
				var band = floors * Buildings.FloorHeight - rim;
				Prism(Inset(disc, 0.6f), z + rim, z + rim + band, Glass);
				// Every few discs a planted rim: shrubs and small trees along its edge, spilling over
				if (k % 3 == 2)
				{
					var edge = Inset(disc, -proud + 0.7f);
					for (var i = 0; i < edge.Count; i += 3) Plant(edge[i], z + rim, i % 2 == 0 ? 1 : 2);
				}

				z += floors * Buildings.FloorHeight;
				done += floors;
				k++;
			}

			Rim(disc, z, 1.0f, 1.4f, tint, false);
			Crown(disc, z + 1.0f, tint, 1);
		}

		/// Curved towers: an ellipse or capsule of dark glass banded in white, twisting a little as it rises, with
		/// two or three planted setbacks and a sculptural crown
		private void GlassTower(Buildings.Building b, float hx, float hy)
		{
			var (top, z) = Tiers(b, hx, hy, White, 5, 7, Range(0.09f, 0.13f), Range(0.8f, 1.5f), Range(5, 10),
				2, _rng.NextDouble() < 0.4, 0.4f, 0.3f, 0.7f, b.purpose == Buildings.Purpose.Homes);
			Crown(top, z, White, _rng.NextDouble() < 0.5 ? 0 : 2);
		}

		/// The needle: a white shaft, a glass saucer near the top, a spire
		private void Needle(Buildings.Building b)
		{
			var h = b.height;
			var disc = h * 0.78f;
			Plinth(b, Circle(6, 12));
			Frustum(7, 7, 0, 5, 16, Glass, White);                      // a glass lobby round the foot
			Door(new Vector2(0, 7), Vector2.up, 0, 2.4f, 3f);
			Frustum(3.4f, 2.6f, 0, disc - 5, 12, White);                // the shaft
			Frustum(4.5f, 4.5f, h * 0.42f, h * 0.42f + 1.2f, 16, White, White);   // a ring half way up
			Frustum(2.6f, 12.5f, disc - 5, disc, 20, White);            // the saucer's underside
			Frustum(12.5f, 12.5f, disc, disc + 3.6f, 24, Glass);        // its glass band
			Frustum(13.2f, 13.2f, disc + 3.6f, disc + 4.2f, 24, White, null);
			Frustum(13.2f, 4, disc + 4.2f, disc + 7, 20, White, White); // its roof
			Frustum(2.2f, 1.6f, disc + 7, h * 0.93f, 8, White, White);
			Frustum(0.45f, 0.05f, h * 0.93f, h * 1.08f, 6, Accent);
			for (var k = 0; k < 6; k++)
			{
				var angle = k * Mathf.PI / 3;
				Plant(new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 11, 0, 2);
			}
		}

		/// A geodesic glass dome on a white drum with a glass band
		private void Dome(Buildings.Building b, float r, Color tint)
		{
			var drum = Circle(r, 28);
			Plinth(b, drum);
			var drumHeight = Mathf.Max(1, b.floors) * Buildings.FloorHeight;
			Door(new Vector2(0, r), Vector2.up, 0.6f, 2.4f, 2.8f);
			Frustum(r + 0.3f, r + 0.3f, 0, 0.6f, 28, tint);
			Frustum(r - 0.2f, r - 0.2f, 0.6f, drumHeight, 28, Glass);
			Frustum(r + 0.5f, r + 0.5f, drumHeight, drumHeight + 0.8f, 28, tint, tint);
			FacetDome(r * 0.97f, r * Range(0.62f, 0.8f), drumHeight + 0.8f, 20, 6, LightGlass, tint);

			// A planted rim: shrubs round the white band at the dome's foot, like the terraces' edges
			var shrubs = Mathf.Max(8, Mathf.RoundToInt(2 * Mathf.PI * r / 5));
			for (var k = 0; k < shrubs; k++)
			{
				var angle = 2 * Mathf.PI * (k + 0.5f) / shrubs;
				Plant(new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (r + 0.2f), drumHeight + 0.8f, 1);
			}
		}

		/// Curved blocks: a crescent of floors, each drifting back from the one below so every level opens onto a
		/// planted terrace; the courtyard in the crescent's arms is planted with trees. Mid-rise in the city (shops
		/// below and flats above when mixed), crescents of houses in the suburbs.
		private void CurvedBlock(Buildings.Building b, float hx, float hy, Color tint, bool city)
		{
			var sag = b.curve == 0 ? Range(3, 6) : b.curve;
			var depth = b.depth;
			var n = Mathf.Max(8, Mathf.CeilToInt(hx / 3));
			var poly = Band(hx, depth, sag, n);
			Plinth(b, RoundedRect(hx, hy + Mathf.Abs(sag) / 2, 0.5f));
			var z = 0f;
			var back = 0f;
			for (var f = 0; f < b.floors; f++)
			{
				var shop = b.purpose == Buildings.Purpose.Mixed && f == 0;
				var lengthScale = 1 - f * 0.05f;
				var level = Offset(Band(hx * lengthScale, depth - f * 0.4f, sag, n), Range(-0.4f, 0.4f), -back);
				Floors(level, z, 1, tint, Glass, 0.5f, shop ? 0.6f : 0.4f, true, shop ? 0.2f : 0.5f, !shop && b.purpose != Buildings.Purpose.Work);
				z += Buildings.FloorHeight;
				var nextBack = back + Range(1.2f, 2.6f);
				if (f < b.floors - 1)
				{
					// The terrace: a green strip along the front of this level's roof, with planters
					var strip = Offset(Band(hx * lengthScale * 0.97f, nextBack - back + 0.6f, sag, n), 0, -back + depth / 2 - (nextBack - back) / 2);
					Prism(strip, z + 0.5f, z + 0.75f, tint, Garden, null, true);
					for (var x = -hx * lengthScale * 0.85f; x <= hx * lengthScale * 0.85f; x += 6)
					{
						var t = x / hx;
						Plant(new Vector2(x, sag * (1 - t * t) - sag / 2 + depth / 2 - back - 0.8f), z + 0.75f, 1 + Mathf.Abs((int)(x / 6)) % 2);
					}
				}

				poly = level;
				back = nextBack;
			}

			RoofGarden(poly, z + 0.5f, tint, true);
			PlantRim(poly, z + 0.75f, 0.9f, 5.5f);

			// Doors along the front: shop doors every 12 m where there are shops, a door to each house otherwise
			var doorSpacing = b.purpose == Buildings.Purpose.Mixed ? 12f : city ? 18f : 8f;
			for (var x = -hx + doorSpacing / 2; x < hx; x += doorSpacing)
			{
				var tx = x / hx;
				var y = sag * (1 - tx * tx) - sag / 2 + depth / 2;
				Door(new Vector2(x, y), new Vector2(2 * sag * tx / hx, 1).normalized, 0, b.purpose == Buildings.Purpose.Mixed ? 3f : 1.4f);
			}

			// The courtyard in front, held by the crescent's arms
			for (var x = -hx * 0.6f; x <= hx * 0.6f; x += 8)
			{
				Plant(new Vector2(x + Range(-2, 2), sag * 0.9f + depth / 2 + Range(3, 6)), 0, 3);
			}
		}

		/// Homes: one or two curved white volumes, the lower glazed under a white fascia, the upper turned and
		/// cantilevered off it; a planted roof, a covered terrace under a disc canopy, a garden tree or two
		private void Villa(Buildings.Building b, float hx, float hy, Color tint)
		{
			var exponent = Range(2.3f, 3.6f);
			var lower = Superellipse(hx, hy, exponent, 24);
			Plinth(b, lower);
			FrontDoor(lower, 0);
			Prism(Inset(lower, 0.1f), 0, 0.9f, tint);
			Prism(Inset(lower, 0.25f), 0.9f, Buildings.FloorHeight - 0.9f, Glass);
			Prism(lower, Buildings.FloorHeight - 0.9f, Buildings.FloorHeight, tint, Garden, tint);
			var top = lower;
			var z = Buildings.FloorHeight;
			for (var f = 1; f < b.floors; f++)
			{
				var turn = Range(-28, 28);
				var shift = new Vector2(Range(-0.3f, 0.3f) * hx, Range(-0.35f, 0.1f) * hy);
				var upper = _rng.NextDouble() < 0.5
					? Capsule(hx * Range(0.7f, 0.95f), hy * Range(0.55f, 0.75f), 6, shift.x, shift.y, turn)
					: Superellipse(hx * Range(0.65f, 0.9f), hy * Range(0.6f, 0.8f), Range(2.2f, 3), 22, shift.x, shift.y, turn);
				Prism(upper, z, z + 0.4f, tint, tint, tint);
				Prism(Inset(upper, 0.3f), z + 0.4f, z + 1.1f, tint);
				Prism(Inset(upper, 0.3f), z + 1.1f, z + Buildings.FloorHeight - 0.4f, Glass);
				Prism(upper, z + Buildings.FloorHeight - 0.4f, z + Buildings.FloorHeight, tint, Garden);
				Terrace(top, upper, z, tint, 5);
				top = upper;
				z += Buildings.FloorHeight;
			}

			Plant(Vector2.zero + new Vector2(Range(-1, 1), Range(-1, 1)), z, 1);
			// A planted rim round the top roof
			PlantRim(top, z, 0.8f, 3.5f, 0.2f);

			// A covered terrace: a thin white disc on two slender posts off one side
			var side = _rng.NextDouble() < 0.5 ? -1 : 1;
			var c = new Vector2(side * (hx + 1.5f), hy * 0.3f);
			Prism(Superellipse(3.2f, 2.6f, 2, 16, c.x, c.y), Buildings.FloorHeight - 0.45f, Buildings.FloorHeight - 0.2f, tint, tint, tint);
			Frustum(0.08f, 0.08f, 0, Buildings.FloorHeight - 0.45f, 6, tint, null, c.x + side * 2.2f, c.y + 1.5f);
			Frustum(0.08f, 0.08f, 0, Buildings.FloorHeight - 0.45f, 6, tint, null, c.x + side * 2.2f, c.y - 1.5f);
			Plant(new Vector2(-side * (hx + 3), -hy * 0.2f), 0, 3);
		}

		/// A curved row of houses, each marked by a white fin and a floor more or less than its neighbours;
		/// planted roofs
		private void TerraceRow(Buildings.Building b, float hx, float hy)
		{
			var sag = Range(1.5f, 4);
			var units = Mathf.Max(1, b.units);
			var width = 2 * hx / units;
			Plinth(b, RoundedRect(hx, hy + sag / 2, 0.2f, 1));
			for (var u = 0; u < units; u++)
			{
				var x0 = -hx + width * u;
				var floors = Mathf.Max(2, b.floors + _rng.Next(-1, 2));
				var tint = Color.Lerp(White, WarmWhite, Range(0, 0.8f));
				// The unit's slice of the curved band
				var n = 4;
				var outer = new List<Vector2>();
				var inner = new List<Vector2>();
				for (var k = 0; k <= n; k++)
				{
					var x = x0 + width * k / n;
					var t = x / hx;
					var y = sag * (1 - t * t) - sag / 2;
					outer.Add(new Vector2(x, y + hy));
					inner.Add(new Vector2(x, y - hy));
				}

				outer.Reverse();
				var slice = new List<Vector2>(outer);
				slice.AddRange(inner);
				Floors(slice, 0, floors, tint, Glass, 0.45f, 0.25f, true, 0.6f);
				var mid = x0 + width / 2;
				var tm = mid / hx;
				Door(new Vector2(mid, sag * (1 - tm * tm) - sag / 2 + hy), new Vector2(2 * sag * tm / hx, 1).normalized, 0.45f, 1.2f, 2.2f);
				RoofGarden(slice, floors * Buildings.FloorHeight + 0.45f, tint, true);
				Plant(new Vector2(x0 + width / 2, sag * (1 - Mathf.Pow((x0 + width / 2) / hx, 2)) - sag / 2), floors * Buildings.FloorHeight + 0.7f, 1);
				var fin = RoundedRect(0.15f, hy + 0.6f, 0.01f, 0, x0, sag * (1 - Mathf.Pow(x0 / hx, 2)) - sag / 2);
				if (u > 0) Prism(fin, 0, floors * Buildings.FloorHeight + 0.8f, tint, tint);
			}
		}

		/// Farmhouses: curved white homes of one or two floors, like the villas but lower and longer
		private void Farmhouse(Buildings.Building b, float hx, float hy, Color tint)
		{
			b.floors = Mathf.Max(b.floors, 2);
			Villa(b, hx, hy, tint);
		}

		/// Barns, sheds and huts: clean barrel-vaulted shells on a low wall
		private void VaultedShed(Buildings.Building b, float hx, float hy, float wall, float rise, Color walls, Color shell, Color ends)
		{
			var poly = RoundedRect(hx, hy, 0.01f, 0);
			Plinth(b, poly);
			Prism(poly, 0, wall, walls);
			Vault(hx, hy, rise, wall, shell, ends, null, 12);
			Prism(RoundedRect(hx * 0.35f, 0.1f, 0.01f, 0, 0, hy), 0, wall + rise * 0.55f, Dark);
			FootBed(poly, hx * 0.4f);
		}

		/// A planted bed along a building's foot: shrubs a pace out from its walls, leaving the doorway at the front
		/// (+y) clear for doorClear either side of the middle
		private void FootBed(List<Vector2> poly, float doorClear)
		{
			var edge = Inset(poly, -1.2f);
			var travelled = 2f;
			for (var k = 0; k < edge.Count; k++)
			{
				var p0 = edge[k];
				var p1 = edge[(k + 1) % edge.Count];
				var length = (p1 - p0).magnitude;
				while (travelled < length)
				{
					var p = Vector2.Lerp(p0, p1, travelled / length);
					travelled += 4;
					if (p.y > 0 && Mathf.Abs(p.x) < doorClear + 1.5f) continue;
					Plant(p, 0, 1);
				}

				travelled -= length;
			}
		}

		private void Boathouse(Buildings.Building b, float hx, float hy)
		{
			var poly = RoundedRect(hx, hy, 0.01f, 0);
			Plinth(b, poly);
			Prism(poly, 0, 2.8f, Wood);
			Vault(hx + 0.4f, hy + 0.4f, 2.4f, 2.8f, White, Wood, null, 10);

			// The jetty: a deck just above the water, out from the front on posts
			var deck = RingSpace.WaterLevel + 0.8f - b.ground;
			var length = b.jetty;
			var jetty = RoundedRect(1.4f, length / 2, 0.01f, 0, 0, hy + length / 2);
			Prism(jetty, deck - 0.25f, deck, Wood, Wood);
			for (var y = hy + 2; y <= hy + length; y += 3)
			{
				foreach (var x in new[] { -1.2f, 1.2f })
				{
					Prism(RoundedRect(0.12f, 0.12f, 0.01f, 0, x, y), deck - 3, deck - 0.25f, Wood);
				}
			}
		}

		private void Silo(Buildings.Building b, float r)
		{
			Plinth(b, Circle(r, 12));
			Frustum(r, r, 0, b.height, 14, White);
			Frustum(r + 0.05f, r + 0.05f, b.height * 0.5f, b.height * 0.5f + 0.4f, 14, Accent);
			FacetDome(r, r * 0.6f, b.height, 14, 3, White, WarmWhite);
			PlantRim(Circle(r, 12), 0, -1.3f, 3.5f, 0);
		}

		/// Greenhouses: glass barrel vaults ribbed in white, on a low white wall
		private void Greenhouse(Buildings.Building b, float hx, float hy)
		{
			var poly = RoundedRect(hx, hy, 0.01f, 0);
			Plinth(b, poly);
			Prism(poly, 0, 0.8f, White, null);
			// Run the vault along the building's length
			var yaw = _x;
			_x = _y;
			_y = -yaw;
			Vault(hy, hx, 3.2f, 0.8f, LightGlass, LightGlass, White, 12);
			_y = _x;
			_x = yaw;
			FootBed(poly, hx * 0.3f);
		}

		/// A hangar: a barrel vault over the floor, its doors facing the pad
		private void Hangar(Buildings.Building b, float hx, float hy)
		{
			Plinth(b, RoundedRect(hx, hy, 0.01f, 0));
			Vault(hx, hy, b.height, 0, White, null, Metal, 14);
			var n = Far ? 7 : 14;
			for (var k = 0; k < n; k++)
			{
				var t0 = Mathf.PI * k / n;
				var t1 = Mathf.PI * (k + 1) / n;
				var x0 = -hx * Mathf.Cos(t0);
				var x1 = -hx * Mathf.Cos(t1);
				var z0 = b.height * Mathf.Sin(t0);
				var z1 = b.height * Mathf.Sin(t1);
				_kit.Triangle(P(x0, -hy, z0), P(x1, -hy, z1), P(0, -hy, 0), -_y, White);
				_kit.Quad(P(x0, hy, z0), P(x1, hy, z1), P(x1 * 0.85f, hy, z1 * 0.85f), P(x0 * 0.85f, hy, z0 * 0.85f), _y, White);
				_kit.Triangle(P(x0 * 0.85f, hy - 1, z0 * 0.85f), P(x1 * 0.85f, hy - 1, z1 * 0.85f), P(0, hy - 1, 0), _y, Dark);
			}

			Frustum(0.3f, 0.3f, b.height * 0.85f, b.height * 0.85f + 0.3f, 8, Accent, Accent, 0, hy);
		}

		/// Utility buildings: a white capsule with a dark window band and a planted roof. Terminals: two glass
		/// floors under a sweeping disc roof.
		private void Depot(Buildings.Building b, float hx, float hy, bool terminal)
		{
			if (terminal)
			{
				var glass = Superellipse(hx, hy, 2.6f, 28);
				Plinth(b, glass);
				FrontDoor(Inset(glass, -0.4f), 0, 3f);
				Floors(glass, 0, b.floors, White, Glass, 0.5f, 0.4f, false, 0);
				var z = b.floors * Buildings.FloorHeight + 0.5f;
				Prism(Superellipse(hx + 5, hy + 6, 2.2f, 32, 0, 2), z, z + 0.5f, White, White, White);
				Terrace(Superellipse(hx * 0.8f, hy * 0.8f, 2.4f, 24), null, z + 0.5f, White, 6);
				return;
			}

			var poly = Capsule(hx, hy, 8);
			Plinth(b, poly);
			Prism(poly, 0, 3.0f, WarmWhite);
			Prism(Inset(poly, -0.05f), 3.0f, 4.0f, DarkGlass);
			Prism(poly, 4.0f, 4.6f, WarmWhite, Garden);
			Prism(RoundedRect(hx * 0.3f, 0.1f, 0.01f, 0, 0, hy), 0, 3.0f, Dark);

			// Shrubs along the green roof's edges
			for (var x = -hx + 3; x <= hx - 3; x += 6)
			{
				foreach (var y in new[] { -hy + 1.5f, hy - 1.5f }) Plant(new Vector2(x, y), 4.6f, 1);
			}
		}

		private void Pavilion(Buildings.Building b, float r)
		{
			Plinth(b, Circle(r, 12));
			Frustum(r, r, 0, 0.4f, 16, Stone, Stone);
			for (var k = 0; k < 8; k++)
			{
				var angle = k * Mathf.PI / 4;
				var c = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (r - 0.8f);
				Frustum(0.25f, 0.25f, 0.4f, 3.6f, 6, White, null, c.x, c.y);
			}

			Frustum(r, r, 3.6f, 4.1f, 16, White, White);
			FacetDome(r * 0.95f, r * 0.55f, 4.1f, 16, 3, White, WarmWhite);
		}

		/// A shelter: a thin curved white canopy on four slender posts over a table
		private void Shelter(float hx, float hy)
		{
			foreach (var x in new[] { -hx + 0.4f, hx - 0.4f })
			{
				foreach (var y in new[] { -hy + 0.4f, hy - 0.4f })
				{
					Frustum(0.08f, 0.08f, 0, 2.4f, 6, White, null, x, y);
				}
			}

			Prism(RoundedRect(hx - 0.6f, 0.5f, 0.3f, 2), 0, 0.75f, Wood, Wood);
			Vault(hx + 0.6f, hy + 0.6f, 0.9f, 2.4f, White, null, null, 8);
		}

		private void Fountain(float r)
		{
			Frustum(r, r, 0, 0.6f, 20, Stone, null);
			Frustum(r - 0.4f, r - 0.4f, 0, 0.6f, 20, Stone, null);
			Cap(Circle(r - 0.4f, 20), 0.45f, _z, Water, false);
			Frustum(0.5f, 0.4f, 0.45f, 1.8f, 8, Stone, Stone);
			Frustum(0.4f, 1.6f, 1.8f, 2.1f, 10, Stone, Water);
			Frustum(0.25f, 0.1f, 2.1f, 2.9f, 6, Stone, Stone);
		}

		// ---------------------------------------------------------------------------------------------------------
		// Landmarks and the machine beneath

		/// A civic hall: a great glass crescent under a sweeping white roof that overhangs its public terrace;
		/// planters along the terrace, a planted roof
		private void CivicHall(Buildings.Building b, float hx, float hy, Color tint)
		{
			var sag = hy * 0.55f;
			var depth = hy * 0.9f;
			var n = 20;
			var hall = Band(hx, depth, sag, n);
			Plinth(b, RoundedRect(hx, hy, 1, 2));
			// The terrace: a broad white plinth in front, a step up from the plaza, planted along its edge
			var terrace = Offset(Band(hx * 1.02f, depth * 0.8f, sag, n), 0, depth * 0.75f);
			Prism(terrace, 0, 0.9f, tint, WarmWhite, null, true);
			for (var x = -hx * 0.85f; x <= hx * 0.85f; x += 7)
			{
				var t = x / hx;
				Plant(new Vector2(x, sag * (1 - t * t) - sag / 2 + depth * 1.05f), 0.9f, 2);
			}

			Floors(hall, 0.9f, b.floors, tint, Glass, 0.6f, 0.2f, true, 0, false);
			foreach (var x in new[] { -hx * 0.3f, 0, hx * 0.3f })
			{
				var tx = x / hx;
				Door(new Vector2(x, sag * (1 - tx * tx) - sag / 2 + depth / 2), new Vector2(2 * sag * tx / hx, 1).normalized, 0.9f, 2.6f, 3.2f);
			}
			var top = 0.9f + b.floors * Buildings.FloorHeight + 0.6f;
			// The sweeping roof: wider and deeper than the hall, overhanging the terrace, on slender columns
			var roof = Offset(Band(hx * 1.12f, depth * 1.7f, sag, n), 0, depth * 0.35f);
			Prism(roof, top + 1.2f, top + 2.0f, tint, Garden, tint, true);
			PlantRim(roof, top + 2.0f, 1.2f, 6, 0.4f);
			for (var x = -hx; x <= hx; x += 8)
			{
				var t = x / hx;
				var y = sag * (1 - t * t) - sag / 2 + depth * 1.1f;
				Frustum(0.25f, 0.25f, 0.9f, top + 1.2f, 8, tint, null, x, y);
			}

			Prism(Offset(Band(hx * 0.9f, depth * 0.6f, sag, n), 0, 0), top, top + 1.2f, DarkGlass, null, null, true);
		}

		/// A school: a low crescent of two floors round a planted courtyard, with a small glass dome over its hall
		private void School(Buildings.Building b, float hx, float hy, Color tint)
		{
			var sag = hy * 0.6f;
			var wing = Band(hx, 9, sag, 14);
			Plinth(b, RoundedRect(hx, hy, 1, 2));
			Floors(wing, 0, 2, tint, Glass, 0.5f, 0.5f, true, 0.9f);
			Door(new Vector2(0, sag / 2 + 4.5f), Vector2.up, 0, 2.4f, 2.6f);
			RoofGarden(wing, 2 * Buildings.FloorHeight + 0.5f, tint, true);
			Frustum(6, 6, 0, 4, 20, Glass, null, 0, -sag / 2 - 6);
			FacetDome(6.3f, 3.5f, 4, 16, 3, LightGlass, tint, 0, -sag / 2 - 6);
			for (var x = -hx * 0.5f; x <= hx * 0.5f; x += 7) Plant(new Vector2(x, sag * 0.8f + 6), 0, 3);
		}

		/// A sports field's stand: a few white steps under a curved canopy, and goals at the field's ends
		private void Stand(Buildings.Building b, float hx, float hy, Color tint)
		{
			// The field itself is the plot (painted by the surface); the stand runs along its back
			for (var k = 0; k < 4; k++) Prism(RoundedRect(hx * 0.4f, 0.6f, 0.01f, 0, 0, -hy + 1.2f + k * 1.2f), 0, 0.45f * (k + 1), tint, tint);
			Vault(hx * 0.42f, 3, 1.4f, 3.2f, tint, null, null, 8, 0, -hy + 3);
			foreach (var end in new[] { -1, 1 })
			{
				var x = end * (hx - 1);
				Frustum(0.06f, 0.06f, 0, 2.4f, 5, White, null, x, -3.6f);
				Frustum(0.06f, 0.06f, 0, 2.4f, 5, White, null, x, 3.6f);
				Prism(RoundedRect(0.06f, 3.6f, 0.01f, 0, x, 0), 2.3f, 2.45f, White, White);
			}
		}

		/// A sculpture: a white arc sweeping up out of the lawn, on a low stone plinth
		private void Sculpture(Buildings.Building b, float r)
		{
			Frustum(r * 0.5f, r * 0.5f, 0, 0.35f, 16, Stone, Stone);
			var height = Range(5, 8);
			var twist = Range(-30, 30) * Mathf.Deg2Rad;
			for (var k = 0; k < 16; k++)
			{
				var t0 = Mathf.PI * k / 16;
				var t1 = Mathf.PI * (k + 1) / 16;
				var p0 = new Vector3(-r * 0.4f * Mathf.Cos(t0), Mathf.Sin(t0 * 2) * 0.6f, height * Mathf.Sin(t0));
				var p1 = new Vector3(-r * 0.4f * Mathf.Cos(t1), Mathf.Sin(t1 * 2) * 0.6f, height * Mathf.Sin(t1));
				var w = 0.35f + 0.25f * Mathf.Sin(t0);
				var c = P(new Vector2((p0.x + p1.x) / 2, (p0.y + p1.y) / 2), (p0.z + p1.z) / 2 + 0.35f);
				var along = (_x * (p1.x - p0.x) + _y * (p1.y - p0.y) + _z * (p1.z - p0.z));
				var side = (_y * Mathf.Cos(twist) + _x * Mathf.Sin(twist) * 0.2f).normalized;
				var thick = Vector3.Cross(along.normalized, side).normalized;
				_kit.Box(c, along * 0.55f, side * w, thick * 0.18f, White);
			}
		}

		/// A lookout tower: four slender white legs leaning in to a round platform with a cyan railing
		private void Lookout(Buildings.Building b, float r)
		{
			var h = b.height > 0 ? b.height : 16;
			Plinth(b, Circle(r, 8));
			for (var k = 0; k < 4; k++)
			{
				var angle = k * Mathf.PI / 2 + Mathf.PI / 4;
				var foot = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * r * 0.9f;
				var headPoint = foot * 0.35f;
				var steps = 6;
				for (var i = 0; i < steps; i++)
				{
					var a0 = Vector2.Lerp(foot, headPoint, (float)i / steps);
					var z0 = h * i / steps;
					Frustum(0.18f, 0.16f, z0, z0 + h / steps + 0.05f, 6, White, null, a0.x, a0.y);
				}
			}

			Frustum(1.0f, 1.0f, 0, h, 10, White);
			Frustum(3.2f, 3.2f, h, h + 0.4f, 16, White, White, 0, 0);
			_dark = true;
			Frustum(3.2f, 3.2f, h + 0.4f, h + 1.4f, 16, Railing);
			_dark = false;
			Frustum(3.25f, 3.25f, h + 1.4f, h + 1.5f, 16, Accent, Accent);
		}

		/// An observatory: a white drum and dome with a dark slit, on the summit
		private void Observatory(Buildings.Building b, float r)
		{
			Plinth(b, Circle(r, 16));
			Frustum(r, r, 0, 4.5f, 20, White);
			Frustum(r * 0.98f, r * 0.98f, 3.2f, 4.2f, 20, DarkGlass);
			FacetDome(r, r * 0.95f, 4.5f, 20, 6, White, WarmWhite);
			_kit.Quad(P(-0.8f, r * 0.2f, 5.5f), P(0.8f, r * 0.2f, 5.5f), P(0.8f, r * 0.75f, 4.5f + r * 0.7f), P(-0.8f, r * 0.75f, 4.5f + r * 0.7f), _y + _z, Dark);
		}

		/// A research station's lab: a white capsule of two floors with a glass band and a small dome
		private void Lab(Buildings.Building b, float hx, float hy, Color tint)
		{
			var poly = Capsule(hx, hy, 8);
			Plinth(b, poly);
			FrontDoor(Inset(poly, -0.4f), 0);
			Floors(poly, 0, 2, tint, Glass, 0.5f, 0.4f, false, 1.0f);
			var z = 2 * Buildings.FloorHeight + 0.5f;
			Terrace(Capsule(hx * 0.9f, hy * 0.85f, 8), null, z, tint, 5);
			FacetDome(hy * 0.5f, hy * 0.35f, z + 0.3f, 12, 3, LightGlass, tint, hx * 0.4f, 0);
		}

		/// A maintenance hatch: a pale rimmed disc in the grass with a cyan ring, a reminder of what lies below
		private void Hatch(float r)
		{
			Frustum(r, r * 0.95f, -0.2f, 0.25f, 16, Metal, Metal);
			Frustum(r * 0.8f, r * 0.8f, 0.25f, 0.3f, 16, Dark, Dark);
			Frustum(r * 0.86f, r * 0.84f, 0.25f, 0.32f, 16, Accent, null);
			for (var k = 0; k < 4; k++)
			{
				var angle = k * Mathf.PI / 4;
				_kit.Box(P(0, 0, 0.33f), Dir(new Vector2(Mathf.Cos(angle), Mathf.Sin(angle))) * r * 0.78f,
					Dir(new Vector2(-Mathf.Sin(angle), Mathf.Cos(angle))) * 0.08f, _z * 0.03f, Metal);
			}
		}

		/// An atmospheric processor: a great white cylinder among the trees, banded with dark louvres, a fan
		/// housing on top, a cyan band, pipes running into the ground
		private void Processor(Buildings.Building b, float r)
		{
			var h = 26f;
			Plinth(b, Circle(r, 16));
			Frustum(r, r, 0, h, 24, White);
			foreach (var z in new[] { 5f, 10f, 15f, 20f })
			{
				Frustum(r + 0.08f, r + 0.08f, z, z + 1.6f, 24, Dark);
			}

			Frustum(r + 0.1f, r + 0.1f, h - 1.6f, h - 1.1f, 24, Accent);
			Frustum(r, r * 0.8f, h, h + 1.2f, 24, White, Dark);
			Frustum(r * 0.6f, r * 0.6f, h + 1.2f, h + 1.5f, 16, Metal, Dark);
			foreach (var side in new[] { -1, 1 })
			{
				_kit.Box(P(side * (r + 2.5f), 0, 0.8f), _x * 2.5f, _y * 0.6f, _z * 0.6f, Metal);
			}
		}

		/// A ventilation structure against the wall: a long low white shell with dark louvres facing the canal
		private void Vent(Buildings.Building b, float hx, float hy)
		{
			var poly = Capsule(hx, hy, 6);
			Plinth(b, poly);
			Prism(poly, 0, 1.2f, White);
			for (var k = 0; k < 6; k++)
			{
				var z = 1.2f + k * 0.55f;
				Prism(Inset(poly, 0.2f + k * 0.35f), z, z + 0.3f, White, null);
				Prism(Inset(poly, 0.35f + k * 0.35f), z + 0.3f, z + 0.55f, Dark, null);
			}

			Prism(Inset(poly, 2.4f), 4.5f, 4.8f, Metal, Dark);
		}

		/// A way underground: a curved glass canopy over a ramp going down into the dark, framed in white
		private void TransitEntrance(Buildings.Building b, float hx, float hy)
		{
			Prism(RoundedRect(hx, hy, 0.5f, 2), -0.1f, 0.3f, White, WarmWhite);
			Prism(RoundedRect(hx - 1.5f, hy - 1.5f, 0.3f, 2), 0.25f, 0.32f, Dark, Dark);
			Vault(hy - 0.8f, hx - 1, 3.2f, 0.3f, LightGlass, null, White, 10);
			Frustum(0.12f, 0.12f, 0.3f, 3.6f, 6, Accent, Accent, hx - 0.6f, hy - 0.6f);
		}

		/// A structural pylon: part of the station's own frame breaking out of the ground by the wall, pale and
		/// ribbed like the axial structures overhead
		private void Pylon(Buildings.Building b, float hx, float hy)
		{
			var h = Range(24, 36);
			var lean = -_y * 0.35f;
			var up = (_z + lean).normalized;
			var pale = new Color(0.74f, 0.75f, 0.77f);
			_kit.Box(P(0, -hy * 0.3f, h / 2 - 2), _x * hx * 0.45f, up * h / 2, Vector3.Cross(up, _x).normalized * hy * 0.3f, pale);
			for (var k = 1; k < 5; k++)
			{
				var z = h * k / 5 - 2;
				_kit.Box(P(0, -hy * 0.3f, z) + lean * z * 0.01f, _x * (hx * 0.47f), up * 0.3f, Vector3.Cross(up, _x).normalized * (hy * 0.32f), Dark);
			}
		}

		/// An environmental monitoring mast: a slim post with a sensor dish, a small panel and a cyan light
		private void Monitor(Buildings.Building b)
		{
			Frustum(0.6f, 0.6f, 0, 0.3f, 8, Stone, Stone);
			Frustum(0.08f, 0.06f, 0.3f, 6.5f, 6, White);
			Frustum(0.02f, 0.9f, 5.2f, 5.6f, 10, White, White, 0.45f, 0);
			_kit.Box(P(-0.5f, 0, 3.2f), _x * 0.45f, _y * 0.02f, _z * 0.35f, DarkGlass);
			Frustum(0.12f, 0.12f, 6.5f, 6.75f, 6, Accent, Accent);
		}

		/// Playground frames: a few low arches and posts in white and cyan
		private void Playground(float hx, float hy)
		{
			Vault(2.2f, 0.15f, 2.2f, 0, White, null, null, 8, -hx * 0.4f, 0);
			Vault(1.6f, 0.15f, 1.6f, 0, Accent, null, null, 8, hx * 0.3f, hy * 0.3f);
			for (var k = 0; k < 4; k++) Frustum(0.12f, 0.12f, 0, 1.2f + k * 0.3f, 6, k % 2 == 0 ? White : Accent, Wood, hx * 0.1f + k * 0.8f, -hy * 0.35f);
		}

		// ---------------------------------------------------------------------------------------------------------
		// Props

		private void Frame(float s, float a, float h, float yaw, int seed)
		{
			var turn = yaw * Mathf.Deg2Rad;
			var along = RingSpace.Along(s);
			_origin = RingSpace.ToLocal(s, a, h);
			_x = along * Mathf.Cos(turn) + Vector3.up * Mathf.Sin(turn);
			_y = along * -Mathf.Sin(turn) + Vector3.up * Mathf.Cos(turn);
			_z = RingSpace.Up(s);
			_rng = new System.Random(seed);
			_faceSeed = seed;
		}

		/// Lamps' lanterns are glass that is always lit at night (lit share 0 passes every window test)
		public static readonly Color Lantern = new(1.0f, 0.93f, 0.78f, 0);

		public void Build(Props.Prop prop)
		{
			Frame(prop.s, prop.a, prop.h, prop.yaw, prop.seed);
			_b = new Buildings.Building { s = prop.s, a = prop.a, yaw = prop.yaw, ground = prop.h };
			_kit.Tint = 0.1f;
			_share = 0.4f;
			_dark = false;
			// Far: street furniture is left out (under a pixel from a kilometre); lamps too, whose glowing discs face
			// down, away from anyone that far across the curve
			if (Far && prop.kind is Props.Kind.Lamp or Props.Kind.Bench or Props.Kind.Bin or Props.Kind.Fingerpost
				    or Props.Kind.Planter or Props.Kind.CafeTable or Props.Kind.PicnicTable or Props.Kind.ShuttleStop) return;
			switch (prop.kind)
			{
				case Props.Kind.Lamp:
					Frustum(0.16f, 0.12f, -0.2f, 0.3f, 8, White);
					Frustum(0.075f, 0.045f, 0.3f, 4.4f, 8, White);
					Frustum(0.08f, 0.08f, 0.9f, 1.0f, 8, Accent);
					Halo(4.4f);
					break;
				case Props.Kind.CafeTable:
					Frustum(0.05f, 0.05f, 0, 0.72f, 6, White);
					Frustum(0.45f, 0.45f, 0.72f, 0.76f, 12, White, White);
					for (var k = 0; k < 3; k++)
					{
						var angle = (k * 120 + Range(-15, 15)) * Mathf.Deg2Rad;
						var c = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 0.8f;
						Frustum(0.2f, 0.2f, 0.42f, 0.46f, 8, Wood, Wood, c.x, c.y);
						Frustum(0.03f, 0.03f, 0, 0.42f, 5, White, null, c.x, c.y);
					}

					if (Range(0, 1) < 0.5f)
					{
						Frustum(0.03f, 0.03f, 0.76f, 2.4f, 5, White);
						Frustum(1.3f, 0.05f, 2.1f, 2.55f, 12, WarmWhite, null);
					}

					break;
				case Props.Kind.ShuttleStop:
					Prism(RoundedRect(1.8f, 0.25f, 0.01f, 0, 0, -0.6f), 0.42f, 0.48f, Wood, Wood, Wood);
					Vault(1.3f, 2.2f, 0.7f, 2.4f, White, null, null, 8, 0, 0);
					Frustum(0.06f, 0.06f, 0, 2.4f, 6, White, null, -2.0f, -0.9f);
					Frustum(0.06f, 0.06f, 0, 2.4f, 6, White, null, 2.0f, -0.9f);
					Frustum(0.07f, 0.07f, 0, 2.8f, 6, White, null, 2.6f, 0.6f);
					_kit.Box(P(2.6f, 0.6f, 2.6f), _x * 0.3f, _y * 0.04f, _z * 0.3f, Accent);
					break;
				case Props.Kind.Pod:
				{
					// A kiosk pod (after the reference): a glass drum under a thick white rim, a small dome
					var drum = Circle(2.2f, 20);
					Frustum(3.0f, 2.9f, -0.2f, 0.25f, 20, Stone, Stone);
					Prism(drum, 0.25f, 2.6f, Glass);
					Door(new Vector2(0, 2.2f), Vector2.up, 0.25f, 1.2f, 2.1f);
					Rim(drum, 2.6f, 0.55f, 0.9f, White, true);
					Frustum(2.0f, 2.0f, 3.15f, 3.3f, 20, Accent);
					FacetDome(1.9f, 0.9f, 3.3f, 16, 3, White, WarmWhite);
					break;
				}
				case Props.Kind.Canopy:
				{
					// A low sweeping white canopy on slender columns, its top planted
					var roof = Band(12, 5.5f, 2.2f, 16);
					_dark = true;
					Prism(roof, 3.6f, 3.95f, White, Garden, White, true);
					_dark = false;
					for (var x = -10f; x <= 10.01f; x += 5)
					{
						var t = x / 12;
						var y = 2.2f * (1 - t * t) - 1.1f;
						Frustum(0.12f, 0.12f, 0, 3.6f, 6, White, null, x, y - 1.8f);
					}

					for (var x = -9f; x <= 9.01f; x += 4.5f)
					{
						var t = x / 12;
						Plant(new Vector2(x, 2.2f * (1 - t * t) - 1.1f), 3.95f, 1);
					}

					break;
				}
				case Props.Kind.Hedge:
					// Far: a plain box
					Prism(RoundedRect(2.9f, 0.45f, 0.35f, Far ? 0 : 2), 0, 0.95f, Hedge, Hedge);
					break;
				case Props.Kind.PicnicTable:
					Prism(RoundedRect(0.9f, 0.4f, 0.1f, 1), 0.72f, 0.78f, Wood, Wood, Wood);
					foreach (var y in new[] { -0.7f, 0.7f }) Prism(RoundedRect(0.9f, 0.15f, 0.05f, 1, 0, y), 0.42f, 0.47f, Wood, Wood, Wood);
					foreach (var x in new[] { -0.7f, 0.7f }) Prism(RoundedRect(0.05f, 0.7f, 0.01f, 0, x, 0), 0, 0.72f, Wood);
					break;
				case Props.Kind.Bench:
					Prism(RoundedRect(0.9f, 0.22f, 0.01f, 0, 0, 0), 0.42f, 0.48f, Wood, Wood, Wood);
					Prism(RoundedRect(0.9f, 0.04f, 0.01f, 0, 0, -0.24f), 0.5f, 0.9f, Wood, Wood);
					foreach (var x in new[] { -0.75f, 0.75f }) Prism(RoundedRect(0.04f, 0.2f, 0.01f, 0, x, 0), 0, 0.42f, Dark);
					break;
				case Props.Kind.Bin:
					Frustum(0.22f, 0.25f, 0, 0.8f, 8, Dark, Slate);
					break;
				case Props.Kind.Planter:
					Prism(RoundedRect(0.9f, 0.9f, 0.2f, 1), 0, 0.6f, White, Garden);
					Prism(RoundedRect(0.5f, 0.5f, 0.2f, 1), 0.6f, 1.3f, Hedge, Hedge);
					break;
				case Props.Kind.Fingerpost:
					Prism(RoundedRect(0.06f, 0.06f, 0.01f, 0), 0, 2.4f, Wood, Wood);
					Prism(RoundedRect(0.45f, 0.02f, 0.01f, 0, 0.4f, 0), 2.0f, 2.2f, Wood, Wood, Wood);
					Prism(RoundedRect(0.02f, 0.4f, 0.01f, 0, 0, 0.35f), 1.7f, 1.9f, Wood, Wood, Wood);
					break;
				case Props.Kind.Rowboat:
					Hull(Range(2.2f, 2.8f), 0.7f, Range(0, 1) < 0.5f ? White : Wood, false);
					break;
				case Props.Kind.Sailboat:
					Hull(Range(3.2f, 4.2f), 1.0f, White, true);
					break;
			}
		}

		/// A modern luminaire: a thin white disc, its underside glowing (always lit at night), a cyan rim
		private void Halo(float z)
		{
			Frustum(0.42f, 0.42f, z, z + 0.07f, 16, White, White);
			Cap(Circle(0.36f, 16), z - 0.01f, -_z, Lantern, false);
			Frustum(0.43f, 0.43f, z + 0.02f, z + 0.05f, 16, Accent);
		}

		private void LanternHead(float z)
		{
			_kit.Quad(P(-0.2f, -0.2f, z), P(0.2f, -0.2f, z), P(0.2f, 0.2f, z), P(-0.2f, 0.2f, z), -_z, Lantern, 0);
			var ring = Circle(0.2f, 6);
			for (var k = 0; k < ring.Count; k++)
			{
				var p0 = ring[k];
				var p1 = ring[(k + 1) % ring.Count];
				var outward = Dir(new Vector2(p1.y - p0.y, -(p1.x - p0.x)));
				_kit.Quad(P(p0, z), P(p1, z), P(p1 * 1.4f, z + 0.45f), P(p0 * 1.4f, z + 0.45f), outward, Lantern, 0);
			}

			Frustum(0.36f, 0.05f, z + 0.45f, z + 0.75f, 6, Dark);
		}

		/// A boat's hull: pointed at the bow (+x), floating with its gunwale above the water; a mast and sail
		private void Hull(float halfLength, float halfBeam, Color colour, bool sail)
		{
			var outline = new List<Vector2>
			{
				new(halfLength, 0),
				new(halfLength * 0.45f, halfBeam),
				new(-halfLength * 0.8f, halfBeam * 0.9f),
				new(-halfLength, halfBeam * 0.6f),
				new(-halfLength, -halfBeam * 0.6f),
				new(-halfLength * 0.8f, -halfBeam * 0.9f),
				new(halfLength * 0.45f, -halfBeam),
			};
			var keel = outline.ConvertAll(p => p * 0.7f);
			for (var k = 0; k < outline.Count; k++)
			{
				var p0 = outline[k];
				var p1 = outline[(k + 1) % outline.Count];
				var k0 = keel[k];
				var k1 = keel[(k + 1) % keel.Count];
				var outward = Dir(new Vector2(p1.y - p0.y, -(p1.x - p0.x))) - _z * 0.5f;
				_kit.Quad(P(k0, -0.3f), P(k1, -0.3f), P(p1, 0.45f), P(p0, 0.45f), outward, colour);
			}

			Cap(outline, 0.3f, _z, Wood, false);
			if (!sail) return;
			Frustum(0.06f, 0.04f, 0.3f, halfLength * 2.2f, 5, White);
			_kit.Triangle(P(0.1f, 0, 0.9f), P(0.1f, 0, halfLength * 2.1f), P(-halfLength * 0.9f, 0, 0.9f), _y, White);
			_kit.Triangle(P(0.1f, 0, 0.9f), P(0.1f, 0, halfLength * 2.1f), P(-halfLength * 0.9f, 0, 0.9f), -_y, White);
		}

		/// Water down a gully: a ribbon over the ground, and foam where it meets the lake
		public void Build(Props.Fall fall)
		{
			var foam = new Color(0.9f, 0.95f, 1f, 0);
			_kit.Sweep(fall.points, -fall.width / 2, fall.width / 2, -0.1f, 0.05f, new Color(0.55f, 0.75f, 0.88f, 0), false);
			var end = fall.points[^1];
			Frame(end.x, end.y, RingSpace.WaterLevel, 0, 1);
			Frustum(fall.width * 0.9f, fall.width * 0.6f, -0.1f, 0.25f, 10, foam, foam);
		}

		/// A glass-sided bridge from the skywalk beside the building across to a door in its real facade: the link is
		/// traced from the skywalk towards the building's axis at door height, against the building's own faces, and
		/// ends where it first meets them (a curved tower's glass, a dome's drum, a tier's edge)
		/// How deep the landing in front of a skywalk link's door is
		private const float LandingDepth = 2.4f;

		private void SkywalkLink(Buildings.Building b)
		{
			var z = b.linkHeight - b.ground;
			var from = RingSpace.ToLocal(b.linkTo.x, b.linkTo.y, b.linkHeight);
			var origin = from + _z * 1.3f;
			var toward = P(0, 0, z + 1.3f) - origin;
			toward -= _z * Vector3.Dot(toward, _z);
			var reach = toward.magnitude;
			var dir = toward / Mathf.Max(reach, 1e-3f);
			var hit = Trace(origin, dir, reach);
			Vector3 end;
			if (hit < reach)
			{
				end = from + dir * hit;
				var local = end - _origin;
				var at = new Vector2(Vector3.Dot(local, _x), Vector3.Dot(local, _y));
				var outward = -new Vector2(Vector3.Dot(dir, _x), Vector3.Dot(dir, _y)).normalized;
				Door(at - outward * 0.1f, outward, z, 1.8f, 2.4f);

				// A landing in front of the door: a deck wider than the bridge, railed in glass at its sides and at the
				// front either side of the bridge, so the way arrives somewhere rather than at a wall. The bridge stops
				// at the landing's front edge
				var side = Vector3.Cross(_z, dir).normalized;
				var deckCentre = end - dir * LandingDepth / 2 - _z * 0.25f;
				_kit.Box(deckCentre, side * 2.3f, _z * 0.25f, dir * (LandingDepth / 2), WarmWhite);
				foreach (var sign in new[] { -1f, 1f })
				{
					var rail = end - dir * LandingDepth / 2 + side * sign * 2.25f + _z * 0.55f;
					_kit.Box(rail, side * 0.05f, _z * 0.55f, dir * (LandingDepth / 2), Glass);
					var front = end - dir * (LandingDepth - 0.05f) + side * sign * 1.9f + _z * 0.55f;
					_kit.Box(front, side * 0.4f, _z * 0.55f, dir * 0.05f, Glass);
				}

				end -= dir * LandingDepth;
			}
			else
			{
				end = RingSpace.ToLocal(b.linkFrom.x, b.linkFrom.y, b.linkHeight);
			}

			var ring = RingSpace.FromLocal(end);
			// From the skywalk's edge, not its middle, so the link's railings don't run across the skywalk
			var start = RingSpace.FromLocal(from + dir * 2.05f);
			var points = new List<Vector3>
			{
				new(start.x, start.y, b.linkHeight),
				new(start.x + RingSpace.Delta(start.x, ring.x), ring.y, b.linkHeight),
			};
			_kit.Sweep(points, -1.5f, 1.5f, -0.5f, 0, WarmWhite, false);
			_kit.Sweep(points, -1.5f, -1.4f, 0, 1.1f, Glass, false);
			_kit.Sweep(points, 1.4f, 1.5f, 0, 1.1f, Glass, false);
		}

		/// Distance along a ray to this building's first face that faces it (Möller-Trumbore), or infinity
		private float Trace(Vector3 origin, Vector3 dir, float maxDistance)
		{
			var best = float.PositiveInfinity;
			var v = _kit.Vertices;
			var t = _kit.Triangles;
			for (var k = _triangleStart; k + 2 < t.Count; k += 3)
			{
				var a = v[t[k]];
				var e1 = v[t[k + 1]] - a;
				var e2 = v[t[k + 2]] - a;
				var normal = Vector3.Cross(e1, e2);
				if (normal.sqrMagnitude < 1e-8f) continue;
				var p = Vector3.Cross(dir, e2);
				var det = Vector3.Dot(e1, p);
				if (Mathf.Abs(det) < 1e-8f) continue;
				var inv = 1 / det;
				var o = origin - a;
				var u = Vector3.Dot(o, p) * inv;
				if (u < 0 || u > 1) continue;
				var q = Vector3.Cross(o, e1);
				var w = Vector3.Dot(dir, q) * inv;
				if (w < 0 || u + w > 1) continue;
				var d = Vector3.Dot(e2, q) * inv;
				if (d > 0.3f && d < best && d < maxDistance) best = d;
			}

			return best;
		}
	}
}
