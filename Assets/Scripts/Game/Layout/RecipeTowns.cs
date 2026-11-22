using System.Collections.Generic;
using Heliopause.GeometryNodes;
using UnityEngine;

namespace Layout
{
	/// A settlement's buildings on its plots, as TownPlanner lays them, with what stands where read from the recipe book
	/// (RecipeBook.settlements) and not written here: a kind's recipe says whether every plot takes a house or each ring its own
	/// table, and what a city's middle holds. The fitting to the ground is TownPlanner's own (Fits, Room, Toward). In use when
	/// RecipePlanners.On
	public static class RecipeTowns
	{
		private const int Salt = 400;

		/// A cell's province, and its place among the provinces (less than nothing where it has none)
		internal static int Province(CellPlan plan, out string province)
		{
			province = Provinces.Of(plan.region, plan.seed.normalized);
			return System.Array.IndexOf(Provinces.Names, province);
		}

		/// Warmth and wetness in three steps, so a province's buildings make few kits
		internal static float Warmth(CellPlan plan) => plan.band switch
		{
			HumbleAbode.ClimateBand.Polar or HumbleAbode.ClimateBand.Boreal => 0.2f,
			HumbleAbode.ClimateBand.Temperate => 0.5f,
			_ => 0.8f,
		};

		internal static float Wetness(CellPlan plan) => plan.wetness < 0.34f ? 0.2f : plan.wetness < 0.67f ? 0.5f : 0.8f;

		/// The cell's buildings, among its features
		public static void Gather(CellPlan plan)
		{
			RecipeBook book = RecipeBook.Current;
			bool planet = plan.surface == SphereSurface.Instance;
			SettlementKind? kind = planet ? TownPlanner.KindOf(plan.settlement) : null;
			SettlementRecipe recipe = null;
			if (kind.HasValue)
			{
				Province(plan, out string province);
				recipe = book.Settlement(kind.Value, province);
			}
			if (recipe != null && recipe.layout == PlotLayout.HousePerPlot)
			{
				Houses(plan, book, Vector2.zero, float.PositiveInfinity);
				return;
			}
			// (a city laid out by role: a cell without a role goes on below)
			if (planet && RecipeCities.Gather(plan))
			{
				return;
			}
			if (recipe != null && recipe.layout == PlotLayout.ByRing)
			{
				ByRing(plan, book, recipe);
				return;
			}
			// (a settlement's hero among a few of its houses, where nothing else is built: Heroes)
			if (planet && Heroes.Place(plan, out Heroes.Placed hero) && WorldSpecialPlaces.IsHero(hero.kind))
			{
				Houses(plan, book, hero.at, Heroes.CoreReach);
			}
		}

		/// An earth house a plot within reach of a point, each filling the largest rectangle that stands inside its plot, facing the
		/// nearer way
		private static void Houses(CellPlan plan, RecipeBook book, Vector2 near, float reach)
		{
			int index = Province(plan, out string _);
			if (index < 0)
			{
				return;
			}
			float warmth = Warmth(plan), wetness = Wetness(plan);
			for (int p = 0; p < plan.plots.Count; p++)
			{
				if (TownPlanner.Fits(plan, plan.plots[p], book.houseLeast, out Vector2 centre, out Vector2 front, out Vector2 size) && (centre - near).magnitude <= reach)
				{
					plan.features.Add(new CellFeature
					{
						kind = CellFeatureKind.VillageBuilding, at = centre, facing = Mathf.Atan2(front.y, front.x), species = (byte)index,
						size = new Vector3(size.x, 1, size.y), seed = (byte)((plan.cell * 31 + p) % 251), warmth = warmth, wetness = wetness,
					});
				}
			}
		}

		/// A building a plot, by the plot's ring: the first of its ring's line that fits it, the seed choosing the line
		private static void ByRing(CellPlan plan, RecipeBook book, SettlementRecipe recipe)
		{
			int index = Province(plan, out string _);
			if (index < 0)
			{
				return;
			}
			float warmth = Warmth(plan), wetness = Wetness(plan);
			if (recipe.downtown != null && plan.plots.Count == 0)
			{
				Downtown(plan, recipe.downtown, index, warmth, wetness);
				return;
			}
			for (int p = 0; p < plan.plots.Count; p++)
			{
				CellPlot plot = plan.plots[p];
				float chance = WoodStands.Hash(plan.cell, Salt + 7, p);
				foreach (BuildingChoice choice in RingRule.Tries(recipe.rings, plot.ring, chance))
				{
					if (TownPlanner.Fits(plan, plot, choice.Least(book.houseLeast), out Vector2 centre, out Vector2 front, out Vector2 size))
					{
						plan.features.Add(new CellFeature
						{
							kind = CellFeatureKind.VillageBuilding, at = centre, facing = Mathf.Atan2(front.y, front.x), species = (byte)index,
							size = new Vector3(size.x, choice.Code, size.y), seed = (byte)((plan.cell * 31 + p) % 251), warmth = warmth, wetness = wetness,
						});
						break;
					}
				}
			}
		}

		/// A city's middle, its cells streets with no plots between them: the recipe's forms in its order where the ground between the
		/// streets has room, each clear of the streets and of the others, facing the nearest street
		private static void Downtown(CellPlan plan, DowntownRecipe recipe, int province, float warmth, float wetness)
		{
			ClaimRules rules = FarmPlanner.RulesFor(plan.surface);
			List<(Vector2 at, float radius)> taken = new List<(Vector2, float)>();
			Vector2 low = plan.corners[0], high = plan.corners[0];
			foreach (Vector2 corner in plan.corners)
			{
				low = Vector2.Min(low, corner);
				high = Vector2.Max(high, corner);
			}
			int number = 0;
			foreach (DowntownForm entry in recipe.forms)
			{
				Vector2 size = CityComposer.Least(entry.form) * entry.scale;
				float radius = size.magnitude / 2;
				for (float x = low.x; x <= high.x; x += recipe.step)
				{
					for (float y = low.y; y <= high.y; y += recipe.step)
					{
						Vector2 at = new Vector2(x, y);
						if (!TownPlanner.Room(plan, rules, at, radius) || taken.Exists(t => (t.at - at).magnitude < t.radius + radius + recipe.apart))
						{
							continue;
						}
						taken.Add((at, radius));
						Vector2 front = TownPlanner.Toward(plan, at);
						plan.features.Add(new CellFeature
						{
							kind = CellFeatureKind.VillageBuilding, at = at, facing = Mathf.Atan2(front.y, front.x), species = (byte)province,
							size = new Vector3(size.x, (int)entry.form + 2, size.y), seed = (byte)((plan.cell * 37 + number++) % 251), warmth = warmth, wetness = wetness,
						});
					}
				}
			}
		}

		/// How many houses would stand on the plots within reach of a point, clear of a disc round it (a hero's footprint), for Heroes
		public static int HousesNear(CellPlan plan, Vector2 at, float reach, float clear)
		{
			Vector2 least = RecipeBook.Current.houseLeast;
			int houses = 0;
			foreach (CellPlot plot in plan.plots)
			{
				if (TownPlanner.Fits(plan, plot, least, out Vector2 centre, out Vector2 _, out Vector2 _) && (centre - at).magnitude <= reach && (centre - at).magnitude >= clear)
				{
					houses++;
				}
			}
			return houses;
		}
	}
}
