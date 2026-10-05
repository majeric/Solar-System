using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Kind = FairWeather.Props.Kind;
using Random = System.Random;
using Use = FairWeather.LandUse.Use;
using Way = FairWeather.Networks.Kind;

namespace FairWeather.Generation
{
	/// Level 7: the small things of daily life. Lamps along the ways (close together in the cities, far apart in
	/// the country); benches on the promenade facing the canal, round the lakes and parks and on the walkways, with
	/// bins beside some; fingerposts where the trails begin and end; boats moored along the city quays and at the
	/// boathouses' jetties, sailing boats out on the lakes; and the falls' water down the mountains' gullies.
	/// Writes props.json; the town's builder makes them with the buildings.
	public class PropNode : GenNode
	{
		public override string Id => "Props.Street";
		public override int Level => 7;
		public override string Description => "Lamps, benches, bins, fingerposts, boats, the falls' water";
		public override string[] Inputs => new[] { "Networks.Routes", "Buildings.Shapes", "Terrain.Height" };

		public const string JsonPath = GenStore.Root + "/props.json";

		public override string Fingerprint(GenContext context) => context.Plan.seed + JsonUtility.ToJson(context.Settings.props);

		public override void Run(GenContext context, GenScope scope)
		{
			LandUse land = LandUseNode.Load() ?? throw new InvalidOperationException("Run Macro.LandUse first");
			Networks networks = NetworkNode.Load() ?? throw new InvalidOperationException("Run Networks.Routes first");
			GenerationSettings.PropSettings set = context.Settings.props;
			RingGrid height = context.Store.Grid("height");
			RingGrid water = context.Store.Grid("water");
			RingGrid built = context.Store.Grid(BuildingNode.BuiltGrid);
			RingGrid clear = context.Store.Grid(NetworkNode.ClearGrid);
			CellLookup cells = new CellLookup(land);
			Random rng = new Random(context.Seed(Id, "props"));
			Props result = new Props();
			Use UseAt(float s, float a) => land.cells[cells.Nearest(s, a)].use;
			bool Wet(float s, float a) => water.Sample(s, a) > 0.02f;

			void Add(Kind kind, float s, float a, float yaw, bool check = true)
			{
				if (check && (Wet(s, a) || built.Sample(s, a) > 0.2f || Mathf.Abs(a) > RingSpace.HalfWidth - 1))
				{
					return;
				}
				result.props.Add(new Props.Prop { kind = kind, s = RingSpace.Wrap(s), a = a, h = height.Sample(s, a), yaw = yaw, seed = rng.Next() });
			}

			// ---- along the ways: lamps (alternating sides), benches and bins on the walkways and paths
			foreach (Networks.Route route in networks.routes.Where(r => !r.elevated))
			{
				Vector3 mid = route.points[route.points.Count / 2];
				Use use = UseAt(mid.x, mid.y);
				float lampSpacing = route.kind switch
				{
					Way.MainStreet or Way.Street or Way.Walkway or Way.Close => use == Use.City ? set.cityLamps : set.suburbLamps,
					Way.Lane or Way.PadRoad => set.laneLamps,
					Way.Path when use is Use.Parkland or Use.Lake || route.name.EndsWith("Shore Path") => set.parkLamps,
					_ => 0f,
				};
				float benchSpacing = route.kind switch
				{
					Way.Walkway => set.walkBenches,
					Way.Path when use is Use.Parkland or Use.Lake || route.name.EndsWith("Shore Path") || route.name.EndsWith(" Trail") => set.parkBenches,
					_ => 0f,
				};

				Along(route, lampSpacing, (s, a, dir, k) =>
				{
					int side = k % 2 == 0 ? 1 : -1;
					Vector2 across = new Vector2(-dir.y, dir.x) * side;
					Vector2 p = new Vector2(s, a) + across * (route.width / 2 + 0.8f);
					if (clear.Sample(p.x, p.y) > 0.3f)
					{
						Add(Kind.Lamp, p.x, p.y, Yaw(-across));
					}
				});

				Along(route, benchSpacing, (s, a, dir, k) =>
				{
					int side = (k * 7 + 3) % 3 == 0 ? -1 : 1;
					Vector2 across = new Vector2(-dir.y, dir.x) * side;
					Vector2 p = new Vector2(s, a) + across * (route.width / 2 + 1.2f);
					if (clear.Sample(p.x, p.y) < 0.6f)
					{
						return;
					}
					Add(Kind.Bench, p.x, p.y, Yaw(-across));
					if (k % 3 == 0)
					{
						Add(Kind.Bin, p.x + dir.x * 1.6f, p.y + dir.y * 1.6f, Yaw(-across));
					}
				});

				// Fingerposts where each trail begins and ends
				if (route.kind == Way.Path && !route.loop)
				{
					foreach (Vector3 end in new[] { route.points[0], route.points[^1] })
					{
						Add(Kind.Fingerpost, end.x, end.y + 2.2f * Mathf.Sign(end.y), (float)rng.NextDouble() * 360);
					}
				}
			}

			// ---- café tables round the station squares' fountains and in the city gardens
			Parcels plots = ParcelNode.Load();
			if (plots != null)
			{
				foreach (Parcels.Parcel p in plots.parcels.Where(p => p.kind is Parcels.Kind.StationSquare or Parcels.Kind.CityGarden))
				{
					int count = p.kind == Parcels.Kind.StationSquare ? 8 : 4;
					for (int k = 0; k < count; k++)
					{
						float angle = 2 * Mathf.PI * k / count + (float)rng.NextDouble() * 0.3f;
						float r = Mathf.Min(p.halfLength, p.halfDepth) * (0.45f + 0.3f * (float)rng.NextDouble());
						Vector2 q = p.Point(Mathf.Cos(angle) * r, Mathf.Sin(angle) * r * 0.8f);
						Add(Kind.CafeTable, q.x, q.y, (float)rng.NextDouble() * 360);
					}
				}
			}

			// ---- kiosk pods and sweeping canopies (after the reference): two pods and a canopy in each station
			// square, a pod in each city garden, pods along the city promenades
			if (plots != null)
			{
				foreach (Parcels.Parcel p in plots.parcels)
				{
					if (p.kind == Parcels.Kind.StationSquare)
					{
						foreach (int x in new[] { -1, 1 })
						{
							Vector2 q = p.Point(x * (p.halfLength - 7), -p.halfDepth + 7);
							Add(Kind.Pod, q.x, q.y, p.yaw);
						}

						Vector2 c = p.Point(0, -p.halfDepth + 6);
						Add(Kind.Canopy, c.x, c.y, p.yaw);
					}
					else if (p.kind == Parcels.Kind.CityGarden && p.halfLength > 8)
					{
						Vector2 q = p.Point(p.halfLength - 4, -p.halfDepth + 4);
						Add(Kind.Pod, q.x, q.y, p.yaw);
					}
				}
			}

			foreach (int side in new[] { 1, -1 })
			{
				for (float s = 40f; s < RingSpace.Circumference; s += set.promenadePods)
				{
					float a = side * (RingSpace.PathOuter + 6);
					if (UseAt(s, side * 70) != Use.City || clear.Sample(s, a) < 2)
					{
						continue;
					}
					Add(Kind.Pod, s, a, side > 0 ? 180 : 0);
				}
			}

			// ---- shuttle stops along the promenades and avenues; picnic tables in the parks and weekend woods
			foreach (Networks.Route route in networks.routes.Where(r => r.kind == Way.MainStreet))
			{
				Along(route, set.shuttleStops, (s, a, dir, k) =>
				{
					Vector2 across = new Vector2(-dir.y, dir.x) * (k % 2 == 0 ? 1 : -1);
					Vector2 p = new Vector2(s, a) + across * (route.width / 2 + 2.2f);
					if (clear.Sample(p.x, p.y) > 0.8f)
					{
						Add(Kind.ShuttleStop, p.x, p.y, Yaw(-across));
					}
				});
			}

			foreach (Networks.Route route in networks.routes.Where(r => r.kind == Way.Path && (r.name.EndsWith(" Circuit") || r.name.EndsWith(" Trail") || r.name.EndsWith("Shore Path"))))
			{
				Along(route, set.picnicTables, (s, a, dir, k) =>
				{
					Vector2 across = new Vector2(-dir.y, dir.x) * (k % 2 == 0 ? 1 : -1);
					Vector2 p = new Vector2(s, a) + across * (route.width / 2 + 4);
					if (clear.Sample(p.x, p.y) > 2)
					{
						Add(Kind.PicnicTable, p.x, p.y, Yaw(-across) + 90);
					}
				});
			}

			// ---- clipped hedges along both sides of the town paths (the reference's lawns and hedge rows), with gaps
			// where lamps, trees, crossings and doors need them
			foreach (Networks.Route route in networks.routes.Where(r => !r.elevated && r.kind is Way.MainStreet or Way.Street or Way.Walkway))
			{
				Vector3 mid = route.points[route.points.Count / 2];
				if (UseAt(mid.x, mid.y) is not (Use.City or Use.Suburb))
				{
					continue;
				}
				Along(route, set.hedgeSpacing, (s, a, dir, k) =>
				{
					if (k % 4 == 3)
					{
						return;
					}
					foreach (int side in new[] { 1, -1 })
					{
						Vector2 across = new Vector2(-dir.y, dir.x) * side;
						Vector2 p = new Vector2(s, a) + across * (route.width / 2 + 1.6f);
						if (clear.Sample(p.x, p.y) < 1.2f || built.Sample(p.x, p.y) > 0.2f)
						{
							continue;
						}
						Add(Kind.Hedge, p.x, p.y, Yaw(across));
					}
				});
			}

			// ---- the promenade: benches facing the canal, planters between them, in the cities and suburbs
			foreach (int side in new[] { 1, -1 })
			{
				for (float s = 0f; s < RingSpace.Circumference; s += set.promenadeBenches)
				{
					float a = side * (RingSpace.PathOuter - 2.5f);
					Use use = UseAt(s, side * 70);
					if (use is not (Use.City or Use.Suburb or Use.Parkland))
					{
						continue;
					}
					if (networks.routes.Any(r => r.elevated && r.kind is Way.Footbridge or Way.StationBridge && r.points.Any(p => Mathf.Abs(RingSpace.Delta(p.x, s)) < 5 && Mathf.Abs(p.y - a) < 8)))
					{
						continue;
					}
					Add(Kind.Bench, s, a, side > 0 ? 180 : 0, false);
					if (use == Use.City)
					{
						Add(Kind.Planter, s + set.promenadeBenches / 2, a, 0, false);
					}
				}
			}

			// ---- boats: moored along the city and suburb quays; at the boathouses; sailing on the lakes
			List<float> crossings = networks.routes.Where(r => r.kind is Way.Footbridge or Way.StationDeck).Select(r => r.points[r.points.Count / 2].x).ToList();
			crossings.AddRange(networks.arches);
			foreach (int side in new[] { 1, -1 })
			{
				for (float s = 0f; s < RingSpace.Circumference; s += (float)(set.mooringSpacing.x + rng.NextDouble() * (set.mooringSpacing.y - set.mooringSpacing.x)))
				{
					if (UseAt(s, side * 60) is not (Use.City or Use.Suburb))
					{
						continue;
					}
					if (crossings.Any(c => Mathf.Abs(RingSpace.Delta(c, s)) < 14))
					{
						continue;
					}
					Kind kind = rng.NextDouble() < set.sailShare ? Kind.Sailboat : Kind.Rowboat;
					result.props.Add(new Props.Prop { kind = kind, s = s, a = side * (RingSpace.CanalHalfWidth - 3.2f), h = RingSpace.WaterLevel, yaw = rng.Next(2) * 180, seed = rng.Next() });
				}
			}

			Buildings buildings = JsonUtility.FromJson<Buildings>(File.ReadAllText(BuildingNode.JsonPath));
			foreach (Buildings.Building b in buildings.buildings.Where(b => b.form == Buildings.Form.Boathouse))
			{
				float yaw = b.yaw * Mathf.Deg2Rad;
				Vector2 along = new Vector2(Mathf.Cos(yaw), Mathf.Sin(yaw));
				Vector2 front = new Vector2(-Mathf.Sin(yaw), Mathf.Cos(yaw));
				foreach (float x in new[] { -3.2f, 3.2f })
				{
					Vector2 p = new Vector2(b.s, b.a) + front * (b.depth / 2 + b.jetty * 0.6f) + along * x;
					if (!Wet(p.x, p.y))
					{
						continue;
					}
					result.props.Add(new Props.Prop { kind = Kind.Rowboat, s = RingSpace.Wrap(p.x), a = p.y, h = RingSpace.WaterLevel, yaw = b.yaw + 90, seed = rng.Next() });
				}
			}

			foreach (LandUse.Place lake in land.lakes)
			{
				for (int k = 0; k < set.sailsPerLake; k++)
				{
					float angle = (float)rng.NextDouble() * Mathf.PI * 2;
					float r = lake.radius * (0.2f + 0.4f * (float)rng.NextDouble());
					float s = lake.s + Mathf.Cos(angle) * r * lake.stretch;
					float a = lake.a + Mathf.Sin(angle) * r;
					if (water.Sample(s, a) < 1.2f)
					{
						continue;
					}
					result.props.Add(new Props.Prop { kind = Kind.Sailboat, s = RingSpace.Wrap(s), a = a, h = RingSpace.WaterLevel, yaw = (float)rng.NextDouble() * 360, seed = rng.Next() });
				}
			}

			// ---- the falls: a ribbon of water down the gully, just above the ground
			foreach (LandUse.Fall fall in land.falls)
			{
				Props.Fall stream = new Props.Fall { name = land.peaks[fall.peak].name.Split(' ').First(w => w != "Mount") + " Falls", width = set.fallWidth };
				float ds = RingSpace.Delta(fall.topS, fall.bottomS);
				for (float t = 0f; t <= 1.001f; t += 0.04f)
				{
					float s = fall.topS + ds * t;
					float a = Mathf.Lerp(fall.topA, fall.bottomA, t);
					stream.points.Add(new Vector3(s, a, Mathf.Max(height.Sample(s, a), RingSpace.WaterLevel) + 0.25f));
				}

				result.falls.Add(stream);
			}

			File.WriteAllText(JsonPath, result.ToJson());
			AssetDatabase.ImportAsset(JsonPath, ImportAssetOptions.ForceUpdate);
			TownSetup();
			IEnumerable<string> counts = result.props.GroupBy(p => p.kind).OrderBy(g => g.Key).Select(g => $"{g.Count()} {g.Key}");
			context.Log.Add($"{result.props.Count} props ({string.Join(", ", counts)}), {result.falls.Count} falls");
		}

		private static float Yaw(Vector2 front) => Mathf.Atan2(front.y, front.x) * Mathf.Rad2Deg - 90;

		/// Calls back every so far along a route with the point, its direction and a running count
		private static void Along(Networks.Route route, float spacing, Action<float, float, Vector2, int> at)
		{
			if (spacing <= 0)
			{
				return;
			}
			float travelled = spacing / 2;
			float total = 0f;
			int count = 0;
			int n = route.loop ? route.points.Count + 1 : route.points.Count;
			for (int k = 1; k < n; k++)
			{
				Vector3 p0 = route.points[k - 1];
				Vector3 p1 = route.points[k % route.points.Count];
				Vector2 step = new Vector2(RingSpace.Delta(p0.x, p1.x), p1.y - p0.y);
				float length = step.magnitude;
				if (length < 0.01f)
				{
					continue;
				}
				while (travelled < total + length)
				{
					float t = (travelled - total) / length;
					at(p0.x + step.x * t, p0.y + step.y * t, step / length, count++);
					travelled += spacing;
				}

				total += length;
			}
		}

		/// Points the town's builder at the props too
		private static void TownSetup()
		{
			TextAsset props = AssetDatabase.LoadAssetAtPath<TextAsset>(JsonPath);
			GameObject root = PrefabUtility.LoadPrefabContents(TerrainSurfaceNode.PrefabPath);
			try
			{
				FairWeatherTown town = root.GetComponentInChildren<FairWeatherTown>();
				if (town && town.props != props)
				{
					town.props = props;
					PrefabUtility.SaveAsPrefabAsset(root, TerrainSurfaceNode.PrefabPath);
				}
			}
			finally
			{
				PrefabUtility.UnloadPrefabContents(root);
			}

			foreach (FairWeatherTown town in UnityEngine.Object.FindObjectsByType<FairWeatherTown>(FindObjectsSortMode.None))
			{
				town.props = props;
				town.Build();
			}
		}
	}
}
