using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Kind = FairWeather.Parcels.Kind;
using Random = System.Random;
using Use = FairWeather.LandUse.Use;

namespace FairWeather.Generation
{
	/// Level 4: the plots. Each use divides its land its own way, after Vanegas et al. but by rule rather than by
	/// polygon splitting, since the networks here are simple: city blocks between the cross streets are packed with
	/// plots in two bands (canal side and wall side): the station square by the station, one needle tower's plaza,
	/// glass domes, terraced and glass towers, curved mid-rise blocks and small gardens, all kept clear of the
	/// walkways and skywalks (towers beside a skywalk get a bridge to it). Suburbs: villas and terraces along the
	/// avenues and closes, crescents round some turning circles. The country: homesteads by the lanes, a farmyard
	/// for each farm. Recreation: a boathouse on each lake, a hut near each summit, pavilions and playgrounds in the
	/// parks, picnic shelters in the weekend woods. Spaceports: a hangar and a depot (a terminal in a city) by
	/// each pad. Writes parcels.json and the plot grid (the kind of plot, for the surface and the ecology).
	public class ParcelNode : GenNode
	{
		public override string Id => "Parcels.Plots";
		public override int Level => 4;
		public override string Description => "Plots by use: city blocks, suburban lots, homesteads, farmyards, recreation, spaceports";
		public override string[] Inputs => new[] { "Macro.LandUse", "Networks.Routes", "Terrain.Height", "Terrain.Fields" };

		public const string JsonPath = GenStore.Root + "/parcels.json";
		public const string PlotGrid = "plot";
		public const string MapPath = GenStore.Root + "/parcels.png";

		public override string Fingerprint(GenContext context) => context.Plan.seed + JsonUtility.ToJson(context.Settings.parcels);

		private static Parcels _cached;

		public static Parcels Load()
		{
			if (_cached != null) return _cached;
			return _cached = File.Exists(JsonPath) ? Parcels.FromJson(File.ReadAllText(JsonPath)) : null;
		}

		public override void Run(GenContext context, GenScope scope)
		{
			var land = LandUseNode.Load() ?? throw new InvalidOperationException("Run Macro.LandUse first");
			var networks = NetworkNode.Load() ?? throw new InvalidOperationException("Run Networks.Routes first");
			var parcels = new Builder(context, land, networks).Build();
			File.WriteAllText(JsonPath, parcels.ToJson());
			AssetDatabase.ImportAsset(JsonPath, ImportAssetOptions.ForceUpdate);
			_cached = parcels;
			Rasterise(context, parcels);
			NetworkNode.WriteMap(land, networks, MapPath, dot =>
			{
				foreach (var p in parcels.parcels)
				{
					var colour = p.kind switch
					{
						<= Kind.CityGarden => new Color(0.55f, 0.1f, 0.6f),
						<= Kind.Crescent => new Color(0.75f, 0.25f, 0.2f),
						<= Kind.Farmyard => new Color(0.5f, 0.3f, 0.1f),
						<= Kind.PicnicShelter => new Color(0.1f, 0.5f, 0.5f),
						_ => new Color(0.3f, 0.3f, 0.35f),
					};
					for (var x = -p.halfLength; x <= p.halfLength; x += 1.5f)
					{
						for (var y = -p.halfDepth; y <= p.halfDepth; y += 1.5f)
						{
							if (p.round && x * x + y * y > p.halfLength * p.halfLength) continue;
							var q = p.Point(x, y);
							dot(q.x, q.y, 1, colour);
						}
					}
				}
			});
			var counts = parcels.parcels.GroupBy(p => p.kind).OrderBy(g => g.Key).Select(g => $"{g.Count()} {g.Key}");
			context.Log.Add($"{parcels.parcels.Count} plots ({string.Join(", ", counts)})");
		}

		private static void Rasterise(GenContext context, Parcels parcels)
		{
			var grid = context.Store.Grid(PlotGrid);
			for (var c = 0; c < RingSpace.Chunks; c++) Array.Clear(grid.Chunk(c), 0, grid.Chunk(c).Length);
			foreach (var p in parcels.parcels)
			{
				var reach = Mathf.Sqrt(p.halfLength * p.halfLength + p.halfDepth * p.halfDepth);
				var gi0 = Mathf.FloorToInt((p.s - reach) / RingGrid.CellAlong);
				var gi1 = Mathf.CeilToInt((p.s + reach) / RingGrid.CellAlong);
				var j0 = Mathf.Max(0, Mathf.FloorToInt((p.a - reach + RingSpace.HalfWidth) / RingGrid.CellAcross));
				var j1 = Mathf.Min(RingGrid.VertsAcross - 1, Mathf.CeilToInt((p.a + reach + RingSpace.HalfWidth) / RingGrid.CellAcross));
				var total = RingSpace.Chunks * RingGrid.CellsAlong;
				for (var gi = gi0; gi <= gi1; gi++)
				{
					var g = ((gi % total) + total) % total;
					var chunk = g / RingGrid.CellsAlong;
					var i = g % RingGrid.CellsAlong;
					var s = RingGrid.S(chunk, i);
					for (var j = j0; j <= j1; j++)
					{
						if (!p.Contains(s, RingGrid.A(j))) continue;
						grid.Set(chunk, i, j, (int)p.kind + 1);
						if (i == 0) grid.Set((chunk + RingSpace.Chunks - 1) % RingSpace.Chunks, RingGrid.CellsAlong, j, (int)p.kind + 1);
					}
				}
			}

			context.Store.SaveGrid(PlotGrid);
		}

		private class Builder
		{
			private readonly GenContext _context;
			private readonly LandUse _land;
			private readonly Networks _net;
			private readonly CellLookup _cells;
			private readonly RingGrid _height, _water, _slope;
			private readonly GenerationSettings.ParcelSettings _set;
			private readonly GenerationSettings.NetworkSettings _ways;
			private readonly Random _rng;
			private readonly Parcels _out = new();

			// Segments of every way that plots must keep clear of, bucketed along the ring
			private const float Bucket = 50;
			private readonly List<(Vector2 p0, Vector2 p1, float half, Networks.Kind kind)>[] _segments;
			private readonly List<Parcels.Parcel>[] _placed;

			public Builder(GenContext context, LandUse land, Networks networks)
			{
				_context = context;
				_land = land;
				_net = networks;
				_cells = new CellLookup(land);
				_height = context.Store.Grid("height");
				_water = context.Store.Grid("water");
				_slope = context.Store.Grid("slope");
				_set = context.Settings.parcels;
				_ways = context.Settings.networks;
				_rng = new Random(context.Seed("Parcels.Plots", "layout"));

				var buckets = Mathf.CeilToInt(RingSpace.Circumference / Bucket);
				_segments = new List<(Vector2, Vector2, float, Networks.Kind)>[buckets];
				_placed = new List<Parcels.Parcel>[buckets];
				for (var b = 0; b < buckets; b++)
				{
					_segments[b] = new List<(Vector2, Vector2, float, Networks.Kind)>();
					_placed[b] = new List<Parcels.Parcel>();
				}

				foreach (var route in networks.routes)
				{
					if (route.kind is Networks.Kind.Monorail or Networks.Kind.StationDeck or Networks.Kind.Footbridge) continue;
					var count = route.loop ? route.points.Count + 1 : route.points.Count;
					for (var k = 1; k < count; k++)
					{
						var p0 = route.points[k - 1];
						var p1 = route.points[k % route.points.Count];
						// Ramps high above the ground don't block (a lawn can pass under); skywalks always keep clear
						if (route.elevated && route.kind != Networks.Kind.Skywalk && Mathf.Min(p0.z, p1.z) > 7) continue;
						var seg = (new Vector2(p0.x, p0.y), new Vector2(p0.x + RingSpace.Delta(p0.x, p1.x), p1.y), route.width / 2, route.kind);
						var b0 = Mathf.FloorToInt(Mathf.Min(seg.Item1.x, seg.Item2.x) / Bucket);
						var b1 = Mathf.FloorToInt(Mathf.Max(seg.Item1.x, seg.Item2.x) / Bucket);
						for (var b = b0; b <= b1; b++) _segments[(b % buckets + buckets) % buckets].Add(seg);
					}
				}
			}

			private int BucketOf(float s) => Mathf.Clamp((int)(RingSpace.Wrap(s) / Bucket), 0, _segments.Length - 1);
			private float Range(Vector2 r) => r.x + (float)_rng.NextDouble() * (r.y - r.x);
			private float Range(float a, float b) => a + (float)_rng.NextDouble() * (b - a);
			private bool Chance(float p) => _rng.NextDouble() < p;
			private LandUse.Cell CellAt(float s, float a) => _land.cells[_cells.Nearest(s, a)];
			private bool Wet(float s, float a) => _water.Sample(s, a) > 0.02f || _height.Sample(s, a) < RingSpace.WaterLevel + 0.5f;

			public Parcels Build()
			{
				Spaceports();
				CityLandmarks();
				Cities();
				Suburbs();
				Country();
				Recreation();
				Landmarks();
				Machinery();
				return _out;
			}

			// ---- placing and testing plots

			private Parcels.Parcel Plot(Kind kind, float s, float a, float length, float depth, float yaw, bool round = false) => new()
			{
				kind = kind,
				s = RingSpace.Wrap(s),
				a = a,
				halfLength = length / 2,
				halfDepth = round ? length / 2 : depth / 2,
				yaw = yaw,
				round = round,
			};

			/// The plot's sample points: its centre, corners and a grid over it
			private IEnumerable<Vector2> Samples(Parcels.Parcel p)
			{
				var nx = Mathf.Max(1, Mathf.CeilToInt(p.halfLength / 3));
				var ny = Mathf.Max(1, Mathf.CeilToInt(p.halfDepth / 3));
				for (var i = -nx; i <= nx; i++)
				{
					for (var j = -ny; j <= ny; j++)
					{
						var x = p.halfLength * i / nx;
						var y = p.halfDepth * j / ny;
						if (p.round && x * x + y * y > p.halfLength * p.halfLength * 1.02f) continue;
						yield return p.Point(x, y);
					}
				}
			}

			/// Whether the plot is free: on dry, not too steep ground inside the floor, clear of every way (by margin)
			/// and of the plots already placed (by gap)
			private bool Free(Parcels.Parcel p, float margin, float gap, float maxSlope = 14, bool allowWays = false)
			{
				foreach (var q in Samples(p))
				{
					if (Mathf.Abs(q.y) < RingSpace.PathOuter + 2 || Mathf.Abs(q.y) > RingSpace.HalfWidth - 2) return false;
					if (Wet(q.x, q.y) || _slope.Sample(q.x, q.y) > maxSlope) return false;
				}

				foreach (var port in _land.spaceports)
				{
					if (port.height > 6) continue;   // on a station's roof
					if (RingSpace.Distance(port.s, port.a, p.s, p.a) < port.radius + Mathf.Max(p.halfLength, p.halfDepth) * (p.round ? 1 : 0.7f)) return false;
				}

				var reach = Mathf.Max(p.halfLength, p.halfDepth) * 1.5f + 30;
				var b0 = BucketOf(p.s - reach);
				var n = Mathf.CeilToInt(2 * reach / Bucket) + 1;
				for (var k = 0; k <= n; k++)
				{
					var b = (b0 + k) % _segments.Length;
					if (!allowWays)
					{
						foreach (var (p0, p1, half, _) in _segments[b])
						{
							if (SegmentTouches(p, p0, p1, half + margin)) return false;
						}
					}

					foreach (var other in _placed[b])
					{
						if (Overlaps(p, other, gap)) return false;
					}
				}

				return true;
			}

			private static bool SegmentTouches(Parcels.Parcel p, Vector2 p0, Vector2 p1, float margin)
			{
				var ds = p1.x - p0.x;
				var da = p1.y - p0.y;
				var length = Mathf.Sqrt(ds * ds + da * da);
				var steps = Mathf.Max(1, Mathf.CeilToInt(length / 1.5f));
				for (var k = 0; k <= steps; k++)
				{
					var t = (float)k / steps;
					if (p.Contains(p0.x + ds * t, p0.y + da * t, margin)) return true;
				}

				return false;
			}

			private bool Overlaps(Parcels.Parcel p, Parcels.Parcel q, float gap)
			{
				if (RingSpace.Distance(p.s, p.a, q.s, q.a) > (Mathf.Max(p.halfLength, p.halfDepth) + Mathf.Max(q.halfLength, q.halfDepth)) * 1.42f + gap) return false;
				return Samples(p).Any(x => q.Contains(x.x, x.y, gap)) || Samples(q).Any(x => p.Contains(x.x, x.y, gap));
			}

			private Parcels.Parcel Place(Parcels.Parcel p, string name = null)
			{
				p.id = _out.parcels.Count;
				p.cell = _cells.Nearest(p.s, p.a);
				p.name = name;
				_out.parcels.Add(p);
				var reach = Mathf.Max(p.halfLength, p.halfDepth) * 1.42f;
				for (var b = BucketOf(p.s - reach); ; b = (b + 1) % _placed.Length)
				{
					_placed[b].Add(p);
					if (b == BucketOf(p.s + reach)) break;
				}

				return p;
			}

			/// Try a plot, then smaller versions of it; place the first that is free. record: count it as a plot that
			/// didn't fit if none is free (false when trying one spot of many, where the next spot may do: a search
			/// records its own failure once, if it ends with nothing placed)
			private Parcels.Parcel TryPlace(Parcels.Parcel p, float margin, float gap, string name = null, float shrink = 0.8f, int tries = 3, float maxSlope = 14,
				bool record = true)
			{
				for (var k = 0; k < tries; k++)
				{
					if (Free(p, margin, gap, maxSlope)) return Place(p, name);
					p.halfLength *= shrink;
					p.halfDepth *= p.round ? shrink : Mathf.Sqrt(shrink);
					if (p.round) p.halfDepth = p.halfLength;
				}

				if (record) _out.failed.Add(new Vector3(p.s, p.a, (int)p.kind));
				return null;
			}

			/// Where the nearest skywalk passes beside a plot (within reach of its edge), for a bridge across to it
			private void LinkSkywalk(Parcels.Parcel p)
			{
				var best = float.MaxValue;
				var reach = Mathf.Max(p.halfLength, p.halfDepth) + 12;
				foreach (var (p0, p1, _, kind) in _segments[BucketOf(p.s)])
				{
					if (kind != Networks.Kind.Skywalk) continue;
					var ds = p1.x - p0.x;
					var da = p1.y - p0.y;
					var len2 = Mathf.Max(1e-4f, ds * ds + da * da);
					var local = new Vector2(p.s - p0.x, p.a - p0.y);
					local.x = RingSpace.Delta(p0.x, p.s);
					var t = Mathf.Clamp01((local.x * ds + local.y * da) / len2);
					var q = new Vector2(p0.x + ds * t, p0.y + da * t);
					var d = RingSpace.Distance(q.x, q.y, p.s, p.a);
					if (d < best && d < reach)
					{
						best = d;
						p.skywalk = true;
						p.skywalkAt = new Vector2(RingSpace.Wrap(q.x), q.y);
					}
				}
			}

			// ---- cities

			private void Cities()
			{
				var streets = _net.routes.Where(r => r.kind == Networks.Kind.MainStreet && !r.name.EndsWith(" Avenue")).ToList();
				var crosses = _net.routes.Where(r => r.kind == Networks.Kind.Street && r.name.Contains(" Cross ")).ToList();
				var needles = new HashSet<int>();
				foreach (var street in streets)
				{
					var side = street.points[0].y > 0 ? 1 : -1;
					var s0 = street.points[0].x;
					var s1 = s0 + RingSpace.Delta(s0, street.points[^1].x);
					if (s1 < s0) s1 += RingSpace.Circumference;
					var cuts = crosses.Where(c => Mathf.Sign(c.points[0].y) == side)
						.Select(c => s0 + Mathf.Repeat(c.points[0].x - s0, RingSpace.Circumference))
						.Where(s => s > s0 && s < s1).OrderBy(s => s).ToList();
					cuts.Insert(0, s0);
					cuts.Add(s1);

					var city = CellAt((s0 + s1) / 2, side * 80).city;
					var station = _land.stations.Where(st => st.inCity && st.city == city)
						.OrderBy(st => Mathf.Abs(RingSpace.Delta(st.s, (s0 + s1) / 2))).FirstOrDefault();
					var yaw = side > 0 ? 180 : 0;   // fronts face the canal

					// The station square on the canal side, round the foot of the station's crossing
					if (station != null && Within(station.s, s0, s1))
					{
						var square = Plot(Kind.StationSquare, station.s, side * (RingSpace.PathOuter + 30), 64, 44, yaw);
						Place(square, station.name + " Square");
					}

					var frontNear = _ways.skywalkInner + _ways.skywalkWander + _ways.skywalkWidth / 2 + 2;
					var frontFar = _ways.skywalkOuter - _ways.skywalkWander - _ways.skywalkWidth / 2 - 2;

					// One needle tower per city, on its own plaza near the station
					if (city >= 0 && station != null && !needles.Contains(city) && Within(station.s, s0, s1))
					{
						foreach (var offset in new[] { 90f, -90f, 125f, -125f, 160f, -160f, 60f, -60f })
						{
							var needle = Plot(Kind.NeedleTower, station.s + offset, side * (frontNear + frontFar) / 2, 34, 34, yaw, true);
							if (!Within(needle.s, s0 + 20, s1 - 20)) continue;
							if (TryPlace(needle, 2, 4, _land.cities[city].name + " Needle", 0.85f, 2, record: false) == null) continue;
							needles.Add(city);
							break;
						}

						if (!needles.Contains(city)) _out.failed.Add(new Vector3(station.s, side * (frontNear + frontFar) / 2, (int)Kind.NeedleTower));
					}

					var frontA = new Vector2(_ways.skywalkInner + _ways.skywalkWander + _ways.skywalkWidth / 2 + 2,
						_ways.skywalkOuter - _ways.skywalkWander - _ways.skywalkWidth / 2 - 2);
					var backA = new Vector2(_ways.mainStreetA + _ways.cityStreetWidth / 2 + 3, RingSpace.HalfWidth - 3);
					for (var k = 1; k < cuts.Count; k++)
					{
						var b0 = cuts[k - 1] + (k == 1 ? 3 : _ways.crossStreetWidth / 2 + 3);
						var b1 = cuts[k] - (k == cuts.Count - 1 ? 3 : _ways.crossStreetWidth / 2 + 3);
						var core = station != null ? 1 - Mathf.Clamp01(Mathf.Abs(RingSpace.Delta(station.s, (b0 + b1) / 2)) / 280) : 0.5f;
						PackBand(side, b0, b1, frontA, yaw, true, core);
						PackBand(side, b0, b1, backA, yaw, false, core);
					}
				}
			}

			private static bool Within(float s, float s0, float s1) => Mathf.Repeat(s - s0, RingSpace.Circumference) <= s1 - s0;

			/// Fill one band of a block with plots along the ring: one plot across the band, or two back to back
			private void PackBand(int side, float b0, float b1, Vector2 band, float yaw, bool canalSide, float core)
			{
				_core = core;
				var depth = band.y - band.x;
				var x = b0 + Range(0, 6);
				var guard = 0;
				while (x < b1 - 10 && guard++ < 40)
				{
					var (kind, length, plotDepth) = PickCityPlot(canalSide, depth, b1 - x);
					if (length <= 0) break;
					var s = x + length / 2;
					var pair = plotDepth * 2 + 6 <= depth && kind != Kind.Dome;
					var placedAny = false;
					if (pair)
					{
						var near = side * (band.x + plotDepth / 2 + 1);
						var far = side * (band.y - plotDepth / 2 - 1);
						placedAny |= TryCity(Plot(kind, s, near, length, plotDepth, yaw)) != null;
						var (kind2, _, depth2) = PickCityPlot(canalSide, depth, length, length);
						placedAny |= TryCity(Plot(kind2, s, side * (band.y - depth2 / 2 - 1), length, Mathf.Min(depth2, plotDepth + 10), yaw)) != null;
					}
					else
					{
						// A single plot across the band; if something is in the way, slide it along a little
						foreach (var shift in new[] { 0f, 5f, 10f, 15f })
						{
							if (x + shift + length > b1) break;
							var plot = Plot(kind, s + shift, side * (band.x + band.y) / 2, length, Mathf.Min(plotDepth, depth - 2), yaw, kind == Kind.Dome);
							if (TryCity(plot) == null) continue;
							placedAny = true;
							x += shift;
							break;
						}
					}

					x += (placedAny ? length : 6) + Range(_set.plotGap);
				}
			}

			private Parcels.Parcel TryCity(Parcels.Parcel p)
			{
				var placed = TryPlace(p, _set.wayMargin, _set.plotGap.x, null, 0.8f, 3, 10, false);
				if (placed != null && placed.kind is Kind.TerracedTower or Kind.GlassTower or Kind.MidRise or Kind.Dome) LinkSkywalk(placed);
				return placed;
			}

			/// What a city plot is, and its size: towers and domes on the canal side, taller terraced towers and
			/// curved blocks against the wall
			private float _core = 1;

			private (Kind kind, float length, float depth) PickCityPlot(bool canalSide, float bandDepth, float room, float? fixedLength = null)
			{
				for (var tries = 0; tries < 6; tries++)
				{
					// Away from the core the city steps down: mid-rise blocks and gardens take over from towers
					if (_rng.NextDouble() > 0.35 + 0.65 * _core)
					{
						var soft = _rng.NextDouble() < 0.65
							? (Kind.MidRise, Range(36, 56), Range(16, 22))
							: (Kind.CityGarden, Range(16, 26), Range(18, 30));
						if (fixedLength.HasValue) soft.Item2 = fixedLength.Value;
						if (soft.Item2 <= room && soft.Item3 <= bandDepth - 2) return soft;
					}

					var r = _rng.NextDouble();
					(Kind kind, float length, float depth) pick;
					if (canalSide)
					{
						pick = r switch
						{
							< 0.36 => (Kind.Dome, Range(30, 42), 0),
							< 0.58 => (Kind.TerracedTower, Range(22, 28), Range(22, 28)),
							< 0.74 => (Kind.GlassTower, Range(16, 20), Range(16, 20)),
							< 0.9 => (Kind.MidRise, Range(40, 58), Range(16, 22)),
							_ => (Kind.CityGarden, Range(14, 24), Range(16, 28)),
						};
					}
					else
					{
						pick = r switch
						{
							< 0.45 => (Kind.TerracedTower, Range(24, 32), Range(24, 32)),
							< 0.62 => (Kind.GlassTower, Range(16, 22), Range(16, 22)),
							< 0.88 => (Kind.MidRise, Range(40, 64), Range(18, 24)),
							< 0.95 => (Kind.Dome, Range(30, 40), 0),
							_ => (Kind.CityGarden, Range(14, 24), Range(16, 28)),
						};
					}

					if (pick.kind == Kind.Dome) pick.depth = pick.length;
					if (fixedLength.HasValue)
					{
						if (pick.kind == Kind.Dome) continue;
						pick.length = fixedLength.Value;
					}

					if (pick.length <= room && pick.depth <= bandDepth - 2) return pick;
				}

				return room >= 14 ? (Kind.CityGarden, Mathf.Min(room, 20), Mathf.Min(bandDepth - 2, 24)) : (Kind.CityGarden, 0, 0);
			}

			// ---- suburbs

			private void Suburbs()
			{
				foreach (var route in _net.routes.Where(r => r.kind == Networks.Kind.MainStreet && r.name.EndsWith(" Avenue") ||
				                                              r.kind == Networks.Kind.Close))
				{
					var close = route.kind == Networks.Kind.Close;
					foreach (var sideOf in new[] { 1, -1 })
					{
						var travelled = Range(4, 12);
						var total = 0f;
						for (var k = 1; k < route.points.Count; k++)
						{
							var p0 = route.points[k - 1];
							var p1 = route.points[k];
							var step = new Vector2(RingSpace.Delta(p0.x, p1.x), p1.y - p0.y);
							var length = step.magnitude;
							if (length < 0.01f) continue;
							var dir = step / length;
							var across = new Vector2(-dir.y, dir.x) * sideOf;
							while (travelled < total + length)
							{
								var t = (travelled - total) / length;
								var at = new Vector2(p0.x + step.x * t, p0.y + step.y * t);
								// Tighter near the town (more terraces), looser and greener further out
								var fromTown = Mathf.Clamp01(_land.cities.Min(c => Mathf.Abs(RingSpace.Delta(c.s, at.x))) / 500f);
								var terrace = !close && Chance(_set.terraceShare * (1.6f - 1.2f * fromTown));
								var units = terrace ? _rng.Next(3, 6) : 1;
								var lotLength = terrace ? units * Range(6.5f, 8) : Range(_set.villaLength) * (1 + 0.35f * fromTown);
								var lotDepth = terrace ? Range(14, 18) : Range(_set.villaDepth);
								var offset = route.width / 2 + _set.frontGarden + lotDepth / 2;
								var centre = at + dir * lotLength / 2 + across * offset;
								var yaw = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg + (sideOf > 0 ? 180 : 0);
								var lot = Plot(terrace ? Kind.Terrace : Kind.Villa, centre.x, centre.y, lotLength, lotDepth, yaw);
								lot.units = units;
								if (CellAt(lot.s, lot.a).use == Use.Suburb && TryPlace(lot, 1.5f, 3, null, 0.85f, 2, record: false) != null)
								{
									travelled += lotLength + Range(3, 7) * (1 + 1.5f * fromTown);
								}
								else
								{
									travelled += 6;
								}
							}

							total += length;
						}
					}

					if (!close || route.points.Count < 2) continue;

					// Round the turning circle: a crescent facing it, or a few villas
					var end = route.points[^1];
					var before = route.points[^2];
					var outDir = new Vector2(RingSpace.Delta(before.x, end.x), end.y - before.y).normalized;
					var baseYaw = Mathf.Atan2(outDir.y, outDir.x) * Mathf.Rad2Deg;
					if (Chance(_set.crescentShare))
					{
						var centre = new Vector2(end.x, end.y) + outDir * (route.endCircle + _set.frontGarden + 8);
						var crescent = Plot(Kind.Crescent, centre.x, centre.y, Range(34, 46), 16, baseYaw - 90 + 180);
						crescent.units = _rng.Next(5, 9);
						if (TryPlace(crescent, 1.5f, 3, null, 0.85f, 2, record: false) != null) continue;
					}

					foreach (var turn in new[] { -70f, 0f, 70f })
					{
						var angle = (baseYaw + turn) * Mathf.Deg2Rad;
						var dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
						var depth = Range(_set.villaDepth);
						var centre = new Vector2(end.x, end.y) + dir * (route.endCircle + _set.frontGarden + depth / 2);
						TryPlace(Plot(Kind.Villa, centre.x, centre.y, Range(_set.villaLength), depth, baseYaw + turn + 90), 1.5f, 3, null, 0.85f, 2);
					}
				}
			}

			// ---- the country

			private void Country()
			{
				foreach (var cell in _land.cells.Where(c => c.use is Use.Rural or Use.Farmland))
				{
					var kind = cell.use == Use.Rural ? Kind.Homestead : Kind.Farmyard;
					var wanted = cell.use == Use.Rural ? _rng.Next(_set.homesteadsPerCell.x, _set.homesteadsPerCell.y + 1) : 1;
					var size = kind == Kind.Homestead ? new Vector2(34, 28) : new Vector2(46, 36);
					var name = kind == Kind.Farmyard ? cell.name.Replace(" Farms", "").Replace(" Fields", "").Replace(" Orchards", "").Replace(" Acres", "") + " Farm" : null;
					var placed = new List<Vector2>();

					// Beside the lanes and tracks through the cell, facing them
					var spots = new List<(Vector2 at, Vector2 dir, float half)>();
					foreach (var route in _net.routes.Where(r => r.kind is Networks.Kind.Lane or Networks.Kind.Track))
					{
						for (var k = 1; k < route.points.Count; k += 3)
						{
							var p = route.points[k];
							if (_cells.Nearest(p.x, p.y) != cell.id) continue;
							var q = route.points[k - 1];
							var dir = new Vector2(RingSpace.Delta(q.x, p.x), p.y - q.y).normalized;
							spots.Add((new Vector2(p.x, p.y), dir, route.width / 2));
						}
					}

					foreach (var (at, dir, half) in spots.OrderBy(_ => _rng.Next()))
					{
						if (placed.Count >= wanted) break;
						if (placed.Any(p => RingSpace.Distance(p.x, p.y, at.x, at.y) < _set.homesteadSpacing)) continue;
						var sideOf = Chance(0.5f) ? 1 : -1;
						var across = new Vector2(-dir.y, dir.x) * sideOf;
						var centre = at + across * (half + 8 + size.y / 2);
						var yaw = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg + (sideOf > 0 ? 180 : 0);
						var plot = TryPlace(Plot(kind, centre.x, centre.y, size.x, size.y, yaw), 2, 6, name, 0.85f, 2);
						if (plot != null) placed.Add(at);
					}

					// No lane through it: by the canal path, facing it
					if (placed.Count == 0)
					{
						var side = Mathf.Sign(cell.a);
						var plot = Plot(kind, cell.s, side * (RingSpace.PathOuter + 10 + size.y / 2), size.x, size.y, side > 0 ? 180 : 0);
						TryPlace(plot, 2, 6, name, 0.85f, 2);
					}
				}
			}

			// ---- recreation

			private void Recreation()
			{
				// A boathouse on each lake, on the shore nearest the canal, facing the water
				for (var k = 0; k < _land.lakes.Count; k++)
				{
					var lake = _land.lakes[k];
					foreach (var turn in new[] { 0f, 40f, -40f, 80f, -80f, 180f })
					{
						var angle = (Mathf.Sign(-lake.a) * 90 + turn) * Mathf.Deg2Rad;
						var ds = Mathf.Cos(angle);
						var da = Mathf.Sin(angle);
						var r = TerrainShape.Shore(lake, ds, da, k);
						var yaw = angle * Mathf.Rad2Deg + 90;   // front towards the lake's centre
						var boathouse = Plot(Kind.Boathouse, lake.s + ds * (r * lake.stretch + 6), lake.a + da * (r + 6), 12, 9, yaw);
						if (TryPlace(boathouse, 0.5f, 3, lake.name + " Boathouse", 1, 1, record: false) != null) break;
					}

					if (!_out.parcels.Exists(p => p.name == lake.name + " Boathouse")) _out.failed.Add(new Vector3(lake.s, lake.a, (int)Kind.Boathouse));
				}

				// A hut near each summit, where its path ends
				foreach (var peak in _land.peaks)
				{
					var path = _net.routes.Find(r => r.kind == Networks.Kind.Path && r.name == peak.name + " Path");
					var end = path != null ? path.points[Mathf.Max(0, path.points.Count - 4)] : new Vector3(peak.s, peak.a * 0.9f, 0);
					var hut = Plot(Kind.SummitHut, end.x, end.y + Mathf.Sign(peak.a) * -8, 9, 7, 0);
					if (!Free(hut, 0.5f, 2, 35)) hut = Plot(Kind.SummitHut, end.x + 10, end.y, 9, 7, 0);
					Place(hut, peak.name + " Hut");
				}

				// Pavilions and playgrounds beside the park circuits, picnic shelters on the weekend woods' trails
				foreach (var cell in _land.cells.Where(c => c.use == Use.Parkland || c.weekendWoods))
				{
					var loop = _net.routes.Where(r => r.kind == Networks.Kind.Path && r.cell == cell.id).SelectMany(r => r.points).ToList();
					if (loop.Count == 0) continue;
					var kinds = cell.use == Use.Parkland ? new[] { Kind.Pavilion, Kind.Playground } : new[] { Kind.PicnicShelter };
					foreach (var kind in kinds)
					{
						var size = kind switch { Kind.Pavilion => new Vector2(12, 12), Kind.Playground => new Vector2(22, 18), _ => new Vector2(8, 8) };
						var placedOne = false;
						foreach (var p in loop.OrderBy(_ => _rng.Next()).Take(12))
						{
							var toCentre = new Vector2(RingSpace.Delta(p.x, cell.s), cell.a - p.y).normalized;
							var centre = new Vector2(p.x, p.y) + toCentre * (_ways.pathWidth / 2 + 3 + size.y / 2);
							var yaw = Mathf.Atan2(toCentre.y, toCentre.x) * Mathf.Rad2Deg - 90 + 180;
							if (TryPlace(Plot(kind, centre.x, centre.y, size.x, size.y, yaw), 1, 4, null, 1, 1, record: false) != null)
							{
								placedOne = true;
								break;
							}
						}

						if (!placedOne) _out.failed.Add(new Vector3(cell.s, cell.a, (int)kind));
					}
				}
			}

			// ---- landmarks: one or so per district, so places can be told apart

			/// Search outwards from a point for a free spot for a plot (in rings), keeping to a predicate
			private Parcels.Parcel PlaceNear(Kind kind, float s, float a, float length, float depth, float yaw, string name,
				Func<Vector2, bool> ok = null, float reach = 90, float maxSlope = 14, bool round = false, float margin = 2)
			{
				for (var r = 0f; r <= reach; r += 8)
				{
					var steps = r == 0 ? 1 : Mathf.CeilToInt(2 * Mathf.PI * r / 10);
					var phase = (float)_rng.NextDouble() * Mathf.PI * 2;
					for (var k = 0; k < steps; k++)
					{
						var angle = phase + 2 * Mathf.PI * k / steps;
						var p = new Vector2(RingSpace.Wrap(s + Mathf.Cos(angle) * r), a + Mathf.Sin(angle) * r);
						if (ok != null && !ok(p)) continue;
						var plot = Plot(kind, p.x, p.y, length, depth, yaw, round);
						if (Free(plot, margin, 4, maxSlope)) return Place(plot, name);
					}
				}

				_out.failed.Add(new Vector3(s, a, (int)kind));
				return null;
			}

			private static float FacingCanal(float a) => a > 0 ? 180 : 0;

			/// The city's own landmarks, placed before its blocks are packed: a civic crescent hall on the wall side of
			/// the main promenade near the station, and a way down to the service tunnels by the station square
			private void CityLandmarks()
			{
				for (var k = 0; k < _land.cities.Count; k++)
				{
					var city = _land.cities[k];
					var station = _land.stations.Find(st => st.inCity && st.city == k);
					var at = station?.s ?? city.s;
					// City: a civic crescent hall on the wall side of the main promenade, near the station
					var side = _rng.NextDouble() < 0.5 ? 1 : -1;
					var civic = PlaceNear(Kind.Civic, at + Range(-60, 60), side * 155, 58, 32, FacingCanal(side), city.name + " Hall",
						p => CellAt(p.x, p.y).use == Use.City && Mathf.Abs(p.y) > 128, 140, 10);
					if (civic == null) PlaceNear(Kind.Civic, at, -side * 155, 50, 28, FacingCanal(-side), city.name + " Hall",
						p => CellAt(p.x, p.y).use == Use.City && Mathf.Abs(p.y) > 128, 160, 10);

					// A way down to the service tunnels, by the station square
					PlaceNear(Kind.TransitEntrance, at + 45, side * 80, 14, 8, 90, city.name + " Underground",
						p => CellAt(p.x, p.y).use == Use.City, 80, 8, false, 1);

				}
			}

			private void Landmarks()
			{
				for (var k = 0; k < _land.cities.Count; k++)
				{
					var city = _land.cities[k];
					var station = _land.stations.Find(st => st.inCity && st.city == k);
					var at = station?.s ?? city.s;

					// Residential: a school with its sports field, in the suburbs
					var suburb = _land.cells.Where(c => c.city == k && c.use == Use.Suburb).OrderBy(_ => _rng.Next()).FirstOrDefault();
					if (suburb != null)
					{
						var school = PlaceNear(Kind.School, suburb.s, suburb.a, 44, 30, FacingCanal(suburb.a), suburb.name + " School",
							p => CellAt(p.x, p.y).use == Use.Suburb, 110, 8);
						if (school != null)
						{
							PlaceNear(Kind.SportsField, school.s + 45, school.a, 56, 34, 0, suburb.name + " Field",
								p => CellAt(p.x, p.y).use is Use.Suburb or Use.Parkland, 90, 6);
						}
					}

					// Farms: a greenhouse complex and research station on one of the town's farms
					var farm = _land.cells.Where(c => c.city == k && c.use == Use.Farmland).OrderBy(_ => _rng.Next()).FirstOrDefault();
					if (farm != null)
					{
						PlaceNear(Kind.GreenhouseComplex, farm.s, farm.a, 50, 38, FacingCanal(farm.a),
							farm.name.Replace(" Farms", "").Replace(" Fields", "").Replace(" Acres", "").Replace(" Orchards", "") + " Research Station",
							p => CellAt(p.x, p.y).use == Use.Farmland, 110, 8);
					}
				}

				// Parks: a sculpture in each, a sports field in some
				foreach (var park in _land.cells.Where(c => c.use == Use.Parkland))
				{
					PlaceNear(Kind.Sculpture, park.s, park.a, 10, 10, (float)_rng.NextDouble() * 360, null, p => _cells.Nearest(p.x, p.y) == park.id, 70, 12, true);
					if (_rng.NextDouble() < 0.4)
					{
						PlaceNear(Kind.SportsField, park.s + 30, park.a, 56, 34, 0, park.name + " Field", p => _cells.Nearest(p.x, p.y) == park.id, 90, 6);
					}
				}

				// Forests: a lookout tower in some of the deep woods, on their highest ground
				var deep = _land.cells.Where(c => c.use == Use.Forest && !c.weekendWoods).ToList();
				for (var i = 0; i < deep.Count; i += 3)
				{
					var cell = deep[i];
					var best = new Vector2(cell.s, cell.a);
					var bestH = float.MinValue;
					for (var t = 0; t < 40; t++)
					{
						var p = new Vector2(RingSpace.Wrap(cell.s + Range(-90, 90)), Mathf.Clamp(cell.a + Range(-60, 60), -185, 185));
						if (_cells.Nearest(p.x, p.y) != cell.id || Mathf.Abs(p.y) < 60) continue;
						var h = _height.Sample(p.x, p.y);
						if (h > bestH && _slope.Sample(p.x, p.y) < 18)
						{
							bestH = h;
							best = p;
						}
					}

					PlaceNear(Kind.Lookout, best.x, best.y, 8, 8, 0, cell.name + " Lookout", null, 30, 20);
				}

				// Mountains: an observatory on the first massif's summit, a lookout on the others
				for (var m = 0; m < _land.peaks.Count; m++)
				{
					var peak = _land.peaks[m];
					var kind = m == 0 ? Kind.Observatory : Kind.Lookout;
					PlaceNear(kind, peak.s, peak.a - Mathf.Sign(peak.a) * 12, m == 0 ? 16 : 8, m == 0 ? 16 : 8, 0,
						peak.name + (m == 0 ? " Observatory" : " Lookout"), null, 60, 75, m == 0, 0.5f);
				}
			}

			// ---- the machine beneath: now and then, the engineering that keeps the world alive shows through

			private void Machinery()
			{
				foreach (var cell in _land.cells)
				{
					var rng = new Random(_context.Seed("Parcels.Plots", "machine" + cell.id));
					bool In(Vector2 p) => _cells.Nearest(p.x, p.y) == cell.id;
					var roll = rng.NextDouble();
					switch (cell.use)
					{
						case Use.Parkland or Use.Farmland or Use.Rural when roll < _set.hatchChance:
							PlaceNear(Kind.Hatch, cell.s + Range(-40, 40), cell.a, 4, 4, 0, null, In, 60, 10, true, 1);
							break;
						case Use.Forest when !cell.weekendWoods && roll < _set.processorChance:
							PlaceNear(Kind.Processor, cell.s, cell.a, 16, 16, 0, cell.name + " Air Plant", In, 80, 12, true);
							break;
						case Use.Forest or Use.Rural when roll < _set.processorChance + _set.ventChance:
						{
							var side = Mathf.Sign(cell.a);
							PlaceNear(Kind.Vent, cell.s, side * 186, 26, 8, FacingCanal(side), null, p => In(p) && Mathf.Abs(p.y) > 180, 80, 14);
							break;
						}
						case Use.Forest or Use.Mountain when roll > 1 - _set.pylonChance:
						{
							var side = Mathf.Sign(cell.a);
							PlaceNear(Kind.Pylon, cell.s, side * 184, 10, 12, FacingCanal(side), null, p => In(p) && Mathf.Abs(p.y) > 178, 80, 25);
							break;
						}
					}

					if (cell.use is Use.Rural or Use.Forest or Use.Mountain or Use.Lake && rng.NextDouble() < _set.monitorChance)
					{
						PlaceNear(Kind.Monitor, cell.s + Range(-50, 50), cell.a, 5, 5, 0, null, In, 70, 16, false, 1);
					}
				}
			}

			// ---- spaceports

			private void Spaceports()
			{
				foreach (var port in _land.spaceports)
				{
					var side = Mathf.Sign(port.a);
					var hangarDone = false;
					var candidates = new List<(Vector2 dir, float gap)>();
					foreach (var gap in new[] { 8f, 16f, 26f })
					{
						for (var angle = 0; angle < 360; angle += 30)
						{
							candidates.Add((new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad) * side), gap));
						}
					}

					foreach (var (dir, gap) in candidates)
					{
						var centre = new Vector2(port.s, port.a) + dir * (port.radius + gap + 12);
						var yaw = Mathf.Atan2(-dir.y, -dir.x) * Mathf.Rad2Deg - 90;   // its front (doors) facing the pad
						var hangar = Plot(Kind.Hangar, centre.x, centre.y, 34, 24, yaw);
						if (TryPlace(hangar, 1, 4, port.name + " Hangar", 0.9f, 2, 8, false) == null) continue;
						hangarDone = true;
						var sideways = new Vector2(-dir.y, dir.x);
						var next = centre + sideways * (17 + 6 + 10);
						var kind = port.inCity ? Kind.Terminal : Kind.Depot;
						var size = port.inCity ? new Vector2(30, 20) : new Vector2(20, 16);
						if (TryPlace(Plot(kind, next.x, next.y, size.x, size.y, yaw), 1, 4, port.name + (port.inCity ? " Terminal" : ""), 0.9f, 2, 8, false) == null)
						{
							next = centre - sideways * (17 + 6 + 10);
							TryPlace(Plot(kind, next.x, next.y, size.x, size.y, yaw), 1, 4, port.name + (port.inCity ? " Terminal" : ""), 0.9f, 2, 8);
						}

						break;
					}

					if (!hangarDone)
					{
						Debug.LogWarning($"Fair Weather parcels: no room for {port.name}'s hangar");
						_out.failed.Add(new Vector3(port.s, port.a, (int)Kind.Hangar));
					}
				}
			}
		}
	}
}
