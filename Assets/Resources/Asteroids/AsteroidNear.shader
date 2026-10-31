Shader "Celestial/Asteroid Near"
{
	// A rock near the ship made real (AsteroidProxy): an ordinary renderer, the same look as the belt's instanced rocks
	// ("Celestial/Asteroid") so the handover doesn't show, but taking every real light (the sun with its shadows, the
	// flashlight, the ship's lights, the companion star's faint red) and casting shadows.
	// Universal pipeline version: one pass for the sun and every other light (Forward+ has no limit on them).
	Properties
	{
		_Tint ("Tint", Color) = (0.46, 0.44, 0.42, 1)
	}
	SubShader
	{
		Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

		HLSLINCLUDE
		#pragma target 4.5
		#pragma multi_compile_instancing
		#define ASTEROID_OBJECT
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

		CBUFFER_START(UnityPerMaterial)
			float4 _Tint;
		CBUFFER_END

		#include "AsteroidCommon.cginc"

		struct Attributes
		{
			float4 positionOS : POSITION;
			float3 normalOS : NORMAL;
			float4 colour : COLOR;
			UNITY_VERTEX_INPUT_INSTANCE_ID
		};
		ENDHLSL

		Pass
		{
			Name "ForwardLit"
			Tags { "LightMode" = "UniversalForward" }

			HLSLPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#include_with_pragmas "Assets/Rendering/URP/UrpLitKeywords.hlsl"
			#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

			struct Varyings
			{
				float4 positionCS : SV_POSITION;
				float3 positionWS : TEXCOORD0;
				float3 normalWS : TEXCOORD1;
				float3 albedo : TEXCOORD2;
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};

			Varyings vert(Attributes v)
			{
				UNITY_SETUP_INSTANCE_ID(v);
				Varyings o;
				UNITY_TRANSFER_INSTANCE_ID(v, o);
				float3 tint;
				AsteroidTransform(v.positionOS.xyz, v.normalOS, 0, o.positionWS, o.normalWS, tint);
				o.positionCS = TransformWorldToHClip(o.positionWS);
				o.albedo = tint * v.colour.rgb;
				return o;
			}

			half4 frag(Varyings i) : SV_Target
			{
				UNITY_SETUP_INSTANCE_ID(i);
				float3 normal = normalize(i.normalWS);

				// The sun as the belt's rocks have it, with the real shadows on it
				Light mainLight = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
				float3 light = AsteroidSunLight(i.positionWS, normal) * mainLight.shadowAttenuation;

				// Every other light, plain diffuse
				#if defined(_ADDITIONAL_LIGHTS)
				InputData inputData = (InputData)0;
				inputData.positionWS = i.positionWS;
				inputData.positionCS = i.positionCS;
				inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
				half4 shadowMask = half4(1, 1, 1, 1);
				uint pixelLightCount = GetAdditionalLightsCount();
				#if USE_CLUSTER_LIGHT_LOOP
				[loop] for (uint directionalIndex = 0; directionalIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); directionalIndex++)
				{
					Light extra = GetAdditionalLight(directionalIndex, i.positionWS, shadowMask);
					light += extra.color * (extra.distanceAttenuation * extra.shadowAttenuation * saturate(dot(normal, extra.direction)));
				}
				#endif
				LIGHT_LOOP_BEGIN(pixelLightCount)
					Light extra = GetAdditionalLight(lightIndex, i.positionWS, shadowMask);
					light += extra.color * (extra.distanceAttenuation * extra.shadowAttenuation * saturate(dot(normal, extra.direction)));
				LIGHT_LOOP_END
				#endif
				return half4(i.albedo * light, 1);
			}
			ENDHLSL
		}

		Pass
		{
			Name "ShadowCaster"
			Tags { "LightMode" = "ShadowCaster" }
			ZWrite On
			ColorMask 0

			HLSLPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
			#include "Assets/Rendering/URP/UrpShadow.hlsl"

			float4 vert(Attributes v) : SV_POSITION
			{
				UNITY_SETUP_INSTANCE_ID(v);
				return ShadowClipPosition(v.positionOS.xyz, v.normalOS);
			}

			half4 frag() : SV_Target
			{
				return 0;
			}
			ENDHLSL
		}

		Pass
		{
			Name "DepthOnly"
			Tags { "LightMode" = "DepthOnly" }
			ZWrite On
			ColorMask R

			HLSLPROGRAM
			#pragma vertex vert
			#pragma fragment frag

			float4 vert(Attributes v) : SV_POSITION
			{
				UNITY_SETUP_INSTANCE_ID(v);
				return TransformObjectToHClip(v.positionOS.xyz);
			}

			half frag(float4 positionCS : SV_POSITION) : SV_Target
			{
				return positionCS.z;
			}
			ENDHLSL
		}
	}
	FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
