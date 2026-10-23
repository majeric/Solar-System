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
	/// roofs and terraces, and the gardens. All of it worked and lived in (Majeric, 2026-10-22: a tended landscape in
	/// the English manner, where even the rough ground reads as managed): swept paving, kept gardens, mown ground,
	/// and country rather than wilderness beyond the patch
	public static class SettlementBuild
	{
		/// The ring frame's handedness (+1 or -1): which way round the grammar's x, y and z go, so a building carried
		/// to the planet isn't mirrored (as PilotTown.Place has it)
		public static float Handed;

		/// byGraph: the patch's town is built afterwards by a Geometry Nodes graph on the main thread's say
		/// (Settlement.GraphTown), so only its ground (ungraded but for the pad) and pad are made here, not the
		/// grammar's lots, props, paving or plants
		public static SettlementPatchData Build(SettlementPatch p, SettlementCoarse coarse, LandUseMap map, HashSet<int> built,
			float sea, ClimateBand band, int seed, Dictionary<string, SettlementProto> protos, bool byGraph = false)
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
			if (byGraph)
			{
				return ByGraph(p, data, g);
			}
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

			// The chart this patch is built in: the planet's ground, in the patch's own local space. Fair Weather's
			// ring is the other chart; the grammar below is the same code reading these coordinates instead of its
			// own (see FairWeather.GroundSpace). A margin round the hole, so nothing on the edge is clamped.
			Rect chartArea = new Rect(p.hole.xMin - Margin, p.hole.yMin - Margin,
				p.hole.width + 2 * Margin, p.hole.height + 2 * Margin);
			PlanetPatch space = PlanetPatch.Over(p.frame, chartArea, p.frame.Radius, sea, 60, data.origin, data.rotation);

			MeshKit kit = new MeshKit(space);
			data.kit = kit;
			data.kits.Add(kit);
			LandUseProvince province = ProvinceOf(map, p.region);

			foreach (SettlementLot lot in p.lots)
			{
				if (kit.Count > KitVertices)
				{
					kit = new MeshKit(space);
					data.kit = kit;
					data.kits.Add(kit);
				}

				// The lot's place on the planet, said in the chart: the grammar needs nothing else
				Buildings.Building b = lot.building;
				Vector2 at = space.Chart(lot.centre);
				b.s = at.x;
				b.a = at.y;
				b.yaw = PlanetPatch.Yaw(lot.front);
				b.ground = lot.level - space.DatumRadius;
				b.plinth = -0.8f;
				// The hero on a mesh of its own, so it's named in the hierarchy
				MeshKit into = kit;
				if (lot.hero)
				{
					data.heroKit ??= new MeshKit(space);
					data.heroName = lot.heroName;
					into = data.heroKit;
				}
				int start = into.Count;
				TownGrammar grammar = new TownGrammar(into);
				grammar.Build(b);
				Dark(into, start);
				Dress(into, start, province);
				data.buildings++;
				Plants(data, Local(space, grammar.Plantings), band, rng, protos);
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
				Paving(data, way, rng);
			}
			if (p.hasSquare)
			{
				Square(data, rng);
			}
			if (p.kind == SettlementKind.CityPark)
			{
				Grove(data, band, rng, protos);
			}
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

		/// A patch whose town a graph builds: the pad graded, the ground's arrays, the local space and the pad's frame
		private static SettlementPatchData ByGraph(SettlementPatch p, SettlementPatchData data, PatchGround g)
		{
			if (p.hasPad)
			{
				data.padLevel = g.Level(p.padAt, p.padFacing, Vector2.one * (LandingPads.Radius + LandingPads.Apron), 10);
			}
			data.ground = g.RenderData();
			data.collider = g.ColliderData();
			data.origin = p.frame.Centre * p.frame.Radius;
			data.rotation = Quaternion.LookRotation(p.frame.North, p.frame.Centre);
			if (p.hasPad)
			{
				Frame(p, data, p.padAt, p.padFacing, data.padLevel, out Vector3 o, out _, out Vector3 y, out Vector3 z);
				data.padOrigin = o;
				data.padRotation = Quaternion.LookRotation(y, z);
			}
			return data;
		}

		/// About how many vertices go in one piece of a patch's buildings mesh (made in one frame on the main thread)
		public const int KitVertices = 30000;

		/// How far past the hole the chart reaches, metres, so nothing standing on the edge is clamped to it
		private const float Margin = 60;

		/// Plant spots the grammar reported in chart coordinates (s, a, h; w = size), carried into the patch's own
		/// local space, where the planting expects them
		private static List<Vector4> Local(GroundSpace space, List<Vector4> spots)
		{
			List<Vector4> local = new List<Vector4>(spots.Count);
			foreach (Vector4 spot in spots)
			{
				Vector3 at = space.ToLocal(spot.x, spot.y, spot.z);
				local.Add(new Vector4(at.x, at.y, at.z, spot.w));
			}

			return local;
		}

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

		/// The province a patch's region lies in, or null on a map baked before provinces existed
		public static LandUseProvince ProvinceOf(LandUseMap map, int region)
		{
			if (map?.provinces == null || map.regions == null || region < 0 || region >= map.regions.Length)
			{
				return null;
			}
			int index = map.regions[region].province;
			return index >= 0 && index < map.provinces.Length ? map.provinces[index] : null;
		}

		/// The white the provinces' tints are measured from (PlanetProvinces.Set): a wall at this white takes the
		/// province's tint exactly, and the grammar's warmer and cooler whites keep their shade relative to it
		private static readonly Color ProvinceWhite = new(0.94f, 0.95f, 0.95f);

		/// Builds from start on in the province's own colours: its walls take the province's tint and its woodwork
		/// its trim, so a settlement looks like its neighbours and unlike the ones over the border. Glass (alpha 0),
		/// cyan, planting and stone are left as the grammar made them, which keeps it inside the solarpunk palette
		private static void Dress(MeshKit kit, int start, LandUseProvince province)
		{
			if (province == null)
			{
				return;
			}
			Color wall = new Color(province.tint.r / ProvinceWhite.r, province.tint.g / ProvinceWhite.g, province.tint.b / ProvinceWhite.b);
			for (int k = start; k < kit.Colours.Count; k++)
			{
				Color c = kit.Colours[k];
				if (c.a < 0.5f)
				{
					continue;
				}
				if (c.r > 0.85f && c.g > 0.85f && c.b > 0.8f && c.r - c.b < 0.15f)
				{
					kit.Colours[k] = new Color(c.r * wall.r, c.g * wall.g, c.b * wall.b, c.a);
				}
				else if (c == TownGrammar.Wood)
				{
					kit.Colours[k] = new Color(province.trim.r, province.trim.g, province.trim.b, c.a);
				}
			}
		}

		// ------------------------------------------------------------------------------------------------------------
		// Paving

		private static readonly Color Paved = new(0.80f, 0.78f, 0.72f);

		/// A slab's colour: the paving kept clean and whole, each slab a shade apart from its neighbours
		private static Color Kept(Random rng)
		{
			float f = SettlementLayout.Range(rng, 0.95f, 1.03f);
			return new Color(Paved.r * f, Paved.g * f, Paved.b * f);
		}

		/// A paved way along its bed, in slabs 2 m long split across its width
		private static void Paving(SettlementPatchData data, SettlementWay way, Random rng)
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
					Vector2 a0 = a + across * w0, a1 = a + across * w1, b0 = b + across * w0, b1 = b + across * w1;
					Slab(data, a0, a1, b1, b0, up, Kept(rng));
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

		/// The square, in 2 m slabs
		private static void Square(SettlementPatchData data, Random rng)
		{
			SettlementPatch p = data.patch;
			Vector3 up = Quaternion.Inverse(data.rotation) * p.frame.Centre;
			Vector2 h = p.squareHalf;
			for (float x = -h.x; x < h.x - 0.01f; x += 2)
			{
				for (float y = -h.y; y < h.y - 0.01f; y += 2)
				{
					Vector2 o = p.squareCentre;
					Slab(data, o + new Vector2(x, y), o + new Vector2(x + 2, y), o + new Vector2(x + 2, y + 2), o + new Vector2(x, y + 2), up, Kept(rng));
				}
			}
		}

		// ------------------------------------------------------------------------------------------------------------
		// Plants

		// The settlements' trees and bushes are the code-built species the wild uses (TownPlanting); only the ground
		// tufts are still bought models
		private static string[] Shrubs(ClimateBand band) => TownPlanting.Shrubs(band);
		private static string[] Tufts => TownPlanting.Tufts;
		private static string[] SmallTrees(ClimateBand band) => TownPlanting.SmallTrees(band);
		private static string[] GardenTrees(ClimateBand band) => TownPlanting.GardenTrees(band);

		/// The grammar's plantings on a building (roof rims, terraces, beds at its foot), all of them grown up
		private static void Plants(SettlementPatchData data, List<Vector4> spots, ClimateBand band, Random rng,
			Dictionary<string, SettlementProto> protos)
		{
			foreach (Vector4 spot in spots)
			{
				Vector3 local = new Vector3(spot.x, spot.y, spot.z);
				float size = spot.w;
				// Every spot planted, some with a ground plant beside it
				string[] names = size >= 3 ? GardenTrees(band) : size >= 2 ? SmallTrees(band) : Shrubs(band);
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

		/// A kept garden behind a house (Majeric, 2026-10-22: a landscape that is worked and lived in): a row of clipped
		/// shrubs along its far end, a fruit tree or two down its middle, and a bed of shrubs along the house's front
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
			// The far end's row: one kind of shrub, evenly spaced and of a height
			Vector2 end = lot.centre - lot.front * (lot.half.y + lot.garden - 0.3f);
			string[] shrubs = Shrubs(band);
			string hedge = shrubs[rng.Next(shrubs.Length)];
			float hedgeHigh = SettlementLayout.Range(rng, 1.1f, 1.5f);
			for (float x = -lot.half.x + 1; x <= lot.half.x - 1 + 0.01f; x += 2.2f)
			{
				Add(data, hedge, Ground(p, data, end + side * x), hedgeHigh, rng, protos, false);
			}

			int trees = lot.garden > 8 ? 1 + rng.Next(2) : rng.Next(2);
			string[] names = GardenTrees(band);
			for (int k = 0; k < trees; k++)
			{
				Vector2 at = back + side * SettlementLayout.Range(rng, -lot.half.x + 2, lot.half.x - 2) + lot.front * SettlementLayout.Range(rng, -lot.garden / 4, lot.garden / 4);
				Add(data, names[rng.Next(names.Length)], Ground(p, data, at), SettlementLayout.Range(rng, 4, 7.5f), rng, protos, true);
			}

			// Along the front: a bed of one kind of shrub, evenly spaced, clipped to a height
			string bed = shrubs[rng.Next(shrubs.Length)];
			float bedHigh = SettlementLayout.Range(rng, 0.8f, 1.0f);
			for (float x = -lot.half.x + 1; x < lot.half.x - 1; x += 2.5f)
			{
				Vector2 at = lot.centre + side * x + lot.front * (lot.half.y + 1.1f);
				Add(data, bed, Ground(p, data, at), bedHigh, rng, protos, false);
			}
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
