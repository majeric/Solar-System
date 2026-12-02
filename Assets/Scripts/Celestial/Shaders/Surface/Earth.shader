
Shader "Celestial/Earth"
{
	Properties
	{
		// Set from code (the body's Shading). Declared so a shader reload keeps them: a material drops any value its
		// shader doesn't declare, which left every planet's heights at 0 (all steep rock, banded like a contour map)
		[HideInInspector] heightMinMax ("Height min and max", Vector) = (0, 1, 0, 0)
		[HideInInspector] bodyScale ("Body scale", Float) = 1
		[HideInInspector] oceanLevel ("Ocean level", Float) = 0
		[HideInInspector] _PolarIce ("Polar ice", Float) = 0
		[HideInInspector] _IceLatitude ("Ice latitude (sine)", Float) = 1
		[HideInInspector] _SnowLine ("Snow line", Float) = 2
		[HideInInspector] _IceColour ("Ice colour", Color) = (0.92, 0.95, 1, 1)
		// The world layout's cells whose triangles are folded away (PlanetRenderTiles.HideCells): the fine ground's
		[HideInInspector] _CellHiding ("Cell hiding", Float) = 0
		[HideInInspector] _HiddenCells ("Hidden cells", 2D) = "black" {}
		// The ground's dissolve (GroundFade): when this began to appear (x) and to go (y); 0 for never. The fine ground's
		// pieces are given theirs by their renderers; a tile's cells have theirs in _HiddenCells
		[HideInInspector] _GroundFade ("Ground fade times", Vector) = (0, 0, 0, 0)
		// Where the dual contouring world's ground stands instead (ContourHole.hlsl), set from code; w is 0 for none
		[HideInInspector] _ContourHole ("Contoured ground's place", Vector) = (0, 0, 0, 0)
		// Rivers and lakes painted on the far ground (FarWater.hlsl), set from code (Layout.FarWater): off unless a body's are
		// given. The colours are World Water's, which the real water draws with, and its bed's
		[HideInInspector] _RiverPaint ("River paint", Float) = 0
		[HideInInspector] _RiverRadius ("River radius (m)", Float) = 1
		[HideInInspector] _RiverCells ("River cells", 2D) = "black" {}
		[HideInInspector] _RiverCourse ("River courses", 2D) = "black" {}
		[HideInInspector] _RiverMask ("Water mask", 2D) = "black" {}
		[HideInInspector] _RiverTint ("Water tint", 2D) = "black" {}
		[HideInInspector] _RiverDeep ("River deep", Color) = (0.10, 0.33, 0.45, 1)
		[HideInInspector] _RiverShallow ("River shallow", Color) = (0.32, 0.62, 0.64, 1)
		[HideInInspector] _RiverSiltDeep ("River silt, deep", Color) = (0.40, 0.31, 0.20, 1)
		[HideInInspector] _RiverSiltShallow ("River silt, shallow", Color) = (0.62, 0.52, 0.36, 1)
		[HideInInspector] _RiverPeatDeep ("River peat, deep", Color) = (0.16, 0.09, 0.05, 1)
		[HideInInspector] _RiverPeatShallow ("River peat, shallow", Color) = (0.50, 0.33, 0.16, 1)
		[HideInInspector] _RiverMilkDeep ("River glacial milk, deep", Color) = (0.36, 0.70, 0.72, 1)
		[HideInInspector] _RiverMilkShallow ("River glacial milk, shallow", Color) = (0.62, 0.86, 0.82, 1)
		[HideInInspector] _RiverBed ("River bed", Color) = (0.45, 0.41, 0.36, 1)

		[Header(Flat Terrain)]
		_ShoreLow("Shore Low", Color) = (0,0,0,1)
		_ShoreHigh("Shore High", Color) = (0,0,0,1)
		_FlatLowA("Flat Low A", Color) = (0,0,0,1)
		_FlatHighA("Flat High A", Color) = (0,0,0,1)

		_FlatLowB("Flat Low B", Color) = (0,0,0,1)
		_FlatHighB("Flat High B", Color) = (0,0,0,1)

		_FlatLowC("Flat Low C (dry)", Color) = (0,0,0,1)
		_FlatHighC("Flat High C (dry)", Color) = (0,0,0,1)

		[HideInInspector] _BiomeLatitude ("Biome latitude (sine)", Float) = 0.55
		[HideInInspector] _BiomeBlend ("Biome blend", Float) = 0.25
		[HideInInspector] _BiomeNoise ("Biome noise", Float) = 0.12
		[HideInInspector] _RainBase ("Rain floor", Float) = 0.1
		[HideInInspector] _RainEquatorWidth ("Equator rain width (deg)", Float) = 18
		[HideInInspector] _RainFrontLatitude ("Polar front latitude (deg)", Float) = 58
		[HideInInspector] _RainFrontWidth ("Polar front width (deg)", Float) = 16
		[HideInInspector] _DryStrength ("Dry strength", Float) = 1
		[HideInInspector] _DryNoise ("Dry noise", Float) = 0.1
		[HideInInspector] _CoastMap ("Coast distance field", 2D) = "black" {}
		[HideInInspector] _HasCoastMap ("Has a coast field", Float) = 0
		[HideInInspector] _CoastReach ("Coast reach (m)", Float) = 1500
		[HideInInspector] _CoastDamp ("Coast damp", Float) = 0.6

		_FlatColBlend("Colour Blend", Range(0,3)) = 1.5
		_FlatColBlendNoise("Blend Noise", Range(0,1)) = 0.3
		_DappleFill("Dapple Fill", Range(0,1)) = 0.35
		_ShoreHeight("Shore Height", Range(0,0.2)) = 0.05
		_ShoreBlend("Shore Blend", Range(0,0.2)) = 0.03
		_MaxFlatHeight("Max Flat Height", Range(0,1)) = 0.5

		[Header(Steep Terrain)]
		_SteepLow("Steep Colour Low", Color) = (0,0,0,1)
		_SteepHigh("Steep Colour High", Color) = (0,0,0,1)
		_SteepBands("Steep Bands", Range(1, 20)) = 8
		_SteepBandStrength("Band Strength", Range(-1,1)) = 0.5

		[Header(Flat to Steep Transition)]
		_SteepnessThreshold("Steep Threshold", Range(0,1)) = 0.5
		_FlatToSteepBlend("Flat to Steep Blend", Range(0,0.3)) = 0.1
		_FlatToSteepNoise("Flat to Steep Noise", Range(0,0.2)) = 0.1

		[Header(Snowy Poles)]
		[Toggle()]
      _UseSnowyPoles("Use Poles", float) = 0
		_SnowCol("Snow Colour", Color) = (1,1,1,1)
		_SnowLongitude("Snow Longitude", Range(0,1)) = 0.8
		_SnowBlend("Snow Blend", Range(0, 0.2)) = 0.1
		_SnowSpecular("Snow Specular", Range(0,1)) = 1
		_SnowHighlight("Snow Highlight", Range(1,2)) = 1.2
		_SnowNoiseA("Snow Noise A", Range(0,10)) = 5
		_SnowNoiseB("Snow Noise B", Range(0,10)) = 4

		[Header(Noise)]
		[NoScaleOffset] _NoiseTex ("Noise Texture", 2D) = "white" {}
		_NoiseScale("Noise Scale", Float) = 1
		_NoiseScale2("Noise Scale2", Float) = 1

		[Header(Other)]
		_FresnelCol("Fresnel Colour", Color) = (1,1,1,1)
		_FresnelStrengthNear("Fresnel Strength Min", float) = 2
		_FresnelStrengthFar("Fresnel Strength Max", float) = 5
		_FresnelPow("Fresnel Power", float) = 2
		_Glossiness ("Smoothness", Range(0,1)) = 0.5
		_Metallic ("Metallic", Range(0,1)) = 0.0

	

		_TestParams ("Test Params", Vector) = (0,0,0,0)
	
	}
	SubShader
	{
		Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
		LOD 200

		HLSLINCLUDE
		#pragma target 4.5
		#pragma multi_compile_instancing
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

		CBUFFER_START(UnityPerMaterial)
			float2 heightMinMax;
			float bodyScale, oceanLevel;
			float _PolarIce, _IceLatitude, _SnowLine;
			float4 _IceColour;
			float _CellHiding;
			float4 _GroundFade;
			float4 _ContourHole;
			float4 _HiddenCells_TexelSize, _CoastMap_TexelSize;
			float4 _ShoreLow, _ShoreHigh, _FlatLowA, _FlatHighA, _FlatLowB, _FlatHighB, _FlatLowC, _FlatHighC;
			float _BiomeLatitude, _BiomeBlend, _BiomeNoise;
			float _RainBase, _RainEquatorWidth, _RainFrontLatitude, _RainFrontWidth, _DryStrength, _DryNoise;
			float _HasCoastMap, _CoastReach, _CoastDamp;
			float _FlatColBlend, _FlatColBlendNoise, _DappleFill, _ShoreHeight, _ShoreBlend, _MaxFlatHeight;
			float4 _SteepLow, _SteepHigh;
			float _SteepBands, _SteepBandStrength, _SteepnessThreshold, _FlatToSteepBlend, _FlatToSteepNoise;
			float _UseSnowyPoles;
			float4 _SnowCol;
			float _SnowLongitude, _SnowBlend, _SnowSpecular, _SnowHighlight, _SnowNoiseA, _SnowNoiseB;
			float _NoiseScale, _NoiseScale2;
			float4 _FresnelCol;
			float _FresnelStrengthNear, _FresnelStrengthFar, _FresnelPow, _Glossiness, _Metallic;
			float4 _TestParams;
			float _RiverPaint, _RiverRadius;
			float4 _RiverCells_TexelSize, _RiverCourse_TexelSize, _RiverMask_TexelSize, _RiverTint_TexelSize;
			float4 _RiverDeep, _RiverShallow, _RiverSiltDeep, _RiverSiltShallow, _RiverPeatDeep, _RiverPeatShallow, _RiverMilkDeep, _RiverMilkShallow, _RiverBed;
		CBUFFER_END

		sampler2D _HiddenCells, _CoastMap, _NoiseTex, _RiverCells, _RiverCourse, _RiverMask, _RiverTint;

		#define POLAR_ICE_PROPERTIES_DECLARED
		#include "../Includes/Math.cginc"
		#include "../Includes/Triplanar.cginc"
		#include "../Includes/PolarIce.cginc"
		#include "../Includes/FarSunShadow.cginc"
		#include "../Includes/EarthSurface.hlsl"
		#include "Assets/Rendering/URP/CropRows.hlsl"
		#include "Assets/Rendering/URP/FarWater.hlsl"

		struct Attributes
		{
			float4 positionOS : POSITION;
			float3 normalOS : NORMAL;
			float4 uv0 : TEXCOORD0;
			float4 uv2 : TEXCOORD2;
			float4 uv3 : TEXCOORD3;
			UNITY_VERTEX_INPUT_INSTANCE_ID
		};

		#include "Assets/Rendering/URP/GroundFade.hlsl"
		#include "Assets/Rendering/URP/ContourHole.hlsl"

		// A vertex's two times for the ground's dissolve. A tile's are its cell's (uv3.x is its cell plus one; 0 for none),
		// which the fine ground takes over and gives back; anything else's are its material's or its renderer's own (the
		// fine ground's pieces)
		float2 FadeTimes(Attributes v)
		{
			float2 times = _GroundFade.xy;
			if (_CellHiding > 0.5 && v.uv3.x > 0.5)
			{
				float c = v.uv3.x - 1;
				float width = _HiddenCells_TexelSize.z;
				float row = floor((c + 0.5) / width);
				float2 uv = (float2(c - row * width, row) + 0.5) * _HiddenCells_TexelSize.xy;
				times = tex2Dlod(_HiddenCells, float4(uv, 0, 0)).rg;
			}
			return times;
		}

		// A vertex of ground that has wholly gone moves to the centre: its triangles, whose corners all have the same
		// times, fold to nothing and are not drawn
		float4 FoldedPosition(Attributes v, float2 times)
		{
			return GroundFadeGone(times) ? float4(0, 0, 0, 1) : v.positionOS;
		}
		ENDHLSL

		Pass
		{
			Name "ForwardLit"
			Tags { "LightMode" = "UniversalForward" }

			HLSLPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#pragma multi_compile_local_vertex __ FINE_GROUND_CROPS
			#define _ENVIRONMENTREFLECTIONS_OFF
			#include_with_pragmas "Assets/Rendering/URP/UrpLitKeywords.hlsl"
			#include "Assets/Rendering/URP/UrpLit.hlsl"

			struct Varyings
			{
				float4 positionCS : SV_POSITION;
				float3 positionWS : TEXCOORD0;
				float3 normalWS : TEXCOORD1;
				float3 vertPos : TEXCOORD2;
				float3 normal : TEXCOORD3;
				float4 terrainData : TEXCOORD4;
				float fresnel : TEXCOORD5;
				float4 crop : TEXCOORD6;
				// (the same at a triangle's three corners: not interpolated, so every pixel gets the very numbers)
				nointerpolation float2 fade : TEXCOORD7;
				// The cell's rivers, for the water painted on the far ground (FarWater): the same at a triangle's three corners
				nointerpolation float4 river : TEXCOORD8;
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};

			Varyings vert(Attributes v)
			{
				Varyings o;
				UNITY_SETUP_INSTANCE_ID(v);
				UNITY_TRANSFER_INSTANCE_ID(v, o);
				o.fade = FadeTimes(v);
				float4 p = FoldedPosition(v, o.fade);
				o.vertPos = p.xyz;
				o.normal = v.normalOS;
				o.terrainData = v.uv0;
				// Only the fine ground has this channel. Read on the tiles and the coarse mesh, which have none, it came out
				// as something other than zero, and the distant ground went lime and magenta
				// The cell whose rivers are painted (FarWater). The planet's tiles carry theirs in uv3 (the same test as
				// FadeTimes makes). Of the fine ground's pieces only the border ring's carry one, in the crops' spare number
				// (nought on a fine cell, one on its fields, a border cell's number and two): a fine cell has the real water
				#ifdef FINE_GROUND_CROPS
				o.crop = v.uv2;
				o.river = FarWaterList(v.uv2.z - 1);
				#else
				o.crop = 0;
				// (a mesh with no cells, the coarse tiles and the far mesh, reads the water's mask by direction instead)
				o.river = _CellHiding > 0.5 && v.uv3.x > 0.5 ? FarWaterList(v.uv3.x) : FarWaterAfar();
				#endif
				o.positionWS = TransformObjectToWorld(p.xyz);
				o.normalWS = TransformObjectToWorldNormal(v.normalOS);
				o.positionCS = TransformWorldToHClip(o.positionWS);

				// Fresnel (fade out when close to body)
				float3 bodyWorldCentre = TransformObjectToWorld(float3(0, 0, 0));
				float camRadiiFromSurface = (length(bodyWorldCentre - _WorldSpaceCameraPos.xyz) - bodyScale) / bodyScale;
				float fresnelT = smoothstep(0, 1, camRadiiFromSurface);
				float3 viewDir = normalize(o.positionWS - _WorldSpaceCameraPos.xyz);
				float fresStrength = lerp(_FresnelStrengthNear, _FresnelStrengthFar, fresnelT);
				o.fresnel = saturate(fresStrength * pow(abs(1 + dot(viewDir, o.normalWS)), _FresnelPow));
				return o;
			}

			half4 frag(Varyings i) : SV_Target
			{
				UNITY_SETUP_INSTANCE_ID(i);
				GroundFadeClip(i.fade, i.positionCS);
				ContourHoleClipInside(_ContourHole, i.vertPos);
				EarthInput input;
				input.vertPos = i.vertPos;
				input.normal = i.normal;
				input.terrainData = i.terrainData;
				input.fresnel = i.fresnel;
				EarthOutput s = EarthSurface(input);
				float3 albedo = CropRows(s.albedo, i.crop, s.noise, s.noise2);
				float3 normal = normalize(i.normalWS);
				float smoothness = s.smoothness;
				// A river past the fine ground: its water painted in the channel. Lit as the real water is, level (the planet's
				// own up, not the channel's banks) and glossy, so the two agree where one hands over to the other
				float3 water;
				float waterAlpha;
				float wet = FarWater(i.vertPos, i.river, water, waterAlpha);
				if (wet > 0)
				{
					albedo = lerp(albedo, water, wet);
					float3 up = TransformObjectToWorldDir(i.vertPos * rsqrt(max(dot(i.vertPos, i.vertPos), 1e-12)));
					normal = normalize(lerp(normal, up, wet));
					smoothness = lerp(smoothness, FAR_WATER_GLOSS, wet * waterAlpha);
				}
				half4 lit = UrpLit(i.positionCS, i.positionWS, normal, albedo, s.metallic, smoothness, 0, 1, false);
				if (wet > 0)
				{
					// The ground is lit without the sky's light (ambient false); the real water has it, so the painted water
					// takes the same real term, by the water's share of the pixel
					lit.rgb += SampleSH(normal) * water * (0.96 * wet * waterAlpha);
				}
				return lit;
			}
			ENDHLSL
		}

		Pass
		{
			Name "ShadowCaster"
			Tags { "LightMode" = "ShadowCaster" }
			ZWrite On
			ZTest LEqual
			ColorMask 0

			HLSLPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
			#define UNITY_PASS_SHADOWCASTER
			#include "Assets/Rendering/URP/UrpShadow.hlsl"

			struct ShadowVaryings
			{
				float4 positionCS : SV_POSITION;
				float3 positionOS : TEXCOORD0;
			};

			ShadowVaryings vert(Attributes v)
			{
				UNITY_SETUP_INSTANCE_ID(v);
				// (a shadow is cast by the old ground or the new, changing at the middle of the dissolve)
				float4 p = GroundFadeCasts(FadeTimes(v)) ? v.positionOS : float4(0, 0, 0, 1);
				FoldFarSunShadowCaster(p);
				ShadowVaryings o;
				o.positionCS = ShadowClipPosition(p.xyz, v.normalOS);
				o.positionOS = v.positionOS.xyz;
				return o;
			}

			// (no shadow from the ground the contoured ground stands in place of)
			half4 frag(ShadowVaryings i) : SV_Target
			{
				ContourHoleClipInside(_ContourHole, i.positionOS);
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
				nointerpolation float2 fade : TEXCOORD0;
				float3 positionOS : TEXCOORD1;
			};

			DepthVaryings vert(Attributes v)
			{
				UNITY_SETUP_INSTANCE_ID(v);
				DepthVaryings o;
				o.fade = FadeTimes(v);
				o.positionCS = TransformObjectToHClip(FoldedPosition(v, o.fade).xyz);
				o.positionOS = v.positionOS.xyz;
				return o;
			}

			// (the depth agrees with what is drawn, pixel for pixel)
			half frag(DepthVaryings i) : SV_Target
			{
				GroundFadeClip(i.fade, i.positionCS);
				ContourHoleClipInside(_ContourHole, i.positionOS);
				return i.positionCS.z;
			}
			ENDHLSL
		}
	}
	FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
