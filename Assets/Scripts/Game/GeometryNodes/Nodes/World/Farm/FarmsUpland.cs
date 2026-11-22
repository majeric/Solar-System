using System.Collections.Generic;
using UnityEngine;
using GeometryNodes;
using static Heliopause.GeometryNodes.FormKitB;
using static Heliopause.GeometryNodes.FarmKit;

namespace Heliopause.GeometryNodes
{
	/// Carrowmoor's farmhouse: an Alpine einhof, house and barn in a line under one long roof. The white house fronts the valley, its
	/// upper storeys behind a long planted balcony; the slatted barn runs back behind it, with an earth ramp up to its threshing floor
	/// at the rear. Snow and rain raise the vault a little
	[GeoNode("World/Einhof")]
	public class EinhofNode : FarmNode
	{
		protected override float DefaultWidth => 14;
		protected override float DefaultDepth => 24;

		private const float StoneFloor = 2.9f, TimberFloor = 2.6f, BarnFoot = 1.3f;

		protected override float Draw(FormSpec f, FarmClimate climate, FormParts parts)
		{
			float hx = f.Width / 2, hz = f.Depth / 2;
			float over = Mathf.Clamp(climate.Eaves(1.2f), 0.8f, 1.9f);
			float wx = hx - over, wz = hz - over;
			float eave = StoneFloor + (f.Storeys - 1) * TimberFloor;
			float rise = hx * Mathf.Clamp(climate.Pitch(0.5f), 0.4f, 0.65f);
			float split = wz - f.Depth * 0.42f;
			float barnMid = (-wz + split) / 2, houseMid = (split + wz) / 2;
			Color slats = Tone(LightWood, 0.9f + 0.1f * f.Rnd(1));

			// (the solarpunk revision, docs/solarpunk-building-review.md, in Carrowmoor's city language: house and barn under one planted
			// turf vault with round glass ends, where they were under a pitch of weighted shingles; Majeric's call, no pitched roofs at all.
			// The house is white throughout, the barn light timber slats on its stone foot, where it was dark)
			Box(parts.Walls, -wx, wx, 0, eave, split, wz, White, BoxSides.All);
			Box(parts.Walls, -wx, wx, 0, BarnFoot, -wz, split, Stone, BoxSides.All);
			Box(parts.Walls, -wx, wx, BarnFoot, eave, -wz, split, slats, BoxSides.All);
			Vaults.Z(parts.Roof, 0, hx, -hz, hz, eave, rise, Green);
			// Solar along the barn's half of the vault, on its upper flank
			VaultSolar.Panels(parts.Roof, V(0, eave, 0), Vector3.right, Vector3.forward, hx, rise, 2, -hz + 0.6f, split, Mathf.Max(1, Mathf.RoundToInt((split + hz) / 2.6f)));

			PrismWriter d = parts.Details;
			for (int k = 0; k < 14; k++)
			{
				float z = Mathf.Lerp(-wz, split, (k + 0.5f) / 14);
				if (Mathf.Abs(z - barnMid) < 0.75f)
				{
					continue;
				}

				QuadX(d, z - 0.05f, z + 0.05f, BarnFoot, eave, wx + 0.02f, 1, Tone(LightWood, 0.75f));
				QuadX(d, z - 0.05f, z + 0.05f, BarnFoot, eave, -wx - 0.02f, -1, Tone(LightWood, 0.75f));
			}

			// The earth ramp to the barn floor at the rear: a solid bank, its slope running on below the floor line so on falling ground it
			// still meets it (Majeric's review: "If this is a ramp, it doesn't reach all the way to the ground")
			float rampRun = Mathf.Max(0.5f, hz - 0.1f - wz), rampDrop = BarnFoot + StoopDepth;
			float rampFoot = -wz - rampRun * rampDrop / BarnFoot;
			Vector3 topL = V(-1.6f, BarnFoot, -wz), topR = V(1.6f, BarnFoot, -wz), footL = V(-1.6f, -StoopDepth, rampFoot), footR = V(1.6f, -StoopDepth, rampFoot);
			Vector3 backL = V(-1.6f, -StoopDepth, -wz), backR = V(1.6f, -StoopDepth, -wz);
			FormMesh.Begin(d);
			FormMesh.Poly(d, new List<Vector3> { footL, footR, topR, topL }, new Vector3(0, 1, -BarnFoot / rampRun), Earth);
			FormMesh.Poly(d, new List<Vector3> { footR, backR, topR }, Vector3.right, Earth);
			FormMesh.Poly(d, new List<Vector3> { backL, footL, topL }, Vector3.left, Earth);
			FormMesh.Poly(d, new List<Vector3> { backR, backL, topL, topR }, Vector3.forward, Earth);
			FormMesh.Poly(d, new List<Vector3> { footL, backL, backR, footR }, Vector3.down, Earth);
			FormMesh.End(d);
			QuadZ(d, -1.5f, 1.5f, BarnFoot, Mathf.Min(3.6f, eave - 0.25f), -wz - 0.02f, -1, Wood);

			// Windows on every storey of each side and the back (Majeric, 2026-11-19: every face designed)
			for (int s = 0; s < f.Storeys; s++)
			{
				float cy = s == 0 ? 1.7f : StoneFloor + (s - 1) * TimberFloor + 1.4f;
				float barnY = s == 0 ? 2.05f : cy;
				WindowX(d, houseMid, cy, wx, 1, 1, 1.1f, LightWood, Glass);
				WindowX(d, houseMid, cy, -wx, -1, 1, 1.1f, LightWood, Glass);
				WindowX(d, barnMid, barnY, wx, 1, 0.9f, 0.8f, LightWood, Glass);
				WindowX(d, barnMid, barnY, -wx, -1, 0.9f, 0.8f, LightWood, Glass);
				foreach (float x in new[] { -wx * 0.65f, wx * 0.65f })
				{
					WindowZ(d, x, barnY, -wz, -1, 0.9f, 0.8f, LightWood, Glass);
				}
			}

			// Windows, door and flower boxes on the white front, and the long planted balcony across each upper storey
			DoorZ(d, 0, wz, 1.1f, 2.1f, Wood);
			FrontStoop(d, f, 0, 1.1f);
			foreach (float x in new[] { -wx * 0.6f, wx * 0.6f })
			{
				WindowZ(d, x, 1.7f, wz, 1, 1, 1.1f, LightWood, Glass);
				Planter(d, x, 0.95f, wz, 1.3f, 0.28f, LightWood, Green);
			}

			for (int k = 1; k < f.Storeys; k++)
			{
				float floor = StoneFloor + (k - 1) * TimberFloor;
				foreach (float x in new[] { -wx * 0.62f, 0f, wx * 0.62f })
				{
					WindowZ(d, x, floor + 1.4f, wz, 1, 1, 1.2f, LightWood, Glass);
				}

				float balcony = Mathf.Min(1.05f, over);
				Box(d, -wx, wx, floor, floor + 0.12f, wz, wz + balcony, LightWood, BoxSides.Standing | BoxSides.Bottom);
				Box(d, -wx, wx, floor + 0.9f, floor + 1.02f, wz + balcony - 0.1f, wz + balcony, LightWood, BoxSides.Standing);
				for (float x = -wx; x <= wx; x += 0.55f)
				{
					QuadZ(d, x - 0.07f, x + 0.07f, floor + 0.12f, floor + 0.9f, wz + balcony - 0.02f, 1, Wood);
				}

				Planter(d, 0, floor + 1.02f, wz + balcony - 0.27f, wx * 1.7f, 0.25f, LightWood, Green);
			}

			return eave + rise + 0.2f;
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

			// (the solarpunk revision, docs/solarpunk-building-review.md, in Carrowmoor's city language: a white box between timber corner
			// posts under a planted turf vault with glass ends, where it was a dark log box under a pitch of stone slabs; Majeric's call, no
			// pitched roofs at all; windows on every side)
			float top = Legs + f.Storeys * Floor;
			Box(parts.Walls, -wx, wx, Legs, top, -wz, wz, White, BoxSides.All);
			foreach (float cx in new[] { -wx, wx })
			{
				foreach (float cz in new[] { -wz, wz })
				{
					Box(parts.Walls, cx - 0.12f, cx + 0.12f, Legs, top, cz - 0.12f, cz + 0.12f, LightWood, BoxSides.All);
				}
			}

			float rise = (wx + over) * 0.55f;
			PlantedVaultZ(parts.Roof, 0, wx + over, -wz - over, wz + over, top, rise);
			for (int s = 0; s < f.Storeys; s++)
			{
				float cy = Legs + s * Floor + 1.4f;
				WindowX(parts.Details, 0, cy, wx, 1, 0.8f, 0.8f, LightWood, Glass);
				WindowX(parts.Details, 0, cy, -wx, -1, 0.8f, 0.8f, LightWood, Glass);
				WindowZ(parts.Details, 0, cy, -wz, -1, 0.8f, 0.8f, LightWood, Glass);
			}

			QuadZ(parts.Details, -0.6f, 0.6f, Legs + 0.05f, Legs + 0.15f + HumanScale.Door, wz + 0.08f, 1, LightWood);
			QuadZ(parts.Details, -0.5f, 0.5f, Legs + 0.1f, Legs + 0.1f + HumanScale.Door, wz + 0.12f, 1, Wood);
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

	/// Wintermarch's farmhouse: an Icelandic burstabaer, a row of rooms side by side along the front, each with its own painted front
	/// and its own roof running back, bermed into turf at the back and ends. Snow raises the vaults; a warm place draws the turf banks
	/// in and shows more wall
	[GeoNode("World/Burstabaer")]
	public class BurstabaerNode : FarmNode
	{
		protected override float DefaultWidth => 18;
		protected override float DefaultDepth => 11;
		protected override int DefaultStoreys => 1;

		private const float Wall = 2.6f, Front = 0.3f;

		protected override float Draw(FormSpec f, FarmClimate climate, FormParts parts)
		{
			// The turf banks are part of the block: warm places keep them lower
			float bank = Mathf.Lerp(1.2f, 0.55f, climate.Warmth);
			float hx = f.Width / 2 - bank, hz = f.Depth / 2 - bank;
			int rooms = Mathf.Clamp(Mathf.RoundToInt(2 * hx / 4.5f), 2, 5);
			float half = hx / rooms;
			float wall = Wall + (f.Storeys - 1) * 2.4f;
			float berm = Mathf.Min(1f, wall * 0.4f);
			float highest = 0;
			// (the solarpunk revision, docs/solarpunk-building-review.md: each room under its own planted turf vault with a glass end, where
			// each had a turf pitch behind a painted gable; Majeric's call, no pitched roofs at all. The fronts keep their row of colours,
			// lighter; the back and ends are white walls with windows above a low turf berm, where the turf banked up to the eaves)
			Color[] paint = { White, new(0.93f, 0.80f, 0.76f), Cream, new(0.80f, 0.87f, 0.79f) };
			Box(parts.Walls, -hx, hx, 0, wall, -hz, hz - Front, White, BoxSides.All);
			for (int g = 0; g < rooms; g++)
			{
				float x = -hx + half * (2 * g + 1);
				float rise = half * Mathf.Clamp(climate.Pitch(0.6f), 0.45f, 0.8f) * (0.88f + 0.12f * ((g + f.Seed) % 3) / 2);
				highest = Mathf.Max(highest, wall + rise);
				Color front = paint[(g + f.Seed) % paint.Length];
				Box(parts.Walls, x - half, x + half, 0, wall, hz - Front, hz, front, BoxSides.All);
				foreach (int k in new[] { -2, -1, 1, 2 })
				{
					float bx = x + k * half * 0.36f;
					QuadZ(parts.Details, bx - 0.03f, bx + 0.03f, 0, wall - 0.1f, hz + 0.02f, 1, Tone(front, 0.85f));
				}

				Vaults.Z(parts.Roof, x, half, -hz - 0.3f, hz + 0.4f, wall, rise, Green);
				if (g % 2 == 0)
				{
					VaultSolar.Panels(parts.Roof, V(x, wall, 0), Vector3.right, Vector3.forward, half, rise, 2, -hz - 0.1f, hz - 0.6f, 2);
				}

				if (g == (rooms - 1) / 2)
				{
					DoorZ(parts.Details, x, hz + 0.02f, 1.1f, 2.1f, DarkWood);
					FrontStoop(parts.Details, f, x, 1.1f);
				}
				else
				{
					WindowZ(parts.Details, x, 1.5f, hz + 0.02f, 1, 1.2f, 1.1f, White, Glass);
				}

				// Every storey's windows at the back, and the upper storeys' at the front (every face designed)
				for (int s = 0; s < f.Storeys; s++)
				{
					float cy = s == 0 ? Mathf.Max(berm + 0.6f, 1.6f) : 2.6f + (s - 1) * 2.4f + 1.4f;
					WindowZ(parts.Details, x, cy, -hz, -1, 1, 0.8f, LightWood, Glass);
					if (s > 0)
					{
						WindowZ(parts.Details, x, cy, hz + 0.02f, 1, 1.2f, 1.1f, White, Glass);
					}
				}
			}

			for (int s = 0; s < f.Storeys; s++)
			{
				float cy = s == 0 ? Mathf.Max(berm + 0.6f, 1.6f) : 2.6f + (s - 1) * 2.4f + 1.4f;
				foreach (int end in new[] { -1, 1 })
				{
					WindowX(parts.Details, -Front / 2, cy, end * hx, end, 1, 0.8f, LightWood, Glass);
				}
			}

			Berms(parts.Walls, hx, hz, bank, berm);
			return highest + 0.2f;
		}

		/// The turf berms against the back and ends: a sloping wedge along each, and a corner piece where two meet, each one closed solid
		private static void Berms(PrismWriter w, float hx, float hz, float bank, float berm)
		{
			Color turf = Tone(Turf, 1.05f);
			foreach (int end in new[] { -1, 1 })
			{
				UplandSolids.Prism(w, V(end * hx, 0, -hz), V(end * (hx + bank), 0, -hz), V(end * hx, berm, -hz), V(0, 0, 2 * hz), turf);
				UplandSolids.Convex(w, new[]
				{
					new[] { V(end * hx, 0, -hz), V(end * (hx + bank), 0, -hz), V(end * hx, berm, -hz) },
					new[] { V(end * hx, 0, -hz), V(end * hx, 0, -hz - bank), V(end * hx, berm, -hz) },
					new[] { V(end * hx, 0, -hz), V(end * (hx + bank), 0, -hz), V(end * hx, 0, -hz - bank) },
					new[] { V(end * (hx + bank), 0, -hz), V(end * hx, 0, -hz - bank), V(end * hx, berm, -hz) },
				}, turf);
			}

			UplandSolids.Prism(w, V(-hx, 0, -hz), V(-hx, 0, -hz - bank), V(-hx, berm, -hz), V(2 * hx, 0, 0), turf);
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
			// (the solarpunk revision, docs/solarpunk-building-review.md: a white cabin with a window on each side under a planted turf vault,
			// where it was a dark log hut under a turf pitch; Majeric's call, no pitched roofs at all; it keeps its trunk and ladder)
			float y = Leg + 0.16f;
			float eave = y + Room;
			Box(parts.Walls, -hx, hx, y, eave, -hz, hz, White, BoxSides.All);
			float rise = (hx + over) * 0.6f;
			PlantedVaultZ(parts.Roof, 0, hx + over, -hz - over, hz + over, eave, rise);
			QuadZ(parts.Details, -0.5f, 0.5f, y + 0.05f, y + 1.4f, hz + 0.08f, 1, LightWood);
			QuadZ(parts.Details, -0.42f, 0.42f, y + 0.1f, y + 1.3f, hz + 0.12f, 1, Wood);
			WindowX(parts.Details, 0, y + 1.0f, hx, 1, 0.5f, 0.5f, LightWood, Glass);
			WindowX(parts.Details, 0, y + 1.0f, -hx, -1, 0.5f, 0.5f, LightWood, Glass);
			WindowZ(parts.Details, 0, y + 1.0f, -hz, -1, 0.5f, 0.5f, LightWood, Glass);
			Ladder(parts.Details, 0.1f, hz + 0.2f, y, Mathf.Max(0.1f, f.Depth / 2 - hz - 0.25f), DarkWood);
			return eave + rise + 0.1f;
		}
	}

	/// Planted vaults for the forms that had a pitch (the solarpunk revision, docs/solarpunk-building-review.md; Majeric's call, no pitched
	/// roofs at all), as FormKitB.PlantedVaultZ but along either axis and with its springings exact: there cos and sin of pi in floats leave
	/// a hair of height on one side, which after FormMesh.Finish slides the solid by its group's step can weld apart from the underside's
	/// corner and be capped as a sliver (the Long Hall's vault was not manifold for it)
	internal static class Vaults
	{
		/// A vault running along z from z0 to z1 over x from cx - half to cx + half, springing at y and rising rise: one closed solid, its
		/// curve turf, its two ends glass, its underside timber
		public static void Z(PrismWriter w, float cx, float half, float z0, float z1, float y, float rise, Color turf, int segments = 8) =>
			Build(w, V(cx, y, 0), Vector3.right, Vector3.forward, half, rise, z0, z1, turf, segments);

		/// The same running along x from x0 to x1 over z from cz - half to cz + half
		public static void X(PrismWriter w, float cz, float half, float x0, float x1, float y, float rise, Color turf, int segments = 8) =>
			Build(w, V(0, y, cz), Vector3.forward, Vector3.right, half, rise, x0, x1, turf, segments);

		private static void Build(PrismWriter w, Vector3 origin, Vector3 across, Vector3 along, float half, float rise, float t0, float t1, Color turf, int segments)
		{
			Vector3 At(int k, float t)
			{
				bool springing = k == 0 || k == segments;
				float c = k == 0 ? 1 : k == segments ? -1 : Mathf.Cos(Mathf.PI * k / segments);
				float s = springing ? 0 : Mathf.Sin(Mathf.PI * k / segments);
				return origin + across * (c * half) + Vector3.up * (s * rise) + along * t;
			}

			List<Vector3> start = new List<Vector3>(), end = new List<Vector3>();
			FormMesh.Begin(w);
			for (int k = 0; k <= segments; k++)
			{
				start.Add(At(k, t0));
				end.Add(At(k, t1));
				if (k < segments)
				{
					float a = Mathf.PI * (k + 0.5f) / segments;
					Vector3 facing = across * (Mathf.Cos(a) * rise) + Vector3.up * (Mathf.Sin(a) * half);
					FormMesh.Poly(w, new[] { At(k, t1), At(k, t0), At(k + 1, t0), At(k + 1, t1) }, facing, Tone(turf, 0.95f + 0.1f * Hash(k, 7)));
				}
			}

			FormMesh.Poly(w, end, along, Glass);
			FormMesh.Poly(w, start, -along, Glass);
			FormMesh.Poly(w, new[] { At(0, t0), At(segments, t0), At(segments, t1), At(0, t1) }, Vector3.down, LightWood);
			FormMesh.End(w);
		}
	}

	/// Solar on a planted vault, for the forms that had panels on a pitch (the solarpunk revision: visible solar, no pitched roofs)
	internal static class VaultSolar
	{
		/// Panels laid along one facet of a vault like FormKitB.PlantedVaultZ's (its curve of segments facets, facet 0 at the springing on
		/// the across side): origin is the vault's axis at its springing height, across the way its half runs, along the way it runs; count
		/// plates from t0 to t1 along it, each lifted a hair clear of the turf so neither passes through the other
		public static void Panels(PrismWriter w, Vector3 origin, Vector3 across, Vector3 along, float half, float rise, int facet, float t0, float t1, int count, int segments = 8)
		{
			float a1 = Mathf.PI * facet / segments, a2 = Mathf.PI * (facet + 1) / segments;
			Vector3 p1 = origin + across * (Mathf.Cos(a1) * half) + Vector3.up * (Mathf.Sin(a1) * rise);
			Vector3 p2 = origin + across * (Mathf.Cos(a2) * half) + Vector3.up * (Mathf.Sin(a2) * rise);
			Vector3 normal = Vector3.Cross(along, p2 - p1).normalized;
			if (Vector3.Dot(normal, (p1 + p2) / 2 - origin) < 0)
			{
				normal = -normal;
			}

			Vector3 q1 = Vector3.Lerp(p1, p2, 0.1f) + normal * 0.08f, q2 = Vector3.Lerp(p1, p2, 0.9f) + normal * 0.08f;
			float step = (t1 - t0) / Mathf.Max(1, count);
			for (int i = 0; i < count; i++)
			{
				float s0 = t0 + step * i + 0.1f, s1 = t0 + step * (i + 1) - 0.1f;
				FormMesh.Slab(w, new[] { q1 + along * s0, q2 + along * s0, q2 + along * s1, q1 + along * s1 }, normal, 0.05f, Panel, Tone(Panel, 0.7f));
			}
		}
	}

	/// Small closed solids for the upland forms
	internal static class UplandSolids
	{
		/// A triangle a, b, c swept along e: one closed wedge
		public static void Prism(PrismWriter w, Vector3 a, Vector3 b, Vector3 c, Vector3 e, Color colour) =>
			Convex(w, new[]
			{
				new[] { a, b, c }, new[] { a + e, b + e, c + e },
				new[] { a, b, b + e, a + e }, new[] { b, c, c + e, b + e }, new[] { c, a, a + e, c + e },
			}, colour);

		/// A convex solid from its faces, each turned to face away from the middle of all its corners
		public static void Convex(PrismWriter w, Vector3[][] faces, Color colour)
		{
			Vector3 centre = Vector3.zero;
			int corners = 0;
			foreach (Vector3[] face in faces)
			{
				foreach (Vector3 p in face)
				{
					centre += p;
					corners++;
				}
			}

			centre /= corners;
			FormMesh.Begin(w);
			foreach (Vector3[] face in faces)
			{
				Vector3 mid = Vector3.zero;
				foreach (Vector3 p in face)
				{
					mid += p;
				}

				mid /= face.Length;
				Vector3 normal = Vector3.Cross(face[1] - face[0], face[2] - face[0]);
				if (Vector3.Dot(normal, mid - centre) < 0)
				{
					normal = -normal;
				}

				FormMesh.Poly(w, face, normal, colour);
			}

			FormMesh.End(w);
		}
	}
}
