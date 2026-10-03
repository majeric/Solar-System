Shader "FairWeather/Instanced"
{
	// Everything Fair Weather's generator scatters (trees, shrubs, props, building parts) is drawn with GPU
	// instancing from per-instance matrices in the habitat's own frame. The habitat spins and orbits (and the
	// floating origin moves it), so rather than rewrite tens of thousands of matrices each frame, the vertex
	// stage carries each vertex on from the habitat's frame into the world with one matrix, _HabitatToWorld.
	// Lit and shadowed like Standard. Colour is the material colour times its texture, times the vertex colour
	// where _UseVertexColour is on (the generated far-away stand-ins are coloured per vertex).
	Properties
	{
		_Color ("Colour", Color) = (1, 1, 1, 1)
		_MainTex ("Albedo", 2D) = "white" {}
		_Glossiness ("Smoothness", Range(0, 1)) = 0.12
		_Occlusion ("Light from the surroundings reaching in (canopies shade themselves)", Range(0, 1)) = 0.4
		_UseVertexColour ("Use vertex colour", Float) = 0
		// Level-of-detail cross-fade, set per draw by the scatter (off by default): over _FadeRange (m from the camera)
		// a near draw (_FadeMode 1) dissolves out while the far draw (-1) dissolves in, in complementary dither, and
		// over _FadeEnd everything dissolves out at the edge of the draw distance
		[HideInInspector] _FadeMode ("Fade mode", Float) = 0
		[HideInInspector] _FadeRange ("Fade range", Vector) = (0, 0, 0, 0)
		[HideInInspector] _FadeEnd ("Fade end", Vector) = (0, 0, 0, 0)
	}
	SubShader
	{
		Tags { "RenderType" = "Opaque" }

		CGPROGRAM
		#pragma surface surf Standard fullforwardshadows vertex:vert addshadow
		#pragma multi_compile_instancing
		#pragma target 3.5
		#include "FairWeatherBounce.cginc"

		sampler2D _MainTex;
		fixed4 _Color;
		half _Glossiness, _Occlusion;
		float _UseVertexColour;
		float4x4 _HabitatToWorld;
		float _FadeMode;
		float4 _FadeRange, _FadeEnd;

		struct Input
		{
			float2 uv_MainTex;
			float4 color : COLOR;
			float3 worldPos;
			float3 worldNormal;
			float4 screenPos;
			float fadeDistance;
		};

		void vert(inout appdata_full v, out Input o)
		{
			UNITY_INITIALIZE_OUTPUT(Input, o);
			// How far the instance itself stands from the camera (its origin, so a whole tree fades as one)
			float3 origin = mul(_HabitatToWorld, float4(unity_ObjectToWorld._m03_m13_m23, 1)).xyz;
			o.fadeDistance = distance(origin, _WorldSpaceCameraPos);
			// The instance matrix places the vertex in the habitat's frame; take it on into the world, then back into
			// "object" space, so the standard object-to-clip transform lands it in the right place
			float4 habitat = mul(unity_ObjectToWorld, v.vertex);
			float4 world = mul(_HabitatToWorld, habitat);
			v.vertex = mul(unity_WorldToObject, world);
			float3 habitatNormal = mul((float3x3)unity_ObjectToWorld, v.normal);
			float3 worldNormal = mul((float3x3)_HabitatToWorld, habitatNormal);
			v.normal = normalize(mul((float3x3)unity_WorldToObject, worldNormal));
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

			if (_FadeEnd.y > 0) keep *= 1 - smoothstep(_FadeEnd.x, _FadeEnd.y, d);
			return keep;
		}

		void surf(Input IN, inout SurfaceOutputStandard o)
		{
			float keep = FadeKeep(IN.fadeDistance);
			if (keep < 0.999)
			{
				// Interleaved-gradient dither in screen space; the fading-in draw uses its complement, so the near and far
				// meshes share the pixels between them instead of both drawing or neither
				float2 pixel = floor(IN.screenPos.xy / max(IN.screenPos.w, 1e-5) * _ScreenParams.xy);
				float dither = frac(52.9829189 * frac(dot(pixel, float2(0.06711056, 0.00583715))));
				if (_FadeMode < 0) dither = 1 - dither;
				clip(keep - dither - 0.0001);
			}

			fixed4 c = tex2D(_MainTex, IN.uv_MainTex) * _Color;
			c.rgb *= lerp(1, IN.color.rgb, _UseVertexColour);
			o.Albedo = c.rgb;
			o.Smoothness = _Glossiness;
			o.Metallic = 0;
			o.Emission = FairWeatherBounceLight(IN.worldPos, IN.worldNormal, o.Albedo) * _Occlusion;
		}
		ENDCG
	}
	Fallback "Diffuse"
}
