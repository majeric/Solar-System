using System.Collections;
using FairWeather;
using UnityEngine;
using Form = FairWeather.Buildings.Form;
using Purpose = FairWeather.Buildings.Purpose;
using Random = System.Random;

namespace HumbleAbode
{
	/// The stewardship posts, still keeping the rewilding going after everyone left: a small white house in Fair
	/// Weather's vernacular (the grammar's single-storey villa: curved, glazed in blue, its roof planted) with a real lamp
	/// over its door, and its kind's equipment beside it: a guyed lattice weather mast with its instruments and a red
	/// aviation light; a seed station's greenhouse dome, seed silos and racks; or a small solar array, three of Fair
	/// Weather's sunflower heads on masts, following the sun and folding shut at night. Built in the post's own frame
	/// (y up, the door facing +z), feet on the read ground, footings sunk into it.
	internal static class LandmarkPosts
	{
		/// The house: a single-storey villa, its footprint's half-length and half-depth (m)
		private const float HouseHalfX = 6, HouseHalfZ = 4.25f;
		/// The lamp under the door's canopy (the grammar's canopy stands 2.85 m up, reaching 1.4 m out)
		private const float LampHeight = 2.62f, LampOut = 0.8f;
		/// The weather mast: its height, the side of its triangular lattice, and its bracing's pitch
		private const float MastHeight = 22, MastSide = 1.0f, MastPitch = 1.4f;
		/// The solar array's flowers: Fair Weather's own petals, scaled from its 1.4 km head to about 16 m
		private const float FlowerScale = 0.011f, FlowerMast = 8.5f;

		private static readonly Color Warm = new(1f, 0.86f, 0.66f);
		private static readonly Color LampGlass = new(1f, 0.95f, 0.85f, 0);
		private static readonly Color BeaconGlass = new(1f, 0.25f, 0.2f, 0);

		public static IEnumerator Build(LandmarkBuilder b, Landmark l)
		{
			LandmarkGround g = l.Ground;
			Random rng = new Random(l.Region * 7919 + 17);
			MeshKit kit = new MeshKit(GroundSpace.Ring);
			MeshKit beacon = new MeshKit(GroundSpace.Ring);

			// The house, its plinth sunk to the lowest ground under it
			float baseY = Footing(g, Vector2.zero, new Vector2(HouseHalfX + 1, HouseHalfZ + 1), 0, out float drop);
			MeshKit house = new MeshKit(GroundSpace.Ring);
			new TownGrammar(house).Build(new Buildings.Building
			{
				form = Form.Villa, purpose = Purpose.Work, length = 2 * HouseHalfX, depth = 2 * HouseHalfZ, floors = 1,
				seed = rng.Next(), plinth = -drop,
			});
			LandmarkShapes.FromGrammar(house, kit, new Vector3(0, baseY, 0), 0, true);
			b.Box(l, new Vector3(0, baseY + Buildings.FloorHeight / 2, 0), Quaternion.identity,
				new Vector3(2 * HouseHalfX, Buildings.FloorHeight, 2 * HouseHalfZ));

			// Its lamp: a glass fitting under the canopy, with a real light under it
			kit.Tint = 0.1f;
			kit.Box(new Vector3(0, baseY + LampHeight, HouseHalfZ + LampOut), Vector3.right * 0.22f, Vector3.up * 0.05f, Vector3.forward * 0.12f,
				LampGlass, true, 0);
			kit.Tint = 0;
			b.Lamp(l, new Vector3(0, baseY + LampHeight - 0.25f, HouseHalfZ + LampOut + 0.2f), Warm, 10, 1.4f);

			// A few bushes on its planted roof
			for (int k = 0; k < 5; k++)
			{
				Vector3 p = new Vector3(((float)rng.NextDouble() - 0.5f) * HouseHalfX * 1.2f, baseY + Buildings.FloorHeight,
					((float)rng.NextDouble() - 0.5f) * HouseHalfZ * 1.1f);
				LandmarkShapes.Bush(kit, p, 0.6f + 0.5f * (float)rng.NextDouble(), TownGrammar.Garden, rng);
			}

			yield return "house";
			IEnumerator equipment = l.Detail switch
			{
				"weather mast" => WeatherMast(b, l, kit, beacon, new Vector2(-15, -4)),
				"seed station" => SeedStation(b, l, kit, rng),
				"solar array" => SolarArray(b, l, kit),
				_ => null,
			};
			while (equipment != null && equipment.MoveNext())
			{
				yield return equipment.Current;
			}
			b.Finish(l, kit, beacon);
			yield return "meshes";
		}

		/// The height to stand a footing on over a rectangle (its highest ground), and how far down it must reach to
		/// meet the lowest (with some to spare)
		private static float Footing(LandmarkGround g, Vector2 centre, Vector2 half, float yaw, out float drop)
		{
			if (!g.Span(centre, half, yaw, out float low, out float high))
			{
				float h = g.Height(centre);
				low = high = float.IsNaN(h) ? 0 : h;
			}

			// Stand it a little above the middle of the slope: its plinth shows a little on the low side, and on the
			// high side the ground comes up its plinth, not its walls
			float at = Mathf.Min(high, (low + high) / 2 + 0.15f);
			drop = at - low + 0.6f;
			return at;
		}

		private static float GroundAt(LandmarkGround g, Vector2 p)
		{
			float h = g.Height(p);
			return float.IsNaN(h) ? 0 : h;
		}

		// ------------------------------------------------------------------------------------------------------------

		/// A guyed lattice mast: three legs braced in zigzags, three pairs of guys to sunk anchors, an anemometer and a
		/// vane on a crossarm at the top, instruments and a panel on the way up, a red aviation light on the tip, and a
		/// louvred screen and a rain gauge on the ground beside it
		private static IEnumerator WeatherMast(LandmarkBuilder b, Landmark l, MeshKit kit, MeshKit beacon, Vector2 at)
		{
			LandmarkGround g = l.Ground;
			float foot = Footing(g, at, new Vector2(1.2f, 1.2f), 0, out float drop);
			Vector3 c = new Vector3(at.x, foot, at.y);
			LandmarkShapes.Block(kit, c + Vector3.up * (0.25f - (drop + 0.25f) / 2), Vector3.right * 1.2f, Vector3.up * ((drop + 0.25f) / 2),
				Vector3.forward * 1.2f, LandmarkShapes.Concrete, LandmarkShapes.Concrete);
			float baseY = foot + 0.25f;
			Vector3[] legs = new Vector3[3];
			for (int i = 0; i < 3; i++)
			{
				float a = (90 + 120 * i) * Mathf.Deg2Rad;
				legs[i] = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (MastSide / Mathf.Sqrt(3));
			}

			for (int i = 0; i < 3; i++)
			{
				LandmarkShapes.Beam(kit, c + legs[i] + Vector3.up * 0.25f, c + legs[i] + Vector3.up * (MastHeight + 0.25f), 0.09f, LandmarkShapes.Lattice);
			}
			int levels = Mathf.RoundToInt(MastHeight / MastPitch);
			for (int k = 0; k <= levels; k++)
			{
				float y0 = baseY + MastHeight * k / levels;
				float y1 = baseY + MastHeight * (k + 1) / levels;
				for (int i = 0; i < 3; i++)
				{
					int n = (i + 1) % 3;
					LandmarkShapes.Beam(kit, c + legs[i] + Vector3.up * (y0 - foot), c + legs[n] + Vector3.up * (y0 - foot), 0.05f, LandmarkShapes.Lattice);
					if (k < levels)
					{
						LandmarkShapes.Beam(kit, c + legs[i] + Vector3.up * (y0 - foot), c + legs[n] + Vector3.up * (y1 - foot), 0.04f, LandmarkShapes.Lattice);
					}
				}
			}

			yield return "lattice";
			Vector3 top = c + Vector3.up * (MastHeight + 0.25f);
			b.Box(l, c + Vector3.up * (0.25f + MastHeight / 2 - drop / 2), Quaternion.identity, new Vector3(1.1f, MastHeight + drop, 1.1f));

			// Guys, from two heights to three anchors
			for (int i = 0; i < 3; i++)
			{
				float a = (150 + 120 * i) * Mathf.Deg2Rad;
				Vector2 p = at + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 12;
				float ay = GroundAt(g, p);
				Vector3 anchor = new Vector3(p.x, ay, p.y);
				LandmarkShapes.Block(kit, anchor, Vector3.right * 0.4f, Vector3.up * 0.4f, Vector3.forward * 0.4f, LandmarkShapes.Concrete, LandmarkShapes.Concrete);
				foreach (float h in new[] { 0.55f, 0.92f })
				{
					LandmarkShapes.Beam(kit, anchor + Vector3.up * 0.35f, c + Vector3.up * (0.25f + MastHeight * h), 0.03f, TownGrammar.Slate);
				}
			}

			// The tip: a pole, a crossarm with cups on one end and a vane on the other, the aviation light on top
			LandmarkShapes.Cylinder(kit, top, Vector3.up, 0.07f, 0.06f, 2.0f, 6, LandmarkShapes.Lattice);
			Vector3 arm = top + Vector3.up * 1.3f;
			LandmarkShapes.Beam(kit, arm - Vector3.right * 0.9f, arm + Vector3.right * 0.9f, 0.05f, LandmarkShapes.Lattice);
			Vector3 cups = arm + Vector3.right * 0.9f;
			LandmarkShapes.Cylinder(kit, cups, Vector3.up, 0.025f, 0.025f, 0.35f, 5, TownGrammar.Slate);
			for (int k = 0; k < 3; k++)
			{
				float a = k * 120 * Mathf.Deg2Rad;
				Vector3 d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
				LandmarkShapes.Beam(kit, cups + Vector3.up * 0.3f, cups + Vector3.up * 0.3f + d * 0.3f, 0.02f, TownGrammar.Slate);
				kit.Box(cups + Vector3.up * 0.3f + d * 0.33f, d * 0.05f, Vector3.up * 0.05f, Vector3.Cross(Vector3.up, d) * 0.05f, TownGrammar.White);
			}

			Vector3 vane = arm - Vector3.right * 0.9f + Vector3.up * 0.25f;
			LandmarkShapes.Cylinder(kit, vane - Vector3.up * 0.25f, Vector3.up, 0.02f, 0.02f, 0.25f, 5, TownGrammar.Slate);
			LandmarkShapes.Beam(kit, vane - Vector3.forward * 0.35f, vane + Vector3.forward * 0.35f, 0.025f, TownGrammar.Slate);
			// The vane's tail, a fin seen from either side
			Vector3 tail0 = vane - Vector3.forward * 0.35f;
			Vector3 tail1 = vane - Vector3.forward * 0.6f + Vector3.up * 0.18f;
			Vector3 tail2 = vane - Vector3.forward * 0.6f - Vector3.up * 0.12f;
			kit.Triangle(tail0, tail1, tail2, Vector3.right, TownGrammar.White);
			kit.Triangle(tail0, tail1, tail2, -Vector3.right, TownGrammar.White);

			Vector3 light = top + Vector3.up * 2.12f;
			beacon.Box(light, Vector3.right * 0.12f, Vector3.up * 0.1f, Vector3.forward * 0.12f, BeaconGlass, true, 0);
			b.Lamp(l, light + Vector3.up * 0.15f, new Color(1f, 0.1f, 0.05f), 9, 1.6f, true);

			// On the way up: a sensor box out on a boom, and a small panel to the sky
			Vector3 boomAt = c + Vector3.up * 10.5f;
			LandmarkShapes.Beam(kit, boomAt, boomAt + Vector3.right * 1.6f, 0.06f, LandmarkShapes.Lattice);
			kit.Box(boomAt + Vector3.right * 1.7f - Vector3.up * 0.15f, Vector3.right * 0.18f, Vector3.up * 0.25f, Vector3.forward * 0.18f, TownGrammar.White);
			Vector3 panel = c + Vector3.up * 4.5f + Vector3.forward * 0.9f;
			Quaternion tilt = Quaternion.AngleAxis(-40, Vector3.right);
			kit.Box(panel, Vector3.right * 0.6f, tilt * Vector3.up * 0.03f, tilt * Vector3.forward * 0.4f, TownGrammar.DarkGlass);

			// On the ground: a louvred screen on legs, and a rain gauge
			Vector2 screen = at + new Vector2(4.5f, 3.5f);
			float sy = GroundAt(g, screen);
			Vector3 s = new Vector3(screen.x, sy, screen.y);
			for (int i = -1; i <= 1; i += 2)
			{
				for (int j = -1; j <= 1; j += 2)
				{
					LandmarkShapes.Beam(kit, s + new Vector3(i * 0.3f, -0.3f, j * 0.25f), s + new Vector3(i * 0.3f, 1.1f, j * 0.25f), 0.05f, TownGrammar.White);
				}
			}

			kit.Box(s + Vector3.up * 1.4f, Vector3.right * 0.38f, Vector3.up * 0.32f, Vector3.forward * 0.32f, TownGrammar.White);
			kit.Box(s + Vector3.up * 1.76f, Vector3.right * 0.46f, Vector3.up * 0.04f, Vector3.forward * 0.4f, TownGrammar.White);
			for (int k = 0; k < 4; k++)
			{
				kit.Box(s + new Vector3(0, 1.2f + k * 0.14f, 0.33f), Vector3.right * 0.36f, Vector3.up * 0.015f, Vector3.forward * 0.02f, TownGrammar.Metal);
			}

			Vector2 gauge = at + new Vector2(6.5f, 1.2f);
			float gy = GroundAt(g, gauge);
			LandmarkShapes.Cylinder(kit, new Vector3(gauge.x, gy - 0.3f, gauge.y), Vector3.up, 0.05f, 0.05f, 1.2f, 6, TownGrammar.Metal);
			LandmarkShapes.Cylinder(kit, new Vector3(gauge.x, gy + 0.9f, gauge.y), Vector3.up, 0.11f, 0.11f, 0.35f, 8, TownGrammar.White, TownGrammar.Dark);
			yield return "instruments";
		}

		// ------------------------------------------------------------------------------------------------------------

		/// A seed station: the grammar's glass dome (a greenhouse for the seedlings), two seed silos, and seed racks
		/// under a planted canopy
		private static IEnumerator SeedStation(LandmarkBuilder b, Landmark l, MeshKit kit, Random rng)
		{
			LandmarkGround g = l.Ground;
			// The dome, its door towards the house
			Vector2 domeAt = new Vector2(13, -1);
			const float domeR = 5;
			float dy = Footing(g, domeAt, new Vector2(domeR + 0.5f, domeR + 0.5f), 0, out float drop);
			MeshKit dome = new MeshKit(GroundSpace.Ring);
			new TownGrammar(dome).Build(new Buildings.Building
			{
				form = Form.Dome, purpose = Purpose.Work, length = 2 * domeR, depth = 2 * domeR, floors = 1, seed = rng.Next(), plinth = -drop,
			});
			LandmarkShapes.FromGrammar(dome, kit, new Vector3(domeAt.x, dy, domeAt.y), -90, true);
			b.Box(l, new Vector3(domeAt.x, dy + 3, domeAt.y), Quaternion.identity, new Vector3(2 * domeR, 6, 2 * domeR));
			yield return "dome";

			// Silos
			for (int k = 0; k < 2; k++)
			{
				Vector2 at = new Vector2(-12.5f, -8 - k * 4.2f);
				float sy = Footing(g, at, new Vector2(1.8f, 1.8f), 0, out float sd);
				MeshKit silo = new MeshKit(GroundSpace.Ring);
				new TownGrammar(silo).Build(new Buildings.Building
				{
					form = Form.Silo, length = 3.2f, depth = 3.2f, height = 7 + k, seed = rng.Next(), plinth = -sd,
				});
				LandmarkShapes.FromGrammar(silo, kit, new Vector3(at.x, sy, at.y), 0, true);
				b.Box(l, new Vector3(at.x, sy + (7 + k) / 2f, at.y), Quaternion.identity, new Vector3(3.2f, 7 + k, 3.2f));
			}

			// Seed racks under a canopy: four posts, a white slab roof planted on top, two racks of trays
			Vector2 rack = new Vector2(-12.5f, 3.5f);
			float ry = Footing(g, rack, new Vector2(3, 2), 0, out float rd);
			Vector3 r = new Vector3(rack.x, ry, rack.y);
			LandmarkShapes.Block(kit, r - Vector3.up * (rd / 2 - 0.1f), Vector3.right * 3.2f, Vector3.up * (rd / 2 + 0.1f), Vector3.forward * 2.2f,
				LandmarkShapes.Concrete, LandmarkShapes.Concrete);
			for (int i = -1; i <= 1; i += 2)
			{
				for (int j = -1; j <= 1; j += 2)
				{
					LandmarkShapes.Cylinder(kit, r + new Vector3(i * 2.9f, 0, j * 1.9f), Vector3.up, 0.09f, 0.09f, 2.9f, 6, TownGrammar.White);
				}
			}

			LandmarkShapes.Block(kit, r + Vector3.up * 3.0f, Vector3.right * 3.3f, Vector3.up * 0.15f, Vector3.forward * 2.3f, TownGrammar.White,
				TownGrammar.Garden, true);
			for (int k = 0; k < 4; k++)
			{
				LandmarkShapes.Bush(kit, r + new Vector3(-2.4f + k * 1.6f, 3.15f, ((float)rng.NextDouble() - 0.5f) * 2), 0.5f, TownGrammar.Garden, rng);
			}

			Color[] trays = new[] { new Color(0.55f, 0.42f, 0.28f), new Color(0.47f, 0.60f, 0.30f), new Color(0.62f, 0.52f, 0.33f), new Color(0.38f, 0.52f, 0.26f) };
			for (int side = -1; side <= 1; side += 2)
			{
				float z = side * 0.9f;
				for (int i = -1; i <= 1; i += 2)
				{
					LandmarkShapes.Beam(kit, r + new Vector3(i * 2.2f, 0.1f, z), r + new Vector3(i * 2.2f, 2.1f, z), 0.06f, TownGrammar.Metal);
				}

				for (int shelf = 0; shelf < 4; shelf++)
				{
					float y = 0.4f + shelf * 0.5f;
					kit.Box(r + new Vector3(0, y, z), Vector3.right * 2.25f, Vector3.up * 0.025f, Vector3.forward * 0.3f, TownGrammar.Metal);
					for (int t = 0; t < 5; t++)
					{
						kit.Box(r + new Vector3(-1.8f + t * 0.9f, y + 0.1f, z), Vector3.right * 0.38f, Vector3.up * 0.07f, Vector3.forward * 0.26f,
							trays[rng.Next(trays.Length)], false);
					}
				}

				b.Box(l, r + new Vector3(0, 1.1f, z), Quaternion.identity, new Vector3(4.6f, 2.2f, 0.6f));
			}

			yield return "silos and racks";
		}

		// ------------------------------------------------------------------------------------------------------------

		/// A small solar array: three of Fair Weather's sunflower heads, scaled down, on white masts behind the house,
		/// and the inverter cabinet they feed
		private static IEnumerator SolarArray(LandmarkBuilder b, Landmark l, MeshKit kit)
		{
			LandmarkGround g = l.Ground;
			for (int k = -1; k <= 1; k++)
			{
				Vector2 at = new Vector2(k * 18, -20);
				float foot = Footing(g, at, new Vector2(0.9f, 0.9f), 0, out float drop);
				Vector3 c = new Vector3(at.x, foot, at.y);
				LandmarkShapes.Block(kit, c + Vector3.up * (0.2f - (drop + 0.2f) / 2), Vector3.right * 0.9f, Vector3.up * ((drop + 0.2f) / 2),
					Vector3.forward * 0.9f, LandmarkShapes.Concrete, LandmarkShapes.Concrete);
				LandmarkShapes.Cylinder(kit, c + Vector3.up * 0.2f, Vector3.up, 0.34f, 0.24f, FlowerMast, 10, TownGrammar.White);
				LandmarkShapes.Cylinder(kit, c + Vector3.up * (FlowerMast + 0.1f), Vector3.up, 0.36f, 0.36f, 0.35f, 10, TownGrammar.White);
				b.Box(l, c + Vector3.up * (FlowerMast / 2), Quaternion.identity, new Vector3(0.7f, FlowerMast, 0.7f));

				Transform mount = new GameObject("Flower Mount").transform;
				mount.SetParent(l.Root.transform, false);
				mount.localPosition = c + Vector3.up * (FlowerMast + 0.45f);
				Transform scaled = new GameObject("Flower").transform;
				scaled.SetParent(mount, false);
				scaled.localScale = Vector3.one * FlowerScale;
				SolarFlower flower = new SolarFlower(scaled, "Flower Head", 360, 16, 70, 720, 70, b.SolarFrame, b.SolarPanel);
				l.Flowers.Add(new LandmarkFlower { Flower = flower, Mount = mount, Boom = 360 * FlowerScale });
				yield return "flower";
			}

			// The inverter cabinet by the house's side
			Vector2 cab = new Vector2(-9, -2);
			float cy = Footing(g, cab, new Vector2(1, 0.6f), 0, out float cd);
			Vector3 p = new Vector3(cab.x, cy, cab.y);
			LandmarkShapes.Block(kit, p + Vector3.up * (0.9f - cd / 2), Vector3.right * 0.9f, Vector3.up * (0.9f + cd / 2), Vector3.forward * 0.5f,
				TownGrammar.White, TownGrammar.Garden);
			kit.Box(p + new Vector3(0, 1.1f, 0.51f), Vector3.right * 0.6f, Vector3.up * 0.4f, Vector3.forward * 0.01f, TownGrammar.DarkGlass);
			b.Box(l, p + Vector3.up * 0.9f, Quaternion.identity, new Vector3(1.8f, 1.8f, 1));
		}
	}
}
