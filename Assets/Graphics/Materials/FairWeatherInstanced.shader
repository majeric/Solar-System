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

		struct Input
		{
			float2 uv_MainTex;
			float4 color : COLOR;
			float3 worldPos;
			float3 worldNormal;
		};

		void vert(inout appdata_full v)
		{
			// The instance matrix places the vertex in the habitat's frame; take it on into the world, then back into
			// "object" space, so the standard object-to-clip transform lands it in the right place
			float4 habitat = mul(unity_ObjectToWorld, v.vertex);
			float4 world = mul(_HabitatToWorld, habitat);
			v.vertex = mul(unity_WorldToObject, world);
			float3 habitatNormal = mul((float3x3)unity_ObjectToWorld, v.normal);
			float3 worldNormal = mul((float3x3)_HabitatToWorld, habitatNormal);
			v.normal = normalize(mul((float3x3)unity_WorldToObject, worldNormal));
		}

		void surf(Input IN, inout SurfaceOutputStandard o)
		{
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
