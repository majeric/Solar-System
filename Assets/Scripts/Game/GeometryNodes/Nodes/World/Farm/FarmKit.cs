using System.Collections.Generic;
using UnityEngine;
using GeometryNodes;
using static Heliopause.GeometryNodes.FormKitB;

namespace Heliopause.GeometryNodes
{
	/// What a place's climate asks of a farm building, within its province's form (Majeric, 2026-11-02: "Regional architecture
	/// modified by climate"). Warmth and Wetness run 0 to 1, as the graphs' inputs of those names; both at a half is the form as
	/// its tradition builds it
	public readonly struct FarmClimate
	{
		public readonly float Warmth;
		public readonly float Wetness;

		public FarmClimate(float warmth, float wetness)
		{
			Warmth = Mathf.Clamp01(warmth);
			Wetness = Mathf.Clamp01(wetness);
		}

		/// Roofs steepen for rain and for snow, which is wet ground in the cold
		public float Pitch(float slope) => slope * Mathf.Lerp(0.8f, 1.3f, Mathf.Clamp01(Wetness + (0.5f - Warmth) * 0.6f));

		/// Eaves deepen for rain and for hot sun, and draw in where the wind would take them
		public float Eaves(float depth) => depth * Mathf.Lerp(0.65f, 1.6f, Mathf.Max(Wetness, Warmth));

		/// How much shade a building adds: none until the place is warm
		public float Shade => Mathf.InverseLerp(0.55f, 0.8f, Warmth);
	}

	/// The kit the farm buildings share: lofted rings for thatch, turf, cones and bonnets, posts, staddle stones, log courses and
	/// a vine arbour. Each building is these pieces mixed, scaled and turned. Front is +z, standing on y = 0, centred
	public static class FarmKit
	{
		public static readonly Color Thatch = new(0.52f, 0.41f, 0.25f);
		public static readonly Color OldThatch = new(0.50f, 0.44f, 0.33f);
		public static readonly Color Reed = new(0.55f, 0.47f, 0.31f);
		public static readonly Color Hay = new(0.66f, 0.55f, 0.27f);
		public static readonly Color Turf = new(0.30f, 0.47f, 0.22f);
		public static readonly Color Earth = new(0.60f, 0.47f, 0.34f);
		public static readonly Color Pantile = new(0.60f, 0.31f, 0.20f);
		public static readonly Color Brick = new(0.66f, 0.36f, 0.27f);
		public static readonly Color Tar = new(0.17f, 0.15f, 0.14f);
		public static readonly Color Lime = new(0.95f, 0.93f, 0.87f);
		public static readonly Color Leaf = new(0.33f, 0.52f, 0.25f);

		/// A ring round a point: a rounded rectangle of half sizes hx and hz, squarer as square rises. Rings of the same count loft
		public static Vector3[] Ring(Vector3 centre, float hx, float hz, float square, int count)
		{
			Vector3[] ring = new Vector3[count];
			float power = 2 / Mathf.Max(0.1f, square);
			for (int i = 0; i < count; i++)
			{
				float a = (i + 0.5f) * Mathf.PI * 2 / count;
				float c = Mathf.Cos(a), s = Mathf.Sin(a);
				ring[i] = centre + V(Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), power) * hx, 0, Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), power) * hz);
			}

			return ring;
		}

		/// A skin from ring to ring, each band its own shade so thatch and stone courses read; the last ring is closed
		public static void Loft(PrismWriter w, IList<Vector3[]> rings, Color colour, int seed, float grain = 0.08f, bool cap = true)
		{
			FormMesh.Begin(w);
			for (int r = 0; r + 1 < rings.Count; r++)
			{
				Vector3[] low = rings[r], high = rings[r + 1];
				Vector3 axis = Middle(low);
				Color band = Tone(colour, 1 - grain + 2 * grain * Hash(seed, r));
				for (int i = 0; i < low.Length; i++)
				{
					int j = (i + 1) % low.Length;
					Vector3 face = (low[i] + low[j] + high[i] + high[j]) / 4;
					Vector3 span = high[i] + high[j] - low[i] - low[j];
					Vector3 round = low[j] - low[i];
					Vector3 normal = Vector3.Cross(round, span);
					if (Vector3.Dot(normal, face - axis) < 0)
					{
						normal = -normal;
					}

					FormMesh.Poly(w, new[] { low[i], low[j], high[j], high[i] }, normal, band);
				}
			}

			if (cap)
			{
				FormMesh.Poly(w, rings[rings.Count - 1], Vector3.up, colour);
			}

			FormMesh.End(w);
		}

		private static Vector3 Middle(Vector3[] ring)
		{
			Vector3 sum = Vector3.zero;
			foreach (Vector3 p in ring)
			{
				sum += p;
			}

			return sum / ring.Length;
		}

		/// A roof of stacked rings over a rounded plan: pairs of (height over the eave, share of the half sizes) from eave to top
		public static void RingRoof(PrismWriter w, Vector3 eave, float hx, float hz, float square, int count, (float Up, float Out)[] shape, Color colour, int seed, float ridge = 0)
		{
			FormMesh.Begin(w);
			List<Vector3[]> rings = new List<Vector3[]>();
			foreach ((float up, float share) in shape)
			{
				float x = Mathf.Lerp(ridge, hx, share), z = hz * share;
				rings.Add(Ring(eave + Vector3.up * up, x, z, square, count));
			}

			Loft(w, rings, colour, seed);
			FormMesh.Poly(w, Ring(eave, hx, hz, square, count), Vector3.down, Tone(colour, 0.55f));
			FormMesh.End(w);
		}

		/// A conical roof of corbelled courses, a pinnacle on top
		public static void Cone(PrismWriter w, Vector3 eave, float radius, float height, int courses, Color colour, Color tip, int seed)
		{
			List<Vector3[]> rings = new List<Vector3[]>();
			for (int k = 0; k <= courses; k++)
			{
				float t = k / (float)courses;
				rings.Add(Ring(eave + Vector3.up * (height * t), radius * (1 - t * 0.93f), radius * (1 - t * 0.93f), 1, 10));
			}

			Loft(w, rings, colour, seed);
			FormKit.Cylinder(w, eave + Vector3.up * height, radius * 0.1f, 0.3f, 6, tip);
			FormKit.Blob(w, eave + Vector3.up * (height + 0.42f), Vector3.one * 0.2f, tip, seed);
		}

		/// A post
		public static void Post(PrismWriter w, float x, float z, float y0, float y1, float size, Color colour) =>
			Box(w, x - size / 2, x + size / 2, y0, y1, z - size / 2, z + size / 2, colour, BoxSides.Walls);

		/// A staddle: a stone leg under a flat disc rats can't get past, the frame sitting on it
		public static void Staddle(PrismWriter w, float x, float z, float height, float radius, Color colour)
		{
			FormKit.Cylinder(w, V(x, 0, z), radius * 0.55f, height - 0.12f, 6, colour, radius * 0.32f, false);
			FormKit.Cylinder(w, V(x, height - 0.12f, z), radius, 0.12f, 8, Tone(colour, 1.1f));
		}

		/// A wall of horizontal logs along x, each course a little different, its ends left long at the corners
		public static void LogsX(PrismWriter w, float x0, float x1, float y0, float y1, float z, int s, int seed, Color colour)
		{
			const float course = 0.32f;
			int count = Mathf.Max(1, Mathf.RoundToInt((y1 - y0) / course));
			float step = (y1 - y0) / count;
			for (int k = 0; k < count; k++)
			{
				float y = y0 + k * step;
				Box(w, x0 - 0.2f, x1 + 0.2f, y, y + step - 0.02f, z - 0.1f, z + 0.1f, Tone(colour, 0.9f + 0.2f * Hash(seed, k)), BoxSides.All);
			}
		}

		/// The same along z
		public static void LogsZ(PrismWriter w, float z0, float z1, float y0, float y1, float x, int s, int seed, Color colour)
		{
			const float course = 0.32f;
			int count = Mathf.Max(1, Mathf.RoundToInt((y1 - y0) / course));
			float step = (y1 - y0) / count;
			for (int k = 0; k < count; k++)
			{
				float y = y0 + k * step + step / 2;
				Box(w, x - 0.1f, x + 0.1f, y, y + step - 0.02f, z0 - 0.2f, z1 + 0.2f, Tone(colour, 0.9f + 0.2f * Hash(seed, 50 + k)), BoxSides.All);
			}
		}

		/// How far an arbour of this depth reaches out from its wall, to keep it inside the block
		public static float ArbourRoom(float depth, float shade) => shade > 0 ? depth * shade * 1.05f + 0.2f : 0;

		/// A vine arbour along x off a wall at z, its depth by the climate's shade: posts, beams and a green top. Nothing where the
		/// place isn't warm
		public static void Arbour(PrismWriter w, float x0, float x1, float z, float y, float depth, float shade, int seed)
		{
			if (shade <= 0)
			{
				return;
			}

			float reach = depth * shade;
			int bays = Mathf.Max(1, Mathf.RoundToInt((x1 - x0) / 2.4f));
			for (int k = 0; k <= bays; k++)
			{
				float x = Mathf.Lerp(x0, x1, k / (float)bays);
				Post(w, x, z + reach, 0, y, 0.14f, Wood);
				Box(w, x - 0.05f, x + 0.05f, y, y + 0.12f, z, z + reach + 0.15f, DarkWood, BoxSides.Walls | BoxSides.Top);
			}

			for (int k = 0; k < bays; k++)
			{
				float a = Mathf.Lerp(x0, x1, k / (float)bays), b = Mathf.Lerp(x0, x1, (k + 1) / (float)bays);
				FormKit.Blob(w, V((a + b) / 2, y + 0.22f, z + reach / 2), V((b - a) * 0.56f, 0.2f, reach * 0.55f), Tone(Leaf, 0.9f + 0.2f * Hash(seed, k)), seed + k);
			}
		}

		/// A ladder leaning in along z from the ground to a sill at z
		public static void Ladder(PrismWriter w, float x, float z, float height, float lean, Color colour)
		{
			foreach (float side in new[] { -0.22f, 0.22f })
			{
				Vector3 a = V(x + side, 0, z + lean), b = V(x + side, height, z);
				Vector3 thick = V(0.04f, 0, 0);
				// (each rail a 4 cm plate, not a sheet: Majeric, 2026-11-20, "not have any planes")
				FormMesh.Slab(w, new[] { a - thick, a + thick, b + thick, b - thick }, new Vector3(0, lean, height), 0.04f, colour, colour);
			}

			int rungs = Mathf.FloorToInt(height / 0.35f);
			for (int k = 1; k < rungs; k++)
			{
				float t = k / (float)rungs;
				Box(w, x - 0.18f, x + 0.18f, height * t - 0.02f, height * t + 0.02f, z + lean * (1 - t) - 0.02f, z + lean * (1 - t) + 0.02f, colour, BoxSides.All);
			}
		}

		/// A plank door flush on a wall facing front, standing on a floor this high; never smaller than a person needs, whatever the
		/// form asks (HumanScale), as a tradition's low door would leave the astronaut outside
		public static void DoorZ(PrismWriter w, float x, float z, float width, float height, Color colour, float floor = 0)
		{
			width = Mathf.Max(width, HumanScale.DoorWidth);
			height = Mathf.Max(height, HumanScale.Door);
			QuadZ(w, x - width / 2 - 0.08f, x + width / 2 + 0.08f, floor, floor + height + 0.08f, z + 0.02f, 1, White);
			QuadZ(w, x - width / 2, x + width / 2, floor, floor + height, z + 0.04f, 1, colour);
		}

		/// Steps out from the front of the block (its foundation's edge, f.Depth / 2) before a ground-floor door at x, a little wider than
		/// the door, running on below the floor line (FormKitB.StoopZ): the yard is level at the floor line, so they show only where the
		/// ground falls away in front
		public static void FrontStoop(PrismWriter w, FormSpec f, float x, float doorWidth) =>
			StoopZ(w, x, f.Depth / 2, 1, Mathf.Max(doorWidth, HumanScale.DoorWidth) + 0.6f, 0, DarkStone);
	}

	/// A farm building: a province form that also takes the place's climate
	public abstract class FarmNode : FormNodeB
	{
		protected override void DefineMore()
		{
			InFloat("Warmth", 0.5f);
			InFloat("Wetness", 0.5f);
		}

		protected sealed override float Build(NodeContext ctx, FormSpec f, FormParts parts) => Draw(f, new FarmClimate(ctx.Float("Warmth"), ctx.Float("Wetness")), parts);

		protected abstract float Draw(FormSpec f, FarmClimate climate, FormParts parts);
	}
}
