Shader "Heliopause/Cat Coat"
{
	// A cat's coat painted in overlapping dapples, like pointillism: the body is filled with soft round dots of
	// random size in 3D, each dot one colour, the later dots overlapping the earlier ones. Which colour a dot takes
	// comes from a coarse field over the body, the coat's pattern: patches (tortoiseshell, calico), tabby stripes
	// round the body, a white belly and socks, darker points at the face, ears, paws and tail. Built from the dots, the
	// pattern reads as fur up close and as the coat from afar, in the same dappled language as the ring's grass.
	// The pattern lives on the cat's rest pose (stored in the mesh's third UV channel by CatCoat.cs), so the markings
	// stay put on the body while it breathes and moves. Rest-pose axes (Quaternius cat): x along the body (head at
	// +x), z up, y across. The maths is in Game/Shaders/CatCoatSurface.hlsl.
	Properties
	{
		_ColourA ("Coat", Color) = (0.86, 0.52, 0.22, 1)
		_ColourB ("Markings", Color) = (0.55, 0.28, 0.10, 1)
		_ColourC ("Third colour (calico)", Color) = (0.12, 0.11, 0.11, 1)
		_White ("White fur", Color) = (0.95, 0.94, 0.91, 1)
		_Centre ("Rest-pose centre", Vector) = (0, 0, 0, 0)
		_Extents ("Rest-pose half size", Vector) = (1, 1, 1, 0)
		_PatchScale ("Patch size (lower: bigger patches)", Float) = 2.2
		_PatchAmount ("Markings share (patches)", Range(0, 1)) = 0
		_ThirdAmount ("Third colour share", Range(0, 1)) = 0
		_Stripes ("Tabby stripes", Range(0, 1)) = 0
		_StripeFrequency ("Stripes along the body", Float) = 7
		_Belly ("White belly and socks", Range(0, 1)) = 0
		_Points ("Dark points", Range(0, 1)) = 0
		_Seed ("Seed", Float) = 0
		_Glossiness ("Smoothness", Range(0, 1)) = 0.15
		[NoScaleOffset] _NoiseTex ("Dappling noise (the terrain's)", 2D) = "grey" {}
		_NoiseScale ("Dapple size (lower: bigger dots)", Float) = 0.35
		_Dapple ("Dappling strength", Range(0, 1.5)) = 1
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
			float4 _ColourA, _ColourB, _ColourC, _White;
			float4 _Centre, _Extents;
			float _PatchScale, _PatchAmount, _ThirdAmount, _Stripes, _StripeFrequency, _Belly, _Points, _Seed;
			float _Glossiness;
			float _NoiseScale, _Dapple;
		CBUFFER_END

		sampler2D _NoiseTex;

		#include "Assets/Scripts/Game/Shaders/CatCoatSurface.hlsl"

		struct Attributes
		{
			float4 positionOS : POSITION;
			float3 normalOS : NORMAL;
			float4 uv2 : TEXCOORD2;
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
			#include "Assets/Rendering/URP/UrpLit.hlsl"

			struct Varyings
			{
				float4 positionCS : SV_POSITION;
				float3 positionWS : TEXCOORD0;
				float3 normalWS : TEXCOORD1;
				float3 rest : TEXCOORD2;
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};

			Varyings vert(Attributes v)
			{
				Varyings o;
				UNITY_SETUP_INSTANCE_ID(v);
				UNITY_TRANSFER_INSTANCE_ID(v, o);
				o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
				o.normalWS = TransformObjectToWorldNormal(v.normalOS);
				o.positionCS = TransformWorldToHClip(o.positionWS);
				// -1..1 across the rest pose's bounds
				o.rest = (v.uv2.xyz - _Centre.xyz) / max(_Extents.xyz, 1e-6);
				return o;
			}

			half4 frag(Varyings i) : SV_Target
			{
				UNITY_SETUP_INSTANCE_ID(i);
				return UrpLit(i.positionCS, i.positionWS, normalize(i.normalWS), CoatColour(i.rest), 0, _Glossiness, 0, 1, true);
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

			half frag(float4 p : SV_POSITION) : SV_Target
			{
				return p.z;
			}
			ENDHLSL
		}
	}
	FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
