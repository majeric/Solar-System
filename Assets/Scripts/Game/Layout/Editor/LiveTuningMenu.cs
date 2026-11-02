using UnityEditor;
using UnityEngine;

namespace Layout
{
	/// The live tuning's file and its rebuild (LiveTuning), so a cell can be corrected without leaving the game
	public static class LiveTuningMenu
	{
		/// Shows the settings file, starting it from the defaults the first time. Saving it is all it takes: the game looks every second
		[MenuItem("Heliopause/Live Tuning/Open Settings File")]
		public static void Open()
		{
			string path = LiveTuning.SettingsPath;
			if (!System.IO.File.Exists(path))
			{
				System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
				System.IO.File.WriteAllText(path, LiveTuning.Defaults);
			}
			EditorUtility.RevealInFinder(path);
		}

		[MenuItem("Heliopause/Live Tuning/Rebuild Energy Gardens")]
		public static void Rebuild()
		{
			Debug.Log($"Live tuning: {LiveTuning.RebuildEnergyGardens()} cells being planned again");
		}

		[MenuItem("Heliopause/Live Tuning/Rebuild Energy Gardens", true)]
		private static bool CanRebuild() => Application.isPlaying;
	}
}
