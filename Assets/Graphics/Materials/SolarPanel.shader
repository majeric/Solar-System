Shader "FairWeather/Solar Panel"
{
	// Fair Weather's photovoltaic petals: Unity's PBR lighting, with the sun's reflection capped. Unity's sun is
	// a directional light with no size, so a glossy surface's highlight has no upper limit: seen from far off, the
	// array became a pixel far brighter than the sun, and the bloom spread it into a blob bigger than the sun's own
	// glow. A real mirror's glint is an image of the sun (never larger than the sun's disc) and glass reflects only a
	// little of it, so here the light leaving the panel is capped at a fraction of the sun disc's own brightness
	// (SunSurface.shader, _Intensity 1.35). Physically about 0.04 for glass; the game's sun is far dimmer than a
	// real one relative to the sky, so a larger fraction keeps the glint visible as a bright point.
	// The URP spike's vertex/fragment port: the cap is applied to UrpLit's whole result, as the surface shader did.
	Properties
	{
		_Color ("Colour", Color) = (1, 1, 1, 1)
		_MainTex ("Albedo", 2D) = "white" {}
		_Glossiness ("Smoothness", Range(0, 1)) = 0.55
		_Metallic ("Metallic", Range(0, 1)) = 0.2
		_MaxRadiance ("Brightest the panel can look (HDR; the sun's disc is about 1.35)", Float) = 0.7
	}
	SubShader
	{
		Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
		LOD 200

		HLSLINCLUDE
		#pragma target 4.5
		#pragma multi_compile_instancing
		#include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

		CBUFFER_START(UnityPerMaterial)
			float4 _MainTex_ST;
			float4 _Color;
			float _Glossiness, _Metallic, _MaxRadiance;
		CBUFFER_END

		sampler2D _MainTex;

		struct Attributes
		{
			float4 positionOS : POSITION;
			float3 normalOS : NORMAL;
			float2 uv0 : TEXCOORD0;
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
				o.uv = TRANSFORM_TEX(v.uv0, _MainTex);
				return o;
			}

			half4 frag(Varyings i) : SV_Target
			{
				UNITY_SETUP_INSTANCE_ID(i);
				float4 c = tex2D(_MainTex, i.uv) * _Color;
				half4 lit = UrpLit(i.positionCS, i.positionWS, normalize(i.normalWS), c.rgb, _Metallic, _Glossiness, 0, 1, true);
				// Scale the colour down as a whole (not per channel) so a capped glint keeps its hue
				half peak = max(lit.r, max(lit.g, lit.b));
				lit.rgb *= peak > _MaxRadiance ? _MaxRadiance / peak : 1;
				return lit;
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
