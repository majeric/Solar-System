using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// Makes the spike's pipeline asset with the built-in Ultra level's settings: Forward+, SRP Batcher, GPU Resident
/// Drawer, two cascades to 90 m, 2x MSAA, the depth copied after the opaques. Run it once: SpikeUrpSetup.Make()
public static class SpikeUrpSetup
{
	private const string Folder = "Assets/Rendering/URP/";

	public static string Make()
	{
		UniversalRendererData renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
		renderer.renderingMode = RenderingMode.ForwardPlus;
		renderer.depthPrimingMode = DepthPrimingMode.Disabled;
		renderer.copyDepthMode = CopyDepthMode.AfterOpaques;
		AssetDatabase.CreateAsset(renderer, Folder + "Heliopause Renderer.asset");
		CameraSplitFeature feature = ScriptableObject.CreateInstance<CameraSplitFeature>();
		feature.name = "Camera Split";
		AssetDatabase.AddObjectToAsset(feature, renderer);
		renderer.rendererFeatures.Add(feature);
		SerializedObject so = new SerializedObject(renderer);
		SerializedProperty map = so.FindProperty("m_RendererFeatureMap");
		map.arraySize = 1;
		AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out string _, out long local);
		map.GetArrayElementAtIndex(0).longValue = local;
		so.ApplyModifiedPropertiesWithoutUndo();
		EditorUtility.SetDirty(renderer);

		UniversalRenderPipelineAsset asset = UniversalRenderPipelineAsset.Create(renderer);
		AssetDatabase.CreateAsset(asset, Folder + "Heliopause URP.asset");
		asset.supportsCameraDepthTexture = true;
		asset.supportsCameraOpaqueTexture = false;
		asset.supportsHDR = true;
		asset.msaaSampleCount = 2;
		asset.shadowDistance = 90;
		asset.shadowCascadeCount = 2;
		asset.useSRPBatcher = true;
		asset.gpuResidentDrawerMode = GPUResidentDrawerMode.InstancedDrawing;
		SerializedObject a = new SerializedObject(asset);
		a.FindProperty("m_MainLightShadowmapResolution").intValue = 2048;
		a.FindProperty("m_AdditionalLightsRenderingMode").intValue = (int)LightRenderingMode.PerPixel;
		a.FindProperty("m_AdditionalLightShadowsSupported").boolValue = false;
		a.FindProperty("m_SoftShadowsSupported").boolValue = true;
		a.ApplyModifiedPropertiesWithoutUndo();
		EditorUtility.SetDirty(asset);
		AssetDatabase.SaveAssets();

		GraphicsSettings.defaultRenderPipeline = asset;
		int level = QualitySettings.GetQualityLevel();
		for (int i = 0; i < QualitySettings.names.Length; i++)
		{
			QualitySettings.SetQualityLevel(i, false);
			QualitySettings.renderPipeline = asset;
		}
		QualitySettings.SetQualityLevel(level, false);
		AssetDatabase.SaveAssets();
		return "made " + AssetDatabase.GetAssetPath(asset);
	}
}
