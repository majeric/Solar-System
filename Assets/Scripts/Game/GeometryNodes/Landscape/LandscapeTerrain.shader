// The landscape test scene's ground, in Sebastian Lague's dappled look (his Earth shader, Humble Abode's): each place
// has a low and a high colour (from _LowMap and _HighMap, painted from LandscapeMap's biomes over the whole map), and a
// noise texture read in world space at two scales dapples between them; steep ground turns to banded rock. Fields
// draw their rows: alternate strips of the low (soil) and high (crop) colour, along x or z as the map says. The URP
// spike's vertex/fragment port; the colour maths is in LandscapeTerrainSurface.hlsl, with Dapple.cginc's helpers.
Shader "GeometryNodes/Landscape Terrain"
{
	Properties
	{
		[NoScaleOffset] _LowMap ("Low Colours (A: row strength)", 2D) = "white" {}
		[NoScaleOffset] _HighMap ("High Colours (A: field: 0 none, 0.5 rows along z, 1 along x)", 2D) = "white" {}
		_MapSize ("Map Size (m)", Float) = 1000
		[NoScaleOffset] _NoiseTex ("Noise Texture", 2D) = "white" {}
		_NoiseScale ("Noise Scale (per m)", Float) = 0.02
		_NoiseScale2 ("Noise Scale 2 (per m)", Float) = 0.1
		_Dapple ("Dapple Strength", Range(0, 3)) = 1.6
		_RowSpacing ("Row Spacing (m)", Float) = 2.8
		_DotSize ("Circle Cell (m)", Float) = 0.7
		_DotShade ("Circle Shade Shift", Range(0, 0.6)) = 0.12
		_DotHue ("Circle Hue Shift", Range(0, 0.3)) = 0.02
		_DotCover ("Circle Cover", Range(0, 1)) = 0.75
		[Header(Steep Terrain)]
		_SteepLow ("Steep Colour Low", Color) = (0.53, 0.49, 0.19, 1)
		_SteepHigh ("Steep Colour High", Color) = (0.15, 0.07, 0, 1)
		_SteepBands ("Steep Bands", Range(1, 20)) = 8
		_SteepBandStrength ("Band Strength", Range(-1, 1)) = 0.5
		_SteepnessThreshold ("Steep Threshold", Range(0, 1)) = 0.5
		_FlatToSteepBlend ("Flat to Steep Blend", Range(0, 0.3)) = 0.1
		_FlatToSteepNoise ("Flat to Steep Noise", Range(0, 0.2)) = 0.1
		_MinHeight ("Lowest Ground (m)", Float) = -40
		_MaxHeight ("Highest Ground (m)", Float) = 260
		_Glossiness ("Smoothness", Range(0, 1)) = 0.05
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
			float _MapSize;
			float _NoiseScale, _NoiseScale2, _Dapple, _RowSpacing;
			float _DotSize, _DotShade, _DotHue, _DotCover;
			float4 _SteepLow, _SteepHigh;
			float _SteepBands, _SteepBandStrength;
			float _SteepnessThreshold, _FlatToSteepBlend, _FlatToSteepNoise;
			float _MinHeight, _MaxHeight;
			float _Glossiness;
		CBUFFER_END

		sampler2D _LowMap, _HighMap;

		#define DAPPLE_PROPERTIES_DECLARED
		#include "Assets/Graphics/Materials/Dapple.cginc"
		#include "Assets/Scripts/Game/GeometryNodes/Landscape/LandscapeTerrainSurface.hlsl"

		struct Attributes
		{
			float4 positionOS : POSITION;
			float3 normalOS : NORMAL;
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
				return o;
			}

			half4 frag(Varyings i) : SV_Target
			{
				UNITY_SETUP_INSTANCE_ID(i);
				float3 albedo = LandscapeGround(i.positionWS, i.normalWS);
				return UrpLit(i.positionCS, i.positionWS, normalize(i.normalWS), albedo, 0, _Glossiness, 0, 1, true);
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
