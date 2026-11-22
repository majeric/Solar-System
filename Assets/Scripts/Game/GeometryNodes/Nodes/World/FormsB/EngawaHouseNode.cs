using UnityEngine;
using GeometryNodes;
using static Heliopause.GeometryNodes.FormKitB;

namespace Heliopause.GeometryNodes
{
	/// Appleforth's engawa house (Japanese timber houses): a low post-and-beam house with a glazed front and a sliding timber door,
	/// ringed by a raised timber veranda (the engawa) under a deep planted roof with rounded corners, a timber edge and underside,
	/// carried on the veranda's posts; tilted solar on legs and shrubs stand on it. The hipped roof it had is gone (Majeric,
	/// 2026-11-21: "no pitched roofs at all"; docs/solarpunk-building-review.md): the deep eave is Appleforth's "layered eaves", and a
	/// second storey draws back above it, as a machiya's does, under its own planted roof. Steps run down from the veranda through a
	/// gap in the low front hedge; windows on both sides and the back of every storey. Walls plaster white, glass blue.
	[GeoNode("World/Engawa House")]
	public class EngawaHouseNode : FormNodeB
	{
		protected override float DefaultWidth => 16;
		protected override float DefaultDepth => 13;
		protected override int DefaultStoreys => 1;

		private const float DeckTop = 0.6f;
		private const float EaveY = 3.2f;
		private const float RoofThick = 0.3f;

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
			float ux = cx - 0.3f, uz = cz - 0.3f;
			if (storeys == 2 && ux > 1.5f)
			{
				// The veranda's deep planted eave, and a smaller storey set back on it under its own planted roof
				float yt = EaveY + RoofThick;
				PlantedRoof(roof, -rx, rx, zc - rz, zc + rz, yt, RoofThick, 0.9f);
				EaveShrubs(roof, rx, zc + rz - 0.45f, yt, ux + 0.9f);
				Box(wall, -ux, ux, yt, yt + 2.7f, zc - uz, zc + uz, plaster, BoxSides.Walls);
				float yr = yt + 2.7f + RoofThick;
				PlantedRoof(roof, -ux - 0.8f, ux + 0.8f, zc - uz - 0.8f, zc + uz + 0.8f, yr, RoofThick, 0.7f);
				RoofTop(roof, ux, zc - uz, zc + uz, yr);
				top = yr + 1.0f;
				Details(parts.Details, f, zc, dx, dz, cx, cz, px, pz, v, ux, uz, yt);
			}
			else
			{
				float yr = EaveY + RoofThick;
				PlantedRoof(roof, -rx, rx, zc - rz, zc + rz, yr, RoofThick, 0.9f);
				EaveShrubs(roof, rx, zc + rz - 0.45f, yr, 0f);
				RoofTop(roof, cx, zc - cz, zc + cz, yr);
				top = yr + 1.0f;
				Details(parts.Details, f, zc, dx, dz, cx, cz, px, pz, v, 0, 0, 0);
			}

			return top;
		}

		/// On a planted roof over a storey: a solar panel each side of the middle, tilted to the front on timber legs
		private static void RoofTop(PrismWriter w, float hx, float zb, float zf, float y)
		{
			foreach (int side in new[] { -1, 1 })
			{
				SolarOnLegs(w, side * 0.5f, side * Mathf.Max(1.6f, hx - 0.6f), Mathf.Lerp(zb, zf, 0.6f), Mathf.Lerp(zb, zf, 0.25f), y);
			}
		}

		/// Shrubs along the front of the planted eave over the veranda, leaving the middle clear (where the upper storey stands, when
		/// there is one)
		private static void EaveShrubs(PrismWriter w, float rx, float z, float y, float clear)
		{
			int n = Mathf.Max(2, Mathf.FloorToInt(rx / 1.6f));
			for (int i = 0; i < n; i++)
			{
				float x = Mathf.Lerp(-rx + 0.9f, rx - 0.9f, i / (float)(n - 1));
				if (Mathf.Abs(x) > clear + 0.4f || clear <= 0)
				{
					Shrub(w, V(x, y, z), 0.32f, 0.5f, Hedge, i + 11);
				}
			}
		}

		private static void Post(PrismWriter w, float x, float z) =>
			Box(w, x - 0.07f, x + 0.07f, DeckTop, EaveY - 0.22f, z - 0.07f, z + 0.07f, Wood, BoxSides.Walls);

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
			// The front door in the middle of the glass: a sliding timber door in a pale frame, a pane at its head, clear of the posts
			QuadZ(d, -0.68f, 0.68f, DeckTop, DeckTop + 2.35f, front + 0.12f, 1, LightWood);
			QuadZ(d, -0.56f, 0.56f, DeckTop, DeckTop + 2.25f, front + 0.14f, 1, Wood);
			QuadZ(d, -0.4f, 0.4f, DeckTop + 1.45f, DeckTop + 2.1f, front + 0.16f, 1, Glass);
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

			// The garden: stone steps down from the veranda to the ground through a gap in the low hedge, shrubs at the deck's corners
			float edge = zc + dz;
			float yard = f.Depth / 2;
			StoopZ(d, 0f, edge, 1, 1.6f, DeckTop, Stone);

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
