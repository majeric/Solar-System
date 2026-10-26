#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Unity.Profiling;
using UnityEditor;
using UnityEditor.Profiling;
using UnityEditorInternal;
using UnityEngine;

/// Records the Profiler for a number of frames in play mode, saves the .data file and writes a text breakdown by
/// thread and marker. Start with FrameProfile.Begin(label, frames); read Temp/frameprofile-label.txt when it is done.
public static class FrameProfile
{
	private static string label;
	private static int frames;
	private static int startFrame;
	private static bool running;
	private static ProfilerRecorder[] counters;
	private static readonly string[] counterNames = { "Draw Calls Count", "Batches Count", "SetPass Calls Count", "Triangles Count", "Vertices Count", "Shadow Casters Count", "GC Allocated In Frame" };
	private static readonly double[] counterSums = new double[7];
	private static int counterSamples;
	private static readonly List<float> gpuMs = new();
	private static readonly List<float> cpuMainMs = new();
	private static readonly List<float> cpuRenderMs = new();
	private static readonly List<float> deltaMs = new();
	private static readonly FrameTiming[] timings = new FrameTiming[1];

	public static bool profile = true;
	private static readonly Dictionary<string, double> paths = new();

	public static void Begin(string name, int frameCount)
	{
		paths.Clear();
		label = name;
		frames = frameCount;
		running = true;
		counterSamples = 0;
		System.Array.Clear(counterSums, 0, counterSums.Length);
		gpuMs.Clear();
		cpuMainMs.Clear();
		cpuRenderMs.Clear();
		deltaMs.Clear();
		counters = counterNames.Select(n => ProfilerRecorder.StartNew(n.StartsWith("GC") ? ProfilerCategory.Memory : ProfilerCategory.Render, n)).ToArray();
		if (profile)
		{
			ProfilerDriver.ClearAllFrames();
		}
		ProfilerDriver.profileEditor = true;
		UnityEngine.Profiling.Profiler.enabled = profile;
		ProfilerDriver.enabled = profile;
		startFrame = Time.frameCount;
		EditorApplication.update += Tick;
		EditorApplication.QueuePlayerLoopUpdate();
		System.IO.File.WriteAllText("Temp/frameprofile-" + label + ".txt", "running");
	}

	private static void Tick()
	{
		if (!running)
		{
			return;
		}
		if (Time.frameCount != lastSeen)
		{
			lastSeen = Time.frameCount;
			for (int i = 0; i < counters.Length; i++)
			{
				if (counters[i].Valid)
				{
					counterSums[i] += counters[i].LastValue;
				}
			}
			counterSamples++;
			FrameTimingManager.CaptureFrameTimings();
			if (FrameTimingManager.GetLatestTimings(1, timings) > 0)
			{
				gpuMs.Add((float)timings[0].gpuFrameTime);
				cpuMainMs.Add((float)timings[0].cpuMainThreadFrameTime);
				cpuRenderMs.Add((float)timings[0].cpuRenderThreadFrameTime);
			}
			deltaMs.Add(Time.unscaledDeltaTime * 1000f);
		}
		if (Time.frameCount - startFrame >= frames)
		{
			running = false;
			EditorApplication.update -= Tick;
			ProfilerDriver.enabled = false;
			UnityEngine.Profiling.Profiler.enabled = false;
			foreach (ProfilerRecorder r in counters)
			{
				r.Dispose();
			}
			string text;
			try
			{
				if (profile)
				{
					ProfilerDriver.SaveProfile("Temp/frameprofile-" + label + ".data");
				}
				text = profile ? Report() : Summary();
			}
			catch (System.Exception e)
			{
				text = "error " + e;
			}
			System.IO.File.WriteAllText("Temp/frameprofile-" + label + ".txt", text);
		}
		else
		{
			EditorApplication.QueuePlayerLoopUpdate();
		}
	}

	private static int lastSeen = -1;

	private class Agg
	{
		public double total;
		public double self;
		public int calls;
	}

	private static string Summary()
	{
		StringBuilder sb = new();
		sb.AppendLine($"label {label} (profiler off)");
		sb.AppendLine($"delta ms avg {deltaMs.Average():F2} min {deltaMs.Min():F2} max {deltaMs.Max():F2} (fps {1000f / deltaMs.Average():F1})");
		sb.AppendLine($"FrameTimingManager avg: cpuMain {cpuMainMs.Average():F2} cpuRender {cpuRenderMs.Average():F2} gpu {gpuMs.Average():F2} ms");
		for (int i = 0; i < counterNames.Length; i++)
		{
			sb.AppendLine($"{counterNames[i]} avg {counterSums[i] / System.Math.Max(1, counterSamples):F0}");
		}
		return sb.ToString();
	}

	private static string Report()
	{
		StringBuilder sb = new();
		int first = ProfilerDriver.firstFrameIndex;
		int last = ProfilerDriver.lastFrameIndex;
		int n = last - first + 1;
		sb.AppendLine($"label {label}  profiler frames {n}");
		sb.AppendLine($"delta ms avg {deltaMs.Average():F2} min {deltaMs.Min():F2} max {deltaMs.Max():F2} (fps {1000f / deltaMs.Average():F1})");
		if (gpuMs.Count > 0)
		{
			sb.AppendLine($"FrameTimingManager avg: cpuMain {cpuMainMs.Average():F2} cpuRender {cpuRenderMs.Average():F2} gpu {gpuMs.Average():F2} ms ({gpuMs.Count} samples)");
		}
		for (int i = 0; i < counterNames.Length; i++)
		{
			sb.AppendLine($"{counterNames[i]} avg {counterSums[i] / System.Math.Max(1, counterSamples):F0}");
		}
		Dictionary<string, Dictionary<string, Agg>> perThread = new();
		Dictionary<string, double> threadFrameMs = new();
		Dictionary<string, int> threadFrames = new();
		for (int f = first + 1; f < last; f++)
		{
			for (int ti = 0; ti < 40; ti++)
			{
				using RawFrameDataView v = ProfilerDriver.GetRawFrameDataView(f, ti);
				if (v == null || !v.valid)
				{
					break;
				}
				string tn = v.threadName;
				if (!(tn.StartsWith("Main Thread") || tn.StartsWith("Render Thread") || tn.StartsWith("Job.Worker 0") || tn.StartsWith("Gfx")))
				{
					continue;
				}
				if (!perThread.TryGetValue(tn, out Dictionary<string, Agg> map))
				{
					map = new Dictionary<string, Agg>();
					perThread[tn] = map;
					threadFrameMs[tn] = 0;
					threadFrames[tn] = 0;
				}
				threadFrameMs[tn] += v.frameTimeMs;
				threadFrames[tn]++;
				int count = v.sampleCount;
				double[] childSum = new double[count];
				List<int> stack = new();
				List<int> ends = new();
				for (int s = 0; s < count; s++)
				{
					while (ends.Count > 0 && ends[ends.Count - 1] < s)
					{
						ends.RemoveAt(ends.Count - 1);
						stack.RemoveAt(stack.Count - 1);
					}
					if (stack.Count > 0)
					{
						childSum[stack[stack.Count - 1]] += v.GetSampleTimeMs(s);
					}
					stack.Add(s);
					ends.Add(s + v.GetSampleChildrenCount(s));
					if (tn.StartsWith("Main Thread") && stack.Count <= 9)
					{
						string key = string.Join(" > ", stack.Select(x => v.GetSampleName(x)));
						paths.TryGetValue(key, out double pv);
						paths[key] = pv + v.GetSampleTimeMs(s);
					}
				}
				for (int s = 0; s < count; s++)
				{
					string name = v.GetSampleName(s) ?? "(null)";
					double t = v.GetSampleTimeMs(s);
					if (!map.TryGetValue(name, out Agg a))
					{
						a = new Agg();
						map[name] = a;
					}
					a.total += t;
					a.self += t - childSum[s];
					a.calls++;
				}
			}
		}
		foreach (KeyValuePair<string, Dictionary<string, Agg>> kv in perThread.OrderBy(k => k.Key))
		{
			int tf = threadFrames[kv.Key];
			sb.AppendLine();
			sb.AppendLine($"== {kv.Key}: frame time avg {threadFrameMs[kv.Key] / tf:F2} ms over {tf} frames; per-frame ms: total (inclusive) / self / calls");
			sb.AppendLine("-- top by self time");
			foreach (KeyValuePair<string, Agg> m in kv.Value.OrderByDescending(x => x.Value.self).Take(28))
			{
				sb.AppendLine($"{m.Value.self / tf,8:F3} self {m.Value.total / tf,8:F3} total {m.Value.calls / (float)tf,7:F1} calls  {m.Key}");
			}
			sb.AppendLine("-- top by inclusive time");
			foreach (KeyValuePair<string, Agg> m in kv.Value.OrderByDescending(x => x.Value.total).Take(40))
			{
				sb.AppendLine($"{m.Value.total / tf,8:F3} total {m.Value.self / tf,8:F3} self {m.Value.calls / (float)tf,7:F1} calls  {m.Key}");
			}
		}
		sb.AppendLine();
		sb.AppendLine("== Main thread call paths (ms per frame, inclusive, over 0.25)");
		int pf = System.Math.Max(1, n - 2);
		foreach (KeyValuePair<string, double> kv in paths.OrderBy(k => k.Key))
		{
			if (kv.Value / pf > 0.25)
			{
				sb.AppendLine($"{kv.Value / pf,7:F2}  {kv.Key}");
			}
		}
		return sb.ToString();
	}
}
#endif
