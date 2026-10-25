using System;
using System.Collections.Generic;

namespace World
{
	/// Layer 4: settlements claimed from the cells, a city 3 adjacent cells, a town 2, a village 1. Each province
	/// gets 2 cities, 4 to 6 towns and 5 to 10 villages (Wintermarch 1 city, 2 towns and research stations), chosen
	/// by suitability (flat, near water, not under ice) and spaced apart, cities on the best ground. The elevator's
	/// foot is a city wherever its province is. Each gets a name in its province's style, a pad and a hero.
	public static class SettlementBuilder
	{
		public const string Polar = "Wintermarch";

		public static void Build(PlanContext ctx)
		{
			PlanCell[] cells = ctx.Cells;
			GroundField g = ctx.Ground;
			List<PlanSettlement> settlements = new List<PlanSettlement>();
			double[] score = new double[cells.Length];
			for (int c = 0; c < cells.Length; c++)
			{
				score[c] = Suitability(ctx, cells[c]);
			}

			// The elevator's foot: its own cell and the two best beside it
			int elevatorCell = ctx.CellOf[g.IndexOf(g.Elevator)];
			List<int> foot = new List<int> { elevatorCell };
			foot.AddRange(BestNeighbours(ctx, elevatorCell, score, 2, true));
			PlanSettlement elevatorCity = Make(ctx, settlements, SettlementKind.City, cells[elevatorCell].province, foot);
			elevatorCity.elevator = true;

			foreach (PlanProvince province in ctx.Plan.provinces)
			{
				bool polar = province.name == Polar;
				double areaM2 = province.area * 1e6;
				int cities = polar ? 1 : 2;
				int towns = polar ? 2 : Clamp((int)Math.Round(province.area / 8), 4, 6);
				int villages = polar ? Clamp((int)Math.Round(province.area / 5), 3, 5) : Clamp((int)Math.Round(province.area / 4), 5, 10);
				double spacing = Math.Max(450, Math.Min(1400, Math.Sqrt(areaM2 / (cities + towns + villages)) * 0.62));

				for (int i = 0; i < settlements.Count; i++)
				{
					if (settlements[i].province == province.id && settlements[i].Kind == SettlementKind.City)
					{
						cities--;
					}
				}

				Place(ctx, settlements, province.id, SettlementKind.City, cities, 3, spacing, score);
				Place(ctx, settlements, province.id, SettlementKind.Town, towns, 2, spacing, score);
				Place(ctx, settlements, province.id, polar ? SettlementKind.ResearchStation : SettlementKind.Village, villages, 1, spacing, score);
			}

			Name(ctx, settlements);
			foreach (PlanSettlement s in settlements)
			{
				s.hero = Hero(ctx, s);
				PlanProvince p = ctx.Plan.provinces[s.province];
				switch (s.Kind)
				{
					case SettlementKind.City:
						p.cities++;
						break;
					case SettlementKind.Town:
						p.towns++;
						break;
					case SettlementKind.Village:
						p.villages++;
						break;
					default:
						p.stations++;
						break;
				}
			}

			ctx.Plan.settlements = settlements.ToArray();
			List<string> parts = new List<string>();
			foreach (PlanProvince p in ctx.Plan.provinces)
			{
				parts.Add($"{p.name} {p.cities}/{p.towns}/{p.villages + p.stations}");
			}

			ctx.Log.Add($"Settlements: {settlements.Count} (cities/towns/villages or stations) " + string.Join(", ", parts));
		}

		private static int Clamp(int v, int lo, int hi) => Math.Max(lo, Math.Min(hi, v));

		/// How good a cell is to build on: flat, dry, near water, not under ice. 0 for a cell nobody can build on
		public static double Suitability(PlanContext ctx, PlanCell c)
		{
			if (!c.Dry || c.land < 0.85f || c.height < 2 || c.slope > 15)
			{
				return 0;
			}

			Biome b = (Biome)c.biome;
			if (b == Biome.Ice || b == Biome.Mountain || b == Biome.Bog || b == Biome.Mangrove)
			{
				return 0;
			}

			double water = c.river > 0 || c.coast ? 1 : 0;
			foreach (int m in c.neighbours)
			{
				PlanCell n = ctx.Cells[m];
				if (n.lake || n.river > 0)
				{
					water = Math.Max(water, 0.7);
				}
			}

			return Math.Exp(-c.slope / 6.0) * (1 + 0.6 * water) * (0.9 + 0.2 * PlanRandom.Unit(ctx.Seed, c.id, 41));
		}

		private static List<int> BestNeighbours(PlanContext ctx, int cell, double[] score, int count, bool anyGround)
		{
			List<int> options = new List<int>();
			foreach (int m in ctx.Cells[cell].neighbours)
			{
				PlanCell n = ctx.Cells[m];
				if (ctx.Claims.Free(m) && n.province == ctx.Cells[cell].province && (score[m] > 0 || anyGround && n.Dry))
				{
					options.Add(m);
				}
			}

			options.Sort((a, b) => score[b].CompareTo(score[a]) != 0 ? score[b].CompareTo(score[a]) : a.CompareTo(b));
			return options.GetRange(0, Math.Min(count, options.Count));
		}

		/// Places up to a number of settlements of one kind in a province, best ground first, keeping them apart;
		/// the spacing gives way a little at a time if the province runs out of room
		private static void Place(PlanContext ctx, List<PlanSettlement> settlements, int province, SettlementKind kind,
			int wanted, int size, double spacing, double[] score)
		{
			if (wanted <= 0)
			{
				return;
			}

			PlanCell[] cells = ctx.Cells;
			List<(double Score, List<int> Cells)> options = new List<(double, List<int>)>();
			for (int c = 0; c < cells.Length; c++)
			{
				if (cells[c].province != province || score[c] <= 0 || !ctx.Claims.Free(c))
				{
					continue;
				}

				List<int> group = new List<int> { c };
				group.AddRange(BestNeighbours(ctx, c, score, size - 1, false));
				if (group.Count < size)
				{
					continue;
				}

				double total = 0;
				foreach (int m in group)
				{
					total += score[m];
				}

				options.Add((total / size, group));
			}

			options.Sort((a, b) => b.Score.CompareTo(a.Score) != 0 ? b.Score.CompareTo(a.Score) : a.Cells[0].CompareTo(b.Cells[0]));
			int placed = 0;
			for (double apart = spacing; placed < wanted && apart > spacing * 0.3; apart *= 0.8)
			{
				foreach ((double _, List<int> group) in options)
				{
					if (placed >= wanted)
					{
						break;
					}

					bool free = true;
					foreach (int m in group)
					{
						free &= ctx.Claims.Free(m);
					}

					if (!free || !FarEnough(ctx, settlements, group, kind, apart))
					{
						continue;
					}

					Make(ctx, settlements, kind, province, group);
					placed++;
				}
			}
		}

		/// Cities keep further from everything than towns, and towns than villages
		private static bool FarEnough(PlanContext ctx, List<PlanSettlement> settlements, List<int> group, SettlementKind kind, double apart)
		{
			Vec3 centre = Centre(ctx, group);
			foreach (PlanSettlement s in settlements)
			{
				double need = apart * Math.Max(Reach(kind), Reach(s.Kind));
				if (ctx.Metres(centre, new Vec3(s.x, s.y, s.z)) < need)
				{
					return false;
				}
			}

			return true;
		}

		private static double Reach(SettlementKind kind) => kind switch
		{
			SettlementKind.City => 1.6,
			SettlementKind.Town => 1.2,
			_ => 1.0,
		};

		private static Vec3 Centre(PlanContext ctx, List<int> group)
		{
			Vec3 sum = new Vec3(0, 0, 0);
			foreach (int m in group)
			{
				sum += ctx.Cells[m].Direction;
			}

			return sum.Normalised;
		}

		private static PlanSettlement Make(PlanContext ctx, List<PlanSettlement> settlements, SettlementKind kind, int province, List<int> group)
		{
			Use use = kind switch
			{
				SettlementKind.City => Use.City,
				SettlementKind.Town => Use.Town,
				SettlementKind.Village => Use.Village,
				_ => Use.ResearchStation,
			};
			int id = settlements.Count;
			foreach (int m in group)
			{
				ctx.Claims.Claim(m, ClaimKind.Settlement, use, id);
			}

			Vec3 centre = Centre(ctx, group);
			Vec3 pad = Pad(ctx, group, id);
			PlanSettlement s = new PlanSettlement
			{
				id = id,
				kind = (int)kind,
				province = province,
				cells = group.ToArray(),
				x = (float)centre.X,
				y = (float)centre.Y,
				z = (float)centre.Z,
				padX = (float)pad.X,
				padY = (float)pad.Y,
				padZ = (float)pad.Z,
			};
			settlements.Add(s);
			return s;
		}

		/// The landing pad: in the flattest of the settlement's cells, pushed out towards its flattest free
		/// neighbour, so the pad sits at the edge of the place and not in its middle
		private static Vec3 Pad(PlanContext ctx, List<int> group, int id)
		{
			int flattest = group[0];
			foreach (int m in group)
			{
				if (ctx.Cells[m].slope < ctx.Cells[flattest].slope)
				{
					flattest = m;
				}
			}

			int outward = -1;
			foreach (int m in ctx.Cells[flattest].neighbours)
			{
				if (!group.Contains(m) && ctx.Cells[m].Dry && (outward < 0 || ctx.Cells[m].slope < ctx.Cells[outward].slope))
				{
					outward = m;
				}
			}

			Vec3 here = ctx.Cells[flattest].Direction;
			return outward < 0 ? here : (here + (ctx.Cells[outward].Direction - here) * 0.4).Normalised;
		}

		/// Names: the old names first, where an old place of the same kind lay in the same province (nearest first),
		/// then new names in the province's style
		private static void Name(PlanContext ctx, List<PlanSettlement> settlements)
		{
			HashSet<string> taken = new HashSet<string>();
			bool[] used = new bool[ctx.Ground.Places.Length];
			foreach (PlanSettlement s in settlements)
			{
				string want = s.Kind switch
				{
					SettlementKind.City => "city",
					SettlementKind.Town => "town",
					SettlementKind.Village => "village",
					_ => "post",
				};
				int best = -1;
				double bestMetres = double.MaxValue;
				for (int p = 0; p < ctx.Ground.Places.Length; p++)
				{
					OldPlace old = ctx.Ground.Places[p];
					if (used[p] || old.Kind != want || ctx.Ground.Province[ctx.Ground.IndexOf(old.Direction)] != s.province)
					{
						continue;
					}

					double metres = ctx.Metres(old.Direction, new Vec3(s.x, s.y, s.z));
					if (metres < bestMetres)
					{
						bestMetres = metres;
						best = p;
					}
				}

				if (best >= 0)
				{
					used[best] = true;
					string name = ctx.Ground.Places[best].Name;
					if (s.Kind == SettlementKind.ResearchStation && !name.EndsWith("Station"))
					{
						name = name.Split(' ')[0] + " Station";
					}

					s.name = name;
					taken.Add(name);
				}
			}

			foreach (PlanSettlement s in settlements)
			{
				if (s.name != null)
				{
					continue;
				}

				string province = ctx.Plan.provinces[s.province].name;
				s.name = PlaceNames.Make(province, ctx.Seed, s.id, taken);
				if (s.Kind == SettlementKind.ResearchStation)
				{
					s.name += " Station";
				}
			}
		}

		/// The hero, picked on purpose from the place's province, size and setting: the one thing that answers
		/// "why am I here?". A label for now; the building builders make it later
		private static string Hero(PlanContext ctx, PlanSettlement s)
		{
			if (s.elevator)
			{
				return "the space elevator, with Central Station at its foot";
			}

			bool coast = false, river = false, lake = false, high = false;
			foreach (int m in s.cells)
			{
				PlanCell c = ctx.Cells[m];
				coast |= c.coast;
				river |= c.river > 0;
				high |= c.height > 200;
				foreach (int n in c.neighbours)
				{
					lake |= ctx.Cells[n].lake;
				}
			}

			string province = ctx.Plan.provinces[s.province].name;
			bool city = s.Kind == SettlementKind.City, town = s.Kind == SettlementKind.Town;
			switch (province)
			{
				case "Dryfield":
					if (city)
					{
						return river ? "a water garden of rills and pools along the river" : "a great wind-catcher tower over the courtyard bazaar";
					}

					if (town)
					{
						return high ? "a domed cistern on the hill" : "a solar-pergola market hall";
					}

					return river || lake ? "an oasis pool under date palms" : "a lone wind-catcher";
				case "Saltmere":
					if (city)
					{
						return coast ? "a lighthouse at the end of the harbour mole" : "a canal basin with a lifting bridge";
					}

					if (town)
					{
						return coast ? "a quay of tall gabled boathouses" : "a tide mill";
					}

					return coast || lake ? "stilt houses over the water" : "a windmill on the bank";
				case "Thwaite":
					if (city)
					{
						return river ? "a water temple above terraced falls" : "a great saddle-roofed assembly house";
					}

					if (town)
					{
						return "a bamboo great hall";
					}

					return river ? "a shrine by the falls" : "a saddle-roofed rice barn";
				case "Carrowmoor":
					if (city)
					{
						return high ? "a stone clock tower crowning the hill" : "a stone cathedral of glass and turf";
					}

					if (town)
					{
						return river ? "a covered bridge" : "a bell tower on the crag";
					}

					return "a turf-roofed chapel";
				case "Appleforth":
					if (city)
					{
						return "a radial green round a glass assembly hall";
					}

					if (town)
					{
						return lake ? "a timber pagoda on the lake" : "a blossom avenue to a timber pagoda";
					}

					return "an orchard green with an engawa tea house";
				case Polar:
					if (city)
					{
						return "a geothermal glasshouse dome glowing in the snow";
					}

					if (town)
					{
						return high ? "an aurora observatory" : "a long hall of turf domes";
					}

					return "a radar dome over the research hall";
				default:
					return "a clock tower";
			}
		}
	}
}
