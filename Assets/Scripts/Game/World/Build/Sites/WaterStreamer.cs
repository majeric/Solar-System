using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace World
{
	/// Humble Abode's rivers and lakes from the world plan, cut into the ground and filled, as the camera comes near.
	/// A river is smoothed and given a bed that never rises towards its mouth, then cut in a window of it round the
	/// camera (a Channel ground edit, a few hundred metres either side), with fine ground over it (a StepPatch) and a
	/// water surface (HumbleAbode/World Water) laid in it: a ribbon following the bed and falling with it. The whole
	/// window is one patch because a patch's rim eases to the planet's coarse mesh, which would hide a neighbouring
	/// patch's channel; the window is rebuilt as the camera moves along. A lake is a Basin at the level of its lowest
	/// shore with a flat disc of water at it. One window or lake is built at a time, over several frames (GroundPatch):
	/// the new window's ground goes in, then the old one comes out.
	public class WaterStreamer : MonoBehaviour
	{
		// (Majeric, 2026-10-25: the old world cleared off Humble Abode while the world layout's building layers are made;
		// set true to have it back)
		public static bool Enabled = false;
		public static WaterStreamer Instance { get; private set; }

		/// Fine ground and water exist for a river or lake within this of the camera (m)
		public static float Reach = 700;

		private const float DenseStep = 6, Depth = 1.6f, Skirt = 6, WaterAbove = 0.85f, Fall = 0.002f, RiverGrid = 3, LakeGrid = 2;
		/// A window is this many dense points either side of its centre, and moves in steps of Quantum points
		private const int Half = 50, Quantum = 25, LakeSides = 20;

		private class Window
		{
			public int Centre, From, To;
			public GroundEdit Edit;
			public GroundPatch Patch;
			public GameObject Water;
		}

		private class River
		{
			public PlanRiver Plan;
			public Vector3[] Rough;
			public bool Prepared;
			public Vector3[] Dir;
			public float[] Bed, HalfWidth;
			public Window Live, Pending;
		}

		private class Lake
		{
			public PlanLake Plan;
			public Vector3 Centre;
			public float Radius, Level;
			public bool Prepared;
			public GroundEdit Edit;
			public GroundPatch Patch;
			public GameObject Water;
		}

		public bool Ready { get; private set; }
		public int RiversLive { get; private set; }
		public int LakesLive { get; private set; }
		public string Report { get; private set; } = "";

		private CelestialBody _body;
		private CelestialBodyGenerator _generator;
		private Material _water;
		private Transform _group;
		private readonly List<River> _rivers = new();
		private readonly List<Lake> _lakes = new();
		private float _nextCheck;
		/// The one river window or lake being built
		private River _buildingRiver;
		private Lake _buildingLake;

		[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
		private static void Install()
		{
			if (!Enabled)
			{
				return;
			}

			foreach (CelestialBody body in FindObjectsByType<CelestialBody>(FindObjectsSortMode.None))
			{
				if (body.bodyName == "Humble Abode" && body.GetComponent<PlanetRotation>() && !FindFirstObjectByType<WaterStreamer>())
				{
					GameObject go = new GameObject("Water");
					go.AddComponent<WaterStreamer>()._body = body;
				}
			}
		}

		private void Start()
		{
			Instance = this;
			transform.SetParent(_body.transform, false);
			gameObject.layer = _body.gameObject.layer;
			_generator = _body.GetComponentInChildren<CelestialBodyGenerator>();
			Shader shader = Shader.Find("HumbleAbode/World Water");
			if (shader)
			{
				_water = new Material(shader) { name = "World Water" };
			}
			else
			{
				Debug.LogWarning("Water: no HumbleAbode/World Water shader");
			}
		}

		private void Setup()
		{
			WorldPlan plan = WorldStreamer.Instance.Plan;
			foreach (PlanRiver r in plan.rivers)
			{
				if (r.points == null || r.points.Length < 6)
				{
					continue;
				}

				River river = new River { Plan = r, Rough = new Vector3[r.points.Length / 3] };
				for (int k = 0; k < river.Rough.Length; k++)
				{
					river.Rough[k] = new Vector3(r.points[3 * k], r.points[3 * k + 1], r.points[3 * k + 2]).normalized;
				}

				_rivers.Add(river);
			}

			foreach (PlanLake l in plan.lakes)
			{
				_lakes.Add(new Lake { Plan = l, Centre = new Vector3(l.x, l.y, l.z).normalized, Radius = Mathf.Max(14f, Mathf.Sqrt(l.area / Mathf.PI)) });
			}

			Ready = true;
			Debug.Log($"Water: {_rivers.Count} rivers and {_lakes.Count} lakes in the plan");
		}

		private GroundEdits Edits => WorldStreamer.Instance.Edits;

		private float Metres(Vector3 a, Vector3 b) => Mathf.Acos(Mathf.Clamp(Vector3.Dot(a, b), -1f, 1f)) * _body.radius;

		/// The nearest of a river's rough points to a direction (m)
		private float RoughDistance(River river, Vector3 direction)
		{
			float nearest = float.MaxValue;
			foreach (Vector3 p in river.Rough)
			{
				nearest = Mathf.Min(nearest, Metres(p, direction));
			}

			return nearest;
		}

		private void Update()
		{
			if (!Ready)
			{
				if (WorldStreamer.Instance && WorldStreamer.Instance.Ready && _water)
				{
					Setup();
				}

				return;
			}

			if (!_generator || !_generator.NearMesh)
			{
				return;
			}

			StepBuild();
			if (Time.unscaledTime < _nextCheck)
			{
				return;
			}

			_nextCheck = Time.unscaledTime + 0.4f;
			Camera cam = Camera.main;
			if (!cam)
			{
				return;
			}

			Vector3 camLocal = _body.transform.InverseTransformPoint(cam.transform.position);
			bool high = camLocal.magnitude > _body.radius + 2500;
			Vector3 camDir = camLocal.normalized;
			CelestialBodyShape shape = _generator.body.shape;
			Stopwatch watch = Stopwatch.StartNew();
			List<TerrainHoles.Hole> remove = new List<TerrainHoles.Hole>();
			bool editsChanged = false, prepared = false;

			// Rivers: take away the far windows; prepare and move the near ones, one rebuild a tick
			River rebuild = null;
			int rebuildCentre = 0;
			float rebuildDistance = float.MaxValue;
			int live = 0;
			foreach (River river in _rivers)
			{
				float rough = high ? float.MaxValue : RoughDistance(river, camDir);
				if (rough > Reach + 300)
				{
					editsChanged |= DropAll(river, remove);
					continue;
				}

				if (!river.Prepared)
				{
					// (one a tick: each reads its bed's heights back from the GPU)
					if (!prepared)
					{
						PrepareRiver(river, shape);
						prepared = true;
					}

					continue;
				}

				if (river.Dir == null)
				{
					continue;
				}

				int nearest = 0;
				float nearestD = float.MaxValue;
				for (int i = 0; i < river.Dir.Length; i += 2)
				{
					float d = Metres(river.Dir[i], camDir);
					if (d < nearestD)
					{
						nearestD = d;
						nearest = i;
					}
				}

				if (nearestD > Reach)
				{
					editsChanged |= DropAll(river, remove);
					continue;
				}

				int centre = Mathf.Clamp(Mathf.RoundToInt(nearest / (float)Quantum) * Quantum, 0, river.Dir.Length - 1);
				if (river.Live != null)
				{
					live++;
					if (Mathf.Abs(centre - river.Live.Centre) < Quantum)
					{
						continue;
					}
				}

				if (river.Pending != null || Building)
				{
					continue;
				}

				if (nearestD < rebuildDistance)
				{
					rebuild = river;
					rebuildCentre = centre;
					rebuildDistance = nearestD;
				}
			}

			if (rebuild != null)
			{
				rebuild.Pending = BeginWindow(rebuild, rebuildCentre);
				_buildingRiver = rebuild;
				editsChanged = true;
			}

			// Lakes: the same, each its own patch
			int lakes = 0;
			foreach (Lake lake in _lakes)
			{
				float d = high ? float.MaxValue : Metres(lake.Centre, camDir);
				if (d > Reach + lake.Radius + 200)
				{
					if (lake.Patch != null)
					{
						if (lake.Patch.Hole != null)
						{
							remove.Add(lake.Patch.Hole);
						}

						lake.Patch.Remove(false);
						lake.Patch = null;
						if (_buildingLake == lake)
						{
							_buildingLake = null;
						}

						if (lake.Water)
						{
							Destroy(lake.Water);
						}

						Edits.edits.Remove(lake.Edit);
						editsChanged = true;
					}

					continue;
				}

				if (lake.Patch != null)
				{
					lakes++;
				}
				else if (d < Reach + lake.Radius && !Building)
				{
					if (!lake.Prepared)
					{
						PrepareLake(lake, shape);
					}

					Edits.edits.Add(lake.Edit);
					GroundEdits.Install(shape, _body.radius, Edits);
					GroundEdits.Changed();
					lake.Patch = new GroundPatch(lake.Edit, LakeGrid);
					lake.Patch.Begin(_body, _generator, false);
					_buildingLake = lake;
					lakes++;
					editsChanged = true;
				}
			}

			RiversLive = live;
			LakesLive = lakes;
			if (remove.Count > 0)
			{
				TerrainHoles.RemoveRange(_body, remove);
				Report = $"{remove.Count} patches taken away in {watch.ElapsedMilliseconds} ms, {live} river windows and {lakes} lakes live";
			}

			if (editsChanged)
			{
				GroundEdits.Changed();
			}
		}

		private bool Building => _buildingRiver != null || _buildingLake != null;

		/// A step of the window or lake being built, every frame; once its ground is in, its hole is cut and its water
		/// laid (and a river's old window taken out)
		private void StepBuild()
		{
			if (_buildingRiver != null && _buildingRiver.Pending == null)
			{
				_buildingRiver = null;
			}

			if (_buildingRiver != null && _buildingRiver.Pending.Patch.Step())
			{
				River river = _buildingRiver;
				_buildingRiver = null;
				Window made = river.Pending;
				river.Pending = null;
				List<TerrainHoles.Hole> remove = new List<TerrainHoles.Hole>();
				if (river.Live != null)
				{
					Drop(river.Live, remove);
				}

				if (made.Patch.Ready)
				{
					made.Water = MakeWater($"River {river.Plan.id} Water", RiverMesh(river, made.From, made.To));
				}
				else
				{
					Debug.LogWarning("Water: " + made.Patch.Report);
					made.Patch.Remove(false);
					made.Patch = null;
				}

				river.Live = made;
				if (remove.Count > 0)
				{
					TerrainHoles.RemoveRange(_body, remove);
				}

				if (made.Patch != null)
				{
					TerrainHoles.Add(_body, made.Patch.Hole);
					Report = $"river {river.Plan.id}: {made.Patch.Report}";
				}

				GroundEdits.Changed();
			}

			if (_buildingLake != null && _buildingLake.Patch == null)
			{
				_buildingLake = null;
			}

			if (_buildingLake != null && _buildingLake.Patch.Step())
			{
				Lake lake = _buildingLake;
				_buildingLake = null;
				if (lake.Patch.Ready)
				{
					lake.Water = MakeWater("Lake " + lake.Plan.id, LakeMesh(lake));
					TerrainHoles.Add(_body, lake.Patch.Hole);
					Report = $"lake {lake.Plan.id}: {lake.Patch.Report}";
				}
				else
				{
					// (left without fine ground; not tried again until it goes out of reach and comes back)
					Debug.LogWarning("Water: " + lake.Patch.Report);
					Edits.edits.Remove(lake.Edit);
					GroundEdits.Changed();
				}
			}
		}

		/// Takes a river's live and pending windows away; true if the edits changed
		private bool DropAll(River river, List<TerrainHoles.Hole> remove)
		{
			bool changed = false;
			if (river.Live != null)
			{
				changed |= Drop(river.Live, remove);
				river.Live = null;
			}

			if (river.Pending != null)
			{
				changed |= Drop(river.Pending, remove);
				river.Pending = null;
			}

			return changed;
		}

		/// Removes a window's edit, fine ground and water (its hole to be taken out by the caller); true if the edits changed
		private bool Drop(Window window, List<TerrainHoles.Hole> remove)
		{
			if (window.Patch != null)
			{
				if (window.Patch.Hole != null)
				{
					remove.Add(window.Patch.Hole);
				}

				window.Patch.Remove(false);
			}

			if (window.Water)
			{
				Destroy(window.Water);
			}

			return Edits.edits.Remove(window.Edit);
		}

		// ---- Rivers

		private void PrepareRiver(River river, CelestialBodyShape shape)
		{
			river.Prepared = true;
			float radius = _body.radius;
			List<Vector3> line = new List<Vector3>(river.Rough);
			for (int pass = 0; pass < 2; pass++)
			{
				List<Vector3> next = new List<Vector3> { line[0] };
				for (int k = 0; k + 1 < line.Count; k++)
				{
					next.Add(Vector3.Lerp(line[k], line[k + 1], 0.25f).normalized);
					next.Add(Vector3.Lerp(line[k], line[k + 1], 0.75f).normalized);
				}

				next.Add(line[^1]);
				line = next;
			}

			// Resampled every DenseStep metres along its length
			List<Vector3> dense = new List<Vector3> { line[0] };
			float carried = 0;
			for (int k = 0; k + 1 < line.Count; k++)
			{
				float length = Metres(line[k], line[k + 1]);
				float at = DenseStep - carried;
				while (at <= length)
				{
					dense.Add(Vector3.Lerp(line[k], line[k + 1], at / length).normalized);
					at += DenseStep;
				}

				carried = length - (at - DenseStep);
			}

			if (dense.Count < 4)
			{
				return;
			}

			int n = dense.Count;
			river.Dir = dense.ToArray();
			river.HalfWidth = new float[n];
			float end = Mathf.Clamp(2f + 2.5f * Mathf.Sqrt(Mathf.Max(0, river.Plan.flow)), 2.5f, 12f);
			float start = Mathf.Max(1.2f, end * 0.35f);
			for (int i = 0; i < n; i++)
			{
				river.HalfWidth[i] = Mathf.Lerp(start, end, i / (float)(n - 1));
			}

			// The lowest ground across the width at each point, then a bed that never rises downstream
			Vector3[] probes = new Vector3[n * 3];
			for (int i = 0; i < n; i++)
			{
				Vector3 side = Side(river.Dir, i);
				float w = river.HalfWidth[i] / radius;
				probes[i * 3] = river.Dir[i];
				probes[i * 3 + 1] = (river.Dir[i] + side * w).normalized;
				probes[i * 3 + 2] = (river.Dir[i] - side * w).normalized;
			}

			float[] ground = GroundEdits.Sample(shape, radius, probes);
			river.Bed = new float[n];
			for (int i = 0; i < n; i++)
			{
				float low = Mathf.Min(ground[i * 3], Mathf.Min(ground[i * 3 + 1], ground[i * 3 + 2])) - Depth;
				river.Bed[i] = i == 0 ? low : Mathf.Min(low, river.Bed[i - 1] - Fall * DenseStep);
			}
		}

		/// The unit tangent across the river at a dense point, in the planet's space
		private static Vector3 Side(Vector3[] dir, int i)
		{
			Vector3 tangent = dir[Mathf.Min(dir.Length - 1, i + 1)] - dir[Mathf.Max(0, i - 1)];
			return Vector3.Cross(tangent, dir[i]).normalized;
		}

		/// Starts a window of the river round a dense point: its edit in, its fine ground building (StepBuild finishes it)
		private Window BeginWindow(River river, int centre)
		{
			int n = river.Dir.Length;
			Window w = new Window { Centre = centre, From = Mathf.Max(0, centre - Half), To = Mathf.Min(n - 1, centre + Half) };
			float radius = _body.radius;
			int mid = (w.From + w.To) / 2;
			SiteMap map = new SiteMap(river.Dir[mid], river.Dir[w.To] - river.Dir[w.From], radius);
			GroundEdit edit = new GroundEdit
			{
				name = $"River {river.Plan.id} Window", kind = GroundEditKind.Channel, centre = map.Centre, east = map.East, skirt = Skirt, depth = Depth,
			};
			for (int i = w.From; i <= w.To; i++)
			{
				Vector2 m = map.ToMap(river.Dir[i]);
				edit.points.Add(new Vector4(m.x, m.y, river.Bed[i], river.HalfWidth[i]));
			}

			w.Edit = edit;
			Edits.edits.Add(edit);
			GroundEdits.Install(_generator.body.shape, radius, Edits);
			GroundEdits.Changed();
			w.Patch = new GroundPatch(edit, RiverGrid);
			w.Patch.Begin(_body, _generator, false);
			return w;
		}

		private Mesh RiverMesh(River river, int first, int last)
		{
			float radius = _body.radius;
			float[] across = { -1f, -0.5f, 0f, 0.5f, 1f };
			float[] alpha = { 0f, 0.75f, 0.88f, 0.75f, 0f };
			float[] deep = { 0.1f, 0.5f, 0.9f, 0.5f, 0.1f };
			int count = last - first + 1;
			List<Vector3> vertices = new List<Vector3>(), normals = new List<Vector3>();
			List<Vector2> uvs = new List<Vector2>();
			List<Color> colours = new List<Color>();
			for (int i = first; i <= last; i++)
			{
				Vector3 side = Side(river.Dir, i);
				float level = radius + river.Bed[i] + WaterAbove;
				for (int c = 0; c < across.Length; c++)
				{
					Vector3 d = (river.Dir[i] + side * (across[c] * river.HalfWidth[i] * 0.95f / radius)).normalized;
					vertices.Add(d * level);
					normals.Add(d);
					uvs.Add(new Vector2(c / 4f, i * DenseStep / 4f));
					colours.Add(new Color(deep[c], 0, 0, alpha[c]));
				}
			}

			List<int> triangles = new List<int>();
			for (int i = 0; i + 1 < count; i++)
			{
				for (int c = 0; c + 1 < across.Length; c++)
				{
					int a = i * 5 + c, b = a + 1, d = a + 5, e = d + 1;
					triangles.AddRange(new[] { a, b, d, b, e, d });
				}
			}

			return Finish($"River {river.Plan.id} Water", vertices, normals, uvs, colours, triangles);
		}

		// ---- Lakes

		private void PrepareLake(Lake lake, CelestialBodyShape shape)
		{
			lake.Prepared = true;
			float radius = _body.radius;
			SiteMap map = new SiteMap(lake.Centre, SiteMap.EastAt(lake.Centre, 0), radius);
			Vector3[] ring = new Vector3[LakeSides];
			List<Vector2> polygon = new List<Vector2>();
			for (int k = 0; k < LakeSides; k++)
			{
				float a = k * Mathf.PI * 2 / LakeSides;
				Vector2 m = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * lake.Radius;
				polygon.Add(m);
				ring[k] = map.Direction(m);
			}

			float[] h = GroundEdits.Sample(shape, radius, ring);
			float low = float.MaxValue;
			for (int k = 0; k < LakeSides; k++)
			{
				low = Mathf.Min(low, h[k]);
			}

			lake.Level = low;
			lake.Edit = GroundEdits.Basin("Lake " + lake.Plan.id, map.Centre, map.East, polygon, low, 3f, 8f);
		}

		private Mesh LakeMesh(Lake lake)
		{
			float radius = _body.radius;
			SiteMap map = new SiteMap(lake.Centre, SiteMap.EastAt(lake.Centre, 0), radius);
			float level = radius + lake.Level - 0.3f;
			List<Vector3> vertices = new List<Vector3> { lake.Centre * level };
			List<Vector3> normals = new List<Vector3> { lake.Centre };
			List<Vector2> uvs = new List<Vector2> { new Vector2(0.5f, 0) };
			List<Color> colours = new List<Color> { new Color(0.9f, 0, 0, 0.9f) };
			List<int> triangles = new List<int>();
			for (int k = 0; k < LakeSides; k++)
			{
				float a = k * Mathf.PI * 2 / LakeSides;
				Vector3 d = map.Direction(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * lake.Radius * 0.98f);
				vertices.Add(d * level);
				normals.Add(d);
				uvs.Add(new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f) * 10);
				colours.Add(new Color(0.3f, 0, 0, 0.35f));
				triangles.AddRange(new[] { 0, 1 + k, 1 + (k + 1) % LakeSides });
			}

			return Finish("Lake " + lake.Plan.id + " Water", vertices, normals, uvs, colours, triangles);
		}

		private static Mesh Finish(string meshName, List<Vector3> vertices, List<Vector3> normals, List<Vector2> uvs, List<Color> colours, List<int> triangles)
		{
			// Wound so it faces up (out from the planet)
			if (triangles.Count >= 3)
			{
				Vector3 a = vertices[triangles[0]], b = vertices[triangles[1]], c = vertices[triangles[2]];
				if (Vector3.Dot(Vector3.Cross(b - a, c - a), normals[triangles[0]]) < 0)
				{
					for (int k = 0; k + 2 < triangles.Count; k += 3)
					{
						(triangles[k + 1], triangles[k + 2]) = (triangles[k + 2], triangles[k + 1]);
					}
				}
			}

			Mesh mesh = new Mesh { name = meshName, indexFormat = vertices.Count > 60000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
			mesh.SetVertices(vertices);
			mesh.SetNormals(normals);
			mesh.SetUVs(0, uvs);
			mesh.SetColors(colours);
			mesh.SetTriangles(triangles, 0);
			mesh.RecalculateBounds();
			return mesh;
		}

		private GameObject MakeWater(string waterName, Mesh mesh)
		{
			if (!_group)
			{
				_group = new GameObject("Surfaces") { layer = gameObject.layer }.transform;
				_group.SetParent(transform, false);
			}

			GameObject go = new GameObject(waterName) { layer = gameObject.layer };
			go.transform.SetParent(_group, false);
			go.AddComponent<MeshFilter>().sharedMesh = mesh;
			MeshRenderer renderer = go.AddComponent<MeshRenderer>();
			renderer.sharedMaterial = _water;
			renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
			return go;
		}

		private void OnDestroy()
		{
			if (Ready && _body && WorldStreamer.Instance)
			{
				List<TerrainHoles.Hole> remove = new List<TerrainHoles.Hole>();
				foreach (River river in _rivers)
				{
					DropAll(river, remove);
				}

				foreach (Lake lake in _lakes)
				{
					if (lake.Patch != null)
					{
						if (lake.Patch.Hole != null)
						{
							remove.Add(lake.Patch.Hole);
						}

						lake.Patch.Remove(false);
						Edits.edits.Remove(lake.Edit);
					}
				}

				TerrainHoles.RemoveRange(_body, remove);
				GroundEdits.Changed();
			}

			if (_water)
			{
				Destroy(_water);
			}

			if (Instance == this)
			{
				Instance = null;
			}
		}
	}
}
