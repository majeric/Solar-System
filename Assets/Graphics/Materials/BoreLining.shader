// A railway bore's lining and track: vertex colours lit by the bore's own lamps and nothing else. The sun is a point
// light with no shadows and the sky's ambient follows the camera, so anything Unity lights shows them straight through
// the hill; this reads the lamps' places from Layout.BoreLamps instead.
Shader "Heliopause/Bore Lining"
{
	Properties
	{
		_Strength ("Lamp strength", Range(0, 4)) = 1.6
	}
	SubShader
	{
		Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
		Pass
		{
			CGPROGRAM
			#pragma vertex Vertex
			#pragma fragment Fragment
			#include "UnityCG.cginc"
			#include "BoreLining.hlsl"

			float _Strength;

			struct Input
			{
				float4 position : POSITION;
				float3 normal : NORMAL;
				fixed4 colour : COLOR;
			};

			struct Output
			{
				float4 clip : SV_POSITION;
				float3 world : TEXCOORD0;
				float3 normal : TEXCOORD1;
				fixed4 colour : COLOR;
			};

			Output Vertex(Input input)
			{
				Output output;
				output.clip = UnityObjectToClipPos(input.position);
				output.world = mul(unity_ObjectToWorld, input.position).xyz;
				output.normal = UnityObjectToWorldNormal(input.normal);
				output.colour = input.colour;
				return output;
			}

			fixed4 Fragment(Output input) : SV_Target
			{
				float light = BoreLight(input.world, normalize(input.normal));
				return fixed4(input.colour.rgb * light * _Strength, 1);
			}
			ENDCG
		}
		// The depth pass: the atmosphere and the sea are drawn over whatever isn't in the depth texture
		Pass
		{
			Tags { "LightMode" = "ShadowCaster" }
			CGPROGRAM
			#pragma vertex DepthVertex
			#pragma fragment DepthFragment
			#include "UnityCG.cginc"

			float4 DepthVertex(float4 position : POSITION) : SV_POSITION
			{
				return UnityApplyLinearShadowBias(UnityObjectToClipPos(position));
			}

			fixed4 DepthFragment() : SV_Target
			{
				return 0;
			}
			ENDCG
		}
	}
}
