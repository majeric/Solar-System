using System.Collections.Generic;
using FairWeather;
using UnityEngine;
using Form = FairWeather.Buildings.Form;
using Purpose = FairWeather.Buildings.Purpose;

namespace HumbleAbode
{
	public enum SettlementKind
	{
		Village,
		TownCentre,
		Suburb,
		CityCore,
		CityDistrict,
		CityPark,
		Pad,
	}

	/// A way through a patch (a lane, a street), in the patch's map: its line, its half width, and the bed it was
	/// graded to (map x, y and radius every 2 m)
	public class SettlementWay
	{
		public List<Vector2> line;
		public float halfWidth;
		public bool main;
		public List<Vector3> bed;
	}

	/// A plot and the building on it: the footprint's centre, the way its front faces (map), its half length along the
	/// front and half depth, and the whole lot (footprint, the margins round it and its garden behind) for spacing
	public class SettlementLot
	{
		public Vector2 centre, front, half;
		public float garden;
		public Buildings.Building building;
		public float level;

		/// The settlement's hero, the one building that answers "why am I here?" (Majeric, 2026-10-01), and what it's called
		public bool hero;
		public string heroName;

		public Vector2 Side => new(front.y, -front.x);

		/// The lot's rectangle: the footprint with 2 m each side, 1.5 m in front, and the garden behind
		public void LotRect(out Vector2 c, out Vector2 h)
		{
			h = new Vector2(half.x + 2, half.y + (1.5f + garden) / 2);
			c = centre - front * ((garden - 1.5f) / 2);
		}
	}

	/// A prop to build at a map point: which, facing which way, and whether it is one of the few lamps still running
	public struct SettlementProp
	{
		public Props.Kind kind;
		public Vector2 at, front;
		public bool running;
		public int seed;
	}

	/// One patch of a settlement: a region's own flat map (PatchFrame), its hole, its ground and what's laid out on it
	public class SettlementPatch
	{
		public int region;
		public SettlementKind kind;
		public PatchFrame frame;
		public Rect hole;
		public float step = 2;
		public PatchGround ground;
		public readonly List<SettlementWay> ways = new();
		public readonly List<SettlementLot> lots = new();
		public readonly List<SettlementProp> props = new();
		public int seed;
		public bool hasSquare;
		public Vector2 squareCentre, squareHalf;

		/// The settlement's landing pad, if it stands in this patch: its centre and the way it faces (map), and its name
		public bool hasPad;
		public Vector2 padAt, padFacing;
		public string padName;

		/// The fine ground's band past the hole's edge (a coarse collider triangle is about 47 m) and its blend inside
		public const float Edge = 50, Blend = 20;

		/// The same plan, laid out afresh (its ground to be read and everything on it built again)
		public SettlementPatch Fresh() => new()
		{
			region = region, kind = kind, frame = frame, hole = hole, step = step, seed = seed,
			ground = new PatchGround(frame, hole, Edge, Blend, step),
			hasPad = hasPad, padAt = padAt, padFacing = padFacing, padName = padName,
		};

		/// Whether a map point is on the pad or its apron (with a margin)
		public bool OnPad(Vector2 at, float margin) => hasPad && (at - padAt).magnitude < LandingPads.Radius + LandingPads.Apron + margin;

		/// Where the patch's centre is in the planet's space, at a given radius
		public Vector3 Centre(float radius) => frame.Centre * radius;
	}

	/// Lays out a settlement's patches from the region shapes and the real ground: a village's lane or two with its
	/// houses and gardens; a town centre's small grid of paths round a square; a suburb's looser lane of villas and
	/// terrace rows. Plots keep off steep ground and the sea and out of each other's way; the ground is graded under
	/// the paths, the square and the plots. Needs no Unity objects, so it runs on a worker thread.
	public static class SettlementLayout
	{
		/// The most the true ground may rise across a plot (m): more is left as it is (steep ground stays wild)
		public const float MaxRise = 4.5f;

		/// Plots stand at least this far above the sea (m)
		public const float AboveSea = 2.5f;

		public static void Lay(SettlementPatch p, LandUseMap map, HashSet<int> built, float sea, ClimateBand band, System.Random rng)
		{
			switch (p.kind)
			{
				case SettlementKind.Village: Village(p, map, built, sea, band, rng); break;
				case SettlementKind.TownCentre: Centre(p, map, built, sea, band, rng); break;
				case SettlementKind.CityCore: CityCore(p, map, built, sea, rng); break;
				case SettlementKind.CityDistrict: CityDistrict(p, map, built, sea, rng); break;
				case SettlementKind.CityPark: CityPark(p, map, built, sea, rng); break;
				default: Suburb(p, map, built, sea, band, rng); break;
			}

			if (p.hasPad)
			{
				PadPath(p, sea);
			}
		}

		// ------------------------------------------------------------------------------------------------------------
		// The three kinds

		/// A lane along the contour through the middle, maybe a second one up or down the slope from it, a green where
		/// they meet, 6-12 houses with gardens along them
		private static void Village(SettlementPatch p, LandUseMap map, HashSet<int> built, float sea, ClimateBand band, System.Random rng)
		{
			Rect inner = p.ground.Inner;
			float phase = Range(rng, 0, 6.28f);
			float bend = Range(rng, 6, 14);
			List<Vector2> lane = new List<Vector2>();
			for (float x = inner.xMin + 4; x <= inner.xMax - 4 + 0.01f; x += 8)
			{
				lane.Add(new Vector2(x, bend * Mathf.Sin(x / 45 + phase)));
			}
			AddWay(p, lane, 1.6f, true, sea);

			// The green: a fountain or a pavilion on a small paved round beside the lane
			float greenX = Range(rng, -25, 25);
			Vector2 greenAt = new Vector2(greenX, bend * Mathf.Sin(greenX / 45 + phase));
			float upSide = rng.NextDouble() < 0.5 ? 1f : -1f;
			// The hero: the village's glasshouse dome facing the green, else (no room) a fountain or pavilion on it
			Buildings.Building glasshouse = new Buildings.Building { form = Form.Dome, purpose = Purpose.Work, length = 17, depth = 17, floors = 2, seed = rng.Next() };
			bool dome = false;
			foreach (float along in new[] { 0f, 14f, -14f, 28f, -28f })
			{
				foreach (float off in new[] { 13f, 16f })
				{
					Vector2 at = new Vector2(greenX + along, bend * Mathf.Sin((greenX + along) / 45 + phase) + upSide * off);
					if (!dome && HeroLot(p, map, built, sea, at, new Vector2(0, -upSide), glasshouse, "Glasshouse Dome"))
					{
						dome = true;
					}
				}
			}
			Form greenForm = rng.NextDouble() < 0.5 ? Form.Fountain : Form.Pavilion;
			if (!dome)
			{
				TryLot(p, map, built, sea, greenAt + new Vector2(0, upSide * 9.5f), new Vector2(0, -upSide), 0,
					new Buildings.Building { form = greenForm, purpose = Purpose.None, length = 9, depth = 9, floors = 1, seed = rng.Next() });
			}

			// A second lane off the green, up or down the slope (one lane alone read as a strip)
			{
				List<Vector2> branch = new List<Vector2>();
				Vector2 dir = new Vector2(Range(rng, -0.3f, 0.3f), -upSide).normalized;
				Vector2 from = greenAt + new Vector2(upSide > 0 ? 8 : -8, 0);
				for (float t = 0f; t < 120; t += 8)
				{
					branch.Add(from + dir * t + new Vector2(3 * Mathf.Sin(t / 30 + phase), 0));
				}
				AddWay(p, branch, 1.3f, false, sea);
			}

			int target = 6 + rng.Next(7);
			int tries = 0;
			while (CountHomes(p) < target && tries++ < 3)
			{
				foreach (SettlementWay way in p.ways)
				{
					FillAlong(p, map, built, sea, way, rng, 6, new Vector2(8, 16), target, r => VillageHouse(r, band), true);
				}
			}

			Benches(p, greenAt, upSide, rng);
			Lamps(p, rng, 36, rng.NextDouble() < 0.5 ? 1 : 0);
		}

		/// A paved square in the middle with the civic buildings round it, streets on a small grid (along the contour
		/// and up the slope), 20-40 buildings along the streets
		private static void Centre(SettlementPatch p, LandUseMap map, HashSet<int> built, float sea, ClimateBand band, System.Random rng)
		{
			Rect inner = p.ground.Inner;
			const float spacing = 56;
			p.hasSquare = true;
			p.squareCentre = Vector2.zero;
			p.squareHalf = new Vector2(20, 15);

			// Streets along the contour, at 0 and every spacing up and down; streets up the slope, every spacing across
			for (float y = 0f; y <= inner.yMax - 6; y += spacing)
			{
				foreach (float sign in y == 0 ? new[] { 1f } : new[] { 1f, -1f })
				{
					if (sign < 0 && -y < inner.yMin + 6)
					{
						continue;
					}
					List<Vector2> street = new List<Vector2>();
					for (float x = inner.xMin + 3; x <= inner.xMax - 3 + 0.01f; x += 4)
					{
						// The main street stops at the square's sides and goes on beyond it
						if (y == 0 && Mathf.Abs(x) < p.squareHalf.x)
						{
							if (street.Count > 0)
							{
								street.Add(new Vector2(-p.squareHalf.x, 0));
							}
							AddWay(p, street, 2.5f, true, sea);
							street = new List<Vector2> { new(p.squareHalf.x, 0) };
							x = p.squareHalf.x;
							continue;
						}

						street.Add(new Vector2(x, y * sign + (y == 0 ? 0 : 2 * Mathf.Sin(x / 60))));
					}

					AddWay(p, street, y == 0 ? 2.5f : 1.9f, y == 0, sea);
				}
			}

			for (float x = -spacing * 3; x <= spacing * 3; x += spacing)
			{
				if (x < inner.xMin + 8 || x > inner.xMax - 8)
				{
					continue;
				}
				// The middle one runs up from the square's lower side only (the hall stands above the square)
				List<Vector2> street = new List<Vector2>();
				float top = x == 0 ? -p.squareHalf.y : inner.yMax - 3;
				for (float y = inner.yMin + 3; y <= top + 0.01f; y += 4)
				{
					street.Add(new Vector2(x, y));
				}
				if (x == 0)
				{
					street.Add(new Vector2(0, top));
				}
				AddWay(p, street, x == 0 ? 2.2f : 1.7f, x == 0, sea);
			}

			// The hero: the town's spire, a white needle over the square's uphill corner, seen from the pad and from afar
			float spireSide = rng.NextDouble() < 0.5 ? 1f : -1f;
			HeroLot(p, map, built, sea, new Vector2(spireSide * (p.squareHalf.x - 4), p.squareHalf.y - 4), new Vector2(0, -1),
				new Buildings.Building { form = Form.Needle, purpose = Purpose.Work, length = 13, depth = 13, height = Range(rng, 40, 50), seed = rng.Next() }, "Spire", true);

			// The square's buildings: a hall facing it from uphill, a fountain in it, a pavilion or dome to one side
			TryLot(p, map, built, sea, new Vector2(Range(rng, -6, 6), p.squareHalf.y + 18), new Vector2(0, -1), 6,
				new Buildings.Building { form = Form.CivicHall, purpose = Purpose.Work, length = 34, depth = 18, floors = 2, seed = rng.Next() });
			TryLot(p, map, built, sea, Vector2.zero, new Vector2(0, -1), 0,
				new Buildings.Building { form = Form.Fountain, purpose = Purpose.None, length = 9, depth = 9, floors = 1, seed = rng.Next() }, true);
			float side = rng.NextDouble() < 0.5 ? 1f : -1f;
			TryLot(p, map, built, sea, new Vector2(side * 26, -p.squareHalf.y - 14), new Vector2(0, 1), 6,
				rng.NextDouble() < 0.5
					? new Buildings.Building { form = Form.Dome, purpose = Purpose.Work, length = 16, depth = 16, floors = 2, seed = rng.Next() }
					: new Buildings.Building { form = Form.School, purpose = Purpose.Work, length = 28, depth = 18, floors = 2, seed = rng.Next() });
			TryLot(p, map, built, sea, new Vector2(-side * 24, -p.squareHalf.y - 11), new Vector2(0, 1), 4,
				new Buildings.Building { form = Form.Pavilion, purpose = Purpose.None, length = 10, depth = 10, floors = 1, seed = rng.Next() });

			int target = 20 + rng.Next(21);
			foreach (SettlementWay way in p.ways)
			{
				if (way.main)
				{
					FillAlong(p, map, built, sea, way, rng, 4, new Vector2(3, 7), target, r => TownBuilding(r, band, true), true);
				}
			}

			foreach (SettlementWay way in p.ways)
			{
				if (!way.main)
				{
					FillAlong(p, map, built, sea, way, rng, 4, new Vector2(4, 9), target, r => TownBuilding(r, band, false), true);
				}
			}

			SquareBenches(p, rng);
			Lamps(p, rng, 30, 1 + (rng.NextDouble() < 0.4 ? 1 : 0));
		}

		/// A winding lane along the contour and a close off it, villas and terrace rows with big gardens
		private static void Suburb(SettlementPatch p, LandUseMap map, HashSet<int> built, float sea, ClimateBand band, System.Random rng)
		{
			Rect inner = p.ground.Inner;
			float phase = Range(rng, 0, 6.28f);
			List<Vector2> lane = new List<Vector2>();
			for (float x = inner.xMin + 3; x <= inner.xMax - 3 + 0.01f; x += 8)
			{
				lane.Add(new Vector2(x, 10 * Mathf.Sin(x / 55 + phase)));
			}
			AddWay(p, lane, 1.8f, true, sea);
			float at = Range(rng, -20, 20);
			float up = rng.NextDouble() < 0.5 ? 1f : -1f;
			List<Vector2> close = new List<Vector2>();
			for (float t = 0f; t < 90; t += 8)
			{
				close.Add(new Vector2(at + 4 * Mathf.Sin(t / 25), 10 * Mathf.Sin(at / 55 + phase) + up * t));
			}
			AddWay(p, close, 1.4f, false, sea);

			int target = 6 + rng.Next(6);
			foreach (SettlementWay way in p.ways)
			{
				FillAlong(p, map, built, sea, way, rng, 6, new Vector2(10, 20), target, r => SuburbHouse(r, band), true);
			}
			Lamps(p, rng, 40, 0);
		}

		// ------------------------------------------------------------------------------------------------------------
		// Cities

		/// A grid of streets round a square (the ways along the contour and up the slope, spacing apart), each street
		/// stopping at the square's sides and going on beyond it
		private static void Grid(SettlementPatch p, float spacing, Vector2 square, float sea)
		{
			Rect inner = p.ground.Inner;
			p.hasSquare = true;
			p.squareCentre = Vector2.zero;
			p.squareHalf = square;
			for (float y = 0f; y <= Mathf.Max(inner.yMax, -inner.yMin) - 6; y += spacing)
			{
				foreach (float sign in y == 0 ? new[] { 1f } : new[] { 1f, -1f })
				{
					float at = y * sign;
					if (at < inner.yMin + 6 || at > inner.yMax - 6)
					{
						continue;
					}
					List<Vector2> street = new List<Vector2>();
					for (float x = inner.xMin + 3; x <= inner.xMax - 3 + 0.01f; x += 4)
					{
						if (Mathf.Abs(at) < square.y + 3 && Mathf.Abs(x) < square.x)
						{
							if (street.Count > 0)
							{
								street.Add(new Vector2(-square.x, at));
							}
							AddWay(p, street, 2.5f, true, sea);
							street = new List<Vector2> { new(square.x, at) };
							x = square.x;
							continue;
						}

						street.Add(new Vector2(x, at));
					}

					AddWay(p, street, y == 0 ? 3f : 2.2f, true, sea);
				}
			}

			for (float x = -spacing * 3; x <= spacing * 3; x += spacing)
			{
				if (x < inner.xMin + 8 || x > inner.xMax - 8)
				{
					continue;
				}
				List<Vector2> street = new List<Vector2>();
				for (float y = inner.yMin + 3; y <= inner.yMax - 3 + 0.01f; y += 4)
				{
					if (Mathf.Abs(x) < square.x + 3 && Mathf.Abs(y) < square.y)
					{
						if (street.Count > 0)
						{
							street.Add(new Vector2(x, -square.y));
						}
						AddWay(p, street, 2.2f, false, sea);
						street = new List<Vector2> { new(x, square.y) };
						y = square.y;
						continue;
					}

					street.Add(new Vector2(x, y));
				}

				AddWay(p, street, 2.2f, false, sea);
			}
		}

		/// The core: a big square with the needle standing in it and a dome, terraced and glass towers round it,
		/// mid-rise blocks further out
		private static void CityCore(SettlementPatch p, LandUseMap map, HashSet<int> built, float sea, System.Random rng)
		{
			Grid(p, 62, new Vector2(34, 26), sea);
			float side = rng.NextDouble() < 0.5 ? 1f : -1f;
			TryLot(p, map, built, sea, Vector2.zero, Vector2.up, 0,
				new Buildings.Building { form = Form.Fountain, purpose = Purpose.None, length = 12, depth = 12, floors = 1, seed = rng.Next() }, true);
			HeroLot(p, map, built, sea, new Vector2(side * 18, p.squareHalf.y - 9), new Vector2(0, -1),
				new Buildings.Building { form = Form.Needle, purpose = Purpose.Work, length = 14, depth = 14, height = Range(rng, 70, 95), seed = rng.Next() }, "Needle Tower", true);
			TryLot(p, map, built, sea, new Vector2(-side * 20, -p.squareHalf.y + 11), new Vector2(0, 1), 0,
				new Buildings.Building { form = Form.Dome, purpose = Purpose.Work, length = 18, depth = 18, floors = 2, seed = rng.Next() }, true);
			int target = 28 + rng.Next(13);
			foreach (SettlementWay way in p.ways)
			{
				FillAlong(p, map, built, sea, way, rng, 3, new Vector2(3, 6), target, CoreTower, true);
			}

			SquareBenches(p, rng);
			Lamps(p, rng, 28, 2);
		}

		/// A district: a small plaza, a grid of streets lined with mid-rise blocks, crescents and a few towers
		private static void CityDistrict(SettlementPatch p, LandUseMap map, HashSet<int> built, float sea, System.Random rng)
		{
			Grid(p, 54, new Vector2(14, 11), sea);
			TryLot(p, map, built, sea, Vector2.zero, Vector2.up, 0,
				new Buildings.Building { form = rng.NextDouble() < 0.5 ? Form.Fountain : Form.Sculpture, purpose = Purpose.None, length = 8, depth = 8, floors = 1, seed = rng.Next() }, true);
			int target = 24 + rng.Next(13);
			foreach (SettlementWay way in p.ways)
			{
				FillAlong(p, map, built, sea, way, rng, 3, new Vector2(3, 7), target, DistrictBlock, true);
			}

			SquareBenches(p, rng);
			Lamps(p, rng, 32, 1);
		}

		/// A park: a loop of paths and a path across, pavilions, fountains, a lookout and a playground; its grove is
		/// planted by SettlementBuild
		private static void CityPark(SettlementPatch p, LandUseMap map, HashSet<int> built, float sea, System.Random rng)
		{
			Rect inner = p.ground.Inner;
			float rx = inner.width / 2 - 12;
			float ry = inner.height / 2 - 12;
			float phase = (float)rng.NextDouble() * 6.28f;
			List<Vector2> loop = new List<Vector2>();
			for (int a = 0; a <= 48; a++)
			{
				float t = a / 48f * Mathf.PI * 2;
				float wobble = 1 + 0.08f * Mathf.Sin(3 * t + phase);
				loop.Add(new Vector2(Mathf.Cos(t) * rx * 0.8f * wobble, Mathf.Sin(t) * ry * 0.8f * wobble));
			}

			AddWay(p, loop, 1.8f, true, sea);
			List<Vector2> cross = new List<Vector2>();
			for (float x = inner.xMin + 3; x <= inner.xMax - 3; x += 6)
			{
				cross.Add(new Vector2(x, 6 * Mathf.Sin(x / 40)));
			}
			AddWay(p, cross, 1.6f, false, sea);
			Form[] forms = new[] { Form.Pavilion, Form.Fountain, Form.Lookout, Form.Playground, Form.Pavilion, Form.Sculpture, Form.Shelter };
			for (int k = 0; k < 12; k++)
			{
				Vector2 at = new Vector2(Range(rng, inner.xMin + 12, inner.xMax - 12), Range(rng, inner.yMin + 12, inner.yMax - 12));
				Form form = forms[rng.Next(forms.Length)];
				float size = form switch { Form.Playground => 12f, Form.Lookout => 8f, Form.Shelter => 6f, _ => 10f };
				TryLot(p, map, built, sea, at, new Vector2(Range(rng, -1, 1), Range(rng, -1, 1)), 0,
					new Buildings.Building { form = form, purpose = Purpose.None, length = size, depth = size, floors = 1, seed = rng.Next() });
			}

			Lamps(p, rng, 36, 1);
		}

		/// The pad's way in, from its apron towards the middle until it meets a way already laid (none, if the main way
		/// already runs out to the pad) or would cross a plot
		private static void PadPath(SettlementPatch p, float sea)
		{
			Vector2 inward = p.padFacing.normalized;
			List<Vector2> path = new List<Vector2>();
			for (float d = LandingPads.Radius + LandingPads.Apron + 0.5f; d < 90; d += 3)
			{
				Vector2 at = p.padAt + inward * d;
				bool meets = false;
				foreach (SettlementWay way in p.ways)
				{
					foreach (Vector2 q in way.line)
					{
						if ((q - at).sqrMagnitude < (way.halfWidth + 2.5f) * (way.halfWidth + 2.5f))
						{
							meets = true;
							break;
						}
					}
					if (meets)
					{
						break;
					}
				}

				if (meets || (Blocked(p, at, 1.5f) && !p.OnPad(at, 1.5f)))
				{
					if (meets)
					{
						path.Add(at);
					}
					break;
				}
				path.Add(at);
			}

			if (path.Count >= 2)
			{
				AddWay(p, path, 2f, true, sea);
			}
		}

		private static Buildings.Building CoreTower(System.Random rng)
		{
			double t = rng.NextDouble();
			if (t < 0.32)
			{
				return new Buildings.Building { form = Form.TerracedTower, purpose = Purpose.Mixed, length = Range(rng, 20, 26), depth = Range(rng, 18, 24), floors = 8 + rng.Next(8), seed = rng.Next() };
			}
			if (t < 0.52)
			{
				return new Buildings.Building { form = Form.GlassTower, purpose = Purpose.Work, length = Range(rng, 15, 19), depth = Range(rng, 15, 18), floors = 10 + rng.Next(9), seed = rng.Next() };
			}
			if (t < 0.8)
			{
				return new Buildings.Building { form = Form.MidRise, purpose = Purpose.Mixed, length = Range(rng, 28, 40), depth = 14, floors = 5 + rng.Next(3), curve = Range(rng, 0, 0.06f), seed = rng.Next() };
			}
			if (t < 0.9)
			{
				return new Buildings.Building { form = Form.Crescent, purpose = Purpose.Homes, length = Range(rng, 32, 40), depth = 10, floors = 4, units = 6, curve = -5, seed = rng.Next() };
			}
			return new Buildings.Building { form = Form.Dome, purpose = Purpose.Work, length = 16, depth = 16, floors = 2, seed = rng.Next() };
		}

		private static Buildings.Building DistrictBlock(System.Random rng)
		{
			double t = rng.NextDouble();
			if (t < 0.4)
			{
				return new Buildings.Building { form = Form.MidRise, purpose = Purpose.Mixed, length = Range(rng, 24, 36), depth = Range(rng, 12, 14), floors = 4 + rng.Next(3), curve = Range(rng, 0, 0.06f), seed = rng.Next() };
			}
			if (t < 0.55)
			{
				return new Buildings.Building { form = Form.Crescent, purpose = Purpose.Homes, length = Range(rng, 28, 36), depth = 10, floors = 3 + rng.Next(2), units = 5, curve = -4, seed = rng.Next() };
			}
			if (t < 0.72)
			{
				return new Buildings.Building { form = Form.TerraceRow, purpose = Purpose.Homes, length = Range(rng, 28, 36), depth = 11, floors = 3 + rng.Next(2), units = 5, seed = rng.Next() };
			}
			if (t < 0.82)
			{
				return new Buildings.Building { form = Form.TerracedTower, purpose = Purpose.Mixed, length = Range(rng, 18, 22), depth = Range(rng, 16, 20), floors = 6 + rng.Next(4), seed = rng.Next() };
			}
			if (t < 0.9)
			{
				return new Buildings.Building { form = Form.School, purpose = Purpose.Work, length = 28, depth = 18, floors = 2, seed = rng.Next() };
			}
			return new Buildings.Building { form = Form.Lab, purpose = Purpose.Work, length = Range(rng, 14, 18), depth = 9, floors = 1, seed = rng.Next() };
		}

		// ------------------------------------------------------------------------------------------------------------
		// Buildings by kind and climate (the grammar has no climate dials yet: the band only shifts the mix)

		private static Buildings.Building VillageHouse(System.Random rng, ClimateBand band)
		{
			double t = rng.NextDouble();
			bool tropical = band == ClimateBand.Tropical;
			if (t < (tropical ? 0.55 : 0.35))
			{
				return new Buildings.Building { form = Form.Villa, purpose = Purpose.Homes, length = Range(rng, 11, 15), depth = Range(rng, 9, 12), floors = rng.NextDouble() < 0.7 ? 2 : 1, seed = rng.Next() };
			}
			if (t < (tropical ? 0.8 : 0.65))
			{
				return new Buildings.Building { form = Form.Farmhouse, purpose = Purpose.Homes, length = Range(rng, 11, 14), depth = Range(rng, 7.5f, 9), floors = 2, seed = rng.Next() };
			}
			if (t < 0.8)
			{
				return new Buildings.Building { form = Form.TerraceRow, purpose = Purpose.Homes, length = Range(rng, 20, 26), depth = 10, floors = 2, units = 3, seed = rng.Next() };
			}
			if (t < 0.88)
			{
				return new Buildings.Building { form = Form.Greenhouse, purpose = Purpose.Work, length = Range(rng, 12, 16), depth = 7.5f, floors = 1, seed = rng.Next() };
			}
			if (t < 0.95)
			{
				return new Buildings.Building { form = Form.Barn, purpose = Purpose.Work, length = Range(rng, 14, 18), depth = Range(rng, 9, 11), floors = 1, seed = rng.Next() };
			}
			return new Buildings.Building { form = Form.Shed, purpose = Purpose.None, length = 6, depth = 4, floors = 1, seed = rng.Next() };
		}

		private static Buildings.Building TownBuilding(System.Random rng, ClimateBand band, bool main)
		{
			double t = rng.NextDouble();
			if (main && t < 0.35)
			{
				return new Buildings.Building { form = Form.MidRise, purpose = Purpose.Mixed, length = Range(rng, 22, 34), depth = Range(rng, 12, 14), floors = 3 + rng.Next(3), curve = Range(rng, 0, 0.06f), seed = rng.Next() };
			}
			if (main && t < 0.45)
			{
				return new Buildings.Building { form = Form.Crescent, purpose = Purpose.Homes, length = Range(rng, 28, 36), depth = 10, floors = 3, units = 5, curve = -4, seed = rng.Next() };
			}
			if (t < 0.55)
			{
				return new Buildings.Building { form = Form.TerraceRow, purpose = Purpose.Homes, length = Range(rng, 26, 36), depth = Range(rng, 10, 11), floors = 3, units = 4 + rng.Next(2), seed = rng.Next() };
			}
			if (t < 0.62 && band != ClimateBand.Tropical)
			{
				return new Buildings.Building { form = Form.TerracedTower, purpose = Purpose.Mixed, length = Range(rng, 16, 20), depth = Range(rng, 14, 18), floors = 5 + rng.Next(3), seed = rng.Next() };
			}
			if (t < 0.7)
			{
				return new Buildings.Building { form = Form.Lab, purpose = Purpose.Work, length = Range(rng, 14, 18), depth = 9, floors = 1, seed = rng.Next() };
			}
			if (t < 0.76)
			{
				return new Buildings.Building { form = Form.Greenhouse, purpose = Purpose.Work, length = Range(rng, 14, 18), depth = 7.5f, floors = 1, seed = rng.Next() };
			}
			return new Buildings.Building { form = Form.Villa, purpose = Purpose.Homes, length = Range(rng, 12, 15), depth = Range(rng, 10, 12), floors = 2 + (rng.NextDouble() < 0.3 ? 1 : 0), seed = rng.Next() };
		}

		private static Buildings.Building SuburbHouse(System.Random rng, ClimateBand band)
		{
			double t = rng.NextDouble();
			if (t < 0.6)
			{
				return new Buildings.Building { form = Form.Villa, purpose = Purpose.Homes, length = Range(rng, 12, 15), depth = Range(rng, 10, 12), floors = 2, seed = rng.Next() };
			}
			if (t < 0.85)
			{
				return new Buildings.Building { form = Form.TerraceRow, purpose = Purpose.Homes, length = Range(rng, 22, 32), depth = 10.5f, floors = 2 + rng.Next(2), units = 3 + rng.Next(3), seed = rng.Next() };
			}
			if (t < 0.93 && band != ClimateBand.Tropical)
			{
				return new Buildings.Building { form = Form.Farmhouse, purpose = Purpose.Homes, length = 12, depth = 8, floors = 2, seed = rng.Next() };
			}
			return new Buildings.Building { form = Form.Greenhouse, purpose = Purpose.Work, length = 12, depth = 7.5f, floors = 1, seed = rng.Next() };
		}

		private static bool IsHome(Buildings.Building b) => b.form is not (Form.Fountain or Form.Pavilion or Form.Needle or Form.Sculpture);

		private static int CountHomes(SettlementPatch p)
		{
			int n = 0;
			foreach (SettlementLot lot in p.lots)
			{
				if (IsHome(lot.building))
				{
					n++;
				}
			}

			return n;
		}

		// ------------------------------------------------------------------------------------------------------------
		// Ways

		/// Add a way, trimmed to its longest run on dry land inside the patch's own ground
		private static void AddWay(SettlementPatch p, List<Vector2> line, float halfWidth, bool main, float sea)
		{
			Rect inner = p.ground.Inner;
			int bestStart = 0, bestLength = 0, start = -1;
			for (int k = 0; k <= line.Count; k++)
			{
				bool ok = k < line.Count && inner.Contains(line[k]) && p.ground.TrueHeight(line[k].x, line[k].y) > sea + 1.5f && !p.OnPad(line[k], 0.5f);
				if (ok && start < 0)
				{
					start = k;
				}
				if (!ok && start >= 0)
				{
					if (k - start > bestLength)
					{
						bestLength = k - start;
						bestStart = start;
					}

					start = -1;
				}
			}

			if (bestLength < 3)
			{
				return;
			}
			p.ways.Add(new SettlementWay { line = line.GetRange(bestStart, bestLength), halfWidth = halfWidth, main = main });
		}

		/// Walk along a way on both sides, putting buildings on plots set back from it wherever a plot passes
		private static void FillAlong(SettlementPatch p, LandUseMap map, HashSet<int> built, float sea, SettlementWay way, System.Random rng,
			float setback, Vector2 gap, int max, System.Func<System.Random, Buildings.Building> pick, bool bothSides)
		{
			float length = 0f;
			for (int k = 0; k < way.line.Count - 1; k++)
			{
				length += (way.line[k + 1] - way.line[k]).magnitude;
			}
			foreach (float side in bothSides ? new[] { 1f, -1f } : new[] { 1f })
			{
				float s = Range(rng, 2, 12);
				while (s < length && CountHomes(p) < max)
				{
					Buildings.Building b = pick(rng);
					float mid = s + b.length / 2;
					if (mid > length - 2)
					{
						break;
					}
					At(way.line, mid, out Vector2 point, out Vector2 tangent);
					Vector2 normal = new Vector2(-tangent.y, tangent.x) * side;
					Vector2 centre = point + normal * (way.halfWidth + setback + b.depth / 2);
					float garden = b.purpose == Purpose.Homes ? Range(rng, 6, 14) : 3;
					if (TryLot(p, map, built, sea, centre, -normal, garden, b))
					{
						s += b.length + Range(rng, gap.x, gap.y);
					}
					else
					{
						s += 5;
					}
				}
			}
		}

		/// A point and the direction along a polyline, at a distance along it
		public static void At(List<Vector2> line, float distance, out Vector2 point, out Vector2 tangent)
		{
			for (int k = 0; k < line.Count - 1; k++)
			{
				float segment = (line[k + 1] - line[k]).magnitude;
				if (distance <= segment || k == line.Count - 2)
				{
					tangent = (line[k + 1] - line[k]) / Mathf.Max(1e-4f, segment);
					point = line[k] + tangent * Mathf.Min(distance, segment);
					return;
				}

				distance -= segment;
			}

			point = line[0];
			tangent = Vector2.right;
		}

		// ------------------------------------------------------------------------------------------------------------
		// Plots

		/// A plot for a building if it fits: inside the patch's own ground, in one of the settlement's built regions,
		/// on dry, gentle ground, clear of the other plots, the ways and the square
		private static bool TryLot(SettlementPatch p, LandUseMap map, HashSet<int> built, float sea, Vector2 centre, Vector2 front,
			float garden, Buildings.Building b, bool inSquare = false)
		{
			SettlementLot lot = new SettlementLot { centre = centre, front = front.normalized, half = new Vector2(b.length / 2, b.depth / 2), garden = garden, building = b };
			lot.LotRect(out Vector2 lc, out Vector2 lh);
			Vector2 side = lot.Side;
			Rect inner = p.ground.Inner;

			// Inside the patch's own ground
			for (int i = -1; i <= 1; i += 2)
			{
				for (int j = -1; j <= 1; j += 2)
				{
					if (!inner.Contains(lc + side * (lh.x * i) + lot.front * (lh.y * j)))
					{
						return false;
					}
				}
			}

			// In a built region of the settlement
			if (!built.Contains(map.RegionAt(p.frame.Direction(centre.x, centre.y))))
			{
				return false;
			}

			// Dry, gentle ground under the footprint (with a metre round it)
			float min = float.MaxValue, max = float.MinValue;
			for (int i = -2; i <= 2; i++)
			{
				for (int j = -2; j <= 2; j++)
				{
					Vector2 q = centre + side * ((lot.half.x + 1) * i / 2f) + lot.front * ((lot.half.y + 1) * j / 2f);
					float h = p.ground.TrueHeight(q.x, q.y);
					min = Mathf.Min(min, h);
					max = Mathf.Max(max, h);
				}
			}

			if (min < sea + AboveSea || max - min > MaxRise)
			{
				return false;
			}

			// Clear of the other plots
			foreach (SettlementLot other in p.lots)
			{
				other.LotRect(out Vector2 oc, out Vector2 oh);
				if (Overlap(lc, lot.front, lh, oc, other.front, oh))
				{
					return false;
				}
			}

			// Clear of the ways (their full width and a metre and a half) and of the square (unless it belongs there)
			foreach (SettlementWay way in p.ways)
			{
				float reach = way.halfWidth + 1.5f;
				for (int k = 0; k < way.line.Count - 1; k++)
				{
					Vector2 a = way.line[k];
					Vector2 ab = way.line[k + 1] - a;
					int n = Mathf.Max(1, Mathf.CeilToInt(ab.magnitude / 1.5f));
					for (int m = 0; m <= n; m++)
					{
						Vector2 d = a + ab * (m / (float)n) - centre;
						if (Mathf.Abs(Vector2.Dot(d, side)) < lot.half.x + reach && Mathf.Abs(Vector2.Dot(d, lot.front)) < lot.half.y + reach)
						{
							return false;
						}
					}
				}
			}

			if (p.hasSquare && !inSquare && Overlap(lc, lot.front, lh, p.squareCentre, Vector2.up, p.squareHalf + Vector2.one * 2))
			{
				return false;
			}

			// Clear of the landing pad and its apron, and of the open approach over it
			float padClear = LandingPads.Radius + LandingPads.Apron + 2;
			if (p.hasPad && Overlap(lc, lot.front, lh, p.padAt, p.padFacing, new Vector2(padClear, padClear)))
			{
				return false;
			}

			p.lots.Add(lot);
			return true;
		}

		/// A plot for the settlement's hero building, marked so it's built and named on its own
		private static bool HeroLot(SettlementPatch p, LandUseMap map, HashSet<int> built, float sea, Vector2 centre, Vector2 front,
			Buildings.Building b, string heroName, bool inSquare = false)
		{
			if (!TryLot(p, map, built, sea, centre, front, 0, b, inSquare))
			{
				return false;
			}
			SettlementLot lot = p.lots[p.lots.Count - 1];
			lot.hero = true;
			lot.heroName = heroName;
			return true;
		}

		/// Two turned rectangles overlap (centre, the way the rectangle's y axis points, half sizes): separating axes
		public static bool Overlap(Vector2 ca, Vector2 fa, Vector2 ha, Vector2 cb, Vector2 fb, Vector2 hb)
		{
			fa = fa.normalized;
			fb = fb.normalized;
			Vector2 sa = new Vector2(fa.y, -fa.x);
			Vector2 sb = new Vector2(fb.y, -fb.x);
			Vector2 d = cb - ca;
			foreach (Vector2 axis in new[] { sa, fa, sb, fb })
			{
				float ra = ha.x * Mathf.Abs(Vector2.Dot(sa, axis)) + ha.y * Mathf.Abs(Vector2.Dot(fa, axis));
				float rb = hb.x * Mathf.Abs(Vector2.Dot(sb, axis)) + hb.y * Mathf.Abs(Vector2.Dot(fb, axis));
				if (Mathf.Abs(Vector2.Dot(d, axis)) > ra + rb)
				{
					return false;
				}
			}

			return true;
		}

		// ------------------------------------------------------------------------------------------------------------
		// Street furniture

		/// Lamps along the main ways every so far (all dark but a running few, which keep a real light)
		private static void Lamps(SettlementPatch p, System.Random rng, float spacing, int running)
		{
			List<int> lamps = new List<int>();
			foreach (SettlementWay way in p.ways)
			{
				if (!way.main)
				{
					continue;
				}
				float length = 0f;
				for (int k = 0; k < way.line.Count - 1; k++)
				{
					length += (way.line[k + 1] - way.line[k]).magnitude;
				}
				int n = 0;
				for (float s = spacing / 2; s < length; s += spacing)
				{
					At(way.line, s, out Vector2 point, out Vector2 tangent);
					float side = n++ % 2 == 0 ? 1f : -1f;
					Vector2 normal = new Vector2(-tangent.y, tangent.x) * side;
					Vector2 at = point + normal * (way.halfWidth + 0.8f);
					if (Blocked(p, at, 1))
					{
						continue;
					}
					lamps.Add(p.props.Count);
					p.props.Add(new SettlementProp { kind = Props.Kind.Lamp, at = at, front = -normal, seed = rng.Next() });
				}
			}

			for (int k = 0; k < running && lamps.Count > 0; k++)
			{
				int pick = rng.Next(lamps.Count);
				SettlementProp prop = p.props[lamps[pick]];
				prop.running = true;
				p.props[lamps[pick]] = prop;
				lamps.RemoveAt(pick);
			}
		}

		private static void Benches(SettlementPatch p, Vector2 green, float upSide, System.Random rng)
		{
			foreach (float dx in new[] { -6f, 6f })
			{
				Vector2 at = green + new Vector2(dx, upSide * 3.5f);
				if (!Blocked(p, at, 1))
				{
					p.props.Add(new SettlementProp { kind = Props.Kind.Bench, at = at, front = new Vector2(0, -upSide), seed = rng.Next() });
				}
			}
		}

		private static void SquareBenches(SettlementPatch p, System.Random rng)
		{
			Vector2 h = p.squareHalf;
			foreach ((Vector2 at, Vector2 front) in new[]
			         {
				         (new Vector2(-h.x + 2, 0), Vector2.right), (new Vector2(h.x - 2, 0), Vector2.left),
				         (new Vector2(-8, -h.y + 2), Vector2.up), (new Vector2(8, -h.y + 2), Vector2.up),
			         })
			{
				p.props.Add(new SettlementProp { kind = Props.Kind.Bench, at = p.squareCentre + at, front = front, seed = rng.Next() });
			}

			foreach (Vector2 corner in new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(1, 1) })
			{
				p.props.Add(new SettlementProp { kind = Props.Kind.Planter, at = p.squareCentre + Vector2.Scale(corner, h - Vector2.one * 2), front = Vector2.up, seed = rng.Next() });
			}
		}

		/// Inside a plot's footprint (with a margin)
		public static bool Blocked(SettlementPatch p, Vector2 at, float margin)
		{
			if (p.OnPad(at, margin))
			{
				return true;
			}
			foreach (SettlementLot lot in p.lots)
			{
				Vector2 d = at - lot.centre;
				if (Mathf.Abs(Vector2.Dot(d, lot.Side)) < lot.half.x + margin && Mathf.Abs(Vector2.Dot(d, lot.front)) < lot.half.y + margin)
				{
					return true;
				}
			}

			return false;
		}

		public static float Range(System.Random rng, float a, float b) => a + (float)rng.NextDouble() * (b - a);
	}
}
