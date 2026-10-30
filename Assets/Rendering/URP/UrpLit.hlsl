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

#endif
