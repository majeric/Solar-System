using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// What rebuilds the ground and what lies on it, when and why, one line each, to Temp/refresh.log (a new file each
/// play): time, frame, the camera's distance moved since the last line, who, and what. For finding refreshes that are
/// done more often than they need to be, which a picture of one moment cannot show
public static class RefreshLog
{
	/// Set false to write nothing
	public static bool Enabled = true;

	/// The body the camera's place is measured on (set by whoever builds on it)
	public static Transform Body;

	private const string Path = "Temp/refresh.log";

	private static StreamWriter writer;
	private static Vector3 lastAt;

	/// The last lines written, with when (for PerfCapture's reports of frame rate dips)
	private static readonly Queue<(float at, string line)> last = new Queue<(float, string)>();
	private const int LastKept = 200;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void Reset()
	{
		writer?.Dispose();
		writer = null;
		Body = null;
		lastAt = Vector3.zero;
		last.Clear();
	}

	/// The lines written in the last few seconds, oldest first
	public static List<string> Recent(float seconds)
	{
		List<string> lines = new List<string>();
		foreach ((float at, string line) in last)
		{
			if (at >= Time.unscaledTime - seconds)
			{
				lines.Add(line);
			}
		}
		return lines;
	}

	public static void Write(string who, string what)
	{
		// Editor only: a build run beside the open editor can't open its Temp file, and the exception stopped the planets
		// drawing, since this is called from their tiles' OnPreCull
		if (!Enabled || !Application.isPlaying || !Application.isEditor)
		{
			return;
		}
		if (writer == null)
		{
			writer = new StreamWriter(Path, false) { AutoFlush = true };
			writer.WriteLine("time\tframe\tmoved (m)\twho\twhat");
		}
		Camera cam = Camera.main;
		Vector3 at = Vector3.zero;
		if (cam)
		{
			at = Body ? Body.InverseTransformPoint(cam.transform.position) : cam.transform.position;
		}
		float moved = lastAt == Vector3.zero ? 0 : Vector3.Distance(at, lastAt);
		lastAt = at;
		string line = $"{Time.unscaledTime:F2}\t{Time.frameCount}\t{moved:F0}\t{who}\t{what}";
		writer.WriteLine(line);
		last.Enqueue((Time.unscaledTime, line));
		while (last.Count > LastKept)
		{
			last.Dequeue();
		}
	}
}
