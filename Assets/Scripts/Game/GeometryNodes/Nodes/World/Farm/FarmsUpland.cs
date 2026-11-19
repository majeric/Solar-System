using System.Collections.Generic;
using UnityEngine;
using GeometryNodes;
using static Heliopause.GeometryNodes.FormKitB;
using static Heliopause.GeometryNodes.FarmKit;

namespace Heliopause.GeometryNodes
{
	/// Carrowmoor's farmhouse: an Alpine einhof, house and barn in a line under one wide low roof. The white stone house fronts the
	/// valley with a timber storey and a long balcony; the slatted barn runs back behind it, with an earth ramp up to its threshing
	/// floor at the rear. Stone weights hold the shingles down. Snow and rain steepen the roof, within a low pitch
	[GeoNode("World/Einhof")]
	public class EinhofNode : FarmNode
	{
		protected override float DefaultWidth => 14;
		protected override float DefaultDepth => 24;

		private const float StoneFloor = 2.9f, TimberFloor = 2.6f;

		protected override float Draw(FormSpec f, FarmClimate climate, FormParts parts)
		{
			float hx = f.Width / 2, hz = f.Depth / 2;
			float over = Mathf.Clamp(climate.Eaves(1.2f), 0.8f, 1.9f);
			float wx = hx - over, wz = hz - over;
			float eave = StoneFloor + (f.Storeys - 1) * TimberFloor;
			float slope = climate.Pitch(0.5f);
			float ridge = eave + hx * slope;
			float split = wz - f.Depth * 0.42f;
			Color wood = Tone(Wood, 0.9f + 0.2f * f.Rnd(1));

			// The house: white stone below, log above; the barn: dark slats on a stone foot
			Box(parts.Walls, -wx, wx, 0, StoneFloor, split, wz, White, BoxSides.Walls);
			Box(parts.Walls, -wx, wx, StoneFloor, eave, split, wz, wood, BoxSides.Walls);
			Box(parts.Walls, -wx, wx, 0, 1.3f, -wz, split, Stone, BoxSides.Walls);
			Box(parts.Walls, -wx, wx, 1.3f, eave, -wz, split, DarkWood, BoxSides.Walls);
			FormMesh.Poly(parts.Walls, new[] { V(-wx, eave, wz), V(wx, eave, wz), V(0, eave + wx * slope, wz) }, Vector3.forward, wood);
			FormMesh.Poly(parts.Walls, new[] { V(wx, eave, -wz), V(-wx, eave, -wz), V(0, eave + wx * slope, -wz) }, Vector3.back, DarkWood);

			Shingles(parts.Roof, f, hx, hz, eave - over * slope * 0.2f, ridge, slope);

			PrismWriter d = parts.Details;
			for (int k = 0; k < 14; k++)
			{
				float z = Mathf.Lerp(-wz, split, (k + 0.5f) / 14);
				QuadX(d, z - 0.05f, z + 0.05f, 1.3f, eave, wx + 0.02f, 1, Tone(Wood, 0.7f));
				QuadX(d, z - 0.05f, z + 0.05f, 1.3f, eave, -wx - 0.02f, -1, Tone(Wood, 0.7f));
			}

			// The earth ramp to the barn floor at the rear: a solid bank, its slope running on below the floor line so on falling ground it
			// still meets it (Majeric's review: "If this is a ramp, it doesn't reach all the way to the ground")
			float rampRun = Mathf.Max(0.5f, hz - 0.1f - wz), rampDrop = 1.3f + StoopDepth;
			float rampFoot = -wz - rampRun * rampDrop / 1.3f;
			Vector3 topL = V(-1.6f, 1.3f, -wz), topR = V(1.6f, 1.3f, -wz), footL = V(-1.6f, -StoopDepth, rampFoot), footR = V(1.6f, -StoopDepth, rampFoot);
			Vector3 backL = V(-1.6f, -StoopDepth, -wz), backR = V(1.6f, -StoopDepth, -wz);
			FormMesh.Begin(d);
			FormMesh.Poly(d, new List<Vector3> { footL, footR, topR, topL }, new Vector3(0, 1, -1.3f / rampRun), Earth);
			FormMesh.Poly(d, new List<Vector3> { footR, backR, topR }, Vector3.right, Earth);
			FormMesh.Poly(d, new List<Vector3> { backL, footL, topL }, Vector3.left, Earth);
			FormMesh.Poly(d, new List<Vector3> { backR, backL, topL, topR }, Vector3.forward, Earth);
			FormMesh.Poly(d, new List<Vector3> { footL, backL, backR, footR }, Vector3.down, Earth);
			FormMesh.End(d);
			QuadZ(d, -1.5f, 1.5f, 1.3f, 3.6f, -wz - 0.02f, -1, Tar);

			// Windows, door and flower boxes on the white front, and the long balcony across the timber storey
			DoorZ(d, 0, wz, 1.1f, 2.1f, DarkWood);
			FrontStoop(d, f, 0, 1.1f);
			foreach (float x in new[] { -wx * 0.6f, wx * 0.6f })
			{
				WindowZ(d, x, 1.7f, wz, 1, 1, 1.1f, Stone, Glass);
				Planter(d, x, 0.95f, wz, 1.3f, 0.28f, DarkWood, Green);
			}

			for (int k = 1; k < f.Storeys; k++)
			{
				float floor = StoneFloor + (k - 1) * TimberFloor;
				foreach (float x in new[] { -wx * 0.62f, 0f, wx * 0.62f })
				{
					WindowZ(d, x, floor + 1.4f, wz, 1, 1, 1.2f, White, Glass);
				}

				float balcony = Mathf.Min(1.05f, over);
				Box(d, -wx, wx, floor, floor + 0.12f, wz, wz + balcony, LightWood, BoxSides.Standing | BoxSides.Bottom);
				Box(d, -wx, wx, floor + 0.9f, floor + 1.02f, wz + balcony - 0.1f, wz + balcony, wood, BoxSides.Standing);
				for (float x = -wx; x <= wx; x += 0.55f)
				{
					QuadZ(d, x - 0.07f, x + 0.07f, floor + 0.12f, floor + 0.9f, wz + balcony - 0.02f, 1, DarkWood);
				}

				Planter(d, 0, floor + 1.02f, wz + balcony - 0.27f, wx * 1.7f, 0.25f, DarkWood, Green);
			}

			return ridge + 0.3f;
		}

		private static void Shingles(PrismWriter r, FormSpec f, float hx, float hz, float low, float ridge, float slope)
		{
			const float Thick = 0.22f;
			foreach (int side in new[] { -1, 1 })
			{
				float atEave = ridge - hx * slope;
				int strips = Mathf.Clamp(Mathf.RoundToInt(f.Depth / 2.5f), 5, 12);
				for (int k = 0; k < strips; k++)
				{
					float z0 = Mathf.Lerp(-hz, hz, k / (float)strips), z1 = Mathf.Lerp(-hz, hz, (k + 1) / (float)strips);
					Color shingle = Tone(new Color(0.46f, 0.42f, 0.38f), 0.92f + 0.16f * f.Rnd(30 + k + side));
					FormMesh.Poly(r, new[] { V(side * hx, atEave + Thick, z1), V(side * hx, atEave + Thick, z0), V(0, ridge + Thick, z0), V(0, ridge + Thick, z1) }, new Vector3(side * slope, 1, 0), shingle);
				}

				FormMesh.Poly(r, new[] { V(side * hx, atEave, hz), V(side * hx, atEave, -hz), V(0, ridge, -hz), V(0, ridge, hz) }, new Vector3(side * slope, -1, 0), DarkWood);
				foreach (int end in new[] { -1, 1 })
				{
					FormMesh.Poly(r, new[] { V(side * hx, atEave, end * hz), V(0, ridge, end * hz), V(0, ridge + Thick, end * hz), V(side * hx, atEave + Thick, end * hz) }, new Vector3(0, 0, end), Wood);
				}

				FormMesh.Poly(r, new[] { V(side * hx, atEave, -hz), V(side * hx, atEave, hz), V(side * hx, atEave + Thick, hz), V(side * hx, atEave + Thick, -hz) }, new Vector3(side, 0, 0), Wood);

				// Rows of stones along the slope, and a panel on the sunny side
				foreach (float share in new[] { 0.3f, 0.65f })
				{
					float x = side * hx * (1 - share);
					float y = Mathf.Lerp(atEave, ridge, share) + Thick;
					Box(r, x - 0.06f, x + 0.06f, y, y + 0.08f, -hz + 0.2f, hz - 0.2f, DarkWood, BoxSides.Standing);
					for (float z = -hz + 0.8f; z < hz - 0.3f; z += 1.5f + 0.5f * f.Rnd((int)(z * 7) + side))
					{
						FormKit.Blob(r, V(x, y + 0.14f, z), V(0.24f, 0.13f, 0.26f), Stone, (int)(z * 13) + side);
					}
				}
			}

			Vector3 a = V(hx * 0.62f, ridge - hx * 0.62f * slope + Thick, hz * 0.45f), b = V(hx * 0.62f, ridge - hx * 0.62f * slope + Thick, -hz * 0.1f);
			Vector3 c = V(hx * 0.34f, ridge - hx * 0.34f * slope + Thick, -hz * 0.1f), e = V(hx * 0.34f, ridge - hx * 0.34f * slope + Thick, hz * 0.45f);
			PanelOn(r, a, b, c, e, Panel);
		}
	}

	/// Carrowmoor's granary: a Valais stadel, a dark log box on stone legs each capped with a mouse plate, a gap of air beneath and
	/// a low roof of stone slabs. Storeys stacks a second log floor. Snow steepens the roof a little and draws the eaves out
	[GeoNode("World/Stadel")]
	public class StadelNode : FarmNode
	{
		protected override float DefaultWidth => 7;
		protected override float DefaultDepth => 6;
		protected override int DefaultStoreys => 1;

		private const float Legs = 1.15f, Floor = 2.5f;

		protected override float Draw(FormSpec f, FarmClimate climate, FormParts parts)
		{
			float hx = f.Width / 2, hz = f.Depth / 2;
			float over = Mathf.Min(climate.Eaves(0.5f), 0.8f);
			float wx = hx - over - 0.2f, wz = hz - over - 0.2f;
			int across = Mathf.Max(2, Mathf.RoundToInt(f.Width / 2.4f));
			for (int k = 0; k < across; k++)
			{
				float x = Mathf.Lerp(-wx + 0.4f, wx - 0.4f, k / (float)(across - 1));
				Staddle(parts.Walls, x, wz - 0.4f, Legs, 0.5f, Stone);
				Staddle(parts.Walls, x, -wz + 0.4f, Legs, 0.5f, Stone);
			}

			float top = Legs + f.Storeys * Floor;
			Color logs = new Color(0.33f, 0.22f, 0.15f);
			Box(parts.Walls, -wx, wx, Legs, top, -wz, wz, Tone(logs, 0.8f), BoxSides.Bottom);
			LogsX(parts.Walls, -wx, wx, Legs, top, wz, 1, f.Seed, logs);
			LogsX(parts.Walls, -wx, wx, Legs, top, -wz, -1, f.Seed + 1, logs);
			LogsZ(parts.Walls, -wz, wz, Legs, top, wx, 1, f.Seed + 2, logs);
			LogsZ(parts.Walls, -wz, wz, Legs, top, -wx, -1, f.Seed + 3, logs);
			float rise = (wz + over) * climate.Pitch(0.5f);
			FormMesh.Poly(parts.Walls, new[] { V(wx, top, -wz), V(wx, top, wz), V(wx, top + wz * rise / (wz + over), 0) }, Vector3.right, logs);
			FormMesh.Poly(parts.Walls, new[] { V(-wx, top, wz), V(-wx, top, -wz), V(-wx, top + wz * rise / (wz + over), 0) }, Vector3.left, logs);
			RoofX(parts.Roof, 0, 0, hx, hz, top, top + rise, hx, new Color(0.40f, 0.39f, 0.37f), DarkWood);
			for (int k = 1; k < 4; k++)
			{
				float t = k / 4f;
				float x = hx;
				foreach (int side in new[] { -1, 1 })
				{
					FormMesh.Poly(parts.Roof, new[] { V(-x, top + rise * t + 0.05f, side * hz * (1 - t)), V(x, top + rise * t + 0.05f, side * hz * (1 - t)), V(x, top + rise * t + 0.05f, side * hz * (1 - t) - side * 0.12f), V(-x, top + rise * t + 0.05f, side * hz * (1 - t) - side * 0.12f) }, Vector3.up, DarkStone);
				}
			}

			QuadZ(parts.Details, -0.5f, 0.5f, Legs + 0.1f, Legs + 0.1f + HumanScale.Door, wz + 0.12f, 1, Tar);
			// A landing at the door, and steps down from it along the wall, so the stair stays inside the block
			int steps = HumanScale.Steps(Legs) - 1;
			// (landing and steps stand on stone below the floor line, and the flight runs on down past it, so on falling ground the stair
			// still reaches the ground: Majeric's review)
			Box(parts.Details, -0.7f, 0.7f, -StoopDepth, Legs, wz + 0.15f, wz + 0.7f, Stone);
			float stepRise = Legs / (steps + 1);
			for (int k = 0; Legs * (steps - k) / (steps + 1) > -StoopDepth + 0.01f; k++)
			{
				float x0 = 0.7f + k * HumanScale.Tread;
				Box(parts.Details, x0, x0 + HumanScale.Tread, -StoopDepth, Legs - (k + 1) * stepRise, wz + 0.15f, wz + 0.7f, Stone);
			}
			return top + rise;
		}
	}

	/// Wintermarch's farmhouse: an Icelandic burstabaer, a row of painted timber gables side by side along the front, each room's
	/// turf roof running back from its own gable into thick turf walls. Snow steepens the gables; a warm place draws the turf
	/// banks in and shows more wall
	[GeoNode("World/Burstabaer")]
	public class BurstabaerNode : FarmNode
	{
		protected override float DefaultWidth => 18;
		protected override float DefaultDepth => 11;
		protected override int DefaultStoreys => 1;

		private const float Wall = 2.6f;

		protected override float Draw(FormSpec f, FarmClimate climate, FormParts parts)
		{
			// The turf banks are part of the block: warm places keep them lower
			float bank = Mathf.Lerp(1.2f, 0.55f, climate.Warmth);
			float hx = f.Width / 2 - bank, hz = f.Depth / 2 - bank;
			int gables = Mathf.Clamp(Mathf.RoundToInt(2 * hx / 4.5f), 2, 5);
			float half = hx / gables;
			float slope = climate.Pitch(1.05f);
			float wall = Wall + (f.Storeys - 1) * 2.4f;
			float highest = 0;
			Color[] paint = { new(0.95f, 0.93f, 0.87f), new(0.62f, 0.20f, 0.17f), new(0.95f, 0.93f, 0.87f), new(0.27f, 0.32f, 0.27f) };
			for (int g = 0; g < gables; g++)
			{
				float x = -hx + half * (2 * g + 1);
				float room = half * (0.86f + 0.14f * ((g + f.Seed) % 3) / 2);
				float rise = room * slope;
				highest = Mathf.Max(highest, wall + rise);
				Color gable = paint[(g + f.Seed) % paint.Length];
				Box(parts.Walls, x - room, x + room, 0, wall, hz - 0.3f, hz, gable, BoxSides.Front);
				FormMesh.Poly(parts.Walls, new[] { V(x - room, wall, hz), V(x + room, wall, hz), V(x, wall + rise, hz) }, Vector3.forward, gable);
				for (int k = -2; k <= 2; k++)
				{
					QuadZ(parts.Details, x + k * room * 0.36f - 0.03f, x + k * room * 0.36f + 0.03f, 0, wall + rise * (1 - Mathf.Abs(k) * 0.36f) - 0.1f, hz + 0.02f, 1, Tone(gable, 0.85f));
				}

				RoofZ(parts.Roof, x, 0, room + 0.05f, hz + 0.1f, wall, wall + rise, Tone(Turf, 0.92f + 0.18f * f.Rnd(g)), DarkWood, false);
				Box(parts.Roof, x - 0.12f, x + 0.12f, wall + rise, wall + rise + 0.08f, -hz, hz + 0.1f, Tone(Turf, 0.8f), BoxSides.Standing);
				WindowZ(parts.Details, x, wall + rise * 0.3f, hz + 0.02f, 1, 0.8f, 1, White, Glass);
				if (g == (gables - 1) / 2)
				{
					DoorZ(parts.Details, x, hz + 0.02f, 1.1f, 2.1f, DarkWood);
					FrontStoop(parts.Details, f, x, 1.1f);
				}
				else
				{
					WindowZ(parts.Details, x, 1.5f, hz + 0.02f, 1, 1.2f, 1.1f, White, Glass);
				}
			}

			// The turf banks: back and ends, stone-footed, thick and sloping
			BackBanks(parts.Walls, hx, hz, bank, wall, f.Seed);
			PanelOn(parts.Details, V(-hx * 0.8f, 0.5f, -hz - bank * 0.4f), V(-hx * 0.2f, 0.5f, -hz - bank * 0.4f), V(-hx * 0.2f, wall * 0.8f, -hz - bank * 0.1f), V(-hx * 0.8f, wall * 0.8f, -hz - bank * 0.1f), Panel);
			return highest + 0.08f;
		}

		private static void BackBanks(PrismWriter w, float hx, float hz, float bank, float wall, int seed)
		{
			Color turf = Tone(Turf, 1.05f);
			// Each bank face is a sheet closed on its own: joined at their slanting edges the three would be capped as one bent hole
			foreach (int end in new[] { -1, 1 })
			{
				FormMesh.Begin(w);
				FormMesh.Poly(w, new[] { V(end * (hx + bank), 0, hz), V(end * (hx + bank), 0, -hz - bank), V(end * hx, wall, -hz), V(end * hx, wall, hz) }, new Vector3(end * wall, bank, 0), turf);
				FormMesh.End(w);
				FormMesh.Begin(w);
				FormMesh.Poly(w, new[] { V(end * hx, 0, hz), V(end * (hx + bank), 0, hz), V(end * hx, wall, hz) }, Vector3.forward, Tone(DarkStone, 0.95f + 0.1f * Hash(seed, end)));
				FormMesh.End(w);
			}

			FormMesh.Begin(w);
			FormMesh.Poly(w, new[] { V(hx + bank, 0, -hz - bank), V(-hx - bank, 0, -hz - bank), V(-hx, wall, -hz), V(hx, wall, -hz) }, new Vector3(0, bank, -wall), turf);
			FormMesh.End(w);
		}
	}

	/// Wintermarch's byre: a turf dome after the Sami goahti, a low round earth-sheltered house of bent timbers under sods, with a
	/// timber door hood and a smoke hole. Warmer places flatten the dome
	[GeoNode("World/Turf Byre")]
	public class TurfByreNode : FarmNode
	{
		protected override float DefaultWidth => 11;
		protected override float DefaultDepth => 11;
		protected override int DefaultStoreys => 1;

		protected override float Draw(FormSpec f, FarmClimate climate, FormParts parts)
		{
			float hx = f.Width / 2, hz = f.Depth / 2;
			float rise = Mathf.Min(hx, hz) * climate.Pitch(0.8f);
			List<Vector3[]> rings = new List<Vector3[]>();
			const int Bands = 6;
			for (int k = 0; k <= Bands; k++)
			{
				float t = k / (float)Bands;
				float a = t * Mathf.PI * 0.46f;
				rings.Add(Ring(V(0, Mathf.Sin(a) * rise, 0), hx * Mathf.Cos(a), hz * Mathf.Cos(a), 1.2f, 16));
			}

			Loft(parts.Roof, rings, Turf, f.Seed, 0.1f, false);
			Vector3 hole = V(0, rise, 0);
			FormKit.Cylinder(parts.Roof, hole - Vector3.up * 0.1f, hx * Mathf.Cos(Mathf.PI * 0.46f) + 0.02f, 0.5f, 8, DarkWood, -1, true);
			FormKit.Cylinder(parts.Roof, hole + Vector3.up * 0.4f, hx * 0.14f, 0.12f, 8, Stone);

			// The door hood through the turf, its stone cheeks and timber lintel
			PrismWriter d = parts.Details;
			float front = hz * 0.72f;
			float hood = hz - 0.25f;
			Box(d, -1.3f, -0.8f, 0, 2.2f, front, hood + 0.1f, Stone);
			Box(d, 0.8f, 1.3f, 0, 2.2f, front, hood + 0.1f, Stone);
			Box(d, -1.4f, 1.4f, 2.2f, 2.55f, front, hood + 0.2f, DarkWood, BoxSides.Standing | BoxSides.Bottom);
			RoofZ(d, 0, (front + hood) / 2, 1.5f, (hood - front) / 2 + 0.2f, 2.55f, 3.2f, Turf, DarkWood);
			QuadZ(d, -0.8f, 0.8f, 0, 2.2f, front + 0.3f, 1, DarkWood);
			FrontStoop(d, f, 0, 1.6f);
			return rise + 0.6f;
		}
	}

	/// Wintermarch's small store: a Sami njalla, a little log hut high on one trimmed trunk, out of reach of wolverines, with a
	/// notched ladder and a turf roof. Snow steepens the roof
	[GeoNode("World/Njalla")]
	public class NjallaNode : FarmNode
	{
		protected override float DefaultWidth => 5;
		protected override float DefaultDepth => 5;
		protected override int DefaultStoreys => 1;

		private const float Leg = 2.8f, Room = 1.7f;

		protected override float Draw(FormSpec f, FarmClimate climate, FormParts parts)
		{
			float hx = Mathf.Min(f.Width, f.Depth) * 0.3f, hz = hx * 0.86f;
			float over = climate.Eaves(0.28f);
			FormKit.Cylinder(parts.Walls, V(0, 0, 0), 0.32f, Leg, 8, DarkWood, 0.24f, false);
			Box(parts.Walls, -hx - 0.1f, hx + 0.1f, Leg, Leg + 0.16f, -hz - 0.1f, hz + 0.1f, LightWood, BoxSides.All);
			float y = Leg + 0.16f;
			Color logs = new Color(0.42f, 0.31f, 0.21f);
			LogsX(parts.Walls, -hx, hx, y, y + Room, hz, 1, f.Seed, logs);
			LogsX(parts.Walls, -hx, hx, y, y + Room, -hz, -1, f.Seed + 1, logs);
			LogsZ(parts.Walls, -hz, hz, y, y + Room, hx, 1, f.Seed + 2, logs);
			LogsZ(parts.Walls, -hz, hz, y, y + Room, -hx, -1, f.Seed + 3, logs);
			float rise = hx * climate.Pitch(0.72f);
			float eave = y + Room;
			FormMesh.Poly(parts.Walls, new[] { V(-hx, eave, hz), V(hx, eave, hz), V(0, eave + rise, hz) }, Vector3.forward, logs);
			FormMesh.Poly(parts.Walls, new[] { V(hx, eave, -hz), V(-hx, eave, -hz), V(0, eave + rise, -hz) }, Vector3.back, logs);
			RoofZ(parts.Roof, 0, 0, hx + over, hz + over, eave - over * 0.3f, eave + rise + 0.1f, Turf, DarkWood);
			QuadZ(parts.Details, -0.42f, 0.42f, y + 0.1f, y + 1.3f, hz + 0.12f, 1, Tar);
			Ladder(parts.Details, 0.1f, hz + 0.2f, y, Mathf.Max(0.1f, f.Depth / 2 - hz - 0.25f), DarkWood);
			return eave + rise + 0.1f;
		}
	}
}
