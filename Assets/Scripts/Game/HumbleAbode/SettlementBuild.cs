using System.Collections.Generic;
using FairWeather;
using UnityEngine;
using Form = FairWeather.Buildings.Form;

namespace HumbleAbode
{
	/// The planet's coarse meshes as arrays, read once on the main thread and shared (read only) by every settlement's
	/// worker thread: what a patch's ground meets at its hole's edge
	public class SettlementCoarse
	{
		public Vector3[] nearVertices, nearNormals, colliderVertices;
		public List<Vector4> nearUvs;
		public int[] nearTriangles, colliderTriangles;
		public float scale;
	}

	/// A plant prototype a settlement can draw: its index in the library, its height at scale 1 and its own transform
	public struct SettlementProto
	{
		public int index;
		public float height;
		public Matrix4x4 model;
	}

	/// One plant to draw: the prototype, its matrix in the planet's own space, and whether it's big enough to cast shadows
	public struct SettlementPlant
	{
		public int proto;
		public Matrix4x4 matrix;
		public bool tree;
	}

	/// What a worker thread makes for one patch: the ground's arrays, the buildings' mesh (in the patch's own local
	/// space: origin at the patch centre on the planet's radius, axes LookRotation(north, up)), lamps and plants
	public class SettlementPatchData
	{
		public SettlementPatch patch;
		public (Vector3[] vertices, Vector3[] normals, Vector4[] tangents, Vector4[] shading, int[] triangles) ground;
		public (Vector3[] vertices, int[] triangles) collider;
		/// The buildings, props and paving in pieces of about KitVertices each (a city's core is too much for one mesh
		/// to be made in a frame), their normals, and the piece being filled now
		public readonly List<MeshKit> kits = new();
		public readonly List<Vector3[]> kitNormals = new();
		public MeshKit kit;
		public readonly List<Vector3> lamps = new();   // local space, where each running lamp's light hangs

		/// A landing pad's own mesh (drawn, but not a mesh collider: it stands on box colliders, flat and simple for
		/// the ship to park on), its boxes (local centre, turn, size), its edge lights (local) and its level
		public MeshKit padKit;
		public readonly List<(Vector3 centre, Quaternion rotation, Vector3 size)> padBoxes = new();
		public readonly List<Vector3> padLights = new();
		public float padLevel;
		public readonly List<SettlementPlant> plants = new();
		public int buildings;
		public Vector3 origin;          // the patch's local origin in the planet's space
		public Quaternion rotation;     // and its turn
	}

	/// The worker-thread half of building a settlement's patch (no Unity objects are touched): the coarse surfaces
	/// sampled, the layout, the grading, the ground's arrays, the buildings, paving and props from Fair Weather's
	/// grammar (in a frame, TownGrammar.Build with an origin and axes), and the plants: the grammar's plantings on
	/// roofs and terraces, and more of them, since the gardens have run wild
	public static class SettlementBuild
	{
		/// The ring frame's handedness (+1 or -1): which way round the grammar's x, y and z go, so a building carried
		/// to the planet isn't mirrored (as PilotTown.Place has it)
		public static float Handed;

		public static SettlementPatchData Build(SettlementPatch p, SettlementCoarse coarse, LandUseMap map, HashSet<int> built,
			float sea, ClimateBand band, int seed, Dictionary<string, SettlementProto> protos)
		{
			var rng = new System.Random(seed);
			var data = new SettlementPatchData { patch = p };
			var g = p.ground;

			// The coarse surfaces the ground meets at its edge
			var area = g.CoarseArea;
			var render = new CoarseSurface(coarse.nearVertices, coarse.nearNormals, coarse.nearUvs, coarse.nearTriangles, p.frame, area);
			var physics = new CoarseSurface(coarse.colliderVertices, System.Array.Empty<Vector3>(), new List<Vector4>(), coarse.colliderTriangles, p.frame, area);
			g.ReadCoarse(render, physics, coarse.scale);

			// Layout, then grading: the square, the ways, the plots
			SettlementLayout.Lay(p, map, built, sea, band, rng);
			if (p.kind == SettlementKind.Pad) data.padLevel = g.Level(Vector2.zero, Vector2.up, Vector2.one * (LandingPads.Radius + 2), 10);
			if (p.hasSquare) g.Level(p.squareCentre, Vector2.up, p.squareHalf, 5);
			foreach (var way in p.ways) way.bed = g.Path(way.line, way.halfWidth, 3, 30);
			foreach (var lot in p.lots)
			{
				lot.level = g.Level(lot.centre, lot.front, lot.half + Vector2.one * 1.5f, 6);
			}

			data.ground = g.RenderData();
			data.collider = g.ColliderData();

			// The buildings' local space
			data.origin = p.frame.Centre * p.frame.Radius;
			data.rotation = Quaternion.LookRotation(p.frame.North, p.frame.Centre);
			var kit = new MeshKit();
			data.kit = kit;
			data.kits.Add(kit);

			foreach (var lot in p.lots)
			{
				if (kit.Count > KitVertices)
				{
					kit = new MeshKit();
					data.kit = kit;
					data.kits.Add(kit);
				}

				var b = lot.building;
				b.s = b.a = b.yaw = b.ground = 0;
				b.plinth = -0.8f;
				var start = kit.Count;
				var grammar = new TownGrammar(kit);
				Frame(p, data, lot.centre, lot.front, lot.level, out var o, out var x, out var y, out var z);
				grammar.Build(b, o, x, y, z);
				Dark(kit, start);
				data.buildings++;
				Plants(data, grammar.FramedPlantings, band, rng, protos);
				Garden(data, lot, band, rng, protos);
			}

			foreach (var prop in p.props)
			{
				var h = g.Height(prop.at.x, prop.at.y);
				var start = kit.Count;
				Frame(p, data, prop.at, prop.front, h, out var o, out var x, out var y, out var z);
				new TownGrammar(kit).Build(new Props.Prop { kind = prop.kind, seed = prop.seed }, o, x, y, z);
				if (!prop.running) Dark(kit, start);
				else data.lamps.Add(o + z * 4.2f);
			}

			if (p.kind == SettlementKind.Pad) PadGeometry(data, rng);
			foreach (var way in p.ways) Paving(data, way, rng, protos);
			if (p.hasSquare) Square(data, rng);
			Meadow(data, rng, protos);
			if (p.kind == SettlementKind.CityPark) Grove(data, band, rng, protos);
			foreach (var piece in data.kits) data.kitNormals.Add(Normals(piece));
			return data;
		}

		/// About how many vertices go in one piece of a patch's buildings mesh (made in one frame on the main thread)
		public const int KitVertices = 30000;

		/// A thing's frame in the patch's local space: standing at a map point at a radius, upright on the radial, its
		/// front towards a map direction
		private static void Frame(SettlementPatch p, SettlementPatchData data, Vector2 at, Vector2 front, float radius,
			out Vector3 origin, out Vector3 x, out Vector3 y, out Vector3 z)
		{
			var toLocal = Quaternion.Inverse(data.rotation);
			var up = p.frame.Direction(at.x, at.y);
			var forward = Vector3.ProjectOnPlane(p.frame.East * front.x + p.frame.North * front.y, up).normalized;
			z = toLocal * up;
			y = toLocal * forward;
			x = Vector3.Cross(y, z) * Handed;
			origin = toLocal * (up * radius - data.origin);
		}

		private static Vector3 Local(SettlementPatch p, SettlementPatchData data, Vector2 at, float radius) =>
			Quaternion.Inverse(data.rotation) * (p.frame.Point(at.x, at.y, radius) - data.origin);

		/// Nobody is home: every window from start on stays dark at night (uv.x over 0.5 never lights)
		private static void Dark(MeshKit kit, int start)
		{
			for (var k = start; k < kit.Uvs.Count; k++) kit.Uvs[k] = new Vector2(1, kit.Uvs[k].y);
		}

		// ------------------------------------------------------------------------------------------------------------
		// Paving, grassing over

		private static readonly Color Paved = new(0.80f, 0.78f, 0.72f);
		private static readonly Color Moss = new(0.52f, 0.60f, 0.38f);
		private static readonly Color Grass = new(0.38f, 0.52f, 0.26f);

		/// A slab's colour where the grass is coming through: clean paving, mossy, or (where it's taken over) not
		/// drawn at all, so the planet's own grass shows through the gap
		private static bool Worn(Vector2 at, System.Random rng, float edge, out Color colour)
		{
			var n = Mathf.PerlinNoise(at.x * 0.09f + 311, at.y * 0.09f + 97) * 0.75f + (float)rng.NextDouble() * 0.25f + edge;
			colour = n < 0.55f ? Paved : n < 0.7f ? Color.Lerp(Paved, Moss, (n - 0.55f) / 0.15f) : Color.Lerp(Moss, Grass, Mathf.Clamp01((n - 0.7f) / 0.1f));
			return n < 0.8f;
		}

		/// A paved way along its bed, in slabs 2 m long split across its width, the grass coming through; tufts on it
		private static void Paving(SettlementPatchData data, SettlementWay way, System.Random rng, Dictionary<string, SettlementProto> protos)
		{
			var p = data.patch;
			var g = p.ground;
			var toLocal = Quaternion.Inverse(data.rotation);
			for (var k = 0; k < way.bed.Count - 1; k++)
			{
				var a = (Vector2)way.bed[k];
				var b = (Vector2)way.bed[k + 1];
				var along = (b - a).normalized;
				if (along.sqrMagnitude < 0.5f) continue;
				var across = new Vector2(-along.y, along.x);
				var up = toLocal * p.frame.Direction(a.x, a.y);
				var strips = way.halfWidth > 2 ? 3 : 2;
				for (var s = 0; s < strips; s++)
				{
					var w0 = -way.halfWidth + 2 * way.halfWidth * s / strips;
					var w1 = -way.halfWidth + 2 * way.halfWidth * (s + 1) / strips;
					var edge = (s == 0 || s == strips - 1) ? 0.12f : 0;
					if (!Worn((a + b) / 2 + across * ((w0 + w1) / 2), rng, edge, out var colour)) continue;
					Vector2 a0 = a + across * w0, a1 = a + across * w1, b0 = b + across * w0, b1 = b + across * w1;
					Slab(data, a0, a1, b1, b0, up, colour);
				}

				// Tufts where the paving has cracked
				if (rng.NextDouble() < 0.25) Tuft(data, a + across * SettlementLayout.Range(rng, -way.halfWidth, way.halfWidth), rng, protos);
			}
		}

		/// A slab: its top a little over the graded ground, its edges down into it
		private static void Slab(SettlementPatchData data, Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, Vector3 up, Color colour)
		{
			var p = data.patch;
			float Top(Vector2 q) => p.ground.Height(q.x, q.y) + 0.08f;
			Vector3 L(Vector2 q, float r) => Local(p, data, q, r);
			var kit = data.kit;
			kit.Quad(L(p0, Top(p0)), L(p1, Top(p1)), L(p2, Top(p2)), L(p3, Top(p3)), up, colour);
			var centre = (p0 + p1 + p2 + p3) / 4;
			foreach (var (a, b) in new[] { (p0, p1), (p1, p2), (p2, p3), (p3, p0) })
			{
				var mid = (a + b) / 2 - centre;
				var outward = Quaternion.Inverse(data.rotation) * (p.frame.East * mid.x + p.frame.North * mid.y);
				kit.Quad(L(a, Top(a)), L(b, Top(b)), L(b, Top(b) - 0.3f), L(a, Top(a) - 0.3f), outward, colour);
			}
		}

		/// The square, in 2 m slabs, the grass coming up between them
		private static void Square(SettlementPatchData data, System.Random rng)
		{
			var p = data.patch;
			var up = Quaternion.Inverse(data.rotation) * p.frame.Centre;
			var h = p.squareHalf;
			for (var x = -h.x; x < h.x - 0.01f; x += 2)
			{
				for (var y = -h.y; y < h.y - 0.01f; y += 2)
				{
					var c = p.squareCentre + new Vector2(x + 1, y + 1);
					var edge = Mathf.Min(h.x - Mathf.Abs(x + 1), h.y - Mathf.Abs(y + 1)) < 2.5f ? 0.1f : 0;
					if (!Worn(c, rng, edge - 0.08f, out var colour)) continue;
					var o = p.squareCentre;
					Slab(data, o + new Vector2(x, y), o + new Vector2(x + 2, y), o + new Vector2(x + 2, y + 2), o + new Vector2(x, y + 2), up, colour);
				}
			}
		}

		// ------------------------------------------------------------------------------------------------------------
		// Plants

		private static string[] Shrubs => new[] { "Bush_1", "Bush_2", "BushBerries_1", "BushBerries_2" };
		private static string[] Tufts => new[] { "Plant_1", "Plant_3", "Plant_4", "Plant_5" };

		private static string[] SmallTrees(ClimateBand band) => band switch
		{
			ClimateBand.Tropical => new[] { "PalmTree_2", "PalmTree_4", "Orange_4" },
			ClimateBand.Warm => new[] { "Orange_4", "Apple_4", "CommonTree_4" },
			_ => new[] { "CommonTree_1@Blossom", "CommonTree_4@Blossom", "Apple_4", "BirchTree_1" },
		};

		private static string[] GardenTrees(ClimateBand band) => band switch
		{
			ClimateBand.Tropical => new[] { "PalmTree_1", "PalmTree_3", "Orange_4", "PalmTree_2" },
			ClimateBand.Warm => new[] { "Orange_4", "Apple_4", "CommonTree_2", "CommonTree_5" },
			_ => new[] { "Apple_4", "CommonTree_2@Blossom", "CommonTree_3", "BirchTree_2", "CommonTree_5" },
		};

		/// The grammar's plantings on a building (roof rims, terraces, beds at its foot), all of them grown up
		private static void Plants(SettlementPatchData data, List<Vector4> spots, ClimateBand band, System.Random rng,
			Dictionary<string, SettlementProto> protos)
		{
			foreach (var spot in spots)
			{
				var local = new Vector3(spot.x, spot.y, spot.z);
				var size = spot.w;
				// Gardens run wild: every spot planted, some twice
				var names = size >= 3 ? GardenTrees(band) : size >= 2 ? SmallTrees(band) : Shrubs;
				var height = size >= 3 ? SettlementLayout.Range(rng, 5, 8) : size >= 2 ? SettlementLayout.Range(rng, 2.5f, 4.5f) : SettlementLayout.Range(rng, 0.9f, 1.8f);
				Add(data, names[rng.Next(names.Length)], local, height, rng, protos, size >= 2);
				if (rng.NextDouble() < 0.4)
				{
					// Local x and z lie along the ground (y is the patch's up)
					var off = new Vector3(SettlementLayout.Range(rng, -0.8f, 0.8f), 0, SettlementLayout.Range(rng, -0.8f, 0.8f));
					Add(data, Tufts[rng.Next(Tufts.Length)], local + off, SettlementLayout.Range(rng, 0.6f, 1.2f), rng, protos, false);
				}
			}
		}

		/// A garden gone wild behind a house and along its sides: shrubs, tall grass and a fruit tree or two
		private static void Garden(SettlementPatchData data, SettlementLot lot, ClimateBand band, System.Random rng, Dictionary<string, SettlementProto> protos)
		{
			if (lot.building.form is Form.Fountain or Form.Pavilion or Form.CivicHall or Form.Dome) return;
			var p = data.patch;
			var side = lot.Side;
			// Behind: from the back wall to the garden's end
			var back = lot.centre - lot.front * (lot.half.y + lot.garden / 2 + 0.5f);
			var area = lot.half.x * 2 * lot.garden;
			var shrubs = Mathf.RoundToInt(area / 14);
			for (var k = 0; k < shrubs; k++)
			{
				var at = back + side * SettlementLayout.Range(rng, -lot.half.x, lot.half.x) + lot.front * SettlementLayout.Range(rng, -lot.garden / 2 + 0.5f, lot.garden / 2 - 0.5f);
				var tuft = rng.NextDouble() < 0.5;
				Add(data, tuft ? Tufts[rng.Next(Tufts.Length)] : Shrubs[rng.Next(Shrubs.Length)], Ground(p, data, at),
					tuft ? SettlementLayout.Range(rng, 0.6f, 1.3f) : SettlementLayout.Range(rng, 1.0f, 2.2f), rng, protos, false);
			}

			var trees = lot.garden > 8 ? 1 + rng.Next(2) : rng.Next(2);
			var names = GardenTrees(band);
			for (var k = 0; k < trees; k++)
			{
				var at = back + side * SettlementLayout.Range(rng, -lot.half.x + 2, lot.half.x - 2) + lot.front * SettlementLayout.Range(rng, -lot.garden / 4, lot.garden / 4);
				Add(data, names[rng.Next(names.Length)], Ground(p, data, at), SettlementLayout.Range(rng, 4, 7.5f), rng, protos, true);
			}

			// Along the front: a bed of shrubs gone leggy
			for (var x = -lot.half.x + 1; x < lot.half.x - 1; x += SettlementLayout.Range(rng, 2, 4))
			{
				if (rng.NextDouble() < 0.35) continue;
				var at = lot.centre + side * x + lot.front * (lot.half.y + 1.1f);
				Add(data, Shrubs[rng.Next(Shrubs.Length)], Ground(p, data, at), SettlementLayout.Range(rng, 0.7f, 1.4f), rng, protos, false);
			}
		}

		/// The lawns gone to meadow: tall grass and flowers scattered over the patch's own ground, off the paths,
		/// the square and the buildings (the wild grows its trees and bushes round the patch, not in it)
		private static void Meadow(SettlementPatchData data, System.Random rng, Dictionary<string, SettlementProto> protos)
		{
			var p = data.patch;
			var inner = p.ground.Inner;
			var count = Mathf.RoundToInt(inner.width * inner.height / 60);
			for (var k = 0; k < count; k++)
			{
				var at = new Vector2(SettlementLayout.Range(rng, inner.xMin, inner.xMax), SettlementLayout.Range(rng, inner.yMin, inner.yMax));
				if (SettlementLayout.Blocked(p, at, 1)) continue;
				if (p.kind == SettlementKind.Pad && at.magnitude < LandingPads.Radius + 1.5f) continue;
				if (p.hasSquare && Mathf.Abs(at.x - p.squareCentre.x) < p.squareHalf.x + 1 && Mathf.Abs(at.y - p.squareCentre.y) < p.squareHalf.y + 1) continue;
				var onWay = false;
				foreach (var way in p.ways)
				{
					foreach (var b in way.bed)
					{
						if (((Vector2)b - at).sqrMagnitude < (way.halfWidth + 0.8f) * (way.halfWidth + 0.8f))
						{
							onWay = true;
							break;
						}
					}

					if (onWay) break;
				}

				if (onWay || p.ground.TrueHeight(at.x, at.y) < p.frame.Radius + 1) continue;
				Add(data, Tufts[rng.Next(Tufts.Length)], Local(p, data, at, p.ground.Height(at.x, at.y) - 0.05f), SettlementLayout.Range(rng, 0.5f, 1.4f), rng, protos, false);
			}
		}

		// ------------------------------------------------------------------------------------------------------------
		// A landing pad

		private static readonly Color PadWhite = new(0.93f, 0.92f, 0.88f);
		private static readonly Color PadBlue = new(0.22f, 0.42f, 0.70f);

		/// A round pad on the levelled ground: a white deck in rings of slabs (some greening at the seams), blue
		/// markings (a ring, a centre disc, four dashes pointing the way to the place), a rim down into the ground, eight
		/// edge fittings with glass tops (four with real lights), and two turned boxes for its collider
		private static void PadGeometry(SettlementPatchData data, System.Random rng)
		{
			var p = data.patch;
			var kit = new MeshKit();
			data.padKit = kit;
			Frame(p, data, Vector2.zero, Vector2.up, data.padLevel, out var o, out var x, out var y, out var z);
			var top = LandingPads.Top;
			Vector3 P(float r, float a, float h) => o + (x * Mathf.Cos(a) + y * Mathf.Sin(a)) * r + z * h;
			const int segments = 48;
			var radii = new[] { 0f, 3f, 5.2f, 9.5f, 11f, 12f, LandingPads.Radius };
			for (var s = 0; s < segments; s++)
			{
				float a0 = s * 2 * Mathf.PI / segments, a1 = (s + 1) * 2 * Mathf.PI / segments;
				for (var ring = 0; ring < radii.Length - 1; ring++)
				{
					float r0 = radii[ring], r1 = radii[ring + 1];
					var colour = ring == 0 || ring == 4 ? PadBlue : PadWhite;
					// Four dashes pointing along the axes (+y: the way to the place)
					if (ring == 2 && s % 12 == 0) colour = PadBlue;
					// Weathered: the odd slab greening at its seams, the markings faded
					var n = Mathf.PerlinNoise(s * 0.37f + 11, ring * 1.3f + 5) * 0.7f + (float)rng.NextDouble() * 0.3f;
					if (colour == PadWhite && n > 0.62f) colour = Color.Lerp(PadWhite, new Color(0.62f, 0.68f, 0.50f), (n - 0.62f) * 2.2f);
					if (colour == PadBlue) colour = Color.Lerp(PadBlue, PadWhite, n * 0.25f);
					if (r0 <= 0) kit.Triangle(P(0, 0, top), P(r1, a0, top), P(r1, a1, top), z, colour);
					else kit.Quad(P(r0, a0, top), P(r1, a0, top), P(r1, a1, top), P(r0, a1, top), z, colour);
				}

				// The rim, down into the ground
				var outward = x * Mathf.Cos((a0 + a1) / 2) + y * Mathf.Sin((a0 + a1) / 2);
				kit.Quad(P(LandingPads.Radius, a0, top), P(LandingPads.Radius, a1, top), P(LandingPads.Radius, a1, -0.5f), P(LandingPads.Radius, a0, -0.5f), outward, PadWhite);
			}

			// Edge fittings: a low white post with a glass top that lights at night (cool light, like transit's)
			for (var k = 0; k < 8; k++)
			{
				var a = (k + 0.5f) * Mathf.PI / 4;
				var at = P(LandingPads.Radius - 0.6f, a, top);
				var radial = x * Mathf.Cos(a) + y * Mathf.Sin(a);
				var side = Vector3.Cross(z, radial);
				kit.Tint = 0;
				kit.Box(at + z * 0.12f, radial * 0.18f, side * 0.18f, z * 0.12f, PadWhite, false, 1);
				kit.Tint = 0.9f;
				kit.Box(at + z * 0.32f, radial * 0.14f, side * 0.14f, z * 0.08f, TownGrammar.Lantern, true, 0);
				kit.Tint = 0;
				if (k % 2 == 0) data.padLights.Add(at + z * 0.6f);
			}

			// The collider: two squares turned 45 degrees to each other, their tops at the deck (an octagon inside the disc)
			var side2 = LandingPads.Radius * Mathf.Sqrt(2);
			var centre = o + z * (top - 0.35f);
			var turn = Quaternion.LookRotation(y, z);
			data.padBoxes.Add((centre, turn, new Vector3(side2, 0.7f, side2)));
			data.padBoxes.Add((centre, Quaternion.AngleAxis(45, z) * turn, new Vector3(side2, 0.7f, side2)));
		}

		/// A park's grove: trees over the open ground, off the paths and the pavilions, in clumps
		private static void Grove(SettlementPatchData data, ClimateBand band, System.Random rng, Dictionary<string, SettlementProto> protos)
		{
			var p = data.patch;
			var inner = p.ground.Inner;
			var names = GardenTrees(band);
			var count = Mathf.RoundToInt(inner.width * inner.height / 160);
			for (var k = 0; k < count; k++)
			{
				var at = new Vector2(SettlementLayout.Range(rng, inner.xMin, inner.xMax), SettlementLayout.Range(rng, inner.yMin, inner.yMax));
				// Clumps: a noise thins the open glades
				if (Mathf.PerlinNoise(at.x * 0.02f + 51, at.y * 0.02f + 13) < 0.45f) continue;
				if (SettlementLayout.Blocked(p, at, 4)) continue;
				var clear = true;
				foreach (var way in p.ways)
				{
					foreach (var b in way.bed)
					{
						if (((Vector2)b - at).sqrMagnitude < (way.halfWidth + 3) * (way.halfWidth + 3))
						{
							clear = false;
							break;
						}
					}

					if (!clear) break;
				}

				if (!clear || p.ground.TrueHeight(at.x, at.y) < p.frame.Radius + 1) continue;
				Add(data, names[rng.Next(names.Length)], Ground(p, data, at), SettlementLayout.Range(rng, 5, 9), rng, protos, true);
			}
		}

		private static void Tuft(SettlementPatchData data, Vector2 at, System.Random rng, Dictionary<string, SettlementProto> protos)
		{
			var local = Local(data.patch, data, at, data.patch.ground.Height(at.x, at.y) + 0.05f);
			Add(data, Tufts[rng.Next(Tufts.Length)], local, SettlementLayout.Range(rng, 0.4f, 0.9f), rng, protos, false);
		}

		private static Vector3 Ground(SettlementPatch p, SettlementPatchData data, Vector2 at) =>
			Local(p, data, at, p.ground.Height(at.x, at.y) - 0.1f);

		/// A plant at a point in the patch's local space, upright on the radial, turned at random, sized to a height
		private static void Add(SettlementPatchData data, string name, Vector3 local, float height, System.Random rng,
			Dictionary<string, SettlementProto> protos, bool tree)
		{
			var yaw = SettlementLayout.Range(rng, 0, 360);
			if (!protos.TryGetValue(name, out var proto)) return;
			var planet = data.origin + data.rotation * local;
			var up = planet.normalized;
			var rotation = Quaternion.AngleAxis(yaw, up) * Quaternion.FromToRotation(Vector3.up, up);
			var matrix = Matrix4x4.TRS(planet, rotation, Vector3.one * (height / proto.height)) * proto.model;
			data.plants.Add(new SettlementPlant { proto = proto.index, matrix = matrix, tree = tree });
		}

		/// Flat normals for the kit's faces (what Mesh.RecalculateNormals gives: the kit's faces share no vertices),
		/// made here so the main thread doesn't have to
		private static Vector3[] Normals(MeshKit kit)
		{
			var normals = new Vector3[kit.Vertices.Count];
			var t = kit.Triangles;
			var v = kit.Vertices;
			for (var k = 0; k < t.Count; k += 3)
			{
				var n = Vector3.Cross(v[t[k + 1]] - v[t[k]], v[t[k + 2]] - v[t[k]]);
				normals[t[k]] += n;
				normals[t[k + 1]] += n;
				normals[t[k + 2]] += n;
			}

			for (var k = 0; k < normals.Length; k++) normals[k] = normals[k].normalized;
			return normals;
		}
	}
}
