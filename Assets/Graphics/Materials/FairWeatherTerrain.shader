Shader "FairWeather/Terrain"
{
	// Fair Weather's generated ground, in the same visual language as Humble Abode's (Sebastian Lague's Celestial/Earth
	// shader, recast in the ring's space). Natural ground is coloured by the Earth rules: two flat greens blended by
	// height and noise, pale sand at the water's edge, banded rock on the steep faces, with Humble Abode's own palette
	// (copied onto the material by FairWeatherTerrain). What people made (paths, plazas, yards, crops, the canal) keeps
	// the generator's painted colour: the vertex colour's alpha says how natural each spot is (1 natural, 0 painted).
	// Paths are dappled brown and grey like the grass; crops grow in rows along their strips, dappled leaves over bare
	// soil with glimpses of the crop itself (orange for pumpkins, red for tomatoes). The URP spike's vertex/fragment
	// port; the colour maths is in FairWeatherTerrainSurface.hlsl.
	//   uv0: ring position s, a and height h, in metres
	//   uv1: path weight, crop weight, crop index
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
		_ShoreTop("Shore Top (m above the water): the floor is only a metre above it, so the beach is the ground below that", Float) = 0.6
		_ShoreBlend("Shore Blend (m)", Float) = 0.5
		_MaxFlatHeight("Max Flat Height", Range(0,1)) = 0.52

		[Header(Steep Terrain)]
		_SteepLow("Steep Colour Low", Color) = (0.53, 0.49, 0.19, 1)
		_SteepHigh("Steep Colour High", Color) = (0.15, 0.07, 0, 1)
		_SteepBands("Steep Bands", Range(1, 20)) = 8
		_SteepBandStrength("Band Strength", Range(-1,1)) = 0.5

		[Header(Flat to Steep Transition)]
		_SteepnessThreshold("Steep Threshold", Range(0,1)) = 0.5
		_FlatToSteepBlend("Flat to Steep Blend", Range(0,0.3)) = 0.051
		_FlatToSteepNoise("Flat to Steep Noise", Range(0,0.2)) = 0.026

		[Header(The Ring)]
		_WaterLevel("Water Level (m)", Float) = -1
		_HeightRange("Height Range (m): from the water to the top of the colour ramp", Float) = 80
		_GreenLift("Green Lift (m): the ring's floor is inland, not coast, so its greens start partway up the ramp", Float) = 12
		_BiomeRepeats("Biome Patches round the Ring", Float) = 7
		_Circumference("Circumference (m)", Float) = 9424.778

		[Header(Noise)]
		[NoScaleOffset] _NoiseTex ("Noise Texture", 2D) = "white" {}
		_NoiseRepeats("Noise Repeats round the Ring", Float) = 60
		_NoiseRepeats2("Noise Repeats round the Ring (fine)", Float) = 300

		[Header(Painted Ground)]
		_Soil("Soil between the rows", Color) = (0.40, 0.30, 0.20, 1)
		_PathGrey("Path Grey", Color) = (0.66, 0.64, 0.60, 1)
		_PathBrown("Path Brown", Color) = (0.56, 0.45, 0.32, 1)
		_NoiseRepeats3("Noise Repeats round the Ring (plants)", Float) = 2000
		_CropLeaf0("Crop 0 Leaf", Color) = (0.4, 0.6, 0.2, 1)
		_CropFruit0("Crop 0 Fruit", Color) = (0.5, 0.7, 0.3, 1)
		_CropRows0("Crop 0 Rows (spacing m, cover, fruit)", Vector) = (1.4, 0.6, 0.3, 0)
		_CropLeaf1("Crop 1 Leaf", Color) = (0.4, 0.6, 0.2, 1)
		_CropFruit1("Crop 1 Fruit", Color) = (0.5, 0.7, 0.3, 1)
		_CropRows1("Crop 1 Rows (spacing m, cover, fruit)", Vector) = (1.4, 0.6, 0.3, 0)
		_CropLeaf2("Crop 2 Leaf", Color) = (0.4, 0.6, 0.2, 1)
		_CropFruit2("Crop 2 Fruit", Color) = (0.5, 0.7, 0.3, 1)
		_CropRows2("Crop 2 Rows (spacing m, cover, fruit)", Vector) = (1.4, 0.6, 0.3, 0)
		_CropLeaf3("Crop 3 Leaf", Color) = (0.4, 0.6, 0.2, 1)
		_CropFruit3("Crop 3 Fruit", Color) = (0.5, 0.7, 0.3, 1)
		_CropRows3("Crop 3 Rows (spacing m, cover, fruit)", Vector) = (1.4, 0.6, 0.3, 0)
		_CropLeaf4("Crop 4 Leaf", Color) = (0.4, 0.6, 0.2, 1)
		_CropFruit4("Crop 4 Fruit", Color) = (0.5, 0.7, 0.3, 1)
		_CropRows4("Crop 4 Rows (spacing m, cover, fruit)", Vector) = (1.4, 0.6, 0.3, 0)
		_CropLeaf5("Crop 5 Leaf", Color) = (0.4, 0.6, 0.2, 1)
		_CropFruit5("Crop 5 Fruit", Color) = (0.5, 0.7, 0.3, 1)
		_CropRows5("Crop 5 Rows (spacing m, cover, fruit)", Vector) = (1.4, 0.6, 0.3, 0)
		_CropLeaf6("Crop 6 Leaf", Color) = (0.4, 0.6, 0.2, 1)
		_CropFruit6("Crop 6 Fruit", Color) = (0.5, 0.7, 0.3, 1)
		_CropRows6("Crop 6 Rows (spacing m, cover, fruit)", Vector) = (1.4, 0.6, 0.3, 0)
		_CropLeaf7("Crop 7 Leaf", Color) = (0.4, 0.6, 0.2, 1)
		_CropFruit7("Crop 7 Fruit", Color) = (0.5, 0.7, 0.3, 1)
		_CropRows7("Crop 7 Rows (spacing m, cover, fruit)", Vector) = (1.4, 0.6, 0.3, 0)

		[Header(Other)]
		_Glossiness ("Smoothness", Range(0,1)) = 0.05
	}
	SubShader
	{
		Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }

		HLSLINCLUDE
		#pragma target 4.5
		#pragma multi_compile_instancing
		#include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

		CBUFFER_START(UnityPerMaterial)
			float4 _ShoreLow, _ShoreHigh, _FlatLowA, _FlatHighA, _FlatLowB, _FlatHighB;
			float _FlatColBlend, _FlatColBlendNoise, _ShoreTop, _ShoreBlend, _MaxFlatHeight;
			float4 _SteepLow, _SteepHigh;
			float _SteepBands, _SteepBandStrength;
			float _SteepnessThreshold, _FlatToSteepBlend, _FlatToSteepNoise;
			float _WaterLevel, _HeightRange, _GreenLift, _BiomeRepeats, _Circumference;
			float _NoiseRepeats, _NoiseRepeats2;
			float _Glossiness;
			float4 _Soil, _PathGrey, _PathBrown;
			float _NoiseRepeats3;
			float4 _CropLeaf0, _CropFruit0, _CropRows0;
			float4 _CropLeaf1, _CropFruit1, _CropRows1;
			float4 _CropLeaf2, _CropFruit2, _CropRows2;
			float4 _CropLeaf3, _CropFruit3, _CropRows3;
			float4 _CropLeaf4, _CropFruit4, _CropRows4;
			float4 _CropLeaf5, _CropFruit5, _CropRows5;
			float4 _CropLeaf6, _CropFruit6, _CropRows6;
			float4 _CropLeaf7, _CropFruit7, _CropRows7;
		CBUFFER_END

		sampler2D _NoiseTex;

		struct Attributes
		{
			float4 positionOS : POSITION;
			float3 normalOS : NORMAL;
			float4 color : COLOR;
			float3 uv0 : TEXCOORD0;
			float3 uv1 : TEXCOORD1;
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
			#include "Assets/Scripts/Celestial/Shaders/Includes/Math.cginc"
			#include "Assets/Graphics/Materials/FairWeatherBounce.cginc"
			#include "Assets/Graphics/Materials/FairWeatherTerrainSurface.hlsl"

			struct Varyings
			{
				float4 positionCS : SV_POSITION;
				float3 positionWS : TEXCOORD0;
				float3 normalWS : TEXCOORD1;
				float4 color : COLOR;
				float3 ring : TEXCOORD2;
				float3 kind : TEXCOORD3;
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
				o.ring = v.uv0;
				o.kind = v.uv1;
				return o;
			}

			half4 frag(Varyings i) : SV_Target
			{
				UNITY_SETUP_INSTANCE_ID(i);
				TerrainInput input;
				input.color = i.color;
				input.ring = i.ring;
				input.kind = i.kind;
				input.positionWS = i.positionWS;
				input.normalWS = i.normalWS;
				float3 albedo = TerrainAlbedo(input);
				float3 normalWS = normalize(i.normalWS);
				// The sky's light and the floor's bounce, as the buildings get, but a third as strong (grass is darker to
				// skylight than white walls, and at full strength it washed out the sunlit fields): ground in shade was near black
				float3 emission = FairWeatherBounceLight(i.positionWS, normalWS, albedo) * 0.35;
				return UrpLit(i.positionCS, i.positionWS, normalWS, albedo, 0, _Glossiness, emission, 1, true);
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
