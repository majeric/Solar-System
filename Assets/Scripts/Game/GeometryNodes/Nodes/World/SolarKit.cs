using System.Collections.Generic;
using UnityEngine;
using GeometryNodes;
using static Heliopause.GeometryNodes.FormKitB;

namespace Heliopause.GeometryNodes
{
	/// The house style as parts (Majeric, 2026-11-03: "The town building look modern, not solar punk"), taken from what already
	/// reads as solarpunk: Building/Floors' white bullnose slab standing proud of a band of blue glass set in, the grammar's
	/// terraces, each tier drawing back onto a planted tray behind a glass rail, roof gardens, soft rounded outlines and beds at
	/// the foot. A province keeps its tradition in the massing; these are what every province's buildings are made of
	public static class SolarKit
	{
		public const float Storey = 3.4f, Slab = 0.4f, Proud = 0.3f, GlassIn = 0.2f;

		public static readonly Color Garden = new(0.40f, 0.63f, 0.29f);
		public static readonly Color Water = new(0.35f, 0.62f, 0.78f, 0);
		public static readonly Color Lime = new(0.95f, 0.93f, 0.87f);

		/// How much of a storey is white under the glass: more of it reads as a house, less as an office
		public const float HouseSpandrel = 1.25f;

		/// Rails are glass: pale, so they don't take over from the white and the green
		private static readonly Color RailGlass = new(0.66f, 0.82f, 0.88f, 0);

		/// A soft outline about a point: a rectangle whose corners are this round, as a share of the shorter half
		public static List<Vector2> Soft(float cx, float cz, float hx, float hz, float round = 0.5f)
		{
			List<Vector2> outline = BuildingOps.RoundedRect(hx, hz, Mathf.Min(hx, hz) * round, 3);
			for (int i = 0; i < outline.Count; i++)
			{
				outline[i] += new Vector2(cx, cz);
			}

			return outline;
		}

		/// Floors on an outline from y up, each a white rim, a white spandrel and a band of glass set in, a rim on top; returns the top
		public static float Floors(PrismWriter w, List<Vector2> outline, float y, int floors, Color? tint = null, float spandrel = HouseSpandrel)
		{
			Color white = tint ?? White;
			List<Vector2> wall = BuildingOps.Inset(outline, 0.05f);
			List<Vector2> glass = BuildingOps.Inset(outline, GlassIn);
			for (int f = 0; f < floors; f++)
			{
				float y0 = y + f * Storey;
				w.Rim(outline, y0, Slab, Proud, white);
				w.Prism(wall, y0 + Slab, y0 + Slab + spandrel, white);
				w.Ring(wall, glass, y0 + Slab + spandrel, true, white);
				w.Prism(glass, y0 + Slab + spandrel, y0 + Storey, Glass, null, null, true);
			}

			float top = y + floors * Storey;
			w.Rim(outline, top, Slab, Proud, white);
			return top + Slab;
		}

		/// A planted tray on an outline, behind a glass rail, with shrubs along its edge wherever the tier above leaves room
		public static void Terrace(PrismWriter w, List<Vector2> outline, List<Vector2> above, float y, int seed, float spacing = 2.4f, bool rail = true)
		{
			w.Prism(BuildingOps.Inset(outline, 0.2f), y, y + 0.22f, White, Garden);
			if (rail)
			{
				Rail(w, BuildingOps.Inset(outline, 0.05f), y);
			}

			Plants(w, BuildingOps.Inset(outline, 0.8f), above, y + 0.22f, seed, spacing);
		}

		/// A glass rail round an outline: two faces and a top, so it reads from the deck as from outside
		public static void Rail(PrismWriter w, List<Vector2> outline, float y)
		{
			const float Height = 0.95f;
			List<Vector2> inner = BuildingOps.Inset(outline, 0.05f);
			w.Walls(outline, y, y + Height, true, RailGlass, true);
			w.Walls(inner, y, y + Height, false, RailGlass, true);
			w.Ring(outline, inner, y + Height, true, RailGlass, true);
		}

		/// Shrubs every so far along an outline, none under what stands above it
		public static void Plants(PrismWriter w, List<Vector2> outline, List<Vector2> above, float y, int seed, float spacing)
		{
			float travelled = spacing * 0.5f;
			int number = 0;
			for (int k = 0; k < outline.Count; k++)
			{
				Vector2 a = outline[k], b = outline[(k + 1) % outline.Count];
				float length = (b - a).magnitude;
				while (travelled < length)
				{
					Vector2 p = Vector2.Lerp(a, b, travelled / length);
					travelled += spacing;
					number++;
					if (above == null || !Inside(above, p))
					{
						float size = 0.45f + 0.35f * Hash(seed, number);
						Shrub(w, V(p.x, y, p.y), size, size * 1.5f, Tone(Hedge, 1 + 0.35f * Hash(seed, number + 50)), seed + number);
					}
				}

				travelled -= length;
			}
		}

		private const float BedDepth = 0.28f;

		/// A bed of planting at a building's foot, along the front
		public static void FootBed(PrismWriter w, float x0, float x1, float z, int seed)
		{
			Box(w, x0, x1, 0, 0.3f, z, z + BedDepth, White, BoxSides.Walls);
			Box(w, x0 + 0.05f, x1 - 0.05f, 0.3f, 0.34f, z + 0.04f, z + BedDepth - 0.04f, Garden, BoxSides.Standing);
			for (float x = x0 + 0.4f; x < x1 - 0.2f; x += 1.1f)
			{
				Shrub(w, V(x, 0.3f, z + BedDepth / 2), 0.22f, 0.55f, Hedge, seed + (int)(x * 3));
			}
		}

		/// A low white dome on a roof
		public static void Dome(PrismWriter w, Vector3 at, float radius, int seed)
		{
			List<Vector3[]> rings = new List<Vector3[]>();
			const int Bands = 4;
			for (int k = 0; k <= Bands; k++)
			{
				float a = k / (float)Bands * Mathf.PI * 0.46f;
				rings.Add(FarmKit.Ring(at + Vector3.up * (Mathf.Sin(a) * radius * 0.8f), radius * Mathf.Cos(a), radius * Mathf.Cos(a), 1, 12));
			}

			FarmKit.Loft(w, rings, White, seed, 0.02f);
		}

		/// A tree in a bed
		public static void Tree(PrismWriter w, Vector3 at, float height, int seed)
		{
			FormKit.Cylinder(w, at, 0.14f, height * 0.5f, 5, DarkWood, 0.09f, false);
			FormKit.Blob(w, at + Vector3.up * (height * 0.72f), V(height * 0.3f, height * 0.3f, height * 0.3f), Tone(Garden, 0.9f), seed);
		}

		private static bool Inside(List<Vector2> polygon, Vector2 p)
		{
			bool inside = false;
			for (int i = 0, j = polygon.Count - 1; i < polygon.Count; j = i++)
			{
				if (polygon[i].y > p.y != polygon[j].y > p.y && p.x < (polygon[j].x - polygon[i].x) * (p.y - polygon[i].y) / (polygon[j].y - polygon[i].y) + polygon[i].x)
				{
					inside = !inside;
				}
			}

			return inside;
		}
	}

	/// Dryfield's town house in the house style: still a house turned in on its court, as North Africa and the Mediterranean build,
	/// with few openings to the street, but round-cornered, its roof a planted ring, the glass all round the court, a white dome
	/// and a soft round wind catcher. Upper storeys stand at the back and step down to the court
	[GeoNode("World/Garden Court")]
	public class GardenCourtNode : FormNodeB
	{
		protected override float DefaultWidth => 16;
		protected override float DefaultDepth => 14;

		private const float Height = 3.6f;

		protected override float Build(NodeContext ctx, FormSpec f, FormParts parts)
		{
			float hx = f.Width / 2 - SolarKit.Proud, hz = f.Depth / 2 - SolarKit.Proud;
			PrismWriter w = parts.Walls;
			List<Vector2> outer = SolarKit.Soft(0, 0, hx, hz, 0.45f);
			List<Vector2> court = SolarKit.Soft(0, hz * 0.1f, hx * 0.52f, hz * 0.46f, 0.7f);

			// The thick white wall, a plinth at its foot; the court's walls in glass over a white dado
			float roof = Height + SolarKit.Slab;
			List<Vector2> foot = BuildingOps.Inset(outer, -0.12f);
			List<Vector2> rim = BuildingOps.Inset(outer, -SolarKit.Proud);
			List<Vector2> edge = BuildingOps.Inset(outer, 0.1f);
			w.Walls(foot, 0, 0.3f, true, SolarKit.Lime);
			w.Ring(foot, outer, 0.3f, true, SolarKit.Lime);
			w.Walls(outer, 0.3f, Height, true, White);
			w.Walls(court, 0, 0.8f, false, White);
			w.Walls(court, 0.8f, Height - 0.7f, false, Glass, true);
			w.Walls(court, Height - 0.7f, roof, false, White);
			w.Ring(rim, outer, Height, false, White);
			w.Walls(rim, Height, roof, true, White);
			w.Ring(rim, edge, roof, true, White);
			w.Cap(court, 0.04f, true, FormKit.Paving);

			// The roof is a planted ring, and a pool and a tree in the court
			parts.Roof.Ring(edge, court, roof + 0.02f, true, SolarKit.Garden);
			SolarKit.Rail(parts.Roof, court, roof);
			List<Vector2> pool = SolarKit.Soft(-hx * 0.18f, hz * 0.14f, hx * 0.2f, hz * 0.16f, 1);
			parts.Details.Cap(pool, 0.08f, true, SolarKit.Water);
			SolarKit.Tree(parts.Details, V(hx * 0.22f, 0.04f, hz * 0.2f), Mathf.Clamp(f.Width * 0.3f, 2.6f, 5), f.Seed);

			// The upper storeys at the back, drawn in, on the planted ring
			List<Vector2> upper = f.Storeys > 1 ? SolarKit.Soft(0, -hz * 0.68f, hx * 0.72f, hz * 0.24f, 0.9f) : null;
			float top = roof;
			if (upper != null)
			{
				top = SolarKit.Floors(w, upper, roof, f.Storeys - 1);
				SolarKit.Terrace(parts.Roof, BuildingOps.Inset(upper, 0.1f), null, top, f.Seed);
			}

			SolarKit.Plants(parts.Details, BuildingOps.Inset(outer, 0.7f), upper, roof, f.Seed, 2.2f);
			SolarKit.Dome(parts.Roof, V(-hx * 0.66f, roof, hz * 0.62f), Mathf.Min(hx, hz) * 0.27f, f.Seed);
			float tall = WindCatcher(parts.Roof, f, hx, hz, roof, top);
			Front(parts.Details, f, hx, hz);
			return Mathf.Max(top, tall);
		}

		/// A round white tower on the back corner, its openings near the top in blue, a soft cap
		private static float WindCatcher(PrismWriter w, FormSpec f, float hx, float hz, float roof, float top)
		{
			float radius = Mathf.Clamp(Mathf.Min(f.Width, f.Depth) * 0.085f, 0.6f, 1.1f);
			float x = hx * 0.72f, z = -hz * 0.7f;
			float height = top + radius * 4;
			List<Vector2> round = SolarKit.Soft(x, z, radius, radius, 1);
			w.Prism(round, roof, height, White);
			w.Prism(BuildingOps.Inset(round, 0.06f), height, height + 1, Glass, null, null, true);
			w.Rim(round, height + 1, 0.25f, 0.14f, White);
			SolarKit.Dome(w, V(x, height + 1.25f, z), radius * 1.05f, f.Seed + 1);
			return height + 1.25f + radius;
		}

		/// The arched door, tall slits of glass to the street, and beds along the foot
		private static void Front(PrismWriter d, FormSpec f, float hx, float hz)
		{
			ArchZ(d, 0, 0.1f, 2, 2.9f, hz + 0.02f, 1, White);
			ArchZ(d, 0, 0.1f, 1.5f, 2.6f, hz + 0.04f, 1, Wood);
			int slits = Mathf.Clamp(Mathf.RoundToInt(hx / 2.5f), 1, 3);
			for (int k = 1; k <= slits; k++)
			{
				foreach (int side in new[] { -1, 1 })
				{
					ArchZ(d, side * (0.8f + hx * 0.7f * k / (slits + 0.5f)), 1, 0.7f, 2.2f, hz + 0.02f, 1, Glass, 4);
				}
			}

			foreach (int side in new[] { -1, 1 })
			{
				for (int k = -1; k <= 1; k++)
				{
					ArchX(d, k * hz * 0.45f, side * (hx + 0.02f), side);
				}

				SolarKit.FootBed(d, side > 0 ? 1.3f : -hx * 0.72f, side > 0 ? hx * 0.72f : -1.3f, hz + 0.02f, f.Seed + side);
			}
		}

		/// A slit of glass in a side wall
		private static void ArchX(PrismWriter d, float z, float x, int side)
		{
			QuadX(d, z - 0.35f, z + 0.35f, 1, 2.7f, x, side, Glass);
		}
	}

	/// Saltmere's town house in the house style: still a canal front, a row of narrow tall houses each with its gable to the street,
	/// but each a soft bow of white slab and blue glass under a bell gable, its top storey drawn back onto a planted balcony and a
	/// garden on its roof. Bays differ in height, as a canal front does
	[GeoNode("World/Garden Row")]
	public class GardenRowNode : FormNodeB
	{
		protected override float DefaultWidth => 18;
		protected override float DefaultDepth => 12;
		protected override int DefaultStoreys => 4;

		private const float DrawBack = 1.5f;

		/// A canal front's fronts differ: whites and a pale warm wash, no two neighbours alike by much
		private static readonly Color[] Fronts = { White, new(0.96f, 0.91f, 0.80f), White, new(0.97f, 0.88f, 0.82f), new(0.90f, 0.94f, 0.92f) };

		protected override float Build(NodeContext ctx, FormSpec f, FormParts parts)
		{
			int bays = Mathf.Clamp(Mathf.RoundToInt(f.Width / 4.4f), 1, 6);
			float half = f.Width / bays / 2;
			float hz = f.Depth / 2 - SolarKit.Proud;
			float tallest = 0;
			for (int b = 0; b < bays; b++)
			{
				float x = -f.Width / 2 + half * (2 * b + 1);
				int salt = 7 * b + 3;
				int floors = Mathf.Max(1, f.Storeys - (f.Rnd(salt) > 0.55f ? 0 : 1));
				float top = Bay(parts, f, x, half - SolarKit.Proud * 0.4f, hz, floors, salt);
				tallest = Mathf.Max(tallest, top);
			}

			return tallest;
		}

		private static float Bay(FormParts parts, FormSpec f, float x, float half, float hz, int floors, int salt)
		{
			PrismWriter w = parts.Walls;
			List<Vector2> body = SolarKit.Soft(x, 0, half, hz, 0.45f);
			Color tint = Fronts[salt % Fronts.Length];
			float y = floors > 1 ? SolarKit.Floors(w, body, 0, floors - 1, tint) : 0;

			// The top storey drawn back, with a planted balcony in front of it
			float upperZ = -DrawBack / 2;
			List<Vector2> upper = SolarKit.Soft(x, upperZ, half * 0.96f, hz - DrawBack / 2, 0.45f);
			if (floors > 1)
			{
				SolarKit.Terrace(parts.Details, BuildingOps.Inset(body, 0.1f), upper, y, f.Seed + salt, 1.5f, false);
			}

			float top = SolarKit.Floors(w, upper, y, 1, tint);
			parts.Roof.Prism(BuildingOps.Inset(upper, 0.3f), top, top + 0.2f, White, SolarKit.Garden);
			SolarKit.Plants(parts.Roof, BuildingOps.Inset(upper, 1.1f), null, top + 0.2f, f.Seed + salt, 2);
			float crest = Gable(parts.Roof, x, half * 0.92f, top, upperZ + hz - DrawBack / 2, f.Rnd(salt + 1), tint);

			// The door in its bay's bow, and a bed beside it
			Box(parts.Details, x - 0.8f, x + 0.8f, 0, 2.7f, hz - 0.15f, hz + SolarKit.Proud + 0.02f, White);
			ArchZ(parts.Details, x, 0.05f, 1.2f, 2.5f, hz + SolarKit.Proud + 0.04f, 1, Wood);
			return crest;
		}

		/// A soft bell gable standing on the front of the roof: a white plate with a round window, the canal front's silhouette
		private static float Gable(PrismWriter w, float x, float half, float y, float z, float shape, Color tint)
		{
			float rise = half * (1.5f + 0.6f * shape);
			List<Vector3> front = new List<Vector3>();
			List<Vector3> back = new List<Vector3>();
			const int Steps = 8;
			for (int k = 0; k <= Steps; k++)
			{
				// Bell: out at the foot, drawn in at the neck, round at the head
				float t = k / (float)Steps;
				float a = t * Mathf.PI;
				float across = Mathf.Cos(a) * half * (0.42f + 0.58f * Mathf.Pow(Mathf.Abs(Mathf.Cos(a)), 4));
				float up = Mathf.Pow(Mathf.Abs(Mathf.Sin(a)), 0.7f) * rise;
				front.Add(V(x + across, y + up, z));
				back.Add(V(x + across, y + up, z - 0.3f));
			}

			Fill(w, front, Vector3.forward, tint);
			Fill(w, back, Vector3.back, tint);
			for (int k = 0; k < Steps; k++)
			{
				Vector3 out0 = (front[k] + front[k + 1]) / 2 - V(x, y, z);
				w.Polygon(new[] { front[k], front[k + 1], back[k + 1], back[k] }, new Vector3(out0.x, out0.y, 0), tint);
			}

			ArchZ(w, x, y + rise * 0.14f, half * 0.5f, rise * 0.46f, z + 0.02f, 1, Glass, 4);
			return y + rise;
		}
	}

	/// Saltmere's outer house in the house style: still raised on piers over wet ground, with a boat bay, but a soft oval deck
	/// behind a glass rail, a round glazed pavilion on it and a planted vault over the bay
	[GeoNode("World/Garden Stilt House")]
	public class GardenStiltHouseNode : FormNodeB
	{
		protected override float DefaultWidth => 16;
		protected override float DefaultDepth => 12;

		private const float DeckHeight = 1.3f;

		protected override float Build(NodeContext ctx, FormSpec f, FormParts parts)
		{
			float hx = f.Width / 2 - SolarKit.Proud, hz = f.Depth / 2 - SolarKit.Proud;
			PrismWriter w = parts.Walls;
			List<Vector2> deck = SolarKit.Soft(0, 0, hx, hz, 1);
			foreach (Vector2 p in BuildingOps.Inset(deck, 0.9f))
			{
				FormKit.Cylinder(w, V(p.x, 0, p.y), 0.14f, DeckHeight, 6, DarkWood);
			}

			w.Rim(deck, DeckHeight - SolarKit.Slab, SolarKit.Slab, SolarKit.Proud, White);
			parts.Details.Cap(BuildingOps.Inset(deck, 0.02f), DeckHeight + 0.02f, true, LightWood);
			SolarKit.Rail(parts.Details, BuildingOps.Inset(deck, 0.1f), DeckHeight);

			// The pavilion at the back of the deck, and its planted roof
			float px = -hx * 0.2f;
			List<Vector2> pavilion = SolarKit.Soft(px, -hz * 0.22f, hx * 0.56f, hz * 0.6f, 1);
			float top = SolarKit.Floors(w, pavilion, DeckHeight, f.Storeys);
			SolarKit.Terrace(parts.Roof, BuildingOps.Inset(pavilion, 0.1f), null, top, f.Seed);

			// The boat bay beside it, under a planted vault
			float bx = hx * 0.62f;
			List<Vector3[]> vault = new List<Vector3[]>();
			float bayHalf = hx * 0.3f, bayLong = hz * 0.6f;
			float[] shape = { 1, 0.96f, 0.82f, 0.56f, 0.2f };
			for (int k = 0; k < shape.Length; k++)
			{
				vault.Add(FarmKit.Ring(V(bx, DeckHeight + 2.2f + k * 0.5f, 0), bayHalf * shape[k], bayLong, 3, 16));
			}

			FarmKit.Loft(parts.Roof, vault, SolarKit.Garden, f.Seed, 0.08f);
			foreach (int side in new[] { -1, 1 })
			{
				foreach (int end in new[] { -1, 1 })
				{
					FormKit.Cylinder(w, V(bx + side * bayHalf * 0.8f, DeckHeight, end * bayLong * 0.8f), 0.12f, 2.3f, 6, White);
				}
			}

			// A stair down from the deck, the front door and planting on the deck
			for (int k = 0; k < 5; k++)
			{
				float y = DeckHeight * (5 - k) / 5;
				Box(parts.Details, -hx * 0.5f - 0.7f, -hx * 0.5f + 0.7f, 0, y, hz * 0.72f + k * 0.28f, hz * 0.72f + (k + 1) * 0.28f, White);
			}

			SolarKit.Plants(parts.Details, BuildingOps.Inset(deck, 0.8f), pavilion, DeckHeight + 0.02f, f.Seed, 2.6f);
			return top + 1.3f;
		}
	}
}
