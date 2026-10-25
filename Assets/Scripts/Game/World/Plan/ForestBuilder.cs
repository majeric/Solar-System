using System;
using System.Collections.Generic;

namespace World
{
	/// Layer 6: whatever land is left becomes the province's own forests and wild, by biome: a mangrove on the
	/// tropical shore, a bamboo grove in Thwaite, a beech hanger in Carrowmoor, a pine wood in the north. It reads the
	/// claims map, so a wood stops where the fields and the towns start, and the cells along that line are marked
	/// for a tended edge (a ride, a hedge, a row of standards) rather than trees up to the walls.
	public static class ForestBuilder
	{
		public static void Build(PlanContext ctx)
		{
			PlanCell[] cells = ctx.Cells;
			foreach (PlanCell c in cells)
			{
				if (!ctx.Claims.Free(c.id) || !c.Dry)
				{
					continue;
				}

				string province = c.province >= 0 ? ctx.Plan.provinces[c.province].name : "";
				double noise = PlanRandom.Smooth(c.Direction, ctx.Ground.Radius, 400, ctx.Seed + 3);
				Use use = Cover((Biome)c.biome, province, noise, c.band);
				bool wood = use >= Use.Rainforest && use <= Use.BirchWood;
				ctx.Claims.Claim(c.id, wood ? ClaimKind.Forest : ClaimKind.Wild, use);
			}

			int edges = 0;
			foreach (PlanCell c in cells)
			{
				if (c.claim != (int)ClaimKind.Forest && c.claim != (int)ClaimKind.Wild)
				{
					continue;
				}

				foreach (int m in c.neighbours)
				{
					ClaimKind k = (ClaimKind)cells[m].claim;
					if (k == ClaimKind.Settlement || k == ClaimKind.Farm || k == ClaimKind.Ancient || (k == ClaimKind.Industry && cells[m].Dry))
					{
						c.edge = true;
					}
				}

				if (c.edge)
				{
					edges++;
				}
			}

			int[] count = new int[Enum.GetValues(typeof(Use)).Length];
			foreach (PlanCell c in cells)
			{
				if (c.claim == (int)ClaimKind.Forest || c.claim == (int)ClaimKind.Wild)
				{
					count[c.use]++;
				}
			}

			List<string> parts = new List<string>();
			for (int u = 0; u < count.Length; u++)
			{
				if (count[u] > 0)
				{
					parts.Add($"{(Use)u} {count[u]}");
				}
			}

			ctx.Log.Add($"Forests {ctx.Claims.Count(ClaimKind.Forest)}, wild {ctx.Claims.Count(ClaimKind.Wild)}, tended edges {edges} - " +
			            string.Join(", ", parts));
		}

		/// What a free cell grows: its biome's woodland or open wild, in the province's own kind
		public static Use Cover(Biome biome, string province, double noise, int band)
		{
			switch (biome)
			{
				case Biome.Rainforest:
				case Biome.Paddy:
					return province == "Thwaite" && noise > 0.55 ? Use.BambooGrove : Use.Rainforest;
				case Biome.Mangrove:
					return Use.Mangrove;
				case Biome.Savanna:
					return noise > 0.7 ? Use.EvergreenWood : Use.WildSavanna;
				case Biome.Scrub:
					return Use.WildScrub;
				case Biome.Olive:
					return noise > 0.6 ? Use.EvergreenWood : Use.WildScrub;
				case Biome.Broadleaf:
					if (band <= 1)
					{
						return Use.EvergreenWood;
					}

					return province == "Carrowmoor" || noise > 0.6 ? Use.BeechHanger : Use.OakWood;
				case Biome.Meadow:
					return noise > 0.62 ? Use.OakWood : Use.WildMeadow;
				case Biome.Heath:
					return noise > 0.7 ? Use.BirchWood : Use.WildHeath;
				case Biome.Conifer:
					return noise > 0.65 ? Use.BirchWood : Use.PineWood;
				case Biome.Bog:
					return Use.WildBog;
				case Biome.Tundra:
					return Use.WildTundra;
				case Biome.Ice:
					return Use.Ice;
				case Biome.Mountain:
					return Use.Fell;
				default:
					return Use.WildMeadow;
			}
		}
	}
}
