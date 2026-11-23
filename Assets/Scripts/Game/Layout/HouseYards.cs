using System.Collections.Generic;
using UnityEngine;

namespace Layout
{
	/// The yard behind a house, by what it is for (docs/house-gardens.md). Majeric, 2026-11-22: "define 20 unique yard type with their
	/// own style and focus"
	public enum YardKind : byte
	{
		KitchenPlot,
		OrchardYard,
		BerryGarden,
		VineStrip,
		HerbGarden,
		GlasshouseYard,
		NurseryYard,
		TurbineYard,
		SolarYard,
		RainGarden,
		PondGarden,
		BackyardLawn,
		FlowerGarden,
		Courtyard,
		PergolaGarden,
		RockGarden,
		WorkshopYard,
		BeeGarden,
		HenYard,
		WoodlandCorner,
	}

	/// How warm a place a yard suits
	[System.Flags]
	public enum YardWarmth : byte
	{
		Cold = 1,
		Temperate = 2,
		Warm = 4,
		Any = Cold | Temperate | Warm,
	}

	/// How wet a place a yard suits
	[System.Flags]
	public enum YardWetness : byte
	{
		Dry = 1,
		Middling = 2,
		Wet = 4,
		Any = Dry | Middling | Wet,
	}

	/// One kind of yard, as data: what it is called and for, what encloses it, how often a village's and a town's houses have it
	/// (weights, shared out among the kinds the place's climate suits), and the climate it suits. A kind whose parts aren't made yet
	/// is defined and left out of the draw (built)
	public sealed class YardRecipe
	{
		public YardKind kind;
		public string name, focus;
		public EdgeKind enclosure = EdgeKind.Hedge;
		public float village = 1, town = 1;
		public YardWarmth warmth = YardWarmth.Any;
		public YardWetness wetness = YardWetness.Any;
		public bool built;
	}

	/// The yards' definitions (docs/house-gardens.md has them in words)
	public static class YardBook
	{
		public static readonly YardRecipe[] All =
		{
			new YardRecipe { kind = YardKind.KitchenPlot, name = "Kitchen plot", focus = "Vegetables", enclosure = EdgeKind.Fence, village = 3, town = 1.5f, built = true },
			new YardRecipe { kind = YardKind.OrchardYard, name = "Orchard yard", focus = "Fruit", village = 2, town = 1, warmth = YardWarmth.Temperate | YardWarmth.Warm, built = true },
			new YardRecipe
			{
				kind = YardKind.BerryGarden, name = "Berry garden", focus = "Soft fruit", enclosure = EdgeKind.Fence, village = 1, town = 0.5f,
				warmth = YardWarmth.Cold | YardWarmth.Temperate, wetness = YardWetness.Middling | YardWetness.Wet, built = true,
			},
			new YardRecipe
			{
				kind = YardKind.VineStrip, name = "Vine strip", focus = "Grapes", enclosure = EdgeKind.Wall, village = 1, town = 0.5f, warmth = YardWarmth.Warm,
				wetness = YardWetness.Dry | YardWetness.Middling,
			},
			new YardRecipe { kind = YardKind.HerbGarden, name = "Herb garden", focus = "Herbs", enclosure = EdgeKind.Wall, village = 1, town = 1, built = true },
			new YardRecipe { kind = YardKind.GlasshouseYard, name = "Glasshouse yard", focus = "Tender crops", enclosure = EdgeKind.Fence, village = 1, town = 0.7f, warmth = YardWarmth.Cold },
			new YardRecipe { kind = YardKind.NurseryYard, name = "Nursery yard", focus = "Young trees", village = 0.7f, town = 0.3f, built = true },
			new YardRecipe { kind = YardKind.TurbineYard, name = "Turbine yard", focus = "Wind", enclosure = EdgeKind.Fence, village = 1, town = 0.3f, built = true },
			new YardRecipe { kind = YardKind.SolarYard, name = "Solar yard", focus = "Sun", enclosure = EdgeKind.Wall, village = 0.7f, town = 1, warmth = YardWarmth.Warm },
			new YardRecipe { kind = YardKind.RainGarden, name = "Rain garden", focus = "Water kept", village = 0.7f, town = 1, wetness = YardWetness.Wet },
			new YardRecipe { kind = YardKind.PondGarden, name = "Pond garden", focus = "Still water", village = 0.7f, town = 0.7f, wetness = YardWetness.Wet },
			new YardRecipe { kind = YardKind.BackyardLawn, name = "Backyard lawn", focus = "Open grass", village = 2.5f, town = 3, built = true },
			new YardRecipe { kind = YardKind.FlowerGarden, name = "Flower garden", focus = "Colour", village = 1.5f, town = 2, warmth = YardWarmth.Temperate | YardWarmth.Warm, built = true },
			new YardRecipe { kind = YardKind.Courtyard, name = "Courtyard", focus = "Shade and stone", enclosure = EdgeKind.Wall, village = 0.3f, town = 1.5f, warmth = YardWarmth.Warm },
			new YardRecipe { kind = YardKind.PergolaGarden, name = "Pergola garden", focus = "A place to sit", enclosure = EdgeKind.Wall, village = 0.7f, town = 1.5f, warmth = YardWarmth.Warm },
			new YardRecipe { kind = YardKind.RockGarden, name = "Rock garden", focus = "Stone and dry plants", enclosure = EdgeKind.Wall, village = 1, town = 1, wetness = YardWetness.Dry, built = true },
			new YardRecipe { kind = YardKind.WorkshopYard, name = "Workshop yard", focus = "Making", enclosure = EdgeKind.Wall, village = 0.7f, town = 1.5f, built = true },
			new YardRecipe { kind = YardKind.BeeGarden, name = "Bee garden", focus = "Pollinators", village = 1, town = 0.5f, warmth = YardWarmth.Temperate | YardWarmth.Warm },
			new YardRecipe { kind = YardKind.HenYard, name = "Hen yard", focus = "Small livestock", enclosure = EdgeKind.Fence, village = 1.5f, town = 0.3f },
			new YardRecipe
			{
				kind = YardKind.WoodlandCorner, name = "Woodland corner", focus = "Trees", village = 1, town = 0.7f, warmth = YardWarmth.Cold | YardWarmth.Temperate,
				wetness = YardWetness.Middling | YardWetness.Wet, built = true,
			},
		};

		/// The yard a house has: drawn by weight from the built kinds its climate suits, by a chance from 0 to 1; the lawn where none suits
		public static YardRecipe Draw(bool town, YardWarmth warmth, YardWetness wetness, float chance)
		{
			float all = 0;
			foreach (YardRecipe recipe in All)
			{
				all += Suits(recipe, warmth, wetness) ? town ? recipe.town : recipe.village : 0;
			}
			float left = chance * all;
			YardRecipe drawn = null;
			foreach (YardRecipe recipe in All)
			{
				if (!Suits(recipe, warmth, wetness))
				{
					continue;
				}
				drawn = recipe;
				left -= town ? recipe.town : recipe.village;
				if (left < 0)
				{
					break;
				}
			}
			return drawn ?? System.Array.Find(All, recipe => recipe.kind == YardKind.BackyardLawn);
		}

		private static bool Suits(YardRecipe recipe, YardWarmth warmth, YardWetness wetness)
		{
			return recipe.built && (recipe.warmth & warmth) != 0 && (recipe.wetness & wetness) != 0;
		}
	}

	/// The yards behind a village's houses and the paths between the houses (Majeric, 2026-11-22: "would expect towns and villages
	/// would have little gardens associated with them. They might look like tiny hobby farms. They might have a shed and a small
	/// turbine or something."; "Not every one. Some might just have backyard lawns or little gardens."; "They should have little paths
	/// between houses."). Planned as the game reads the cell, after the houses stand (TownPlanner.Lane); nothing is cut again. A yard
	/// is the back of its house's plot, enclosed, with what its kind grows or holds from the parts the farms and the wild already have
	public static class HouseYards
	{
		private const int Salt = 700;

		/// A yard starts this far in from its lane (m), clear of the house and the fruit tree behind it, and ends short of the plot's back
		private const float From = 19, BackShort = 0.5f;

		/// The least a yard is across and deep (m)
		private const float LeastWidth = 8, LeastDepth = 6;

		/// A path between two houses (m wide), and the room a yard's enclosure leaves beside its middle; a yard's enclosure stands in
		/// from a plot's side that has no path by EdgeIn
		private const float PathWidth = 1.5f, PathRoom = 1.25f, EdgeIn = 0.4f;

		/// A gate's gap (m), and how far a yard's planting keeps in from its enclosure
		private const float Gate = 1.4f, Inset = 1.6f;

		/// The most plants one yard holds
		private const int MostPlants = 110;

		/// A small turbine: the country's turbine (about 50 m to its blade's tip) at this share of its size
		private const float SmallTurbine = 0.16f;

		private const byte ScrubBush = 20, Stone = 10, DryTussock = 11, Boulder = 19, MeadowTuft = 0, FirstFlower = 1, Flowers = 7;

		/// The shade trees a yard may have, by how warm the place is (LaneSides.Species)
		private static readonly byte[] ColdTrees = { 10, 9 }, TemperateTrees = { 5, 6, 7, 10 }, WarmTrees = { 2, 3, 0, 4 };

		/// A village cell's yards and paths, for its houses: each its plot's number, its front on the lane from a to b, and the way in
		/// from the lane
		internal static void Gather(CellPlan plan, ClaimRules rules, List<(int plot, Vector2 a, Vector2 b, Vector2 inward)> houses)
		{
			if (houses.Count == 0)
			{
				return;
			}
			YardWarmth warmth = plan.band switch
			{
				HumbleAbode.ClimateBand.Polar or HumbleAbode.ClimateBand.Boreal => YardWarmth.Cold,
				HumbleAbode.ClimateBand.Temperate => YardWarmth.Temperate,
				_ => YardWarmth.Warm,
			};
			YardWetness wetness = plan.wetness < 0.34f ? YardWetness.Dry : plan.wetness < 0.67f ? YardWetness.Middling : YardWetness.Wet;
			List<(Vector2 from, Vector2 inward, float length)> between = new List<(Vector2, Vector2, float)>();
			// (the plots keep plants and trees off for their buildings: set aside while the yards ask, as CityPlanner.InGarden does)
			List<CellPlot> plots = plan.plots;
			plan.plots = new List<CellPlot>();
			try
			{
				foreach ((int plot, Vector2 a, Vector2 b, Vector2 inward) house in houses)
				{
					Yard(plan, rules, plots[house.plot], house, houses, warmth, wetness, between);
				}
			}
			finally
			{
				plan.plots = plots;
			}
			foreach ((Vector2 from, Vector2 inward, float length) in between)
			{
				// (from just inside the lane's edge, so the two pavings meet)
				plan.paths.Add(new CellPath { kind = PathKind.Terrace, a = from - inward * 0.5f, b = from + inward * length, width = PathWidth });
			}
		}

		/// A village cell's yards for the ground (FarmPlanner.Of, LayoutCellGround), which reads the cell on its own: the cell planned as
		/// it is when it loads (LayoutEdges.Prepare: the hero first, which takes plots), and what its yards' ground is; nothing for any
		/// other cell
		internal static FarmPlan Ground(CellPlan plan)
		{
			if (plan.surface != SphereSurface.Instance || plan.plots.Count == 0 || TownPlanner.KindOf(plan.settlement) != SettlementKind.Village)
			{
				return null;
			}
			Heroes.Gather(plan);
			TownPlanner.Gather(plan);
			return plan.farm != null && plan.farm.parcels.Count > 0 ? plan.farm : null;
		}

		/// Whether another house's plot starts where this one's front ends, on the same side of the lane
		private static bool Neighbour(List<(int plot, Vector2 a, Vector2 b, Vector2 inward)> houses, int self, Vector2 at, Vector2 inward)
		{
			foreach ((int plot, Vector2 a, Vector2 b, Vector2 inward) other in houses)
			{
				if (other.plot != self && Vector2.Dot(other.inward, inward) > 0.9f && ((other.a - at).sqrMagnitude < 1 || (other.b - at).sqrMagnitude < 1))
				{
					return true;
				}
			}
			return false;
		}

		private static void Between(List<(Vector2 from, Vector2 inward, float length)> between, Vector2 from, Vector2 inward, float length)
		{
			for (int i = 0; i < between.Count; i++)
			{
				if ((between[i].from - from).sqrMagnitude < 1)
				{
					between[i] = (between[i].from, between[i].inward, Mathf.Max(between[i].length, length));
					return;
				}
			}
			between.Add((from, inward, length));
		}

		private static void Yard(CellPlan plan, ClaimRules rules, CellPlot plot, (int plot, Vector2 a, Vector2 b, Vector2 inward) house,
			List<(int plot, Vector2 a, Vector2 b, Vector2 inward)> houses, YardWarmth warmth, YardWetness wetness, List<(Vector2 from, Vector2 inward, float length)> between)
		{
			float front = (house.b - house.a).magnitude;
			if (front < LeastWidth)
			{
				return;
			}
			Vector2 along = (house.b - house.a) / front, inward = house.inward;
			Vector2 At(float u, float v) => house.a + along * u + inward * v;
			bool pathA = Neighbour(houses, house.plot, house.a, inward), pathB = Neighbour(houses, house.plot, house.b, inward);
			float u0 = pathA ? PathRoom : EdgeIn, u1 = front - (pathB ? PathRoom : EdgeIn);
			float v0 = From, v1 = From;
			// (as deep as the plot goes behind it: a plot at the cell's slanting end is shorter one side than the other)
			for (float v = From + 1; v <= 60; v += 1)
			{
				if (!WorldStreets.Inside(plot.corners, At(u0 + 0.2f, v + BackShort)) || !WorldStreets.Inside(plot.corners, At(u1 - 0.2f, v + BackShort)))
				{
					break;
				}
				v1 = v;
			}
			bool yard = u1 - u0 >= LeastWidth && v1 - v0 >= LeastDepth && WorldStreets.Inside(plot.corners, At(u0 + 0.2f, v0)) && WorldStreets.Inside(plot.corners, At(u1 - 0.2f, v0));
			// (the paths between the houses whether or not this one has a yard: to the back of the deeper of the two)
			float reach = yard ? v1 : From;
			if (pathA)
			{
				Between(between, house.a, inward, reach);
			}
			if (pathB)
			{
				Between(between, house.b, inward, reach);
			}
			if (!yard)
			{
				return;
			}
			YardRecipe recipe = YardBook.Draw(false, warmth, wetness, WoodStands.Hash(plan.cell, Salt, house.plot));
			Enclose(plan, recipe.enclosure, At, u0, u1, v0, v1, pathA, pathB);
			Fill(plan, rules, recipe.kind, house.plot, At, -inward, u0 + Inset, u1 - Inset, v0 + Inset, v1 - Inset, warmth);
		}

		/// The yard's hedge, wall or fence round it, with a gate's gap onto the path beside it, or toward its house where it has none
		private static void Enclose(CellPlan plan, EdgeKind kind, System.Func<float, float, Vector2> at, float u0, float u1, float v0, float v1, bool pathA, bool pathB)
		{
			if (kind == EdgeKind.None)
			{
				return;
			}
			plan.farm ??= new FarmPlan();
			void Side(Vector2 a, Vector2 b, bool gate, float gateAt)
			{
				if (!gate)
				{
					plan.farm.borders.Add((a, b, kind));
					return;
				}
				float length = (b - a).magnitude;
				Vector2 way = (b - a) / length;
				plan.farm.borders.Add((a, a + way * gateAt, kind));
				plan.farm.borders.Add((a + way * (gateAt + Gate), b, kind));
			}
			bool side = pathA || pathB;
			Side(at(u0, v0), at(u1, v0), !side, (u1 - u0 - Gate) / 2);
			Side(at(u1, v0), at(u1, v1), pathB && !pathA, 2);
			Side(at(u1, v1), at(u0, v1), false, 0);
			Side(at(u0, v0), at(u0, v1), pathA, 2);
		}

		/// What the yard holds, by its kind, between x0 and x1 across it and y0 and y1 deep (m, as at gives them); toHouse the way
		/// its house lies
		private static void Fill(CellPlan plan, ClaimRules rules, YardKind kind, int plot, System.Func<float, float, Vector2> at, Vector2 toHouse, float x0, float x1, float y0,
			float y1, YardWarmth warmth)
		{
			int plants = 0, number = plot * 1000;
			List<(Vector2 at, float radius)> kept = new List<(Vector2, float)>();
			float Chance() => WoodStands.Hash(plan.cell, Salt + 1, number++);
			bool Free(Vector2 p, Occupant who)
			{
				foreach ((Vector2 centre, float radius) in kept)
				{
					if ((p - centre).sqrMagnitude < radius * radius)
					{
						return false;
					}
				}
				return WorldStreets.Inside(plan.corners, p) && rules.Allows(plan, p, who);
			}
			// The ground under a stretch of the yard in a texture of its own: a crop's rows, tilled soil, lawn or gravel (FarmPlan.TintAt)
			Vector2 rows = (at(1, 0) - at(0, 0)).normalized, over = new Vector2(-rows.y, rows.x);
			void Ground(FieldCrop ground, float xa, float xb, float ya, float yb)
			{
				plan.farm ??= new FarmPlan();
				plan.farm.parcels.Add(new FieldParcel { corners = new[] { at(xa, ya), at(xb, ya), at(xb, yb), at(xa, yb) }, along = rows, crop = ground });
			}
			// How deep in the yard the ground's rows lie between two depths: the ground draws a row every RowSpacing across the cell, its
			// crop on the first half (CropRows.hlsl), so plants stand on those lines
			List<float> RowsBetween(float ya, float yb)
			{
				float offset = Vector2.Dot(at(0, 0), over), sign = Vector2.Dot(at(0, 1) - at(0, 0), over) < 0 ? -1 : 1;
				float low = Mathf.Min(offset + sign * ya, offset + sign * yb), high = Mathf.Max(offset + sign * ya, offset + sign * yb);
				List<float> found = new List<float>();
				for (int i = Mathf.CeilToInt(low / FarmPlanner.RowSpacing - 0.25f); (i + 0.25f) * FarmPlanner.RowSpacing <= high; i++)
				{
					found.Add(((i + 0.25f) * FarmPlanner.RowSpacing - offset) / sign);
				}
				found.Sort();
				return found;
			}
			// A crop's plants in rows across the yard, on the ground's rows where rowsApart is 0; apart and the sizes its own where 0
			void Rows(FieldCrop crop, float xa, float xb, float ya, float yb, float rowsApart, float apart, float low, float high, int fruit)
			{
				if (!FarmPlanner.PlantOf(crop, out float ownLow, out float ownHigh, out float ownApart))
				{
					return;
				}
				apart = apart > 0 ? apart : ownApart;
				List<float> lines = rowsApart > 0 ? new List<float>() : RowsBetween(ya, yb);
				for (float y = ya; rowsApart > 0 && y <= yb; y += rowsApart)
				{
					lines.Add(y);
				}
				foreach (float y in lines)
				{
					for (float x = xa; x <= xb && plants < MostPlants; x += apart)
					{
						Vector2 p = at(x + (Chance() - 0.5f) * apart * 0.2f, y);
						float size = Mathf.Lerp(low > 0 ? low : ownLow, high > 0 ? high : ownHigh, Chance());
						float turn = Chance() * Mathf.PI * 2;
						byte seed = (byte)(fruit >= 0 ? fruit : Chance() < 0.5f ? 0 : 1);
						if (Free(p, Occupant.Plant))
						{
							plan.features.Add(new CellFeature { kind = CellFeatureKind.CropPatch, at = p, facing = turn, species = (byte)crop, scale = size, seed = seed });
							plants++;
						}
					}
				}
			}
			void Wild(byte species, Vector2 p, Occupant who)
			{
				int n = number++;
				if (plants < MostPlants && Free(p, who))
				{
					int before = plan.features.Count;
					CityPlanner.Plant(plan, rules, species, p, n, who);
					plants += plan.features.Count - before;
				}
			}
			void Tree(Vector2 p)
			{
				byte[] trees = warmth == YardWarmth.Cold ? ColdTrees : warmth == YardWarmth.Temperate ? TemperateTrees : WarmTrees;
				byte species = trees[Mathf.Min(trees.Length - 1, (int)(Chance() * trees.Length))];
				float turn = Chance() * Mathf.PI * 2;
				if (Free(p, Occupant.Tree))
				{
					plan.features.Add(new CellFeature { kind = CellFeatureKind.Tree, at = p, facing = turn, species = species });
					kept.Add((p, 2));
				}
			}
			// A shed: the province's smallest working building, or the plain farm building at a shed's size
			void Shed(Vector2 p)
			{
				FarmPlanner.Forms(plan, out (int species, Vector3 size) _, out List<(int species, Vector3 size)> working, out (int species, Vector3 size)? _);
				(int species, Vector3 size) form = (0, new Vector3(5, 1.5f, 4));
				float least = 8.5f * 8.5f;
				foreach ((int species, Vector3 size) one in working)
				{
					if (one.species > 0 && one.size.x <= 8.5f && one.size.z <= 8.5f && one.size.x * one.size.z < least)
					{
						least = one.size.x * one.size.z;
						form = one;
					}
				}
				float room = new Vector2(form.size.x, form.size.z).magnitude / 2 + 0.8f;
				if (Free(p, Occupant.Building))
				{
					FarmPlanner.Building(plan, form, p, toHouse, number++);
					kept.Add((p, room));
				}
			}
			float wide = x1 - x0, deep = y1 - y0, midX = (x0 + x1) / 2, midY = (y0 + y1) / 2;
			// (the whole yard's ground, to just inside its enclosure; a bed's, a little past its plants)
			const float Out = Inset - 0.3f, Bed = 0.7f;
			void Whole(FieldCrop ground) => Ground(ground, x0 - Out, x1 + Out, y0 - Out, y1 + Out);
			Vector2 corner = at(x1 - 3.5f, y1 - 3);
			int fruit = FarmPlanner.Fruit(plan);
			switch (kind)
			{
				case YardKind.KitchenPlot:
				{
					FieldCrop[] grown = warmth == YardWarmth.Cold ? new[] { FieldCrop.Kale, FieldCrop.Greens }
						: warmth == YardWarmth.Temperate ? new[] { FieldCrop.Greens, FieldCrop.Pumpkins, FieldCrop.Kale }
						: new[] { FieldCrop.Tomatoes, FieldCrop.Pumpkins, FieldCrop.Greens };
					int first = Mathf.Min(grown.Length - 1, (int)(Chance() * grown.Length));
					Shed(corner);
					// (two beds with a walk between them)
					Ground(grown[first], x0 - Bed, midX - 0.8f + Bed, y0 - Bed, y1 + Bed);
					Ground(grown[(first + 1) % grown.Length], midX + 0.8f - Bed, x1 + Bed, y0 - Bed, y1 + Bed);
					Rows(grown[first], x0, midX - 0.8f, y0, y1, 0, 0, 0, 0, -1);
					Rows(grown[(first + 1) % grown.Length], midX + 0.8f, x1, y0, y1, 0, 0, 0, 0, -1);
					break;
				}
				case YardKind.OrchardYard:
				{
					Whole(FieldCrop.Lawn);
					if (fruit < 0)
					{
						Tree(at(midX, midY));
						break;
					}
					int across = Mathf.Max(1, Mathf.FloorToInt(wide / 5.5f)), back = Mathf.Max(1, Mathf.FloorToInt(deep / 5.5f));
					// (true in line both ways, as an orchard is planted)
					Rows(FieldCrop.Orchard, midX - across * 5.5f / 2 + 2.75f, x1, midY - back * 5.5f / 2 + 2.75f, y1, 5.5f, 5.5f, 0, 0, fruit);
					break;
				}
				case YardKind.BerryGarden:
				{
					Whole(FieldCrop.Ploughed);
					foreach (float y in RowsBetween(y0, y1))
					{
						for (float x = x0; x <= x1; x += 1.8f)
						{
							Wild(ScrubBush, at(x, y), Occupant.Plant);
						}
					}
					break;
				}
				case YardKind.HerbGarden:
				{
					// (small beds by the house, the rest of the yard grass)
					float bedsEnd = Mathf.Min(y1, y0 + 7);
					Ground(FieldCrop.Lavender, x0 - Bed, midX - 1 + Bed, y0 - Bed, bedsEnd + Bed);
					Ground(FieldCrop.Lavender, midX + 1 - Bed, x1 + Bed, y0 - Bed, bedsEnd + Bed);
					Rows(FieldCrop.Lavender, x0, midX - 1, y0, bedsEnd, 0, 0, 0, 0, -1);
					Rows(FieldCrop.Lavender, midX + 1, x1, y0, bedsEnd, 0, 0, 0, 0, -1);
					break;
				}
				case YardKind.NurseryYard:
				{
					Shed(corner);
					// (saplings by size: the smallest by the house)
					Whole(FieldCrop.Ploughed);
					foreach (float y in RowsBetween(y0, y1))
					{
						float grown = Mathf.InverseLerp(y0, y1, y);
						Rows(FieldCrop.Orchard, x0, x1, y, y, 2.4f, 1.8f, Mathf.Lerp(1, 2, grown), Mathf.Lerp(1.3f, 2.6f, grown), Mathf.Max(0, fruit));
					}
					break;
				}
				case YardKind.TurbineYard:
				{
					Vector2 mast = at(midX, y1 - deep / 3);
					if (Free(mast, Occupant.Building))
					{
						plan.features.Add(new CellFeature { kind = CellFeatureKind.WindTurbine, at = mast, facing = Mathf.Atan2(toHouse.y, toHouse.x), scale = SmallTurbine });
						kept.Add((mast, 2));
					}
					Shed(at(x0 + 3.5f, y1 - 3));
					for (int i = 0; i < 24; i++)
					{
						Wild(MeadowTuft, at(Mathf.Lerp(x0, x1, Chance()), Mathf.Lerp(y0, y1, Chance())), Occupant.Plant);
					}
					break;
				}
				case YardKind.BackyardLawn:
				{
					Whole(FieldCrop.Lawn);
					Tree(at(Mathf.Lerp(x0 + 2, x1 - 2, Chance()), y1 - deep / 3));
					break;
				}
				case YardKind.FlowerGarden:
				{
					// (beds along the back and both sides, each row one colour, the middle left as lawn)
					Whole(FieldCrop.Lawn);
					int band = (int)(Chance() * Flowers);
					for (int row = 0; row < 2; row++)
					{
						byte back = (byte)(FirstFlower + (band + row) % Flowers), sides = (byte)(FirstFlower + (band + row + 3) % Flowers);
						for (float x = x0; x <= x1; x += 0.9f)
						{
							Wild(back, at(x, y1 - row), Occupant.Plant);
						}
						for (float y = y0; y <= y1 - 2.5f; y += 0.9f)
						{
							Wild(sides, at(x0 + row, y), Occupant.Plant);
							Wild(sides, at(x1 - row, y), Occupant.Plant);
						}
					}
					break;
				}
				case YardKind.RockGarden:
				{
					Whole(FieldCrop.Gravel);
					for (int i = 0; i < 4; i++)
					{
						Vector2 p = at(Mathf.Lerp(x0 + 1, x1 - 1, Chance()), Mathf.Lerp(y0 + 1, y1 - 1, Chance()));
						Wild(Boulder, p, Occupant.Rock);
						kept.Add((p, 1.5f));
					}
					for (int i = 0; i < 10; i++)
					{
						Wild(Stone, at(Mathf.Lerp(x0, x1, Chance()), Mathf.Lerp(y0, y1, Chance())), Occupant.Rock);
					}
					for (int i = 0; i < 14; i++)
					{
						Wild(DryTussock, at(Mathf.Lerp(x0, x1, Chance()), Mathf.Lerp(y0, y1, Chance())), Occupant.Plant);
					}
					break;
				}
				case YardKind.WorkshopYard:
				{
					// (a swept yard, empty but for its shed)
					Whole(FieldCrop.Gravel);
					Shed(at(midX, y1 - 3.5f));
					break;
				}
				case YardKind.WoodlandCorner:
				{
					float step = Mathf.Min(7, Mathf.Min(wide, deep) - 2);
					for (int i = 0; i < 4; i++)
					{
						Tree(at(midX + (i % 2 - 0.5f) * step + (Chance() - 0.5f) * 1.5f, midY + (i / 2 - 0.5f) * step + (Chance() - 0.5f) * 1.5f));
					}
					break;
				}
			}
		}
	}
}
