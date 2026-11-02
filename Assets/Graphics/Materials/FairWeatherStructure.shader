Shader "FairWeather/Structure"
{
	// Fair Weather's generated structures and buildings: colour from the vertices, lit like everything else (the URP
	// spike's vertex/fragment port). The vertex alpha marks glass (alpha 0; plain surfaces are alpha 1): glossier, and
	// lit from within at night. Night is local: the ring's far side has its own day, so each point works out whether
	// its own sky has the sun in it (from _FairWeatherCentre, _FairWeatherAxis and _FairWeatherToSun, set each frame
	// by FairWeatherTown). Each window's own share of light comes from its uv.x, so not every window is lit.
	Properties
	{
		_Glossiness ("Smoothness", Range(0, 1)) = 0.1
		_GlassGlossiness ("Glass smoothness", Range(0, 1)) = 0.55
		_WindowLight ("Window light", Color) = (1.0, 0.78, 0.45, 1)
		_WindowStrength ("Window light strength", Range(0, 4)) = 1.4
		_LitShare ("Share of windows lit at night", Range(0, 1)) = 0.55
	}
	SubShader
	{
		Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }

		HLSLINCLUDE
		#pragma target 4.5
		#pragma multi_compile_instancing
		#include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
		#include "Assets/Rendering/URP/UrpVertexColour.hlsl"
		#include "Assets/Graphics/Materials/FairWeatherBounce.cginc"

		CBUFFER_START(UnityPerMaterial)
			float _Glossiness, _GlassGlossiness, _WindowStrength, _LitShare;
			float4 _WindowLight;
		CBUFFER_END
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
				float4 color : COLOR;
				float2 uv : TEXCOORD2;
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
				o.uv = v.uv0;
				return o;
			}

			half4 frag(Varyings i) : SV_Target
			{
				UNITY_SETUP_INSTANCE_ID(i);
				float glass = 1 - i.color.a;
				float3 normalWS = normalize(i.normalWS);
				// Each building has its own light (uv.y): warm yellow, amber, white or a cool blue; each window its own
				// chance of being lit (uv.x, under a half: the grammar folds the building's share of lit windows into it)
				float3 light = i.uv.y < 0.25 ? _WindowLight.rgb : i.uv.y < 0.5 ? float3(1.0, 0.62, 0.30)
					: i.uv.y < 0.75 ? float3(1.0, 0.96, 0.88) : float3(0.62, 0.80, 1.0);
				float on = step(i.uv.x, 0.5) * glass * FairWeatherNight(i.positionWS);
				float3 emission = light * _WindowStrength * on + FairWeatherBounceLight(i.positionWS, normalWS, i.color.rgb);
				return UrpLit(i.positionCS, i.positionWS, normalWS, i.color.rgb, 0, lerp(_Glossiness, _GlassGlossiness, glass), emission, 1, true);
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

			half frag(float4 p : SV_POSITION) : SV_Target
			{
				return p.z;
			}
			ENDHLSL
		}
	}
	FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
