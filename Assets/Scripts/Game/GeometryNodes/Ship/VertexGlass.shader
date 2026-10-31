Shader "Heliopause/Vertex Glass"
{
	// Glass tinted by its vertex colour: the colour is the tint and its alpha how much light the glass holds back (a
	// graph's Canopy Tint, the shuttle's canopy). Lit and glossy like everything else, so the sun glints on it, and
	// seen through, so the cabin shows from outside and the sky from inside. Both faces of a pane use it (the graph
	// builds the inside as its own, turned faces).
	Properties
	{
		_Glossiness ("Smoothness", Range(0, 1)) = 0.9
	}
	SubShader
	{
		Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "RenderPipeline" = "UniversalPipeline" }

		Pass
		{
			Name "ForwardLit"
			Tags { "LightMode" = "UniversalForward" }
			// Premultiplied alpha: the tint holds light back, the glint is not dimmed with it
			Blend One OneMinusSrcAlpha
			ZWrite Off

			HLSLPROGRAM
			#pragma target 4.5
			#pragma multi_compile_instancing
			#pragma vertex vert
			#pragma fragment frag
			#define _ALPHAPREMULTIPLY_ON 1
			#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
			#include_with_pragmas "Assets/Rendering/URP/UrpLitKeywords.hlsl"
			#include "Assets/Rendering/URP/UrpLit.hlsl"

			CBUFFER_START(UnityPerMaterial)
				float _Glossiness;
			CBUFFER_END

			struct Attributes
			{
				float4 positionOS : POSITION;
				float3 normalOS : NORMAL;
				float4 color : COLOR;
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};

			struct Varyings
			{
				float4 positionCS : SV_POSITION;
				float3 positionWS : TEXCOORD0;
				float3 normalWS : TEXCOORD1;
				float4 color : COLOR;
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
				o.color = v.color;
				return o;
			}

			half4 frag(Varyings i) : SV_Target
			{
				UNITY_SETUP_INSTANCE_ID(i);
				return UrpLit(i.positionCS, i.positionWS, normalize(i.normalWS), i.color.rgb, 0, _Glossiness, 0, i.color.a, true);
			}
			ENDHLSL
		}
	}
	FallBack Off
}
