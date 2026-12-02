// The dual contouring world's ground: Celestial/Earth's colour (the same maths, EarthSurface.hlsl, and the planet's own
// numbers, copied from its material), and over it the beds of rivers and lakes. A vertex carries how far it is inside
// a bed in metres (uv0.x, negative outside; DualContour.GroundRecipe works it out and the mesher writes it), and where
// that passes nought the ground is drawn as bed instead: browns and greys dappled with pebbles (Majeric, 2026-10-26:
// "Riverbeds should have a different dappled texture. Browns and greys"), the edge broken up by noise. So the bed is the
// ground's own surface and can't lie off it. None of the planet's cell hiding, dissolve or painted far water: this
// ground has no cells and the real water lies over it.
Shader "Celestial/Earth Contoured"
{
	Properties
	{
		// The planet's own (Celestial/Earth), declared so the copy from its material keeps them
		[HideInInspector] heightMinMax ("Height min and max", Vector) = (0, 1, 0, 0)
		[HideInInspector] bodyScale ("Body scale", Float) = 1
		[HideInInspector] oceanLevel ("Ocean level", Float) = 0
		[HideInInspector] _PolarIce ("Polar ice", Float) = 0
		[HideInInspector] _IceLatitude ("Ice latitude (sine)", Float) = 1
		[HideInInspector] _SnowLine ("Snow line", Float) = 2
		[HideInInspector] _IceColour ("Ice colour", Color) = (0.92, 0.95, 1, 1)
		// Where this ground stands in place of the planet's own (ContourHole.hlsl), set from code; w is 0 for none
		[HideInInspector] _ContourHole ("Contoured ground's place", Vector) = (0, 0, 0, 0)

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
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

		CBUFFER_START(UnityPerMaterial)
			float2 heightMinMax;
			float bodyScale, oceanLevel;
			float _PolarIce, _IceLatitude, _SnowLine;
			float4 _IceColour;
			float4 _BedBrown, _BedGrey;
			float4 _ContourHole;
			float _BedRagged, _BedEdge, _BedGloss;
			float4 _WayColour;
			float _WayRagged;
			float _Dapple, _DotSize, _DotShade, _DotHue, _DotCover;
			float4 _CoastMap_TexelSize;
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
		CBUFFER_END

		sampler2D _CoastMap;

		// Each kind of way's surface and each province's kerb stone (GroundShapes.SetWayLooks), the same for every ground
		float4 _ContourWayColours[8];
		float4 _ContourKerbColours[8];
		float _ContourKerbWidth;

		// (the dapple declares the noise texture, which the planet's colour reads too)
		#define DAPPLE_PROPERTIES_DECLARED
		#include "Assets/Graphics/Materials/Dapple.cginc"
		#define POLAR_ICE_PROPERTIES_DECLARED
		#include "Assets/Scripts/Celestial/Shaders/Includes/Math.cginc"
		#include "Assets/Scripts/Celestial/Shaders/Includes/Triplanar.cginc"
		#include "Assets/Scripts/Celestial/Shaders/Includes/PolarIce.cginc"
		#include "Assets/Scripts/Celestial/Shaders/Includes/FarSunShadow.cginc"
		#include "Assets/Scripts/Celestial/Shaders/Includes/EarthSurface.hlsl"
		#include "Assets/Rendering/URP/CropRows.hlsl"
		#include "Assets/Rendering/URP/ContourHole.hlsl"

		struct Attributes
		{
			float4 positionOS : POSITION;
			float3 normalOS : NORMAL;
			float bed : TEXCOORD0;
			// A farmed cell's field at the vertex (FarmPlan.TintAt, by way of GroundRecipe.Field and the mesher); nought off any
			float4 crop : TEXCOORD1;
		};

		// A bed's colour at p (metres from the planet's middle, which doesn't move under the ground) facing n: brown
		// and grey in patches, lightened and deepened by the noise, with a scatter of pebbles over it
		float3 BedColour(float3 p, float3 n)
		{
			float4 patches = DappleTriplanar(p, n, 0.07);
			float4 grain = DappleTriplanar(p, n, 0.45);
			float3 colour = lerp(_BedBrown.rgb, _BedGrey.rgb, smoothstep(0.4, 0.6, patches.r * 0.6 + grain.g * 0.4));
			colour *= 1 + ((patches.b - 0.5) * 2 + (grain.r - 0.5)) * _Dapple;

			float3 a = abs(n);
			float2 plane = (a.y > a.x && a.y > a.z ? p.xz : a.x > a.z ? p.zy : p.xy) / max(_DotSize, 0.01);
			float3 pebble = DappleCircle(plane);
			pebble.z *= 1 - smoothstep(0.35, 0.9, length(fwidth(plane)));
			float3 pebbled = DappleHue(colour * (1 + pebble.x * _DotShade), pebble.y * _DotHue * 6.2832);
			return lerp(colour, saturate(pebbled), pebble.z);
		}
		ENDHLSL

		Pass
		{
			Name "ForwardLit"
			Tags { "LightMode" = "UniversalForward" }

			HLSLPROGRAM
			#pragma vertex vert
			#pragma fragment frag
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
				float bed : TEXCOORD4;
				float fresnel : TEXCOORD5;
				float4 crop : TEXCOORD6;
				// (a way's look is a number, not a measure: between two vertices of different looks it must not pass through the
				// looks between them, which drew a bar of a third way's colour where two met)
				nointerpolation float wayLook : TEXCOORD7;
			};

			Varyings vert(Attributes v)
			{
				Varyings o;
				o.vertPos = v.positionOS.xyz;
				o.normal = v.normalOS;
				o.bed = v.bed;
				o.crop = v.crop;
				o.wayLook = v.crop.z;
				o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
				o.normalWS = TransformObjectToWorldNormal(v.normalOS);
				o.positionCS = TransformWorldToHClip(o.positionWS);

				// Fresnel (fade out when close to body), as the planet's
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
				ContourHoleClipOutside(_ContourHole, i.vertPos);
				EarthInput input;
				input.vertPos = i.vertPos;
				input.normal = i.normal;
				input.terrainData = 0;
				input.fresnel = i.fresnel;
				EarthOutput s = EarthSurface(input);
				// A field, in its crop's colours and rows as the first world's ground draws one (CropRows); a bed and a way go over it
				float3 albedo = CropRows(s.albedo, i.crop, s.noise, s.noise2);
				float smoothness = s.smoothness;

				// The bed, where the vertices say the ground is inside one, its edge moved in and out by the noise
				if (i.bed > -_BedRagged - _BedEdge)
				{
					float3 metres = i.vertPos * bodyScale;
					float3 n = normalize(i.normal);
					float ragged = (DappleTriplanar(metres, n, 0.9).g * 0.6 + DappleTriplanar(metres, n, 3.1).b * 0.4 - 0.5) * 2 * _BedRagged;
					float edge = max(_BedEdge, 0.001);
					float bed = smoothstep(-edge, edge, i.bed + ragged);
					if (bed > 0)
					{
						albedo = lerp(albedo, BedColour(metres, n), bed);
						smoothness = lerp(smoothness, _BedGloss, bed);
					}
				}
				// A way, where the same number says so: clear of any bed it runs under nought, 8 m under at a way's edge and
				// further under the further inside (GroundRecipe.Look). Its edge is neater than a bed's
				if (i.bed < -8 + _WayRagged + _BedEdge)
				{
					float3 metres = i.vertPos * bodyScale;
					float3 n = normalize(i.normal);
					float ragged = (DappleTriplanar(metres, n, 1.3).g - 0.5) * 2 * _WayRagged;
					float edge = max(_BedEdge, 0.001);
					float inside = -8 - i.bed;
					float way = smoothstep(-edge, edge, inside + ragged);
					if (way > 0)
					{
						float4 grain = DappleTriplanar(metres, n, 0.45);
						// The way's own look (GroundShapes.WayLook, in the field's third number): its kind's surface, and a street's
						// kerb, the outermost of it, in its province's stone. A kerb's edges are neat, so the noise leaves them alone
						int look = (int)(i.wayLook + 0.5);
						float3 colour = look > 0 ? _ContourWayColours[look & 7].rgb : _WayColour.rgb;
						// (64: a junction's paving, a street's surface without its kerb, GroundShapes.NoKerb)
						if ((look & 7) == 7 && look < 64)
						{
							float kerbEdge = max(fwidth(inside), 0.02);
							way = smoothstep(-kerbEdge, kerbEdge, inside);
							colour = lerp(_ContourKerbColours[(look >> 3) & 7].rgb, colour, smoothstep(-kerbEdge, kerbEdge, inside - _ContourKerbWidth));
						}
						albedo = lerp(albedo, colour * (1 + (grain.r - 0.5) * _Dapple), way);
						smoothness = lerp(smoothness, _BedGloss, way);
					}
				}
				return UrpLit(i.positionCS, i.positionWS, normalize(i.normalWS), albedo, s.metallic, smoothness, 0, 1, false);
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
				float4 p = v.positionOS;
				FoldFarSunShadowCaster(p);
				ShadowVaryings o;
				o.positionCS = ShadowClipPosition(p.xyz, v.normalOS);
				o.positionOS = v.positionOS.xyz;
				return o;
			}

			// (no shadow from past the circle, where the planet's own ground casts its own)
			half4 frag(ShadowVaryings i) : SV_Target
			{
				ContourHoleClipOutside(_ContourHole, i.positionOS);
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
				ContourHoleClipOutside(_ContourHole, i.positionOS);
				return i.positionCS.z;
			}
			ENDHLSL
		}
	}
	FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
