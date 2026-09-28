Shader "FairWeather/Structure"
{
	// Fair Weather's generated structures and buildings: colour from the vertices, lit like everything else. The
	// vertex alpha marks glass (alpha 0; plain surfaces are alpha 1): glossier, and lit from within at night. Night
	// is local: the ring's far side has its own day, so each point works out whether its own sky has the sun in it
	// (from _FairWeatherCentre, _FairWeatherAxis and _FairWeatherToSun, set each frame by FairWeatherTown). Each
	// window's own share of light comes from its uv.x, so not every window is lit.
	Properties
	{
		_Glossiness ("Smoothness", Range(0, 1)) = 0.1
		_GlassGlossiness ("Glass smoothness", Range(0, 1)) = 0.55
		_WindowLight ("Window light", Color) = (1.0, 0.78, 0.45, 1)
		_WindowStrength ("Window light strength", Range(0, 4)) = 1.4
		_LitShare ("Share of windows lit at night", Range(0, 1)) = 0.55
	}
	SubShader
	{
		Tags { "RenderType" = "Opaque" }

		CGPROGRAM
		#pragma surface surf Standard fullforwardshadows vertex:vert
		#pragma target 3.0
		#include "FairWeatherBounce.cginc"

		struct Input
		{
			float4 color : COLOR;
			float lit;
			float tint;
			float3 worldPos;
			float3 worldNormal;
		};

		half _Glossiness, _GlassGlossiness, _WindowStrength, _LitShare;
		fixed4 _WindowLight;

		void vert(inout appdata_full v, out Input o)
		{
			UNITY_INITIALIZE_OUTPUT(Input, o);
			o.lit = v.texcoord.x;
			o.tint = v.texcoord.y;
		}

		void surf(Input IN, inout SurfaceOutputStandard o)
		{
			float glass = 1 - IN.color.a;
			o.Albedo = IN.color.rgb;
			o.Smoothness = lerp(_Glossiness, _GlassGlossiness, glass);
			o.Metallic = 0;
			// Each building has its own light (uv.y): warm yellow, amber, white or a cool blue; each window its own
			// chance of being lit (uv.x, under a half: the grammar folds the building's share of lit windows into it)
			float3 light = IN.tint < 0.25 ? _WindowLight.rgb : IN.tint < 0.5 ? float3(1.0, 0.62, 0.30)
				: IN.tint < 0.75 ? float3(1.0, 0.96, 0.88) : float3(0.62, 0.80, 1.0);
			float on = step(IN.lit, 0.5) * glass * FairWeatherNight(IN.worldPos);
			o.Emission = light * _WindowStrength * on + FairWeatherBounceLight(IN.worldPos, IN.worldNormal, o.Albedo);
		}
		ENDCG
	}
	Fallback "Diffuse"
}
