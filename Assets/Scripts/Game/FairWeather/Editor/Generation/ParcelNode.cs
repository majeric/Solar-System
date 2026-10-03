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
	public partial class ParcelNode : GenNode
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

		/// The layers' shared state and plot placing; the layers themselves are in ParcelBuilder.*.cs
		private partial class Builder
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

			/// The layers, in the order they run. Every plot is placed only where no earlier one stands, so each layer takes
			/// the room the ones before it leave, and names the layers it must come after; Build checks the order. The order
			/// is fixed rather than sorted from the needs: the layers share one random stream, so reordering them would
			/// change the whole town.
			private (string id, string[] needs, Action run)[] Layers => new (string, string[], Action)[]
			{
				("Spaceports", new string[0], Spaceports),                                     // hangars and terminals by the pads (ParcelBuilder.Places.cs)
				("CityLandmarks", new[] { "Spaceports" }, CityLandmarks),                      // civic halls and needles, before the blocks (ParcelBuilder.Cities.cs)
				("Cities", new[] { "CityLandmarks" }, Cities),                                 // the blocks packed round them
				("Suburbs", new[] { "Cities" }, Suburbs),                                      // villas, terraces and crescents along the avenues and closes (ParcelBuilder.Suburbs.cs)
				("Country", new[] { "Suburbs" }, Country),                                     // farmyards and homesteads (ParcelBuilder.Country.cs)
				("Recreation", new[] { "Country" }, Recreation),                               // boathouses, summit huts, pavilions, playgrounds
				("Landmarks", new[] { "Recreation" }, Landmarks),                              // one or so per district (ParcelBuilder.Places.cs)
				("Machinery", new[] { "Landmarks" }, Machinery),                               // hatches, vents and the like, in what room is left
			};

			public Parcels Build()
			{
				var done = new HashSet<string>();
				foreach (var (id, needs, run) in Layers)
				{
					var missing = needs.Where(n => !done.Contains(n)).ToList();
					if (missing.Count > 0) throw new InvalidOperationException($"Parcel layer {id} needs {string.Join(", ", missing)}, which haven't run before it");
					run();
					done.Add(id);
				}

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

			private static bool Within(float s, float s0, float s1) => Mathf.Repeat(s - s0, RingSpace.Circumference) <= s1 - s0;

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
		}
	}
}
