using System.Collections.Generic;
using System.Linq;
using System.Text;
using Unity.Profiling;
using UnityEngine;

/// Measures frame pacing and visual jitter for a fixed duration, then publishes a text report in <see cref="lastReport"/>.
/// Jitter is the per-frame second difference of the nearest body's position relative to the camera,
/// converted to screen pixels: smooth motion gives ~0, stutter and precision noise show up as spikes.
public class PerfProbe : MonoBehaviour
{
	public float duration = 10;
	public static string lastReport;

	private static readonly string[] markerNames =
	{
		"FixedUpdate.PhysicsFixedUpdate", "FixedBehaviourUpdate", "BehaviourUpdate", "LateBehaviourUpdate",
		"Physics.Simulate", "Physics.SyncColliderTransform", "Physics.SyncRigidbodyTransform", "Camera.Render",
		"PostLateUpdate.FinishFrameRendering", "Gfx.WaitForPresentOnGfxThread", "WaitForTargetFPS"
	};

	private readonly List<float> frameMs = new();
	private readonly List<int> fixedStepsPerFrame = new();
	private readonly List<float> jitterPx = new();
	private readonly Dictionary<string, List<double>> markerMs = new();
	private readonly List<ProfilerRecorder> recorders = new();
	private ProfilerRecorder mainThread;
	private ProfilerRecorder gcAlloc;
	private readonly List<double> mainThreadMs = new();
	private readonly List<long> gcBytes = new();
	private readonly List<double> gpuMs = new();
	private readonly FrameTiming[] frameTimings = new FrameTiming[1];

	private readonly List<string> spikes = new();
	private bool shiftedThisFrame, shiftedLastFrame;
	private int gcCountStart, gcCountLast;
	private long heapStart;
	private readonly List<string> gcFrames = new();
	private int fixedSteps;
	private int originShifts;
	private float elapsed;
	private Camera cam;
	private Vector3 prevRel, prevPrevRel;
	private Vector3 prevCamPos;
	private int relSamples;
	private CelestialBody tracked;

	private void OnEnable()
	{
		lastReport = null;
		gcCountStart = gcCountLast = System.GC.CollectionCount(0);
		heapStart = System.GC.GetTotalMemory(false);
		mainThread = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread", 15);
		gcAlloc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame", 15);
		foreach (string name in markerNames)
		{
			recorders.Add(ProfilerRecorder.StartNew(new ProfilerCategory("Any"), name, 15));
			markerMs[name] = new List<double>();
		}
	}

	private void OnDisable()
	{
		mainThread.Dispose();
		gcAlloc.Dispose();
		foreach (ProfilerRecorder r in recorders)
		{
			r.Dispose();
		}
	}

	private void FixedUpdate()
	{
		fixedSteps++;
	}

	private void LateUpdate()
	{
		if (cam == null)
		{
			cam = Camera.main;
			prevCamPos = cam.transform.position;
		}

		elapsed += Time.unscaledDeltaTime;
		int gcCount = System.GC.CollectionCount(0);
		if (gcCount != gcCountLast)
		{
			gcFrames.Add($"{Time.unscaledDeltaTime * 1000:F0}ms");
			gcCountLast = gcCount;
		}

		frameMs.Add(Time.unscaledDeltaTime * 1000);
		fixedStepsPerFrame.Add(fixedSteps);
		fixedSteps = 0;

		if (mainThread.Valid && mainThread.LastValue > 0)
		{
			mainThreadMs.Add(mainThread.LastValue * 1e-6);
		}

		FrameTimingManager.CaptureFrameTimings();
		if (FrameTimingManager.GetLatestTimings(1, frameTimings) > 0 && frameTimings[0].gpuFrameTime > 0)
		{
			gpuMs.Add(frameTimings[0].gpuFrameTime);
		}

		if (gcAlloc.Valid)
		{
			gcBytes.Add(gcAlloc.LastValue);
		}

		for (int i = 0; i < recorders.Count; i++)
		{
			if (recorders[i].Valid && recorders[i].LastValue > 0)
			{
				markerMs[markerNames[i]].Add(recorders[i].LastValue * 1e-6);
			}
		}

		Vector3 camPos = cam.transform.position;
		shiftedLastFrame = shiftedThisFrame;
		shiftedThisFrame = (camPos - prevCamPos).magnitude > 500;
		if (shiftedThisFrame)
		{
			originShifts++;
		}

		prevCamPos = camPos;
		SampleJitter(camPos);

		if (elapsed >= duration)
		{
			lastReport = BuildReport();
			Debug.Log(lastReport);
			Destroy(this);
		}
	}

	// Runs after EndlessManager (both in LateUpdate), so a shift frame is visible as a jump in the camera position,
	// but rel = body - camera is unaffected by the shift itself.
	private void SampleJitter(Vector3 camPos)
	{
		CelestialBody nearest = GameWorld.Current.Bodies.OrderBy(b => (b.transform.position - camPos).sqrMagnitude - b.radius * b.radius).First();
		if (nearest != tracked)
		{
			tracked = nearest;
			relSamples = 0;
		}

		Vector3 rel = cam.transform.InverseTransformDirection(tracked.transform.position - camPos);
		if (relSamples >= 2)
		{
			Vector3 secondDiff = rel - 2 * prevRel + prevPrevRel;
			float distance = Mathf.Max(1, rel.magnitude - tracked.radius);
			float pixelsPerRadian = Screen.height / (2 * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad));
			float px = secondDiff.magnitude / distance * pixelsPerRadian;
			jitterPx.Add(px);
			if (px > 1 && spikes.Count < 30)
			{
				spikes.Add($"    {px:F1}px  frame {Time.frameCount}  steps {fixedStepsPerFrame[^1]}  prevSteps {(fixedStepsPerFrame.Count > 1 ? fixedStepsPerFrame[^2] : -1)}  shift {(shiftedThisFrame ? "now" : shiftedLastFrame ? "prev" : "-")}  dt {Time.unscaledDeltaTime * 1000:F1}ms  camPos {camPos.magnitude:F0}");
			}
		}

		prevPrevRel = prevRel;
		prevRel = rel;
		relSamples++;
	}

	private string BuildReport()
	{
		StringBuilder sb = new StringBuilder();
		float[] f = frameMs.OrderBy(x => x).ToArray();
		float median = Percentile(f, 0.5f);
		sb.AppendLine($"PerfProbe {elapsed:F1}s, {f.Length} frames, avg {f.Average():F2} ms ({1000 / f.Average():F0} fps)");
		sb.AppendLine($"  frame ms  p50 {median:F2}  p95 {Percentile(f, 0.95f):F2}  p99 {Percentile(f, 0.99f):F2}  max {f.Last():F2}  hitches(>2×p50) {f.Count(x => x > 2 * median)}");
		if (mainThreadMs.Count > 0)
		{
			double[] m = mainThreadMs.OrderBy(x => x).ToArray();
			sb.AppendLine($"  main thread ms p50 {Percentile(m, 0.5f):F2}  p99 {Percentile(m, 0.99f):F2}  max {m.Last():F2}");
		}

		if (gpuMs.Count > 0)
		{
			double[] g = gpuMs.OrderBy(x => x).ToArray();
			sb.AppendLine($"  GPU ms p50 {Percentile(g, 0.5f):F2}  avg {g.Average():F2}  p95 {Percentile(g, 0.95f):F2}  ({Screen.width}x{Screen.height})");
		}

		if (gcBytes.Count > 0)
		{
			sb.AppendLine($"  GC alloc/frame avg {gcBytes.Average() / 1024:F1} KB  max {gcBytes.Max() / 1024:F1} KB");
		}

		long heapNow = System.GC.GetTotalMemory(false);
		sb.AppendLine($"  GC collections {gcCountLast - gcCountStart} (frame times: {string.Join(", ", gcFrames)}), heap {heapStart / 1048576} → {heapNow / 1048576} MB ({(heapNow - heapStart) / 1048576.0 / elapsed:F1} MB/s)");
		IEnumerable<string> steps = fixedStepsPerFrame.GroupBy(x => Mathf.Min(x, 4)).OrderBy(g => g.Key).Select(g => $"{(g.Key == 4 ? "4+" : g.Key.ToString())}:{g.Count()}");
		sb.AppendLine($"  physics steps/frame {string.Join(" ", steps)}");
		sb.AppendLine($"  origin shifts {originShifts}");
		if (jitterPx.Count > 0)
		{
			float[] j = jitterPx.OrderBy(x => x).ToArray();
			sb.AppendLine($"  jitter px (vs {tracked?.name}) p50 {Percentile(j, 0.5f):F3}  p95 {Percentile(j, 0.95f):F3}  p99 {Percentile(j, 0.99f):F3}  max {j.Last():F2}  frames>1px {j.Count(x => x > 1)}");
		}

		if (spikes.Count > 0)
		{
			sb.AppendLine("  jitter spikes:");
			spikes.ForEach(x => sb.AppendLine(x));
		}

		foreach (KeyValuePair<string, List<double>> pair in markerMs.Where(p => p.Value.Count > 0))
		{
			double[] v = pair.Value.OrderBy(x => x).ToArray();
			sb.AppendLine($"  {pair.Key}: avg {v.Average():F3} p99 {Percentile(v, 0.99f):F3} max {v.Last():F3} ms");
		}

		return sb.ToString();
	}

	private static float Percentile(float[] sorted, float p)
	{
		return sorted[Mathf.Clamp((int)(p * (sorted.Length - 1)), 0, sorted.Length - 1)];
	}

	private static double Percentile(double[] sorted, float p)
	{
		return sorted[Mathf.Clamp((int)(p * (sorted.Length - 1)), 0, sorted.Length - 1)];
	}
}
