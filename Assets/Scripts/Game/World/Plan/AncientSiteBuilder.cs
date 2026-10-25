using System;
using System.Collections.Generic;

namespace World
{
	/// The older age: a handful of ancient sites per province, each a ruin from the kit library (KitCategory.Ruin)
	/// placed where it fits on purpose: a castle on a hill in Carrowmoor, a pyramid in Thwaite's rainforest, a temple
	/// high on a mountain, a lighthouse on a coastal height, a viaduct across a river valley, a gantry on dry flats,
	/// an arcology's frame in the cold. Claimed after the settlements and before the farms, so the fields keep off
	/// them and the forests grow round them (Majeric, 2026-10-22: "Humble Abode has some ancient buildings and ruins
	/// as well").
	public static class AncientSiteBuilder
	{
		/// Sites per province
		public const int PerProvince = 4;
		/// How far a site keeps from a settlement's centre and from another site (m)
		public const double Apart = 600;

		/// Each ruin kind: its kit name, what its sites are called, the provinces it belongs in (empty: any), and how
		/// well a cell suits it (0: not at all)
		private static readonly (string Kit, string Suffix, string[] Provinces, Func<PlanContext, PlanCell, double> Fit)[] Kinds =
		{
			("Hill Castle", "Castle", new[] { "Carrowmoor", "Appleforth" }, Castle),
			("Step Pyramid", "Pyramid", new[] { "Thwaite" }, Pyramid),
			("Mountain Temple", "Temple", new[] { "Thwaite", "Carrowmoor", "Wintermarch" }, Temple),
			("Sea Lighthouse", "Light", new[] { "Saltmere", "Dryfield", "Appleforth" }, Lighthouse),
			("Viaduct", "Viaduct", new[] { "Carrowmoor", "Appleforth", "Saltmere" }, Viaduct),
			("Launch Gantry", "Gantry", new[] { "Dryfield", "Saltmere" }, Gantry),
			("Arcology Frame", "Dome", new[] { "Wintermarch", "Appleforth" }, Arcology),
			("Colonnade", "Colonnade", new[] { "Dryfield", "Carrowmoor" }, Colonnade),
		};

		/// The names the old ruins had, reused for the first site of each kind
		private static readonly Dictionary<string, string> OldNames = new Dictionary<string, string>
		{
			{ "Hill Castle", "Wrenscar Castle" },
			{ "Step Pyramid", "Greenmantle Pyramid" },
			{ "Mountain Temple", "Snowcairn Temple" },
			{ "Sea Lighthouse", "Cape Stillwater Light" },
			{ "Viaduct", "Harrowmere Viaduct" },
			{ "Launch Gantry", "Larkmoor Gantry" },
			{ "Arcology Frame", "Fernhallow Dome" },
		};

		public static void Build(PlanContext ctx)
		{
			PlanCell[] cells = ctx.Cells;
			List<PlanAncient> sites = new List<PlanAncient>();
			HashSet<string> taken = new HashSet<string>();
			foreach (PlanSettlement s in ctx.Plan.settlements)
			{
				taken.Add(s.name);
			}

			foreach (PlanProvince p in ctx.Plan.provinces)
			{
				// The best cell for each kind that belongs here, best fits first, one of a kind per province
				List<(double Score, int Kind, int Cell)> options = new List<(double, int, int)>();
				for (int k = 0; k < Kinds.Length; k++)
				{
					if (Array.IndexOf(Kinds[k].Provinces, p.name) < 0)
					{
						continue;
					}

					foreach (PlanCell c in cells)
					{
						if (c.province != p.id || !c.Dry || !ctx.Claims.Free(c.id))
						{
							continue;
						}

						double fit = Kinds[k].Fit(ctx, c);
						if (fit > 0)
						{
							options.Add((fit * (0.9 + 0.2 * PlanRandom.Unit(ctx.Seed, c.id, 80 + k)), k, c.id));
						}
					}
				}

				options.Sort((a, b) => b.Score.CompareTo(a.Score) != 0 ? b.Score.CompareTo(a.Score) : a.Cell.CompareTo(b.Cell));
				HashSet<int> done = new HashSet<int>();
				int placed = 0;
				foreach ((double _, int kind, int cell) in options)
				{
					if (placed >= PerProvince - 1)
					{
						break;
					}

					if (!done.Contains(kind) && Clear(ctx, sites, cell))
					{
						Add(ctx, sites, taken, p, kind, Kinds[kind].Kit, Kinds[kind].Suffix, cell);
						done.Add(kind);
						placed++;
					}
				}

				// The rest: plain ruin sites (foundations, tower stumps, walls) on decent ground away from everyone
				List<int> plain = new List<int>();
				foreach (PlanCell c in cells)
				{
					if (c.province == p.id && c.Dry && ctx.Claims.Free(c.id) && c.slope < 20 && (Biome)c.biome != Biome.Ice)
					{
						plain.Add(c.id);
					}
				}

				plain.Sort((a, b) => PlanRandom.Hash(ctx.Seed, a, 90).CompareTo(PlanRandom.Hash(ctx.Seed, b, 90)));
				foreach (int cell in plain)
				{
					if (placed >= PerProvince)
					{
						break;
					}

					if (Clear(ctx, sites, cell))
					{
						Add(ctx, sites, taken, p, -1, "Ruin Site", "Ruins", cell);
						placed++;
					}
				}
			}

			ctx.Plan.ancients = sites.ToArray();
			List<string> parts = new List<string>();
			foreach (PlanAncient a in sites)
			{
				parts.Add(a.name);
			}

			ctx.Log.Add($"Ancient sites: {sites.Count} - " + string.Join(", ", parts));
		}

		private static bool Clear(PlanContext ctx, List<PlanAncient> sites, int cell)
		{
			Vec3 d = ctx.Cells[cell].Direction;
			foreach (PlanSettlement s in ctx.Plan.settlements)
			{
				if (ctx.Metres(d, new Vec3(s.x, s.y, s.z)) < Apart)
				{
					return false;
				}
			}

			foreach (PlanAncient a in sites)
			{
				if (ctx.Metres(d, new Vec3(a.x, a.y, a.z)) < Apart * 1.5)
				{
					return false;
				}
			}

			return true;
		}

		private static void Add(PlanContext ctx, List<PlanAncient> sites, HashSet<string> taken, PlanProvince p, int kind,
			string kit, string suffix, int cell)
		{
			string name = null;
			if (kind >= 0 && OldNames.TryGetValue(kit, out string old) && taken.Add(old))
			{
				name = old;
			}

			if (name == null)
			{
				// The first part is unique among every place's name, so no two sites share one
				name = PlaceNames.Make(p.name, ctx.Seed + 7, 1000 + sites.Count * 31, taken) + " " + suffix;
			}

			PlanCell c = ctx.Cells[cell];
			ctx.Claims.Claim(cell, ClaimKind.Ancient, Use.AncientSite, -1);
			sites.Add(new PlanAncient
			{
				id = sites.Count,
				name = name,
				kit = kit,
				province = p.id,
				cell = cell,
				x = c.x,
				y = c.y,
				z = c.z,
			});
		}

		/// True if no neighbour stands higher: a hilltop or a crest
		private static bool Top(PlanContext ctx, PlanCell c)
		{
			foreach (int m in c.neighbours)
			{
				if (ctx.Cells[m].height > c.height)
				{
					return false;
				}
			}

			return true;
		}

		private static double Castle(PlanContext ctx, PlanCell c)
		{
			Biome b = (Biome)c.biome;
			bool fits = (c.band == 2 || c.band == 3) && (b == Biome.Mountain || b == Biome.Heath || b == Biome.Broadleaf || b == Biome.Meadow);
			return fits && Top(ctx, c) && c.slope < 35 ? 1 + c.height / 300 : 0;
		}

		private static double Pyramid(PlanContext ctx, PlanCell c)
		{
			return c.band == 0 && (Biome)c.biome == Biome.Rainforest && c.slope < 15 ? 1.2 - c.slope / 30 : 0;
		}

		private static double Temple(PlanContext ctx, PlanCell c)
		{
			return c.height > 250 && c.slope > 15 && (Biome)c.biome != Biome.Ice ? c.height / 300 : 0;
		}

		private static double Lighthouse(PlanContext ctx, PlanCell c)
		{
			return c.coast && c.height > 20 ? 0.8 + Math.Min(1, c.height / 120) : 0;
		}

		private static double Viaduct(PlanContext ctx, PlanCell c)
		{
			if (c.river == 0)
			{
				return 0;
			}

			// A valley: higher ground on two sides facing each other
			Vec3 here = c.Direction;
			double best = 0;
			foreach (int a in c.neighbours)
			{
				foreach (int b in c.neighbours)
				{
					PlanCell ca = ctx.Cells[a], cb = ctx.Cells[b];
					if (a >= b || !ca.Dry || !cb.Dry || (ca.Direction - here).Dot(cb.Direction - here) > 0)
					{
						continue;
					}

					best = Math.Max(best, Math.Min(ca.height, cb.height) - c.height);
				}
			}

			return best > 20 ? 0.8 + best / 60 : 0;
		}

		private static double Gantry(PlanContext ctx, PlanCell c)
		{
			Biome b = (Biome)c.biome;
			bool open = b == Biome.Scrub || b == Biome.Savanna || b == Biome.Meadow || b == Biome.Olive;
			return open && c.slope < 8 ? 1.1 - c.slope / 10 : 0;
		}

		private static double Arcology(PlanContext ctx, PlanCell c)
		{
			return c.slope < 10 && c.band >= 2 && (Biome)c.biome != Biome.Ice ? 0.9 : 0;
		}

		private static double Colonnade(PlanContext ctx, PlanCell c)
		{
			return (c.band == 1 || c.band == 2) && c.slope < 15 && (Biome)c.biome != Biome.Mountain ? 0.7 : 0;
		}
	}
}
