Shader "Celestial/Asteroid"
{
	// The belt's rocks, thousands at a time: flat-shaded low-poly stone, each face its own shade (the mesh's vertex
	// colours), each rock its own tint, lit only by the sun from its real direction. Drawn with indirect instanced draws
	// from the buffer the compute shader fills (AsteroidBelt.compute, AsteroidCommon.cginc). The rocks near the ship,
	// made real, use "Celestial/Asteroid Near" instead, which takes every light and casts shadows.
	// Universal pipeline version: the sun's direction is still the shader's own; the pipeline gives only the shadow.
	Properties
	{
	}
	SubShader
	{
		Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

		HLSLINCLUDE
		#pragma target 4.5
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
		#include "AsteroidCommon.cginc"

		struct Attributes
		{
			float4 positionOS : POSITION;
			float3 normalOS : NORMAL;
			float4 colour : COLOR;
		};
		ENDHLSL

		Pass
		{
			Name "ForwardLit"
			Tags { "LightMode" = "UniversalForward" }

			HLSLPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
			#pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
			#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

			struct Varyings
			{
				float4 positionCS : SV_POSITION;
				float3 positionWS : TEXCOORD0;
				float3 normalWS : TEXCOORD1;
				float3 albedo : TEXCOORD2;
			};

			Varyings vert(Attributes v, uint instanceID : SV_InstanceID)
			{
				float3 worldPos, worldNormal, tint;
				AsteroidTransform(v.positionOS.xyz, v.normalOS, instanceID, worldPos, worldNormal, tint);
				Varyings o;
				o.positionCS = TransformWorldToHClip(worldPos);
				o.positionWS = worldPos;
				o.normalWS = worldNormal;
				o.albedo = tint * v.colour.rgb;
				return o;
			}

			half4 frag(Varyings i) : SV_Target
			{
				float3 normal = normalize(i.normalWS);
				// Shadows from the real rocks and the ship fall on the drawn ones (near camera only; the far camera has
				// no shadow map, which leaves the attenuation at 1)
				Light mainLight = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
				return half4(i.albedo * AsteroidSunLight(i.positionWS, normal) * mainLight.shadowAttenuation, 1);
			}
			ENDHLSL
		}

		// Depth only, for the cameras' depth textures: the planet effects read them, so an atmosphere or an ocean stops
		// at a rock in front of it, and the far camera's depth reaches the near camera's effects (CameraSplit). The draws
		// cast no shadows (the belt sets ShadowCastingMode.Off), so there is no shadow caster pass.
		Pass
		{
			Name "DepthOnly"
			Tags { "LightMode" = "DepthOnly" }
			ZWrite On
			ColorMask R

			HLSLPROGRAM
			#pragma vertex vert
			#pragma fragment frag

			float4 vert(Attributes v, uint instanceID : SV_InstanceID) : SV_POSITION
			{
				float3 worldPos, worldNormal, tint;
				AsteroidTransform(v.positionOS.xyz, v.normalOS, instanceID, worldPos, worldNormal, tint);
				return TransformWorldToHClip(worldPos);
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
