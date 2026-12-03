// The dual contouring world's ground on Fair Weather: the ring's own colour rules (FairWeather/Terrain's, the maths in
// FairWeatherTerrainSurface.hlsl: two flat greens in broad patches round the ring, lifted by height, pale sand at the water's
// edge, banded rock on the steep faces, in Humble Abode's palette as the ring's own material carries it), worked out per
// pixel from where the pixel lies on the ring's chart (s along, a across, h up from the floor's facet, as RingStrip.FromLocal
// finds them), not from the old floor's painted grids. Over that the ground's dapple, at a metre's scale, and each cell's own
// tint (_CellTints, a texel every 2 m of the floor, made by RingGroundTints from the land use): a patchwork where people live and
// work, all but even in the woods and the wild. Then the fields, beds, ways and kerbs the vertices carry, as on Humble Abode
// (CropRows.hlsl, ContouredGround.hlsl). Lit by the real lights only: no bounce or sky emission.
//   object space: the ring body's own metres, the spin axis +y
//   uv0.x: how far inside a bed (m); uv1: a farmed cell's field and a way's look
// RING_OLD_FLOOR is the variant FairWeatherTerrain's chunks draw with in the dual contouring scenes, past this ground's reach,
// so near and far ground read as one: the same colour, dapple and tints, the chart from the floor's own uv0 (s, a, h), and
// none of its painted colours, paths or crops, nor the beds and ways it doesn't carry
Shader "Celestial/Ring Contoured"
{
	Properties
	{
		[Header(Flat Terrain)]
		_ShoreLow("Shore Low", Color) = (0.98, 1, 0.67, 1)
		_ShoreHigh("Shore High", Color) = (0.95, 0.91, 0.38, 1)
		_FlatLowA("Flat Low A", Color) = (0.79, 0.86, 0, 1)
		_FlatHighA("Flat High A", Color) = (0.19, 0.46, 0, 1)
		_FlatLowB("Flat Low B", Color) = (0.58, 0.86, 0, 1)
		_FlatHighB("Flat High B", Color) = (0.19, 0.46, 0, 1)
		_FlatColBlend("Colour Blend", Range(0,3)) = 1.5
		_FlatColBlendNoise("Blend Noise", Range(0,1)) = 0.3
		_ShoreTop("Shore Top (m above the water)", Float) = 0.6
		_ShoreBlend("Shore Blend (m)", Float) = 0.5
		_MaxFlatHeight("Max Flat Height", Range(0,1)) = 0.52

		[Header(Steep Terrain)]
		_SteepLow("Steep Colour Low", Color) = (0.53, 0.49, 0.19, 1)
		_SteepHigh("Steep Colour High", Color) = (0.15, 0.07, 0, 1)
		_SteepBands("Steep Bands", Range(1, 20)) = 8
		_SteepBandStrength("Band Strength", Range(-1,1)) = 0.5
		_SteepnessThreshold("Steep Threshold", Range(0,1)) = 0.5
		_FlatToSteepBlend("Flat to Steep Blend", Range(0,0.3)) = 0.051
		_FlatToSteepNoise("Flat to Steep Noise", Range(0,0.2)) = 0.026

		[Header(The Ring)]
		_WaterLevel("Water Level (m)", Float) = -1
		_HeightRange("Height Range (m)", Float) = 80
		_GreenLift("Green Lift (m)", Float) = 12
		_BiomeRepeats("Biome Patches round the Ring", Float) = 7
		_Circumference("Circumference (m)", Float) = 9424.778
		// The chart's numbers, set from RingStrip by code: radius (m), facet step (radians)
		[HideInInspector] _RingChart ("Ring chart", Vector) = (1500, 0.06545, 0, 0)
		// Where this ground stands in place of the old floor, set from code (DualContourWorld.HideFloor): from s (m), for so
		// many metres, round a ring this long; w 0 for everywhere
		[HideInInspector] _RingShown ("Contoured ground's place", Vector) = (0, 0, 1, 0)

		[Header(Noise)]
		[NoScaleOffset] _NoiseTex ("Noise Texture", 2D) = "white" {}
		_NoiseRepeats("Noise Repeats round the Ring", Float) = 60
		_NoiseRepeats2("Noise Repeats round the Ring (fine)", Float) = 300
		_NoiseRepeats3("Noise Repeats round the Ring (plants)", Float) = 2000
		_GroundDapple("Ground dapple", Range(0, 0.6)) = 0.16
		_GroundDappleScale("Ground dapple scale (1/m)", Float) = 0.11

		[Header(Cells)]
		// A texel every 2 m of the floor, each its cell's tint as a multiplier halved (0.5 leaves the ground as it is)
		[HideInInspector] _CellTints ("Each cell's tint", 2D) = "grey" {}
		[HideInInspector] _CellTintGrid ("Tints: length, half width, texels along, texels across", Vector) = (1, 1, 1, 1)
		_CellTintStrength ("Cell tint strength", Range(0, 2)) = 1

		[Header(Beds of rivers and lakes)]
		_BedBrown ("Bed brown", Color) = (0.42, 0.34, 0.25, 1)
		_BedGrey ("Bed grey", Color) = (0.45, 0.45, 0.43, 1)
		_BedRagged ("Ragged edge (m)", Range(0, 2)) = 0.6
		_BedEdge ("Edge softness (m)", Range(0.01, 1)) = 0.12
		_BedGloss ("Bed smoothness", Range(0, 1)) = 0.1
		_WayColour ("Way (set from the paths' own colour)", Color) = (0.55, 0.45, 0.33, 1)
		_WayRagged ("Way's ragged edge (m)", Range(0, 1)) = 0.2
		_Dapple ("Bed noise dapple", Range(0, 0.6)) = 0.22
		_DotSize ("Pebble cell (m)", Float) = 0.22
		_DotShade ("Pebble shade shift", Range(0, 0.6)) = 0.22
		_DotHue ("Pebble hue shift", Range(0, 0.3)) = 0.03
		_DotCover ("Pebble cover", Range(0, 1)) = 0.85

		[Header(Painted Ground)]
		_Soil("Soil between the rows", Color) = (0.40, 0.30, 0.20, 1)
		_PathGrey("Path Grey", Color) = (0.66, 0.64, 0.60, 1)
		_PathBrown("Path Brown", Color) = (0.56, 0.45, 0.32, 1)

		[Header(Other)]
		_Glossiness ("Smoothness", Range(0,1)) = 0.05
	}
	SubShader
	{
		Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }

		HLSLINCLUDE
		#pragma target 4.5
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

		CBUFFER_START(UnityPerMaterial)
			float4 _ShoreLow, _ShoreHigh, _FlatLowA, _FlatHighA, _FlatLowB, _FlatHighB;
			float _FlatColBlend, _FlatColBlendNoise, _ShoreTop, _ShoreBlend, _MaxFlatHeight;
			float4 _SteepLow, _SteepHigh;
			float _SteepBands, _SteepBandStrength;
			float _SteepnessThreshold, _FlatToSteepBlend, _FlatToSteepNoise;
			float _WaterLevel, _HeightRange, _GreenLift, _BiomeRepeats, _Circumference;
			float4 _RingChart, _RingShown;
			float _NoiseRepeats, _NoiseRepeats2, _NoiseRepeats3, _GroundDapple, _GroundDappleScale;
			float4 _CellTintGrid;
			float _CellTintStrength;
			float4 _BedBrown, _BedGrey;
			float _BedRagged, _BedEdge, _BedGloss;
			float4 _WayColour;
			float _WayRagged;
			float _NoiseScale, _NoiseScale2, _Dapple, _DotSize, _DotShade, _DotHue, _DotCover;
			float4 _Soil, _PathGrey, _PathBrown;
			float _Glossiness;
			float4 _CropLeaf0, _CropFruit0, _CropRows0;
			float4 _CropLeaf1, _CropFruit1, _CropRows1;
			float4 _CropLeaf2, _CropFruit2, _CropRows2;
			float4 _CropLeaf3, _CropFruit3, _CropRows3;
			float4 _CropLeaf4, _CropFruit4, _CropRows4;
			float4 _CropLeaf5, _CropFruit5, _CropRows5;
			float4 _CropLeaf6, _CropFruit6, _CropRows6;
			float4 _CropLeaf7, _CropFruit7, _CropRows7;
		CBUFFER_END

		sampler2D _CellTints;

		struct Attributes
		{
			float4 positionOS : POSITION;
			float3 normalOS : NORMAL;
			// (x: how far inside a bed; on the old floor, its chart s, a, h)
			float3 uv0 : TEXCOORD0;
			float4 crop : TEXCOORD1;
		};

		// Clips a pixel past the old floor's chunks this ground stands in for, so the two never draw over each other: where
		// the floor shows, this ground doesn't
		void RingShownClip(float3 p)
		{
			if (_RingShown.w > 0.5)
			{
				float theta = atan2(p.z, p.x);
				float s = (theta < 0 ? theta + 6.2831853 : theta) * _RingChart.x;
				float past = s - _RingShown.x;
				past -= floor(past / _RingShown.z) * _RingShown.z;
				clip(_RingShown.y - past);
			}
		}
		ENDHLSL

		Pass
		{
			Name "ForwardLit"
			Tags { "LightMode" = "UniversalForward" }

			HLSLPROGRAM
			#pragma vertex vert
			#pragma fragment frag
			#pragma multi_compile_local __ RING_OLD_FLOOR
			#define _ENVIRONMENTREFLECTIONS_OFF
			#include_with_pragmas "Assets/Rendering/URP/UrpLitKeywords.hlsl"
			#include "Assets/Rendering/URP/UrpLit.hlsl"
			#define DAPPLE_PROPERTIES_DECLARED
			#include "Assets/Graphics/Materials/Dapple.cginc"
			#include "Assets/Scripts/Celestial/Shaders/Includes/Math.cginc"

			// The ring's colour rules ask which way is up and which way the spin axis runs: here they come from the pixel's own
			// place in the body's space, not the town's globals, which this ground has no need of
			static float3 ringUp;
			static float3 ringAxis;
			float3 FairWeatherUp(float3 worldPos)
			{
				return ringUp;
			}
			#define _FairWeatherAxis ringAxis
			#include "Assets/Graphics/Materials/FairWeatherTerrainSurface.hlsl"
			#undef _FairWeatherAxis
			#include "Assets/Rendering/URP/CropRows.hlsl"
			#include "Assets/Scripts/Game/DualContour/Resources/DualContour/ContouredGround.hlsl"

			struct Varyings
			{
				float4 positionCS : SV_POSITION;
				float3 positionWS : TEXCOORD0;
				float3 normalWS : TEXCOORD1;
				float3 vertPos : TEXCOORD2;
				float3 normal : TEXCOORD3;
				float bed : TEXCOORD4;
				float4 crop : TEXCOORD5;
				// (a way's look is a number, not a measure: it must not pass through the looks between two vertices')
				nointerpolation float wayLook : TEXCOORD6;
				float3 chart : TEXCOORD7;
			};

			Varyings vert(Attributes v)
			{
				Varyings o;
				o.vertPos = v.positionOS.xyz;
				o.normal = v.normalOS;
				#ifdef RING_OLD_FLOOR
				o.bed = 0;
				o.crop = 0;
				o.wayLook = 0;
				o.chart = v.uv0;
				#else
				o.bed = v.uv0.x;
				o.crop = v.crop;
				o.wayLook = v.crop.z;
				o.chart = 0;
				#endif
				o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
				o.normalWS = TransformObjectToWorldNormal(v.normalOS);
				o.positionCS = TransformWorldToHClip(o.positionWS);
				return o;
			}

			// Where p (the body's metres) lies on the ring's chart: s along the floor, a across it, h up from its facet
			// (RingStrip.FromLocal)
			float3 RingChart(float3 p)
			{
				float radius = _RingChart.x, step = _RingChart.y;
				float theta = atan2(p.z, p.x);
				theta = theta < 0 ? theta + 6.2831853 : theta;
				float d = theta - (floor(theta / step) + 0.5) * step;
				float facet = radius * cos(step * 0.5) / cos(d);
				return float3(theta * radius, p.y, facet - length(p.xz));
			}

			// The cell's tint at (s, a): a multiplier about 1, drawn back towards 1 by the strength
			float3 CellTint(float2 sa)
			{
				float2 uv = float2(sa.x / _CellTintGrid.x, (sa.y + _CellTintGrid.y) / (2 * _CellTintGrid.y));
				// (texels' middles lie half a texel in from the grid's edges, RingGroundTints, so a cell's edge is soft over a texel)
				float3 tint = tex2Dlod(_CellTints, float4(uv, 0, 0)).rgb * 2;
				return lerp(1, tint, _CellTintStrength);
			}

			half4 frag(Varyings i) : SV_Target
			{
				#ifdef RING_OLD_FLOOR
				float3 chart = i.chart;
				#else
				RingShownClip(i.vertPos);
				float3 chart = RingChart(i.vertPos);
				#endif
				float3 n = normalize(i.normal);
				float theta = chart.x / _RingChart.x;
				ringUp = TransformObjectToWorldDir(-float3(cos(theta), 0, sin(theta)));
				ringAxis = TransformObjectToWorldDir(float3(0, 1, 0));

				TerrainInput input;
				input.color = float4(0, 0, 0, 1);
				input.ring = chart;
				input.kind = 0;
				input.positionWS = i.positionWS;
				input.normalWS = i.normalWS;
				float3 albedo = EarthColour(input);
				// The ground's dapple, at the metre's scale, in the body's own space that doesn't move under it
				float4 dapple = DappleTriplanar(i.vertPos, n, _GroundDappleScale);
				float4 dapple2 = DappleTriplanar(i.vertPos, n, _GroundDappleScale * 4.3);
				albedo *= 1 + ((dapple.b - 0.5) * 2 + (dapple2.r - 0.5)) * _GroundDapple;
				albedo = saturate(albedo * CellTint(chart.xy));

				float smoothness = _Glossiness;
				#ifndef RING_OLD_FLOOR
				// A field in its crop's colours and rows, then a bed and a way over it, as on Humble Abode
				albedo = CropRows(albedo, i.crop, RingNoise(chart.xy, _NoiseRepeats), RingNoise(chart.xy, _NoiseRepeats2));
				ContouredBedAndWay(albedo, smoothness, i.vertPos, n, i.bed, i.wayLook);
				#endif
				return UrpLit(i.positionCS, i.positionWS, normalize(i.normalWS), albedo, 0, smoothness, 0, 1, true);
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
			#include "Assets/Rendering/URP/UrpShadow.hlsl"

			struct ShadowVaryings
			{
				float4 positionCS : SV_POSITION;
				float3 positionOS : TEXCOORD0;
			};

			ShadowVaryings vert(Attributes v)
			{
				ShadowVaryings o;
				o.positionCS = ShadowClipPosition(v.positionOS.xyz, v.normalOS);
				o.positionOS = v.positionOS.xyz;
				return o;
			}

			half4 frag(ShadowVaryings i) : SV_Target
			{
				RingShownClip(i.positionOS);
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
				float3 positionOS : TEXCOORD0;
			};

			DepthVaryings vert(Attributes v)
			{
				DepthVaryings o;
				o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
				o.positionOS = v.positionOS.xyz;
				return o;
			}

			half frag(DepthVaryings i) : SV_Target
			{
				RingShownClip(i.positionOS);
				return i.positionCS.z;
			}
			ENDHLSL
		}
	}
	FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
