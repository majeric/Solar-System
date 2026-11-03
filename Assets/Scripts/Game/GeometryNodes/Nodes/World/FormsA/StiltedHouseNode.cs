using System.Collections.Generic;
using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes
{
	/// Thwaite's stilted house below its saddle roof: a bamboo frame on posts, a plank deck, a woven-bamboo room
	/// with small windows and a door, and a deep veranda with a railing and a steep stair, all fitted into Width
	/// along x by Depth along z (front towards +z). The roof is its own node (Saddle Roof) and is taken here to cover
	/// the whole block with its eaves at WallHeight x Storeys above the deck; the room's walls rise to meet its
	/// underside, so the gable ends close.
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
		public static readonly Color Weave = new(0.74f, 0.62f, 0.40f);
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
			float rise = SaddleRoofNode.AutoRise(depth);
			float curl = SaddleRoofNode.AutoCurl(width);
			float Under(float x, float z) => SaddleRoofNode.Surface(x, z, width, depth, eave, rise, curl) - SaddleRoofNode.Thickness;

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
			FormKit.Box(w, new Vector3(-xr, fl - 0.2f, -zr), new Vector3(xr, fl - 0.04f, zr), FormKit.DarkTimber, true);
			FormMesh.Poly(w, new[] { new Vector3(-xr, fl - 0.04f, -zr), new Vector3(xr, fl - 0.04f, -zr), new Vector3(xr, fl - 0.04f, zr), new Vector3(-xr, fl - 0.04f, zr) }, Vector3.up, Deck);

			Room(w, xr * 0.86f, -zr + 0.2f, zv, fl, Under, storeys, seed);
			Veranda(w, xr, zr, zv, fl, Under);
			Stair(w, zr, fl);
			Planting(w, xr, zr, seed);
		}

		/// The room: woven bamboo walls up to the roof's underside, windows and a door onto the veranda
		private static void Room(PrismWriter w, float rx, float zBack, float zFront, float fl, System.Func<float, float, float> under, int storeys, int seed)
		{
			const int samples = 6;
			// Back and front walls follow the underside along x; the ends follow it along z
			for (int side = 0; side < 2; side++)
			{
				float z = side == 0 ? zBack : zFront;
				Vector3 outward = side == 0 ? Vector3.back : Vector3.forward;
				List<Vector3> pts = new List<Vector3> { new(-rx, fl, z), new(rx, fl, z) };
				for (int k = samples; k >= 0; k--)
				{
					float x = Mathf.Lerp(-rx, rx, k / (float)samples);
					pts.Add(new Vector3(x, under(x, z) - 0.02f, z));
				}

				FormMesh.Poly(w, pts, outward, FormKit.Hash(seed, 1) < 0.5f ? Weave : new Color(0.80f, 0.70f, 0.46f));
			}

			for (int end = 0; end < 2; end++)
			{
				float x = end == 0 ? -rx : rx;
				Vector3 outward = end == 0 ? Vector3.left : Vector3.right;
				List<Vector3> pts = new List<Vector3> { new(x, fl, zBack), new(x, fl, zFront) };
				for (int k = samples; k >= 0; k--)
				{
					float z = Mathf.Lerp(zBack, zFront, k / (float)samples);
					pts.Add(new Vector3(x, under(x, z) - 0.02f, z));
				}

				FormMesh.Poly(w, pts, outward, Weave);
				// A louvred gable window high up: a timber frame round a dark opening
				float zc = (zBack + zFront) / 2;
				float winY = fl + WallHeight * storeys - 0.25f;
				FormKit.Window(w, new Vector3(x, 0, zc), outward, 0.7f, 0.9f, winY, FormKit.DarkTimber, FormKit.Opening);
			}

			// Windows along the back, a door and a window on the front
			int back = Mathf.Max(1, Mathf.FloorToInt(2 * rx / 3f));
			for (int s = 0; s < storeys; s++)
			{
				for (int k = 0; k < back; k++)
				{
					float x = Mathf.Lerp(-rx, rx, (k + 0.5f) / back);
					FormKit.Window(w, new Vector3(x, 0, zBack), Vector3.back, 0.7f, 0.8f, fl + 1.0f + s * WallHeight, FormKit.DarkTimber, FormKit.Opening, 0.08f);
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
		private static void Veranda(PrismWriter w, float xr, float zr, float zv, float fl, System.Func<float, float, float> under)
		{
			int posts = Mathf.Max(2, Mathf.RoundToInt(2 * xr / 2.3f) + 1);
			for (int k = 0; k < posts; k++)
			{
				float x = Mathf.Lerp(-xr + 0.15f, xr - 0.15f, k / (float)(posts - 1));
				float z = zr - 0.15f;
				FormKit.Cylinder(w, new Vector3(x, fl, z), 0.1f, under(x, z) - fl, 6, Bamboo, -1, false);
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
				FormMesh.Poly(w, new[]
				{
					new Vector3(x, fl, zr), new Vector3(x, fl, zr - 0.05f), new Vector3(x, 0, zr + 1.0f), new Vector3(x, 0, zr + 1.1f),
				}, x < 0 ? Vector3.left : Vector3.right, FormKit.DarkTimber);
			}
		}

		/// Planting: bushes under the house between the stilts and a pot by each end of the veranda
		private static void Planting(PrismWriter w, float xr, float zr, int seed)
		{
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
