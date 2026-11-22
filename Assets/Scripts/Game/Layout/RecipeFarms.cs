using System.Collections.Generic;
using Heliopause.GeometryNodes;
using UnityEngine;

namespace Layout
{
	/// Farmed cells, as FarmPlanner lays them, with what a cell of each use holds read from the recipe book (RecipeBook.farms and
	/// farmland) and not written here: how many parcels and how big, how many cells have a farmstead, what the parcels grow by
	/// climate, whether there's a greenhouse or a house orchard. The fitting to the ground is FarmPlanner's own (the yard's seat and
	/// steading, the cuts and their borders, the rows' runs), and so are the things the builders share with it (the crops' plants,
	/// the track's width, the yard's hedge). In use when RecipePlanners.On
	public static class RecipeFarms
	{
		private static float Hash(int cell, int salt, int index = 0) => FarmPlanner.Hash(cell, salt, index);

		/// A cell's recipe, or none for a cell that isn't farmed
		private static FarmRecipe RecipeOf(CellPlan plan)
		{
			RecipeBook book = RecipeBook.Current;
			if (!book.Farmed(plan.use))
			{
				return null;
			}
			return book.Farm(plan.use, plan.surface == SphereSurface.Instance ? Provinces.Of(plan.region, plan.seed.normalized) : null);
		}

		/// A farmed cell's plan, or null for any other. reader: for the neighbours; the caller locks it if it's shared
		public static FarmPlan Of(CellPack.Reader reader, ISurface surface, int cell)
		{
			lock (reader)
			{
				CellPlan plan = reader.Read(cell);
				FarmRecipe recipe = RecipeOf(plan);
				return recipe != null ? Lay(plan, recipe, reader, false) : null;
			}
		}

		/// Lays out a cell as the game reads it, however many readers read it: always the same for the same plan
		public static void Gather(CellPlan plan, CellPack.Reader reader)
		{
			FarmRecipe recipe = RecipeOf(plan);
			if (recipe != null)
			{
				plan.farm = Lay(plan, recipe, reader, true);
			}
		}

		/// A farmed cell's yards as its spots, for what plants in the cell without its fields (WoodSeeding)
		public static void Yards(CellPlan plan)
		{
			FarmRecipe recipe = RecipeOf(plan);
			if (recipe == null)
			{
				return;
			}
			FarmPlan farm = new FarmPlan();
			Farmsteads(plan, recipe, farm, FarmPlanner.RulesFor(plan.surface), FarmPlanner.HeightsFor(plan.surface), false);
			foreach (FarmYard yard in farm.yards)
			{
				plan.spots.Add(new CellSpot { kind = ClaimKind.LandingPad, centre = yard.centre, radius = yard.half, level = yard.level });
			}
		}

		/// The yards' levels as ground edits, for LayoutGround, and a greenhouse's bed
		public static List<PadEdit> YardPads(CellPack.Reader reader, ISurface surface, float padFlat)
		{
			List<PadEdit> pads = new List<PadEdit>();
			for (int cell = 0; cell < reader.Count; cell++)
			{
				CellPlan plan = reader.Read(cell);
				FarmRecipe recipe = RecipeOf(plan);
				if (recipe == null)
				{
					continue;
				}
				// (the farmsteads alone, a yard's place doesn't hang on its fields; the whole plan where a greenhouse stands in them)
				FarmPlan farm = new FarmPlan();
				if (recipe.greenhouse)
				{
					farm = Lay(plan, recipe, reader, false);
				}
				else
				{
					Farmsteads(plan, recipe, farm, FarmPlanner.RulesFor(plan.surface), FarmPlanner.HeightsFor(plan.surface), false);
				}
				foreach ((Vector2 centre, Vector2 along, float halfLength, float halfWidth) glass in farm.greenhouses)
				{
					pads.Add(FarmPlanner.GlassPad(plan, FarmPlanner.HeightsFor(plan.surface), glass, padFlat));
				}
				foreach (FarmYard yard in farm.yards)
				{
					// (flat out to the yard's corners, where its buildings stand, not only its sides: buildings and yard on one level)
					float flat = Mathf.Max(yard.radius, yard.half * Mathf.Sqrt(2)) + 1;
					float reach = Mathf.Max(flat + 1, Mathf.Min((yard.radius + 2) / padFlat, WorldStreets.FromEdge(plan.corners, yard.centre)));
					pads.Add(new PadEdit { centre = plan.ToWorld(yard.centre), radius = reach, flat = flat, height = yard.level });
				}
			}
			return pads;
		}

		private static FarmPlan Lay(CellPlan plan, FarmRecipe recipe, CellPack.Reader reader, bool features)
		{
			ClaimRules rules = FarmPlanner.RulesFor(plan.surface);
			WorldHeights heights = FarmPlanner.HeightsFor(plan.surface);
			FarmlandRecipe land = RecipeBook.Current.farmland;
			FarmPlan farm = new FarmPlan();
			Farmsteads(plan, recipe, farm, rules, heights, features);
			foreach (FarmYard yard in farm.yards)
			{
				plan.spots.Add(new CellSpot { kind = ClaimKind.LandingPad, centre = yard.centre, radius = yard.half, level = yard.level });
			}
			Parcels(plan, recipe, land, farm, rules, heights, reader);
			// (the clearance map only for the ground's rows, and only where something in the cell keeps plants off)
			if (!features && (plan.pieces.Count > 0 || plan.tiles.Count > 0 || plan.crossings.Count > 0 || plan.spots.Exists(spot => spot.kind != ClaimKind.LandingPad)))
			{
				farm.Clear(plan, rules);
			}
			FarmPlanner.YardHedges(plan, farm, rules);
			if (recipe.greenhouse)
			{
				FarmPlanner.Greenhouse(plan, farm, rules, features);
			}
			if (recipe.houseOrchard)
			{
				Orchard(plan, land, farm);
			}
			if (features)
			{
				Crops(plan, recipe, land, farm, rules);
			}
			return farm;
		}

		/// A farmstead or two, each on the best of the spots along its lanes that has room: the flattest, near its lane, the hill at
		/// its back. How many, and the spots tried, are the recipe's; the seat and the steading FarmPlanner's
		private static void Farmsteads(CellPlan plan, FarmRecipe recipe, FarmPlan farm, ClaimRules rules, WorldHeights heights, bool features)
		{
			FarmlandRecipe land = RecipeBook.Current.farmland;
			// (the other cells are worked from a farmstead in another: their fields alone)
			int wanted = Hash(plan.cell, 3) >= recipe.farmShare ? 0 : Hash(plan.cell, 1) < recipe.secondFarm ? 2 : 1;
			FarmPlanner.Forms(plan, out (int species, Vector3 size) house, out List<(int species, Vector3 size)> working, out (int species, Vector3 size)? barn);
			float room = Mathf.Max(12 + house.size.z * 0.6f, FarmPlanner.YardNeeds(house, working, barn) / land.yardSide);
			List<int> gates = FarmPlanner.Gates(plan);
			int count = plan.corners.Length;
			for (int n = 0; n < wanted; n++)
			{
				float lowest = float.PositiveInfinity;
				FarmYard best = null;
				Vector2 bestIn = Vector2.zero, bestAlong = Vector2.zero;
				foreach (int gate in gates)
				{
					Vector2 a = plan.corners[gate], b = plan.corners[(gate + 1) % count];
					Vector2 along = (b - a).normalized;
					Vector2 inward = new Vector2(-along.y, along.x);
					inward = Vector2.Dot(-a, inward) < 0 ? -inward : inward;
					foreach (float share in land.alongLane)
					{
						foreach (float depth in land.inFromLane)
						{
							Vector2 gatePoint = Vector2.Lerp(a, b, share);
							Vector2 centre = gatePoint + inward * (room + depth);
							if (!EnergyGardens.Fits(plan, centre, room + land.yardBank, rules) || !ClearOfOtherYards(farm, centre, room, land.farmsApart))
							{
								continue;
							}
							float cost = FarmPlanner.Seat(plan, heights, centre, room, inward, out float level) + depth * 0.02f + Hash(plan.cell, 2, Mathf.RoundToInt(share * 100 + depth)) * 0.01f;
							if (cost < lowest && FarmPlanner.Clear(plan, rules, centre, along, room * land.yardSide + FarmPlanner.HedgeOut, room * land.yardSide + FarmPlanner.HedgeOut))
							{
								lowest = cost;
								best = new FarmYard
								{
									centre = centre, radius = room, level = level, gate = gatePoint, edge = gate, share = share, along = along, inward = inward, half = room * land.yardSide,
								};
								bestIn = inward;
								bestAlong = along;
							}
						}
					}
				}
				if (best == null)
				{
					return;
				}
				farm.yards.Add(best);
				if (features)
				{
					FarmPlanner.Steading(plan, best.centre, best.half, bestIn, bestAlong, house, working, barn, n);
					FarmPlanner.Gateway(plan, best);
				}
			}
		}

		private static bool ClearOfOtherYards(FarmPlan farm, Vector2 centre, float room, float apart)
		{
			foreach (FarmYard yard in farm.yards)
			{
				if ((yard.centre - centre).magnitude < yard.radius + room + apart)
				{
					return false;
				}
			}
			return true;
		}

		/// The fruit a cell's orchards grow (FarmPlanner.FruitColour), or less than nothing where it's too cold for fruit
		private static int Fruit(CellPlan plan, FarmlandRecipe land)
		{
			int[] fruits = land.Fruits(plan.band);
			if (fruits.Length == 0)
			{
				return -1;
			}
			return Hash(plan.cell, 40) < 0.5f ? fruits[0] : fruits[fruits.Length - 1];
		}

		/// An orchard by the farmstead: the parcel nearest the first yard that doesn't hold the greenhouse, where there are fields
		/// enough besides and anything fruits
		private static void Orchard(CellPlan plan, FarmlandRecipe land, FarmPlan farm)
		{
			if (farm.yards.Count == 0 || farm.parcels.Count < land.orchardFewestParcels || Fruit(plan, land) < 0)
			{
				return;
			}
			FieldParcel orchard = null;
			float nearest = float.PositiveInfinity;
			foreach (FieldParcel parcel in farm.parcels)
			{
				bool glass = false;
				foreach ((Vector2 centre, Vector2, float, float) house in farm.greenhouses)
				{
					glass |= WorldStreets.Inside(parcel.corners, house.centre);
				}
				float distance = (FarmPlanner.Centre(new List<Vector2>(parcel.corners)) - farm.yards[0].centre).magnitude;
				if (!glass && distance < nearest)
				{
					nearest = distance;
					orchard = parcel;
				}
			}
			if (orchard != null)
			{
				orchard.crop = FieldCrop.Orchard;
			}
		}

		/// The cell's parcels: its outline, kept in from the edges, split in two across its longer side until there are enough,
		/// small near a place and large out in the country. Each cut is a border, kept off the claims and the yards, with a gate
		private static void Parcels(CellPlan plan, FarmRecipe recipe, FarmlandRecipe land, FarmPlan farm, ClaimRules rules, WorldHeights heights, CellPack.Reader reader)
		{
			Vector2 lane = FarmPlanner.Contour(plan, heights, Vector2.zero, (plan.corners[1] - plan.corners[0]).normalized);
			List<Vector2> outline = new List<Vector2>(plan.corners);
			for (int k = 0; k < plan.corners.Length; k++)
			{
				Vector2 a = plan.corners[k], b = plan.corners[(k + 1) % plan.corners.Length];
				Vector2 inward = new Vector2(-(b - a).y, (b - a).x).normalized;
				if (Vector2.Dot(-a, inward) < 0)
				{
					inward = -inward;
				}
				outline = FarmPlanner.Clip(outline, a + inward * land.verge, inward);
			}
			float area = FarmPlanner.Area(outline);
			int wanted = Mathf.Clamp(
				Mathf.Min(FarmPlanner.NearPlace(plan, reader) ? land.nearParcels : land.farParcels, Mathf.FloorToInt(area / (land.parcelArea * recipe.areaFactor)), recipe.mostParcels), 1,
				land.nearParcels);
			List<List<Vector2>> pieces = new List<List<Vector2>> { outline };
			EdgeKind kind = recipe.walled ? EdgeKind.Wall : FarmPlanner.BorderKind(plan);
			for (int n = 1; n < wanted; n++)
			{
				int largest = 0;
				for (int i = 1; i < pieces.Count; i++)
				{
					largest = FarmPlanner.Area(pieces[i]) > FarmPlanner.Area(pieces[largest]) ? i : largest;
				}
				List<Vector2> piece = pieces[largest];
				Vector2 across = new Vector2(-lane.y, lane.x);
				Vector2 cut = FarmPlanner.Extent(piece, lane) >= FarmPlanner.Extent(piece, across) ? lane : across;
				Vector2 middle = FarmPlanner.Centre(piece) + cut * (FarmPlanner.Extent(piece, cut) * land.cutJitter * (Hash(plan.cell, 10, n) - 0.5f) * 2);
				List<Vector2> first = FarmPlanner.Clip(piece, middle, cut), second = FarmPlanner.Clip(piece, middle, -cut);
				if (first.Count < 3 || second.Count < 3)
				{
					continue;
				}
				pieces[largest] = first;
				pieces.Add(second);
				FarmPlanner.Border(plan, farm, rules, first, middle, cut, kind, n);
			}
			for (int i = 0; i < pieces.Count; i++)
			{
				Vector2 across = new Vector2(-lane.y, lane.x);
				Vector2 middle = FarmPlanner.Centre(pieces[i]);
				Vector2 along = FarmPlanner.Contour(plan, heights, middle, FarmPlanner.Extent(pieces[i], lane) >= FarmPlanner.Extent(pieces[i], across) ? lane : across);
				farm.parcels.Add(new FieldParcel { corners = pieces[i].ToArray(), along = along, crop = Crop(plan, recipe, land, i) });
			}
		}

		/// What a parcel grows, by its cell's recipe: fruit, grass, or one of the climate's crops, neighbouring parcels unlike where
		/// the climate allows
		private static FieldCrop Crop(CellPlan plan, FarmRecipe recipe, FarmlandRecipe land, int parcel)
		{
			if (recipe.crops == CropRule.Orchard && Fruit(plan, land) >= 0)
			{
				return FieldCrop.Orchard;
			}
			if (recipe.crops != CropRule.ByClimate)
			{
				return FieldCrop.Fallow;
			}
			FieldCrop[] grown = land.Grown(plan.band);
			return grown[(int)(Hash(plan.cell, 20, parcel) * grown.Length + parcel) % grown.Length];
		}

		/// The crop's plants, one by one, as the Landscape scene plants them: a line down the middle of each row's crop strip, a
		/// plant every so far along it and a little out of line, each its own size and turn, cut to the field's edge, the yards and
		/// the tracks. Clear of claims
		private static void Crops(CellPlan plan, FarmRecipe recipe, FarmlandRecipe land, FarmPlan farm, ClaimRules rules)
		{
			int plants = 0;
			foreach (FieldParcel parcel in farm.parcels)
			{
				if (!FarmPlanner.PlantOf(parcel.crop, out float smallest, out float largest, out float apart))
				{
					continue;
				}
				Vector2 across = new Vector2(-parcel.along.y, parcel.along.x);
				float low = float.PositiveInfinity, high = float.NegativeInfinity;
				foreach (Vector2 corner in parcel.corners)
				{
					low = Mathf.Min(low, Vector2.Dot(corner, across));
					high = Mathf.Max(high, Vector2.Dot(corner, across));
				}
				float spacing = parcel.crop == FieldCrop.Orchard ? land.orchardRows : FarmPlanner.RowSpacing;
				int fruit = Fruit(plan, land);
				// (a house orchard is planted near its yard, the rest of its parcel left to grass)
				bool byYard = parcel.crop == FieldCrop.Orchard && recipe.houseOrchard && farm.yards.Count > 0;
				for (int i = Mathf.FloorToInt(low / spacing); i * spacing <= high; i++)
				{
					// (the crop strip is the first half of the row: its middle a quarter of the way across)
					float x = (i + 0.25f) * spacing;
					foreach ((float start, float end) in FarmPlanner.Runs(farm, parcel, across, x))
					{
						for (float s = start; s <= end && plants < land.mostPlants; s += apart)
						{
							int number = plants;
							// (an orchard is planted true, in line both ways)
							float wobble = parcel.crop == FieldCrop.Orchard ? 0.05f : 0.3f;
							Vector2 at = across * (x + (Hash(plan.cell, 30, number) - 0.5f) * 0.3f) + parcel.along * (s + (Hash(plan.cell, 31, number) - 0.5f) * apart * wobble);
							if (!rules.Allows(plan, at, Occupant.Plant) || byYard && (at - farm.yards[0].centre).magnitude > land.orchardReach)
							{
								continue;
							}
							plan.features.Add(new CellFeature
							{
								kind = CellFeatureKind.CropPatch, at = at, facing = Hash(plan.cell, 32, number) * Mathf.PI * 2, species = (byte)parcel.crop,
								scale = Mathf.Lerp(smallest, largest, Hash(plan.cell, 33, number)),
								// (an orchard's trees all bear the cell's fruit, which their seed carries: FruitColour)
								seed = (byte)(parcel.crop == FieldCrop.Orchard ? fruit : Hash(plan.cell, 34, number) < 0.5f ? 0 : 1),
							});
							plants++;
						}
					}
				}
			}
		}
	}
}
