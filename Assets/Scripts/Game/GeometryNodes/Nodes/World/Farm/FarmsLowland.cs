using System.Collections.Generic;
using UnityEngine;
using GeometryNodes;
using static Heliopause.GeometryNodes.FormKitB;
using static Heliopause.GeometryNodes.FarmKit;

namespace Heliopause.GeometryNodes
{
	/// Saltmere's farmhouse: a Dutch stolp, one great pyramid of reed over a square of low walls, the hay once stacked in the
	/// middle and everything else round it, with a white house front let into one side and a band of solar on the sunny slope.
	/// Wetter ground steepens the pyramid
	[GeoNode("World/Stolp Farmhouse")]
	public class StolpFarmhouseNode : FarmNode
	{
		protected override float DefaultWidth => 20;
		protected override float DefaultDepth => 20;
		protected override int DefaultStoreys => 1;

		private const float Eave = 3.2f;

		protected override float Draw(FormSpec f, FarmClimate climate, FormParts parts)
		{
			float over = climate.Eaves(0.6f);
			float hx = f.Width / 2 - over, hz = f.Depth / 2 - Mathf.Max(over, 0.95f);
			float rise = Mathf.Min(hx, hz) * climate.Pitch(1.15f);
			float low = Eave - 0.3f;
			float eaveFront = hz;
			Box(parts.Walls, -hx, hx, 0, Eave, -hz, hz, Brick, BoxSides.Walls);
			Box(parts.Walls, -hx - 0.1f, hx + 0.1f, 0, 0.5f, -hz - 0.1f, hz + 0.1f, DarkStone, BoxSides.Walls | BoxSides.Top);
			Box(parts.Walls, -hx * 0.62f, hx * 0.62f, 0, Eave + 2.4f, eaveFront - 0.2f, eaveFront + 0.3f, White, BoxSides.Standing);

			// The pyramid, reed with a tiled cap, and the white front standing up through its eave under a little gable
			RingRoof(parts.Roof, V(0, low, 0), f.Width / 2, f.Depth / 2, 7, 16, new[]
			{
				(0f, 1f), (rise * 0.2f, 0.8f), (rise * 0.4f, 0.6f), (rise * 0.6f, 0.4f), (rise * 0.8f, 0.2f), (rise * 0.92f, 0.08f),
			}, Reed, f.Seed);
			Cap(parts.Roof, low, rise);
			RoofZ(parts.Roof, 0, eaveFront - 2.2f, hx * 0.62f + 0.25f, 2.6f, Eave + 2.4f, Eave + 2.4f + hx * 0.34f, Reed, White);
			Box(parts.Walls, -hx * 0.62f, hx * 0.62f, Eave, Eave + 2.4f, eaveFront - 5, eaveFront - 0.2f, White, BoxSides.Left | BoxSides.Right);

			Solar(parts.Roof, f, low, rise);
			PrismWriter d = parts.Details;
			QuadZ(d, -hx * 0.62f + 0.12f, hx * 0.62f - 0.12f, Eave + 0.1f, Eave + 0.2f, eaveFront + 0.32f, 1, Green);
			DoorZ(d, 0, eaveFront + 0.3f, 1.2f, 2.4f, new Color(0.22f, 0.36f, 0.30f));
			FrontStoop(d, f, 0, 1.2f);
			int bays = Mathf.Max(2, Mathf.RoundToInt(hx * 1.24f / 2.4f));
			for (int k = 0; k < bays; k++)
			{
				float x = Mathf.Lerp(-hx * 0.62f, hx * 0.62f, (k + 0.5f) / bays);
				if (Mathf.Abs(x) > 0.8f)
				{
					WindowZ(d, x, 1.8f, eaveFront + 0.3f, 1, 1.1f, 1.7f, White, Glass);
				}

				WindowZ(d, x, Eave + 1.2f, eaveFront + 0.3f, 1, 0.9f, 1.3f, White, Glass);
			}

			// The great barn doors in the side, and a planted bank against the plinth
			QuadX(d, -hz * 0.3f, hz * 0.3f, 0, Eave - 0.4f, hx + 0.02f, 1, DarkWood);
			Planter(d, 0, 0, eaveFront + 0.32f, hx * 1.1f, 0.5f, DarkWood, Green);
			return low + rise;
		}

		private static void Cap(PrismWriter r, float low, float rise)
		{
			float top = low + rise * 0.9f;
			Box(r, -0.8f, 0.8f, top, top + 0.5f, -0.8f, 0.8f, DarkStone, BoxSides.Standing);
			Chimney(r, 0, 0, top + 0.5f, top + 1.2f, 0.7f, Brick, DarkStone);
		}

		private static void Solar(PrismWriter r, FormSpec f, float low, float rise)
		{
			float hz = f.Depth / 2, hx = f.Width / 2;
			float s0 = 0.3f, s1 = 0.7f;
			float x0 = hx * (1 - s0), x1 = hx * (1 - s1);
			float y0 = low + rise * s0, y1 = low + rise * s1;
			float z0 = -hz * (1 - s0), z1 = -hz * (1 - s1);
			PanelOn(r, V(x0, y0, z0 * 0.7f), V(x0, y0, -z0 * 0.7f), V(x1, y1, -z1 * 0.7f), V(x1, y1, z1 * 0.7f), Panel);
		}
	}

	/// Saltmere's working building: a Dutch hooiberg, four tall poles and a reed pyramid that slides up and down them on pegs to
	/// sit on the hay, with a boarded shed below. Seed sets where the roof has been pegged
	[GeoNode("World/Hay Barrack")]
	public class HayBarrackNode : FarmNode
	{
		protected override float DefaultWidth => 8;
		protected override float DefaultDepth => 8;

		protected override float Draw(FormSpec f, FarmClimate climate, FormParts parts)
		{
			float over = climate.Eaves(0.45f);
			float hx = f.Width / 2 - over, hz = f.Depth / 2 - over;
			float poles = 5 + f.Storeys * 1.7f;
			float shed = HumanScale.Headroom + 0.3f;
			float peg = Mathf.Lerp(shed + 2.2f, poles - 1.2f, f.Rnd(3));
			foreach ((float x, float z) in new[] { (-hx, -hz), (hx, -hz), (hx, hz), (-hx, hz) })
			{
				Post(parts.Walls, x, z, 0, poles, 0.28f, DarkWood);
				for (float y = shed + 0.6f; y < poles; y += 0.7f)
				{
					Box(parts.Details, x - 0.34f, x + 0.34f, y, y + 0.05f, z - 0.03f, z + 0.03f, LightWood, BoxSides.Standing);
				}
			}

			// The boarded shed, and the hay above it up to the roof
			for (int k = 0; k < 9; k++)
			{
				float y = shed * k / 9;
				Color board = Tone(DarkWood, 0.9f + 0.25f * f.Rnd(10 + k));
				Box(parts.Walls, -hx, hx, y, y + shed / 9 - 0.03f, -hz, hz, board, BoxSides.Walls | (k == 8 ? BoxSides.Top : BoxSides.None));
			}

			List<Vector3[]> hay = new List<Vector3[]>
			{
				Ring(V(0, shed, 0), hx - 0.15f, hz - 0.15f, 3, 12), Ring(V(0, peg - 0.2f, 0), hx - 0.1f, hz - 0.1f, 3, 12), Ring(V(0, peg + 0.45f, 0), (hx - 0.1f) * 0.6f, (hz - 0.1f) * 0.6f, 2, 12),
			};
			Loft(parts.Details, hay, Hay, f.Seed, 0.05f);

			float rise = Mathf.Min(hx, hz) * climate.Pitch(0.9f);
			RingRoof(parts.Roof, V(0, peg, 0), f.Width / 2, f.Depth / 2, 7, 16, new[] { (0f, 1f), (rise * 0.35f, 0.65f), (rise * 0.7f, 0.3f), (rise, 0.04f) }, Reed, f.Seed);
			FormKit.Cylinder(parts.Roof, V(0, peg + rise, 0), 0.12f, 0.7f, 6, DarkWood);
			DoorZ(parts.Details, 0, hz, 1.6f, 1.9f, Tone(DarkWood, 0.7f));
			FrontStoop(parts.Details, f, 0, 1.6f);
			return Mathf.Max(poles, peg + rise + 0.7f);
		}
	}

	/// Thwaite's farmhouse: a Sasak bale tani, a low room on stepped earth terraces under an enormous thatch that sweeps almost to
	/// the ground, rounded at the corners. Warmth and wet bring the eaves further out and down
	[GeoNode("World/Bale Tani")]
	public class BaleTaniNode : FarmNode
	{
		protected override float DefaultWidth => 13;
		protected override float DefaultDepth => 11;
		protected override int DefaultStoreys => 1;

		private const float Step = 0.36f;

		protected override float Draw(FormSpec f, FarmClimate climate, FormParts parts)
		{
			float hx = f.Width / 2, hz = f.Depth / 2;
			float over = Mathf.Clamp(climate.Eaves(1.5f), 1.2f, 2.6f);
			Box(parts.Walls, -hx + 0.1f, hx - 0.1f, 0, Step, -hz + 0.1f, hz - 0.45f, Earth);
			Box(parts.Walls, -hx + 0.9f, hx - 0.9f, Step, 2 * Step, -hz + 0.9f, hz - 0.9f, Tone(Earth, 1.1f));
			float wx = hx - over - 0.7f, wz = hz - over - 0.7f;
			float floor = 2 * Step;
			Box(parts.Walls, -wx, wx, floor, floor + HumanScale.Headroom + 0.1f, -wz, wz, Lime, BoxSides.Walls);

			float eave = floor + HumanScale.Headroom;
			float rise = Mathf.Max(hx, hz) * climate.Pitch(0.86f);
			RingRoof(parts.Roof, V(0, eave, 0), hx, hz, 2.6f, 16, new[]
			{
				(0f, 1f), (rise * 0.16f, 0.82f), (rise * 0.4f, 0.6f), (rise * 0.68f, 0.34f), (rise * 0.9f, 0.13f), (rise, 0.04f),
			}, Thatch, f.Seed, hx * 0.42f);
			Box(parts.Roof, -hx * 0.42f - 0.1f, hx * 0.42f + 0.1f, eave + rise - 0.1f, eave + rise + 0.14f, -0.22f, 0.22f, DarkWood, BoxSides.Standing);

			// Posts holding the eave, the door in the terrace steps, and rice terrace planting at the foot
			PrismWriter d = parts.Details;
			for (int k = 0; k < 4; k++)
			{
				float x = Mathf.Lerp(-hx + over * 0.5f, hx - over * 0.5f, k / 3f);
				Post(d, x, hz - over * 0.5f - 0.6f, floor, eave + 0.2f, 0.18f, new Color(0.62f, 0.56f, 0.36f));
			}

			DoorZ(d, 0, wz, 0.9f, 1.6f, DarkWood, floor);
			QuadZ(d, -wx * 0.7f, -wx * 0.25f, floor + HumanScale.Sill, floor + HumanScale.Headroom - 0.2f, wz + 0.02f, 1, DarkWood);
			QuadZ(d, wx * 0.25f, wx * 0.7f, floor + HumanScale.Sill, floor + HumanScale.Headroom - 0.2f, wz + 0.02f, 1, DarkWood);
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

			return eave + rise + 0.14f;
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

			float rise = (f.Width * 0.72f) * climate.Pitch(0.95f);
			float brim = Legs + 0.3f;
			RingRoof(parts.Roof, V(0, brim, 0), hx, hz, 1.5f, 16, new[]
			{
				(0f, 1f), (0.42f, 0.58f), (rise * 0.28f, 0.8f), (rise * 0.52f, 0.82f), (rise * 0.76f, 0.62f), (rise * 0.92f, 0.3f), (rise, 0.06f),
			}, Turf, f.Seed, hx * 0.3f);
			// (the solarpunk revision, docs/solarpunk-building-review.md: the bonnet planted turf where it was thatch, light timber posts, a
			// planter on the platform in its shade)
			Box(parts.Details, -0.5f, 0.5f, brim + rise * 0.5f, brim + rise * 0.5f + 0.9f, hz * 0.8f, hz * 0.84f, Wood);
			Planter(parts.Details, 0, 0.68f, -pz - 0.2f, Mathf.Min(1.6f, px * 2 - 0.4f), 0.35f, Wood, Green);
			Ladder(parts.Details, 0, hz * 0.84f, brim + rise * 0.5f, f.Depth / 2 - hz * 0.84f - 0.05f, new Color(0.62f, 0.56f, 0.36f));
			return brim + rise;
		}
	}

	/// Appleforth's farmhouse: a gassho farmhouse from the Japanese snow country, a steep thatch of praying hands over storeys of
	/// paper-and-timber gable, with the eaves almost at the ground. Wet and cold steepen it, and wide timber shade the gable when warm
	[GeoNode("World/Gassho Farmhouse")]
	public class GasshoFarmhouseNode : FarmNode
	{
		protected override float DefaultWidth => 12;
		protected override float DefaultDepth => 18;
		protected override int DefaultStoreys => 3;

		private const float Wall = HumanScale.Headroom + 0.5f, Thick = 0.65f;

		protected override float Draw(FormSpec f, FarmClimate climate, FormParts parts)
		{
			float hx = f.Width / 2, hz = f.Depth / 2;
			float over = climate.Eaves(0.7f);
			float wx = hx - 0.6f, wz = hz - over;
			float slope = climate.Pitch(1.65f);
			float rise = hx * slope;
			Box(parts.Walls, -wx, wx, 0, Wall, -wz, wz, Lime, BoxSides.Walls);
			Box(parts.Walls, -wx - 0.1f, wx + 0.1f, 0, 0.4f, -wz - 0.1f, wz + 0.1f, DarkStone, BoxSides.Walls | BoxSides.Top);

			// The gable walls inside the thatch, framed, and the thick thatch either side with its cut ends
			foreach (int end in new[] { -1, 1 })
			{
				float z = end * (wz - 0.4f);
				FormMesh.Poly(parts.Walls, new[] { V(-wx, Wall - 0.5f, z), V(wx, Wall - 0.5f, z), V(0, Wall - 0.5f + wx * slope, z) }, new Vector3(0, 0, end), DarkWood);
				Gable(parts.Details, f, wx, slope, z, end);
			}

			foreach (int side in new[] { -1, 1 })
			{
				Vector3 eaveOut = V(side * hx, Wall - 0.5f, hz), eaveBack = V(side * hx, Wall - 0.5f, -hz);
				Vector3 ridge = V(0, Wall - 0.5f + rise, hz), ridgeBack = V(0, Wall - 0.5f + rise, -hz);
				int strips = Mathf.Clamp(Mathf.RoundToInt(rise / 1.5f), 4, 8);
				for (int k = 0; k < strips; k++)
				{
					float a = k / (float)strips, b = (k + 1) / (float)strips;
					Color thatch = Tone(OldThatch, 0.94f + 0.14f * f.Rnd(40 + k + side));
					FormMesh.Poly(parts.Roof, new[] { Vector3.Lerp(eaveOut, ridge, a), Vector3.Lerp(eaveBack, ridgeBack, a), Vector3.Lerp(eaveBack, ridgeBack, b), Vector3.Lerp(eaveOut, ridge, b) }, new Vector3(side * slope, 1, 0), thatch);
				}

				foreach (int end in new[] { -1, 1 })
				{
					float z = end * hz;
					Vector3 inner = V(side * (hx - Thick), Wall - 0.5f, z);
					Vector3 top = V(0, Wall - 0.5f + rise - Thick * slope, z);
					FormMesh.Poly(parts.Roof, new[] { V(side * hx, Wall - 0.5f, z), V(0, Wall - 0.5f + rise, z), top, inner }, new Vector3(0, 0, end), Tone(OldThatch, 0.7f));
				}

				FormMesh.Poly(parts.Roof, new[] { V(side * hx, Wall - 0.5f, hz), V(side * hx, Wall - 0.5f, -hz), V(side * (hx - Thick), Wall - 0.5f, -hz), V(side * (hx - Thick), Wall - 0.5f, hz) }, Vector3.down, Tone(OldThatch, 0.55f));
			}

			float crest = Wall - 0.5f + rise;
			Box(parts.Roof, -0.35f, 0.35f, crest - 0.2f, crest + 0.15f, -hz, hz, DarkWood, BoxSides.Standing | BoxSides.Bottom);
			for (float z = -hz + 1; z < hz; z += 2.4f)
			{
				Box(parts.Roof, -0.7f, 0.7f, crest + 0.15f, crest + 0.34f, z - 0.1f, z + 0.1f, DarkWood, BoxSides.Standing);
			}

			PanelOn(parts.Roof, V(hx * 0.8f, Wall - 0.5f + rise * 0.2f, hz * 0.6f), V(hx * 0.8f, Wall - 0.5f + rise * 0.2f, -hz * 0.6f), V(hx * 0.35f, Wall - 0.5f + rise * 0.65f, -hz * 0.6f), V(hx * 0.35f, Wall - 0.5f + rise * 0.65f, hz * 0.6f), Panel);

			DoorZ(parts.Details, -wx * 0.4f, wz, 1.5f, 1.9f, DarkWood);
			FrontStoop(parts.Details, f, -wx * 0.4f, 1.5f);
			Arbour(parts.Details, -wx, wx, wz, 2, Mathf.Max(0.4f, over - 0.25f), climate.Shade, f.Seed);
			return crest + 0.34f;
		}

		/// Rows of paper windows up the gable, one to a storey, narrowing with it
		private static void Gable(PrismWriter d, FormSpec f, float wx, float slope, float z, int end)
		{
			int rows = Mathf.Clamp(f.Storeys, 1, 4);
			for (int k = 0; k < rows; k++)
			{
				float y = Wall + 0.2f + k * (wx * slope * 0.75f - 0.6f) / rows;
				float half = (wx - (y - Wall + 0.5f) / slope) - 0.5f;
				if (half < 0.7f)
				{
					continue;
				}

				QuadZ(d, -half, half, y, y + 1.1f, z + end * 0.01f, end, Cream);
				int bars = Mathf.Max(2, Mathf.RoundToInt(half * 2 / 0.9f));
				for (int b = 0; b <= bars; b++)
				{
					float x = Mathf.Lerp(-half, half, b / (float)bars);
					QuadZ(d, x - 0.04f, x + 0.04f, y, y + 1.1f, z + end * 0.03f, end, DarkWood);
				}

				QuadZ(d, -half, half, y + 0.52f, y + 0.58f, z + end * 0.03f, end, DarkWood);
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
}
