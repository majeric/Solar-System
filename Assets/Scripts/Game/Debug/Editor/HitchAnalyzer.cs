using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Profiling;
using UnityEditorInternal;
using UnityEngine;

/// Records a Profiler capture for a few seconds of play mode, then lists every hitch frame (well above the
/// median frame time) with the samples that took the most time in it, split into game (PlayerLoop) and Editor
/// work. Frames are processed a few at a time on editor updates, so the Editor stays responsive.
public static class HitchAnalyzer
{
	public static string report;
	public static bool running;

	private static double stopTime;
	private static int firstFrame, lastFrame, nextFrame;
	private static readonly List<(int frame, float ms)> frameTimes = new();
	private static StringBuilder sb;
	private static int hitchesListed;

	[MenuItem("Tools/Analyze Hitches (10s)")]
	private static void StartFromMenu()
	{
		Start(10);
	}

	public static void Start(float seconds, bool profileEditor = false)
	{
		if (!EditorApplication.isPlaying)
		{
			Debug.LogWarning("HitchAnalyzer: enter play mode first");
			return;
		}

		report = null;
		running = true;
		ProfilerDriver.ClearAllFrames();
		// Editor profiling splits EditorLoop into the windows and systems that run inside it
		ProfilerDriver.profileEditor = profileEditor;
		ProfilerDriver.enabled = true;
		stopTime = EditorApplication.timeSinceStartup + seconds;
		EditorApplication.update -= Capture;
		EditorApplication.update += Capture;
	}

	private static void Capture()
	{
		if (EditorApplication.timeSinceStartup < stopTime)
		{
			return;
		}

		ProfilerDriver.enabled = false;
		ProfilerDriver.profileEditor = false;
		EditorApplication.update -= Capture;

		firstFrame = ProfilerDriver.firstFrameIndex;
		lastFrame = ProfilerDriver.lastFrameIndex;
		nextFrame = firstFrame;
		frameTimes.Clear();
		EditorApplication.update += CollectFrameTimes;
	}

	// GC allocations by sample path, summed over every 5th frame
	private static readonly Dictionary<string, double> gcByPath = new();
	private static int gcFramesSampled;

	private static void CollectFrameTimes()
	{
		if (nextFrame == firstFrame)
		{
			gcByPath.Clear();
			gcFramesSampled = 0;
		}

		for (int i = 0; i < 100 && nextFrame <= lastFrame; i++, nextFrame++)
		{
			using HierarchyFrameDataView view = ProfilerDriver.GetHierarchyFrameDataView(nextFrame, 0, HierarchyFrameDataView.ViewModes.MergeSamplesWithTheSameName, HierarchyFrameDataView.columnGcMemory, false);
			if (!view.valid)
			{
				continue;
			}

			frameTimes.Add((nextFrame, view.frameTimeMs));
			if (nextFrame % 5 == 0)
			{
				gcFramesSampled++;
				AddSelfGc(view);
			}
		}

		if (nextFrame > lastFrame)
		{
			EditorApplication.update -= CollectFrameTimes;
			BeginHitchReport();
		}
	}

	private static void AddSelfGc(HierarchyFrameDataView view)
	{
		List<int> stack = new List<int> { view.GetRootItemID() };
		List<int> children = new List<int>();
		while (stack.Count > 0)
		{
			int id = stack[^1];
			stack.RemoveAt(stack.Count - 1);
			view.GetItemChildren(id, children);
			double total = view.GetItemColumnDataAsDouble(id, HierarchyFrameDataView.columnGcMemory);
			double childTotal = 0.0;
			foreach (int c in children)
			{
				childTotal += view.GetItemColumnDataAsDouble(c, HierarchyFrameDataView.columnGcMemory);
			}

			double self = total - childTotal;
			if (self > 0)
			{
				string path = view.GetItemPath(id);
				gcByPath.TryGetValue(path, out double sum);
				gcByPath[path] = sum + self;
			}

			stack.AddRange(children);
		}
	}

	private static List<(int frame, float ms)> hitches;
	private static int hitchIndex;

	private static void BeginHitchReport()
	{
		float[] sorted = frameTimes.Select(f => f.ms).OrderBy(x => x).ToArray();
		float median = sorted[sorted.Length / 2];
		float threshold = Mathf.Max(median * 2, median + 8);
		hitches = frameTimes.Where(f => f.ms > threshold).ToList();

		sb = new StringBuilder();
		sb.AppendLine($"HitchAnalyzer: {frameTimes.Count} frames, median {median:F1} ms, p99 {sorted[(int)(sorted.Length * 0.99f)]:F1} ms, max {sorted.Last():F1} ms");
		sb.AppendLine($"{hitches.Count} hitch frames (> {threshold:F1} ms); interval between hitches (frames): {string.Join(",", hitches.Zip(hitches.Skip(1), (a, b) => b.frame - a.frame).Take(20))}");

		// Top samples summed over all hitch frames tell the recurring cause; per-frame detail for the worst few
		hitchIndex = 0;
		hitchesListed = 0;
		aggregate.Clear();
		EditorApplication.update += ProcessHitches;
	}

	private static readonly Dictionary<string, double> aggregate = new();

	private static void ProcessHitches()
	{
		for (int i = 0; i < 10 && hitchIndex < hitches.Count; i++, hitchIndex++)
		{
			(int frame, float ms) = hitches[hitchIndex];
			using HierarchyFrameDataView view = ProfilerDriver.GetHierarchyFrameDataView(frame, 0, HierarchyFrameDataView.ViewModes.MergeSamplesWithTheSameName, HierarchyFrameDataView.columnSelfTime, false);
			if (!view.valid)
			{
				continue;
			}

			List<(string path, double self)> samples = new List<(string path, double self)>();
			List<int> stack = new List<int> { view.GetRootItemID() };
			List<int> children = new List<int>();
			while (stack.Count > 0)
			{
				int id = stack[^1];
				stack.RemoveAt(stack.Count - 1);
				double self = view.GetItemColumnDataAsDouble(id, HierarchyFrameDataView.columnSelfTime);
				if (self > 0.05 && !view.GetItemName(id).StartsWith("Profiler."))
				{
					samples.Add((view.GetItemPath(id), self));
				}

				view.GetItemChildren(id, children);
				stack.AddRange(children);
			}

			foreach ((string path, double self) s in samples)
			{
				aggregate.TryGetValue(s.path, out double total);
				aggregate[s.path] = total + s.self;
			}

			if (hitchesListed < 8)
			{
				hitchesListed++;
				sb.AppendLine($"  frame {frame}: {ms:F1} ms");
				foreach ((string path, double self) s in samples.OrderByDescending(x => x.self).Take(6))
				{
					sb.AppendLine($"    {s.self,6:F2}  {Shorten(s.path)}");
				}
			}
		}

		if (hitchIndex >= hitches.Count)
		{
			EditorApplication.update -= ProcessHitches;
			if (gcFramesSampled > 0)
			{
				sb.AppendLine($"GC allocations per frame (avg over {gcFramesSampled} sampled frames):");
				foreach (KeyValuePair<string, double> pair in gcByPath.OrderByDescending(p => p.Value).Take(12))
				{
					sb.AppendLine($"  {pair.Value / gcFramesSampled / 1024,8:F1} KB  {Shorten(pair.Key)}");
				}
			}

			sb.AppendLine("Most time across all hitch frames:");
			foreach (KeyValuePair<string, double> pair in aggregate.OrderByDescending(p => p.Value).Take(12))
			{
				sb.AppendLine($"  {pair.Value,8:F1} ms  {Shorten(pair.Key)}");
			}

			report = sb.ToString();
			running = false;
			Debug.Log(report);
		}
	}

	// Keep the first element (PlayerLoop / EditorLoop) and the last few, which carry the useful detail
	private static string Shorten(string path)
	{
		string[] parts = path.Split('/');
		return parts.Length <= 4 ? path : $"{parts[0]}/…/{string.Join("/", parts.Skip(parts.Length - 3))}";
	}
}
