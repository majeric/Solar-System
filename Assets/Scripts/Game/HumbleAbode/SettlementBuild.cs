using System.Collections.Generic;
using FairWeather;
using UnityEngine;
using Form = FairWeather.Buildings.Form;
using Random = System.Random;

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

		/// The landing pad, if the patch has one (the baked Landing Pad graph, LandingPadKit): its frame in the local
		/// space (origin on the graded ground at its centre, turned so +z faces the settlement) and its graded level
		/// (radius, m), 0 if none
		public Vector3 padOrigin;
		public Quaternion padRotation;
		public float padLevel;

		/// The hero building on its own mesh (its name and normals), or null
		public MeshKit heroKit;
		public string heroName;
		public Vector3[] heroNormals;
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
			float sea, ClimateBand band, int seed, Dictionary<string, SettlementProto> protos, WildBand wild)
		{
			Random rng = new Random(seed);
			SettlementPatchData data = new SettlementPatchData { patch = p };
			PatchGround g = p.ground;

			// The coarse surfaces the ground meets at its edge
			Rect area = g.CoarseArea;
			CoarseSurface render = new CoarseSurface(coarse.nearVertices, coarse.nearNormals, coarse.nearUvs, coarse.nearTriangles, p.frame, area);
			CoarseSurface physics = new CoarseSurface(coarse.colliderVertices, System.Array.Empty<Vector3>(), new List<Vector4>(), coarse.colliderTriangles, p.frame, area);
			g.ReadCoarse(render, physics, coarse.scale);

			// Layout, then grading: the square, the ways, the plots
			SettlementLayout.Lay(p, map, built, sea, band, rng);
			if (p.hasSquare)
			{
				g.Level(p.squareCentre, Vector2.up, p.squareHalf, 5);
			}
			foreach (SettlementWay way in p.ways)
			{
				way.bed = g.Path(way.line, way.halfWidth, 3, 30);
			}
			foreach (SettlementLot lot in p.lots)
			{
				lot.level = g.Level(lot.centre, lot.front, lot.half + Vector2.one * 1.5f, 6);
			}

			// The pad last, so it stays dead flat where the ways run up to it
			if (p.hasPad)
			{
				data.padLevel = g.Level(p.padAt, p.padFacing, Vector2.one * (LandingPads.Radius + LandingPads.Apron), 10);
			}

			data.ground = g.RenderData();
			data.collider = g.ColliderData();

			// The buildings' local space
			data.origin = p.frame.Centre * p.frame.Radius;
			data.rotation = Quaternion.LookRotation(p.frame.North, p.frame.Centre);
			MeshKit kit = new MeshKit();
			data.kit = kit;
			data.kits.Add(kit);

			foreach (SettlementLot lot in p.lots)
			{
				if (kit.Count > KitVertices)
				{
					kit = new MeshKit();
					data.kit = kit;
					data.kits.Add(kit);
				}

				Buildings.Building b = lot.building;
				b.s = b.a = b.yaw = b.ground = 0;
				b.plinth = -0.8f;
				// The hero on a mesh of its own, so it's named in the hierarchy
				MeshKit into = kit;
				if (lot.hero)
				{
					data.heroKit ??= new MeshKit();
					data.heroName = lot.heroName;
					into = data.heroKit;
				}
				int start = into.Count;
				TownGrammar grammar = new TownGrammar(into);
				Frame(p, data, lot.centre, lot.front, lot.level, out Vector3 o, out Vector3 x, out Vector3 y, out Vector3 z);
				grammar.Build(b, o, x, y, z);
				Dark(into, start);
				data.buildings++;
				Plants(data, grammar.FramedPlantings, band, rng, protos);
				Garden(data, lot, band, rng, protos);
			}

			foreach (SettlementProp prop in p.props)
			{
				float h = g.Height(prop.at.x, prop.at.y);
				int start = kit.Count;
				Frame(p, data, prop.at, prop.front, h, out Vector3 o, out Vector3 x, out Vector3 y, out Vector3 z);
				new TownGrammar(kit).Build(new Props.Prop { kind = prop.kind, seed = prop.seed }, o, x, y, z);
				if (!prop.running)
				{
					Dark(kit, start);
				}
				else
				{
					data.lamps.Add(o + z * 4.2f);
				}
			}

			if (p.hasPad)
			{
				Frame(p, data, p.padAt, p.padFacing, data.padLevel, out Vector3 o, out _, out Vector3 y, out Vector3 z);
				data.padOrigin = o;
				data.padRotation = Quaternion.LookRotation(y, z);
			}
			foreach (SettlementWay way in p.ways)
			{
				Paving(data, way, rng, protos);
			}
			if (p.hasSquare)
			{
				Square(data, rng);
			}
			Meadow(data, rng, protos);
			if (p.kind == SettlementKind.CityPark)
			{
				Grove(data, band, rng, protos);
			}
			EdgeWoods(data, wild, rng, protos);
			foreach (MeshKit piece in data.kits)
			{
				data.kitNormals.Add(Normals(piece));
			}
			if (data.heroKit != null)
			{
				data.heroNormals = Normals(data.heroKit);
			}
			return data;
		}

		/// About how many vertices go in one piece of a patch's buildings mesh (made in one frame on the main thread)
		public const int KitVertices = 30000;

		/// A thing's frame in the patch's local space: standing at a map point at a radius, upright on the radial, its
		/// front towards a map direction
		private static void Frame(SettlementPatch p, SettlementPatchData data, Vector2 at, Vector2 front, float radius,
			out Vector3 origin, out Vector3 x, out Vector3 y, out Vector3 z)
		{
			Quaternion toLocal = Quaternion.Inverse(data.rotation);
			Vector3 up = p.frame.Direction(at.x, at.y);
			Vector3 forward = Vector3.ProjectOnPlane(p.frame.East * front.x + p.frame.North * front.y, up).normalized;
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
			for (int k = start; k < kit.Uvs.Count; k++)
			{
				kit.Uvs[k] = new Vector2(1, kit.Uvs[k].y);
			}
		}

		// ------------------------------------------------------------------------------------------------------------
		// Paving, grassing over

		private static readonly Color Paved = new(0.80f, 0.78f, 0.72f);
		private static readonly Color Moss = new(0.52f, 0.60f, 0.38f);
		private static readonly Color Grass = new(0.38f, 0.52f, 0.26f);

		/// A slab's colour where the grass is coming through: clean paving, mossy, or (where it's taken over) not
		/// drawn at all, so the planet's own grass shows through the gap
		private static bool Worn(Vector2 at, Random rng, float edge, out Color colour)
		{
			float n = Mathf.PerlinNoise(at.x * 0.09f + 311, at.y * 0.09f + 97) * 0.75f + (float)rng.NextDouble() * 0.25f + edge;
			colour = n < 0.55f ? Paved : n < 0.7f ? Color.Lerp(Paved, Moss, (n - 0.55f) / 0.15f) : Color.Lerp(Moss, Grass, Mathf.Clamp01((n - 0.7f) / 0.1f));
			return n < 0.8f;
		}

		/// A paved way along its bed, in slabs 2 m long split across its width, the grass coming through; tufts on it
		private static void Paving(SettlementPatchData data, SettlementWay way, Random rng, Dictionary<string, SettlementProto> protos)
		{
			SettlementPatch p = data.patch;
			Quaternion toLocal = Quaternion.Inverse(data.rotation);
			for (int k = 0; k < way.bed.Count - 1; k++)
			{
				Vector2 a = way.bed[k];
				Vector2 b = way.bed[k + 1];
				Vector2 along = (b - a).normalized;
				if (along.sqrMagnitude < 0.5f)
				{
					continue;
				}
				Vector2 across = new Vector2(-along.y, along.x);
				Vector3 up = toLocal * p.frame.Direction(a.x, a.y);
				int strips = way.halfWidth > 2 ? 3 : 2;
				for (int s = 0; s < strips; s++)
				{
					float w0 = -way.halfWidth + 2 * way.halfWidth * s / strips;
					float w1 = -way.halfWidth + 2 * way.halfWidth * (s + 1) / strips;
					float edge = (s == 0 || s == strips - 1) ? 0.12f : 0;
					if (!Worn((a + b) / 2 + across * ((w0 + w1) / 2), rng, edge, out Color colour))
					{
						continue;
					}
					Vector2 a0 = a + across * w0, a1 = a + across * w1, b0 = b + across * w0, b1 = b + across * w1;
					Slab(data, a0, a1, b1, b0, up, colour);
				}

				// Tufts where the paving has cracked
				if (rng.NextDouble() < 0.25)
				{
					Tuft(data, a + across * SettlementLayout.Range(rng, -way.halfWidth, way.halfWidth), rng, protos);
				}
			}
		}

		/// A slab: its top a little over the graded ground, its edges down into it
		private static void Slab(SettlementPatchData data, Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, Vector3 up, Color colour)
		{
			SettlementPatch p = data.patch;
			float Top(Vector2 q) => p.ground.Height(q.x, q.y) + 0.08f;
			Vector3 L(Vector2 q, float r) => Local(p, data, q, r);
			MeshKit kit = data.kit;
			kit.Quad(L(p0, Top(p0)), L(p1, Top(p1)), L(p2, Top(p2)), L(p3, Top(p3)), up, colour);
			Vector2 centre = (p0 + p1 + p2 + p3) / 4;
			foreach ((Vector2 a, Vector2 b) in new[] { (p0, p1), (p1, p2), (p2, p3), (p3, p0) })
			{
				Vector2 mid = (a + b) / 2 - centre;
				Vector3 outward = Quaternion.Inverse(data.rotation) * (p.frame.East * mid.x + p.frame.North * mid.y);
				kit.Quad(L(a, Top(a)), L(b, Top(b)), L(b, Top(b) - 0.3f), L(a, Top(a) - 0.3f), outward, colour);
			}
		}

		/// The square, in 2 m slabs, the grass coming up between them
		private static void Square(SettlementPatchData data, Random rng)
		{
			SettlementPatch p = data.patch;
			Vector3 up = Quaternion.Inverse(data.rotation) * p.frame.Centre;
			Vector2 h = p.squareHalf;
			for (float x = -h.x; x < h.x - 0.01f; x += 2)
			{
				for (float y = -h.y; y < h.y - 0.01f; y += 2)
				{
					Vector2 c = p.squareCentre + new Vector2(x + 1, y + 1);
					float edge = Mathf.Min(h.x - Mathf.Abs(x + 1), h.y - Mathf.Abs(y + 1)) < 2.5f ? 0.1f : 0;
					if (!Worn(c, rng, edge - 0.08f, out Color colour))
					{
						continue;
					}
					Vector2 o = p.squareCentre;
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
		private static void Plants(SettlementPatchData data, List<Vector4> spots, ClimateBand band, Random rng,
			Dictionary<string, SettlementProto> protos)
		{
			foreach (Vector4 spot in spots)
			{
				Vector3 local = new Vector3(spot.x, spot.y, spot.z);
				float size = spot.w;
				// Gardens run wild: every spot planted, some twice
				string[] names = size >= 3 ? GardenTrees(band) : size >= 2 ? SmallTrees(band) : Shrubs;
				float height = size >= 3 ? SettlementLayout.Range(rng, 5, 8) : size >= 2 ? SettlementLayout.Range(rng, 2.5f, 4.5f) : SettlementLayout.Range(rng, 0.9f, 1.8f);
				Add(data, names[rng.Next(names.Length)], local, height, rng, protos, size >= 2);
				if (rng.NextDouble() < 0.4)
				{
					// Local x and z lie along the ground (y is the patch's up)
					Vector3 off = new Vector3(SettlementLayout.Range(rng, -0.8f, 0.8f), 0, SettlementLayout.Range(rng, -0.8f, 0.8f));
					Add(data, Tufts[rng.Next(Tufts.Length)], local + off, SettlementLayout.Range(rng, 0.6f, 1.2f), rng, protos, false);
				}
			}
		}

		/// A garden gone wild behind a house and along its sides: shrubs, tall grass and a fruit tree or two
		private static void Garden(SettlementPatchData data, SettlementLot lot, ClimateBand band, Random rng, Dictionary<string, SettlementProto> protos)
		{
			if (lot.building.form is Form.Fountain or Form.Pavilion or Form.CivicHall or Form.Dome)
			{
				return;
			}
			SettlementPatch p = data.patch;
			Vector2 side = lot.Side;
			// Behind: from the back wall to the garden's end
			Vector2 back = lot.centre - lot.front * (lot.half.y + lot.garden / 2 + 0.5f);
			float area = lot.half.x * 2 * lot.garden;
			int shrubs = Mathf.RoundToInt(area / 14);
			for (int k = 0; k < shrubs; k++)
			{
				Vector2 at = back + side * SettlementLayout.Range(rng, -lot.half.x, lot.half.x) + lot.front * SettlementLayout.Range(rng, -lot.garden / 2 + 0.5f, lot.garden / 2 - 0.5f);
				bool tuft = rng.NextDouble() < 0.5;
				Add(data, tuft ? Tufts[rng.Next(Tufts.Length)] : Shrubs[rng.Next(Shrubs.Length)], Ground(p, data, at),
					tuft ? SettlementLayout.Range(rng, 0.6f, 1.3f) : SettlementLayout.Range(rng, 1.0f, 2.2f), rng, protos, false);
			}

			int trees = lot.garden > 8 ? 1 + rng.Next(2) : rng.Next(2);
			string[] names = GardenTrees(band);
			for (int k = 0; k < trees; k++)
			{
				Vector2 at = back + side * SettlementLayout.Range(rng, -lot.half.x + 2, lot.half.x - 2) + lot.front * SettlementLayout.Range(rng, -lot.garden / 4, lot.garden / 4);
				Add(data, names[rng.Next(names.Length)], Ground(p, data, at), SettlementLayout.Range(rng, 4, 7.5f), rng, protos, true);
			}

			// Along the front: a bed of shrubs gone leggy
			for (float x = -lot.half.x + 1; x < lot.half.x - 1; x += SettlementLayout.Range(rng, 2, 4))
			{
				if (rng.NextDouble() < 0.35)
				{
					continue;
				}
				Vector2 at = lot.centre + side * x + lot.front * (lot.half.y + 1.1f);
				Add(data, Shrubs[rng.Next(Shrubs.Length)], Ground(p, data, at), SettlementLayout.Range(rng, 0.7f, 1.4f), rng, protos, false);
			}
		}

		/// The lawns gone to meadow: tall grass and flowers scattered over the patch's own ground, off the paths,
		/// the square and the buildings (the wild grows its trees and bushes round the patch, not in it)
		private static void Meadow(SettlementPatchData data, Random rng, Dictionary<string, SettlementProto> protos)
		{
			SettlementPatch p = data.patch;
			Rect inner = p.ground.Inner;
			int count = Mathf.RoundToInt(inner.width * inner.height / 60);
			for (int k = 0; k < count; k++)
			{
				Vector2 at = new Vector2(SettlementLayout.Range(rng, inner.xMin, inner.xMax), SettlementLayout.Range(rng, inner.yMin, inner.yMax));
				if (SettlementLayout.Blocked(p, at, 1))
				{
					continue;
				}
				if (p.OnPad(at, 1.5f))
				{
					continue;
				}
				if (p.hasSquare && Mathf.Abs(at.x - p.squareCentre.x) < p.squareHalf.x + 1 && Mathf.Abs(at.y - p.squareCentre.y) < p.squareHalf.y + 1)
				{
					continue;
				}
				bool onWay = false;
				foreach (SettlementWay way in p.ways)
				{
					foreach (Vector3 b in way.bed)
					{
						if (((Vector2)b - at).sqrMagnitude < (way.halfWidth + 0.8f) * (way.halfWidth + 0.8f))
						{
							onWay = true;
							break;
						}
					}

					if (onWay)
					{
						break;
					}
				}

				if (onWay || p.ground.TrueHeight(at.x, at.y) < p.frame.Radius + 1)
				{
					continue;
				}
				Add(data, Tufts[rng.Next(Tufts.Length)], Local(p, data, at, p.ground.Height(at.x, at.y) - 0.05f), SettlementLayout.Range(rng, 0.5f, 1.4f), rng, protos, false);
			}
		}

		// ------------------------------------------------------------------------------------------------------------
		// The wild taking the edges back

		/// How far from the nearest building or way the wild is as thick as it gets (m): it thins in to there from
		/// the open, the edge wobbling by a noise (Wobble m) so no straight line or rectangle shows
		public const float Creep = 45, Wobble = 30;

		/// The edge plants' grid (m) and the share of them that are trees (the rest thickets): a village's edge woods
		/// came to 1,000 trees and 2.4M triangles at 6 m and two thirds trees (2026-10-08), over the 3M budget alone
		public const float Spacing = 9, TreeShare = 0.45f;

		/// The wild taking the settlement's edges back: young trees and thickets of the band's own wild plants (the
		/// ones in the woods round it) on the patch's own ground wherever nothing is built, thickest far from the
		/// buildings and ways (where they meet the wild outside the patch), thinning towards the houses; off the ways,
		/// the plots and the pad
		private static void EdgeWoods(SettlementPatchData data, WildBand wild, Random rng, Dictionary<string, SettlementProto> protos)
		{
			if (wild == null)
			{
				return;
			}
			SettlementPatch p = data.patch;
			List<WildPlant> trees = wild.plants.FindAll(x => x.kind == WildKind.Tree && !x.IsStandIn);
			List<WildPlant> bushes = wild.plants.FindAll(x => x.kind == WildKind.Bush && !x.IsStandIn);
			if (trees.Count == 0)
			{
				return;
			}
			Rect hole = p.hole;
			// A plant every Spacing m or so where it's wildest, thinned towards the houses and in clumps by a noise
			for (float x = hole.xMin + 3; x < hole.xMax - 3; x += Spacing)
			{
				for (float y = hole.yMin + 3; y < hole.yMax - 3; y += Spacing)
				{
					Vector2 at = new Vector2(x + SettlementLayout.Range(rng, -0.4f, 0.4f) * Spacing, y + SettlementLayout.Range(rng, -0.4f, 0.4f) * Spacing);
					float fromBuilt = FromBuilt(p, at) + (Mathf.PerlinNoise(at.x * 0.02f + 13, at.y * 0.02f + 57) - 0.5f) * 2 * Wobble;
					float wildness = Mathf.Clamp01((fromBuilt - 4) / Creep);
					if (wildness <= 0)
					{
						continue;
					}
					float clump = Mathf.PerlinNoise(at.x * 0.035f + 71, at.y * 0.035f + 29);
					float chance = wildness * wildness * (0.3f + 0.9f * clump);
					if (rng.NextDouble() > chance)
					{
						continue;
					}
					if (Taken(p, at, 3) || p.ground.TrueHeight(at.x, at.y) < p.frame.Radius + 1.5f)
					{
						continue;
					}
					bool tree = rng.NextDouble() < TreeShare * (0.4f + 0.6f * wildness);
					List<WildPlant> kinds = tree || bushes.Count == 0 ? trees : bushes;
					WildPlant plant = Pick(kinds, rng);
					string proto = plant.prototypes[rng.Next(plant.prototypes.Length)];
					// Young: the nearer the houses, the younger
					float grown = tree ? Mathf.Lerp(0.35f, 0.85f, wildness) : 1;
					float height = SettlementLayout.Range(rng, plant.height.x, plant.height.y) * grown;
					Add(data, proto, Local(p, data, at, p.ground.Height(at.x, at.y) - plant.sink), height, rng, protos, tree);
				}
			}
		}

		private static WildPlant Pick(List<WildPlant> plants, Random rng)
		{
			float total = 0;
			foreach (WildPlant plant in plants)
			{
				total += plant.weight;
			}
			float pick = (float)rng.NextDouble() * total;
			foreach (WildPlant plant in plants)
			{
				if ((pick -= plant.weight) <= 0)
				{
					return plant;
				}
			}
			return plants[plants.Count - 1];
		}

		/// How far a map point is from the nearest plot, way, square or pad (m)
		private static float FromBuilt(SettlementPatch p, Vector2 at)
		{
			float nearest = float.MaxValue;
			foreach (SettlementLot lot in p.lots)
			{
				lot.LotRect(out Vector2 c, out Vector2 h);
				Vector2 d = at - c;
				float dx = Mathf.Abs(Vector2.Dot(d, lot.Side)) - h.x, dy = Mathf.Abs(Vector2.Dot(d, lot.front)) - h.y;
				nearest = Mathf.Min(nearest, new Vector2(Mathf.Max(dx, 0), Mathf.Max(dy, 0)).magnitude);
			}
			foreach (SettlementWay way in p.ways)
			{
				for (int k = 0; k < way.line.Count; k += 2)
				{
					nearest = Mathf.Min(nearest, (way.line[k] - at).magnitude - way.halfWidth);
				}
			}
			if (p.hasSquare)
			{
				Vector2 d = at - p.squareCentre;
				nearest = Mathf.Min(nearest, new Vector2(Mathf.Max(Mathf.Abs(d.x) - p.squareHalf.x, 0), Mathf.Max(Mathf.Abs(d.y) - p.squareHalf.y, 0)).magnitude);
			}
			if (p.hasPad)
			{
				nearest = Mathf.Min(nearest, (at - p.padAt).magnitude - LandingPads.Radius - LandingPads.Apron);
			}

			return nearest;
		}

		/// On a plot, a way, the square or the pad (with a margin)
		private static bool Taken(SettlementPatch p, Vector2 at, float margin)
		{
			if (SettlementLayout.Blocked(p, at, margin))
			{
				return true;
			}
			if (p.hasSquare && Mathf.Abs(at.x - p.squareCentre.x) < p.squareHalf.x + margin && Mathf.Abs(at.y - p.squareCentre.y) < p.squareHalf.y + margin)
			{
				return true;
			}
			foreach (SettlementWay way in p.ways)
			{
				foreach (Vector3 b in way.bed)
				{
					if (((Vector2)b - at).sqrMagnitude < (way.halfWidth + margin) * (way.halfWidth + margin))
					{
						return true;
					}
				}
			}
			foreach (SettlementLot lot in p.lots)
			{
				lot.LotRect(out Vector2 c, out Vector2 h);
				Vector2 d = at - c;
				if (Mathf.Abs(Vector2.Dot(d, lot.Side)) < h.x + margin && Mathf.Abs(Vector2.Dot(d, lot.front)) < h.y + margin)
				{
					return true;
				}
			}

			return false;
		}

		/// A park's grove: trees over the open ground, off the paths and the pavilions, in clumps
		private static void Grove(SettlementPatchData data, ClimateBand band, Random rng, Dictionary<string, SettlementProto> protos)
		{
			SettlementPatch p = data.patch;
			Rect inner = p.ground.Inner;
			string[] names = GardenTrees(band);
			int count = Mathf.RoundToInt(inner.width * inner.height / 160);
			for (int k = 0; k < count; k++)
			{
				Vector2 at = new Vector2(SettlementLayout.Range(rng, inner.xMin, inner.xMax), SettlementLayout.Range(rng, inner.yMin, inner.yMax));
				// Clumps: a noise thins the open glades
				if (Mathf.PerlinNoise(at.x * 0.02f + 51, at.y * 0.02f + 13) < 0.45f)
				{
					continue;
				}
				if (SettlementLayout.Blocked(p, at, 4))
				{
					continue;
				}
				bool clear = true;
				foreach (SettlementWay way in p.ways)
				{
					foreach (Vector3 b in way.bed)
					{
						if (((Vector2)b - at).sqrMagnitude < (way.halfWidth + 3) * (way.halfWidth + 3))
						{
							clear = false;
							break;
						}
					}

					if (!clear)
					{
						break;
					}
				}

				if (!clear || p.ground.TrueHeight(at.x, at.y) < p.frame.Radius + 1)
				{
					continue;
				}
				Add(data, names[rng.Next(names.Length)], Ground(p, data, at), SettlementLayout.Range(rng, 5, 9), rng, protos, true);
			}
		}

		private static void Tuft(SettlementPatchData data, Vector2 at, Random rng, Dictionary<string, SettlementProto> protos)
		{
			Vector3 local = Local(data.patch, data, at, data.patch.ground.Height(at.x, at.y) + 0.05f);
			Add(data, Tufts[rng.Next(Tufts.Length)], local, SettlementLayout.Range(rng, 0.4f, 0.9f), rng, protos, false);
		}

		private static Vector3 Ground(SettlementPatch p, SettlementPatchData data, Vector2 at) =>
			Local(p, data, at, p.ground.Height(at.x, at.y) - 0.1f);

		/// A plant at a point in the patch's local space, upright on the radial, turned at random, sized to a height
		private static void Add(SettlementPatchData data, string name, Vector3 local, float height, Random rng,
			Dictionary<string, SettlementProto> protos, bool tree)
		{
			float yaw = SettlementLayout.Range(rng, 0, 360);
			if (!protos.TryGetValue(name, out SettlementProto proto))
			{
				return;
			}
			Vector3 planet = data.origin + data.rotation * local;
			Vector3 up = planet.normalized;
			Quaternion rotation = Quaternion.AngleAxis(yaw, up) * Quaternion.FromToRotation(Vector3.up, up);
			Matrix4x4 matrix = Matrix4x4.TRS(planet, rotation, Vector3.one * (height / proto.height)) * proto.model;
			data.plants.Add(new SettlementPlant { proto = proto.index, matrix = matrix, tree = tree });
		}

		/// Flat normals for the kit's faces (what Mesh.RecalculateNormals gives: the kit's faces share no vertices),
		/// made here so the main thread doesn't have to
		private static Vector3[] Normals(MeshKit kit)
		{
			Vector3[] normals = new Vector3[kit.Vertices.Count];
			List<int> t = kit.Triangles;
			List<Vector3> v = kit.Vertices;
			for (int k = 0; k < t.Count; k += 3)
			{
				Vector3 n = Vector3.Cross(v[t[k + 1]] - v[t[k]], v[t[k + 2]] - v[t[k]]);
				normals[t[k]] += n;
				normals[t[k + 1]] += n;
				normals[t[k + 2]] += n;
			}

			for (int k = 0; k < normals.Length; k++)
			{
				normals[k] = normals[k].normalized;
			}
			return normals;
		}
	}
}
