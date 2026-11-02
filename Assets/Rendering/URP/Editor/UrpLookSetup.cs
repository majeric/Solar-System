using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// Adds URP's SSAO to the look test's renderer, from depth (our shaders have no depth-normals pass) and after the
/// opaques, so it darkens the picture whatever shader drew it. Run once: UrpLookSetup.AddSsao()
public static class UrpLookSetup
{
	public static string AddSsao()
	{
		const string path = "Assets/Rendering/URP/Heliopause Renderer.asset";
		UniversalRendererData renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(path);
		foreach (ScriptableRendererFeature existing in renderer.rendererFeatures)
		{
			if (existing.GetType().Name == "ScreenSpaceAmbientOcclusion")
			{
				return "already there";
			}
		}
		Type type = typeof(UniversalRendererData).Assembly.GetType("UnityEngine.Rendering.Universal.ScreenSpaceAmbientOcclusion");
		ScriptableRendererFeature feature = (ScriptableRendererFeature)ScriptableObject.CreateInstance(type);
		feature.name = "Screen Space Ambient Occlusion";
		AssetDatabase.AddObjectToAsset(feature, renderer);
		renderer.rendererFeatures.Add(feature);

		SerializedObject settings = new SerializedObject(feature);
		SerializedProperty s = settings.FindProperty("m_Settings");
		s.FindPropertyRelative("Source").enumValueIndex = 0;
		s.FindPropertyRelative("AfterOpaque").boolValue = true;
		s.FindPropertyRelative("Intensity").floatValue = 1.2f;
		s.FindPropertyRelative("Radius").floatValue = 0.6f;
		s.FindPropertyRelative("Falloff").floatValue = 200;
		s.FindPropertyRelative("Samples").enumValueIndex = 1;
		settings.ApplyModifiedPropertiesWithoutUndo();

		SerializedObject so = new SerializedObject(renderer);
		SerializedProperty map = so.FindProperty("m_RendererFeatureMap");
		map.arraySize = renderer.rendererFeatures.Count;
		for (int i = 0; i < map.arraySize; i++)
		{
			AssetDatabase.TryGetGUIDAndLocalFileIdentifier(renderer.rendererFeatures[i], out string _, out long local);
			map.GetArrayElementAtIndex(i).longValue = local;
		}
		so.ApplyModifiedPropertiesWithoutUndo();
		EditorUtility.SetDirty(renderer);
		AssetDatabase.SaveAssets();
		return "SSAO added";
	}
}
