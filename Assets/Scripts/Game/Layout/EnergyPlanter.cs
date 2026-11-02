using System;
using System.Collections.Generic;
using Heliopause.GeometryNodes;
using Unity.Pipeline.CodeReload;
using UnityEngine;

namespace Layout
{
	/// The planting of an Energy garden, on its own so that it can be reloaded in play (Unity's code reload, Majeric, 2026-11-02):
	/// a reloaded body reaches only public members, and the woods plan on workers, so it stays off the main thread. Not a
	/// static class, whose methods the reload refuses
	public class EnergyPlanter
	{
#if UNITY_EDITOR || DEVELOPMENT_BUILD
		/// Named so that this assembly references the code reload's runtime: the attribute lives in an assembly of its own, the
		/// compiler drops a reference nothing uses, and without it the method is never woven (a warning in the editor's log)
		public static readonly Type Runtime = typeof(CodeReloadRegistry);
#endif

		/// A solar garden's panels: three to six at full size, spread across the cell (Majeric, 2026-11-02: "Don't change the
		/// panel sizes. Just put 3-6 distributed in the space"). Each new one takes the farthest from those standing of a
		/// dozen seeded spots with room (best candidate sampling, as seeding gathers and these spread), so they're apart
		/// but not even. The marker's facing only turns them on their masts: the sun sets where they look (SolarFlowers)
		[CodeReload(RequireMainThread = false)]
		public static void Panels(List<CellFeature> features, CellPlan plan, ClaimRules rules, float facing)
		{
			LiveTuning.SolarPanels tuned = LiveTuning.Panels;
			int cell = plan.cell;
			Vector2 low = Vector2.positiveInfinity, high = Vector2.negativeInfinity;
			foreach (Vector2 corner in plan.corners)
			{
				low = Vector2.Min(low, corner);
				high = Vector2.Max(high, corner);
			}
			List<Vector2> spots = new List<Vector2>();
			int tried = 0;
			for (float y = low.y; y <= high.y; y += tuned.spacing)
			{
				for (float x = low.x; x <= high.x; x += tuned.spacing)
				{
					Vector2 spot = new Vector2(x, y) + new Vector2(WoodStands.Hash(cell, 140, tried) - 0.5f, WoodStands.Hash(cell, 141, tried) - 0.5f) * tuned.spacing;
					tried++;
					if (EnergyGardens.Fits(plan, spot, EnergyGardens.PanelRoom, rules))
					{
						spots.Add(spot);
					}
				}
			}
			int count = tuned.fewest + (int)(WoodStands.Hash(cell, 142) * (tuned.most - tuned.fewest + 1));
			List<Vector2> standing = new List<Vector2>();
			for (int n = 0; n < count && spots.Count > 0; n++)
			{
				Vector2 best = Vector2.zero;
				float farthest = -1;
				for (int t = 0; t < 12; t++)
				{
					Vector2 spot = spots[(int)(WoodStands.Hash(cell, 143 + n, t) * spots.Count) % spots.Count];
					float nearest = float.MaxValue;
					foreach (Vector2 other in standing)
					{
						nearest = Mathf.Min(nearest, (other - spot).magnitude);
					}
					if (nearest > farthest)
					{
						farthest = nearest;
						best = spot;
					}
				}
				if (farthest < EnergyGardens.HeadRadius * 2)
				{
					break;
				}
				standing.Add(best);
				foreach (CellFeatureKind part in new[] { CellFeatureKind.SolarStem, CellFeatureKind.SolarHead, CellFeatureKind.SolarPetal, CellFeatureKind.SolarTruss })
				{
					features.Add(new CellFeature { kind = part, at = best, facing = facing + Mathf.PI });
				}
			}
		}

		/// By chance a bench or two near the cell's edge, looking in over the panels (Majeric, 2026-11-02): tried at seeded
		/// spots along the edges, and left out if none has room. A garden with no panels gets none
		[CodeReload(RequireMainThread = false)]
		public static void Benches(List<CellFeature> features, CellPlan plan, ClaimRules rules)
		{
			LiveTuning.SolarPanels tuned = LiveTuning.Panels;
			int cell = plan.cell;
			Vector2 centre = Vector2.zero;
			int panels = 0;
			foreach (CellFeature feature in features)
			{
				if (feature.kind == CellFeatureKind.SolarStem)
				{
					centre += feature.at;
					panels++;
				}
			}
			if (panels == 0 || WoodStands.Hash(cell, 150) >= tuned.benchChance)
			{
				return;
			}
			centre /= panels;
			int count = WoodStands.Hash(cell, 151) < tuned.secondBench ? 2 : 1;
			int sides = plan.corners.Length;
			for (int t = 0; t < 60 && count > 0; t++)
			{
				int k = (int)(WoodStands.Hash(cell, 152, t) * sides) % sides;
				Vector2 edge = Vector2.Lerp(plan.corners[k], plan.corners[(k + 1) % sides], Mathf.Lerp(0.2f, 0.8f, WoodStands.Hash(cell, 153, t)));
				Vector2 at = edge + (centre - edge).normalized * Mathf.Lerp(6, 11, WoodStands.Hash(cell, 154, t));
				if (EnergyGardens.BenchFits(features, plan, at, rules))
				{
					Vector2 look = centre - at;
					features.Add(new CellFeature { kind = CellFeatureKind.Bench, at = at, facing = Mathf.Atan2(look.y, look.x) });
					count--;
				}
			}
		}

		/// Kerr's seeding alone, over the whole cell, on points scattered two lattice steps wide so no rows read from above:
		/// every rule is in Can Grow, so it grows round them, and what it grows stands as it fell, its species by seed
		[CodeReload(RequireMainThread = false)]
		public static void Plant(List<WoodPlant> plants, CellPlan plan, WoodGround ground, WoodRecipe recipe, ClaimRules rules, Func<Vector2, bool> fertile)
		{
			int cell = plan.cell;
			Vector2[] spots = new Vector2[ground.Points.Count];
			Vector3[] cells = new Vector3[spots.Length];
			bool[] canGrow = new bool[spots.Length];
			for (int i = 0; i < spots.Length; i++)
			{
				spots[i] = ground.Points[i] + new Vector2(WoodStands.Hash(cell, 80, i) - 0.5f, WoodStands.Hash(cell, 81, i) - 0.5f) * (WoodGround.Step * 2);
				cells[i] = new Vector3(spots[i].x, 0, spots[i].y);
				canGrow[i] = fertile(spots[i]);
			}
			int[] rounds = KerrSeedingNode.Grow(cells, canGrow, recipe.stands, recipe.seedRadius, recipe.seedStrength, recipe.seedDecay, recipe.fill, 40, cell, out int _, out float _);
			for (int i = 0; i < rounds.Length; i++)
			{
				if (rounds[i] >= 0)
				{
					WoodStands.Add(plants, cell, i, recipe.trees, spots[i], 1, false);
				}
			}
		}
	}
}
