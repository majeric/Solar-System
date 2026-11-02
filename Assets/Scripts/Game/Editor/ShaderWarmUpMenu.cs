using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;

/// Heliopause > Save Shaders for Warm-up: adds every shader variant the editor has drawn since it opened to the list the
/// loading screen prepares (ShaderWarmUp). Nothing is taken off, so each time adds what that session reached. Unity keeps the
/// count itself, but only offers it through Project Settings > Graphics, and replaces the file each time; hence the merge.
public static class ShaderWarmUpMenu
{
	private const string ListPath = "Assets/Resources/Shader Warm-up.shadervariants";
	private const string TrackedPath = "Assets/Resources/Shader Warm-up Tracked.shadervariants";

	[MenuItem("Heliopause/Save Shaders for Warm-up")]
	public static void Save()
	{
		Debug.Log(SaveTracked());
	}

	/// Saves and says how the list stands
	public static string SaveTracked()
	{
		if (EditorApplication.isPlayingOrWillChangePlaymode)
		{
			return "Stop the game first: saving an asset in play can interrupt it";
		}
		MethodInfo save = typeof(ShaderUtil).GetMethod("SaveCurrentShaderVariantCollection", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
		if (save == null)
		{
			return "This version of Unity doesn't offer the shaders it has drawn: use Project Settings > Graphics > Save to asset";
		}

		ShaderVariantCollection list = AssetDatabase.LoadAssetAtPath<ShaderVariantCollection>(ListPath);
		if (!list)
		{
			list = new ShaderVariantCollection();
			AssetDatabase.CreateAsset(list, ListPath);
		}
		int before = list.variantCount;
		save.Invoke(null, new object[] { TrackedPath });
		AssetDatabase.ImportAsset(TrackedPath);
		ShaderVariantCollection tracked = AssetDatabase.LoadAssetAtPath<ShaderVariantCollection>(TrackedPath);
		SerializedProperty shaders = new SerializedObject(tracked).FindProperty("m_Shaders");
		for (int s = 0; s < shaders.arraySize; s++)
		{
			SerializedProperty entry = shaders.GetArrayElementAtIndex(s);
			Shader shader = entry.FindPropertyRelative("first").objectReferenceValue as Shader;
			SerializedProperty variants = entry.FindPropertyRelative("second.variants");
			for (int v = 0; shader && v < variants.arraySize; v++)
			{
				SerializedProperty variant = variants.GetArrayElementAtIndex(v);
				list.Add(new ShaderVariantCollection.ShaderVariant
				{
					shader = shader,
					passType = (UnityEngine.Rendering.PassType)variant.FindPropertyRelative("passType").intValue,
					keywords = variant.FindPropertyRelative("keywords").stringValue.Split(' ', StringSplitOptions.RemoveEmptyEntries),
				});
			}
		}
		AssetDatabase.DeleteAsset(TrackedPath);
		EditorUtility.SetDirty(list);
		AssetDatabase.SaveAssets();
		return $"Shader warm-up: {list.variantCount} variants of {list.shaderCount} shaders, {list.variantCount - before} new";
	}
}
