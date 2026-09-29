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
	public class NetworkNode : GenNode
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
			if (_cached != null) return _cached;
			return _cached = File.Exists(JsonPath) ? Networks.FromJson(File.ReadAllText(JsonPath)) : null;
		}

		public override void Run(GenContext context, GenScope scope)
		{
			var land = LandUseNode.Load() ?? throw new InvalidOperationException("Run Macro.LandUse first");
			var builder = new Builder(context, land);
			var networks = builder.Build();
			File.WriteAllText(JsonPath, networks.ToJson());
			AssetDatabase.ImportAsset(JsonPath, ImportAssetOptions.ForceUpdate);
			_cached = networks;

			Rasterise(context, networks);
			WriteMap(land, networks);
			StructuresSetup.Ensure();
			var lengths = networks.routes.GroupBy(r => r.kind).OrderBy(g => g.Key)
				.Select(g => $"{g.Key} {g.Sum(Length) / 1000:F1} km");
			context.Log.Add($"{networks.routes.Count} routes ({string.Join(", ", lengths)})");
		}

		public static float Length(Networks.Route route)
		{
			float total = 0;
			for (var k = 1; k < route.points.Count; k++)
			{
				var p0 = route.points[k - 1];
				var p1 = route.points[k];
				total += new Vector2(RingSpace.Delta(p0.x, p1.x), p1.y - p0.y).magnitude;
			}

			return total;
		}

		public const string MapPath = GenStore.Root + "/networks.png";

		/// The land-use map with every way drawn over it, for checking by eye
		public static void WriteMap(LandUse land, Networks networks, string path = MapPath, Action<Action<float, float, float, Color>> extra = null)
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

			LandUseNode.WriteMap(land, new CellLookup(land), path, dot =>
			{
				foreach (var route in networks.routes.OrderBy(r => r.kind == Kind.Monorail ? 0 : 1))
				{
					var colour = Colour(route.kind);
					var radius = Mathf.Max(1.2f, route.width / 2);
					var count = route.loop ? route.points.Count + 1 : route.points.Count;
					for (var k = 1; k < count; k++)
					{
						var p0 = route.points[k - 1];
						var p1 = route.points[k % route.points.Count];
						var ds = RingSpace.Delta(p0.x, p1.x);
						var length = new Vector2(ds, p1.y - p0.y).magnitude;
						for (var d = 0f; d <= length; d += 1.5f)
						{
							var t = length > 0 ? d / length : 0;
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

		private static void Rasterise(GenContext context, Networks networks)
		{
			var paving = context.Store.Grid(PavingGrid);
			var clear = context.Store.Grid(ClearGrid);
			for (var c = 0; c < RingSpace.Chunks; c++)
			{
				Array.Clear(paving.Chunk(c), 0, paving.Chunk(c).Length);
				var data = clear.Chunk(c);
				for (var k = 0; k < data.Length; k++) data[k] = ClearCap;
			}

			var total = RingSpace.Chunks * RingGrid.CellsAlong;
			foreach (var route in networks.routes)
			{
				if (route.kind is Kind.Monorail or Kind.StationDeck) continue;
				var paved = !route.elevated && Networks.Paved(route.kind);
				// A raised way clears the ground under it and a canopy's reach either side, so no tree grows up through
				// its deck (it used to clear only where it came down below 6 m, and trees stand taller than that)
				var half = route.width / 2 + (route.elevated ? RaisedCanopyMargin : 0);
				var count = route.loop ? route.points.Count + 1 : route.points.Count;
				for (var k = 1; k < count; k++)
				{
					var p0 = route.points[k - 1];
					var p1 = route.points[k % route.points.Count];
					var s0 = p0.x;
					var s1 = s0 + RingSpace.Delta(p0.x, p1.x);
					var margin = half + ClearCap;
					var gi0 = Mathf.FloorToInt((Mathf.Min(s0, s1) - margin) / RingGrid.CellAlong);
					var gi1 = Mathf.CeilToInt((Mathf.Max(s0, s1) + margin) / RingGrid.CellAlong);
					var j0 = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(p0.y, p1.y) - margin + RingSpace.HalfWidth) / RingGrid.CellAcross));
					var j1 = Mathf.Min(RingGrid.VertsAcross - 1, Mathf.CeilToInt((Mathf.Max(p0.y, p1.y) + margin + RingSpace.HalfWidth) / RingGrid.CellAcross));
					var ds = s1 - s0;
					var da = p1.y - p0.y;
					var len2 = Mathf.Max(1e-4f, ds * ds + da * da);
					for (var gi = gi0; gi <= gi1; gi++)
					{
						var s = gi * RingGrid.CellAlong;
						var g = ((gi % total) + total) % total;
						var chunk = g / RingGrid.CellsAlong;
						var i = g % RingGrid.CellsAlong;
						for (var j = j0; j <= j1; j++)
						{
							var a = RingGrid.A(j);
							var t = Mathf.Clamp01(((s - s0) * ds + (a - p0.y) * da) / len2);
							var es = s - (s0 + ds * t);
							var ea = a - (p0.y + da * t);
							var d = Mathf.Sqrt(es * es + ea * ea) - half;
							if (d >= ClearCap) continue;
							Write(chunk, i, j, Mathf.Max(0, d), paved && d <= 0 ? (int)route.kind + 1 : 0);
						}
					}
				}
			}

			void Write(int chunk, int i, int j, float d, int kind)
			{
				if (d < clear.Get(chunk, i, j)) clear.Set(chunk, i, j, d);
				if (kind > 0 && (paving.Get(chunk, i, j) == 0 || kind < paving.Get(chunk, i, j))) paving.Set(chunk, i, j, kind);
				if (i != 0) return;
				var before = (chunk + RingSpace.Chunks - 1) % RingSpace.Chunks;
				if (d < clear.Get(before, RingGrid.CellsAlong, j)) clear.Set(before, RingGrid.CellsAlong, j, d);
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

		private class Builder
		{
			private readonly GenContext _context;
			private readonly LandUse _land;
			private readonly CellLookup _cells;
			private readonly RingGrid _height, _water, _slope;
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
				_context = context;
				_land = land;
				_cells = new CellLookup(land);
				_height = context.Store.Grid("height");
				_water = context.Store.Grid("water");
				_slope = context.Store.Grid("slope");
				_set = context.Settings.networks;
				_rng = new Random(context.Seed("Networks.Routes", "layout"));
				_finder = new PathFinder(this);
			}

			public float Ground(float s, float a) => _height.Sample(s, a);
			public bool Wet(float s, float a) => _water.Sample(s, a) > 0.02f || Ground(s, a) < RingSpace.WaterLevel + 0.4f;
			public float Slope(float s, float a) => _slope.Sample(s, a);
			private LandUse.Cell CellAt(float s, float a) => _land.cells[_cells.Nearest(s, a)];
			private Use UseAt(float s, float a) => CellAt(s, a).use;
			private float Range(Vector2 r) => r.x + (float)_rng.NextDouble() * (r.y - r.x);

			public Networks Build()
			{
				Monorail();
				Stations();
				Pads();
				Footbridges();
				BankLines();
				CrossStreets();
				Closes();
				FarmTracks();
				Trails();
				Loops();
				Skywalks();
				JoinFeet();
				return _net;
			}

			/// Every stair's, ramp's and footbridge's foot joins the ground's ways: where a foot lands away from any path, a short path
			/// runs on from it, the way the stair or ramp was going, to the nearest point on a street, lane, track,
			/// walkway or path
			private void JoinFeet()
			{
				var ground = _net.routes.Where(r => !r.elevated && Networks.Paved(r.kind)).ToList();
				var feet = new List<(Vector3 foot, Vector3 from, string name)>();
				foreach (var route in _net.routes.Where(r => r.elevated && r.points.Count >= 2))
				{
					if (route.kind == Kind.Skywalk && route.stairs) feet.Add((route.points[^1], route.points[^2], route.name));
					else if (route.kind == Kind.StationBridge) feet.Add((route.points[0], route.points[1], route.name));
					else if (route.kind == Kind.Footbridge)
					{
						// Both ends of a low footbridge come down beside the canal
						feet.Add((route.points[0], route.points[1], route.name));
						feet.Add((route.points[^1], route.points[^2], route.name));
					}
				}

				foreach (var (foot, from, name) in feet)
				{
					if (foot.z - Ground(foot.x, foot.y) > 1) continue;   // lands on a platform, not the ground
					var dir = new Vector2(RingSpace.Delta(from.x, foot.x), foot.y - from.y).normalized;
					var start = new Vector2(foot.x, foot.y) + dir * 1.5f;
					var best = float.MaxValue;
					var nearest = Vector2.zero;
					Networks.Route onto = null;
					foreach (var route in ground)
					{
						var count = route.loop ? route.points.Count : route.points.Count - 1;
						for (var k = 0; k < count; k++)
						{
							var p0 = route.points[k];
							var p1 = route.points[(k + 1) % route.points.Count];
							var seg = new Vector2(RingSpace.Delta(p0.x, p1.x), p1.y - p0.y);
							var rel = new Vector2(RingSpace.Delta(p0.x, start.x), start.y - p0.y);
							var t = seg.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector2.Dot(rel, seg) / seg.sqrMagnitude) : 0;
							var d = (rel - seg * t).magnitude - route.width / 2;
							if (d >= best) continue;
							best = d;
							nearest = new Vector2(p0.x + seg.x * t, p0.y + seg.y * t);
							onto = route;
						}
					}

					if (onto == null || best < 0.5f || best > 60) continue;   // already on a way, or nothing near
					var points = new List<Vector2> { new(foot.x, foot.y), start };
					if (Wet(nearest.x, nearest.y) || Wet((start.x + nearest.x) / 2, (start.y + nearest.y) / 2)) continue;
					points.Add(new Vector2(start.x + RingSpace.Delta(start.x, nearest.x), nearest.y));
					Add(Kind.Path, name + " Path", _set.pathWidth, points);
				}
			}

			/// The distance from a point to the nearest ground way (a paved street, lane, track, walkway or path), and the
			/// point on it; float.MaxValue if there are none
			private float NearestWay(Vector2 p, out Vector2 nearest)
			{
				var best = float.MaxValue;
				nearest = p;
				foreach (var route in _net.routes.Where(r => !r.elevated && Networks.Paved(r.kind)))
				{
					var count = route.loop ? route.points.Count : route.points.Count - 1;
					for (var k = 0; k < count; k++)
					{
						var p0 = route.points[k];
						var p1 = route.points[(k + 1) % route.points.Count];
						var seg = new Vector2(RingSpace.Delta(p0.x, p1.x), p1.y - p0.y);
						var rel = new Vector2(RingSpace.Delta(p0.x, p.x), p.y - p0.y);
						var t = seg.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector2.Dot(rel, seg) / seg.sqrMagnitude) : 0;
						var d = (rel - seg * t).magnitude;
						if (d >= best || Wet(p0.x + seg.x * t, p0.y + seg.y * t)) continue;
						best = d;
						nearest = new Vector2(RingSpace.Wrap(p0.x + seg.x * t), p0.y + seg.y * t);
					}
				}

				return best;
			}

			/// The landing pads stand on the stations' roofs now, so nothing on the ground has to bend round them
			private Vector2 ClearOfPads(Vector2 p, float width, Kind kind)
			{
				if (kind == Kind.PadRoad || _land.spaceports.All(port => port.height > 6)) return p;
				for (var k = 0; k < _land.spaceports.Count; k++)
				{
					var port = _land.spaceports[k];
					var keep = (k == 0 ? _context.Settings.terrain.padClearing * 0.75f : port.radius + 12) + width / 2;
					var d = new Vector2(RingSpace.Delta(port.s, p.x), p.y - port.a);
					if (d.magnitude >= keep) continue;
					if (d.sqrMagnitude < 1e-4f) d = new Vector2(0, -Mathf.Sign(port.a));
					var pushed = d.normalized * keep;
					var a = Mathf.Clamp(port.a + pushed.y, -RingSpace.HalfWidth + 4, RingSpace.HalfWidth - 4);
					p = new Vector2(RingSpace.Wrap(port.s + pushed.x), a);
				}

				return p;
			}

			private Networks.Route Add(Kind kind, string name, float width, IEnumerable<Vector2> points, int cell = -1, bool loop = false)
			{
				var route = new Networks.Route { kind = kind, name = name, width = width, cell = cell, loop = loop };
				foreach (var raw in points)
				{
					var p = ClearOfPads(raw, width, kind);
					route.points.Add(new Vector3(p.x, p.y, Ground(p.x, p.y)));
				}
				if (route.points.Count < 2) return null;
				_net.routes.Add(route);
				return route;
			}

			private Networks.Route AddElevated(Kind kind, string name, float width, IEnumerable<Vector3> points, bool loop = false)
			{
				var route = new Networks.Route { kind = kind, name = name, width = width, elevated = true, loop = loop, points = points.ToList() };
				if (kind == Kind.Skywalk)
				{
					for (var k = 0; k < route.points.Count; k++)
					{
						var p = route.points[k];
						var q = ClearOfPads(new Vector2(p.x, p.y), width, kind);
						route.points[k] = new Vector3(q.x, q.y, p.z);
					}
				}
				_net.routes.Add(route);
				return route;
			}

			// ---- the monorail and its stations

			private void Monorail()
			{
				var points = new List<Vector3>();
				for (var s = 0f; s < RingSpace.Circumference - 1; s += 10) points.Add(new Vector3(s, 0, Networks.MonorailHeight));
				AddElevated(Kind.Monorail, "The Monorail", 3, points, true);

				// Arches every so often, except where a station deck carries the track
				for (var s = _set.archSpacing / 2; s < RingSpace.Circumference - _set.archSpacing / 2; s += _set.archSpacing)
				{
					var station = _land.stations.Any(st => Mathf.Abs(RingSpace.Delta(st.s, s)) < DeckLength(st) / 2 + 6);
					if (!station) _net.arches.Add(s);
				}
			}

			/// The landing pads on the stations' roofs: a round deck over the platform, and stairs up to it from each
			/// end of the platform, one either side of the monorail
			private void Pads()
			{
				foreach (var port in _land.spaceports)
				{
					AddElevated(Kind.PadDeck, port.name, port.radius * 2, new[]
					{
						new Vector3(port.s, port.a, port.height),
						new Vector3(port.s, port.a, port.height),
					});
					var rise = port.height - Networks.PlatformHeight;
					var run = rise * 1.6f;
					// The stairs start just outside the deck's edge, through a gap in its rim (they used to start 3 m in, and
				// at their slope cut down through the deck and the rim)
				var inset = port.radius + 0.1f;
					foreach (var (end, side) in new[] { (1, 1), (-1, -1) })
					{
						var a = side * (_set.deckWidth / 2 - 2.5f);
						var top = RingSpace.Wrap(port.s + end * Mathf.Sqrt(Mathf.Max(0, inset * inset - a * a)));
						var stairs = AddElevated(Kind.Skywalk, port.name + " Stairs", _set.stairWidth, new[]
						{
							new Vector3(top, a, port.height),
							new Vector3(RingSpace.Wrap(top + end * run), a, Networks.PlatformHeight),
						});
						stairs.stairs = true;
					}
				}
			}

			private float DeckLength(LandUse.Place station) => station.inCity ? _set.deckLength : _set.haltDeckLength;

			/// A deck over the canal at each stop, and a bridge up to it from each bank: a ramp along the bank rising
			/// 1 in 12, turning at the top to cross the promenade onto the deck. North ramps climb with the ring,
			/// south ramps against it, so the two landings meet across the water in one straight crossing.
			private void Stations()
			{
				foreach (var station in _land.stations)
				{
					var half = DeckLength(station) / 2;
					// Points every few metres, so the deck follows the ring's curve (and its facets) at platform height
					// rather than spanning it straight, which would bulge a metre up into the trains at its middle
					var deck = new List<Vector3>();
					for (var d = -half; d <= half + 0.01f; d += 5) deck.Add(new Vector3(station.s + d, 0, Networks.PlatformHeight));
					AddElevated(Kind.StationDeck, station.name, _set.deckWidth, deck);

					foreach (var side in new[] { 1, -1 })
					{
						var a = side * _set.rampA;
						var top = station.s - side * 20;
						var foot0 = Mathf.Max(0, Ground(top - side * 170, a));
						var run = (Networks.PlatformHeight - foot0) * _set.rampRun;
						var foot = top - side * run;
						var points = new List<Vector3>();
						var steps = Mathf.CeilToInt(run / 6);
						for (var k = 0; k <= steps; k++)
						{
							var t = (float)k / steps;
							points.Add(new Vector3(Mathf.Lerp(foot, top, t), a, Mathf.Lerp(Ground(foot, a), Networks.PlatformHeight, t)));
						}

						points.Add(new Vector3(station.s, a, Networks.PlatformHeight));
						points.Add(new Vector3(station.s, side * _set.deckWidth / 2, Networks.PlatformHeight));
						AddElevated(Kind.StationBridge, $"{station.name} {(side > 0 ? "North" : "South")} Bridge", _set.rampWidth, points);
						_rampFeet.Add((side, Mathf.Min(foot, foot + side * 60), Mathf.Max(foot, foot + side * 60)));

						// Stairs straight down from the bridge's top, the other way along the bank from the ramp: the ramp
						// is a 1 in 12 walk of well over a hundred metres, the stairs a quick way down, as steep as the
						// pads' stairs. Their foot joins the nearest path (JoinFeet)
						// Its top against the side of the bridge's crossing, 2 m in from the corner, where a gap opens in the
						// crossing's railing for it (FairWeatherStructures.LinkGaps)
						var stairTop = RingSpace.Wrap(station.s + side * (_set.rampWidth / 2 - 0.1f));
						var stairA = a - side * 2.5f;
						var stairRun = (Networks.PlatformHeight - Mathf.Max(0, Ground(stairTop + side * 24, stairA))) * 1.6f;
						var flight = AddElevated(Kind.Skywalk, $"{station.name} {(side > 0 ? "North" : "South")} Stairs", _set.stairWidth, new[]
						{
							new Vector3(stairTop, stairA, Networks.PlatformHeight),
							new Vector3(RingSpace.Wrap(stairTop + side * stairRun), stairA, Ground(stairTop + side * stairRun, stairA)),
						});
						flight.stairs = true;
					}
				}
			}

			/// Low arched crossings between the monorail's arches: every block or two in a city, rarer in the suburbs
			/// and seldom in the country
			private void Footbridges()
			{
				float Spacing(float s)
				{
					var uses = new[] { UseAt(s, 70), UseAt(s, -70) };
					if (uses.Contains(Use.City)) return _set.footbridgeCity;
					if (uses.Contains(Use.Suburb)) return _set.footbridgeSuburb;
					if (uses.Any(u => u is Use.Parkland or Use.Rural or Use.Farmland)) return _set.footbridgeCountry;
					return _set.footbridgeWild;
				}

				var s = Spacing(0) / 2;
				while (s < RingSpace.Circumference - Spacing(s) * 0.5f)
				{
					// Midway between two arches, clear of the stations' decks and bridges
					var k = Mathf.Round((s - _set.archSpacing) / _set.archSpacing);
					var at = (k + 1) * _set.archSpacing;
					if (!_land.stations.Any(st => Mathf.Abs(RingSpace.Delta(st.s, at)) < DeckLength(st) / 2 + 40))
					{
						var points = new List<Vector3>();
						for (var a = -30f; a <= 30.01f; a += 3)
						{
							var t = a / 30;
							points.Add(new Vector3(at, a, 0.2f + 4.3f * (1 - t * t)));
						}

						AddElevated(Kind.Footbridge, CellAt(at, 60).name + " Bridge", _set.footbridgeWidth, points);
					}

					s += Spacing(s);
				}
			}

			// ---- streets and lanes along each bank

			/// Down the middle of each bank: a main street through the towns, curving gently through the suburbs,
			/// becoming a lane through the country; where the bank turns wild, trails take over
			private void BankLines()
			{
				const float step = 8;
				var n = Mathf.CeilToInt(RingSpace.Circumference / step);
				foreach (var side in new[] { 1, -1 })
				{
					var key = new int[n];       // 0 wild, 1 city street, 2 suburb street, 3 lane
					var amp = new float[n];
					for (var k = 0; k < n; k++)
					{
						var use = UseAt(k * step, side * _set.mainStreetA);
						(key[k], amp[k]) = use switch
						{
							Use.City => (1, 0f),
							Use.Suburb => (2, _set.suburbWander),
							Use.Farmland or Use.Rural or Use.Parkland => (3, _set.laneWander),
							_ => (0, _set.laneWander),
						};
					}

					var points = new Vector2[n];
					for (var k = 0; k < n; k++)
					{
						float sum = 0;
						for (var d = -6; d <= 6; d++) sum += amp[(k + d + n) % n];
						var s = k * step;
						var wave = Mathf.PerlinNoise(s / 260, side * 3 + 10) * 2 - 1;
						var a = side * (_set.mainStreetA + sum / 13 * wave);

						// Round the lakes: step towards the canal until dry
						for (var tries = 0; tries < 14 && Wet(s, a); tries++) a -= side * 4;
						if (Wet(s, a) || Mathf.Abs(a) < RingSpace.PathOuter + 8) key[k] = 0;
						points[k] = new Vector2(s, a);
					}

					// Split into runs of one kind, starting where the kind changes (so no run is cut at s = 0)
					var start = Enumerable.Range(0, n).FirstOrDefault(k => key[k] != key[(k + n - 1) % n]);
					var runStart = start;
					for (var m = 1; m <= n; m++)
					{
						var k = (start + m) % n;
						if (m < n && key[k] == key[runStart]) continue;
						var length = (k - runStart + n) % n;
						if (length == 0) length = n;
						var run = Enumerable.Range(0, length + 1).Select(d => points[(runStart + d) % n])
							.Select((p, d) => new Vector2(runStart * step + d * step, p.y)).ToList();
						var s0 = runStart * step;
						var s1 = s0 + length * step;
						var name = CellAt(s0 + length * step / 2, side * _set.mainStreetA).name;
						switch (key[runStart])
						{
							case 1:
								Add(Kind.MainStreet, name + (side > 0 ? " North Promenade" : " South Promenade"), _set.cityStreetWidth, run);
								_blocks.Add((side, s0, s1));
								break;
							case 2:
								Add(Kind.MainStreet, name + " Avenue", _set.suburbStreetWidth, run);
								break;
							case 3:
								Add(Kind.Lane, name + " Lane", _set.laneWidth, run);
								break;
							default:
								_trailRuns.Add((side, s0, s1));
								break;
						}

						runStart = k;
					}
				}
			}

			/// Cross streets every block through the cities, from the promenade to the wall; garden walkways through
			/// each block between them
			private void CrossStreets()
			{
				foreach (var (side, s0, s1) in _blocks)
				{
					var crossings = new List<float> { s0 };
					var s = s0 + Range(new Vector2(25, 45));
					while (s < s1 - 25)
					{
						if (!_rampFeet.Any(r => r.side == side && Within(s, r.s0 - 6, r.s1 + 6)))
						{
							var points = new List<Vector2>();
							for (var a = RingSpace.PathOuter; a <= RingSpace.HalfWidth - 8; a += 6)
							{
								var use = UseAt(s, side * a);
								if (use is not (Use.City or Use.Suburb) || Wet(s, side * a)) break;
								points.Add(new Vector2(s, side * a));
							}

							if (points.Count > 3)
							{
								Add(Kind.Street, $"{CellAt(s, side * 80).name} Cross Walk {crossings.Count}", _set.crossStreetWidth, points);
								crossings.Add(s);
							}
						}

						s += Range(_set.blockLength);
					}

					crossings.Add(s1);

					// Garden walkways: mid-block passages across each block's canal-side half, from the promenade to
					// the main street, and on through its wall-side half to a garden by the wall; they wander a little
					// but leave room for the plots either side
					for (var k = 1; k < crossings.Count; k++)
					{
						var b0 = crossings[k - 1];
						var b1 = crossings[k];
						var length = b1 - b0;
						if (length < 30) continue;
						var name = CellAt(b0 + length / 2, side * 80).name;
						var wander = Mathf.Min(0.08f, 6 / length);
						Curve(Kind.Walkway, name + " Walk", _set.walkwayWidth,
							new Vector2(b0 + length * Range(new Vector2(0.5f - wander, 0.5f + wander)), side * (RingSpace.PathOuter + 1)),
							new Vector2(b0 + length * Range(new Vector2(0.5f - wander * 2, 0.5f + wander * 2)), side * 76),
							new Vector2(b0 + length * Range(new Vector2(0.5f - wander, 0.5f + wander)), side * (_set.mainStreetA - _set.cityStreetWidth / 2)));
						Curve(Kind.Walkway, name + " Garden Walk", _set.walkwayWidth,
							new Vector2(b0 + length * Range(new Vector2(0.5f - wander, 0.5f + wander)), side * (_set.mainStreetA + _set.cityStreetWidth / 2)),
							new Vector2(b0 + length * Range(new Vector2(0.5f - wander * 2, 0.5f + wander * 2)), side * 150),
							new Vector2(b0 + length * Range(new Vector2(0.5f - wander, 0.5f + wander)), side * (RingSpace.HalfWidth - 14)));
					}
				}
			}

			private static bool Within(float s, float s0, float s1) => RingSpace.Delta(s0, s) >= 0 && RingSpace.Delta(s, s1) >= 0;

			/// A quadratic curve through three points, stopping where it would get its feet wet
			private void Curve(Kind kind, string name, float width, Vector2 p0, Vector2 p1, Vector2 p2, int cell = -1)
			{
				var points = new List<Vector2>();
				var steps = Mathf.Max(4, Mathf.CeilToInt(((p1 - p0).magnitude + (p2 - p1).magnitude) / 5));
				for (var k = 0; k <= steps; k++)
				{
					var t = (float)k / steps;
					var p = (1 - t) * (1 - t) * p0 + 2 * (1 - t) * t * p1 + t * t * p2;
					if (Wet(p.x, p.y)) break;
					points.Add(p);
				}

				if (points.Count >= 3) Add(kind, name, width, points, cell);
			}

			/// Suburbs: closes off the avenue, alternately towards the canal and the wall, each ending in a turning
			/// circle; and every so often a walkway down to the canal
			private void Closes()
			{
				foreach (var route in _net.routes.Where(r => r.kind == Kind.MainStreet && r.name.EndsWith(" Avenue")).ToList())
				{
					var side = route.points[0].y > 0 ? 1 : -1;
					var towardsWall = _rng.Next(2) == 0;
					var along = Range(new Vector2(20, 40));
					var walkNext = Range(new Vector2(80, 140));
					var travelled = 0f;
					for (var k = 1; k < route.points.Count; k++)
					{
						var p = route.points[k];
						travelled += new Vector2(RingSpace.Delta(route.points[k - 1].x, p.x), p.y - route.points[k - 1].y).magnitude;
						if (travelled >= walkNext)
						{
							walkNext += Range(new Vector2(180, 260));
							Curve(Kind.Walkway, CellAt(p.x, p.y).name + " Walk", _set.walkwayWidth,
								new Vector2(p.x, p.y - side * _set.suburbStreetWidth / 2),
								new Vector2(p.x + Range(new Vector2(-15, 15)), (p.y + side * RingSpace.PathOuter) / 2),
								new Vector2(p.x + Range(new Vector2(-10, 10)), side * (RingSpace.PathOuter + 1)));
						}

						if (travelled < along) continue;
						along += Range(_set.closeSpacing);
						var length = Range(_set.closeLength);
						var dir = towardsWall ? side : -side;
						towardsWall = !towardsWall;
						var endA = p.y + dir * length;
						endA = side * Mathf.Clamp(Mathf.Abs(endA), RingSpace.PathOuter + 16, RingSpace.HalfWidth - 14);
						var bend = Range(new Vector2(-14, 14));
						var end = new Vector2(p.x + bend, endA);
						if (UseAt(end.x, end.y) != Use.Suburb || Mathf.Abs(endA - p.y) < 20) continue;
						var name = Names.Close(_rng, CellAt(end.x, end.y).name);
						var start = new Vector2(p.x, p.y + dir * _set.suburbStreetWidth / 2);
						var close = CurveRoute(Kind.Close, name, _set.closeWidth, start, new Vector2(p.x, (p.y + endA) / 2), end);
						if (close != null) close.endCircle = _set.closeCircle;
					}
				}
			}

			private Networks.Route CurveRoute(Kind kind, string name, float width, Vector2 p0, Vector2 p1, Vector2 p2)
			{
				var before = _net.routes.Count;
				Curve(kind, name, width, p0, p1, p2);
				return _net.routes.Count > before ? _net.routes[^1] : null;
			}

			/// Farm tracks along the hedges between the field blocks, from the canal path to the wall
			private void FarmTracks()
			{
				for (var m = 0; m * 80 < RingSpace.Circumference; m += 2)
				{
					foreach (var side in new[] { 1, -1 })
					{
						var run = new List<Vector2>();
						void Flush()
						{
							if (run.Count >= 4) Add(Kind.Track, CellAt(run[run.Count / 2].x, run[run.Count / 2].y).name + " Track", _set.trackWidth, run.ToList());
							run.Clear();
						}

						for (var abs = RingSpace.PathOuter + 4; abs <= RingSpace.HalfWidth - 8; abs += 6)
						{
							var a = side * abs;
							var s = RingSpace.Wrap(m * 80 - Mathf.PerlinNoise(a / 60, 5) * 30);
							if (UseAt(s, a) == Use.Farmland && !Farm.Orchard(s, a) && !Wet(s, a)) run.Add(new Vector2(s, a));
							else Flush();
						}

						Flush();
					}
				}
			}

			// ---- trails

			/// Through each wild stretch of each bank, from the lane or street before it to the one after, over the
			/// easiest ground with a little wandering; and up each mountain by switchbacks
			private void Trails()
			{
				foreach (var (side, s0, s1) in _trailRuns)
				{
					if (s1 - s0 < 20 || s1 - s0 > RingSpace.Circumference - 50) continue;
					var from = new Vector2(s0, side * _set.mainStreetA);
					var to = new Vector2(s1, side * _set.mainStreetA);
					var path = _finder.Find(from, to, _set.trailGrade, _set.trailWander, _context.Seed("Networks.Routes", $"trail{side}{s0:F0}"));
					if (path == null) continue;
					var mid = path[path.Count / 2];
					Add(Kind.Path, CellAt(mid.x, mid.y).name + " Way", _set.pathWidth, path);
				}

				for (var k = 0; k < _land.peaks.Count; k++)
				{
					var peak = _land.peaks[k];
					var side = Mathf.Sign(peak.a);
					// Start on the flank away from the falls
					var fall = _land.falls.Find(f => f.peak == k);
					var away = fall != null ? -Mathf.Sign(RingSpace.Delta(peak.s, fall.bottomS)) : 1;
					var foot = new Vector2(RingSpace.Wrap(peak.s + away * peak.radius * peak.stretch * 1.05f), side * 90);
					if (Wet(foot.x, foot.y)) foot.y = side * 70;
					var summit = new Vector2(peak.s, peak.a + side * -6);
					// Start from the nearest way below, so the path isn't cut off from the rest of the network
					if (NearestWay(foot, out var onWay) < 250) foot = onWay;
					// A wide search, so the path can swing across the flank in switchbacks, and every corner kept (thinning
					// the points cut the corners off, and a cut corner runs straight up the slope)
					var margin = peak.radius * peak.stretch + 80;
					var path = _finder.Find(foot, summit, _set.mountainGrade, 0.2f, _context.Seed("Networks.Routes", "peak" + k), margin, false);
					if (path != null) Add(Kind.Path, peak.name + " Path", _set.pathWidth, path, peak.cell);
				}
			}

			/// Loops: round each lake's shore, round each park, and through each city's weekend woods
			private void Loops()
			{
				for (var k = 0; k < _land.lakes.Count; k++)
				{
					var lake = _land.lakes[k];
					var points = new List<Vector2>();
					for (var t = 0f; t < 360; t += 6)
					{
						var ds = Mathf.Cos(t * Mathf.Deg2Rad);
						var da = Mathf.Sin(t * Mathf.Deg2Rad);
						var r = TerrainShape.Shore(lake, ds, da, k) * 1.12f;
						points.Add(new Vector2(RingSpace.Wrap(lake.s + ds * (r * lake.stretch + 8)), lake.a + da * (r + 8)));
					}

					AddLoop(Kind.Path, lake.name + " Shore Path", _set.pathWidth, points, lake.cell);
				}

				foreach (var cell in _land.cells.Where(c => c.use == Use.Parkland || c.use == Use.Forest && c.weekendWoods))
				{
					var rng = new Random(_context.Seed("Networks.Routes", "loop" + cell.id));
					var radius = cell.use == Use.Parkland ? 38 : 55;
					var a0 = Mathf.Sign(cell.a) * Mathf.Clamp(Mathf.Abs(cell.a), RingSpace.PathOuter + radius * 0.8f + 10, RingSpace.HalfWidth - radius * 0.8f - 10);
					var points = new List<Vector2>();
					var phase = (float)rng.NextDouble() * 10;
					for (var t = 0f; t < 360; t += 8)
					{
						var wobble = 1 + 0.25f * (Mathf.PerlinNoise(phase + Mathf.Cos(t * Mathf.Deg2Rad), phase + Mathf.Sin(t * Mathf.Deg2Rad)) * 2 - 1);
						points.Add(new Vector2(RingSpace.Wrap(cell.s + Mathf.Cos(t * Mathf.Deg2Rad) * radius * 1.4f * wobble),
							a0 + Mathf.Sin(t * Mathf.Deg2Rad) * radius * 0.8f * wobble));
					}

					AddLoop(Kind.Path, cell.name + (cell.use == Use.Parkland ? " Circuit" : " Trail"), _set.pathWidth, points, cell.id);
				}
			}

			/// A closed loop, broken into open paths wherever it would cross water, the promenade or the wall
			private void AddLoop(Kind kind, string name, float width, List<Vector2> points, int cell)
			{
				bool Good(Vector2 p) => !Wet(p.x, p.y) && Mathf.Abs(p.y) > RingSpace.PathOuter + 2 && Mathf.Abs(p.y) < RingSpace.HalfWidth - 6;
				var bad = points.FindIndex(p => !Good(p));
				if (bad < 0)
				{
					Add(kind, name, width, points, cell, true);
					return;
				}

				var run = new List<Vector2>();
				for (var m = 1; m <= points.Count; m++)
				{
					var p = points[(bad + m) % points.Count];
					if (Good(p))
					{
						run.Add(p);
						continue;
					}

					if (run.Count >= 4) Add(kind, name, width, run.ToList(), cell);
					run.Clear();
				}

				if (run.Count >= 4) Add(kind, name, width, run, cell);
			}

			// ---- skywalks

			/// Overhead walkways in each city: a loop on each bank at skywalk height, one leg above the garden strip
			/// along the promenade and the other along the main street's canal-side verge, so the towers and domes of
			/// the canal-side blocks stand between them (and bridge across to them); joined to the station bridge where
			/// its ramp passes that height, with stairs down to the ground
			private void Skywalks()
			{
				foreach (var (side, s0, s1) in _blocks)
				{
					if (s1 - s0 < 120) continue;
					var city = CellAt((s0 + s1) / 2, side * 80);
					var a0 = s0 + 25;
					var a1 = s1 - 25;
					var inner = side * _set.skywalkInner;
					var outer = side * _set.skywalkOuter;
					var phase = (float)_rng.NextDouble() * 10;
					var corners = new List<Vector2>();
					for (var s = a0; s <= a1; s += 20)
					{
						corners.Add(new Vector2(s, inner + side * _set.skywalkWander * Mathf.Sin(s / 45 + phase)));
					}

					for (var s = a1; s >= a0; s -= 20)
					{
						corners.Add(new Vector2(s, outer + side * _set.skywalkWander * Mathf.Sin(s / 55 + phase * 2)));
					}

					var smooth = Chaikin(corners, 3, true);
					var height = smooth.Max(p => Ground(p.x, p.y)) + Networks.SkywalkHeight;
					var loop = AddElevated(Kind.Skywalk, city.name + " Skywalk", _set.skywalkWidth,
						smooth.Select(p => new Vector3(p.x, p.y, height)), true);

					// Joined to the station bridge on this bank where its ramp passes the skywalk's height
					foreach (var bridge in _net.routes.Where(r => r.kind == Kind.StationBridge && Mathf.Sign(r.points[0].y) == side).ToList())
					{
						var join = bridge.points.FirstOrDefault(p => p.z >= height);
						if (join == default || !Within(join.x, a0 - 30, a1 + 30)) continue;
						var target = loop.points.OrderBy(p => Mathf.Abs(RingSpace.Delta(p.x, join.x)) + Mathf.Abs(p.y - join.y) * 0.3f).First();
						AddElevated(Kind.Skywalk, city.name + " Skywalk Link", _set.skywalkWidth, new[] { join, new Vector3(join.x, target.y, height), target });
					}

					// Stairs down every so often, onto the ground beside the skywalk
					var travelled = 0f;
					var next = Range(new Vector2(60, 100));
					for (var k = 1; k < loop.points.Count; k++)
					{
						var p0 = loop.points[k - 1];
						var p1 = loop.points[k];
						var step = new Vector2(RingSpace.Delta(p0.x, p1.x), p1.y - p0.y);
						travelled += step.magnitude;
						if (travelled < next) continue;
						next += Range(new Vector2(110, 160));
						var dir = step.normalized;
						var outward = new Vector2(-dir.y, dir.x);
						var foot = new Vector2(p1.x, p1.y) + outward * 3 + dir * height * 1.6f;
						if (Wet(foot.x, foot.y)) continue;
						var stairs = AddElevated(Kind.Skywalk, city.name + " Skywalk Stairs", _set.stairWidth, new[]
						{
							new Vector3(p1.x + outward.x * 3, p1.y + outward.y * 3, height),
							new Vector3(foot.x, foot.y, Ground(foot.x, foot.y)),
						});
						stairs.stairs = true;
					}
				}
			}

			private static List<Vector2> Chaikin(List<Vector2> points, int iterations, bool closed)
			{
				for (var it = 0; it < iterations; it++)
				{
					var next = new List<Vector2>();
					var count = closed ? points.Count : points.Count - 1;
					if (!closed) next.Add(points[0]);
					for (var k = 0; k < count; k++)
					{
						var p0 = points[k];
						var p1 = points[(k + 1) % points.Count];
						next.Add(Vector2.Lerp(p0, p1, 0.25f));
						next.Add(Vector2.Lerp(p0, p1, 0.75f));
					}

					if (!closed) next.Add(points[^1]);
					points = next;
				}

				return points;
			}

			public static List<Vector2> Smooth(List<Vector2> points) => Chaikin(points, 2, false);

			// ---- landing pads

			/// From each pad to the nearest street, lane or track on its bank (or the promenade)
			private void PadRoads()
			{
				var ways = _net.routes.Where(r => !r.elevated && r.kind is Kind.MainStreet or Kind.Street or Kind.Lane or Kind.Track or Kind.Close).ToList();
				foreach (var port in _land.spaceports)
				{
					var side = Mathf.Sign(port.a);
					var pad = new Vector2(port.s, port.a);
					var best = new Vector2(port.s, side * (RingSpace.PathOuter + 1));
					var bestD = Mathf.Abs(port.a) - RingSpace.PathOuter;
					foreach (var route in ways.Where(r => Mathf.Sign(r.points[0].y) == side))
					{
						foreach (var p in route.points)
						{
							var d = RingSpace.Distance(p.x, p.y, port.s, port.a);
							if (d < bestD && d > port.radius + 4)
							{
								bestD = d;
								best = new Vector2(p.x, p.y);
							}
						}
					}

					var dir = new Vector2(RingSpace.Delta(port.s, best.x), best.y - port.a).normalized;
					var start = pad + dir * (port.radius + 2);
					var path = _finder.Find(start, best, 0.08f, 0, _context.Seed("Networks.Routes", "pad" + port.name));
					if (path != null) Add(Kind.PadRoad, port.name + " Road", _set.padRoadWidth, path, port.cell);
				}
			}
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

			public PathFinder(Builder builder) => _builder = builder;

			/// The easiest way from one point to another: distance, plus a penalty for grades over maxGrade, plus some
			/// wandering (noise) so trails don't run dead straight. Null if there's no way.
			public List<Vector2> Find(Vector2 from, Vector2 to, float maxGrade, float wander, int seed, float margin = 80, bool thin = true)
			{
				var toS = from.x + RingSpace.Delta(from.x, to.x);
				var sMin = Mathf.Min(from.x, toS) - margin;
				var ns = Mathf.CeilToInt((Mathf.Max(from.x, toS) + margin - sMin) / Step) + 1;
				var na = Mathf.CeilToInt(2 * RingSpace.HalfWidth / Step) + 1;
				float S(int i) => sMin + i * Step;
				float A(int j) => -RingSpace.HalfWidth + j * Step;
				var count = ns * na;
				var height = new float[count];
				var open = new bool[count];
				var noiseOffset = (seed & 0xFFFF) / 100f;
				for (var i = 0; i < ns; i++)
				{
					for (var j = 0; j < na; j++)
					{
						var k = i * na + j;
						var s = S(i);
						var a = A(j);
						open[k] = Mathf.Abs(a) > RingSpace.PathOuter + 2 && Mathf.Abs(a) < RingSpace.HalfWidth - 4 && !_builder.Wet(s, a);
						height[k] = _builder.Ground(s, a);
					}
				}

				int Node(Vector2 p)
				{
					var i = Mathf.Clamp(Mathf.RoundToInt((sMin + Mathf.Repeat(p.x - sMin, RingSpace.Circumference) - sMin) / Step), 0, ns - 1);
					var j = Mathf.Clamp(Mathf.RoundToInt((p.y + RingSpace.HalfWidth) / Step), 0, na - 1);
					return i * na + j;
				}

				var start = Node(from);
				var goal = Node(new Vector2(toS, to.y));
				open[start] = open[goal] = true;
				var cost = new float[count];
				var came = new int[count];
				for (var k = 0; k < count; k++) cost[k] = float.MaxValue;
				cost[start] = 0;
				came[start] = -1;
				var heap = new Heap();
				var gi = goal / na;
				var gj = goal % na;
				heap.Push(start, 0);
				var done = new bool[count];
				while (heap.Count > 0)
				{
					var k = heap.Pop();
					if (done[k]) continue;
					done[k] = true;
					if (k == goal) break;
					var i = k / na;
					var j = k % na;
					for (var di = -1; di <= 1; di++)
					{
						for (var dj = -1; dj <= 1; dj++)
						{
							if (di == 0 && dj == 0) continue;
							var ni = i + di;
							var nj = j + dj;
							if (ni < 0 || ni >= ns || nj < 0 || nj >= na) continue;
							var nk = ni * na + nj;
							if (!open[nk] || done[nk]) continue;
							var run = Step * (di != 0 && dj != 0 ? 1.4142f : 1);
							var grade = Mathf.Abs(height[nk] - height[k]) / run;
							var step = run * (1 + wander * Mathf.PerlinNoise(S(ni) / 40 + noiseOffset, A(nj) / 40 + noiseOffset));
							if (grade > maxGrade) step += run * 25 * (grade / maxGrade - 1) * (grade / maxGrade);
							var c = cost[k] + step;
							if (c >= cost[nk]) continue;
							cost[nk] = c;
							came[nk] = k;
							var h = Step * Mathf.Sqrt((ni - gi) * (ni - gi) + (nj - gj) * (nj - gj));
							heap.Push(nk, c + h);
						}
					}
				}

				if (!done[goal]) return null;
				var path = new List<Vector2>();
				for (var k = goal; k >= 0; k = came[k]) path.Add(new Vector2(RingSpace.Wrap(S(k / na)), A(k % na)));
				path.Reverse();
				path[0] = new Vector2(RingSpace.Wrap(from.x), from.y);
				path[^1] = new Vector2(RingSpace.Wrap(to.x), to.y);

				// Unwrap, smooth, wrap
				for (var k = 1; k < path.Count; k++) path[k] = new Vector2(path[k - 1].x + RingSpace.Delta(path[k - 1].x, path[k].x), path[k].y);
				path = Builder.Smooth(path);
				return path.Where((p, k) => !thin || k % 2 == 0 || k == path.Count - 1).Select(p => new Vector2(RingSpace.Wrap(p.x), p.y)).ToList();
			}

			private class Heap
			{
				private readonly List<(int node, float key)> _items = new();
				public int Count => _items.Count;

				public void Push(int node, float key)
				{
					_items.Add((node, key));
					var c = _items.Count - 1;
					while (c > 0)
					{
						var p = (c - 1) / 2;
						if (_items[p].key <= _items[c].key) break;
						(_items[p], _items[c]) = (_items[c], _items[p]);
						c = p;
					}
				}

				public int Pop()
				{
					var top = _items[0].node;
					_items[0] = _items[^1];
					_items.RemoveAt(_items.Count - 1);
					var c = 0;
					while (true)
					{
						var l = c * 2 + 1;
						var r = l + 1;
						var m = c;
						if (l < _items.Count && _items[l].key < _items[m].key) m = l;
						if (r < _items.Count && _items[r].key < _items[m].key) m = r;
						if (m == c) break;
						(_items[m], _items[c]) = (_items[c], _items[m]);
						c = m;
					}

					return top;
				}
			}
		}
	}
}
