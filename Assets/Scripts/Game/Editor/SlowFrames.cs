using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Profiling;
using UnityEditorInternal;

/// Says what a recording's slow frames were made of. The recording is the Profiler's own, written by a development build
/// over a flight (SpikeFlight -spikeProfile). For the main thread it compares each marker's time in the frames over a limit
/// with its time in the rest, so what a stall is made of stands out from what every frame pays, and lists the slow frames
/// one by one. Queue it from an eval and read the file it writes: loading a recording takes longer than an eval may
public static class SlowFrames
{
	private class Frame
	{
		public int index;
		public float ms;
		public readonly Dictionary<string, float> self = new Dictionary<string, float>();
		public readonly Dictionary<string, float> total = new Dictionary<string, float>();
	}

	/// Reads profile (a .raw or .data file) and writes the report to output, later, from the editor's own update
	public static string Queue(string profile, float slowMs, string output)
	{
		EditorApplication.CallbackFunction job = null;
		job = () =>
		{
			EditorApplication.update -= job;
			string text;
			try
			{
				text = Report(profile, slowMs);
			}
			catch (System.Exception e)
			{
				text = "error " + e;
			}
			System.IO.File.WriteAllText(output, text);
		};
		EditorApplication.update += job;
		EditorApplication.QueuePlayerLoopUpdate();
		return "queued";
	}

	/// Every thread's largest markers in the frames where one marker took the main thread at least so long (a physics step that
	/// jumps, say): what the workers were doing then says what the step was waiting on. Written to output, later, as Queue's is
	public static string QueueThreads(string profile, string marker, float atLeastMs, string output)
	{
		EditorApplication.CallbackFunction job = null;
		job = () =>
		{
			EditorApplication.update -= job;
			string text;
			try
			{
				text = Threads(profile, marker, atLeastMs);
			}
			catch (System.Exception e)
			{
				text = "error " + e;
			}
			System.IO.File.WriteAllText(output, text);
		};
		EditorApplication.update += job;
		EditorApplication.QueuePlayerLoopUpdate();
		return "queued";
	}

	public static string Threads(string profile, string marker, float atLeastMs)
	{
		System.Reflection.PropertyInfo keep = typeof(ProfilerDriver).Assembly.GetType("UnityEditor.Profiling.ProfilerUserSettings")?.GetProperty("frameCount", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
		object kept = keep?.GetValue(null);
		keep?.SetValue(null, 2000);
		try
		{
			if (!ProfilerDriver.LoadProfile(profile, false))
			{
				return "could not load " + profile;
			}
			StringBuilder sb = new StringBuilder();
			List<int> buffer = new List<int>();
			int found = 0;
			for (int f = ProfilerDriver.firstFrameIndex; f <= ProfilerDriver.lastFrameIndex && found < 12; f++)
			{
				Frame main = new Frame { index = f };
				using (HierarchyFrameDataView view = ProfilerDriver.GetHierarchyFrameDataView(f, 0, HierarchyFrameDataView.ViewModes.MergeSamplesWithTheSameName, HierarchyFrameDataView.columnSelfTime, false))
				{
					if (view == null || !view.valid)
					{
						continue;
					}
					main.ms = view.frameTimeMs;
					Walk(view, view.GetRootItemID(), main, buffer);
				}
				if (!main.total.TryGetValue(marker, out float took) || took < atLeastMs)
				{
					continue;
				}
				found++;
				sb.AppendLine($"frame {f}: {main.ms:F1} ms, {marker} {took:F1} ms");
				for (int thread = 0; thread < 64; thread++)
				{
					using HierarchyFrameDataView view = ProfilerDriver.GetHierarchyFrameDataView(f, thread, HierarchyFrameDataView.ViewModes.MergeSamplesWithTheSameName, HierarchyFrameDataView.columnSelfTime, false);
					if (view == null || !view.valid)
					{
						break;
					}
					Frame frame = new Frame { index = f };
					Walk(view, view.GetRootItemID(), frame, buffer);
					List<KeyValuePair<string, float>> top = frame.self.Where(s => s.Value >= 0.3f && s.Key != "Idle").OrderByDescending(s => s.Value).Take(8).ToList();
					if (top.Count > 0)
					{
						sb.AppendLine($"  {view.threadGroupName} {view.threadName}: " + string.Join("; ", top.Select(s => $"{s.Key} {s.Value:F1}")));
					}
				}
			}
			return found == 0 ? $"no frame with {marker} at {atLeastMs} ms or more" : sb.ToString();
		}
		finally
		{
			keep?.SetValue(null, kept);
		}
	}

	public static string Report(string profile, float slowMs)
	{
		// (the Profiler keeps 300 frames unless told: its setting isn't public here, so it is reached by name)
		System.Reflection.PropertyInfo keep = typeof(ProfilerDriver).Assembly.GetType("UnityEditor.Profiling.ProfilerUserSettings")?.GetProperty("frameCount", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
		object kept = keep?.GetValue(null);
		keep?.SetValue(null, 2000);
		try
		{
			if (!ProfilerDriver.LoadProfile(profile, false))
			{
				return "could not load " + profile;
			}
			List<Frame> frames = new List<Frame>();
			List<int> buffer = new List<int>();
			for (int f = ProfilerDriver.firstFrameIndex; f <= ProfilerDriver.lastFrameIndex; f++)
			{
				using HierarchyFrameDataView view = ProfilerDriver.GetHierarchyFrameDataView(f, 0, HierarchyFrameDataView.ViewModes.MergeSamplesWithTheSameName, HierarchyFrameDataView.columnSelfTime, false);
				if (view == null || !view.valid)
				{
					continue;
				}
				Frame frame = new Frame { index = f, ms = view.frameTimeMs };
				Walk(view, view.GetRootItemID(), frame, buffer);
				frames.Add(frame);
			}
			if (frames.Count == 0)
			{
				return "no frames in " + profile;
			}
			List<float> lengths = frames.Select(f => f.ms).OrderBy(ms => ms).ToList();
			int slow = frames.Count(f => f.ms > slowMs);
			StringBuilder sb = new StringBuilder();
			sb.AppendLine($"{profile}: {frames.Count} frames{(keep == null ? " (the Profiler's frame limit couldn't be raised)" : "")}, main thread; median {lengths[lengths.Count / 2]:F1} ms, 95th {lengths[(int)(lengths.Count * 0.95f)]:F1}, worst {lengths[lengths.Count - 1]:F1}; {slow} over {slowMs:F0} ms");
			sb.AppendLine();
			sb.AppendLine("What the slow frames spend more on than the rest (ms a frame: in slow frames, in the rest, the difference)");
			Compare(sb, frames, slowMs, false, "self time", 30);
			Compare(sb, frames, slowMs, true, "time with what it calls", 30);
			sb.AppendLine();
			sb.AppendLine("The slow frames, each with its largest markers by self time");
			foreach (Frame frame in frames.Where(f => f.ms > slowMs).Take(60))
			{
				sb.AppendLine($"frame {frame.index}: {frame.ms:F1} ms: " + string.Join("; ", frame.self.OrderByDescending(s => s.Value).Take(7).Select(s => $"{s.Key} {s.Value:F1}")));
			}
			return sb.ToString();
		}
		finally
		{
			keep?.SetValue(null, kept);
		}
	}

	private static void Compare(StringBuilder sb, List<Frame> frames, float slowMs, bool withCalls, string what, int most)
	{
		Dictionary<string, double> inSlow = new Dictionary<string, double>(), inRest = new Dictionary<string, double>();
		int slowCount = 0, restCount = 0;
		foreach (Frame frame in frames)
		{
			bool isSlow = frame.ms > slowMs;
			if (isSlow)
			{
				slowCount++;
			}
			else
			{
				restCount++;
			}
			Dictionary<string, double> sums = isSlow ? inSlow : inRest;
			foreach (KeyValuePair<string, float> marker in withCalls ? frame.total : frame.self)
			{
				sums.TryGetValue(marker.Key, out double sum);
				sums[marker.Key] = sum + marker.Value;
			}
		}
		slowCount = System.Math.Max(1, slowCount);
		restCount = System.Math.Max(1, restCount);
		List<(string name, double slow, double rest)> rows = new List<(string, double, double)>();
		foreach (string name in inSlow.Keys.Union(inRest.Keys))
		{
			inSlow.TryGetValue(name, out double slow);
			inRest.TryGetValue(name, out double rest);
			rows.Add((name, slow / slowCount, rest / restCount));
		}
		sb.AppendLine($"-- by {what}");
		foreach ((string name, double slow, double rest) in rows.OrderByDescending(r => r.slow - r.rest).Take(most))
		{
			sb.AppendLine($"  {slow,8:F2} {rest,8:F2} {slow - rest,8:F2}  {name}");
		}
	}

	private static void Walk(HierarchyFrameDataView view, int item, Frame frame, List<int> buffer)
	{
		view.GetItemChildren(item, buffer);
		int[] children = buffer.ToArray();
		foreach (int child in children)
		{
			string name = view.GetItemName(child);
			frame.self.TryGetValue(name, out float self);
			frame.self[name] = self + view.GetItemColumnDataAsFloat(child, HierarchyFrameDataView.columnSelfTime);
			frame.total.TryGetValue(name, out float total);
			frame.total[name] = total + view.GetItemColumnDataAsFloat(child, HierarchyFrameDataView.columnTotalTime);
			if (view.HasItemChildren(child))
			{
				Walk(view, child, frame, buffer);
			}
		}
	}
}
