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

		/// A solar garden's panels, many copies of one flower gathered by Kerr's seeding over a coarse lattice, so they fall in
		/// loose patches with ground between them. The rules and the cell's edge are in Can Grow; the oldest panels stand
		/// first, and one that would touch its neighbour's head doesn't stand. Each opens towards the equator, facing the
		/// way the marker says, turned and tilted a little by its own seed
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
			int row = 0;
			for (float y = low.y; y <= high.y; y += tuned.spacing)
			{
				for (float x = low.x + (row % 2) * tuned.spacing / 2; x <= high.x; x += tuned.spacing)
				{
					int n = spots.Count;
					spots.Add(new Vector2(x, y) + new Vector2(WoodStands.Hash(cell, 140, n) - 0.5f, WoodStands.Hash(cell, 141, n) - 0.5f) * (tuned.spacing * tuned.jitter));
				}
				row++;
			}
			Vector3[] cells = new Vector3[spots.Count];
			bool[] canGrow = new bool[cells.Length];
			for (int i = 0; i < cells.Length; i++)
			{
				cells[i] = new Vector3(spots[i].x, 0, spots[i].y);
				canGrow[i] = EnergyGardens.Fits(plan, spots[i], EnergyGardens.PanelRoom, rules);
			}
			int[] rounds = KerrSeedingNode.Grow(cells, canGrow, tuned.firstPanels, tuned.seedRadius, tuned.seedStrength, tuned.seedDecay, tuned.cover, 40, cell, out int _, out float _);
			List<int> order = new List<int>();
			for (int i = 0; i < rounds.Length; i++)
			{
				if (rounds[i] >= 0)
				{
					order.Add(i);
				}
			}
			order.Sort((a, b) => rounds[a] != rounds[b] ? rounds[a].CompareTo(rounds[b]) : a.CompareTo(b));
			List<(Vector2 at, float radius)> standing = new List<(Vector2, float)>();
			foreach (int i in order)
			{
				float scale = Mathf.Lerp(tuned.smallest, tuned.largest, WoodStands.Hash(cell, 142, i));
				float radius = scale * EnergyGardens.HeadRadius;
				bool free = true;
				foreach ((Vector2 at, float other) in standing)
				{
					free &= (at - spots[i]).magnitude >= radius + other;
				}
				if (!free)
				{
					continue;
				}
				standing.Add((spots[i], radius));
				float turned = facing + Mathf.PI + (WoodStands.Hash(cell, 143, i) - 0.5f) * 2 * tuned.turn * Mathf.Deg2Rad;
				float tilt = Mathf.Lerp(tuned.leastTilt, tuned.mostTilt, WoodStands.Hash(cell, 144, i));
				features.Add(new CellFeature { kind = CellFeatureKind.SolarStem, at = spots[i], facing = turned, scale = scale });
				features.Add(new CellFeature { kind = CellFeatureKind.SolarHead, at = spots[i], facing = turned, scale = scale, tilt = tilt });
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
