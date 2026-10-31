using System.Collections.Generic;
using System.IO;
using System.Text;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;

/// Watches the frame rate while anyone plays and, whenever it dips, writes down why (Majeric, 2026-10-27: "collect
/// framerate data and a cross section of the scene as the scene dips into the red ... Maybe into the low yellow too?
/// That way I can fly around and collect data for you"). A dip is the last half second averaging under LowFps (the
/// low yellow) or under RedFps (the red), or one frame taking longer than Hitch. Each one gets a report: the frame
/// times (CPU and GPU), where the worst frame's time went by the main loop's markers, the render counters, where the
/// camera was, what the builders were doing (RefreshLog's last lines) and what is drawn, grouped by what made it; and a
/// small picture of the view. Written to Temp/perf-capture/&lt;the play's start&gt;/: events.tsv, one line a dip, and
/// NNN.txt and NNN.jpg for each. At most one capture every Gap seconds, and its own cost is never counted as a dip.
/// The capture is spread over frames (the renderers a slice a frame, the files written on a worker) and reports its
/// own main-thread cost: done in one frame it took 35-50 ms, a hitch of its own at every dip (2026-10-29)
public class PerfCapture : MonoBehaviour
{
	/// Set false to capture nothing
	public static bool Enabled = true;

	/// The low yellow and the red (frames a second, averaged over Window), and a single frame this long (ms)
	public const float LowFps = 45, RedFps = 30, Hitch = 50;

	/// The averaging window and the least time between captures (s)
	private const float Window = 0.5f, Gap = 3;

	/// Frames kept for the markers (the worst of them is reported)
	private const int Kept = 60;

	/// The picture's width (px)
	private const int PictureWidth = 640;

	/// Renderers looked at a frame for the cross-section
	private const int RenderersPerFrame = 1500;

	/// Where this play's captures go
	public static string Folder { get; private set; }

	/// How many dips captured this play
	public static int Count { get; private set; }

	private static readonly string[] MarkerNames =
	{
		"PlayerLoop", "FixedUpdate.PhysicsFixedUpdate", "Physics.Simulate", "BehaviourUpdate", "LateBehaviourUpdate",
		"PreLateUpdate.ScriptRunBehaviourLateUpdate", "Update.ScriptRunDelayedTasks", "Camera.Render", "Culling",
		"Shadows.RenderShadowmap", "Render.OpaqueGeometry", "Render.TransparentGeometry", "Camera.ImageEffects",
		"PostLateUpdate.FinishFrameRendering", "GC.Collect", "Gfx.WaitForPresentOnGfxThread", "Gfx.WaitForRenderThread",
		"WaitForTargetFPS", "EditorLoop"
	};

	private static readonly string[] CounterNames =
	{
		"Draw Calls Count", "Batches Count", "SetPass Calls Count", "Triangles Count", "Vertices Count", "Shadow Casters Count",
		"Visible Skinned Meshes Count", "GC Allocated In Frame"
	};

	private readonly List<ProfilerRecorder> markers = new List<ProfilerRecorder>();
	private readonly List<ProfilerRecorder> counters = new List<ProfilerRecorder>();

	/// The kept frames, oldest first: each frame's time (ms), its markers (ms) and counters
	private readonly Queue<(int frame, float ms, double[] markers, long[] counters)> frames = new Queue<(int, float, double[], long[])>();

	/// The frame times over the window
	private readonly Queue<(float at, float ms)> recent = new Queue<(float, float)>();

	private readonly FrameTiming[] timing = new FrameTiming[1];
	private float quietUntil;
	private StreamWriter events;
	private bool capturing;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	private static void Install()
	{
		if (!Enabled || !(Application.isEditor || Debug.isDebugBuild))
		{
			return;
		}
		GameObject go = new GameObject("Perf Capture");
		DontDestroyOnLoad(go);
		go.AddComponent<PerfCapture>();
	}

	private void OnEnable()
	{
		foreach (string name in MarkerNames)
		{
			markers.Add(ProfilerRecorder.StartNew(new ProfilerCategory("Any"), name));
		}
		foreach (string name in CounterNames)
		{
			counters.Add(ProfilerRecorder.StartNew(name.StartsWith("GC") ? ProfilerCategory.Memory : ProfilerCategory.Render, name));
		}
		Count = 0;
		Folder = Path.Combine("Temp", "perf-capture", System.DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss"));
		// The first seconds of play load everything: not counted
		quietUntil = Time.unscaledTime + 10;
	}

	private void OnDisable()
	{
		foreach (ProfilerRecorder r in markers)
		{
			r.Dispose();
		}
		foreach (ProfilerRecorder r in counters)
		{
			r.Dispose();
		}
		markers.Clear();
		counters.Clear();
		events?.Dispose();
		events = null;
	}

	private void LateUpdate()
	{
		if (!Enabled)
		{
			return;
		}
		FrameTimingManager.CaptureFrameTimings();
		float now = Time.unscaledTime;
		float ms = Time.unscaledDeltaTime * 1000;

		// The last frame's markers and counters (a recorder's last value is the frame before this one), in the arrays
		// of the frame that falls out of the kept ones: a watcher that runs every frame makes no garbage
		double[] markerMs = null;
		long[] counterValues = null;
		while (frames.Count >= Kept)
		{
			(int _, float _, double[] oldMarkers, long[] oldCounters) = frames.Dequeue();
			markerMs = oldMarkers;
			counterValues = oldCounters;
		}
		markerMs ??= new double[markers.Count];
		counterValues ??= new long[counters.Count];
		for (int i = 0; i < markers.Count; i++)
		{
			markerMs[i] = markers[i].Valid ? markers[i].LastValue / 1e6 : -1;
		}
		for (int i = 0; i < counters.Count; i++)
		{
			counterValues[i] = counters[i].Valid ? counters[i].LastValue : -1;
		}
		frames.Enqueue((Time.frameCount - 1, ms, markerMs, counterValues));
		recent.Enqueue((now, ms));
		while (recent.Count > 0 && recent.Peek().at < now - Window)
		{
			recent.Dequeue();
		}

		if (now < quietUntil || capturing || Time.timeScale == 0)
		{
			return;
		}
		float sum = 0, worst = 0;
		foreach ((float _, float frameMs) in recent)
		{
			sum += frameMs;
			worst = Mathf.Max(worst, frameMs);
		}
		float fps = recent.Count / Mathf.Max(sum / 1000, 1e-5f);
		string kind = fps < RedFps ? "red" : fps < LowFps ? "low yellow" : ms > Hitch ? "hitch" : null;
		if (kind == null)
		{
			return;
		}
		StartCoroutine(Capture(kind, fps, worst));
		quietUntil = now + Gap;
	}

	/// One dip's report, over several frames: the frame's numbers at once, then the renderers a slice a frame, then
	/// the files written on a worker thread
	private System.Collections.IEnumerator Capture(string kind, float fps, float worst)
	{
		capturing = true;
		System.Diagnostics.Stopwatch cost = System.Diagnostics.Stopwatch.StartNew();
		int startFrame = Time.frameCount;
		Count++;
		// Made now: the picture is saved by a worker a frame or two from now
		Directory.CreateDirectory(Folder);
		string name = Count.ToString("000");
		StringBuilder text = new StringBuilder();
		text.AppendLine($"Dip {Count}: {kind}, {fps:F0} fps over the last {Window} s, the worst frame {worst:F1} ms (frame {Time.frameCount}, {Time.unscaledTime:F1} s into play)");

		// The frame times: what the CPU's main and render threads and the GPU took
		string timings = "frame timings not available";
		if (FrameTimingManager.GetLatestTimings(1, timing) > 0)
		{
			timings = $"CPU main {timing[0].cpuMainThreadFrameTime:F1} ms, CPU render {timing[0].cpuRenderThreadFrameTime:F1} ms, GPU {timing[0].gpuFrameTime:F1} ms";
		}
		text.AppendLine(timings);

		// The worst kept frame, marker by marker, beside the kept frames' average
		(int frame, float ms, double[] markers, long[] counters) worstFrame = default;
		double[] average = new double[MarkerNames.Length];
		double[] averageCounters = new double[CounterNames.Length];
		foreach ((int frame, float ms, double[] markers, long[] counters) f in frames)
		{
			if (f.ms >= worstFrame.ms)
			{
				worstFrame = f;
			}
			for (int i = 0; i < average.Length; i++)
			{
				average[i] += f.markers[i] / frames.Count;
			}
			for (int i = 0; i < averageCounters.Length; i++)
			{
				averageCounters[i] += f.counters[i] / (double)frames.Count;
			}
		}
		text.AppendLine();
		text.AppendLine($"Markers (ms): the worst frame of the last {frames.Count} (frame {worstFrame.frame}, {worstFrame.ms:F1} ms) and their average");
		for (int i = 0; i < MarkerNames.Length; i++)
		{
			if (worstFrame.markers != null && worstFrame.markers[i] >= 0)
			{
				text.AppendLine($"  {worstFrame.markers[i],7:F2} {average[i],7:F2}  {MarkerNames[i]}");
			}
		}
		text.AppendLine();
		text.AppendLine("Render counters: the worst frame, and the average");
		for (int i = 0; i < CounterNames.Length; i++)
		{
			if (worstFrame.counters != null && worstFrame.counters[i] >= 0)
			{
				text.AppendLine($"  {worstFrame.counters[i],10:N0} {averageCounters[i],10:N0}  {CounterNames[i]}");
			}
		}

		// Where the camera was
		Camera cam = Camera.main;
		string place = "no camera";
		if (cam)
		{
			place = Place(cam);
		}
		text.AppendLine();
		text.AppendLine("Camera: " + place);

		// What the builders were doing
		text.AppendLine();
		text.AppendLine("The builders' last lines (RefreshLog, the last 3 s):");
		foreach (string line in RefreshLog.Recent(3))
		{
			text.AppendLine("  " + line);
		}

		if (cam)
		{
			Picture(Path.Combine(Folder, name + ".jpg"));
		}
		string eventLine = $"{name}\t{Time.unscaledTime:F1}\t{kind}\t{fps:F0}\t{worst:F1}\t{timings}\t{Counter(worstFrame, "Triangles Count")}\t{Counter(worstFrame, "Draw Calls Count")}\t{place}";
		double busy = cost.Elapsed.TotalMilliseconds;
		double worstSlice = busy;

		// What is drawn, grouped by what made it, a slice of the renderers a frame
		text.AppendLine();
		Renderer[] renderers = FindObjectsByType<Renderer>(FindObjectsSortMode.None);
		Dictionary<string, (int count, long triangles, int shadows)> groups = new Dictionary<string, (int, long, int)>();
		int drawn = 0;
		long all = 0;
		for (int from = 0; from < renderers.Length; from += RenderersPerFrame)
		{
			if (from > 0)
			{
				busy += cost.Elapsed.TotalMilliseconds;
				worstSlice = System.Math.Max(worstSlice, cost.Elapsed.TotalMilliseconds);
				yield return null;
				cost.Restart();
			}
			CrossSection(renderers, from, Mathf.Min(renderers.Length, from + RenderersPerFrame), groups, ref drawn, ref all);
		}
		WriteCrossSection(text, groups, drawn, all);
		busy += cost.Elapsed.TotalMilliseconds;
		worstSlice = System.Math.Max(worstSlice, cost.Elapsed.TotalMilliseconds);
		text.AppendLine();
		text.AppendLine($"This capture's own cost: {busy:F1} ms on the main thread over {Time.frameCount - startFrame + 1} frames, at most {worstSlice:F1} ms in one");

		// The files, on a worker (the events file keeps its order: one capture at a time)
		string report = text.ToString();
		string folder = Folder;
		bool first = events == null;
		if (first)
		{
			events = new StreamWriter(Path.Combine(folder, "events.tsv"), false) { AutoFlush = true };
		}
		StreamWriter log = events;
		System.Threading.Tasks.Task.Run(() =>
		{
			File.WriteAllText(Path.Combine(folder, name + ".txt"), report);
			lock (log)
			{
				if (first)
				{
					log.WriteLine("dip\ttime (s)\tkind\tfps\tworst (ms)\ttimings\ttriangles\tdraw calls\tcamera");
				}
				log.WriteLine(eventLine);
			}
		});
		if (Count == 1)
		{
			Debug.Log($"Perf capture: frame rate dips are written to {Path.GetFullPath(folder)}");
		}
		capturing = false;
	}

	private static string Counter((int frame, float ms, double[] markers, long[] counters) f, string name)
	{
		int i = System.Array.IndexOf(CounterNames, name);
		return f.counters != null && i >= 0 && f.counters[i] >= 0 ? f.counters[i].ToString() : "";
	}

	/// The camera's body, its height over the body's radius, its place in the body's frame and which way it looks
	private static string Place(Camera cam)
	{
		Vector3 at = cam.transform.position;
		CelestialBody nearest = null;
		float best = float.MaxValue;
		IEnumerable<CelestialBody> bodies = GameWorld.Current != null ? GameWorld.Current.Bodies : FindObjectsByType<CelestialBody>(FindObjectsSortMode.None);
		foreach (CelestialBody b in bodies)
		{
			float d = Vector3.Distance(b.transform.position, at) - b.radius;
			if (d < best)
			{
				best = d;
				nearest = b;
			}
		}
		if (!nearest)
		{
			return $"at {at}";
		}
		Vector3 local = nearest.transform.InverseTransformPoint(at);
		Vector3 look = nearest.transform.InverseTransformDirection(cam.transform.forward);
		return $"{best:F0} m above {nearest.bodyName}'s radius, at {local:F0} in its frame, looking {look:F2}";
	}

	/// The renderers drawn in the last frame (by any camera, shadows included), from one slice of them, grouped by the
	/// first three names of their place in the hierarchy: how many, their triangles and how many cast shadows
	private static void CrossSection(Renderer[] renderers, int from, int to, Dictionary<string, (int count, long triangles, int shadows)> groups, ref int drawn, ref long all)
	{
		for (int i = from; i < to; i++)
		{
			Renderer r = renderers[i];
			if (!r || !r.isVisible)
			{
				continue;
			}
			Mesh mesh = null;
			if (r is MeshRenderer)
			{
				MeshFilter filter = r.GetComponent<MeshFilter>();
				mesh = filter ? filter.sharedMesh : null;
			}
			else if (r is SkinnedMeshRenderer skinned)
			{
				mesh = skinned.sharedMesh;
			}
			long triangles = 0;
			if (mesh)
			{
				for (int s = 0; s < mesh.subMeshCount; s++)
				{
					triangles += (long)mesh.GetIndexCount(s) / 3;
				}
			}
			string key = Group(r.transform, 3);
			groups.TryGetValue(key, out (int count, long triangles, int shadows) g);
			groups[key] = (g.count + 1, g.triangles + triangles, g.shadows + (r.shadowCastingMode != ShadowCastingMode.Off ? 1 : 0));
			drawn++;
			all += triangles;
		}
	}

	/// The cross-section's groups, the most triangles first, and the lights that are on
	private static void WriteCrossSection(StringBuilder text, Dictionary<string, (int count, long triangles, int shadows)> groups, int drawn, long all)
	{
		List<KeyValuePair<string, (int count, long triangles, int shadows)>> sorted = new List<KeyValuePair<string, (int, long, int)>>(groups);
		sorted.Sort((a, b) => b.Value.triangles.CompareTo(a.Value.triangles));
		text.AppendLine($"Drawn: {drawn:N0} renderers, {all:N0} triangles (each counted once, not per camera or cascade). By what made them:");
		text.AppendLine("  renderers  triangles  casting shadows  group");
		for (int i = 0; i < sorted.Count && i < 30; i++)
		{
			(int count, long triangles, int shadows) = sorted[i].Value;
			text.AppendLine($"  {count,9:N0} {triangles,10:N0} {shadows,16:N0}  {sorted[i].Key}");
		}
		int lights = 0, shadowed = 0;
		foreach (Light light in FindObjectsByType<Light>(FindObjectsSortMode.None))
		{
			if (light.isActiveAndEnabled)
			{
				lights++;
				shadowed += light.shadows != LightShadows.None ? 1 : 0;
			}
		}
		text.AppendLine($"Lights on: {lights} ({shadowed} casting shadows)");
	}

	private static string Group(Transform t, int depth)
	{
		List<string> names = new List<string>();
		for (Transform c = t; c; c = c.parent)
		{
			names.Add(c.name);
		}
		names.Reverse();
		return string.Join(" > ", names.GetRange(0, Mathf.Min(depth, names.Count)));
	}

	/// The view as it is drawn, made small on the GPU, read back without waiting and saved on a worker
	private static void Picture(string path)
	{
		RenderTexture full = RenderTexture.GetTemporary(Screen.width, Screen.height, 0, RenderTextureFormat.ARGB32);
		ScreenCapture.CaptureScreenshotIntoRenderTexture(full);
		int height = Mathf.Max(1, Mathf.RoundToInt(PictureWidth * Screen.height / (float)Mathf.Max(1, Screen.width)));
		RenderTexture small = RenderTexture.GetTemporary(PictureWidth, height, 0, RenderTextureFormat.ARGB32);
		// (the screen's capture is upside down where the GPU's rows start at the top)
		bool flip = SystemInfo.graphicsUVStartsAtTop;
		Graphics.Blit(full, small, new Vector2(1, flip ? -1 : 1), new Vector2(0, flip ? 1 : 0));
		RenderTexture.ReleaseTemporary(full);
		AsyncGPUReadback.Request(small, 0, TextureFormat.RGBA32, request =>
		{
			RenderTexture.ReleaseTemporary(small);
			if (request.hasError)
			{
				return;
			}
			byte[] pixels = request.GetData<byte>().ToArray();
			System.Threading.Tasks.Task.Run(() =>
			{
				byte[] jpg = ImageConversion.EncodeArrayToJPG(pixels, UnityEngine.Experimental.Rendering.GraphicsFormat.R8G8B8A8_SRGB, (uint)PictureWidth, (uint)height, 0, 80);
				File.WriteAllBytes(path, jpg);
			});
		});
	}
}
