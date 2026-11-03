using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes
{
	/// A hillside cut into three benches, each a vertical pale face with darker strata bands and a flat tread, turf
	/// embankments at the sides and the uncut hill above. On the floor stand a small jib crane and an open
	/// stone-dressing shed with neatly stacked dressed blocks. The face is at the back (-z); Height is the cut's.
	[GeoNode("World/Quarry")]
	public class QuarryNode : GeoNode
	{
		public override void Define()
		{
			InFloat("Width", 26);
			InFloat("Depth", 26);
			InFloat("Height", 9);
			InInt("Seed");
			OutGeometry("Mesh");
		}

		public override void Run(NodeContext ctx)
		{
			ctx.Set("Mesh", Build(ctx.Float("Width"), ctx.Float("Depth"), ctx.Float("Height"), ctx.Int("Seed")));
		}

		public static Geometry Build(float width, float depth, float height, int seed)
		{
			width = Mathf.Clamp(width, 14, 70);
			depth = Mathf.Clamp(depth, 18, 70);
			height = Mathf.Clamp(height, 4.5f, 24);
			IndustryPiece p = new IndustryPiece(seed);
			const int benches = 3;
			float bh = height / benches, td = depth * 0.45f / benches;
			float x0 = -width / 2, x1 = width / 2;
			float backZ = -depth / 2;
			float frontZ = backZ + benches * td;

			for (int k = 1; k <= benches; k++)
			{
				float top = k * bh;
				float lower = (k - 1) * bh;
				float zf = backZ + (benches - k + 1) * td;
				Color face = Color.Lerp(IndustryPiece.StoneLight, IndustryPiece.Cream, p.H(k));

				// Each bench is a closed solid from the hill to its face: the pale face, the flat tread and the turf
				// embankments either side sloping to the ground. The backs are a few millimetres apart so no two share an edge
				Bench(p, x0, x1, backZ + 0.003f * k, zf, top, top * 1.4f, face);
				for (int s = 1; s <= 2; s++)
				{
					float y = lower + bh * (s / 3f) + (p.H(10 + k * 3 + s) - 0.5f) * 0.3f;
					p.Box(new Vector3(x0, y, zf), new Vector3(x1, y + 0.16f, zf + 0.06f), IndustryPiece.StoneDark);
				}

				p.Collide(new Vector3(x0, 0, backZ), new Vector3(x1, top, zf));
			}

			// The uncut hill above the top bench, turf over a short cut
			float hillTop = height + bh * 0.7f;
			p.Box(new Vector3(x0, 0, backZ - 9), new Vector3(x1, hillTop, backZ), IndustryPiece.Turf);
			p.SheetQuad(new Vector3(x0, height, backZ + 0.01f), new Vector3(x1, height, backZ + 0.01f), new Vector3(x1, hillTop, backZ + 0.01f), new Vector3(x0, hillTop, backZ + 0.01f), Vector3.forward, 0.006f, IndustryPiece.StoneLight);
			p.Box(new Vector3(x0, height, backZ + 0.012f), new Vector3(x1, height + 0.16f, backZ + 0.07f), IndustryPiece.StoneDark);
			for (int k = 0; k < 4; k++)
			{
				p.Blob(new Vector3(Mathf.Lerp(x0 + 2, x1 - 2, p.H(60 + k)), hillTop + 0.2f, backZ - 1.5f - 6 * p.H(70 + k)), new Vector3(1.4f, 0.9f, 1.4f), IndustryPiece.Shrub, 200 + k);
			}

			// The floor
			p.Box(new Vector3(x0 - 2, 0, frontZ), new Vector3(x1 + 2, 0.15f, depth / 2), IndustryPiece.Concrete);
			p.Collide(new Vector3(x0 - 2, 0, frontZ), new Vector3(x1 + 2, 0.15f, depth / 2));

			// The crane: a white mast on a pad, a jib over the floor towards the face, a counterweight, a hanging block
			float cx = width * 0.22f, cz = frontZ + 5.5f;
			float mast = Mathf.Min(11, height + 3.5f);
			p.Box(new Vector3(cx - 1.2f, 0.15f, cz - 1.2f), new Vector3(cx + 1.2f, 0.6f, cz + 1.2f), IndustryPiece.StoneDark);
			p.Solid(new Vector3(cx - 0.25f, 0.6f, cz - 0.25f), new Vector3(cx + 0.25f, mast, cz + 0.25f), IndustryPiece.White);
			p.Box(new Vector3(cx - 0.18f, mast, cz - 7.5f), new Vector3(cx + 0.18f, mast + 0.4f, cz + 2.5f), IndustryPiece.White);
			p.Strut(new Vector3(cx, mast - 1.2f, cz), new Vector3(cx, mast + 0.3f, cz - 5.5f), 0.1f, IndustryPiece.Steel);
			p.Box(new Vector3(cx - 0.5f, mast - 0.1f, cz + 1.7f), new Vector3(cx + 0.5f, mast + 1.0f, cz + 2.7f), IndustryPiece.Concrete);
			p.Box(new Vector3(cx + 0.25f, mast - 2.2f, cz - 0.4f), new Vector3(cx + 1.15f, mast - 0.6f, cz + 0.5f), IndustryPiece.White);
			p.WallQuad(new Vector3(cx + 0.7f, 0, cz - 0.4f), Vector3.back, 0.7f, 0.8f, 0.02f, IndustryPiece.Glass, mast - 1.9f);
			float hookZ = cz - 5.2f;
			p.Strut(new Vector3(cx, mast, hookZ), new Vector3(cx, 1.6f, hookZ), 0.05f, IndustryPiece.Steel);
			p.Box(new Vector3(cx - 0.6f, 0.4f, hookZ - 0.6f), new Vector3(cx + 0.6f, 1.6f, hookZ + 0.6f), IndustryPiece.StoneLight);

			// The dressing shed: back and side walls, posts along the open front, a planted solar roof, a bench and blocks
			float sx0 = -width * 0.38f, sx1 = sx0 + 9, sz0 = frontZ + 3.5f, sz1 = sz0 + 5.5f;
			p.Solid(new Vector3(sx0, 0, sz0), new Vector3(sx1, 3.0f, sz0 + 0.3f), IndustryPiece.White);
			p.Solid(new Vector3(sx0, 0, sz0), new Vector3(sx0 + 0.3f, 2.6f, sz1), IndustryPiece.White);
			p.Solid(new Vector3(sx1 - 0.3f, 0, sz0), new Vector3(sx1, 2.6f, sz1), IndustryPiece.White);
			p.Box(new Vector3(sx0 + 0.3f, 2.598f, sz0), new Vector3(sx0 + 0.3f + 0.01f, 3.0f, sz1), IndustryPiece.White);
			foreach (float x in new[] { sx0 + 0.1f, (sx0 + sx1) / 2, sx1 - 0.15f })
			{
				p.Box(new Vector3(x - 0.12f, 0, sz1 - 0.2f), new Vector3(x + 0.12f, 2.6f, sz1 + 0.04f), IndustryPiece.DarkTimber);
			}

			p.Shed(sx0, sx1, sz0, sz1, 2.6f, 3.0f, 0.5f, IndustryPiece.Turf, true);
			p.WallQuad(new Vector3((sx0 + sx1) / 2, 0, sz0 + 0.3f), Vector3.forward, 3.4f, 0.7f, 0.02f, IndustryPiece.Glass, 1.5f);
			p.Solid(new Vector3(sx0 + 1.2f, 0, sz0 + 1.0f), new Vector3(sx0 + 3.8f, 0.9f, sz0 + 2.0f), IndustryPiece.StoneLight);
			for (int k = 0; k < 3; k++)
			{
				float bx = sx0 + 5.2f + k * 1.15f;
				p.Box(new Vector3(bx, 0, sz0 + 0.9f), new Vector3(bx + 1.0f, 0.8f, sz0 + 1.9f), Color.Lerp(IndustryPiece.StoneLight, IndustryPiece.Cream, p.H(90 + k)));
			}

			p.Box(new Vector3(sx0 + 5.202f, 0.798f, sz0 + 0.902f), new Vector3(sx0 + 6.198f, 1.6f, sz0 + 1.898f), IndustryPiece.StoneLight);
			p.Collide(new Vector3(sx0 + 5.2f, 0, sz0 + 0.9f), new Vector3(sx0 + 7.5f, 1.6f, sz0 + 1.9f));
			return p.Finish();
		}

		/// A bench as a closed solid between the hill (zb) and its face (zf): a front rectangle in the face colour, a tread
		/// on top, and a turf embankment either side that slopes down to the ground over run
		private static void Bench(IndustryPiece p, float x0, float x1, float zb, float zf, float top, float run, Color face)
		{
			Color bank = IndustryPiece.Turf, tread = IndustryPiece.StoneLight;
			Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
			p.Quad(V(x0, 0, zf), V(x1, 0, zf), V(x1, top, zf), V(x0, top, zf), Vector3.forward, face);
			p.Poly(new[] { V(x0, top, zf), V(x0 - run, 0, zf), V(x0, 0, zf) }, Vector3.forward, bank);
			p.Poly(new[] { V(x1, top, zf), V(x1, 0, zf), V(x1 + run, 0, zf) }, Vector3.forward, bank);
			p.Quad(V(x0, 0, zb), V(x1, 0, zb), V(x1, top, zb), V(x0, top, zb), Vector3.back, face);
			p.Poly(new[] { V(x0, top, zb), V(x0 - run, 0, zb), V(x0, 0, zb) }, Vector3.back, bank);
			p.Poly(new[] { V(x1, top, zb), V(x1, 0, zb), V(x1 + run, 0, zb) }, Vector3.back, bank);
			p.Quad(V(x0, top, zb), V(x1, top, zb), V(x1, top, zf), V(x0, top, zf), Vector3.up, tread);
			p.Quad(V(x0 - run, 0, zb), V(x0, top, zb), V(x0, top, zf), V(x0 - run, 0, zf), new Vector3(-0.6f, 1, 0), bank);
			p.Quad(V(x1, top, zb), V(x1 + run, 0, zb), V(x1 + run, 0, zf), V(x1, top, zf), new Vector3(0.6f, 1, 0), bank);
			p.Quad(V(x0 - run, 0, zb), V(x0, 0, zb), V(x0, 0, zf), V(x0 - run, 0, zf), Vector3.down, bank);
			p.Quad(V(x0, 0, zb), V(x1, 0, zb), V(x1, 0, zf), V(x0, 0, zf), Vector3.down, face);
			p.Quad(V(x1, 0, zb), V(x1 + run, 0, zb), V(x1 + run, 0, zf), V(x1, 0, zf), Vector3.down, bank);
		}
	}

	/// A long kiln hall with a barrel-vault roof (a planted strip along its crown), clerestory glass, firing hatches and
	/// a tall brick chimney, with a row of drying sheds in front: open-sided, louvred along both long faces, each
	/// with a solar roof, and neat stacks of fired bricks on a paved yard.
	[GeoNode("World/Brickworks")]
	public class BrickworksNode : GeoNode
	{
		public override void Define()
		{
			InFloat("Width", 42);
			InFloat("Depth", 30);
			InInt("Seed");
			OutGeometry("Mesh");
		}

		public override void Run(NodeContext ctx)
		{
			ctx.Set("Mesh", Build(ctx.Float("Width"), ctx.Float("Depth"), ctx.Int("Seed")));
		}

		public static Geometry Build(float width, float depth, int seed)
		{
			width = Mathf.Clamp(width, 30, 80);
			depth = Mathf.Clamp(depth, 24, 50);
			IndustryPiece p = new IndustryPiece(seed);
			float zk = -depth / 2 + 5;
			float hx0 = -width / 2 + 6, hx1 = width / 2 - 1;
			const float half = 4f, wall = 4.4f, rise = 2.2f;

			// The kiln hall
			p.Solid(new Vector3(hx0, 0, zk - half), new Vector3(hx1, wall, zk + half), IndustryPiece.White, false);
			p.Collide(new Vector3(hx0, wall, zk - half * 0.8f), new Vector3(hx1, wall + rise * 0.8f, zk + half * 0.8f));
			const int steps = 8;
			Vector3[] arch = new Vector3[steps + 1];
			for (int i = 0; i <= steps; i++)
			{
				float a = Mathf.PI * i / steps;
				arch[i] = new Vector3(0, wall + rise * Mathf.Sin(a), zk - half * Mathf.Cos(a));
			}

			for (int i = 0; i < steps; i++)
			{
				Color roof = i == 3 || i == 4 ? IndustryPiece.Turf : IndustryPiece.White;
				Vector3 mid = (arch[i] + arch[i + 1]) / 2 - new Vector3(0, wall, zk);
				p.Quad(new Vector3(hx0, arch[i].y, arch[i].z), new Vector3(hx1, arch[i].y, arch[i].z), new Vector3(hx1, arch[i + 1].y, arch[i + 1].z), new Vector3(hx0, arch[i + 1].y, arch[i + 1].z), new Vector3(0, mid.y + 0.001f, mid.z), roof);
			}

			foreach (float ex in new[] { hx0, hx1 })
			{
				Vector3[] pts = new Vector3[steps + 1];
				for (int i = 0; i <= steps; i++)
				{
					pts[i] = new Vector3(ex, arch[i].y, arch[i].z);
				}

				p.Poly(pts, ex < 0 ? Vector3.left : Vector3.right, IndustryPiece.White);
			}

			p.WallQuad(new Vector3(hx1, 0, zk), Vector3.right, 3.2f, 3.4f, 0.03f, IndustryPiece.Opening);
			int windows = Mathf.FloorToInt((hx1 - hx0 - 2) / 3.2f);
			for (int k = 0; k < windows; k++)
			{
				float x = hx0 + 2 + k * 3.2f + 0.8f;
				p.WallQuad(new Vector3(x, 0, zk + half), Vector3.forward, 1.8f, 1.1f, 0.03f, IndustryPiece.Glass, 2.9f);
				p.WallQuad(new Vector3(x + 1.5f, 0, zk + half), Vector3.forward, 0.8f, 0.9f, 0.03f, IndustryPiece.Opening, 0.2f);
			}

			// The chimney, a plinth and a flue, in brick with one pale band and a corbelled cap
			float cx = -width / 2 + 3.2f, chimney = 26;
			p.Solid(new Vector3(cx - 1.9f, 0, zk - 1.9f), new Vector3(cx + 1.9f, 1.2f, zk + 1.9f), IndustryPiece.StoneDark);
			p.Box(new Vector3(cx, 1.2f, zk - 1f), new Vector3(hx0, 3.2f, zk + 1f), IndustryPiece.Brick);
			float r0 = 1.5f, r1 = 0.85f;
			float Radius(float y) => Mathf.Lerp(r0, r1, y / chimney);
			float corbel = Radius(chimney) + 0.15f;
			p.Lathe(new Vector3(cx, 0, zk), 8, (1.2f, r0, IndustryPiece.Brick), (15, Radius(15), IndustryPiece.Brick), (15.5f, Radius(15.5f), IndustryPiece.Cream),
				(chimney - 0.7f, Radius(chimney - 0.7f), IndustryPiece.Brick), (chimney - 0.7f, corbel, IndustryPiece.StoneLight), (chimney, corbel, IndustryPiece.StoneLight));
			p.Collide(new Vector3(cx - 1.5f, 0, zk - 1.5f), new Vector3(cx + 1.5f, chimney, zk + 1.5f));

			// The paved yard, with stacks of fired brick
			float yardZ0 = zk + half + 1.5f, yardZ1 = depth / 2;
			p.Box(new Vector3(-width / 2, 0, yardZ0), new Vector3(width / 2, 0.08f, yardZ1), IndustryPiece.Concrete);
			for (int k = 0; k < 4; k++)
			{
				float x = hx0 + 3 + k * 4.4f;
				float h = 1.2f + 0.3f * p.H(20 + k);
				p.Solid(new Vector3(x, 0.08f, yardZ0 + 1), new Vector3(x + 2.6f, h, yardZ0 + 2.2f), IndustryPiece.Brick);
				p.Box(new Vector3(x, h * 0.5f, yardZ0 + 2.2f), new Vector3(x + 2.6f, h * 0.5f + 0.06f, yardZ0 + 2.23f), IndustryPiece.StoneDark);
			}

			// The drying sheds
			int sheds = Mathf.Clamp(Mathf.FloorToInt(width / 13), 2, 5);
			float sw = (width - 2) / sheds - 1.2f, sd = 5.4f;
			float sz1 = yardZ1 - 1.5f, sz0 = sz1 - sd;
			for (int s = 0; s < sheds; s++)
			{
				float x0 = -width / 2 + 1 + s * (sw + 1.2f), x1 = x0 + sw;
				float top = 3.0f;
				p.Box(new Vector3(x0, 0.08f, sz0), new Vector3(x1, 0.14f, sz1), IndustryPiece.StoneLight);
				int posts = Mathf.Max(2, Mathf.CeilToInt(sw / 3.5f) + 1);
				for (int k = 0; k < posts; k++)
				{
					float x = Mathf.Lerp(x0 + 0.1f, x1 - 0.1f, k / (float)(posts - 1));
					foreach (float z in new[] { sz0 + 0.1f, sz1 - 0.1f })
					{
						p.Solid(new Vector3(x - 0.1f, 0, z - 0.1f), new Vector3(x + 0.1f, top, z + 0.1f), IndustryPiece.Timber);
					}
				}

				foreach (float z in new[] { sz0 + 0.1f, sz1 - 0.1f })
				{
					for (int k = 0; k < 8; k++)
					{
						float y = 0.35f + k * 0.32f;
						p.Oriented(new Vector3((x0 + x1) / 2, y, z), new Vector3(sw - 0.3f, 0.22f, 0.04f), Quaternion.Euler(z > sz0 + 1 ? -35 : 35, 0, 0), IndustryPiece.Timber);
					}
				}

				p.Shed(x0, x1, sz0, sz1, top, top + 0.8f, 0.45f, IndustryPiece.Turf, true);
				p.Box(new Vector3(x0 + 1, 0.14f, sz0 + 1.2f), new Vector3(x1 - 1, 1.5f, sz0 + 2.2f), IndustryPiece.Tile);
				p.Box(new Vector3(x0 + 1, 0.14f, sz1 - 2.2f), new Vector3(x1 - 1, 1.5f, sz1 - 1.2f), IndustryPiece.Tile);
			}

			return p.Finish();
		}
	}
}
