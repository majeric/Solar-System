using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using GeometryNodes;
using HumbleAbode;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace World
{
	/// One settlement of the world plan built in 3D: its building plots levelled and its river channelled through the
	/// ground edits, fine ground over the whole place (a patch of the planet's own heights cut into its meshes), the
	/// paths and the blocks' surfaces as meshes by kind, and every plot's building from its kit graph, placed on the
	/// plot facing its front. Built over frames: the heights read back on the main thread, the meshes' arrays and the
	/// graphs on workers, the Unity objects a few at a time.
	public class SettlementBuild3D : MonoBehaviour
	{
		/// Margins of the fine ground's hole round the place (as GroundPatch's), and its grid (m)
		private const float Edge = 60, Blend = 30, Step = 3, Margin = 12;

		/// How many graphs run at once, and how many box colliders are made a frame
		private const int Concurrent = 6, CollidersPerFrame = 40;

		public PlanSettlement Settlement { get; private set; }
		public bool Built { get; private set; }
		public bool Failed { get; private set; }
		public string Report { get; private set; } = "Not built";

		/// The largest single stretch of main-thread work (ms), and what it was
		public float WorstMs { get; private set; }
		public string WorstStep { get; private set; } = "";
		public float BuildSeconds { get; private set; }
		public int Triangles { get; private set; }
		public int Renderers { get; private set; }
		public int Colliders { get; private set; }
		public readonly List<Light> Lamps = new();
		public readonly List<string> StandIns = new();
		public SettlementFrame Frame { get; private set; }

		/// The ground edits this place made (the streamer holds the planet's set)
		public readonly List<GroundEdit> Edits = new();

		private WorldPlan _plan;
		private PlanLayout _layout;
		private CelestialBody _body;
		private CelestialBodyGenerator _generator;
		private Material _structure;
		private TerrainHoles.Hole _hole;
		private PatchGround _ground;
		private readonly List<Object> _owned = new();
		private readonly Stopwatch _step = new();
		private float _total;

		public void Init(WorldPlan plan, PlanSettlement settlement, CelestialBody body, CelestialBodyGenerator generator, Material structure,
			System.Action<SettlementBuild3D> installEdits)
		{
			_plan = plan;
			Settlement = settlement;
			_body = body;
			_generator = generator;
			_structure = structure;
			foreach (PlanLayout l in plan.layouts)
			{
				if (l.settlement == settlement.id)
				{
					_layout = l;
				}
			}

			name = settlement.name;
			gameObject.layer = body.gameObject.layer;
			StartCoroutine(Build(installEdits));
		}

		private void Mark(string what)
		{
			float ms = (float)_step.Elapsed.TotalMilliseconds;
			_total += ms;
			if (ms > WorstMs)
			{
				WorstMs = ms;
				WorstStep = what;
			}

			_step.Restart();
		}

		private Transform Group(Transform parent, string path)
		{
			Transform t = parent;
			foreach (string part in path.Split('/'))
			{
				Transform child = t.Find(part);
				if (!child)
				{
					child = new GameObject(part) { layer = gameObject.layer }.transform;
					child.SetParent(t, false);
				}

				t = child;
			}

			return t;
		}

		private bool SkipPlot(PlanPlot plot) => plot.piece < 0 || WorldGraphs.Skipped.Contains(_plan.pieceNames[plot.piece]);

		/// The building plots' footprints (plan metres), a margin round each
		private static Vector2[] Footprint(PlanPlot plot, float margin)
		{
			float a = plot.yaw * Mathf.Deg2Rad;
			// The front faces (cos a, sin a); width runs along it, depth behind it
			Vector2 front = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
			Vector2 along = new Vector2(front.y, -front.x);
			float hw = plot.w * 0.5f + margin, hd = plot.d * 0.5f + margin;
			Vector2 c = new Vector2(plot.x, plot.y);
			return new[] { c - along * hw - front * hd, c + along * hw - front * hd, c + along * hw + front * hd, c - along * hw + front * hd };
		}

		private IEnumerator Build(System.Action<SettlementBuild3D> installEdits)
		{
			Stopwatch whole = Stopwatch.StartNew();
			_step.Restart();
			if (_layout == null)
			{
				Fail("no layout in the plan");
				yield break;
			}

			CelestialBodyShape shape = _generator.body.shape;
			float bodyRadius = _body.radius;
			RailLevels.Use(_plan, bodyRadius);
			Vector3 o = new Vector3(Settlement.x, Settlement.y, Settlement.z).normalized;
			SettlementFrame plain = new SettlementFrame(o, _plan.radius, Vector3.zero, (x, y) => bodyRadius);
			// The ground edits' map has its y the other way to the plan's (its north is centre x east)
			Vector2 ToMap(Vector2 p) => new Vector2(p.x, -p.y);

			// ---- 1. Level each building's plot at the mean of the ground under it; channel the river
			List<PlanPlot> plots = new List<PlanPlot>();
			foreach (PlanPlot plot in _layout.plots)
			{
				if (!SkipPlot(plot))
				{
					plots.Add(plot);
				}
			}

			Vector3[] probes = new Vector3[plots.Count * 5];
			for (int k = 0; k < plots.Count; k++)
			{
				Vector2[] corners = Footprint(plots[k], 0);
				for (int c = 0; c < 4; c++)
				{
					probes[k * 5 + c] = plain.Direction(corners[c].x, corners[c].y);
				}

				probes[k * 5 + 4] = plain.Direction(plots[k].x, plots[k].y);
			}

			float[] before = probes.Length > 0 ? GroundEdits.Sample(shape, bodyRadius, probes) : new float[0];
			float[] levels = new float[plots.Count];
			Vector3 east = plain.E;
			for (int k = 0; k < plots.Count; k++)
			{
				float sum = 0;
				for (int c = 0; c < 5; c++)
				{
					sum += before[k * 5 + c];
				}

				levels[k] = sum / 5;
				List<Vector2> poly = new List<Vector2>();
				foreach (Vector2 p in Footprint(plots[k], 1.5f))
				{
					poly.Add(ToMap(p));
				}

				Edits.Add(GroundEdits.Level($"{Settlement.name} Plot {k + 1}", o, east, poly, levels[k], 4));
			}

			float[] Ground(Vector2[] map)
			{
				Vector3[] d = new Vector3[map.Length];
				for (int i = 0; i < map.Length; i++)
				{
					d[i] = plain.Direction(map[i].x, -map[i].y);
				}

				return GroundEdits.Sample(shape, bodyRadius, d);
			}

			HashSet<int> channelled = new HashSet<int>();
			for (int p = 0; p < _layout.paths.Length; p++)
			{
				PlanPath path = _layout.paths[p];
				PathKind kind = (PathKind)path.kind;
				if ((kind != PathKind.River && kind != PathKind.Canal) || path.pts.Length < 4)
				{
					continue;
				}

				List<Vector2> line = new List<Vector2>();
				for (int i = 0; i + 1 < path.pts.Length; i += 2)
				{
					line.Add(ToMap(new Vector2(path.pts[i], path.pts[i + 1])));
				}

				// From its high end to its low end, so the bed falls the way the water runs
				float[] ends = Ground(new[] { line[0], line[line.Count - 1] });
				if (ends[0] < ends[1])
				{
					line.Reverse();
				}

				float half = path.width * 0.5f;
				Edits.Add(GroundEdits.Channel($"{Settlement.name} River {p + 1}", o, east, line, new Vector2(half, half), 1.6f, 6, 0.002f, Ground));
				channelled.Add(p);
			}

			installEdits(this);
			Mark("plan the ground edits");
			yield return null;
			_step.Restart();

			// ---- 2. Fine ground over the whole place, its heights read with the edits in
			float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
			void Grow(float[] pts)
			{
				for (int i = 0; i + 1 < pts.Length; i += 2)
				{
					minX = Mathf.Min(minX, pts[i]);
					maxX = Mathf.Max(maxX, pts[i]);
					minY = Mathf.Min(minY, pts[i + 1]);
					maxY = Mathf.Max(maxY, pts[i + 1]);
				}
			}

			foreach (PlanPath path in _layout.paths)
			{
				Grow(path.pts);
			}

			foreach (PlanBlock block in _layout.blocks)
			{
				Grow(block.pts);
			}

			Rect bounds = Rect.MinMaxRect(minX - Margin, -maxY - Margin, maxX + Margin, -minY + Margin);
			Rect hole = new Rect(bounds.xMin - Blend - Edge, bounds.yMin - Blend - Edge, bounds.width + 2 * (Blend + Edge), bounds.height + 2 * (Blend + Edge));
			PatchFrame frame = new PatchFrame(o, east, _plan.radius);
			_ground = new PatchGround(frame, hole, Edge, Blend, Step);
			if (!_ground.ReadTrue(_generator))
			{
				Fail("the height read-back returned nothing");
				yield break;
			}

			Mark("read the heights");
			yield return null;
			_step.Restart();
			// The coarse meshes' arrays here, the surfaces made from them on a worker
			Mesh near = _generator.NearMesh;
			Mesh coarseCollider = _generator.ColliderMesh;
			if (!near || !coarseCollider)
			{
				Fail("no coarse mesh to meet");
				yield break;
			}

			// (the generator's shared copies: copying the near mesh's millions of vertices for every settlement allocated
			// 150 MB a time, and the garbage collection it set off was a 300 ms frame)
			Vector3[] nearVertices = _generator.NearVertices, nearNormals = _generator.NearNormals;
			Vector3[] colliderVertices = _generator.ColliderVertices, colliderNormals = _generator.ColliderNormals;
			List<Vector4> nearUVs = _generator.NearShading, colliderUVs = _generator.ColliderShading;
			int[] nearTriangles = _generator.UncutNearTriangles, colliderTriangles = _generator.UncutColliderTriangles;
			float bodyScale = _generator.BodyScale;
			PatchGround reading = _ground;
			Mark("copy the coarse mesh");
			yield return null;
			_step.Restart();
			Task coarse = Task.Run(() =>
			{
				Rect area = reading.CoarseArea;
				CoarseSurface render = new CoarseSurface(nearVertices, nearNormals, nearUVs, nearTriangles, frame, area);
				CoarseSurface physics = new CoarseSurface(colliderVertices, colliderNormals, colliderUVs, colliderTriangles, frame, area);
				reading.ReadCoarse(render, physics, bodyScale);
			});
			while (!coarse.IsCompleted)
			{
				yield return null;
			}

			_step.Restart();
			if (coarse.IsFaulted)
			{
				Fail("the coarse mesh failed: " + coarse.Exception);
				yield break;
			}

			Mark("read the coarse mesh");
			yield return null;
			_step.Restart();

			PatchGround ground = _ground;
			float rootRadius = ground.Height(0, 0);
			Vector3 root = o * rootRadius;
			transform.localPosition = root;
			transform.localRotation = Quaternion.identity;
			Frame = new SettlementFrame(o, _plan.radius, root, (x, y) => ground.Height(x, -y));
			SettlementFrame f = Frame;

			// ---- 3. On workers: the ground's meshes, and the paths and surfaces
			HashSet<int> skipBlocks = new HashSet<int>();
			for (int b = 0; b < _layout.blocks.Length; b++)
			{
				if ((BlockClass)_layout.blocks[b].cls == BlockClass.Hero)
				{
					skipBlocks.Add(b);
				}
			}

			List<BoxSpec> boxes = new List<BoxSpec>();
			PlanLayout layout = _layout;
			Task<((Vector3[] vertices, Vector3[] normals, Vector4[] tangents, Vector4[] shading, int[] triangles) render, (Vector3[] vertices, int[] triangles) collider,
				Dictionary<string, MeshBuf> groups)> work = Task.Run(() =>
			{
				Dictionary<string, MeshBuf> groups = SettlementGeometry.Build(layout, f, skipBlocks.Contains, boxes, p =>
				{
					if (!channelled.Contains(p))
					{
						return null;
					}

					List<Vector2> line = SettlementGeometry.Densify(layout.paths[p].pts, 3);
					float[] water = new float[line.Count];
					for (int i = 0; i < line.Count; i++)
					{
						water[i] = f.Ground(line[i].x, line[i].y) + 1.0f;
					}

					return water;
				});
				return (ground.RenderData(), ground.ColliderData(), groups);
			});

			// Meanwhile, the buildings' graphs start
			Transform buildings = Group(transform, "Buildings");
			Dictionary<string, Shared> shared = new Dictionary<string, Shared>();
			List<(PlanPlot plot, float level, Shared made)> placed = new List<(PlanPlot plot, float level, Shared made)>();
			for (int k = 0; k < plots.Count; k++)
			{
				PlanPlot plot = plots[k];
				string piece = _plan.pieceNames[plot.piece];
				// Repeated sizes share a mesh: sizes to half a metre, four variants of seed
				float w = Mathf.Round(plot.w * 2) / 2, d = Mathf.Round(plot.d * 2) / 2;
				int seed = plot.seed & 3;
				string key = $"{piece}|{w}|{d}|{plot.storeys}|{seed}";
				if (!shared.TryGetValue(key, out Shared s))
				{
					s = new Shared { Piece = piece, Width = w, Depth = d, Storeys = plot.storeys, Seed = seed };
					shared[key] = s;
				}

				placed.Add((plot, bodyRadius + levels[k], s));
			}

			Mark("start the workers");
			List<Shared> queue = new List<Shared>(shared.Values);
			int next = 0;
			int Running()
			{
				int n = 0;
				for (int i = 0; i < next; i++)
				{
					if (!queue[i].Done)
					{
						n++;
					}
				}

				return n;
			}

			while (!work.IsCompleted || next < queue.Count || Running() > 0)
			{
				while (next < queue.Count && Running() < Concurrent)
				{
					Shared s = queue[next++];
					GeometryGraph graph = WorldGraphs.Find(s.Piece);
					if (!graph)
					{
						s.Done = true;
						continue;
					}

					Dictionary<string, object> parameters = WorldGraphs.Parameters(s.Piece, s.Width, s.Depth, s.Storeys, s.Seed);
					s.Job = GraphJob.Start(graph, parameters, Matrix4x4.identity, null, true, job =>
					{
						GraphResult result = job.Result;
						if (result == null || !result.Ok)
						{
							s.Error = job.Failure?.Message ?? (result == null ? "no result" : string.Join("; ", result.Errors));
							s.Done = true;
							return;
						}

						s.Split = Task.Run(() =>
						{
							Geometry realised = RealizeInstancesNode.Realize(result.Geometry, 0);
							s.Arrays = MeshArrays.Split(realised.Mesh, 0);
							s.ColliderData = new List<IColliderData>(realised.Colliders);
							s.Lights = new List<PointLightData>(realised.Lights);
						});
						s.Split.ContinueWith(_ => s.Done = true);
					});
					Mark("start a graph");
				}

				yield return null;
				_step.Restart();
				if (!this)
				{
					yield break;
				}
			}

			if (work.IsFaulted)
			{
				Fail("its meshes failed: " + work.Exception);
				yield break;
			}

			// ---- 4. The ground, under the generator so it turns with the planet, and the hole it fills
			(Vector3[] vertices, Vector3[] normals, Vector4[] tangents, Vector4[] shading, int[] triangles) render = work.Result.render;
			(Vector3[] vertices, int[] triangles) collider = work.Result.collider;
			Dictionary<string, MeshBuf> groups = work.Result.groups;
			Mesh groundMesh = new Mesh { name = $"{Settlement.name} Ground", hideFlags = HideFlags.DontSave, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
			groundMesh.vertices = render.vertices;
			groundMesh.normals = render.normals;
			groundMesh.tangents = render.tangents;
			groundMesh.SetUVs(0, render.shading);
			groundMesh.SetTriangles(render.triangles, 0);
			groundMesh.RecalculateBounds();
			Mesh groundCollider = new Mesh { name = $"{Settlement.name} Ground Collider", hideFlags = HideFlags.DontSave, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
			groundCollider.vertices = collider.vertices;
			groundCollider.SetTriangles(collider.triangles, 0);
			groundCollider.RecalculateBounds();
			_owned.Add(groundMesh);
			_owned.Add(groundCollider);
			// The collider baked on a job, not in AddComponent on the main thread (30 ms and more)
			Unity.Jobs.JobHandle bake = Unity.Jobs.IJobExtensions.Schedule(new BakeJob(groundCollider.GetInstanceID()));
			Unity.Jobs.JobHandle.ScheduleBatchedJobs();
			while (!bake.IsCompleted)
			{
				yield return null;
			}

			bake.Complete();
			_step.Restart();
			GameObject groundObject = new GameObject($"{Settlement.name} Ground") { layer = _generator.gameObject.layer };
			groundObject.transform.SetParent(_generator.transform, false);
			groundObject.AddComponent<MeshFilter>().sharedMesh = groundMesh;
			groundObject.AddComponent<MeshRenderer>().sharedMaterial = _generator.TerrainMaterial;
			groundObject.AddComponent<MeshCollider>().sharedMesh = groundCollider;
			_owned.Add(groundObject);
			Triangles += render.triangles.Length / 3;
			Renderers++;
			Mark("ground mesh and collider");
			yield return null;
			_step.Restart();
			_hole = frame.Hole(hole);
			TerrainHoles.Add(_body, _hole);
			Mark("cut the hole");
			yield return null;
			_step.Restart();

			// ---- 5. Paths and surfaces
			foreach ((string path, MeshBuf m) in groups)
			{
				if (m.TriangleCount == 0)
				{
					continue;
				}

				Transform group = Group(transform, path);
				string label = path.Substring(path.LastIndexOf('/') + 1);
				Mesh mesh = m.ToMesh($"{Settlement.name} {label}");
				_owned.Add(mesh);
				GameObject go = new GameObject(label + " Mesh") { layer = gameObject.layer };
				go.transform.SetParent(group, false);
				go.AddComponent<MeshFilter>().sharedMesh = mesh;
				go.AddComponent<MeshRenderer>().sharedMaterial = _structure;
				Triangles += m.TriangleCount;
				Renderers++;
				Mark("path mesh " + label);
				yield return null;
				_step.Restart();
			}

			Transform deckColliders = Group(transform, "Paths/Colliders");
			for (int b = 0; b < boxes.Count; b++)
			{
				if (b > 0 && b % CollidersPerFrame == 0)
				{
					Mark("path colliders");
					yield return null;
					_step.Restart();
				}

				BoxSpec spec = boxes[b];
				GameObject go = new GameObject(spec.Name) { layer = gameObject.layer };
				go.transform.SetParent(deckColliders, false);
				go.transform.localPosition = spec.Centre;
				go.transform.localRotation = spec.Rotation;
				go.AddComponent<BoxCollider>().size = spec.Size;
				Colliders++;
			}

			Mark("path colliders");
			yield return null;
			_step.Restart();

			// ---- 6. Buildings: shared meshes made once, each plot's object placed on its levelled ground facing its front
			Dictionary<string, int> numbers = new Dictionary<string, int>();
			foreach ((PlanPlot plot, float level, Shared s) in placed)
			{
				numbers.TryGetValue(s.Piece, out int number);
				numbers[s.Piece] = ++number;
				Vector3 up = f.Up(plot.x, plot.y);
				float a = plot.yaw * Mathf.Deg2Rad;
				Vector3 front = (f.East(plot.x, plot.y) * Mathf.Cos(a) + f.North(plot.x, plot.y) * Mathf.Sin(a)).normalized;
				front = Vector3.ProjectOnPlane(front, up).normalized;
				GameObject building = new GameObject($"{s.Piece} {number}") { layer = gameObject.layer };
				building.transform.SetParent(buildings, false);
				building.transform.localPosition = f.AtRadius(plot.x, plot.y, level);
				building.transform.localRotation = Quaternion.LookRotation(front, up);
				if (s.Arrays == null || s.Arrays.Count == 0)
				{
					StandIn(building.transform, s, plot);
				}
				else
				{
					Make(building.transform, s, number);
				}

				Mark("building " + building.name);
				yield return null;
				_step.Restart();
			}

			Physics.SyncTransforms();
			Built = true;
			BuildSeconds = (float)whole.Elapsed.TotalSeconds;
			int sharedMeshes = 0;
			List<string> errors = new List<string>();
			foreach (Shared s in shared.Values)
			{
				if (s.Meshes != null)
				{
					sharedMeshes++;
				}

				if (s.Error != null)
				{
					errors.Add($"{s.Piece}: {s.Error}");
				}
			}

			Report = $"{Settlement.name}: {placed.Count} buildings ({sharedMeshes} distinct meshed, stand-ins: {string.Join(", ", StandIns)}), " +
			         $"{Triangles / 1000f:F0}k triangles, {Renderers} renderers, {Colliders} colliders, {Lamps.Count} lamps; {Edits.Count} ground edits; " +
			         $"built in {BuildSeconds:F1} s, {_total:F0} ms on the main thread, worst frame {WorstMs:F1} ms ({WorstStep})" +
			         (errors.Count > 0 ? "; graph errors: " + string.Join(" | ", errors) : "");
			Debug.Log("World: " + Report);
		}

		/// A kit piece's result, shared by every plot of the same size and variant
		private sealed class Shared
		{
			public string Piece;
			public float Width, Depth;
			public int Storeys, Seed;
			public GraphJob Job;
			public Task Split;
			public volatile bool Done;
			public string Error;
			public List<MeshArrays> Arrays;
			public List<IColliderData> ColliderData;
			public List<PointLightData> Lights;
			public List<Mesh> Meshes;
		}

		private void Make(Transform building, Shared s, int number)
		{
			if (s.Meshes == null)
			{
				s.Meshes = new List<Mesh>();
				int piece = 0;
				foreach (MeshArrays arrays in s.Arrays)
				{
					Mesh mesh = arrays.ToMesh($"{s.Piece} {s.Width}x{s.Depth} {s.Seed} {++piece}");
					// Lived in: most windows lit at night (the structure shader reads uv.x)
					List<Vector2> uvs = new List<Vector2>(arrays.Vertices.Count);
					for (int k = 0; k < arrays.Vertices.Count; k++)
					{
						uvs.Add(new Vector2(0.75f, 0));
					}

					mesh.SetUVs(0, uvs);
					_owned.Add(mesh);
					s.Meshes.Add(mesh);
				}
			}

			for (int k = 0; k < s.Meshes.Count; k++)
			{
				GameObject go = new GameObject(s.Meshes.Count == 1 ? "Body" : $"Body {k + 1}") { layer = gameObject.layer };
				go.transform.SetParent(building, false);
				go.AddComponent<MeshFilter>().sharedMesh = s.Meshes[k];
				go.AddComponent<MeshRenderer>().sharedMaterial = _structure;
				Triangles += s.Arrays[k].Triangles.Count / 3;
				Renderers++;
			}

			if (s.ColliderData.Count > 0)
			{
				Transform colliders = new GameObject("Colliders") { layer = gameObject.layer }.transform;
				colliders.SetParent(building, false);
				foreach (IColliderData data in s.ColliderData)
				{
					GameObject go = new GameObject(string.IsNullOrEmpty(data.Name) ? "Box" : data.Name) { layer = gameObject.layer };
					go.transform.SetParent(colliders, false);
					data.Build(go);
					Colliders++;
				}
			}

			if (s.Lights.Count > 0)
			{
				Transform lamps = new GameObject("Lamps") { layer = gameObject.layer }.transform;
				lamps.SetParent(building, false);
				int n = 0;
				foreach (PointLightData data in s.Lights)
				{
					GameObject go = new GameObject($"Lamp {++n}") { layer = gameObject.layer };
					go.transform.SetParent(lamps, false);
					go.transform.localPosition = data.Position;
					Light light = go.AddComponent<Light>();
					light.type = LightType.Point;
					light.range = data.Range;
					light.intensity = data.Intensity;
					light.color = data.Color;
					light.shadows = LightShadows.None;
					light.enabled = false;
					Lamps.Add(light);
				}
			}
		}

		/// A plain white box of the plot's size where a piece has no graph yet
		private void StandIn(Transform building, Shared s, PlanPlot plot)
		{
			if (!StandIns.Contains(s.Piece))
			{
				StandIns.Add(s.Piece);
			}

			building.name = $"Stand-in {building.name}";
			float h = Mathf.Max(1, plot.storeys) * 3.2f + 1;
			if (s.Meshes == null)
			{
				MeshBuf m = new MeshBuf();
				m.Box(new Vector3(0, h * 0.5f - 0.5f, 0), Vector3.right, Vector3.up, Vector3.forward, new Vector3(s.Width * 0.5f, h * 0.5f + 0.5f, s.Depth * 0.5f),
					new Color(0.93f, 0.92f, 0.9f));
				Mesh mesh = m.ToMesh($"Stand-in {s.Piece} {s.Width}x{s.Depth}");
				_owned.Add(mesh);
				s.Meshes = new List<Mesh> { mesh };
			}

			GameObject go = new GameObject("Box") { layer = gameObject.layer };
			go.transform.SetParent(building, false);
			go.AddComponent<MeshFilter>().sharedMesh = s.Meshes[0];
			go.AddComponent<MeshRenderer>().sharedMaterial = _structure;
			BoxCollider box = go.AddComponent<BoxCollider>();
			box.center = new Vector3(0, h * 0.5f - 0.5f, 0);
			box.size = new Vector3(s.Width, h + 1, s.Depth);
			Triangles += 12;
			Renderers++;
			Colliders++;
		}

		private void Fail(string why)
		{
			Failed = true;
			Report = $"{Settlement.name}: {why}";
			Debug.LogWarning("World: " + Report);
		}

		private void OnDestroy()
		{
			if (_hole != null && _body)
			{
				TerrainHoles.Remove(_body, _hole);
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
