Shader "HumbleAbode/Structure"
{
	// Buildings and street furniture on a planet: the building grammar's vertex colours (alpha 0 marks glass), the
	// URP spike's vertex/fragment port of the surface shader. See the main branch for the notes.
	Properties
	{
		_Glossiness ("Smoothness", Range(0, 1)) = 0.1
		_GlassGlossiness ("Glass smoothness", Range(0, 1)) = 0.55
		_WindowLight ("Window light", Color) = (1.0, 0.78, 0.45, 1)
		_WindowStrength ("Window light strength", Range(0, 4)) = 1.4
		[HideInInspector] _Appear ("Appear", Range(0, 1)) = 1
		[HideInInspector] _LevelFade ("Level fade", Vector) = (0, 0, 0, 0)
		[HideInInspector] _NearTo ("Drawn to (m, 0 everywhere)", Float) = 0
		[HideInInspector] _PlanetCentre ("Planet centre", Vector) = (0, 0, 0, 0)
		[HideInInspector] _ToSun ("Direction to the sun", Vector) = (0, 0, 0, 0)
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

		CBUFFER_START(UnityPerMaterial)
			float _Glossiness, _GlassGlossiness, _WindowStrength, _Appear, _NearTo;
			float4 _WindowLight, _PlanetCentre, _ToSun, _LevelFade;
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
				float2 level : TEXCOORD3;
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
				o.level = LevelKeep(_LevelFade);
				o.positionCS = LevelVertex(o.level, o.positionCS);
				o.color = v.color;
				o.uv = v.uv0;
				return o;
			}

			float Night(float3 positionWS)
			{
				if (dot(_ToSun.xyz, _ToSun.xyz) < 0.5)
				{
					return 0;
				}
				float3 up = normalize(positionWS - _PlanetCentre.xyz);
				return saturate((0.08 - dot(up, _ToSun.xyz)) * 5);
			}

			half4 frag(Varyings i) : SV_Target
			{
				UNITY_SETUP_INSTANCE_ID(i);
				AppearClip(InstanceAppear(_Appear), i.positionCS);
				LevelClip(i.level, i.positionCS);
				NearClip(_NearTo, i.positionWS, i.positionCS);
				float glass = 1 - i.color.a;
				float3 light = i.uv.y < 0.25 ? _WindowLight.rgb : i.uv.y < 0.5 ? float3(1.0, 0.62, 0.30)
					: i.uv.y < 0.75 ? float3(1.0, 0.96, 0.88) : float3(0.62, 0.80, 1.0);
				float on = step(i.uv.x, 0.5) * glass * Night(i.positionWS);
				return UrpLit(i.positionCS, i.positionWS, normalize(i.normalWS), i.color.rgb, 0, lerp(_Glossiness, _GlassGlossiness, glass), light * _WindowStrength * on, 1, true);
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
				return LevelCast(LevelKeep(_LevelFade), ShadowClipPosition(v.positionOS.xyz, v.normalOS));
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

			struct DepthVaryings
			{
				float4 positionCS : SV_POSITION;
				float2 level : TEXCOORD0;
				float3 positionWS : TEXCOORD1;
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};

			DepthVaryings vert(Attributes v)
			{
				DepthVaryings o;
				UNITY_SETUP_INSTANCE_ID(v);
				UNITY_TRANSFER_INSTANCE_ID(v, o);
				o.level = LevelKeep(_LevelFade);
				o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
				o.positionCS = LevelVertex(o.level, TransformWorldToHClip(o.positionWS));
				return o;
			}

			half frag(DepthVaryings i) : SV_Target
			{
				UNITY_SETUP_INSTANCE_ID(i);
				AppearClip(InstanceAppear(_Appear), i.positionCS);
				LevelClip(i.level, i.positionCS);
				NearClip(_NearTo, i.positionWS, i.positionCS);
				return i.positionCS.z;
			}
			ENDHLSL
		}
	}
	FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
