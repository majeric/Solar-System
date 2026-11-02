using UnityEngine;
using UnityEngine.Rendering;

/// Sets up materials made in code or by a tool for URP/Lit. Built-in Standard's _Mode, _Glossiness and blend keywords
/// mean nothing to URP/Lit, which reads _Surface, _Blend, _Smoothness and _SURFACE_TYPE_TRANSPARENT: set only the old
/// ones and the material stays opaque.
public static class UrpMaterials
{
	private static readonly int AlphaClipId = Shader.PropertyToID("_AlphaClip");
	private static readonly int BlendId = Shader.PropertyToID("_Blend");
	private static readonly int DstBlendId = Shader.PropertyToID("_DstBlend");
	private static readonly int DstBlendAlphaId = Shader.PropertyToID("_DstBlendAlpha");
	private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
	private static readonly int SrcBlendId = Shader.PropertyToID("_SrcBlend");
	private static readonly int SrcBlendAlphaId = Shader.PropertyToID("_SrcBlendAlpha");
	private static readonly int SurfaceId = Shader.PropertyToID("_Surface");
	private static readonly int ZWriteId = Shader.PropertyToID("_ZWrite");

	/// Smoothness under its URP name (Standard called it _Glossiness)
	public static void SetSmoothness(Material material, float smoothness)
	{
		material.SetFloat(SmoothnessId, smoothness);
	}

	/// See-through glass: the base colour's alpha is how much it holds back. Premultiplied keeps reflections and glints
	/// bright while the pane lets the view through (Standard's Transparent mode); plain alpha fades them with it
	/// (Standard's Fade). Casts no shadow and writes no depth, as on the built-in pipeline.
	public static void MakeTransparent(Material material, bool premultiplied = true)
	{
		material.SetFloat(SurfaceId, 1f);
		material.SetFloat(BlendId, premultiplied ? 1f : 0f);
		material.SetFloat(AlphaClipId, 0f);
		material.SetOverrideTag("RenderType", "Transparent");
		material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
		material.DisableKeyword("_ALPHATEST_ON");
		if (premultiplied)
		{
			material.EnableKeyword("_ALPHAPREMULTIPLY_ON");
			material.SetFloat(SrcBlendId, (float)BlendMode.One);
			material.SetFloat(SrcBlendAlphaId, (float)BlendMode.One);
		}
		else
		{
			material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
			material.SetFloat(SrcBlendId, (float)BlendMode.SrcAlpha);
			material.SetFloat(SrcBlendAlphaId, (float)BlendMode.One);
		}

		material.SetFloat(DstBlendId, (float)BlendMode.OneMinusSrcAlpha);
		material.SetFloat(DstBlendAlphaId, (float)BlendMode.OneMinusSrcAlpha);
		material.SetFloat(ZWriteId, 0f);
		material.SetShaderPassEnabled("ShadowCaster", false);
		material.SetShaderPassEnabled("DepthOnly", false);
		material.renderQueue = (int)RenderQueue.Transparent;
	}
}
