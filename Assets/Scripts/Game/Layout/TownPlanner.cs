using System.Collections.Generic;
using Heliopause.GeometryNodes;
using UnityEngine;

namespace Layout
{
	/// A settlement's buildings on its plots, in its province's forms (Majeric, 2026-11-03), planned as the game reads a cell, as
	/// the farms are, so nothing is cut again and every other cell stays as it is. A plot gets the largest block of its form that
	/// stands inside it, fronting the nearest way; a plot too small or too odd stays open ground. The ring has no province, so no
	/// settlement of its is listed
	public static class TownPlanner
	{
		/// The settlements built so far: none. Majeric had towns 28 and 31 taken out again (2026-11-03: "Can you remove those modern
		/// buildings please"), so nothing is placed until they say so
		private static readonly HashSet<int> PlanetTrial = new HashSet<int>();

		/// The villages built so far, until Majeric has looked: village 64 (Dryfield), gentle ground three kilometres from the first farms
		/// (Majeric, 2026-11-03: "Use this style of building in villages")
		private static readonly HashSet<int> PlanetVillages = new HashSet<int> { 64 };

		/// How far a building keeps from its plot's edges (m), and the ring from which a province's second form may stand
		private const float Margin = 0.75f;
		private const int OuterFrom = 2;

		/// The share of outer plots in a province's second form
		private const float SecondForm = 0.6f;

		private const int Salt = 400;

		/// The cell's buildings, among its features
		public static void Gather(CellPlan plan)
		{
			if (plan.surface == SphereSurface.Instance && PlanetVillages.Contains(plan.settlement))
			{
				Village(plan, Vector2.zero, float.PositiveInfinity);
				return;
			}
			// (a settlement's hero among a few of its houses, where nothing else is built yet: Heroes)
			if (plan.surface == SphereSurface.Instance && Heroes.Place(plan, out Heroes.Placed hero) && WorldSpecialPlaces.IsHero(hero.kind))
			{
				Village(plan, hero.at, Heroes.CoreReach);
				return;
			}
			if (plan.surface != SphereSurface.Instance || !PlanetTrial.Contains(plan.settlement))
			{
				return;
			}
			List<int> forms = TownForms.Of(Provinces.Of(plan.region, plan.seed.normalized));
			for (int p = 0; p < plan.plots.Count && forms.Count > 0; p++)
			{
				CellPlot plot = plan.plots[p];
				bool second = forms.Count > 1 && plot.ring >= OuterFrom && WoodStands.Hash(plan.cell, Salt, p) < SecondForm;
				int form = forms[second ? 1 : 0];
				WorldStreets.Bounds2(new List<Vector2>(plot.corners), out Vector2 axis, out Vector2 centre, out float length, out float width);
				Vector2 front = Front(plan, centre, new Vector2(-axis.y, axis.x));
				(float Width, float Depth, int Storeys) size = Fit(plot, TownForms.All[form], centre, axis, front, length, width, out bool fits);
				if (fits)
				{
					plan.features.Add(new CellFeature
					{
						kind = CellFeatureKind.TownBuilding, at = centre, facing = Mathf.Atan2(front.y, front.x), species = (byte)form,
						size = new Vector3(size.Width, size.Storeys, size.Depth), seed = (byte)((plan.cell + p) % 2),
					});
				}
			}
		}

		/// A village's earth houses, one a plot, each filling the largest rectangle that stands inside it, facing the nearer way; the
		/// province and the cell's climate go with it for the composer
		private static void Village(CellPlan plan, Vector2 near, float reach)
		{
			string province = Provinces.Of(plan.region, plan.seed.normalized);
			int index = System.Array.IndexOf(Provinces.Names, province);
			if (index < 0)
			{
				return;
			}
			float warmth = plan.band switch
			{
				HumbleAbode.ClimateBand.Polar or HumbleAbode.ClimateBand.Boreal => 0.2f,
				HumbleAbode.ClimateBand.Temperate => 0.5f,
				_ => 0.8f,
			};
			float wetness = plan.wetness < 0.34f ? 0.2f : plan.wetness < 0.67f ? 0.5f : 0.8f;
			for (int p = 0; p < plan.plots.Count; p++)
			{
				if (House(plan, plan.plots[p], out Vector2 centre, out Vector2 front, out Vector2 size) && (centre - near).magnitude <= reach)
				{
					plan.features.Add(new CellFeature
					{
						kind = CellFeatureKind.VillageBuilding, at = centre, facing = Mathf.Atan2(front.y, front.x), species = (byte)index,
						size = new Vector3(size.x, 1, size.y), seed = (byte)((plan.cell * 31 + p) % 251), warmth = warmth, wetness = wetness,
					});
				}
			}
		}

		/// The largest house a plot holds, as Village builds it: the plot's bounds shrunk until they stand inside it, 11 by 9.5 m at
		/// the least; false for a plot too small or too odd
		private static bool House(CellPlan plan, CellPlot plot, out Vector2 centre, out Vector2 front, out Vector2 size)
		{
			WorldStreets.Bounds2(new List<Vector2>(plot.corners), out Vector2 axis, out centre, out float length, out float width);
			front = Front(plan, centre, new Vector2(-axis.y, axis.x));
			for (float share = 0.95f; share > 0.6f; share -= 0.1f)
			{
				float hx = length * share / 2, hz = width * share / 2;
				bool inside = true;
				foreach ((float x, float z) in new[] { (-hx, -hz), (hx, -hz), (hx, hz), (-hx, hz) })
				{
					inside &= WorldStreets.Inside(plot.corners, centre + axis * x + front * z);
				}
				if (inside && hx * 2 >= 11 && hz * 2 >= 9.5f)
				{
					size = new Vector2(hx * 2, hz * 2);
					return true;
				}
			}
			size = Vector2.zero;
			return false;
		}

		/// How many houses would stand on the plots within reach of a point, clear of a disc round it (a hero's footprint), for Heroes
		public static int HousesNear(CellPlan plan, Vector2 at, float reach, float clear)
		{
			int houses = 0;
			foreach (CellPlot plot in plan.plots)
			{
				if (House(plan, plot, out Vector2 centre, out Vector2 _, out Vector2 _) && (centre - at).magnitude <= reach && (centre - at).magnitude >= clear)
				{
					houses++;
				}
			}
			return houses;
		}

		/// Which way across its plot a building faces: towards the nearer way
		private static Vector2 Front(CellPlan plan, Vector2 centre, Vector2 across)
		{
			float nearest = float.PositiveInfinity;
			Vector2 front = across;
			foreach (Vector2 side in new[] { across, -across })
			{
				foreach (CellPath path in plan.paths)
				{
					float distance = ClaimRules.Distance(centre + side * 3, path.a, path.b, out float _);
					if (distance < nearest)
					{
						nearest = distance;
						front = side;
					}
				}
			}
			return front;
		}

		/// The largest of a form's blocks standing inside a plot, its width along the plot's length
		private static (float Width, float Depth, int Storeys) Fit(CellPlot plot, TownForm form, Vector2 centre, Vector2 axis, Vector2 front, float length, float width, out bool fits)
		{
			for (int k = form.Sizes.Length - 1; k >= 0; k--)
			{
				(float Width, float Depth, int Storeys) size = form.Sizes[k];
				float hx = size.Width / 2 + Margin, hz = size.Depth / 2 + Margin;
				if (hx * 2 > length || hz * 2 > width)
				{
					continue;
				}
				bool inside = true;
				foreach ((float x, float z) in new[] { (-hx, -hz), (hx, -hz), (hx, hz), (-hx, hz) })
				{
					inside &= WorldStreets.Inside(plot.corners, centre + axis * x + front * z);
				}
				if (inside)
				{
					fits = true;
					return size;
				}
			}
			fits = false;
			return default;
		}
	}
}
