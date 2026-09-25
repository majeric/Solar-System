Shader "Celestial/Galaxy"
{
	// Diffuse Milky Way behind the stars: a sphere around the camera that looks up the generated galaxy texture
	// (equirectangular, galactic coordinates) by view direction. Drawn in the background queue so every planet
	// draws over it, and faded out against bright backgrounds (daytime sky) like the stars.
	Properties
	{
		_MainTex ("Previous frame (set by script)", 2D) = "black" {}
		_GalaxyTex ("Galaxy (generated)", 2D) = "black" {}
	}
	SubShader
	{
		Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
		ZWrite Off
		Cull Off
		Lighting Off
		Blend One One

		Pass
		{
			CGPROGRAM
			#pragma vertex vert
			#pragma fragment frag

			#include "UnityCG.cginc"

			struct appdata
			{
				float4 vertex : POSITION;
			};

			struct v2f
			{
				float4 vertex : SV_POSITION;
				float3 dir : TEXCOORD0;
				float4 screenPos : TEXCOORD1;
			};

			sampler2D _GalaxyTex;
			sampler2D _MainTex; // previous frame, for fading against bright backgrounds
			float4x4 worldToGalactic;
			float galaxyIntensity;
			float daytimeFade;
			float _SkyMaskStrength; // 1 for the camera whose image the mask comes from, 0 for others (set by StarTest)

			v2f vert(appdata v)
			{
				v2f o;
				o.vertex = UnityObjectToClipPos(v.vertex);
				o.dir = mul((float3x3)unity_ObjectToWorld, v.vertex.xyz);
				o.screenPos = ComputeScreenPos(o.vertex);
				return o;
			}

			static const float PI = 3.14159265;

			float4 frag(v2f i) : SV_Target
			{
				float3 d = normalize(mul((float3x3)worldToGalactic, normalize(i.dir)));
				float lon = atan2(d.x, d.z);
				float lat = asin(clamp(d.y, -1, 1));
				float2 uv = float2(lon / (2 * PI) + 0.5, lat / PI + 0.5);
				// Explicit LOD avoids the derivative seam where longitude wraps
				float3 galaxy = tex2Dlod(_GalaxyTex, float4(uv, 0, 0)).rgb * galaxyIntensity;

				// Background brightness without the galaxy's own contribution from last frame. Minimum of a few samples, so the stars in last frame's image aren't mistaken for a bright sky (which
				// dimmed the glow wherever a star had been drawn, and flickered)
				float2 screenUV = i.screenPos.xy / i.screenPos.w;
				float2 o = 5 / _ScreenParams.xy;
				float previous = 1e5;
				[unroll] for (int k = 0; k < 4; k++)
				{
					float2 offset = float2(k == 0 ? o.x : k == 1 ? -o.x : 0, k == 2 ? o.y : k == 3 ? -o.y : 0);
					previous = min(previous, dot(tex2Dlod(_MainTex, float4(screenUV + offset, 0, 0)).rgb, 1) / 3);
				}
				float background = max(0, previous - dot(galaxy, 1) / 3);
				float visibility = 1 - saturate(background * daytimeFade) * _SkyMaskStrength;

				return float4(galaxy * visibility, 1);
			}
			ENDCG
		}
	}
}
