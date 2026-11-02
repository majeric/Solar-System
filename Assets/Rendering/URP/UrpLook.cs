using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// The picture's settings on the Universal pipeline, made in code so each can be switched in play for a before and after.
/// Bloom is on, set to match what BloomEffect did (its asset: threshold 2, intensity 0.21, a small radius). The rest of the
/// URP look test is off, so the picture stays the game's: SSAO (a renderer feature on the renderer asset), ACES tonemapping
/// and a light grade. Set() takes any mix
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
		_tonemapping.active = false;
		_adjustments = profile.Add<ColorAdjustments>(true);
		_adjustments.postExposure.Override(0.35f);
		_adjustments.contrast.Override(4);
		_adjustments.saturation.Override(6);
		_adjustments.active = false;
		_bloom = profile.Add<Bloom>(true);
		_bloom.threshold.Override(2);
		_bloom.intensity.Override(0.21f);
		_bloom.scatter.Override(0.5f);
		_bloom.maxIterations.Override(4);
		_volume = gameObject.AddComponent<Volume>();
		_volume.isGlobal = true;
		_volume.sharedProfile = profile;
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
