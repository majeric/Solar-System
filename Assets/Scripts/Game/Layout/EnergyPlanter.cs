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

		/// Kerr's seeding alone, over the whole cell: every rule is in Can Grow, so it grows round them, and what it grows
		/// stands as it fell, jittered in its lattice square, its species by seed
		[CodeReload(RequireMainThread = false)]
		public static void Plant(List<WoodPlant> plants, CellPlan plan, WoodGround ground, WoodRecipe recipe, ClaimRules rules, Func<Vector2, bool> fertile)
		{
			int cell = plan.cell;
			Vector3[] cells = new Vector3[ground.Points.Count];
			bool[] canGrow = new bool[cells.Length];
			for (int i = 0; i < cells.Length; i++)
			{
				Vector2 p = ground.Points[i];
				cells[i] = new Vector3(p.x, 0, p.y);
				canGrow[i] = fertile(p);
			}
			int[] rounds = KerrSeedingNode.Grow(cells, canGrow, recipe.stands, recipe.seedRadius, recipe.seedStrength, recipe.seedDecay, recipe.fill, 40, cell, out int _, out float _);
			for (int i = 0; i < rounds.Length; i++)
			{
				if (rounds[i] >= 0)
				{
					Vector2 at = ground.Points[i] + new Vector2(WoodStands.Hash(cell, 80, i) - 0.5f, WoodStands.Hash(cell, 81, i) - 0.5f) * (WoodGround.Step * 0.7f);
					WoodStands.Add(plants, cell, i, recipe.trees, WoodStands.Clear(plan, at, rules) ? at : ground.Points[i], 1, false);
				}
			}
		}
	}
}
