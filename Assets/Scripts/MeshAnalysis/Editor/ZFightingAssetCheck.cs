using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using GeometryNodes;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

namespace Heliopause.MeshAnalysis.Editor
{
	/// The Z-Fighting Validator over every Geometry Nodes graph and prefab in the project (Majeric, 2026-11-15: "iterate
	/// through the assets as a part of the build process so that we can catch them early"). It runs before each player
	/// build and from Tools &gt; Mesh Analysis, warns about the models that fail, and writes the whole table to
	/// Logs/z-fighting-assets.tsv. It never stops a build (Majeric: "Warn, never stop"). Imported pack models are left
	/// out, and so is anything built only in play (the space elevator), which is no asset
	public static class ZFightingAssetCheck
	{
		public const string ReportPath = "Logs/z-fighting-assets.tsv";
		/// Asset paths and folders left out, one a line, # for a comment: the graphs too slow to build for a check
		public const string SkipPath = "ProjectSettings/ZFightingSkip.txt";

		/// The graphs the game has loaded while played in the editor, one asset path a line (the game's GameAssets writes it)
		public const string UsedListPath = "ProjectSettings/GameGraphsUsed.txt";

		private const string OnBuildMenu = "Tools/Mesh Analysis/Check Assets on Build";
		private const string OnBuildKey = "Heliopause.ZFighting.CheckOnBuild";
		/// The most failing models given a Console line each; the report has them all
		private const int MaxWarnings = 25;
		/// A graph that builds more than this isn't analysed (13 million triangles took 8 minutes). The ones known to be that
		/// big are in the skip list, since building them is slow too; this catches the next one
		private const long MaxTriangles = 250000;
		/// A build's check stops here and says how many it didn't reach, so it can never hold a build up for long
		private const double BuildBudgetSeconds = 120;
		/// The model being checked, written before each one, so a check that hangs names what it hung on
		private const string CurrentPath = "Logs/z-fighting-assets.current.txt";

		public static bool OnBuild
		{
			get => EditorPrefs.GetBool(OnBuildKey, true);
			set => EditorPrefs.SetBool(OnBuildKey, value);
		}

		[MenuItem(OnBuildMenu)]
		private static void ToggleOnBuild()
		{
			OnBuild = !OnBuild;
		}

		[MenuItem(OnBuildMenu, true)]
		private static bool ToggleOnBuildChecked()
		{
			Menu.SetChecked(OnBuildMenu, OnBuild);
			return true;
		}

		[MenuItem("Tools/Mesh Analysis/Validate All Graphs and Prefabs")]
		private static void RunFromMenu()
		{
			ZFightingValidatorWindow.ShowAssetCheck(Run(true));
		}

		/// The assets the game uses, by path: the graphs the used list names and every graph those are built from
		public static HashSet<string> InGame()
		{
			HashSet<string> used = new HashSet<string>(StringComparer.Ordinal);
			if (!File.Exists(UsedListPath))
			{
				return used;
			}

			foreach (string line in File.ReadAllLines(UsedListPath))
			{
				string path = line.Trim();
				if (path.Length > 0 && path[0] != '#')
				{
					used.Add(path);
				}
			}

			string[] named = new string[used.Count];
			used.CopyTo(named);
			foreach (string dependency in AssetDatabase.GetDependencies(named, true))
			{
				if (dependency.EndsWith(".asset", StringComparison.OrdinalIgnoreCase) && AssetDatabase.GetMainAssetTypeAtPath(dependency) == typeof(GeometryGraph))
				{
					used.Add(dependency);
				}
			}

			return used;
		}

		/// Marks each result whose model the game uses: a graph in InGame, or a prefab (the project's few are the game's own)
		public static void MarkInGame(List<ZFightingValidation> results)
		{
			HashSet<string> used = InGame();
			foreach (ZFightingValidation result in results)
			{
				result.InGame = !string.IsNullOrEmpty(result.Path) && (used.Contains(result.Path) || (used.Count > 0 && result.Path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase)));
			}
		}

		/// The paths and folders listed in SkipPath
		public static List<string> Skips()
		{
			List<string> skips = new List<string>();
			if (!File.Exists(SkipPath))
			{
				return skips;
			}

			foreach (string line in File.ReadAllLines(SkipPath))
			{
				string entry = line.Trim().Replace('\\', '/').TrimEnd('/');
				if (entry.Length > 0 && entry[0] != '#')
				{
					skips.Add(entry);
				}
			}

			return skips;
		}

		private static bool Skipped(string path, List<string> skips)
		{
			foreach (string skip in skips)
			{
				if (path == skip || path.StartsWith(skip + "/", StringComparison.Ordinal))
				{
					return true;
				}
			}

			return false;
		}

		/// Every graph and prefab under Assets, by path, those in the skip list included
		public static List<string> Paths()
		{
			SortedSet<string> paths = new SortedSet<string>(StringComparer.Ordinal);
			foreach (string kind in new[] { "t:GeometryGraph", "t:Prefab" })
			{
				foreach (string guid in AssetDatabase.FindAssets(kind, new[] { "Assets" }))
				{
					paths.Add(AssetDatabase.GUIDToAssetPath(guid));
				}
			}

			return new List<string>(paths);
		}

		/// Validates them all with the default tolerances, worst first, writes the report and warns about the failures.
		/// With cancellable, the progress bar has a Cancel, and what was done by then is still reported
		public static List<ZFightingValidation> Run(bool cancellable)
		{
			List<string> paths = Paths();
			List<string> skips = Skips();
			List<ZFightingValidation> results = new List<ZFightingValidation>();
			Stopwatch watch = Stopwatch.StartNew();
			bool cancelled = false;
			int reached = 0;
			Directory.CreateDirectory(Path.GetDirectoryName(ReportPath) ?? ".");
			try
			{
				for (int i = 0; i < paths.Count && !cancelled; i++)
				{
					if (!cancellable && watch.Elapsed.TotalSeconds > BuildBudgetSeconds)
					{
						break;
					}

					reached = i + 1;
					if (Skipped(paths[i], skips))
					{
						results.Add(new ZFightingValidation
						{
							Name = Path.GetFileNameWithoutExtension(paths[i]), Path = paths[i], Verdict = ZFightingVerdict.Skipped, Note = $"Listed in {SkipPath}"
						});
						continue;
					}

					File.WriteAllText(CurrentPath, paths[i]);
					string label = $"{Path.GetFileNameWithoutExtension(paths[i])} ({i + 1} of {paths.Count})";
					float done = (float)i / paths.Count;
					if (cancellable)
					{
						cancelled = EditorUtility.DisplayCancelableProgressBar("Z-fighting check", label, done);
					}
					else
					{
						EditorUtility.DisplayProgressBar("Z-fighting check", label, done);
					}

					Object model = cancelled ? null : AssetDatabase.LoadMainAssetAtPath(paths[i]);
					if (model is GeometryGraph || model is GameObject)
					{
						results.Add(ZFightingValidator.Validate(model, new ZFightingSettings(), MaxTriangles));
					}
				}
			}
			finally
			{
				EditorUtility.ClearProgressBar();
				File.Delete(CurrentPath);
			}

			MarkInGame(results);
			// Worst first, and within a verdict what the game uses before the rest
			results.Sort((x, y) => x.Verdict != y.Verdict ? x.Verdict.CompareTo(y.Verdict) : x.InGame != y.InGame ? y.InGame.CompareTo(x.InGame) : y.ConfirmedArea.CompareTo(x.ConfirmedArea));
			File.WriteAllText(ReportPath, ZFightingValidator.ToTsv(results));
			string partial = cancelled ? " (cancelled part way)" : reached < paths.Count ? $" (stopped at its {BuildBudgetSeconds:0} s limit, {paths.Count - reached} not reached)" : "";
			Report(results, watch.Elapsed.TotalSeconds, partial);
			return results;
		}

		private static void Report(List<ZFightingValidation> results, double seconds, string partial)
		{
			List<ZFightingValidation> inGame = results.FindAll(r => r.InGame);
			string game = inGame.Count > 0 ? $" In game: {ZFightingValidator.Summary(inGame)}." : $" No list of the game's graphs yet ({UsedListPath}: play the game in the editor).";
			string summary = $"Z-fighting check{partial}: {ZFightingValidator.Summary(results)}, in {seconds:0.0} s.{game} Table: {ReportPath}";
			int bad = ZFightingValidator.Count(results, ZFightingVerdict.Fail) + ZFightingValidator.Count(results, ZFightingVerdict.Error);
			if (bad == 0)
			{
				Debug.Log(summary);
				return;
			}

			Debug.LogWarning(summary);
			int shown = 0;
			foreach (ZFightingValidation result in results)
			{
				if (result.Verdict != ZFightingVerdict.Fail && result.Verdict != ZFightingVerdict.Error)
				{
					continue;
				}

				if (shown++ == MaxWarnings)
				{
					Debug.LogWarning($"Z-fighting: {bad - MaxWarnings} more in {ReportPath}");
					break;
				}

				string detail = result.Verdict == ZFightingVerdict.Fail ? $"{result.Confirmed} overlapping pairs, {result.ConfirmedArea:0.###} m². {result.Worst}" : result.Note;
				Debug.LogWarning($"Z-fighting {result.Verdict}: {result.Path}: {detail}", result.Model);
			}
		}
	}

	/// Runs the check before a player build. A fault in the check itself is logged and the build goes on
	public class ZFightingBuildStep : IPreprocessBuildWithReport
	{
		public int callbackOrder => 1000;

		public void OnPreprocessBuild(BuildReport report)
		{
			if (!ZFightingAssetCheck.OnBuild)
			{
				return;
			}

			try
			{
				ZFightingAssetCheck.Run(false);
			}
			catch (Exception e)
			{
				Debug.LogWarning($"Z-fighting check didn't finish, build not held up: {e.GetType().Name}: {e.Message}");
			}
		}
	}
}
