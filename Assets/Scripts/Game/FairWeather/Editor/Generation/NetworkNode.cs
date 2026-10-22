using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Kind = FairWeather.Networks.Kind;
using Random = System.Random;
using Use = FairWeather.LandUse.Use;

namespace FairWeather.Generation
{
	/// Level 3: every way through the ring. The monorail straight down the canal on arches, a station deck over the
	/// water in each city (a halt at each country spaceport) reached by bridges rising 1 in 12 along each bank, low
	/// footbridges (frequent in the cities, rare in the country); in the cities a main street down the middle of each
	/// bank with cross streets every block, garden walkways through the blocks and a skywalk loop overhead; suburban
	/// streets with closes and walks down to the canal; country lanes and farm tracks; trails through the woods
	/// (found over the slope field), round the lakes and parks and up the mountains; a road to every landing pad.
	/// Writes networks.json and two grids: paving (the kind of way on the ground, for the surface) and clear (the
	/// distance to the nearest way, for everything placed below).
	public partial class NetworkNode : GenNode
	{
		public override string Id => "Networks.Routes";
		public override int Level => 3;
		public override string Description => "Monorail, stations, bridges, skywalks, streets, walkways, lanes, tracks, trails";
		public override string[] Inputs => new[] { "Macro.LandUse", "Terrain.Height", "Terrain.Fields" };

		public const string JsonPath = GenStore.Root + "/networks.json";
		public const string PavingGrid = "paving";
		public const string ClearGrid = "clear";
		public const float ClearCap = 12;

		public override string Fingerprint(GenContext context) => context.Plan.seed + JsonUtility.ToJson(context.Settings.networks);

		private static Networks _cached;

		public static Networks Load()
		{
			if (_cached != null)
			{
				return _cached;
			}
			return _cached = File.Exists(JsonPath) ? Networks.FromJson(File.ReadAllText(JsonPath)) : null;
		}

		public override void Run(GenContext context, GenScope scope)
		{
			LandUse land = LandUseNode.Load() ?? throw new InvalidOperationException("Run Macro.LandUse first");
			Builder builder = new Builder(context, land);
			Networks networks = builder.Build();
			File.WriteAllText(JsonPath, networks.ToJson());
			AssetDatabase.ImportAsset(JsonPath, ImportAssetOptions.ForceUpdate);
			_cached = networks;

			Rasterise(context, networks);
			WriteMap(Space, land, networks);
			StructuresSetup.Ensure();
			IEnumerable<string> lengths = networks.routes.GroupBy(r => r.kind).OrderBy(g => g.Key)
				.Select(g => $"{g.Key} {g.Sum(r => Length(Space, r)) / 1000:F1} km");
			context.Log.Add($"{networks.routes.Count} routes ({string.Join(", ", lengths)})");
		}

		/// A way's length along the ground, measured in the chart it was laid out in
		public static float Length(GroundSpace space, Networks.Route route)
		{
			float total = 0;
			for (int k = 1; k < route.points.Count; k++)
			{
				Vector3 p0 = route.points[k - 1];
				Vector3 p1 = route.points[k];
				total += new Vector2(space.Delta(p0.x, p1.x), p1.y - p0.y).magnitude;
			}

			return total;
		}

		public const string MapPath = GenStore.Root + "/networks.png";

		/// The land-use map with every way drawn over it, for checking by eye
		public static void WriteMap(GroundSpace space, LandUse land, Networks networks, string path = MapPath, Action<Action<float, float, float, Color>> extra = null)
		{
			Color Colour(Kind kind) => kind switch
			{
				Kind.Monorail => new Color(0.9f, 0.1f, 0.1f),
				Kind.StationDeck or Kind.StationBridge => new Color(1f, 0.4f, 0.1f),
				Kind.Footbridge => new Color(1f, 0.6f, 0.2f),
				Kind.Skywalk => new Color(0.1f, 0.9f, 0.9f),
				Kind.Walkway => new Color(0.95f, 0.5f, 0.8f),
				Kind.MainStreet or Kind.Street or Kind.Close => new Color(0.2f, 0.2f, 0.2f),
				Kind.Lane or Kind.PadRoad => new Color(0.45f, 0.35f, 0.25f),
				Kind.Track => new Color(0.6f, 0.45f, 0.3f),
				_ => new Color(0.95f, 0.9f, 0.6f),
			};

			LandUseNode.WriteMap(space, land, new CellLookup(space, land), path, dot =>
			{
				foreach (Networks.Route route in networks.routes.OrderBy(r => r.kind == Kind.Monorail ? 0 : 1))
				{
					Color colour = Colour(route.kind);
					float radius = Mathf.Max(1.2f, route.width / 2);
					int count = route.loop ? route.points.Count + 1 : route.points.Count;
					for (int k = 1; k < count; k++)
					{
						Vector3 p0 = route.points[k - 1];
						Vector3 p1 = route.points[k % route.points.Count];
						float ds = space.Delta(p0.x, p1.x);
						float length = new Vector2(ds, p1.y - p0.y).magnitude;
						for (float d = 0f; d <= length; d += 1.5f)
						{
							float t = length > 0 ? d / length : 0;
							dot(p0.x + ds * t, Mathf.Lerp(p0.y, p1.y, t), radius, colour);
						}
					}
				}

				extra?.Invoke(dot);
			}, 2);
		}

		// ---------------------------------------------------------------------------------------------------------
		// Paving and clearance

		/// How far beyond a raised way's edges the ground is kept clear, for trees' canopies
		private const float RaisedCanopyMargin = 3;

		private void Rasterise(GenContext context, Networks networks)
		{
			RingGrid paving = context.Store.Grid(PavingGrid);
			RingGrid clear = context.Store.Grid(ClearGrid);
			for (int c = 0; c < Space.Chunks; c++)
			{
				Array.Clear(paving.Chunk(c), 0, paving.Chunk(c).Length);
				float[] data = clear.Chunk(c);
				for (int k = 0; k < data.Length; k++)
				{
					data[k] = ClearCap;
				}
			}

			int total = Space.Chunks * RingGrid.CellsAlong;
			foreach (Networks.Route route in networks.routes)
			{
				if (route.kind is Kind.Monorail or Kind.StationDeck)
				{
					continue;
				}
				bool paved = !route.elevated && Networks.Paved(route.kind);
				// A raised way clears the ground under it and a canopy's reach either side, so no tree grows up through
				// its deck (it used to clear only where it came down below 6 m, and trees stand taller than that)
				float half = route.width / 2 + (route.elevated ? RaisedCanopyMargin : 0);
				int count = route.loop ? route.points.Count + 1 : route.points.Count;
				for (int k = 1; k < count; k++)
				{
					Vector3 p0 = route.points[k - 1];
					Vector3 p1 = route.points[k % route.points.Count];
					float s0 = p0.x;
					float s1 = s0 + Space.Delta(p0.x, p1.x);
					float margin = half + ClearCap;
					int gi0 = Mathf.FloorToInt((Mathf.Min(s0, s1) - margin) / paving.CellAlong);
					int gi1 = Mathf.CeilToInt((Mathf.Max(s0, s1) + margin) / paving.CellAlong);
					int j0 = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(p0.y, p1.y) - margin + Space.HalfWidth) / paving.CellAcross));
					int j1 = Mathf.Min(RingGrid.VertsAcross - 1, Mathf.CeilToInt((Mathf.Max(p0.y, p1.y) + margin + Space.HalfWidth) / paving.CellAcross));
					float ds = s1 - s0;
					float da = p1.y - p0.y;
					float len2 = Mathf.Max(1e-4f, ds * ds + da * da);
					for (int gi = gi0; gi <= gi1; gi++)
					{
						float s = gi * paving.CellAlong;
						int g = ((gi % total) + total) % total;
						int chunk = g / RingGrid.CellsAlong;
						int i = g % RingGrid.CellsAlong;
						for (int j = j0; j <= j1; j++)
						{
							float a = paving.A(j);
							float t = Mathf.Clamp01(((s - s0) * ds + (a - p0.y) * da) / len2);
							float es = s - (s0 + ds * t);
							float ea = a - (p0.y + da * t);
							float d = Mathf.Sqrt(es * es + ea * ea) - half;
							if (d >= ClearCap)
							{
								continue;
							}
							Write(chunk, i, j, Mathf.Max(0, d), paved && d <= 0 ? (int)route.kind + 1 : 0);
						}
					}
				}
			}

			void Write(int chunk, int i, int j, float d, int kind)
			{
				if (d < clear.Get(chunk, i, j))
				{
					clear.Set(chunk, i, j, d);
				}
				if (kind > 0 && (paving.Get(chunk, i, j) == 0 || kind < paving.Get(chunk, i, j)))
				{
					paving.Set(chunk, i, j, kind);
				}
				if (i != 0)
				{
					return;
				}
				int before = (chunk + Space.Chunks - 1) % Space.Chunks;
				if (d < clear.Get(before, RingGrid.CellsAlong, j))
				{
					clear.Set(before, RingGrid.CellsAlong, j, d);
				}
				if (kind > 0 && (paving.Get(before, RingGrid.CellsAlong, j) == 0 || kind < paving.Get(before, RingGrid.CellsAlong, j)))
				{
					paving.Set(before, RingGrid.CellsAlong, j, kind);
				}
			}

			context.Store.SaveGrid(PavingGrid);
			context.Store.SaveGrid(ClearGrid);
		}

		// ---------------------------------------------------------------------------------------------------------
		// Building the routes

		/// The layers' shared state and helpers; the layers themselves are in NetworkBuilder.*.cs
		private partial class Builder
		{
			/// The chart this builds in, from the run's context
			public readonly GroundSpace Space;

			private readonly GenContext _context;

			private readonly LandUse _land;

			private readonly CellLookup _cells;

			private readonly RingGrid _height, _water;

			private readonly GenerationSettings.NetworkSettings _set;

			private readonly Random _rng;

			private readonly Networks _net = new();

			private readonly PathFinder _finder;

			// Where each bank's station ramps start low (no cross street there), and each bank's city blocks
			private readonly List<(int side, float s0, float s1)> _rampFeet = new();

			private readonly List<(int side, float s0, float s1)> _blocks = new();

			private readonly List<(int side, float s0, float s1)> _trailRuns = new();

			public Builder(GenContext context, LandUse land)
			{
				Space = context.Space;
				_context = context;
				_land = land;
				_cells = new CellLookup(Space, land);
				_height = context.Store.Grid("height");
				_water = context.Store.Grid("water");
				_set = context.Settings.networks;
				_rng = new Random(context.Seed("Networks.Routes", "layout"));
				_finder = new PathFinder(this);
			}

			public float Ground(float s, float a) => _height.Sample(s, a);

			public bool Wet(float s, float a) => _water.Sample(s, a) > 0.02f || Ground(s, a) < Space.WaterLevel + 0.4f;

			private LandUse.Cell CellAt(float s, float a) => _land.cells[_cells.Nearest(s, a)];

			private Use UseAt(float s, float a) => CellAt(s, a).use;

			/// The layers, in the order they run: each lays one kind of way and names the layers whose ways (or notes) it
			/// needs, so the hierarchy is written down and checked, and a layer can be understood (or reworked) on its own.
			/// The order is fixed rather than sorted from the needs: the layers share one random stream, so changing the
			/// order would change the whole layout. Build checks every layer's needs have run before it.
			private (string id, string[] needs, Action run)[] Layers => new (string, string[], Action)[]
			{
				// Transit (NetworkBuilder.Transit.cs)
				("Monorail", new string[0], Monorail),
				("Stations", new[] { "Monorail" }, Stations),                      // notes where the station ramps start low
				("Pads", new[] { "Stations" }, Pads),                              // on the stations' roofs, stairs down to the platform
				("Footbridges", new[] { "Monorail" }, Footbridges),                // between the monorail's arches
				// Streets (NetworkBuilder.Streets.cs)
				("BankLines", new[] { "Stations" }, BankLines),                    // notes the city blocks and the wild stretches
				("CrossStreets", new[] { "Stations", "BankLines" }, CrossStreets), // round the station ramps' feet, across the blocks
				("Closes", new[] { "BankLines", "CrossStreets" }, Closes),         // off the avenues, walks down to the canal
				("FarmTracks", new string[0], FarmTracks),
				// Paths (NetworkBuilder.Paths.cs)
				("Trails", new[] { "BankLines", "CrossStreets", "Closes", "FarmTracks" }, Trails),   // the wild stretches; up the mountains from the nearest way
				("Loops", new string[0], Loops),
				// Overhead (NetworkBuilder.Skywalks.cs)
				("Skywalks", new[] { "Stations", "BankLines" }, Skywalks),         // round the city blocks, down to the station bridges
				// Last: every stair, ramp and footbridge foot joined to the ways on the ground
				("JoinFeet", new[] { "Stations", "Pads", "Footbridges", "BankLines", "CrossStreets", "Closes", "FarmTracks", "Trails", "Loops", "Skywalks" }, JoinFeet),
			};

			public Networks Build()
			{
				HashSet<string> done = new HashSet<string>();
				foreach ((string id, string[] needs, Action run) in Layers)
				{
					List<string> missing = needs.Where(n => !done.Contains(n)).ToList();
					if (missing.Count > 0)
					{
						throw new InvalidOperationException($"Network layer {id} needs {string.Join(", ", missing)}, which haven't run before it");
					}
					run();
					done.Add(id);
				}

				return _net;
			}

			private float Range(Vector2 r) => r.x + (float)_rng.NextDouble() * (r.y - r.x);

			/// The landing pads stand on the stations' roofs now, so nothing on the ground has to bend round them
			private Vector2 ClearOfPads(Vector2 p, float width, Kind kind)
			{
				if (kind == Kind.PadRoad || _land.spaceports.All(port => port.height > 6))
				{
					return p;
				}
				for (int k = 0; k < _land.spaceports.Count; k++)
				{
					LandUse.Place port = _land.spaceports[k];
					float keep = (k == 0 ? _context.Settings.terrain.padClearing * 0.75f : port.radius + 12) + width / 2;
					Vector2 d = new Vector2(Space.Delta(port.s, p.x), p.y - port.a);
					if (d.magnitude >= keep)
					{
						continue;
					}
					if (d.sqrMagnitude < 1e-4f)
					{
						d = new Vector2(0, -Mathf.Sign(port.a));
					}
					Vector2 pushed = d.normalized * keep;
					float a = Mathf.Clamp(port.a + pushed.y, -Space.HalfWidth + 4, Space.HalfWidth - 4);
					p = new Vector2(Space.Wrap(port.s + pushed.x), a);
				}

				return p;
			}

			private Networks.Route Add(Kind kind, string name, float width, IEnumerable<Vector2> points, int cell = -1, bool loop = false)
			{
				Networks.Route route = new Networks.Route { kind = kind, name = name, width = width, cell = cell, loop = loop };
				foreach (Vector2 raw in points)
				{
					Vector2 p = ClearOfPads(raw, width, kind);
					route.points.Add(new Vector3(p.x, p.y, Ground(p.x, p.y)));
				}
				if (route.points.Count < 2)
				{
					return null;
				}
				_net.routes.Add(route);
				return route;
			}

			private Networks.Route AddElevated(Kind kind, string name, float width, IEnumerable<Vector3> points, bool loop = false)
			{
				Networks.Route route = new Networks.Route { kind = kind, name = name, width = width, elevated = true, loop = loop, points = points.ToList() };
				if (kind == Kind.Skywalk)
				{
					for (int k = 0; k < route.points.Count; k++)
					{
						Vector3 p = route.points[k];
						Vector2 q = ClearOfPads(new Vector2(p.x, p.y), width, kind);
						route.points[k] = new Vector3(q.x, q.y, p.z);
					}
				}
				_net.routes.Add(route);
				return route;
			}

			private float DeckLength(LandUse.Place station) => station.inCity ? _set.deckLength : _set.haltDeckLength;

			private bool Within(float s, float s0, float s1) => Space.Delta(s0, s) >= 0 && Space.Delta(s, s1) >= 0;

			/// A quadratic curve through three points, stopping where it would get its feet wet
			private void Curve(Kind kind, string name, float width, Vector2 p0, Vector2 p1, Vector2 p2, int cell = -1)
			{
				List<Vector2> points = new List<Vector2>();
				int steps = Mathf.Max(4, Mathf.CeilToInt(((p1 - p0).magnitude + (p2 - p1).magnitude) / 5));
				for (int k = 0; k <= steps; k++)
				{
					float t = (float)k / steps;
					Vector2 p = (1 - t) * (1 - t) * p0 + 2 * (1 - t) * t * p1 + t * t * p2;
					if (Wet(p.x, p.y))
					{
						break;
					}
					points.Add(p);
				}

				if (points.Count >= 3)
				{
					Add(kind, name, width, points, cell);
				}
			}

			private Networks.Route CurveRoute(Kind kind, string name, float width, Vector2 p0, Vector2 p1, Vector2 p2)
			{
				int before = _net.routes.Count;
				Curve(kind, name, width, p0, p1, p2);
				return _net.routes.Count > before ? _net.routes[^1] : null;
			}

			/// A closed loop, broken into open paths wherever it would cross water, the promenade or the wall
			private void AddLoop(Kind kind, string name, float width, List<Vector2> points, int cell)
			{
				bool Good(Vector2 p) => !Wet(p.x, p.y) && Mathf.Abs(p.y) > Space.PathOuter + 2 && Mathf.Abs(p.y) < Space.HalfWidth - 6;
				int bad = points.FindIndex(p => !Good(p));
				if (bad < 0)
				{
					Add(kind, name, width, points, cell, true);
					return;
				}

				List<Vector2> run = new List<Vector2>();
				for (int m = 1; m <= points.Count; m++)
				{
					Vector2 p = points[(bad + m) % points.Count];
					if (Good(p))
					{
						run.Add(p);
						continue;
					}

					if (run.Count >= 4)
					{
						Add(kind, name, width, run.ToList(), cell);
					}
					run.Clear();
				}

				if (run.Count >= 4)
				{
					Add(kind, name, width, run, cell);
				}
			}

			private static List<Vector2> Chaikin(List<Vector2> points, int iterations, bool closed)
			{
				for (int it = 0; it < iterations; it++)
				{
					List<Vector2> next = new List<Vector2>();
					int count = closed ? points.Count : points.Count - 1;
					if (!closed)
					{
						next.Add(points[0]);
					}
					for (int k = 0; k < count; k++)
					{
						Vector2 p0 = points[k];
						Vector2 p1 = points[(k + 1) % points.Count];
						next.Add(Vector2.Lerp(p0, p1, 0.25f));
						next.Add(Vector2.Lerp(p0, p1, 0.75f));
					}

					if (!closed)
					{
						next.Add(points[^1]);
					}
					points = next;
				}

				return points;
			}

			public static List<Vector2> Smooth(List<Vector2> points) => Chaikin(points, 2, false);
		}

		/// Close names from the suburb's own
		private static class Names
		{
			private static readonly string[] Ends = { "Close", "Court", "Mews", "Row", "Gardens", "Place", "Walk", "Yard" };
			private static readonly string[] Trees = { "Rowan", "Elder", "Hazel", "Linden", "Cherry", "Birch", "Laurel", "Myrtle", "Juniper", "Quince", "Medlar", "Holly" };

			public static string Close(Random rng, string suburb) =>
				rng.Next(3) == 0 ? $"{suburb.Split(' ').Last(w => w != "Upper" && w != "Lower")} {Ends[rng.Next(Ends.Length)]}" : $"{Trees[rng.Next(Trees.Length)]} {Ends[rng.Next(Ends.Length)]}";
		}

		// ---------------------------------------------------------------------------------------------------------
		// A* over the slope field

		private class PathFinder
		{
			private const float Step = 4;
			private readonly Builder _builder;

			/// The chart the ways are found in, the builder's
			private GroundSpace Space => _builder.Space;

			public PathFinder(Builder builder) => _builder = builder;

			/// The easiest way from one point to another: distance, plus a penalty for grades over maxGrade, plus some
			/// wandering (noise) so trails don't run dead straight. Null if there's no way.
			public List<Vector2> Find(Vector2 from, Vector2 to, float maxGrade, float wander, int seed, float margin = 80, bool thin = true)
			{
				float toS = from.x + Space.Delta(from.x, to.x);
				float sMin = Mathf.Min(from.x, toS) - margin;
				int ns = Mathf.CeilToInt((Mathf.Max(from.x, toS) + margin - sMin) / Step) + 1;
				int na = Mathf.CeilToInt(2 * Space.HalfWidth / Step) + 1;
				float S(int i) => sMin + i * Step;
				float A(int j) => -Space.HalfWidth + j * Step;
				int count = ns * na;
				float[] height = new float[count];
				bool[] open = new bool[count];
				float noiseOffset = (seed & 0xFFFF) / 100f;
				for (int i = 0; i < ns; i++)
				{
					for (int j = 0; j < na; j++)
					{
						int k = i * na + j;
						float s = S(i);
						float a = A(j);
						open[k] = Mathf.Abs(a) > Space.PathOuter + 2 && Mathf.Abs(a) < Space.HalfWidth - 4 && !_builder.Wet(s, a);
						height[k] = _builder.Ground(s, a);
					}
				}

				int Node(Vector2 p)
				{
					int i = Mathf.Clamp(Mathf.RoundToInt((sMin + Mathf.Repeat(p.x - sMin, Space.Length) - sMin) / Step), 0, ns - 1);
					int j = Mathf.Clamp(Mathf.RoundToInt((p.y + Space.HalfWidth) / Step), 0, na - 1);
					return i * na + j;
				}

				int start = Node(from);
				int goal = Node(new Vector2(toS, to.y));
				open[start] = open[goal] = true;
				float[] cost = new float[count];
				int[] came = new int[count];
				for (int k = 0; k < count; k++)
				{
					cost[k] = float.MaxValue;
				}
				cost[start] = 0;
				came[start] = -1;
				Heap heap = new Heap();
				int gi = goal / na;
				int gj = goal % na;
				heap.Push(start, 0);
				bool[] done = new bool[count];
				while (heap.Count > 0)
				{
					int k = heap.Pop();
					if (done[k])
					{
						continue;
					}
					done[k] = true;
					if (k == goal)
					{
						break;
					}
					int i = k / na;
					int j = k % na;
					for (int di = -1; di <= 1; di++)
					{
						for (int dj = -1; dj <= 1; dj++)
						{
							if (di == 0 && dj == 0)
							{
								continue;
							}
							int ni = i + di;
							int nj = j + dj;
							if (ni < 0 || ni >= ns || nj < 0 || nj >= na)
							{
								continue;
							}
							int nk = ni * na + nj;
							if (!open[nk] || done[nk])
							{
								continue;
							}
							float run = Step * (di != 0 && dj != 0 ? 1.4142f : 1);
							float grade = Mathf.Abs(height[nk] - height[k]) / run;
							float step = run * (1 + wander * Mathf.PerlinNoise(S(ni) / 40 + noiseOffset, A(nj) / 40 + noiseOffset));
							if (grade > maxGrade)
							{
								step += run * 25 * (grade / maxGrade - 1) * (grade / maxGrade);
							}
							float c = cost[k] + step;
							if (c >= cost[nk])
							{
								continue;
							}
							cost[nk] = c;
							came[nk] = k;
							float h = Step * Mathf.Sqrt((ni - gi) * (ni - gi) + (nj - gj) * (nj - gj));
							heap.Push(nk, c + h);
						}
					}
				}

				if (!done[goal])
				{
					return null;
				}
				List<Vector2> path = new List<Vector2>();
				for (int k = goal; k >= 0; k = came[k])
				{
					path.Add(new Vector2(Space.Wrap(S(k / na)), A(k % na)));
				}
				path.Reverse();
				path[0] = new Vector2(Space.Wrap(from.x), from.y);
				path[^1] = new Vector2(Space.Wrap(to.x), to.y);

				// Unwrap, smooth, wrap
				for (int k = 1; k < path.Count; k++)
				{
					path[k] = new Vector2(path[k - 1].x + Space.Delta(path[k - 1].x, path[k].x), path[k].y);
				}
				path = Builder.Smooth(path);
				return path.Where((_, k) => !thin || k % 2 == 0 || k == path.Count - 1).Select(p => new Vector2(Space.Wrap(p.x), p.y)).ToList();
			}

			private class Heap
			{
				private readonly List<(int node, float key)> _items = new();
				public int Count => _items.Count;

				public void Push(int node, float key)
				{
					_items.Add((node, key));
					int c = _items.Count - 1;
					while (c > 0)
					{
						int p = (c - 1) / 2;
						if (_items[p].key <= _items[c].key)
						{
							break;
						}
						(_items[p], _items[c]) = (_items[c], _items[p]);
						c = p;
					}
				}

				public int Pop()
				{
					int top = _items[0].node;
					_items[0] = _items[^1];
					_items.RemoveAt(_items.Count - 1);
					int c = 0;
					while (true)
					{
						int l = c * 2 + 1;
						int r = l + 1;
						int m = c;
						if (l < _items.Count && _items[l].key < _items[m].key)
						{
							m = l;
						}
						if (r < _items.Count && _items[r].key < _items[m].key)
						{
							m = r;
						}
						if (m == c)
						{
							break;
						}
						(_items[m], _items[c]) = (_items[c], _items[m]);
						c = m;
					}

					return top;
				}
			}
		}
	}
}
