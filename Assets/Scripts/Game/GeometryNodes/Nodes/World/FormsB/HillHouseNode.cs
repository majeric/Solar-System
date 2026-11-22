using UnityEngine;
using GeometryNodes;
using static Heliopause.GeometryNodes.FormKitB;

namespace Heliopause.GeometryNodes
{
	/// Carrowmoor's hill-town house (Italian hill towns, Alpine terraced villages): tall and narrow, a stone ground
	/// floor under rendered storeys that step back up the slope one after another, each setback a planted terrace
	/// behind a low parapet with a glazed door onto it. The back is flush to the hill (z = -Depth / 2); Step is how far
	/// each storey draws back, so a steeper hill wants a bigger step. A planted flat roof tops it, with tilted solar on legs and
	/// shrubs along its front, in place of the low pitched roof it had (Majeric, 2026-11-21: "no pitched roofs at all";
	/// docs/solarpunk-building-review.md); the render is whiter. Windows on the front and both sides of every storey, and on the back
	/// of every storey above the ground floor, which alone is against the hill (the storeys above stand clear of it and were blank).
	[GeoNode("World/Hill House")]
	public class HillHouseNode : FormNodeB
	{
		protected override float DefaultWidth => 5.5f;
		protected override float DefaultDepth => 10;
		protected override int DefaultStoreys => 4;

		private static readonly Color Paving = new(0.80f, 0.77f, 0.71f);
		private static readonly Color Shutter = new(0.50f, 0.60f, 0.46f);

		protected override void DefineMore() => InFloat("Step", 1.6f);

		protected override float Build(NodeContext ctx, FormSpec f, FormParts parts)
		{
			int storeys = Mathf.Clamp(f.Storeys, 1, 6);
			float w = f.Width, hx = w / 2;
			float zBack = -f.Depth / 2;
			float front0 = f.Depth / 2 - 0.8f;
			float step = storeys > 1 ? Mathf.Clamp(ctx.Float("Step"), 0.3f, (front0 - zBack - 3.5f) / (storeys - 1)) : 0;
			step = Mathf.Max(0.3f, step);
			Color[] renders = { White, Cream, new Color(0.96f, 0.94f, 0.89f) };
			Color render = renders[Mathf.FloorToInt(f.Rnd(1) * 3) % 3];
			PrismWriter wall = parts.Walls;

			// A retaining plinth under the whole house, then each storey a box drawn back from the one below
			Box(wall, -hx, hx, -1.5f, 0f, zBack, front0, DarkStone, BoxSides.Walls);
			float y = 0;
			float topY = 0;
			float frontTop = front0;
			for (int k = 0; k < storeys; k++)
			{
				float height = k == 0 ? 3.4f : 3.0f;
				float fk = front0 - k * step;
				Color colour = k == 0 ? Stone : render;
				QuadZ(wall, -hx, hx, y, y + height, fk, 1, colour);
				QuadX(wall, zBack, fk, y, y + height, -hx, -1, colour);
				QuadX(wall, zBack, fk, y, y + height, hx, 1, colour);
				if (k < storeys - 1)
				{
					// The terrace on this storey's roof, in front of the next: paving, a planted strip along a parapet
					float fn = front0 - (k + 1) * step;
					float ty = y + height;
					QuadY(wall, -hx, hx, fn, fk, ty, 1, Paving);
					Box(wall, -hx, hx, ty, ty + 0.9f, fk - 0.2f, fk, render, BoxSides.Standing);
					Box(wall, -hx, -hx + 0.2f, ty, ty + 0.9f, fn, fk - 0.2f, render, BoxSides.Standing);
					Box(wall, hx - 0.2f, hx, ty, ty + 0.9f, fn, fk - 0.2f, render, BoxSides.Standing);
					Box(wall, -hx + 0.2f, hx - 0.2f, ty, ty + 0.4f, fk - 0.7f, fk - 0.2f, Green, BoxSides.Standing);
				}

				y += height;
				topY = y;
				frontTop = fk;
			}

			QuadZ(wall, -hx, hx, 0f, topY, zBack, -1, render);

			// The roof: a planted slab flush with the sides and back, half a metre out over the front, solar on legs on it and shrubs
			// along its front edge
			const float RoofThick = 0.3f;
			float rz0 = zBack, rz1 = frontTop + 0.5f;
			float roofY = topY + RoofThick;
			PlantedRoof(parts.Roof, -hx, hx, rz0, rz1, roofY, RoofThick, 0.25f);
			if (w > 3.4f)
			{
				SolarOnLegs(parts.Roof, -hx + 0.5f, hx - 0.5f, Mathf.Lerp(rz0, rz1, 0.55f), Mathf.Lerp(rz0, rz1, 0.2f), roofY);
			}

			Shrub(parts.Roof, V(-hx * 0.55f, roofY, rz1 - 0.6f), 0.34f, 0.55f, Hedge, 21);
			Shrub(parts.Roof, V(hx * 0.55f, roofY, rz1 - 0.6f), 0.34f, 0.55f, Hedge, 22);
			Details(parts.Details, f, storeys, hx, front0, step, render);
			return roofY + 1.0f;
		}

		private static void Details(PrismWriter d, FormSpec f, int storeys, float hx, float front0, float step, Color render)
		{
			float zBack = -f.Depth / 2;
			float y = 0;
			for (int k = 0; k < storeys; k++)
			{
				float height = k == 0 ? 3.4f : 3.0f;
				float fk = front0 - k * step;
				float colL = -hx * 0.45f, colR = hx * 0.45f;
				if (k == 0)
				{
					// An arched door up three steps, a small window beside it
					float doorX = colL;
					// (the two steps stand on stone below the floor line and a flight runs on down from them, so on falling ground the stair still
					// reaches it: Majeric's review, "Stairs don't reach all the way to the ground")
					Box(d, doorX - 0.7f, doorX + 0.7f, -StoopDepth, 0.4f, fk, fk + 0.4f, Stone, BoxSides.All);
					Box(d, doorX - 0.8f, doorX + 0.8f, -StoopDepth, 0.2f, fk + 0.4f, fk + 0.7f, Stone, BoxSides.All);
					StoopZ(d, doorX, fk + 0.7f, 1, 1.6f, 0.2f, Stone);
					ArchZ(d, doorX, 0.4f, 1.3f, 2.5f, fk + 0.02f, 1, DarkStone);
					ArchZ(d, doorX, 0.4f, 1.1f, 2.4f, fk + 0.04f, 1, Wood);
					WindowZ(d, colR, 1.9f, fk, 1, 0.8f, 1.1f, White, Glass);
					Shutters(d, colR, 1.9f, fk, 0.8f, 1.1f, hx);
				}
				else
				{
					float cy = y + 1.55f;
					// The glazed door onto the terrace below at one column, a shuttered window at the other
					float doorX = k % 2 == 1 ? colR : colL;
					float winX = k % 2 == 1 ? colL : colR;
					QuadZ(d, doorX - 0.62f, doorX + 0.62f, y + 0.05f, y + 2.35f, fk + 0.02f, 1, White);
					QuadZ(d, doorX - 0.5f, doorX + 0.5f, y + 0.1f, y + 2.3f, fk + 0.04f, 1, Glass);
					QuadZ(d, doorX - 0.03f, doorX + 0.03f, y + 0.1f, y + 2.3f, fk + 0.05f, 1, White);
					WindowZ(d, winX, cy, fk, 1, 0.85f, 1.3f, White, Glass);
					Shutters(d, winX, cy, fk, 0.85f, 1.3f, hx);
					Planter(d, winX, cy - 0.65f - 0.3f, fk, 1.0f, 0.26f, DarkWood, Green);
				}

				// Above the ground floor, two windows in the back, which stands clear of the hill there
				if (k > 0)
				{
					foreach (float x in new[] { colL, colR })
					{
						WindowZ(d, x, y + 1.55f, zBack, -1, 0.8f, 1.2f, White, Glass);
					}
				}

				// A window on each side near the front of the storey, clear of the terrace parapet's corner
				if (fk - zBack > 2.4f)
				{
					float sz = fk - Mathf.Min(1.3f, (fk - zBack) / 2);
					float sy = k == 0 ? 1.9f : y + 1.55f;
					WindowX(d, sz, sy, hx, 1, 0.8f, 1.2f, White, Glass);
					WindowX(d, sz, sy, -hx, -1, 0.8f, 1.2f, White, Glass);
				}

				if (k < storeys - 1)
				{
					// Shrubs on the terrace above this storey
					float ty = y + height;
					float fn = front0 - (k + 1) * step;
					if (fk - fn > 1.0f)
					{
						Shrub(d, V(-hx * 0.55f, ty, (fn + fk) / 2 - 0.1f), 0.42f, 0.8f, Green, k);
						Shrub(d, V(hx * 0.5f, ty, (fn + fk) / 2 - 0.2f), 0.36f, 0.7f, Green, k + 4);
					}
				}

				y += height;
			}
		}

		/// Shutters either side of a window, leaves of painted board
		private static void Shutters(PrismWriter d, float cx, float cy, float z, float ww, float wh, float limit)
		{
			float edge = ww / 2 + 0.09f;
			if (Mathf.Abs(cx) + edge + 0.4f > limit)
			{
				return;
			}

			QuadZ(d, cx - edge - 0.4f, cx - edge, cy - wh / 2 - 0.07f, cy + wh / 2 + 0.07f, z + 0.03f, 1, Shutter);
			QuadZ(d, cx + edge, cx + edge + 0.4f, cy - wh / 2 - 0.07f, cy + wh / 2 + 0.07f, z + 0.03f, 1, Shutter);
		}
	}
}
