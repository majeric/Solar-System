using System.Collections.Generic;
using UnityEngine;
using GeometryNodes;
using static Heliopause.GeometryNodes.FormKitB;
using static Heliopause.GeometryNodes.FarmKit;

namespace Heliopause.GeometryNodes
{
	/// Saltmere's farmhouse: a Dutch stolp, the farm under one great roof over a square of low walls, the hay once stacked in the
	/// middle and everything else round it, with a white house front standing before it. In the house style (the solarpunk revision,
	/// docs/solarpunk-building-review.md; Majeric, 2026-11-21: "no pitched roofs at all") the reed pyramid is a planted dome on a
	/// rounded square with solar and a glass lantern on its crown, and the house front two white storeys under a planted roof, standing
	/// clear of the dome so its door and windows are never under it. Wetter ground raises the dome
	[GeoNode("World/Stolp Farmhouse")]
	public class StolpFarmhouseNode : FarmNode
	{
		protected override float DefaultWidth => 20;
		protected override float DefaultDepth => 20;
		protected override int DefaultStoreys => 1;

		private const float Eave = 3.2f, Crown = 0.32f, Square = 4;

		protected override float Draw(FormSpec f, FarmClimate climate, FormParts parts)
		{
			float over = climate.Eaves(0.6f);
			float hx = f.Width / 2 - over, hz = f.Depth / 2 - Mathf.Max(over, 0.95f);
			float low = Eave - 0.3f;
			// The house stands before the square; the dome covers the square and reaches out over the house's back. The square's walls
			// follow the dome's rounded plan, the dome's eave the same depth out all round
			float house = Mathf.Clamp(f.Depth * 0.22f, 3.5f, 5);
			float zq = hz - house;
			float dz = (zq + over + f.Depth / 2) / 2, cz = zq + over - dz;
			float ax = f.Width / 2 - over, az = dz - over;
			Walls(parts.Walls, cz, ax + 0.1f, az + 0.1f, 0.5f, Stone);
			Walls(parts.Walls, cz, ax, az, low, White);
			// (the house's back stands a hair in front of the dome's eave, which is the dome's front edge; it ran a metre and more back under
			// the dome, its walls and roof passing through the dome's shell. The dome curves up and away behind it)
			float bx = hx * 0.62f, top = Eave + 2.4f, houseBack = zq + over + 0.05f;
			Box(parts.Walls, -bx, bx, 0, top, houseBack, hz, White, BoxSides.Walls);
			PlantedRoof(parts.Roof, -bx - 0.3f, bx + 0.3f, houseBack - 0.15f, hz + 0.5f, top + 0.3f, 0.3f, 0.5f);
			int shrubs = Mathf.Max(3, Mathf.FloorToInt(bx * 2 / 1.8f));
			for (int k = 0; k < shrubs; k++)
			{
				Shrub(parts.Roof, V(Mathf.Lerp(-bx + 0.3f, bx - 0.3f, k / (float)(shrubs - 1)), top + 0.3f, hz + 0.1f), 0.3f, 0.55f, Hedge, k + 2);
			}

			float rise = Mathf.Min(f.Width / 2, dz) * climate.Pitch(0.6f);
			FarmShells.Dome(parts.Roof, V(0, low, cz), f.Width / 2, dz, Square, 24, rise, Crown, 6, Turf, LightWood, f.Seed);
			float crownY = low + rise;
			float cx = f.Width / 2 * Crown * 0.62f, cd = dz * Crown;
			SolarOnLegs(parts.Roof, -cx, cx, cz + cd * 0.6f, cz, crownY);
			FormKit.Cylinder(parts.Roof, V(0, crownY, cz - cd * 0.55f), 0.55f, 0.7f, 8, Glass);
			FormKit.Cylinder(parts.Roof, V(0, crownY + 0.7f, cz - cd * 0.55f), 0.7f, 0.12f, 8, White);

			// The house front: a door and two storeys of windows, windows on both its sides in front of the dome, planters either side
			PrismWriter d = parts.Details;
			DoorZ(d, 0, hz, 1.2f, 2.4f, new Color(0.22f, 0.36f, 0.30f));
			FrontStoop(d, f, 0, 1.2f);
			int bays = Mathf.Max(2, Mathf.RoundToInt(bx * 2 / 2.4f));
			for (int k = 0; k < bays; k++)
			{
				float x = Mathf.Lerp(-bx, bx, (k + 0.5f) / bays);
				if (Mathf.Abs(x) > 1.4f)
				{
					WindowZ(d, x, 1.6f, hz, 1, 1.1f, 1.5f, LightWood, Glass);
				}

				WindowZ(d, x, Eave + 1.2f, hz, 1, 0.9f, 1.3f, LightWood, Glass);
			}

			float zc = (houseBack + hz) / 2;
			foreach (int side in new[] { -1, 1 })
			{
				WindowX(d, zc, 1.6f, side * bx, side, 1, 1.3f, LightWood, Glass);
				WindowX(d, zc, Eave + 1.2f, side * bx, side, 1, 1.2f, LightWood, Glass);
				Planter(d, side * (0.9f + (bx - 1.1f) / 2), 0, hz + 0.02f, bx - 1.3f, 0.5f, Wood, Green);
				// Shrubs beside the house under the dome's eave, and at the back
				Shrub(d, V(side * (bx + 0.6f), 0, zq + 0.2f), 0.35f, 0.7f, Green, side + 6);
				Shrub(d, V(side * (bx + 1.6f), 0, zq + 0.1f), 0.3f, 0.6f, Green, side + 8);
				float bz = Mathf.Max(cz - az * Bulge(0.6f) - 0.45f, -f.Depth / 2 + 0.4f);
				Shrub(d, V(side * ax * 0.6f, 0, bz), 0.35f, 0.7f, Green, side + 4);
			}

			// The great barn doors in one side of the square with a window either side of them, windows down the other side and across
			// the back: kept where the rounded walls run nearly straight, each set at the wall's outermost point across its width
			QuadX(d, cz - az * 0.28f - 0.1f, cz + az * 0.28f + 0.1f, 0, 2.7f, ax + 0.02f, 1, White);
			QuadX(d, cz - az * 0.28f, cz + az * 0.28f, 0, 2.6f, ax + 0.04f, 1, Wood);
			QuadX(d, cz - 0.03f, cz + 0.03f, 0, 2.6f, ax + 0.06f, 1, DarkWood);
			foreach (float u in new[] { -0.45f, 0.45f })
			{
				WindowX(d, cz + u * az, 1.7f, ax * Bulge(Mathf.Abs(u) - 0.6f / az), 1, 1, 1.1f, LightWood, Glass);
			}

			foreach (float u in new[] { -0.4f, 0, 0.4f })
			{
				WindowX(d, cz + u * az, 1.7f, -ax * Bulge(Mathf.Abs(u) - 0.6f / az), -1, 1, 1.1f, LightWood, Glass);
				WindowZ(d, u * ax, 1.7f, cz - az * Bulge(Mathf.Abs(u) - 0.6f / ax), -1, 1, 1.1f, LightWood, Glass);
			}

			return Mathf.Max(crownY + 1.0f, top + 0.9f);
		}

		/// How far out the rounded walls stand, as a share of their half size, at a share u of the way along the other half size: the
		/// plan is FarmKit.Ring's rounded square of this squareness
		private static float Bulge(float u)
		{
			float t = Mathf.Clamp01(Mathf.Abs(u));
			return Mathf.Pow(1 - Mathf.Pow(t, 4), 0.25f);
		}

		/// The square's walls as one closed solid on the dome's rounded plan, half sizes hx and hz about z = cz, standing height high
		private static void Walls(PrismWriter w, float cz, float hx, float hz, float height, Color c)
		{
			FormMesh.Begin(w);
			Loft(w, new[] { Ring(V(0, 0, cz), hx, hz, Square, 24), Ring(V(0, height, cz), hx, hz, Square, 24) }, c, 0, 0);
			FormMesh.Poly(w, Ring(V(0, 0, cz), hx, hz, Square, 24), Vector3.down, c);
			FormMesh.End(w);
		}
	}

	/// Saltmere's working building: a Dutch hooiberg, four tall poles and a roof that slides up and down them on pegs to sit on the
	/// hay, with a shed below. In the house style (the solarpunk revision, docs/solarpunk-building-review.md; Majeric, 2026-11-21: "no
	/// pitched roofs at all") the reed pyramid is a planted dome on a timber frame between the poles, solar on its flat crown, and the
	/// shed white with windows round it. Seed sets where the roof has been pegged; wetter ground raises the dome
	[GeoNode("World/Hay Barrack")]
	public class HayBarrackNode : FarmNode
	{
		protected override float DefaultWidth => 8;
		protected override float DefaultDepth => 8;

		private const float Crown = 0.4f;

		protected override float Draw(FormSpec f, FarmClimate climate, FormParts parts)
		{
			float over = climate.Eaves(0.45f);
			float hx = f.Width / 2 - over, hz = f.Depth / 2 - over;
			float poles = 5 + f.Storeys * 1.7f;
			float shed = HumanScale.Headroom + 0.3f;
			float peg = Mathf.Lerp(shed + 2.2f, poles - 1.2f, f.Rnd(3));
			foreach ((float x, float z) in new[] { (-hx, -hz), (hx, -hz), (hx, hz), (-hx, hz) })
			{
				Post(parts.Walls, x, z, 0, poles, 0.28f, Wood);
				for (float y = shed + 0.6f; y < poles; y += 0.7f)
				{
					Box(parts.Details, x - 0.34f, x + 0.34f, y, y + 0.05f, z - 0.03f, z + 0.03f, LightWood, BoxSides.Standing);
				}
			}

			// The white shed on a stone plinth, and the hay above it up to the roof
			Box(parts.Walls, -hx, hx, 0, shed, -hz, hz, White, BoxSides.Standing);
			Box(parts.Walls, -hx - 0.05f, hx + 0.05f, 0, 0.3f, -hz - 0.05f, hz + 0.05f, Stone, BoxSides.Walls | BoxSides.Top);
			List<Vector3[]> hay = new List<Vector3[]>
			{
				Ring(V(0, shed, 0), hx - 0.15f, hz - 0.15f, 3, 12), Ring(V(0, peg - 0.2f, 0), hx - 0.1f, hz - 0.1f, 3, 12), Ring(V(0, peg + 0.45f, 0), (hx - 0.1f) * 0.6f, (hz - 0.1f) * 0.6f, 2, 12),
			};
			Loft(parts.Details, hay, Hay, f.Seed, 0.05f);

			// The frame pegged to the poles, the planted dome sitting on it, solar on its crown
			Box(parts.Roof, -hx - 0.14f, hx + 0.14f, peg - 0.24f, peg, hz - 0.1f, hz + 0.1f, Wood, BoxSides.All);
			Box(parts.Roof, -hx - 0.14f, hx + 0.14f, peg - 0.24f, peg, -hz - 0.1f, -hz + 0.1f, Wood, BoxSides.All);
			Box(parts.Roof, hx - 0.1f, hx + 0.1f, peg - 0.24f, peg, -hz + 0.1f, hz - 0.1f, Wood, BoxSides.All);
			Box(parts.Roof, -hx - 0.1f, -hx + 0.1f, peg - 0.24f, peg, -hz + 0.1f, hz - 0.1f, Wood, BoxSides.All);
			float rise = Mathf.Min(f.Width, f.Depth) / 2 * climate.Pitch(0.6f);
			FarmShells.Dome(parts.Roof, V(0, peg, 0), f.Width / 2, f.Depth / 2, 3, 16, rise, Crown, 5, Turf, LightWood, f.Seed);
			float cx = f.Width / 2 * Crown * 0.62f, cz = f.Depth / 2 * Crown * 0.5f;
			SolarOnLegs(parts.Roof, -cx, cx, cz, -cz, peg + rise);

			// The door and a planter on the front, windows in both sides and the back
			PrismWriter d = parts.Details;
			DoorZ(d, 0, hz, 1.6f, 1.9f, Wood);
			FrontStoop(d, f, 0, 1.6f);
			float length = hx - 1.6f, depth = Mathf.Min(0.4f, over - 0.1f);
			if (length > 0.6f && depth > 0.2f)
			{
				Planter(d, 1.1f + length / 2, 0, hz + 0.07f, length, depth, Wood, Green);
			}

			foreach (int side in new[] { -1, 1 })
			{
				WindowX(d, 0, shed * 0.55f, side * hx, side, 1, 0.8f, LightWood, Glass);
			}

			WindowZ(d, 0, shed * 0.55f, -hz, -1, 1.2f, 0.8f, LightWood, Glass);
			return Mathf.Max(poles, peg + rise + 1.0f);
		}
	}

	/// Thwaite's farmhouse: a Sasak bale tani, a low room on stepped earth terraces under an enormous roof that shelters a deck all
	/// round. In the house style (the solarpunk revision, docs/solarpunk-building-review.md; Majeric, 2026-11-21: "no pitched roofs at
	/// all") the hipped thatch is a planted shell vault on light timber posts, white at its edges, solar on its front, and the room
	/// white, filling the vault under it, with windows on every side. Warmth and wet deepen the porches, wet raises the shell
	[GeoNode("World/Bale Tani")]
	public class BaleTaniNode : FarmNode
	{
		protected override float DefaultWidth => 13;
		protected override float DefaultDepth => 11;
		protected override int DefaultStoreys => 1;

		private const float Step = 0.36f, Shell = 0.3f;
		private const int Segments = 8;

		protected override float Draw(FormSpec f, FarmClimate climate, FormParts parts)
		{
			float hx = f.Width / 2, hz = f.Depth / 2;
			float over = Mathf.Clamp(climate.Eaves(1.5f), 1.2f, 2.6f);
			Box(parts.Walls, -hx + 0.1f, hx - 0.1f, 0, Step, -hz + 0.1f, hz - 0.45f, Earth);
			Box(parts.Walls, -hx + 0.9f, hx - 0.9f, Step, 2 * Step, -hz + 0.9f, hz - 0.9f, Tone(Earth, 1.1f));
			float wx = hx - over - 0.7f, wz = hz - over - 0.7f;
			float floor = 2 * Step;
			float spring = floor + HumanScale.Headroom;
			float half = hz - 0.6f, rise = hz * climate.Pitch(0.55f);
			FarmShells.ShellVaultX(parts.Roof, -hx + 0.15f, hx - 0.15f, 0, half, spring, rise, Shell, Segments, Green, White, LightWood);
			Room(parts.Walls, wx, wz, floor, spring, half - Shell - 0.05f, rise - Shell - 0.05f);

			// Solar on the shell's front, laid on one of its facets
			Vector3 Arch(int k, float x) => V(x, spring + Mathf.Sin(Mathf.PI * k / Segments) * rise, Mathf.Cos(Mathf.PI * k / Segments) * half);
			float px = hx * 0.5f;
			FarmShells.SolarPlate(parts.Roof, Vector3.Lerp(Arch(2, -px), Arch(3, -px), 0.1f), Vector3.Lerp(Arch(2, px), Arch(3, px), 0.1f), Vector3.Lerp(Arch(2, px), Arch(3, px), 0.9f), Vector3.Lerp(Arch(2, -px), Arch(3, -px), 0.9f));

			// Posts under the shell's feet on the lower terrace, front and back
			PrismWriter d = parts.Details;
			foreach (int side in new[] { -1, 1 })
			{
				for (int k = 0; k < 4; k++)
				{
					Post(d, Mathf.Lerp(-hx + 1, hx - 1, k / 3f), side * (half - Shell / 2), Step, spring, 0.2f, LightWood);
				}
			}

			// The door and windows on the front with planters on the deck, windows across the back and in both ends
			DoorZ(d, 0, wz, 0.9f, 1.6f, Wood, floor);
			foreach (float x in new[] { -wx * 0.55f, wx * 0.55f })
			{
				WindowZ(d, x, floor + 1.45f, wz, 1, 1.1f, 1.1f, LightWood, Glass);
				Planter(d, x, floor, wz + 0.1f, 1.4f, 0.4f, Wood, Green);
			}

			foreach (float x in new[] { -wx * 0.55f, 0, wx * 0.55f })
			{
				WindowZ(d, x, floor + 1.45f, -wz, -1, 1.1f, 1.1f, LightWood, Glass);
			}

			float peak = rise - Shell - 0.05f;
			foreach (int side in new[] { -1, 1 })
			{
				WindowX(d, 0, floor + 1.45f, side * wx, side, 1.2f, 1.1f, LightWood, Glass);
				if (peak > 1.6f)
				{
					WindowX(d, 0, spring + peak * 0.45f, side * wx, side, 0.9f, 0.7f, LightWood, Glass);
				}
			}

			// Steps up the terraces to the door at a comfortable rise, inside the block
			int steps = HumanScale.Steps(floor);
			for (int k = 0; k < steps; k++)
			{
				float z1 = hz - k * (0.9f / steps);
				Box(d, -0.9f, 0.9f, -StoopDepth, floor * (k + 1) / steps, z1 - 0.9f / steps, z1, Tone(Earth, 1.1f));
			}
			FrontStoop(d, f, 0, 1.2f);
			foreach (int side in new[] { -1, 1 })
			{
				Shrub(d, V(side * (hx - 0.5f), Step, hz - 1.2f), 0.5f, 0.9f, Green, side + 3);
				Shrub(d, V(side * (hx - 0.5f), Step, -hz + 1.2f), 0.5f, 0.9f, Green, side + 5);
			}

			return spring + rise;
		}

		/// The room as one white solid filling the vault: straight front and back walls, its top following the shell's inner curve a
		/// little below it, so the vault's open ends show white walls under it rather than a dark void
		private static void Room(PrismWriter w, float wx, float wz, float floor, float spring, float half, float rise)
		{
			const int Steps = 8;
			List<Vector2> section = new List<Vector2> { new Vector2(-wz, floor), new Vector2(wz, floor) };
			for (int i = 0; i <= Steps; i++)
			{
				float z = Mathf.Lerp(wz, -wz, i / (float)Steps);
				section.Add(new Vector2(z, spring + rise * Mathf.Sqrt(Mathf.Max(0, 1 - z * z / (half * half)))));
			}

			List<Vector3> left = new List<Vector3>(), right = new List<Vector3>();
			foreach (Vector2 p in section)
			{
				left.Add(V(-wx, p.y, p.x));
				right.Add(V(wx, p.y, p.x));
			}

			FormMesh.Begin(w);
			FormMesh.Poly(w, right, Vector3.right, White);
			FormMesh.Poly(w, left, Vector3.left, White);
			for (int i = 0; i < section.Count; i++)
			{
				Vector2 a = section[i], b = section[(i + 1) % section.Count];
				Vector3 facing = new Vector3(0, -(b.x - a.x), b.y - a.y);
				FormMesh.Poly(w, new[] { V(-wx, a.y, a.x), V(wx, a.y, a.x), V(wx, b.y, b.x), V(-wx, b.y, b.x) }, facing, White);
			}

			FormMesh.End(w);
		}
	}

	/// Thwaite's granary: a Lombok lumbung, a horseshoe-bonnet thatch on four posts with discs at their heads against rats, one
	/// high hatch and a sitting platform in the shade underneath. Wetter ground lifts the bonnet taller
	[GeoNode("World/Lumbung")]
	public class LumbungNode : FarmNode
	{
		protected override float DefaultWidth => 7;
		protected override float DefaultDepth => 6;
		protected override int DefaultStoreys => 1;

		protected override float Draw(FormSpec f, FarmClimate climate, FormParts parts)
		{
			// The bonnet stops short of the block's front, so the ladder stands inside it
			float hx = f.Width / 2, hz = f.Depth / 2 * 0.72f;
			float px = hx * 0.5f, pz = hz * 0.5f;
			const float Legs = 2.3f;
			foreach ((float x, float z) in new[] { (-px, -pz), (px, -pz), (px, pz), (-px, pz) })
			{
				FormKit.Cylinder(parts.Walls, V(x, 0, z), 0.17f, Legs, 8, LightWood);
				FormKit.Cylinder(parts.Walls, V(x, Legs, z), 0.46f, 0.07f, 10, DarkWood);
			}

			// The platform, and the joists out to the brim
			Box(parts.Walls, -px - 0.6f, px + 0.6f, 0.55f, 0.68f, -pz - 0.3f, pz + 0.3f, LightWood, BoxSides.All);
			Box(parts.Walls, -hx, hx, Legs + 0.07f, Legs + 0.27f, -0.12f - pz, -pz + 0.12f, DarkWood, BoxSides.All);
			Box(parts.Walls, -hx, hx, Legs + 0.07f, Legs + 0.27f, pz - 0.12f, pz + 0.12f, DarkWood, BoxSides.All);

			// The bonnet: Lombok's horseshoe, a quarter lower than the thatch was, as a white shell with a planted turf crown sitting on it
			// (Majeric on the turf bonnet, 2026-11-22: "What is this?", a giant bush on stilts; the solarpunk revision). The crown's rings stand
			// a little outside the shell's at each height, so the two never share a face
			float rise = (f.Width * 0.72f) * climate.Pitch(0.95f) * 0.75f;
			float brim = Legs + 0.3f;
			RingRoof(parts.Roof, V(0, brim, 0), hx, hz, 1.5f, 16, new[]
			{
				(0f, 1f), (0.42f, 0.6f), (rise * 0.3f, 0.82f), (rise * 0.55f, 0.84f), (rise * 0.78f, 0.66f), (rise * 0.92f, 0.38f), (rise, 0.1f),
			}, White, f.Seed, hx * 0.3f);
			RingRoof(parts.Roof, V(0, brim + rise * 0.66f, 0), hx, hz, 1.5f, 16, new[]
			{
				(0f, 0.8f), (rise * 0.14f, 0.68f), (rise * 0.27f, 0.4f), (rise * 0.37f, 0.12f),
			}, Turf, f.Seed + 1, hx * 0.3f);
			// (the solarpunk revision, docs/solarpunk-building-review.md: the bonnet planted turf where it was thatch, light timber posts, a
			// planter on the platform in its shade)
			Box(parts.Details, -0.5f, 0.5f, brim + rise * 0.5f, brim + rise * 0.5f + 0.9f, hz * 0.8f, hz * 0.84f, Wood);
			Planter(parts.Details, 0, 0.68f, -pz - 0.2f, Mathf.Min(1.6f, px * 2 - 0.4f), 0.35f, Wood, Green);
			Ladder(parts.Details, 0, hz * 0.84f, brim + rise * 0.5f, f.Depth / 2 - hz * 0.84f - 0.05f, new Color(0.62f, 0.56f, 0.36f));
			return brim + rise * 1.05f;
		}
	}

	/// Appleforth's farmhouse: a gassho farmhouse from the Japanese snow country, its steep roof of praying hands holding storeys over a
	/// low ground floor. In the house style (the solarpunk revision, docs/solarpunk-building-review.md; Majeric, 2026-11-21: "no pitched
	/// roofs at all") the thatch A-frame is a steep planted vault that keeps its height, its two ends glass with white bands at the
	/// storeys and white mullions, solar on one flank, the ground floor white with windows on every side and planting along its foot.
	/// Wet and cold steepen the vault, and timber shade the front when warm
	[GeoNode("World/Gassho Farmhouse")]
	public class GasshoFarmhouseNode : FarmNode
	{
		protected override float DefaultWidth => 12;
		protected override float DefaultDepth => 18;
		protected override int DefaultStoreys => 3;

		private const float Spring = HumanScale.Headroom + 0.5f;
		private const int Segments = 10;

		protected override float Draw(FormSpec f, FarmClimate climate, FormParts parts)
		{
			float hx = f.Width / 2, hz = f.Depth / 2;
			float over = climate.Eaves(0.7f);
			float wx = hx - 0.6f, wz = hz - over;
			float rise = hx * climate.Pitch(1.65f);
			float vz = Mathf.Min(hz, wz + 0.3f);
			Box(parts.Walls, -wx, wx, 0, Spring, -wz, wz, White, BoxSides.Walls);
			Box(parts.Walls, -wx - 0.1f, wx + 0.1f, 0, 0.4f, -wz - 0.1f, wz + 0.1f, Stone, BoxSides.Walls | BoxSides.Top);
			PlantedVaultZ(parts.Roof, 0, hx, -vz, vz, Spring, rise, Segments);

			// Solar along one flank, laid on the facet of the vault whose slope suits it
			Vector3 Arch(int k, float z) => V(Mathf.Cos(Mathf.PI * k / Segments) * hx, Spring + Mathf.Sin(Mathf.PI * k / Segments) * rise, z);
			float pz = vz * 0.55f;
			FarmShells.SolarPlate(parts.Roof, Vector3.Lerp(Arch(3, -pz), Arch(4, -pz), 0.1f), Vector3.Lerp(Arch(3, pz), Arch(4, pz), 0.1f), Vector3.Lerp(Arch(3, pz), Arch(4, pz), 0.9f), Vector3.Lerp(Arch(3, -pz), Arch(4, -pz), 0.9f));

			PrismWriter d = parts.Details;
			foreach (int end in new[] { -1, 1 })
			{
				EndGlazing(d, f, hx, rise, end * vz, end);
			}

			// The front: the door and its steps, windows either side, a planter under them and the arbour where it is warm
			DoorZ(d, -wx * 0.4f, wz, 1.5f, 1.9f, Wood);
			FrontStoop(d, f, -wx * 0.4f, 1.5f);
			foreach (float x in new[] { -wx * 0.85f, wx * 0.25f, wx * 0.7f })
			{
				WindowZ(d, x, 1.5f, wz, 1, 0.9f, 1.1f, LightWood, Glass);
			}

			float depth = Mathf.Min(0.4f, over - 0.15f);
			if (depth > 0.2f)
			{
				Planter(d, wx * 0.48f, 0, wz + 0.12f, 3, depth, Wood, Green);
			}

			Arbour(d, -wx, wx, wz, 2, Mathf.Max(0.4f, over - 0.25f), climate.Shade, f.Seed);

			// Windows down both sides with shrubs between them under the vault's eaves, and across the back
			int bays = Mathf.Max(2, Mathf.RoundToInt(wz * 2 / 3));
			foreach (int side in new[] { -1, 1 })
			{
				for (int k = 0; k < bays; k++)
				{
					WindowX(d, Mathf.Lerp(-wz, wz, (k + 0.5f) / bays), 1.5f, side * wx, side, 0.9f, 1.1f, LightWood, Glass);
				}

				for (int k = 0; k <= bays; k++)
				{
					Shrub(d, V(side * (wx + 0.34f), 0, Mathf.Lerp(-wz + 0.4f, wz - 0.4f, k / (float)bays)), 0.24f, 0.6f, Green, k + 3 * (side + 2));
				}
			}

			foreach (float x in new[] { -wx * 0.55f, 0, wx * 0.55f })
			{
				WindowZ(d, x, 1.5f, -wz, -1, 0.9f, 1.1f, LightWood, Glass);
			}

			return Spring + rise + 0.1f;
		}

		/// The glass end of the vault: a white band across it at each storey above the ground floor and white mullions up it, kept
		/// inside the curve, as the gassho's gable had a row of paper windows to a storey
		private static void EndGlazing(PrismWriter d, FormSpec f, float half, float rise, float z, int end)
		{
			int rows = Mathf.Clamp(f.Storeys, 1, 4);
			for (int k = 1; k < rows; k++)
			{
				float y = Spring + k * rise * 0.72f / rows;
				float t = Mathf.Clamp01((y + 0.1f - Spring) / rise);
				float w = half * Mathf.Sqrt(1 - t * t) - 0.3f;
				if (w > 0.5f)
				{
					QuadZ(d, -w, w, y - 0.08f, y + 0.08f, z + end * 0.03f, end, White);
				}
			}

			foreach (float x in new[] { -half * 0.5f, 0, half * 0.5f })
			{
				float u = x / half;
				float top = Spring + rise * Mathf.Sqrt(1 - u * u) - 0.35f;
				QuadZ(d, x - 0.05f, x + 0.05f, Spring + 0.05f, top, z + end * 0.05f, end, White);
			}
		}
	}

	/// Appleforth's working building: a Kentish oast, round brick kilns with cones and white cowls joined to a boarded barn, here
	/// drying the province's apples rather than hops. Wetter ground steepens the cones and the barn's hipped roof
	[GeoNode("World/Oast Barn")]
	public class OastBarnNode : FarmNode
	{
		protected override float DefaultWidth => 20;
		protected override float DefaultDepth => 9;
		protected override int DefaultStoreys => 1;

		private const float Kiln = 5.2f;

		protected override float Draw(FormSpec f, FarmClimate climate, FormParts parts)
		{
			float hx = f.Width / 2, hz = f.Depth / 2;
			float over = climate.Eaves(0.4f);
			float radius = Mathf.Min(hz, f.Width / 5);
			int kilns = f.Width > radius * 6 ? 2 : 1;
			float barnFrom = -hx + radius * 2 * kilns - radius * 0.3f;
			float wz = hz - Mathf.Max(over, ArbourRoom(2, climate.Shade));
			float wall = 3.3f;
			// (the solarpunk revision, docs/solarpunk-building-review.md: white kilns under planted domes where they were brick under tiled
			// cones, the barn under a planted roof with solar where it had a hipped pantile roof; Majeric's call, no pitched roofs at all)
			Box(parts.Walls, barnFrom, hx - over, 0, 1.1f, -wz, wz, Stone, BoxSides.Walls | BoxSides.Top);
			for (int k = 0; k < 6; k++)
			{
				float y = 1.1f + (wall - 1.1f) * k / 6;
				Box(parts.Walls, barnFrom, hx - over, y, y + (wall - 1.1f) / 6, -wz, wz, Tone(Lime, 0.97f + 0.03f * (k % 2)), BoxSides.Walls);
			}

			float cx = (barnFrom + hx) / 2, half = (hx - barnFrom) / 2;
			PlantedRoof(parts.Roof, barnFrom - 0.1f, hx, -hz, hz, wall + 0.3f, 0.3f, 0.6f);
			SolarOnLegs(parts.Roof, cx - half * 0.45f, cx + half * 0.45f, hz * 0.35f, -hz * 0.45f, wall + 0.3f);
			float top = wall + 1.4f;
			for (int k = 0; k < kilns; k++)
			{
				float x = -hx + radius * (2 * k + 1);
				FormKit.Cylinder(parts.Walls, V(x, 0, 0), radius, Kiln, 14, Lime, radius * 0.96f, false);
				float height = radius * 0.7f;
				List<Vector3[]> rings = new List<Vector3[]>();
				for (int r = 0; r <= 4; r++)
				{
					float a = r / 4f * Mathf.PI / 2;
					float ringRadius = radius * Mathf.Max(0.14f, Mathf.Cos(a));
					// (square 2: a true circle; at 1 the ring is a diamond, whose straight runs left a sliver where the dome's foot is closed)
					rings.Add(Ring(V(x, Kiln + height * Mathf.Sin(a), 0), ringRadius, ringRadius, 2, 14));
				}

				Loft(parts.Roof, rings, Turf, f.Seed + k, 0.05f, false);
				Cowl(parts.Roof, x, Kiln + height, radius * 0.16f);
				top = Mathf.Max(top, Kiln + height + 1.5f);
			}

			PrismWriter d = parts.Details;
			QuadZ(d, cx - 1.7f, cx + 1.7f, 0, 2.9f, wz + 0.02f, 1, DarkWood);
			QuadZ(d, cx - 0.03f, cx + 0.03f, 0, 2.9f, wz + 0.04f, 1, Tar);
			FrontStoop(d, f, cx, 3.4f);
			foreach (float x in new[] { cx - half * 0.55f, cx + half * 0.55f })
			{
				WindowZ(d, x, 2.2f, wz, 1, 1.1f, 1, White, Glass);
			}

			// Windows down the barn's end and across its back
			WindowX(d, 0, 2.2f, hx - over, 1, 1.1f, 1, White, Glass);
			foreach (float x in new[] { cx - half * 0.55f, cx, cx + half * 0.55f })
			{
				WindowZ(d, x, 2.2f, -wz, -1, 1.1f, 1, White, Glass);
			}
			Planter(d, cx + half * 0.55f, 0, wz + 0.02f, 2.2f, 0.4f, DarkWood, Green);
			Arbour(d, cx - half, cx + half - 0.5f, wz, 2.5f, 2, climate.Shade, f.Seed);
			return top;
		}

		/// The white cowl turned from the wind, its vane behind
		private static void Cowl(PrismWriter r, float x, float y, float radius)
		{
			FormKit.Cylinder(r, V(x, y - 0.1f, 0), radius * 1.1f, 0.9f, 8, White);
			Box(r, x - radius, x + radius, y + 0.1f, y + 0.9f, 0, radius * 1.3f, White, BoxSides.All);
			QuadX(r, -radius * 2.6f, -radius * 0.9f, y + 0.2f, y + 1.1f, x, 1, White);
			QuadX(r, -radius * 2.6f, -radius * 0.9f, y + 0.2f, y + 1.1f, x, -1, White);
		}
	}

	/// Appleforth's storehouse: a Japanese kura, thick white plaster walls over a black tiled skirt, one heavy door and a deep tiled
	/// roof held clear of the walls to shade them. Warmth and wet deepen the eaves
	[GeoNode("World/Kura")]
	public class KuraNode : FarmNode
	{
		protected override float DefaultWidth => 7;
		protected override float DefaultDepth => 6;

		private const float Storey = 2.7f;

		protected override float Draw(FormSpec f, FarmClimate climate, FormParts parts)
		{
			float hx = f.Width / 2, hz = f.Depth / 2;
			float over = Mathf.Min(climate.Eaves(0.55f), Mathf.Min(hx, hz) * 0.3f);
			float wx = hx - over, wz = hz - over;
			float wall = f.Storeys * Storey;
			// (the solarpunk revision, docs/solarpunk-building-review.md: a light stone skirt where it was tarred black, a planted roof with
			// solar on legs where it had a tiled pitch, a timber door and windows on every side; Majeric's call, no pitched roofs at all)
			Box(parts.Walls, -wx, wx, 0, wall, -wz, wz, White, BoxSides.Walls);
			Box(parts.Walls, -wx - 0.06f, wx + 0.06f, 0, 1.1f, -wz - 0.06f, wz + 0.06f, Stone, BoxSides.Walls | BoxSides.Top);
			PlantedRoof(parts.Roof, -hx, hx, -hz, hz, wall + 0.3f, 0.3f, 0.5f);
			SolarOnLegs(parts.Roof, -wx * 0.6f, wx * 0.6f, wz * 0.35f, -wz * 0.45f, wall + 0.3f);
			for (int k = 0; k < 3; k++)
			{
				Shrub(parts.Roof, V(Mathf.Lerp(-wx + 0.3f, wx - 0.3f, k / 2f), wall + 0.3f, hz - 0.35f), 0.3f, 0.5f, Hedge, k + 2);
			}

			Box(parts.Details, -0.85f, 0.85f, 0, HumanScale.Door + 0.2f, wz, wz + 0.22f, White);
			QuadZ(parts.Details, -0.65f, 0.65f, 0, HumanScale.Door, wz + 0.24f, 1, Wood);
			FrontStoop(parts.Details, f, 0, 1.7f);
			if (wx > 1.9f)
			{
				Planter(parts.Details, wx - 0.6f, 0, wz + 0.02f, 0.8f, 0.35f, Wood, Green);
			}
			for (int s = 0; s < f.Storeys; s++)
			{
				float cy = s * Storey + 1.9f;
				if (s > 0)
				{
					WindowZ(parts.Details, 0, cy, wz, 1, 0.9f, 0.9f, LightWood, Glass);
				}
				WindowX(parts.Details, 0, cy, wx, 1, 0.9f, 0.9f, LightWood, Glass);
				WindowX(parts.Details, 0, cy, -wx, -1, 0.9f, 0.9f, LightWood, Glass);
				WindowZ(parts.Details, 0, cy, -wz, -1, 0.9f, 0.9f, LightWood, Glass);
			}

			return wall + 1.4f;
		}
	}

	/// The house style's roofs for the farm forms that had pitched ones (the solarpunk revision, docs/solarpunk-building-review.md;
	/// Majeric, 2026-11-21: "no pitched roofs at all"): a dome over a rounded plan, a shell vault, and a solar plate laid on a facet of
	/// either. Each is one closed solid
	internal static class FarmShells
	{
		/// A dome over a rounded plan (half sizes hx and hz, squarer as square rises past 2, a circle at 2) springing at eave and rising
		/// rise to a flat crown whose share of the half sizes is crown: its skin in rings, its crown flat (room for solar or a lantern),
		/// its underside soffit
		public static void Dome(PrismWriter w, Vector3 eave, float hx, float hz, float square, int count, float rise, float crown, int rings, Color skin, Color soffit, int seed)
		{
			float top = Mathf.Acos(Mathf.Clamp(crown, 0.05f, 0.95f));
			List<Vector3[]> loft = new List<Vector3[]>();
			for (int i = 0; i <= rings; i++)
			{
				float a = top * i / rings;
				float share = Mathf.Cos(a);
				loft.Add(Ring(eave + Vector3.up * (rise * Mathf.Sin(a) / Mathf.Sin(top)), hx * share, hz * share, square, count));
			}

			FormMesh.Begin(w);
			Loft(w, loft, skin, seed, 0.04f);
			FormMesh.Poly(w, Ring(eave, hx, hz, square, count), Vector3.down, soffit);
			FormMesh.End(w);
		}

		/// A shell vault running along x from x0 to x1, its feet at cz - half and cz + half at height y, rising rise, thick through: its
		/// outside skin (planted), its edges (white, the shell's curved rim seen from the ends) and its inside under
		public static void ShellVaultX(PrismWriter w, float x0, float x1, float cz, float half, float y, float rise, float thick, int segments, Color skin, Color edge, Color under)
		{
			Vector3 Outer(int k, float x) => V(x, y + Mathf.Sin(Mathf.PI * k / segments) * rise, cz + Mathf.Cos(Mathf.PI * k / segments) * half);
			Vector3 Inner(int k, float x) => V(x, y + Mathf.Sin(Mathf.PI * k / segments) * (rise - thick), cz + Mathf.Cos(Mathf.PI * k / segments) * (half - thick));

			FormMesh.Begin(w);
			for (int k = 0; k < segments; k++)
			{
				float a = Mathf.PI * (k + 0.5f) / segments;
				Vector3 normal = new Vector3(0, Mathf.Sin(a) * half, Mathf.Cos(a) * rise);
				FormMesh.Poly(w, new[] { Outer(k, x0), Outer(k, x1), Outer(k + 1, x1), Outer(k + 1, x0) }, normal, Tone(skin, 0.95f + 0.1f * Hash(k, 11)));
				FormMesh.Poly(w, new[] { Inner(k, x0), Inner(k + 1, x0), Inner(k + 1, x1), Inner(k, x1) }, -normal, under);
				FormMesh.Poly(w, new[] { Outer(k, x0), Outer(k + 1, x0), Inner(k + 1, x0), Inner(k, x0) }, Vector3.left, edge);
				FormMesh.Poly(w, new[] { Outer(k, x1), Outer(k + 1, x1), Inner(k + 1, x1), Inner(k, x1) }, Vector3.right, edge);
			}

			foreach (int k in new[] { 0, segments })
			{
				FormMesh.Poly(w, new[] { Outer(k, x0), Outer(k, x1), Inner(k, x1), Inner(k, x0) }, Vector3.down, edge);
			}

			FormMesh.End(w);
		}

		/// A solar panel laid on a flat facet given by four of its corners: a plate 5 cm thick standing 5 cm off the facet, not a sheet
		public static void SolarPlate(PrismWriter w, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3)
		{
			Vector3 n = Vector3.Cross(p1 - p0, p3 - p0).normalized;
			if (n.y < 0)
			{
				n = -n;
			}

			Vector3 lift = n * 0.1f;
			FormMesh.Slab(w, new[] { p0 + lift, p1 + lift, p2 + lift, p3 + lift }, n, 0.05f, Panel, Tone(Panel, 0.7f));
		}
	}
}
