using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using Heliopause.GeometryNodes;
using Heliopause.GeometryNodes.Editor;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace HumbleAbode
{
	/// Plans Humble Abode's older ruins once, on purpose, from the planet's own heights (read on the GPU, in edit mode)
	/// into Assets/Resources/HumbleAbode/RuinPlans.json (RuinPlans): for each kind the best place on the whole planet
	/// clear of the settlements, the posts, the elevator and the other ruins (the viaduct: the deepest valley a
	/// 120-320 m bridge can cross; the lighthouse: the highest steep sea cliff; the gantry: the flattest open plain
	/// far from everything; the arcology: low hills), the ground under it read in its own frame for its graph, the
	/// ground the wild keeps clear, and where to stand to see it. Needs the settlements' plans; the wild map reads
	/// these, so bake that afterwards (Bake surface runs the whole chain in order).
	public static class RuinPlanBaker
	{
		public const string Output = "Assets/Resources/" + RuinPlans.ResourcePath + ".json";

		/// The candidates' spacing over the planet (m)
		public const float Spacing = 60;

		/// How far a ruin keeps from a settlement's patch, a post, the elevator's terrace and another ruin (m)
		public const float FromSettlements = 450, FromPosts = 350, FromElevator = 900, FromRuins = 1500;

		/// The materials the ruin graphs' slots use in the game: the landscape's dappled earth and plants
		private const string LandscapeEarth = "Assets/GeometryNodes/Landscape/Terrain/Landscape Earth.mat", LandscapePlants = "Assets/GeometryNodes/Landscape/Terrain/Landscape Plants.mat";

		/// Each kind's names, in the settlements' manner; the first unused one is taken
		private static readonly Dictionary<string, string[]> Names = new()
		{
			["Viaduct"] = new[] { "Harrowmere Viaduct", "Coldbeck Viaduct" },
			["Sea Lighthouse"] = new[] { "Cape Stillwater Light", "Gullsend Light" },
			["Launch Gantry"] = new[] { "Larkmoor Gantry" },
			["Arcology Frame"] = new[] { "Fernhallow Dome" },
			["Hill Castle"] = new[] { "Wrenscar Castle", "Kestrelmoor Castle" },
			["Step Pyramid"] = new[] { "Greenmantle Pyramid", "Mossglade Pyramid" },
			["Mountain Temple"] = new[] { "Snowcairn Temple", "Highcairn Temple" },
		};

		[MenuItem("Heliopause/Humble Abode/Plan ruins")]
		private static void BakeMenu()
		{
			if (EditorApplication.isPlaying)
			{
				Debug.LogWarning("Ruins: not while playing");
				return;
			}
			Debug.Log(Bake());
		}

		/// A height reader over the planet: radius (m) for each direction in the planet's frame
		private delegate float[] Reader(Vector3[] directions);

		/// Somewhere a ruin must keep away from: a direction and how far (m)
		private struct KeepOut
		{
			public Vector3 direction;
			public float metres;
			public string what;
		}

		/// Plans the ruins; returns the log
		public static string Bake()
		{
			if (!LandUseBaker.FindPlanet(out CelestialBodyShape shape, out CelestialBodyShading shading, out float radius))
			{
				return "Ruins: no " + LandUseBaker.BodyName + " with a shape";
			}
			LandUseMap.Forget();
			LandUseMap map = LandUseMap.Load();
			SettlementPlans.Reload();
			SettlementPlans settlements = SettlementPlans.Load();
			if (map == null || settlements == null || !settlements.Matches(map))
			{
				return "Ruins: plan the settlements first (Heliopause > Humble Abode > Plan settlements)";
			}

			Stopwatch watch = Stopwatch.StartNew();
			Reader heights = directions => LandUseBaker.ReadHeights(shape, directions, radius);
			float sea = radius;
			// The climate at a direction and a height above the sea (the castle, the pyramid and the temple choose by it)
			ClimateSettings climateSettings = new ClimateSettings { planetRadius = radius, iceLatitude = shading && shading.polarIce ? shading.iceLatitude : 91 };
			ClimateAt climate = (direction, above) => Climate.Sample(direction, above, -1, climateSettings);

			List<KeepOut> keep = new List<KeepOut>();
			foreach ((PatchFrame frame, Rect hole) in settlements.Footprints())
			{
				keep.Add(new KeepOut { direction = frame.Direction(hole.center.x, hole.center.y), metres = hole.size.magnitude / 2 + FromSettlements, what = "a settlement" });
			}
			foreach (LandUsePlace place in map.places)
			{
				if (place.kind is "post" or "elevator")
				{
					keep.Add(new KeepOut { direction = map.regions[place.centre].site.normalized, metres = place.kind == "post" ? FromPosts : FromElevator, what = place.name });
				}
			}
			if (shape.sites && shape.sites.TryGet(SpaceElevator.SiteName, out PlanetSite site))
			{
				keep.Add(new KeepOut { direction = site.direction.normalized, metres = site.needs.radius + site.needs.shoulder + FromElevator, what = "the elevator" });
			}

			// Every candidate on the planet, about Spacing apart, with its height
			int n = CubeSphereGrid.ResolutionFor(radius, Spacing);
			Vector3[] grid = new Vector3[CubeSphereGrid.FaceCount * n * n];
			for (int f = 0; f < CubeSphereGrid.FaceCount; f++)
			{
				for (int j = 0; j < n; j++)
				{
					for (int i = 0; i < n; i++)
					{
						grid[(f * n + j) * n + i] = CubeSphereGrid.CellDirection(f, i, j, n);
					}
				}
			}
			float[] gridHeights = heights(grid);

			RuinPlans plans = new RuinPlans { landUseSeed = map.seed, landUseRegions = map.regions.Length, radius = radius };
			bool Clear(Vector3 direction, out string why)
			{
				foreach (KeepOut k in keep)
				{
					if (Vector3.Angle(direction, k.direction) * Mathf.Deg2Rad * radius < k.metres)
					{
						why = k.what;
						return false;
					}
				}
				foreach (PlannedRuin other in plans.ruins)
				{
					if (Vector3.Angle(direction, other.Up) * Mathf.Deg2Rad * radius < FromRuins)
					{
						why = other.name;
						return false;
					}
				}
				why = null;
				return true;
			}

			// One of each, the most demanding first (each keeps clear of the ones before)
			System.Func<PlannedRuin>[] planners =
			{
				() => PlanViaduct(grid, gridHeights, n, heights, sea, radius, Clear, plans.log),
				() => PlanLighthouse(grid, gridHeights, n, heights, sea, radius, Clear, plans.log),
				() => PlanGantry(grid, gridHeights, n, heights, sea, radius, Clear, keep, plans.log),
				() => PlanArcology(grid, gridHeights, n, heights, sea, radius, Clear, plans.log),
				() => PlanCastle(grid, gridHeights, n, heights, sea, radius, Clear, climate, plans.log),
				() => PlanPyramid(grid, gridHeights, n, heights, sea, radius, Clear, climate, direction => WildScatter.WoodOf(map.regions[map.RegionAt(direction)].Use), plans.log),
				() => PlanTemple(grid, gridHeights, n, heights, sea, radius, Clear, climate, plans.log),
			};
			foreach (System.Func<PlannedRuin> plan in planners)
			{
				PlannedRuin ruin = plan();
				if (ruin == null)
				{
					continue;
				}
				Name(ruin, plans);
				ReadGround(ruin, heights, sea);
				plans.ruins.Add(ruin);
			}

			Directory.CreateDirectory(Path.GetDirectoryName(Output));
			File.WriteAllText(Output, JsonUtility.ToJson(plans, true));
			AssetDatabase.ImportAsset(Output);
			RuinPlans.Reload();
			string assets = MakeAssets();

			StringBuilder log = new StringBuilder($"Ruins: {plans.ruins.Count} planned in {watch.ElapsedMilliseconds} ms ({grid.Length} candidates) -> {Output}; {assets}");
			foreach (PlannedRuin ruin in plans.ruins)
			{
				log.Append($"\n  {ruin.name} ({ruin.kind}, seed {ruin.seed}): {ruin.why}");
			}
			foreach (string line in plans.log)
			{
				log.Append("\n  " + line);
			}
			return log.ToString();
		}

		/// The ruin graphs (made if missing) and the two dappled materials their slots use in the game
		public static string MakeAssets()
		{
			LandmarkGraphs.LoadRuins();
			string Copy(string from, string name)
			{
				string path = $"{LandmarkGraphs.RuinsFolder}/{name}.mat";
				Material source = AssetDatabase.LoadAssetAtPath<Material>(from);
				if (!source)
				{
					return $"no {from}";
				}
				Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
				if (existing)
				{
					existing.CopyPropertiesFromMaterial(source);
					existing.shader = source.shader;
					EditorUtility.SetDirty(existing);
				}
				else
				{
					AssetDatabase.CreateAsset(new Material(source) { name = name }, path);
				}
				return path;
			}

			string stone = Copy(LandscapeEarth, "Ruin Stone");
			string plants = Copy(LandscapePlants, "Ruin Plants");
			AssetDatabase.SaveAssets();
			return $"graphs and materials ({stone}, {plants})";
		}

		private static void Name(PlannedRuin ruin, RuinPlans plans)
		{
			string[] names = Names.TryGetValue(ruin.kind, out string[] list) ? list : new[] { ruin.kind };
			ruin.name = names.FirstOrDefault(nm => plans.ruins.All(r => r.name != nm)) ?? $"{ruin.kind} {plans.ruins.Count + 1}";
			ruin.seed = StableSeed(ruin.name);
		}

		/// A seed from a name, the same in every run (string.GetHashCode isn't)
		private static int StableSeed(string name)
		{
			unchecked
			{
				int h = 17;
				foreach (char c in name)
				{
					h = h * 31 + c;
				}
				return (h & 0x7fffffff) % 9973 + 1;
			}
		}

		/// A unit direction on the planet from a frame's origin direction and a tangent step (m)
		private static Vector3 Along(Vector3 up, Vector3 tangent, float metres, float radius) => (up + tangent * (metres / radius)).normalized;

		// ---- the viaduct

		/// The viaduct's numbers: the shortest and longest it may be, the shallowest and deepest valley it crosses (m)
		private const float ViaductShortest = 120, ViaductLongest = 320, ViaductShallowest = 18, ViaductDeepest = 55;

		/// The deepest valley a 120-320 m viaduct can cross, its ends on high ground at much the same height, the
		/// valley running on across it (not a pit), its floor ideally down at the sea (water under it). Candidates:
		/// the grid's points lower than the ground 120 m off on both sides along some line; for each, twelve
		/// headings' profiles 400 m long.
		private static PlannedRuin PlanViaduct(Vector3[] grid, float[] h, int n, Reader heights, float sea, float radius, ClearTest clear, List<string> log)
		{
			// Low points between two higher sides, two cells (about 120 m) off along a row, column or diagonal
			List<int> low = new List<int>();
			int[][] axes = { new[] { 2, 0 }, new[] { 0, 2 }, new[] { 2, 2 }, new[] { 2, -2 } };
			for (int f = 0; f < CubeSphereGrid.FaceCount; f++)
			{
				for (int j = 2; j < n - 2; j++)
				{
					for (int i = 2; i < n - 2; i++)
					{
						int k = (f * n + j) * n + i;
						if (h[k] < sea - 8)
						{
							continue;
						}
						foreach (int[] a in axes)
						{
							float side1 = h[(f * n + j + a[1]) * n + i + a[0]], side2 = h[(f * n + j - a[1]) * n + i - a[0]];
							if (Mathf.Min(side1, side2) - h[k] > ViaductShallowest * 0.7f && side1 > sea + 8 && side2 > sea + 8)
							{
								low.Add(k);
								break;
							}
						}
					}
				}
			}

			List<int> candidates = low.Where(k => clear(grid[k], out _)).ToList();
			log.Add($"Viaduct: {low.Count} low points between higher sides, {candidates.Count} clear of the settlements, posts and elevator");
			if (candidates.Count == 0)
			{
				return null;
			}

			// Twelve headings' profiles across each, 400 m long at 8 m
			const int Headings = 12, Samples = 51;
			const float Step = 8;
			Vector3[] dirs = new Vector3[candidates.Count * Headings * Samples];
			Vector3[] sideDirs = new Vector3[candidates.Count * Headings * 2];
			for (int c = 0; c < candidates.Count; c++)
			{
				Vector3 up = grid[candidates[c]];
				SiteBaker.Tangents(up, out Vector3 east, out Vector3 north);
				for (int a = 0; a < Headings; a++)
				{
					float angle = a * Mathf.PI / Headings;
					Vector3 d = east * Mathf.Cos(angle) + north * Mathf.Sin(angle);
					Vector3 across = Vector3.Cross(up, d);
					for (int s = 0; s < Samples; s++)
					{
						dirs[(c * Headings + a) * Samples + s] = Along(up, d, (s - Samples / 2) * Step, radius);
					}
					sideDirs[(c * Headings + a) * 2] = Along(up, across, 60, radius);
					sideDirs[(c * Headings + a) * 2 + 1] = Along(up, across, -60, radius);
				}
			}
			float[] profile = heights(dirs);
			float[] sides = heights(sideDirs);

			float bestScore = float.MinValue;
			PlannedRuin best = null;
			for (int c = 0; c < candidates.Count; c++)
			{
				Vector3 up = grid[candidates[c]];
				SiteBaker.Tangents(up, out Vector3 east, out Vector3 north);
				for (int a = 0; a < Headings; a++)
				{
					int o = (c * Headings + a) * Samples;
					float centre = profile[o + Samples / 2];
					// The rims: the highest ground on each side beyond 40 m; the deck just under the lower one
					float rimL = float.MinValue, rimR = float.MinValue;
					for (int s = 0; s < Samples / 2 - 4; s++)
					{
						rimL = Mathf.Max(rimL, profile[o + s]);
						rimR = Mathf.Max(rimR, profile[o + Samples - 1 - s]);
					}
					float deck = Mathf.Min(rimL, rimR) - 1.5f;
					if (deck < sea + 10)
					{
						continue;
					}
					// The abutments: where the ground first comes up to the deck either side of the centre
					int sl = Samples / 2, sr = Samples / 2;
					while (sl > 0 && profile[o + sl] < deck)
					{
						sl--;
					}
					while (sr < Samples - 1 && profile[o + sr] < deck)
					{
						sr++;
					}
					float length = (sr - sl) * Step;
					float floor = float.MaxValue;
					for (int s = sl; s <= sr; s++)
					{
						floor = Mathf.Min(floor, profile[o + s]);
					}
					float depth = deck - floor;
					if (length < ViaductShortest || length > ViaductLongest || depth < ViaductShallowest || depth > ViaductDeepest)
					{
						continue;
					}
					// A valley runs on across the line: the ground 60 m to either side of the centre isn't much higher
					float side = Mathf.Max(sides[(c * Headings + a) * 2], sides[(c * Headings + a) * 2 + 1]);
					if (side > centre + depth * 0.5f)
					{
						continue;
					}
					bool water = floor < sea + 2;
					float score = depth * (water ? 1.4f : 1) - Mathf.Abs(rimL - rimR) * 0.3f - Mathf.Abs(length - 220) * 0.04f;
					if (score <= bestScore)
					{
						continue;
					}

					float angle = a * Mathf.PI / Headings;
					Vector3 d = east * Mathf.Cos(angle) + north * Mathf.Sin(angle);
					float mid = ((sl + sr) / 2f - Samples / 2) * Step;
					Vector3 origin = Along(up, d, mid, radius);
					if (!clear(origin, out _))
					{
						continue;
					}
					bestScore = score;
					best = new PlannedRuin
					{
						kind = "Viaduct", centre = origin, east = Vector3.ProjectOnPlane(d, origin).normalized, level = floor,
						why = $"a valley {depth:F0} m deep under a {length:F0} m crossing, rims {rimL - sea:F0} and {rimR - sea:F0} m above the sea, " +
						      $"its floor {floor - sea:F1} m above the sea{(water ? " (water under it)" : "")}",
					};
					best.Set("Length", length);
					best.Set("Deck Level", deck - floor);
					best.Set("Span", 18);
					best.Set("Width", 7);
					best.Set("Fallen", 2);
					best.nx = Mathf.CeilToInt((length + 60) / 4) + 1;
					best.nz = 21;
				}
			}

			if (best == null)
			{
				log.Add("Viaduct: no valley suits");
				return null;
			}
			float half = best.values[best.keys.IndexOf("Length")] / 2;
			float deckLevel = best.values[best.keys.IndexOf("Deck Level")];
			best.clear.Add(new Vector4(-half - 12, -9.5f, 2 * half + 24, 19));
			best.mark = new Vector3(0, deckLevel, 0);
			best.visit = new Vector3(-half - 16, 0, -28);
			return best;
		}

		private delegate bool ClearTest(Vector3 direction, out string why);

		/// The climate at a direction in the planet's frame and a height above the sea (m)
		private delegate ClimateSample ClimateAt(Vector3 direction, float aboveSea);

		// ---- the lighthouse

		/// The highest steep sea cliff: ground 30-120 m above the sea that drops to it within 72 m along some heading,
		/// at least 0.8 down for every metre out, with level ground behind it for the keeper's cottage. The tower
		/// stands 16 m back from where the edge starts to fall; the frame's +z points out to sea.
		private static PlannedRuin PlanLighthouse(Vector3[] grid, float[] h, int n, Reader heights, float sea, float radius, ClearTest clear, List<string> log)
		{
			List<int> candidates = new List<int>();
			for (int f = 0; f < CubeSphereGrid.FaceCount; f++)
			{
				for (int j = 2; j < n - 2; j++)
				{
					for (int i = 2; i < n - 2; i++)
					{
						int k = (f * n + j) * n + i;
						if (h[k] < sea + 30 || h[k] > sea + 120)
						{
							continue;
						}
						bool coast = false;
						for (int dj = -2; dj <= 2 && !coast; dj++)
						{
							for (int di = -2; di <= 2 && !coast; di++)
							{
								coast = h[(f * n + j + dj) * n + i + di] < sea;
							}
						}
						if (coast && clear(grid[k], out _))
						{
							candidates.Add(k);
						}
					}
				}
			}
			log.Add($"Lighthouse: {candidates.Count} high points by the sea clear of the settlements, posts, elevator and ruins");
			if (candidates.Count == 0)
			{
				return null;
			}

			const int Headings = 16, Out = 13, Back = 5;
			const float Step = 6;
			Vector3[] dirs = new Vector3[candidates.Count * Headings * (Out + Back)];
			for (int c = 0; c < candidates.Count; c++)
			{
				Vector3 up = grid[candidates[c]];
				SiteBaker.Tangents(up, out Vector3 east, out Vector3 north);
				for (int a = 0; a < Headings; a++)
				{
					float angle = a * 2 * Mathf.PI / Headings;
					Vector3 d = east * Mathf.Cos(angle) + north * Mathf.Sin(angle);
					int o = (c * Headings + a) * (Out + Back);
					for (int s = 0; s < Out; s++)
					{
						dirs[o + s] = Along(up, d, (s + 1) * Step, radius);
					}
					for (int s = 0; s < Back; s++)
					{
						dirs[o + Out + s] = Along(up, d, -(s + 1) * 7, radius);
					}
				}
			}
			float[] profile = heights(dirs);

			float bestScore = float.MinValue;
			PlannedRuin best = null;
			for (int c = 0; c < candidates.Count; c++)
			{
				float h0 = h[candidates[c]];
				Vector3 up = grid[candidates[c]];
				SiteBaker.Tangents(up, out Vector3 east, out Vector3 north);
				for (int a = 0; a < Headings; a++)
				{
					int o = (c * Headings + a) * (Out + Back);
					int wet = -1, edge = -1;
					bool higher = false;
					for (int s = 0; s < Out && wet < 0; s++)
					{
						higher |= profile[o + s] > h0 + 3;
						if (edge < 0 && profile[o + s] < h0 - 3)
						{
							edge = s;
						}
						if (profile[o + s] < sea + 0.5f)
						{
							wet = s;
						}
					}
					if (wet < 0 || higher)
					{
						continue;
					}
					float drop = (h0 - sea) / ((wet + 1) * Step);
					float behind = 0;
					for (int s = 0; s < Back; s++)
					{
						behind = Mathf.Max(behind, Mathf.Abs(profile[o + Out + s] - h0));
					}
					if (drop < 0.8f || behind > 5)
					{
						continue;
					}
					float score = (h0 - sea) * Mathf.Min(drop, 2.5f) / (1 + behind / 5);
					if (score <= bestScore)
					{
						continue;
					}
					float angle = a * 2 * Mathf.PI / Headings;
					Vector3 d = east * Mathf.Cos(angle) + north * Mathf.Sin(angle);
					float back = Mathf.Max(0, (edge < 0 ? 0 : (edge + 1) * Step) - 16);
					Vector3 origin = Along(up, d, back, radius);
					if (!clear(origin, out _))
					{
						continue;
					}
					bestScore = score;
					Vector3 seaward = Vector3.ProjectOnPlane(d, origin).normalized;
					best = new PlannedRuin
					{
						kind = "Sea Lighthouse", centre = origin, east = Vector3.Cross(origin.normalized, seaward), level = h0,
						why = $"a cliff top {h0 - sea:F0} m above the sea, falling to it within {(wet + 1) * Step:F0} m ({drop:F1} down a metre out), " +
						      $"level within {behind:F1} m behind",
					};
				}
			}

			if (best == null)
			{
				log.Add("Lighthouse: no cliff suits");
				return null;
			}
			best.Set("Height", 28);
			best.Set("Base Radius", 4.6f);
			best.Set("Top Radius", 3.3f);
			best.nx = best.nz = 41;
			best.step = 3;
			best.clear.Add(new Vector4(-15, -36, 30, 46));
			best.mark = new Vector3(0, 28, 0);
			best.visit = new Vector3(16, 0, -42);
			return best;
		}

		// ---- the launch gantry

		/// The gantry's distances: from the settlements and from the elevator (m), much further than the others keep
		private const float GantryFromSettlements = 1200, GantryFromElevator = 2500;

		/// The flattest open plain far from everything: ground 12 m or more above the sea, level to a few metres over the
		/// pad's 50 m round, with a heading the crawlerway can run 230 m along with the least rise and fall
		private static PlannedRuin PlanGantry(Vector3[] grid, float[] h, int n, Reader heights, float sea, float radius, ClearTest clear, List<KeepOut> keep, List<string> log)
		{
			List<int> candidates = new List<int>();
			for (int f = 0; f < CubeSphereGrid.FaceCount; f++)
			{
				for (int j = 2; j < n - 2; j++)
				{
					for (int i = 2; i < n - 2; i++)
					{
						int k = (f * n + j) * n + i;
						if (h[k] < sea + 12)
						{
							continue;
						}
						float lo = h[k], hi = h[k];
						for (int dj = -1; dj <= 1; dj++)
						{
							for (int di = -1; di <= 1; di++)
							{
								float y = h[(f * n + j + dj) * n + i + di];
								lo = Mathf.Min(lo, y);
								hi = Mathf.Max(hi, y);
							}
						}
						if (hi - lo > 4 || !clear(grid[k], out _))
						{
							continue;
						}
						bool far = true;
						foreach (KeepOut ko in keep)
						{
							float limit = ko.what == "a settlement" ? GantryFromSettlements : ko.what == "the elevator" ? GantryFromElevator : ko.metres;
							far &= Vector3.Angle(grid[k], ko.direction) * Mathf.Deg2Rad * radius > limit;
						}
						if (far)
						{
							candidates.Add(k);
						}
					}
				}
			}
			log.Add($"Gantry: {candidates.Count} level points far from the settlements and elevator");
			if (candidates.Count == 0)
			{
				return null;
			}

			const int Ring = 12, Headings = 8, Run = 24;
			const float RunStep = 10;
			Vector3[] dirs = new Vector3[candidates.Count * (2 * Ring + Headings * Run)];
			int per = 2 * Ring + Headings * Run;
			for (int c = 0; c < candidates.Count; c++)
			{
				Vector3 up = grid[candidates[c]];
				SiteBaker.Tangents(up, out Vector3 east, out Vector3 north);
				for (int r = 0; r < 2 * Ring; r++)
				{
					float angle = (r % Ring) * 2 * Mathf.PI / Ring;
					dirs[c * per + r] = Along(up, east * Mathf.Cos(angle) + north * Mathf.Sin(angle), r < Ring ? 25 : 50, radius);
				}
				for (int a = 0; a < Headings; a++)
				{
					float angle = a * 2 * Mathf.PI / Headings;
					Vector3 d = east * Mathf.Cos(angle) + north * Mathf.Sin(angle);
					for (int s = 0; s < Run; s++)
					{
						dirs[c * per + 2 * Ring + a * Run + s] = Along(up, d, 30 + s * RunStep, radius);
					}
				}
			}
			float[] samples = heights(dirs);

			float bestScore = float.MinValue;
			PlannedRuin best = null;
			for (int c = 0; c < candidates.Count; c++)
			{
				float h0 = h[candidates[c]];
				float lo = h0, hi = h0;
				for (int r = 0; r < 2 * Ring; r++)
				{
					lo = Mathf.Min(lo, samples[c * per + r]);
					hi = Mathf.Max(hi, samples[c * per + r]);
				}
				float relief = hi - lo;
				if (relief > 5 || lo < sea + 8)
				{
					continue;
				}
				for (int a = 0; a < Headings; a++)
				{
					float rlo = h0, rhi = h0;
					for (int s = 0; s < Run; s++)
					{
						float y = samples[c * per + 2 * Ring + a * Run + s];
						rlo = Mathf.Min(rlo, y);
						rhi = Mathf.Max(rhi, y);
					}
					if (rlo < sea + 3)
					{
						continue;
					}
					float score = -relief * 3 - (rhi - rlo) * 0.5f;
					if (score <= bestScore)
					{
						continue;
					}
					Vector3 up = grid[candidates[c]];
					SiteBaker.Tangents(up, out Vector3 east, out Vector3 north);
					float angle = a * 2 * Mathf.PI / Headings;
					Vector3 d = east * Mathf.Cos(angle) + north * Mathf.Sin(angle);
					bestScore = score;
					best = new PlannedRuin
					{
						kind = "Launch Gantry", centre = up, east = d, level = h0,
						why = $"a plain {h0 - sea:F0} m above the sea, level to {relief:F1} m over the pad's 50 m round, the crawlerway's 230 m rising and falling {rhi - rlo:F1} m",
					};
				}
			}

			if (best == null)
			{
				log.Add("Gantry: no plain suits");
				return null;
			}
			best.Set("Height", 80);
			best.Set("Pad Size", 56);
			best.Set("Crawlerway", 200);
			best.nx = 81;
			best.nz = 31;
			best.offset = 100;
			best.clear.Add(new Vector4(-34, -34, 68, 68));
			best.clear.Add(new Vector4(28, -13, 206, 26));
			best.mark = new Vector3(0, 80, -13);
			best.visit = new Vector3(130, 0, 0);
			return best;
		}

		// ---- the arcology frame

		/// The arcology's footprint radius and its ribs (as the graph's)
		private const float ArcologyRadius = 110;
		private const int ArcologyRibs = 20;

		/// Low hills: ground 8-150 m above the sea, dry all over the footprint, rising and falling 5-30 m across it (best
		/// about 14) and nowhere steeper than about 19 degrees between the rings sampled
		private static PlannedRuin PlanArcology(Vector3[] grid, float[] h, int n, Reader heights, float sea, float radius, ClearTest clear, List<string> log)
		{
			List<int> candidates = new List<int>();
			for (int f = 0; f < CubeSphereGrid.FaceCount; f++)
			{
				for (int j = 2; j < n - 2; j++)
				{
					for (int i = 2; i < n - 2; i++)
					{
						int k = (f * n + j) * n + i;
						if (h[k] < sea + 8 || h[k] > sea + 150)
						{
							continue;
						}
						float lo = h[k], hi = h[k];
						for (int dj = -2; dj <= 2; dj += 2)
						{
							for (int di = -2; di <= 2; di += 2)
							{
								float y = h[(f * n + j + dj) * n + i + di];
								lo = Mathf.Min(lo, y);
								hi = Mathf.Max(hi, y);
							}
						}
						if (hi - lo <= 30 && lo > sea + 3 && clear(grid[k], out _))
						{
							candidates.Add(k);
						}
					}
				}
			}
			log.Add($"Arcology: {candidates.Count} gentle dry points clear of the settlements, posts, elevator and ruins");
			if (candidates.Count == 0)
			{
				return null;
			}

			float[] rings = { 40, 80, ArcologyRadius + 5 };
			const int Round = 12;
			int per = rings.Length * Round;
			Vector3[] dirs = new Vector3[candidates.Count * per];
			for (int c = 0; c < candidates.Count; c++)
			{
				Vector3 up = grid[candidates[c]];
				SiteBaker.Tangents(up, out Vector3 east, out Vector3 north);
				for (int r = 0; r < rings.Length; r++)
				{
					for (int a = 0; a < Round; a++)
					{
						float angle = a * 2 * Mathf.PI / Round;
						dirs[c * per + r * Round + a] = Along(up, east * Mathf.Cos(angle) + north * Mathf.Sin(angle), rings[r], radius);
					}
				}
			}
			float[] samples = heights(dirs);

			float bestScore = float.MinValue;
			PlannedRuin best = null;
			for (int c = 0; c < candidates.Count; c++)
			{
				float h0 = h[candidates[c]];
				float lo = h0, hi = h0, steepest = 0;
				for (int a = 0; a < Round; a++)
				{
					float inner = h0, innerR = 0;
					for (int r = 0; r < rings.Length; r++)
					{
						float y = samples[c * per + r * Round + a];
						lo = Mathf.Min(lo, y);
						hi = Mathf.Max(hi, y);
						steepest = Mathf.Max(steepest, Mathf.Abs(y - inner) / (rings[r] - innerR));
						inner = y;
						innerR = rings[r];
					}
				}
				float relief = hi - lo;
				if (relief < 5 || relief > 30 || steepest > 0.35f || lo < sea + 3)
				{
					continue;
				}
				float score = -Mathf.Abs(relief - 14) - 0.03f * (h0 - sea) - steepest * 10;
				if (score <= bestScore)
				{
					continue;
				}
				Vector3 up = grid[candidates[c]];
				if (!clear(up, out _))
				{
					continue;
				}
				SiteBaker.Tangents(up, out Vector3 east, out _);
				bestScore = score;
				best = new PlannedRuin
				{
					kind = "Arcology Frame", centre = up, east = east, level = h0,
					why = $"low hills {h0 - sea:F0} m above the sea, rising and falling {relief:F0} m across its {2 * ArcologyRadius:F0} m, nowhere steeper than {Mathf.Atan(steepest) * Mathf.Rad2Deg:F0} degrees",
				};
			}

			if (best == null)
			{
				log.Add("Arcology: no hills suit");
				return null;
			}
			best.Set("Radius", ArcologyRadius);
			best.Set("Rise", 62);
			best.Set("Ribs", ArcologyRibs);
			best.nx = best.nz = 53;
			best.step = 5;
			for (int k = 0; k < ArcologyRibs; k++)
			{
				Vector2 foot = ArcologyNode.Foot(k, ArcologyRibs, ArcologyRadius);
				best.clear.Add(new Vector4(foot.x - 4, foot.y - 4, 8, 8));
			}
			// Its whole floor kept clear and mown (Majeric, 2026-10-08: no forest inside the dome), as three overlapping
			// rectangles about its circle
			const float Wide = ArcologyRadius, Narrow = ArcologyRadius * 0.6f, Square = ArcologyRadius * 0.85f;
			best.clear.Add(new Vector4(-Wide, -Narrow, 2 * Wide, 2 * Narrow));
			best.clear.Add(new Vector4(-Narrow, -Wide, 2 * Narrow, 2 * Wide));
			best.clear.Add(new Vector4(-Square, -Square, 2 * Square, 2 * Square));
			best.mark = new Vector3(0, 62, 0);
			best.visit = new Vector3(0, 0, -128);
			return best;
		}

		// ---- the hill castle

		/// The castle's curtain radius, how far its ground grid reaches (m)
		private const float CastleRadius = 30;

		/// A commanding crag: the highest ground within 120 m all round, 25 m or more above the sea, its top level within
		/// about 7 m over the curtain's 22 m, falling away steeply on nearly every side (at least 18 m down within 100 m
		/// on 12 headings of 16, 30 m on average), the gate and its ramp on the gentlest side; temperate country
		/// preferred (a medieval castle, mossy in the damp)
		private static PlannedRuin PlanCastle(Vector3[] grid, float[] h, int n, Reader heights, float sea, float radius, ClearTest clear, ClimateAt climate,
			List<string> log)
		{
			List<int> candidates = new List<int>();
			for (int f = 0; f < CubeSphereGrid.FaceCount; f++)
			{
				for (int j = 2; j < n - 2; j++)
				{
					for (int i = 2; i < n - 2; i++)
					{
						int k = (f * n + j) * n + i;
						if (h[k] < sea + 25)
						{
							continue;
						}
						bool top = true;
						for (int dj = -2; dj <= 2 && top; dj++)
						{
							for (int di = -2; di <= 2 && top; di++)
							{
								top = h[(f * n + j + dj) * n + i + di] <= h[k];
							}
						}
						if (top && clear(grid[k], out _))
						{
							candidates.Add(k);
						}
					}
				}
			}
			log.Add($"Castle: {candidates.Count} hilltops clear of the settlements, posts, elevator and ruins");
			if (candidates.Count == 0)
			{
				return null;
			}

			const int Top = 12, Round = 16;
			float[] reach = { 60, 100 };
			int per = Top + reach.Length * Round;
			Vector3[] dirs = new Vector3[candidates.Count * per];
			for (int c = 0; c < candidates.Count; c++)
			{
				Vector3 up = grid[candidates[c]];
				SiteBaker.Tangents(up, out Vector3 east, out Vector3 north);
				for (int a = 0; a < Top; a++)
				{
					float angle = a * 2 * Mathf.PI / Top;
					dirs[c * per + a] = Along(up, east * Mathf.Cos(angle) + north * Mathf.Sin(angle), 22, radius);
				}
				for (int r = 0; r < reach.Length; r++)
				{
					for (int a = 0; a < Round; a++)
					{
						float angle = a * 2 * Mathf.PI / Round;
						dirs[c * per + Top + r * Round + a] = Along(up, east * Mathf.Cos(angle) + north * Mathf.Sin(angle), reach[r], radius);
					}
				}
			}
			float[] samples = heights(dirs);

			float bestScore = float.MinValue;
			PlannedRuin best = null;
			int passed = 0;
			for (int c = 0; c < candidates.Count; c++)
			{
				float h0 = h[candidates[c]];
				float relief = 0;
				for (int a = 0; a < Top; a++)
				{
					relief = Mathf.Max(relief, Mathf.Abs(samples[c * per + a] - h0));
				}
				if (relief > 7)
				{
					continue;
				}
				float mean = 0, least = float.MaxValue, gentlest = float.MaxValue;
				int steep = 0, gateHeading = 0;
				for (int a = 0; a < Round; a++)
				{
					float near = h0 - samples[c * per + Top + a], far = h0 - samples[c * per + Top + Round + a];
					mean += far / Round;
					least = Mathf.Min(least, far);
					steep += far >= 18 ? 1 : 0;
					// The gate's side: the gentlest way down that still goes down
					if (near > 3 && near < gentlest)
					{
						gentlest = near;
						gateHeading = a;
					}
				}
				if (steep < 12 || mean < 30 || gentlest == float.MaxValue)
				{
					continue;
				}
				passed++;
				Vector3 up = grid[candidates[c]];
				ClimateSample here = climate(up, h0 - sea);
				float score = mean + 0.5f * least - 2 * relief + 15 * here.temperate + 8 * here.boreal - 30 * here.ice;
				if (score <= bestScore)
				{
					continue;
				}
				SiteBaker.Tangents(up, out Vector3 east, out Vector3 north);
				float angle = gateHeading * 2 * Mathf.PI / Round;
				Vector3 gate = east * Mathf.Cos(angle) + north * Mathf.Sin(angle);
				bestScore = score;
				best = new PlannedRuin
				{
					kind = "Hill Castle", centre = up, east = Vector3.Cross(up, gate).normalized, level = h0,
					why = $"a crag {h0 - sea:F0} m above the sea, its top level to {relief:F1} m, falling {mean:F0} m on average within 100 m " +
					      $"(at least {least:F0} m, steep on {steep} of {Round} sides), the gate on the gentlest side ({gentlest:F0} m down in 60 m), " +
					      $"{here.Dominant.ToString().ToLowerInvariant()}",
				};
			}
			log.Add($"Castle: {passed} hilltops steep enough all round");

			if (best == null)
			{
				log.Add("Castle: no crag suits");
				return null;
			}
			best.Set("Radius", CastleRadius);
			best.Set("Wall Height", 8);
			best.Set("Keep Height", 22);
			best.nx = 31;
			best.nz = 67;
			best.step = 4;
			best.clear.Add(new Vector4(-CastleRadius - 9, -CastleRadius - 9, 2 * CastleRadius + 18, 2 * CastleRadius + 18));
			best.clear.Add(new Vector4(-10, CastleRadius, 20, 40));
			best.clear.Add(new Vector4(-4, CastleRadius + 40, 8, 60));
			best.mark = new Vector3(0, 14, 0);
			best.visit = new Vector3(7, 0, CastleRadius + 22);
			return best;
		}
		// ---- the step pyramid

		/// The pyramid's base and platform height (as the graph's)
		private const float PyramidBase = 72, PyramidHeight = 36;

		/// Rainforest lowland: the tropical band (at least two thirds of its weight there), ground 6-80 m above the sea,
		/// level to 8 m over the base's 72 m and the stair's run, the stair facing the lowest side; wooded land (the
		/// land use's), wetter and lower preferred (a stepped temple pyramid in a clearing in the rainforest; the warm band's dry country would want a
		/// smooth-faced pyramid instead, which this isn't)
		private static PlannedRuin PlanPyramid(Vector3[] grid, float[] h, int n, Reader heights, float sea, float radius, ClearTest clear, ClimateAt climate,
			System.Func<Vector3, float> woodAt, List<string> log)
		{
			List<int> candidates = new List<int>();
			int tropical = 0;
			for (int f = 0; f < CubeSphereGrid.FaceCount; f++)
			{
				for (int j = 1; j < n - 1; j++)
				{
					for (int i = 1; i < n - 1; i++)
					{
						int k = (f * n + j) * n + i;
						if (h[k] < sea + 6 || h[k] > sea + 80 || climate(grid[k], h[k] - sea).tropical < 0.66f)
						{
							continue;
						}
						tropical++;
						float lo = h[k], hi = h[k];
						for (int dj = -1; dj <= 1; dj++)
						{
							for (int di = -1; di <= 1; di++)
							{
								float y = h[(f * n + j + dj) * n + i + di];
								lo = Mathf.Min(lo, y);
								hi = Mathf.Max(hi, y);
							}
						}
						if (hi - lo <= 8 && lo > sea + 3 && clear(grid[k], out _))
						{
							candidates.Add(k);
						}
					}
				}
			}
			log.Add($"Pyramid: {tropical} tropical points 6-80 m above the sea, {candidates.Count} of them gentle and clear of the settlements, posts, elevator and ruins");
			if (candidates.Count == 0)
			{
				return null;
			}

			const int Round = 12;
			float[] rings = { 30, 55 };
			int per = rings.Length * Round;
			Vector3[] dirs = new Vector3[candidates.Count * per];
			for (int c = 0; c < candidates.Count; c++)
			{
				Vector3 up = grid[candidates[c]];
				SiteBaker.Tangents(up, out Vector3 east, out Vector3 north);
				for (int r = 0; r < rings.Length; r++)
				{
					for (int a = 0; a < Round; a++)
					{
						float angle = a * 2 * Mathf.PI / Round;
						dirs[c * per + r * Round + a] = Along(up, east * Mathf.Cos(angle) + north * Mathf.Sin(angle), rings[r], radius);
					}
				}
			}
			float[] samples = heights(dirs);

			float bestScore = float.MinValue;
			PlannedRuin best = null;
			for (int c = 0; c < candidates.Count; c++)
			{
				float h0 = h[candidates[c]];
				float lo = h0, hi = h0, lowest = float.MaxValue;
				int front = 0;
				for (int k = 0; k < per; k++)
				{
					lo = Mathf.Min(lo, samples[c * per + k]);
					hi = Mathf.Max(hi, samples[c * per + k]);
				}
				for (int a = 0; a < Round; a++)
				{
					float y = samples[c * per + Round + a];
					if (y < lowest)
					{
						lowest = y;
						front = a;
					}
				}
				float relief = hi - lo;
				if (relief > 8 || lo < sea + 2)
				{
					continue;
				}
				Vector3 up = grid[candidates[c]];
				ClimateSample here = climate(up, h0 - sea);
				float wood = woodAt(up);
				float score = -2 * relief + 10 * here.tropical + 8 * here.wetness - 0.05f * (h0 - sea) + 15 * wood;
				if (score <= bestScore)
				{
					continue;
				}
				SiteBaker.Tangents(up, out Vector3 east, out Vector3 north);
				float angle = front * 2 * Mathf.PI / Round;
				Vector3 stair = east * Mathf.Cos(angle) + north * Mathf.Sin(angle);
				bestScore = score;
				best = new PlannedRuin
				{
					kind = "Step Pyramid", centre = up, east = Vector3.Cross(up, stair).normalized, level = h0,
					why = $"rainforest lowland {h0 - sea:F0} m above the sea at {here.latitude:F0} degrees from the equator ({here.tropical * 100:F0}% tropical, " +
					      $"wetness {here.wetness:F2}, land {wood * 100:F0}% wooded), level to {relief:F1} m across its {PyramidBase:F0} m, the stair facing the lowest side",
				};
			}

			if (best == null)
			{
				log.Add("Pyramid: no rainforest lowland suits");
				return null;
			}
			best.Set("Height", PyramidHeight);
			best.Set("Base", PyramidBase);
			best.Set("Tiers", 9);
			best.nx = best.nz = 51;
			best.step = 4;
			float half = PyramidBase / 2;
			best.clear.Add(new Vector4(-half - 3, -half - 3, PyramidBase + 6, PyramidBase + 6));
			best.clear.Add(new Vector4(-8, half, 16, 22));
			best.mark = new Vector3(0, PyramidHeight, 0);
			best.visit = new Vector3(6, 0, half + 26);
			return best;
		}
		// ---- the mountain temple

		/// The temple's ground grid's reach along its slope (m): the halls go 45 m uphill of the origin, the stair 90 m down
		private const float TempleUphill = 45, TempleDownhill = 92;

		/// The highest suitable ledge near a peak: ground 120 m or more above the sea, out of the ice, sloping 12-40
		/// degrees over the halls' 45 m up the slope and smooth across it (not a ridge or a gully), falling on down the
		/// stair's 90 m without reaching the sea, with ground 40 m or more higher within 300 m uphill; the cold bands
		/// (boreal, polar) preferred, the higher the better
		private static PlannedRuin PlanTemple(Vector3[] grid, float[] h, int n, Reader heights, float sea, float radius, ClearTest clear, ClimateAt climate,
			List<string> log)
		{
			// Mountainsides from the grid itself: high, sloping between about 10 and 42 degrees, under ground 40 m higher
			// within five cells (about 300 m)
			List<int> candidates = new List<int>();
			int high = 0, sloping = 0;
			for (int f = 0; f < CubeSphereGrid.FaceCount; f++)
			{
				for (int j = 5; j < n - 5; j++)
				{
					for (int i = 5; i < n - 5; i++)
					{
						int k = (f * n + j) * n + i;
						if (h[k] < sea + 120)
						{
							continue;
						}
						high++;
						float gx = (h[k + 1] - h[k - 1]) / ((grid[k + 1] - grid[k - 1]).magnitude * radius);
						float gz = (h[k + n] - h[k - n]) / ((grid[k + n] - grid[k - n]).magnitude * radius);
						float lean = Mathf.Sqrt(gx * gx + gz * gz);
						if (lean < 0.18f || lean > 0.9f)
						{
							continue;
						}
						sloping++;
						float top = h[k];
						for (int dj = -5; dj <= 5; dj++)
						{
							for (int di = -5; di <= 5; di++)
							{
								top = Mathf.Max(top, h[(f * n + j + dj) * n + i + di]);
							}
						}
						if (top - h[k] >= 40 && clear(grid[k], out _))
						{
							candidates.Add(k);
						}
					}
				}
			}
			log.Add($"Temple: {high} grid points 120 m or more above the sea, {sloping} of them on a slope, {candidates.Count} under a peak and clear");
			// The coldest and highest first: only the best few hundred get the closer look
			Dictionary<int, float> provisional = new Dictionary<int, float>();
			foreach (int k in candidates)
			{
				ClimateSample c = climate(grid[k], h[k] - sea);
				provisional[k] = 0.5f * (h[k] - sea) + 150 * (c.boreal + c.polar) - 300 * c.ice;
			}
			candidates.Sort((a, b) => provisional[b].CompareTo(provisional[a]));
			if (candidates.Count > 2000)
			{
				candidates.RemoveRange(2000, candidates.Count - 2000);
			}
			log.Add($"Temple: the best {candidates.Count} of them, the highest and coldest, looked at closely");
			if (candidates.Count == 0)
			{
				return null;
			}

			// The fall line from a ring at 30 m, then a profile along it, rows across it, and the ground uphill
			const int Round = 12;
			Vector3[] ringDirs = new Vector3[candidates.Count * Round];
			for (int c = 0; c < candidates.Count; c++)
			{
				Vector3 up = grid[candidates[c]];
				SiteBaker.Tangents(up, out Vector3 east, out Vector3 north);
				for (int a = 0; a < Round; a++)
				{
					float angle = a * 2 * Mathf.PI / Round;
					ringDirs[c * Round + a] = Along(up, east * Mathf.Cos(angle) + north * Mathf.Sin(angle), 30, radius);
				}
			}
			float[] ring = heights(ringDirs);
			Vector3[] fall = new Vector3[candidates.Count];
			for (int c = 0; c < candidates.Count; c++)
			{
				Vector3 up = grid[candidates[c]];
				SiteBaker.Tangents(up, out Vector3 east, out Vector3 north);
				// The gradient from the ring (a plane's fit): downhill is against it
				Vector2 gradient = Vector2.zero;
				for (int a = 0; a < Round; a++)
				{
					float angle = a * 2 * Mathf.PI / Round;
					gradient += new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (ring[c * Round + a] - h[candidates[c]]) * (2f / Round / 30);
				}
				fall[c] = gradient.sqrMagnitude > 1e-6f ? -(east * gradient.x + north * gradient.y).normalized : east;
			}

			float[] along = { -45, -30, -15, 0, 15, 30, 45, 60, 75, 90 };
			float[] acrossAt = { -40, -20, 0 };
			float[] uphill = { 100, 200, 300 };
			int per = along.Length + acrossAt.Length * 2 + uphill.Length;
			Vector3[] dirs = new Vector3[candidates.Count * per];
			for (int c = 0; c < candidates.Count; c++)
			{
				Vector3 up = grid[candidates[c]];
				Vector3 z = fall[c], x = Vector3.Cross(up, z).normalized;
				int o = c * per;
				for (int s = 0; s < along.Length; s++)
				{
					dirs[o + s] = Along(up, z, along[s], radius);
				}
				for (int s = 0; s < acrossAt.Length; s++)
				{
					Vector3 row = Along(up, z, acrossAt[s], radius);
					dirs[o + along.Length + 2 * s] = Along(row, x, 18, radius);
					dirs[o + along.Length + 2 * s + 1] = Along(row, x, -18, radius);
				}
				for (int s = 0; s < uphill.Length; s++)
				{
					dirs[o + along.Length + 2 * acrossAt.Length + s] = Along(up, z, -uphill[s], radius);
				}
			}
			float[] samples = heights(dirs);

			float bestScore = float.MinValue;
			PlannedRuin best = null;
			int passed = 0, notRising = 0, uneven = 0, noWayDown = 0, noPeak = 0;
			for (int c = 0; c < candidates.Count; c++)
			{
				int o = c * per;
				float h0 = h[candidates[c]];
				// The halls' slope: from 45 m uphill down to the origin, rising all the way
				float rise = samples[o] - h0;
				float slope = rise / TempleUphill;
				bool rising = samples[o] > samples[o + 1] && samples[o + 1] > samples[o + 2] && samples[o + 2] > h0;
				if (!rising || slope < 0.21f || slope > 0.84f)
				{
					notRising++;
					continue;
				}
				// Smooth across the halls: the ground 18 m either side within 9 m of the middle's
				float across = 0;
				for (int s = 0; s < acrossAt.Length; s++)
				{
					int mid = System.Array.IndexOf(along, acrossAt[s]);
					float m = mid >= 0 ? samples[o + mid] : h0;
					across = Mathf.Max(across, Mathf.Max(Mathf.Abs(samples[o + along.Length + 2 * s] - m), Mathf.Abs(samples[o + along.Length + 2 * s + 1] - m)));
				}
				if (across > 9)
				{
					uneven++;
					continue;
				}
				// The stair's way down: falling, dry
				float foot = samples[o + along.Length - 1];
				if (foot > h0 - 8 || foot < sea + 20)
				{
					noWayDown++;
					continue;
				}
				float peak = float.MinValue;
				for (int s = 0; s < uphill.Length; s++)
				{
					peak = Mathf.Max(peak, samples[o + along.Length + 2 * acrossAt.Length + s]);
				}
				if (peak - h0 < 40)
				{
					noPeak++;
					continue;
				}
				passed++;
				Vector3 up = grid[candidates[c]];
				ClimateSample here = climate(up, h0 - sea);
				if (here.ice > 0.3f)
				{
					continue;
				}
				float score = 0.5f * (h0 - sea) + 150 * (here.boreal + here.polar) - 2 * across + 0.1f * (peak - h0);
				if (score <= bestScore)
				{
					continue;
				}
				bestScore = score;
				best = new PlannedRuin
				{
					kind = "Mountain Temple", centre = up, east = Vector3.Cross(up, fall[c]).normalized, level = h0,
					why = $"a ledge {h0 - sea:F0} m above the sea under a peak {peak - h0:F0} m higher, the slope rising {Mathf.Atan(slope) * Mathf.Rad2Deg:F0} degrees over its halls " +
					      $"(within {across:F1} m across), {here.Dominant.ToString().ToLowerInvariant()} ({here.coldness:F0} degrees cold)",
				};
				best.Set("Snow", Mathf.Clamp01((here.coldness - 50) / 14));
			}
			log.Add($"Temple: {passed} ledges near a peak ({notRising} not rising steadily over the halls, {uneven} uneven across them, {noWayDown} with no way down for the stair, {noPeak} with no peak above)");

			if (best == null)
			{
				log.Add("Temple: no mountain ledge suits");
				return null;
			}
			best.nx = 31;
			best.nz = 51;
			best.step = 4;
			best.clear.Add(new Vector4(-26, -TempleUphill - 2, 52, TempleUphill + 6));
			best.clear.Add(new Vector4(-22, 0, 44, TempleDownhill));
			best.mark = new Vector3(0, 12, -18);
			best.visit = new Vector3(8, 0, TempleDownhill);
			return best;
		}

		/// The ground under a ruin in its frame: an nx by nz grid at 4 m (the viaduct; others their own step) centred
		/// on the origin, each point where the planet's surface is along that direction, in the frame's coordinates
		private static void ReadGround(PlannedRuin ruin, Reader heights, float sea)
		{
			Vector3[] dirs = new Vector3[ruin.nx * ruin.nz];
			Vector3 origin = ruin.Up * ruin.level;
			for (int j = 0; j < ruin.nz; j++)
			{
				for (int i = 0; i < ruin.nx; i++)
				{
					float x = ruin.offset + (i - (ruin.nx - 1) / 2f) * ruin.step, z = (j - (ruin.nz - 1) / 2f) * ruin.step;
					dirs[j * ruin.nx + i] = (origin + ruin.X * x + ruin.Z * z).normalized;
				}
			}
			float[] r = heights(dirs);
			ruin.ground = new float[dirs.Length * 3];
			for (int k = 0; k < dirs.Length; k++)
			{
				Vector3 local = ruin.ToLocal(dirs[k] * r[k]);
				ruin.ground[3 * k] = Round(local.x);
				ruin.ground[3 * k + 1] = Round(local.y);
				ruin.ground[3 * k + 2] = Round(local.z);
			}

			// Where to stand: the ground under the visit point, or the nearest dry ground to it (a viaduct's floor can be
			// the sea)
			float best = float.MaxValue;
			Vector3 visit = ruin.visit;
			for (int k = 0; k < dirs.Length; k++)
			{
				Vector3 p = new Vector3(ruin.ground[3 * k], ruin.ground[3 * k + 1], ruin.ground[3 * k + 2]);
				float d = new Vector2(p.x - visit.x, p.z - visit.z).sqrMagnitude;
				if (r[k] - sea > 8 && d < best)
				{
					best = d;
					ruin.visit = p;
				}
			}
		}

		private static float Round(float v) => Mathf.Round(v * 100) / 100;

		[MenuItem("Heliopause/Humble Abode/Draw ruins map")]
		private static void MapMenu() => Debug.Log(DrawMap("Temp/RuinsMap.png"));

		/// The whole planet, longitude across and latitude up (the land-use map's projection), its land shaded by
		/// height, with every ruin (red), settlement (white), post (green) and the elevator (yellow) marked as a dot; the
		/// marks' pixels and names go to a .json beside it for labelling (tools or PIL). Returns the paths.
		public static string DrawMap(string path, int w = 2048, int h = 1024)
		{
			if (!LandUseBaker.FindPlanet(out CelestialBodyShape shape, out _, out float radius))
			{
				return "Ruins map: no planet";
			}
			LandUseMap map = LandUseMap.Load();
			RuinPlans.Reload();
			RuinPlans plans = RuinPlans.Load();
			Vector3[] dirs = new Vector3[w * h];
			for (int j = 0; j < h; j++)
			{
				float lat = (0.5f - (j + 0.5f) / h) * Mathf.PI;
				for (int i = 0; i < w; i++)
				{
					float lon = ((i + 0.5f) / w - 0.5f) * 2 * Mathf.PI;
					dirs[j * w + i] = new Vector3(Mathf.Cos(lat) * Mathf.Sin(lon), Mathf.Sin(lat), Mathf.Cos(lat) * Mathf.Cos(lon));
				}
			}
			float[] r = LandUseBaker.ReadHeights(shape, dirs, radius);
			Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, false);
			Color32[] pixels = new Color32[w * h];
			for (int j = 0; j < h; j++)
			{
				for (int i = 0; i < w; i++)
				{
					int k = j * w + i;
					float above = r[k] - radius;
					// East minus west for a little relief shading
					float slope = (r[j * w + (i + 1) % w] - r[j * w + (i + w - 1) % w]) * 0.08f;
					Color c = above < 0
						? Color.Lerp(new Color(0.16f, 0.30f, 0.50f), new Color(0.32f, 0.52f, 0.70f), Mathf.Clamp01(1 + above / 60))
						: Color.Lerp(new Color(0.40f, 0.55f, 0.30f), new Color(0.72f, 0.66f, 0.52f), Mathf.Clamp01(above / 350));
					c = RuinWriter.Shade(c, Mathf.Clamp(1 - slope, 0.6f, 1.3f));
					pixels[(h - 1 - j) * w + i] = c;
				}
			}
			tex.SetPixels32(pixels);

			StringBuilder json = new StringBuilder("{\"marks\":[");
			bool first = true;
			void Mark(Vector3 d, string name, string kind, Color colour, int size)
			{
				d = d.normalized;
				float lat = Mathf.Asin(Mathf.Clamp(d.y, -1, 1));
				float lon = Mathf.Atan2(d.x, d.z);
				int px = Mathf.FloorToInt((lon / (2 * Mathf.PI) + 0.5f) * w), py = Mathf.FloorToInt((0.5f - lat / Mathf.PI) * h);
				for (int y = -size; y <= size; y++)
				{
					for (int x = -size; x <= size; x++)
					{
						if (x * x + y * y <= size * size)
						{
							tex.SetPixel(((px + x) % w + w) % w, Mathf.Clamp(h - 1 - (py + y), 0, h - 1), x * x + y * y > (size - 2) * (size - 2) ? Color.black : colour);
						}
					}
				}
				json.Append(first ? "" : ",").Append($"{{\"name\":\"{name}\",\"kind\":\"{kind}\",\"x\":{px},\"y\":{py}}}");
				first = false;
			}

			if (map != null)
			{
				foreach (LandUsePlace place in map.places)
				{
					Color colour = place.kind switch { "post" => new Color(0.3f, 0.9f, 0.4f), "elevator" => Color.yellow, _ => Color.white };
					Mark(map.regions[place.centre].site, place.name, place.kind, colour, place.kind == "city" ? 7 : 5);
				}
			}
			foreach (PlannedRuin ruin in plans?.ruins ?? new List<PlannedRuin>())
			{
				Mark(ruin.Up, ruin.name, "ruin", new Color(0.9f, 0.15f, 0.1f), 8);
			}
			tex.Apply();
			Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
			File.WriteAllBytes(path, tex.EncodeToPNG());
			Object.DestroyImmediate(tex);
			string marks = Path.ChangeExtension(path, ".json");
			File.WriteAllText(marks, json.Append("]}").ToString());
			return $"Ruins map: {path}, marks {marks}";
		}

		/// The planned ground's height under a point of the frame (the nearest grid point's)
		public static float GroundAt(PlannedRuin ruin, float x, float z)
		{
			float best = float.MaxValue, y = 0;
			for (int k = 0; k < ruin.ground.Length / 3; k++)
			{
				float d = new Vector2(ruin.ground[3 * k] - x, ruin.ground[3 * k + 2] - z).sqrMagnitude;
				if (d < best)
				{
					best = d;
					y = ruin.ground[3 * k + 1];
				}
			}

			return y;
		}
	}
}
