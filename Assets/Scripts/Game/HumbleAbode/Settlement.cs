using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using FairWeather;
using GeometryNodes;
using Heliopause.GeometryNodes;
using Unity.Jobs;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace HumbleAbode
{
	/// One abandoned settlement on Humble Abode (a village, or a town's centre and suburbs), built by the pilot town's
	/// method but from the land-use map: a patch frame round each built region, the planet's heights read back, graded
	/// under paths, the square and plots, the planet's triangles cut out (TerrainHoles), the fine ground blended at its
	/// edge, and Fair Weather's buildings and props placed in the frame. Built over several frames: the heights on the
	/// main thread (a GPU read-back per patch), the layout, grading, ground and buildings on a worker thread, the meshes
	/// one a frame, the colliders baked on jobs. SettlementStreamer builds it as the camera comes near and drops it far.
	public class Settlement : MonoBehaviour
	{
		private static readonly int PlanetCentreId = Shader.PropertyToID("_PlanetCentre");
		private static readonly int ToSunId = Shader.PropertyToID("_ToSun");

		public LandUsePlace Place { get; private set; }
		public bool Built { get; private set; }
		public bool Failed { get; private set; }
		public string Report { get; private set; } = "Not built";
		public readonly List<SettlementPatchData> Patches = new();

		/// The one place whose town centre is built by the landscape's Town graph (SettlementGraphs) instead of the
		/// grammar, streamed through the graph as the ruins are (to-do bake-or-stream); null builds every place by the
		/// grammar. A trial: one town until the graph's town is judged against the grammar's
		public static string GraphTown = "Osierport";

		/// A place's heart: the one patch its graph builds (a village's only patch, a town's centre, a city's core)
		private static bool IsHeart(SettlementKind kind) =>
			kind == SettlementKind.Village || kind == SettlementKind.TownCentre || kind == SettlementKind.CityCore;

		/// What the Town graph's stage made and cost, for the place built through it (else empty)
		public string GraphReport { get; private set; } = "";

		/// The largest single stretch of main-thread work while building (ms), for the hitch budget
		public float WorstStepMs { get; private set; }

		private string _worstStep = "";
		private SettlementStreamer _streamer;
		private CelestialBody _body;
		private CelestialBodyGenerator _generator;
		private readonly List<TerrainHoles.Hole> _holes = new();
		private readonly List<Object> _owned = new();
		private readonly List<Light> _lamps = new();
		private readonly List<Transform> _towns = new();
		private System.Func<Vector3, bool> _exclusion;
		private Material _structure;
		private bool _holesAdded;

		/// Each patch's plants by prototype, and the patch's centre (planet space) for distance
		internal readonly List<(Vector3 centre, Dictionary<int, List<Matrix4x4>> trees, Dictionary<int, List<Matrix4x4>> small)> Plants = new();

		/// Patches planned beforehand (a city builds a patch or two at a time, from a plan of the whole city), or null
		private List<SettlementPatch> _planned;

		public void Init(SettlementStreamer streamer, CelestialBody body, CelestialBodyGenerator generator, LandUsePlace place,
			List<SettlementPatch> planned = null, string unit = null)
		{
			_streamer = streamer;
			_body = body;
			_generator = generator;
			Place = place;
			_planned = planned;
			name = place.name + (unit != null ? " " + unit : "");
			gameObject.layer = body.gameObject.layer;
			transform.SetParent(body.transform, false);
			StartCoroutine(Build());
		}

		// ------------------------------------------------------------------------------------------------------------
		// Planning the patches (main thread: heights come from the GPU)

		private IEnumerator Build()
		{
			Stopwatch total = Stopwatch.StartNew();
			Stopwatch step = Stopwatch.StartNew();
			void Mark(string what)
			{
				float ms = (float)step.Elapsed.TotalMilliseconds;
				if (ms > WorstStepMs)
				{
					_worstStep = what;
				}
				WorstStepMs = Mathf.Max(WorstStepMs, ms);
				step.Restart();
			}

			LandUseMap map = _streamer.Map;
			float sea = _generator.GetOceanRadius();
			HashSet<int> built = BuiltRegions(map, Place);
			List<string> skipped = new List<string>();

			// The patches as planned in the editor (SettlementPlans), laid out afresh
			if (_planned == null || _planned.Count == 0)
			{
				Fail("nothing planned (Heliopause > Humble Abode > Plan settlements)");
				yield break;
			}
			List<SettlementPatch> planned = new List<SettlementPatch>();
			foreach (SettlementPatch patch in _planned)
			{
				planned.Add(patch.Fresh());
			}

			// The true heights from the GPU, a step a frame (each read-back stalls for a while)
			List<SettlementPatch> patches = new List<SettlementPatch>();
			foreach (SettlementPatch patch in planned)
			{
				bool[] read = new bool[1];
				yield return ReadTrue(patch.ground, read, Mark, step);
				if (!read[0])
				{
					skipped.Add($"region {patch.region}: height read-back returned nothing");
					continue;
				}

				patches.Add(patch);
			}

			if (patches.Count == 0)
			{
				Fail("no patch fits: " + string.Join("; ", skipped));
				yield break;
			}

			// The rest on a worker thread (for the graph's town, only its ground and pad)
			// A place's own graph (Resources/HumbleAbode/Settlements/<name>) wins; else the trial town's Town graph
			GeometryGraph placeGraph = Resources.Load<GeometryGraph>(SettlementGraphs.PlaceFolder + Place.name);
			SettlementGraphs graphs = placeGraph || Place.name == GraphTown ? SettlementGraphs.Load() : null;
			if (!placeGraph && graphs)
			{
				placeGraph = graphs.town;
			}
			if (graphs && !placeGraph)
			{
				Debug.LogWarning($"Settlement: {Place.name} is to be built by a graph but there is none; built by the grammar");
				graphs = null;
			}
			bool byGraph = graphs;
			ClimateBand band = map.regions[Place.centre].Band;
			SettlementCoarse coarse = _streamer.Coarse;
			Dictionary<string, SettlementProto> protos = _streamer.Protos;
			map.RegionAt(Vector3.up);   // its lookup grid made here, not raced for on the worker
			Task<List<SettlementPatchData>> work = Task.Run(() =>
			{
				List<SettlementPatchData> results = new List<SettlementPatchData>();
				foreach (SettlementPatch patch in patches)
				{
					results.Add(SettlementBuild.Build(patch, coarse, map, built, sea, band, patch.seed, protos, byGraph && IsHeart(patch.kind)));
				}
				return results;
			});
			Mark("start worker");
			Stopwatch workTimer = Stopwatch.StartNew();
			while (!work.IsCompleted)
			{
				yield return null;
			}
			long workMs = workTimer.ElapsedMilliseconds;
			step.Restart();
			if (work.IsFaulted)
			{
				Fail("build failed: " + work.Exception);
				yield break;
			}

			// The graph's town, evaluated on a worker over the patch's own ground
			Dictionary<SettlementPatchData, GraphBuilt> graphBuilt = new Dictionary<SettlementPatchData, GraphBuilt>();
			if (byGraph)
			{
				foreach (SettlementPatchData data in work.Result)
				{
					if (IsHeart(data.patch.kind))
					{
						GraphBuilt made = new GraphBuilt();
						graphBuilt[data] = made;
						Mark("before the graph");
						yield return RunGraph(placeGraph, data, sea, made);
						step.Restart();
					}
				}
			}

			// The meshes, one patch a frame
			_structure = new Material(Shader.Find("HumbleAbode/Structure")) { name = name + " Structure" };
			_owned.Add(_structure);
			List<(Mesh mesh, MeshCollider collider, JobHandle job)> bakes = new List<(Mesh mesh, MeshCollider collider, JobHandle job)>();
			long triangles = 0;
			int buildings = 0;
			int patchNumber = 0;
			foreach (SettlementPatchData data in work.Result)
			{
				Patches.Add(data);
				string part = PartName(data.patch.kind, patchNumber++, _planned.Count > 1);
				string label = name + " " + part;
				Mesh groundMesh = new Mesh { name = label + " Ground", hideFlags = HideFlags.DontSave, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
				groundMesh.vertices = data.ground.vertices;
				groundMesh.normals = data.ground.normals;
				groundMesh.tangents = data.ground.tangents;
				groundMesh.SetUVs(0, data.ground.shading);
				groundMesh.SetTriangles(data.ground.triangles, 0);
				groundMesh.RecalculateBounds();
				_owned.Add(groundMesh);
				Mark("ground mesh");
				yield return null;
				step.Restart();
				Mesh colliderMesh = new Mesh { name = label + " Ground Collider", hideFlags = HideFlags.DontSave, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
				colliderMesh.vertices = data.collider.vertices;
				colliderMesh.SetTriangles(data.collider.triangles, 0);
				colliderMesh.RecalculateBounds();
				_owned.Add(colliderMesh);

				GameObject ground = new GameObject(label + " Ground") { layer = _generator.gameObject.layer };
				ground.transform.SetParent(_generator.transform, false);
				ground.AddComponent<MeshFilter>().sharedMesh = groundMesh;
				MeshRenderer groundRenderer = ground.AddComponent<MeshRenderer>();
				groundRenderer.sharedMaterial = _generator.TerrainMaterial;
				// It cast its shadow onto itself (the whole patch drew dark by day); gentle ground casts nothing worth it
				groundRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
				GameObject groundCollider = new GameObject(label + " Ground Collider") { layer = _generator.gameObject.layer };
				groundCollider.transform.SetParent(_generator.transform, false);
				MeshCollider gc = groundCollider.AddComponent<MeshCollider>();
				gc.enabled = false;
				_owned.Add(ground);
				_owned.Add(groundCollider);
				bakes.Add((colliderMesh, gc, new BakeJob(colliderMesh.GetInstanceID()).Schedule()));
				triangles += data.ground.triangles.Length / 3;
				Mark("ground meshes");
				yield return null;
				step.Restart();

				// The patch's own object (the settlement > Centre > Buildings, Hero, Pad, Lamps), in its local space
				Transform town = new GameObject(part) { layer = _body.gameObject.layer }.transform;
				town.SetParent(transform, false);
				town.localPosition = data.origin;
				town.localRotation = data.rotation;
				_owned.Add(town.gameObject);
				_towns.Add(town);
				Transform buildingsGroup = Group(town, "Buildings");
				for (int piece = 0; piece < data.kits.Count; piece++)
				{
					// One piece a frame
					if (piece > 0)
					{
						Mark("buildings mesh");
						yield return null;
						step.Restart();
					}

					MeshKit kit = data.kits[piece];
					Mesh townMesh = new Mesh { name = $"{label} Buildings {piece + 1}", hideFlags = HideFlags.DontSave };
					townMesh.indexFormat = kit.Vertices.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
					townMesh.SetVertices(kit.Vertices);
					townMesh.SetColors(kit.Colours);
					townMesh.SetUVs(0, kit.Uvs);
					townMesh.SetNormals(data.kitNormals[piece]);
					townMesh.SetTriangles(kit.Triangles, 0);
					townMesh.RecalculateBounds();
					_owned.Add(townMesh);
					triangles += MeshPiece(buildingsGroup, $"Buildings {piece + 1}", townMesh, bakes);
				}

				if (data.heroKit != null)
				{
					Mark("buildings mesh");
					yield return null;
					step.Restart();
					MeshKit hero = data.heroKit;
					Mesh heroMesh = new Mesh { name = $"{label} {data.heroName}", hideFlags = HideFlags.DontSave };
					heroMesh.indexFormat = hero.Vertices.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
					heroMesh.SetVertices(hero.Vertices);
					heroMesh.SetColors(hero.Colours);
					heroMesh.SetUVs(0, hero.Uvs);
					heroMesh.SetNormals(data.heroNormals);
					heroMesh.SetTriangles(hero.Triangles, 0);
					heroMesh.RecalculateBounds();
					_owned.Add(heroMesh);
					triangles += MeshPiece(Group(town, "Hero"), data.heroName, heroMesh, bakes);
					HeroName = data.heroName;
				}

				buildings += data.buildings;

				Mark("buildings mesh");
				yield return null;
				step.Restart();
				Transform lamps = data.lamps.Count > 0 ? Group(town, "Lamps") : null;
				for (int k = 0; k < data.lamps.Count; k++)
				{
					Lamp(lamps, data.lamps[k], $"Lamp {k + 1}");
				}
				if (data.patch.hasPad)
				{
					Pad(town, data);
				}
				if (graphBuilt.TryGetValue(data, out GraphBuilt fromGraph))
				{
					Mark("lamps and plants");
					yield return null;
					step.Restart();
					GraphStats stats = new GraphStats();
					yield return MakeGraphTown(town, label, graphs, fromGraph, Mark, step, stats);
					triangles += stats.Triangles;
					GraphReport = fromGraph.Error ?? $"Town graph: {stats.Triangles / 1000f:F1}k triangles in {stats.Meshes} meshes, {stats.Colliders} box colliders, " +
					              $"{stats.Lamps} lamps; graph {fromGraph.GraphMs} ms and realise/split {fromGraph.SplitMs} ms on workers";
				}
				Plants.Add((data.origin, Group(data.plants, true), Group(data.plants, false)));
				Mark("lamps and plants");
				yield return null;
				step.Restart();
			}

			// The colliders once baked, then the holes under the new ground, then the wild kept off it
			foreach ((Mesh mesh, MeshCollider collider, JobHandle job) bake in bakes)
			{
				while (!bake.job.IsCompleted)
				{
					yield return null;
				}
				step.Restart();
				JobHandle job = bake.job;
				job.Complete();
				bake.collider.sharedMesh = bake.mesh;
				bake.collider.enabled = true;
				Mark("collider");
			}

			foreach (SettlementPatchData data in Patches)
			{
				_holes.Add(data.patch.frame.Hole(data.patch.hole));
			}
			TerrainHoles.AddRange(_body, _holes);
			_holesAdded = true;
			List<(PatchFrame frame, Rect rect)> frames = new List<(PatchFrame frame, Rect rect)>();
			foreach (SettlementPatchData data in Patches)
			{
				Rect h = data.patch.hole;
				frames.Add((data.patch.frame, new Rect(h.xMin - 10, h.yMin - 10, h.width + 20, h.height + 20)));
			}

			_exclusion = point =>
			{
				Vector3 d = point.normalized;
				foreach ((PatchFrame frame, Rect rect) in frames)
				{
					if (Vector3.Dot(d, frame.Centre) > 0.9f && rect.Contains(frame.ToMap(d)))
					{
						return true;
					}
				}

				return false;
			};
			WildScatter.Exclusions.Add(_exclusion);
			Physics.SyncTransforms();
			Mark("holes");

			int plants = 0;
			foreach (SettlementPatchData data in Patches)
			{
				plants += data.plants.Count;
			}
			Report = $"{name} ({Place.kind}, {map.regions[Place.centre].Band}): {Patches.Count} patches, {buildings} buildings, " +
			         $"{plants} plants, {_lamps.Count} lamps running, {triangles / 1000}k triangles" +
			         (HeroName != null ? $", hero {HeroName}" : "") + (PadLevel > 0 ? $", {PadName}" : "") + $"; worker {workMs} ms, " +
			         $"all {total.ElapsedMilliseconds} ms over frames, worst main-thread step {WorstStepMs:F1} ms ({_worstStep})" +
			         (skipped.Count > 0 ? "; skipped " + string.Join("; ", skipped) : "") + (GraphReport != "" ? "; " + GraphReport : "");
			Debug.Log("Settlement: " + Report);
			// Dissolve the buildings in rather than let them pop; the plants follow once they have
			// foreach (var town in _towns) Appear.On(town.gameObject, AppearSeconds);   // waits on Appear.cs compiling in Unity
			PlantsFrom = Time.time + AppearSeconds;
			Built = true;
		}

		/// The regions of a place that get built on (the rest, its farmland, is the wild's)
		public static HashSet<int> BuiltRegions(LandUseMap map, LandUsePlace place)
		{
			HashSet<int> built = new HashSet<int>();
			foreach (int r in place.regions)
			{
				if (KindOf(map.regions[r].Use) != null)
				{
					built.Add(r);
				}
			}

			return built;
		}

		public static SettlementKind? KindOf(LandUse use) => use switch
		{
			LandUse.Village => SettlementKind.Village,
			LandUse.TownCentre => SettlementKind.TownCentre,
			LandUse.Suburb => SettlementKind.Suburb,
			LandUse.CityCore => SettlementKind.CityCore,
			LandUse.CityDistrict => SettlementKind.CityDistrict,
			LandUse.CityPark => SettlementKind.CityPark,
			_ => null,
		};

		/// Every patch of a place, planned in a fixed order (the centre first, it gets the room it wants, then the rest
		/// nearest it first), each kept to its half of the way to the next built region and clear of the room already
		/// taken. Only the coarse mesh is read, so it runs on a worker thread; each patch gets its own seed from the
		/// place's name and its order, so a patch built alone (a city's) is the same as when built with the rest
		public static List<SettlementPatch> PlanPatches(LandUseMap map, LandUsePlace place, PlanetLandUse.HeightReader heights, float sea,
			float radius, List<(PatchFrame frame, Rect outer)> claims, List<string> skipped)
		{
			HashSet<int> built = BuiltRegions(map, place);
			Vector3 centreSite = map.regions[place.centre].site;
			List<int> order = new List<int>(built);
			order.Remove(place.centre);
			order.Sort((a, b) => Vector3.Dot(map.regions[b].site, centreSite).CompareTo(Vector3.Dot(map.regions[a].site, centreSite)));
			order.Insert(0, place.centre);
			int seed = Hash(place.name);
			List<SettlementPatch> patches = new List<SettlementPatch>();
			foreach (int region in order)
			{
				SettlementKind kind = KindOf(map.regions[region].Use) ?? SettlementKind.Suburb;
				float nearest = float.MaxValue;
				foreach (int other in built)
				{
					if (other == region)
					{
						continue;
					}
					float angle = Mathf.Acos(Mathf.Clamp(Vector3.Dot(map.regions[other].site.normalized, map.regions[region].site.normalized), -1, 1));
					nearest = Mathf.Min(nearest, angle * radius);
				}

				// A city's patches all take the core's axes, so their squares sit side by side like blocks, not turned
				// against each other (turned, half of them found no room)
				Vector3? axis = place.kind == "city" && patches.Count > 0 ? patches[0].frame.East : null;
				SettlementPatch patch = Plan(map, region, kind, sea, radius, claims, nearest / 2 - SettlementPatch.Edge - 5, heights, out string why, axis);
				if (patch == null)
				{
					lock (skipped)
					{
						skipped.Add($"{map.regions[region].label} {region}: {why}");
					}
					continue;
				}

				patch.seed = seed + 7919 * patches.Count;
				claims.Add((patch.frame, patch.ground.Outer));
				patches.Add(patch);
			}

			return patches;
		}

		private void Fail(string why)
		{
			Failed = true;
			Report = $"{Place.name}: {why}";
			Debug.LogWarning("Settlement: " + Report);
		}

		private static Dictionary<int, List<Matrix4x4>> Group(List<SettlementPlant> plants, bool trees)
		{
			Dictionary<int, List<Matrix4x4>> groups = new Dictionary<int, List<Matrix4x4>>();
			foreach (SettlementPlant plant in plants)
			{
				if (plant.tree != trees)
				{
					continue;
				}
				if (!groups.TryGetValue(plant.proto, out List<Matrix4x4> list))
				{
					groups[plant.proto] = list = new List<Matrix4x4>();
				}
				list.Add(plant.matrix);
			}

			return groups;
		}

		/// A patch for a region, or null (and why): a probe of its heights turns the frame to the lie of the land (x
		/// along the contour, y uphill) and moves its centre onto the gentle, dry ground near the site; the hole is as
		/// big as the kind wants, cut back where it would meet room already taken
		private static SettlementPatch Plan(LandUseMap map, int region, SettlementKind kind, float sea, float radius,
			List<(PatchFrame frame, Rect outer)> claims, float maxHalf, PlanetLandUse.HeightReader heights, out string why, Vector3? axis = null)
		{
			why = "";
			Vector3 site = map.regions[region].site.normalized;
			Vector3 east = Vector3.Cross(Vector3.up, site);
			if (east.sqrMagnitude < 1e-6f)
			{
				east = Vector3.right;
			}
			PatchFrame probeFrame = new PatchFrame(site, east, radius);
			PatchGround probe = new PatchGround(probeFrame, new Rect(-200, -200, 400, 400), 0, 1, 10);
			Vector3[] probeDirections = new Vector3[probe.Nx * probe.Ny];
			for (int j = 0; j < probe.Ny; j++)
			{
				for (int i = 0; i < probe.Nx; i++)
				{
					probeDirections[probe.Index(i, j)] = probeFrame.Direction(probe.X(i), probe.Y(j));
				}
			}
			probe.True = heights(probeDirections);

			// The lie of the land: a plane fitted to the heights within 150 m
			double sx = 0, sy = 0, sh = 0, sxx = 0, syy = 0, sxy = 0, sxh = 0, syh = 0;
			int n = 0;
			for (int j = 0; j < probe.Ny; j++)
			{
				for (int i = 0; i < probe.Nx; i++)
				{
					float x = probe.X(i), y = probe.Y(j);
					if (x * x + y * y > 150 * 150)
					{
						continue;
					}
					double h = probe.True[probe.Index(i, j)];
					sx += x; sy += y; sh += h; sxx += x * x; syy += y * y; sxy += x * y; sxh += x * h; syh += y * h;
					n++;
				}
			}

			// Centred least squares for the two slopes
			double mx = sx / n, my = sy / n, mh = sh / n;
			double cxx = sxx / n - mx * mx, cyy = syy / n - my * my, cxy = sxy / n - mx * my, cxh = sxh / n - mx * mh, cyh = syh / n - my * mh;
			double det = cxx * cyy - cxy * cxy;
			Vector2 gradient = det > 1e-6 ? new Vector2((float)((cxh * cyy - cyh * cxy) / det), (float)((cyh * cxx - cxh * cxy) / det)) : Vector2.zero;
			Vector2 along = gradient.magnitude > 0.01f ? new Vector2(gradient.y, -gradient.x).normalized : Vector2.right;

			// The gentle, dry ground of the region near the site
			Vector2 sum = Vector2.zero;
			int count = 0;
			for (int j = 1; j < probe.Ny - 1; j++)
			{
				for (int i = 1; i < probe.Nx - 1; i++)
				{
					float x = probe.X(i), y = probe.Y(j);
					if (x * x + y * y > 110 * 110)
					{
						continue;
					}
					float h = probe.True[probe.Index(i, j)];
					if (h < sea + 4)
					{
						continue;
					}
					float dx = probe.True[probe.Index(i + 1, j)] - probe.True[probe.Index(i - 1, j)];
					float dy = probe.True[probe.Index(i, j + 1)] - probe.True[probe.Index(i, j - 1)];
					if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)) / 20 > 0.18f)
					{
						continue;
					}
					if (map.RegionAt(probeFrame.Direction(x, y)) != region)
					{
						continue;
					}
					sum += new Vector2(x, y);
					count++;
				}
			}

			if (count < 8)
			{
				why = $"too little gentle dry ground ({count} probes)";
				return null;
			}

			Vector2 centre = sum / count;
			PatchFrame frame = new PatchFrame(probeFrame.Direction(centre.x, centre.y), axis ?? probeFrame.East * along.x + probeFrame.North * along.y, radius);

			// How big: the inner ground the kind wants, plus the edge and blend round it
			Vector2 wanted = kind switch
			{
				SettlementKind.Village => new Vector2(115, 85),
				SettlementKind.TownCentre => new Vector2(140, 130),
				SettlementKind.CityCore => new Vector2(160, 150),
				SettlementKind.CityDistrict => new Vector2(130, 120),
				SettlementKind.CityPark => new Vector2(120, 100),
				_ => new Vector2(100, 75),
			};
			float margin0 = SettlementPatch.Edge + SettlementPatch.Blend;
			wanted = Vector2.Min(wanted, Vector2.one * Mathf.Max(40, maxHalf - margin0));
			float margin = SettlementPatch.Edge + SettlementPatch.Blend;
			Rect hole = new Rect(-wanted.x - margin, -wanted.y - margin, 2 * (wanted.x + margin), 2 * (wanted.y + margin));
			const float minInner = 35;
			float keep = minInner + margin;
			// The room already taken nearby, each as a turned rectangle in this frame's map (with 4 m to spare)
			List<(Vector2 centre, Vector2 front, Vector2 half)> others = new List<(Vector2 centre, Vector2 front, Vector2 half)>();
			foreach ((PatchFrame other, Rect outer) in claims)
			{
				if (Vector3.Dot(other.Centre, frame.Centre) < Mathf.Cos(2000 / radius))
				{
					continue;
				}
				Vector2 c0 = frame.ToMap(other.Direction(outer.xMin, outer.yMin));
				Vector2 c1 = frame.ToMap(other.Direction(outer.xMax, outer.yMin));
				Vector2 c3 = frame.ToMap(other.Direction(outer.xMin, outer.yMax));
				Vector2 c2 = frame.ToMap(other.Direction(outer.xMax, outer.yMax));
				others.Add(((c0 + c1 + c2 + c3) / 4, (c3 - c0).normalized, new Vector2((c1 - c0).magnitude / 2 + 4, (c3 - c0).magnitude / 2 + 4)));
			}

			bool Hits(Rect h)
			{
				Rect outer = Grow(h, SettlementPatch.Edge);
				foreach ((Vector2 c, Vector2 f, Vector2 half) in others)
				{
					if (SettlementLayout.Overlap(outer.center, Vector2.up, outer.size / 2, c, f, half))
					{
						return true;
					}
				}

				return false;
			}

			// Cut back one side at a time, the one that loses least, until clear, keeping the inner ground at least
			// minInner from the centre
			for (int round = 0; round < 4 && Hits(hole); round++)
			{
				float best = -1f;
				Rect bestHole = hole;
				for (int side = 0; side < 4; side++)
				{
					float Get(Rect r) => side switch { 0 => r.xMax, 1 => -r.xMin, 2 => r.yMax, _ => -r.yMin };
					Rect Set(Rect r, float v) => side switch
					{
						0 => Rect.MinMaxRect(r.xMin, r.yMin, v, r.yMax),
						1 => Rect.MinMaxRect(-v, r.yMin, r.xMax, r.yMax),
						2 => Rect.MinMaxRect(r.xMin, r.yMin, r.xMax, v),
						_ => Rect.MinMaxRect(r.xMin, -v, r.xMax, r.yMax),
					};
					float lo = keep, hi = Get(hole);
					if (hi <= lo || Hits(Set(hole, lo)))
					{
						continue;
					}
					for (int k = 0; k < 12; k++)
					{
						float mid = (lo + hi) / 2;
						if (Hits(Set(hole, mid)))
						{
							hi = mid;
						}
						else
						{
							lo = mid;
						}
					}

					Rect cut = Set(hole, lo);
					if (cut.width * cut.height > best)
					{
						best = cut.width * cut.height;
						bestHole = cut;
					}
				}

				if (best < 0)
				{
					break;
				}
				hole = bestHole;
			}

			if (Hits(hole))
			{
				why = "no room between the patches round it";
				return null;
			}

			SettlementPatch patch = new SettlementPatch { region = region, kind = kind, frame = frame, hole = hole, step = kind == SettlementKind.Suburb ? 3 : 2 };
			patch.ground = new PatchGround(frame, hole, SettlementPatch.Edge, SettlementPatch.Blend, patch.step);
			return patch;
		}

		/// PatchGround.ReadTrue spread over frames: the generator's warm-up dispatch, the heights, the shading data
		private IEnumerator ReadTrue(PatchGround g, bool[] ok, System.Action<string> mark, Stopwatch step)
		{
			CelestialBodyShape shape = _generator.body.shape;
			CelestialBodyShading shading = _generator.body.shading;
			Vector3[] directions = new Vector3[g.Nx * g.Ny];
			for (int j = 0; j < g.Ny; j++)
			{
				for (int i = 0; i < g.Nx; i++)
				{
					directions[g.Index(i, j)] = g.Frame.Direction(g.X(i), g.Y(j));
				}
			}

			ComputeBuffer buffer = null;
			try
			{
				// The generator's workaround: the first dispatch after a while can read back zeros, so run one first
				ComputeHelper.CreateStructuredBuffer(ref buffer, new[] { Vector3.up });
				shape.CalculateHeights(buffer);
				mark("warm-up dispatch");
				yield return null;
				step.Restart();
				ComputeHelper.CreateStructuredBuffer(ref buffer, directions);
				float[] heights = shape.CalculateHeights(buffer);
				mark("heights read-back");
				yield return null;
				step.Restart();
				shading.Initialize(shape);
				g.TrueShading = shading.GenerateShadingData(buffer);
				g.True = new float[heights.Length];
				float scale = _generator.BodyScale;
				for (int k = 0; k < heights.Length; k++)
				{
					g.True[k] = heights[k] * scale;
				}
				g.Graded = (float[])g.True.Clone();
				ok[0] = heights.Length > 0 && heights[0] > 0.5f;
				mark("shading read-back");
			}
			finally
			{
				ComputeHelper.Release(buffer);
				shape.ReleaseBuffers();
				shading.ReleaseBuffers();
			}
		}

		private static Rect Grow(Rect r, float by) => new(r.xMin - by, r.yMin - by, r.width + 2 * by, r.height + 2 * by);

		public static int Hash(string s)
		{
			unchecked
			{
				int h = (int)2166136261;
				foreach (char c in s)
				{
					h = (h ^ c) * 16777619;
				}
				return h & 0x7fffffff;
			}
		}

		// ------------------------------------------------------------------------------------------------------------
		// Running

		/// What a patch is called in the hierarchy: its kind, numbered where a place has several
		private static string PartName(SettlementKind kind, int number, bool numbered) => kind switch
		{
			SettlementKind.Village => "Village",
			SettlementKind.TownCentre => "Centre",
			SettlementKind.CityCore => "Core",
			SettlementKind.CityDistrict => numbered ? $"District {number}" : "District",
			SettlementKind.CityPark => numbered ? $"Park {number}" : "Park",
			_ => numbered ? $"Suburb {number}" : "Suburb",
		};

		/// An empty object grouping what's under it, in its parent's space
		private Transform Group(Transform parent, string groupName)
		{
			Transform group = new GameObject(groupName) { layer = _body.gameObject.layer }.transform;
			group.SetParent(parent, false);
			return group;
		}

		/// A drawn mesh with its collider (on a child of its own: added beside the MeshFilter it would take the mesh and
		/// cook it at once), baked on a job; returns its triangles
		private int MeshPiece(Transform parent, string pieceName, Mesh mesh, List<(Mesh mesh, MeshCollider collider, JobHandle job)> bakes)
		{
			GameObject holder = new GameObject(pieceName) { layer = _body.gameObject.layer };
			holder.transform.SetParent(parent, false);
			holder.AddComponent<MeshFilter>().sharedMesh = mesh;
			holder.AddComponent<MeshRenderer>().sharedMaterial = _structure;
			GameObject collider = new GameObject(pieceName + " Collider") { layer = _body.gameObject.layer };
			collider.transform.SetParent(holder.transform, false);
			MeshCollider mc = collider.AddComponent<MeshCollider>();
			mc.enabled = false;
			bakes.Add((mesh, mc, new BakeJob(mesh.GetInstanceID()).Schedule()));
			return mesh.triangles.Length / 3;
		}

		// ------------------------------------------------------------------------------------------------------------
		// The town through the landscape's Town graph

		/// What the Town graph made for a patch (on workers) and what it cost
		private class GraphBuilt
		{
			public List<MeshArrays> Meshes;
			public List<IColliderData> Colliders;
			public List<PointLightData> Lights;
			public long GraphMs, SplitMs;
			public string Error;
		}

		/// What its objects came to
		private class GraphStats
		{
			public int Triangles, Meshes, Colliders, Lamps;
		}

		/// The Town graph evaluated over a patch: its ground (the patch's, in the patch's local space) as the
		/// evaluation-wide Ground every node standing things on the ground reads, its Centre the patch's centre, and
		/// Biome At answering the town wherever the patch's inner ground is dry and off the pad (the global source
		/// put back once it's done); then realised, its near level kept and split by material on a worker
		private IEnumerator RunGraph(GeometryGraph graph, SettlementPatchData data, float sea, GraphBuilt into)
		{
			SettlementPatch p = data.patch;
			PatchGround g = p.ground;
			Rect inner = g.Inner;
			Vector3 origin = data.origin;
			Quaternion rotation = data.rotation;
			// The ground's vertices are in the generator's space (the unit sphere, scaled by its transform)
			Matrix4x4 toBody = _body.transform.worldToLocalMatrix * _generator.transform.localToWorldMatrix;
			Task<MeshData> groundTask = Task.Run(() => LocalGround(data, toBody));
			while (!groundTask.IsCompleted)
			{
				yield return null;
			}
			if (groundTask.IsFaulted)
			{
				into.Error = "Town graph: its ground failed: " + groundTask.Exception;
				yield break;
			}

			int town = (int)LandscapeMap.Biome.TownCentre;
			int open = (int)LandscapeMap.Biome.Grassland;
			BiomeAtNode.BiomeSource source = (position, _) =>
			{
				Vector2 at = p.frame.ToMap((origin + rotation * position).normalized);
				return inner.Contains(at) && !p.OnPad(at, 4) && g.TrueHeight(at.x, at.y) > sea + 1.5f ? town : open;
			};
			BiomeAtNode.BiomeSource previous = BiomeAtNode.Source;
			BiomeAtNode.Source = source;
			Stopwatch watch = Stopwatch.StartNew();
			GraphJob job = GraphJob.Start(graph, new Dictionary<string, object> { ["Centre"] = Vector3.zero, ["Seed"] = p.seed }, Matrix4x4.identity, null, true, null,
				GraphContext.With(null, FoundationNode.GroundContext, new Geometry { Mesh = groundTask.Result }));
			try
			{
				while (!job.IsDone)
				{
					yield return null;
				}
			}
			finally
			{
				if (BiomeAtNode.Source == source)
				{
					BiomeAtNode.Source = previous;
				}
			}
			into.GraphMs = watch.ElapsedMilliseconds;
			GraphResult result = job.Result;
			if (result == null || !result.Ok)
			{
				into.Error = "Town graph failed: " + (job.Failure?.Message ?? (result == null ? "no result" : string.Join("; ", result.Errors)));
				Debug.LogWarning($"Settlement: {name}: {into.Error}");
				yield break;
			}

			watch.Restart();
			Task split = Task.Run(() =>
			{
				Geometry realised = RealizeInstancesNode.Realize(result.Geometry, 0);
				into.Meshes = MeshArrays.Split(realised.Mesh, 0);
				into.Colliders = new List<IColliderData>(realised.Colliders);
				into.Lights = new List<PointLightData>(realised.Lights);
			});
			while (!split.IsCompleted)
			{
				yield return null;
			}
			into.SplitMs = watch.ElapsedMilliseconds;
			if (split.IsFaulted)
			{
				into.Error = "Town graph: its meshes failed: " + split.Exception;
				Debug.LogWarning($"Settlement: {name}: {into.Error}");
			}
		}

		/// The patch's ground (its drawn surface) carried from the generator's space into the patch's local space,
		/// where the graph builds
		private static MeshData LocalGround(SettlementPatchData data, Matrix4x4 toBody)
		{
			MeshData m = new MeshData();
			Quaternion toLocal = Quaternion.Inverse(data.rotation);
			foreach (Vector3 v in data.ground.vertices)
			{
				m.AddPoint(toLocal * (toBody.MultiplyPoint3x4(v) - data.origin));
			}
			int[] t = data.ground.triangles;
			for (int k = 0; k + 2 < t.Length; k += 3)
			{
				m.AddFace(t[k], t[k + 1], t[k + 2]);
			}
			return m;
		}

		/// The graph's town as objects under the patch's: Town Graph &gt; Buildings, Plants, Earth (a mesh per material
		/// piece), Colliders and Lamps (real lights), over frames
		private IEnumerator MakeGraphTown(Transform town, string label, SettlementGraphs graphs, GraphBuilt built,
			System.Action<string> mark, Stopwatch step, GraphStats stats)
		{
			if (built.Error != null || built.Meshes == null)
			{
				yield break;
			}
			Transform root = Group(town, "Town Graph");
			string[] slots = { "Buildings", "Plants", "Earth" };
			Material[] materials = { _structure, graphs.plants ? graphs.plants : _structure, graphs.earth ? graphs.earth : _structure };
			Dictionary<int, Transform> groups = new Dictionary<int, Transform>();
			int[] numbers = new int[slots.Length];
			foreach (MeshArrays arrays in built.Meshes)
			{
				int slot = Mathf.Clamp(arrays.Material, 0, slots.Length - 1);
				if (!groups.TryGetValue(slot, out Transform group))
				{
					groups[slot] = group = Group(root, slots[slot]);
				}
				string pieceName = $"{slots[slot]} {++numbers[slot]}";
				Mesh mesh = arrays.ToMesh($"{label} Town Graph {pieceName}");
				_owned.Add(mesh);
				GameObject go = new GameObject(pieceName) { layer = _body.gameObject.layer };
				go.transform.SetParent(group, false);
				go.AddComponent<MeshFilter>().sharedMesh = mesh;
				go.AddComponent<MeshRenderer>().sharedMaterial = materials[slot];
				stats.Triangles += arrays.Triangles.Count / 3;
				stats.Meshes++;
				mark("graph mesh");
				yield return null;
				step.Restart();
			}

			Transform colliders = built.Colliders.Count > 0 ? Group(root, "Colliders") : null;
			foreach (IColliderData collider in built.Colliders)
			{
				if (stats.Colliders > 0 && stats.Colliders % 40 == 0)
				{
					mark("graph colliders");
					yield return null;
					step.Restart();
				}
				GameObject go = new GameObject(string.IsNullOrEmpty(collider.Name) ? "Box" : collider.Name) { layer = _body.gameObject.layer };
				go.transform.SetParent(colliders, false);
				collider.Build(go);
				stats.Colliders++;
			}

			Transform lamps = built.Lights.Count > 0 ? Group(root, "Lamps") : null;
			foreach (PointLightData light in built.Lights)
			{
				Lamp(lamps, light.Position, $"Lamp {++stats.Lamps}", light.Range, light.Intensity, light.Color);
			}
			mark("graph colliders and lamps");
		}

		/// The landing pad built into the patch: the baked Landing Pad graph (LandingPadKit) on its graded ground, its
		/// deck drawn, two turned boxes to park on (flat and simple for the ship), and its edge lights, named after the
		/// settlement
		private void Pad(Transform town, SettlementPatchData data)
		{
			LandingPadKit kit = LandingPadKit.Load();
			if (!kit)
			{
				Debug.LogWarning($"Settlement: {name} has a pad but no Landing Pad kit (Heliopause > Humble Abode > Bake landing pad)");
				return;
			}
			Transform pad = new GameObject(data.patch.padName ?? Place.name + " Pad") { layer = _body.gameObject.layer }.transform;
			pad.SetParent(town, false);
			pad.localPosition = data.padOrigin;
			pad.localRotation = data.padRotation;
			GameObject deck = new GameObject("Deck") { layer = _body.gameObject.layer };
			deck.transform.SetParent(pad, false);
			deck.AddComponent<MeshFilter>().sharedMesh = kit.Deck(data.patch.seed);
			deck.AddComponent<MeshRenderer>().sharedMaterial = _structure;
			// The deck's round collider (a convex mesh over the whole disc); a kit baked before it has boxes
			if (kit.deckCollider)
			{
				GameObject solid = new GameObject("Deck Collider") { layer = _body.gameObject.layer };
				solid.transform.SetParent(pad, false);
				solid.AddComponent<MeshCollider>().sharedMesh = kit.deckCollider;
				solid.GetComponent<MeshCollider>().convex = true;
			}
			for (int k = 0; k < kit.boxes.Count && !kit.deckCollider; k++)
			{
				LandingPadKit.Box b = kit.boxes[k];
				GameObject box = new GameObject($"Deck Collider {k + 1}") { layer = _body.gameObject.layer };
				box.transform.SetParent(pad, false);
				box.transform.localPosition = b.centre;
				box.transform.localRotation = b.rotation;
				box.AddComponent<BoxCollider>().size = b.size;
			}
			Transform lights = Group(pad, "Pad Lights");
			for (int k = 0; k < kit.lights.Count; k++)
			{
				Lamp(lights, kit.lights[k], $"Pad Light {k + 1}", kit.lightRange, kit.lightIntensity, kit.lightColour);
			}

			PadLevel = data.padLevel + LandingPads.Top;
			PadName = pad.name;
		}

		/// The hero building's name, if the settlement has one built
		public string HeroName { get; private set; }

		/// The pad's name, if one is built
		public string PadName { get; private set; }

		/// How long the buildings take to dissolve in, and when the plants start to be drawn (after that)
		public const float AppearSeconds = 1.5f;
		public float PlantsFrom { get; private set; }

		/// The built pad's top above the planet's centre (m), or 0
		public float PadLevel { get; private set; }

		/// A real light under one of the few lamps still running, on at night
		private void Lamp(Transform parent, Vector3 local, string lampName, float range = 16, float intensity = 1.6f, Color? colour = null)
		{
			GameObject go = new GameObject(lampName) { layer = _body.gameObject.layer };
			go.transform.SetParent(parent, false);
			go.transform.localPosition = local;
			Light light = go.AddComponent<Light>();
			light.type = LightType.Point;
			light.range = range;
			light.intensity = intensity;
			light.color = colour ?? new Color(1f, 0.86f, 0.66f);
			light.shadows = LightShadows.None;
			light.enabled = false;
			_lamps.Add(light);
		}

		private void LateUpdate()
		{
			if (!Built || !_structure || _towns.Count == 0)
			{
				return;
			}
			Vector3 centre = _body.transform.position;
			Transform sun = _streamer.Sun;
			Vector3 toSun = sun ? (sun.position - centre).normalized : Vector3.zero;
			_structure.SetVector(PlanetCentreId, centre);
			_structure.SetVector(ToSunId, toSun);
			Vector3 up = (_towns[0].position - centre).normalized;
			bool night = sun && Vector3.Dot(up, toSun) < 0.05f;
			foreach (Light lamp in _lamps)
			{
				lamp.enabled = night;
			}
		}

		private void OnDestroy()
		{
			if (_holesAdded && _body)
			{
				TerrainHoles.RemoveRange(_body, _holes);
			}
			if (_exclusion != null)
			{
				WildScatter.Exclusions.Remove(_exclusion);
			}
			foreach (Object o in _owned)
			{
				if (o)
				{
					Destroy(o);
				}
			}
		}
	}
}
