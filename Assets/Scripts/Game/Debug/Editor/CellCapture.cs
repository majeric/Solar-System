using System.IO;
using UnityEditor;
using UnityEngine;

/// F9 in play takes a cell from above like an F8 snapshot (FeedbackSnapshot), and comes here for the render, which only
/// the editor's code can do. Start is for agents, for any cell by its number: TestCamera holds the game's camera over the
/// cell, wherever that is on Humble Abode, so that the streaming builds it; this waits for daylight there (the clock runs
/// fast meanwhile) and for the builders to finish, and saves the picture. The camera stays over the cell until it's given
/// back. `python tools/unity.py --mine cam cell N out.png`.
public static class CellCapture
{
	/// The sun's height at the cell that counts as daylight (1 is overhead), and the clock's rate while waiting for it
	private const float LowestSun = 0.35f, HighestSun = 0.85f, ClockRate = 20;

	/// How long the builders must have been finished before the picture, and the longest to wait for them or the sun (s)
	private const float CalmSeconds = 4, LongestSettle = 45, LongestSun = 60;

	/// Where the last capture's result is written, for tools waiting on it
	private const string ResultFile = "Temp/cell-capture.txt";

	[InitializeOnLoadMethod]
	private static void Install()
	{
		FeedbackSnapshot.RenderView = SceneCapture.CaptureFrom;
	}

	/// Starts a capture; its result ends up in ResultFile. Says why not, if it can't start
	public static string Start(int number, string path, bool waitForDaylight)
	{
		File.Delete(ResultFile);
		if (!Application.isPlaying)
		{
			return "not started: enter play mode first";
		}
		if (!TestCamera.OverCell(number, FeedbackSnapshot.CellFieldOfView))
		{
			return "not started: " + TestCamera.Report;
		}

		float begun = Time.realtimeSinceStartup;
		float settling = begun;
		float calmSince = begun;
		bool waitingForSun = waitForDaylight;
		EditorApplication.CallbackFunction step = null;
		step = () =>
		{
			float now = Time.realtimeSinceStartup;
			if (!Application.isPlaying)
			{
				EditorApplication.update -= step;
				Finish($"not captured: play stopped before cell {number} was ready");
				return;
			}
			if (waitingForSun)
			{
				float sun = TestCamera.SunHeight();
				if ((sun < LowestSun || sun > HighestSun) && now - begun < LongestSun)
				{
					Time.timeScale = ClockRate;
					return;
				}
				Time.timeScale = 1;
				waitingForSun = false;
				settling = now;
				calmSince = now;
			}
			if (!Settled())
			{
				calmSince = now;
			}
			if (now - calmSince < CalmSeconds && now - settling < LongestSettle)
			{
				return;
			}
			EditorApplication.update -= step;
			Camera camera = Camera.main;
			string saved = SceneCapture.CaptureFrom(camera.transform.position, camera.transform.rotation, path, FeedbackSnapshot.CellFieldOfView, FeedbackSnapshot.CellSize, FeedbackSnapshot.CellSize);
			Finish($"{saved}: {TestCamera.Report}, sun {TestCamera.SunHeight():F2}{(now - calmSince < CalmSeconds ? ", the builders hadn't finished" : "")}");
		};
		EditorApplication.update += step;
		return "started: " + TestCamera.Report;
	}

	private static void Finish(string result)
	{
		File.WriteAllText(ResultFile, result);
		Debug.Log("Cell capture: " + result);
	}

	/// Whether everything built round the camera has been
	private static bool Settled()
	{
		Layout.LayoutCellGround ground = Layout.LayoutCellGround.Instance;
		Layout.LayoutEdges edges = Object.FindFirstObjectByType<Layout.LayoutEdges>();
		Layout.LayoutRivers rivers = Object.FindFirstObjectByType<Layout.LayoutRivers>();
		return (!ground || ground.Settled) && (!edges || edges.Settled) && (!rivers || rivers.Settled);
	}
}
