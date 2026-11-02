using System;
using System.Reflection;
using System.Runtime.InteropServices;
using UnityEditor;
using UnityEngine;

/// Shows the bake that's running, from anyone: Majeric's buttons or an agent's job. A bar for the whole bake with the
/// time left, a bar for the current step, and every step with its time. A bake holds the main thread, so nothing
/// redraws by itself: PaintNow forces it, through the one internal call Unity offers for that. Windows would also
/// swap a stalled editor for a frozen "Not Responding" copy after five seconds, hiding the bars, so ghosting is
/// switched off for the editor's process before the first redraw.
public class BakeWindow : EditorWindow
{
	private const float BarHeight = 20f;
	private const float SecondsWidth = 90f;

	private static readonly MethodInfo RepaintImmediately = typeof(EditorWindow).GetMethod("RepaintImmediately", BindingFlags.Instance | BindingFlags.NonPublic);
	private static BakeWindow open;
	private static bool ghostingOff;
	private static bool paintFailed;

	private Vector2 scroll;

#if UNITY_EDITOR_WIN
	[DllImport("user32.dll")]
	private static extern void DisableProcessWindowsGhosting();
#endif

	[MenuItem("Heliopause/Bake Progress")]
	public static void Open()
	{
		GetWindow<BakeWindow>(false, "Bake Progress", false);
	}

	/// A new bake gets a new try at painting
	public static void BakeBegun()
	{
		paintFailed = false;
	}

	/// Called from inside bakes' loops, so nothing here may throw: a window's fault must never stop a bake. Skipped
	/// inside another window's OnGUI: a repaint nested in a GUI event breaks that window's layout
	public static void PaintNow()
	{
		if (open == null || paintFailed || Event.current != null)
		{
			return;
		}
		if (!ghostingOff)
		{
			ghostingOff = true;
#if UNITY_EDITOR_WIN
			DisableProcessWindowsGhosting();
#endif
		}
		if (RepaintImmediately == null)
		{
			open.Repaint();
			return;
		}
		try
		{
			RepaintImmediately.Invoke(open, null);
		}
		catch (Exception e)
		{
			paintFailed = true;
			Debug.LogWarning("Bake Progress: the window stopped updating for the rest of this bake, which carries on: " + (e.InnerException ?? e));
		}
	}

	private void OnEnable()
	{
		open = this;
		if (RepaintImmediately == null)
		{
			Debug.LogWarning("Bake Progress: this Unity has no EditorWindow.RepaintImmediately, so the window can't update during a bake");
		}
	}

	private void OnDisable()
	{
		if (open == this)
		{
			open = null;
		}
	}

	private void OnInspectorUpdate()
	{
		if (BakeProgress.Running)
		{
			Repaint();
		}
	}

	private void OnGUI()
	{
		if (BakeProgress.Title == null)
		{
			EditorGUILayout.HelpBox("No bake yet. One shows here as it runs, whoever starts it. Majeric's are started from Heliopause > World Layout.", MessageType.None);
			return;
		}
		EditorGUILayout.LabelField(Heading(), EditorStyles.boldLabel);
		Bar(BakeProgress.Running || BakeProgress.Failed ? BakeProgress.Fraction() : 1f, Summary());
		if (BakeProgress.Running)
		{
			Bar(Mathf.Max(0f, BakeProgress.StepFraction), BakeProgress.Detail ?? CurrentStepName());
		}
		EditorGUILayout.Space();
		scroll = EditorGUILayout.BeginScrollView(scroll);
		foreach (BakeProgress.Step step in BakeProgress.Steps)
		{
			Row(step);
		}
		if (!string.IsNullOrEmpty(BakeProgress.Result))
		{
			EditorGUILayout.Space();
			EditorGUILayout.HelpBox(BakeProgress.Result, BakeProgress.Failed ? MessageType.Error : MessageType.None);
		}
		EditorGUILayout.EndScrollView();
	}

	private static string Heading()
	{
		if (BakeProgress.Running)
		{
			return $"Baking {BakeProgress.Title}";
		}
		return BakeProgress.Failed ? $"{BakeProgress.Title}: failed" : $"{BakeProgress.Title}: finished";
	}

	private static string Summary()
	{
		string took = Time((float)BakeProgress.Seconds);
		if (!BakeProgress.Running)
		{
			return $"{Count()} of {BakeProgress.Steps.Count} steps in {took}";
		}
		float left = BakeProgress.SecondsLeft();
		string remaining = left < 0f ? "first timed bake" : $"about {Time(left)} left";
		return $"Step {Mathf.Min(Count() + 1, BakeProgress.Steps.Count)} of {BakeProgress.Steps.Count}, {BakeProgress.Fraction():P0}, {took} so far, {remaining}";
	}

	private static int Count()
	{
		return BakeProgress.Steps.FindAll(s => s.state == BakeProgress.State.Done).Count;
	}

	private static string CurrentStepName()
	{
		BakeProgress.Step step = BakeProgress.Steps.Find(s => s.state == BakeProgress.State.Running);
		return step == null ? "" : step.name;
	}

	private static void Bar(float fraction, string text)
	{
		Rect rect = EditorGUILayout.GetControlRect(false, BarHeight);
		EditorGUI.ProgressBar(rect, fraction, text);
	}

	private static void Row(BakeProgress.Step step)
	{
		EditorGUILayout.BeginHorizontal();
		EditorGUILayout.LabelField(Mark(step.state) + step.name, step.state == BakeProgress.State.Running ? EditorStyles.boldLabel : EditorStyles.label);
		string seconds = "";
		if (step.state == BakeProgress.State.Done || step.state == BakeProgress.State.Failed)
		{
			seconds = Time(step.seconds);
		}
		else if (step.expected >= 0f)
		{
			seconds = "~" + Time(step.expected);
		}
		GUILayout.Label(seconds, EditorStyles.miniLabel, GUILayout.Width(SecondsWidth));
		EditorGUILayout.EndHorizontal();
	}

	private static string Mark(BakeProgress.State state)
	{
		switch (state)
		{
			case BakeProgress.State.Running:
				return "> ";
			case BakeProgress.State.Done:
				return "✓ ";
			case BakeProgress.State.Failed:
				return "✗ ";
			default:
				return "   ";
		}
	}

	private static string Time(float seconds)
	{
		return seconds < 60f ? $"{seconds:F0} s" : $"{seconds / 60f:F1} min";
	}
}
