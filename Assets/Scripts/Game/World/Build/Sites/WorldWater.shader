Shader "HumbleAbode/World Water"
{
	// The planet's rivers and lakes as meshes (URP spike's vertex/fragment port): lit like everything else, glossy, a
	// little see-through with soft edges (vertex alpha), and slow stripes running down the flow
	Properties
	{
		_Deep ("Deep colour", Color) = (0.10, 0.33, 0.45, 1)
		_Shallow ("Shallow colour", Color) = (0.32, 0.62, 0.64, 1)
		_Glossiness ("Smoothness", Range(0, 1)) = 0.78
		_Flow ("Flow speed", Float) = 0.5
		[HideInInspector] _Appear ("Appear", Range(0, 1)) = 1
	}
	SubShader
	{
		Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

		Pass
		{
			Name "ForwardLit"
			Tags { "LightMode" = "UniversalForward" }
			Blend SrcAlpha OneMinusSrcAlpha
			ZWrite Off

			HLSLPROGRAM
			#pragma target 4.5
			#pragma vertex vert
			#pragma fragment frag
			#pragma multi_compile_instancing
			#include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
			#include_with_pragmas "Assets/Rendering/URP/UrpLitKeywords.hlsl"
			#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
			#include "Assets/Rendering/URP/UrpLit.hlsl"

			CBUFFER_START(UnityPerMaterial)
				float4 _Deep, _Shallow;
				float _Glossiness, _Flow, _Appear;
			CBUFFER_END

			struct Attributes
			{
				float4 positionOS : POSITION;
				float3 normalOS : NORMAL;
				float4 color : COLOR;
				float2 uv : TEXCOORD0;
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};

			struct Varyings
			{
				float4 positionCS : SV_POSITION;
				float3 positionWS : TEXCOORD0;
				float3 normalWS : TEXCOORD1;
				float4 color : COLOR;
				float2 flowUV : TEXCOORD2;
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
				o.flowUV = v.uv;
				return o;
			}

			half4 frag(Varyings i) : SV_Target
			{
				UNITY_SETUP_INSTANCE_ID(i);
				float ripple = 0.5 + 0.5 * sin(i.flowUV.y * 6.2831 * 0.5 - _Time.y * _Flow * 6.2831 + sin(i.flowUV.x * 5.0) * 1.2);
				float depth = saturate(i.color.r);
				float3 albedo = lerp(_Shallow.rgb, _Deep.rgb, depth) * (0.97 + 0.03 * ripple);
				return UrpLit(i.positionCS, i.positionWS, normalize(i.normalWS), albedo, 0, _Glossiness - 0.05 * ripple, 0, saturate(i.color.a) * _Appear, true);
			}
			ENDHLSL
		}
	}
	FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
