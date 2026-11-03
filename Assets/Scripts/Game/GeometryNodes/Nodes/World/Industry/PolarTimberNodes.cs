using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes
{
	/// A polar research station of rounded, insulated pods on steel legs, joined end to end by glazed walkways: a
	/// stair and deck up to the first pod's door, blue-glass windows, solar cladding on the sun side, and optionally a
	/// radio and weather mast beyond the last pod. One module on its own is a stand-alone cabin. The row runs along x.
	[GeoNode("World/Polar Station")]
	public class PolarStationNode : GeoNode
	{
		public override void Define()
		{
			InInt("Modules", 3);
			InFloat("Length", 6);
			InFloat("Radius", 1.7f);
			InInt("Mast", 1);
			InInt("Seed");
			OutGeometry("Mesh");
		}

		public override void Run(NodeContext ctx)
		{
			ctx.Set("Mesh", Build(ctx.Int("Modules"), ctx.Float("Length"), ctx.Float("Radius"), ctx.Int("Mast") != 0, ctx.Int("Seed")));
		}

		public static Geometry Build(int modules, float length, float radius, bool mast, int seed)
		{
			modules = Mathf.Clamp(modules, 1, 6);
			length = Mathf.Clamp(length, 4, 12);
			radius = Mathf.Clamp(radius, 1.4f, 2.6f);
			IndustryPiece p = new IndustryPiece(seed);
			float circum = radius / Mathf.Cos(15 * Mathf.Deg2Rad);
			float yC = 2.0f + radius;
			float pitch = length + 1.4f + 2.4f;
			float first = -(modules - 1) * pitch / 2;

			for (int i = 0; i < modules; i++)
			{
				float cx = first + i * pitch;
				Pod(p, cx, length, radius, circum, yC);
				if (i + 1 < modules)
				{
					float lx0 = cx + length / 2 + 0.6f, lx1 = cx + pitch - length / 2 - 0.6f;
					p.Solid(new Vector3(lx0, yC - 0.9f, -0.7f), new Vector3(lx1, yC + 0.4f, 0.7f), IndustryPiece.White);
					foreach (float side in new[] { -1f, 1f })
					{
						p.WallQuad(new Vector3((lx0 + lx1) / 2, 0, side * 0.7f), new Vector3(0, 0, side), lx1 - lx0 - 0.6f, 0.45f, 0.02f, IndustryPiece.Glass, yC - 0.5f);
						p.Box(new Vector3((lx0 + lx1) / 2 - 0.1f, 0, side * 0.6f - 0.075f), new Vector3((lx0 + lx1) / 2 + 0.1f, yC - 0.9f, side * 0.6f + 0.075f), IndustryPiece.Steel);
					}
				}
			}

			// The entry: a vestibule on the front of the first pod, a deck and a stair to the ground
			float ex = first;
			float deckY = yC - 1.0f;
			p.Solid(new Vector3(ex - 0.8f, deckY, radius - 0.05f), new Vector3(ex + 0.8f, deckY + 2.1f, radius + 1.0f), IndustryPiece.Cream);
			p.WallQuad(new Vector3(ex, 0, radius + 1.0f), Vector3.forward, 0.95f, 1.8f, 0.02f, IndustryPiece.Opening, deckY);
			p.Box(new Vector3(ex - 0.8f, deckY + 2.098f, radius - 0.05f), new Vector3(ex + 0.8f, deckY + 2.24f, radius + 1.1f), IndustryPiece.Turf);
			p.Solid(new Vector3(ex - 1.0f, deckY - 0.1f, radius + 1.0f), new Vector3(ex + 1.0f, deckY, radius + 2.4f), IndustryPiece.Timber);
			int steps = Mathf.CeilToInt(deckY / 0.24f);
			float rise = deckY / steps;
			for (int s = 0; s < steps - 1; s++)
			{
				// A hair apart, so each step is its own closed block and the last, at ground level, is left out
				float z0 = radius + 2.4f + s * 0.28f;
				p.Box(new Vector3(ex - 0.55f, 0, z0), new Vector3(ex + 0.55f, deckY - (s + 1) * rise, z0 + 0.278f), IndustryPiece.Timber);
			}

			p.CollideOriented(new Vector3(ex, deckY / 2, radius + 2.4f + steps * 0.14f), new Vector3(1.1f, 0.2f, Mathf.Sqrt(steps * 0.28f * steps * 0.28f + deckY * deckY)),
				Quaternion.Euler(Mathf.Atan2(deckY, steps * 0.28f) * Mathf.Rad2Deg, 0, 0));
			foreach (float side in new[] { -0.55f, 0.55f })
			{
				p.Strut(new Vector3(ex + side, deckY + 1.0f, radius + 2.4f), new Vector3(ex + side, 1.0f, radius + 2.4f + steps * 0.28f), 0.06f, IndustryPiece.Cyan);
				p.Strut(new Vector3(ex + side, deckY + 1.0f, radius + 2.4f), new Vector3(ex + side, deckY + 1.0f, radius + 1.0f), 0.06f, IndustryPiece.Cyan);
			}

			if (mast)
			{
				float mx = first + (modules - 1) * pitch + length / 2 + 6;
				p.Push(new Vector3(mx, 0, 0));
				PolarMastNode.BuildInto(p, 12);
				p.Pop();
			}

			return p.Finish();
		}

		/// One pod: a twelve-sided barrel with tapering ends, flat faces to the front and the top, on four legs
		private static void Pod(IndustryPiece p, float cx, float length, float r, float rc, float yC)
		{
			float[] xs = { -length / 2 - 0.7f, -length / 2 - 0.4f, -length / 2, length / 2, length / 2 + 0.4f, length / 2 + 0.7f };
			float[] scale = { 0.45f, 0.8f, 1, 1, 0.8f, 0.45f };
			for (int s = 0; s < xs.Length - 1; s++)
			{
				bool body = s == 2;
				for (int j = 0; j < 12; j++)
				{
					float a0 = Mathf.Deg2Rad * (-15 + 30 * j), a1 = Mathf.Deg2Rad * (-15 + 30 * (j + 1));
					Vector3 A(float x, float sc, float a) => new Vector3(cx + x, yC + rc * sc * Mathf.Sin(a), rc * sc * Mathf.Cos(a));
					Color c = IndustryPiece.White;
					if (body && (j == 2 || j == 3))
					{
						c = IndustryPiece.Solar;
					}

					float am = (a0 + a1) / 2;
					p.Quad(A(xs[s], scale[s], a0), A(xs[s + 1], scale[s + 1], a0), A(xs[s + 1], scale[s + 1], a1), A(xs[s], scale[s], a1), new Vector3(0, Mathf.Sin(am), Mathf.Cos(am)), c);
				}
			}

			foreach (float end in new[] { -1f, 1f })
			{
				Vector3[] ring = new Vector3[12];
				for (int j = 0; j < 12; j++)
				{
					float a = Mathf.Deg2Rad * (-15 + 30 * j);
					ring[j] = new Vector3(cx + end * (length / 2 + 0.7f), yC + rc * 0.45f * Mathf.Sin(a), rc * 0.45f * Mathf.Cos(a));
				}

				p.Poly(ring, new Vector3(end, 0, 0), IndustryPiece.White);
			}

			p.Collide(new Vector3(cx - length / 2, yC - r, -r), new Vector3(cx + length / 2, yC + r, r));
			p.WallQuad(new Vector3(cx - length * 0.2f - 0.2f, 0, r), Vector3.forward, length * 0.34f, 0.5f, 0.03f, IndustryPiece.Glass, yC - 0.25f);
			p.WallQuad(new Vector3(cx + length * 0.2f + 0.2f, 0, r), Vector3.forward, length * 0.34f, 0.5f, 0.03f, IndustryPiece.Glass, yC - 0.25f);
			foreach (float lx in new[] { -length / 2 + 0.9f, length / 2 - 0.9f })
			{
				foreach (float side in new[] { -1f, 1f })
				{
					p.Strut(new Vector3(cx + lx, 0.1f, side * (r + 0.6f)), new Vector3(cx + lx, yC - r * 0.9f, side * r * 0.5f), 0.14f, IndustryPiece.Steel);
					p.Box(new Vector3(cx + lx - 0.3f, 0, side * (r + 0.6f) - 0.3f), new Vector3(cx + lx + 0.3f, 0.1f, side * (r + 0.6f) + 0.3f), IndustryPiece.Concrete);
				}
			}
		}
	}

	/// A radio and weather mast: a slim tapered mast on a pad with three guys, a dish, an instrument box, an
	/// anemometer and vane at the tip, and a louvred screen on legs at the foot.
	[GeoNode("World/Polar Mast")]
	public class PolarMastNode : GeoNode
	{
		public override void Define()
		{
			InFloat("Height", 12);
			InInt("Seed");
			OutGeometry("Mesh");
		}

		public override void Run(NodeContext ctx)
		{
			IndustryPiece p = new IndustryPiece(ctx.Int("Seed"));
			BuildInto(p, ctx.Float("Height"));
			ctx.Set("Mesh", p.Finish());
		}

		public static void BuildInto(IndustryPiece p, float height)
		{
			height = Mathf.Clamp(height, 6, 30);
			p.Solid(new Vector3(-0.7f, 0, -0.7f), new Vector3(0.7f, 0.4f, 0.7f), IndustryPiece.Concrete);
			p.Cyl(new Vector3(0, 0.4f, 0), 0.22f, height - 0.4f, 8, IndustryPiece.White, 0.1f);
			for (int k = 0; k < 3; k++)
			{
				float a = Mathf.Deg2Rad * (90 + 120 * k + 30 * p.H(3));
				Vector3 anchor = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * height * 0.55f;
				p.Strut(new Vector3(0, height * 0.8f, 0), anchor + Vector3.up * 0.3f, 0.04f, IndustryPiece.Steel);
				p.Box(anchor + new Vector3(-0.3f, 0, -0.3f), anchor + new Vector3(0.3f, 0.3f, 0.3f), IndustryPiece.Concrete);
			}

			p.WallBox(new Vector3(0, 0, 0.12f), Vector3.forward, 0.5f, 0.6f, 0.35f, IndustryPiece.White, height * 0.45f);
			p.PushRot(new Vector3(0.1f, height * 0.7f, 0), Quaternion.Euler(75, 0, 0) * Quaternion.Euler(0, 0, -90));
			p.Cyl(Vector3.zero, 0.12f, 0.5f, 8, IndustryPiece.White, 0.9f);
			p.Pop();
			p.Cyl(new Vector3(0, height, 0), 0.04f, 0.8f, 5, IndustryPiece.Steel);
			p.Strut(new Vector3(-0.5f, height + 0.6f, 0), new Vector3(0.5f, height + 0.6f, 0), 0.04f, IndustryPiece.Steel);
			p.Box(new Vector3(-0.6f, height + 0.52f, -0.05f), new Vector3(-0.45f, height + 0.68f, 0.05f), IndustryPiece.White);
			p.Box(new Vector3(0.45f, height + 0.58f, -0.4f), new Vector3(0.52f, height + 0.76f, 0.4f), IndustryPiece.White);

			// The screen at the foot
			foreach (float x in new[] { 1.8f, 2.6f })
			{
				foreach (float z in new[] { 0.9f, 1.5f })
				{
					p.Box(new Vector3(x - 0.04f, 0, z - 0.04f), new Vector3(x + 0.04f, 1.0f, z + 0.04f), IndustryPiece.White);
				}
			}

			p.Box(new Vector3(1.7f, 1.0f, 0.8f), new Vector3(2.7f, 1.6f, 1.6f), IndustryPiece.White);
			for (int k = 0; k < 3; k++)
			{
				p.WallBox(new Vector3(2.2f, 0, 1.6f), Vector3.forward, 0.9f, 0.04f, 0.06f, IndustryPiece.SolarFrame, 1.1f + k * 0.15f);
			}
		}
	}

	/// An open timber drying barn: posts and beams under a pitched roof (turf on the back slope, solar on the front)
	/// over neat stacks of sawn boards separated by stickers, with a paved yard in front holding cross-stacked
	/// boards and a tidy log deck.
	[GeoNode("World/Timber Yard")]
	public class TimberYardNode : GeoNode
	{
		public override void Define()
		{
			InFloat("Width", 28);
			InFloat("Depth", 22);
			InInt("Seed");
			OutGeometry("Mesh");
		}

		public override void Run(NodeContext ctx)
		{
			ctx.Set("Mesh", Build(ctx.Float("Width"), ctx.Float("Depth"), ctx.Int("Seed")));
		}

		public static Geometry Build(float width, float depth, int seed)
		{
			width = Mathf.Clamp(width, 18, 60);
			depth = Mathf.Clamp(depth, 16, 50);
			IndustryPiece p = new IndustryPiece(seed);
			float bx0 = -width / 2 + 1, bx1 = width / 2 - 1;
			float bz0 = -depth / 2 + 1, bz1 = bz0 + 8.5f;
			const float eaves = 4.4f;

			p.Box(new Vector3(-width / 2, 0, bz0 - 0.5f), new Vector3(width / 2, 0.1f, depth / 2), IndustryPiece.Concrete);
			p.Collide(new Vector3(-width / 2, 0, bz0 - 0.5f), new Vector3(width / 2, 0.1f, depth / 2));

			// The frame: a post at each bay, a beam along each side, the roof above
			int bays = Mathf.Max(3, Mathf.RoundToInt((bx1 - bx0) / 4.4f));
			float bay = (bx1 - bx0) / bays;
			for (int k = 0; k <= bays; k++)
			{
				float x = bx0 + k * bay;
				foreach (float z in new[] { bz0 + 0.15f, bz1 - 0.15f })
				{
					p.Solid(new Vector3(x - 0.15f, 0.1f, z - 0.15f), new Vector3(x + 0.15f, eaves, z + 0.15f), IndustryPiece.Timber);
				}

				p.Box(new Vector3(x - 0.1f, eaves - 0.3f, bz0), new Vector3(x + 0.1f, eaves, bz1), IndustryPiece.DarkTimber);
			}

			foreach (float z in new[] { bz0 + 0.15f, bz1 - 0.15f })
			{
				p.Box(new Vector3(bx0, eaves - 0.35f, z - 0.1f), new Vector3(bx1, eaves - 0.1f, z + 0.1f), IndustryPiece.DarkTimber);
			}

			p.Gable(bx0, bx1, bz0, bz1, eaves, 1.9f, 0.6f, IndustryPiece.Turf, true);

			// The drying stacks: two rows, a stack in each bay, each on bearers with stickers showing on its faces
			for (int row = 0; row < 2; row++)
			{
				float zc = Mathf.Lerp(bz0, bz1, row == 0 ? 0.28f : 0.72f);
				for (int k = 0; k < bays; k++)
				{
					float cx = bx0 + (k + 0.5f) * bay;
					float height = 1.8f + 0.4f * Mathf.Round(p.H(30 + row * 20 + k) * 3);
					Stack(p, new Vector3(cx, 0.1f, zc), bay - 0.9f, 1.5f, height);
				}
			}

			// The yard: cross-stacked boards and a log deck
			float yz = bz1 + 2.5f;
			int crib = Mathf.Clamp(Mathf.FloorToInt(width / 8f), 2, 5);
			for (int k = 0; k < crib; k++)
			{
				float cx = -width / 2 + 4 + k * 6f;
				if (cx > width / 2 - 8)
				{
					break;
				}

				Stack(p, new Vector3(cx, 0.1f, yz + 1.6f), 3.2f, 2.2f, 1.2f + 0.4f * Mathf.Round(p.H(80 + k) * 2));
			}

			float lx = width / 2 - 3.4f, lz = depth / 2 - 6;
			for (int row = 0; row < 3; row++)
			{
				int count = 4 - row;
				for (int k = 0; k < count; k++)
				{
					float x = lx + (k - (count - 1) / 2f) * 0.62f;
					float y = 0.4f + row * 0.54f;
					p.Pipe(new Vector3(x, y, lz), new Vector3(x, y, lz + 4.2f), 0.3f, 6, IndustryPiece.Timber);
				}
			}

			p.Collide(new Vector3(lx - 1.3f, 0.1f, lz), new Vector3(lx + 1.3f, 1.7f, lz + 4.2f));
			p.Box(new Vector3(lx - 1.5f, 0.1f, lz + 0.3f), new Vector3(lx + 1.5f, 0.3f, lz + 0.6f), IndustryPiece.DarkTimber);
			p.Box(new Vector3(lx - 1.5f, 0.1f, lz + 3.5f), new Vector3(lx + 1.5f, 0.3f, lz + 3.8f), IndustryPiece.DarkTimber);
			return p.Finish();
		}

		/// A stack of sawn boards on two bearers: a pale body with a dark sticker line between every layer on its faces
		private static void Stack(IndustryPiece p, Vector3 floorCentre, float length, float depth, float height)
		{
			float x0 = floorCentre.x - length / 2, x1 = floorCentre.x + length / 2, z0 = floorCentre.z - depth / 2, z1 = floorCentre.z + depth / 2;
			float y = floorCentre.y;
			p.Box(new Vector3(x0 + 0.2f, y, z0 + 0.1f), new Vector3(x0 + 0.5f, y + 0.18f, z1 - 0.1f), IndustryPiece.DarkTimber);
			p.Box(new Vector3(x1 - 0.5f, y, z0 + 0.1f), new Vector3(x1 - 0.2f, y + 0.18f, z1 - 0.1f), IndustryPiece.DarkTimber);
			p.Solid(new Vector3(x0, y + 0.18f, z0), new Vector3(x1, y + height, z1), IndustryPiece.CutWood);
			int layers = Mathf.Max(3, Mathf.FloorToInt((height - 0.18f) / 0.22f));
			float step = (height - 0.18f) / layers;
			for (int k = 1; k < layers; k++)
			{
				float ly = y + 0.18f + k * step - 0.025f;
				p.WallQuad(new Vector3(floorCentre.x, 0, z1), Vector3.forward, length, 0.05f, 0.012f, IndustryPiece.DarkTimber, ly);
				p.WallQuad(new Vector3(x0, 0, floorCentre.z), Vector3.left, depth - 0.04f, 0.05f, 0.012f, IndustryPiece.DarkTimber, ly);
				p.WallQuad(new Vector3(x1, 0, floorCentre.z), Vector3.right, depth - 0.04f, 0.05f, 0.012f, IndustryPiece.DarkTimber, ly);
			}
		}
	}
}
