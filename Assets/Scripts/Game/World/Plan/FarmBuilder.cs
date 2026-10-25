using System;
using System.Collections.Generic;

namespace World
{
	/// Layer 5: the cells round each settlement are worked, grading outward: gardens, then fields, then pasture and
	/// coppice, then the wild. What each cell grows follows its biome and the province's habits. Each place also
	/// gets its industry where the ground suits it (hydro at a fall, wind on a ridge, salt pans on a dry shore), and
	/// each province a few things of its own (an observatory on its highest ground, a monastery somewhere remote).
	public static class FarmBuilder
	{
		public static void Build(PlanContext ctx)
		{
			PlanCell[] cells = ctx.Cells;
			PlanSettlement[] settlements = ctx.Plan.settlements;

			// Rings out from every settlement at once, so neighbours split the land between them fairly
			Queue<int> queue = new Queue<int>();
			int[] ring = new int[cells.Length];
			for (int c = 0; c < cells.Length; c++)
			{
				ring[c] = -1;
			}

			foreach (PlanSettlement s in settlements)
			{
				foreach (int c in s.cells)
				{
					ring[c] = 0;
					queue.Enqueue(c);
				}
			}

			while (queue.Count > 0)
			{
				int c = queue.Dequeue();
				PlanCell from = cells[c];
				PlanSettlement owner = settlements[from.owner];
				if (ring[c] >= Rings(owner.Kind))
				{
					continue;
				}

				foreach (int m in from.neighbours)
				{
					PlanCell to = cells[m];
					Biome b = (Biome)to.biome;
					if (!ctx.Claims.Free(m) || !to.Dry || b == Biome.Ice || b == Biome.Mountain)
					{
						continue;
					}

					int r = ring[c] + 1;
					ctx.Claims.Claim(m, ClaimKind.Farm, Designate(ctx, to, owner, r), owner.id, r);
					ring[m] = r;
					queue.Enqueue(m);
				}
			}

			int industry = 0;
			foreach (PlanSettlement s in settlements)
			{
				industry += Industry(ctx, s);
			}

			foreach (PlanProvince p in ctx.Plan.provinces)
			{
				industry += Specials(ctx, p);
			}

			int[] count = new int[Enum.GetValues(typeof(Use)).Length];
			foreach (PlanCell c in cells)
			{
				if (c.claim == (int)ClaimKind.Farm || c.claim == (int)ClaimKind.Industry)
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

			ctx.Log.Add($"Farms: {ctx.Claims.Count(ClaimKind.Farm)} cells, industry {industry} - " + string.Join(", ", parts));
		}

		/// How many rings out a place works: gardens, then fields (more for bigger places), then pasture
		public static int Rings(SettlementKind kind) => kind switch
		{
			SettlementKind.City => 5,
			SettlementKind.Town => 4,
			SettlementKind.Village => 3,
			_ => 1,
		};

		public static Use Designate(PlanContext ctx, PlanCell c, PlanSettlement owner, int ring)
		{
			string province = ctx.Plan.provinces[owner.province].name;
			if (owner.Kind == SettlementKind.ResearchStation || c.band >= 4)
			{
				return Use.Glasshouses;
			}

			if (ring == 1)
			{
				return c.band >= 3 ? Use.Glasshouses : Use.Gardens;
			}

			return ring < Rings(owner.Kind) ? Field(ctx, c, province) : Pasture(ctx, c, province);
		}

		/// A field: arable, rice, tea or trees, by the cell's biome and the province's habits
		private static Use Field(PlanContext ctx, PlanCell c, string province)
		{
			List<(Use Use, double Weight)> w = new List<(Use, double)>();
			if (c.slope > 24)
			{
				return Pasture(ctx, c, province);
			}

			switch ((Biome)c.biome)
			{
				case Biome.Paddy:
				case Biome.Rainforest:
				case Biome.Mangrove:
					w.Add((c.slope < 6 ? Use.Paddies : Use.TeaTerraces, 3));
					w.Add((c.slope < 6 ? Use.TeaTerraces : Use.Paddies, 1));
					w.Add((Use.Orchard, 0.7));
					break;
				case Biome.Savanna:
					w.Add((Use.Arable, 2));
					w.Add((Use.SolarFlowers, 0.6));
					w.Add((Use.DatePalms, 0.8));
					break;
				case Biome.Scrub:
					w.Add((Use.DatePalms, 2));
					w.Add((Use.SolarFlowers, 1));
					w.Add((Use.Vineyard, 0.6));
					break;
				case Biome.Olive:
					w.Add((Use.OliveGrove, 2.5));
					w.Add((Use.Vineyard, 1.5));
					w.Add((Use.Arable, 1));
					break;
				case Biome.Broadleaf:
					w.Add((Use.Orchard, 1.5));
					w.Add((Use.Arable, 1.5));
					w.Add((c.band == 1 && c.wetness < 0.7 ? Use.Vineyard : Use.Dairy, 1));
					break;
				case Biome.Meadow:
					w.Add((Use.Arable, 2.5));
					w.Add((Use.Orchard, 1));
					w.Add((Use.Dairy, 1));
					break;
				case Biome.Heath:
					w.Add((Use.Arable, 1));
					w.Add((Use.Sheepfold, 1.5));
					break;
				case Biome.Conifer:
				case Biome.Bog:
				case Biome.Tundra:
					w.Add((Use.Arable, 1));
					w.Add((Use.Glasshouses, 1));
					break;
				default:
					w.Add((Use.Arable, 1));
					break;
			}

			switch (province)
			{
				case "Appleforth":
					w.Add((Use.Orchard, 3));
					break;
				case "Dryfield":
					w.Add((c.wetness < 0.4 ? Use.DatePalms : Use.OliveGrove, 2));
					w.Add((Use.SolarFlowers, 0.8));
					break;
				case "Thwaite":
					w.Add((c.slope < 6 ? Use.Paddies : Use.TeaTerraces, 2.5));
					break;
				case "Carrowmoor":
					w.Add((Use.Dairy, 1.2));
					break;
				case "Saltmere":
					if (c.coast || c.river > 0)
					{
						w.Add((Use.FishPonds, 1.2));
					}

					w.Add((Use.Arable, 1));
					break;
			}

			return Pick(w, ctx.Seed, c.id, 51);
		}

		/// The outer ring: pasture, coppice, ponds
		private static Use Pasture(PlanContext ctx, PlanCell c, string province)
		{
			Biome b = (Biome)c.biome;
			if (province == "Thwaite" && (b == Biome.Rainforest || b == Biome.Paddy))
			{
				return Use.Bamboo;
			}

			if (c.slope > 18 || b == Biome.Heath)
			{
				return Use.Sheepfold;
			}

			if (b == Biome.Broadleaf || b == Biome.Conifer || b == Biome.Rainforest)
			{
				return Use.Coppice;
			}

			if ((c.river > 0 || c.coast) && c.slope < 4 && c.wetness > 0.55)
			{
				return Use.FishPonds;
			}

			if (b == Biome.Meadow && c.wetness > 0.5)
			{
				return Use.Dairy;
			}

			return Use.RoughPasture;
		}

		private static Use Pick(List<(Use Use, double Weight)> w, int seed, int cell, int salt)
		{
			double total = 0;
			foreach ((Use _, double weight) in w)
			{
				total += weight;
			}

			double r = PlanRandom.Unit(seed, cell, salt) * total;
			foreach ((Use use, double weight) in w)
			{
				r -= weight;
				if (r < 0)
				{
					return use;
				}
			}

			return w[w.Count - 1].Use;
		}

		/// A place's industry: one for a village, two for a town, three for a city, each where the ground suits it,
		/// never two of a kind. Returns how many were placed
		private static int Industry(PlanContext ctx, PlanSettlement s)
		{
			PlanCell[] cells = ctx.Cells;
			int wanted = s.Kind switch
			{
				SettlementKind.City => 3,
				SettlementKind.Town => 2,
				SettlementKind.Village => 1,
				_ => 0,
			};
			List<(double Score, Use Use, int Cell)> options = new List<(double, Use, int)>();
			foreach (PlanCell c in cells)
			{
				if (c.owner != s.id || c.claim != (int)ClaimKind.Farm || c.ring < 2)
				{
					continue;
				}

				double noise = PlanRandom.Unit(ctx.Seed, c.id, 61) * 0.2;
				if (c.river > 0 && c.slope > 5)
				{
					options.Add((2 + c.flow + noise, Use.SmallHydro, c.id));
				}

				bool ridge = c.height > 120;
				foreach (int m in c.neighbours)
				{
					ridge &= cells[m].height <= c.height + 2;
				}

				if (ridge)
				{
					options.Add((1.8 + noise, Use.WindFarm, c.id));
				}

				if (c.slope > 12 || c.peak - c.height > 25)
				{
					options.Add((1.2 + c.slope / 30 + noise, Use.Quarry, c.id));
				}

				if (c.band <= 1 && c.wetness < 0.5 && c.slope < 5)
				{
					options.Add((1.5 + noise, Use.SolarFlowers, c.id));
				}

				if (c.coast && c.height < 10 && c.slope < 5 && c.band <= 2 && c.wetness < 0.7)
				{
					options.Add((1.7 + noise, Use.SaltPans, c.id));
				}

				if ((Biome)c.biome == Biome.Conifer || (Biome)c.biome == Biome.Broadleaf)
				{
					options.Add((1.1 + noise, Use.TimberYard, c.id));
				}

				if (c.river > 0 && c.slope < 4 && c.band >= 1)
				{
					options.Add((1.0 + noise, Use.BrickWorks, c.id));
				}

				if (s.Kind == SettlementKind.City && c.ring == 2 && c.slope < 5)
				{
					options.Add((1.3 + noise, Use.RailDepot, c.id));
				}

				if (s.Kind != SettlementKind.Village && c.band >= 3)
				{
					options.Add((1.4 + noise, Use.Glasshouses, c.id));
				}
			}

			// Kelp lines off a shore the place works
			foreach (PlanCell c in cells)
			{
				if (c.owner != s.id || !c.coast)
				{
					continue;
				}

				foreach (int m in c.neighbours)
				{
					if (cells[m].sea && cells[m].use == (int)Use.Sea && cells[m].band <= 3)
					{
						options.Add((1.6 + PlanRandom.Unit(ctx.Seed, m, 62) * 0.2, Use.Kelp, m));
					}
				}
			}

			options.Sort((a, b) => b.Score.CompareTo(a.Score) != 0 ? b.Score.CompareTo(a.Score) : a.Cell.CompareTo(b.Cell));
			HashSet<Use> done = new HashSet<Use>();
			HashSet<int> usedCells = new HashSet<int>();
			int placed = 0;
			foreach ((double _, Use use, int cell) in options)
			{
				if (placed >= wanted)
				{
					break;
				}

				if (done.Contains(use) || usedCells.Contains(cell))
				{
					continue;
				}

				ctx.Claims.Redesignate(cell, ClaimKind.Industry, use);
				cells[cell].owner = s.id;
				done.Add(use);
				usedCells.Add(cell);
				placed++;
			}

			return placed;
		}

		/// A province's own places, outside any settlement's land: an observatory on its highest free ground, a
		/// monastery as far from everyone as decent ground allows, and a festival ground, research campus or seed
		/// bank where the province's character wants one
		private static int Specials(PlanContext ctx, PlanProvince p)
		{
			PlanCell[] cells = ctx.Cells;
			int placed = 0;
			int highest = -1, remote = -1, festival = -1;
			double remoteMetres = 0, festivalScore = 0;
			foreach (PlanCell c in cells)
			{
				if (c.province != p.id || !ctx.Claims.Free(c.id) || !c.Dry || (Biome)c.biome == Biome.Ice)
				{
					continue;
				}

				if (highest < 0 || c.peak > cells[highest].peak)
				{
					highest = c.id;
				}

				if (c.slope < 12)
				{
					double nearest = double.MaxValue;
					foreach (PlanSettlement s in ctx.Plan.settlements)
					{
						nearest = Math.Min(nearest, ctx.Metres(c.Direction, new Vec3(s.x, s.y, s.z)));
					}

					if (nearest > remoteMetres && c.height > 60)
					{
						remoteMetres = nearest;
						remote = c.id;
					}

					if (nearest < 900 && c.slope < 4 && (Biome)c.biome != Biome.Bog)
					{
						double score = 1 / (1 + c.slope) + PlanRandom.Unit(ctx.Seed, c.id, 71) * 0.1;
						if (score > festivalScore)
						{
							festivalScore = score;
							festival = c.id;
						}
					}
				}
			}

			if (highest >= 0 && ctx.Claims.Claim(highest, ClaimKind.Industry, Use.Observatory))
			{
				placed++;
			}

			if (remote >= 0 && ctx.Claims.Claim(remote, ClaimKind.Industry, Use.Monastery))
			{
				placed++;
			}

			Use extra = p.name == SettlementBuilder.Polar ? Use.SeedBank : p.name == "Carrowmoor" ? Use.ResearchCampus : Use.FestivalGround;
			if (festival >= 0 && ctx.Claims.Claim(festival, ClaimKind.Industry, extra))
			{
				placed++;
			}

			// A research campus beside the polar city, where the stations report to
			if (p.name == SettlementBuilder.Polar)
			{
				foreach (PlanSettlement s in ctx.Plan.settlements)
				{
					if (s.province != p.id || s.Kind != SettlementKind.City)
					{
						continue;
					}

					foreach (PlanCell c in cells)
					{
						if (c.owner == s.id && c.ring == 2 && c.claim == (int)ClaimKind.Farm)
						{
							ctx.Claims.Redesignate(c.id, ClaimKind.Industry, Use.ResearchCampus);
							placed++;
							break;
						}
					}
				}
			}

			return placed;
		}
	}
}
