using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes
{
	/// A round dry-stone sheepfold with a timber gate between stone posts, a curved inner pen, and a small stone
	/// shelter outside with a planted, solar-roofed lean-to roof. The gate faces +z; Radius is the fold's.
	[GeoNode("World/Sheepfold")]
	public class SheepfoldNode : GeoNode
	{
		public override void Define()
		{
			InFloat("Radius", 9);
			InInt("Seed");
			OutGeometry("Mesh");
		}

		public override void Run(NodeContext ctx)
		{
			ctx.Set("Mesh", Build(ctx.Float("Radius"), ctx.Int("Seed")));
		}

		public static Geometry Build(float radius, int seed)
		{
			radius = Mathf.Clamp(radius, 5, 20);
			IndustryPiece p = new IndustryPiece(seed);
			float gap = Mathf.Asin(1.2f / radius);
			float gate = Mathf.PI / 2;
			p.WallArc(Vector3.zero, radius, gate + gap, gate + Mathf.PI * 2 - gap, 0.62f, 1.2f, IndustryPiece.Stone, IndustryPiece.StoneLight, 1);

			// The inner pen: a curved partition across the back, closed to the outer wall at both ends
			float inner = radius * 0.5f;
			float a0 = Mathf.Deg2Rad * 205, a1 = Mathf.Deg2Rad * 335;
			p.WallArc(Vector3.zero, inner, a0, a1, 0.5f, 1.0f, IndustryPiece.Stone, IndustryPiece.StoneDark, 300);
			foreach (float a in new[] { a0, a1 })
			{
				Vector3 dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
				p.WallRun(dir * inner, dir * (radius - 0.3f), 0.5f, 1.0f, IndustryPiece.Stone);
			}

			// The gate: stone posts at the gap and a timber leaf, hung open by the seed
			foreach (float side in new[] { -1f, 1f })
			{
				Vector3 at = new Vector3(side * 1.2f, 0, radius * Mathf.Cos(gap));
				p.Solid(at + new Vector3(-0.3f, 0, -0.3f), at + new Vector3(0.3f, 1.6f, 0.3f), IndustryPiece.StoneLight);
				p.Box(at + new Vector3(-0.36f, 1.6f, -0.36f), at + new Vector3(0.36f, 1.72f, 0.36f), IndustryPiece.StoneDark);
			}

			p.Push(new Vector3(-1.2f + 0.3f, 0, radius * Mathf.Cos(gap)), 10 + 55 * p.H(7));
			float leaf = 1.7f;
			foreach (float y in new[] { 0.2f, 0.62f, 1.04f })
			{
				p.Box(new Vector3(0, y, -0.04f), new Vector3(leaf, y + 0.1f, 0.04f), IndustryPiece.Timber);
			}

			p.Box(new Vector3(0, 0.2f, -0.05f), new Vector3(0.1f, 1.14f, 0.05f), IndustryPiece.DarkTimber);
			p.Box(new Vector3(leaf - 0.1f, 0.2f, -0.05f), new Vector3(leaf, 1.14f, 0.05f), IndustryPiece.DarkTimber);
			p.Strut(new Vector3(0.05f, 0.25f, 0), new Vector3(leaf - 0.05f, 1.1f, 0), 0.07f, IndustryPiece.DarkTimber);
			p.Pop();

			// The shelter, outside the wall at the back left, its door facing outwards
			float angle = Mathf.Deg2Rad * (190 + 20 * p.H(11));
			Vector3 spot = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * (radius + 3.8f);
			p.Push(spot, Mathf.Atan2(Mathf.Cos(angle), Mathf.Sin(angle)) * Mathf.Rad2Deg);
			float w = 4.4f, d = 3.4f, front = 2.1f, back = 2.7f;
			p.MonoWalls(-w / 2, w / 2, -d / 2, d / 2, front, back, IndustryPiece.Stone);
			p.Box(new Vector3(-w / 2 - 0.05f, 0, -d / 2 - 0.05f), new Vector3(w / 2 + 0.05f, 0.35f, d / 2 + 0.05f), IndustryPiece.StoneDark);
			p.Collide(new Vector3(-w / 2, 0, -d / 2), new Vector3(w / 2, back, d / 2));
			p.WallQuad(new Vector3(-0.8f, 0, d / 2), Vector3.forward, 0.95f, 1.75f, 0.02f, IndustryPiece.Opening);
			p.WallBox(new Vector3(1.0f, 0, d / 2), Vector3.forward, 0.95f, 0.8f, 0.08f, IndustryPiece.DarkTimber, 1.0f);
			p.WallQuad(new Vector3(1.0f, 0, d / 2), Vector3.forward, 0.75f, 0.6f, 0.1f, IndustryPiece.Glass, 1.1f);
			p.Shed(-w / 2, w / 2, -d / 2, d / 2, front, back, 0.35f, IndustryPiece.Turf, true);
			p.Pop();
			return p.Finish();
		}
	}

	/// Shallow evaporation pans in a grid of low clay walls, some brimming, some raked into white windrows, with
	/// heaps of salt on a paved apron and a small rake shed. Width by Depth is the whole plot.
	[GeoNode("World/Salt Pans")]
	public class SaltPansNode : GeoNode
	{
		public override void Define()
		{
			InFloat("Width", 36);
			InFloat("Depth", 28);
			InInt("Seed");
			OutGeometry("Mesh");
		}

		public override void Run(NodeContext ctx)
		{
			ctx.Set("Mesh", Build(ctx.Float("Width"), ctx.Float("Depth"), ctx.Int("Seed")));
		}

		public static Geometry Build(float width, float depth, int seed)
		{
			width = Mathf.Clamp(width, 18, 80);
			depth = Mathf.Clamp(depth, 16, 60);
			IndustryPiece p = new IndustryPiece(seed);
			const float apron = 8;
			float fieldZ0 = -depth / 2, fieldZ1 = depth / 2 - apron;
			int cols = Mathf.Clamp(Mathf.RoundToInt(width / 6.5f), 2, 10);
			int rows = Mathf.Clamp(Mathf.RoundToInt((fieldZ1 - fieldZ0) / 5f), 2, 8);
			float cw = width / cols, cd = (fieldZ1 - fieldZ0) / rows;
			const float bund = 0.5f, bundHeight = 0.38f;

			// The pans: a clay bed, bunds on every grid line, then each pan's surface
			p.Box(new Vector3(-width / 2, 0, fieldZ0), new Vector3(width / 2, 0.12f, fieldZ1), IndustryPiece.Clay);
			p.Collide(new Vector3(-width / 2, 0, fieldZ0), new Vector3(width / 2, bundHeight, fieldZ1));
			for (int r = 0; r <= rows; r++)
			{
				float z = fieldZ0 + r * cd;
				p.Box(new Vector3(-width / 2, 0, z - bund / 2), new Vector3(width / 2, bundHeight, z + bund / 2), IndustryPiece.Clay);
			}

			for (int c = 0; c <= cols; c++)
			{
				float x = -width / 2 + c * cw;
				p.Box(new Vector3(x - bund / 2, 0, fieldZ0), new Vector3(x + bund / 2, bundHeight, fieldZ1), IndustryPiece.Clay);
			}

			for (int r = 0; r < rows; r++)
			{
				for (int c = 0; c < cols; c++)
				{
					float x0 = -width / 2 + c * cw + bund / 2, x1 = x0 + cw - bund;
					float z0 = fieldZ0 + r * cd + bund / 2, z1 = z0 + cd - bund;
					float state = p.H(40 + r * cols + c);
					if (state < 0.5f)
					{
						p.SheetQuad(new Vector3(x0, 0.26f, z1), new Vector3(x1, 0.26f, z1), new Vector3(x1, 0.26f, z0), new Vector3(x0, 0.26f, z0), Vector3.up, 0.14f, IndustryPiece.PanWater);
					}
					else
					{
						p.SheetQuad(new Vector3(x0, 0.2f, z1), new Vector3(x1, 0.2f, z1), new Vector3(x1, 0.2f, z0), new Vector3(x0, 0.2f, z0), Vector3.up, 0.08f, state < 0.8f ? IndustryPiece.Salt : IndustryPiece.StoneLight);
						if (state >= 0.8f)
						{
							for (int k = 1; k <= 2; k++)
							{
								float z = Mathf.Lerp(z0, z1, k / 3f);
								p.Box(new Vector3(x0 + 0.4f, 0.2f, z - 0.2f), new Vector3(x1 - 0.4f, 0.42f, z + 0.2f), IndustryPiece.Salt);
							}
						}
					}
				}
			}

			// The apron: paving, a timber walk along the pans, heaps of salt and the rake shed
			float apronZ0 = fieldZ1 + 0.5f, apronZ1 = depth / 2;
			p.Box(new Vector3(-width / 2, 0, apronZ0), new Vector3(width / 2, 0.1f, apronZ1), IndustryPiece.Concrete);
			p.Box(new Vector3(-width / 2, 0.1f, apronZ0 + 0.3f), new Vector3(width / 2, 0.16f, apronZ0 + 1.5f), IndustryPiece.Timber);
			int heaps = Mathf.Clamp(Mathf.RoundToInt(width / 11f), 2, 4);
			float heapZone = width * 0.55f;
			for (int k = 0; k < heaps; k++)
			{
				float x = -width / 2 + 2.6f + (heapZone - 5.2f) * (heaps == 1 ? 0.5f : k / (float)(heaps - 1));
				float radius = 1.6f + 0.6f * p.H(70 + k);
				float height = 1.3f + 0.7f * p.H(80 + k);
				Vector3 c = new Vector3(x, 0.1f, apronZ0 + 4.6f);
				p.Cyl(c, radius, height, 8, IndustryPiece.Salt, radius * 0.12f);
				p.Collide(c - new Vector3(radius * 0.8f, 0, radius * 0.8f), c + new Vector3(radius * 0.8f, height, radius * 0.8f));
			}

			float sx = width / 2 - 5.2f;
			float sz = apronZ0 + 4.6f;
			float sw = 7f, sd = 4.6f;
			p.MonoWalls(sx - sw / 2, sx + sw / 2, sz - sd / 2, sz + sd / 2, 2.6f, 3.2f, IndustryPiece.White);
			p.Collide(new Vector3(sx - sw / 2, 0, sz - sd / 2), new Vector3(sx + sw / 2, 3.2f, sz + sd / 2));
			p.WallQuad(new Vector3(sx - 1.6f, 0, sz + sd / 2), Vector3.forward, 1.8f, 2.1f, 0.02f, IndustryPiece.Opening);
			p.WallQuad(new Vector3(sx + 1.6f, 0, sz + sd / 2), Vector3.forward, 2.6f, 0.8f, 0.03f, IndustryPiece.Glass, 1.2f);
			p.Shed(sx - sw / 2, sx + sw / 2, sz - sd / 2, sz + sd / 2, 2.6f, 3.2f, 0.4f, IndustryPiece.Turf, true);
			return p.Finish();
		}
	}
}
