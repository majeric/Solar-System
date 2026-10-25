using System;
using HumbleAbode;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Unity.Profiling;
using UnityEditor;
using UnityEngine;
using UnityEngine.Profiling;

namespace World
{
	/// Measuring tool for the world performance pass (play mode, from evals driven by tools/perf-survey.py): stands the
	/// astronaut on a place, then measures the view (frame times, render counters, each layer switched off in turn, lights,
	/// meshes) or watches the streaming for hitches. Results go to Temp/perf/NAME.json
	public static class PerfSurvey
	{
		private static CelestialBody Body()
		{
			return UnityEngine.Object.FindObjectsByType<CelestialBody>(FindObjectsSortMode.None).FirstOrDefault(b => b.bodyName == "Humble Abode");
		}

		/// The settlements of the plan: name, kind, province
		public static string Settlements()
		{
			WorldPlan plan = WorldStreamer.Instance.Plan;
			StringBuilder text = new StringBuilder();
			foreach (PlanSettlement s in plan.settlements)
			{
				text.Append($"{s.id}:{s.name}:kind{s.kind}:{plan.provinces[s.province].name}; ");
			}

			return text.ToString();
		}

		public static string PathBelow(Transform t, Transform root, int depth)
		{
			List<string> names = new List<string>();
			for (Transform c = t; c && c != root; c = c.parent)
			{
				names.Add(c.name);
			}

			names.Reverse();
			return string.Join("/", names.Take(depth));
		}

		// ---- standing

		/// Stands the astronaut on the ground at a direction (body-local), clearing the countryside's focus override
		public static string Stand(Vector3 direction, float above = 2)
		{
			PlayerController player = UnityEngine.Object.FindFirstObjectByType<PlayerController>(FindObjectsInactive.Include);
			CelestialBody body = Body();
			Vector3 d = direction.normalized;
			Vector3 at = SiteViews.Point(d, above);
			Vector3 up = (at - body.Position).normalized;
			IRotatingFrame frame = RotatingFrame.Of(body);
			Vector3 velocity = frame != null ? frame.VelocityAt(at) : body.VelocityAt(at);
			Quaternion rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(body.transform.up, up).normalized, up);
			player.transform.SetPositionAndRotation(at, rotation);
			player.Rigidbody.position = at;
			player.Rigidbody.rotation = rotation;
			player.SetVelocity(velocity);
			Physics.SyncTransforms();
			CountrysideStreamer.Focus = null;
			return "stood at " + d;
		}

		/// Stands on a settlement's centre (or its pad), asking the world streamer to build it first
		public static string StandAtSettlement(string name, bool pad = false)
		{
			PlanSettlement s = WorldStreamer.Instance.Plan.settlements.First(x => x.name == name);
			WorldStreamer.Instance.Request(name);
			return Stand(pad ? new Vector3(s.padX, s.padY, s.padZ) : new Vector3(s.x, s.y, s.z));
		}

		public static string BuiltState()
		{
			StringBuilder text = new StringBuilder();
			foreach (KeyValuePair<string, SettlementBuild3D> kv in WorldStreamer.Instance.Live)
			{
				text.Append($"{kv.Key}: built {kv.Value.Built} failed {kv.Value.Failed} tris {kv.Value.Triangles} renderers {kv.Value.Renderers}; ");
			}

			return text + " | " + CountrysideStreamer.Instance.Report();
		}

		// ---- the survey

		[Serializable]
		public class LayerNumbers
		{
			public string layer;
			public int renderers, uniqueMeshes, inViewRenderers;
			public long inViewTriangles, meshBytes;
			public float deltaTriangles, deltaDrawCalls, deltaSetPass, deltaFrameMs;
		}

		[Serializable]
		public class Result
		{
			public string name, site;
			public float seconds;
			public int frames;
			public float avgMs, p95Ms, worstMs, avgCpuMs, avgGpuMs;
			public float triangles, vertices, drawCalls, setPass, batches, shadowCasters;
			public int lights, shadowLights, pointLights, spotLights;
			public string lightNote, countryside, wild;
			public List<LayerNumbers> layers = new List<LayerNumbers>();
			public long totalMeshBytes, gcHeapBytes;
		}

		private static readonly string[] LayerNames =
			{ "settlements", "countryside", "railways", "sites", "water", "ground patches", "planet", "wild scatter", "space elevator" };

		private static IEnumerator _job;
		public static string Status = "idle";

		private static string LayerOf(Transform t, Transform body)
		{
			string path = PathBelow(t, body, 2);
			string top = path.Split('/')[0];
			switch (top)
			{
				case "World":
					return "settlements";
				case "Railways":
					return "railways";
				case "Ancient Sites":
					return "sites";
				case "Water":
					return "water";
				case "Space Elevator":
					return "space elevator";
				case "Body Generator":
					return path.EndsWith("Ground") ? "ground patches" : "planet";
				default:
					return null;
			}
		}

		private static readonly Stack<IEnumerator> Stack = new Stack<IEnumerator>();

		/// Runs the job one step per editor tick, descending into any enumerator it yields
		private static void Tick()
		{
			while (Stack.Count > 0)
			{
				IEnumerator top = Stack.Peek();
				if (!top.MoveNext())
				{
					Stack.Pop();
					continue;
				}

				if (top.Current is IEnumerator inner)
				{
					Stack.Push(inner);
					continue;
				}

				return;
			}

			EditorApplication.update -= Tick;
			Status = "idle";
			_job = null;
		}

		private static void Run(IEnumerator job)
		{
			_job = job;
			Stack.Clear();
			Stack.Push(job);
			EditorApplication.update -= Tick;
			EditorApplication.update += Tick;
		}

		private static IEnumerator Frames(int n)
		{
			int target = Time.frameCount + n;
			while (Time.frameCount < target)
			{
				yield return null;
			}
		}

		private static IEnumerator Seconds(float s)
		{
			float end = Time.realtimeSinceStartup + s;
			while (Time.realtimeSinceStartup < end)
			{
				yield return null;
			}
		}

		private class Rec
		{
			private readonly Dictionary<string, ProfilerRecorder> _recorders = new Dictionary<string, ProfilerRecorder>();
			private static readonly string[] Render = { "Triangles Count", "Vertices Count", "Draw Calls Count", "SetPass Calls Count", "Batches Count", "Shadow Casters Count" };

			public Rec(params string[] extra)
			{
				foreach (string n in Render)
				{
					_recorders[n] = ProfilerRecorder.StartNew(ProfilerCategory.Render, n);
				}

				foreach (string n in extra)
				{
					_recorders[n] = ProfilerRecorder.StartNew(new ProfilerCategory("Any"), n, 1, ProfilerRecorderOptions.Default | ProfilerRecorderOptions.SumAllSamplesInFrame);
				}
			}

			public double Get(string n)
			{
				return _recorders.TryGetValue(n, out ProfilerRecorder r) && r.Valid ? r.LastValue : 0;
			}

			public void Dispose()
			{
				foreach (ProfilerRecorder r in _recorders.Values)
				{
					r.Dispose();
				}
			}
		}

		private static List<Renderer> RenderersOf(string layer, Transform body)
		{
			return body.GetComponentsInChildren<Renderer>(false).Where(r => LayerOf(r.transform, body) == layer).ToList();
		}

		private static void SetLayer(string layer, bool on, Transform body, Dictionary<string, List<Renderer>> cache)
		{
			switch (layer)
			{
				case "countryside":
					if (CountrysideStreamer.Instance)
					{
						CountrysideStreamer.Instance.enabled = on;
					}

					return;
				case "wild scatter":
					if (WildScatter.Instance)
					{
						WildScatter.Instance.enabled = on;
					}

					return;
			}

			if (on)
			{
				if (cache.TryGetValue(layer, out List<Renderer> list))
				{
					foreach (Renderer r in list)
					{
						if (r)
						{
							r.enabled = true;
						}
					}
				}
			}
			else
			{
				cache[layer] = RenderersOf(layer, body);
				foreach (Renderer r in cache[layer])
				{
					r.enabled = false;
				}
			}
		}

		/// Collect frames for the time given: frame ms, and the render counters
		private static IEnumerator Collect(float seconds, Rec rec, List<float> ms, List<double[]> counters, List<float> cpu, List<float> gpu)
		{
			FrameTiming[] timing = new FrameTiming[1];
			int last = Time.frameCount;
			float end = Time.realtimeSinceStartup + seconds;
			while (Time.realtimeSinceStartup < end)
			{
				if (Time.frameCount != last)
				{
					last = Time.frameCount;
					ms.Add(Time.unscaledDeltaTime * 1000f);
					counters.Add(new[]
					{
						rec.Get("Triangles Count"), rec.Get("Vertices Count"), rec.Get("Draw Calls Count"), rec.Get("SetPass Calls Count"),
						rec.Get("Batches Count"), rec.Get("Shadow Casters Count")
					});
					FrameTimingManager.CaptureFrameTimings();
					if (FrameTimingManager.GetLatestTimings(1, timing) > 0)
					{
						cpu.Add((float)timing[0].cpuFrameTime);
						gpu.Add((float)timing[0].gpuFrameTime);
					}
				}

				yield return null;
			}
		}

		private static double Mean(List<double[]> c, int i)
		{
			return c.Count == 0 ? 0 : c.Average(x => x[i]);
		}

		/// Measure the current view: frame times over the seconds given, the render counters, then each layer switched
		/// off in turn (counter and frame time deltas), the lights and the meshes. Writes Temp/perf/NAME.json
		public static string Measure(string name, string site, float seconds = 10, bool ablate = true)
		{
			if (_job != null)
			{
				return "busy: " + Status;
			}

			Run(MeasureJob(name, site, seconds, ablate));
			return "queued " + name;
		}

		private static IEnumerator MeasureJob(string name, string site, float seconds, bool ablate)
		{
			Status = "measuring " + name;
			Result result = new Result { name = name, site = site, seconds = seconds };
			Rec rec = new Rec();
			Transform body = Body().transform;
			Camera cam = Camera.main;
			yield return Seconds(2);

			List<float> ms = new List<float>(), cpu = new List<float>(), gpu = new List<float>();
			List<double[]> counters = new List<double[]>();
			yield return Collect(seconds, rec, ms, counters, cpu, gpu);
			result.frames = ms.Count;
			if (ms.Count > 0)
			{
				List<float> sorted = ms.OrderBy(x => x).ToList();
				result.avgMs = ms.Average();
				result.p95Ms = sorted[Mathf.Min(sorted.Count - 1, (int)(sorted.Count * 0.95f))];
				result.worstMs = sorted[sorted.Count - 1];
			}

			result.avgCpuMs = cpu.Count > 0 ? cpu.Average() : 0;
			result.avgGpuMs = gpu.Count > 0 ? gpu.Average() : 0;
			result.triangles = (float)Mean(counters, 0);
			result.vertices = (float)Mean(counters, 1);
			result.drawCalls = (float)Mean(counters, 2);
			result.setPass = (float)Mean(counters, 3);
			result.batches = (float)Mean(counters, 4);
			result.shadowCasters = (float)Mean(counters, 5);

			Light[] lights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.enabled && l.gameObject.activeInHierarchy).ToArray();
			result.lights = lights.Length;
			result.shadowLights = lights.Count(l => l.shadows != LightShadows.None);
			result.pointLights = lights.Count(l => l.type == LightType.Point);
			result.spotLights = lights.Count(l => l.type == LightType.Spot);
			result.lightNote = string.Join(", ", lights.GroupBy(l => l.type + (l.shadows != LightShadows.None ? " shadowed" : "")).Select(g => g.Key + " " + g.Count()));

			Plane[] planes = GeometryUtility.CalculateFrustumPlanes(cam);
			foreach (string layer in LayerNames)
			{
				LayerNumbers n = new LayerNumbers { layer = layer };
				if (layer != "countryside" && layer != "wild scatter")
				{
					HashSet<Mesh> meshes = new HashSet<Mesh>();
					foreach (Renderer r in RenderersOf(layer, body))
					{
						Mesh m = MeshOf(r);
						n.renderers++;
						if (!m)
						{
							continue;
						}

						if (meshes.Add(m))
						{
							n.meshBytes += Profiler.GetRuntimeMemorySizeLong(m);
						}

						if (GeometryUtility.TestPlanesAABB(planes, r.bounds))
						{
							n.inViewRenderers++;
							for (int sub = 0; sub < m.subMeshCount; sub++)
							{
								n.inViewTriangles += (long)m.GetIndexCount(sub) / 3;
							}
						}
					}

					n.uniqueMeshes = meshes.Count;
				}

				result.layers.Add(n);
			}

			CountrysideStreamer cs = CountrysideStreamer.Instance;
			result.countryside = cs ? $"{cs.DrawCalls} calls, {cs.DrawnInstances} instances, {cs.DrawnTriangles} tris (main camera); live cells {cs.LiveCells}" : "none";
			WildScatter wild = WildScatter.Instance;
			result.wild = wild ? $"{wild.DrawCalls} calls, {wild.DrawnInstances} instances, {wild.DrawnTriangles} tris" : "none";
			result.gcHeapBytes = GC.GetTotalMemory(false);
			result.totalMeshBytes = result.layers.Sum(l => l.meshBytes);

			// Each layer off in turn: the counters and frame time it was worth
			if (ablate)
			{
				Dictionary<string, List<Renderer>> cache = new Dictionary<string, List<Renderer>>();
				foreach (LayerNumbers n in result.layers)
				{
					Status = "ablating " + n.layer;
					SetLayer(n.layer, false, body, cache);
					yield return Frames(8);
					List<float> ms2 = new List<float>(), cpu2 = new List<float>(), gpu2 = new List<float>();
					List<double[]> c2 = new List<double[]>();
					yield return Collect(3, rec, ms2, c2, cpu2, gpu2);
					SetLayer(n.layer, true, body, cache);
					n.deltaTriangles = result.triangles - (float)Mean(c2, 0);
					n.deltaDrawCalls = result.drawCalls - (float)Mean(c2, 2);
					n.deltaSetPass = result.setPass - (float)Mean(c2, 3);
					n.deltaFrameMs = ms2.Count > 0 ? result.avgMs - ms2.Average() : 0;
					yield return Frames(4);
				}
			}

			rec.Dispose();
			Directory.CreateDirectory("Temp/perf");
			File.WriteAllText($"Temp/perf/{name}.json", JsonUtility.ToJson(result, true));
		}

		private static Mesh MeshOf(Renderer r)
		{
			if (r is MeshRenderer)
			{
				MeshFilter f = r.GetComponent<MeshFilter>();
				return f ? f.sharedMesh : null;
			}

			return r is SkinnedMeshRenderer s ? s.sharedMesh : null;
		}

		// ---- streaming

		private static readonly string[] Markers =
		{
			"WorldStreamer.Update()", "WorldStreamer.LateUpdate()", "CountrysideStreamer.Update()", "RailNetwork.Update()", "RailNetwork.LateUpdate()",
			"AncientSiteStreamer.Update()", "WaterStreamer.Update()", "WildScatter.Update()", "SettlementStreamer.Update()", "RuinStreamer.Update()",
			"CelestialBodyGenerator.Update()", "Update.ScriptRunBehaviourUpdate", "FixedUpdate.PhysicsFixedUpdate", "Camera.Render", "Mesh.Upload", "Physics.BakeMesh"
		};

		[Serializable]
		public class Hitch
		{
			public int frame;
			public float at, ms;
			public string markers, logs;
		}

		[Serializable]
		public class WatchResult
		{
			public string name;
			public int frames;
			public float avgMs, worstMs;
			public List<Hitch> hitches = new List<Hitch>();
			public List<string> logs = new List<string>();
		}

		/// Records every frame over the seconds given while the world streams (the caller has just teleported): hitches
		/// over hitchMs with the script markers of the frame and any log line printed in it. Writes Temp/perf/NAME.json
		public static string Watch(string name, float seconds, float hitchMs = 30)
		{
			if (_job != null)
			{
				return "busy: " + Status;
			}

			Run(WatchJob(name, seconds, hitchMs));
			return "queued " + name;
		}

		private static IEnumerator WatchJob(string name, float seconds, float hitchMs)
		{
			Status = "watching " + name;
			Rec rec = new Rec(Markers);
			WatchResult result = new WatchResult { name = name };
			List<string> pending = new List<string>();
			float start = Time.realtimeSinceStartup;
			Application.LogCallback hook = (text, trace, type) =>
			{
				string line = $"[{Time.realtimeSinceStartup - start:F2}s f{Time.frameCount}] {type}: {text}";
				pending.Add(line);
				result.logs.Add(line);
			};
			Application.logMessageReceived += hook;
			int last = Time.frameCount;
			List<float> all = new List<float>();
			while (Time.realtimeSinceStartup - start < seconds)
			{
				if (Time.frameCount != last)
				{
					last = Time.frameCount;
					float ms = Time.unscaledDeltaTime * 1000f;
					all.Add(ms);
					if (ms >= hitchMs)
					{
						Hitch h = new Hitch { frame = last, at = Time.realtimeSinceStartup - start, ms = ms };
						h.markers = string.Join(", ", Markers.Select(m => (m, v: rec.Get(m))).Where(x => x.v > 0).Select(x => $"{x.m} {x.v / 1e6:F1}ms"));
						h.logs = string.Join(" || ", pending);
						result.hitches.Add(h);
					}

					pending.Clear();
				}

				yield return null;
			}

			Application.logMessageReceived -= hook;
			rec.Dispose();
			result.frames = all.Count;
			result.avgMs = all.Count > 0 ? all.Average() : 0;
			result.worstMs = all.Count > 0 ? all.Max() : 0;
			Directory.CreateDirectory("Temp/perf");
			File.WriteAllText($"Temp/perf/{name}.json", JsonUtility.ToJson(result, true));
		}
	}
}
