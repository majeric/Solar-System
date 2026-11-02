using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.SceneManagement;

/// The queue of tests waiting to run (Majeric, 2026-11-01): agents add entries with tools/test-queue.py, each saying its
/// goal and the feature just solved, and Majeric re-orders, deletes, clears and runs them here. Manual runs the ticked
/// tests. Auto first shows what's waiting and its total time; agreeing is Majeric's OK for those entries only (Majeric,
/// 2026-11-01: "Only entries I've seen"), so anything added later is held for the next OK. It runs them from the top
/// whenever the editor is free, stops at a failure, and is off after every restart. Unity's test runner does the
/// running. See docs/test-plan.md.
public class TestQueueWindow : EditorWindow, ICallbacks
{
	private const string QueuePath = "UserSettings/test-queue.json";
	private const string LockPath = "Temp/editor.lock";
	private const string AutoKey = "Heliopause.TestQueue.Auto";
	private const string AgreedKey = "Heliopause.TestQueue.Agreed";

	/// The most entries the question names before it just counts the rest
	private const int NamedInQuestion = 12;

	/// The testing rule's limit: a run still going at this is ended and reported as cut short
	private const float CutAfter = 300;

	private static readonly string[] Modes = { "Manual", "Auto" };

	// ---- the file's shape, shared with tools/test-queue.py

	[Serializable]
	private class QueueFile
	{
		public List<Entry> items = new();
	}

	[Serializable]
	private class Entry
	{
		public string id;
		public string goal;
		public string feature;
		public string tests;
		public string kind;
		public int seconds;
		public string area;
		public string by;
		public string added;
		public string status;
		public string result;
	}

	private QueueFile queue = new();
	private DateTime readAt;
	private ReorderableList list;
	private readonly HashSet<string> ticked = new();
	private readonly Queue<string> toRun = new();
	private Vector2 scroll;

	private TestRunnerApi runner;
	private string runningId;
	private string runGuid;
	private double runStarted;
	private bool cutShort;
	private bool holdsLock;
	private readonly StringBuilder failures = new();

	private static bool Auto
	{
		get => SessionState.GetBool(AutoKey, false);
		set
		{
			SessionState.SetBool(AutoKey, value);
			if (!value)
			{
				Agreed = new HashSet<string>();
			}
		}
	}

	/// The entries Majeric saw and agreed to when turning Auto on, the only ones Auto may run
	private static HashSet<string> Agreed
	{
		get => new HashSet<string>(SessionState.GetString(AgreedKey, "").Split(',', StringSplitOptions.RemoveEmptyEntries));
		set => SessionState.SetString(AgreedKey, string.Join(",", value));
	}

	[MenuItem("Heliopause/Test Queue")]
	private static void Open()
	{
		GetWindow<TestQueueWindow>("Test Queue");
	}

	private void OnEnable()
	{
		runner = CreateInstance<TestRunnerApi>();
		runner.hideFlags = HideFlags.HideAndDontSave;
		runner.RegisterCallbacks(this);
		list = new ReorderableList(new List<Entry>(), typeof(Entry), true, false, false, false)
		{
			elementHeight = EditorGUIUtility.singleLineHeight * 3 + 8,
			drawElementCallback = DrawEntry,
			onReorderCallback = _ => SaveOrder(),
		};
		Read();
		// A run a reload or a restart cut off has no one left to finish it
		Change(e => e.status == "running", e =>
		{
			e.status = "stopped";
			e.result = "The editor reloaded during this run";
		});
	}

	private void OnDisable()
	{
		runner.UnregisterCallbacks(this);
		DestroyImmediate(runner);
		ReleaseLock();
	}

	private void OnInspectorUpdate()
	{
		if (File.Exists(QueuePath) && File.GetLastWriteTimeUtc(QueuePath) != readAt)
		{
			Read();
			Repaint();
		}
		if (runningId != null)
		{
			if (!cutShort && EditorApplication.timeSinceStartup - runStarted > CutAfter)
			{
				cutShort = true;
				TestRunnerApi.CancelTestRun(runGuid);
			}
			Repaint();
			return;
		}
		if (toRun.Count == 0 && Auto)
		{
			HashSet<string> agreed = Agreed;
			Entry next = queue.items.FirstOrDefault(e => e.status == "waiting" && agreed.Contains(e.id));
			if (next != null)
			{
				toRun.Enqueue(next.id);
			}
			else
			{
				Auto = false;
				Repaint();
			}
		}
		if (toRun.Count > 0 && Busy() == null && !(Auto && SceneChanged()))
		{
			RunEntry(toRun.Dequeue());
		}
	}

	// ---- the list on disk: each change reads it first, so an agent's new entry isn't lost

	private void Read()
	{
		if (!File.Exists(QueuePath))
		{
			queue = new QueueFile();
			list.list = queue.items;
			return;
		}
		try
		{
			readAt = File.GetLastWriteTimeUtc(QueuePath);
			queue = JsonUtility.FromJson<QueueFile>(File.ReadAllText(QueuePath)) ?? new QueueFile();
			list.list = queue.items;
		}
		catch (IOException)
		{
			// An agent is writing it: the next update reads it
			readAt = default;
		}
	}

	private void Write()
	{
		string temporary = QueuePath + ".tmp";
		File.WriteAllText(temporary, JsonUtility.ToJson(queue, true));
		if (File.Exists(QueuePath))
		{
			File.Replace(temporary, QueuePath, null);
		}
		else
		{
			File.Move(temporary, QueuePath);
		}
		readAt = File.GetLastWriteTimeUtc(QueuePath);
	}

	private void Change(Func<Entry, bool> which, Action<Entry> change)
	{
		Read();
		List<Entry> found = queue.items.Where(which).ToList();
		if (found.Count == 0)
		{
			return;
		}
		found.ForEach(change);
		Write();
	}

	private void SaveOrder()
	{
		List<string> order = queue.items.Select(e => e.id).ToList();
		Read();
		queue.items = queue.items.OrderBy(e => order.IndexOf(e.id) < 0 ? int.MaxValue : order.IndexOf(e.id)).ToList();
		list.list = queue.items;
		Write();
	}

	private void Delete(string id)
	{
		Read();
		queue.items.RemoveAll(e => e.id == id);
		list.list = queue.items;
		ticked.Remove(id);
		// A number can come round again on a new entry, which nobody agreed to
		HashSet<string> agreed = Agreed;
		agreed.Remove(id);
		Agreed = agreed;
		Write();
	}

	private void Clear()
	{
		Read();
		queue.items.RemoveAll(e => e.id != runningId);
		list.list = queue.items;
		ticked.Clear();
		toRun.Clear();
		Auto = false;
		Write();
	}

	// ---- the window

	private void OnGUI()
	{
		using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
		{
			int mode = GUILayout.Toolbar(Auto ? 1 : 0, Modes, EditorStyles.toolbarButton, GUILayout.Width(120));
			bool wanted = mode == 1;
			if (wanted != Auto)
			{
				toRun.Clear();
				if (wanted)
				{
					AskToRun();
				}
				else
				{
					Auto = false;
				}
			}
			GUILayout.FlexibleSpace();
			using (new EditorGUI.DisabledScope(Auto || runningId != null || ticked.Count == 0))
			{
				if (GUILayout.Button("Run ticked", EditorStyles.toolbarButton))
				{
					RunTicked();
				}
			}
			using (new EditorGUI.DisabledScope(runningId == null))
			{
				if (GUILayout.Button("Stop", EditorStyles.toolbarButton))
				{
					Stop();
				}
			}
			using (new EditorGUI.DisabledScope(queue.items.Count == 0))
			{
				if (GUILayout.Button("Clear the list", EditorStyles.toolbarButton) && EditorUtility.DisplayDialog("Clear the test list", $"Delete all {queue.items.Count} tests from the queue?", "Clear", "Keep them"))
				{
					Clear();
				}
			}
		}
		int waiting = queue.items.Count(e => e.status == "waiting");
		int seconds = queue.items.Where(e => e.status == "waiting").Sum(e => e.seconds);
		EditorGUILayout.LabelField(Summary(waiting, seconds), EditorStyles.wordWrappedMiniLabel);
		scroll = EditorGUILayout.BeginScrollView(scroll);
		list.DoLayoutList();
		EditorGUILayout.EndScrollView();
		if (list.index >= 0 && list.index < queue.items.Count)
		{
			DrawResult(queue.items[list.index]);
		}
	}

	private string Summary(int waiting, int seconds)
	{
		if (runningId != null)
		{
			return $"Running {runningId}, {EditorApplication.timeSinceStartup - runStarted:F0} s. It's cut at {CutAfter:F0} s.";
		}
		string busy = Busy();
		if (!Auto)
		{
			string count = $"{waiting} waiting, about {Minutes(seconds)}.";
			return count + (busy != null && toRun.Count > 0 ? $" Waiting to start: {busy}." : " Tick tests, then Run ticked, or turn on Auto.");
		}
		List<Entry> left = AgreedWaiting();
		int held = waiting - left.Count;
		string agreed = $"Auto: {left.Count} agreed, about {Minutes(left.Sum(e => e.seconds))} left.";
		return agreed + (held > 0 ? $" {held} added since, held for your next OK." : "") + (busy != null ? $" Waiting to start: {busy}." : " Stops at a failure.");
	}

	private void DrawEntry(Rect rect, int index, bool active, bool focused)
	{
		Entry entry = queue.items[index];
		float line = EditorGUIUtility.singleLineHeight;
		rect.y += 3;
		Rect tick = new Rect(rect.x, rect.y, 18, line);
		bool wasTicked = ticked.Contains(entry.id);
		using (new EditorGUI.DisabledScope(Auto))
		{
			if (EditorGUI.Toggle(tick, wasTicked) != wasTicked)
			{
				if (wasTicked)
				{
					ticked.Remove(entry.id);
				}
				else
				{
					ticked.Add(entry.id);
				}
			}
		}
		float left = rect.x + 22;
		float right = rect.xMax - 24;
		EditorGUI.LabelField(new Rect(left, rect.y, right - left - 80, line), new GUIContent(entry.goal, entry.goal), EditorStyles.boldLabel);
		Color before = GUI.contentColor;
		bool held = Auto && entry.status == "waiting" && !Agreed.Contains(entry.id);
		GUI.contentColor = StatusColour(held ? "held" : entry.status);
		EditorGUI.LabelField(new Rect(right - 80, rect.y, 80, line), held ? "held" : entry.status, EditorStyles.miniLabel);
		GUI.contentColor = before;
		EditorGUI.LabelField(new Rect(left, rect.y + line, right - left, line), new GUIContent("Solved: " + entry.feature, entry.feature));
		string details = $"{entry.tests}  |  {entry.kind}  |  {Minutes(entry.seconds)}  |  {entry.area}  |  {entry.by}";
		EditorGUI.LabelField(new Rect(left, rect.y + line * 2, right - left, line), new GUIContent(details, details), EditorStyles.miniLabel);
		using (new EditorGUI.DisabledScope(entry.id == runningId))
		{
			if (GUI.Button(new Rect(rect.xMax - 20, rect.y, 20, line), new GUIContent("x", "Delete this test from the queue")))
			{
				Delete(entry.id);
				GUIUtility.ExitGUI();
			}
		}
	}

	private static void DrawResult(Entry entry)
	{
		if (!string.IsNullOrEmpty(entry.result))
		{
			EditorGUILayout.SelectableLabel(entry.result, EditorStyles.wordWrappedLabel, GUILayout.MinHeight(EditorGUIUtility.singleLineHeight * 4));
		}
	}

	private static Color StatusColour(string status)
	{
		return status switch
		{
			"passed" => new Color(0.4f, 0.8f, 0.4f),
			"failed" => new Color(0.95f, 0.4f, 0.35f),
			"running" => new Color(0.4f, 0.75f, 0.95f),
			"waiting" => GUI.skin.label.normal.textColor,
			_ => new Color(0.95f, 0.75f, 0.3f),
		};
	}

	private static string Minutes(int seconds)
	{
		return seconds < 60 ? $"{seconds} s" : $"{seconds / 60f:F1} min";
	}

	// ---- running

	/// What's keeping the editor from a test, or null when it's free
	private static string Busy()
	{
		if (EditorApplication.isPlayingOrWillChangePlaymode)
		{
			return "the game is playing";
		}
		if (EditorApplication.isCompiling || EditorApplication.isUpdating)
		{
			return "the editor is compiling";
		}
		return File.Exists(LockPath) ? "the editor lock is held" : null;
	}

	/// Unity asks to save a changed scene before a test run, which Auto mustn't spring on anyone
	private static bool SceneChanged()
	{
		for (int i = 0; i < SceneManager.sceneCount; i++)
		{
			if (SceneManager.GetSceneAt(i).isDirty)
			{
				return true;
			}
		}
		return false;
	}

	private List<Entry> AgreedWaiting()
	{
		HashSet<string> agreed = Agreed;
		return queue.items.Where(e => e.status == "waiting" && agreed.Contains(e.id)).ToList();
	}

	/// Shows what Auto would run and its total time. Agreeing is the testing rule's OK, for these entries only
	private void AskToRun()
	{
		Read();
		List<Entry> offered = queue.items.Where(e => e.status == "waiting" && e.kind != "play" && e.seconds <= CutAfter).ToList();
		if (offered.Count == 0)
		{
			EditorUtility.DisplayDialog("Auto", "Nothing in the queue can run now.", "OK");
			return;
		}
		StringBuilder question = new StringBuilder($"Run these {offered.Count}, about {Minutes(offered.Sum(e => e.seconds))} in all?\n\n");
		foreach (Entry entry in offered.Take(NamedInQuestion))
		{
			question.AppendLine($"{Minutes(entry.seconds)}  {entry.goal}");
		}
		if (offered.Count > NamedInQuestion)
		{
			question.AppendLine($"and {offered.Count - NamedInQuestion} more");
		}
		question.Append("\nAnything added after this waits for your next OK.");
		if (EditorUtility.DisplayDialog("Auto", question.ToString(), "Run them", "Not now"))
		{
			Agreed = new HashSet<string>(offered.Select(e => e.id));
			Auto = true;
		}
	}

	private void RunTicked()
	{
		foreach (Entry entry in queue.items.Where(e => ticked.Contains(e.id)))
		{
			toRun.Enqueue(entry.id);
		}
		ticked.Clear();
	}

	private void RunEntry(string id)
	{
		Read();
		Entry entry = queue.items.FirstOrDefault(e => e.id == id);
		if (entry == null)
		{
			return;
		}
		if (entry.kind == "play")
		{
			Change(e => e.id == id, e =>
			{
				e.status = "can't run";
				e.result = "Play tests can't run from here until a play compartment is restored (docs/test-plan.md)";
			});
			return;
		}
		if (entry.seconds > CutAfter)
		{
			Change(e => e.id == id, e =>
			{
				e.status = "can't run";
				e.result = $"Estimated over the {CutAfter:F0} s limit: split it into compartments";
			});
			return;
		}
		if (!TakeLock(entry))
		{
			toRun.Enqueue(id);
			return;
		}
		runningId = id;
		runStarted = EditorApplication.timeSinceStartup;
		cutShort = false;
		failures.Clear();
		Change(e => e.id == id, e =>
		{
			e.status = "running";
			e.result = "";
		});
		runGuid = runner.Execute(new ExecutionSettings(new Filter { testMode = TestMode.EditMode, groupNames = new[] { entry.tests } }));
	}

	private void Stop()
	{
		toRun.Clear();
		Auto = false;
		cutShort = true;
		TestRunnerApi.CancelTestRun(runGuid);
	}

	/// The same lock tools/unity.py uses, so agents' compiles wait for a run
	private bool TakeLock(Entry entry)
	{
		try
		{
			using FileStream stream = new FileStream(LockPath, FileMode.CreateNew, FileAccess.Write);
			using StreamWriter writer = new StreamWriter(stream);
			double since = (DateTime.UtcNow - DateTime.UnixEpoch).TotalSeconds;
			string text = JsonUtility.ToJson(new LockFile { who = "Test Queue", what = entry.goal, pid = Process.GetCurrentProcess().Id, since = since });
			writer.Write(text);
			holdsLock = true;
			return true;
		}
		catch (IOException)
		{
			return false;
		}
	}

	private void ReleaseLock()
	{
		if (holdsLock)
		{
			File.Delete(LockPath);
			holdsLock = false;
		}
	}

	[Serializable]
	private class LockFile
	{
		public string who;
		public string what;
		public int pid;
		public double since;
	}

	// ---- Unity's test runner reports here

	public void RunStarted(ITestAdaptor testsToRun)
	{
	}

	public void TestStarted(ITestAdaptor test)
	{
	}

	public void TestFinished(ITestResultAdaptor result)
	{
		if (!result.HasChildren && result.TestStatus == TestStatus.Failed)
		{
			failures.AppendLine($"{result.Name}: {result.Message}");
		}
	}

	public void RunFinished(ITestResultAdaptor result)
	{
		if (runningId == null)
		{
			return;
		}
		string id = runningId;
		int ran = result.PassCount + result.FailCount + result.SkipCount + result.InconclusiveCount;
		string count = $"{result.PassCount} passed, {result.FailCount} failed, {result.SkipCount} skipped, {EditorApplication.timeSinceStartup - runStarted:F0} s";
		string status = cutShort ? "cut short" : ran == 0 ? "not found" : result.FailCount > 0 ? "failed" : "passed";
		string text = ran == 0 && !cutShort ? "No test matched this pattern. It may not be restored yet" : count + "\n" + failures;
		runningId = null;
		runGuid = null;
		ReleaseLock();
		Change(e => e.id == id, e =>
		{
			e.status = status;
			e.result = text;
		});
		if (status != "passed")
		{
			Auto = false;
			toRun.Clear();
		}
		Repaint();
	}
}
