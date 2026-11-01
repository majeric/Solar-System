using System.Collections.Generic;
using System.IO;
using HumbleAbode;
using NUnit.Framework;
using UnityEngine;

namespace Layout
{
	/// The woods' planner over real cells on level ground: every recipe finds its models' place, no plant stands where the
	/// rule table keeps trees off, and a cell contains its wood rather than being filled by it
	public class WoodStandsTests
	{
		private const string Folder = "Assets/Generated/Layout/Humble Abode";

		[Test]
		public void NoPlantStandsWhereTheRulesKeepItOff()
		{
			WorldCover cover = WorldCover.FromBytes(File.ReadAllBytes($"{Folder} Cover.bytes"));
			WorldLandUse landUse = WorldLandUse.FromBytes(File.ReadAllBytes($"{Folder} Land Use.bytes"));
			ClaimRules rules = ClaimRules.Load("Humble Abode");
			using CellPack.Reader reader = new CellPack.Reader($"{Folder} Cells Plan.pack");
			int tested = 0, plants = 0;
			float fullest = 0;
			for (int c = 0; c < cover.Covers.Length && tested < 400; c += 7)
			{
				if (!WoodRecipes.Holds(landUse.Uses[c], cover.Covers[c]))
				{
					continue;
				}
				CellPlan plan = reader.Read(c);
				WoodRecipe recipe = WoodRecipes.For(plan.cover, plan.band, landUse.Reach[c]);
				WoodGround ground = WoodGround.Over(plan);
				ground.Metres = new float[ground.Points.Count];
				for (int i = 0; i < ground.Metres.Length; i++)
				{
					ground.Metres[i] = 6200;
				}
				List<WoodPlant> grown = WoodStands.Plan(plan, ground, recipe, rules, 6000, 0, 6);
				foreach (WoodPlant plant in grown)
				{
					// (an old tree the plan names stands on its own spot, which keeps other trees off)
					if (plan.specials.Exists(special => special.at == plant.at))
					{
						continue;
					}
					Assert.IsTrue(rules.Allows(plan, plant.at, Occupant.Tree), $"cell {c}: {plant.model} at {plant.at} stands where the rules keep trees off");
				}
				fullest = Mathf.Max(fullest, grown.Count * 25f / Mathf.Max(1, ground.Points.Count * WoodGround.Step * WoodGround.Step));
				plants += grown.Count;
				tested++;
			}
			Assert.Greater(tested, 50, "too few wooded cells tested");
			Assert.Greater(plants, tested * 5, "the woods grew next to nothing");
			Assert.Less(fullest, 1, "a wood filled its cell");
		}
	}
}
