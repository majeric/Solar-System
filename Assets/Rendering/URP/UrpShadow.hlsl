// The shadow pass's clip position, as the Universal pipeline's own ShadowCasterPass works it out
#ifndef HELIOPAUSE_URP_SHADOW_INCLUDED
#define HELIOPAUSE_URP_SHADOW_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

float3 _LightDirection;
float3 _LightPosition;

float4 ShadowClipPosition(float3 positionOS, float3 normalOS)
{
	float3 positionWS = TransformObjectToWorld(positionOS);
	float3 normalWS = TransformObjectToWorldNormal(normalOS);
	#if _CASTING_PUNCTUAL_LIGHT_SHADOW
	float3 lightDirection = normalize(_LightPosition - positionWS);
	#else
	float3 lightDirection = _LightDirection;
	#endif
	return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirection)));
}

#endif
