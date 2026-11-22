using System.Collections.Generic;
using UnityEngine;
using GeometryNodes;
using static Heliopause.GeometryNodes.FormKitB;

namespace Heliopause.GeometryNodes
{
	/// Saltmere's canal houses (Dutch canal houses, Venetian lagoon fronts): a row of tall narrow houses that fills a
	/// block's frontage, each with its own height and pale tint and its own parapet over the street, chosen from four soft
	/// outlines that keep the canal front's rhythm: stepped, a curved crown, a round-headed middle and a level line with turned-up
	/// ends. Behind each parapet the roof is flat, a roof garden of planting and tilted solar on legs within a low parapet; the
	/// stepped and bell gables and pitched roofs they had are gone (Majeric, 2026-11-21: "no pitched roofs at all";
	/// docs/solarpunk-building-review.md). A stone quay runs along the front (1.2 m of the block's depth), with a stoop and window
	/// boxes of planting on every floor, and in each parapet's crown the canal house's hoist: a loading door onto the roof garden and
	/// the beam over it that carries the pulley out over the quay. At the back a door with steps and windows on every storey.
	[GeoNode("World/Canal Row")]
	public class CanalRowNode : FormNodeB
	{
		protected override float DefaultWidth => 22;
		protected override float DefaultDepth => 14;
		protected override int DefaultStoreys => 4;

		private const float Quay = 1.2f;
		private const float Slab = 0.3f;
		private const float Storey = 3.2f;
		private const float Floor = 0.5f;

		private const float RoofThick = 0.25f;
		private const float ParapetThick = 0.2f;

		private static readonly Color[] Tints =
		{
			new(0.97f, 0.97f, 0.96f), new(0.96f, 0.93f, 0.86f), new(0.89f, 0.94f, 0.94f), new(0.97f, 0.91f, 0.84f), new(0.92f, 0.95f, 0.88f),
		};

		/// The coping along a parapet's top: a pale stone, lighter than the grey it was
		private static readonly Color Coping = new(0.90f, 0.88f, 0.84f);

		/// One house's place in the row
		private struct House
		{
			public float X0, X1, Height, Rise;
			/// Which parapet outline: 0 stepped, 1 curved crown, 2 round-headed middle, 3 level with turned-up ends
			public int Gable, Tint;
		}

		protected override float Build(NodeContext ctx, FormSpec f, FormParts parts)
		{
			int count = Mathf.Clamp(Mathf.RoundToInt(f.Width / 4.8f), 1, 8);
			float zFront = f.Depth / 2 - Quay;
			float zBack = -f.Depth / 2;
			List<House> houses = Lay(f, count);
			float tallest = 0;
			for (int i = 0; i < houses.Count; i++)
			{
				House h = houses[i];
				House? left = i > 0 ? houses[i - 1] : null;
				House? right = i < houses.Count - 1 ? houses[i + 1] : null;
				Body(parts, f, h, left, right, zFront, zBack, i);
				Details(parts.Details, f, h, zFront, i);
				BackDetails(parts.Details, f, h, zBack, i);
				tallest = Mathf.Max(tallest, h.Height + Mathf.Max(h.Rise, RoofThick + 1.0f) + 0.2f);
			}

			// The quay: a stone apron along the whole front, with bollards at its ends
			Box(parts.Walls, -f.Width / 2, f.Width / 2, -0.4f, 0f, zFront, f.Depth / 2, Stone, BoxSides.Standing | BoxSides.Left | BoxSides.Right);
			Box(parts.Walls, -f.Width / 2 + 0.3f, -f.Width / 2 + 0.5f, 0f, 0.6f, f.Depth / 2 - 0.25f, f.Depth / 2 - 0.05f, DarkStone, BoxSides.Standing);
			Box(parts.Walls, f.Width / 2 - 0.5f, f.Width / 2 - 0.3f, 0f, 0.6f, f.Depth / 2 - 0.25f, f.Depth / 2 - 0.05f, DarkStone, BoxSides.Standing);
			return tallest;
		}

		/// The houses side by side: widths about 4.8 m varying by a fifth, summing to the frontage, heights a storey
		/// apart at most
		private static List<House> Lay(FormSpec f, int count)
		{
			float[] shares = new float[count];
			float total = 0;
			for (int i = 0; i < count; i++)
			{
				shares[i] = 0.82f + 0.36f * f.Rnd(i * 5 + 1);
				total += shares[i];
			}

			List<House> list = new List<House>();
			float x = -f.Width / 2;
			int lastGable = -1;
			int lastTint = -1;
			for (int i = 0; i < count; i++)
			{
				float w = f.Width * shares[i] / total;
				int storeys = Mathf.Clamp(f.Storeys - (f.Rnd(i * 5 + 2) < 0.45f ? 1 : 0), 1, 6);
				int gable = Mathf.FloorToInt(f.Rnd(i * 5 + 3) * 4) % 4;
				if (gable == lastGable)
				{
					gable = (gable + 1) % 4;
				}

				int tint = Mathf.FloorToInt(f.Rnd(i * 5 + 4) * Tints.Length) % Tints.Length;
				if (tint == lastTint)
				{
					tint = (tint + 2) % Tints.Length;
				}

				lastGable = gable;
				lastTint = tint;
				float height = Floor + Storey * storeys;
				list.Add(new House { X0 = x, X1 = x + w, Height = height, Rise = Mathf.Clamp(w * 0.28f, 1.1f, 1.8f), Gable = gable, Tint = tint });
				x += w;
			}

			return list;
		}

		/// A parapet's outline above the wall head from its left edge to its right: x across (0 to the house's width), y above the head.
		/// Each rises to Rise in its middle and stays above the roof garden (RoofThick plus its planting) at its ends
		private static List<Vector2> Gable(House h)
		{
			float w = h.X1 - h.X0;
			float half = w / 2;
			float rise = h.Rise;
			const float Shoulder = 0.75f;
			List<Vector2> left = new List<Vector2>();
			switch (h.Gable)
			{
				case 0:
				{
					// Stepped: two broad, low steps up to a level middle
					float mid = Shoulder + (rise - Shoulder) * 0.5f;
					left.Add(new Vector2(0, Shoulder));
					left.Add(new Vector2(0.34f * half, Shoulder));
					left.Add(new Vector2(0.34f * half, mid));
					left.Add(new Vector2(0.68f * half, mid));
					left.Add(new Vector2(0.68f * half, rise));
					left.Add(new Vector2(half, rise));
					break;
				}
				case 1:
				{
					// Curved crown: a quarter curve from each end up to the middle
					for (int k = 0; k <= 6; k++)
					{
						float t = k / 6f;
						left.Add(new Vector2(t * half, Shoulder + (rise - Shoulder) * Mathf.Sin(t * Mathf.PI / 2)));
					}

					break;
				}
				case 2:
				{
					// Round-headed middle: level shoulders, then a half-round rising over the middle of the front
					left.Add(new Vector2(0, Shoulder));
					left.Add(new Vector2(0.3f * half, Shoulder));
					for (int k = 1; k <= 4; k++)
					{
						float b = k * Mathf.PI / 8;
						left.Add(new Vector2(half - Mathf.Cos(b) * 0.7f * half, Shoulder + Mathf.Sin(b) * (rise - Shoulder)));
					}

					break;
				}
				default:
				{
					// Level, its ends turned up in a soft curve
					left.Add(new Vector2(0, rise));
					left.Add(new Vector2(0.1f * half, rise * 0.86f));
					left.Add(new Vector2(0.24f * half, rise * 0.76f));
					left.Add(new Vector2(half, rise * 0.76f));
					break;
				}
			}

			List<Vector2> all = new List<Vector2>(left);
			for (int k = left.Count - 1; k >= 0; k--)
			{
				if (k == left.Count - 1 && Mathf.Abs(left[k].x - half) < 1e-4f)
				{
					continue;
				}

				all.Add(new Vector2(w - left[k].x, left[k].y));
			}

			return Despiked(all);
		}

		/// The outline without any spike of no width, a point reached and left again by the same way (the bell's crown has one)
		private static List<Vector2> Despiked(List<Vector2> outline)
		{
			List<Vector2> result = new List<Vector2>(outline);
			bool again = true;
			while (again && result.Count > 3)
			{
				again = false;
				for (int i = 0; i < result.Count && result.Count > 3; i++)
				{
					Vector2 before = result[(i + result.Count - 1) % result.Count], after = result[(i + 1) % result.Count];
					if ((before - after).sqrMagnitude < 1e-8f)
					{
						result.RemoveAt(i);
						result.RemoveAt(i % result.Count);
						again = true;
						break;
					}
				}
			}

			return result;
		}

		private static void Body(FormParts parts, FormSpec f, House h, House? left, House? right, float zFront, float zBack, int index)
		{
			PrismWriter walls = parts.Walls;
			Color tint = Tints[h.Tint];
			float zSlab = zFront - Slab;

			// The facade: a slab as thick as the gable's coping, the whole outline written once front and back
			List<Vector2> gable = Gable(h);
			List<Vector3> front = new List<Vector3> { V(h.X0, -0.4f, zFront), V(h.X1, -0.4f, zFront), V(h.X1, h.Height, zFront) };
			List<Vector3> back = new List<Vector3> { V(h.X0, -0.4f, zSlab), V(h.X1, -0.4f, zSlab), V(h.X1, h.Height, zSlab) };
			for (int k = gable.Count - 1; k >= 0; k--)
			{
				front.Add(V(h.X0 + gable[k].x, h.Height + gable[k].y, zFront));
				back.Add(V(h.X0 + gable[k].x, h.Height + gable[k].y, zSlab));
			}

			front.Add(V(h.X0, h.Height, zFront));
			back.Add(V(h.X0, h.Height, zSlab));
			// The facade is a slab of the whole outline, closed all round: coping in stone above the wall head, plaster below it
			FormMesh.Begin(walls);
			Fill(walls, front, Vector3.forward, tint);
			Fill(walls, back, Vector3.back, tint);
			for (int k = 0; k < front.Count; k++)
			{
				Vector3 a = front[k], b = front[(k + 1) % front.Count];
				Vector3 a2 = back[k], b2 = back[(k + 1) % back.Count];
				Vector3 edge = b - a;
				bool above = a.y > h.Height + 1e-3f || b.y > h.Height + 1e-3f;
				FormMesh.Poly(walls, new[] { a, b, b2, a2 }, new Vector3(edge.y, -edge.x, 0), above ? Coping : tint);
			}

			FormMesh.End(walls);

			// The house behind it, closed: its walls up to the wall head and a flat roof. A neighbour's wall is a second, hidden face against it
			Vector2[] section = { new Vector2(h.X0, -0.4f), new Vector2(h.X1, -0.4f), new Vector2(h.X1, h.Height), new Vector2(h.X0, h.Height) };
			FormMesh.Begin(walls);
			List<Vector3> endFront = new List<Vector3>(), endBack = new List<Vector3>();
			foreach (Vector2 c in section)
			{
				endFront.Add(V(c.x, c.y, zSlab));
				endBack.Add(V(c.x, c.y, zBack));
			}

			FormMesh.Poly(walls, endFront, Vector3.forward, tint);
			FormMesh.Poly(walls, endBack, Vector3.back, tint);
			for (int k = 0; k < section.Length; k++)
			{
				Vector2 u0 = section[k], u1 = section[(k + 1) % section.Length];
				FormMesh.Poly(walls, new[] { V(u0.x, u0.y, zBack), V(u1.x, u1.y, zBack), V(u1.x, u1.y, zSlab), V(u0.x, u0.y, zSlab) }, new Vector3(u1.y - u0.y, u0.x - u1.x, 0), tint);
			}

			FormMesh.End(walls);
			RoofGarden(parts.Roof, h, tint, zSlab, zBack, index);
		}

		/// The flat roof behind the parapet: a low parapet round its sides and back, inside it a planted bed with rounded corners, a solar
		/// panel tilted to the front on legs over its back half and shrubs along the front behind the parapet
		private static void RoofGarden(PrismWriter roof, House h, Color tint, float zSlab, float zBack, int index)
		{
			float y = h.Height;
			const float Wall = 0.8f;
			Box(roof, h.X0, h.X1, y, y + Wall, zBack, zBack + ParapetThick, tint, BoxSides.All, Coping);
			Box(roof, h.X0, h.X0 + ParapetThick, y, y + Wall, zBack + ParapetThick, zSlab, tint, BoxSides.All, Coping);
			Box(roof, h.X1 - ParapetThick, h.X1, y, y + Wall, zBack + ParapetThick, zSlab, tint, BoxSides.All, Coping);
			float x0 = h.X0 + ParapetThick + 0.05f, x1 = h.X1 - ParapetThick - 0.05f;
			float z0 = zBack + ParapetThick + 0.05f, z1 = zSlab - 0.05f;
			PlantedRoof(roof, x0, x1, z0, z1, y + RoofThick, RoofThick, 0.3f);
			float top = y + RoofThick;
			if (x1 - x0 > 1.6f)
			{
				SolarOnLegs(roof, x0 + 0.25f, x1 - 0.25f, Mathf.Lerp(z0, z1, 0.5f), Mathf.Lerp(z0, z1, 0.15f), top);
			}

			int n = Mathf.Max(2, Mathf.FloorToInt((x1 - x0) / 1.2f));
			for (int i = 0; i < n; i++)
			{
				Shrub(roof, V(Mathf.Lerp(x0 + 0.5f, x1 - 0.5f, i / (float)(n - 1)), top, z1 - 0.7f), 0.3f, 0.5f, Hedge, index * 5 + i);
			}
		}

		private static void Details(PrismWriter d, FormSpec f, House h, float zFront, int index)
		{
			float w = h.X1 - h.X0;
			int storeys = Mathf.RoundToInt((h.Height - Floor) / Storey);
			float ww = Mathf.Min(1.3f, 0.26f * w);
			float colL = h.X0 + 0.27f * w, colR = h.X0 + 0.73f * w;
			bool doorLeft = f.Rnd(index * 7 + 40) < 0.5f;
			float doorX = doorLeft ? colL : colR;
			float winX = doorLeft ? colR : colL;
			// Ground floor: a door at one column with a stoop of two steps down to the quay, a window at the other
			Box(d, doorX - 0.6f, doorX + 0.6f, 0f, 0.25f, zFront, zFront + 0.9f, Stone, BoxSides.Standing);
			Box(d, doorX - 0.55f, doorX + 0.55f, 0.25f, Floor, zFront, zFront + 0.45f, Stone, BoxSides.Standing);
			QuadZ(d, doorX - 0.62f, doorX + 0.62f, Floor, Floor + 2.45f, zFront + 0.02f, 1, White);
			QuadZ(d, doorX - 0.5f, doorX + 0.5f, Floor, Floor + 2.35f, zFront + 0.04f, 1, Wood);
			QuadZ(d, doorX - 0.4f, doorX + 0.4f, Floor + 1.7f, Floor + 2.25f, zFront + 0.05f, 1, Glass);
			WindowZ(d, winX, Floor + 1.7f, zFront, 1, ww, 1.7f, White, Glass);
			Planter(d, winX, Floor + 1.7f - 0.85f - 0.3f, zFront, ww + 0.2f, 0.28f, Wood, Green);
			Shrub(d, V(Mathf.Max(h.X0 + 0.4f, doorX - 0.95f), 0f, zFront + 0.45f), 0.35f, 0.7f, Green, index);
			Shrub(d, V(Mathf.Min(h.X1 - 0.4f, doorX + 0.95f), 0f, zFront + 0.45f), 0.35f, 0.7f, Green, index + 3);
			for (int k = 1; k < storeys; k++)
			{
				float y = Floor + Storey * k + 1.65f;
				float wh = k == storeys - 1 ? 1.8f : 2.0f;
				WindowZ(d, colL, y, zFront, 1, ww, wh, White, Glass);
				WindowZ(d, colR, y, zFront, 1, ww, wh, White, Glass);
				Planter(d, colL, y - wh / 2 - 0.3f, zFront, ww + 0.2f, 0.28f, Wood, Green);
				Planter(d, colR, y - wh / 2 - 0.3f, zFront, ww + 0.2f, 0.28f, Wood, Green);
			}

			Hoist(d, h, zFront);
		}

		/// In the parapet's crown, over the middle of the house: a loading door onto the roof garden where the parapet is tall enough
		/// for one, and above it the hoist beam reaching out over the quay with its pulley block (they went with the gables, and are
		/// the canal house's mark). The beam starts a hair off the facade rather than passing through it
		private static void Hoist(PrismWriter d, House h, float zFront)
		{
			float xm = (h.X0 + h.X1) / 2;
			float middle = h.Gable == 3 ? h.Rise * 0.76f : h.Rise;
			float doorTop = h.Height + middle - 0.32f, doorBottom = h.Height + RoofThick + 0.05f;
			if (doorTop - doorBottom >= 0.5f)
			{
				QuadZ(d, xm - 0.42f, xm + 0.42f, doorBottom, doorTop + 0.06f, zFront + 0.02f, 1, White);
				QuadZ(d, xm - 0.34f, xm + 0.34f, doorBottom, doorTop, zFront + 0.04f, 1, Wood);
			}

			float beamY = h.Height + middle - 0.26f;
			Box(d, xm - 0.07f, xm + 0.07f, beamY, beamY + 0.14f, zFront + 0.005f, zFront + 0.9f, DarkWood, BoxSides.All);
			Box(d, xm - 0.06f, xm + 0.06f, beamY - 0.3f, beamY - 0.01f, zFront + 0.78f, zFront + 0.88f, DarkWood, BoxSides.All);
		}

		/// The back of a house, onto its yard (Majeric's review: "The building design neglects the back of building. It's just flat building
		/// with no windows or door or anything"): a back door under the front's window column, so the two doors don't line up, with steps
		/// down to the yard; a window at the other column; and a pair of windows on each storey above, as the front has
		private static void BackDetails(PrismWriter d, FormSpec f, House h, float zBack, int index)
		{
			float w = h.X1 - h.X0;
			int storeys = Mathf.RoundToInt((h.Height - Floor) / Storey);
			float ww = Mathf.Min(1.2f, 0.24f * w);
			float colL = h.X0 + 0.27f * w, colR = h.X0 + 0.73f * w;
			bool frontDoorLeft = f.Rnd(index * 7 + 40) < 0.5f;
			float doorX = frontDoorLeft ? colR : colL;
			float winX = frontDoorLeft ? colL : colR;
			StoopZ(d, doorX, zBack, -1, 1.2f, Floor, Stone);
			QuadZ(d, doorX - 0.57f, doorX + 0.57f, Floor, Floor + 2.35f, zBack - 0.02f, -1, White);
			QuadZ(d, doorX - 0.45f, doorX + 0.45f, Floor, Floor + 2.25f, zBack - 0.04f, -1, Wood);
			WindowZ(d, winX, Floor + 1.6f, zBack, -1, ww, 1.4f, White, Glass);
			for (int k = 1; k < storeys; k++)
			{
				float y = Floor + Storey * k + 1.6f;
				WindowZ(d, colL, y, zBack, -1, ww, 1.6f, White, Glass);
				WindowZ(d, colR, y, zBack, -1, ww, 1.6f, White, Glass);
			}
		}
	}
}
