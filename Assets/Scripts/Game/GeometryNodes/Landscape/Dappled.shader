// Geometry Nodes' vertex-coloured meshes, dappled: the URP spike's vertex/fragment port (see the main branch for the notes)
Shader "GeometryNodes/Dappled"
{
	Properties
	{
		[NoScaleOffset] _NoiseTex ("Noise Texture", 2D) = "white" {}
		_NoiseScale ("Noise Scale (per m)", Float) = 0.4
		_NoiseScale2 ("Noise Scale 2 (per m)", Float) = 1.6
		_Dapple ("Noise Dapple", Range(0, 0.6)) = 0.18
		_DotSize ("Circle Cell (m)", Float) = 0.35
		_DotShade ("Circle Shade Shift", Range(0, 0.6)) = 0.14
		_DotHue ("Circle Hue Shift", Range(0, 0.3)) = 0.04
		_DotCover ("Circle Cover", Range(0, 1)) = 0.7
		_Glossiness ("Smoothness", Range(0, 1)) = 0.1
		_GlassGlossiness ("Glass smoothness", Range(0, 1)) = 0.55
		[HideInInspector] _Appear ("Appear", Range(0, 1)) = 1
		[HideInInspector] _LevelFade ("Level fade", Vector) = (0, 0, 0, 0)
		[Toggle] _EdgeFade ("Ragged edge from uv2.x", Float) = 0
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
			float _NoiseScale, _NoiseScale2, _Dapple, _DotSize, _DotShade, _DotHue, _DotCover;
			float _Glossiness, _GlassGlossiness, _Appear, _EdgeFade;
			float4 _LevelFade;
		CBUFFER_END

		#define DAPPLE_PROPERTIES_DECLARED
		#include "Assets/Graphics/Materials/Dapple.cginc"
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
				float3 dapplePos : TEXCOORD2;
				float3 dappleNormal : TEXCOORD3;
				float cover : TEXCOORD4;
				float2 level : TEXCOORD5;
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
				float scale = length(float3(UNITY_MATRIX_M._m00, UNITY_MATRIX_M._m10, UNITY_MATRIX_M._m20));
				o.dapplePos = v.positionOS.xyz * scale;
				o.dappleNormal = v.normalOS;
				o.cover = v.uv1.x;
				return o;
			}

			half4 frag(Varyings i) : SV_Target
			{
				UNITY_SETUP_INSTANCE_ID(i);
				AppearClip(InstanceAppear(_Appear), i.positionCS);
				LevelClip(i.level, i.positionCS);
				float3 n = normalize(i.dappleNormal);
				if (_EdgeFade > 0.5 && i.cover < 0.999)
				{
					float noise = DappleTriplanar(i.dapplePos, n, 0.9).g * 0.6 + DappleTriplanar(i.dapplePos, n, 3.1).b * 0.4;
					clip(i.cover - noise);
				}
				float glass = 1 - i.color.a;
				float3 colour = Dapple(i.color.rgb, i.dapplePos, n);
				return UrpLit(i.positionCS, i.positionWS, normalize(i.normalWS), lerp(colour, i.color.rgb, glass), 0, lerp(_Glossiness, _GlassGlossiness, glass), 0, 1, true);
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
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};

			DepthVaryings vert(Attributes v)
			{
				DepthVaryings o;
				UNITY_SETUP_INSTANCE_ID(v);
				UNITY_TRANSFER_INSTANCE_ID(v, o);
				o.level = LevelKeep(_LevelFade);
				o.positionCS = LevelVertex(o.level, TransformObjectToHClip(v.positionOS.xyz));
				return o;
			}

			half frag(DepthVaryings i) : SV_Target
			{
				UNITY_SETUP_INSTANCE_ID(i);
				AppearClip(InstanceAppear(_Appear), i.positionCS);
				LevelClip(i.level, i.positionCS);
				return i.positionCS.z;
			}
			ENDHLSL
		}
	}

	FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
