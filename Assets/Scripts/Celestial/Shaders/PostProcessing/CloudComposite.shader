Shader "Hidden/PlanetCloudComposite"
{
	// Blends the low-resolution cloud render (rgb = cloud light, a = transmittance) over the scene.
	// Adapted from Sebastian Lague's Terraforming project (https://github.com/SebLague/Terraforming,
	// Assets/Clouds/Scripts/Shaders/CloudComposite.shader), MIT License, Copyright (c) 2021 Sebastian Lague.
	Properties
	{
		_MainTex ("Texture", 2D) = "white" {}
	}
	SubShader
	{
		Cull Off ZWrite Off ZTest Always

		Pass
		{
			CGPROGRAM
			#pragma vertex vert_img
			#pragma fragment frag
			#include "UnityCG.cginc"

			sampler2D _MainTex;
			sampler2D _CloudTex;
			float surfaceTint;

			float4 frag(v2f_img i) : SV_Target
			{
				float4 cloud = tex2D(_CloudTex, i.uv);
				float3 background = tex2D(_MainTex, i.uv).rgb;
				// Optionally tint the clouds with the hue of what lies beneath them (gas giant bands). Only the hue is taken
				// (brightest channel normalised to 1); dark backgrounds such as space or the night side leave them untinted.
				float peak = max(max(background.r, background.g), background.b);
				float3 hue = background / max(peak, 1e-4);
				float3 tint = lerp(1, hue, surfaceTint * saturate(peak * 20));
				return float4(background * cloud.a + cloud.rgb * tint, 1);
			}
			ENDCG
		}
	}
}
