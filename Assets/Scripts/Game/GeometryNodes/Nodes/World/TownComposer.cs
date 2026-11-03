using System.Collections.Generic;
using UnityEngine;

namespace Heliopause.GeometryNodes
{
	/// One part of a building, placed in the building's own space
	public readonly struct TownPiece
	{
		public readonly int Part;
		public readonly Vector3 At;
		public readonly float Turn;
		public readonly Vector3 Scale;

		public TownPiece(int part, Vector3 at, float turn, Vector3 scale)
		{
			Part = part;
			At = at;
			Turn = turn;
			Scale = scale;
		}

		public Matrix4x4 Local => Matrix4x4.TRS(At, Quaternion.Euler(0, Turn, 0), Scale);
	}

	/// Puts buildings together from the kit, front on +z, standing on y = 0 inside Width by Depth. A province's tradition is in how the
	/// parts are massed, so its plans are here and its look is the kit's: Dryfield's houses turn in on a court, its plan growing with
	/// the plot from a block with a roof terrace to an open court to a closed one; Saltmere's stand in a row of gabled bows, or
	/// out on a deck. Seed picks among a plan's fittings and which way round it is. Returns the height, for the collider
	public static class TownComposer
	{
		private const float Plinth = 3;

		private static readonly int BandStraight = TownKit.Of("Band Straight"), BandCorner = TownKit.Of("Band Corner"), WashStraight = TownKit.Of("Wash Straight"), WashCorner = TownKit.Of("Wash Corner");
		private static readonly int WallStraight = TownKit.Of("Wall Straight"), WallCorner = TownKit.Of("Wall Corner"), RimStraight = TownKit.Of("Rim Straight"), RimCorner = TownKit.Of("Rim Corner");
		private static readonly int RailStraight = TownKit.Of("Rail Straight"), RailCorner = TownKit.Of("Rail Corner"), Tray = TownKit.Of("Roof Tray"), ShrubRound = TownKit.Of("Shrub Round"), ShrubTall = TownKit.Of("Shrub Tall");
		private static readonly int Slit = TownKit.Of("Slit Window"), Door = TownKit.Of("Arch Door"), Bed = TownKit.Of("Foot Bed"), Dome = TownKit.Of("Dome"), Foot = TownKit.Of("Plinth"), Tree = TownKit.Of("Court Tree");
		private static readonly int WindTower = TownKit.Of("Wind Tower"), WindHead = TownKit.Of("Wind Head"), Pool = TownKit.Of("Court Pool");
		private static readonly int Gable = TownKit.Of("Bell Gable"), WashGable = TownKit.Of("Wash Gable"), Pier = TownKit.Of("Pier"), Floor = TownKit.Of("Deck Floor"), Vault = TownKit.Of("Boat Vault"), Stair = TownKit.Of("Deck Stair");

		public static float Compose(string form, float width, float depth, int storeys, int seed, List<TownPiece> into)
		{
			into.Add(new TownPiece(Foot, Vector3.zero, 0, new Vector3(width - 0.2f, Plinth, depth - 0.2f)));
			switch (form)
			{
				case "Courtyard House":
					return width <= 10 ? CourtBlock(width, depth, seed, into) : width <= 14 ? OpenCourt(width, depth, storeys, seed, into) : ClosedCourt(width, depth, storeys, seed, into);
				case "Canal Row":
					return Row(width, depth, storeys, seed, into);
				default:
					return StiltHouse(width, depth, storeys, seed, into);
			}
		}

		// ---- the shared pieces of composing

		/// A rounded outline of straights and corners at a height, either way round: a corner's size scales its straights' depth to match
		private static void Outline(List<TownPiece> into, int straight, int corner, float cx, float cz, float hx, float hz, float round, float y)
		{
			float s = round / TownKit.CornerRadius;
			float[] half = { hx, hz, hx, hz };
			float[] other = { hz, hx, hz, hx };
			for (int side = 0; side < 4; side++)
			{
				float turn = side * 90;
				Quaternion q = Quaternion.Euler(0, turn, 0);
				Vector3 c = new Vector3(cx, y, cz);
				float length = 2 * (half[side] - round);
				if (length > 0.01f)
				{
					into.Add(new TownPiece(straight, c + q * new Vector3(0, 0, other[side]), turn, new Vector3(length, 1, s)));
				}

				into.Add(new TownPiece(corner, c + q * new Vector3(half[side] - round, 0, other[side] - round), turn, new Vector3(s, 1, s)));
			}
		}

		/// A block of storeys with a rim and a planted tray on top; returns the top
		private static float Block(List<TownPiece> into, int straight, int corner, float cx, float cz, float hx, float hz, float round, float y, int storeys)
		{
			for (int f = 0; f < storeys; f++)
			{
				Outline(into, straight, corner, cx, cz, hx, hz, round, y + f * TownKit.Storey);
			}

			float top = y + storeys * TownKit.Storey;
			Outline(into, RimStraight, RimCorner, cx, cz, hx, hz, round, top);
			top += TownKit.RimHeight;
			into.Add(new TownPiece(Tray, new Vector3(cx, top + 0.03f, cz), 0, new Vector3(2 * hx - 0.2f, 1, 2 * hz - 0.2f)));
			return top;
		}

		/// A shrub on a roof or a bed
		private static void Plant(List<TownPiece> into, float x, float y, float z, int number, int seed)
		{
			float size = 0.42f + 0.34f * FormKitB.Hash(seed, number);
			into.Add(new TownPiece((number + seed) % 3 == 0 ? ShrubTall : ShrubRound, new Vector3(x, y, z), 60 * number, Vector3.one * size));
		}

		/// Shrubs along a line
		private static void Plants(List<TownPiece> into, Vector3 from, Vector3 to, float spacing, int seed)
		{
			int count = Mathf.Max(1, Mathf.RoundToInt((to - from).magnitude / spacing));
			for (int k = 0; k < count; k++)
			{
				Vector3 p = Vector3.Lerp(from, to, (k + 0.5f) / count);
				Plant(into, p.x, p.y, p.z, k + 1, seed);
			}
		}

		/// A round wind catcher on a roof, taller than what's round it
		private static float WindCatcher(List<TownPiece> into, float x, float z, float radius, float roof, float over)
		{
			float height = over + radius * 2.4f - roof;
			into.Add(new TownPiece(WindTower, new Vector3(x, roof, z), 0, new Vector3(radius, height, radius)));
			into.Add(new TownPiece(WindHead, new Vector3(x, roof + height, z), 0, Vector3.one * radius));
			return roof + height + radius * 2.2f;
		}

		// ---- Dryfield

		/// A small house on a small plot: one thick white block, planted on top, a dome or a wind catcher
		private static float CourtBlock(float width, float depth, int seed, List<TownPiece> into)
		{
			int flip = seed % 2 == 0 ? 1 : -1;
			float hx = width / 2 - 0.35f, hz = depth / 2 - 0.35f;
			float top = Block(into, WallStraight, WallCorner, 0, 0, hx, hz, Mathf.Min(hx, hz) * 0.42f, 0, 1);
			Plants(into, new Vector3(-hx * 0.7f, top, hz * 0.6f), new Vector3(hx * 0.7f, top, hz * 0.6f), 1.5f, seed);
			float reach = top;
			if (seed % 2 == 0)
			{
				into.Add(new TownPiece(Dome, new Vector3(-flip * hx * 0.3f, top, -hz * 0.15f), 0, Vector3.one * (hx * 0.46f)));
			}

			reach = Mathf.Max(reach, WindCatcher(into, flip * hx * 0.5f, -hz * 0.45f, 0.62f, top, top));
			Front(into, -flip * hx * 0.3f, hx, hz, seed);
			return reach;
		}

		/// A middling house: a back range and two wings round a court open to a low garden wall, the rooms looking in
		private static float OpenCourt(float width, float depth, int storeys, int seed, List<TownPiece> into)
		{
			int flip = seed % 2 == 0 ? 1 : -1;
			float hx = width / 2 - 0.35f, hz = depth / 2 - 0.35f;
			float range = Mathf.Min(2.4f, depth * 0.22f), wing = Mathf.Min(1.9f, width * 0.15f);
			float back = -hz + range;
			float top = Block(into, BandStraight, BandCorner, 0, back, hx, range, 1.2f, 0, 1);
			foreach (int side in new[] { -1, 1 })
			{
				Block(into, WallStraight, WallCorner, side * (hx - wing), 0.2f, wing, hz - range - 0.4f, wing * 0.8f, 0, 1);
				Plants(into, new Vector3(side * (hx - wing), top, -hz * 0.1f), new Vector3(side * (hx - wing), top, hz * 0.6f), 1.6f, seed + side);
			}

			// The low garden wall across the front, with its gate
			float gap = 1.1f;
			foreach (int side in new[] { -1, 1 })
			{
				float x = side * (gap + hx) / 2;
				into.Add(new TownPiece(WallStraight, new Vector3(x, 0, hz), 0, new Vector3(hx - gap, 0.42f, 1)));
				into.Add(new TownPiece(Bed, new Vector3(x, 0, hz - 0.6f), 180, new Vector3(hx - gap - 1, 1, 1)));
			}

			into.Add(new TownPiece(Tree, new Vector3(flip * hx * 0.25f, 0, hz * 0.1f), 30 * seed, Vector3.one * Mathf.Clamp(width * 0.34f, 3, 5)));
			into.Add(new TownPiece(Pool, new Vector3(-flip * hx * 0.2f, 0, hz * 0.05f), 0, new Vector3(hx * 0.5f, 1, hz * 0.4f)));
			into.Add(new TownPiece(Door, new Vector3(0, TownKit.RimHeight, back + range + 0.3f), 0, Vector3.one));
			float high = top;
			if (storeys > 1)
			{
				high = Block(into, BandStraight, BandCorner, -flip * hx * 0.3f, back - 0.2f, hx * 0.5f, range * 0.7f, 1, top, 1);
				Plants(into, new Vector3(flip * hx * 0.1f, top, back), new Vector3(flip * hx * 0.8f, top, back), 1.4f, seed);
			}

			return Mathf.Max(high, WindCatcher(into, flip * hx * 0.72f, back, 0.72f, top, high));
		}

		/// A large house: four ranges closed round a court, thick white outside and glass to the court, its upper storey at the back
		private static float ClosedCourt(float width, float depth, int storeys, int seed, List<TownPiece> into)
		{
			int flip = seed % 2 == 0 ? 1 : -1;
			float hx = width / 2 - 0.35f, hz = depth / 2 - 0.35f;
			float range = Mathf.Min(2.6f, depth * 0.2f);
			float top = Block(into, BandStraight, BandCorner, 0, -hz + range, hx, range, 1.4f, 0, 1);
			Block(into, WallStraight, WallCorner, 0, hz - range, hx, range, 1.4f, 0, 1);
			foreach (int side in new[] { -1, 1 })
			{
				float x = side * (hx - range * 0.8f);
				Block(into, WallStraight, WallCorner, x, 0, range * 0.8f, hz - range, 0.3f, 0, 1);
				Plants(into, new Vector3(x, top, -hz * 0.4f), new Vector3(x, top, hz * 0.4f), 1.8f, seed + side);
				for (int k = -1; k <= 1; k += 2)
				{
					into.Add(new TownPiece(Slit, new Vector3(side * hx, HumanScale.Sill, k * hz * 0.3f), side * 90, Vector3.one));
				}
			}

			Plants(into, new Vector3(-hx * 0.7f, top, hz - range), new Vector3(hx * 0.7f, top, hz - range), 1.8f, seed);
			into.Add(new TownPiece(Tree, new Vector3(flip * hx * 0.18f, 0, 0), 30 * seed, Vector3.one * Mathf.Clamp(width * 0.26f, 3, 5.5f)));
			into.Add(new TownPiece(Pool, new Vector3(-flip * hx * 0.2f, 0, 0), 0, new Vector3(hx * 0.5f, 1, hz * 0.36f)));
			into.Add(new TownPiece(Dome, new Vector3(-flip * hx * 0.66f, top, hz - range), 0, Vector3.one * (range * 0.8f)));
			float high = top;
			if (storeys > 1)
			{
				high = Block(into, BandStraight, BandCorner, -flip * hx * 0.25f, -hz + range, hx * 0.56f, range * 0.72f, 1, top, storeys - 1);
			}

			float reach = WindCatcher(into, flip * hx * 0.72f, -hz + range, 0.85f, top, high);
			Front(into, 0, hx, hz, seed);
			return Mathf.Max(high, reach);
		}

		/// The arched door, slits of glass to the street, beds along the foot
		private static void Front(List<TownPiece> into, float door, float hx, float hz, int seed)
		{
			into.Add(new TownPiece(Door, new Vector3(door, TownKit.RimHeight - 0.1f, hz + 0.16f), 0, Vector3.one));
			float clear = 1.5f;
			for (float x = -hx * 0.72f; x < hx * 0.72f; x += 2)
			{
				if (Mathf.Abs(x - door) > clear)
				{
					into.Add(new TownPiece(Slit, new Vector3(x, HumanScale.Sill, hz + 0.03f), 0, Vector3.one));
					into.Add(new TownPiece(Bed, new Vector3(x, 0, hz + 0.02f), 0, Vector3.one * 1.1f));
				}
			}
		}

		// ---- Saltmere

		/// A row of narrow houses: each front a soft bow of slab and glass, its top storey drawn back onto a planted balcony under its
		/// own bell gable, heights differing as a canal front's do. Only the fronts are bowed: the back is one long wall
		private static float Row(float width, float depth, int storeys, int seed, List<TownPiece> into)
		{
			int bays = Mathf.Clamp(Mathf.RoundToInt(width / 4.4f), 1, 6);
			float half = width / bays / 2;
			float hz = depth / 2 - 0.3f;
			float highest = 0;
			float round = Mathf.Min(half * 0.7f, 1.6f);
			float s = round / TownKit.CornerRadius;
			for (int b = 0; b < bays; b++)
			{
				float x = -width / 2 + half * (2 * b + 1);
				int salt = 7 * b + seed;
				bool wash = (b + seed) % 3 == 1;
				int straight = wash ? WashStraight : BandStraight, corner = wash ? WashCorner : BandCorner;
				int floors = Mathf.Max(1, storeys - (FormKitB.Hash(seed + 1, salt) > 0.55f ? 0 : 1));
				float gableRise = half * (1.5f + 0.6f * FormKitB.Hash(seed + 2, salt));
				for (int f = 0; f <= floors; f++)
				{
					float y = f * TownKit.Storey;
					int along = f == floors ? RimStraight : straight, turn = f == floors ? RimCorner : corner;
					float front = f == floors - 1 && floors > 1 ? hz - 1.4f : hz;
					if (f == floors)
					{
						front = floors > 1 ? hz - 1.4f : hz;
					}

					BowFront(into, along, turn, x, half, front, round, s, y);
					if (f == floors - 1 && floors > 1)
					{
						BowFront(into, RimStraight, RimCorner, x, half, hz, round, s, y);
						into.Add(new TownPiece(Tray, new Vector3(x, y + TownKit.RimHeight + 0.03f, hz - 0.9f), 0, new Vector3(2 * half - 0.5f, 1, 1.6f)));
						Plants(into, new Vector3(x - half * 0.7f, y + TownKit.RimHeight, hz - 0.5f), new Vector3(x + half * 0.7f, y + TownKit.RimHeight, hz - 0.5f), 1.3f, salt);
					}

					// The long back, this bay's length of it
					into.Add(new TownPiece(along, new Vector3(x, y, -hz), 180, new Vector3(2 * half, 1, 1)));
				}

				float top = floors * TownKit.Storey + TownKit.RimHeight;
				into.Add(new TownPiece(Tray, new Vector3(x, top + 0.03f, -0.4f), 0, new Vector3(2 * half - 0.4f, 1, 2 * hz - 1.6f)));
				into.Add(new TownPiece(wash ? WashGable : Gable, new Vector3(x, top - 0.1f, (floors > 1 ? hz - 1.4f : hz) - 0.1f), 0, new Vector3(half * 0.92f, gableRise / 1.8f, 1)));
				Plants(into, new Vector3(x - half * 0.5f, top, -hz * 0.5f), new Vector3(x + half * 0.5f, top, -hz * 0.5f), 1.6f, salt);
				into.Add(new TownPiece(Door, new Vector3(x, TownKit.RimHeight - 0.15f, hz + 0.32f), 0, Vector3.one * 0.9f));
				highest = Mathf.Max(highest, top + gableRise);

				// The ends of the row, as high as the bays they close
				foreach (int side in new[] { -1, 1 })
				{
					if (b == (side < 0 ? 0 : bays - 1))
					{
						float length = 2 * hz - 2 * round - (floors > 1 ? 1.4f : 0);
						for (int f = 0; f <= floors; f++)
						{
							int along = f == floors ? RimStraight : wash ? WashStraight : BandStraight;
							into.Add(new TownPiece(along, new Vector3(side * width / 2, f * TownKit.Storey, -(floors > 1 ? 0.7f : 0)), side * 90, new Vector3(length, 1, s)));
						}
					}
				}
			}

			return highest;
		}

		/// A bay's bow: a corner each side of a straight
		private static void BowFront(List<TownPiece> into, int straight, int corner, float x, float half, float front, float round, float s, float y)
		{
			float length = 2 * (half - round);
			if (length > 0.01f)
			{
				into.Add(new TownPiece(straight, new Vector3(x, y, front), 0, new Vector3(length, 1, s)));
			}

			into.Add(new TownPiece(corner, new Vector3(x + half - round, y, front - round), 0, new Vector3(s, 1, s)));
			into.Add(new TownPiece(corner, new Vector3(x - half + round, y, front - round), 270, new Vector3(s, 1, s)));
		}

		/// A round pavilion and a boat bay's planted vault on a soft oval deck on piers, with a stair down
		private static float StiltHouse(float width, float depth, int storeys, int seed, List<TownPiece> into)
		{
			const float Deck = TownKit.StiltDeck;
			int flip = seed % 2 == 0 ? 1 : -1;
			float hx = width / 2 - 0.35f, hz = depth / 2 - 0.35f - TownKit.StairReach;
			float round = Mathf.Min(hx, hz) * 0.9f;
			for (int k = 0; k < 10; k++)
			{
				float a = k * Mathf.PI / 5;
				into.Add(new TownPiece(Pier, new Vector3(Mathf.Cos(a) * (hx - 1), 0, Mathf.Sin(a) * (hz - 1)), 0, new Vector3(1, Deck, 1)));
			}

			Outline(into, RimStraight, RimCorner, 0, 0, hx, hz, round, Deck - TownKit.RimHeight);
			into.Add(new TownPiece(Floor, new Vector3(0, Deck + 0.02f, 0), 0, new Vector3(2 * hx - 0.1f, 1, 2 * hz - 0.1f)));
			Outline(into, RailStraight, RailCorner, 0, 0, hx - 0.1f, hz - 0.1f, round - 0.1f, Deck);

			float px = -flip * hx * 0.2f, pz = -hz * 0.22f;
			float phx = hx * 0.56f, phz = hz * 0.6f;
			float top = Block(into, BandStraight, BandCorner, px, pz, phx, phz, Mathf.Min(phx, phz) * 0.9f, Deck, storeys);
			Plants(into, new Vector3(px - phx * 0.6f, top, pz + phz * 0.5f), new Vector3(px + phx * 0.6f, top, pz + phz * 0.5f), 1.5f, seed);
			into.Add(new TownPiece(Vault, new Vector3(flip * hx * 0.62f, Deck + 2.2f, 0), 0, new Vector3(hx * 0.6f, 2.5f, hz * 1.2f)));
			foreach ((float x, float z) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) })
			{
				into.Add(new TownPiece(Pier, new Vector3(flip * hx * 0.62f + x * hx * 0.24f, Deck, z * hz * 0.48f), 0, new Vector3(1, 2.3f, 1)));
			}

			into.Add(new TownPiece(Stair, new Vector3(flip * hx * -0.5f, 0, hz), 0, Vector3.one));
			Plants(into, new Vector3(px - phx * 0.8f, Deck, hz * 0.62f), new Vector3(px + phx * 0.8f, Deck, hz * 0.62f), 1.7f, seed + 3);
			return top + 1.3f;
		}
	}
}
