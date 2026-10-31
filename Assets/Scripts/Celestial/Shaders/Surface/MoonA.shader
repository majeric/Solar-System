Shader "Celestial/MoonA"
{
	Properties
	{
		// Set from code (the body's Shading). Declared so a shader reload keeps them: a material drops any value its
		// shader doesn't declare, which left every planet's heights at 0 (all steep rock, banded like a contour map)
		[HideInInspector] heightMinMax ("Height min and max", Vector) = (0, 1, 0, 0)
		[HideInInspector] bodyScale ("Body scale", Float) = 1
		[HideInInspector] _AvgBiomeNoiseDst ("Average biome noise distance", Float) = 0
		[HideInInspector] _PolarIce ("Polar ice", Float) = 0
		[HideInInspector] _IceLatitude ("Ice latitude (sine)", Float) = 1
		[HideInInspector] _SnowLine ("Snow line", Float) = 2
		[HideInInspector] _IceColour ("Ice colour", Color) = (0.92, 0.95, 1, 1)

		[Header(Colours)]
		_PrimaryColA ("Primary A", Color) = (1,1,1,1)
		_SecondaryColA ("Secondary A", Color) = (1,1,1,1)
		_PrimaryColB ("Primary B", Color) = (1,1,1,1)
		_SecondaryColB ("Secondary B", Color) = (1,1,1,1)
		_EjectaCol ("Ejecta Col", Color) = (1,1,1,1)

		_BiomeBlendStrength ("Biome Blend", Float) = 2
		_BiomeWarpStrength("Biome Warp", Float) = 0
		[Toggle()]
      _UseEjecta("Use Ejecta", float) = 1
		_EjectaBrightness("Ejecta Brightness", Float) = 0.1

		[Header(Normals)]
		[NoScaleOffset] _CraterRay ("Crater Ray", 2D) = "white" {}
		[NoScaleOffset] _MainTex ("Albedo (RGB)", 2D) = "white" {}
		[NoScaleOffset] _NormalMapFlat ("Normal Map Flat", 2D) = "bump" {}
		[NoScaleOffset] _NormalMapSteep ("Normal Map Steep", 2D) = "bump" {}
		_NormalMapFlatScale ("Normal Map Flat Scale", Float) = 10
		_NormalMapSteepScale ("Normal Map Steep Scale", Float) = 10
		_MainTexScale ("Main Tex Scale", Float) = 10

		_RandomBiomeValues ("Random Biome Values", Vector) = (0,0,0,0)
		_NormalMapStrength ("Normal Map Strength", Range(0,1)) = 0.3

		[Header(Other)]
		_FresnelCol("Fresnel Colour", Color) = (1,1,1,1)
		_FresnelStrengthNear("Fresnel Strength Min", float) = 2
		_FresnelStrengthFar("Fresnel Strength Max", float) = 5
		_FresnelPow("Fresnel Power", float) = 12

		_SmoothnessA ("Smoothness A", Range(0,1)) = 0.5
		_SmoothnessB ("Smoothness B", Range(0,1)) = 0.5
		_SmoothnessEjecta ("Smoothness Ejecta", Range(0,1)) = 0.5
		_MetallicA ("Metallic A", Range(0,1)) = 0.0
		_MetallicB ("Metallic B", Range(0,1)) = 0.0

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
			float bodyScale, _AvgBiomeNoiseDst;
			float _PolarIce, _IceLatitude, _SnowLine;
			float4 _IceColour;
			float4 _PrimaryColA, _SecondaryColA, _PrimaryColB, _SecondaryColB, _EjectaCol;
			float _BiomeBlendStrength, _BiomeWarpStrength, _UseEjecta, _EjectaBrightness;
			float _NormalMapFlatScale, _NormalMapSteepScale, _MainTexScale;
			float4 _RandomBiomeValues;
			float _NormalMapStrength;
			float4 _FresnelCol;
			float _FresnelStrengthNear, _FresnelStrengthFar, _FresnelPow;
			float _SmoothnessA, _SmoothnessB, _SmoothnessEjecta, _MetallicA, _MetallicB;
			float4 _TestParams;
		CBUFFER_END

		sampler2D _MainTex, _CraterRay, _NormalMapFlat, _NormalMapSteep;

		#define POLAR_ICE_PROPERTIES_DECLARED
		#include "../Includes/Math.cginc"
		#include "../Includes/Triplanar.cginc"
		#include "../Includes/FarSunShadow.cginc"
		#include "../Includes/PolarIce.cginc"
		#include "../Includes/MoonASurface.hlsl"

		struct Attributes
		{
			float4 positionOS : POSITION;
			float3 normalOS : NORMAL;
			float4 tangentOS : TANGENT;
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
				float4 tangentWS : TEXCOORD2;
				float3 vertPos : TEXCOORD3;
				float3 normal : TEXCOORD4;
				float4 tangent : TEXCOORD5;
				float4 terrainData : TEXCOORD6;
				float4 craterUV : TEXCOORD7;
				float fresnel : TEXCOORD8;
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};

			Varyings vert(Attributes v)
			{
				Varyings o;
				UNITY_SETUP_INSTANCE_ID(v);
				UNITY_TRANSFER_INSTANCE_ID(v, o);
				o.vertPos = v.positionOS.xyz;
				o.terrainData = v.uv0;
				o.normal = v.normalOS;
				o.tangent = v.tangentOS;
				float craterDst = v.uv0.y;
				float2 craterUV = 0.5 + float2(cos(v.uv0.x), sin(v.uv0.x)) * craterDst;
				o.craterUV = float4(craterUV.xy, craterDst, 0);
				o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
				o.normalWS = TransformObjectToWorldNormal(v.normalOS);
				o.tangentWS = float4(TransformObjectToWorldDir(v.tangentOS.xyz), v.tangentOS.w * GetOddNegativeScale());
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
				MoonAInput input;
				input.vertPos = i.vertPos;
				input.normal = i.normal;
				input.terrainData = i.terrainData;
				input.tangent = i.tangent;
				input.craterUV = i.craterUV;
				input.fresnel = i.fresnel;
				MoonAOutput s = MoonASurface(input);

				// The tangent-space normal into the world, as a surface shader's o.Normal is
				float3 normalWS = normalize(i.normalWS);
				float3 tangentWS = normalize(i.tangentWS.xyz);
				float3 bitangentWS = cross(normalWS, tangentWS) * i.tangentWS.w;
				float3 bumpedWS = normalize(mul(s.normalTS, float3x3(tangentWS, bitangentWS, normalWS)));
				return UrpLit(i.positionCS, i.positionWS, bumpedWS, s.albedo, s.metallic, s.smoothness, 0, 1, false);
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
