using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;

/// Moves assets by a list (Temp/graph-move/moves.tsv: from, a tab, to on each line) with AssetDatabase.MoveAsset, which keeps
/// each asset's GUID, so scenes, prefabs and graphs that refer to them are untouched. Made for reorganising the graphs by
/// category (Majeric, 2026-11-06); GraphFolders holds where they went, so code that names a graph by its old folder still finds
/// it. Folders are made first, the moves done as one batch, then the folders left empty removed. Refuses while playing.
/// Driven by an eval: return GraphMove.Start(); then read Temp/graph-move/result.txt
public static class GraphMove
{
	private const string ListPath = "Temp/graph-move/moves.tsv";
	private const string ResultPath = "Temp/graph-move/result.txt";

	public static string Start()
	{
		File.WriteAllText(ResultPath, "running");
		EditorApplication.update -= Step;
		EditorApplication.update += Step;
		EditorApplication.QueuePlayerLoopUpdate();
		return "queued";
	}

	private static void Step()
	{
		EditorApplication.update -= Step;
		if (EditorApplication.isPlayingOrWillChangePlaymode)
		{
			File.WriteAllText(ResultPath, "stopped: the editor is playing");
			return;
		}

		List<(string From, string To)> moves = File.ReadAllLines(ListPath).Select(l => l.Split('\t')).Where(p => p.Length == 2).Select(p => (p[0], p[1])).ToList();
		foreach (string folder in moves.Select(m => Path.GetDirectoryName(m.To)!.Replace('\\', '/')).Distinct())
		{
			Ensure(folder);
		}

		StringBuilder errors = new StringBuilder();
		int moved = 0;
		AssetDatabase.StartAssetEditing();
		try
		{
			foreach ((string from, string to) in moves)
			{
				string error = AssetDatabase.MoveAsset(from, to);
				if (string.IsNullOrEmpty(error))
				{
					moved++;
				}
				else
				{
					errors.AppendLine($"{from} -> {to}: {error}");
				}
			}
		}
		finally
		{
			AssetDatabase.StopAssetEditing();
		}

		// The folders the moves left empty, deepest first
		List<string> removed = new List<string>();
		foreach (string folder in moves.Select(m => Path.GetDirectoryName(m.From)!.Replace('\\', '/')).Distinct().OrderByDescending(f => f.Length))
		{
			string probe = folder;
			while (probe.StartsWith("Assets/GeometryNodes/") && AssetDatabase.IsValidFolder(probe) && Empty(probe))
			{
				AssetDatabase.DeleteAsset(probe);
				removed.Add(probe);
				probe = Path.GetDirectoryName(probe)!.Replace('\\', '/');
			}
		}

		AssetDatabase.SaveAssets();
		File.WriteAllText(ResultPath, $"done: moved {moved} of {moves.Count}, removed {removed.Count} empty folders\n{errors}\n{string.Join("\n", removed)}");
	}

	private static bool Empty(string folder) => !Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).Any(f => !f.EndsWith(".meta"));

	private static void Ensure(string folder)
	{
		if (AssetDatabase.IsValidFolder(folder))
		{
			return;
		}

		string parent = Path.GetDirectoryName(folder)!.Replace('\\', '/');
		Ensure(parent);
		AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
	}
}
