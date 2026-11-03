using UnityEngine;
using GeometryNodes;
using static Heliopause.GeometryNodes.FormKitB;

namespace Heliopause.GeometryNodes
{
	/// Appleforth's engawa house (Japanese timber houses): a low post-and-beam house with a glazed front under a deep
	/// hipped roof, ringed by a raised timber veranda (the engawa) that the eaves shelter. A second storey draws back
	/// above a skirt roof, as a machiya's does. The front garden holds a stone step, stepping stones, a low hedge and
	/// shrubs. Roof pale, solar on the front slope, walls plaster white, glass blue.
	[GeoNode("World/Engawa House")]
	public class EngawaHouseNode : FormNodeB
	{
		protected override float DefaultWidth => 16;
		protected override float DefaultDepth => 13;
		protected override int DefaultStoreys => 1;

		private const float DeckTop = 0.6f;
		private const float EaveY = 3.2f;
		private const float Slope = 0.42f;

		protected override float Build(NodeContext ctx, FormSpec f, FormParts parts)
		{
			float zFront = f.Depth / 2 - 1.4f;
			float zBack = -f.Depth / 2 + 0.8f;
			float zc = (zFront + zBack) / 2;
			float dx = f.Width / 2 - 0.8f;
			float dz = (zFront - zBack) / 2;
			float v = Mathf.Clamp(Mathf.Min(dx, dz) - 2.0f, 0.6f, 1.4f);
			float cx = dx - v, cz = dz - v;
			float rx = dx + 0.45f, rz = dz + 0.45f;
			int storeys = Mathf.Clamp(f.Storeys, 1, 2);
			PrismWriter wall = parts.Walls;
			Color plaster = new Color[] { White, Cream, new Color(0.92f, 0.94f, 0.88f) }[Mathf.FloorToInt(f.Rnd(1) * 3) % 3];

			// The deck on its stone footing, the core house, the posts and the beam that carry the eaves
			Box(wall, -dx + 0.2f, dx - 0.2f, -0.3f, 0.3f, zc - dz + 0.2f, zc + dz - 0.2f, Stone, BoxSides.Walls);
			Box(wall, -dx, dx, 0.3f, DeckTop, zc - dz, zc + dz, DarkWood, BoxSides.Walls | BoxSides.Bottom);
			QuadY(wall, -dx, dx, zc - dz, zc + dz, DeckTop, 1, LightWood);
			Box(wall, -cx, cx, DeckTop, EaveY, zc - cz, zc + cz, plaster, BoxSides.Walls);
			float px = dx - 0.12f, pz = dz - 0.12f;
			int nx = Mathf.CeilToInt(2 * px / 2.4f), nz = Mathf.CeilToInt(2 * pz / 2.4f);
			for (int i = 0; i <= nx; i++)
			{
				float x = Mathf.Lerp(-px, px, i / (float)nx);
				Post(wall, x, zc + pz);
				Post(wall, x, zc - pz);
			}

			for (int k = 1; k < nz; k++)
			{
				float z = Mathf.Lerp(-pz, pz, k / (float)nz);
				Post(wall, -px, zc + z);
				Post(wall, px, zc + z);
			}

			Box(wall, -px - 0.1f, px + 0.1f, EaveY - 0.22f, EaveY, zc + pz - 0.1f, zc + pz + 0.1f, Wood, BoxSides.Standing);
			Box(wall, -px - 0.1f, px + 0.1f, EaveY - 0.22f, EaveY, zc - pz - 0.1f, zc - pz + 0.1f, Wood, BoxSides.Standing);
			Box(wall, -px - 0.1f, -px + 0.1f, EaveY - 0.22f, EaveY, zc - pz + 0.1f, zc + pz - 0.1f, Wood, BoxSides.Standing);
			Box(wall, px - 0.1f, px + 0.1f, EaveY - 0.22f, EaveY, zc - pz + 0.1f, zc + pz - 0.1f, Wood, BoxSides.Standing);

			float top;
			PrismWriter roof = parts.Roof;
			float ux = rx - (rz - (cz - 0.3f));
			if (storeys == 2 && ux > 1.5f)
			{
				// A skirt roof round the core, and a smaller storey set on it with its own hipped roof
				float uz = cz - 0.3f;
				float yt = EaveY + Slope * (rz - uz);
				Skirt(roof, zc, rx, rz, ux, uz, EaveY, yt);
				Box(wall, -ux, ux, yt, yt + 2.7f, zc - uz, zc + uz, plaster, BoxSides.Walls);
				float ehx = ux + 0.8f, ehz = uz + 0.8f;
				float ridge = yt + 2.7f + Slope * ehz;
				RoofX(roof, 0, zc, ehx, ehz, yt + 2.7f, ridge, Mathf.Max(0.3f, ehx - ehz), Roof, LightWood);
				Fascia(roof, zc, ehx, ehz, yt + 2.7f);
				top = ridge;
				Details(parts.Details, f, zc, dx, dz, cx, cz, px, pz, v, ux, uz, yt);
			}
			else
			{
				float ridge = EaveY + Slope * rz;
				float rl = Mathf.Max(0.4f, rx - rz);
				RoofX(roof, 0, zc, rx, rz, EaveY, ridge, rl, Roof, LightWood);
				// Solar on the front slope
				float lowHalf = Mathf.Lerp(rx, rl, 0.2f) - 0.9f, highHalf = Mathf.Lerp(rx, rl, 0.75f) - 0.9f;
				Vector3 e0 = V(-lowHalf, Mathf.Lerp(EaveY, ridge, 0.2f), Mathf.Lerp(zc + rz, zc, 0.2f));
				Vector3 e1 = V(lowHalf, e0.y, e0.z);
				Vector3 t0 = V(-Mathf.Max(0.2f, highHalf), Mathf.Lerp(EaveY, ridge, 0.75f), Mathf.Lerp(zc + rz, zc, 0.75f));
				Vector3 t1 = V(Mathf.Max(0.2f, highHalf), t0.y, t0.z);
				PanelOn(roof, e0, e1, t1, t0, Panel);
				top = ridge;
				Details(parts.Details, f, zc, dx, dz, cx, cz, px, pz, v, 0, 0, 0);
			}

			Fascia(roof, zc, rx, rz, EaveY);
			return top;
		}

		private static void Post(PrismWriter w, float x, float z) =>
			Box(w, x - 0.07f, x + 0.07f, DeckTop, EaveY - 0.22f, z - 0.07f, z + 0.07f, Wood, BoxSides.Walls);

		/// The thin edge of the eaves, a board all the way round
		private static void Fascia(PrismWriter w, float zc, float hx, float hz, float y)
		{
			QuadZ(w, -hx, hx, y - 0.2f, y, zc + hz, 1, DarkWood);
			QuadZ(w, -hx, hx, y - 0.2f, y, zc - hz, -1, DarkWood);
			QuadX(w, zc - hz, zc + hz, y - 0.2f, y, hx, 1, DarkWood);
			QuadX(w, zc - hz, zc + hz, y - 0.2f, y, -hx, -1, DarkWood);
		}

		/// The lower roof of a two-storey house: four slopes from the eaves to the foot of the upper walls
		private static void Skirt(PrismWriter w, float zc, float rx, float rz, float ux, float uz, float y0, float y1)
		{
			Vector3 a = V(-rx, y0, zc + rz), b = V(rx, y0, zc + rz), c = V(rx, y0, zc - rz), d = V(-rx, y0, zc - rz);
			Vector3 e = V(-ux, y1, zc + uz), f = V(ux, y1, zc + uz), g = V(ux, y1, zc - uz), h = V(-ux, y1, zc - uz);
			FormMesh.Poly(w, new[] { a, b, f, e }, new Vector3(0, 1, Slope), Roof);
			FormMesh.Poly(w, new[] { c, d, h, g }, new Vector3(0, 1, -Slope), Roof);
			FormMesh.Poly(w, new[] { b, c, g, f }, new Vector3(Slope, 1, 0), Roof);
			FormMesh.Poly(w, new[] { d, a, e, h }, new Vector3(-Slope, 1, 0), Roof);
			FormMesh.Poly(w, new[] { d, c, b, a }, Vector3.down, LightWood);
		}

		private static void Details(PrismWriter d, FormSpec f, float zc, float dx, float dz, float cx, float cz, float px, float pz, float v,
			float ux, float uz, float yt)
		{
			float front = zc + cz;
			// The front wall is glass between timber posts, a plaster sill under it and a lintel over it
			QuadZ(d, -cx + 0.5f, cx - 0.5f, DeckTop + 0.35f, EaveY - 0.5f, front + 0.03f, 1, Glass);
			int n = Mathf.Max(2, Mathf.CeilToInt((2 * cx - 1.0f) / 1.8f));
			for (int i = 0; i <= n; i++)
			{
				float x = Mathf.Lerp(-cx + 0.5f, cx - 0.5f, i / (float)n);
				Box(d, x - 0.05f, x + 0.05f, DeckTop + 0.35f, EaveY - 0.5f, front + 0.01f, front + 0.08f, LightWood, BoxSides.Standing);
			}

			Box(d, -cx + 0.45f, cx - 0.45f, EaveY - 0.5f, EaveY - 0.38f, front, front + 0.09f, LightWood, BoxSides.Standing);
			Box(d, -cx + 0.45f, cx - 0.45f, DeckTop + 0.25f, DeckTop + 0.35f, front, front + 0.09f, LightWood, BoxSides.Standing);
			// Small windows on the sides and back
			WindowX(d, zc, 1.9f, cx, 1, 1.6f, 1.2f, White, Glass);
			WindowX(d, zc, 1.9f, -cx, -1, 1.6f, 1.2f, White, Glass);
			WindowZ(d, -cx * 0.45f, 1.9f, zc - cz, -1, 1.5f, 1.2f, White, Glass);
			WindowZ(d, cx * 0.45f, 1.9f, zc - cz, -1, 1.5f, 1.2f, White, Glass);
			if (uz > 0)
			{
				// The upper storey: a row of windows on the front, one each side
				int k = Mathf.Max(2, Mathf.FloorToInt(ux * 2 / 2.6f));
				for (int i = 0; i < k; i++)
				{
					float x = Mathf.Lerp(-ux * 0.7f, ux * 0.7f, k == 1 ? 0.5f : i / (float)(k - 1));
					WindowZ(d, x, yt + 1.4f, zc + uz, 1, 1.3f, 1.3f, White, Glass);
				}

				WindowX(d, zc, yt + 1.4f, ux, 1, 1.4f, 1.3f, White, Glass);
				WindowX(d, zc, yt + 1.4f, -ux, -1, 1.4f, 1.3f, White, Glass);
				WindowZ(d, 0f, yt + 1.4f, zc - uz, -1, 1.4f, 1.3f, White, Glass);
			}

			// The garden: a step, stepping stones through a gap in the low hedge, shrubs at the deck's corners
			float edge = zc + dz;
			float yard = f.Depth / 2;
			Box(d, -0.9f, 0.9f, 0f, 0.3f, edge, edge + 0.4f, Stone, BoxSides.Standing);
			for (int i = 0; i < 2; i++)
			{
				float z = edge + 0.4f + 0.2f + i * 0.5f;
				if (z + 0.25f < yard - 0.5f)
				{
					Box(d, -0.45f, 0.45f, 0f, 0.05f, z, z + 0.4f, Stone, BoxSides.Standing);
				}
			}

			float hedgeZ = yard - 0.4f;
			if (hedgeZ > edge + 0.8f)
			{
				float gap = 0.9f;
				Box(d, -f.Width / 2 + 0.5f, -gap, 0f, 0.8f, hedgeZ - 0.25f, hedgeZ + 0.25f, Hedge, BoxSides.Standing);
				Box(d, gap, f.Width / 2 - 0.5f, 0f, 0.8f, hedgeZ - 0.25f, hedgeZ + 0.25f, Hedge, BoxSides.Standing);
			}

			Shrub(d, V(-dx + 0.2f, 0f, edge + 0.5f), 0.55f, 0.9f, Green, 1);
			Shrub(d, V(dx - 0.2f, 0f, edge + 0.5f), 0.55f, 0.9f, Green, 2);
			Shrub(d, V(-dx + 0.1f, 0f, zc - dz - 0.2f), 0.5f, 0.8f, Green, 3);
			Shrub(d, V(dx - 0.1f, 0f, zc - dz - 0.2f), 0.5f, 0.8f, Green, 4);
			// Planters on the deck at the front corners
			Planter(d, -dx + 1.2f, DeckTop, zc + dz - 0.5f, 1.6f, 0.4f, DarkWood, Green);
			Planter(d, dx - 1.2f, DeckTop, zc + dz - 0.5f, 1.6f, 0.4f, DarkWood, Green);
		}
	}
}
