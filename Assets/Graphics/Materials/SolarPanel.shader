Shader "FairWeather/Solar Panel"
{
	// Fair Weather's photovoltaic petals: Unity's Standard lighting, with the sun's reflection capped. Unity's sun is
	// a directional light with no size, so a glossy surface's highlight has no upper limit: seen from far off, the
	// array became a pixel far brighter than the sun, and the bloom spread it into a blob bigger than the sun's own
	// glow. A real mirror's glint is an image of the sun (never larger than the sun's disc) and glass reflects only a
	// little of it, so here the light leaving the panel is capped at a fraction of the sun disc's own brightness
	// (SunSurface.shader, _Intensity 1.35). Physically about 0.04 for glass; the game's sun is far dimmer than a
	// real one relative to the sky, so a larger fraction keeps the glint visible as a bright point.
	Properties
	{
		_Color ("Colour", Color) = (1, 1, 1, 1)
		_MainTex ("Albedo", 2D) = "white" {}
		_Glossiness ("Smoothness", Range(0, 1)) = 0.55
		_Metallic ("Metallic", Range(0, 1)) = 0.2
		_MaxRadiance ("Brightest the panel can look (HDR; the sun's disc is about 1.35)", Float) = 0.7
	}
	SubShader
	{
		Tags { "RenderType" = "Opaque" }
		LOD 200

		CGPROGRAM
		#pragma surface surf CappedStandard fullforwardshadows
		#pragma target 3.0
		#include "UnityPBSLighting.cginc"

		sampler2D _MainTex;
		fixed4 _Color;
		half _Glossiness;
		half _Metallic;
		half _MaxRadiance;

		struct Input
		{
			float2 uv_MainTex;
		};

		half4 LightingCappedStandard(SurfaceOutputStandard s, half3 viewDir, UnityGI gi)
		{
			half4 c = LightingStandard(s, viewDir, gi);
			// Scale the colour down as a whole (not per channel) so a capped glint keeps its hue
			half peak = max(c.r, max(c.g, c.b));
			c.rgb *= peak > _MaxRadiance ? _MaxRadiance / peak : 1;
			return c;
		}

		void LightingCappedStandard_GI(SurfaceOutputStandard s, UnityGIInput data, inout UnityGI gi)
		{
			LightingStandard_GI(s, data, gi);
		}

		void surf(Input IN, inout SurfaceOutputStandard o)
		{
			fixed4 c = tex2D(_MainTex, IN.uv_MainTex) * _Color;
			o.Albedo = c.rgb;
			o.Metallic = _Metallic;
			o.Smoothness = _Glossiness;
			o.Alpha = c.a;
		}
		ENDCG
	}
	FallBack "Standard"
}
