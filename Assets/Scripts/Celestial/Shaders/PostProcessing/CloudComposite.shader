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
			#include "../Includes/SceneDepth.cginc"

			sampler2D _MainTex;
			sampler2D _CloudTex;
			float4 _CloudTex_TexelSize;
			sampler2D _CloudTransmittance; // rgb = transmittance per colour channel
			float surfaceTint;

			// Edge-aware 3x3 filter of the half-resolution cloud render: smooths out the grain left by the ray march's
			// per-pixel jitter, while neighbours with very different transmittance (across a cloud's edge) count less,
			// so edges stay crisp instead of smearing into the background. The march stops at the scene's depth, so a
			// half-resolution texel across a terrain edge holds a cloud cut at the wrong place for this pixel: neighbours
			// whose own scene depth differs from this pixel's count less (a bilateral upsample, with no extra target)
			float4 SampleClouds(float2 uv, out float3 transmittance)
			{
				float centreDepth = SceneEyeDepth(uv);
				float4 centre = tex2D(_CloudTex, uv);
				float4 sum = centre * 4;
				float3 transmittanceSum = tex2D(_CloudTransmittance, uv).rgb * 4;
				float totalWeight = 4;
				[unroll]
				for (int y = -1; y <= 1; y++)
				{
					[unroll]
					for (int x = -1; x <= 1; x++)
					{
						if (x == 0 && y == 0)
						{
							continue;
						}

						float4 neighbour = tex2D(_CloudTex, uv + float2(x, y) * _CloudTex_TexelSize.xy);
						float2 neighbourUv = uv + float2(x, y) * _CloudTex_TexelSize.xy;
						float depthDifference = abs(SceneEyeDepth(neighbourUv) - centreDepth) / max(centreDepth, 1);
						float weight = (x == 0 || y == 0 ? 2 : 1) * saturate(1 - abs(neighbour.a - centre.a) * 3) * saturate(1 - depthDifference * 10);
						sum += neighbour * weight;
						transmittanceSum += tex2D(_CloudTransmittance, uv + float2(x, y) * _CloudTex_TexelSize.xy).rgb * weight;
						totalWeight += weight;
					}
				}

				transmittance = transmittanceSum / totalWeight;
				return sum / totalWeight;
			}

			float4 frag(v2f_img i) : SV_Target
			{
				float3 transmittance;
				float4 cloud = SampleClouds(i.uv, transmittance);
				float3 background = tex2D(_MainTex, i.uv).rgb;
				// Optionally tint the clouds with the hue of what lies beneath them (gas giant bands). Only the hue is taken
				// (brightest channel normalised to 1); dark backgrounds such as space or the night side leave them untinted.
				float peak = max(max(background.r, background.g), background.b);
				float3 hue = background / max(peak, 1e-4);
				float3 tint = lerp(1, hue, surfaceTint * saturate(peak * 20));
				// The background shows through per colour channel: haze in front filters out the colour it scatters
				return float4(background * transmittance + cloud.rgb * tint, 1);
			}
			ENDCG
		}
	}
}
