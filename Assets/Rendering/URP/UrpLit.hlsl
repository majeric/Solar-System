// A lit pixel in the Universal pipeline from a surface's colour and finish: what a surface shader's Standard lighting did
#ifndef HELIOPAUSE_URP_LIT_INCLUDED
#define HELIOPAUSE_URP_LIT_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

// ambient false: the planets' ground, tuned without the sky light (the surface shaders' noambient)
half4 UrpLit(float4 positionCS, float3 positionWS, float3 normalWS, float3 albedo, float metallic, float smoothness, float3 emission, float alpha, bool ambient)
{
	InputData input = (InputData)0;
	input.positionWS = positionWS;
	input.positionCS = positionCS;
	input.normalWS = normalWS;
	input.viewDirectionWS = GetWorldSpaceNormalizeViewDir(positionWS);
	input.shadowCoord = TransformWorldToShadowCoord(positionWS);
	input.bakedGI = ambient ? SampleSH(normalWS) : half3(0, 0, 0);
	input.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(positionCS);
	input.shadowMask = half4(1, 1, 1, 1);

	SurfaceData surface = (SurfaceData)0;
	surface.albedo = albedo;
	surface.metallic = metallic;
	surface.smoothness = smoothness;
	surface.normalTS = half3(0, 0, 1);
	surface.emission = emission;
	surface.occlusion = 1;
	surface.alpha = alpha;
	return UniversalFragmentPBR(input, surface);
}

// UrpLit with the sun's light taken back out by how much of it a body hides, 0 .. 1: for surfaces that must not show the
// sun past the shadows' reach. Emission none; opaque or premultiplied, as the pass says
half4 UrpLitSunHidden(float4 positionCS, float3 positionWS, float3 normalWS, float3 albedo, float metallic, float smoothness, float alpha, float sunHidden)
{
	half4 lit = UrpLit(positionCS, positionWS, normalWS, albedo, metallic, smoothness, 0, alpha, true);
	if (sunHidden > 0)
	{
		BRDFData brdf;
		half alphaLeft = alpha;
		InitializeBRDFData(albedo, metallic, half3(0, 0, 0), smoothness, alphaLeft, brdf);
		Light sun = GetMainLight(TransformWorldToShadowCoord(positionWS), positionWS, half4(1, 1, 1, 1));
		lit.rgb = max(0, lit.rgb - sunHidden * LightingPhysicallyBased(brdf, sun, normalWS, GetWorldSpaceNormalizeViewDir(positionWS)));
	}
	return lit;
}

#endif
