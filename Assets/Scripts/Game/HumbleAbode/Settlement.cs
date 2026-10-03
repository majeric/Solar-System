using System.Collections;
using System.Collections.Generic;
using Unity.Jobs;
using UnityEngine;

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
			var total = System.Diagnostics.Stopwatch.StartNew();
			var step = System.Diagnostics.Stopwatch.StartNew();
			void Mark(string what)
			{
				var ms = (float)step.Elapsed.TotalMilliseconds;
				if (ms > WorstStepMs) _worstStep = what;
				WorstStepMs = Mathf.Max(WorstStepMs, ms);
				step.Restart();
			}

			var map = _streamer.Map;
			var sea = _generator.GetOceanRadius();
			var radius = _body.radius;
			var built = BuiltRegions(map, Place);
			var skipped = new List<string>();

			// The patches: planned already (a city's, one or a few at a time) or planned now on a worker thread from the
			// planet's coarse mesh (no read-back needed for the lie of the land)
			List<SettlementPatch> planned;
			if (_planned != null)
			{
				planned = new List<SettlementPatch>();
				foreach (var patch in _planned) planned.Add(patch.Fresh());
			}
			else
			{
				var claims = Claims(_body);
				var coarseNow = _streamer.Coarse;
				var planning = System.Threading.Tasks.Task.Run(() => PlanPatches(map, Place, coarseNow, sea, radius, claims, skipped));
				Mark("plan");
				while (!planning.IsCompleted) yield return null;
				step.Restart();
				if (planning.IsFaulted)
				{
					Fail("planning failed: " + planning.Exception);
					yield break;
				}

				planned = planning.Result;
			}

			// The true heights from the GPU, a step a frame (each read-back stalls for a while)
			var patches = new List<SettlementPatch>();
			foreach (var patch in planned)
			{
				var read = new bool[1];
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
			var band = map.regions[Place.centre].Band;
			var coarse = _streamer.Coarse;
			var protos = _streamer.Protos;
			map.RegionAt(Vector3.up);   // its lookup grid made here, not raced for on the worker
			var work = System.Threading.Tasks.Task.Run(() =>
			{
				var results = new List<SettlementPatchData>();
				foreach (var patch in patches) results.Add(SettlementBuild.Build(patch, coarse, map, built, sea, band, patch.seed, protos));
				return results;
			});
			Mark("start worker");
			var workTimer = System.Diagnostics.Stopwatch.StartNew();
			while (!work.IsCompleted) yield return null;
			var workMs = workTimer.ElapsedMilliseconds;
			step.Restart();
			if (work.IsFaulted)
			{
				Fail("build failed: " + work.Exception);
				yield break;
			}

			// The meshes, one patch a frame
			_structure = new Material(Shader.Find("HumbleAbode/Structure")) { name = name + " Structure" };
			_owned.Add(_structure);
			var bakes = new List<(Mesh mesh, MeshCollider collider, Unity.Jobs.JobHandle job)>();
			long triangles = 0;
			int buildings = 0, lots = 0;
			foreach (var data in work.Result)
			{
				Patches.Add(data);
				var p = data.patch;
				var groundMesh = new Mesh { name = name + " Ground", hideFlags = HideFlags.DontSave, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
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
				var colliderMesh = new Mesh { name = name + " Ground Collider", hideFlags = HideFlags.DontSave, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
				colliderMesh.vertices = data.collider.vertices;
				colliderMesh.SetTriangles(data.collider.triangles, 0);
				colliderMesh.RecalculateBounds();
				_owned.Add(colliderMesh);

				var ground = new GameObject(name + " Ground") { layer = _generator.gameObject.layer };
				ground.transform.SetParent(_generator.transform, false);
				ground.AddComponent<MeshFilter>().sharedMesh = groundMesh;
				var groundRenderer = ground.AddComponent<MeshRenderer>();
				groundRenderer.sharedMaterial = _generator.TerrainMaterial;
				// It cast its shadow onto itself (the whole patch drew dark by day); gentle ground casts nothing worth it
				groundRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
				var groundCollider = new GameObject(name + " Ground Collider") { layer = _generator.gameObject.layer };
				groundCollider.transform.SetParent(_generator.transform, false);
				var gc = groundCollider.AddComponent<MeshCollider>();
				gc.enabled = false;
				_owned.Add(ground);
				_owned.Add(groundCollider);
				bakes.Add((colliderMesh, gc, new BakeJob(colliderMesh.GetInstanceID()).Schedule()));
				triangles += data.ground.triangles.Length / 3;
				Mark("ground meshes");
				yield return null;
				step.Restart();

				var town = new GameObject(name + " Buildings") { layer = _body.gameObject.layer }.transform;
				town.SetParent(_body.transform, false);
				town.localPosition = data.origin;
				town.localRotation = data.rotation;
				_owned.Add(town.gameObject);
				_towns.Add(town);
				for (var piece = 0; piece < data.kits.Count; piece++)
				{
					// One piece a frame
					if (piece > 0)
					{
						Mark("buildings mesh");
						yield return null;
						step.Restart();
					}

					var kit = data.kits[piece];
					var townMesh = new Mesh { name = name + " Buildings", hideFlags = HideFlags.DontSave };
					townMesh.indexFormat = kit.Vertices.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
					townMesh.SetVertices(kit.Vertices);
					townMesh.SetColors(kit.Colours);
					townMesh.SetUVs(0, kit.Uvs);
					townMesh.SetNormals(data.kitNormals[piece]);
					townMesh.SetTriangles(kit.Triangles, 0);
					townMesh.RecalculateBounds();
					_owned.Add(townMesh);
					var holder = piece == 0 ? town.gameObject : new GameObject(name + " Buildings " + piece) { layer = _body.gameObject.layer };
					if (piece > 0) holder.transform.SetParent(town, false);
					holder.AddComponent<MeshFilter>().sharedMesh = townMesh;
					holder.AddComponent<MeshRenderer>().sharedMaterial = _structure;
					// The collider on a child of its own: added beside the MeshFilter it would take the mesh and cook it at once
					var townCollider = new GameObject(name + " Buildings Collider") { layer = _body.gameObject.layer };
					townCollider.transform.SetParent(town, false);
					var tc = townCollider.AddComponent<MeshCollider>();
					tc.enabled = false;
					bakes.Add((townMesh, tc, new BakeJob(townMesh.GetInstanceID()).Schedule()));
					triangles += kit.Triangles.Count / 3;
				}

				buildings += data.buildings;
				lots += p.lots.Count;

				Mark("buildings mesh");
				yield return null;
				step.Restart();
				foreach (var at in data.lamps) Lamp(town, at);
				foreach (var at in data.padLights) Lamp(town, at, 10, 2.6f, new Color(0.72f, 0.9f, 1f));
				if (data.padKit != null) Pad(town, data);
				Plants.Add((data.origin, Group(data.plants, true), Group(data.plants, false)));
				Mark("lamps and plants");
				yield return null;
				step.Restart();
			}

			// The colliders once baked, then the holes under the new ground, then the wild kept off it
			foreach (var bake in bakes)
			{
				while (!bake.job.IsCompleted) yield return null;
				step.Restart();
				bake.job.Complete();
				bake.collider.sharedMesh = bake.mesh;
				bake.collider.enabled = true;
				Mark("collider");
			}

			foreach (var data in Patches) _holes.Add(data.patch.frame.Hole(data.patch.hole));
			TerrainHoles.AddRange(_body, _holes);
			_holesAdded = true;
			var frames = new List<(PatchFrame frame, Rect rect)>();
			foreach (var data in Patches)
			{
				var h = data.patch.hole;
				frames.Add((data.patch.frame, new Rect(h.xMin - 10, h.yMin - 10, h.width + 20, h.height + 20)));
			}

			_exclusion = point =>
			{
				var d = point.normalized;
				foreach (var (frame, rect) in frames)
				{
					if (Vector3.Dot(d, frame.Centre) > 0.9f && rect.Contains(frame.ToMap(d))) return true;
				}

				return false;
			};
			WildScatter.Exclusions.Add(_exclusion);
			Physics.SyncTransforms();
			Mark("holes");

			var plants = 0;
			foreach (var data in Patches) plants += data.plants.Count;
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
			var built = new HashSet<int>();
			foreach (var r in place.regions)
			{
				if (KindOf(map.regions[r].Use) != null) built.Add(r);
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
			var radius = body.radius;
			var claims = new List<(PatchFrame frame, Rect outer)>();
			foreach (var hole in TerrainHoles.For(body))
			{
				var f = new PatchFrame(hole.centre, hole.east, radius);
				claims.Add((f, Rect.MinMaxRect(hole.x.x * radius - SettlementPatch.Edge, hole.y.x * radius - SettlementPatch.Edge,
					hole.x.y * radius + SettlementPatch.Edge, hole.y.y * radius + SettlementPatch.Edge)));
			}

			// The landing pads, built or not: planned first, the places make room round them
			var streamer = SettlementStreamer.Instance;
			if (streamer && streamer.Pads != null)
			{
				foreach (var pad in streamer.Pads) claims.Add((pad.patch.frame, pad.patch.ground.Outer));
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
			var built = BuiltRegions(map, place);
			var centreSite = map.regions[place.centre].site;
			var order = new List<int>(built);
			order.Remove(place.centre);
			order.Sort((a, b) => Vector3.Dot(map.regions[b].site, centreSite).CompareTo(Vector3.Dot(map.regions[a].site, centreSite)));
			order.Insert(0, place.centre);
			var seed = Hash(place.name);
			var patches = new List<SettlementPatch>();
			foreach (var region in order)
			{
				var kind = KindOf(map.regions[region].Use) ?? SettlementKind.Suburb;
				var nearest = float.MaxValue;
				foreach (var other in built)
				{
					if (other == region) continue;
					var angle = Mathf.Acos(Mathf.Clamp(Vector3.Dot(map.regions[other].site.normalized, map.regions[region].site.normalized), -1, 1));
					nearest = Mathf.Min(nearest, angle * radius);
				}

				// A city's patches all take the core's axes, so their squares sit side by side like blocks, not turned
				// against each other (turned, half of them found no room)
				var axis = place.kind == "city" && patches.Count > 0 ? patches[0].frame.East : (Vector3?)null;
				var patch = Plan(map, region, kind, sea, radius, claims, nearest / 2 - SettlementPatch.Edge - 5, coarse, out var why, axis);
				if (patch == null)
				{
					lock (skipped) skipped.Add($"{map.regions[region].label} {region}: {why}");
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
			var groups = new Dictionary<int, List<Matrix4x4>>();
			foreach (var plant in plants)
			{
				if (plant.tree != trees) continue;
				if (!groups.TryGetValue(plant.proto, out var list)) groups[plant.proto] = list = new List<Matrix4x4>();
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
			var site = map.regions[region].site.normalized;
			var east = Vector3.Cross(Vector3.up, site);
			if (east.sqrMagnitude < 1e-6f) east = Vector3.right;
			var probeFrame = new PatchFrame(site, east, radius);
			var probe = new PatchGround(probeFrame, new Rect(-200, -200, 400, 400), 0, 1, 10);
			var surface = new CoarseSurface(coarse.nearVertices, coarse.nearNormals, coarse.nearUvs, coarse.nearTriangles, probeFrame, probe.CoarseArea);
			probe.True = new float[probe.Nx * probe.Ny];
			for (var j = 0; j < probe.Ny; j++)
			{
				for (var i = 0; i < probe.Nx; i++)
				{
					probe.True[probe.Index(i, j)] = surface.Sample(probeFrame.Direction(probe.X(i), probe.Y(j)), out var t, out _, out _) ? t * coarse.scale : sea;
				}
			}

			// The lie of the land: a plane fitted to the heights within 150 m
			double sx = 0, sy = 0, sh = 0, sxx = 0, syy = 0, sxy = 0, sxh = 0, syh = 0;
			var n = 0;
			for (var j = 0; j < probe.Ny; j++)
			{
				for (var i = 0; i < probe.Nx; i++)
				{
					float x = probe.X(i), y = probe.Y(j);
					if (x * x + y * y > 150 * 150) continue;
					double h = probe.True[probe.Index(i, j)];
					sx += x; sy += y; sh += h; sxx += x * x; syy += y * y; sxy += x * y; sxh += x * h; syh += y * h;
					n++;
				}
			}

			// Centred least squares for the two slopes
			double mx = sx / n, my = sy / n, mh = sh / n;
			double cxx = sxx / n - mx * mx, cyy = syy / n - my * my, cxy = sxy / n - mx * my, cxh = sxh / n - mx * mh, cyh = syh / n - my * mh;
			var det = cxx * cyy - cxy * cxy;
			var gradient = det > 1e-6 ? new Vector2((float)((cxh * cyy - cyh * cxy) / det), (float)((cyh * cxx - cxh * cxy) / det)) : Vector2.zero;
			var along = gradient.magnitude > 0.01f ? new Vector2(gradient.y, -gradient.x).normalized : Vector2.right;

			// The gentle, dry ground of the region near the site
			var sum = Vector2.zero;
			var count = 0;
			for (var j = 1; j < probe.Ny - 1; j++)
			{
				for (var i = 1; i < probe.Nx - 1; i++)
				{
					float x = probe.X(i), y = probe.Y(j);
					if (x * x + y * y > 110 * 110) continue;
					var h = probe.True[probe.Index(i, j)];
					if (h < sea + 4) continue;
					var dx = probe.True[probe.Index(i + 1, j)] - probe.True[probe.Index(i - 1, j)];
					var dy = probe.True[probe.Index(i, j + 1)] - probe.True[probe.Index(i, j - 1)];
					if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)) / 20 > 0.18f) continue;
					if (map.RegionAt(probeFrame.Direction(x, y)) != region) continue;
					sum += new Vector2(x, y);
					count++;
				}
			}

			if (count < 8)
			{
				why = $"too little gentle dry ground ({count} probes)";
				return null;
			}

			var centre = sum / count;
			var frame = new PatchFrame(probeFrame.Direction(centre.x, centre.y), axis ?? probeFrame.East * along.x + probeFrame.North * along.y, radius);

			// How big: the inner ground the kind wants, plus the edge and blend round it
			var wanted = kind switch
			{
				SettlementKind.Village => new Vector2(115, 85),
				SettlementKind.TownCentre => new Vector2(140, 130),
				SettlementKind.CityCore => new Vector2(160, 150),
				SettlementKind.CityDistrict => new Vector2(130, 120),
				SettlementKind.CityPark => new Vector2(120, 100),
				_ => new Vector2(100, 75),
			};
			var margin0 = SettlementPatch.Edge + SettlementPatch.Blend;
			wanted = Vector2.Min(wanted, Vector2.one * Mathf.Max(40, maxHalf - margin0));
			var margin = SettlementPatch.Edge + SettlementPatch.Blend;
			var hole = new Rect(-wanted.x - margin, -wanted.y - margin, 2 * (wanted.x + margin), 2 * (wanted.y + margin));
			const float minInner = 35;
			var keep = minInner + margin;
			// The room already taken nearby, each as a turned rectangle in this frame's map (with 4 m to spare)
			var others = new List<(Vector2 centre, Vector2 front, Vector2 half)>();
			foreach (var (other, outer) in claims)
			{
				if (Vector3.Dot(other.Centre, frame.Centre) < Mathf.Cos(2000 / radius)) continue;
				var c0 = frame.ToMap(other.Direction(outer.xMin, outer.yMin));
				var c1 = frame.ToMap(other.Direction(outer.xMax, outer.yMin));
				var c3 = frame.ToMap(other.Direction(outer.xMin, outer.yMax));
				var c2 = frame.ToMap(other.Direction(outer.xMax, outer.yMax));
				others.Add(((c0 + c1 + c2 + c3) / 4, (c3 - c0).normalized, new Vector2((c1 - c0).magnitude / 2 + 4, (c3 - c0).magnitude / 2 + 4)));
			}

			bool Hits(Rect h)
			{
				var outer = Grow(h, SettlementPatch.Edge);
				foreach (var (c, f, half) in others)
				{
					if (SettlementLayout.Overlap(outer.center, Vector2.up, outer.size / 2, c, f, half)) return true;
				}

				return false;
			}

			// Cut back one side at a time, the one that loses least, until clear, keeping the inner ground at least
			// minInner from the centre
			for (var round = 0; round < 4 && Hits(hole); round++)
			{
				var best = -1f;
				var bestHole = hole;
				for (var side = 0; side < 4; side++)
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
					if (hi <= lo || Hits(Set(hole, lo))) continue;
					for (var k = 0; k < 12; k++)
					{
						var mid = (lo + hi) / 2;
						if (Hits(Set(hole, mid))) hi = mid;
						else lo = mid;
					}

					var cut = Set(hole, lo);
					if (cut.width * cut.height > best)
					{
						best = cut.width * cut.height;
						bestHole = cut;
					}
				}

				if (best < 0) break;
				hole = bestHole;
			}

			if (Hits(hole))
			{
				why = "no room between the patches round it";
				return null;
			}

			var patch = new SettlementPatch { region = region, kind = kind, frame = frame, hole = hole, step = kind == SettlementKind.Suburb ? 3 : 2 };
			patch.ground = new PatchGround(frame, hole, SettlementPatch.Edge, SettlementPatch.Blend, patch.step);
			return patch;
		}

		/// PatchGround.ReadTrue spread over frames: the generator's warm-up dispatch, the heights, the shading data
		private IEnumerator ReadTrue(PatchGround g, bool[] ok, System.Action<string> mark, System.Diagnostics.Stopwatch step)
		{
			var shape = _generator.body.shape;
			var shading = _generator.body.shading;
			var directions = new Vector3[g.Nx * g.Ny];
			for (var j = 0; j < g.Ny; j++)
			{
				for (var i = 0; i < g.Nx; i++) directions[g.Index(i, j)] = g.Frame.Direction(g.X(i), g.Y(j));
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
				var heights = shape.CalculateHeights(buffer);
				mark("heights read-back");
				yield return null;
				step.Restart();
				shading.Initialize(shape);
				g.TrueShading = shading.GenerateShadingData(buffer);
				g.True = new float[heights.Length];
				var scale = _generator.BodyScale;
				for (var k = 0; k < heights.Length; k++) g.True[k] = heights[k] * scale;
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
				var h = (int)2166136261;
				foreach (var c in s) h = (h ^ c) * 16777619;
				return h & 0x7fffffff;
			}
		}

		// ------------------------------------------------------------------------------------------------------------
		// Running

		/// A real light under one of the few lamps still running, on at night
		/// A landing pad's deck (drawn, not a mesh collider) and its two boxes
		private void Pad(Transform town, SettlementPatchData data)
		{
			var kit = data.padKit;
			var mesh = new Mesh { name = name + " Pad", hideFlags = HideFlags.DontSave };
			mesh.SetVertices(kit.Vertices);
			mesh.SetColors(kit.Colours);
			mesh.SetUVs(0, kit.Uvs);
			mesh.SetTriangles(kit.Triangles, 0);
			mesh.RecalculateNormals();
			mesh.RecalculateBounds();
			_owned.Add(mesh);
			var deck = new GameObject(name + " Pad") { layer = _body.gameObject.layer };
			deck.transform.SetParent(town, false);
			deck.AddComponent<MeshFilter>().sharedMesh = mesh;
			deck.AddComponent<MeshRenderer>().sharedMaterial = _structure;
			foreach (var (centre, rotation, size) in data.padBoxes)
			{
				var box = new GameObject(name + " Pad Collider") { layer = _body.gameObject.layer };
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
			var go = new GameObject("Lamp Light") { layer = _body.gameObject.layer };
			go.transform.SetParent(town, false);
			go.transform.localPosition = local;
			var light = go.AddComponent<Light>();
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
			if (!Built || !_structure || _towns.Count == 0) return;
			var centre = _body.transform.position;
			var sun = _streamer.Sun;
			var toSun = sun ? (sun.position - centre).normalized : Vector3.zero;
			_structure.SetVector("_PlanetCentre", centre);
			_structure.SetVector("_ToSun", toSun);
			var up = (_towns[0].position - centre).normalized;
			var night = sun && Vector3.Dot(up, toSun) < 0.05f;
			foreach (var lamp in _lamps) lamp.enabled = night;
		}

		private void OnDestroy()
		{
			if (_holesAdded && _body) TerrainHoles.RemoveRange(_body, _holes);
			if (_exclusion != null) WildScatter.Exclusions.Remove(_exclusion);
			foreach (var o in _owned)
			{
				if (o) Destroy(o);
			}
		}
	}
}
