using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace GeometryNodes.Editor
{
	/// Gives GroupResultCache what only the editor has: a folder (in Library, on the project's drive, rebuilt freely),
	/// graphs' content prints and asset ids for the Unity objects a kept result refers to. Builds that want groups kept
	/// set GroupResultCache.WorldKey (LandscapeBuilder).
	[InitializeOnLoad]
	public static class GroupResultCacheSetup
	{
		private static readonly Dictionary<string, Object> Found = new();

		static GroupResultCacheSetup()
		{
			GroupResultCache.Folder = Path.GetFullPath("Library/GeometryNodesGroups");
			GroupResultCache.GraphPrint = GeometryBaking.GraphPrint;
			GroupResultCache.ObjectToken = Token;
			GroupResultCache.TokenObject = Resolve;
		}

		/// An asset (or an asset's sub-asset) as "guid:local id"; null for anything made in memory
		private static string Token(Object o) => o != null && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(o, out var guid, out long local) ? guid + ":" + local : null;

		private static Object Resolve(string token)
		{
			if (Found.TryGetValue(token, out var known) && known != null)
			{
				return known;
			}
			var colon = token.IndexOf(':');
			if (colon < 0)
			{
				return null;
			}
			var path = AssetDatabase.GUIDToAssetPath(token.Substring(0, colon));
			if (string.IsNullOrEmpty(path))
			{
				return null;
			}
			foreach (var o in AssetDatabase.LoadAllAssetsAtPath(path))
			{
				var t = Token(o);
				if (t != null)
				{
					Found[t] = o;
				}
			}

			return Found.TryGetValue(token, out var found) ? found : null;
		}

		[MenuItem("Tools/Geometry Nodes/Clear Kept Group Results")]
		public static void Clear()
		{
			if (Directory.Exists(GroupResultCache.Folder))
			{
				Directory.Delete(GroupResultCache.Folder, true);
			}
			Debug.Log("Cleared " + GroupResultCache.Folder);
		}
	}
}
