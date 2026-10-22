using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Kind = FairWeather.Parcels.Kind;
using Random = System.Random;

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
			if (_cached != null)
			{
				return _cached;
			}
			return _cached = File.Exists(JsonPath) ? Parcels.FromJson(File.ReadAllText(JsonPath)) : null;
		}

		public override void Run(GenContext context, GenScope scope)
		{
			LandUse land = LandUseNode.Load() ?? throw new InvalidOperationException("Run Macro.LandUse first");
			Networks networks = NetworkNode.Load() ?? throw new InvalidOperationException("Run Networks.Routes first");
			Parcels parcels = new Builder(context, land, networks).Build();
			File.WriteAllText(JsonPath, parcels.ToJson());
			AssetDatabase.ImportAsset(JsonPath, ImportAssetOptions.ForceUpdate);
			_cached = parcels;
			Rasterise(context, parcels);
			NetworkNode.WriteMap(Space, land, networks, MapPath, dot =>
			{
				foreach (Parcels.Parcel p in parcels.parcels)
				{
					Color colour = p.kind switch
					{
						<= Kind.CityGarden => new Color(0.55f, 0.1f, 0.6f),
						<= Kind.Crescent => new Color(0.75f, 0.25f, 0.2f),
						<= Kind.Farmyard => new Color(0.5f, 0.3f, 0.1f),
						<= Kind.PicnicShelter => new Color(0.1f, 0.5f, 0.5f),
						_ => new Color(0.3f, 0.3f, 0.35f),
					};
					for (float x = -p.halfLength; x <= p.halfLength; x += 1.5f)
					{
						for (float y = -p.halfDepth; y <= p.halfDepth; y += 1.5f)
						{
							if (p.round && x * x + y * y > p.halfLength * p.halfLength)
							{
								continue;
							}
							Vector2 q = p.Point(Space, x, y);
							dot(q.x, q.y, 1, colour);
						}
					}
				}
			});
			IEnumerable<string> counts = parcels.parcels.GroupBy(p => p.kind).OrderBy(g => g.Key).Select(g => $"{g.Count()} {g.Key}");
			context.Log.Add($"{parcels.parcels.Count} plots ({string.Join(", ", counts)})");
		}

		private void Rasterise(GenContext context, Parcels parcels)
		{
			RingGrid grid = context.Store.Grid(PlotGrid);
			for (int c = 0; c < Space.Chunks; c++)
			{
				Array.Clear(grid.Chunk(c), 0, grid.Chunk(c).Length);
			}
			foreach (Parcels.Parcel p in parcels.parcels)
			{
				float reach = Mathf.Sqrt(p.halfLength * p.halfLength + p.halfDepth * p.halfDepth);
				int gi0 = Mathf.FloorToInt((p.s - reach) / grid.CellAlong);
				int gi1 = Mathf.CeilToInt((p.s + reach) / grid.CellAlong);
				int j0 = Mathf.Max(0, Mathf.FloorToInt((p.a - reach + Space.HalfWidth) / grid.CellAcross));
				int j1 = Mathf.Min(RingGrid.VertsAcross - 1, Mathf.CeilToInt((p.a + reach + Space.HalfWidth) / grid.CellAcross));
				int total = Space.Chunks * RingGrid.CellsAlong;
				for (int gi = gi0; gi <= gi1; gi++)
				{
					int g = ((gi % total) + total) % total;
					int chunk = g / RingGrid.CellsAlong;
					int i = g % RingGrid.CellsAlong;
					float s = grid.S(chunk, i);
					for (int j = j0; j <= j1; j++)
					{
						if (!p.Contains(Space, s, grid.A(j)))
						{
							continue;
						}
						grid.Set(chunk, i, j, (int)p.kind + 1);
						if (i == 0)
						{
							grid.Set((chunk + Space.Chunks - 1) % Space.Chunks, RingGrid.CellsAlong, j, (int)p.kind + 1);
						}
					}
				}
			}

			context.Store.SaveGrid(PlotGrid);
		}

		/// The layers' shared state and plot placing; the layers themselves are in ParcelBuilder.*.cs
		private partial class Builder
		{
			/// The chart this builds in, from the run's context
			private readonly GroundSpace Space;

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
				Space = context.Space;
				_context = context;
				_land = land;
				_net = networks;
				_cells = new CellLookup(Space, land);
				_height = context.Store.Grid("height");
				_water = context.Store.Grid("water");
				_slope = context.Store.Grid("slope");
				_set = context.Settings.parcels;
				_ways = context.Settings.networks;
				_rng = new Random(context.Seed("Parcels.Plots", "layout"));

				int buckets = Mathf.CeilToInt(Space.Length / Bucket);
				_segments = new List<(Vector2, Vector2, float, Networks.Kind)>[buckets];
				_placed = new List<Parcels.Parcel>[buckets];
				for (int b = 0; b < buckets; b++)
				{
					_segments[b] = new List<(Vector2, Vector2, float, Networks.Kind)>();
					_placed[b] = new List<Parcels.Parcel>();
				}

				foreach (Networks.Route route in networks.routes)
				{
					if (route.kind is Networks.Kind.Monorail or Networks.Kind.StationDeck or Networks.Kind.Footbridge)
					{
						continue;
					}
					int count = route.loop ? route.points.Count + 1 : route.points.Count;
					for (int k = 1; k < count; k++)
					{
						Vector3 p0 = route.points[k - 1];
						Vector3 p1 = route.points[k % route.points.Count];
						// Ramps high above the ground don't block (a lawn can pass under); skywalks always keep clear
						if (route.elevated && route.kind != Networks.Kind.Skywalk && Mathf.Min(p0.z, p1.z) > 7)
						{
							continue;
						}
						(Vector2, Vector2, float, Networks.Kind kind) seg = (new Vector2(p0.x, p0.y), new Vector2(p0.x + Space.Delta(p0.x, p1.x), p1.y), route.width / 2, route.kind);
						int b0 = Mathf.FloorToInt(Mathf.Min(seg.Item1.x, seg.Item2.x) / Bucket);
						int b1 = Mathf.FloorToInt(Mathf.Max(seg.Item1.x, seg.Item2.x) / Bucket);
						for (int b = b0; b <= b1; b++)
						{
							_segments[(b % buckets + buckets) % buckets].Add(seg);
						}
					}
				}
			}

			private int BucketOf(float s) => Mathf.Clamp((int)(Space.Wrap(s) / Bucket), 0, _segments.Length - 1);

			private float Range(Vector2 r) => r.x + (float)_rng.NextDouble() * (r.y - r.x);

			private float Range(float a, float b) => a + (float)_rng.NextDouble() * (b - a);

			private bool Chance(float p) => _rng.NextDouble() < p;

			private LandUse.Cell CellAt(float s, float a) => _land.cells[_cells.Nearest(s, a)];

			private bool Wet(float s, float a) => _water.Sample(s, a) > 0.02f || _height.Sample(s, a) < Space.WaterLevel + 0.5f;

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
				HashSet<string> done = new HashSet<string>();
				foreach ((string id, string[] needs, Action run) in Layers)
				{
					List<string> missing = needs.Where(n => !done.Contains(n)).ToList();
					if (missing.Count > 0)
					{
						throw new InvalidOperationException($"Parcel layer {id} needs {string.Join(", ", missing)}, which haven't run before it");
					}
					run();
					done.Add(id);
				}

				return _out;
			}

			// ---- placing and testing plots

			private Parcels.Parcel Plot(Kind kind, float s, float a, float length, float depth, float yaw, bool round = false) => new()
			{
				kind = kind,
				s = Space.Wrap(s),
				a = a,
				halfLength = length / 2,
				halfDepth = round ? length / 2 : depth / 2,
				yaw = yaw,
				round = round,
			};

			/// The plot's sample points: its centre, corners and a grid over it
			private IEnumerable<Vector2> Samples(Parcels.Parcel p)
			{
				int nx = Mathf.Max(1, Mathf.CeilToInt(p.halfLength / 3));
				int ny = Mathf.Max(1, Mathf.CeilToInt(p.halfDepth / 3));
				for (int i = -nx; i <= nx; i++)
				{
					for (int j = -ny; j <= ny; j++)
					{
						float x = p.halfLength * i / nx;
						float y = p.halfDepth * j / ny;
						if (p.round && x * x + y * y > p.halfLength * p.halfLength * 1.02f)
						{
							continue;
						}
						yield return p.Point(Space, x, y);
					}
				}
			}

			/// Whether the plot is free: on dry, not too steep ground inside the floor, clear of every way (by margin)
			/// and of the plots already placed (by gap)
			private bool Free(Parcels.Parcel p, float margin, float gap, float maxSlope = 14, bool allowWays = false)
			{
				foreach (Vector2 q in Samples(p))
				{
					if (Mathf.Abs(q.y) < Space.PathOuter + 2 || Mathf.Abs(q.y) > Space.HalfWidth - 2)
					{
						return false;
					}
					if (Wet(q.x, q.y) || _slope.Sample(q.x, q.y) > maxSlope)
					{
						return false;
					}
				}

				foreach (LandUse.Place port in _land.spaceports)
				{
					if (port.height > 6)
					{
						continue; // on a station's roof
					}
					if (Space.Distance(port.s, port.a, p.s, p.a) < port.radius + Mathf.Max(p.halfLength, p.halfDepth) * (p.round ? 1 : 0.7f))
					{
						return false;
					}
				}

				float reach = Mathf.Max(p.halfLength, p.halfDepth) * 1.5f + 30;
				int b0 = BucketOf(p.s - reach);
				int n = Mathf.CeilToInt(2 * reach / Bucket) + 1;
				for (int k = 0; k <= n; k++)
				{
					int b = (b0 + k) % _segments.Length;
					if (!allowWays)
					{
						foreach ((Vector2 p0, Vector2 p1, float half, Networks.Kind _) in _segments[b])
						{
							if (SegmentTouches(p, p0, p1, half + margin))
							{
								return false;
							}
						}
					}

					foreach (Parcels.Parcel other in _placed[b])
					{
						if (Overlaps(p, other, gap))
						{
							return false;
						}
					}
				}

				return true;
			}

			private bool SegmentTouches(Parcels.Parcel p, Vector2 p0, Vector2 p1, float margin)
			{
				float ds = p1.x - p0.x;
				float da = p1.y - p0.y;
				float length = Mathf.Sqrt(ds * ds + da * da);
				int steps = Mathf.Max(1, Mathf.CeilToInt(length / 1.5f));
				for (int k = 0; k <= steps; k++)
				{
					float t = (float)k / steps;
					if (p.Contains(Space, p0.x + ds * t, p0.y + da * t, margin))
					{
						return true;
					}
				}

				return false;
			}

			private bool Overlaps(Parcels.Parcel p, Parcels.Parcel q, float gap)
			{
				if (Space.Distance(p.s, p.a, q.s, q.a) > (Mathf.Max(p.halfLength, p.halfDepth) + Mathf.Max(q.halfLength, q.halfDepth)) * 1.42f + gap)
				{
					return false;
				}
				return Samples(p).Any(x => q.Contains(Space, x.x, x.y, gap)) || Samples(q).Any(x => p.Contains(Space, x.x, x.y, gap));
			}

			private Parcels.Parcel Place(Parcels.Parcel p, string name = null)
			{
				p.id = _out.parcels.Count;
				p.cell = _cells.Nearest(p.s, p.a);
				p.name = name;
				_out.parcels.Add(p);
				float reach = Mathf.Max(p.halfLength, p.halfDepth) * 1.42f;
				for (int b = BucketOf(p.s - reach); ; b = (b + 1) % _placed.Length)
				{
					_placed[b].Add(p);
					if (b == BucketOf(p.s + reach))
					{
						break;
					}
				}

				return p;
			}

			/// Try a plot, then smaller versions of it; place the first that is free. record: count it as a plot that
			/// didn't fit if none is free (false when trying one spot of many, where the next spot may do: a search
			/// records its own failure once, if it ends with nothing placed)
			private Parcels.Parcel TryPlace(Parcels.Parcel p, float margin, float gap, string name = null, float shrink = 0.8f, int tries = 3, float maxSlope = 14,
				bool record = true)
			{
				for (int k = 0; k < tries; k++)
				{
					if (Free(p, margin, gap, maxSlope))
					{
						return Place(p, name);
					}
					p.halfLength *= shrink;
					p.halfDepth *= p.round ? shrink : Mathf.Sqrt(shrink);
					if (p.round)
					{
						p.halfDepth = p.halfLength;
					}
				}

				if (record)
				{
					_out.failed.Add(new Vector3(p.s, p.a, (int)p.kind));
				}
				return null;
			}

			/// Where the nearest skywalk passes beside a plot (within reach of its edge), for a bridge across to it
			private void LinkSkywalk(Parcels.Parcel p)
			{
				float best = float.MaxValue;
				float reach = Mathf.Max(p.halfLength, p.halfDepth) + 12;
				foreach ((Vector2 p0, Vector2 p1, float _, Networks.Kind kind) in _segments[BucketOf(p.s)])
				{
					if (kind != Networks.Kind.Skywalk)
					{
						continue;
					}
					float ds = p1.x - p0.x;
					float da = p1.y - p0.y;
					float len2 = Mathf.Max(1e-4f, ds * ds + da * da);
					Vector2 local = new Vector2(p.s - p0.x, p.a - p0.y);
					local.x = Space.Delta(p0.x, p.s);
					float t = Mathf.Clamp01((local.x * ds + local.y * da) / len2);
					Vector2 q = new Vector2(p0.x + ds * t, p0.y + da * t);
					float d = Space.Distance(q.x, q.y, p.s, p.a);
					if (d < best && d < reach)
					{
						best = d;
						p.skywalk = true;
						p.skywalkAt = new Vector2(Space.Wrap(q.x), q.y);
					}
				}
			}

			private bool Within(float s, float s0, float s1) => Mathf.Repeat(s - s0, Space.Length) <= s1 - s0;

			// ---- landmarks: one or so per district, so places can be told apart

			/// Search outwards from a point for a free spot for a plot (in rings), keeping to a predicate
			private Parcels.Parcel PlaceNear(Kind kind, float s, float a, float length, float depth, float yaw, string name,
				Func<Vector2, bool> ok = null, float reach = 90, float maxSlope = 14, bool round = false, float margin = 2)
			{
				for (float r = 0f; r <= reach; r += 8)
				{
					int steps = r == 0 ? 1 : Mathf.CeilToInt(2 * Mathf.PI * r / 10);
					float phase = (float)_rng.NextDouble() * Mathf.PI * 2;
					for (int k = 0; k < steps; k++)
					{
						float angle = phase + 2 * Mathf.PI * k / steps;
						Vector2 p = new Vector2(Space.Wrap(s + Mathf.Cos(angle) * r), a + Mathf.Sin(angle) * r);
						if (ok != null && !ok(p))
						{
							continue;
						}
						Parcels.Parcel plot = Plot(kind, p.x, p.y, length, depth, yaw, round);
						if (Free(plot, margin, 4, maxSlope))
						{
							return Place(plot, name);
						}
					}
				}

				_out.failed.Add(new Vector3(s, a, (int)kind));
				return null;
			}

			private static float FacingCanal(float a) => a > 0 ? 180 : 0;
		}
	}
}
