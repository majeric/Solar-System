using System.Collections.Generic;
using UnityEngine;
using GeometryNodes;
using static Heliopause.GeometryNodes.FormKitB;

namespace Heliopause.GeometryNodes
{
	/// Saltmere's canal houses (Dutch canal houses, Venetian lagoon fronts): a row of tall narrow houses that fills a
	/// block's frontage, each with its own height and tint and its own gable over the street, chosen from four: step,
	/// bell, neck and a plain spout. The ridge runs front to back, so the gable is the facade. A stone quay runs along
	/// the front (1.2 m of the block's depth), with a stoop, window boxes of planting and a hoist beam under each
	/// gable. The roof slopes carry solar on one side.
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

		private static readonly Color[] Tints =
		{
			new(0.97f, 0.97f, 0.96f), new(0.94f, 0.89f, 0.78f), new(0.80f, 0.87f, 0.88f), new(0.93f, 0.80f, 0.68f), new(0.86f, 0.90f, 0.80f),
		};

		/// One house's place in the row
		private struct House
		{
			public float X0, X1, Height, Rise;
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
				tallest = Mathf.Max(tallest, h.Height + h.Rise + 1f);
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
				list.Add(new House { X0 = x, X1 = x + w, Height = height, Rise = Mathf.Clamp(w * 0.5f * 0.85f, 1.2f, 3.4f), Gable = gable, Tint = tint });
				x += w;
			}

			return list;
		}

		/// A gable's outline above the wall head from its left edge to its right: x across (0 to the house's width),
		/// y above the head
		private static List<Vector2> Gable(House h)
		{
			float w = h.X1 - h.X0;
			float half = w / 2;
			float rise = h.Rise;
			List<Vector2> left = new List<Vector2>();
			switch (h.Gable)
			{
				case 0:
				{
					// Step: three treads climbing to a flat top, each clear of the roof behind it
					float[] t = { 0f, 0.28f, 0.56f, 0.84f };
					for (int k = 0; k < 4; k++)
					{
						float top = k == 3 ? rise + 0.5f : rise * t[k + 1] + 0.3f;
						left.Add(new Vector2(t[k] * half, top));
						left.Add(new Vector2((k == 3 ? 1f : t[k + 1]) * half, top));
					}

					break;
				}
				case 1:
				{
					// Bell: an S-curve from the shoulders up to a flat crown
					for (int k = 0; k <= 8; k++)
					{
						float t = k / 8f;
						float s = t * t * (3 - 2 * t);
						left.Add(new Vector2(t * half, Mathf.Max(0.3f + (rise + 0.2f) * s, rise * t + 0.12f)));
					}

					left.Add(new Vector2(half, rise + 0.35f));
					break;
				}
				case 2:
				{
					// Neck: low shoulders curving to a tall square neck half the house's width
					left.Add(new Vector2(0, 0.25f));
					left.Add(new Vector2(0.12f * half, 0.3f));
					left.Add(new Vector2(0.28f * half, rise * 0.28f + 0.5f));
					left.Add(new Vector2(0.5f * half, rise * 0.5f + 0.6f));
					left.Add(new Vector2(0.5f * half, rise + 1.0f));
					left.Add(new Vector2(half, rise + 1.0f));
					break;
				}
				default:
				{
					// Spout: the plain triangle with a pinnacle
					left.Add(new Vector2(0, 0.2f));
					left.Add(new Vector2(half, rise + 0.45f));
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
			float w = h.X1 - h.X0;
			float xm = (h.X0 + h.X1) / 2;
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
				FormMesh.Poly(walls, new[] { a, b, b2, a2 }, new Vector3(edge.y, -edge.x, 0), above ? Stone : tint);
			}

			FormMesh.End(walls);

			// The house behind it, closed: its walls up to the wall head, the roof's slopes in plaster under the skin laid on them, and
			// the back wall, which closes the roof's end. A neighbour's wall is a second, hidden face against it
			Vector2[] section = { new Vector2(h.X0, -0.4f), new Vector2(h.X1, -0.4f), new Vector2(h.X1, h.Height), new Vector2(xm, h.Height + h.Rise), new Vector2(h.X0, h.Height) };
			FormMesh.Begin(walls);
			List<Vector3> pentFront = new List<Vector3>(), pentBack = new List<Vector3>();
			foreach (Vector2 c in section)
			{
				pentFront.Add(V(c.x, c.y, zSlab));
				pentBack.Add(V(c.x, c.y, zBack));
			}

			FormMesh.Poly(walls, pentFront, Vector3.forward, tint);
			FormMesh.Poly(walls, pentBack, Vector3.back, tint);
			for (int k = 0; k < section.Length; k++)
			{
				Vector2 u0 = section[k], u1 = section[(k + 1) % section.Length];
				FormMesh.Poly(walls, new[] { V(u0.x, u0.y, zBack), V(u1.x, u1.y, zBack), V(u1.x, u1.y, zSlab), V(u0.x, u0.y, zSlab) }, new Vector3(u1.y - u0.y, u0.x - u1.x, 0), tint);
			}

			FormMesh.End(walls);

			// The roof: two slopes laid just over the body's, ridge running front to back
			PrismWriter roof = parts.Roof;
			Vector3 leftLift = new Vector3(-h.Rise, w / 2, 0).normalized * 0.015f, rightLift = new Vector3(h.Rise, w / 2, 0).normalized * 0.015f;
			Vector3 e0 = V(h.X0, h.Height, zBack), e1 = V(h.X0, h.Height, zSlab);
			Vector3 r0 = V(xm, h.Height + h.Rise, zBack), r1 = V(xm, h.Height + h.Rise, zSlab);
			Vector3 q0 = V(h.X1, h.Height, zBack), q1 = V(h.X1, h.Height, zSlab);
			FormMesh.Begin(roof);
			FormMesh.Poly(roof, new[] { e0 + leftLift, e1 + leftLift, r1 + leftLift, r0 + leftLift }, new Vector3(-h.Rise, w / 2, 0), Roof);
			FormMesh.End(roof);
			FormMesh.Begin(roof);
			FormMesh.Poly(roof, new[] { q1 + rightLift, q0 + rightLift, r0 + rightLift, r1 + rightLift }, new Vector3(h.Rise, w / 2, 0), Roof);
			FormMesh.End(roof);
			// Solar on the slope that faces the sun, which alternates down the row
			bool sunLeft = index % 2 == 0;
			float s0 = 0.2f, s1 = 0.85f;
			Vector3 edgeA = sunLeft ? e0 : q0, edgeB = sunLeft ? e1 : q1, ridgeA = sunLeft ? r0 : r0, ridgeB = sunLeft ? r1 : r1;
			Vector3 p0 = Vector3.Lerp(edgeA, ridgeA, s0) + V(0, 0, 0.5f), p1 = Vector3.Lerp(edgeB, ridgeB, s0) + V(0, 0, -0.5f);
			Vector3 p2 = Vector3.Lerp(edgeB, ridgeB, s1) + V(0, 0, -0.5f), p3 = Vector3.Lerp(edgeA, ridgeA, s1) + V(0, 0, 0.5f);
			PanelOn(roof, p0, p1, p2, p3, Panel);
		}

		private static void Details(PrismWriter d, FormSpec f, House h, float zFront, int index)
		{
			float w = h.X1 - h.X0;
			float xm = (h.X0 + h.X1) / 2;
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
			Shrub(d, V(Mathf.Max(h.X0 + 0.4f, doorX - 0.95f), 0f, zFront + 0.45f), 0.35f, 0.7f, Green, index);
			Shrub(d, V(Mathf.Min(h.X1 - 0.4f, doorX + 0.95f), 0f, zFront + 0.45f), 0.35f, 0.7f, Green, index + 3);
			for (int k = 1; k < storeys; k++)
			{
				float y = Floor + Storey * k + 1.65f;
				float wh = k == storeys - 1 ? 1.8f : 2.0f;
				WindowZ(d, colL, y, zFront, 1, ww, wh, White, Glass);
				WindowZ(d, colR, y, zFront, 1, ww, wh, White, Glass);
				if (k == 1)
				{
					Planter(d, colL, y - wh / 2 - 0.3f, zFront, ww + 0.2f, 0.28f, Wood, Green);
					Planter(d, colR, y - wh / 2 - 0.3f, zFront, ww + 0.2f, 0.28f, Wood, Green);
				}
			}

			// Under the gable: the hoist door and the beam that carries the pulley out over the quay
			float apex = 0;
			foreach (Vector2 p in Gable(h))
			{
				apex = Mathf.Max(apex, p.y);
			}

			float topY = h.Height + Mathf.Max(0.75f, h.Rise * 0.5f);
			QuadZ(d, xm - 0.4f, xm + 0.4f, topY - 0.45f, topY + 0.45f, zFront + 0.02f, 1, Wood);
			QuadZ(d, xm - 0.3f, xm + 0.3f, topY - 0.35f, topY + 0.15f, zFront + 0.04f, 1, Dark);
			float beamY = h.Height + apex;
			Box(d, xm - 0.07f, xm + 0.07f, beamY, beamY + 0.14f, zFront - Slab, zFront + 0.9f, DarkWood, BoxSides.Standing);
			Box(d, xm - 0.05f, xm + 0.05f, beamY - 0.35f, beamY, zFront + 0.82f, zFront + 0.88f, Dark, BoxSides.Walls);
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
