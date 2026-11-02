using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using UnityEngine;
using Debug = UnityEngine.Debug;

/// What a bake is doing right now, for BakeWindow to show. A bake calls Begin with its steps, Started and Finished
/// round each, Report from inside its long loops, and End. Bakes hold the main thread, so the window can't redraw by
/// itself: Report redraws it, at most ten times a second. Each step's time is kept in Library, per body, so the next
/// bake can say how far along it is by time and not only by counting steps, which differ a thousandfold.
public static class BakeProgress
{
	public enum State
	{
		Waiting,
		Running,
		Done,
		Failed
	}

	public class Step
	{
		public string name;
		public State state;
		public float seconds;
		/// From the last bake, or below zero when this step has never been timed
		public float expected;
	}

	[Serializable]
	private class StepTimes
	{
		public List<string> names = new();
		public List<float> seconds = new();
	}

	private const string TimesPath = "Library/BakeStepTimes.json";
	private const int ReportGapMilliseconds = 100;
	private const float UntimedSeconds = 5f;

	private static readonly Stopwatch Whole = new Stopwatch();
	private static readonly Stopwatch Current = new Stopwatch();
	private static readonly Stopwatch SinceShown = new Stopwatch();
	private static StepTimes times;

	public static string Title { get; private set; }
	public static List<Step> Steps { get; } = new();
	public static bool Running { get; private set; }
	public static bool Failed { get; private set; }
	public static string Result { get; private set; }
	public static string Detail { get; private set; }
	/// How far through the current step, 0 to 1, or below zero when the step doesn't report
	public static float StepFraction { get; private set; } = -1f;
	public static double Seconds => Whole.Elapsed.TotalSeconds;

	public static void Begin(string title, IEnumerable<string> steps)
	{
		Title = title;
		Running = true;
		Failed = false;
		Result = null;
		Detail = null;
		StepFraction = -1f;
		Steps.Clear();
		BakeWindow.BakeBegun();
		times = LoadTimes();
		foreach (string name in steps)
		{
			Steps.Add(new Step { name = name, expected = Expected(name) });
		}
		Whole.Restart();
		SinceShown.Restart();
		BakeWindow.PaintNow();
	}

	public static void Started(string name)
	{
		Step step = Steps.Find(s => s.name == name);
		if (step == null)
		{
			return;
		}
		step.state = State.Running;
		Detail = null;
		StepFraction = -1f;
		Current.Restart();
		Show();
	}

	public static void Finished(string name)
	{
		Step step = Steps.Find(s => s.name == name);
		if (step == null)
		{
			return;
		}
		step.state = State.Done;
		step.seconds = (float)Current.Elapsed.TotalSeconds;
		Show();
	}

	/// Cheap enough for any loop: it returns at once between redraws
	public static void Report(int done, int total, string what)
	{
		if (!Running || SinceShown.ElapsedMilliseconds < ReportGapMilliseconds)
		{
			return;
		}
		StepFraction = total > 0 ? Mathf.Clamp01((float)done / total) : -1f;
		Detail = $"{what}: {done:N0} of {total:N0}";
		Show();
	}

	public static void End(string result)
	{
		Stop(result, false);
	}

	public static void Fail(string message)
	{
		Stop(message, true);
	}

	/// The whole bake's progress, 0 to 1, weighed by each step's time last bake
	public static float Fraction()
	{
		float all = 0f;
		float done = 0f;
		foreach (Step step in Steps)
		{
			float weight = step.expected < 0f ? UntimedSeconds : Mathf.Max(step.expected, 0.1f);
			all += weight;
			if (step.state == State.Done)
			{
				done += weight;
			}
			else if (step.state == State.Running)
			{
				done += weight * RunningFraction(weight);
			}
		}
		return all > 0f ? done / all : 0f;
	}

	/// Seconds left by last bake's times, or below zero when a step left to run has never been timed
	public static float SecondsLeft()
	{
		float left = 0f;
		foreach (Step step in Steps)
		{
			if (step.state == State.Done || step.state == State.Failed)
			{
				continue;
			}
			if (step.expected < 0f)
			{
				return -1f;
			}
			left += step.state == State.Running ? Mathf.Max(0f, step.expected * (1f - RunningFraction(step.expected))) : step.expected;
		}
		return left;
	}

	/// By time, not StepFraction: that starts again at each of a step's loops, and the whole bake's bar mustn't go back
	private static float RunningFraction(float expected)
	{
		return Mathf.Min(0.95f, (float)Current.Elapsed.TotalSeconds / expected);
	}

	private static void Show()
	{
		SinceShown.Restart();
		BakeWindow.PaintNow();
	}

	private static void Stop(string result, bool failed)
	{
		Running = false;
		Failed = failed;
		Result = result;
		Detail = null;
		StepFraction = -1f;
		Whole.Stop();
		Current.Stop();
		foreach (Step step in Steps)
		{
			if (step.state == State.Running)
			{
				step.state = State.Failed;
				step.seconds = (float)Current.Elapsed.TotalSeconds;
			}
			if (step.state == State.Done)
			{
				KeepTime(step);
			}
		}
		SaveTimes();
		BakeWindow.PaintNow();
	}

	private static float Expected(string name)
	{
		int index = times.names.IndexOf(Key(name));
		return index < 0 ? -1f : times.seconds[index];
	}

	private static void KeepTime(Step step)
	{
		string key = Key(step.name);
		int index = times.names.IndexOf(key);
		if (index < 0)
		{
			times.names.Add(key);
			times.seconds.Add(step.seconds);
		}
		else
		{
			times.seconds[index] = step.seconds;
		}
	}

	private static string Key(string name)
	{
		return Title + "/" + name;
	}

	private static StepTimes LoadTimes()
	{
		try
		{
			if (File.Exists(TimesPath))
			{
				return JsonUtility.FromJson<StepTimes>(File.ReadAllText(TimesPath)) ?? new StepTimes();
			}
		}
		catch (Exception e)
		{
			Debug.LogWarning("Bake Progress: starting the step times afresh: " + e.Message);
		}
		return new StepTimes();
	}

	private static void SaveTimes()
	{
		try
		{
			File.WriteAllText(TimesPath, JsonUtility.ToJson(times, true));
		}
		catch (IOException e)
		{
			Debug.LogWarning("Bake Progress: couldn't keep the step times: " + e.Message);
		}
	}
}
