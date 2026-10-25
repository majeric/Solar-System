using UnityEditor;
using UnityEngine;

namespace World
{
	/// Heliopause > World > Railway Clearance: the clearance sweep (RailClearance) in play mode, its summary in the
	/// console and every hit in Temp/rail-clearance.txt, to re-run after any layer changes
	public static class RailClearanceMenu
	{
		[MenuItem("Heliopause/World/Railway Clearance")]
		private static void Run()
		{
			if (!Application.isPlaying || !RailNetwork.Instance || !RailNetwork.Instance.Ready)
			{
				Debug.LogWarning("Railway clearance: enter play mode and wait for the railways to be planned first");
				return;
			}

			string report = RailClearance.Report(RailNetwork.Instance, 5000);
			System.IO.File.WriteAllText("Temp/rail-clearance.txt", report);
			string[] lines = report.Split('\n');
			Debug.Log(lines[0] + "\n" + lines[1] + " (every hit in Temp/rail-clearance.txt)");
		}
	}
}
