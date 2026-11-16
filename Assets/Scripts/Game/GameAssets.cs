using System;
using System.Collections.Generic;
using UnityEngine;

/// The one way the game reaches an asset or a generated file by its project path, in the editor and in a build. In
/// the editor that's the asset database and the project folder, so nothing can go stale. A build has neither: assets
/// come from this catalogue, kept in Resources and remade before every build (GameAssetsBuildStep) with direct
/// references to only the graphs and materials the game loads by path; generated files are copied to StreamingAssets
/// beside the player.
public class GameAssets : ScriptableObject
{
	public const string ResourceName = "GameAssets";

	public string[] paths = Array.Empty<string>();
	public UnityEngine.Object[] assets = Array.Empty<UnityEngine.Object>();

	private static string _streamingRoot;
#if !UNITY_EDITOR
	private static Dictionary<string, UnityEngine.Object> _byPath;
	private static readonly HashSet<string> _warned = new HashSet<string>();
#endif

	/// Asked for once on the main thread: file paths are also wanted from workers
	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
	private static void Prepare() => _streamingRoot = Application.streamingAssetsPath;

	/// The asset at a project path (Assets/GeometryNodes/...), or null. Main thread only.
	public static T Load<T>(string path) where T : UnityEngine.Object
	{
		// Graphs are named by the folder they were made in; GraphFolders knows where they are now
		path = GeometryNodes.GraphFolders.Resolve(path);
#if UNITY_EDITOR
		T asset = UnityEditor.AssetDatabase.LoadAssetAtPath<T>(path);
		if (asset is GeometryNodes.GeometryGraph)
		{
			NoteUsed(path);
		}

		return asset;
#else
		if (_byPath == null)
		{
			_byPath = new Dictionary<string, UnityEngine.Object>();
			GameAssets catalogue = Resources.Load<GameAssets>(ResourceName);
			if (catalogue)
			{
				for (int i = 0; i < catalogue.paths.Length; i++)
				{
					_byPath[catalogue.paths[i]] = catalogue.assets[i];
				}
			}
			else
			{
				Debug.LogError("Game assets: the catalogue isn't in the build");
			}
		}

		if (_byPath.TryGetValue(path, out UnityEngine.Object found))
		{
			return found as T;
		}

		// (once a path: a thing asked for whenever it is wanted warned 28,936 times in a five minute run)
		if (_warned.Add(path))
		{
			Debug.LogWarning("Game assets: not in the catalogue: " + path);
		}
		return null;
#endif
	}

#if UNITY_EDITOR
	/// The graphs the game has asked for while played in the editor, one path a line, sorted (Majeric, 2026-11-15:
	/// "isolate demo models from models we use in game"). It only grows, a session's new ones added when play ends, so
	/// it knows the places that have been played and no others. The Z-fighting asset check reads it to tell the
	/// models in the game from the rest; delete a line, or the file, to start again
	public const string UsedPath = "ProjectSettings/GameGraphsUsed.txt";

	private static HashSet<string> _used;
	private static bool _usedChanged;

	private static void NoteUsed(string path)
	{
		if (!Application.isPlaying)
		{
			return;
		}

		if (_used == null)
		{
			_used = new HashSet<string>(System.IO.File.Exists(UsedPath) ? System.IO.File.ReadAllLines(UsedPath) : Array.Empty<string>());
			UnityEditor.EditorApplication.playModeStateChanged += state =>
			{
				if (state == UnityEditor.PlayModeStateChange.ExitingPlayMode)
				{
					SaveUsed();
				}
			};
		}

		if (_used.Add(path))
		{
			_usedChanged = true;
		}
	}

	private static void SaveUsed()
	{
		if (!_usedChanged)
		{
			return;
		}

		List<string> sorted = new List<string>(_used);
		sorted.RemoveAll(string.IsNullOrWhiteSpace);
		sorted.Sort(StringComparer.Ordinal);
		System.IO.File.WriteAllLines(UsedPath, sorted);
		_usedChanged = false;
	}
#endif

	/// Where a generated file with this project path (Assets/Generated/...) is to be read from
	public static string Data(string path)
	{
#if UNITY_EDITOR
		return path;
#else
		return _streamingRoot + path.Substring("Assets".Length);
#endif
	}
}
