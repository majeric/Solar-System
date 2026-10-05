using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using FairWeather;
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
			name = "Settlement " + place.name + (unit != null ? " " + unit : "");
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
			float radius = _body.radius;
			HashSet<int> built = BuiltRegions(map, Place);
			List<string> skipped = new List<string>();

			// The patches: planned already (a city's, one or a few at a time) or planned now on a worker thread from the
			// planet's coarse mesh (no read-back needed for the lie of the land)
			List<SettlementPatch> planned;
			if (_planned != null)
			{
				planned = new List<SettlementPatch>();
				foreach (SettlementPatch patch in _planned)
				{
					planned.Add(patch.Fresh());
				}
			}
			else
			{
				List<(PatchFrame frame, Rect outer)> claims = Claims(_body);
				SettlementCoarse coarseNow = _streamer.Coarse;
				Task<List<SettlementPatch>> planning = Task.Run(() => PlanPatches(map, Place, coarseNow, sea, radius, claims, skipped));
				Mark("plan");
				while (!planning.IsCompleted)
				{
					yield return null;
				}
				step.Restart();
				if (planning.IsFaulted)
				{
					Fail("planning failed: " + planning.Exception);
					yield break;
				}

				planned = planning.Result;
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

			// The rest on a worker thread
			ClimateBand band = map.regions[Place.centre].Band;
			SettlementCoarse coarse = _streamer.Coarse;
			Dictionary<string, SettlementProto> protos = _streamer.Protos;
			map.RegionAt(Vector3.up);   // its lookup grid made here, not raced for on the worker
			Task<List<SettlementPatchData>> work = Task.Run(() =>
			{
				List<SettlementPatchData> results = new List<SettlementPatchData>();
				foreach (SettlementPatch patch in patches)
				{
					results.Add(SettlementBuild.Build(patch, coarse, map, built, sea, band, patch.seed, protos));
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

			// The meshes, one patch a frame
			_structure = new Material(Shader.Find("HumbleAbode/Structure")) { name = name + " Structure" };
			_owned.Add(_structure);
			List<(Mesh mesh, MeshCollider collider, JobHandle job)> bakes = new List<(Mesh mesh, MeshCollider collider, JobHandle job)>();
			long triangles = 0;
			int buildings = 0;
			foreach (SettlementPatchData data in work.Result)
			{
				Patches.Add(data);
				Mesh groundMesh = new Mesh { name = name + " Ground", hideFlags = HideFlags.DontSave, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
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
				Mesh colliderMesh = new Mesh { name = name + " Ground Collider", hideFlags = HideFlags.DontSave, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
				colliderMesh.vertices = data.collider.vertices;
				colliderMesh.SetTriangles(data.collider.triangles, 0);
				colliderMesh.RecalculateBounds();
				_owned.Add(colliderMesh);

				GameObject ground = new GameObject(name + " Ground") { layer = _generator.gameObject.layer };
				ground.transform.SetParent(_generator.transform, false);
				ground.AddComponent<MeshFilter>().sharedMesh = groundMesh;
				MeshRenderer groundRenderer = ground.AddComponent<MeshRenderer>();
				groundRenderer.sharedMaterial = _generator.TerrainMaterial;
				// It cast its shadow onto itself (the whole patch drew dark by day); gentle ground casts nothing worth it
				groundRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
				GameObject groundCollider = new GameObject(name + " Ground Collider") { layer = _generator.gameObject.layer };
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

				Transform town = new GameObject(name + " Buildings") { layer = _body.gameObject.layer }.transform;
				town.SetParent(_body.transform, false);
				town.localPosition = data.origin;
				town.localRotation = data.rotation;
				_owned.Add(town.gameObject);
				_towns.Add(town);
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
					Mesh townMesh = new Mesh { name = name + " Buildings", hideFlags = HideFlags.DontSave };
					townMesh.indexFormat = kit.Vertices.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
					townMesh.SetVertices(kit.Vertices);
					townMesh.SetColors(kit.Colours);
					townMesh.SetUVs(0, kit.Uvs);
					townMesh.SetNormals(data.kitNormals[piece]);
					townMesh.SetTriangles(kit.Triangles, 0);
					townMesh.RecalculateBounds();
					_owned.Add(townMesh);
					GameObject holder = piece == 0 ? town.gameObject : new GameObject(name + " Buildings " + piece) { layer = _body.gameObject.layer };
					if (piece > 0)
					{
						holder.transform.SetParent(town, false);
					}
					holder.AddComponent<MeshFilter>().sharedMesh = townMesh;
					holder.AddComponent<MeshRenderer>().sharedMaterial = _structure;
					// The collider on a child of its own: added beside the MeshFilter it would take the mesh and cook it at once
					GameObject townCollider = new GameObject(name + " Buildings Collider") { layer = _body.gameObject.layer };
					townCollider.transform.SetParent(town, false);
					MeshCollider tc = townCollider.AddComponent<MeshCollider>();
					tc.enabled = false;
					bakes.Add((townMesh, tc, new BakeJob(townMesh.GetInstanceID()).Schedule()));
					triangles += kit.Triangles.Count / 3;
				}

				buildings += data.buildings;

				Mark("buildings mesh");
				yield return null;
				step.Restart();
				foreach (Vector3 at in data.lamps)
				{
					Lamp(town, at);
				}
				foreach (Vector3 at in data.padLights)
				{
					Lamp(town, at, 10, 2.6f, new Color(0.72f, 0.9f, 1f));
				}
				if (data.padKit != null)
				{
					Pad(town, data);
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
			Report = $"{name.Substring(11)} ({Place.kind}, {map.regions[Place.centre].Band}): {Patches.Count} patches, {buildings} buildings, " +
			         $"{plants} plants, {_lamps.Count} lamps running, {triangles / 1000}k triangles; worker {workMs} ms, " +
			         $"all {total.ElapsedMilliseconds} ms over frames, worst main-thread step {WorstStepMs:F1} ms ({_worstStep})" +
			         (skipped.Count > 0 ? "; skipped " + string.Join("; ", skipped) : "");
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

		/// Room already taken: the planet's holes (the pilot town, other settlements, landmarks), each with its
		/// ground's edge band round it
		public static List<(PatchFrame frame, Rect outer)> Claims(CelestialBody body)
		{
			float radius = body.radius;
			List<(PatchFrame frame, Rect outer)> claims = new List<(PatchFrame frame, Rect outer)>();
			foreach (TerrainHoles.Hole hole in TerrainHoles.For(body))
			{
				PatchFrame f = new PatchFrame(hole.centre, hole.east, radius);
				claims.Add((f, Rect.MinMaxRect(hole.x.x * radius - SettlementPatch.Edge, hole.y.x * radius - SettlementPatch.Edge,
					hole.x.y * radius + SettlementPatch.Edge, hole.y.y * radius + SettlementPatch.Edge)));
			}

			// The landing pads, built or not: planned first, the places make room round them
			SettlementStreamer streamer = SettlementStreamer.Instance;
			if (streamer && streamer.Pads != null)
			{
				foreach (PadPlan pad in streamer.Pads)
				{
					claims.Add((pad.patch.frame, pad.patch.ground.Outer));
				}
			}

			return claims;
		}

		/// Every patch of a place, planned in a fixed order (the centre first, it gets the room it wants, then the rest
		/// nearest it first), each kept to its half of the way to the next built region and clear of the room already
		/// taken. Only the coarse mesh is read, so it runs on a worker thread; each patch gets its own seed from the
		/// place's name and its order, so a patch built alone (a city's) is the same as when built with the rest
		public static List<SettlementPatch> PlanPatches(LandUseMap map, LandUsePlace place, SettlementCoarse coarse, float sea,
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
				SettlementPatch patch = Plan(map, region, kind, sea, radius, claims, nearest / 2 - SettlementPatch.Edge - 5, coarse, out string why, axis);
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
			List<(PatchFrame frame, Rect outer)> claims, float maxHalf, SettlementCoarse coarse, out string why, Vector3? axis = null)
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
			CoarseSurface surface = new CoarseSurface(coarse.nearVertices, coarse.nearNormals, coarse.nearUvs, coarse.nearTriangles, probeFrame, probe.CoarseArea);
			probe.True = new float[probe.Nx * probe.Ny];
			for (int j = 0; j < probe.Ny; j++)
			{
				for (int i = 0; i < probe.Nx; i++)
				{
					probe.True[probe.Index(i, j)] = surface.Sample(probeFrame.Direction(probe.X(i), probe.Y(j)), out float t, out _, out _) ? t * coarse.scale : sea;
				}
			}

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

		/// A real light under one of the few lamps still running, on at night
		/// A landing pad's deck (drawn, not a mesh collider) and its two boxes
		private void Pad(Transform town, SettlementPatchData data)
		{
			MeshKit kit = data.padKit;
			Mesh mesh = new Mesh { name = name + " Pad", hideFlags = HideFlags.DontSave };
			mesh.SetVertices(kit.Vertices);
			mesh.SetColors(kit.Colours);
			mesh.SetUVs(0, kit.Uvs);
			mesh.SetTriangles(kit.Triangles, 0);
			mesh.RecalculateNormals();
			mesh.RecalculateBounds();
			_owned.Add(mesh);
			GameObject deck = new GameObject(name + " Pad") { layer = _body.gameObject.layer };
			deck.transform.SetParent(town, false);
			deck.AddComponent<MeshFilter>().sharedMesh = mesh;
			deck.AddComponent<MeshRenderer>().sharedMaterial = _structure;
			foreach ((Vector3 centre, Quaternion rotation, Vector3 size) in data.padBoxes)
			{
				GameObject box = new GameObject(name + " Pad Collider") { layer = _body.gameObject.layer };
				box.transform.SetParent(town, false);
				box.transform.localPosition = centre;
				box.transform.localRotation = rotation;
				box.AddComponent<BoxCollider>().size = size;
			}

			PadLevel = data.padLevel + LandingPads.Top;
		}

		/// How long the buildings take to dissolve in, and when the plants start to be drawn (after that)
		public const float AppearSeconds = 1.5f;
		public float PlantsFrom { get; private set; }

		/// The built pad's top above the planet's centre (m), or 0
		public float PadLevel { get; private set; }

		private void Lamp(Transform town, Vector3 local, float range = 16, float intensity = 1.6f, Color? colour = null)
		{
			GameObject go = new GameObject("Lamp Light") { layer = _body.gameObject.layer };
			go.transform.SetParent(town, false);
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
