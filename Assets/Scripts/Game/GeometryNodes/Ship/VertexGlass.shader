Shader "Heliopause/Vertex Glass"
{
	// Glass tinted by its vertex colour: the colour is the tint and its alpha how much light the glass holds back (a
	// graph's Canopy Tint, the shuttle's canopy). Lit and glossy like everything else, so the sun glints on it, and
	// seen through, so the cabin shows from outside and the sky from inside. Both faces of a pane use it (the graph
	// builds the inside as its own, turned faces). Transparent, so it gets no shadow maps, and the point sun has none:
	// the sun is dimmed here by _SunHidden (SunShadowCaster), or its highlight shows in the glass after sunset.
	Properties
	{
		_Glossiness ("Smoothness", Range(0, 1)) = 0.9
	}
	SubShader
	{
		Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
		ZWrite Off

		CGPROGRAM
		#pragma surface surf Glass alpha:premul
		#pragma target 3.0

		#include "UnityPBSLighting.cginc"

		struct Input
		{
			float4 color : COLOR;
		};

		half _Glossiness;
		float _SunHidden;

		// The sun's two lights: the directional one, and the point one by its distance (lamps are never this far off)
		static const float SunPointFrom = 100000;

		bool IsSun()
		{
			return _WorldSpaceLightPos0.w == 0 || length(_WorldSpaceLightPos0.xyz - _WorldSpaceCameraPos) > SunPointFrom;
		}

		half4 LightingGlass(SurfaceOutputStandard s, float3 viewDir, UnityGI gi)
		{
			if (IsSun())
			{
				gi.light.color *= 1 - _SunHidden;
			}
			return LightingStandard(s, viewDir, gi);
		}

		void LightingGlass_GI(SurfaceOutputStandard s, UnityGIInput data, inout UnityGI gi)
		{
			LightingStandard_GI(s, data, gi);
		}

		void surf(Input i, inout SurfaceOutputStandard o)
		{
			o.Albedo = i.color.rgb;
			o.Alpha = i.color.a;
			o.Metallic = 0;
			o.Smoothness = _Glossiness;
		}
		ENDCG
	}
	FallBack Off
}
