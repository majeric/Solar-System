using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes
{
	/// Thwaite's stilted house: a bamboo frame on posts, a plank deck, a lime-washed woven room with windows on every
	/// side and a door, and a deep veranda with a railing, planters and a steep stair, under a planted turf vault with
	/// glass ends that covers the deck from front to back, all fitted into Width along x by Depth along z (front
	/// towards +z). (The solarpunk revision, docs/solarpunk-building-review.md: the vault and its solar replace the
	/// thatched saddle roof the graph put on top; Majeric's call, no pitched roofs at all.)
	[GeoNode("World/Stilted House")]
	public class StiltedHouseNode : GeoNode
	{
		/// The stilts' height, so the deck is a man's height off the ground (rain, floods, animals)
		public const float StiltHeight = 1.5f;

		/// A storey of wall under the roof
		public const float WallHeight = 2.5f;

		/// How far the roof's eaves reach beyond the deck at the front and back
		public const float Overhang = 1.1f;

		public static readonly Color Bamboo = new(0.76f, 0.67f, 0.36f);
		public static readonly Color Weave = new(0.93f, 0.90f, 0.81f);
		public static readonly Color Deck = new(0.66f, 0.50f, 0.32f);

		public override void Define()
		{
			InFloat("Width", 12);
			InFloat("Depth", 9);
			InInt("Storeys", 1);
			InInt("Seed");
			OutGeometry("Mesh");
			Out("Eave", ValueKind.Float);
		}

		public override void Run(NodeContext ctx)
		{
			float width = Mathf.Max(7, ctx.Float("Width"));
			float depth = Mathf.Max(6, ctx.Float("Depth"));
			int storeys = Mathf.Clamp(ctx.Int("Storeys"), 1, 2);
			PrismWriter w = new PrismWriter();
			Build(w, width, depth, storeys, ctx.Int("Seed"));
			ctx.Set("Mesh", new Geometry { Mesh = FormMesh.Finish(w) });
			ctx.Set("Eave", EaveFor(storeys));
		}

		public static float EaveFor(int storeys) => StiltHeight + WallHeight * Mathf.Clamp(storeys, 1, 2);

		private static void Build(PrismWriter w, float width, float depth, int storeys, int seed)
		{
			float eave = EaveFor(storeys);
			float xr = width / 2 * 0.62f;
			float zr = depth / 2 - Overhang;
			float verandaDepth = Mathf.Clamp(depth * 0.28f, 1.3f, 2.4f);
			float zv = zr - verandaDepth;
			float fl = StiltHeight;

			// Stilts in three rows, tied by beams low down
			int columns = Mathf.Max(2, Mathf.RoundToInt(2 * xr / 2.3f) + 1);
			foreach (float z in new[] { -zr + 0.12f, zv, zr - 0.12f })
			{
				for (int k = 0; k < columns; k++)
				{
					float x = Mathf.Lerp(-xr + 0.12f, xr - 0.12f, k / (float)(columns - 1));
					FormKit.Cylinder(w, new Vector3(x, 0, z), 0.11f, fl, 6, Bamboo, -1, false);
				}

				FormKit.Box(w, new Vector3(-xr, 0.65f, z - 0.05f), new Vector3(xr, 0.77f, z + 0.05f), Bamboo);
			}

			// The deck
			FormKit.Box(w, new Vector3(-xr, fl - 0.2f, -zr), new Vector3(xr, fl - 0.04f, zr), Deck, true);

			Room(w, xr * 0.86f, -zr + 0.2f, zv, fl, eave, storeys, seed);
			Veranda(w, xr, zr, zv, fl, eave);
			Stair(w, zr, fl);
			Planting(w, xr, zr, fl, seed);
			Roof(w, xr, depth, eave);
		}

		/// The planted vault over the whole deck, front to back, its glass ends over the veranda and the back, and solar on one flank
		private static void Roof(PrismWriter w, float xr, float depth, float eave)
		{
			float half = xr + 0.9f;
			float rise = half * 0.55f;
			Vaults.Z(w, 0, half, -depth / 2, depth / 2, eave, rise, FormKitB.Green);
			VaultSolar.Panels(w, new Vector3(0, eave, 0), Vector3.right, Vector3.forward, half, rise, 2, -depth / 2 + 0.4f, depth / 2 - 0.6f, 2);
		}

		/// The room: a closed box of lime-washed weave up to the vault's springing, a window in each end on every storey, windows along the
		/// back and a door onto the veranda
		private static void Room(PrismWriter w, float rx, float zBack, float zFront, float fl, float eave, int storeys, int seed)
		{
			FormKit.Box(w, new Vector3(-rx, fl - 0.04f, zBack), new Vector3(rx, eave, zFront), FormKit.Hash(seed, 1) < 0.5f ? Weave : new Color(0.95f, 0.92f, 0.84f), true);
			float zc = (zBack + zFront) / 2;
			for (int s = 0; s < storeys; s++)
			{
				FormKit.Window(w, new Vector3(-rx, 0, zc), Vector3.left, 0.8f, 0.9f, fl + 0.95f + s * WallHeight, FormKit.DarkTimber, FormKit.Glass, 0.08f);
				FormKit.Window(w, new Vector3(rx, 0, zc), Vector3.right, 0.8f, 0.9f, fl + 0.95f + s * WallHeight, FormKit.DarkTimber, FormKit.Glass, 0.08f);
			}

			// Windows along the back, a door and a window on the front
			int back = Mathf.Max(1, Mathf.FloorToInt(2 * rx / 3f));
			for (int s = 0; s < storeys; s++)
			{
				for (int k = 0; k < back; k++)
				{
					float x = Mathf.Lerp(-rx, rx, (k + 0.5f) / back);
					FormKit.Window(w, new Vector3(x, 0, zBack), Vector3.back, 0.7f, 0.8f, fl + 1.0f + s * WallHeight, FormKit.DarkTimber, FormKit.Glass, 0.08f);
				}
			}

			float doorX = (FormKit.Hash(seed, 2) < 0.5f ? -1 : 1) * rx * 0.3f;
			FormKit.WallBox(w, new Vector3(doorX, 0, zFront), Vector3.forward, 1.1f, 2.05f, 0.1f, FormKit.DarkTimber, fl);
			FormKit.WallQuad(w, new Vector3(doorX, 0, zFront), Vector3.forward, 0.8f, 1.9f, 0.112f, FormKit.Timber, fl);
			int front = Mathf.Max(1, Mathf.FloorToInt(2 * rx / 3f));
			for (int s = 0; s < storeys; s++)
			{
				for (int k = 0; k < front; k++)
				{
					float x = Mathf.Lerp(-rx, rx, (k + 0.5f) / front);
					if (s == 0 && Mathf.Abs(x - doorX) < 1.4f)
					{
						continue;
					}

					FormKit.Window(w, new Vector3(x, 0, zFront), Vector3.forward, 0.9f, 1.0f, fl + 0.95f + s * WallHeight, FormKit.DarkTimber, FormKit.Glass, 0.08f);
				}
			}
		}

		/// The veranda: corner posts up to the roof, a two-bar railing round it, left open at the stair
		private static void Veranda(PrismWriter w, float xr, float zr, float zv, float fl, float eave)
		{
			int posts = Mathf.Max(2, Mathf.RoundToInt(2 * xr / 2.3f) + 1);
			for (int k = 0; k < posts; k++)
			{
				float x = Mathf.Lerp(-xr + 0.15f, xr - 0.15f, k / (float)(posts - 1));
				float z = zr - 0.15f;
				FormKit.Cylinder(w, new Vector3(x, fl, z), 0.1f, eave - fl, 6, Bamboo, -1, false);
			}

			foreach (float h in new[] { 0.55f, 1.0f })
			{
				float y = fl + h;
				FormKit.Box(w, new Vector3(-xr + 0.05f, y, zr - 0.2f), new Vector3(-0.85f, y + 0.07f, zr - 0.1f), Bamboo);
				FormKit.Box(w, new Vector3(0.85f, y, zr - 0.2f), new Vector3(xr - 0.05f, y + 0.07f, zr - 0.1f), Bamboo);
				FormKit.Box(w, new Vector3(-xr + 0.05f, y, zv), new Vector3(-xr + 0.15f, y + 0.07f, zr - 0.1f), Bamboo);
				FormKit.Box(w, new Vector3(xr - 0.15f, y, zv), new Vector3(xr - 0.05f, y + 0.07f, zr - 0.1f), Bamboo);
			}
		}

		/// A steep stair of five treads down to the ground at the front, with two stringers
		private static void Stair(PrismWriter w, float zr, float fl)
		{
			const int steps = 5;
			float rise = fl / steps;
			for (int k = 0; k < steps; k++)
			{
				float top = fl - rise * (k + 1) + rise;
				float z0 = zr + 0.2f * k;
				FormKit.Box(w, new Vector3(-0.6f, top - 0.06f, z0), new Vector3(0.6f, top, z0 + 0.22f), FormKit.Timber);
			}

			foreach (float x in new[] { -0.66f, 0.66f })
			{
				FormMesh.Slab(w, new[]
				{
					new Vector3(x, fl, zr), new Vector3(x, fl, zr - 0.05f), new Vector3(x, 0, zr + 1.0f), new Vector3(x, 0, zr + 1.1f),
				}, x < 0 ? Vector3.left : Vector3.right, 0.05f, FormKit.DarkTimber, FormKit.DarkTimber);
			}
		}

		/// Planting: bushes under the house between the stilts and a planter at each front corner of the veranda
		private static void Planting(PrismWriter w, float xr, float zr, float fl, int seed)
		{
			foreach (float x in new[] { -(xr - 0.65f), xr - 0.65f })
			{
				FormKitB.Planter(w, x, fl - 0.04f, zr - 0.75f, 0.9f, 0.4f, Bamboo, FormKitB.Green);
			}

			for (int k = 0; k < 4; k++)
			{
				float x = Mathf.Lerp(-xr * 0.8f, xr * 0.8f, (k + FormKit.Hash(seed, 30 + k) * 0.5f) / 4f);
				float z = zr + 0.1f + FormKit.Hash(seed, 40 + k) * 0.2f;
				if (Mathf.Abs(x) < 1.1f)
				{
					x += Mathf.Sign(x + 0.01f) * 1.1f;
				}

				FormKit.Blob(w, new Vector3(x, 0.55f, z), new Vector3(0.6f, 0.5f, 0.55f), k % 2 == 0 ? FormKit.Leaf : FormKit.LeafDark, seed + k);
			}
		}
	}
}
