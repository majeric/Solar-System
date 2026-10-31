Shader "Celestial/Alien"
{
	Properties
	{
		// Set from code (the body's Shading). Declared so a shader reload keeps them: a material drops any value its
		// shader doesn't declare, which left every planet's heights at 0 (all steep rock, banded like a contour map)
		[HideInInspector] heightMinMax ("Height min and max", Vector) = (0, 1, 0, 0)
		[HideInInspector] bodyScale ("Body scale", Float) = 1
		[HideInInspector] oceanLevel ("Ocean level", Float) = 0
		[HideInInspector] _FlatColA2 ("Flat colour A2", Color) = (0, 0, 0, 1)
		[HideInInspector] _FlatColB2 ("Flat colour B2", Color) = (0, 0, 0, 1)

		[Header(Flat Terrain)]
		_ShoreCol("Shore Colour", Color) = (0,0,0,1)
		_FlatColA("Flat Colour A", Color) = (0,0,0,1)
		_FlatColB("Flat Colour B", Color) = (0,0,0,1)
		_FlatColBlend("Colour Blend", Range(0,3)) = 1.5
		_FlatColBlendNoise("Blend Noise", Range(0,1)) = 0.3
		_ShoreHeight("Shore Height", Range(0,0.2)) = 0.05
		_ShoreBlend("Shore Blend", Range(0,0.2)) = 0.03
		_MaxFlatHeight("Max Flat Height", Range(0,1)) = 0.5

		[Header(Steep Terrain)]
		_SteepColA("Steep Colour A", Color) = (0,0,0,1)
		_SteepColB("Steep Colour B", Color) = (0,0,0,1)
		_SteepBands("Steep Bands", Range(1, 20)) = 8
		_SteepBandStrength("Band Strength", Range(-1,1)) = 0.5

		[Header(Flat to Steep Transition)]
		_SteepnessThreshold("Steep Threshold", Range(0,1)) = 0.5
		_FlatToSteepBlend("Flat to Steep Blend", Range(0,1)) = 0.1
		_FlatToSteepNoise("Flat to Steep Noise", Range(0,1)) = 0.1


		[Header(Noise)]
		[NoScaleOffset] _NoiseTex ("Noise Texture", 2D) = "white" {}
		_NoiseScale("Noise Scale", Float) = 1

		[Header(Other)]
		_FresnelCol("Fresnel Colour", Color) = (1,1,1,1)
		_FresnelStrengthNear("Fresnel Strength Min", float) = 2
		_FresnelStrengthFar("Fresnel Strength Max", float) = 5
		_FresnelPow("Fresnel Power", float) = 2
		_Glossiness ("Smoothness", Range(0,1)) = 0.5
		_GlossinessFlat ("Smoothness Flat", Range(0,1)) = 0.5
		_Metallic ("Metallic", Range(0,1)) = 0.0

		_TestParams ("Test Params", Vector) = (0,0,0,0)
	
	}
	SubShader
	{
		Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
		LOD 200

		HLSLINCLUDE
		#pragma target 4.5
		#pragma multi_compile_instancing
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

		CBUFFER_START(UnityPerMaterial)
			float2 heightMinMax;
			float bodyScale, oceanLevel;
			float4 _FlatColA2, _FlatColB2;
			float4 _ShoreCol, _FlatColA, _FlatColB;
			float _FlatColBlend, _FlatColBlendNoise, _ShoreHeight, _ShoreBlend, _MaxFlatHeight;
			float4 _SteepColA, _SteepColB;
			float _SteepBands, _SteepBandStrength;
			float _SteepnessThreshold, _FlatToSteepBlend, _FlatToSteepNoise;
			float _NoiseScale;
			float4 _FresnelCol;
			float _FresnelStrengthNear, _FresnelStrengthFar, _FresnelPow;
			float _Glossiness, _GlossinessFlat, _Metallic;
			float4 _TestParams;
		CBUFFER_END

		sampler2D _NoiseTex;

		#include "../Includes/Math.cginc"
		#include "../Includes/Triplanar.cginc"
		#include "../Includes/FarSunShadow.cginc"
		#include "../Includes/AlienSurface.hlsl"

		struct Attributes
		{
			float4 positionOS : POSITION;
			float3 normalOS : NORMAL;
			float4 uv0 : TEXCOORD0;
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
			#define _ENVIRONMENTREFLECTIONS_OFF
			#include_with_pragmas "Assets/Rendering/URP/UrpLitKeywords.hlsl"
			#include "Assets/Rendering/URP/UrpLit.hlsl"

			struct Varyings
			{
				float4 positionCS : SV_POSITION;
				float3 positionWS : TEXCOORD0;
				float3 normalWS : TEXCOORD1;
				float3 vertPos : TEXCOORD2;
				float3 normal : TEXCOORD3;
				float4 terrainData : TEXCOORD4;
				float fresnel : TEXCOORD5;
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};

			Varyings vert(Attributes v)
			{
				Varyings o;
				UNITY_SETUP_INSTANCE_ID(v);
				UNITY_TRANSFER_INSTANCE_ID(v, o);
				float4 p = v.positionOS;
				o.vertPos = p.xyz;
				o.normal = v.normalOS;
				o.terrainData = v.uv0;
				o.positionWS = TransformObjectToWorld(p.xyz);
				o.normalWS = TransformObjectToWorldNormal(v.normalOS);
				o.positionCS = TransformWorldToHClip(o.positionWS);

				// Fresnel (fade out when close to body)
				float3 bodyWorldCentre = TransformObjectToWorld(float3(0, 0, 0));
				float camRadiiFromSurface = (length(bodyWorldCentre - _WorldSpaceCameraPos.xyz) - bodyScale) / bodyScale;
				float fresnelT = smoothstep(0, 1, camRadiiFromSurface);
				float3 viewDir = normalize(o.positionWS - _WorldSpaceCameraPos.xyz);
				float fresStrength = lerp(_FresnelStrengthNear, _FresnelStrengthFar, fresnelT);
				o.fresnel = saturate(fresStrength * pow(abs(1 + dot(viewDir, o.normalWS)), _FresnelPow));
				return o;
			}

			half4 frag(Varyings i) : SV_Target
			{
				UNITY_SETUP_INSTANCE_ID(i);
				AlienInput input;
				input.vertPos = i.vertPos;
				input.normal = i.normal;
				input.terrainData = i.terrainData;
				input.fresnel = i.fresnel;
				AlienOutput s = AlienSurface(input);
				return UrpLit(i.positionCS, i.positionWS, normalize(i.normalWS), s.albedo, s.metallic, s.smoothness, 0, 1, false);
			}
			ENDHLSL
		}

		Pass
		{
			Name "ShadowCaster"
			Tags { "LightMode" = "ShadowCaster" }
			ZWrite On
			ZTest LEqual
			ColorMask 0

			HLSLPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
			#define UNITY_PASS_SHADOWCASTER
			#include "Assets/Rendering/URP/UrpShadow.hlsl"

			float4 vert(Attributes v) : SV_POSITION
			{
				UNITY_SETUP_INSTANCE_ID(v);
				float4 p = v.positionOS;
				FoldFarSunShadowCaster(p);
				return ShadowClipPosition(p.xyz, v.normalOS);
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

			half frag(float4 p : SV_POSITION) : SV_Target
			{
				return p.z;
			}
			ENDHLSL
		}
	}
	FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
