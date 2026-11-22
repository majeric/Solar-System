using UnityEngine;
using GeometryNodes;
using static Heliopause.GeometryNodes.FormKitB;

namespace Heliopause.GeometryNodes
{
	/// Saltmere's boathouse on stilts (Venetian lagoon houses, Frisian and Baltic stilt houses): a timber deck on
	/// piers a metre above the water, with a covered boat bay at one end whose open water slot faces the jetty under a planted barrel
	/// vault with glass ends, and a living house beside it that rises one to three storeys, with a balcony over the jetty, broad windows
	/// on its front, back and sides, and a planted flat roof with rounded corners carrying tilted solar on legs and shrubs. The vault
	/// and the flat roof replace the pitched roofs it had (Majeric, 2026-11-21: "no pitched roofs at all";
	/// docs/solarpunk-building-review.md). The y = 0 plane is the water: the piers go down below it.
	[GeoNode("World/Stilt House")]
	public class StiltHouseNode : FormNodeB
	{
		protected override float DefaultWidth => 18;
		protected override float DefaultDepth => 14;
		protected override int DefaultStoreys => 2;

		private const float Margin = 0.4f;
		private const float DeckTop = 1.0f;
		private const float DeckThick = 0.2f;
		private const float Storey = 3.0f;

		protected override float Build(NodeContext ctx, FormSpec f, FormParts parts)
		{
			float w = f.Width, d = f.Depth;
			int storeys = Mathf.Clamp(f.Storeys, 1, 3);
			float jetty = Mathf.Clamp(d * 0.28f, 2.2f, 5f);
			jetty = Mathf.Min(jetty, d - Margin - 3.5f);
			float zh = d / 2 - jetty;
			float zb = -d / 2 + Margin;
			float yd = DeckTop;
			float wb = Mathf.Min(Mathf.Clamp((w - 2 * Margin) * 0.42f, 3.4f, 7f), w - 2 * Margin - 3f);
			float xb0 = -w / 2 + Margin, xb1 = xb0 + wb;
			float xr = w / 2 - Margin;
			float hl = Storey * storeys;
			float hb = Mathf.Max(3.4f, Mathf.Min(hl, 4.2f));
			Color living = f.Rnd(1) < 0.5f ? White : new Color(0.86f, 0.91f, 0.91f);
			Color bay = new Color(0.78f, 0.84f, 0.85f);
			PrismWriter wall = parts.Walls;

			// The decks, leaving the boat slot open to the water from the back of the bay out past the jetty
			float slotX0 = xb0 + 0.4f, slotX1 = xb1 - 0.5f;
			float dy0 = yd - DeckThick;
			Box(wall, -w / 2, slotX0, dy0, yd, -d / 2, d / 2, LightWood, BoxSides.All);
			Box(wall, slotX1, w / 2, dy0, yd, -d / 2, d / 2, LightWood, BoxSides.All);
			Box(wall, slotX0, slotX1, dy0, yd, -d / 2, -d / 2 + 0.9f, LightWood, BoxSides.All);

			// Piers on a grid, wherever there is deck above them
			int nx = Mathf.Max(2, Mathf.RoundToInt(w / 2.6f) + 1);
			int nz = Mathf.Max(2, Mathf.RoundToInt(d / 2.6f) + 1);
			for (int i = 0; i < nx; i++)
			{
				float x = Mathf.Lerp(-w / 2 + 0.3f, w / 2 - 0.3f, i / (float)(nx - 1));
				for (int k = 0; k < nz; k++)
				{
					float z = Mathf.Lerp(-d / 2 + 0.3f, d / 2 - 0.3f, k / (float)(nz - 1));
					bool inSlot = x > slotX0 + 0.1f && x < slotX1 - 0.1f && z > -d / 2 + 1.0f;
					if (!inSlot)
					{
						Box(wall, x - 0.14f, x + 0.14f, -1.4f, dy0, z - 0.14f, z + 0.14f, DarkWood, BoxSides.All);
					}
				}
			}

			// The boat bay: two piers and a lintel with the dark of the slot between, a back wall, a planted roof
			float bayTop = yd + hb;
			Box(wall, xb0, xb0 + 0.5f, yd, bayTop, zb, zh, bay, BoxSides.All);
			QuadX(wall, zb, zh, yd, bayTop, xb0 + 0.51f, 1, DarkWood);
			Box(wall, xb1 - 0.5f, xb1, yd, bayTop, zb, zh, bay, BoxSides.All);
			QuadX(wall, zb, zh, yd, bayTop, xb1 - 0.51f, -1, DarkWood);
			Box(wall, xb0 + 0.5f, xb1 - 0.5f, yd, bayTop, zb, zb + 0.4f, bay, BoxSides.All);
			QuadZ(wall, xb0 + 0.5f, xb1 - 0.5f, yd, bayTop, zb + 0.41f, 1, Dark);
			Box(wall, xb0 + 0.5f, xb1 - 0.5f, bayTop - 1.2f, bayTop, zb + 0.4f, zh, bay, BoxSides.All);
			QuadY(wall, xb0 + 0.5f, xb1 - 0.5f, zb + 0.4f, zh, bayTop - 1.21f, -1, DarkWood);

			// The living house beside it
			float hx = (xr - xb1) / 2;
			Box(wall, xb1, xr, yd, yd + hl, zb, zh, living, BoxSides.All);
			Box(wall, xb1 - 0.02f, xr + 0.02f, yd, yd + 0.5f, zb - 0.02f, zh + 0.02f, DarkStone, BoxSides.All);

			// Roofs: a planted vault over the bay, its glass ends to the jetty and the back; a planted flat roof over the house
			PrismWriter roof = parts.Roof;
			float bayHx = wb / 2;
			float bayZ0 = zb - 0.2f, bayZ1 = zh + 0.6f;
			float bayRise = Mathf.Clamp(bayHx * 0.6f, 1.2f, 2.0f);
			PlantedVaultZ(roof, (xb0 + xb1) / 2, bayHx, bayZ0, bayZ1, bayTop, bayRise);
			const float RoofThick = 0.3f;
			float lz0 = zb - 0.3f, lz1 = zh + 0.6f;
			float lx0 = xb1, lx1 = xr + 0.35f;
			float livingTop = yd + hl + RoofThick;
			PlantedRoof(roof, lx0, lx1, lz0, lz1, livingTop, RoofThick, 0.6f);
			float mid = (lx0 + lx1) / 2;
			float zs0 = Mathf.Lerp(lz0, lz1, 0.55f), zs1 = Mathf.Lerp(lz0, lz1, 0.2f);
			if (lx1 - lx0 > 4.4f)
			{
				SolarOnLegs(roof, lx0 + 0.5f, mid - 0.25f, zs0, zs1, livingTop);
				SolarOnLegs(roof, mid + 0.25f, lx1 - 0.5f, zs0, zs1, livingTop);
			}
			else
			{
				SolarOnLegs(roof, lx0 + 0.5f, lx1 - 0.5f, zs0, zs1, livingTop);
			}

			for (int i = 0; i < 3; i++)
			{
				Shrub(roof, V(Mathf.Lerp(lx0 + 0.8f, lx1 - 0.8f, i / 2f), livingTop, lz1 - 0.5f), 0.34f, 0.55f, Hedge, i + 7);
			}

			Details(parts.Details, f, storeys, zh, xb0, xb1, xr, yd, hl, slotX0, slotX1, bayTop);
			return Mathf.Max(bayTop + bayRise, livingTop + 1.0f);
		}
		private static void Details(PrismWriter d, FormSpec f, int storeys, float zh, float xb0, float xb1, float xr, float yd, float hl, float slotX0, float slotX1,
			float bayTop)
		{
			float w = f.Width;
			float depth = f.Depth;
			float xl = xb1;
			float span = xr - xl;
			// The door at the bay end of the front, windows in the rest
			float doorX = xl + 1.2f;
			QuadZ(d, doorX - 0.62f, doorX + 0.62f, yd, yd + 2.45f, zh + 0.02f, 1, White);
			QuadZ(d, doorX - 0.5f, doorX + 0.5f, yd, yd + 2.35f, zh + 0.04f, 1, Wood);
			QuadZ(d, doorX - 0.4f, doorX + 0.4f, yd + 1.5f, yd + 2.25f, zh + 0.05f, 1, Glass);
			// Broad windows: across the front and the back of every storey, two down the outer side, and on the side over the bay's vault
			// where a storey stands clear of it
			float zb = -depth / 2 + Margin;
			int columns = Mathf.Max(1, Mathf.FloorToInt((span - 2.6f) / 2.2f));
			int backColumns = Mathf.Max(1, Mathf.FloorToInt((span - 1.2f) / 2.2f));
			for (int k = 0; k < storeys; k++)
			{
				float y = yd + Storey * k + 1.6f;
				for (int c = 0; c < columns; c++)
				{
					float x = Mathf.Lerp(xl + 2.8f, xr - 1.0f, columns == 1 ? 0.5f : c / (float)(columns - 1));
					WindowZ(d, x, y, zh, 1, 1.5f, 1.8f, White, Glass);
				}

				if (k > 0)
				{
					WindowZ(d, doorX, y, zh, 1, 1.2f, 1.8f, White, Glass);
				}

				for (int c = 0; c < backColumns; c++)
				{
					float x = Mathf.Lerp(xl + 1.1f, xr - 1.1f, backColumns == 1 ? 0.5f : c / (float)(backColumns - 1));
					WindowZ(d, x, y, zb, -1, 1.4f, 1.6f, White, Glass);
				}

				WindowX(d, Mathf.Lerp(zb, zh, 0.28f), y, xr, 1, 1.4f, 1.7f, White, Glass);
				WindowX(d, Mathf.Lerp(zb, zh, 0.72f), y, xr, 1, 1.4f, 1.7f, White, Glass);
				if (y - 0.95f > bayTop + 0.2f)
				{
					WindowX(d, (zb + zh) / 2, y, xl, -1, 1.4f, 1.6f, White, Glass);
				}
			}

			// A balcony over the jetty on the upper floor
			if (storeys > 1)
			{
				float bx0 = xl + 2.0f, bx1 = xr - 0.3f;
				float by = yd + Storey;
				Box(d, bx0, bx1, by - 0.18f, by, zh, zh + 1.0f, LightWood, BoxSides.All);
				Box(d, bx0 + 0.1f, bx0 + 0.2f, yd, by - 0.18f, zh + 0.8f, zh + 0.9f, DarkWood, BoxSides.All);
				Box(d, bx1 - 0.2f, bx1 - 0.1f, yd, by - 0.18f, zh + 0.8f, zh + 0.9f, DarkWood, BoxSides.All);
				RailX(d, bx0, bx1, zh + 0.95f, by);
				RailZ(d, zh, zh + 0.95f, bx0 + 0.05f, by);
				RailZ(d, zh, zh + 0.95f, bx1 - 0.05f, by);
				Planter(d, (bx0 + bx1) / 2, by, zh + 0.6f, Mathf.Min(2.4f, bx1 - bx0 - 1f), 0.3f, Wood, Green);
			}

			// The jetty's railings: along the front and the outer side, and down both sides of the boat slot
			float front = depth / 2 - 0.08f;
			RailX(d, xr - 0.2f, w / 2 - 0.1f, front, yd);
			RailX(d, slotX1 + 0.1f, xr - 0.2f, front, yd);
			RailX(d, -w / 2 + 0.1f, slotX0 - 0.1f, front, yd);
			RailZ(d, zh + 1.0f, front, w / 2 - 0.1f, yd);
			RailZ(d, zh + 1.0f, front, -w / 2 + 0.1f, yd);
			RailZ(d, zh + 1.0f, front, slotX1 + 0.08f, yd);
			RailZ(d, zh + 1.0f, front, slotX0 - 0.08f, yd);

			// Bollards at the slot's mouth, planters and shrubs on the jetty
			Box(d, slotX1 + 0.15f, slotX1 + 0.4f, yd, yd + 0.5f, front - 0.5f, front - 0.25f, DarkStone, BoxSides.All);
			Box(d, slotX0 - 0.4f, slotX0 - 0.15f, yd, yd + 0.5f, front - 0.5f, front - 0.25f, DarkStone, BoxSides.All);
			Planter(d, xr - 2.2f, yd, zh + 0.4f, 1.8f, 0.4f, Wood, Green);
			Shrub(d, V(xr - 2.2f, yd + 0.4f, zh + 0.6f), 0.45f, 0.7f, Green, 1);
			Shrub(d, V(-w / 2 + 1.0f, yd, zh + 1.2f), 0.5f, 0.8f, Green, 2);
		}

		/// A railing along x between two points at z, from deck level y: posts every 1.8 m and a cyan top rail
		private static void RailX(PrismWriter d, float x0, float x1, float z, float y)
		{
			if (x1 - x0 < 0.3f)
			{
				return;
			}

			int n = Mathf.CeilToInt((x1 - x0) / 1.8f);
			for (int i = 0; i <= n; i++)
			{
				float x = Mathf.Lerp(x0, x1, i / (float)n);
				Box(d, x - 0.04f, x + 0.04f, y, y + 1.0f, z - 0.04f, z + 0.04f, White, BoxSides.All);
			}

			Box(d, x0, x1, y + 0.96f, y + 1.04f, z - 0.04f, z + 0.04f, Railing, BoxSides.All);
		}

		private static void RailZ(PrismWriter d, float z0, float z1, float x, float y)
		{
			if (z1 - z0 < 0.3f)
			{
				return;
			}

			int n = Mathf.CeilToInt((z1 - z0) / 1.8f);
			for (int i = 0; i <= n; i++)
			{
				float z = Mathf.Lerp(z0, z1, i / (float)n);
				Box(d, x - 0.04f, x + 0.04f, y, y + 1.0f, z - 0.04f, z + 0.04f, White, BoxSides.All);
			}

			Box(d, x - 0.04f, x + 0.04f, y + 0.96f, y + 1.04f, z0, z1, Railing, BoxSides.All);
		}
	}
}
