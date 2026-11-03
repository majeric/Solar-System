using UnityEngine;
using GeometryNodes;

namespace Heliopause.GeometryNodes
{
	/// A small hydro station: a raised stone-banked leat flowing along +x over a weir (the overflow falls to a lower
	/// reach), a footbridge on the weir, an intake on the far bank, a steel penstock behind the bank and a turbine
	/// house with a planted roof, solar and blue glass. Width is the leat's length, Depth the plot's.
	[GeoNode("World/Small Hydro")]
	public class SmallHydroNode : GeoNode
	{
		public override void Define()
		{
			InFloat("Width", 24);
			InFloat("Depth", 20);
			InInt("Seed");
			OutGeometry("Mesh");
		}

		public override void Run(NodeContext ctx)
		{
			ctx.Set("Mesh", Build(ctx.Float("Width"), ctx.Float("Depth"), ctx.Int("Seed")));
		}

		public static Geometry Build(float width, float depth, int seed)
		{
			width = Mathf.Clamp(width, 20, 60);
			depth = Mathf.Clamp(depth, 18, 40);
			IndustryPiece p = new IndustryPiece(seed);
			float x0 = -width / 2, x1 = width / 2;
			const float cw = 3.2f, bank = 0.8f, bankHeight = 1.6f, high = 1.3f, low = 0.62f;

			// The leat: a stone bed, banks, the upper pool and the lower reach
			p.Box(new Vector3(x0, 0, -cw - 0.05f), new Vector3(x1, 0.5f, cw + 0.05f), IndustryPiece.StoneDark);
			p.Collide(new Vector3(x0, 0, -cw), new Vector3(x1, 0.5f, cw));
			p.Solid(new Vector3(x0, 0, -cw - bank), new Vector3(x1, bankHeight, -cw), IndustryPiece.Stone);
			p.Solid(new Vector3(x0, 0, cw), new Vector3(x1, bankHeight, cw + bank), IndustryPiece.Stone);
			p.Box(new Vector3(x0, bankHeight - 0.002f, -cw - bank), new Vector3(x1, bankHeight + 0.12f, -cw - bank + 0.3f), IndustryPiece.StoneLight);
			p.Box(new Vector3(x0, bankHeight - 0.002f, cw + bank - 0.3f), new Vector3(x1, bankHeight + 0.12f, cw + bank), IndustryPiece.StoneLight);
			p.SheetQuad(new Vector3(x0, high, cw), new Vector3(x0, high, -cw), new Vector3(-0.502f, high, -cw), new Vector3(-0.502f, high, cw), Vector3.up, high - 0.502f, IndustryPiece.Water);
			p.SheetQuad(new Vector3(1.9f, low, cw), new Vector3(1.9f, low, -cw), new Vector3(x1, low, -cw), new Vector3(x1, low, cw), Vector3.up, low - 0.502f, IndustryPiece.Water);

			// The weir: a concrete wall with a sloping apron; the overflow is a slim sheet of water on it
			p.Solid(new Vector3(-0.5f, 0, -cw), new Vector3(0.5f, high, cw), IndustryPiece.Concrete);
			// The apron is a wedge starting a hair inside the weir (so it shares no edge with it), down into the bed
			float crestX = 0.49f, crestY = high + (high - (low - 0.05f)) / 1.4f * 0.01f;
			Vector3 crestA = new Vector3(crestX, crestY, cw), crestB = new Vector3(crestX, crestY, -cw);
			Vector3 footA = new Vector3(1.9f, low - 0.05f, cw), footB = new Vector3(1.9f, low - 0.05f, -cw);
			p.Sheet(new[] { crestA, footA, footB, crestB }, new Vector3(0.45f, 1, 0), 0.5f, IndustryPiece.Concrete);
			Vector3 lift = new Vector3(0.03f, 0.04f, 0);
			p.Sheet(new[] { crestA + lift, footA + lift, footB + lift, crestB + lift }, new Vector3(0.45f, 1, 0), 0.03f, IndustryPiece.Water);
			p.Box(new Vector3(1.55f, low - 0.05f, -cw), new Vector3(2.1f, low + 0.18f, cw), IndustryPiece.White);

			// The footbridge over the weir
			p.Box(new Vector3(-0.6f, 2.1f, -cw - bank), new Vector3(0.6f, 2.22f, cw + bank), IndustryPiece.Timber);
			p.Collide(new Vector3(-0.6f, 2.1f, -cw - bank), new Vector3(0.6f, 2.22f, cw + bank));
			foreach (float z in new[] { -cw - bank + 0.2f, cw + bank - 0.2f })
			{
				p.Box(new Vector3(-0.5f, bankHeight, z - 0.2f), new Vector3(0.5f, 2.1f, z + 0.2f), IndustryPiece.Concrete);
			}

			foreach (float sx in new[] { -0.55f, 0.55f })
			{
				p.Box(new Vector3(sx - 0.03f, 3.1f, -cw - bank), new Vector3(sx + 0.03f, 3.16f, cw + bank), IndustryPiece.Cyan);
				for (int k = 0; k <= 4; k++)
				{
					float z = Mathf.Lerp(-cw - bank + 0.1f, cw + bank - 0.1f, k / 4f);
					p.Box(new Vector3(sx - 0.03f, 2.22f, z - 0.03f), new Vector3(sx + 0.03f, 3.1f, z + 0.03f), IndustryPiece.White);
				}
			}

			// The intake and the penstock behind the far bank, resting on saddles
			float ix = -5f;
			p.Solid(new Vector3(ix - 1.2f, 0, -cw - bank - 1.4f), new Vector3(ix + 1.2f, 1.9f, -cw - bank), IndustryPiece.Concrete);
			p.WallQuad(new Vector3(ix, 0, -cw), Vector3.forward, 1.6f, 0.8f, 0.03f, IndustryPiece.Opening, 0.55f);
			float pz = -cw - bank - 1.1f;
			p.Cyl(new Vector3(ix, 1.9f, pz), 0.6f, 0.3f, 8, IndustryPiece.Steel);
			float hx0 = 3f;
			p.Pipe(new Vector3(ix, 1.2f, pz), new Vector3(hx0, 1.2f, pz), 0.5f, 8, IndustryPiece.Steel);
			for (float x = ix + 1.5f; x < hx0 - 0.5f; x += 2.6f)
			{
				p.Box(new Vector3(x - 0.3f, 0, pz - 0.5f), new Vector3(x + 0.3f, 0.75f, pz + 0.5f), IndustryPiece.Concrete);
			}

			// The turbine house
			float hx1 = hx0 + 7.5f, hz1 = -cw - bank - 0.2f, hz0 = hz1 - 5f;
			p.Solid(new Vector3(hx0, 0, hz0), new Vector3(hx1, 3.8f, hz1), IndustryPiece.White);
			p.PlantedRoof(new Vector3(hx0 - 0.2f, 3.8f, hz0 - 0.2f), new Vector3(hx1 + 0.2f, 3.8f, hz1 + 0.2f), 2, 400);
			Vector3 corner = new Vector3(hx0 + 1.2f, 4.45f, hz1 - 1f);
			p.SolarArray(corner, new Vector3(hx1 - hx0 - 2.4f, 0, 0), new Vector3(0, 0.55f, -2.2f), 4, 2, new Vector3(0, 1.2f, 0.55f).normalized);
			foreach (float x in new[] { corner.x + 0.2f, hx1 - 1.4f })
			{
				p.Box(new Vector3(x, 4.2f, corner.z - 2.3f), new Vector3(x + 0.12f, 5.0f, corner.z - 2.18f), IndustryPiece.SolarFrame);
			}

			for (int k = 0; k < 3; k++)
			{
				p.WallQuad(new Vector3(hx0 + 1.6f + k * 2.2f, 0, hz0), Vector3.back, 1.4f, 1.0f, 0.03f, IndustryPiece.Glass, 1.9f);
			}

			p.WallQuad(new Vector3(hx1, 0, (hz0 + hz1) / 2), Vector3.right, 1.6f, 2.5f, 0.03f, IndustryPiece.Opening);
			p.WallQuad(new Vector3(7.2f, 0, -cw), Vector3.forward, 2.0f, 1.0f, 0.03f, IndustryPiece.Opening, 0.45f);
			return p.Finish();
		}
	}

	/// A lighthouse: a white tapered tower on a stone plinth, a gallery with cyan rails, a glazed lantern room with a
	/// real point light and an emissive lens under a solar-clad dome, and a keeper's cottage with a planted solar roof
	/// joined to the porch by a path. Height is the tower's.
	[GeoNode("World/Working Lighthouse")]
	public class WorkingLighthouseNode : GeoNode
	{
		public static readonly Color LampLight = new(1f, 0.9f, 0.7f);

		public override void Define()
		{
			InFloat("Height", 26);
			InInt("Seed");
			OutGeometry("Mesh");
		}

		public override void Run(NodeContext ctx)
		{
			ctx.Set("Mesh", Build(ctx.Float("Height"), ctx.Int("Seed")));
		}

		public static Geometry Build(float height, int seed)
		{
			height = Mathf.Clamp(height, 14, 50);
			IndustryPiece p = new IndustryPiece(seed);
			float rb = Mathf.Clamp(height * 0.12f, 2.4f, 5), rt = rb * 0.62f;
			float Radius(float y) => Mathf.Lerp(rb, rt, y / height);

			p.Cyl(Vector3.zero, rb + 0.9f, 0.9f, 12, IndustryPiece.StoneLight);
			p.Cyl(new Vector3(0, 0.9f, 0), rb, height - 0.9f, 12, IndustryPiece.White, rt);
			p.Collide(new Vector3(-rb, 0, -rb), new Vector3(rb, height, rb));

			// The porch and the slit windows, turned about the tower by the seed
			p.WallBox(new Vector3(0, 0, rb + 0.2f), Vector3.forward, 1.6f, 2.4f, 0.6f, IndustryPiece.Cream);
			p.WallQuad(new Vector3(0, 0, rb + 0.8f), Vector3.forward, 1.0f, 1.9f, 0.02f, IndustryPiece.Opening);
			foreach (float f in new[] { 0.3f, 0.55f, 0.8f })
			{
				p.Push(Vector3.zero, 70 * p.H(5) + f * 200);
				float y = height * f;
				p.WallQuad(new Vector3(0, 0, Radius(y) * 0.966f - 0.02f), Vector3.forward, 0.4f, 1.0f, 0.04f, IndustryPiece.Opening, y);
				p.Pop();
			}

			// The gallery
			float gr = rt + 1.0f;
			p.Cyl(new Vector3(0, height, 0), gr, 0.3f, 12, IndustryPiece.StoneLight);
			for (int k = 0; k < 12; k++)
			{
				float a0 = Mathf.PI * 2 * k / 12, a1 = Mathf.PI * 2 * (k + 1) / 12;
				Vector3 v0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)) * (gr - 0.1f), v1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1)) * (gr - 0.1f);
				p.Box(v0 + new Vector3(-0.03f, height + 0.3f, -0.03f), v0 + new Vector3(0.03f, height + 1.25f, 0.03f), IndustryPiece.White);
				p.Strut(v0 + Vector3.up * (height + 1.25f), v1 + Vector3.up * (height + 1.25f), 0.07f, IndustryPiece.Cyan);
			}

			// The lantern room, its lens, the lamp and the dome
			float lr = rt * 0.72f, lanternBase = height + 0.3f, lanternHeight = 2.4f;
			p.Cyl(new Vector3(0, lanternBase, 0), rt * 0.8f, 0.3f, 12, IndustryPiece.Cream);
			p.Cyl(new Vector3(0, lanternBase + 0.3f, 0), lr, lanternHeight, 12, IndustryPiece.Lantern);
			for (int k = 0; k < 6; k++)
			{
				float a = Mathf.PI * 2 * k / 6;
				Vector3 at = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * lr;
				p.Box(at + new Vector3(-0.05f, lanternBase + 0.3f, -0.05f), at + new Vector3(0.05f, lanternBase + 0.3f + lanternHeight, 0.05f), IndustryPiece.White);
			}

			p.Cyl(new Vector3(0, lanternBase + 0.6f, 0), 0.4f, 1.3f, 8, IndustryPiece.Lantern);
			float domeBase = lanternBase + 0.3f + lanternHeight;
			p.Cyl(new Vector3(0, domeBase, 0), lr + 0.25f, 1.3f, 12, IndustryPiece.Solar, 0.14f);
			p.Cyl(new Vector3(0, domeBase + 1.3f, 0), 0.04f, 0.9f, 5, IndustryPiece.Steel);
			p.Light(new Vector3(0, lanternBase + 1.25f, 0), LampLight, 90f, 4f, "Lighthouse lamp");

			// The keeper's cottage and the path to the porch
			float cx = rb + 7.5f, cz = rb + 5f;
			p.Solid(new Vector3(cx - 4, 0, cz - 2.5f), new Vector3(cx + 4, 2.8f, cz + 2.5f), IndustryPiece.White);
			p.Box(new Vector3(cx - 4.1f, 0, cz - 2.6f), new Vector3(cx + 4.1f, 0.35f, cz + 2.6f), IndustryPiece.StoneDark);
			p.Gable(cx - 4, cx + 4, cz - 2.5f, cz + 2.5f, 2.8f, 1.7f, 0.5f, IndustryPiece.Turf, true);
			p.WallQuad(new Vector3(cx - 2.2f, 0, cz + 2.5f), Vector3.forward, 1.0f, 2.0f, 0.02f, IndustryPiece.Opening);
			p.WallQuad(new Vector3(cx + 0.6f, 0, cz + 2.5f), Vector3.forward, 1.5f, 1.1f, 0.03f, IndustryPiece.Glass, 0.9f);
			p.WallQuad(new Vector3(cx + 2.8f, 0, cz + 2.5f), Vector3.forward, 1.1f, 1.1f, 0.03f, IndustryPiece.Glass, 0.9f);
			for (int k = 0; k < 3; k++)
			{
				p.Blob(new Vector3(cx - 0.4f + k * 2.2f, 0.4f, cz + 3.1f), new Vector3(0.7f, 0.45f, 0.5f), IndustryPiece.Shrub, 600 + k);
			}

			float pz = cz + 3.8f;
			p.Box(new Vector3(-0.7f, 0, rb + 0.8f), new Vector3(0.7f, 0.06f, pz - 0.7f), IndustryPiece.Concrete);
			p.Box(new Vector3(-0.7f, 0, pz - 1.4f), new Vector3(cx - 2.2f + 0.7f, 0.06f, pz), IndustryPiece.Concrete);
			p.Box(new Vector3(cx - 2.9f, 0, cz + 2.5f), new Vector3(cx - 1.5f, 0.06f, pz - 0.7f), IndustryPiece.Concrete);
			return p.Finish();
		}
	}
}
