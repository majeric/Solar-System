using System.Collections.Generic;
using UnityEngine;
using GeometryNodes;
using static Heliopause.GeometryNodes.FormKitB;
using static Heliopause.GeometryNodes.FarmKit;

namespace Heliopause.GeometryNodes
{
	/// Dryfield's farmhouse: an Apulian masseria, a walled court with low ranges along it and a square tower at one corner, stair
	/// on the outside, all limewashed. Flat parapet roofs where it is dry; wetter ground puts low pantile roofs on the ranges, and
	/// warmth a vine arbour along the court
	[GeoNode("World/Masseria")]
	public class MasseriaNode : FarmNode
	{
		protected override float DefaultWidth => 24;
		protected override float DefaultDepth => 20;

		private const float Wall = 0.5f, CourtWall = 3.1f, RangeHeight = 3.8f, Storey = 3.1f, Overhang = 0.3f;

		protected override float Draw(FormSpec f, FarmClimate climate, FormParts parts)
		{
			float hx = f.Width / 2 - Overhang, hz = f.Depth / 2 - Overhang;
			PrismWriter w = parts.Walls;
			float rangeDepth = Mathf.Clamp(f.Depth * 0.3f, 4, 6.5f);
			float sideDepth = Mathf.Clamp(f.Width * 0.22f, 3.5f, 5.5f);
			float tower = Mathf.Clamp(Mathf.Min(f.Width, f.Depth) * 0.32f, 4.5f, 7);
			float towerTop = RangeHeight + f.Storeys * Storey;
			float gate = 1.9f;

			// The court's wall, its gate in the front
			Box(w, -hx, -gate, 0, CourtWall, hz - Wall, hz, Lime);
			Box(w, gate, hx, 0, CourtWall, hz - Wall, hz, Lime);
			Box(w, -gate, gate, 2.7f, CourtWall + 0.55f, hz - Wall, hz, Lime);
			Box(w, hx - Wall, hx, 0, CourtWall, -hz, hz - Wall, Lime);
			Box(w, -gate - 0.3f, gate + 0.3f, CourtWall + 0.55f, CourtWall + 0.7f, hz - Wall - 0.1f, hz + 0.1f, Stone);

			// The ranges along the back and one side, and the court's floor
			Box(w, -hx, hx, 0, RangeHeight, -hz, -hz + rangeDepth, Lime, BoxSides.Standing, FormKit.Sand);
			Box(w, -hx, -hx + sideDepth, 0, RangeHeight, -hz + rangeDepth, hz - Wall, Lime, BoxSides.Standing, FormKit.Sand);
			Box(w, -hx + sideDepth, hx - Wall, 0, 0.06f, -hz + rangeDepth, hz - Wall, FormKit.Paving);
			RangeRoof(parts.Roof, f, climate, hx, hz, rangeDepth, sideDepth);

			// The tower at the back corner, battered, with its own parapet
			float tx = hx - tower / 2, tz = -hz + tower / 2;
			List<Vector3[]> rings = new List<Vector3[]>
			{
				Ring(V(tx, 0, tz), tower * 0.74f, tower * 0.74f, 1, 4), Ring(V(tx, 2.4f, tz), tower * 0.7f, tower * 0.7f, 1, 4), Ring(V(tx, towerTop, tz), tower * 0.66f, tower * 0.66f, 1, 4),
			};
			Loft(w, rings, Lime, f.Seed, 0.02f, false);
			float side = tower * 0.47f;
			Box(parts.Roof, tx - side - 0.1f, tx + side + 0.1f, towerTop, towerTop + 0.95f, tz - side - 0.1f, tz + side + 0.1f, Lime, BoxSides.Walls);
			Box(parts.Roof, tx - side, tx + side, towerTop - 0.2f, towerTop + 0.1f, tz - side, tz + side, FormKit.Sand, BoxSides.Standing);
			for (int k = 0; k < 4; k++)
			{
				float x = Mathf.Lerp(tx - side, tx + side, (k + 0.5f) / 4);
				Box(parts.Roof, x - 0.2f, x + 0.2f, towerTop + 0.95f, towerTop + 1.3f, tz + side, tz + side + 0.1f, Lime, BoxSides.Standing);
			}

			PanelOn(parts.Roof, V(tx - side + 0.3f, towerTop + 0.2f, tz - side + 0.5f), V(tx + side - 0.3f, towerTop + 0.2f, tz - side + 0.5f), V(tx + side - 0.3f, towerTop + 0.85f, tz + side - 0.9f), V(tx - side + 0.3f, towerTop + 0.85f, tz + side - 0.9f), Panel);

			// The stair up the outside of the tower from the court
			PrismWriter d = parts.Details;
			float stairZ = tz + side + 0.75f;
			int steps = HumanScale.Steps(RangeHeight + 0.2f);
			float rise = (RangeHeight + 0.2f) / steps;
			for (int k = 0; k < steps; k++)
			{
				float x = tx + side - 0.3f - k * HumanScale.Tread;
				Box(d, x - HumanScale.Tread, x, 0, (k + 1) * rise, tz + side + 0.2f, stairZ + 0.5f, Lime);
			}

			// Openings: a loggia of arches on the back range, deep small windows on the tower, the gate's dark arch
			float front = -hz + rangeDepth;
			float inner = hx - tower - 1;
			int arches = Mathf.Max(2, Mathf.RoundToInt((inner + hx - sideDepth) / 3.6f));
			for (int k = 0; k < arches; k++)
			{
				float x = Mathf.Lerp(-hx + sideDepth + 1.8f, inner, (k + 0.5f) / arches);
				ArchZ(d, x, 0.06f, 2, 2.9f, front + 0.01f, 1, FormKit.Opening);
			}

			ArchZ(d, 0, 0, 2 * gate - 0.3f, 2.7f, hz + 0.01f, 1, FormKit.Opening);
			foreach (float x in new[] { -hx * 0.55f, hx * 0.55f })
			{
				WindowZ(d, x, 2, hz, 1, 0.6f, 0.7f, Stone, Glass);
			}

			for (int k = 1; k <= f.Storeys; k++)
			{
				float y = RangeHeight + (k - 0.5f) * Storey;
				WindowZ(d, tx, y, tz + side + 0.02f, 1, 0.8f, 1.1f, Stone, Glass);
				WindowX(d, tz, y, tx - side - 0.02f, -1, 0.8f, 1.1f, Stone, Glass);
			}

			// An olive in the court, and shade along it where the place is warm
			Vector3 olive = V(hx * 0.25f, 0.06f, hz * 0.2f);
			FormKit.Cylinder(d, olive, 0.22f, 2, 6, DarkWood, 0.14f, false);
			FormKit.Blob(d, olive + Vector3.up * 2.8f, V(1.9f, 1.3f, 1.9f), FormKit.Olive, f.Seed);
			Arbour(d, -hx + sideDepth + 0.3f, inner, front, 2.7f, 3, climate.Shade, f.Seed);
			return towerTop + 1.3f;
		}

		/// Flat with a parapet where it is dry, a low pantile roof on each range where it isn't
		private static void RangeRoof(PrismWriter r, FormSpec f, FarmClimate climate, float hx, float hz, float rangeDepth, float sideDepth)
		{
			if (climate.Wetness < 0.6f)
			{
				Box(r, -hx, hx, RangeHeight, RangeHeight + 0.5f, -hz, -hz + 0.25f, Lime, BoxSides.Standing);
				Box(r, -hx, hx, RangeHeight, RangeHeight + 0.5f, -hz + rangeDepth - 0.25f, -hz + rangeDepth, Lime, BoxSides.Standing);
				Box(r, -hx, -hx + 0.25f, RangeHeight, RangeHeight + 0.5f, -hz, hz - Wall, Lime, BoxSides.Standing);
				Box(r, -hx + sideDepth - 0.25f, -hx + sideDepth, RangeHeight, RangeHeight + 0.5f, -hz + rangeDepth, hz - Wall, Lime, BoxSides.Standing);
				Box(r, -hx + 0.5f, -hx + sideDepth - 0.5f, RangeHeight, RangeHeight + 0.3f, -hz + rangeDepth + 0.5f, hz - Wall - 0.5f, FormKit.Olive, BoxSides.Standing);
				return;
			}

			float rise = rangeDepth / 2 * climate.Pitch(0.42f);
			RoofX(r, 0, -hz + rangeDepth / 2, hx + 0.3f, rangeDepth / 2 + 0.3f, RangeHeight, RangeHeight + rise, hx + 0.3f, Pantile, Lime);
			float zs = (rangeDepth + Wall * 2 - 0) / 2;
			RoofZ(r, -hx + sideDepth / 2, zs, sideDepth / 2 + 0.3f, hz - zs, RangeHeight, RangeHeight + sideDepth / 2 * climate.Pitch(0.42f), Pantile, Lime);
		}
	}

	/// Dryfield's stores: trulli, corbelled drystone cones on round limewashed drums, joined in a row and tipped with a white
	/// pinnacle. The cones steepen with wetness, and warmth brings a vine over the door
	[GeoNode("World/Trullo Store")]
	public class TrulloStoreNode : FarmNode
	{
		protected override float DefaultWidth => 16;
		protected override float DefaultDepth => 6.5f;
		protected override int DefaultStoreys => 1;

		private const float Drum = 2.5f;

		protected override float Draw(FormSpec f, FarmClimate climate, FormParts parts)
		{
			float room = ArbourRoom(1.8f, climate.Shade);
			float depth = f.Depth - room, cz = -room / 2;
			int cones = Mathf.Clamp(Mathf.RoundToInt(f.Width / (depth * 0.9f)), 1, 4);
			float pitch = climate.Pitch(1.15f);
			float top = 0;
			for (int k = 0; k < cones; k++)
			{
				float share = cones == 1 ? 0 : Mathf.Lerp(-1, 1, k / (float)(cones - 1));
				float big = k == (cones - 1) / 2 ? 1 : 0.84f + 0.1f * f.Rnd(k);
				float radius = Mathf.Min(f.Width / cones / 2, depth / 2) * big;
				float x = share * (f.Width / 2 - radius);
				FormKit.Cylinder(parts.Walls, V(x, 0, cz), radius, Drum, 12, Lime, radius * 0.96f, false);
				if (k + 1 < cones)
				{
					float next = cones == 1 ? 0 : Mathf.Lerp(-1, 1, (k + 1) / (float)(cones - 1)) * (f.Width / 2 - radius);
					Box(parts.Walls, x, next, 0, Drum * 0.7f, cz - radius * 0.5f, cz + radius * 0.5f, Lime);
				}

				float height = radius * pitch;
				Cone(parts.Roof, V(x, Drum, cz), radius * 0.98f, height, 7, new Color(0.56f, 0.55f, 0.52f), White, f.Seed + k);
				top = Mathf.Max(top, Drum + height + 0.7f);
				DoorZ(parts.Details, x, cz + radius * 0.98f, 0.9f, 1.8f, DarkWood);
				FrontStoop(parts.Details, f, x, 0.9f);
								Arbour(parts.Details, x - 1, x + 1, cz + radius * 0.96f, 2.1f, 1.8f, climate.Shade, f.Seed + k);
			}

			return top;
		}
	}

	/// Dryfield's byre: earth barrel vaults side by side (Nubian and North African building, no timber to span with), rendered in
	/// sand with planted spandrels between them, open at the front. Wetter ground raises the vaults' crowns
	[GeoNode("World/Vault Byre")]
	public class VaultByreNode : FarmNode
	{
		protected override float DefaultWidth => 15;
		protected override float DefaultDepth => 12;
		protected override int DefaultStoreys => 1;

		protected override float Draw(FormSpec f, FarmClimate climate, FormParts parts)
		{
			int vaults = Mathf.Clamp(Mathf.RoundToInt(f.Width / 5), 2, 5);
			float half = f.Width / vaults / 2;
			float room = ArbourRoom(2.4f, climate.Shade);
			float back = -f.Depth / 2, front = f.Depth / 2 - room - 0.05f;
			float rise = half * climate.Pitch(0.95f);
			const float Spring = 1.6f;
			for (int v = 0; v < vaults; v++)
			{
				float x = -f.Width / 2 + half * (2 * v + 1);
				Box(parts.Walls, x + half - 0.25f, x + half + 0.25f, 0, Spring, back, front, FormKit.Sand, v == vaults - 1 ? BoxSides.None : BoxSides.Standing);
				Vault(parts.Roof, x, half, back, front, Spring, rise, f.Seed + v);
				Mouth(parts.Details, x, half, front, Spring, rise);
			}

			// The two ends and the back are sheets closed on their own; joined at their corners they would be capped as one bent hole
			foreach (int end in new[] { -1, 1 })
			{
				FormMesh.Begin(parts.Walls);
				QuadX(parts.Walls, back, front, 0, Spring, end * f.Width / 2, end, FormKit.Sand);
				FormMesh.End(parts.Walls);
			}

			FormMesh.Begin(parts.Walls);
			QuadZ(parts.Walls, -f.Width / 2, f.Width / 2, 0, Spring, back, -1, FormKit.Sand);
			FormMesh.End(parts.Walls);
			Arbour(parts.Details, -f.Width / 2 + 0.3f, f.Width / 2 - 0.3f, front, 2.3f, 2.4f, climate.Shade, f.Seed);
			return Spring + rise;
		}

		private static void Vault(PrismWriter w, float x, float half, float back, float front, float spring, float rise, int seed)
		{
			const int n = 8;
			for (int k = 0; k < n; k++)
			{
				float a0 = Mathf.PI * k / n, a1 = Mathf.PI * (k + 1) / n;
				Vector3 p = V(x + Mathf.Cos(a0) * half, spring + Mathf.Sin(a0) * rise, 0), q = V(x + Mathf.Cos(a1) * half, spring + Mathf.Sin(a1) * rise, 0);
				Vector3 normal = new Vector3((p.x + q.x) / 2 - x, ((p.y + q.y) / 2 - spring) * half / rise, 0);
				Color shade = Tone(FormKit.Sand, 0.96f + 0.08f * Hash(seed, k));
				FormMesh.Poly(w, new[] { p + Vector3.forward * front, p + Vector3.forward * back, q + Vector3.forward * back, q + Vector3.forward * front }, normal, shade);
			}

			foreach (float end in new[] { back, front })
			{
				List<Vector3> face = new List<Vector3>();
				for (int k = 0; k <= n; k++)
				{
					float a = Mathf.PI * k / n;
					face.Add(V(x + Mathf.Cos(a) * half, spring + Mathf.Sin(a) * rise, end));
				}

				FormMesh.Poly(w, face, new Vector3(0, 0, end), Lime);
			}
		}

		/// The arched mouth, dark behind a white reveal
		private static void Mouth(PrismWriter d, float x, float half, float front, float spring, float rise)
		{
			ArchZ(d, x, 0, half * 1.7f, spring + rise * 0.82f, front + 0.02f, 1, White);
			ArchZ(d, x, 0, half * 1.4f, spring + rise * 0.72f, front + 0.04f, 1, FormKit.Opening);
		}
	}
}
