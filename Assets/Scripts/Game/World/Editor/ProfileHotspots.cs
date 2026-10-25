using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor.Profiling;
using UnityEditorInternal;

namespace World
{
	/// What the slow frames spent their time on, from the editor's profiler (play mode, from evals): Start records,
	/// Report walks every frame over a threshold and lists the samples that took the time, nested, into
	/// Temp/perf/NAME-hotspots.txt. PerfSurvey's markers say a frame was slow; this says which script's Update made it so.
	public static class ProfileHotspots
	{
		public static string Start()
		{
			ProfilerDriver.ClearAllFrames();
			ProfilerDriver.profileEditor = false;
			ProfilerDriver.enabled = true;
			return "recording";
		}

		public static string Stop()
		{
			ProfilerDriver.enabled = false;
			return $"stopped: frames {ProfilerDriver.firstFrameIndex}..{ProfilerDriver.lastFrameIndex}";
		}

		/// The frames over frameMs (the slowest maxFrames of them), each with its samples of sampleMs or more
		public static string Report(string name, float frameMs = 50, float sampleMs = 4, int maxFrames = 15)
		{
			List<(int frame, float ms)> slow = new List<(int frame, float ms)>();
			for (int f = ProfilerDriver.firstFrameIndex; f >= 0 && f <= ProfilerDriver.lastFrameIndex; f++)
			{
				using (HierarchyFrameDataView view = ProfilerDriver.GetHierarchyFrameDataView(f, 0, HierarchyFrameDataView.ViewModes.MergeSamplesWithTheSameName,
					       HierarchyFrameDataView.columnTotalTime, false))
				{
					if (view.valid && view.frameTimeMs >= frameMs)
					{
						slow.Add((f, view.frameTimeMs));
					}
				}
			}

			slow.Sort((a, b) => b.ms.CompareTo(a.ms));
			if (slow.Count > maxFrames)
			{
				slow.RemoveRange(maxFrames, slow.Count - maxFrames);
			}
			slow.Sort((a, b) => a.frame.CompareTo(b.frame));
			StringBuilder text = new StringBuilder();
			foreach ((int frame, float ms) in slow)
			{
				using (HierarchyFrameDataView view = ProfilerDriver.GetHierarchyFrameDataView(frame, 0, HierarchyFrameDataView.ViewModes.MergeSamplesWithTheSameName,
					       HierarchyFrameDataView.columnTotalTime, false))
				{
					text.AppendLine($"frame {frame}: {ms:F0} ms");
					Walk(view, view.GetRootItemID(), 1, sampleMs, text);
				}
			}

			Directory.CreateDirectory("Temp/perf");
			string path = $"Temp/perf/{name}-hotspots.txt";
			File.WriteAllText(path, text.ToString());
			return $"{slow.Count} slow frames written to {path}";
		}

		private static void Walk(HierarchyFrameDataView view, int item, int depth, float sampleMs, StringBuilder text)
		{
			List<int> children = new List<int>();
			view.GetItemChildren(item, children);
			foreach (int child in children)
			{
				float total = view.GetItemColumnDataAsFloat(child, HierarchyFrameDataView.columnTotalTime);
				if (total < sampleMs)
				{
					continue;
				}
				float self = view.GetItemColumnDataAsFloat(child, HierarchyFrameDataView.columnSelfTime);
				text.Append(' ', depth * 2).AppendLine($"{view.GetItemName(child)} {total:F1} ms (self {self:F1})");
				if (depth < 14)
				{
					Walk(view, child, depth + 1, sampleMs, text);
				}
			}
		}
	}
}
