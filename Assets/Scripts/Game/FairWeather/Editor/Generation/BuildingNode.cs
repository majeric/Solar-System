using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Form = FairWeather.Buildings.Form;
using Kind = FairWeather.Parcels.Kind;
using Random = System.Random;

namespace FairWeather.Generation
{
	/// Level 5: the buildings on the plots, by use. Chooses each one's form and size (floors by where it stands:
	/// taller against the wall, lower by the canal; domes on drums; a needle per city), the ground it stands on, and
	/// a bridge to the skywalk where one passes. The shapes themselves come from the building grammar (TownGrammar)
	/// when the scene loads. Writes buildings.json and the built grid (footprints, for the ecology).
	public class BuildingNode : GenNode
	{
		public override string Id => "Buildings.Shapes";
		public override int Level => 5;
		public override string Description => "Buildings by plot: towers, domes, needles, blocks, villas, farms, huts, hangars";
		public override string[] Inputs => new[] { "Parcels.Plots", "Terrain.Height", "Networks.Routes" };

		public const string JsonPath = GenStore.Root + "/buildings.json";
		public const string BuiltGrid = "built";
		private const int Layer = 10;

		public override string Fingerprint(GenContext context) => context.Plan.seed + JsonUtility.ToJson(context.Settings.buildings);

		public override void Run(GenContext context, GenScope scope)
		{
			Parcels parcels = ParcelNode.Load() ?? throw new InvalidOperationException("Run Parcels.Plots first");
			Networks networks = NetworkNode.Load();
			RingGrid height = context.Store.Grid("height");
			GenerationSettings.BuildingSettings settings = context.Settings.buildings;
			Buildings result = new Buildings();
			LandUse land = LandUseNode.Load();
			foreach (Parcels.Parcel parcel in parcels.parcels)
			{
				Random rng = new Random(context.Seed(Id, "parcel" + parcel.id));
				float core = Core(land, parcel, settings);
				foreach (Buildings.Building building in Design(parcel, rng, settings, core))
				{
					building.parcel = parcel.id;
					building.seed = rng.Next();
					Ground(building, height);
					if (parcel.skywalk && networks != null)
					{
						Link(building, parcel, networks);
					}
					result.buildings.Add(building);
				}
			}

			Assign(result, parcels, settings);

			// Run the grammar once here to learn where plants belong on each building, and where its doors are
			List<(Vector4 door, Buildings.Building building)> doors = new List<(Vector4 door, Buildings.Building building)>();
			foreach (Buildings.Building building in result.buildings)
			{
				TownGrammar grammar = new TownGrammar(new MeshKit());
				grammar.Build(building);
				result.plantings.AddRange(grammar.Plantings);
				doors.AddRange(grammar.Doors.Select(d => (d, building)));
			}

			if (networks != null)
			{
				DoorPaths(result, doors, networks, height);
			}

			File.WriteAllText(JsonPath, result.ToJson());
			AssetDatabase.ImportAsset(JsonPath, ImportAssetOptions.ForceUpdate);
			Rasterise(context, result);
			Ensure();
			IEnumerable<string> counts = result.buildings.GroupBy(b => b.form).OrderBy(g => g.Key).Select(g => $"{g.Count()} {g.Key}");
			context.Log.Add($"{result.buildings.Count} buildings ({string.Join(", ", counts)})");
			context.Log.Add($"{result.plantings.Count} planting spots on buildings");
			context.Log.Add("census: " + string.Join("; ", result.census.Select(c => $"{c.town} {c.residents:N0} residents, {c.jobs:N0} jobs (planned {c.planned:N0})")));
		}

		private static float Range(Random rng, float a, float b) => a + (float)rng.NextDouble() * (b - a);
		private static float Range(Random rng, Vector2 r) => Range(rng, r.x, r.y);

		private static Buildings.Building On(Parcels.Parcel p, Form form, float x, float y, float length, float depth, float yawTurn = 0) => new()
		{
			form = form,
			s = p.Point(x, y).x,
			a = p.Point(x, y).y,
			yaw = p.yaw + yawTurn,
			length = length,
			depth = depth,
		};

		/// How close a plot is to its city's heart (1 at the station, falling to 0 at the city's edge): the core is
		/// tallest and densest, the edges step down to mid-rise and gardens
		public static float Core(LandUse land, Parcels.Parcel p, GenerationSettings.BuildingSettings set)
		{
			LandUse.Cell cell = land.cells[p.cell];
			if (cell.city < 0)
			{
				return 0;
			}
			float station = land.cities[cell.city].s;
			return 1 - Mathf.Clamp01(Mathf.Abs(RingSpace.Delta(station, p.s)) / set.coreReach);
		}

		/// What stands on a plot
		private static IEnumerable<Buildings.Building> Design(Parcels.Parcel p, Random rng, GenerationSettings.BuildingSettings set, float core)
		{
			float taper = Mathf.Lerp(set.edgeHeight, 1, core);
			float length = p.halfLength * 2;
			float depth = p.halfDepth * 2;
			bool wallSide = Mathf.Abs(p.a) > 115;
			Buildings.Building b;
			switch (p.kind)
			{
				case Kind.TerracedTower:
					b = On(p, Form.TerracedTower, 0, 0, length - 3, depth - 3);
					b.floors = Mathf.Max(4, Mathf.RoundToInt(Range(rng, wallSide ? set.wallSideFloors : set.canalSideFloors) * taper));
					yield return b;
					break;
				case Kind.GlassTower:
					b = On(p, Form.GlassTower, 0, 0, length - 3, depth - 3);
					b.floors = Mathf.Max(5, Mathf.RoundToInt(Range(rng, wallSide ? set.wallSideFloors : set.canalSideFloors) * 1.1f * taper));
					yield return b;
					break;
				case Kind.NeedleTower:
					b = On(p, Form.Needle, 0, 0, 14, 14);
					b.height = Range(rng, set.needleHeight);
					yield return b;
					break;
				case Kind.Dome:
					b = On(p, Form.Dome, 0, 0, length - 4, length - 4);
					b.floors = rng.Next(1, 3);
					yield return b;
					break;
				case Kind.MidRise:
					b = On(p, Form.MidRise, 0, 0, length - 2, Mathf.Min(depth - 4, 14));
					b.floors = rng.Next(set.midRiseFloors.x, set.midRiseFloors.y + 1);
					b.curve = Range(rng, -1, 1) * Mathf.Min(depth - b.depth - 1, 7);
					yield return b;
					break;
				case Kind.CityGarden:
				case Kind.StationSquare:
					if (p.kind == Kind.StationSquare || rng.NextDouble() < 0.5)
					{
						yield return On(p, Form.Fountain, 0, p.kind == Kind.StationSquare ? -4 : 0, 9, 9);
					}

					break;
				case Kind.Villa:
				{
					float l = length * Range(rng, 0.5f, 0.68f);
					float d = depth * Range(rng, 0.45f, 0.6f);
					b = On(p, Form.Villa, Range(rng, -1, 1) * (length - l) / 3, p.halfDepth - d / 2 - set.frontGarden, l, d);
					b.floors = rng.Next(2, 4);
					yield return b;
					break;
				}
				case Kind.Terrace:
				{
					float d = Mathf.Min(depth - 5, Range(rng, 9, 11));
					b = On(p, Form.TerraceRow, 0, p.halfDepth - d / 2 - 2, length - 1, d);
					b.floors = rng.Next(2, 4);
					b.units = p.units;
					yield return b;
					break;
				}
				case Kind.Crescent:
					b = On(p, Form.Crescent, 0, 0, length, 10);
					b.floors = 3;
					b.curve = -Mathf.Min(depth - 11, 6);
					b.units = p.units;
					yield return b;
					break;
				case Kind.Homestead:
				{
					b = On(p, Form.Farmhouse, -p.halfLength + 8, p.halfDepth - 7, 12, 8);
					yield return b;
					yield return On(p, Form.Barn, p.halfLength - 9, -p.halfDepth + 7, 16, 10, 90);
					if (rng.NextDouble() < 0.6)
					{
						yield return On(p, Form.Shed, -p.halfLength + 5, -p.halfDepth + 4, 6, 4);
					}
					break;
				}
				case Kind.Farmyard:
				{
					yield return On(p, Form.Barn, -p.halfLength + 11, -p.halfDepth + 7.5f, 20, 12);
					Buildings.Building silo = On(p, Form.Silo, p.halfLength - 5, -p.halfDepth + 5, 6, 6);
					silo.height = Range(rng, 10, 14);
					yield return silo;
					if (rng.NextDouble() < 0.7)
					{
						Buildings.Building second = On(p, Form.Silo, p.halfLength - 12, -p.halfDepth + 5, 6, 6);
						second.height = silo.height * Range(rng, 0.8f, 1);
						yield return second;
					}

					yield return On(p, Form.Greenhouse, 0, p.halfDepth - 6, Mathf.Min(length - 6, 20), 8);
					break;
				}
				case Kind.Boathouse:
					b = On(p, Form.Boathouse, 0, -1, 9, 7);
					b.jetty = Range(rng, 10, 16);
					yield return b;
					break;
				case Kind.Pavilion:
					yield return On(p, Form.Pavilion, 0, 0, 10, 10);
					break;
				case Kind.PicnicShelter:
					yield return On(p, Form.Shelter, 0, 0, 6, 4);
					break;
				case Kind.SummitHut:
					yield return On(p, Form.SummitHut, 0, 0, 6, 5);
					break;
				case Kind.Hangar:
					b = On(p, Form.Hangar, 0, 0, length - 4, depth - 2);
					b.height = Range(rng, 10, 13);
					yield return b;
					break;
				case Kind.Depot:
					yield return On(p, Form.Depot, 0, 0, length - 4, depth - 4);
					break;
				case Kind.Terminal:
					b = On(p, Form.Terminal, 0, 0, length - 6, depth - 8);
					b.floors = 2;
					yield return b;
					break;
				case Kind.Civic:
					b = On(p, Form.CivicHall, 0, -2, length - 4, depth - 6);
					b.floors = 2;
					yield return b;
					break;
				case Kind.School:
					yield return On(p, Form.School, 0, 0, length - 4, depth - 4);
					break;
				case Kind.SportsField:
					yield return On(p, Form.Stand, 0, 0, length, depth);
					break;
				case Kind.Sculpture:
					yield return On(p, Form.Sculpture, 0, 0, length - 2, length - 2);
					break;
				case Kind.GreenhouseComplex:
				{
					for (int k = 0; k < 3; k++)
					{
						yield return On(p, Form.Greenhouse, -p.halfLength + 10, -p.halfDepth + 5 + k * 10, 18, 7.5f);
					}
					yield return On(p, Form.Lab, p.halfLength - 10, 2, 16, 9);
					Buildings.Building silo = On(p, Form.Silo, p.halfLength - 5, -p.halfDepth + 5, 6, 6);
					silo.height = Range(rng, 9, 12);
					yield return silo;
					break;
				}
				case Kind.Lookout:
					b = On(p, Form.Lookout, 0, 0, length, length);
					b.height = Range(rng, 14, 19);
					yield return b;
					break;
				case Kind.Observatory:
					yield return On(p, Form.Observatory, 0, 0, length - 4, length - 4);
					break;
				case Kind.Playground:
					yield return On(p, Form.Playground, 0, 0, length - 2, depth - 2);
					break;
				case Kind.Hatch:
					yield return On(p, Form.Hatch, 0, 0, length - 1, length - 1);
					break;
				case Kind.Processor:
					yield return On(p, Form.Processor, 0, 0, length - 4, length - 4);
					break;
				case Kind.Vent:
					yield return On(p, Form.Vent, 0, 0, length - 2, depth - 1);
					break;
				case Kind.TransitEntrance:
					yield return On(p, Form.TransitEntrance, 0, 0, length, depth);
					break;
				case Kind.Pylon:
					yield return On(p, Form.Pylon, 0, 0, length, depth);
					break;
				case Kind.Monitor:
					yield return On(p, Form.Monitor, 0, 0, 2, 2);
					break;
			}
		}

		/// What each building is for, town by town. Houses are homes, farms and hangars workplaces. In the city,
		/// glass towers and domes are offices and halls; terraced towers become flats (the wall side first, their
		/// terraces balconies and gardens) and mid-rise blocks shops with flats above, until the town's planned
		/// people have homes, keeping at least a job's worth of workplace for every working person. Then counts
		/// the people and jobs the town actually has.
		private static void Assign(Buildings result, Parcels parcels, GenerationSettings.BuildingSettings set)
		{
			LandUse land = LandUseNode.Load();
			int CityOf(Buildings.Building b) => land.cells[parcels.parcels[b.parcel].cell].city;
			foreach (Buildings.Building b in result.buildings)
			{
				b.purpose = b.form switch
				{
					Form.Villa or Form.TerraceRow or Form.Crescent or Form.Farmhouse => Buildings.Purpose.Homes,
					Form.TerracedTower or Form.GlassTower or Form.Dome or Form.MidRise or Form.Barn or Form.Greenhouse
						or Form.Hangar or Form.Depot or Form.Terminal or Form.Needle or Form.Boathouse
						or Form.CivicHall or Form.School or Form.Lab or Form.Observatory => Buildings.Purpose.Work,
					_ => Buildings.Purpose.None,
				};
			}

			for (int k = 0; k < land.cities.Count; k++)
			{
				LandUse.City city = land.cities[k];
				List<Buildings.Building> mine = result.buildings.Where(b => CityOf(b) == k).ToList();
				float Residents() => mine.Sum(b => b.purpose switch
				{
					Buildings.Purpose.Homes => b.FloorArea,
					Buildings.Purpose.Mixed => b.FloorArea * (b.floors - 1) / b.floors,
					_ => 0,
				}) / set.homeArea;
				float Jobs() => mine.Sum(b => b.purpose switch
				{
					Buildings.Purpose.Work => b.FloorArea,
					Buildings.Purpose.Mixed => b.FloorArea / b.floors,
					_ => 0,
				}) / set.jobArea;

				List<Buildings.Building> candidates = mine.Where(b => b.form == Form.TerracedTower).OrderByDescending(b => Mathf.Abs(b.a))
					.Concat(mine.Where(b => b.form == Form.MidRise)).ToList();
				foreach (Buildings.Building b in candidates)
				{
					if (Residents() >= city.population)
					{
						break;
					}
					Buildings.Purpose before = b.purpose;
					b.purpose = b.form == Form.MidRise ? Buildings.Purpose.Mixed : Buildings.Purpose.Homes;
					if (Jobs() < Residents() * set.workingShare)
					{
						b.purpose = before;
						break;
					}
				}

				result.census.Add(new Buildings.Census { town = city.name, planned = city.population, residents = Residents(), jobs = Jobs() });
			}
		}

		/// The floor a building stands on: the highest ground under it; its plinth reaches down to the lowest
		private static void Ground(Buildings.Building b, RingGrid height)
		{
			float yaw = b.yaw * Mathf.Deg2Rad;
			Vector2 along = new Vector2(Mathf.Cos(yaw), Mathf.Sin(yaw));
			Vector2 front = new Vector2(-Mathf.Sin(yaw), Mathf.Cos(yaw));
			float max = float.MinValue, min = float.MaxValue;
			for (int i = -2; i <= 2; i++)
			{
				for (int j = -2; j <= 2; j++)
				{
					Vector2 p = along * (b.length / 2 * i / 2) + front * (b.depth / 2 * j / 2);
					float h = height.Sample(b.s + p.x, b.a + p.y);
					max = Mathf.Max(max, h);
					min = Mathf.Min(min, h);
				}
			}

			// Boathouses stand at the shore, not on the hill behind
			if (b.form == Form.Boathouse)
			{
				max = Mathf.Max(height.Sample(b.s, b.a), RingSpace.WaterLevel + 0.9f);
			}
			b.ground = max;
			b.plinth = min;
		}

		/// A bridge across from the building's face to the skywalk, if the building rises above the skywalk
		private static void Link(Buildings.Building b, Parcels.Parcel p, Networks networks)
		{
			float top = b.form switch
			{
				Form.Dome => (b.floors * Buildings.FloorHeight) + b.length * 0.35f,
				_ => b.floors * Buildings.FloorHeight,
			};

			Vector3 sky = networks.routes.Where(r => r.kind == Networks.Kind.Skywalk && !r.stairs)
				.SelectMany(r => r.points).OrderBy(q => RingSpace.Distance(q.x, q.y, p.skywalkAt.x, p.skywalkAt.y)).FirstOrDefault();
			if (sky == default || b.ground + top < sky.z + 3)
			{
				return;
			}

			Vector2 dir = new Vector2(RingSpace.Delta(b.s, p.skywalkAt.x), p.skywalkAt.y - b.a);
			float distance = dir.magnitude;
			if (distance < 1)
			{
				return;
			}
			dir /= distance;
			float yaw = b.yaw * Mathf.Deg2Rad;
			float dx = Mathf.Abs(Vector2.Dot(dir, new Vector2(Mathf.Cos(yaw), Mathf.Sin(yaw))));
			float dy = Mathf.Abs(Vector2.Dot(dir, new Vector2(-Mathf.Sin(yaw), Mathf.Cos(yaw))));
			float edge = b.form == Form.Dome ? b.length / 2 : Mathf.Min(b.length / 2 / Mathf.Max(dx, 1e-3f), b.depth / 2 / Mathf.Max(dy, 1e-3f));
			if (distance - edge < 1.5f || distance - edge > 16)
			{
				return;
			}
			b.link = true;
			b.linkFrom = new Vector2(RingSpace.Wrap(b.s + dir.x * (edge - 0.5f)), b.a + dir.y * (edge - 0.5f));
			b.linkTo = p.skywalkAt;
			b.linkHeight = sky.z;
		}

		/// A short path from each ground door out to the nearest street, walkway, lane, track or path, unless the door
		/// already opens onto one, the way is far off, or the path would cross another building
		private static void DoorPaths(Buildings result, List<(Vector4 door, Buildings.Building building)> doors, Networks networks, RingGrid height)
		{
			List<Networks.Route> ways = networks.routes.Where(r => !r.elevated && Networks.Paved(r.kind)).ToList();
			foreach ((Vector4 door, Buildings.Building owner) in doors)
			{
				Vector2 start = new Vector2(door.z, door.w);
				float best = float.MaxValue;
				Vector2 nearest = Vector2.zero;
				foreach (Networks.Route route in ways)
				{
					int count = route.loop ? route.points.Count : route.points.Count - 1;
					for (int k = 0; k < count; k++)
					{
						Vector3 p0 = route.points[k];
						Vector3 p1 = route.points[(k + 1) % route.points.Count];
						if (Mathf.Abs(RingSpace.Delta(p0.x, start.x)) > 400)
						{
							continue;
						}
						Vector2 seg = new Vector2(RingSpace.Delta(p0.x, p1.x), p1.y - p0.y);
						Vector2 rel = new Vector2(RingSpace.Delta(p0.x, start.x), start.y - p0.y);
						float t = seg.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector2.Dot(rel, seg) / seg.sqrMagnitude) : 0;
						float d = (rel - seg * t).magnitude - route.width / 2;
						if (d >= best)
						{
							continue;
						}
						best = d;
						nearest = new Vector2(start.x + RingSpace.Delta(start.x, p0.x + seg.x * t), p0.y + seg.y * t);
					}
				}

				if (best < 0.3f || best > 30)
				{
					continue;
				}
				Vector2 doorAt = new Vector2(start.x + RingSpace.Delta(start.x, door.x), door.y);
				if (Crosses(result, owner, start, nearest))
				{
					continue;
				}
				Networks.Route spur = new Networks.Route { kind = Networks.Kind.Path, name = "Door Path", width = 1.8f };
				foreach (Vector2 q in new[] { doorAt, start, nearest })
				{
					spur.points.Add(new Vector3(q.x, q.y, height.Sample(q.x, q.y)));
				}
				result.paths.Add(spur);
			}
		}

		/// Whether a straight path would pass through a building (other than the one it leaves)
		private static bool Crosses(Buildings result, Buildings.Building owner, Vector2 from, Vector2 to)
		{
			float length = new Vector2(RingSpace.Delta(from.x, to.x), to.y - from.y).magnitude;
			foreach (Buildings.Building b in result.buildings)
			{
				if (b == owner || Mathf.Abs(RingSpace.Delta(b.s, from.x)) > length + 60)
				{
					continue;
				}
				float yaw = b.yaw * Mathf.Deg2Rad;
				Vector2 along = new Vector2(Mathf.Cos(yaw), Mathf.Sin(yaw));
				Vector2 front = new Vector2(-Mathf.Sin(yaw), Mathf.Cos(yaw));
				for (float d = 0f; d <= length; d += 1)
				{
					float t = length > 0 ? d / length : 0;
					Vector2 rel = new Vector2(RingSpace.Delta(b.s, from.x + RingSpace.Delta(from.x, to.x) * t), Mathf.Lerp(from.y, to.y, t) - b.a);
					if (Mathf.Abs(Vector2.Dot(rel, along)) < b.length / 2 + 0.5f && Mathf.Abs(Vector2.Dot(rel, front)) < b.depth / 2 + 0.5f)
					{
						return true;
					}
				}
			}

			return false;
		}

		private static void Rasterise(GenContext context, Buildings buildings)
		{
			RingGrid grid = context.Store.Grid(BuiltGrid);
			for (int c = 0; c < RingSpace.Chunks; c++)
			{
				Array.Clear(grid.Chunk(c), 0, grid.Chunk(c).Length);
			}
			int total = RingSpace.Chunks * RingGrid.CellsAlong;
			foreach (Buildings.Building b in buildings.buildings)
			{
				float yaw = b.yaw * Mathf.Deg2Rad;
				Vector2 along = new Vector2(Mathf.Cos(yaw), Mathf.Sin(yaw));
				Vector2 front = new Vector2(-Mathf.Sin(yaw), Mathf.Cos(yaw));
				float hx = b.length / 2 + 1.5f;
				float hy = b.depth / 2 + 1.5f + b.jetty;
				float reach = Mathf.Sqrt(hx * hx + hy * hy);
				int gi0 = Mathf.FloorToInt((b.s - reach) / RingGrid.CellAlong);
				int gi1 = Mathf.CeilToInt((b.s + reach) / RingGrid.CellAlong);
				int j0 = Mathf.Max(0, Mathf.FloorToInt((b.a - reach + RingSpace.HalfWidth) / RingGrid.CellAcross));
				int j1 = Mathf.Min(RingGrid.VertsAcross - 1, Mathf.CeilToInt((b.a + reach + RingSpace.HalfWidth) / RingGrid.CellAcross));
				for (int gi = gi0; gi <= gi1; gi++)
				{
					int g = ((gi % total) + total) % total;
					int chunk = g / RingGrid.CellsAlong;
					int i = g % RingGrid.CellsAlong;
					float s = RingGrid.S(chunk, i);
					for (int j = j0; j <= j1; j++)
					{
						Vector2 d = new Vector2(RingSpace.Delta(b.s, s), RingGrid.A(j) - b.a);
						if (Mathf.Abs(Vector2.Dot(d, along)) > hx || Mathf.Abs(Vector2.Dot(d, front)) > hy)
						{
							continue;
						}
						grid.Set(chunk, i, j, 1);
						if (i == 0)
						{
							grid.Set((chunk + RingSpace.Chunks - 1) % RingSpace.Chunks, RingGrid.CellsAlong, j, 1);
						}
					}
				}
			}

			context.Store.SaveGrid(BuiltGrid);
		}

		/// The Town object in the Fair Weather prefab, pointing at the buildings (set up once), rebuilt where loaded
		private static void Ensure()
		{
			TextAsset buildings = AssetDatabase.LoadAssetAtPath<TextAsset>(JsonPath);
			TextAsset land = AssetDatabase.LoadAssetAtPath<TextAsset>(LandUseNode.JsonPath);
			Material material = StructuresSetup.Material();
			GameObject root = PrefabUtility.LoadPrefabContents(TerrainSurfaceNode.PrefabPath);
			try
			{
				Transform holder = root.transform.Find("Town");
				if (!holder)
				{
					holder = new GameObject("Town") { layer = Layer }.transform;
					holder.SetParent(root.transform, false);
				}

				FairWeatherTown town = holder.GetComponent<FairWeatherTown>() ?? holder.gameObject.AddComponent<FairWeatherTown>();
				if (town.buildings != buildings || town.material != material || town.landUse != land)
				{
					town.landUse = land;
					town.buildings = buildings;
					town.material = material;
					PrefabUtility.SaveAsPrefabAsset(root, TerrainSurfaceNode.PrefabPath);
				}
			}
			finally
			{
				PrefabUtility.UnloadPrefabContents(root);
			}

			foreach (FairWeatherTown town in UnityEngine.Object.FindObjectsByType<FairWeatherTown>(FindObjectsSortMode.None))
			{
				town.Build();
			}
		}
	}
}
