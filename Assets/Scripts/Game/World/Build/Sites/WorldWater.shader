Shader "HumbleAbode/World Water"
{
	// The planet's rivers and lakes as meshes (URP spike's vertex/fragment port): lit like everything else, glossy, a
	// little see-through with soft edges (vertex alpha), and slow stripes running down the flow
	Properties
	{
		_Deep ("Deep colour", Color) = (0.10, 0.33, 0.45, 1)
		_Shallow ("Shallow colour", Color) = (0.32, 0.62, 0.64, 1)
		// What a river or lake can carry (vertex colour green and blue, WaterCharacter; WaterTint in WaterColour.hlsl)
		_SiltDeep ("Silt, deep", Color) = (0.40, 0.31, 0.20, 1)
		_SiltShallow ("Silt, shallow", Color) = (0.62, 0.52, 0.36, 1)
		_PeatDeep ("Peat, deep", Color) = (0.16, 0.09, 0.05, 1)
		_PeatShallow ("Peat, shallow", Color) = (0.50, 0.33, 0.16, 1)
		_MilkDeep ("Glacial milk, deep", Color) = (0.36, 0.70, 0.72, 1)
		_MilkShallow ("Glacial milk, shallow", Color) = (0.62, 0.86, 0.82, 1)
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
			#include "Assets/Scripts/Celestial/Shaders/Includes/WaterColour.hlsl"

			CBUFFER_START(UnityPerMaterial)
				float4 _Deep, _Shallow, _SiltDeep, _SiltShallow, _PeatDeep, _PeatShallow, _MilkDeep, _MilkShallow;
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
				float2 carried = i.color.gb;
				float3 shallow = WaterTint(carried, _Shallow.rgb, _SiltShallow.rgb, _PeatShallow.rgb, _MilkShallow.rgb);
				float3 deep = WaterTint(carried, _Deep.rgb, _SiltDeep.rgb, _PeatDeep.rgb, _MilkDeep.rgb);
				float3 albedo = lerp(shallow, deep, depth) * (0.97 + 0.03 * ripple);
				float alpha = WaterTintAlpha(carried, saturate(i.color.a)) * _Appear;
				return UrpLit(i.positionCS, i.positionWS, normalize(i.normalWS), albedo, 0, _Glossiness - 0.05 * ripple, 0, alpha, true);
			}
			ENDHLSL
		}
	}
	FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
