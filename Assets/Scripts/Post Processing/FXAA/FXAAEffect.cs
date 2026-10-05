using System;
using UnityEngine;

// Original script by Jasper Flick (Catlike Coding)
// https://catlikecoding.com/unity/tutorials/advanced-rendering/fxaa/
// Minor modifications by Sebastian Lague

[CreateAssetMenu(menuName = "PostProcessing/FXAA")]
public class FXAAEffect : PostProcessingEffect
{
	private static readonly int ContrastThresholdId = Shader.PropertyToID("_ContrastThreshold");
	private static readonly int RelativeThresholdId = Shader.PropertyToID("_RelativeThreshold");
	private static readonly int SubpixelBlendingId = Shader.PropertyToID("_SubpixelBlending");

	private const int luminancePass = 0;
	private const int fxaaPass = 1;

	public enum LuminanceMode
	{
		Alpha,
		Green,
		Calculate
	}

	public LuminanceMode luminanceSource;

	[Range(0.0312f, 0.0833f)] public float contrastThreshold = 0.0312f;

	[Range(0.063f, 0.333f)] public float relativeThreshold = 0.063f;

	[Range(0f, 1f)] public float subpixelBlending = 1f;

	[HideInInspector] public Shader fxaaShader;

	public bool lowQuality;

	public bool gammaBlending;

	[NonSerialized] private Material fxaaMaterial;

	public override void Render(RenderTexture source, RenderTexture destination)
	{
		if (fxaaMaterial == null)
		{
			fxaaMaterial = new Material(fxaaShader);
			fxaaMaterial.hideFlags = HideFlags.HideAndDontSave; //
		}

		fxaaMaterial.SetFloat(ContrastThresholdId, contrastThreshold);
		fxaaMaterial.SetFloat(RelativeThresholdId, relativeThreshold);
		fxaaMaterial.SetFloat(SubpixelBlendingId, subpixelBlending);

		if (lowQuality)
		{
			fxaaMaterial.EnableKeyword("LOW_QUALITY");
		}
		else
		{
			fxaaMaterial.DisableKeyword("LOW_QUALITY");
		}

		if (gammaBlending)
		{
			fxaaMaterial.EnableKeyword("GAMMA_BLENDING");
		}
		else
		{
			fxaaMaterial.DisableKeyword("GAMMA_BLENDING");
		}

		if (luminanceSource == LuminanceMode.Calculate)
		{
			fxaaMaterial.DisableKeyword("LUMINANCE_GREEN");
			var luminanceTex = RenderTexture.GetTemporary(source.width, source.height, 0, source.format);
			Graphics.Blit(source, luminanceTex, fxaaMaterial, luminancePass);
			Graphics.Blit(luminanceTex, destination, fxaaMaterial, fxaaPass);
			RenderTexture.ReleaseTemporary(luminanceTex);
		}
		else
		{
			if (luminanceSource == LuminanceMode.Green)
			{
				fxaaMaterial.EnableKeyword("LUMINANCE_GREEN");
			}
			else
			{
				fxaaMaterial.DisableKeyword("LUMINANCE_GREEN");
			}

			Graphics.Blit(source, destination, fxaaMaterial, fxaaPass);
		}
	}
}