using System.Collections.Generic;
using UnityEngine;

namespace Heliopause.GeometryNodes
{
	/// The round balcony tower's kit of parts (Majeric, 2026-11-03: "take inspiration from one of these buildings and build a new
	/// building... make it modular so that we use batching"), after the city target's pictures 31, 29 and tile 1 of 35: a round core,
	/// stacked floors whose balconies sweep out round it, planted rails, an outside timber stair climbing beside it, a dome or a roof
	/// garden on top. Each part is one graph under Assets/GeometryNodes/Tower Kit, made at one size and scaled by the composer, so a
	/// town of towers is drawn a batch a part. The parts are the city target's common ones (a cylindrical core, stacked platforms,
	/// modular balconies, planting points), so other families can be built from them later
	public static class TowerKit
	{
		public const string Folder = "Tower Kit";

		/// The slabs' top is the floor; the stair's landings stand this far out from the core's face
		public const float Slab = 0.44f, StairOut = 2.4f;

		/// A flight climbs half a storey: its steps, rise and going (HumanScale), and the landings' size
		public static readonly int FlightSteps = HumanScale.Steps(HumanScale.Storey / 2);
		public static float FlightRise => HumanScale.Storey / 2;
		public static float FlightRun => FlightSteps * HumanScale.Tread;
		public const float FlightWidth = 1.1f, LandingWidth = 1.4f, LandingDepth = 2.4f;

		/// A landing's end rail stops short of the side rails, so their corners don't share an edge
		public const float EndRail = LandingDepth - 0.04f;

		/// The dome and the roof garden are made for this core's radius and scaled a little to the tower's
		public const float TopRadius = 3.2f;

		/// The rail runs round a balcony in this many straight lengths
		public const int RailLengths = 16;

		/// The share of a balcony's rail lengths that carry planting
		public const float Planted = 0.6f;

		public static readonly string[] Names =
		{
			"Core", "Slab Cream", "Slab Clay", "Rail", "Rail Planted", "Window", "Door", "Stair Flight", "Stair Landing", "Stair Turn", "Bridge",
			"Dome", "Roof Garden", "Shrub", "Stair Rail",
		};

		public static int Of(string name) => System.Array.IndexOf(Names, name);

		public static string Graph(int part) => $"{Folder}/{Names[part]}";

		public static string Path(int part) => $"Assets/GeometryNodes/{Graph(part)}.asset";
	}

	/// Puts a round balcony tower together from the kit, its stair on +z (the front, towards the way). Seed picks the floors (three to
	/// six), the core's radius, whether the slabs are cream or clay, each floor's balcony (how far it swings out and to which side of
	/// the back), which planted rails it has, the hand the stair turns, and a dome or a roof garden. Returns the height, for the
	/// collider.
	/// Province and climate would plug in here as in VillageComposer: the province picking the slabs' colour and the top, warmth
	/// adding shade (deeper balconies, more planting) and wetness the roof garden; a settlement's layer would set the floors
	public static class BalconyTowerComposer
	{
		public static float Compose(int seed, List<TownPiece> into)
		{
			float R(int salt) => FormKitB.Hash(seed, 1300 + salt);
			int floors = Mathf.Clamp(3 + (int)(R(1) * 4), 3, 6);
			float core = Mathf.Lerp(2.8f, 3.6f, R(2));
			int hand = R(3) < 0.5f ? -1 : 1;
			int slab = TowerKit.Of(R(4) < 0.4f ? "Slab Clay" : "Slab Cream");
			float storey = HumanScale.Storey, top = floors * storey;
			float landing = core + TowerKit.StairOut;

			// The core, windows on every floor in threes (each row turned half a step), the door at the stair's foot, shrubs round it
			into.Add(new TownPiece(TowerKit.Of("Core"), Vector3.zero, 0, new Vector3(core, top, core)));
			for (int j = 0; j < floors; j++)
			{
				for (int k = 0; k < 3; k++)
				{
					float a = 2 * Mathf.PI * (k + (j % 2 == 1 ? 0.5f : 0)) / 3;
					Facing(into, TowerKit.Of("Window"), a, core, (j + 0.5f) * storey, Vector3.one);
				}
			}

			into.Add(new TownPiece(TowerKit.Of("Door"), new Vector3(0, 0, core - 0.05f), 0, Vector3.one));
			for (int k = 0; k < 9; k++)
			{
				float a = Mathf.PI / 2 + Mathf.Lerp(0.7f, 2 * Mathf.PI - 0.7f, k / 8f);
				if (R(40 + k) < 0.75f)
				{
					Facing(into, TowerKit.Of("Shrub"), a, core + 0.6f, 0, Vector3.one * Mathf.Lerp(0.8f, 1.3f, R(50 + k)));
				}
			}

			// Each floor's balcony swings out to the back half, never towards the stair, so its far side clears the landings
			for (int level = 1; level < floors; level++)
			{
				float o = Mathf.Lerp(0.4f, 1.6f, R(10 + level));
				float side = Mathf.Lerp(120, 240, R(20 + level)) * Mathf.Deg2Rad;
				float near = Mathf.Lerp(0.9f, 1.3f, R(30 + level));
				Balcony(into, seed + level * 31, level * storey, o * Mathf.Sin(side), o * Mathf.Cos(side), o + core + near, slab, landing);
				into.Add(new TownPiece(TowerKit.Of("Door"), new Vector3(0, level * storey, core - 0.05f), 0, Vector3.one));
			}

			// The roof: a terrace all round, reached by the stair, and a dome or a garden in it
			Balcony(into, seed + floors * 31, top, 0, 0, core + 1.2f, slab, landing);
			bool dome = R(5) < 0.6f;
			float scale = core / TowerKit.TopRadius;
			into.Add(new TownPiece(TowerKit.Of(dome ? "Dome" : "Roof Garden"), new Vector3(0, top, 0), 0, dome ? Vector3.one * scale : new Vector3(scale, 1, scale)));

			// The stair: a landing at each floor, a flight out to a turn at half a storey, a flight back, and a landing at the roof
			for (int level = 0; level <= floors; level++)
			{
				float y = level * storey;
				Landing(into, hand, y, landing);
				if (level == floors)
				{
					break;
				}

				float back = 90 * (1 - hand), forth = 90 * (1 + hand);
				float turnAt = TowerKit.LandingWidth / 2 + TowerKit.FlightRun + TowerKit.LandingWidth / 2;
				into.Add(new TownPiece(TowerKit.Of("Stair Flight"), new Vector3(hand * TowerKit.LandingWidth / 2, y, landing + 1.8f), back, Vector3.one));
				into.Add(new TownPiece(TowerKit.Of("Stair Turn"), new Vector3(hand * turnAt, y + TowerKit.FlightRise, landing + TowerKit.LandingDepth / 2), back, Vector3.one));
				into.Add(new TownPiece(TowerKit.Of("Stair Flight"), new Vector3(hand * (turnAt - TowerKit.LandingWidth / 2), y + TowerKit.FlightRise, landing + 0.6f), forth, Vector3.one));
			}

			return top + (dome ? 2.9f * scale : 3.5f);
		}

		/// A part on the circle of radius r at angle a (from +x towards +z), facing out
		private static void Facing(List<TownPiece> into, int part, float a, float r, float y, Vector3 scale) =>
			into.Add(new TownPiece(part, new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r), 90 - a * Mathf.Rad2Deg, scale));

		/// A balcony: a slab of radius r centred at (x, z), planted and plain rails round it with a gap where the bridge to the stair
		/// crosses, and the bridge out along +z from its edge to the landing
		private static void Balcony(List<TownPiece> into, int seed, float y, float x, float z, float r, int slab, float landing)
		{
			into.Add(new TownPiece(slab, new Vector3(x, y, z), 0, new Vector3(r, 1, r)));
			float rail = r - 0.15f;
			float length = 2 * rail * Mathf.Tan(Mathf.PI / TowerKit.RailLengths);
			for (int i = 0; i < TowerKit.RailLengths; i++)
			{
				float a = 2 * Mathf.PI * i / TowerKit.RailLengths;
				Vector3 at = new Vector3(x + Mathf.Cos(a) * rail, y, z + Mathf.Sin(a) * rail);
				if (at.z > 0 && Mathf.Abs(at.x) < 0.6f + length / 2)
				{
					continue;
				}

				string part = FormKitB.Hash(seed, 1400 + i) < TowerKit.Planted ? "Rail Planted" : "Rail";
				into.Add(new TownPiece(TowerKit.Of(part), at, 90 - a * Mathf.Rad2Deg, new Vector3(length, 1, 1)));
			}

			float edge = z + Mathf.Sqrt(Mathf.Max(0, r * r - x * x));
			if (landing - edge > 0.05f)
			{
				into.Add(new TownPiece(TowerKit.Of("Bridge"), new Vector3(0, y, edge - 0.1f), 0, new Vector3(1, 1, landing - edge + 0.1f)));
			}
		}

		/// A floor's landing, its open end railed
		private static void Landing(List<TownPiece> into, int hand, float y, float landing)
		{
			into.Add(new TownPiece(TowerKit.Of("Stair Landing"), new Vector3(0, y, landing + TowerKit.LandingDepth / 2), 0, Vector3.one));
			into.Add(new TownPiece(TowerKit.Of("Stair Rail"), new Vector3(-hand * TowerKit.LandingWidth / 2, y, landing + TowerKit.LandingDepth / 2), -90 * hand,
				new Vector3(TowerKit.EndRail, 1, 1)));
		}
	}
}
