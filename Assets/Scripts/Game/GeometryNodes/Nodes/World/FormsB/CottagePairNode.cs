using UnityEngine;
using GeometryNodes;
using static Heliopause.GeometryNodes.FormKitB;

namespace Heliopause.GeometryNodes
{
	/// Appleforth's pair of garden-city cottages (Letchworth and Hampstead Garden Suburb): two semi-detached
	/// cottages in rendered walls under one pitched roof, tied together by a single front gable that straddles the
	/// party wall and shelters both front doors, with a round attic light in it. Chimneys at the ends, solar on the
	/// slopes either side of the gable, and a front garden behind a low clipped hedge with a path to each door.
	[GeoNode("World/Cottage Pair")]
	public class CottagePairNode : FormNodeB
	{
		protected override float DefaultWidth => 14;
		protected override float DefaultDepth => 15;
		protected override int DefaultStoreys => 2;

		private const float Pitch = 0.75f;
		private const float Overhang = 0.45f;
		private static readonly Color Brick = new(0.74f, 0.52f, 0.40f);
		private static readonly Color Plinth = new(0.80f, 0.68f, 0.56f);
		private static readonly Color Paving = new(0.80f, 0.77f, 0.71f);

		protected override float Build(NodeContext ctx, FormSpec f, FormParts parts)
		{
			int storeys = Mathf.Clamp(f.Storeys, 1, 3);
			float garden = Mathf.Clamp(f.Depth * 0.2f, 1.8f, 3.2f);
			float zf = f.Depth / 2 - garden;
			float zb = -f.Depth / 2 + 0.8f;
			float db = zf - zb;
			float zc = (zf + zb) / 2;
			float wx = f.Width / 2 - 0.4f;
			float hs = 2.7f + (storeys - 1) * 2.5f;
			float gw = Mathf.Clamp(f.Width * 0.36f, 3.6f, Mathf.Min(6f, db - 0.6f, wx * 1.6f));
			float zBay = zf + 0.8f;
			float yRidge = hs + Pitch * db / 2;
			float yCross = hs + Pitch * gw / 2;
			PrismWriter wall = parts.Walls;
			Color left = f.Rnd(1) < 0.5f ? Cream : new Color(0.92f, 0.94f, 0.88f);
			Color right = f.Rnd(2) < 0.5f ? White : new Color(0.95f, 0.88f, 0.78f);

			// The two cottages on a pale plinth, and the bay between them that carries the shared gable
			Box(wall, -wx, 0f, -0.3f, hs, zb, zf, left, BoxSides.All);
			Box(wall, 0f, wx, -0.3f, hs, zb, zf, right, BoxSides.All);
			Box(wall, -wx - 0.04f, wx + 0.04f, -0.3f, 0.6f, zb - 0.04f, zf + 0.04f, Plinth, BoxSides.Standing);
			Box(wall, -gw / 2, 0f, -0.3f, hs, zf, zBay, left, BoxSides.All);
			Box(wall, 0f, gw / 2, -0.3f, hs, zf, zBay, right, BoxSides.All);
			Box(wall, -gw / 2 - 0.04f, gw / 2 + 0.04f, -0.3f, 0.6f, zf, zBay + 0.04f, Plinth, BoxSides.Standing);
			FormMesh.Poly(wall, new[] { V(-gw / 2, hs, zBay), V(gw / 2, hs, zBay), V(0, yCross, zBay) }, Vector3.forward, Cream);

			PrismWriter roof = parts.Roof;
			float hx = wx + 0.3f;
			float hz = db / 2 + Overhang;
			float eave = hs - Pitch * Overhang;
			RoofX(roof, 0, zc, hx, hz, eave, yRidge, hx, Roof, Cream);
			// The cross gable: slopes from the bay's eaves to the valley where they meet the main roof
			float zRoofFront = zBay + 0.2f;
			float zValley = zf - gw / 2;
			// Each slope is a sheet closed on its own: joined, the two would be capped as one bent hole that cuts across their ridge
			FormMesh.Begin(roof);
			FormMesh.Poly(roof, new[] { V(-gw / 2, hs, zRoofFront), V(0, yCross, zRoofFront), V(0, yCross, zValley), V(-gw / 2, hs, zf) }, new Vector3(-Pitch, 1, 0), Roof);
			FormMesh.End(roof);
			FormMesh.Begin(roof);
			FormMesh.Poly(roof, new[] { V(0, yCross, zRoofFront), V(gw / 2, hs, zRoofFront), V(gw / 2, hs, zf), V(0, yCross, zValley) }, new Vector3(Pitch, 1, 0), Roof);
			FormMesh.End(roof);
			Box(roof, -0.08f, 0.08f, yCross, yCross + 0.1f, zValley, zRoofFront, DarkWood, BoxSides.Standing);
			foreach (int side in new[] { -1, 1 })
			{
				float cx = side * (wx - 0.9f);
				Chimney(roof, cx, zc, yRidge - 1.2f, yRidge + 0.9f, 0.7f, Brick, DarkStone);
				// Solar on the front slope outside the gable
				float x0 = side * (gw / 2 + 0.5f), x1 = side * (wx - 1.6f);
				if (Mathf.Abs(x1 - x0) > 1.0f && x0 * x1 > 0)
				{
					float zA = Mathf.Lerp(zf + Overhang, zc, 0.22f), zB = Mathf.Lerp(zf + Overhang, zc, 0.8f);
					float yA = Mathf.Lerp(eave, yRidge, 0.22f), yB = Mathf.Lerp(eave, yRidge, 0.8f);
					PanelOn(roof, V(x0, yA, zA), V(x1, yA, zA), V(x1, yB, zB), V(x0, yB, zB), Panel);
				}
			}

			Details(parts.Details, f, storeys, wx, gw, zf, zb, zBay, hs, yCross);
			return yRidge + 0.9f;
		}

		private static void Details(PrismWriter d, FormSpec f, int storeys, float wx, float gw, float zf, float zb, float zBay, float hs, float yCross)
		{
			float zc = (zf + zb) / 2;
			float zone = wx - gw / 2;
			// The two doors on the bay's front, a post on the party wall between, a hood over each
			foreach (int side in new[] { -1, 1 })
			{
				float x = side * gw * 0.25f;
				// (the frame stands proud of the plinth's face, zBay + 0.04, which runs under the door to 0.6 m: frame, leaf and glass each a
				// little further out, so no two share a plane, Majeric's review: "z-fighting where the door meets the wall")
				Box(d, x - 0.6f, x + 0.6f, 0f, 0.15f, zBay, zBay + 0.7f, Stone, BoxSides.Standing);
				QuadZ(d, x - 0.58f, x + 0.58f, 0.15f, 2.3f, zBay + 0.06f, 1, White);
				QuadZ(d, x - 0.48f, x + 0.48f, 0.15f, 2.2f, zBay + 0.08f, 1, side < 0 ? Wood : DarkWood);
				QuadZ(d, x - 0.32f, x + 0.32f, 1.4f, 2.1f, zBay + 0.09f, 1, Glass);
				Box(d, x - 0.7f, x + 0.7f, 2.4f, 2.5f, zBay, zBay + 0.55f, LightWood, BoxSides.Standing | BoxSides.Bottom);
			}

			Box(d, -0.07f, 0.07f, 0f, hs, zBay, zBay + 0.12f, LightWood, BoxSides.Standing);
			if (storeys > 1)
			{
				// An upper window over each door, set in the bay's wall
				foreach (int side in new[] { -1, 1 })
				{
					WindowZ(d, side * gw * 0.25f, 2.7f + 1.3f, zBay, 1, 0.9f, 1.2f, White, Glass);
				}
			}

			// The round attic light in the shared gable: a timber ring and glass
			float ay = hs + Mathf.Min(0.6f, (yCross - hs) * 0.4f);
			float r = Mathf.Min(0.5f, (yCross - hs) * 0.3f);
			Ring(d, 0, ay, zBay + 0.02f, r + 0.08f, Wood);
			Ring(d, 0, ay, zBay + 0.04f, r, Glass);
			// Windows in the outer front walls and the gable ends, each floor
			float ww = Mathf.Min(1.4f, zone - 0.9f);
			float xs = gw / 2 + zone / 2;
			for (int k = 0; k < storeys; k++)
			{
				float y = k == 0 ? 1.5f : 2.7f + (k - 1) * 2.5f + 1.3f;
				foreach (int side in new[] { -1, 1 })
				{
					if (ww > 0.6f)
					{
						WindowZ(d, side * xs, y, zf, 1, ww, 1.2f, White, Glass);
						if (k == 0)
						{
							Box(d, side * xs - ww / 2 - 0.3f, side * xs + ww / 2 + 0.3f, 0f, 0.3f, zf + 0.15f, zf + 0.65f, Green, BoxSides.Standing);
						}
					}

					WindowX(d, zc + 0.5f, y, side * wx, side, 1.2f, 1.2f, White, Glass);
					WindowZ(d, side * wx * 0.45f, y, zb, -1, 1.2f, 1.2f, White, Glass);
				}
			}

			// The garden: a hedge along the front with a gap at each path, paving to each door, shrubs at the corners
			float edge = f.Depth / 2 - 0.3f;
			float[] gaps = { -gw * 0.25f, gw * 0.25f };
			float x0 = -f.Width / 2 + 0.2f;
			for (int i = 0; i <= 2; i++)
			{
				float x1 = i < 2 ? gaps[i] - 0.6f : f.Width / 2 - 0.2f;
				if (x1 - x0 > 0.3f)
				{
					Box(d, x0, x1, 0f, 0.9f, edge - 0.25f, edge + 0.25f, Hedge, BoxSides.Standing);
				}

				if (i < 2)
				{
					x0 = gaps[i] + 0.6f;
				}
			}

			foreach (float gx in gaps)
			{
				Box(d, gx - 0.5f, gx + 0.5f, 0f, 0.04f, zBay + 0.7f, f.Depth / 2 - 0.05f, Paving, BoxSides.Top);
			}

			Shrub(d, V(-wx + 0.3f, 0f, zf + 0.5f), 0.5f, 0.9f, Green, 1);
			Shrub(d, V(wx - 0.3f, 0f, zf + 0.5f), 0.5f, 0.9f, Green, 2);
		}

		/// A flat eight-sided disc facing front, for the attic light
		private static void Ring(PrismWriter d, float cx, float cy, float z, float r, Color c)
		{
			Vector3[] pts = new Vector3[8];
			for (int i = 0; i < 8; i++)
			{
				float a = Mathf.PI * 2 * i / 8 + Mathf.PI / 8;
				pts[i] = V(cx + Mathf.Cos(a) * r, cy + Mathf.Sin(a) * r, z);
			}

			FormMesh.Poly(d, pts, Vector3.forward, c);
		}
	}
}
