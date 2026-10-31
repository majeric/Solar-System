using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// The URP look test's picture settings, made in code so each can be switched in play for a before and after: SSAO (a
/// renderer feature on the renderer asset), tonemapping, a light grade and bloom (a global Volume). Set() takes any mix
public class UrpLook : MonoBehaviour
{
	private static UrpLook _instance;
	private Volume _volume;
	private Tonemapping _tonemapping;
	private ColorAdjustments _adjustments;
	private Bloom _bloom;

	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
	private static void Create()
	{
		if (!GraphicsSettings.currentRenderPipeline)
		{
			return;
		}
		GameObject go = new GameObject("URP Look");
		DontDestroyOnLoad(go);
		_instance = go.AddComponent<UrpLook>();
	}

	private void Awake()
	{
		VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
		_tonemapping = profile.Add<Tonemapping>(true);
		_tonemapping.mode.Override(TonemappingMode.ACES);
		_adjustments = profile.Add<ColorAdjustments>(true);
		_adjustments.postExposure.Override(0.35f);
		_adjustments.contrast.Override(4);
		_adjustments.saturation.Override(6);
		_bloom = profile.Add<Bloom>(true);
		_bloom.threshold.Override(1.05f);
		_bloom.intensity.Override(0.7f);
		_bloom.scatter.Override(0.6f);
		_volume = gameObject.AddComponent<Volume>();
		_volume.isGlobal = true;
		_volume.sharedProfile = profile;
	}

	private void LateUpdate()
	{
		Camera camera = Camera.main;
		if (camera)
		{
			UniversalAdditionalCameraData data = camera.GetUniversalAdditionalCameraData();
			if (!data.renderPostProcessing)
			{
				data.renderPostProcessing = true;
				data.antialiasing = AntialiasingMode.None;
			}
		}
	}

	/// Each on or off, in play
	public static string Set(bool ssao, bool tonemapping, bool bloom)
	{
		foreach (ScriptableRendererFeature feature in Features())
		{
			if (feature.GetType().Name == "ScreenSpaceAmbientOcclusion")
			{
				feature.SetActive(ssao);
			}
		}
		_instance._tonemapping.active = tonemapping;
		_instance._adjustments.active = tonemapping;
		_instance._bloom.active = bloom;
		return $"ssao {ssao}, tonemapping and grade {tonemapping}, bloom {bloom}";
	}

	private static IEnumerable<ScriptableRendererFeature> Features()
	{
		UniversalRenderPipelineAsset asset = (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;
		FieldInfo list = typeof(UniversalRenderPipelineAsset).GetField("m_RendererDataList", BindingFlags.NonPublic | BindingFlags.Instance);
		ScriptableRendererData[] renderers = (ScriptableRendererData[])list.GetValue(asset);
		return renderers[0].rendererFeatures;
	}
}
