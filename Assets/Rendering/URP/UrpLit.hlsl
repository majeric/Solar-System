// A lit pixel in the Universal pipeline from a surface's colour and finish: what a surface shader's Standard lighting did
#ifndef HELIOPAUSE_URP_LIT_INCLUDED
#define HELIOPAUSE_URP_LIT_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

// LampFalloff's cap on the range it brightens a lamp for (m): keep the two the same
#define LAMP_BRIGHTENED_RANGE 20

// Takes a lamp's light from the pipeline's inverse square, brightened by LampFalloff, to the built-in pipeline's curve,
// 1 / (1 + 25 (distance / range)^2). The inverse square alone runs away close to a lamp
float LampNearFalloff(uint lightIndex, float3 positionWS)
{
	#if USE_STRUCTURED_BUFFER_FOR_LIGHT_DATA
	float4 lightPosition = _AdditionalLightsBuffer[lightIndex].position;
	float oneOverRangeSquared = _AdditionalLightsBuffer[lightIndex].attenuation.x;
	#else
	float4 lightPosition = _AdditionalLightsPosition[lightIndex];
	float oneOverRangeSquared = _AdditionalLightsAttenuation[lightIndex].x;
	#endif
	if (lightPosition.w == 0)
	{
		return 1;
	}
	float3 toLight = lightPosition.xyz - positionWS;
	float distanceSquared = dot(toLight, toLight);
	float brightened = min(1 / oneOverRangeSquared, LAMP_BRIGHTENED_RANGE * LAMP_BRIGHTENED_RANGE) / 25;
	return distanceSquared / (brightened * (1 + 25 * distanceSquared * oneOverRangeSquared));
}

// ambient false: the planets' ground, tuned without the sky light (the surface shaders' noambient).
// The pipeline's UniversalFragmentPBR without the parts these shaders don't use, and lamps through LampNearFalloff
half4 UrpLit(float4 positionCS, float3 positionWS, float3 normalWS, float3 albedo, float metallic, float smoothness, float3 emission, float alpha, bool ambient)
{
	InputData inputData = (InputData)0;
	inputData.positionWS = positionWS;
	inputData.positionCS = positionCS;
	inputData.normalWS = normalWS;
	inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(positionWS);
	inputData.shadowCoord = TransformWorldToShadowCoord(positionWS);
	inputData.bakedGI = ambient ? SampleSH(normalWS) : half3(0, 0, 0);
	inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(positionCS);
	inputData.shadowMask = half4(1, 1, 1, 1);

	SurfaceData surfaceData = (SurfaceData)0;
	surfaceData.albedo = albedo;
	surfaceData.metallic = metallic;
	surfaceData.smoothness = smoothness;
	surfaceData.normalTS = half3(0, 0, 1);
	surfaceData.emission = emission;
	surfaceData.occlusion = 1;
	surfaceData.alpha = alpha;

	BRDFData brdfData;
	InitializeBRDFData(surfaceData, brdfData);
	BRDFData brdfDataClearCoat = CreateClearCoatBRDFData(surfaceData, brdfData);
	half4 shadowMask = CalculateShadowMask(inputData);
	AmbientOcclusionFactor aoFactor = CreateAmbientOcclusionFactor(inputData, surfaceData);
	uint meshRenderingLayers = GetMeshRenderingLayer();
	Light mainLight = GetMainLight(inputData, shadowMask, aoFactor);
	MixRealtimeAndBakedGI(mainLight, inputData.normalWS, inputData.bakedGI);

	LightingData lightingData = CreateLightingData(inputData, surfaceData);
	lightingData.giColor = GlobalIllumination(brdfData, brdfDataClearCoat, surfaceData.clearCoatMask, inputData.bakedGI, aoFactor.indirectAmbientOcclusion,
		inputData.positionWS, inputData.normalWS, inputData.viewDirectionWS, inputData.normalizedScreenSpaceUV);
	if (IsMatchingLightLayer(mainLight.layerMask, meshRenderingLayers))
	{
		lightingData.mainLightColor = LightingPhysicallyBased(brdfData, brdfDataClearCoat, mainLight, inputData.normalWS, inputData.viewDirectionWS, surfaceData.clearCoatMask, false);
	}

	#if defined(_ADDITIONAL_LIGHTS)
	uint pixelLightCount = GetAdditionalLightsCount();

	#if USE_CLUSTER_LIGHT_LOOP
	[loop] for (uint lightIndex = 0; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); lightIndex++)
	{
		CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK

		Light light = GetAdditionalLight(lightIndex, inputData, shadowMask, aoFactor);
		if (IsMatchingLightLayer(light.layerMask, meshRenderingLayers))
		{
			lightingData.additionalLightsColor += LightingPhysicallyBased(brdfData, brdfDataClearCoat, light, inputData.normalWS, inputData.viewDirectionWS, surfaceData.clearCoatMask, false);
		}
	}
	#endif

	LIGHT_LOOP_BEGIN(pixelLightCount)
		Light light = GetAdditionalLight(lightIndex, inputData, shadowMask, aoFactor);
		if (IsMatchingLightLayer(light.layerMask, meshRenderingLayers))
		{
			#if USE_CLUSTER_LIGHT_LOOP
			light.distanceAttenuation *= LampNearFalloff(lightIndex, inputData.positionWS);
			#else
			light.distanceAttenuation *= LampNearFalloff(GetPerObjectLightIndex(lightIndex), inputData.positionWS);
			#endif
			lightingData.additionalLightsColor += LightingPhysicallyBased(brdfData, brdfDataClearCoat, light, inputData.normalWS, inputData.viewDirectionWS, surfaceData.clearCoatMask, false);
		}
	LIGHT_LOOP_END
	#endif

	return CalculateFinalColor(lightingData, surfaceData.alpha);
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
