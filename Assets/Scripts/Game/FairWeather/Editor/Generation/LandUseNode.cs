using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Random = System.Random;
using Use = FairWeather.LandUse.Use;

namespace FairWeather.Generation
{
	/// Level 1: the macro layout. The floor is a Voronoi partition (jittered sites, Lloyd-relaxed, distances wrapping
	/// round the ring), and the cells are given uses by communities, not noise: cities on the canal round their
	/// stations, suburbs round them sized to their people, farmland beyond sized to feed them, a lake and weekend
	/// woods within reach of each, mountains between cities against the walls, rural homesteads and parkland at the
	/// edges, and forest wherever nobody claimed. Every cell gets a name and a line of story from its relationships.
	/// Writes landuse.json and the cell-id grid, plus landuse.png, a map for checking by eye.
	public class LandUseNode : GenNode
	{
		public override string Id => "Macro.LandUse";
		public override int Level => 1;
		public override string Description => "Voronoi cells, their uses by community, names and stories";

		public const string JsonPath = GenStore.Root + "/landuse.json";
		public const string MapPath = GenStore.Root + "/landuse.png";
		public const string CellGrid = "cell";

		public override string Fingerprint(GenContext context) =>
			context.Plan.seed + JsonUtility.ToJson(context.Plan.landUse) + JsonUtility.ToJson(context.Settings.landUse);

		public override void Run(GenContext context, GenScope scope)
		{
			var land = Generate(context);
			File.WriteAllText(JsonPath, land.ToJson());
			AssetDatabase.ImportAsset(JsonPath, ImportAssetOptions.ForceUpdate);

			var grid = context.Store.Grid(CellGrid);
			var sites = new CellLookup(land.cells.Select(c => new Vector2(c.siteS, c.siteA)).ToList());
			foreach (var chunk in scope.Each())
			{
				for (var i = 0; i < RingGrid.VertsAlong; i++)
				{
					var s = RingGrid.S(chunk, i);
					for (var j = 0; j < RingGrid.VertsAcross; j++) grid.Set(chunk, i, j, sites.Nearest(s, RingGrid.A(j)));
				}
			}

			context.Store.SaveGrid(CellGrid);
			WriteMap(land, sites);
			context.Log.Add(Summary(land));
			_cached = land;
		}

		private static LandUse _cached;

		/// The land use last generated (loaded from landuse.json), for the nodes below
		public static LandUse Load()
		{
			if (_cached != null) return _cached;
			return _cached = File.Exists(JsonPath) ? LandUse.FromJson(File.ReadAllText(JsonPath)) : null;
		}

		private static string Summary(LandUse land)
		{
			var counts = land.cells.GroupBy(c => c.use).OrderBy(g => g.Key).Select(g => $"{g.Count()} {g.Key}");
			return $"{land.cells.Count} cells ({string.Join(", ", counts)}); cities {string.Join(", ", land.cities.Select(c => c.name))}";
		}

		// ---------------------------------------------------------------------------------------------------------
		// Sites and the raster the cells are measured on

		/// The floor sampled on a regular raster, each sample labelled with its cell
		private class Raster
		{
			public readonly int Along, Across;
			public readonly float StepS, StepA;
			public readonly int[] Cell;

			public Raster(float step)
			{
				Along = Mathf.CeilToInt(RingSpace.Circumference / step);
				Across = Mathf.CeilToInt(2 * RingSpace.HalfWidth / step);
				StepS = RingSpace.Circumference / Along;
				StepA = 2 * RingSpace.HalfWidth / Across;
				Cell = new int[Along * Across];
			}

			public float S(int i) => (i + 0.5f) * StepS;
			public float A(int j) => -RingSpace.HalfWidth + (j + 0.5f) * StepA;

			public void Label(CellLookup sites)
			{
				for (var i = 0; i < Along; i++)
				{
					var s = S(i);
					for (var j = 0; j < Across; j++) Cell[i * Across + j] = sites.Nearest(s, A(j));
				}
			}
		}

		// ---------------------------------------------------------------------------------------------------------
		// Generation

		private class Work
		{
			public GenContext Context;
			public FairWeatherPlan.LandUseInputs Inputs;
			public GenerationSettings.LandUseSettings Settings;
			public LandUse Land;
			public Random Rng;
			public Names Names;
			public bool[] Claimed;
			public bool[] TouchesCanal, TouchesWall;
			public float PadS, PadA;

			public LandUse.Cell this[int id] => Land.cells[id];
			public IEnumerable<LandUse.Cell> Free => Land.cells.Where(c => !Claimed[c.id]);

			public void Claim(int id, Use use, int city)
			{
				Claimed[id] = true;
				this[id].use = use;
				this[id].city = city;
			}

			public IEnumerable<int> CityCells(int city, params Use[] uses) =>
				Land.cells.Where(c => c.city == city && Claimed[c.id] && uses.Contains(c.use)).Select(c => c.id);

			/// Unclaimed cells next to any of these
			public IEnumerable<int> FreeAround(IEnumerable<int> cells) =>
				cells.SelectMany(c => this[c].neighbours).Distinct().Where(n => !Claimed[n]);

			public float RingDistance(LandUse.Cell cell, float s, float a = 0) => RingSpace.Distance(cell.s, cell.a, s, a);

			/// Cells within some steps of a set, by breadth-first search over the adjacency graph
			public Dictionary<int, int> Steps(IEnumerable<int> from, int reach)
			{
				var depth = new Dictionary<int, int>();
				var queue = new Queue<int>();
				foreach (var c in from)
				{
					depth[c] = 0;
					queue.Enqueue(c);
				}

				while (queue.Count > 0)
				{
					var c = queue.Dequeue();
					if (depth[c] >= reach) continue;
					foreach (var n in this[c].neighbours)
					{
						if (depth.ContainsKey(n)) continue;
						depth[n] = depth[c] + 1;
						queue.Enqueue(n);
					}
				}

				return depth;
			}
		}

		public static LandUse Generate(GenContext context)
		{
			var w = new Work
			{
				Context = context,
				Inputs = context.Plan.landUse,
				Settings = context.Settings.landUse,
				Land = new LandUse { seed = context.Plan.seed },
				Rng = new Random(context.Seed("Macro.LandUse", "layout")),
				Names = new Names(new Random(context.Seed("Macro.LandUse", "names"))),
				PadS = RingSpace.SFromDegrees(180),
				PadA = -100,
			};

			BuildCells(w);
			PlaceCities(w);
			Grow(w, Use.Suburb, k => Mathf.RoundToInt(w.Land.cities[k].population / 1000 * w.Inputs.suburbsPerThousand), Use.City, Use.Suburb);
			Grow(w, Use.Parkland, k => w.Inputs.parklandPerCity, Use.Suburb);
			Grow(w, Use.Farmland, k => Mathf.RoundToInt(w.Land.cities[k].population / 1000 * w.Inputs.farmsPerThousand), Use.Suburb, Use.Parkland, Use.Farmland);
			PlaceMountains(w);
			PlaceLakes(w);
			PlaceEdges(w);
			FillWild(w);
			PlaceStations(w);
			PlaceSpaceports(w);
			NameAndTell(w);
			return w.Land;
		}

		/// Sites on a jittered grid (two or so rows across the floor), pins fixed, then relaxed; measured on a raster
		/// for area, centroid, neighbours and what each cell touches
		private static void BuildCells(Work w)
		{
			var pins = w.Inputs.pins;
			var free = Mathf.Max(4, w.Inputs.cells - pins.Count);
			var rows = Mathf.Max(1, Mathf.RoundToInt(Mathf.Sqrt(free * 2 * RingSpace.HalfWidth / RingSpace.Circumference)));
			var cols = Mathf.CeilToInt((float)free / rows);
			var points = new List<Vector2>();
			var fixedCount = pins.Count;
			foreach (var pin in pins) points.Add(new Vector2(RingSpace.SFromDegrees(pin.degrees), Mathf.Clamp(pin.axial, -RingSpace.HalfWidth + 1, RingSpace.HalfWidth - 1)));
			for (var k = 0; k < free; k++)
			{
				var row = k % rows;
				var col = k / rows;
				var s = (col + 0.5f + w.Settings.jitter * ((float)w.Rng.NextDouble() - 0.5f)) * RingSpace.Circumference / cols;
				var a = -RingSpace.HalfWidth + (row + 0.5f + w.Settings.jitter * ((float)w.Rng.NextDouble() - 0.5f)) * 2 * RingSpace.HalfWidth / rows;
				points.Add(new Vector2(RingSpace.Wrap(s), a));
			}

			var raster = new Raster(w.Settings.rasterStep);
			for (var pass = 0; pass <= w.Settings.lloydIterations; pass++)
			{
				raster.Label(new CellLookup(points));
				if (pass == w.Settings.lloydIterations) break;
				var sumS = new double[points.Count];
				var sumA = new double[points.Count];
				var count = new int[points.Count];
				for (var i = 0; i < raster.Along; i++)
				{
					for (var j = 0; j < raster.Across; j++)
					{
						var c = raster.Cell[i * raster.Across + j];
						sumS[c] += RingSpace.Delta(points[c].x, raster.S(i));
						sumA[c] += raster.A(j);
						count[c]++;
					}
				}

				for (var c = fixedCount; c < points.Count; c++)
				{
					if (count[c] == 0) continue;
					points[c] = new Vector2(RingSpace.Wrap(points[c].x + (float)(sumS[c] / count[c])),
						Mathf.Clamp((float)(sumA[c] / count[c]), -RingSpace.HalfWidth + 1, RingSpace.HalfWidth - 1));
				}
			}

			var n = points.Count;
			w.Claimed = new bool[n];
			w.TouchesCanal = new bool[n];
			w.TouchesWall = new bool[n];
			var sS = new double[n];
			var sA = new double[n];
			var cnt = new int[n];
			var links = new HashSet<(int, int)>();
			for (var i = 0; i < raster.Along; i++)
			{
				for (var j = 0; j < raster.Across; j++)
				{
					var c = raster.Cell[i * raster.Across + j];
					var a = raster.A(j);
					sS[c] += RingSpace.Delta(points[c].x, raster.S(i));
					sA[c] += a;
					cnt[c]++;
					if (Mathf.Abs(a) < RingSpace.CanalHalfWidth) w.TouchesCanal[c] = true;
					if (Mathf.Abs(a) > RingSpace.HalfWidth - 12) w.TouchesWall[c] = true;
					var right = raster.Cell[(i + 1) % raster.Along * raster.Across + j];
					if (right != c) links.Add((Mathf.Min(c, right), Mathf.Max(c, right)));
					if (j + 1 < raster.Across)
					{
						var up = raster.Cell[i * raster.Across + j + 1];
						if (up != c) links.Add((Mathf.Min(c, up), Mathf.Max(c, up)));
					}
				}
			}

			for (var c = 0; c < n; c++)
			{
				w.Land.cells.Add(new LandUse.Cell
				{
					id = c,
					siteS = points[c].x,
					siteA = points[c].y,
					s = RingSpace.Wrap(points[c].x + (float)(sS[c] / Mathf.Max(1, cnt[c]))),
					a = (float)(sA[c] / Mathf.Max(1, cnt[c])),
					area = cnt[c] * raster.StepS * raster.StepA,
					pinned = c < fixedCount,
					use = Use.Forest,
				});
			}

			foreach (var (c0, c1) in links)
			{
				w[c0].neighbours.Add(c1);
				w[c1].neighbours.Add(c0);
			}

			// Pinned uses (cities are placed with the cities)
			for (var k = 0; k < pins.Count; k++)
			{
				if (!string.IsNullOrEmpty(pins[k].name)) w[k].name = pins[k].name;
				if (pins[k].use != Use.City) w.Claim(k, pins[k].use, -1);
			}
		}

		/// Cities spaced round the ring with a little jitter, the first round the ship's pad; each claims the cell on
		/// the canal at its centre and, if large, a neighbour or two along the canal
		private static void PlaceCities(Work w)
		{
			var populations = w.Inputs.cityPopulations;
			var cityPins = Enumerable.Range(0, w.Inputs.pins.Count).Where(k => w.Inputs.pins[k].use == Use.City).ToList();
			var count = Mathf.Max(populations.Count, cityPins.Count + 1);
			var spacing = RingSpace.Circumference / count;
			for (var k = 0; k < count; k++)
			{
				var population = k < populations.Count ? populations[k] : populations.LastOrDefault();
				int centre;
				float s;
				if (k > 0 && k - 1 < cityPins.Count)
				{
					centre = cityPins[k - 1];
					s = w[centre].siteS;
				}
				else
				{
					s = k == 0 ? w.PadS : RingSpace.Wrap(w.PadS + k * spacing + ((float)w.Rng.NextDouble() * 2 - 1) * w.Settings.cityJitter * spacing);
					centre = w.Land.cells.Where(c => !w.Claimed[c.id] && w.TouchesCanal[c.id])
						.OrderBy(c => RingSpace.Distance(c.siteS, c.siteA, s, 0)).First().id;
				}

				var city = new LandUse.City { population = population, s = s, centre = centre };
				w.Land.cities.Add(city);
				w.Claim(centre, Use.City, k);

				// A city faces itself across the canal: its station's bridges join the two halves
				var size = Mathf.Clamp(Mathf.RoundToInt(population / w.Inputs.peoplePerCityCell), 2, 4);
				var across = w.FreeAround(new[] { centre }).Where(c => w.TouchesCanal[c] && Mathf.Sign(w[c].a) != Mathf.Sign(w[centre].a))
					.OrderBy(c => w.RingDistance(w[c], s)).DefaultIfEmpty(-1).First();
				if (across >= 0) w.Claim(across, Use.City, k);
				if (k == 0)
				{
					// The ship's pad is the first city's spaceport
					var pad = w.Land.CellAt(w.PadS, w.PadA);
					if (!w.Claimed[pad]) w.Claim(pad, Use.City, 0);
				}

				while (w.CityCells(k, Use.City).Count() < size)
				{
					var next = w.FreeAround(w.CityCells(k, Use.City)).Where(c => w.TouchesCanal[c])
						.OrderBy(c => w.RingDistance(w[c], s)).DefaultIfEmpty(-1).First();
					if (next < 0) break;
					w.Claim(next, Use.City, k);
				}
			}
		}

		/// Each city grows a use outwards through the adjacency graph from its own cells, a cell at a time in turn
		/// (so neighbouring cities share fairly), nearest its centre first, until it has as many as its people need
		private static void Grow(Work w, Use use, Func<int, int> quota, params Use[] from)
		{
			var taken = new int[w.Land.cities.Count];
			bool progress;
			do
			{
				progress = false;
				for (var k = 0; k < w.Land.cities.Count; k++)
				{
					if (taken[k] >= quota(k)) continue;
					var city = w.Land.cities[k];
					var next = w.FreeAround(w.CityCells(k, from)).OrderBy(c => w.RingDistance(w[c], city.s)).DefaultIfEmpty(-1).First();
					if (next < 0) continue;
					w.Claim(next, use, k);
					taken[k]++;
					progress = true;
				}
			} while (progress);
		}

		/// Mountains in the widest gaps between cities, against a wall: they serve the cities either side of the gap
		/// and separate them. A massif is a cell or two on one bank; its peak leans on the wall.
		private static void PlaceMountains(Work w)
		{
			var order = Enumerable.Range(0, w.Land.cities.Count).OrderBy(k => w.Land.cities[k].s).ToList();
			var gaps = new List<(float mid, float span, int a, int b)>();
			for (var k = 0; k < order.Count; k++)
			{
				var a = order[k];
				var b = order[(k + 1) % order.Count];
				var span = Mathf.Repeat(w.Land.cities[b].s - w.Land.cities[a].s, RingSpace.Circumference);
				if (order.Count == 1) span = RingSpace.Circumference;
				gaps.Add((RingSpace.Wrap(w.Land.cities[a].s + span / 2), span, a, b));
			}

			// Pinned mountains keep their place; the rest go in the widest gaps
			foreach (var pinned in w.Land.cells.Where(c => c.pinned && c.use == Use.Mountain).ToList())
			{
				AddMassif(w, pinned.id, Nearest(w, gaps, pinned.s));
			}

			var placed = w.Land.peaks.Count;
			var between = StationStep(w);
			foreach (var gap in gaps.OrderByDescending(g => g.span).Take(Mathf.Max(0, w.Inputs.mountains - placed)))
			{
				// Midway between the two stations nearest the gap's middle, so no station stands in a mountainside
				var mid = RingSpace.Wrap(w.PadS + (Mathf.Floor(RingSpace.Delta(w.PadS, gap.mid) / between) + 0.5f) * between);
				var side = w.Rng.Next(2) == 0 ? 1 : -1;
				var cell = w.Free.Where(c => w.TouchesWall[c.id] && Mathf.Abs(c.a) > 40)
					.OrderBy(c => Mathf.Abs(RingSpace.Delta(mid, c.s)) + (Mathf.Sign(c.a) == side ? 0 : 60))
					.FirstOrDefault();
				if (cell == null) continue;
				w.Claim(cell.id, Use.Mountain, -1);
				AddMassif(w, cell.id, (gap.a, gap.b));
			}
		}

		private static (int a, int b) Nearest(Work w, List<(float mid, float span, int a, int b)> gaps, float s) =>
			gaps.OrderBy(g => Mathf.Abs(RingSpace.Delta(g.mid, s))).Select(g => (g.a, g.b)).FirstOrDefault();

		private static void AddMassif(Work w, int first, (int a, int b) serves)
		{
			var cell = w[first];
			var side = cell.a >= 0 ? 1 : -1;
			var cells = new List<int> { first };
			for (var k = 1; k < w.Settings.cellsPerMassif; k++)
			{
				var next = w.FreeAround(cells).Where(c => w.TouchesWall[c] && Mathf.Sign(w[c].a) == side)
					.OrderBy(c => w.RingDistance(w[c], cell.s, cell.a)).DefaultIfEmpty(-1).First();
				if (next < 0) break;
				w.Claim(next, Use.Mountain, -1);
				cells.Add(next);
			}

			foreach (var c in cells)
			{
				w[c].serves = new List<int> { serves.a };
				if (serves.b != serves.a) w[c].serves.Add(serves.b);
				w[c].massif = w.Land.peaks.Count;
			}

			// The peak over the massif's middle, leaning on its wall; a lower shoulder on a second cell
			var s = cells.Count == 1 ? cell.s : RingSpace.Wrap(cell.s + RingSpace.Delta(cell.s, w[cells[1]].s) * 0.35f);
			var radius = Lerp(w.Rng, w.Settings.peakRadius);
			w.Land.peaks.Add(new LandUse.Place
			{
				s = s,
				a = side * (RingSpace.HalfWidth - w.Settings.peakFromWall),
				cell = first,
				radius = radius,
				height = Lerp(w.Rng, w.Settings.peakHeight),
				stretch = Lerp(w.Rng, w.Settings.peakStretch),
				city = serves.a,
			});
		}

		/// Every city needs a lake within reach of its streets (shared where one is near enough), and each mountain a
		/// lake at its foot where its falls come down
		private static void PlaceLakes(Work w)
		{
			foreach (var pinned in w.Land.cells.Where(c => c.pinned && c.use == Use.Lake)) AddLake(w, pinned.id);

			for (var k = 0; k < w.Land.cities.Count; k++)
			{
				var home = w.CityCells(k, Use.City, Use.Suburb).ToList();
				var within = w.Steps(home, w.Settings.lakeReach);
				var have = within.Keys.Count(c => w[c].use == Use.Lake && w.Claimed[c]);
				for (var n = have; n < w.Inputs.lakesPerCity; n++)
				{
					var city = w.Land.cities[k];
					var lake = within.Where(p => !w.Claimed[p.Key] && (!w.TouchesCanal[p.Key] || Mathf.Abs(w[p.Key].a) > 60))
						.OrderBy(p => p.Value).ThenBy(p => w.RingDistance(w[p.Key], city.s)).Select(p => p.Key).DefaultIfEmpty(-1).First();
					if (lake < 0) break;
					w.Claim(lake, Use.Lake, -1);
					AddLake(w, lake);
				}
			}

			if (w.Inputs.mountainLakes)
			{
				for (var m = 0; m < w.Land.peaks.Count; m++)
				{
					var peak = w.Land.peaks[m];
					var massif = w.Land.cells.Where(c => c.use == Use.Mountain && c.massif == m).Select(c => c.id).ToList();
					var lake = w.FreeAround(massif).OrderBy(c => Mathf.Abs(w[c].a - Mathf.Sign(peak.a) * 100) + Mathf.Abs(RingSpace.Delta(peak.s, w[c].s)))
						.DefaultIfEmpty(-1).First();
					if (lake < 0) continue;
					w.Claim(lake, Use.Lake, -1);
					w[lake].massif = m;
					AddLake(w, lake, peak);
				}
			}

			// Who swims where: every city with its streets within reach
			foreach (var place in w.Land.lakes)
			{
				var reach = w.Steps(new[] { place.cell }, w.Settings.lakeReach);
				w[place.cell].serves = w.Land.cities.Select((c, k) => k)
					.Where(k => w.CityCells(k, Use.City, Use.Suburb).Any(reach.ContainsKey)).ToList();
				if (w[place.cell].serves.Count == 0) w[place.cell].serves.Add(NearestCity(w, w[place.cell].s));
				place.city = w[place.cell].serves[0];
			}
		}

		/// A lake's water in its cell: clear of the canal and the wall, pulled towards the mountain it lies under
		private static void AddLake(Work w, int id, LandUse.Place under = null)
		{
			var cell = w[id];
			var side = Mathf.Abs(cell.a) < 5 ? (w.Rng.Next(2) == 0 ? 1 : -1) : Mathf.Sign(cell.a);
			var radius = Mathf.Clamp(Mathf.Sqrt(cell.area) * 0.28f, w.Settings.lakeRadius.x, w.Settings.lakeRadius.y);
			var inner = RingSpace.PathOuter + 20 + radius;
			var outer = RingSpace.HalfWidth - 18 - radius;
			var stretch = Lerp(w.Rng, w.Settings.lakeStretch);
			var s = cell.s;
			var a = side * Mathf.Clamp(Mathf.Abs(cell.a), Mathf.Min(inner, outer), Mathf.Max(inner, outer));
			if (under != null)
			{
				// At the mountain's foot, along the ring from it on the same bank, its near shore inside the lower
				// flank
				side = Mathf.Sign(under.a);
				a = side * Mathf.Clamp(Mathf.Abs(under.a) - 60, Mathf.Min(inner, outer), Mathf.Max(inner, outer));
				var along = Mathf.Sign(RingSpace.Delta(under.s, cell.s));
				s = RingSpace.Wrap(under.s + along * (under.radius * under.stretch * 0.75f + radius * stretch));
			}

			var lake = new LandUse.Place
			{
				s = s,
				a = a,
				cell = id,
				radius = radius,
				height = Lerp(w.Rng, w.Settings.lakeDepth),
				stretch = stretch,
			};
			w.Land.lakes.Add(lake);
			if (under == null) return;

			// The falls: down the flank facing the lake, from high on the mountain to the lake's shore
			var dirS = RingSpace.Delta(under.s, lake.s);
			var dirA = lake.a - under.a;
			var length = Mathf.Sqrt(dirS * dirS + dirA * dirA);
			dirS /= length;
			dirA /= length;
			var toLake = new Vector2(dirS, dirA);
			var up = under.Reach(toLake) * 0.45f;
			var down = lake.Reach(-toLake) * 0.85f;
			w.Land.falls.Add(new LandUse.Fall
			{
				topS = RingSpace.Wrap(under.s + dirS * up),
				topA = under.a + dirA * up,
				bottomS = RingSpace.Wrap(lake.s - dirS * down),
				bottomA = lake.a - dirA * down,
				peak = w.Land.peaks.IndexOf(under),
				lake = w.Land.lakes.Count - 1,
			});
		}

		/// The edges of each town: rural homesteads beside its farmland, and its weekend woods
		private static void PlaceEdges(Work w)
		{
			for (var k = 0; k < w.Land.cities.Count; k++)
			{
				var city = w.Land.cities[k];
				Take(w, k, Use.Rural, w.Inputs.ruralPerCity, w.CityCells(k, Use.Farmland));
				var woods = w.FreeAround(w.CityCells(k, Use.Suburb, Use.Farmland, Use.Parkland, Use.Rural))
					.OrderBy(c => w.RingDistance(w[c], city.s)).Take(w.Inputs.woodsPerCity).ToList();
				foreach (var c in woods)
				{
					w.Claim(c, Use.Forest, k);
					w[c].weekendWoods = true;
				}
			}
		}

		private static void Take(Work w, int city, Use use, int count, IEnumerable<int> beside)
		{
			var s = w.Land.cities[city].s;
			foreach (var c in w.FreeAround(beside).OrderBy(c => w.RingDistance(w[c], s)).Take(count).ToList())
			{
				w.Claim(c, use, city);
			}
		}

		/// Whatever nobody claimed is the wild: deep woodland, the buffer between towns
		private static void FillWild(Work w)
		{
			foreach (var cell in w.Free.ToList()) w.Claim(cell.id, Use.Forest, -1);
		}

		private static int NearestCity(Work w, float s) =>
			Enumerable.Range(0, w.Land.cities.Count).OrderBy(k => Mathf.Abs(RingSpace.Delta(s, w.Land.cities[k].s))).First();

		/// The distance round the ring between neighbouring stations (the plan's pad spacing)
		private static float StationStep(Work w) =>
			RingSpace.Circumference / Mathf.Max(1, Mathf.RoundToInt(360 / Mathf.Max(5, w.Inputs.padSpacing)));

		/// A monorail station every step round the ring from the ship's, over the canal: a city's own where the
		/// city stands round it, otherwise a country halt
		private static void PlaceStations(Work w)
		{
			var step = StationStep(w);
			var count = Mathf.RoundToInt(RingSpace.Circumference / step);
			for (var i = 0; i < count; i++)
			{
				var s = RingSpace.Wrap(w.PadS + i * step);
				var banks = new[] { w.Land.At(s, 60), w.Land.At(s, -60), w.Land.At(s, 0) };
				var city = banks.FirstOrDefault(c => c.use == Use.City && c.city >= 0);
				var k = city?.city ?? NearestCity(w, s);
				var inCity = city != null && !w.Land.stations.Any(st => st.inCity && st.city == k);
				if (inCity) w.Land.cities[k].s = s;
				w.Land.stations.Add(new LandUse.Place { s = s, a = 0, cell = w.Land.CellAt(s, 0), city = k, inCity = inCity, height = 14 });
			}

			// A city whose own cells missed its station's exact spot still has that station as its own
			for (var k = 0; k < w.Land.cities.Count; k++)
			{
				if (w.Land.stations.Any(st => st.inCity && st.city == k)) continue;
				var city = w.Land.cities[k];
				var nearest = w.Land.stations.Where(st => !st.inCity).OrderBy(st => Mathf.Abs(RingSpace.Delta(st.s, city.s))).FirstOrDefault();
				if (nearest == null) continue;
				nearest.inCity = true;
				nearest.city = k;
				city.s = nearest.s;
			}

			foreach (var city in w.Land.cities) city.cells = w.Land.cells.Where(c => c.city == w.Land.cities.IndexOf(city) && c.use == Use.City).Select(c => c.id).ToList();
			w.Land.stations.Sort((x, y) => x.s.CompareTo(y.s));
		}

		/// A landing pad on every station's roof: a round deck over the canal, above the platform, reached by stairs
		/// from it, so the pads take no ground. In a city it is the city's spaceport; in the country a depot.
		private static void PlaceSpaceports(Work w)
		{
			var stations = w.Land.stations.OrderBy(st => Mathf.Repeat(st.s - w.PadS, RingSpace.Circumference)).ToList();
			foreach (var station in stations)
			{
				var s = station.s;
				var a = 0f;
				var at = w.Land.At(s, a);
				w.Land.spaceports.Add(new LandUse.Place
				{
					s = s,
					a = a,
					cell = at.id,
					radius = w.Settings.padRadius,
					height = Networks.PadHeight,
					city = station.city,
					inCity = station.inCity,
				});
			}
		}

		// ---------------------------------------------------------------------------------------------------------
		// Names and stories

		private static void NameAndTell(Work w)
		{
			var land = w.Land;
			foreach (var cell in land.cells.Where(c => c.name != null)) w.Names.Reserve(cell.name);

			foreach (var city in land.cities)
			{
				var pinned = land.cells[city.centre].name;
				city.name = pinned ?? w.Names.City();
			}

			string CityName(int k) => k >= 0 ? land.cities[k].name : "the ring";

			// Names first (stories refer to neighbours by name), in a fixed order so a name never depends on another
			foreach (var cell in land.cells.OrderBy(c => c.use).ThenBy(c => c.s))
			{
				if (cell.name != null) continue;
				cell.name = cell.use switch
				{
					Use.City => cell.id == land.cities[cell.city].centre ? land.cities[cell.city].name : w.Names.CityQuarter(CityName(cell.city)),
					Use.Suburb => w.Names.Suburb(CityName(cell.city)),
					Use.Farmland => w.Names.Farm(),
					Use.Rural => w.Names.Rural(),
					Use.Lake => w.Names.Lake(),
					Use.Mountain => w.Names.Mountain(),
					Use.Parkland => w.Names.Park(),
					_ => w.Names.Forest(),
				};
			}

			// One massif, one name: the second cell is the first's shoulder
			for (var m = 0; m < land.peaks.Count; m++)
			{
				var peak = land.peaks[m];
				peak.name = land.cells[peak.cell].name;
				foreach (var cell in land.cells.Where(c => c.use == Use.Mountain && c.id != peak.cell && c.massif == m))
				{
					cell.name = w.Names.Shoulder(peak.name);
				}
			}

			foreach (var lake in land.lakes) lake.name = land.cells[lake.cell].name;
			foreach (var fall in land.falls) fall.name = w.Names.Falls(land.peaks[fall.peak].name);

			// Stations and spaceports
			foreach (var station in land.stations)
			{
				station.name = station.inCity ? $"{CityName(station.city)} Central" : null;
			}

			foreach (var port in land.spaceports)
			{
				port.name = port.inCity ? $"{CityName(port.city)} Spaceport" : w.Names.Depot();
				var halt = land.stations.Find(st => !st.inCity && st.name == null && Mathf.Abs(RingSpace.Delta(st.s, port.s)) < 1);
				if (halt != null) halt.name = port.name.Replace(" Depot", "") + " Halt";
				port.narrative = port.inCity
					? $"{port.name}: {CityName(port.city)}'s landing pad, on the roof of {CityName(port.city)} Central."
					: $"{port.name}: a country landing pad on the monorail halt's roof, with a cargo depot nearby.";
			}

			foreach (var station in land.stations.Where(st => st.name == null)) station.name = $"{land.cells[station.cell].name} Halt";

			// Stories
			foreach (var cell in land.cells) cell.narrative = Tell(w, cell);
			foreach (var peak in land.peaks) peak.narrative = land.cells[peak.cell].narrative;
			foreach (var lake in land.lakes) lake.narrative = land.cells[lake.cell].narrative;
			foreach (var station in land.stations)
			{
				station.narrative = station.inCity
					? $"{station.name}: {CityName(station.city)}'s monorail station over the canal; its bridges are the crossing too."
					: $"{station.name}: a request stop for the country round {land.cells[station.cell].name}.";
			}
		}

		private static string Tell(Work w, LandUse.Cell cell)
		{
			var land = w.Land;
			string CityName(int k) => k >= 0 ? land.cities[k].name : "the ring";
			string Cities(IEnumerable<int> ks) => Join(ks.Distinct().Select(CityName).ToList());
			var rng = new Random(GenContext.Hash(cell.name));

			switch (cell.use)
			{
				case Use.City:
				{
					var city = land.cities[cell.city];
					if (cell.id == city.centre)
					{
						var port = land.spaceports.Find(p => p.inCity && p.city == cell.city);
						return $"{cell.name}: home to {city.population:N0} people, round {city.name} Central" +
							(port != null ? $"; its spaceport is {port.name}." : ".");
					}

					var hasPort = land.spaceports.Any(p => p.inCity && p.cell == cell.id);
					return hasPort
						? $"{cell.name}: {city.name}'s port quarter, round the landing pads, the hangars and the depot."
						: $"{cell.name}: {city.name}'s {Pick(rng, "market quarter, arcades and domes along the quay", "offices and labs, towers stepping down to the canal", "old quarter, crescents round a domed exchange")}.";
				}
				case Use.Suburb:
				{
					var station = land.stations.Where(st => st.city == cell.city).OrderBy(st => RingSpace.Distance(st.s, 0, cell.s, cell.a)).FirstOrDefault();
					if (station == null) return $"{cell.name}: where {CityName(cell.city)}'s workers live.";
					var minutes = Mathf.Max(5, Mathf.RoundToInt(RingSpace.Distance(station.s, 0, cell.s, cell.a) / w.Settings.walkSpeed / 5) * 5);
					return $"{cell.name}: where {CityName(cell.city)}'s workers live, {Minutes(minutes)} walk from the monorail.";
				}
				case Use.Farmland:
					return $"{cell.name} grow the {Pick(rng, "grain and apples", "wheat and oranges", "barley, beans and pears", "vegetables and soft fruit", "oats, potatoes and plums")} that feed {CityName(cell.city)}.";
				case Use.Rural:
				{
					var farm = cell.neighbours.Select(n => land.cells[n]).FirstOrDefault(n => n.use == Use.Farmland && n.city == cell.city);
					return $"{cell.name}: homesteads of the families who work {(farm != null ? farm.name : CityName(cell.city) + "'s farms")}.";
				}
				case Use.Parkland:
					return $"{cell.name}: {CityName(cell.city)}'s green edge, meadows between the houses and the woods.";
				case Use.Lake:
				{
					var peak = cell.massif >= 0 ? land.peaks[cell.massif] : null;
					return peak != null
						? $"{cell.name}: under {peak.name}, fed by its falls; where the people of {Cities(cell.serves)} swim and sail."
						: $"{cell.name}: where the people of {Cities(cell.serves)} swim and sail.";
				}
				case Use.Mountain:
					return cell.serves.Count > 1
						? $"{cell.name}: the mountain {Cities(cell.serves)} climb on long weekends; it stands between them."
						: $"{cell.name}: the mountain {Cities(cell.serves)} climbs on long weekends.";
				default:
				{
					if (cell.weekendWoods) return $"{cell.name}: {CityName(cell.city)}'s weekend woods, laced with trails.";
					var (before, after) = CitiesEitherSide(land, cell.s);
					return before == after
						? $"{cell.name}: deep woodland beyond {CityName(before)}."
						: $"{cell.name}: deep woodland between {CityName(before)} and {CityName(after)}.";
				}
			}
		}

		private static (int before, int after) CitiesEitherSide(LandUse land, float s)
		{
			var before = -1;
			var after = -1;
			var bestBefore = float.MaxValue;
			var bestAfter = float.MaxValue;
			for (var k = 0; k < land.cities.Count; k++)
			{
				var back = Mathf.Repeat(s - land.cities[k].s, RingSpace.Circumference);
				var ahead = Mathf.Repeat(land.cities[k].s - s, RingSpace.Circumference);
				if (back < bestBefore) (bestBefore, before) = (back, k);
				if (ahead < bestAfter) (bestAfter, after) = (ahead, k);
			}

			return (before, after);
		}

		private static string Minutes(int minutes) => minutes switch
		{
			5 => "a five-minute",
			10 => "a ten-minute",
			15 => "a quarter of an hour's",
			20 => "a twenty-minute",
			30 => "half an hour's",
			_ => $"a {minutes}-minute",
		};

		private static string Join(IList<string> names) => names.Count switch
		{
			0 => "nobody",
			1 => names[0],
			_ => string.Join(", ", names.Take(names.Count - 1)) + " and " + names[names.Count - 1],
		};

		private static string Pick(Random rng, params string[] options) => options[rng.Next(options.Length)];

		private static float Lerp(Random rng, Vector2 range) => range.x + (float)rng.NextDouble() * (range.y - range.x);

		/// English-countryside place names from roots and endings, never repeated within a ring
		private class Names
		{
			private static readonly string[] Roots =
			{
				"Ash", "Bram", "Cal", "Dun", "Elm", "Fern", "Gar", "Hol", "Keld", "Lin", "Mar", "Nor", "Oak", "Pen", "Ros",
				"Sel", "Thorn", "Wil", "Wren", "Yar", "Ald", "Brin", "Cor", "Hazel", "Lark", "Rowan", "Sorrel", "Tarn",
				"Heath", "Mill", "Aven", "Birk", "Crom", "Dal", "Esk", "Fal", "Hart", "Kes", "Lang", "Mos", "Ness",
				"Orm", "Pell", "Rill", "Stan", "Tor", "Ulver", "Wend", "Serin", "Amber", "Cleve", "Dorn", "Ember",
				"Gorse", "Holly", "Ivy", "Juniper", "Linden", "Marsh", "Quill", "Sedge", "Teal", "Vale", "Wold",
			};

			private static readonly string[] Middles = { "ing", "den", "wick", "by" };

			private readonly Random _rng;
			private readonly HashSet<string> _used = new();
			private readonly HashSet<string> _usedRoots = new();

			public Names(Random rng) => _rng = rng;

			public void Reserve(string name) => _used.Add(name);

			private string Root()
			{
				for (var attempt = 0; attempt < 50; attempt++)
				{
					var root = Roots[_rng.Next(Roots.Length)];
					if (_rng.NextDouble() < 0.25 && !"aeiouy".Contains(root[^1])) root += Middles[_rng.Next(Middles.Length)];
					if (_usedRoots.Add(root) || attempt > 40) return root;
				}

				return Roots[_rng.Next(Roots.Length)];
			}

			private string Unique(Func<string, string> make, string root = null)
			{
				for (var attempt = 0; attempt < 60; attempt++)
				{
					var name = make(root ?? Root());
					if (_used.Add(name)) return name;
				}

				var fallback = make(Root()) + " " + _used.Count;
				_used.Add(fallback);
				return fallback;
			}

			private string Pick(params string[] options) => options[_rng.Next(options.Length)];

			private static string Lower(string root) => root.ToLowerInvariant();

			public string City() => Unique(r => r + Pick("grove", "ford", "haven", "bury", "ton", "mouth", "bridge", "stead", "port"));
			public string CityQuarter(string city) => Unique(_ => city + " " + Pick("Quay", "Market", "Old Town", "Exchange", "Wharf", "Arcades"), city);
			public string Suburb(string city) => Unique(_ => Pick("", "", "", "Upper ", "Lower ") + city + " " + Pick("Heights", "Gardens", "Park", "Rise", "Hill", "Crescent", "Vale", "Green", "Terraces"), city);
			public string Farm() => Unique(r => Pick(r + "brook Farms", r + " Fields", r + "ley Orchards", r + " Acres", r + "thorpe Farms"));
			public string Rural() => Unique(r => Pick(r + " End", r + " Steads", r + " Hollow", r + "thwaite", r + " Cross"));
			public string Forest() => Unique(r => Pick(r + "wood", r + " Forest", r + " Chase", r + "holt", r + " Woods", r + "hurst"));
			public string Lake() => Unique(r => Pick("Lake " + r, r + " Water", r + "mere", r + " Tarn", r + " Pool"));
			public string Mountain() => Unique(r => Pick(r + " Fell", r + " Pike", "Mount " + r, r + " Crag", r + " Edge"));
			public string Shoulder(string peak) => Unique(_ => Pick("Lower ", "Little ", "North ", "South ") + peak, peak);
			public string Park() => Unique(r => Pick(r + " Common", r + " Meadows", r + " Green", r + " Downs", r + " Lea"));
			public string Falls(string peak) => Unique(_ => peak.Split(' ').First(x => x != "Mount") + " " + Pick("Force", "Falls", "Spout", "Linn"), peak);
			public string Depot() => Unique(r => r + Pick("", " Cross", "field", "gate") + " Depot");
		}

		// ---------------------------------------------------------------------------------------------------------
		// The map, for checking by eye: the ring in four rows of 90 degrees, cells coloured by use

		public static Color UseColour(Use use) => use switch
		{
			Use.City => new Color(0.95f, 0.93f, 0.88f),
			Use.Suburb => new Color(0.93f, 0.72f, 0.55f),
			Use.Farmland => new Color(0.93f, 0.85f, 0.35f),
			Use.Rural => new Color(0.75f, 0.68f, 0.38f),
			Use.Lake => new Color(0.30f, 0.60f, 0.90f),
			Use.Mountain => new Color(0.55f, 0.52f, 0.50f),
			Use.Parkland => new Color(0.60f, 0.85f, 0.45f),
			_ => new Color(0.16f, 0.45f, 0.22f),
		};

		private static void WriteMap(LandUse land, CellLookup sites) => WriteMap(land, sites, MapPath, null, 4);

		/// The map, with more drawn over it: draw(s, a, radius, colour) puts a dot
		public static void WriteMap(LandUse land, CellLookup sites, string path, Action<Action<float, float, float, Color>> extra, float metresPerPixel)
		{
			const int rows = 4;
			const int gap = 10;
			var rowLength = RingSpace.Circumference / rows;
			var width = Mathf.CeilToInt(rowLength / metresPerPixel);
			var rowHeight = Mathf.CeilToInt(2 * RingSpace.HalfWidth / metresPerPixel);
			var height = rows * rowHeight + (rows - 1) * gap;
			var pixels = new Color32[width * height];
			for (var p = 0; p < pixels.Length; p++) pixels[p] = new Color32(20, 20, 24, 255);

			var ids = new int[width, rowHeight];
			for (var r = 0; r < rows; r++)
			{
				for (var x = 0; x < width; x++)
				{
					for (var y = 0; y < rowHeight; y++)
					{
						var s = r * rowLength + (x + 0.5f) * metresPerPixel;
						var a = RingSpace.HalfWidth - (y + 0.5f) * metresPerPixel;
						ids[x, y] = sites.Nearest(s, a);
					}
				}

				for (var x = 0; x < width; x++)
				{
					for (var y = 0; y < rowHeight; y++)
					{
						var cell = land.cells[ids[x, y]];
						var c = UseColour(cell.use);
						var a = RingSpace.HalfWidth - (y + 0.5f) * metresPerPixel;
						var edge = (x + 1 < width && ids[x + 1, y] != ids[x, y]) || (y + 1 < rowHeight && ids[x, y + 1] != ids[x, y]);
						if (edge) c *= 0.55f;
						if (Mathf.Abs(a) < RingSpace.CanalHalfWidth) c = Color.Lerp(c, new Color(0.2f, 0.45f, 0.8f), 0.75f);
						c.a = 1;
						// Row r is drawn top to bottom; textures count rows from the bottom
						var py = height - 1 - (r * (rowHeight + gap) + y);
						pixels[py * width + x] = c;
					}
				}
			}

			void Dot(float s, float a, float radiusMetres, Color colour, bool ring)
			{
				s = RingSpace.Wrap(s);
				var r = Mathf.Min(rows - 1, (int)(s / rowLength));
				var cx = (s - r * rowLength) / metresPerPixel;
				var cy = (RingSpace.HalfWidth - a) / metresPerPixel;
				var rad = Mathf.Max(1.5f, radiusMetres / metresPerPixel);
				for (var x = Mathf.FloorToInt(cx - rad); x <= cx + rad; x++)
				{
					for (var y = Mathf.FloorToInt(cy - rad); y <= cy + rad; y++)
					{
						if (x < 0 || x >= width || y < 0 || y >= rowHeight) continue;
						var d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
						if (d > rad || ring && d < rad - 1.2f) continue;
						var py = height - 1 - (r * (rowHeight + gap) + y);
						pixels[py * width + x] = colour;
					}
				}
			}

			if (extra != null)
			{
				foreach (var lake in land.lakes) Dot(lake.s, lake.a, lake.radius * 0.95f, new Color(0.1f, 0.3f, 0.75f), false);
				extra((s, a, r, c) => Dot(s, a, r, c, false));
				foreach (var port in land.spaceports) Dot(port.s, port.a, 30, Color.white, true);
				goto Save;
			}

			foreach (var lake in land.lakes) Dot(lake.s, lake.a, lake.radius, new Color(0.1f, 0.3f, 0.75f), false);
			foreach (var peak in land.peaks)
			{
				Dot(peak.s, peak.a, peak.radius, new Color(0.25f, 0.22f, 0.2f), true);
				Dot(peak.s, peak.a, 6, Color.white, false);
			}

			foreach (var fall in land.falls)
			{
				for (var t = 0f; t <= 1; t += 0.05f)
				{
					Dot(fall.topS + RingSpace.Delta(fall.topS, fall.bottomS) * t, Mathf.Lerp(fall.topA, fall.bottomA, t), 3, new Color(0.6f, 0.85f, 1f), false);
				}
			}

			foreach (var port in land.spaceports) Dot(port.s, port.a, 18, port.inCity ? Color.white : new Color(0.85f, 0.85f, 0.85f), true);
			foreach (var station in land.stations) Dot(station.s, 0, station.inCity ? 12 : 7, new Color(0.9f, 0.15f, 0.15f), false);

			Save:
			var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
			texture.SetPixels32(pixels);
			texture.Apply();
			File.WriteAllBytes(path, texture.EncodeToPNG());
			UnityEngine.Object.DestroyImmediate(texture);
			AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
		}
	}
}
