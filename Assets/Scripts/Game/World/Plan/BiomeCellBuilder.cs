using System;
using System.Collections.Generic;

namespace World
{
	/// Layer 3: a finer Voronoi over the whole planet, cells about 150 m across, each with what later builders need
	/// to know (height, slope, wetness, band, province, water) and a biome the climate decides: band x wetness x
	/// height, with a smooth noise so a band has more than one kind of country.
	public static class BiomeCellBuilder
	{
		/// The cells' spacing over the ground (m): settlement scale (Majeric, 2026-10-22: smaller cells)
		public const double Spacing = 150;

		public static void Build(PlanContext ctx)
		{
			GroundField g = ctx.Ground;
			int w = g.Width, h = g.Height, n = g.Count;
			double area = 4 * Math.PI * g.Radius * g.Radius;
			int count = (int)Math.Round(area / (Spacing * Spacing));

			// Sites: a Fibonacci lattice over the sphere, each nudged by a hash so the cells aren't a pattern
			Vec3[] sites = new Vec3[count];
			double golden = Math.PI * (3 - Math.Sqrt(5));
			double jitter = Spacing / g.Radius * 0.35;
			for (int c = 0; c < count; c++)
			{
				double y = 1 - (c + 0.5) / count * 2;
				double r = Math.Sqrt(1 - y * y);
				double a = c * golden;
				Vec3 d = new Vec3(Math.Cos(a) * r, y, Math.Sin(a) * r);
				Vec3 nudge = new Vec3(PlanRandom.Unit(ctx.Seed, c, 1) - 0.5, PlanRandom.Unit(ctx.Seed, c, 2) - 0.5,
					PlanRandom.Unit(ctx.Seed, c, 3) - 0.5) * (2 * jitter);
				sites[c] = (d + nudge).Normalised;
			}

			SphereBuckets buckets = new SphereBuckets(sites, Spacing / g.Radius * 1.5);
			int[] cellOf = new int[n];
			for (int k = 0; k < n; k++)
			{
				cellOf[k] = buckets.Nearest(g.Direction(k));
			}

			// Each sample's slope (degrees) from the heights round it
			float[] slope = new float[n];
			for (int j = 0; j < h; j++)
			{
				double sx = Math.Max(5, g.StepX(j));
				for (int i = 0; i < w; i++)
				{
					int k = j * w + i;
					float e = g.Heights[j * w + (i + 1) % w], wv = g.Heights[j * w + (i + w - 1) % w];
					float s = g.Heights[Math.Min(h - 1, j + 1) * w + i], nv = g.Heights[Math.Max(0, j - 1) * w + i];
					double gx = (e - wv) / (2 * sx);
					double gy = (s - nv) / (2 * g.StepY);
					slope[k] = (float)(Math.Atan(Math.Sqrt(gx * gx + gy * gy)) * 180 / Math.PI);
				}
			}

			// Sums per cell
			double[] total = new double[count], landArea = new double[count], lakeArea = new double[count];
			double[] sumH = new double[count], sumS = new double[count], sumW = new double[count], sumIce = new double[count];
			double[,] bands = new double[count, 5];
			double[,] provinces = new double[count, Math.Max(1, g.Provinces.Length)];
			float[] peak = new float[count];
			int[] riverSamples = new int[count];
			float[] flow = new float[count];
			for (int c = 0; c < count; c++)
			{
				peak[c] = float.MinValue;
			}

			for (int k = 0; k < n; k++)
			{
				int c = cellOf[k];
				double a = g.AreaOf(k / w);
				total[c] += a;
				if (ctx.Water[k] == 1)
				{
					continue;
				}

				if (ctx.Water[k] == 2)
				{
					lakeArea[c] += a;
				}

				landArea[c] += a;
				sumH[c] += g.Heights[k] * a;
				sumS[c] += slope[k] * a;
				sumW[c] += g.Wet[k] / 255.0 * a;
				sumIce[c] += g.Ice[k] / 255.0 * a;
				bands[c, Math.Min(4, (int)g.Band[k])] += a;
				if (ctx.ProvinceOf[k] >= 0)
				{
					provinces[c, ctx.ProvinceOf[k]] += a;
				}

				peak[c] = Math.Max(peak[c], g.Heights[k]);
				if (ctx.Water[k] == 3)
				{
					riverSamples[c]++;
					flow[c] = Math.Max(flow[c], ctx.Flow[k] / 1e6f);
				}
			}

			// Neighbours: cells whose samples touch
			HashSet<long> pairs = new HashSet<long>();
			for (int k = 0; k < n; k++)
			{
				for (int d = 0; d < 2; d++)
				{
					int m = WaterBuilder.Neighbour(k, d == 0 ? 0 : 2, w, h);
					if (m >= 0 && cellOf[m] != cellOf[k])
					{
						int a = Math.Min(cellOf[k], cellOf[m]), b = Math.Max(cellOf[k], cellOf[m]);
						pairs.Add((long)a * count + b);
					}
				}
			}

			List<int>[] near = new List<int>[count];
			for (int c = 0; c < count; c++)
			{
				near[c] = new List<int>(7);
			}

			long[] sorted = new long[pairs.Count];
			pairs.CopyTo(sorted);
			Array.Sort(sorted);
			foreach (long p in sorted)
			{
				int a = (int)(p / count), b = (int)(p % count);
				near[a].Add(b);
				near[b].Add(a);
			}

			PlanCell[] cells = new PlanCell[count];
			for (int c = 0; c < count; c++)
			{
				double land = total[c] > 0 ? landArea[c] / total[c] : 0;
				double la = Math.Max(1e-9, landArea[c]);
				PlanCell cell = new PlanCell
				{
					id = c,
					x = (float)sites[c].X,
					y = (float)sites[c].Y,
					z = (float)sites[c].Z,
					land = (float)land,
					height = (float)(sumH[c] / la),
					peak = landArea[c] > 0 ? peak[c] : 0,
					slope = (float)(sumS[c] / la),
					wetness = (float)(sumW[c] / la),
					river = riverSamples[c],
					flow = flow[c],
					neighbours = near[c].ToArray(),
				};
				cell.sea = land < 0.5 || total[c] <= 0;
				cell.lake = !cell.sea && lakeArea[c] > 0.5 * landArea[c];
				int bestBand = 4;
				double bestBandArea = -1;
				for (int b = 0; b < 5; b++)
				{
					if (bands[c, b] > bestBandArea)
					{
						bestBandArea = bands[c, b];
						bestBand = b;
					}
				}

				cell.band = bestBand;
				double bestProvince = 0;
				for (int p = 0; p < g.Provinces.Length; p++)
				{
					if (provinces[c, p] > bestProvince)
					{
						bestProvince = provinces[c, p];
						cell.province = p;
					}
				}

				if (cell.sea)
				{
					cell.province = -1;
				}

				float ice = (float)(sumIce[c] / la);
				cell.biome = (int)(cell.sea ? Biome.Sea : cell.lake ? Biome.Lake : Biome.Ice);
				cells[c] = cell;
				if (cell.Dry)
				{
					cell.biome = (int)Pick(cell, ice, PlanRandom.Smooth(sites[c], g.Radius, 700, ctx.Seed));
				}
			}

			foreach (PlanCell cell in cells)
			{
				if (!cell.Dry)
				{
					continue;
				}

				foreach (int m in cell.neighbours)
				{
					if (cells[m].sea)
					{
						cell.coast = true;
					}
				}
			}

			// Mangroves stand only on the coast: re-pick any tropical shore the first pass missed
			foreach (PlanCell cell in cells)
			{
				if (cell.coast && cell.band == 0 && cell.height < 12 && cell.wetness > 0.55 && cell.slope < 10)
				{
					cell.biome = (int)Biome.Mangrove;
				}
				else if (cell.biome == (int)Biome.Mangrove && !cell.coast)
				{
					cell.biome = (int)Biome.Rainforest;
				}
			}

			ctx.Plan.cells = cells;
			ctx.CellOf = cellOf;
			ctx.Slope = slope;
			ctx.Sites = sites;
			ctx.Claims = new ClaimsMap(cells);
			foreach (PlanCell cell in cells)
			{
				if (cell.sea)
				{
					ctx.Claims.Claim(cell.id, ClaimKind.Water, Use.Sea);
				}
				else if (cell.lake)
				{
					ctx.Claims.Claim(cell.id, ClaimKind.Water, Use.Lake);
				}
			}

			int dry = 0;
			int[] perBiome = new int[Enum.GetValues(typeof(Biome)).Length];
			foreach (PlanCell cell in cells)
			{
				perBiome[cell.biome]++;
				if (cell.Dry)
				{
					dry++;
					if (cell.province >= 0)
					{
						ctx.Plan.provinces[cell.province].cells++;
					}
				}
			}

			List<string> parts = new List<string>();
			for (int b = 0; b < perBiome.Length; b++)
			{
				parts.Add($"{(Biome)b} {perBiome[b]}");
			}

			ctx.Log.Add($"Cells: {count} ({dry} dry land) - " + string.Join(", ", parts));
		}

		/// The biome the climate gives a dry cell: band x wetness x height, and a smooth noise (0..1) to vary it
		public static Biome Pick(PlanCell c, float ice, double noise)
		{
			if (ice > 0.5f)
			{
				return Biome.Ice;
			}

			if (c.slope > 40 || c.slope > 30 && c.height > 380)
			{
				return Biome.Mountain;
			}

			double wet = c.wetness + (noise - 0.5) * 0.25;
			switch (c.band)
			{
				case 0:
					if (wet > 0.6)
					{
						return c.slope < 6 && c.height < 120 && noise < 0.6 ? Biome.Paddy : Biome.Rainforest;
					}

					return Biome.Savanna;
				case 1:
					if (wet < 0.32)
					{
						return Biome.Scrub;
					}

					return wet < 0.58 ? Biome.Olive : Biome.Broadleaf;
				case 2:
					if (noise + (wet - 0.6) > 0.62)
					{
						return Biome.Broadleaf;
					}

					return c.slope > 12 || c.height > 210 ? Biome.Heath : Biome.Meadow;
				case 3:
					if (wet > 0.72 && c.slope < 6)
					{
						return Biome.Bog;
					}

					return c.height > 240 && noise < 0.5 ? Biome.Tundra : Biome.Conifer;
				default:
					return Biome.Tundra;
			}
		}
	}

	/// Nearest-site lookup on the unit sphere: a 3D grid of buckets a little wider than the spacing
	public class SphereBuckets
	{
		private readonly Vec3[] _sites;
		private readonly double _size;
		private readonly int _n;
		private readonly int[] _start, _items;

		public SphereBuckets(Vec3[] sites, double size)
		{
			_sites = sites;
			_size = size;
			_n = (int)Math.Ceiling(2 / size) + 1;
			int[] counts = new int[_n * _n * _n + 1];
			int[] keys = new int[sites.Length];
			for (int i = 0; i < sites.Length; i++)
			{
				keys[i] = Key(sites[i]);
				counts[keys[i] + 1]++;
			}

			for (int b = 1; b < counts.Length; b++)
			{
				counts[b] += counts[b - 1];
			}

			_start = (int[])counts.Clone();
			_items = new int[sites.Length];
			int[] fill = (int[])counts.Clone();
			for (int i = 0; i < sites.Length; i++)
			{
				_items[fill[keys[i]]++] = i;
			}
		}

		private int Axis(double v) => Math.Max(0, Math.Min(_n - 1, (int)Math.Floor((v + 1) / _size)));

		private int Key(Vec3 d) => (Axis(d.X) * _n + Axis(d.Y)) * _n + Axis(d.Z);

		public int Nearest(Vec3 d)
		{
			int bx = Axis(d.X), by = Axis(d.Y), bz = Axis(d.Z);
			int best = -1;
			double bestDot = -2;
			for (int reach = 1; best < 0 && reach < _n; reach++)
			{
				for (int x = Math.Max(0, bx - reach); x <= Math.Min(_n - 1, bx + reach); x++)
				{
					for (int y = Math.Max(0, by - reach); y <= Math.Min(_n - 1, by + reach); y++)
					{
						for (int z = Math.Max(0, bz - reach); z <= Math.Min(_n - 1, bz + reach); z++)
						{
							int key = (x * _n + y) * _n + z;
							for (int s = _start[key]; s < _start[key + 1]; s++)
							{
								double dot = _sites[_items[s]].Dot(d);
								if (dot > bestDot)
								{
									bestDot = dot;
									best = _items[s];
								}
							}
						}
					}
				}
			}

			return best;
		}
	}
}
