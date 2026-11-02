Shader "FairWeather/Instanced"
{
	// Everything Fair Weather's generator scatters (trees, shrubs, props, building parts) is drawn with GPU
	// instancing from per-instance matrices in the habitat's own frame. The habitat spins and orbits (and the
	// floating origin moves it), so rather than rewrite tens of thousands of matrices each frame, the vertex
	// stage carries each vertex on from the habitat's frame into the world with one matrix, _HabitatToWorld.
	// Lit and shadowed like Standard (the URP spike's vertex/fragment port). Colour is the material colour times its
	// texture, times the vertex colour where _UseVertexColour is on (the generated far-away stand-ins are coloured per
	// vertex). Leaves are dappled (Dapple.cginc; Majeric, 2026-10-07: dappling "conveys leaves", and mixes a wood's
	// colours) where _DappleOn is set (LeafDapple sets it on leaf materials), in each instance's own frame, so it stays
	// put on a moving planet or ring; on a vertex-coloured mesh only where the vertex alpha is 1 (bark and stems are 0).
	Properties
	{
		_Color ("Colour", Color) = (1, 1, 1, 1)
		_MainTex ("Albedo", 2D) = "white" {}
		_Glossiness ("Smoothness", Range(0, 1)) = 0.12
		_Occlusion ("Light from the surroundings reaching in (canopies shade themselves)", Range(0, 1)) = 0.4
		_UseVertexColour ("Use vertex colour", Float) = 0
		[Toggle] _DappleOn ("Dapple (leaves)", Float) = 0
		[NoScaleOffset] _NoiseTex ("Dapple noise", 2D) = "grey" {}
		_NoiseScale ("Noise Scale (per m)", Float) = 0.4
		_NoiseScale2 ("Noise Scale 2 (per m)", Float) = 1.6
		_Dapple ("Noise Dapple", Range(0, 0.6)) = 0.18
		_DotSize ("Circle Cell (m)", Float) = 0.45
		_DotShade ("Circle Shade Shift", Range(0, 0.6)) = 0.18
		_DotHue ("Circle Hue Shift", Range(0, 0.3)) = 0.06
		_DotCover ("Circle Cover", Range(0, 1)) = 0.75
		// Level-of-detail cross-fade, set per draw by the scatter (off by default): over _FadeRange (m from the camera)
		// a near draw (_FadeMode 1) dissolves out while the far draw (-1) dissolves in, in complementary dither, and
		// over _FadeEnd everything dissolves out at the edge of the draw distance
		[HideInInspector] _FadeMode ("Fade mode", Float) = 0
		[HideInInspector] _FadeRange ("Fade range", Vector) = (0, 0, 0, 0)
		[HideInInspector] _FadeEnd ("Fade end", Vector) = (0, 0, 0, 0)
	}
	SubShader
	{
		Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }

		HLSLINCLUDE
		#pragma target 4.5
		#pragma multi_compile_instancing
		// Every instance is scaled evenly, so a call holds 1,023 instead of 511 (unity_WorldToObject, which vert reads, still
		// comes, in a buffer of its own)
		#pragma instancing_options assumeuniformscaling
		#include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
		#include "Assets/Rendering/URP/UrpVertexColour.hlsl"
		#include "Assets/Graphics/Materials/FairWeatherBounce.cginc"

		CBUFFER_START(UnityPerMaterial)
			float4 _MainTex_ST;
			float4 _Color;
			float _Glossiness, _Occlusion, _UseVertexColour, _DappleOn;
			float _NoiseScale, _NoiseScale2, _Dapple, _DotSize, _DotShade, _DotHue, _DotCover;
			float _FadeMode;
			float4 _FadeRange, _FadeEnd;
		CBUFFER_END

		// Set for the habitat that owns the draw: not a material property
		float4x4 _HabitatToWorld;

		sampler2D _MainTex;

		#define DAPPLE_PROPERTIES_DECLARED
		#include "Assets/Graphics/Materials/Dapple.cginc"

		// The instance matrix places the vertex in the habitat's frame; take it on into the world
		float3 HabitatToWorldPosition(float3 positionOS)
		{
			float3 habitat = mul(UNITY_MATRIX_M, float4(positionOS, 1)).xyz;
			return mul(_HabitatToWorld, float4(habitat, 1)).xyz;
		}

		// How far the instance itself stands from the camera (its origin, so a whole tree fades as one)
		float InstanceDistance()
		{
			float3 origin = mul(_HabitatToWorld, float4(UNITY_MATRIX_M._m03_m13_m23, 1)).xyz;
			return distance(origin, _WorldSpaceCameraPos);
		}

		// How much of an instance to keep at its distance: 1 whole, 0 gone
		float FadeKeep(float d)
		{
			float keep = 1;
			if (_FadeMode != 0)
			{
				float t = smoothstep(_FadeRange.x, _FadeRange.y, d);
				keep = _FadeMode > 0 ? 1 - t : t;
			}

			if (_FadeEnd.y > 0)
			{
				keep *= 1 - smoothstep(_FadeEnd.x, _FadeEnd.y, d);
			}
			return keep;
		}

		// Interleaved-gradient dither in screen space; the fading-in draw uses its complement, so the near and far
		// meshes share the pixels between them instead of both drawing or neither
		void FadeClip(float distanceToCamera, float4 positionCS)
		{
			float keep = FadeKeep(distanceToCamera);
			if (keep < 0.999)
			{
				float2 pixel = floor(positionCS.xy);
				float dither = frac(52.9829189 * frac(dot(pixel, float2(0.06711056, 0.00583715))));
				if (_FadeMode < 0)
				{
					dither = 1 - dither;
				}
				clip(keep - dither - 0.0001);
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
			#include_with_pragmas "Assets/Rendering/URP/UrpLitKeywords.hlsl"
			#include "Assets/Rendering/URP/UrpLit.hlsl"

			struct Varyings
			{
				float4 positionCS : SV_POSITION;
				float3 positionWS : TEXCOORD0;
				float3 normalWS : TEXCOORD1;
				float4 color : COLOR;
				float2 uv : TEXCOORD2;
				float3 dapplePos : TEXCOORD3;
				float3 dappleNormal : TEXCOORD4;
				float fadeDistance : TEXCOORD5;
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};

			Varyings vert(Attributes v)
			{
				Varyings o;
				UNITY_SETUP_INSTANCE_ID(v);
				UNITY_TRANSFER_INSTANCE_ID(v, o);
				o.fadeDistance = InstanceDistance();
				// The dapple's frame: the instance's own, in metres, shifted per instance (the habitat-frame position would
				// lose its centimetres a planet's radius out), read before the vertex is carried into the moving world
				float3 instanceOrigin = UNITY_MATRIX_M._m03_m13_m23;
				o.dapplePos = mul((float3x3)UNITY_MATRIX_M, v.positionOS.xyz) + frac(instanceOrigin / 97) * 97;
				float3 habitatNormal = mul((float3x3)UNITY_MATRIX_M, v.normalOS);
				o.dappleNormal = habitatNormal;
				o.normalWS = normalize(mul((float3x3)_HabitatToWorld, habitatNormal));
				o.positionWS = HabitatToWorldPosition(v.positionOS.xyz);
				o.positionCS = TransformWorldToHClip(o.positionWS);
				o.color = v.color;
				o.uv = TRANSFORM_TEX(v.uv0, _MainTex);
				return o;
			}

			half4 frag(Varyings i) : SV_Target
			{
				UNITY_SETUP_INSTANCE_ID(i);
				FadeClip(i.fadeDistance, i.positionCS);
				float4 c = tex2D(_MainTex, i.uv) * _Color;
				c.rgb *= lerp(1, i.color.rgb, _UseVertexColour);
				float leaf = _DappleOn * lerp(1, i.color.a, _UseVertexColour);
				if (leaf > 0.5)
				{
					c.rgb = Dapple(c.rgb, i.dapplePos, normalize(i.dappleNormal));
				}
				float3 normalWS = normalize(i.normalWS);
				float3 emission = FairWeatherBounceLight(i.positionWS, normalWS, c.rgb) * _Occlusion;
				return UrpLit(i.positionCS, i.positionWS, normalWS, c.rgb, 0, _Glossiness, emission, 1, true);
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
				float3 positionWS = HabitatToWorldPosition(v.positionOS.xyz);
				float3 normalWS = normalize(mul((float3x3)_HabitatToWorld, mul((float3x3)UNITY_MATRIX_M, v.normalOS)));
				#if _CASTING_PUNCTUAL_LIGHT_SHADOW
				float3 lightDirection = normalize(_LightPosition - positionWS);
				#else
				float3 lightDirection = _LightDirection;
				#endif
				return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirection)));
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
				float fadeDistance : TEXCOORD0;
				UNITY_VERTEX_INPUT_INSTANCE_ID
			};

			DepthVaryings vert(Attributes v)
			{
				DepthVaryings o;
				UNITY_SETUP_INSTANCE_ID(v);
				UNITY_TRANSFER_INSTANCE_ID(v, o);
				o.fadeDistance = InstanceDistance();
				o.positionCS = TransformWorldToHClip(HabitatToWorldPosition(v.positionOS.xyz));
				return o;
			}

			half frag(DepthVaryings i) : SV_Target
			{
				UNITY_SETUP_INSTANCE_ID(i);
				FadeClip(i.fadeDistance, i.positionCS);
				return i.positionCS.z;
			}
			ENDHLSL
		}
	}
	FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
