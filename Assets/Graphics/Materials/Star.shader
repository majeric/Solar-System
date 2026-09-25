Shader "Celestial/Star"
{
	// Stars are camera-facing sprites. A star's four vertices all sit at its centre and are pushed out here to a
	// fixed size in screen pixels, with a soft round falloff, so stars stay visible and stable at any resolution
	// and while the view moves. Drawn in the background queue (after the galaxy glow) so every planet draws over
	// them. Stars fade out against a bright background (daytime sky); the background is sampled from the previous
	// frame just outside the star, so a star can't dim itself.
	SubShader
	{
		Tags { "Queue" = "Background+1" "RenderType" = "Background" }
		LOD 100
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
				float2 uv : TEXCOORD0;     // x = brightness, y = spectrum position
				float2 corner : TEXCOORD1; // -1..1 across the sprite
				float2 size : TEXCOORD2;   // x = size in pixels
			};

			struct v2f
			{
				float4 vertex : SV_POSITION;
				float3 col : TEXCOORD0;
				float2 corner : TEXCOORD1;
			};

			float daytimeFade;
			float _SkyMaskStrength; // 1 for the camera whose image the masks come from, 0 for others (set by StarTest)
			float brightnessMultiplier;
			sampler2D _MainTex;
			sampler2D _Spectrum;
			sampler2D _OceanMask;
			sampler2D _GalaxyTex;
			float4x4 worldToGalactic;
			float galaxyIntensity;

			static const float PI = 3.14159265;

			// Brightness of the galaxy glow behind a direction, so it isn't mistaken for a bright (daytime) sky
			float galaxyBrightness(float3 worldDir)
			{
				float3 d = normalize(mul((float3x3)worldToGalactic, worldDir));
				float2 uv = float2(atan2(d.x, d.z) / (2 * PI) + 0.5, asin(clamp(d.y, -1, 1)) / PI + 0.5);
				return dot(tex2Dlod(_GalaxyTex, float4(uv, 0, 0)).rgb, 1) / 3 * galaxyIntensity;
			}

			// Sky brightness around a star: the minimum of eight samples on a ring outside the star. The previous
			// frame also contains the other stars; with an average, a neighbour under one sample dimmed this star,
			// which changed that neighbour's samples next frame, and so on - a feedback loop that made stars
			// flicker. A bright (daytime) sky is bright in every direction, so the minimum still catches it,
			// while a lone star under one sample can no longer dim its neighbours.
			float backgroundBrightness(float2 uv, float radius)
			{
				float2 o = radius / _ScreenParams.xy;
				float m = 1e5;
				[unroll] for (int k = 0; k < 8; k++)
				{
					float a = k * 0.785398;
					float3 c = tex2Dlod(_MainTex, float4(uv + float2(cos(a), sin(a)) * o, 0, 0)).rgb;
					m = min(m, dot(c, 1) / 3);
				}
				return m;
			}

			v2f vert(appdata v)
			{
				v2f o;
				float4 clip = UnityObjectToClipPos(v.vertex);
				float4 centreClip = clip;
				// Expand the sprite to its pixel size (clip space spans 2 units across the screen)
				// At least 1.6 px across the quad, so the star's soft core is never narrower than a pixel and doesn't
				// sparkle as it moves between pixel centres
				float pixels = max(v.size.x, 1.6);
				clip.xy += v.corner * pixels * 2 / _ScreenParams.xy * clip.w;
				o.vertex = clip;
				o.corner = v.corner;

				float4 screenPos = ComputeScreenPos(centreClip);
				float2 uv = screenPos.xy / screenPos.w;
				// Sample the sky around the star, outside its own pixels
				float3 worldDir = mul((float3x3)unity_ObjectToWorld, v.vertex.xyz);
				float background = backgroundBrightness(uv, v.size.x + 4) - galaxyBrightness(worldDir);
				background = saturate(background * daytimeFade) * _SkyMaskStrength;
				float oceanMask = tex2Dlod(_OceanMask, float4(uv, 0, 0)).r * _SkyMaskStrength;
				float visibility = (1 - background) * (1 - oceanMask);

				float b = saturate(v.uv.x + 0.1);
				float3 colour = tex2Dlod(_Spectrum, float4(v.uv.y, 0.5, 0, 0)).rgb;
				o.col = colour * b * b * brightnessMultiplier * visibility;
				return o;
			}

			float4 frag(v2f i) : SV_Target
			{
				// Tight core that still fills the centre pixel
				float falloff = exp(-dot(i.corner, i.corner) * 2.5);
				return float4(i.col * falloff, 1);
			}
			ENDCG
		}
	}
}
