// A railway bore's lining and track: vertex colours lit by the bore's own lamps and nothing else. The sun is a point
// light with no shadows and the sky's ambient follows the camera, so anything Unity lights shows them straight through
// the hill; this reads the lamps' places from Layout.BoreLamps instead. Universal pipeline version: it takes no light
// from the pipeline at all, so it has no lit keywords.
Shader "Heliopause/Bore Lining"
{
	Properties
	{
		_Strength ("Lamp strength", Range(0, 4)) = 1.6
	}
	SubShader
	{
		Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

		HLSLINCLUDE
		#pragma target 4.5
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
		#include "Assets/Rendering/URP/UrpShadow.hlsl"
		#include "BoreLining.hlsl"

		CBUFFER_START(UnityPerMaterial)
			float _Strength;
		CBUFFER_END

		struct Input
		{
			float4 position : POSITION;
			float3 normal : NORMAL;
			float4 colour : COLOR;
		};
		ENDHLSL

		Pass
		{
			Name "ForwardLit"
			Tags { "LightMode" = "UniversalForward" }

			HLSLPROGRAM
			#pragma vertex Vertex
			#pragma fragment Fragment

			struct Output
			{
				float4 clip : SV_POSITION;
				float3 world : TEXCOORD0;
				float3 normal : TEXCOORD1;
				float4 colour : COLOR;
			};

			Output Vertex(Input input)
			{
				Output output;
				output.world = TransformObjectToWorld(input.position.xyz);
				output.clip = TransformWorldToHClip(output.world);
				output.normal = TransformObjectToWorldNormal(input.normal);
				output.colour = input.colour;
				return output;
			}

			half4 Fragment(Output input) : SV_Target
			{
				float light = BoreLight(input.world, normalize(input.normal));
				return half4(input.colour.rgb * light * _Strength, 1);
			}
			ENDHLSL
		}

		// The bore still casts a shadow, as it did before
		Pass
		{
			Name "ShadowCaster"
			Tags { "LightMode" = "ShadowCaster" }
			ZWrite On
			ColorMask 0

			HLSLPROGRAM
			#pragma vertex DepthVertex
			#pragma fragment DepthFragment
			#pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

			float4 DepthVertex(Input input) : SV_POSITION
			{
				return ShadowClipPosition(input.position.xyz, input.normal);
			}

			half4 DepthFragment() : SV_Target
			{
				return 0;
			}
			ENDHLSL
		}

		// The depth texture: the atmosphere and the sea are drawn over whatever isn't in it
		Pass
		{
			Name "DepthOnly"
			Tags { "LightMode" = "DepthOnly" }
			ZWrite On
			ColorMask R

			HLSLPROGRAM
			#pragma vertex DepthVertex
			#pragma fragment DepthFragment

			float4 DepthVertex(Input input) : SV_POSITION
			{
				return TransformObjectToHClip(input.position.xyz);
			}

			half DepthFragment(float4 position : SV_POSITION) : SV_Target
			{
				return position.z;
			}
			ENDHLSL
		}
	}
	FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
